using System.Numerics;
using Raylib_cs;
using static Raylib_cs.Raylib;
namespace Blurred;

/// <summary>The soundtrack: fast songs while racing, calmer ones in the menus. Songs load in the background and are mixed in with the game's own sounds.</summary>
public static unsafe class Music
{
    /// <summary>Gain brings every song to the same loudness (measured once, in decibels).
    /// Bpm and Start (the second where the intro is over and the beat is fully there) were measured too. Fast songs are for racing and begin at Start.</summary>
    public sealed record Song(string File, string Title, string Artist, float Loud, int Bpm, float Start, bool Race);
    public static readonly Song[] Songs =
    [
        new("activez_les_plaisir", "Activez les plaisir", "elevchyt", -9.4f, 160, 24.055f, true), new("jungle_jargon", "Jungle Jargon", "elevchyt", -13.4f, 168, 2.865f, true), new("midnight_trial", "Midnight Trial", "elevchyt", -12.5f, 160, 23.68f, true), new("short_circuit", "Short Circuit", "elevchyt", -10.6f, 160, 30.075f, true), new("sunset_relay", "Sunset Relay", "elevchyt", -12.6f, 155, 24.86f, true),
        new("faatbgw", "first attempt at breakcore (gone wrong)", "mannikim", -21.0f, 140, 13.75f, true), new("iwgfabimbi", "i was going for artcore but i made breakcore instead", "mannikim", -23.7f, 170, 11.325f, true), new("ruby_experiments", "ruby experiments", "mannikim", -22.2f, 175, 0.7f, true), new("breaking_free", "breaking free", "mannikim", -21.7f, 175, 22.03f, true),
        new("cat_jam", "cat jam !!!", "mannikim", -18.1f, 81, 0f, false), new("colorful", "colorful", "mannikim", -18.6f, 175, 22.145f, true), new("cursed_song", "cursed song", "mannikim", -22.5f, 95, 0f, false), new("eclipse", "eclipse", "mannikim", -24.2f, 110, 0f, false), new("fataym10ma", "fight against the antihero you met 10 minutes ago", "mannikim", -21.9f, 165, 32.085f, true), new("imaswhi", "i made a song without hearing it", "mannikim", -24.9f, 158, 14.37f, true),
        new("irooiftt", "i ran out of ideas for the title", "mannikim", -26.5f, 97, 0f, false), new("leviathan", "leviathan", "mannikim", -27.8f, 100, 0f, false), new("simple", "simple", "mannikim", -20.3f, 110, 0f, false), new("yccontgag", "you can come out now. the guests are gone", "mannikim", -21.4f, 125, 0f, false)
    ];
    /// <summary>0 to 1, chosen in the pause menu, apart from the other sounds.</summary>
    public static float Volume = 0.5f;
    /// <summary>What plays now and for how long, for the short note on screen.</summary>
    public static Song? Now; public static float Age;
    static readonly List<Song> queue = new(); static readonly Random rng = new(); static short[]? data, next; static int at; static float gain, nextGain, fade, level; static Song? nextSong; static bool loading, race, started, skip; static readonly object gate = new();
    static string PathOf(Song s) => Path.Combine(Store.Root, "sounds", "music", s.File + ".ogg");

    /// <summary>Reads one song as 44.1 kHz stereo.</summary>
    public static short[]? Load(Song s)
    {
        if (!File.Exists(PathOf(s))) return null; var w = LoadWave(PathOf(s)); if (w.FrameCount == 0) return null;
        if (w.SampleRate != Audio.Rate || w.SampleSize != 16 || w.Channels != 2) WaveFormat(ref w, Audio.Rate, 16, 2);
        var d = new Span<short>(w.Data, (int)w.FrameCount * 2).ToArray(); UnloadWave(w); return d;
    }
    static Song Pick()
    {   // every song of the list once, in a new order each round, never the same one twice in a row
        if (queue.Count == 0 || queue[0].Race != race) { queue.Clear(); queue.AddRange(Songs.Where(s => s.Race == race).OrderBy(_ => rng.Next())); if (queue.Count > 1 && queue[0] == Now) { queue.RemoveAt(0); queue.Add(Now); } }
        var q = queue[0]; queue.RemoveAt(0); return q;
    }
    /// <summary>Called every frame. quiet: turned down while the game is paused.</summary>
    public static void Step(bool racing, bool fresh, bool quiet, float dt)
    {
        level = quiet ? 0.4f : 1; Age += dt; if (Volume <= 0 && !started) return;
        bool ended; lock (gate) ended = data == null || at >= data.Length - Audio.Rate; // the next song is ready before the last second is over
        if (loading || !(!started || racing != race || fresh || skip || ended)) return;
        race = racing; started = loading = true; skip = false; var s = Pick();
        Task.Run(() => { short[]? d = null; try { d = Load(s); } catch (Exception e) when (e is IOException or UnauthorizedAccessException or OutOfMemoryException) { } lock (gate) { if (d != null) { next = d; nextSong = s; nextGain = MathF.Pow(10, (-18 - s.Loud) / 20); } } if (d == null) Thread.Sleep(2000); loading = false; });
    }
    public static void Skip() => skip = true;
    /// <summary>Adds the music to a piece of sound. duck drops for a moment when something explodes.</summary>
    public static void Mix(Span<float> o, float duck)
    {
        lock (gate)
        {
            float to = Volume * level * (0.55f + 0.45f * duck);
            for (int i = 0; i + 1 < o.Length; i += 2)
            {
                if (next != null && (data == null || at >= data.Length || (fade -= 1f / (Audio.Rate * 0.5f)) <= 0)) { data = next; gain = nextGain; Now = nextSong; next = null; nextSong = null; at = Math.Clamp((int)((Now!.Race ? Now.Start - 0.02f : 0) * Audio.Rate) * 2, 0, data.Length - 2); fade = 1; Age = 0; rise = 0; }
                if (data == null) return; now += (to - now) * 0.0008f; if (at >= data.Length) continue; if (rise < 1) rise = MathF.Min(1, rise + 1f / (Audio.Rate * 0.012f)); float g = now * gain * fade * rise / 32768; o[i] += data[at] * g; o[i + 1] += data[at + 1] * g; at += 2;
            }
        }
    }
    static float now, rise;
}
