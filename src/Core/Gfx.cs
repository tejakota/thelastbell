using System.Numerics;
using Raylib_cs;
using static Raylib_cs.Raylib;

namespace LastBell;

public struct PLight
{
    public Vector3 Pos; public float Radius; public Color Col; public float Intensity;
    public PLight(Vector3 p, float r, Color c, float i) { Pos = p; Radius = r; Col = c; Intensity = i; }
}

/// <summary>Lighting environment of an arena.</summary>
public class Env
{
    public Color SkyTop = U.C(90, 110, 150), SkyBottom = U.C(180, 190, 200);
    public Vector3 SunDir = Vector3.Normalize(new Vector3(-0.4f, -0.8f, -0.3f));
    public Color SunCol = U.C(255, 245, 230); public float SunPower = 1f;
    public Color AmbSky = U.C(120, 130, 150), AmbGround = U.C(70, 60, 50);
    public Color Fog = U.C(180, 190, 200); public float FogDensity = 0.01f;
    public List<PLight> Lights = new();
}

/// <summary>
/// All 3D drawing goes through here: a lit unit cube / sphere / cylinder / cone, drawn with
/// DrawModelEx so that they respect the rlgl matrix stack (used for character rigs and props).
/// </summary>
public static unsafe class Gfx
{
    public static Shader Lit;
    public static Model MCube, MBall, MCyl, MCone;
    static int lViewPos, lSunDir, lSunCol, lSky, lGround, lFog, lFogD, lLPos, lLCol, lLCount, lSurf, lFlash;
    static int curSurf = -1; static float curFlash = -1;
    public static Vector3 CamPos;
    /// <summary>When set, primitive draw calls are skipped (used to capture bone frames without drawing).</summary>
    public static bool Suppress;
    static Material matLit, matDepth;

    public static void DrawSkinMesh(Mesh mesh, float flash)
    {
        Flash(flash);
        Rlgl.DisableBackfaceCulling();
        DrawMesh(mesh, InShadowPass ? matDepth : matLit, Matrix4x4.Identity);
        Rlgl.EnableBackfaceCulling();
        Flash(0);
    }

    // surface ids (see Shaders.Fs)
    public const int Plain = 0, Concrete = 1, Grass = 2, Tiles = 3, Asphalt = 4, Planks = 5, Dirt = 6,
        Brick = 7, Metal = 8, Unlit = 9, NightWindows = 11, DayWindows = 12;

#if LASTBELL_ANDROID
    /// <summary>The game's shaders are written in desktop GLSL 330; Android's GLES 3.0 speaks
    /// nearly the same language, but needs its own version header and an explicit float precision.</summary>
    static string FixGlsl(string src)
    {
        src = src.Replace("#version 330\n", "#version 300 es\nprecision highp float;\n");
        src = src.Replace("uniform sampler2D shadowMap;", "uniform highp sampler2D shadowMap;");
        return src;
    }
#else
    static string FixGlsl(string src) => src;
#endif

    public static void Init()
    {
        Lit = LoadShaderFromMemory(FixGlsl(Shaders.Vs), FixGlsl(Shaders.Fs));
        Lit.Locs[(int)ShaderLocationIndex.MatrixModel] = GetShaderLocation(Lit, "matModel");
        Lit.Locs[(int)ShaderLocationIndex.MatrixNormal] = GetShaderLocation(Lit, "matNormal");
        lViewPos = GetShaderLocation(Lit, "viewPos");
        lSunDir = GetShaderLocation(Lit, "sunDir");
        lSunCol = GetShaderLocation(Lit, "sunColor");
        lSky = GetShaderLocation(Lit, "ambSky");
        lGround = GetShaderLocation(Lit, "ambGround");
        lFog = GetShaderLocation(Lit, "fogColor");
        lFogD = GetShaderLocation(Lit, "fogDensity");
        lLPos = GetShaderLocation(Lit, "lightPos");
        lLCol = GetShaderLocation(Lit, "lightCol");
        lLCount = GetShaderLocation(Lit, "lightCount");
        lSurf = GetShaderLocation(Lit, "surface");
        lFlash = GetShaderLocation(Lit, "flash");

        MCube = Make(GenMeshCube(1, 1, 1));
        MBall = Make(GenMeshSphere(0.5f, 10, 14));
        MCyl = Make(GenMeshCylinder(0.5f, 1f, 16));
        MCone = Make(GenMeshCone(0.5f, 1f, 16));
        for (int i = 0; i < TaperRatios.Length; i++) MTaper[i] = Make(MakeTaper(TaperRatios[i]));

        Depth = LoadShaderFromMemory(FixGlsl(Shaders.DepthVs), FixGlsl(Shaders.DepthFs));
        matLit = LoadMaterialDefault(); matLit.Shader = Lit;
        matDepth = LoadMaterialDefault(); matDepth.Shader = Depth;
        lLightVP = GetShaderLocation(Lit, "lightVP");
        lShadowMap = GetShaderLocation(Lit, "shadowMap");
        lShadowOn = GetShaderLocation(Lit, "shadowOn");
        SetShadowRes(Settings.Shadows);
    }

    /// <summary>(Re)creates the shadow map at the given size; 0 = shadows off.</summary>
    public static void SetShadowRes(int res)
    {
        ShadowsEnabled = res > 0;
        if (res <= 0 || res == ShadowRes && ShadowsReady) return;
        if (shadowRT.Id > 0) { Rlgl.UnloadFramebuffer(shadowRT.Id); Rlgl.UnloadTexture(shadowRT.Texture.Id); Rlgl.UnloadTexture(shadowRT.Depth.Id); ShadowsReady = false; }
        ShadowRes = res;
        shadowRT = new RenderTexture2D();
        shadowRT.Id = Rlgl.LoadFramebuffer();
        shadowRT.Texture.Width = ShadowRes; shadowRT.Texture.Height = ShadowRes;
        if (shadowRT.Id > 0)
        {
            Rlgl.EnableFramebuffer(shadowRT.Id);
            // a colour attachment keeps the framebuffer complete on every driver (clears are skipped on depth-only FBOs on some)
            // GLES 3 (Android): raylib uploads GRAYSCALE as GL_LUMINANCE, which is not colour-renderable there, so the
            // framebuffer comes back incomplete and shadows silently switch off. RGBA8 is renderable everywhere.
#if LASTBELL_ANDROID
            const PixelFormat colFmt = PixelFormat.UncompressedR8G8B8A8;
#else
            const PixelFormat colFmt = PixelFormat.UncompressedGrayscale;
#endif
            shadowRT.Texture.Id = Rlgl.LoadTexture(null, ShadowRes, ShadowRes, colFmt, 1);
            shadowRT.Texture.Mipmaps = 1; shadowRT.Texture.Format = colFmt;
            Rlgl.FramebufferAttach(shadowRT.Id, shadowRT.Texture.Id, 0, 100, 0);
            shadowRT.Depth.Id = Rlgl.LoadTextureDepth(ShadowRes, ShadowRes, 0);
            shadowRT.Depth.Width = ShadowRes; shadowRT.Depth.Height = ShadowRes; shadowRT.Depth.Mipmaps = 1;
            shadowRT.Depth.Format = (PixelFormat)19;
            Rlgl.FramebufferAttach(shadowRT.Id, shadowRT.Depth.Id, 100, 100, 0);
            ShadowsReady = Rlgl.FramebufferComplete(shadowRT.Id);
            Rlgl.DisableFramebuffer();
        }
    }

    // ---------------------------------------------------------------- shadow mapping
    /// <summary>The shadow map's size (Settings: off / 1024 / 2048 / 4096).</summary>
    public static int ShadowRes;
    public static Shader Depth;
    public static bool ShadowsReady, ShadowsEnabled = true, InShadowPass;
    static RenderTexture2D shadowRT;
    static int lLightVP, lShadowMap, lShadowOn;
    static Matrix4x4 lightVP;

    static void SwapShader(Shader sh)
    {
        MCube.Materials[0].Shader = sh; MBall.Materials[0].Shader = sh; MCyl.Materials[0].Shader = sh; MCone.Materials[0].Shader = sh;
        for (int i = 0; i < MTaper.Length; i++) MTaper[i].Materials[0].Shader = sh;
    }

    /// <summary>Start rendering casters into the shadow map, from the sun's direction, covering a square of 'extent' metres around 'center'.</summary>
    public static bool BeginShadowPass(Env e, Vector3 center, float extent)
    {
        if (!ShadowsReady || !ShadowsEnabled) return false;
        var dir = Vector3.Normalize(e.SunDir);
        var up = MathF.Abs(dir.Y) > 0.97f ? Vector3.UnitZ : Vector3.UnitY;
        var cam = new Camera3D(center - dir * 45f, center, up, extent, CameraProjection.Orthographic);
        // unbind the shadow map from its sampler slot: rendering into a bound texture is a feedback loop
        Rlgl.ActiveTextureSlot(10);
        Rlgl.DisableTexture();
        Rlgl.ActiveTextureSlot(0);
        BeginTextureMode(shadowRT);
        Rlgl.EnableDepthTest();
        Rlgl.EnableDepthMask();
        Rlgl.ClearScreenBuffers();
        BeginMode3D(cam);
        Rlgl.DrawRenderBatchActive();
        Rlgl.MatrixMode(0x1701);
        Rlgl.LoadIdentity();
        double h = extent / 2.0;
        Rlgl.Ortho(-h, h, -h, h, 1.0, 95.0);
        Rlgl.MatrixMode(0x1700);
        lightVP = Raymath.MatrixMultiply(Rlgl.GetMatrixModelview(), Rlgl.GetMatrixProjection());
        SwapShader(Depth);
        InShadowPass = true;
        return true;
    }

    public static void DebugDrawShadowMap(int x, int y, int size)
    {
        var t = shadowRT.Depth; t.Width = ShadowRes; t.Height = ShadowRes;
        DrawTexturePro(t, new Rectangle(0, 0, ShadowRes, ShadowRes), new Rectangle(x, y, size, size), System.Numerics.Vector2.Zero, 0, Color.White);
    }

    public static void EndShadowPass()
    {
        EndMode3D();
        EndTextureMode();
        SwapShader(Lit);
        InShadowPass = false;
    }

    /// <summary>Bind the shadow map for the main pass (call after Apply, inside BeginDrawing).</summary>
    public static void BindShadows(bool on)
    {
        int enabled = on && ShadowsReady && ShadowsEnabled ? 1 : 0;
        SetShaderValue(Lit, lShadowOn, enabled, ShaderUniformDataType.Int);
        if (enabled == 0) return;
        SetShaderValueMatrix(Lit, lLightVP, lightVP);
        Rlgl.EnableShader(Lit.Id);
        int slot = 10;
        Rlgl.ActiveTextureSlot(slot);
        Rlgl.EnableTexture(shadowRT.Depth.Id);
        Rlgl.SetUniform(lShadowMap, &slot, (int)ShaderUniformDataType.Int, 1);
        Rlgl.ActiveTextureSlot(0);
    }

    static readonly float[] TaperRatios = { 0.5f, 0.6f, 0.7f, 0.8f, 0.9f, 1.0f };
    static readonly Model[] MTaper = new Model[6];

    /// <summary>Cylinder whose top radius is k times the bottom radius (bottom radius 0.5, height 1).</summary>
    static Mesh MakeTaper(float k)
    {
        var m = GenMeshCylinder(0.5f, 1f, 14);
        float dr = 0.5f * (1 - k);
        float ny = dr / MathF.Sqrt(1 + dr * dr), nh = 1 / MathF.Sqrt(1 + dr * dr);
        for (int i = 0; i < m.VertexCount; i++)
        {
            float* v = m.Vertices + i * 3;
            float* n = m.Normals + i * 3;
            if (v[1] > 0.5f) { v[0] *= k; v[2] *= k; }
            if (MathF.Abs(n[1]) < 0.1f) { n[0] *= nh; n[2] *= nh; n[1] = ny; }
        }
        UpdateMeshBuffer(m, 0, m.Vertices, m.VertexCount * 12, 0);
        UpdateMeshBuffer(m, 2, m.Normals, m.VertexCount * 12, 0);
        return m;
    }

    /// <summary>Tapered limb segment from a (radius r0) to b (radius r1), with rounded ends.</summary>
    public static void Taper(Vector3 a, Vector3 b, float r0, float r1, Color col, bool caps = true)
    {
        if (Suppress) return;
        var d = b - a; float len = d.Length();
        if (len < 1e-4f) return;
        if (r1 > r0) { (a, b) = (b, a); (r0, r1) = (r1, r0); d = -d; }
        float k = r1 / r0;
        int best = 0; float bd = 9;
        for (int i = 0; i < TaperRatios.Length; i++) { float dd = MathF.Abs(TaperRatios[i] - k); if (dd < bd) { bd = dd; best = i; } }
        var dir = d / len;
        var axis = Vector3.Cross(Vector3.UnitY, dir);
        float al = axis.Length(), ang;
        if (al < 1e-5f) { axis = Vector3.UnitX; ang = dir.Y > 0 ? 0 : 180; }
        else { axis /= al; ang = MathF.Acos(U.Clamp(Vector3.Dot(Vector3.UnitY, dir), -1, 1)) * 57.29578f; }
        DrawModel(MTaper[best], a, axis, ang, new Vector3(r0 * 2, len, r0 * 2), col);
        if (caps)
        {
            DrawModel(MBall, a, Vector3.UnitY, 0, new Vector3(r0 * 2), col);
            DrawModel(MBall, b, Vector3.UnitY, 0, new Vector3(r0 * k * 2), col);
        }
    }

    static Model Make(Mesh m)
    {
        GiveWhiteColors(ref m);
        var md = LoadModelFromMesh(m);
        md.Materials[0].Shader = Lit;
        return md;
    }

    // ---------------------------------------------------------------- Vector3-free drawing
    // On 64-bit ARM, raylib expects a Vector3 argument as three floats in separate FP registers. The Android
    // build's LLVM AOT compiler passes System.Numerics.Vector3 (a SIMD type to .NET) differently, so raylib
    // read garbage positions, axes and scales: every DrawModelEx shape (ground, walls, props) came out as huge
    // black slabs while the fighters (DrawMesh, a matrix) were fine. So these do raylib's maths here in C#
    // and hand raylib only a matrix (passed by reference on every ABI), exactly as the fighters do.

    /// <summary>raylib's DrawModelEx (scale, then rotate, then translate; tint the diffuse colour), for our one-mesh models.</summary>
    public static void DrawModel(Model model, Vector3 pos, Vector3 axis, float angleDeg, Vector3 scale, Color tint)
    {
        var m = Matrix4x4.CreateScale(scale);
        if (angleDeg != 0)
        {
            float al = axis.Length();
            if (al > 1e-6f) m *= Matrix4x4.CreateFromAxisAngle(axis / al, angleDeg * (MathF.PI / 180f));
        }
        m *= Matrix4x4.CreateTranslation(pos);
        // System.Numerics keeps translation in the bottom row; raylib's Matrix keeps it in the last column
        m = Matrix4x4.Transpose(m);
        var map = &model.Materials[0].Maps[(int)MaterialMapIndex.Albedo];
        var keep = map->Color;
        map->Color = new Color((byte)(keep.R * tint.R / 255), (byte)(keep.G * tint.G / 255), (byte)(keep.B * tint.B / 255), (byte)(keep.A * tint.A / 255));
        DrawMesh(model.Meshes[0], model.Materials[0], m);
        map->Color = keep;
    }

    /// <summary>raylib's GetWorldToScreen (for the current screen size), computed in C#.</summary>
    public static Vector2 WorldToScreen(Vector3 p, Camera3D cam)
    {
        float w = GetScreenWidth(), h = GetScreenHeight();
        float near = (float)Rlgl.GetCullDistanceNear(), far = (float)Rlgl.GetCullDistanceFar();
        var view = Matrix4x4.CreateLookAt(cam.Position, cam.Target, cam.Up);
        Matrix4x4 proj;
        if (cam.Projection == CameraProjection.Orthographic)
        {
            float top = cam.FovY / 2f;
            proj = Matrix4x4.CreateOrthographic(2f * top * (w / h), 2f * top, near, far);
        }
        else proj = Matrix4x4.CreatePerspectiveFieldOfView(cam.FovY * (MathF.PI / 180f), w / h, near, far);
        var c = Vector4.Transform(new Vector4(p, 1f), view * proj);
        float nx = c.X / c.W, ny = -c.Y / c.W;
        return new Vector2((nx + 1f) / 2f * w, (ny + 1f) / 2f * h);
    }

    /// <summary>raylib's DrawCircle3D (a line circle in its own XY plane, rotated about axis), via rlgl.</summary>
    public static void Circle3D(Vector3 c, float r, Vector3 axis, float angleDeg, Color col)
    {
        Rlgl.PushMatrix();
        Rlgl.Translatef(c.X, c.Y, c.Z);
        Rlgl.Rotatef(angleDeg, axis.X, axis.Y, axis.Z);
        Rlgl.Begin(0x0001);   // RL_LINES
        for (int i = 0; i < 360; i += 10)
        {
            float a0 = i * (MathF.PI / 180f), a1 = (i + 10) * (MathF.PI / 180f);
            Rlgl.Color4ub(col.R, col.G, col.B, col.A);
            Rlgl.Vertex3f(MathF.Sin(a0) * r, MathF.Cos(a0) * r, 0f);
            Rlgl.Vertex3f(MathF.Sin(a1) * r, MathF.Cos(a1) * r, 0f);
        }
        Rlgl.End();
        Rlgl.PopMatrix();
    }

    /// <summary>
    /// raylib's GenMesh* shapes have no vertex colours, so raylib feeds the shader's vertexColor a one-off
    /// "default value" (white) instead. Many phone GPU drivers ignore that value (raylib itself warns it is
    /// undefined behaviour) and read black, which made the floor, walls and every prop vanish into black on
    /// Android while the fighters, whose mesh carries real colours, drew fine. A real all-white colour buffer
    /// removes the guesswork; the mesh is re-uploaded with it.
    /// </summary>
    static void GiveWhiteColors(ref Mesh m)
    {
        if (m.Colors != null) return;
        m.AllocColors();
        for (int i = 0; i < m.VertexCount * 4; i++) m.Colors[i] = 255;
        // GenMesh* already uploaded the mesh without colours: free its GPU buffers and upload it again
        if (m.VaoId != 0) Rlgl.UnloadVertexArray(m.VaoId);
        if (m.VboId != null)
        {
            for (int i = 0; i < 7; i++) if (m.VboId[i] != 0) Rlgl.UnloadVertexBuffer(m.VboId[i]);   // 7 = raylib's smallest buffer count
            MemFree(m.VboId);
        }
        m.VaoId = 0; m.VboId = null;
        UploadMesh(ref m, false);
    }

    static Vector3 V(Color c, float k = 1f) => new(c.R / 255f * k, c.G / 255f * k, c.B / 255f * k);

    public static void Apply(Env e, Vector3 cam, float lightBoost = 1f)
    {
        CamPos = cam;
        SetShaderValue(Lit, lViewPos, cam, ShaderUniformDataType.Vec3);
        SetShaderValue(Lit, lSunDir, Vector3.Normalize(e.SunDir), ShaderUniformDataType.Vec3);
        SetShaderValue(Lit, lSunCol, V(e.SunCol, e.SunPower * lightBoost), ShaderUniformDataType.Vec3);
        SetShaderValue(Lit, lSky, V(e.AmbSky, lightBoost), ShaderUniformDataType.Vec3);
        SetShaderValue(Lit, lGround, V(e.AmbGround, lightBoost), ShaderUniformDataType.Vec3);
        SetShaderValue(Lit, lFog, V(e.Fog), ShaderUniformDataType.Vec3);
        SetShaderValue(Lit, lFogD, e.FogDensity, ShaderUniformDataType.Float);
        var pos = new Vector4[8];
        var col = new Vector4[8];
        int n = Math.Min(8, e.Lights.Count);
        for (int i = 0; i < n; i++)
        {
            var l = e.Lights[i];
            pos[i] = new Vector4(l.Pos, l.Radius);
            col[i] = new Vector4(l.Col.R / 255f, l.Col.G / 255f, l.Col.B / 255f, l.Intensity * lightBoost);
        }
        SetShaderValueV(Lit, lLPos, pos, ShaderUniformDataType.Vec4, 8);
        SetShaderValueV(Lit, lLCol, col, ShaderUniformDataType.Vec4, 8);
        SetShaderValue(Lit, lLCount, n, ShaderUniformDataType.Int);
        curSurf = -1; curFlash = -1;
        Surf(Plain); Flash(0);
    }

    public static void Surf(int s)
    {
        if (s == curSurf) return;
        curSurf = s;
        SetShaderValue(Lit, lSurf, s, ShaderUniformDataType.Int);
    }

    public static void Flash(float f)
    {
        if (MathF.Abs(f - curFlash) < 0.001f) return;
        curFlash = f;
        SetShaderValue(Lit, lFlash, f, ShaderUniformDataType.Float);
    }

    // ---------- primitives ----------
    public static void Box(Vector3 c, Vector3 s, Color col) { if (!Suppress) DrawModel(MCube, c, Vector3.UnitY, 0, s, col); }
    public static void Box(float x, float y, float z, float sx, float sy, float sz, Color col) { if (!Suppress) DrawModel(MCube, new Vector3(x, y, z), Vector3.UnitY, 0, new Vector3(sx, sy, sz), col); }
    public static void BoxR(Vector3 c, Vector3 s, float yawDeg, Color col) { if (!Suppress) DrawModel(MCube, c, Vector3.UnitY, yawDeg, s, col); }
    public static void BoxA(Vector3 c, Vector3 s, Vector3 axis, float deg, Color col) { if (!Suppress) DrawModel(MCube, c, axis, deg, s, col); }
    /// <summary>Box sitting on y (bottom at y).</summary>
    public static void BoxB(float x, float y, float z, float sx, float sy, float sz, Color col) => Box(x, y + sy / 2, z, sx, sy, sz, col);

    public static void Ball(Vector3 c, float r, Color col) { if (!Suppress) DrawModel(MBall, c, Vector3.UnitY, 0, new Vector3(r * 2), col); }
    public static void Ellipsoid(Vector3 c, Vector3 radii, Color col) { if (!Suppress) DrawModel(MBall, c, Vector3.UnitY, 0, radii * 2, col); }
    public static void Cylinder(Vector3 basePos, float r, float h, Color col) { if (!Suppress) DrawModel(MCyl, basePos, Vector3.UnitY, 0, new Vector3(r * 2, h, r * 2), col); }
    public static void ConeUp(Vector3 basePos, float r, float h, Color col) { if (!Suppress) DrawModel(MCone, basePos, Vector3.UnitY, 0, new Vector3(r * 2, h, r * 2), col); }

    /// <summary>Cylinder spanning two points.</summary>
    public static void Rod(Vector3 a, Vector3 b, float r, Color col)
    {
        if (Suppress) return;
        var d = b - a; float len = d.Length();
        if (len < 1e-4f) return;
        var dir = d / len;
        var axis = Vector3.Cross(Vector3.UnitY, dir);
        float al = axis.Length();
        float ang;
        if (al < 1e-5f) { axis = Vector3.UnitX; ang = dir.Y > 0 ? 0 : 180; }
        else { axis /= al; ang = MathF.Acos(U.Clamp(Vector3.Dot(Vector3.UnitY, dir), -1, 1)) * 57.29578f; }
        DrawModel(MCyl, a, axis, ang, new Vector3(r * 2, len, r * 2), col);
    }

    public static void Push(Vector3 p, float yawDeg = 0)
    {
        Rlgl.PushMatrix();
        Rlgl.Translatef(p.X, p.Y, p.Z);
        if (yawDeg != 0) Rlgl.Rotatef(yawDeg, 0, 1, 0);
    }
    public static void Pop() => Rlgl.PopMatrix();

    /// <summary>Soft blob shadow on the ground (draw after opaque geometry).</summary>
    public static void Shadow(Vector3 p, float r, float a)
    {
        if (a <= 0.01f) return;
        Surf(Unlit);
        DrawModel(MCyl, new Vector3(p.X, 0.012f, p.Z), Vector3.UnitY, 0, new Vector3(r * 2.4f, 0.01f, r * 2.4f), U.C(0, 0, 0, (int)(a * 80)));
        DrawModel(MCyl, new Vector3(p.X, 0.014f, p.Z), Vector3.UnitY, 0, new Vector3(r * 1.7f, 0.01f, r * 1.7f), U.C(0, 0, 0, (int)(a * 90)));
        Surf(Plain);
    }

    /// <summary>Ground ring (used for telegraphs / item highlights).</summary>
    public static void Ring(Vector3 p, float r, Color c)
    {
        Surf(Unlit);
        Circle3D(new Vector3(p.X, 0.03f, p.Z), r, Vector3.UnitX, 90, c);
        Circle3D(new Vector3(p.X, 0.035f, p.Z), r * 0.96f, Vector3.UnitX, 90, c);
        Surf(Plain);
    }
}
