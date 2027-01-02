using System.Numerics;
using System.Text.Json;
namespace Blurred;

/// <summary>A whole map: a closed spline through Points (the first one is the start line) with a height for each, item rows, placed objects and the look of the world.</summary>
public sealed class TrackDef
{
    public string Name = "My map"; public float Half = 9; public List<Vector2> Points = new(), Rows = new(); public List<float> Heights = new(); /* for the stretch after each point: 1 wall on the left, 2 on the right, 3 both, +4 it curls over to a ceiling and stops in mid-air, +8 it goes up twice as high, +16 the road runs indoors, 32 a round tunnel that can be driven all the way around */ public List<byte> Walls = new(); public List<Prop> Props = new(); public int Theme; public bool Scenery = true;
    public const int MaxPoints = 64, MaxRows = 10, MaxProps = 80, Themes = 5; public const float Bound = 700, MaxHeight = 160, MinHeight = -24; public float Lowest => Theme == 4 ? MinHeight : 0; // only the city has something below the ground
    public TrackDef Clone() => new() { Name = Name, Half = Half, Points = [.. Points], Rows = [.. Rows], Heights = [.. Heights], Walls = [.. Walls], Props = [.. Props], Theme = Theme, Scenery = Scenery };
    public float Height(int i) => (uint)i < (uint)Heights.Count ? Heights[i] : 0;
    /// <summary>Makes sure every point has a height, also in files saved by older versions.</summary>
    public TrackDef Fix() { Heights ??= new(); Props ??= new(); Walls ??= new(); while (Walls.Count < Points.Count) Walls.Add(0); if (Walls.Count > Points.Count) Walls.RemoveRange(Points.Count, Walls.Count - Points.Count); for (int i = 0; i < Walls.Count; i++) Walls[i] &= 63; while (Heights.Count < Points.Count) Heights.Add(0); if (Heights.Count > Points.Count) Heights.RemoveRange(Points.Count, Heights.Count - Points.Count); return this; }
    public void Write(BinaryWriter w)
    {
        w.Write(Name); w.Write((byte)MathF.Round(Half * 10)); w.Write((byte)Points.Count); w.Write((byte)Rows.Count); w.Write((byte)Props.Count); w.Write((byte)(Theme | (Scenery ? 128 : 0)));
        foreach (var p in Points.Concat(Rows)) { w.Write((short)MathF.Round(p.X * 10)); w.Write((short)MathF.Round(p.Y * 10)); } for (int i = 0; i < Points.Count; i++) w.Write((short)MathF.Round(Math.Clamp(Height(i), MinHeight, MaxHeight) * 10)); for (int i = 0; i < Points.Count; i++) w.Write(i < Walls.Count ? Walls[i] : (byte)0);
        foreach (var p in Props) { w.Write((byte)p.Kind); w.Write((short)MathF.Round(p.Pos.X * 10)); w.Write((short)MathF.Round(p.Pos.Y * 10)); w.Write((byte)((int)MathF.Round(p.Yaw / MathF.Tau * 256) & 255)); w.Write((byte)MathF.Round(Math.Clamp(p.Scale, 0.5f, 3) * 40)); }
    }
    public static TrackDef Read(BinaryReader r)
    {
        var d = new TrackDef { Name = Session.Clean(r.ReadString()), Half = r.ReadByte() / 10f }; int n = r.ReadByte(), m = r.ReadByte(), q = r.ReadByte(), look = r.ReadByte(); d.Theme = look & 127; d.Scenery = look > 127;
        if (n is < 4 or > MaxPoints || m > MaxRows || q > MaxProps || d.Half is < 6 or > 14 || d.Theme >= Themes) throw new FormatException("bad track");
        Vector2 P() { var p = new Vector2(r.ReadInt16() / 10f, r.ReadInt16() / 10f); return MathF.Abs(p.X) > Bound + 1 || MathF.Abs(p.Y) > Bound + 1 ? throw new FormatException("bad track") : p; }
        for (int i = 0; i < n + m; i++) (i < n ? d.Points : d.Rows).Add(P()); for (int i = 0; i < n; i++) d.Heights.Add(Math.Clamp(r.ReadInt16() / 10f, d.Lowest, MaxHeight)); for (int i = 0; i < n; i++) d.Walls.Add(r.ReadByte());
        for (int i = 0; i < q; i++) { int k = r.ReadByte(); if (k >= Blurred.Props.Count) throw new FormatException("bad track"); d.Props.Add(new Prop { Kind = (PropKind)k, Pos = P(), Yaw = Track.Wrap(r.ReadByte() / 256f * MathF.Tau), Scale = Math.Clamp(r.ReadByte() / 40f, 0.5f, 3) }); }
        return d;
    }
    public byte[] Bytes() { var ms = new MemoryStream(); var w = new BinaryWriter(ms); Write(w); w.Flush(); return ms.ToArray(); }

    public static TrackDef Default() => new() { Name = "Canyon", Points = [ new(0, 0), new(80, -5), new(150, 0), new(192, 38), new(175, 88), new(122, 102), new(98, 138), new(120, 182), new(88, 222),
            new(30, 212), new(8, 162), new(32, 115), new(8, 74), new(-50, 84), new(-100, 125), new(-152, 100), new(-155, 40), new(-105, 6), new(-50, 0) ], Walls = [0, 0, 1, 1, 0, 0, 0, 0, 0, 0, 0, 2, 2, 0, 5, 5, 0, 0, 0] };
    public static TrackDef Glacier()
    {
        var d = new TrackDef { Name = "Glacier", Half = 10, Theme = 1, Points = [new(0, 0), new(70, 0), new(140, 10), new(190, 55), new(185, 115), new(135, 145), new(80, 130), new(35, 150), new(20, 205), new(-35, 235), new(-95, 215), new(-110, 160), new(-80, 110), new(-105, 60), new(-90, 15), new(-45, 0)],
            Heights = [0, 0, 2, 9, 17, 20, 15, 12, 17, 22, 18, 11, 7, 3, 0, 0], Rows = [new(110, 2), new(160, 133), new(28, 175), new(-112, 185), new(-95, 40)], Walls = [0, 0, 1, 1, 0, 0, 0, 0, 0, 5, 5, 0, 0, 0, 0, 0] }; var b = new Baked(d);
        void Put(PropKind k, float at, float lat, float s = 1) { int i = (int)(at * b.P.Length); d.Props.Add(new Prop { Kind = k, Pos = b.P[i] + b.N[i] * lat, Yaw = MathF.Atan2(b.T[i].Y, b.T[i].X), Scale = s }); }
        Put(PropKind.Boost, 0.045f, 0); Put(PropKind.Boost, 0.36f, -4); Put(PropKind.Boost, 0.66f, 4); Put(PropKind.Boost, 0.9f, 0); Put(PropKind.Arch, 0.3f, 0, 1.1f); Put(PropKind.Arch, 0.6f, 0, 1.1f);
        var g = new Random(11); for (int i = 0; i < 44; i++) Put(i % 3 == 0 ? PropKind.Crystal : i % 7 == 1 ? PropKind.Rock : PropKind.Pine, (i + 0.5f) / 44, (i % 2 * 2 - 1) * (16 + g.NextSingle() * 10), 0.9f + g.NextSingle() * 1.1f); d.Props.RemoveAll(p => p.Kind is PropKind.Crystal or PropKind.Rock or PropKind.Pine && Vector2.Distance(p.Pos, b.P[b.Nearest(p.Pos)]) is > 7.5f and < 15); d.Props.RemoveAll(p => { int i = b.Nearest(p.Pos); float lat = Vector2.Dot(p.Pos - b.P[i], b.N[i]); return MathF.Abs(lat) is > 8 and < 23 && Enumerable.Range(-4, 9).Any(q => b.Wide[(i + q + b.P.Length) % b.P.Length, lat > 0 ? 1 : 0] > 0); }); return d;
    }
    /// <summary>Up one side of a mountain, along a precipice where only the wall is left, down through an ice cave and off the other side.</summary>
    public static TrackDef Summit()
    {
        var d = new TrackDef { Name = "Summit", Half = 10, Theme = 1, Points = [new(0, 0), new(85, 0), new(165, 14), new(235, 55), new(270, 125), new(250, 200), new(190, 245), new(115, 250), new(45, 240), new(-30, 238), new(-110, 243), new(-190, 257), new(-270, 277), new(-345, 287), new(-412, 262), new(-452, 203), new(-468, 125), new(-465, 35), new(-445, -50), new(-395, -125), new(-315, -174), new(-235, -185), new(-160, -160), new(-110, -100), new(-65, -35)],
            Heights = [0, 0, 5, 22, 55, 84, 100, 108, 112, 111, 108, 105, 101, 97, 95, 92, 62, 50, 43, 40, 10, 0, 0, 0, 0], Walls = [0, 0, 0, 0, 10, 10, 0, 0, 0, 9, 73, 73, 73, 9, 0, 0, 32, 32, 32, 0, 0, 128, 128, 128, 0] }; var b = new Baked(d); int n = b.P.Length;
        void Put(PropKind k, int i, float lat, float s = 1) { i = (i % n + n) % n; d.Props.Add(new Prop { Kind = k, Pos = b.P[i] + b.N[i] * lat, Yaw = MathF.Atan2(b.T[i].Y, b.T[i].X), Scale = s }); } int At(float x, float y) => b.Nearest(new(x, y));
        Put(PropKind.Boost, At(40, 0), 0); Put(PropKind.Boost, At(200, 30), -3); Put(PropKind.Boost, At(262, 165), 3); Put(PropKind.Boost, At(80, 245), 0); Put(PropKind.Boost, At(-447, -45), 0); Put(PropKind.Boost, At(-200, -178), 0);
        d.Rows.AddRange([b.P[At(120, 4)], b.P[At(222, 225)], b.P[At(10, 241)], b.P[At(-434, 236)], b.P[At(-465, 45)], b.P[At(-275, -185)], b.P[At(-88, -68)]]);
        var g = new Random(5); for (int k = 0; k < 70; k++) { int i = k * n / 70, s = k % 2; float off = 16 + g.NextSingle() * 12; if (Enumerable.Range(-8, 17).Any(q => { int z = (i + q + n) % n; return b.Wide[z, s] > 0 || b.Tube[z] || b.Along[z] > 0; })) continue; Put(k % 5 == 0 ? PropKind.Crystal : PropKind.Pine, i, (s * 2 - 1) * off, 0.9f + g.NextSingle() * 1.2f); } return d;
    }
    public static TrackDef Downtown()
    {
        var d = new TrackDef { Name = "Downtown", Half = 10, Theme = 4, Points = [new(0, 0), new(100, 0), new(190, 0), new(275, 22), new(325, 85), new(338, 175), new(335, 265), new(305, 345), new(230, 388), new(150, 378), new(95, 325), new(62, 255), new(0, 215), new(-80, 210), new(-165, 210), new(-245, 212), new(-325, 235), new(-400, 275), new(-485, 290), new(-565, 262), new(-615, 195), new(-625, 110), new(-600, 30), new(-540, -15), new(-450, -12), new(-350, -3), new(-230, 0), new(-110, 0)],
            Heights = [0, 0, 0, 0, 0, 0, 0, 0, 2, 9, 12, 9, 2, 0, 0, 0, -6, -15, -21.5f, -21.5f, -21.5f, -21.5f, -14, -4.5f, 0, 0, 0, 0], Walls = [0, 0, 0, 0, 9, 9, 9, 0, 0, 0, 0, 0, 0, 18, 18, 0, 0, 0, 32, 32, 32, 0, 0, 0, 6, 6, 0, 0] }; var b = new Baked(d);
        void Put(PropKind k, float at, float lat) { int i = (int)(at * 1800 / b.Step); d.Props.Add(new Prop { Kind = k, Pos = b.P[i] + b.N[i] * lat, Yaw = MathF.Atan2(b.T[i].Y, b.T[i].X), Scale = 1 }); } void Row(float at) => d.Rows.Add(b.P[(int)(at * 1800 / b.Step)]); float By(float x, float y) => b.Nearest(new(x, y)) * b.Step / 1800;
        Put(PropKind.Boost, 0.085f, 0); Put(PropKind.Boost, 0.20f, -5); Put(PropKind.Boost, 0.47f, 0); Put(PropKind.Boost, 0.655f, 3); Put(PropKind.Boost, By(-470, 290), 0); Put(PropKind.Boost, By(-622, 90), 0); Put(PropKind.Boost, By(-440, -11), 5); Put(PropKind.Boost, By(-90, 0), 0); Row(0.05f); Row(0.16f); Row(0.34f); Row(0.50f); Row(0.63f); Row(By(-310, 230)); Row(By(-580, 250)); Row(By(-510, -14)); Row(By(-170, 0)); return d;
    }
    public static TrackDef Oval() => new() { Name = "Oval", Half = 11, Points = [new(0, 0), new(90, 0), new(150, 25), new(165, 70), new(145, 115), new(90, 138), new(0, 138), new(-90, 138), new(-145, 115), new(-165, 70), new(-150, 25), new(-90, 0)], Walls = [0, 1, 1, 1, 0, 0, 0, 5, 5, 5, 0, 0] };
}

/// <summary>The spline turned into evenly spaced samples, with problems marked.</summary>
public sealed class Baked
{
    public readonly TrackDef Def; public readonly Vector2[] P, T, N, Pads; public readonly float[] Bend, H, Slope; public readonly bool Flat; public readonly (Vector2 at, float r)[] Cols; public readonly (Vector2 at, Vector2 fwd, float s)[] Boosts; public readonly (int i, float lat, float r)[] Obst; public readonly bool[] Bad; public readonly float[,] Wide, Curl; public readonly bool[] Mall, Tube; /* how much narrower a tunnel is on the flat map than in the world, 1 is true to scale */ public readonly float[] Squash; public readonly bool[,] Cut, Rail; /* Rail: a boost rail on the inside of a tight bend */ public readonly bool HasWalls; // Wide: how far up the wall goes on the left (0) and right (1)
    public const float MaxSlope = 0.62f;
    public readonly bool Steep; public readonly float Top; // Steep: hills like these throw a fast car into the air
    public readonly float Step, Length; public readonly string? Problem; public readonly Vector2 Min, Max; public readonly uint Hash; public readonly List<Vector2> RowSpots = new();

    public static Vector2 Curve(List<Vector2> c, int i, float t) { var p = Curve(c, null, i, t); return new(p.X, p.Z); }
    public static Vector3 Curve(List<Vector2> c, TrackDef? hs, int i, float t)
    {   // Centripetal Catmull-Rom: passes through every point without loops or overshoot.
        int n = c.Count; Vector3 V(int k) { k %= n; return new(c[k].X, hs?.Height(k) ?? 0, c[k].Y); } Vector3 a = V(i + n - 1), b = V(i), d = V(i + 1), e = V(i + 2);
        static float K(Vector3 x, Vector3 y) => MathF.Max(0.05f, MathF.Sqrt(Vector2.Distance(new(x.X, x.Z), new(y.X, y.Z))));
        float t1 = K(a, b), t2 = t1 + K(b, d), t3 = t2 + K(d, e); t = t1 + (t2 - t1) * t;
        Vector3 L(Vector3 x, Vector3 y, float u, float v) => x * ((v - t) / (v - u)) + y * ((t - u) / (v - u));
        Vector3 p = L(a, b, 0, t1), q = L(b, d, t1, t2), r = L(d, e, t2, t3);
        return L(L(p, q, 0, t2), L(q, r, t1, t3), t1, t2);
    }
    public Baked(TrackDef def)
    {
        Def = def; var c = def.Points; var fine = new List<Vector2>(); var high = new List<float>();
        for (int i = 0; i < c.Count; i++) for (int k = 0; k < 40; k++) { var v = Curve(c, def, i, k / 40f); fine.Add(new(v.X, v.Z)); high.Add(MathF.Max(def.Lowest, v.Y)); }
        float len = 0; for (int i = 0; i < fine.Count; i++) len += Vector2.Distance(fine[i], fine[(i + 1) % fine.Count]);
        int n = Math.Clamp((int)(len / 2), 24, 3000); Step = len / n; Length = len;
        P = new Vector2[n]; T = new Vector2[n]; N = new Vector2[n]; var seg = new int[n]; Array.Fill(seg, c.Count - 1); H = new float[n]; Slope = new float[n]; Bend = new float[n]; Bad = new bool[n];
        float acc = 0; int o = 0;
        for (int i = 0; i < fine.Count && o < n; i++)
        {
            Vector2 a = fine[i], b = fine[(i + 1) % fine.Count]; float l = Vector2.Distance(a, b);
            while (o < n && o * Step <= acc + l) { float u = l > 0 ? (o * Step - acc) / l : 0; P[o] = Vector2.Lerp(a, b, u); H[o] = high[i] + (high[(i + 1) % high.Count] - high[i]) * u; seg[o] = i / 40; o++; }
            acc += l;
        }
        for (; o < n; o++) { P[o] = fine[^1]; H[o] = high[^1]; } Flat = H.All(x => MathF.Abs(x) < 0.01f); bool steep = false; Steep = false; for (int i = 0; i < n; i++) { Slope[i] = (H[(i + 1) % n] - H[(i + n - 1) % n]) / (2 * Step); if (MathF.Abs(Slope[i]) > MaxSlope) { Bad[i] = true; steep = true; } Steep |= MathF.Abs(Slope[i]) > 0.345f; } Top = H.Max();
        float Ang(int i) { var t = T[(i % n + n) % n]; return MathF.Atan2(t.Y, t.X); }
        for (int i = 0; i < n; i++) { var d = P[(i + 1) % n] - P[(i + n - 1) % n]; T[i] = d.LengthSquared() > 1e-8f ? Vector2.Normalize(d) : Vector2.UnitX; N[i] = new(-T[i].Y, T[i].X); }
        Min = new(1e9f); Max = new(-1e9f); bool tight = false, over = false;
        for (int i = 0; i < n; i++)
        {
            Bend[i] = Track.Wrap(Ang(i + 4) - Ang(i - 4)) / (8 * Step); Min = Vector2.Min(Min, P[i]); Max = Vector2.Max(Max, P[i]);
            if (MathF.Abs(Track.Wrap(Ang(i + 2) - Ang(i - 2)) / (4 * Step)) > 1 / (def.Half + 1.5f)) { Bad[i] = true; tight = true; }
        }
        for (int i = 0; i < n; i += 2) for (int j = i + 2; j < n; j += 2)
            if (Math.Min(j - i, n - j + i) * Step > def.Half * 4.2f && Vector2.DistanceSquared(P[i], P[j]) < (2 * def.Half + 1.6f) * (2 * def.Half + 1.6f))
            { over = true; for (int k = 0; k < 2; k++) Bad[(i + k) % n] = Bad[(j + k) % n] = true; }
        // Walls rise gently at both ends. Seen flat, a wall is simply more road at the side, so it needs that much free room.
        Tube = new bool[n]; Mall = new bool[n]; for (int i = 0; i < n; i++) Mall[i] = def.Theme == 4 && seg[i] < def.Walls.Count && (def.Walls[seg[i]] & 16) != 0; Wide = new float[n, 2]; Curl = new float[n, 2]; Cut = new bool[n, 2]; bool crowded = false, blocked = false; for (int s = 0; s < 2; s++)
        {
            bool On(int i) => (i = (i % n + n) % n) >= 0 && seg[i] < def.Walls.Count && (def.Walls[seg[i]] & 32) == 0 && (def.Walls[seg[i]] >> s & 1) != 0; bool Round(int i) => On(i) && (def.Walls[seg[(i % n + n) % n]] & 4) != 0;
            for (int i = 0; i < n; i++)
            {
                if (!On(i)) continue; int a = 0, b = 0; while (a * Step < WallIn * 1.5f && On(i - a)) a++; while (b * Step < WallOut * 1.7f && On(i + b)) b++;
                // Where a round stretch meets a plain one, the shape changes over gradually.
                float sum = 0, lofty = 0; int cnt = 0; for (int k = -9; k <= 9; k++) if (On(i + k)) { cnt++; if (Round(i + k)) sum++; if ((def.Walls[seg[((i + k) % n + n) % n]] & 12) == 8) lofty++; } lofty /= cnt; float curl = Round(i) && sum == cnt ? 1 : sum / cnt; Curl[i, s] = curl;
                bool cut = b * Step < WallOut && Round(i + b - 1); Cut[i, s] = cut && b == 1; float rise = WallIn * (1 + 0.5f * MathF.Max(curl, lofty)), fall = WallOut * (1 + 0.7f * lofty);
                Wide[i, s] = (WallTop + (Roof - WallTop) * curl + (TallTop - WallTop) * lofty) * MathF.Min(a * Step >= rise ? 1 : Smooth(0, rise, a * Step), cut || b * Step >= fall ? 1 : Smooth(0, fall, b * Step)); HasWalls = true;
            }
            // A round tunnel has its full shape from one end to the other, and both sides meet at the top.
            bool In(int i) { i = (i % n + n) % n; return seg[i] < def.Walls.Count && (def.Walls[seg[i]] & 32) != 0; } for (int i = 0; i < n; i++) if (In(i)) { Tube[i] = true; HasWalls = true; Curl[i, s] = 100 + def.Half; Wide[i, s] = MathF.PI / 2 * (TubeR * 2 + def.Half); Cut[i, s] = !In(i - 1) || !In(i + 1); }
            for (int i = 0; i < n; i++) if (Wide[i, s] > 0 && !Tube[i]) { int q = Math.Abs(Nearest(P[i] + N[i] * ((s * 2 - 1) * (def.Half + Wide[i, s] + 0.5f))) - i); if (Math.Min(q, n - q) * Step > 9) { crowded = true; Bad[i] = true; } }
        }
        // Laid out flat, a tunnel is very wide. Where a bend or another road leaves less room, its map is squeezed sideways; what is driven on stays just as big.
        Squash = new float[n]; Array.Fill(Squash, 1); string? cramped = null; if (Tube.Any(x => x))
        {
            float full = TubeFull; var room = new float[n]; Array.Fill(room, full);
            bool Fits(int i, float w) { foreach (int sg in new[] { -1, 1 }) { float lat = sg * (def.Half + w + 0.5f); if (1 - lat * Bend[i] < 0.15f) return false; int q = Math.Abs(Nearest(P[i] + N[i] * lat) - i); if (Math.Min(q, n - q) * Step > 9) return false; } return true; }
            Parallel.For(0, n, i => { if (!Tube[i] || Fits(i, full)) return; float lo = 0, hi = full; for (int k = 0; k < 7; k++) { float mid = (lo + hi) / 2; if (Fits(i, mid)) lo = mid; else hi = mid; } room[i] = lo; });
            int reach = (int)(full / 0.25f / Step) + 1; for (int i = 0; i < n; i++) if (Tube[i])
            {
                float w = full; for (int k = -Math.Min(reach, n / 2); k <= Math.Min(reach, n / 2); k++) { int q = ((i + k) % n + n) % n; if (Tube[q]) w = MathF.Min(w, MathF.Max(TubeLeast, room[q]) + Math.Abs(k) * Step * 0.25f); }
                if (room[i] < TubeLeast) { Bad[i] = true; cramped ??= MathF.Abs(Bend[i]) * (def.Half + TubeLeast + 0.5f) > 0.8f ? "Bend too tight for a tunnel (red)" : "Roads too close for a tunnel (red)"; }
                Wide[i, 0] = Wide[i, 1] = w; Squash[i] = full / w;
            }
        }
        bool thin = Breaks(seg); float turn = 0; for (int i = 0; i < n; i++) turn += Bend[i]; inward = MathF.Sign(turn);
        // Boost rails: the middle of the tightest bends, on the inside.
        Rail = new bool[n, 2]; float worst = Bend.Max(MathF.Abs), need = MathF.Max(0.011f, worst * 0.55f); for (int s = 0; s < 2; s++)
        {
            bool In(int i) { i = (i % n + n) % n; return Bend[i] * (s * 2 - 1) > need && Wide[i, s] <= 0 && !Broken(i); }
            for (int i = 0; i < n; i++) if (In(i) && !In(i - 1)) { int m = 0; while (m < n && In(i + m)) m++; if (m * Step < 12) continue; int cut = (int)(m * 0.15f); for (int k = cut; k < m - cut; k++) Rail[(i + k) % n, s] = true; }
        }
        var cols = new List<(Vector2, float)>(); var obst = new List<(int, float, float)>();
        foreach (var p in def.Props)
        {
            Vector2 f = new(MathF.Cos(p.Yaw), MathF.Sin(p.Yaw)), r = new(-f.Y, f.X);
            foreach (var (at, rad) in Props.Solid(p.Kind)) { var w = p.Pos + (f * at.X + r * at.Y) * p.Scale; int i = Nearest(w); float lat = Vector2.Dot(w - P[i], N[i]), rise = Wide[i, lat > 0 ? 1 : 0]; if (rise > 0 && MathF.Abs(lat) > def.Half) { if (rise > 1 && MathF.Abs(lat) < def.Half + WallR + rad * p.Scale + 0.5f) { blocked = true; Bad[i] = true; } continue; } cols.Add((w, rad * p.Scale)); if (Vector2.Distance(w, P[i]) < def.Half + rad * p.Scale) obst.Add((i, lat, rad * p.Scale)); }
        }
        Cols = cols.ToArray(); Obst = obst.ToArray(); Boosts = def.Props.Where(p => p.Kind == PropKind.Boost).Select(p => (p.Pos, new Vector2(MathF.Cos(p.Yaw), MathF.Sin(p.Yaw)), p.Scale)).ToArray();
        bool shut = false; foreach (var (i, _, _) in Obst)
        {   // There has to be a gap that a car fits through.
            float at = -def.Half, gap = 0; foreach (var (_, lat, r) in Obst.Where(x => Math.Min(Math.Abs(x.i - i), n - Math.Abs(x.i - i)) * Step < 3 + x.r).OrderBy(x => x.lat - x.r)) { gap = MathF.Max(gap, lat - r - at); at = MathF.Max(at, lat + r); } gap = MathF.Max(gap, def.Half - at); if (gap < 4.5f) { shut = true; Bad[i] = true; }
        }
        Problem = over ? "Road touches itself (red)" : tight ? "Corner too tight (red)" : steep ? "Hill too steep (red)" : crowded ? "No room for that wall (red)" : thin ? "Broken road needs a longer wall (red)" : cramped != null ? cramped : blocked ? "Object inside a wall (red)" : shut ? "Objects block the road (red)" : len < 250 ? "Too short, make it bigger" : len > 6000 ? "Too long" : null;

        if (def.Rows.Count == 0) { int rows = Math.Clamp((int)(len / 160), 2, TrackDef.MaxRows); for (int r = 0; r < rows; r++) RowSpots.Add(P[(int)((r + 0.4f) / rows * n) % n]); }
        else RowSpots.AddRange(def.Rows);
        Pads = RowSpots.SelectMany(r => { int i = Nearest(r); return new[] { -1, 0, 1 }.Select(k => P[i] + N[i] * (k * (Tube[i] ? def.Half + ((def.Half + TubeFull) * 0.62f - def.Half) / Squash[i] : def.Half * 0.55f))); }).ToArray();
        uint h = 2166136261; foreach (var x in def.Bytes()) h = (h ^ x) * 16777619; Hash = h == 0 ? 1 : h;
    }
    /// <summary>The walls: a quarter pipe that ends in a short upright piece.</summary>
    public const float WallR = 7, WallTop = 14.5f, TallTop = 26, WallIn = 34, WallOut = 46, Quarter = WallR * MathF.PI / 2;
    /// <summary>A round stretch: half a circle up to the ceiling and a little further back over the road.</summary>
    public const float Roof = WallR * MathF.PI + 5;
    /// <summary>The cross-section of a wall: how far out, how high, and how far tilted, for a way along the surface.</summary>
    public static (float x, float y, float a) Arc(float over, float curl)
    {
        if (over <= 0) return (over, 0, 0); if (curl > 50)
        {   // round tunnel: a small curve out of the floor, then half a circle right across to the middle of the top
            float big = curl - 100 + TubeR, low = TubeR * MathF.PI / 2; if (over <= low) { float z = over / TubeR; return (TubeR * MathF.Sin(z), TubeR * (1 - MathF.Cos(z)), z); } float y = (over - low) / big; return (TubeR - big * (1 - MathF.Cos(y)), TubeR + big * MathF.Sin(y), MathF.PI / 2 + y);
        }
        float a = over / WallR; if (over <= Quarter) return (WallR * MathF.Sin(a), WallR * (1 - MathF.Cos(a)), a);
        float t = over - Quarter, c = curl / WallR; if (c < 0.002f) return (WallR, WallR + t, MathF.PI / 2); float b = MathF.Min(c * t, MathF.PI / 2); return (WallR - (1 - MathF.Cos(b)) / c - (t - b / c), WallR + MathF.Sin(b) / c, MathF.PI / 2 + b);
    }
    public const float TubeR = 5, TubeLeast = 7;
    /// <summary>The real way from the edge of the road up to the middle of a tunnel's ceiling.</summary>
    public float TubeFull => MathF.PI / 2 * (TubeR * 2 + Def.Half);
    /// <summary>How long a wall really is, from the road to its upper edge.</summary>
    public float Way(int i, int s) => Wide[i, s] * Squash[i];
    /// <summary>How wide one side of the tunnel is on the flat map at this place, between two samples.</summary>
    float Side(int i, Vector2 p)
    {
        int n = P.Length; float d = Vector2.Dot(p - P[i], T[i]); int j = (i + (d >= 0 ? 1 : n - 1)) % n; if (!Tube[j]) return Wide[i, 0]; float e = Vector2.Dot(p - P[j], T[j]); return Wide[i, 0] + (Wide[j, 0] - Wide[i, 0]) * (MathF.Abs(d - e) > 1e-4f ? Math.Clamp(d / (d - e), 0, 1) : 0);
    }
    /// <summary>In a round tunnel the left and right edge of the flat map are the same line at the top. Crossing it carries on from the other side.</summary>
    public bool Around(ref Vector2 p) { if (!HasWalls) return false; int i = Nearest(p); if (!Tube[i]) return false; float lat = Vector2.Dot(p - P[i], N[i]), top = Def.Half + Side(i, p); if (MathF.Abs(lat) <= top) return false; p = Across(p, i, lat, -MathF.Sign(lat)); return true; }
    /// <summary>The same place seen from the other edge. In a bend the flat map is stretched on the outside and squeezed on the inside, which has to be undone.</summary>
    Vector2 Across(Vector2 p, int i, float lat, int way) { float to = lat + way * 2 * (Def.Half + Side(i, p)), d = Vector2.Dot(p - P[i], T[i]); return P[i] + N[i] * to + T[i] * (d * Math.Clamp((1 - to * Bend[i]) / MathF.Max(0.1f, 1 - lat * Bend[i]), 0.1f, 10)); }
    /// <summary>The same place, written so that it lies next to the other one on the flat map.</summary>
    public Vector2 Beside(Vector2 p, Vector2 other) { if (!HasWalls || Vector2.DistanceSquared(p, other) < 400) return p; int i = Nearest(p); if (!Tube[i]) return p; float lat = Vector2.Dot(p - P[i], N[i]); var best = p; foreach (var q in new[] { Across(p, i, lat, 1), Across(p, i, lat, -1) }) if (Vector2.DistanceSquared(q, other) < MathF.Min(400, Vector2.DistanceSquared(best, other))) best = q; return best; } // only for cars that really are close to each other: from anywhere else the other edge is no place to be
    public float Tilt(int i, float lat) { int s = lat > 0 ? 1 : 0; return MathF.Abs(lat) <= Def.Half || Wide[i, s] <= 0 ? 0 : Arc((MathF.Abs(lat) - Def.Half) * Squash[i], Curl[i, s]).a; }
    /// <summary>The ceiling has no rim: drive over its edge and you drop.</summary>
    public bool Open(int i, int s) => Tube[i] || Curl[i, s] > 0.95f && Wide[i, s] > Roof - 0.5f;
    /// <summary>Height of the road surface at this place along the track, also beside the road.</summary>
    public float Under(Vector2 p) { if (Flat) return 0; int i = Nearest(p); return H[i] + Slope[i] * Vector2.Dot(p - P[i], T[i]); }
    /// <summary>The same, but far below where the road has broken away.</summary>
    public float Level(Vector2 p) => Under(p) - (HasHole && Gone(p) ? Pit : 0);

    // Broken road: on these stretches the floor is gone and only the wall is left. Hole says how far the missing part reaches, measured towards the wall.
    public const float Pit = 30, Foot = 3, Gorge = 96; public bool HasHole; float inward; public float[] Hole = [], Shore = [], Along = [], Cave = []; public int[] HoleSg = [];
    public bool Broken(int i) => HasHole && Hole[i] > -1e8f;
    public bool Gone(Vector2 p) { if (!HasHole) return false; int i = Nearest(p); return Hole[i] > -1e8f && Vector2.Dot(p - P[i], N[i]) * HoleSg[i] < Hole[i]; }
    /// <summary>What has to be added to a height above the surface when going from one place to another changes what lies below.</summary>
    public float Shift(Vector2 from, Vector2 to) => HasHole ? (Gone(to) ? Pit : 0) - (Gone(from) ? Pit : 0) : 0;
    /// <summary>Where to put a car that comes back onto the track here, to the right of the middle.</summary>
    public float Safe(int i) => !Broken(i) ? 0 : HoleSg[i] * (Hole[i] < Def.Half - 4 ? (MathF.Max(Hole[i], -Def.Half) + Def.Half) / 2 : Def.Half + 9);
    /// <summary>Bare ice on the road: hardly any grip.</summary>
    public bool[] Icy = []; public bool HasIce;
    bool Breaks(int[] seg)
    {
        Icy = new bool[P.Length]; for (int i = 0; i < Icy.Length; i++) if (seg[i] < Def.Walls.Count && (Def.Walls[seg[i]] & 128) != 0) Icy[i] = HasIce = true;
        int n = P.Length; float h = Def.Half; bool thin = false; Hole = new float[n]; Shore = new float[n]; Along = new float[n]; Cave = new float[n]; HoleSg = new int[n]; Array.Fill(Hole, -1e9f); Array.Fill(Shore, -1e9f);
        bool On(int i) { i = (i % n + n) % n; if (seg[i] >= Def.Walls.Count) return false; int w = Def.Walls[seg[i]]; return (w & 64) != 0 && (w & 32) == 0 && (w & 3) is 1 or 2 && (w & 64) != 0; }
        for (int a = 0; a < n; a++) if (On(a) && !On(a - 1))
        {   // A barrier leads across the road and up to the wall first, and back down at the end.
            int m = 0; while (m < n && On(a + m)) m++; int sg = (Def.Walls[seg[a]] & 1) != 0 ? -1 : 1, into = (int)MathF.Min(85 / Step, m * 0.4f), back = (int)MathF.Min(60 / Step, m * 0.3f); float lo = -h - 1.5f, hi = h + Foot; HasHole = true;
            for (int k = 0; k < m; k++) { int i = (a + k) % n; Hole[i] = Shore[i] = lo + (hi - lo) * MathF.Min(1, MathF.Min((k + 1f) / into, (float)(m - k) / back)); HoleSg[i] = sg; Along[i] = 1; if (Hole[i] > h - 2 && Wide[i, sg > 0 ? 1 : 0] < 8) { thin = true; Bad[i] = true; } }
            int far = (int)(150 / Step); for (int k = 1; k <= far && k < (n - m) / 2; k++) foreach (int i in new[] { ((a - k) % n + n) % n, (a + m - 1 + k) % n }) if (Hole[i] < -1e8f) { Shore[i] = lo - k * Step * 0.22f; HoleSg[i] = sg; Along[i] = Smooth(1, 0.35f, k / (float)far); }
        }
        if (Def.Theme != 4) for (int i = 0; i < n; i++) if (Tube[i]) { int k = 0; while (k * Step < 50 && Tube[(i + k) % n] && Tube[(i - k + n * 2) % n]) k++; Cave[i] = Smooth(0, 45, k * Step); }
        return thin;
    }
    /// <summary>Moves something along the surface. The flat map stretches walls on the outside of a bend, so progress there is corrected, and driving straight along a wall follows it round. Returns the turn.</summary>
    public float Glide(ref Vector2 pos, Vector2 vel, float dt)
    {
        if (!HasWalls) { pos += vel * dt; return 0; } int k = Nearest(pos); float lat = Vector2.Dot(pos - P[k], N[k]), over = MathF.Abs(lat) - Def.Half; int s = lat > 0 ? 1 : 0; if (over <= 0 || Wide[k, s] <= 0) { pos += vel * dt; return 0; }
        float q = Tube[k] ? TubeFull / Side(k, pos) : 1; var (x, _, a) = Arc(over * q, Curl[k, s]); float real = (Def.Half + x) * (s * 2 - 1), r = MathF.Max(0.25f, 1 - real * Bend[k]), m = Math.Clamp((1 - lat * Bend[k]) / r, 0.4f, 3), vt = Vector2.Dot(vel, T[k]), vn = Vector2.Dot(vel, N[k]);
        float drift = 0; if (Tube[k]) { int n = P.Length, k0 = (k + n - 1) % n, k1 = (k + 1) % n; if (Tube[k0] && Tube[k1]) drift = (s * 2 - 1) * over * (Wide[k1, 0] - Wide[k0, 0]) / (2 * Step * Wide[k, 0]) * vt / r; } /* keeps its height on the wall where the map gets narrower */ pos += (T[k] * (vt * m) + N[k] * (vn / q + drift)) * dt; return Bend[k] * vt * dt / r * Math.Clamp(1 - MathF.Cos(a), 0, 1);
    }
    /// <summary>Where a car is and how it stands, on the surface or in the air.</summary>
    public Surf Seat(Vector2 p, float yaw, in Car s)
    {
        if (s.Air <= 0) return Fold(p); float cy = MathF.Cos(yaw), sy = MathF.Sin(yaw), pitch = Math.Clamp(MathF.Atan2(s.Vy, MathF.Max(20, s.Vel.Length())) * 0.7f, -0.35f, 0.25f), cp = MathF.Cos(pitch), sp = MathF.Sin(pitch), cl = MathF.Cos(s.Lean), sl = MathF.Sin(s.Lean);
        Vector3 fw = new(cy, 0, sy), rt = new(-sy, 0, cy), up0 = Vector3.UnitY * cp - fw * sp, up = up0 * cl + rt * sl;
        return new() { Pos = new Vector3(p.X, Level(p) + s.Air + 0.7f, p.Y) - up * 0.7f, Up = up, T = new(cy, sy), N = new(-sy, cy), T3 = fw * cp + Vector3.UnitY * sp, N3 = rt * cl - up0 * sl };
    }
    /// <summary>How far from the middle a car can get here, on the road or up a wall.</summary>
    public float Edge(int i, float lat) => Def.Half + Wide[i, lat > 0 ? 1 : 0];
    /// <summary>Folds the flat map up into the real world: where a place on the map is, and which way is up there.</summary>
    public Surf Fold(Vector2 p)
    {
        if (Flat && !HasWalls) return new() { Pos = new(p.X, 0, p.Y), Up = Vector3.UnitY, T = Vector2.UnitX, N = Vector2.UnitY, T3 = Vector3.UnitX, N3 = Vector3.UnitZ };
        int i = Nearest(p), n = P.Length; float d = Vector2.Dot(p - P[i], T[i]), lat = Vector2.Dot(p - P[i], N[i]); int s = lat > 0 ? 1 : 0, j = (i + (d >= 0 ? 1 : n - 1)) % n; var t3 = Vector3.Normalize(new(T[i].X, Slope[i], T[i].Y));
        if (MathF.Abs(lat) <= Def.Half || MathF.Max(Wide[i, s], Wide[j, s]) <= 0) { var n0 = new Vector3(N[i].X, 0, N[i].Y); return new() { Pos = new(p.X, Height(p), p.Y), Up = Vector3.Cross(n0, t3), T = T[i], N = N[i], T3 = t3, N3 = n0 }; }
        float e = Vector2.Dot(p - P[j], T[j]), f = MathF.Abs(d - e) > 1e-4f ? Math.Clamp(d / (d - e), 0, 1) : 0; float over = MathF.Abs(Vector2.Dot(p - Vector2.Lerp(P[i], P[j], f), Vector2.Normalize(Vector2.Lerp(N[i], N[j], f)))) - Def.Half; if (Tube[i] || Tube[j]) over *= TubeFull / (Tube[i] && Tube[j] ? Wide[i, 0] + (Wide[j, 0] - Wide[i, 0]) * f : Wide[Tube[i] ? i : j, 0]); return Wall(i, j, f, over, s * 2 - 1);
    }
    /// <summary>A place on a wall, between samples i and j, this far up from the edge of the road, in real metres. side is -1 or 1.</summary>
    public Surf Wall(int i, int j, float f, float over, int side)
    {
        Vector2 c = Vector2.Lerp(P[i], P[j], f), nn = Vector2.Normalize(Vector2.Lerp(N[i], N[j], f)), tt = new(nn.Y, -nn.X); int w = side > 0 ? 1 : 0; float cu = Wide[i, w] <= 0 ? Curl[j, w] : Wide[j, w] <= 0 ? Curl[i, w] : MathF.Max(Curl[i, w], Curl[j, w]) > 50 ? Curl[f < 0.5f ? i : j, w] : Curl[i, w] + (Curl[j, w] - Curl[i, w]) * f; var (ax, up, a) = Arc(over, cu); float ca = MathF.Cos(a), sa = MathF.Sin(a);
        var at = c + nn * (side * (Def.Half + ax)); var o = new Vector3(nn.X, 0, nn.Y) * side; var t3 = Vector3.Normalize(new(tt.X, Slope[i] + (Slope[j] - Slope[i]) * f, tt.Y));
        return new() { Pos = new(at.X, H[i] + (H[j] - H[i]) * f + up, at.Y), Up = Vector3.Normalize(Vector3.UnitY * ca - o * sa), T = tt, N = nn, T3 = t3, N3 = (o * ca + Vector3.UnitY * sa) * side };
    }
    static float Smooth(float a, float b, float x) { x = Math.Clamp((x - a) / (b - a), 0, 1); return x * x * (3 - 2 * x); }
    /// <summary>Land height: follows the road and runs out into flat ground. d is the distance to the road's middle line.</summary>
    public float Ground(Vector2 p, out float d)
    {
        int z = 0; float best = 1e12f, sum = 0, w = 0; for (int i = 0; i < P.Length; i++) { float q = Vector2.DistanceSquared(P[i], p); if (q < best) { best = q; z = i; } float k = 1 / (q * q + 1); sum += H[i] * k; w += k; }
        d = MathF.Sqrt(best); if (Flat || Def.Theme == 4) return 0; float h = sum / w, lat = Vector2.Dot(p - P[z], N[z]), run = 30 + MathF.Min(h, 25) * 2.2f + MathF.Max(0, h - 25) * 0.55f; if (Top > 45 && lat * inward < 0) run *= 1.7f; h *= 1 - Smooth(Def.Half + 6, Def.Half + run, d);
        if (Along[z] > 0)
        {   // a precipice on the open side, a mountain behind the wall
            float u = lat * HoleSg[z], v = Shore[z] - 1 - u; h += Along[z] * 30 * Smooth(Def.Half + 9, Def.Half + 50, u) * (1 - Smooth(90, 210, d)); if (v > 0)
            {   // a gorge: straight down, a narrow floor, and the rock on the other side as high as the road
                v += Smooth(4, 30, v) * (7 * MathF.Sin(p.X * 0.055f + 1) + 5 * MathF.Sin(p.Y * 0.09f + p.X * 0.03f) + 3 * MathF.Sin(p.X * 0.17f)); float deep = MathF.Max(0, H[z] - Gorge), side = H[z] + 20 + 11 * MathF.Sin(p.X * 0.04f) + 5 * MathF.Sin(p.X * 0.13f + 2) - 0.16f * MathF.Max(0, v - 112), cut = v < 84 ? H[z] + (deep - H[z]) * Smooth(0, 15, v) : deep + (side - deep) * Smooth(84, 112, v);
                h += (cut - h) * Along[z] * (1 - Smooth(130, 220, v));
            }
        }
        if (Cave[z] > 0) h += Cave[z] * 26 * Smooth(Def.Half + 13, Def.Half + 42, d) * (1 - Smooth(80, 200, d)); return h;
    }
    /// <summary>The frozen river at the bottom of a gorge.</summary>
    public float River(Vector2 p) { if (!HasHole) return 0; int z = Nearest(p); float v = Shore[z] - 1 - Vector2.Dot(p - P[z], N[z]) * HoleSg[z]; return v < 14 ? 0 : Smooth(0.6f, 0.9f, Along[z]) * Smooth(16, 24, v) * Smooth(98, 86, v); }
    /// <summary>Height of whatever is under this position, road or land.</summary>
    public float Height(Vector2 p)
    {
        if (Flat) return 0; int i = Nearest(p); var d = p - P[i]; if (Broken(i) && Vector2.Dot(d, N[i]) * HoleSg[i] < Hole[i]) return Under(p) - Pit; float lat = MathF.Abs(Vector2.Dot(d, N[i])), at = Vector2.Dot(d, T[i]);
        return lat < Def.Half + (H[i] < -0.5f ? 16 : 1.5f) && MathF.Abs(at) < Step * 2 ? H[i] + Slope[i] * at : Ground(p, out _);
    }
    /// <summary>How far a shot gets before a solid object stops it.</summary>
    public float Reach(Vector2 from, Vector2 dir, float max)
    {
        foreach (var (at, r) in Cols) { var d = at - from; float t = Vector2.Dot(d, dir), off = MathF.Abs(d.X * dir.Y - d.Y * dir.X); if (t > 0 && off < r) max = MathF.Min(max, MathF.Max(0, t - MathF.Sqrt(r * r - off * off))); } return max;
    }
    public int Nearest(Vector2 p)
    {
        int b = 0; float bd = float.MaxValue;
        for (int i = 0; i < P.Length; i++) { float d = Vector2.DistanceSquared(P[i], p); if (d < bd) { bd = d; b = i; } }
        return b;
    }
}

/// <summary>A place in the world: position, up, and how directions on the flat map turn into real ones.</summary>
public struct Surf
{
    public Vector3 Pos, Up, T3, N3; public Vector2 T, N;
    public readonly Vector3 Dir(Vector2 v) => T3 * Vector2.Dot(v, T) + N3 * Vector2.Dot(v, N);
    public readonly Vector2 Flat(Vector3 v) => T * Vector3.Dot(v, T3) + N * Vector3.Dot(v, N3);
    /// <summary>Stands something on the surface: x points along yaw, y away from the surface.</summary>
    public readonly Matrix4x4 Stand(float yaw, float y = 0)
    {
        var x = Vector3.Normalize(Dir(new(MathF.Cos(yaw), MathF.Sin(yaw)))); var z = Vector3.Normalize(Vector3.Cross(x, Up)); var u = Vector3.Cross(z, x); var p = Pos + u * y;
        return new(x.X, x.Y, x.Z, 0, u.X, u.Y, u.Z, 0, z.X, z.Y, z.Z, 0, p.X, p.Y, p.Z, 1);
    }
}

/// <summary>The track being driven right now.</summary>
public static class Track
{
    public static Baked Cur { get; private set; } = new(TrackDef.Default());
    public static float Half => Cur.Def.Half; public static float Step => Cur.Step; public static float Length => Cur.Length; public static int Count => Cur.P.Length;
    public static Vector2[] P => Cur.P; public static Vector2[] T => Cur.T; public static Vector2[] N => Cur.N; public static Vector2[] Pads => Cur.Pads; public static float[] Bend => Cur.Bend;
    /// <summary>Goes through the network format first, so host and clients work with exactly the same numbers.</summary>
    public static void Load(TrackDef d) { var b = new Baked(TrackDef.Read(new BinaryReader(new MemoryStream(d.Bytes())))); if (b.Hash != Cur.Hash) Cur = b; }
    public static float Wrap(float a) { a %= MathF.Tau; return a > MathF.PI ? a - MathF.Tau : a < -MathF.PI ? a + MathF.Tau : a; }
    public static int Nearest(Vector2 p) => Cur.Nearest(p); public static float Height(Vector2 p) => Cur.Height(p); public static Surf Fold(Vector2 p) => Cur.Fold(p); public static float Edge(int i, float lat) => Cur.Edge(i, lat); public static Surf Seat(Vector2 p, float yaw, in Car s) => Cur.Seat(p, yaw, s);
    public static float Along(Vector2 p) { int i = Nearest(p); return i * Step + Vector2.Dot(p - P[i], T[i]); }
}

/// <summary>Saved tracks, as plain files in the visible "tracks" folder next to Play.bat.</summary>
public static class Store
{
    public static readonly string Root = FindRoot(); static readonly string Dir = Path.Combine(Root, "tracks");
    static readonly JsonSerializerOptions Opt = new() { IncludeFields = true, WriteIndented = true };
    static string FindRoot() { for (var d = new DirectoryInfo(AppContext.BaseDirectory); d != null; d = d.Parent) if (File.Exists(Path.Combine(d.FullName, "Play.bat"))) return d.FullName; return AppContext.BaseDirectory; }
    static string File_(string name) => Path.Combine(Dir, name + ".json");
    public static string Tidy(string s) { s = new string(s.Where(c => char.IsAsciiLetterOrDigit(c) || c is ' ' or '-' or '_').Take(14).ToArray()).Trim(); return s == "" ? "My map" : s; }
    public static bool Exists(string name) => File.Exists(File_(name)) || BuiltIn(name);
    public static bool BuiltIn(string name) => name.Equals("Canyon", StringComparison.OrdinalIgnoreCase) || name.Equals("Downtown", StringComparison.OrdinalIgnoreCase) || name.Equals("Oval", StringComparison.OrdinalIgnoreCase) || name.Equals("Glacier", StringComparison.OrdinalIgnoreCase) || name.Equals("Summit", StringComparison.OrdinalIgnoreCase);
    /// <summary>The maps that are done. The other built-in ones are still being worked on.</summary>
    public static bool Finished(string name) => name is "Downtown" or "Summit";
    public static void Save(TrackDef d) { Directory.CreateDirectory(Dir); File.WriteAllText(File_(d.Name), JsonSerializer.Serialize(d, Opt)); }
    public static List<TrackDef> Saved()
    {
        var l = new List<TrackDef>(); if (!Directory.Exists(Dir)) return l;
        foreach (var f in Directory.GetFiles(Dir, "*.json").Order())
            try { var d = JsonSerializer.Deserialize<TrackDef>(File.ReadAllText(f), Opt); if (d == null) continue; d.Fix(); d.Theme = Math.Clamp(d.Theme, 0, TrackDef.Themes - 1); d.Name = Tidy(Path.GetFileNameWithoutExtension(f)); TrackDef.Read(new BinaryReader(new MemoryStream(d.Bytes()))); l.Add(d); }
            catch (Exception e) when (e is IOException or JsonException or FormatException or ArgumentException or NullReferenceException or UnauthorizedAccessException) { }
        return l;
    }
    public static List<TrackDef> Playable() => [TrackDef.Downtown(), TrackDef.Summit(), TrackDef.Default(), TrackDef.Glacier(), TrackDef.Oval(), .. Saved().Where(d => new Baked(d).Problem == null)];
}
