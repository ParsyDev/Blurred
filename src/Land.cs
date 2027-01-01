using System.Numerics;
using Raylib_cs;
using static Raylib_cs.Raylib;
namespace Blurred;

/// <summary>The open country around the canyon and glacier maps: dunes and sandstone, snow and ice.</summary>
public sealed unsafe partial class Render
{
    /// <summary>Clear ice comes last, over a copy of the picture so far: what is behind it shows through, bent.</summary>
    void Glass()
    {
        if (!world.Any(p => p.Ice) && Track.Cur.Def.Props.All(p => p.Kind != PropKind.Crystal)) return; int w = pw, h = ph; Rlgl.DrawRenderBatchActive(); bindFb(ReadFb, msFbo); bindFb(DrawFb, flatFbo); blit(0, 0, w, h, 0, 0, w, h, 0x4000, 0x2600); blit(0, 0, w, h, 0, 0, w, h, 0x0100, 0x2600); bindFb(Fb, msFbo);
        var f = Vector3.Normalize(Cam.Target - Cam.Position); var r = Vector3.Normalize(Vector3.Cross(f, Cam.Up)); Set(solid, "camR", r); Set(solid, "camU", Vector3.Cross(r, f)); Set(solid, "screen", new Vector2(w, h)); SetShaderValue(solid, GetShaderLocation(solid, "behind"), 10, ShaderUniformDataType.Int); SetShaderValue(solid, GetShaderLocation(solid, "behindDep"), 9, ShaderUniformDataType.Int);
        Rlgl.ActiveTextureSlot(10); Rlgl.EnableTexture(flatCol); Rlgl.ActiveTextureSlot(9); Rlgl.EnableTexture(flatDep); Rlgl.ActiveTextureSlot(0); Set(solid, "through", 1f); DrawWorld(Cam.Position, 1500, 0, 1e9f, 1); Set(solid, "through", 0f); Rlgl.ActiveTextureSlot(10); Rlgl.DisableTexture(); Rlgl.ActiveTextureSlot(9); Rlgl.DisableTexture(); Rlgl.ActiveTextureSlot(0);
    }
    /// <summary>A fir: thin layers of hanging branches around a slim trunk.</summary>
    internal static void Fir(Builder b)
    {
        b.Lathe(default, [new(0.24f, -0.4f), new(0.17f, 1.6f), new(0.05f, 6)], 9, new Color(92, 70, 58, 210)); const int L = 11, S = 22; for (int k = 0; k < L; k++)
        {
            float t = k / (float)(L - 1), y = 0.9f + t * 5.1f, r = 1.95f * MathF.Pow(1 - t, 0.85f) + 0.16f, drop = 0.20f + 0.42f * (1 - t), turn = k * 1.9f; Vector3 O(int i) { float a = i * MathF.Tau / S + turn, q = r * ((i & 1) == 0 ? 1 : 0.66f) * (0.86f + 0.28f * Spot(i % S, k, 5)); return new(MathF.Cos(a) * q, y - drop * ((i & 1) == 0 ? 1 : 0.45f), MathF.Sin(a) * q); }
            var top = new Vector3(0, y + 0.85f - 0.25f * t, 0); byte sn = (byte)(40 + 200 * t); for (int i = 0; i < S; i++) { var (p, q) = (O(i), O(i + 1)); var m = Vector3.Normalize(Vector3.Cross(q - top, p - top)); if (m.Y < 0) m = -m; Vector3 N(Vector3 v) => Vector3.Normalize(m * 0.5f + new Vector3(v.X, 0.35f, v.Z)); var c = new Color(sn, (byte)0, (byte)0, (byte)209); foreach (bool back in new[] { false, true }) { b.Vert(top, m, c); b.Vert(back ? p : q, N(back ? p : q), c); b.Vert(back ? q : p, N(back ? q : p), c); } }
        }
    }
    /// <summary>While a road is being dragged in the map maker only the road and plain ground are built, so that it follows the mouse smoothly.</summary>
    public static bool Rough; static uint WorldKey => Track.Cur.Hash + (uint)Theme + (Rough ? 7777777u : 0);
    static bool Wild => Theme is 0 or 1;
    /// <summary>Where the sun stands. The shaders hold the same numbers.</summary>
    Vector3 Sun => Showroom ? new(0.532f, 0.660f, 0.372f) : Theme switch { 4 => new(0.548f, 0.407f, -0.731f), 0 => new(0.700f, 0.380f, 0.605f), 1 => new(0.660f, 0.330f, -0.675f), _ => new(0.532f, 0.660f, 0.372f) };
    static float Ease(float a, float b, float x) { x = Math.Clamp((x - a) / (b - a), 0, 1); return x * x * (3 - 2 * x); }
    static float Spot(int x, int y, int z) { uint h = (uint)(x * 374761393 + y * 668265263 + z * 2147483647 + 1274126177); h = (h ^ h >> 13) * 1274126177; return (h ^ h >> 16) / (float)uint.MaxValue; }
    /// <summary>Smooth noise from 0 to 1.</summary>
    static float Nz(float x, float y, float z)
    {
        int i = (int)MathF.Floor(x), j = (int)MathF.Floor(y), k = (int)MathF.Floor(z); float u = x - i, v = y - j, w = z - k; u = u * u * (3 - 2 * u); v = v * v * (3 - 2 * v); w = w * w * (3 - 2 * w);
        float L(float a, float b, float t) => a + (b - a) * t; float R(int b, int c) => L(Spot(i, j + b, k + c), Spot(i + 1, j + b, k + c), u); return L(L(R(0, 0), R(1, 0), v), L(R(0, 1), R(1, 1), v), w);
    }
    static float Nf(float x, float y, float z) => Nz(x, y, z) * 0.6f + Nz(x * 2.1f, y * 2.1f, z * 2.1f) * 0.27f + Nz(x * 4.3f, y * 4.3f, z * 4.3f) * 0.13f;

    /// <summary>Hills away from the road. d is the distance to its middle line. Close to the road and around placed objects the land stays as it is.</summary>
    static float Relief(Baked tk, Vector2 p, float d)
    {
        if (!Wild || Rough || !tk.Def.Scenery) return 0; float from = tk.Def.Half + (tk.HasWalls ? 17 : 10), a = Ease(from, from + 75, d); if (a <= 0) return 0; if (tk.HasIce) { float z = 1e9f; for (int i = 0; i < tk.P.Length; i += 4) if (tk.Icy[i]) z = MathF.Min(z, Vector2.DistanceSquared(tk.P[i], p)); a *= Ease(60, 130, MathF.Sqrt(z)); } foreach (var q in tk.Def.Props) { float l = Vector2.Distance(q.Pos, p); if (l < 40) a *= Ease(8 * q.Scale, 40, l); }
        if (Theme == 0)
        {   // dunes: long backs with a sharp crest, all facing the same wind
            float x = p.X * 0.82f + p.Y * 0.57f, y = -p.X * 0.57f + p.Y * 0.82f, w = Nz(y * 0.012f, x * 0.006f, 3) * 7, s = x * 0.021f + w; s -= MathF.Floor(s); float crest = s < 0.68f ? Ease(0, 0.68f, s) : 1 - Ease(0.68f, 1, s); return a * (crest * (3 + 9 * Nz(p.X * 0.011f, p.Y * 0.011f, 8)) + 5 * Nz(p.X * 0.02f, p.Y * 0.02f, 1) - 1.5f);
        }
        return a * (16 * MathF.Pow(Nf(p.X * 0.011f, p.Y * 0.011f, 5), 1.6f) + 1.2f * Nz(p.X * 0.06f, p.Y * 0.06f, 2) - 2.2f);
    }
    static float Lake(Baked tk, Vector2 p, float ground) { float l = tk.Top > 45 ? tk.River(p) : Pond(p, ground); if (tk.HasIce && ground < 1.5f) { float d = 1e9f; for (int i = 0; i < tk.P.Length; i += 3) if (tk.Icy[i]) d = MathF.Min(d, Vector2.DistanceSquared(tk.P[i], p)); l = MathF.Max(l, Ease(75, 45, MathF.Sqrt(d) + 22 * Nz(p.X * 0.03f, p.Y * 0.03f, 4))); } return l; }
    /// <summary>How much bare ice shows through the snow here: frozen ponds on the flat ground.</summary>
    static float Pond(Vector2 p, float ground) => ground > 0.6f ? 0 : Ease(0.50f, 0.60f, Nz(p.X * 0.019f, p.Y * 0.019f, 21)) * Ease(0.6f, 0.1f, ground);

    /// <summary>A rock with a noisy outline and smooth shading. kind 0 table mountain, 1 weathered column, 2 peak, 3 boulder.</summary>
    internal static void Rock(Builder b, Vector3 at, float r, float h, int seed, int kind, int seg, int rings, Color c)
    {
        var p = new Vector3[seg, rings + 1]; float sx = seed * 7.31f, sy = seed * 3.17f;
        for (int i = 0; i < seg; i++) for (int k = 0; k <= rings; k++)
        {
            float a = i * MathF.Tau / seg, t = k / (float)rings, cx = MathF.Cos(a), cz = MathF.Sin(a), y = t, w; float low = Nf(cx * 1.15f + sx, cz * 1.15f + sy, t * 0.7f) - 0.5f, flute = MathF.Abs(Nz(cx * 3.6f + sx, cz * 3.6f + sy, t * 1.3f + seed) - 0.5f) * 2, fine = Nz(cx * 9 + sx, cz * 9 + sy, t * 7) - 0.5f;
            if (kind == 0)
            {
                if (t < 0.24f) { float q = 1 - t / 0.24f; w = 1 + 0.60f * q * q; } else if (t < 0.84f) { float s = (t - 0.24f) / 0.60f * 3, e = s - MathF.Floor(s); w = 1 - 0.07f * (MathF.Floor(s) + Ease(0.72f, 0.98f, e)) - 0.02f * e; } else { float q = (t - 0.84f) / 0.16f; w = 0.77f * MathF.Pow(MathF.Max(0, 1 - q * q), 0.5f); y = 0.84f + 0.10f * MathF.Sin(q * MathF.PI / 2); }
                w *= 1 + 0.85f * low + (0.20f * flute + 0.06f * fine) * Ease(0.05f, 0.30f, t) * Ease(1, 0.8f, t);
            }
            else if (kind == 1) { float q = MathF.Max(0, (t - 0.90f) / 0.10f); w = (0.62f + 0.55f * MathF.Pow(1 - t, 3) + 0.17f * MathF.Sin(t * 11 + seed) * Ease(0.15f, 0.4f, t) + 0.20f * Ease(0.70f, 0.82f, t)) * MathF.Sqrt(MathF.Max(0, 1 - q * q)) * (1 + 0.7f * low + 0.10f * fine); }
            else { float q = t * MathF.PI / 2; w = (0.25f + 0.75f * MathF.Cos(q)) * MathF.Sqrt(MathF.Max(0, 1 - MathF.Pow(t, 5))) * (1 + 0.95f * low + 0.16f * fine); y = MathF.Sin(q); }
            if (kind == 2)
            {   // a range with several summits: ridges run down from them, so no two sides look alike
                float q = 1 - t, lx = cx * r * 1.55f * q, lz = cz * r * 0.95f * q, f = 2.4f / r, m = 0, amp = 0.55f; for (int o = 0; o < 4; o++) { float v = 1 - MathF.Abs(Nz(lx * f + sx, lz * f + sy, seed + o) * 2 - 1); m += v * v * amp; amp *= 0.48f; f *= 2.07f; }
                p[i, k] = at + new Vector3(lx, h * MathF.Pow(Ease(1.02f, 0, q), 0.72f) * (0.16f + 0.94f * m), lz); continue;
            }
            p[i, k] = at + new Vector3(cx * r * w, y * h, cz * r * w);
        }
        Vector3 N(int i, int k) { if (k == rings) return Vector3.UnitY; var u = p[(i + 1) % seg, k] - p[(i + seg - 1) % seg, k]; var v = p[i, k + 1] - p[i, Math.Max(0, k - 1)]; var n = Vector3.Cross(v, u); return n.LengthSquared() < 1e-9f ? Vector3.UnitY : Vector3.Normalize(n); }
        var ns = new Vector3[seg, rings + 1]; for (int i = 0; i < seg; i++) for (int k = 0; k <= rings; k++) ns[i, k] = N(i, k);
        for (int i = 0; i < seg; i++) for (int k = 0; k < rings; k++) { int j = (i + 1) % seg; foreach (var (e, f) in new[] { (i, k), (i, k + 1), (j, k + 1), (i, k), (j, k + 1), (j, k) }) b.Vert(p[e, f], ns[e, f], c); }
    }
    static readonly Color Stone = new(255, 255, 255, 212), Clear = new(255, 255, 255, 191), SandC = new(255, 255, 255, 201);
    /// <summary>A block of ice: an uneven prism with cut corners and large clean faces to look through.</summary>
    static void Berg(Builder b, Vector3 at, float r, float h, Random g)
    {
        int n = 5 + g.Next(3); float turn = g.NextSingle() * 6.28f, fall = g.NextSingle() * 6.28f, steep = 0.16f + 0.26f * g.NextSingle(); var lean = new Vector2(g.NextSingle() - 0.5f, g.NextSingle() - 0.5f) * 0.45f; var ang = new float[n]; var rad = new float[n]; for (int i = 0; i < n; i++) { ang[i] = turn + (i + (g.NextSingle() - 0.5f) * 0.7f) * MathF.Tau / n; rad[i] = r * (0.66f + 0.55f * g.NextSingle()); }
        float[] wide = [1.10f, 0.94f, 0.80f, 0.40f]; // broken off along one slanting plane
        Vector3 V(int i, int k) { i %= n; float s = rad[i] * wide[k], top = 0.78f + steep * MathF.Cos(ang[i] - fall) * s / r, y = k == 0 ? 0 : k == 1 ? top * 0.90f : top; return at + new Vector3(MathF.Cos(ang[i]) * s + lean.X * h * y, h * y, MathF.Sin(ang[i]) * s + lean.Y * h * y); }
        var mid = at + new Vector3(lean.X * h * 0.4f, h * 0.38f, lean.Y * h * 0.4f);
        for (int i = 0; i < n; i++) for (int k = 0; k < 3; k++) { Face(b, V(i, k), V(i, k + 1), V(i + 1, k + 1), mid, k == 2 ? 0 : 1, 1, 0); Face(b, V(i, k), V(i + 1, k + 1), V(i + 1, k), mid, 0, 1, 1); } for (int i = 1; i + 1 < n; i++) Face(b, V(0, 3), V(i, 3), V(i + 1, 3), mid, 0, i + 2 < n ? 1 : 0, i > 1 ? 1 : 0);
    }
    /// <summary>One flat side of clear ice. The colours tell the shader how far the edges are; a 1 hides the edge opposite that corner.</summary>
    static void Face(Builder b, Vector3 x, Vector3 y, Vector3 z, Vector3 mid, int hx, int hy, int hz)
    {
        var m = Vector3.Cross(y - x, z - x); if (m.LengthSquared() < 1e-8f) return; m = Vector3.Normalize(m); Color C(int k) => new((byte)(k == 0 || hx == 1 ? 255 : 0), (byte)(k == 1 || hy == 1 ? 255 : 0), (byte)(k == 2 || hz == 1 ? 255 : 0), (byte)191); var (cx, cy, cz) = (C(0), C(1), C(2));
        if (Vector3.Dot(m, (x + y + z) / 3 - mid) < 0) { (y, z) = (z, y); (cy, cz) = (cz, cy); m = -m; } b.Vert(x, m, cx); b.Vert(y, m, cy); b.Vert(z, m, cz);
    }
    /// <summary>A six-sided crystal that grows out of o.</summary>
    internal static void Gem(Builder b, Vector3 o, Vector3 d, float len, float w)
    {
        d = Vector3.Normalize(d); var u = Vector3.Normalize(Vector3.Cross(d, Vector3.UnitZ)); var t = Vector3.Cross(d, u); var mid = o + d * len * 0.45f; Vector3 V(int k, float h, float s) { float a = k % 6 * MathF.Tau / 6; return o + d * h + (u * MathF.Cos(a) + t * MathF.Sin(a)) * s; }
        for (int k = 0; k < 6; k++) { float h = len * 0.70f; Face(b, V(k, 0, w * 0.75f), V(k + 1, 0, w * 0.75f), V(k, h, w), mid, 1, 0, 0); Face(b, V(k + 1, 0, w * 0.75f), V(k + 1, h, w), V(k, h, w), mid, 0, 1, 0); Face(b, V(k, h, w), V(k + 1, h, w), o + d * len, mid, 0, 0, 0); }
    }
    /// <summary>A natural arch over the road, of stone or clear ice. The feet stand behind the barriers.</summary>
    static void Span(Builder b, Vector3 mid, Vector3 side, float half, float h, float thick, int seed, Color c)
    {
        const int S = 40, M = 18; var fwd = Vector3.Normalize(Vector3.Cross(side, Vector3.UnitY)); var p = new Vector3[S + 1, M]; for (int i = 0; i <= S; i++)
        {
            float u = i / (float)S, a = MathF.PI * (1.08f * u - 0.04f); var o = mid + side * (-MathF.Cos(a) * half) + Vector3.UnitY * (MathF.Sin(a) * h); var n = Vector3.Normalize(side * (-MathF.Cos(a) * h) + Vector3.UnitY * (MathF.Sin(a) * half)); float w = thick * (0.75f + 0.95f * MathF.Pow(MathF.Abs(2 * u - 1), 2.5f));
            for (int k = 0; k < M; k++) { float e = k * MathF.Tau / M; var d = n * (MathF.Cos(e) * 0.85f) + fwd * (MathF.Sin(e) * 1.25f); float q = 0.72f + 0.62f * Nf(MathF.Cos(e) * 1.2f + seed, u * 7, MathF.Sin(e) * 1.2f); p[i, k] = o + d * (w * q); }
        }
        Vector3 N(int i, int k) => Vector3.Normalize(Vector3.Cross(p[Math.Min(S, i + 1), k] - p[Math.Max(0, i - 1), k], p[i, (k + 1) % M] - p[i, (k + M - 1) % M])); float sign = Vector3.Dot(N(S / 2, 0), p[S / 2, 0] - p[S / 2, M / 2]) < 0 ? -1 : 1;
        for (int i = 0; i < S; i++) for (int k = 0; k < M; k++) { int j = (k + 1) % M; var q = new[] { (i, k), (i, j), (i + 1, j), (i, k), (i + 1, j), (i + 1, k) }; if (sign < 0) { (q[1], q[2]) = (q[2], q[1]); (q[4], q[5]) = (q[5], q[4]); } foreach (var (x, y) in q) b.Vert(p[x, y], N(x, y) * sign, c); }
    }
    /// <summary>Everything that stands around: few, large and calm shapes, small ones only close to the road.</summary>
    static void Country(Builder b, Baked tk)
    {
        var g = new Random(12); float h = tk.Def.Half, keep = h + (tk.HasWalls ? 17 : 9); int n = tk.P.Length; var taken = new List<(Vector2 p, float r)>(); Vector2 lo = tk.Min, hi = tk.Max, mid = (lo + hi) / 2; bool sand = Theme == 0;
        float Free(Vector2 p) { float best = 1e9f; foreach (var q in tk.P) best = MathF.Min(best, Vector2.DistanceSquared(p, q)); return MathF.Sqrt(best); }
        bool Place(Vector2 p, float r, float gap, out Vector3 at) { at = default; float d = Free(p); if (d < keep + r || tk.Def.Props.Any(q => Vector2.Distance(q.Pos, p) < r + 7 * q.Scale) || taken.Any(q => Vector2.Distance(q.p, p) < (q.r + r) * gap)) return false; taken.Add((p, r)); float y = tk.Ground(p, out _) + Relief(tk, p, d); at = new(p.X, y, p.Y); return true; }
        // Arches over the road: on calm stretches without walls or objects, far from each other.
        var gates = new List<int>(); for (int z = 0; z < n && gates.Count < 2; z++)
        {
            int i = (z + n * 3 / 10) % n; float half = h + 6.5f; bool good = Math.Min(i, n - i) * tk.Step > 90 && gates.All(q => Math.Min(Math.Abs(q - i), n - Math.Abs(q - i)) * tk.Step > 260); for (int k = -12; k <= 12 && good; k++) { int q = (i + k + n) % n; good &= tk.Wide[q, 0] <= 0 && tk.Wide[q, 1] <= 0 && !tk.Tube[q] && MathF.Abs(tk.Bend[q]) < 0.02f; }
            foreach (int s in new[] { -1, 1 }) { var f = tk.P[i] + tk.N[i] * (s * half); good = good && Free(f) > h + 5.5f && tk.Def.Props.All(q => Vector2.Distance(q.Pos, f) > 6 * q.Scale + 3); } if (!good) continue;
            gates.Add(i); Span(b, new(tk.P[i].X, tk.H[i] - 1, tk.P[i].Y), new(tk.N[i].X, 0, tk.N[i].Y), half + 1.5f, 15, sand ? 3.0f : 2.4f, 5 + gates.Count, sand ? Stone : Clear); foreach (int s in new[] { -1, 1 }) taken.Add((tk.P[i] + tk.N[i] * (s * half), 5));
        }
        // Far away: a ring of big mountains that closes the view.
        float ring = Vector2.Distance(lo, hi) / 2; for (int i = 0; i < 26; i++) { float a = (i + g.NextSingle() * 0.7f) * MathF.Tau / 26, r = sand ? 34 + g.NextSingle() * 34 : 70 + g.NextSingle() * 60, far = ring + 120 + g.NextSingle() * 130; if (Place(mid + new Vector2(MathF.Cos(a), MathF.Sin(a)) * far, r * (sand ? 1.5f : 1.0f), 0.62f, out var at)) Rock(b, at - new Vector3(0, 5, 0), r, sand ? 42 + g.NextSingle() * 44 : (70 + g.NextSingle() * 75) * (1 + tk.Top / 110), i + 3, sand ? 0 : 2, 84, sand ? 30 : 34, Stone); }
        // Half way: table mountains, or blocks of ice in groups.
        for (int i = 0; i < 240; i++)
        {
            var p = new Vector2(lo.X - 90 + g.NextSingle() * (hi.X - lo.X + 180), lo.Y - 90 + g.NextSingle() * (hi.Y - lo.Y + 180)); float s = g.NextSingle(); int kind = i % 5;
            if (sand) { if (i < 70) { float r = 11 + 13 * s; if (Place(p, r * 1.7f, 1.05f, out var at)) Rock(b, at - new Vector3(0, 2, 0), r, 15 + 22 * g.NextSingle(), i, 0, 64, 26, Stone); } else if (kind < 2) { float r = 2.2f + 1.8f * s; if (Place(p, r * 1.6f, 1.5f, out var at)) Rock(b, at - new Vector3(0, 1, 0), r, 9 + 9 * g.NextSingle(), i, 1, 30, 30, Stone); } else { float r = 0.9f + 2.2f * s * s; if (Place(p, r * 1.5f, 1.2f, out var at)) Rock(b, at - new Vector3(0, r * 0.3f, 0), r, r * (0.9f + 0.5f * g.NextSingle()), i, 3, 22, 10, Stone); } }
            else if (i < 90) { float r = 3 + 5 * s; if (Place(p, r * 2.1f, 0.9f, out var at)) { int m = 1 + g.Next(3); for (int k = 0; k < m; k++) { float a = g.NextSingle() * 6.28f, q = k == 0 ? 1 : 0.45f + 0.25f * g.NextSingle(); Berg(b, at + new Vector3(MathF.Cos(a), 0, MathF.Sin(a)) * (k == 0 ? 0 : r * 1.05f) - new Vector3(0, 1.2f, 0), r * q, (6 + 11 * g.NextSingle()) * q + 2, g); } } }
            else if (kind < 2) { float r = 1.2f + 3 * s * s; if (Place(p, r * 1.5f, 1.3f, out var at)) Rock(b, at - new Vector3(0, r * 0.3f, 0), r, r * (0.9f + 0.6f * g.NextSingle()), i, 3, 24, 11, Stone); }
        }
    }
}
