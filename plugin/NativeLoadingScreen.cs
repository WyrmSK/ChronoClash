using System;
using System.Globalization;
using System.IO;
using BepInEx;
using BepInEx.Configuration;
using BepInEx.Logging;

// Remix 9.4: the ChronoClash loading screen, from the plugin's first moment until the game's first screen is there (LoadingScreenWindow;
// rules: LoadingScreenRules). The pictures are not in the repository: a "loading" folder next to the client holds background.jpg,
// logo.png and, for the player's own lines, lines.txt. Without the pictures the game starts as it always did.
internal static class NativeLoadingScreen
{
    private static LoadingScreenWindow screen;
    private static ManualLogSource log;

    internal static bool Up => screen != null;
    // 0.1.3: "music.wav" in the same folder plays under the screen instead of the menu's music, which begins once the screen goes.
    private static LoadingScreenMusic music;
    private static float musicLevel = 1;
    internal static bool OwnMusic => music != null;

    private static string LastLevel => Path.Combine(Paths.CachePath, "solostone-loading-volume.txt");

    private static string LastStart => Path.Combine(Paths.CachePath, "solostone-loading-seconds.txt");

    // The first thing the plugin does: what follows keeps the game's thread busy for seconds.
    internal static void Begin(ManualLogSource logger, ConfigFile config, bool wine)
    {
        log = logger;
        try
        {
            if (wine || !config.Bind("Remix", "LoadingScreen", true,
                "The ChronoClash loading screen while the game starts. It needs its pictures in the \"loading\" folder next to the client.").Value) return;
            string background = RemixMedia.Loading("background.jpg"), logo = RemixMedia.Loading("logo.png"), lines = RemixMedia.Loading("lines.txt");
            if (!File.Exists(background) || !File.Exists(logo)) { log.LogInfo("LOADING_SCREEN off: no pictures in the loading folder"); return; }
            string locale = StartupLocale(config);
            screen = new LoadingScreenWindow(background, logo,
                LoadingScreenRules.Lines(File.Exists(lines) ? File.ReadAllLines(lines) : null, Environment.TickCount, locale),
                LoadingScreenRules.Estimate(File.Exists(LastStart) ? File.ReadAllText(LastStart) : null), text => log.LogInfo(text), locale);
            UnityEngine.Application.quitting += Stop;
            NativeLoadingSound.Silence(log);
            string track = RemixMedia.Loading("music.wav");
            LoadingScreenRules.Loop loop = File.Exists(track) ? LoadingScreenRules.ReadLoop(File.ReadAllBytes(track)) : null;
            if (loop == null) { log.LogInfo("LOADING_MUSIC off: no music in the loading folder"); return; }
            musicLevel = LoadingScreenRules.SavedLevel(File.Exists(LastLevel) ? File.ReadAllText(LastLevel) : null);
            music = new LoadingScreenMusic(loop, musicLevel, text => log.LogInfo(text));
        }
        catch (Exception error) { log.LogWarning("LOADING_SCREEN not shown: " + error.Message); }
    }

    // Every frame: it goes when the first screen is there, or as soon as something needs the player.
    internal static void Update()
    {
        NativeLoadingSound.Update();
        if (screen == null) return;
        if (!screen.Running) { screen = null; EndMusic(); NativeLoadingSound.Return(); return; }
        FollowVolume();
        try
        {
            bool asks = DialogManager.Get()?.ShowingDialog() == true || NativeProfileSelector.PickerShown;
            if (asks) Close("the game asks something");
            else if (NativeUIProbe.SceneSettled && !NativeRunRoute.OnItsWay) Close("the first screen is ready", started: true);
        }
        catch (Exception error) { Close(error.Message); }
    }

    // As loud as the player has the game's music, or not at all.
    private static void FollowVolume()
    {
        if (music == null) return;
        try
        {
            Options options = Options.Get();
            if (options == null || SoundManager.Get()?.IsInitialized() != true) return;
            float level = LaneMute.Active || !options.GetBool(Option.SOUND) || !options.GetBool(Option.MUSIC) ? 0
                : UnityEngine.Mathf.Pow(UnityEngine.Mathf.Clamp01(options.GetFloat(Option.SOUND_VOLUME)), 1.75f) * UnityEngine.Mathf.Clamp01(options.GetFloat(Option.MUSIC_VOLUME));
            if (level == musicLevel) return;
            music.Level = musicLevel = level;
            File.WriteAllText(LastLevel, level.ToString("0.###", CultureInfo.InvariantCulture));
        }
        catch (Exception error) { log.LogInfo("LOADING_MUSIC volume not read: " + error.Message); }
    }

    private static void EndMusic() { music?.Leave(); music = null; }

    internal static void Close(string why, bool started = false)
    {
        LoadingScreenWindow closing = screen;
        if (closing == null) return;
        screen = null;
        string seconds = closing.Seconds.ToString("0.0", CultureInfo.InvariantCulture);
        closing.Close();
        EndMusic();
        NativeLoadingSound.Return();
        log.LogInfo("LOADING_SCREEN closed after " + seconds + " s: " + why);
        if (!started) return;
        try { File.WriteAllText(LastStart, seconds); }   // the next start's bar follows it
        catch (Exception error) { log.LogInfo("LOADING_SCREEN time not kept: " + error.Message); }
    }

    private static void Stop() { screen?.Stop(); screen = null; }

    // The language this start will use, before the client has read its own locale. Same rule as NativeLanguageOption:
    // the saved choice if this copy has its files, else the client's configured language, else its first installed one.
    // A copy that only has the Chinese client files therefore gets Chinese loading lines even with Language empty.
    private static string StartupLocale(ConfigFile config)
    {
        string saved = "";
        try { saved = new LanguageSettings(config).Locale; } catch (Exception) { }
        try
        {
            string root = BepInEx.Paths.GameRootPath;
            System.Collections.Generic.List<string> installed = GameLanguage.Installed(root);
            string configured = null;
            try { configured = GameLanguage.ConfigLocale(File.ReadAllLines(Path.Combine(root, "client.config"))); } catch (Exception) { }
            return GameLanguage.Running(GameLanguage.StartLocale(saved, configured, installed), configured) ?? saved;
        }
        catch (Exception) { return saved; }
    }
}
