using System.Numerics;
using Raylib_cs;
using static Raylib_cs.Raylib;
namespace Blurred;

/// <summary>What makes the city believable: real lettering, the kerb and pavement, street furniture, and every light that moves.</summary>
sealed unsafe partial class Render
{
    // ---- lettering: one sheet with all signs, drawn once from real fonts. Red holds the letters, green their soft halo. ----
    static readonly (string text, string font)[] SignText = [
        ("CITY MALL", "ariblk.ttf"), ("START", "ariblk.ttf"), ("FINISH", "ariblk.ttf"), ("DOWNTOWN", "bahnschrift.ttf"), ("HARBOUR", "bahnschrift.ttf"), ("AIRPORT", "bahnschrift.ttf"), ("HOTEL", "impact.ttf"), ("BAR", "impact.ttf"),
        ("CINEMA", "framd.ttf"), ("DINER", "segoescb.ttf"), ("JAZZ CLUB", "georgiab.ttf"), ("PARKING", "framd.ttf"), ("24 HOURS", "framd.ttf"), ("MOTEL", "segoescb.ttf"), ("GARAGE", "impact.ttf"), ("PHARMACY", "framd.ttf"),
        ("Café Luna", "segoescb.ttf"), ("PIZZERIA", "georgiab.ttf"), ("Bakery", "palabi.ttf"), ("BOOKS & MAPS", "georgiab.ttf"), ("TACOS", "impact.ttf"), ("Flowers", "segoescb.ttf"), ("MARKET", "framd.ttf"), ("BARBER", "georgiab.ttf"), ("RECORDS", "ariblk.ttf"), ("Gelato", "segoescb.ttf"), ("BURGERS", "impact.ttf"), ("Tailor", "palabi.ttf"), ("CYCLES", "framd.ttf"), ("SHOES", "bahnschrift.ttf"), ("Photo", "palabi.ttf"), ("TEA ROOM", "georgiab.ttf"),
        ("LAUNDRY", "framd.ttf"), ("NOODLES", "impact.ttf"), ("TYRES", "ariblk.ttf"), ("HARDWARE", "framd.ttf"), ("Optician", "palabi.ttf"), ("GYM", "impact.ttf"), ("WATCHES", "georgiab.ttf"), ("ELECTRIC", "bahnschrift.ttf"), ("Wine & Co", "palabi.ttf"), ("SUSHI", "impact.ttf"), ("GUITARS", "georgiab.ttf"), ("SPEED SHOP", "impact.ttf"), ("THEATRE", "georgiab.ttf"), ("ARCADE", "ariblk.ttf"), ("LOUNGE", "segoescb.ttf"), ("GARDEN", "palab.ttf")];
    static readonly float[] signWide = new float[64]; uint signTex; static int SignId(string s) => Math.Max(0, Array.FindIndex(SignText, q => q.text == s));
    void MakeSigns()
    {
        if (signTex != 0) return; const int W = 512, H = 128; var all = new byte[W * 4 * H * 16 * 2]; string dir = Environment.GetFolderPath(Environment.SpecialFolder.Fonts); var fonts = new Dictionary<string, Font>(); var chars = Enumerable.Range(32, 224).ToArray();
        for (int k = 0; k < SignText.Length; k++)
        {
            var (text, name) = SignText[k]; if (!fonts.TryGetValue(name, out var f)) fonts[name] = f = File.Exists(Path.Combine(dir, name)) ? LoadFontEx(Path.Combine(dir, name), 128, chars, chars.Length) : Ui.Fat;
            var im = ImageTextEx(f, text, 128, text.Any(char.IsLower) ? 0 : 6, Color.White); ImageAlphaCrop(ref im, 0.1f); signWide[k] = Math.Clamp(im.Width / (float)im.Height, 1, 9); ImageResize(ref im, W - 64, H - 48);
            var cell = GenImageColor(W, H, Color.Black); ImageDraw(ref cell, im, new(0, 0, im.Width, im.Height), new(32, 24, im.Width, im.Height), Color.White); UnloadImage(im); var soft = ImageCopy(cell); ImageBlurGaussian(ref soft, 7); ImageFormat(ref cell, PixelFormat.UncompressedR8G8B8A8); ImageFormat(ref soft, PixelFormat.UncompressedR8G8B8A8);
            byte* p = (byte*)cell.Data, q = (byte*)soft.Data; for (int y = 0; y < H; y++) for (int x = 0; x < W; x++) { int to = (((k / 4) * H + y) * W * 4 + (k % 4) * W + x) * 2, at = (y * W + x) * 4; all[to] = p[at]; all[to + 1] = q[at]; } UnloadImage(cell); UnloadImage(soft);
        }
        foreach (var f in fonts.Values) if (f.Texture.Id != Ui.Fat.Texture.Id) UnloadFont(f);
        Procs(); uint t; glGenTextures(1, &t); glBindTexture(Tex2D, t); fixed (byte* d = all) glTexImage2D(Tex2D, 0, 0x822B, W * 4, H * 16, 0, 0x8227, 0x1401, d); glTexParameteri(Tex2D, 0x2801, 0x2703); glTexParameteri(Tex2D, 0x2800, 0x2601); glTexParameteri(Tex2D, 0x813D, 4); ((delegate* unmanaged<uint, void>)wglGetProcAddress("glGenerateMipmap"))(Tex2D); glBindTexture(Tex2D, 0);
        signTex = t; SetShaderValue(solid, GetShaderLocation(solid, "signs"), 11, ShaderUniformDataType.Int);
    }
    void BindSigns() { if (signTex == 0) return; Rlgl.ActiveTextureSlot(11); Rlgl.EnableTexture(signTex); Rlgl.ActiveTextureSlot(0); }
    /// <summary>A sign of this height. right is the reading direction. style 232 lit letters, 233 neon, 234 printed. Returns its width.</summary>
    static float Sign(Builder b, string text, Vector3 mid, Vector3 right, Vector3 n, float h, byte style, float most = 99)
    {
        int id = SignId(text); float cellH = h, w = h * (signWide[id] * 80 / 128 + 0.5f); if (w > most) { cellH *= most / w; w = most; } Board(b, id, mid, right, n, w, cellH, style); return w;
    }
    static void Board(Builder b, int id, Vector3 mid, Vector3 right, Vector3 n, float w, float h, byte style)
    {
        var up = Vector3.Normalize(Vector3.Cross(n, right)); Vector3 P(int u, int v) => mid + right * ((u - 0.5f) * w) + up * ((v - 0.5f) * h); Color C(int u, int v) => new((byte)(u * 255), (byte)(v * 255), (byte)id, style); n = Vector3.Normalize(n);
        b.Vert(P(0, 0), n, C(0, 0)); b.Vert(P(1, 0), n, C(1, 0)); b.Vert(P(1, 1), n, C(1, 1)); b.Vert(P(0, 0), n, C(0, 0)); b.Vert(P(1, 1), n, C(1, 1)); b.Vert(P(0, 1), n, C(0, 1));
    }
    /// <summary>A surface whose colour holds its own coordinates, for the materials that need them.</summary>
    static void Mapped(Builder b, Vector3 a, Vector3 c, Vector3 d, Vector3 e, Vector3 n, (float u, float v) ta, (float u, float v) tc, (float u, float v) td, (float u, float v) te, byte extra, byte mat)
    {
        Color C((float u, float v) t) => new((byte)(t.u * 255), (byte)(t.v * 255), extra, mat); var q = new[] { (a, C(ta)), (c, C(tc)), (d, C(td)), (a, C(ta)), (d, C(td)), (e, C(te)) }; if (Vector3.Dot(Vector3.Cross(c - a, d - a), n) < 0) { (q[1], q[2]) = (q[2], q[1]); (q[4], q[5]) = (q[5], q[4]); } foreach (var (p, col) in q) b.Vert(p, n, col);
    }

    // ---- the street between the houses ----
    static readonly List<Vector3> vents = new(); static readonly Color Kerb = new(112, 110, 108, 130), Iron = new(34, 36, 40, 130), Pole = new(52, 56, 62, 130);
    static void Streetside(Builder b, Baked tk, float shore)
    {
        float h = tk.Def.Half; int n = tk.P.Length; vents.Clear(); int I(int i) => (i % n + n) % n; Vector3 V(int i, float l, float y = 0) { i = I(i); var p = tk.P[i] + tk.N[i] * l; return new(p.X, y, p.Y); } Vector3 T(int i) => new(tk.T[I(i)].X, 0, tk.T[I(i)].Y); Vector3 N(int i, int s) => new Vector3(tk.N[I(i)].X, 0, tk.N[I(i)].Y) * s; var up = Vector3.UnitY;
        bool Ok(int i, int s, int reach = 0) { for (int k = -reach; k <= reach; k++) { int q = I(i + k); if (tk.Mall[q] || tk.Tube[q] || tk.Wide[q, s] > 0 || MathF.Abs(tk.H[q]) > 0.05f || tk.P[q].Y + tk.N[q].Y * (s * 2 - 1) * (h + 26) < shore + 6) return false; } return true; }
        bool Room(Vector3 p, float min) { var q = new Vector2(p.X, p.Z); foreach (var x in tk.P) if (Vector2.DistanceSquared(x, q) < min * min) return false; return true; }
        var open = new bool[n, 2]; Parallel.For(0, n, i => { for (int s = 0; s < 2; s++) open[i, s] = Ok(i, s) && Ok(i + 1, s) && Room(V(i, (s * 2 - 1) * (h + 9.3f)), h + 9.0f); });
        for (int s = 0; s < 2; s++)
        {
            int sg = s * 2 - 1; for (int i = 0; i < n; i++)
            {
                if (!open[i, s]) continue; float k0 = h + 4.3f, k1 = h + 9.7f; var o = N(i, -sg);
                Mapped(b, V(i, sg * k0, 0.05f), V(i + 1, sg * k0, 0.05f), V(i + 1, sg * k1, 0.05f), V(i, sg * k1, 0.05f), up, (0, i % 2 * 0.5f), (0, i % 2 * 0.5f + 0.5f), (1, i % 2 * 0.5f + 0.5f), (1, i % 2 * 0.5f), 0, 202);
                Flat(b, V(i, sg * (k0 - 0.18f), 0.06f), V(i + 1, sg * (k0 - 0.18f), 0.06f), V(i + 1, sg * (k0 + 0.02f), 0.06f), V(i, sg * (k0 + 0.02f), 0.06f), up, Kerb); Flat(b, V(i, sg * (k0 - 0.18f), 0.06f), V(i + 1, sg * (k0 - 0.18f), 0.06f), V(i + 1, sg * (k0 - 0.22f), -0.09f), V(i, sg * (k0 - 0.22f), -0.09f), o, Kerb);
                Mapped(b, V(i, sg * (h + 0.5f), -0.06f), V(i + 1, sg * (h + 0.5f), -0.06f), V(i + 1, sg * (k0 - 0.2f), -0.06f), V(i, sg * (k0 - 0.2f), -0.06f), up, (0.02f, 0), (0.02f, 1), (0.21f, 1), (0.21f, 0), 0, 241); // the lane where cars park
            }
        }
        for (int i = 0; i < n; i++)
        {
            bool both = open[i, 0] && open[i, 1]; if (!both) continue;
            if (i % 60 == 11)
            {   // a wire across the street with a lamp over the middle of the road
                Vector3 a = V(i, -(h + 9.3f), 10.2f), c = V(i, h + 9.3f, 10.6f); Vector3 K(float t) => Vector3.Lerp(a, c, t) - up * (4 * t * (1 - t) * 1.5f); for (int k = 0; k < 10; k++) Tube3(b, K(k / 10f), K((k + 1) / 10f), 0.028f, Iron);
                if (i % 60 == 11) { var m = K(0.5f); b.Lathe(m - up * 0.75f, [new(0.52f, 0), new(0.46f, 0.12f), new(0.16f, 0.34f), new(0.05f, 0.40f), new(0.04f, 0.75f)], 14, Iron); b.Lathe(m - up * 0.80f, [new(0, 0), new(0.34f, 0.02f), new(0.40f, 0.08f)], 12, CityLamp); lamps.Add(m - up * 0.9f); }
            }
            if (i % 97 == 30) foreach (int s in new[] { -1, 1 }) vents.Add(V(i, s * (h + 2.4f), 0.0f));
        }
        for (int i = 60; i < n - 30; i += 118) if (open[i, 0] && open[i, 1]) foreach (int s in new[] { 0, 1 })
        {   // traffic lights at the crossings
            int sg = s * 2 - 1; var foot = V(i + 2, sg * (h + 4.7f), 0.05f); var inn = N(i + 2, -sg); b.Lathe(foot, [new(0.14f, 0), new(0.12f, 0.4f), new(0.08f, 0.5f), new(0.07f, 6.1f)], 8, Pole); b.Box(foot + up * 6.0f + inn * 3.1f, inn, new(6.4f, 0.11f, 0.11f), Pole); int on = (i + s) % 3;
            foreach (var (at, size) in new[] { (foot + up * 5.5f + inn * 6.0f, 1f), (foot + up * 2.9f + inn * 0.2f, 0.8f) }) { b.Box(at, T(i), new(0.30f * size, 1.15f * size, 0.42f * size), Iron); foreach (int q in new[] { -1, 1 }) for (int k = 0; k < 3; k++) b.Box(at + T(i) * (q * 0.155f * size) + up * ((1 - k) * 0.35f * size), T(i), new(0.05f, 0.23f * size, 0.23f * size), k != on ? new Color(24, 24, 26, 130) : k == 0 ? new Color(255, 58, 42, 150) : k == 1 ? new Color(255, 176, 60, 150) : new Color(70, 220, 150, 150)); }
        }
        int made = 0; for (int i = 90; i < n - 60 && made < 3; i++)
        {   // overhead direction signs on the straights
            bool straight = Enumerable.Range(-14, 28).All(k => MathF.Abs(tk.Bend[I(i + k)]) < 0.006f && !tk.Mall[I(i + k)] && !tk.Tube[I(i + k)] && tk.Wide[I(i + k), 0] <= 0 && tk.Wide[I(i + k), 1] <= 0 && MathF.Abs(tk.H[I(i + k)]) < 0.1f); if (!straight || !Room(V(i, h + 1.4f), h + 1)) continue; var d = -T(i); float y = 7.6f;
            foreach (int s in new[] { -1, 1 }) { b.Box(V(i, s * (h + 1.5f), y / 2 + 0.4f), T(i), new(0.34f, y + 0.8f, 0.34f), Pole); } foreach (float q in new[] { 0f, 1.1f }) b.Box(V(i, 0, y - 0.3f + q), T(i), new(0.16f, 0.16f, 2 * h + 3), Pole); for (float l = -h; l < h; l += 1.5f) b.Box(V(i, l, y + 0.25f), T(i), new(0.07f, 1.1f, 0.07f), Pole);
            var right = Vector3.Normalize(Vector3.Cross(up, d)); string[] w = made % 2 == 0 ? ["DOWNTOWN", "HARBOUR"] : ["AIRPORT", "DOWNTOWN"]; for (int k = 0; k < 2; k++) { var c = V(i, 0, y + 0.5f) + right * (k == 0 ? -4.1f : 4.1f) + d * 0.28f; b.Box(c - d * 0.07f, T(i), new(0.1f, 2.1f, 6.6f), Iron); Board(b, SignId(w[k]), c, right, d, 6.4f, 1.9f, 234); } made++; i += 160;
        }
    }

    // ---- lights that move ----
    struct Blast { public Vector3 P, C; public float Age, Max, Power; }
    readonly List<Blast> blasts = new(); static readonly string[] fireName = Enumerable.Range(0, 4).Select(i => $"fires[{i}]").ToArray(), fireHue = Enumerable.Range(0, 4).Select(i => $"fireCol[{i}]").ToArray(), beamName = Enumerable.Range(0, 3).Select(i => $"beams[{i}]").ToArray(), beamAim = Enumerable.Range(0, 3).Select(i => $"beamDir[{i}]").ToArray();
    void Lights(View v)
    {
        var all = new List<(Vector3 p, Vector3 c, float w)>(); foreach (var b in blasts) { float a = b.Age / b.Max; all.Add((b.P + Vector3.UnitY * 1.4f, b.C, b.Power * MathF.Min(1, a * 14) * (1 - a) * (1 - a))); }
        foreach (var k in v.Rockets) all.Add((On(k.Pos + k.Dir * (World.RocketSpeed * v.RocketLead - 1.4f), 1.1f), new(1, 0.55f, 0.20f), 2.2f));
        var beams = new List<(Vector3 p, Vector3 d, float w, float far)>(); float dusk = Theme == 4 ? 1 : Theme == 3 ? 0.8f : 0; for (int i = 0; i < World.Max; i++)
        {
            if (Showroom || v.Cars[i] is not { On: true } c || !c.S.Alive) continue; var sf = c.Seat(); var f = sf.Dir(new(MathF.Cos(c.Yaw), MathF.Sin(c.Yaw))); if (c.S.Boosting) all.Add((sf.Pos - f * 3.1f + sf.Up * 0.7f, Burning(c.S) ? new(1, 0.5f, 0.18f) : new(0.22f, 0.52f, 1), 2.6f + 3 * MathF.Exp(-5 * boostAge[i])));
            if (dusk > 0) beams.Add((sf.Pos + f * 2.3f + sf.Up * 0.75f, Vector3.Normalize(f - sf.Up * 0.085f), dusk * 1.15f, c == v.Mine ? -1 : Vector3.Distance(sf.Pos, Cam.Position)));
        }
        all.Sort((a, b) => (b.w / (20 + Vector3.Distance(b.p, Cam.Position))).CompareTo(a.w / (20 + Vector3.Distance(a.p, Cam.Position)))); beams.Sort((a, b) => a.far.CompareTo(b.far));
        foreach (var s in new[] { solid, car })
        {
            for (int i = 0; i < 4; i++) { Set(s, fireName[i], i < all.Count ? new Vector4(all[i].p, all[i].w) : default); Set(s, fireHue[i], i < all.Count ? all[i].c : default); }
            for (int i = 0; i < 3; i++) { Set(s, beamName[i], i < beams.Count ? new Vector4(beams[i].p, beams[i].w) : default); Set(s, beamAim[i], i < beams.Count ? beams[i].d : default); }
        }
    }
    /// <summary>The pressure wave of the nearest explosion as it bends the picture: middle and radius on the screen, strength.</summary>
    Vector4 Shock(int w, int h)
    {
        Vector4 best = default; var f = Vector3.Normalize(Cam.Target - Cam.Position); foreach (var b in blasts) { if (b.Power < 6 || b.Age > 0.42f) continue; var d = b.P - Cam.Position; float far = Vector3.Dot(d, f); if (far < 3 || far > 90) continue; var p = GetWorldToScreenEx(b.P + Vector3.UnitY, Cam, w, h); float a = b.Age / 0.42f, s = 0.030f * (1 - a) * (1 - a) * Math.Clamp(1.3f - far / 90, 0, 1); if (s > best.W) best = new(p.X / w, 1 - p.Y / h, 13 * MathF.Sqrt(a) / far, s); } return best;
    }
    /// <summary>Where the picture should stay sharp: middle and size on the screen of the explosion that fills most of it.</summary>
    Vector3 Calm(int w, int h)
    {
        Vector3 best = default; var f = Vector3.Normalize(Cam.Target - Cam.Position); foreach (var b in blasts) { if (b.Power < 6) continue; float far = Vector3.Dot(b.P - Cam.Position, f); if (far < 2) continue; var p = GetWorldToScreenEx(b.P + Vector3.UnitY * 1.5f, Cam, w, h); float s = MathF.Min(0.6f, 6.5f / far) * MathF.Min(1, (1 - b.Age / b.Max) * 4); if (s > best.Z) best = new(p.X / w, 1 - p.Y / h, s); } return best;
    }
    /// <summary>The haze around the street lamps: a bright core, a wide soft halo and a faint cone down to the road.</summary>
    void LampGlow(Vector3 right, Vector3 up)
    {
        if (Theme != 4 || Showroom) return; Batch(0, () => { foreach (var q in near) if (q.W > 0) { var p = new Vector3(q.X, q.Y, q.Z); Quad(p, right * 1.1f, up * 1.1f, A(new(255, 196, 120, 255), 0.55f * q.W)); Quad(p, right * 4.6f, up * 4.6f, A(new(255, 150, 72, 255), (glowPass ? 0.05f : 0.15f) * q.W)); } });
        if (!glowPass) Batch(7, () => { foreach (var q in near) if (q.W > 0) { var p = new Vector3(q.X, q.Y, q.Z); var side = Vector3.Normalize(Vector3.Cross(Vector3.UnitY, Cam.Position - p)); float a = 0.17f * q.W * Math.Clamp((Vector3.Distance(p, Cam.Position) - 6) / 10, 0, 1); var c = A(new(255, 168, 92, 255), a); float d = MathF.Min(q.Y, 7.5f); Rlgl.CheckRenderBatchLimit(4); Vtx(p - side * 4.4f, 0, 0, c); Vtx(p - side * 4.4f - Vector3.UnitY * d, 0, 1, c); Vtx(p + side * 4.4f - Vector3.UnitY * d, 1, 1, c); Vtx(p + side * 4.4f, 1, 0, c); } });
    }
}
