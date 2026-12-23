using System;
using BepInEx.Logging;

// #432: the client starts the hub playlist only on server-dependent paths. Login.ChangeMode plays it
// at once or defers it to Box.OnBoxDressingReadyOnce, but the offline bootstrap skips the account
// popup and navigates straight to HUB, so neither runs. Hub.Job_Initialize plays it only when the
// previous mode was not LOGIN (and NativeUIProbe replaces Hub.Start itself). Box.ShowEventBoxDressing
// waits for server event timings, and only HubTheme lifts that gate, and only for a non-classic theme.
// Offline none of them fire, so the playlist stays Invalid and the main menu is silent.
// This watches for exactly that state - HUB on screen, no playlist running - and makes the same
// Box.PlayBoxMusic() call the client's shop/journal close paths make. It never fights a playlist
// that is already running (shop, journal, modes, matches, or an applied event dressing).
// Remix 9.7: the standalone Dungeon Run plays it from its loading screen on, and wherever else it would be silent before a fight:
// the client's hero picker has no music of its own, it keeps what was playing.
internal static class HubMusic
{
    private const float PollSeconds = 1f;
    private const float ThemeGraceSeconds = 4f;
    private static ManualLogSource log;
    private static bool active;
    private static float next;
    private static float themeWaitUntil = -1f;

    internal static void Initialize(ManualLogSource logger)
    {
        log = logger;
        active = true;
        themeWaitUntil = -1f;
    }

    internal static void Tick(float now)
    {
        if (!active || now < next) return;
        next = now + (NativeLoadingScreen.Up ? 0.1f : PollSeconds);
        try
        {
            var scene = SceneMgr.Get();
            if (scene == null) return;
            var mode = scene.GetMode();
            bool run = NativeRunRoute.Standalone && (NativeLoadingScreen.Up || mode == SceneMgr.Mode.ADVENTURE || mode == SceneMgr.Mode.LETTUCE_MAP);
            // The loading screen plays its own: the menu's begins as it goes, and the theme's wait is spent meanwhile.
            if (NativeLoadingScreen.OwnMusic)
            {
                if (mode == SceneMgr.Mode.HUB && themeWaitUntil < 0f) themeWaitUntil = now + ThemeGraceSeconds;
                return;
            }
            if (mode != SceneMgr.Mode.HUB && !run) return;
            var box = Box.Get();
            if (box == null) return;
            var music = MusicManager.Get();
            if (music == null || music.Config == null || music.GetCurrentPlaylist() != MusicPlaylistType.Invalid) return;
            var sound = SoundManager.Get();
            if (sound == null || !sound.IsInitialized()) return;
            // When a non-classic HubTheme is active (or still resolving), give Box.ShowEventBoxDressing
            // a short window to spawn and start its own playlist directly before falling back to UI_MainTitle.
            string theme = HubTheme.LaunchTheme;
            if (!run && (theme == null || theme != LocalHubCosmetics.ClassicTheme))
            {
                if (themeWaitUntil < 0f) themeWaitUntil = now + ThemeGraceSeconds;
                if (now < themeWaitUntil) return;
            }
            // PlayBoxMusic starts the box's own playlist: UI_MainTitle, or an event dressing's playlist
            // once one is applied. If StartPlaylist still fails, the playlist stays Invalid and the next poll retries.
            box.PlayBoxMusic();
            if (music.GetCurrentPlaylist() != MusicPlaylistType.Invalid)
                log.LogInfo("HUB_MUSIC started the main menu playlist" + (NativeLoadingScreen.Up ? " under the loading screen" : ""));
        }
        catch (Exception error) { active = false; log.LogWarning("HUB_MUSIC tick failed; disabled " + error); }
    }
}
