using System.Numerics;
using System.Runtime.InteropServices;
using Raylib_cs;
using static Raylib_cs.Raylib;
namespace Blurred;

/// <summary>The picture itself: drawn with eight samples per pixel, softly darkened in corners and under things, highlights rolled off.</summary>
public sealed unsafe partial class Render
{
    [DllImport("opengl32")] static extern nint wglGetProcAddress(string n);
    [DllImport("opengl32")] static extern void glGenTextures(int n, uint* t);
    [DllImport("opengl32")] static extern void glBindTexture(uint target, uint t);
    [DllImport("opengl32")] static extern void glTexImage2D(uint target, int level, int inner, int w, int h, int border, uint format, uint type, void* data);
    [DllImport("opengl32")] static extern void glTexParameteri(uint target, uint name, int v);
    [DllImport("opengl32")] static extern void glEnable(uint what);
    [DllImport("opengl32")] static extern void glDisable(uint what);
    [DllImport("opengl32")] static extern void glGetIntegerv(uint name, int* v);
    static delegate* unmanaged<int, uint*, void> genRb, delRb; static delegate* unmanaged<uint, uint, void> bindRb, bindFb; static delegate* unmanaged<uint, int, uint, int, int, void> storeRb; static delegate* unmanaged<uint, uint, uint, uint, void> fbRb; static delegate* unmanaged<int, int, int, int, int, int, int, int, uint, uint, void> blit;
    const uint Tex2D = 0x0DE1, Rb = 0x8D41, Fb = 0x8D40, ReadFb = 0x8CA8, DrawFb = 0x8CA9, Colour0 = 0x8CE0, DepthAt = 0x8D00; const int Half16 = 0x8C3A /* three small floats: bright enough, half the memory */, Depth24 = 0x81A6;
    uint msFbo, msCol, msDep, flatFbo, flatCol, flatDep; int pw, ph; Shader corners, soften, finish; RenderTexture2D ao0, ao1; bool tried; /// <summary>False if the graphics card cannot do it; the game then draws straight to the window.</summary>
    public bool FineOk { get; private set; }

    static uint NewTex(int w, int h, int inner, uint format, uint type, int filter)
    { uint t; glGenTextures(1, &t); glBindTexture(Tex2D, t); glTexImage2D(Tex2D, 0, inner, w, h, 0, format, type, null); glTexParameteri(Tex2D, 0x2801, filter); glTexParameteri(Tex2D, 0x2800, filter); glTexParameteri(Tex2D, 0x2802, 0x812F); glTexParameteri(Tex2D, 0x2803, 0x812F); glBindTexture(Tex2D, 0); return t; }
    static void Procs()
    {
        if (blit != null) return; nint F(string n) => wglGetProcAddress(n); genRb = (delegate* unmanaged<int, uint*, void>)F("glGenRenderbuffers"); delRb = (delegate* unmanaged<int, uint*, void>)F("glDeleteRenderbuffers"); bindRb = (delegate* unmanaged<uint, uint, void>)F("glBindRenderbuffer"); bindFb = (delegate* unmanaged<uint, uint, void>)F("glBindFramebuffer");
            storeRb = (delegate* unmanaged<uint, int, uint, int, int, void>)F("glRenderbufferStorageMultisample"); fbRb = (delegate* unmanaged<uint, uint, uint, uint, void>)F("glFramebufferRenderbuffer"); blit = (delegate* unmanaged<int, int, int, int, int, int, int, int, uint, uint, void>)F("glBlitFramebuffer");
    }
    Shader lift, halo; uint under, over; int uw, uh;
    uint Grab(uint to)
    {   // the window as it looks right now, samples merged
        uint fb = grabFbo; Rlgl.DrawRenderBatchActive(); bindFb(ReadFb, 0); bindFb(DrawFb, fb); Rlgl.FramebufferAttach(fb, to, FramebufferAttachType.ColorChannel0, FramebufferAttachTextureType.Texture2D, 0); bindFb(ReadFb, 0); bindFb(DrawFb, fb); blit(0, 0, uw, uh, 0, 0, uw, uh, 0x4000, 0x2600); bindFb(Fb, 0); return to;
    }
    uint grabFbo; bool glowing;
    /// <summary>Remember the picture before the instruments are drawn. May be called again later in the same frame; the last call counts.</summary>
    public void UnderUi()
    {
        glowing = false; int w = GetScreenWidth(), h = GetScreenHeight(); if (Skip("uiglow") || w < 16 || h < 16 || gw != w || gh != h) return; Procs(); if (blit == null || bindFb == null) return;
        if (lift.Id == 0) { lift = LoadShaderFromMemory(null!, Shaders.Lift); halo = LoadShaderFromMemory(null!, Shaders.Halo); grabFbo = Rlgl.LoadFramebuffer(); } if (lift.Id == Rlgl.GetShaderIdDefault() || halo.Id == Rlgl.GetShaderIdDefault()) return;
        if (w != uw || h != uh) { Rlgl.DrawRenderBatchActive(); if (under != 0) { Rlgl.UnloadTexture(under); Rlgl.UnloadTexture(over); } under = NewTex(w, h, 0x8058, 0x1908, 0x1401, 0x2601); over = NewTex(w, h, 0x8058, 0x1908, 0x1401, 0x2601); (uw, uh) = (w, h); }
        Grab(under); glowing = true;
    }
    /// <summary>Everything bright that was drawn since then gets a soft halo in its own colour; so do the brightest spots of the world.</summary>
    public void GlowUi()
    {
        if (!glowing) { Ui.Plates.Clear(); return; } glowing = false; int w = uw, h = uh; Grab(over); var t = Tex(over, w, h); var to = glow[0];
        BeginTextureMode(to); Rlgl.DisableColorBlend(); BeginShaderMode(lift); SetShaderValueTexture(lift, GetShaderLocation(lift, "under"), Tex(under, w, h)); Plate(lift); Set(lift, "world", Showroom || Edit ? 0f : 1f); DrawTexturePro(t, new(0, 0, w, -h), new(0, 0, to.Texture.Width, to.Texture.Height), default, 0, Color.White); EndShaderMode(); Rlgl.EnableColorBlend(); EndTextureMode();
        for (int i = 0; i < 4; i++) { Pass(i == 0 ? glow[0] : glow[i - 1], tmp[i], new(1, 0)); Pass(tmp[i], glow[i], new(0, 1)); }
        BeginBlendMode(BlendMode.Additive); for (int i = 0; i < 4; i++) { var g = glow[i].Texture; byte k = (byte)(i switch { 0 => 80, 1 => 90, 2 => 70, _ => 45 }); BeginShaderMode(halo); SetShaderValueTexture(halo, GetShaderLocation(halo, "under"), Tex(under, w, h)); SetShaderValueTexture(halo, GetShaderLocation(halo, "over"), t); Plate(halo); DrawTexturePro(g, new(0, 0, g.Width, -g.Height), new(0, 0, w, h), default, 0, new Color(k, k, k, (byte)255)); EndShaderMode(); } EndBlendMode(); Ui.Plates.Clear();
    }
    void Plate(Shader s) { int n = Math.Min(48, Ui.Plates.Count); Set(s, "size", new Vector2(uw, uh)); Set(s, "plateCount", n); for (int i = 0; i < n; i++) Set(s, $"plates[{i}]", Ui.Plates[i]); }
    bool Canvas(int w, int h)
    {
        if (w == pw && h == ph) return FineOk; Rlgl.DrawRenderBatchActive();
        if (!tried)
        {
            tried = true; Procs();
            corners = LoadShaderFromMemory(null!, Shaders.Corners); soften = LoadShaderFromMemory(null!, Shaders.Soften); finish = LoadShaderFromMemory(null!, Shaders.Finish);
        }
        pw = w; ph = h; uint none = Rlgl.GetShaderIdDefault(); if (genRb == null || delRb == null || bindRb == null || bindFb == null || storeRb == null || fbRb == null || blit == null || corners.Id == none || soften.Id == none || finish.Id == none) return FineOk = false;
        if (msFbo != 0) { uint a = msCol, b = msDep; delRb(1, &a); delRb(1, &b); Rlgl.UnloadTexture(flatCol); Rlgl.UnloadTexture(flatDep); UnloadRenderTexture(ao0); UnloadRenderTexture(ao1); } else { msFbo = Rlgl.LoadFramebuffer(); flatFbo = Rlgl.LoadFramebuffer(); }
        int most = 4; glGetIntegerv(0x8D57, &most); int samples = Math.Min((long)w * h > 1_500_000 ? 4 : 8, most); // on big screens four samples are plenty
        uint rc, rd; genRb(1, &rc); bindRb(Rb, rc); storeRb(Rb, samples, Half16, w, h); genRb(1, &rd); bindRb(Rb, rd); storeRb(Rb, samples, Depth24, w, h); bindRb(Rb, 0); (msCol, msDep) = (rc, rd);
        bindFb(Fb, msFbo); fbRb(Fb, Colour0, Rb, rc); fbRb(Fb, DepthAt, Rb, rd); bool ok = Rlgl.FramebufferComplete(msFbo);
        flatCol = NewTex(w, h, Half16, 0x1907, 0x1406, 0x2601); flatDep = NewTex(w, h, Depth24, 0x1902, 0x1405, 0x2600);
        Rlgl.FramebufferAttach(flatFbo, flatCol, FramebufferAttachType.ColorChannel0, FramebufferAttachTextureType.Texture2D, 0); Rlgl.FramebufferAttach(flatFbo, flatDep, FramebufferAttachType.Depth, FramebufferAttachTextureType.Texture2D, 0); ok &= Rlgl.FramebufferComplete(flatFbo); bindFb(Fb, 0);
        ao0 = LoadRenderTexture(Math.Max(2, w / 2), Math.Max(2, h / 2)); ao1 = LoadRenderTexture(Math.Max(2, w / 2), Math.Max(2, h / 2)); foreach (var t in new[] { ao0, ao1 }) { SetTextureFilter(t.Texture, TextureFilter.Bilinear); SetTextureWrap(t.Texture, TextureWrap.Clamp); }
        return FineOk = ok;
    }
    /// <summary>What the speed blur needs: how the view moved, and where the cars are so that they stay sharp.</summary>
    void Motion(View v)
    {
        var f = Vector3.Normalize(Cam.Target - Cam.Position); var r = Vector3.Normalize(Vector3.Cross(f, Cam.Up)); var u = Vector3.Cross(r, f); Vector3 In(Vector3 d) => new(Vector3.Dot(d, r), Vector3.Dot(d, u), -Vector3.Dot(d, f)); float sp = camVel.Length(), k = Math.Clamp((sp - 16) / 40, 0, 1); k = Edit || Skip("blur") ? 0 : k * k * (3 - 2 * k);
        Set(finish, "move", In(camVel) * (k / 52)); var me = v.Mine; if (me is { } m && m.S.Alive) { var s = m.Seat(); var d = s.Dir(m.S.Fwd); float lift = m.S.Lift * Rise, high = Height(m.S); /* everything up to the top of this car stays sharp */ Set(finish, "carAt", In(s.Pos + s.Up * ((high / 2 + 0.02f) * m.S.Size + lift / 2) - Cam.Position)); Set(finish, "carX", In(d)); Set(finish, "carY", In(s.Up)); Set(finish, "carZ", In(Vector3.Normalize(Vector3.Cross(d, s.Up)))); Set(finish, "carSize", new Vector3(2.75f * m.S.Size, (high / 2 - 0.02f) * m.S.Size + lift / 2, 1.35f * m.S.Size)); } else Set(finish, "carSize", default(Vector3));
        for (int i = 0; i < 8; i++) { var c = i < World.Max ? v.Cars[i] : null; Set(finish, $"others[{i}]", c is { On: true } && c != me && c.S.Alive ? new Vector4(In(c.Seat().Pos + Vector3.UnitY * (Height(c.S) > 2.2f ? Height(c.S) * 0.42f : 0.5f) - Cam.Position), Height(c.S) > 3 ? 1.5f : Height(c.S) > 2.2f ? 1.2f : 1) : default); }
    }
    static Texture2D Tex(uint id, int w, int h) => new() { Id = id, Width = w, Height = h, Mipmaps = 1, Format = PixelFormat.UncompressedR8G8B8A8 };
    /// <summary>Draws the scene into the fine canvas and puts the finished picture on the window.</summary>
    void Fine(View v, int w, int h)
    {
        Rlgl.DrawRenderBatchActive(); bindFb(Fb, msFbo); Rlgl.Viewport(0, 0, w, h); ClearBackground(Color.Black); inFine = true; Scene(v); inFine = false; Rlgl.DrawRenderBatchActive();
        bindFb(ReadFb, msFbo); bindFb(DrawFb, flatFbo); blit(0, 0, w, h, 0, 0, w, h, 0x4000, 0x2600); blit(0, 0, w, h, 0, 0, w, h, 0x0100, 0x2600); bindFb(Fb, 0);
        int aw = ao0.Texture.Width, ah = ao0.Texture.Height; float tan = MathF.Tan(Cam.FovY * MathF.PI / 360); var depth = Tex(flatDep, w, h); var view = new Vector2(tan * w / h, tan);
        void Run(Shader s, RenderTexture2D? to, int tw, int th, Action set) { if (to is { } rt) BeginTextureMode(rt); Rlgl.DisableColorBlend(); BeginShaderMode(s); Set(s, "size", new Vector2(tw, th)); Set(s, "view", view); SetShaderValueTexture(s, GetShaderLocation(s, "depthMap"), depth); set(); DrawRectangle(0, 0, tw, th, Color.White); EndShaderMode(); Rlgl.EnableColorBlend(); if (to != null) EndTextureMode(); }
        Run(corners, ao0, aw, ah, () => { }); Run(soften, ao1, aw, ah, () => { Set(soften, "dir", new Vector2(1, 0)); SetShaderValueTexture(soften, GetShaderLocation(soften, "map"), ao0.Texture); }); Run(soften, ao0, aw, ah, () => { Set(soften, "dir", new Vector2(0, 1)); SetShaderValueTexture(soften, GetShaderLocation(soften, "map"), ao1.Texture); });
        Run(finish, null, w, h, () => { SetShaderValueTexture(finish, GetShaderLocation(finish, "map"), ao0.Texture); SetShaderValueTexture(finish, GetShaderLocation(finish, "scene"), Tex(flatCol, w, h)); Set(finish, "city", Theme == 4 && !Edit ? 1f : 0f); Set(finish, "shock", Shock(w, h)); Set(finish, "calm", Calm(w, h)); Motion(v); });
    }
}
