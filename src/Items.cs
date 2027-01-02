using System.Numerics;
using Raylib_cs;
using static Raylib_cs.Raylib;
namespace Blurred;

/// <summary>Models of everything you can pick up and carry. The HUD icons are pictures of these same models. x is forward, y up.</summary>
public sealed unsafe partial class Render
{
    static readonly Color Gun = new(66, 72, 92, 255), Steel = new(176, 186, 206, 160), White = new(232, 238, 247, 255), Ice1 = new(84, 190, 244, 255), Lamp = new(120, 216, 255, 150), Tip = new(214, 52, 56, 255), Olive = new(108, 116, 92, 255), Navy = new(28, 58, 140, 255);
    Mesh turret, turretBase, barrels, mine, mineLamp, rocket, tube, pipes, heat, spikes, barrier, barLamp, lightBar, barRed, barBlue, bull, hubBlade, plates, wheelPlate, engine, sidePipes, coil, grille, agentKit, raceKit, hookHead, wire, cabKit, cabSign, cabPlate, cabTent, cabFoot, vanBox, vanRed, vanAmber, vanKit, kitCase;

    /// <summary>A turned part: the profile holds (distance along the axis, radius). Soft bends are shaded round, hard ones stay crisp.</summary>
    static void Turn(Builder b, Vector3 o, Vector3 axis, Vector2[] q, Color c, int seg = 24)
    {
        axis = Vector3.Normalize(axis); var u = Vector3.Normalize(Vector3.Cross(axis, MathF.Abs(axis.Y) > 0.9f ? Vector3.UnitX : Vector3.UnitY)); var t = Vector3.Cross(axis, u);
        Vector2 Nor(int k) { var d = q[k + 1] - q[k]; return Vector2.Normalize(new Vector2(-d.Y, d.X)); }
        for (int k = 0; k + 1 < q.Length; k++)
        {
            Vector2 n = Nor(k), n0 = n, n1 = n; if (k > 0 && Vector2.Dot(Nor(k - 1), n) > 0.75f) n0 = Vector2.Normalize(n + Nor(k - 1)); if (k + 2 < q.Length && Vector2.Dot(Nor(k + 1), n) > 0.75f) n1 = Vector2.Normalize(n + Nor(k + 1));
            for (int i = 0; i < seg; i++)
            {
                Vector3 D(int j) { float a = j * MathF.Tau / seg; return u * MathF.Cos(a) + t * MathF.Sin(a); } Vector3 e = D(i), f = D(i + 1); (Vector3, Vector3) V(Vector3 d, Vector2 p, Vector2 m) => (o + axis * p.X + d * p.Y, axis * m.X + d * m.Y);
                var (a0, na0) = V(e, q[k], n0); var (a1, na1) = V(f, q[k], n0); var (b0, nb0) = V(e, q[k + 1], n1); var (b1, nb1) = V(f, q[k + 1], n1);
                void F(Vector3 x, Vector3 nx, Vector3 y, Vector3 ny, Vector3 z, Vector3 nz) { var g = Vector3.Cross(y - x, z - x); if (g.LengthSquared() < 1e-14f) return; if (Vector3.Dot(g, nx + ny + nz) < 0) (y, ny, z, nz) = (z, nz, y, ny); b.Vert(x, nx, c); b.Vert(y, ny, c); b.Vert(z, nz, c); }
                F(a0, na0, b0, nb0, b1, nb1); F(a0, na0, b1, nb1, a1, na1);
            }
        }
    }
    static void Fin(Builder b, Vector3 dir, Color c)
    {
        var s = Vector3.Cross(dir, Vector3.UnitX) * 0.018f; Vector3 P(float x, float r) => Vector3.UnitX * x + dir * r; Vector3[] p = [P(-0.34f, 0.13f), P(-0.62f, 0.38f), P(-0.84f, 0.38f), P(-0.74f, 0.13f)];
        b.Tri2(p[0] + s, p[1] + s, p[2] + s, p[3] + s, c); b.Tri2(p[0] - s, p[1] - s, p[2] - s, p[3] - s, c); for (int i = 0; i < 4; i++) { var (x, y) = (p[i], p[(i + 1) % 4]); b.Tri2(x - s, x + s, y + s, y - s, c); }
    }
    Mesh mirrors0, mirrors1;
    void MakeItems()
    {
        Vector3 X = Vector3.UnitX, Y = Vector3.UnitY, Z = Vector3.UnitZ;
        Mesh Mirrors(float x, float y, float z) => Build(b => { foreach (int s in new[] { -1, 1 }) { b.Rounded(new(x, y, s * (z + 0.13f)), X * 0.055f, Y * 0.058f, Z * 0.105f, 0.04f, new(22, 24, 30, 160)); b.Bevel(new(x + 0.02f, y - 0.035f, s * (z + 0.02f)), new(0.05f, 0.03f, 0.12f), 0.008f, new(22, 24, 30, 160)); } }); mirrors0 = Mirrors(0.58f, 1.13f, 0.80f); mirrors1 = Mirrors(0.66f, 1.15f, 0.84f);
        cabSign = Build(b => b.Bevel(default, new(0.17f, 0.24f, 0.80f), 0.03f, Color.White));
        cabKit = Build(b =>
        {   // black honeycomb grille with a slim bright edge, the intake and a fold in the bumper, wipers, mirrors, handles, rub strips
            var bright = new Color(172, 178, 188, 160); var ink = new Color(12, 13, 16, 255); float F(float y) => 2.212f - 0.20f * (y - 0.625f); Vector3 G(float z, float y, float o = 0) => new(F(y) + o, y, z); void Rod(Vector3 p, Vector3 q, float r, Color c) { var w = q - p; if (w.Length() > 1e-4f) Turn(b, p, Vector3.Normalize(w), [new(0, r), new(w.Length(), r)], c, 5); }
            float Half(float y) => 0.315f + (y - 0.645f) * 0.30f; const float lo = 0.645f, hi = 0.795f; b.Tri2(G(-Half(lo), lo), G(Half(lo), lo), G(Half(hi), hi), G(-Half(hi), hi), new Color(5, 5, 7, 255));
            for (int row = 0; row < 6; row++) for (int k = -12; k <= 12; k++) { float h = 0.0173f, y = lo + 0.004f + row * 0.026f, z = (k + (row % 2) * 0.5f) * 0.030f; Vector2 P(int i) { float a = i * MathF.PI / 3 + MathF.PI / 6; return new(z + MathF.Cos(a) * h, y + MathF.Sin(a) * h); } for (int i = 0; i < 3; i++) { var u = P(i); var v = P(i + 1); if (MathF.Min(u.Y, v.Y) < lo || MathF.Max(u.Y, v.Y) > hi || MathF.Max(MathF.Abs(u.X), MathF.Abs(v.X)) > Half((u.Y + v.Y) / 2)) continue; Rod(G(u.X, u.Y, 0.004f), G(v.X, v.Y, 0.004f), 0.0032f, new Color(44, 46, 52, 200)); } }
            foreach (var (p, q) in new[] { (G(-Half(lo), lo), G(Half(lo), lo)), (G(Half(lo), lo), G(Half(hi), hi)), (G(Half(hi), hi), G(-Half(hi), hi)), (G(-Half(hi), hi), G(-Half(lo), lo)) }) Rod(p, q, 0.011f, ink); Rod(G(-Half(hi) - 0.01f, hi + 0.014f), G(Half(hi) + 0.01f, hi + 0.014f), 0.006f, bright);
            b.Bevel(new(2.300f, 0.395f, 0), new(0.05f, 0.048f, 1.02f), 0.01f, ink); b.Bevel(new(2.05f, 0.30f, 0), new(0.20f, 0.05f, 1.36f), 0.012f, ink); b.Bevel(new(-2.25f, 0.36f, 0), new(0.10f, 0.05f, 1.30f), 0.012f, ink);
            b.Bevel(new(1.04f, 0.995f, 0), new(0.15f, 0.022f, 1.24f), 0.008f, ink); foreach (float z in new[] { -0.52f, 0.04f }) Rod(new(1.00f, 1.012f, z), new(0.905f, 1.062f, z + 0.50f), 0.0075f, ink);
            foreach (int s in new[] { -1, 1 })
            {
                b.Rounded(new(0.66f, 1.085f, s * 0.965f), X * 0.07f, Y * 0.068f, Z * 0.105f, 0.045f, ink); b.Bevel(new(0.69f, 1.035f, s * 0.84f), new(0.08f, 0.045f, 0.18f), 0.012f, ink);
                foreach (float x in new[] { -0.50f, 0.30f - 0.84f * 1.25f }) b.Bevel(new(x + 0.02f, 0.885f, s * 0.918f), new(0.15f, 0.028f, 0.022f), 0.007f, ink); b.Bevel(new(0, 0.335f, s * 0.868f), new(1.66f, 0.05f, 0.05f), 0.015f, ink);
                Rod(new(0.58f, 1.065f, s * 0.800f), new(-1.10f, 1.085f, s * 0.800f), 0.0075f, ink);
            }
        });
        cabTent = Build(b =>
        {   // the advertising board on the roof: a narrow tent, lit from inside
            Vector3 P(float x, float y, float z) => new(x, y, z); foreach (int s in new[] { -1, 1 }) { b.Tri2(P(-0.30f, 0, s * 0.20f), P(0.30f, 0, s * 0.20f), P(0.20f, 0.25f, s * 0.045f), P(-0.25f, 0.25f, s * 0.045f), White); float e = s > 0 ? 0.30f : -0.30f, t = s > 0 ? 0.20f : -0.25f; b.Tri2(P(e, 0, -0.20f), P(e, 0, 0.20f), P(t, 0.25f, 0.045f), P(t, 0.25f, -0.045f), White); } b.Tri2(P(-0.25f, 0.25f, -0.045f), P(0.20f, 0.25f, -0.045f), P(0.20f, 0.25f, 0.045f), P(-0.25f, 0.25f, 0.045f), White);
        });
        cabFoot = Build(b => b.Bevel(default, new(0.72f, 0.085f, 0.50f), 0.02f, White));
        vanBox = Build(b => b.Bevel(new(-0.94f, 1.585f, 0), new(2.72f, 1.27f, 2.04f), 0.022f, White));
        vanRed = Build(b => { foreach (int s in new[] { -1, 1 }) { foreach (float x in new[] { -2.10f, 0.22f }) b.Bevel(new(x, 2.10f, s * 1.032f), new(0.22f, 0.085f, 0.035f), 0.012f, White); b.Bevel(new(0.435f, 2.10f, s * 0.78f), new(0.035f, 0.085f, 0.24f), 0.012f, White); b.Bevel(new(-2.315f, 2.10f, s * 0.82f), new(0.035f, 0.085f, 0.24f), 0.012f, White); b.Bevel(new(2.235f, 0.775f, s * 0.28f), new(0.03f, 0.05f, 0.13f), 0.01f, White); } });
        vanAmber = Build(b => { b.Bevel(new(-2.315f, 2.10f, 0), new(0.035f, 0.075f, 0.26f), 0.012f, White); foreach (int s in new[] { -1, 1 }) foreach (float x in new[] { -2.12f, 0.24f }) b.Bevel(new(x, 1.005f, s * 1.028f), new(0.10f, 0.035f, 0.02f), 0.006f, White); });
        vanKit = Build(b =>
        {   // everything bolted to it: aluminium edges, doors with handles and hinges, windows in frames, lamps' housings, chrome front, mirrors, step
            var ink = new Color(13, 14, 17, 255); var alu = new Color(158, 164, 174, 255); var gap = new Color(70, 74, 82, 255); var glassy = new Color(10, 13, 19, 110); var bright = new Color(196, 202, 212, 160);
            void Box(float x, float y, float z, float a, float h, float d, float k, Color c) => b.Bevel(new(x, y, z), new(a, h, d), k, c);
            foreach (int s in new[] { -1, 1 })
            {
                foreach (float x in new[] { -2.285f, 0.405f }) Box(x, 1.585f, s * 1.005f, 0.05f, 1.28f, 0.05f, 0.012f, alu); Box(-0.94f, 2.205f, s * 1.005f, 2.74f, 0.045f, 0.05f, 0.012f, alu); Box(-0.94f, 0.960f, s * 1.012f, 2.74f, 0.050f, 0.05f, 0.012f, alu); Box(0.405f, 2.205f, 0, 0.05f, 0.045f, 2.0f, 0.012f, alu); Box(-2.285f, 2.205f, 0, 0.05f, 0.045f, 2.0f, 0.012f, alu); // edges of the box
                void Door(float x0, float x1, float y0, float y1) { float z = s * 1.0205f; foreach (float x in new[] { x0, x1 }) Box(x, (y0 + y1) / 2, z, 0.010f, y1 - y0, 0.004f, 0.001f, gap); foreach (float y in new[] { y0, y1 }) Box((x0 + x1) / 2, y, z, x1 - x0, 0.010f, 0.004f, 0.001f, gap); }
                Door(-2.20f, -1.22f, 1.03f, 1.80f); Door(-1.16f, -0.44f, 1.03f, 1.80f); Door(-0.38f, 0.34f, 1.03f, 1.80f);
                foreach (float x in new[] { -1.30f, -0.53f, 0.25f }) { Box(x, 1.20f, s * 1.026f, 0.085f, 0.13f, 0.014f, 0.006f, ink); Box(x, 1.20f, s * 1.036f, 0.030f, 0.10f, 0.014f, 0.005f, bright); } foreach (float x in new[] { -2.19f, -1.15f, -0.37f }) foreach (float y in new[] { 1.14f, 1.70f }) Box(x, y, s * 1.028f, 0.035f, 0.075f, 0.016f, 0.005f, alu);
                Box(-0.80f, 1.535f, s * 1.024f, 0.52f, 0.36f, 0.016f, 0.006f, ink); Box(-0.80f, 1.535f, s * 1.032f, 0.46f, 0.30f, 0.010f, 0.004f, glassy); Box(-0.80f, 1.535f, s * 1.037f, 0.012f, 0.30f, 0.006f, 0.002f, ink); // sliding window
                foreach (float x in new[] { -2.10f, 0.22f }) Box(x, 2.10f, s * 1.024f, 0.26f, 0.120f, 0.016f, 0.006f, bright); Box(-0.94f, 2.10f, s * 1.026f, 0.20f, 0.090f, 0.022f, 0.008f, bright); // lamp housings and a floodlight
                Box(-0.02f, 0.47f, s * 0.965f, 1.30f, 0.035f, 0.12f, 0.010f, alu); Box(1.30f - 0.70f, 1.085f, s * 0.962f, 0.15f, 0.030f, 0.020f, 0.006f, ink); // running board, cab door handle
                b.Rounded(new(1.18f, 1.42f, s * 1.155f), X * 0.05f, Y * 0.145f, Z * 0.085f, 0.035f, ink); foreach (float y in new[] { 1.34f, 1.49f }) Box(1.14f, y, s * 1.00f, 0.025f, 0.022f, 0.26f, 0.006f, ink);
                Box(-2.325f, 1.44f, s * 0.47f, 0.016f, 1.00f - 0.06f, 0.88f, 0.004f, new Color(206, 210, 216, 120)); Box(-2.336f, 1.64f, s * 0.47f, 0.012f, 0.36f, 0.62f, 0.004f, ink); Box(-2.343f, 1.64f, s * 0.47f, 0.008f, 0.30f, 0.56f, 0.003f, glassy); Box(-2.345f, 1.30f, s * 0.09f, 0.022f, 0.20f, 0.028f, 0.006f, bright); foreach (float y in new[] { 1.06f, 1.44f, 1.84f }) Box(-2.338f, y, s * 0.915f, 0.022f, 0.08f, 0.04f, 0.006f, alu);
                Box(0.428f, 2.10f, s * 0.78f, 0.016f, 0.120f, 0.28f, 0.006f, bright); Box(-2.308f, 2.10f, s * 0.82f, 0.016f, 0.120f, 0.28f, 0.006f, bright);
            }
            Box(-2.40f, 0.44f, 0, 0.26f, 0.06f, 1.72f, 0.014f, alu); for (int k = -8; k <= 8; k++) Box(-2.40f, 0.474f, k * 0.10f, 0.22f, 0.010f, 0.022f, 0.003f, ink); // rear step
            Box(2.215f, 0.850f, 0, 0.03f, 0.25f, 0.98f, 0.008f, ink); foreach (float y in new[] { 0.722f, 0.978f }) Box(2.228f, y, 0, 0.04f, 0.030f, 1.04f, 0.010f, bright); foreach (float z in new[] { -0.505f, 0.505f }) Box(2.228f, 0.85f, z, 0.04f, 0.28f, 0.030f, 0.010f, bright); for (int k = 0; k < 5; k++) Box(2.236f, 0.772f + k * 0.039f, 0, 0.022f, 0.013f, 0.97f, 0.004f, bright); Box(2.240f, 0.85f, 0, 0.022f, 0.22f, 0.035f, 0.006f, bright); // grille
            Box(2.265f, 0.515f, 0, 0.11f, 0.20f, 1.86f, 0.035f, bright); foreach (int s in new[] { -1, 1 }) { Box(2.13f, 0.515f, s * 0.935f, 0.26f, 0.18f, 0.06f, 0.020f, bright); Box(2.325f, 0.53f, s * 0.42f, 0.05f, 0.26f, 0.07f, 0.018f, ink); } Box(2.322f, 0.515f, 0, 0.014f, 0.040f, 1.70f, 0.004f, ink); // chrome bumper
            Box(1.53f, 1.165f, 0, 0.12f, 0.025f, 1.40f, 0.008f, ink); foreach (float z in new[] { -0.62f, 0.06f }) { var p = new Vector3(1.49f, 1.185f, z); var w = new Vector3(1.37f, 1.300f, z + 0.52f) - p; Turn(b, p, Vector3.Normalize(w), [new(0, 0.009f), new(w.Length(), 0.007f)], ink, 6); } // wipers
            Box(-1.75f, 2.255f, 0, 0.56f, 0.075f, 0.66f, 0.020f, new Color(196, 200, 206, 90)); for (int k = 0; k < 5; k++) Box(-1.95f + k * 0.10f, 2.296f, 0, 0.035f, 0.010f, 0.54f, 0.002f, ink); // air unit on the roof
        });
        kitCase = Build(b =>
        {   // a red case with a white plus on every side and a handle
            var red = new Color(214, 44, 48, 255); b.Bevel(default, new(1.20f, 0.84f, 0.50f), 0.07f, red); foreach (int s in new[] { -1, 1 }) { b.Bevel(new(0, 0, s * 0.255f), new(0.50f, 0.16f, 0.03f), 0.01f, White); b.Bevel(new(0, 0, s * 0.255f), new(0.16f, 0.50f, 0.03f), 0.01f, White); b.Bevel(new(s * 0.20f, 0.47f, 0), new(0.06f, 0.12f, 0.08f), 0.015f, Gun); } b.Bevel(new(0, 0.54f, 0), new(0.46f, 0.06f, 0.08f), 0.02f, Gun);
        });
        turretBase = Build(b => { Turn(b, default, Y, [new(-0.12f, 0.34f), new(-0.02f, 0.34f), new(0, 0.32f), new(0, 0)], Gun); Turn(b, default, Y, [new(0, 0.09f), new(0.16f, 0.09f)], Gun, 16); });
        turret = Build(b =>
        {   // a plain roof machine gun: receiver, ammunition box, two grips
            b.Bevel(new(-0.05f, 0.24f, 0), new(0.72f, 0.17f, 0.17f), 0.025f, Gun); b.Bevel(new(0.02f, 0.20f, 0.19f), new(0.34f, 0.24f, 0.17f), 0.025f, Olive); foreach (int s in new[] { -1, 1 }) b.Bevel(new(-0.45f, 0.24f, s * 0.07f), new(0.10f, 0.18f, 0.045f), 0.015f, Gun);
        });
        barrels = Build(b => { Turn(b, new(0.30f, 0.25f, 0), X, [new(0, 0.062f), new(0.36f, 0.062f), new(0.38f, 0.036f), new(0.96f, 0.036f)], Gun, 16); Turn(b, new(0.30f, 0.25f, 0), X, [new(0.90f, 0.036f), new(0.90f, 0.055f), new(1.06f, 0.055f), new(1.06f, 0.028f), new(0.96f, 0.028f), new(0.96f, 0)], Gun, 16); });
        mine = Build(b => { Turn(b, default, Y, [new(0, 0.68f), new(0.03f, 0.72f), new(0.17f, 0.72f), new(0.21f, 0.68f), new(0.21f, 0)], Olive, 32); Turn(b, default, Y, [new(0.21f, 0.42f), new(0.28f, 0.42f), new(0.30f, 0.39f), new(0.30f, 0)], Gun, 32); });
        mineLamp = Build(b => Turn(b, default, Y, [new(0.30f, 0.15f), new(0.34f, 0.145f), new(0.39f, 0.11f), new(0.42f, 0.05f), new(0.425f, 0)], Color.White));
        rocket = Build(b =>
        {
            Turn(b, default, X, [new(-0.72f, 0), new(-0.72f, 0.12f), new(-0.66f, 0.155f), new(0.46f, 0.155f)], White); Turn(b, default, X, [new(0.46f, 0.155f), new(0.58f, 0.143f), new(0.70f, 0.115f), new(0.82f, 0.07f), new(0.90f, 0.025f), new(0.915f, 0)], Tip);
            for (int k = 0; k < 4; k++) { float a = k * MathF.PI / 2 + MathF.PI / 4; Fin(b, new(0, MathF.Cos(a), MathF.Sin(a)), Gun); }
        });
        tube = Build(b =>
        {   // a plain launch tube on a bracket towards the car (-z)
            Turn(b, default, X, [new(-0.60f, 0.17f), new(-0.60f, 0.205f), new(0.46f, 0.205f), new(0.46f, 0.175f), new(-0.60f, 0.17f)], Gun); b.Bevel(new(-0.08f, -0.02f, -0.22f), new(0.40f, 0.10f, 0.18f), 0.02f, Gun);
        });
        float[] at = [-0.50f, 0.50f]; // one plain tailpipe on each side
        pipes = Build(b => { foreach (float z in at) { Turn(b, new(-1.95f, 0.375f, z), -X, [new(0, 0.085f), new(0.36f, 0.085f), new(0.37f, 0.08f), new(0.365f, 0.07f), new(0.20f, 0.07f)], Steel, 24); Turn(b, new(-1.95f, 0.375f, z), -X, [new(0.22f, 0.07f), new(0.22f, 0)], new(10, 11, 15, 255), 24); } });
        heat = Build(b => { foreach (float z in at) Turn(b, new(-1.95f, 0.375f, z), -X, [new(0.24f, 0.068f), new(0.28f, 0.03f), new(0.29f, 0)], Lamp, 20); });
        hubBlade = Build(b => { Turn(b, default, Z, [new(0, 0.13f), new(0.05f, 0.11f), new(0.10f, 0.07f), new(0.46f, 0)], Steel, 16); for (int k = 0; k < 3; k++) { float a = k * MathF.Tau / 3; var d = new Vector3(MathF.Cos(a), MathF.Sin(a), 0); var s = new Vector3(-d.Y, d.X, 0) * 0.02f; Vector3 p = d * 0.07f + Z * 0.03f, q = d * 0.21f + Z * 0.16f, r = d * 0.03f + Z * 0.30f; b.Tri2(p + s, q, r, r, Steel); b.Tri2(p - s, q, r, r, Steel); } });
        var iron = new Color(112, 118, 130, 255); void Rivet(Builder b, Vector3 o, Vector3 n) => Turn(b, o, n, [new(0, 0.036f), new(0.020f, 0.034f), new(0.022f, 0)], new Color(104, 104, 108, 160), 6);
        // filled in below, next to the other plates
        int seed = 0; void Slab(Builder b, Vector3 o, Vector3 ax, Vector3 ay, Vector2[] q, float th, Color iron, bool bolts = true)
        {   // a cut steel plate with a worn edge and a bolt in every corner
            var n = Vector3.Normalize(Vector3.Cross(ax, ay)); Vector3 At(Vector2 p, float h) => o + ax * p.X + ay * p.Y + n * h; var mid = q.Aggregate((a, c) => a + c) / q.Length; var inner = q.Select(p => mid + (p - mid) * (1 - 0.03f / (p - mid).Length())).ToArray();
            bool raw = iron.A == 140; byte sd = (byte)(seed += 53); void Tri(Vector3 a, Vector3 c, Vector3 d, Vector3 m, bool face = false) { Color rim = raw ? new(iron.R, sd, (byte)255, (byte)140) : iron, core = raw ? new(iron.R, sd, (byte)0, (byte)140) : iron; b.Vert(a, m, face ? core : rim); b.Vert(c, m, rim); b.Vert(d, m, rim); } // raw steel carries its distance from the edge, where it rusts
            for (int i = 0; i < q.Length; i++)
            {
                int j = (i + 1) % q.Length; Tri(At(mid, th), At(inner[i], th), At(inner[j], th), n, true); Vector3 a = At(q[i], th - 0.02f), c = At(q[j], th - 0.02f), d = At(inner[j], th), e = At(inner[i], th), m = Vector3.Normalize(Vector3.Cross(c - a, d - a)); Tri(a, c, d, m); Tri(a, d, e, m);
                Vector3 f = At(q[i], -0.05f), g = At(q[j], -0.05f); m = Vector3.Normalize(Vector3.Cross(g - f, c - f)); Tri(f, g, c, m); Tri(f, c, a, m); if (bolts) Rivet(b, At(mid + (q[i] - mid) * (1 - 0.085f / (q[i] - mid).Length()), th), n);
            }
        }
        Color steel = new(190, 190, 190, 140), dark = new(46, 44, 44, 130); // bright bolted steel is armour and nothing else is
        void Weld(Builder b, Vector3 a, Vector3 c) { var d = c - a; int n = (int)(d.Length() / 0.04f); var ax = Vector3.Normalize(d); for (int k = 0; k < n; k++) Turn(b, a + d * ((k + 0.5f) / n), ax, [new(-0.022f, 0), new(-0.008f, 0.018f), new(0.008f, 0.018f), new(0.022f, 0)], new Color(64, 52, 46, 130), 6); }
        void Pipe(Builder b, Vector3 a, Vector3 c, float r) => Turn(b, a, Vector3.Normalize(c - a), [new(0, 0), new(0, r), new(Vector3.Distance(a, c), r), new(Vector3.Distance(a, c), 0)], new Color(58, 56, 58, 130), 10);
        static Vector2[] Tilt(float deg, params Vector2[] q) { var m = Matrix3x2.CreateRotation(deg * MathF.PI / 180); return q.Select(p => Vector2.Transform(p, m)).ToArray(); }
        static Vector2[] Sheet(float w, float h, float deg) => Tilt(deg, new(-w / 2, -h / 2), new(w / 2, -h / 2), new(w / 2, h / 2), new(-w / 2, h / 2));
        wheelPlate = Build(b => Slab(b, Z * 0.10f, X, Y, Enumerable.Range(0, 8).Select(k => { float a = k * MathF.Tau / 8 + 0.2f; return new Vector2(MathF.Cos(a), MathF.Sin(a)) * 0.375f; }).ToArray(), 0.05f, steel));
        plates = Build(b =>
        {   // armour on bonnet, nose, doors and front wheels, cut to follow the body instead of lying on top of it
            void Bend(float r, params Vector3[] p) { for (int i = 0; i + 1 < p.Length; i++) { Pipe(b, p[i], p[i + 1], r); if (i > 0) Turn(b, p[i], Y, Enumerable.Range(0, 7).Select(k => { float a = (k / 6f - 0.5f) * MathF.PI; return new Vector2(MathF.Sin(a), MathF.Cos(a)) * r; }).ToArray(), new Color(58, 56, 58, 130), 10); } }
            var hood = Vector3.Normalize(new(1, -0.097f, 0)); foreach (int s in new[] { -1, 1 }) { Vector2[] half = [new(-0.50f, 0.02f), new(0.50f, 0.02f), new(0.50f, 0.40f), new(0.34f, 0.60f), new(-0.40f, 0.68f), new(-0.50f, 0.60f)]; Slab(b, new(1.49f, 1.07f, 0), hood, -Z, s > 0 ? half : half.Select(p => new Vector2(p.X, -p.Y)).Reverse().ToArray(), 0.03f, steel); }
            for (int k = 0; k < 3; k++) foreach (int s in new[] { -1, 1 }) b.Bevel(new(1.36f + k * 0.11f, 1.118f - k * 0.011f, s * 0.24f), new(0.045f, 0.03f, 0.24f), 0.012f, dark); // air slots
            var rake = Vector3.Normalize(new(-0.20f, 1, 0)); Slab(b, new(2.325f, 0.43f, 0), rake, Z, [new(-0.17f, -0.44f), new(0.06f, -0.60f), new(0.20f, -0.60f), new(0.20f, 0.60f), new(0.06f, 0.60f), new(-0.17f, 0.44f)], 0.035f, steel);
            for (int k = 0; k < 4; k++) b.Bevel(new(2.185f, 0.715f + k * 0.055f, 0), new(0.05f, 0.020f, 0.98f), 0.008f, dark); // radiator grille between the lamps
            foreach (int s in new[] { -1, 1 })
            {
                var n = Vector3.Normalize(new(0.93f, 0.17f, s * 0.36f)); var ax = Vector3.Normalize(Y - n * n.Y); var ay = Vector3.Cross(n, ax); Slab(b, new(2.325f, 0.45f, s * 0.80f), ax, ay, [new(-0.15f, -0.10f), new(-0.08f, -0.17f), new(0.16f, -0.17f), new(0.16f, 0.17f), new(-0.08f, 0.17f), new(-0.15f, 0.10f)], 0.03f, steel, false); foreach (int e in new[] { -1, 1 }) Rivet(b, new Vector3(2.325f, 0.45f, s * 0.80f) + ax * 0.10f + ay * (e * 0.11f) + n * 0.03f, n);
                var up = Vector3.Normalize(new(0, 1, -s * 0.05f)); void Door(params Vector2[] q) => Slab(b, new(0, 0.715f, s * 1.005f), X * s, up, s > 0 ? q : q.Select(p => new Vector2(-p.X, p.Y)).Reverse().ToArray(), 0.03f, steel);
                Door(new(0.012f, -0.25f), new(0.56f, -0.25f), new(0.70f, 0.12f), new(0.62f, 0.25f), new(0.012f, 0.25f)); Door(new(-0.56f, -0.25f), new(-0.012f, -0.25f), new(-0.012f, 0.25f), new(-0.62f, 0.25f), new(-0.70f, 0.12f));
                foreach (float y in new[] { 1.26f, 1.36f }) { float z = 0.895f - (y - 1.12f) * 0.40f; Pipe(b, new(0.52f - (y - 1.26f) * 1.35f, y, s * z), new(-1.02f + (y - 1.26f) * 1.6f, y, s * z), 0.014f); }
                b.Bevel(new(0.66f, 1.21f, s * 1.00f), new(0.10f, 0.13f, 0.20f), 0.03f, dark);
            }
            for (int k = 0; k < 4; k++) { var at = Vector3.Lerp(new(0.77f, 1.215f, 0), new(0.42f, 1.475f, 0), k / 3f); float w = 0.74f - k * 0.035f; Pipe(b, at - Z * w, at + Z * w, 0.013f); } // slats over the windscreen
            Bend(0.034f, new(2.40f, 0.34f, -0.46f), new(2.45f, 0.78f, -0.46f), new(2.43f, 0.87f, -0.36f), new(2.43f, 0.87f, 0.36f), new(2.45f, 0.78f, 0.46f), new(2.40f, 0.34f, 0.46f)); // push bar
        });
        spikes = Build(b => { b.Bevel(new(0, 0.03f, 0), new(0.34f, 0.05f, 0.97f), 0.015f, Gun); for (int k = 0; k < 10; k++) { var o = new Vector3(k % 2 == 0 ? 0.08f : -0.08f, 0.05f, -0.45f + k * 0.1f); Turn(b, o, Y, [new(0, 0.032f), new(0.17f, 0)], Steel, 8); } });
        barrier = Build(b =>
        {   // a plain police barrier: two striped boards on legs
            foreach (int s in new[] { -1, 1 }) { b.Bevel(new(0, 0.5f, s * 0.95f), new(0.09f, 1.0f, 0.09f), 0.02f, Gun); b.Bevel(new(0, 0.05f, s * 0.95f), new(0.80f, 0.08f, 0.12f), 0.02f, Gun); }
            for (int k = 0; k < 6; k++) foreach (float y in new[] { 0.50f, 0.86f }) b.Bevel(new(0, y, -1.0f + k * 0.4f), new(0.11f, 0.22f, 0.4f), 0.01f, (k + (y > 0.6f ? 0 : 1)) % 2 == 0 ? White : Navy);
        });
        barLamp = Build(b => Turn(b, default, Y, [new(0, 0.09f), new(0.12f, 0.085f), new(0.17f, 0.05f), new(0.18f, 0)], Color.White, 16));
        lightBar = Build(b => { b.Bevel(new(0, 0.03f, 0), new(0.26f, 0.05f, 1.12f), 0.015f, Gun); b.Bevel(new(0, 0.10f, 0), new(0.20f, 0.10f, 0.20f), 0.02f, White); foreach (int s in new[] { -1, 1 }) b.Bevel(new(0, -0.03f, s * 0.42f), new(0.10f, 0.10f, 0.08f), 0.01f, Gun); });
        barRed = Build(b => b.Bevel(new(0, 0.11f, -0.33f), new(0.22f, 0.12f, 0.44f), 0.035f, Color.White)); barBlue = Build(b => b.Bevel(new(0, 0.11f, 0.33f), new(0.22f, 0.12f, 0.44f), 0.035f, Color.White));
        // Muscle car: a blown V8 standing out of the bonnet, and side pipes that run back along the sills.
        var chrome = new Color(206, 212, 222, 160); var block = new Color(58, 60, 66, 130); var redLid = new Color(150, 34, 34, 255);
        engine = Build(b =>
        {
            b.Bevel(new(1.22f, 0.90f, 0), new(0.92f, 0.20f, 0.62f), 0.03f, block); foreach (int s in new[] { -1, 1 }) { b.Bevel(new(1.20f, 1.00f, s * 0.25f), new(0.78f, 0.11f, 0.17f), 0.04f, redLid); for (int k = 0; k < 4; k++) { float x = 1.50f - k * 0.20f; Turn(b, new(x, 0.95f, s * 0.31f), new(-0.25f, -0.35f, s), [new(0, 0.036f), new(0.17f, 0.036f), new(0.17f, 0)], chrome, 12); } }
            b.Bevel(new(1.18f, 1.10f, 0), new(0.66f, 0.17f, 0.32f), 0.05f, chrome); for (int k = 0; k < 7; k++) b.Bevel(new(0.93f + k * 0.083f, 1.105f, 0), new(0.022f, 0.195f, 0.35f), 0.008f, chrome);
            foreach (float y in new[] { 0.90f, 1.11f }) Turn(b, new(1.52f, y, 0), X, [new(0, 0), new(0, 0.095f), new(0.02f, 0.10f), new(0.09f, 0.10f), new(0.11f, 0.095f), new(0.11f, 0)], chrome, 24); foreach (int s in new[] { -1, 1 }) b.Bevel(new(1.575f, 1.005f, s * 0.088f), new(0.065f, 0.21f, 0.014f), 0.004f, new Color(16, 17, 20, 130));
            b.Bevel(new(1.14f, 1.235f, 0), new(0.40f, 0.11f, 0.34f), 0.035f, chrome); b.Bevel(new(1.16f, 1.325f, 0), new(0.34f, 0.10f, 0.44f), 0.03f, chrome); foreach (float z in new[] { -0.145f, 0, 0.145f }) Turn(b, new(1.325f, 1.325f, z), X, [new(0, 0), new(0, 0.050f), new(0.012f, 0.050f), new(0.012f, 0)], new Color(16, 17, 20, 130), 20);
        });
        grille = Build(b =>
        {   // full-width black grille in a bright frame, round lamps at its ends, chrome bumpers front and rear
            var ink = new Color(13, 14, 17, 255); void Bar(float x, float y, float z, float h, float w, float d = 0.03f) => b.Bevel(new(x, y, z), new(d, h, w), MathF.Min(h, d) * 0.3f, chrome); b.Bevel(new(2.272f, 0.735f, 0), new(0.02f, 0.20f, 1.24f), 0.005f, ink); for (int k = 0; k < 6; k++) b.Bevel(new(2.283f, 0.66f + k * 0.03f, 0), new(0.012f, 0.007f, 1.22f), 0.002f, new Color(74, 78, 86, 160));
            Bar(2.28f, 0.855f, 0, 0.022f, 1.76f); Bar(2.275f, 0.615f, 0, 0.022f, 1.76f); foreach (int s in new[] { -1, 1 }) { Bar(2.277f, 0.735f, s * 0.87f, 0.25f, 0.022f); Turn(b, new(2.262f, 0.735f, s * 0.745f), X, [new(0, 0.118f), new(0.035f, 0.114f), new(0.040f, 0.100f), new(0.020f, 0.092f)], chrome, 28); b.Bevel(new(2.285f, 0.735f, s * 0.47f), new(0.02f, 0.055f, 0.13f), 0.006f, new Color(226, 190, 130, 190)); }
            b.Bevel(new(2.315f, 0.49f, 0), new(0.10f, 0.115f, 1.84f), 0.03f, chrome); foreach (int s in new[] { -1, 1 }) { b.Bevel(new(2.13f, 0.49f, s * 0.935f), new(0.44f, 0.105f, 0.05f), 0.015f, chrome); b.Bevel(new(2.375f, 0.48f, s * 0.36f), new(0.05f, 0.20f, 0.06f), 0.018f, chrome); b.Bevel(new(0.30f, 1.045f, s * 0.965f), new(0.07f, 0.09f, 0.15f), 0.02f, chrome); b.Bevel(new(0.32f, 0.985f, s * 0.90f), new(0.03f, 0.08f, 0.03f), 0.008f, chrome); b.Bevel(new(-2.10f, 0.53f, s * 0.925f), new(0.36f, 0.10f, 0.05f), 0.015f, chrome); }
            b.Bevel(new(-2.285f, 0.53f, 0), new(0.09f, 0.11f, 1.84f), 0.03f, chrome); b.Bevel(new(-2.262f, 0.80f, 0), new(0.02f, 0.13f, 0.36f), 0.005f, ink);
        });
        sidePipes = Build(b => { foreach (int s in new[] { -1, 1 }) { Turn(b, new(0.74f, 0.30f, s * 1.0f), new(-1, 0, 0), [new(-0.06f, 0), new(-0.05f, 0.06f), new(0, 0.085f), new(1.42f, 0.085f), new(1.46f, 0.06f)], chrome, 20); Turn(b, new(-0.68f, 0.30f, s * 1.0f), Vector3.Normalize(new(-1, 0, s * 0.42f)), [new(0, 0.065f), new(0.27f, 0.072f), new(0.28f, 0.066f), new(0.27f, 0.055f), new(0.12f, 0.055f), new(0.12f, 0)], chrome, 20); for (int k = 0; k < 9; k++) Turn(b, new(0.50f - k * 0.125f, 0.30f, s * 1.0f), -X, [new(0, 0.085f), new(0.008f, 0.094f), new(0.05f, 0.094f), new(0.058f, 0.085f)], new Color(96, 100, 110, 160), 20); } });
        agentKit = Build(b =>
        {   // wide oval grille with fine bars, split chrome bumpers with overriders, bonnet intake, wing mirrors, and two small guns where the side lights were
            var ink = new Color(11, 12, 14, 255); void Bar(Vector3 p, Vector3 q, float r, int seg = 8) { var w = q - p; Turn(b, p, Vector3.Normalize(w), [new(-r * 0.3f, 0), new(0, r), new(w.Length(), r), new(w.Length() + r * 0.3f, 0)], chrome, seg); }
            // the mouth: half width and lower/upper edge at each step, raised in the middle
            (float z, float lo, float hi)[] m = [new(-0.47f, 0.615f, 0.645f), new(-0.44f, 0.555f, 0.690f), new(-0.36f, 0.525f, 0.705f), new(-0.24f, 0.515f, 0.712f), new(-0.13f, 0.512f, 0.738f), new(0, 0.510f, 0.745f), new(0.13f, 0.512f, 0.738f), new(0.24f, 0.515f, 0.712f), new(0.36f, 0.525f, 0.705f), new(0.44f, 0.555f, 0.690f), new(0.47f, 0.615f, 0.645f)]; float Front(float z) => 2.222f - 0.16f * z * z;
            for (int k = 0; k + 1 < m.Length; k++) { var (p, q) = (m[k], m[k + 1]); Vector3 V(float z, float y, float o = 0) => new(Front(z) + o, y, z); b.Tri2(V(p.z, p.lo, -0.004f), V(q.z, q.lo, -0.004f), V(q.z, q.hi, -0.004f), V(p.z, p.hi, -0.004f), ink); Bar(V(p.z, p.lo), V(q.z, q.lo), 0.012f); Bar(V(p.z, p.hi), V(q.z, q.hi), 0.014f); for (int h = 0; h < 8; h++) { float y = 0.536f + h * 0.024f; if (y > MathF.Max(p.lo, q.lo) && y < MathF.Min(p.hi, q.hi)) Bar(V(p.z, y), V(q.z, y), 0.0042f, 5); } }
            Bar(new(Front(0.47f), 0.615f, -0.47f), new(Front(0.47f), 0.645f, -0.47f), 0.012f); Bar(new(Front(0.47f), 0.615f, 0.47f), new(Front(0.47f), 0.645f, 0.47f), 0.012f);
            b.Bevel(new(2.262f, 0.435f, 0), new(0.014f, 0.095f, 0.46f), 0.003f, ink); b.Bevel(new(-2.215f, 0.63f, 0), new(0.03f, 0.10f, 0.46f), 0.003f, ink); b.Bevel(new(2.10f, 0.800f, 0), new(0.03f, 0.012f, 0.13f), 0.004f, chrome);
            b.Bevel(new(1.16f, 0.895f, 0), new(0.44f, 0.045f, 0.36f), 0.02f, new Color(128, 133, 140, 120)); b.Bevel(new(1.382f, 0.898f, 0), new(0.012f, 0.026f, 0.29f), 0.002f, ink);
            foreach (int s in new[] { -1, 1 })
            {
                foreach (var (p, q) in new[] { (new Vector3(2.245f, 0.445f, 0.22f), new Vector3(2.235f, 0.450f, 0.44f)), (new(2.235f, 0.450f, 0.44f), new(2.155f, 0.460f, 0.68f)), (new(2.155f, 0.460f, 0.68f), new(1.96f, 0.470f, 0.845f)), (new(-2.245f, 0.49f, 0), new(-2.235f, 0.49f, 0.45f)), (new(-2.235f, 0.49f, 0.45f), new(-2.15f, 0.50f, 0.69f)), (new(-2.15f, 0.50f, 0.69f), new(-1.95f, 0.51f, 0.845f)) }) Bar(p * new Vector3(1, 1, s), q * new Vector3(1, 1, s), 0.040f, 12);
                foreach (int e in new[] { -1, 1 }) Turn(b, new(e * 2.262f, e > 0 ? 0.375f : 0.42f, s * 0.335f), Vector3.UnitY, [new(0, 0), new(0.02f, 0.034f), new(0.09f, 0.046f), new(0.15f, 0.036f), new(0.185f, 0)], chrome, 14);
                Turn(b, new(2.10f, 0.545f, s * 0.565f), X, [new(0, 0.046f), new(0.075f, 0.044f), new(0.085f, 0.036f), new(0.07f, 0.032f), new(0.07f, 0)], chrome, 16); Turn(b, new(2.12f, 0.545f, s * 0.565f), X, [new(0, 0.020f), new(0.24f, 0.020f), new(0.24f, 0.028f), new(0.30f, 0.028f), new(0.30f, 0.013f), new(0.26f, 0)], Gun, 14);
                Turn(b, new(2.045f, 0.705f, s * 0.625f), X, [new(0, 0.128f), new(0.085f, 0.126f), new(0.098f, 0.116f), new(0.080f, 0.108f)], chrome, 32); Bar(new(0.72f, 0.415f, s * 0.846f), new(-0.72f, 0.415f, s * 0.846f), 0.010f);
                b.Bevel(new(0.70f, 0.72f, s * 0.858f), new(0.20f, 0.085f, 0.018f), 0.004f, ink); Bar(new(0.79f, 0.73f, s * 0.868f), new(0.46f, 0.725f, s * 0.868f), 0.008f); Bar(new(-0.44f, 0.775f, s * 0.858f), new(-0.58f, 0.775f, s * 0.858f), 0.009f);
                Bar(new(0.86f, 0.93f, s * 0.66f), new(0.84f, 1.02f, s * 0.68f), 0.011f); Turn(b, new(0.80f, 1.045f, s * 0.685f), X, [new(0, 0.048f), new(0.03f, 0.046f), new(0.085f, 0.026f), new(0.10f, 0)], chrome, 16); // mirrors out on the wings
            }
        });
        wire = Build(b =>
        {   // wire wheel: thin crossed spokes, a polished rim and a two-eared spinner, with the brake drum dark behind them
            foreach (int s in new[] { -1, 1 })
            {
                Turn(b, default, Z * s, [new(0.02f, 0.255f), new(0.10f, 0.255f), new(0.135f, 0.272f), new(0.15f, 0.292f), new(0.145f, 0.300f)], chrome, 40); Turn(b, default, Z * s, [new(0.02f, 0.255f), new(0.022f, 0)], new(16, 17, 20, 255), 32);
                for (int k = 0; k < 36; k++) { float a0 = k * MathF.Tau / 36, a1 = a0 + (k % 2 == 0 ? 0.42f : -0.42f); var p = new Vector3(MathF.Cos(a0) * 0.05f, MathF.Sin(a0) * 0.05f, s * (k % 4 < 2 ? 0.135f : 0.10f)); var q = new Vector3(MathF.Cos(a1) * 0.262f, MathF.Sin(a1) * 0.262f, s * 0.085f); Turn(b, p, Vector3.Normalize(q - p), [new(0, 0.0055f), new((q - p).Length(), 0.0055f)], chrome, 4); }
                Turn(b, default, Z * s, [new(0.06f, 0.058f), new(0.14f, 0.052f), new(0.165f, 0.030f), new(0.18f, 0)], chrome, 16); b.Bevel(new(0, 0, s * 0.165f), new(0.20f, 0.032f, 0.022f), 0.008f, chrome);
            }
        });
        raceKit = Build(b =>
        {   // full-width wing on swan necks, shark fin, splitter, dive planes, louvres over the wheels, roof scoop, mirrors and a finned diffuser
            var carbon = new Color(24, 26, 31, 120); var ink = new Color(9, 10, 12, 255); void Sheet(Vector2[] q, float z, float w) { for (int i = 1; i + 1 < q.Length; i++) foreach (int s in new[] { -1, 1 }) b.Tri2(new(q[0].X, q[0].Y, z + s * w), new(q[i].X, q[i].Y, z + s * w), new(q[i + 1].X, q[i + 1].Y, z + s * w), new(q[i + 1].X, q[i + 1].Y, z + s * w), carbon); for (int i = 0; i < q.Length; i++) { var u = q[i]; var v = q[(i + 1) % q.Length]; b.Tri2(new(u.X, u.Y, z - w), new(u.X, u.Y, z + w), new(v.X, v.Y, z + w), new(v.X, v.Y, z - w), carbon); } }
            Sheet([new(-0.75f, 1.08f), new(-1.35f, 1.20f), new(-2.18f, 1.24f), new(-2.20f, 0.74f), new(-1.9f, 0.72f)], 0, 0.012f);
            void Foil(Vector2 f, Vector2 m, Vector2 e, float half, float t) { Vector3 P(Vector2 p, float y, float z) => new(p.X, p.Y + y, z); foreach (var (u, v) in new[] { (f, m), (m, e) }) foreach (int k in new[] { -1, 1 }) b.Tri2(P(u, k * t, -half), P(u, k * t, half), P(v, k * t, half), P(v, k * t, -half), carbon); b.Tri2(P(f, -t, -half), P(f, -t, half), P(f, t, half), P(f, t, -half), carbon); b.Tri2(P(e, -t, -half), P(e, -t, half), P(e, t, half), P(e, t, -half), carbon); }
            Foil(new(-1.92f, 1.215f), new(-2.10f, 1.225f), new(-2.28f, 1.275f), 0.94f, 0.014f); Foil(new(-2.27f, 1.315f), new(-2.33f, 1.34f), new(-2.38f, 1.385f), 0.94f, 0.008f);
            Foil(new(2.42f, 0.165f), new(2.15f, 0.165f), new(1.90f, 0.17f), 0.97f, 0.014f); b.Bevel(new(-2.14f, 0.27f, 0), new(0.34f, 0.05f, 1.66f), 0.01f, carbon); for (int k = -3; k <= 3; k++) b.Bevel(new(-2.20f, 0.25f, k * 0.24f), new(0.30f, 0.17f, 0.016f), 0.004f, carbon);
            b.Bevel(new(-2.262f, 0.64f, 0), new(0.02f, 0.13f, 1.10f), 0.004f, ink); b.Bevel(new(-0.36f, 1.185f, 0), new(0.42f, 0.10f, 0.26f), 0.03f, carbon); b.Bevel(new(-0.15f, 1.19f, 0), new(0.012f, 0.06f, 0.20f), 0.003f, ink); Turn(b, new(2.26f, 0.27f, 0.45f), X, [new(0, 0.02f), new(0.12f, 0.02f), new(0.12f, 0)], Tip, 10);
            foreach (int s in new[] { -1, 1 })
            {
                Sheet([new(-1.84f, 1.10f), new(-1.84f, 1.30f), new(-2.40f, 1.42f), new(-2.40f, 1.10f)], s * 0.95f, 0.010f); b.Bevel(new(-2.10f, 1.00f, s * 0.42f), new(0.16f, 0.46f, 0.025f), 0.008f, carbon); b.Bevel(new(0, 0.205f, s * 0.86f), new(1.50f, 0.04f, 0.20f), 0.012f, carbon);
                for (int k = 0; k < 5; k++) b.Bevel(new(1.50f - k * 0.085f, 0.952f - 0.06f * MathF.Abs(k - 1.6f) * 0.25f, s * 0.80f), new(0.03f, 0.03f, 0.22f), 0.004f, ink); for (int k = 0; k < 2; k++) b.Bevel(new(2.10f, 0.36f + k * 0.13f, s * 0.985f), new(0.28f, 0.018f, 0.12f), 0.005f, carbon);
                b.Bevel(new(0.42f, 0.90f, s * 0.60f), new(0.03f, 0.02f, 0.26f), 0.005f, carbon); b.Bevel(new(0.42f, 0.93f, s * 0.75f), new(0.07f, 0.085f, 0.14f), 0.02f, carbon); b.Bevel(new(-0.52f, 0.52f, s * 0.80f), new(0.02f, 0.20f, 0.16f), 0.004f, ink); // mirrors and side inlets
            }
        });
        hookHead = Build(b =>
        {   // three bent claws on a short shaft, x forward
            Turn(b, default, X, [new(-0.34f, 0.05f), new(0.10f, 0.06f), new(0.18f, 0)], Steel, 14); for (int k = 0; k < 3; k++) { float a = k * MathF.Tau / 3; var d = new Vector3(0, MathF.Cos(a), MathF.Sin(a)); Vector3 P(float x, float r) => X * x + d * r; foreach (var (p, r) in new[] { (P(0.06f, 0), P(0.13f, 0.24f)), (P(0.13f, 0.24f), P(-0.02f, 0.36f)), (P(-0.02f, 0.36f), P(-0.20f, 0.36f)) }) { var dir = r - p; Turn(b, p, dir, [new(0, 0.038f), new(dir.Length(), 0.032f), new(dir.Length() + 0.02f, 0)], Steel, 8); } }
        });
        coil = Build(b =>
        {   // one unit tall, stretched to fit
            const int n = 132; Vector3 C(int i) { float t = i / (float)n, a = t * MathF.Tau * 7; return new(MathF.Cos(a) * 0.125f, t, MathF.Sin(a) * 0.125f); }
            for (int i = 0; i < n; i++) { Vector3 p = C(i), q = C(i + 1); Vector3 O(Vector3 c, float a) { var o = Vector3.Normalize(new(c.X, 0, c.Z)); return o * MathF.Cos(a) + Y * MathF.Sin(a); } for (int k = 0; k < 7; k++) { float a = k * MathF.Tau / 7, e = (k + 1) * MathF.Tau / 7; var v = new[] { (p, O(p, a)), (q, O(q, a)), (q, O(q, e)), (p, O(p, e)) }; foreach (int z in new[] { 0, 1, 2, 0, 2, 3, 0, 2, 1, 0, 3, 2 }) b.Vert(v[z].Item1 + v[z].Item2 * new Vector3(0.028f, 0.014f, 0.028f), v[z].Item2, chrome); } }
        });
        bull = Build(b => { foreach (int s in new[] { -1, 1 }) b.Bevel(new(2.38f, 0.48f, s * 0.30f), new(0.07f, 0.52f, 0.08f), 0.02f, Gun); foreach (float y in new[] { 0.34f, 0.66f }) Turn(b, new(2.40f, y, -0.56f), Z, [new(0, 0), new(0, 0.035f), new(1.12f, 0.035f), new(1.12f, 0)], Gun, 12); });
    }
    void Piece(Mesh m, Matrix4x4 w, float emit = 0, Color? c = null) { if (emit != emitNow) Set(solid, "emit", emitNow = emit); mat.Maps[(int)MaterialMapIndex.Albedo].Color = c ?? Color.White; DrawMesh(m, mat, Matrix4x4.Transpose(w * mirror)); }
    void MineBody(Matrix4x4 w, float blink) { Piece(mine, w); Piece(mineLamp, w, 0.35f + blink * 0.65f, new((byte)(150 + 105 * blink), (byte)(30 + 40 * blink), (byte)(40 + 40 * blink), (byte)255)); }

    /// <summary>Test switch: also save the symbols here.</summary>
    public static string? Sheet;
    /// <summary>Draws the HUD symbols once and the lettering for the patrol car.</summary>
    public void MakeIcons(Font f)
    {
        if (Sheet != null) for (int k = 0; k < CarKind.All.Length; k++) { var q = LoadRenderTexture(128, 128); BeginTextureMode(q); ClearBackground(new Color(255, 255, 255, 0)); Ui.UltSign(k, 64 / Ui.U, 64 / Ui.U, 50 / Ui.U, Color.White); EndTextureMode(); var p = LoadImageFromTexture(q.Texture); ImageFlipVertical(ref p); ExportImage(p, $"{Sheet}ult{k}.png"); UnloadImage(p); UnloadRenderTexture(q); }
        var sh = LoadShaderFromMemory(null!, Shaders.Icon); IconsOk = sh.Id != 0 && sh.Id != Rlgl.GetShaderIdDefault();
        for (int k = 0; k < Ui.Icons.Length; k++)
        {
            var rt = LoadRenderTexture(256, 256); BeginTextureMode(rt); ClearBackground(new Color(0, 0, 0, 0)); Rlgl.DisableColorBlend(); BeginShaderMode(sh); Set(sh, "kind", k); DrawTexturePro(quest.Texture, new(0, 0, quest.Texture.Width, quest.Texture.Height), new(0, 0, 256, 256), default, 0, Color.White); EndShaderMode(); Rlgl.EnableColorBlend(); EndTextureMode();
            var im = LoadImageFromTexture(rt.Texture); ImageFlipVertical(ref im); if (Sheet != null) ExportImage(im, $"{Sheet}icon{k}.png"); var t = LoadTextureFromImage(im); UnloadImage(im); UnloadRenderTexture(rt); GenTextureMipmaps(ref t); SetTextureFilter(t, TextureFilter.Trilinear); Ui.Icons[k] = t;
        }
        letters = f; sheet = LoadRenderTexture(2048, 256 * (Fixed + plateNames.Length)); wordTex = sheet.Texture.Id; Lettering(); SetShaderValue(car, GetShaderLocation(car, "word"), 12, ShaderUniformDataType.Int);
    }
    /// <summary>The sheet with everything written on the cars: the fixed words first, then the name of every player for the number plates. The last one is for the car in the menu.</summary>
    const int Fixed = 4; static readonly string[] fixedWords = ["POLICE", "TAXI", "AMBULANCE", "7C19"]; readonly string[] plateNames = Enumerable.Repeat("", World.Max + 1).ToArray(); Font letters; RenderTexture2D sheet;
    public static string ShowName = "";
    void Lettering()
    {
        BeginTextureMode(sheet); ClearBackground(new Color(255, 255, 255, 0));
        for (int k = 0; k < Fixed + plateNames.Length; k++)
        {
            string s = k < Fixed ? fixedWords[k] : plateNames[k - Fixed]; if (s == "") continue; float z = 268, gap = k == 1 ? 52 : 16; var m = MeasureTextEx(letters, s, z, gap); float sx = k == 1 ? 1.35f : MathF.Min(k == 0 ? 1.5f : k < Fixed ? 2 : 1.7f, 1920 / m.X);
            Rlgl.PushMatrix(); Rlgl.Translatef(1024, 128 + 256 * k, 0); Rlgl.Scalef(sx, 1, 1); DrawTextEx(letters, s, new(-m.X / 2, -m.Y / 2), z, gap, Color.White); Rlgl.PopMatrix();
        }
        EndTextureMode(); GenTextureMipmaps(ref sheet.Texture); SetTextureFilter(sheet.Texture, TextureFilter.Trilinear);
    }
    /// <summary>Writes the sheet again when somebody joined, left or has a new name.</summary>
    void PlateNames(View v)
    {
        bool fresh = false; for (int k = 0; k < plateNames.Length; k++) { string s = (k == World.Max ? ShowName : v.Cars[k].On ? v.Cars[k].Name : plateNames[k]).Trim().ToUpperInvariant(); if (s != plateNames[k]) { plateNames[k] = s; fresh = true; } } if (fresh) Lettering();
    }
    public bool IconsOk; uint wordTex;
    void StripBody(Strip s)
    {
        var w = Matrix4x4.CreateRotationY(-s.Yaw) * Matrix4x4.CreateTranslation(new Vector3(s.Pos.X, 0, s.Pos.Y)); float grow = MathF.Min(1, s.Age * 4); int n = (int)MathF.Ceiling(s.Half); float step = s.Half / n;
        for (int i = -n; i < n; i++) { float z = (i + 0.5f) * step; if (!s.Spiky(z)) continue; var at = s.Pos + s.Across * z; Piece(spikes, Matrix4x4.CreateScale(1, grow, step) * Matrix4x4.CreateRotationY(-s.Yaw) * Matrix4x4.CreateTranslation(On(at, 0.01f))); }
        for (int k = -1; k <= 1; k += 2) if (s.HasPost(k))
        {
            var b = Matrix4x4.CreateScale(1, grow, 1) * Matrix4x4.CreateRotationY(-s.Yaw) * Matrix4x4.CreateTranslation(On(s.Pos + s.Across * s.PostAt(k))); Piece(barrier, b); bool on = (int)(time * 6) % 2 == 0;
            foreach (int q in new[] { -1, 1 }) Lit(barLamp, Matrix4x4.CreateTranslation(0, 0.97f, q * 0.85f) * b, on == (q > 0), q > 0);
        }
    }
    void Lit(Mesh m, Matrix4x4 w, bool on, bool blue) => Piece(m, w, on ? 1 : 0, blue ? (on ? new(70, 130, 255, 255) : new(20, 40, 110, 255)) : on ? new(255, 50, 50, 255) : new(110, 20, 24, 255));
    void Siren(Matrix4x4 w, bool fast) { Piece(lightBar, w); float t = time * (fast ? 5 : 2.2f) % 1; bool flick = t * 8 % 2 < 1.3f; Lit(barRed, w, t < 0.5f && flick, false); Lit(barBlue, w, t >= 0.5f && flick, true); }
}
