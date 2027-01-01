using System.Numerics;
using Raylib_cs;
namespace Blurred;

/// <summary>The city look: glass towers you can drive up, a shopping mall the road runs through, streets, palms and the sea.</summary>
sealed partial class Render
{
    static readonly Color CityWhite = new(158, 160, 164, 130), Concrete = new(104, 103, 102, 130), CitySteel = new(70, 78, 92, 130), CityLamp = new(255, 236, 206, 150), CityBlue = new(255, 226, 180, 150), Sand = new(206, 184, 150, 130), Grass = new(92, 108, 66, 130);
    /// <summary>Surfaces with a picture in the shader: u runs across the face, width tells how many windows fit, kind picks the style.</summary>
    static void Face(Builder b, Vector3 a, Vector3 c, float y0, float y1, Vector3 n, int kind, int seed, float width, byte mat = 230)
    {
        Color C(int u, int v) => new((byte)(u * 255), mat == 231 ? (byte)(v * 255) : (byte)Math.Clamp(width * 4, 4, 255), (byte)(kind * 16 + (seed & 15)), mat); Vector3 V(Vector3 p, float y) => p with { Y = y }; var (p, q, r, s) = (V(a, y0), V(c, y0), V(c, y1), V(a, y1)); bool flip = Vector3.Dot(Vector3.Cross(q - p, r - p), n) < 0; n = Vector3.Normalize(n);
        void T(Vector3 x, Color cx, Vector3 y, Color cy, Vector3 z, Color cz) { b.Vert(x, n, cx); if (flip) { b.Vert(z, n, cz); b.Vert(y, n, cy); } else { b.Vert(y, n, cy); b.Vert(z, n, cz); } } T(p, C(0, 0), q, C(1, 0), r, C(1, 1)); T(p, C(0, 0), r, C(1, 1), s, C(0, 1));
    }
    /// <summary>A plain four-cornered surface facing n.</summary>
    static void Flat(Builder b, Vector3 p, Vector3 q, Vector3 r, Vector3 s, Vector3 n, Color c) { if (Vector3.Dot(Vector3.Cross(q - p, r - p), n) < 0) (q, s) = (s, q); b.Quad(p, q, r, s, c); }
    /// <summary>The outline of a building with round corners, and the direction each point faces. Six steps per corner (three far away).</summary>
    static (Vector3 p, Vector3 n)[] Plan(Vector2 at, Vector2 fwd, float w, float d, float round, int steps)
    {
        Vector2 r = new(-fwd.Y, fwd.X); var all = new (Vector3, Vector3)[4 * (steps + 1)]; for (int k = 0; k < 4; k++) for (int i = 0; i <= steps; i++)
        { float a = (k + i / (float)steps) * MathF.PI / 2, x = k is 0 or 3 ? 1 : -1, z = k < 2 ? 1 : -1; var n = fwd * MathF.Cos(a) + r * MathF.Sin(a); var p = at + fwd * (x * (w / 2 - round)) + r * (z * (d / 2 - round)) + n * round; all[k * (steps + 1) + i] = (new(p.X, 0, p.Y), new(n.X, 0, n.Y)); }
        return all;
    }
    static void Curved(Builder b, (Vector3 p, Vector3 n, Color c) q0, (Vector3 p, Vector3 n, Color c) q1, (Vector3 p, Vector3 n, Color c) q2, (Vector3 p, Vector3 n, Color c) q3)
    {
        if (Vector3.Dot(Vector3.Cross(q1.p - q0.p, q2.p - q0.p) + Vector3.Cross(q2.p - q0.p, q3.p - q0.p), q0.n + q1.n + q2.n + q3.n) < 0) (q1, q3) = (q3, q1); foreach (var v in new[] { q0, q1, q2, q0, q2, q3 }) b.Vert(v.p, v.n, v.c);
    }
    /// <summary>The round corners between the walls: curved glass on glass towers, smooth plaster on the rest.</summary>
    static void Corners(Builder b, (Vector3 p, Vector3 n)[] plan, float y0, float y1, float round, int kind, int seed)
    {
        int m = plan.Length / 4; bool glass = kind is 0 or 1 or 4; var wall = Tone(seed, 1) with { A = 235 }; for (int k = 0; k < 4; k++) for (int i = 0; i < m - 1; i++)
        { var (p, n) = plan[k * m + i]; var (q, o) = plan[k * m + i + 1]; Color C(int j) => glass ? new((byte)(255 * j / (m - 1)), (byte)Math.Clamp(round * MathF.PI * 2, 4, 255), (byte)(kind * 16 + (seed & 15)), (byte)230) : wall; Curved(b, (p with { Y = y0 }, n, C(i)), (q with { Y = y0 }, o, C(i + 1)), (q with { Y = y1 }, o, C(i + 1)), (p with { Y = y1 }, n, C(i))); }
    }
    /// <summary>A soft band running all the way round a building. Each step of the shape is (distance from the wall, height), from the bottom up.</summary>
    static void Band(Builder b, (Vector3 p, Vector3 n)[] plan, Vector2[] shape, Color c)
    {
        int m = shape.Length; // every face keeps its own direction, so the edges stay crisp
        for (int k = 0; k < plan.Length; k++) for (int i = 0; i < m - 1; i++) { var a = plan[k]; var e = plan[(k + 1) % plan.Length]; var t = shape[i + 1] - shape[i]; var nn = Vector2.Normalize(new(t.Y, -t.X)); (Vector3, Vector3, Color) V((Vector3 p, Vector3 n) s, int j) => (s.p + s.n * shape[j].X + Vector3.UnitY * shape[j].Y, Vector3.Normalize(s.n * nn.X + Vector3.UnitY * nn.Y), c); Curved(b, V(a, i), V(e, i), V(e, i + 1), V(a, i + 1)); }
    }
    static Vector2[] Ledge(float y) => [new(0, y - 0.16f), new(0.26f, y - 0.14f), new(0.30f, y - 0.10f), new(0.30f, y + 0.06f), new(0.28f, y + 0.09f), new(0, y + 0.12f)];
    static Vector2[] Brim(float h) => [new(0, h - 0.34f), new(0.34f, h - 0.31f), new(0.38f, h - 0.27f), new(0.38f, h - 0.08f), new(0.35f, h - 0.04f), new(0.06f, h), new(0.06f, h + 0.66f), new(0.03f, h + 0.70f), new(-0.24f, h + 0.70f), new(-0.27f, h + 0.66f), new(-0.27f, h)];
    static void Roof(Builder b, (Vector3 p, Vector3 n)[] plan, float h, Color c) { var mid = Vector3.Zero; foreach (var x in plan) mid += x.p / plan.Length; mid.Y = h; for (int k = 0; k < plan.Length; k++) { Vector3 p = plan[k].p with { Y = h }, q = plan[(k + 1) % plan.Length].p with { Y = h }; if (Vector3.DistanceSquared(p, q) > 1e-5f) Flat(b, mid, p, q, q, Vector3.UnitY, c); } }
    /// <summary>Four walls with round corners, a soft brim and a flat roof.</summary>
    static (Vector3 p, Vector3 n)[] Shell(Builder b, Vector2 at, Vector2 fwd, float w, float d, float round, int steps, float y0, float h, int kind, int seed, Color rim, float front = -1, int face = 1)
    {
        Vector2 r = new(-fwd.Y, fwd.X); var plan = Plan(at, fwd, w, d, round, steps); Vector3 P(float x, float z) { var p = at + fwd * x + r * z; return new(p.X, 0, p.Y); } Vector3 D(Vector2 v) => new(v.X, 0, v.Y); float a = w / 2 - round, c = d / 2 - round;
        foreach (int s in new[] { -1, 1 }) { Face(b, P(-a, s * d / 2), P(a, s * d / 2), s == face && front > 0 ? front : y0, h, D(r) * s, kind, seed, a * 2); Face(b, P(s * w / 2, -c), P(s * w / 2, c), y0, h, D(fwd) * s, kind, seed, c * 2); }
        Corners(b, plan, y0, h, round, kind, seed); Band(b, plan, Brim(h), rim); Roof(b, plan, h, Concrete); return plan;
    }
    static void Tower(Builder b, Vector2 at, Vector2 fwd, float w, float d, float y0, float h, int kind, int seed)
    {
        Vector2 r = new(-fwd.Y, fwd.X); Vector3 P(float x, float z, float y) { var p = at + fwd * x * w / 2 + r * z * d / 2; return new(p.X, y, p.Y); } Vector3 D(Vector2 v) => new(v.X, 0, v.Y);
        bool glass = kind is 0 or 1 or 4; var rim = glass ? new Color(70, 78, 92, 235) : Tone(seed, 1.15f) with { A = 235 }; Shell(b, at, fwd, w, d, glass ? 0.9f : 0.3f, glass ? 5 : 3, y0, h, kind, seed, rim);
        if (w > 14) { Clutter(b, P(0, 0, h), D(fwd), D(r), w * 0.7f, d * 0.7f, new Random(seed * 7 + (int)at.X)); b.Box(P(0.2f, -0.25f, h + 1.5f), D(fwd), new(w * 0.3f, 3.0f, d * 0.3f), Concrete); } if (h > 75) { b.Box(P(0.2f, -0.25f, h + 8), D(fwd), new(0.35f, 12, 0.35f), Iron); b.Box(P(0.2f, -0.25f, h + 14.1f), D(fwd), new(0.7f, 0.7f, 0.7f), new Color(255, 60, 44, 150)); }
    }
    /// <summary>One card of foliage, seen from both sides. The shader cuts the leaves out of it. hue picks the kind of green, lit is darker inside the crown.</summary>
    static void Card(Builder b, Vector3 p, Vector3 q, Vector3 r, Vector3 s, Vector2 a, Vector2 c, Vector3 n, int hue, float lit, byte mat)
    {
        Color K(float u, float v) => new((byte)(u * 255), (byte)(v * 255), (byte)(hue * 32 + (int)(Math.Clamp(lit, 0, 1) * 31)), mat); var (kp, kq, kr, ks) = (K(a.X, a.Y), K(c.X, a.Y), K(c.X, c.Y), K(a.X, c.Y));
        b.Vert(p, n, kp); b.Vert(q, n, kq); b.Vert(r, n, kr); b.Vert(p, n, kp); b.Vert(r, n, kr); b.Vert(s, n, ks); b.Vert(p, n, kp); b.Vert(r, n, kr); b.Vert(q, n, kq); b.Vert(p, n, kp); b.Vert(s, n, ks); b.Vert(r, n, kr);
    }
    static void Palm(Builder b, Vector3 at, float s, int seed)
    {
        var g = new Random(seed); float lean = 0.4f + g.NextSingle() * 1.1f, dir = g.NextSingle() * 6.28f, tall = 8.2f + g.NextSingle() * 2.4f; Vector3 K(float t) => at + new Vector3(MathF.Cos(dir) * lean * t * t, tall * s * t, MathF.Sin(dir) * lean * t * t); var bark = new Color(118, 104, 90, 130);
        for (int k = 0; k < 5; k++) Limb(b, K(k / 5f), K((k + 1) / 5f), (k == 0 ? 0.27f : 0.20f - 0.012f * k) * s, (0.188f - 0.012f * k) * s, bark);
        var top = K(1); const int count = 17; for (int f = 0; f < count; f++)
        {
            float a = f * 2.4f + g.NextSingle() * 0.3f, rise = 1.15f - 1.35f * f / count, len = (2.9f + g.NextSingle() * 0.7f) * s; Vector3 o = new(MathF.Cos(a), 0, MathF.Sin(a)), side = new(-o.Z, 0, o.X); Vector3 Q(float t) => top + o * len * (t - 0.12f * t * t) + Vector3.UnitY * (rise * t - (1.15f + 0.3f * (1 - rise)) * t * t) * 1.5f * s; float wide = 0.72f * s;
            for (int k = 0; k < 5; k++) { float t0 = k / 5f, t1 = (k + 1) / 5f; var dn = Vector3.UnitY * -0.34f * s; foreach (int z in new[] { -1, 1 }) Card(b, Q(t0), Q(t1), Q(t1) + side * (z * wide) + dn, Q(t0) + side * (z * wide) + dn, new(t0, 0.5f), new(t1, 0.5f + z * 0.5f), Vector3.Normalize(Vector3.UnitY + o * 0.5f + side * (z * 0.35f)), 4, 0.55f + 0.45f * (1 - f / (float)count), 207); }
        }
    }
    /// <summary>A street tree: trunk, spreading branches and bunches of leaves at their ends, with sky showing through between them.</summary>
    static void Tree(Builder b, Vector3 at, float s, int seed)
    {
        var g = new Random(seed * 31 + 5); float R() => g.NextSingle(); var bark = new Color(84, 72, 64, 130); int hue = seed % 4; float slim = 0.82f + R() * 0.3f, turn = R() * 6.28f; Vector3 Out(float a, float e) => new(MathF.Cos(a) * MathF.Cos(e), MathF.Sin(e), MathF.Sin(a) * MathF.Cos(e));
        var fork = at + new Vector3((R() - 0.5f) * 0.4f, 2.5f, (R() - 0.5f) * 0.4f) * s; Limb(b, at, fork, 0.19f * s, 0.13f * s, bark); var mid = at + Vector3.UnitY * 4.7f * s; var ends = new List<(Vector3 p, float r)>();
        for (int k = 0; k < 6; k++)
        {
            float a = turn + k * 1.047f + R() * 0.5f, e = 0.45f + R() * 0.4f; var from = fork + Vector3.UnitY * (k % 2 * 0.5f * s); var elbow = from + Out(a, e) * 1.05f * s; var end = elbow + Out(a + R() * 0.6f - 0.3f, e + 0.35f) * (0.95f + R() * 0.5f) * s * slim; Limb(b, from, elbow, 0.085f * s, 0.055f * s, bark); Limb(b, elbow, end, 0.055f * s, 0.02f * s, bark); ends.Add((end, 0.95f + R() * 0.25f)); ends.Add((elbow + Out(a + 0.6f, 0.9f) * 0.9f * s, 0.8f));
        }
        var peak = fork + new Vector3(R() - 0.5f, 3.3f, R() - 0.5f) * s; Limb(b, fork, peak, 0.10f * s, 0.02f * s, bark); ends.Add((peak, 1.05f)); ends.Add((Vector3.Lerp(fork, peak, 0.62f), 1.15f));
        foreach (var (p, r) in ends) for (int k = 0; k < 9; k++)
        {
            var o = Out(R() * 6.28f, MathF.Asin(R() * 2 - 1)); var c = p + o * (r * 0.62f * s * MathF.Sqrt(R())); var face = Vector3.Normalize(Out(R() * 6.28f, R() * 2 - 1) + o * 0.4f); var u = Vector3.Normalize(Vector3.Cross(face, MathF.Abs(face.Y) > 0.9f ? Vector3.UnitX : Vector3.UnitY)); var v = Vector3.Cross(face, u); float w = (0.72f + R() * 0.25f) * r * s; var away = (c - mid) / (2.6f * s); var n = Vector3.Normalize(away + o * 0.35f + Vector3.UnitY * 0.25f);
            Card(b, c - u * w - v * w, c + u * w - v * w, c + u * w + v * w, c - u * w + v * w, new(0, 0), new(1, 1), n, hue, 0.15f + 0.75f * MathF.Min(1, away.Length()) + 0.12f * away.Y, 206);
        }
    }
    /// <summary>Where the street lamps hang. The nearest ones light up the street in the shader.</summary>
    static readonly List<Vector3> lamps = new();
    static void Lantern(Builder b, Vector3 at, Vector3 to, float arm = 1.9f)
    {
        lamps.Add(at + new Vector3(0, 7.9f, 0) + to * arm); b.Lathe(at, [new(0.17f, 0), new(0.15f, 0.7f), new(0.09f, 0.8f), new(0.065f, 6.6f)], 8, Pole); Vector3 K(float t) => at + to * (arm * 0.98f * MathF.Pow(t, 1.4f)) + Vector3.UnitY * (6.5f + 1.6f * MathF.Sin(t * 1.45f)); for (int k = 0; k < 6; k++) Tube3(b, K(k / 6f), K((k + 1) / 6f), 0.055f, Pole);
        b.Bevel(at + new Vector3(0, 8.06f, 0) + to * arm, new(0.62f, 0.15f, 0.62f), 0.05f, Pole); b.Box(at + new Vector3(0, 7.96f, 0) + to * arm, to, new(0.5f, 0.06f, 0.36f), CityLamp);
    }

    static void CityGround(Builder b, Baked tk, out float shore)
    {
        // The sea lies along the edge with the lowest y. The quay keeps clear of the road and everything beside it.
        float z = 1e9f; for (int i = 0; i < tk.P.Length; i++) for (int s = 0; s < 2; s++) z = MathF.Min(z, tk.P[i].Y - MathF.Abs(tk.N[i].Y) * (tk.Def.Half + tk.Wide[i, s])); shore = z - 17; const float R = 1800; var pave = new Color(98, 95, 93, 205);
        Street(b, tk, shore, pave); b.Quad(new(-R, -2.2f, -R), new(-R, -2.2f, shore - 20), new(R, -2.2f, shore - 20), new(R, -2.2f, -R), new Color(24, 96, 118, 245)); Flat(b, new(-R, -3, shore), new(R, -3, shore), new(R, -0.08f, shore), new(-R, -0.08f, shore), -Vector3.UnitZ, Concrete); Flat(b, new(-R, -0.5f, shore), new(R, -0.5f, shore), new(R, -2.6f, shore - 34), new(-R, -2.6f, shore - 34), Vector3.UnitY, Sand); Flat(b, new(-R, -2.14f, shore - 27), new(R, -2.14f, shore - 27), new(R, -2.14f, shore - 29), new(-R, -2.14f, shore - 29), Vector3.UnitY, new Color(240, 246, 246, 130));
        var (lo, hi) = (tk.Min.X - 260, tk.Max.X + 260); b.Box(new((lo + hi) / 2, 0.06f, shore + 0.4f), Vector3.UnitX, new(hi - lo, 0.34f, 0.8f), CityWhite); for (float x = lo; x < hi; x += 3) b.Box(new(x, 0.6f, shore + 0.4f), Vector3.UnitX, new(0.07f, 1, 0.07f), CitySteel); foreach (float y in new[] { 0.65f, 1.1f }) b.Box(new((lo + hi) / 2, y, shore + 0.4f), Vector3.UnitX, new(hi - lo, 0.06f, 0.08f), CityWhite);
    }
    /// <summary>The open cutting where the road goes below the street is wider the deeper it gets.</summary>
    static float Ditch(Baked tk, int i) => tk.Def.Half + 1.6f + 4.6f * Math.Clamp(-tk.H[i] / 12, 0, 1);
    static bool Dug(Baked tk, int i) { int n = tk.P.Length; i = (i % n + n) % n; return tk.H[i] < -0.06f && (!tk.Tube[i] || !tk.Tube[(i + 1) % n] || !tk.Tube[(i + n - 1) % n]); }
    /// <summary>The pavement everywhere, with openings where the road dives under the city.</summary>
    static void Street(Builder b, Baked tk, float shore, Color pave)
    {
        const float R = 1800, y = -0.08f, cell = 4; int n = tk.P.Length; void Rect(float x0, float z0, float x1, float z1) { if (x1 > x0 && z1 > z0) b.Quad(new(x0, y, z0), new(x0, y, z1), new(x1, y, z1), new(x1, y, z0), pave); }
        var dug = Enumerable.Range(0, n).Where(i => Dug(tk, i)).ToArray(); if (dug.Length == 0) { Rect(-R, shore, R, R); return; }
        Vector2 lo = new(1e9f), hi = new(-1e9f); foreach (int i in dug) { lo = Vector2.Min(lo, tk.P[i]); hi = Vector2.Max(hi, tk.P[i]); } lo -= new Vector2(30); hi += new Vector2(30); lo.Y = MathF.Max(lo.Y, shore); int gx = (int)MathF.Ceiling((hi.X - lo.X) / cell), gz = (int)MathF.Ceiling((hi.Y - lo.Y) / cell); hi = lo + new Vector2(gx, gz) * cell;
        Rect(-R, shore, R, lo.Y); Rect(-R, hi.Y, R, R); Rect(-R, lo.Y, lo.X, hi.Y); Rect(hi.X, lo.Y, R, hi.Y);
        for (int k = 0; k < gz; k++) { int from = 0; for (int q = 0; q <= gx; q++) { var mid = lo + new Vector2(q + 0.5f, k + 0.5f) * cell; bool open = q == gx || dug.Any(i => Vector2.DistanceSquared(tk.P[i], mid) < (Ditch(tk, i) + 3) * (Ditch(tk, i) + 3)); if (!open) continue; Rect(lo.X + from * cell, lo.Y + k * cell, lo.X + q * cell, lo.Y + (k + 1) * cell); from = q + 1; } }
        // Strips along the edge close the gap between the squares and the opening; beyond its ends they run right across.
        Vector3 V(int i, float l) { var p = tk.P[i] + tk.N[i] * l; return new(p.X, y, MathF.Max(p.Y, shore)); } var near = new bool[n]; foreach (int i in dug) for (int k = -12; k <= 12; k++) near[((i + k) % n + n) % n] = true;
        for (int i = 0; i < n; i++) { if (!near[i]) continue; int j = (i + 1) % n; float a = Ditch(tk, i), c = Ditch(tk, j); bool open = Dug(tk, i) && Dug(tk, j) && !(tk.Tube[i] && tk.Tube[j]); if (!open) Flat(b, V(i, -a - 7), V(i, a + 7), V(j, c + 7), V(j, -c - 7), Vector3.UnitY, pave); else foreach (int s in new[] { -1, 1 }) Flat(b, V(i, s * a), V(i, s * (a + 7)), V(j, s * (c + 7)), V(j, s * c), Vector3.UnitY, pave); }
        for (int i = 0; i < n; i++) if (tk.Tube[i] && !tk.Tube[(i + n - 1) % n]) Portal(b, tk, i, -1); else if (tk.Tube[i] && !tk.Tube[(i + 1) % n]) Portal(b, tk, i, 1);
    }
    /// <summary>One step of the cutting: pavement beside the road, a tall wall with a light line and a low parapet up on the street.</summary>
    static void Trench(Builder b, Baked tk, int i, int j, int s)
    {
        float h = tk.Def.Half, a = Ditch(tk, i), c = Ditch(tk, j); Vector3 V(int q, float l, float y) { var p = tk.P[q] + tk.N[q] * (s * l); return new(p.X, y, p.Y); } var o = new Vector3(tk.N[i].X, 0, tk.N[i].Y) * -s; float y0 = tk.H[i], y1 = tk.H[j]; var wall = new Color(204, 196, 182, 130);
        Flat(b, V(i, h, y0), V(i, a, y0), V(j, c, y1), V(j, h, y1), Vector3.UnitY, Concrete); Flat(b, V(i, a, y0), V(j, c, y1), V(j, c, 0.9f), V(i, a, 0.9f), o, wall); Flat(b, V(i, a + 0.4f, -0.1f), V(j, c + 0.4f, -0.1f), V(j, c + 0.4f, 0.9f), V(i, a + 0.4f, 0.9f), -o, wall); Flat(b, V(i, a, 0.9f), V(j, c, 0.9f), V(j, c + 0.4f, 0.9f), V(i, a + 0.4f, 0.9f), Vector3.UnitY, CityWhite);
        void Line(float up, float thick, Color col) { if (MathF.Min(-y0, -y1) < up + 0.3f) return; Vector3 p = V(i, a - 0.06f, y0 + up), q = V(j, c - 0.06f, y1 + up); b.Box((p + q) / 2, Vector3.Normalize(q - p), new(Vector3.Distance(p, q) + 0.05f, thick, 0.12f), col); } Line(5.5f, 0.25f, CityWhite); Line(11, 0.25f, CityWhite); Line(16.5f, 0.25f, CityWhite);
        if (i % 6 == 0 && y0 < -1) b.Box(V(i, a - 0.15f, (y0 + 0.9f) / 2), new(tk.T[i].X, 0, tk.T[i].Y), new(0.7f, 0.9f - y0, 0.5f), CityWhite);
    }
    /// <summary>The wall around the mouth of the tunnel. dir says which way it looks along the track.</summary>
    static void Portal(Builder b, Baked tk, int i, int dir)
    {
        float h = tk.Def.Half, w = Ditch(tk, i), top = MathF.Max(0.9f - tk.H[i], h + 2 * Baked.TubeR + 1.5f); var n = new Vector3(tk.T[i].X, 0, tk.T[i].Y) * dir; var c = new Color(214, 218, 225, 130); const int M = 32; foreach (int s in new[] { -1, 1 })
        {
            Vector3 V(float l, float y) { var p = tk.P[i] + tk.N[i] * (s * l); return new Vector3(p.X, tk.H[i] + y, p.Y) + n * 0.05f; } (float x, float y, float a) A(int k) => Baked.Arc(tk.Way(i, 0) * k / M, tk.Curl[i, 0]); float side = h + Baked.TubeR; Flat(b, V(side, Baked.TubeR), V(w, Baked.TubeR), V(w, top), V(side, top), n, c);
            for (int k = 0; k < M; k++) { var (x0, y0, a0) = A(k); var (x1, y1, a1) = A(k + 1); if ((a0 + a1) / 2 < MathF.PI / 2) Flat(b, V(h + x0, y0), V(w, y0), V(w, y1), V(h + x1, y1), n, c); else Flat(b, V(h + x0, y0), V(h + x0, top), V(h + x1, top), V(h + x1, y1), n, c); }
        }
        var m = tk.P[i]; b.Box(new Vector3(m.X, tk.H[i] + top, m.Y) + n * 0.1f, new(tk.N[i].X, 0, tk.N[i].Y), new(2 * w, 0.5f, 0.6f), CityWhite);
    }
    static string[] Shops => SignText.Skip(16).Select(q => q.text).ToArray();
    static readonly Color[] Cloth = [new(74, 62, 58, 130), new(52, 70, 66, 130), new(54, 62, 78, 130), new(150, 124, 92, 130), new(92, 58, 58, 130), new(62, 66, 72, 130)];
    static readonly Vector3[] Walls = [new(0.50f, 0.47f, 0.42f), new(0.45f, 0.38f, 0.30f), new(0.37f, 0.18f, 0.13f), new(0.25f, 0.145f, 0.115f), new(0.45f, 0.33f, 0.22f), new(0.32f, 0.35f, 0.31f), new(0.29f, 0.33f, 0.38f), new(0.39f, 0.375f, 0.36f)];
    static Color Tone(int seed, float k) { var w = Walls[seed % 8] * k * 255; return new((byte)MathF.Min(255, w.X), (byte)MathF.Min(255, w.Y), (byte)MathF.Min(255, w.Z), (byte)130); }
    /// <summary>A town house: shops with real signs at street level, flats above, ledges and bays that catch the light, and a roof with things on it. face says on which side the road is.</summary>
    static void House(Builder b, Vector2 at, Vector2 fwd, int face, float w, float d, float h, int kind, int seed, Random g)
    {
        Vector2 r = new(-fwd.Y, fwd.X); Vector3 f3 = new(fwd.X, 0, fwd.Y), o = new Vector3(r.X, 0, r.Y) * face; Vector3 P(float x, float z, float y) { var p = at + fwd * (x * w / 2) + r * (z * face * d / 2); return new(p.X, y, p.Y); } var up = Vector3.UnitY; var right = Vector3.Normalize(Vector3.Cross(up, o)); bool brick = seed % 8 is 2 or 3; var trim = brick ? new Color(112, 104, 94, 130) : Tone(seed, 1.22f); var slate = new Color(40, 42, 48, 130);
        // smooth walls, crisp edges: one slim ledge above the shops and a slim cornice on top
        trim = Tone(seed, 1.22f) with { A = 235 }; float round = 0.3f, flat = w - round * 2, eave = h; var plan = Shell(b, at, fwd, w, d, round, 3, 0, h, kind, seed, trim, 4.9f, face); Band(b, plan, Ledge(4.98f), trim);
        int shops = Math.Max(1, (int)MathF.Round(flat / 9)); float sw = flat / shops, full = flat / w; for (int k = 0; k < shops; k++)
        {
            float x0 = full * (-1 + 2f * k / shops), x1 = full * (-1 + 2f * (k + 1) / shops), xm = (x0 + x1) / 2; var c = Cloth[g.Next(Cloth.Length)]; int look = 1 + g.Next(14); bool shut = look > 10; Face(b, P(x0, 1, 0), P(x1, 1, 0), 0, 4.9f, o, seed % 16, look, sw, 231); b.Rounded(P(xm, 1, 4.22f) + o * 0.10f, f3 * (sw / 2 - 0.35f), up * 0.42f, o * 0.20f, 0.03f, new Color(34, 36, 40, 235)); string name = Shops[g.Next(Shops.Length)]; Sign(b, name, P(xm, 1, 4.22f) + o * 0.315f, right, o, 0.66f, shut || look % 3 == 0 ? (byte)234 : (byte)232, sw - 0.9f);
            foreach (float x in new[] { x0, x1 }) b.Rounded(P(x, 1, 2.4f) + o * 0.02f, f3 * 0.26f, up * 2.45f, o * 0.20f, 0.04f, trim);
            if (!shut) { Vector3 Q(float x, float z) => P(x, 1, 0.07f) + o * z; Mapped(b, Q(x0, 0.15f), Q(x1, 0.15f), Q(x1, 5.1f), Q(x0, 5.1f), up, (0, 0), (1, 0), (1, 1), (0, 1), (byte)(90 + look * 14), 203); }
        }
        if (g.Next(5) < 2)
        {   // an upright neon sign standing out from the wall, seen from far down the road
            string[] names = ["HOTEL", "BAR", "CINEMA", "DINER", "JAZZ CLUB", "PARKING", "MOTEL", "GARAGE", "PHARMACY", "LOUNGE", "ARCADE"]; string t = names[g.Next(names.Length)]; const float tall = 1.35f; float len = tall * (signWide[SignId(t)] * 80 / 128 + 0.5f); if (len < h - 6.5f) { var m = P(g.Next(2) == 0 ? -0.82f : 0.82f, 1, 6.0f + len / 2) + o * (0.45f + tall / 2); b.Box(m, f3, new(0.24f, len + 0.12f, tall + 0.12f), Iron); foreach (int s in new[] { -1, 1 }) Board(b, SignId(t), m + f3 * (s * 0.135f), -up, f3 * s, len, tall, 233); foreach (float y in new[] { -0.4f, 0.4f }) b.Box(m + up * (len * y) - o * (tall / 2 + 0.2f), o, new(0.6f, 0.07f, 0.07f), Iron); }
        }
        // the roof
        if (g.Next(3) == 0) { eave = h + 3.4f * (1 + g.Next(2)); Shell(b, at, fwd, w * 0.76f, d * 0.7f, round, 3, h, eave, kind, seed, trim); } // a set-back top floor
        Clutter(b, P(0, 0, eave), f3, o, w * 0.6f, d * 0.5f, g); if (seed % 8 == 1 && eave == h)
        {   // a hoarding on the roof, lit from below
            string t = new[] { "SPEED SHOP", "TYRES", "THEATRE", "AIRPORT" }[g.Next(4)]; var m = P(0, 0.55f, h + 4.1f); b.Box(m - o * 0.14f, f3, new(w * 0.72f, 3.7f, 0.2f), Iron); Board(b, SignId(t), m, right, o, w * 0.70f, 3.5f, 234); foreach (float x in new[] { -0.3f, 0, 0.3f }) { b.Box(m + f3 * (w * x) - up * 2.9f - o * 0.2f, f3, new(0.16f, 2.4f, 0.16f), Iron); b.Box(m + f3 * (w * x) - up * 1.95f + o * 0.9f, f3, new(0.5f, 0.12f, 0.2f), CityLamp); }
        }
    }
    /// <summary>Now and then a water tank on legs; otherwise the roofs stay clean.</summary>
    static void Clutter(Builder b, Vector3 at, Vector3 f, Vector3 o, float w, float d, Random g)
    {
        var up = Vector3.UnitY; Vector3 Q() => at + f * ((g.NextSingle() - 0.5f) * w) + o * ((g.NextSingle() - 0.5f) * d);
        if (g.Next(6) == 0) { var t = Q(); foreach (int a in new[] { -1, 1 }) foreach (int c in new[] { -1, 1 }) b.Box(t + f * a + o * c + up * 1.3f, f, new(0.14f, 2.6f, 0.14f), Iron); b.Box(t + up * 2.6f, f, new(2.9f, 0.14f, 2.9f), Iron); b.Lathe(t + up * 2.65f, [new(1.42f, 0), new(1.46f, 1.2f), new(1.42f, 2.5f), new(1.5f, 2.52f), new(0, 3.5f)], 16, new Color(82, 60, 46, 130)); }
    }
    /// <summary>A smooth ring of skin or cloth between two oval cross-sections. u and v are the half axes' directions.</summary>
    static void Loft(Builder b, Vector3 a, Vector3 c, Vector3 u, Vector3 v, Vector2 ra, Vector2 rc, int sides, Color col)
    {
        for (int k = 0; k < sides; k++)
        {
            (Vector3 p, Vector3 q, Vector3 n) E(int i) { float t = (i + 0.5f) * MathF.Tau / sides, x = MathF.Cos(t), y = MathF.Sin(t); return (a + u * (x * ra.X) + v * (y * ra.Y), c + u * (x * rc.X) + v * (y * rc.Y), Vector3.Normalize(u * (x / MathF.Max(0.02f, ra.X + rc.X)) + v * (y / MathF.Max(0.02f, ra.Y + rc.Y)))); }
            var (p0, q0, n0) = E(k); var (p1, q1, n1) = E(k + 1); bool flip = Vector3.Dot(Vector3.Cross(p1 - p0, q1 - p0) + Vector3.Cross(q1 - p0, q0 - p0), n0 + n1) < 0; void T(Vector3 x, Vector3 nx, Vector3 y, Vector3 ny, Vector3 z, Vector3 nz) { b.Vert(x, nx, col); if (flip) { b.Vert(z, nz, col); b.Vert(y, ny, col); } else { b.Vert(y, ny, col); b.Vert(z, nz, col); } } T(p0, n0, p1, n1, q1, n1); T(p0, n0, q1, n1, q0, n0);
        }
    }
    static void Limb(Builder b, Vector3 a, Vector3 c, float r0, float r1, Color col) { var d = Vector3.Normalize(c - a); var u = Vector3.Normalize(Vector3.Cross(d, MathF.Abs(d.Y) > 0.9f ? Vector3.UnitX : Vector3.UnitY)); Loft(b, a - d * r0 * 0.3f, c + d * r1 * 0.3f, u, Vector3.Cross(d, u), new(r0), new(r1), 6, col); }
    static void Egg(Builder b, Vector3 o, Vector3 f, Vector3 s, Vector3 u, float rf, float rs, float ru, float from, float to, Color col)
    {
        const int A = 8, B = 5; (Vector3 p, Vector3 n) E(int i, int j) { float t = i * MathF.Tau / A, e = MathF.PI * (from + (to - from) * j / B - 0.5f), x = MathF.Cos(t) * MathF.Cos(e), y = MathF.Sin(t) * MathF.Cos(e), z = MathF.Sin(e); return (o + f * (x * rf) + s * (y * rs) + u * (z * ru), Vector3.Normalize(f * (x / rf) + s * (y / rs) + u * (z / ru))); }
        for (int i = 0; i < A; i++) for (int j = 0; j < B; j++) { var (p, q, r, t) = (E(i, j), E(i + 1, j), E(i + 1, j + 1), E(i, j + 1)); bool flip = Vector3.Dot(Vector3.Cross(q.p - p.p, r.p - p.p) + Vector3.Cross(r.p - p.p, t.p - p.p), p.n + r.n) < 0; foreach (var w in flip ? new[] { p, r, q, p, t, r } : new[] { p, q, r, p, r, t }) b.Vert(w.p, w.n, col); }
    }
    /// <summary>A person with real proportions: rounded body, two-part arms and legs, and one of several ways to stand. Some of a cheering crowd jump now and then, each in their own time.</summary>
    static void Person(Builder b, Vector3 at, Vector3 to, int seed, bool cheer)
    {
        b.Small = true; var g = new Random(seed * 7919 + 13); int pose = cheer ? g.Next(10) switch { 0 or 1 => 1, 2 or 3 => 2, 4 => 3, 5 => 4, 6 => 5, 7 => 6, _ => 0 } : g.Next(4) == 0 ? 6 : 0; bool jumps = cheer && pose is 1 or 4 && g.Next(3) > 0; byte m = (byte)(jumps ? 132 + g.Next(8) : 130); Color C(int r, int gr, int bl) => new((byte)r, (byte)gr, (byte)bl, m);
        Color[] tops = [C(46, 56, 76), C(222, 218, 208), C(118, 122, 128), C(178, 160, 132), C(92, 100, 78), C(66, 68, 74), C(112, 132, 152), C(196, 190, 178), C(126, 62, 58), C(74, 94, 108), C(160, 124, 92), C(40, 42, 48)], lows = [C(52, 66, 92), C(40, 44, 54), C(148, 132, 106), C(78, 88, 104), C(92, 86, 78)], skins = [C(232, 190, 160), C(214, 164, 130), C(168, 118, 86), C(112, 76, 56)], hairs = [C(44, 34, 28), C(92, 64, 42), C(170, 136, 88), C(26, 24, 26), C(140, 136, 132)];
        Color top = tops[g.Next(tops.Length)], low = lows[g.Next(lows.Length)], skin = skins[g.Next(4)], hair = hairs[g.Next(5)], sleeve = g.Next(2) == 0 ? top : skin, shoe = g.Next(2) == 0 ? C(232, 230, 224) : C(44, 40, 38); bool woman = g.Next(2) == 0, walks = !cheer && g.Next(3) > 0, shorts = g.Next(4) == 0; float turn = (g.NextSingle() - 0.5f) * (cheer ? 0.7f : 0.3f), s = (woman ? 0.94f : 1.0f) + g.NextSingle() * 0.08f, wide = (woman ? 0.90f : 1.02f) + g.NextSingle() * 0.12f;
        var f = Vector3.Normalize(to with { Y = 0 }); f = Vector3.Normalize(f * MathF.Cos(turn) + Vector3.Cross(Vector3.UnitY, f) * MathF.Sin(turn)); var sd = Vector3.Cross(Vector3.UnitY, f); var up = Vector3.UnitY; float lean = (g.NextSingle() - 0.5f) * 0.05f; Vector3 P(float x, float y, float z) => at + f * (x * s) + up * (y * s) + sd * ((z * wide + lean * y) * s);
        float stride = walks ? 0.20f : 0.02f + g.NextSingle() * 0.05f, apart = 0.10f + g.NextSingle() * 0.05f; foreach (int q in new[] { -1, 1 })
        {
            float w = q * stride; Vector3 hip = P(0, 0.91f, q * 0.085f), knee = P(w * 0.6f + 0.03f, 0.49f, q * (apart * 0.5f + 0.045f)), ankle = P(w - (walks && q < 0 ? 0.06f : 0), walks && q < 0 ? 0.13f : 0.08f, q * apart); Limb(b, hip, knee, 0.088f * s, 0.062f * s, low); Limb(b, knee, ankle, shorts ? 0.05f * s : 0.06f * s, 0.045f * s, shorts ? skin : low); Egg(b, ankle + f * 0.055f * s - up * 0.035f * s, f, sd, up, 0.13f * s, 0.048f * s, 0.05f * s, 0, 1, shoe);
            Vector3 sh = P(0, 1.41f, q * 0.175f), el, ha; switch (pose) { case 1: el = P(0.08f, 1.62f, q * 0.29f); ha = P(0.06f, 1.90f, q * (0.16f + g.NextSingle() * 0.16f)); break; case 2: el = P(0.12f, 1.16f, q * 0.25f); ha = P(0.33f, 1.30f, q * 0.035f); break; case 3: el = P(0.20f, 1.24f, q * 0.19f); ha = P(0.36f, 1.53f, q * 0.05f); break; case 4 when q > 0: el = P(0.10f, 1.62f, 0.27f); ha = P(0.08f, 1.91f, 0.20f); break; case 5: el = P(0.08f, 1.14f, q * 0.24f); ha = P(0.19f, 1.19f + q * 0.02f, -q * 0.10f); break; case 6: el = P(-0.08f, 1.17f, q * 0.36f); ha = P(0.05f, 1.00f, q * 0.16f); break; default: float sw = walks ? -q * 0.13f : 0.03f; el = P(-0.02f + sw * 0.4f, 1.14f, q * 0.225f); ha = P(0.05f + sw, 0.90f, q * 0.215f); break; }
            Limb(b, sh, el, 0.055f * s, 0.043f * s, top); Limb(b, el, ha, 0.041f * s, 0.030f * s, sleeve); Egg(b, ha + Vector3.Normalize(ha - el) * 0.045f * s, f, sd, up, 0.042f * s, 0.036f * s, 0.05f * s, 0, 1, skin); if (pose == 3 && q > 0) b.Box(P(0.40f, 1.58f, 0), f, new(0.012f, 0.085f, 0.165f), C(24, 24, 28));
        }
        (float y, float rs, float rf)[] body = woman ? [(0.84f, 0.165f, 0.120f), (0.96f, 0.155f, 0.112f), (1.10f, 0.125f, 0.092f), (1.28f, 0.160f, 0.118f), (1.41f, 0.165f, 0.092f), (1.49f, 0.060f, 0.055f)] : [(0.84f, 0.155f, 0.112f), (0.98f, 0.155f, 0.110f), (1.14f, 0.160f, 0.110f), (1.31f, 0.190f, 0.122f), (1.43f, 0.180f, 0.095f), (1.50f, 0.064f, 0.060f)]; for (int k = 0; k + 1 < body.Length; k++) { var (a, c) = (body[k], body[k + 1]); Loft(b, P(0, a.y, 0), P(0, c.y, 0), sd, f, new Vector2(a.rs * wide, a.rf) * s, new Vector2(c.rs * wide, c.rf) * s, 8, k == 0 ? low : top); }
        Limb(b, P(0, 1.48f, 0), P(0.01f, 1.57f, 0), 0.05f * s, 0.046f * s, skin); var head = P(0.02f, 1.665f, 0); Egg(b, head, f, sd, up, 0.094f * s, 0.078f * s, 0.118f * s, 0, 1, skin); int style = g.Next(5); if (style == 0) { var cap = tops[g.Next(tops.Length)]; Egg(b, head + up * 0.03f * s - f * 0.005f, f, sd, up, 0.104f * s, 0.088f * s, 0.105f * s, 0.5f, 1, cap); b.Box(head + up * 0.035f * s + f * 0.125f * s, f, new(0.10f * s, 0.014f, 0.13f * s), cap); } else Egg(b, head + up * 0.022f * s - f * 0.018f * s, f, sd, up, 0.098f * s, 0.088f * s, 0.112f * s, 0.42f, 1, hair); if (woman && style != 1) Loft(b, head - f * 0.045f * s + up * 0.03f * s, head - f * 0.065f * s - up * 0.20f * s, sd, f, new Vector2(0.084f, 0.06f) * s, new Vector2(0.07f, 0.03f) * s, 7, hair);
        if (pose == 1 && g.Next(4) == 0) { var c = P(0.06f, 2.06f, 0); b.Box(c, sd, new(0.72f, 0.30f, 0.02f), C(232, 228, 218)); b.Box(c, sd, new(0.5f, 0.06f, 0.03f), C(126, 62, 58)); }
        b.Small = false;
    }
    static readonly List<(Vector3 at, Vector3 fwd)> parked = new();
    static void Parked(Builder b, Vector3 at, Vector3 fwd, int seed)
    {
        parked.Add((at, Vector3.Normalize(fwd)));
        var c = (seed % 7) switch { 0 => new Color(158, 46, 42, 160), 1 => new Color(226, 224, 216, 160), 2 => new Color(58, 84, 112, 160), 3 => new Color(54, 58, 62, 160), 4 => new Color(196, 158, 84, 160), 5 => new Color(98, 124, 104, 160), _ => new Color(168, 172, 176, 160) }; var glass = new Color(34, 42, 50, 160); var up = Vector3.UnitY; var side = Vector3.Cross(fwd, up); bool van = seed % 5 == 0; float half = van ? 2.3f : 2.05f;
        void Shape(Vector2[] q, float w, Color col) { for (int s = -1; s <= 1; s += 2) for (int k = 1; k + 1 < q.Length; k++) { Vector3 V(int i) => at + fwd * q[i].X + up * q[i].Y + side * (s * w / 2); Flat(b, V(0), V(k), V(k + 1), V(k + 1), side * s, col); } for (int k = 0; k < q.Length; k++) { var (a, e) = (q[k], q[(k + 1) % q.Length]); var n = fwd * (a.Y - e.Y) + up * (e.X - a.X); Vector3 V(Vector2 p, int s) => at + fwd * p.X + up * p.Y + side * (s * w / 2); if (Vector3.Dot(n, fwd * ((a.X + e.X) / 2) + up * ((a.Y + e.Y) / 2 - 0.9f)) < 0) n = -n; Flat(b, V(a, -1), V(e, -1), V(e, 1), V(a, 1), n, col); } }
        Shape(van ? [new(-half, 0.34f), new(-half, 1.1f), new(half - 0.3f, 1.05f), new(half, 0.85f), new(half, 0.34f)] : [new(-half, 0.34f), new(-half + 0.05f, 0.86f), new(-1.2f, 0.93f), new(0.9f, 0.92f), new(half - 0.1f, 0.78f), new(half, 0.34f)], 1.72f, c); Shape(van ? [new(-half + 0.05f, 1.1f), new(-half + 0.15f, 1.95f), new(1.0f, 1.95f), new(1.7f, 1.06f)] : [new(-1.5f, 0.92f), new(-1.0f, 1.36f), new(0.25f, 1.38f), new(0.95f, 0.91f)], 1.5f, glass); b.Box(at + up * (van ? 1.97f : 1.39f) + fwd * (van ? -0.55f : -0.38f), fwd, new(van ? 3.1f : 1.25f, 0.06f, 1.44f), c);
        foreach (float x in new[] { -1.25f, 1.25f }) foreach (int s in new[] { -1, 1 }) for (int k = 0; k < 10; k++) { Vector3 R(int i) { float a = i * MathF.Tau / 10; return (fwd * MathF.Cos(a) + up * MathF.Sin(a)) * 0.33f; } var m = at + fwd * x + up * 0.33f + side * (s * 0.88f); Flat(b, m, m + R(k), m + R(k + 1), m + R(k + 1), side * s, k % 2 == 0 ? new Color(30, 30, 33, 130) : new Color(36, 36, 40, 130)); Flat(b, m + R(k), m + R(k + 1), m + R(k + 1) - side * (s * 0.2f), m + R(k) - side * (s * 0.2f), R(k) + R(k + 1), new Color(26, 26, 29, 130)); }
        foreach (int s in new[] { -1, 1 }) { b.Box(at + fwd * half + up * 0.68f + side * (s * 0.6f), fwd, new(0.06f, 0.16f, 0.3f), new Color(244, 240, 226, 255)); b.Box(at - fwd * half + up * 0.74f + side * (s * 0.62f), fwd, new(0.06f, 0.16f, 0.3f), new Color(150, 30, 30, 255)); }
    }
    /// <summary>Everything that makes the city feel lived in: parked cars, spectators, a grandstand, pennants, zebra crossings with lights, the beach and its big wheel, hills behind.</summary>
    static void Life(Builder b, Baked tk, float shore, List<(Vector2 p, float r)> used, Random g)
    {
        float h = tk.Def.Half; int n = tk.P.Length; Vector3 V(int i, float l, float y = 0) { i = (i % n + n) % n; var p = tk.P[i] + tk.N[i] * l; return new(p.X, y, p.Y); } Vector3 T(int i) { var t = tk.T[(i % n + n) % n]; return new(t.X, 0, t.Y); } Vector3 N(int i, int s) { var t = tk.N[(i % n + n) % n]; return new Vector3(t.X, 0, t.Y) * s; }
        bool Street(int i, int s, int reach = 3) { for (int k = -reach; k <= reach; k++) { int q = ((i + k) % n + n) % n; if (tk.Mall[q] || tk.Tube[q] || tk.Wide[q, s] > 0 || MathF.Abs(tk.H[q]) > 0.2f) return false; } return true; } bool Clear(Vector3 p, float min) { var q = new Vector2(p.X, p.Z); return q.Y > shore + 1.5f && tk.P.All(x => Vector2.DistanceSquared(x, q) > min * min); }
        int stand = tk.Nearest(new(tk.P[0].X + 40, tk.P[0].Y)); bool Stand(int i, int s) => s == 1 && Math.Abs(i - stand) < 26;
        for (int s = 0; s < 2; s++)
        {
            int sg = s * 2 - 1; for (int i = 3; i < n - 3; i++)
            {
                if (MathF.Abs(tk.Bend[i]) > 0.012f && !tk.Mall[i] && !tk.Tube[i]) { Vector3 K(int q, float l) => V(q, sg * l, tk.H[q % n] + 0.035f); Flat(b, K(i, h - 0.66f), K(i, h + 0.05f), K(i + 1, h + 0.05f), K(i + 1, h - 0.66f), Vector3.UnitY, i % 2 == 0 ? new Color(190, 50, 44, 255) : new Color(238, 236, 230, 255)); } // painted kerb
                if (!Street(i, s)) continue; var o = N(i, sg);
                if (i % 19 == 2 && g.Next(4) != 0) { var p = V(i, sg * (h + 3.05f), -0.06f); if (Clear(p, h + 2)) Parked(b, p, T(i) * (s == 0 ? 1 : -1), g.Next(1000)); }
                float busy = 0.5f + 0.5f * MathF.Sin(i * 0.11f + s * 2); if (g.NextSingle() < 0.03f * busy * busy) { var p = V(i, sg * (h + 1.25f + g.NextSingle() * 0.5f)) + T(i) * g.NextSingle(); if (Clear(p, h + 0.9f)) Person(b, p, -o, i * 2 + s, true); }
                if (g.Next(140) == 0) { var p = V(i, sg * (h + 6.2f + g.NextSingle())); if (Clear(p, h + 5)) Person(b, p, T(i) * (g.Next(2) * 2 - 1), i * 2 + s + 9000, false); }
                if (i % 47 == 5) { var p = V(i, sg * (h + 6.6f)); if (Clear(p, h + 5)) { var wood = new Color(92, 70, 54, 235); b.Rounded(p + Vector3.UnitY * 0.45f, T(i) * 0.95f, Vector3.UnitY * 0.07f, o * 0.27f, 0.06f, wood); b.Rounded(p + Vector3.UnitY * 0.84f + o * 0.25f, T(i) * 0.95f, Vector3.UnitY * 0.2f, o * 0.06f, 0.05f, wood); foreach (int q in new[] { -1, 1 }) b.Box(p + T(i) * (q * 0.7f) + Vector3.UnitY * 0.22f, T(i), new(0.08f, 0.44f, 0.45f), CitySteel); } }
            }
        }
        // grandstand beside the start
        if (Street(stand, 1, 24)) for (int k = -22; k < 22; k++) for (int row = 0; row < 6; row++)
        { int i = stand + k; var p = V(i, h + 2.4f + row * 0.95f, 0.5f + row * 0.55f); b.Box(p - Vector3.UnitY * (0.25f + row * 0.275f), T(i), new(tk.Step + 0.1f, 0.5f + row * 0.55f, 0.95f), row % 2 == 0 ? new Color(206, 208, 212, 130) : new Color(176, 180, 188, 130)); for (int q = 0; q < 3; q++) if (g.Next(9) != 0) Person(b, p + T(i) * (q * 0.66f - 0.66f + (g.NextSingle() - 0.5f) * 0.2f) + N(i, -1) * (g.NextSingle() * 0.25f), N(i, -1), i * 40 + row * 3 + q, true); if (row == 5) { b.Box(V(i, h + 5.2f, 6.9f), T(i), new(tk.Step + 0.05f, 0.14f, 7.2f), new Color(190, 50, 44, 130)); if (k % 8 == 0) b.Box(V(i, h + 8.3f, 3.5f), T(i), new(0.22f, 6.8f, 0.22f), CitySteel); } }
        Color[] flag = [new(150, 62, 54, 130), new(226, 222, 212, 130), new(70, 86, 110, 130), new(186, 150, 96, 130)]; // zebra crossings
        for (int i = 60; i < n - 30; i += 118)
        {
            if (!Street(i, 0, 4) || !Street(i, 1, 4)) continue; for (float l = -h + 1.2f; l < h - 1; l += 1.3f) b.Box(V(i, l, 0.02f), T(i), new(3.6f, 0.03f, 0.65f), new Color(232, 232, 228, 255));
        }
        // the beach
        var (lo, hi) = (tk.Min.X - 60, tk.Max.X + 120); float Beach(float z) => -0.5f - (shore - z) / 34 * 2.1f; for (float x = lo; x < hi; x += 17f) { float z = shore - 4 - g.NextSingle() * 17; var p = new Vector3(x + g.NextSingle() * 3, Beach(z), z); int what = g.Next(5); if (what < 2) { b.Lathe(p, [new(0.04f, 0), new(0.04f, 2.1f), new(1.5f, 1.9f), new(0, 2.6f)], 9, Cloth[g.Next(4)]); b.Box(p + new Vector3(1.4f, 0.18f, 0), -Vector3.UnitZ, new(1.9f, 0.14f, 0.75f), CityWhite); b.Box(p + new Vector3(-1.4f, 0.04f, 0.4f), -Vector3.UnitZ, new(1.8f, 0.04f, 0.85f), Cloth[g.Next(4)]); Person(b, p + new Vector3(0.6f, 0, -1.6f), new(0.8f, 0, 0.6f), (int)x + 500, false); } else if (what == 2) Palm(b, p, 1 + g.NextSingle() * 0.3f, (int)x); else Person(b, p, Vector3.Normalize(new(g.NextSingle() - 0.5f, 0, 0.6f)), (int)x + 700, g.Next(4) == 0); }
        // the promenade: lawns with palms between the road and the beach
        for (float x = lo; x < hi; x += 34) { var c = new Vector2(x + 12, shore + 9); if (!new[] { -13f, 0, 13 }.All(q => tk.P.All(t => Vector2.DistanceSquared(t, c + new Vector2(q, 5)) > (h + 6) * (h + 6)))) continue; b.Box(new(c.X, 0.02f, c.Y), Vector3.UnitX, new(26, 0.24f, 9), new Color(206, 200, 188, 130)); b.Box(new(c.X, 0.1f, c.Y), Vector3.UnitX, new(25.4f, 0.24f, 8.4f), Grass); for (int k = 0; k < 2; k++) Palm(b, new(c.X - 7 + k * 14 + g.NextSingle() * 4, 0.2f, c.Y + g.NextSingle() * 3 - 1.5f), 1.05f + g.NextSingle() * 0.3f, (int)x + k); for (int k = 0; k < 1; k++) Person(b, new(c.X + g.Next(26) - 13, 0, c.Y + 6.3f), Vector3.UnitX * (k % 2 * 2 - 1), (int)x * 3 + k, false); }
        // pier with a big wheel
        float px = tk.P[0].X + 190; var plank = new Color(150, 118, 86, 130); b.Box(new(px, 0, shore - 42), -Vector3.UnitZ, new(84, 0.5f, 11), plank); b.Box(new(px, 0, shore - 88), -Vector3.UnitZ, new(34, 0.5f, 52), plank); for (int k = 0; k < 10; k++) foreach (int s in new[] { -1, 1 }) b.Lathe(new(px + s * 4.5f, -4, shore - 8 - k * 8), [new(0.3f, 0), new(0.3f, 4)], 7, plank); for (int k = 0; k < 6; k++) { var q = new Vector3(px + (k % 2 * 2 - 1) * 3.9f, 0.25f, shore - 14 - k * 8); b.Box(q + Vector3.UnitY * 1.2f, Vector3.UnitX, new(2.4f, 2.4f, 3), CityWhite); b.Lathe(q + Vector3.UnitY * 2.4f, [new(2.3f, 0), new(0, 1.4f)], 4, Cloth[k % 4]); }
        var hub = new Vector3(px, 23, shore - 90); const float wr = 19; const int cabins = 16; foreach (int s in new[] { -1, 1 }) { foreach (int q in new[] { -1, 1 }) { Vector3 foot = new(px + q * 9, 0.2f, hub.Z + s * 2.2f), top = hub + new Vector3(0, 0, s * 1.6f); Tube3(b, foot, top, 0.35f, CityWhite); } for (int k = 0; k < cabins * 2; k++) { Vector3 R(float a) => hub + new Vector3(MathF.Cos(a), MathF.Sin(a), 0) * wr + new Vector3(0, 0, s * 1.1f); float a0 = k * MathF.Tau / cabins / 2, a1 = (k + 1) * MathF.Tau / cabins / 2; Tube3(b, R(a0), R(a1), 0.16f, CityWhite); if (k % 2 == 0) Tube3(b, hub + new Vector3(0, 0, s * 1.1f), R(a0), 0.07f, CityWhite); } }
        for (int k = 0; k < cabins; k++) { float a = k * MathF.Tau / cabins; var c = hub + new Vector3(MathF.Cos(a), MathF.Sin(a), 0) * wr - Vector3.UnitY * 1.5f; b.Lathe(c - Vector3.UnitY * 1.1f, [new(0, 0), new(1.1f, 0.1f), new(1.25f, 0.9f)], 9, flag[k % 4]); b.Lathe(c + Vector3.UnitY * 0.9f, [new(1.35f, 0), new(0, 0.7f)], 9, flag[k % 4]); for (int q = 0; q < 4; q++) { float e = q * MathF.PI / 2; b.Box(c + new Vector3(MathF.Cos(e), 0.35f, MathF.Sin(e)) * 1.1f, Vector3.UnitX, new(0.07f, 1.2f, 0.07f), CityWhite); } }
        for (int k = 0; k < 9; k++) { var p = new Vector3(tk.Min.X + g.NextSingle() * (tk.Max.X - tk.Min.X), -2.2f, shore - 110 - g.Next(300)); b.Box(p + Vector3.UnitY * 0.4f, Vector3.UnitX, new(7, 1, 2), plank); var t = p + Vector3.UnitY * 10; b.Tri2(t, p + new Vector3(0.2f, 1.6f, 0), p + new Vector3(-3.4f, 1.6f, 0), p + new Vector3(-3.4f, 1.6f, 0), CityWhite); b.Tri2(t, p + new Vector3(0.5f, 1.6f, 0), p + new Vector3(3.3f, 1.4f, 0), p + new Vector3(3.3f, 1.4f, 0), flag[k % 4]); }
        // green hills behind the city
        for (int k = 0; k < 16; k++) { float a = MathF.PI * (-0.05f + 1.1f * k / 15), r = 900 + g.Next(260); var p = (tk.Min + tk.Max) / 2 + new Vector2(MathF.Cos(a) * (r + 260), MathF.Sin(a) * r); if (p.Y < shore + 320) continue; float w = 260 + g.Next(180), y = 70 + g.Next(90); b.Lathe(new(p.X, -3, p.Y), [new(w, 0), new(w * 0.78f, y * 0.30f), new(w * 0.5f, y * 0.72f), new(w * 0.25f, y * 0.94f), new(0, y)], 18, new Color(96, 118, 78, 130)); }
    }
    static void Tube3(Builder b, Vector3 a, Vector3 c, float r, Color col) { var d = Vector3.Normalize(c - a); var u = Vector3.Normalize(Vector3.Cross(d, MathF.Abs(d.Y) > 0.9f ? Vector3.UnitX : Vector3.UnitY)); var v = Vector3.Cross(d, u); for (int k = 0; k < 6; k++) { Vector3 R(int i) { float t = i * MathF.Tau / 6; return (u * MathF.Cos(t) + v * MathF.Sin(t)) * r; } Flat(b, a + R(k), a + R(k + 1), c + R(k + 1), c + R(k), R(k) + R(k + 1), col); } }
    static void City(Builder b, Baked tk, float shore)
    {
        float h = tk.Def.Half; int n = tk.P.Length; Vector3 V(int i, float l, float y, bool deck = false) { i = (i % n + n) % n; var p = tk.P[i] + tk.N[i] * l; return new(p.X, y + (deck ? tk.H[i] : 0), p.Y); } Vector3 N3(int i, float s) { var q = tk.N[(i % n + n) % n] * s; return new(q.X, 0, q.Y); } Vector3 T3(int i) { var q = tk.T[(i % n + n) % n]; return new(q.X, 0, q.Y); }
        var used = new List<(Vector2 p, float r)>(); bool Free(Vector2 p, float r) => p.Y - r > shore + 3 && used.All(q => Vector2.DistanceSquared(q.p, p) > (q.r + r) * (q.r + r));
        float Gap(Vector2 p) { float best = 1e12f; for (int i = 0; i < n; i++) best = MathF.Min(best, Vector2.DistanceSquared(tk.P[i], p)); return MathF.Sqrt(best); }

        // ---- glass buildings behind every wall outside the mall ----
        for (int s = 0; s < 2; s++)
        {
            int sg = s * 2 - 1; bool On(int i) { i = (i % n + n) % n; return tk.Wide[i, s] > 0.25f && !tk.Mall[i] && !tk.Tube[i]; } const float deep = 24;
            for (int start = 0; start < n; start++)
            {
                if (!On(start) || On(start - 1)) continue; int len = 0; while (len < n && On(start + len)) len++; float tall = 0, curl = 0; for (int k = 0; k < len; k++) { tall = MathF.Max(tall, tk.Wide[(start + k) % n, s]); curl = MathF.Max(curl, tk.Curl[(start + k) % n, s]); } float top = curl > 0.5f ? 44 : tall > 18 ? 74 : 30; int style = curl > 0.5f ? 0 : 1;
                float High(int k) => k < len * 0.34f ? top * 0.72f : k < len * 0.72f ? top : top * 0.55f;
                (float x, float y) Lip(int k) { int i = (start + k + n) % n; var (x, y, a) = Baked.Arc(tk.Wide[i, s], tk.Curl[i, s]); return (x, y + tk.H[i]); } float Front(int k) { int i = (start + k + n) % n; var (x, _, a) = Baked.Arc(tk.Wide[i, s], tk.Curl[i, s]); return a > MathF.PI / 2 + 0.01f ? x : 7.05f; }
                void Cap(int k, float y1, float dir) { var (_, ly) = Lip(k); float f = Front(k); int i = start + k; var d = T3(i) * dir; Face(b, V(i, sg * (h + 7.05f), 0), V(i, sg * (h + 7 + deep), 0), 0, y1, d, style, 3, deep); if (f < 7) Face(b, V(i, sg * (h + f), 0), V(i, sg * (h + 7.05f), 0), ly, y1, d, style, 3, 7 - f); }
                for (int k = 0; k < len; k++)
                {
                    int i = start + k, j = k + 1 < len ? k + 1 : k; var (x0, y0) = Lip(k); var (x1, y1) = Lip(j); float f0 = Front(k), f1 = Front(j), hi = High(k); if (k + 1 == len) break; var o = N3(i, -sg);
                    // front above the drivable part, a ledge between both, then back and roof
                    Vector3 a = V(i, sg * (h + f0), 0), c = V(i + 1, sg * (h + f1), 0); { Color C(int u) => new((byte)(u * 255), (byte)9, (byte)(style * 16 + 3), (byte)230); var (p, q, r, t) = (a with { Y = y0 }, c with { Y = y1 }, c with { Y = hi }, a with { Y = hi }); bool flip = Vector3.Dot(Vector3.Cross(q - p, r - p), o) < 0; foreach (var (w, u) in flip ? new[] { (p, 0), (r, 1), (q, 1), (p, 0), (t, 0), (r, 1) } : new[] { (p, 0), (q, 1), (r, 1), (p, 0), (r, 1), (t, 0) }) b.Vert(w, o, C(u)); }
                    if (f0 > x0 + 0.05f || f1 > x1 + 0.05f) Flat(b, V(i, sg * (h + x0), y0), V(i + 1, sg * (h + x1), y1), c with { Y = y1 }, a with { Y = y0 }, Vector3.UnitY, CityWhite); else { Vector3 a1 = a with { Y = y0 + 0.35f } + o * 0.15f, c1 = c with { Y = y1 + 0.35f } + o * 0.15f; b.Box((a1 + c1) / 2, Vector3.Normalize(c1 - a1), new(Vector3.Distance(a1, c1) + 0.12f, 0.7f, 0.5f), CityWhite); }
                    Face(b, V(i, sg * (h + 7 + deep), 0), V(i + 1, sg * (h + 7 + deep), 0), 0, hi, -o, style, 3, 2.25f); Flat(b, a with { Y = hi }, c with { Y = hi }, V(i + 1, sg * (h + 7 + deep), hi), V(i, sg * (h + 7 + deep), hi), Vector3.UnitY, Concrete); b.Box(((a + c) / 2) with { Y = hi + 0.4f } + o * 0.1f, Vector3.Normalize(c - a), new(Vector3.Distance(a, c) + 0.1f, 1, 0.5f), CityWhite);
                    if (k > 0 && MathF.Abs(High(k) - High(k - 1)) > 1) { float lo = MathF.Min(High(k), High(k - 1)), up = MathF.Max(High(k), High(k - 1)); Face(b, V(i, sg * (h + f0), 0), V(i, sg * (h + 7 + deep), 0), lo, up, T3(i) * (High(k) > High(k - 1) ? -1 : 1), style, 3, deep); }
                    // slim white fins give the big front some depth
                    if (k % 8 == 3) b.Box((a with { Y = (y0 + hi) / 2 }) + o * 0.35f, T3(i), new(0.22f, hi - y0, 0.8f), CityWhite);
                    if (k % 5 == 0) used.Add((new Vector2(V(i, sg * (h + 7 + deep / 2), 0).X, V(i, sg * (h + 7 + deep / 2), 0).Z), deep * 0.62f));
                }
                Cap(0, High(0), -1); Cap(len - 1, High(len - 2), 1); start += len;
            }
        }
        Mall(b, tk, used); lamps.Clear();

        { int st = tk.Nearest(new(tk.P[0].X + 40, tk.P[0].Y)); for (int k = -24; k <= 24; k += 6) used.Add((tk.P[(st + k + n) % n] + tk.N[(st + k + n) % n] * (h + 6), 7)); } // room for the grandstand
        // ---- street life and buildings along the road ----
        var g = new Random(7); bool Busy(int i, int s, int reach) { for (int k = -reach; k <= reach; k++) { int q = ((i + k) % n + n) % n; if (tk.Mall[q] || tk.Wide[q, s] > 0) return true; } return false; }
        for (int s = 0; s < 2; s++)
        {
            int sg = s * 2 - 1; for (int i = 4; i < n - 4; i++)
            {
                var side = tk.N[i] * sg; if (Busy(i, s, 3)) continue; bool sea = tk.P[i].Y + side.Y * (h + 30) < shore + 8;
                if ((i + s * 9) % 18 == 0 && tk.H[i] > -0.5f) { bool far = !sea && MathF.Abs(tk.H[i]) < 0.05f; Lantern(b, V(i, sg * (h + (far ? 4.9f : 2.1f)), 0) with { Y = tk.H[i] > 0.3f ? tk.H[i] - 0.4f : 0 }, N3(i, -sg), far ? 5.2f : 2.6f); }
                if (tk.H[i] > 0.3f || (i + s * 6) % 13 != 0) continue; var p = tk.P[i] + side * (tk.H[i] < -0.06f ? Ditch(tk, i) + 3.5f : h + 5.4f); if (Gap(p) < h + 4.5f || p.Y < shore + 2 || !Free(p, 1)) continue; if (sea || tk.P[i].Y < 60) Palm(b, new(p.X, 0, p.Y), 0.95f + g.NextSingle() * 0.35f, i * 2 + s); else Tree(b, new(p.X, 0, p.Y), 1.0f + g.NextSingle() * 0.3f, i);
            }
            for (int i = 2; i < n; )
            {
                float w = 15 + g.Next(5) * 3, d = 15 + g.Next(3) * 3; int mid = (i + (int)(w / 2 / tk.Step)) % n; var at = tk.P[mid] + tk.N[mid] * (sg * (h + 9.5f + d / 2)); var f = tk.T[mid]; var r = new Vector2(-f.Y, f.X); float rad = MathF.Max(w, d) * 0.56f;
                if (tk.P[mid].Y < 70 && tk.N[mid].Y * sg < -0.5f || Busy(mid, s, (int)(w / 2 / tk.Step) + 2) || !Free(at, rad) || new[] { (-1, -1), (-1, 1), (1, -1), (1, 1), (0, -1), (0, 1), (0, 0) }.Any(q => Gap(at + f * (q.Item1 * w / 2) + r * (q.Item2 * d / 2)) < h + 8)) { i += 3; continue; }
                used.Add((at, rad)); int kind = 2 + g.Next(2); float top = 4.9f + (3 + g.Next(6)) * 3.4f; House(b, at, f, -sg, w, d, top, kind, g.Next(16), g); i += (int)((w + 0.6f) / tk.Step) + (g.Next(5) == 0 ? 4 : 0);
            }
        }
        // ---- blocks behind, growing taller, and a skyline in the haze ----
        for (float x = tk.Min.X - 250; x < tk.Max.X + 250; x += 38) for (float z = shore + 24; z < tk.Max.Y + 250; z += 38)
        {
            var p = new Vector2(x, z); float w = 21 + g.Next(4) * 3, d = 21 + g.Next(4) * 3, far = Gap(p); int kind = new[] { 3, 1, 2, 2, 3, 3, 2, 0 }[g.Next(8)], seed = g.Next(16); double luck = g.NextDouble(); float top = 4.9f + (4 + g.Next(7)) * 3.4f; { int q = tk.Nearest(p); if (tk.P[q].Y < 70 && p.Y < tk.P[q].Y + 5) continue; } if (far < h + 10 + MathF.Max(w, d) * 0.72f || !Free(p, MathF.Max(w, d) * 0.6f)) continue;
            if (luck < 0.14) { b.Box(new(p.X, -0.05f, p.Y), Vector3.UnitX, new(32, 0.16f, 32), Grass); for (int k = 0; k < 6; k++) { var q = p + new Vector2(g.NextSingle() - 0.5f, g.NextSingle() - 0.5f) * 24; Tree(b, new(q.X, 0, q.Y), 1.1f + g.NextSingle() * 0.5f, k + seed); } continue; }
            if (luck > 0.90) { top += 46; kind = g.Next(2); } Tower(b, p, Vector2.UnitX, w, d, 0, top, kind, seed); if (luck > 0.90) Tower(b, p, Vector2.UnitX, w * 0.66f, d * 0.66f, top, top * 1.28f, kind, seed);
        }
        for (int i = 0; i < 110; i++) { float a = g.NextSingle() * MathF.Tau, r = 520 + g.NextSingle() * 420; var p = (tk.Min + tk.Max) / 2 + new Vector2(MathF.Cos(a), MathF.Sin(a)) * r; if (p.Y < shore + 40) continue; Tower(b, p, Vector2.UnitX, 30 + g.Next(20), 30 + g.Next(20), 0, 22 + g.Next(50) + (i % 6 == 0 ? 60 : 0), i % 6 == 0 ? g.Next(2) : 2 + g.Next(2), i & 15); }
        Streetside(b, tk, shore); Life(b, tk, shore, used, g);
        for (int i = 0; i < 7; i++) { var p = new Vector3(tk.Min.X + (i + 0.5f) / 7 * (tk.Max.X - tk.Min.X), -2.2f, shore - 130 - g.Next(260)); var fw = new Vector3(1, 0, 0); b.Box(p + new Vector3(0, 0.7f, 0), fw, new(11, 1.6f, 3.2f), CityWhite); b.Box(p + new Vector3(-1, 2, 0), fw, new(5, 1.3f, 2.4f), new Color(60, 74, 92, 255)); b.Box(p + new Vector3(-1, 2.8f, 0), fw, new(5.6f, 0.2f, 2.8f), CityWhite); }
    }

    /// <summary>The mall: shops on two floors, a gallery, daylight through an open steel roof. One side of the hall can be a drivable wall.</summary>
    static void Mall(Builder b, Baked tk, List<(Vector2, float)> used)
    {
        float h = tk.Def.Half; int n = tk.P.Length; Vector3 V(int i, float l, float y) { i = (i % n + n) % n; var p = tk.P[i] + tk.N[i] * l; return new(p.X, y + tk.H[i], p.Y); } Vector3 N3(int i, float s) { var q = tk.N[(i % n + n) % n] * s; return new(q.X, 0, q.Y); } Vector3 T3(int i) { var q = tk.T[(i % n + n) % n]; return new(q.X, 0, q.Y); } var up = Vector3.UnitY;
        for (int start = 0; start < n; start++)
        {
            if (!tk.Mall[start] || tk.Mall[(start + n - 1) % n]) continue; int len = 0; while (len < n && tk.Mall[(start + len) % n]) len++; var wall = new bool[2]; for (int k = 0; k < len; k++) for (int s = 0; s < 2; s++) wall[s] |= tk.Wide[(start + k) % n, s] > 0; float W(int s) => h + (wall[s] ? 8.2f : 10.5f); const float deep = 17, roof = 17, outer = 23; var tile = new Color(206, 209, 214, 204); var trim = new Color(248, 249, 251, 255);
            for (int k = 0; k < len; k++)
            {
                int i = start + k; var along = Vector3.Normalize(V(i + 1, 0, 0) - V(i, 0, 0)); for (int s = 0; s < 2; s++)
                {
                    int sg = s * 2 - 1; float w = W(s); var o = N3(i, -sg); Vector3 At(int q, float l, float y) => V(i + q, sg * l, y); void Strip(float l0, float y0, float l1, float y1, Vector3 nn, Color c) => Flat(b, At(0, l0, y0), At(1, l0, y0), At(1, l1, y1), At(0, l1, y1), nn, c);
                    Strip(h + 0.02f, 0, w, 0, up, tile);
                    // shops: one every 12 m
                    void Shop(float y0, float y1, int floor) { int u = k % 6; Color C(int q, int v) => new((byte)((u + q) * 255 / 6), (byte)(v * 255), (byte)((k / 6 * 5 + floor * 7 + s * 3) % 16 * 16), (byte)231); var (p, q1, r, t) = (At(0, w, y0), At(1, w, y0), At(1, w, y1), At(0, w, y1)); bool flip = Vector3.Dot(Vector3.Cross(q1 - p, r - p), o) < 0; var v = new[] { (p, C(0, 0)), (q1, C(1, 0)), (r, C(1, 1)), (p, C(0, 0)), (r, C(1, 1)), (t, C(0, 1)) }; for (int z = 0; z < 6; z += 3) { b.Vert(v[z].Item1, o, v[z].Item2); b.Vert(v[flip ? z + 2 : z + 1].Item1, o, v[flip ? z + 2 : z + 1].Item2); b.Vert(v[flip ? z + 1 : z + 2].Item1, o, v[flip ? z + 1 : z + 2].Item2); } }
                    Shop(0, 4.9f, 0); Shop(5.7f, 10.6f, 1); Strip(w, 4.9f, w, 5.7f, o, trim); Strip(w, 10.6f, w, roof, o, trim); b.Box((At(0, w - 0.12f, 11.3f) + At(1, w - 0.12f, 11.3f)) / 2, along, new(tk.Step + 0.05f, 0.14f, 0.14f), CityBlue); if (k % 6 == 0) foreach (float y in new[] { 2.45f, 8.15f }) b.Box(At(0, w - 0.15f, y), along, new(0.55f, 4.9f, 0.5f), trim);
                    if (!wall[s])
                    {   // gallery with a glass rail, columns and benches with plants below
                        Strip(w, 5.7f, w - 3.2f, 5.7f, up, tile); Strip(w, 5.2f, w - 3.2f, 5.2f, -up, trim); Strip(w - 3.2f, 5.2f, w - 3.2f, 5.75f, o, trim); b.Box((At(0, w - 3.25f, 5.3f) + At(1, w - 3.25f, 5.3f)) / 2, along, new(tk.Step + 0.05f, 0.1f, 0.1f), CityLamp); b.Box((At(0, w - 3.15f, 6.75f) + At(1, w - 3.15f, 6.75f)) / 2, along, new(tk.Step + 0.05f, 0.08f, 0.1f), CitySteel); if (k % 2 == 0) b.Box(At(0, w - 3.15f, 6.25f), along, new(0.06f, 1.05f, 0.06f), CitySteel);
                        if (k % 12 == 6) { b.Lathe(At(0, w - 2.6f, 0), [new(0.42f, 0), new(0.42f, roof)], 14, trim); } if (k % 12 == 0 && k > 2 && k < len - 3) { b.Bevel(At(0, h + 4.2f, 0.4f), new(1.7f, 0.8f, 1.7f), 0.08f, CityWhite); Palm(b, At(0, h + 4.2f, 0.6f), 0.55f, k); } if (k % 12 == 3) b.Bevel(At(0, h + 4.2f, 0.28f), new(1.2f, 0.5f, 1.2f), 0.08f, new Color(150, 118, 88, 130));
                    }
                    // glass rail instead of a crash barrier
                    if (tk.Wide[(i % n + n) % n, s] <= 0.25f) { b.Box((At(0, h + 0.25f, 1.02f) + At(1, h + 0.25f, 1.02f)) / 2, along, new(tk.Step + 0.05f, 0.09f, 0.12f), new Color(196, 202, 212, 160)); b.Box((At(0, h + 0.25f, 0.12f) + At(1, h + 0.25f, 0.12f)) / 2, along, new(tk.Step + 0.05f, 0.2f, 0.16f), new Color(196, 202, 212, 160)); if (k % 2 == 0) b.Box(At(0, h + 0.25f, 0.55f), along, new(0.08f, 1, 0.08f), new Color(196, 202, 212, 160)); }
                    // roof edge, light well and the outside of the building
                    Strip(w, roof, w - 4.5f, roof, -up, trim); b.Box((At(0, w - 4.2f, roof - 0.06f) + At(1, w - 4.2f, roof - 0.06f)) / 2, along, new(tk.Step + 0.05f, 0.08f, 0.3f), CityLamp); Strip(w - 4.5f, roof, w - 4.5f, outer, o, trim); Strip(w - 4.5f, outer, w + deep, outer, up, Concrete); Face(b, At(0, w + deep, 0), At(1, w + deep, 0), 0, outer, -o, 2, 5, 3.2f);
                    if (k % 5 == 0) { var c = At(0, w + deep / 2, 0); used.Add((new(c.X, c.Z), deep * 0.66f)); }
                }
                if (k % 4 == 0) { float a = -(W(0) - 4.5f), c = W(1) - 4.5f; b.Box(V(i, (a + c) / 2, roof + 1.2f), T3(i), new(0.35f, 0.9f, c - a), CityWhite); } foreach (float l in new[] { -5f, 0, 5f }) b.Box((V(i, l, roof + 1.5f) + V(i + 1, l, roof + 1.5f)) / 2, along, new(tk.Step + 0.05f, 0.3f, 0.25f), CityWhite);
            }
            foreach (int e in new[] { 0, 1 })
            {   // the two gates
                int i = e == 0 ? start : start + len; var d = T3(i) * (e == 0 ? -1 : 1); float y0 = tk.H[(i % n + n) % n]; for (int s = 0; s < 2; s++) { int sg = s * 2 - 1; Face(b, V(i, sg * W(s), 0), V(i, sg * (W(s) + deep), 0), y0, outer + y0, d, 1, 9, deep); b.Box(V(i, sg * W(s), 7.6f) + d * 0.3f, T3(i), new(1.2f, 15.2f, 1.2f), CityWhite); }
                Flat(b, V(i, -W(0), 14.6f), V(i, W(1), 14.6f), V(i, W(1), outer), V(i, -W(0), outer), d, CityWhite); Flat(b, V(i, -W(0), 14.6f), V(i, W(1), 14.6f), V(i, W(1), outer), V(i, -W(0), outer), -d, CityWhite); b.Box(V(i, (W(1) - W(0)) / 2, 14.7f) + d * 0.4f, T3(i), new(1.4f, 0.5f, W(0) + W(1) + 1), CityBlue); Board(b, SignId("CITY MALL"), V(i, (W(1) - W(0)) / 2, 18.85f) + d * 0.12f, Vector3.Normalize(Vector3.Cross(up, d)), d, 24, 5.4f, 232);
            }
            start += len;
        }
    }
}
