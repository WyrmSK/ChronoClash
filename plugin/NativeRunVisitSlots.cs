using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using BepInEx.Logging;
using HarmonyLib;
using UnityEngine;
using Mock = RunVisitLayout.Box;
using ScreenBox = RunVisitLayout.Box;

// remix UI v2: the play mat's option slots on the visit screens. The play mat has three (AdventureDungeonCrawlRewardOption);
// the shop's counter shows six cards, so before the client fills the slots (ShowTreasureOptions) the slots it lacks are
// cloned from its own, set up as the play mat sets up its three (Initalize, the display's choice callback), and handed to it
// in its own list: the client fills, shows, plays out and flies them as its own. On an offer of three or fewer the clones
// leave the list again.
// Each visit screen says where each slot goes (a mock-up box, RunVisitLayout): the slot is moved and scaled so its card
// lands on that box, as soon as the client shows the options (the first time a card has loaded the scale is measured,
// then kept); off the visit every slot goes back where the client had it. Log lines start RUN_VISIT_UI. Not live-tested.
internal static class NativeRunVisitSlots
{
    private static ManualLogSource log;
    private static readonly System.Reflection.FieldInfo RewardOptions = AccessTools.Field(typeof(AdventureDungeonCrawlPlayMat), "m_rewardOptions");
    private static readonly System.Reflection.FieldInfo CrawlData = AccessTools.Field(typeof(AdventureDungeonCrawlPlayMat), "m_dungeonCrawlData");
    private static readonly System.Reflection.FieldInfo BigCard = AccessTools.Field(typeof(AdventureDungeonCrawlRewardOption), "m_bigCardActor");
    private static readonly System.Reflection.MethodInfo Selected = AccessTools.Method(typeof(AdventureDungeonCrawlDisplay), "OnRewardOptionSelected");
    private static readonly List<AdventureDungeonCrawlRewardOption> clones = new List<AdventureDungeonCrawlRewardOption>();
    private static readonly Dictionary<AdventureDungeonCrawlRewardOption, KeyValuePair<Vector3, Vector3>> homes = new Dictionary<AdventureDungeonCrawlRewardOption, KeyValuePair<Vector3, Vector3>>();
    // Card height on screen per unit of slot scale, measured on the first card that loaded (pixels at this screen size).
    private static float cardPerScale;
    private static int round;

    // Where each slot of the page goes (by option index), null when no visit screen is up; set by the screen on show.
    internal static Func<int, Mock?> Where;

    internal static void Install(Harmony harmony, ManualLogSource logger)
    {
        log = logger;
        try
        {
            var show = AccessTools.Method(typeof(AdventureDungeonCrawlPlayMat), "ShowTreasureOptions")
                ?? throw new MissingMethodException("AdventureDungeonCrawlPlayMat", "ShowTreasureOptions");
            if (RewardOptions == null || CrawlData == null || BigCard == null || Selected == null)
                throw new MissingMemberException("AdventureDungeonCrawlPlayMat/RewardOption", "m_rewardOptions/m_dungeonCrawlData/m_bigCardActor/OnRewardOptionSelected");
            harmony.Patch(show, prefix: new HarmonyMethod(typeof(NativeRunVisitSlots), nameof(BeforeShow)),
                postfix: new HarmonyMethod(typeof(NativeRunVisitSlots), nameof(AfterShow)) { priority = Priority.Last });
            // A loot offer (never a visit) uses the same slots: they are put back first.
            var loot = AccessTools.Method(typeof(AdventureDungeonCrawlPlayMat), "ShowLootOptions");
            if (loot != null) harmony.Patch(loot, prefix: new HarmonyMethod(typeof(NativeRunVisitSlots), nameof(BeforeLoot)));
            log.LogInfo(NativeRunVisitKit.Tag + " slots installed");
        }
        catch (Exception error) { log.LogWarning(NativeRunVisitKit.Tag + " slots unavailable (three slots, the client's places): " + error.Message); }
    }

    private static void BeforeLoot(AdventureDungeonCrawlPlayMat __instance)
    {
        try { Restore(__instance); } catch (Exception) { }
    }

    internal static List<AdventureDungeonCrawlRewardOption> Options(AdventureDungeonCrawlPlayMat mat) =>
        mat == null ? new List<AdventureDungeonCrawlRewardOption>() : (RewardOptions.GetValue(mat) as List<AdventureDungeonCrawlRewardOption>) ?? new List<AdventureDungeonCrawlRewardOption>();

    internal static Actor CardOf(AdventureDungeonCrawlRewardOption option) => option == null ? null : BigCard.GetValue(option) as Actor;

    // The option showing page entry `index`, when it is on screen.
    internal static AdventureDungeonCrawlRewardOption Slot(AdventureDungeonCrawlPlayMat mat, int index) =>
        Options(mat).FirstOrDefault(o => o != null && o.gameObject.activeInHierarchy && SafeIndex(o) == index);

    // A choice made from our own piece (an option plate, a deck row, Disenchant's button): as a click on the card itself,
    // the display's choice (the plugin's BeforeChoice asks with the popup first).
    internal static bool Choose(AdventureDungeonCrawlDisplay display, int index)
    {
        try
        {
            AdventureDungeonCrawlRewardOption option = display == null ? null : Slot(display.m_playMat, index);
            if (option == null || NativeRunRemixUI.Choosing) { log?.LogInfo(NativeRunVisitKit.Tag + " choice " + (index + 1) + " not on screen"); return false; }
            NativeRunOfferButtons.Click();
            Selected.Invoke(display, new object[] { option.GetOptionData() });
            return true;
        }
        catch (Exception error) { log?.LogWarning(NativeRunVisitKit.Tag + " choice " + (index + 1) + " failed: " + error.Message); return false; }
    }

    private static int SafeIndex(AdventureDungeonCrawlRewardOption option)
    {
        try { return option.GetOptionData().index; } catch (Exception) { return -1; }
    }

    // ---- Six slots for a page of six (a visit's offer only).

    private static void BeforeShow(AdventureDungeonCrawlPlayMat __instance, List<long> __0)
    {
        try
        {
            var options = Options(__instance);
            int want = __0?.Count ?? 0;
            offered = want;
            bool visit = NativeRunShop.IsOpen && !NativeRunVisitScreens.FellBack;
            clones.RemoveAll(c => c == null);
            // Off a visit: the slots back where the client had them (nothing is flying now), the clones out.
            if (!visit) { Restore(__instance); return; }
            log?.LogInfo(NativeRunVisitKit.Tag + " slots: the client shows " + want + " options (" + options.Count + " slots)");
            if (want <= 3)
            {
                foreach (var clone in clones.Where(options.Contains).ToList()) { options.Remove(clone); clone.gameObject.SetActive(false); }
                return;
            }
            foreach (var clone in clones) if (!options.Contains(clone) && options.Count < want && clone.transform.parent == options[0].transform.parent) { options.Add(clone); clone.gameObject.SetActive(true); }
            while (options.Count < want)
            {
                AdventureDungeonCrawlRewardOption made = Clone(__instance, options[options.Count % 3]);
                if (made == null) break;
                options.Add(made);
            }
            log?.LogInfo(NativeRunVisitKit.Tag + " slots: " + options.Count + " for a page of " + want);
        }
        catch (Exception error) { log?.LogWarning(NativeRunVisitKit.Tag + " slots not added (the page shows on three): " + error.Message); }
    }

    private static AdventureDungeonCrawlRewardOption Clone(AdventureDungeonCrawlPlayMat mat, AdventureDungeonCrawlRewardOption source)
    {
        GameObject copy = null;
        try
        {
            copy = UnityEngine.Object.Instantiate(source.gameObject, source.transform.parent);
            copy.name = source.name + " (SoloStone " + (clones.Count + 4) + ")";
            var option = copy.GetComponent<AdventureDungeonCrawlRewardOption>();
            // The source's loaded card came along as a plain child: the clone loads its own.
            if (option.m_bigCardBone != null)
                foreach (Actor stale in option.m_bigCardBone.GetComponentsInChildren<Actor>(true)) UnityEngine.Object.DestroyImmediate(stale.gameObject);
            option.Initalize(CrawlData.GetValue(mat) as Hearthstone.DungeonCrawl.IDungeonCrawlData);
            AdventureDungeonCrawlDisplay display = AdventureDungeonCrawlDisplay.Get();
            option.SetOptionChosenCallback(() =>
            {
                try { Selected.Invoke(AdventureDungeonCrawlDisplay.Get() ?? display, new object[] { option.GetOptionData() }); }
                catch (Exception error) { log?.LogWarning(NativeRunVisitKit.Tag + " slot choice failed: " + error.Message); }
            });
            copy.SetActive(true);
            clones.Add(option);
            homes[option] = new KeyValuePair<Vector3, Vector3>(source.transform.localPosition, source.transform.localScale);
            return option;
        }
        catch (Exception error)
        {
            log?.LogWarning(NativeRunVisitKit.Tag + " slot not cloned: " + error.Message);
            if (copy != null) UnityEngine.Object.Destroy(copy);
            return null;
        }
    }

    // ---- Each slot on its box, as soon as the client shows the page.

    private static void AfterShow(AdventureDungeonCrawlPlayMat __instance) => Lay(__instance);

    internal static void Lay(AdventureDungeonCrawlPlayMat mat)
    {
        if (mat == null || Where == null || !NativeRunShop.IsOpen || NativeRunVisitScreens.FellBack) return;
        try
        {
            Camera camera = NativeRunVisitKit.Camera;
            if (camera == null) return;
            int me = ++round;
            foreach (var option in Options(mat))
            {
                if (option == null) continue;
                if (!homes.ContainsKey(option)) homes[option] = new KeyValuePair<Vector3, Vector3>(option.transform.localPosition, option.transform.localScale);
                Mock? box = Where(SafeIndex(option));
                if (box == null) { option.transform.position = HomeWorld(option, homes[option].Key) + camera.transform.up * 1000f; continue; }
                PlaceSlot(option, camera, box.Value, null);
            }
            mat.StartCoroutine(Settle(mat, me));
        }
        catch (Exception error) { log?.LogWarning(NativeRunVisitKit.Tag + " slots not laid out: " + error.Message); }
    }

    // Homes are local to the slot's parent (the world moves while the scene settles).
    private static Vector3 HomeWorld(AdventureDungeonCrawlRewardOption option, Vector3 local) =>
        option.transform.parent != null ? option.transform.parent.TransformPoint(local) : local;

    // The slot's root moved so its card's centre lands on the box's centre, scaled so the card is the box's height.
    private static void PlaceSlot(AdventureDungeonCrawlRewardOption option, Camera camera, Mock box, Actor card)
    {
        ScreenBox want = NativeRunVisitKit.S(box);
        var home = homes[option];
        if (card == null && cardPerScale > 0) option.transform.localScale = home.Value * (want.H / cardPerScale);
        Vector3 at = camera.WorldToScreenPoint(option.transform.position);
        float z = at.z;
        if (card != null)
        {
            // The card by its own mesh (8.16: with its effects a slot measured 9482817 px wide).
            ScreenBox got = NativeRunVisitKit.Measure(camera, card.gameObject);
            if (got.Empty || NativeRunVisitKit.Absurd(got)) return;
            float scale = option.transform.localScale.x / Math.Max(1e-4f, home.Value.x);
            cardPerScale = got.H / Math.Max(1e-4f, scale);
            option.transform.localScale = home.Value * (want.H / cardPerScale);
            got = NativeRunVisitKit.Measure(camera, card.gameObject);
            if (got.Empty || NativeRunVisitKit.Absurd(got)) return;
            at = camera.WorldToScreenPoint(option.transform.position);
            option.transform.position = camera.ScreenToWorldPoint(new Vector3(at.x + want.CenterX - got.CenterX, at.y + want.CenterY - got.CenterY, z));
            return;
        }
        option.transform.position = camera.ScreenToWorldPoint(new Vector3(want.CenterX, want.CenterY, z));
    }

    // The cards load and play their intro after the page shows: each is put on its box once it is shown, and held there
    // while the intro settles (two and a half seconds), so it ends on its box.
    private static IEnumerator Settle(AdventureDungeonCrawlPlayMat mat, int me)
    {
        float waited = 0;
        var done = new Dictionary<AdventureDungeonCrawlRewardOption, int>();
        while (waited < 2.5f && me == round && mat != null && Where != null && NativeRunShop.IsOpen)
        {
            Camera camera = NativeRunVisitKit.Camera;
            foreach (var option in Options(mat))
            {
                Actor card = CardOf(option);
                if (option == null || card == null || !card.IsShown() || !option.gameObject.activeInHierarchy) continue;
                Mock? box = Where(SafeIndex(option));
                if (box == null || camera == null) continue;
                done.TryGetValue(option, out int times);
                PlaceSlot(option, camera, box.Value, card);
                done[option] = times + 1;
            }
            yield return null;
            waited += Time.deltaTime;
        }
        if (me == round && mat != null && Where != null && NativeRunVisitKit.Camera != null)
        {
            var shown = Options(mat).Where(o => o != null && CardOf(o) != null && o.gameObject.activeInHierarchy && Where(SafeIndex(o)) != null)
                .Select(o => new KeyValuePair<int, ScreenBox>(SafeIndex(o) + 1, NativeRunVisitKit.Measure(NativeRunVisitKit.Camera, CardOf(o).gameObject))).ToList();
            log?.LogInfo(NativeRunVisitKit.Tag + " slots " + string.Join(" | ", shown.Select(p => "slot " + p.Key + " " + p.Value)));
            // A card off the screen or measured absurd: the visit falls back to the client's offer screen.
            var lost = shown.Where(p => p.Value.Empty || NativeRunVisitKit.Absurd(p.Value) || !p.Value.Inside(new ScreenBox(0, 0, Screen.width, Screen.height), Screen.height * 0.05f)).ToList();
            if (lost.Count > 0) NativeRunVisitScreens.FallBack("slot " + string.Join(", ", lost.Select(p => p.Key + " " + p.Value)) + " off the screen");
        }
    }

    // How many options the client was last asked to show (ShowTreasureOptions).
    private static int offered;

    // The client's own option slots that hold an option of the offer on screen (not our clones, not a slot left with an
    // older offer's card).
    internal static List<AdventureDungeonCrawlRewardOption> ClientOptions(AdventureDungeonCrawlPlayMat mat) =>
        Options(mat).Where(o => o != null && !clones.Contains(o) && SafeIndex(o) >= 0 && SafeIndex(o) < offered && CardOf(o) != null).ToList();

    private static readonly System.Reflection.MethodInfo EnableInteraction = AccessTools.Method(typeof(AdventureDungeonCrawlRewardOption), "EnableInteraction");

    // After a fallback (Restore): the client's option cards shown and clickable, its click blocker down. The client does
    // this itself at the end of its option intro; 8.17's intro was cut short (the clones left its list under it).
    internal static void ShowClientOptions(AdventureDungeonCrawlPlayMat mat)
    {
        if (mat == null || NativeRunRemixUI.Choosing) return;
        if (mat.GetPlayMatState() != AdventureDungeonCrawlPlayMat.PlayMatState.SHOWING_OPTIONS) return;
        int shown = 0;
        foreach (var option in ClientOptions(mat))
        {
            try
            {
                if (!option.gameObject.activeSelf) option.gameObject.SetActive(true);
                EnableInteraction?.Invoke(option, null);
                shown++;
            }
            catch (Exception error) { log?.LogWarning(NativeRunVisitKit.Tag + " option " + (SafeIndex(option) + 1) + " not shown again: " + error.Message); }
        }
        GameObject blocker = mat.m_selectedOptionClickBlocker;
        bool up = blocker != null && blocker.activeSelf;
        if (up) blocker.SetActive(false);
        log?.LogInfo(NativeRunVisitKit.Tag + " fallback: the client's " + shown + " option cards shown" + (up ? ", its " + blocker.name + " taken down" : ""));
    }

    // Off the visit (the next offer that is not one): every slot back where the client had it, the clones out of the
    // client's list. Not while a chosen card flies: it would jump.
    internal static void Restore(AdventureDungeonCrawlPlayMat mat)
    {
        round++;
        Where = null;
        try
        {
            foreach (var pair in homes.ToList())
            {
                if (pair.Key == null) { homes.Remove(pair.Key); continue; }
                pair.Key.transform.localPosition = pair.Value.Key;
                pair.Key.transform.localScale = pair.Value.Value;
            }
            homes.Clear();
            var options = Options(mat);
            foreach (var clone in clones.Where(c => c != null)) { options.Remove(clone); clone.gameObject.SetActive(false); }
        }
        catch (Exception error) { log?.LogWarning(NativeRunVisitKit.Tag + " slots not put back: " + error.Message); }
    }
}
