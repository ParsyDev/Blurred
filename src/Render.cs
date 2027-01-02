using System.Numerics;
using Raylib_cs;
using static Raylib_cs.Raylib;
namespace Blurred;

/// <summary>Blockout world made of boxes, with shader effects and glow on top.</summary>
public sealed unsafe partial class Render
{
    readonly Shader sky, car, solid, fxMesh, fxBatch, blur, speed; Material mat, fxMat, skyMat, carMat; public readonly CarModel Model = new(); uint probeFbo, probeTex; int probeFace, probeSeen; const int ProbeSize = 256; readonly float[] wheel = new float[8]; public static int Force = -1; public static int Theme => Force >= 0 ? Force : Track.Cur.Def.Theme; public bool Edit; public Prop? Ghost; public int Picked = -1; public float ViewSize = 72; readonly Mesh[] props = new Mesh[Props.Count]; RenderTexture2D mirrorRt; float camH; readonly Mesh cube, ball, frost, oil;   uint worldHash;
    RenderTexture2D[] glow = [], tmp = []; RenderTexture2D quest; int gw, gh;
    public Camera3D Cam = new() { Up = Vector3.UnitY, FovY = 62, Projection = CameraProjection.Perspective, Position = new(-20, 12, 0) };
    public float LookYaw, LookPitch; public bool Looking;
    float camYaw, shake, kick, time, boostAmt, emitNow = -1; int camFor = -1, camWas = -1; bool glowPass; public bool Showroom, Middle; Matrix4x4 mirror = Matrix4x4.Identity; readonly Random rng = new();
    

    readonly float[] flash = new float[8], lastHp = new float[8]; public float Hurt, HitMark = 9; public readonly List<(int car, Vector3 p, float dmg, float age)> Numbers = new();
    public static float Turned; // test switch: shows the car from another side
    readonly CarView show = new() { On = true }; 
    struct Puff { public Vector3 P, V; public float Life, Max, Size, Dark, Heat, Thin, Sink; public int Seed; }
    readonly List<Puff> puffs = new();
    struct Spark { public Vector3 P, V; public float G, Life, Max, Size, Grav, Stretch; public Color C; }
    struct Shard { public bool Tyre, Burns; public Vector3 P, V, R; public float G, Life, Max, Size; public Color C; }
    struct Ring { public Vector3 P, X, Z; /* lies flat unless told otherwise */ public float Age, Max, Size; public Color C; }
    sealed class Trail { public readonly List<(Vector3 p, float t)> Pts = new(); public Color C; public float W, Life; public bool Fed; }
    readonly List<Spark> sparks = new(); readonly List<Shard> shards = new(); readonly List<Ring> rings = new(); readonly List<(Vector3 p, Vector3 x, Vector3 z, float size, float born)> soot = new(); Mesh looseTyre;
    readonly List<Bullet> bullets = new(); readonly float[] domeHit = new float[256]; readonly Dictionary<int, Trail> trails = new();
    readonly (Vector3 a, Vector3 b, Vector3 c, Vector3 d, float born)[] skids = new (Vector3, Vector3, Vector3, Vector3, float)[1400]; int skidAt; readonly Vector3[,] lastWheel = new Vector3[8, 2]; readonly bool[] wasDrift = new bool[8];
    readonly float[] padScale = new float[32]; readonly float[,] mount = new float[8, 3];

    public static readonly Color[] Colors = { new(92, 205, 255, 255), new(240, 72, 62, 255), new(84, 205, 100, 255), new(250, 205, 55, 255), new(180, 100, 240, 255), new(255, 140, 45, 255), new(60, 110, 245, 255), new(245, 130, 185, 255) };
    public static readonly Color[] ItemColors = { new(240, 70, 60, 255), new(250, 195, 40, 255), new(60, 160, 255, 255), new(80, 215, 105, 255), new(255, 130, 40, 255), new(104, 208, 255, 255) };
    /// <summary>Springs under each body: how far it has sunk, rolled and pitched, each with its speed.</summary>
    struct Spring { public float H, Vh, R, Vr, P, Vp, Was, Acc; public bool Air; }
    readonly Spring[] springs = new Spring[World.Max]; readonly bool[] wasBoost = new bool[World.Max]; readonly float[] boostAge = Enumerable.Repeat(9f, World.Max).ToArray();
    readonly List<(Vector3 p, Vector3 side, Vector2 at, float m)>[] wakes = Enumerable.Range(0, World.Max).Select(_ => new List<(Vector3, Vector3, Vector2, float)>()).ToArray(); // m: metres driven up to here, so the pattern stays where it is on the road
    readonly float[] airShow = new float[World.Max], airFrom = new float[World.Max], airOff = new float[World.Max], lean = new float[World.Max], alight = new float[World.Max]; int airPick = -1; float airWide = 1.15f; public float FuelAge = 9, FuelAmount;
    static readonly Color Wind = new(214, 224, 236, 255); // moving air: pale, never as bright as nitro
    static readonly Color Hot = new(255, 170, 60, 255), Blue = new(70, 160, 255, 255);
    public static Color DriftColor(float c) => Ui.Mix(new(255, 205, 120, 255), new(70, 175, 255, 255), Math.Clamp(c / 1.1f, 0, 1));

    public Render()
    {
        solid = LoadShaderFromMemory(Shaders.MeshVs, Shaders.Solid); sky = LoadShaderFromMemory(Shaders.MeshVs, Shaders.Sky); car = LoadShaderFromMemory(Shaders.MeshVs, Shaders.Car); fxMesh = LoadShaderFromMemory(Shaders.MeshVs, Shaders.FxMesh); fxBatch = LoadShaderFromMemory(Shaders.BatchVs, Shaders.FxBatch);
        blur = LoadShaderFromMemory(null!, Shaders.Blur); speed = LoadShaderFromMemory(null!, Shaders.Speed);
        mat = LoadMaterialDefault(); mat.Shader = solid; fxMat = LoadMaterialDefault(); fxMat.Shader = fxMesh; MakeProbe(); MakeShadow(); solid.Locs[(int)ShaderLocationIndex.MapCubemap] = GetShaderLocation(solid, "env"); car.Locs[(int)ShaderLocationIndex.MapCubemap] = GetShaderLocation(car, "env"); mat.Shader = solid; skyMat = LoadMaterialDefault(); skyMat.Shader = sky; carMat = LoadMaterialDefault(); carMat.Shader = car;
        mat.Maps[(int)MaterialMapIndex.Cubemap].Texture = carMat.Maps[(int)MaterialMapIndex.Cubemap].Texture = new Texture2D { Id = probeTex, Width = ProbeSize, Height = ProbeSize, Mipmaps = 1, Format = PixelFormat.UncompressedR8G8B8A8 };
        cube = Build(b => b.Box(default, Vector3.UnitX, Vector3.One, Color.White)); ball = GenMeshSphere(1, 20, 28); oil = Build(b => { Vector3 E(int i) { float a = i * MathF.Tau / 48, q = Ice.OilRadius * (0.90f + 0.07f * MathF.Sin(a * 3 + 1) + 0.05f * MathF.Sin(a * 5 + 2) + 0.03f * MathF.Sin(a * 9)); return new(MathF.Cos(a) * q, 0, MathF.Sin(a) * q); } for (int i = 0; i < 48; i++) foreach (var p in new[] { default, E(i + 1), E(i) }) b.Vert(p, Vector3.UnitY, new Color(20, 20, 24, 170)); }); frost = Build(b => { Vector3 E(int i) { float a = i * MathF.Tau / 20, q = Ice.Radius * (0.97f + 0.05f * MathF.Sin(i * 2.513f)); return new(MathF.Cos(a) * q, 0, MathF.Sin(a) * q); } for (int i = 0; i < 20; i++) foreach (var p in new[] { default, E(i + 1), E(i) }) b.Vert(p, Vector3.UnitY, new Color(112, 176, 214, 190)); }); for (int i = 0; i < Props.Count; i++) { int k = i; props[i] = Build(b => Props.Build((PropKind)k, b)); }
        MakeItems(); MakeDetail(); looseTyre = Build(b => { var rub = new Color(26, 26, 29, 130); b.Lathe(new(0, -0.15f, 0), [new(0.20f, 0), new(0.38f, 0), new(0.43f, 0.05f), new(0.43f, 0.25f), new(0.38f, 0.30f), new(0.20f, 0.30f)], 18, rub); b.Lathe(new(0, -0.10f, 0), [new(0, 0), new(0.21f, 0), new(0.21f, 0.20f), new(0, 0.20f)], 14, new Color(150, 154, 162, 160)); }); Rlgl.SetClipPlanes(0.25, 1600);
    }
    /// <summary>True when every shader compiled (raylib falls back to its default shader otherwise).</summary>
    public bool ShadersOk { get { uint d = Rlgl.GetShaderIdDefault(); return new[] { sky, car, solid, fxMesh, fxBatch, blur, speed }.All(s => s.Id != 0 && s.Id != d); } }
    public void MakeQuestion(Font f) { quest = LoadRenderTexture(128, 128); BeginTextureMode(quest); ClearBackground(new Color(255, 255, 255, 0)); var m = MeasureTextEx(f, "?", 120, 0); DrawTextEx(f, "?", new(64 - m.X / 2, 64 - m.Y / 2), 120, 0, Color.White); EndTextureMode(); SetTextureFilter(quest.Texture, TextureFilter.Bilinear); }
    static void Set(Shader s, string n, float v) => SetShaderValue(s, GetShaderLocation(s, n), v, ShaderUniformDataType.Float);
    static void Set(Shader s, string n, int v) => SetShaderValue(s, GetShaderLocation(s, n), v, ShaderUniformDataType.Int);
    static void Set(Shader s, string n, Vector3 v) => SetShaderValue(s, GetShaderLocation(s, n), v, ShaderUniformDataType.Vec3);
    static void Set(Shader s, string n, Vector2 v) => SetShaderValue(s, GetShaderLocation(s, n), v, ShaderUniformDataType.Vec2);

    // ---- reflections: a small camera in all six directions around the player, a few faces refreshed per frame ----
    void MakeProbe()
    {
        probeTex = Rlgl.LoadTextureCubemap(null, ProbeSize, PixelFormat.UncompressedR8G8B8A8, 1); probeFbo = Rlgl.LoadFramebuffer(); uint depth = Rlgl.LoadTextureDepth(ProbeSize, ProbeSize, true);
        Rlgl.FramebufferAttach(probeFbo, depth, FramebufferAttachType.Depth, FramebufferAttachTextureType.Renderbuffer, 0); Rlgl.FramebufferAttach(probeFbo, probeTex, FramebufferAttachType.ColorChannel0, FramebufferAttachTextureType.CubemapPositiveX, 0);
        glEnable(0x884F); /* soft across the edges between two sides */ ProbeOk = Rlgl.FramebufferComplete(probeFbo); Rlgl.DisableFramebuffer();
    }
    public bool ProbeOk;
    void Probe(Vector3 at)
    {
        int mode = Showroom ? 9 : Theme, key = mode, n = key != probeSeen || !Showroom || Ui.StageMoves ? 6 : 0; /* all sides at once: taken at different moments they would not fit together */ probeSeen = key; if (n == 0) return;
        Vector3[] dir = [Vector3.UnitX, -Vector3.UnitX, Vector3.UnitY, -Vector3.UnitY, Vector3.UnitZ, -Vector3.UnitZ], up = [-Vector3.UnitY, -Vector3.UnitY, Vector3.UnitZ, -Vector3.UnitZ, -Vector3.UnitY, -Vector3.UnitY];
        Rlgl.DrawRenderBatchActive(); Rlgl.EnableFramebuffer(probeFbo); Rlgl.Viewport(0, 0, ProbeSize, ProbeSize); Set(solid, "probe", 1f); Set(solid, "glowPass", 0f); Set(sky, "glowPass", 0f); Set(solid, "eye", at); Rlgl.EnableDepthTest();
        for (int k = 0; k < n; k++)
        {
            int f = probeFace = (probeFace + 1) % 6; Rlgl.FramebufferAttach(probeFbo, probeTex, FramebufferAttachType.ColorChannel0, FramebufferAttachTextureType.CubemapPositiveX + f, 0); Rlgl.EnableFramebuffer(probeFbo); Rlgl.ClearColor(0, 0, 0, 255); Rlgl.ClearScreenBuffers();
            Rlgl.SetMatrixProjection(Raymath.MatrixPerspective(MathF.PI / 2, 1, 0.3, 1600)); Rlgl.SetMatrixModelView(Raymath.MatrixLookAt(at, at + dir[f], up[f])); DrawSky(at); if (!Showroom && worldHash != 0) { Set(solid, "emit", emitNow = 0); mat.Maps[(int)MaterialMapIndex.Albedo].Color = Color.White; Rlgl.DisableBackfaceCulling(); DrawWorld(at, 120, 0, 130); Rlgl.EnableBackfaceCulling(); }
        }
        Rlgl.DisableDepthTest(); Rlgl.DisableFramebuffer(); Rlgl.Viewport(0, 0, GetRenderWidth(), GetRenderHeight()); Set(solid, "probe", 0f);
    }
    void MakeShadow()
    {
        shadowTex = Rlgl.LoadTextureDepth(ShadowSize, ShadowSize, false); shadowFbo = Rlgl.LoadFramebuffer(); Rlgl.FramebufferAttach(shadowFbo, shadowTex, FramebufferAttachType.Depth, FramebufferAttachTextureType.Texture2D, 0); ShadowOk = Rlgl.FramebufferComplete(shadowFbo); Rlgl.DisableFramebuffer();
        foreach (var s in new[] { solid, car }) SetShaderValue(s, GetShaderLocation(s, "shadowMap"), 14, ShaderUniformDataType.Int); SetShaderValue(solid, GetShaderLocation(solid, "mirrorMap"), 13, ShaderUniformDataType.Int);
    }
    public bool ShadowOk; uint shadowTex, shadowFbo; const int ShadowSize = 2048;
    void Shadow(View v, Vector3 at)
    {
        float half = Showroom ? 9 : ViewSize; var d = new Vector3(MathF.Cos(camYaw + LookYaw), 0, MathF.Sin(camYaw + LookYaw)); if (!Showroom && !Edit) at += d * 42; float snap = half * 2 / ShadowSize * 8; at = new(MathF.Round(at.X / snap) * snap, at.Y, MathF.Round(at.Z / snap) * snap);
        var view = Raymath.MatrixLookAt(at + Sun * (Theme is 4 or 0 or 1 && !Showroom ? 260 : 120), at, Vector3.UnitY); var proj = Raymath.MatrixOrtho(-half, half, -half, half, 1, Theme is 4 or 0 or 1 && !Showroom ? 520 : 260); var vp = Raymath.MatrixMultiply(view, proj);
        Rlgl.DrawRenderBatchActive(); Rlgl.ActiveTextureSlot(14); Rlgl.DisableTexture(); Rlgl.ActiveTextureSlot(0); Rlgl.EnableFramebuffer(shadowFbo); Rlgl.Viewport(0, 0, ShadowSize, ShadowSize); Rlgl.ClearScreenBuffers(); Rlgl.EnableDepthTest(); Rlgl.SetMatrixProjection(proj); Rlgl.SetMatrixModelView(view); Rlgl.DisableBackfaceCulling();
        if (Showroom) DrawCar(show, 0); else { DrawWorld(at, half * 1.5f, 55); for (int i = 0; i < World.Max; i++) if (v.Cars[i] is { On: true } c && c.S.Alive && Vector3.Distance(c.Seat().Pos, at) < half * 1.5f) DrawCar(c, i); }
        Rlgl.EnableBackfaceCulling(); Rlgl.DisableDepthTest(); Rlgl.DisableFramebuffer(); Rlgl.Viewport(0, 0, GetRenderWidth(), GetRenderHeight()); Rlgl.ActiveTextureSlot(14); Rlgl.EnableTexture(shadowTex); Rlgl.ActiveTextureSlot(0);
        foreach (var s in new[] { solid, car }) { SetShaderValueMatrix(s, GetShaderLocation(s, "lightVP"), vp); Set(s, "texel", half * 2 / ShadowSize); }
    }
    static void Set(Shader s, string n, Vector4 v) => SetShaderValue(s, GetShaderLocation(s, n), v, ShaderUniformDataType.Vec4);
    static Matrix4x4 Place(Prop p, float h) => Matrix4x4.Transpose(Matrix4x4.CreateScale(p.Scale) * Matrix4x4.CreateRotationY(-p.Yaw) * Matrix4x4.CreateTranslation(p.Pos.X, h, p.Pos.Y));
    readonly Dictionary<Vector2, float> propH = new(); float PropH(Vector2 p) { if (!propH.TryGetValue(p, out float h)) propH[p] = h = Track.Height(p); return h; }
    /// <param name="ice">0 without clear ice, 1 only that, 2 everything.</param>
    void DrawWorld(Vector3 at, float range, float people, float reach = 1e9f, int ice = 2)
    {
        mat.Maps[(int)MaterialMapIndex.Albedo].Color = Color.White; if (emitNow != 0) Set(solid, "emit", emitNow = 0); DrawPieces(at, reach, people, ice); var l = Track.Cur.Def.Props;
        for (int i = 0; i < l.Count; i++) { var p = l[i]; if (ice != 2 && p.Kind == PropKind.Crystal != (ice == 1)) continue; if (Vector2.Distance(p.Pos, new(at.X, at.Z)) > range + 12 * p.Scale) continue; if (i == Picked && Edit) Set(solid, "emit", emitNow = 0.45f); DrawMesh(props[(int)p.Kind], mat, Tilt(p)); if (emitNow != 0) Set(solid, "emit", emitNow = 0); }
    }
    Matrix4x4 Tilt(Prop p)
    {   // Flat things lie on the slope, everything else stands upright.
        if (Track.Cur.Flat || p.Kind is not (PropKind.Boost or PropKind.Barrier)) return Place(p, PropH(p.Pos)); int i = Track.Nearest(p.Pos); float s = Track.Cur.Slope[i], a = MathF.Atan(s * (MathF.Cos(p.Yaw) * Track.T[i].X + MathF.Sin(p.Yaw) * Track.T[i].Y)), b = MathF.Atan(s * (-MathF.Sin(p.Yaw) * Track.T[i].X + MathF.Cos(p.Yaw) * Track.T[i].Y));
        return Matrix4x4.Transpose(Matrix4x4.CreateScale(p.Scale) * Matrix4x4.CreateRotationZ(a) * Matrix4x4.CreateRotationX(-b) * Matrix4x4.CreateRotationY(-p.Yaw) * Matrix4x4.CreateTranslation(p.Pos.X, PropH(p.Pos), p.Pos.Y));
    }
    /// <summary>The mirror image seen in the road: the scene from a camera flipped below the road surface.</summary>
    void Mirror(View v, Vector3 at)
    {
        int i = Track.Nearest(new(at.X, at.Z)); float part = Vector2.Dot(new Vector2(at.X, at.Z) - Track.P[i], Track.T[i]) / Track.Step; int i2 = (i + (part < 0 ? Track.Count - 1 : 1)) % Track.Count; part = Math.Clamp(MathF.Abs(part), 0, 1); // glides from one piece of road to the next
        var tt = Vector2.Lerp(Track.T[i], Track.T[i2], part); float slope = float.Lerp(Track.Cur.Slope[i], Track.Cur.Slope[i2], part); var p2 = Vector2.Lerp(Track.P[i], Track.P[i2], part); var nn = Vector3.Normalize(new Vector3(-tt.X * slope, 1, -tt.Y * slope)); var on = new Vector3(p2.X, float.Lerp(Track.Cur.H[i], Track.Cur.H[i2], part), p2.Y); var pl = new Vector4(nn, -Vector3.Dot(nn, on));
        var eye = Cam.Position - 2 * (Vector3.Dot(Cam.Position, nn) + pl.W) * nn; var view = Raymath.MatrixMultiply(Matrix4x4.Transpose(Matrix4x4.CreateReflection(new Plane(nn, pl.W))), Raymath.MatrixLookAt(Cam.Position, Cam.Target, Cam.Up));
        Rlgl.DrawRenderBatchActive(); Rlgl.ActiveTextureSlot(13); Rlgl.DisableTexture(); Rlgl.ActiveTextureSlot(0); BeginTextureMode(mirrorRt); ClearBackground(Color.Black); Rlgl.EnableDepthTest(); Rlgl.DisableBackfaceCulling();
        Rlgl.SetMatrixProjection(Raymath.MatrixPerspective(Cam.FovY * MathF.PI / 180, (double)gw / gh, 0.25, 1600)); Rlgl.SetMatrixModelView(view); Set(solid, "plane", pl); Set(solid, "clip", 1f); foreach (var s in new[] { solid, car }) Set(s, "coarse", 1f); Set(solid, "planar", 0f); Set(solid, "eye", eye); Set(car, "eye", eye);
        DrawSky(eye); DrawWorld(at, 170, 60, 420); for (int k = 0; k < World.Max; k++) if (v.Cars[k] is { On: true } c && c.S.Alive) DrawCar(c, k);
        Rlgl.EnableBackfaceCulling(); Rlgl.DisableDepthTest(); EndTextureMode(); GenTextureMipmaps(ref mirrorRt.Texture); Set(solid, "clip", 0f); foreach (var s in new[] { solid, car }) Set(s, "coarse", 0f); Set(solid, "planar", 1f); Set(solid, "screen", new Vector2(GetRenderWidth(), GetRenderHeight())); Rlgl.ActiveTextureSlot(13); Rlgl.EnableTexture(mirrorRt.Texture.Id); Rlgl.ActiveTextureSlot(0);
    }
    void DrawSky(Vector3 at) { Rlgl.DisableBackfaceCulling(); Rlgl.DisableDepthMask(); DrawMesh(ball, skyMat, Matrix4x4.Transpose(Matrix4x4.CreateScale(1000) * Matrix4x4.CreateTranslation(at))); Rlgl.EnableDepthMask(); Rlgl.EnableBackfaceCulling(); }
    void Common() { int m = Showroom ? 9 : Theme; var ac = Showroom ? Ui.StageA : new Vector3(Ui.Accent.R, Ui.Accent.G, Ui.Accent.B) / 255; Set(solid, "fog", Edit ? MathF.Max(1, Vector3.Distance(Cam.Position, Cam.Target) / 90) : 1f); foreach (var s in new[] { sky, solid, car }) { Set(s, "theme", m); Set(s, "accent", ac); Set(s, "accent2", Ui.StageB); Set(s, "time", time); Set(s, "glowPass", glowPass ? 1f : 0f); } Set(solid, "eye", Cam.Position); Set(car, "eye", Cam.Position);
        for (int i = 0; i < near.Length; i++) near[i] = default; if (Theme == 4 && !Showroom) { int k = 0; var at = Cam.Position + Vector3.Normalize((Cam.Target - Cam.Position) with { Y = 0.001f }) * 45; foreach (var q in lamps.ToArray().Select(p => (p, d: Vector3.Distance(p, at))).Where(x => x.d < 105).OrderBy(x => x.d).Take(near.Length)) near[k++] = new(q.p, Math.Clamp((105 - q.d) / 30, 0, 1)); }
        foreach (var s in new[] { solid, car }) for (int i = 0; i < near.Length; i++) Set(s, lampName[i], near[i]); }
    readonly Vector4[] near = new Vector4[10]; static readonly string[] lampName = Enumerable.Range(0, 10).Select(i => $"lamps[{i}]").ToArray();

    // ---- geometry ----
    List<Chunk> BuildWorld() => Pieces(b =>
    {
        var tk = Track.Cur; float h = Track.Half; int n = Track.Count;
        var dirt = Theme switch { 1 => new Color(0, 210, 226, 208), 2 => new Color(122, 156, 96, 200), 3 => new Color(44, 44, 72, 200), _ => SandC }; var road = Theme == 3 ? new Color(44, 46, 62, 240) : new Color(70, 74, 86, 240); var red = new Color(226, 52, 62, 255);
        bool city = Theme == 4 && tk.Def.Theme == 4; float shore = 0; if (city) { road = new Color(62, 65, 73, 240); CityGround(b, tk, out shore); }
        // Land: a height grid around the track, pushed down below the road, plus a shoulder strip that joins both.
        bool even = tk.Flat && !Wild; float margin = Wild ? 250 : 150; Vector2 lo = tk.Min - new Vector2(margin), hi = tk.Max + new Vector2(margin); float cell = MathF.Max(5, MathF.Max(hi.X - lo.X, hi.Y - lo.Y) / (Rough ? 70 : 190)); int gx = (int)((hi.X - lo.X) / cell) + 1, gz = (int)((hi.Y - lo.Y) / cell) + 1;
        if (city) { } else if (even) b.Quad(new(-1800, -0.08f, -1800), new(-1800, -0.08f, 1800), new(1800, -0.08f, 1800), new(1800, -0.08f, -1800), dirt);
        else
        {
            var y = new float[gx, gz]; var near = new bool[gx, gz]; var pond = new float[gx, gz]; Parallel.For(0, gx, i => { for (int k = 0; k < gz; k++) { var at = lo + new Vector2(i, k) * cell; float land = tk.Ground(at, out float d); if (Theme == 1) pond[i, k] = Lake(tk, at, land) * Ease(h + 4, h + 9, d) * (tk.Along[tk.Nearest(at)] > 0.5f ? 1 : Ease(0.5f, 0, MathF.Abs(Relief(tk, at, d)) - 1.2f)); y[i, k] = land - 0.08f + Relief(tk, at, d) * Ease(0, 12, MathF.Min(Math.Min(i, gx - 1 - i), Math.Min(k, gz - 1 - k))) * (1 - 0.85f * pond[i, k]); near[i, k] = d < h + cell * 0.8f; if (i == 0 || k == 0 || i == gx - 1 || k == gz - 1) y[i, k] = -0.08f; } });
            Vector3 G(int i, int k) => new(lo.X + i * cell, y[i, k] - (near[i, k] ? 2.2f : 0), lo.Y + k * cell); Vector3 M(int i, int k) { float X(int a, int c) => y[Math.Clamp(a, 0, gx - 1), Math.Clamp(c, 0, gz - 1)]; return Vector3.Normalize(new(X(i - 1, k) - X(i + 1, k), 2 * cell, X(i, k - 1) - X(i, k + 1))); }
            for (int i = 0; i < gx - 1; i++) for (int k = 0; k < gz - 1; k++) foreach (var (a, c) in new[] { (0, 0), (0, 1), (1, 1), (0, 0), (1, 1), (1, 0) }) b.Vert(G(i + a, k + c), M(i + a, k + c), Theme == 1 ? new Color((byte)(pond[i + a, k + c] * 255), dirt.G, dirt.B, dirt.A) : dirt);
            float x0 = lo.X, x1 = lo.X + (gx - 1) * cell, z0 = lo.Y, z1 = lo.Y + (gz - 1) * cell; void Far(float a, float c, float d, float e) => b.Quad(new(a, -0.08f, c), new(a, -0.08f, e), new(d, -0.08f, e), new(d, -0.08f, c), dirt); Far(-1800, -1800, 1800, z0); Far(-1800, z1, 1800, 1800); Far(-1800, z0, x0, z1); Far(x1, z0, 1800, z1);
        }
        Vector3 V(int i, float l, float y) { i %= n; var p = Track.P[i] + Track.N[i] * l; return new(p.X, y + tk.H[i], p.Y); } var outer = new float[n, 2]; if (!even && !city) Parallel.For(0, n, i => { for (int s = 0; s < 2; s++) outer[i, s] = tk.Ground(Track.P[i] + Track.N[i] * (s * 2 - 1) * (h + 7), out _) - 0.14f; });
        if (!Rough && !city) { if (tk.HasHole) Precipice(b, tk); if (Theme == 1) Caves(b, tk); if (Theme == 1 && tk.Top > 45) Massif(b, tk); } float Rim(int z, int s) { z %= n; return tk.Broken(z) && tk.HoleSg[z] != s ? -tk.Hole[z] : h; } float Lo(int z) => -MathF.Min(h, MathF.Max(-h, Rim(z, -1))); float Hi(int z) => MathF.Min(h, MathF.Max(-h, Rim(z, 1)));
        for (int i = 0; i < n; i++)
        {
            bool gone = tk.Broken(i) && tk.Broken((i + 1) % n); if (gone) { float l0 = Lo(i), r0 = Hi(i), l1 = Lo(i + 1), r1 = Hi(i + 1); if (r0 - l0 > 0.01f || r1 - l1 > 0.01f) { (float, float) U(float l, int k) => ((l + h) / (2 * h), (i % 8 + k) / 8f); Mapped(b, V(i, l0, 0), V(i, r0, 0), V(i + 1, r1, 0), V(i + 1, l1, 0), Vector3.Normalize(new(-Track.T[i].X * tk.Slope[i], 1, -Track.T[i].Y * tk.Slope[i])), U(l0, 0), U(r0, 0), U(r1, 1), U(l1, 1), (byte)(tk.Icy[i] ? 255 : 0), 241); } } else
            if ((city || Wild) && !tk.Mall[i] && !(Edit && tk.Bad[i])) Mapped(b, V(i, -h, 0), V(i, h, 0), V(i + 1, h, 0), V(i + 1, -h, 0), Vector3.Normalize(Vector3.Cross(V(i, h, 0) - V(i, -h, 0), V(i + 1, -h, 0) - V(i, -h, 0))) is var rn && rn.Y < 0 ? -rn : rn, (0, i % 8 / 8f), (1, i % 8 / 8f), (1, (i % 8 + 1) / 8f), (0, (i % 8 + 1) / 8f), (byte)(tk.Icy[i] ? 255 : 0), 241); else b.Quad(V(i, -h, 0), V(i, h, 0), V(i + 1, h, 0), V(i + 1, -h, 0), Edit && tk.Bad[i] ? red : tk.Mall[i] ? new Color(214, 217, 222, 240) : road); foreach (int s in new[] { -1, 1 }) { if (gone && tk.Hole[i] > (tk.HoleSg[i] == s ? h - 1 : -h)) continue; float a = s * (h - 0.95f), c = s * (h - 0.7f); b.Quad(V(i, MathF.Min(a, c), 0.02f), V(i, MathF.Max(a, c), 0.02f), V(i + 1, MathF.Max(a, c), 0.02f), V(i + 1, MathF.Min(a, c), 0.02f), tk.Mall[i] ? new Color(92, 112, 140, 255) : new Color(226, 232, 242, 255)); }
            foreach (int s in new[] { -1, 1 })
            {
                float w0 = tk.Way(i, (s + 1) / 2), w1 = tk.Way((i + 1) % n, (s + 1) / 2); if (MathF.Max(w0, w1) > 0.25f) WallPiece(b, i, s, w0, w1);
                float x = s * (h + 0.35f); bool curve = MathF.Abs(Track.Bend[i]) > 0.014f, open = gone && tk.HoleSg[i] != s; if (open && tk.Hole[i] > h - 2) continue; int seg = i / 2; Vector3 p = V(i, x, 0.35f), q = V(i + 1, x, 0.35f), d = q - p; if (d.Length() < 0.01f) continue;
                if (city) { int j = (i + 1) % n; if (MathF.Max(tk.H[i], tk.H[j]) > 0.02f) { float ex = s * (h + 0.7f); Vector3 a = V(i, ex, 0.12f), c = V(j, ex, 0.12f), nn = new(Track.N[i].X * s, 0, Track.N[i].Y * s); Flat(b, a, c, c with { Y = -0.1f }, a with { Y = -0.1f }, nn, Concrete); Flat(b, V(i, s * h, 0.12f), V(j, s * h, 0.12f), c, a, Vector3.UnitY, White); } else if (MathF.Min(tk.H[i], tk.H[j]) < -0.02f && !(tk.Tube[i] && tk.Tube[j])) Trench(b, tk, i, j, s); if (tk.Mall[i]) continue; }
                else if (!even && !open && !(gone && tk.Hole[i] > h - 1.5f)) { int j = (i + 1) % n, e = (s + 1) / 2; Vector3 a = V(i, x, -0.02f), c = V(j, x, -0.02f), f = V(i, s * (h + 7), 0) with { Y = outer[i, e] }, g1 = V(j, s * (h + 7), 0) with { Y = outer[j, e] }; if (s > 0) b.Quad(a, f, g1, c, dirt); else b.Quad(f, a, c, g1, dirt); }
                if (MathF.Max(w0, w1) > 0.25f && !(w0 > 8 && w1 <= 0)) continue;
                if (tk.Rail[i, (s + 1) / 2]) { float e0 = s * (h - 1.5f), e1 = s * (h - 0.2f); if (i % 2 == 0) b.Quad(V(i, MathF.Min(e0, e1), 0.03f), V(i, MathF.Max(e0, e1), 0.03f), V(i + 1, MathF.Max(e0, e1), 0.03f), V(i + 1, MathF.Min(e0, e1), 0.03f), new Color(255, 196, 40, 150)); } // marks on the road show how close you have to be
                // Crash barrier: a folded steel beam on posts. Only boost rails glow.
                bool gold = tk.Rail[i, (s + 1) / 2]; var steel = gold ? new Color(255, 196, 40, 150) : new Color(168, 175, 186, 131); Vector3 B(int z, int k) => V(z, s * ((open ? Rim(z, s) : h) + beam[k].X), beam[k].Y);
                for (int k = 0; k < beam.Length - 1; k++)
                {   // pressed steel: the folds are rounded, so the light runs across them
                    Vector3 Nb(int z, int q) { var t = beam[Math.Min(q + 1, beam.Length - 1)] - beam[Math.Max(q - 1, 0)]; var nn = Track.N[z % n]; return Vector3.Normalize(new Vector3(nn.X, 0, nn.Y) * (-s * MathF.Abs(t.Y)) + Vector3.UnitY * (t.X * MathF.Sign(t.Y))); }
                    var (a, c, e, f) = (B(i, k), B(i, k + 1), B(i + 1, k + 1), B(i + 1, k)); var (na, nc, ne, nf) = (Nb(i, k), Nb(i, k + 1), Nb(i + 1, k + 1), Nb(i + 1, k)); bool turn = Vector3.Dot(Vector3.Cross(f - a, e - a), na) < 0;
                    void T(float side, params (Vector3 p, Vector3 n)[] v) { if (turn == side > 0) (v[1], v[2]) = (v[2], v[1]); foreach (var q in v) b.Vert(q.p, q.n * side, steel); } foreach (float side in new[] { 1f, -1f }) { T(side, (a, na), (f, nf), (e, ne)); T(side, (a, na), (e, ne), (c, nc)); }
                }
                if (i % 2 == 0) b.Lathe(V(i, s * ((open ? Rim(i, s) : h) + 0.34f), -0.2f), [new(0.075f, 0), new(0.075f, 1.2f), new(0.05f, 1.245f), new(0, 1.25f)], 10, new Color(124, 130, 142, 130));
            }
            if (i % 6 == 0 && !tk.Mall[i] && !(gone && tk.Hole[i] > -2)) b.Box(V(i, 0, 0), Vector3.Normalize(V(i + 1, 0, 0) - V(i, 0, 0)), new(2.2f, 0.05f, 0.25f), new Color(200, 204, 220, 255));
        }
        Vector2 o = Track.P[0], f0 = Track.T[0], r = Track.N[0]; var f3 = Vector3.Normalize(new Vector3(f0.X, tk.Slope[0], f0.Y)); Vector3 L(float a, float s, float y) { var p = o + f0 * a + r * s; return new(p.X, y + tk.H[0] + tk.Slope[0] * a, p.Y); }
        int cells = (int)(2 * h / 1.5f); float cw = 2 * h / cells;
        for (int a = 0; a < 2; a++) for (int k = 0; k < cells; k++) b.Box(L(a * 1.5f, -h + cw * (k + 0.5f), 0.02f), f3, new(1.5f, 0.06f, cw), (k + a) % 2 == 0 ? new Color(245, 245, 245, 255) : new Color(26, 28, 36, 255));
        var ff = new Vector3(f0.X, 0, f0.Y); foreach (int s in new[] { -1, 1 }) b.Box(L(0.7f, s * (h + 1.6f), 4), ff, new(1, 9, 1), new Color(56, 62, 82, 255));
        b.Box(L(0.7f, 0, 8), ff, new(1.2f, 1.6f, 2 * h + 4.2f), city ? new Color(34, 36, 41, 130) : new Color(236, 240, 248, 255)); if (city) { var rt = new Vector3(Track.N[0].X, 0, Track.N[0].Y); Sign(b, "START", L(0.08f, -h * 0.42f, 8), rt, -ff, 1.55f, 232); Sign(b, "FINISH", L(0.08f, h * 0.42f, 8), rt, -ff, 1.55f, 232); } else foreach (int s in new[] { -1, 1 }) b.Box(L(0.7f + s * 0.62f, 0, 8), ff, new(0.05f, 0.28f, 2 * h + 2), new Color(104, 208, 255, 150));
        if (city) { if (tk.Def.Scenery && !Rough) City(b, tk, shore); else Mall(b, tk, new()); return; }
        if (!tk.Def.Scenery || Rough) return; if (Wild) { Country(b, tk); return; } var g = new Random(4); int want = (int)Math.Clamp((hi.X - lo.X) * (hi.Y - lo.Y) / 800, 80, 600);
        for (int i = 0; i < want; i++)
        {
            var p = new Vector2(lo.X + g.NextSingle() * (hi.X - lo.X), lo.Y + g.NextSingle() * (hi.Y - lo.Y)); float y = 3 + g.Next(18), w = 5 + g.Next(9), k = 0.92f + 0.08f * g.NextSingle(); if (Vector2.Distance(p, Track.P[Track.Nearest(p)]) < h + (tk.HasWalls ? 24 : 15) || tk.Def.Props.Any(q => Vector2.Distance(q.Pos, p) < w + 6 * q.Scale)) continue;
            var bc = Theme switch { 1 => new Color(198, 216, 234, 220), 2 => new Color(226, 228, 232, 220), 3 => new Color(66, 64, 104, 220), _ => new Color(226, 200, 186, 220) }; b.Block(new(p.X, tk.Ground(p, out _) - 1, p.Y), w, y + 1, new Color((byte)(bc.R * k), (byte)(bc.G * k), (byte)(bc.B * k), (byte)220));
        }
    });
    /// <summary>Cross-section of the crash barrier: distance behind the road edge, height.</summary>
    static readonly Vector2[] beam = [new(0.24f, 0.44f), new(0.06f, 0.52f), new(0.06f, 0.64f), new(0.20f, 0.74f), new(0.06f, 0.84f), new(0.06f, 0.96f), new(0.24f, 1.04f)];
    /// <summary>One step of a drivable wall: a blue grid curving up from the road, a plain back and a red lip on top.</summary>
    static void WallPiece(Builder b, int i, int s, float w0, float w1)
    {
        var tk = Track.Cur; int j = (i + 1) % Track.Count; bool city = Theme == 4, tube = tk.Tube[i] || tk.Tube[j]; int M = tube ? 32 : MathF.Max(w0, w1) > 16 ? 26 : 14; var back = Wild ? Stone : new Color(70, 78, 96, 255); var lip = city ? CityWhite : new Color(150, 176, 204, 150); if (w0 > 8 && w1 <= 0 || tube && w0 <= 0)
        {   int e0 = w0 > 0 ? i : j;   // cut off in mid-air: a thin bright edge shows where the jump starts
            for (int k = 0; k < M; k++) { var (p, u, _) = At(e0, k); var (q, u2, _) = At(e0, k + 1); b.Box((p + q) / 2 - (u + u2) * 0.1f, Vector3.Normalize(q - p), new(Vector3.Distance(p, q) + 0.05f, 0.3f, 0.3f), city ? CityWhite : new Color(104, 200, 255, 150)); } return;
        }
        (Vector3 p, Vector3 u, float o) At(int q, int k) { float o0 = tk.Broken(q) && tk.HoleSg[q] == s ? Math.Clamp(tk.Hole[q] - Track.Half, 0, Baked.Foot) : 0, o = o0 + ((q == i ? w0 : w1) - o0) * k / M; var f = tk.Wall(q, q, 0, o, s); return (f.Pos, f.Up, o); }
        for (int k = 0; k < M; k++)
        {
            var c = new[] { At(i, k), At(i, k + 1), At(j, k + 1), At(j, k) }; Color Tone(int z) => tube ? new((byte)Math.Min(255, (i % 8 + (z < 2 ? 0 : 1)) * 32), (byte)MathF.Min(255, c[z].o * 7), (byte)0, (byte)183) : city ? new((byte)Math.Min(255, (i % 8 + (z < 2 ? 0 : 1)) * 32), (byte)MathF.Min(255, c[z].o * 9), (byte)(tk.Mall[i] ? 255 : 0), (byte)181) : new((byte)((z < 2 ? i : i + 1) % 2 * 255), (byte)MathF.Min(255, c[z].o * 9), (byte)0, (byte)180);
            foreach (int z in s > 0 ? new[] { 0, 1, 2, 0, 2, 3 } : new[] { 0, 2, 1, 0, 3, 2 }) b.Vert(c[z].p + c[z].u * 0.01f, c[z].u, Tone(z)); foreach (int z in s > 0 ? new[] { 0, 2, 1, 0, 3, 2 } : new[] { 0, 1, 2, 0, 2, 3 }) b.Vert(c[z].p - c[z].u * 0.45f, -c[z].u, back);
        }
        if (tube) return; var (a, ua, _) = At(i, M); var (e, ue, _) = At(j, M); var d = e - a; if (d.Length() > 0.01f) b.Box((a + e) / 2 - (ua + ue) * 0.1f, Vector3.Normalize(d), new(d.Length() + 0.12f, 0.16f, 0.22f), lip);
    }
    internal sealed class Builder
    {
        public readonly List<Vector3> P = new(), N = new(); public readonly List<Color> C = new(); public readonly List<bool> S = new(); /* small: people, left out where nobody could make them out */ public bool Small;
        public void Quad(Vector3 a, Vector3 b, Vector3 c, Vector3 d, Color col) { var n = Vector3.Cross(b - a, c - a); if (n.LengthSquared() < 1e-10f) n = Vector3.Cross(c - a, d - a); if (n.LengthSquared() < 1e-12f) return; n = Vector3.Normalize(n); foreach (var v in new[] { a, b, c, a, c, d }) { P.Add(v); N.Add(n); C.Add(col); S.Add(Small); } }
        public void Vert(Vector3 p, Vector3 n, Color c) { P.Add(p); N.Add(n); C.Add(c); S.Add(Small); }
        /// <summary>Faces away from the prop's own upright axis, so the order of the corners does not matter.</summary>
        public void Tri(Vector3 a, Vector3 b, Vector3 c, Color col) { var n = Vector3.Cross(b - a, c - a); if (n.LengthSquared() < 1e-10f) return; n = Vector3.Normalize(n); var m = (a + b + c) / 3; if (Vector3.Dot(n, new(m.X, 0.25f, m.Z)) < 0) { (b, c) = (c, b); n = -n; } Vert(a, n, col); Vert(b, n, col); Vert(c, n, col); }
        /// <summary>A flat piece that can be seen from both sides.</summary>
        public void Tri2(Vector3 a, Vector3 b, Vector3 c, Vector3 d, Color col) { Quad(a, b, c, d, col); Quad(d, c, b, a, col); }
        public void Lathe(Vector3 o, Vector2[] q, int seg, Color c)
        {
            for (int k = 0; k + 1 < q.Length; k++) { Vector2 d = q[k + 1] - q[k]; var m = Vector2.Normalize(new Vector2(d.Y, -d.X)); for (int i = 0; i < seg; i++) { Vector3 D(int j) { float a = j * MathF.Tau / seg; return new(MathF.Cos(a), 0, MathF.Sin(a)); } Vector3 e = D(i), f = D(i + 1), ne = e * m.X + Vector3.UnitY * m.Y, nf = f * m.X + Vector3.UnitY * m.Y, U = Vector3.UnitY;
                Vector3 a0 = o + e * q[k].X + U * q[k].Y, a1 = o + f * q[k].X + U * q[k].Y, b0 = o + e * q[k + 1].X + U * q[k + 1].Y, b1 = o + f * q[k + 1].X + U * q[k + 1].Y; Vert(a0, ne, c); Vert(b0, ne, c); Vert(b1, nf, c); Vert(a0, ne, c); Vert(b1, nf, c); Vert(a1, nf, c); } }
        }
        public void Spike(Vector3 o, Vector3 d, float len, float w, Color c)
        {
            d = Vector3.Normalize(d); var u = Vector3.Normalize(Vector3.Cross(d, Vector3.UnitZ)); var t = Vector3.Cross(d, u); Vector3 V(int k, float h, float s) { float a = k * MathF.Tau / 6; return o + d * h + (u * MathF.Cos(a) + t * MathF.Sin(a)) * s; }
            void F(Vector3 a, Vector3 b, Vector3 e) { var n = Vector3.Normalize(Vector3.Cross(b - a, e - a)); if (Vector3.Dot(n, (a + b + e) / 3 - o - d * len * 0.45f) < 0) { (b, e) = (e, b); n = -n; } Vert(a, n, c); Vert(b, n, c); Vert(e, n, c); }
            for (int k = 0; k < 6; k++) { F(V(k, 0, w * 0.75f), V(k + 1, 0, w * 0.75f), V(k, len * 0.66f, w)); F(V(k + 1, 0, w * 0.75f), V(k + 1, len * 0.66f, w), V(k, len * 0.66f, w)); F(V(k, len * 0.66f, w), V(k + 1, len * 0.66f, w), o + d * len); }
        }
        /// <summary>A box with cut edges that catch the light.</summary>
        public void Bevel(Vector3 o, Vector3 size, float k, Color c)
        {
            var h = size / 2; var i = h - new Vector3(k); void F(Vector3 a, Vector3 b, Vector3 d, Vector3 e) { var n = Vector3.Cross(b - a, d - a); if (Vector3.Dot(n, a + b + d + e) < 0) (b, e) = (e, b); Quad(o + a, o + b, o + d, o + e, c); }
            foreach (int s in new[] { -1, 1 })
            {
                F(new(s * h.X, -i.Y, -i.Z), new(s * h.X, i.Y, -i.Z), new(s * h.X, i.Y, i.Z), new(s * h.X, -i.Y, i.Z)); F(new(-i.X, s * h.Y, -i.Z), new(i.X, s * h.Y, -i.Z), new(i.X, s * h.Y, i.Z), new(-i.X, s * h.Y, i.Z)); F(new(-i.X, -i.Y, s * h.Z), new(i.X, -i.Y, s * h.Z), new(i.X, i.Y, s * h.Z), new(-i.X, i.Y, s * h.Z));
                foreach (int t in new[] { -1, 1 })
                {
                    F(new(s * h.X, t * i.Y, -i.Z), new(s * h.X, t * i.Y, i.Z), new(s * i.X, t * h.Y, i.Z), new(s * i.X, t * h.Y, -i.Z)); F(new(s * h.X, -i.Y, t * i.Z), new(s * h.X, i.Y, t * i.Z), new(s * i.X, i.Y, t * h.Z), new(s * i.X, -i.Y, t * h.Z)); F(new(-i.X, s * h.Y, t * i.Z), new(i.X, s * h.Y, t * i.Z), new(i.X, s * i.Y, t * h.Z), new(-i.X, s * i.Y, t * h.Z));
                    foreach (int q in new[] { -1, 1 }) { Vector3 a = new(s * h.X, t * i.Y, q * i.Z), b = new(s * i.X, t * h.Y, q * i.Z), d = new(s * i.X, t * i.Y, q * h.Z), n = Vector3.Normalize(new Vector3(s, t, q)); if (Vector3.Dot(Vector3.Cross(b - a, d - a), n) < 0) (b, d) = (d, b); Vert(o + a, n, c); Vert(o + b, n, c); Vert(o + d, n, c); }
                }
            }
        }
        /// <summary>Simple tower with softened edges.</summary>
        public void Block(Vector3 o, float w, float h, Color c)
        {
            float r = w / 2, k = MathF.Min(0.7f, w * 0.1f); Vector2[] q = [new(r - k, r), new(r, r - k), new(r, k - r), new(r - k, -r), new(k - r, -r), new(-r, k - r), new(-r, r - k), new(k - r, r)]; Vector3 V(int i, float y, float s) { var p = q[i % 8] * s; return o + new Vector3(p.X, y, p.Y); } float t = (r - k) / r;
            for (int i = 0; i < 8; i++) { Quad(V(i + 1, 0, 1), V(i + 1, h - k, 1), V(i, h - k, 1), V(i, 0, 1), c); Quad(V(i + 1, h - k, 1), V(i + 1, h, t), V(i, h, t), V(i, h - k, 1), c); } Quad(V(3, h, t), V(4, h, t), V(7, h, t), V(0, h, t), c); Quad(V(1, h, t), V(2, h, t), V(3, h, t), V(0, h, t), c); Quad(V(4, h, t), V(5, h, t), V(6, h, t), V(7, h, t), c);
        }
        /// <summary>A box with rounded edges: narrow strips whose light runs smoothly from one side to the next.</summary>
        public void Rounded(Vector3 o, Vector3 x, Vector3 y, Vector3 z, float r, Color c)
        {
            Vector3[] a = [x, y, z], n = [Vector3.Normalize(x), Vector3.Normalize(y), Vector3.Normalize(z)];
            Vector3 P(int face, Vector3 s) { var p = o; for (int k = 0; k < 3; k++) p += (a[k] - (k == face ? default : n[k] * r)) * s[k]; return p; }
            void T(Vector3 p, Vector3 np, Vector3 q, Vector3 nq, Vector3 w, Vector3 nw) { if (Vector3.Dot(Vector3.Cross(q - p, w - p), np + nq + nw) < 0) { (q, w) = (w, q); (nq, nw) = (nw, nq); } Vert(p, np, c); Vert(q, nq, c); Vert(w, nw, c); }
            for (int k = 0; k < 3; k++) { int i = (k + 1) % 3, j = (k + 2) % 3; foreach (float s in new[] { -1f, 1f })
            {
                Vector3 S(float si, float sj, float sk) { Vector3 v = default; v[i] = si; v[j] = sj; v[k] = sk; return v; } var m = n[k] * s; T(P(k, S(-1, -1, s)), m, P(k, S(1, -1, s)), m, P(k, S(1, 1, s)), m); T(P(k, S(-1, -1, s)), m, P(k, S(1, 1, s)), m, P(k, S(-1, 1, s)), m);
                foreach (float t in new[] { -1f, 1f }) { Vector3 e0 = S(s, t, -1), e1 = S(s, t, 1), ni = n[i] * s, nj = n[j] * t; T(P(i, e0), ni, P(j, e0), nj, P(j, e1), nj); T(P(i, e0), ni, P(j, e1), nj, P(i, e1), ni); } // edge along k
            } }
            for (int q = 0; q < 8; q++) { var s = new Vector3((q & 1) * 2 - 1, (q >> 1 & 1) * 2 - 1, (q >> 2) * 2 - 1); T(P(0, s), n[0] * s.X, P(1, s), n[1] * s.Y, P(2, s), n[2] * s.Z); }
        }
        public void Box(Vector3 o, Vector3 fwd, Vector3 size, Color c)
        {
            Vector3 x = fwd * size.X / 2, y = Vector3.UnitY * size.Y / 2, z = Vector3.Cross(fwd, Vector3.UnitY) * size.Z / 2;
            if (MathF.Min(size.X, MathF.Min(size.Y, size.Z)) is >= 0.24f and var least) { Rounded(o, x, y, z, MathF.Min(0.14f, least * 0.2f), c); return; }
            void F(Vector3 n, Vector3 u, Vector3 v) { if (Vector3.Dot(Vector3.Cross(u, v), n) < 0) v = -v; Quad(o + n - u - v, o + n + u - v, o + n + u + v, o + n - u + v, c); }
            F(x, y, z); F(-x, y, z); F(y, x, z); F(-y, x, z); F(z, x, y); F(-z, x, y);
        }
    }
    static Mesh Build(Action<Builder> f)
    {
        var b = new Builder(); f(b); return Pack(b, Enumerable.Range(0, b.P.Count / 3).ToList());
    }
    /// <summary>A piece of the world. Only pieces in view are drawn, nearest first, so hidden ones cost nothing.</summary>
    sealed class Chunk { public Mesh M; public Vector3 Lo, Hi; public bool Small, Ice; public float Far; }
    List<Chunk> world = new(); readonly List<Chunk> seen = new(); const float Cell = 70;
    static List<Chunk> Pieces(Action<Builder> f)
    {
        var b = new Builder(); f(b); var cells = new Dictionary<(int, int, bool, bool), List<int>>();
        for (int t = 0; t < b.P.Count / 3; t++) { var m = (b.P[t * 3] + b.P[t * 3 + 1] + b.P[t * 3 + 2]) / 3; var key = ((int)MathF.Floor(m.X / Cell), (int)MathF.Floor(m.Z / Cell), b.S[t * 3], b.C[t * 3].A == 191); if (!cells.TryGetValue(key, out var l)) cells[key] = l = new(); l.Add(t); }
        return cells.Select(c => { Vector3 lo = new(1e9f), hi = new(-1e9f); foreach (int t in c.Value) for (int k = 0; k < 3; k++) { lo = Vector3.Min(lo, b.P[t * 3 + k]); hi = Vector3.Max(hi, b.P[t * 3 + k]); } return new Chunk { M = Pack(b, c.Value), Lo = lo, Hi = hi, Small = c.Key.Item3, Ice = c.Key.Item4 }; }).ToList();
    }
    /// <summary>Draws the pieces the current camera can see. people: how far away spectators are still worth drawing.</summary>
    void DrawPieces(Vector3 eye, float range, float people, int ice)
    {
        var m = Raymath.MatrixMultiply(Rlgl.GetMatrixModelview(), Rlgl.GetMatrixProjection()); Vector4 r1 = new(m.M11, m.M12, m.M13, m.M14), r2 = new(m.M21, m.M22, m.M23, m.M24), r4 = new(m.M41, m.M42, m.M43, m.M44); Span<Vector4> side = [r4 + r1, r4 - r1, r4 + r2, r4 - r2]; seen.Clear();
        foreach (var p in world)
        {
            if (ice == 0 && p.Ice || ice == 1 && !p.Ice) continue;
            p.Far = Vector3.Distance(eye, Vector3.Clamp(eye, p.Lo, p.Hi)); if (p.Far > (p.Small ? MathF.Min(range, people) : range)) continue;
            bool away = false; foreach (var q in side) if (q.X * (q.X > 0 ? p.Hi.X : p.Lo.X) + q.Y * (q.Y > 0 ? p.Hi.Y : p.Lo.Y) + q.Z * (q.Z > 0 ? p.Hi.Z : p.Lo.Z) + q.W < 0) { away = true; break; } if (!away) seen.Add(p);
        }
        seen.Sort((a, b) => ice == 1 ? b.Far.CompareTo(a.Far) : a.Far.CompareTo(b.Far)); foreach (var p in seen) DrawMesh(p.M, mat, Matrix4x4.Identity);
    }
    static Mesh Pack(Builder b, List<int> tris)
    {
        int n = tris.Count * 3; var m = new Mesh(n, n / 3); m.AllocVertices(); m.AllocNormals(); m.AllocColors();
        for (int j = 0; j < n; j++)
        {
            int i = tris[j / 3] * 3 + j % 3;
            (m.Vertices[j * 3], m.Vertices[j * 3 + 1], m.Vertices[j * 3 + 2]) = (b.P[i].X, b.P[i].Y, b.P[i].Z); (m.Normals[j * 3], m.Normals[j * 3 + 1], m.Normals[j * 3 + 2]) = (b.N[i].X, b.N[i].Y, b.N[i].Z);
            (m.Colors[j * 4], m.Colors[j * 4 + 1], m.Colors[j * 4 + 2], m.Colors[j * 4 + 3]) = (b.C[i].R, b.C[i].G, b.C[i].B, b.C[i].A);
        }
        UploadMesh(ref m, false); return m;
    }
    void Box(Vector3 size, Vector3 at, Color c, Matrix4x4 parent, float emit = 0)
    {
        if (emit != emitNow) Set(solid, "emit", emitNow = emit);
        mat.Maps[(int)MaterialMapIndex.Albedo].Color = c; DrawMesh(Model.Soft, mat, Matrix4x4.Transpose(Matrix4x4.CreateScale(size) * Matrix4x4.CreateTranslation(at) * parent * mirror));
    }
    static Vector3 At(Vector2 p, float y = 0) => new(p.X, y, p.Y);
    /// <summary>A point above the road or ground at this place.</summary>
    /// <summary>The same for something on or around a car, also while it flies.</summary>
    /// <summary>A point on a vehicle in its own measures. On the motorcycle it leans into the curve along with everything else.</summary>
    Vector3 Spot(CarView c, int i, float x, float y, float z) { float sz = c.S.Size; x *= sz; y *= sz; z *= sz; if (c.S.Kind == CarKind.Bike) (y, z) = (y * MathF.Cos(lean[i]) - z * MathF.Sin(lean[i]), z * MathF.Cos(lean[i]) + y * MathF.Sin(lean[i])); var f = new Vector2(MathF.Cos(c.Yaw), MathF.Sin(c.Yaw)); return On(c, c.Pos + f * x + new Vector2(-f.Y, f.X) * z, y); }
    Vector3 On(CarView c, Vector2 p, float y = 0) { if (Showroom || c.S.Air <= 0) return On(p, y); var s = c.Seat(); return s.Pos + s.Dir(p - c.Pos) + s.Up * y; }
    Vector3 On(Vector2 p, float y = 0) { if (Showroom) return new(p.X, y, p.Y); var s = Track.Fold(p); return s.Pos + s.Up * y; }
    /// <summary>A direction on the map as a real one at this place, up the wall if there is one.</summary>
    static Vector3 Way(Vector2 at, Vector2 v) => Track.Fold(at).Dir(v);
    static Color A(Color c, float a) => new(c.R, c.G, c.B, (byte)(Math.Clamp(a, 0, 1) * 255));
    Vector3 Rnd() => new(rng.NextSingle() * 2 - 1, rng.NextSingle() * 2 - 1, rng.NextSingle() * 2 - 1);

    // ---- effects ----
    void Sparks(Vector3 p, int n, float spd, float size, float life, Color c, float grav = 12, Vector3 bias = default, float stretch = 0.035f)
    {
        float g = Showroom ? 0 : Track.Height(new(p.X, p.Z)); for (int i = 0; i < n && sparks.Count < 1500; i++) { var v = Rnd() * spd; v.Y = MathF.Abs(v.Y); float l = life * (0.5f + rng.NextSingle()); sparks.Add(new Spark { G = g, P = p, V = v + bias, Life = l, Max = l, Size = size * (0.6f + rng.NextSingle() * 0.8f), Grav = grav, Stretch = stretch, C = c }); }
    }
    void Shards(Vector3 p, int n, float spd, float size, Func<Color> c, Vector3 bias = default)
    { float g = Showroom ? 0 : Track.Height(new(p.X, p.Z)); for (int i = 0; i < n && shards.Count < 500; i++) { var v = Rnd() * spd; v.Y = MathF.Abs(v.Y) + 3; float l = 0.5f + rng.NextSingle() * 0.5f; shards.Add(new Shard { G = g, P = p, V = v + bias, R = Rnd() * 9, Life = l, Max = l, Size = size * (0.5f + rng.NextSingle()), C = c() }); } }
    void Boom(Vector3 p, float s, View v)
    {
        // first a flash, then a ball of fire that turns to smoke while it rises, dust along the ground, burning pieces and soot
        float k = s / 3.6f; var air = new Vector3(0, 0.6f, 0); Vector3 Dome0() { var d = Vector3.Normalize(Rnd() + new Vector3(0, 0.55f, 0)); d.Y = MathF.Abs(d.Y); return d; } void Add(Puff q) { q.Life = q.Max; q.Seed = rng.Next(200); if (puffs.Count < 620) puffs.Add(q); }
        Sparks(p + air, 1, 0, s * 2.3f, 0.10f, new(255, 205, 130, 255), 0);
        for (int i = 0; i < 17; i++) { var d = Dome0(); Add(new Puff { P = p + air + d * (0.5f * k), V = d * ((4 + 10 * rng.NextSingle()) * k), Max = 0.65f + 0.6f * rng.NextSingle(), Size = (1.5f + 1.3f * rng.NextSingle()) * k, Dark = 0.6f, Heat = 1 }); }
        for (int i = 0; i < 8; i++) { var d = Dome0(); Add(new Puff { P = p + air + d * k, V = d * ((2 + 5 * rng.NextSingle()) * k) + new Vector3(0, 2.2f, 0), Max = 1.5f + 1.3f * rng.NextSingle(), Size = (2.0f + 1.6f * rng.NextSingle()) * k, Dark = 0.62f, Heat = 0.72f, Thin = 0.22f, Sink = -1.2f }); }
        for (int i = 0; i < 14; i++) { float a = (i + rng.NextSingle()) / 14 * MathF.Tau; var d = new Vector3(MathF.Cos(a), 0.05f, MathF.Sin(a)); Add(new Puff { P = p + d * k, V = d * ((13 + 6 * rng.NextSingle()) * k), Max = 0.7f + 0.4f * rng.NextSingle(), Size = 1.9f * k, Dark = 0.35f, Thin = 0.55f, Sink = 1.2f }); }
        Sparks(p + air, 90, s * 6.5f, 0.17f, 0.8f, new(255, 168, 70, 255), 20, new(0, 5, 0), 0.045f); Sparks(p + air, 40, s * 2.6f, 0.07f, 1.3f, new(255, 120, 40, 255), 7, new(0, 5, 0), 0.03f); rings.Add(new Ring { P = p - new Vector3(0, 0.3f, 0), Max = 0.32f, Size = s * 2.4f, C = new(255, 190, 120, 255) });
        float g = Track.Height(new(p.X, p.Z)); for (int i = 0; i < 9 && shards.Count < 500; i++) { var d = Dome0(); float l = 1.1f + 0.9f * rng.NextSingle(); shards.Add(new Shard { G = g, P = p + air, V = d * ((7 + 9 * rng.NextSingle()) * k) + new Vector3(0, 5, 0), R = Rnd() * 11, Life = l, Max = l, Size = (0.28f + 0.4f * rng.NextSingle()) * k, C = new Color(38, 37, 42, 255), Burns = i < 6 }); }
        blasts.Add(new Blast { P = p, C = new(1, 0.52f, 0.20f), Max = 0.75f, Power = 15 * k }); { var sf = Track.Fold(new(p.X, p.Z)); if (soot.Count > 24) soot.RemoveAt(0); soot.Add((sf.Pos + sf.Up * 0.03f, sf.Dir(Vector2.UnitX), sf.Dir(Vector2.UnitY), s * 1.1f, time)); } Near(new(p.X, p.Z), v, 1);
    }
    float testBoom; /// <summary>Test switch: something blows up ahead every two seconds.</summary>
    public void TestBoom(View? v) { if (v?.Mine is not { } m || time < testBoom) return; testBoom = time + 2; var p = Track.P[(Track.Nearest(m.Pos) + (int)((22 + m.S.Vel.Length() * 0.5f) / Track.Step)) % Track.Count] + Track.N[Track.Nearest(m.Pos)] * 3; OnEvent(new GameEvent { Type = Ev.Wreck, Pos = p, A = 1 }, v); }
    void Near(Vector2 p, View v, float s) { if (v.Mine is { } m) shake = MathF.Max(shake, s * Math.Clamp(1 - Vector2.Distance(m.Pos, p) / 40, 0, 1)); }

    public void OnEvent(GameEvent e, View v)
    {
        switch (e.Type)
        {
            case Ev.Shot when e.A < World.Max:
                bullets.Add(new Bullet { Pos = e.Pos + e.Vel * e.Age, Vel = e.Vel, Owner = e.A, Age = e.Age, Small = e.B == 254 }); Sparks(On(e.Pos, e.B == 254 ? 0.6f : 1.7f), 1, 0, e.B == 254 ? 0.7f : 1.3f, 0.05f, Hot, 0, At(v.Cars[e.A].S.Vel)); if (e.A == v.Me && e.B != 254) { kick = MathF.Max(kick, 2.2f); shake = MathF.Max(shake, 0.10f); } break;
            case Ev.Clang: clang[Math.Min((int)e.A, World.Max - 1)] = time; bullets.Add(new Bullet { Pos = e.Pos, Vel = e.Vel, Owner = e.A, Age = World.BulletLife * 0.5f }); Sparks(On(e.Pos, 1), 12, 9, 0.2f, 0.3f, new(255, 226, 150, 255), 10); rings.Add(new Ring { P = On(e.Pos, 1), Max = 0.18f, Size = 1.4f, C = new(200, 205, 215, 255) }); break;
            case Ev.Flat: Shards(On(e.Pos, 0.5f), 7, 5, 0.22f, () => new Color(24, 24, 28, 255), At(v.Cars[Math.Min((int)e.A, 7)].S.Vel * 0.5f)); rings.Add(new Ring { P = On(e.Pos, 0.2f), Max = 0.3f, Size = 3, C = new(220, 225, 235, 255) }); if (e.A == v.Me) shake = MathF.Max(shake, 0.5f); break;
            case Ev.Land: { var c = v.Cars[Math.Min((int)e.A, World.Max - 1)]; var g = On(c, c.Pos, 0.1f); rings.Add(new Ring { P = g, Max = 0.35f, Size = 5, C = Blue }); Sparks(g, 18, 8, 0.22f, 0.35f, new(255, 214, 140, 255), 14, At(c.S.Vel * 0.6f) + new Vector3(0, 2, 0)); if (c == v.Mine) { shake = MathF.Max(shake, 0.45f); kick = 4; } break; }
            case Ev.Hop: { var c = v.Cars[Math.Min((int)e.A, World.Max - 1)]; Sparks(On(c.Pos, 0.1f), 6, 3, 0.16f, 0.25f, Wind, 8, At(c.S.Vel * 0.4f)); springs[Math.Min((int)e.A, World.Max - 1)].Vh = 1.1f; break; }
            case Ev.Grind: { var c = v.Cars[Math.Min((int)e.A, World.Max - 1)]; Sparks(On(c, c.Pos, 0.1f), 26, 9, 0.2f, 0.4f, new(255, 210, 130, 255), 14, At(c.S.Vel * 0.6f)); if (c == v.Mine) { shake = MathF.Max(shake, 0.22f); kick = 4; } break; }
            case Ev.Hook: Sparks(On(e.Pos, 1), 20, 9, 0.22f, 0.35f, new(255, 220, 150, 255)); rings.Add(new Ring { P = On(e.Pos, 0.8f), Max = 0.25f, Size = 3, C = new(220, 226, 236, 255) }); if (e.A == v.Me) { kick = 8; shake = MathF.Max(shake, 0.3f); } break;
            case Ev.Fuel: { var c = v.Cars[Math.Min((int)e.A, World.Max - 1)]; Sparks(On(c, c.Pos + c.S.Fwd * 2, 0.9f), 26, 6, 0.3f, 0.5f, Ui.Accent, 0, Way(c.Pos, c.S.Vel * 0.85f)); if (e.A == v.Me) { FuelAge = 0; FuelAmount = e.B; } break; }
            case Ev.Fixed: Sparks(On(v.Cars[Math.Min((int)e.A, 7)].Pos, 0.6f), 14, 5, 0.22f, 0.4f, Ui.Accent, 5, At(v.Cars[Math.Min((int)e.A, 7)].S.Vel)); break;
            case Ev.Ult: var uc = e.B == CarKind.Taxi ? Cab : new Color(195, 238, 255, 255); rings.Add(new Ring { P = On(e.Pos, 0.2f), Max = 0.5f, Size = 9, C = uc }); Sparks(On(e.Pos, 0.8f), 46, 11, 0.4f, 0.7f, uc, 6, At(v.Cars[Math.Min((int)e.A, 7)].S.Vel * 0.6f)); if (e.A == v.Me) kick = 8; break;
            case Ev.Oil: for (int i = 0; i < 26; i++) { var d = Rnd() * 4; Shards(On(e.Pos, 0.4f), 1, 3.5f, 0.17f, () => new Color(16, 16, 20, 255), d); } break;
            case Ev.Metal: rings.Add(new Ring { P = On(e.Pos, 0.3f), Max = 0.45f, Size = 8, C = new(225, 232, 245, 255) }); Sparks(On(e.Pos, 1), 40, 11, 0.3f, 0.6f, new(235, 240, 250, 255), 9, Way(e.Pos, v.Cars[Math.Min((int)e.A, 7)].S.Vel * 0.7f)); if (e.A == v.Me) { kick = 9; shake = MathF.Max(shake, 0.4f); } break;
            case Ev.Big: rings.Add(new Ring { P = On(e.Pos, 0.3f), Max = 0.5f, Size = 9, C = new(255, 190, 90, 255) }); Sparks(On(e.Pos, 1), 36, 9, 0.35f, 0.6f, new(255, 205, 120, 255), 5, Way(e.Pos, v.Cars[Math.Min((int)e.A, 7)].S.Vel * 0.8f)); if (e.A == v.Me) { kick = -6; shake = MathF.Max(shake, 0.3f); } break;
            case Ev.Wave:
            {   // it runs along the road, with the dust it throws up
                var g = Track.Fold(e.Pos); var tone = new Color(150, 190, 255, 255); var mid = g.Pos + g.Up * 0.25f; foreach (var (big, max) in new[] { (World.WaveReach, 0.55f), (World.WaveReach * 0.72f, 0.42f), (World.WaveReach * 0.4f, 0.3f) }) rings.Add(new Ring { P = mid, X = g.T3, Z = g.N3, Max = max, Size = big, C = tone });
                for (int i = 0; i < 44; i++) { float a = i * MathF.Tau / 44 + rng.NextSingle() * 0.1f; var d = g.T3 * MathF.Cos(a) + g.N3 * MathF.Sin(a); Sparks(mid + d * 1.8f, 1, 1.5f, 0.30f, 0.45f, tone, 2, d * (24 + 8 * rng.NextSingle()) + g.Up * 2, 0.10f); if (i % 2 == 0 && puffs.Count < 600) { float l = 0.7f + 0.4f * rng.NextSingle(); puffs.Add(new Puff { P = mid + d * 2.4f, V = d * (15 + 6 * rng.NextSingle()) + g.Up * 1.2f, Life = l, Max = l, Size = 1.5f + rng.NextSingle(), Dark = 0.1f, Thin = 0.5f, Seed = rng.Next(200) }); } }
                blasts.Add(new Blast { P = mid + g.Up * 0.5f, C = new(0.55f, 0.72f, 1), Max = 0.35f, Power = 9 }); Near(e.Pos, v, 1); if (e.A == v.Me) { shake = MathF.Max(shake, 0.7f); kick = 9; } break;
            }
            case Ev.Ride: { var c = v.Cars[Math.Min((int)e.B, 7)]; rings.Add(new Ring { P = On(e.Pos, 0.3f), Max = 0.4f, Size = 6, C = Cab }); Sparks(On(c, c.Pos, 1), 40, 9, 0.32f, 0.55f, Cab, 5, Way(e.Pos, c.S.Vel * 0.85f)); if (e.A == v.Me || e.B == v.Me) { kick = 6; shake = MathF.Max(shake, 0.35f); } break; }
            case Ev.DropOff when e.B < World.Max: { var c = v.Cars[e.B]; Sparks(On(c, c.Pos, 1), 24, 7, 0.28f, 0.45f, Cab, 5, Way(e.Pos, c.S.Vel * 0.8f)); break; }
            case Ev.Heal: { var c = v.Cars[Math.Min((int)e.A, 7)]; rings.Add(new Ring { P = On(e.Pos, 0.2f), Max = 0.45f, Size = 6, C = new(255, 120, 120, 255) }); Sparks(On(c, c.Pos, 1.2f), 34, 6, 0.32f, 0.6f, new(255, 190, 190, 255), -3, Way(e.Pos, c.S.Vel * 0.85f)); if (e.A == v.Me) kick = 4; break; }
            case Ev.Dome: rings.Add(new Ring { P = On(e.Pos, 0.2f), Max = 0.4f, Size = 5.5f, C = Ui.Accent }); Sparks(On(e.Pos, 1), 16, 8, 0.35f, 0.5f, Ui.Accent, 4); break;
            case Ev.Block: domeHit[e.B] = 1; Sparks(On(e.Pos, 1.2f), 7, 8, 0.28f, 0.3f, Ui.Accent); break;
            case Ev.Pop: rings.Add(new Ring { P = On(e.Pos, 0.3f), Max = 0.4f, Size = 6.5f, C = Ui.Accent }); for (int i = 0; i < 60; i++) { float a = rng.NextSingle() * MathF.Tau, u = rng.NextSingle(); var q = new Vector3(MathF.Cos(a) * MathF.Sqrt(1 - u * u), u, MathF.Sin(a) * MathF.Sqrt(1 - u * u)); Sparks(On(e.Pos) + q * Dome.Radius, 1, 1.5f, 0.4f, 0.5f, Ui.Accent, 9, q * 5); } break;
            case Ev.Hit: Sparks(On(e.Pos, 1), 7, 9, 0.3f, 0.3f, Hot); if (e.B == v.Me) shake = MathF.Max(shake, 0.18f); if (e.A == v.Me) HitMark = 0; break;
            case Ev.Crash: Sparks(On(e.Pos, 0.7f), 8 + e.B / 2, 11, 0.22f, 0.4f, new(255, 205, 120, 255)); Shards(On(e.Pos, 0.7f), 3 + e.B / 5, 7, 0.3f, () => new Color(190, 196, 214, 255)); if (e.A == v.Me) shake = MathF.Max(shake, 0.25f + e.B / 60f); break;
            case Ev.Ram: Sparks(On(e.Pos, 0.8f), 18, 13, 0.22f, 0.4f, new(255, 205, 120, 255)); rings.Add(new Ring { P = On(e.Pos, 0.4f), Max = 0.25f, Size = 4, C = new(120, 130, 150, 255) }); Shards(On(e.Pos, 0.8f), 8, 8, 0.35f, () => new Color(190, 196, 214, 255)); Near(e.Pos, v, 0.8f); if (e.A == v.Me) { HitMark = 0; kick = 6; } blasts.Add(new Blast { P = On(e.Pos, 0.6f), C = new(1, 0.72f, 0.38f), Max = 0.22f, Power = 4 }); break;
            case Ev.Boom: Boom(On(e.Pos, 0.4f), 3.6f, v); break;
            case Ev.Wreck: Boom(On(e.Pos, 0.6f), 4.6f, v); var col = e.A < 8 ? Colors[e.A] : Color.Gray; Shards(On(e.Pos, 1), 30, 13, 0.42f, () => new Color((byte)(col.R * 0.7f), (byte)(col.G * 0.7f), (byte)(col.B * 0.7f), (byte)255)); { float gy = Track.Height(e.Pos); for (int i = 0; i < 4; i++) { var d = Rnd(); d.Y = MathF.Abs(d.Y) + 0.6f; shards.Add(new Shard { Tyre = true, G = gy + 0.3f, P = On(e.Pos, 0.8f), V = d * 11, R = Rnd() * 6, Life = 2.4f, Max = 2.4f, Size = 1, C = Color.White }); } } break;
            case Ev.Launch: Sparks(On(e.Pos, 1.1f), 14, 5, 0.6f, 0.3f, Hot, 0); rings.Add(new Ring { P = On(e.Pos, 0.2f), Max = 0.25f, Size = 3, C = Hot }); if (e.A == v.Me) { shake = MathF.Max(shake, 0.25f); kick = 5; } break;
            case Ev.Pickup:
                var on = e.A < 8 ? At(v.Cars[e.A].S.Vel * 0.45f) : default; Color Treat() { float q = rng.NextSingle(); return q < 0.55f ? Ui.Accent : q < 0.85f ? new(240, 250, 255, 255) : new(255, 206, 96, 255); }
                Shards(On(e.Pos, 1.3f), 14, 9, 0.34f, Treat, on); for (int i = 0; i < 6; i++) Sparks(On(e.Pos, 1.3f), 7, 9, 0.34f, 0.55f, Treat(), 8, on);
                rings.Add(new Ring { P = On(e.Pos, 0.15f), Max = 0.4f, Size = 5.5f, C = Ui.Accent }); if (e.A == v.Me) kick = 9; break;
        }
    }
    /// <summary>Celebration when the roulette stops.</summary>
    public void Granted(View v, Item it) { if (v.Mine is not { } m) return; kick = 5; if (First) return; // right in front of your eyes the sparks would blind you
        rings.Add(new Ring { P = On(m, m.Pos, 0.15f), Max = 0.45f, Size = 6, C = Ui.Accent }); Sparks(On(m, m.Pos, 1.5f), 22, 6, 0.34f, 0.5f, Ui.Accent, 4, At(m.S.Vel)); }

    /// <summary>Flies the visible bullets; they vanish where the real ones do.</summary>
    void FlyBullets(View v, float dt)
    {
        for (int i = bullets.Count - 1; i >= 0; i--)
        {
            var b = bullets[i]; b.Age += dt; float sp = b.Vel.Length(), len = sp * dt; if (sp < 1) { bullets.RemoveAt(i); continue; } var d = b.Vel / sp; float r = Track.Cur.Reach(b.Pos, d, len); bool hit = r < len; var to = b.Pos + b.Vel * dt; { float turn = Track.Cur.Glide(ref b.Pos, b.Vel, dt); to = b.Pos; b.Pos = bullets[i].Pos; if (turn != 0) b.Vel = Vector2.Transform(b.Vel, Matrix3x2.CreateRotation(turn)); Track.Cur.Around(ref to); } int k = Track.Nearest(to); hit |= MathF.Abs(Vector2.Dot(to - Track.P[k], Track.N[k])) > Track.Edge(k, Vector2.Dot(to - Track.P[k], Track.N[k])) + 0.5f;
            for (int c = 0; c < World.Max; c++) if (c != b.Owner && v.Cars[c] is { On: true } o && o.S.Alive && o.S.Air < 2.2f) { var q = o.Pos - b.Pos; if (Vector2.Distance(q, d * Math.Clamp(Vector2.Dot(q, d), 0, len)) < 1.7f) hit = true; }
            if (v.Domes.Any(q => q.Owner != b.Owner && World.Meets(v.Cars[q.Owner].Pos, b.Pos, d) < len)) { bullets.RemoveAt(i); continue; }
            if (hit) Sparks(On(b.Pos + d * r, 0.9f), 4, 7, 0.2f, 0.22f, new(255, 220, 120, 255)); b.Pos = to; if (hit || b.Age > World.BulletLife) bullets.RemoveAt(i); else bullets[i] = b;
        }
    }
    void Feed(int id, Vector3 p, Color c, float w, float life)
    { if (!trails.TryGetValue(id, out var t)) trails[id] = t = new Trail(); t.C = c; t.W = w; t.Life = life; t.Fed = true; if (t.Pts.Count > 0 && Vector3.Distance(t.Pts[^1].p, p) > 12) t.Pts.Clear(); t.Pts.Add((p, time)); }

    void Rebuild() { parked.Clear(); MakeSigns(); foreach (var p in world) UnloadMesh(p.M); world = BuildWorld(); worldHash = WorldKey; propH.Clear(); Array.Clear(skids); trails.Clear(); }
    /// <summary>Advance all effects once per frame.</summary>
    public void Step(View v, float dt)
    {
        time += dt; var m = v.Mine;
        if (worldHash != WorldKey) Rebuild();
        for (int i = 0; i < Track.Pads.Length; i++) padScale[i] = v.PadOn[i] ? MathF.Min(1, padScale[i] + dt * 3) : 0;
        Hurt = MathF.Max(0, Hurt - dt * 2.2f); HitMark += dt;
        for (int i = 0; i < World.Max; i++)
        {
            flash[i] = MathF.Max(0, flash[i] - dt * 5.5f); var c = v.Cars[i]; float hp = c.On ? c.S.Hp : 0, lost = lastHp[i] - hp; lastHp[i] = hp; if (!c.On || lost < 1.5f) continue;
            flash[i] = 1; if (i == v.Me) { Hurt = MathF.Min(1, Hurt + 0.25f + lost / 60); continue; }
            int k = Numbers.FindIndex(q => q.car == i && q.age < 0.45f); var at = On(c, c.Pos, 2.4f); if (k >= 0) Numbers[k] = (i, at, Numbers[k].dmg + lost, 0); else Numbers.Add((i, at, lost, 0));
        }
        for (int i = Numbers.Count - 1; i >= 0; i--) { var q = Numbers[i]; if ((q.age += dt) > 0.9f) Numbers.RemoveAt(i); else { q.p.Y += dt * 1.6f; Numbers[i] = q; } }
        FuelAge += dt; foreach (var t in trails.Values) t.Fed = false;
        for (int i = 0; i < World.Max; i++)
        {
            var c = v.Cars[i]; if (!c.On || !c.S.Alive) { wasDrift[i] = wasBoost[i] = false; springs[i] = default; if (airShow[i] < 0.01f) wakes[i].Clear(); /* a wrecked car's slipstream fades, it does not vanish */ for (int k = 0; k < 3; k++) mount[i, k] = 0; continue; }
            ref var s = ref c.S; var f = new Vector2(MathF.Cos(c.Yaw), MathF.Sin(c.Yaw)); var r = new Vector2(-f.Y, f.X);
            wheel[i] += Vector2.Dot(s.Vel, f) / 0.42f * dt * v.Speed; mount[i, 0] = s.Ammo > 0 ? mount[i, 0] + dt : 0; mount[i, 1] = s.Mines > 0 ? mount[i, 1] + dt : 0; mount[i, 2] = s.Rockets > 0 ? mount[i, 2] + dt : 0;
            bool slide = s.Air <= 0 && s.Drifting && MathF.Abs(Vector2.Dot(s.Vel, r)) > 2.5f || s.Air <= 0 && s.Spin > 0;
            for (int k = 0; k < 2; k++)
            {
                var w = On(c, c.Pos - f * 1.5f + r * (k * 2 - 1) * (s.Kind == CarKind.Bike ? 0.05f : 0.95f), 0.04f);
                if (slide && wasDrift[i] && Vector3.Distance(w, lastWheel[i, k]) is > 0.05f and < 4) { var q = Way(c.Pos, r) * 0.2f; var l = lastWheel[i, k]; skids[skidAt++ % skids.Length] = (l - q, l + q, w + q, w - q, time); }
                lastWheel[i, k] = w; if (slide && puffs.Count < 400 && rng.NextSingle() < dt * 30) { float l = 0.6f + 0.5f * rng.NextSingle(); puffs.Add(new Puff { P = w + new Vector3(0, 0.25f, 0) + Rnd() * 0.15f, V = Way(c.Pos, s.Vel * 0.30f) + Rnd() * 0.8f, Life = l, Max = l, Size = 1.5f + rng.NextSingle() * 0.7f, Dark = -0.15f, Thin = 0.62f, Sink = 0.7f, Seed = rng.Next(200) }); } // tyre smoke
                if (s.Drifting && slide)
                {
                    var dc = DriftColor(s.Charge); float rate = s.Charge > 0.45f ? 130 : 45; for (float q = rate * dt; rng.NextSingle() < q; q--)
                        Sparks(w + new Vector3(0, 0.15f, 0), 1, 3.5f, s.Charge > 0.45f ? 0.34f : 0.2f, 0.32f, dc, 16, Way(c.Pos, -f * 5 + r * (k * 2 - 1) * 3 + s.Vel * 0.55f) + new Vector3(0, 2.5f, 0), 0.05f);
                }
                if (s.Boosting || s.Vel.Length() > 50 || s.Draft > 0.3f) { var cn = CarModel.Forms[s.Kind].Corner; Feed(i * 2 + k, Spot(c, i, cn.X, cn.Y + s.Lift * Rise, (k * 2 - 1) * cn.Z), Wind, 0.020f, 0.085f); } // fine threads of air that tear off at the rear corners
            }
            boostAge[i] += dt; if (s.Boosting && !wasBoost[i])
            {   // nitro lights: a flash at the pipes, a ring, and a shove for the one who sits in it
                boostAge[i] = 0; var fm = CarModel.Forms[s.Kind]; var hue = Burning(s) ? Hot : Blue; foreach (int k in new[] { -1, 1 }) { var at = Spot(c, i, fm.PipeX - 0.3f, fm.PipeY + 0.1f, k * fm.PipeZ); Sparks(at, 1, 0, 1.5f, 0.12f, hue, 0, Way(c.Pos, s.Vel)); Sparks(at, 12, 4, 0.24f, 0.32f, hue, 3, Way(c.Pos, s.Vel * 0.55f - f * 9), 0.06f); }
                rings.Add(new Ring { P = On(c, c.Pos + f * (fm.PipeX - 0.6f), 0.15f), Max = 0.28f, Size = 4.2f, C = hue }); if (i == v.Me) { kick = 9; shake = MathF.Max(shake, 0.30f); }
            }
            wasBoost[i] = s.Boosting; Ride(ref springs[i], s, v.Speed * dt);
            {   // where it has driven: the slipstream lies there
                var w = wakes[i]; if (w.Count > 0 && Vector2.DistanceSquared(w[^1].at, c.Pos) > 500) w.Clear(); if (w.Count == 0 || Vector2.DistanceSquared(w[^1].at, c.Pos) > 2.2f) { var sf = Track.Fold(c.Pos); w.Add((sf.Pos + sf.Up * 0.07f, sf.Dir(r), c.Pos, w.Count == 0 ? 0 : w[^1].m + Vector2.Distance(w[^1].at, c.Pos))); if (w.Count > World.DraftReachUlt / 1.5f) w.RemoveAt(0); }
            }
            if (s.Heat > 0.55f && rng.NextSingle() < dt * 40) Sparks(On(c, c.Pos + f * (rng.NextSingle() * 2.4f - 1.4f), 0.3f), 1, 1.2f, 0.30f, 0.5f, Ui.Mix(new(255, 130, 50, 255), new(255, 60, 40, 255), (s.Heat - 0.55f) / 0.45f), -2, Way(c.Pos, s.Vel * 0.8f)); // glowing underneath
            if (s.Grind > 0) for (float q = (70 + 130 * s.Heat) * dt; rng.NextSingle() < q; q--) Sparks(On(c, c.Pos + f * (rng.NextSingle() * 2.6f - 1.5f), 0.14f), 1, 3.2f, 0.17f + 0.05f * MathF.Min(1, s.Grind / 3), 0.42f, rng.NextSingle() < 0.3f ? new(255, 244, 220, 255) : new(255, 190, 96, 255), 15, Way(c.Pos, s.Vel * 0.5f) + new Vector3(0, 1.4f, 0), 0.06f);
            if (s.UltT > 0 && s.Kind == 0) for (float q = 36 * dt; rng.NextSingle() < q; q--) Sparks(On(c, c.Pos - f * 2 + r * (rng.NextSingle() * 4 - 2), 0.2f), 1, 2.5f, 0.17f, 0.5f, new(130, 200, 240, 255), 3, At(s.Vel * 0.35f) + new Vector3(0, 2, 0));
            for (int k = 0; k < 4; k++) if ((s.Flat >> k & 1) != 0 && s.Vel.Length() > 8 && rng.NextSingle() < dt * 26) Sparks(On(Car.Wheel(c.Pos, c.Yaw, k, s.Kind), 0.12f), 1, 2.5f, 0.16f, 0.3f, new(255, 200, 110, 255), 12, Way(c.Pos, s.Vel * 0.6f) + new Vector3(0, 1.5f, 0), 0.05f);
            if (s.Slip > 0 && rng.NextSingle() < dt * 40) Sparks(On(c, c.Pos - f * 1.4f, 0.15f), 1, 3, 0.25f, 0.4f, new(200, 240, 255, 255), 6, At(s.Vel * 0.5f));
            wasDrift[i] = slide;
            lean[i] += (Math.Clamp(s.Steer * MathF.Min(1, s.Vel.Length() / 26) * (s.Drifting ? 0.95f : 0.72f) + s.YawRate * 0.06f, -0.95f, 0.95f) * (s.Air > 0 ? 0.3f : 1) - lean[i]) * (1 - MathF.Exp(-9 * dt));
            if (s.Kind == CarKind.Bike) { var it = s; it.Pos = c.Pos; it.Yaw = c.Yaw; foreach (var o in v.Cars) if (o != c && o.On && o.S.Alive) { var ot = o.S; ot.Pos = o.Pos; ot.Yaw = o.Yaw; float near = World.Brush(it, ot); if (near > 0.1f) for (float q = near * 70 * dt; rng.NextSingle() < q; q--) Sparks(On(c, Vector2.Lerp(c.Pos, o.Pos, 0.15f + 0.5f * rng.NextSingle()) + f * (rng.NextSingle() * 3 - 0.5f), 0.3f + rng.NextSingle() * 1.1f), 1, 0.4f, 0.11f, 0.22f, Ui.Mix(Wind, Ui.Accent, near * 0.7f), 0, Way(c.Pos, s.Vel * 0.45f), 0.06f); } } // the air squeezed between the two
            alight[i] = MathF.Max(0, alight[i] - dt); if (s.Safe <= 0 && s.Metal <= 0 && s.Air < 0.5f) foreach (var q in v.Ices) if (q.Fire && q.Owner != i && Vector2.DistanceSquared(q.Pos, c.Pos) < 10) { alight[i] = World.BurnTime; break; }
            if (alight[i] > 0) { for (float q = 60 * dt; rng.NextSingle() < q; q--) Sparks(On(c, c.Pos + f * (rng.NextSingle() * 3.4f - 1.7f) + r * (rng.NextSingle() * 1.6f - 0.8f), 0.3f + rng.NextSingle() * 0.8f), 1, 1.5f, 0.24f, 0.35f, Hot, -4, Way(c.Pos, s.Vel * 0.8f)); if (puffs.Count < 420 && rng.NextSingle() < dt * 26) { float l = 0.4f + 0.3f * rng.NextSingle(); puffs.Add(new Puff { P = On(c, c.Pos + f * (rng.NextSingle() * 3 - 1.5f), 0.8f), V = Way(c.Pos, s.Vel * 0.8f) + new Vector3(0, 2.2f, 0), Life = l, Max = l, Size = 1.1f, Dark = 0.6f, Heat = 0.8f, Seed = rng.Next(200) }); } }
            squat[i] += ((s.Boosting ? 1 : 0) - squat[i]) * (1 - MathF.Exp(-9 * dt));
            if (s.Hp < 40 && puffs.Count < 320 && rng.NextSingle() < dt * (s.Hp < 20 ? 42 : 26))
            {   // a damaged engine smokes out of the gap behind the bonnet
                float l = 0.75f + rng.NextSingle() * 0.5f, x = 1.35f; puffs.Add(new Puff { P = On(c, c.Pos + f * (x * s.Size) + r * (rng.NextSingle() - 0.5f) * 0.9f, CarModel.Forms[s.Kind].Top(x) * s.Size + 0.12f), V = Way(c.Pos, s.Vel * 0.86f) + new Vector3(0, 1.9f, 0) + Rnd() * 0.5f, Life = l, Max = l, Size = 0.9f + rng.NextSingle() * 0.5f, Dark = s.Hp < 20 ? 1 : 0.35f, Seed = rng.Next(200) });
            }
        }
        Draughts(v, dt); foreach (var q in v.Ices) if (q.Fire && rng.NextSingle() < dt * 2.5f && Vector2.Distance(q.Pos, new(Cam.Position.X, Cam.Position.Z)) < 90) Sparks(On(q.Pos + new Vector2(rng.NextSingle() - 0.5f, rng.NextSingle() - 0.5f) * 3, 0.4f), 1, 1.2f, 0.10f, 0.7f, Hot, -3, new Vector3(0, 2, 0), 0.05f); // embers
        foreach (var k in v.Rockets) { var p = On(k.Pos + k.Dir * World.RocketSpeed * v.RocketLead, 1); var kd = Way(k.Pos, k.Dir); Feed(1000 + k.Id, p - kd, Hot, 0.45f, 0.5f); if (rng.NextSingle() < dt * 90) Sparks(p - kd, 1, 2, 0.5f, 0.35f, Hot, 0); for (float q = dt * 75; puffs.Count < 480 && rng.NextSingle() < q; q--) puffs.Add(new Puff { P = p - kd * (1 + rng.NextSingle() * 2), V = Rnd() * 0.5f, Life = 0.95f, Max = 0.95f, Size = 1.1f, Dark = 0.25f, Thin = 0.35f, Heat = 0.3f, Sink = 0.9f, Seed = rng.Next(200) }); }
        foreach (var (id, t) in trails.ToArray()) { t.Pts.RemoveAll(q => time - q.t > t.Life); if (t.Pts.Count == 0 && !t.Fed) trails.Remove(id); }
        for (int i = puffs.Count - 1; i >= 0; i--)
        {
            var b = puffs[i]; if ((b.Life -= dt) <= 0) { puffs[i] = puffs[^1]; puffs.RemoveAt(puffs.Count - 1); continue; } float y = b.V.Y; b.V *= MathF.Exp(-2.4f * dt); b.V.Y = y + (1.5f - b.Sink - y) * MathF.Min(1, dt * 2); b.P += b.V * dt; float rad = PuffSize(b) * 0.62f;
            foreach (var c in v.Cars) if (c.On && c.S.Alive)
            {   // smoke flows over the bodywork instead of through it
                if (Track.Cur.HasWalls && Track.Fold(c.Pos).Up.Y < 0.97f) continue; var d = new Vector2(b.P.X, b.P.Z) - c.Pos; var f = new Vector2(MathF.Cos(c.Yaw), MathF.Sin(c.Yaw)); float x = Vector2.Dot(d, f), z = MathF.Abs(d.X * f.Y - d.Y * f.X); if (MathF.Abs(x) > 2.3f + rad || z > 1.1f + rad) continue;
                float top = 0; for (int k = -1; k <= 1; k++) top = MathF.Max(top, CarModel.Forms[c.S.Kind].Top(Math.Clamp(x + k * rad, -2.05f, 1.95f))); var low = On(new(b.P.X, b.P.Z), top + rad * (1 - 0.6f * Math.Clamp((z - 1.1f) / rad, 0, 1))); if (b.P.Y < low.Y) { b.P.Y = low.Y; b.V.Y = MathF.Max(b.V.Y, 1); }
            }
            puffs[i] = b;
        }
        for (int i = sparks.Count - 1; i >= 0; i--) { var b = sparks[i]; if ((b.Life -= dt) <= 0) { sparks[i] = sparks[^1]; sparks.RemoveAt(sparks.Count - 1); continue; } b.V.Y -= b.Grav * dt; b.P += b.V * dt; if (b.P.Y < b.G + 0.06f) { b.P.Y = b.G + 0.06f; b.V.Y = MathF.Abs(b.V.Y) * 0.5f; } sparks[i] = b; }
        for (int i = shards.Count - 1; i >= 0; i--) { var b = shards[i]; if ((b.Life -= dt) <= 0) { shards.RemoveAt(i); continue; } if (b.Burns && b.Life > b.Max * 0.35f && puffs.Count < 560 && rng.NextSingle() < dt * 55) puffs.Add(new Puff { P = b.P, V = Rnd() * 0.4f, Life = 0.75f, Max = 0.75f, Size = 0.75f, Dark = 0.9f, Heat = 0.75f, Thin = 0.25f, Seed = rng.Next(200) }); b.V.Y -= 22 * dt; b.P += b.V * dt; if (b.P.Y < b.G + 0.1f) { b.P.Y = b.G + 0.1f; b.V *= 0.7f; b.V.Y = MathF.Abs(b.V.Y) * 0.5f; } shards[i] = b; }
        for (int i = rings.Count - 1; i >= 0; i--) { var b = rings[i]; if ((b.Age += dt) > b.Max) rings.RemoveAt(i); else rings[i] = b; }
        for (int i = blasts.Count - 1; i >= 0; i--) { var b = blasts[i]; if ((b.Age += dt) > b.Max) blasts.RemoveAt(i); else blasts[i] = b; }
        if (Theme == 4) foreach (var q in vents) { float far = Vector3.Distance(q, Cam.Position); if (far < 110 && puffs.Count < 380 && rng.NextSingle() < dt * 6) { float l = 2.2f + rng.NextSingle(); puffs.Add(new Puff { P = q + Rnd() * 0.25f, V = new Vector3(0.5f, 2.0f, 0.2f) + Rnd() * 0.3f, Life = l, Max = l, Size = 2.3f + rng.NextSingle(), Dark = -0.35f, Thin = 0.62f, Seed = rng.Next(200) }); } } // steam from below the street
        FlyBullets(v, dt * v.Speed); for (int i = 0; i < 256; i++) domeHit[i] = MathF.Max(0, domeHit[i] - dt * 5);
        float wantBoost = MathF.Max(m?.S.Boosting == true ? 1 : 0, m is { } dm ? dm.S.Draft * (dm.S.Kind is CarKind.Race or CarKind.Ambulance && dm.S.UltT > 0 ? 1 : 0.35f) : 0); boostAmt += (wantBoost - boostAmt) * (1 - MathF.Exp(-(wantBoost > boostAmt ? 7 : 1.6f) * dt)); /* the view opens at once and settles slowly, like the speed */ kick *= MathF.Exp(-6 * dt);
    }

    /// <summary>The body sits on springs: it squats, dives, leans out of bends and dips after a landing, and swings back.</summary>
    /// <summary>Which slipstream is shown on the road. It stays with one car until another is clearly better, and then one fades out while the other fades in.</summary>
    void Draughts(View v, float dt)
    {
        var me = v.Mine is { S.Alive: true } m0 ? m0 : null; float reach = me == null ? 0 : World.Reach(me.S), lead = 1e9f, hold = 1e9f; int pick = -1;
        for (int i = 0; i < World.Max; i++)
        {
            var w = wakes[i]; var o = v.Cars[i]; if (w.Count < 6) { airShow[i] = 0; continue; } if (me == null || o == me || !o.On || !o.S.Alive || o.S.Vel.Length() < 16) continue;
            float best = 144, from = -1; for (int q = 0; q < w.Count - 1; q++) { var a = w[q]; var d = w[q + 1].at - a.at; float l2 = d.LengthSquared(); if (l2 > 60 || Vector2.Dot(d, me.S.Vel) <= 0) continue; float t = Math.Clamp(Vector2.Dot(me.Pos - a.at, d) / l2, 0, 1), d2 = Vector2.DistanceSquared(a.at + d * t, me.Pos); if (d2 < best) { best = d2; from = a.m + t * (w[q + 1].m - a.m); } }
            float off = MathF.Sqrt(best), far = w[^1].m + Vector2.Distance(w[^1].at, o.Pos) - from; if (from < 0 || far > reach || far < 6) continue;
            if (airShow[i] > 0.01f && MathF.Abs(from - airFrom[i]) > 15) continue; // the nearest spot is suddenly somewhere else: let the old one fade first
            airFrom[i] = from; airOff[i] = off; float score = off + far * 0.03f; if (i == airPick) hold = score; if (score < lead) { lead = score; pick = i; }
        }
        if (hold > 1e8f || lead < hold - 2.5f) airPick = pick; for (int i = 0; i < World.Max; i++) airShow[i] = Math.Clamp(airShow[i] + (i == airPick ? dt / 0.25f : -dt / 0.35f), 0, 1);
        airWide += ((me != null && me.S.Kind == CarKind.Race && me.S.UltT > 0 ? 1.9f : 1.15f) - airWide) * (1 - MathF.Exp(-8 * dt));
    }
    static void Ride(ref Spring q, in Car s, float dt)
    {
        if (dt <= 0) return; float sp = s.Vel.Length(), fv = Vector2.Dot(s.Vel, s.Fwd), acc = Math.Clamp((fv - q.Was) / dt, -70, 70); q.Was = fv; q.Acc += (acc - q.Acc) * (1 - MathF.Exp(-10 * dt)); bool air = s.Air > 0; if (q.Air && !air) { q.Vh -= 1.9f; q.Vp += 0.25f; } q.Air = air;
        float roll = Math.Clamp(s.YawRate * sp * 0.0030f, -0.15f, 0.15f), pitch = Math.Clamp(q.Acc * 0.0018f, -0.07f, 0.06f) + (s.Boosting ? 0.018f : 0); if (air) roll = pitch = 0; int n = Math.Max(1, (int)MathF.Ceiling(dt * 120)); float h = dt / n;
        for (int k = 0; k < n; k++) { q.Vr += ((roll - q.R) * 115 - q.Vr * 14) * h; q.R += q.Vr * h; q.Vp += ((pitch - q.P) * 105 - q.Vp * 13) * h; q.P += q.Vp * h; q.Vh += (-q.H * 190 - q.Vh * 15) * h; q.H = Math.Clamp(q.H + q.Vh * h, -0.10f, 0.09f); }
    }

    Camera3D wreckCam; bool wasDown; float glideT = 9, wreckAt;
    public void UpdateCamera(View v, float dt, bool back)
    {   // After a wreck the view stays at the spot for a moment, then glides back to the new car, which is already on its way.
        var old = Cam; Aim(v, dt, back); var step = (Cam.Position - old.Position) / MathF.Max(dt, 0.001f); camVel = step.Length() > 190 ? default : Vector3.Lerp(camVel, step, 1 - MathF.Exp(-14 * dt));
    }
    Vector3 camVel; bool inFine;
    void Aim(View v, float dt, bool back)
    {
        var old = Cam; Follow(v, dt, back); if (v.Mine is not { } m || Edit) return;
        if (!m.S.Alive) { if (!wasDown) { wreckCam = old; wreckAt = Track.Along(m.S.Pos); } wasDown = true; wreckCam.Position.Y += dt * 1.5f; Cam = wreckCam; return; }
        if (wasDown) { wasDown = false; glideT = 0; } if (glideT >= 1) return; glideT += dt / 1.35f; float k = Math.Clamp(glideT, 0, 1), go = k * k * (3 - 2 * k); static float S(float x) { x = Math.Clamp(x, 0, 1); return x * x * (3 - 2 * x); }
        // Back along the road, not straight through the houses.
        float way = Track.Along(m.Pos) - wreckAt; if (way > Track.Length / 2) way -= Track.Length; if (way < -Track.Length / 2) way += Track.Length; float at = ((wreckAt + way * go) / Track.Step % Track.Count + Track.Count) % Track.Count; int i0 = (int)at % Track.Count, i1 = (i0 + 1) % Track.Count; float f = at - MathF.Floor(at); var q = Vector2.Lerp(Track.P[i0], Track.P[i1], f); var t = Vector2.Lerp(Track.T[i0], Track.T[i1], f); float y = Track.Cur.H[i0] + (Track.Cur.H[i1] - Track.Cur.H[i0]) * f;
        Vector3 mid = new(q.X - t.X * 9, y + 6, q.Y - t.Y * 9), see = new(q.X + t.X * 7, y + 1, q.Y + t.Y * 7); float a = S(k / 0.35f), e = S((k - 0.55f) / 0.45f);
        Cam.Position = Vector3.Lerp(Vector3.Lerp(wreckCam.Position, mid, a), Cam.Position, e); Cam.Target = Vector3.Lerp(Vector3.Lerp(wreckCam.Target, see, a), Cam.Target, e); Cam.Up = Vector3.Normalize(Vector3.Lerp(Vector3.Lerp(wreckCam.Up, Vector3.UnitY, a), Cam.Up, e) + Vector3.UnitY * 0.001f); Cam.FovY = wreckCam.FovY + (Cam.FovY - wreckCam.FovY) * go;
    }
    float camGas, camBend, camBend0;
    void Follow(View v, float dt, bool back)
    {
        var m = v.Mine ?? v.Cars.Where(c => c.On).OrderBy(c => c.Place).FirstOrDefault(); if (m == null) return;
        shake = MathF.Max(0, shake - dt * 1.6f); float sp = m.S.Vel.Length(), want = m.Yaw;
        if (sp > 6 && Vector2.Dot(m.S.Vel, m.S.Fwd) > 0) want += Track.Wrap(MathF.Atan2(m.S.Vel.Y, m.S.Vel.X) - m.Yaw) * 0.4f;
        int id = Array.IndexOf(v.Cars, m); if (id != camFor) { camYaw = want; camFor = id; }
        if (m.S.Air > 0 && !camAir) { var was = camSeat.Dir(new(MathF.Cos(camYaw), MathF.Sin(camYaw))); if (was.X * was.X + was.Z * was.Z > 0.01f) camYaw = MathF.Atan2(was.Z, was.X); } camAir = m.S.Air > 0; camSeat = m.Seat(); // directions mean something else in the air than upside down
        camYaw = Track.Wrap(camYaw + Track.Wrap(want - camYaw) * (1 - MathF.Exp(-6.5f * dt)));
        if (!Looking) { float k = MathF.Exp(-9 * dt); LookYaw = Track.Wrap(LookYaw) * k; LookPitch *= k; }
        float y = camYaw + LookYaw + (back ? MathF.PI : 0); var sf = m.Seat(); var d = sf.Dir(new(MathF.Cos(y), MathF.Sin(y))); d = Vector3.Normalize(Vector3.Lerp(d with { Y = 0 }, d, Math.Clamp(1 - sf.Up.Y, 0, 1))); float gh = sf.Pos.Y, flat = Math.Clamp(sf.Up.Y * 4 - 3, 0, 1); if (id != camWas || MathF.Abs(gh - camH) > 12) camH = gh; camWas = id; camH += (gh - camH) * (1 - MathF.Exp(-12 * dt)); var p = sf.Pos with { Y = camH }; float ahead = flat > 0 ? (Track.Height(m.Pos + new Vector2(d.X, d.Z) * 12) - camH) * 0.55f * flat : 0;
        // On a wall the view leans along with the car, but only part of the way, so the horizon still helps.
        camUp = Vector3.Normalize(Vector3.Lerp(camUp, sf.Up with { X = flat > 0.99f ? 0 : sf.Up.X, Z = flat > 0.99f ? 0 : sf.Up.Z }, 1 - MathF.Exp(-7 * dt))); var high = LeanTo(camUp, 0.62f); Cam.Up = LeanTo(camUp, 0.36f);
        Cam.FovY += (60 + sp * 0.24f + boostAmt * 12 + m.S.Draft * 7 - Cam.FovY) * (1 - MathF.Exp(-5 * dt));
        var j = new Vector3(MathF.Sin(time * 71), MathF.Sin(time * 83), MathF.Sin(time * 59)) * shake * 0.45f; float small = m.S.Kind == CarKind.Bike ? 0.72f : 1, dist = 8.6f * small * (1 + 0.55f * m.S.Grown) - kick * 0.12f + padPull * 3.4f; padWant += ((m.S.Boost > 0 ? 1 : m.S.Boosting ? 0.45f : m.S.Hook == 2 ? 0.8f : 0) - padWant) * (1 - MathF.Exp(-6 * dt)); padPull += (padWant - padPull) * (1 - MathF.Exp(-5 * dt));
        // The view has a little weight: it falls back under power, closes up under braking and looks into the bend. All slow and soft, never a jolt.
        float gas1 = Math.Clamp(springs[id].Acc * 0.030f, -1.0f, 0.75f), bend = m.S.Air > 0 || back || m.S.Spin > 0 ? 0 : Math.Clamp(m.S.YawRate * sp / 85, -1, 1); camGas += (gas1 - camGas) * (1 - MathF.Exp(-3.0f * dt)); camBend0 += (bend - camBend0) * (1 - MathF.Exp(-6 * dt)); camBend += (camBend0 - camBend) * (1 - MathF.Exp(-6 * dt)); dist += camGas; // a boost pad lets the view glide back and return just as gently
        if (First && !back)
        {   // From just above the bonnet: the whole world leans with the car.
            float fy = m.Yaw + Track.Wrap(camYaw - m.Yaw) * 0.35f + LookYaw; var ahead3 = sf.Dir(new(MathF.Cos(fy), MathF.Sin(fy))); var nose = sf.Dir(m.S.Fwd); firstUp = Vector3.Normalize(Vector3.Lerp(firstUp, sf.Up, 1 - MathF.Exp(-16 * dt))); float roll = Math.Clamp(m.S.YawRate * sp * 0.0012f, -0.06f, 0.06f); var form = CarModel.Forms[m.S.Kind];
            Cam.FovY += (78 + sp * 0.16f + boostAmt * 8 - Cam.FovY) * (1 - MathF.Exp(-8 * dt)); Cam.Position = sf.Pos + nose * (form.EyeX * m.S.Size) + sf.Up * ((form.EyeY > 0 ? form.EyeY : form.Top(form.EyeX) + 0.20f) * m.S.Size + m.S.Lift * Rise) + j * 0.25f; Cam.Target = Cam.Position + ahead3 * 10 + firstUp * (-0.35f - LookPitch * 8); Cam.Up = Vector3.Normalize(firstUp + Vector3.Cross(firstUp, ahead3) * roll); return;
        }
        Cam.Position = p - d * dist + high * (4.3f * (small < 1 ? 0.80f : 1) * (1 + 0.5f * m.S.Grown) + padPull * 0.9f + LookPitch * 7 + m.S.Lift * 1.1f) + j; camIn += ((m.S.Air <= 0 ? 1 : 0) - camIn) * (1 - MathF.Exp(-7 * dt)); if (flat > 0) Inside(m.Pos, flat * camIn); Cam.Position.Y = MathF.Max(Cam.Position.Y, Track.Height(new(Cam.Position.X, Cam.Position.Z)) + 1.6f); Cam.Target = p + d * 7 + high * (0.9f + ahead - LookPitch * 4) + j * 0.5f; {   // over the gorge the view tips towards the drop, so that one sees what there is to fall into
            var tk = Track.Cur; int z = tk.Nearest(m.Pos); bool over = tk.HasHole && !back && (tk.Broken(z) || tk.Broken((z + 8) % tk.P.Length)); camDrop += ((over ? 1 : 0) - camDrop) * (1 - MathF.Exp(-2.5f * dt)); if (over) camDropN = tk.N[z] * -tk.HoleSg[z];
            if (camDrop > 0.01f) { Cam.Position += new Vector3(camDropN.X * 1.5f, 1.2f, camDropN.Y * 1.5f) * camDrop; Cam.Target += new Vector3(camDropN.X * 2.6f, -2.6f, camDropN.Y * 2.6f) * camDrop; }
        }
        if (!back) { var side = Vector3.Normalize(Vector3.Cross(d, high)); Cam.Target += side * (camBend * 1.5f); Cam.Up = Vector3.Normalize(Cam.Up + side * (camBend * 0.042f)); }
    }
    /// <summary>Keeps the view on the road side of the crash barrier, however far the car swings round.</summary>
    void Inside(Vector2 car, float part)
    {
        int a = Track.Nearest(car); if (MathF.Abs(Vector2.Dot(car - Track.P[a], Track.N[a])) > Track.Half + 0.3f) return; var c = new Vector2(Cam.Position.X, Cam.Position.Z); int i = Track.Nearest(c); float lat = Vector2.Dot(c - Track.P[i], Track.N[i]), lim = Track.Half - 0.7f; if (MathF.Abs(lat) <= lim || Track.Cur.Wide[i, lat > 0 ? 1 : 0] > 0.25f) return;
        c += Track.N[i] * ((Math.Clamp(lat, -lim, lim) - lat) * part); Cam.Position.X = c.X; Cam.Position.Z = c.Y;
    }
    /// <summary>Part of the way from upright to this direction. Upside down it goes all the way, so left stays left.</summary>
    static Vector3 LeanTo(Vector3 up, float part)
    {
        float a = MathF.Acos(Math.Clamp(up.Y, -1, 1)); if (a < 0.01f) return Vector3.UnitY; float x = Math.Clamp((a - 1.4f) / 1.2f, 0, 1); part += (1 - part) * x * x * (3 - 2 * x); var side = new Vector3(up.X, 0, up.Z); if (part > 0.999f || side.Length() < 0.02f) return up; side = Vector3.Normalize(side); return Vector3.UnitY * MathF.Cos(a * part) + side * MathF.Sin(a * part);
    }
    float camDrop; Vector2 camDropN; float camIn = 1, padWant, padPull; bool rearPass, camAir; Surf camSeat; Vector3 camUp = Vector3.UnitY, firstUp = Vector3.UnitY; public bool First;

    // ---- drawing ----
    /// <summary>Draws and blurs the light sources. Call before BeginDrawing.</summary>
    public void Glow(View v)
    {
        int w = GetScreenWidth(), h = GetScreenHeight(); if (w < 16 || h < 16) return;
        if (w != gw || h != gh)
        {
            foreach (var t in glow.Concat(tmp)) UnloadRenderTexture(t); if (mirrorRt.Id != 0) UnloadRenderTexture(mirrorRt); mirrorRt = LoadRenderTexture(w * 3 / 4, h * 3 / 4); GenTextureMipmaps(ref mirrorRt.Texture); SetTextureFilter(mirrorRt.Texture, TextureFilter.Trilinear); SetTextureWrap(mirrorRt.Texture, TextureWrap.Clamp); gw = w; gh = h; glow = new RenderTexture2D[4]; tmp = new RenderTexture2D[4];
            for (int i = 0; i < 4; i++) foreach (var arr in new[] { glow, tmp }) { arr[i] = LoadRenderTexture(Math.Max(2, w >> i + 1), Math.Max(2, h >> i + 1)); SetTextureFilter(arr[i].Texture, TextureFilter.Bilinear); SetTextureWrap(arr[i].Texture, TextureWrap.Clamp); }
        }
        if (!Showroom && worldHash != WorldKey) Rebuild(); BindSigns(); Common(); Lights(v); var mid = Showroom ? default : v.Mine is { } sm ? sm.Seat().Pos : Cam.Target; if (!Skip("shadow")) Shadow(v, mid); if (!Skip("probe")) Probe(mid + new Vector3(0, Edit ? 6 : 1.3f, 0)); Common(); if (!Showroom && !Skip("mirror")) Mirror(v, mid); Common(); if (RearOn && !Skip("rear") && !Showroom && !Edit && v.Mine is { S.Alive: true } rm) Behind(v, rm); glowPass = true; BeginTextureMode(glow[0]); ClearBackground(Color.Black); if (!Skip("glow")) Scene(v); EndTextureMode(); glowPass = false;
        for (int i = 0; i < 4; i++) { Pass(i == 0 ? glow[0] : glow[i - 1], tmp[i], new(1, 0)); Pass(tmp[i], glow[i], new(0, 1)); }
    }
    /// <summary>The rear-view mirror: the same scene, looking back from the tail of your own car.</summary>
    public Texture2D Rear => rearRt.Texture; public bool RearOn; RenderTexture2D rearRt; public const float RearAspect = 4.6f;
    void Behind(View v, CarView me)
    {
        int rw = Math.Max(512, gw * 3 / 5), rh = (int)(rw / RearAspect); if (rearRt.Id == 0 || rearRt.Texture.Width != rw) { if (rearRt.Id != 0) UnloadRenderTexture(rearRt); rearRt = LoadRenderTexture(rw, rh); SetTextureFilter(rearRt.Texture, TextureFilter.Bilinear); SetTextureWrap(rearRt.Texture, TextureWrap.Clamp); }
        var keep = Cam; var sf = me.Seat(); var v2 = new Vector2(MathF.Cos(camYaw), MathF.Sin(camYaw)); var d = sf.Dir(v2); var far = me.Pos - v2 * 24; Cam.Position = sf.Pos - d * 2.5f + sf.Up * 1.75f; Cam.Target = sf.Up.Y < 0.97f || me.S.Air > 0 ? sf.Pos - d * 24 + sf.Up * 1.1f : new(far.X, Track.Height(far) + 1.1f, far.Y); Cam.Up = sf.Up; Cam.FovY = 21;
        Common(); Set(solid, "planar", 0f); BeginTextureMode(rearRt); ClearBackground(Color.Black); rearPass = true; foreach (var s in new[] { solid, car }) Set(s, "coarse", 1f); Scene(v); foreach (var s in new[] { solid, car }) Set(s, "coarse", 0f); rearPass = false; EndTextureMode(); Set(solid, "planar", 1f); Cam = keep; Common();
    }
    void Pass(RenderTexture2D from, RenderTexture2D to, Vector2 dir)
    {
        int w = to.Texture.Width, h = to.Texture.Height; BeginTextureMode(to); BeginShaderMode(blur); Set(blur, "dir", dir * 1.35f / new Vector2(w, h));
        DrawTexturePro(from.Texture, new(0, 0, from.Texture.Width, -from.Texture.Height), new(0, 0, w, h), default, 0, Color.White); EndShaderMode(); EndTextureMode();
    }
    static readonly string Off = Environment.GetEnvironmentVariable("CR_SKIP") ?? ""; static bool Skip(string s) => Off.Contains(s); // for measuring what each part costs
    public void Draw(View v)
    {
        PlateNames(v); int w = GetScreenWidth(), h = GetScreenHeight(); if (!Showroom) ClearBackground(Color.Black);
        if (!Showroom && !Skip("fine") && w > 15 && h > 15 && Canvas(w, h)) Fine(v, w, h); else Scene(v); if (gw != w || gh != h) return;
        BeginBlendMode(BlendMode.Additive);
        for (int i = 0; i < 4; i++) { var t = glow[i].Texture; byte k = (byte)78; DrawTexturePro(t, new(0, 0, t.Width, -t.Height), new(0, 0, w, h), default, 0, new Color(k, k, k, (byte)255)); }
        EndBlendMode();
        if (boostAmt > 0.02f && !Showroom) { BeginShaderMode(speed); Set(speed, "time", time); Set(speed, "amount", boostAmt * (FineOk ? 0.35f : 1)); /* the blur does most of it now */ DrawTexturePro(tmp[3].Texture, new(0, 0, tmp[3].Texture.Width, tmp[3].Texture.Height), new(0, 0, w, h), default, 0, Color.White); EndShaderMode(); }
    }

    /// <summary>The menu: one fully armed car on a glossy floor.</summary>
    public byte ShowKind;
    /// <summary>The glossy studio floor. It fades out at the back, so there is no edge to the wall.</summary>
    static void Floor()
    {
        (float z, int a)[] s = [(14, 212), (1, 212), (-3, 200), (-9, 110), (-20, 0)]; Rlgl.Begin(DrawMode.Quads);
        for (int i = 0; i + 1 < s.Length; i++) { void P(float x, int k) { Rlgl.Color4ub(9, 10, 17, (byte)s[k].a); Rlgl.Vertex3f(x, 0, s[k].z); } P(-45, i); P(45, i); P(45, i + 1); P(-45, i + 1); } Rlgl.End();
    }
    float near1 = 1, side; // where the camera looks: straight at the car, or past it where there is text on the left
    void ShowScene()
    {
        show.S = new Car { Alive = true, Hp = 100, Ammo = 45, Mines = 2, Rockets = 2, Kind = ShowKind, Steer = -0.7f }; show.Yaw = time * 0.22f + 0.6f + Turned; show.S.Yaw = show.Yaw; show.S.Aim = Drive.Aim(show.Yaw + MathF.Sin(time * 0.9f) * 0.8f); show.Pos = default;
        for (int k = 0; k < 3; k++) mount[0, k] = 0; /* just the bare car */ flash[0] = 0; wheel[0] = time; near1 += ((ShowKind == CarKind.Bike ? 0.80f : 1) - near1) * (glowPass ? 1 - MathF.Exp(-6 * GetFrameTime()) : 0); Cam.Position = new Vector3(0, 1.9f, 10.2f) * near1; /* the motorcycle is smaller, so a step closer */ side += ((Middle ? 0 : -0.95f) - side) * (glowPass ? 1 - MathF.Exp(-8 * GetFrameTime()) : 0); Cam.Target = new(side, 0.02f, 0); Cam.FovY = 31; Cam.Up = Vector3.UnitY; // the race behind the menu leans the camera
        Common(); Set(fxBatch, "time", time); BeginMode3D(Cam);
        if (!glowPass) { mirror = Matrix4x4.CreateScale(1, -1, 1); Rlgl.DisableBackfaceCulling(); DrawCar(show, 0); mirror = Matrix4x4.Identity; Rlgl.EnableBackfaceCulling(); Rlgl.DisableDepthTest(); Floor(); Rlgl.DrawRenderBatchActive(); Rlgl.EnableDepthTest(); }
        Rlgl.DisableBackfaceCulling(); DrawCar(show, 0); Rlgl.DrawRenderBatchActive(); Rlgl.DisableDepthMask(); BeginBlendMode(BlendMode.Additive);
        if (show.S.Boosting) Batch(1, () => { var f = show.S.Fwd; var sp = CarModel.Forms[ShowKind]; foreach (int k in new[] { -1, 1 }) Flame(At(f * sp.PipeX + new Vector2(-f.Y, f.X) * k * sp.PipeZ, sp.PipeY), At(f), 3.2f, 0.42f, Blue); });
        EndBlendMode(); Rlgl.EnableDepthMask(); Rlgl.EnableBackfaceCulling(); EndMode3D();
    }
    void Scene(View v)
    {
        if (Showroom) { ShowScene(); return; }
        float gp = glowPass ? 1 : 0; Common(); Set(fxMesh, "eye", Cam.Position); Set(fxMesh, "glowPass", gp); Set(fxMesh, "time", time); Set(fxBatch, "time", time);
        BeginMode3D(Cam); DrawSky(Cam.Position); Set(solid, "emit", emitNow = 0); if (inFine) { Rlgl.DisableColorBlend(); glEnable(0x809E); Set(solid, "cover", 1f); } DrawWorld(Cam.Position, 1500, glowPass ? 0 : rearPass ? 70 : Edit ? 120 : 240, 1e9f, inFine ? 0 : 2); if (inFine) { glDisable(0x809E); Set(solid, "cover", 0f); Rlgl.EnableColorBlend(); } // leaves get smooth edges
        if (Ghost is { } gh0 && Edit) { Set(solid, "emit", emitNow = 0.6f); DrawMesh(props[(int)gh0.Kind], mat, Place(gh0, Track.Height(gh0.Pos))); Set(solid, "emit", emitNow = 0); }
        foreach (var m in v.Mines)
        {
            float b = 0.5f + 0.5f * MathF.Sin(time * 9 + m.Id); MineBody(Track.Fold(m.Pos).Stand(m.Id * 1.7f), b);
        }
        if (v.Ices.Count > 0)
        {
            mat.Maps[(int)MaterialMapIndex.Albedo].Color = Color.White; if (emitNow != 0) Set(solid, "emit", emitNow = 0);
            foreach (var q in v.Ices) { float a = MathF.Min(1, q.Age * 7) * MathF.Min(1, (q.Lasts - q.Age) / 1.2f); if (a <= 0 || Vector2.Distance(q.Pos, new(Cam.Position.X, Cam.Position.Z)) > 190) continue; if (!q.Fire) DrawMesh(q.Oil ? oil : frost, mat, Matrix4x4.Transpose(Matrix4x4.CreateScale(a, 1, a) * Track.Fold(q.Pos).Stand(q.Id * 2.4f, 0.035f + q.Id % 8 * 0.002f))); }
        }
        foreach (var q in v.Strips) StripBody(q);
        foreach (var q in v.Kits) { float s = MathF.Min(1, q.Age * 3) * (q.Age > Kit.Life - 3 ? 0.75f + 0.25f * MathF.Sin(time * 20) : 1); Piece(kitCase, Matrix4x4.CreateScale(1.4f * s) * Matrix4x4.CreateRotationY(time * 1.6f + q.Id) * Matrix4x4.CreateTranslation(On(q.Pos, 1.25f + 0.14f * MathF.Sin(time * 2.6f + q.Id))), 0.16f); }
        for (int i = 0; i < World.Max; i++)
        {
            bool on = v.Cars[i] is { On: true } tc && tc.S is { Alive: true, Kind: CarKind.Taxi, UltT: > 0 }; if (!glowPass) sign[i] += ((on ? 1 : 0) - sign[i]) * (1 - MathF.Exp(-10 * GetFrameTime())); if (sign[i] < 0.03f || !v.Cars[i].On || !v.Cars[i].S.Alive) continue;
            var c2 = v.Cars[i]; Set(car, "ride", 0f); Sign(Matrix4x4.CreateScale(3.1f * sign[i]) * Matrix4x4.CreateRotationY(-c2.Yaw + 0.5f * MathF.Sin(time * 2.2f)) * Matrix4x4.CreateTranslation(On(c2, c2.Pos, 1.9f + 1.55f * sign[i] + 0.10f * MathF.Sin(time * 3.1f))), 1);
        }
        foreach (var k in v.Rockets) RocketBody(Track.Fold(k.Pos + k.Dir * World.RocketSpeed * v.RocketLead).Stand(k.Ang, 1), 1.15f);
        Rlgl.DisableBackfaceCulling(); for (int i = 0; i < World.Max; i++) if (v.Cars[i] is { On: true } c && c.S.Alive) DrawCar(c, i); Rlgl.EnableBackfaceCulling(); if (inFine) Glass();
        foreach (var b in shards) if (b.Tyre) Piece(looseTyre, Matrix4x4.CreateScale(MathF.Min(1, b.Life * 3)) * Matrix4x4.CreateFromYawPitchRoll(b.R.X * b.Life, b.R.Y * b.Life, b.R.Z * b.Life) * Matrix4x4.CreateTranslation(b.P)); else Box(new Vector3(1, 0.16f, 0.62f) * (b.Size * 0.85f * MathF.Min(1, b.Life / b.Max * 2.5f) * Math.Clamp((Vector3.Distance(b.P, Cam.Position) - 5) / 6, 0, 1)), default, b.C, Matrix4x4.CreateFromYawPitchRoll(b.R.X * b.Life, b.R.Y * b.Life, b.R.Z * b.Life) * Matrix4x4.CreateTranslation(b.P), b.Burns ? 0 : b.C.R + b.C.G + b.C.B > 250 ? 0.08f : 0);

        for (int i = 0; i < World.Max; i++) if (v.Cars[i] is { On: true } hc && hc.S is { Alive: true, Hook: > 0 })
        {   // the rope
            var a = On(hc, hc.Pos + hc.S.Fwd * 2.2f, 0.62f); var e = On(hc.S.HookAt, 0.75f); var d = e - a; float l = d.Length(); if (l < 0.3f) continue; d /= l; var y = Vector3.Normalize(Vector3.Cross(Vector3.Cross(d, Vector3.UnitY), d)); var z = Vector3.Cross(d, y); Box(Vector3.One, default, new(58, 62, 72, 255), new Matrix4x4(d.X * l, d.Y * l, d.Z * l, 0, y.X * 0.05f, y.Y * 0.05f, y.Z * 0.05f, 0, z.X * 0.05f, z.Y * 0.05f, z.Z * 0.05f, 0, (a.X + e.X) / 2, (a.Y + e.Y) / 2, (a.Z + e.Z) / 2, 1));
        }
        Rlgl.DisableBackfaceCulling(); Rlgl.DrawRenderBatchActive(); Rlgl.DisableDepthMask(); Carried(v);
        if (!glowPass)
        {
            BeginBlendMode(BlendMode.Alpha); Batch(9, () => Ground(v)); EndBlendMode(); BeginBlendMode(BlendMode.Additive);
            Batch(10, () => { for (int i = 0; i < World.Max; i++) if (Theme == 4 && v.Cars[i] is { On: true } c && c.S.Alive && c.S.Air <= 0) { var sf = c.Seat(); if (Vector3.Distance(sf.Pos, Cam.Position) > 120 || sf.Up.Y < 0.985f) continue; var f = c.S.Fwd; bool moto = c.S.Kind == CarKind.Bike; var at = On(c.Pos - f * (moto ? 1.9f : 2.9f), 0.05f); Quad(at, sf.Dir(f) * (moto ? 1.4f : 2.3f), sf.Dir(new Vector2(-f.Y, f.X)) * (moto ? 0.8f : 1.8f), new Color(255, 26, 20, (int)(58 + 120 * MathF.Max(c.S.Drifting ? 0.7f : 0, Braking(i, c.S))))); } }); EndBlendMode(); // tail lamps on the road
        }
        if (!glowPass && soot.Count > 0) { BeginBlendMode(BlendMode.Alpha); Batch(8, () => { foreach (var q in soot) { float a = 1 - (time - q.born) / 16; if (a > 0) Quad(q.p, q.x * q.size, q.z * q.size, new Color((byte)(q.born * 37 % 255), (byte)0, (byte)0, (byte)(200 * MathF.Min(1, a * 2)))); } }); EndBlendMode(); }
        if (!glowPass)
        {   // tyre marks
            Rlgl.Begin(DrawMode.Quads);
            foreach (var s in skids) { float a = s.born > 0 ? 1 - (time - s.born) / 7 : 0; if (a <= 0) continue; Rlgl.Color4ub(14, 14, 22, (byte)(a * 150)); Rlgl.Vertex3f(s.a.X, s.a.Y, s.a.Z); Rlgl.Vertex3f(s.b.X, s.b.Y, s.b.Z); Rlgl.Vertex3f(s.c.X, s.c.Y, s.c.Z); Rlgl.Vertex3f(s.d.X, s.d.Y, s.d.Z); }
            Rlgl.End(); Rlgl.DrawRenderBatchActive();
        }
        var fwd = Vector3.Normalize(Cam.Target - Cam.Position); var right = Vector3.Normalize(Vector3.Cross(fwd, Cam.Up)); var up = Vector3.Cross(right, fwd);
        BeginBlendMode(BlendMode.Alpha);
        for (int i = 0; i < Track.Pads.Length; i++)
        {
            if (padScale[i] <= 0) continue; float x = padScale[i], s = (x < 1 ? 1 + 2.7f * MathF.Pow(x - 1, 3) + 1.7f * MathF.Pow(x - 1, 2) : 1) * 1.9f; var p = On(Track.Pads[i], 1.45f + MathF.Sin(time * 2.4f + i) * 0.15f);
            Set(fxMesh, "kind", 2); fxMat.Maps[(int)MaterialMapIndex.Albedo].Color = Glass(BoxLook[i % BoxLook.Length]); DrawMesh(Model.Soft, fxMat, Matrix4x4.Transpose(Matrix4x4.CreateScale(s) * Matrix4x4.CreateFromYawPitchRoll(time * 0.8f + i * 0.7f, MathF.Sin(time * 1.3f + i) * 0.10f, 0.10f) * Matrix4x4.CreateTranslation(p)));
            if (!glowPass && quest.Id != 0) { DrawBillboardRec(Cam, quest.Texture, new(0, 0, 128, -128), p, new(s * 0.78f), Color.White); Rlgl.DrawRenderBatchActive(); }
        }
        EndBlendMode();

        if (!glowPass) { BeginBlendMode(BlendMode.Alpha); Smoke(); EndBlendMode(); }
        BeginBlendMode(BlendMode.Additive); Set(fxMesh, "kind", 4);
        foreach (var d in v.Domes)
        {
            if (!v.Cars[d.Owner].On || !v.Cars[d.Owner].S.Alive) continue;
            float pop = d.Age < 0.35f ? 1 - MathF.Pow(1 - d.Age / 0.35f, 3) : 1, left = MathF.Min((Dome.Life - d.Age) / 2.5f, d.Hp / 45), a = left < 1 ? 0.55f + 0.45f * MathF.Sin(time * 22) : 1; Set(fxMesh, "age", domeHit[d.Id & 255]); fxMat.Maps[(int)MaterialMapIndex.Albedo].Color = A(Color.White, a);
            DrawMesh(ball, fxMat, Matrix4x4.Transpose(Matrix4x4.CreateScale(Dome.Radius * pop * (1 + 0.5f * v.Cars[d.Owner].S.Grown), Dome.Radius * 0.8f * pop * (1 + 0.5f * v.Cars[d.Owner].S.Grown), Dome.Radius * pop * (1 + 0.5f * v.Cars[d.Owner].S.Grown)) * Matrix4x4.CreateTranslation(On(v.Cars[d.Owner], v.Cars[d.Owner].Pos, 0.02f))));
        }
        fxMat.Maps[(int)MaterialMapIndex.Albedo].Color = Color.White;
        Batch(0, () =>
        {
            foreach (var b in sparks)
            {
                if (b.Size < 1.2f) continue;
                float k = b.Life / b.Max, s = b.Size * (0.4f + 0.6f * k); var v2 = b.V * b.Stretch; var dir = v2 - fwd * Vector3.Dot(v2, fwd); float l = dir.Length();
                var u = l > 0.01f ? dir / l : right; var w = Vector3.Cross(u, fwd); Quad(b.P, u * (s + l), w * s, A(b.C, k * 1.6f));
            }
            if (glowPass) foreach (var b in puffs) if (b.Heat > 0.8f) { float a = 1 - b.Life / b.Max, q = b.Heat * (1 - a * 1.7f); if (q > 0.05f) Quad(b.P, right * PuffSize(b), up * PuffSize(b), A(new(255, 110, 30, 255), 0.24f * q)); }
            for (int i = 0; i < World.Max; i++) if (v.Cars[i] is { On: true } pc && pc.S is { Alive: true, Kind: 1 or CarKind.Ambulance, UltT: > 0 }) { bool red = (int)(time * 7) % 2 == 0; var c0 = A(red ? new Color(255, 30, 45, 255) : new Color(40, 100, 255, 255), glowPass ? 0.25f : 0.55f); Quad(On(pc, pc.Pos, 0.12f), Vector3.UnitX * 8, Vector3.UnitZ * 8, c0); Quad(On(pc, pc.Pos, pc.S.Kind == 1 ? 1.8f : 2.35f), right * 1.8f, up * 1.1f, c0); }
            foreach (var m in v.Mines) { float b = 0.5f + 0.5f * MathF.Sin(time * 9 + m.Id); Quad(On(m.Pos, 0.6f), right * (0.9f + b * 0.5f), up * (0.9f + b * 0.5f), A(new(255, 50, 40, 255), 0.35f + b * 0.4f)); }
            foreach (var k in v.Rockets) { var p = On(k.Pos + k.Dir * (World.RocketSpeed * v.RocketLead - 1.1f), 1); Quad(p, right * 1.5f, up * 1.5f, A(Hot, 0.8f)); }
            foreach (var c in v.Cars) if (c.On && c.S.Alive && c.S.Drifting && c.S.Charge > 0.45f)
                { var f = new Vector2(MathF.Cos(c.Yaw), MathF.Sin(c.Yaw)); for (int k = -1; k <= 1; k += 2) { float s = 1.0f + 0.25f * MathF.Sin(time * 40 + k); Quad(On(c, c.Pos - f * 1.6f + new Vector2(-f.Y, f.X) * k, 0.3f), right * s, up * s, A(DriftColor(c.S.Charge), 0.75f)); } }
        });
        Batch(11, () =>
        {
            foreach (var b in sparks)
            {
                if (b.Size >= 1.2f) continue; float k = b.Life / b.Max, far = Vector3.Distance(b.P, Cam.Position), s = MathF.Max(MathF.Min(b.Size * 0.45f, far * 0.012f), far * 0.0016f); var v2 = b.V * b.Stretch * 0.9f; var dir = v2 - fwd * Vector3.Dot(v2, fwd); float l = dir.Length(); var u = l > 0.01f ? dir / l : right; Quad(b.P, u * (s * 1.1f + l), Vector3.Cross(u, fwd) * s, A(b.C, MathF.Min(1, k * 1.7f) * (glowPass ? 0.45f : 1)));
            }
            foreach (var b in bullets) { var bf = Track.Fold(b.Pos); var d = bf.Dir(Vector2.Normalize(b.Vel)); var p = bf.Pos + bf.Up * ((b.Small ? 0.75f : 1.15f) + v.Cars[b.Owner].S.Air * MathF.Max(0, 1 - b.Age * 4)); var w = Vector3.Normalize(Vector3.Cross(d, p - Cam.Position)); float bz = b.Small ? 0.6f : 1, wide = MathF.Max(0.20f * bz, Vector3.Distance(p, Cam.Position) * 0.0034f); Quad(p - d * 0.8f * bz, d * 2.7f * bz, w * wide, A(new(255, 158, 58, 255), glowPass ? 0.7f : 1)); }
        });
        Batch(1, () =>
        {
            foreach (var c in v.Cars) if (c.On && c.S.Alive && c.S.Boosting)
                { var f = new Vector2(MathF.Cos(c.Yaw), MathF.Sin(c.Yaw)); var pf = CarModel.Forms[c.S.Kind]; var cf = c.Seat(); var r = cf.Dir(new(-f.Y, f.X)); var f3 = cf.Dir(f); for (int k = -1; k <= 1; k += 2) Flame(Spot(c, Array.IndexOf(v.Cars, c), pf.PipeX, pf.PipeY + c.S.Lift * Rise, k * pf.PipeZ), f3, (3.5f + 3.2f * MathF.Exp(-5 * boostAge[Array.IndexOf(v.Cars, c)])) * (0.92f + 0.08f * MathF.Sin(time * 61 + k)), (c.S.Kind == CarKind.Bike ? 0.30f : 0.46f) + 0.35f * MathF.Exp(-7 * boostAge[Array.IndexOf(v.Cars, c)]), Burning(c.S) ? Hot : Blue); for (int k = -1; k <= 1; k += 2) Flame(Spot(c, Array.IndexOf(v.Cars, c), pf.PipeX, pf.PipeY + c.S.Lift * Rise, k * pf.PipeZ), f3, 1.5f, 0.24f, new(226, 242, 255, 255)); }
            for (int i = 0; i < World.Max; i++) if (v.Cars[i] is { On: true } pc && pc.S is { Alive: true, Kind: 1 or CarKind.Ambulance, UltT: > 0 }) { var o = On(pc, pc.Pos, pc.S.Kind == 1 ? 1.75f : 2.3f); float fade = MathF.Min(1, pc.S.UltT) * (glowPass ? 0.35f : 0.8f); for (int k = 0; k < 2; k++) { float a = time * 8 + k * MathF.PI; Flame(o, -new Vector3(MathF.Cos(a), 0, MathF.Sin(a)), 9, 1.3f, A(k == 0 ? new Color(255, 40, 50, 255) : new Color(50, 110, 255, 255), fade)); } } // siren: two turning beams
            foreach (var k in v.Rockets) Flame(On(k.Pos + k.Dir * (World.RocketSpeed * v.RocketLead - 0.7f), 1), Way(k.Pos, k.Dir), 3.2f, 0.5f, Hot);
        });
        if (v.Mine is { S.Alive: true } wm) Batch(5, () =>
        {   // slipstreams of the cars ahead: faint when you are near one, clear when you are in it
            bool big = wm.S.Kind == CarKind.Race && wm.S.UltT > 0; float draft = wm.S.Draft; for (int i = 0; i < World.Max; i++)
            {
                var w = wakes[i]; if (airShow[i] < 0.01f || w.Count < 6) continue; float from = airFrom[i], off = airOff[i], end = w[^1].m + Vector2.Distance(w[^1].at, v.Cars[i].Pos) - 2.5f, wd = airWide;
                float show = airShow[i] * ((big ? 0.5f : 0.22f) * Math.Clamp((12 - off) / 4, 0, 1) + 0.75f * draft * Math.Clamp(((big ? 7 : 4) - off) / 1.5f, 0, 1)); var col = Ui.Mix(Wind, Ui.Accent, MathF.Min(1, draft * 1.6f) * Math.Clamp((draft - 0.08f) / 0.12f, 0, 1) * Math.Clamp((4.5f - off) / 2, 0, 1)); float Fade(float m) => MathF.Exp(-MathF.Max(0, m - from) / 45) * Math.Clamp((m - from) / 7.5f, 0, 1) * Math.Clamp((end - m) / 4, 0, 1);
                for (int q = 0; q < w.Count - 1; q++) { var a = w[q]; var b = w[q + 1]; if (b.m < from || Vector2.DistanceSquared(a.at, b.at) > 60) continue; Color c0 = A(col, show * Fade(a.m)), c1 = A(col, show * Fade(b.m)); Rlgl.CheckRenderBatchLimit(4); Vtx(a.p - a.side * wd, a.m, 0, c0); Vtx(a.p + a.side * wd, a.m, 1, c0); Vtx(b.p + b.side * wd, b.m, 1, c1); Vtx(b.p - b.side * wd, b.m, 0, c1); }
            }
        });
        if (v.Ices.Any(q => q.Fire))
        {   // the burning road behind the motorcycle
            float Hold(Ice q) => MathF.Min(1, q.Age * 6) * MathF.Min(1, (q.Lasts - q.Age) / 1.2f); var look = Vector3.Normalize(Cam.Target - Cam.Position); var burning = new List<(Ice q, Surf sf, float far)>(); foreach (var q in v.Ices) if (q.Fire && Hold(q) > 0 && Vector2.Distance(q.Pos, new(Cam.Position.X, Cam.Position.Z)) is var far and < 190) { var sf = Track.Fold(q.Pos); if (Vector3.Dot(sf.Pos - Cam.Position, look) > -4) burning.Add((q, sf, far)); } // only what is in the picture
            Batch(10, () => { foreach (var (q, sf, _) in burning) { float g = 3.6f; Quad(sf.Pos + sf.Up * 0.06f, sf.Dir(Vector2.UnitX) * g, sf.Dir(Vector2.UnitY) * g, A(new(255, 96, 24, 255), Hold(q) * (glowPass ? 0.10f : 0.34f))); } });
            Batch(12, () =>
            {
                foreach (var (q, sf, far) in burning) { float h = Hold(q); for (int k = 0; k < (glowPass || far > 70 ? 2 : 4); k++) { float z = q.Id * 2.4f + k * 1.9f; var p = sf.Pos + sf.Dir(new(MathF.Cos(z), MathF.Sin(z))) * (0.25f + 0.42f * k); var side = Vector3.Normalize(Vector3.Cross(p - Cam.Position, sf.Up)); float hi = (1.15f + 0.55f * MathF.Abs(MathF.Sin(z * 3.7f))) * (0.35f + 0.65f * h), wi = 0.95f; var c = new Color((byte)((q.Id * 37 + k * 91) % 256), (byte)255, (byte)255, (byte)(255 * h * (glowPass ? 0.30f : 0.85f))); Rlgl.CheckRenderBatchLimit(4); Vtx(p - side * wi, 0, 0, c); Vtx(p + side * wi, 1, 0, c); Vtx(p + side * wi + sf.Up * hi * 1.5f, 1, 1, c); Vtx(p - side * wi + sf.Up * hi * 1.5f, 0, 1, c); } }
            });
        }
        LampGlow(right, up); Hail(v); Way(v);
        Batch(10, () => { foreach (var q in v.Kits) { var sf = Track.Fold(q.Pos); Quad(sf.Pos + sf.Up * 0.08f, sf.Dir(Vector2.UnitX) * 2.6f, sf.Dir(Vector2.UnitY) * 2.6f, A(new(255, 70, 70, 255), (glowPass ? 0.12f : 0.45f) * (0.8f + 0.2f * MathF.Sin(time * 4)))); } });
        Batch(2, () => { foreach (var b in rings) { float a = b.Age / b.Max, s = b.Size * (1 - MathF.Pow(1 - a, 3)) * 1.25f; Quad(b.P, (b.X == default ? Vector3.UnitX : b.X) * s, (b.Z == default ? Vector3.UnitZ : b.Z) * s, A(b.C, (1 - a) * (glowPass ? 0.25f : 0.75f))); } });
        foreach (bool air in new[] { true, false }) Batch(air ? 6 : 3, () =>
        {
            foreach (var t in trails.Values) if (t.C.Equals(Wind) == air) for (int i = 1; i < t.Pts.Count; i++)
            {
                var (p, tp) = t.Pts[i - 1]; var (q, tq) = t.Pts[i]; var d = q - p; if (d.LengthSquared() < 1e-5f) continue; var n = Vector3.Normalize(Vector3.Cross(d, p - Cam.Position)); float a = 1 - (time - tp) / t.Life, b = 1 - (time - tq) / t.Life; if (air) { p += n * ((1 - a) * 0.05f * MathF.Sin(tp * 47)); q += n * ((1 - b) * 0.05f * MathF.Sin(tq * 47)); } float thick = air ? 0.34f : 0.8f;
                Vtx(p - n * t.W * a, 0, 0, A(t.C, a * thick)); Vtx(p + n * t.W * a, 0, 1, A(t.C, a * thick)); Vtx(q + n * t.W * b, 1, 1, A(t.C, b * thick)); Vtx(q - n * t.W * b, 1, 0, A(t.C, b * thick));
            }
        });
        EndBlendMode(); Rlgl.EnableDepthMask(); Rlgl.EnableBackfaceCulling(); EndMode3D();
    }
    readonly float[] clang = Enumerable.Repeat(-9f, World.Max).ToArray(); // when a bullet last bounced off each car
    readonly float[] squat = new float[World.Max]; // how far each car leans back under boost, eased
    static float PuffSize(in Puff b) { float a = 1 - b.Life / b.Max; return b.Size * (0.22f + 0.78f * MathF.Sqrt(a)); }
    void Smoke()
    {
        if (puffs.Count == 0) return; var eye = Cam.Position; puffs.Sort((a, b) => Vector3.DistanceSquared(b.P, eye).CompareTo(Vector3.DistanceSquared(a.P, eye))); var fwd = Vector3.Normalize(Cam.Target - eye); var right = Vector3.Normalize(Vector3.Cross(fwd, Vector3.UnitY)); var up = Vector3.Cross(right, fwd);
        Batch(4, () =>
        {
            foreach (var b in puffs)
            {
                float a = 1 - b.Life / b.Max, near = Math.Clamp((Vector3.Distance(b.P, eye) - 2.5f) / 4, 0, 1), k = MathF.Min(1, a * 9) * (1 - a) * near * (0.55f + 0.3f * b.Dark), s = PuffSize(b); if (k < 0.01f) continue; float dusk = Theme == 4 ? 0.62f : 1; byte g = (byte)Math.Clamp((150 - 105 * b.Dark + 40 * a) * dusk, 8, 250); var c = A(new Color(g, g, (byte)(g + 5), (byte)255), MathF.Min(1, k * (b.Heat > 0 ? 1.9f : 1)) * (1 - b.Thin)); float u = b.Seed, w = (int)(a * 15) + 16 * (int)(15 * MathF.Max(0, b.Heat * (1 - a * (b.Heat > 0.8f ? 1.05f : 2.0f))));
                Rlgl.CheckRenderBatchLimit(4); var x = right * s; var y = up * s; Vtx(b.P - x - y, u + 0.05f, w + 0.05f, c); Vtx(b.P - x + y, u + 0.05f, w + 0.95f, c); Vtx(b.P + x + y, u + 0.95f, w + 0.95f, c); Vtx(b.P + x - y, u + 0.95f, w + 0.05f, c);
            }
        });
    }
    /// <summary>What a car still has in stock, as small see-through signs behind its rear bumper.</summary>
    void Carried(View v)
    {
        var tile = Tile;
        Span<(Item what, Color glass)> has = stackalloc (Item, Color)[4]; for (int i = 0; i < World.Max; i++)
        {
            if (v.Cars[i] is not { On: true } c || !c.S.Alive || First && !rearPass && i == camFor) continue; int n = 0; if (c.S.Mines > 0) has[n++] = (Item.Mines, Glass(Item.Mines)); if (c.S.Strips > 0) has[n++] = (Item.Spikes, Glass(Item.Spikes)); if (c.S.Oils > 0) has[n++] = (Item.Oil, Glass(Item.Oil)); if (c.S.Shields > 0) has[n++] = (Item.Shield, Glass(Item.Shield)); if (n == 0) continue;
            var sf = c.Seat(); float far = Vector3.Distance(sf.Pos, Cam.Position), a = Math.Clamp((95 - far) / 25, 0, 1) * Math.Clamp((far - 3) / 2, 0, 1); if (a <= 0) continue; float yaw = c.Yaw + c.S.Spin / 0.85f * MathF.Tau; var f = sf.Dir(new(MathF.Cos(yaw), MathF.Sin(yaw))); var r = sf.Dir(new(-MathF.Sin(yaw), MathF.Cos(yaw)));
            bool moto = c.S.Kind == CarKind.Bike; float big = i == camFor ? moto ? 0.62f : 1 : Math.Clamp(far / 15, 1, 2); float Half(int q) => (q == 0 ? 0.37f : 0.265f) * big; /* other cars' signs shrink less with distance, so you can read what they carry */ float wide = -0.07f; for (int q = 0; q < n; q++) wide += Half(q) * 2 + 0.07f; float at = -wide / 2; // the first one is larger, the others follow beside it
            for (int q = 0; q < n; q++)
            {
                float h = Half(q); var p = sf.Pos - f * ((moto ? 1.75f : 2.72f) * c.S.Size) + sf.Up * (0.5f * c.S.Grown + (moto ? 0.42f : 0.52f) + 0.37f * (big - 1) + c.S.Lift * Rise + springs[i].H + 0.02f * MathF.Sin(time * 2.2f + i + q)) + r * (at + h); at += h * 2 + 0.07f;
                void Face(uint tex, float z, float back, Color col, float al) { Rlgl.SetTexture(tex); Rlgl.Begin(DrawMode.Quads); Rlgl.Color4ub(col.R, col.G, col.B, (byte)(255 * a * al)); void C(float x, float y) { var w = p - f * back + r * (x * z) + sf.Up * (y * z); Rlgl.TexCoord2f(x * 0.5f + 0.5f, 0.5f - y * 0.5f); Rlgl.Vertex3f(w.X, w.Y, w.Z); } C(-1, 1); C(-1, -1); C(1, -1); C(1, 1); Rlgl.End(); Rlgl.SetTexture(0); }
                Face(tile.Id, h * 1.33f, 0, has[q].glass, glowPass ? 0.30f : 0.92f); if (glowPass) continue; Rlgl.DrawRenderBatchActive(); Rlgl.EnableDepthMask(); /* so the speed blur leaves the signs sharp */ for (int twice = 0; twice < 2; twice++) Face(Ui.Icons[(int)has[q].what].Id, h * 0.74f, 0.012f, Color.White, 0.95f); Rlgl.DrawRenderBatchActive(); Rlgl.DisableDepthMask();
            }
        }
        Rlgl.DrawRenderBatchActive();
    }
    static Texture2D tileTex;
    /// <summary>Coloured glass: a soft halo, a bright rim, and a pane that is lighter towards the top. On the cars and in the corner of the screen.</summary>
    public static Texture2D Tile { get {
        if (tileTex.Id == 0)
        {
            const int N = 128; var im = GenImageColor(N, N, new Color(0, 0, 0, 0)); for (int y = 0; y < N; y++) for (int x = 0; x < N; x++) { float dx = MathF.Max(0, MathF.Abs(x - 63.5f) - 34), dy = MathF.Max(0, MathF.Abs(y - 63.5f) - 34), d = MathF.Sqrt(dx * dx + dy * dy) - 14, fill = Math.Clamp(0.5f - d, 0, 1), rim = Math.Clamp(2.6f - MathF.Abs(d + 2.5f), 0, 1), inner = MathF.Exp(-MathF.Max(0, -d) / 9) * fill, halo = d > 0 ? MathF.Exp(-d / 4.5f) * Math.Clamp((15 - d) / 6, 0, 1) : 0; float al = Math.Clamp(fill * (0.34f + 0.14f * (1 - y / (float)N)) + 0.30f * inner + 0.55f * rim + 0.42f * halo, 0, 1), br = Math.Clamp(0.62f + 0.38f * rim + 0.2f * inner, 0, 1); ImageDrawPixel(ref im, x, y, new Color((byte)(255 * br), (byte)(255 * br), (byte)(255 * br), (byte)(255 * al))); }
            tileTex = LoadTextureFromImage(im); UnloadImage(im); GenTextureMipmaps(ref tileTex); SetTextureFilter(tileTex, TextureFilter.Trilinear);
        }
        return tileTex; } }
    /// <summary>The glass colour each item has everywhere.</summary>
    public static Color Glass(Item it) => it switch { Item.Mines => new(255, 112, 96, 255), Item.Spikes => new(104, 208, 255, 255), Item.Oil => new(196, 132, 255, 255), Item.Shield => new(110, 232, 200, 255), Item.Turret => new(255, 196, 104, 255), Item.Rockets => new(255, 150, 84, 255), Item.Metal => new(214, 224, 240, 255), Item.Wave => new(132, 172, 255, 255), Item.Big => new(255, 176, 210, 255), _ => new(168, 186, 214, 255) };
    /// <summary>A soft dark patch below every car, bent to the road or wall, so that it sits on the ground in the shade too. In the air it stays below, wider and weaker.</summary>
    void Ground(View v)
    {
        for (int i = 0; i < World.Max; i++) if (v.Cars[i] is { On: true } c && c.S.Alive && Vector3.Distance(c.Seat().Pos, Cam.Position) < 160)
        {
            float up = MathF.Max(0, c.S.Air) + c.S.Lift * Rise * 0.6f, wide = 1 + up * 0.14f, yaw = c.Yaw + c.S.Spin / 0.85f * MathF.Tau; var col = new Color((byte)255, (byte)255, (byte)255, (byte)(235 * MathF.Exp(-up * 0.45f))); if (col.A < 6) continue;
            var f = new Vector2(MathF.Cos(yaw), MathF.Sin(yaw)) * (3.3f * wide * (c.S.Kind == CarKind.Bike ? 0.58f : 1)); var r = new Vector2(-MathF.Sin(yaw), MathF.Cos(yaw)) * (2.1f * wide * (c.S.Kind == CarKind.Bike ? 0.46f : 1)); const int A = 6, B = 4; Span<Vector3> g = stackalloc Vector3[(A + 1) * (B + 1)];
            for (int a = 0; a <= A; a++) for (int b = 0; b <= B; b++) g[a * (B + 1) + b] = On(c.Pos + f * (a * 2f / A - 1) + r * (b * 2f / B - 1), 0.035f);
            for (int a = 0; a < A; a++) for (int b = 0; b < B; b++) { Rlgl.CheckRenderBatchLimit(4); void P(Span<Vector3> q, int x, int y) => Vtx(q[x * (B + 1) + y], x / (float)A, y / (float)B, col); P(g, a, b); P(g, a, b + 1); P(g, a + 1, b + 1); P(g, a + 1, b); }
        }
        if (Theme == 4) foreach (var (at, fwd) in parked) { float far = Vector3.Distance(at, Cam.Position); if (far < 120) Quad(at + new Vector3(0, 0.04f, 0), fwd * 3.3f, new Vector3(-fwd.Z, 0, fwd.X) * 2.1f, new Color((byte)255, (byte)255, (byte)255, (byte)(225 * Math.Clamp((120 - far) / 30, 0, 1)))); }
    }
    static readonly Item[] BoxLook = [Item.Spikes, Item.Mines, Item.Shield, Item.Oil];
    /// <summary>How hard a car is braking, 0 to 1.</summary>
    float Braking(int i, in Car s) => s.Boosting || Showroom ? 0 : Math.Clamp((-springs[i].Acc - 5) / 6, 0, 1);
    void Batch(int kind, Action draw)
    {
        BeginShaderMode(fxBatch); Set(fxBatch, "kind", kind); Rlgl.SetTexture(Rlgl.GetTextureIdDefault()); Rlgl.Begin(DrawMode.Quads); draw(); Rlgl.End(); Rlgl.SetTexture(0); EndShaderMode();
    }
    static void Vtx(Vector3 p, float u, float v, Color c) { Rlgl.Color4ub(c.R, c.G, c.B, c.A); Rlgl.TexCoord2f(u, v); Rlgl.Vertex3f(p.X, p.Y, p.Z); }
    static void Quad(Vector3 p, Vector3 u, Vector3 w, Color c) { Rlgl.CheckRenderBatchLimit(4); Vtx(p - u - w, 0, 0, c); Vtx(p - u + w, 0, 1, c); Vtx(p + u + w, 1, 1, c); Vtx(p + u - w, 1, 0, c); }
    void Flame(Vector3 p, Vector3 fwd, float len, float wid, Color c)
    {
        len *= 0.85f + 0.15f * MathF.Sin(time * 47 + p.X); var side = Vector3.Normalize(Vector3.Cross(fwd, Vector3.UnitY));
        foreach (var n in new[] { side * wid, Vector3.UnitY * wid }) { var e = p - fwd * len; Rlgl.CheckRenderBatchLimit(4); Vtx(p - n, 0, 0, c); Vtx(p + n, 0, 1, c); Vtx(e + n, 1, 1, c); Vtx(e - n, 1, 0, c); }
    }

    void RocketBody(Matrix4x4 m, float s)
    {
        Piece(rocket, Matrix4x4.CreateScale(s) * m);
    }
    static float Pop(float t) => t <= 0 ? 0 : t > 0.9f ? 1 : 1 - MathF.Exp(-8 * t) * MathF.Cos(17 * t) * (1 + t);
    void Part(Mesh m, int part, Matrix4x4 w) { Set(car, "part", part); DrawMesh(m, carMat, Matrix4x4.Transpose(w * mirror)); }
    const float Rise = 2.25f; static bool Burning(in Car s) => s.Blazing || s.Kind == 3 && s.Boosting && s.Boost <= 0 && s.Nitro < 0.05f;
    /// <summary>The motorcycle leans into the curve with its rider, lifts the front wheel under boost and stands on two wheels in one line.</summary>
    void DrawBike(CarView c, int idx, Matrix4x4 root)
    {
        ref var s = ref c.S; var form = CarModel.Forms[s.Kind]; bool own = First && !rearPass && !Showroom && idx == camFor; float up = Showroom ? 0 : MathF.Max(0, springs[idx].P * 1.2f + 0.10f * squat[idx] * MathF.Exp(-1.6f * boostAge[idx]) + (s.Air > 0 ? 0.08f : 0)), x0 = -CarModel.Bike.AxleX;
        var body = Matrix4x4.CreateTranslation(-x0, 0, 0) * Matrix4x4.CreateRotationZ(up) * Matrix4x4.CreateTranslation(x0, Showroom ? 0 : MathF.Max(0, springs[idx].H * 0.5f), 0) * Matrix4x4.CreateRotationX(Showroom ? 0 : lean[idx]) * root; Matrix4x4.Invert(body, out var inv); Set(car, "eyeLocal", Vector3.Transform(Cam.Position, inv));
        Part(Model.Body[s.Kind], 0, body); Part(Model.Cabin[s.Kind], 11, body); Part(Model.Trim[s.Kind], 2, body); Part(Model.Metal, 4, body); Part(Model.Lights[s.Kind], 5, body); Part(Model.Tails[s.Kind], 6, body); Details(6, body, idx); Part(Model.Rider, 9, body); if (!own) Part(Model.Helmet, 10, body);
        foreach (int x in new[] { -1, 1 })
        {
            bool flat = (s.Flat >> (x > 0 ? 0 : 2) & 1) != 0; var turn = Matrix4x4.CreateScale(CarModel.Bike.Wheel, CarModel.Bike.Wheel, x > 0 ? 0.56f : 0.72f) * Matrix4x4.CreateRotationZ(-wheel[idx]); var at = Matrix4x4.CreateRotationY(x > 0 ? -s.Steer * 0.16f : 0) * Matrix4x4.CreateTranslation(x * CarModel.Bike.AxleX, CarModel.Bike.AxleY - (flat ? 0.07f : 0), 0) * body;
            Part(Model.Tyre, 3, flat ? turn * Matrix4x4.CreateScale(1.05f, 0.82f, 1.25f) * at : turn * at); Piece(rims[6], turn * at); if (s.Blades > 0) { float grow = MathF.Min(1, MathF.Min(s.Blades, Drive.BladeTime - s.Blades) * 5); foreach (int z in new[] { -1, 1 }) Piece(hubBlade, Matrix4x4.CreateScale(1, 1, MathF.Max(0.01f, grow)) * Matrix4x4.CreateRotationZ(-wheel[idx] * z) * Matrix4x4.CreateRotationY(z > 0 ? 0 : MathF.PI) * Matrix4x4.CreateTranslation(0, 0, z * 0.17f) * at); }
        }
        float k = own ? 0 : Pop(mount[idx, 0]); if (k > 0) { Piece(cube, Matrix4x4.CreateScale(0.06f, 0.36f * k, 0.06f) * Matrix4x4.CreateTranslation(form.TurretX, form.TurretY - 0.18f, 0) * body, 0, new(40, 43, 50, 255)); var tur = Matrix4x4.CreateScale(k * 0.55f) * Matrix4x4.CreateRotationY(c.Yaw + s.Spin / 0.85f * MathF.Tau - s.Aim / 65536f * MathF.Tau) * Matrix4x4.CreateTranslation(form.TurretX, form.TurretY, 0) * body; Piece(turretBase, Matrix4x4.CreateScale(0.5f, 1, 0.5f) * tur); Piece(turret, tur); Piece(barrels, Matrix4x4.CreateTranslation(-MathF.Min(0.2f, s.FireCd * 2), 0, 0) * tur); }
        k = Pop(mount[idx, 2]) * 0.50f; if (k > 0) for (int n = 0; n < 2; n++) { float z = n == 0 ? form.TubeZ : -form.TubeZ; var p = Matrix4x4.CreateScale(k) * Matrix4x4.CreateRotationY(n * MathF.PI) * Matrix4x4.CreateTranslation(-0.74f, form.TubeY, z) * body; Piece(tube, n == 0 ? p : Matrix4x4.CreateScale(-1, 1, 1) * p); if (n < s.Rockets) RocketBody(Matrix4x4.CreateTranslation(-0.68f, form.TubeY, z) * body, 0.92f * k); }
    }
    readonly float[] riding = new float[World.Max], sign = new float[World.Max]; // how yellow a passenger is, and how far the big sign over a taxi has come out
    void Sign(Matrix4x4 w, float lit) { Set(car, "emit", lit); Part(cabSign, 12, w); Set(car, "emit", 0f); }
    static readonly Color Cab = new(255, 190, 40, 255);
    /// <summary>The taxi's ultimate: a large lit sign over its roof, and around it the circle in which it takes somebody along. Once it has a passenger, a band of light ties the two together.</summary>
    void Hail(View v)
    {
        for (int i = 0; i < World.Max; i++) if (v.Cars[i] is { On: true } c && c.S is { Alive: true, Kind: CarKind.Taxi, UltT: > 0 } && Vector3.Distance(c.Seat().Pos, Cam.Position) < 200)
        {
            if (c.S.Fare == 0)
            {
                float t = CarKind.All[CarKind.Taxi].UltTime - c.S.UltT, R = World.TaxiReach * (1 - MathF.Pow(1 - Math.Clamp(t / 0.28f, 0, 1), 3)); const int N = 72; Vector3 At2(int k, float r) { float a = k * MathF.Tau / N; var p = c.Pos + new Vector2(MathF.Cos(a), MathF.Sin(a)) * r; int q = Track.Nearest(p); float lat = Vector2.Dot(p - Track.P[q], Track.N[q]), lim = Track.Half - 0.2f; if (MathF.Abs(lat) > lim && Track.Edge(q, lat) < Track.Half + 1) p -= Track.N[q] * (lat - MathF.Sign(lat) * lim); return On(p, 0.10f); } // at the barriers it runs along them
                float pulse = 0.75f + 0.25f * MathF.Sin(time * 16); foreach (var (r0, r1, al) in new[] { (R - 0.28f, R, 0.95f), (R - 2.6f, R - 0.28f, 0.16f) }) Batch(6, () => { for (int k = 0; k < N; k++) { if (al > 0.5f && k % 6 == 5) continue; Rlgl.CheckRenderBatchLimit(4); var col = A(Cab, al * pulse * (glowPass ? 0.5f : 1)); Vtx(At2(k, r0), 0, 0.5f, col); Vtx(At2(k, r1), 0, 0.5f, col); Vtx(At2(k + 1, r1), 1, 0.5f, col); Vtx(At2(k + 1, r0), 1, 0.5f, col); } });
            }
            else if (v.Cars[Math.Min(c.S.Fare - 1, World.Max - 1)] is { On: true } g && g.S.Alive)
            {
                var a = On(c, c.Pos, 0.9f); var b = On(g, g.Pos, 0.9f); var d = b - a; if (d.Length() is > 0.5f and < 24) { var n = Vector3.Normalize(Vector3.Cross(d, (a + b) / 2 - Cam.Position)) * 0.16f; Batch(6, () => { Rlgl.CheckRenderBatchLimit(4); var col = A(Cab, glowPass ? 0.4f : 0.85f); Vtx(a - n, 0, 0, col); Vtx(a + n, 0, 1, col); Vtx(b + n, 1, 1, col); Vtx(b - n, 1, 0, col); }); }
                Batch(10, () => { var sf = g.Seat(); Quad(sf.Pos + sf.Up * 0.08f, sf.Dir(Vector2.UnitX) * 3.6f, sf.Dir(Vector2.UnitY) * 3.6f, A(Cab, glowPass ? 0.10f : 0.42f)); });
            }
        }
    }
    /// <summary>The air the ambulance pushes ahead: two streams that open up along the road, red on one side and blue on the other.</summary>
    void Way(View v)
    {
        for (int i = 0; i < World.Max; i++) if (v.Cars[i] is { On: true } c && c.S is { Alive: true, Kind: CarKind.Ambulance, UltT: > 0 } && Vector3.Distance(c.Seat().Pos, Cam.Position) < 200)
        {
            int k0 = Track.Nearest(c.Pos), n = Track.Count; float lat = Vector2.Dot(c.Pos - Track.P[k0], Track.N[k0]), t = CarKind.All[CarKind.Ambulance].UltTime - c.S.UltT, far = World.WayAhead * (1 - MathF.Exp(-5 * t)), all = MathF.Min(1, c.S.UltT * 2); float flash = 0.5f + 0.5f * MathF.Sin(time * 18);
            foreach (int s in new[] { -1, 1 }) Batch(5, () =>
            {
                Vector3 pa = default, pb = default; float m0 = 0; Color c0 = default; bool any = false; var hue = Ui.Mix(s < 0 ? new Color(255, 66, 72, 255) : new Color(72, 132, 255, 255), Color.White, 0.12f);
                for (float m = 3; m < far; m += Track.Step * 2)
                {
                    int k = (k0 + (int)(m / Track.Step)) % n; if (Track.Cur.Broken(k)) break; float open = 1.1f + (World.WayHalf - 1.1f) * (1 - MathF.Exp(-m / 12)), x = Math.Clamp(lat + s * open, 0.3f - Track.Half, Track.Half - 0.3f), x0 = Math.Clamp(lat + s * (open - 1.9f), 0.3f - Track.Half, Track.Half - 0.3f); var a = On(Track.P[k] + Track.N[k] * x0, 0.09f); var b = On(Track.P[k] + Track.N[k] * x, 0.09f);
                    var col = A(hue, all * (0.55f + 0.45f * (s < 0 ? flash : 1 - flash)) * Math.Clamp((m - 2) / 5, 0, 1) * Math.Clamp((far - m) / 22, 0, 1) * (glowPass ? 0.45f : 1)); if (any) { Rlgl.CheckRenderBatchLimit(4); Vtx(pa, m0, 0, c0); Vtx(pb, m0, 1, c0); Vtx(b, m, 1, col); Vtx(a, m, 0, col); } (pa, pb, m0, c0, any) = (a, b, m, col, true);
                }
            });
        }
    }
    /// <summary>How far up a car reaches with what stands on its roof, for the speed blur.</summary>
    static float Height(in Car s) => s.Kind == CarKind.Taxi && s.UltT > 0 ? 4.3f : s.Kind == CarKind.Ambulance ? CarModel.Forms[s.Kind].TurretY + 0.5f : s.Kind == CarKind.Taxi ? 1.9f : 1.68f;
    void DrawCar(CarView c, int idx)
    {
        ref var s = ref c.S; var col = Colors[idx]; float fl = MathF.Max(flash[idx], s.Safe > 0 ? 0.3f + 0.3f * MathF.Sin(time * 22) : 0), yaw = c.Yaw + s.Spin / 0.85f * MathF.Tau, sp = s.Vel.Length(), roll = Showroom ? 0 : springs[idx].R, pitch = Showroom ? 0 : springs[idx].P; for (int q = 0; q < 4; q++) if ((s.Flat >> q & 1) != 0) { roll += q % 2 == 0 ? -0.022f : 0.022f; pitch += q < 2 ? -0.012f : 0.012f; }
        var root = Showroom ? Matrix4x4.CreateScale(s.Kind == CarKind.Ambulance ? 0.9f : 1) * Matrix4x4.CreateRotationY(-yaw) * Matrix4x4.CreateTranslation(On(c.Pos)) : Matrix4x4.CreateScale(s.Size) * c.Seat().Stand(yaw); float lift = s.Lift; var body = Matrix4x4.CreateRotationZ(pitch + lift * 0.02f * MathF.Sin(time * 7)) * Matrix4x4.CreateRotationX(-roll * (1 + 3 * lift)) * Matrix4x4.CreateTranslation(0, lift * Rise + (Showroom ? 0 : springs[idx].H), 0) * root;
        riding[idx] += ((s.Taken > 0 ? 1 : 0) - riding[idx]) * (1 - MathF.Exp(-9 * GetFrameTime())); Set(car, "ride", riding[idx] < 0.02f ? 0f : riding[idx] * (0.9f + 0.1f * MathF.Sin(time * 8)));
        Set(car, "kind", (int)s.Kind); Rlgl.ActiveTextureSlot(12); Rlgl.EnableTexture(wordTex); Rlgl.ActiveTextureSlot(0); Set(car, "fade", Showroom || Edit || First && idx == camFor ? 0f : 1f); Set(car, "steel", s.Metal > 1.5f ? MathF.Min(1, (Drive.MetalTime - s.Metal) * 5) : s.Metal > 0 ? 0.5f + 0.5f * MathF.Cos(s.Metal * 21) : 0f); Set(car, "tint", new Vector3(col.R, col.G, col.B) / 255); Set(car, "flash", fl); Set(car, "brake", sp < 2 || s.Drifting ? 1f : Braking(idx, s)); Matrix4x4.Invert(body, out var inv); Set(car, "eyeLocal", Vector3.Transform(Cam.Position, inv));
        if (s.Kind == CarKind.Bike) { DrawBike(c, idx, root); return; }
        var form = CarModel.Forms[s.Kind]; float track = form.Wide - 0.115f + 0.95f * Math.Clamp(lift, 0, 1); Set(car, "win", form.Win); Set(car, "win2", form.Win2); Part(Model.Body[s.Kind], 0, body); Part(Model.Cabin[s.Kind], 1, body); Part(Model.Trim[s.Kind], 2, body); Part(Model.Lights[s.Kind], 5, body); Part(Model.Tails[s.Kind], 6, body); var size = Matrix4x4.CreateScale(form.WheelSize); float fat = s.Kind == 3 ? 1 : 0; // wide tyres at the back
        foreach (int x in new[] { -1, 1 }) foreach (int z in new[] { -1, 1 }) { var w = size * Matrix4x4.CreateRotationZ(-wheel[idx]) * Matrix4x4.CreateRotationY(x > 0 ? -s.Steer * 0.45f : 0) * Matrix4x4.CreateTranslation(x * CarModel.WheelX, form.WheelY + (x < 0 ? fat * 0.035f : 0), z * (track - (x < 0 ? fat * 0.03f : 0))) * root; if (x < 0 && fat > 0) w = Matrix4x4.CreateScale(1.09f, 1.09f, 1.22f) * w; var still = size * Matrix4x4.CreateRotationY(x > 0 ? -s.Steer * 0.45f : 0) * Matrix4x4.CreateTranslation(x * CarModel.WheelX, form.WheelY - ((s.Flat >> ((x > 0 ? 0 : 2) + (z > 0 ? 1 : 0)) & 1) != 0 ? 0.085f : 0), z * (track - (x < 0 ? fat * 0.03f : 0))) * root; if ((s.Flat >> ((x > 0 ? 0 : 2) + (z > 0 ? 1 : 0)) & 1) != 0) { var turn = size * Matrix4x4.CreateRotationZ(-wheel[idx]) * Matrix4x4.CreateScale(1.05f, 0.80f, 1.14f) * Matrix4x4.CreateRotationY(x > 0 ? -s.Steer * 0.45f : 0) * Matrix4x4.CreateTranslation(x * CarModel.WheelX, form.WheelY - 0.085f, z * track) * root; Part(Model.Tyre, 3, turn); w = size * Matrix4x4.CreateRotationZ(-wheel[idx]) * Matrix4x4.CreateRotationY(x > 0 ? -s.Steer * 0.45f : 0) * Matrix4x4.CreateTranslation(x * CarModel.WheelX, form.WheelY - 0.085f, z * track) * root; } else Part(Model.Tyre, 3, w); Piece(rims[s.Kind], w); Piece(brake, still); Piece(caliper, still, 0, calipers[s.Kind]); }
        float k = First && !rearPass && idx == camFor ? 0 : Pop(mount[idx, 0]); // from the driver's seat your own gun would only block the view
        if (k > 0) { var tur = Matrix4x4.CreateScale(k) * Matrix4x4.CreateRotationY(yaw - s.Aim / 65536f * MathF.Tau) * Matrix4x4.CreateTranslation(form.TurretX, form.TurretY, 0) * body; Piece(turretBase, tur); Piece(turret, tur); Piece(barrels, Matrix4x4.CreateTranslation(-MathF.Min(0.2f, s.FireCd * 2), 0, 0) * tur); }
        if (s.Kind == CarKind.Taxi) { Piece(cabKit, body); Part(cabFoot, 15, Matrix4x4.CreateTranslation(-0.43f, 1.505f, 0) * body); Set(car, "emit", s.UltT > 0 ? 0.3f : 0.8f); Part(cabTent, 14, Matrix4x4.CreateTranslation(-0.42f, 1.547f, 0) * body); Set(car, "emit", 0f); }
        if (s.Kind == CarKind.Ambulance) { Part(vanBox, 0, body); Piece(vanKit, body); bool alarm = s.UltT > 0 || s.Boosting, blink = time * (alarm ? 5 : 2.2f) % 1 < 0.5f; Lit(vanRed, body, blink, false); Piece(vanAmber, body, blink ? 0.15f : 0.8f, new(255, 150, 30, 255)); Siren(Matrix4x4.CreateTranslation(0.16f, 2.245f, 0) * body, alarm); }
        if (s.Kind == 1) { Siren(Matrix4x4.CreateTranslation(0.14f, 1.595f, 0) * body, s.UltT > 0 || s.Boosting); Piece(bull, body); }
        Details(s.Kind, body, idx); if (s.Kind == 0) Piece(mirrors0, body); else if (s.Kind == 1) Piece(mirrors1, body);
        if (s.Kind == CarKind.Agent) { Piece(agentKit, body); if (s.Hook > 0) Piece(hookHead, Matrix4x4.CreateScale(1.25f) * Matrix4x4.CreateRotationY(-MathF.Atan2(s.HookAt.Y - c.Pos.Y, s.HookAt.X - c.Pos.X)) * Matrix4x4.CreateTranslation(On(s.HookAt, 0.75f))); } if (s.Kind == CarKind.Race) Piece(raceKit, body);
        if (s.Kind == 2) { float lit = MathF.Max(0, 1 - (time - clang[idx]) * 6) * 0.9f; Piece(plates, body, lit); foreach (int x in new[] { -1, 1 }) foreach (int z in new[] { -1, 1 }) { int at = (x > 0 ? 0 : 2) + (z > 0 ? 1 : 0); if (x > 0 || s.UltT > 0) Piece(wheelPlate, Matrix4x4.CreateScale(form.WheelSize / 1.13f) * Matrix4x4.CreateRotationZ(-wheel[idx] * z) * Matrix4x4.CreateRotationY((z > 0 ? 0 : MathF.PI) + (x > 0 ? -s.Steer * 0.45f : 0)) * Matrix4x4.CreateTranslation(x * CarModel.WheelX, form.WheelY - ((s.Flat >> at & 1) != 0 ? 0.085f : 0), z * track) * root, lit); } }
        if (s.Blades > 0) { float grow = MathF.Min(1, MathF.Min(s.Blades, Drive.BladeTime - s.Blades) * 5); foreach (int x in new[] { -1, 1 }) foreach (int z in new[] { -1, 1 }) Piece(hubBlade, Matrix4x4.CreateScale(1.15f, 1.15f, 1.15f * MathF.Max(0.01f, grow)) * Matrix4x4.CreateRotationZ(-wheel[idx] * z) * Matrix4x4.CreateRotationY((z > 0 ? 0 : MathF.PI) + (x > 0 ? -s.Steer * 0.45f : 0)) * Matrix4x4.CreateTranslation(x * CarModel.WheelX, form.WheelY, z * (track + 0.115f + (s.Kind == 2 ? 0.07f : 0.045f))) * root); }
        if (s.Kind == 3)
        {
            float shake3 = s.Boosting ? 0.006f : 0.0025f; Piece(engine, Matrix4x4.CreateTranslation(0, 0.075f + shake3 * MathF.Sin(time * 90 + idx), shake3 * MathF.Sin(time * 77)) * body); Piece(sidePipes, body); Piece(grille, body);
            if (lift > 0.03f) foreach (int x in new[] { -1, 1 }) foreach (int z in new[] { -1, 1 })
            {   // the springs reach from the hubs up to the chassis
                Vector3 a = new(x * CarModel.WheelX, form.WheelY, z * (track - 0.20f)), e = new(x * 1.12f, 0.42f + lift * Rise, z * 0.52f), d = e - a; float l = d.Length(); d /= l; var side = Vector3.Normalize(Vector3.Cross(d, Vector3.UnitZ)); var t = Vector3.Cross(side, d);
                Piece(coil, new Matrix4x4(side.X, side.Y, side.Z, 0, d.X * l, d.Y * l, d.Z * l, 0, t.X, t.Y, t.Z, 0, a.X, a.Y, a.Z, 1) * root);
            }
        }
        else { Piece(pipes, body); if (s.Boosting) Piece(heat, body, 1); }
        k = Pop(mount[idx, 2]); if (k > 0) for (int n = 0; n < 2; n++) { var p = Matrix4x4.CreateScale(k) * Matrix4x4.CreateRotationY(n * MathF.PI) * Matrix4x4.CreateTranslation(-0.12f, form.TubeY, n == 0 ? form.TubeZ : -form.TubeZ) * body; if (n == 0) Piece(tube, p); else Piece(tube, Matrix4x4.CreateScale(-1, 1, 1) * p); if (n < s.Rockets) RocketBody(Matrix4x4.CreateTranslation(-0.02f, form.TubeY, n == 0 ? form.TubeZ : -form.TubeZ) * body, 0.92f * k); }
    }
}
