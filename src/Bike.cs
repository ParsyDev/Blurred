using System.Numerics;
namespace Blurred;

/// <summary>The motorcycle and its rider, built from the same kind of smooth shapes as the cars. x is forward, y up, z right, in metres.</summary>
public sealed unsafe partial class CarModel
{
    public static class Bike
    {
        public const float AxleX = 0.87f, AxleY = 0.385f, Wheel = 0.92f;
        /// <summary>Middle of the helmet. The shader paints the visor around it.</summary>
        public static readonly Vector3 Head = new(0.34f, 1.425f, 0);

        /// <summary>A limb: thick at one end, thinner at the other, round all the way.</summary>
        static float Limb(Vector3 p, Vector3 a, Vector3 b, float ra, float rb) { var d = b - a; float t = Sat(Vector3.Dot(p - a, d) / d.LengthSquared()); return Vector3.Distance(p, a + d * t) - (ra + (rb - ra) * t); }
        static float Egg(Vector3 p, Vector3 c, Vector3 r) { p -= c; float a = (p / r).Length(), b = (p / (r * r)).Length(); return b < 1e-4f ? -r.Y : a * (a - 1) / b; }
        static float Block(Vector3 p, Vector3 c, Vector3 h, float r) { var q = Vector3.Abs(p - c) - h + new Vector3(r); return Vector3.Max(q, default).Length() + MathF.Min(MathF.Max(q.X, MathF.Max(q.Y, q.Z)), 0) - r; }
        static Vector3 Half(Vector3 p) => p with { Z = MathF.Abs(p.Z) };

        static readonly Vector2[] cowl = [new(1.13f, 0.855f), new(1.09f, 0.945f), new(0.86f, 1.085f), new(0.52f, 1.085f), new(0.22f, 0.95f), new(0.02f, 0.66f), new(-0.30f, 0.40f), new(-0.34f, 0.27f), new(0.05f, 0.215f), new(0.36f, 0.25f), new(0.43f, 0.50f), new(0.50f, 0.72f), new(0.78f, 0.815f)];
        static readonly Vector2[] tail = [new(-0.22f, 0.93f), new(-0.55f, 0.985f), new(-0.72f, 1.09f), new(-1.13f, 1.185f), new(-1.17f, 1.135f), new(-0.86f, 0.97f), new(-0.58f, 0.83f), new(-0.26f, 0.79f)];

        /// <summary>Everything that is painted: fairing, tank, tail and the front mudguard.</summary>
        public static float Body(Vector3 p)
        {
            var q = Half(p); float nose = Sat((p.X - 0.42f) / 0.72f), wide = (0.262f - 0.185f * nose * nose) * (1 - 0.34f * Sat((0.52f - p.Y) / 0.28f));
            float front = Max(Poly(p.X, p.Y, cowl), q.Z - wide, 0.075f);
            front = Max(front, -Limb(q, new(0.40f, 0.86f, 0.285f), new(0.10f, 0.56f, 0.285f), 0.030f, 0.058f), 0.02f); // air outlet on the side
            front = Max(front, -Limb(q, new(0.30f, 0.50f, 0.245f), new(0.02f, 0.36f, 0.225f), 0.022f, 0.036f), 0.02f);
            float tank = Min(Egg(p, new(0.13f, 0.985f, 0), new(0.37f, 0.185f, 0.215f)), Egg(p, new(-0.14f, 0.92f, 0), new(0.22f, 0.13f, 0.14f)), 0.08f);
            float back = Max(Poly(p.X, p.Y, tail), q.Z - (0.165f - 0.085f * Sat((-0.55f - p.X) / 0.6f)), 0.05f);
            float r = MathF.Sqrt((p.X - AxleX) * (p.X - AxleX) + (p.Y - AxleY) * (p.Y - AxleY)), guard = MathF.Max(Max(MathF.Abs(r - 0.437f) - 0.014f, q.Z - 0.105f + 0.25f * MathF.Max(0, r - 0.43f), 0.02f), MathF.Max(AxleY + 0.10f - p.Y, p.X - AxleX - 0.24f));
            return MathF.Min(Min(Min(front, tank, 0.05f), back, 0.04f), guard);
        }
        public static float Screen(Vector3 p) => Max(Egg(p, new(0.50f, 1.00f, 0), new(0.52f, 0.275f, 0.185f)), MathF.Max(1.03f - p.Y, 0.60f - p.X), 0.02f);
        /// <summary>Frame, engine, seat, handlebars and the dark plastic.</summary>
        public static float Frame(Vector3 p)
        {
            var q = Half(p); float d = Min(Block(p, new(-0.02f, 0.50f, 0), new(0.27f, 0.19f, 0.185f), 0.05f), Cover(q, 0.10f, 0.42f, 0.108f, 0.232f), 0.012f); d = Min(d, Cover(q, 0.10f, 0.42f, 0.064f, 0.246f), 0.006f); d = Min(d, Cover(q, -0.13f, 0.47f, 0.075f, 0.222f), 0.012f);
            d = MathF.Min(d, Limb(q, new(-0.22f, 0.50f, 0.13f), new(-AxleX, AxleY, 0.135f), 0.062f, 0.040f)); // swing arm
            d = MathF.Min(d, Limb(q, new(-AxleX, AxleY, 0), new(-AxleX, AxleY, 0.155f), 0.045f, 0.045f)); d = MathF.Min(d, Limb(q, new(AxleX, AxleY, 0), new(AxleX, AxleY, 0.15f), 0.040f, 0.040f));
            d = MathF.Min(d, Limb(q, new(-0.20f, 0.74f, 0.10f), new(-0.72f, 0.99f, 0.07f), 0.035f, 0.030f)); // subframe
            d = MathF.Min(d, Max(Poly(p.X, p.Y, seat), q.Z - 0.135f, 0.05f));
            d = MathF.Min(d, Limb(q, new(0.55f, 1.015f, 0.10f), new(0.455f, 0.985f, 0.44f), 0.026f, 0.030f)); // bars
            d = MathF.Min(d, Limb(q, new(-0.20f, 0.535f, 0.17f), new(-0.27f, 0.515f, 0.31f), 0.022f, 0.020f)); // foot pegs
            float r = MathF.Sqrt((p.X + AxleX) * (p.X + AxleX) + (p.Y - AxleY) * (p.Y - AxleY)); d = MathF.Min(d, MathF.Max(MathF.Max(MathF.Abs(r - 0.432f) - 0.016f, q.Z - 0.10f), MathF.Max(AxleY + 0.16f - p.Y, -AxleX - 0.10f - p.X)));
            return MathF.Min(d, Limb(q, new(0.80f, 1.02f, 0.14f), new(0.74f, 1.10f, 0.31f), 0.013f, 0.012f) is var arm ? MathF.Min(arm, Egg(q, new(0.73f, 1.115f, 0.355f), new(0.030f, 0.038f, 0.075f))) : 0); // mirrors
        }
        /// <summary>A flat round engine cover with a soft edge.</summary>
        static float Cover(Vector3 q, float x, float y, float r, float z) => Max(MathF.Sqrt((q.X - x) * (q.X - x) + (q.Y - y) * (q.Y - y)) - r, q.Z - z, 0.018f);
        static readonly Vector2[] seat = [new(-0.12f, 1.00f), new(-0.52f, 1.02f), new(-0.66f, 1.075f), new(-0.70f, 1.02f), new(-0.50f, 0.92f), new(-0.14f, 0.90f)];
        /// <summary>Bare metal: fork, exhausts, brake discs.</summary>
        public static float Metal(Vector3 p)
        {
            var q = Half(p); float d = Limb(q, new(AxleX, AxleY, 0.125f), new(0.66f, 0.96f, 0.115f), 0.036f, 0.030f);
            d = MathF.Min(d, Limb(q, new(-0.18f, 0.33f, 0.13f), new(-0.46f, 0.44f, 0.20f), 0.036f, 0.040f)); float can = Limb(q, new(-0.46f, 0.44f, 0.205f), new(-0.98f, 0.70f, 0.215f), 0.062f, 0.070f);
            d = Min(d, Max(can, -Limb(q, new(-0.94f, 0.68f, 0.215f), new(-1.20f, 0.81f, 0.215f), 0.046f, 0.046f), 0.012f), 0.03f);
            foreach (float x in new[] { AxleX, -AxleX }) { float r = MathF.Sqrt((p.X - x) * (p.X - x) + (p.Y - AxleY) * (p.Y - AxleY)); d = MathF.Min(d, MathF.Max(MathF.Abs(r - 0.145f) - 0.045f, MathF.Abs(q.Z - 0.098f) - 0.012f)); }
            return d;
        }
        /// <summary>The rider, lying flat over the tank: one body in a leather suit with armour on shoulders, elbows and knees.</summary>
        public static float Rider(Vector3 p)
        {
            var q = Half(p); Vector3 hip = new(-0.40f, 1.075f, 0), chest = new(0.10f, 1.275f, 0);
            float torso = Min(Limb(q, hip with { Z = 0.065f }, new(-0.26f, 1.180f, 0.052f), 0.136f, 0.128f), Limb(q, new(-0.26f, 1.180f, 0.052f), new(-0.08f, 1.262f, 0.070f), 0.128f, 0.134f), 0.06f); torso = Min(torso, Limb(q, new(-0.08f, 1.262f, 0.070f), chest with { Z = 0.095f }, 0.134f, 0.136f), 0.06f);
            torso = Min(torso, Limb(q, new(0.13f, 1.285f, 0.12f), new(0.135f, 1.270f, 0.205f), 0.098f, 0.086f), 0.07f); // shoulders
            torso = Min(torso, Limb(p, new(-0.20f, 1.290f, 0), new(0.13f, 1.410f, 0), 0.050f, 0.066f), 0.09f); // the hump behind the neck
            torso = Min(torso, Limb(p, new(0.14f, 1.32f, 0), new(0.27f, 1.37f, 0), 0.082f, 0.072f), 0.05f);
            Vector3 sh = new(0.14f, 1.262f, 0.225f), el = new(0.155f, 1.045f, 0.385f), wr = new(0.395f, 1.005f, 0.375f);
            float arm = Min(Limb(q, sh, el, 0.080f, 0.058f), Limb(q, el, wr, 0.060f, 0.041f), 0.035f); arm = Min(arm, Egg(q, new(0.125f, 1.030f, 0.405f), new(0.050f, 0.052f, 0.040f)), 0.02f); // elbow slider
            float hand = Min(Limb(q, new(0.450f, 1.015f, 0.335f), new(0.440f, 1.010f, 0.410f), 0.046f, 0.044f), Limb(q, wr, new(0.440f, 1.015f, 0.372f), 0.047f, 0.046f), 0.02f);
            for (int k = 0; k < 4; k++) hand = Min(hand, Limb(q, new(0.478f, 1.030f, 0.325f + k * 0.029f), new(0.500f, 0.985f, 0.325f + k * 0.029f), 0.0175f, 0.0155f), 0.012f); // fingers round the grip
            Vector3 hp = new(-0.37f, 1.025f, 0.120f), kn = new(0.075f, 0.865f, 0.300f), an = new(-0.330f, 0.600f, 0.245f);
            float leg = Min(Limb(q, hp, kn, 0.120f, 0.078f), Limb(q, kn, an, 0.077f, 0.050f), 0.045f); leg = Min(leg, Limb(q, new(-0.06f, 0.800f, 0.290f), new(-0.17f, 0.720f, 0.272f), 0.062f, 0.058f), 0.05f); // calf
            leg = Min(leg, Egg(q, new(0.110f, 0.870f, 0.335f), new(0.055f, 0.070f, 0.042f)), 0.022f); // knee slider
            float boot = Min(Limb(q, new(-0.285f, 0.650f, 0.250f), new(-0.345f, 0.545f, 0.246f), 0.062f, 0.054f), Limb(q, new(-0.335f, 0.530f, 0.246f), new(-0.120f, 0.505f, 0.262f), 0.046f, 0.036f), 0.045f); boot = Max(boot, 0.472f - p.Y, 0.012f);
            return MathF.Min(Min(Min(torso, arm, 0.045f), leg, 0.055f), MathF.Min(Min(hand, arm, 0.008f), Min(boot, leg, 0.010f)));
        }
        /// <summary>A full-face helmet with a chin guard, an edge round the visor and a small spoiler.</summary>
        public static float Helmet(Vector3 p)
        {
            p -= Head; var q = Half(p); float d = Min(Egg(p, new(-0.012f, 0.015f, 0), new(0.172f, 0.158f, 0.138f)), Egg(p, new(0.070f, -0.070f, 0), new(0.122f, 0.078f, 0.102f)), 0.06f);
            d = Min(d, Limb(q, new(-0.11f, 0.075f, 0.030f), new(-0.205f, 0.060f, 0.030f), 0.052f, 0.016f), 0.05f); float visor = Look(p); d += 0.007f * Sat(visor / 0.012f); // the visor lies a little deeper than the shell
            d = Max(d, -Limb(q, new(0.19f, -0.085f, 0.022f), new(0.19f, -0.085f, 0.052f), 0.018f, 0.014f), 0.008f); return Max(d, -0.135f - p.Y, 0.02f);
        }
        /// <summary>Above zero inside the visor opening. The shader uses the same curve.</summary>
        static float Look(Vector3 p) => MathF.Min(0.050f - MathF.Abs(p.Y - 0.022f + 0.10f * (0.15f - p.X)), p.X - 0.012f);
        public static float Lamp(Vector3 p) { var q = Half(p); float s = MathF.Max(MathF.Max(MathF.Abs(p.Y - 0.900f - (q.Z - 0.07f) * 0.55f) - 0.022f, MathF.Abs(q.Z - 0.085f) - 0.052f), 0.80f - p.X); return Max(Max(Body(p) - 0.008f, s, 0.012f), -(Body(p) + 0.05f), 0.01f); }
        public static float Rear(Vector3 p) { float s = MathF.Max(MathF.Max(MathF.Abs(p.Y - 1.140f) - 0.022f, MathF.Abs(p.Z) - 0.070f), p.X + 1.06f); return Max(Max(Body(p) - 0.010f, s, 0.012f), -(Body(p) + 0.05f), 0.01f); }
    }
}
