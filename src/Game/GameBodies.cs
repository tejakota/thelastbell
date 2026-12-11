using System.Numerics;

namespace LastBell;

/// <summary>
/// Bodies are masses: no two may occupy the same space, standing, falling, lying or getting up.
/// Each body is its mesh-fitted ellipsoids (head, neck, chest, belly, hips, arms, hands, thighs, shins, feet - see
/// Rig.BodyShapes), each ellipsoid filled with a row of spheres along its long axis. Where two bodies overlap they are
/// pushed apart horizontally along the contact normals. Who moves follows the masses and the friction holding them: a
/// body lying on the floor is held by friction along its whole length and moves least; one getting up a little more;
/// a standing man is moved by the rest. A fist or foot meeting a body in a blow only reaches the surface
/// (SolidLimbs), so blows still land.
/// </summary>
public partial class Game
{
    struct Ball { public Vector3 C; public float R; public int Bone; }
    static readonly Dictionary<Fighter, List<Ball>> balls = new();
    static readonly List<Rig.Shape> shapeTmp = new();
    static readonly List<(Vector3 c, float r, int bone)> tmpBalls = new();

    /// <summary>Deepest overlap between two bodies found in the last pass (metres) - for the tests.</summary>
    public static float WorstBodyOverlap, LastBodyOverlap;
    public static string WorstBodyPair = "";

    static List<Ball> BallsOf(Fighter f)
    {
        if (!balls.TryGetValue(f, out var list)) balls[f] = list = new List<Ball>();
        list.Clear();
        shapeTmp.Clear();
        Rig.BodyShapes(f.Bones, f.Scale, shapeTmp, false);
        foreach (var s in shapeTmp)
        {
            tmpBalls.Clear(); Rig.ToBalls(s, tmpBalls);
            foreach (var (c, r, bone) in tmpBalls) list.Add(new Ball { C = c, R = r, Bone = bone });
        }
        return list;
    }

    /// <summary>How easily a body is moved sideways: lying on the floor it is held along its whole length.</summary>
    static float Mobility(Fighter f) => f.State switch
    {
        // a body lying on the floor is held along its whole length: men standing over it are moved off it, the body
        // does not glide across the floor as they walk into it (0.08 let a body drift a metre in a crowded fight)
        FState.Down or FState.KO => 0.015f,
        FState.Fall => 0.3f,
        FState.GetUp => 0.5f,
        _ => f is MasterNpc ? 0.15f : 1f,
    } / MathF.Max(0.5f, f.Mass / 68f);

    /// <summary>Test: the deepest overlap between any two bodies as drawn now (after separation), and who.</summary>
    public (float depth, string who) MeasureBodyOverlap()
    {
        var list = Fighters.Where(f => !f.Removed && f.HasBones && f.State is not (FState.Grabbed or FState.Falling)).ToList();
        float worst = 0; string who = "";
        for (int i = 0; i < list.Count; i++)
            for (int j = i + 1; j < list.Count; j++)
            {
                var a = list[i]; var b = list[j];
                if (U.FlatDist(a.Pos, b.Pos) > 2.2f * MathF.Max(a.Scale, b.Scale)) continue;
                var A = BallsOf(a).ToArray(); var B = BallsOf(b);
                foreach (var p in A) foreach (var q in B)
                {
                    float pen = p.R + q.R - (p.C - q.C).Length();
                    if (pen > worst) { worst = pen; who = $"{a.Name} {a.State} {Skin.BoneNames[p.Bone]} / {b.Name} {b.State} {Skin.BoneNames[q.Bone]}"; }
                    if (pen > 0.03f) { string k = Part(p.Bone) + "-" + Part(q.Bone); OverlapParts[k] = OverlapParts.GetValueOrDefault(k) + 1; }
                }
            }
        return (worst, who);
    }

    public static readonly Dictionary<string, int> OverlapParts = new();
    static string Part(int b) => b == Skin.LHand || b == Skin.RHand || b == Skin.LFore || b == Skin.RFore || b == Skin.LUp || b == Skin.RUp ? "arm"
        : b == Skin.LFoot || b == Skin.RFoot || b == Skin.LShin || b == Skin.RShin ? "lowerleg" : b == Skin.LThigh || b == Skin.RThigh ? "thigh" : "trunk/head";

    /// <summary>All the bodies' limbs against all the other bodies, on this frame's poses, twice round so each
    /// adjustment is seen by the others (independent of the order they are drawn in).</summary>
    void SolveContacts()
    {
        var list = Fighters.Where(f => !f.Removed && f.State is not FState.Falling).ToList();
        foreach (var f in list) f.RefreshBones();
        Rig.EvalBudget = Rig.SolverOld ? int.MaxValue : Rig.EvalBudgetPerFrame;      // skeleton checks for the whole crowd this frame (~1.5 ms on a slow machine)
        // the second pass is for bodies whose neighbours moved their limbs in the first: a man with nobody within
        // reach has only walls and crates to clear, which the first pass already did
        var crowded = new bool[list.Count];
        for (int i = 0; i < list.Count; i++)
            for (int j = 0; j < list.Count; j++)
                if (i != j && U.FlatDist(list[i].Pos, list[j].Pos) < 2.2f * MathF.Max(list[i].Scale, list[j].Scale)) { crowded[i] = true; break; }
        for (int pass = 0; pass < 2; pass++)
            for (int fi = 0; fi < list.Count; fi++)
            {
                if (pass == 1 && !crowded[fi]) continue;
                var f = list[fi];
                Rig.Obstacles.Clear();
                foreach (var o in list)
                    if (o != f && U.FlatDist(o.Pos, f.Pos) < 2.2f * MathF.Max(o.Scale, f.Scale))
                        Rig.BodyShapes(o.Bones, o.Scale, Rig.Obstacles, false);
                f.SolveLimbs();
            }
        Rig.Obstacles.Clear();
        Rig.EvalBudget = int.MaxValue;
    }

    static bool Low(Fighter f) => f.State is FState.Down or FState.KO or FState.Fall or FState.GetUp;

    void SeparateBodies()
    {
        var list = Fighters.Where(f => !f.Removed && f.HasBones && f.State is not (FState.Grabbed or FState.Falling)).ToList();
        LastBodyOverlap = 0;
        for (int pass = 0; pass < 6; pass++)
        {
            bool any = false;
            for (int i = 0; i < list.Count; i++)
                for (int j = i + 1; j < list.Count; j++)
                {
                    var a = list[i]; var b = list[j];
                    if (U.FlatDist(a.Pos, b.Pos) > 2.2f * MathF.Max(a.Scale, b.Scale)) continue;
                    var A = BallsOf(a); var B = BallsOf(b);
                    Vector3 dir = Vector3.Zero; float deepest = 0;
                    foreach (var p in A)
                        foreach (var q in B)
                        {
                            var d = p.C - q.C; float l = d.Length(), pen = p.R + q.R - l;
                            if (pen <= 0) continue;
                            var h = new Vector3(d.X, 0, d.Z);
                            if (h.LengthSquared() < 1e-6f) h = U.Flat(a.Pos - b.Pos);
                            if (h.LengthSquared() < 1e-6f) h = Vector3.UnitX;
                            dir += Vector3.Normalize(h) * pen;
                            deepest = MathF.Max(deepest, pen);
                        }
                    if (deepest <= 0.005f) continue;
                    any = true;
                    if (pass == 0)
                    {
                        LastBodyOverlap = MathF.Max(LastBodyOverlap, deepest);
                        if (deepest > WorstBodyOverlap) { WorstBodyOverlap = deepest; WorstBodyPair = $"{a.Name} ({a.State}) / {b.Name} ({b.State})"; }
                    }
                    if (dir.LengthSquared() < 1e-8f) dir = U.Flat(a.Pos - b.Pos);
                    dir = Vector3.Normalize(dir);
                    // the horizontal distance that removes the deepest overlap along this direction
                    var push = dir * (deepest + 0.005f);
                    float ma = Mobility(a), mb = Mobility(b), s = ma + mb;
                    a.Pos += push * (ma / s); b.Pos -= push * (mb / s);
                    // the bones move with them (until they are drawn again)
                    a.ShiftBones(push * (ma / s)); b.ShiftBones(-push * (mb / s));
                }
            if (!any) break;   // every pair apart: a crowd of three or four pushing on each other settles in a few rounds
        }
    }
}
