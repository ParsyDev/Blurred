using System.Numerics;
using Raylib_cs;
namespace Blurred;

/// <summary>High mountains: the rock below a road that has broken away, and ice caves.</summary>
public sealed unsafe partial class Render
{
    /// <summary>A band of rock between rows of points, shaded smoothly. side decides which way it faces.</summary>
    static void Slab(Builder b, Vector3[,] p, Func<Vector3, Vector3, bool> outward, Color c, bool both = false)
    {
        int n = p.GetLength(0), m = p.GetLength(1); var ns = new Vector3[n, m];
        for (int i = 0; i < n; i++) for (int k = 0; k < m; k++) { var v = Vector3.Cross(p[Math.Min(n - 1, i + 1), k] - p[Math.Max(0, i - 1), k], p[i, Math.Min(m - 1, k + 1)] - p[i, Math.Max(0, k - 1)]); v = v.LengthSquared() < 1e-9f ? Vector3.UnitY : Vector3.Normalize(v); ns[i, k] = outward(p[i, k], v) ? v : -v; }
        for (int i = 0; i + 1 < n; i++) for (int k = 0; k + 1 < m; k++)
        {
            void T((int i, int k) x, (int i, int k) y, (int i, int k) z) { Vector3 a = p[x.i, x.k], d = p[y.i, y.k], e = p[z.i, z.k], w = ns[x.i, x.k] + ns[y.i, y.k] + ns[z.i, z.k]; if (Vector3.Dot(Vector3.Cross(d - a, e - a), w) < 0) { (y, z) = (z, y); (d, e) = (e, d); } b.Vert(a, ns[x.i, x.k], c); b.Vert(d, ns[y.i, y.k], c); b.Vert(e, ns[z.i, z.k], c); if (both) { b.Vert(a, -ns[x.i, x.k], c); b.Vert(e, -ns[z.i, z.k], c); b.Vert(d, -ns[y.i, y.k], c); } }
            T((i, k), (i + 1, k), (i + 1, k + 1)); T((i, k), (i + 1, k + 1), (i, k + 1));
        }
    }
    static void Precipice(Builder b, Baked tk)
    {
        int n = tk.P.Length; float h = tk.Def.Half; var g = new Random(8);
        for (int a = 0; a < n; a++)
        {
            if (!tk.Broken(a) || tk.Broken((a + n - 1) % n)) continue; int m = 0; while (m < n && tk.Broken((a + m) % n)) m++; int sg = tk.HoleSg[a], w = sg > 0 ? 1 : 0;
            Vector3 At(int i, float u, float y) { var q = tk.P[i] + tk.N[i] * (u * sg); return new(q.X, tk.H[i] + y, q.Y); }
            (float u, float y) Edge(int i) { float e = tk.Hole[i]; if (e <= h) return (e, 0); var (x, y, _) = Baked.Arc(e - h, tk.Curl[i, w]); return (h + x, y); }
            // Below the edge: broken rock that first falls back under the road and then runs out into the valley.
            (float u, float y)[] low = [(0, 0), (0.15f, -0.9f), (1.5f, -2.6f), (2.6f, -7), (1.2f, -12), (-1.5f, -19), (-4, -30), (-9, -44), (-16, -60), (-30, -84)]; var p = new Vector3[m, low.Length];
            for (int k = 0; k < m; k++) { int i = (a + k) % n; var (u, y) = Edge(i); for (int q = 0; q < low.Length; q++) { float s = Ease(0, 3, q), big = Nf(k * 0.07f, low[q].y * 0.11f, 3) - 0.5f, small = Nz(k * 0.45f, low[q].y * 0.4f, 9) - 0.5f; p[k, q] = At(i, u + low[q].u - (big * 9 + small * 2.2f) * s, y + low[q].y + small * 1.5f * s); } }
            Slab(b, p, (at, v) => { int i = tk.Nearest(new(at.X, at.Z)); return Vector2.Dot(new(v.X, v.Z), tk.N[i]) * -sg + v.Y * 0.6f > 0; }, Stone, true);
            // Ice hangs from the edge.
            for (int k = 2; k < m - 2; k++) for (int z = 0; z < 2; z++) { int i = (a + k) % n; if (tk.Hole[i] < h - 3 && g.Next(3) > 0) continue; var (u, y) = Edge(i); float l = 0.7f + 3.4f * MathF.Pow(g.NextSingle(), 2.2f); var o = At(i, u + 0.3f + g.NextSingle() * 0.9f, y - 0.7f) + new Vector3(tk.T[i].X, 0, tk.T[i].Y) * ((g.NextSingle() - 0.5f) * tk.Step); Gem(b, o, new(g.NextSingle() * 0.08f - 0.04f, -1, g.NextSingle() * 0.08f - 0.04f), l, 0.10f + l * 0.07f); }
            // A glowing line along the edge, and arrows on the road that say where to go.
            var glow = new Color(104, 208, 255, 150); var warn = new Color(255, 122, 84, 150);
            for (int k = 0; k + 1 < m; k++) { int i = (a + k) % n, j = (i + 1) % n; if (tk.Hole[i] < h - 2) continue; var (u, y) = Edge(i); var (u2, y2) = Edge(j); Vector3 x = At(i, u, y), e = At(j, u2, y2), d = e - x; if (d.Length() > 0.01f) b.Box((x + e) / 2, Vector3.Normalize(d), new(d.Length() + 0.05f, 0.16f, 0.16f), glow); }
            for (int k = 2; k < m / 2; k += 5)
            {
                int i = (a + k) % n; if (tk.Hole[i] > h - 7) break; float mid = (MathF.Max(tk.Hole[i], -h) + h) / 2; var f = Vector2.Normalize(tk.T[i] + tk.N[i] * (sg * 0.55f)); var s = new Vector2(-f.Y, f.X); Vector3 L(float x, float z) { var q = tk.P[i] + tk.N[i] * (mid * sg) + f * x + s * z; float lift = tk.Slope[i] * Vector2.Dot(q - tk.P[i], tk.T[i]); return new(q.X, tk.H[i] + lift + 0.035f, q.Y); }
                foreach (int z in new[] { -1, 1 }) Flat(b, L(1.7f, 0), L(0.5f, 0), L(-1.2f, z * 2.1f), L(0, z * 2.1f), Vector3.UnitY, warn);
            }
        }
    }
    /// <summary>Behind every wall the mountain goes on upwards.</summary>
    static void Massif(Builder b, Baked tk)
    {
        int n = tk.P.Length; float h = tk.Def.Half; for (int w = 0; w < 2; w++) for (int a = 0; a < n; a++)
        {
            bool On(int z) { z = (z % n + n) % n; return tk.Wide[z, w] > 3 && !tk.Tube[z]; } if (!On(a) || On(a - 1)) continue; int m = 0, sg = w * 2 - 1; while (m < n && On(a + m)) m++; if (m < 12) continue;
            Vector3 At(int i, float u, float y) { var q = tk.P[i] + tk.N[i] * (u * sg); return new(q.X, tk.H[i] + y, q.Y); }
            float[] back = [0.5f, 3, 8, 17, 30, 48, 70], up = [0.2f, 3.5f, 11, 20, 25, 16, -40]; var r = new Vector3[m, back.Length]; for (int k = 0; k < m; k++)
            { int i = (a + k) % n; var (x, y, _) = Baked.Arc(tk.Wide[i, w], tk.Curl[i, w]); float fade = Ease(0, 22, MathF.Min(k, m - 1 - k)); for (int q = 0; q < back.Length; q++) { float s = Ease(0, 2.5f, q), bump = Nf(k * 0.06f, q * 0.7f, 13 + w) - 0.45f, tall = up[q] < 0 ? up[q] : up[q] * fade - (1 - fade) * back[q] * 0.4f; r[k, q] = At(i, h + x + back[q], y + tall + bump * 22 * s * (0.2f + 0.8f * fade)); } }
            Slab(b, r, (_, v) => v.Y > 0, Stone);
        }
    }
    /// <summary>A mound of rock and snow over every tunnel, with a wide mouth full of icicles at both ends.</summary>
    static void Caves(Builder b, Baked tk)
    {
        int n = tk.P.Length; float h = tk.Def.Half; var g = new Random(21); const int S = 40;
        for (int a = 0; a < n; a++)
        {
            if (!tk.Tube[a] || tk.Tube[(a + n - 1) % n]) continue; int m = 0; while (m < n && tk.Tube[(a + m) % n]) m++; if (m == n) return;
            Vector3 At(int i, float u, float y, float f = 0) { var q = tk.P[i] + tk.N[i] * u + tk.T[i] * f; return new(q.X, tk.H[i] + y, q.Y); }
            float Rad(int k, int q) { float t = q / (float)S, side = MathF.Abs(t * 2 - 1); return 19 + 10 * Nf(k * 0.055f, t * 5, 4) + 5 * side * side * side; }
            Vector3 Skin(int k, int q, float grow = 0, float f = 0) { int i = (a + k) % n; float w = MathF.PI * (1.24f * q / S - 0.12f), r = Rad(k, q) + grow; r = MathF.Min(r, 0.86f / MathF.Max(0.001f, MathF.Max(0, -MathF.Cos(w) * tk.Bend[i]))); return At(i, -MathF.Cos(w) * r, 3 + MathF.Sin(w) * r, f); }
            var p = new Vector3[m, S + 1]; for (int k = 0; k < m; k++) for (int q = 0; q <= S; q++) p[k, q] = Skin(k, q); Slab(b, p, (at, v) => { int i = tk.Nearest(new(at.X, at.Z)); return Vector3.Dot(v, at - new Vector3(tk.P[i].X, tk.H[i], tk.P[i].Y)) > 0; }, Stone);
            foreach (int end in new[] { 0, 1 })
            {   // the mouth: from the edge of the tunnel a thick lip of rock rolls out to the mound
                int k = end == 0 ? 0 : m - 1, i = (a + k) % n, dir = end == 0 ? -1 : 1; var ring = new Vector3[S + 1, 6]; float top = tk.Way(i, 0); for (int q = 0; q <= S; q++)
                {
                    float t = q / (float)S * 2 - 1, over = (1 - MathF.Abs(t)) * (top - 0.01f); var (x, y, _) = Baked.Arc(over, tk.Curl[i, 0]); int s = t < 0 ? -1 : 1; var inner = At(i, s * (h + x), y); var outer = Skin(k, q);
                    for (int z = 0; z < 6; z++) { float e = z / 5f, bulge = MathF.Sin(e * MathF.PI) * (2.4f + 2.2f * Nz(q * 0.4f, z * 0.8f, 2)); ring[q, z] = Vector3.Lerp(inner, outer, e) + new Vector3(tk.T[i].X, 0, tk.T[i].Y) * (dir * bulge); }
                    if (y > 8) for (int z = 0; z < 3; z++) { float l = 0.8f + 4.2f * MathF.Pow(g.NextSingle(), 2); var o = Vector3.Lerp(inner, outer, 0.05f + 0.16f * g.NextSingle()) + new Vector3(tk.T[i].X, 0, tk.T[i].Y) * (dir * (0.4f + g.NextSingle() * 1.2f)) + new Vector3(tk.N[i].X, 0, tk.N[i].Y) * (g.NextSingle() - 0.5f); Gem(b, o + Vector3.UnitY * 0.4f, new(0.02f, -1, 0.01f), l, 0.12f + l * 0.07f); }
                }
                var look = new Vector3(tk.T[i].X, 0, tk.T[i].Y) * dir; Slab(b, ring, (_, v) => Vector3.Dot(v, look) > 0, Stone, true);
            }
        }
    }
}
