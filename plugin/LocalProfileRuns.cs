using System;
using System.Collections.Generic;
using System.Linq;

// A boss fight under way: its id (settled with ResolveRunFight) and what to stage.
public sealed class LocalRunFight
{
    public string Id;
    public RunEncounter Encounter;
}

// A bonus challenge fight under way (e.g. Hagatha Finale).
public sealed class LocalBonusFight
{
    public string Id;
    public EncounterSpec Spec;
}

internal readonly struct RunFightXp
{
    internal readonly string Hero, PetFamily;
    internal readonly int ClassXpBefore, ClassXpAfter, PetXpBefore, PetXpAfter;

    internal RunFightXp(string hero, int classXpBefore, int classXpAfter, string petFamily, int petXpBefore, int petXpAfter)
    {
        Hero = hero;
        ClassXpBefore = classXpBefore;
        ClassXpAfter = classXpAfter;
        PetFamily = petFamily;
        PetXpBefore = petXpBefore;
        PetXpAfter = petXpAfter;
    }
}

// Run modes on the save (plugin/Runs drives the rules; LocalProfile.cs stores LocalRunSlot). Each operation is one commit:
// the run, the fight marker, XP, the class tallies and the end-of-run reward move together or not at all. Run fights
// never touch the match ledger, ladder or quests. Full clears can grant Dungeon Run feats. Plugin-only half, like LocalProfileNpcWorld.cs: the
// test projects that link LocalProfile.cs do not compile plugin/Runs.
public sealed partial class LocalProfile
{

    // The stored run of this mode, when it belongs to this definition (same version, every boss and the class still in
    // it); else null. A run saved by an older definition cannot be continued.
    internal RunState RunOf(RunDefinition definition)
    {
        var slot = data.Runs?.FirstOrDefault(s => s.Definition == definition.Id);
        RunState state = slot?.Run == null ? null : Usable(definition, slot.Run);
        if (state != null) state.UnlockedTreasures = (slot.UnlockedTreasures ?? new List<string>()).ToList();
        return state;
    }

    internal bool RunFightUnderway(RunDefinition definition) =>
        data.Runs?.Any(s => s.Definition == definition.Id && (s.FightId != null || s.BonusFightId != null)) == true;

    internal bool BonusChallengeUnlocked(RunDefinition definition) =>
        definition?.IsBonusUnlocked(cls => data.Runs?.FirstOrDefault(s => s.Definition == definition.Id)?.Wins.FirstOrDefault(w => w.Class == cls)?.Runs ?? 0) == true;

    internal bool BonusChallengeDefeated(RunDefinition definition) =>
        data.Runs?.FirstOrDefault(s => s.Definition == definition.Id)?.BonusDefeated == true;

    internal bool BonusFightUnderway(RunDefinition definition) =>
        data.Runs?.Any(s => s.Definition == definition.Id && s.BonusFightId != null) == true;

    internal IReadOnlyList<string> UnlockedRunTreasures(RunDefinition definition) =>
        data.Runs?.FirstOrDefault(s => s.Definition == definition.Id)?.UnlockedTreasures.ToList() ?? new List<string>();

    internal IReadOnlyList<LocalRunClassWins> RunWins(RunDefinition definition) =>
        (data.Runs?.FirstOrDefault(s => s.Definition == definition.Id)?.Wins ?? new List<LocalRunClassWins>())
            .Select(w => new LocalRunClassWins { Class = w.Class, Bosses = w.Bosses, Runs = w.Runs }).ToList();

    // A new run. Refused while a ladder match or a run fight is pending, or while this mode's run is still active. The
    // cosmetics (hero skin, card back, Coin) were drawn by the caller from what the client knows; null / 0 = none.
    internal RunState StartRun(RunEngine engine, string cls, string hero, long seed, string heroSkin = null, int cardBack = 0, int coin = 0) => CommitChange(next =>
    {
        RequireIdle(next);
        LocalRunSlot slot = Slot(next, engine.Definition.Id, true);
        RunState current = slot.Run == null ? null : Usable(engine.Definition, slot.Run);
        if (current != null && current.Status == RunStatus.Active) throw new InvalidOperationException("A run of " + engine.Definition.Id + " is already active.");
        RunState state = engine.Start(cls, hero, seed, heroSkin, cardBack, coin, AscensionFor(slot, engine.Definition), slot.UnlockedTreasures);
        MarkDebugRun(engine, state);
        slot.Run = ToRecord(state);
        return state;
    });

    // The Ascension level a new run starts at (remix.8): the one the player chose, at most the highest unlocked (the highest by
    // default), never past the definition's last. 0 without "ascension".
    internal static int AscensionFor(LocalRunSlot slot, RunDefinition definition)
    {
        int level = definition.Remix.AscensionOf(slot?.AscensionUnlocked ?? 0);
        if (slot != null && slot.AscensionChoice >= 0) level = Math.Min(level, definition.Remix.AscensionOf(slot.AscensionChoice));
        return Math.Max(0, level);
    }

    // The run screen's Ascension button (remix.8, NativeRunRemixUI): the highest level unlocked and the one a new run starts
    // at (AscensionFor).
    internal (int Unlocked, int Next) AscensionOf(RunDefinition definition)
    {
        var slot = data.Runs?.FirstOrDefault(s => s.Definition == definition.Id);
        return (definition.Remix.AscensionOf(slot?.AscensionUnlocked ?? 0), AscensionFor(slot, definition));
    }

    // The level the next new run starts at, chosen on the run screen: at most the highest unlocked. The highest unlocked
    // itself is stored as -1 (the default), so a later unlock moves the next run up with it.
    internal int ChooseAscension(RunDefinition definition, int level) => CommitChange(next =>
    {
        LocalRunSlot slot = Slot(next, definition.Id, true);
        int unlocked = definition.Remix.AscensionOf(slot.AscensionUnlocked);
        if (level < 0 || level > unlocked) throw new ArgumentOutOfRangeException(nameof(level), "Ascension " + level + " is not unlocked (0.." + unlocked + ").");
        slot.AscensionChoice = level == unlocked ? -1 : level;
        return AscensionFor(slot, definition);
    });

    // Marks the next boss fight as under way and returns what to stage; the match's result goes to ResolveRunFight.
    internal LocalRunFight BeginRunFight(RunEngine engine) => CommitChange(next =>
    {
        RequireIdle(next);
        LocalRunSlot slot = Slot(next, engine.Definition.Id, false);
        RunState state = slot?.Run == null ? null : Usable(engine.Definition, slot.Run);
        if (state == null) throw new InvalidOperationException("No run of " + engine.Definition.Id + " to continue.");
        // remix 8.13: a fight asked for with none picked on the map (Play with the map unable to open) is the first boss of the row.
        if (engine.EnsureMapFight(state)) slot.Run = ToRecord(state);
        RunEncounter encounter = engine.NextEncounter(state);
        slot.FightId = Guid.NewGuid().ToString();
        return new LocalRunFight { Id = slot.FightId, Encounter = encounter };
    });

    // A staging failure rolls back only the marker created by that start.
    internal void CancelRunFight(RunDefinition definition, string fightId) => CommitChange(next =>
    {
        var slot = Slot(next, definition.Id, false);
        if (slot != null && slot.FightId == fightId) slot.FightId = null;
        return 0;
    });

    // The fight's result: the run moves on (or ends), the marker clears and a win counts for the run's class. A won run
    // that completes the mode's every-class set grants its card backs (owned at once, presented later in the client). A run
    // that ends here with at least one boss defeated pays its end-of-run reward in this same commit.
    internal RunState ResolveRunFight(RunEngine engine, string fightId, RunFightResult result, IReadOnlyList<string> deckAdditions = null) =>
        ResolveRunFight(engine, fightId, result, out _, deckAdditions);

    internal RunState ResolveRunFight(RunEngine engine, string fightId, RunFightResult result, out RunFightXp xp,
        IReadOnlyList<string> deckAdditions = null, bool conceded = false, bool debugFight = false,
        IReadOnlyDictionary<string, IReadOnlyDictionary<string, int>> growth = null,
        IReadOnlyList<string> passiveRemovals = null, bool playerChrono = false, bool bossChrono = false)
    {
        var settled = CommitChange(next =>
        {
            LocalRunSlot slot = Slot(next, engine.Definition.Id, false);
            if (slot == null || slot.FightId == null || slot.FightId != fightId) throw new InvalidOperationException("No matching run fight.");
            RunState state = Usable(engine.Definition, slot.Run) ?? throw new InvalidOperationException("The run under way no longer fits its definition.");
            state.UnlockedTreasures = slot.UnlockedTreasures.ToList();
            int round = state.Round;
            // remix 9.13: the chronos used count however the fight ended, so a lost and revived one does not give them back.
            if (playerChrono) state.Remix.PlayerChronos++;
            if (bossChrono) state.Remix.BossChronos++;
            engine.ResolveFight(state, result, deckAdditions, growth, passiveRemovals);
            if (result != RunFightResult.Interrupted) MarkDebugRun(engine, state, debugFight);
            if (result == RunFightResult.Won)
            {
                foreach (string unlocked in state.UnlockedTreasures)
                    if (!slot.UnlockedTreasures.Contains(unlocked)) slot.UnlockedTreasures.Add(unlocked);
                LocalRunClassWins wins = slot.Wins.FirstOrDefault(w => w.Class == state.Class);
                if (wins == null) slot.Wins.Add(wins = new LocalRunClassWins { Class = state.Class });
                wins.Bosses++;
                if (state.Status == RunStatus.Won)
                {
                    // remix.8 Ascension: a won run (not a debug one) unlocks the next level.
                    if (!state.DebugRun)
                        if (engine.Definition.Remix.MaxAscension > 0) slot.AscensionUnlocked = Math.Max(engine.Definition.Remix.AscensionOf(slot.AscensionUnlocked), Math.Min(state.Remix.Ascension + 1, engine.Definition.Remix.MaxAscension));
                    wins.Runs++;
                    if (state.DebugRun) wins.DebugRuns++;
                    if (!RunRewardsOff) foreach (int back in engine.Definition.EarnedCardBacks(cls => slot.Wins.FirstOrDefault(w => w.Class == cls)?.Runs ?? 0))
                        if (!slot.CardBacks.Contains(back))
                        {
                            slot.CardBacks.Add(back);
                            slot.UnshownCardBacks.Add(back);
                            if (!next.OwnedCardBacks.Contains(back)) next.OwnedCardBacks.Add(back);
                        }
                }
            }
            slot.FightId = null;
            slot.Run = ToRecord(state);
            if (state.Status == RunStatus.Won && slot.Definition == DungeonRunAchievements.Mode && !state.DebugRun && !RunRewardsOff)
                GrantDungeonRunFeats(next, UnclaimedDungeonRunFeats(next, slot));
            if (state.Status == RunStatus.Won && slot.Definition == MonsterHuntAchievements.Mode && !state.DebugRun && !RunRewardsOff)
                GrantMonsterHuntFeats(next, UnclaimedMonsterHuntFeats(next, slot));
            // remix 8.25: a lost run with its revive on offer pays when the revive is declined (DeclineRunRevive).
            if (state.Status != RunStatus.Active && !state.Remix.RevivePending) PayRunReward(next, slot, state, engine.Definition);
            // Commit grants Core and class rewards from this updated snapshot before saving it.
            return (State: state, Xp: AwardRunFightXp(next, state.Hero, state.Class, round, result, conceded));
        });
        xp = settled.Xp;
        return settled.State;
    }

    internal LocalBonusFight BeginBonusFight(RunEngine engine) => CommitChange(next =>
    {
        RequireIdle(next);
        RunBonusChallenge bonus = engine.Definition.BonusChallenge ?? throw new InvalidOperationException(engine.Definition.Id + " has no bonus challenge.");
        if (!engine.Admission.IsReady && !engine.AllowIncomplete)
            throw new InvalidOperationException(engine.Definition.Id + " is not ready: " + string.Join("; ", engine.Admission.Problems()));
        if (!engine.Admission.BonusChallengeAdmitted && !engine.AllowIncomplete)
            throw new InvalidOperationException(engine.Definition.Id + " bonus challenge is not playable.");
        LocalRunSlot slot = Slot(next, engine.Definition.Id, false);
        if (slot == null || !engine.Definition.IsBonusUnlocked(cls => slot.Wins.FirstOrDefault(w => w.Class == cls)?.Runs ?? 0))
            throw new InvalidOperationException("The bonus challenge is not unlocked yet.");
        slot.BonusFightId = Guid.NewGuid().ToString();
        return new LocalBonusFight { Id = slot.BonusFightId, Spec = bonus.ToBonusSpec(engine.Definition) };
    });

    internal void CancelBonusFight(RunDefinition definition, string fightId) => CommitChange(next =>
    {
        var slot = Slot(next, definition.Id, false);
        if (slot != null && slot.BonusFightId == fightId) slot.BonusFightId = null;
        return 0;
    });

    internal bool ResolveBonusFight(RunEngine engine, string fightId, RunFightResult result, bool conceded = false, bool debugFight = false) =>
        ResolveBonusFight(engine, fightId, result, out _, conceded, debugFight);

    internal bool ResolveBonusFight(RunEngine engine, string fightId, RunFightResult result, out RunFightXp xp,
        bool conceded = false, bool debugFight = false)
    {
        var settled = CommitChange(next =>
        {
            LocalRunSlot slot = Slot(next, engine.Definition.Id, false);
            if (slot == null || slot.BonusFightId == null || slot.BonusFightId != fightId)
                throw new InvalidOperationException("No matching bonus fight.");
            RunBonusChallenge bonus = engine.Definition.BonusChallenge ?? throw new InvalidOperationException(engine.Definition.Id + " has no bonus challenge.");
            slot.BonusFightId = null;
            bool isDebug = debugFight || (engine.AllowIncomplete && !engine.Admission.IsReady);
            if (result == RunFightResult.Won)
            {
                if (!slot.BonusDefeated)
                {
                    slot.BonusDefeated = true;
                    slot.BonusDebugWin = isDebug;
                }
                else if (!isDebug)
                    slot.BonusDebugWin = false;
                foreach (int back in engine.Definition.EarnedBonusCardBacks(true))
                    if (!slot.CardBacks.Contains(back))
                    {
                        slot.CardBacks.Add(back);
                        slot.UnshownCardBacks.Add(back);
                        if (!next.OwnedCardBacks.Contains(back)) next.OwnedCardBacks.Add(back);
                    }
                if (!isDebug && slot.Definition == MonsterHuntAchievements.Mode)
                    GrantMonsterHuntFeats(next, UnclaimedMonsterHuntFeats(next, slot));
            }
            return (Won: slot.BonusDefeated, Xp: AwardRunFightXp(next, bonus.Hero, bonus.HeroClass, engine.Definition.Rounds.Count, result, conceded));
        });
        xp = settled.Xp;
        return settled.Won;
    }

    // remix 9.4: the standalone Dungeon Run (NativeRunRoute) has no collection or account to pay into: a run gives the profile no
    // gold, dust, packs, card backs, feats or XP. The run's own gold, its class wins and Ascension are the run mode's and stay.
    internal static bool RunRewardsOff;
    // 0.1.3: with a home screen and its shop it does pay gold, and only gold: for each fight won, and more for a run won.
    internal static bool RunGoldOnly;
    internal const int RunFightGold = 25, RunWinGold = 200;

    private static RunFightXp AwardRunFightXp(LocalProfileData next, string hero, string heroClass, int round, RunFightResult result, bool conceded)
    {
        var award = RunRewardTable.Rewards().FightXp(round, result, conceded);
        GrindTier tier = GrindTiers.Find(next.GrindTier);
        string xpHero = next.ClassXp.Any(row => row.Hero == hero) ? hero : LocalCoreProgression.HeroForClass(heroClass);
        var progress = xpHero == null ? null : next.ClassXp.SingleOrDefault(row => row.Hero == xpHero);
        int classBefore = progress?.Xp ?? 0;
        if (progress != null && !RunRewardsOff) progress.Xp = checked(classBefore + tier.ClassXp(award.Hero));

        string family = LocalShop.Default.PetFamily(next.SelectedPet);
        var pet = next.PetProgress.SingleOrDefault(row => row.Pet == family);
        int petBefore = pet?.Xp ?? 0;
        if (pet != null && !RunRewardsOff)
        {
            int gain = PetXpPolicy.ScaleXp(GrindTiers.Scale(award.Pet, tier.ClassXpScale), PetXpPolicy.Current.PacingPercent);
            pet.Xp = LocalShop.PetXpAfter(petBefore, gain, LocalShop.Default.PetXpCap(family));
            pet.RunXp += pet.Xp - petBefore;
        }
        return new RunFightXp(xpHero ?? hero, classBefore, progress?.Xp ?? 0, pet?.Pet, petBefore, pet?.Xp ?? 0);
    }

    internal RunState ChooseRunReward(RunEngine engine, int index) => ChangeRun(engine, state =>
    {
        engine.Choose(state, index);
        MarkDebugRun(engine, state);
    });

    // The run screen's own buttons (NativeRunOfferButtons): pass on the offer, or draw it again (one of the run's rerolls).
    internal RunState SkipRunReward(RunEngine engine) => ChangeRun(engine, state =>
    {
        engine.Skip(state);
        MarkDebugRun(engine, state);
    });

    internal RunState RerollRunOffer(RunEngine engine) => ChangeRun(engine, state =>
    {
        engine.Reroll(state);
        MarkDebugRun(engine, state);
    });

    // remix 8.5: the run shop on the run screen (NativeRunShop): buy option `index` of the page on screen, or show a tab or
    // the next page. The run's gold pays; the profile's gold is never touched.
    internal RunState BuyRunShopItem(RunEngine engine, int index) => ChangeRun(engine, state =>
    {
        engine.Buy(state, index);
        MarkDebugRun(engine, state);
    });

    // remix 8.47: a deck row's second click on the Remove tab removes that card without turning the page (RunEngine.ShopRemoveCard).
    internal RunState RemoveRunShopCard(RunEngine engine, string card) => ChangeRun(engine, state =>
    {
        engine.ShopRemoveCard(state, card);
        MarkDebugRun(engine, state);
    });

    internal RunState ShowRunShop(RunEngine engine, RunShopTab tab) => ChangeRun(engine, state => engine.ShopShow(state, tab));
    // The page before (step -1) or after (step +1) on the tab on screen (the visit screens' page arrows).
    internal RunState TurnRunShopPage(RunEngine engine, int step) => ChangeRun(engine, state => engine.ShopTurnPage(state, step));
    // remix 8.9: a visit chosen on the run map (RunEngine.VisitMapNode).
    internal RunState VisitRunNode(RunEngine engine, int nodeId) => ChangeRun(engine, state => engine.VisitMapNode(state, nodeId));
    // remix 8.13: a fight picked on the run map's third layout (RunEngine.SelectMapFight).
    internal RunState SelectRunFight(RunEngine engine, int nodeId) => ChangeRun(engine, state => engine.SelectMapFight(state, nodeId));

    // A resumed run can be using a different admission check than the one it started with.
    private static void MarkDebugRun(RunEngine engine, RunState state, bool debugFight = false)
    {
        if (!state.DebugRun && (debugFight || engine.AllowIncomplete && !engine.Admission.IsReady))
            state.DebugRun = true;
    }

    internal RunState RetireRun(RunEngine engine) => ChangeRun(engine, engine.Retire, true);
    internal RunState MarkRunEndSeen(RunEngine engine) => ChangeRun(engine, engine.MarkRunEndSeen);
    // remix 8.25: the DEFEAT screen's two answers (RunEngine.Revive / Decline); declining ends the run and pays its reward.
    internal RunState ReviveRun(RunEngine engine) => ChangeRun(engine, engine.Revive);
    internal RunState DeclineRunRevive(RunEngine engine) => ChangeRun(engine, engine.Decline, true);

    // Card backs the mode granted that the client has not presented yet.
    internal IReadOnlyList<int> UnshownRunCardBacks(RunDefinition definition) =>
        data.Runs?.FirstOrDefault(s => s.Definition == definition.Id)?.UnshownCardBacks.ToList() ?? new List<int>();

    internal void MarkRunCardBacksShown(RunDefinition definition, IEnumerable<int> shownBacks) => CommitChange(next =>
    {
        LocalRunSlot slot = Slot(next, definition.Id, false);
        var shown = new HashSet<int>(shownBacks ?? Enumerable.Empty<int>());
        slot?.UnshownCardBacks.RemoveAll(back => shown.Contains(back));
        return 0;
    });

    // Run rewards the mode paid that the client has not presented yet (#27), oldest first. The grant already happened with
    // the run's end; a receipt that survives a reload (the game closed before its popup) is presented on the next launch.
    internal IReadOnlyList<LocalRunRewardReceipt> UnshownRunRewards(RunDefinition definition) =>
        (data.Runs?.FirstOrDefault(s => s.Definition == definition.Id)?.RunRewards ?? new List<LocalRunRewardReceipt>())
            .Where(receipt => receipt != null && !receipt.Shown).Select(Copy).ToList();

    // A chooser selection is only a highlighted adventure. Any visible mode can still owe a popup on that screen.
    internal RunDefinition NextRunReward(IEnumerable<RunDefinition> visible, RunDefinition selected, bool chooser,
        bool bonusChallenge, Func<int, bool> canDisplayCardBack)
    {
        foreach (var definition in visible)
        {
            if (!chooser && definition != selected) continue;
            if (UnshownRunRewards(definition).Count == 0 && !UnshownRunCardBacks(definition).Any(canDisplayCardBack)) continue;
            var run = RunOf(definition);
            if (bonusChallenge || run == null || run.Status == RunStatus.Active || run.Status == RunStatus.Retired || run.RunEndSeen)
                return definition;
        }
        return null;
    }

    // Presentation bookkeeping only: flipping Shown never grants or credits anything again. Exactly the receipts this
    // batch presented flip (a receipt added while a popup was up stays unshown for its own), and the history cap trims
    // shown receipts, oldest first — never one still waiting for its popup.
    internal void MarkRunRewardsShown(RunDefinition definition, IEnumerable<string> shownIds) => CommitChange(next =>
    {
        LocalRunSlot slot = Slot(next, definition.Id, false);
        var shown = new HashSet<string>(shownIds ?? Enumerable.Empty<string>(), StringComparer.Ordinal);
        foreach (var receipt in slot?.RunRewards ?? new List<LocalRunRewardReceipt>())
            if (receipt != null && shown.Contains(receipt.Id)) receipt.Shown = true;
        TrimRunRewardReceipts(slot);
        return 0;
    });

    // #27: what a finished run paid, in the same commit as the run's own end. The table row is the run's bosses defeated,
    // the profile's grind tier of the day scales gold and dust (DraftRules' Arena convention), and the packs come from the
    // standard reward pack selection (the same missing-copy weighting as a great-win or Arena pack, drawn from the receipt
    // id and the run's seed). The receipt stores the paid amounts, so neither a retuned table nor a later pace change can
    // rewrite it; a boss-less run pays nothing and stores nothing (start-and-retire cannot farm the mode).
    private static void PayRunReward(LocalProfileData next, LocalRunSlot slot, RunState state, RunDefinition definition)
    {
        if (RunRewardsOff && !RunGoldOnly) return;
        if (state.BossesDefeated <= 0) return;
        RunRewardTable table = RunRewardTable.Rewards();
        table.Pay(state.BossesDefeated, out int gold, out int dust, out int packs);
        if (RunGoldOnly) { gold = RunFightGold * state.BossesDefeated + (state.Status == RunStatus.Won ? RunWinGold : 0); dust = packs = 0; }
        GrindTier tier = GrindTiers.Find(next.GrindTier);
        string id = Guid.NewGuid().ToString("D");
        var receipt = new LocalRunRewardReceipt {
            Id = id, Definition = definition.Id, Class = state.Class, Status = state.Status.ToString(),
            BossesDefeated = state.BossesDefeated, TableVersion = table.Version, GrindTier = tier.Id,
            Gold = RunGoldOnly ? gold : tier.Gold(gold), Dust = tier.Dust(dust),
            PackTypes = Enumerable.Repeat(RewardPackSet(next, new LocalMatchRecord { Id = id, Seed = unchecked((int)state.Seed) }), packs).ToList() };
        next.GoldBalance = checked(next.GoldBalance + receipt.Gold);
        next.DustBalance = checked(next.DustBalance + receipt.Dust);
        foreach (string pack in receipt.PackTypes) AddPacks(next, pack, 1);
        slot.RunRewards.Add(receipt);
        TrimRunRewardReceipts(slot);
    }

    // The history cap (Arena audit receipts: enough to present and audit, never an unbounded save) trims oldest-first and
    // only receipts the client has presented: an unshown one waits for its popup even past the cap (a save may hold the cap
    // of shown receipts plus the cap again waiting), and the trim runs again as receipts are marked shown. Unshown ones can
    // still pile up past the cap itself (runs ended without their popup ever showing); at twice the cap the save would no
    // longer load (ValidateRuns refuses it), so the oldest never-presented one is trimmed there too — its gold, dust and
    // packs were credited with the run's end, so only its audit record is dropped, never a grant.
    private static void TrimRunRewardReceipts(LocalRunSlot slot)
    {
        var receipts = slot?.RunRewards;
        if (receipts == null) return;
        for (int index = 0; index < receipts.Count && receipts.Count > MaximumRunRewardReceipts; index++)
            if (receipts[index].Shown) { receipts.RemoveAt(index); index--; }
        for (int index = 0; index < receipts.Count && receipts.Count > 2 * MaximumRunRewardReceipts; index++)
            if (!receipts[index].Shown) { receipts.RemoveAt(index); index--; }
    }

    internal IReadOnlyList<LocalRunFlag> RunClientFlags(RunDefinition definition) =>
        (data.Runs?.FirstOrDefault(s => s.Definition == definition.Id)?.ClientFlags ?? new List<LocalRunFlag>())
            .Select(f => new LocalRunFlag { Subkey = f.Subkey, Values = f.Values.ToList() }).ToList();

    // Keeps what the client wrote for the mode (voice lines and tutorials it has shown); an empty list removes the flag.
    internal void SetRunClientFlag(RunDefinition definition, int subkey, IList<long> values) => CommitChange(next =>
    {
        if (subkey <= 0 || values == null || values.Count > 512) throw new ArgumentException("Invalid run client flag.");
        LocalRunSlot slot = Slot(next, definition.Id, true);
        slot.ClientFlags.RemoveAll(f => f.Subkey == subkey);
        if (values.Count > 0) slot.ClientFlags.Add(new LocalRunFlag { Subkey = subkey, Values = values.ToList() });
        slot.ClientFlags.Sort((a, b) => a.Subkey.CompareTo(b.Subkey));
        return 0;
    });

    private RunState ChangeRun(RunEngine engine, Action<RunState> change, bool payEndReward = false) => CommitChange(next =>
    {
        LocalRunSlot slot = Slot(next, engine.Definition.Id, false);
        if (slot?.FightId != null || slot?.BonusFightId != null) throw new InvalidOperationException("A run fight is under way.");
        RunState state = slot?.Run == null ? null : Usable(engine.Definition, slot.Run);
        if (state == null) throw new InvalidOperationException("No run of " + engine.Definition.Id + ".");
        state.UnlockedTreasures = slot.UnlockedTreasures.ToList();
        change(state);
        slot.Run = ToRecord(state);
        if (payEndReward && state.Status != RunStatus.Active) PayRunReward(next, slot, state, engine.Definition);
        return state;
    });

    private static void RequireIdle(LocalProfileData profile)
    {
        if (profile.Pending != null) throw new InvalidOperationException("A local match is already pending.");
        if (RunFightUnderway(profile)) throw new InvalidOperationException("A run fight is under way.");
    }

    private static LocalRunSlot Slot(LocalProfileData profile, string definition, bool create)
    {
        LocalRunSlot slot = profile.Runs.FirstOrDefault(s => s.Definition == definition);
        if (slot == null && create) profile.Runs.Add(slot = new LocalRunSlot { Definition = definition });
        return slot;
    }

    private static RunState Usable(RunDefinition definition, LocalRunRecord run)
    {
        if (run.DefinitionVersion != definition.Version || definition.ClassStart(run.Class) == null) return null;
        if (run.BossesFought.Concat(run.Defeated).Concat(new[] { run.NextBoss, run.LostTo }).Any(id => id != null && definition.Boss(id) == null)) return null;
        try
        {
            RunState state = ToState(definition, run);
            state.Remix.Ascension = definition.Remix.AscensionOf(state.Remix.Ascension);
            // An Active run that already defeated every boss of the mode cannot exist (the engine ends the run as Won on
            // the last boss): a corrupted save like that is not continued, so it cannot be retired for a full-clear payout.
            if (state.Status == RunStatus.Active && state.BossesDefeated >= definition.Rounds.Count) return null;
            return state;
        }
        catch (ArgumentException) { return null; }
    }

    private static RunState ToState(RunDefinition definition, LocalRunRecord run)
    {
        RunState state = NewState(definition, run);
        // remix 8.15: the copies with their own affixes; a save from before (CopyModel 0) gives the id's list to one copy (two
        // copies never share an affix) and its first golden copies their look (RunCopies.FromShared).
        state.Copies = run.CopyModel >= LocalRunRecord.CurrentCopyModel
            ? (run.Copies ?? new List<LocalRunCopy>()).GroupBy(c => c.Card, StringComparer.Ordinal).ToDictionary(g => g.Key,
                g => g.Select(c => new RunCopy { Affixes = (c.Affixes ?? new List<string>()).ToList(), Golden = c.Golden }).ToList(), StringComparer.Ordinal)
            : RunCopies.FromShared(state.Deck, (run.Affixes ?? new List<LocalRunAffix>()).ToDictionary(a => a.Card, a => a.Affixes.ToList(), StringComparer.Ordinal),
                state.Remix.Golden);
        RunCopies.Sync(state);
        return state;
    }

    // remix 9.00: the first faces of the Mage relics of 8.99 have no art in the client. A saved run takes the new ones, the same relics.
    private static readonly Dictionary<string, string> RelicFaces = new Dictionary<string, string>(StringComparer.Ordinal) {
        ["DALA_Mage_10"] = "PVPDR_SCH_Passive06", ["DALA_Mage_02"] = "PVPDR_BAR_Passive20", ["DALA_Mage_05"] = "PVPDR_SCH_Passive28" };

    private static string Faced(string card) => card != null && RelicFaces.TryGetValue(card, out string face) ? face : card;

    private static RunState NewState(RunDefinition definition, LocalRunRecord run) => new RunState {
        Definition = definition.Id, DefinitionVersion = run.DefinitionVersion, Class = run.Class, Hero = run.Hero, Seed = run.Seed,
        Step = run.Step, Status = (RunStatus)Enum.Parse(typeof(RunStatus), run.Status), Deck = run.Deck.ToList(),
        Passives = run.Passives.Select(Faced).ToList(), BossesFought = run.BossesFought.ToList(), Defeated = run.Defeated.ToList(), BossesDefeated = run.BossesDefeated,
        // Old saves only have the deck. Owning the guaranteed card is the closest evidence of a past pick.
        ChosenBuckets = run.ChosenBuckets?.ToList() ?? definition.Buckets
            .Where(b => b.Class == run.Class && b.ChosenWeight != RunDefinition.DefaultWeight
                && b.GuaranteedCard != null && run.Deck.Contains(b.GuaranteedCard)).Select(b => b.Id).ToList(),
        NextBoss = run.NextBoss, LostTo = run.LostTo,
        PendingRewards = run.PendingRewards.Select(kind => (RunRewardKind)Enum.Parse(typeof(RunRewardKind), kind)).ToList(),
        Offer = run.Offer == null ? null : new RunOffer {
            Kind = (RunRewardKind)Enum.Parse(typeof(RunRewardKind), run.Offer.Kind), Rerolls = run.Offer.Rerolls,
            Options = run.Offer.Options.Select(o => new RunOption { BucketId = o.BucketId, Title = o.Title, Cards = o.Cards.Select(Faced).ToList(),
                Affixes = o.Affixes == null || o.Affixes.Count == 0 ? null : o.Affixes.Select(a => a == "" ? null : a).ToList() }).ToList() },
        Rerolls = run.Rerolls, OfferRerolls = run.OfferRerolls, HeroSkin = run.HeroSkin, CardBack = run.CardBack, Coin = run.Coin, RunEndSeen = run.RunEndSeen, DebugRun = run.DebugRun,
        Remix = ToState(run.Remix),
    };

    // remix.8's run state (RunRemixState); absent in a save: empty. remix 12/12: a save's run dust becomes gold (DropDust).
    private static RunRemixState ToState(LocalRunRemix remix)
    {
        RunRemixState state = ToStateAsSaved(remix);
        state.DropDust();
        return state;
    }

    private static RunRemixState ToStateAsSaved(LocalRunRemix remix) => remix == null ? new RunRemixState() : new RunRemixState {
        Ascension = remix.Ascension, HeroPower = remix.HeroPower, PityMet = remix.PityMet,
        Challenge = remix.Challenge, ChallengeDone = remix.ChallengeDone, AnomalyChosen = remix.AnomalyChosen, Anomaly = remix.Anomaly,
        Golden = (remix.Golden ?? new List<LocalRunCount>()).ToDictionary(g => g.Card, g => g.Count, StringComparer.Ordinal),
        Growth = (remix.Growth ?? new List<LocalRunGrowth>()).GroupBy(g => g.Card, StringComparer.Ordinal)
            .ToDictionary(g => g.Key, g => g.ToDictionary(x => x.Affix, x => x.Count, StringComparer.Ordinal), StringComparer.Ordinal),
        Wallet = (remix.Wallet ?? new List<LocalRunBalance>()).ToDictionary(w => w.Currency, w => w.Amount, StringComparer.Ordinal),
        Shop = remix.Shop == null ? null : new RunShopState {
            Visit = remix.Shop.Visit, Tab = (RunShopTab)Enum.Parse(typeof(RunShopTab), remix.Shop.Tab), Page = remix.Shop.Page, Removals = remix.Shop.Removals,
            Lab = remix.Shop.Lab, NoShop = remix.Shop.NoShop, Crafted = remix.Shop.Crafted, Disenchanted = remix.Shop.Disenchanted,
            Event = remix.Shop.Event, EventCard = remix.Shop.EventCard, EventTarget = remix.Shop.EventTarget, Place = remix.Shop.Place, Jobs = remix.Shop.Jobs,
            Items = (remix.Shop.Items ?? new List<LocalRunShopItem>()).Select(i => new RunShopItem {
                Tab = (RunShopTab)Enum.Parse(typeof(RunShopTab), i.Tab), Card = Faced(i.Card), Affix = i.Affix, Affixes = (i.Affixes ?? new List<string>()).ToList(),
                Golden = i.Golden, Currency = i.Currency, Price = i.Price, Sold = i.Sold, Choice = i.Choice, Target = i.Target, Amount = i.Amount,
                Targets = (i.Targets ?? new List<string>()).ToList() }).ToList() },
        Health = remix.Health, Events = (remix.Events ?? new List<string>()).ToList(),
        Map = remix.Map, MapVisits = (remix.MapVisits ?? new List<int>()).ToList(), MapVersion = remix.MapVersion,
        MapPath = (remix.MapPath ?? new List<int>()).ToList(), MapFightNode = remix.MapFightNode, OptionalWins = remix.OptionalWins, EliteWins = remix.EliteWins,
        Smithy = remix.Smithy, Camp = remix.Camp, HeroPowerDiscount = remix.HeroPowerDiscount, PlayerChronos = remix.PlayerChronos, BossChronos = remix.BossChronos,
        Places = remix.Places, Pacts = remix.Pacts, Blessing = remix.Blessing, BlessingFights = remix.BlessingFights,
        ReviveUsed = remix.ReviveUsed, RevivePending = remix.RevivePending, LockedNodes = (remix.LockedNodes ?? new List<int>()).ToList(), MapRowOpen = remix.MapRowOpen,
        Ignored = (remix.Ignored ?? new List<LocalRunIgnored>()).ToDictionary(i => i.Card, i => new RunIgnoredCard { Times = i.Times, Rest = i.Rest }, StringComparer.Ordinal),
        OtherClass = (remix.OtherClass ?? new List<string>()).ToList(),
        EchoTag = remix.EchoTag, EchoPasses = remix.EchoPasses, EchoShown = remix.EchoShown, Opening = (remix.Opening ?? new List<string>()).ToList(), Bag = (remix.Bag ?? new List<string>()).ToList(),
        KeyPasses = (remix.KeyPasses ?? new List<LocalRunIgnored>()).ToDictionary(i => i.Card, i => i.Times, StringComparer.Ordinal),
        Duplicated = (remix.Duplicated ?? new List<LocalRunIgnored>()).ToDictionary(i => i.Card, i => i.Times, StringComparer.Ordinal),
    };

    private static LocalRunRemix ToRecord(RunRemixState remix) => remix == null || remix.IsEmpty ? null : new LocalRunRemix {
        Ascension = remix.Ascension, HeroPower = remix.HeroPower, PityMet = remix.PityMet,
        Challenge = remix.Challenge, ChallengeDone = remix.ChallengeDone, AnomalyChosen = remix.AnomalyChosen, Anomaly = remix.Anomaly,
        Golden = remix.Golden.OrderBy(p => p.Key, StringComparer.Ordinal).Select(p => new LocalRunCount { Card = p.Key, Count = p.Value }).ToList(),
        Growth = remix.Growth.OrderBy(p => p.Key, StringComparer.Ordinal).SelectMany(p => p.Value.OrderBy(a => a.Key, StringComparer.Ordinal)
            .Select(a => new LocalRunGrowth { Card = p.Key, Affix = a.Key, Count = a.Value })).ToList(),
        Wallet = remix.Wallet.OrderBy(p => p.Key, StringComparer.Ordinal).Select(p => new LocalRunBalance { Currency = p.Key, Amount = p.Value }).ToList(),
        Shop = remix.Shop == null ? null : new LocalRunShop {
            Visit = remix.Shop.Visit, Tab = remix.Shop.Tab.ToString(), Page = remix.Shop.Page, Removals = remix.Shop.Removals,
            Lab = remix.Shop.Lab, NoShop = remix.Shop.NoShop, Crafted = remix.Shop.Crafted, Disenchanted = remix.Shop.Disenchanted,
            Event = remix.Shop.Event, EventCard = remix.Shop.EventCard, EventTarget = remix.Shop.EventTarget, Place = remix.Shop.Place, Jobs = remix.Shop.Jobs,
            Items = remix.Shop.Items.Select(i => new LocalRunShopItem { Tab = i.Tab.ToString(), Card = i.Card, Affix = i.Affix, Affixes = i.Affixes.ToList(),
                Golden = i.Golden, Currency = i.Currency, Price = i.Price, Sold = i.Sold, Choice = i.Choice, Target = i.Target, Amount = i.Amount,
                Targets = i.Targets.ToList() }).ToList() },
        Health = remix.Health, Events = remix.Events.ToList(),
        Map = remix.Map, MapVisits = remix.MapVisits.ToList(), MapVersion = remix.MapVersion,
        MapPath = remix.MapPath.ToList(), MapFightNode = remix.MapFightNode, OptionalWins = remix.OptionalWins, EliteWins = remix.EliteWins,
        Smithy = remix.Smithy, Camp = remix.Camp, HeroPowerDiscount = remix.HeroPowerDiscount, PlayerChronos = remix.PlayerChronos, BossChronos = remix.BossChronos,
        Places = remix.Places, Pacts = remix.Pacts, Blessing = remix.Blessing, BlessingFights = remix.BlessingFights,
        ReviveUsed = remix.ReviveUsed, RevivePending = remix.RevivePending, LockedNodes = remix.LockedNodes.ToList(), MapRowOpen = remix.MapRowOpen,
        Ignored = remix.Ignored.OrderBy(p => p.Key, StringComparer.Ordinal).Select(p => new LocalRunIgnored { Card = p.Key, Times = p.Value.Times, Rest = p.Value.Rest }).ToList(),
        OtherClass = remix.OtherClass.ToList(),
        EchoTag = remix.EchoTag, EchoPasses = remix.EchoPasses, EchoShown = remix.EchoShown, Opening = remix.Opening.ToList(), Bag = remix.Bag.ToList(),
        KeyPasses = remix.KeyPasses.OrderBy(p => p.Key, StringComparer.Ordinal).Select(p => new LocalRunIgnored { Card = p.Key, Times = p.Value }).ToList(),
        Duplicated = remix.Duplicated.OrderBy(p => p.Key, StringComparer.Ordinal).Select(p => new LocalRunIgnored { Card = p.Key, Times = p.Value }).ToList(),
    };

    // remix 8.15: every copy of each card that has a copy that is not plain, in order (LocalRunCopy), by card id.
    private static List<LocalRunCopy> SavedCopies(RunState state)
    {
        RunCopies.Sync(state);
        return state.Copies.Where(p => p.Value.Any(c => !c.IsPlain)).OrderBy(p => p.Key, StringComparer.Ordinal)
            .SelectMany(p => p.Value.Select(c => new LocalRunCopy { Card = p.Key, Affixes = c.Affixes.ToList(), Golden = c.Golden })).ToList();
    }

    private static LocalRunRecord ToRecord(RunState state) => new LocalRunRecord {
        DefinitionVersion = state.DefinitionVersion, Class = state.Class, Hero = state.Hero, Seed = state.Seed, Step = state.Step,
        Status = state.Status.ToString(), Deck = state.Deck.ToList(), Passives = state.Passives.ToList(),
        ChosenBuckets = state.ChosenBuckets.ToArray(),
        BossesFought = state.BossesFought.ToList(), Defeated = state.Defeated.ToList(), BossesDefeated = state.BossesDefeated, NextBoss = state.NextBoss, LostTo = state.LostTo,
        PendingRewards = state.PendingRewards.Select(kind => kind.ToString()).ToList(),
        Offer = state.Offer == null ? null : new LocalRunOffer { Kind = state.Offer.Kind.ToString(), Rerolls = state.Offer.Rerolls,
            Options = state.Offer.Options.Select(o => new LocalRunOption { BucketId = o.BucketId, Title = o.Title, Cards = o.Cards.ToList(),
                Affixes = o.Affixes?.Select(a => a ?? "").ToList() }).ToList() },
        Copies = SavedCopies(state),
        CopyModel = SavedCopies(state).Count > 0 ? LocalRunRecord.CurrentCopyModel : 0,
        Rerolls = state.Rerolls, OfferRerolls = state.OfferRerolls, HeroSkin = state.HeroSkin, CardBack = state.CardBack, Coin = state.Coin, RunEndSeen = state.RunEndSeen, DebugRun = state.DebugRun,
        Remix = ToRecord(state.Remix),
    };
}
