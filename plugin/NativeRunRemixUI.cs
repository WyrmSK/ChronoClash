using System;
using System.Collections.Generic;
using System.Linq;
using BepInEx.Logging;
using HarmonyLib;
using UnityEngine;

// remix.8 on the client's own Dungeon Run screen (remix/spikes/client-card-overrides.md, "remix.8"). Everything is the
// client's own: its save subkeys, its option slots, its deck list's premium and a clone of the screen's Back button. No
// overlay. RunRemixScreen holds the client-free rules; not live-tested.
//
// - Hero power and anomaly (SaveValues, served with the run by NativeRunModes.Serve): the display shows the run's power
//   next to the hero portrait and the anomaly card at the top of the deck list, as Dalaran Heist did.
// - Offers where nothing joins the deck as a new card (hero power, challenge, legendary gift, card removal;
//   RunRemixScreen.OwnsChoice): the plugin makes the choice itself instead of the client's treasure code, which would fly
//   the option's cards into the deck tray and whose "treasure chosen" outro throws on a hero power's actor (remix.8: a
//   NullReferenceException left the mat in TRANSITIONING_FROM_PREV_STATE and every later click was refused). It saves the
//   choice through the client's own save request, plays the options' own outros (a removed card dissipates, it never
//   flies in), rebuilds the deck list where it changed (the tray's own glow) and shows the next offer at once, as Skip
//   does. A choice the client's code makes (a card that joins the deck) is guarded: if it throws, the mat is moved on.
// - Every treasure-screen offer names what it is on the play mat's own header (RunRemixScreen.OfferHeader).
// - Single-card offers that join the deck (draft, card pick, loot pick) show, under each card, the archetype it came from
//   with how many deck cards carry it ("Curación (4)", "Battlecry (5)"; RunArchetypePlates.Plate): remix 8.34, one hexagon plate in that
//   archetype's colour (NativeRunArchetypePlates), or, when no plate can be copied, one line on a clone of the option's own
//   name text (an UberText). The run shop's price still rides the client's minion-type banner (the ribbons).
// - The card texts (affixes, challenges) are set again right before options or the deck list are drawn: the client
//   keeps its save data while the player is away, so coming back shows the offer without a serve.
// - Offers with fewer than three options (Ascension 6): the options move to the middle and the empty slot leaves
//   the screen (still active: the client waits for every slot's animation).
// - Ascension: a clone of Back above Back on the run screen with the boss shown. With no active run it names the level
//   the next run starts at and a press moves to the next unlocked one; during a run it names the run's level.
// - The run's deck list: a triple-merge copy shows Golden; a card with a legendary or mythic affix shows the Signature or
//   Diamond look the client has for it. A choice that merges three copies rebuilds the list once the chosen cards have
//   flown into it (the client adds them one by one and would show three plain copies until the screen loads again).
// - A run fight (DressFight): the same looks on the player's cards, and the boss's affixes on the boss's cards.
// - Challenges (Extras, on the card texts NativeRunAffixDisplay sets): a challenge card's name and text on its offer and in
//   the deck list once accepted (with how it stands). The treasure screen's title names a hero power, challenge or gift offer. A legendary gift's card is
//   already in the deck: the tray does not get a second copy, and the list is rebuilt to show its new look.
internal static class NativeRunRemixUI
{
    private static ManualLogSource log;
    private static UIBButton ascensionButton;
    // The run before the choice under way: its golden copies and the cards its deck list shows (-1: not a run choice).
    private static int goldenBefore = -1, listedBefore = -1;
    private const float MergeRebuildDelay = 1.5f;
    // The longest the plugin waits for the options' own outros before it shows the next offer.
    private const float OutroTimeout = 3f;
    // Local positions (relative to the options' parent).
    private static readonly Dictionary<int, Vector3[]> slotHomes = new Dictionary<int, Vector3[]>();
    // remix 8.5: the shop purchase under way is a removal (its card dissipates, it never flies into the deck).
    private static bool shopRemoving;
    // A choice the plugin makes itself is under way (from the click to the next offer on screen): later clicks wait.
    private static bool choosing;
    private static float choosingSince;
    // A choice whose screen went away mid-outro (its coroutine stops with the display) must not block the next screen.
    private const float ChoosingTimeout = 10f;
    internal static bool Choosing
    {
        get
        {
            if (choosing && Time.realtimeSinceStartup - choosingSince > ChoosingTimeout) choosing = false;
            return choosing;
        }
    }
    // This OnRewardOptionSelected call was the plugin's own choice (the client's code was skipped).
    private static bool ownChoice;
    // Bumped each time the mat shows options or the next boss: how a recovery tells whether the client moved on by itself.
    private static int matShows;
    // remix 8.6: the plugin's own tweens still running (a chosen hero power flying to the portrait, an option whose card has
    // no dissipate spell shrinking away); the next offer waits for them as for the client's outros.
    private static int tweens;
    private const float TweenSeconds = 0.4f;
    // A loot crate's burn has no "playing" mark to wait for: the next offer waits this long instead.
    private const float CrateOutroWait = 0.8f;
    // Actor.GetSpell(SpellType): the enum's assembly is not referenced, so by reflection (60: the "dissipate" spell an option
    // not taken plays, AdventureDungeonCrawlRewardOption.PlayOutro).
    private const int DissipateSpell = 60;
    private static readonly System.Reflection.MethodInfo GetSpell = typeof(Actor).GetMethods()
        .FirstOrDefault(m => m.Name == "GetSpell" && m.GetParameters().Length == 1 && m.GetParameters()[0].ParameterType.IsEnum);

    private static readonly System.Reflection.FieldInfo ServerKey = AccessTools.Field(typeof(AdventureDungeonCrawlDisplay), "m_gameSaveDataServerKey");
    private static readonly System.Reflection.FieldInfo RewardOptions = AccessTools.Field(typeof(AdventureDungeonCrawlPlayMat), "m_rewardOptions");
    private static readonly System.Reflection.MethodInfo SetHeroPower = AccessTools.Method(typeof(AdventureDungeonCrawlDisplay), "SetHeroPower");
    private static readonly System.Reflection.MethodInfo SetUpDeckList = AccessTools.Method(typeof(AdventureDungeonCrawlDisplay), "SetUpDeckList");
    private static readonly System.Reflection.MethodInfo ShowFromSave = AccessTools.Method(typeof(AdventureDungeonCrawlDisplay), "SetPlayMatStateFromGameSaveData");
    private static readonly System.Reflection.MethodInfo SetMatState = AccessTools.Method(typeof(AdventureDungeonCrawlPlayMat), "SetPlayMatState");
    private static readonly System.Reflection.FieldInfo HeaderText = AccessTools.Field(typeof(AdventureDungeonCrawlPlayMat), "m_headerText");
    private static readonly System.Reflection.FieldInfo OutroPlaying = AccessTools.Field(typeof(AdventureDungeonCrawlRewardOption), "m_outroSpellIsPlaying");
    private static readonly System.Reflection.FieldInfo BigCard = AccessTools.Field(typeof(AdventureDungeonCrawlRewardOption), "m_bigCardActor");
    private static readonly System.Reflection.FieldInfo OptionName = AccessTools.Field(typeof(AdventureDungeonCrawlRewardOption), "m_optionName");
    // The portrait's hero power and the client's "power arrives at the portrait" animation (OnHeroPowerOptionSelected).
    private static readonly System.Reflection.FieldInfo HeroPowerActor = AccessTools.Field(typeof(AdventureDungeonCrawlDisplay), "m_heroPowerActor");
    private static readonly System.Reflection.FieldInfo PortraitFsm = AccessTools.Field(typeof(AdventureDungeonCrawlDisplay), "m_HeroPowerPortraitPlayMaker");
    private static readonly System.Reflection.FieldInfo PortraitIntro = AccessTools.Field(typeof(AdventureDungeonCrawlDisplay), "m_HeroPowerPotraitIntroStateName");

    internal static void Install(Harmony harmony, ManualLogSource logger)
    {
        log = logger;
        NativeRacePlate.Log = logger;
        Patch(harmony, "offer slots", () =>
        {
            if (RewardOptions == null) throw new MissingFieldException("AdventureDungeonCrawlPlayMat", "m_rewardOptions");
            harmony.Patch(Method(typeof(AdventureDungeonCrawlPlayMat), "ShowTreasureOptions"), prefix: new HarmonyMethod(typeof(NativeRunRemixUI), nameof(BeforeShown)),
                postfix: new HarmonyMethod(typeof(NativeRunRemixUI), nameof(TreasureShown)));
            harmony.Patch(Method(typeof(AdventureDungeonCrawlPlayMat), "ShowLootOptions"), prefix: new HarmonyMethod(typeof(NativeRunRemixUI), nameof(BeforeShown)),
                postfix: new HarmonyMethod(typeof(NativeRunRemixUI), nameof(LootShown)));
        });
        NativeRunRandomHero.Install(harmony, logger);
        Patch(harmony, "ascension button", () =>
            harmony.Patch(Method(typeof(AdventureDungeonCrawlPlayMat), "SetPlayMatState"), postfix: new HarmonyMethod(typeof(NativeRunRemixUI), nameof(StateSet))));
        Patch(harmony, "offer choices", () =>
        {
            if (SetHeroPower == null) throw new MissingMethodException("AdventureDungeonCrawlDisplay", "SetHeroPower");
            if (ShowFromSave == null) throw new MissingMethodException("AdventureDungeonCrawlDisplay", "SetPlayMatStateFromGameSaveData");
            if (SetMatState == null) throw new MissingMethodException("AdventureDungeonCrawlPlayMat", "SetPlayMatState");
            if (OutroPlaying == null || BigCard == null) throw new MissingFieldException("AdventureDungeonCrawlRewardOption", OutroPlaying == null ? "m_outroSpellIsPlaying" : "m_bigCardActor");
            harmony.Patch(Method(typeof(AdventureDungeonCrawlDisplay), "OnRewardOptionSelected"),
                prefix: new HarmonyMethod(typeof(NativeRunRemixUI), nameof(BeforeChoice)), postfix: new HarmonyMethod(typeof(NativeRunRemixUI), nameof(Chosen)),
                finalizer: new HarmonyMethod(typeof(NativeRunRemixUI), nameof(AfterChoice)));
        });
        Patch(harmony, "deck list looks", () =>
            harmony.Patch(Method(typeof(AdventureDungeonCrawlDisplay), "SetUpDeckList"), prefix: new HarmonyMethod(typeof(NativeRunRemixUI), nameof(DeckListing))));
        Patch(harmony, "offer title", () =>
        {
            if (HeaderText == null) throw new MissingFieldException("AdventureDungeonCrawlPlayMat", "m_headerText");
            harmony.Patch(Method(typeof(AdventureDungeonCrawlPlayMat), "SetHeaderTextForState"), postfix: new HarmonyMethod(typeof(NativeRunRemixUI), nameof(HeaderSet)));
        });
    }

    private static System.Reflection.MethodInfo Method(Type type, string name) =>
        AccessTools.Method(type, name) ?? throw new MissingMethodException(type.Name, name);

    private static void Patch(Harmony harmony, string what, Action patch)
    {
        try { patch(); log.LogInfo("RUN_REMIX_UI " + what + " hooks installed"); }
        catch (Exception error) { log.LogWarning("RUN_REMIX_UI " + what + " unavailable: " + error.Message); }
    }

    // The shipped run mode's definition and run while its screen is up; false anywhere else.
    private static bool RunScreen(out RunDefinition definition, out RunState run)
    {
        definition = null;
        run = null;
        try
        {
            if (AdventureDungeonCrawlDisplay.Get() == null || ServerKey == null || !NativeRunModes.OwnsKey((GameSaveKeyId)ServerKey.GetValue(null))) return false;
            definition = NativeRunModes.Current;
            run = NativeRunModes.RunOf(definition);
            return definition != null;
        }
        catch (Exception) { return false; }
    }

    // The shipped run mode's screen is up (NativeRunAffixPlates draws the affix plates only there).
    internal static bool OnRunScreen => RunScreen(out _, out _);

    // ---- What the run serves (NativeRunModes.Serve) and what a fight wears (NativeRunModes.StartFight).

    // The hero power next to the portrait and the anomaly in the deck list, for the run's save key. Only a definition with
    // the remix.8 options sends anything but empty values.
    internal static IEnumerable<KeyValuePair<int, long[]>> SaveValues(RunDefinition definition, RunEngine engine, RunState run, Func<string, int> dbf)
    {
        bool active = run != null && run.Status == RunStatus.Active;
        string power = null, anomaly = null;
        try
        {
            // The camp's upgrade (remix 8.19) shows too, when the definition has no hero power choice.
            if (active && (definition.Remix.HeroPowers != null || definition.Remix.Camp != null || definition.Remix.Training != null) && run.Offer?.Kind != RunRewardKind.HeroPower)
                power = engine.ServedHeroPower(run) ?? ClassPower(run);
            if (active) anomaly = engine.Anomaly(run);
        }
        catch (Exception error) { log?.LogWarning("RUN_REMIX_UI hero power or anomaly not shown: " + error.Message); }
        return RunRemixScreen.SaveValues(active, power, anomaly, dbf);
    }

    // The power the run plays without a chosen one: the skin's look of the class's own, else the class's own.
    private static string ClassPower(RunState run)
    {
        if (run.HeroSkin != null && HeroSkinData.All.TryGetValue(run.HeroSkin, out var skin) && skin.Power.Length != 0) return skin.Power;
        var power = SabberStoneCore.Model.Cards.FromAssetId(SabberStoneCore.Model.Cards.FromId(run.Hero)[SabberStoneCore.Enums.GameTag.HERO_POWER]);
        return power?.Id;
    }

    // (card id, affix) -> the affix's tier in the definition (null without tiers).
    internal static Func<string, string, string> TierOf(RunDefinition definition)
    {
#if ENGINE_SOURCE
        RunAffixRules rules = definition?.Affixes;
        if (rules == null) return null;
        return (card, affix) =>
        {
            try { return rules.TierOf(RunAffixCards.Engine.TypeOf(card), affix); }
            catch (Exception) { return null; }
        };
#else
        // A build against a prebuilt engine has no run affixes (RunAffixCards).
        return null;
#endif
    }

    // The card texts of challenges on the run screen (NativeRunAffixDisplay.Refresh merges them with the affixes).
    internal static List<CardDefOverride> Extras(RunDefinition definition, RunState run)
    {
        var extras = new List<CardDefOverride>();
        if (definition == null || run == null || run.Status != RunStatus.Active) return extras;
        try
        {
            RunChallengeOptions challenges = definition.Remix.Challenges;
            if (challenges != null)
            {
                if (run.Offer?.Kind == RunRewardKind.Challenge)
                    foreach (string card in run.Offer.Options.SelectMany(o => o.Cards))
                    {
                        RunChallenge offered = challenges.ByCard(card);
                        if (offered != null) extras.Add(ChallengeCard(offered, offered.Texts(challenges.GiftTier, challenges.Extra(definition.Remix))));
                    }
                RunChallenge accepted = challenges.ById(run.Remix.Challenge);
                if (accepted != null)
                    extras.Add(ChallengeCard(accepted, RunRemixScreen.AcceptedChallengeText(accepted.Texts(challenges.GiftTier, challenges.Extra(definition.Remix)), run.Remix.ChallengeDone)));
            }
        }
        catch (Exception error) { log?.LogWarning("RUN_REMIX_UI challenge texts not set: " + error.Message); }
        extras.AddRange(NativePowerDress.Faces(run));
        return extras;
    }

    private static CardDefOverride ChallengeCard(RunChallenge challenge, IReadOnlyDictionary<string, string> texts)
    {
        var entry = new CardDefOverride { CardId = challenge.Card, Cost = 0, Name = RunRemixScreen.ChallengeName(challenge.Id) };
        foreach (var text in texts) entry.Text[text.Key] = text.Value;
        return entry;
    }

    internal static void DressFight(RunDefinition definition, RunState run, EncounterSpec encounter)
    {
        try
        {
            var tierOf = TierOf(definition);
            // remix 8.15: each copy's look from its own affixes (PlayerCopyAffixes, per PlayerDeck position).
            var tiers = encounter.PlayerCopyAffixes == null || tierOf == null ? null : encounter.PlayerDeck.Select((card, i) =>
                i < encounter.PlayerCopyAffixes.Count && encounter.PlayerCopyAffixes[i] is IReadOnlyList<string> held
                    ? RunRemixScreen.HighestTier(held.Select(a => tierOf(card, a))) : null).ToList();
            encounter.PlayerCopyTiers = tiers == null || tiers.All(t => t == null) ? null : tiers;
            NativeRunAffixDisplay.SetOpponent(encounter.NpcAffixes, tierOf, definition?.Remix.BossFaces);
        }
        catch (Exception error) { log?.LogWarning("RUN_REMIX_UI fight looks not set: " + error.Message); }
    }

    // ---- Offers with fewer than three options.

    // The card texts as the run stands, before the options' actors load their definitions (coming back to the screen shows
    // the cached offer with no serve, and leaving the adventure cleared the texts).
    // Options on screen again: no choice is under way any more (one whose screen went away left its mark behind).
    private static void BeforeShown()
    {
        choosing = false;
        tweens = 0;   // a tween whose screen went away never counted down
        RefreshCardTexts();
    }

    private static void RefreshCardTexts()
    {
        try
        {
            if (!RunScreen(out RunDefinition definition, out RunState run)) return;
            NativeRunAffixDisplay.Refresh(run, TierOf(definition), Extras(definition, run));
        }
        catch (Exception error) { log?.LogWarning("RUN_REMIX_UI card texts not refreshed: " + error.Message); }
    }

    private static void TreasureShown(AdventureDungeonCrawlPlayMat __instance, List<long> __0)
    {
        Arrange(__instance, __0?.Count ?? 0);
        ShowArchetypes(__instance);
        StartReArm(__instance, __0?.Count ?? 0);
        RelicsBeside();
    }

    // A visit's own page places them (NativeRunScreenFrame).
    private static void RelicsBeside()
    {
        if (!NativeRunShop.IsOpen && RunScreen(out _, out RunState run)) NativeRunRelicStrips.BesideOffer(AdventureDungeonCrawlDisplay.Get(), run);
    }

    private static void LootShown(AdventureDungeonCrawlPlayMat __instance, List<long> __0, List<long> __1, List<long> __2)
    {
        Arrange(__instance, RunRemixScreen.LootShown(__0, __1, __2));
        RelicsBeside();
    }

    private static AdventureDungeonCrawlPlayMat lastMat;
    private static int lastShown;

    // The layout check found the offer off the screen: lay the slots out again from their own parent.
    internal static void Rearrange()
    {
        if (lastMat != null) Arrange(lastMat, lastShown);
    }

    private static void Arrange(AdventureDungeonCrawlPlayMat playMat, int shown)
    {
        try
        {
            if (!RunScreen(out _, out _) || !(RewardOptions.GetValue(playMat) is List<AdventureDungeonCrawlRewardOption> options) || options.Count != 3
                || options.Any(o => o == null)) return;
            int key = playMat.GetInstanceID();
            lastMat = playMat; lastShown = shown;
            if (!slotHomes.TryGetValue(key, out Vector3[] homes))
            {
                if (shown >= 3) return;   // the client's own layout; nothing moved yet
                slotHomes[key] = homes = options.Select(o => o.transform.localPosition).ToArray();   // 8.23: local to the options' own parent (re-entering moved the world)
            }
            float[] slots = RunRemixScreen.OfferSlots(shown);
            Vector3 away = (homes[2] - homes[0]) * 20f + Vector3.down * 1000f;
            for (int i = 0; i < 3; i++)
            {
                float t = slots[i];
                options[i].transform.localPosition = t < 0 ? homes[i] + away
                    : t <= 1 ? Vector3.Lerp(homes[0], homes[1], t) : Vector3.Lerp(homes[1], homes[2], t - 1);
            }
            if (shown < 3) log?.LogInfo("RUN_REMIX_UI offer of " + shown + " options arranged");
        }
        catch (Exception error) { log?.LogWarning("RUN_REMIX_UI offer slots not arranged: " + error.Message); }
    }

    // ---- remix 8.34: a visit's offer takes clicks again after it is shown (RunOfferRearm).

    private static int rearmRound, optionClicks;
    private static string rearmWhy;
    private static readonly System.Reflection.MethodInfo EnableOptionInteraction = AccessTools.Method(typeof(AdventureDungeonCrawlRewardOption), "EnableInteraction");
    private static readonly System.Reflection.FieldInfo ChooseButton = AccessTools.Field(typeof(AdventureDungeonCrawlRewardOption), "m_chooseButton");
    // How long after the re-arm a click on a card that does not reach it is looked into (once per showing).
    private const float ClickWatchSeconds = 30f;

    // Every time the play mat shows a visit's options (its first page, a tab, a page, a reroll, and the page again after a
    // purchase): once the client is done, each offered card must take a click.
    private static void StartReArm(AdventureDungeonCrawlPlayMat mat, int offered)
    {
        string why = rearmWhy ?? "shown";
        rearmWhy = null;
        int me = ++rearmRound;
        try
        {
            if (mat == null || offered <= 0 || EnableOptionInteraction == null || !NativeRunShop.IsOpen) return;
            mat.StartCoroutine(ReArm(mat, offered, me, why));
        }
        catch (Exception error) { log?.LogWarning("RUN_REMIX_UI offer not re-armed (" + why + "): " + error.Message); }
    }

    private static bool ReArmGone(AdventureDungeonCrawlPlayMat mat, int me) =>
        me != rearmRound || mat == null || Choosing || mat.GetPlayMatState() != AdventureDungeonCrawlPlayMat.PlayMatState.SHOWING_OPTIONS;

    private static System.Collections.IEnumerator ReArm(AdventureDungeonCrawlPlayMat mat, int offered, int me, string why)
    {
        float shownAt = Time.realtimeSinceStartup, cardsAt = -1f;
        while (true)
        {
            yield return null;
            if (ReArmGone(mat, me)) yield break;
            List<RunOfferRearm.Slot> slots;
            bool blockerUp;
            try { slots = ReadSlots(mat, offered, out blockerUp); }
            catch (Exception error) { log?.LogWarning("RUN_REMIX_UI offer not re-armed (" + why + "): " + error.Message); yield break; }
            float now = Time.realtimeSinceStartup;
            // Not behind a popup (a purchase being asked): its answer arms or takes the options (NativeRunShop.Reopen, Choose).
            if (DialogUp()) continue;
            if (cardsAt < 0 && slots.Where(s => s.Offered).All(s => s.HasCard && s.CardShown)) cardsAt = now;
            if (RunOfferRearm.Next(slots, blockerUp, now - shownAt, cardsAt < 0 ? -1f : now - cardsAt) == RunOfferRearm.Step.Act)
            {
                Rearm(mat, offered, slots, blockerUp, why);
                break;
            }
        }
        // A click on a card that does not reach it from here on is named in the log (what took it), and the slots are armed again.
        // On the 8.14 screens only: the v2 visits draw their own pieces over the play mat (NativeRunVisitKit checks those).
        if (NativeRunVisitMode.V2 && !NativeRunVisitScreens.FellBack) yield break;
        bool wasDown = false;
        int clicksAtPress = optionClicks;
        float watchUntil = Time.realtimeSinceStartup + ClickWatchSeconds;
        while (Time.realtimeSinceStartup < watchUntil)
        {
            yield return null;
            if (ReArmGone(mat, me)) yield break;
            bool down;
            try { down = InputCollection.GetMouseButton(0); } catch (Exception) { yield break; }
            bool released = wasDown && !down;
            // The display's choices so far, taken while the button goes down (the client answers a click on its release,
            // before this runs).
            if (down && !wasDown) clicksAtPress = optionClicks;
            wasDown = down;
            if (!released) continue;
            string missed = null;
            try { missed = MissedClick(mat, offered); }
            catch (Exception error) { log?.LogWarning("RUN_REMIX_UI click on the offer not looked into: " + error.Message); yield break; }
            if (missed == null) continue;
            // A few frames later: a click that did go through reached the display's choice (its popup may still be loading).
            for (int frame = 0; frame < 3; frame++) yield return null;
            if (ReArmGone(mat, me) || DialogUp() || optionClicks != clicksAtPress) continue;
            log?.LogWarning("RUN_REMIX_UI a click on the offer did not reach it (" + why + "): " + missed);
            try { Rearm(mat, offered, ReadSlots(mat, offered, out bool up), up, why + ", after a missed click"); }
            catch (Exception error) { log?.LogWarning("RUN_REMIX_UI offer not re-armed after a missed click: " + error.Message); }
            yield break;
        }
    }

    // Each of the play mat's slots as the client left it, and whether its click blocker is up.
    private static List<RunOfferRearm.Slot> ReadSlots(AdventureDungeonCrawlPlayMat mat, int offered, out bool blockerUp)
    {
        GameObject blocker = mat.m_selectedOptionClickBlocker;
        blockerUp = blocker != null && blocker.activeSelf;
        var slots = new List<RunOfferRearm.Slot>();
        foreach (AdventureDungeonCrawlRewardOption option in Options(mat))
        {
            var data = option.GetOptionData();
            Actor card = BigCard.GetValue(option) as Actor;
            Collider collider = card == null ? null : card.GetCollider();
            var button = ChooseButton?.GetValue(option) as PegUIElement;
            slots.Add(new RunOfferRearm.Slot {
                Number = data.index + 1,
                Offered = data.optionType == AdventureDungeonCrawlPlayMat.OptionType.TREASURE && data.index >= 0 && data.index < offered,
                HasCard = card != null, CardShown = card != null && card.IsShown(), Active = option.gameObject.activeInHierarchy,
                ColliderOn = collider != null && collider.enabled, ButtonOn = button == null || button.IsEnabled() });
        }
        return slots;
    }

    // What the client left undone is put back: the offered cards shown and clickable, its blocker down.
    private static void Rearm(AdventureDungeonCrawlPlayMat mat, int offered, List<RunOfferRearm.Slot> slots, bool blockerUp, string why)
    {
        List<string> fixes = RunOfferRearm.Fixes(slots, blockerUp);
        if (fixes.Count == 0) return;
        foreach (AdventureDungeonCrawlRewardOption option in Options(mat))
        {
            var data = option.GetOptionData();
            if (data.optionType != AdventureDungeonCrawlPlayMat.OptionType.TREASURE || data.index < 0 || data.index >= offered || BigCard.GetValue(option) as Actor == null) continue;
            Try(() =>
            {
                if (!option.gameObject.activeSelf) option.gameObject.SetActive(true);
                EnableOptionInteraction.Invoke(option, null);
            });
        }
        if (blockerUp) Try(() => mat.m_selectedOptionClickBlocker.SetActive(false));
        bool up;
        int clickable = RunOfferRearm.Clickable(ReadSlots(mat, offered, out up), up);
        log?.LogWarning("RUN_REMIX_UI offer re-armed (" + why + "): " + string.Join(", ", fixes) + "; " + clickable + " of " + slots.Count(s => s.Offered && s.HasCard) + " cards take a click");
    }

    // Null when the click just released went to a card it was over (or to no card); else what took it instead.
    private static string MissedClick(AdventureDungeonCrawlPlayMat mat, int offered)
    {
        if (DialogUp()) return null;
        Vector3 mouse = InputCollection.GetMousePosition();
        foreach (AdventureDungeonCrawlRewardOption option in Options(mat))
        {
            var data = option.GetOptionData();
            if (data.index < 0 || data.index >= offered) continue;
            Actor card = BigCard.GetValue(option) as Actor;
            Collider own = card == null ? null : card.GetCollider();
            Camera view = own == null ? null : NativeRunScreenKit.CameraOf(own);
            // Over this card: where its card face is drawn (the face's own renderer, which carries its collider).
            if (view == null || !card.IsShown() || !FaceRect(view, own, card).Contains(new Vector2(mouse.x, mouse.y))) continue;
            PegUIElement reached = PegUI.Get()?.FindHitElement();
            var button = ChooseButton?.GetValue(option) as PegUIElement;
            if (reached != null && reached.IsEnabled() && (reached.transform == own.transform || reached == button)) return null;
            RaycastHit[] hits = Physics.RaycastAll(view.ScreenPointToRay(mouse), view.farClipPlane, view.cullingMask);
            RaycastHit first = hits.Where(h => h.collider != null).OrderBy(h => h.distance).FirstOrDefault();
            string id = data.options != null && data.options.Count > 0 ? GameUtils.TranslateDbIdToCardId((int)data.options[0]) : null;
            return "option " + (data.index + 1) + " (" + (id ?? "?") + "): the click reached "
                + (reached == null ? "nothing" : PathOf(reached.transform) + (reached.IsEnabled() ? "" : " (disabled)"))
                + "; first under the cursor " + (first.collider == null ? "nothing" : PathOf(first.collider.transform) + " (layer " + first.collider.gameObject.layer + ")")
                + "; its card's collider " + (own.enabled ? "on" : "off") + ", the client's blocker "
                + (mat.m_selectedOptionClickBlocker != null && mat.m_selectedOptionClickBlocker.activeSelf ? "up" : "down");
        }
        return null;
    }

    // The card face on screen, y up: the bounds of the renderer that carries the card's collider (a disabled collider has
    // none), else what the card draws.
    private static Rect FaceRect(Camera view, Collider own, Actor card)
    {
        Renderer face = own.GetComponent<Renderer>();
        if (face == null) return NativeRunScreenKit.Drawn(view, card.gameObject);
        Bounds b = face.bounds;
        float left = float.MaxValue, right = float.MinValue, bottom = float.MaxValue, top = float.MinValue;
        for (int corner = 0; corner < 8; corner++)
        {
            Vector3 p = view.WorldToScreenPoint(new Vector3((corner & 1) == 0 ? b.min.x : b.max.x, (corner & 2) == 0 ? b.min.y : b.max.y, (corner & 4) == 0 ? b.min.z : b.max.z));
            left = Mathf.Min(left, p.x); right = Mathf.Max(right, p.x); bottom = Mathf.Min(bottom, p.y); top = Mathf.Max(top, p.y);
        }
        return Rect.MinMaxRect(left, bottom, right, top);
    }

    private static bool DialogUp()
    {
        try { return DialogManager.Get()?.ShowingDialog() == true; }
        catch (Exception) { return false; }
    }

    private static string PathOf(Transform part)
    {
        var names = new List<string>();
        for (Transform at = part; at != null && names.Count < 3; at = at.parent) names.Insert(0, at.name);
        return string.Join("/", names);
    }

    // ---- Choosing an option.

    // A run offer the plugin chooses itself (RunRemixScreen.OwnsChoice) skips the client's code; any other goes on to it.
    private static bool BeforeChoice(AdventureDungeonCrawlDisplay __instance, AdventureDungeonCrawlRewardOption.OptionData __0)
    {
        ownChoice = false;
        goldenBefore = listedBefore = -1;
        try
        {
            if (!RunScreen(out _, out RunState run) || run == null) return true;
            goldenBefore = GoldenCopies(run);
            listedBefore = Listed(run);
            // The shop asks first: its prices stay through the question (a cancelled purchase lost them) and through the purchase (Choose).
            if (!NativeRunShop.IsOpen) HideArchetypes();
            RunOffer offer = run.Offer;
            if (offer == null || run.Status != RunStatus.Active || __0.optionType != AdventureDungeonCrawlPlayMat.OptionType.TREASURE
                || __0.options == null || __0.options.Count < 1 || !RunRemixScreen.OwnsChoice(offer.Kind.ToString())) return true;
            ownChoice = true;
            if (Choosing) { log?.LogInfo("RUN_REMIX_UI choice ignored: the last one is still on its way"); return false; }
            // remix 8.5: a shop purchase asks first with the client's popup (NativeRunShop), then is chosen as any other.
            if (offer.Kind == RunRewardKind.Shop)
            {
                AdventureDungeonCrawlDisplay display = __instance;
                AdventureDungeonCrawlRewardOption.OptionData data = __0;
                NativeRunShop.AskToBuy(display, data.index, () => { shopRemoving = NativeRunShop.Removing; Choose(display, data, RunRewardKind.Shop); });
                return false;
            }
            Choose(__instance, __0, offer.Kind);
            return false;
        }
        catch (Exception error)
        {
            log?.LogWarning("RUN_REMIX_UI choice failed: " + error);
            if (!ownChoice) return true;
            choosing = false;
            StartRecovery(__instance);
            return false;
        }
    }

    // The client's choice, without its treasure code: the save request it would send (the plugin answers it in place: the
    // run changes and is served again), the options' own outros, then the next offer (ShowNext).
    private static void Choose(AdventureDungeonCrawlDisplay display, AdventureDungeonCrawlRewardOption.OptionData data, RunRewardKind kind)
    {
        var key = (GameSaveKeyId)ServerKey.GetValue(null);
        GameSaveDataManager saves = GameSaveDataManager.Get();
        AdventureDungeonCrawlPlayMat mat = display.m_playMat;
        if (saves == null || !saves.IsDataReady(key) || mat == null || mat.GetPlayMatState() != AdventureDungeonCrawlPlayMat.PlayMatState.SHOWING_OPTIONS)
        {
            log?.LogInfo("RUN_REMIX_UI choice ignored: the offer is not on screen yet");
            return;
        }
        choosing = true;
        choosingSince = Time.realtimeSinceStartup;
        HideArchetypes(keepPrices: kind == RunRewardKind.Shop, but: data.index);
        var options = Options(mat);
        foreach (var option in options) Try(option.DisableInteraction);
        string card = GameUtils.TranslateDbIdToCardId((int)data.options[0]);
        TooltipPanelManager tooltips = TooltipPanelManager.Get();
        if (tooltips != null) tooltips.HideKeywordHelp();
        bool saved = saves.SaveSubkeys(new List<GameSaveDataManager.SubkeySaveRequest> {
            new GameSaveDataManager.SubkeySaveRequest(key, GameSaveKeySubkeyId.DUNGEON_CRAWL_PLAYER_CHOSEN_TREASURE, (long)(data.index + 1)) }, null);
        log?.LogInfo("RUN_REMIX_UI " + kind + " option " + (data.index + 1) + " chosen (" + (card ?? "?") + ")" + (saved ? "" : ": the save refused it, the offer shows again"));
        for (int i = 0; i < options.Count; i++)
        {
            AdventureDungeonCrawlRewardOption option = options[i];
            bool chosen = option.GetOptionData().index == data.index;
            Actor actor = BigCard.GetValue(option) as Actor;
            // The chosen power's actor has no "treasure chosen" spell: it flies to the portrait, which then plays the
            // client's own intro, as the client's hero power choice does.
            if (chosen && (kind == RunRewardKind.HeroPower || kind == RunRewardKind.Training))
            {
                // The choice makes the client's click sound (the card offers' pick has its own in their outro), and its aura ends.
                NativeRunOfferButtons.Click();
                NativeRunOfferAuras.StopFor(option);
                log?.LogInfo("RUN_REMIX_UI " + kind + " pick sound played (" + (card ?? "?") + ")");
                FlyToPortrait(display, actor, card);
                continue;
            }
            // A removed card dissipates like an option not taken: it never flies into the deck.
            bool selectedOutro = chosen && kind != RunRewardKind.CardRemove && !(kind == RunRewardKind.Shop && shopRemoving);
            PlayOut(display, option, actor, selectedOutro, i);
        }
        display.StartCoroutine(ShowNext(display, kind, saved));
    }

    // remix 8.6: Reroll, Skip, a shop tab or a shop page changed the offer (the run is already saved and served again). The
    // options on screen leave with their own outro (the client's dissipate, a crate's burn), then the mat shows what the
    // save holds and the client plays the new options' intro (or shows the next boss), as after a choice. False: no offer
    // is on screen (or a choice is under way); the caller shows the save at once, as before.
    internal static bool ReplaceOffer(AdventureDungeonCrawlDisplay display, string why)
    {
        AdventureDungeonCrawlPlayMat mat = display == null ? null : display.m_playMat;
        if (mat == null || Choosing || mat.GetPlayMatState() != AdventureDungeonCrawlPlayMat.PlayMatState.SHOWING_OPTIONS) return false;
        var options = Options(mat);
        if (options.Count == 0) return false;
        choosing = true;
        choosingSince = Time.realtimeSinceStartup;
        // remix 9.7: a reroll keeps its buttons in place (they do nothing until the new options are there); they used to blink.
        if (why != "reroll" || NativeRunShop.IsOpen) NativeRunOfferButtons.HideAll();
        if (NativeRunShop.IsOpen) NativeRunShop.HidePieces(); else NativeRunShop.HideAll();
        HideArchetypes(keepPrices: NativeRunShop.IsOpen);
        TooltipPanelManager tooltips = TooltipPanelManager.Get();
        if (tooltips != null) tooltips.HideKeywordHelp();
        bool crates = false;
        for (int i = 0; i < options.Count; i++)
        {
            AdventureDungeonCrawlRewardOption option = options[i];
            Try(option.DisableInteraction);
            Actor actor = BigCard.GetValue(option) as Actor;
            bool crate = Crate(option);
            // An empty slot (an offer of fewer than three) has no card to play out.
            if (!crate && actor == null) continue;
            crates |= crate;
            PlayOut(display, option, actor, false, i);
        }
        display.StartCoroutine(AfterOutros(display, crates, why));
        log?.LogInfo("RUN_REMIX_UI offer replaced (" + why + "): the options play out");
        return true;
    }

    private static System.Collections.IEnumerator AfterOutros(AdventureDungeonCrawlDisplay display, bool crates, string why)
    {
        float waited = 0;
        while (waited < OutroTimeout && display != null && display.m_playMat != null
            && ((crates && waited < CrateOutroWait) || OutrosPlaying(display.m_playMat)))
        {
            yield return null;
            waited += Time.deltaTime;
        }
        yield return null;
        choosing = false;
        if (display == null || AdventureDungeonCrawlDisplay.Get() != display) yield break;
        ShowCurrent(display, why);
    }

    private static bool OutrosPlaying(AdventureDungeonCrawlPlayMat mat) => tweens > 0 || Options(mat).Any(o => o.OutroIsPlaying());

    // A loot crate (the client burns it with its own animation; it has no card actor).
    private static bool Crate(AdventureDungeonCrawlRewardOption option)
    {
        try { return (int)option.GetOptionData().optionType == 1; }   // OptionType LOOT: PlayOutro sends the crate's FSM event
        catch (Exception) { return false; }
    }

    // The option's own outro: the client's "chosen" or "dissipate" spell, or a crate's burn. A card without a dissipate
    // spell (a hero power card) would stay on screen for the outro's delay and then vanish: it shrinks away instead.
    private static void PlayOut(AdventureDungeonCrawlDisplay display, AdventureDungeonCrawlRewardOption option, Actor actor, bool selected, int index)
    {
        try
        {
            if (!selected && actor != null && !Crate(option) && !HasSpell(actor, DissipateSpell))
            {
                log?.LogInfo("RUN_REMIX_UI option " + (index + 1) + " has no dissipate spell: it shrinks away");
                Shrink(display, actor);
                return;
            }
            option.PlayOutro(selected);
        }
        catch (Exception error)
        {
            log?.LogWarning("RUN_REMIX_UI outro of option " + (index + 1) + " failed, the card is hidden: " + error.Message);
            Try(() => OutroPlaying.SetValue(option, false));
            if (actor != null) Try(actor.Hide);
        }
    }

    // Unknown (no GetSpell): true, so the client's own outro runs as before.
    private static bool HasSpell(Actor actor, int spell)
    {
        if (GetSpell == null) return true;
        Type type = GetSpell.GetParameters()[0].ParameterType;
        return GetSpell.Invoke(actor, new[] { Enum.ToObject(type, spell) }) is UnityEngine.Object found && found != null;
    }

    private static void Shrink(AdventureDungeonCrawlDisplay display, Actor actor)
    {
        Transform moved = actor.transform;
        Vector3 from = moved.localScale;
        StartTween(display, actor, k => moved.localScale = Vector3.Lerp(from, Vector3.zero, k * k),
            () => { if (actor != null) { actor.Hide(); actor.transform.localScale = from; } });
    }

    // The chosen hero power's card flies to the portrait's power and shrinks to its size; there the client's own
    // SetHeroPower and portrait intro run (OnHeroPowerOptionSelected), and the card goes.
    private static void FlyToPortrait(AdventureDungeonCrawlDisplay display, Actor actor, string card)
    {
        Actor target = HeroPowerActor?.GetValue(display) as Actor;
        Action land = () =>
        {
            SetPower(display, card);
            if (actor != null) Try(actor.Hide);
        };
        if (actor == null || target == null)
        {
            log?.LogInfo("RUN_REMIX_UI hero power not flown (" + (actor == null ? "no card" : "no portrait power") + ")");
            land();
            return;
        }
        Transform moved = actor.transform;
        Vector3 fromPosition = moved.position, fromScale = moved.localScale;
        float ratio = SizeRatio(actor, target);
        StartTween(display, actor, k =>
        {
            float eased = 1f - (1f - k) * (1f - k);
            moved.position = Vector3.Lerp(fromPosition, target != null ? target.transform.position : fromPosition, eased);
            moved.localScale = Vector3.Lerp(fromScale, fromScale * ratio, eased);
        }, land);
        log?.LogInfo("RUN_REMIX_UI hero power flies to the portrait (size x" + ratio.ToString("0.00") + ")");
    }

    private static void SetPower(AdventureDungeonCrawlDisplay display, string card)
    {
        if (display == null || string.IsNullOrEmpty(card)) return;
        try
        {
            SetHeroPower.Invoke(display, new object[] { card });
            object fsm = PortraitFsm?.GetValue(display);
            string intro = PortraitIntro?.GetValue(display) as string;
            bool played = fsm is UnityEngine.Object live && live != null && !string.IsNullOrEmpty(intro)
                && fsm.GetType().GetMethod("SendEvent", new[] { typeof(string) }) is System.Reflection.MethodInfo send
                && send.Invoke(fsm, new object[] { intro }) == null;
            log?.LogInfo("RUN_REMIX_UI hero power chosen: " + card + (played ? " (portrait intro)" : " (no portrait intro)"));
        }
        catch (Exception error) { log?.LogWarning("RUN_REMIX_UI hero power not set on the portrait: " + error.Message); }
    }

    // How much the card shrinks to match the portrait's power: their widths in the world (the portrait power's box
    // collider, the card's renderers); 0.35 when either is unknown.
    private static float SizeRatio(Actor card, Actor target)
    {
        try
        {
            float to = 0;
            BoxCollider box = target.GetComponent<BoxCollider>();
            if (box != null)
            {
                Vector3 size = Vector3.Scale(box.size, target.transform.lossyScale);
                to = Mathf.Max(Mathf.Abs(size.x), Mathf.Abs(size.z));
            }
            float from = 0;
            foreach (Renderer renderer in card.GetComponentsInChildren<Renderer>())
                if (renderer != null && renderer.enabled) from = Mathf.Max(from, Mathf.Max(renderer.bounds.size.x, renderer.bounds.size.z));
            float ratio = from > 0 && to > 0 ? to / from : 0;
            return ratio > 0.05f && ratio < 1.5f ? ratio : 0.35f;
        }
        catch (Exception) { return 0.35f; }
    }

    private static void StartTween(AdventureDungeonCrawlDisplay display, Actor actor, Action<float> step, Action done)
    {
        tweens++;
        try { display.StartCoroutine(Tween(actor, step, done)); }
        catch (Exception error)
        {
            tweens = Math.Max(0, tweens - 1);
            log?.LogWarning("RUN_REMIX_UI tween not started: " + error.Message);
            Try(done);
        }
    }

    private static System.Collections.IEnumerator Tween(Actor actor, Action<float> step, Action done)
    {
        try
        {
            for (float t = 0; t < TweenSeconds; t += Time.deltaTime)
            {
                if (actor == null) yield break;
                Try(() => step(t / TweenSeconds));
                yield return null;
            }
            if (actor != null) Try(() => step(1f));
        }
        finally
        {
            tweens = Math.Max(0, tweens - 1);
            Try(done);
        }
    }

    private static System.Collections.IEnumerator ShowNext(AdventureDungeonCrawlDisplay display, RunRewardKind kind, bool saved)
    {
        // The options' outros end as the client's own choice waits for them, then a frame for the patches after the choice.
        float waited = 0;
        while (waited < OutroTimeout && display != null && display.m_playMat != null && OutrosPlaying(display.m_playMat))
        {
            yield return null;
            waited += Time.deltaTime;
        }
        yield return null;
        choosing = false;
        if (display == null || AdventureDungeonCrawlDisplay.Get() != display) yield break;
        // A chosen anomaly joins the list as its first tile (NativeRunAnomalyDisplay sets the client's own anomaly fields).
        if (saved && (kind == RunRewardKind.Challenge || kind == RunRewardKind.Anomaly || kind == RunRewardKind.LegendaryGift
            || kind == RunRewardKind.CardRemove || kind == RunRewardKind.Shop))
            RebuildDeckListNow(display, kind.ToString());
        ShowCurrent(display, kind + " chosen");
    }

    // The mat shows what the save now holds (the next offer, or the next boss with Play), as Skip does.
    private static void ShowCurrent(AdventureDungeonCrawlDisplay display, string why)
    {
        try
        {
            AdventureDungeonCrawlPlayMat mat = display.m_playMat;
            if (mat == null) return;
            ClearOutros(mat);
            tweens = 0;
            if (mat.GetPlayMatState() == AdventureDungeonCrawlPlayMat.PlayMatState.TRANSITIONING_FROM_PREV_STATE)
                SetMatState.Invoke(mat, new object[] { AdventureDungeonCrawlPlayMat.PlayMatState.READY_FOR_DATA, false });
            rearmWhy = why;
            ShowFromSave.Invoke(display, null);
            rearmWhy = null;
            log?.LogInfo("RUN_REMIX_UI next offer shown (" + why + ")");
        }
        catch (Exception error) { log?.LogWarning("RUN_REMIX_UI next offer not shown (" + why + "): " + error); }
    }

    // A run choice the client's code made threw (or the plugin's own failed): the screen must not stay stuck.
    private static Exception AfterChoice(Exception __exception, AdventureDungeonCrawlDisplay __instance)
    {
        optionClicks++;
        goldenBefore = listedBefore = -1;
        bool own = ownChoice;
        ownChoice = false;
        if (__exception == null) return null;
        bool runScreen;
        try { runScreen = RunScreen(out _, out _); } catch (Exception) { runScreen = false; }
        if (!runScreen) return __exception;
        log?.LogWarning("RUN_REMIX_UI the client's choice threw, the mat is moved on: " + __exception);
        if (own) choosing = false;
        StartRecovery(__instance);
        return null;
    }

    private static void StartRecovery(AdventureDungeonCrawlDisplay display)
    {
        try { if (display != null) display.StartCoroutine(Recover(display, matShows)); }
        catch (Exception error) { log?.LogWarning("RUN_REMIX_UI recovery not started: " + error.Message); }
    }

    // A choice that broke halfway may leave an outro marked as playing (the mat then waits in TRANSITIONING_FROM_PREV_STATE
    // for good) or the client's next step not started. The marks go off; if the client does not show anything by itself
    // within a few frames, the mat shows what the save holds.
    private static System.Collections.IEnumerator Recover(AdventureDungeonCrawlDisplay display, int showsBefore)
    {
        yield return null;
        AdventureDungeonCrawlPlayMat mat = display == null ? null : display.m_playMat;
        if (mat == null) yield break;
        ClearOutros(mat);
        float waited = 0;
        while (mat != null && mat.GetPlayMatState() == AdventureDungeonCrawlPlayMat.PlayMatState.TRANSITIONING_FROM_PREV_STATE && waited < OutroTimeout)
        {
            yield return null;
            waited += Time.deltaTime;
        }
        for (int i = 0; i < 3; i++) yield return null;
        if (display == null || mat == null || AdventureDungeonCrawlDisplay.Get() != display) yield break;
        if (matShows != showsBefore) { log?.LogInfo("RUN_REMIX_UI recovered: the client moved on by itself"); yield break; }
        ShowCurrent(display, "recovery");
    }

    private static void ClearOutros(AdventureDungeonCrawlPlayMat mat)
    {
        foreach (var option in Options(mat)) Try(() => OutroPlaying.SetValue(option, false));
    }

    private static List<AdventureDungeonCrawlRewardOption> Options(AdventureDungeonCrawlPlayMat mat) =>
        (mat == null ? null : RewardOptions.GetValue(mat) as List<AdventureDungeonCrawlRewardOption>)?.Where(o => o != null).ToList()
        ?? new List<AdventureDungeonCrawlRewardOption>();

    private static void Try(Action action)
    {
        try { action(); }
        catch (Exception error) { log?.LogWarning("RUN_REMIX_UI step skipped: " + error.Message); }
    }

    private static int GoldenCopies(RunState run) => run.Remix.Golden.Values.Sum();
    private static int Listed(RunState run) => run.Deck.Count + run.Passives.Count;

    // The choice is saved in place (the client's save request is answered at once), so the run already holds a merge here.
    // The client adds only the picked option's own cards to the list: when the run gained more with it (a Fabled card's
    // companions, a relic's curse), the list is rebuilt too.
    private static void Chosen(AdventureDungeonCrawlDisplay __instance, AdventureDungeonCrawlRewardOption.OptionData __0)
    {
        try
        {
            if (ownChoice || goldenBefore < 0 || SetUpDeckList == null || !RunScreen(out _, out RunState run) || run == null) return;
            bool merged = GoldenCopies(run) > goldenBefore;
            if (!merged && !RunRemixScreen.GainedMoreThanPicked(listedBefore, Listed(run), __0.options?.Count ?? 0,
                __0.optionType == AdventureDungeonCrawlPlayMat.OptionType.LOOT)) return;
            string why = merged ? "merge" : "cards that came with the pick";
            log?.LogInfo("RUN_REMIX_UI " + why + ": the deck list is rebuilt");
            __instance.StartCoroutine(RebuildAfterPick(__instance, why));
        }
        catch (Exception error) { log?.LogWarning("RUN_REMIX_UI deck list not rebuilt after a choice: " + error.Message); }
    }

    // Once the picked card has flown into the tray.
    private static System.Collections.IEnumerator RebuildAfterPick(AdventureDungeonCrawlDisplay display, string why)
    {
        yield return new WaitForSeconds(MergeRebuildDelay);
        RebuildDeckListNow(display, why);
    }

    // The deck list as the display builds it from the save (DeckListing gives the copies their looks and adds the accepted
    // challenge), with the tray's own glow: a merge, a gift's new look, an accepted challenge or a removed card.
    // remix 8.47: a card removed from a deck row (NativeRunDeckPick) leaves the list at once.
    internal static void RebuildDeckList(AdventureDungeonCrawlDisplay display, string why) => RebuildDeckListNow(display, why);

    private static void RebuildDeckListNow(AdventureDungeonCrawlDisplay display, string why)
    {
        try
        {
            if (display == null || AdventureDungeonCrawlDisplay.Get() != display || !RunScreen(out _, out RunState run) || run == null
                || run.Status != RunStatus.Active) return;
            var cards = run.Deck.Concat(run.Passives).Select(id => NativeClientApi.DeckCard(GameUtils.TranslateCardIdToDbId(id), TAG_PREMIUM.NORMAL)).ToList();
            SetUpDeckList.Invoke(display, new object[] { cards, true, true, null, null, null, null });
            log?.LogInfo("RUN_REMIX_UI deck list rebuilt (" + why + "): " + cards.Count + " cards");
        }
        catch (Exception error) { log?.LogWarning("RUN_REMIX_UI deck list rebuild failed: " + error.Message); }
    }

    // ---- Archetypes under each offered card (draft, card pick and loot pick).

    private static readonly Dictionary<int, Component> archetypeLabels = new Dictionary<int, Component>();
    private static GameObject labelHolder;
    private static int archetypeRound;
    private const float ArchetypeTimeout = 10f, LabelScale = 0.8f;

    private static void ShowArchetypes(AdventureDungeonCrawlPlayMat mat)
    {
        HideArchetypes(keepPrices: NativeRunShop.IsOpen);
        try
        {
            // remix 8.47: every early way out says why in the log (8.46's plates went missing without a line).
            if (mat == null) { log?.LogInfo("RUN_REMIX_UI archetypes skipped: no play mat"); return; }
            if (OptionName == null || ProfileFormKit.TextType == null)
            {
                log?.LogWarning("RUN_REMIX_UI archetypes skipped: " + (OptionName == null ? "the option's name field" : "the client's text type") + " is missing");
                return;
            }
            if (!RunScreen(out _, out RunState run) || run?.Offer == null) { log?.LogInfo("RUN_REMIX_UI archetypes skipped: no run offer on screen"); return; }
            if (!RunRemixScreen.ShowsArchetypes(run.Offer.Kind.ToString()) && run.Offer.Kind != RunRewardKind.Shop
                // remix 8.19: the 8.14 lab's cards get their price too (NativeRunPriceTags).
                && !(run.Offer.Kind == RunRewardKind.Lab && !NativeRunVisitMode.V2))
            {
                log?.LogInfo("RUN_REMIX_UI archetypes skipped: a " + run.Offer.Kind + " offer shows none");
                return;
            }
            mat.StartCoroutine(PlaceArchetypes(mat, ++archetypeRound));
        }
        catch (Exception error) { log?.LogWarning("RUN_REMIX_UI archetypes not shown: " + error.Message); }
    }

    private static void HideArchetypes(bool keepPrices = false, int but = -1)
    {
        archetypeRound++;
        foreach (var label in archetypeLabels.Values)
            if (label != null && label.gameObject.activeSelf) label.gameObject.SetActive(false);
        foreach (var list in ribbons.Values)
            foreach (var ribbon in list)
                if (ribbon != null && ribbon.activeSelf) ribbon.SetActive(false);
        NativeRunArchetypePlates.HideAll();
        NativeRunVisitKit.HideCoins();
        if (keepPrices) NativeRunPriceTags.Keep(but); else NativeRunPriceTags.Hide();
    }

    // Each option's tag goes up once its card is on screen (the treasure actors load and play their intro after the mat
    // shows the options), and follows the card for ArchetypeSettle seconds more (the intro still moves and scales it).
    private static System.Collections.IEnumerator PlaceArchetypes(AdventureDungeonCrawlPlayMat mat, int round)
    {
        var deck = DeckKeys();
        if (deck == null) { log?.LogWarning("RUN_REMIX_UI archetypes skipped: the run deck was not read"); yield break; }
        var leaning = Leaning();
        // remix 8.48: the plates' template before the first offer needs it (an offer of three spells has no minion to copy).
        if (!NativeRunShop.IsOpen) NativeRacePlate.LoadStock();
        if (!NativeRunShop.IsOpen)
            log?.LogInfo("RUN_REMIX_UI archetypes: " + RunArchetypePlates.LeansLine(leaning?.Active.Concat(leaning.Held.Select(h => "key " + h.Key.Id))));
        var placed = new HashSet<int>();
        var placers = new List<Action>();
        float waited = 0, settled = -1;
        while (waited < ArchetypeTimeout && round == archetypeRound && mat != null
            && mat.GetPlayMatState() == AdventureDungeonCrawlPlayMat.PlayMatState.SHOWING_OPTIONS)
        {
            if (waited + Time.deltaTime >= ArchetypeTimeout)
                log?.LogWarning("RUN_REMIX_UI archetypes: " + placed.Count + " option(s) placed when the wait ran out");
            var options = Options(mat);
            // The ribbons' source: the best minion plate on screen before any option's tag is made (RibbonRank).
            TakeRibbonFrom(options);
            foreach (var option in options)
                if (!placed.Contains(option.GetInstanceID()) && TryPlaceArchetype(option, deck, leaning, placers)) placed.Add(option.GetInstanceID());
            if (options.Count > 0 && placed.Count >= options.Count)
            {
                NativeRunPriceTags.DropKept();
                if (settled < 0) settled = waited;
                if (waited - settled >= ArchetypeSettle) { NativeRunPriceTags.LogPage(); break; }
                foreach (var place in placers)
                {
                    try { place(); }
                    catch (Exception error) { log?.LogWarning("RUN_REMIX_UI archetype tag not followed: " + error.Message); placers.Clear(); break; }
                }
            }
            yield return null;
            waited += Time.deltaTime;
        }
        if (round == archetypeRound) NativeRunPriceTags.DropKept();
        if (NativeRunShop.IsOpen) yield return KeepPriceTags(mat, round);
    }

    // remix 9.2: a shop page's prices stay on their cards for as long as the page is open, whatever moves, hides or rebuilds them
    // after the intro; one that is missing goes up again and the log says what had happened to it.
    private const float PriceCheck = 0.25f;
    private static System.Collections.IEnumerator KeepPriceTags(AdventureDungeonCrawlPlayMat mat, int round)
    {
        int mended = 0;
        while (round == archetypeRound && mat != null && NativeRunShop.IsOpen
            && mat.GetPlayMatState() == AdventureDungeonCrawlPlayMat.PlayMatState.SHOWING_OPTIONS)
        {
            foreach (var option in Options(mat))
            {
                try
                {
                    if (option == null || !option.gameObject.activeInHierarchy || !(BigCard.GetValue(option) is Actor actor) || !actor.IsShown()) continue;
                    string trouble = NativeRunPriceTags.Trouble(option);
                    if (trouble == null) { NativeRunPriceTags.Place(option, actor); continue; }
                    int index = option.GetOptionData().index;
                    bool back = NativeRunPriceTags.Show(option, actor, index, out _);
                    if (mended++ < 12) log?.LogWarning("RUN_REMIX_UI price tag of option " + index + " put back (" + trouble + "): " + (back ? "shown" : "not shown"));
                }
                catch (Exception error) { if (mended++ < 12) log?.LogWarning("RUN_REMIX_UI price tag not kept: " + error.Message); }
            }
            yield return new WaitForSeconds(PriceCheck);
        }
    }

    // The archetype keys of every card of the run deck (copies count), from the client's definitions.
    private static List<List<string>> DeckKeys()
    {
        try
        {
            if (!RunScreen(out _, out RunState run) || run == null) return null;
            return run.Deck.Select(KeysOf).ToList();
        }
        catch (Exception error) { log?.LogWarning("RUN_REMIX_UI deck archetypes not read: " + error.Message); return null; }
    }

    // remix 8.34: what leans the run's offers toward a card: the engine's own profile of the deck (RunEngine.ArchetypeProfile,
    // the one the offer was weighted with: the deck's archetypes and its key cards). Null without "archetypes" or when the deck
    // builds nothing yet.
    private static RunDeckProfile Leaning()
    {
        try
        {
            if (!RunScreen(out RunDefinition definition, out RunState run) || run == null) return null;
            if (definition.Remix?.Archetypes == null) { log?.LogInfo("RUN_REMIX_UI archetypes: the run has no \"archetypes\" block"); return null; }
            RunEngine engine = NativeRunModes.RunEngineOf(definition);
            if (engine == null) { log?.LogWarning("RUN_REMIX_UI archetypes: no run engine for " + definition.Id); return null; }
            return engine.ArchetypeProfile(run);
        }
        catch (Exception error) { log?.LogWarning("RUN_REMIX_UI deck leaning not read: " + error.Message); return null; }
    }

    // remix 8.48: the card's own real archetype tags, strongest first, and how many run deck cards share each.
    private static bool OwnArchetypes(string card, out List<string> own, out Func<string, int> shared)
    {
        own = new List<string>(); shared = null;
        try
        {
            if (!RunScreen(out RunDefinition definition, out RunState run) || run == null) return false;
            RunArchetypes archetypes = definition.Remix?.Archetypes;
            if (archetypes == null) return false;
            var deck = run.Deck;
            RunEngine engine = NativeRunModes.RunEngineOf(definition);
            own = (engine == null ? archetypes.OwnArchetypes(card, deck) : engine.OwnArchetypes(card, deck, run.Class)).ToList();
            shared = tag => archetypes.DeckCount(deck, tag);
            return own.Count > 0;
        }
        catch (Exception error) { log?.LogWarning("RUN_REMIX_UI archetype " + card + ": its own tags not read: " + error.Message); return false; }
    }

    // remix 8.67: the leaning tags a plate may name for the run's class (RunEngine.LeaningPlates).
    private static IEnumerable<string> LeaningPlates(string card, RunDeckProfile leaning)
    {
        if (leaning == null) return null;
        try
        {
            if (RunScreen(out RunDefinition definition, out RunState run) && run != null && NativeRunModes.RunEngineOf(definition) is RunEngine engine)
                return engine.LeaningPlates(card, leaning, run.Deck, run.Class).ToList();
        }
        catch (Exception error) { log?.LogWarning("RUN_REMIX_UI archetype " + card + ": its leaning tags not read: " + error.Message); }
        return leaning.LeaningTags(card);
    }

    private static List<string> KeysOf(string cardId)
    {
        EntityDef def = string.IsNullOrEmpty(cardId) ? null : DefLoader.Get()?.GetEntityDef(cardId);
        if (def == null) return new List<string>();
        return RunRemixScreen.ArchetypeKeys(tag => def.GetTag(tag), (def.GetRaces() ?? new List<TAG_RACE>()).Select(r => (int)r), cardId);
    }

    // The client's own names: keyword, minion type, card type and spell school; the remix's Thief in the client's language.
    private static string ArchetypeName(string key)
    {
        if (key == RunRemixScreen.ThiefKey) return RunRemixScreen.ThiefName(LocalNativeText.ClientLocale());
        int colon = key.IndexOf(':');
        if (colon < 0 || !int.TryParse(key.Substring(colon + 1), out int value)) return null;
        string name;
        switch (key.Substring(0, colon))
        {
            case "kw": return CardDefOverrideRules.KeywordName(value, tag => GameStrings.GetKeywordName((GAME_TAG)tag));
            case "race": name = GameStrings.GetRaceName((TAG_RACE)value); break;
            case "type": name = GameStrings.GetCardTypeName((TAG_CARDTYPE)value); break;
            case "school": name = GameStrings.GetSpellSchoolName((TAG_SPELL_SCHOOL)value); break;
            default: return null;
        }
        return string.IsNullOrEmpty(name) || name == "UNKNOWN" ? null : name;
    }

    // True once the option's tag is settled (shown, or nothing to show); false while its card is not on screen yet. The tag
    // (remix 8.34): the one archetype the offer came from (RunArchetypePlates.Plate: the remix tag that leans the offer most
    // toward the card; remix 8.46: nothing else, no plate when nothing leaned it), on a
    // hexagon plate in its colour (NativeRunArchetypePlates), else on
    // the plain line. In the run shop: the price, on ribbons (ShowRibbons).
    private static bool TryPlaceArchetype(AdventureDungeonCrawlRewardOption option, List<List<string>> deck, RunDeckProfile leaning,
        List<Action> placers)
    {
        try
        {
            Actor actor = BigCard.GetValue(option) as Actor;
            if (actor == null || !actor.IsShown() || !option.gameObject.activeInHierarchy || NativeRunOfferAuras.Entering(option)) return false;
            var data = option.GetOptionData();
            if (data.options == null || data.options.Count < 1) return true;
            string card = GameUtils.TranslateDbIdToCardId((int)data.options[0]);
            // remix 8.19: on the 8.14 screens the price is the client's coin counter over the card's top-right corner.
            bool waitForTag = false;
            if (NativeRunShop.IsOpen && NativeRunPriceTags.Show(option, actor, data.index, out waitForTag))
            {
                placers.Add(() => NativeRunPriceTags.Place(option, actor));
                log?.LogInfo("RUN_REMIX_UI price tag " + card + " (option " + data.index + ")");
                return true;
            }
            if (waitForTag) return false;
            // remix 8.5: in the run shop the ribbon is the option's price.
            List<KeyValuePair<string, string>> labels;
            if (NativeRunShop.IsOpen) labels = NativeRunShop.PriceLabels(data.index);
            else
            {
                // remix 8.46 (the user: "Spell es demasiado general"; 72 of 123 plates said "Spell (N)"): a card nothing leaned shows
                // no plate, never the filler of the client archetype it shares with most deck cards.
                var plate = RunArchetypePlates.Plate(LeaningPlates(card, leaning), tag => leaning?.CountOf(tag) ?? 0,
                    null, ArchetypeName, LocalNativeText.ClientLocale());
                // remix 8.48 (the user: no plate ever in the opening draft): nothing leaned it, its own strongest real archetype
                // (RunArchetypes.OwnArchetypes; the number: deck cards that share it, none shown at 0), never the generic filler.
                string from = "leaned";
                if (plate == null && OwnArchetypes(card, out List<string> own, out Func<string, int> shared))
                {
                    plate = RunArchetypePlates.Plate(own, shared, null, ArchetypeName, LocalNativeText.ClientLocale());
                    from = "its own (" + string.Join(", ", own) + ")";
                }
                labels = plate == null ? new List<KeyValuePair<string, string>>() : new List<KeyValuePair<string, string>> { plate.Value };
                if (plate != null) log?.LogInfo("RUN_REMIX_UI archetype " + card + " from " + from);
            }
            if (labels.Count == 0)
            {
                log?.LogInfo("RUN_REMIX_UI archetype " + card + ": none (" + (NativeRunShop.IsOpen ? "no price" : "nothing in the deck leans the offer to it, and it has no archetype of its own") + ")");
                return true;
            }
            string line = string.Join(", ", labels.Select(l => l.Value));
            if (!NativeRunShop.IsOpen)
            {
                // remix 8.48 (the first offer of a run showed plain purple lines): the archetype is a plate or nothing, never the
                // plain line. No template yet: wait for it while the stock card loads (PlaceArchetypes' loop and timeout).
                string why = RunArchetypePlates.PlateWait(NativeRacePlate.Ready, NativeRacePlate.Loading, NativeRacePlate.Broken, NativeRacePlate.StockFailed);
                if (why == RunArchetypePlates.Wait) return false;
                if (why == null && NativeRunArchetypePlates.Show(option, actor, labels[0].Key, labels[0].Value,
                    () => log?.LogWarning("RUN_REMIX_UI archetype " + card + ": no plate and no line (the plate could not be measured): " + line)))
                {
                    log?.LogInfo("RUN_REMIX_UI archetype " + card + " (plate): " + line);
                    return true;
                }
                log?.LogWarning("RUN_REMIX_UI archetype " + card + ": no plate and no line (" + (why ?? "the plate could not be made") + "): " + line);
                return true;
            }
            if (ShowRibbons(option, actor, labels))
            {
                placers.Add(() => { if (option != null && actor != null) PlaceRibbons(option, actor, labels.Count); });
                log?.LogInfo("RUN_REMIX_UI archetypes " + card + " (ribbons): " + line);
                return true;
            }
            PlainLine(option, actor, line, placers);
            log?.LogInfo("RUN_REMIX_UI archetypes " + card + ": " + line);
            return true;
        }
        catch (Exception error)
        {
            log?.LogWarning("RUN_REMIX_UI archetype line not placed: " + error.Message);
            return true;
        }
    }

    // The tag on a clone of the option's own name text, under the card (followed while the placers run, when given).
    private static void PlainLine(AdventureDungeonCrawlRewardOption option, Actor actor, string line, List<Action> placers = null)
    {
        Component label = option == null ? null : LabelFor(option);
        if (label == null || actor == null) return;
        ProfileFormKit.SetText(label, line);
        label.gameObject.SetActive(true);
        PlaceUnder(label, actor);
        placers?.Add(() => { if (label != null && actor != null && label.gameObject.activeSelf) PlaceUnder(label, actor); });
    }

    // ---- Ribbons (remix 8.34: the run shop's price only; the archetypes are hexagon plates, NativeRunArchetypePlates): each
    // label on a copy of the client's own minion-type plate (NativeRacePlate, taken at run time from an offered minion card),
    // stacked under the card and recoloured by kind. Nothing is shipped. When no card has given a plate to copy, or anything
    // fails, the plain line shows instead. Tweak here.
    private static readonly bool RibbonsOn = true;
    // Size against the plate on the offered card; the gap above each ribbon, in card heights; the whole stack moved by these
    // card widths (right) and heights (up).
    private const float RibbonScale = 1.15f, RibbonGap = 0.012f, RibbonNudgeX = 0f, RibbonNudgeY = 0f;
    // Seconds the tags follow their card after they first go up (the cards' intro).
    private const float ArchetypeSettle = 1.5f;
    // Colour by kind: the plate's luminance times this (NativeButtonTint; components above 1 brighten it). White keeps the
    // plate as the client draws it: tribes ("race") are the client's own tribe banner; keywords ("kw") blue; Spell, Weapon
    // and spell schools ("other") purple.
    private static readonly Dictionary<string, Color> RibbonTints = new Dictionary<string, Color>(StringComparer.Ordinal) {
        { "race", Color.white }, { "kw", new Color(0.55f, 0.95f, 1.8f) }, { "other", new Color(1.4f, 0.75f, 1.8f) },
        { RunRemixScreen.PriceKey, new Color(1.7f, 1.3f, 0.45f) }, { RunRemixScreen.PriceShortKey, new Color(1.6f, 0.45f, 0.38f) } };

    private static readonly Dictionary<int, List<GameObject>> ribbons = new Dictionary<int, List<GameObject>>();
    private static readonly Dictionary<int, int> ribbonsMadeFrom = new Dictionary<int, int>();

    // Offers the best shown option's actor as the plate's source (NativeRacePlate keeps the best for the session).
    private static void TakeRibbonFrom(List<AdventureDungeonCrawlRewardOption> options)
    {
        if (!RibbonsOn || NativeRacePlate.Broken || ProfileFormKit.TextType == null) return;
        Actor best = null;
        int rank = -1;
        foreach (var option in options)
        {
            Actor actor = BigCard.GetValue(option) as Actor;
            if (actor == null || !actor.IsShown()) continue;
            int r = NativeRacePlate.Rank(actor, out _);
            if (r > rank) { rank = r; best = actor; }
        }
        if (best != null) NativeRacePlate.Offer(best);
    }

    // The option's ribbons, one per archetype: copies of the plate kept on the option (they move, hide and leave with it);
    // a ribbon of another kind is made again (its colour is in its materials).
    private static bool ShowRibbons(AdventureDungeonCrawlRewardOption option, Actor actor, List<KeyValuePair<string, string>> labels)
    {
        if (!RibbonsOn || !NativeRacePlate.Ready || labels.Count == 0) return false;
        int id = option.GetInstanceID();
        try
        {
            if (!ribbons.TryGetValue(id, out var list) || !ribbonsMadeFrom.TryGetValue(id, out int version) || version != NativeRacePlate.Version)
            {
                if (list != null) foreach (var old in list) if (old != null) UnityEngine.Object.Destroy(old);
                ribbons[id] = list = new List<GameObject>();
                ribbonsMadeFrom[id] = NativeRacePlate.Version;
            }
            for (int i = 0; i < labels.Count; i++)
            {
                string kind = RunRemixScreen.ArchetypeKind(labels[i].Key), name = "SoloStoneRunArchetypeRibbon " + kind;
                if (i < list.Count && (list[i] == null || list[i].name != name))
                {
                    if (list[i] != null) UnityEngine.Object.Destroy(list[i]);
                    list[i] = MakeRibbon(option, name, kind);
                }
                else if (i >= list.Count) list.Add(MakeRibbon(option, name, kind));
                Component text = NativeRacePlate.Text(list[i]) ?? throw new InvalidOperationException("a ribbon lost its text");
                ProfileFormKit.SetText(text, labels[i].Value);
                list[i].SetActive(true);
            }
            for (int i = labels.Count; i < list.Count; i++) if (list[i] != null) list[i].SetActive(false);
            PlaceRibbons(option, actor, labels.Count);
            return true;
        }
        catch (Exception error)
        {
            log?.LogWarning("RUN_REMIX_UI archetype ribbons not shown (the plain line shows): " + error.Message);
            if (ribbons.TryGetValue(id, out var shown)) foreach (var ribbon in shown) if (ribbon != null) ribbon.SetActive(false);
            return false;
        }
    }

    private static GameObject MakeRibbon(AdventureDungeonCrawlRewardOption option, string name, string kind) =>
        NativeRacePlate.Make(option.transform, name, "RunRibbon " + kind, RibbonTints.TryGetValue(kind, out Color tint) ? tint : Color.white);

    // Stacked under the card on screen, each centred on it: the first one's top just under the card.
    private static void PlaceRibbons(AdventureDungeonCrawlRewardOption option, Actor actor, int count)
    {
        if (!ribbons.TryGetValue(option.GetInstanceID(), out var list)) return;
        Collider collider = actor.GetCollider();
        Camera camera = CameraUtils.FindFirstByLayerMask(1 << actor.gameObject.layer);
        if (collider == null || camera == null) return;
        Rect card = DeckLayout.ColliderRect(collider, camera);
        float depth = camera.WorldToScreenPoint(actor.transform.position).z;
        float x = card.center.x + card.width * RibbonNudgeX, top = card.yMin + card.height * RibbonNudgeY;
        Vector3 parent = option.transform.lossyScale, own = actor.transform.lossyScale, plate = NativeRacePlate.Scale;
        Vector3 want = new Vector3(own.x * plate.x, own.y * plate.y, own.z * plate.z) * RibbonScale;
        for (int i = 0; i < count && i < list.Count; i++)
        {
            GameObject ribbon = list[i];
            if (ribbon == null || !ribbon.activeSelf) continue;
            ribbon.transform.rotation = actor.transform.rotation * NativeRacePlate.Turn;
            ribbon.transform.localScale = NativeRacePlate.Divide(want, parent);
            top -= card.height * RibbonGap;
            ribbon.transform.position = camera.ScreenToWorldPoint(new Vector3(x, top, depth));
            Rect? drawn = NativeRacePlate.ScreenRect(ribbon, camera);
            if (drawn == null || drawn.Value.height <= 0) { top -= card.height * 0.08f; continue; }
            Vector3 at = camera.WorldToScreenPoint(ribbon.transform.position) + new Vector3(x - drawn.Value.center.x, top - drawn.Value.yMax, 0);
            ribbon.transform.position = camera.ScreenToWorldPoint(at);
            // remix UI v2: a price ribbon has the currency's coin at its left end (the bar's own icon, NativeRunVisitKit).
            if (NativeRunVisitMode.V2 && (ribbon.name.EndsWith(" price", StringComparison.Ordinal) || ribbon.name.EndsWith(" price-short", StringComparison.Ordinal)))
                NativeRunVisitKit.CoinBeside(option.transform, ribbon, new Rect(drawn.Value.x + (x - drawn.Value.center.x), top - drawn.Value.height, drawn.Value.width, drawn.Value.height),
                    camera, depth);
            top -= drawn.Value.height;
        }
    }

    // A clone of the option's own name text (the loot crate's label: the client's font, colour and outline), kept on the
    // option so it moves, hides and leaves with it.
    private static Component LabelFor(AdventureDungeonCrawlRewardOption option)
    {
        int id = option.GetInstanceID();
        if (archetypeLabels.TryGetValue(id, out Component known) && known != null) return known;
        var source = OptionName.GetValue(option) as Component;
        if (source == null) return null;
        // Made under an inactive holder (as NativeDeckRecord does): no Awake runs before the copied render object is dropped.
        if (labelHolder == null) { labelHolder = new GameObject("SoloStoneRunArchetypeHolder"); labelHolder.SetActive(false); UnityEngine.Object.DontDestroyOnLoad(labelHolder); }
        GameObject copy = UnityEngine.Object.Instantiate(source.gameObject, labelHolder.transform);
        try
        {
            copy.name = "SoloStoneRunArchetypeLabel";
            var text = copy.GetComponent(ProfileFormKit.TextType);
            if (text == null) throw new InvalidOperationException("the option's name has no text");
            foreach (var collider in copy.GetComponentsInChildren<Collider>(true)) UnityEngine.Object.Destroy(collider);
            foreach (var node in copy.GetComponentsInChildren<Transform>(true))
                if (node != null && node.gameObject != copy && node.name.StartsWith("UberText_RenderObject", StringComparison.Ordinal))
                    UnityEngine.Object.DestroyImmediate(node.gameObject);
            copy.transform.SetParent(option.transform, false);
            copy.transform.rotation = source.transform.rotation;
            Vector3 want = source.transform.lossyScale * LabelScale, parent = option.transform.lossyScale;
            copy.transform.localScale = new Vector3(Ratio(want.x, parent.x), Ratio(want.y, parent.y), Ratio(want.z, parent.z));
            copy.SetActive(false);
            archetypeLabels[id] = text;
            copy = null;
            log?.LogInfo("RUN_REMIX_UI archetype line created");
            return text;
        }
        finally { if (copy != null) UnityEngine.Object.Destroy(copy); }
    }

    private static float Ratio(float want, float parent) => Mathf.Abs(parent) < 1e-6f ? want : want / parent;

    // Right under the card on screen, centred on it.
    private static void PlaceUnder(Component label, Actor actor)
    {
        Collider collider = actor.GetCollider();
        Camera camera = CameraUtils.FindFirstByLayerMask(1 << actor.gameObject.layer);
        if (collider == null || camera == null) return;
        Rect card = DeckLayout.ColliderRect(collider, camera);
        float depth = camera.WorldToScreenPoint(actor.transform.position).z;
        float gap = card.height * 0.04f;
        label.transform.position = camera.ScreenToWorldPoint(new Vector3(card.center.x, card.yMin - gap - card.height * 0.05f, depth));
        // Then by what the text really covers: its top just under the card, its middle under the card's middle.
        Bounds? drawn = ProfileFormKit.RenderedBounds(label, drawnOnly: true);
        Rect? text = drawn == null ? null : ProfileFormKit.ScreenRect(drawn.Value, camera);
        if (text == null || text.Value.height <= 0) return;
        Vector3 at = camera.WorldToScreenPoint(label.transform.position);
        at += new Vector3(card.center.x - text.Value.center.x, card.yMin - gap - text.Value.yMax, 0);
        label.transform.position = camera.ScreenToWorldPoint(at);
    }

    // ---- The run's deck list.

    private static void DeckListing(List<CardWithPremiumStatus> __0)
    {
        if (__0 == null) return;
        // The tiles take their texts from the card definitions: set them as the run stands first.
        RefreshCardTexts();
        try
        {
            if (!RunScreen(out RunDefinition definition, out RunState run) || run == null) return;
            // The accepted challenge sits in the list like the client's own anomaly card (its text says how it stands).
            // Added last, so the client's enchantment indices still point at the same cards.
            string challenge = definition.Remix.Challenges?.ById(run.Remix.Challenge)?.Card;
            if (challenge != null && run.Status == RunStatus.Active)
            {
                long challengeId = GameUtils.TranslateCardIdToDbId(challenge);
                if (challengeId != 0 && !__0.Any(c => c.DeckCardId() == challengeId)) __0.Add(NativeClientApi.DeckCard(challengeId, TAG_PREMIUM.NORMAL));
            }
            var golden = run.Remix.Golden.Where(p => p.Value > 0).ToDictionary(p => (long)GameUtils.TranslateCardIdToDbId(p.Key), p => p.Value);
            // remix 8.15: each copy its own look, from its own affixes (the copies that are not golden, in the run's order).
            var tierOf = TierOf(definition);
            var copyTiers = new Dictionary<long, List<string>>();
            if (tierOf != null)
                foreach (string card in run.Deck.Distinct())
                {
                    var tiersOfCopies = RunCopies.Of(run, card).Where(c => !c.Golden)
                        .Select(c => RunRemixScreen.HighestTier(c.Affixes.Select(a => tierOf(card, a)))).ToList();
                    if (tiersOfCopies.Any(t => t != null)) copyTiers[GameUtils.TranslateCardIdToDbId(card)] = tiersOfCopies;
                }
            if (golden.Count == 0 && copyTiers.Count == 0) return;
            int[] premiums = RunRemixScreen.DeckPremiumsByCopy(__0.Select(c => c.DeckCardId()).ToList(), golden,
                (id, copy) => copyTiers.TryGetValue(id, out var list) && copy < list.Count && list[copy] != null ? Look(id, list[copy]) : RunRemixScreen.Normal);
            int changed = 0;
            for (int i = 0; i < __0.Count; i++)
                if ((int)__0[i].premium != premiums[i])
                {
                    __0[i] = NativeClientApi.DeckCard(__0[i].DeckCardId(), (TAG_PREMIUM)premiums[i]);
                    changed++;
                }
            if (changed > 0) log?.LogInfo("RUN_REMIX_UI deck list looks: " + changed + " cards");
        }
        catch (Exception error) { log?.LogWarning("RUN_REMIX_UI deck list looks not set: " + error.Message); }
    }

    // ---- The treasure screen's title: what this offer is (RunRemixScreen.OfferHeader).

    private static void HeaderSet(AdventureDungeonCrawlPlayMat __instance, AdventureDungeonCrawlPlayMat.PlayMatState __0)
    {
        try
        {
            if (__0 != AdventureDungeonCrawlPlayMat.PlayMatState.SHOWING_OPTIONS
                || __instance.GetPlayMatOptionType() != AdventureDungeonCrawlPlayMat.OptionType.TREASURE
                || !RunScreen(out RunDefinition definition, out RunState run) || run?.Offer == null || run.Status != RunStatus.Active) return;
            RunRewardKind kind = run.Offer.Kind;
            // remix 8.5: the run shop's header names the run's gold and what the tab asks.
            if (kind == RunRewardKind.Shop)
            {
                string shopTitle = NativeRunShop.Header();
                object shopHeader = string.IsNullOrEmpty(shopTitle) ? null : HeaderText.GetValue(__instance);
                if (shopHeader != null) shopHeader.GetType().GetProperty("Text")?.SetValue(shopHeader, shopTitle, null);
                return;
            }
            // The picks of this offer's own batch (RunEngine.OfferPickTotal): an optional fight's single loot pick is no "3 of 3".
            int total = kind == RunRewardKind.Draft || kind == RunRewardKind.LootPick ? NativeRunModes.RunEngineOf(definition).OfferPickTotal(run, kind) : 0;
            int pick =RunRemixScreen.PickNumber(total, RunRemixScreen.LeadingCount(run.PendingRewards.Select(k => k.ToString()), kind.ToString()));
            string title = RunRemixScreen.OfferHeader(kind.ToString(), definition.Remix.Challenges?.GiftTier, LocalNativeText.ClientLocale(), pick, total);
            // The play mat's own header (an UberText, set through its Text property as the client does).
            object header = string.IsNullOrEmpty(title) ? null : HeaderText.GetValue(__instance);
            if (header == null) return;
            header.GetType().GetProperty("Text")?.SetValue(header, title, null);
        }
        catch (Exception error) { log?.LogWarning("RUN_REMIX_UI offer title not set: " + error.Message); }
    }

    private static int Look(long dbId, string tier)
    {
        if (tier == null) return RunRemixScreen.Normal;
        EntityDef def = DefLoader.Get()?.GetEntityDef((int)dbId);
        if (def == null) return RunRemixScreen.Normal;
        return RunRemixScreen.AffixPremium(tier, def.GetTag(RunRemixScreen.HasDiamondQuality) == 1, def.GetTag(RunRemixScreen.HasSignatureQuality) == 1);
    }

    // ---- Ascension.

    private static void StateSet(AdventureDungeonCrawlPlayMat __instance, AdventureDungeonCrawlPlayMat.PlayMatState state)
    {
        try
        {
            AdventureDungeonCrawlPlayMat.PlayMatState now = __instance.GetPlayMatState();
            if (now == state && (state == AdventureDungeonCrawlPlayMat.PlayMatState.SHOWING_OPTIONS || state == AdventureDungeonCrawlPlayMat.PlayMatState.SHOWING_NEXT_BOSS))
                matShows++;
            if (now != AdventureDungeonCrawlPlayMat.PlayMatState.SHOWING_OPTIONS)
            {
                HideArchetypes(keepPrices: NativeRunShop.IsOpen);
                if (!NativeRunShop.IsOpen) NativeRunRelicStrips.OfferGone();
            }
        }
        catch (Exception error) { log?.LogWarning("RUN_REMIX_UI mat state not followed: " + error.Message); }
        try
        {
            bool shown = state == AdventureDungeonCrawlPlayMat.PlayMatState.SHOWING_NEXT_BOSS && RunScreen(out RunDefinition definition, out _)
                && definition.Remix.MaxAscension > 0;
            UIBButton back = AdventureDungeonCrawlDisplay.Get()?.m_BackButton;
            if (!shown || back == null)
            {
                if (ascensionButton != null) ascensionButton.gameObject.SetActive(false);
                return;
            }
            if (ascensionButton == null || ascensionButton.transform.parent != back.transform.parent)
            {
                if (ascensionButton != null) UnityEngine.Object.Destroy(ascensionButton.gameObject);
                ascensionButton = NativeRunOfferButtons.Create(back, "SoloStoneRunAscensionButton", PressAscension);
            }
            ShowAscension(back);
        }
        catch (Exception error)
        {
            log?.LogWarning("RUN_REMIX_UI ascension button failed: " + error.Message);
            if (ascensionButton != null) ascensionButton.gameObject.SetActive(false);
        }
    }

    private static void ShowAscension(UIBButton back)
    {
        if (ascensionButton == null || back == null || !RunScreen(out RunDefinition definition, out RunState run)) return;
        bool active = run != null && run.Status == RunStatus.Active;
        int level = active ? run.Remix.Ascension : LocalLadder.Profile.AscensionOf(definition).Next;
        ascensionButton.SetText(RunRemixScreen.AscensionLabel(level, LocalNativeText.ClientLocale()));
        NativeButtonKit.Fit(ascensionButton, 1f);
        NativeRunOfferButtons.Place(ascensionButton, back, 1);
        ascensionButton.gameObject.SetActive(true);
        // A run keeps the level it started at: the button only names it.
        ascensionButton.SetEnabled(!active);
    }

    private static void PressAscension()
    {
        try
        {
            NextAscension();
            ShowAscension(AdventureDungeonCrawlDisplay.Get()?.m_BackButton);
        }
        catch (Exception error) { log?.LogWarning("RUN_REMIX_UI ascension not changed: " + error.Message); }
    }

    // The next run's Ascension goes up one, or back to none after the highest unlocked (also from the hero picker: NativeRunRoute).
    internal static void NextAscension()
    {
        try
        {
            RunDefinition definition = NativeRunModes.Current;
            RunState run = NativeRunModes.RunOf(definition);
            if (definition == null || (run != null && run.Status == RunStatus.Active)) return;
            LocalProfile profile = LocalLadder.Profile;
            var (unlocked, next) = profile.AscensionOf(definition);
            if (unlocked <= 0)
            {
                Notice(RunRemixScreen.AscensionLabel(0, LocalNativeText.ClientLocale()),
                    RunRemixScreen.AscensionLockedHint(0, definition.Remix.MaxAscension, LocalNativeText.ClientLocale()));
                return;
            }
            int chosen = profile.ChooseAscension(definition, RunRemixScreen.NextAscension(next, unlocked));
            log?.LogInfo("RUN_REMIX_UI next run at Ascension " + chosen + " (unlocked " + unlocked + ")");
        }
        catch (Exception error) { log?.LogWarning("RUN_REMIX_UI ascension not changed: " + error.Message); }
    }

    private static void Notice(string header, string text)
    {
        DialogManager dialogs = DialogManager.Get();
        if (dialogs == null) return;
        dialogs.ShowUniquePopup(new AlertPopup.PopupInfo {
            m_id = "LOCAL_SOLOSTONE_RUN_ASCENSION", m_headerText = header, m_text = text,
            m_showAlertIcon = false, m_iconSet = AlertPopup.PopupInfo.IconSet.None,
            m_responseDisplay = AlertPopup.ResponseDisplay.OK, m_keyboardEscIsCancel = true,
        });
    }
}
