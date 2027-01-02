using System.Numerics;
namespace Blurred;

[Flags] public enum Btn : ushort { None = 0, Drift = 1, Fire = 2, Mine = 4, Nitro = 8, Rocket = 16, Shield = 32, Ult = 64, Fix = 128, Strip = 256, Oil = 512, Hop = 1024, Wave = 2048 }
public enum Phase : byte { Lobby, Countdown, Racing, Results }
public enum Ev : byte { Shot, Hit, Boom, Wreck, MineDrop, Pickup, Beep, Go, Lap, Finish, Launch, Ram, Dome, Block, Pop, Ult, Flat, Fixed, Strip, Clang, Oil, Metal, Jump, Land, Crash, Hop, Grind, Hook, Fuel, Wave, Big, Ride, DropOff, Heal }
public enum Item : byte { Turret, Mines, Nitro, Repair, Rockets, Shield, Spikes, Blades, Oil, Metal, Wave, Big }

public struct CInput { public sbyte Throttle, Steer; public ushort Aim; public Btn B; }
/// <summary>Every car has its own ultimate. A new car gets a line here and its effect in World.Ultimate.</summary>
/// <param name="Speed">Top speed, 1 is normal.</param><param name="Accel">How hard it pulls.</param><param name="Turn">How well it steers.</param><param name="Tough">How much damage it can take.</param>
public sealed record CarKind(string Name, string UltName, float ChargeTime, float UltTime, float Speed, float Accel, float Turn, float Tough)
{
    public const int Ice = 0, Police = 1, Plated = 2, Muscle = 3, Agent = 4, Race = 5, Bike = 6, Taxi = 7, Ambulance = 8;
    public static readonly CarKind[] All =
    [
        new("Glacier", "ICE TRAIL", 38, 4, 1, 1, 1.03f, 1), new("Interceptor", "ROADBLOCK", 42, 6, 1, 1.06f, 1, 1.08f), new("Ironside", "RAM RUSH", 38, 6, 0.94f, 0.95f, 0.96f, 1.15f),
        new("Brawler", "HIGH RISE", 34, 5.5f, 1.01f, 1.12f, 0.95f, 1), new("Phantom", "GRAPPLE", 26, 0.6f, 0.99f, 1.02f, 1.03f, 0.95f), new("Apex", "SLIPSTREAM", 32, 7, 1.02f, 1.05f, 1.08f, 0.82f),
        new("Comet", "FIRE TRAIL", 34, 3.5f, 1.01f, 1.12f, 1.07f, 0.76f),
        new("Cabbie", "HOP IN", 34, Drive.HailTime + Drive.RideTime, 0.98f, 1.06f, 1.06f, 1.02f), new("Mercy", "MAKE WAY", 34, 6, 0.99f, 1, 0.97f, 1.05f),
    ];
}
/// <summary>Something left on the road that only bothers the others: a patch of the ice trail, a puddle of oil, or a stretch of the motorcycle's fire.</summary>
public struct Ice { public ushort Id; public Vector2 Pos; public byte Owner; public bool Oil, Fire; public float Age; public const float FireRadius = 2.3f, FireLife = 5, FireGap = 2.4f; public const float OilRadius = 5.6f, OilLife = 25, OilSlip = 1.7f; public readonly float Size => Oil ? OilRadius : Fire ? FireRadius : Radius; public readonly float Lasts => Oil ? OilLife : Fire ? FireLife : Life; public const float Radius = 3.3f, Life = 9, Gap = 3; }
/// <summary>Spikes across the road that burst tyres. As an item it is a short strip that costs one tyre, as the police ultimate it spans the whole road with one gap and two solid barriers beside it.</summary>
public struct Strip
{
    public ushort Id; public Vector2 Pos; public float Yaw, Half, Gap, Age; public byte Owner; public bool Block;
    public const float GapHalf = 3.2f, ItemHalf = 4.2f, ItemLife = 25, BlockLife = 10, Post = 1.15f;
    public readonly Vector2 Along => new(MathF.Cos(Yaw), MathF.Sin(Yaw)); public readonly Vector2 Across => new(-MathF.Sin(Yaw), MathF.Cos(Yaw)); public readonly float Life => Block ? BlockLife : ItemLife;
    public readonly bool Spiky(float l) => MathF.Abs(l) < Half && !(Block && MathF.Abs(l - Gap) < GapHalf);
    /// <summary>The barriers on both sides of the gap, as far as they fit on the road.</summary>
    public readonly float PostAt(int side) => Gap + side * (GapHalf + 1.3f); public readonly bool HasPost(int side) => Block && MathF.Abs(PostAt(side)) < Half - 0.6f;
}
/// <summary>A shield bubble around a car. It moves with the car, lets its own shots out and takes everything fired at it until its strength or time is used up.</summary>
public struct Dome { public ushort Id; public Vector2 Pos; public byte Owner; public float Hp, Age; public const float Radius = 4.2f, MaxHp = 120, Life = 8; }
public struct Bullet { public Vector2 Pos, Vel; public byte Owner; public float Age; public bool Small; /* from the two small guns in the agent's nose */ }
public struct GameEvent { public uint Id; public Ev Type; public Vector2 Pos, Vel; public byte A, B; public float Age; }
public struct Rocket { public ushort Id; public Vector2 Pos; public float Ang, Age; public byte Owner; public readonly Vector2 Dir => new(MathF.Cos(Ang), MathF.Sin(Ang)); }
/// <summary>A repair case left where an ambulance was wrecked. Whoever needs it first takes it.</summary>
public struct Kit { public ushort Id; public Vector2 Pos; public float Age; public const float Life = 20, Reach = 2.9f, Heals = 50; }
public struct Mine { public ushort Id; public Vector2 Pos; public byte Owner; public float Age; }

public struct Car
{
    public Vector2 Pos, Vel;
    public float Yaw, YawRate, Steer, Boost, Charge, Nitro, Spin, FireCd, Safe, Hp, Roll, Ult, UltT, Slip, Fix, Blades, Metal, Air, Vy, Lean; /* height above the road while flying, 0 on the ground; speed up or down; roll */ public byte Kind, Flat, Strips, Oils, Waves; // Flat: one bit per tyre, front left, front right, rear left, rear right. The motorcycle has only two: 1 is its front tyre, 4 its rear tyre
    public ushort Aim; public float Crash; /* how hard it hit a wall in this step, in metres a second straight into it */
    public byte Ammo, Mines, Rockets, Shields; public Item RollItem;
    public Btn Prev;
    /// <summary>How much of a slipstream the car is in, 0 to 1. The host works it out, because it depends on the others.</summary>
    public float Draft;
    /// <summary>Momentum. 1 is a good run, and there is no upper limit: it only grows more slowly the more there is. Built up by nitro, boost pads, the hook, slipstreams, slides, the rail, coming down a wall and simply staying flat out. It also makes speed above the normal top last longer. Fades slowly, and a crash costs most of it.</summary>
    public float Flow;
    public float Heat; /* of the underbody while grinding, at 1 the car has to come down */ public float Grind, Bal; /* seconds on the guard rail, 0 when not on one; balance there, -1 left to 1 right */ public float Mag; /* rounds in the small front guns */
    public byte Hook; public Vector2 HookAt, HookVel; // grappling hook: 0 none, 1 flying, 2 holding on and pulling
    /// <summary>In the taxi's ultimate: who has locked this car to itself, and who is this taxi's passenger (number + 1, 0 is nobody). The host says how the passenger has to move.</summary>
    public byte Taken, Fare; public Vector2 TowVel; public float TowYaw;
    /// <summary>Seconds the taxi has driven without hitting anything, and how fast an ambulance pushes this car sideways out of its way, along the road's own sideways direction.</summary>
    public float Calm, Shove;
    public readonly float Bonus => FlowBonus + DraftBonus + GrindBonus; public readonly float FlowBonus => 0.15f * Flow; public readonly float DraftBonus => (Kind == CarKind.Race && UltT > 0 ? 0.62f : Kind == CarKind.Ambulance && UltT > 0 ? 0.48f : Kind == CarKind.Bike ? 0.38f : 0.21f) * Draft; public readonly float GrindBonus => Grind > 0 ? 0.42f * (1 - MathF.Exp(-Grind / 2.2f)) : 0;
    /// <summary>The shockwave item: a short hop that ends in a slam.</summary>
    public bool Stomp;
    /// <summary>Seconds left of being twice the size, and how far it has grown, 0 to 1 with a springy start.</summary>
    public float Big; public readonly float Grown { get { if (Big <= 0) return 0; float t = Drive.BigTime - Big; return MathF.Max(0, (1 - MathF.Exp(-8 * t) * MathF.Cos(11 * t)) * Math.Clamp(Big / 0.35f, 0, 1)); } } public readonly float Size => 1 + Grown;
    public bool Hop; // a small jump of its own, not the flight off a wall
    public bool Alive, Drifting, Boosting, Dry; // Dry: the nitro ran out while its key was held
    public readonly Vector2 Fwd => new(MathF.Cos(Yaw), MathF.Sin(Yaw));
    /// <summary>The armoured car's ultimate: nothing bursts its tyres.</summary>
    public readonly bool ToughTyres => Kind == 2 && UltT > 0;
    /// <summary>The motorcycle's ultimate: it burns nitro for free and leaves the road on fire.</summary>
    public readonly bool Blazing => Kind == CarKind.Bike && UltT > 0;
    /// <summary>The muscle car's ultimate: the body rides high on springs, clear over everybody else.</summary>
    public readonly bool High => Kind == 3 && UltT > 0;
    /// <summary>How far the springs are out, 0 to about 1, with a comic wobble.</summary>
    public readonly float Lift { get { if (!High) return 0; float t = CarKind.All[3].UltTime - UltT; return (1 - MathF.Exp(-7 * t) * MathF.Cos(13 * t)) * Math.Clamp(UltT / 0.3f, 0, 1) + 0.025f * MathF.Sin(t * 9) * Math.Clamp(t, 0, 1) * Math.Clamp(UltT / 0.3f, 0, 1); } }
    public static Vector2 Wheel(Vector2 pos, float yaw, int i, int kind) { var f = new Vector2(MathF.Cos(yaw), MathF.Sin(yaw)); if (kind == CarKind.Bike) return pos + f * (i < 2 ? 0.87f : -0.87f); return pos + f * (i < 2 ? 1.35f : -1.35f) + new Vector2(-f.Y, f.X) * (i % 2 == 0 ? -0.82f : 0.82f); }
}

/// <summary>Driving model. Runs identically on host and clients so your own car never waits for the network.</summary>
public static class Drive
{
    public const float MetalTime = 6.5f, BigTime = 7, Dt = 1f / 60f, TopSpeed = 53f, BoostSpeed = 76f, MaxNitro = 7f, RollTime = 1.35f;
    public const float HailTime = 1.5f, RideTime = 4, CalmTime = 6, CalmNitro = 0.5f; // how long the taxi waits for a passenger and keeps one; clean driving until its nitro refills, and how fast
    [Flags] public enum Out { None = 0, Shot = 1, Mine = 2, Wall = 4, Shield = 8, Rocket = 16, Ult = 32, Fixed = 64, Strip = 128, Oil = 256, Metal = 512, Jump = 1024, Land = 2048, Round = 4096, Hop = 8192, Grind = 16384, Guns = 32768, Fell = 65536, Wave = 131072, Big = 262144 }
    public static Vector2 Dir(ushort aim) { float a = aim / 65536f * MathF.Tau; return new(MathF.Cos(a), MathF.Sin(a)); }
    public static ushort Aim(float angle) { float a = angle / MathF.Tau; return (ushort)((a - MathF.Floor(a)) * 65535f); }

    static void Give(ref Car c)
    {
        switch (c.RollItem)
        {
            case Item.Turret: c.Ammo = (byte)Math.Min(90, c.Ammo + 45); break;
            case Item.Mines: c.Mines = 1; break; // what you drop comes one at a time, but it counts
            case Item.Nitro: c.Nitro = MathF.Min(MaxNitro, c.Nitro + 3.5f); break;
            case Item.Repair: c.Hp = MathF.Min(100, c.Hp + 50); c.Flat = 0; c.Fix = 0; break;
            case Item.Rockets: c.Rockets = 2; break;
            case Item.Shield: c.Shields = (byte)Math.Min(2, c.Shields + 1); break;
            case Item.Blades: c.Blades = BladeTime; break;
            case Item.Oil: c.Oils = 1; break;
            case Item.Metal: c.Metal = MetalTime; c.Flat = 0; c.Fix = 0; c.Spin = 0; c.Slip = 0; break;
            case Item.Spikes: c.Strips = 1; break;
            case Item.Wave: c.Waves = 1; break;
            case Item.Big: c.Big = BigTime; break;
        }
    }

    static void Solid(ref Car c, Vector2 at, float r, ref Out o)
    {
        var d = c.Pos - at; float l = d.Length(), min = r + 1.25f; if (l >= min || l < 0.001f) return; var n = d / l; c.Pos += n * (min - l); float vn = -Vector2.Dot(c.Vel, n); if (vn <= 0) return;
        c.Vel += n * vn * 1.25f; c.Vel *= 1 - MathF.Min(0.25f, vn * 0.01f); c.Crash = MathF.Max(c.Crash, vn); if (vn > 6) { o |= Out.Wall; c.Flow *= 0.4f; }
    }
    const float Gravity = 26;
    static void Turn(ref Car c, float a) { if (a == 0) return; c.Yaw = Track.Wrap(c.Yaw + a); c.Vel = Vector2.Transform(c.Vel, Matrix3x2.CreateRotation(a)); }
    /// <summary>One tick of moving: along the road, up walls, over the ceiling and through the air.</summary>
    public static void Move(ref Car c, ref Out o)
    {
        const float dt = Dt; var b = Track.Cur; if (c.Grind > 0) { Slide(ref c, ref o); return; } if (c.Hop) { Leap(ref c, ref o); return; } if (c.Air > 0) { Fly(ref c, ref o); return; } if (b.Steep && Crest(ref c)) { Fly(ref c, ref o); return; } var from = c.Pos; if (!b.HasWalls) { c.Pos += c.Vel * dt; return; } if (b.HasHole) Ledge(ref c, ref o); if (c.Air > 0) return; from = c.Pos;
        int k0 = b.Nearest(from); float lat0 = Vector2.Dot(from - b.P[k0], b.N[k0]); int s = lat0 > 0 ? 1 : 0, sg = s * 2 - 1, n = b.P.Length; bool wall = b.Wide[k0, s] > 0;
        if (wall && MathF.Abs(lat0) > b.Def.Half - 1)
        {   // Look ahead along the rim and bend the path so that it runs alongside, long before touching it. Speed stays.
            float vt = Vector2.Dot(c.Vel, b.T[k0]), vo = Vector2.Dot(c.Vel, b.N[k0]) * sg, max = 1e9f; bool free = false;
            for (int q = 0; q <= 8 && !free; q++) { int reach = (int)(vt * 0.075f * q / b.Step); for (int z = Math.Max(0, (int)(vt * 0.075f * (q - 1) / b.Step)); z <= reach; z++) if (b.Cut[(k0 + z) % n, s]) free = true; if (free) break; int k1 = ((k0 + reach) % n + n) % n; if (b.Open(k1, s)) continue; max = MathF.Min(max, (b.Def.Half + b.Wide[k1, s] - 1.6f - MathF.Abs(lat0)) / (0.16f + 0.075f * q)); }
            if (vo > max) { float sp = c.Vel.Length(), to = vo + (max - vo) * (1 - MathF.Exp(-16 * dt)); to = MathF.Max(to, -0.75f * sp); float along = MathF.Sqrt(MathF.Max(0, sp * sp - to * to)) * (vt < 0 ? -1 : 1); var v = b.T[k0] * along + b.N[k0] * (to * sg); float a = Track.Wrap(MathF.Atan2(v.Y, v.X) - MathF.Atan2(c.Vel.Y, c.Vel.X)); c.Vel = v; if (sp > 6) c.Yaw = Track.Wrap(c.Yaw + a * 0.9f); }
        }
        Turn(ref c, b.Glide(ref c.Pos, c.Vel, dt)); if (!wall) return; if (b.Tube[k0] && b.Around(ref c.Pos)) o |= Out.Round;
        int k = b.Nearest(c.Pos); float over = MathF.Abs(Vector2.Dot(c.Pos - b.P[k], b.N[k])) - b.Def.Half; bool end = b.Wide[k, s] <= 0 && over > -1.2f && (b.Cut[k0, s] || b.Cut[(k0 + 1) % n, s] || b.Tube[k0]);
        if (end || !b.Tube[k] && b.Open(k, s) && over > b.Wide[k, s] || b.Tilt(k, (over + b.Def.Half) * sg) > 1.9f && c.Vel.Length() < 15) Leave(ref c, from, ref o);
    }
    /// <summary>Over the top of a steep hill a fast car leaves the ground: the road falls away quicker than the car does.</summary>
    static bool Crest(ref Car c)
    {
        var b = Track.Cur; int k = b.Nearest(c.Pos), n = b.P.Length; float vt = Vector2.Dot(c.Vel, b.T[k]); if (vt < 30 || c.Spin > 0 || b.Tube[k] || b.Broken(k) || b.Broken((k + 20) % n) || MathF.Abs(Vector2.Dot(c.Pos - b.P[k], b.N[k])) > b.Def.Half) return false;
        float bow = (b.Slope[(k + 4) % n] - b.Slope[k]) / (4 * b.Step) * vt * vt; if (bow > -1.2f * Gravity) return false; c.Air = 0.03f; c.Vy = vt * b.Slope[k] + 0.6f; c.Lean = 0; return true;
    }
    /// <summary>Where the road has broken away: the barrier leads up to the wall without costing speed, and a car at speed is held there. Too slow, and it drops.</summary>
    static void Ledge(ref Car c, ref Out o)
    {
        const float dt = Dt; var b = Track.Cur; int k = b.Nearest(c.Pos), n = b.P.Length; if (!b.Broken(k)) return; int sg = b.HoleSg[k]; float e = b.Hole[k], r = (b.Hole[(k + 1) % n] - e) / b.Step, u = Vector2.Dot(c.Pos - b.P[k], b.N[k]) * sg, sp = c.Vel.Length(); if (MathF.Abs(r) > 2) r = 0; bool lead = e < b.Def.Half + Baked.Foot - 0.05f;
        float vt = Vector2.Dot(c.Vel, b.T[k]), vu = Vector2.Dot(c.Vel, b.N[k]) * sg, gap = u - e - (lead ? 1.3f : 1.6f), least = r * vt - gap * 5;
        if (vu < least && (lead || sp > 20 && c.Spin <= 0))
        {
            float to = vu + (least - vu) * (1 - MathF.Exp(-(lead ? 16 : 5) * dt)); to = MathF.Min(to, 0.8f * sp); float along = MathF.Sqrt(MathF.Max(0, sp * sp - to * to)) * (vt < 0 ? -1 : 1); var v = b.T[k] * along + b.N[k] * (to * sg); if (sp > 6) { float a = Track.Wrap(MathF.Atan2(v.Y, v.X) - MathF.Atan2(c.Vel.Y, c.Vel.X)); c.Yaw = Track.Wrap(c.Yaw + a * 0.9f); } c.Vel = v;
        }
        if (lead && gap < 0) { c.Pos -= b.N[k] * (sg * gap * (1 - MathF.Exp(-20 * dt))); return; } if (u >= e) return;
        var f = b.Fold(c.Pos); float y = f.Pos.Y; c.Pos = new Vector2(f.Pos.X, f.Pos.Z) - b.N[k] * (sg * 1.5f); if (!b.Gone(c.Pos)) c.Pos = b.P[k] + b.N[k] * (sg * (e - 0.5f)); c.Vel -= b.N[k] * (sg * 3); c.Air = MathF.Max(1, y - b.Level(c.Pos)); c.Vy = 0; c.Lean = MathF.Atan2(Vector3.Dot(f.Up, new(-MathF.Sin(c.Yaw), 0, MathF.Cos(c.Yaw))), f.Up.Y); o |= Out.Jump;
    }
    /// <summary>Down the precipice.</summary>
    static void Plunge(ref Car c, ref Out o)
    {
        const float dt = Dt; var b = Track.Cur; var was = c.Pos; float before = b.Under(was); c.Pos += c.Vel * dt; if (!b.Gone(c.Pos)) { if (c.Air > Baked.Pit - 0.3f) { c.Air = MathF.Max(0.05f, c.Air - Baked.Pit); return; } c.Pos = was; c.Vel *= 0.92f; }
        c.Air += c.Vy * dt - Math.Clamp(b.Under(c.Pos) - before, -1, 1); c.Vy -= Gravity * dt; c.Lean += MathF.Sign(c.Lean == 0 ? 1 : c.Lean) * 1.1f * dt; c.Hop = false; if (c.Air <= 0.05f) { c.Air = 0.05f; c.Vy = 0; c.Vel *= 0.8f; o |= Out.Fell; }
    }
    /// <summary>The surface ends here: carry on through the air with the same speed.</summary>
    static void Leave(ref Car c, Vector2 from, ref Out o)
    {
        var f = Track.Cur.Fold(from); Vector3 v = f.Dir(c.Vel), nose = f.Dir(c.Fwd), mid = f.Pos + f.Up * 0.7f; float sp = c.Vel.Length(); var flat = new Vector2(v.X, v.Z); if (flat.Length() > 1) flat *= sp / flat.Length();
        c.Pos = new(mid.X, mid.Z); c.Air = MathF.Max(0.06f, mid.Y - 0.7f - Track.Cur.Level(c.Pos)); c.Vy = Math.Clamp(v.Y, -8, 6); { int k = Track.Nearest(c.Pos); float need = (MathF.Abs(Vector2.Dot(c.Pos - Track.P[k], Track.N[k])) - Track.Half + 1.5f) / 15 + 0.09f; if (need > 0.09f) c.Vy = MathF.Max(c.Vy, -c.Air / need); } c.Vel = flat; // it simply falls from here, nothing pushes it up
         if (nose.X * nose.X + nose.Z * nose.Z > 0.04f) c.Yaw = MathF.Atan2(nose.Z, nose.X);
        var r = new Vector3(-MathF.Sin(c.Yaw), 0, MathF.Cos(c.Yaw)); c.Lean = MathF.Atan2(Vector3.Dot(f.Up, r), f.Up.Y); c.YawRate *= 0.3f; o |= Out.Jump;
    }
    public const float RailY = 0.86f, HopSpeed = 6.7f;
    /// <summary>Is there an ordinary crash barrier here to grind on?</summary>
    public static bool Railed(int k, int s) { var b = Track.Cur; int j = (k + 1) % b.P.Length; return !b.Broken(k) && !b.Broken(j) && b.Wide[k, s] <= 0 && b.Wide[j, s] <= 0 && !b.Mall[k] && !b.Mall[j] && !b.Tube[k] && !b.Tube[j]; }
    /// <summary>A light hop: straight on through the air, never over the barrier. Close to one the car comes down on top of it and grinds.</summary>
    static void Leap(ref Car c, ref Out o)
    {
        const float dt = Dt; var b = Track.Cur; if (b.Gone(c.Pos)) { Plunge(ref c, ref o); return; } float before = b.Level(c.Pos); c.Pos += c.Vel * dt; if (!b.Broken(b.Nearest(c.Pos)) && b.Gone(c.Pos)) { c.Air += Baked.Pit; return; } int k = b.Nearest(c.Pos); float lat = Vector2.Dot(c.Pos - b.P[k], b.N[k]), off = MathF.Abs(lat); int s = lat > 0 ? 1 : 0, sg = s * 2 - 1; float vo = Vector2.Dot(c.Vel, b.N[k]) * sg, lim = b.Def.Half - 1.25f;
        c.Air += c.Vy * dt - Math.Clamp(b.Level(c.Pos) - before, -1, 1); c.Vy -= (c.Stomp && c.Vy < 0 ? 3.2f : 1) * Gravity * dt; c.Lean *= MathF.Exp(-9 * dt);
        if (c.Air > 0.35f && off > b.Def.Half - 2.9f && vo > -1.5f && c.Spin <= 0 && Vector2.Dot(c.Vel, b.T[k]) > 15 && c.Heat < 0.6f && !c.Stomp && Railed(k, s)) { c.Hop = false; c.Grind = dt; c.Bal = 0; c.Vy = 0; o |= Out.Grind; return; }
        if (b.Broken(k)) { int hs = b.HoleSg[k]; float gap = lat * hs - b.Hole[k] - 1.3f, vu = Vector2.Dot(c.Vel, b.N[k]) * hs; if (gap < 0) { c.Pos -= b.N[k] * (hs * gap * (1 - MathF.Exp(-20 * dt))); if (b.Gone(c.Pos)) c.Pos = b.P[k] + b.N[k] * (hs * (b.Hole[k] + 0.3f)) + b.T[k] * Vector2.Dot(c.Pos - b.P[k], b.T[k]); if (vu < 12) c.Vel += b.N[k] * (hs * (12 - vu) * (1 - MathF.Exp(-16 * dt))); } }
        else if (!b.Tube[k])
        {   // Towards the barrier the path bends smoothly alongside it, so a long hop in a corner does not end in a hard stop.
            if (off > lim) c.Pos -= b.N[k] * (sg * (off - lim) * (1 - MathF.Exp(-12 * dt))); float most = MathF.Max(0, lim - off) * 4;
            if (vo > most) { float sp = c.Vel.Length(), cut = vo - most; var v = c.Vel - b.N[k] * (sg * cut); float l = v.Length(); if (l > 1) { v *= MathF.Max(1, sp * (1 - 0.5f * cut / sp) / l); c.Yaw = Track.Wrap(c.Yaw + Track.Wrap(MathF.Atan2(v.Y, v.X) - MathF.Atan2(c.Vel.Y, c.Vel.X)) * 0.9f); } c.Vel = v; }
        }
        if (c.Air <= 0) { c.Air = c.Vy = c.Lean = 0; c.Hop = false; if (c.Stomp) { c.Stomp = false; o |= Out.Wave; } }
    }
    /// <summary>Along the top of the barrier. It gets faster the longer it lasts, and harder to keep the balance. Steering against the tilt keeps the car up there.</summary>
    static void Slide(ref Car c, ref Out o)
    {
        const float dt = Dt; var b = Track.Cur; int k = b.Nearest(c.Pos); float lat = Vector2.Dot(c.Pos - b.P[k], b.N[k]); int s = lat > 0 ? 1 : 0, sg = s * 2 - 1; float vt = Vector2.Dot(c.Vel, b.T[k]);
        if (vt < 11 || c.Spin > 0 || MathF.Abs(c.Bal) >= 1 || c.Heat >= 1 || !Railed(k, s)) { c.Pos += b.T[k] * (vt * dt); /* no standing still for a tick */ Off(ref c, k, sg, 3.2f); return; }
        c.Grind += dt; c.Heat = MathF.Min(1, c.Heat + (c.Kind == CarKind.Ice ? 0.75f : 1) * dt / 4.5f); c.Bal += (c.Bal * (0.5f + 0.22f * MathF.Min(8, c.Grind)) + 0.34f * MathF.Sin(c.Grind * 2.1f + k * 0.01f) + c.Steer * 2.3f - b.Bend[k] * vt * vt * 0.009f) * MathF.Min(1, c.Grind * 2) * dt;
        c.Pos += b.T[k] * (vt * dt); k = b.Nearest(c.Pos); lat = Vector2.Dot(c.Pos - b.P[k], b.N[k]); float ease = 1 - MathF.Exp(-15 * MathF.Min(1, c.Grind / 0.22f) * dt); /* drawn onto the rail softly, not snapped */ c.Pos += b.N[k] * ((sg * (b.Def.Half + 0.17f) - lat) * ease); c.Air += (RailY - c.Air) * ease; c.Vy = 0; c.Vel = b.T[k] * vt;
        c.Yaw = Track.Wrap(c.Yaw + Track.Wrap(MathF.Atan2(b.T[k].Y, b.T[k].X) + c.Bal * 0.16f - c.Yaw) * (1 - MathF.Exp(-11 * dt))); c.YawRate *= MathF.Exp(-12 * dt); c.Lean += (c.Bal * 0.30f - c.Lean) * ease;
    }
    /// <summary>Down from the barrier, back towards the road. The speed stays for a while.</summary>
    static void Off(ref Car c, int k, int sg, float up) { c.Flow = MathF.Max(c.Flow, MathF.Min(1, c.Grind / 4)); c.Grind = c.Bal = 0; c.Hop = true; c.Vy = up; c.Vel -= Track.N[k] * (sg * 5.5f); }
    /// <summary>A flight follows the road and comes down on it, so a jump never ends behind the barrier.</summary>
    static void Fly(ref Car c, ref Out o)
    {
        const float dt = Dt; var b = Track.Cur; if (b.Gone(c.Pos)) { Plunge(ref c, ref o); return; } int k = b.Nearest(c.Pos); float lat = Vector2.Dot(c.Pos - b.P[k], b.N[k]), vt = Vector2.Dot(c.Vel, b.T[k]), left = MathF.Max(0.05f, (c.Vy + MathF.Sqrt(c.Vy * c.Vy + 2 * Gravity * c.Air)) / Gravity), before = b.Level(c.Pos), away = MathF.Abs(lat) - b.Def.Half + 1.5f, need = away > 0 ? away / 15 + 0.09f : 0, pull = Gravity;
        if (need > left) { if (c.Vy * need < -c.Air) c.Vy = -c.Air / need; pull = Math.Clamp(2 * (c.Air + c.Vy * need) / (need * need), 0, Gravity); left = need; } // still beside the road: it falls a little slower, so that it comes down on the road and not behind the barrier
        Turn(ref c, b.Bend[k] * vt * dt / Math.Clamp(1 - lat * b.Bend[k], 0.4f, 3)); float sg = MathF.Sign(lat), vo = Vector2.Dot(c.Vel, b.N[k]) * sg, max = MathF.Max(-24, (b.Def.Half - 3 - MathF.Abs(lat)) / left * 1.25f), sp = c.Vel.Length();
        if (vo > max) { c.Vel += b.N[k] * (sg * (max - vo) * (1 - MathF.Exp(-MathF.Max(14, 5 / left) * dt))); if (c.Vel.Length() > 1) c.Vel *= sp / c.Vel.Length(); }
        float da = Track.Wrap(MathF.Atan2(b.T[k].Y, b.T[k].X) - c.Yaw); if (MathF.Abs(da) < 1.6f) c.Yaw = Track.Wrap(c.Yaw + da * (1 - MathF.Exp(-2.2f * dt)));
        c.Pos += c.Vel * dt; if (b.Gone(c.Pos)) { c.Air += Baked.Pit; return; } c.Air += c.Vy * dt - Math.Clamp(b.Level(c.Pos) - before, -1, 1); c.Vy -= pull * dt; c.Lean -= c.Lean * MathF.Min(1, dt * 2.4f / left);
        { int z = b.Nearest(c.Pos); float l2 = Vector2.Dot(c.Pos - b.P[z], b.N[z]), x = MathF.Abs(l2) - b.Def.Half; if (b.Tube[z] && x > 0)
            {   // into the round side of a tunnel: it touches down right there
                float a = MathF.Asin(MathF.Min(0.98f, x / Baked.TubeR)), y = Baked.TubeR * (1 - MathF.Cos(a)); if (c.Air <= y + 0.05f) { c.Pos += b.N[z] * (MathF.Sign(l2) * (b.Def.Half + Baked.TubeR * a / b.Squash[z]) - l2); c.Air = c.Vy = c.Lean = 0; o |= Out.Land; return; }
            } }
        if (c.Air <= 0.05f && MathF.Abs(Vector2.Dot(c.Pos - b.P[b.Nearest(c.Pos)], b.N[b.Nearest(c.Pos)])) > b.Def.Half - 1.3f) { c.Air = 0.05f; c.Vy = 0; } // not over the road yet: glide the last bit in
        if (c.Air <= 0) { c.Air = c.Vy = c.Lean = 0; c.Nitro = MathF.Min(MaxNitro, c.Nitro + 0.8f); o |= Out.Land; }
    }
    public const float MinBurn = 6; public static bool Burns(in Car c, Btn b) => c.Kind == 3 && (b & Btn.Nitro) != 0 && (c.Nitro <= 0 || c.Dry) && c.Hp > MinBurn && c.Spin <= 0 && c.Alive;
    public const float BladeTime = 16;
    public const float FixPress = 0.4f; // three quick presses mend one tyre, the race car needs just one
    public const float MagSize = 24, HookSpeed = 185;
    public static Out Step(ref Car c, CInput i, bool frozen, List<Ice>? ice = null, int id = -1, List<Strip>? strips = null)
    {
        const float dt = Dt;
        Out o = Out.None;
        c.Aim = i.Aim;
        if (frozen) { i.Throttle = 0; i.B = Btn.None; }
        Btn pressed = i.B & ~c.Prev; c.Prev = i.B;
        if (c.Taken > 0) { i.Throttle = i.Steer = 0; const Btn own = Btn.Fire | Btn.Mine | Btn.Rocket | Btn.Shield | Btn.Strip | Btn.Oil | Btn.Fix; i.B &= own; pressed &= own; c.Spin = 0; } // a passenger does not drive, but may still shoot
        c.FireCd = MathF.Max(0, c.FireCd - dt); c.Safe = MathF.Max(0, c.Safe - dt);
        c.Spin = MathF.Max(0, c.Spin - dt); c.Blades = MathF.Max(0, c.Blades - dt); c.Boost = MathF.Max(0, c.Boost - dt);
        bool spin = c.Spin > 0;
        var kind = CarKind.All[c.Kind]; if (!frozen && c.UltT <= 0) c.Ult = MathF.Min(1, c.Ult + dt / kind.ChargeTime); c.UltT = MathF.Max(0, c.UltT - dt); c.Slip = MathF.Max(0, c.Slip - dt);
        if ((pressed & Btn.Ult) != 0 && c.Ult >= 1 && !spin) { c.Ult = 0; c.UltT = kind.UltTime; o |= Out.Ult; if (c.Kind == CarKind.Agent) { c.Hook = 1; c.HookAt = c.Pos + c.Fwd * 2.6f; c.HookVel = c.Fwd * HookSpeed + c.Vel; } if (c.Kind == CarKind.Police) { c.Nitro = MathF.Min(MaxNitro, c.Nitro + 0.25f * MaxNitro); c.Dry = false; } if (c.Kind == 2) { c.Blades = MathF.Max(c.Blades, kind.UltTime); c.Flat = 0; c.Fix = 0; c.Boost = MathF.Max(c.Boost, 1.3f); c.Vel += c.Fwd * 7; } if (c.Kind == CarKind.Bike) c.Vel += c.Fwd * 5; } // the armoured car mends its tyres and charges
        if (ice != null && c.Metal <= 0 && c.Air < 0.5f) foreach (var q in ice) if (!q.Fire && q.Owner != id && Vector2.DistanceSquared(q.Pos, c.Pos) < q.Size * q.Size)
        {   // oil throws the nose round and takes the grip for a good while
            if (q.Oil && c.Slip < 0.5f) { c.YawRate += (c.Steer == 0 ? ((int)q.Id & 1) * 2 - 1 : MathF.Sign(c.Steer)) * 3.4f; c.Boost = 0; c.Flow = 0; } c.Slip = MathF.Max(c.Slip, q.Oil ? Ice.OilSlip : 0.45f);
        }
        bool slip = c.Slip > 0 && !spin, glaze = Track.Cur.HasIce && !spin && !slip && c.Metal <= 0 && c.Air <= 0 && Track.Cur.Icy[Track.Nearest(c.Pos)]; // glaze: bare ice on the road
        // Burst tyres: less speed and grip, and the car pulls towards the flat side until they are mended.
        if (c.Flat == 0) c.Fix = 0; else { c.Fix = MathF.Max(0, c.Fix - 0.25f * dt); if ((pressed & Btn.Fix) != 0 && (c.Fix += c.Kind == CarKind.Race ? 1 : FixPress) >= 1) { c.Fix = 0; c.Flat &= (byte)(c.Flat - 1); o |= Out.Fixed; } }
        int flats = BitOperations.PopCount(c.Flat), pull = BitOperations.PopCount((uint)(c.Flat & 10)) - BitOperations.PopCount((uint)(c.Flat & 5)); float slow = 0.08f * flats, loose = 0.16f * flats, dull = 0.07f * flats;
        if (c.Kind == CarKind.Bike) { int front = c.Flat & 1, rear = c.Flat >> 2 & 1; pull = 0; slow = 0.05f * front + 0.15f * rear; loose = 0.10f * front + 0.36f * rear; dull = 0.26f * front + 0.04f * rear; } // two wheels in one line: without the front one it hardly steers, without the rear one it is slow and slides
        c.Metal = MathF.Max(0, c.Metal - dt); c.Big = MathF.Max(0, c.Big - dt); if (c.Roll > 0 && (c.Roll -= dt) <= 0) { c.Roll = 0; Give(ref c); if (c.RollItem == Item.Metal) o |= Out.Metal; else if (c.RollItem == Item.Big) o |= Out.Big; }

        float want = Math.Clamp(i.Steer / 127f, -1, 1), rate = MathF.Abs(want) < MathF.Abs(c.Steer) || want * c.Steer < 0 ? 11.5f : (i.B & Btn.Drift) != 0 ? 3.8f : 7.2f; // a slide builds up gently
        c.Steer += Math.Clamp(want - c.Steer, -rate * dt, rate * dt);

        Vector2 fwd = c.Fwd, right = new(-fwd.Y, fwd.X);
        float f = Vector2.Dot(c.Vel, fwd), s = Vector2.Dot(c.Vel, right), thr = spin ? 0 : Math.Clamp(i.Throttle / 127f, -1, 1);

        // Once empty, nitro waits for a proper refill (or a new press). Otherwise a slide would feed it drop by drop and it would stutter on and off.
        if ((i.B & Btn.Nitro) == 0 || c.Nitro >= 0.8f) c.Dry = false;
        bool fire = c.Blazing && !spin, nitro = fire || (i.B & Btn.Nitro) != 0 && c.Nitro > 0 && !c.Dry && !spin, blood = !nitro && Burns(c, i.B) && !frozen;
        if (blood) { nitro = true; if (c.Metal <= 0 && c.Safe <= 0) c.Hp = MathF.Max(MinBurn, c.Hp - 15f * dt); } // the muscle car keeps going on an empty bottle, but it eats itself up
        else if (!fire && nitro && (c.Nitro = MathF.Max(0, c.Nitro - (c.Kind == CarKind.Ice ? 0.9f : 1) * dt)) <= 0) c.Dry = true;
        c.Boosting = (nitro || c.Boost > 0) && !spin;
        bool push = c.Boosting && !nitro, slide = (i.B & Btn.Drift) != 0 && f > 13 && !spin; // boost pads: softer than nitro
        float top = nitro && !spin ? BoostSpeed : push ? 69f : TopSpeed; top *= (1 - slow) * (c.Metal > 0 ? 1.14f : kind.Speed) * (c.Big > 0 ? 1.12f : 1) * (1 + c.Bonus - (nitro ? 0.5f * c.DraftBonus : 0)); // nitro and slipstream add up, but not fully
        if (c.Boosting) thr = 1; else if (slide && thr > 0) thr *= 0.55f; if (slip && thr < 0) thr *= 0.3f; if (glaze && thr < 0) thr *= 0.45f; // ice never slows a car down, it only takes the grip (and most of the brakes)
        if (c.Grind <= 0) c.Heat = MathF.Max(0, c.Heat - dt / 3.5f); if (f > top && thr >= 0) { float ease = thr <= 0 || flats > 0 ? 1.3f : 0.5f - 0.28f * MathF.Min(1, c.Flow); if (slide || c.Heat is > 0.1f and < 0.9f) ease = MathF.Min(ease, 0.5f); f += (top - f) * ease * dt; } // on the gas, speed won by any boost runs out slowly; lifting or braking sheds it
        else if (thr > 0) f += (f < 0 ? 45f : (push ? 58f : c.Boosting ? 62f : 33f * (c.Grind > 0 ? 3 : 1) * kind.Accel * (1 + (c.Kind == CarKind.Race && c.UltT > 0 ? 4f : c.Kind == CarKind.Ambulance && c.UltT > 0 ? 3.2f : c.Kind == CarKind.Bike ? 2.9f : 1.6f) * c.Draft)) * (1 - f * f / (top * top))) * thr * dt;
        else if (thr < 0) f = f > 0.5f ? f + 44f * thr * dt : MathF.Max(-14f, f + 18f * thr * dt);
        if (thr == 0) f *= MathF.Exp(-(spin ? 1.3f : 0.45f) * dt);

        bool drift = (i.B & Btn.Drift) != 0 && f > 13 && !spin;
        // A slide slowly refills nitro and builds up a little speed, both more the longer it is held. Never a push.
        if ((c.Boosting || c.Hook == 2) && f > 30) c.Flow = c.Flow + dt / (push ? 2 : 3) / MathF.Max(1, c.Flow); else if (drift && MathF.Abs(s) > 4 && i.Throttle > 0) c.Flow = c.Flow + dt / 5 / MathF.Max(1, c.Flow); else if (c.Grind > 0) c.Flow = c.Flow + dt / 12 / MathF.Max(1, c.Flow); else if (c.Draft > 0.1f) c.Flow = c.Flow + c.Draft * dt / 7 / MathF.Max(1, c.Flow); else if (c.Flow < 0.3f && i.Throttle > 0 && f > 0.9f * TopSpeed * kind.Speed) c.Flow = MathF.Min(0.3f, c.Flow + dt / 30); else c.Flow = MathF.Max(0, c.Flow - dt / 16 * MathF.Max(1, c.Flow));
        if (!drift) c.Charge = 0;
        else if (MathF.Abs(s) > 4) { c.Charge = MathF.Min(1.5f, c.Charge + dt); if (!nitro) c.Nitro = MathF.Min(MaxNitro, c.Nitro + (0.3f + 0.25f * c.Charge) * dt); }
        c.Drifting = drift;

        // Tyres: bleed off sideways speed, feeding most of it back into forward speed so corners keep flow.
        float s2 = s * MathF.Exp(-(spin ? 1.2f : slip ? 0.5f : glaze ? drift ? 1.1f : 1.5f : drift ? 2.3f : push ? 10.5f : 10f - 4.5f * Math.Clamp((MathF.Abs(s) - 3) / 6, 0, 1)) * (1 - loose) * dt);
        float keep = i.Throttle > 0 && !spin ? 1 : 0.5f; // on the gas a slide keeps its speed all the way through and out of the corner
        f = (f < 0 ? -1 : 1) * MathF.Sqrt(f * f + keep * (s * s - s2 * s2));
        float before = c.Vel.Length(); c.Vel = fwd * f + right * s2;
        if (drift && !c.Boosting)
        {   // A slide holds its speed and gains a little the longer it goes on.
            float now = c.Vel.Length(), hold = i.Throttle <= 0 ? MathF.Min(now, before) : before > top ? MathF.Max(top, before - (before - top) * 0.5f * dt) : before + (MathF.Max(0, 8 * (1 - before / 30)) + 4.5f * MathF.Min(1, c.Flow) * Math.Clamp((top - before) / 4, 0, 1)) * dt; if (now > 1) c.Vel *= hold / now;
        }
        if (slip) { float now = c.Vel.Length(), cap = MathF.Max(before, top); if (now > cap) c.Vel *= cap / now; if (i.Throttle > 0 && now < before && before <= top && now > 1) c.Vel *= before / now; }

        float af = MathF.Abs(f);
        float turn = 2.6f * kind.Turn * MathF.Min(1, af / 9f) * (1 - 0.40f * Math.Clamp((af - 12) / 40f, 0, 1)) * (slip ? 1.7f : glaze ? 1.3f : drift ? 1.12f : push ? 1.2f : 1) * (1 - dull) * (f < 0 ? -1 : 1) * (c.Grind > 0 ? 0 : c.Hop ? 0.8f : c.Air > 0 ? 0.45f : 1);
        c.YawRate += ((spin ? 0 : c.Steer * turn + pull * 0.24f * Math.Clamp(f / 20, 0, 1)) - c.YawRate) * (1 - MathF.Exp(-(slip ? 5f : glaze ? 6.5f : drift ? 4.8f : 12.5f) * dt)); // on ice the nose swings round easily while the car keeps sliding straight on
        c.Yaw = Track.Wrap(c.Yaw + c.YawRate * dt);
        if (c.Boosting && f > 12 && !slip && c.Air <= 0)
        {   // Boosts pull you along the road and away from walls, so a boost never fires you into one.
            int at = Track.Nearest(c.Pos), ah = (at + (int)(f * 0.4f / Track.Step)) % Track.Count; float help = push ? 0.6f : 0.45f, lat0 = Vector2.Dot(c.Pos - Track.P[at], Track.N[at]), wall = Track.Edge(at, lat0) - Track.Half, edge = wall > 3 ? Math.Clamp((MathF.Abs(lat0) - Track.Half - wall + 5) / 4, 0, 1) : Math.Clamp((MathF.Abs(lat0) - Track.Half * 0.35f) / (Track.Half * 0.5f), 0, 1); if (wall > 3) help *= 0.5f; if (Track.Cur.Rail[at, lat0 > 0 ? 1 : 0]) edge = 0; // stay on a boost rail
            float road = MathF.Atan2(Track.T[ah].Y, Track.T[ah].X) - MathF.Sign(lat0) * edge * 0.22f, off = Track.Wrap(road - c.Yaw);
            if (MathF.Abs(off) < 1.2f)
            {
                bool outward = c.Steer * off < 0; c.Yaw = Track.Wrap(c.Yaw + off * (outward ? 3.2f : 5f) * help * dt);
                float vOut = Vector2.Dot(c.Vel, Track.N[at]) * MathF.Sign(lat0); if (vOut > 0) { float sp = c.Vel.Length(); c.Vel -= Track.N[at] * MathF.Sign(lat0) * vOut * (1 - MathF.Exp(-9 * edge * help * dt)); if (c.Vel.LengthSquared() > 1) c.Vel *= sp / c.Vel.Length(); }
            }
        }
        if ((pressed & Btn.Hop) != 0 && !spin)
        {
            int hk = Track.Nearest(c.Pos); float hl = Vector2.Dot(c.Pos - Track.P[hk], Track.N[hk]);
            if (c.Grind > 0) { Off(ref c, hk, hl > 0 ? 1 : -1, 6); o |= Out.Hop; } else if (c.Air <= 0 && f > 5 && Track.Cur.Tilt(hk, hl) < 0.05f) { c.Air = 0.04f; c.Vy = HopSpeed; c.Hop = true; o |= Out.Hop; }
        }
        if ((pressed & Btn.Wave) != 0 && !spin && c.Waves > 0 && c.Grind <= 0)
        {   // up a little and down hard, also out of a hop
            int hk = Track.Nearest(c.Pos); if (c.Air > 0 ? c.Hop && !c.Stomp : Track.Cur.Tilt(hk, Vector2.Dot(c.Pos - Track.P[hk], Track.N[hk])) < 0.05f) { c.Waves--; if (c.Air <= 0) { c.Air = 0.04f; c.Vy = 7.5f; } c.Hop = c.Stomp = true; o |= Out.Hop; }
        }
        if (c.Hook > 0 && (c.UltT <= 0 || spin)) c.Hook = 0;
        if (c.Hook > 0) c.HookAt += c.HookVel * dt;
        if (c.Hook == 2)
        {   // reeled in: fast along the rope, and round into the direction of the road before a wall is reached
            var to = c.HookAt - c.Pos; float l = to.Length(); var dir = l > 0.1f ? to / l : c.Fwd; bool car = c.HookVel != default; if (!car) { int hk = Track.Nearest(c.Pos); dir = Vector2.Normalize(dir * (0.15f + 0.85f * Math.Clamp((l - 16) / 30, 0, 1)) + Track.T[hk] * (1 - Math.Clamp((l - 16) / 30, 0, 1))); }
            float go = car ? MathF.Min(96, c.HookVel.Length() + 42) : 84; c.Vel += (dir * MathF.Max(go, c.Vel.Length() * 0.9f) - c.Vel) * (1 - MathF.Exp(-5 * dt)); c.Yaw = Track.Wrap(c.Yaw + Track.Wrap(MathF.Atan2(dir.Y, dir.X) - c.Yaw) * (1 - MathF.Exp(-9 * dt))); c.Slip = 0;
        }
        if (c.Taken > 0 && c.Air <= 0) { c.Vel += (c.TowVel - c.Vel) * (1 - MathF.Exp(-16 * dt)); c.Yaw = Track.Wrap(c.Yaw + Track.Wrap(c.TowYaw - c.Yaw) * (1 - MathF.Exp(-10 * dt))); c.YawRate = 0; }
        else if (c.Shove != 0 && c.Air <= 0) { var side = Track.N[Track.Nearest(c.Pos)]; float have = Vector2.Dot(c.Vel, side) * MathF.Sign(c.Shove), need = MathF.Abs(c.Shove); if (have < need) c.Vel += side * (MathF.Sign(c.Shove) * (need - have) * (1 - MathF.Exp(-22 * dt))); }
        bool flew = c.Air > 0; Move(ref c, ref o); if (c.Air > 0) flew = true; else c.Stomp = false;

        foreach (var (at, fw, sc) in Track.Cur.Boosts) { var d = c.Pos - at; if (!spin && !flew && MathF.Abs(Vector2.Dot(d, fw)) < 2.1f * sc + 1 && MathF.Abs(d.X * fw.Y - d.Y * fw.X) < 1.8f * sc + 0.5f) c.Boost = MathF.Max(c.Boost, 1.2f); }
        if (c.Metal <= 0 && c.Air < 2) foreach (var (at, r) in Track.Cur.Cols) Solid(ref c, at, r, ref o); // placed objects are solid
        if (strips != null && c.Metal <= 0 && c.Air < 1) foreach (var q in strips) if (q.Block && q.Owner != id) for (int z = -1; z <= 1; z += 2) if (q.HasPost(z)) Solid(ref c, q.Pos + q.Across * q.PostAt(z), Strip.Post, ref o);

        // Walls: slide along them and ease the nose parallel, never stop dead.
        int k = Track.Nearest(c.Pos); float lat = Vector2.Dot(c.Pos - Track.P[k], Track.N[k]), lim = Track.Cur.Tube[k] ? 1e9f : Track.Edge(k, lat) - 1.25f - 0.9f * c.Grown, tilt = Track.Cur.Tilt(k, lat), steep = MathF.Sin(tilt);
        if (!flew) c.Vel -= Track.T[k] * Track.Cur.Slope[k] * 7 * dt; // hills slow you down and speed you up
        if (!flew && steep > 0.02f)
        {   // On a wall: speed keeps the car up, a slow one slides back down. Riding it refills nitro.
            float fast = Math.Clamp((c.Vel.Length() - 16) / 14, 0, 1); var down = Track.N[k] * -MathF.Sign(lat); c.Pos += down * MathF.Min(steep * (1.1f + 13 * (1 - fast)) * dt, MathF.Abs(lat) - Track.Half + 0.3f); lat = Vector2.Dot(c.Pos - Track.P[k], Track.N[k]);
        }
        if (!flew && steep > 0.05f && !spin)
        {   // Climbing costs a little speed. Coming down gives back more, and some of it stays as momentum.
            float drop = -Vector2.Dot(c.Vel, Track.N[k]) * MathF.Sign(lat) * steep, sp = c.Vel.Length(); if (sp > 12) { c.Vel *= 1 + (drop > 0 ? 0.95f : 0.22f) * drop * dt / sp; if (drop > 0) c.Flow += drop * 0.045f * dt / MathF.Max(1, c.Flow); }
        }
        if (!flew && tilt > 0.3f && f > 20 && !nitro) c.Nitro = MathF.Min(MaxNitro, c.Nitro + 0.55f * dt);
        bool rail = !flew && Track.Cur.Rail[k, lat > 0 ? 1 : 0]; if (rail && !spin && f > 12 && MathF.Abs(lat) > Track.Half - 2.5f) c.Boost = MathF.Max(c.Boost, 0.7f);
        if (flew) { }
        else if (rail && MathF.Abs(lat) > lim)
        {   // a boost rail guides the car along without costing speed
            var n = Track.N[k] * MathF.Sign(lat); c.Pos -= n * (MathF.Abs(lat) - lim); float vn = Vector2.Dot(c.Vel, n), sp = c.Vel.Length(); if (vn > 0) { c.Vel -= n * vn; float left = c.Vel.Length(); if (left > 1) c.Vel *= sp / left; float da = Track.Wrap(MathF.Atan2(c.Vel.Y, c.Vel.X) - c.Yaw); if (MathF.Abs(da) < 1.5f) c.Yaw = Track.Wrap(c.Yaw + da * 0.15f); }
        }
        else if (MathF.Abs(lat) > lim && lim > Track.Half - 1) c.Pos -= Track.N[k] * (MathF.Sign(lat) * (MathF.Abs(lat) - lim) * (1 - MathF.Exp(-14 * dt))); // the rim never grabs: Move has already turned the car along it
        else if (MathF.Abs(lat) > lim)
        {
            var n = Track.N[k] * MathF.Sign(lat);
            c.Pos -= n * (MathF.Abs(lat) - lim);
            float vn = Vector2.Dot(c.Vel, n);
            if (vn > 0)
            {
                c.Vel -= n * vn * 1.15f; c.Vel *= 1 - MathF.Min(0.22f, vn * 0.011f);
                float ta = MathF.Atan2(Track.T[k].Y, Track.T[k].X), da = Track.Wrap(ta - c.Yaw);
                if (MathF.Abs(da) > MathF.PI / 2) da = Track.Wrap(da + MathF.PI);
                c.Yaw = Track.Wrap(c.Yaw + da * 0.1f);
                c.Crash = MathF.Max(c.Crash, vn); if (vn > 6) { o |= Out.Wall; c.Flow *= 0.4f; }
            }
        }

        if (c.Kind == CarKind.Taxi && !frozen)
        {   // clean driving pays: after a while without a bump the nitro fills up by itself
            if (c.Crash > 3 || spin || c.Taken > 0) c.Calm = 0; else if (c.Vel.Length() > 15) c.Calm = MathF.Min(CalmTime, c.Calm + dt); if (c.Calm >= CalmTime && !nitro) c.Nitro = MathF.Min(MaxNitro, c.Nitro + CalmNitro * dt);
        }
        if (!spin && (i.B & Btn.Fire) != 0 && c.Ammo > 0 && c.FireCd <= 0) { c.Ammo--; c.FireCd = 0.11f; o |= Out.Shot; }
        else if (c.Kind == CarKind.Agent)
        {   // two small guns in the nose, always on board: straight ahead only, and they reload by themselves
            if (!spin && (i.B & Btn.Fire) != 0 && c.Ammo == 0 && c.FireCd <= 0 && c.Mag >= 1) { c.Mag -= 1; c.FireCd = 0.09f; o |= Out.Guns; } else if (c.FireCd <= 0) c.Mag = MathF.Min(MagSize, c.Mag + 6 * dt);
        }
        if (!spin && (pressed & Btn.Mine) != 0 && c.Mines > 0) { c.Mines--; o |= Out.Mine; }
        if (!spin && (pressed & Btn.Shield) != 0 && c.Shields > 0) { c.Shields--; o |= Out.Shield; }
        if (!spin && (pressed & Btn.Strip) != 0 && c.Strips > 0) { c.Strips--; o |= Out.Strip; }
        if (!spin && (pressed & Btn.Oil) != 0 && c.Oils > 0) { c.Oils--; o |= Out.Oil; }
        if (!spin && (pressed & Btn.Rocket) != 0 && c.Rockets > 0) { c.Rockets--; o |= Out.Rocket; }
        return o;
    }
}

public sealed class Racer
{
    public int Id; public string Name = ""; public Car S; public Vector2 PrevPos; public float PrevYaw, PrevY, PrevLean; public bool PrevAir;
    public void Was(float back = 0) { PrevPos = S.Pos - S.Vel * back; PrevYaw = S.Yaw; PrevY = Track.Cur.Level(S.Pos) + S.Air - S.Vy * back; PrevLean = S.Lean; PrevAir = S.Air > 0; }
    public CInput In; public Brain? Brain; public bool Bot => Brain != null;
    public float CrashCd; public int Ping, Wrecks, LastHitBy = -1, Place, FinishPlace, LapsDone;
    public byte Kind; public readonly byte[] TyreHits = new byte[4];
    public readonly List<Vector2> Wake = new(); /* where it has just driven, newest last */ public int HookOn = -1; public float Burn, BurnNext; public int BurnBy = -1; // on fire for this much longer, next damage in, who lit it
    public float LastHitAge, Respawn, Progress, LastAlong, FinishTime;
    public Vector2 Seat; public float FareNext; public int ShoveTo; public float WayNext; // taxi: where the passenger sits, in the taxi's own directions, and when the next damage is due; which way this car makes room for an ambulance
    public Brain? Auto; // drives the car after the finish line
}

/// <summary>The authoritative race. Runs only on the PC of the player who hosts.</summary>
public sealed class World
{
    public const int Max = 8, ShotRange = 75; public const float BulletSpeed = 105, BulletLife = 0.75f; public readonly List<Bullet> Bullets = new(); public readonly List<Dome> Domes = new(); public readonly List<Ice> Ices = new(); public readonly List<Strip> Strips = new();
    public readonly Racer?[] Racers = new Racer?[Max];
    public readonly float[] PadTimer = new float[32];
    public readonly List<Kit> Kits = new(); /// <summary>Bots take random cars instead of always the same ones.</summary>
    public bool Mixed;
    public readonly List<Mine> Mines = new(); public readonly List<Rocket> Rockets = new(); public const float RocketSpeed = 115;
    public readonly List<GameEvent> Events = new();
    public readonly Random Rng;
    public Phase Phase; public float PhaseTime, RaceTime, EndTimer; public int Laps = 3; public uint Tick;
    /// <summary>How fast the whole game runs: cars, shots, bots and timers alike. Chosen before the race.</summary>
    public static readonly (string name, float speed)[] Paces = [("RELAXED", 0.8f), ("NORMAL", 1), ("FAST", 1.3f), ("INSANE", 1.6f)]; public int Pace = 1; public float Speed => Paces[Pace].speed;
    /// <summary>How good the bots are. Chosen before the race. Hard drives and shoots at full strength, the others also ease off when they lead the players.</summary>
    public static readonly BotLevel[] Levels = [new("EASY", 0.86f, 43, 66, 3.2f, 2.6f, 1.6f, 0.35f, 0, 5), new("NORMAL", 0.94f, 47.5f, 74, 2.2f, 1.7f, 0.7f, 0.65f, 0.15f, 4), new("HARD", 1, 51, 99, 1.6f, 1, 0, 1, 0.4f, 0)]; public int Level = 1; public BotLevel Bots => Levels[Level]; public float Lead = -1e9f;
    uint evId; ushort kitId, mineId, rocketId, domeId, iceId, stripId; int lastBeep, finished;
    static readonly string[] BotNames = { "Waffle", "Bonk", "Pixel", "Turbo", "Noodle", "Biscuit", "Gizmo", "Pogo" };

    public World(int? seed = null) => Rng = seed is int s ? new Random(s) : new Random();
    public IEnumerable<Racer> All => Racers.Where(r => r != null)!;
    public bool Frozen => Phase == Phase.Countdown;

    public Racer? Add(string name, bool bot)
    {
        int id = Array.FindIndex(Racers, p => p == null);
        if (id < 0 && !bot && All.LastOrDefault(r => r.Bot) is { } b) id = b.Id;
        if (id < 0) return null;
        if (bot) name = BotNames.First(n => All.All(r => r.Name != n));
        var p = Racers[id] = new Racer { Id = id, Name = name, Brain = bot ? new Brain(Rng) : null, Kind = (byte)(bot ? id % CarKind.All.Length : 0) };
        if (bot && Mixed) Deal(p);
        Grid(p);
        if (Phase != Phase.Lobby)
        {   // Joined mid-race: start from the back of the pack.
            var last = All.Where(r => r != p).OrderBy(r => r.Progress).FirstOrDefault();
            if (last != null) { p.Progress = MathF.Max(-10, last.Progress - 12); PutOnTrack(p); }
        }
        return p;
    }
    public void Remove(int id) => Racers[id] = null;
    public void SetBots(int n)
    {
        n = Math.Clamp(n, 0, Max - All.Count(p => !p.Bot));
        while (All.Count(p => p.Bot) > n) Remove(All.Last(p => p.Bot).Id);
        while (All.Count(p => p.Bot) < n && Add("", true) != null) { }
    }

    void Grid(Racer p)
    {
        float along = -8 - p.Id / 2 * 8 - p.Id % 2 * 3; int i = (int)MathF.Round(along / Track.Step);
        i = (i % Track.Count + Track.Count) % Track.Count;
        p.S = Fresh(i, (p.Id % 2 * 2 - 1) * 3.5f, p.S.Prev); p.S.Kind = p.Kind; Array.Clear(p.TyreHits);
        p.Progress = along; p.LastAlong = Track.Along(p.S.Pos); p.LapsDone = 0; p.FinishPlace = 0; p.FinishTime = 0; p.Wrecks = 0; p.Auto = null; p.LastHitBy = -1;
        Settle(p);
    }
    /// <summary>A wrecked car comes back almost at once, already at speed but a good way back, so that being wrecked costs places.</summary>
    public const float BackBy = 120;
    /// <summary>For automated checks: put a car somewhere along the lap, or wreck it.</summary>
    public void Move(int id, float part) { var p = Racers[id]!; p.Progress = part * Track.Length; PutOnTrack(p); p.S.Vel = p.S.Fwd * 40; }
    public void Kill(int id) { var p = Racers[id]!; p.S.Safe = 0; p.S.Metal = 0; Damage(p, -1, 999); }
    void PutOnTrack(Racer p)
    {
        int i = (int)MathF.Round(p.Progress / Track.Step); i = (i % Track.Count + Track.Count) % Track.Count;
        float ult = p.S.Ult; p.S = Fresh(i, Track.Cur.Safe(i), p.S.Prev); p.S.Ult = ult; p.S.Kind = p.Kind; Array.Clear(p.TyreHits); p.S.Safe = 2; p.S.Vel = p.S.Fwd * (Track.Cur.Broken(i) ? 44 : 15); p.LastAlong = Track.Along(p.S.Pos); p.LastHitBy = -1;
        Settle(p);
    }
    static void Settle(Racer p) => p.Was();
    static Car Fresh(int i, float lat, Btn prev) => new()
    { Alive = true, Hp = 100, Prev = prev, Nitro = 2.5f, Mag = Drive.MagSize, Pos = Track.P[i] + Track.N[i] * lat, Yaw = MathF.Atan2(Track.T[i].Y, Track.T[i].X) };

    /// <summary>Gives a bot a random car that nobody else has.</summary>
    void Deal(Racer p) { var free = Enumerable.Range(0, CarKind.All.Length).Where(k => All.All(r => r == p || r.Kind != k)).ToArray(); p.Kind = (byte)free[Rng.Next(free.Length)]; }
    public void StartRace()
    {
        if (Phase != Phase.Lobby) return;
        Mines.Clear(); Kits.Clear(); Rockets.Clear(); Bullets.Clear(); Domes.Clear(); Ices.Clear(); Strips.Clear(); Array.Clear(PadTimer); finished = 0; RaceTime = 0; EndTimer = -1;
        if (Mixed) foreach (var p in All) if (p.Bot) Deal(p); // now it is known what the players drive
        foreach (var p in All) Grid(p);
        Phase = Phase.Countdown; PhaseTime = 3.5f * Speed; lastBeep = 4;
    }
    public void SetTrack(TrackDef d) { if (Phase != Phase.Lobby) return; Track.Load(d); Array.Clear(PadTimer); ToLobby(); }
    void ToLobby() { Phase = Phase.Lobby; Mines.Clear(); Kits.Clear(); Rockets.Clear(); Bullets.Clear(); Domes.Clear(); Ices.Clear(); Strips.Clear(); foreach (var p in All) Grid(p); }

    public void Emit(Ev t, Vector2 pos, int a = 255, int b = 255) =>
        Events.Add(new GameEvent { Id = ++evId, Type = t, Pos = pos, A = (byte)a, B = (byte)b });

    public void Step()
    {
        const float dt = Drive.Dt;
        Tick++;
        for (int i = 0; i < Events.Count; i++) { var e = Events[i]; e.Age += dt; Events[i] = e; }
        Events.RemoveAll(e => e.Age > (e.Type is Ev.Shot or Ev.Hit ? 0.15f : 0.6f));

        float lead = -1e9f; foreach (var p in All) if (!p.Bot && p.FinishPlace == 0) lead = MathF.Max(lead, p.Progress); Lead = lead;
        StepTaxis(dt); StepWay();
        foreach (var p in All)
        {
            p.Was(); p.LastHitAge += dt;
            if (!p.S.Alive) { if ((p.Respawn -= dt) <= 0) { if (Phase == Phase.Racing) p.Progress = MathF.Max(-10, p.Progress - BackBy); PutOnTrack(p); if (Phase == Phase.Racing) p.S.Vel = p.S.Fwd * 44; } continue; }
            if (!float.IsFinite(p.S.Pos.X + p.S.Pos.Y + p.S.Yaw + p.S.Vel.X + p.S.Vel.Y + p.S.Air)) PutOnTrack(p); // whatever went wrong, nobody may vanish from the race
            var brain = p.Brain ?? p.Auto;
            if (brain != null) p.In = brain.Think(p, this);
            if (Phase == Phase.Lobby && p.S.Kind != p.Kind) { p.S.Kind = p.Kind; p.S.UltT = 0; }
            if (p.Bot && Phase == Phase.Racing && p.FinishPlace == 0 && lead - p.Progress > 12) p.S.Nitro = MathF.Min(Drive.MaxNitro, p.S.Nitro + Bots.CatchUp * Drive.Dt); // bots that fell behind the leading player get a little nitro to close up
            p.S.Crash = 0; p.CrashCd -= Drive.Dt; var o = Drive.Step(ref p.S, p.In, Frozen, Ices, p.Id, Strips);
            if (p.S.Taken > 0 && p.S.Crash > 5 && p.CrashCd <= 0) { float hurt = Math.Clamp((p.S.Crash - 3) * 1.7f, 5, 38); int cab = p.S.Taken - 1; p.CrashCd = 0.5f; Emit(Ev.Crash, p.S.Pos, p.Id, (int)hurt); Damage(p, cab, hurt); if (!p.S.Alive) continue; } // the taxi drives its passenger into something
            if (p.S.Kind == CarKind.Ambulance && p.LastHitAge > 2 && p.S.Hp < 100 && Phase == Phase.Racing) p.S.Hp = MathF.Min(100, p.S.Hp + HealRate * dt);
            if (p.S.Crash > CrashFrom && p.CrashCd <= 0 && p.S.Alive) { float hurt = CrashDamage(p.S.Crash); p.CrashCd = 0.5f; Emit(Ev.Crash, p.S.Pos, p.Id, (int)hurt); Damage(p, p.Id, hurt); if (!p.S.Alive) continue; }
            if ((o & Drive.Out.Fell) != 0) { p.S.Safe = 0; p.S.Metal = 0; Damage(p, p.Id, 999); if (!p.S.Alive) continue; }
            if ((o & Drive.Out.Jump) != 0) { p.Was(dt); Emit(Ev.Jump, p.S.Pos, p.Id); } if ((o & Drive.Out.Round) != 0) p.PrevPos = p.S.Pos - p.S.Vel * dt; if ((o & Drive.Out.Land) != 0) Emit(Ev.Land, p.S.Pos, p.Id);
            if ((o & Drive.Out.Hop) != 0) Emit(Ev.Hop, p.S.Pos, p.Id); if ((o & Drive.Out.Grind) != 0) Emit(Ev.Grind, p.S.Pos, p.Id); StepHook(p);
            if ((o & Drive.Out.Fixed) != 0) { for (int q = 0; q < 4; q++) if ((p.S.Flat >> q & 1) == 0) p.TyreHits[q] = 0; Emit(Ev.Fixed, p.S.Pos, p.Id); }
            if ((o & Drive.Out.Strip) != 0) Lay(new Strip { Pos = p.S.Pos - p.S.Fwd * 3.8f, Yaw = p.S.Yaw, Half = Strip.ItemHalf, Owner = (byte)p.Id });
            if ((o & Drive.Out.Oil) != 0) { if (Ices.Count >= 320) Ices.RemoveAt(0); Ices.Add(new Ice { Id = ++iceId, Pos = p.S.Pos - p.S.Fwd * 5.5f, Owner = (byte)p.Id, Oil = true }); Emit(Ev.Oil, p.S.Pos - p.S.Fwd * 3, p.Id); }
            if ((o & Drive.Out.Metal) != 0) Emit(Ev.Metal, p.S.Pos, p.Id); if ((o & Drive.Out.Big) != 0) Emit(Ev.Big, p.S.Pos, p.Id); if ((o & Drive.Out.Wave) != 0) Quake(p);
            if ((o & Drive.Out.Shot) != 0) Shoot(p); if ((o & Drive.Out.Guns) != 0) Shoot(p, true);
            if ((o & Drive.Out.Mine) != 0 && Mines.Count < 24)
            {
                var at = p.S.Pos - p.S.Fwd * 3.6f;
                Mines.Add(new Mine { Id = ++mineId, Pos = at, Owner = (byte)p.Id }); Emit(Ev.MineDrop, at, p.Id);
            }
            if ((o & Drive.Out.Rocket) != 0) Launch(p);
            if ((o & Drive.Out.Ult) != 0) { Emit(Ev.Ult, p.S.Pos, p.Id, p.S.Kind); if (p.S.Kind == 1) Roadblock(p); if (p.S.Kind == 2) Array.Clear(p.TyreHits); }
            if (p.S.UltT > 0) Ultimate(p);
            if ((o & Drive.Out.Shield) != 0) { Domes.RemoveAll(q => q.Owner == p.Id); Domes.Add(new Dome { Id = ++domeId, Owner = (byte)p.Id, Pos = p.S.Pos, Hp = Dome.MaxHp }); Emit(Ev.Dome, p.S.Pos, p.Id); }
            float a = Track.Along(p.S.Pos), d = a - p.LastAlong;
            if (d > Track.Length / 2) d -= Track.Length; else if (d < -Track.Length / 2) d += Track.Length;
            p.LastAlong = a; p.Progress += d;
            if (Phase == Phase.Racing && p.FinishPlace == 0 && p.Progress >= (p.LapsDone + 1) * Track.Length)
            {
                p.LapsDone++;
                if (p.LapsDone < Laps) Emit(Ev.Lap, p.S.Pos, p.Id, p.LapsDone + 1);
                else { p.FinishPlace = ++finished; p.FinishTime = RaceTime; if (!p.Bot) p.Auto = new Brain(Rng); Emit(Ev.Finish, p.S.Pos, p.Id, p.FinishPlace); }
            }
        }
        Bump(); StepDraft(dt); StepFire(dt);
        for (int k = Ices.Count - 1; k >= 0; k--) { var q = Ices[k]; q.Age += dt; if (q.Age > q.Lasts) Ices.RemoveAt(k); else Ices[k] = q; }
        for (int k = Domes.Count - 1; k >= 0; k--) { var d = Domes[k]; d.Age += dt; bool on = Racers[d.Owner] is { S.Alive: true }; if (on) d.Pos = Racers[d.Owner]!.S.Pos; Domes[k] = d; if (d.Age > Dome.Life || d.Hp <= 0 || !on) { Domes.RemoveAt(k); Emit(Ev.Pop, d.Pos); } }
        StepStrips(dt);
        StepBullets(dt);
        StepMines(dt); StepKits(dt);
        StepRockets(dt);
        StepPads(dt);
        int place = 0;
        foreach (var p in All.OrderBy(p => p.FinishPlace == 0 ? 99 : p.FinishPlace).ThenByDescending(p => p.Progress)) p.Place = ++place;
        StepPhase(dt);
    }

    public const float DraftReach = 120, DraftReachUlt = 280, WakeStep = 2;
    public static float Reach(in Car c) => c.Kind == CarKind.Race && c.UltT > 0 ? DraftReachUlt : DraftReach;
    /// <summary>Slipstream: whoever drives where another car has just been is pulled along, strongest right behind it and still a little far back.</summary>
    void StepDraft(float dt)
    {
        foreach (var o in All)
        {
            var w = o.Wake; if (!o.S.Alive) { w.Clear(); continue; } if (w.Count > 0 && Vector2.DistanceSquared(w[^1], o.S.Pos) > 400) w.Clear();
            if (w.Count == 0 || Vector2.DistanceSquared(w[^1], o.S.Pos) >= WakeStep * WakeStep) { w.Add(o.S.Pos); if (w.Count > DraftReachUlt / WakeStep) w.RemoveAt(0); }
        }
        foreach (var p in All)
        {
            if (p.S.Kind == CarKind.Ambulance && p.S.UltT > 0 && p.S.Alive) { float way = All.Any(o => o.S.Shove != 0) ? 1 : 0.7f; if (p.Bot) way *= 0.35f; p.S.Draft += (way - p.S.Draft) * (1 - MathF.Exp(-7 * dt)); continue; } // its own stream of air runs ahead of it, stronger while somebody is making room
            bool ult = p.S.Kind == CarKind.Race && p.S.UltT > 0; float best = ult && p.S.Alive ? 0.3f : 0, reach = Reach(p.S), wide = ult ? 7 : 3.8f; // the ultimate finds air to ride in everywhere, and far more of it behind a car
             if (p.S.Alive && p.S.Vel.Length() > 16 && Phase != Phase.Countdown) foreach (var o in All)
            {
                if (o == p || !o.S.Alive || o.S.Vel.Length() < 16) continue; var w = o.Wake; float d = 2; for (int q = w.Count - 2; q > 0 && d < reach; q--)
                {
                    d += WakeStep; float off = Vector2.DistanceSquared(w[q], p.S.Pos); if (off > wide * wide || d < 5) continue; var dir = w[q + 1] - w[q]; if (Vector2.Dot(dir, p.S.Vel) < 0.7f * dir.Length() * p.S.Vel.Length()) continue;
                    best = MathF.Max(best, (ult ? MathF.Min(1, 1.6f * MathF.Sqrt(1 - d / reach)) : MathF.Sqrt(1 - d / reach)) * Math.Clamp((wide - MathF.Sqrt(off)) / 1.5f, 0, 1));
                }
            }
            bool bike = p.S.Kind == CarKind.Bike; if (bike) { best *= 0.55f; foreach (var o in All) if (o != p) best = MathF.Max(best, Brush(p.S, o.S)); } // behind a car it gets the same pull as everybody, close beside one far more
            if (p.Bot) best *= 0.25f; p.S.Draft += (best - p.S.Draft) * (1 - MathF.Exp(-(best > p.S.Draft ? ult || bike ? 9f : 4.5f : bike ? 1.1f : 2.2f) * dt)); if (best == 0 && p.S.Draft < 0.005f) p.S.Draft = 0;
        }
    }
    /// <summary>How close the motorcycle passes: 1 right beside another car, 0 from a lane away. Both have to go the same way.</summary>
    public static float Brush(in Car me, in Car o)
    {
        if (!me.Alive || !o.Alive || me.Air > 1 || o.Vel.Length() < 10 || me.Vel.Length() < 16 || Vector2.Dot(me.Vel, o.Vel) < 0.7f * me.Vel.Length() * o.Vel.Length()) return 0;
        var d = me.Pos - o.Pos; var f = o.Fwd; float along = MathF.Abs(Vector2.Dot(d, f)), side = MathF.Abs(d.X * f.Y - d.Y * f.X); return side < 1.2f ? 0 : Math.Clamp((6.2f - side) / 2.4f, 0, 1) * Math.Clamp((8 - along) / 3, 0, 1);
    }
    public const float TaxiReach = 15, FareEvery = 0.5f, FareDamage = 2.5f, HealRate = 2.5f, WayAhead = 75, WayHalf = 4.4f, WayEvery = 0.5f, WayDamage = 2; // in the lane of an ambulance: this much at once, then again and again
    /// <summary>No lock where the road is about to break away: nobody should fall because somebody else was steering.</summary>
    static bool Gap(Vector2 at) { int k = Track.Nearest(at), n = Track.Count; for (int q = -4; q < 60 / Track.Step; q++) if (Track.Cur.Broken(((k + q) % n + n) % n)) return true; return false; }
    bool Lockable(Racer p, Racer o) => o != p && o.S.Alive && o.S.Taken == 0 && o.S.Fare == 0 && o.S.Safe <= 0 && o.S.Metal <= 0 && o.S.Air < 0.5f && o.S.Grind <= 0 && !o.S.High && o.FinishPlace == 0 && !Domes.Any(d => d.Owner == o.Id);
    /// <summary>The taxi's ultimate: the nearest car inside the yellow circle becomes a passenger. It then moves exactly like the taxi, wherever that goes.</summary>
    void StepTaxis(float dt)
    {
        foreach (var p in All)
        {
            ref var c = ref p.S; if (c.Fare == 0 && (c.Kind != CarKind.Taxi || c.UltT <= 0 || !c.Alive)) continue;
            if (c.Fare == 0)
            {
                if (c.UltT <= Drive.RideTime) { c.UltT = 0; c.Ult = 0.5f; Emit(Ev.DropOff, c.Pos, p.Id, 255); continue; } // nobody came: half of it is left for the next try
                Racer? best = null; float near = TaxiReach; if (c.Air < 0.5f && !Gap(c.Pos)) foreach (var o in All) if (Lockable(p, o)) { float l = Vector2.Distance(Track.Cur.Beside(o.S.Pos, c.Pos), c.Pos); if (l < near && !Gap(o.S.Pos)) { near = l; best = o; } }
                if (best == null) continue; var d = Track.Cur.Beside(best.S.Pos, c.Pos) - c.Pos; var f0 = c.Fwd; p.Seat = new(Vector2.Dot(d, f0), Vector2.Dot(d, new(-f0.Y, f0.X))); p.FareNext = FareEvery; c.Fare = (byte)(best.Id + 1); c.UltT = Drive.RideTime; best.S.Taken = (byte)(p.Id + 1); best.S.Boost = 0; best.S.Hook = 0; Emit(Ev.Ride, best.S.Pos, p.Id, best.Id);
            }
            var g = Racers[c.Fare - 1]; var at = g == null ? default : Track.Cur.Beside(g.S.Pos, c.Pos); bool on = g != null && g.S.Alive && g.S.Taken == p.Id + 1;
            if (!on || !c.Alive || c.UltT <= 0 || c.Kind != CarKind.Taxi || g!.S.Metal > 0 || p.FinishPlace > 0 || Vector2.Distance(at, c.Pos) > 20 || Gap(c.Pos) || Gap(g.S.Pos))
            { if (on) { g!.S.Taken = 0; if (g.S.Alive) Emit(Ev.DropOff, g.S.Pos, p.Id, g.Id); } c.Fare = 0; c.UltT = 0; continue; }
            // It is drawn in close: beside the taxi, or in front of or behind it.
            var s = p.Seat; var to = MathF.Abs(s.X) > 4 ? new Vector2(MathF.Sign(s.X) * 5.6f, Math.Clamp(s.Y, -1.5f, 1.5f)) : new Vector2(Math.Clamp(s.X, -1.5f, 1.5f), (s.Y < 0 ? -1 : 1) * 2.9f); p.Seat += (to - s) * (1 - MathF.Exp(-3 * dt));
            var f = c.Fwd; var r = new Vector2(-f.Y, f.X); var arm = f * p.Seat.X + r * p.Seat.Y; var v = c.Vel + new Vector2(-arm.Y, arm.X) * c.YawRate + (c.Pos + arm - at) * 7; float l2 = v.Length(); if (l2 > 110) v *= 110 / l2; g.S.TowVel = v; g.S.TowYaw = c.Yaw;
            if ((p.FareNext -= dt) <= 0) { p.FareNext += FareEvery; Damage(g, p.Id, FareDamage); }
        }
        foreach (var o in All) if (o.S.Taken > 0 && (Racers[o.S.Taken - 1] is not { } cab || cab.S.Fare != o.Id + 1)) o.S.Taken = 0;
    }
    /// <summary>The ambulance's ultimate: whoever is in its lane ahead is moved over to the side, like traffic that makes room for a siren.</summary>
    void StepWay()
    {
        foreach (var o in All) { o.S.Shove = 0; o.WayNext = MathF.Max(0, o.WayNext - Drive.Dt); }
        foreach (var p in All)
        {
            if (p.S.Kind != CarKind.Ambulance || p.S.UltT <= 0 || !p.S.Alive) continue; float a = Track.Along(p.S.Pos), my = Side(p.S.Pos);
            foreach (var o in All)
            {
                if (o == p || !o.S.Alive || o.S.Taken > 0 || o.S.Safe > 0 || o.S.Metal > 0 || o.S.Air > 0.5f || o.S.Grind > 0 || Domes.Any(d => d.Owner == o.Id)) { o.ShoveTo = 0; continue; }
                float ahead = Track.Along(o.S.Pos) - a; if (ahead > Track.Length / 2) ahead -= Track.Length; else if (ahead < -Track.Length / 2) ahead += Track.Length; float his = Side(o.S.Pos), off = his - my;
                if (ahead < -2 || ahead > WayAhead || MathF.Abs(off) > WayHalf || Track.Cur.Broken(Track.Nearest(o.S.Pos))) { o.ShoveTo = 0; continue; }
                if (o.ShoveTo == 0) { o.ShoveTo = off < 0 ? -1 : 1; if (MathF.Abs(my + o.ShoveTo * WayHalf) > Track.Half - 1.2f) o.ShoveTo = my > 0 ? -1 : 1; } // over to where there is room
                o.S.Shove = o.ShoveTo * Math.Clamp((WayHalf + 1 - off * o.ShoveTo) * 3, 4, 15); if (o.WayNext <= 0) { o.WayNext = WayEvery; Damage(o, p.Id, WayDamage); }
            }
        }
        static float Side(Vector2 at) { int k = Track.Nearest(at); return Vector2.Dot(at - Track.P[k], Track.N[k]); }
    }
    void StepKits(float dt)
    {
        for (int k = Kits.Count - 1; k >= 0; k--)
        {
            var q = Kits[k]; q.Age += dt; Kits[k] = q; if (q.Age > Kit.Life) { Kits.RemoveAt(k); continue; } if (q.Age < 0.4f) continue;
            foreach (var p in All) if (p.S.Alive && p.S.Air < 1.5f && (p.S.Hp < 99.5f || p.S.Flat != 0) && Vector2.DistanceSquared(p.S.Pos, q.Pos) < Kit.Reach * Kit.Reach * p.S.Size * p.S.Size)
            { float was = p.S.Hp; p.S.Hp = MathF.Min(100, was + Kit.Heals); p.S.Flat = 0; p.S.Fix = 0; Array.Clear(p.TyreHits); Kits.RemoveAt(k); Emit(Ev.Heal, q.Pos, p.Id, (int)(p.S.Hp - was)); break; }
        }
    }
    public const float BurnTime = 1.2f, BurnEvery = 0.25f, BurnDamage = 4;
    /// <summary>Whoever drives into the fire trail burns as long as it touches the flames and a moment longer.</summary>
    void StepFire(float dt)
    {
        foreach (var p in All)
        {
            if (!p.S.Alive || p.S.Safe > 0 || p.S.Metal > 0) { p.Burn = 0; continue; }
            if (p.S.Air < 0.5f && !Domes.Any(d => d.Owner == p.Id)) foreach (var q in Ices) if (q.Fire && q.Owner != p.Id && Vector2.DistanceSquared(q.Pos, p.S.Pos) < (q.Size + 0.9f) * (q.Size + 0.9f)) { if (p.Burn <= 0) p.BurnNext = 0; p.Burn = BurnTime; p.BurnBy = q.Owner; break; }
            if (p.Burn <= 0) continue; p.Burn -= dt; if ((p.BurnNext -= dt) > 0) continue; p.BurnNext = BurnEvery; Damage(p, p.BurnBy, BurnDamage);
        }
    }
    /// <summary>The agent's hook: flies straight ahead, grabs the first car or wall and lets go shortly before the car gets there.</summary>
    void StepHook(Racer p)
    {
        if (p.S.Hook == 0) { p.HookOn = -1; return; } var at = p.S.HookAt; var to = at - p.S.Pos; float l = to.Length(); void Miss() { p.S.Hook = 0; p.S.UltT = 0; p.S.Ult = 0.5f; }
        if (p.S.Hook == 1)
        {
            var step = (p.S.HookVel - p.S.Vel) * Drive.Dt; var from = at - step; Racer? hit = null; float bd = 1e9f; foreach (var o in All) if (o != p && o.S.Alive && o.S.Air < 3) { float t = Math.Clamp(Vector2.Dot(o.S.Pos - from, step) / step.LengthSquared(), 0, 1), d = Vector2.Distance(from + step * t, o.S.Pos); if (d < 2.9f && d < bd) { bd = d; hit = o; } }
            if (hit != null) { if (Domes.Any(q => q.Owner == hit.Id)) { Emit(Ev.Block, at, p.Id, Domes.Find(q => q.Owner == hit.Id).Id & 255); Miss(); return; } p.HookOn = hit.Id; }
            else
            {
                int k = Track.Nearest(at); float lat = Vector2.Dot(at - Track.P[k], Track.N[k]), lim = Track.Edge(k, lat); bool wall = !Track.Cur.Tube[k] && MathF.Abs(lat) > lim - 0.3f, post = Track.Cur.Cols.Any(q => Vector2.DistanceSquared(q.at, at) < (q.r + 1.5f) * (q.r + 1.5f));
                if (!wall && !post) { if (p.S.UltT <= 0.02f) Miss(); return; } if (l < 20) { Miss(); return; } p.HookOn = -1; if (wall) p.S.HookAt -= Track.N[k] * (MathF.Sign(lat) * (MathF.Abs(lat) - lim + 0.3f));
            }
            p.S.Hook = 2; p.S.UltT = 2.4f; p.S.HookVel = default; Emit(Ev.Hook, p.S.HookAt, p.Id, p.HookOn < 0 ? 255 : p.HookOn);
        }
        p.CrashCd = MathF.Max(p.CrashCd, 0.7f); if (p.HookOn < 0) { if (l < 15 || Vector2.Dot(to, p.S.Vel) < 0) { p.S.Hook = 0; p.S.UltT = 0; } return; }
        if (Racers[p.HookOn] is not { S.Alive: true } prey) { p.S.Hook = 0; p.S.UltT = 0; return; }
        if (Track.Cur.HasWalls) { var b = Track.Cur.Beside(prey.S.Pos, p.S.Pos); p.S.HookAt = b; } else p.S.HookAt = prey.S.Pos; p.S.HookVel = prey.S.Vel == default ? new(0.01f, 0) : prey.S.Vel; to = p.S.HookAt - p.S.Pos; l = to.Length();
        if (l < 8) { p.S.Hook = 0; p.S.UltT = 0; p.S.Vel = prey.S.Vel + to / MathF.Max(l, 0.1f) * 15; } // right on the bumper, a little faster: the rest is a ram
    }

    void Lay(Strip s) { if (Strips.Count >= 10) Strips.RemoveAt(0); s.Id = ++stripId; Strips.Add(s); Emit(Ev.Strip, s.Pos, s.Owner, s.Block ? 1 : 0); }
    /// <summary>The police ultimate: spikes from wall to wall behind the car. Only one gap is safe.</summary>
    void Roadblock(Racer p)
    {
        int n = Track.Count, i = ((Track.Nearest(p.S.Pos) - (int)(6 / Track.Step)) % n + n) % n; float half = Track.Half - 0.2f, room = MathF.Max(0, half - Strip.GapHalf - 0.5f);
        Lay(new Strip { Pos = Track.P[i], Yaw = MathF.Atan2(Track.T[i].Y, Track.T[i].X), Half = half, Gap = ((float)Rng.NextDouble() * 2 - 1) * room, Owner = (byte)p.Id, Block = true });
    }
    void StepStrips(float dt)
    {
        for (int k = Strips.Count - 1; k >= 0; k--)
        {
            var s = Strips[k]; s.Age += dt; bool used = !s.Block && s.Age > s.Life - 0.7f; var (al, ac) = (s.Along, s.Across);
            foreach (var p in All)
            {
                if (used || p.Id == s.Owner || !p.S.Alive || p.S.Safe > 0 || p.S.Air > 0.5f || Vector2.DistanceSquared(p.S.Pos, s.Pos) > (s.Half + 4) * (s.Half + 4)) continue; bool touched = false; int one = -1, two = -1, seen = 0;
                bool bike = p.S.Kind == CarKind.Bike; for (int w = 0; w < 4; w += bike ? 2 : 1)
                {   // swept, so nothing is fast enough to jump over the spikes
                    var a = Car.Wheel(p.PrevPos, p.PrevYaw, w, p.S.Kind) - s.Pos; var b = Car.Wheel(p.S.Pos, p.S.Yaw, w, p.S.Kind) - s.Pos; float x = Vector2.Dot(a, al), y = Vector2.Dot(b, al); if (x * y > 0 && MathF.Abs(y) > 0.3f || Vector2.DistanceSquared(a, b) > 36) continue;
                    if (s.Spiky(Vector2.Dot(b, ac))) { touched = true; if (s.Block) Burst(p, w, s.Owner); else if ((p.S.Flat >> w & 1) == 0) { if (Rng.Next(++seen) == 0) { two = one; one = w; } else if (two < 0) two = w; } }
                }
                if (touched && !s.Block) { if (one >= 0) Burst(p, one, s.Owner); if (two >= 0 && !bike) Burst(p, two, s.Owner); s.Age = s.Life - 0.69f; used = true; } // a short strip costs the first car up to two tyres, a motorcycle one, and is used up; only the roadblock takes them all
            }
            if (s.Age > s.Life) Strips.RemoveAt(k); else Strips[k] = s;
        }
    }
    void Burst(Racer p, int w, int by)
    {
        if (p.S.Kind == CarKind.Bike) w &= 2; // only one tyre at each end
        if ((p.S.Flat >> w & 1) != 0 || p.S.ToughTyres || p.S.Metal > 0 || p.S.Safe > 0 || Phase == Phase.Countdown) return; p.S.Flat |= (byte)(1 << w); p.S.YawRate += (w % 2 == 0 ? -1 : 1) * 0.9f; if (by != p.Id) { p.LastHitBy = by; p.LastHitAge = 0; } Emit(Ev.Flat, Car.Wheel(p.S.Pos, p.S.Yaw, w, p.S.Kind), p.Id, w);
    }
    /// <summary>Does a shot strike one of the armour plates? They cover the front with the bonnet, the doors and the front wheels. The rear is always open.</summary>
    static bool Armour(in Car c, Vector2 from, Vector2 dir, out Vector2 face)
    {
        face = default; if (c.Kind != 2 && c.Metal <= 0) return false; var f = c.Fwd; var r = new Vector2(-f.Y, f.X); var o = from - c.Pos; float x = Vector2.Dot(o, f), y = Vector2.Dot(o, r), dx = Vector2.Dot(dir, f), dy = Vector2.Dot(dir, r);
        // Where the line of fire enters the car's outline.
        float tx = MathF.Abs(dx) < 1e-4f ? -1e9f : (-MathF.Sign(dx) * 2.2f * c.Size - x) / dx, ty = MathF.Abs(dy) < 1e-4f ? -1e9f : (-MathF.Sign(dy) * 0.95f * c.Size - y) / dy; bool end = tx > ty; face = end ? -MathF.Sign(dx) * f : -MathF.Sign(dy) * r; if (c.Metal > 0) return true;
        if (end) return dx < 0; float at = x + dx * ty; return at > -0.80f;
    }
    /// <summary>Which tyre a shot strikes, or -1 when it goes into the bodywork. Only the near side can be hit.</summary>
    static int TyreHit(in Car c, Vector2 from, Vector2 dir)
    {
        int best = -1; float mid = Vector2.Dot(c.Pos - from, dir), at = mid + 0.35f; bool bike = c.Kind == CarKind.Bike; for (int w = 0; w < 4; w += bike ? 2 : 1) { var d = Car.Wheel(c.Pos, c.Yaw, w, c.Kind) - from; float t = Vector2.Dot(d, dir); if (t < at && MathF.Abs(d.X * dir.Y - d.Y * dir.X) < (bike ? 0.22f : 0.5f)) { at = t; best = w; } } return best;
    }
    /// <summary>What a car's ultimate does while it runs.</summary>
    void Ultimate(Racer p)
    {
        switch (p.S.Kind)
        {
            case 0: var at = p.S.Pos - p.S.Fwd * 2.2f; if (!Ices.Any(q => !q.Oil && q.Owner == p.Id && q.Age < 0.5f && Vector2.Distance(q.Pos, at) < Ice.Gap)) { if (Ices.Count >= 320) Ices.RemoveAt(0); Ices.Add(new Ice { Id = ++iceId, Pos = at, Owner = (byte)p.Id }); } break;
            case CarKind.Bike: var hot = p.S.Pos - p.S.Fwd * 2.4f; if (p.S.Air < 0.5f && !Ices.Any(q => q.Fire && q.Owner == p.Id && q.Age < 0.5f && Vector2.Distance(q.Pos, hot) < Ice.FireGap)) { if (Ices.Count >= 320) Ices.RemoveAt(0); Ices.Add(new Ice { Id = ++iceId, Pos = hot, Owner = (byte)p.Id, Fire = true }); } break;
        }
    }
    /// <summary>Distance at which a shot meets a bubble, 0 from inside, or a huge number when it misses.</summary>
    public static float Meets(Vector2 dome, Vector2 from, Vector2 dir)
    {
        var d = dome - from; if (d.LengthSquared() < Dome.Radius * Dome.Radius) return 0; float t = Vector2.Dot(d, dir), off2 = d.LengthSquared() - t * t; return t < 0 || off2 > Dome.Radius * Dome.Radius ? float.MaxValue : t - MathF.Sqrt(Dome.Radius * Dome.Radius - off2);
    }
    bool Blocked(Vector2 from, Vector2 dir, float len, float dmg, int by)
    {
        for (int k = 0; k < Domes.Count; k++) { var d = Domes[k]; if (d.Owner == by) continue; float t = Meets(d.Pos, from, dir); if (t > len) continue; d.Hp -= dmg; Domes[k] = d; Emit(Ev.Block, from + dir * t, by, d.Id & 255); return true; } return false;
    }
    public static Bullet Muzzle(in Car c, int owner, float spread = 0)
    {
        float a = c.Aim / 65536f * MathF.Tau + spread; var dir = new Vector2(MathF.Cos(a), MathF.Sin(a)); return new Bullet { Pos = c.Pos + dir * 1.9f, Vel = dir * BulletSpeed + c.Vel, Owner = (byte)owner };
    }
    /// <summary>A shot from the small guns in the nose, left and right in turn.</summary>
    public static Bullet Nose(in Car c, int owner) { var f = c.Fwd; return new Bullet { Pos = c.Pos + f * 2.5f + new Vector2(-f.Y, f.X) * ((int)c.Mag % 2 == 0 ? 0.52f : -0.52f), Vel = f * BulletSpeed + c.Vel, Owner = (byte)owner, Small = true }; }
    /// <summary>Bullets really fly, so they can be dodged and a moving target has to be led.</summary>
    void Shoot(Racer p, bool nose = false)
    {
        var b = nose ? Nose(p.S, p.Id) : Muzzle(p.S, p.Id, ((float)Rng.NextDouble() - 0.5f) * 0.03f); if (Bullets.Count < 200) Bullets.Add(b); Events.Add(new GameEvent { Id = ++evId, Type = Ev.Shot, Pos = b.Pos, Vel = b.Vel, A = (byte)p.Id, B = (byte)(nose ? 254 : 255) });
    }
    void StepBullets(float dt)
    {
        for (int k = Bullets.Count - 1; k >= 0; k--)
        {
            var b = Bullets[k]; b.Age += dt; float len = b.Vel.Length() * dt; var dir = b.Vel / MathF.Max(0.01f, b.Vel.Length()); float best = Track.Cur.Reach(b.Pos, dir, len); bool gone = b.Age > BulletLife || best < len; Racer? hit = null; int mine = -1;
            float Ray(Vector2 c, float r) { var d = c - b.Pos; float t = Math.Clamp(Vector2.Dot(d, dir), 0, len); return Vector2.Distance(d, dir * t) < r ? t : float.MaxValue; }
            foreach (var o in All) { if (o.Id == b.Owner || !o.S.Alive || o.S.Air > 2.2f) continue; float t = Ray(o.S.Pos, 1.75f * o.S.Size); if (t < best) { best = t; hit = o; } }
            for (int m = 0; m < Mines.Count; m++) { float t = Ray(Mines[m].Pos, 0.9f); if (t < best) { best = t; hit = null; mine = m; } }
            if (Domes.Count > 0 && Blocked(b.Pos, dir, MathF.Min(best, len), 9, b.Owner)) { Bullets.RemoveAt(k); continue; }
            if (hit != null && Armour(hit.S, b.Pos, dir, out var face))
            {   // Plate: the bullet flies on in a new direction and now belongs to the armoured car.
                var rel = b.Vel - hit.S.Vel; rel -= 2 * Vector2.Dot(rel, face) * face; float a = ((float)Rng.NextDouble() - 0.5f) * 0.5f; rel = Vector2.TransformNormal(rel, Matrix3x2.CreateRotation(a)) * 0.7f;
                var n = new Bullet { Pos = b.Pos + dir * MathF.Max(0, best - 0.6f), Vel = rel + hit.S.Vel, Owner = (byte)hit.Id, Age = BulletLife * 0.5f, Small = b.Small }; Bullets[k] = n; Events.Add(new GameEvent { Id = ++evId, Type = Ev.Clang, Pos = n.Pos, Vel = n.Vel, A = (byte)hit.Id, B = b.Owner }); continue;
            }
            if (hit != null) { Emit(Ev.Hit, hit.S.Pos, b.Owner, hit.Id); int w = TyreHit(hit.S, b.Pos, dir); if (w >= 0 && hit.S.Safe <= 0 && (hit.S.Flat >> w & 1) == 0) { if (!hit.S.ToughTyres && (hit.TyreHits[w] += (byte)(b.Small ? 1 : 2)) >= 6) Burst(hit, w, b.Owner); Damage(hit, b.Owner, b.Small ? 2.5f : 5); } else Damage(hit, b.Owner, b.Small ? 4 : 9); hit.S.Vel *= 0.985f; } else if (mine >= 0) Explode(mine);
            { float turn = Track.Cur.Glide(ref b.Pos, b.Vel, dt); if (turn != 0) b.Vel = Vector2.Transform(b.Vel, Matrix3x2.CreateRotation(turn)); Track.Cur.Around(ref b.Pos); } if (!gone && hit == null && mine < 0) { int q = Track.Nearest(b.Pos); gone = MathF.Abs(Vector2.Dot(b.Pos - Track.P[q], Track.N[q])) > Track.Edge(q, Vector2.Dot(b.Pos - Track.P[q], Track.N[q])) + 0.5f; }
            if (gone || hit != null || mine >= 0) Bullets.RemoveAt(k); else Bullets[k] = b;
        }
    }

    /// <summary>Only speed straight into the wall counts: brushing along it is free, a full frontal hit takes a good third of the car.</summary>
    public const float CrashFrom = 15; public static float CrashDamage(float into) => Math.Clamp((into - CrashFrom) * 1.2f, 2, 40);
    void Damage(Racer t, int by, float dmg)
    {
        if (t.S.Safe > 0 || t.S.Metal > 0 || !t.S.Alive || Phase is Phase.Countdown) return;
        dmg /= CarKind.All[t.S.Kind].Tough; t.S.Hp -= dmg;
        if (by != t.Id) { t.LastHitBy = by; t.LastHitAge = 0; if (by >= 0 && by < Max && Racers[by] is { } a && a.S.UltT <= 0) a.S.Ult = MathF.Min(1, a.S.Ult + dmg * 0.003f); }
        if (t.S.Hp > 0) return;
        t.S.Hp = 0; t.S.Alive = false; t.Respawn = 0.3f;
        int k = t.LastHitBy >= 0 && t.LastHitAge < 5 && Racers[t.LastHitBy] != null ? t.LastHitBy : 255;
        if (k < Max) Racers[k]!.Wrecks++;
        Emit(Ev.Wreck, t.S.Pos, t.Id, k);
        if (t.S.Kind == CarKind.Ambulance && Kits.Count < 8) { int n = Track.Nearest(t.S.Pos); if (!Track.Cur.Broken(n)) Kits.Add(new Kit { Id = ++kitId, Pos = Track.P[n] + Track.N[n] * Math.Clamp(Vector2.Dot(t.S.Pos - Track.P[n], Track.N[n]), 2.5f - Track.Half, Track.Half - 2.5f) }); } // it leaves its repair case on the road
    }

    void Explode(int m)
    {
        var mine = Mines[m]; Mines.RemoveAt(m);
        Blast(mine.Pos, mine.Owner, 6.5f, 58);
    }

    void Blast(Vector2 at, int owner, float radius, float dmg)
    {
        Emit(Ev.Boom, at, owner);
        foreach (var t in All)
        {
            var d = t.S.Pos - at; float l = MathF.Max(0, MathF.Sqrt(d.LengthSquared() + t.S.Air * t.S.Air) - 1.8f * t.S.Grown);
            if (!t.S.Alive || l > radius || t.S.Safe > 0 || t.S.Metal > 0) continue;
            int sh = Domes.FindIndex(q => q.Owner == t.Id); if (sh >= 0) { var q = Domes[sh]; q.Hp -= dmg; Domes[sh] = q; Emit(Ev.Block, at, owner, q.Id & 255); continue; } // the bubble takes the blast
            t.S.Vel = t.S.Vel * 0.45f + (l > 0.1f ? d / l : default) * 7; t.S.Spin = 0.85f; t.S.Boost = 0; t.S.Charge = 0;
            Damage(t, owner, dmg);
        }
    }

    public const float WaveReach = 16;
    /// <summary>A car has slammed down: everybody close by is thrown away from it, off the ground and into a spin.</summary>
    void Quake(Racer p)
    {
        Emit(Ev.Wave, p.S.Pos, p.Id);
        foreach (var t in All)
        {
            if (t == p || !t.S.Alive || t.S.Safe > 0 || t.S.Metal > 0 || MathF.Abs(t.S.Air - p.S.Air) > 3) continue; var d = Track.Cur.Beside(t.S.Pos, p.S.Pos) - p.S.Pos; float l = d.Length(); if (l > WaveReach) continue;
            int sh = Domes.FindIndex(q => q.Owner == t.Id); if (sh >= 0) { var q = Domes[sh]; q.Hp -= 50; Domes[sh] = q; Emit(Ev.Block, t.S.Pos - d * 0.3f, p.Id, q.Id & 255); continue; }
            float near = 1 - l / WaveReach; t.S.Vel = t.S.Vel * 0.7f + (l > 0.1f ? d / l : p.S.Fwd) * (9 + 13 * near); t.S.Spin = 0.85f; t.S.Boost = 0; t.S.Charge = 0; t.S.Flow *= 0.4f;
            int k = Track.Nearest(t.S.Pos); if (t.S.Air <= 0 && Track.Cur.Tilt(k, Vector2.Dot(t.S.Pos - Track.P[k], Track.N[k])) < 0.05f) { t.S.Air = 0.04f; t.S.Vy = 4 + 3 * near; t.S.Hop = true; }
            Damage(t, p.Id, 4 + 8 * near);
        }
    }

    void Launch(Racer p)
    {
        if (Rockets.Count >= 12) return;
        var side = new Vector2(-p.S.Fwd.Y, p.S.Fwd.X) * (p.S.Rockets == 1 ? -1.25f : 1.25f); // left one first
        var at = p.S.Pos + side; Rockets.Add(new Rocket { Id = ++rocketId, Pos = at, Ang = p.S.Yaw, Owner = (byte)p.Id }); // always straight ahead, never where the mouse points
        Emit(Ev.Launch, at, p.Id);
    }

    void StepRockets(float dt)
    {
        for (int k = Rockets.Count - 1; k >= 0; k--)
        {
            var r = Rockets[k]; r.Age += dt;
            if (Domes.Count > 0 && Blocked(r.Pos, r.Dir, RocketSpeed * dt, 0, r.Owner)) { Rockets.RemoveAt(k); Blast(r.Pos, r.Owner, 4.5f, 55); continue; }
            r.Ang += Track.Cur.Glide(ref r.Pos, r.Dir * RocketSpeed, dt); Track.Cur.Around(ref r.Pos); Rockets[k] = r;
            int n = Track.Nearest(r.Pos); float lat = Vector2.Dot(r.Pos - Track.P[n], Track.N[n]);
            bool boom = r.Age > 2.5f || MathF.Abs(lat) > Track.Edge(n, lat) || Track.Cur.Cols.Any(q => Vector2.DistanceSquared(q.at, r.Pos) < (q.r + 0.5f) * (q.r + 0.5f)) || All.Any(o => o.Id != r.Owner && o.S.Alive && o.S.Air < 2.5f && Vector2.DistanceSquared(o.S.Pos, r.Pos) < 2.3f * 2.3f * o.S.Size * o.S.Size);
            int m = Mines.FindIndex(x => Vector2.DistanceSquared(x.Pos, r.Pos) < 2); if (m >= 0) { Explode(m); boom = true; }
            if (boom) { Rockets.RemoveAt(k); Blast(r.Pos, r.Owner, 4.5f, 55); }
        }
    }

    Item Pick(Racer p)
    {   // Further back means better odds for rockets and nitro, leaders get more mines.
        float back = All.Count() > 1 ? (p.Place - 1f) / (All.Count() - 1) : 0.5f; back = Math.Clamp(back, 0, 1);
        float[] w = [1, 1.2f - 0.8f * back, 0.5f + 0.8f * back, p.S.Hp < 65 || p.S.Flat != 0 ? 1 : 0.1f, 0.45f + 0.9f * back, p.S.Hp < 60 ? 0.9f : 0.6f, 0.9f - 0.5f * back, p.S.Blades > 0 ? 0.1f : 0.7f, 0.9f - 0.4f * back, p.S.Metal > 0 ? 0 : 0.03f + 0.5f * back * back, 0.8f, p.S.Big > 0 ? 0 : 0.25f + 0.45f * back]; // metal skin is mostly for those far behind
        float x = (float)Rng.NextDouble() * w.Sum(); for (int i = 0; i < w.Length; i++) if ((x -= w[i]) < 0) return (Item)i; return Item.Blades;
    }

    void StepMines(float dt)
    {
        for (int m = Mines.Count - 1; m >= 0; m--)
        {
            if (m >= Mines.Count) continue;
            var x = Mines[m]; x.Age += dt; Mines[m] = x;
            if (x.Age > 45) { Mines.RemoveAt(m); continue; }
            if (x.Age < (0.5f)) continue;
            if (All.Any(p => p.S.Alive && p.S.Safe <= 0 && p.S.Air < 0.6f && Vector2.DistanceSquared(p.S.Pos, x.Pos) < 2.4f * 2.4f * p.S.Size * p.S.Size)) Explode(m);
        }
    }

    public const float PadReach = 2.7f;
    void StepPads(float dt)
    {
        for (int k = 0; k < Track.Pads.Length; k++)
        {
            if (PadTimer[k] > 0) { PadTimer[k] -= dt; continue; }
            foreach (var p in All)
            {
                if (!p.S.Alive || p.S.Roll > 0 || p.S.Air > 2.5f || Vector2.DistanceSquared(p.S.Pos, Track.Pads[k]) > PadReach * PadReach) continue;
                PadTimer[k] = 4; p.S.Roll = Drive.RollTime; p.S.RollItem = Pick(p);
                Emit(Ev.Pickup, Track.Pads[k], p.Id); break;
            }
        }
    }

    readonly float[] ramCd = new float[Max * Max];
    void Bump()
    {
        for (int q = 0; q < ramCd.Length; q++) { ramCd[q] -= Drive.Dt; bladeCd[q] -= Drive.Dt; }
        for (int i = 0; i < Max; i++) for (int j = i + 1; j < Max; j++)
        {
            if (Racers[i] is not { } a || Racers[j] is not { } b || !a.S.Alive || !b.S.Alive) continue;
            if (Track.Cur.HasWalls) b.S.Pos = Track.Cur.Beside(b.S.Pos, a.S.Pos); // two cars on either side of the line at the top of a tunnel
            if (Vector2.DistanceSquared(a.S.Pos, b.S.Pos) > 25 * MathF.Max(a.S.Size, b.S.Size) * MathF.Max(a.S.Size, b.S.Size) || MathF.Abs(a.S.Air - b.S.Air) > 1.6f) continue;
            if (a.S.High || b.S.High)
            {   // one drives over the other, and never comes down on top of somebody
                if (Vector2.DistanceSquared(a.S.Pos, b.S.Pos) < 3.6f * 3.6f) { if (a.S.High) a.S.UltT = MathF.Max(a.S.UltT, 0.32f); if (b.S.High) b.S.UltT = MathF.Max(b.S.UltT, 0.32f); } continue;
            }
            Slash(a, b, i * Max + j); Slash(b, a, j * Max + i);
            // Each car is two circles, front and back.
            float sa = a.S.Size, sb = b.S.Size, wide = (1.05f - (a.S.Kind == CarKind.Bike ? 0.5f : 0)) * sa + (1.05f - (b.S.Kind == CarKind.Bike ? 0.5f : 0)) * sb; // a motorcycle fits through narrower gaps
            for (int u = -1; u <= 1; u += 2) for (int v = -1; v <= 1; v += 2)
            {
                var d = b.S.Pos + b.S.Fwd * (v * 1.1f * sb) - a.S.Pos - a.S.Fwd * (u * 1.1f * sa); float l = d.Length();
                if (l >= wide || l < 0.001f) continue;
                var n = d / l; float push = (wide - l) * 0.5f;
                int ma = a.S.Metal > 0 ? 2 : a.S.Big > 0 ? 1 : 0, mb = b.S.Metal > 0 ? 2 : b.S.Big > 0 ? 1 : 0; if (ma != mb)
                {   // Solid metal, or simply twice the size: it drives on as if nothing was there and the other car is thrown out of the way.
                    var (x, y, w) = ma > mb ? (a, b, n) : (b, a, -n); y.S.Pos += w * push * 2; float into = Vector2.Dot(x.S.Vel - y.S.Vel, w); if (into <= 0 || y.S.Safe > 0) continue; y.S.Vel += w * into * 1.1f;
                    if (into > 4 && ramCd[i * Max + j] <= 0) { ramCd[i * Max + j] = 0.6f; var side = new Vector2(-x.S.Fwd.Y, x.S.Fwd.X); y.S.Vel += side * (Vector2.Dot(w, side) >= 0 ? 9 : -9); y.S.Spin = MathF.Max(y.S.Spin, 0.8f); Emit(Ev.Ram, (a.S.Pos + b.S.Pos) / 2, x.Id, y.Id); Damage(y, x.Id, x.S.Metal > 0 ? MathF.Min(75, 30 + into * 1.5f) : MathF.Min(50, 14 + into * 1.1f)); Refuel(x, into); } continue;
                }
                a.S.Pos -= n * push; b.S.Pos += n * push;
                if (a.S.Taken == b.Id + 1 || b.S.Taken == a.Id + 1) continue; // taxi and passenger only keep apart
                float rel = Vector2.Dot(b.S.Vel - a.S.Vel, n); if (rel < -2.5f) a.S.Calm = b.S.Calm = 0;
                if (rel < -7 && ramCd[i * Max + j] <= 0) { ramCd[i * Max + j] = 0.6f; Ram(a, b, n, -rel); }
                if (rel < 0) { a.S.Vel += n * rel * 0.6f; b.S.Vel -= n * rel * 0.6f; }
            }
        }
        if (Track.Cur.HasWalls) foreach (var p in All) Track.Cur.Around(ref p.S.Pos);
    }

    /// <summary>Blades on the hubs, like on a Roman chariot: pushing sideways into a car rips the nearest tyre on that side.</summary>
    void Slash(Racer a, Racer b, int pair)
    {
        if (a.S.Blades <= 0 || bladeCd[pair] > 0 || b.S.Safe > 0) return; var f = a.S.Fwd; var r = new Vector2(-f.Y, f.X); var d = b.S.Pos - a.S.Pos; float side = Vector2.Dot(d, r), along = Vector2.Dot(d, f); if (MathF.Abs(side) > 2.6f || MathF.Abs(side) < 0.9f || MathF.Abs(along) > 3.4f) return;
        float into = Vector2.Dot(a.S.Vel - b.S.Vel, r) * MathF.Sign(side); if (into < 2.5f) return; int best = -1; float bd = 99; for (int w = 0; w < 4; w += b.S.Kind == CarKind.Bike ? 2 : 1) { if ((b.S.Flat >> w & 1) != 0) continue; for (int q = -1; q <= 1; q += 2) { float l = Vector2.Distance(Car.Wheel(b.S.Pos, b.S.Yaw, w, b.S.Kind), a.S.Pos + f * q * 1.35f + r * MathF.Sign(side) * 1.3f); if (l < bd) { bd = l; best = w; } } }
        if (best < 0 || bd > 2) return; bladeCd[pair] = 0.35f; Burst(b, best, a.Id); Damage(b, a.Id, 6);
    }
    readonly float[] bladeCd = new float[Max * Max];
    /// <summary>A ram pays the attacker in nitro, more for harder hits.</summary>
    void Refuel(Racer x, float hit, float times = 1)
    {
        float gain = Math.Clamp(0.5f + hit * 0.055f, 0.7f, 2.4f) * times, was = x.S.Nitro; x.S.Nitro = MathF.Min(Drive.MaxNitro, was + gain); if (x.S.Nitro >= 0.8f) x.S.Dry = false; Emit(Ev.Fuel, x.S.Pos, x.Id, (int)(gain / Drive.MaxNitro * 100));
    }
    void Ram(Racer a, Racer b, Vector2 n, float hit)
    {   // Whoever drives into the other deals the damage. Harder hits hurt much more, nitro most of all.
        float va = Vector2.Dot(a.S.Vel, n), vb = -Vector2.Dot(b.S.Vel, n); var (x, y, d) = va >= vb ? (a, b, n) : (b, a, -n);
        float dmg = MathF.Min(70, (hit - 5) * 1.5f * (x.S.Boosting ? 1.6f : 1)); bool bull = x.S.Kind == CarKind.Police && Vector2.Dot(x.S.Fwd, d) > 0.8f; if (bull) dmg = MathF.Min(80, dmg * 1.45f); // the patrol car has a bull bar: with the nose it hits harder and gets away without a scratch
        Emit(Ev.Ram, (a.S.Pos + b.S.Pos) / 2, x.Id, y.Id); y.S.Vel += d * hit * 0.35f; if (hit > (bull ? 13 : 20)) y.S.Spin = MathF.Max(y.S.Spin, 0.6f);
        Refuel(x, hit, bull ? 1.5f : 1); Damage(y, x.Id, dmg); if (!bull) Damage(x, y.Id, dmg * (MathF.Min(va, vb) > 8 ? 0.7f : 0.15f)); // head-on hurts both
    }

    void StepPhase(float dt)
    {
        PhaseTime -= dt;
        switch (Phase)
        {
            case Phase.Countdown:
                int n = (int)MathF.Ceiling(PhaseTime / Speed);
                if (n < lastBeep && n > 0) { lastBeep = n; Emit(Ev.Beep, default); }
                if (PhaseTime <= 0) { Phase = Phase.Racing; Emit(Ev.Go, default); }
                break;
            case Phase.Racing:
                RaceTime += dt;
                if (finished > 0 && EndTimer < 0) EndTimer = 30 * Speed;
                if (EndTimer > 0) EndTimer -= dt;
                bool humans = All.Any(p => !p.Bot);
                bool done = humans ? All.Where(p => !p.Bot).All(p => p.FinishPlace > 0) : All.All(p => p.FinishPlace > 0);
                if (done || finished > 0 && EndTimer <= 0) { Phase = Phase.Results; PhaseTime = 9 * Speed; }
                break;
            case Phase.Results: if (PhaseTime <= 0) ToLobby(); break;
        }
    }
}

/// <summary>Strength of the bots: speed through bends, top speed without and with nitro, nitro needed before they burn it, aiming error, extra pause between bursts, how eagerly they use weapons, nitro gained per second when behind, speed given up when leading.</summary>
public readonly record struct BotLevel(string Name, float Bends, float Top, float Max, float NitroFrom, float Miss, float Pause, float Attack, float CatchUp, float Ease);

public sealed class Brain(Random rng)
{
    /// <summary>Somebody close ahead to charge into.</summary>
    static bool Target(Racer me, World w, float far = 18, float narrow = 0.95f) { foreach (var o in w.All) if (o != me && o.S.Alive) { var d = o.S.Pos - me.S.Pos; float l = d.Length(); if (l > 4 && l < far && Vector2.Dot(d / l, me.S.Fwd) > narrow) return true; } return false; }
    static bool Puddle(World w, int id, Vector2 at) => w.Ices.Any(q => q.Oil && q.Owner != id && Vector2.DistanceSquared(q.Pos, at) < 9);
    static bool Chased(Racer me, World w) { var (p, f) = (me.S.Pos, me.S.Fwd); return w.All.Any(q => q != me && q.S.Alive && Vector2.Dot(q.S.Pos - p, f) is < -6 and > -45); }
    /// <summary>A fixed strength whatever the bots are set to, for stand-in players in tests.</summary>
    public BotLevel? As;
    bool picked, ride, sawWall, loop, other; float lane = (float)rng.NextDouble() * 8 - 4, laneT, fireT, line, mineT = 3, stuck, reverse, aimErr;
    readonly float skill = 0.86f + (float)rng.NextDouble() * 0.065f; bool burn; float railT = 6, hopT; int railSide;
    public CInput Think(Racer me, World w)
    {
        const float dt = Drive.Dt; ref var c = ref me.S; var i = new CInput(); var lv = As ?? w.Bots;
        if (w.Frozen) return i;
        int n = Track.Count, at = Track.Nearest(c.Pos); float sp = c.Vel.Length();
        if ((laneT -= dt) <= 0)
        {
            laneT = 1.2f + (float)rng.NextDouble(); lane = ((float)rng.NextDouble() - 0.5f) * 5; picked = false;
            for (int k = 0; k < Track.Pads.Length; k++)
            {
                var d = Track.Pads[k] - c.Pos; float ah = Vector2.Dot(d, Track.T[at]);
                if (ah > 8 && ah < 50 && w.PadTimer[k] < 0.5f && rng.NextDouble() < 0.6)
                { int pk = Track.Nearest(Track.Pads[k]); lane = Vector2.Dot(Track.Pads[k] - Track.P[pk], Track.N[pk]); laneT = ah / MathF.Max(15, sp); picked = true; }
            }
        }
        foreach (var q in w.Kits) if (c.Hp < 65) { var d = q.Pos - c.Pos; float ah = Vector2.Dot(d, Track.T[at]); if (ah is > 6 and < 55) { int pk = Track.Nearest(q.Pos); lane = Vector2.Dot(q.Pos - Track.P[pk], Track.N[pk]); picked = true; laneT = MathF.Max(laneT, 0.3f); } }
        if (c.Fare > 0 && w.Racers[c.Fare - 1] is { } guest) { int gk = Track.Nearest(guest.S.Pos); float mid = Vector2.Dot(c.Pos - Track.P[at], Track.N[at]), gl = Vector2.Dot(guest.S.Pos - Track.P[gk], Track.N[gk]) - mid; lane = (MathF.Abs(gl) > 1.6f ? MathF.Sign(gl) : mid < 0 ? -1 : 1) * (Track.Half - 2.4f); picked = true; laneT = 0.3f; } // the passenger goes into the barrier
        foreach (var (k, lat, r) in Track.Cur.Obst)
        {   // Steer around placed objects, on the side with more room.
            float ah = ((k - at) % n + n) % n * Track.Step; if (ah > 42 || MathF.Abs(lane - lat) > r + 2.3f) continue; picked = true; lane = lat > 0 ? lat - r - 2.6f : lat + r + 2.6f; laneT = MathF.Max(laneT, 1);
        }
        foreach (var q in w.Strips)
        {   // Make for the gap in a roadblock, go around a short strip.
            if (q.Owner == me.Id) continue; int k = Track.Nearest(q.Pos); float ah = ((k - at) % n + n) % n * Track.Step; if (ah > 55) continue; float mid = Vector2.Dot(q.Pos - Track.P[k], Track.N[k]);
            if (q.Block) { picked = true; lane = q.Gap; laneT = MathF.Max(laneT, 0.5f); } else if (MathF.Abs(lane - mid) < q.Half + 1.4f) { picked = true; lane = mid > 0 ? mid - q.Half - 1.8f : mid + q.Half + 1.8f; laneT = MathF.Max(laneT, 0.8f); }
        }
        int look = (at + (int)((7 + sp * 0.42f) / Track.Step)) % n;
        // Racing line: towards the inside of the next bend, unless an item, an obstacle or a gap decides.
        float curve = 0; for (int k = 4; k < 16; k++) curve += Track.Bend[(look + k - 6 + n) % n] / 12; line += (Math.Clamp(curve * 45, -1, 1) * (Track.Half - 2.5f) * 0.75f - line) * (1 - MathF.Exp(-3 * dt));
        var goal = Track.P[look] + Track.N[look] * Math.Clamp(picked ? lane : lane * 0.6f + line, 2.2f - Track.Half, Track.Half - 2.2f);
        // Some bots take the wall when there is one.
        int ws = Track.Cur.Tube[look] ? (other ? 1 : -1) : Track.Cur.Wide[look, 0] > 0 ? -1 : Track.Cur.Wide[look, 1] > 0 ? 1 : 0; if (ws != 0 && !sawWall) { ride = rng.NextDouble() < 0.6; loop = rng.NextDouble() < 0.5; other = rng.NextDouble() < 0.5; } sawWall = ws != 0; bool up = ride && ws != 0 && Track.Edge(look, ws) > Track.Half + 7; if (up) goal = Track.P[look] + Track.N[look] * (ws * (Track.Half + (loop && Track.Cur.Open(look, ws > 0 ? 1 : 0) ? 21 : 7.5f) / Track.Cur.Squash[look]));
        foreach (int q in new[] { look, (at + 8) % n, at }) if (Track.Cur.Broken(q)) { up = true; goal = Track.P[look] + Track.N[look] * (Track.Cur.HoleSg[q] * (Track.Half + 10)); break; } // nothing but the wall is left here
        float mine = Vector2.Dot(c.Pos - Track.P[at], Track.N[at]); int ms = mine > 0 ? 1 : 0; if (!up && MathF.Abs(mine) > Track.Half + 3 && Track.Cur.Curl[at, ms] > 0.95f) { up = true; goal = Track.P[look] + Track.N[look] * mine; } // no turning back before the jump
        foreach (var m in w.Mines)
        {
            var d = m.Pos - c.Pos; float ah = Vector2.Dot(d, c.Fwd), side = d.X * -c.Fwd.Y + d.Y * c.Fwd.X;
            if (ah > 0 && ah < 22 && MathF.Abs(side) < 2.6f) goal -= new Vector2(-c.Fwd.Y, c.Fwd.X) * (side >= 0 ? 4 : -4);
        }
        // Now and then a bot takes the guard rail for a few seconds.
        hopT -= dt; if ((railT -= dt) < 0) { if (railSide == 0 && !picked && !up && sp > 30 && rng.NextDouble() < 0.3) { int rs = mine > 0 ? 1 : 0; bool free = true; for (int q = 0; q < 34 && free; q++) free = Drive.Railed((at + q) % n, rs) && MathF.Abs(Track.Bend[(at + q) % n]) < 0.012f; if (free) railSide = rs * 2 - 1; } else railSide = 0; railT = railSide != 0 ? 2.5f + (float)rng.NextDouble() * 2 : 5 + (float)rng.NextDouble() * 9; }
        if (railSide != 0 && !up) goal = Track.P[look] + Track.N[look] * (railSide * (Track.Half - 1.6f));
        float da = Track.Wrap(MathF.Atan2(goal.Y - c.Pos.Y, goal.X - c.Pos.X) - c.Yaw);
        // The speed every bend ahead can be taken at, allowing for the braking distance to it.
        float vmax = 99, sharp = 0; for (int k = 0; k < 34; k++) { float b = MathF.Abs(Track.Bend[(at + k) % n]); if (k < 8) sharp = MathF.Max(sharp, b); float cap = MathF.Min(2.87f / (b + 0.0268f), 1.48f / MathF.Max(b, 0.001f)); if (cap > 52) cap = 1.48f / MathF.Max(b, 0.001f); cap *= skill * lv.Bends * 1.6f; if (Track.Cur.HasIce && Track.Cur.Icy[(at + k) % n]) cap *= 0.72f; vmax = MathF.Min(vmax, MathF.Sqrt(cap * cap + 60 * MathF.Max(0, k * Track.Step - 3))); }
        bool ahead = w.Lead > -1e8f && me.Progress > w.Lead + 15; float top = up ? 51 : lv.Top - (ahead ? lv.Ease : 0); if (!up) vmax = MathF.Min(vmax, lv.Max - (ahead ? lv.Ease * 2 : 0)); // the wall needs the full speed on every level
        float thr = sp < vmax ? sp > top && sp < 56f && !c.Boosting ? 0 : 1 : /* bots leave a little speed on the straights, but stay on the gas to carry a boost */ sp > vmax + 3 ? -0.8f : 0;
        if (sp < 2.5f) stuck += dt; else stuck = 0;
        if (stuck > 1.2f) { reverse = 0.8f; stuck = 0; }
        if (reverse > 0) { reverse -= dt; thr = -1; da = -da; }
        i.Throttle = (sbyte)(thr * 127); i.Steer = (sbyte)(Math.Clamp(da * 4 - c.YawRate * 0.2f, -1, 1) * 127);
        if (!up && !(Track.Cur.HasIce && Track.Cur.Icy[at]) && sharp > 0.014f && sp > 22 && MathF.Abs(da) > 0.05f && reverse <= 0) i.B |= Btn.Drift; // sliding through bends refills the nitro
        burn = (up || !ahead || lv.Ease == 0) && c.Nitro > (burn ? 0 : lv.NitroFrom) && vmax > sp + (burn ? 1 : 2.5f) && MathF.Abs(da) < 0.3f && sp > 12 && reverse <= 0; if (burn) i.B |= Btn.Nitro;

        if (c.Grind > 0)
        {   // keep the balance, and get off before it is lost
            i.Steer = (sbyte)(Math.Clamp(-c.Bal * 1.6f + Track.Bend[at] * sp * sp * 0.004f, -1, 1) * 127); i.Throttle = 127; i.B &= ~Btn.Drift; if ((railSide == 0 || MathF.Abs(c.Bal) > 0.75f || c.Heat > 0.85f) && hopT < 0) { i.B |= Btn.Hop; hopT = 1; railSide = 0; }
        }
        else if (hopT < 0 && c.Air <= 0 && (railSide != 0 && mine * railSide > Track.Half - 2.4f || rng.NextDouble() < 0.25 && sp > 20 && Puddle(w, me.Id, c.Pos + c.Fwd * (sp * 0.12f + Ice.OilRadius)))) { i.B |= Btn.Hop; hopT = 1.2f; }

        Racer? t = null; float bd = 48;
        foreach (var o in w.All)
        {
            if (o == me || !o.S.Alive || o.S.Safe > 0) continue;
            float d = Vector2.Distance(o.S.Pos, c.Pos); if (d < bd) { bd = d; t = o; }
        }
        if ((fireT -= dt) < -1.1f) { fireT = 0.5f + lv.Pause + (float)rng.NextDouble() * 1.3f; aimErr = ((float)rng.NextDouble() - 0.5f) * 0.14f * lv.Miss; }
        if (t != null && w.Phase != Phase.Lobby)
        {
            var d = t.S.Pos - c.Pos; var ld = d + (t.S.Vel - c.Vel) * (bd / World.BulletSpeed); i.Aim = Drive.Aim(MathF.Atan2(ld.Y, ld.X) + aimErr);
            if (fireT < 0) i.B |= Btn.Fire;
            if (c.Rockets > 0 && bd > 12 && bd < 45 && Vector2.Dot(d, c.Fwd) > 0 && MathF.Abs(d.X * c.Fwd.Y - d.Y * c.Fwd.X) < 1.8f && rng.NextDouble() < 0.05 * lv.Attack) i.B |= Btn.Rocket;
            float behind = -Vector2.Dot(d, c.Fwd);
            if ((mineT -= dt) < 0 && behind > 6 && behind < 28) { i.B |= c.Strips > 0 ? Btn.Strip : c.Oils > 0 ? Btn.Oil : Btn.Mine; mineT = (2.5f + (float)rng.NextDouble() * 4) / lv.Attack; }
        }
        else i.Aim = Drive.Aim(c.Yaw);
        if (c.Kind == CarKind.Agent && c.Ammo == 0) { i.B &= ~Btn.Fire; if (fireT < 0.3f && t != null && Vector2.Dot(Vector2.Normalize(t.S.Pos - c.Pos), c.Fwd) > 0.994f) i.B |= Btn.Fire; } // the nose guns only shoot straight ahead
        if (c.Flat != 0 && (w.Tick + (uint)me.Id * 3) % 22 == 0) i.B |= Btn.Fix;
        if (c.Ult >= 1 && rng.NextDouble() < 0.02 * lv.Attack * lv.Attack && (c.Kind == CarKind.Race ? c.Draft > 0.15f : c.Kind == CarKind.Taxi ? w.All.Any(o => o != me && o.S.Alive && Vector2.Distance(o.S.Pos, me.S.Pos) < 12) : c.Kind == CarKind.Ambulance ? Target(me, w, 50, 0.93f) : c.Kind == CarKind.Agent ? Target(me, w, 85, 0.994f) : c.Kind == 3 ? Target(me, w) : c.Kind == 2 ? c.Flat != 0 || Target(me, w) : Chased(me, w))) i.B |= Btn.Ult;
        if (c.Waves > 0 && t != null && bd < 9 && c.Air <= 0 && rng.NextDouble() < 0.06 * lv.Attack * lv.Attack) i.B |= Btn.Wave;
        if (c.Shields > 0 && me.LastHitAge < 0.6f && rng.NextDouble() < 0.04) i.B |= Btn.Shield;
        return i;
    }
}
