using System.Numerics;
using Raylib_cs;
using static Raylib_cs.Raylib;
using static Blurred.Ui;
namespace Blurred;

static partial class Program
{
    enum Screen { Menu, Join, Game, Edit }
    static Render R = null!; static Session? S; static LanFinder? lan; static Screen screen; static bool first, paused, latchMine, latchRocket, latchShield, latchUlt, latchFix, latchStrip, latchOil, latchHop, latchWave, overUi, wantQuit, testing;
    static string name = "Player" + Random.Shared.Next(100, 999), note = ""; static float noteT; static bool editName; static byte kind;
    static readonly List<(string text, Color c, float t)> feed = new(); static string big = ""; static float bigT, bigAge, got = 9, lastRoll, placeAge = 9; static int lastPlace; static bool showAll; static float wreckAge = 9; static Item gotItem; static string fuelText = ""; static float perk, perkWas; static string perkName = ""; static ushort aim;
    static readonly string[] menuWords = ["SOLO", "HOST", "JOIN", "BUILD"]; static bool help; static int menuSel, pauseSel; static string word = "SOLO"; static float wordAge = 9; static List<TrackDef> tracks = []; static TrackDef chosen = TrackDef.Downtown(); static int cursor = -1; static Vector2 cursorAt;
    static readonly string NameFile = Path.Combine(Store.Root, "name.txt");

    static readonly List<float> frames = new();
    [STAThread]
    static int Main(string[] a)
    {
        string? Arg(string k) { int i = Array.IndexOf(a, k); return i >= 0 && i + 1 < a.Length ? a[i + 1] : null; }
        bool Has(string k) => a.Contains(k);
        if (Arg("--bench") is { } bf) { File.WriteAllText(bf, SelfTest.Bench(int.Parse(Arg("--level") ?? "1"))); return 0; } if (Arg("--selftest") is { } p) return SelfTest.Run(p, false); if (Arg("--selftest-online") is { } p2) return SelfTest.Run(p2, true);
        try { if (File.Exists(NameFile)) { var l = File.ReadAllLines(NameFile); if (l.Length > 0) name = Session.Clean(l[0]); if (l.Length > 1 && byte.TryParse(l[1], out byte ck) && ck < CarKind.All.Length) kind = ck; if (l.Length > 2 && int.TryParse(l[2], out int vol)) Audio.Volume = Math.Clamp(vol, 0, 100) / 100f; if (l.Length > 4 && int.TryParse(l[4], out int mv)) Music.Volume = Math.Clamp(mv, 0, 100) / 100f; first = l.Length > 3 && l[3].Trim() == "1"; } } catch (IOException) { }
        name = Arg("--name") ?? name; if (Arg("--car") is { } cn) kind = byte.Parse(cn);

        SetTraceLogLevel(Has("--trace") ? TraceLogLevel.Warning : TraceLogLevel.None); bool hidden = Has("--hidden");
        SetConfigFlags(ConfigFlags.Msaa4xHint | ConfigFlags.ResizableWindow | ConfigFlags.AlwaysRunWindow | (hidden ? ConfigFlags.HiddenWindow : ConfigFlags.VSyncHint));
        { var sz = (Arg("--size") ?? "1280x720").Split('x'); InitWindow(int.Parse(sz[0]), int.Parse(sz[1]), "Blurred"); } SetWindowMinSize(800, 500); SetExitKey(KeyboardKey.Null); if (hidden) SetTargetFPS(Has("--free") ? 0 : 60);
        Ui.Load(); R = new Render { First = (first || Has("--first")) && !Has("--chase") }; R.MakeQuestion(Fat); Render.Sheet = Arg("--icons"); Render.Turned = float.Parse(Arg("--turn") ?? "0"); R.MakeIcons(Fat); tracks = Store.Playable(); Audio.Open(!hidden); string? wav = Arg("--wav"); var tape = new List<float>();
        if (Arg("--track") is { } tn && tracks.Find(t => t.Name == tn) is { } td) chosen = td;
        Demo();

        // Switches used for automated checks.
        if (Arg("--pace") is { } pc) pace = int.Parse(pc); if (Arg("--level") is { } lc) level = int.Parse(lc); if (Has("--host")) Host(int.Parse(Arg("--bots") ?? "2")); else if (Has("--solo")) Solo(); else if (Arg("--join") is { } jc) Join(Code.Parse(jc)!.Value);
        if (Arg("--menu") is { } ms) menuSel = int.Parse(ms); if (Has("--paused")) paused = true; help = Has("--controls"); showAll = Has("--all"); if (Has("--joinscreen")) { screen = Screen.Join; lan = new LanFinder(); } if (Has("--editor")) { screen = Screen.Edit; OpenEdit(chosen); eTab = int.Parse(Arg("--tab") ?? "0"); if (Arg("--brush") is { } br) eBrush = int.Parse(br); if (Arg("--pick") is { } pk) { eSel = int.Parse(pk); eWhat = eTab == 1 ? What.Prop : What.Point; } }
        if (Arg("--theme") is { } th) Render.Force = int.Parse(th); bool auto = Has("--auto"), started = false, wrote = false, moved = false, died = false; float quit = float.Parse(Arg("--quit") ?? "0"); var shots = (Arg("--shots") ?? "").Split(',', StringSplitOptions.RemoveEmptyEntries).Select(float.Parse).ToList(); var work = new List<double>();

        while (!WindowShouldClose() && !wantQuit)
        {
            float dt = Has("--even") ? 1 / 60f : MathF.Min(GetFrameTime(), 0.25f); Time += dt; U = MathF.Min(GetScreenHeight() / 720f, GetScreenWidth() / 1100f); double t0 = GetTime();
            if (S is HostSession h1)
            {
                if (!wrote && Arg("--codefile") is { } cf && h1.Invite is { } inv) { File.WriteAllText(cf, inv.ToString()); wrote = true; }
                if (!started && Arg("--start") is { } need && h1.Connected >= int.Parse(need) && Time > 2) { started = true; h1.W.Laps = int.Parse(Arg("--laps") ?? "3"); h1.W.StartRace(); }
                if (Arg("--from") is { } fr && h1.W.Phase == Phase.Racing && !moved) { moved = true; h1.W.Move(0, float.Parse(fr)); } if (Has("--die") && Time > float.Parse(Arg("--die")!) && !died) { died = true; h1.W.Kill(0); }
                if (Has("--armed-bots")) foreach (var q in h1.W.Racers) if (q is { Bot: true }) { if (q.S.Mines == 0) q.S.Mines = 1; if (q.S.Oils == 0) q.S.Oils = 1; if (q.S.Shields == 0) q.S.Shields = 1; }
                if (Has("--armed") && h1.W.Racers[0] is { } me0) { ref var c = ref me0.S; c.Ammo = 60; c.Nitro = 3; if (c.Rockets == 0) c.Rockets = 2; if (c.Mines == 0) c.Mines = 2; if (c.Shields == 0) c.Shields = 1; if (c.UltT <= 0) c.Ult = 1; if (c.Strips == 0) c.Strips = 1; if (c.Oils == 0) c.Oils = 1; if (c.Waves == 0) c.Waves = 1; if ((Arg("--do") ?? "").Contains("big") && c.Big < 2) c.Big = c.Big > 0 ? 6 : Drive.BigTime; if ((Arg("--do") ?? "").Contains("metal") && c.Metal < 2) c.Metal = 6; if ((Arg("--do") ?? "").Contains("blade")) c.Blades = 9; if ((Arg("--do") ?? "").Contains("hurt")) c.Hp = 18; if ((Arg("--do") ?? "").Contains("flat")) c.Flat = (byte)(c.Kind == CarKind.Bike ? (Arg("--do") ?? "").Contains("rear") ? 4 : 5 : 9); }
            }
            if ((Arg("--do") ?? "").Contains("boom")) R.TestBoom(S?.V); Update(dt, auto, Arg("--do") ?? "");
            bool inLobby = screen == Screen.Game && S is { Ended: null } && S.V.Phase == Phase.Lobby && S is not ClientSession { Joined: false }; R.Middle = screen == Screen.Menu || inLobby && S!.Link == null; R.Showroom = screen is Screen.Menu or Screen.Join || inLobby; R.Edit = screen == Screen.Edit; if (R.Edit) EditFrame(dt); else { R.ViewSize = 72; R.Ghost = null; } var vw = R.Edit ? eView : S!.V; R.Step(vw, dt); R.Glow(vw);
            { var nw = inLobby ? S!.Link == null ? "SOLO" : "LOBBY" : menuWords[screen == Screen.Join ? 2 : menuSel]; if (R.Showroom && nw != word) { word = nw; wordAge = 0; } }
            BeginDrawing(); Clicked = IsMouseButtonPressed(MouseButton.Left); OverUi = false; Ui.StageKind = kind; Render.ShowName = name; bool stage = Has("--stage"); if (stage) { word = "BLURRED"; wordAge = 9; } if (R.Showroom) Wall(word, wordAge += dt, R.Middle ? 48 : 470); R.Draw(R.Edit ? eView : S!.V); R.UnderUi(); if (!stage) { Screens(dt); R.GlowUi(); } overUi = OverUi; Hear(dt); if (wav != null) { var part = new float[(int)(dt * Audio.Rate) * 2]; Audio.Fill(part); tape.AddRange(part); } if (Time > 3) work.Add(GetTime() - t0); EndDrawing(); if (Time > 5) frames.Add(GetFrameTime());
            if (shots.Count > 0 && Time >= shots[0]) { var img = LoadImageFromScreen(); ExportImage(img, Arg("--out") + shots[0].ToString("0.000") + ".png"); UnloadImage(img); shots.RemoveAt(0); }
            if (quit > 0 && Time > quit) break;
        }
        if (Arg("--out") is { } o && work.Count > 10) { work.Sort(); File.WriteAllText(o + "log.txt", $"{Path.GetFileName(o)}: {GetScreenWidth()}x{GetScreenHeight()} {(frames.Count > 0 ? 1 / frames.Average() : 0):0} pictures a second, work per frame {work.Average() * 1000:0.0} ms, worst 1% {work[(int)(work.Count * .99)] * 1000:0.0} ms, shaders {(R.ShadersOk && Ui.Ok && R.ProbeOk && R.ShadowOk ? "ok" : "BROKEN")}, car {R.Model.Triangles} triangles, cars {S!.V.Cars.Count(c => c.On)}, me {S.V.Me}, phase {S.V.Phase}, track {Track.Cur.Def.Name} {Track.Cur.Hash:x}, ended '{S.Ended}', largest packet {S.Link?.Largest}\n"); }
        if (wav != null) WriteTape(wav, tape); S?.Dispose(); lan?.Dispose(); Audio.Close(); CloseWindow(); return 0;
    }

    static void WriteTape(string f, List<float> s) { using var b = new BinaryWriter(File.Create(f)); int n = s.Count * 2; b.Write("RIFF"u8); b.Write(36 + n); b.Write("WAVEfmt "u8); b.Write(16); b.Write((short)1); b.Write((short)2); b.Write(Audio.Rate); b.Write(Audio.Rate * 4); b.Write((short)4); b.Write((short)16); b.Write("data"u8); b.Write(n); foreach (var x in s) b.Write((short)(x * 32767)); }
    static float rollTick; static bool ultWas, wasCount;
    static void Hear(float dt)
    {
        if (Clicked && OverUi) Audio.Play("click", 0.3f); if (IsKeyPressed(KeyboardKey.V) && !editName && screen == Screen.Game) { R.First = !R.First; SaveName(); } if (IsKeyPressed(KeyboardKey.M) && !editName && screen == Screen.Game) { if (Audio.Volume > 0 || Music.Volume > 0) Audio.Volume = Music.Volume = 0; else { Audio.Volume = 0.8f; Music.Volume = 0.5f; } SaveName(); } if (IsKeyPressed(KeyboardKey.N) && !editName && screen == Screen.Game) Music.Skip();
        { bool racing = screen == Screen.Game && S!.V.Phase != Phase.Lobby; bool begins = racing && S!.V.Phase == Phase.Countdown && !wasCount; wasCount = racing && S!.V.Phase == Phase.Countdown; Music.Step(racing, begins, paused, dt); }
        if (screen != Screen.Game || S!.V.Phase == Phase.Lobby || S is HostSession { Connected: 0 } && paused || S!.Ended != null) { Audio.Silence(); return; }
        Audio.Step(S.V, R.Cam, dt); if (S.V.Mine is not { } me) return; if (me.S.Roll > 0 && (rollTick -= dt) <= 0) { rollTick = 0.09f; Audio.Play("tick", 0.12f); }
        bool ult = me.S.Ult >= 1; if (ult && !ultWas) Audio.Play("ready", 0.22f); ultWas = ult;
    }
    static void Set(Session s, Screen sc) { S?.Dispose(); lan?.Dispose(); lan = null; S = s; screen = sc; paused = false; feed.Clear(); bigT = 0; got = 9; lastRoll = 0; lastPlace = 0; editName = false; latchMine = latchRocket = latchShield = latchUlt = latchFix = latchStrip = latchOil = latchHop = false; }
    static void Demo() { testing = false; tracks = Store.Playable(); Track.Load(chosen); var h = new HostSession("", 8, false, player: false); h.W.StartRace(); Set(h, Screen.Menu); }
    static int pace = 1, level = 1; // stay for the next race
    static HostSession Paced(HostSession h) { h.W.Pace = pace; h.W.Level = level; return h; }
    static void Solo() { Track.Load(chosen); Set(Paced(new HostSession(name, 5, false)), Screen.Game); }
    static void Host(int bots) { Track.Load(chosen); Set(Paced(new HostSession(name, bots, true)), Screen.Game); }
    static void Join(Code c) => Set(new ClientSession(name, [c.Public, c.Lan], c.Key), Screen.Game);
    static void Leave() { if (testing) { testing = false; Track.Load(chosen); var h = new HostSession("", 0, false, player: false); Set(h, Screen.Edit); } else Demo(); }
    static void Note(string s) { note = s; noteT = 4; }
    /// <summary>0 normal pointer, 1 hidden (crosshair), 2 captured for looking around.</summary>
    static void Cursor(int mode)
    {
        if (mode == cursor) return; if (mode == 2) { cursorAt = GetMousePosition(); DisableCursor(); } else { if (cursor == 2) { EnableCursor(); SetMousePosition((int)cursorAt.X, (int)cursorAt.Y); } if (mode == 1) HideCursor(); else ShowCursor(); } cursor = mode;
    }

    static void Update(float dt, bool auto, string act)
    {
        if (IsKeyPressed(KeyboardKey.F11)) ToggleBorderlessWindowed();
        if (IsKeyPressed(KeyboardKey.Escape)) { if (editName) editName = false; else if (help) help = false; else if (screen == Screen.Game && S is HostSession { Connected: 0, W.Phase: Phase.Lobby } && !paused) { Demo(); return; } else if (screen == Screen.Game) paused = !paused; else if (screen == Screen.Join) { screen = Screen.Menu; lan?.Dispose(); lan = null; } else if (eBrush >= 0) eBrush = -1; else eOpen = eName = false; }
        lan?.Update(dt); if (screen == Screen.Edit) { Cursor(0); return; }
        var v = S!.V; var me = v.Mine; bool play = screen == Screen.Game && v.Phase != Phase.Lobby && !paused && S.Ended == null && me != null; var i = new CInput();
        bool look = play && !auto && IsMouseButtonDown(MouseButton.Right) && (R.Looking || !overUi); R.Looking = look || act.Contains("look");
        if (look && cursor == 2) { var d = GetMouseDelta(); R.LookYaw = Track.Wrap(R.LookYaw + d.X * 0.0032f); R.LookPitch = Math.Clamp(R.LookPitch + d.Y * 0.0022f, -0.35f, 0.9f); }
        if (act.Contains("look")) R.LookYaw = act.Contains("back") ? MathF.PI : 1.1f;
        bool pointer = !play || v.Phase == Phase.Lobby && overUi; Cursor(look ? 2 : pointer ? 0 : 1);
        if (play)
        {
            if (auto) i = AutoDrive(me!, act);
            else
            {
                float thr = Ax(KeyboardKey.W, KeyboardKey.Up) - Ax(KeyboardKey.S, KeyboardKey.Down), st = Ax(KeyboardKey.D, KeyboardKey.Right) - Ax(KeyboardKey.A, KeyboardKey.Left);
                bool drift = IsKeyDown(KeyboardKey.Space), fire = IsMouseButtonDown(MouseButton.Left) && (look || !overUi), nitro = IsKeyDown(KeyboardKey.LeftShift);
                latchMine |= IsKeyPressed(KeyboardKey.E); latchShield |= IsKeyPressed(KeyboardKey.R); latchRocket |= IsKeyPressed(KeyboardKey.Q); latchUlt |= IsKeyPressed(KeyboardKey.F); latchFix |= IsMouseButtonPressed(MouseButton.Middle) || IsKeyPressed(KeyboardKey.G); latchStrip |= IsKeyPressed(KeyboardKey.T); latchOil |= IsKeyPressed(KeyboardKey.X); latchWave |= IsKeyPressed(KeyboardKey.B); latchHop |= IsKeyPressed(KeyboardKey.LeftControl) || IsKeyPressed(KeyboardKey.LeftAlt) || IsMouseButtonPressed(MouseButton.Side) || IsMouseButtonPressed(MouseButton.Extra);
                var ray = GetScreenToWorldRay(look ? new Vector2(GetScreenWidth(), GetScreenHeight()) / 2 : GetMousePosition(), R.Cam); var d = ray.Direction;
                var sf = me!.Seat(); var mid = sf.Pos + sf.Up; float fall = Vector3.Dot(d, sf.Up); var hit = fall < -0.01f ? ray.Position + d * (Vector3.Dot(mid - ray.Position, sf.Up) / fall) - mid : d; if (look) hit = R.Cam.Target - R.Cam.Position; var flat = sf.Flat(hit);
                aim = Drive.Aim(MathF.Atan2(flat.Y, flat.X));
                if (IsGamepadAvailable(0))
                {
                    float rt = (GetGamepadAxisMovement(0, GamepadAxis.RightTrigger) + 1) / 2, lt = (GetGamepadAxisMovement(0, GamepadAxis.LeftTrigger) + 1) / 2, lx = GetGamepadAxisMovement(0, GamepadAxis.LeftX);
                    thr += rt - lt; if (MathF.Abs(lx) > 0.12f) st += lx; drift |= IsGamepadButtonDown(0, GamepadButton.RightFaceDown); nitro |= IsGamepadButtonDown(0, GamepadButton.RightFaceRight);
                    bool pf = IsGamepadButtonDown(0, GamepadButton.RightTrigger1), pr = IsGamepadButtonPressed(0, GamepadButton.RightFaceUp); fire |= pf; latchRocket |= pr; latchMine |= IsGamepadButtonPressed(0, GamepadButton.LeftTrigger1); latchShield |= IsGamepadButtonPressed(0, GamepadButton.RightFaceLeft); latchUlt |= IsGamepadButtonPressed(0, GamepadButton.LeftFaceUp); latchFix |= IsGamepadButtonPressed(0, GamepadButton.LeftFaceRight); latchStrip |= IsGamepadButtonPressed(0, GamepadButton.LeftFaceDown); latchOil |= IsGamepadButtonPressed(0, GamepadButton.LeftFaceLeft); latchHop |= IsGamepadButtonPressed(0, GamepadButton.LeftThumb); latchWave |= IsGamepadButtonPressed(0, GamepadButton.MiddleLeft); if (IsGamepadButtonPressed(0, GamepadButton.RightThumb)) { R.First = !R.First; SaveName(); }
                    float ax = GetGamepadAxisMovement(0, GamepadAxis.RightX), ay = GetGamepadAxisMovement(0, GamepadAxis.RightY); if (ax * ax + ay * ay > 0.1f) aim = Drive.Aim(me!.Yaw + MathF.Atan2(ax, -ay)); else if (pf || pr) aim = Drive.Aim(me!.Yaw);
                }
                i.Throttle = (sbyte)(Math.Clamp(thr, -1, 1) * 127); i.Steer = (sbyte)(Math.Clamp(st, -1, 1) * 127); i.Aim = aim;
                i.B = (drift ? Btn.Drift : 0) | (fire ? Btn.Fire : 0) | (nitro ? Btn.Nitro : 0) | (latchMine ? Btn.Mine : 0) | (latchRocket ? Btn.Rocket : 0) | (latchShield ? Btn.Shield : 0) | (latchUlt ? Btn.Ult : 0) | (latchFix ? Btn.Fix : 0) | (latchStrip ? Btn.Strip : 0) | (latchOil ? Btn.Oil : 0) | (latchHop ? Btn.Hop : 0) | (latchWave ? Btn.Wave : 0);
            }
        }
        S.Kind = kind; R.ShowKind = kind;
        if (S is HostSession h) h.Paused = paused && h.Connected == 0;
        bool used = false; S.Update(dt, () => { used = true; return i; }); if (used) latchHop = latchWave = false; if (used) latchMine = latchRocket = latchShield = latchUlt = latchFix = latchStrip = latchOil = false;
        foreach (var e in v.New.ToArray()) { R.OnEvent(e, v); if (screen == Screen.Game) { Say(e, v); Audio.OnEvent(e, v); } } v.New.Clear();
        me = v.Mine; got += dt; placeAge += dt; bigAge += dt;
        if (me != null && (v.Phase != Phase.Results || paused))
        {
            if (lastRoll > 0 && me.S.Roll <= 0 && me.S.Alive) { got = 0.001f; gotItem = me.S.RollItem; R.Granted(v, gotItem); if (screen == Screen.Game) Audio.Play("drop", 0.4f, null, 1.25f); } lastRoll = me.S.Roll;
            if (me.Place != lastPlace) { lastPlace = me.Place; placeAge = 0; }
        }
        R.RearOn = screen == Screen.Game && v.Phase is Phase.Racing or Phase.Countdown && !IsKeyDown(KeyboardKey.C); R.UpdateCamera(v, dt, play && IsKeyDown(KeyboardKey.C));
        if (screen == Screen.Menu && S is HostSession { W.Phase: Phase.Lobby } demo) demo.W.StartRace();
    }
    static float Ax(KeyboardKey a, KeyboardKey b) => IsKeyDown(a) || IsKeyDown(b) ? 1 : 0;
    static CInput AutoDrive(CarView c, string act)
    {
        if (act.Contains("grind"))
        {
            int q = Track.Nearest(c.Pos); float v = c.S.Vel.Length(), lat = Vector2.Dot(c.Pos - Track.P[q], Track.N[q]); if (c.S.Grind > 0) return new CInput { Throttle = 127, Steer = (sbyte)(Math.Clamp(-c.S.Bal * 1.6f + Track.Bend[q] * v * v * 0.004f, -1, 1) * 127) };
            int q2 = (q + 10) % Track.Count; var to = Track.P[q2] + Track.N[q2] * (Track.Half - 1.6f) - c.Pos; return new CInput { Throttle = 127, Steer = (sbyte)(Math.Clamp(Track.Wrap(MathF.Atan2(to.Y, to.X) - c.Yaw) * 2.5f, -1, 1) * 127), B = lat > Track.Half - 2.4f && Time % 0.3f < 0.05f ? Btn.Hop : 0 };
        }
        int k = (Track.Nearest(c.Pos) + 9) % Track.Count; var g = Track.P[k] - c.Pos; for (int z = 0; z < 2; z++) if (act.Contains("wall") && Track.Cur.Wide[k, z] > 7 && !(z == 1 && Track.Cur.Tube[k])) g += Track.N[k] * ((z * 2 - 1) * (Track.Half + (act.Contains("loop") ? 25 : act.Contains("top") ? 14 : 9))); int k5 = Track.Nearest(c.Pos); if (Track.Cur.Broken(k) || Track.Cur.Broken(k5)) g = Track.P[k] + Track.N[k] * (Track.Cur.HoleSg[Track.Cur.Broken(k) ? k : k5] * (Track.Half + 10)) - c.Pos; if (act.Contains("round") && Track.Cur.Tube[k5]) g = Track.T[k5] + Track.N[k5] * 0.9f; float da = Track.Wrap(MathF.Atan2(g.Y, g.X) - c.Yaw); bool drift = act.Contains("drift") && MathF.Abs(da) > 0.06f;
        return new CInput { Throttle = (sbyte)(c.S.Vel.Length() > 33 && !act.Contains("nitro") ? 0 : 127), Steer = (sbyte)(Math.Clamp(da * 2.5f, -1, 1) * 127), Aim = Drive.Aim(c.Yaw + MathF.Sin(Time) * 0.3f), B = (c.S.Ammo > 0 && !act.Contains("drift") ? Btn.Fire : 0) | ((int)(Time * 2) % 6 == 0 ? Btn.Mine : 0) | ((int)(Time * 2) % 5 == 0 ? Btn.Rocket : 0) | (act.Contains("nitro") ? Btn.Nitro : 0) | (drift ? Btn.Drift : 0) | (act.Contains("shield") && Time % 3 < 0.1f ? Btn.Shield : 0) | (act.Contains("ult") && Time % 1 < 0.1f ? Btn.Ult : 0) | (act.Contains("strip") && Time % 2 < 0.1f ? Btn.Strip : 0) | (act.Contains("oil") && Time % 2 < 0.1f ? Btn.Oil : 0) | (act.Contains("hop") && Time % 1.5f < 0.1f ? Btn.Hop : 0) | (act.Contains("wave") && Time % 2 < 0.1f ? Btn.Wave : 0) };
    }
    static void Say(GameEvent e, View v)
    {
        string N(int i) => i < World.Max ? v.Cars[i].Name : "?"; void Shout(string s, float t = 1.4f) { big = s; bigT = t; bigAge = 0; }
        switch (e.Type)
        {
            case Ev.Beep: Shout(((int)MathF.Ceiling(v.PhaseTime)).ToString(), 1); break; case Ev.Go: Shout("GO!"); break; case Ev.Ult: if (e.A == v.Me) Shout(CarKind.All[Math.Min((int)e.B, CarKind.All.Length - 1)].UltName, 1.1f); break;
            case Ev.Ride: if (e.A == v.Me) Shout("PASSENGER: " + N(e.B).ToUpper()); else if (e.B == v.Me) Shout("TAKEN BY TAXI", 1.8f); break;
            case Ev.DropOff when e.A == v.Me && e.B == 255: Shout("NOBODY CLOSE", 1); break;
            case Ev.Heal when e.A == v.Me: Shout("+" + e.B + " HP", 1); break;
            case Ev.Fuel when e.A == v.Me: fuelText = "RAM"; break;
            case Ev.Wreck: feed.Add((e.B < World.Max ? $"{N(e.B)} wrecked {N(e.A)}" : $"{N(e.A)} got wrecked", e.B < World.Max ? Render.Colors[e.B] : Soft, 4)); if (e.B == v.Me && e.B != e.A) Shout("WRECKED " + N(e.A).ToUpper()); break;
            case Ev.Lap when e.A == v.Me: Shout(e.B == v.Laps ? "FINAL LAP!" : "LAP " + e.B); break;
            case Ev.Finish: if (e.A == v.Me) Shout("FINISH!", 3); feed.Add(($"{N(e.A)} finished {Ord(e.B)}", Paper, 5)); break;
        }
    }

    // ---- screens ----
    static void Screens(float dt)
    {
        switch (screen) { case Screen.Menu: Menu(); break; case Screen.Join: JoinUi(); break; case Screen.Edit: EditorUi(); break; default: Game(dt); break; }
        if ((noteT -= dt) > 0) { float w = W(note, 20) + 44; float ny = screen is Screen.Menu or Screen.Join ? 84 : SH - 112; Skew(SW / 2 - w / 2, ny, w, 40, Paper); T(note, SW / 2, ny + 10, 20, Ink, 1); }
    }
    static readonly Color[] tiles = [Accent, new(110, 232, 200, 255), new(196, 132, 255, 255), new(255, 196, 104, 255)];
    static void Menu()
    {
        float sw = SW, sh = SH; int hit = -1; bool was = editName, open = help; if (open) Clicked = false;
        Lean("BLURRED", 48, 44, 23, Paper);
        Cap("Driver", sw - 48 - 226 - 12, 36, Soft, 2); TextField(ref name, ref editName, sw - 48 - 226, 24, 226, c => c >= 32 && c < 256 && c != 127); if (was && !editName) SaveName();
        Garage();
        // The four ways to play, side by side.
        string[] over = [$"{Track.Cur.Def.Name}, 5 bots", "Invite friends by code", "Code or same wifi", "Draw your own track"], title = ["SOLO RACE", "HOST GAME", "JOIN GAME", "MAP MAKER"]; float gap = 10, first = 1.35f, w = (sw - 96 - gap * 3) / (3 + first), x = 48, y = sh - 184;
        for (int i = 0; i < 4; i++) { float tw = i == 0 ? w * first : w; if (Tile("main" + i, over[i], title[i], x, y, tw, 108, tiles[i], menuSel == i, out bool hot)) hit = i; if (hot && !open) menuSel = i; if (i == 0) MiniTrack(x + tw - 112, y + 16, 92, 62, menuSel == 0 ? Ink : Soft); x += tw + gap; }
        if (!was && !open) { if (IsKeyPressed(KeyboardKey.Right) || IsKeyPressed(KeyboardKey.D)) menuSel = (menuSel + 1) % 4; if (IsKeyPressed(KeyboardKey.Left) || IsKeyPressed(KeyboardKey.A)) menuSel = (menuSel + 3) % 4; if (IsKeyPressed(KeyboardKey.Enter)) hit = menuSel; }
        float fx = 48; bool Foot(string k, string s) { float kw = k == "" ? -7 : KeyW(k), fw = kw + W(s, 18) + 30, fy = sh - 56; bool o = Zone(fx, fy, fw, 34); if (k != "") Key(k, fx, fy + 6); T(s, fx + kw + 9, fy + 8, 18, o ? Accent : Paper); fx += fw + 8; return o && Clicked; }
        if (Foot("ENTER", "SELECT")) hit = menuSel; if (Foot("F1", "CONTROLS") || !open && IsKeyPressed(KeyboardKey.F1)) help = true; if (Foot("F11", "FULLSCREEN")) ToggleBorderlessWindowed(); if (Foot("", "QUIT")) wantQuit = true;
        if (hit >= 0) SaveName(); if (open) { Clicked = IsMouseButtonPressed(MouseButton.Left); Controls(); return; }
        switch (hit) { case 0: Solo(); break; case 1: Host(2); break; case 2: screen = Screen.Join; lan = new LanFinder(); break; case 3: OpenEdit(chosen); eOpen = false; screen = Screen.Edit; break; }
    }
    static readonly string[] ultText = ["Leaves slippery ice behind you", "Blocks the road, refills 25% nitro", "Charges with wheel blades, mends tyres", "Rides up and drives over others", "Hooks a car or wall, pulls you in", "Huge slipstream, also from far back", "Free nitro, sets the road on fire", "Takes a car along, into walls", "Shoves and hurts cars ahead"];
    static readonly string[] traits = ["Nitro lasts longer, grinds cooler", "Front rams hit harder, no damage", "Plates throw bullets back", "Boosts on HP when nitro is empty", "Two small front guns, self-loading", "Mends a tyre with one click", "Passing cars close pulls you on", "No bumps for a while refills nitro", "Heals itself, drops a repair case"];
    static readonly float[] statBar = new float[4];
    static readonly float[] pickIn = new float[CarKind.All.Length];
    /// <summary>The car choice: one dark strip across the whole screen with a sign for every car, then its name and values, and what it can do.</summary>
    static void Garage()
    {
        const float h = 100; float dt = GetFrameTime(), sw = SW, y0 = SH - 184 - 14 - h, x = 48; int n = CarKind.All.Length, was = kind; var hue = Mix(Tone(StageA), Paper, 0.30f); var grey = new Color(172, 178, 198, 255); Rect(0, y0, sw, h, new(8, 9, 14, 190));
        if (!editName && !help && !paused) { int d = IsKeyPressed(KeyboardKey.Down) || IsKeyPressed(KeyboardKey.S) ? 1 : IsKeyPressed(KeyboardKey.Up) || IsKeyPressed(KeyboardKey.W) ? n - 1 : 0; if (d != 0) kind = (byte)((kind + d) % n); }
        bool slim = sw < 1240; float cw = slim ? 45 : 58, tp = slim ? 3 : 5; for (int i = 0; i < n; i++)
        {
            float bx = x + i * cw; bool o = Zone(bx, y0, cw, h); if (o && Clicked) kind = (byte)i; float a = pickIn[i] += ((i == kind ? 1 : 0) - pickIn[i]) * (1 - MathF.Exp(-18 * dt));
            if (a > 0.02f) Rect(bx, y0 + h * (1 - a), cw, h * a, hue); UltSign(i, bx + cw / 2, y0 + h / 2, 17.5f + 2.5f * a, Mix(o ? Paper : grey, Ink, a));
        }
        if (kind != was) SaveName(); T("Choose your car", x, y0 - 30, 19, Paper); float kx = x + W("Choose your car", 19) + 12; Key("W", kx, y0 - 31); Key("S", kx + KeyW("W") + 4, y0 - 31);
        var k = CarKind.All[kind]; x += n * cw + (slim ? 24 : 40); Lean(k.Name.ToUpperInvariant(), x, y0 + 27, 30, Paper);
        var bars = new (string name, float v)[] { ("Speed", (k.Speed - 0.90f) / 0.13f), ("Acceleration", (k.Accel - 0.90f) / 0.24f), ("Handling", (k.Turn - 0.91f) / 0.18f), ("Armour", (k.Tough - 0.74f) / 0.46f) };
        for (int i = 0; i < 4; i++)
        {
            float want = Math.Clamp(bars[i].v, 0.08f, 1), bx = x + i / 2 * (slim ? 172 : 226), by = y0 + 50 + i % 2 * 22, lab = i < 2 ? 92 : 68; statBar[i] += (want - statBar[i]) * (1 - MathF.Exp(-12 * dt)); const int ticks = 20; int on = Math.Max(1, (int)MathF.Round(statBar[i] * ticks)); T(bars[i].name, bx, by, 16, grey);
            for (int t = 0; t < ticks; t++) { float th = t % 5 == 4 || t == 0 ? 11 : 7; DrawLineEx(new Vector2(bx + lab + t * tp, by + 15 - th) * U, new Vector2(bx + lab + t * tp, by + 15) * U, 2 * U, t < on ? Paper : new Color(255, 255, 255, 46)); }
        }
        if (sw < 1080) return; float rx = sw - 48; Lean(k.UltName, rx, y0 + 27, 19, hue, 2); UltSign(kind, rx - FatW(k.UltName, 19) - 24, y0 + 27, 11.5f, hue); T(ultText[kind], rx, y0 + 50, 16, Paper, 2); T(traits[kind], rx, y0 + 72, 16, grey, 2);
    }
    /// <summary>All keys on one page, so that the front page stays empty.</summary>
    static void Controls()
    {
        float sw = SW, sh = SH, w = 760, h = 453, x = sw / 2 - w / 2, y = sh / 2 - h / 2; OverUi = true; Rect(0, 0, sw, sh, new(10, 11, 15, 190)); Rect(x, y, w, h, new(13, 14, 22, 250)); Lean("CONTROLS", x + 32, y + 44, 30, Paper); int i = 0;
        foreach (var (k, s) in new[] { ("WASD", "Drive"), ("SPACE", "Drift"), ("SHIFT", "Nitro"), ("F", "Ultimate"), ("MMB", "Fix tyre, 3 clicks each"), ("C", "Look back"), ("V", "First person"), ("M", "Sound on or off"), ("N", "Next song"), ("LMB", "Shoot"), ("RMB", "Look around"), ("Q", "Rocket"), ("E", "Mine"), ("R", "Shield"), ("T", "Spike strip"), ("X", "Oil"), ("B", "Shockwave"), ("CTRL", "Hop, grind on guard rails"), ("TAB", "Show all drivers") })
        { float cx = x + 32 + i / 9 * 356, cy = y + 84 + i % 9 * 33; Rect(cx, cy + 29, 340, 1, Slate); Key(k, cx, cy + 2); T(s, cx + 82, cy + 4, 18, Paper); i++; }
        if (Button("Close", x + w - 172, y + h - 58, 140, 38)) help = false;
    }
    /// <summary>Choose your car. The pick is remembered together with your name.</summary>
    static void CarPick(float x, float y)
    {
        void Go(int d) { kind = (byte)((kind + d + CarKind.All.Length) % CarKind.All.Length); SaveName(); } var k = CarKind.All[kind];
        Option("Car", k.Name, x, y, 440, Go);
    }
    /// <summary>One setting in a row: caption, arrows, value.</summary>
    static void Option(string cap, string val, float x, float y, float w, Action<int> go, string less = "<", string more = ">")
    {
        Zone(x, y, w, 44); Rect(x, y, w, 44, Panel); Cap(cap, x + 16, y + 14, Soft); float l = x + MathF.Min(108, w * 0.34f); if (Button(less, l, y + 6, 34, 32)) go(-1); if (Button(more, x + w - 42, y + 6, 34, 32)) go(1); T(val.ToUpperInvariant(), (l + 34 + x + w - 42) / 2, y + 11, 22, Paper, 1);
    }
    /// <summary>Shown while tyres are flat: which ones, and how far the repair is.</summary>
    static float tyreIn, tyrePunch, tyreFix;
    /// <summary>A burst tyre: the car from above with the bad wheel in red, the button to press, and one mark for every press it takes.</summary>
    static void Tyres(in Car c, float x, float y)
    {
        float dt = GetFrameTime(); bool on = c.Flat != 0 && c.Alive; tyreIn += ((on ? 1 : 0) - tyreIn) * (1 - MathF.Exp(-12 * dt)); if (c.Fix > tyreFix + 0.05f) tyrePunch = 1; tyreFix = c.Fix; tyrePunch *= MathF.Exp(-10 * dt); if (tyreIn < 0.03f) return; float a = tyreIn, beat = 0.5f + 0.5f * MathF.Sin(Time * 9); y += 14 * (1 - a);
        float s = 76 * (1 + 0.07f * tyrePunch), cx = x - 84; Glass(cx, y, s, Ui.Mix(new(255, 92, 84, 255), Accent, tyrePunch), a); if (c.Kind == CarKind.Bike) BikeTyres(c.Flat, cx, y, a, beat); else CarTyres(c.Flat, cx, y, a, beat);
        int n = BitOperations.PopCount(c.Flat), need = Math.Max(1, (int)MathF.Ceiling(1 / (c.Kind == CarKind.Race ? 1 : Drive.FixPress) - 0.01f)); float tx = cx + 56; Over(c.Kind == CarKind.Bike ? n > 1 ? "BOTH TYRES FLAT" : (c.Flat & 1) != 0 ? "FRONT TYRE FLAT" : "REAR TYRE FLAT" : n > 1 ? n + " FLAT TYRES" : "FLAT TYRE", tx, y - 32, 22, Blend(Paper, a), 0); if (a > 0.6f) Key("MMB", tx, y - 4 - 2 * beat); Over("PRESS", tx + KeyW("MMB") + 9, y - 2, 16, Blend(new(198, 205, 220, 255), a), 0);
        const float wide = 148; float gap = 5, one = (wide - gap * (need - 1)) / need; for (int k = 0; k < need; k++) { float fill = Math.Clamp(c.Fix * need - k, 0, 1), px = tx + k * (one + gap); Rect(px, y + 29, one, 4, Blend(Paper, 0.25f * a)); if (fill > 0) Rect(px, y + 29, one * fill, 4, Blend(Accent, a)); }
    }
    /// <summary>The car from above with its four wheels.</summary>
    static void CarTyres(int flat, float cx, float y, float a, float beat)
    {
        void Body(float w, float h, float r, Color col) => DrawRectangleRounded(new((cx - w / 2) * U, (y - h / 2) * U, w * U, h * U), r, 8, col); Body(21, 46, 0.55f, Blend(Paper, 0.95f * a)); DrawRectangleRounded(new((cx - 7.5f) * U, (y - 9) * U, 15 * U, 8 * U), 0.4f, 6, Blend(Night, 0.85f * a)); DrawRectangleRounded(new((cx - 7) * U, (y + 9) * U, 14 * U, 5 * U), 0.4f, 6, Blend(Night, 0.85f * a));
        int first = BitOperations.TrailingZeroCount((uint)flat); for (int i = 0; i < 4; i++) { bool bad = (flat >> i & 1) != 0; float wx = cx + (i % 2 == 0 ? -15 : 15), wy = y + (i < 2 ? -14 : 14); if (bad) DrawCircleV(new Vector2(wx, wy) * U, (11 + 3 * beat) * U, Blend(Red, (i == first ? 0.35f : 0.18f) * a)); DrawRectangleRounded(new((wx - 3) * U, (wy - 7) * U, 6 * U, 14 * U), 0.6f, 6, Blend(bad ? Ui.Mix(Red, Paper, i == first ? 0.35f * beat : 0) : Paper, a)); }
    }
    /// <summary>The motorcycle from the side with its two wheels, the front one on the right.</summary>
    static void BikeTyres(int flat, float cx, float y, float a, float beat)
    {
        Vector2 P(float u, float v) => new Vector2(cx + u, y + v) * U; var ink = Blend(Paper, 0.95f * a); void L(float x0, float y0, float x1, float y1, float w) { DrawLineEx(P(x0, y0), P(x1, y1), w * U, ink); DrawCircleV(P(x0, y0), w / 2 * U, ink); DrawCircleV(P(x1, y1), w / 2 * U, ink); }
        L(-17, 11, -3, 5, 3.2f); L(17, 11, 9, -11, 3.2f); L(9, -11, 3, -14, 3); L(-22, -7, -7, -4, 4.5f); L(-7, -4, 6, -6, 8); L(-3, 5, 5, 3, 8.5f); L(10, -6, 12, -5, 5); // swing arm, fork, handlebar, seat, tank, engine, lamp
        foreach (int s in new[] { 1, -1 })
        {
            bool bad = (flat & (s > 0 ? 1 : 4)) != 0, next = bad && (s > 0 || (flat & 1) == 0); var o = P(s * 17, 11); var col = bad ? Ui.Mix(Red, Paper, next ? 0.35f * beat : 0) : Paper; if (bad) DrawCircleV(o, (14 + 3 * beat) * U, Blend(Red, (next ? 0.35f : 0.18f) * a));
            DrawRing(o, 6.2f * U, 10 * U, bad ? 130 : 0, bad ? 410 : 360, 40, Blend(col, a)); DrawCircleV(o, 2.2f * U, Blend(col, a)); if (bad) DrawRectangleRounded(new((cx + s * 17 - 9) * U, (y + 17) * U, 18 * U, 4 * U), 0.8f, 6, Blend(col, a)); // a flat one is squashed on the ground
        }
    }
    static void SaveName() { name = Session.Clean(name); try { File.WriteAllText(NameFile, name + "\n" + kind + "\n" + (int)MathF.Round(Audio.Volume * 100) + "\n" + (R.First ? 1 : 0) + "\n" + (int)MathF.Round(Music.Volume * 100)); } catch (Exception e) when (e is IOException or UnauthorizedAccessException) { } }
    static void JoinUi()
    {
        float y = SH - 470; Lean("BLURRED", 48, 44, 23, Paper); Lean("WITH A CODE", 48, y + 38, 22, Paper); T("Copy your friend's invite code, then press the button.", 48, y + 60, 17, Soft);
        if (Button("Paste invite code", 48, y + 88, 392, 56, true, 1) || IsKeyDown(KeyboardKey.LeftControl) && IsKeyPressed(KeyboardKey.V))
        { var c = Code.Parse(GetClipboardText_()); if (c is { Reply: false } ok) { Join(ok); return; } Note(c == null ? "No valid invite code in your clipboard" : "That is a reply code, it goes to the host"); }
        Lean("SAME WIFI", 48, y + 182, 22, Paper); float ly = y + 206; foreach (var (ep, g) in lan!.Found.Take(4)) { if (Button($"{g.name}   {g.players}/8", 48, ly, 392, 38)) { Set(new ClientSession(name, [ep], g.key), Screen.Game); return; } ly += 43; }
        if (lan.Found.Count == 0) T("Looking for games" + new string('.', (int)(Time * 2) % 4), 48, ly, 18, Soft); Key("ESC", 48, SH - 50); bool bo = Zone(40, SH - 58, 130, 36); T("BACK", 48 + KeyW("ESC") + 9, SH - 48, 18, bo ? Accent : Paper); if (bo && Clicked) { screen = Screen.Menu; lan.Dispose(); lan = null; }
    }

    static void Game(float dt)
    {
        float sw = SW, sh = SH; var v = S!.V; var me = v.Mine;
        if (S.Ended != null) { Box(sw / 2 - 230, sh / 2 - 90, 460, 180); T(S.Ended, sw / 2, sh / 2 - 50, 24, Color.White, 1); if (Button("Back to menu", sw / 2 - 120, sh / 2 + 12, 240, 48, true, 1)) Demo(); return; }
        if (S is ClientSession { Joined: false } c)
        {
            Box(sw / 2 - 350, sh / 2 - 140, 700, 280); Lean("CONNECTING" + new string('.', (int)(Time * 2) % 4), sw / 2 - 318, sh / 2 - 98, 36, Paper);
            T("Not connecting? The host's router may need to know about you first.", sw / 2 - 318, sh / 2 - 58, 18, Color.White); T("Send this reply code to the host and leave this window open:", sw / 2 - 318, sh / 2 - 34, 18, Color.White);
            if (c.Reply is { } rc) { T(rc.ToString(), sw / 2 - 318, sh / 2 + 2, 24, Accent); if (Button("Copy reply code", sw / 2 - 318, sh / 2 + 58, 280, 48, true, 1)) { SetClipboardText(rc.ToString()); Note("Reply code copied"); } } else T("Preparing code...", sw / 2 - 318, sh / 2 + 2, 24, Soft);
            if (Button("Cancel", sw / 2 - 20, sh / 2 + 58, 160, 48, true, 2)) Demo(); return;
        }
        if (v.Phase == Phase.Lobby) { if (paused) Clicked = false; Lobby(v); if (paused && screen == Screen.Game) { Clicked = IsMouseButtonPressed(MouseButton.Left); Pause(); } return; }
        var plates = new List<(float x, float y, float k)>(); foreach (var o in v.Cars.OrderBy(q => q.On ? Vector3.DistanceSquared(q.Seat().Pos, R.Cam.Position) : 1e9f))
        {
            if (!o.On || o == me || !o.S.Alive) continue; var os = o.Seat(); var p3 = os.Pos + Vector3.Lerp(Vector3.UnitY, os.Up, 0.6f) * (3.1f * o.S.Size); var d = p3 - R.Cam.Position; float dist = d.Length(); bool next = v.Phase == Phase.Racing && me != null && o.Place == me.Place - 1; if (dist > (next ? 90 : 48) || Vector3.Dot(d, R.Cam.Target - R.Cam.Position) <= 0) continue;
            var s = GetWorldToScreen(p3, R.Cam) / U; float k = Math.Clamp(1.25f - dist / 90, 0.45f, 1); if (plates.Any(q => MathF.Abs(q.x - s.X) < 34 * (q.k + k) && MathF.Abs(q.y - s.Y) < 30 * (q.k + k))) continue; plates.Add((s.X, s.Y, k)); Over(o.Name, s.X, s.Y - 23 * k, 19 * k, Paper, 1); if (v.Phase == Phase.Racing) Over(Ord(o.Place), s.X, s.Y - 49 * k, 27 * k, Paper, 1); Rect(s.X - 30 * k, s.Y, 60 * k, 3.5f * k, new(14, 13, 20, 170)); Rect(s.X - 30 * k, s.Y, 60 * k * Math.Clamp(o.S.Hp / 100, 0, 1), 3.5f * k, o.S.Hp > 40 ? Paper : Red);
        }
        foreach (var q in R.Numbers)
        {
            var d = q.p - R.Cam.Position; if (Vector3.Dot(d, R.Cam.Target - R.Cam.Position) <= 0 || d.Length() > 80) continue; var s = GetWorldToScreen(q.p, R.Cam) / U; float z = (22 + MathF.Min(22, q.dmg * 0.45f)) * (1 + 0.6f * MathF.Exp(-14 * q.age));
            Big($"{q.dmg:0}", s.X + 30, s.Y - 26, z, q.dmg > 30 ? Red : Paper, Paper, 1, 0, Math.Clamp((0.9f - q.age) * 4, 0, 1));
        }
        if (R.Hurt > 0.01f) { int w = GetScreenWidth(), h = GetScreenHeight(), e = w / 9; Color r0 = new(255, 30, 40, 0), r1 = new(255, 30, 40, (int)(R.Hurt * 78)); DrawRectangleGradientH(0, 0, e, h, r1, r0); DrawRectangleGradientH(w - e, 0, e, h, r0, r1); DrawRectangleGradientV(0, h - h / 9, w, h / 9, r0, r1); }
        // A patrol car with its siren on lights up the edges of everybody's screen nearby.
        if (me != null) foreach (var o in v.Cars) if (o is { On: true } && o.S is { Alive: true, Kind: 1 or CarKind.Ambulance, UltT: > 0 } && Vector2.Distance(o.Pos, me.Pos) < 50)
            { float k = MathF.Min(1, o.S.UltT) * (1 - Vector2.Distance(o.Pos, me.Pos) / 50) * (0.5f + 0.5f * MathF.Sin(Time * 14)); int w = GetScreenWidth(), h = GetScreenHeight(), e = w / 7; bool flip = (int)(Time * 14 / MathF.Tau) % 2 == 0; Color a = new(255, 40, 55, 0), b = new(50, 110, 255, 0), a1 = new(a.R, a.G, a.B, (byte)(150 * k)), b1 = new(b.R, b.G, b.B, (byte)(150 * k)); if (flip) (a, b, a1, b1) = (b, a, b1, a1); DrawRectangleGradientH(0, 0, e, h, a1, a); DrawRectangleGradientH(w - e, 0, e, h, b, b1); break; }
        R.UnderUi(); // the red and blue edges above are not meant to shine
        bool race = v.Phase is Phase.Racing or Phase.Countdown, lobby = v.Phase == Phase.Lobby;
        if (me != null && (v.Phase != Phase.Results || paused))
        {
            // Everything floats over the world without panels: items top left, race top right, instruments bottom right, map bottom left.
            float slotY = 124, cx = Items(me.S, lobby ? 440 : 36, dt); Tyres(me.S, MathF.Max(345, sw / 2 - 262), sh - 92);
            if (race && R.RearOn && me.S.Alive && R.Rear.Id != 0) { float mw = 226, mh = mw / Render.RearAspect, mx = sw / 2 - mw / 2, my = cx > mx ? 104 : 16; Rect(mx - 1, my - 1, mw + 2, mh + 2, new(14, 13, 20, 200)); Glass(R.Rear, mx, my, mw, mh, 0); slotY = my + mh + 54; }
            if (me.S.Roll > 0 || got is > 0 and < 1.8f) { Slot(sw / 2, slotY, 76, me.S.Roll, me.S.RollItem, got); if (me.S.Roll <= 0) Over(gotItem switch { Item.Turret => "TURRET", Item.Mines => "MINES", Item.Nitro => "NITRO", Item.Repair => "REPAIRED", Item.Shield => "SHIELD", Item.Spikes => "SPIKE STRIP", Item.Blades => "WHEEL BLADES", Item.Oil => "OIL", Item.Metal => "METAL SKIN", Item.Wave => "SHOCKWAVE", Item.Big => "BIG", _ => "ROCKETS" }, sw / 2, slotY + 34, 19, Blend(Paper, Math.Clamp(got * 6, 0, 1) * Math.Clamp((1.8f - got) * 3, 0, 1)), 1); }
            float dx = sw - 152, dy = sh - 128, gx = dx - 172; Shade(dx, dy + 4, 150, 0.34f); Speedo(dx, dy, 112, me.S.Vel.Length() * 3.6f * v.Speed, 191 * v.Speed, me.S.Boosting, v.Speed);
            bool eats = me.S is { Kind: 3, Boosting: true, Boost: <= 0, Nitro: < 0.05f }, fill = me.S.Drifting && me.S.Charge > 0.05f; Gauge(gx, dy - 38, 37, me.S.Hp / 100, $"{MathF.Ceiling(MathF.Max(0, me.S.Hp)):0}", "HP", eats ? Mix(Red, Paper, 0.5f + 0.5f * MathF.Sin(Time * 16)) : me.S.Hp > 40 ? Paper : Red, 5);
            Gauge(gx, dy + 56, 37, me.S.Nitro / Drive.MaxNitro, $"{me.S.Nitro / Drive.MaxNitro * 100:0}", "NITRO", fill ? Mix(Accent, Paper, 0.5f + 0.5f * MathF.Sin(Time * 14)) : Accent, fill ? 8 : 5);
            Fuel(gx, dy + 56, me.S.Nitro / Drive.MaxNitro); Perk(me.S, dx, dy - 144, dt); if (me.S.Grind > 0) Balance(me.S, sw / 2, sh * 0.74f);
            { var ck = CarKind.All[me.S.Kind]; bool on = me.S.UltT > 0; UltIcon(me.S.Kind, gx - 94, dy + 56, 35, on ? me.S.UltT / (me.S.Fare > 0 ? Drive.RideTime : ck.UltTime) : me.S.Ult, on, "F"); if (me.S.Kind == CarKind.Taxi) CleanIcon(gx - 94, dy - 38, 29, me.S.Calm / Drive.CalmTime); }
            if (race)
            {
                if (Music.Now is { } song && Music.Volume > 0 && Music.Age < 6) { float a = Math.Clamp(MathF.Min(Music.Age * 3, 6 - Music.Age), 0, 1); Over(song.Title, 44, 40, 20, Blend(Paper, a)); Over(song.Artist, 44, 64, 16, Blend(Soft, a)); }
                float rx = sw - 44; Shade(rx - 70, 96, 210, 0.42f); var on = v.Cars.Where(c => c.On).OrderBy(c => c.Place).ToArray(); Lean(Track.Cur.Def.Name.ToUpperInvariant() + (v.Pace == 1 ? "" : "  " + World.Paces[v.Pace].name), rx, 42, 21, Paper, 2); Over(Clock(v.RaceTime), rx, 60, 29, Paper, 2); string lap = $"{Math.Clamp((int)MathF.Floor(me.Progress / Track.Length) + 1, 1, v.Laps)}/{v.Laps}"; Over(lap, rx, 94, 29, Paper, 2); Over("LAP", rx - W(lap, 29) - 12, 96, 18, Soft, 2);
                float z = 66 * (1 + 0.35f * MathF.Exp(-7 * placeAge)); string of = "/" + on.Length, pos = Math.Max(1, me.Place).ToString(); Over(of, rx, 138, 44, Paper, 2); float ox = rx - W(of, 44) - 3; Over(pos, ox, 157 - z / 2, z, new(255, 206, 72, 255), 2); Over("POS", ox - W(pos, 66) - 12, 140, 18, Soft, 2);
                if (showAll || IsKeyDown(KeyboardKey.Tab)) { float y = sh / 2 - on.Length * 15; Rect(40, y - 12, 250, on.Length * 30 + 24, Blend(Night, 0.78f)); foreach (var o in on) { Rect(40, y + 4, 3, 22, Render.Colors[Array.IndexOf(v.Cars, o)]); Over(o.Place.ToString(), 66, y + 5, 20, o == me ? Accent : Soft, 1); Over(o.Name, 88, y + 5, 20, o == me ? Accent : o.S.Alive ? Paper : Soft); Over(o.Wrecks.ToString(), 276, y + 5, 20, Soft, 2); y += 30; } }
                if (v.EndTimer > 0 && me.FinishPlace == 0) Big($"{MathF.Ceiling(v.EndTimer)}", sw / 2, 100, 40, Color.White, Red, 1);
                int at = Track.Nearest(me.Pos); if (me.S.Vel.Length() > 6 && Vector2.Dot(me.S.Vel, Track.T[at]) < -5) Big("WRONG WAY", sw / 2, sh * 0.40f, 40, Red, Red, 1);
            }
            if (!me.S.Alive) wreckAge = 0; else wreckAge += dt; if (wreckAge < 1) Big("WRECKED", sw / 2, sh * 0.36f, 46, Color.White, Red, 1, 0, Math.Clamp((1 - wreckAge) * 4, 0, 1));
        }
        if (v.Phase != Phase.Results) Map(v, lobby); float fy = lobby ? 176 : 206; for (int i = 0; i < feed.Count; i++) { var x = feed[i]; x.t -= dt; feed[i] = x; } feed.RemoveAll(x => x.t <= 0); while (feed.Count > 5) feed.RemoveAt(0);
        foreach (var x in feed) { float w = W(x.text, 19), fa = Math.Clamp(x.t * 3, 0, 1); Rect(sw - 44 - w - 14, fy + 4, 3, 17, Blend(x.c, fa)); Over(x.text, sw - 44, fy + 3, 19, Blend(Paper, fa), 2); fy = fy - 4; fy += 32; }
        if ((bigT -= dt) > 0) { float z = 92 * (1 + 1.3f * MathF.Exp(-11 * bigAge)); while (FatW(big, z) > sw * 0.8f) z -= 4; bool go = big == "GO!"; Big(big, sw / 2, sh * 0.24f, big.Length > 3 ? MathF.Min(50, z) : z * 0.8f, Paper, Accent, 1, 0, Math.Clamp(bigT * 5, 0, 1)); }
        if (v.Phase == Phase.Results && !paused)
        {
            var l = v.Cars.Where(x => x.On).OrderBy(x => x.Place).ToArray(); float rh = 42, w = 760, x0 = sw / 2 - w / 2, y = MathF.Max(190, sh / 2 - l.Length * (rh + 4) / 2 + 40); OverUi = true;
            Rect(0, 0, sw, sh, new(14, 15, 20, 200)); Big(l[0] == me ? "YOU WIN!" : "RESULTS", x0, y - 84, 78, Paper, l[0] == me ? Accent : Steel); Cap("Pos", x0 + 34, y - 24, Soft, 1, 15); Cap("Driver", x0 + 76, y - 24, Soft, 0, 15); Cap("Car", x0 + 330, y - 24, Soft, 0, 15); Cap("Wrecks", x0 + 560, y - 24, Soft, 1, 15); Cap("Time", x0 + w - 24, y - 24, Soft, 2, 15);
            foreach (var o in l) { bool mine = o == me; var tc = mine ? Ink : Paper; var dim = mine ? new Color(84, 88, 104, 255) : Soft; Rect(x0, y, w, rh, mine ? Paper : new(30, 32, 41, 240)); Rect(x0, y, 5, rh, Render.Colors[Array.IndexOf(v.Cars, o)]); Lean(o.Place.ToString(), x0 + 34, y + rh / 2, 21, tc, 1); T(o.Name.ToUpperInvariant(), x0 + 76, y + 10, 23, tc); T(CarKind.All[o.S.Kind].Name, x0 + 330, y + 12, 19, dim); T(o.Wrecks.ToString(), x0 + 560, y + 10, 22, tc, 1); T(o.FinishPlace > 0 ? Clock(o.FinishTime) : "--", x0 + w - 24, y + 10, 22, tc, 2); y += rh + 4; }
        }
        if (paused) Pause();
        else if (cursor != 0 && me != null) {   // Crosshair: four fine lines and a dot. It opens a little while shooting and turns accent coloured on a hit.
            var m = cursor == 2 || R.Looking ? new Vector2(GetScreenWidth(), GetScreenHeight()) / 2 : GetMousePosition(); m = new(MathF.Floor(m.X) + 0.5f, MathF.Floor(m.Y) + 0.5f); float gap = (5 + me.S.FireCd / 0.11f * 4) * U, len = 6 * U, t = MathF.Max(1, MathF.Round(1.6f * U)); byte al = me.S.Ammo > 0 ? (byte)255 : (byte)120;
            void L(Vector2 a, Vector2 b, Color c) { DrawLineEx(a, b, t + 2, new(0, 0, 0, c.A * 90 / 255)); DrawLineEx(a, b, t, c); } var w = new Color((byte)255, (byte)255, (byte)255, al);
            foreach (var q in new[] { new Vector2(1, 0), new(-1, 0), new(0, 1), new(0, -1) }) L(m + q * gap, m + q * (gap + len), w); DrawCircleV(m, 1.3f * U, w);
            if (R.HitMark < 0.18f) { float a = 1 - R.HitMark / 0.18f; foreach (var q in new[] { new Vector2(1, 1), new(-1, 1), new(1, -1), new(-1, -1) }) { var d = Vector2.Normalize(q); L(m + d * (gap + 3 * U), m + d * (gap + 9 * U), new(Accent.R, Accent.G, Accent.B, (byte)(255 * a))); } }
        }
    }

    /// <summary>Nitro won by ramming: the new part of the ring lights up white and the amount rises out of it.</summary>
    static void Fuel(float x, float y, float now)
    {
        float t = R.FuelAge; if (t > 1.3f) return; float a = Math.Clamp((1.3f - t) * 3, 0, 1), part = R.FuelAmount / 100; var o = new Vector2(x, y) * U; float hit = MathF.Exp(-6 * t);
        DrawRing(o, 27 * U, (39 + 5 * hit) * U, 150 + 240 * MathF.Max(0, now - part), 150 + 240 * now, 40, Blend(Paper, a * (0.35f + 0.65f * MathF.Exp(-2.5f * t)))); DrawRing(o, (38 + 46 * (1 - hit)) * U, (40 + 46 * (1 - hit)) * U, 0, 360, 60, Blend(Accent, hit)); float up = 12 * (1 - MathF.Exp(-7 * t));
        Over($"+{R.FuelAmount:0}%", x - 142, y - 24 - up, 26 + 8 * hit, Blend(Paper, a), 2); Over(fuelText, x - 142, y + 4 - up, 15, Blend(Accent, a), 2);
    }
    /// <summary>One quiet line above the speedometer that says where extra speed comes from right now.</summary>
    static void Perk(in Car c, float x, float y, float dt)
    {
        float grind = c.GrindBonus, draft = c.DraftBonus, flow = c.FlowBonus, best = MathF.Max(grind, MathF.Max(draft, flow)); bool on = best > 0.012f; if (on) perkName = best == grind ? "GRIND" : best == draft ? "SLIPSTREAM" : c.Drifting ? "DRIFT" : "MOMENTUM";
        perk += ((on ? 1 : 0) - perk) * (1 - MathF.Exp(-9 * dt)); perkWas += ((on ? c.Bonus : 0) - perkWas) * (1 - MathF.Exp(-9 * dt)); if (perk < 0.03f) return; float w = 148; Over(perkName, x - w / 2, y - 21, 17, Blend(Paper, perk)); Over($"+{perkWas * 100:0}%", x + w / 2, y - 21, 17, Blend(Accent, perk), 2); Rect(x - w / 2, y, w, 3, Blend(Night, 0.6f * perk)); Rect(x - w / 2, y, w * (1 - MathF.Exp(-perkWas * 2.2f)), 3, Blend(Accent, perk));
    }
    /// <summary>Balance on the rail: keep the mark in the middle.</summary>
    static void Balance(in Car c, float x, float y)
    {
        float a = MathF.Min(1, c.Grind * 4), w = 220; bool near = MathF.Abs(c.Bal) > 0.6f; Over($"{c.Grind:0.0}", x, y - 46, 30, Blend(Paper, a), 1); Rect(x - w / 2, y, w, 3, Blend(Paper, 0.35f * a)); Rect(x - 1, y - 5, 2, 13, Blend(Paper, 0.6f * a)); foreach (int s in new[] { -1, 1 }) Rect(x + s * w / 2 - 1, y - 5, 2, 13, Blend(Red, 0.8f * a)); DrawCircleV(new Vector2(x + Math.Clamp(c.Bal, -1, 1) * w / 2, y + 1.5f) * U, 7 * U, Blend(near ? Red : Accent, a)); var hot = Ui.Mix(Paper, Red, Math.Clamp((c.Heat - 0.4f) / 0.4f, 0, 1)); float blink = c.Heat > 0.75f ? 0.6f + 0.4f * MathF.Sin(Time * 24) : 1; Over("HEAT", x - w / 2 + 15, y + 17, 15, Blend(hot, a * blink)); Rect(x - w / 2 + 54, y + 24, w - 54, 5, Blend(Night, 0.6f * a)); Rect(x - w / 2 + 54, y + 24, (w - 54) * c.Heat, 5, Blend(hot, a * blink)); Key("A", x - w / 2 - 36, y - 10); Key("D", x + w / 2 + 12, y - 10);
    }
    static void Pause()
    {
        float sw = SW, sh = SH; OverUi = true; Rect(0, 0, sw, sh, new(14, 15, 20, 130)); Rect(0, 0, 476, sh, Panel); Big(S!.Link == null ? "PAUSED" : "MENU", 48, 118, 62, Paper, Steel); if (help) { Controls(); return; }
        int hit = TypeMenu("pause", ["RESUME", "CONTROLS", "FULLSCREEN", Audio.Volume > 0 ? $"SOUND {Audio.Volume * 100:0}%" : "SOUND OFF", Music.Volume > 0 ? $"MUSIC {Music.Volume * 100:0}%" : "MUSIC OFF", testing ? "BACK TO EDITOR" : "LEAVE GAME"], ref pauseSel, 48, 186, 21, 40); if (S is HostSession { Connected: > 0 }) T("You are the host: leaving ends it for everyone", 48, sh - 60, 17, Soft);
        if (hit == 0) paused = false; else if (hit == 1) help = true; else if (hit == 2) ToggleBorderlessWindowed(); else if (hit == 3) { Audio.Volume = Audio.Volume > 0.95f ? 0 : MathF.Min(1, MathF.Round(Audio.Volume * 5 + 1) / 5); SaveName(); } else if (hit == 4) { Music.Volume = Music.Volume > 0.95f ? 0 : MathF.Min(1, MathF.Round(Music.Volume * 5 + 1) / 5); SaveName(); } else if (hit == 5) Leave();
    }
    static void Lobby(View v)
    {
        // A page of its own in the style of the front page. Nobody sits in a car before the race starts.
        var h = S as HostSession; bool net = S!.Link != null, open = help; float sw = SW, sh = SH; if (open) Clicked = false; OverUi = true; Lean("BLURRED", 48, 44, 23, Paper);
        if (net)
        {
            int at = 0; foreach (var (c, i) in v.Cars.Select((c, i) => (c, i))) if (c.On)
            { bool mine = i == v.Me; float x = 48 + at / 4 * 194, y = 76 + at % 4 * 29; at++; var col = Render.Colors[i]; Rect(x, y + 5, 3, 16, col); T(c.Name.ToUpperInvariant(), x + 12, y + 4, 18, mine ? Paper : new(198, 203, 218, 255)); T(mine ? "YOU" : c.Bot ? "BOT" : c.Ping > 0 ? c.Ping + " MS" : "", x + 158, y + 6, 15, mine ? Paper : Soft, 2); }
            if (h != null)
            {
                var inv = h.Invite; float bx = sw - 48 - 230; if (Button(inv == null ? "Making code..." : "Copy invite code", bx, 24, 230, 42, inv != null)) { SetClipboardText(inv!.Value.ToString()); Note("Invite code copied, send it to your friends"); }
                if (Button(h.Punching ? "Reaching out..." : "Paste reply code", bx - 240, 24, 230, 42)) { var c = Code.Parse(GetClipboardText_()); Note(c is { } ok && h.AcceptReply(ok) ? "Connecting to your friend" : "No valid reply code for this game in your clipboard"); }
                T(h.Link!.StunDone && h.Link.Public == null ? "No internet address found: home network only" : h.Link.StrictNat ? "Your router is strict. If joining fails, let a friend host." : "You only need a reply code if a friend can't connect", sw - 48, 74, 16, h.Link.StrictNat ? Paper : Soft, 2);
            }
        }
        Garage();
        const float gap = 10, th = 108; float ty = sh - 184, all = sw - 96 - gap * (h != null ? 5 : 4), mw = all * (h != null ? 0.29f : 0.35f), nw = all * 0.09f, tx = 48; int ti = Math.Max(0, tracks.FindIndex(t => t.Name == Track.Cur.Def.Name)), bots = h?.W.All.Count(r => r.Bot) ?? 0;
        void Pick(int d) { chosen = tracks[((ti + d) % tracks.Count + tracks.Count) % tracks.Count]; h!.W.SetTrack(chosen); }
        Choice("Map", Track.Cur.Def.Name.ToUpperInvariant(), tx, ty, mw, th, h == null ? null : Pick); MiniTrack(tx + mw - 192, ty + 16, 94, 76, Paper); MapTag(Track.Cur.Def.Name, tx + 18, ty + 13); tx += mw + gap;
        if (h != null) { Choice("Bots", bots.ToString(), tx, ty, nw, th, d => h.W.SetBots(bots + d), "-", "+"); tx += nw + gap; float bw = all * 0.14f; Choice("Bot level", h.W.Bots.Name, tx, ty, bw, th, d => level = h.W.Level = Math.Clamp(h.W.Level + d, 0, World.Levels.Length - 1)); tx += bw + gap; Choice("Laps", h.W.Laps.ToString(), tx, ty, nw, th, d => h.W.Laps = Math.Clamp(h.W.Laps + d, 1, 9), "-", "+"); tx += nw + gap; }
        float pw = all * 0.16f; Choice("Speed", World.Paces[v.Pace].name, tx, ty, pw, th, h == null ? null : d => pace = h.W.Pace = Math.Clamp(h.W.Pace + d, 0, World.Paces.Length - 1)); tx += pw + gap;
        float lw = sw - 48 - tx; if (h == null) { Card(tx, ty, lw, th, Steel); Cap("Ready", tx + 18, ty + th - 64, Soft, 0, 17); Lean("WAITING FOR THE HOST", tx + 18, ty + th - 29, 23, Paper); }
        bool go = h != null && Button("Start race", tx, ty, lw, th, true, 1), leave = false; float fx = 48;
        bool Foot(string k, string s) { float kw = KeyW(k), fw = kw + W(s, 18) + 30, fy = sh - 56; bool o = Zone(fx, fy, fw, 34); Key(k, fx, fy + 6); T(s, fx + kw + 9, fy + 8, 18, o ? Accent : Paper); fx += fw + 8; return o && Clicked; }
        if (h != null) go |= Foot("ENTER", "START RACE"); if (Foot("ESC", "BACK")) leave = true; if (Foot("F1", "CONTROLS") || IsKeyPressed(KeyboardKey.F1)) help = true;
        if (open) { Clicked = IsMouseButtonPressed(MouseButton.Left); Controls(); return; } if (paused) return; if (leave) { if (S is HostSession { Connected: > 0 } or ClientSession) paused = true; else Demo(); return; } if (h != null && (go || IsKeyPressed(KeyboardKey.Enter))) h.W.StartRace();
    }
    static readonly float[] itemIn = new float[12], itemX = new float[12], itemPop = new float[12]; static readonly int[] itemHad = new int[12];
    /// <summary>What you carry: white signs on an even grid, the key below. A number only if there is more than one, a fine line for what runs out with time.</summary>
    static float Items(in Car c, float left, float dt)
    {
        const float pitch = 58; int ammo = c.Ammo > 0 || c.Kind != CarKind.Agent ? c.Ammo : Math.Max(1, (int)c.Mag), full = c.Ammo > 0 || c.Kind != CarKind.Agent ? 60 : (int)Drive.MagSize, slot = 0;
        foreach (var (it, n, key, time) in new[] { (Item.Turret, ammo, "LMB", ammo / (float)full), (Item.Rockets, (int)c.Rockets, "Q", -1f), (Item.Mines, (int)c.Mines, "E", -1f), (Item.Shield, (int)c.Shields, "R", -1f), (Item.Spikes, (int)c.Strips, "T", -1f), (Item.Oil, (int)c.Oils, "X", -1f), (Item.Wave, (int)c.Waves, "B", -1f), (Item.Big, c.Big > 0 ? 1 : 0, "", c.Big / Drive.BigTime), (Item.Metal, c.Metal > 0 ? 1 : 0, "", c.Metal / Drive.MetalTime), (Item.Blades, c.Blades > 0 ? 1 : 0, "", c.Blades / Drive.BladeTime) })
        {
            int i = (int)it; bool has = n > 0; float want = slot * pitch; if (has) { if (itemIn[i] < 0.03f) itemX[i] = want; if (it != Item.Turret ? n > itemHad[i] : itemHad[i] == 0) itemPop[i] = 1; slot++; } itemHad[i] = n; itemPop[i] *= MathF.Exp(-9 * dt);
            itemIn[i] += ((has ? 1 : 0) - itemIn[i]) * (1 - MathF.Exp(-14 * dt)); if (has) itemX[i] += (want - itemX[i]) * (1 - MathF.Exp(-14 * dt)); float a = itemIn[i]; if (a < 0.03f) continue;
            float x = left + itemX[i] + 24, y = 44, s = 46 * (0.85f + 0.15f * a + 0.20f * itemPop[i]); Glass(x, y, s, Ui.Mix(Render.Glass(it), Paper, itemPop[i] * 0.7f), a); Icon(it, x, y - (time >= 0 ? 2 : 0), s * 0.70f, a); if (has && n > 1 && it != Item.Turret) { DrawCircleV(new Vector2(x + 19, y - 18) * U, 9.5f * U, Blend(Night, a)); T(n.ToString(), x + 19, y - 27, 17, Blend(Paper, a), 1); }
            if (key != "") Over(key, x, y + 28, 15, Blend(new(198, 205, 220, 255), a), 1); if (time >= 0) { Rect(x - 14, y + 15, 28, 2, Blend(Paper, 0.28f * a)); Rect(x - 14, y + 15, 28 * Math.Clamp(time, 0, 1), 2, Blend(time < 0.2f ? Red : Paper, a)); }
        }
        return left + slot * pitch;
    }
    static Vector2[] mapLine = []; static uint mapHash;
    static void Map(View v, bool top)
    {
        // One smooth line: what you have driven of this lap is white, the rest grey. Everybody sits exactly on it.
        const int N = 180; int n = Track.Count;
        if (mapLine.Length != N || mapHash != Track.Cur.Hash)
        {
            mapHash = Track.Cur.Hash; mapLine = Enumerable.Range(0, N).Select(i => { float f = i * n / (float)N; int a = (int)f; return Vector2.Lerp(Track.P[a % n], Track.P[(a + 1) % n], f - a); }).ToArray();
            for (int pass = 0; pass < 3; pass++) { var q = mapLine; mapLine = Enumerable.Range(0, N).Select(i => q[i] * 0.5f + (q[(i + 1) % N] + q[(i + N - 1) % N]) * 0.25f).ToArray(); }
        }
        var (lo, hi) = (Track.Cur.Min, Track.Cur.Max); var s = hi - lo; float k = MathF.Min(164 / s.X, 112 / s.Y), w = s.X * k, h = s.Y * k; Vector2 o = top ? new(SW - 44 - w / 2, 36 + 66) : new(44 + w / 2, SH - 44 - h / 2); Vector2 M(Vector2 p) => (o + (p - (lo + hi) / 2) * k) * U;
        Vector2 At(float f) { f = (f % 1 + 1) % 1 * N; int a = (int)f; return M(Vector2.Lerp(mapLine[a % N], mapLine[(a + 1) % N], f - a)); } Vector2 Side(float f) { var d = Vector2.Normalize(At(f + 1.5f / N) - At(f - 1.5f / N)); return new(-d.Y, d.X); }
        void Ribbon(float from, float to, float half, float soft, Color c)
        {   // drawn in one piece with soft edges, so there are no joints
            int m = Math.Max(1, (int)((to - from) * N * 2)); Rlgl.Begin(DrawMode.Quads); for (int i = 0; i < m; i++) { Rlgl.CheckRenderBatchLimit(12); float f0 = from + (to - from) * i / m, f1 = from + (to - from) * (i + 1) / m; Vector2 a = At(f0), b = At(f1), u = Side(f0), q = Side(f1); void Strip(float x, float y, byte ax, byte ay) { void P(Vector2 z, byte al) { Rlgl.Color4ub(c.R, c.G, c.B, al); Rlgl.Vertex2f(z.X, z.Y); } P(a + u * x * U, ax); P(a + u * y * U, ay); P(b + q * y * U, ay); P(b + q * x * U, ax); } Strip(-half - soft, -half, 0, c.A); Strip(-half, half, c.A, c.A); Strip(half, half + soft, c.A, 0); } Rlgl.End();
        }
        Rlgl.DrawRenderBatchActive(); Rlgl.DisableBackfaceCulling(); Rlgl.SetTexture(0); float done = v.Mine is { } mm && !top ? Math.Clamp(mm.Progress < 0 ? 0 : mm.Progress / Track.Length % 1, 0, 1) : 1;
        Ribbon(0, 1, 1.2f, 5, new(8, 9, 13, 90)); Ribbon(0, 1, 0.9f, 0.7f, new(140, 147, 166, 255)); if (done > 0.004f) Ribbon(0, done, 1.1f, 0.7f, Paper); Rlgl.DrawRenderBatchActive(); Rlgl.EnableBackfaceCulling();
        var z0 = At(0); var n0 = Side(0); DrawLineEx(z0 - n0 * 5 * U, z0 + n0 * 5 * U, 2 * U, Paper);
        for (int i = 0; i < World.Max; i++) if (i != v.Me && v.Cars[i] is { On: true } c && c.S.Alive) { var p = At(Track.Nearest(c.Pos) / (float)n); DrawCircleV(p, 4.6f * U, Night); DrawCircleV(p, 3.4f * U, Render.Colors[i]); }
        if (v.Mine is { S.Alive: true } me) { var p = At(Track.Nearest(me.Pos) / (float)n); DrawCircleV(p, 7.2f * U, Night); DrawCircleV(p, 5.6f * U, Paper); DrawCircleV(p, 3.6f * U, Accent); }
    }
}
