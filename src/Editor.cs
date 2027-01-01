using System.Numerics;
using Raylib_cs;
using static Raylib_cs.Raylib;
using static Blurred.Ui;
namespace Blurred;

/// <summary>Map editing operations, separate from the screen so they can be tested.</summary>
public sealed class EditModel(TrackDef d)
{
    public TrackDef Def = d.Fix(); public bool Dirty; readonly Stack<TrackDef> undo = new(); Baked? baked;
    public Baked B => baked ??= new Baked(Def);
    public void Mark() { undo.Push(Def.Clone()); Dirty = true; baked = null; }
    public void Touch() => baked = null;
    public void Undo() { if (undo.Count > 0) { Def = undo.Pop(); baked = null; } }
    public static Vector2 Keep(Vector2 p) => Vector2.Clamp(p, new(-TrackDef.Bound), new(TrackDef.Bound));
    public int Insert(Vector2 p)
    {
        if (Def.Points.Count >= TrackDef.MaxPoints) return -1; int at = 0; float best = 1e9f, h = 0;
        for (int i = 0; i < Def.Points.Count; i++) for (int k = 1; k < 20; k++) { var q = Baked.Curve(Def.Points, Def, i, k / 20f); float d = Vector2.DistanceSquared(new(q.X, q.Z), p); if (d < best) { best = d; at = i; h = q.Y; } }
        Mark(); Def.Points.Insert(at + 1, Keep(p)); Def.Heights.Insert(at + 1, Math.Clamp(h, Def.Lowest, TrackDef.MaxHeight)); Def.Walls.Insert(at + 1, Def.Walls[at]); return at + 1;
    }
    public bool Remove(int i) { if (Def.Points.Count <= 4) return false; Mark(); Def.Points.RemoveAt(i); Def.Heights.RemoveAt(i); Def.Walls.RemoveAt(i); return true; }
    public void StartAt(int i) { Mark(); Def.Points = [.. Def.Points.Skip(i), .. Def.Points.Take(i)]; Def.Heights = [.. Def.Heights.Skip(i), .. Def.Heights.Take(i)]; Def.Walls = [.. Def.Walls.Skip(i), .. Def.Walls.Take(i)]; }
    public void Reverse() { Mark(); Def.Points.Reverse(1, Def.Points.Count - 1); Def.Heights.Reverse(1, Def.Heights.Count - 1); Def.Walls.Reverse(); for (int i = 0; i < Def.Walls.Count; i++) Def.Walls[i] = (byte)((Def.Walls[i] & 1) << 1 | Def.Walls[i] >> 1 & 1 | Def.Walls[i] & 252); }
    /// <summary>Walls along the road from this point to the next: none, left, right, both, then the same curling over to a ceiling.</summary>
    public void NextWall(int i) { Mark(); byte[] all = [0, 1, 2, 3, 9, 10, 5, 6, 7]; Def.Walls[i] = (byte)(all[(Math.Max(0, Array.IndexOf(all, (byte)(Def.Walls[i] & 15))) + 1) % all.Length] | Def.Walls[i] & 240); }
    public void Raise(int i, float h) { Def.Heights[i] = Math.Clamp(h, Def.Lowest, TrackDef.MaxHeight); baked = null; }
    public string? ToggleRow(Vector2 p)
    {
        var spot = B.P[B.Nearest(p)]; var rows = B.RowSpots.ToList(); int near = rows.FindIndex(r => Vector2.Distance(r, spot) < 14);
        if (near < 0 && rows.Count >= TrackDef.MaxRows) return "10 item rows is the maximum"; if (near >= 0 && rows.Count == 1) return "Keep at least one item row";
        Mark(); if (near >= 0) rows.RemoveAt(near); else rows.Add(spot); Def.Rows = rows; return null;
    }
    public int Place(Prop p) { if (Def.Props.Count >= TrackDef.MaxProps) return -1; Mark(); p.Pos = Keep(p.Pos); Def.Props.Add(p); return Def.Props.Count - 1; }
    public void Change(int i, Func<Prop, Prop> f) { var p = f(Def.Props[i]); p.Pos = Keep(p.Pos); p.Yaw = Track.Wrap(p.Yaw); p.Scale = Math.Clamp(p.Scale, 0.5f, 3); Def.Props[i] = p; baked = null; }
    public void Delete(int i) { Mark(); Def.Props.RemoveAt(i); }
}

/// <summary>The map maker. It works inside the real game world: what you see is what you race on.</summary>
static partial class Program
{
    enum What { None, Point, Prop, Row } enum Drag { None, Move, Lift, Orbit, Pan }
    const int RowBrush = 100; static readonly View eView = new();
    static EditModel E = new(TrackDef.Default()); static Vector3 eAt; static float eYaw = -1.57f, ePitch = 0.95f, eDist = 260, eBrushYaw, eBrushScale = 1, eSync, eMoved; static int eTab, eSel = -1, eBrush = -1; static What eWhat; static Drag eDrag;
    static bool eName, eOpen, eMarked; static Vector2 eGrab; static string eOld = "", eAsk = ""; static List<TrackDef> eList = [];

    static void FitView() { var b = E.B; var c = (b.Min + b.Max) / 2; var s = b.Max - b.Min; eAt = new(c.X, 0, c.Y); eYaw = -MathF.PI / 2; ePitch = 0.95f; eDist = Math.Clamp(MathF.Max(s.X * 0.85f, s.Y * 1.15f) + 40, 90, 900); }
    static void OpenEdit(TrackDef d)
    {
        E = new EditModel(d.Clone()); eOld = Store.BuiltIn(d.Name) ? "" : d.Name; if (Store.BuiltIn(d.Name)) E.Def.Name = d.Name == "Oval" ? "My map" : d.Name + " 2"; eSel = eBrush = -1; eWhat = What.None; eDrag = Drag.None; eAsk = ""; FitView();
    }
    static Vector2? Spot(Vector3 p) => Vector3.Dot(p - R.Cam.Position, R.Cam.Target - R.Cam.Position) <= 0.5f ? null : GetWorldToScreen(p, R.Cam);
    static Vector3 High(Vector2 p, float y = 0) => new(p.X, Track.Height(p) + y, p.Y);
    /// <summary>Where the mouse points on the land. Follows the ray until it dips below the surface.</summary>
    static Vector2? Ground(Ray ray)
    {
        float t = 0, last = 0; if (Track.Cur.Flat) { if (ray.Direction.Y > -0.01f) return null; t = -ray.Position.Y / ray.Direction.Y; var q = ray.Position + ray.Direction * t; return t > 1500 ? null : new(q.X, q.Z); }
        for (int k = 0; k < 300 && t < 1500; k++) { var q = ray.Position + ray.Direction * t; float gap = q.Y - Track.Height(new(q.X, q.Z)); if (gap < 0.05f) { for (int z = 0; z < 8; z++) { float m = (last + t) / 2; q = ray.Position + ray.Direction * m; if (q.Y < Track.Height(new(q.X, q.Z))) t = m; else last = m; } return new(q.X, q.Z); } last = t; t += MathF.Max(0.5f, gap * 0.6f); } return null;
    }
    /// <summary>Camera and world for this frame, before anything is drawn.</summary>
    static void EditFrame(float dt)
    {
        bool typing = eName || eOpen; var flat = new Vector3(MathF.Cos(eYaw), 0, MathF.Sin(eYaw)); var side = new Vector3(-flat.Z, 0, flat.X); var d = GetMouseDelta();
        if (!typing && !IsKeyDown(KeyboardKey.LeftControl)) { float sp = eDist * 0.9f * dt; eAt += flat * sp * (Ax(KeyboardKey.W, KeyboardKey.Up) - Ax(KeyboardKey.S, KeyboardKey.Down)) + side * sp * (Ax(KeyboardKey.D, KeyboardKey.Right) - Ax(KeyboardKey.A, KeyboardKey.Left)); }
        if (eDrag == Drag.Orbit) { eYaw = Track.Wrap(eYaw + d.X * 0.005f); ePitch = Math.Clamp(ePitch + d.Y * 0.005f, 0.12f, 1.5f); } if (eDrag == Drag.Pan) { float k = eDist * 1.1f / GetScreenHeight(); eAt += side * -d.X * k + flat * d.Y * k / MathF.Max(0.4f, MathF.Sin(ePitch)); }
        float w = GetMouseWheelMove(); if (w != 0 && !typing && Mouse.X > 320) eDist = Math.Clamp(eDist * MathF.Pow(0.87f, w), 18, 1000);
        eAt = Vector3.Clamp(eAt, new(-TrackDef.Bound, 0, -TrackDef.Bound), new(TrackDef.Bound, TrackDef.MaxHeight + 20, TrackDef.Bound)); eAt.Y += (Track.Height(new(eAt.X, eAt.Z)) - eAt.Y) * (1 - MathF.Exp(-8 * dt));
        eSync -= dt; if (E.B.Hash != Track.Cur.Hash && (eSync <= 0 || eDrag == Drag.None)) { Track.Load(E.Def); eSync = 0.04f; Array.Fill(eView.PadOn, true); }
        Render.Rough = (eDrag is Drag.Move or Drag.Lift) && eMarked && eWhat == What.Point; R.Cam.FovY = 50; R.Cam.Target = eAt; R.Cam.Position = eAt + new Vector3(-flat.X * MathF.Cos(ePitch), MathF.Sin(ePitch), -flat.Z * MathF.Cos(ePitch)) * eDist; R.Cam.Position.Y = MathF.Max(R.Cam.Position.Y, Track.Height(new(R.Cam.Position.X, R.Cam.Position.Z)) + 2); R.ViewSize = Math.Clamp(eDist * 0.95f, 72, 420); R.Picked = eWhat == What.Prop ? eSel : -1;
    }
    static void Pick(What w, int i) { eWhat = i < 0 ? What.None : w; eSel = i; if (i < 0 && eDrag is Drag.Move or Drag.Lift) eDrag = Drag.None; }
    static void EditDelete()
    {
        if (eSel < 0) return; if (eWhat == What.Point) { if (!E.Remove(eSel)) Note("A road needs at least 4 points"); } else if (eWhat == What.Prop) E.Delete(eSel); else if (eWhat == What.Row && E.ToggleRow(E.B.RowSpots[eSel]) is { } m) Note(m); Pick(What.None, -1);
    }

    static void EditorUi()
    {
        var b = E.B; var mp = GetMousePosition(); bool panel = Mouse.X < 320 || eOpen; var ray = GetScreenToWorldRay(mp, R.Cam); var wp = panel ? null : Ground(ray); bool keys = !eName && !eOpen, ctrl = IsKeyDown(KeyboardKey.LeftControl) || IsKeyDown(KeyboardKey.RightControl), test = testing; var pts = E.Def.Points;
        if (eSel >= (eWhat == What.Point ? pts.Count : eWhat == What.Prop ? E.Def.Props.Count : b.RowSpots.Count)) Pick(What.None, -1);

        // What is under the mouse?
        What hw = What.None; int hi = -1; bool hl = false; float best = 18 * U; void Try(What w, int i, Vector3 p) { if (Spot(p) is { } s && Vector2.Distance(s, mp) is var d && d < best) { best = d; hw = w; hi = i; } }
        Vector3 Top(int i) => new(pts[i].X, E.Def.Height(i) + 1, pts[i].Y); Vector2? lift = eTab == 0 && eWhat == What.Point && eSel >= 0 && Spot(Top(eSel)) is { } ls ? ls - new Vector2(0, 54 * U) : null;
        if (!panel && eBrush < 0) { if (eTab == 0) for (int i = 0; i < pts.Count; i++) Try(What.Point, i, Top(i)); if (eTab == 1) { for (int i = 0; i < E.Def.Props.Count; i++) { best = MathF.Max(best, 24 * U); Try(What.Prop, i, High(E.Def.Props[i].Pos, 1.2f)); } for (int i = 0; i < b.RowSpots.Count; i++) Try(What.Row, i, High(b.P[b.Nearest(b.RowSpots[i])], 1.5f)); } }
        if (lift is { } l0 && !panel && Vector2.Distance(l0, mp) < 20 * U) { hl = true; hw = What.None; hi = -1; }
        int near = wp is { } w0 ? b.Nearest(w0) : 0; bool onRoad = wp is { } w1 && Vector2.Distance(b.P[near], w1) < E.Def.Half + 1;

        // Brush: place objects.
        R.Ghost = null;
        if (eBrush >= 0 && wp is { } gp)
        {
            if (keys) { if (IsKeyPressed(KeyboardKey.Q)) eBrushYaw -= MathF.PI / 12; if (IsKeyPressed(KeyboardKey.E)) eBrushYaw += MathF.PI / 12; }
            if (eBrush == RowBrush) { if (Spot(High(b.P[near], 1.5f)) is { } s) { DrawCircleV(s, 16 * U, new(104, 208, 255, 130)); Lean("?", s.X / U, s.Y / U, 22, Paper, 1); } if (Clicked) { if (b.RowSpots.Any(r => Vector2.Distance(r, b.P[near]) < 14)) Note("There is already an item row here"); else if (E.ToggleRow(b.P[near]) is { } m) Note(m); } }
            else { var g = new Prop { Kind = (PropKind)eBrush, Pos = gp, Scale = eBrushScale, Yaw = eBrushYaw + (onRoad ? MathF.Atan2(b.T[near].Y, b.T[near].X) : 0) }; R.Ghost = g; if (Clicked && E.Place(g) < 0) Note("80 objects is the maximum"); }
        }
        else if (Clicked && !panel)
        {
            eMarked = false; eMoved = 0;
            if (hl) { eDrag = Drag.Lift; } else if (hi >= 0) { Pick(hw, hi); eDrag = hw == What.Row ? Drag.None : Drag.Move; eGrab = wp is { } g ? (hw == What.Point ? pts[hi] : E.Def.Props[hi].Pos) - g : default; }
            else if (eTab == 0 && onRoad) { int k = E.Insert(wp!.Value); if (k >= 0) { Pick(What.Point, k); eDrag = Drag.Move; eMarked = true; eGrab = default; } else Note("64 points is the maximum"); } else { Pick(What.None, -1); eDrag = Drag.Pan; }
        }
        if (!panel && eDrag == Drag.None) { if (IsMouseButtonPressed(MouseButton.Right)) { eDrag = Drag.Orbit; eMoved = 0; } if (IsMouseButtonPressed(MouseButton.Middle)) eDrag = Drag.Pan; }
        if (eDrag != Drag.None)
        {
            var md = GetMouseDelta(); eMoved += md.Length(); if (eDrag is Drag.Move or Drag.Lift && eMoved > 3 && eSel >= 0) { if (!eMarked) { E.Mark(); eMarked = true; } }
            if (eDrag == Drag.Move && eMarked && wp is { } q && md != default) { if (eWhat == What.Point) { pts = E.Def.Points; pts[eSel] = EditModel.Keep(q + eGrab); E.Touch(); } else if (eWhat == What.Prop) E.Change(eSel, p => p with { Pos = q + eGrab }); }
            if (eDrag == Drag.Lift && eMarked && md.Y != 0) E.Raise(eSel, E.Def.Height(eSel) - md.Y * eDist * 0.0011f);
            if (!IsMouseButtonDown(MouseButton.Left) && !IsMouseButtonDown(MouseButton.Right) && !IsMouseButtonDown(MouseButton.Middle)) { if (eDrag == Drag.Orbit && eMoved < 4) { if (eBrush >= 0) eBrush = -1; else Pick(What.None, -1); } eDrag = Drag.None; }
        }
        if (keys)
        {
            if (IsKeyPressed(KeyboardKey.Delete) ) EditDelete(); if (ctrl && IsKeyPressed(KeyboardKey.Z)) { E.Undo(); Pick(What.None, -1); } if (ctrl && IsKeyPressed(KeyboardKey.S)) SaveTrack();
            if (eWhat == What.Prop && eBrush < 0) foreach (var (k, s) in new[] { (KeyboardKey.Q, -1), (KeyboardKey.E, 1) }) if (IsKeyPressed(k)) { E.Mark(); E.Change(eSel, p => p with { Yaw = p.Yaw + s * MathF.PI / 12 }); }
        }

        // Handles over the world.
        pts = E.Def.Points; b = E.B;
        if (eTab == 0)
        {
            if (!panel && hi < 0 && !hl && onRoad && eDrag == Drag.None && Spot(new(b.P[near].X, b.H[near] + 0.3f, b.P[near].Y)) is { } ps) { DrawCircleV(ps, 10 * U, new(255, 255, 255, 110)); T("+", ps.X / U, ps.Y / U - 11, 22, Ink, 1); }
            for (int i = 0; i < pts.Count; i++) if (Spot(new(pts[i].X, E.Def.Height(i) + 1, pts[i].Y)) is { } p)
            {
                bool on = eWhat == What.Point && i == eSel, hv = hw == What.Point && hi == i; if (Spot(new(pts[i].X, 0, pts[i].Y)) is { } foot && E.Def.Height(i) > 0.5f) DrawLineEx(p, foot, 2 * U, new(255, 255, 255, 120)); float r = (on || hv ? 11 : 8) * U; DrawCircleV(p, r + 3 * U, Ink); DrawCircleV(p, r, on ? Accent : Paper); if (i == 0) { Skew(p.X / U - 34, p.Y / U - 40, 68, 22, Ink); T("START", p.X / U, p.Y / U - 36, 15, Paper, 1); }
                if (on) { var t = p - new Vector2(0, 54 * U); DrawLineEx(p - new Vector2(0, 12 * U), t, 3 * U, Accent); DrawCircleV(t, 15 * U, Ink); DrawCircleV(t, 12 * U, hl || eDrag == Drag.Lift ? Paper : Accent); DrawTriangle(t + new Vector2(0, -8) * U, t + new Vector2(-5, -2) * U, t + new Vector2(5, -2) * U, Ink); DrawTriangle(t + new Vector2(0, 8) * U, t + new Vector2(5, 2) * U, t + new Vector2(-5, 2) * U, Ink); T($"{E.Def.Height(i):0.0} m", t.X / U + 22, t.Y / U - 9, 18, Paper); }
            }
        }
        if (eTab == 1)
        {
            for (int i = 0; i < E.Def.Props.Count; i++) { bool on = eWhat == What.Prop && i == eSel, hv = hw == What.Prop && hi == i; if (Spot(High(E.Def.Props[i].Pos, 1.2f)) is { } p) { DrawCircleV(p, (on || hv ? 8 : 4) * U, Ink); DrawCircleV(p, (on || hv ? 6 : 2.5f) * U, on ? Accent : Paper); if (on || hv) T(Props.Names[(int)E.Def.Props[i].Kind], p.X / U + 14, p.Y / U - 9, 17, Paper); } }
            for (int i = 0; i < b.RowSpots.Count; i++) if (Spot(High(b.P[b.Nearest(b.RowSpots[i])], 1.5f)) is { } p) { bool on = eWhat == What.Row && i == eSel, hv = hw == What.Row && hi == i; DrawCircleV(p, (on || hv ? 15 : 11) * U, Ink); DrawCircleV(p, (on || hv ? 13 : 9) * U, on ? Accent : Paper); Lean("?", p.X / U, p.Y / U, 14, Ink, 1); }
        }
        EditPanel(b, pts);
    }

    static void EditPanel(Baked b, List<Vector2> pts)
    {
        const float x = 28, w = 262, h2 = 126; Rect(0, 0, 318, SH, Panel); Rect(318, 0, 2, SH, Slate); OverUi |= Mouse.X < 320 || eOpen; Lean("MAP MAKER", x, 36, 26, Paper);
        string nm = E.Def.Name; TextField(ref nm, ref eName, x, 60, w, c => char.IsAsciiLetterOrDigit(c) || c is ' ' or '-' or '_'); if (nm != E.Def.Name) { E.Def.Name = nm; E.Dirty = true; eAsk = ""; E.Touch(); }
        for (int i = 0; i < 3; i++) { float tx = x + i * 89; bool on = i == eTab, ov = Over(tx, 116, 84, 32); Skew(tx, 116, 84, 32, on ? Paper : ov ? Slate : new(28, 30, 38, 255)); T(new[] { "ROAD", "OBJECTS", "WORLD" }[i], tx + 42, 123, 18, on ? Ink : Paper, 1); if (ov && Clicked) { eTab = i; eBrush = -1; Pick(What.None, -1); } }
        float y = 166; void Stepper(string s, string v, Action<int> f) { T(s, x, y + 7, 18, Soft); T(v, x + 128, y + 7, 18, Paper, 1); if (Button("-", x + 166, y, 44, 32)) f(-1); if (Button("+", x + 218, y, 44, 32)) f(1); y += 37; } void Line(string s, Color c) { T(s, x, y, 16, c); y += 21; }
        if (eTab == 0)
        {
            Stepper("Width", $"{E.Def.Half * 2:0} m", d => { E.Mark(); E.Def.Half = Math.Clamp(E.Def.Half + d, 6, 14); });
            if (eWhat == What.Point && eSel >= 0)
            {
                Stepper("Height", $"{E.Def.Height(eSel):0.0} m", d => { E.Mark(); E.Raise(eSel, E.Def.Height(eSel) + d); }); if (Button("Wall: " + new[] { "none", "left", "right", "both", "none", "round left, jump", "round right, jump", "round both, jump", "none", "high left", "high right", "high both", "none", "round left, jump", "round right, jump", "round both, jump" }[E.Def.Walls[eSel] & 15], x, y, w, 34)) E.NextWall(eSel); y += 41; if (E.Def.Theme == 4) { if (Button("Inside a mall: " + ((E.Def.Walls[eSel] & 16) != 0 ? "yes" : "no"), x, y, w, 34)) { E.Mark(); E.Def.Walls[eSel] ^= 16; E.Touch(); } y += 41; } if (Button("Round tunnel: " + ((E.Def.Walls[eSel] & 32) != 0 ? "yes" : "no"), x, y, w, 34)) { E.Mark(); E.Def.Walls[eSel] ^= 32; E.Touch(); } y += 41; if (E.Def.Theme != 4) { int wb = E.Def.Walls[eSel]; if (Button("Ice: " + ((wb & 128) != 0 ? "yes" : "no"), x, y, h2, 34)) { E.Mark(); E.Def.Walls[eSel] ^= 128; E.Touch(); } if (Button("Broken: " + ((wb & 64) != 0 ? "yes" : "no"), x + 136, y, h2, 34, (wb & 3) is 1 or 2 && (wb & 32) == 0)) { E.Mark(); E.Def.Walls[eSel] ^= 64; E.Touch(); } y += 41; } if (Button("Start here", x, y, h2, 34, eSel > 0)) { E.StartAt(eSel); eSel = 0; } if (Button("Delete", x + 136, y, h2, 34, true, 2)) EditDelete(); y += 44;
            }
            if (Button("Reverse", x, y, h2, 34)) { E.Reverse(); Pick(What.None, -1); } if (Button("Flatten all", x + 136, y, h2, 34)) { E.Mark(); for (int i = 0; i < E.Def.Heights.Count; i++) E.Raise(i, 0); } y += 48;
            if (eWhat != What.Point) { Line("Click the road to add a point", Soft); Line("Drag a point to move it", Soft); Line("Drag its arrow for hills", Soft); }
        }
        else if (eTab == 1)
        {
            void Tile(string s, int k, int i) { float tx = x + i % 2 * 134, ty = y + i / 2 * 31; bool on = eBrush == k, ov = Over(tx, ty, 128, 28); Skew(tx, ty, 128, 28, on ? Accent : ov ? Slate : new(32, 35, 44, 255), 0.12f); T(s, tx + 14, ty + 6, 16, on ? Ink : Paper); if (ov && Clicked) { eBrush = on ? -1 : k; eBrushYaw = 0; eBrushScale = 1; Pick(What.None, -1); } }
            Tile("Item boxes", RowBrush, 0); for (int i = 0; i < Props.Count; i++) Tile(Props.Names[i], i, i + 1); y += 6 * 31 + 6;
            if (eBrush is >= 0 and < RowBrush) Stepper("Size", $"{eBrushScale:0.00}", d => eBrushScale = Math.Clamp(eBrushScale + d * 0.25f, 0.5f, 3));
            if (eWhat == What.Prop && eSel >= 0)
            {
                Stepper("Size", $"{E.Def.Props[eSel].Scale:0.00}", d => { E.Mark(); E.Change(eSel, p => p with { Scale = p.Scale + d * 0.25f }); }); Stepper("Turn", "", d => { E.Mark(); E.Change(eSel, p => p with { Yaw = p.Yaw + d * MathF.PI / 12 }); });
                if (Button("Copy", x, y, h2, 32)) { var p = E.Def.Props[eSel]; eBrush = (int)p.Kind; eBrushScale = p.Scale; eBrushYaw = 0; Pick(What.None, -1); } if (Button("Delete", x + 136, y, h2, 32, true, 2)) EditDelete(); y += 40;
            }
            else if (eWhat == What.Row) { if (Button("Delete", x, y, h2, 32, true, 2)) EditDelete(); y += 40; }
            if (eWhat == What.None) Line(eBrush >= 0 ? "Click to place, right click to stop" : $"{E.Def.Props.Count} of {TrackDef.MaxProps} objects", Soft); if (eWhat == What.None) Line("Q and E turn, Delete removes", Soft);
        }
        else
        {
            T("Look", x, y, 17, Soft); y += 26; string[] n = ["Dusk", "Frost", "Day", "Neon", "City"]; Color[] c = [new(236, 150, 120, 255), new(176, 222, 250, 255), new(120, 190, 110, 255), new(150, 96, 235, 255), new(96, 168, 190, 255)];
            for (int i = 0; i < 5; i++) { float tx = x + i % 2 * 134, ty = y + i / 2 * 50; bool on = E.Def.Theme == i, ov = Over(tx, ty, 128, 44); Skew(tx, ty, 128, 44, on ? Paper : ov ? Slate : new(28, 30, 38, 255), 0.12f); Skew(tx + 12, ty + 12, 20, 20, c[i], 0.12f); T(n[i], tx + 44, ty + 12, 19, on ? Ink : Paper); if (ov && Clicked && !on) { E.Mark(); E.Def.Theme = i; E.Touch(); } } y += 162;
            T("Buildings", x, y + 7, 18, Soft); if (Button(E.Def.Scenery ? "On" : "Off", x + 166, y, 96, 32)) { E.Mark(); E.Def.Scenery = !E.Def.Scenery; } y += 44; if (Button("Remove all objects", x, y, w, 34, E.Def.Props.Count > 0, 2)) { E.Mark(); E.Def.Props.Clear(); } y += 46;
        }
        y = SH - 226; T($"{b.Length:0} m, about {b.Length / 42:0} s per lap", x, y, 16, Soft); T(b.Problem ?? "Ready to race", x, y + 21, 17, b.Problem == null ? Accent : Red); y += 50;
        if (Button("Test drive", x, y, w, 44, b.Problem == null, 1)) { Track.Load(E.Def); testing = true; eBrush = -1; var s = new HostSession(name, 3, false); Set(s, Screen.Game); s.W.StartRace(); return; } y += 52;
        if (Button(eAsk != "" && eAsk != "back" ? "Overwrite?" : "Save", x, y, h2, 34)) SaveTrack(); if (Button("Open", x + 136, y, h2, 34)) { eOpen = true; eList = [TrackDef.Downtown(), TrackDef.Default(), TrackDef.Glacier(), TrackDef.Summit(), TrackDef.Oval(), .. Store.Saved()]; return; } y += 41;
        if (Button("New", x, y, 82, 34)) OpenEdit(TrackDef.Oval()); if (Button("Undo", x + 90, y, 82, 34)) { E.Undo(); Pick(What.None, -1); } if (Button("Back", x + 180, y, 82, 34, true, 2)) { if (E.Dirty && eAsk != "back") { Note("Not saved yet. Press Back again to leave anyway"); eAsk = "back"; } else { Demo(); return; } }
        Skew(330, SH - 42, 560, 34, Panel, 0.1f); T("Right drag turns the view    Left drag moves it    Wheel zooms    WASD flies", 344, SH - 32, 16, Paper); if (Button("Fit view", SW - 136, 20, 116, 34)) FitView();
        if (!eOpen) return; float ph = 116 + Math.Min(9, eList.Count) * 44, ox = SW / 2 - 20; Rect(0, 0, SW, SH, new(14, 13, 20, 130)); Skew(ox, SH / 2 - ph / 2, 350, ph, new(24, 26, 34, 255), 0.03f); Lean("OPEN", ox + 24, SH / 2 - ph / 2 + 32, 26, Paper); float ly = SH / 2 - ph / 2 + 58;
        foreach (var d in eList.Take(9)) { if (Button(d.Name, ox + 20, ly, 306, 36)) { OpenEdit(d); eOpen = false; Clicked = false; return; } ly += 44; } if (Button("Cancel", ox + 20, ly, 306, 36, true, 2)) { eOpen = false; Clicked = false; }
    }
    static void SaveTrack()
    {
        E.Def.Name = Store.Tidy(E.Def.Name); if (Store.BuiltIn(E.Def.Name)) { Note("That name belongs to a built-in map, pick another"); return; }
        if (!E.Def.Name.Equals(eOld, StringComparison.OrdinalIgnoreCase) && Store.Exists(E.Def.Name) && eAsk != E.Def.Name) { eAsk = E.Def.Name; Note("A map with that name already exists"); return; }
        try { Store.Save(E.Def); eOld = E.Def.Name; E.Dirty = false; eAsk = ""; Note(E.B.Problem == null ? "Saved. Pick it in the lobby to race on it" : "Saved, but fix the red parts before racing"); } catch (Exception e) when (e is IOException or UnauthorizedAccessException) { Note("Could not save: " + e.Message); }
    }
}
