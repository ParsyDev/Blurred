using System.Numerics;
using Raylib_cs;
namespace Blurred;

/// <summary>The small parts that finish a car: wheels with brakes, grilles, seals, wipers, handles, badges, number plates. Everything is laid onto the real surface of the body, so nothing floats and nothing sinks in.</summary>
public sealed unsafe partial class Render
{
    readonly Mesh[] kits = new Mesh[9], rims = new Mesh[9]; Mesh brake, caliper;
    static readonly Color Ink = new(12, 13, 16, 255), Carbon = new(24, 26, 31, 120), Chrome = new(206, 212, 222, 160), Alloy = new(150, 156, 168, 160), DarkAlloy = new(64, 68, 76, 160), Amber = new(214, 112, 20, 255), LedWhite = new(226, 240, 255, 150);
    static readonly Color[] calipers = [new(40, 150, 226, 255), new(120, 126, 136, 255), new(90, 84, 78, 255), new(196, 34, 34, 255), new(120, 126, 136, 255), new(232, 178, 20, 255), new(196, 34, 34, 255), new(120, 126, 136, 255), new(120, 126, 136, 255)];
    /// <summary>Number plates with the name of the player: front and rear position, and how wide. A front plate at x = 0 is left out.</summary>
    static readonly Dictionary<int, (Vector3 front, Vector3 rear, float wide)> plateAt = new() { [0] = (default, new(0, 0.665f, 0), 1), [1] = (default, new(0, 0.80f, 0), 1), [2] = (default, new(0, 0.80f, 0), 1), [3] = (default, new(-2.276f, 0.80f, 0), 1), [4] = (default, new(-2.234f, 0.63f, 0), 1), [6] = (default, new(-1.178f, 0.985f, 0), 0.72f), [7] = (new(2.338f, 0.485f, 0), new(-2.275f, 0.775f, 0), 1), [8] = (default, new(-2.345f, 1.085f, 0), 1) };

    /// <summary>Finds points on a body and lays parts along them.</summary>
    sealed class Skin(CarModel.Form f, Builder b)
    {
        static float March(Func<float, float> d, float from, float to) { float step = MathF.Sign(to - from) * 0.02f, x = from; while ((to - x) * step > 0 && d(x) > 0) x += step; float a = x - step, c = x; for (int k = 0; k < 14; k++) { float m = (a + c) / 2; if (d(m) > 0) a = m; else c = m; } return (a + c) / 2; }
        float Body(Vector3 p) => MathF.Min(f.Shell(p), f.TrimShape(p)); float All(Vector3 p) => MathF.Min(Body(p), f.CabinShape(p));
        public Vector3 Side(float x, float y, int s) => new(x, y, s * March(z => All(new(x, y, z)), 1.3f, 0));
        public Vector3 Front(float y, float z) => new(March(x => Body(new(x, y, z)), 2.6f, 0.3f), y, z);
        public Vector3 Rear(float y, float z) => new(March(x => Body(new(x, y, z)), -2.6f, -0.3f), y, z);
        public Vector3 Top(float x, float z) => new(x, March(y => All(new(x, y, z)), 2.0f, 0.2f), z);
        public Vector3 Screen(float y, float z) => new(March(x => f.CabinShape(new(x, y, z)), 2.2f, -0.5f), y, z);
        public Vector3 Normal(Vector3 p) { const float e = 0.012f; var n = new Vector3(All(p + Vector3.UnitX * e) - All(p - Vector3.UnitX * e), All(p + Vector3.UnitY * e) - All(p - Vector3.UnitY * e), All(p + Vector3.UnitZ * e) - All(p - Vector3.UnitZ * e)); return n.LengthSquared() < 1e-9f ? Vector3.UnitY : Vector3.Normalize(n); }
        /// <summary>A thin round moulding through these points, half sunk into the surface.</summary>
        public void Line(Vector3[] p, float r, Color c, int seg = 6) { for (int i = 0; i + 1 < p.Length; i++) { Vector3 a = p[i] + Normal(p[i]) * r * 0.35f, e = p[i + 1] + Normal(p[i + 1]) * r * 0.35f, d = e - a; float l = d.Length(); if (l > 1e-4f) Turn(b, a, d, [new(-r * 0.2f, r), new(l + r * 0.2f, r)], c, seg); } }
        public static Vector3[] Walk(int n, Func<float, Vector3> at) => Enumerable.Range(0, n + 1).Select(i => at(i / (float)n)).ToArray();
        /// <summary>A piece of the surface itself in another colour, lifted a hair.</summary>
        public void Patch(int nu, int nv, Func<float, float, Vector3> at, float lift, Color c)
        {
            (Vector3 p, Vector3 n) V(int i, int j) { var p = at(i / (float)nu, j / (float)nv); var n = Normal(p); return (p + n * lift, n); }
            for (int i = 0; i < nu; i++) for (int j = 0; j < nv; j++) { var q = new[] { V(i, j), V(i + 1, j), V(i + 1, j + 1), V(i, j + 1) }; if (Vector3.Dot(Vector3.Cross(q[1].p - q[0].p, q[2].p - q[0].p), q[0].n) < 0) (q[1], q[3]) = (q[3], q[1]); foreach (int k in new[] { 0, 1, 2, 0, 2, 3 }) b.Vert(q[k].p, q[k].n, c); }
        }
        /// <summary>A frame round a field on the nose or tail, its corners following the body.</summary>
        public void Frame(Func<float, float, Vector3> at, float r, Color c) { Line(Walk(10, t => at(t, 0)), r, c); Line(Walk(10, t => at(t, 1)), r, c); Line(Walk(4, t => at(0, t)), r, c); Line(Walk(4, t => at(1, t)), r, c); }
        public void Ring(Func<float, float, Vector3> at, float size, float r, Color c) => Line(Walk(24, t => at(MathF.Cos(t * MathF.Tau) * size, MathF.Sin(t * MathF.Tau) * size)), r, c, 5);
        public void Handle(float x, float y, Color c, float len = 0.15f) { foreach (int s in new[] { -1, 1 }) { var p = Side(x, y, s); Patch(3, 2, (u, v) => Side(x + (u - 0.5f) * len * 0.8f, y + (v - 0.5f) * 0.05f, s), 0.002f, Ink); b.Rounded(p + Vector3.UnitZ * (s * 0.012f), Vector3.UnitX * (len / 2), Vector3.UnitY * 0.013f, Vector3.UnitZ * 0.011f, 0.007f, c); } }
        /// <summary>Two blades resting on the windscreen, the rubber seals round the glass and the dark strip under it.</summary>
        public void Glass(Color seal, Color blade, bool two = true)
        {
            float y0 = f.Win2.Z, y1 = f.Win2.W, half = f.RoofWide - 0.17f; Line(Walk(12, t => Screen(y0 - 0.008f, (t * 2 - 1) * half)), 0.011f, Ink);
            foreach (float z in two ? new[] { -half * 0.86f, -half * 0.06f } : new[] { -half * 0.55f }) { float len = two ? half * 0.82f : half * 1.15f, up = (y1 - y0) * 0.30f; Line(Walk(6, t => { var p = Screen(y0 + 0.012f + up * t, z + len * t); return p + Normal(p) * 0.012f; }), 0.0065f, blade, 5); Line(Walk(3, t => { var p = Screen(y0 - 0.005f + up * 0.55f * t, z + len * 0.55f * t); return p + Normal(p) * 0.022f; }), 0.0055f, blade, 5); }
            float xa(float y) => f.Win.X - y * f.Win.Y - 0.14f; float xb(float y) => f.Win.Z + y * f.Win.W + 0.21f;
            foreach (int s in new[] { -1, 1 }) { Line(Walk(12, t => Side(xa(y0) + (xb(y0) - xa(y0)) * t, y0 - 0.004f, s)), 0.0075f, seal); Line(Walk(12, t => Side(xa(y1) + (xb(y1) - xa(y1)) * t, y1 + 0.004f, s)), 0.0060f, seal); }
        }
        /// <summary>A round flap for the fuel, one thin gap.</summary>
        public void Fuel(float x, float y) => Ring((a, e) => Side(x + a, y + e, 1), 0.066f, 0.0035f, Ink);
        public void Bolt(Vector3 p, float r, Color c) { var n = Normal(p); Turn(b, p - n * 0.004f, n, [new(0, r), new(0.008f, r), new(0.012f, r * 0.7f), new(0.012f, 0)], c, 8); }
        public void Box(float x, float y, float z, float a, float h, float d, float k, Color c) => b.Bevel(new(x, y, z), new(a, h, d), k, c);
        public void Rod(Vector3 p, Vector3 q, float r, Color c, int seg = 8) { var w = q - p; Turn(b, p, w, [new(0, 0), new(0, r), new(w.Length(), r), new(w.Length(), 0)], c, seg); }
    }

    /// <summary>A cast wheel: turned rim, spokes with cut edges, a cap and nuts. twist pairs the spokes up into a V.</summary>
    static Mesh Wheel(int spokes, float w0, float w1, float twist, Color face, Color flank, Color lip, int nuts, float cap, Color nut) => Build(b =>
    {
        var Z = Vector3.UnitZ; foreach (int s in new[] { -1, 1 })
        {
            Turn(b, default, Z * s, [new(0.015f, 0.262f), new(0.100f, 0.262f), new(0.128f, 0.270f)], new(30, 32, 37, 130), 48); Turn(b, default, Z * s, [new(0.128f, 0.270f), new(0.146f, 0.282f), new(0.150f, 0.292f), new(0.144f, 0.300f)], lip, 48); Turn(b, default, Z * s, [new(0.015f, 0.262f), new(0.016f, 0)], new(11, 12, 14, 130), 32);
            for (int k = 0; k < spokes; k++)
            {
                float a = k * MathF.Tau / spokes + (twist == 0 ? 0 : k % 2 == 0 ? twist : -twist), a0 = k * MathF.Tau / spokes; Vector3 D(float q) => new(MathF.Cos(q), MathF.Sin(q), 0); Vector3 p = D(a0) * 0.045f, q = D(a) * 0.268f, side = Vector3.Normalize(Vector3.Cross(Z, q - p));
                Vector3 P(float t, float e, float deep) { float wide = (w0 + (w1 - w0) * t) / 2, rise = 0.112f + 0.012f * t - 0.018f * MathF.Sin(t * MathF.PI); return Vector3.Lerp(p, q, t) + side * (e * (wide + (deep > 0 ? 0.009f : 0))) + Z * (s * (rise - deep)); }
                for (int i = 0; i < 4; i++) { float t0 = i / 4f, t1 = (i + 1) / 4f; b.Tri2(P(t0, -1, 0), P(t0, 1, 0), P(t1, 1, 0), P(t1, -1, 0), face with { A = 255 }); foreach (int e in new[] { -1, 1 }) { b.Tri2(P(t0, e, 0), P(t1, e, 0), P(t1, e, 0.009f), P(t0, e, 0.009f), face with { A = 255 }); b.Tri2(P(t0, e, 0.009f), P(t1, e, 0.009f), P(t1, e, 0.042f), P(t0, e, 0.042f), flank); } }
            }
            Turn(b, default, Z * s, [new(0.05f, 0.078f), new(0.110f, 0.074f), new(0.118f, 0.066f), new(0.118f, 0)], flank, 24); Turn(b, default, Z * s, [new(0.110f, cap), new(0.128f, cap), new(0.136f, cap * 0.82f), new(0.138f, 0)], nut, 20);
            for (int k = 0; k < nuts; k++) { float a = (k + 0.5f) * MathF.Tau / nuts; Turn(b, new Vector3(MathF.Cos(a), MathF.Sin(a), 0) * 0.056f, Z * s, [new(0.115f, 0.0085f), new(0.128f, 0.0085f), new(0.130f, 0)], Chrome, 6); }
        }
    });

    void MakeDetail()
    {
        Vector3 X = Vector3.UnitX, Y = Vector3.UnitY, Z = Vector3.UnitZ; int[] both = [-1, 1];
        rims[0] = Wheel(10, 0.030f, 0.024f, 0.16f, Alloy, DarkAlloy, Alloy, 5, 0.030f, Ink); rims[1] = Wheel(5, 0.070f, 0.088f, 0, new(112, 118, 128, 160), DarkAlloy, Chrome, 5, 0.036f, Chrome); rims[2] = Wheel(6, 0.062f, 0.080f, 0, new(58, 60, 64, 160), new(36, 37, 40, 130), DarkAlloy, 6, 0.034f, Steel);
        rims[3] = Wheel(5, 0.056f, 0.098f, 0, new(120, 124, 132, 160), new(46, 48, 54, 130), Chrome, 5, 0.034f, Chrome); rims[5] = Wheel(10, 0.024f, 0.020f, 0.11f, new(34, 36, 42, 160), new(16, 17, 20, 130), new(44, 46, 54, 160), 0, 0.040f, Tip); rims[6] = Wheel(6, 0.030f, 0.026f, 0.20f, DarkAlloy, new(34, 36, 42, 130), Alloy, 0, 0.046f, Steel);
        rims[7] = Wheel(7, 0.046f, 0.058f, 0, DarkAlloy, new(36, 38, 44, 130), Alloy, 5, 0.034f, Alloy); rims[8] = Wheel(8, 0.044f, 0.060f, 0, Alloy, DarkAlloy, Chrome, 6, 0.040f, Chrome); rims[4] = wire;
        brake = Build(b => { foreach (int s in both) { Turn(b, default, Z * s, [new(0.030f, 0.215f), new(0.052f, 0.215f), new(0.055f, 0.212f), new(0.055f, 0.110f)], new(136, 140, 148, 160), 40); Turn(b, default, Z * s, [new(0.055f, 0.110f), new(0.075f, 0.100f), new(0.075f, 0)], new(40, 42, 47, 130), 24); } });
        caliper = Build(b => { foreach (int s in both) for (int k = 0; k < 5; k++) { Vector3 P(float a, float r, float z) => new(MathF.Cos(a) * r, MathF.Sin(a) * r, s * z); float a0 = 2.25f + k * 0.17f, a1 = a0 + 0.17f; Color c = new(255, 255, 255, 255); b.Tri2(P(a0, 0.150f, 0.082f), P(a1, 0.150f, 0.082f), P(a1, 0.226f, 0.082f), P(a0, 0.226f, 0.082f), c); b.Tri2(P(a0, 0.226f, 0.082f), P(a1, 0.226f, 0.082f), P(a1, 0.236f, 0.040f), P(a0, 0.236f, 0.040f), c); b.Tri2(P(a0, 0.150f, 0.082f), P(a1, 0.150f, 0.082f), P(a1, 0.146f, 0.050f), P(a0, 0.146f, 0.050f), c); if (k is 0 or 4) { float e = k == 0 ? a0 : a1; b.Tri2(P(e, 0.150f, 0.082f), P(e, 0.226f, 0.082f), P(e, 0.236f, 0.040f), P(e, 0.146f, 0.050f), c); } } });
        Mesh Kit(int kind, Action<Skin, Builder> make) => Build(b => make(new Skin(CarModel.Forms[kind], b), b));
        void Bezel(Skin k, CarModel.Form f, bool front, float grow, float r, Color c) { foreach (int s in both) { float y = front ? f.LampY : f.TailY, z = front ? f.LampZ : f.TailZ, w = (front ? f.LampW : f.TailW) + grow, h = (front ? f.LampH : f.TailH) + grow; k.Frame((u, v) => front ? k.Front(y + (v * 2 - 1) * h, s * (z + (u * 2 - 1) * w)) : k.Rear(y + (v * 2 - 1) * h, s * (z + (u * 2 - 1) * w)), r, c); } }

        kits[0] = Kit(0, (k, b) =>
        {   // ice coupe: a slim grille between the lamps, splitter, day lights, carbon tail lip and diffuser
            Vector3 Nose(float u, float v) => k.Front(0.625f + v * 0.085f, (u * 2 - 1) * (0.30f - 0.03f * v)); k.Patch(16, 4, Nose, 0.002f, Ink); for (int i = 1; i < 4; i++) k.Line(Skin.Walk(12, t => Nose(t, i / 4f)), 0.0045f, DarkAlloy, 5); k.Frame(Nose, 0.0065f, Alloy);
            k.Box(2.20f, 0.205f, 0, 0.30f, 0.022f, 1.66f, 0.008f, Carbon); foreach (int s in both) { k.Patch(6, 2, (u, v) => k.Front(0.385f + v * 0.060f, s * (0.60f + u * 0.17f)), 0.003f, Ink); k.Line(Skin.Walk(5, t => k.Front(0.415f, s * (0.615f + t * 0.14f))), 0.011f, LedWhite); k.Box(2.06f, 0.27f, s * 0.865f, 0.24f, 0.10f, 0.018f, 0.005f, Carbon); }
            k.Glass(Ink, Ink); k.Handle(-0.46f, 0.875f, DarkAlloy);
            for (int s = -5; s < 5; s++) { float z0 = s * 0.145f, z1 = z0 + 0.145f; Vector3 T(float z, float x, float up) => k.Top(x, z) + Y * up; foreach (var (x0, u0, x1, u1) in new[] { (-1.86f, 0.006f, -1.95f, 0.034f), (-1.95f, 0.034f, -2.05f, 0.055f), (-2.05f, 0.055f, -2.05f, 0.030f), (-2.05f, 0.030f, -1.90f, -0.01f) }) b.Tri2(T(z0, x0, u0), T(z1, x0, u0), T(z1, x1, u1), T(z0, x1, u1), Carbon); }
            for (int i = -3; i <= 3; i++) k.Box(-2.15f, 0.30f, i * 0.17f, 0.20f, 0.13f, 0.014f, 0.004f, Carbon); var fin = k.Top(-0.72f, 0); b.Tri2(fin + X * 0.07f, fin - X * 0.07f, fin + new Vector3(-0.075f, 0.055f, 0), fin + new Vector3(-0.045f, 0.055f, 0), Carbon);
            k.Patch(6, 2, (u, v) => k.Rear(0.595f + v * 0.14f, (u - 0.5f) * 0.42f), 0.002f, Ink);
        });
        kits[1] = Kit(1, (k, b) =>
        {   // patrol car: chrome grille and lamp frames, spotlight on the pillar, aerials, four handles
            var f = CarModel.Forms[1]; Vector3 Nose(float u, float v) => k.Front(0.685f + v * 0.15f, (u * 2 - 1) * 0.435f); k.Patch(16, 4, Nose, 0.002f, Ink); for (int i = 1; i < 6; i++) k.Line(Skin.Walk(12, t => Nose(t, i / 6f)), 0.0050f, Alloy, 5); k.Line(Skin.Walk(4, t => Nose(0.5f, t)), 0.010f, Chrome); k.Frame(Nose, 0.0085f, Chrome); Bezel(k, f, true, 0.008f, 0.0085f, Chrome); Bezel(k, f, false, 0.008f, 0.0070f, Chrome);
            k.Line(Skin.Walk(20, t => k.Front(0.475f, (t * 2 - 1) * 0.78f)), 0.016f, Chrome); k.Line(Skin.Walk(20, t => k.Rear(0.475f, (t * 2 - 1) * 0.78f)), 0.016f, Chrome); k.Glass(Ink, Ink); k.Handle(-0.46f, 0.905f, Chrome); k.Handle(-0.76f, 0.905f, Chrome);
            var at = k.Side(0.60f, 1.20f, -1) + new Vector3(0.06f, 0.02f, -0.07f); Turn(b, at, X, [new(-0.085f, 0), new(-0.075f, 0.030f), new(-0.02f, 0.062f), new(0.045f, 0.066f), new(0.052f, 0.060f)], Chrome, 20); Turn(b, at, X, [new(0.046f, 0.060f), new(0.050f, 0)], new(214, 222, 232, 190), 20); k.Rod(at, at + new Vector3(-0.07f, -0.03f, 0.09f), 0.012f, DarkAlloy);
            foreach (var (x, z, h) in new[] { (-1.78f, 0.42f, 0.55f), (-1.86f, -0.46f, 0.34f) }) { var p = k.Top(x, z); k.Rod(p, p + Y * 0.03f, 0.020f, Ink); k.Rod(p, p + new Vector3(-0.10f * h, h, 0), 0.0045f, Ink, 5); }
            k.Patch(6, 2, (u, v) => k.Rear(0.725f + v * 0.15f, (u - 0.5f) * 0.46f), 0.002f, Ink); k.Line(Skin.Walk(6, t => k.Rear(0.895f, (t - 0.5f) * 0.44f)), 0.010f, Chrome);
            foreach (float y in new[] { 0.36f, 0.64f }) foreach (int s in both) k.Box(2.425f, y, s * 0.30f, 0.045f, 0.10f, 0.10f, 0.014f, Ink); // rubber on the push bar
        });
        kits[2] = Kit(2, (k, b) =>
        {   // armoured car: cages over the lamps, tow hooks, step bars, a bolted plate across the tail, one whip aerial
            var f = CarModel.Forms[2]; var iron = new Color(58, 56, 58, 130); foreach (int s in both)
            {
                float z = f.LampZ, w = f.LampW + 0.02f, h = f.LampH + 0.018f; Vector3 L(float u, float v) { var p = k.Front(f.LampY + v * h, s * (z + u * w)); return p + k.Normal(p) * 0.030f; } foreach (float u in new[] { -1f, -0.33f, 0.33f, 1f }) k.Line(Skin.Walk(4, t => L(u, t * 2 - 1)), 0.0085f, iron); foreach (float v in new[] { -1f, 0f, 1f }) k.Line(Skin.Walk(6, t => L(t * 2 - 1, v)), 0.0085f, iron);
                k.Rod(new(0.70f, 0.245f, s * 1.02f), new(-0.70f, 0.245f, s * 1.02f), 0.032f, iron, 12); foreach (float x in new[] { -0.52f, 0, 0.52f }) k.Rod(new(x, 0.245f, s * 1.02f), new(x, 0.30f, s * 0.80f), 0.020f, iron);
                for (int i = 0; i < 8; i++) { float a = i * MathF.PI / 7 - MathF.PI / 2, e = (i + 1) * MathF.PI / 7 - MathF.PI / 2; if (i < 7) k.Rod(new(2.36f + MathF.Cos(a) * 0.055f, 0.285f + MathF.Sin(a) * 0.045f, s * 0.26f), new(2.36f + MathF.Cos(e) * 0.055f, 0.285f + MathF.Sin(e) * 0.045f, s * 0.26f), 0.015f, new Color(168, 40, 34, 255)); }
                for (int i = 0; i < 9; i++) { float a = (i + 0.5f) * MathF.PI / 9; foreach (float x in new[] { 1.30f, -1.30f }) { var p = k.Side(x + MathF.Cos(a) * (f.Arch - 0.045f), f.WheelY + MathF.Sin(a) * (f.Arch - 0.045f), s); if (MathF.Abs(p.Z) > 0.75f) k.Bolt(p, 0.014f, DarkAlloy); } } // bolted arches
            }
            Vector3 Back(float u, float v) => k.Rear(0.50f + v * 0.18f, (u * 2 - 1) * 0.80f); k.Patch(14, 3, Back, 0.018f, new(104, 107, 113, 120)); k.Frame((u, v) => { var p = Back(u, v); return p + k.Normal(p) * 0.010f; }, 0.012f, iron); foreach (float u in new[] { 0.04f, 0.27f, 0.5f, 0.73f, 0.96f }) foreach (float v in new[] { 0.16f, 0.84f }) { var p = Back(u, v); k.Bolt(p + k.Normal(p) * 0.018f, 0.016f, DarkAlloy); }
            k.Glass(Ink, Ink); k.Handle(-0.46f, 1.015f, iron); k.Handle(-0.78f, 1.015f, iron); k.Patch(6, 2, (u, v) => k.Rear(0.725f + v * 0.15f, (u - 0.5f) * 0.46f), 0.002f, Ink); var q = k.Top(-1.55f, 0.62f); k.Rod(q, q + Y * 0.05f, 0.024f, iron); k.Rod(q, q + new Vector3(-0.10f, 0.80f, 0), 0.0055f, Ink, 5); Bezel(k, f, false, 0.008f, 0.009f, iron);
        });
        kits[3] = Kit(3, (k, b) =>
        {   // muscle car: bright mouldings, bonnet pins, side markers, framed tail lamps, a black tail lip
            var f = CarModel.Forms[3]; k.Glass(Chrome, Chrome); k.Handle(-0.44f, 0.835f, Chrome, 0.14f); Bezel(k, f, false, 0.008f, 0.0080f, Chrome); k.Fuel(-1.62f, 0.86f);
            foreach (int s in both)
            {
                foreach (float x in new[] { 2.06f }) { var p = k.Top(x, s * 0.50f); k.Bolt(p, 0.030f, Chrome); k.Rod(p, p + Y * 0.035f, 0.0075f, Chrome); } // pins that hold the bonnet
                k.Patch(5, 2, (u, v) => k.Side(1.965f + u * 0.13f, 0.700f + v * 0.045f, s), 0.004f, Amber); k.Frame((u, v) => k.Side(1.965f + u * 0.13f, 0.700f + v * 0.045f, s), 0.0050f, Chrome); k.Patch(5, 2, (u, v) => k.Side(-2.10f + u * 0.13f, 0.700f + v * 0.045f, s), 0.004f, new(150, 16, 20, 255)); k.Frame((u, v) => k.Side(-2.10f + u * 0.13f, 0.700f + v * 0.045f, s), 0.0050f, Chrome);
                k.Line(Skin.Walk(20, t => k.Side(0.66f - t * 1.34f, 0.445f, s)), 0.0085f, Chrome); foreach (float z in new[] { 0.42f, 0.62f }) k.Line(Skin.Walk(3, t => k.Rear(0.750f + t * 0.10f, s * z)), 0.0060f, Ink); // three panes in every tail lamp
                k.Patch(4, 1, (u, v) => k.Side(0.76f + u * 0.10f - v * 0.02f, 0.86f + v * 0.028f, s), 0.004f, Chrome);
            }
            for (int s = -6; s < 6; s++) { float z0 = s * 0.125f, z1 = z0 + 0.125f; Vector3 T(float z, float x, float up) => k.Top(x, z) + Y * up; foreach (var (x0, u0, x1, u1) in new[] { (-1.92f, 0.008f, -2.02f, 0.042f), (-2.02f, 0.042f, -2.13f, 0.065f), (-2.13f, 0.065f, -2.15f, 0.030f), (-2.15f, 0.030f, -1.96f, -0.01f) }) b.Tri2(T(z0, x0, u0), T(z1, x0, u0), T(z1, x1, u1), T(z0, x1, u1), new(16, 17, 20, 255)); }
        });
        kits[4] = Kit(4, (k, b) =>
        {   // grand tourer: fine chrome round the glass, wire-thin wipers, a filler cap, a bonnet line and a boot catch
            k.Glass(Chrome, Chrome); Turn(b, k.Side(-1.45f, 0.885f, 1) - Z * 0.004f, k.Normal(k.Side(-1.45f, 0.885f, 1)), [new(0, 0.050f), new(0.010f, 0.050f), new(0.018f, 0.040f), new(0.018f, 0)], Chrome, 24); k.Line(Skin.Walk(4, t => k.Rear(0.815f, (t - 0.5f) * 0.16f)), 0.012f, Chrome);
            k.Line(Skin.Walk(16, t => k.Top(2.02f - t * 0.62f, 0)), 0.0080f, Chrome); foreach (int s in both) { k.Ring((a, e) => k.Rear(0.74f + e * 1.7f, s * (0.64f + a)), 0.058f, 0.0065f, Chrome); foreach (float y in new[] { 0.52f, 0.86f }) k.Box(0.575f, y, s * (MathF.Abs(k.Side(0.575f, y, s).Z) + 0.002f), 0.040f, 0.045f, 0.010f, 0.003f, Alloy); }
            k.Frame((u, v) => k.Rear(0.560f + v * 0.14f, (u - 0.5f) * 0.50f), 0.0060f, Chrome);
        });
        kits[5] = Kit(5, (k, b) =>
        {   // prototype: intakes under the lamps, one tall wiper, quick fasteners along the panels, tow loops, lamp housings
            var f = CarModel.Forms[5]; k.Glass(Ink, Ink, false); foreach (int s in both)
            {
                Vector3 Duct(float u, float v) => k.Front(0.385f + v * 0.100f, s * (0.715f + u * 0.17f)); k.Patch(6, 3, Duct, 0.003f, Ink); k.Line(Skin.Walk(5, t => Duct(t, 0.5f)), 0.0050f, Carbon); k.Frame(Duct, 0.0070f, Carbon); Bezel(k, f, true, 0.006f, 0.0070f, Ink);
                foreach (var (x, z) in new[] { (1.98f, 0.34f), (1.98f, 0.10f), (1.02f, 0.38f), (-1.05f, 0.86f), (-1.95f, 0.86f), (0.80f, 0.80f), (1.80f, 0.80f) }) k.Bolt(k.Top(x, s * z), 0.013f, Alloy); foreach (float x in new[] { -0.44f, 0.46f }) k.Bolt(k.Side(x, 0.415f, s), 0.013f, Alloy);
                k.Patch(4, 2, (u, v) => k.Side(0.20f + u * 0.11f, 0.585f + v * 0.030f, s), 0.004f, Ink);
            }
            Turn(b, new(-2.24f, 0.44f, -0.40f), -X, [new(0, 0.022f), new(0.14f, 0.022f), new(0.14f, 0)], Tip, 10); k.Box(0.02f, 1.172f, 0, 0.05f, 0.03f, 0.10f, 0.008f, LedWhite with { A = 255 });
        });
        kits[6] = Build(b =>
        {   // motorcycle: drilled discs with four-piston calipers, chain, filler cap, indicators, plate holder
            void Rod(Vector3 p, Vector3 q, float r, Color c, int seg = 8) { var w = q - p; Turn(b, p, w, [new(0, 0), new(0, r), new(w.Length(), r), new(w.Length(), 0)], c, seg); } const float ax = CarModel.Bike.AxleX, ay = CarModel.Bike.AxleY;
            foreach (int s in both)
            {
                for (int k = 0; k < 16; k++) { float a = k * MathF.Tau / 16, r = k % 2 == 0 ? 0.168f : 0.128f; Turn(b, new(ax + MathF.Cos(a) * r, ay + MathF.Sin(a) * r, s * 0.1085f), Z * s, [new(0, 0.0085f), new(0.0025f, 0.0085f), new(0.0026f, 0)], Ink, 8); }
                b.Rounded(new(ax - 0.155f, ay + 0.095f, s * 0.118f), Vector3.Normalize(new(0.52f, 0.85f, 0)) * 0.070f, Vector3.Normalize(new(-0.85f, 0.52f, 0)) * 0.034f, Z * 0.026f, 0.012f, calipers[6]); foreach (float e in new[] { -0.030f, 0.030f }) Turn(b, new Vector3(ax - 0.155f, ay + 0.095f, s * 0.142f) + Vector3.Normalize(new(0.52f, 0.85f, 0)) * e, Z * s, [new(0, 0.014f), new(0.006f, 0.014f), new(0.007f, 0)], Steel, 12);
                b.Rounded(new(-1.02f, 1.045f, s * 0.145f), X * 0.032f, Y * 0.015f, Z * 0.034f, 0.010f, Amber); Rod(new(-1.00f, 1.055f, 0), new(-1.02f, 1.045f, s * 0.12f), 0.009f, Ink); for (int k = 0; k < 6; k++) { float a = k * MathF.Tau / 6; Turn(b, new(0.10f + MathF.Cos(a) * 0.086f, 0.42f + MathF.Sin(a) * 0.086f, s * 0.226f), Z * s, [new(0, 0.0075f), new(0.008f, 0.0075f), new(0.009f, 0)], Steel, 6); }
            }
            for (int k = 0; k < 26; k++) foreach (var (p, q) in new[] { (new Vector3(-ax, ay + 0.095f, -0.118f), new Vector3(-0.13f, 0.510f, -0.118f)), (new(-ax, ay - 0.095f, -0.118f), new(-0.13f, 0.430f, -0.118f)) }) b.Bevel(Vector3.Lerp(p, q, (k + 0.5f) / 26), new(0.021f, 0.017f, 0.014f), 0.003f, k % 2 == 0 ? Alloy : DarkAlloy); Turn(b, new(-ax, ay, -0.111f), -Z, [new(0, 0.100f), new(0.012f, 0.100f), new(0.013f, 0.060f)], DarkAlloy, 30);
            Turn(b, new(0.24f, 1.150f, 0), new(0.18f, 1, 0), [new(0, 0.048f), new(0.018f, 0.046f), new(0.022f, 0.036f), new(0.022f, 0)], Alloy, 24); for (int k = 0; k < 6; k++) { float a = k * MathF.Tau / 6; Turn(b, new(0.236f + MathF.Cos(a) * 0.036f, 1.170f - MathF.Cos(a) * 0.0065f, MathF.Sin(a) * 0.036f), new(0.18f, 1, 0), [new(0, 0.005f), new(0.005f, 0.005f), new(0.006f, 0)], Ink, 6); }
            b.Bevel(new(-1.165f, 0.985f, 0), new(0.014f, 0.15f, 0.19f), 0.004f, Ink); Rod(new(-1.08f, 1.10f, 0), new(-1.160f, 1.02f, 0), 0.016f, Ink);
        });
        foreach (int kind in plateAt.Keys.ToArray()) { var p = plateAt[kind]; if (p.rear.X == 0) Build(b => p.rear = new Skin(CarModel.Forms[kind], b).Rear(p.rear.Y, 0) - X * 0.008f); plateAt[kind] = p; }
        cabPlate = Build(b => b.Bevel(default, new(0.018f, 0.125f, 0.33f), 0.004f, White));
    }
    /// <summary>The finished details of one car and its number plates.</summary>
    void Details(int kind, Matrix4x4 body, int idx)
    {
        if (kits[kind].VertexCount > 0) Piece(kits[kind], body);
        if (plateAt.TryGetValue(kind, out var p)) { Set(car, "row", (float)(Fixed + (Showroom ? World.Max : idx))); var size = Matrix4x4.CreateScale(1, 1, p.wide); if (p.front.X > 0) Part(cabPlate, 13, size * Matrix4x4.CreateTranslation(p.front) * body); Part(cabPlate, 13, size * Matrix4x4.CreateTranslation(p.rear) * body); }
    }
}
