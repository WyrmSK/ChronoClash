using System;
using System.Collections.Generic;
using System.Linq;
using BepInEx.Logging;
using HarmonyLib;
using UnityEngine;

// Remix spike (remix/spikes/client-card-overrides.md, part B): Reroll and Skip on the Dungeon Run screen while it shows an
// offer (loot, passive or active treasure, single card pick, card removal: every offer uses the same three option slots).
// Not live-tested.
//
// Look: both buttons are clones of the screen's own Back (the NativeRematchUI pattern: same plate, frame and font;
// NativeButtonKit.Fit sizes the plate to the label), stacked above Back, or from
// Back's own place up in the standalone game, which does not draw it (RunRouteRules.OfferButtonSlots). The clone has no click sound of its own (UIBButton
// plays none; Back's came from its listeners): Create plays the client's Small_Click, as the client's dialogs do. Labels are the client's own strings
// (GLOBAL_SKIP, GLUE_BACON_REROLL), so they follow the client's language. Skip acts at once, with no confirm popup.
//
// Shown only while the play mat is in SHOWING_OPTIONS for a run mode's key, and only the buttons the run side allows.
// A press goes to the plugin directly (no save write from the client): the run side changes the run and saves it, the
// plugin serves the run's save values again (NativeRunModes.Serve, as for a client request), and the display re-reads
// them (its own SetPlayMatStateFromGameSaveData): a reroll fills the same three slots again; a skip leaves no offer, so the
// display shows the next offer or the next boss with Play. Since remix 8.6 the options on screen first play out with the
// client's own outro (NativeRunRemixUI.ReplaceOffer), so the new ones come in with their intro.
//
// Nothing shows until the run side sets Actions. Wiring (plugin/Runs and NativeRunModes, not done here):
//   NativeRunOfferButtons.Actions = new NativeRunOfferButtons.RunOfferActions {
//       RerollsLeft = () => engine.RerollsLeft(run),                // 0: Reroll is grey if Rerolls, else hidden
//       Rerolls     = () => engine.OfferTakesRerolls(run),
//       Reroll      = () => { profile.RerollRunOffer(engine); return true; },
//       CanSkip     = () => run.Offer != null,                     // false hides Skip
//       Skip        = () => { profile.SkipRunReward(engine); return true; },
//   };
internal static class NativeRunOfferButtons
{
    internal sealed class RunOfferActions
    {
        internal Func<int> RerollsLeft;
        // Whether this kind of offer has rerolls at all: with none left its button stays, grey.
        internal Func<bool> Rerolls;
        internal Func<bool> Reroll;
        internal Func<bool> CanSkip;
        internal Func<bool> Skip;
        // The current offer's kind (RunRewardKind by name), for Skip's label; null when unknown.
        internal Func<string> OfferKind;
    }

    internal static RunOfferActions Actions;

    private static ManualLogSource log;
    private static UIBButton rerollButton, skipButton;
    // remix 8.11/8.12: the run's store screens (NativeRunShopScreen) move and relabel Reroll and Skip while the store is on
    // screen; the next offer's StateSet places and labels them again.
    internal static UIBButton RerollButton => rerollButton;
    internal static UIBButton SkipButton => skipButton;
    // remix UI v2: the visit screens (NativeRunVisitKit) draw their own Leave and Reroll on the mock-up's grid; they press these.
    internal static void PressSkip() => DoSkip();
    internal static void PressReroll() => DoReroll();
    private static bool busy;
    private static readonly System.Reflection.FieldInfo ServerKey = AccessTools.Field(typeof(AdventureDungeonCrawlDisplay), "m_gameSaveDataServerKey");
    private static readonly System.Reflection.MethodInfo Refresh = AccessTools.Method(typeof(AdventureDungeonCrawlDisplay), "SetPlayMatStateFromGameSaveData");

    private static string RerollLabel => NativeStrings.Get("GLUE_BACON_REROLL", "Reroll");
    // On the anomaly choice (remix.8.3) Skip says what declining does: "Sin anomalía" / "No anomaly".
    // On the run shop (remix 8.5) it leaves the shop: "Salir de la tienda" / "Leave the shop".
    private static string SkipLabel
    {
        get
        {
            string kind = Safe(() => Actions?.OfferKind?.Invoke(), null);
            return kind == "Anomaly" ? RunRemixScreen.NoAnomalyLabel(LocalNativeText.ClientLocale())
                : kind == "Training" ? RunRemixScreen.KeepPowerLabel(LocalNativeText.ClientLocale())
                : kind == "Shop" ? NativeRunShop.LeaveLabel() : NativeStrings.Get("GLOBAL_SKIP", "Skip");
        }
    }

    internal static void Install(Harmony harmony, ManualLogSource logger)
    {
        log = logger;
        try
        {
            if (ServerKey == null || Refresh == null) throw new MissingMemberException("AdventureDungeonCrawlDisplay", ServerKey == null ? "m_gameSaveDataServerKey" : "SetPlayMatStateFromGameSaveData");
            harmony.Patch(AccessTools.Method(typeof(AdventureDungeonCrawlPlayMat), "SetPlayMatState")
                ?? throw new MissingMethodException("AdventureDungeonCrawlPlayMat", "SetPlayMatState"),
                postfix: new HarmonyMethod(typeof(NativeRunOfferButtons), nameof(StateSet)));
            harmony.Patch(AccessTools.Method(typeof(AdventureDungeonCrawlDisplay), "OnRewardOptionSelected")
                ?? throw new MissingMethodException("AdventureDungeonCrawlDisplay", "OnRewardOptionSelected"),
                postfix: new HarmonyMethod(typeof(NativeRunOfferButtons), nameof(OptionChosen)));
            log.LogInfo("RUN_OFFER_BUTTONS hooks installed");
        }
        catch (Exception error) { log.LogWarning("RUN_OFFER_BUTTONS unavailable: " + error.Message); }
    }

    private static void StateSet(AdventureDungeonCrawlPlayMat.PlayMatState state)
    {
        try
        {
            bool offer = state == AdventureDungeonCrawlPlayMat.PlayMatState.SHOWING_OPTIONS && RunScreen();
            int rerolls = offer ? Safe(() => Actions.RerollsLeft?.Invoke() ?? 0, 0) : 0;
            bool skip = offer && Actions.Skip != null && Safe(() => Actions.CanSkip?.Invoke() ?? false, false);
            UIBButton back = AdventureDungeonCrawlDisplay.Get()?.m_BackButton;
            // remix UI v2: a shop, lab or event visit has its own Leave and Reroll on its grid.
            if (offer && NativeRunShop.IsOpen && !NativeRunVisitScreens.FellBack) { HideAll(); return; }
            bool reroll = offer && Actions.Reroll != null && (rerolls > 0 || Safe(() => Actions.Rerolls?.Invoke() ?? false, false));
            var (skipSlot, rerollSlot) = RunRouteRules.OfferButtonSlots(NativeRunRoute.Standalone, skip, reroll);
            skipButton = Show(skipButton, skip, back, "SoloStoneRunSkipButton", SkipLabel, skipSlot, DoSkip);
            rerollButton = Show(rerollButton, reroll, back, "SoloStoneRunRerollButton",
                RerollLabel + " (" + rerolls + ")", rerollSlot, DoReroll);
            if (!reroll) return;
            NativeRunClassicKit.Tint(rerollButton, rerolls > 0 ? null : "RunUsed", rerolls > 0 ? Color.white : NativeRunScreenFrame.Used);
            if (rerolls <= 0) rerollButton.SetEnabled(false);
        }
        catch (Exception error) { log?.LogWarning("RUN_OFFER_BUTTONS show failed: " + error.Message); HideAll(); }
    }

    // A choice hides the buttons until the next offer shows them again. A click the client refused (the offer is still up
    // and no choice is under way) leaves them.
    private static void OptionChosen(AdventureDungeonCrawlDisplay __instance)
    {
        try
        {
            AdventureDungeonCrawlPlayMat mat = __instance == null ? null : __instance.m_playMat;
            if (!NativeRunRemixUI.Choosing && mat != null && mat.GetPlayMatState() == AdventureDungeonCrawlPlayMat.PlayMatState.SHOWING_OPTIONS) return;
        }
        catch (Exception) { }
        HideAll();
    }

    // A visit that fell back to the client's offer screen (NativeRunVisitScreens.FallBack): Skip and Reroll above Back again.
    internal static void ShowNow() => StateSet(AdventureDungeonCrawlPlayMat.PlayMatState.SHOWING_OPTIONS);

    internal static void HideAll()
    {
        if (rerollButton != null) rerollButton.gameObject.SetActive(false);
        if (skipButton != null) skipButton.gameObject.SetActive(false);
    }

    private static bool RunScreen() => Actions != null && AdventureDungeonCrawlDisplay.Get() != null
        && NativeRunModes.OwnsKey((GameSaveKeyId)ServerKey.GetValue(null));

    private static T Safe<T>(Func<T> read, T fallback)
    {
        try { return read(); } catch (Exception) { return fallback; }
    }

    private static UIBButton Show(UIBButton button, bool shown, UIBButton back, string name, string label, int slot, Action press)
    {
        if (!shown || back == null)
        {
            if (button != null) button.gameObject.SetActive(false);
            return button;
        }
        if (button == null || button.transform.parent != back.transform.parent)
        {
            if (button != null) UnityEngine.Object.Destroy(button.gameObject);
            button = Create(back, name, press);
        }
        button.SetText(label);
        NativeButtonKit.Fit(button, 1f);   // the label changed: size the plate again
        Place(button, back, slot);
        button.gameObject.SetActive(true);
        button.SetEnabled(!busy);
        return button;
    }

    internal static UIBButton Create(UIBButton back, string name, Action press)
    {
        UIBButton clone = null;
        try
        {
            clone = UnityEngine.Object.Instantiate(back, back.transform.parent);
            clone.name = name;
            clone.ClearEventListeners();
            NativeRunRoute.Hidden(clone, false);   // the standalone game's Back is there but not drawn
            NativeButtonKit.FitOrThrow(clone);
            clone.AddEventListener(UIEventType.RELEASE, _ => { Click(); press(); });
            log?.LogInfo("RUN_OFFER_BUTTONS " + name + " created");
            return clone;
        }
        catch
        {
            if (clone != null) UnityEngine.Object.Destroy(clone.gameObject);
            throw;
        }
    }

    // The client's own button click (BattlegroundsInviteDialog, FriendlyChallengeDialog:
    // SoundManager.Get().LoadAndPlay("Small_Click...")). AssetReference's assembly is not referenced, so by reflection:
    // SoundManager.LoadAndPlay(AssetReference) and AssetReference's conversion from a string.
    private const string ClickSound = "Small_Click.prefab:2a1c5335bf08dc84eb6e04fc58160681";
    private static readonly System.Reflection.MethodInfo LoadAndPlay = typeof(SoundManager).GetMethods()
        .FirstOrDefault(m => m.Name == "LoadAndPlay" && m.GetParameters().Length == 1 && m.GetParameters()[0].ParameterType.Name == "AssetReference");
    private static readonly System.Reflection.MethodInfo ToAsset = LoadAndPlay?.GetParameters()[0].ParameterType.GetMethods()
        .FirstOrDefault(m => m.Name == "op_Implicit" && m.IsStatic && m.GetParameters().Length == 1 && m.GetParameters()[0].ParameterType == typeof(string));

    internal static void Click() => Play(ClickSound);

    /// <summary>One of the client's own sounds, by its asset's name.</summary>
    internal static void Play(string asset)
    {
        try
        {
            SoundManager sounds = SoundManager.Get();
            if (sounds == null || LoadAndPlay == null || ToAsset == null) return;
            LoadAndPlay.Invoke(sounds, new[] { ToAsset.Invoke(null, new object[] { asset }) });
        }
        catch (Exception error) { log?.LogWarning("RUN_OFFER_BUTTONS sound not played, " + asset + ": " + error.Message); }
    }

    internal static float Step(UIBButton back, float height) =>
        RunRouteRules.SlotStep(height, NativeButtonKit.FrameMarginOf(back)?.Vertical ?? height * RunRouteRules.FrameVertical);

    // `slot` places above Back, frame on frame (RunRouteRules.SlotStep).
    internal static void Place(UIBButton button, UIBButton back, int slot)
    {
        Camera camera = CameraUtils.FindFirstByLayerMask(1 << back.gameObject.layer);
        Rect rect = camera == null ? Rect.zero : NativeRematchUI.ScreenRect(camera, back.gameObject);
        button.transform.localRotation = back.transform.localRotation;
        button.transform.localScale = back.transform.localScale;
        if (rect.height <= 0) { button.transform.localPosition = back.transform.localPosition; return; }
        Vector3 from = camera.WorldToScreenPoint(back.transform.position);
        float step = Step(back, rect.height);
        // In Back's own place (slot 0) it stands a touch nearer, so that a click lands on it and not on the Back it covers.
        // Straight towards the camera, never along the line of sight: the screen is still sliding in from far aside when an offer is the
        // first thing it shows, and along that slant line Reroll ended half a button to the right of its socket (the user, 20/12).
        button.transform.position = camera.ScreenToWorldPoint(from + new Vector3(0, step * slot, 0))
            - (slot == 0 ? camera.transform.forward * (from.z * 0.003f) : Vector3.zero);
    }

    private static void DoReroll() => Run("reroll", () => Actions?.Reroll?.Invoke() == true);

    // Skip acts at once, with no confirm popup (user, 2026-12-05: loot is 3 single picks per round, and the popup got in the way).
    private static void DoSkip() => Run("skip", () => Actions?.Skip?.Invoke() == true);

    private static void Run(string what, Func<bool> change)
    {
        // A chosen option is still playing out: the next offer comes on its own.
        if (busy || NativeRunRemixUI.Choosing) return;
        busy = true;
        try
        {
            AdventureDungeonCrawlDisplay display = AdventureDungeonCrawlDisplay.Get();
            var key = (GameSaveKeyId)ServerKey.GetValue(null);
            if (display == null || !NativeRunModes.OwnsKey(key)) return;
            rerollButton?.SetEnabled(false); skipButton?.SetEnabled(false);
            if (!change()) { log?.LogInfo("RUN_OFFER_BUTTONS " + what + " refused by the run"); return; }
            NativeRunModes.Serve(key, GameSaveDataManager.Get().ApplyGameSaveDataUpdate);
            busy = false;   // the next offer's StateSet shows the buttons again, enabled
            // remix 8.9: leaving a visit of the run map goes back to the map instead of showing the run screen again.
            if (what == "skip" && NativeRunModes.OpenMapAfterVisit()) { log?.LogInfo("RUN_OFFER_BUTTONS skip: back to the map"); return; }
            // The options play out first, then the next offer comes in; with no offer on screen, it shows at once.
            if (!NativeRunRemixUI.ReplaceOffer(display, what)) Refresh.Invoke(display, null);
            log?.LogInfo("RUN_OFFER_BUTTONS " + what + " done");
        }
        catch (Exception error) { log?.LogError("RUN_OFFER_BUTTONS " + what + " failed: " + error); }
        finally
        {
            busy = false;
            if (rerollButton != null && rerollButton.gameObject.activeSelf) rerollButton.SetEnabled(Safe(() => Actions?.RerollsLeft?.Invoke() ?? 0, 0) > 0);
            if (skipButton != null && skipButton.gameObject.activeSelf) skipButton.SetEnabled(true);
        }
    }
}
