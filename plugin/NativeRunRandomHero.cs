using System;
using System.Collections.Generic;
using System.Linq;
using BepInEx.Logging;
using HarmonyLib;
using UnityEngine;

// remix #828: a "Random" button on the run's hero picker (the adventure's "Choose Your Hero" screen). Two trays show it: the
// Dungeon Run (adventure 414, MISSION_DECK_PICKER) loads AdventureMissionDeckPickerDisplay, whose tray is the class-hero
// DeckPickerTrayDisplay (the client logs "No guest heroes were found for adventure: 414"); a guest-hero run (Monster Hunt)
// uses GuestHeroPickerTrayDisplay. Both override SelectHero and InitHeroPickerButtons, so each tray's own override is hooked.
// The button sits on the empty plate under the hero grid: the tray's own collection button (m_collectionButton), which the
// hero picker leaves hidden. That button is reused: its text is set, it is shown and its click is rewired, and it keeps its
// own place, scale and chrome (aligned to its parent as the client's own buttons are). With no such button, the back button
// is cloned and put under the grid. Its click selects a random playable hero exactly as a click on the hero does:
// SelectHero(button, true), the call OnHeroButtonReleased makes, dispatched to the tray's own override.
internal static class NativeRunRandomHero
{
    private static ManualLogSource log;
    private static readonly System.Random Dice = new System.Random();
    private static readonly System.Reflection.FieldInfo Collection = AccessTools.Field(typeof(AbsDeckPickerTrayDisplay), "m_collectionButton");
    private static readonly System.Reflection.FieldInfo Back = AccessTools.Field(typeof(AbsDeckPickerTrayDisplay), "m_backButton");
    private static readonly System.Reflection.FieldInfo Heroes = AccessTools.Field(typeof(AbsDeckPickerTrayDisplay), "m_heroButtons");
    private static readonly System.Reflection.FieldInfo Selected = AccessTools.Field(typeof(AbsDeckPickerTrayDisplay), "m_selectedHeroButton");
    // remix 8.35: the random pick starts the run at once, through the tray's own Play button (whatever callback the picker set).
    private static readonly System.Reflection.FieldInfo PlayButtonField = AccessTools.Field(typeof(AbsDeckPickerTrayDisplay), "m_playButton");
    // The base virtuals: Invoke dispatches to the tray's override (DeckPickerTrayDisplay or GuestHeroPickerTrayDisplay).
    private static readonly System.Reflection.MethodInfo SelectHero = AccessTools.Method(typeof(AbsDeckPickerTrayDisplay), "SelectHero", new[] { typeof(HeroPickerButton), typeof(bool) });
    private static readonly System.Reflection.MethodInfo Playable = AccessTools.Method(typeof(AbsDeckPickerTrayDisplay), "IsHeroPlayable", new[] { typeof(HeroPickerButton) });
    private static UIBButton button;
    private static AbsDeckPickerTrayDisplay shownTray;
    private static bool placedLogged;
    // Each reason a picker was skipped for is logged once.
    private static readonly HashSet<string> skipsLogged = new HashSet<string>(StringComparer.Ordinal);

    internal static void Install(Harmony harmony, ManualLogSource logger)
    {
        log = logger;
        try
        {
            if (Collection == null || Back == null || Heroes == null || Selected == null || SelectHero == null || Playable == null || PlayButtonField == null)
                throw new MissingMemberException("AbsDeckPickerTrayDisplay members");
            foreach (var (tray, after) in new[] {
                (typeof(DeckPickerTrayDisplay), nameof(DeckShown)), (typeof(GuestHeroPickerTrayDisplay), nameof(GuestShown)) })
                foreach (string method in new[] { "SelectHero", "InitHeroPickerButtons" })
                    harmony.Patch(AccessTools.DeclaredMethod(tray, method) ?? throw new MissingMethodException(tray.Name, method),
                        postfix: new HarmonyMethod(typeof(NativeRunRandomHero), after));
            log.LogInfo("RUN_RANDOM_HERO hooks installed");
        }
        catch (Exception error) { log.LogWarning("RUN_RANDOM_HERO unavailable: " + error.Message); }
        try
        {
            harmony.Patch(AccessTools.DeclaredMethod(typeof(AbsDeckPickerTrayDisplay), "UpdateValidHeroClasses") ?? throw new MissingMethodException("AbsDeckPickerTrayDisplay", "UpdateValidHeroClasses"),
                postfix: new HarmonyMethod(typeof(NativeRunRandomHero), nameof(RunClasses)));
        }
        catch (Exception error) { log.LogWarning("RUN_CLASSES unavailable: the picker shows the client's nine heroes (" + error.Message + ")"); }
    }

    // The client's Dungeon Run scenario leaves Demon Hunter and Death Knight out of its hero picker (ClassExclusions). A run whose
    // data has them puts them back, after the client's nine; the tray has its own layout for each number of heroes, eleven included.
    private static void RunClasses(List<TAG_CLASS> ___m_validClasses)
    {
        try
        {
            if (Skip() != null) return;
            var definition = RunCatalog.ForAdventure((int)AdventureConfig.Get().GetSelectedAdventure());
            foreach (string name in Missing(definition.Classes.Select(c => c.Class), ___m_validClasses.Select(c => c.ToString())))
                if (Enum.TryParse(name, out TAG_CLASS cls)) ___m_validClasses.Add(cls);
        }
        catch (Exception error) { log?.LogWarning("RUN_CLASSES not added: " + error.Message); }
    }

    // The run's classes the picker does not show, in the run's order.
    internal static IEnumerable<string> Missing(IEnumerable<string> run, IEnumerable<string> shown) => run.Except(shown).ToList();

    // The label in the client's language.
    internal static string Label(string locale) => locale != null && locale.StartsWith("es", StringComparison.Ordinal) ? "Al azar" : "Random";

    // The index of a random entry of `count` other than `current` when there is another; -1 with none.
    internal static int Pick(int count, int current, System.Random dice)
    {
        if (count <= 0) return -1;
        if (count == 1) return 0;
        int pick = dice.Next(count - (current >= 0 && current < count ? 1 : 0));
        return current >= 0 && current < count && pick >= current ? pick + 1 : pick;
    }

    // The Dungeon Run's class-hero picker; DeckPickerTrayDisplay is also Play's deck picker, which Skip leaves alone.
    private static void DeckShown(DeckPickerTrayDisplay __instance) => Shown(__instance);

    // A guest-hero run's picker.
    private static void GuestShown(GuestHeroPickerTrayDisplay __instance) => Shown(__instance);

    private static void Shown(AbsDeckPickerTrayDisplay tray)
    {
        try
        {
            string skip = Skip();
            if (skip != null)
            {
                if (skipsLogged.Add(tray.GetType().Name + ": " + skip)) log?.LogInfo("RUN_RANDOM_HERO not shown on " + tray.GetType().Name + ": " + skip);
                return;
            }
            Ensure(tray);
        }
        catch (Exception error) { log?.LogWarning("RUN_RANDOM_HERO button not placed: " + error.Message); }
    }

    // Why the picker on screen is not a run's hero picker, or null when it is.
    private static string Skip()
    {
        if (!NativeRunModes.Enabled) return "no run mode is enabled";
        var mode = SceneMgr.IsInitialized() ? SceneMgr.Get().GetMode() : SceneMgr.Mode.INVALID;
        if (mode != SceneMgr.Mode.ADVENTURE) return "scene " + mode + " is not the adventure scene";
        var config = AdventureConfig.Get();
        if (config == null) return "no adventure config";
        var adventure = config.GetSelectedAdventure();
        if (RunCatalog.ForAdventure((int)adventure) == null) return "adventure " + adventure + " (" + (int)adventure + ") has no run mode";
        if (!NativeRunModes.OnRunScreen) return "adventure " + adventure + " is not a visible run mode";
        return null;
    }

    private static void Ensure(AbsDeckPickerTrayDisplay tray)
    {
        shownTray = tray;
        var plate = Collection.GetValue(tray) as UIBButton;
        var back = Back.GetValue(tray) as UIBButton;
        if (button == null || button.gameObject == null || (plate != null && button != plate))
        {
            if (plate != null)
            {
                button = plate;
                button.ClearEventListeners();
                button.AddEventListener(UIEventType.RELEASE, _ => { NativeRunOfferButtons.Click(); Press(); });
                log.LogInfo("RUN_RANDOM_HERO button placed on " + Path(plate.transform) + " at " + plate.transform.position + " (local " + plate.transform.localPosition
                    + ", lossy scale " + plate.transform.lossyScale + ")");
            }
            else
            {
                if (back == null) throw new InvalidOperationException("no collection or back button on the tray");
                button = NativeRunOfferButtons.Create(back, "SoloStoneRandomHeroButton", Press);
                PlaceUnderGrid(tray, back);
                log.LogWarning("RUN_RANDOM_HERO plate not found (m_collectionButton is null): button cloned from " + Path(back.transform)
                    + " (lossy scale " + back.transform.lossyScale + ") and placed under the grid at " + button.transform.position);
            }
        }
        button.SetText(Label(LocalNativeText.ClientLocale()));
        button.gameObject.SetActive(true);
        button.SetEnabled(true);
        // remix 8.47 (the user: the button shows only its grey base): the collection button is a flip button. On a hero picker the
        // tray disables it (SetCollectionButtonEnabled(false): ShouldShowCollectionButton is false while choosing a hero), which
        // also turns its root face down (UIBButton.Flip: m_RootObject rotated by m_DisabledRotation), so only the grey back of the
        // plate showed, its face (the text) turned away. SetEnabled does not flip it back: Flip(true) does, at once.
        FaceUp(button);
        if (!placedLogged && plate != null && !plate.gameObject.activeInHierarchy)
            log.LogWarning("RUN_RANDOM_HERO plate " + Path(plate.transform) + " is inactive in the hierarchy (a parent is hidden), scale " + plate.transform.lossyScale);
        placedLogged = true;
    }

    // The button's face turned to the player (UIBButton.Flip), logged when it was turned away (once per change).
    private static string faceLogged;

    private static void FaceUp(UIBButton face)
    {
        GameObject root = face.m_RootObject;
        string before = root == null ? "no root object" : root.transform.localEulerAngles.ToString();
        face.Flip(true, true);
        string after = root == null ? "no root object" : root.transform.localEulerAngles.ToString();
        string line = root == null ? "has no root object to flip (" + Path(face.transform) + ")"
            : "face up: root " + Path(root.transform) + " rotation " + before + (before != after ? " -> " + after : " (already face up)")
                + ", " + root.GetComponentsInChildren<Renderer>(false).Length + " renderer(s) shown";
        if (line == faceLogged) return;
        faceLogged = line;
        log?.LogInfo("RUN_RANDOM_HERO button " + line);
    }

    // Fallback: the back button's clone goes under the lowest hero button, centred on the grid.
    private static void PlaceUnderGrid(AbsDeckPickerTrayDisplay tray, UIBButton back)
    {
        var heroes = Heroes.GetValue(tray) as List<HeroPickerButton>;
        if (heroes == null || heroes.Count == 0) return;
        Camera camera = CameraUtils.FindFirstByLayerMask(1 << back.gameObject.layer);
        if (camera == null) return;
        float lowest = heroes.Min(h => camera.WorldToScreenPoint(h.transform.position).y);
        float middle = heroes.Average(h => camera.WorldToScreenPoint(h.transform.position).x);
        Rect rect = NativeRematchUI.ScreenRect(camera, back.gameObject);
        Vector3 at = camera.WorldToScreenPoint(back.transform.position);
        button.transform.position = camera.ScreenToWorldPoint(new Vector3(middle, lowest - rect.height * 2.2f, at.z));
    }

    private static void Press()
    {
        try
        {
            AbsDeckPickerTrayDisplay tray = shownTray;
            if (tray == null) tray = DeckPickerTrayDisplay.Get();
            if (tray == null) tray = GuestHeroPickerTrayDisplay.Get();
            if (tray == null || !(Heroes.GetValue(tray) is List<HeroPickerButton> all)) return;
            var open = all.Where(h => h != null && !h.IsLocked() && (bool)Playable.Invoke(tray, new object[] { h })).ToList();
            int pick = Pick(open.Count, open.IndexOf(Selected.GetValue(tray) as HeroPickerButton), Dice);
            if (pick < 0) { log.LogInfo("RUN_RANDOM_HERO no hero to pick"); return; }
            SelectHero.Invoke(tray, new object[] { open[pick], true });
            log.LogInfo("RUN_RANDOM_HERO picked " + Traverse.Create(open[pick]).Field("m_heroClass").GetValue());
            // The user asked (13/12) that the random button leaves no second thought: it presses Play itself.
            tray.StartCoroutine(PlayWhenReady(tray));
        }
        catch (Exception error) { log?.LogError("RUN_RANDOM_HERO pick failed: " + error); }
    }

    // Waits for the tray to enable its Play button after the pick (the hero's selection animates), then releases it once, as a
    // click would. Gives up after 5 seconds and leaves the choice to the user.
    private static System.Collections.IEnumerator PlayWhenReady(AbsDeckPickerTrayDisplay tray)
    {
        float until = Time.realtimeSinceStartup + 5f;
        while (Time.realtimeSinceStartup < until)
        {
            yield return null;
            if (tray == null) yield break;
            var play = PlayButtonField.GetValue(tray) as PlayButton;
            if (play != null && play.gameObject.activeInHierarchy && play.IsEnabled())
            {
                log.LogInfo("RUN_RANDOM_HERO starts the run");
                play.TriggerRelease();
                yield break;
            }
        }
        log.LogWarning("RUN_RANDOM_HERO the Play button never got ready; the hero stays picked");
    }

    private static string Path(Transform t)
    {
        var parts = new List<string>();
        for (; t != null; t = t.parent) parts.Add(t.name);
        parts.Reverse();
        return string.Join("/", parts);
    }
}
