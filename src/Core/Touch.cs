using System.Numerics;
using Raylib_cs;
using static Raylib_cs.Raylib;

namespace LastBell;

/// <summary>
/// On-screen touch controls for the Android build. Drawn on top of the game every frame
/// (from GameUI.Draw, just before EndDrawing) and merged into the InputFrame (from Inp.Read).
///
/// Fight mode: left thumb-stick (move), right cluster: PUNCH / KICK (big), DODGE, BLOCK (hold),
/// SPRINT (hold), INTERACT; drag anywhere else to move the camera; PAUSE icon top-right.
/// Menu mode: the stick becomes a D-pad, and CONFIRM / BACK buttons replace the action cluster.
/// On desktop this class compiles to empty stubs, so the game is byte-for-byte unchanged there.
/// </summary>
public static class Touch
{
#if LASTBELL_ANDROID
    // ---------------------------------------------------------------- state
    const float Dead = 0.24f;          // thumb-stick dead-zone (fraction of its radius)
    const int MaxPts = 8;

    static Vector2[] prev = new Vector2[MaxPts];
    static bool[] had = new bool[MaxPts];

    // transient per-frame state, reset at each Read/Frame call
    static bool tLight, tHeavy, tDodge, tInteract, tPause, tConfirm, tBack;
    static bool tBlockHeld, tSprintHeld;
    static float tCamYaw, tCamPitch;
    static Vector2 tMove;
    static bool tUp, tDown, tLeft, tRight;
    static bool menuMode;             // remembers which layout to draw

    // ---------------------------------------------------------------- layout helpers
    static float S => MathF.Min(GetScreenWidth(), GetScreenHeight());

    static Vector2 StickPos => new(GetScreenWidth() * 0.175f, GetScreenHeight() * 0.76f);
    static float StickR => S * 0.155f;

    static Vector2 BtnPos(int i)   // big two buttons, then smaller ones
    {
        float w = GetScreenWidth(), h = GetScreenHeight();
        return i switch
        {
            0 => new Vector2(w * 0.845f, h * 0.74f),   // PUNCH
            1 => new Vector2(w * 0.955f, h * 0.575f),  // KICK
            2 => new Vector2(w * 0.745f, h * 0.845f),  // DODGE
            3 => new Vector2(w * 0.935f, h * 0.875f),  // BLOCK (hold)
            4 => new Vector2(w * 0.845f, h * 0.5f),    // SPRINT (hold)
            5 => new Vector2(w * 0.745f, h * 0.64f),   // INTERACT
            6 => new Vector2(w * 0.5f, h * 0.90f),     // menu CONFIRM
            7 => new Vector2(w * 0.5f, h * 0.75f),     // menu BACK
            _ => new Vector2(w * 0.955f, h * 0.055f),  // PAUSE
        };
    }

    static float BtnR(int i) => i switch
    {
        0 or 1 => S * 0.075f,
        6 or 7 => S * 0.06f,
        _ => S * 0.05f,
    };

    static bool InCircle(Vector2 p, int i) => Vector2.Distance(p, BtnPos(i)) < BtnR(i) * 1.28f;

    // ---------------------------------------------------------------- per-frame read (called from Inp.Read)
    public static void Frame(ref InputFrame f, bool fightMode, ref float mx, ref float my)
    {
        menuMode = !fightMode;
        tLight = tHeavy = tDodge = tInteract = tPause = tConfirm = tBack = false;
        tBlockHeld = tSprintHeld = false;
        tCamYaw = tCamPitch = 0;
        tMove = Vector2.Zero;
        tUp = tDown = tLeft = tRight = false;

        int n = GetTouchPointCount();
        if (n > 0)
        {
            float stickR = StickR;
            Vector2 stick = StickPos;
            bool stickTaken = false;

            for (int i = 0; i < n && i < MaxPts; i++)
            {
                Vector2 p = GetTouchPosition(i);
                float d = Vector2.Distance(p, stick);

                // ---------------- thumb-stick (or menu D-pad) ----------------
                if (!stickTaken && d < stickR * 1.9f)
                {
                    stickTaken = true;
                    float len = d / stickR;
                    if (len > Dead)
                    {
                        float e = MathF.Min((len - Dead) / (1 - Dead), 1f);
                        Vector2 v = Vector2.Normalize(p - stick) * e;
                        if (fightMode)
                        {
                            mx += v.X;
                            my -= v.Y;                      // screen up = forward
                        }
                        else
                        {
                            tUp = v.Y < -0.45f; tDown = v.Y > 0.45f;
                            tLeft = v.X < -0.45f; tRight = v.X > 0.45f;
                        }
                    }
                    continue;
                }

                // ---------------- action / menu buttons ----------------
                if (fightMode)
                {
                    if (InCircle(p, 0)) tLight = true;
                    else if (InCircle(p, 1)) tHeavy = true;
                    else if (InCircle(p, 2)) tDodge = true;
                    else if (InCircle(p, 3)) tBlockHeld = true;
                    else if (InCircle(p, 4)) tSprintHeld = true;
                    else if (InCircle(p, 5)) tInteract = true;
                    else if (InCircle(p, 8)) tPause = true;
                }
                else
                {
                    if (InCircle(p, 6)) tConfirm = true;
                    else if (InCircle(p, 7)) tBack = true;
                }

                // ---------------- camera drag (fight mode, upper screen) ----------------
                if (fightMode && p.Y < GetScreenHeight() * 0.62f)
                {
                    if (had[i]) { tCamYaw -= (p.X - prev[i].X) * 0.0035f; tCamPitch += (p.Y - prev[i].Y) * 0.0026f; }
                }
                if (i < MaxPts) { prev[i] = p; had[i] = true; }
            }
        }
        for (int i = n; i < MaxPts; i++) had[i] = false;

        // merge into the input frame
        f.Light |= tLight; f.Heavy |= tHeavy; f.Dodge |= tDodge; f.Interact |= tInteract;
        f.BlockHeld |= tBlockHeld; f.Sprint |= tSprintHeld;
        f.Pause |= tPause; f.Confirm |= tConfirm; f.Back |= tBack;
        f.Up |= tUp; f.Down |= tDown; f.Left |= tLeft; f.Right |= tRight;
        f.CamYaw += tCamYaw; f.CamPitch += tCamPitch;
    }

    // ---------------------------------------------------------------- overlay drawing (called from GameUI.Draw)
    public static void Draw()
    {
        float s = S;
        int a = 66, a2 = 40;                       // overlay alphas
        Color back = new(18, 20, 26, a);
        Color edge = new(235, 235, 245, a + 30);

        // thumb-stick
        Vector2 st = StickPos; float r = StickR;
        DrawCircle((int)st.X, (int)st.Y, r, back);
        DrawCircleLines((int)st.X, (int)st.Y, r, edge);
        DrawCircleLines((int)st.X, (int)st.Y, r * 0.45f, new(edge.R, edge.G, edge.B, (byte)(edge.A - 10)));

        void Btn(int i, string label, bool held, Color accent)
        {
            Vector2 p = BtnPos(i); float br = BtnR(i);
            Color fill = held ? new Color(accent.R, accent.G, accent.B, (byte)120) : back;
            DrawCircle((int)p.X, (int)p.Y, br, fill);
            DrawCircleLines((int)p.X, (int)p.Y, br, held ? accent : edge);
            int fs = (int)(br * 0.62f);
            int tw = MeasureText(label, fs);
            DrawText(label, (int)(p.X - tw / 2f), (int)(p.Y - fs / 2f), fs, new Color((byte)240, (byte)240, (byte)250, (byte)210));
        }

        if (menuMode)
        {
            Btn(6, "OK", tConfirm, new Color((byte)120, (byte)220, (byte)130, (byte)255));
            Btn(7, "BACK", tBack, new Color((byte)230, (byte)140, (byte)120, (byte)255));
        }
        else
        {
            Btn(0, "PUNCH", tLight, new Color((byte)230, (byte)190, (byte)90, (byte)255));
            Btn(1, "KICK", tHeavy, new Color((byte)230, (byte)140, (byte)120, (byte)255));
            Btn(2, "DODGE", tDodge, new Color((byte)140, (byte)190, (byte)240, (byte)255));
            Btn(3, "BLOCK", tBlockHeld, new Color((byte)170, (byte)170, (byte)220, (byte)255));
            Btn(4, "RUN", tSprintHeld, new Color((byte)140, (byte)220, (byte)190, (byte)255));
            Btn(5, "USE", tInteract, new Color((byte)200, (byte)200, (byte)200, (byte)255));
            Btn(8, "II", tPause, edge);
            if (s > 0) DrawText("drag upper screen = camera", (int)(GetScreenWidth() * 0.03f), (int)(GetScreenHeight() * 0.045f),
                (int)(s * 0.022f), new Color((byte)255, (byte)255, (byte)255, (byte)60));
        }
    }

#else
    // ---------------- desktop stubs: zero behaviour, same call sites ----------------
    public static void Frame(ref InputFrame f, bool fightMode, ref float mx, ref float my) { }
    public static void Draw() { }
#endif
}
