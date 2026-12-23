using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using BepInEx.Configuration;
using BepInEx.Logging;
using HarmonyLib;
using UnityEngine;

// Remix 9.4: the run's route from screen to screen (rules: RunRouteRules).
// - Every build: a run mode opens on the hero picker, the run's map or the choice the run waits for; the next-opponent screen (the
//   boss card with its Play) is skipped; the run's end goes on to the hero picker; the Ascension button is on the hero picker.
// - Remix.Standalone (off by default): the game is only the Dungeon Run. It opens straight on that, with the loading screen kept up
//   over the home screen, and nothing leads to the home or Modes screens. A run pays nothing to the profile (no gold, dust, packs,
//   card backs, feats or XP), and the map has no chest after the last boss.
internal static class NativeRunRoute
{
    private static ManualLogSource log;
    private static readonly FieldInfo PickerBack = AccessTools.Field(typeof(AbsDeckPickerTrayDisplay), "m_backButton");
    private static readonly FieldInfo MapChest = AccessTools.Field(typeof(global::LettuceMap), "m_finalBossChest");

    internal static bool Standalone { get; private set; }
    // ChronoClash 0.2 (the user, 22/12: "el menú pasaría a estar activo... play arriba", shop and skins with the client's own screens): the
    // standalone game has a home screen again, with Play (the run), the shop and the collection. NativeHomeUI.RunHome draws it.
    internal static bool HomeMenu { get; private set; }
    // The standalone game without that home screen: it goes straight to the run and nothing leads back.
    internal static bool NoHome => Standalone && !HomeMenu;

    internal static void Install(Harmony harmony, ManualLogSource logger, ConfigFile config)
    {
        log = logger;
        try
        {
            Standalone = config.Bind("Remix", "Standalone", RemixDefaults.On,
                "The game is only the Dungeon Run: it opens straight on the hero selection, or on the saved run, and never shows the main menu or a way back to it (Escape keeps Options and Quit). A run pays no gold, dust, packs or other rewards to the profile. Off: the full game.").Value;
        }
        catch (Exception error) { log.LogWarning("RUN_ROUTE config unavailable, the full game stays: " + error.Message); }
        try
        {
            // A key of its own: the betas that tried it wrote HomeMenu = true, and it is off for everyone for now (the user, 22/12).
            HomeMenu = Standalone && config.Bind("Remix", "ShopHome", RemixDefaults.HomeMenu,
                "The standalone Dungeon Run opens on a home screen with Play, the shop and the collection. Off: it opens straight on the run. Read when the game starts.").Value;
            LocalShop.CosmeticsFree = HomeMenu && config.Bind("Remix", "FreeShop", RemixDefaults.On,
                "Everything in the standalone game's shop costs 0 gold (a test, until runs pay gold). Read when the game starts.").Value;
        }
        catch (Exception error) { log.LogWarning("RUN_ROUTE home menu config unavailable, straight to the run: " + error.Message); }
        NativeHomeUI.RunHome = LocalShop.RunShop = HomeMenu;
        covering = NoHome;
        LocalProfile.RunRewardsOff = Standalone;
        LocalProfile.RunGoldOnly = HomeMenu;
        Hook(harmony, typeof(AdventureDungeonCrawlPlayMat), "ShowNextBoss", prefix: nameof(NextBossAsked));
        Hook(harmony, typeof(AdventureDungeonCrawlDisplay), "RunEndCompleted", postfix: nameof(RunEndShown));
        Hook(harmony, typeof(DeckPickerTrayDisplay), "OnNavigateBackImplementation", prefix: nameof(PickerBackAsked));
        if (NoHome) Hook(harmony, typeof(AbsDeckPickerTrayDisplay), "SetBackButtonEnabled", prefix: nameof(PickerBackTurnedOn));
        if (Standalone) Hook(harmony, typeof(LettuceMapDisplay), "OnBackButtonReady", postfix: nameof(MapBackReady));
        if (HomeMenu) NativeLooksScreen.Install(harmony, logger);
        NativeRunCurtain.Install(harmony, logger);
        log.LogInfo("RUN_ROUTE on, standalone=" + Standalone + " home=" + HomeMenu);
        NativeRunBugButton.Install(harmony, logger, config, Standalone);
    }

    private static void Hook(Harmony harmony, Type type, string method, string prefix = null, string postfix = null)
    {
        try
        {
            harmony.Patch(AccessTools.DeclaredMethod(type, method) ?? throw new MissingMethodException(type.Name, method),
                prefix: prefix == null ? null : new HarmonyMethod(typeof(NativeRunRoute), prefix),
                postfix: postfix == null ? null : new HarmonyMethod(typeof(NativeRunRoute), postfix));
        }
        catch (Exception error) { log.LogWarning("RUN_ROUTE " + type.Name + "." + method + " not patched: " + error.Message); }
    }

    // NativeRunModes.Update, every frame.
    internal static void Update()
    {
        NativeRunBugButton.Update();
        NativeRunCurtain.Update();
        try
        {
            TickStart();
            TickNextBoss();
            TickButtons();
            NativeLooksScreen.Update();
        }
        catch (Exception error)
        {
            if (updateLogged) return;
            updateLogged = true;
            log?.LogError("RUN_ROUTE update failed: " + error);
        }
    }
    private static bool updateLogged;

    // ---- The next-opponent screen is skipped.

    // The client asks for the next boss's card with its Play when the run screen has nothing (left) to choose. A run whose map is
    // next gets an empty mat instead, and the map opens as soon as the screen has settled (NativeRunModes.OpenMapWhenChosen reads
    // MapDue). If the map has not opened after a while, the client's screen is shown after all: Play opens the map from there.
    private const float MapWait = 8f;
    private static AdventureDungeonCrawlPlayMat skippedOn;
    private static string skippedText;
    private static float skippedAt;
    private static bool showingBoss;
    internal static bool MapDue => skippedOn != null;

    private static bool NextBossAsked(AdventureDungeonCrawlPlayMat __instance, string playButtonText)
    {
        if (showingBoss) return true;
        try
        {
            if (!NativeRunModes.MapNext()) return true;
            __instance.ShowEmptyState();
            skippedOn = __instance;
            skippedText = playButtonText;
            skippedAt = Time.realtimeSinceStartup;
            NativeRunModes.Trace("next-opponent screen skipped: the map is next");
            return false;
        }
        catch (Exception error) { log?.LogWarning("RUN_ROUTE next-opponent screen not skipped: " + error.Message); skippedOn = null; return true; }
    }

    private static void TickNextBoss()
    {
        if (ReferenceEquals(skippedOn, null)) return;
        if (skippedOn == null) { skippedOn = null; return; }   // the run screen is gone
        if (Time.realtimeSinceStartup - skippedAt < MapWait) return;
        log?.LogWarning("RUN_ROUTE the map did not open in " + MapWait + " s: the next-opponent screen shows, its Play opens the map");
        ShowSkippedBoss();
    }

    // The map could not be made (NativeRunModes): the screen it stood in for.
    internal static void ShowSkippedBoss()
    {
        NativeRunCurtain.Lift("the map did not open: the run screen shows");
        AdventureDungeonCrawlPlayMat mat = skippedOn;
        skippedOn = null;
        if (mat == null) return;
        showingBoss = true;
        try { mat.ShowNextBoss(skippedText); }
        finally { showingBoss = false; }
    }

    // ---- The way out of each screen.

    // The run's end has played out and the client gives Back: it goes on to the hero picker (NativeRunModes.DisplayBack), and says so.
    private static void RunEndShown(AdventureDungeonCrawlDisplay __instance)
    {
        try
        {
            if (!NativeRunModes.OnRunScreen || NativeRunModes.RunActive || __instance.m_BackButton == null) return;
            __instance.m_BackButton.SetText(NativeStrings.Get("GLOBAL_CONTINUE", "Continue"));
            Hidden(__instance.m_BackButton, false);
        }
        catch (Exception error) { log?.LogWarning("RUN_ROUTE the run's end button: " + error.Message); }
    }

    // The hero picker's Back would step back to the run screen without a run. It leaves for the Modes screen; the standalone game
    // has nowhere to go back to.
    private static bool PickerBackAsked(DeckPickerTrayDisplay __instance, ref bool __result)
    {
        if (!NativeRunModes.OnHeroPicker || !__instance.m_backButton.IsEnabled()) return true;
        __result = !NoHome;
        if (HomeMenu) { NativeRunModes.Trace("hero picker back: home"); NativeUIProbe.Navigate(SceneMgr.Mode.HUB); }
        else if (!Standalone) { NativeRunModes.Trace("hero picker back: modes"); NativeModesMenu.Open(); }
        return false;
    }

    private static GameObject mapBack;
    private static void MapBackReady(Hearthstone.UI.VisualController __0)
    {
        if (HomeMenu) return;   // the map's Back goes home (NativeRunMapProbe.BackOut)
        if (__0 != null && NativeRunMapProbe.RunMapOpen) (mapBack = __0.gameObject).SetActive(false);
    }

    // The map has been drawn (NativeRunMapProbe.StraightLines): with nothing to win, no chest after the last boss.
    internal static void HideChest(global::LettuceMap map)
    {
        if (Standalone && MapChest?.GetValue(map) is GameObject chest && chest != null) chest.SetActive(false);
    }

    // A button the client lays its screen out around: it stays where it is, not drawn. (A clone of it is shown: NativeRunOfferButtons.Create.)
    internal static void Hidden(UIBButton button, bool hidden)
    {
        foreach (Renderer renderer in button.GetComponentsInChildren<Renderer>(true))
            if (renderer.forceRenderingOff != hidden) renderer.forceRenderingOff = hidden;
    }

    private static float buttonsAt;
    private static void TickButtons()
    {
        if (Time.realtimeSinceStartup - buttonsAt < 0.2f) return;
        buttonsAt = Time.realtimeSinceStartup;
        TickPicker();
        if (!NoHome) return;
        if (mapBack != null && mapBack.activeSelf && NativeRunMapProbe.RunMapOpen) mapBack.SetActive(false);
        AdventureDungeonCrawlDisplay display = AdventureDungeonCrawlDisplay.Get();
        if (display != null && display.m_BackButton != null && NativeRunModes.OnRunScreen) Hidden(display.m_BackButton, NativeRunModes.RunActive);
    }

    // ---- Ascension on the hero picker (it was on the next-opponent screen).

    private static DeckPickerTrayDisplay picker;
    private static UIBButton ascension;
    private static float backReady;
    private static bool placed;
    private const float AscensionWidth = 1.6f;

    // The standalone game's Back leads nowhere and Ascension stands in its place. A mode without Ascension has nothing for that place:
    // not drawing Back bares the hole under it (the user, 22/12: "tiene una marca roja y no hay nada"), so Back stays turned off, its
    // blank side up, as the client shows a button it has switched off.
    private static bool PickerPlaceEmpty => NoHome && NativeRunModes.OnHeroPicker && NativeRunModes.Current is { } mode && mode.Remix.MaxAscension == 0;

    private static void PickerBackTurnedOn(ref bool enable)
    {
        try { if (PickerPlaceEmpty) enable = false; }
        catch (Exception error) { log?.LogWarning("RUN_ROUTE the hero picker's Back: " + error.Message); }
    }

    private static void BlankSideUp(UIBButton back)
    {
        if (!back.IsEnabled()) return;
        back.SetEnabled(false);
        back.Flip(false, true);
        log?.LogInfo("RUN_ROUTE no Ascension in this mode: the hero picker's Back shows its blank side");
    }

    // Once the picker is in its place: above Back, or in Back's place in the standalone game.
    private static void TickPicker()
    {
        if (!NativeRunModes.OnHeroPicker || !NativeUIProbe.SceneStill) return;
        DeckPickerTrayDisplay tray = DeckPickerTrayDisplay.Get();
        if (tray == null) return;
        if (picker != tray) { picker = tray; ascension = null; placed = false; backReady = 0; }
        if (PickerPlaceEmpty)
        {
            if (PickerBack?.GetValue(tray) is UIBButton unused && unused != null) BlankSideUp(unused);
            return;
        }
        AdventureScene scene = AdventureScene.Get();
        if (placed || scene == null || scene.IsTransitioning() || !(PickerBack?.GetValue(tray) is UIBButton back) || back == null) return;
        if (NoHome) Hidden(back, true);
        // The client turns Back face up as it switches it on: a copy made before that has ended would keep a tilted face.
        if (!back.IsEnabled()) { backReady = 0; return; }
        if (backReady <= 0) backReady = Time.realtimeSinceStartup;
        if (Time.realtimeSinceStartup - backReady < 0.6f) return;
        placed = true;
        try
        {
            if ((NativeRunModes.Current?.Remix.MaxAscension ?? 0) > 0)
            {
                ascension = NativeRunOfferButtons.Create(back, "SoloStonePickerAscensionButton", PressAscension);
                NativeRunOfferButtons.Place(ascension, back, NoHome ? 0 : 1);
                ascension.gameObject.SetActive(true);
                ascension.SetEnabled(true);
                LabelAscension();
            }
        }
        catch (Exception error) { log?.LogWarning("RUN_ROUTE the Ascension button is not on the hero picker: " + error.Message); }
        if (!NoHome) return;
        foreach (Collider collider in back.GetComponentsInChildren<Collider>(true)) collider.enabled = false;
    }

    private static void LabelAscension()
    {
        RunDefinition definition = NativeRunModes.Current;
        if (ascension == null || definition == null || LocalLadder.Profile == null) return;
        ascension.SetText(RunRemixScreen.AscensionLabel(LocalLadder.Profile.AscensionOf(definition).Next, LocalNativeText.ClientLocale()));
        // remix 9.22 (the user, 9.21: "el botón de ascensión está cookeado", "Ascension 6" read tiny): Back's plate is made for one short
        // word, so the label was shrunk to fit it. The plate is wider instead, and the label reads at its own size.
        var fit = NativeButtonKit.Fit(ascension, AscensionWidth);
        log?.LogInfo("RUN_ROUTE Ascension button " + fit.Detail + (fit.Widened ? " widened x" + AscensionWidth : " not widened") + ", label shrink "
            + NativeButtonKit.LabelShrink(ascension).ToString("0.##", System.Globalization.CultureInfo.InvariantCulture));
    }

    private static void PressAscension()
    {
        NativeRunRemixUI.NextAscension();
        LabelAscension();
    }

    // ---- The standalone game without a home menu: straight in, never the home screen.

    private static bool covering, uncovering;
    private static float coverSince, homeSince;
    private static int homeTries;

    // The loading screen stays up over what loads behind it (NativeUIProbe.Navigate and Update).
    internal static bool KeepsSplash => covering && !uncovering;
    // The standalone game is passing through the home screen, which is nobody's first screen (NativeLoadingScreen).
    internal static bool OnItsWay => NoHome && homeTries < RunRouteRules.HomeTries && SceneMgr.Get().GetMode() == SceneMgr.Mode.HUB;

    private static void TickStart()
    {
        if (!NoHome) return;
        if (coverSince <= 0) coverSince = Time.realtimeSinceStartup;
        SceneMgr.Mode mode = SceneMgr.Get().GetMode();
        bool still = NativeUIProbe.SceneStill;
        if (covering && SplashScreen.Get() == null) covering = uncovering = false;
        if (KeepsSplash)
        {
            bool arrived = still && (mode == SceneMgr.Mode.ADVENTURE || mode == SceneMgr.Mode.LETTUCE_MAP);
            bool dialog = DialogManager.Get()?.ShowingDialog() == true;
            if (RunRouteRules.Uncovers(arrived, dialog, false, Time.realtimeSinceStartup - coverSince)) Uncover(arrived ? "the first screen is ready" : dialog ? "a dialog is up" : "it took too long");
        }
        if (mode == SceneMgr.Mode.ADVENTURE || mode == SceneMgr.Mode.LETTUCE_MAP || mode == SceneMgr.Mode.GAMEPLAY)
        {
            if (still && !KeepsSplash) homeTries = 0;
            homeSince = 0;
            return;
        }
        bool idle = still && mode == SceneMgr.Mode.HUB && NativeRunModes.Enabled && NativeUIProbe.HomeFree;
        if (!idle) { homeSince = 0; return; }
        if (homeSince <= 0) { homeSince = Time.realtimeSinceStartup; return; }
        if (Time.realtimeSinceStartup - homeSince < 0.3f) return;
        homeSince = 0;
        if (!RunRouteRules.LeavesHome(Standalone, idle, homeTries)) return;
        homeTries++;
        NativeRunModes.Trace("standalone: the home screen is left for the run (" + homeTries + ")");
        NativeRunModes.Open();
    }

    internal static void Uncover(string why)
    {
        if (!KeepsSplash) return;
        uncovering = true;
        log?.LogInfo("RUN_ROUTE the loading screen goes: " + why);
        SplashScreen splash = SplashScreen.Get();
        if (splash == null) { covering = false; return; }
        try { NativeUIProbe.HideSplash(splash); }
        catch (Exception error) { log?.LogError("RUN_ROUTE the loading screen is removed at once: " + error.Message); UnityEngine.Object.Destroy(splash.gameObject); }
    }
}
