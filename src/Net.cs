using System.Collections.Concurrent;
using System.Net;
using System.Net.Sockets;
using System.Numerics;
using System.Security.Cryptography;
namespace Blurred;

/// <summary>A join or reply code: where a player can be reached, plus the key for this match.</summary>
public readonly record struct Code(bool Reply, IPEndPoint Public, IPEndPoint Lan, uint Key)
{
    const string Abc = "ABCDEFGHJKLMNPQRSTUVWXYZ23456789";
    public override string ToString()
    {
        var b = new List<byte> { (byte)(Reply ? 0xB1 : 0xA1) };
        foreach (var e in new[] { Public, Lan }) { b.AddRange(e.Address.GetAddressBytes()); b.Add((byte)(e.Port >> 8)); b.Add((byte)e.Port); }
        b.AddRange(BitConverter.GetBytes(Key));
        byte sum = 7; foreach (var x in b) sum = (byte)(sum * 31 + x); b.Add(sum);
        var s = new System.Text.StringBuilder(); int acc = 0, bits = 0;
        foreach (var x in b) { acc = acc << 8 | x; bits += 8; while (bits >= 5) { s.Append(Abc[acc >> (bits -= 5) & 31]); acc &= (1 << bits) - 1; } }
        if (bits > 0) s.Append(Abc[acc << (5 - bits) & 31]);
        return string.Join("-", s.ToString().Chunk(6).Select(c => new string(c)));
    }
    public static Code? Parse(string? text)
    {
        if (text == null || text.Length > 200) return null;
        var b = new List<byte>(); int acc = 0, bits = 0;
        foreach (char ch in text.ToUpperInvariant())
        {
            if (ch == '-' || char.IsWhiteSpace(ch)) continue;
            int v = Abc.IndexOf(ch); if (v < 0) return null;
            acc = acc << 5 | v; bits += 5; if (bits >= 8) { b.Add((byte)(acc >> (bits -= 8))); acc &= (1 << bits) - 1; }
        }
        if (b.Count != 18 || b[0] is not (0xA1 or 0xB1)) return null;
        byte sum = 7; foreach (var x in b.Take(17)) sum = (byte)(sum * 31 + x);
        if (sum != b[17]) return null;
        var a = b.ToArray();
        IPEndPoint E(int o) => new(new IPAddress(a.AsSpan(o, 4)), a[o + 4] << 8 | a[o + 5]);
        return new Code(a[0] == 0xB1, E(1), E(7), BitConverter.ToUInt32(a, 13));
    }
}

/// <summary>UDP socket that also finds its own public address via STUN. Time is fed in so tests can run fast.</summary>
public sealed class Link : IDisposable
{
    readonly Socket sock; readonly byte[] buf = new byte[2048];
    public readonly IPEndPoint Lan; public IPEndPoint? Public; public bool StrictNat, StunDone;
    public double Now; readonly bool stun; double nextStun; int stunTries;
    readonly ConcurrentQueue<IPEndPoint> servers = new(); IPEndPoint[] stunEps = []; readonly Dictionary<string, int> seenPorts = new();
    public double SimLoss, SimLag; readonly Random rng = new(1); readonly List<(double at, byte[] d, IPEndPoint to)> delayed = new();
    public const int BasePort = 47810;

    public Link(bool useStun, bool wellKnownPort)
    {
        sock = new Socket(AddressFamily.InterNetwork, SocketType.Dgram, ProtocolType.Udp) { Blocking = false, EnableBroadcast = true };
        if (OperatingSystem.IsWindows()) sock.IOControl(unchecked((int)0x9800000C), new byte[4], null); // ignore "port unreachable" resets
        bool ok = false;
        for (int i = 0; wellKnownPort && i < 4 && !ok; i++) try { sock.Bind(new IPEndPoint(IPAddress.Any, BasePort + i)); ok = true; } catch (SocketException) { }
        if (!ok) sock.Bind(new IPEndPoint(IPAddress.Any, 0));
        var ip = IPAddress.Loopback;
        try { using var t = new Socket(AddressFamily.InterNetwork, SocketType.Dgram, ProtocolType.Udp); t.Connect("192.0.2.1", 9); ip = ((IPEndPoint)t.LocalEndPoint!).Address; } catch (SocketException) { }
        Lan = new IPEndPoint(ip, ((IPEndPoint)sock.LocalEndPoint!).Port);
        stun = useStun;
        if (stun)
            foreach (var (h, p) in new[] { ("stun.l.google.com", 19302), ("stun.cloudflare.com", 3478) })
                Task.Run(async () => { try { var a = (await Dns.GetHostAddressesAsync(h, AddressFamily.InterNetwork)).FirstOrDefault(); if (a != null) servers.Enqueue(new IPEndPoint(a, p)); } catch { } });
        else StunDone = true;
    }
    public void Send(byte[] d, IPEndPoint to)
    {
        if (SimLoss > 0 || SimLag > 0) { if (rng.NextDouble() >= SimLoss) delayed.Add((Now + SimLag * (0.8 + 0.4 * rng.NextDouble()), d, to)); return; }
        Raw(d, to);
    }
    public int Largest;
    void Raw(byte[] d, IPEndPoint to) { Largest = Math.Max(Largest, d.Length); try { sock.SendTo(d, to); } catch (SocketException) { } }

    public void Poll(double dt, Action<byte[], IPEndPoint> on)
    {
        Now += dt;
        for (int i = delayed.Count - 1; i >= 0; i--) if (delayed[i].at <= Now) { Raw(delayed[i].d, delayed[i].to); delayed.RemoveAt(i); }
        if (stun)
        {
            while (servers.TryDequeue(out var e)) { stunEps = [.. stunEps, e]; nextStun = 0; }
            if (Now >= nextStun)
            {   // Quick retries at first, then slow repeats that keep the router mapping open.
                nextStun = Now + (Public == null ? 0.5 : 12); if (++stunTries > 12) StunDone = true;
                var q = new byte[20]; q[1] = 1; q[4] = 0x21; q[5] = 0x12; q[6] = 0xA4; q[7] = 0x42; RandomNumberGenerator.Fill(q.AsSpan(8));
                foreach (var s in stunEps) Raw(q, s);
            }
        }
        for (int n = 0; n < 500; n++)
        {
            EndPoint from = new IPEndPoint(IPAddress.Any, 0); int len;
            try { if (sock.Available == 0) break; len = sock.ReceiveFrom(buf, ref from); } catch (SocketException) { break; }
            var ep = (IPEndPoint)from; var d = buf.AsSpan(0, len).ToArray();
            if (len >= 20 && d[0] == 1 && d[1] == 1 && d[4] == 0x21 && d[5] == 0x12) { if (stunEps.Contains(ep)) Stun(d, ep); }
            else on(d, ep);
        }
    }
    void Stun(byte[] d, IPEndPoint from)
    {
        for (int o = 20; o + 4 <= d.Length;)
        {
            int type = d[o] << 8 | d[o + 1], len = d[o + 2] << 8 | d[o + 3];
            if (type == 0x20 && len >= 8 && o + 12 <= d.Length && d[o + 5] == 1)
            {
                int port = (d[o + 6] << 8 | d[o + 7]) ^ 0x2112;
                Public = new IPEndPoint(new IPAddress(new[] { (byte)(d[o + 8] ^ 0x21), (byte)(d[o + 9] ^ 0x12), (byte)(d[o + 10] ^ 0xA4), (byte)(d[o + 11] ^ 0x42) }), port);
                seenPorts[from.ToString()] = port; StrictNat = seenPorts.Values.Distinct().Count() > 1; StunDone = true;
            }
            o += 4 + (len + 3 & ~3);
        }
    }
    public void Dispose() => sock.Dispose();
}

public enum Msg : byte { Hello, Welcome, Punch, Input, Snap, Roster, Leave, Find, Found, Full, Track }

public sealed class CarView
{
    public bool On, Bot; public Car S; public Vector2 Pos; public float Yaw, Progress, FinishTime; public string Name = "";
    public int Place, FinishPlace, Wrecks, Ping;
    /// <summary>Takes the flying height back by part of a tick, like the position.</summary>
    public void Tick(float back, float prevY, float prevLean, bool prevAir)
    {   // Between two steps a flight is blended in the world itself: heights above the road would jump about on every slope.
        if (S.Hook > 0) S.HookAt -= S.HookVel * (Drive.Dt * back); if (S.Air <= 0 && !prevAir) return; float y = Track.Cur.Level(S.Pos) + S.Air; y += (prevY - y) * back; S.Air = MathF.Max(0.001f, y - Track.Cur.Level(Pos)); S.Lean += (prevLean - S.Lean) * back;
    }
    public Surf Seat() => Track.Seat(Pos, Yaw, S);
}
public sealed class View
{
    public readonly CarView[] Cars = Enumerable.Range(0, World.Max).Select(_ => new CarView()).ToArray();
    public readonly bool[] PadOn = new bool[32]; public List<Mine> Mines = new(); public List<Kit> Kits = new(); public List<Rocket> Rockets = new(); public List<Dome> Domes = new(); public List<Ice> Ices = new(); public List<Strip> Strips = new(); public float RocketLead;
    public Phase Phase; public float PhaseTime, RaceTime, EndTimer = -1; public int Laps = 3, Me = -1, Pace = 1; public float Speed => World.Paces[Pace].speed;
    public readonly List<GameEvent> New = new(); public uint LastEvent;
    public CarView? Mine => Me >= 0 && Cars[Me].On ? Cars[Me] : null;
}

public abstract class Session : IDisposable
{
    public readonly View V = new(); public byte Kind; public Link? Link; public string? Ended;
    public abstract void Update(double dt, Func<CInput> input);
    public abstract void Dispose();
    public const byte Proto = 19;
    public static byte[] Packet(Msg m, uint key, Action<BinaryWriter>? body = null)
    {
        var ms = new MemoryStream(); var w = new BinaryWriter(ms);
        w.Write((byte)'C'); w.Write((byte)'R'); w.Write(Proto); w.Write((byte)m); w.Write(key); body?.Invoke(w); w.Flush(); return ms.ToArray();
    }
    protected static bool Open(byte[] d, out Msg m, out uint key, out BinaryReader r)
    {
        m = 0; key = 0; r = null!;
        if (d.Length < 8 || d[0] != 'C' || d[1] != 'R' || d[2] != Proto) return false;
        m = (Msg)d[3]; key = BitConverter.ToUInt32(d, 4); r = new BinaryReader(new MemoryStream(d, 8, d.Length - 8)); return true;
    }
    public static string Clean(string s) { s = new string(s.Where(c => c >= ' ' && c < 256 && c != 127).Take(14).ToArray()).Trim(); return s == "" ? "Player" : s; }
}

public sealed class HostSession : Session
{
    public readonly World W; public readonly uint Key; public readonly int LocalId = -1; public bool Paused;
    sealed class Peer { public IPEndPoint Ep = null!; public ulong Cid; public int Id; public double Seen; public uint Ack, Time; public readonly SortedDictionary<uint, CInput> Q = new(); public uint ViewTick, Track; public bool Started, Chose; }
    readonly List<Peer> peers = new(); readonly List<(IPEndPoint ep, double until)> punch = new();
    double acc, nextPunch; string name; bool counting;
    public int Connected => peers.Count;
    public bool Punching => punch.Count > 0;

    public HostSession(string name, int bots, bool online, bool player = true, bool stun = true, int? seed = null)
    {
        this.name = name; W = new World(seed) { Mixed = seed == null }; Key = BitConverter.ToUInt32(RandomNumberGenerator.GetBytes(4));
        if (player) LocalId = W.Add(name, false)!.Id;
        W.SetBots(bots); V.Me = LocalId;
        if (online) Link = new Link(stun, true);
        Fill(0);
    }
    public Code? Invite => Link == null || !Link.StunDone ? null : new Code(false, Link.Public ?? Link.Lan, Link.Lan, Key);
    public bool AcceptReply(Code c)
    {
        if (!c.Reply || c.Key != Key) return false;
        foreach (var e in new[] { c.Public, c.Lan }) if (e.Port != 0) punch.Add((e, Link!.Now + 40));
        return true;
    }

    public override void Update(double dt, Func<CInput> input)
    {
        Link?.Poll(dt, Receive);
        if (Link != null)
        {
            if (Link.Now >= nextPunch)
            {
                nextPunch = Link.Now + 0.25; punch.RemoveAll(p => p.until < Link.Now);
                foreach (var p in punch) Link.Send(Packet(Msg.Punch, Key), p.ep);
            }
            foreach (var p in peers.ToArray()) if (Link.Now - p.Seen > 6) Drop(p);
        }
        if (Paused && peers.Count == 0) { Fill(1); return; } // alone, a pause really stops the race; with friends in it goes on
        // A new pace changes how fast inputs arrive, so every race starts with fresh, short queues.
        if (W.Phase == Phase.Countdown && !counting) foreach (var p in peers) { p.Started = false; while (p.Q.Count > 2) { p.Ack = p.Q.First().Key; p.Q.Remove(p.Ack); } } counting = W.Phase == Phase.Countdown;
        acc = Math.Min(acc + dt * W.Speed, 0.25 * W.Speed);
        while (acc >= Drive.Dt)
        {
            acc -= Drive.Dt;
            if (LocalId >= 0) { W.Racers[LocalId]!.In = input(); W.Racers[LocalId]!.Kind = Kind; }
            foreach (var p in peers) TakeInput(p);
            W.Step();
            foreach (var e in W.Events) if (e.Id > V.LastEvent) { V.LastEvent = e.Id; V.New.Add(e); }
            if (W.Tick % 2 == 0) foreach (var p in peers) Link!.Send(Snapshot(p), p.Ep);
            if (W.Tick % 20 == 0) SendRoster();
            if (W.Tick % 12 == 0) foreach (var p in peers) if (p.Track != Track.Cur.Hash) Link!.Send(Packet(Msg.Track, Key, w => { w.Write(Track.Cur.Hash); Track.Cur.Def.Write(w); }), p.Ep);
        }
        Fill((float)(acc / Drive.Dt));
    }
    void TakeInput(Peer p)
    {
        var r = W.Racers[p.Id]!;
        if (p.Q.Count == 0) return;                       // late packet: keep doing what they did last
        if (!p.Started) { if (p.Q.Count < 2) return; p.Started = true; }
        Btn merged = 0;
        do { var (seq, i) = p.Q.First(); p.Q.Remove(seq); p.Ack = seq; merged |= i.B & (Btn.Mine | Btn.Rocket | Btn.Shield | Btn.Ult | Btn.Fix | Btn.Strip | Btn.Oil | Btn.Hop | Btn.Wave); i.B |= merged; r.In = i; } while (p.Q.Count > 6);
    }
    void Drop(Peer p) { peers.Remove(p); W.Remove(p.Id); SendRoster(); }
    void SendRoster()
    {
        if (peers.Count == 0) return;
        var d = Packet(Msg.Roster, Key, w => { foreach (var r in W.All) { w.Write((byte)r.Id); w.Write(r.Bot); w.Write((ushort)Math.Min(9999, r.Ping)); w.Write(r.Name); } });
        foreach (var p in peers) Link!.Send(d, p.Ep);
    }
    static bool Private(IPAddress a) { var b = a.GetAddressBytes(); return b[0] is 10 or 127 || b[0] == 192 && b[1] == 168 || b[0] == 172 && b[1] is >= 16 and < 32 || b[0] == 169 && b[1] == 254; }

    void Receive(byte[] d, IPEndPoint from)
    {
        try
        {
            if (!Open(d, out var m, out uint key, out var r)) return;
            if (m == Msg.Find) { if (Private(from.Address)) Link!.Send(Packet(Msg.Found, Key, w => { w.Write(name); w.Write((byte)W.All.Count(x => !x.Bot)); }), from); return; }
            if (key != Key) return;
            if (m == Msg.Hello)
            {
                ulong cid = r.ReadUInt64(); string n = Clean(r.ReadString());
                var p = peers.Find(x => x.Cid == cid);
                if (p == null)
                {
                    var racer = W.Add(n, false);
                    if (racer == null) { Link!.Send(Packet(Msg.Full, Key), from); return; }
                    peers.RemoveAll(x => x.Id == racer.Id);
                    p = new Peer { Ep = from, Cid = cid, Id = racer.Id }; peers.Add(p);
                    p.Seen = Link!.Now; SendRoster();
                }
                p.Seen = Link!.Now;
                Link.Send(Packet(Msg.Welcome, Key, w => { w.Write(cid); w.Write((byte)p.Id); }), from);
                return;
            }
            var peer = peers.Find(x => x.Ep.Equals(from)); if (peer == null) return;
            if (m == Msg.Leave) { Drop(peer); return; }
            if (m != Msg.Input) return;
            peer.Seen = Link!.Now;
            uint track = r.ReadUInt32(), time = r.ReadUInt32(), view = r.ReadUInt32(); int lag = r.ReadUInt16(); int want = r.ReadByte(), c = r.ReadByte(); if (want < CarKind.All.Length && W.Racers[peer.Id] is { } rc) { rc.Kind = (byte)want; if (!peer.Chose) { peer.Chose = true; rc.S.Kind = rc.Kind; } }
            if (time > peer.Time) { peer.Time = time; peer.ViewTick = view; peer.Track = track; W.Racers[peer.Id]!.Ping = lag; }
            for (int k = 0; k < c && k < 12; k++)
            {
                uint seq = r.ReadUInt32();
                var i = new CInput { Throttle = Math.Max((sbyte)-127, r.ReadSByte()), Steer = Math.Max((sbyte)-127, r.ReadSByte()), Aim = r.ReadUInt16(), B = (Btn)r.ReadUInt16() };
                if (seq > peer.Ack && seq < peer.Ack + 600 && peer.Q.Count < 64) peer.Q.TryAdd(seq, i);
            }
        }
        catch (Exception e) when (e is IOException or ArgumentException or FormatException) { }
    }

    byte[] Snapshot(Peer p) => Packet(Msg.Snap, Key, w =>
    {
        w.Write(Track.Cur.Hash); w.Write(W.Tick); w.Write(p.Ack); w.Write(p.Time);
        w.Write((byte)W.Phase); w.Write((Half)(W.PhaseTime / W.Speed)); w.Write(W.RaceTime / W.Speed); w.Write((Half)(W.EndTimer / W.Speed)); w.Write((byte)(W.Laps | W.Pace << 4));
        uint pads = 0; for (int i = 0; i < Track.Pads.Length; i++) if (W.PadTimer[i] <= 0) pads |= 1u << i; w.Write(pads);
        w.Write((byte)W.All.Count());
        foreach (var r in W.All)
        {
            ref var c = ref r.S;
            w.Write((byte)r.Id); w.Write((byte)((c.Alive ? 1 : 0) | (c.Drifting ? 2 : 0) | (c.Boosting ? 4 : 0) | (c.Dry ? 8 : 0) | (c.Hop ? 16 : 0) | (c.Grind > 0 ? 32 : 0) | c.Hook << 6));
            w.Write(c.Pos.X); w.Write(c.Pos.Y); w.Write((Half)c.Vel.X); w.Write((Half)c.Vel.Y); w.Write(c.Yaw); w.Write((Half)c.YawRate); w.Write((Half)c.Steer);
            w.Write((Half)c.Boost); w.Write((Half)c.Charge); w.Write((Half)c.Nitro); w.Write((Half)c.Spin); w.Write((Half)c.FireCd); w.Write((Half)c.Safe);
            w.Write((byte)Math.Ceiling(c.Hp)); w.Write(c.Aim); w.Write(c.Ammo); w.Write(c.Mines); w.Write((ushort)c.Prev); w.Write((byte)(c.Flat | (c.Stomp ? 16 : 0))); w.Write(c.Strips); w.Write(c.Oils); w.Write(c.Waves); w.Write((Half)c.Big); w.Write((Half)c.Fix); w.Write((Half)c.Blades); w.Write((Half)c.Metal); w.Write((Half)c.Air); w.Write((Half)c.Vy); w.Write((Half)c.Lean); w.Write(c.Rockets); w.Write(c.Shields); w.Write(c.Kind); w.Write((Half)c.Ult); w.Write((Half)c.UltT); w.Write((Half)c.Slip); w.Write((byte)(Math.Clamp(c.Draft, 0, 1) * 255)); w.Write((Half)c.Flow); w.Write((byte)(Math.Clamp(c.Heat, 0, 1) * 255)); if (c.Kind == CarKind.Agent) w.Write((Half)c.Mag); if (c.Grind > 0) { w.Write((Half)c.Grind); w.Write((Half)c.Bal); } if (c.Hook > 0) { w.Write((Half)c.HookAt.X); w.Write((Half)c.HookAt.Y); w.Write((Half)c.HookVel.X); w.Write((Half)c.HookVel.Y); } w.Write((byte)(c.Taken | c.Fare << 4)); if (c.Taken > 0) { w.Write((Half)c.TowVel.X); w.Write((Half)c.TowVel.Y); w.Write((Half)c.TowYaw); } if (c.Kind == CarKind.Taxi) w.Write((Half)c.Calm); w.Write((sbyte)Math.Clamp(c.Shove * 8, -127, 127)); w.Write((Half)c.Roll); w.Write((byte)c.RollItem);
            w.Write(r.Progress); w.Write((byte)(r.Place | r.FinishPlace << 4)); w.Write((Half)(r.FinishTime / W.Speed)); w.Write((byte)Math.Min(255, r.Wrecks));
        }
        w.Write((byte)W.Mines.Count);
        foreach (var m in W.Mines) { w.Write(m.Id); w.Write((Half)m.Pos.X); w.Write((Half)m.Pos.Y); w.Write(m.Owner); }
        w.Write((byte)W.Kits.Count); foreach (var q in W.Kits) { w.Write(q.Id); w.Write((Half)q.Pos.X); w.Write((Half)q.Pos.Y); w.Write((Half)q.Age); }
        w.Write((byte)W.Rockets.Count);
        foreach (var m in W.Rockets) { w.Write(m.Id); w.Write((Half)m.Pos.X); w.Write((Half)m.Pos.Y); w.Write((Half)m.Ang); w.Write(m.Owner); }
        w.Write((byte)W.Domes.Count); foreach (var d in W.Domes) { w.Write(d.Id); w.Write(d.Owner); w.Write((byte)Math.Clamp(d.Hp, 0, 255)); w.Write((Half)d.Age); }
        var fresh = W.Ices.Where(q => q.Age < 0.6f).TakeLast(30).ToArray(); w.Write((byte)fresh.Length); foreach (var q in fresh) { w.Write(q.Id); w.Write((Half)q.Pos.X); w.Write((Half)q.Pos.Y); w.Write((byte)(q.Owner | (q.Oil ? 128 : 0) | (q.Fire ? 64 : 0))); } // sent a few times while new, everyone ages them alone
        w.Write((byte)W.Strips.Count); foreach (var q in W.Strips) { w.Write(q.Id); w.Write((Half)q.Pos.X); w.Write((Half)q.Pos.Y); w.Write((Half)q.Yaw); w.Write((Half)q.Half); w.Write((Half)q.Gap); w.Write((Half)q.Age); w.Write((byte)(q.Owner | (q.Block ? 128 : 0))); }
        var ev = W.Events.TakeLast(22).ToArray(); w.Write((byte)ev.Length);
        foreach (var e in ev) { w.Write(e.Id); w.Write((byte)e.Type); w.Write((Half)e.Pos.X); w.Write((Half)e.Pos.Y); w.Write(e.A); w.Write(e.B); if (e.Type is Ev.Shot or Ev.Clang) { w.Write((Half)e.Vel.X); w.Write((Half)e.Vel.Y); } }
    });

    void Fill(float a)
    {
        V.Phase = W.Phase; V.Pace = W.Pace; V.PhaseTime = W.PhaseTime / W.Speed; V.RaceTime = W.RaceTime / W.Speed; V.EndTimer = W.EndTimer / W.Speed; V.Laps = W.Laps; V.Mines = W.Mines; V.Kits = W.Kits; V.Rockets = W.Rockets; V.Domes = W.Domes; V.Ices = W.Ices; V.Strips = W.Strips; V.RocketLead = a * Drive.Dt;
        for (int i = 0; i < V.PadOn.Length; i++) V.PadOn[i] = W.PadTimer[i] <= 0;
        for (int i = 0; i < World.Max; i++)
        {
            var c = V.Cars[i]; var r = W.Racers[i]; c.On = r != null; if (r == null) continue;
            c.S = r.S; c.Name = r.Name; c.Bot = r.Bot; c.Progress = r.Progress; c.Place = r.Place; c.FinishPlace = r.FinishPlace; c.FinishTime = r.FinishTime / W.Speed; c.Wrecks = r.Wrecks; c.Ping = r.Ping;
            c.Pos = Vector2.Lerp(r.PrevPos, r.S.Pos, a); c.Yaw = r.PrevYaw + Track.Wrap(r.S.Yaw - r.PrevYaw) * a; c.Tick(1 - a, r.PrevY, r.PrevLean, r.PrevAir);
        }
    }
    public override void Dispose()
    {
        if (Link == null) return;
        Link.SimLag = Link.SimLoss = 0;
        for (int i = 0; i < 3; i++) foreach (var p in peers) Link.Send(Packet(Msg.Leave, Key), p.Ep);
        Link.Dispose();
    }
}

public sealed class ClientSession : Session
{
    sealed class Snap { public uint Tick; public readonly Car[] C = new Car[World.Max]; public readonly bool[] On = new bool[World.Max]; }
    readonly uint key; readonly string name; readonly ulong cid = BitConverter.ToUInt64(RandomNumberGenerator.GetBytes(8));
    readonly List<IPEndPoint> targets = new(); IPEndPoint? host; double acc, nextHello, lastSeen;
    readonly List<Snap> snaps = new(); readonly List<(uint seq, CInput i)> pending = new();
    uint seq; double renderTick, lead, unacked; Car pred; Vector2 prevPos; float prevYaw, prevY, prevLean; bool prevAir; void Was() { prevPos = pred.Pos; prevYaw = pred.Yaw; prevY = Track.Cur.Level(pred.Pos) + pred.Air; prevLean = pred.Lean; prevAir = pred.Air > 0; } bool has; Vector2 offPos; float offYaw;
    bool TrackOk; readonly double[] padHide = new double[32];
    public double Rtt; public float LastCorrection; public bool Joined => V.Me >= 0 && snaps.Count > 0;

    public ClientSession(string name, IEnumerable<IPEndPoint> eps, uint key, bool stun = true)
    {
        this.name = name; this.key = key; Link = new Link(stun, false);
        targets.AddRange(eps.Where(e => e.Port != 0).Distinct());
    }
    public Code? Reply => !Link!.StunDone ? null : new Code(true, Link.Public ?? Link.Lan, Link.Lan, key);

    public override void Update(double dt, Func<CInput> input)
    {
        Link!.Poll(dt, Receive);
        if (Ended != null) return;
        if (host == null)
        {
            if (Link.Now >= nextHello) { nextHello = Link.Now + 0.25; foreach (var t in targets) Link.Send(Packet(Msg.Hello, key, w => { w.Write(cid); w.Write(name); }), t); }
            return;
        }
        if (Link.Now - lastSeen > 6) { Ended = "Lost connection to the host"; return; }
        acc = Math.Min(acc + dt * V.Speed, 0.25 * V.Speed);
        while (acc >= Drive.Dt)
        {
            acc -= Drive.Dt;
            var i = input(); pending.Add((++seq, i)); if (pending.Count > 90) pending.RemoveAt(0);
            Was();
            if (has && pred.Alive)
            {
                var o = Drive.Step(ref pred, i, V.Phase == Phase.Countdown, V.Ices, V.Me, V.Strips); if ((o & Drive.Out.Jump) != 0) { Hopped(); V.New.Add(new GameEvent { Type = Ev.Jump, A = (byte)V.Me, Pos = pred.Pos }); } if ((o & Drive.Out.Round) != 0) prevPos = pred.Pos - pred.Vel * Drive.Dt; if ((o & Drive.Out.Land) != 0) V.New.Add(new GameEvent { Type = Ev.Land, A = (byte)V.Me, Pos = pred.Pos });
                if ((o & Drive.Out.Hop) != 0) V.New.Add(new GameEvent { Type = Ev.Hop, A = (byte)V.Me, Pos = pred.Pos }); if ((o & Drive.Out.Grind) != 0) V.New.Add(new GameEvent { Type = Ev.Grind, A = (byte)V.Me, Pos = pred.Pos }); if ((o & Drive.Out.Guns) != 0) { var b = World.Nose(pred, V.Me); V.New.Add(new GameEvent { Type = Ev.Shot, A = (byte)V.Me, B = 254, Pos = b.Pos, Vel = b.Vel }); }
                if ((o & Drive.Out.Shot) != 0) { var b = World.Muzzle(pred, V.Me); V.New.Add(new GameEvent { Type = Ev.Shot, A = (byte)V.Me, B = 1, Pos = b.Pos, Vel = b.Vel }); } // instant feedback
            }
            if (has && pred.Alive && pred.Roll <= 0 && pred.Air <= 2.5f)
                for (int b = 0; b < Track.Pads.Length; b++) if (V.PadOn[b] && Vector2.DistanceSquared(pred.Pos, Track.Pads[b]) < World.PadReach * World.PadReach)
                { V.PadOn[b] = false; padHide[b] = Link.Now + 0.6; V.New.Add(new GameEvent { Type = Ev.Pickup, A = (byte)V.Me, Pos = Track.Pads[b] }); } // pop right away
            float k = MathF.Exp(-9 * Drive.Dt); offPos *= k; offYaw *= k;
            Link.Send(Packet(Msg.Input, key, w =>
            {
                w.Write(TrackOk ? Track.Cur.Hash : 0); w.Write((uint)(Link.Now * 1000) + 1); w.Write((uint)Math.Max(0, renderTick + lead)); w.Write((ushort)Math.Min(9999, Rtt * 1000)); w.Write(Kind);
                var send = pending.TakeLast(8).ToArray(); w.Write((byte)send.Length);
                foreach (var (s, c) in send) { w.Write(s); w.Write(c.Throttle); w.Write(c.Steer); w.Write(c.Aim); w.Write((ushort)c.B); }
            }), host);
        }
        for (int q = V.Ices.Count - 1; q >= 0; q--) { var x = V.Ices[q]; x.Age += (float)dt * V.Speed; if (x.Age > x.Lasts) V.Ices.RemoveAt(q); else V.Ices[q] = x; }
        Interpolate(dt);
    }

    const double Behind = 4; // ticks
    void Interpolate(double dt)
    {
        if (snaps.Count == 0) return;
        V.RocketLead = (float)Math.Min(0.3, (Link!.Now - lastSeen) * V.Speed + unacked / 60);
        // Draw the others ~65 ms in the past so there is always a newer snapshot to glide towards.
        double want = snaps[^1].Tick + (Link!.Now - lastSeen) * 60 * V.Speed - Behind;
        renderTick += dt * 60 * V.Speed; double err = want - renderTick;
        if (Math.Abs(err) > 30) renderTick = want; else renderTick += err * Math.Min(1, dt * 4);
        // ...then project them forward to the moment our own car is at, so gaps, bumps and aim are true.
        double wantLead = Math.Min(20, Behind + unacked); lead += (wantLead - lead) * (lead == 0 ? 1 : Math.Min(1, dt * 2));
        while (snaps.Count > 2 && snaps[1].Tick <= renderTick) snaps.RemoveAt(0);
        var a = snaps[0]; var b = snaps.Count > 1 ? snaps[1] : a;
        float t = b.Tick == a.Tick ? 0 : Math.Clamp((float)((renderTick - a.Tick) / (b.Tick - a.Tick)), 0, 1.5f);
        for (int i = 0; i < World.Max; i++)
        {
            var c = V.Cars[i]; if (!c.On) continue;
            if (i == V.Me && has)
            {
                float f = (float)(acc / Drive.Dt);
                c.S = pred; c.Pos = Vector2.Lerp(prevPos, pred.Pos, f) + offPos; c.Yaw = prevYaw + Track.Wrap(pred.Yaw - prevYaw) * f + offYaw; c.Tick(1 - f, prevY, prevLean, prevAir); continue;
            }
            bool jump = !a.On[i] || !b.On[i] || a.C[i].Alive != b.C[i].Alive || Vector2.DistanceSquared(a.C[i].Pos, Track.Cur.Beside(b.C[i].Pos, a.C[i].Pos)) > 200;
            var (ca, cb) = (jump ? b.C[i] : a.C[i], b.C[i]); cb.Pos = Track.Cur.Beside(cb.Pos, ca.Pos);
            float fall = cb.Air > 0 && !jump ? Track.Cur.Shift(cb.Pos, ca.Pos) : 0; /* over a precipice heights count from far below */ if (!jump && cb.Air > 0 && ca.Air > 0) ca.Air -= fall; if (!jump && cb.Air > 0 && ca.Air <= 0 && !cb.Hop && cb.Grind <= 0) { float gap = (b.Tick - a.Tick) / 60f; ca = cb; ca.Pos -= cb.Vel * gap; ca.Air = MathF.Max(0.01f, cb.Air - cb.Vy * gap); } // took off in between: on the flat map that is a jump, in the world it is not
            c.S = cb; if (cb.Air > 0) c.S.Air = MathF.Max(0.01f, ca.Air + (cb.Air - ca.Air) * t); if (cb.Hook > 0) c.S.HookAt += cb.HookVel * ((float)(renderTick + lead - b.Tick) / 60); c.Pos = Vector2.Lerp(ca.Pos, cb.Pos, t); if (cb.Air > 0) { c.S.Air = MathF.Max(0.01f, c.S.Air + Track.Cur.Shift(cb.Pos, c.Pos)); c.S.Lean = ca.Lean + (cb.Lean - ca.Lean) * MathF.Min(1, t); } c.Yaw = ca.Yaw + Track.Wrap(cb.Yaw - ca.Yaw) * t;
            if (!cb.Alive || V.Phase == Phase.Countdown) continue;
            float s = (float)lead / 60, turn = (ca.YawRate + (cb.YawRate - ca.YawRate) * t) * s; var vel = Vector2.Lerp(ca.Vel, cb.Vel, t);
            // Turning and speeding up both go on while we look ahead: the change between the two snapshots says how.
            var gain = b.Tick == a.Tick ? default : (cb.Vel - ca.Vel) * (60f / (b.Tick - a.Tick)); float gl = gain.Length(); if (gl > 60) gain *= 60 / gl;
            int k9 = Track.Nearest(c.Pos); if (c.S.Air > 0 || Track.Cur.Tilt(k9, Vector2.Dot(c.Pos - Track.P[k9], Track.N[k9])) > 0.05f)
            {   // on a wall or in the air: run the real movement for that little while
                var q = c.S; q.Pos = c.Pos; q.Yaw = c.Yaw; q.Vel = vel; if (q.Air <= 0) q.Vel += gain * (s * 0.6f); var none = Drive.Out.None; int steps = (int)(s * 60); for (int z = 0; z < steps; z++) { q.Yaw += q.YawRate * Drive.Dt; Drive.Move(ref q, ref none); } float rest = s / Drive.Dt - steps; var next = q; next.Yaw += next.YawRate * Drive.Dt; var leap = Drive.Out.None; Drive.Move(ref next, ref leap); if (next.Air > 0 == q.Air > 0 && Vector2.DistanceSquared(next.Pos, q.Pos) < 16) { float y0 = Track.Cur.Level(q.Pos) + q.Air, y1 = Track.Cur.Level(next.Pos) + next.Air; q.Pos = Vector2.Lerp(q.Pos, next.Pos, rest); if (q.Air > 0) q.Air = MathF.Max(0.001f, y0 + (y1 - y0) * rest - Track.Cur.Level(q.Pos)); q.Yaw += Track.Wrap(next.Yaw - q.Yaw) * rest; q.Lean += (next.Lean - q.Lean) * rest; } c.Pos = q.Pos; c.Yaw = q.Yaw; c.S.Air = q.Air; c.S.Vy = q.Vy; c.S.Lean = q.Lean; continue;
            }
            c.Pos += (vel + gain * (s * 0.6f)) * s; c.Yaw += turn;
            int k = Track.Nearest(c.Pos); float lat = Vector2.Dot(c.Pos - Track.P[k], Track.N[k]), lim = Track.Edge(k, lat) - 1.25f;
            if (MathF.Abs(lat) > lim) c.Pos -= Track.N[k] * (lat - MathF.Sign(lat) * lim);
        }
    }

    void Receive(byte[] d, IPEndPoint from)
    {
        try
        {
            if (!Open(d, out var m, out uint k, out var r) || k != key) return;
            if (host == null)
            {
                if (m == Msg.Punch && targets.Count < 8 && !targets.Contains(from)) targets.Add(from);
                if (m == Msg.Full) Ended = "That game is full";
                if (m == Msg.Welcome && r.ReadUInt64() == cid) { int id = r.ReadByte(); if (id < World.Max) { V.Me = id; host = from; lastSeen = Link!.Now; } }
                return;
            }
            if (!from.Equals(host)) return;
            if (m == Msg.Leave) Ended = "The host closed the game";
            else if (m == Msg.Roster)
            {
                var s = r.BaseStream;
                while (s.Position < s.Length) { int id = r.ReadByte(); bool bot = r.ReadBoolean(); int ping = r.ReadUInt16(); string n = Clean(r.ReadString()); if (id < World.Max) { V.Cars[id].Name = n; V.Cars[id].Bot = bot; V.Cars[id].Ping = ping; } }
            }
            else if (m == Msg.Track)
            {
                uint hash = r.ReadUInt32(); if (TrackOk && hash == Track.Cur.Hash) return;
                var def = TrackDef.Read(r); Track.Load(def);
                if (Track.Cur.Problem != null || Track.Cur.Hash != hash) { Ended = "The host sent a broken track"; return; }
                TrackOk = true; snaps.Clear(); has = false; pending.Clear();
            }
            else if (m == Msg.Snap) ReadSnap(r);
        }
        catch (Exception e) when (e is IOException or ArgumentException or FormatException) { }
    }

    void ReadSnap(BinaryReader r)
    {
        uint hash = r.ReadUInt32(); if (hash != Track.Cur.Hash) { if (TrackOk) { TrackOk = false; } lastSeen = Link!.Now; return; }
        TrackOk = true;
        uint tick = r.ReadUInt32(); if (snaps.Count > 0 && tick <= snaps[^1].Tick) return;
        uint ack = r.ReadUInt32(), time = r.ReadUInt32();
        double now = Link!.Now; if (time > 0) { double rtt = Math.Max(0, now - (time - 1) / 1000.0); Rtt = Rtt == 0 ? rtt : Rtt * 0.9 + rtt * 0.1; }
        lastSeen = now;
        V.Phase = (Phase)r.ReadByte(); V.PhaseTime = (float)r.ReadHalf(); V.RaceTime = r.ReadSingle(); V.EndTimer = (float)r.ReadHalf(); { int lp = r.ReadByte(); V.Laps = lp & 15; V.Pace = Math.Min(World.Paces.Length - 1, lp >> 4); }
        uint pads = r.ReadUInt32(); for (int i = 0; i < V.PadOn.Length; i++) V.PadOn[i] = (pads >> i & 1) != 0 && now > padHide[i];
        var s = new Snap { Tick = tick }; int n = r.ReadByte();
        for (int q = 0; q < n; q++)
        {
            int id = r.ReadByte(); if (id >= World.Max) return; int fl = r.ReadByte();
            var c = new Car { Alive = (fl & 1) != 0, Drifting = (fl & 2) != 0, Boosting = (fl & 4) != 0, Dry = (fl & 8) != 0, Hop = (fl & 16) != 0, Hook = (byte)(fl >> 6) };
            float H() => (float)r.ReadHalf();
            c.Pos = new(r.ReadSingle(), r.ReadSingle()); c.Vel = new(H(), H()); c.Yaw = r.ReadSingle(); c.YawRate = H(); c.Steer = H();
            c.Boost = H(); c.Charge = H(); c.Nitro = H(); c.Spin = H(); c.FireCd = H(); c.Safe = H();
            c.Hp = r.ReadByte(); c.Aim = r.ReadUInt16(); c.Ammo = r.ReadByte(); c.Mines = r.ReadByte(); c.Prev = (Btn)r.ReadUInt16(); c.Flat = r.ReadByte(); c.Stomp = (c.Flat & 16) != 0; c.Flat &= 15; c.Strips = r.ReadByte(); c.Oils = r.ReadByte(); c.Waves = r.ReadByte(); c.Big = H(); c.Fix = H(); c.Blades = H(); c.Metal = H(); c.Air = H(); c.Vy = H(); c.Lean = H(); c.Rockets = r.ReadByte(); c.Shields = r.ReadByte(); c.Kind = (byte)Math.Min(CarKind.All.Length - 1, (int)r.ReadByte()); c.Ult = H(); c.UltT = H(); c.Slip = H(); c.Draft = r.ReadByte() / 255f; c.Flow = H(); c.Heat = r.ReadByte() / 255f; if (c.Kind == CarKind.Agent) c.Mag = H(); if ((fl & 32) != 0) { c.Grind = MathF.Max(0.001f, H()); c.Bal = H(); } if (c.Hook > 0) { c.HookAt = new(H(), H()); c.HookVel = new(H(), H()); } { int tf = r.ReadByte(); c.Taken = (byte)Math.Min(tf & 15, World.Max); c.Fare = (byte)Math.Min(tf >> 4, World.Max); } if (c.Taken > 0) { c.TowVel = new(H(), H()); c.TowYaw = H(); } if (c.Kind == CarKind.Taxi) c.Calm = H(); c.Shove = r.ReadSByte() / 8f; c.Roll = H(); c.RollItem = (Item)Math.Min(11, (int)r.ReadByte());
            var v = V.Cars[id]; v.Progress = r.ReadSingle(); int pl = r.ReadByte(); v.Place = pl & 15; v.FinishPlace = pl >> 4; v.FinishTime = H(); v.Wrecks = r.ReadByte();
            s.C[id] = c; s.On[id] = true;
        }
        for (int i = 0; i < World.Max; i++) V.Cars[i].On = s.On[i];
        var mines = new List<Mine>(); n = r.ReadByte();
        for (int q = 0; q < n; q++) mines.Add(new Mine { Id = r.ReadUInt16(), Pos = new((float)r.ReadHalf(), (float)r.ReadHalf()), Owner = r.ReadByte() });
        V.Mines = mines; n = r.ReadByte(); var kits = new List<Kit>(); for (int q = 0; q < n; q++) kits.Add(new Kit { Id = r.ReadUInt16(), Pos = new((float)r.ReadHalf(), (float)r.ReadHalf()), Age = (float)r.ReadHalf() }); V.Kits = kits;
        n = r.ReadByte(); var rockets = new List<Rocket>();
        for (int q = 0; q < n; q++) rockets.Add(new Rocket { Id = r.ReadUInt16(), Pos = new((float)r.ReadHalf(), (float)r.ReadHalf()), Ang = (float)r.ReadHalf(), Owner = r.ReadByte() });
        V.Rockets = rockets; n = r.ReadByte(); var domes = new List<Dome>(); for (int q = 0; q < n; q++) domes.Add(new Dome { Id = r.ReadUInt16(), Owner = (byte)Math.Min(World.Max - 1, (int)r.ReadByte()), Hp = r.ReadByte(), Age = (float)r.ReadHalf() });
        V.Domes = domes; n = r.ReadByte(); if (V.Phase is Phase.Lobby or Phase.Countdown) V.Ices.Clear(); for (int q = 0; q < n; q++) { var x = new Ice { Id = r.ReadUInt16(), Pos = new((float)r.ReadHalf(), (float)r.ReadHalf()), Owner = r.ReadByte() }; x.Oil = x.Owner > 127; x.Fire = (x.Owner & 64) != 0; x.Owner &= 7; if (!V.Ices.Any(y => y.Id == x.Id)) V.Ices.Add(x); } n = r.ReadByte(); var strips = new List<Strip>(); for (int q = 0; q < n; q++) { float G() => (float)r.ReadHalf(); var x = new Strip { Id = r.ReadUInt16(), Pos = new(G(), G()), Yaw = G(), Half = G(), Gap = G(), Age = G() }; int b = r.ReadByte(); x.Owner = (byte)(b & 7); x.Block = b > 127; if (float.IsFinite(x.Pos.X + x.Pos.Y + x.Yaw + x.Half + x.Gap + x.Age) && MathF.Abs(x.Half) < 40) strips.Add(x); } V.Strips = strips; n = r.ReadByte();
        for (int q = 0; q < n; q++)
        {
            var e = new GameEvent { Id = r.ReadUInt32(), Type = (Ev)r.ReadByte(), Pos = new((float)r.ReadHalf(), (float)r.ReadHalf()), A = r.ReadByte(), B = r.ReadByte() }; if (e.Type is Ev.Shot or Ev.Clang) { e.Vel = new((float)r.ReadHalf(), (float)r.ReadHalf()); e.Age = V.RocketLead; }
            if (e.Id <= V.LastEvent) continue;
            V.LastEvent = e.Id; if (!(e.Type is Ev.Shot or Ev.Pickup or Ev.Jump or Ev.Land or Ev.Hop or Ev.Grind && e.A == V.Me)) V.New.Add(e);
        }
        snaps.Add(s); if (snaps.Count > 40) snaps.RemoveAt(0);
        if (s.On[V.Me]) Reconcile(s.C[V.Me], ack);
    }

    /// <summary>Take the host's truth, replay inputs it has not seen yet, and hide any difference by easing it out.</summary>
    void Hopped() { Was(); prevPos = pred.Pos - pred.Vel * Drive.Dt; prevY -= pred.Vy * Drive.Dt; offPos = default; offYaw = 0; }
    void Reconcile(Car truth, uint ack)
    {
        pending.RemoveAll(p => p.seq <= ack);
        unacked = unacked == 0 ? pending.Count : unacked * 0.9 + pending.Count * 0.1;
        var old = pred; bool had = has; pred = truth; has = true;
        if (pred.Alive) foreach (var (_, i) in pending) { Was(); var o = Drive.Step(ref pred, i, V.Phase == Phase.Countdown, V.Ices, V.Me, V.Strips); if ((o & Drive.Out.Jump) != 0) Hopped(); else if ((o & Drive.Out.Round) != 0) prevPos = pred.Pos - pred.Vel * Drive.Dt; }
        if (pending.Count == 0 || !pred.Alive) Was();
        var d = Track.Cur.Beside(old.Pos, pred.Pos) - pred.Pos; LastCorrection = d.Length();
        if (had && old.Alive && truth.Alive && LastCorrection < 8 && (old.Air > 0 == pred.Air > 0 || old.Hop || pred.Hop)) { offPos += d; offYaw = Track.Wrap(offYaw + Track.Wrap(old.Yaw - pred.Yaw)); }
        else { offPos = default; offYaw = 0; }
    }
    public override void Dispose()
    {
        Link!.SimLag = Link.SimLoss = 0;
        if (host != null) for (int i = 0; i < 3; i++) Link.Send(Packet(Msg.Leave, key), host);
        Link.Dispose();
    }
}

/// <summary>Looks for games on the same home network.</summary>
public sealed class LanFinder : IDisposable
{
    readonly Link link = new(false, false); double next; public readonly Dictionary<IPEndPoint, (string name, int players, uint key, double seen)> Found = new();
    public void Update(double dt)
    {
        link.Poll(dt, (d, from) =>
        {
            try { if (d.Length > 9 && d[0] == 'C' && d[1] == 'R' && d[2] == Session.Proto && d[3] == (byte)Msg.Found) { var r = new BinaryReader(new MemoryStream(d, 8, d.Length - 8)); string n = Session.Clean(r.ReadString()); Found[from] = (n, r.ReadByte(), BitConverter.ToUInt32(d, 4), link.Now); } }
            catch (Exception e) when (e is IOException or ArgumentException or FormatException) { }
        });
        if (link.Now >= next) { next = link.Now + 1; for (int i = 0; i < 4; i++) link.Send(Session.Packet(Msg.Find, 0), new IPEndPoint(IPAddress.Broadcast, Link.BasePort + i)); }
        foreach (var k in Found.Where(f => link.Now - f.Value.seen > 4).Select(f => f.Key).ToArray()) Found.Remove(k);
    }
    public void Dispose() => link.Dispose();
}
