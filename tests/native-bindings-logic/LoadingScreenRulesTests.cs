// Remix 9.4: the ChronoClash loading screen (plugin/LoadingScreenRules.cs), and its hooks pinned in the source.
internal static class LoadingScreenRulesTests
{
    private static void Check(bool ok, string name)
    {
        if (!ok) throw new Exception("loading screen: " + name);
        Console.WriteLine("PASS loading screen: " + name);
    }

    internal static void Run(string root)
    {
        foreach (var (w, h) in new[] { (1920, 1080), (3840, 2160), (2560, 1080), (3440, 1440), (1024, 768), (1280, 800), (640, 360) })
        {
            var cover = LoadingScreenRules.Cover(w, h, 1920, 1080);
            var logo = LoadingScreenRules.Logo(w, h, 1341, 810);
            var bar = LoadingScreenRules.Bar(w, h);
            var text = LoadingScreenRules.Text(w, h);
            Check(cover.X <= 0 && cover.Y <= 0 && cover.Right >= w && cover.Bottom >= h && Math.Abs(cover.Width * 1080.0 / cover.Height - 1920) < 8,
                w + "x" + h + ": the picture fills the window and is not stretched");
            Check(Math.Abs(logo.X * 2 + logo.Width - w) <= 1 && Math.Abs(bar.X * 2 + bar.Width - w) <= 1 && logo.Y > 0 && logo.Bottom < text.Y && text.Bottom <= bar.Y && bar.Bottom < h,
                w + "x" + h + ": logo, line and bar stand in the middle, one under the other, inside the window");
        }
        double last = -1;
        for (double t = 0; t < 120; t += 0.25)
        {
            double now = LoadingScreenRules.Progress(t, 22);
            if (now < last || now >= 1) throw new Exception("loading screen: the bar went back or stood full at " + t);
            last = now;
        }
        Check(LoadingScreenRules.Progress(0, 22) == 0 && last > 0.98, "the bar starts empty, never goes back and is never full before the game is ready");
        Check(LoadingScreenRules.Estimate(null) == 22 && LoadingScreenRules.Estimate("18.5\n") == 18.5 && LoadingScreenRules.Estimate("0") == 22
            && LoadingScreenRules.Estimate("x") == 22 && LoadingScreenRules.Estimate("9999") == 22, "the bar follows the last start, if its time makes sense");
        Check(LoadingScreenRules.LineAlpha(0) == 1 && LoadingScreenRules.LineAlpha(1.5) == 1 && LoadingScreenRules.LineAlpha(3.21) < 0.1
            && LoadingScreenRules.LineAt(3.21) == 1 && LoadingScreenRules.LineAlpha(4.8) == 1, "a line shows at once, and fades into the next");
        var own = LoadingScreenRules.Lines(new[] { " One ", "", "# a note", "Two" }, 3);
        Check(own.OrderBy(x => x).SequenceEqual(new[] { "One", "Two" }), "the player's own lines");
        Check(LoadingScreenRules.Lines(new[] { "", "#" }, 3).OrderBy(x => x).SequenceEqual(LoadingScreenRules.DefaultLines.OrderBy(x => x)), "no lines of their own: the built-in ones, all of them");

        // Remix 9.7: the game's sounds wait until the screen goes; its music does not.
        Check(LoadingScreenRules.SoundLevel(0) == 0 && LoadingScreenRules.SoundLevel(0.4) is > 0.4f and < 0.6f && LoadingScreenRules.SoundLevel(5) == 1, "the game's sound comes up from nothing to the player's own volume");
        string native = File.ReadAllText(Path.Combine(root, "plugin", "NativeLoadingScreen.cs"));
        Check(native.IndexOf("NativeLoadingSound.Silence(log);", StringComparison.Ordinal) > native.IndexOf("screen = new LoadingScreenWindow(", StringComparison.Ordinal)
            && native.Contains("if (!screen.Running) { screen = null; EndMusic(); NativeLoadingSound.Return(); return; }") && native.Contains("closing.Close();\n        EndMusic();\n        NativeLoadingSound.Return();".Replace("\n", native.Contains("\r\n") ? "\r\n" : "\n")),
            "silence only with the screen up, and the sound is back however the screen goes");

        string music = File.ReadAllText(Path.Combine(root, "plugin", "HubMusic.cs"));
        Check(File.ReadAllText(Path.Combine(root, "plugin", "NativeLoadingSound.cs")).Contains("!SoundUtils.IsMusicCategory(cat)")
            && music.Contains("NativeRunRoute.Standalone && (NativeLoadingScreen.Up || mode == SceneMgr.Mode.ADVENTURE || mode == SceneMgr.Mode.LETTUCE_MAP)"),
            "music plays under it, and the hero picker is never without any");

        // 0.1.3: its own music, from a wave file, and only then the menu's.
        static byte[] Wave(short channels, int rate, short bits, short[] samples)
        {
            var bytes = new MemoryStream(); var w = new BinaryWriter(bytes);
            w.Write("RIFF"u8); w.Write(36 + samples.Length * 2); w.Write("WAVE"u8); w.Write("fmt "u8); w.Write(16); w.Write((short)1); w.Write(channels);
            w.Write(rate); w.Write(rate * channels * bits / 8); w.Write((short)(channels * bits / 8)); w.Write(bits);
            w.Write("data"u8); w.Write(samples.Length * 2); foreach (short s in samples) w.Write(s);
            return bytes.ToArray();
        }
        var loop = LoadingScreenRules.ReadLoop(Wave(2, 44100, 16, new short[] { 1000, -1000, 2000, -2000, 3000, -3000 }));
        Check(loop != null && loop.Rate == 44100 && loop.Channels == 2 && loop.Samples.Length == 6, "a plain wave file is read");
        byte[] cut = Wave(2, 44100, 16, new short[] { 1, 2, 3, 4 }); Array.Resize(ref cut, cut.Length - 2);
        Check(LoadingScreenRules.ReadLoop(null) == null && LoadingScreenRules.ReadLoop(new byte[60]) == null && LoadingScreenRules.ReadLoop(cut) == null
            && LoadingScreenRules.ReadLoop(Wave(2, 44100, 8, new short[] { 1, 2 })) == null && LoadingScreenRules.ReadLoop(Wave(6, 44100, 16, new short[6])) == null
            && LoadingScreenRules.ReadLoop(Wave(2, 44100, 16, Array.Empty<short>())) == null, "anything else is no music, never an error");
        var part = new short[8]; int at = 0; float level = 1;
        LoadingScreenRules.Fill(loop!, part, ref at, ref level, 1, 0.1f);
        Check(part.SequenceEqual(new short[] { 1000, -1000, 2000, -2000, 3000, -3000, 1000, -1000 }) && at == 2, "it goes round without a gap");
        LoadingScreenRules.Fill(loop!, part, ref at, ref level, 0, 0.3f);
        Check(level == 0 && part[6] == 0 && part[7] == 0 && part[0] == 1400, "and fades to nothing step by step");
        Check(LoadingScreenRules.SavedLevel("0") == 0 && LoadingScreenRules.SavedLevel("0.25") == 0.25f && LoadingScreenRules.SavedLevel(null) == 1 && LoadingScreenRules.SavedLevel("7") == 1,
            "the player's volume of the last start, silence included");
        Check(music.IndexOf("if (NativeLoadingScreen.OwnMusic)", StringComparison.Ordinal) is > 0 and var held && held < music.IndexOf("box.PlayBoxMusic();", StringComparison.Ordinal)
            && System.Text.RegularExpressions.Regex.Matches(native, @"EndMusic\(\);\s+NativeLoadingSound\.Return\(\);").Count == 2, "the menu's music waits for it, and it ends however the screen goes");

        string probe = File.ReadAllText(Path.Combine(root, "plugin", "OfflineProbe.cs"));
        int begin = probe.IndexOf("NativeLoadingScreen.Begin(", StringComparison.Ordinal);
        Check(begin > 0 && begin < probe.IndexOf("try { InitializeProbe();", StringComparison.Ordinal)
            && probe.Contains("NativeLoadingScreen.Close(\"the plugin could not start\");"), "it comes before the plugin's long start, and a failed start takes it away");
        string window = File.ReadAllText(Path.Combine(root, "plugin", "LoadingScreenWindow.cs"));
        Check(!window.Contains("GetMessageW") && window.Contains("IsBackground = true") && window.Contains("Seconds < Limit"), "it can never hold the game back: no blocking wait, a background thread, a time limit");
    }
}
