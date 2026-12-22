// Remix 9.4: what a run mode opens on, and which way out each of its screens has. The user: "mapa, partida, mapa, partida... y
// recién ahí volvemos a la selección de héroe": the next-opponent screen with its Play press is gone from the route. Client-free.
internal enum RunFirstScreen
{
    // The client's hero picker: no run is on, and no run end is waiting to be seen.
    HeroPicker,
    // The run screen: a choice or an open visit, or the end of a run the player has not seen.
    RunScreen,
    // The run's map: a run on the third layout with nothing to choose.
    Map,
}

internal static class RunRouteRules
{
    // `mapReady`: NativeRunMap.Wants and the third layout. `classHeroes`: the mode starts from the class-hero picker (a guest-hero
    // mode keeps the client's own way, run screen first).
    internal static RunFirstScreen First(RunState run, bool mapReady, bool classHeroes)
    {
        if (run != null && run.Status == RunStatus.Active) return mapReady ? RunFirstScreen.Map : RunFirstScreen.RunScreen;
        // A revive still on offer, or an end screen nobody has seen: the run screen shows it. A retired run has no end screen.
        if (run != null && run.Status != RunStatus.Retired && !run.RunEndSeen) return RunFirstScreen.RunScreen;
        return classHeroes ? RunFirstScreen.HeroPicker : RunFirstScreen.RunScreen;
    }

    // The map opens straight from the home and Modes screens only. From a fight's game scene it once hung on loading, and from the
    // map itself the scene would not change: those go through the run screen, which opens the map by itself.
    internal static bool OpensMapFrom(string sceneMode) => sceneMode == "HUB" || sceneMode == "GAME_MODE";

    // The run screen's Back, by what is on it: no run on (the run's end) goes on to the hero picker; with a run on it leaves for the
    // Modes screen, which the standalone game does not have.
    internal static string Back(bool runActive, bool standalone) => !runActive ? "picker" : standalone ? "stay" : "modes";

    // Where an offer's Skip and Reroll stand, in places above the run screen's Back (0: Back's own). With Back drawn, Skip is right above
    // it and Reroll above both. The standalone game draws no Back during a run: Reroll has its place and Skip is above, or Skip alone
    // has it. A used Reroll stays in its place, grey, so Skip never moves under the mouse.
    internal static (int Skip, int Reroll) OfferButtonSlots(bool standalone, bool skip, bool reroll) =>
        !standalone ? (1, skip ? 2 : 1) : (reroll ? 1 : 0, 0);

    // Places above Back are as far apart as the plates draw tall: their frames touch, one on top of the other, and never cover each other.
    internal static float SlotStep(float bodyHeight, float frameVertical) => bodyHeight + 2 * frameVertical;
    internal const float FrameVertical = 0.16f;   // of a body's height, when the frame cannot be measured

    // The standalone game never stays on the home screen: it leaves as soon as it is idle there, but not for ever (a run mode that
    // keeps failing to open leaves the player on the home screen, which at least can be closed normally).
    internal const int HomeTries = 4;
    internal static bool LeavesHome(bool standalone, bool idle, int tries) => standalone && idle && tries < HomeTries;

    // The loading screen stays up while the standalone game passes through the home screen, until its first screen is there; a
    // dialog, a failure or too long a wait shows what is behind it.
    internal const float CoverSeconds = 45f;
    internal static bool Uncovers(bool arrived, bool dialog, bool failed, float seconds) => arrived || dialog || failed || seconds > CoverSeconds;

    // Remix 9.23 (the user, 9.22: "a veces antes de aparecer el mapa se cierra rápido el libro"): the way from the run screen (the book)
    // to the map goes behind a curtain, the client's own loading fade held black (NativeRunCurtain). The scene change closes the client's
    // box on the book; the curtain is down before it, and up once the map is drawn.
    // A fight that leaves nothing to choose goes to the map through the run screen (after a revive): the loading screen's fade, once it
    // is black, stays black until the map is up, so the book is never shown on the way.
    internal static bool CurtainAfterFight(bool runActive, bool mapReady, bool offer, bool rewardsWaiting) =>
        runActive && mapReady && !offer && !rewardsWaiting;

    internal const float CurtainDownSeconds = 0.3f;   // the run screen fades out before the map is asked for
    internal const float CurtainUpSeconds = 0.35f;    // the map fades in
    // The user, 22/12: "el fade en negro esta mucho en pantalla". Most of the 2.1-2.3 s of black was the client's box closing on the book
    // and opening on the map, unseen: behind the curtain its animations run this many times faster. The loading itself takes what it takes.
    internal const float CurtainHurry = 6f;
    internal const float CurtainBoxSeconds = 2.5f;    // at most this long for the box to finish opening on the map
    internal const float CurtainRunScreenSeconds = 3f; // the run screen still up and still this long, the curtain goes (the screen is shown)
    internal const float CurtainSeconds = 12f;        // never longer down than this (the map's own fallback shows the run screen at 8 s)

    // Why the curtain goes up, or null while it stays down. `scene`: the scene mode settled on screen, or null while a scene is changing.
    // `onScene`: seconds settled on that scene (counted again from when the map is asked for); `down`: seconds since the curtain went down.
    internal static string CurtainLifts(string scene, float onScene, bool boxBusy, bool choice, bool dialog, float down)
    {
        if (down > CurtainSeconds) return "the map did not come in " + CurtainSeconds + " s";
        if (dialog) return "a dialog is up";
        if (scene == null) return null;
        if (scene == "LETTUCE_MAP") return !boxBusy || onScene >= CurtainBoxSeconds ? "the map is on screen" : null;
        if (scene == "ADVENTURE")
        {
            if (choice) return "the run screen has a choice";
            // The map asked for, the scene changes at once (the run screen is no longer settled): a run screen that stays is shown.
            return onScene >= CurtainRunScreenSeconds ? "the run screen stayed " + CurtainRunScreenSeconds + " s without the map" : null;
        }
        // Any other scene settled on screen (a game, the home or Modes screen, the hero picker): the way to the map is over.
        return "the scene is " + scene;
    }
}
