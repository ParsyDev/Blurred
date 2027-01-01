using System.Net;
using System.Numerics;
namespace Blurred;

/// <summary>Run with: Blurred.exe --selftest results.txt</summary>
public static class SelfTest
{
    /// <summary>How fast the bots get around: three laps on every built-in track, over a few seeds.</summary>
    public static string Bench()
    {
        var o = new System.Text.StringBuilder(); foreach (var d in new[] { TrackDef.Downtown(), TrackDef.Default(), TrackDef.Oval(), TrackDef.Glacier(), TrackDef.Summit() })
        {
            Track.Load(d); float len = Track.Count * Track.Step; var fast = new List<float>(); var all = new List<float>(); int wrecks = 0; for (int seed = 1; seed <= 4; seed++) { var w = new World(seed); w.SetBots(6); w.Laps = 3; w.StartRace(); var done = new float[World.Max]; int t = 0; for (; t < 60 * 240 && w.Phase != Phase.Results; t++) { w.Step(); foreach (var q in w.All) if (q.FinishPlace > 0 && done[q.Id] == 0) done[q.Id] = q.FinishTime; } var f = done.Where(x => x > 0).ToList(); if (f.Count > 0) fast.Add(f.Min()); all.AddRange(f); wrecks += w.All.Sum(q => q.Wrecks); }
            o.AppendLine($"{d.Name}: {len:0} m, winner {fast.Average():0.0} s ({len * 3 / fast.Average() * 3.6f:0} km/h average), all {all.Average():0.0} s, {all.Count} of 24 finished, wrecks {wrecks}");
        } return o.ToString();
    }
    public static int Run(string path, bool online)
    {
        var log = new List<string>(); int bad = 0;
        void Check(bool ok, string what) { log.Add((ok ? "PASS  " : "FAIL  ") + what); if (!ok) bad++; }
        try { (online ? (Action<Action<bool, string>>)Online : Offline)(Check); } catch (Exception e) { Check(false, "exception: " + e); }
        log.Add(bad == 0 ? "ALL PASSED" : bad + " FAILED"); File.WriteAllLines(path, log); return bad;
    }
    static void Offline(Action<bool, string> check)
    {
        float gap = 1e9f, bend = 0; int n = Track.Count;
        for (int i = 0; i < n; i++) { bend = MathF.Max(bend, MathF.Abs(Track.Bend[i])); for (int j = i + 1; j < n; j++) if (Math.Min(j - i, n - j + i) > 30) gap = MathF.Min(gap, Vector2.Distance(Track.P[i], Track.P[j])); }
        check(gap > 2 * Track.Half + 3, $"track does not overlap itself (closest {gap:0.0} m, length {Track.Length:0} m)");
        check(1 / bend > Track.Half + 2, $"no corner tighter than the walls allow (tightest radius {1 / bend:0.0} m)");

        var code = new Code(false, new IPEndPoint(IPAddress.Parse("203.0.113.9"), 54321), new IPEndPoint(IPAddress.Parse("192.168.1.7"), 47810), 0xDEADBEEF);
        check(Code.Parse(" " + code.ToString().ToLower() + "\n") is { } c2 && c2.Equals(code), $"join code survives copy and paste ({code})");
        check(Code.Parse("hello") == null && Code.Parse(code.ToString().Replace(code.ToString()[3], code.ToString()[3] == 'A' ? 'B' : 'A')) == null, "broken codes are rejected");

        foreach (var def in new[] { TrackDef.Downtown(), TrackDef.Default(), TrackDef.Oval(), TrackDef.Glacier(), TrackDef.Summit() }) { var bk = new Baked(def); check(bk.Problem == null, $"built-in track {def.Name} is valid ({bk.Length:0} m{(bk.Problem == null ? "" : ", " + bk.Problem + " at " + string.Join(",", Enumerable.Range(0, bk.Bad.Length).Where(q => bk.Bad[q])))})"); }
        var eight = new TrackDef { Points = [new(0, 0), new(80, 80), new(160, 0), new(160, 80), new(80, 0), new(0, 80)] }; check(new Baked(eight).Problem != null, "a track that crosses itself is refused");
        var rt = TrackDef.Read(new BinaryReader(new MemoryStream(TrackDef.Default().Bytes()))); check(new Baked(rt).Hash == new Baked(TrackDef.Default()).Hash, "tracks survive being sent to friends unchanged");

        // Track maker operations.
        var ed = new EditModel(TrackDef.Oval()); int c0 = ed.Def.Points.Count, at = ed.Insert(new(45, 2)); check(at == 1 && ed.Def.Points.Count == c0 + 1, "clicking the road adds a point in the right place");
        at = ed.Insert(new(-45, 0)); check(at == ed.Def.Points.Count - 1, "adding a point just before the start line works"); ed.Undo(); ed.Undo(); check(ed.Def.Points.Count == c0, "undo works");
        int r0 = ed.B.RowSpots.Count; ed.ToggleRow(new(0, 140)); int r1 = ed.B.RowSpots.Count; ed.ToggleRow(new(0, 140)); check(Math.Abs(r1 - r0) == 1 && ed.B.RowSpots.Count == r0, "item rows can be added and removed");
        var t0 = ed.B.T[0]; ed.Reverse(); check(Vector2.Dot(t0, ed.B.T[0]) < -0.9f && ed.B.Problem == null, "reversing flips the driving direction"); ed.StartAt(4); check(Vector2.Distance(ed.B.P[0], ed.Def.Points[0]) < 1, "start line can be moved");
        ed.Def.Points[2] = ed.Def.Points[7]; ed.Touch(); check(ed.B.P.All(p => float.IsFinite(p.X)) && ed.B.Problem != null, "stacked points are handled, not crashed on");

        // Rockets: two shots, one per side, straight ahead only. The mouse points sideways here on purpose.
        {   // Map maker: heights, objects and looks.
            var full = TrackDef.Oval(); while (full.Points.Count < TrackDef.MaxPoints) full.Points.Insert(1, (full.Points[0] + full.Points[1]) / 2); full.Fix(); while (full.Rows.Count < 10) full.Rows.Add(new(full.Rows.Count, 0)); while (full.Props.Count < TrackDef.MaxProps) full.Props.Add(new Prop { Kind = (PropKind)(full.Props.Count % Props.Count), Pos = new(300 + full.Props.Count, 300), Scale = 1.5f, Yaw = 1 });
            check(full.Bytes().Length < 1180, $"the biggest possible map still fits into one packet ({full.Bytes().Length} bytes)");
            var gl = TrackDef.Glacier(); gl.Theme = 3; gl.Scenery = false; var back = TrackDef.Read(new BinaryReader(new MemoryStream(gl.Bytes()))); check(back.Theme == 3 && !back.Scenery && back.Props.Count == gl.Props.Count && MathF.Abs(back.Heights[5] - gl.Heights[5]) < 0.11f && new Baked(back).Hash == new Baked(TrackDef.Read(new BinaryReader(new MemoryStream(back.Bytes())))).Hash, "hills, objects and look reach friends unchanged");
            var m = new EditModel(TrackDef.Oval()); m.Raise(3, 12); check(MathF.Abs(m.B.Height(m.Def.Points[3]) - 12) < 0.5f && m.B.Problem == null, "raising a point makes a hill"); m.Raise(3, 40); check(m.B.Problem?.Contains("steep") == true, "walls instead of hills are refused"); m.Raise(3, 0);
            int pr = m.Place(new Prop { Kind = PropKind.Barrier, Pos = m.B.P[60], Scale = 3, Yaw = MathF.Atan2(m.B.T[60].Y, m.B.T[60].X) }); check(m.B.Problem?.Contains("block") == true, "a fully blocked road is refused"); m.Change(pr, q => q with { Scale = 1 }); check(m.B.Problem == null, "a barrier you can pass is allowed"); m.Delete(pr); check(m.Def.Props.Count == 0, "objects can be deleted"); m.Undo(); check(m.Def.Props.Count == 1, "undo brings objects back");
            int hp = m.Def.Heights.Count; m.Insert(new(45, 2)); m.Reverse(); m.StartAt(2); m.Remove(3); check(m.Def.Heights.Count == m.Def.Points.Count && hp == m.Def.Heights.Count, "every point keeps its height through all edits");
            var old = System.Text.Json.JsonSerializer.Deserialize<TrackDef>("{\"Name\":\"Old\",\"Half\":9,\"Points\":[{\"X\":0,\"Y\":0},{\"X\":90,\"Y\":0},{\"X\":90,\"Y\":90},{\"X\":0,\"Y\":90}],\"Rows\":[]}", new System.Text.Json.JsonSerializerOptions { IncludeFields = true })!.Fix(); check(old.Heights.Count == 4 && new Baked(old).Problem == null, "maps saved by the old editor still open");
            var was = Track.Cur.Def; var bd = TrackDef.Oval(); var bb = new Baked(bd); float yaw = MathF.Atan2(bb.T[40].Y, bb.T[40].X); bd.Props.Add(new Prop { Kind = PropKind.Boost, Pos = bb.P[40], Yaw = yaw, Scale = 1 }); bd.Props.Add(new Prop { Kind = PropKind.Rock, Pos = bb.P[120], Yaw = 0, Scale = 1 }); Track.Load(bd);
            var c = new Car { Alive = true, Hp = 100, Pos = Track.P[30], Yaw = yaw, Vel = Track.T[30] * 40 }; float top = 0; for (int k = 0; k < 60; k++) { Drive.Step(ref c, new CInput { Throttle = 127 }, false); top = MathF.Max(top, c.Vel.Length()); } check(top > Drive.TopSpeed + 3, $"boost pads speed you up ({top:0.0} instead of {Drive.TopSpeed})");
            var h = new Car { Alive = true, Hp = 100, Pos = Track.P[110], Yaw = MathF.Atan2(Track.T[110].Y, Track.T[110].X), Vel = Track.T[110] * 40 }; float close = 99; for (int k = 0; k < 60; k++) { Drive.Step(ref h, new CInput { Throttle = 127 }, false); close = MathF.Min(close, Vector2.Distance(h.Pos, Track.P[120])); } check(close > 2.5f, $"placed rocks are solid (closest {close:0.0} m)");
            check(Track.Cur.Reach(Track.P[110], Vector2.Normalize(Track.P[120] - Track.P[110]), 75) < 20, "rocks stop bullets");
            Track.Load(TrackDef.Glacier()); var gw = new World(9); gw.SetBots(6); gw.StartRace(); for (int k = 0; k < 60 * 300 && gw.Phase != Phase.Results; k++) gw.Step(); check(gw.Phase == Phase.Results && gw.All.Count(q => q.FinishPlace > 0) >= 3, $"bots can race a hilly map with objects ({gw.All.Count(q => q.FinishPlace > 0)} finished, best {gw.All.Where(q => q.FinishPlace > 0).Select(q => q.FinishTime).DefaultIfEmpty(-1).Min():0} s)"); Track.Load(was);
        }
        foreach (bool inWay in new[] { true, false })
        {
            var rw0 = new World(1); rw0.SetBots(2); var sa = rw0.Racers[0]!; var sb = rw0.Racers[1]!; sa.Brain = sb.Brain = null; rw0.Step(); int st = Enumerable.Range(0, Track.Count).MinBy(q => Enumerable.Range(0, 20).Max(z => MathF.Abs(Track.Bend[(q + z) % Track.Count]))); // straightest bit of road
            sa.S.Pos = Track.P[st]; sa.S.Yaw = MathF.Atan2(Track.T[st].Y, Track.T[st].X); sa.S.Vel = default; sa.S.Rockets = 2; var side = new Vector2(-sa.S.Fwd.Y, sa.S.Fwd.X); sb.S.Pos = sa.S.Pos + sa.S.Fwd * 30 + side * (inWay ? 0 : 6.5f); sb.S.Safe = 0; sb.S.Vel = default;
            var aim = Drive.Aim(sa.S.Yaw + 1.2f); sa.In = new CInput { Aim = aim, B = Btn.Rocket }; rw0.Step(); sa.In.B = 0; rw0.Step(); sa.In.B = Btn.Rocket; rw0.Step(); bool two = rw0.Rockets.Count == 2 && sa.S.Rockets == 0 && rw0.Rockets.All(q => MathF.Abs(Track.Wrap(q.Ang - sa.S.Yaw)) < 0.01f); sa.In.B = 0;
            if (inWay) check(two, "rocket launcher fires exactly two, one per press, straight ahead whatever the mouse does"); for (int i = 0; i < 40; i++) rw0.Step();
            check(inWay ? sb.S.Hp < 50 || !sb.S.Alive || sa.Wrecks > 0 : sb.S.Hp == 100, inWay ? $"rockets hit and hurt a car straight ahead ({sa.Wrecks} wrecked, {sb.S.Hp:0} HP)" : "rockets do not home in on a car beside the line of fire");
        }
        var rw = new World(1); rw.SetBots(2); var ra = rw.Racers[0]!; ra.Brain = null; rw.Step();
        // Drifting fills nitro a little and never pushes.
        { var c = new Car { Alive = true, Hp = 100, Pos = Track.P[5], Yaw = MathF.Atan2(Track.T[5].Y, Track.T[5].X), Vel = Track.T[5] * 30 }; float half = 0, top = 0, peak = 0; bool pushed = false; c.Nitro = 0; for (int k = 0; k < 120; k++) { Drive.Step(ref c, new CInput { Throttle = 127, Steer = 127, B = Btn.Drift }, false); c.Pos = Track.P[5]; if (k == 59) half = c.Nitro; pushed |= c.Boosting; peak = MathF.Max(peak, c.Vel.Length()); } float full = c.Nitro; for (int k = 0; k < 60; k++) { Drive.Step(ref c, new CInput { Throttle = 127 }, false); pushed |= c.Boosting; c.Pos = Track.P[5]; top = MathF.Max(top, c.Vel.Length()); }
          check(!pushed && peak is > 30.5f and <= 34 && top <= Drive.TopSpeed + 0.5f && half > 0.05f && full > half * 1.5f && full < Drive.MaxNitro * 0.25f, $"drifting charges nitro slightly and builds up a little speed without a push (fastest while sliding {peak:0.0} from 30, {half:0.00} s after 1 s, {full:0.00} s after 2 s)"); }
        // Turret: every car must be able to hit every other car, whatever their order in the list, also while moving.
        var miss = new List<string>();
        for (int i = 0; i < 4; i++) for (int j = 0; j < 4; j++)
        {
            if (i == j) continue; var tw = new World(2); tw.SetBots(4); foreach (var q in tw.All) { q.Brain = null; q.S.Pos = Track.P[200 + q.Id * 20]; } tw.Step(); var me = tw.Racers[i]!; var he = tw.Racers[j]!; me.S.Ammo = 45; me.S.Safe = he.S.Safe = 0;
            for (int q = 0; q < 2; q++) { var r = q == 0 ? me : he; r.S.Pos = Track.P[20 + q * 8]; r.S.Yaw = MathF.Atan2(Track.T[20].Y, Track.T[20].X); r.S.Vel = r.S.Fwd * 30; }
            for (int k = 0; k < 30; k++) { var dd = he.S.Pos - me.S.Pos; dd += (he.S.Vel - me.S.Vel) * (dd.Length() / World.BulletSpeed); me.In = new CInput { Throttle = 127, Aim = Drive.Aim(MathF.Atan2(dd.Y, dd.X)), B = Btn.Fire }; he.In = new CInput { Throttle = 127 }; tw.Step(); } if (he.S.Hp > 70) miss.Add($"{i}->{j}");
        }
        check(miss.Count == 0, "turret hits moving cars for every shooter and target" + (miss.Count > 0 ? ": misses " + string.Join(" ", miss) : ""));
        {   // Bullets take time: standing still gets you hit, swerving away after the shot does not.
            float Left(bool dodge) { var w = new World(4); w.SetBots(2); var x = w.Racers[0]!; var y = w.Racers[1]!; x.Brain = y.Brain = null; int st = 20; x.S.Pos = Track.P[st]; y.S.Pos = Track.P[st + 20]; x.S.Safe = y.S.Safe = 0; x.S.Vel = y.S.Vel = default; x.S.Ammo = 1; var d = y.S.Pos - x.S.Pos; x.In = new CInput { Aim = Drive.Aim(MathF.Atan2(d.Y, d.X)), B = Btn.Fire }; var side = new Vector2(-d.Y, d.X) / d.Length(); for (int k = 0; k < 45; k++) { if (dodge && k > 2) y.S.Pos += side * 9 * Drive.Dt; w.Step(); } return y.S.Hp; }
            float still = Left(false), moved = Left(true); check(still < 100 && moved == 100, $"turret bullets fly and can be dodged at 40 m (HP standing {still:0}, swerving {moved:0})");
        }
        {   // Shield bubble: stops shots from outside, lets shots out, ends by damage or time, moves with its car.
            World Scene(bool inside, out Racer x, out Racer y) { var w = new World(5); w.SetBots(2); x = w.Racers[0]!; y = w.Racers[1]!; x.Brain = y.Brain = null; x.S.Pos = Track.P[20]; y.S.Pos = Track.P[32]; foreach (var q in new[] { x, y }) { q.S.Safe = 0; q.S.Vel = default; q.S.Ammo = 90; q.S.Rockets = 2; } var s = inside ? x : y; s.S.Shields = 1; s.In = new CInput { B = Btn.Shield }; w.Step(); s.In = default; return w; }
            CInput Fire(Racer a, Racer b, Btn k = Btn.Fire) { var d = b.S.Pos - a.S.Pos; a.S.Yaw = MathF.Atan2(d.Y, d.X); return new CInput { Aim = Drive.Aim(a.S.Yaw), B = k }; }
            var w1 = Scene(false, out var a1, out var b1); bool one = w1.Domes.Count == 1 && b1.S.Shields == 0; for (int k = 0; k < 60; k++) { a1.In = Fire(a1, b1); w1.Step(); } float hp1 = b1.S.Hp, dh = w1.Domes.Count > 0 ? w1.Domes[0].Hp : 0; a1.In = Fire(a1, b1, Btn.Rocket); w1.Step(); a1.In = default; for (int k = 0; k < 30; k++) w1.Step(); check(one && hp1 == 100 && b1.S.Hp == 100 && dh < Dome.MaxHp, $"shield bubble stops bullets and rockets from outside (car {b1.S.Hp:0}, bubble {dh:0} of {Dome.MaxHp:0})");
            bool broke = false; for (int k = 0; k < 300 && !broke; k++) { a1.In = Fire(a1, b1); a1.S.Ammo = 90; w1.Step(); broke = w1.Domes.Count == 0 && b1.S.Hp < 100; } check(broke, "enough hits break the bubble");
            var w2 = Scene(true, out var a2, out var b2); for (int k = 0; k < 60; k++) { a2.In = Fire(a2, b2); w2.Step(); } check(b2.S.Hp < 80, $"you can shoot out of the bubble (enemy {b2.S.Hp:0})"); a2.In = default; for (int k = 0; k < 60 * 10; k++) w2.Step(); check(w2.Domes.Count == 0, "the bubble ends after its time"); var w3 = Scene(true, out var a3, out _); a3.S.Vel = a3.S.Fwd * 30; a3.In = new CInput { Throttle = 127 }; for (int k = 0; k < 60; k++) w3.Step(); check(w3.Domes.Count == 1 && Vector2.Distance(w3.Domes[0].Pos, a3.S.Pos) < 1.5f, "the bubble rides along with the car");
        }
        {   // A slide carries its speed through and out of the corner.
            var c = new Car { Alive = true, Hp = 100, Pos = Track.P[24], Yaw = MathF.Atan2(Track.T[24].Y, Track.T[24].X), Vel = Track.T[24] * 40 }; float low = 99, high = 0, angle = 0; for (int k = 0; k < 75; k++) { bool d = k < 45; Drive.Step(ref c, new CInput { Throttle = 127, Steer = (sbyte)(d ? 110 : 0), B = d ? Btn.Drift : 0 }, false); c.Pos = Track.P[24]; float v = c.Vel.Length(); low = MathF.Min(low, v); if (d) high = MathF.Max(high, v); angle = MathF.Max(angle, MathF.Abs(Vector2.Dot(c.Vel, new(-c.Fwd.Y, c.Fwd.X)) / v)); }
            check(low > 39 && high < 42 && angle > 0.15f, $"a slide keeps its speed (40.0 in, never below {low:0.0}, at most {high:0.0} while sliding, {MathF.Asin(MathF.Min(1, angle)) * 57.3f:0} degrees sideways)");
        }
        {   // Tyres: shot flat one by one, they pull and slow the car, and hammering the repair button mends them.
            var w = new World(8); w.SetBots(2); var x = w.Racers[0]!; var y = w.Racers[1]!; x.Brain = y.Brain = null; int i0 = 20; float yaw = MathF.Atan2(Track.T[i0].Y, Track.T[i0].X);
            void Put() { y.S.Pos = Track.P[i0]; y.S.Yaw = yaw; y.S.Vel = default; y.S.Safe = 0; x.S.Pos = Track.P[i0] - y.S.Fwd * 9 + new Vector2(-y.S.Fwd.Y, y.S.Fwd.X) * 0.82f; x.S.Yaw = yaw; x.S.Vel = default; } Put(); x.S.Ammo = 90;
            for (int k = 0; k < 70 && y.S.Flat == 0; k++) { Put(); x.In = new CInput { B = Btn.Fire, Aim = Drive.Aim(yaw) }; w.Step(); } float hp = y.S.Hp; check(y.S.Flat == 8 && hp > 60, $"aimed shots burst exactly the tyre they hit (right rear, {hp:0} HP left)");
            (float v, float side) Run(byte flat) { var c = new Car { Alive = true, Hp = 100, Flat = flat, Pos = Track.P[24], Yaw = 0, Vel = new(40, 0) }; float a = 0; for (int k = 0; k < 90; k++) { Drive.Step(ref c, new CInput { Throttle = 127 }, false); a += c.YawRate / 60; c.Pos = Track.P[24]; } return (c.Vel.Length(), a); }
            var ok = Run(0); var right = Run(8); var left = Run(4); var four = Run(15); check(right.side > 0.15f && left.side < -0.15f && MathF.Abs(four.side) < 0.05f && right.v < ok.v - 1 && four.v < ok.v - 6 && four.v > 25, $"flat tyres pull to their side and slow down (top {ok.v:0} m/s, one flat {right.v:0}, all flat {four.v:0})");
            var f = new Car { Alive = true, Hp = 100, Flat = 15, Pos = Track.P[24] }; int presses = 0; for (int k = 0; k < 600 && f.Flat != 0; k++) { bool b = k % 8 == 0; if (b) presses++; Drive.Step(ref f, new CInput { B = b ? Btn.Fix : 0 }, false); } var held = new Car { Alive = true, Hp = 100, Flat = 1, Pos = Track.P[24] }; for (int k = 0; k < 300; k++) Drive.Step(ref held, new CInput { B = Btn.Fix }, false); check(f.Flat == 0 && presses is >= 12 and <= 14 && held.Flat == 1, $"hammering the button mends one tyre after the other ({presses} presses for four), holding it does not");
        }
        {   // Spike strip and roadblock.
            var w = new World(9); w.SetBots(2); var x = w.Racers[0]!; var y = w.Racers[1]!; x.Brain = y.Brain = null; int i0 = 30; void At(Racer r, int i, float lat, float v) { r.S.Pos = Track.P[i] + Track.N[i] * lat; r.S.Yaw = MathF.Atan2(Track.T[i].Y, Track.T[i].X); r.S.Vel = Track.T[i] * v; r.S.Safe = 0; r.PrevPos = r.S.Pos; r.PrevYaw = r.S.Yaw; }
            At(x, i0, 0, 0); At(y, 300, 0, 0); x.S.Strips = 1; x.In = new CInput { B = Btn.Strip }; w.Step(); x.In = default; bool laid = w.Strips.Count == 1 && x.S.Strips == 0; At(x, i0 - 12, 0, 75); for (int k = 0; k < 40; k++) w.Step(); bool own = x.S.Flat == 0; At(x, 200, 0, 0); At(y, i0 - 12, 0, 75); for (int k = 0; k < 75; k++) w.Step(); check(laid && own && System.Numerics.BitOperations.PopCount(y.S.Flat) == 2 && w.Strips.Count == 0, $"spike strip bursts exactly two tyres of a car at full speed, spares its owner and is used up (flat {y.S.Flat}, own {own})");
            x.S.Kind = x.Kind = 1; x.S.Ult = 1; At(x, 60, 0, 0); At(y, 300, 0, 0); y.S.Flat = 0; x.In = new CInput { B = Btn.Ult }; w.Step(); x.In = default; At(x, 200, 0, 0); var s = w.Strips.Count > 0 ? w.Strips[0] : default; s.Gap = -5; int si = Track.Nearest(s.Pos); int burst = 0, free = 0, tried = 0;
            for (float lat = -Track.Half + 2; lat < Track.Half - 2; lat += 1) { bool open = MathF.Abs(lat - s.Gap) < 1.8f; bool away = MathF.Abs(lat - s.Gap) > Strip.GapHalf + 4; if (!open && !away) continue; w.Strips.Clear(); var c = s; c.Age = 0; w.Strips.Add(c); y.S.Flat = 0; At(y, si - 8, lat, 50); for (int k = 0; k < 24; k++) { y.S.Yaw = s.Yaw; w.Step(); } if (open) { free += y.S.Flat == 0 ? 1 : -99; } else { tried++; burst += y.S.Flat == 15 ? 1 : 0; } }
            At(y, 300, 0, 0); for (int k = 0; k < 60 * 11; k++) w.Step(); check(s.Block && free > 0 && burst == tried && tried > 0 && w.Strips.Count == 0, $"roadblock closes the road except for its gap (gap free in {free} lanes, all four tyres burst in {burst} of {tried}), then clears");
        }
        {   // The armoured car: plates in front and on the sides throw bullets back, the rear is open. Its ultimate mends the tyres, makes them bulletproof and charges forward.
            var w = new World(12); w.SetBots(2); var x = w.Racers[0]!; var y = w.Racers[1]!; x.Brain = y.Brain = null; y.Kind = 2; int i0 = 20; float yaw = MathF.Atan2(Track.T[i0].Y, Track.T[i0].X);
            (float hp, bool back) From(float angle, float dist, bool ult) { y.S.Hp = 100; y.S.Flat = 0; x.S.Hp = 100; Array.Clear(y.TyreHits); bool back = false; for (int k = 0; k < 60; k++) { y.S.Pos = Track.P[i0]; y.S.Yaw = yaw; y.S.Vel = default; y.S.Safe = 0; y.S.UltT = ult ? 1 : 0; x.S.Safe = 0; x.S.Ammo = 90; x.S.Pos = y.S.Pos + Drive.Dir(Drive.Aim(yaw + angle)) * dist; x.S.Vel = default; x.In = new CInput { B = Btn.Fire, Aim = Drive.Aim(yaw + angle + MathF.PI) }; w.Step(); back |= w.Bullets.Any(q => q.Owner == y.Id); } return (y.S.Hp, back); }
            var front = From(0, 8, false); var side = From(MathF.PI / 2, 6, false); var rear = From(MathF.PI, 8, false); y.S.Alive = true; var open = From(MathF.PI, 8, true); bool held = y.S.Flat == 0; check(front.hp == 100 && side.hp == 100 && rear.hp < 70 && open.hp < 70 && held && front.back && side.back, $"armour plates throw bullets back from the front and sides, the rear is open ({rear.hp:0} HP left) even in the ultimate, but the tyres hold");
            float Dash(bool ult, out byte flat) { var c = new Car { Alive = true, Hp = 100, Kind = 2, Flat = 15, Ult = ult ? 1 : 0, Pos = Track.P[24], Yaw = 0, Vel = new(30, 0) }; for (int k = 0; k < 60; k++) { Drive.Step(ref c, new CInput { Throttle = 127, B = ult && k == 0 ? Btn.Ult : 0 }, false); c.Pos = Track.P[24]; } flat = c.Flat; return c.Vel.Length(); } float fast = Dash(true, out byte f1), plain = Dash(false, out byte f2); check(f1 == 0 && f2 == 15 && fast > plain + 12, $"its ultimate mends all tyres and charges ({fast:0} against {plain:0} m/s after a second)");
            y.S.Hp = 100; y.S.Flat = 0; y.S.UltT = 3; y.S.Safe = 0; y.S.Pos = Track.P[40]; y.S.Yaw = MathF.Atan2(Track.T[40].Y, Track.T[40].X); y.S.Vel = Track.T[40] * 40; x.S.Pos = Track.P[200]; x.In = default; w.Strips.Add(new Strip { Id = 99, Pos = y.S.Pos + y.S.Fwd * 10, Yaw = y.S.Yaw, Half = Strip.ItemHalf, Owner = (byte)x.Id }); for (int k = 0; k < 40; k++) w.Step(); check(y.S.Flat == 0 && w.Strips.All(q => q.Age > 20), "and drives over a spike strip without a flat");
            float Top(byte kind) { var c = new Car { Alive = true, Hp = 100, Kind = kind, Pos = Track.P[24], Yaw = 0 }; for (int k = 0; k < 600; k++) { Drive.Step(ref c, new CInput { Throttle = 127 }, false); c.Pos = Track.P[24]; } return c.Vel.Length(); } check(Top(2) < Top(0) - 1.5f && Top(2) > Top(0) * 0.9f, $"the armoured car is a little slower ({Top(2):0.0} against {Top(0):0.0} m/s)");
        }
        {   // Wheel blades: only a sideways ram bursts tyres.
            (int flat, int mine) Ram(float blades, float sideways) { var w = new World(13); w.SetBots(2); var x = w.Racers[0]!; var y = w.Racers[1]!; x.Brain = y.Brain = null; int i0 = 20; float yaw = MathF.Atan2(Track.T[i0].Y, Track.T[i0].X); foreach (var r in new[] { x, y }) { r.S.Yaw = yaw; r.S.Safe = 0; r.S.Vel = Track.T[i0] * 30; } y.S.Pos = Track.P[i0]; x.S.Pos = Track.P[i0] - Track.N[i0] * 3.6f; x.S.Blades = blades; x.S.Vel += Track.N[i0] * sideways; x.In = y.In = new CInput { Throttle = 127 }; for (int k = 0; k < 30; k++) { x.S.Vel = Track.T[i0] * Vector2.Dot(x.S.Vel, Track.T[i0]) + Track.N[i0] * (k < 12 ? sideways : 0); w.Step(); } return (y.S.Flat, x.S.Flat); }
            var hit = Ram(10, 8); var none = Ram(0, 8); var beside = Ram(10, 0); check(hit.flat != 0 && hit.mine == 0 && none.flat == 0 && beside.flat == 0, $"wheel blades burst tyres on a sideways ram (flat {hit.flat}), not without blades and not just driving beside");
        }
        {   // Drift and nitro held together for a long time: the nitro must not stutter on and off when it runs dry, and the nose must turn smoothly.
            var c = new Car { Alive = true, Hp = 100, Nitro = 1.2f, Pos = Track.P[24], Yaw = MathF.Atan2(Track.T[24].Y, Track.T[24].X) }; c.Vel = c.Fwd * 45; int flips = 0, ticks = 0; bool was = false; float last = c.Yaw, rate = 0, jerk = 0, most = 0;
            for (int q = 0; q < 900; q++) { int a = (Track.Nearest(c.Pos) + 9) % Track.Count; var g = Track.P[a] - c.Pos; float da = Track.Wrap(MathF.Atan2(g.Y, g.X) - c.Yaw); Drive.Step(ref c, new CInput { Throttle = 127, Steer = (sbyte)(Math.Clamp(da * 2.5f, -1, 1) * 127), B = Btn.Drift | Btn.Nitro }, false); if (c.Boosting != was) { flips++; was = c.Boosting; } float now = Track.Wrap(c.Yaw - last) * 60, j = MathF.Abs(now - rate); last = c.Yaw; rate = now; if (q > 5) { jerk += j; ticks++; most = MathF.Max(most, j); } }
            check(flips < 24, $"drift and nitro together run smoothly ({flips} switches in 15 s, turn rate changes by {jerk / ticks:0.000} per tick, at most {most:0.00})");
        }
        {   // Sound: every file is there, a wild fight does not crackle, and everything falls silent again.
            Audio.Open(false); var missing = Audio.Names.Where(n => !Audio.Has(n)).ToArray(); var v = new View { Me = 0 }; for (int q = 0; q < World.Max; q++) { v.Cars[q].On = true; v.Cars[q].Pos = Track.P[20 + q * 2]; v.Cars[q].S = new Car { Alive = true, Kind = (byte)(q % 3), UltT = 2, Boosting = q % 2 == 0, Drifting = true, Vel = new(40, 12), Flat = (byte)(q == 3 ? 1 : 0) }; }
            var cam = new Raylib_cs.Camera3D { Position = new(Track.P[16].X, 4, Track.P[16].Y), Target = new(Track.P[24].X, 1, Track.P[24].Y), Up = Vector3.UnitY }; var buf = new float[735 * 2]; Audio.Peak = 0; bool sane = true; float loud = 0; for (int q = 0; q < 180; q++) { Audio.Step(v, cam, 1 / 60f); if (q % 4 == 0) Audio.OnEvent(new GameEvent { Type = (Ev)(q / 4 % 20), Pos = Track.P[22], A = 0, B = 1 }, v); Audio.Fill(buf); foreach (var x in buf) { sane &= float.IsFinite(x); loud = MathF.Max(loud, MathF.Abs(x)); } }
            int busy = Audio.Playing; for (int q = 0; q < 240; q++) { Audio.Silence(); Audio.Fill(buf); } check(missing.Length == 0 && sane && loud is > 0.2f and <= 1 && busy > 10 && Audio.EnginesHeard is > 1 and <= 4 && Audio.Playing == 0, $"sound: {Audio.Loaded} files, {busy} at once, loudest {loud:0.00}, silent afterwards ({Audio.Playing} left){(missing.Length > 0 ? " missing " + string.Join(", ", missing) : "")}");
        }
        {   // Direction: a sound on the right is louder and earlier on the right, mirrored on the left, and duller from behind.
            void Flush() { var z = new float[8820]; for (int q = 0; q < 40; q++) { Audio.Silence(); Audio.Fill(z); } }
            var o = Track.P[20]; var fw = Track.T[20]; var toR = new Vector2(-fw.Y, fw.X); (float l, float r, int lag, float hi) Hear(Vector2 off)
            {
                Flush(); Audio.Listen(new(o.X, Track.Height(o) + 1, o.Y), new(fw.X, 0, fw.Y)); System.Threading.Thread.Sleep(60); Audio.Play("hit", 1, o + off, 1, 0, 20, 0); var z = new float[16000]; Audio.Fill(z); float l = 0, r = 0, hi = 0; for (int q = 2; q < z.Length; q += 2) { l += z[q] * z[q]; r += z[q + 1] * z[q + 1]; float a = z[q] + z[q + 1] - z[q - 2] - z[q - 1]; hi += a * a; }
                double top = -1; int lag = 0; for (int k = -40; k <= 40; k++) { double c = 0; for (int q = 100; q < 7800; q++) c += z[q * 2] * z[(q + k) * 2 + 1]; if (c > top) { top = c; lag = k; } } return (l, r, lag, hi / (l + r + 1e-9f));
            }
            var R1 = Hear(toR * 8); var L1 = Hear(-toR * 8); var A1 = Hear(fw * 8); var B1 = Hear(-fw * 8); var Far = Hear(fw * 60); float dbR = 10 * MathF.Log10(R1.r / R1.l), dbL = 10 * MathF.Log10(L1.l / L1.r);
            check(dbR > 8 && dbL > 8 && R1.lag < -10 && L1.lag > 10 && MathF.Abs(A1.lag) < 3 && B1.hi < A1.hi * 0.8f && Far.l + Far.r < (A1.l + A1.r) * 0.1f, $"direction can be heard: right {dbR:0} dB and {-R1.lag / 44.1f:0.00} ms, left {dbL:0} dB and {L1.lag / 44.1f:0.00} ms, behind {B1.hi / A1.hi:P0} of the treble, 60 m away {(Far.l + Far.r) / (A1.l + A1.r):P0} of the power");
            string cars = ""; bool good = true; for (int kd = 0; kd < CarKind.All.Length; kd += 2)
            {   // Full throttle from a standstill: never silent, never popping, and the revs climb and drop through the gears.
                Flush(); var v = new View { Me = 0 }; v.Cars[0].On = true; v.Cars[0].Pos = o; var cam = new Raylib_cs.Camera3D { Position = new(o.X - fw.X * 7, 4, o.Y - fw.Y * 7), Target = new(o.X, 1, o.Y), Up = Vector3.UnitY }; var z = new float[1470]; float lo = 9, hi = 0, jump = 0, prev = 0; for (int q = 0; q < 60 * 9; q++) { v.Cars[0].S = new Car { Alive = true, Kind = (byte)kd, Vel = fw * MathF.Min(74, MathF.Max(0, q - 60) * 0.2f) }; v.Cars[0].Yaw = MathF.Atan2(fw.Y, fw.X); Audio.Step(v, cam, 1 / 60f); Audio.Fill(z); float e = 0; for (int i = 0; i < z.Length; i += 2) { e += z[i] * z[i]; jump = MathF.Max(jump, MathF.Abs(z[i] - prev)); prev = z[i]; } e = MathF.Sqrt(e / 735); if (q > 40) { lo = MathF.Min(lo, e); hi = MathF.Max(hi, e); } }
                good &= lo > 0.006f && hi is > 0.05f and < 0.5f && jump < 0.25f; cars += $" {lo:0.000}-{hi:0.00} step {jump:0.00};";
            } check(good, $"engines pull through all gears without gaps or pops ({cars})"); Flush();
        }
        {   // Ultimate of the ice car: charges, leaves ice, others slide on it, the owner does not.
            var w = new World(6); w.SetBots(2); var x = w.Racers[0]!; var y = w.Racers[1]!; x.Brain = y.Brain = null; x.S.Ult = 0.5f; x.In = new CInput { B = Btn.Ult }; w.Step(); bool early = x.S.UltT > 0; x.In = default; w.Step(); x.S.Pos = Track.P[20]; x.S.Yaw = MathF.Atan2(Track.T[20].Y, Track.T[20].X); x.S.Vel = x.S.Fwd * 30; x.S.Ult = 1; x.In = new CInput { B = Btn.Ult, Throttle = 127 }; y.S.Pos = Track.P[300]; for (int k = 0; k < 60; k++) w.Step(); int laid = w.Ices.Count;
            float Swerve(int id, List<Ice>? ice) { var c = new Car { Alive = true, Hp = 100, Pos = Track.P[24], Yaw = MathF.Atan2(Track.T[24].Y, Track.T[24].X), Vel = Track.T[24] * 35 }; var side = Track.N[24]; float worst = 0; for (int k = 0; k < 30; k++) { Drive.Step(ref c, new CInput { Throttle = 127, Steer = 90 }, false, ice, id); worst = MathF.Max(worst, MathF.Abs(Vector2.Dot(c.Vel, new(-c.Fwd.Y, c.Fwd.X)))); } return worst; }
            float Pace(List<Ice>? ice, sbyte steer, Btn b) { var c = new Car { Alive = true, Hp = 100, Nitro = 3, Pos = Track.P[24], Yaw = MathF.Atan2(Track.T[24].Y, Track.T[24].X), Vel = Track.T[24] * 35 }; for (int k = 0; k < 22; k++) Drive.Step(ref c, new CInput { Throttle = 127, Steer = steer, B = b }, false, ice, 1); return c.Vel.Length(); }
            var ps = new[] { (Pace(null, 0, 0), Pace(w.Ices, 0, 0)), (Pace(null, 90, 0), Pace(w.Ices, 90, 0)), (Pace(null, 0, Btn.Nitro), Pace(w.Ices, 0, Btn.Nitro)) }; check(ps.All(q => q.Item2 > q.Item1 * 0.97f && q.Item2 < q.Item1 * 1.15f), "ice costs no speed (dry/ice: " + string.Join(", ", ps.Select(q => $"{q.Item1:0.0}/{q.Item2:0.0}")) + ")");
            float dry = Swerve(1, null), wet = Swerve(1, w.Ices), own = Swerve(x.Id, w.Ices); check(!early && laid > 6 && wet > dry * 2 && own == dry, $"ice ultimate: {laid} patches after 1 s, others slide sideways at {wet:0.0} m/s instead of {dry:0.0}, the owner does not"); x.In = default; x.S.Vel = default; for (int k = 0; k < 60 * 14; k++) { w.Step(); } check(w.Ices.Count == 0, "the ice melts again");
        }
        float RamHp(float fast, bool nitro) { var w = new World(3); w.SetBots(2); var x = w.Racers[0]!; var y = w.Racers[1]!; x.Brain = y.Brain = null; for (int q = 0; q < 2; q++) { var r = q == 0 ? x : y; r.S.Pos = Track.P[20 + q * 4]; r.S.Yaw = MathF.Atan2(Track.T[22].Y, Track.T[22].X); r.S.Safe = 0; } x.S.Vel = x.S.Fwd * fast; x.S.Nitro = 3; x.In = new CInput { Throttle = 127, B = nitro ? Btn.Nitro : 0 }; for (int k = 0; k < 60; k++) w.Step(); return y.S.Alive ? y.S.Hp : 0; }
        float slow = RamHp(8, false), mid = RamHp(25, false), nit = RamHp(40, true); check(slow > mid && mid > nit && nit < 50, $"ramming hurts more with speed (HP left: slow {slow:0}, fast {mid:0}, nitro {nit:0})");
        int Smash(bool boost) { int n2 = 0; for (int q = 0; q < Track.Count; q += 5) foreach (float side in new[] { -0.45f, 0.45f }) { var c = new Car { Alive = true, Hp = 100, Pos = Track.P[q], Yaw = MathF.Atan2(Track.T[q].Y, Track.T[q].X) + side, Vel = Track.T[q] * 32, Boost = boost ? 1.1f : 0 }; for (int k = 0; k < 60; k++) if ((Drive.Step(ref c, new CInput { Throttle = 127 }, false) & Drive.Out.Wall) != 0) { n2++; break; } } return n2; }
        int with = Smash(true), without = Smash(false), all = (Track.Count + 4) / 5 * 2; check(with < all * 0.05f, $"a boost does not throw you into walls, even hands-off: {with} of {all} starts hit a wall ({without} without the boost help)");

        var got = new HashSet<Item>(); for (int i = 0; i < 1500; i++) { var q = Track.Pads[i % Track.Pads.Length]; ra.S.Pos = q; ra.S.Vel = default; ra.S.Hp = 50; ra.S.Alive = true; ra.S.Ammo = ra.S.Mines = ra.S.Rockets = ra.S.Shields = 0; ra.S.Nitro = 0; for (int k = 0; k < 110 && !(k > 5 && ra.S.Roll <= 0); k++) rw.Step(); got.Add(ra.S.RollItem); if (got.Count == 12) break; for (int k = 0; k < 60; k++) rw.Step(); }
        check(got.Count == 12, "item boxes can give every upgrade");

        Walls(check); Newest(check); Moves(check);

        // Bots only: races must finish, and weapons must matter.
        int launches = 0, wrecks = 0, booms = 0, shots = 0, pick = 0, stuck = 0; float best = 1e9f;
        var gate = new object();
        Parallel.For(0, 5, s =>
        {
            int la = 0, wr = 0, bo = 0, sh = 0, pi = 0, st = 0; var w = new World(s); w.SetBots(8); w.StartRace(); uint last = 0;
            for (int t = 0; t < 60 * 300 && w.Phase != Phase.Results; t++)
            {
                w.Step();
                foreach (var e in w.Events.Where(e => e.Id > last)) { last = e.Id; if (e.Type == Ev.Wreck) wr++; if (e.Type == Ev.Boom) bo++; if (e.Type == Ev.Shot) sh++; if (e.Type == Ev.Launch) la++; if (e.Type == Ev.Pickup) pi++; }
                foreach (var r in w.All) { int z = Track.Nearest(r.S.Pos); float la2 = Vector2.Dot(r.S.Pos - Track.P[z], Track.N[z]); if (!float.IsFinite(r.S.Pos.X) || r.S.Air <= 0 && MathF.Abs(la2) > Track.Edge(z, la2) + 1) st++; }
            }
            check(w.Phase == Phase.Results, $"bot race {s} finished, winner {w.RaceTime - 30:0}-{w.RaceTime:0}s, finishers {w.All.Count(r => r.FinishPlace > 0)}");
            lock (gate) { wrecks += wr; booms += bo; shots += sh; pick += pi; launches += la; stuck += st; best = MathF.Min(best, w.All.Where(r => r.FinishPlace == 1).Select(r => r.FinishTime).First()); }
        });
        check(stuck == 0, "no car ever left the track");
        check(launches > 5 && wrecks > 0 && booms > 0 && pick > 0, $"combat happens: {shots} shots, {booms} explosions, {launches} rockets, {wrecks} wrecks, {pick} pickups in 5 races; best time {best:0.0}s");

    }
    static void Walls(Action<bool, string> check)
    {
        var was = Track.Cur.Def;
        foreach (var d in new[] { TrackDef.Default(), TrackDef.Oval(), TrackDef.Glacier(), TrackDef.Downtown() })
        {
            Track.Load(d); var b = Track.Cur; int n = Track.Count, rides = 0, jumps = 0, landed = 0, hooked = 0; float step = 0, twist = 0, lost = 0, high = 0, bad = 0, roll = 0, kick = 0, climb = 0; string odd = "";
            for (int s = 0; s < 2; s++) for (int i = 0; i < n; i += 3) foreach (float ang in new[] { 0.05f, 0.2f, 0.4f, 0.7f }) foreach (float speed in new[] { 30f, 50f, 74f })
            {
                if (b.Wide[i, s] < 3 || b.Wide[(i + n - 1) % n, s] <= 0) continue; rides++; int sg = s * 2 - 1;
                var c = new Car { Alive = true, Hp = 100, Nitro = speed > 60 ? 7 : 0, Pos = b.P[i] + b.N[i] * (sg * (b.Def.Half - 2)), Yaw = MathF.Atan2(b.T[i].Y, b.T[i].X) + sg * ang }; c.Vel = c.Fwd * speed; var at = b.Seat(c.Pos, c.Yaw, c); bool air = false; float fly = 0, top0 = 0;
                for (int k = 0; k < 200; k++)
                {
                    float v0 = c.Vel.Length(), y0 = c.Yaw; var o = Drive.Step(ref c, new CInput { Throttle = 127, B = speed > 60 ? Btn.Nitro : 0 }, false); if (!float.IsFinite(c.Pos.X + c.Air + c.Yaw)) { bad++; break; } var q = b.Seat(c.Pos, c.Yaw, c); int z = b.Nearest(c.Pos); float lat = MathF.Abs(Vector2.Dot(c.Pos - b.P[z], b.N[z])); bool on = lat > b.Def.Half + 1 || c.Air > 0;
                    if (on && k > 2) { float moved = Vector3.Distance(q.Pos + q.Up * 0.7f, at.Pos + at.Up * 0.7f) - MathF.Max(v0, c.Vel.Length()) * Drive.Dt; if (moved > step) { step = moved; if (moved > 0.9f) odd += $" jolt {moved:0.00}@{z} lat {lat:0.0} tube {b.Tube[z]} {o}"; } if ((o & Drive.Out.Jump) == 0) { float t = MathF.Abs(Track.Wrap(c.Yaw - y0)); if (t > twist) twist = t; } lost = MathF.Max(lost, v0 - c.Vel.Length()); if ((o & Drive.Out.Wall) != 0) { hooked++; odd += $" knock@{z} lat {lat:0.0} air {c.Air:0.0}"; } }
                    high = MathF.Max(high, q.Pos.Y - b.Level(c.Pos)); if (c.Air > 0) { if (fly == 0) { top0 = q.Pos.Y; } else { kick = MathF.Max(kick, c.Vy - fly); climb = MathF.Max(climb, q.Pos.Y - top0); } fly = c.Vy; } else fly = 0; roll = MathF.Min(roll, q.Up.Y); if ((o & Drive.Out.Jump) != 0) { jumps++; air = true; } if ((o & Drive.Out.Land) != 0 && air) { air = false; landed++; if (lat > b.Def.Half - 0.5f) { bad++; odd += $" land@{z} lat {lat:0.0} from {i} a{ang} v{speed}"; } } at = q;
                }
                if (air) jumps--; // still flying when the time was up
            }
            bool round = d.Walls.Any(q => (q & 4) != 0);
            check(rides > 20 && hooked == 0 && lost < 1.2f && twist < 0.15f && step < 0.9f, $"{d.Name}: {rides} wall rides never catch on the rim (speed lost per tick at most {lost:0.00} m/s, turned {twist:0.00}, jolt {step:0.00} m, {hooked} knocks){odd}");
            check(bad == 0 && landed == jumps && climb < 1.2f && kick < 2.5f && (!round || jumps > 20 && high > 12 && roll < -0.9f), $"{d.Name}: {jumps} jumps, {landed} landed on the road, highest {high:0.0} m, rises at most {climb:0.0} m after leaving the wall (push upwards {kick:0.0} m/s), {(roll < -0.9f ? "upside down on the ceiling" : "no ceiling")}, {bad:0} went wrong{odd}");
        }
        {   // every picture at 144 a second: in the air a car moves evenly, also over slopes
            int all = 0, rough = 0; float worst = 0; string odd = ""; foreach (var d in new[] { TrackDef.Downtown(), TrackDef.Glacier(), TrackDef.Oval(), TrackDef.Summit() })
            {
                Track.Load(d); var b = Track.Cur; using var h = new HostSession("A", 0, false, seed: 3); h.W.StartRace(); var brain = new Brain(new Random(4)); Vector3 a0 = default, a1 = default; bool f0 = false, f1 = false;
                for (int k = 0; k < 144 * 45; k++) { h.Update(1 / 144.0, () => { var r = h.W.Racers[0]!; var i = brain.Think(r, h.W); if (k % 200 < 8 && r.S.Air <= 0) i.B |= Btn.Hop; return i; }); var c = h.V.Cars[0]; if (!c.S.Alive) { f0 = f1 = false; continue; } var s = c.Seat(); var at = s.Pos + s.Up * 0.7f; bool fly = c.S.Air > 0.02f && !b.Gone(c.Pos); if (fly && f0 && f1) { all++; float j = (at - 2 * a1 + a0).Length(); if (j > 0.06f) rough++; if (j > worst) { worst = j; odd = $"{d.Name} {b.Nearest(c.Pos)} air {c.S.Air:0.00} vy {c.S.Vy:0.0} grind {c.S.Grind:0.00}"; } } a0 = a1; a1 = at; f0 = f1; f1 = fly; }
            }
            check(all > 3000 && rough < all / 150 && worst < 0.3f, $"jumps look smooth: {rough} of {all} pictures in the air are uneven, at most {worst:0.00} m ({odd})");
        }
        {   // the mountain: over the precipice only the wall is left, and a car at speed gets across it
            Track.Load(TrackDef.Summit()); var b = Track.Cur; int n = Track.Count, a = Enumerable.Range(0, n).First(q => b.Broken(q) && !b.Broken((q + n - 1) % n)), m = 0; while (b.Broken((a + m) % n)) m++; int sg = b.HoleSg[a], runs = 0, over = 0, slow = 0, flat = 0, fell = 0; float jolt = 0, lost = 0; string odd = "";
            foreach (float sp in new[] { 34f, 45f, 53f, 70f }) foreach (float lane in new[] { -7f, -3, 0, 4, 7 }) foreach (float off in new[] { -0.1f, 0, 0.15f })
            {
                int i = (a + n - 10) % n; var c = new Car { Alive = true, Hp = 100, Nitro = sp > 60 ? 7 : 0, Pos = b.P[i] + b.N[i] * lane, Yaw = MathF.Atan2(b.T[i].Y, b.T[i].X) + off }; c.Vel = c.Fwd * sp; runs++; bool gone = false; var at = b.Seat(c.Pos, c.Yaw, c); int k = 0;
                for (; k < 900 && !gone; k++) { int z = b.Nearest(c.Pos); if (!b.Broken(z) && ((z - a) % n + n) % n is > 20 and < 400) break; float v0 = c.Vel.Length(), want = MathF.Atan2(b.T[z].Y, b.T[z].X), u = Vector2.Dot(c.Pos - b.P[z], b.N[z]) * sg; if (b.Hole[z] > 8) want += sg * Math.Clamp((b.Def.Half + 9 - u) * 0.05f, -0.3f, 0.3f); var o = Drive.Step(ref c, new CInput { Throttle = 127, Steer = (sbyte)(Math.Clamp(Track.Wrap(want - c.Yaw) * 4, -1, 1) * 127), B = sp > 60 ? Btn.Nitro : 0 }, false); var q = b.Seat(c.Pos, c.Yaw, c); if (k > 2 && b.Broken(z)) { jolt = MathF.Max(jolt, Vector3.Distance(q.Pos + q.Up * 0.7f, at.Pos + at.Up * 0.7f) - MathF.Max(v0, c.Vel.Length()) * Drive.Dt); if (v0 - c.Vel.Length() > MathF.Max(1, lost)) odd += $" lost {v0 - c.Vel.Length():0.0} at {z - a} of {m} lat {u:0.0} air {c.Air:0.0} v{sp} {o}"; lost = MathF.Max(lost, v0 - c.Vel.Length()); } at = q; if (c.Air > 5) { gone = true; odd += $" fell at {z - a} v{sp} lane {lane}"; } }
                if (!gone && k < 900) over++;
            }
            foreach (float sp in new[] { 6f, 10, 14 }) { int i = (a + m / 2) % n; slow++; var c = new Car { Alive = true, Hp = 100, Pos = b.P[i] + b.N[i] * (sg * (b.Def.Half + 9)), Yaw = MathF.Atan2(b.T[i].Y, b.T[i].X) }; c.Vel = c.Fwd * sp; bool end = false; for (int k = 0; k < 400 && !end; k++) end = (Drive.Step(ref c, default, false) & Drive.Out.Fell) != 0; if (end) fell++; }
            check(over == runs && jolt < 0.9f && lost < 1.2f && fell == slow, $"precipice: {over} of {runs} cars at speed get across on the wall (jolt {jolt:0.00} m, speed lost per tick {lost:0.00}), {fell} of {slow} slow ones drop{odd}");
            { int i = (a + m / 2) % n; var w = new World(3); w.SetBots(2); w.StartRace(); while (w.Phase != Phase.Racing) w.Step(); w.Move(0, (i + 60) * b.Step / Track.Length); w.Step(); w.Kill(0); int k = 0; for (; k < 200 && (k < 5 || !w.Racers[0]!.S.Alive); k++) w.Step(); bool held = true; for (int q = 0; q < 60; q++) { w.Step(); held &= w.Racers[0]!.S.Alive && w.Racers[0]!.S.Air <= 0; } check(held, "who is wrecked over the precipice comes back on the wall"); }
            { int z = Enumerable.Range(0, n).First(q => b.Icy[q] && b.Icy[(q + 30) % n]), dry = Enumerable.Range(0, n).First(q => !b.Icy[q] && MathF.Abs(b.Slope[q]) < 0.02f && q > 10 && q < 40); float Slide(int i) { var c = new Car { Alive = true, Hp = 100, Pos = b.P[i], Yaw = MathF.Atan2(b.T[i].Y, b.T[i].X) }; c.Vel = c.Fwd * 45; float most = 0; for (int k = 0; k < 30; k++) { Drive.Step(ref c, new CInput { Throttle = 127, Steer = 110 }, false); most = MathF.Max(most, MathF.Abs(Vector2.Dot(c.Vel, new(-c.Fwd.Y, c.Fwd.X)))); } return most; } float on = Slide(z), no = Slide(dry); check(on > no * 1.6f, $"bare ice on the road is slippery (slides {on:0.0} m/s sideways, {no:0.0} on asphalt)"); }
            { string where = ""; int wrecks = 0, places = 0; float best = 999; for (int seed = 1; seed <= 2; seed++) { var w = new World(seed); w.SetBots(6); w.StartRace(); var dead = new bool[World.Max]; for (int k = 0; k < 60 * 260 && w.Phase != Phase.Results; k++) { w.Step(); foreach (var r in w.All) { if (!r.S.Alive && !dead[r.Id] && r.S.Air > 0 && b.Gone(r.S.Pos)) { wrecks++; where += $" {b.Nearest(r.S.Pos) - a}"; } dead[r.Id] = !r.S.Alive; } } foreach (var r in w.All) if (r.FinishPlace > 0) { places++; best = MathF.Min(best, r.FinishTime); } } check(places >= 8, $"bots can race over the mountain ({places} of 12 finished, best {best:0} s, {wrecks} fell into the gorge at{where} of {m})"); }
        }
        Track.Load(TrackDef.Downtown());
        {   // tunnels can be built in bends too: where there is little room their map gets narrower, and they still drive the same
            int all = 0, ok = 0, before = 0, runs = 0, rounds = 0, left = 0; float jolt = 0, slow = 0, tightest = 1, dead = 0; var why = new Dictionary<string, int>(); string odd = "";
            foreach (var d0 in new[] { TrackDef.Default(), TrackDef.Glacier(), TrackDef.Oval() }) for (int sg0 = 0; sg0 < d0.Points.Count; sg0++)
            {
                var d = d0.Clone(); d.Props.Clear(); d.Walls[sg0] = 32; foreach (int nb in new[] { sg0 + 1, sg0 + d.Points.Count - 1 }) d.Walls[nb % d.Points.Count] = 0; Track.Load(d); var b = Track.Cur; all++; if (b.Squash.Max() < 1.001f) before++; if (b.Problem != null) { why[b.Problem] = why.GetValueOrDefault(b.Problem) + 1; continue; } ok++; tightest = MathF.Max(tightest, b.Squash.Max());
                int n = Track.Count, first = Enumerable.Range(0, n).First(q => b.Tube[q] && !b.Tube[(q + n - 1) % n]); foreach (int sg in new[] { -1, 1 }) foreach (float sp in new[] { 40f, 70f }) foreach (float ang in new[] { 0.1f, 0.6f, 1.0f })
                {
                    int i = (first + 3) % n; var c = new Car { Alive = true, Hp = 100, Nitro = sp > 40 ? 7 : 0, Pos = b.P[i], Yaw = MathF.Atan2(b.T[i].Y, b.T[i].X) + sg * ang }; c.Vel = c.Fwd * sp; var at = b.Seat(c.Pos, c.Yaw, c); runs++; bool once = false; int k = 0;
                    for (; k < 300 && b.Tube[(b.Nearest(c.Pos) + 2) % n]; k++) { float v0 = c.Vel.Length(); var o = Drive.Step(ref c, new CInput { Throttle = 127, B = sp > 40 ? Btn.Nitro : 0 }, false); var q = b.Seat(c.Pos, c.Yaw, c); float moved = Vector3.Distance(q.Pos + q.Up * 0.7f, at.Pos + at.Up * 0.7f) - MathF.Max(v0, c.Vel.Length()) * Drive.Dt; if (k > 2 && c.Air <= 0) { if (moved > jolt) { jolt = moved; odd = $" jolt in {d.Name} {sg0} sample {b.Nearest(c.Pos)} squash {b.Squash[b.Nearest(c.Pos)]:0.0}"; } slow = MathF.Max(slow, v0 - c.Vel.Length()); } if ((o & Drive.Out.Round) != 0) once = true; at = q; }
                    if (once) rounds++; if (k >= 300) left++; if (!float.IsFinite(c.Pos.X + c.Yaw)) dead++;
                }
            }
            check(ok >= all * 3 / 4 && ok > before && left == 0 && dead == 0 && jolt < 1.2f && slow < 1.2f, $"tunnels fit on {ok} of {all} stretches (true to scale on {before}), map at most {tightest:0.0} times narrower; {rounds} of {runs} runs cross the top (jolt {jolt:0.00} m, speed lost per tick {slow:0.00}, stuck {left}){odd}; not possible: {string.Join(", ", why.Select(q => $"{q.Value} x {q.Key}"))}"); Track.Load(TrackDef.Downtown());
        }

        {   // all the way around the tunnel, in both directions, at different speeds
            var b = Track.Cur; int n = Track.Count, first = Array.FindIndex(b.Tube, q => q), rounds = 0, runs = 0; float jolt = 0, low = 1, slow = 0; foreach (int sg in new[] { -1, 1 }) foreach (float sp in new[] { 34f, 50f, 70f }) foreach (float ang in new[] { 0.5f, 0.8f, 1.1f })
            {
                int i = first + 6; var c = new Car { Alive = true, Hp = 100, Nitro = sp > 40 ? 7 : 0, Pos = b.P[i], Yaw = MathF.Atan2(b.T[i].Y, b.T[i].X) + sg * ang }; c.Vel = c.Fwd * sp; var at = b.Seat(c.Pos, c.Yaw, c); runs++; bool once = false;
                for (int k = 0; k < 240 && b.Tube[(b.Nearest(c.Pos) + 2) % n]; k++) { float v0 = c.Vel.Length(); var o = Drive.Step(ref c, new CInput { Throttle = 127, B = sp > 40 ? Btn.Nitro : 0 }, false); var q = b.Seat(c.Pos, c.Yaw, c); if (k > 2) jolt = MathF.Max(jolt, Vector3.Distance(q.Pos + q.Up * 0.7f, at.Pos + at.Up * 0.7f) - MathF.Max(v0, c.Vel.Length()) * Drive.Dt); slow = MathF.Max(slow, v0 - c.Vel.Length()); low = MathF.Min(low, q.Up.Y); if ((o & Drive.Out.Round) != 0) once = true; at = q; }
                if (once) rounds++;
            }
            check(rounds >= runs * 2 / 3 && jolt < 0.9f && low < -0.99f && slow < 1.2f, $"round tunnel: {rounds} of {runs} runs cross the top, smoothly (jolt {jolt:0.00} m, speed lost per tick {slow:0.00})");
            var deep = TrackDef.Read(new BinaryReader(new MemoryStream(b.Def.Bytes()))); check(deep.Heights.Min() < -21 && deep.Walls.Count(q => q == 32) == 3, "the tunnel reaches friends unchanged");
        }
        Track.Load(TrackDef.Oval()); { var b = Track.Cur; float jump = 0; for (int i = 0; i < Track.Count; i++) for (int s = -1; s <= 1; s += 2) { float top = b.Wide[i, (s + 1) / 2]; if (top <= 0 || b.Cut[i, (s + 1) / 2]) continue; var p = b.Fold(b.P[i] + b.N[i] * (s * (b.Def.Half - 0.2f))).Pos; for (float o = 0; o < top; o += 0.2f) { var q = b.Fold(b.P[i] + b.N[i] * (s * (b.Def.Half + o))).Pos; jump = MathF.Max(jump, Vector3.Distance(p, q)); p = q; } } check(jump < 0.35f, $"road, wall and ceiling join without a gap (largest step {jump:0.00} m for 0.20 m)"); }
        var ed = new EditModel(TrackDef.Oval()); var seen = new List<byte>(); ed.Def.Walls[4] = 0; for (int k = 0; k < 9; k++) { seen.Add(ed.Def.Walls[4]); ed.NextWall(4); } check(seen.Distinct().Count() == 9 && ed.Def.Walls[4] == 0, "the map maker offers every kind of wall"); ed = new EditModel(TrackDef.Oval()); ed.Reverse(); check(ed.Def.Walls.Count(q => q == 6) == 3 && ed.Def.Walls.Count(q => q == 2) == 3, "reversing a map moves its walls to the other side");
        var sent = TrackDef.Read(new BinaryReader(new MemoryStream(TrackDef.Oval().Bytes()))); check(sent.Walls.SequenceEqual(TrackDef.Oval().Walls), "walls and ceilings reach friends unchanged"); Track.Load(was);
    }
    static void Moves(Action<bool, string> check)
    {
        var was = Track.Cur.Def; Track.Load(TrackDef.Oval()); int n = Track.Count, z = Enumerable.Range(0, n).Where(i => Drive.Railed(i, 0) && Drive.Railed(i, 1)).MinBy(q => Enumerable.Range(0, 30).Max(k => MathF.Abs(Track.Bend[(q + k) % n]) + (Drive.Railed((q + k) % n, 0) && Drive.Railed((q + k) % n, 1) ? 0 : 1)));
        float Yaw(int i) => MathF.Atan2(Track.T[i % n].Y, Track.T[i % n].X); Car At(int i, float lat, float v, byte kind = 0) => new() { Alive = true, Hp = 100, Kind = kind, Mag = Drive.MagSize, Pos = Track.P[i % n] + Track.N[i % n] * lat, Yaw = Yaw(i % n), Vel = Track.T[i % n] * v };
        (World w, Racer a, Racer b) Two(byte kind, float ahead, float va, float vb) { var w = new World(4); w.SetBots(2); var a = w.Racers[0]!; var b = w.Racers[1]!; a.Brain = b.Brain = null; w.Step(); a.Kind = kind; b.Kind = 0; a.S = At(z, 0, va, kind); b.S = At(z + (int)MathF.Round(ahead / Track.Step), 0, vb); a.In = b.In = new CInput { Throttle = 127 }; return (w, a, b); }
        {   // a hop is light, lands again, and gives nothing for free
            var c = At(z, 0, 45); float top = 0; int air = 0; for (int k = 0; k < 60; k++) { Drive.Step(ref c, new CInput { Throttle = 127, B = k < 50 ? Btn.Hop : 0 }, false); top = MathF.Max(top, c.Air); if (c.Air > 0) air++; } check(top is > 0.7f and < 1.1f && air is > 20 and < 40 && c.Air == 0 && !c.Hop && c.Nitro == 0, $"a hop is {top:0.0} m high, lasts {air / 60f:0.0} s, and holding the key does not repeat it");
        }
        {   // grinding, with somebody who balances and somebody who does not
            (float time, float mid, float last, float off, float low) Ride(bool balance, int sg, float limit = 4) { var c = At(z, sg * (Track.Half - 1.6f), 50); float t = 0, mid = 0, last = 0, low = 99, off = 0; for (int k = 0; k < 60 * 9; k++) { int q = Track.Nearest(c.Pos); float v = c.Vel.Length(); var i = new CInput { Throttle = 127, B = k == 2 || c.Grind > limit ? Btn.Hop : 0, Steer = balance && c.Grind > 0 ? (sbyte)(Math.Clamp(-c.Bal * 1.6f + Track.Bend[q] * v * v * 0.004f, -1, 1) * 127) : (sbyte)0 }; Drive.Step(ref c, i, false); if (c.Grind > 0) { t = c.Grind; last = c.Vel.Length(); if (t < 1) mid = last; off = MathF.Max(off, MathF.Abs(MathF.Abs(Vector2.Dot(c.Pos - Track.P[Track.Nearest(c.Pos)], Track.N[Track.Nearest(c.Pos)])) - Track.Half)); } else if (t > 0) { low = MathF.Min(low, c.Vel.Length()); if (c.Air <= 0) break; } } return (t, mid, last, off, low); }
            var l = Ride(true, -1); var r = Ride(true, 1); var lazy = Ride(false, 1); var hot = Ride(true, 1, 99); check(hot.time is > 4 and < 4.7f, $"the underbody overheats after {hot.time:0.0} s and the car has to come down"); check(l.time > 2.2f && r.time > 2.2f && r.last > r.mid + 2 && r.last > 62 && r.last < 78 && lazy.time is > 0.8f and < 4 && r.low > 50, $"grinding: {l.time:0.0} and {r.time:0.0} s on the rail, {r.mid:0} m/s after one second and {r.last:0} at the end, hands off it ends after {lazy.time:0.0} s, back on the road with {r.low:0}");
        }
        {   // momentum: coming down a wall makes you faster, going up costs a little, and it fades slowly
            var keep = Track.Cur.Def; Track.Load(TrackDef.Downtown()); var b = Track.Cur; int at = -1, side = 0; for (int i = 0; i < Track.Count && at < 0; i++) for (int s = 0; s < 2; s++) if (Enumerable.Range(0, 50).All(k => b.Wide[(i + k) % Track.Count, s] > 13 && !b.Tube[(i + k) % Track.Count] && MathF.Abs(b.Slope[(i + k) % Track.Count]) < 0.02f)) { at = i; side = s * 2 - 1; break; }
            (float v, float flow) Run(float lat, float turn) { var c = At(at, side * lat, 50); c.Yaw += turn * side; c.Vel = c.Fwd * 50; for (int k = 0; k < 60; k++) { Drive.Step(ref c, new CInput { Throttle = 127 }, false); float l = MathF.Abs(Vector2.Dot(c.Pos - Track.P[Track.Nearest(c.Pos)], Track.N[Track.Nearest(c.Pos)])); if (turn < 0 && l < Track.Half || turn > 0 && l > Track.Half + 9) break; } return (c.Vel.Length(), c.Flow); }
            if (at < 0) check(false, "no wall to test momentum on"); else { var down = Run(Track.Half + 11, -0.45f); var up = Run(Track.Half - 1, 0.45f); var f = At(at, 0, 30); f.Flow = 1; for (int k = 0; k < 300; k++) { f.Vel = f.Fwd * 30; f.Pos = Track.P[at]; f.Yaw = MathF.Atan2(Track.T[at].Y, Track.T[at].X); Drive.Step(ref f, new CInput { Throttle = 127 }, false); } check(down.v > 54 && down.v < 66 && down.flow > 0.12f && up.v < 51 && up.v > 42 && f.Flow is > 0.55f and < 0.8f, $"momentum: 50 m/s become {down.v:0.0} coming down a wall ({down.flow * 100:0}% momentum) and {up.v:0.0} going up; of a full load {f.Flow * 100:0}% are left after five seconds"); } Track.Load(keep);
        }
        {   // every boost leaves momentum behind: the speed runs out slowly on the gas, and the brakes still work
            (float peak, float one, float three, float six, float flow, float brake) After(bool nitro) { var c = At(z, 0, 50); float y = c.Yaw; c.Nitro = nitro ? 2.5f : 0; if (!nitro) c.Boost = 1.2f; void Go(int n, sbyte gas, Btn b) { for (int k = 0; k < n; k++) { Drive.Step(ref c, new CInput { Throttle = gas, B = b }, false); c.Pos = Track.P[z]; c.Yaw = y; } } Go(nitro ? 151 : 73, 127, nitro ? Btn.Nitro : 0); float peak = c.Vel.Length(), flow = c.Flow; var d = c; Go(60, 127, 0); float one = c.Vel.Length(); Go(120, 127, 0); float three = c.Vel.Length(); Go(180, 127, 0); float six = c.Vel.Length(); c = d; Go(60, -127, 0); return (peak, one, three, six, flow, c.Vel.Length()); }
            foreach (bool ni in new[] { true, false }) { var r = After(ni); check(r.flow > 0.5f && r.peak - r.one < (r.peak - Drive.TopSpeed) * 0.3f && r.three > Drive.TopSpeed + 5 && r.six < r.three && r.brake < r.peak - 30, $"{(ni ? "nitro" : "a boost pad")} leaves momentum ({r.flow * 100:0}%): {r.peak:0.0} m/s at the end, {r.one:0.0} after 1 s, {r.three:0.0} after 3 s, {r.six:0.0} after 6 s; braking for 1 s gives {r.brake:0.0}"); }
        }
        {   // momentum has no ceiling: it keeps growing under boost, ever more slowly, and it runs out again
            var c = At(z, 0, 50); float y = c.Yaw, a5 = 0, a10 = 0; for (int k = 0; k < 1200; k++) { c.Nitro = 3; Drive.Step(ref c, new CInput { Throttle = 127, B = Btn.Nitro }, false); c.Pos = Track.P[z]; c.Yaw = y; if (k == 300) a5 = c.FlowBonus; if (k == 600) a10 = c.FlowBonus; } float a20 = c.FlowBonus, top = c.Vel.Length(); c.Nitro = 0; for (int k = 0; k < 1200; k++) { Drive.Step(ref c, new CInput { Throttle = 127 }, false); c.Pos = Track.P[z]; c.Yaw = y; }
            check(a5 > 0.15f && a10 > a5 + 0.05f && a20 > a10 + 0.05f && a10 - a5 > (a20 - a10) / 2 && c.FlowBonus < a20 * 0.5f && float.IsFinite(top), $"momentum has no ceiling: +{a5 * 100:0}% after 5 s of nitro, +{a10 * 100:0}% after 10 s, +{a20 * 100:0}% after 20 s ({top:0} m/s), +{c.FlowBonus * 100:0}% 20 s later");
        }
        {   // slipstream
            float Gain(float ahead, float side, byte kind, bool ult, out float draft) { var (w, a, b) = Two(kind, ahead, 50, 50); b.S.Pos += Track.N[z] * side; if (ult) a.S.UltT = 7; for (int q = (int)(ahead / World.WakeStep) + 2; q >= 1; q--) b.Wake.Add(b.S.Pos - b.S.Fwd * q * World.WakeStep); float d0 = Vector2.Distance(a.S.Pos, b.S.Pos); draft = 0; for (int k = 0; k < 75; k++) { w.Step(); draft = MathF.Max(draft, a.S.Draft); } return d0 - Vector2.Distance(a.S.Pos, b.S.Pos); }
            float near = Gain(20, 0, 0, false, out float dn), far = Gain(60, 0, 0, false, out float df), beside = Gain(20, 7, 0, false, out float ds), plain = Gain(40, 0, 5, false, out _), ult = Gain(40, 0, 5, true, out _); check(near > 1 && far > 0.5f && dn > df && df > 0.3f && ds == 0 && beside < 0.3f && ult > plain + 5, $"slipstream: in 1.25 s {near:0.0} m closer from 20 m behind, {far:0.0} from 60, {beside:0.0} beside the trail; the race car {plain:0.0}, with its ultimate {ult:0.0}");
        }
        {   // the motorcycle: close beside another car it is pulled along harder than anybody behind one, and only then
            (float draft, float gain) By(byte kind, float ahead, float side, float other = 50) { var (w, a, b) = Two(kind, ahead, 50, other); b.S.Pos += Track.N[z] * side; if (other < 0) { b.S.Yaw += MathF.PI; b.S.Vel = b.S.Fwd * 50; } float top = 0, v0 = 0; for (int k = 0; k < 60; k++) { w.Step(); top = MathF.Max(top, a.S.Draft); v0 = MathF.Max(v0, a.S.DraftBonus); } return (top, v0); }
            var close = By(6, 0, 3.4f); var left = By(6, 0, -3.4f); var car = By(0, 0, 3.4f); var lane = By(6, 0, 8); var against = By(6, 14, 3.4f, -1); var behind = By(0, 20, 0); var pass = By(6, 9, 3.4f, 38); check(close.draft > 0.8f && left.draft > 0.8f && car.draft == 0 && lane.draft < 0.05f && against.draft < 0.05f && pass.draft > 0.4f && close.gain > behind.gain * 1.4f, $"motorcycle: beside a car it gets +{close.gain * 100:0}% (left +{left.gain * 100:0}%), passing one +{pass.gain * 100:0}%, a lane away +{lane.gain * 100:0}%, oncoming +{against.gain * 100:0}%; other cars beside +{car.gain * 100:0}%, right behind +{behind.gain * 100:0}%");
            var w6 = new World(6); w6.SetBots(2); var x = w6.Racers[0]!; var y = w6.Racers[1]!; x.Brain = y.Brain = null; x.In = y.In = default; w6.Step(); w6.Phase = Phase.Racing; x.Kind = 6; x.S = At(z, 0, 50, 6); x.S.Ult = 1; x.S.Nitro = 1; y.S = At(z + 200, 0, 0); x.In = new CInput { B = Btn.Ult, Throttle = 127 }; int lit = z; for (int k = 0; k < 200; k++) { w6.Step(); x.In = new CInput { Throttle = 127 }; x.S.Pos = Track.P[(lit = z + k / 4) % n]; x.S.Yaw = Yaw(lit % n); x.S.Vel = x.S.Fwd * 60; y.S.Pos = Track.P[(z + 200) % n]; }
            int fires = w6.Ices.Count(q => q.Fire); float mine = x.S.Hp, full = x.S.Nitro; var spot = w6.Ices.Last(q => q.Fire).Pos; y.S.Hp = 100; y.S.Safe = 0; y.S.Vel = default; var before = y.S.Hp; for (int k = 0; k < 60; k++) { y.S.Pos = spot; w6.Step(); } float burnt = before - y.S.Hp; y.S.Pos = Track.P[(z + 200) % n]; for (int k = 0; k < 90; k++) w6.Step(); float after = y.S.Hp; for (int k = 0; k < 60; k++) w6.Step(); bool quiet = y.S.Hp >= after; for (int k = 0; k < 60 * 6; k++) w6.Step();
            check(fires > 8 && mine == 100 && full == 1 && burnt is > 10 and < 30 && quiet && !w6.Ices.Any(q => q.Fire), $"fire trail: {fires} burning patches, a second in the flames costs others {burnt:0} HP, the rider keeps {mine:0} HP and all the nitro, and the fire goes out");
            var c6 = At(z, 0, 50, 6); c6.Flat = 5; for (int k = 0; k < 60; k++) Drive.Step(ref c6, new CInput { Throttle = 127 }, false); check(float.IsFinite(c6.Vel.X) && c6.Vel.Length() > 20, $"the motorcycle still rides with both tyres flat ({c6.Vel.Length():0} m/s)");
        }
        {   // ramming pays nitro, the patrol car's nose hits harder and stays whole
            (float nitro, float hp, float own) Hit(byte kind) { var (w, a, b) = Two(kind, 8, 52, 30); float hp0 = 0; b.In = default; for (int k = 0; k < 40; k++) { hp0 = a.S.Hp; w.Step(); } return (a.S.Nitro, b.S.Alive ? b.S.Hp : 0, a.S.Hp); } var i = Hit(0); var p = Hit(1); check(i.nitro > 0.7f && p.nitro > i.nitro * 1.3f && p.hp < i.hp - 3 && p.own == 100 && i.own < 100, $"ramming fills the nitro by {i.nitro:0.0} s, the patrol car's front by {p.nitro:0.0}; enemy left with {i.hp:0} and {p.hp:0} HP, rammer {i.own:0} and {p.own:0}");
        }
        {   // oil really throws you off, and boxes give droppables one at a time
            var c = At(z, 0, 45); var o = new List<Ice> { new() { Id = 1, Pos = c.Pos + c.Fwd * 12, Owner = 3, Oil = true } }; float slide = 0; for (int k = 0; k < 70; k++) { Drive.Step(ref c, new CInput { Throttle = 127 }, false, o, 0); slide = MathF.Max(slide, MathF.Abs(Vector2.Dot(c.Vel, new(-c.Fwd.Y, c.Fwd.X)))); } var g = At(z, 0, 0); string got = ""; foreach (var it in new[] { Item.Oil, Item.Mines, Item.Spikes }) for (int q = 0; q < 2; q++) { g.Roll = 0.001f; g.RollItem = it; Drive.Step(ref g, default, false); } got = $"{g.Oils}{g.Mines}{g.Strips}"; check(slide > 14 && got == "111", $"oil sends a car sideways even without steering ({slide:0} m/s), and oil, mine and spikes come one at a time ({got})");
        }
        {   // the agent: small guns that reload, and the hook
            var (w, a, b) = Two(4, 25, 0, 0); a.In = b.In = default; a.In = new CInput { B = Btn.Fire, Aim = Drive.Aim(a.S.Yaw + 2) }; for (int k = 0; k < 60; k++) w.Step(); float hp = b.S.Hp, mag = a.S.Mag; a.In = default; for (int k = 0; k < 300; k++) w.Step(); check(hp is < 80 and > 20 && mag < 16 && a.S.Mag == Drive.MagSize, $"the nose guns shoot straight ahead whatever the mouse does ({100 - hp:0} damage in a second) and reload by themselves");
            (w, a, b) = Two(4, 70, 40, 40); a.S.Ult = 1; a.In = new CInput { Throttle = 127, B = Btn.Ult }; bool held = false; float close = 99, fast = 0; for (int k = 0; k < 170; k++) { w.Step(); held |= a.S.Hook == 2; close = MathF.Min(close, Vector2.Distance(a.S.Pos, b.S.Pos)); fast = MathF.Max(fast, a.S.Vel.Length()); } check(held && close < 9 && fast is > 65 and < 98 && a.S.Hook == 0, $"the hook catches a car 70 m ahead and pulls up to it ({close:0} m, up to {fast:0} m/s)");
            int grabbed = 0, hurt = 0, tries = 0; float gain = 0; for (int q = 0; q < n; q += 6) { int far = 0; while (far < 60 && MathF.Abs(Vector2.Dot(Track.P[q] + Track.T[q] * far * 2 - Track.P[Track.Nearest(Track.P[q] + Track.T[q] * far * 2)], Track.N[Track.Nearest(Track.P[q] + Track.T[q] * far * 2)])) < Track.Half) far++; if (far < 18 || far > 50) continue; tries++; (w, a, b) = Two(4, 0, 40, 0); b.S.Alive = false; b.Respawn = 99; a.S = At(q, 0, 40, 4); a.S.Ult = 1; a.In = new CInput { Throttle = 127, B = Btn.Ult }; bool on = false; for (int k = 0; k < 100; k++) { w.Step(); on |= a.S.Hook == 2; gain = MathF.Max(gain, a.S.Vel.Length()); if (on && a.S.Hook == 0) break; } if (on) grabbed++; for (int k = 0; k < 20; k++) w.Step(); if (a.S.Hp < 100) hurt++; } check(tries > 3 && grabbed >= tries * 0.8f && hurt <= tries * 0.1f && gain > 60, $"it also grabs walls ({grabbed} of {tries}), pulls to {gain:0} m/s and lets go before the crash ({hurt} hurt)");
            (w, a, b) = Two(4, 300, 40, 40); b.S.Alive = false; b.Respawn = 99; a.S.Ult = 1; a.In = new CInput { B = Btn.Ult }; w.Step();
        }
        { var c = At(z, 0, 30, 5); c.Flat = 15; int press = 0; for (int k = 0; k < 200 && c.Flat != 0; k++) { if (k % 8 == 0) press++; Drive.Step(ref c, new CInput { B = k % 8 == 0 ? Btn.Fix : 0 }, false); } check(press == 4, $"the race car mends a tyre with one press ({press} for four)"); }
        {   // pausing alone stops everything, and nobody is missing afterwards
            using var h = new HostSession("A", 5, true, stun: false, seed: 2); h.W.StartRace(); for (int k = 0; k < 600; k++) h.Update(1 / 60.0, () => default); var at = h.V.Cars.Select(c => c.Pos).ToArray(); h.Paused = true; for (int k = 0; k < 300; k++) h.Update(1 / 60.0, () => default); float moved = h.V.Cars.Zip(at, (c, p) => Vector2.Distance(c.Pos, p)).Max(); h.Paused = false; float jump = 0; bool there = true; for (int k = 0; k < 120; k++) { var q = h.V.Cars.Select(c => (c.Pos, c.S.Alive)).ToArray(); h.Update(1 / 60.0, () => default); for (int x = 0; x < 6; x++) { there &= h.V.Cars[x].On && float.IsFinite(h.V.Cars[x].Pos.X); if (q[x].Alive && h.V.Cars[x].S.Alive) jump = MathF.Max(jump, Vector2.Distance(q[x].Pos, h.V.Cars[x].Pos)); } } check(moved < 1.3f && jump < 2.5f && there, $"a pause stops hosted races too while you are alone (moved {moved:0.0} m), all cars carry on from there (largest step {jump:0.0} m)");
        }
        Track.Load(was);
    }
    static void Newest(Action<bool, string> check)
    {
        {   // driving hard into a wall hurts, brushing along it does not
            var was = Track.Cur.Def; Track.Load(TrackDef.Oval()); int z = Enumerable.Range(0, Track.Count).First(i => Track.Cur.Wide[i, 0] <= 0 && Track.Cur.Wide[i, 1] <= 0 && !Track.Cur.Rail[i, 0] && !Track.Cur.Rail[i, 1] && MathF.Abs(Track.Bend[i]) < 0.002f && i > 5);
            float Hit(float degrees, float speed, bool metal = false) { var w = new World(1); var r = w.Add("A", false)!; w.StartRace(); while (w.Phase != Phase.Racing) w.Step(); float a = MathF.Atan2(Track.T[z].Y, Track.T[z].X) + degrees * MathF.PI / 180; r.S.Pos = Track.P[z] + Track.N[z] * (Track.Half - 3); r.S.Yaw = a; r.S.Vel = new Vector2(MathF.Cos(a), MathF.Sin(a)) * speed; r.S.Safe = 0; r.S.Hp = 100; r.S.Metal = metal ? 3 : 0; for (int k = 0; k < 20; k++) w.Step(); return 100 - r.S.Hp; }
            float graze = MathF.Max(Hit(10, 53), Hit(-10, 53)), slow = MathF.Max(Hit(90, 12), Hit(-90, 12)), slant = MathF.Max(Hit(40, 53), Hit(-40, 53)), full = MathF.Max(Hit(90, 53), Hit(-90, 53)), solid = MathF.Max(Hit(90, 53, true), Hit(-90, 53, true));
            check(graze == 0 && slow == 0 && slant is > 8 and < 35 && full is > 30 and <= 40 && solid == 0, $"walls hurt: brushing {graze:0}, slow {slow:0}, slanted {slant:0}, full speed straight in {full:0}, in solid metal {solid:0}"); Track.Load(was);
        }
        {   // the soundtrack: every song is there, and the two lists play at the same loudness without cutting off
            var bad = new System.Collections.Concurrent.ConcurrentBag<string>(); var weak = new System.Collections.Concurrent.ConcurrentBag<string>(); Parallel.ForEach(Music.Songs, new ParallelOptions { MaxDegreeOfParallelism = 3 }, s => { var d = Music.Load(s); if (d == null || d.Length < 44100 * 2 * (s.Start + 40)) { bad.Add(s.File); return; } if (!s.Race) return; double Rms(float from, float len) { double e = 0; int a = (int)(from * 44100) * 2, n = (int)(len * 44100) * 2; for (int k = a; k < a + n; k++) { double v = d[k] / 32768.0; e += v * v; } return Math.Sqrt(e / n); } if (s.Bpm < 135 || Rms(s.Start, 4) < 0.75 * Rms(0, d.Length / 88200f - 1)) weak.Add(s.File); });
            bool Play(bool race, out float loud, out Music.Song? song) { var z = new float[1470]; var t0 = DateTime.UtcNow; var was = Music.Now; Music.Step(race, true, false, 0.016f); while (Music.Now == was && (DateTime.UtcNow - t0).TotalSeconds < 15) { Music.Mix(z, 1); Thread.Sleep(2); } double e = 0; for (int q = 0; q < 1200; q++) { Array.Clear(z); Music.Mix(z, 1); foreach (var x in z) e += x * x; } loud = (float)Math.Sqrt(e / (1200 * 1470)); song = Music.Now; return song != null && song != was && song.Race == race; }
            bool a = Play(true, out float l1, out var s1), b = Play(false, out float l2, out var s2); float keep = Music.Volume; Music.Volume = 0; var y = new float[88200]; Music.Mix(y, 1); Array.Clear(y); Music.Mix(y, 1); bool still = y.All(x => MathF.Abs(x) < 0.001f); Music.Volume = keep;
            check(bad.IsEmpty && weak.IsEmpty && a && b && l1 is > 0.015f and < 0.15f && l2 is > 0.015f and < 0.15f && still, $"music: {Music.Songs.Length - bad.Count} of {Music.Songs.Length} songs, race \"{s1?.Title}\" {l1:0.000}, menu \"{s2?.Title}\" {l2:0.000}, silent at 0%, every race song starts at full energy{(weak.IsEmpty ? "" : " except " + string.Join(", ", weak))}");
        }
        {   // the pace setting speeds up driving and the clock on screen stays in real seconds
            var was = Track.Cur.Def; Track.Load(TrackDef.Oval()); var far = new List<float>(); var clock = new List<float>(); var wait = new List<float>(); for (int p = 0; p < World.Paces.Length; p++) { using var h = new HostSession("A", 0, false, seed: 3); h.W.Pace = p; h.W.StartRace(); int f = 0; while (h.W.Phase != Phase.Racing) { h.Update(1 / 60.0, () => default); f++; } wait.Add(f / 60f); float a = h.W.Racers[0]!.Progress; for (int k = 0; k < 240; k++) h.Update(1 / 60.0, () => h.W.Racers[0] is { } r ? new Brain(new Random(4)).Think(r, h.W) with { B = 0 } : default); far.Add(h.W.Racers[0]!.Progress - a); clock.Add(h.V.RaceTime); }
            check(far[0] < far[1] && far[1] < far[2] && far[2] < far[3] && clock.All(c => MathF.Abs(c - 4) < 0.1f) && wait.All(w => MathF.Abs(w - 3.5f) < 0.1f), $"four speeds: {string.Join(", ", far.Select((d, i) => World.Paces[i].name.ToLowerInvariant() + " " + d.ToString("0") + " m"))} in the first 4 s, countdown and clock stay real"); Track.Load(was);
        }
        var old = Track.Cur.Def; foreach (var d in new[] { TrackDef.Default(), TrackDef.Oval(), TrackDef.Glacier() })
        {
            d.Props.RemoveAll(p => p.Kind == PropKind.Boost); Track.Load(d); var tk = Track.Cur; int n = Track.Count, runs = 0, got = 0, free = 0, knocks = 0; float slow = 99; for (int s = 0; s < 2; s++) for (int i = 0; i < n; i++)
            {
                if (!tk.Rail[i, s] || tk.Rail[(i + n - 1) % n, s]) continue; runs++; foreach (bool close in new[] { true, false })
                { var c = new Car { Alive = true, Hp = 100, Pos = tk.P[i] + tk.N[i] * ((s * 2 - 1) * (close ? tk.Def.Half - 1.6f : 0)), Yaw = MathF.Atan2(tk.T[i].Y, tk.T[i].X), Vel = tk.T[i] * 40 }; bool hit = false; for (int k = 0; k < 12; k++) { var o = Drive.Step(ref c, new CInput { Throttle = 127, Steer = (sbyte)(close ? s * 200 - 100 : 0) }, false); hit |= c.Boost > 0; if (close && (o & Drive.Out.Wall) != 0) knocks++; if (close) slow = MathF.Min(slow, c.Vel.Length()); } if (close) { if (hit) got++; } else if (hit) free++; }
            }
            check(runs > 0 && got == runs && free == 0 && knocks == 0 && slow > 38, $"{d.Name}: {runs} boost rails work when hugged ({got}), not from mid-road ({free}), and never brake (slowest {slow:0} from 40)");
        } Track.Load(old);
        int st = Enumerable.Range(0, Track.Count).MinBy(q => Enumerable.Range(0, 24).Max(z => MathF.Abs(Track.Bend[(q + z) % Track.Count]))); float yaw = MathF.Atan2(Track.T[st].Y, Track.T[st].X);
        (World w, Racer a, Racer b) Two(byte kind, float ahead) { var w = new World(4); w.SetBots(2); var a = w.Racers[0]!; var b = w.Racers[1]!; a.Brain = b.Brain = null; w.Step(); a.Kind = kind; a.S = new Car { Alive = true, Hp = 100, Kind = kind, Pos = Track.P[st], Yaw = yaw }; b.Kind = 0; b.S = new Car { Alive = true, Hp = 100, Pos = Track.P[st] + a.S.Fwd * ahead, Yaw = yaw }; a.In = b.In = default; return (w, a, b); }
        { var c = new Car { Alive = true, Hp = 100, Kind = 3, Pos = Track.P[st], Yaw = yaw, Vel = Track.T[st] * 40 }; float one = 0, fast = 0; for (int k = 0; k < 60 * 9; k++) { Drive.Step(ref c, new CInput { Throttle = 127, B = Btn.Nitro }, false); c.Pos = Track.P[st]; c.Yaw = yaw; if (k == 59) one = c.Hp; fast = MathF.Max(fast, c.Vel.Length()); } var e = new Car { Alive = true, Hp = 100, Pos = Track.P[st], Yaw = yaw, Vel = Track.T[st] * 40 }; for (int k = 0; k < 60; k++) Drive.Step(ref e, new CInput { Throttle = 127, B = Btn.Nitro }, false);
          check(one is > 84 and < 86.5f && c.Hp >= 5 && c.Hp < 8 && fast > Drive.TopSpeed + 10 && e.Hp == 100 && !e.Boosting, $"the muscle car boosts on an empty bottle and pays with health ({100 - one:0} per second, stops at {c.Hp:0}), other cars cannot"); }
        foreach (bool up in new[] { true, false }) { var (w, a, b) = Two(3, 14); a.S.Vel = a.S.Fwd * 50; if (up) a.S.UltT = 3; a.In = new CInput { Throttle = 127 }; for (int k = 0; k < 60; k++) w.Step(); float gone = Vector2.Dot(a.S.Pos - b.S.Pos, a.S.Fwd); check(up ? b.S.Hp == 100 && b.S.Vel.Length() < 0.5f && gone > 10 : b.S.Hp < 100, up ? "on its springs the muscle car drives clean over others" : "without the springs it rams them"); }
        {   // the shockwave: up, down, and who is near flies off, who is far or in metal does not
            (float peak, float air, float off, bool spin, float hp, float own, int used) Slam(float gap, bool metal) { var (w, a, b) = Two(0, gap); a.S.Waves = 1; a.S.Vel = a.S.Fwd * 30; b.S.Vel = b.S.Fwd * 30; if (metal) b.S.Metal = 5; a.In = new CInput { Throttle = 127, B = Btn.Wave }; b.In = new CInput { Throttle = 127 }; float peak = 0, air = 0, fast = 0; bool spin = false; int n = 0; for (int k = 0; k < 60; k++) { w.Step(); peak = MathF.Max(peak, a.S.Air); air = MathF.Max(air, b.S.Air); spin |= b.S.Spin > 0; fast = MathF.Max(fast, Vector2.Distance(b.S.Vel, a.S.Vel)); if (w.Events.Any(e => e.Type == Ev.Wave)) n = 1; } return (peak, air, fast, spin, b.S.Hp, a.S.Hp, n * 10 + a.S.Waves); }
            var near = Slam(7, false); var far = Slam(24, false); var steel = Slam(7, true); check(near.used == 10 && near.peak is > 0.6f and < 2 && near.spin && near.air > 0.3f && near.off > 8 && near.hp is < 96 and > 55 && near.own > 90 && !far.spin && far.hp == 100 && !steel.spin, $"shockwave: hops {near.peak:0.0} m, throws a car 7 m away ({near.off:0} m/s, {near.air:0.0} m high, spins, {near.hp:0} HP left, own {near.own:0.0}, used {near.used}), not one 24 m away or in metal");
        }
        {   // twice the size: pushes others away and is faster, but can be hurt as before
            var (w, a, b) = Two(0, 14); a.S.Big = Drive.BigTime; a.S.Vel = a.S.Fwd * 50; a.In = new CInput { Throttle = 127 }; float min = 99, size = 0; for (int k = 0; k < 50; k++) { w.Step(); min = MathF.Min(min, a.S.Vel.Length()); size = MathF.Max(size, a.S.Size); } float other = b.S.Hp, mine = a.S.Hp; w.Mines.Add(new Mine { Id = 998, Pos = a.S.Pos + a.S.Fwd * 7, Owner = 1, Age = 1 }); for (int k = 0; k < 20; k++) w.Step(); float hurt = a.S.Hp;
            float Top(bool big) { var c = new Car { Alive = true, Hp = 100, Pos = Track.P[st], Yaw = yaw, Vel = Track.T[st] * 50, Big = big ? 7 : 0 }; for (int k = 0; k < 150; k++) { Drive.Step(ref c, new CInput { Throttle = 127 }, false); c.Pos = Track.P[st]; c.Yaw = yaw; } return c.Vel.Length(); } float fast = Top(true), plain = Top(false); var g = new Car { Alive = true, Hp = 100, Pos = Track.P[st], Yaw = yaw, Big = Drive.BigTime }; for (int k = 0; k < 60 * 8; k++) Drive.Step(ref g, default, false);
            check(size is > 1.9f and < 2.4f && min > 40 && mine == 100 && other < 80 && hurt < 60 && fast > plain * 1.08f && g.Size == 1, $"big: {size:0.0} times the size, pushes a car away (slowest {min:0} m/s, the other has {other:0} HP), faster ({fast:0} instead of {plain:0} m/s), but a mine still hurts ({hurt:0} HP left)");
        }
        { var (w, a, b) = Two(0, 9); a.S.Oils = 1; a.S.Pos += a.S.Fwd * 20; a.In = new CInput { B = Btn.Oil }; w.Step(); a.In = default; bool laid = w.Ices.Count(q => q.Oil) == 1 && a.S.Oils == 0; b.S.Pos = Track.P[st]; b.S.Vel = b.S.Fwd * 40; b.In = new CInput { Throttle = 127, Steer = 60 }; float slip = 0; for (int k = 0; k < 40; k++) { w.Step(); slip = MathF.Max(slip, b.S.Slip); } check(laid && slip > 0.5f && a.S.Slip == 0, "oil lies behind the car and makes others slide, not its owner"); }
        { var (w, a, b) = Two(0, 14); a.S.Metal = 5; a.S.Vel = a.S.Fwd * 50; a.In = new CInput { Throttle = 127 }; w.Mines.Add(new Mine { Id = 999, Pos = a.S.Pos + a.S.Fwd * 6, Owner = 1, Age = 1 }); float min = 99; for (int k = 0; k < 40; k++) { w.Step(); min = MathF.Min(min, a.S.Vel.Length()); } check(a.S.Hp == 100 && b.S.Hp < 75 && min > 40, $"metal skin: through a mine and a car without a scratch (slowest {min:0} m/s, the other has {b.S.Hp:0} HP)"); }
    }
    static void Online(Action<bool, string> check)
    {
        // Host plus three players over real UDP sockets, with bad network conditions added.
        var host = new HostSession("Host", 2, true, stun: false, seed: 5); host.W.Laps = 1; var av = Environment.GetCommandLineArgs(); int pa = Array.IndexOf(av, "--pace"); if (pa > 0) host.W.Pace = int.Parse(av[pa + 1]);
        var inv = host.Invite!.Value; var loop = new IPEndPoint(IPAddress.Loopback, inv.Lan.Port);
        var cl = Enumerable.Range(0, 3).Select(i => new ClientSession("P" + i, [loop], inv.Key, stun: false)).ToArray();
        host.Link!.SimLag = 0.05; host.Link.SimLoss = 0.05; foreach (var c in cl) { c.Link!.SimLag = 0.05; c.Link.SimLoss = 0.05; }
        var rng = new Random(3); var brains = Enumerable.Range(0, 4).Select(_ => new Brain(new Random(9))).ToArray();
        CInput Drv(int id, int b) => host.W.Racers[id] is { } r ? brains[b].Think(r, host.W) : default;
        void Tick(int count, Action? each = null)
        {
            for (int t = 0; t < count; t++)
            {
                host.Update(1 / 60.0, () => Drv(host.LocalId, 3));
                for (int i = 0; i < 3; i++) { int k = i; cl[i].Update(1 / 60.0, () => cl[k].V.Me >= 0 ? Drv(cl[k].V.Me, k) : default); }
                each?.Invoke(); if (t % 4 == 0) Thread.Sleep(0);
            }
        }
        Tick(180);
        check(cl.All(c => c.Joined) && host.Connected == 3, "three players joined over UDP with 100 ms ping and 5% loss");
        check(host.W.All.Count() == 6 && cl.All(c => c.V.Cars.Count(x => x.On) == 6), "everyone sees the same six cars");
        check(cl[0].V.Cars[host.LocalId].Name == "Host", "names arrive");
        host.W.StartRace();
        var gapErr = new List<float>(); var hostAt = new Queue<Vector2[]>(); var corr = new List<float>(); var step = new List<float>(); var extra = new List<float>(); var prev = new Vector2[3]; int maxPkt = 0;
        Tick(60 * 150, () =>
        {
            // What player 0 sees now should match what the host computes when it reaches the same input.
            hostAt.Enqueue(cl[0].V.Cars.Select(c => c.On && c.S.Alive && c.S.Spin <= 0 ? c.Pos : default).ToArray());
            if (hostAt.Count > 5)
            {
                var seen = hostAt.Dequeue(); int me = cl[0].V.Me;
                for (int o = 0; o < World.Max; o++) if (o != me && seen[o] != default && seen[me] != default && host.W.Racers[o] is { S.Alive: true } ro && host.W.Racers[me]!.S.Alive && Vector2.Distance(seen[o], seen[me]) < 25)
                    gapErr.Add(((seen[o] - seen[me]) - (ro.S.Pos - host.W.Racers[me]!.S.Pos)).Length());
            }
            for (int i = 0; i < 3; i++)
            {
                corr.Add(cl[i].LastCorrection); var m = cl[i].V.Mine; if (m == null) continue;
                if (m.S.Alive && prev[i] != default) { float sp = (m.Pos - prev[i]).Length() * 60; step.Add(sp); extra.Add(sp / host.W.Speed - m.S.Vel.Length()); } prev[i] = m.S.Alive ? m.Pos : default;
            }
            if (host.W.Phase == Phase.Results) maxPkt = 1;
        });
        gapErr.Sort(); check(gapErr.Count > 100 && gapErr[gapErr.Count / 2] < Drive.TopSpeed / 60 * 1.2f * MathF.Sqrt(MathF.Max(1, host.W.Speed)), $"nearby cars are drawn where they really are: median error {gapErr[gapErr.Count / 2]:0.00} m (one tick of driving is {Drive.TopSpeed / 60:0.00} m), 90% {gapErr[(int)(gapErr.Count * 0.9)]:0.00} m");
        corr.Sort(); step.Sort();
        check(maxPkt == 1, "online race ran to the results screen");
        check(corr[(int)(corr.Count * 0.95)] < 0.6f, $"own-car prediction matches host: median {corr[corr.Count / 2]:0.000} m, 95% {corr[(int)(corr.Count * 0.95)]:0.000} m");
        check(step[(int)(step.Count * 0.995)] < (host.W.Pace == 1 ? 98 : 99) /* nitro with full momentum and slipstream: 76 x 1.255, and 2% for the fastest car */ * host.W.Speed, $"own car moves smoothly: 99.5% of frames under {step[(int)(step.Count * 0.995)]:0} m/s on screen");
        extra.Sort(); float X(double q) => extra[(int)(extra.Count * q)]; check(MathF.Abs(X(0.5)) < 0.5f && X(0.95) < 4, $"own car on screen matches its real speed: off by {X(0.5):0.0} m/s in the middle, {X(0.95):0.0} at 95%");
        check(cl.All(c => c.V.Phase == host.W.Phase), "all players agree on the race phase");
        check(cl[0].Rtt is > 0.08 and < 0.2, $"ping measured: {cl[0].Rtt * 1000:0} ms");

        using (var evil = new System.Net.Sockets.UdpClient())
            for (int i = 0; i < 4000; i++)
            {
                var junk = new byte[rng.Next(0, 300)]; rng.NextBytes(junk);
                if (junk.Length > 8 && i % 2 == 0) { junk[0] = (byte)'C'; junk[1] = (byte)'R'; junk[2] = Session.Proto; junk[3] = (byte)rng.Next(11); BitConverter.GetBytes(inv.Key).CopyTo(junk, 4); }
                evil.Send(junk, junk.Length, i % 3 == 0 ? new IPEndPoint(IPAddress.Loopback, cl[0].Link!.Lan.Port) : loop); if (i % 50 == 0) Tick(1);
            }
        Tick(600);
        check(host.Connected >= 3 && cl.All(c => c.Ended == null), "4000 garbage packets do not disturb the game");

        int before = host.Connected; cl[2].Dispose(); cl[2] = new ClientSession("Late", [loop], inv.Key, stun: false); Tick(200);
        check(cl[2].Joined, "a player can leave and another can join mid-game");
        // Reply-code path: host punches towards the joiner.
        check(host.AcceptReply(new Code(true, new IPEndPoint(IPAddress.Loopback, 5), cl[2].Link!.Lan, inv.Key)) && !host.AcceptReply(inv), "host accepts reply codes only");
        check(Math.Max(host.Link!.Largest, cl.Max(c => c.Link!.Largest)) < 1250, $"packets stay small enough for any router (largest {host.Link.Largest} bytes)");
        host.Dispose(); for (int t = 0; t < 60; t++) { foreach (var c in cl) c.Update(1 / 60.0, () => default); Thread.Sleep(1); }
        check(cl.All(c => c.Ended != null), "players are told when the host closes the game");
        foreach (var c in cl) c.Dispose();
    }
}
