using System.Numerics;
using Raylib_cs;
using static Raylib_cs.Raylib;

namespace LastBell;

/// <summary>
/// Test bench: Arjun stands in his guard and does nothing while one gang member at a time hits him with each of
/// their blows, filmed from the side. Logs how his body responds to each hit (head, trunk, whole body, feet).
///   LastBell --autotest 0 60 out/ --lab [--record out/lab.mp4]
/// </summary>
public class HitLab
{
    public static readonly (EKind kind, AttackDef atk, ItemKind? item, float dist, string label)[] Seq =
    {
        (EKind.Thug, AttackDef.EQuick, null, 1.0f, "Jab to the head"),
        (EKind.Thug, AttackDef.EPunch, null, 1.0f, "Cross to the head"),
        (EKind.Brawler, AttackDef.EHeavy, null, 1.1f, "Heavy swing (Pehlwan)"),
        (EKind.Thug, AttackDef.EKick, null, 1.3f, "Kick to the body"),
        (EKind.Stick, AttackDef.EStick, ItemKind.Lathi, 1.5f, "Lathi, overhand"),
        (EKind.Stick, AttackDef.EStick, ItemKind.Pipe, 1.5f, "Steel pipe, overhand"),
        (EKind.Vicky, AttackDef.VHaymaker, null, 1.1f, "Vicky's haymaker"),
    };
    /// <summary>Dodge lab: the same blows, but Arjun reads each one and gets out of the way, then counters -
    /// filmed with the game's own camera (the slow-motion defence shot).</summary>
    public static readonly (EKind kind, AttackDef atk, ItemKind? item, float dist, string label)[] DodgeSeq =
    {
        (EKind.Thug, AttackDef.EQuick, null, 1.1f, "Jab - slip"),
        (EKind.Thug, AttackDef.EPunch, null, 1.1f, "Cross - slip"),
        (EKind.Brawler, AttackDef.EHeavy, null, 1.2f, "Swing - duck"),
        (EKind.Thug, AttackDef.EKick, null, 1.4f, "Kick - step back"),
        (EKind.Stick, AttackDef.EStick, ItemKind.Lathi, 1.6f, "Lathi - side-step"),
        (EKind.Thug, AttackDef.EPunch, null, 1.1f, "Cross - pull back"),
    };
    public bool Dodges, Gait;
    /// <summary>Gait lab: one man walks across in front of a side camera - fighting footwork forward, back, sideways
    /// at the speeds the game uses, then walking, jogging and running freely.</summary>
    public static readonly (string label, bool free, float fwd, float side, float secs)[] GaitSeq =
    {
        ("Footwork forward 0.6 m/s", false, 0.6f, 0, 3), ("Footwork back 0.6 m/s", false, -0.6f, 0, 3),
        ("Footwork sideways 0.8 m/s", false, 0, 0.8f, 3), ("Footwork forward 1.4 m/s", false, 1.4f, 0, 3),
        ("Footwork back 1.8 m/s", false, -1.8f, 0, 3), ("Footwork back 2.7 m/s", false, -2.7f, 0, 3),
        ("Walk 0.7 m/s", true, 0.7f, 0, 3), ("Walk 1.4 m/s", true, 1.4f, 0, 3),
        ("Jog 3 m/s", true, 3f, 0, 3), ("Run 5 m/s", true, 5f, 0, 2.6f),
    };
    int gi = -1; float gt; Enemy walker;
    static readonly float GaitLong = Environment.GetEnvironmentVariable("LB_GAIT_LONG") is { } gl ? float.Parse(gl) : 1f;
    (EKind kind, AttackDef atk, ItemKind? item, float dist, string label)[] S => Dodges ? DodgeSeq : Seq;
    bool dodged, countered;
    public const float Phase = 3.4f;
    public int Index = -1;
    float phaseT;
    Enemy cur;
    bool swung;
    public string Label => Gait ? (gi >= 0 && gi < GaitSeq.Length ? GaitSeq[gi].label : "") : Index >= 0 && Index < S.Length ? S[Index].label : "";
    public bool Finished => Gait ? gi >= GaitSeq.Length : Index >= S.Length;

    void UpdateGait(Game g, float dt)
    {
        g.IntroT = MathF.Max(g.IntroT, 3f); g.TimeLeft = 170;
        if (gi >= GaitSeq.Length) return;
        gt += dt;
        if (gi < 0 || gt > GaitSeq[gi].secs * GaitLong)
        {
            gi++; gt = 0;
            if (gi >= GaitSeq.Length) return;
            var (_, free, fwd, side, secs) = GaitSeq[gi];
            float sp = MathF.Sqrt(fwd * fwd + side * side);
            // across the room along X, facing +X when going forward (sideways: facing -Z, moving +X)
            float facing = side != 0 ? -MathF.PI / 2 * 0 + MathF.PI : fwd >= 0 ? MathF.PI / 2 : -MathF.PI / 2;
            var dirX = new Vector3(1, 0, 0);
            var start = new Vector3(-sp * secs * GaitLong * 0.5f, 0, 3.2f);
            walker = g.LabEnemy(EKind.Thug, null, start, facing);
            walker.LabFree = free; walker.LabVel = dirX * sp;
            g.Hero.Pos = new Vector3(0, 0, -4); g.Hero.Facing = 0;
        }
        var w = walker.Pos;
        g.LabCam = new Camera3D(w + new Vector3(0, 0.95f, -3.4f), w + new Vector3(0, 0.85f, 0), Vector3.UnitY, 40, CameraProjection.Perspective);
    }
    float PhaseLen => Dodges ? 5.0f : Phase;

    // reaction measurement
    readonly Matrix4x4[] pre = new Matrix4x4[Skin.BoneCount];
    bool havePre, measuring;
    float hitT, lastHit = -99;
    float maxHeadAng, maxTrunkAng, maxHeadMove, maxFeet, minMargin;
    Vector3 com0;
    readonly List<string> log;
    string hitInfo;

    public HitLab(List<string> log) { this.log = log; }

    public void Update(Game g, float dt)
    {
        if (Gait) { UpdateGait(g, dt); return; }
        var hero = g.Hero;
        g.IntroT = MathF.Max(g.IntroT, 3f);
        g.TimeLeft = 170;
        phaseT += dt;
        if (Index < 0 || (phaseT > PhaseLen && !g.DodgeCineActive))
        {
            Finish();
            Index++; phaseT = 0; swung = false; dodged = countered = false;
            if (Finished) return;
            var (kind, atk, item, dist, _) = S[Index];
            hero.HP = hero.MaxHP; hero.Balance = hero.BalanceMax; hero.Stamina = 100; hero.Knock = Vector3.Zero;
            if (hero.State != FState.Idle) hero.SetState(FState.Idle);
            cur = g.LabEnemy(kind, item, hero.Pos + hero.Fwd * dist, hero.Facing + MathF.PI);
        }
        // hold Arjun facing his attacker until the blow is under way
        if (!swung) hero.Facing = U.YawTo(hero.Pos, cur.Pos);
        if (!swung && phaseT > 0.7f && cur.State is FState.Idle or FState.Move)
        {
            cur.LockTarget = hero; cur.StartAttack(S[Index].atk); swung = true;
        }
        if (Dodges) { g.LabCam = null; return; }
        // side-on camera on the pair
        var mid = (hero.Pos + cur.Pos) * 0.5f;
        var side = U.Right(U.YawTo(hero.Pos, cur.Pos));
        g.LabCam = new Camera3D(mid + side * 3.6f + new Vector3(0, 1.25f, 0), mid + new Vector3(0, 0.95f, 0), Vector3.UnitY, 42, CameraProjection.Perspective);
    }

    /// <summary>Dodge lab input: dodge as the blow is about to land (pull back: stick held back), then counter.</summary>
    public InputFrame Input(Game g)
    {
        if (Gait) return new InputFrame();
        var f = new InputFrame();
        if (!Dodges || cur == null) return f;
        var hero = g.Hero;
        if (!dodged && cur.State == FState.Attack && cur.Atk != null)
        {
            float eta = (cur.Atk.Startup - cur.AtkT) / MathF.Max(0.2f, cur.AtkSpeed);
            if (eta < 0.2f && eta > 0.03f)
            {
                f.Dodge = true; dodged = true;
                if (S[Index].label.Contains("pull back"))
                {   // stick held away from him: pull back instead of slipping
                    var camF = U.Dir(g.Cam.Yaw); var camR = U.Right(g.Cam.Yaw); var away = -hero.Fwd;
                    f.Move = new Vector2(Vector3.Dot(away, camR), Vector3.Dot(away, camF));
                }
            }
        }
        if (dodged && !countered && hero.State == FState.Dodge && hero.StateT > hero.DodgeTime * 0.6f) { f.Light = true; countered = true; }
        return f;
    }

    /// <summary>Called after each drawn frame (bones are fresh).</summary>
    public void Measure(Game g)
    {
        if (Gait) return;
        var hero = g.Hero;
        if (hero.LastHitTime != lastHit && havePre)
        {
            lastHit = hero.LastHitTime;
            Finish();
            measuring = true; hitT = hero.Time;
            maxHeadAng = maxTrunkAng = maxHeadMove = maxFeet = 0; minMargin = 9;
            com0 = Rig.CentreOfMass(pre);
            var J = hero.LastImpulse;
            hitInfo = $"{Label}: state={hero.State} J={J.Length():0.0} N·s knock={hero.Knock.Length():0.00} m/s stun={hero.StunTime:0.00}s";
        }
        if (measuring)
        {
            var b = hero.Bones;
            float Ang(Vector3 a, Vector3 c) => MathF.Acos(Math.Clamp(Vector3.Dot(Vector3.Normalize(a), Vector3.Normalize(c)), -1, 1)) * 57.3f;
            // head: rotation of the head relative to the chest; trunk: chest relative to the pelvis + pelvis to world
            maxHeadAng = MathF.Max(maxHeadAng, Ang(Vector3.TransformNormal(Vector3.UnitZ, b[Skin.Head]), Vector3.TransformNormal(Vector3.UnitZ, pre[Skin.Head])));
            maxTrunkAng = MathF.Max(maxTrunkAng, Ang(Vector3.TransformNormal(Vector3.UnitY, b[Skin.Chest]), Vector3.TransformNormal(Vector3.UnitY, pre[Skin.Chest])));
            var hp = Rig.SegmentCentre(b, Skin.Head) - Rig.SegmentCentre(b, Skin.Pelvis);
            var hp0 = Rig.SegmentCentre(pre, Skin.Head) - Rig.SegmentCentre(pre, Skin.Pelvis);
            maxHeadMove = MathF.Max(maxHeadMove, (hp - hp0).Length());
            float feet = MathF.Max(U.Flat(b[Skin.LFoot].Translation - pre[Skin.LFoot].Translation).Length(), U.Flat(b[Skin.RFoot].Translation - pre[Skin.RFoot].Translation).Length());
            maxFeet = MathF.Max(maxFeet, feet);
            if (!float.IsNaN(hero.StaticMargin)) minMargin = MathF.Min(minMargin, hero.StaticMargin);
            if (hero.Time - hitT > 0.8f) Finish();
        }
        else if (hero.State is FState.Idle) { Array.Copy(hero.Bones, pre, Skin.BoneCount); havePre = true; }
    }

    void Finish()
    {
        if (!measuring) return;
        measuring = false;
        log.Add($"hit {hitInfo} | head turned {maxHeadAng:0} deg, head moved {maxHeadMove * 100:0} cm vs hips, trunk tilted {maxTrunkAng:0} deg, feet moved {maxFeet * 100:0} cm, worst balance margin {minMargin * 100:0} cm");
    }
}

/// <summary>Balance statistics per fighter role and state (centre of mass vs. the base of support).</summary>
public static class BalanceLog
{
    public static bool On = Environment.GetEnvironmentVariable("LB_BALANCE") == "1";
    class Acc { public int N, Out, OutDyn; public float Sum, Worst = 9; public string WorstAt = ""; }
    static readonly SortedDictionary<string, Acc> acc = new();

    public static void Add(Fighter f, float stat, float dyn, float speed, int feet)
    {
        if (f.State is FState.Fall or FState.Down or FState.KO or FState.GetUp or FState.Falling or FState.Grabbed) return;
        string role = f is Player ? "Arjun" : f is Enemy e ? (e.IsBoss ? "Vicky" : e.Kind.ToString()) : "Master";
        string st = f.State == FState.Attack && f.Atk != null ? "Attack." + f.Atk.Kind : f.State == FState.Dodge && f is Player p ? "Dodge." + p.DodgeType : f.State.ToString();
        string key = $"{role,-8} {st,-22} {(feet == 2 ? "both feet" : "one foot ")} {(speed > 0.6f ? "moving" : "still")}";
        if (!acc.TryGetValue(key, out var a)) acc[key] = a = new Acc();
        a.N++; a.Sum += stat;
        if (stat < -0.02f) a.Out++;
        if (dyn < -0.05f) a.OutDyn++;
        if (stat < a.Worst) { a.Worst = stat; a.WorstAt = $"t={f.Time:0.0}"; }
    }

    public static void Dump(List<string> log)
    {
        // summary per role: planted on both feet (must be balanced) vs one foot (gait, kicks, steps)
        foreach (var role in acc.Keys.Select(k => k.Split(' ')[0]).Distinct())
            foreach (var feet in new[] { "both feet", "one foot " })
            {
                var sel = acc.Where(kv => kv.Key.StartsWith(role + " ") && kv.Key.Contains(feet)).Select(kv => kv.Value).ToList();
                int n = sel.Sum(a => a.N), o = sel.Sum(a => a.Out);
                if (n > 0) log.Add($"balance summary {role,-8} {feet}: {n,6} frames, centre of mass outside the feet {100f * o / n:0.0}%");
            }
        log.Add("balance (centre of mass over the feet): frames, % outside the base of support (>2 cm), % XCoM outside (>5 cm), mean / worst margin cm");
        foreach (var (k, a) in acc)
            log.Add($"  {k} n={a.N,5} out={100f * a.Out / a.N,5:0}% xcom-out={100f * a.OutDyn / a.N,5:0}% mean={100 * a.Sum / a.N,6:0.0} worst={100 * a.Worst,6:0.0} ({a.WorstAt})");
    }
}
