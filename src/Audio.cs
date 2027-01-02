using System.Numerics;
using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;
using Raylib_cs;
using static Raylib_cs.Raylib;
namespace Blurred;

/// <summary>All sound. Engines are a real recording at five engine speeds, blended by revs. Everything else in the world is heard from the driver's seat: louder, earlier and brighter in the ear it is closer to, duller behind and far away.</summary>
public static unsafe class Audio
{
    public const int Rate = 44100;
    struct Ear { public float L, R, DL, DR, KL, KR; }
    sealed class Voice { public float[] Data = []; public double At; public float Step = 1, StepTo = 1, SL, SR, Send; public Ear Now, To; public bool Loop, Dead, Bed; }
    static readonly Dictionary<string, float[]> bank = new(); static readonly List<Voice> voices = new(); static readonly object gate = new(); static AudioStream stream; static bool open;
    const int Engines = 5, Skid = 5, Nitro = 6, Siren = 7, Thrust = 8, Scrape = 9, Air = 10, Slots = 11;
    static readonly Voice?[,] loops = new Voice?[World.Max, Slots]; static readonly float[] hz = new float[World.Max], was = new float[World.Max], pull = new float[World.Max], shift = new float[World.Max], lastFix = new float[World.Max]; static readonly float[] roar = new float[World.Max], gas = new float[World.Max]; static readonly bool[] burning = new bool[World.Max]; static readonly int[] gear = new int[World.Max]; static readonly Random rng = new();
    static readonly float[] level = [27, 86, 117, 144, 197]; static readonly string[] levelName = ["engine1", "engine2", "engine3", "engine4", "engine5"]; // firings a second in each recording
    static readonly float[] tops = [14, 26, 40, 56, 74, 98]; // speed at which each gear runs out
    /// <summary>0 to 1, chosen in the pause menu.</summary>
    public static float Volume = 0.8f;
    public static int Loaded => bank.Count; public static float Peak; public static int EnginesHeard;
    static Vector3 ear, right = Vector3.UnitZ, ahead = Vector3.UnitX; static readonly Dictionary<string, double> last = new(); static float duck = 1; static int round; static readonly Room room = new(); static float[] send = new float[4096], mix = new float[8192];

    /// <summary>A short open-air echo that puts all the separate recordings in the same place.</summary>
    sealed class Room
    {
        static readonly int[] len = [1987, 2203, 2411, 2677]; readonly float[][] c = len.Select(n => new float[n]).ToArray(); readonly int[] i = new int[4]; readonly float[] lp = new float[4]; readonly float[] pre = new float[2205]; int p; float hp, hx;
        public void Next(float x, ref float l, ref float r)
        {
            hp = 0.975f * (hp + x - hx); hx = x; float y = pre[p]; pre[p] = hp; p = (p + 1) % pre.Length; float a = 0, b = 0;
            for (int k = 0; k < 4; k++) { float v = c[k][i[k]]; lp[k] += (v - lp[k]) * 0.35f; c[k][i[k]] = y + lp[k] * 0.70f + 1e-20f; i[k] = (i[k] + 1) % len[k]; if (k % 2 == 0) a += v; else b += v; }
            l += (a * 0.8f + b * 0.3f) * 0.5f; r += (b * 0.8f + a * 0.3f) * 0.5f;
        }
    }

    public static void Open(bool device)
    {
        string dir = Path.Combine(Store.Root, "sounds"); if (Directory.Exists(dir)) foreach (var f in Directory.GetFiles(dir, "*.wav")) if (Read(f) is { } s) bank[Path.GetFileNameWithoutExtension(f)] = s;
        if (!device || bank.Count == 0) return; InitAudioDevice(); if (!IsAudioDeviceReady()) return;
        SetAudioStreamBufferSizeDefault(1024); stream = LoadAudioStream(Rate, 32, 2); SetAudioStreamCallback(stream, &Pull); PlayAudioStream(stream); open = true;
    }
    public static void Close() { if (!open) return; open = false; StopAudioStream(stream); UnloadAudioStream(stream); CloseAudioDevice(); }
    static float[]? Read(string f)
    {
        try { var b = File.ReadAllBytes(f); if (b.Length < 48 || BitConverter.ToInt16(b, 34) != 16) return null; var s = new float[(b.Length - 44) / 2]; for (int i = 0; i < s.Length; i++) s[i] = BitConverter.ToInt16(b, 44 + i * 2) / 32768f; return s; } catch (IOException) { return null; }
    }
    [UnmanagedCallersOnly(CallConvs = [typeof(CallConvCdecl)])]
    static void Pull(void* buffer, uint frames) => Fill(new Span<float>(buffer, (int)frames * 2));
    static float Sample(float[] d, double at, bool loop)
    {
        int n = d.Length; if (at < 0) { if (!loop) return 0; at += n; } int k = (int)at; if (k >= n) { if (!loop) return 0; k %= n; } float f = (float)(at - Math.Floor(at)); int j = k + 1 < n ? k + 1 : loop ? 0 : k; return d[k] + (d[j] - d[k]) * f;
    }
    /// <summary>Mixes the next piece of sound, left and right in turn.</summary>
    public static void Fill(Span<float> o)
    {
        o.Clear(); int frames = o.Length / 2; if (send.Length < frames) send = new float[frames]; Array.Clear(send);
        lock (gate)
        {
            float d0 = duck; foreach (var v in voices)
            {
                var d = v.Data; ref var e = ref v.Now; var t = v.To; float dk = d0; const float g = 0.0022f;
                for (int i = 0; i < frames; i++)
                {
                    if (v.At >= d.Length) { if (v.Loop) v.At -= d.Length; else if (v.At > d.Length + 40 * v.Step) { v.Dead = true; break; } }
                    e.L += (t.L - e.L) * g; e.R += (t.R - e.R) * g; e.DL += (t.DL - e.DL) * g; e.DR += (t.DR - e.DR) * g; e.KL += (t.KL - e.KL) * g; e.KR += (t.KR - e.KR) * g; v.Step += (v.StepTo - v.Step) * g;
                    v.SL += (Sample(d, v.At - e.DL * v.Step, v.Loop) - v.SL) * e.KL; v.SR += (Sample(d, v.At - e.DR * v.Step, v.Loop) - v.SR) * e.KR; float m = 1; if (v.Bed) { dk += (1 - dk) * 0.00006f; m = dk; }
                    float l = v.SL * e.L * m, r = v.SR * e.R * m; o[i * 2] += l; o[i * 2 + 1] += r; send[i] += (l + r) * v.Send; v.At += v.Step;
                }
            }
            duck = 1 - (1 - duck) * MathF.Pow(1 - 0.00006f, frames); voices.RemoveAll(v => v.Dead);
        }
        if (mix.Length < o.Length) mix = new float[o.Length]; var tune = mix.AsSpan(0, o.Length); tune.Clear(); Music.Mix(tune, duck);
        for (int i = 0; i < frames; i++)
        {   // the echo, then a soft ceiling: many explosions at once get dense instead of crackling
            float l = o[i * 2], r = o[i * 2 + 1]; room.Next(send[i], ref l, ref r); l = MathF.Tanh(l * Volume + tune[i * 2]); r = MathF.Tanh(r * Volume + tune[i * 2 + 1]); o[i * 2] = l; o[i * 2 + 1] = r; Peak = MathF.Max(Peak, MathF.Max(MathF.Abs(l), MathF.Abs(r)));
        }
    }
    static float Cut(float f) => 1 - MathF.Exp(-MathF.Tau * MathF.Min(f, 20000) / Rate);
    /// <summary>What each ear gets from a sound at this place. Range: the distance at which it has dropped to half.</summary>
    static Ear Place(Vector2? at, float vol, float range, float tone = 20000)
    {
        if (at is not { } p) { float k = Cut(tone); return new Ear { L = vol * 0.7f, R = vol * 0.7f, KL = k, KR = k }; }
        var d = Track.Fold(p) is var sf ? sf.Pos + sf.Up - ear : default; float dist = d.Length(), near = vol / (1 + MathF.Pow(MathF.Max(0, dist - 3) / range, 2)), body = MathF.Min(1, dist / 2.5f); var n = dist > 0.01f ? d / dist : default;
        float x = Vector3.Dot(n, right) * body, back = MathF.Max(0, -Vector3.Dot(n, ahead)) * body, air = MathF.Min(tone, 18000 * MathF.Exp(-dist / 55) * (1 - 0.75f * back)), side = MathF.Abs(x);
        float far = Cut(air * (1 - 0.78f * side)), close = Cut(air); return new Ear { L = near * MathF.Sqrt((1 - 0.94f * x) * 0.5f), R = near * MathF.Sqrt((1 + 0.94f * x) * 0.5f), DL = x > 0 ? x * 29 : 0, DR = x < 0 ? -x * 29 : 0, KL = x > 0 ? far : close, KR = x < 0 ? far : close };
    }
    public static void Play(string name, float vol = 1, Vector2? at = null, float pitch = 1, float vary = 0, float range = 20, float echo = 0.12f)
    {
        if (!bank.TryGetValue(name, out var s)) return; var e = Place(at, vol, range); if (e.L + e.R < 0.012f) return; double now = Environment.TickCount64 / 1000.0; if (at != null && last.TryGetValue(name, out double t) && now - t < 0.045) return; last[name] = now; // never the same sound twice in one instant
        float st = pitch * (1 + (rng.NextSingle() * 2 - 1) * vary); lock (gate) { if (voices.Count < 72) voices.Add(new Voice { Data = s, Step = st, StepTo = st, Now = e, To = e, Send = at == null ? 0 : echo }); }
    }
    static void Loop(int car, int slot, string name, float vol, Vector2? at, float pitch, float range, float tone = 20000)
    {
        ref var v = ref loops[car, slot]; var e = vol > 0 ? Place(at, vol, range, tone) : v?.To ?? default; if (vol <= 0) e.L = e.R = 0; if (v == null && e.L + e.R < 0.004f || !bank.TryGetValue(name, out var s)) return;
        lock (gate)
        {
            if (v == null) { voices.Add(v = new Voice { Data = s, Loop = true, Bed = true, Send = 0.03f, At = rng.NextDouble() * (s.Length - 2), Step = pitch, Now = e }); v.Now.L = v.Now.R = 0; } v.To = e; v.StepTo = pitch;
            if (e.L + e.R < 0.004f && v.Now.L + v.Now.R < 0.004f) { v.Dead = true; v = null; }
        }
    }
    public static void Silence() { lock (gate) { for (int i = 0; i < World.Max; i++) for (int k = 0; k < Slots; k++) { if (loops[i, k] is { } v) { v.To.L = v.To.R = 0; if (v.Now.L + v.Now.R < 0.004f) { v.Dead = true; loops[i, k] = null; } } } } }
    public static void Listen(Vector3 at, Vector3 forward) { ear = at; ahead = Vector3.Normalize(new Vector3(forward.X, 0, forward.Z)); right = Vector3.Cross(ahead, Vector3.UnitY); }

    /// <summary>Keeps the engines, tyres, nitro and siren going. Besides your own car only the three closest are heard.</summary>
    public static void Step(View v, Camera3D cam, float dt)
    {
        var me = v.Mine is { S.Alive: true } q0 ? q0 : null; var mine = me?.S.Vel ?? default; Listen(me != null ? me.Seat().Pos + Vector3.UnitY : cam.Position, cam.Target - cam.Position); EnginesHeard = 0;
        Span<float> far = stackalloc float[World.Max]; for (int i = 0; i < World.Max; i++) far[i] = v.Cars[i].On && v.Cars[i].S.Alive && i != v.Me ? Vector2.Distance(v.Cars[i].Pos, new(ear.X, ear.Z)) : 1e9f;
        for (int i = 0; i < World.Max; i++)
        {
            var c = v.Cars[i]; ref var s = ref c.S; bool on = c.On && s.Alive, own = i == v.Me; int closer = 0; if (!own) for (int k = 0; k < World.Max; k++) if (far[k] < far[i] || far[k] == far[i] && k < i) closer++; bool heard = on && (own || closer < 3 && far[i] < 45);
            float speed = on ? s.Vel.Length() : 0, gain = (speed - was[i]) / MathF.Max(dt, 0.001f); was[i] = speed; ref int g = ref gear[i]; shift[i] -= dt;
            if (g < tops.Length - 1 && speed > tops[g] * 0.97f) { g++; shift[i] = 0.14f; } else if (g > 0 && speed < tops[g - 1] * 0.84f) g--;
            float revs = MathF.Max(g == 0 ? 0.16f + 0.20f * Math.Clamp(speed / 4, 0, 1) : 0, speed / tops[g]); if (on && s.Spin > 0) revs = 0.9f; float want = 200 * MathF.Min(1.02f, revs); hz[i] += (want - hz[i]) * (1 - MathF.Exp(-14 * dt));
            float load = shift[i] > 0 ? 0.05f : s.Boosting ? 1 : gain > 1.5f ? 0.9f : gain < -4 ? 0.1f : speed < 1 ? 0.25f : 0.6f; pull[i] += (load - pull[i]) * (1 - MathF.Exp(-(shift[i] > 0 ? 30 : 9) * dt));
            var away = c.Pos - new Vector2(ear.X, ear.Z); float dist = away.Length(), pass = own || dist < 1 ? 1 : 1 - Math.Clamp(Vector2.Dot(s.Vel - mine, away / dist) / 300, -0.22f, 0.22f); // pitch drops as a car rushes past
            float size = s.Kind switch { 1 => 0.72f, 2 => 0.58f, CarKind.Bike => 1.22f, _ => 0.85f }, f = MathF.Max(27, hz[i]), p = pull[i], vol = !heard ? 0 : own ? 0.85f * (0.45f + 0.55f * p) * (0.65f + 0.35f * f / 200) : 1.1f * (0.6f + 0.4f * p), tone = (own ? 1400 : 1100) + 7000 * p * p; if (heard) EnginesHeard++;
            int a = 0; while (a < Engines - 2 && f > level[a + 1]) a++; float mix = Math.Clamp(MathF.Log(f / level[a]) / MathF.Log(level[a + 1] / level[a]), 0, 1);
            for (int k = 0; k < Engines; k++) { float w = k == a ? MathF.Cos(mix * MathF.PI / 2) : k == a + 1 ? MathF.Sin(mix * MathF.PI / 2) : 0; Loop(i, k, levelName[k], vol * w, own ? null : c.Pos, f / level[k] * size * pass, 8, tone); }
            float side = on ? MathF.Abs(Vector2.Dot(s.Vel, new Vector2(-MathF.Sin(c.Yaw), MathF.Cos(c.Yaw)))) : 0, slide = on && s.Slip <= 0 ? Math.Clamp((side - 3) / 9, 0, 1) * (s.Drifting ? 1 : 0.6f) : 0; if (on && s.Spin > 0) slide = 0.8f; bool flat = on && s.Flat != 0 && speed > 6; Vector2? at = own ? null : c.Pos;
            Loop(i, Skid, "skid", !heard ? 0 : MathF.Max(slide * 0.26f, flat ? 0.14f : 0), at, flat && slide < 0.3f ? 0.5f : 0.82f + 0.16f * slide, 9, 5500); 
            // Nitro: a punch when it lights, a deep push while it burns, and a breath when it stops.
            bool burn = on && s.Boosting; if (burn != burning[i] && heard) { if (burn) { Play("boost", own ? 0.85f : 0.45f, at, 1, 0.02f, 14, 0.12f); if (own) duck = MathF.Min(duck, 0.7f); } else Play("vent", own ? 0.42f : 0.22f, at, 1, 0.05f, 10); } burning[i] = burn;
            gas[i] += ((burn ? 1 : 0) - gas[i]) * (1 - MathF.Exp(-(burn ? 7 : 12) * dt)); Loop(i, Nitro, "nos", heard && gas[i] > 0.02f ? gas[i] * (own ? 0.50f : 0.28f) : 0, at, pass, 9);
            // At high speed a deep roar grows out of the engine, slowly enough that you never hear it start.
            { float fast = on && (own || heard) ? Math.Clamp((speed - 50) / 32, 0, 1) : 0; roar[i] += (fast - roar[i]) * (1 - MathF.Exp(-1.5f * dt)); float q = roar[i] * roar[i] * (3 - 2 * roar[i]); Loop(i, Thrust, "thrust", q > 0.01f ? q * (own ? 0.34f : 0.20f) : 0, at, (0.86f + 0.26f * roar[i]) * pass, 10); }
            Loop(i, Scrape, "grind", on && s.Grind > 0 && (own || heard) ? 0.24f + 0.10f * MathF.Min(1, s.Grind / 4) : 0, at, 0.8f + 0.45f * s.Heat, 12); Loop(i, Air, "wind", own && on ? (s.Kind == CarKind.Race && s.UltT > 0 ? 0.55f : 0.30f) * s.Draft : 0, null, 1.5f + 0.4f * s.Draft, 9, 3800);
             Loop(i, Siren, "siren", on && s.Kind is 1 or CarKind.Ambulance && s.UltT > 0 ? 0.30f * MathF.Min(1, s.UltT * 2) : 0, at, pass * (s.Kind == 1 ? 1 : 1.22f), 30);
            if (own && on && s.Fix > lastFix[i] + 0.05f) Play("wrench", 0.6f, null, 1 + s.Fix * 0.4f, 0.04f); lastFix[i] = s.Fix;
        }
    }
    public static readonly string[] Names = ["engine1", "engine2", "engine3", "engine4", "engine5", "nitro", "skid", "siren", "shot1", "shot2", "shot3", "hit", "clang", "boom", "wreck", "launch", "ram", "drop", "strip", "pickup", "ready", "tick", "click", "beep", "go", "shield", "block", "pop", "flat", "wrench", "fixed", "ice", "boost", "thrust", "vent", "grind", "wind", "nos"];
    public static bool Has(string n) => bank.ContainsKey(n); public static int Playing { get { lock (gate) return voices.Count; } }

    public static void OnEvent(GameEvent e, View v)
    {
        bool mine = e.A == v.Me, hurt = e.B == v.Me, me = mine || hurt; Vector2 p = e.Pos; switch (e.Type)
        {
            case Ev.Shot when e.B == 254: round = (round + 1 + rng.Next(2)) % 3; Play("shot" + (round + 1), mine ? 0.30f : 0.32f, mine ? null : p, 1.35f, 0.04f, 13, 0.15f); break;
            case Ev.Shot: round = (round + 1 + rng.Next(2)) % 3; Play("shot" + (round + 1), mine ? 0.95f : 0.85f, mine ? null : p, 1, 0.03f, 18, 0.25f); if (mine) duck = MathF.Min(duck, 0.55f); break;
            case Ev.Crash: Play("ram", 0.45f + e.B / 70f, p, 0.75f, 0.08f, 16, 0.2f); if (e.B > 14) Play("clang", 0.35f, p, 0.7f, 0.1f, 14); break;
            case Ev.Hit: Play("hit", hurt ? 0.8f : 0.35f, hurt ? null : p, hurt ? 0.8f : 1, 0.12f, 14); break;
            case Ev.Clang: Play("clang", me ? 0.5f : 0.3f, p, 0.85f, 0.15f, 14); break;
            case Ev.Boom: Play("boom", 1, p, 0.9f, 0.08f, 30, 0.35f); Duck(p); break; case Ev.Wreck: Play("wreck", 1.1f, p, 0.92f, 0.06f, 34, 0.35f); Duck(p); break;
            case Ev.Launch: Play("launch", 0.7f, p, 0.9f, 0.05f, 22, 0.2f); break; case Ev.Ram: Play("ram", 0.85f, p, 0.9f, 0.1f, 16, 0.2f); break;
            case Ev.MineDrop: Play("drop", 0.5f, p, 0.9f, 0.05f, 12); break; case Ev.Strip: Play("strip", 0.5f, p, e.B == 1 ? 0.6f : 0.85f, 0.04f, 14); break;
            case Ev.Jump: Play("launch", mine ? 0.35f : 0.2f, p, 0.55f, 0.05f); break; case Ev.Land: Play("flat", mine ? 0.5f : 0.3f, p, 0.6f, 0.06f); Play("skid", 0.3f, p, 1.1f); break;
            case Ev.Flat: Play("flat", 0.8f, p, 0.9f, 0.08f, 16, 0.2f); break; case Ev.Fixed: Play("fixed", mine ? 0.5f : 0.2f, p, 1, 0, 10); break;
            case Ev.Oil: Play("skid", 0.45f, p, 0.5f, 0.05f, 12); Play("drop", 0.4f, p, 0.7f, 0.05f, 12); break; case Ev.Wave: Play("boom", mine ? 0.9f : 0.7f, p, 0.62f, 0.04f, 30, 0.35f); Play("block", 0.35f, p, 0.5f, 0, 20); Duck(p); break; case Ev.Big: Play("shield", mine ? 0.6f : 0.35f, p, 0.5f, 0, 16); if (mine) Play("ready", 0.3f, null, 0.6f); break; case Ev.Metal: Play("clang", mine ? 0.9f : 0.5f, p, 0.5f, 0, 20, 0.3f); Play("wrench", mine ? 0.5f : 0.3f, p, 0.6f, 0, 14); if (mine) Play("ready", 0.3f, null, 0.8f); break;
            case Ev.Dome: Play("shield", 0.35f, p, 0.8f, 0, 12); break; case Ev.Block: Play("block", 0.25f, p, 0.8f, 0.12f, 12); break; case Ev.Pop: Play("pop", 0.45f, p, 0.9f, 0, 14); break;
            case Ev.Pickup: if (mine) Play("pickup", 0.2f); break; case Ev.Ult: if (e.B == 0) Play("ice", 0.7f, p, 0.9f); else if (e.B == 2) { Play("launch", 0.9f, p, 0.7f); Play("fixed", 0.4f, p); } else if (e.B == 4) { Play("launch", 0.7f, p, 1.3f); Play("strip", 0.4f, p, 1.3f); } else if (e.B == 5) Play("vent", 0.7f, p, 0.7f); else if (e.B == 3) { Play("pop", 0.6f, p, 0.55f); Play("wrench", 0.6f, p, 1.3f); } else if (e.B == CarKind.Taxi) { Play("go", 0.55f, p, 0.62f, 0, 24); Play("pop", 0.4f, p, 1.2f); } else if (e.B == CarKind.Ambulance) Play("vent", 0.7f, p, 0.8f); break;
            case Ev.Ride: Play("clang", 0.55f, p, 0.8f, 0.03f, 22); Play("ready", mine || e.B == v.Me ? 0.45f : 0.2f, p, 0.8f); break; case Ev.DropOff: Play("vent", 0.4f, p, 1.2f); break; case Ev.Heal: Play("fixed", mine ? 0.6f : 0.25f, p, 1.1f); break;
            case Ev.Hop: Play("drop", mine ? 0.34f : 0.16f, p, 0.75f, 0.06f, 9); break; case Ev.Grind: Play("clang", mine ? 0.45f : 0.3f, p, 1.25f, 0.08f, 12); break; case Ev.Hook: Play("clang", 0.6f, p, 0.7f, 0.05f, 22); if (me) Play("strip", 0.5f, null, 0.8f); break;
            case Ev.Fuel: if (mine) { Play("ready", 0.30f, null, 1.35f); } break;
            case Ev.Beep: Play("beep", 0.35f); break; case Ev.Go: Play("go", 0.5f); break; case Ev.Lap: if (mine) Play("ready", 0.35f); break; case Ev.Finish: if (mine) Play("go", 0.5f, null, 0.75f); break;
        }
    }
    /// <summary>A close explosion pushes the engines into the background for a moment.</summary>
    static void Duck(Vector2 p) { float d = Vector2.Distance(p, new(ear.X, ear.Z)); if (d < 40) duck = MathF.Min(duck, 0.45f + 0.55f * d / 40); }
}
