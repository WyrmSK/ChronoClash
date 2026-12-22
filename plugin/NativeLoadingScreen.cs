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
            screen = new LoadingScreenWindow(background, logo,
                LoadingScreenRules.Lines(File.Exists(lines) ? File.ReadAllLines(lines) : null, Environment.TickCount),
                LoadingScreenRules.Estimate(File.Exists(LastStart) ? File.ReadAllText(LastStart) : null), text => log.LogInfo(text));
            UnityEngine.Application.quitting += Stop;
            NativeLoadingSound.Silence(log);
        }
        catch (Exception error) { log.LogWarning("LOADING_SCREEN not shown: " + error.Message); }
    }

    // Every frame: it goes when the first screen is there, or as soon as something needs the player.
    internal static void Update()
    {
        NativeLoadingSound.Update();
        if (screen == null) return;
        if (!screen.Running) { screen = null; NativeLoadingSound.Return(); return; }
        try
        {
            bool asks = DialogManager.Get()?.ShowingDialog() == true || NativeProfileSelector.PickerShown;
            if (asks) Close("the game asks something");
            else if (NativeUIProbe.SceneSettled && !NativeRunRoute.OnItsWay) Close("the first screen is ready", started: true);
        }
        catch (Exception error) { Close(error.Message); }
    }

    internal static void Close(string why, bool started = false)
    {
        LoadingScreenWindow closing = screen;
        if (closing == null) return;
        screen = null;
        string seconds = closing.Seconds.ToString("0.0", CultureInfo.InvariantCulture);
        closing.Close();
        NativeLoadingSound.Return();
        log.LogInfo("LOADING_SCREEN closed after " + seconds + " s: " + why);
        if (!started) return;
        try { File.WriteAllText(LastStart, seconds); }   // the next start's bar follows it
        catch (Exception error) { log.LogInfo("LOADING_SCREEN time not kept: " + error.Message); }
    }

    private static void Stop() { screen?.Stop(); screen = null; }
}
