using System;
using System.Collections.Generic;
using System.Linq;
using BepInEx.Logging;
using HarmonyLib;
using MiniJSON;
using UnityEngine;

// Run modes in the client's own adventure screen (Dungeon Run first: adventure 414, mode DUNGEON_CRAWL; plugin/Runs holds the
// rules, RunCatalog the shipped definitions). It is an entry of the Modes screen (NativeModesMenu) while run modes are
// enabled. The client's Dungeon Crawl display reads the run from the save data served here.
internal static class NativeRunModes
{
    private static ManualLogSource log;

    // The public build shows run modes once complete against this engine and this client (a boss for every round, loot
    // for every class, both treasure pools); developer and test-hook builds show every shipped run mode. Decided per mode
    // once the client's cards have loaded.
    internal static bool Enabled => VisibleDefinitions().Count > 0;
    private static bool UseChooser => VisibleDefinitions().Count > 1;
    internal const bool RemixLootOnly = true;

    internal static bool IsVisible(RunDefinition definition)
    {
        if (definition == null) return false;
        // Remix: only the remix's Dungeon Run (RemixMode: "loot" or "balance") is shown, so the Solo Adventures row still opens straight onto it.
        // Upstream's Monster Hunt ("gil") ships in the build but stays hidden until the remix decides to offer it.
        if (RemixLootOnly && definition.Id != RemixMode.Definition) return false;
#if !ENGINE_SOURCE
        return false;
#elif SOLOSTONE_RELEASE
        if (readyById.TryGetValue(definition.Id, out bool cached)) return cached;
        if (!(DefLoader.Get()?.GetAllEntityDefs()?.Count > 0)) return false;
        RunAdmission admission = EngineFor(definition).Admission;
        readyById[definition.Id] = admission.IsReady;
        if (!admission.IsReady)
        {
            log?.LogWarning("RUNMODE " + definition.Id + " hidden, not complete: " + string.Join("; ", admission.Problems()));
            // Which cards block what, so a hidden mode says what to fix.
            foreach (string line in admission.Report()) log?.LogWarning("RUNMODE " + line.Trim());
        }
        return admission.IsReady;
#else
        return true;
#endif
    }

    internal static IReadOnlyList<RunDefinition> VisibleDefinitions() => RunCatalog.All.Where(IsVisible).ToList();

    private static bool IsBonusPlayable(RunDefinition definition)
    {
        if (definition?.BonusChallenge == null || !IsVisible(definition)) return false;
        if (LocalLadder.Profile?.BonusChallengeUnlocked(definition) != true) return false;
#if SOLOSTONE_RELEASE
        return EngineFor(definition).Admission.BonusChallengeAdmitted;
#else
        return true;
#endif
    }
#if ENGINE_SOURCE && SOLOSTONE_RELEASE
    private static readonly Dictionary<string, bool> readyById = new Dictionary<string, bool>(StringComparer.Ordinal);
#endif

    // The default run mode opened directly when only one run mode is visible, or selected first in the adventure chooser.
    internal static RunDefinition Current
    {
        get
        {
            IReadOnlyList<RunDefinition> visible = VisibleDefinitions();
            return visible.FirstOrDefault(d => d.Id == RemixMode.Definition) ?? visible.FirstOrDefault();
        }
    }

    // The remix's hero picker: each crown says how many runs its class has won (NativeHeroCrown).
    private static void PickerCrowns(AbsDeckPickerTrayDisplay __instance)
    {
        try
        {
            var record = GameUtils.GetAdventureDataRecord((int)AdventureConfig.Get().GetSelectedAdventure(), (int)AdventureConfig.Get().GetSelectedMode());
            RunDefinition definition = record == null ? null : DefinitionFor((GameSaveKeyId)record.GameSaveDataServerKey);
            var wins = definition?.Remix.Any == true ? LocalLadder.Profile?.RunWins(definition) : null;
            var buttons = (List<HeroPickerButton>)AccessTools.Field(typeof(AbsDeckPickerTrayDisplay), "m_heroButtons").GetValue(__instance);
            foreach (HeroPickerButton button in buttons)
                NativeHeroCrown.Dress(button, wins?.FirstOrDefault(w => w.Class == button.m_heroClass.ToString())?.Runs ?? 0);
        }
        catch (Exception error) { log.LogWarning("RUNMODE the crowns stay as the client draws them: " + error.Message); }
    }

    // Death Knight in the client's table of per-class run progress (RunSaveData.DeathKnightWins): the picker's crown, the boss count on
    // the run screen and the run's end all read their class there. The wins themselves are the save's, so past ones count too.
    private static void KnowDeathKnight()
    {
        try
        {
            // The client's own Map<,>, whose assembly is not referenced here.
            object classes = AccessTools.Field(typeof(GameSaveDataManager), "AdventureDungeonCrawlClassToSubkeyMapping").GetValue(null);
            if ((bool)AccessTools.Method(classes.GetType(), "ContainsKey").Invoke(classes, new object[] { TAG_CLASS.DEATHKNIGHT })) return;
            int[] keys = RunSaveData.DeathKnightWins;
            AccessTools.Method(classes.GetType(), "Add", new[] { typeof(TAG_CLASS), typeof(GameSaveDataManager.AdventureDungeonCrawlClassProgressSubkeys) })
                .Invoke(classes, new object[] { TAG_CLASS.DEATHKNIGHT, new GameSaveDataManager.AdventureDungeonCrawlClassProgressSubkeys {
                    bossWins = (GameSaveKeySubkeyId)keys[0], runWins = (GameSaveKeySubkeyId)keys[1] } });
            log.LogInfo("RUNMODE the client counts Death Knight's runs too");
        }
        catch (Exception error) { log.LogWarning("RUNMODE Death Knight's wins are not shown: " + error.Message); }
    }

    internal static void Install(Harmony harmony, ManualLogSource logger)
    {
        log = logger;
        NativeRunTelemetry.Install(logger);
        KnowDeathKnight();
        // Single ready mode opens straight onto its screen ("Dungeon Run"); multiple ready modes open the chooser ("Solo Adventures").
        NativeModesMenu.Add(new NativeModesMenu.Entry("ADVENTURE",
            () => UseChooser ? "Solo Adventures" : (VisibleDefinitions().FirstOrDefault()?.Name ?? "Dungeon Run"),
            () => UseChooser
                ? "Play Dungeon Run, Monster Hunt, and more offline solo adventures."
                : "Pick a class and defeat eight bosses in a row. Grow your deck with loot and treasures after every win.",
            () => Enabled, Open));
        NativeRunVisitTest.Install(logger);
        harmony.Patch(AccessTools.Method(typeof(GameMgr), "FindGameWithHero"), prefix: new HarmonyMethod(typeof(NativeRunModes), nameof(FindGameWithHero)));
        harmony.Patch(AccessTools.Method(typeof(GameMgr), "FindGame"), prefix: new HarmonyMethod(typeof(NativeRunModes), nameof(FindGame)));
        harmony.Patch(AccessTools.Method(typeof(AbsDeckPickerTrayDisplay), "SetUpHeroCrowns"), postfix: new HarmonyMethod(typeof(NativeRunModes), nameof(PickerCrowns)));
        harmony.Patch(AccessTools.Method(typeof(AbsDeckPickerTrayDisplay), "OnPlayGameButtonReleased"),
            prefix: new HarmonyMethod(typeof(NativeRunModes), nameof(PickerPlayReleased)));
        try
        {
            if (QueueForGame == null) throw new MissingMethodException("AdventureDungeonCrawlDisplay", "QueueForGame");
            harmony.Patch(AccessTools.Method(typeof(AdventureDungeonCrawlDisplay), "GoToHeroSelectSubscene")
                ?? throw new MissingMethodException("AdventureDungeonCrawlDisplay", "GoToHeroSelectSubscene"),
                prefix: new HarmonyMethod(typeof(NativeRunModes), nameof(HeroSelectAsked)));
        }
        catch (Exception error) { log.LogWarning("RUNMODE direct play of a started run unavailable (Play goes through the hero picker): " + error.Message); }
        harmony.Patch(AccessTools.Method(typeof(EndGameScreen), "Show"), prefix: new HarmonyMethod(typeof(NativeRunModes), nameof(EndScreenShowing)),
            postfix: new HarmonyMethod(typeof(NativeRunModes), nameof(EndScreenShown)));
        // The screen's own continue handler calls ContinueEvents, and so does every reward it shows; both leave the game.
        harmony.Patch(AccessTools.Method(typeof(EndGameScreen), "ContinueEvents"), prefix: new HarmonyMethod(typeof(NativeRunModes), nameof(EndScreenContinueEvents)));
        foreach (string handler in new[] { "ContinueButtonPress_PrevMode", "ContinueButtonPress_Common" })
            harmony.Patch(AccessTools.Method(typeof(EndGameScreen), handler), prefix: new HarmonyMethod(typeof(NativeRunModes), nameof(EndScreenContinue)));
        // remix 8.25 fix: every scene request made while a revive is routing to the map is logged, and a stray one for HUB is turned back.
        try
        {
            var setNextMode = typeof(SceneMgr).GetMethods().FirstOrDefault(m => m.Name == "SetNextMode" && m.GetParameters().Length > 0
                && m.GetParameters()[0].ParameterType == typeof(SceneMgr.Mode)) ?? throw new MissingMethodException("SceneMgr", "SetNextMode");
            harmony.Patch(setNextMode, prefix: new HarmonyMethod(typeof(NativeRunModes), nameof(ReviveSceneRequest)));
        }
        catch (Exception error) { log.LogWarning("RUNMODE revive scene watch unavailable: " + error.Message); }
        harmony.Patch(AccessTools.Method(typeof(GameState), nameof(GameState.HasPetEndgame)), prefix: new HarmonyMethod(typeof(NativeRunModes), nameof(NoPetEndgame)));
        harmony.Patch(AccessTools.Method(typeof(AdventureConfig), "OnAdventureSceneAwake"), postfix: new HarmonyMethod(typeof(NativeRunModes), nameof(AdventureSceneAwake)));
        harmony.Patch(AccessTools.DeclaredMethod(typeof(AdventureConfig), "OnSubSceneChange"), prefix: new HarmonyMethod(typeof(NativeRunModes), nameof(SubSceneSpeaks)));
        harmony.Patch(AccessTools.DeclaredMethod(typeof(DeckTrayDeckTileVisual), "GetGhostedState"), postfix: new HarmonyMethod(typeof(NativeRunModes), nameof(RunDeckRow)));
        harmony.Patch(AccessTools.Method(typeof(AdventureConfig), "ShouldDisplayAdventure"), prefix: new HarmonyMethod(typeof(NativeRunModes), nameof(ShouldDisplayAdventure)));
        harmony.Patch(AccessTools.Method(typeof(AdventureConfig), "CanPlayMode"), prefix: new HarmonyMethod(typeof(NativeRunModes), nameof(CanPlayMode)));
        harmony.Patch(AccessTools.Method(typeof(AdventureConfig), "GetAdventurePlayerShouldSee", Type.EmptyTypes),
            prefix: new HarmonyMethod(typeof(NativeRunModes), nameof(AdventurePlayerShouldSee)));
        harmony.Patch(AccessTools.Method(typeof(AdventureChooserTray), "BackToGameModes"), prefix: new HarmonyMethod(typeof(NativeRunModes), nameof(ChooserBackToModes)));
        harmony.Patch(AccessTools.DeclaredMethod(typeof(GuestHeroPickerTrayDisplay), "OnDestroy"),
            postfix: new HarmonyMethod(typeof(NativeRunModes), nameof(ForgetGuestPickerNavigation)));
        harmony.Patch(AccessTools.Method(typeof(AdventureProgressMgr), "OwnsWing"), prefix: new HarmonyMethod(typeof(NativeRunModes), nameof(OwnsWing)));
        harmony.Patch(AccessTools.Method(typeof(AdventureProgressMgr), "OwnsOneOrMoreAdventureWings"),
            prefix: new HarmonyMethod(typeof(NativeRunModes), nameof(OwnsOneOrMoreWings)));
        harmony.Patch(AccessTools.Method(typeof(AdventureProgressMgr), "IsWingEventActive"), prefix: new HarmonyMethod(typeof(NativeRunModes), nameof(WingEventActive)));
        harmony.Patch(AccessTools.Method(typeof(AdventureProgressMgr), "CanPlayScenario"), prefix: new HarmonyMethod(typeof(NativeRunModes), nameof(CanPlayScenario)));
        harmony.Patch(AccessTools.Method(typeof(AdventureProgressMgr), "HasDefeatedScenario", new[] { typeof(int), typeof(bool).MakeByRefType() }),
            prefix: new HarmonyMethod(typeof(NativeRunModes), nameof(HasDefeatedScenario)));
        harmony.Patch(AccessTools.Method(typeof(AdventureProgressMgr), "GetRewardsForDefeatingScenario"),
            prefix: new HarmonyMethod(typeof(NativeRunModes), nameof(RewardsForDefeatingScenario)));
        harmony.Patch(AccessTools.Method(typeof(AdventureDungeonCrawlDisplay), "OnBackButtonPress"), prefix: new HarmonyMethod(typeof(NativeRunModes), nameof(DisplayBack)));
        harmony.Patch(AccessTools.Method(typeof(AdventureDungeonCrawlDisplay), "OnNavigateBack"), prefix: new HarmonyMethod(typeof(NativeRunModes), nameof(NavigateBack)));
        harmony.Patch(AccessTools.PropertyGetter(typeof(AdventureDataDbfRecord), nameof(AdventureDataDbfRecord.DungeonCrawlIsRetireSupported)),
            postfix: new HarmonyMethod(typeof(NativeRunModes), nameof(RetireSupported)));
        harmony.Patch(AccessTools.Method(typeof(AdventureDungeonCrawlDisplay), "OnRetirePopupResponse"), prefix: new HarmonyMethod(typeof(NativeRunModes), nameof(RetireAnswered)));
        // Skip and Reroll on the reward screen (NativeRunOfferButtons draws them): each call reads the run as it is now.
        NativeRunOfferButtons.Actions = new NativeRunOfferButtons.RunOfferActions {
            RerollsLeft = () => OfferRun(out RunEngine engine, out RunState run) ? engine.RerollsLeft(run) : 0,
            Rerolls = () => OfferRun(out RunEngine engine, out RunState run) && engine.OfferTakesRerolls(run),
            Reroll = () => Change((engine, profile) => profile.RerollRunOffer(engine), (engine, run) => engine.Reroll(run)),
            CanSkip = () => OfferRun(out RunEngine engine, out RunState run) && engine.CanSkip(run),
            Skip = () => NativeRunVisitTest.Active ? Change(null, (engine, run) => engine.Skip(run))
                : FlushFailedStart() && OfferRun(out RunEngine engine, out RunState before) && SkipNoting(engine, before),
            OfferKind = () => OfferRun(out _, out RunState run) ? run.Offer?.Kind.ToString() : null,
        };
        // remix 8.5: the run shop's tabs and pages (NativeRunShop); purchases go through the run's own choice (ChooseRunReward).
        NativeRunShop.Actions = new NativeRunShop.ShopActions {
            Current = () => OfferRun(out RunEngine engine, out RunState run) ? Tuple.Create(engine, run) : null,
            Show = tab => Change((engine, profile) => profile.ShowRunShop(engine, tab), (engine, run) => engine.ShopShow(run, tab)),
            Turn = step => Change((engine, profile) => profile.TurnRunShopPage(engine, step), (engine, run) => engine.ShopTurnPage(run, step)),
            ShowPage = (tab, page) => Change((engine, profile) => profile.ShowRunShopPage(engine, tab, page), (engine, run) => engine.ShopShow(run, tab, page)),
            RemoveCard = card => Change((engine, profile) => profile.RemoveRunShopCard(engine, card), (engine, run) => engine.ShopRemoveCard(run, card)),
        };
        // remix lab UI: the lab's rarity buttons show their rarity's craft page (NativeRunLab).
        NativeRunLab.Actions = new NativeRunLab.LabActions {
            ShowCraftPage = page => Change((engine, profile) => profile.ShowRunLabPage(engine, page), (engine, run) => engine.ShopShow(run, RunShopTab.Craft, page)),
        };
        harmony.Patch(AccessTools.Method(typeof(RewardPopups), "ShowRewardsForAdventureUnlocks"), prefix: new HarmonyMethod(typeof(NativeRunModes), nameof(AdventureUnlocks)));
        harmony.Patch(AccessTools.Method(typeof(RewardUtils), nameof(RewardUtils.ShowReward), new[] {
            typeof(UserAttentionBlocker), typeof(Reward), typeof(bool), typeof(Vector3), typeof(Vector3),
            typeof(AnimationUtil.DelOnShownWithPunch), typeof(object)
        }), prefix: new HarmonyMethod(typeof(NativeRunModes), nameof(ScaleRunReward)));
        harmony.Patch(AccessTools.Method(typeof(AdventureDungeonCrawlDisplay), "OnRewardOptionSelected"), postfix: new HarmonyMethod(typeof(NativeRunModes), nameof(RewardChosen)));
    }

    // remix 9.7: the client paints a deck's row red when the card does not fit a Death Knight's three runes. A run has no deck rules: every
    // card in its deck is played as any other.
    private static void RunDeckRow(ref CollectionDeckTileActor.GhostedState __result)
    {
        if (__result != CollectionDeckTileActor.GhostedState.RED || !Enabled || !SceneMgr.IsInitialized()) return;
        SceneMgr.Mode mode = SceneMgr.Get().GetMode();
        if (InRunMode || mode == SceneMgr.Mode.LETTUCE_MAP) __result = CollectionDeckTileActor.GhostedState.NONE;
    }

    private static bool ShouldDisplayAdventure(AdventureDbId adventureId, ref bool __result)
    {
        if (!Enabled) return true;
        __result = RunCatalog.ForAdventure((int)adventureId) is { } definition && IsVisible(definition);
        return false;
    }

    private static bool CanPlayMode(AdventureDbId adventureId, AdventureModeDbId modeId, ref bool __result)
    {
        if (!Enabled) return true;
        RunDefinition definition = RunCatalog.ForAdventure((int)adventureId);
        if (definition == null) return true;
        if ((int)modeId == definition.Client.Mode) __result = IsVisible(definition);
        else if (definition.BonusChallenge != null && modeId == AdventureModeDbId.BONUS_CHALLENGE) __result = IsBonusPlayable(definition);
        else return true;
        return false;
    }

    private static bool AdventurePlayerShouldSee(ref AdventureDbId __result)
    {
        if (!Enabled) return true;
        if (Shown is { } shown && IsVisible(shown)) { __result = (AdventureDbId)shown.Client.Adventure; return false; }
        if (Current is { } def) { __result = (AdventureDbId)def.Client.Adventure; return false; }
        return true;
    }

    private static bool ChooserBackToModes()
    {
        if (!Enabled) return true;
        Trace("chooser back: modes");
        NativeModesMenu.Open();
        return false;
    }

    private static void ForgetGuestPickerNavigation()
    {
        // Starting a fight can destroy the picker without going through its normal Back path.
        // The orphaned handler returns false and blocks the chooser's handler underneath it.
        if (Enabled && GuestHeroPickerTrayDisplay.Get() == null)
            Navigation.RemoveHandler(GuestHeroPickerTrayDisplay.OnNavigateBack);
    }

    private static bool OwnsWing(int wing, ref bool __result)
    {
        if (!Enabled || !RunCatalog.All.Any(d => IsVisible(d) && d.Client.AllWings().Contains(wing))) return true;
        __result = true;
        return false;
    }

    private static bool OwnsOneOrMoreWings(AdventureDbId adventureID, ref bool __result)
    {
        if (!Enabled || !(RunCatalog.ForAdventure((int)adventureID) is { } definition) || !IsVisible(definition)) return true;
        __result = true;
        return false;
    }

    private static bool WingEventActive(int wing, ref bool __result)
    {
        if (!Enabled || !RunCatalog.All.Any(d => IsVisible(d) && d.Client.AllWings().Contains(wing))) return true;
        __result = true;
        return false;
    }

    private static bool CanPlayScenario(int scenarioID, ref bool __result)
    {
        if (!Enabled) return true;
        if (RunCatalog.ForScenario(scenarioID) is { } runDef && IsVisible(runDef)) { __result = true; return false; }
        if (RunCatalog.ForBonusScenario(scenarioID) is { } bonusDef && IsVisible(bonusDef)) { __result = IsBonusPlayable(bonusDef); return false; }
        return true;
    }

    private static bool HasDefeatedScenario(int scenarioID, ref bool hasUnackedProgress, ref bool __result)
    {
        if (!Enabled || !(RunCatalog.ForBonusScenario(scenarioID) is { } bonusDef)) return true;
        hasUnackedProgress = false;
        __result = LocalLadder.Profile?.BonusChallengeDefeated(bonusDef) == true;
        return false;
    }

    private static bool RewardsForDefeatingScenario(int scenarioID, ref List<RewardData> __result)
    {
        if (!Enabled || !(RunCatalog.ForBonusScenario(scenarioID) is { } bonusDef)) return true;
        __result = bonusDef.CardBackRewards
            .Where(r => r.When == "bonusChallenge" && GameDbf.CardBack?.GetRecord(r.CardBack) != null)
            .Select(r => (RewardData)new CardBackRewardData(r.CardBack))
            .ToList();
        return false;
    }

    // With one ready mode, Back returns to the Modes screen; with multiple ready modes, Back pops to the adventure chooser.
    private static bool DisplayBack()
    {
        if (!InRunMode) return true;
        if (UseChooser) { Trace("display back: chooser"); AdventureConfig.Get().SubSceneGoBack(); return false; }
        string way = NativeRunVisitTest.Active ? "modes" : RunRouteRules.Back(RunActive, NativeRunRoute.NoHome);
        Trace("display back: " + way);
        if (way == "stay") return false;
        if (way == "picker") { ToHeroPicker("the run's end was left"); return false; }
        NativeRunVisitTest.End("Back");
        NativeModesMenu.Open();
        return false;
    }

    // The client's own back (Escape, the controller's back button) goes through the client's navigation, whose handler here
    // stepped back to the chooser on the subscene stack. In single-mode it goes to the Modes screen; in multi-mode it pops
    // to the chooser, answering true as the client's handler does once it has gone back.
    private static bool NavigateBack(ref bool __result)
    {
        if (!InRunMode || AdventureDungeonCrawlDisplay.Get() == null
            || AdventureConfig.Get().CurrentSubScene != Assets.AdventureData.Adventuresubscene.DUNGEON_CRAWL) return true;
        var playMat = AdventureDungeonCrawlDisplay.Get().m_playMat;
        if (playMat != null && playMat.GetPlayMatState() == AdventureDungeonCrawlPlayMat.PlayMatState.TRANSITIONING_FROM_PREV_STATE) return true;
        if (UseChooser) { Trace("navigation back: chooser"); AdventureConfig.Get().SubSceneGoBack(); __result = true; return false; }
        string way = NativeRunVisitTest.Active ? "modes" : RunRouteRules.Back(RunActive, NativeRunRoute.NoHome);
        Trace("navigation back: " + way);
        if (way == "stay") { __result = false; return false; }
        if (way == "picker") { ToHeroPicker("the run's end was left"); __result = true; return false; }
        NativeRunVisitTest.End("back");
        NativeModesMenu.Open();
        __result = true;
        return false;
    }

    // The client always loads the Retire widget and shows it only on the active run screen.
    private static void RetireSupported(AdventureDataDbfRecord __instance, ref bool __result)
    {
        if (__result || !Enabled) return;
        RunDefinition definition = RunCatalog.ForAdventure(__instance.AdventureId);
        if (definition == null || !IsVisible(definition)) return;
        __result = __instance.AdventureId == definition.Client.Adventure && __instance.ModeId == definition.Client.Mode;
    }

    // The screen's Retire, confirmed. The client's own answer leaves the screen first (its Back) and saves after, so a save
    // that is refused would leave the player off the screen with the run still on. A run mode saves first, with the
    // client's own request (answered by Write below), and leaves only once it is in the save. Refused,
    // the client's own handling shows its failure popup and brings the Retire button back: nothing moved, and Retire can be
    // chosen again. Cancel stays the client's: the button returns.
    private static readonly System.Reflection.MethodInfo RetireRefused = AccessTools.Method(typeof(AdventureDungeonCrawlDisplay), "HandleRetireSuccessOrFail");

    private static bool RetireAnswered(AdventureDungeonCrawlDisplay __instance, AlertPopup.Response response)
    {
        if (!InRunMode || response == AlertPopup.Response.CANCEL) return true;
        if (NativeRunVisitTest.Leave("Retire")) return false;
        bool handled = false;
        void Answered(bool saved)
        {
            if (handled) return;
            handled = true;
            try
            {
                if (saved)
                {
                    if (UseChooser) { Trace("retire saved: chooser"); AdventureConfig.Get().SubSceneGoBack(); }
                    else ToHeroPicker("retire saved");
                }
                // The client's answer to a refused save, unless the screen was left meanwhile.
                else if (__instance != null) RetireRefused.Invoke(__instance, new object[] { false });
            }
            catch (Exception error) { log?.LogError("RUNMODE retire answer not handled: " + error.Message); }
        }
        // The client's own request. False from it: the save was not even taken (a request for the key is pending).
        if (!GameSaveDataManager.Get().SaveSubkey(new GameSaveDataManager.SubkeySaveRequest((GameSaveKeyId)Shown.Client.ServerKey,
                GameSaveKeySubkeyId.DUNGEON_CRAWL_IS_RUN_RETIRED, 1L), Answered)) Answered(false);
        return false;
    }

    // A won run's end sequence hands its last step (the run marked seen, Back enabled) to the client's reward popups for the
    // adventure's unlocks, whose "all shown" never fires offline. A run mode has no such unlocks: with none to show, that
    // step runs at once.
    private static bool AdventureUnlocks(List<AdventureHeroPowerDbfRecord> unlockedHeroPowers, List<AdventureDeckDbfRecord> unlockedDecks,
        List<AdventureLoadoutTreasuresDbfRecord> unlockedLoadoutTreasures, List<AdventureLoadoutTreasuresDbfRecord> upgradedLoadoutTreasures, Action callback)
    {
        if (!InRunMode || unlockedHeroPowers?.Count > 0 || unlockedDecks?.Count > 0 || unlockedLoadoutTreasures?.Count > 0 || upgradedLoadoutTreasures?.Count > 0)
            return true;
        Trace("run end: no adventure unlocks to show");
        callback?.Invoke();
        return false;
    }

    // A chosen bundle or treasure goes into the deck tray card by card (BasePhoneDeckTray.AddCard), which leaves the tray's
    // card count as it was; the client sets the count only when it loads a whole deck. The choice is already saved by now
    // (the client's save request is answered in place), so the count is set from the run: its cards and passive treasures.
    private static readonly System.Reflection.FieldInfo TrayDeck = AccessTools.Field(typeof(AdventureDungeonCrawlDeckTray), "m_deck");
    private static readonly System.Reflection.MethodInfo TrayCountUpdated = AccessTools.Method(typeof(BasePhoneDeckTray), "OnCardCountUpdated");

    private static void RewardChosen(AdventureDungeonCrawlDisplay __instance)
    {
        if (!InRunMode || Shown == null) return;
        try
        {
            RunState run = RunOf(Shown);
            var tray = __instance.m_dungeonCrawlDeckTray;
            if (run == null || run.Status != RunStatus.Active || tray == null) return;
            int count = run.Deck.Count + run.Passives.Count;
            var deck = (CollectionDeck)TrayDeck.GetValue(tray);
            TrayCountUpdated.Invoke(tray, new object[] { count, deck?.GetMaxCardCount() ?? count });
            Trace("deck tray count " + count);
        }
        catch (Exception error) { log?.LogWarning("RUNMODE deck tray count not updated: " + error.Message); }
    }

    // A run fight ends on the client's own victory or defeat screen: its banner, then "Click to continue". A click goes back to
    // the run mode's adventure screen, which shows the run as it now stands.
    // remix 8.25: on DEFEAT with the run's one revive on offer (LeaveEndScreen), the client's own two-button popup asks: Revive or End run.
    // Before the screen shows anything, it waits for its rewards, achievements and cache to be ready. None of them load for a
    // run fight (UpdateRewards is skipped), so they are marked ready here; without that
    // the screen waited for good, and only the hitbox listener below answered a click. The player's pet does not frame the
    // screen either: HasPetEndgame turns the end screen towards the pet. We start the pet XP bar after this screen.
    private static void EndScreenShowing(EndGameScreen __instance)
    {
        if (!OwnsMatch) return;
        foreach (string ready in new[] { "m_netCacheReady", "m_achievesReady", "m_rewardsLoaded" })
            AccessTools.Field(typeof(EndGameScreen), ready).SetValue(__instance, true);
        foreach (string none in new[] { "m_shouldShowRankChange", "m_shouldShowRankedCardBackProgress", "m_shouldShowRewardXpGains" })
            AccessTools.Field(typeof(EndGameScreen), none).SetValue(__instance, false);
    }

    private static bool NoPetEndgame(ref bool __result)
    {
        if (!OwnsMatch) return true;
        __result = false;
        return false;
    }

    internal static string FightXpHero => phase == FightPhase.Ended && fightXp is { } xp
        && xp.ClassXpAfter > xp.ClassXpBefore ? xp.Hero : null;

    // The scoop may show before the frame observer settles. Publish only the XP returned by a successful commit.
    internal static bool PresentFightXp()
    {
        if (!TrySettleFight() || !(fightXp is { } xp)) return false;
        try { return NativeUIProbe.PublishHeroXp(xp.Hero, xp.ClassXpBefore, xp.ClassXpAfter); }
        catch (Exception error) { log?.LogWarning("RUNMODE hero XP display: " + error.Message); return false; }
    }

    // A way out even if the client's flow stalls before it registers its own continue handler.
    private static void EndScreenShown(EndGameScreen __instance)
    {
        if (!OwnsMatch || __instance?.m_hitbox == null) return;
        string shownFight = fightId;
        __instance.m_hitbox.AddEventListener(UIEventType.RELEASE, _ => {
            if (fightId == shownFight) EndScreenContinue();
        });
        Trace("fight " + fightId + " end screen shown");
    }

    private static bool EndScreenContinueEvents(ref bool __result)
    {
        if (!OwnsMatch) return true;
        __result = false;
        return EndScreenContinue();
    }

    // The client's continue chain shows what it has to show (the pet's XP among it) and ends by leaving for the client's own
    // previous mode: a run fight answers every way into it here. The hitbox listener above and the screen's own handler both
    // answer one click.
    private static bool EndScreenContinue()
    {
        if (!OwnsMatch) return true;
        if (!SceneMgr.IsInitialized() || !InPetScene(SceneMgr.Get())) return false;
        if (continued == Time.frameCount) return false;
        continued = Time.frameCount;
        if (PetMomentActive)
        {
            NativePetMoment.ContinueRunFight();
            return false;
        }
        if (phase == FightPhase.Staged && fightMatch.Game?.State != SabberStoneCore.Enums.State.COMPLETE) return false;
        if (!TrySettleFight())
        {
            if (++saveRefusals < SaveAttempts) Notice(NoticeText("run.mode.notice.save.retry", "The fight result could not be saved. Select Continue again to retry."));
            else
            {
                GiveUpFight();
                Notice(NoticeText("run.mode.notice.save.discard", "The fight result could not be saved, so this fight does not count. Select Continue to go back."));
            }
            return false;
        }
        if (phase != FightPhase.Ended || leaving) return false;
        if (!petMomentAttempted && !LocalProfile.RunRewardsOff && fightXp is { } xp)
        {
            string presentingFight = fightId;
            petMomentAttempted = true;
            PetMomentActive = true;
            petLastProgress = Time.realtimeSinceStartup;
            if (NativePetMoment.PresentRunFight(fightId, xp, () => {
                if (!PetMomentActive || fightId != presentingFight) return;
                PetMomentActive = false;
                if (SceneMgr.IsInitialized() && InPetScene(SceneMgr.Get())) LeaveEndScreen();
            })) return false;
            PetMomentActive = false;
        }
        LeaveEndScreen();
        return false;
    }

    private static void LeaveEndScreen()
    {
        leaving = true;
        if (OfferRevive(fightEngine?.Definition ?? Current, fightEngine, LeaveEndScreenNow, true)) return;
        LeaveEndScreenNow();
    }

    // remix 8.25 (improvement 16, option B): a lost run with its revive on offer asks Revive / End run in the client's own popup (its two
    // buttons, no new art). Revive takes the revive and goes on to the map; End run pays the run's end. True when the popup took over.
    // remix 8.70 (the user: the game closed on DEFEAT, and from then on the run's end showed every time and no new run could start):
    // a run whose revive was never answered asks again when it is opened (OpenRun), and then opens.
    private static bool OfferRevive(RunDefinition definition, RunEngine known, Action go, bool afterFight)
    {
        try
        {
            LocalProfile profile = LocalLadder.Profile;
            RunState run = definition == null || profile == null ? null : profile.RunOf(definition);
            RunEngine engine = known ?? (definition == null ? null : EngineFor(definition));
            if (engine == null) return false;
            engine.ReviveEnabled = true;
            if (run == null || !engine.CanRevive(run)) return false;
            string locale = LocalNativeText.ClientLocale();
            void Answer(bool revive)
            {
                try
                {
                    if (revive) { profile.ReviveRun(engine); NativeRunTelemetry.RunEvent(run, definition, "revive"); }
                    else
                    {
                        RunState ended = profile.DeclineRunRevive(engine);
                        NativeRunTelemetry.RunEnded(ended ?? run, definition);
                    }
                    log?.LogInfo("RUNMODE revive " + (revive ? "taken" : "declined") + " run=" + definition.Id
                        + " status=" + profile.RunOf(definition)?.Status + " scene=" + (SceneMgr.IsInitialized() ? SceneMgr.Get().GetMode().ToString() : "-"));
                    // The client's save-data cache still holds the run as served before the fight: serve it as it stands now.
                    Serve((GameSaveKeyId)definition.Client.ServerKey, GameSaveDataManager.Get().ApplyGameSaveDataUpdate);
                    log?.LogInfo("RUNMODE revive answer: the run is served again");
                }
                catch (Exception error) { log?.LogError("RUNMODE revive answer failed: " + error); }
                if (revive && afterFight) { reviveRoute = definition; reviveRouteAt = Time.realtimeSinceStartup; reviveRetried = false; }
                log?.LogInfo("RUNMODE revive answer: " + (afterFight ? "leaving the end screen" : "the run opens"));
                go();
            }
            DialogManager dialogs = DialogManager.Get();
            if (dialogs == null) return false;
            dialogs.ShowPopup(new AlertPopup.PopupInfo {
                m_headerText = PluginText.Pick(locale, "run.mode.revive.header", "DEFEAT", "DERROTA"),
                m_text = PluginText.Pick(locale, "run.mode.revive.body", "You have 1 life left in this run", "Te queda 1 vida en esta run"),
                m_showAlertIcon = false, m_iconSet = AlertPopup.PopupInfo.IconSet.None,
                m_responseDisplay = AlertPopup.ResponseDisplay.CONFIRM_CANCEL,
                m_confirmText = PluginText.Pick(locale, "run.mode.revive.confirm", "Revive", "Revivir"),
                m_cancelText = PluginText.Pick(locale, "run.mode.revive.cancel", "End run", "Terminar run"),
                m_keyboardEscIsCancel = false,
                m_responseCallback = (response, data) => Answer(response == AlertPopup.Response.CONFIRM)
            });
            log?.LogInfo("RUNMODE revive offered run=" + definition.Id + (afterFight ? "" : " (left unanswered before)"));
            return true;
        }
        catch (Exception error) { log?.LogWarning("RUNMODE revive offer failed: " + error.Message); return false; }
    }

    // remix 8.25 fix: after a taken revive the scene must land on the map. A request for HUB the plugin did not make (the client's own
    // post-game route) while the map is on its way is turned back to the map; if the scene still ends up elsewhere, the run's adventure
    // screen opens once (the run continues there).
    private static RunDefinition reviveRoute;
    private static float reviveRouteAt;
    private static bool reviveRetried;

    private static void ReviveSceneRequest(ref SceneMgr.Mode __0)
    {
        if (reviveRoute == null) return;
        try
        {
            log?.LogInfo("RUNMODE revive route: scene request " + __0 + " (" + (Time.realtimeSinceStartup - reviveRouteAt).ToString("0.0") + " s after the answer)\n"
                + string.Join(" < ", new System.Diagnostics.StackTrace(2, false).GetFrames().Take(8).Select(f => f.GetMethod()?.DeclaringType?.Name + "." + f.GetMethod()?.Name)));
            if (__0 == SceneMgr.Mode.HUB && Time.realtimeSinceStartup - reviveRouteAt < 10f && SceneMgr.IsInitialized()
                && SceneMgr.Get().GetNextMode() == SceneMgr.Mode.LETTUCE_MAP)
            {
                log?.LogWarning("RUNMODE revive route: a request for HUB while the map is loading is turned back to the map");
                __0 = SceneMgr.Mode.LETTUCE_MAP;
            }
        }
        catch (Exception error) { log?.LogWarning("RUNMODE revive route watch: " + error.Message); }
    }

    private static void WatchReviveRoute()
    {
        if (reviveRoute == null) return;
        var scene = SceneMgr.IsInitialized() ? SceneMgr.Get() : null;
        if (scene == null || scene.IsTransitioning() || Time.realtimeSinceStartup - reviveRouteAt < 1f) return;
        SceneMgr.Mode mode = scene.GetMode();
        if (mode == SceneMgr.Mode.GAMEPLAY && Time.realtimeSinceStartup - reviveRouteAt < 20f) return;
        if (mode == SceneMgr.Mode.LETTUCE_MAP) { log?.LogInfo("RUNMODE revive route: the map is open"); reviveRoute = null; return; }
        RunDefinition definition = reviveRoute;
        if (reviveRetried || mode == SceneMgr.Mode.ADVENTURE)
        {
            log?.LogInfo("RUNMODE revive route: done in " + mode);
            reviveRoute = null;
            return;
        }
        reviveRetried = true;
        log?.LogWarning("RUNMODE revive route: the scene is " + mode + ", not the map; the run's adventure screen opens");
        OpenRun(definition, false);
    }

    private static void LeaveEndScreenNow()
    {
        // remix 8.13: a run on the map's third layout goes straight back to the map when the fight left nothing to choose.
        // remix 8.30: not after a revive. A won fight always reaches the map from the adventure screen (its rewards first); the map
        // opened straight from the lost fight's end screen hung on loading (8.27 and 8.28 logs). The revived run takes the same way
        // as a win: the adventure screen, which opens the map by itself when nothing is left to choose.
        if (reviveRoute == null && OpenMapDirectly("fight " + fightId + " end screen continued")) return;
        if (reviveRoute != null) Trace("fight " + fightId + " revived: the adventure screen first, then the map");
        Trace("fight " + fightId + " end screen continued: back to the adventure screen");
        // remix 9.23: with nothing to choose there, the run screen is only a way to the map: the loading screen stays black over it.
        RunDefinition definition = fightEngine?.Definition ?? Current;
        RunState run = definition == null || fightIsBonus ? null : LocalLadder.Profile?.RunOf(definition);
        if (run != null && Enabled && NativeRunMap.Enabled && RunRouteRules.CurtainAfterFight(run.Status == RunStatus.Active, run.Remix.Map && MapReady(run),
                run.Offer != null, run.PendingRewards.Count > 0))
            NativeRunCurtain.Arm("fight " + fightId + (reviveRoute != null ? " revived" : " over") + ", nothing to choose before the map");
        OpenRun(definition, fightIsBonus);
    }

    // remix 8.13: the run is on the map's third layout, between two fights with nothing to choose: its map opens (no Play press, no
    // next-opponent screen). False when it is not (the caller shows the run screen as before, which also has the rewards to choose).
    private static bool OpenMapDirectly(string why)
    {
        RunDefinition definition = Current;
        LocalProfile profile = LocalLadder.Profile;
        RunState run = definition == null || profile == null ? null : profile.RunOf(definition);
        if (!Enabled || run == null || !run.Remix.Map || run.Remix.MapVersion < 3 || !NativeRunMap.Wants(run)) return false;
        Trace(why + ": the map opens, not the adventure screen");
        return NativeRunMap.Open(definition, EngineFor(definition), run);
    }

    // remix 8.13: after a choice (a reward picked, a visit left by choosing) the run on the map's third layout has nothing left to
    // choose: the map opens by itself once the screen has settled, as it does after a fight with nothing to pick.
    // remix 8.43 (the user, 14/12: "saltar la pantalla del mazo con el botón PLAY"): the starting choices too, and the run screen
    // with nothing to choose (a run resumed from Modes, a screen the run came back to) opens the map by itself, no Play press.
    // remix 9.4: at once when the client is done with the choice and asks for the next-opponent screen, which is skipped
    // (NativeRunRoute.MapDue). The map's Back leaves for the Modes screen, so the run screen is never a stop of its own.
    private static float choiceSeenAt, choiceChecked, idleSince;

    // The run on screen goes on to its map: nothing left to choose, on the third layout (NativeRunRoute skips the boss's card).
    internal static bool MapNext()
    {
        // remix 9.13: a fight that has ended does not hold it back: after a revive the client draws this screen while it still loads, before
        // the fight lets go, and showed the boss's card with its Play for a second on the way to the map.
        if (!InRunMode || OwnsMatch && phase != FightPhase.Ended || NativeRunVisitTest.Active || !(Shown is { } definition) || definition != Current) return false;
        return MapReady(LocalLadder.Profile?.RunOf(definition));
    }

    private static bool MapReady(RunState run) => run != null && NativeRunMap.Wants(run) && run.Remix.MapVersion >= 3;

    private static void OpenMapWhenChosen()
    {
        if (!Enabled || !NativeRunMap.Enabled) return;
        float now = Time.realtimeSinceStartup;
        if (now - choiceChecked < 0.25f) return;
        choiceChecked = now;
        var scene = SceneMgr.IsInitialized() ? SceneMgr.Get() : null;
        RunDefinition definition = Current;
        LocalProfile profile = LocalLadder.Profile;
        RunState run = definition == null || profile == null ? null : profile.RunOf(definition);
        if (run == null || run.Status != RunStatus.Active || !run.Remix.Map || run.Remix.MapVersion < 3) { choiceSeenAt = 0; idleSince = 0; return; }
        if (run.Offer != null || run.PendingRewards.Count > 0) { choiceSeenAt = now; idleSince = 0; return; }
        if (scene == null || scene.IsTransitioning() || scene.GetMode() != SceneMgr.Mode.ADVENTURE || NativeRunRemixUI.Choosing || OwnsMatch
            || AdventureDungeonCrawlDisplay.Get() == null || NativeRunCurtain.Pending) { idleSince = 0; return; }
        bool chosen = choiceSeenAt > 0;
        if (NativeRunRoute.MapDue)
        {
            // Not while the scene or its subscene is still moving: the client would refuse the change of scene.
            if (!NativeUIProbe.SceneSettled || AdventureScene.Get()?.IsTransitioning() == true) return;
        }
        else if (chosen) { if (now - choiceSeenAt < 1.5f) return; }
        else
        {
            if (idleSince <= 0) { idleSince = now; return; }
            if (now - idleSince < 1.5f) return;
        }
        choiceSeenAt = 0;
        idleSince = 0;
        if (!NativeRunMap.Wants(run)) return;
        Trace("run " + definition.Id + (chosen ? " has nothing left to choose" : " is on the run screen with nothing to choose") + ": the map opens");
        if (!NativeRunRoute.MapDue) AdventureDungeonCrawlDisplay.Get()?.EnablePlayButton();
        if (!NativeRunMap.Open(definition, EngineFor(definition), run)) NativeRunRoute.ShowSkippedBoss();
    }

    private static bool leaving, petMomentAttempted;
    internal static bool PetMomentActive { get; private set; }
    private static float petLastProgress;
    private static int continued = -1, saveRefusals;
    // How often the end screen's continue may find the result unsaved before the fight is given up. The first refusals only
    // ask to try again (a save file can be busy for a moment): a save that refuses the result every time would otherwise hold
    // the player in the finished game for good.
    private const int SaveAttempts = 3;

    // In a run mode's hero picker, Play skips the client's Battle.net login check (offline it opens a reconnect dialog and
    // stops) and does the rest of its own handler: lock the buttons and play.
    private static bool PickerPlayReleased(AbsDeckPickerTrayDisplay __instance)
    {
        if (!InRunMode) return true;
        SetPickerEnabled(__instance, false);
        pickerStarting = __instance;
        try { AccessTools.Method(typeof(AbsDeckPickerTrayDisplay), "PlayGame").Invoke(__instance, null); }
        catch (Exception error) { ReportStartFailure(error); }
        finally { pickerStarting = null; }
        return false;
    }

    private static AbsDeckPickerTrayDisplay pickerStarting;

    private static readonly System.Reflection.MethodInfo QueueForGame = AccessTools.Method(typeof(AdventureDungeonCrawlDisplay), "QueueForGame");

    // The run screen's Play sends a run with no boss defeated yet to the hero picker (OnPlayButtonPress: "m_numBossesDefeated
    // == 0 || !m_isRunActive"), as a retail run starts there. A run that has already started (its opening draft, hero power or
    // challenge chosen on this screen) has its class: the picker's hero would be ignored, so Play asks for the fight straight
    // away (the screen's own QueueForGame, as on every later round).
    private static bool HeroSelectAsked(AdventureDungeonCrawlDisplay __instance)
    {
        try
        {
            RunDefinition definition = InRunMode ? Shown : null;
            if (definition != null && NativeRunVisitTest.Active) { Trace("visit test: no fight from a test run"); return false; }
            RunState run = definition == null ? null : LocalLadder.Profile?.RunOf(definition);
            if (!RunFightGate.PlaysDirectly(run)) return true;
            Trace("run " + definition.Id + " already started (" + run.Class + "): Play skips the hero picker");
            QueueForGame.Invoke(__instance, null);
            return false;
        }
        catch (Exception error)
        {
            log?.LogWarning("RUNMODE direct play failed, the hero picker opens: " + error.Message);
            return true;
        }
    }

    private static void SetPickerEnabled(AbsDeckPickerTrayDisplay picker, bool enabled)
    {
        AccessTools.Method(typeof(AbsDeckPickerTrayDisplay), "SetPlayButtonEnabled").Invoke(picker, new object[] { enabled });
        AccessTools.Method(typeof(AbsDeckPickerTrayDisplay), "SetHeroButtonsEnabled").Invoke(picker, new object[] { enabled });
    }

    // Both screens Play was pressed on get their buttons back, as they do after the client's own failed game search. The hero
    // picker's handler locked its buttons here. The Dungeon Crawl screen's Play (every round after the first) disables itself
    // before it asks for the game and waits for the client's find-game event to enable it again; a start refused here raises
    // no such event, so the screen's own re-enable is called for it (its HandleGameStartupFailure).
    private static void ReportStartFailure(Exception error)
    {
        log?.LogError("RUNMODE fight not started: " + error);
        if (pickerStarting != null)
        {
            RestorePickerSubscene();
            SetPickerEnabled(pickerStarting, true);
        }
        var display = AdventureDungeonCrawlDisplay.Get();
        if (display != null) display.EnablePlayButton();
        var bonus = UnityEngine.Object.FindFirstObjectByType<AdventureBonusChallengeDisplay>();
        if (bonus != null) bonus.m_playButton?.Enable();
        Notice(NoticeText("run.mode.notice.start-failed", "The fight could not start. Select Play to try again."));
    }

    private static void Notice(string text, Action dismissed = null)
    {
        string locale = LocalNativeText.ClientLocale();
        string header = Shown?.Name ?? fightEngine?.Definition.Name ?? "Solo Adventures";
        if (PluginText.IsChinese(locale)) header = PluginText.Get(locale, "run.mode.name", header);
        var info = new AlertPopup.PopupInfo {
            m_id = "solostone.run.notice", m_headerText = header,
            m_text = text, m_responseDisplay = AlertPopup.ResponseDisplay.OK };
        if (dismissed != null) info.m_responseCallback = (response, data) => dismissed();
        DialogManager.Get()?.ShowPopup(info);
    }

    private static string NoticeText(string key, string english, params object[] args) =>
        PluginText.Get(LocalNativeText.ClientLocale(), key, english, args);

    // The run mode the adventure scene has selected, or null.
    private static RunDefinition Shown
    {
        get
        {
            var config = AdventureConfig.Get();
            return config == null ? null : RunCatalog.ForAdventure((int)config.GetSelectedAdventure());
        }
    }

    // The adventure screen is showing a visible shipped run mode.
    private static bool InRunMode => Enabled && SceneMgr.IsInitialized() && SceneMgr.Get().GetMode() == SceneMgr.Mode.ADVENTURE && IsVisible(Shown);
    // remix 8.15 (NativeRunPauseRetire): the run screen is up, and the run mode's run is still on.
    internal static bool OnRunScreen => InRunMode;
    // remix 9.4: the run mode's class-hero picker is up.
    internal static bool OnHeroPicker => InRunMode && AdventureConfig.Get().CurrentSubScene == Assets.AdventureData.Adventuresubscene.MISSION_DECK_PICKER;
    internal static bool RunActive => Current is { } definition && LocalLadder.Profile?.RunOf(definition) is { Status: RunStatus.Active };

    // ---- Boss fights ----
    // Staged: the fight is under way. Settling: its game is over and its result is not in the run yet. Ended: nothing waits on
    // the fight any more (its result is saved, or the fight is given up) until the player leaves its game scene.
    private enum FightPhase { None, Staged, Settling, Ended }
    private static FightPhase phase;
    private static string fightId;
    private static RunEngine fightEngine;
    private static NativeMatch fightMatch;
#if ENGINE_SOURCE
    // The game of the run fight under way, or null.
    internal static SabberStoneCore.Model.Game FightGame => phase == FightPhase.Staged ? fightMatch?.Game : null;
#endif
    private static bool fightIsBonus;
    private static RunFightXp? fightXp;
    // The marker of a fight that did not settle, still on the save because its rollback was refused. Null once it is saved.
    private static (RunDefinition Definition, string Id, bool IsBonus)? failedStart;

    // A run fight owns the current match from staging until the player has left its game scene.
    internal static bool OwnsMatch => phase != FightPhase.None;
    internal static bool OwnsMonsterHuntFight => phase == FightPhase.Staged && fightEngine?.Definition.Id == MonsterHuntAchievements.Mode;

    // Rolls back the marker of a fight that did not settle, as soon as the save takes it. On the save, that marker refuses
    // every ladder, Arena and run start, as a fight still under way would, until a relaunch clears it: so every match start
    // and every scene change asks here first. True when no marker waits.
    internal static bool FlushFailedStart()
    {
        if (failedStart is { } failed && ClearMarker(failed.Definition, failed.Id, failed.IsBonus)) failedStart = null;
        return failedStart == null;
    }

    // Content is admitted against the engine and the client together: a card plays only if both know it. The client is asked
    // for the id the match sends it (NativeMatch.TransportCardId): the engine keeps legacy ids the client renamed, such as the
    // basic Hero Powers (engine DS1h_292, client HERO_05bp), so a boss with a standard hero and Hero Power is admitted.
    // The current run mode's engine and its active run, when that run shows an offer.
    private static bool OfferRun(out RunEngine engine, out RunState run)
    {
        engine = null;
        run = null;
        RunDefinition definition = Current;
        LocalProfile profile = LocalLadder.Profile;
        if (!Enabled || definition == null || (profile == null && !NativeRunVisitTest.Active)) return false;
        run = RunOf(definition);
        if (run == null || run.Status != RunStatus.Active || run.Offer == null) return false;
        engine = EngineFor(definition);
        return true;
    }

    // The anomaly of the shipped run mode's active run (RunEngine.Anomaly: the chosen one, none, or the seed's draw), for the
    // run screen's deck list (NativeRunAnomalyDisplay), with its database id as served (0 for none). False when no run mode's
    // run is active.
    internal static bool ActiveRunAnomaly(out string anomaly, out int dbf)
    {
        anomaly = null;
        dbf = 0;
        RunDefinition definition = Current;
        LocalProfile profile = LocalLadder.Profile;
        if (!Enabled || definition == null || (profile == null && !NativeRunVisitTest.Active)) return false;
        RunState run = RunOf(definition);
        if (run == null || run.Status != RunStatus.Active) return false;
        anomaly = EngineFor(definition).Anomaly(run);
        dbf = anomaly == null ? 0 : Math.Max(0, Dbf(anomaly));
        return true;
    }

    private static RunEngine EngineFor(RunDefinition definition)
    {
        bool Labelled(string id) => ClientBridge.ClientKnowsCard(NativeMatch.TransportCardId(id));
        bool Playable(string id)
        {
            try { return SabberStoneCore.Model.Cards.FromId(id).Implemented && Labelled(id); }
            catch (KeyNotFoundException) { return false; }
        }
#if SOLOSTONE_RELEASE
        const bool developer = false;
#else
        const bool developer = true;
#endif
#if ENGINE_SOURCE
        IRunAffixCards affixCards = RunAffixCards.Engine;
#else
        IRunAffixCards affixCards = null;
#endif
        return new RunEngine(RunAdmission.Evaluate(definition, Playable, Labelled, RunClassCards.ClassCards, affixCards), allowIncomplete: developer, report: message => log?.LogWarning(message)) {
            MapRuns = NativeRunMap.Enabled, ReviveEnabled = true, AffixesOff = !NativeRunAffixMode.On,
            HeroPowerChoiceOff = !NativeRunHeroPowerMode.On,
            GoldenCardsOff = !NativeRunGoldenMode.On }; // remix 8.9: a new run is played on the map (the run's own flag decides after that)
    }

    // The engine of a run mode, for the run map (NativeRunMap).
    internal static RunEngine RunEngineOf(RunDefinition definition) => EngineFor(definition);

    // The client's Dungeon Run play button (and every later adventure's) asks the server for a game with the chosen hero on
    // the adventure's mission. A run mode's mission is played here: the run starts (or continues), its fight is marked
    // under way and staged as an encounter. Any other game goes on to the client's own code.
    private static bool FindGameWithHero(int missionId, int heroCardDbId)
    {
        RunDefinition definition = Enabled ? RunCatalog.ForScenario(missionId) : null;
        if (definition == null || !IsVisible(definition)) return true;
        if (NativeRunVisitTest.Active) { Trace("visit test: no fight from a test run"); return false; }
        try { StartFight(definition, heroCardDbId); }
        catch (Exception error) { ReportStartFailure(error); }
        return false;
    }

    private static bool FindGame(int missionId)
    {
        RunDefinition definition = Enabled ? RunCatalog.ForBonusScenario(missionId) : null;
        if (definition == null || !IsVisible(definition)) return true;
        try { StartBonusFight(definition); }
        catch (Exception error) { ReportStartFailure(error); }
        return false;
    }

    // The seed reserved for the next new run of each mode, so the Round 1 boss previewed on the "Choose" screen is the exact
    // opponent faced once a class is picked and Play is pressed.
    private static readonly Dictionary<string, long> pendingSeeds = new Dictionary<string, long>(StringComparer.Ordinal);

    private static long PendingSeed(RunDefinition definition)
    {
        if (!pendingSeeds.TryGetValue(definition.Id, out long seed))
        {
            seed = BitConverter.ToInt32(Guid.NewGuid().ToByteArray(), 0) & 0x7fffffff;
            pendingSeeds[definition.Id] = seed;
        }
        return seed;
    }

    private static void StartFight(RunDefinition definition, int heroCardDbId)
    {
        LocalProfile profile = LocalLadder.Profile ?? throw new InvalidOperationException("No save is loaded.");
        if (OwnsMatch) throw new InvalidOperationException("A run fight is already staged.");
        // The marker of a fight that did not settle goes off the save before another is set on it.
        if (!FlushFailedStart()) throw new InvalidOperationException("The last fight is still marked on the save.");
        RunEngine engine = EngineFor(definition);
        RunState run = profile.RunOf(definition);
        if (run == null || run.Status != RunStatus.Active)
        {
            // A new run with the class of the hero picked in the client (guest-hero runs use RunClassStart.Hero; class runs use
            // the class's base hero while skins stay cosmetic).
            var hero = SabberStoneCore.Model.Cards.FromAssetId(heroCardDbId) ?? SkinClassHero(heroCardDbId)
                ?? throw new ArgumentException("Unknown hero " + heroCardDbId);
            string cls = hero.Class.ToString();
            string baseHero = definition.ClassStart(cls)?.Hero ?? SabberStoneCore.Model.Cards.HeroCard(hero.Class).Id;
            long seed = PendingSeed(definition);
            DrawCosmetics(definition.Cosmetics, baseHero, seed, out string skin, out int cardBack, out int coin);
            run = profile.StartRun(engine, cls, baseHero, seed, skin, cardBack, coin);
            pendingSeeds.Remove(definition.Id);
            Trace("run started " + definition.Id + " class=" + cls + " hero=" + baseHero + " seed=" + run.Seed
                + (definition.Cosmetics.Any ? " skin=" + (run.HeroSkin ?? "-") + " back=" + run.CardBack + " coin=" + run.Coin : ""));
        }
        // A run that waits for a choice (the opening hero power, challenge or draft of a new run, or a run left mid-choice) has
        // no fight to start: the run screen shows the choice first. The new run keeps the seed, so the previewed boss stays.
        if (RunFightGate.AwaitsChoice(run))
        {
            ShowPendingChoice(definition, run);
            return;
        }
        // remix 8.9: a run on the map starts its fights from the map: Play opens it (the fight node's Play comes back here).
        if (!startingFromMap && NativeRunMap.Wants(run))
        {
            Trace("run " + definition.Id + " is on the map: Play opens it");
            AdventureDungeonCrawlDisplay.Get()?.EnablePlayButton();
            if (NativeRunMap.Open(definition, engine, run)) return;
        }
        LocalRunFight fight = profile.BeginRunFight(engine);
        try
        {
            EncounterSpec encounter = fight.Encounter.ToSpec(definition, Health);
            DressFight(definition.Cosmetics, run, fight.Encounter.Boss.Id, encounter);
            NativeRunRemixUI.DressFight(definition, run, encounter);
#if ENGINE_SOURCE
            // remix 9.13: the options turn the chronos off.
            if (!NativeChronos.On) encounter.PlayerChronos = encounter.NpcChronos = false;
            encounter.PlayerCompanion = NativeCompanions.Pick(0, encounter.PlayerCompanion);
            encounter.NpcCompanion = NativeCompanions.Pick(1, encounter.NpcCompanion);
            encounter.PlayerReinforcement = NativeReinforcements.Pick(0, encounter.PlayerReinforcement);
            encounter.NpcReinforcement = NativeReinforcements.Pick(1, encounter.NpcReinforcement);
#endif
            // remix 8.22: the two loadouts beside the board (NativeRunRelicStrips): the run's passive treasures, the boss's relics
            // and the run's treasures it holds.
            NativeRunRelicStrips.Stage(fight.Id, encounter.PlayerLoadout, encounter.NpcLoadout);
            Trace("fight " + fight.Id + " round=" + fight.Encounter.Round + " boss=" + fight.Encounter.Boss.Id + " health=" + fight.Encounter.PlayerHealth
                + " deck=" + encounter.PlayerDeck.Count + " passives=" + (encounter.PlayerLoadout?.Count ?? 0)
                + " bossLoadout=" + string.Join(",", encounter.NpcLoadout ?? new string[0]) + " bossHand=" + string.Join(",", encounter.NpcHand ?? new string[0])
                + (definition.Cosmetics.Any ? " mission=" + encounter.MissionId + " board=" + encounter.BoardId : ""));
            NativeMatch prepared = ClientBridge.PrepareRunMatch(encounter, Environment.TickCount & 0x7fffffff);
            DebugScenario scenario = null;
#if !SOLOSTONE_RELEASE
            scenario = DebugScenario.Read(null, message => log?.LogWarning(message), ClientBridge.ClientKnowsCard, DebugScenario.RunId, NativeTestControl.DiagnosticsEnabled);
#endif
            fightId = fight.Id;
            fightEngine = engine;
            fightMatch = prepared;
            fightIsBonus = false;
            phase = FightPhase.Staged;
            // remix.8.3 balance log: the run as it goes into the fight (RUN_FIGHT_SUMMARY at its result). Fail-soft.
            NativeRunTelemetry.FightStaged(fight.Id, definition, run, fight.Encounter, encounter, engine);
            ClientBridge.StartRunMatch(prepared, "run:" + fight.Id, scenario);
        }
        catch
        {
            NativeRunRelicStrips.Clear();
            phase = FightPhase.None;
            fightId = null;
            fightEngine = null;
            fightMatch = null;
            fightIsBonus = false;
            failedStart = (definition, fight.Id, false);
            FlushFailedStart();
            throw;
        }
    }

    private static void StartBonusFight(RunDefinition definition)
    {
        LocalProfile profile = LocalLadder.Profile ?? throw new InvalidOperationException("No save is loaded.");
        if (OwnsMatch) throw new InvalidOperationException("A run fight is already staged.");
        if (!FlushFailedStart()) throw new InvalidOperationException("The last fight is still marked on the save.");
        RunEngine engine = EngineFor(definition);
        LocalBonusFight fight = profile.BeginBonusFight(engine);
        try
        {
            Trace("bonus fight " + fight.Id + " scenario=" + fight.Spec.MissionId + " boss=" + fight.Spec.NpcHero
                + " player=" + fight.Spec.PlayerHero + " deck=" + fight.Spec.PlayerDeck.Count);
            NativeMatch prepared = ClientBridge.PrepareRunMatch(fight.Spec, Environment.TickCount & 0x7fffffff);
            DebugScenario scenario = null;
#if !SOLOSTONE_RELEASE
            scenario = DebugScenario.Read(null, message => log?.LogWarning(message), ClientBridge.ClientKnowsCard, DebugScenario.RunId, NativeTestControl.DiagnosticsEnabled);
#endif
            fightId = fight.Id;
            fightEngine = engine;
            fightMatch = prepared;
            fightIsBonus = true;
            phase = FightPhase.Staged;
            ClientBridge.StartRunMatch(prepared, "bonus:" + fight.Id, scenario);
        }
        catch
        {
            phase = FightPhase.None;
            fightId = null;
            fightEngine = null;
            fightMatch = null;
            fightIsBonus = false;
            failedStart = (definition, fight.Id, true);
            FlushFailedStart();
            throw;
        }
    }

    private static bool startingFromMap, visitLeft;

    // remix 8.9: Skip on the reward screen, noting whether it leaves a visit of the map (the shop, the lab or an event, which are
    // all the shop offer, or the training): the offer buttons then ask OpenMapAfterVisit instead of showing the run screen again.
    private static bool SkipNoting(RunEngine engine, RunState before)
    {
        bool visit = before.Remix.Map && engine.ShopOpen(before) || before.Offer?.Kind == RunRewardKind.Training;
        bool done = LocalLadder.Profile.SkipRunReward(engine) != null;
        visitLeft = done && visit;
        return done;
    }

    // remix 8.9: leaving a visit of the map goes straight back to the map (as Play does), not to the run screen's Play. False when
    // the last Skip left no visit, or the run is not on the map or has something else to choose first: the run screen shows then.
    // Nothing is kept for later: a run reloaded mid-visit finds the visit open and leaves it the same way.
    internal static bool OpenMapAfterVisit()
    {
        // remix 8.18: leaving the visit test ends it (the Modes screen opens).
        if (NativeRunVisitTest.Leave("the visit was left")) return true;
        bool visit = visitLeft;
        visitLeft = false;
        RunDefinition definition = Current;
        LocalProfile profile = LocalLadder.Profile;
        RunState run = definition == null || profile == null ? null : profile.RunOf(definition);
        if (!visit || !Enabled || !NativeRunMap.Wants(run)) return false;
        Trace("run " + definition.Id + " left a visit: the map opens again");
        AdventureDungeonCrawlDisplay.Get()?.EnablePlayButton();
        return NativeRunMap.Open(definition, EngineFor(definition), run);
    }

    // remix 8.9: the next fight of the run, started from its map (the fight node's Play). True when the fight is staged.
    internal static bool StartMapFight()
    {
        RunDefinition definition = Current;
        if (!Enabled || definition == null) return false;
        startingFromMap = true;
        try
        {
            // Leaving for the map cleared the run's card texts (NativeRunAffixDisplay.NextMode) and the map serves no run, so the
            // fight's cards would show no affixes: set them again before the match is staged.
            RunState run = LocalLadder.Profile?.RunOf(definition);
            NativeRunAffixDisplay.Refresh(run, NativeRunRemixUI.TierOf(definition), NativeRunRemixUI.Extras(definition, run));
            StartFight(definition, 0);
            return OwnsMatch;
        }
        catch (Exception error)
        {
            log?.LogError("RUNMODE fight from the map not started: " + error);
        Notice(NoticeText("run.mode.notice.start-failed", "The fight could not start. Select Play to try again."));
            return false;
        }
        finally { startingFromMap = false; }
    }

    // remix 8.9: Retire on the run's map gives the run up as the run screen's Retire does (the same steps as RunWriteKind.Retire).
    internal static void RetireFromMap()
    {
        RunDefinition definition = Current;
        LocalProfile profile = LocalLadder.Profile;
        RunState run = definition == null || profile == null ? null : profile.RunOf(definition);
        if (run == null || run.Status != RunStatus.Active) return;
        FlushFailedStart();
        RunState retired = profile.RetireRun(EngineFor(definition));
        if (retired.BossesDefeated > 0) NativeCrafting.RefreshProfileDust(profile);
        NativeRunTelemetry.RunEnded(retired, definition);
        QueueRunRewards(definition, afterRetire: true);
        Trace("run " + definition.Id + " retired from the map");
    }

    // remix 8.9: back from the map to the run screen, which reads the run's save again (a visit opened, a retire made).
    internal static void ReturnFromMap()
    {
        RunDefinition definition = Current;
        if (definition == null) return;
        GameSaveDataManager.Get().ClearLocalData((GameSaveKeyId)definition.Client.ServerKey);
        Open();
    }

    private static readonly System.Reflection.MethodInfo FireSubSceneChange = AccessTools.Method(typeof(AdventureConfig), "FireSubSceneChangeEvent");
    private static readonly System.Reflection.FieldInfo SubSceneBackStack = AccessTools.Field(typeof(AdventureConfig), "m_SubSceneBackStack");
    private static readonly System.Reflection.FieldInfo CurrentSubSceneField = AccessTools.Field(typeof(AdventureConfig), "m_CurrentSubScene");
    private static readonly System.Reflection.FieldInfo PreviousSubSceneField = AccessTools.Field(typeof(AdventureConfig), "m_PreviousSubScene");

    // The run screen, read again from the save, shows the choice the run waits for (the client's treasure screen), as after
    // a fight. The hero picker's own Play has already gone back to the run screen on the subscene stack without telling the
    // scene (GuestHeroPickerTrayDisplay.PlayGame: SubSceneGoBack(fireevent: false), then the game search): the scene is told
    // now, as SubSceneGoBack(true) would, so the picker leaves and the run screen loads over the chooser left on the stack.
    // The run screen asks for its save again because its cached copy is dropped first.
    private static void ShowPendingChoice(RunDefinition definition, RunState run)
    {
        Trace("run waits for its " + run.Offer.Kind + " choice: the run screen shows it");
        GameSaveDataManager.Get().ClearLocalData((GameSaveKeyId)definition.Client.ServerKey);
        var config = AdventureConfig.Get();
        var crawl = Assets.AdventureData.Adventuresubscene.DUNGEON_CRAWL;
        if (pickerStarting != null && config.CurrentSubScene == crawl)
        {
            if (FireSubSceneChange == null) throw new MissingMethodException("AdventureConfig", "FireSubSceneChangeEvent");
            FireSubSceneChange.Invoke(config, new object[] { false });
            return;
        }
        if (config.CurrentSubScene == Assets.AdventureData.Adventuresubscene.MISSION_DECK_PICKER)
        {
            config.SubSceneGoBack();
            return;
        }
        // Play on the run screen itself with a choice waiting (its save was stale): the screen reads the save again when it
        // is opened next.
        AdventureDungeonCrawlDisplay.Get()?.EnablePlayButton();
        Notice(NoticeText("run.mode.notice.reward-first", "Choose your reward first: go back and open the run again to see it."));
    }

    // A start refused after the hero picker's Play leaves the picker up while the subscene stack already stands on the run
    // screen (SubSceneGoBack(fireevent: false)): it is put back as it was, or every retry pops one more screen and the stack
    // runs empty (the client's game-started handler then throws).
    private static void RestorePickerSubscene()
    {
        try
        {
            var config = AdventureConfig.Get();
            var crawl = Assets.AdventureData.Adventuresubscene.DUNGEON_CRAWL;
            if (config == null || config.CurrentSubScene != crawl || SubSceneBackStack == null || CurrentSubSceneField == null) return;
            object stack = SubSceneBackStack.GetValue(config);
            stack.GetType().GetMethod("Push").Invoke(stack, new object[] { crawl });
            CurrentSubSceneField.SetValue(config, Assets.AdventureData.Adventuresubscene.MISSION_DECK_PICKER);
            PreviousSubSceneField?.SetValue(config, crawl);
            Trace("hero picker kept on the subscene stack after a refused start");
        }
        catch (Exception error) { log?.LogWarning("RUNMODE picker subscene not restored: " + error.Message); }
    }

    // Rolls back the marker of a fight that will not settle. False when the save refused even that: the marker then stays
    // noted (failedStart) until FlushFailedStart saves its rollback.
    private static bool ClearMarker(RunDefinition definition, string id, bool isBonus)
    {
        try
        {
            if (isBonus) LocalLadder.Profile.CancelBonusFight(definition, id);
            else LocalLadder.Profile.CancelRunFight(definition, id);
            return true;
        }
        catch (Exception error) { log?.LogError("RUNMODE fight marker not cleared: " + error.Message); return false; }
    }

    // The class hero of a hero skin's card (as a new deck maps it), or null for any other card.
    private static SabberStoneCore.Model.Card SkinClassHero(int heroCardDbId)
    {
        string skin;
        try { skin = heroCardDbId > 0 ? GameUtils.TranslateDbIdToCardId(heroCardDbId, false) : null; }
        catch (Exception) { return null; }
        string classHero = skin == null ? null : NativeUIProjection.CreateRequestHero(skin, LocalShop.Default.HeroSkinClass);
        if (classHero == null) return null;
        Trace("run hero skin " + skin + " plays as " + classHero);
        return SabberStoneCore.Model.Cards.FromId(classHero);
    }

    // ClientBridge.Update, every frame: a finished fight settles into its run once (Won, Lost, or a tie).
    internal static void Observe(NativeMatch match)
    {
        if (phase != FightPhase.Staged || !ReferenceEquals(match, fightMatch)) return;
        NativeRunTelemetry.Observe(fightId, match?.Game);
        TrySettleFight();
    }

    private static bool TrySettleFight()
    {
        if (phase == FightPhase.Ended) return true;
        var match = fightMatch;
        if (match?.Game?.State != SabberStoneCore.Enums.State.COMPLETE) return false;
        if (phase == FightPhase.Staged)
        {
            phase = FightPhase.Settling;
            saveRefusals = 0;
        }
        LocalProfile profile = LocalLadder.Profile;
        RunFightResult result;
        RunState run = null;
        try
        {
            var outcome = MatchOutcome.From(match.Game, match.HumanConceded);
            result = outcome.Result == "Won" ? RunFightResult.Won : outcome.Result == "Lost" ? RunFightResult.Lost : RunFightResult.Tied;
            bool debugFight = match.DebugScenario != null || match.NpcConcededForTest;
            if (fightIsBonus)
            {
                bool bonusWon = profile.ResolveBonusFight(fightEngine, fightId, result, out RunFightXp bonusXp,
                    conceded: outcome.Conceded, debugFight: debugFight);
                fightXp = bonusXp;
                phase = FightPhase.Ended;
                Trace("bonus fight " + fightId + " " + result + " defeated=" + bonusWon);
                LocalLadder.RewardPresentationComplete();
                return true;
            }
            // Cards the fight added to the run deck ("Add it to your Dungeon Deck"); engine builds only (ENGINE_SOURCE).
            IReadOnlyList<string> additions = null;
            // What the player's persistent affixes grew this fight (remix.8); kept only with a win.
            IReadOnlyDictionary<string, IReadOnlyDictionary<string, int>> growth = null;
            IReadOnlyList<string> removals = null;
            // remix 9.13: whether each side used its chrono.
            bool playerChrono = false, bossChrono = false;
#if ENGINE_SOURCE
            playerChrono = SabberStoneCore.Actions.RunChronoRules.UsedBy(match.Game.Player1) >= 0;
            bossChrono = SabberStoneCore.Actions.RunChronoRules.UsedBy(match.Game.Player2) >= 0;
            NativeCompanions.Log(match.Game);
            NativeReinforcements.Log(match.Game);
            additions = SabberStoneCore.Actions.RunDeckRules.Of(match.Game.Player1);
            growth = SabberStoneCore.Actions.RunAffixes.Growth(match.Game.Player1);
            removals = SabberStoneCore.Actions.RunDeckRules.RemovedPassives(match.Game.Player1);
#endif
            run = profile.ResolveRunFight(fightEngine, fightId, result, out RunFightXp xp, additions,
                conceded: outcome.Conceded, debugFight: match.DebugScenario != null || match.NpcConcededForTest, growth: growth,
                passiveRemovals: removals, playerChrono: playerChrono, bossChrono: bossChrono);
            fightXp = xp;
#if ENGINE_SOURCE
            if (result == RunFightResult.Won && run.Status == RunStatus.Active)
            {
                NativeCompanions.Won(fightEngine.Definition.Remix.Companions, run);
                NativeReinforcements.Won(fightEngine.Definition.Remix.Reinforcements, run);
            }
#endif
        }
        catch (Exception error)
        {
            log?.LogError("RUNMODE fight result not saved: " + error);
            return false;
        }
        phase = FightPhase.Ended;
        if (run != null && run.Status != RunStatus.Active && run.BossesDefeated > 0) NativeCrafting.RefreshProfileDust(profile);
        Trace("fight " + fightId + " " + result + " -> run " + run.Status + " round=" + run.Round + " next=" + (run.NextBoss ?? "-")
            + " offer=" + (run.Offer?.Kind.ToString() ?? "-"));
        // remix.8.3 balance log: RUN_FIGHT_SUMMARY, and RUN_SUMMARY when the run ended with this fight. Fail-soft.
        NativeRunTelemetry.FightSettled(fightId, match.Game, result, match.HumanConceded, run, fightEngine?.Definition);
        // The ladder's screen state follows every staged match; a run fight releases it here (it has no ladder receipt).
        LocalLadder.RewardPresentationComplete();
        return true;
    }

    // The save refused the fight's result at every attempt. The player is not held in the finished game for it: the fight is
    // given up. It counts for nothing and the same boss is fought again, as after a game that closed mid-fight; the run stands
    // as it was, and only the fight's marker rolls back (as soon as the save takes that: FlushFailedStart).
    private static void GiveUpFight()
    {
        Trace("fight " + fightId + " given up: its result was never saved");
        phase = FightPhase.Ended;
        failedStart = (fightEngine.Definition, fightId, fightIsBonus);
        FlushFailedStart();
        // As after a saved result: the ladder's screen state followed the staged fight.
        LocalLadder.RewardPresentationComplete();
    }

    // The adventure scene's subscene, each time the client changes it. The change to the run mode's screen is asked for, not
    // done: a line that logged it when it was asked for read as if the scene had stayed on the chooser.
    private static Assets.AdventureData.Adventuresubscene? subsceneSeen;
    private static void TraceSubscene()
    {
        var config = AdventureConfig.Get();
        if (config == null || config.CurrentSubScene == subsceneSeen) return;
        subsceneSeen = config.CurrentSubScene;
        if (InRunMode) Trace("adventure subscene " + subsceneSeen);
    }

    // NativeUIProbe.Update: once the fight's game scene is gone, the fight no longer owns anything. A scene left while the
    // result is still unsaved saves it one last time; a save that refuses it again does not keep the fight owned, and with it
    // every navigation, for the rest of the session (the fight is given up).
    internal static void Update()
    {
        NativeRunVisitTest.Tick();
        PresentWaitingRunRewards();
        NativeRunRoute.Update();
        OpenMapWhenChosen();
        GoToHeroPicker();
        TraceSubscene();
        WatchReviveRoute();
#if ENGINE_SOURCE
        NativeCompanions.Tell();
#endif
        var scene = SceneMgr.IsInitialized() ? SceneMgr.Get() : null;
        if (scene == null || scene.GetMode() == SceneMgr.Mode.GAMEPLAY || scene.IsTransitioning()) return;
        if (phase == FightPhase.Settling && !TrySettleFight()) GiveUpFight();
        if (phase != FightPhase.Ended) return;
        Trace("fight " + fightId + " left its game scene for " + scene.GetMode());
        phase = FightPhase.None; fightId = null; fightEngine = null; fightMatch = null; fightIsBonus = false; leaving = false;
        petMomentAttempted = false;
        var xp = fightXp;
        fightXp = null;
        if (!(xp is { } settled)) return;
        bool heroChanged = settled.ClassXpAfter > settled.ClassXpBefore;
        bool petChanged = settled.PetXpAfter > settled.PetXpBefore;
        if (!heroChanged && !petChanged) return;
        try { NativeUIProbe.PublishProfileHeroLevels(); }
        catch (Exception error) { log?.LogWarning("RUNMODE hero levels refresh: " + error.Message); }
        if (petChanged) NativeUIProbe.PendingSilentPets = true;
        try { NativeUIProbe.RefreshCoreProgression(); }
        catch (Exception error) { log?.LogWarning("RUNMODE collection refresh: " + error.Message); }
    }

    private static bool InPetScene(SceneMgr scene) => scene != null
        && scene.GetMode() == SceneMgr.Mode.GAMEPLAY && !scene.IsTransitionNowOrPending();

    internal static void UpdatePetMoment()
    {
        if (!PetMomentActive) return;
        bool inScene = SceneMgr.IsInitialized() && InPetScene(SceneMgr.Get());
        if (inScene && NativePetMoment.RunFightAwaitingPlayer) petLastProgress = Time.realtimeSinceStartup;
        if (inScene && Time.realtimeSinceStartup - petLastProgress < LocalResultsFlow.PetStallSeconds) return;
        PetMomentActive = false;
        NativePetMoment.RetireRunFight();
        if (!inScene) return;
        log?.LogWarning("RUNMODE pet XP presentation stalled; continuing to adventure");
        LeaveEndScreen();
    }

    internal static void Open()
    {
        if (UseChooser)
        {
            openDefinition = null;
            openTarget = OpenTarget.Chooser;
            log?.LogInfo("RUNMODE open chooser");
            NativeUIProbe.Navigate(SceneMgr.Mode.ADVENTURE);
            return;
        }
        // remix 9.4: a run with nothing to choose opens on its map, with no run screen first.
        if (!NativeRunVisitTest.Active && Current is { } definition && SceneMgr.IsInitialized()
            && RunRouteRules.OpensMapFrom(SceneMgr.Get().GetMode().ToString())
            && FirstScreen(definition) == RunFirstScreen.Map)
        {
            AdventureConfig.Get().SetSelectedAdventureMode((AdventureDbId)definition.Client.Adventure, (AdventureModeDbId)definition.Client.Mode);
            if (OpenMapDirectly("run " + definition.Id + " opened")) return;
        }
        OpenRun(Current, bonusChallenge: false);
    }

    private static RunFirstScreen FirstScreen(RunDefinition definition)
    {
        RunState run = LocalLadder.Profile?.RunOf(definition);
        return RunRouteRules.First(run, MapReady(run), definition.Classes.All(start => start.Hero == null));
    }

    // remix 9.4: the run is over (its end seen, or retired): the hero picker, for the next one. The client changes to it only once the
    // adventure screen has stopped moving (a change asked for while it moves is dropped), so it waits for that.
    private static string heroPickerWanted;

    internal static void ToHeroPicker(string why)
    {
        if (!(Current is { } definition)) return;
        // A run whose end could not be marked seen still goes on to the picker: the scene cannot be asked for itself.
        if (!SceneMgr.IsInitialized() || SceneMgr.Get().GetMode() != SceneMgr.Mode.ADVENTURE || RunActive || definition.Classes.Any(start => start.Hero != null))
        {
            Trace(why + ": the run mode opens");
            if (SceneMgr.Get()?.GetMode() == SceneMgr.Mode.ADVENTURE) NativeModesMenu.Open(); else Open();
            return;
        }
        Trace(why + ": the hero picker is next");
        heroPickerWanted = why;
    }

    private static void GoToHeroPicker()
    {
        if (heroPickerWanted == null) return;
        if (!InRunMode || OwnsMatch) { heroPickerWanted = null; return; }
        AdventureScene scene = AdventureScene.Get();
        if (scene == null || scene.IsTransitioning() || SceneMgr.Get().IsTransitionNowOrPending()) return;
        heroPickerWanted = null;
        var config = AdventureConfig.Get();
        if (config.CurrentSubScene != Assets.AdventureData.Adventuresubscene.DUNGEON_CRAWL) return;
        PrepareHeroPicker(config, Shown);
        config.ChangeSubScene(Assets.AdventureData.Adventuresubscene.MISSION_DECK_PICKER);
    }

    // What the run screen does for the picker before the client opens it: the mode's mission is selected, and its save keys are there
    // (the picker reads the classes the mode was won with from them).
    private static void PrepareHeroPicker(AdventureConfig config, RunDefinition definition)
    {
        try
        {
            config.SetMission((ScenarioDbId)definition.Client.Scenario, false);
            Serve((GameSaveKeyId)definition.Client.ServerKey, GameSaveDataManager.Get().ApplyGameSaveDataUpdate);
        }
        catch (Exception error) { log?.LogWarning("RUNMODE the hero picker not prepared: " + error.Message); }
    }

    private static void OpenRun(RunDefinition definition, bool bonusChallenge)
    {
        if (definition == null) return;
        if (!bonusChallenge && OfferRevive(definition, null, () => OpenRunNow(definition, false), false)) return;
        OpenRunNow(definition, bonusChallenge);
    }

    private static void OpenRunNow(RunDefinition definition, bool bonusChallenge)
    {
        AdventureModeDbId mode = bonusChallenge ? AdventureModeDbId.BONUS_CHALLENGE : (AdventureModeDbId)definition.Client.Mode;
        AdventureConfig.Get().SetSelectedAdventureMode((AdventureDbId)definition.Client.Adventure, mode);
        log?.LogInfo("RUNMODE open " + definition.Id + " adventure=" + definition.Client.Adventure + " mode=" + mode);
        openDefinition = definition;
        openTarget = bonusChallenge ? OpenTarget.BonusChallenge : OpenTarget.DungeonCrawl;
        NativeUIProbe.Navigate(SceneMgr.Mode.ADVENTURE);
    }

    private enum OpenTarget { None, Chooser, DungeonCrawl, BonusChallenge }
    private static OpenTarget openTarget;
    private static RunDefinition openDefinition;

    // The adventure scene, waking up, restores the last adventure from the options and falls back to Practice for one the
    // account does not own; coming back from a run fight it then waits for Practice's save data forever. While a run mode is
    // opened directly (single-mode or returning from a fight), it reaches its subscene by ResetSubScene() then ChangeSubScene(...)
    // so the chooser remains on the subscene back stack.
    private static void AdventureSceneAwake(AdventureConfig __instance)
    {
        if (!Enabled || openTarget == OpenTarget.None) return;
        if (openTarget == OpenTarget.Chooser)
        {
            if (Current is { } initial) __instance.SetSelectedAdventureMode((AdventureDbId)initial.Client.Adventure, (AdventureModeDbId)initial.Client.Mode);
            __instance.ResetSubScene();
            Trace("adventure scene awake: chooser");
            return;
        }
        RunDefinition target = openDefinition ?? Current;
        if (target == null) return;
        if (openTarget == OpenTarget.BonusChallenge)
        {
            __instance.SetSelectedAdventureMode((AdventureDbId)target.Client.Adventure, AdventureModeDbId.BONUS_CHALLENGE);
            __instance.ResetSubScene();
            __instance.ChangeSubScene(Assets.AdventureData.Adventuresubscene.BONUS_CHALLENGE);
            Trace("adventure scene awake: selected " + target.Id + " bonus");
            return;
        }
        __instance.SetSelectedAdventureMode((AdventureDbId)target.Client.Adventure, (AdventureModeDbId)target.Client.Mode);
        __instance.ResetSubScene();
        __instance.ChangeSubScene(Assets.AdventureData.Adventuresubscene.DUNGEON_CRAWL);
        // remix 9.4: with no run on, the hero picker is the first screen, over the run screen on the back stack (its Play goes back to it).
        bool picker = !NativeRunVisitTest.Active && FirstScreen(target) == RunFirstScreen.HeroPicker;
        if (picker)
        {
            PrepareHeroPicker(__instance, target);
            sceneAwaking = true;
            try { __instance.ChangeSubScene(Assets.AdventureData.Adventuresubscene.MISSION_DECK_PICKER); }
            finally { sceneAwaking = false; }
        }
        Trace("adventure scene awake: selected " + target.Id + (picker ? ", hero picker" : ""));
    }

    // remix 9.7: the client speaks a line as its hero picker opens (AdventureConfig.OnSubSceneChange), and looks for it in the adventure
    // scene's own data. While that scene is only waking up it is already there to be asked and its data is not: the error left
    // AdventureScene.Awake, so no screen was ever loaded and the game stayed on its loading screen. No line then; every later one speaks.
    private static bool sceneAwaking;
    private static bool SubSceneSpeaks() => !sceneAwaking;

    internal static void SceneLoaded()
    {
        if (!Enabled) return;
        var config = AdventureConfig.Get();
        Trace("adventure scene loaded: selected=" + config.GetSelectedAdventure() + "/" + config.GetSelectedMode() + " subscene=" + config.CurrentSubScene);
        openTarget = OpenTarget.None;
        openDefinition = null;
        if (!UseChooser && Current is { } single)
        {
            if (config.GetSelectedAdventure() != (AdventureDbId)single.Client.Adventure || config.GetSelectedMode() != (AdventureModeDbId)single.Client.Mode)
                config.SetSelectedAdventureMode((AdventureDbId)single.Client.Adventure, (AdventureModeDbId)single.Client.Mode);
            if (config.CurrentSubScene != Assets.AdventureData.Adventuresubscene.DUNGEON_CRAWL
                && config.CurrentSubScene != Assets.AdventureData.Adventuresubscene.MISSION_DECK_PICKER) config.ChangeSubSceneToSelectedAdventure();
        }
        if (NativeRunVisitTest.Active) { Trace("visit test: the run's rewards wait"); return; }
        QueueSceneRewards(config);
    }

    private static void QueueSceneRewards(AdventureConfig config)
    {
        var next = LocalLadder.Profile?.NextRunReward(VisibleDefinitions(), Shown,
            chooser: config.CurrentSubScene == Assets.AdventureData.Adventuresubscene.CHOOSER,
            bonusChallenge: config.CurrentSubScene == Assets.AdventureData.Adventuresubscene.BONUS_CHALLENGE,
            canDisplayCardBack: id => GameDbf.CardBack?.GetRecord(id) != null);
        QueueRunRewards(next);
    }

    // ---- Rewards ----
    // A run's end-of-run rewards (#27: gold, dust, packs) and the mode's card backs (Dungeon Run: Candle King) show in the
    // client's own reward display; the grants themselves were committed with the run's end (LocalProfileRuns). They wait
    // until the adventure screen is settled and the run-end banner ("Dungeon cleared with ...") is closed, then show
    // together in one batch: the currencies and packs first, the card backs behind them, so neither can overlap or drop
    // the other. Dismissed, they count as shown — and only then: closing the game with the popup up re-presents the same
    // receipts next launch, never re-granting them. Retire can also show on the Modes screen it returns to.
    private static (RunDefinition Definition, bool AfterRetire)? rewardsWaiting;
    private static RunRewardPresentation presentingRewards;

    // Adventure and Modes use large scene defaults. Scale both native animation targets for our item
    // so the run reward keeps the same punch, positioning and click flow at a smaller size on any layout.
    private static void ScaleRunReward(Reward __1, ref Vector3 __3, ref Vector3 __4)
    {
        if (presentingRewards?.OwnsDungeonReward(__1) != true) return;
        float runRewardScale = LocalRewardPresentation.RunRewardScale(__4.x, __4.y, __4.z);
        __3 *= runRewardScale;
        __4 *= runRewardScale;
    }

    private static void QueueRunRewards(RunDefinition definition, bool afterRetire = false)
    {
        if (definition != null && (!LocalProfile.RunRewardsOff || LocalProfile.RunGoldOnly)) rewardsWaiting = (definition, afterRetire);
    }

    private static void PresentWaitingRunRewards()
    {
        if (presentingRewards != null)
        {
            presentingRewards.Update();
            return;
        }
        if (!(rewardsWaiting is { } waiting) || !NativeUIProbe.SceneSettled) return;
        var mode = SceneMgr.Get().GetMode();
        // remix 9.4: not over a screen that is leaving for the hero picker.
        if (mode == SceneMgr.Mode.ADVENTURE && (heroPickerWanted != null || AdventureScene.Get()?.IsTransitioning() == true)) return;
        if (mode != SceneMgr.Mode.ADVENTURE && !(waiting.AfterRetire && mode == SceneMgr.Mode.GAME_MODE)) return;
        var popups = PopupDisplayManager.Get();
        if (popups?.RewardPopups == null || popups.IsShowing || RewardBoxesDisplay.Get() != null
            || BannerManager.Get()?.IsShowing == true || DialogManager.Get()?.ShowingDialog() == true) return;
        RunDefinition definition = waiting.Definition;
        rewardsWaiting = null;
        LocalProfile profile = LocalLadder.Profile;
        if (profile == null) return;
        var receipts = profile.UnshownRunRewards(definition);
        var backs = profile.UnshownRunCardBacks(definition).Where(id => GameDbf.CardBack?.GetRecord(id) != null).ToList();
        var receiptIds = receipts.Select(receipt => receipt.Id).ToList();
        int gold = receipts.Sum(receipt => receipt.Gold), dust = receipts.Sum(receipt => receipt.Dust);
        var items = new List<RewardData>();
        if (gold > 0) items.Add(new GoldRewardData(gold));
        if (dust > 0) items.Add(new ArcaneDustRewardData(dust));
        foreach (var packs in receipts.SelectMany(receipt => receipt.PackTypes).GroupBy(type => type, StringComparer.Ordinal))
            items.Add(new BoosterPackRewardData(BoosterId(packs.Key), packs.Count()));
        items.AddRange(backs.Select(id => (RewardData)new CardBackRewardData(id)));
        if (items.Count == 0)
        {
            // Nothing this client can display (pack art and card back records all missing): keep the receipts' own
            // bookkeeping moving so they are not retried forever, but never clear backs that were not shown.
            if (receipts.Count > 0) try { profile.MarkRunRewardsShown(definition, receiptIds); }
                catch (Exception error) { log?.LogError("RUNMODE run rewards not marked shown: " + error.Message); }
            return;
        }
        string summary = Summary(gold, dust, receipts.Sum(receipt => receipt.PackTypes.Count), backs);
        presentingRewards = new RunRewardPresentation(waiting, items, receiptIds, backs, summary);
        presentingRewards.LoadNext();
    }

    // LoadAndDisplayRewards gives callers only a final dismissal callback. Use the same native item UI with an explicit
    // load callback so the watchdog runs only while the current prefab is loading, including between items.
    private sealed class RunRewardPresentation
    {
        private const float LoadTimeoutSeconds = 60f;
        private readonly (RunDefinition Definition, bool AfterRetire) request;
        private readonly List<RewardData> items;
        private readonly List<string> receiptIds;
        private readonly List<int> backs;
        private readonly string summary;
        private readonly PegasusScene scene = SceneMgr.Get().GetScene();
        private Reward reward;
        private int next;
        private float loadStarted;

        internal RunRewardPresentation((RunDefinition Definition, bool AfterRetire) request, List<RewardData> items,
            List<string> receiptIds, List<int> backs, string summary)
        {
            this.request = request;
            this.items = items;
            this.receiptIds = receiptIds;
            this.backs = backs;
            this.summary = summary;
        }

        private bool InScene => NativeUIProbe.SceneSettled && SceneMgr.Get().GetScene() == scene;

        internal bool OwnsDungeonReward(Reward candidate) =>
            request.Definition != null && candidate != null && ReferenceEquals(reward, candidate);

        internal void Update()
        {
            if (!InScene || (reward is { } && reward == null))
            {
                presentingRewards = null;
                ReleaseReward();
                if (rewardsWaiting == null) rewardsWaiting = request;
            }
            else if (reward is null && Time.realtimeSinceStartup - loadStarted > LoadTimeoutSeconds)
                FallBack("reward asset did not load within " + (int)LoadTimeoutSeconds + " s");
        }

        internal void LoadNext()
        {
            loadStarted = Time.realtimeSinceStartup;
            try { items[next++].LoadRewardObject(Loaded); }
            catch (Exception error) { FallBack(error.ToString()); }
        }

        private void Loaded(Reward loaded, object _)
        {
            if (loaded == null) return;
            if (presentingRewards != this || !InScene)
            {
                UnityEngine.Object.Destroy(loaded.gameObject);
                return;
            }
            reward = loaded;
            try
            {
                if (!PopupDisplayManager.Get().RewardPopups.DisplayRewardObject(reward, OnShown))
                {
                    FallBack("native reward display refused the item");
                    return;
                }
                reward.ScreenEffectsHandle.StartEffect(ScreenEffectParameters.BlurVignetteDesaturatePerspective);
                Trace("run reward shown: " + next + "/" + items.Count + " (" + summary + ")");
            }
            catch (Exception error) { FallBack(error.ToString()); }
        }

        private void OnShown(object _)
        {
            if (presentingRewards != this || reward == null || !InScene) return;
            reward.RegisterClickListener(Dismiss);
            reward.EnableClickCatcher(true);
        }

        private void Dismiss(Reward clicked, object _)
        {
            clicked.RemoveClickListener(Dismiss);
            clicked.EnableClickCatcher(false);
            clicked.RegisterHideListener(OnHidden, null);
            clicked.Hide(animate: true);
        }

        private void OnHidden(object _)
        {
            if (presentingRewards != this || !InScene) return;
            ReleaseReward();
            if (next < items.Count) LoadNext();
            else
            {
                presentingRewards = null;
                Trace("run rewards dismissed");
                RunPresented(request.Definition, receiptIds, backs);
            }
        }

        private void ReleaseReward()
        {
            if (reward != null)
            {
                reward.ScreenEffectsHandle.StopEffect();
                UnityEngine.Object.Destroy(reward.gameObject);
            }
            reward = null;
        }

        private void FallBack(string reason)
        {
            presentingRewards = null;
            ReleaseReward();
            log?.LogWarning("RUNMODE run rewards not presented: " + reason + "; falling back to a notice");
            FallbackNotice(request.Definition, receiptIds, backs, summary);
        }
    }

    // A finished presentation — the display's own callback, or the dismissal of the notice a stalled or failed one fell
    // back to — acknowledges exactly the receipts and card backs of its batch: one added while a popup was up (another run
    // ended) stays unshown for its own presentation. Presentation bookkeeping only; nothing is granted again.
    private static void RunPresented(RunDefinition definition, List<string> receiptIds, List<int> backs)
    {
        LocalProfile profile = LocalLadder.Profile;
        if (definition == null || profile == null) return;
        try
        {
            if (receiptIds != null && receiptIds.Count > 0) profile.MarkRunRewardsShown(definition, receiptIds);
            if (backs != null && backs.Count > 0) profile.MarkRunCardBacksShown(definition, backs);
            if (rewardsWaiting == null && SceneMgr.Get()?.GetMode() == SceneMgr.Mode.ADVENTURE)
            {
                var config = AdventureConfig.Get();
                if (config?.CurrentSubScene == Assets.AdventureData.Adventuresubscene.CHOOSER) QueueSceneRewards(config);
            }
        }
        catch (Exception error) { log?.LogError("RUNMODE run rewards not marked shown: " + error.Message); }
    }

    // The fallback for a batch the client's display never showed (a load that stalled, or one that threw): a plain notice
    // says what the run already credited, and the batch counts as shown only when the player closes it — until then it is
    // still owed, exactly like a popup still on screen. If even the notice cannot show, the receipts stay unshown and are
    // re-presented the next time the scene settles.
    private static void FallbackNotice(RunDefinition definition, List<string> receiptIds, List<int> backs, string summary) =>
        Notice(NoticeText("run.mode.notice.fallback", "The run's rewards were already added to your profile: {0}.", summary),
            () => RunPresented(definition, receiptIds, backs));

    // What the fallback notice says the batch credited.
    private static string Summary(int gold, int dust, int packs, List<int> backs)
    {
        var parts = new List<string>();
        string locale = LocalNativeText.ClientLocale();
        bool zh = PluginText.IsChinese(locale);
        if (gold > 0) parts.Add(zh ? PluginText.Get(locale, "run.mode.summary.gold", "{0} Gold", gold) : gold + " Gold");
        if (dust > 0) parts.Add(zh ? PluginText.Get(locale, "run.mode.summary.dust", "{0} Arcane Dust", dust) : dust + " Arcane Dust");
        if (packs > 0) parts.Add(zh ? PluginText.Get(locale, packs == 1 ? "run.mode.summary.pack.one" : "run.mode.summary.pack", packs == 1 ? "{0} card pack" : "{0} card packs", packs)
            : packs + (packs == 1 ? " card pack" : " card packs"));
        if (backs.Count > 0) parts.Add(zh ? PluginText.Get(locale, backs.Count == 1 ? "run.mode.summary.back.one" : "run.mode.summary.back", backs.Count == 1 ? "card back {0}" : "card backs {0}",
                string.Join(",", backs)) : backs.Count == 1 ? "card back " + backs[0] : "card backs " + string.Join(",", backs));
        return parts.Count == 0 ? PluginText.Get(locale, "run.mode.summary.nothing", "nothing") : string.Join(zh ? "、" : ", ", parts);
    }

    // A pack type's native booster id with the same safety as the match reward boxes (LocalRewardSafety): a booster whose
    // art this client cannot show falls back to the Classic booster rather than breaking the reward display.
    private static int BoosterId(string packType) => LocalRewardSafety.BoosterId(LocalEconomy.RollRewardVersion, packType,
        FairPackRules.NativeBoosterId, NativeRewardUI.BoosterActorAvailable);

    // ---- Save data ----
    // The save keys a shipped run mode owns (Dungeon Run: server 24, client 42).
    internal static bool OwnsKey(GameSaveKeyId key) => Enabled && DefinitionFor(key) != null;

    // Returning from a run fight, the adventure scene briefly has its default adventure (Practice) selected and asks for that
    // adventure's save key, which is none (0). Answered empty; nothing to serve.
    internal static bool IgnoresKey(GameSaveKeyId key) => Enabled && (int)key == 0;

    private static RunDefinition DefinitionFor(GameSaveKeyId key) =>
        RunCatalog.All.FirstOrDefault(definition => definition.Client.ServerKey == (int)key || definition.Client.ClientKey == (int)key);

    // A card's database id: the engine's, else the client's (the engine has no data for most hero skins, RunState.HeroSkin).
    // A remix code card (RemixCodeCards: Duels' treasures) has only a synthetic engine number, so the client's is asked for.
    internal static int Dbf(string id)
    {
        if (SabberStoneCore.Loader.RemixCodeCards.IsCodeCard(id)) return GameUtils.TranslateCardIdToDbId(id);
        try { return SabberStoneCore.Model.Cards.FromId(id).AssetId; }
        catch (KeyNotFoundException) { return GameUtils.TranslateCardIdToDbId(id); }
    }

    // The run's random cosmetics (RunCosmeticOptions), drawn once when it starts from what the client knows. Cosmetic only:
    // a failed draw leaves the player's own and never stops the run.
    private static void DrawCosmetics(RunCosmeticOptions look, string baseHero, long seed, out string skin, out int cardBack, out int coin)
    {
        skin = null; cardBack = 0; coin = 0;
        // With a shop, a run shows what the player chose in the collection (none drawn: the profile's own show).
        if (NativeRunRoute.HomeMenu) return;
        try
        {
            if (look.RandomHeroSkin) skin = RunHeroSkins.Roll(baseHero, seed, ClientBridge.ClientKnowsCard);
            if (look.RandomCardBack) cardBack = RunCosmeticRolls.CardBack(seed, LocalShop.SupportedCheatCardBacks);
            if (look.RandomCoin)
                coin = RunCosmeticRolls.Coin(seed, LocalShop.SupportedCheatCoins.Where(id => id == 1 || !string.IsNullOrEmpty(NativeMatch.NativeCoinCard?.Invoke(id))));
        }
        catch (Exception error) { log?.LogWarning("RUN_COSMETICS draw failed, the player's own stay: " + error.Message); }
    }

    // A fight's presentation: the run's skin, card back and Coin, the boss's board (themed) and the boss's own mission, whose
    // client script voices the boss (bossVoices). The engine and the run's rules are untouched.
    private static void DressFight(RunCosmeticOptions look, RunState run, string bossId, EncounterSpec encounter)
    {
        // A run begun before there was a shop keeps what it drew in the save, and its next fight shows what the player chose too.
        RunState drawn = NativeRunRoute.HomeMenu ? null : run;
        encounter.PlayerHeroSkin = drawn?.HeroSkin;
        encounter.PlayerCardBack = drawn?.CardBack ?? 0;
        encounter.PlayerCoin = drawn?.Coin ?? 0;
        try
        {
            if (look.ThemedBoards)
            {
                int board = RunBoards.Board(bossId, encounter.NpcHero, run?.Seed ?? 0, BoardChoice.Allowlist.Contains);
                if (board > 0) encounter.BoardId = board;
            }
            if (look.BossVoices)
                encounter.MissionId = RunBossVoices.Mission(encounter.NpcHero, encounter.MissionId, id => GameDbf.Scenario.GetRecord(id) != null);
        }
        catch (Exception error) { log?.LogWarning("RUN_COSMETICS fight dress failed, the run's board and mission stay: " + error.Message); }
    }
    private static int ClassId(string cls) => (int)Enum.Parse(typeof(SabberStoneCore.Enums.CardClass), cls);
    private static int Health(string id) => SabberStoneCore.Model.Cards.FromId(id)[SabberStoneCore.Enums.GameTag.HEALTH];

    // Puts the run mode's values for this key into the client's save-data cache: the server key gets the run as the Dungeon
    // Crawl display reads it (RunSaveData), the client key the flags the client wrote before (voice lines, tutorials).
    internal static void Serve(GameSaveKeyId key, Action<PegasusShared.GameSaveDataUpdate> apply)
    {
        RunDefinition definition = DefinitionFor(key);
        LocalProfile profile = LocalLadder.Profile;
        if (definition == null || profile == null) return;
        IEnumerable<KeyValuePair<int, long[]>> values;
        if ((int)key == definition.Client.ServerKey)
        {
            RunEngine engine = EngineFor(definition);
            RunState run = RunOf(definition);
            // The run's affixes (and the offered cards' ones) on the client's card definitions: every serve follows a change
            // of the deck, the affixes or the offer (a choice, skip, reroll, retire, a fight's end), so it refreshes here.
            NativeRunAffixDisplay.Refresh(run, NativeRunRemixUI.TierOf(definition), NativeRunRemixUI.Extras(definition, run));
            bool idle = run == null || run.Status == RunStatus.Retired || (run.Status != RunStatus.Active && run.RunEndSeen);
            string preview = idle && IsVisible(definition) ? engine.PreviewFirstBoss(PendingSeed(definition)) : null;
            int health = run == null ? 0 : engine.FightStartHealth(run);
            var wins = profile.RunWins(definition).Select(w => new RunClassWinCount { Class = w.Class, Bosses = w.Bosses, Runs = w.Runs });
            var served = RunSaveData.Project(definition, run, wins, health, Dbf, ClassId, Health, preview, run == null ? 0 : engine.BossHealthBonus(run))
                .Concat(NativeRunRemixUI.SaveValues(definition, engine, run, Dbf)).ToList();
            values = served;
            // The anomaly subkeys as served (377 = anomaly mode, 243 = its card's dbf), so the log shows what the run screen got.
            string anomalyKeys = string.Join(" ", served.Where(v => v.Key == RunRemixScreen.IsAnomalyModeSubkey || v.Key == RunRemixScreen.AnomalyCardSubkey)
                .Select(v => v.Key + "=[" + string.Join(",", v.Value) + "]"));
            Trace("serve " + key + ": run=" + (run == null ? "none" : run.Status + " round " + run.Round + " next " + (run.NextBoss ?? "-")
                + " offer " + (run.Offer?.Kind.ToString() ?? "-")) + (preview == null ? "" : " preview=" + preview)
                + (anomalyKeys.Length == 0 ? "" : " anomaly " + anomalyKeys));
        }
        else values = profile.RunClientFlags(definition).Select(f => new KeyValuePair<int, long[]>(f.Subkey, f.Values.ToArray()));
        apply(new PegasusShared.GameSaveDataUpdate { Tuple = new List<PegasusShared.GameSaveKey> { new PegasusShared.GameSaveKey { Id = (long)key } } });
        foreach (var value in values)
            apply(new PegasusShared.GameSaveDataUpdate {
                Tuple = new List<PegasusShared.GameSaveKey> { new PegasusShared.GameSaveKey { Id = (long)key }, new PegasusShared.GameSaveKey { Id = value.Key } },
                Value = new PegasusShared.GameSaveDataValue { IntValue = value.Value.ToList() },
            });
    }

    // A value the client wrote to the run mode's keys: a choice, the run-end screen seen, or retire (server key) becomes a run
    // operation; anything on the client key is kept for the next launch. Throws when the save refuses it.
    internal static void Write(GameSaveDataManager.SubkeySaveRequest request)
    {
        RunDefinition definition = DefinitionFor(request.Key);
        LocalProfile profile = LocalLadder.Profile;
        if (definition == null || profile == null) return;
        long[] values = request.Long_Values ?? new long[0];
        // remix 8.18: the visit test writes nothing: a choice is the engine's on the test's run, the rest is dropped.
        if (NativeRunVisitTest.Active) { WriteTest(definition, request, values); return; }
        if ((int)request.Key == definition.Client.ClientKey)
        {
            profile.SetRunClientFlag(definition, (int)request.Subkey, values);
            return;
        }
        RunWrite write = RunSaveData.Interpret((int)request.Subkey, values);
        Trace("write " + request.Subkey + "=" + string.Join(",", values) + " -> " + write.Kind + (write.Kind == RunWriteKind.ChooseLoot || write.Kind == RunWriteKind.ChooseTreasure ? " " + write.Index : ""));
        // The marker of a fight that did not settle refuses every change of the run: it goes off first, once the save takes it.
        FlushFailedStart();
        RunEngine engine = EngineFor(definition);
        RunState run = profile.RunOf(definition);
        switch (write.Kind)
        {
            case RunWriteKind.ChooseLoot:
            case RunWriteKind.ChooseTreasure:
                bool loot = write.Kind == RunWriteKind.ChooseLoot;
                // A choice for the offer the client showed: loot for a loot offer, a treasure for a treasure offer.
                // The client always shows three slots; with fewer options a slot is an empty crate, and choosing it does nothing.
                if (run?.Offer != null && (run.Offer.Kind == RunRewardKind.Loot) == loot && write.Index >= 0 && write.Index < run.Offer.Options.Count)
                    profile.ChooseRunReward(engine, write.Index);
                break;
            case RunWriteKind.RunEndSeen:
                // remix 8.70: the run's end is on screen, so a revive nobody answered is over; kept, it would show that end forever.
                if (run != null && run.Status == RunStatus.Lost && run.Remix.RevivePending)
                    NativeRunTelemetry.RunEnded(run = profile.DeclineRunRevive(engine), definition);
                if (run != null && run.Status != RunStatus.Active && !run.RunEndSeen) profile.MarkRunEndSeen(engine);
                // The client writes this at the end of its run-end sequence (the banner may still be up; the rewards wait).
                QueueRunRewards(definition);
                break;
            case RunWriteKind.Retire:
                // The client skips its run-end screen for a retired run and never writes RunEndSeen, so the reward cannot
                // wait on that marker: it queues the moment the retire itself is saved.
                if (run != null && run.Status == RunStatus.Active)
                {
                    RunState retired = profile.RetireRun(engine);
                    if (retired.BossesDefeated > 0) NativeCrafting.RefreshProfileDust(profile);
                    // remix.8.3 balance log: RUN_SUMMARY of an abandoned run. Fail-soft.
                    NativeRunTelemetry.RunEnded(retired, definition);
                    QueueRunRewards(definition, afterRetire: true);
                }
                break;
        }
    }

    // Write for the client's save requests: false when the save refused the write (logged). The client is then told its save
    // failed, as it is of a server's refusal: its screen stays as it was and it can write again. A busy save or a marker that
    // is still on is no gap in what the plugin serves, so it does not block the native UI.
    internal static bool TryWrite(GameSaveDataManager.SubkeySaveRequest request)
    {
        try { Write(request); return true; }
        catch (Exception error) { log?.LogError("RUNMODE write " + request.Subkey + " not saved: " + error.Message); return false; }
    }

    internal static void Trace(string message) => log?.LogInfo("RUNMODE " + message);

    // ---- remix 8.18: the visit test (NativeRunVisitTest) ----

    // The run a run mode's screens read: the visit test's in-memory run while it is open, else the profile's.
    internal static RunState RunOf(RunDefinition definition) =>
        definition == null ? null : NativeRunVisitTest.Run ?? LocalLadder.Profile?.RunOf(definition);

    // A change of the run on screen: the profile's (saved), or, while the visit test is open, the engine's on the test's
    // run (never saved). `saved` null: the change has no saved form here.
    private static bool Change(Func<RunEngine, LocalProfile, RunState> saved, Action<RunEngine, RunState> test)
    {
        if (NativeRunVisitTest.Active)
        {
            if (!OfferRun(out RunEngine engine, out RunState run)) return false;
            try { test(engine, run); return true; }
            catch (Exception error) { log?.LogWarning(NativeRunVisitTest.Tag + " change refused: " + error.Message); return false; }
        }
        return saved != null && FlushFailedStart() && OfferRun(out RunEngine profileEngine, out _) && saved(profileEngine, LocalLadder.Profile) != null;
    }

    private static void WriteTest(RunDefinition definition, GameSaveDataManager.SubkeySaveRequest request, long[] values)
    {
        if ((int)request.Key != definition.Client.ServerKey) { Trace("visit test: client flag " + request.Subkey + " not saved"); return; }
        RunWrite write = RunSaveData.Interpret((int)request.Subkey, values);
        RunState run = NativeRunVisitTest.Run;
        Trace("visit test: write " + request.Subkey + "=" + string.Join(",", values) + " -> " + write.Kind + " (not saved)");
        if (run?.Offer != null && (write.Kind == RunWriteKind.ChooseLoot || write.Kind == RunWriteKind.ChooseTreasure)
            && (run.Offer.Kind == RunRewardKind.Loot) == (write.Kind == RunWriteKind.ChooseLoot) && write.Index >= 0 && write.Index < run.Offer.Options.Count)
            EngineFor(definition).Choose(run, write.Index);
        else if (write.Kind == RunWriteKind.Retire) NativeRunVisitTest.End("Retire");
    }

    // ---- Test tools ----
    // The run as a tester reads it (test control's state, hook builds): status, Health of the next fight, next boss, the
    // pending offer and the deck, with card names. Null without a run mode or a save.
    private static RunEngine testEngine;
    internal static JsonNode TestView()
    {
        RunDefinition definition = Shown ?? fightEngine?.Definition ?? Current;
        LocalProfile profile = LocalLadder.Profile;
        if (!Enabled || definition == null || profile == null) return null;
        string Name(string id)
        {
            try { return SabberStoneCore.Model.Cards.FromId(id).Name; }
            catch (KeyNotFoundException) { return id; }
        }
        JsonList Names(IEnumerable<string> ids) { var list = new JsonList(); foreach (string id in ids) list.Add(Name(id)); return list; }
        var availableModes = new JsonList();
        foreach (RunDefinition visible in VisibleDefinitions()) availableModes.Add(visible.Id);
        var node = new JsonNode {
            { "mode", definition.Id },
            { "availableModes", availableModes },
            { "bonusUnlocked", profile.BonusChallengeUnlocked(definition) },
            { "bonusDefeated", profile.BonusChallengeDefeated(definition) },
            { "fightIsBonus", fightIsBonus },
            { "unlockedTreasures", Names(profile.UnlockedRunTreasures(definition)) },
        };
        if (SceneMgr.IsInitialized() && SceneMgr.Get().GetMode() == SceneMgr.Mode.ADVENTURE && AdventureConfig.Get() is { } cfg)
            node["subscene"] = cfg.CurrentSubScene.ToString();
        RunState run = profile.RunOf(definition);
        if (run == null) { node["status"] = "none"; return node; }
        if (testEngine == null || testEngine.Definition != definition) testEngine = EngineFor(definition);
        node["status"] = run.Status.ToString();
        node["class"] = run.Class;
        node["round"] = run.Round;
        node["bossesDefeated"] = run.BossesDefeated;
        node["health"] = testEngine.FightStartHealth(run);
        node["nextBoss"] = run.NextBoss == null ? null : Name(definition.Boss(run.NextBoss).Hero) + " (" + run.NextBoss + ")";
        node["lostTo"] = run.LostTo;
        node["runEndSeen"] = run.RunEndSeen;
        node["deckCount"] = run.Deck.Count;
        node["deck"] = Names(run.Deck);
        node["passives"] = Names(run.Passives);
        if (run.Offer != null)
        {
            var options = new JsonList();
            foreach (RunOption option in run.Offer.Options)
                options.Add(new JsonNode { { "title", option.Title == null ? null : Name(option.Title) }, { "cards", Names(option.Cards) } });
            node["offer"] = new JsonNode { { "kind", run.Offer.Kind.ToString() }, { "options", options } };
        }
        return node;
    }
}
