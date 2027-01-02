using System.Numerics;
using Raylib_cs;
using static Raylib_cs.Raylib;
namespace Blurred;

/// <summary>
/// The car is described as a smooth mathematical shape and turned into a mesh at start-up, so every edge is rounded like pressed metal.
/// x is forward, y up, z right, in metres.
/// </summary>
public sealed unsafe partial class CarModel
{
    public readonly Mesh Tyre, Rim, Soft; public readonly Mesh[] Body, Cabin, Trim, Lights, Tails; /* one of each per car */ public readonly Mesh Metal, Rider, Helmet; // only for the motorcycle
    public const float WheelX = 1.35f, WheelY = 0.42f;
    delegate float Shape(Vector3 p);

    static float Sat(float x) => Math.Clamp(x, 0, 1);
    static float Min(float a, float b, float k) { float h = MathF.Max(k - MathF.Abs(a - b), 0) / k; return MathF.Min(a, b) - h * h * k * 0.25f; }
    static float Max(float a, float b, float k) => -Min(-a, -b, k);
    static float Poly(float x, float y, Vector2[] v)
    {
        var p = new Vector2(x, y); float d = Vector2.DistanceSquared(p, v[0]), s = 1;
        for (int i = 0, j = v.Length - 1; i < v.Length; j = i++)
        {
            Vector2 e = v[j] - v[i], w = p - v[i], b = w - e * Sat(Vector2.Dot(w, e) / Vector2.Dot(e, e)); d = MathF.Min(d, b.LengthSquared());
            bool c1 = p.Y >= v[i].Y, c2 = p.Y < v[j].Y, c3 = e.X * w.Y > e.Y * w.X; if (c1 && c2 && c3 || !c1 && !c2 && !c3) s = -s;
        }
        return s * MathF.Sqrt(d);
    }
    static float Rect(float x, float y, float hx, float hy, float r) { float a = MathF.Abs(x) - hx + r, b = MathF.Abs(y) - hy + r; return MathF.Min(MathF.Max(a, b), 0) + MathF.Sqrt(MathF.Max(a, 0) * MathF.Max(a, 0) + MathF.Max(b, 0) * MathF.Max(b, 0)) - r; }

    /// <summary>The outline of one car: side view, roof, bumper, and how round, wide and tall it is. All cars share the same footprint, so none is easier to hit.</summary>
    public sealed class Form
    {
        public required Vector2[] Side, Roof, Bumper; public float Round = 0.17f, Wide = 0.935f, Lean = 0.11f, Nose = 0.19f, Arch = 0.585f, WheelY = CarModel.WheelY, WheelSize = 1, RoofWide = 0.845f, RoofLean = 0.50f, RoofBase = 1, LampY = 0.69f, LampZ = 0.535f, LampW = 0.185f, LampH = 0.078f, TailY = 0.83f, TailZ, TailW = 0.74f, TailH = 0.05f, Bump = 0.045f, CabinRound = 0.13f, LampR = 0.03f, Hip, Crease = 1, Grid;
        public Vector2[]? PodF, PodR; public float PodIn = 0.60f, PodRound = 0.09f, PodBlend = 0.07f, Waist; /* narrow between the wheels */ public bool Classic; public float Well = 0.5f; // no plastic sills; how deep the wheels sit in the body
        public bool Bike; public bool Flare = true; // arches that swell out over the wheels
        /// <summary>Where things sit on this car: turret x and height, rocket tube height and distance, mine height.</summary>
        public float TurretX = -0.45f, TurretY = 1.575f, TubeY = 1.13f, TubeZ = 1.07f, MineX = -1.84f, MineY = 1.085f, Tall = 1.85f, PipeX = -2.3f, PipeY = 0.385f, PipeZ = 0.505f, EyeX = 0.55f, EyeY = 0;
        /// <summary>Height of the bodywork at a point along the car.</summary>
        /// <summary>Where the air tears off at the tail: the rear corner just outside the lamps.</summary>
        public Vector3 Corner => Bike ? new(-1.10f, 1.12f, 0.09f) : new(-2.06f, TailY, Width(-2.06f, TailY) - 0.05f);
        public float Top(float x) { float top = 0; foreach (var q in new[] { Side, Roof }) for (int i = 0; i < q.Length; i++) { var a = q[i]; var b = q[(i + 1) % q.Length]; if (MathF.Abs(a.X - b.X) > 0.01f && x >= MathF.Min(a.X, b.X) && x <= MathF.Max(a.X, b.X)) top = MathF.Max(top, a.Y + (b.Y - a.Y) * (x - a.X) / (b.X - a.X)); } return top; }
        /// <summary>Window slopes for the paint: front x and slope, rear x and slope; roof width and lean, lower and upper edge.</summary>
        public Vector4 Win = new(0.98f + 0.96f * 2.18f, 2.18f, -1.72f - 1.05f * 2.19f, 2.19f), Win2 = new(1.345f, 0.5f, 1.075f, 1.395f);
        static readonly Vector2[] diffuser = [new(-2.24f, 0.50f), new(-1.84f, 0.52f), new(-1.80f, 0.20f), new(-2.12f, 0.24f)];
        float Width(float x, float y) { float f = Sat((x - 1.4f) / 0.85f), r = Sat((-x - 1.55f) / 0.65f), t = Sat((y - 0.64f) / 0.45f); return Wide - Lean * t * t - Nose * f * f - Nose * 0.42f * r * r - 0.05f * Sat((0.52f - y) / 0.25f) - Waist * (1 - MathF.Min(1, Bulge(x) * 2.2f)) * (MathF.Abs(x) < 1.2f ? 1 : 0) + (Hip > 0 ? Hip * Bulge(x) * Sat((y - 0.35f) / 0.3f) : 0); }
        static float Bulge(float x) { float a = Sat(1 - MathF.Abs(x + 1.30f) / 0.85f), b = Sat(1 - MathF.Abs(x - 1.30f) / 0.95f); return a * a * (3 - 2 * a) + 0.45f * b * b * (3 - 2 * b); } // hips: wide over the wheels, narrow at the doors
        float Wheels(float x, float y) => MathF.Min(MathF.Sqrt((x - WheelX) * (x - WheelX) + (y - WheelY) * (y - WheelY)), MathF.Sqrt((x + WheelX) * (x + WheelX) + (y - WheelY) * (y - WheelY)));
        public float Shell(Vector3 p)
        {
            float z = MathF.Abs(p.Z), hood = p.X > 0.4f ? Bump * Sat((0.60f - z) / 0.16f) * Sat((p.X - 0.4f) / 0.3f) * Sat((2.05f - p.X) / 0.35f) : 0;
            float d = Max(Poly(p.X, p.Y - hood, Side), z - Width(p.X, p.Y), Round), q = Wheels(p.X, p.Y); if (Flare) d = Min(d, Max(q - Arch, MathF.Max(MathF.Max(z - Width(p.X, MathF.Min(p.Y, 0.80f)) - 0.045f, 0.62f - z), 0.40f - p.Y), 0.07f), 0.09f); // arches swell out over the wheels
            if (PodF != null) d = Min(d, Max(MathF.Min(Poly(p.X, p.Y, PodF), Poly(p.X, p.Y, PodR!)), MathF.Max(z - Width(p.X, 0.6f), PodIn - z), PodRound), PodBlend); else
            if (Crease > 0) d = Max(d, 0.016f - MathF.Abs(p.Y - 0.74f - p.X * 0.012f) - 0.016f * (1 - Sat((z - 0.7f) / 0.1f)) - 0.02f * Sat((MathF.Abs(p.X) - 0.7f) / 0.2f) - (z > 0.7f ? 0 : 1) + (d < -0.014f ? -1 : 0), 0.02f); // crease along the doors
            return Max(d, -MathF.Max(q - Arch + 0.11f, Well - z), 0.04f);
        }
        public float HeadShape(Vector3 p) { float z = MathF.Abs(p.Z) - LampZ, y = p.Y - LampY, t = Nose > 0.15f ? 0.2f : 0, c = MathF.Cos(t), s = MathF.Sin(t); return MathF.Max(Rect(z * c + y * s, y * c - z * s, LampW - y * t * 1.25f, LampH, LampR), 1.6f - p.X); }
        public float TailShape(Vector3 p) => MathF.Max(Rect(TailZ > 0 ? MathF.Abs(p.Z) - TailZ : p.Z, p.Y - TailY, TailW, TailH, 0.03f), p.X + 1.7f);
        public float Inset(Vector3 p, float shape) { float d = Shell(p); return Max(Max(d - 0.010f, shape, 0.02f), -(d + 0.10f), 0.02f); } // lamps are clear lenses on top of the body
        public float CabinShape(Vector3 p) => Max(Poly(p.X, p.Y, Roof), MathF.Abs(p.Z) - (RoofWide - (p.Y - RoofBase) * RoofLean) + 0.10f * Sat((p.X - 0.2f) / 0.8f) * Sat((p.X - 0.2f) / 0.8f), CabinRound);
        public float TrimShape(Vector3 p)
        {
            float z = MathF.Abs(p.Z), w = Width(p.X, 0.6f) + 0.03f, d = Max(Poly(p.X, p.Y, Bumper), z - w, 0.10f); if (Classic) return d; d = Max(d, -MathF.Max(Rect(p.Z, p.Y - 0.345f, 0.50f, 0.075f, 0.05f), 2.20f - p.X), 0.03f); // intake
            d = MathF.Min(d, Max(Max(MathF.Abs(p.X) - 0.86f, MathF.Abs(p.Y - 0.29f) - 0.085f, 0.06f), MathF.Abs(z - Wide + 0.135f) - 0.15f, 0.06f)); d = MathF.Min(d, Max(Poly(p.X, p.Y, diffuser), z - w, 0.08f)); return Max(d, -MathF.Max(Wheels(p.X, p.Y) - Arch + 0.11f, 0.5f - z), 0.03f);
        }
    }
    static readonly Vector2[] low = [new(2.34f, 0.20f), new(2.31f, 0.44f), new(2.19f, 0.565f), new(1.84f, 0.565f), new(1.80f, 0.17f)];
    public static readonly Form[] Forms =
    [
        new() { Side = [new(2.17f, 0.50f), new(2.06f, 0.83f), new(1.98f, 0.865f), new(0.85f, 1.02f), new(-1.45f, 1.06f), new(-2.06f, 1.07f), new(-2.17f, 0.98f), new(-2.10f, 0.50f), new(-1.9f, 0.34f), new(1.95f, 0.36f)], Roof = [new(0.98f, 0.96f), new(-0.10f, 1.455f), new(-0.80f, 1.47f), new(-1.72f, 1.05f), new(-1.6f, 0.86f), new(0.9f, 0.86f)], Bumper = low, Flare = false, Hip = 0.055f }, // low sports coupe
        new()
        {   // upright three-box saloon with a long boot
            Side = [new(2.20f, 0.48f), new(2.19f, 0.90f), new(2.10f, 0.96f), new(0.95f, 1.04f), new(-1.35f, 1.07f), new(-2.13f, 1.05f), new(-2.21f, 0.98f), new(-2.18f, 0.48f), new(-1.95f, 0.33f), new(1.98f, 0.34f)], Roof = [new(1.00f, 0.98f), new(0.38f, 1.53f), new(-0.98f, 1.55f), new(-1.50f, 1.05f), new(-1.4f, 0.88f), new(0.9f, 0.88f)], Bumper = low,
            Round = 0.10f, Lean = 0.05f, Nose = 0.07f, Arch = 0.56f, Flare = false, Hip = 0.045f, RoofWide = 0.865f, RoofLean = 0.34f, LampY = 0.76f, LampZ = 0.64f, LampW = 0.17f, LampH = 0.085f, TailY = 0.84f, TailZ = 0.66f, TailW = 0.17f, TailH = 0.085f, Bump = 0.025f, CabinRound = 0.10f, TurretX = -0.60f, TurretY = 1.655f, TubeY = 1.17f, MineY = 1.085f,
            Win = new(1.00f + 0.98f * 1.127f, 1.127f, -1.50f - 1.05f * 1.04f, 1.04f), Win2 = new(0.865f + 0.34f, 0.34f, 1.10f, 1.465f),
        },
        new()
        {   // heavy old saloon, rebuilt as an armoured car: broad shoulders, swollen arches, soft pressed edges under the steel
            Side = [new(2.12f, 0.46f), new(2.20f, 0.60f), new(2.18f, 0.90f), new(2.06f, 1.005f), new(0.92f, 1.115f), new(-1.35f, 1.15f), new(-2.06f, 1.12f), new(-2.19f, 1.02f), new(-2.17f, 0.46f), new(-1.95f, 0.36f), new(1.95f, 0.36f)], Roof = [new(0.95f, 1.06f), new(0.28f, 1.545f), new(-0.72f, 1.575f), new(-1.48f, 1.13f), new(-1.35f, 0.98f), new(0.84f, 0.98f)], Bumper = [new(2.30f, 0.26f), new(2.31f, 0.52f), new(2.20f, 0.60f), new(1.86f, 0.60f), new(1.82f, 0.21f)],
            Round = 0.145f, Wide = 1.0f, Lean = 0.085f, Nose = 0.13f, Arch = 0.665f, Flare = false, Hip = 0.065f, WheelY = 0.50f, WheelSize = 1.19f, RoofWide = 0.875f, RoofLean = 0.40f, RoofBase = 1.12f, LampY = 0.815f, LampZ = 0.70f, LampW = 0.135f, LampH = 0.072f, LampR = 0.05f, TailY = 0.86f, TailZ = 0.70f, TailW = 0.15f, TailH = 0.055f, Bump = 0, CabinRound = 0.11f, TurretX = -0.22f, TurretY = 1.675f, TubeY = 1.33f, TubeZ = 1.06f, MineX = -1.78f, MineY = 1.165f,
            Win = new(0.95f + 1.06f * 1.381f, 1.381f, -1.48f - 1.13f * 1.708f, 1.708f), Win2 = new(0.875f + 0.40f * 1.12f, 0.40f, 1.19f, 1.46f),
        },
        new()
        {   // late-sixties muscle coupe: upright nose, long flat bonnet with sharp edges, short cabin with a fastback, wide hips
            Side = [new(2.20f, 0.44f), new(2.26f, 0.60f), new(2.27f, 0.865f), new(2.21f, 0.90f), new(0.50f, 0.955f), new(-0.55f, 0.95f), new(-1.20f, 1.00f), new(-2.16f, 0.985f), new(-2.25f, 0.93f), new(-2.20f, 0.44f), new(-1.95f, 0.31f), new(1.97f, 0.31f)], Roof = [new(0.44f, 0.92f), new(-0.16f, 1.285f), new(-0.92f, 1.30f), new(-1.74f, 0.985f), new(-1.6f, 0.80f), new(0.38f, 0.80f)], Bumper = [new(2.25f, 0.25f), new(2.25f, 0.42f), new(1.90f, 0.42f), new(1.86f, 0.22f)],
            Round = 0.045f, Wide = 0.91f, Lean = 0.035f, Nose = 0.012f, Hip = 0.065f, Arch = 0.60f, Flare = false, RoofWide = 0.80f, RoofLean = 0.34f, RoofBase = 0.95f, LampY = 0.735f, LampZ = 0.745f, LampW = 0.088f, LampH = 0.088f, LampR = 0.086f, TailY = 0.80f, TailZ = 0.52f, TailW = 0.30f, TailH = 0.055f, Bump = 0, CabinRound = 0.045f, TurretX = -0.55f, TurretY = 1.405f, TubeY = 1.07f, MineX = -1.95f, MineY = 1.03f,
            Win = new(0.44f + 0.92f * 1.644f, 1.644f, -1.74f - 0.985f * 2.603f, 2.603f), Win2 = new(0.80f + 0.34f * 0.95f, 0.34f, 1.0f, 1.235f), PipeX = -0.98f, PipeY = 0.30f, PipeZ = 1.12f, EyeX = 0.10f, EyeY = 1.55f,
        },
        new()
        {   // early sixties grand tourer: round wings with the lamps in their tips, a lower bonnet between them, a slim low cabin that runs into the tail
            Side = [new(2.10f, 0.41f), new(2.20f, 0.52f), new(2.20f, 0.68f), new(2.11f, 0.765f), new(1.70f, 0.835f), new(0.60f, 0.925f), new(-1.00f, 0.945f), new(-1.90f, 0.92f), new(-2.15f, 0.865f), new(-2.20f, 0.72f), new(-2.12f, 0.43f), new(-1.95f, 0.35f), new(1.95f, 0.35f)], Roof = [new(0.55f, 0.91f), new(0.08f, 1.28f), new(-0.25f, 1.355f), new(-0.80f, 1.345f), new(-1.75f, 0.93f), new(-1.6f, 0.78f), new(0.48f, 0.78f)], Bumper = [new(2.08f, 0.31f), new(2.10f, 0.41f), new(1.88f, 0.41f), new(1.84f, 0.29f)],
            PodF = [new(2.10f, 0.46f), new(2.15f, 0.60f), new(2.14f, 0.80f), new(2.02f, 0.895f), new(1.60f, 0.950f), new(1.00f, 0.960f), new(0.30f, 0.930f), new(0.20f, 0.50f)], PodR = [new(-0.60f, 0.50f), new(-0.75f, 0.90f), new(-1.35f, 0.965f), new(-1.95f, 0.945f), new(-2.17f, 0.90f), new(-2.19f, 0.72f), new(-2.12f, 0.46f)], PodIn = 0.48f, PodRound = 0.20f, PodBlend = 0.13f,
            Round = 0.13f, Wide = 0.865f, Lean = 0.13f, Nose = 0.145f, Arch = 0.535f, WheelY = 0.385f, WheelSize = 0.917f, Flare = false, Classic = true, RoofWide = 0.715f, RoofLean = 0.36f, RoofBase = 0.93f, LampY = 0.705f, LampZ = 0.625f, LampW = 0.110f, LampH = 0.110f, LampR = 0.106f, TailY = 0.74f, TailZ = 0.64f, TailW = 0.05f, TailH = 0.085f, Bump = 0.02f, CabinRound = 0.12f, TurretX = -0.45f, TurretY = 1.455f, TubeY = 1.05f, TubeZ = 1.00f, MineY = 0.95f,
            Win = new(0.55f + 0.91f * 1.27f, 1.27f, -1.75f - 0.93f * 2.289f, 2.289f), Win2 = new(0.715f + 0.36f * 0.93f, 0.36f, 0.975f, 1.275f), EyeX = 0.20f, EyeY = 1.43f,
        },
        new()
        {   // endurance prototype: a flat floor, four wheel pods that stand free of a narrow canopy, and a long tail
            Side = [new(2.26f, 0.22f), new(2.27f, 0.33f), new(1.95f, 0.50f), new(0.90f, 0.62f), new(-0.60f, 0.70f), new(-2.05f, 0.76f), new(-2.25f, 0.74f), new(-2.20f, 0.34f), new(-2.00f, 0.24f), new(2.05f, 0.19f)], Roof = [new(0.86f, 0.58f), new(0.50f, 0.86f), new(0.12f, 1.10f), new(-0.18f, 1.17f), new(-0.55f, 1.16f), new(-2.00f, 0.78f), new(-1.8f, 0.55f), new(0.8f, 0.48f)], Bumper = [new(2.20f, 0.17f), new(2.22f, 0.24f), new(1.90f, 0.24f), new(1.88f, 0.16f)],
            PodF = [new(2.22f, 0.26f), new(2.21f, 0.50f), new(2.02f, 0.72f), new(1.66f, 0.90f), new(1.34f, 0.945f), new(0.98f, 0.89f), new(0.52f, 0.62f), new(0.40f, 0.30f)], PodR = [new(-0.55f, 0.30f), new(-0.62f, 0.64f), new(-0.98f, 0.88f), new(-1.34f, 0.965f), new(-1.80f, 0.945f), new(-2.27f, 0.88f), new(-2.27f, 0.42f)],
            Round = 0.05f, Wide = 0.975f, Lean = 0.01f, Nose = 0.05f, Waist = 0.17f, Arch = 0.565f, Flare = false, Classic = true, Well = 0.685f, RoofWide = 0.55f, RoofLean = 0.40f, RoofBase = 0.66f, LampY = 0.60f, LampZ = 0.80f, LampW = 0.075f, LampH = 0.055f, TailY = 0.79f, TailZ = 0.80f, TailW = 0.10f, TailH = 0.022f, Bump = 0, CabinRound = 0.10f, TurretX = -0.36f, TurretY = 1.275f, TubeY = 1.05f, TubeZ = 1.09f, MineY = 0.8f,
            Win = new(0.86f + 0.58f * 1.40f, 1.40f, -2.00f - 0.78f * 3.816f, 3.816f), Win2 = new(0.55f + 0.40f * 0.66f, 0.40f, 0.755f, 1.09f), EyeX = 0.10f, EyeY = 1.24f,
        },
        new()
        {   // motorcycle: its shapes are in Bike.cs, these are only the outline of bike and rider and where things sit
            Bike = true, Side = [new(1.13f, 0.86f), new(0.86f, 1.10f), new(-0.60f, 1.10f), new(-1.15f, 1.18f), new(-1.10f, 0.40f), new(1.10f, 0.40f)], Roof = [new(0.52f, 1.10f), new(0.42f, 1.55f), new(0.10f, 1.45f), new(-0.45f, 1.18f), new(-0.40f, 1.00f), new(0.45f, 1.00f)], Bumper = low,
            Wide = 0.30f, TurretX = -0.96f, TurretY = 1.50f, TubeY = 0.97f, TubeZ = 0.33f, MineX = -1.0f, MineY = 1.0f, PipeX = -1.02f, PipeY = 0.71f, PipeZ = 0.21f, EyeX = 0.44f, EyeY = 1.47f,
        },
        new()
        {   // city cab: a full-size saloon of the nineties, round in plan, with its bumpers in the body colour, a wide slanted windscreen and a real boot
            Side = [new(2.26f, 0.35f), new(2.33f, 0.45f), new(2.31f, 0.575f), new(2.205f, 0.625f), new(2.17f, 0.80f), new(2.03f, 0.885f), new(0.98f, 0.995f), new(-1.45f, 1.035f), new(-2.14f, 1.00f), new(-2.26f, 0.90f), new(-2.27f, 0.66f), new(-2.33f, 0.59f), new(-2.31f, 0.42f), new(-2.05f, 0.31f), new(2.05f, 0.30f)], Roof = [new(1.02f, 0.98f), new(0.24f, 1.40f), new(0.02f, 1.46f), new(-0.62f, 1.47f), new(-0.90f, 1.42f), new(-1.55f, 1.02f), new(-1.42f, 0.86f), new(0.92f, 0.86f)], Bumper = [new(2.16f, 0.29f), new(2.18f, 0.34f), new(1.92f, 0.36f), new(1.88f, 0.27f)],
            Round = 0.12f, Lean = 0.085f, Nose = 0.15f, Hip = 0.045f, Arch = 0.53f, WheelY = 0.39f, WheelSize = 0.93f, Flare = false, Classic = true, Crease = 0, RoofWide = 0.80f, RoofLean = 0.42f, LampY = 0.717f, LampZ = 0.645f, LampW = 0.215f, LampH = 0.070f, TailY = 0.80f, TailZ = 0.62f, TailW = 0.21f, TailH = 0.075f, Bump = 0.02f, CabinRound = 0.13f, TurretX = -0.45f, TurretY = 1.84f, TubeY = 1.10f, MineY = 1.03f, Grid = 0.030f,
            Win = new(1.02f + 0.98f * 1.857f, 1.857f, -1.55f - 1.02f * 1.625f, 1.625f), Win2 = new(0.80f + 0.42f, 0.42f, 1.055f, 1.385f),
        },
        new()
        {   // ambulance: the front of a van with its chassis. The box behind it is a separate thing with straight edges, in Items.cs
            Side = [new(2.19f, 0.46f), new(2.23f, 0.62f), new(2.20f, 0.97f), new(2.08f, 1.06f), new(1.46f, 1.17f), new(0.36f, 1.21f), new(0.36f, 0.97f), new(-2.24f, 0.97f), new(-2.24f, 0.46f), new(-2.06f, 0.34f), new(1.95f, 0.34f)], Roof = [new(1.52f, 1.12f), new(0.88f, 1.70f), new(0.68f, 1.79f), new(0.24f, 1.81f), new(0.24f, 0.95f), new(1.38f, 0.95f)], Bumper = [new(2.10f, 0.26f), new(2.14f, 0.36f), new(1.92f, 0.38f), new(1.86f, 0.25f)], Tall = 2.35f,
            Round = 0.065f, Wide = 0.955f, Lean = 0.02f, Nose = 0.06f, Arch = 0.56f, WheelY = 0.43f, WheelSize = 1.04f, Flare = false, Classic = true, Crease = 0, RoofWide = 0.89f, RoofLean = 0.14f, LampY = 0.845f, LampZ = 0.685f, LampW = 0.165f, LampH = 0.095f, TailY = 0.72f, TailZ = 0.80f, TailW = 0.085f, TailH = 0.13f, Bump = 0, CabinRound = 0.08f, TurretX = -0.85f, TurretY = 2.335f, TubeY = 1.24f, TubeZ = 1.17f, MineY = 1.20f, EyeX = 0.95f, EyeY = 1.58f, Grid = 0.030f,
            Win = new(1.52f + 1.12f * 1.103f, 1.103f, 0.28f, 0), Win2 = new(0.89f + 0.14f, 0.14f, 1.25f, 1.675f),
        },
    ];
    static float TyreShape(Vector3 p) { float r = MathF.Sqrt(p.X * p.X + p.Y * p.Y); return Max(Rect(r - 0.35f, p.Z, 0.07f, 0.155f, 0.05f), 0.284f - r, 0.02f); }
    static float RimShape(Vector3 p)
    {
        float r = MathF.Sqrt(p.X * p.X + p.Y * p.Y), z = MathF.Abs(p.Z), a = MathF.Atan2(p.Y, p.X), sp = MathF.PI * 2 / 5; a = MathF.Abs(a - sp * MathF.Round(a / sp)); float lip = Rect(r - 0.275f, p.Z, 0.02f, 0.145f, 0.015f);
        float face = z - 0.115f + 0.05f * Sat(1 - r / 0.28f), spoke = MathF.Max(MathF.Max(r * MathF.Sin(a) - 0.042f - r * 0.03f, MathF.Abs(face) - 0.022f), r - 0.28f), hub = Max(r - 0.065f, z - 0.10f, 0.02f); return Min(MathF.Min(lip, MathF.Max(r - 0.27f, z - 0.03f)), Min(spoke, hub, 0.03f), 0.015f);
    }

    /// <summary>Surface nets: one vertex per boundary cell, normals taken from the shape itself.</summary>
    static (Vector3[] v, Vector3[] n, ushort[] i) Net(Shape f, Vector3 lo, Vector3 hi, float s)
    {
        int nx = (int)((hi.X - lo.X) / s) + 2, ny = (int)((hi.Y - lo.Y) / s) + 2, nz = (int)((hi.Z - lo.Z) / s) + 2; var g = new float[nx * ny * nz]; int I(int x, int y, int z) => x + nx * (y + ny * z); Vector3 At(int x, int y, int z) => lo + new Vector3(x, y, z) * s;
        Parallel.For(0, nz, z => { for (int y = 0; y < ny; y++) for (int x = 0; x < nx; x++) g[I(x, y, z)] = f(At(x, y, z)); });
        var id = new int[g.Length]; Array.Fill(id, -1); var vs = new List<Vector3>(); int[] ea = [0, 2, 4, 6, 0, 1, 4, 5, 0, 1, 2, 3], eb = [1, 3, 5, 7, 2, 3, 6, 7, 4, 5, 6, 7];
        for (int z = 0; z < nz - 1; z++) for (int y = 0; y < ny - 1; y++) for (int x = 0; x < nx - 1; x++)
        {
            Vector3 sum = default; int c = 0; for (int e = 0; e < 12; e++)
            { int a = ea[e], b = eb[e]; float va = g[I(x + (a & 1), y + (a >> 1 & 1), z + (a >> 2))], vb = g[I(x + (b & 1), y + (b >> 1 & 1), z + (b >> 2))]; if (va < 0 == vb < 0) continue; sum += Vector3.Lerp(At(x + (a & 1), y + (a >> 1 & 1), z + (a >> 2)), At(x + (b & 1), y + (b >> 1 & 1), z + (b >> 2)), va / (va - vb)); c++; }
            if (c > 0) { id[I(x, y, z)] = vs.Count; vs.Add(sum / c); }
        }
        Vector3 Grad(Vector3 p, float e = 0.007f) { var d = new Vector3(f(p + new Vector3(e, 0, 0)) - f(p - new Vector3(e, 0, 0)), f(p + new Vector3(0, e, 0)) - f(p - new Vector3(0, e, 0)), f(p + new Vector3(0, 0, e)) - f(p - new Vector3(0, 0, e))); return d.LengthSquared() > 1e-12f ? Vector3.Normalize(d) : Vector3.UnitY; }
        var v = vs.ToArray(); var n = new Vector3[v.Length]; Parallel.For(0, v.Length, q => { var p = v[q]; n[q] = Grad(p, s * 0.7f); }); // shading normals look a little wider than the crease, so edges catch the light as one smooth line
        var idx = new List<ushort>(); void Quad(int a, int b, int c, int d, bool flip) { if (a < 0 || b < 0 || c < 0 || d < 0) return; if (flip) (b, d) = (d, b); bool ac = Vector3.Dot(n[a], n[c]) >= Vector3.Dot(n[b], n[d]); foreach (int q in ac ? new[] { a, b, c, a, c, d } : new[] { a, b, d, b, c, d }) idx.Add((ushort)q); }
        for (int z = 1; z < nz - 1; z++) for (int y = 1; y < ny - 1; y++) for (int x = 1; x < nx - 1; x++)
        {
            bool o = g[I(x, y, z)] < 0; if (o != g[I(x + 1, y, z)] < 0) Quad(id[I(x, y - 1, z - 1)], id[I(x, y, z - 1)], id[I(x, y, z)], id[I(x, y - 1, z)], !o);
            if (o != g[I(x, y + 1, z)] < 0) Quad(id[I(x - 1, y, z - 1)], id[I(x - 1, y, z)], id[I(x, y, z)], id[I(x, y, z - 1)], !o); if (o != g[I(x, y, z + 1)] < 0) Quad(id[I(x - 1, y - 1, z)], id[I(x, y - 1, z)], id[I(x, y, z)], id[I(x - 1, y, z)], !o);
        }
        if (v.Length > 65000) throw new InvalidOperationException("mesh too fine"); return (v, n, idx.ToArray());
    }
    static Mesh Upload((Vector3[] v, Vector3[] n, ushort[] i) d)
    {
        var m = new Mesh(d.v.Length, d.i.Length / 3); m.AllocVertices(); m.AllocNormals(); m.AllocColors(); m.AllocIndices();
        for (int k = 0; k < d.v.Length; k++) { m.Vertices[k * 3] = d.v[k].X; m.Vertices[k * 3 + 1] = d.v[k].Y; m.Vertices[k * 3 + 2] = d.v[k].Z; m.Normals[k * 3] = d.n[k].X; m.Normals[k * 3 + 1] = d.n[k].Y; m.Normals[k * 3 + 2] = d.n[k].Z; for (int c = 0; c < 4; c++) m.Colors[k * 4 + c] = 255; }
        for (int k = 0; k < d.i.Length; k++) m.Indices[k] = d.i[k]; UploadMesh(ref m, false); return m;
    }
    public readonly int Triangles;
    public CarModel()
    {
        Vector3 lo = new(-2.45f, 0.1f, -1.2f), hi = new(2.45f, 1.85f, 1.2f); var parts = new List<Func<(Vector3[], Vector3[], ushort[] i)>>
        {
            () => Net(TyreShape, new(-0.5f, -0.5f, -0.25f), new(0.5f, 0.5f, 0.25f), 0.026f), () => Net(RimShape, new(-0.35f, -0.35f, -0.2f), new(0.35f, 0.35f, 0.2f), 0.014f),
            () => Net(p => { var q = Vector3.Abs(p) - new Vector3(0.38f); return Vector3.Max(q, default).Length() + MathF.Min(MathF.Max(q.X, MathF.Max(q.Y, q.Z)), 0) - 0.12f; }, new(-0.6f), new(0.6f), 0.06f),
        };
        foreach (var f in Forms) if (f.Bike) parts.AddRange([() => Net(Bike.Body, new(-1.3f, 0.12f, -0.4f), new(1.35f, 1.3f, 0.4f), 0.0175f), () => Net(Bike.Screen, new(0.5f, 0.95f, -0.25f), new(1.1f, 1.35f, 0.25f), 0.014f), () => Net(Bike.Frame, new(-1.3f, 0.2f, -0.55f), new(1.05f, 1.25f, 0.55f), 0.0165f), () => Net(Bike.Lamp, new(0.7f, 0.75f, -0.25f), new(1.25f, 1.05f, 0.25f), 0.010f), () => Net(Bike.Rear, new(-1.3f, 1.0f, -0.15f), new(-0.95f, 1.3f, 0.15f), 0.010f)]); else parts.AddRange([() => Net(f.Shell, lo, hi, f.Grid > 0 ? f.Grid : 0.030f), () => Net(f.CabinShape, lo, hi with { Y = f.Tall }, f.Grid > 0 ? f.Grid : 0.032f), () => Net(f.TrimShape, lo, hi, 0.032f), () => Net(p => f.Inset(p, f.HeadShape(p)), new(1.5f, 0.4f, -1.1f), new(2.4f, 1.1f, 1.1f), 0.02f), () => Net(p => f.Inset(p, f.TailShape(p)), new(-2.4f, 0.6f, -1.1f), new(-1.6f, 1.2f, 1.1f), 0.022f)]); parts.AddRange([() => Net(Bike.Metal, new(-1.1f, 0.15f, -0.35f), new(1.15f, 1.1f, 0.35f), 0.014f), () => Net(Bike.Rider, new(-0.7f, 0.4f, -0.55f), new(0.65f, 1.6f, 0.55f), 0.0135f), () => Net(Bike.Helmet, new(0.05f, 1.2f, -0.25f), new(0.65f, 1.7f, 0.25f), 0.0095f)]);
        var done = new (Vector3[], Vector3[], ushort[] i)[parts.Count]; Parallel.For(0, parts.Count, k => done[k] = parts[k]()); var m = done.Select(Upload).ToArray(); (Tyre, Rim, Soft) = (m[0], m[1], m[2]); (Metal, Rider, Helmet) = (m[^3], m[^2], m[^1]); Mesh[] Each(int k) => Forms.Select((_, i) => m[3 + i * 5 + k]).ToArray(); (Body, Cabin, Trim, Lights, Tails) = (Each(0), Each(1), Each(2), Each(3), Each(4)); Triangles = done.Take(2).Sum(d => d.i.Length / 3) * 4 + done.Skip(3).Take(5).Sum(d => d.i.Length / 3);
    }
}
