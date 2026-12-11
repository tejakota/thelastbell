using System.Numerics;

namespace LastBell;

/// <summary>
/// Planted feet and real steps. A foot on the floor stays where it was put - it does not slide while the body moves
/// over it, turns on it or is pushed - and it moves only by stepping: lifted, carried through the air and put down.
///
/// Each frame, for each foot, the animated pose (captured clips or procedural) says where the foot would be ("home").
///  - Planted: the foot's contact point (heel, ball or toe) is held where it touched; the leg is solved (two-bone IK
///    about the hip, the knee bending in its own plane) so it stays there; the foot keeps its animated pitch and roll
///    (a heel can still lift, rolling over the ball) but does not turn about the vertical.
///  - Stepping: when home has moved too far from the planted foot (the body moved on, turned, or was pushed), the
///    foot is lifted and carried in an arc to where home will be when it lands, a little ahead in the direction the
///    body travels - one foot at a time, the other keeping the body up. Guarded footwork steps this way entirely (the
///    boxer's step-and-drag: the foot on the side the body moves to goes first, the other follows to restore the
///    stance); so does a stumble from a blow.
///  - Free: when the animation itself lifts the foot (a kick, a captured step, a walk cycle's swing) the foot follows
///    the animation, and is planted again where the animation puts it down.
/// </summary>
public abstract partial class Fighter
{
    enum FootMode { Free, Planted, Swing }
    sealed class Plant
    {
        public FootMode Mode; public float W; public Vector3 Anchor; public int Pivot = 1; public float Yaw;
        public Vector3 Shown; public bool HasShown;
        public Vector3 S0; public float Y0, U, T, Arc; public float OffT, H0;
        public Vector3 PrevFk; public bool HasPrev;
        /// <summary>The last step was taken because the leg was at full stretch, and it landed stretched again: a
        /// stance the leg cannot reach without straining (the foot stays put, the heel may lift) - no more steps for
        /// it until the body moves or the stance changes.</summary>
        public bool StretchSettled, StepForStretch; public float StretchFk;
        public Quaternion PT, PS, PF; public bool HasQ;
    }
    readonly Plant[] plants = { new(), new() };
    int lastStepFoot = -1; float lastStepT = -9;
    /// <summary>Free walking / running: how much longer the animated stride is than the ground covered per cycle
    /// (shared by everyone - same skeleton, same gait), per 0.5 m/s of speed. Learned while playing from the animated
    /// feet that should be standing still: one drifting back under the body means the leg cycle runs faster than the
    /// ground goes by, so the cycle is slowed (and the other way round) until the standing foot stays put.</summary>
    public static readonly float[] FreeStride = { 1f, 1.47f, 0.97f, 0.96f, 1f, 1f, 1f, 1f, 1f, 1f, 1f, 1f, 1f, 1f, 1f, 1f };   // measured (LB_CALIBRATE=1, long gait lab)
    static readonly bool Calibrate = Environment.GetEnvironmentVariable("LB_CALIBRATE") == "1";
    public static readonly float[] FreeAmp = Enumerable.Repeat(1f, 16).ToArray();
    public static int FreeKey(float v) => Math.Clamp((int)(v / 0.5f), 0, 15);
    static readonly Matrix4x4[] ikBones = new Matrix4x4[Skin.BoneCount];
    /// <summary>Sole points in the foot bone's frame: heel, ball, toe (as for floor contact).</summary>
    static readonly Vector3[] SolePts = { new(0, -0.10f, -0.045f), new(0, -0.10f, 0.15f), new(0, -0.095f, 0.22f) };
    public static bool FootPlanting = Environment.GetEnvironmentVariable("LB_NOPLANT") != "1";
    /// <summary>Test counters.</summary>
    public static int Plants, Lifts, Steps, StepsStretch, StepsTurn, StepsTidy;
    public static bool IKCheck = Environment.GetEnvironmentVariable("LB_IKCHECK") == "1"; public static float IKErr;
    /// <summary>True while guarded footwork is stepped by the feet themselves (the leg cycle is left out of the pose).</summary>
    public bool SteppedFootwork => FootPlanting && GuardFootwork && State is FState.Move or FState.Stagger or FState.Block or FState.Idle && Pos.Y <= 0.01f;
    /// <summary>Set by the gait each frame: standing or moving in a guard (footwork), not walking or running freely.</summary>
    public bool GuardFootwork = true;

    static float YawOf(Quaternion q) { var f = Vector3.Transform(Vector3.UnitZ, q); return MathF.Atan2(f.X, f.Z); }
    static float Smooth01(float x) { x = Math.Clamp(x, 0, 1); return x * x * (3 - 2 * x); }

    void PlantFeet(float dt)
    {
        Pose.IK = null;
        bool ok = FootPlanting && Pose.Ground == 0 && Pose.Upright > 0.5f && Pos.Y <= 0.01f && MathF.Abs(Pose.LeanF) < 45
                  && State is not (FState.Fall or FState.Down or FState.GetUp or FState.KO or FState.Falling or FState.Grabbed);
        if (!ok) { foreach (var pl in plants) { pl.Mode = FootMode.Free; pl.W = 0; pl.HasShown = false; } return; }
        // a captured blow brings its own footwork (the step-in, the pivot on the ball of the foot): the feet follow
        // it rather than being pinned and re-stepped against it, which shook the legs through every punch and kick
        bool capturedBlow = State == FState.Attack && Atk != null && Clips.Moves.ContainsKey(Atk.Kind) && Pose.C != null;

        // the animated pose, placed on the floor as it will be drawn (body space: feet's floor at y = 0, unit scale)
        var fk = Pose; fk.Bob += Rig.GroundOffset(fk, Look);
        Rig.Measure(fk, Look, ikBones);
        var toWorld = Matrix4x4.CreateScale(Scale) * Matrix4x4.CreateRotationY(Facing) * Matrix4x4.CreateTranslation(Pos);
        Matrix4x4.Invert(toWorld, out var toBody);
        var qPelvis = Quaternion.Normalize(Quaternion.CreateFromRotationMatrix(ikBones[Skin.Pelvis]));
        var vel = new Vector3(Vel.X, 0, Vel.Z);
        if (State == FState.Stagger || Knock.LengthSquared() > 0.04f) vel += new Vector3(Knock.X, 0, Knock.Z);
        float speed = vel.Length();
        LegIK res = null;

        // which foot leads a step: the one on the side the body travels to (forward: the front foot; back: the rear)
        int lead = -1;
        if (speed > 0.15f)
        {
            float best = float.MinValue;
            for (int s = 0; s < 2; s++)
            {
                var piv = Vector3.Transform(Vector3.Transform(SolePts[1], ikBones[s == 0 ? Skin.LFoot : Skin.RFoot]), toWorld);
                float along = Vector3.Dot(piv - Pos, vel / speed);
                if (along > best) { best = along; lead = s; }
            }
        }

        // how far the leading foot is from where it belongs (the trailing foot follows once the lead has stepped)
        float leadFar = 0;
        if (lead >= 0 && plants[lead].Mode == FootMode.Planted)
        {
            var lm = ikBones[lead == 0 ? Skin.LFoot : Skin.RFoot];
            var lh = Vector3.Transform(Vector3.Transform(SolePts[plants[lead].Pivot], lm), toWorld);
            leadFar = U.FlatDist(lh, plants[lead].Anchor);
        }
        var farOf = new float[2];
        for (int s = 0; s < 2; s++)
            if (plants[s].Mode == FootMode.Planted)
            {
                var fm = ikBones[s == 0 ? Skin.LFoot : Skin.RFoot];
                farOf[s] = U.FlatDist(Vector3.Transform(Vector3.Transform(SolePts[plants[s].Pivot], fm), toWorld), plants[s].Anchor);
            }
        for (int s = 0; s < 2; s++)
        {
            var pl = plants[s]; var other = plants[1 - s]; float farOther = farOf[1 - s];
            int fb = s == 0 ? Skin.LFoot : Skin.RFoot, tb = s == 0 ? Skin.LThigh : Skin.RThigh;
            var mF = ikBones[fb];
            var qF = Quaternion.Normalize(Quaternion.CreateFromRotationMatrix(mF));
            float fkYaw = Facing + YawOf(qF);
            int low = 0; float lowY = float.MaxValue;
            for (int i = 0; i < 3; i++) { float y = Vector3.Transform(SolePts[i], mF).Y; if (y < lowY) { lowY = y; low = i; } }
            float h = lowY;                                   // the animated sole's height above the floor (body units)
            var H = ikBones[tb].Translation;
            Vector3 HomeW(int pivot) { var w = Vector3.Transform(Vector3.Transform(SolePts[pivot], mF), toWorld); w.Y = Pos.Y; return w; }
            // how the animated foot moves (world): a foot sweeping or rising is in the air, a still one is standing
            var fkNow = Vector3.Transform(Vector3.Transform(SolePts[1], mF), toWorld);
            var fkV = pl.HasPrev && dt > 0 ? (fkNow - pl.PrevFk) / dt : Vector3.Zero;
            pl.PrevFk = fkNow; pl.HasPrev = true;
            // calibrate free walking / running: an animated foot standing on the floor should not move
            if (Calibrate && !SteppedFootwork && State == FState.Move && h < 0.01f && speed > 0.3f && fkV.Y < 0.1f && pl.Mode == FootMode.Planted)
            {
                float back = -Vector3.Dot(new Vector3(fkV.X, 0, fkV.Z), vel / speed);
                float ratio = Math.Clamp((speed + back) / speed, 0.5f, 2.5f);
                int key = FreeKey(speed / MathF.Max(0.6f, Scale));
                float k = 1 - MathF.Exp(-dt / 0.5f);
                // a cycle too slow (the standing foot dragged forward) first quickens up to a natural cadence, then
                // the legs swing further instead (longer strides, as running faster does)
                if (ratio < 1 && FreeStride[key] <= 0.86f) FreeAmp[key] = Math.Clamp(FreeAmp[key] / MathF.Pow(ratio, k), 1f, 1.9f);
                else if (ratio > 1 && FreeAmp[key] > 1.001f) FreeAmp[key] = Math.Clamp(FreeAmp[key] / MathF.Pow(ratio, k), 1f, 1.9f);
                else FreeStride[key] = Math.Clamp(FreeStride[key] * MathF.Pow(ratio, k), 0.85f, 1.9f);
            }
            float fkFlat = new Vector2(fkV.X - vel.X, fkV.Z - vel.Z).Length();   // relative to the body
            // a stance can leave a foot hovering a few cm (the other foot is the lowest point): it stands on the floor
            bool settles = h < 0.065f && fkV.Y < 0.15f && fkFlat < 0.6f;
            // running freely: a stride has a flight phase - a foot is down only from the animation's touchdown to its
            // toe-off (~0.2-0.3 s), never caught early while it comes down, nor held after it leaves
            bool running = !SteppedFootwork && speed > 2.2f * Scale;
            if (running) settles = false;

            if (capturedBlow) { if (pl.Mode != FootMode.Free) { pl.Mode = FootMode.Free; Lifts++; } }
            else
            switch (pl.Mode)
            {
                case FootMode.Free:
                    if (h < 0.015f || settles)
                    {   // the animated foot touches down: plant it where it is shown now (no jump while easing back)
                        var fkP = HomeW(low);
                        pl.Anchor = pl.HasShown && pl.W > 0.01f ? Vector3.Lerp(fkP, pl.Shown, pl.W) : fkP; pl.Anchor.Y = Pos.Y;
                        pl.Pivot = low; pl.Yaw = fkYaw; pl.Mode = FootMode.Planted; pl.OffT = 0; pl.H0 = h; Plants++;
                    }
                    break;
                case FootMode.Planted:
                {
                    if (h > pl.H0 + (running ? 0.015f : 0.035f) && fkV.Y > 0.05f) { pl.Mode = FootMode.Free; Lifts++; break; }
                    var home = HomeW(pl.Pivot);
                    float far = U.FlatDist(home, pl.Anchor);
                    float turn = MathF.Abs(U.Wrap(pl.Yaw - fkYaw));
                    var ankNeed = Vector3.Transform(pl.Anchor, toBody) - Vector3.Transform(SolePts[pl.Pivot], qF);
                    // (a straight standing leg is already at full length: only reaching further than the animation counts)
                    float needD = (ankNeed - H).Length();
                    bool stretch = needD > (Rig.Thigh + Rig.Shin) * 0.999f && needD > (mF.Translation - H).Length() + 0.015f;
                    float fkLen = (mF.Translation - H).Length();
                    if (pl.StretchSettled && (speed > 0.15f || MathF.Abs(fkLen - pl.StretchFk) > 0.03f)) pl.StretchSettled = false;
                    if (stretch && pl.StretchSettled) stretch = false;        // a step would land it just the same: it was stepping on the spot forever
                    // how far a foot may be left behind before it is stepped: short steps in a guard, longer otherwise
                    // standing in a guard, a foot is re-set only when the stance has really drifted (a turn to face
                    // someone, a push): people let the body twist and sway over planted feet by 10-15 cm before they
                    // move a foot; re-setting at 9 cm had the feet shuffling every 0.3-0.5 s - the legs looked shaky
                    bool standing = speed < 0.15f && State is FState.Idle or FState.Block;
                    float thr = (SteppedFootwork ? (standing ? 0.16f : 0.09f + 0.05f * speed) : running ? 0.35f : 0.22f) * Scale;
                    pl.OffT = far > 0.05f * Scale ? pl.OffT + dt : 0;
                    bool tidy = speed < 0.15f && pl.OffT > 1.2f && far > 0.11f * Scale;   // standing: put the stance back (not for a few cm)
                    bool need = far > thr || turn > (standing ? 0.75f : 0.6f) || stretch || tidy;
                    if (standing && Time - lastStepT < 0.6f && !stretch && far < thr * 1.6f) need = false;   // not one step on another's heels
                    // one foot at a time (unless the body is falling off it); moving, the leading foot first
                    // (steps alternate - lead, then the trailing foot restoring the stance, then lead again; from a
                    // standstill the foot on the side of travel goes first)
                    bool fresh = Time - lastStepT > 0.45f;
                    bool mayGo = other.Mode != FootMode.Swing && (fresh ? (lead < 0 || lead == s || leadFar < thr) : lastStepFoot != s || farOther < thr * 0.7f);
                    if (need && (mayGo || stretch || far > thr * 2.5f))
                    {
                        pl.Mode = FootMode.Swing; pl.S0 = pl.Anchor + (HomeW(1) - HomeW(pl.Pivot)); pl.Pivot = 1; pl.Y0 = pl.Yaw; pl.U = 0;
                        pl.T = Math.Clamp(0.28f - 0.035f * speed, 0.16f, 0.28f);
                        pl.Arc = MathF.Min(0.09f, 0.035f + 0.012f * speed) * Scale;
                        lastStepFoot = s; lastStepT = Time;
                        if (PlantLog != null && Name == PlantLog) PlantTrace.Add($"{Sfx.Clock:0.000} STEP {(s == 0 ? 'L' : 'R')} far={far:0.000} thr={thr:0.000} turn={turn:0.00} stretch={stretch} tidy={tidy} speed={speed:0.00} knock={Knock.Length():0.00} vel={Vel.Length():0.00}");
                        Steps++; if (stretch) StepsStretch++; else if (turn > 0.6f) StepsTurn++; else if (tidy) StepsTidy++;
                        pl.StepForStretch = stretch;
                    }
                    break;
                }
                case FootMode.Swing:
                    pl.U += dt;
                    if (h > 0.08f && fkV.Y > 0.05f && !SteppedFootwork) { pl.Mode = FootMode.Free; break; }
                    if (pl.U >= pl.T)
                    {
                        pl.Anchor = SwingTarget(pl, HomeW(pl.Pivot), vel); pl.Anchor.Y = Pos.Y;
                        pl.Yaw = fkYaw; pl.Mode = FootMode.Planted; pl.OffT = 0; pl.H0 = h; Plants++;
                        if (pl.StepForStretch && speed < 0.15f) { pl.StretchSettled = true; pl.StretchFk = (mF.Translation - H).Length(); }
                        pl.StepForStretch = false;
                    }
                    break;
            }
            pl.W = pl.Mode == FootMode.Free ? MathF.Max(0, pl.W - dt / (running ? 0.04f : 0.10f)) : MathF.Min(1, pl.W + dt / (running ? 0.03f : 0.07f));
            if (pl.W <= 0.001f) { pl.HasShown = false; pl.HasQ = false; continue; }

            // where the foot is shown: planted at its anchor, or on its way through the air
            Vector3 pivotW; float yaw;
            if (pl.Mode == FootMode.Swing)
            {
                float u = Math.Clamp(pl.U / pl.T, 0, 1), e = Smooth01(u);
                var tgt = SwingTarget(pl, HomeW(pl.Pivot), vel);
                pivotW = Vector3.Lerp(pl.S0, tgt, e); pivotW.Y = Pos.Y + pl.Arc * MathF.Sin(MathF.PI * u);
                yaw = pl.Y0 + U.Wrap(fkYaw - pl.Y0) * e;
            }
            else if (pl.Mode == FootMode.Planted) { pivotW = pl.Anchor; yaw = pl.Yaw; }
            else { pivotW = pl.HasShown ? pl.Shown : HomeW(low); yaw = fkYaw; }
            var fkPiv = Vector3.Transform(SolePts[pl.Pivot], mF);
            var pivot = Vector3.Lerp(fkPiv, Vector3.Transform(pivotW, toBody), pl.W);
            var qFoot = Quaternion.Normalize(Quaternion.CreateFromAxisAngle(Vector3.UnitY, U.Wrap(yaw - fkYaw) * pl.W) * qF);
            if (pl.Mode == FootMode.Swing)
            {   // the foot rolls off the toes and lands heel first
                float u = Math.Clamp(pl.U / pl.T, 0, 1);
                float pitch = (u < 0.5f ? 18 * MathF.Sin(MathF.PI * u * 2) : -10 * MathF.Sin(MathF.PI * (u - 0.5f) * 2)) * MathF.PI / 180;
                var side = Vector3.Transform(Vector3.UnitX, qFoot);
                qFoot = Quaternion.Normalize(Quaternion.CreateFromAxisAngle(side, pitch) * qFoot);
            }
            var ankle = pivot - Vector3.Transform(SolePts[pl.Pivot], qFoot);
            // no part of the sole below the floor: a lower point becomes the contact the foot rolls on
            {
                int lo = pl.Pivot; float ly = float.MaxValue;
                for (int i = 0; i < 3; i++) { float y = (ankle + Vector3.Transform(SolePts[i], qFoot)).Y; if (y < ly) { ly = y; lo = i; } }
                if (ly < -0.0005f)
                {
                    ankle.Y -= ly;
                    if (pl.Mode == FootMode.Planted && lo != pl.Pivot)
                    {
                        pl.Pivot = lo;
                        var np = ankle + Vector3.Transform(SolePts[lo], qFoot);
                        pl.Anchor = Vector3.Transform(np, toWorld); pl.Anchor.Y = Pos.Y;
                    }
                }
            }
            var qT = Quaternion.Normalize(Quaternion.CreateFromRotationMatrix(ikBones[tb]));
            var (qT2, qS2) = SolveLeg(H, ankle, qT, Rig.Thigh, Rig.Shin);
            if (PlantLog != null && Name == PlantLog && PlantTrace.Count < 20000)
                PlantTrace.Add($"{Sfx.Clock:0.000} {State} {(s == 0 ? 'L' : 'R')} {pl.Mode} piv={pl.Pivot} W={pl.W:0.00} reach={(ankle - H).Length() / (Rig.Thigh + Rig.Shin):0.0000} fkReach={(mF.Translation - H).Length() / (Rig.Thigh + Rig.Shin):0.0000} anchor={pl.Anchor.X:0.000},{pl.Anchor.Z:0.000} ankleY={ankle.Y:0.000} pos={Pos.X:0.0000},{Pos.Z:0.0000} face={Facing:0.0000} H={H.X:0.000},{H.Y:0.000},{H.Z:0.000} sway={Pose.SwayP:0.00}/{Pose.SwayR:0.00} bob={Pose.Bob:0.000} lean={Pose.LeanF:0.0}");
            if (IKCheck)
            {
                var got = H + Vector3.Transform(new Vector3(0, -Rig.Thigh, 0), qT2) + Vector3.Transform(new Vector3(0, -Rig.Shin, 0), qS2);
                IKErr = MathF.Max(IKErr, (got - ankle).Length() - MathF.Max(0, (ankle - H).Length() - (Rig.Thigh + Rig.Shin) * 0.9995f));
            }
            res ??= new LegIK();
            var tl = Quaternion.Normalize(Quaternion.Inverse(qPelvis) * qT2);
            var sl = Quaternion.Normalize(Quaternion.Inverse(qT2) * qS2);
            var fl = Quaternion.Normalize(Quaternion.Inverse(qS2) * qFoot);
            // the ankle has a range (dorsiflexion ~20, plantar flexion ~50, inversion / eversion ~25 degrees): past it
            // the foot follows the shin rather than the floor
            float fa = 2 * MathF.Acos(Math.Clamp(MathF.Abs(fl.W), 0, 1));
            if (fa > 0.87f) fl = Quaternion.Normalize(Quaternion.Slerp(Quaternion.Identity, fl.W < 0 ? -fl : fl, 0.87f / fa));
            // no joint of a planted or stepping leg turns faster than a leg can (~2000 deg/s): a sudden change of
            // plan (a re-planted pivot, a foot raised off the floor) is followed quickly, not in one frame
            if (pl.HasQ && dt > 0)
            {
                float maxA = 2000f * MathF.PI / 180 * dt;
                tl = TurnToward(pl.PT, tl, maxA); sl = TurnToward(pl.PS, sl, maxA); fl = TurnToward(pl.PF, fl, maxA);
                // and no one-frame flick: where the plan changes (a step starting or landing, a new pivot), the leg's
                // joints follow over ~25 ms instead of in a single frame (the legs shuddered at every step)
                float k = 1 - MathF.Exp(-dt / 0.025f);
                tl = Quaternion.Normalize(Quaternion.Slerp(pl.PT, tl, k)); sl = Quaternion.Normalize(Quaternion.Slerp(pl.PS, sl, k)); fl = Quaternion.Normalize(Quaternion.Slerp(pl.PF, fl, k));
            }
            pl.PT = tl; pl.PS = sl; pl.PF = fl; pl.HasQ = true;
            float wv = Smooth01(pl.W);
            if (s == 0) { res.LThigh = tl; res.LShin = sl; res.LFoot = fl; res.LW = wv; }
            else { res.RThigh = tl; res.RShin = sl; res.RFoot = fl; res.RW = wv; }
            pl.Shown = Vector3.Transform(pivot, toWorld); pl.Shown.Y = Pos.Y; pl.HasShown = true;
        }
        Pose.IK = res;
        if (IKCheck && State == FState.Move && Time > 0) Console.WriteLine($"FEET {Name} t={Sfx.Clock:0.00} v={speed:0.00} lead={lead} last={lastStepFoot} L {plants[0].Mode} far={farOf[0]:0.00} R {plants[1].Mode} far={farOf[1]:0.00}");
    }

    public static string PlantLog = Environment.GetEnvironmentVariable("LB_PLANTLOG");
    public static readonly List<string> PlantTrace = new();
    static Quaternion TurnToward(Quaternion from, Quaternion to, float maxAngle)
    {
        if (Quaternion.Dot(from, to) < 0) to = -to;
        float ang = 2 * MathF.Acos(Math.Clamp(Quaternion.Dot(from, to), -1, 1));
        return ang <= maxAngle || ang < 1e-5f ? to : Quaternion.Normalize(Quaternion.Slerp(from, to, maxAngle / ang));
    }

    /// <summary>Where a step lands: where the foot's home will be when it lands, plus a little further along the
    /// body's travel, so the body then moves over it.</summary>
    static Vector3 SwingTarget(Plant pl, Vector3 home, Vector3 vel) => home + vel * (MathF.Max(0, pl.T - pl.U) + pl.T * 0.25f);

    /// <summary>Two-bone leg: thigh and shin world rotations (body space) that put the ankle at the target, the knee
    /// bending about the thigh's current hinge axis (the knee keeps pointing the way it pointed).</summary>
    static (Quaternion thigh, Quaternion shin) SolveLeg(Vector3 hip, Vector3 target, Quaternion qThigh, float lt, float ls)
    {
        var d = target - hip; float dist = d.Length();
        var D = dist > 1e-5f ? d / dist : -Vector3.UnitY;
        dist = Math.Clamp(dist, MathF.Abs(lt - ls) + 0.02f, (lt + ls) * 0.9995f);
        float cosK = Math.Clamp((lt * lt + ls * ls - dist * dist) / (2 * lt * ls), -1, 1);
        float flex = MathF.PI - MathF.Acos(cosK);                             // knee flexion
        float cosH = Math.Clamp((lt * lt + dist * dist - ls * ls) / (2 * lt * dist), -1, 1);
        float alpha = MathF.Acos(cosH);
        var X = Vector3.Transform(Vector3.UnitX, qThigh);                    // knee hinge axis
        X -= D * Vector3.Dot(X, D);
        if (X.LengthSquared() < 1e-8f) X = Vector3.Cross(D, Vector3.UnitZ);
        X = Vector3.Normalize(X);
        var u = Vector3.Transform(D, Quaternion.CreateFromAxisAngle(X, -alpha));   // hip -> knee
        var Y = -u; var Z = Vector3.Cross(X, Y);
        var m = new Matrix4x4(X.X, X.Y, X.Z, 0, Y.X, Y.Y, Y.Z, 0, Z.X, Z.Y, Z.Z, 0, 0, 0, 0, 1);
        var qT = Quaternion.Normalize(Quaternion.CreateFromRotationMatrix(m));
        var qS = Quaternion.Normalize(qT * Quaternion.CreateFromAxisAngle(Vector3.UnitX, flex));
        return (qT, qS);
    }
}
