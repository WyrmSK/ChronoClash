#if ENGINE_SOURCE
using System;
using BepInEx.Logging;

// ChronoClash 0.1.1 (the user: "se queda delante del libro y en la seleccion de cartas"): the run's own balloons (a companion's news, a tip)
// are drawn over everything, so one still up when its screen goes would stand over the next: the book, the cards to choose, a fight.
// A balloon belongs to the screen it was told on, and closes as that screen starts to go.
internal static class NativeRunBalloon
{
    private static ManualLogSource log;
    private static Notification up;
    private static SceneMgr.Mode told;
    private static Action closed;

    // Only as long as a balloon lasts: whatever keeps one from going must not hide the rest for good.
    internal static bool Shown => up != null && UnityEngine.Time.realtimeSinceStartup - toldAt < 9f;
    private static float toldAt;

    // Whether the one up is drawn over `box` (screen pixels); one that could not be measured counts as over it.
    internal static bool Over(RunVisitLayout.Box box) => Shown && !box.Empty
        && (NativeRunMapCounters.Balloon.Empty || RunMapHover.Overlap(NativeRunMapCounters.Balloon, box) > 0);

    // `gone`: what its teller forgets when it closes before its time.
    internal static void Told(Notification balloon, Action gone, ManualLogSource logger)
    {
        up = balloon;
        toldAt = UnityEngine.Time.realtimeSinceStartup;
        closed = gone;
        log = logger;
        told = SceneMgr.Get().GetMode();
    }

    internal static void Tick()
    {
        if (up == null) return;
        SceneMgr scenes = SceneMgr.IsInitialized() ? SceneMgr.Get() : null;
        if (scenes == null || scenes.GetMode() == told && !scenes.IsTransitionNowOrPending() && !NativeRunCurtain.Pending && GameMgr.Get()?.IsFindingGame() != true) return;
        Notification balloon = up;
        Action gone = closed;
        up = null;
        closed = null;
        try
        {
            NotificationManager.Get()?.DestroyNotification(balloon, 0f);
            gone?.Invoke();
            log?.LogInfo("RUN_BALLOON closed: its screen goes (" + told + ")");
        }
        catch (Exception error) { log?.LogWarning("RUN_BALLOON not closed: " + error.Message); }
    }
}
#endif
