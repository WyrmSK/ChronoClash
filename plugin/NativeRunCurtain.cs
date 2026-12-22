using System;
using BepInEx.Logging;
using HarmonyLib;
using UnityEngine;

// Remix 9.23 (the user, 9.22: "a veces antes de aparecer el mapa se cierra rápido el libro"): the way from the run screen (the Dungeon
// Run book) to the run's map goes behind a curtain (rules: RunRouteRules.Curtain*).
// The client closes its box on the book whenever a scene other than a game is left for another (Box: LOADING on the scene's pre-unload,
// and the scene waits for that animation), and opens it again on the map. After a fight with nothing to choose (a revive), the loading
// screen faded in on the book, which closed at once.
// The curtain is the client's own loading fade (the LoadingScreen's CameraFade, drawn over every scene camera), held black:
// - from the run screen, it fades the book out and only then asks for the map (NativeRunMapProbe.BeginRun);
// - after a fight that leaves nothing to choose, it keeps the loading screen's fade black once it is black (Arm);
// - it goes up when the map is drawn and the box has opened on it, and never stays down for good: a choice, a dialog, another scene,
//   the map's fallback (NativeRunRoute.ShowSkippedBoss) or 12 s lift it.
// Nothing of the client's transition is changed: its fade only shows darker while the curtain is down.
internal static class NativeRunCurtain
{
    private enum Phase { Off, Armed, Closing, Down, Lifting }

    private static ManualLogSource log;
    private static Phase phase;
    private static float level, from, phaseAt, downAt, sceneAt;
    private static string sceneSeen, why;
    private static Action then;
    private static bool patched, broken, hurrying;
    private static CameraFade fade;
    private static float drawnFade;
    private static Color drawnColor;

    // The map is being asked for behind the curtain (the run screen must not ask again).
    internal static bool Pending => phase == Phase.Closing && then != null;

    internal static void Install(Harmony harmony, ManualLogSource logger)
    {
        log = logger;
        try
        {
            harmony.Patch(AccessTools.DeclaredMethod(typeof(CameraFade), "Update") ?? throw new MissingMethodException(nameof(CameraFade), "Update"),
                prefix: new HarmonyMethod(typeof(NativeRunCurtain), nameof(FadeDrawing)),
                postfix: new HarmonyMethod(typeof(NativeRunCurtain), nameof(FadeDrawn)));
            patched = true;
        }
        catch (Exception error) { log.LogWarning("RUN_CURTAIN CameraFade.Update not patched, the map opens without the curtain: " + error.Message); }
    }

    // A fight ends and the run screen comes before its map with nothing to choose: the loading screen stays black once it is.
    internal static void Arm(string reason)
    {
        if (phase != Phase.Off || !patched || broken) return;
        Enter(Phase.Armed);
        downAt = phaseAt;
        why = reason;
        log?.LogInfo("RUN_CURTAIN armed: " + reason + "; the loading screen stays black until the map is up");
    }

    // The map is asked for. From the run screen the book fades out first; from anywhere else (the home or Modes screen, a game's end
    // screen with its own loading screen) at once.
    internal static void CloseThen(string reason, Action go)
    {
        SceneMgr scenes = SceneMgr.IsInitialized() ? SceneMgr.Get() : null;
        if (!patched || broken || scenes == null || scenes.GetMode() != SceneMgr.Mode.ADVENTURE || FadeOfLoadingScreen() == null)
        {
            if (phase == Phase.Armed) Off("the map is asked for from " + (scenes?.GetMode().ToString() ?? "-"));
            go();
            return;
        }
        why = reason;
        if (phase == Phase.Down)
        {
            log?.LogInfo("RUN_CURTAIN the map is asked for behind it (" + reason + ")");
            sceneSeen = null;
            go();
            return;
        }
        from = Mathf.Max(level, FadeOfLoadingScreen().m_Fade);
        if (phase == Phase.Off) downAt = Time.realtimeSinceStartup;
        Enter(Phase.Closing);
        then = go;
        log?.LogInfo("RUN_CURTAIN closing over the run screen (" + reason + ") from " + from.ToString("0.00") + " in " + RunRouteRules.CurtainDownSeconds + " s; then the map is asked for");
    }

    // The map could not be opened (NativeRunRoute.ShowSkippedBoss): the run screen shows.
    internal static void Lift(string reason)
    {
        if (phase == Phase.Off || phase == Phase.Lifting) return;
        if (phase == Phase.Armed && level <= 0f) { Off(reason); return; }
        Up(reason);
    }

    // NativeRunRoute.Update, every frame. A failure takes the curtain away for the session: it never stays down by mistake.
    internal static void Update()
    {
        if (phase == Phase.Off) return;
        try { Tick(); }
        catch (Exception error) { Break("update failed: " + error); }
    }

    private static void Break(string reason)
    {
        broken = true;
        Action go = phase == Phase.Closing ? then : null;
        log?.LogError("RUN_CURTAIN " + reason + "; the curtain is off for this session");
        Off("broken");
        if (go != null)
        {
            try { go(); }
            catch (Exception error) { log?.LogError("RUN_CURTAIN the map could not be asked for: " + error.Message); }
        }
    }

    private static void Tick()
    {
        float now = Time.realtimeSinceStartup;
        switch (phase)
        {
            case Phase.Closing:
                level = Mathf.Lerp(from, 1f, (now - phaseAt) / RunRouteRules.CurtainDownSeconds);
                if (level < 1f) return;
                Enter(Phase.Down);
                Action go = then;
                then = null;
                SceneMgr scenes = SceneMgr.IsInitialized() ? SceneMgr.Get() : null;
                if (scenes == null) { Up("the scene manager is gone"); return; }
                if (scenes.GetMode() != SceneMgr.Mode.ADVENTURE || scenes.IsTransitionNowOrPending())
                {
                    Up("the scene moved on to " + (scenes.IsTransitionNowOrPending() ? scenes.GetNextMode() : scenes.GetMode()) + " before the map was asked for");
                    return;
                }
                log?.LogInfo("RUN_CURTAIN down over the run screen: the map is asked for");
                sceneSeen = null;
                try { go?.Invoke(); }
                catch (Exception error) { log?.LogError("RUN_CURTAIN the map could not be asked for: " + error); Up("the map could not be asked for"); }
                return;
            case Phase.Lifting:
                level = 1f - (now - phaseAt) / RunRouteRules.CurtainUpSeconds;
                if (level <= 0f) Off(null);
                return;
        }
        if (phase == Phase.Down && SceneMgr.Get()?.GetMode() != SceneMgr.Mode.GAMEPLAY) Hurry(true);
        // Armed or Down: whether it goes up.
        string scene = null;
        if (NativeUIProbe.SceneSettled)
        {
            scene = SceneMgr.Get().GetMode().ToString();
            if (scene != sceneSeen) { sceneSeen = scene; sceneAt = now; }
        }
        else sceneSeen = null;
        string reason = RunRouteRules.CurtainLifts(scene, scene == null ? 0f : now - sceneAt, Box.Get()?.IsBusy() == true, scene == "ADVENTURE" && ChoiceOnRunScreen(),
            DialogManager.Get()?.ShowingDialog() == true, now - downAt);
        if (reason == null) return;
        if (phase == Phase.Armed) Off(reason);
        else Up(reason);
    }

    private static bool ChoiceOnRunScreen()
    {
        if (NativeRunRemixUI.Choosing) return true;
        RunDefinition definition = NativeRunModes.Current;
        RunState run = definition == null ? null : LocalLadder.Profile?.RunOf(definition);
        return run != null && (run.Offer != null || run.PendingRewards.Count > 0);
    }

    // Only while all is black, and only from the normal speed: in a fight the card effects have their own (NativeCardFxSpeed).
    private static void Hurry(bool on)
    {
        if (on == hurrying || on && Time.timeScale != 1f) return;
        hurrying = on;
        if (on) Time.timeScale = RunRouteRules.CurtainHurry;
        else if (Time.timeScale == RunRouteRules.CurtainHurry) Time.timeScale = 1f;
    }

    private static void Enter(Phase next)
    {
        phase = next;
        if (next != Phase.Down) Hurry(false);
        phaseAt = Time.realtimeSinceStartup;
        if (next == Phase.Down) level = 1f;
    }

    private static void Up(string reason)
    {
        log?.LogInfo("RUN_CURTAIN up: " + reason + " (" + (Time.realtimeSinceStartup - downAt).ToString("0.0") + " s after it went down; " + why + ")");
        level = Mathf.Clamp01(level);
        then = null;
        Enter(Phase.Lifting);
        // From wherever it stands (a curtain still closing lifts from there).
        phaseAt -= (1f - level) * RunRouteRules.CurtainUpSeconds;
    }

    private static void Off(string reason)
    {
        if (reason != null) log?.LogInfo("RUN_CURTAIN off: " + reason + " (" + why + ")");
        phase = Phase.Off;
        Hurry(false);
        level = 0f;
        then = null;
        sceneSeen = null;
        why = null;
    }

    private static CameraFade FadeOfLoadingScreen()
    {
        if (fade != null) return fade;
        LoadingScreen screen = LoadingScreen.Get();
        return fade = screen == null ? null : screen.GetCameraFade();
    }

    // The loading screen's fade is drawn at least as dark as the curtain; its own value is left as the client set it.
    private static void FadeDrawing(CameraFade __instance)
    {
        drawnFade = -1f;
        if (phase == Phase.Off || broken) return;
        try
        {
            if (__instance != FadeOfLoadingScreen()) return;
            if (phase == Phase.Armed && __instance.m_Fade >= 0.99f)
            {
                Enter(Phase.Down);
                log?.LogInfo("RUN_CURTAIN down: the loading screen is black, and stays black until the map is up (" + why + ")");
            }
            if (level <= __instance.m_Fade) return;
            drawnFade = __instance.m_Fade;
            drawnColor = __instance.m_Color;
            __instance.m_Fade = level;
            if (drawnFade <= 0f) __instance.m_Color = Color.black;
        }
        catch (Exception error) { drawnFade = -1f; Break("drawing failed: " + error.Message); }
    }

    private static void FadeDrawn(CameraFade __instance)
    {
        if (drawnFade < 0f || __instance != fade) return;
        __instance.m_Fade = drawnFade;
        __instance.m_Color = drawnColor;
        drawnFade = -1f;
    }
}
