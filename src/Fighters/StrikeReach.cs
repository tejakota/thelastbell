using System.Numerics;

namespace LastBell;

/// <summary>
/// Blows that touch. A strike lands (the hit test passes) when the fist / foot / elbow is within a few
/// centimetres of the target's body - but the clip itself does not know where the target is, so the drawn
/// striking surface stopped short of the skin (6-8 cm on punches, 9-18 cm on kicks and uppercuts, up to half a
/// metre in the worst cases) or sank into it. Once a blow has landed, the striking limb is bent onto the skin:
/// the knuckles on the face, the instep on the ribs, the elbow on the chest, held through the freeze-frame and
/// the slow motion, then let go back to the clip through the recovery.
///
/// The fix is made the way a limb would make it: the elbow / knee opens or closes about its own hinge axis to the
/// distance needed, then the whole limb swings at the shoulder / hip onto the target. The hand and foot keep the
/// clip's own orientation, and the elbow / knee keeps pointing the way it pointed (no flipped joints, no twisted
/// wrists). Only a landed blow is reached for: a missed one is never steered after a dodging target.
/// </summary>
public partial class Fighter
{
    /// <summary>How far the strike limb is bent onto the target (0 = the clip as captured, 1 = on the skin).</summary>
    public float ReachW;
    Fighter reachTarget;
    readonly Matrix4x4[] reachBones = new Matrix4x4[Skin.BoneCount];
    static readonly Matrix4x4[] leanBones = new Matrix4x4[Skin.BoneCount];

    /// <summary>Test log: the striking surface's distance to the skin while a landed blow is held on it (m).</summary>
    public static List<(string kind, float gap)> ReachLog = Environment.GetEnvironmentVariable("LB_IMPACT") == "1" ? new() : null;
    /// <summary>Test log: the same, at the moment of impact only (the first two frames a landed blow is held).</summary>
    public static List<(string kind, float gap)> ImpactFrameLog = Environment.GetEnvironmentVariable("LB_IMPACT") == "1" ? new() : null;
    int heldFrames;

    const float ReachHold = 0.06f, ReachFade = 0.12f;

    // Where the blow landed, fixed on the bone it struck (its frame), from the frame of impact: held there as he
    // reels, rather than re-found every frame as the skin nearest the limb - which, as the body moved under a held
    // foot, slid it down his face, chest and belly (a jump kick ended at his waist, the leg through him).
    int pinBone = -1; Vector3 pinLocal, pinNormal; float lastReachAtkT, pinAge;
    readonly List<Rig.Shape> pinShapes = new();

    void ReachStrike(float dt)
    {
        // a new blow starts clean: no reach carried over from the last one (it pulled the first tenth of a second of
        // a kick towards wherever the previous blow had landed - a man on the floor)
        float atkT = State == FState.Attack ? AtkT : -1;
        if (atkT < lastReachAtkT) { ReachW = 0; reachTarget = null; pinBone = -1; }
        lastReachAtkT = atkT;
        Fighter tgt = null;
        bool landed = State == FState.Attack && Atk != null && !Atk.UsesWeapon && Clips.Contact(Atk, out _)
                      && (tgt = HitSet.OfType<Fighter>().FirstOrDefault()) != null && tgt.HasBones && hasBones;
        float want = 0;
        if (landed)
        {
            float after = AtkT - (Atk.Startup + Atk.Active);
            want = after < ReachHold ? 1 : U.Clamp01(1 - (after - ReachHold) / ReachFade);
            reachTarget = tgt;
        }
        // on at once (the frame the blow lands is the frame it touches), off smoothly
        ReachW = want >= ReachW ? want : MathF.Max(want, ReachW - dt / ReachFade);
        if (ReachW <= 0.001f || reachTarget == null || !reachTarget.HasBones) { ReachW = 0; reachTarget = null; heldFrames = 0; pinBone = -1; return; }
        if (!Clips.Contact(Atk, out var st)) { ReachW = 0; return; }

        // where the striking surface belongs: on the skin it is touching (or the forearm that blocked it)
        Vector3 skin, normal;
        if (pinBone < 0)
        {   // the frame of impact: the skin the limb meets, fixed on his nearest bone
            var surf = ImpactPoint(Atk, reachTarget, out float gap, out normal);
            if (surf is not { } s0 || float.IsNaN(gap)) return;
            skin = s0;
            // the bone of the body part that point is on (the part whose surface it is - not merely the nearest bone, which
            // for a blow to the chest could be a raised forearm, and carried the point off with the arm)
            pinShapes.Clear(); Rig.BodyShapes(reachTarget.Bones, reachTarget.Scale, pinShapes, false);
            float bd = float.MinValue;
            foreach (var sh in pinShapes) { float d = Rig.Inside(sh, skin, 0.015f * reachTarget.Scale, out _); if (d > bd) { bd = d; pinBone = sh.Bone; } }
            if (pinBone < 0) return;
            Matrix4x4.Invert(reachTarget.Bones[pinBone], out var inv); pinAge = 0;
            pinLocal = Vector3.Transform(skin, inv); pinNormal = Vector3.TransformNormal(normal, inv);
        }
        else
        {   // held: the skin nearest the limb as before (it keeps a fist on a turning cheek), as long as it is on the part
            // that was struck - never another one it has slid onto; otherwise the struck point itself, moved with it
            pinAge += dt;
            var near = ImpactPoint(Atk, reachTarget, out float g2, out var n2);
            bool same = false;
            if (near is { } np && !float.IsNaN(g2))
            {
                pinShapes.Clear(); Rig.BodyShapes(reachTarget.Bones, reachTarget.Scale, pinShapes, false);
                float bd = float.MinValue; int nb = -1;
                foreach (var sh in pinShapes) { float d = Rig.Inside(sh, np, 0.015f * reachTarget.Scale, out _); if (d > bd) { bd = d; nb = sh.Bone; } }
                same = nb == pinBone;
            }
            if (same) { skin = near!.Value; normal = n2; }
            else
            {
                skin = Vector3.Transform(pinLocal, reachTarget.Bones[pinBone]);
                normal = Vector3.TransformNormal(pinNormal, reachTarget.Bones[pinBone]);
                float nl = normal.Length(); normal = nl > 1e-6f ? normal / nl : Vector3.UnitY;
            }
        }
        bool foot = st.Limb is Limb.LFoot or Limb.RFoot;
        float limbR = (foot ? 0.05f : 0.045f) * Scale;
        var want3 = skin + normal * limbR;                      // the fist / foot centre, touching

        // the animated pose in body space (as PlantFeet measures it: floor at y = 0, unit scale)
        var fk = Pose; fk.Bob += Rig.GroundOffset(fk, Look);
        Rig.Measure(fk, Look, reachBones);
        var toWorld = Matrix4x4.CreateScale(Scale) * Matrix4x4.CreateRotationY(Facing) * Matrix4x4.CreateTranslation(Pos);
        Matrix4x4.Invert(toWorld, out var toBody);
        var P = Vector3.Transform(want3, toBody);

        int up, mid, end, parent; Vector3 off;
        switch (st.Limb)
        {
            case Limb.LFist: up = Skin.LUp; mid = Skin.LFore; end = Skin.LHand; parent = Skin.Chest; off = new Vector3(0, -0.085f, 0); break;
            case Limb.RFist: up = Skin.RUp; mid = Skin.RFore; end = Skin.RHand; parent = Skin.Chest; off = new Vector3(0, -0.085f, 0); break;
            case Limb.LFoot: up = Skin.LThigh; mid = Skin.LShin; end = Skin.LFoot; parent = Skin.Pelvis; off = new Vector3(0, -0.05f, 0.075f); break;
            case Limb.RFoot: up = Skin.RThigh; mid = Skin.RShin; end = Skin.RFoot; parent = Skin.Pelvis; off = new Vector3(0, -0.05f, 0.075f); break;
            // an elbow strike: the elbow point is on the forearm's own frame - swing the upper arm only
            case Limb.LElbow: up = Skin.LUp; mid = Skin.LFore; end = -1; parent = Skin.Chest; off = new Vector3(0, 0, -0.035f); break;
            default: up = Skin.RUp; mid = Skin.RFore; end = -1; parent = Skin.Chest; off = new Vector3(0, 0, -0.035f); break;
        }
        // out of the limb's reach (the hit test allows a little more than a straight arm - a game's assist): a puncher
        // leans and turns his trunk into the blow, and both punchers and kickers drive the hips in (a half-step) - by
        // the least that brings the target in reach
        float Reach(Matrix4x4[] b) => (b[mid].Translation - b[up].Translation).Length() + (Vector3.Transform(off, end >= 0 ? b[end] : b[mid]) - b[mid].Translation).Length();
        float Short(in Pose q) { Rig.Measure(q, Look, leanBones); return (P - leanBones[up].Translation).Length() - Reach(leanBones) * 0.985f; }
        float lw = Smooth(ReachW);
        void Close(int a, int b, float probe, float lim)
        {
            float s0 = (P - reachBones[up].Translation).Length() - Reach(reachBones) * 0.985f;
            if (s0 <= 0.003f) return;
            var pa = fk; Nudge(ref pa, a, probe); var pb = fk; Nudge(ref pb, b, probe);
            float ga = (Short(pa) - s0) / probe, gb = (Short(pb) - s0) / probe;
            float g2 = ga * ga + gb * gb;
            if (g2 < 1e-10f) return;
            float da = Math.Clamp(-s0 * ga / g2, -lim, lim) * lw, db = Math.Clamp(-s0 * gb / g2, -lim, lim) * lw;
            Nudge(ref Pose, a, da); Nudge(ref Pose, b, db); Nudge(ref fk, a, da); Nudge(ref fk, b, db);
            Rig.Measure(fk, Look, reachBones);
        }
        if (parent == Skin.Chest) Close(0, 1, 4f, 18f);                 // trunk bend and turn, degrees
        Close(2, 3, 0.03f, parent == Skin.Chest ? 0.10f : 0.15f);         // the hips in, metres
        // he has been knocked out of reach (the head flies off the foot): let go of him, quickly, rather than swing
        // the straight limb after him
        // (not at the impact itself, where the hit test's small assist may leave the target a little out of reach)
        if (pinAge > ReachHold && (P - reachBones[up].Translation).Length() > Reach(reachBones) * 1.03f)
        {
            ReachW = MathF.Max(0, ReachW - dt / 0.08f);
            if (ReachW <= 0.001f) { ReachW = 0; reachTarget = null; pinBone = -1; return; }
        }
        var (qUp, qMid) = SolveReach(reachBones, up, mid, end, off, P);
        var qPar = Rot(reachBones[parent]);
        var lUp = Quaternion.Normalize(Quaternion.Inverse(qPar) * qUp);
        var lMid = Quaternion.Normalize(Quaternion.Inverse(qUp) * qMid);

        var ik = Pose.IK ?? new LegIK();
        float w = Smooth(ReachW);
        switch (st.Limb)
        {
            case Limb.LFist: case Limb.LElbow: ik.LUp = lUp; ik.LFore = lMid; ik.LAW = w; break;
            case Limb.RFist: case Limb.RElbow: ik.RUp = lUp; ik.RFore = lMid; ik.RAW = w; break;
            case Limb.LFoot: ik.LThigh = lUp; ik.LShin = lMid; ik.LFoot = Quaternion.Normalize(Quaternion.Inverse(Rot(reachBones[mid])) * Rot(reachBones[end])); ik.LW = w; break;
            case Limb.RFoot: ik.RThigh = lUp; ik.RShin = lMid; ik.RFoot = Quaternion.Normalize(Quaternion.Inverse(Rot(reachBones[mid])) * Rot(reachBones[end])); ik.RW = w; break;
        }
        Pose.IK = ik;
        if (ReachLog != null && w > 0.99f)
        {   // test: where the striking surface is now, with the reach applied
            RefreshBones();
            ImpactPoint(Atk, reachTarget, out float held, out _);
            if (!float.IsNaN(held)) { ReachLog.Add((Atk.Kind.ToString(), held)); if (++heldFrames <= 2) ImpactFrameLog?.Add((Atk.Kind.ToString(), held)); }
        }
    }

    /// <summary>The whole-body adjustments a reach may use: 0 trunk bend, 1 trunk turn (degrees), 2-3 the root's
    /// sideways and forward shift (metres, body space).</summary>
    static void Nudge(ref Pose p, int which, float v)
    {
        switch (which) { case 0: p.Bend += v; break; case 1: p.Twist += v; break; case 2: p.RootX += v; break; default: p.RootZ += v; break; }
    }

    static float Smooth(float x) => x * x * (3 - 2 * x);
    static Quaternion Rot(in Matrix4x4 m) { Matrix4x4.Decompose(m, out _, out var q, out _); return Quaternion.Normalize(q); }

    /// <summary>World (body-space) rotations of the upper and middle bones of a limb that put the striking point
    /// (off, in the end bone's frame; or in the middle bone's frame when end is -1) on P: the hinge opened or closed
    /// about its own axis to the needed reach, then the limb swung at its root.</summary>
    public static (Quaternion up, Quaternion mid) SolveReach(Matrix4x4[] b, int up, int mid, int end, Vector3 off, Vector3 P)
    {
        var S = b[up].Translation; var E = b[mid].Translation;
        var qU = Rot(b[up]); var qM = Rot(b[mid]);
        var X = Vector3.Transform(off, end >= 0 ? b[end] : b[mid]);      // the striking point now
        // 1) the hinge: turn the lower limb (and with it the hand / foot) about the hinge axis through E, by the angle
        //    that makes |X' - S| = |P - S|. f(d) = (E-S).R(d)v = c0 + c1 cos d + c2 sin d
        var a = Vector3.Normalize(Vector3.Transform(Vector3.UnitX, qU)); // elbow / knee axis (the parent's local X)
        var v = X - E; var es = E - S;
        var vpar = a * Vector3.Dot(v, a); var vperp = v - vpar; var avp = Vector3.Cross(a, vperp);
        float c0 = Vector3.Dot(es, vpar), c1 = Vector3.Dot(es, vperp), c2 = Vector3.Dot(es, avp);
        float lo = MathF.Abs(es.Length() - v.Length()) + 0.01f, hi = es.Length() + v.Length() - 0.002f;
        float dist = Math.Clamp((P - S).Length(), lo, hi);
        float K = (dist * dist - es.LengthSquared() - v.LengthSquared()) / 2 - c0;
        float amp = MathF.Sqrt(c1 * c1 + c2 * c2), d = 0;
        if (amp > 1e-6f)
        {
            float phi = MathF.Atan2(c2, c1), acs = MathF.Acos(Math.Clamp(K / amp, -1f, 1f));
            float d1 = Wrap(phi + acs), d2 = Wrap(phi - acs);
            d = MathF.Abs(d1) < MathF.Abs(d2) ? d1 : d2;                     // the smaller change of the joint
        }
        var qHinge = Quaternion.CreateFromAxisAngle(a, d);
        var qM2 = Quaternion.Normalize(qHinge * qM);
        var X2 = E + Vector3.Transform(v, qHinge);
        // 2) the root: swing the whole limb so the striking point lands on P
        var from = X2 - S; var to = P - S;
        var qSw = FromTo(from, to);
        return (Quaternion.Normalize(qSw * qU), Quaternion.Normalize(qSw * qM2));
    }

    static float Wrap(float x) { while (x > MathF.PI) x -= 2 * MathF.PI; while (x < -MathF.PI) x += 2 * MathF.PI; return x; }

    static Quaternion FromTo(Vector3 from, Vector3 to)
    {
        float lf = from.Length(), lt = to.Length();
        if (lf < 1e-6f || lt < 1e-6f) return Quaternion.Identity;
        from /= lf; to /= lt;
        float c = Math.Clamp(Vector3.Dot(from, to), -1f, 1f);
        var ax = Vector3.Cross(from, to); float s = ax.Length();
        if (s < 1e-6f) return c > 0 ? Quaternion.Identity : Quaternion.CreateFromAxisAngle(Vector3.Normalize(Vector3.Cross(from, MathF.Abs(from.X) < 0.9f ? Vector3.UnitX : Vector3.UnitZ)), MathF.PI);
        return Quaternion.CreateFromAxisAngle(ax / s, MathF.Atan2(s, c));
    }
}
