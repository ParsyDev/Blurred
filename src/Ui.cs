using System.Numerics;
using Raylib_cs;
using static Raylib_cs.Raylib;
namespace Blurred;

/// <summary>Dark and quiet: straight charcoal panels, heavy upright headings, narrow plain text and a single accent colour. Only the race place keeps its slant and its gold.</summary>
static unsafe class Ui
{
    public static Font Font, Fat; static Shader fill, dots, stage, card; public static float U = 1, Time; public static bool OverUi, Clicked;
    public static readonly Color Ink = new(14, 13, 20, 255), Panel = new(14, 13, 20, 235), Paper = new(255, 255, 255, 255), Red = new(255, 74, 88, 255), Soft = new(150, 156, 174, 255), Steel = new(158, 176, 200, 255), Slate = new(40, 43, 54, 255), Night = new(17, 18, 24, 255), GoldLo = new(244, 120, 16, 255), GoldHi = new(255, 232, 96, 255);
    public static readonly Color Accent = new(104, 208, 255, 255);
    public static Color Mix(Color a, Color b, float t) => new((byte)(a.R + (b.R - a.R) * t), (byte)(a.G + (b.G - a.G) * t), (byte)(a.B + (b.B - a.B) * t), (byte)255);
    /// <summary>The two lights of the menu studio. Each car has its own pair.</summary>
    public static Vector3 StageA = new(0.28f, 0.74f, 1f), StageB = new(0.50f, 0.34f, 1f); public static bool StageMoves; public static int StageKind;
    static readonly (Vector3 a, Vector3 b)[] lights = [(new(0.24f, 0.72f, 1f), new(0.50f, 0.32f, 1f)), (new(0.22f, 0.42f, 1f), new(1f, 0.20f, 0.30f)), (new(1f, 0.52f, 0.20f), new(0.90f, 0.20f, 0.36f)), (new(1f, 0.24f, 0.52f), new(1f, 0.58f, 0.18f)), (new(0.16f, 0.80f, 0.80f), new(0.26f, 0.38f, 1f)), (new(0.62f, 0.32f, 1f), new(1f, 0.26f, 0.56f)), (new(1f, 0.30f, 0.12f), new(1f, 0.66f, 0.16f)), (new(1f, 0.70f, 0.14f), new(1f, 0.40f, 0.12f)), (new(1f, 0.28f, 0.30f), new(0.26f, 0.50f, 1f))];
    public static Color Tone(Vector3 v) => new((byte)(v.X * 255), (byte)(v.Y * 255), (byte)(v.Z * 255), (byte)255);
    static void U2(Shader s, string n, Vector2 v) => SetShaderValue(s, GetShaderLocation(s, n), v, ShaderUniformDataType.Vec2);
    static void U3(Shader s, string n, Vector3 v) => SetShaderValue(s, GetShaderLocation(s, n), v, ShaderUniformDataType.Vec3);
    static void U1(Shader s, string n, float v) => SetShaderValue(s, GetShaderLocation(s, n), v, ShaderUniformDataType.Float);
    /// <summary>Dark glass with a coloured rim, the basic shape of this UI. lit makes it glow, solid fills it with the colour.</summary>
    public static void Card(float x, float y, float w, float h, Color c, float lit = 0, float solid = 0, float round = 3)
    {
        float pad = lit > 0.01f ? 28 : 2, H = GetScreenHeight(); BeginShaderMode(card); U2(card, "mid", new((x + w / 2) * U, H - (y + h / 2) * U)); U2(card, "dim", new Vector2(w, h) / 2 * U); U3(card, "tint", new Vector3(c.R, c.G, c.B) / 255); U1(card, "lit", lit); U1(card, "solid", solid); U1(card, "k", U); U1(card, "round", MathF.Min(round, h / 2) * U); U1(card, "fade", c.A / 255f);
        DrawRectangleRec(new((x - pad) * U, (y - pad) * U, (w + 2 * pad) * U, (h + 2 * pad) * U), Color.White); EndShaderMode(); if (solid > 0.5f) Plates.Add(new Vector4(x + w / 2, y + h / 2, w / 2, h / 2) * U);
    }
    /// <summary>Straight panel.</summary>
    public static void Skew(float x, float y, float w, float h, Color c, float _ = 0) => Rect(x, y, w, h, c);
    /// <summary>A picture in a plain panel, left and right swapped like in a real mirror.</summary>
    public static void Glass(Texture2D t, float x, float y, float w, float h, float k)
    {
        k = 0; float d = h * k / 2, o = d / w; Vector2 a = new Vector2(x + d, y) * U, b = new Vector2(x - d, y + h) * U, e = new Vector2(x + w - d, y + h) * U, f = new Vector2(x + w + d, y) * U; Rlgl.DrawRenderBatchActive(); Rlgl.SetTexture(t.Id); Rlgl.Begin(DrawMode.Quads); Rlgl.Color4ub(255, 255, 255, 255);
        float L(float u) => 1 - (u + 0.03f) / 1.06f; Rlgl.TexCoord2f(L(o), 1); Rlgl.Vertex2f(a.X, a.Y); Rlgl.TexCoord2f(L(-o), 0); Rlgl.Vertex2f(b.X, b.Y); Rlgl.TexCoord2f(L(1 - o), 0); Rlgl.Vertex2f(e.X, e.Y); Rlgl.TexCoord2f(L(1 + o), 1); Rlgl.Vertex2f(f.X, f.Y); Rlgl.End(); Rlgl.SetTexture(0);
    }
    public static bool Zone(float x, float y, float w, float h) { bool o = Over(x, y, w, h); OverUi |= o; return o; }
    /// <summary>Flat heavy text. y is the vertical centre.</summary>
    public static void Lean(string s, float x, float y, float z, Color c, int align = 0)
    {
        var m = MeasureTextEx(Fat, s, z * U, 0); float px = x * U - m.X * Wide * (align == 0 ? 0 : align == 1 ? 0.5f : 1); Rlgl.PushMatrix(); Rlgl.Translatef(px, y * U, 0); float* k = stackalloc float[16] { Wide, 0, 0, 0, 0, 1, 0, 0, 0, 0, 1, 0, 0, 0, 0, 1 }; Rlgl.MultMatrixf(k); DrawTextEx(Fat, s, new(0, -m.Y / 2), z * U, 0, c); Rlgl.PopMatrix();
    }
    /// <summary>A column of choices. The active one is filled white. Returns the chosen line.</summary>
    public static int TypeMenu(string id, string[] items, ref int sel, float x, float y, float small, float large)
    {
        int hit = -1; if (IsKeyPressed(KeyboardKey.Down)) sel = (sel + 1) % items.Length; if (IsKeyPressed(KeyboardKey.Up)) sel = (sel + items.Length - 1) % items.Length; if (IsKeyPressed(KeyboardKey.Enter)) hit = sel; for (int i = 0; i < items.Length; i++)
        {
            string key = id + i; hover.TryGetValue(key, out float a); a += ((i == sel ? 1 : 0) - a) * (1 - MathF.Exp(-18 * GetFrameTime())); hover[key] = a; float h = large * 1.3f, w = 380;
            if (Zone(x, y, w, h)) { sel = i; if (Clicked) hit = i; }
            Card(x, y, w, h, Accent, a * 0.8f, a);
            Lean(items[i], x + 20 + 8 * a, y + h / 2, small, Mix(Paper, Ink, a)); y += h + 6;
        }
        return hit;
    }
    public static float SW => GetScreenWidth() / U; public static float SH => GetScreenHeight() / U; public static Vector2 Mouse => GetMousePosition() / U;
    const float Wide = 1.14f, Narrow = 0.87f; static readonly Dictionary<string, RenderTexture2D> words = new(); static readonly Dictionary<string, float> hover = new();

    public static void Load()
    {
        string dir = Environment.GetFolderPath(Environment.SpecialFolder.Fonts); var ch = Enumerable.Range(32, 224).ToArray();
        Font L(string n, int z) { var f = Path.Combine(dir, n); var r = File.Exists(f) ? LoadFontEx(f, z, ch, ch.Length) : GetFontDefault(); GenTextureMipmaps(ref r.Texture); SetTextureFilter(r.Texture, TextureFilter.Trilinear); return r; }
        Font = L("bahnschrift.ttf", 64); Fat = L("ariblk.ttf", 160); fill = LoadShaderFromMemory(null!, Shaders.TextFill); dots = LoadShaderFromMemory(null!, Shaders.WordDots); stage = LoadShaderFromMemory(null!, Shaders.Stage); card = LoadShaderFromMemory(null!, Shaders.Card);
        var huge = LoadFontEx(Path.Combine(dir, "ariblk.ttf"), 480, "SOLHTJINBUDYRE".Select(c => (int)c).ToArray(), 14); if (huge.Texture.Id == 0 || huge.Texture.Id == GetFontDefault().Texture.Id) huge = Fat; SetTextureFilter(huge.Texture, TextureFilter.Bilinear);
        foreach (var w in new[] { "SOLO", "HOST", "JOIN", "BUILD", "LOBBY", "BLURRED" })
        {
            var m = MeasureTextEx(huge, w, 480, 0); int tw = (int)m.X + 24; var full = LoadRenderTexture(tw, 400); var at = new Vector2(12, 200 - m.Y / 2);
            BeginTextureMode(full); ClearBackground(new Color(255, 255, 255, 0)); DrawTextEx(huge, w, at, 480, 0, Color.White); EndTextureMode();
            SetTextureFilter(full.Texture, TextureFilter.Bilinear); words[w] = full;
        }
    }
    public static bool Ok => new[] { fill, dots, stage, card }.All(s => s.Id != 0 && s.Id != Rlgl.GetShaderIdDefault());
    public static float W(string s, float z) => MeasureTextEx(Font, s, z * U, 0).X / U * Narrow;
    /// <summary>Narrow plain text. y is the top edge.</summary>
    public static void T(string s, float x, float y, float z, Color c, int align = 0)
    {
        Rlgl.PushMatrix(); Rlgl.Translatef(MathF.Round(x * U - (align == 0 ? 0 : W(s, z) * U * (align == 1 ? 0.5f : 1))), MathF.Round(y * U), 0); Rlgl.Scalef(Narrow, 1, 1); DrawTextEx(Font, s, default, z * U, 0, c); Rlgl.PopMatrix();
    }
    /// <summary>Narrow text straight over the world: no panel, only a soft shadow.</summary>
    public static void Over(string s, float x, float y, float z, Color c, int align = 0)
    {
        byte a = (byte)(c.A * 0.42f); T(s, x + 1.6f, y + 1.6f, z, new(0, 0, 0, (int)a), align); T(s, x - 0.8f, y + 0.8f, z, new(0, 0, 0, (int)a), align); T(s, x, y, z, c, align);
    }
    /// <summary>A soft dark patch that keeps the text over it readable.</summary>
    public static void Shade(float x, float y, float r, float a) => DrawCircleGradient(new Vector2(x, y) * U, r * U, new Color(8, 9, 13, (int)(255 * a)), new Color(8, 9, 13, 0));
    static Vector2 Dir(float deg) => new(MathF.Cos(deg * MathF.PI / 180), MathF.Sin(deg * MathF.PI / 180));
    /// <summary>The speedometer: fine ticks, a needle and the number. The part only nitro reaches is accent coloured.</summary>
    public static void Speedo(float cx, float cy, float r, float kmh, float cruise, bool boost, float pace = 1)
    {
        float max = pace < 1.1f ? 300 : pace < 1.5f ? 400 : 500; var o = new Vector2(cx, cy) * U; float A(float v) => 150 + 240 * Math.Clamp(v / max, 0, 1);
        for (int i = 0; i <= 30; i++)
        {
            float v = max * i / 30; bool big = i % 6 == 0, mid = i % 3 == 0; var d = Dir(A(v)); var c = v > cruise ? Accent : Paper; float len = big ? 15 : mid ? 11 : 6; DrawLineEx(o + d * (r - len) * U, o + d * r * U, (big ? 2.6f : 1.6f) * U, big || mid ? c : Blend(c, 0.65f));
            if (big) { var p = new Vector2(cx, cy) + d * (r - 29); Over($"{v:0}", p.X, p.Y - 9, 18, c, 1); }
        }
        var n = Dir(A(kmh)); DrawLineEx(o - n * 10 * U, o + n * (r - 44) * U, 3.4f * U, boost ? Accent : Paper); DrawCircleV(o, 7 * U, Night); DrawCircleV(o, 4 * U, boost ? Accent : Paper);
        Over($"{kmh:0}", cx, cy + 26, 52, boost ? Accent : Paper, 1); Over("KM/H", cx, cy + 75, 15, Soft, 1);
    }
    /// <summary>A round pane of dark glass, a little lighter towards its rim, like the item tiles.</summary>
    static void Pane(Vector2 o, float r, Color c, float tint) { DrawCircleV(o, r * U, new Color(10, 12, 18, 125)); DrawCircleGradient(o, r * U, Blend(c, 0), Blend(c, tint)); }
    /// <summary>A glowing arc: a bright thin line with soft light around it. r is the middle of the line.</summary>
    static void Neon(Vector2 o, float r, float w, float a0, float a1, Color c, float glow = 1)
    {
        if (a1 - a0 < 0.5f) return; for (int k = 7; k > 0; k--) { float s = w / 2 + k * 1.3f; DrawRing(o, MathF.Max(0, r - s) * U, (r + s) * U, a0, a1, 64, Blend(c, Math.Clamp(0.055f * glow, 0, 1))); }
        DrawRing(o, (r - w / 2) * U, (r + w / 2) * U, a0, a1, 64, c); DrawRing(o, (r - w * 0.18f) * U, (r + w * 0.18f) * U, a0, a1, 64, Mix(c, Color.White, 0.65f));
    }
    /// <summary>A small ring gauge with its value inside.</summary>
    public static void Gauge(float cx, float cy, float r, float f, string val, string cap, Color c, float wide = 4)
    {
        var o = new Vector2(cx, cy) * U; f = Math.Clamp(f, 0, 1); Pane(o, r, c, 0.10f); DrawRing(o, (r - 3) * U, (r - 1.5f) * U, 150, 390, 64, Blend(c, 0.28f)); Neon(o, r - 2.5f, wide * 0.8f, 150, 150 + 240 * f, c, wide > 5 ? 1.5f : 1); Over(val, cx, cy - 11, 23, c, 1); Over(cap, cx, cy + r - 11, 14, Paper, 1);
    }
    /// <summary>Small caption in capitals.</summary>
    public static void Cap(string s, float x, float y, Color c, int align = 0, float z = 16) => T(s.ToUpperInvariant(), x, y, z, c, align);
    public static Color Blend(Color c, float a) { c.A = (byte)(255 * a); return c; }
    public static float FatW(string s, float z) => MeasureTextEx(Fat, s, z * U, 0).X / U * Wide;

    /// <summary>Flat extra-wide heading. y is the vertical centre.</summary>
    public static void Head(string s, float x, float y, float z, Color c, int align = 0)
    {
        var m = MeasureTextEx(Fat, s, z * U, 0); float px = x * U - m.X * Wide * (align == 0 ? 0 : align == 1 ? 0.5f : 1); Rlgl.PushMatrix(); Rlgl.Translatef(px, y * U, 0); Rlgl.Scalef(Wide, 1, 1); DrawTextEx(Fat, s, new(0, -m.Y / 2), z * U, 0, c); Rlgl.PopMatrix();
    }
    /// <summary>Kart-style text over the world: slanted, dark outline, colour gradient.</summary>
    public static void Big(string s, float x, float y, float z, Color hi, Color lo, int align = 0, float slant = 0, float alpha = 1)
    {
        var m = MeasureTextEx(Fat, s, z * U, 0); float px = x * U - Wide * (align == 0 ? 0 : align == 1 ? m.X / 2 : m.X), o = MathF.Max(1.2f, z * U * 0.06f); byte al = (byte)(alpha * 255);
        Rlgl.PushMatrix(); Rlgl.Translatef(px, y * U, 0); float* k = stackalloc float[16] { Wide, 0, 0, 0, -slant, 1, 0, 0, 0, 0, 1, 0, 0, 0, 0, 1 }; Rlgl.MultMatrixf(k); var at = new Vector2(0, -m.Y / 2);
        for (int i = 0; i < 12; i++) { float a = i * MathF.Tau / 12; DrawTextEx(Fat, s, at + new Vector2(MathF.Cos(a), MathF.Sin(a) + 0.5f) * o, z * U, 0, new Color((byte)10, (byte)12, (byte)18, (byte)(al / 14))); }
        DrawTextEx(Fat, s, at, z * U, 0, new Color(hi.R, hi.G, hi.B, al)); Rlgl.PopMatrix();
    }
    /// <summary>Starts the print look for large letters: one colour on top, dots of the second one growing towards the bottom.</summary>
    static void Dots(Color hi, Color lo, float y, float high)
    {
        BeginShaderMode(fill); void V3(string n, Color c) => SetShaderValue(fill, GetShaderLocation(fill, n), new Vector3(c.R, c.G, c.B) / 255, ShaderUniformDataType.Vec3); V3("top", hi); V3("bot", lo);
        float cy = GetScreenHeight() - y * U; SetShaderValue(fill, GetShaderLocation(fill, "span"), new Vector2(cy - high * 0.34f, cy + high * 0.34f), ShaderUniformDataType.Vec2);
    }
    /// <summary>A tilted tag that slaps onto the screen.</summary>
    public static void Sticker(string s, float x, float y, float z, Color bg, float age, float left, float tilt = 0)
    {
        float k = 1 + 0.9f * MathF.Exp(-13 * age) + 0.06f * MathF.Exp(-4 * age) * MathF.Sin(age * 26); byte a = (byte)(Math.Clamp(left * 6, 0, 1) * 255); float w = FatW(s, z) * U + z * U * 0.9f, h = z * U * 1.12f;
        Rlgl.PushMatrix(); Rlgl.Translatef(x * U, y * U, 0); Rlgl.Rotatef(tilt * (1 + 1.4f * MathF.Exp(-9 * age)), 0, 0, 1); Rlgl.Scalef(k, k, 1);
        DrawRectangleRec(new(-w / 2, -h / 2, w, h), new Color(Night.R, Night.G, Night.B, (byte)(a * 0.92f))); DrawRectangleRec(new(-w / 2, -h / 2, z * U * 0.14f, h), new Color(bg.R, bg.G, bg.B, a));
        var m = MeasureTextEx(Fat, s, z * U, 0); Rlgl.Scalef(Wide, 1, 1); Dots(Paper, bg, y, m.Y * k); DrawTextEx(Fat, s, new(-m.X / 2 + z * U * 0.05f, -m.Y / 2), z * U, 0, new Color((byte)255, (byte)255, (byte)255, a)); EndShaderMode(); Rlgl.PopMatrix();
    }
    /// <summary>Bright plates drawn in this frame, in pixels: middle and half size. A negative last number means a disc.</summary>
    public static readonly List<Vector4> Plates = new();
    static void Mark(float x, float y, float w, float h, Color c) { if (c.A > 120 && Math.Max(c.R, Math.Max(c.G, c.B)) > 130 && w > 18 && h > 16) Plates.Add(new Vector4(x + w / 2, y + h / 2, w / 2, h / 2) * U); }
    public static void Rect(float x, float y, float w, float h, Color c) { Mark(x, y, w, h, c); DrawRectangleRec(new(x * U, y * U, w * U, h * U), c); }
    public static void Frame(float x, float y, float w, float h, float t, Color c) => DrawRectangleLinesEx(new(x * U, y * U, w * U, h * U), t * U, c);
    static void RR(float x, float y, float w, float h, float r, Color c) { Mark(x, y, w, h, c); DrawRectangleRounded(new(x * U, y * U, w * U, h * U), Math.Clamp(2 * r / MathF.Min(w, h), 0, 1), 10, c); }
    public static bool Over(float x, float y, float w, float h) { var m = Mouse; return m.X >= x && m.X < x + w && m.Y >= y && m.Y < y + h; }
    public static void Box(float x, float y, float w, float h, float _ = 0) { Card(x, y, w, h, Accent); OverUi |= Over(x, y, w, h); }
    /// <summary>style 0 normal, 1 main action (accent), 2 leave or cancel.</summary>
    public static void Row(float x, float y, float w, float h, Color tick, bool mine) { Skew(x, y, w, h, mine ? Paper : Panel); Skew(x + w, y, 5, h, tick); }
    public static bool Button(string s, float x, float y, float w, float h, bool on = true, int style = 0)
    {
        bool o = on && Over(x, y, w, h); OverUi |= Over(x, y, w, h); bool hit = o && Clicked; string id = s + (int)x + (int)y; hover.TryGetValue(id, out float a); a += ((o ? 1 : 0) - a) * (1 - MathF.Exp(-20 * GetFrameTime())); hover[id] = a; 
        Color bg = !on ? new(30, 32, 40, 255) : style == 1 ? Mix(Accent, Paper, a) : style == 2 ? Mix(Slate, Red, a) : Mix(Slate, Paper, a), fg = !on ? new(96, 100, 116, 255) : style == 1 ? Ink : style == 2 ? Paper : Mix(Paper, Ink, a);
        if (style == 1 && on) Card(x, y, w, h, bg, 0.7f + 0.3f * a, 1); else Card(x, y, w, h, style == 2 ? Mix(Steel, Red, a) : on ? Mix(Steel, Accent, a) : Slate, on ? a : 0); if (style != 1) fg = on ? Paper : new(96, 100, 116, 255); float z = MathF.Min(h * 0.58f, 30); s = s.ToUpperInvariant(); if (style == 1) { z = MathF.Min(h * 0.42f, 28); while (FatW(s, z) > w - 24 && z > 7) z -= 0.5f; Lean(s, x + w / 2, y + h / 2, z, fg, 1); } else { while (W(s, z) > w - 14 && z > 7) z -= 0.5f; T(s, x + w / 2, y + h / 2 - z * 0.5f, z, fg, 1); } return hit;
    }
    public static void Bar(float x, float y, float w, float h, float f, Color c)
    {
        f = Math.Clamp(f, 0, 1); Skew(x - 2, y - 2, w + 4, h + 4, new(14, 13, 20, 200), 0.3f); if (f > 0) Skew(x, y, w * f, h, c, 0.3f);
    }
    public static float Tag(string label, string val, float x, float y, float h, Color bg)
    { float lw = FatW(label, h * 0.42f) + 24, vw = FatW(val, h * 0.72f) + 26; Skew(x, y, lw + vw, h, Panel); Lean(label, x + 12, y + h / 2, h * 0.42f, Soft); Lean(val, x + lw + 5, y + h / 2, h * 0.72f, bg); return lw + vw; }
    public static void Key(string k, float x, float y) { float w = KeyW(k); Card(x, y, w, 22, Steel, 0.25f); T(k, x + w / 2, y + 3.5f, 15, Paper, 1); }
    public static float KeyW(string k) => MathF.Max(24, W(k, 15) + 14);

    /// <summary>Menu backdrop: charcoal with one huge dotted word behind the car.</summary>
    public static void Wall(string lit, float age, float left = 48)
    {
        float sw = GetScreenWidth(), sh = GetScreenHeight(), e = 1 - MathF.Exp(-10 * age); var (wa, wb) = lights[StageKind]; float go = 1 - MathF.Exp(-5 * GetFrameTime()); StageMoves = Vector3.Distance(StageA, wa) + Vector3.Distance(StageB, wb) > 0.01f; StageA += (wa - StageA) * go; StageB += (wb - StageB) * go;
        ClearBackground(Night); BeginShaderMode(stage); U2(stage, "size", new(sw, sh)); U1(stage, "time", Time); U3(stage, "a", StageA); U3(stage, "b", StageB); DrawRectangle(0, 0, (int)sw, (int)sh, Color.White); EndShaderMode();
        var l = words[lit].Texture; float lw = sw - (48 + left) * U, lh = MathF.Min(lw * l.Height / l.Width, sh * 0.62f); // letters may be stretched a little wider, never taller
        BeginShaderMode(dots); SetShaderValue(dots, GetShaderLocation(dots, "cell"), MathF.Max(4, MathF.Round(6 * U)), ShaderUniformDataType.Float); SetShaderValue(dots, GetShaderLocation(dots, "hole"), 0.62f, ShaderUniformDataType.Float); U3(dots, "a", StageA); U3(dots, "b", StageB);
        DrawTexturePro(l, new(0, 0, l.Width, -l.Height), new(left * U + (1 - e) * 60 * U, sh * 0.305f - lh / 2, lw, lh), default, 0, new Color(206, 213, 230, (int)(235 * e))); EndShaderMode();
    }
    /// <summary>A large tile with a small line above a heavy title. The chosen one glows in its colour.</summary>
    public static bool Tile(string id, string over, string title, float x, float y, float w, float h, Color c, bool sel, out bool hot)
    {
        hot = Zone(x, y, w, h); hover.TryGetValue(id, out float a); a += ((sel ? 1 : 0) - a) * (1 - MathF.Exp(-16 * GetFrameTime())); hover[id] = a;
        y -= 4 * a; Card(x, y, w, h, c, hot && !sel ? 0.25f : a * 0.8f, a);
        float z = 27; while (FatW(title, z) > w - 36) z -= 0.5f; Cap(over, x + 18, y + h - 64, Mix(Mix(Soft, c, 0.35f), Ink, a), 0, 17); Lean(title, x + 18, y + h - 29, z, Mix(Paper, Ink, a)); return hot && Clicked;
    }
    /// <summary>A setting as a tile: caption, large value, arrows in the corner.</summary>
    public static void Choice(string cap, string val, float x, float y, float w, float h, Action<int>? go, string less = "<", string more = ">")
    {
        Zone(x, y, w, h); Card(x, y, w, h, Steel); Cap(cap, x + 18, y + h - 64, Soft, 0, 17); float z = 27; while (FatW(val, z) > w - 36) z -= 0.5f; Lean(val, x + 18, y + h - 29, z, Paper); if (go == null) return; if (Button(less, x + w - 86, y + 12, 34, 30)) go(-1); if (Button(more, x + w - 46, y + 12, 34, 30)) go(1);
    }
    /// <summary>Says how far a map is: finished, still being worked on, or made by a player.</summary>
    public static void MapTag(string name, float x, float y)
    {
        var (s, c) = Store.Finished(name) ? ("FINISHED", new Color(110, 232, 160, 255)) : Store.BuiltIn(name) ? ("IN PROGRESS", new Color(255, 196, 104, 255)) : ("OWN MAP", new Color(172, 178, 198, 255));
        float w = W(s, 15) + 30; Rect(x, y, w, 22, Blend(c, 0.14f)); DrawCircleV(new Vector2(x + 11, y + 11) * U, 3.5f * U, c); T(s, x + 21, y + 3, 15, c);
    }
    /// <summary>The outline of the current map as a thin line.</summary>
    public static void MiniTrack(float x, float y, float w, float h, Color c, float thick = 2.5f)
    {
        var (lo, hi) = (Track.Cur.Min, Track.Cur.Max); var s = hi - lo; float k = MathF.Min(w / s.X, h / s.Y); int n = Track.Count, st = Math.Max(1, n / 120); Vector2 M(int i) => (new Vector2(x + w / 2, y + h / 2) + (Track.P[i] - (lo + hi) / 2) * k) * U; for (int i = 0; i < n; i += st) { var p = M(i); DrawLineEx(p, M(Math.Min(i + st, n) % n), thick * U, c); DrawCircleV(p, thick * U / 2, c); }
    }
    public static void UltSign(int kind, float cx, float cy, float r, Color c) => Sign(kind, new Vector2(cx, cy) * U, r * U, c);
    /// <summary>The white item symbols, drawn once at start-up.</summary>
    public static readonly Texture2D[] Icons = new Texture2D[12];
    public static void Icon(Item it, float cx, float cy, float s, float fade = 1)
    {
        var t = Icons[(int)it]; if (t.Id == 0) return; float w = s * 1.1f * U; DrawTexturePro(t, new(0, 0, t.Width, t.Height), new(cx * U - w / 2, cy * U - w / 2, w, w), default, 0, new Color((byte)255, (byte)255, (byte)255, (byte)(255 * fade)));
    }
    /// <summary>A pane of coloured glass, the same as behind the cars.</summary>
    public static void Glass(float cx, float cy, float s, Color c, float fade = 1) { var t = Render.Tile; float w = s / 0.75f * U; var r = new Rectangle(cx * U - w / 2, cy * U - w / 2, w, w); DrawRectangleRounded(new((cx - s / 2 + 1) * U, (cy - s / 2 + 1) * U, (s - 2) * U, (s - 2) * U), 0.29f, 8, new Color(10, 12, 18, (int)(105 * fade))); DrawTexturePro(t, new(0, 0, t.Width, t.Height), r, default, 0, new Color(c.R, c.G, c.B, (byte)(235 * fade))); }
    /// <summary>The round ultimate badge: a ring that fills up with the percentage inside, and the ability's sign lit up once it is ready.</summary>
    public static void UltIcon(int kind, float cx, float cy, float r, float f, bool on, string key)
    {
        bool rdy = f >= 1 && !on, lit = rdy || on; float q = 0.5f + 0.5f * MathF.Sin(Time * 5); if (rdy) r *= 1.05f + 0.02f * q; var o = new Vector2(cx, cy) * U; var c = on ? Mix(Accent, Paper, 0.5f) : Accent;
        Pane(o, r, c, lit ? 0.42f + 0.12f * q : 0.10f); DrawRing(o, (r - 3) * U, (r - 1.5f) * U, 0, 360, 72, Blend(c, 0.28f)); Neon(o, r - 2.5f, lit ? 4.5f : 4, -90, -90 + 360 * Math.Clamp(f, 0, 1), c, lit ? 1.5f + 0.7f * q : 1);
        if (lit) for (int k = 0; k < 8; k++) { var d = Dir(k * 45) * 2.2f * U; Sign(kind, o + d, r * 0.56f * U, Blend(c, 0.10f)); } Sign(kind, o, r * 0.56f * U, lit ? Color.White : Blend(Paper, 0.55f)); Over(rdy ? key : on ? "" : (int)(f * 100) + "%", cx, cy + r + 4, rdy ? 17 : 14, Paper, 1);
    }
    /// <summary>The taxi's second badge: a yellow ring that fills while nothing is hit. Full, it glows and the nitro comes back by itself.</summary>
    public static void CleanIcon(float cx, float cy, float r, float f)
    {
        bool on = f >= 1; float q = 0.5f + 0.5f * MathF.Sin(Time * 6); var c = new Color(255, 196, 48, 255); var o = new Vector2(cx, cy) * U; if (on) r *= 1.03f + 0.02f * q; Pane(o, r, c, on ? 0.36f + 0.14f * q : 0.08f); DrawRing(o, (r - 3) * U, (r - 1.5f) * U, 0, 360, 72, Blend(c, 0.28f)); if (f > 0.01f) Neon(o, r - 2.5f, on ? 4.5f : 4, -90, -90 + 360 * Math.Clamp(f, 0, 1), c, on ? 1.5f + 0.7f * q : 1); Icon(Item.Nitro, cx, cy, r * 1.15f, on ? 1 : 0.5f);
    }
    /// <summary>The sign of each car's ultimate. 0: snowflake, 1: police barrier, 2: charging forward, 3: car body up on springs, 4: grappling hook, 5: streams of air, 6: a flame over two tyre tracks, 7: taxi sign, 8: siren.</summary>
    static void Sign(int kind, Vector2 o, float r, Color c)
    {
        if (kind == 1)
        {
            foreach (int s in new[] { -1, 1 }) { DrawRectangleV(o + new Vector2(s * 0.72f - 0.07f, -0.5f) * r, new Vector2(0.14f, 1.4f) * r, c); DrawCircleV(o + new Vector2(s * 0.72f, -0.72f) * r, 0.17f * r, c); }
            foreach (float y in new[] { -0.34f, 0.18f }) for (int k = 0; k < 5; k++) { float x = -1 + k * 0.4f; Vector2 P(float a, float b) => o + new Vector2(a, b) * r; var q = c; if (k % 2 == 1) q.A = (byte)(c.A * 0.45f); DrawRectangleV(P(x, y), new Vector2(0.4f, 0.36f) * r, q); } return;
        }
        if (kind == 4)
        {   // three claws flying up to the right, the rope behind them
            float w4 = MathF.Max(2, r * 0.18f), h = MathF.Sqrt(0.5f); Vector2 P(float a, float b) => o + new Vector2(a * h - b * h, -a * h - b * h) * r; void L(Vector2 a, Vector2 b) { DrawLineEx(a, b, w4, c); DrawCircleV(a, w4 / 2, c); DrawCircleV(b, w4 / 2, c); }
            L(P(-0.35f, 0), P(0.98f, 0)); foreach (int s in new[] { -1, 1 }) { L(P(0.98f, 0), P(0.80f, s * 0.48f)); L(P(0.80f, s * 0.48f), P(0.36f, s * 0.68f)); L(P(0.36f, s * 0.68f), P(0.42f, s * 0.40f)); }
            for (int k = 0; k < 8; k++) { float x0 = -0.35f - k * 0.09f, x1 = x0 - 0.09f; L(P(x0, 0.13f * MathF.Sin(k * 0.79f)), P(x1, 0.13f * MathF.Sin((k + 1) * 0.79f))); } return;
        }
        if (kind == 5)
        {
            float w5 = MathF.Max(2, r * 0.19f); Vector2 P(float a, float b) => o + new Vector2(a, b) * r; foreach (var (x0, x1, y) in new[] { (-0.95f, 0.30f, -0.52f), (-0.60f, 0.92f, 0f), (-0.95f, 0.30f, 0.52f) }) { DrawLineEx(P(x0, y), P(x1, y), w5, c); DrawCircleV(P(x0, y), w5 / 2, c); DrawCircleV(P(x1, y), w5 / 2, c); }
            foreach (int s in new[] { -1, 1 }) { DrawLineEx(P(0.92f, 0), P(0.56f, s * 0.34f), w5, c); DrawCircleV(P(0.56f, s * 0.34f), w5 / 2, c); } return;
        }
        if (kind == 3)
        {
            float w3 = MathF.Max(1.5f, r * 0.13f); Vector2 P(float a, float b) => o + new Vector2(a, b) * r; DrawRectangleRounded(new(P(-0.95f, -0.72f), new Vector2(1.9f, 0.40f) * r), 0.5f, 6, c); DrawRectangleRounded(new(P(-0.45f, -1.02f), new Vector2(0.85f, 0.42f) * r), 0.6f, 6, c);
            foreach (int s in new[] { -1, 1 }) { for (int k = 0; k < 5; k++) DrawLineEx(P(s * 0.58f + (k % 2 == 0 ? -0.2f : 0.2f), -0.28f + k * 0.17f), P(s * 0.58f + (k % 2 == 0 ? 0.2f : -0.2f), -0.28f + (k + 1) * 0.17f), w3, c); DrawCircleV(P(s * 0.58f, 0.78f), 0.24f * r, c); } return;
        }
        if (kind == 6)
        {   // a flame, drawn as a fan around its belly, with a small one cut out of it
            void Tongue(float s, float dy, Color q) { Vector2 P(float a, float b) => o + new Vector2(a * s, b * s + dy) * r; var l = new List<Vector2>(); void Arc(Vector2 a, Vector2 b, Vector2 c2, Vector2 d) { for (int k = 0; k < 12; k++) { float t = k / 12f, u = 1 - t; l.Add(a * u * u * u + b * 3 * u * u * t + c2 * 3 * u * t * t + d * t * t * t); } } Arc(P(0.10f, -1.05f), P(0.20f, -0.50f), P(0.74f, -0.30f), P(0.70f, 0.28f)); Arc(P(0.70f, 0.28f), P(0.66f, 0.72f), P(0.34f, 0.95f), P(0, 0.95f)); Arc(P(0, 0.95f), P(-0.40f, 0.95f), P(-0.72f, 0.66f), P(-0.70f, 0.22f)); Arc(P(-0.70f, 0.22f), P(-0.68f, -0.08f), P(-0.50f, -0.24f), P(-0.40f, -0.46f)); Arc(P(-0.40f, -0.46f), P(-0.32f, -0.20f), P(-0.22f, -0.12f), P(-0.10f, -0.10f)); Arc(P(-0.10f, -0.10f), P(0.02f, -0.40f), P(-0.04f, -0.75f), P(0.10f, -1.05f)); var mid = P(0, 0.35f); for (int k = 0; k < l.Count; k++) DrawTriangle(mid, l[(k + 1) % l.Count], l[k], q); }
            Tongue(1, 0, c); return;
        }
        if (kind == 7)
        {   // a roof sign: a plate with cut corners, a row of checks left open in it, on two feet
            Vector2 P(float a, float b) => o + new Vector2(a, b) * r; void Four(Vector2 a, Vector2 b, Vector2 c1, Vector2 d) { DrawTriangle(a, d, c1, c); DrawTriangle(a, c1, b, c); } Four(P(-0.72f, -0.66f), P(0.72f, -0.66f), P(0.92f, -0.24f), P(-0.92f, -0.24f)); DrawRectangleV(P(-0.92f, 0.30f), new Vector2(1.84f, 0.20f) * r, c);
            for (int y = 0; y < 2; y++) for (int k = 0; k < 7; k++) if ((k + y) % 2 == 0) { float x = -0.92f + k * 1.84f / 7; DrawRectangleV(P(x, -0.24f + y * 0.27f), new Vector2(1.84f / 7, 0.27f) * r, c); } foreach (int s in new[] { -1, 1 }) DrawRectangleV(P(s * 0.52f - 0.11f, 0.50f), new Vector2(0.22f, 0.24f) * r, c); return;
        }
        if (kind == 8)
        {   // a siren lamp with its rays
            Vector2 P(float a, float b) => o + new Vector2(a, b) * r; DrawCircleSector(P(0, 0.26f), 0.50f * r, 180, 360, 24, c); DrawRectangleV(P(-0.50f, 0.24f), new Vector2(1.0f, 0.24f) * r, c); DrawRectangleRounded(new(P(-0.74f, 0.58f), new Vector2(1.48f, 0.26f) * r), 0.5f, 6, c);
            float w8 = MathF.Max(1.5f, r * 0.15f); foreach (float a in new[] { -160f, -125f, -90f, -55f, -20f }) { float q = a * MathF.PI / 180; var d = new Vector2(MathF.Cos(q), MathF.Sin(q)); var s0 = P(0, 0.22f) + d * 0.72f * r; var s1 = P(0, 0.22f) + d * 1.12f * r; DrawLineEx(s0, s1, w8, c); DrawCircleV(s0, w8 / 2, c); DrawCircleV(s1, w8 / 2, c); } return;
        }
        if (kind == 2) { float w2 = MathF.Max(2, r * 0.30f); for (int k = 0; k < 2; k++) foreach (int s in new[] { -1, 1 }) { var tip = o + new Vector2(-0.02f + k * 0.72f, 0) * r; DrawLineEx(tip + new Vector2(-0.58f, s * 0.66f) * r, tip, w2, c); DrawCircleV(tip, w2 / 2, c); } return; }
        float w = MathF.Max(1.5f, r * 0.13f); for (int k = 0; k < 6; k++) { float a = k * MathF.PI / 3 + MathF.PI / 2; Vector2 D(float t) => new(MathF.Cos(t), MathF.Sin(t)); DrawLineEx(o, o + D(a) * r, w, c); foreach (int s in new[] { -1, 1 }) { DrawLineEx(o + D(a) * r * 0.40f, o + D(a) * r * 0.40f + D(a + s * 0.9f) * r * 0.34f, w, c); DrawLineEx(o + D(a) * r * 0.68f, o + D(a) * r * 0.68f + D(a + s * 0.9f) * r * 0.24f, w, c); } }
    }
    /// <summary>The item slot. roll > 0 spins the icons, slowing down to land on the item.</summary>
    /// <summary>A picked up box: white symbols roll past and the one you get settles in. No frame, like the symbols at the top left.</summary>
    public static void Slot(float cx, float cy, float s, float roll, Item it, float got)
    {
        if (roll > 0)
        {
            float x = roll / Drive.RollTime, f = 17 * x * x; int k = (int)f; float fr = f - k;
            for (int q = -1; q <= 1; q++) { float off = q - fr, a = Math.Clamp(1 - MathF.Abs(off) * 1.25f, 0, 1); if (a > 0) Icon((Item)((((int)it + k + q) % 12 + 12) % 12), cx, cy + off * s * 0.8f, s * (0.62f + 0.12f * a), a * 0.85f); }
        }
        else if (got is > 0 and < 1.8f) Icon(it, cx, cy, s * (0.74f + 0.16f * MathF.Exp(-9 * got)), Math.Clamp((1.8f - got) * 3, 0, 1));
    }
    public static void Place(int n, float x, float y, float z, int align = 0)
    {
        string a = n.ToString(), b = n == 1 ? "st" : n == 2 ? "nd" : n == 3 ? "rd" : "th"; var (hi, lo) = n switch { 1 => (new Color(255, 250, 150, 255), new Color(250, 168, 10, 255)), 2 => (new Color(255, 255, 255, 255), new Color(138, 158, 194, 255)), 3 => (new Color(255, 206, 150, 255), new Color(188, 92, 36, 255)), _ => (GoldHi, GoldLo) };
        float w = FatW(a, z); if (align == 1) x -= (w + FatW(b, z * 0.45f)) / 2; Big(b, x + w * 0.93f, y + z * 0.2f, z * 0.45f, new(255, 255, 240, 255), new(255, 214, 120, 255), 0, 0.2f); Big(a, x, y, z, hi, lo, 0, 0.2f);
    }
    public static string Ord(int n) => n + (n == 1 ? "st" : n == 2 ? "nd" : n == 3 ? "rd" : "th");
    public static string Clock(float t) => $"{(int)t / 60}:{t % 60:00.00}";
    public static void TextField(ref string s, ref bool edit, float x, float y, float w, Func<char, bool> ok)
    {
        bool o = Over(x, y, w, 42); OverUi |= o; if (Clicked) edit = o; Card(x, y, w, 42, edit ? Accent : Steel, edit ? 0.6f : o ? 0.3f : 0); T(s + (edit && (int)(Time * 2) % 2 == 0 ? "|" : ""), x + 14, y + 10, 23, Paper); if (!edit) return;
        for (int c; (c = GetCharPressed()) > 0;) if (ok((char)c) && s.Length < 14) s += (char)c; if ((IsKeyPressed(KeyboardKey.Backspace) || IsKeyPressedRepeat(KeyboardKey.Backspace)) && s.Length > 0) s = s[..^1]; if (IsKeyPressed(KeyboardKey.Enter)) edit = false;
    }
}
