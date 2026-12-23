using System;
using System.Collections.Generic;
using System.Linq;

// What the next boss fight needs, read from a run between fights.
public sealed class RunEncounter
{
    public RunBoss Boss;
    // The cards the boss fights with: null for its whole deck (RunEngine.BossDeck, remix.8.3).
    public IReadOnlyList<string> BossDeck;
    public int Round, PlayerHealth, BossStartingMana;
    // remix 8.19: the Health percent the boss has on top of its own and of the Ascension level's (an enhanced boss of the map).
    public int BossHealthBonus;
    public string Class, Hero;
    public IReadOnlyList<string> Deck, Passives;
    // remix 8.15: per deck position (Deck order), the affixes that copy plays with (empty for a plain copy) and whether it is a
    // golden copy (its affixes in their "+" version). RunCopies.DeckAffixes, DeckGolden.
    public IReadOnlyList<IReadOnlyList<string>> DeckAffixes;
    public IReadOnlyList<bool> DeckGolden;
    // remix.8 (RunRemixOptions), empty when its options are off: the Ascension level's modifiers, the boss's relics (its
    // loadout) and deck affixes, the run's anomaly, the chosen hero power (null: the hero's own), the golden copies (card id ->
    // count, read from DeckGolden) and what persistent affixes grew (card id -> affix -> count).
    public RunAscensionModifiers Modifiers;
    public IReadOnlyList<string> BossRelics;
    public IReadOnlyDictionary<string, IReadOnlyList<string>> BossAffixes;
    // remix 8.16 ("bossGolden"): the boss's golden copies (card id -> count), null for none (RunEngine.BossGolden).
    public IReadOnlyDictionary<string, int> BossGolden;
    // remix 8.19 ("bossPower", RunBossPower): the boss's extra starting hand, out of BossDeck (null for none), and the run's
    // passive treasures it starts with on top of BossRelics (null for none).
    public IReadOnlyList<string> BossHand, BossTreasures;
    // remix 8.23 ("bossPower" manaSpread, refill, noHandDiscount): mana crystals the boss gets later (one at the start of each of its
    // own turns from the 3rd), what it holds in hand at most for the refill and how many cards it draws then, and the affixes of
    // its extra hand where they differ from BossAffixes. 0 / null: off.
    public int BossManaLater, BossRefillHand, BossRefillCards;
    // remix 8.37: how many of its first turns add the boss no mana crystal (the round's negative "bossMana" step); 0: even.
    public int BossManaBehind;
    public IReadOnlyDictionary<string, IReadOnlyList<string>> BossHandAffixes;
    // remix 9.13 ("chronos", RunChronoOptions): the side may get a chrono this fight.
    public bool PlayerChronos, BossChronos;
    // remix 9.14 ("companions", RunCompanionOptions): each side's, as "dragon-2"; null: none.
    public string PlayerCompanion, BossCompanion;
    // remix 9.17 ("reinforcements", RunReinforcementOptions): each side's, as "jaina"; null: none.
    public string PlayerReinforcement, BossReinforcement;
    public string Anomaly, HeroPower;
    public IReadOnlyDictionary<string, int> Golden;
    public IReadOnlyDictionary<string, IReadOnlyDictionary<string, int>> Growth;
    // remix 8.37: the camp's Hero Power discounts (RunRemixState.HeroPowerDiscount), for GameConfig.Player1HeroPowerDiscount.
    public int HeroPowerDiscount;
    // remix 8.19, the sanctuary's blessing on this fight (RunBlessings; null: none). Its Health is in PlayerHealth already.
    public string Blessing;
    public IReadOnlyList<string> PlayerBoard = Array.Empty<string>();
}

// The rules of a run: pure transitions over RunState, driven by an admitted RunDefinition. Only admitted content is ever
// offered or fought. Every random choice draws from StableSeed over (run seed, step, purpose), so the same seed and the
// same choices give the same run.
public sealed partial class RunEngine
{
    private const long BossDraw = 0x424F5353, OfferDraw = 0x4F464652, BundleDraw = 0x42554E44, AffixDraw = 0x41464658;

    public RunDefinition Definition { get; private set; }
    public RunAdmission Admission { get; private set; }
    private readonly Action<string> report;
    // Developer builds only: a run starts before its content is complete, and a round without an admitted boss fights any
    // admitted boss. A full-catalog run can preview its final boss while that encounter is still under development.
    // Public builds never set it; there a run waits until every round and offer can be filled.
    public bool AllowIncomplete { get; private set; }

    // remix 8.31 (the user: "por ahora vamos a empezar sacando los afijos"): no affix is rolled or given anywhere, the
    // definition's "affixes" block aside. Card offers, the shop, the places, the events, the smithy's gilding, a triple merge's
    // top-up and the bosses' affixes all read AffixRules, which is null then. The smithy's marks (Innate, Lighten) are no
    // rolls and stay, golden Innate+ included; affixes a saved run already holds stay with it. The challenges, whose gift is an
    // affix, are not offered.
    // The plugin sets it from [Remix] Affixes (NativeRunAffixMode, off by default); false keeps every rule as before.
    public bool AffixesOff { get; set; }

    // The affix rules the run rolls with: the definition's, or none while AffixesOff.
    public RunAffixRules AffixRules => AffixesOff ? null : Definition.Affixes;

    // remix 8.32 (the user: "los poderes de héroe le sacan la gracia a las cartas de héroe; vamos a sacar la elección de poder
    // de héroe y dejar el poder de héroe estándar nomás"): the player plays the class's own hero power all run, so a hero card
    // replaces it as in Hearthstone. No pick of 3 at the start and no power drawn from the seed (the definition's "heroPowers"
    // aside), no camp upgrade (RunEngineSmithy.CampUpgrade: the camp offers its removal only), and ServedHeroPower is always
    // the hero's own, a saved run's chosen or upgraded power included. The bosses' powers are theirs and stay; so do the
    // relics (a relic that changes the power, A Prince's Ring or Justicar's Ring, still does in the match). The plugin sets it
    // from [Remix] HeroPowerChoice (NativeRunHeroPowerMode, off by default); false keeps every rule as before.
    public bool HeroPowerChoiceOff { get; set; }

    // The definition's hero power choice the run plays with: the "heroPowers" block, or none while HeroPowerChoiceOff.
    public RunHeroPowerOptions HeroPowerChoice => HeroPowerChoiceOff ? null : Definition.Remix.HeroPowers;

    public RunEngine(RunAdmission admission, bool allowIncomplete = false, Action<string> report = null)
    {
        Admission = admission ?? throw new ArgumentNullException(nameof(admission));
        this.report = report;
        Definition = admission.Definition;
        AllowIncomplete = allowIncomplete;
    }

    // The Round 1 boss a new run with this seed will face (identical to Start(cls, hero, seed).NextBoss), so the run screen
    // can preview the actual first opponent and its Health before the player picks a class.
    public string PreviewFirstBoss(long seed, string cls = null)
    {
        if (!Admission.IsReady && !AllowIncomplete) throw new InvalidOperationException(Definition.Id + " is not ready: " + string.Join("; ", Admission.Problems()));
        var preview = new RunState { Definition = Definition.Id, DefinitionVersion = Definition.Version, Class = cls, Seed = seed };
        // On the map (layout 3) the first row's first boss; the run shows it until a node is picked.
        if (MapRuns && RunMapLayout.Fits(Definition.Rounds.Count, RunMapLayout.CurrentVersion))
        {
            preview.Remix.Map = true;
            preview.Remix.MapVersion = RunMapLayout.CurrentVersion;
            preview.Remix.Places = preview.Remix.MapVersion >= 3 && Definition.Remix.Places.Any;
            return MapDefaultBoss(preview);
        }
        return PickBoss(preview, preview: true);
    }

    // heroSkin, cardBack, coin: the run's cosmetics (RunCosmeticOptions), drawn by the caller; stored as given, never drawn
    // here, so they take no Step and the round 1 boss stays the one PreviewFirstBoss showed. ascension: the level to play
    // (0..the definition's last; remix.8). unlockedTreasures: the treasures the profile has unlocked (boss treasure drops).
    public RunState Start(string cls, string hero, long seed, string heroSkin = null, int cardBack = 0, int coin = 0, int ascension = 0,
        IReadOnlyList<string> unlockedTreasures = null)
    {
        if (ascension < 0 || ascension > Definition.Remix.MaxAscension)
            throw new ArgumentOutOfRangeException(nameof(ascension), Definition.Id + " has Ascension 0.." + Definition.Remix.MaxAscension + ", not " + ascension);
        if (!Admission.IsReady && !AllowIncomplete) throw new InvalidOperationException(Definition.Id + " is not ready: " + string.Join("; ", Admission.Problems()));
        RunClassStart start = Definition.ClassStart(cls) ?? throw new ArgumentException(Definition.Id + " has no class " + cls);
        string resolvedHero = start.Hero ?? hero;
        if (string.IsNullOrEmpty(resolvedHero)) throw new ArgumentException("A run needs a hero card.");
        var state = new RunState {
            Definition = Definition.Id, DefinitionVersion = Definition.Version, Class = cls, Hero = resolvedHero, Seed = seed,
            HeroSkin = string.IsNullOrEmpty(heroSkin) ? null : heroSkin, CardBack = Math.Max(0, cardBack), Coin = Math.Max(0, coin),
            Status = RunStatus.Active, Deck = Definition.DraftPicks > 0 ? new List<string>() : start.Deck.ToList(),
            UnlockedTreasures = unlockedTreasures?.ToList() ?? new List<string>(),
        };
        state.Remix.Ascension = ascension;
        // remix 8.9: played on the map (RunEngineMap.cs), with the newest layout (remix 8.12).
        state.Remix.Map = MapRuns && RunMapLayout.Fits(Definition.Rounds.Count, RunMapLayout.CurrentVersion);
        state.Remix.MapVersion = state.Remix.Map ? RunMapLayout.CurrentVersion : 0;
        // remix 8.19: the smithy's and the camp's nodes, on a map that rows choices (layout 3 on).
        state.Remix.Smithy = state.Remix.MapVersion >= 3 && Definition.Remix.Smithy != null;
        state.Remix.Camp = state.Remix.MapVersion >= 3 && Definition.Remix.Camp != null;
        // remix 8.19: a new run on the map (layout 3 on) gets the definition's places on its choice rows; a run saved before keeps its map.
        state.Remix.Places = state.Remix.MapVersion >= 3 && Definition.Remix.Places.Any;
        // Layout 3: the boss shown is the first row's until a node is picked (the same one PreviewFirstBoss gave).
        state.NextBoss = state.Remix.MapVersion >= 3 ? MapDefaultBoss(state) : PickBoss(state);
        state.BossesFought.Add(state.NextBoss);
        if (state.Remix.MapVersion >= 3) foreach (string note in MapNotes(state)) report?.Invoke(note);
        // remix 8.5: the run shop's starting gold, the run's own (RunShop.cs).
        if (Definition.Remix.Shop != null) state.Remix.Earn(RunCurrency.Gold, Definition.Remix.Shop.StartGold);
        // remix.8's hero power: a pick of 3 first, or one drawn from the seed (no step of the run's sequence). Neither while
        // HeroPowerChoiceOff: the run plays the hero's own.
        RunHeroPowerOptions powers = HeroPowerChoice;
        if (powers != null && !powers.Choose) state.Remix.HeroPower = powers.Random(cls, seed, Admission.CanPlay);
        var opening = new List<RunRewardKind>();
        if (powers != null && powers.Choose) opening.Add(RunRewardKind.HeroPower);
        // remix.8.3's anomaly choice: 1 of 3 or none, after the hero power, for the whole run.
        if (Definition.Remix.Anomalies?.Choose == true) opening.Add(RunRewardKind.Anomaly);
        // remix.8's optional challenge: offered after the hero power, before the draft.
        // Not while the run gives no affixes (AffixesOff): the challenge's gift is one.
        if (Definition.Remix.Challenges != null && !AffixesOff) opening.Add(RunRewardKind.Challenge);
        // A drafted start: the picks come before the first fight (its boss is already chosen, as the preview shows).
        opening.AddRange(Enumerable.Repeat(RunRewardKind.Draft, Definition.DraftPicks));
        if (opening.Count > 0)
        {
            state.PendingRewards = opening;
            Advance(state);
        }
        return state;
    }

    // The modifiers of the run's Ascension level (remix.8): none at level 0 or without "ascension".
    public RunAscensionModifiers Modifiers(RunState state) =>
        Definition.Remix.Modifiers(Definition.Remix.AscensionOf(state?.Remix?.Ascension ?? 0));

    // The anomaly of the run's next fight (remix.8, "anomalies"), for the match and the run screen; null without anomalies.
    // A run that chose (RunAnomalyOptions.Choose) plays its choice, none included; one that did not (no choice yet, or an
    // older save) plays the seed's draw. A chosen anomaly the engine no longer plays falls back to none.
    public string Anomaly(RunState state)
    {
        RunAnomalyOptions anomalies = Definition.Remix.Anomalies;
        if (anomalies == null) return null;
        if (state?.Remix?.AnomalyChosen == true)
            return state.Remix.Anomaly != null && Admission.CanPlay(state.Remix.Anomaly) ? state.Remix.Anomaly : null;
        // Still to choose: none yet (the run screen shows no tile while the offer is up).
        if (state.Offer?.Kind == RunRewardKind.Anomaly || state.PendingRewards.Contains(RunRewardKind.Anomaly)) return null;
        return anomalies.At(state.Seed, state.Round, Modifiers(state).HostileAnomaly, Admission.CanPlay);
    }

    // The player's Health for the next fight; an ended run keeps the Health of its last fight (a won run's final boss).
    public int PlayerHealth(RunState state)
    {
        RunAscensionModifiers modifiers = Modifiers(state);
        int perWin = modifiers.PlayerHealthPerWin >= 0 ? modifiers.PlayerHealthPerWin : Definition.HealthPerWin;
        return Math.Max(1, Definition.BaseHealth + modifiers.PlayerHealthBase + perWin * Math.Min(state.BossesDefeated, Definition.Rounds.Count - 1)
            + EventHealth(state) + state.Remix.OptionalWins * Definition.Remix.Map.OptionalHealth + BlessingHealth(state));
    }

    // The Health the next fight starts with once Start of Game has run (a doubling treasure applies), for the run screen.
    public int FightStartHealth(RunState state) =>
        PlayerHealth(state) << state.Passives.Count(Definition.DoubleStartingHealth.Contains);

    public RunEncounter NextEncounter(RunState state)
    {
        RequireBetweenFights(state);
        if (state.Offer != null) throw new InvalidOperationException("Choose the pending reward before the next fight.");
        RunCopies.Sync(state);
        RunBoss boss = Definition.Boss(state.NextBoss);
        // Upstream's guard, kept lenient for the remix: a missing boss always throws; the full-catalog final round (upstream's
        // Monster Hunt) also needs an admitted boss of that round. A remix run's saved boss is fought as before.
        if (boss == null
            || IsFullCatalogFinal(state) && (!Admission.Bosses.Contains(boss.Id) || !boss.Rounds.Contains(state.Round)))
            throw new InvalidOperationException(Definition.Name + ": the Round " + state.Round + " encounter is not available in this build.");
        if (boss.MirrorsPlayerDeck)
            boss = new RunBoss {
                Id = boss.Id, Family = boss.Family, Hero = boss.Hero, HeroPower = boss.HeroPower, Source = boss.Source,
                Rounds = boss.Rounds, Weight = boss.Weight, Classes = boss.Classes, MirrorsPlayerDeck = true,
                StartingWeapon = boss.StartingWeapon, TreasureDrop = boss.TreasureDrop, Health = boss.Health,
                Deck = state.Deck.ToList(), Board = boss.Board, PlayerHand = boss.PlayerHand,
            };
        RunRemixOptions remix = Definition.Remix;
        RunAscensionModifiers modifiers = Modifiers(state);
        int round = state.Round;
        RunMapKind? node = MapFoughtNode(state)?.Kind;
        RunMapRules map = remix.Map;
        bool enhanced = node == RunMapKind.Enhanced;
        // An elite (layout 3) fights as the tier above: its affixes, relics, mana and deck upgrade are the next round's. An enhanced
        // boss (layout 6) too, by its own bonus, and stronger still: more Health, mana and affix points, and its own relics.
        if (node == RunMapKind.Elite) round = Math.Min(Definition.Rounds.Count, round + map.EliteTierBonus);
        if (enhanced) round = Math.Min(Definition.Rounds.Count, round + map.EnhancedTierBonus);
        remix.BossRelics.TryGetValue(boss.Id, out var relics);
        remix.BossCore.TryGetValue(boss.Id, out var core);
        // remix 8.9: the round's deck upgrade first ("bossDeckUpgrade"), so the affixes and the deck match see the new cards.
        var upgraded = remix.BossDeckUpgrade?.Apply(Definition, Admission, boss, core, round, state.Seed);
        // remix 8.19 ("bossPower"): then the curve fix and the board clears, on the upgraded deck.
        RunBossPower power = remix.BossPower;
        List<string> clears = null;
        var shaped = power?.Shape(Definition, Admission, boss, upgraded ?? boss.Deck, core, round, state.Seed, out clears,
            remix.BossDeckUpgrade?.ThemeBuckets ?? 2);
        IReadOnlyList<string> fightDeck = shaped ?? upgraded;
        RunBoss fought = fightDeck == null ? boss : new RunBoss { Id = boss.Id, Family = boss.Family, Hero = boss.Hero, HeroPower = boss.HeroPower,
            Source = boss.Source, Rounds = boss.Rounds, Weight = boss.Weight, Health = boss.Health, Deck = fightDeck, Board = boss.Board, PlayerHand = boss.PlayerHand };
        var draw = remix.BossAffixes?.Draw(AffixRules, Admission.AffixCards, fought, core, round, state.Seed,
            modifiers.BossAffixPointsAt(round) + (enhanced ? map.EnhancedAffixPoints : 0));
        IReadOnlyList<string> bossRelics = modifiers.BossRelics(relics, round, Definition.Rounds.Count, remix.BossRelicCount);
        if (enhanced && relics != null && map.EnhancedRelics > bossRelics.Count) bossRelics = relics.Take(map.EnhancedRelics).ToList();
        // Balance: the fit below counts the boss's own relics in its total, so none comes on top.
        if (remix.BossPower?.Fit != null) bossRelics = new string[0];
        var bossAffixes = draw?.Affixes;
        // The deck match keeps the budget's affixed cards first; the floor's (every other card) would keep the deck's order.
        var budgetAffixes = draw?.Affixes.Where(p => draw.Tiers[p.Key] != RunBossAffixRules.Floor).ToDictionary(p => p.Key, p => p.Value, StringComparer.Ordinal);
        var bossDeck = BossDeck(state, fought, core, budgetAffixes, clears) ?? fightDeck;
        // remix 8.19: the black market's pacts give every boss more mana (PactMana); the extra hand is picked for it.
        // remix 8.23 (manaSpread): what it has above the cap arrives later; the pacts, bought knowing their price, stay on top.
        int plainMana = modifiers.BossMana(Definition.Round(round).BossStartingMana, round) + (enhanced ? map.EnhancedMana : 0);
        int startMana = power?.SpreadStart(plainMana) ?? plainMana;
        int bossMana = PactMana(state, startMana);
        var affixView = bossAffixes == null || bossAffixes.Count == 0 ? null
            : bossAffixes.ToDictionary(p => p.Key, p => (IReadOnlyList<string>)p.Value, StringComparer.Ordinal);
        // The golden copies are drawn over the whole deck it fights with; then its extra hand leaves the deck (RunAffixCards.NpcCards
        // gives the hand its share of them).
        var bossGolden = BossGolden(state, fought, core, bossDeck ?? fought.Deck, bossAffixes, GoldenCardsOff ? 0 : remix.BossGoldenAt(round));
        // remix 8.37: the run's final boss (its last round, never the optional fight before it) takes the final's extra treasures.
        bool finalBoss = state.Round == Definition.Rounds.Count && node != RunMapKind.Optional && node != RunMapKind.Elite;
        var treasures = power?.TakeTreasures(Definition, Admission, boss,
            state.Passives.Concat(relics ?? new string[0]).Concat(bossRelics), round, state.Seed, finalBoss, bossDeck ?? fought.Deck);
        List<string> bossHand = null;
        if (power != null && power.HandAt(round) > 0)
        {
            var rest = (bossDeck ?? fought.Deck).ToList();
            // remix 8.45: the extra hand leaves room for what the boss's relics and treasures draw (RunBossPower.HandRoom).
            bossHand = power.TakeHand(Admission.AffixCards, boss, rest, bossMana, affixView, round, state.Seed,
                bossRelics.Concat(treasures ?? new List<string>()));
            if (bossHand.Count > 0) bossDeck = rest;
        }
        var handAffixes = power?.HandAffixes(AffixRules, Admission.AffixCards, bossHand, affixView, round, state.Seed, boss);
        return new RunEncounter {
            Boss = boss, Round = state.Round, PlayerHealth = PlayerHealth(state),
            BossDeck = bossDeck,
            // The round's golden cards (an elite: the next round's, as the rest of its strength).
            BossGolden = bossGolden,
            BossHand = bossHand == null || bossHand.Count == 0 ? null : bossHand,
            BossTreasures = treasures == null || treasures.Count == 0 ? null : treasures,
            BossStartingMana = bossMana,
            BossManaLater = plainMana - startMana,
            BossManaBehind = Definition.Round(round).BossManaBehind,
            BossRefillHand = power?.RefillHandAt(round) ?? 0, BossRefillCards = power?.RefillCardsAt(round) ?? 0,
            BossHandAffixes = handAffixes,
            PlayerChronos = remix.Chronos?.Allows(state.Round, state.Remix.PlayerChronos) ?? false,
            BossChronos = remix.Chronos?.Allows(state.Round, state.Remix.BossChronos) ?? false,
            PlayerCompanion = remix.Companions?.PlayerAt(state.Seed, state.Round), BossCompanion = remix.Companions?.BossAt(state.Seed, state.Round),
            PlayerReinforcement = remix.Reinforcements?.PlayerAt(state.Seed, state.Class, state.Round), BossReinforcement = remix.Reinforcements?.BossAt(state.Seed, fought.Hero, state.Round),
            BossHealthBonus = enhanced ? map.EnhancedHealthPercent : 0,
            Blessing = Blessing(state),
            Class = state.Class, Hero = state.Hero, Deck = state.Deck.ToList(), Passives = state.Passives.ToList(),
            DeckAffixes = RunCopies.DeckAffixes(state), DeckGolden = RunCopies.DeckGolden(state),
            Modifiers = modifiers,
            // remix 9.21: a relic that doubles Deathrattles stays out while the deck holds a card that loops on its own (RunDeathrattleLoops).
            BossRelics = bossRelics.Where(Admission.CanPlay).Where(id => !(RunDeathrattleLoops.Doublers.Contains(id) && RunDeathrattleLoops.HasLoop(bossDeck ?? fought.Deck))).ToList(),
            BossAffixes = affixView,
            Anomaly = Anomaly(state),
            // A power the definition no longer lists or the engine no longer implements (an old save) falls back to the hero's own.
            HeroPower = ServedHeroPower(state),
            Golden = state.Remix.Golden.Count == 0 ? null : new Dictionary<string, int>(state.Remix.Golden, StringComparer.Ordinal),
            Growth = state.Remix.GrowthView(),
            HeroPowerDiscount = CampHeroPowerDiscount(state),
            PlayerBoard = Definition.ClassStart(state.Class)?.StartingBoard ?? Array.Empty<string>(),
        };
    }

    // The boss's golden cards (remix 8.16, "bossGolden"): `count` golden copies, one per card id of the deck it fights with
    // (a second copy of an id only once every id has one). Which ids, in order: its core cards (what the boss is), then its
    // affixed ones (so their "+" shows), then the rest in an order drawn from the run's seed and the boss (no step of the run's
    // sequence, so the bosses and offers stay the same). A mix of its best and ordinary cards, not only its weakest. Only
    // minions, spells and weapons (RunAffixes.CanBeGolden). Null for none.
    private const long BossGoldenDraw = 0x42474F4C;

    public IReadOnlyDictionary<string, int> BossGolden(RunState state, RunBoss boss, IReadOnlyList<string> core, IReadOnlyList<string> deck,
        IReadOnlyDictionary<string, List<string>> affixes, int count)
    {
        IRunAffixCards cards = Admission.AffixCards;
        if (count <= 0 || boss == null || deck == null || cards == null) return null;
        var ids = deck.Distinct().Where(id => RunAffixRules.Types.Contains(cards.TypeOf(id))).ToList();
        var random = new Random(StableSeed.Derive(state.Seed, BossGoldenDraw, RunRemixOptions.Hash(boss.Id)));
        for (int i = ids.Count - 1; i > 0; i--) { int j = random.Next(i + 1); string s = ids[i]; ids[i] = ids[j]; ids[j] = s; }
        // OrderBy is stable: each group keeps the drawn order.
        var order = ids.OrderBy(id => core != null && core.Contains(id) ? 0 : affixes != null && affixes.ContainsKey(id) ? 1 : 2).ToList();
        var golden = new Dictionary<string, int>(StringComparer.Ordinal);
        int left = count;
        for (int copy = 1; left > 0; copy++)
        {
            bool gave = false;
            foreach (string id in order)
            {
                if (left == 0) break;
                if (deck.Count(c => c == id) < copy) continue;
                golden[id] = copy;
                left--;
                gave = true;
            }
            if (!gave) break;
        }
        return golden.Count == 0 ? null : golden;
    }

    // The deck the boss fights with: the round's number of cards (remix 8.90, "bossDeckSize"), or as many as the player's run deck when
    // it holds more (remix 8.92); as many as the player's alone with "bossDeckMatch" (remix.8.3). Never more than its own. Its core cards first, then its affixed ones, then the rest drawn from
    // the run's seed (no step of the run's sequence, so the bosses and offers stay the same), each from the cost tier the smaller
    // deck is shortest of, so it keeps the whole deck's curve (remix 8.90; before, the rest was any card). Null without an option
    // or when the whole deck fits: its own deck.
    private const long BossDeckDraw = 0x42444543;

    // keep (remix 8.19): copies kept right after its core, its board clears ("bossPower" comeback).
    public IReadOnlyList<string> BossDeck(RunState state, RunBoss boss, IReadOnlyList<string> core,
        IReadOnlyDictionary<string, List<string>> affixes, IReadOnlyList<string> keep = null)
    {
        var sizes = Definition.Remix.BossDeckSize;
        if (!Definition.Remix.BossDeckMatch && sizes.Count == 0 || boss == null || boss.Deck.Count == 0) return null;
        int round = Math.Max(1, state.Round);
        if (round > sizes.Count && sizes.Count > 0) return null;
        int size = Math.Max(sizes.Count > 0 ? sizes[round - 1] : 1, state.Deck.Count);
        if (boss.Deck.Count <= size) return null;
        var random = new Random(StableSeed.Derive(state.Seed, BossDeckDraw, RunRemixOptions.Hash(boss.Id) + state.Round));
        var rest = boss.Deck.ToList();
        var kept = new List<string>();
        void Keep(Func<string, bool> wanted)
        {
            for (int i = 0; i < rest.Count && kept.Count < size;)
                if (wanted(rest[i])) { kept.Add(rest[i]); rest.RemoveAt(i); }
                else i++;
        }
        if (core != null) Keep(core.Contains);
        foreach (string id in keep ?? new string[0])
            if (kept.Count < size && rest.Remove(id)) kept.Add(id);
        if (affixes != null) Keep(affixes.ContainsKey);
        for (int i = rest.Count - 1; i > 0; i--) { int j = random.Next(i + 1); string s = rest[i]; rest[i] = rest[j]; rest[j] = s; }
        var missing = BossDeckCurve(boss.Deck, size);
        foreach (string card in kept) missing[BossCostTier(card)]--;
        while (kept.Count < size)
        {
            int next = rest.Select((card, index) => index).OrderByDescending(index => missing[BossCostTier(rest[index])])
                .ThenBy(index => BossCostTier(rest[index])).ThenBy(index => index).First();
            missing[BossCostTier(rest[next])]--;
            kept.Add(rest[next]);
            rest.RemoveAt(next);
        }
        return kept;
    }

    // remix 8.90: a boss card's place in the curve, by its printed cost: 0 is 3 or less, 1 is 4 and 5, 2 is 6 or more (the tiers
    // the curve fix counts, RunBossPower).
    internal int BossCostTier(string card) => Admission.AffixCards?.CostOf(card) is int cost ? cost <= 3 ? 0 : cost <= 5 ? 1 : 2 : 0;

    // The cards of each tier a deck of `size` has to hold to keep this deck's curve: its share, rounded down, the cards left over to
    // the largest remainders (the cheaper tier first).
    internal int[] BossDeckCurve(IReadOnlyList<string> deck, int size)
    {
        var counts = new int[3];
        foreach (string card in deck) counts[BossCostTier(card)]++;
        size = Math.Min(size, deck.Count);
        var curve = counts.Select(n => n * size / deck.Count).ToArray();
        foreach (int tier in Enumerable.Range(0, 3).OrderByDescending(t => counts[t] * size % deck.Count).ThenBy(t => t).Take(size - curve.Sum()).ToList()) curve[tier]++;
        return curve;
    }

    // deckAdditions: cards the fight added to the run deck ("Add it to your Dungeon Deck"), kept only with a win. growth: what
    // the player's persistent affixes grew in the fight (card id -> affix -> count; remix.8), kept only with a win.
    // passiveRemovals: passive treasures consumed during the fight (kept removed only with a win).
    public void ResolveFight(RunState state, RunFightResult result, IReadOnlyList<string> deckAdditions = null,
        IReadOnlyDictionary<string, IReadOnlyDictionary<string, int>> growth = null, IReadOnlyList<string> passiveRemovals = null)
    {
        RequireBetweenFights(state);
        if (state.Offer != null) throw new InvalidOperationException("No fight is pending while a reward is offered.");
        switch (result)
        {
            case RunFightResult.Interrupted:
                // remix 8.37: on the map (layout 3) the row is given back (ReopenMapRow).
                ReopenMapRow(state);
                return;
            case RunFightResult.Tied:
                // A tie is fought again against another boss of the same round, when there is one. On the map (layout 3) the row is
                // given back: any of its round fights, the same one too (remix 8.37, ReopenMapRow).
                if (state.Remix.MapFightNode != 0) { ReopenMapRow(state); return; }
                state.NextBoss = PickBoss(state);
                state.BossesFought.Add(state.NextBoss);
                return;
            case RunFightResult.Lost:
                state.Status = RunStatus.Lost;
                state.LostTo = state.NextBoss;
                state.NextBoss = null;
                // remix 8.25: the first defeat of the run may be revived, except one in an optional fight.
                if (ReviveEnabled && !state.Remix.ReviveUsed && MapFoughtNode(state)?.Kind != RunMapKind.Optional) state.Remix.RevivePending = true;
                return;
            case RunFightResult.Won:
                RunMapNode node = state.Remix.Map && state.Remix.MapVersion >= 3 ? MapFoughtNode(state) ?? throw new InvalidOperationException("Pick a fight on the map before its result.") : null;
                // remix 8.19: a won fight uses up one of the blessing's fights.
                SpendBlessing(state);
                if (passiveRemovals != null)
                    foreach (string id in passiveRemovals)
                        state.Passives.Remove(id);
                if (node?.Kind == RunMapKind.Optional)
                {
                    WinOptionalFight(state, node, deckAdditions, growth);
                    return;
                }
                string defeatedId = state.NextBoss;
                state.BossesDefeated++;
                state.Defeated.Add(defeatedId);
                AddFromFight(state, deckAdditions);
                state.Remix.Grow(growth);
                Merge(state);
                bool gift = ChallengeMet(state);
                RunBoss defeated = Definition.Boss(defeatedId);
                if (defeated?.TreasureDrop != null && !state.UnlockedTreasures.Contains(defeated.TreasureDrop))
                    state.UnlockedTreasures.Add(defeated.TreasureDrop);
                state.NextBoss = null;
                state.Remix.MapFightNode = 0;
                if (node?.Kind == RunMapKind.Elite) state.Remix.EliteWins++;
                if (state.BossesDefeated == Definition.Rounds.Count)
                {
                    state.Status = RunStatus.Won;
                    return;
                }
                // remix 8.5: the win pays the run's gold (more when it meets the challenge); the run keeps it, the profile never.
                if (Definition.Remix.Shop != null)
                    state.Remix.Earn(RunCurrency.Gold, FightGold(state, node) + (gift ? Definition.Remix.Shop.Challenge : 0));
                // The next boss is chosen with the win, so the client has it while the rewards are chosen and reveals it after.
                state.NextBoss = state.Remix.MapVersion >= 3 ? MapDefaultBoss(state) : PickBoss(state);
                state.BossesFought.Add(state.NextBoss);
                state.PendingRewards = Definition.Round(state.BossesDefeated).Rewards.ToList();
                // remix 8.9: on the map the shop, the lab and the event are visits to choose there, not offered here.
                if (state.Remix.Map) state.PendingRewards.RemoveAll(k => k == RunRewardKind.Shop || k == RunRewardKind.Lab);
                // remix 8.7: sometimes an event, before the shop and the lab.
                else RollEvent(state);
                // An elite (layout 3) pays its round's other rewards and its gold with exactly one passive and one active treasure,
                // whatever treasures the round itself offers (13/12, by the user's rule: two passives and an active were too many).
                if (node?.Kind == RunMapKind.Elite && Definition.Remix.Map.EliteRelic) EliteTreasures(state.PendingRewards);
                // An enhanced boss (layout 6) pays a boss relic pick.
                if (node?.Kind == RunMapKind.Enhanced && Definition.Remix.Map.EnhancedRelic) EnhancedRelic(state.PendingRewards, Definition.Remix.Map.EnhancedRelicExtra);
                // A challenge met: its gift comes first. Without the shop (whose gold is the challenge's extra), a relic offer follows
                // it ("challenges.relic").
                if (gift)
                {
                    if (Definition.Remix.Shop == null && Definition.Remix.Challenges.Relic) state.PendingRewards.Insert(0, RunRewardKind.PassiveTreasure);
                    state.PendingRewards.Insert(0, RunRewardKind.LegendaryGift);
                }
                Advance(state);
                return;
            default:
                throw new ArgumentOutOfRangeException(nameof(result));
        }
    }

    // The optional fight of a choice row (layout 3) won: it is no round (the boss count and the round's rewards stay), it pays a share of
    // the round's gold and the map rules' rewards (a loot pick), and the next row opens. Its boss is not in Defeated (that list is the rounds').
    private void WinOptionalFight(RunState state, RunMapNode node, IReadOnlyList<string> deckAdditions, IReadOnlyDictionary<string, IReadOnlyDictionary<string, int>> growth)
    {
        AddFromFight(state, deckAdditions);
        state.Remix.Grow(growth);
        Merge(state);
        state.Remix.OptionalWins++;
        state.Remix.MapFightNode = 0;
        if (Definition.Remix.Shop != null) state.Remix.Earn(RunCurrency.Gold, FightGold(state, node));
        state.NextBoss = MapDefaultBoss(state);
        state.BossesFought.Add(state.NextBoss);
        state.PendingRewards = Definition.Remix.Map.OptionalRewards.ToList();
        Advance(state);
    }

    // The cards a won fight added to the run deck ("Add it to your Dungeon Deck"): each one the run can play, and (remix 8.32)
    // never a second copy of a legendary while the run makes no golden cards (MayAddCopy). The card says "add it": it alone, a copy of a
    // minion in play, so a Fabled one brings no companions (AddCard).
    private void AddFromFight(RunState state, IReadOnlyList<string> deckAdditions)
    {
        if (deckAdditions == null) return;
        foreach (string id in deckAdditions)
        {
            if (!Admission.CanPlay(id)) report?.Invoke("Run deck addition refused: " + id);
            else if (!MayAddCopy(state, id)) report?.Invoke("Run deck addition refused, a legendary the deck holds: " + id);
            else RunCopies.Add(state, id);
        }
    }

    // A card the player gets joins the deck, with the cards that come with it (Fabled). A player's report (22/12): Timethief Rafaam came
    // alone, and wins only once the other nine were played. Each companion is a plain card of the deck from there on: it stays when the
    // Fabled card leaves. A copy of a card (a duplicate, the copy an affix buys, a fight's) brings none, and a companion the deck holds
    // does not come twice.
    private int AddCard(RunState state, string card, IEnumerable<string> affixes = null, bool golden = false)
    {
        int index = RunCopies.Add(state, card, affixes, golden);
        foreach (string companion in (Admission.AffixCards as IRunCardCompanions)?.CompanionsOf(card) ?? Array.Empty<string>())
            if (!Admission.CanPlay(companion)) report?.Invoke("Run deck companion refused: " + companion + " of " + card);
            else if (!state.Deck.Contains(companion)) RunCopies.Add(state, companion);
        return index;
    }

    // index is 0-based (the client's PLAYER_CHOSEN_* values are 1-based; the save-data bridge converts).
    public void Choose(RunState state, int index)
    {
        RequireBetweenFights(state);
        // remix 8.5: a choice in the shop is a purchase; the shop stays open.
        if (state.Offer?.Kind == RunRewardKind.Shop) { Buy(state, index); return; }
        RunOffer offer = state.Offer ?? throw new InvalidOperationException("No reward is offered.");
        if (index < 0 || index >= offer.Options.Count) throw new ArgumentOutOfRangeException(nameof(index));
        RunOption option = offer.Options[index];
        // remix 8.53: the cards passed over stay away for a while (RunOfferRules).
        NoteQuest(state, index);
        NoteEcho(state, index);
        NoteIgnored(state, index);
        if (offer.Kind == RunRewardKind.PassiveTreasure || offer.Kind == RunRewardKind.BossRelic) NoteRelics(state, offer, option);
        // A hero power joins no deck: the run plays it in place of the hero's own (the class's basic one keeps the hero's).
        // While HeroPowerChoiceOff (a run saved on its opening pick) the choice keeps the hero's own.
        if (offer.Kind == RunRewardKind.HeroPower)
            state.Remix.HeroPower = HeroPowerChoice == null || HeroPowerChoice.IsBasic(state.Class, option.Cards[0]) ? null : option.Cards[0];
        // remix 9.3: the training's power, whether or not the choice at the start is on (ServedHeroPower).
        else if (offer.Kind == RunRewardKind.Training) state.Remix.HeroPower = option.Cards[0];
        // A challenge joins no deck: the run keeps its id (remix.8). A gift's card is in the deck already: it takes the affix only.
        else if (offer.Kind == RunRewardKind.Challenge) state.Remix.Challenge = Definition.Remix.Challenges?.ByCard(option.Cards[0])?.Id;
        // An anomaly joins no deck: the run plays it in every fight (remix.8.3).
        else if (offer.Kind == RunRewardKind.Anomaly) { state.Remix.AnomalyChosen = true; state.Remix.Anomaly = option.Cards[0]; }
        else if (offer.Kind == RunRewardKind.LegendaryGift) { }
        else if (offer.Kind == RunRewardKind.PassiveTreasure || offer.Kind == RunRewardKind.BossRelic) state.Passives.AddRange(option.Cards);
        // One copy of the chosen card leaves the deck: a plain copy first (RunCopies.Remove).
        else if (offer.Kind == RunRewardKind.CardRemove) RunCopies.Remove(state, option.Cards[0]);
        // remix 8.15: each card joins as a new copy with the affix it rolled (that copy only).
        // remix 8.32: never a second copy of a legendary while the run makes no golden cards (MayAddCopy; the offers never show
        // one, so only an offer saved before can).
        else
            for (int i = 0; i < option.Cards.Count; i++)
            {
                if (!MayAddCopy(state, option.Cards[i])) { report?.Invoke("Run offer card refused, a legendary the deck holds: " + option.Cards[i]); continue; }
                AddCard(state, option.Cards[i], NewCopyAffixes(state, option.Cards[i], option.Affixes != null && i < option.Affixes.Count ? option.Affixes[i] : null));
                NoteOtherClass(state, offer.Kind, option.Cards[i]);
            }
        // Upstream: a loot bundle's bucket is remembered (RunState.ChosenBuckets) to weight later bundle offers.
        if (offer.Kind == RunRewardKind.Loot)
        {
            string bucketId = option.BucketId;
            if (bucketId == null)
            {
                // Pending offers from older saves have the title, but no bucket ID.
                var matches = Definition.Buckets.Where(b => b.Class == state.Class && b.Title == option.Title).Take(2).ToList();
                if (matches.Count == 1) bucketId = matches[0].Id;
            }
            if (bucketId != null && !state.ChosenBuckets.Contains(bucketId)) state.ChosenBuckets.Add(bucketId);
        }
        // A gift's affix goes to one copy of the deck card (RunCopies.Pick: a plain copy first).
        if (offer.Kind == RunRewardKind.LegendaryGift && option.Affixes != null && option.Affixes.Count > 0 && option.Affixes[0] != null)
            GiveAffix(state, option.Cards[0], -1, option.Affixes[0]);
        Merge(state);
        state.Offer = null;
        Advance(state);
    }

    // Whether the win just recorded meets the run's accepted challenge (remix.8): checked once per win, met once per run.
    private bool ChallengeMet(RunState state)
    {
        RunChallenge challenge = Definition.Remix.Challenges?.ById(state.Remix.Challenge);
        if (challenge == null || state.Remix.ChallengeDone || !challenge.Checks(state.BossesDefeated)
            || !challenge.Met(state, AffixRules, Admission.AffixCards)) return false;
        state.Remix.ChallengeDone = true;
        return true;
    }

    // Triple merge (remix.8, "tripleMerge"): three copies of a card that are not golden (never a treasure) become one golden
    // copy holding the sum of their affixes, each in its "+" version (RunCopies.Merge, RunCopies.GoldenAffixes). remix 8.15: minions,
    // spells and weapons (the user: "los hechizos dorados también entran"). The copies always follow the deck (RunCopies.Sync).
    private void Merge(RunState state)
    {
        RunCopies.Sync(state);
        if (!Definition.Remix.TripleMerge) return;
        IRunAffixCards cards = Admission.AffixCards;
        if (cards == null) return;
        RunCopies.Merge(state, Mergeable, (id, held, affix) => cards.CanTake(id, held, affix), MergeCopies(state),
            (id, held, taken) => MergeTopUp(state, cards, id, held, taken));
    }

    // remix 8.25: one fresh affix for a golden copy that merged from fewer than 3 copies (RunCopies.Merge), or null.
    private string MergeTopUp(RunState state, IRunAffixCards cards, string id, IReadOnlyCollection<string> held, IReadOnlyCollection<string> taken)
    {
        RunAffixRules rules = AffixRules;
        if (rules == null) return null;
        return rules.Roll(cards, id, held, state.Deck, Draw(state, AffixDraw), Math.Max(1, state.BossesDefeated), force: true, taken: taken);
    }

    // The cards a triple merge takes: minions, spells and weapons, never a treasure. False when the run does not merge, nor
    // (remix 8.32) while it makes no golden cards (GoldenCardsOff).
    private bool Mergeable(string card) => Definition.Remix.TripleMerge && !GoldenCardsOff && Admission.AffixCards is IRunAffixCards cards
        && RunAffixRules.Types.Contains(cards.TypeOf(card)) && !Definition.ActiveTreasures.Contains(card) && !(Definition.Remix.Places.Market != null && IsCurse(card));

    // How many copies merge.
    private int MergeCopies(RunState state) => 3;

    // remix 8.16: the copy mark of the offer's option (RunCopyMarks): Second, Third or Triple when choosing it brings another
    // copy of a card the deck holds; null for none, an option that brings no copy, or no offer. remix 8.35: none while
    // GoldenCardsOff (the user, 13/12: with no golden cards the green copy glow has no meaning).
    public string CopyMark(RunState state, int option)
    {
        if (GoldenCardsOff) return null;
        RunOffer offer = state?.Offer;
        if (offer == null || option < 0 || option >= offer.Options.Count || offer.Options[option].Cards.Count == 0) return null;
        RunShopEntry entry = null;
        if (offer.Kind == RunRewardKind.Shop || offer.Kind == RunRewardKind.Lab || offer.Kind == RunRewardKind.Event)
        {
            List<RunShopEntry> page = ShopPage(state);
            entry = option < page.Count ? page[option] : null;
        }
        if (!RunCopyMarks.AddsCopy(offer.Kind, entry)) return null;
        string card = entry?.Card ?? offer.Options[option].Cards[0];
        List<RunCopy> copies = RunCopies.Of(state, card);
        return RunCopyMarks.Of(copies.Count, copies.Count(c => !c.Golden), entry?.Item?.Golden == true, Mergeable(card), MergeCopies(state));
    }

    // remix 8.15: the affixes a new copy of the card starts with, from an offer's slot (one affix, or a shop card's packed "a|b|c"):
    // each one the new copy may still take (RunAffixRules.Allowed on the ones before it) and no copy of the card holds
    // (RunCopies.Taken: two copies never share an affix).
    private List<string> NewCopyAffixes(RunState state, string card, string packed)
    {
        var kept = new List<string>();
        RunAffixRules rules = AffixRules;
        IRunAffixCards cards = Admission.AffixCards;
        if (rules == null || cards == null) return kept;
        var taken = RunCopies.Taken(state, card);
        foreach (string affix in RunShopPages.Unpack(packed))
            if (rules.Allowed(cards, card, kept, affix, taken)) { kept.Add(affix); taken.Add(affix); }
        return kept;
    }

    // The affixes out of the card's pool for a slot of an offer (remix 8.15, RunCopies.Taken): what its copies hold, and what
    // the option's other slots of the same card bring (a bundle may show a card twice; both join as copies).
    private static HashSet<string> SlotTaken(RunState state, RunOption option, int slot)
    {
        string card = option.Cards[slot];
        var taken = RunCopies.Taken(state, card);
        for (int i = 0; i < option.Cards.Count; i++)
            if (i != slot && option.Cards[i] == card && option.Affixes != null && i < option.Affixes.Count)
                taken.UnionWith(RunShopPages.Unpack(option.Affixes[i]));
        return taken;
    }

    // remix 8.15: an affix joins ONE copy of a deck card: `copy` (the one the player picked), or -1 for the one RunCopies.Pick
    // gives (a plain copy first). Whether it joined (the copy may no longer take it).
    public bool GiveAffix(RunState state, string card, int copy, string affix)
    {
        RunAffixRules rules = AffixRules;
        IRunAffixCards cards = Admission.AffixCards;
        if (rules == null || cards == null || affix == null) return false;
        var taken = RunCopies.Taken(state, card);
        Func<IReadOnlyCollection<string>, bool> allowed = held => rules.Allowed(cards, card, held, affix, taken);
        if (copy < 0) copy = RunCopies.Pick(state, card, allowed);
        return copy >= 0 && RunCopies.Give(state, card, copy, affix, allowed);
    }

    // The affixes copy `copy` of a deck card holds (-1: the copy RunCopies.Pick gives), for the rolls that look at what a card
    // already has.
    private IReadOnlyCollection<string> CopyHeld(RunState state, string card, int copy = -1) => RunCopies.AffixesOf(state, card, copy).ToList();

    // Declines the current offer, whatever its kind: nothing joins or leaves the run, and the run moves on to the next reward
    // or the next fight exactly as Choose does.
    public void Skip(RunState state)
    {
        RequireBetweenFights(state);
        if (!CanSkip(state)) throw new InvalidOperationException(state.Offer == null ? "No reward is offered." : "The starting draft cannot be skipped.");
        // Declining the anomaly choice is a choice too: the run plays with none.
        if (state.Offer.Kind == RunRewardKind.Anomaly) { state.Remix.AnomalyChosen = true; state.Remix.Anomaly = null; }
        // Leaving the shop drops the visit's stock.
        if (state.Offer.Kind == RunRewardKind.Shop) { LeaveEvent(state); CloseShop(state); }
        NoteQuest(state);
        NoteEcho(state);
        NoteIgnored(state);
        state.Offer = null;
        Advance(state);
    }

    // Whether the current offer can be declined: any offer but a starting-draft pick (the deck must reach its size).
    public bool CanSkip(RunState state) => state?.Offer != null && state.Offer.Kind != RunRewardKind.Draft;

    // Rerolls the current offer may still take: its own (RunDefinition.RerollsPerOffer, spent first) plus the run's pool
    // (RunDefinition.RerollsPerRun, shared by every offer of the run, plus RerollsPerWin for each boss beaten).
    // remix 8.7: an event takes no reroll.
    // remix 8.19: nor do the camp and the places (their stock, and a bet's outcome, are drawn once).
    // remix 8.54: nor does a shop or lab visit take the run's: it has exactly one free reroll of its own (RerollsPerVisit).
    // remix 8.56: and so has the library.
    // remix 9.3: nor does the training, whose three powers are always the same.
    public int RerollsLeft(RunState state) => EventOpen(state) || state?.Offer?.Kind == RunRewardKind.Training ? 0
        : OnVisit(state) ? (VisitRerolls(state) ? Math.Max(0, RerollsPerVisit - state.Offer.Rerolls) : 0)
        : OfferRerollsLeft(state) + PoolRerollsLeft(state);

    // Whether an offer of this kind takes rerolls in this run, used up or not: its button stays, grey, when none is left (a visit
    // draws its own).
    public bool OfferTakesRerolls(RunState state) => state?.Offer != null && !EventOpen(state) && !OnVisit(state) && state.Offer.Kind != RunRewardKind.Training
        && (Definition.RerollsPerOffer > 0 || Definition.RerollsPerRun > 0 || Definition.RerollsPerWin > 0);

    // remix 8.54 (the user: "UN reroll gratis por visita a la tienda; después queda gris como usado"; the lab too). Until then the
    // run's pool ("rerolls", and one more per win) paid the shop's, so it rerolled again and again.
    public const int RerollsPerVisit = 1;

    private static bool OnVisit(RunState state) => state?.Offer?.Kind == RunRewardKind.Shop && state.Remix.Shop != null;

    // Whether the tab on screen has a stock to draw again: the shop's tabs, the lab's craft page and the library's (their rarity's
    // cards). Disenchanting and duplicating list the deck. The user (23/12): a tab that deals a few of the deck's cards (VisitDeals: the
    // smithy's jobs and Duplicate, in Balance) has the visit's reroll too, while the deck has others for it.
    public bool VisitRerolls(RunState state) => OnVisit(state) && !EventOpen(state) && (VisitDeals(state.Remix.Shop.Tab) ? DealsOthers(state, state.Remix.Shop.Tab)
        : (!PlaceOpen(state) || state.Remix.Shop.Tab == RunShopTab.Library && ShopPage(state).Count > 0)
            && state.Remix.Shop.Tab != RunShopTab.Disenchant && state.Remix.Shop.Tab != RunShopTab.Duplicate);

    private int OfferRerollsLeft(RunState state) => state?.Offer == null ? 0 : Math.Max(0, Definition.RerollsPerOffer - state.Offer.Rerolls);

    private int PoolRerolls(RunState state) => Definition.RerollsPerRun + Definition.RerollsPerWin * state.BossesDefeated;

    private int PoolRerollsLeft(RunState state) => Math.Max(0, PoolRerolls(state) - (state.Rerolls - state.OfferRerolls));

    // Draws the current offer again: same kind, same rules, a fresh draw (it may repeat an option). Uses the offer's own
    // reroll while it has one, else one of the run's.
    public void Reroll(RunState state)
    {
        RequireBetweenFights(state);
        RunOffer offer = state.Offer ?? throw new InvalidOperationException("No reward is offered.");
        if (RerollsLeft(state) == 0)
            throw new InvalidOperationException(OnVisit(state) ? "No reroll left on this visit (" + RerollsPerVisit + " per visit)."
                : "No reroll left (" + Definition.RerollsPerOffer + " per offer, " + PoolRerolls(state) + " for the run so far).");
        bool own = OnVisit(state) || OfferRerollsLeft(state) > 0;
        // The current options are still eligible, so the fresh draw has options too.
        // remix 8.53: a reroll passes over all of its cards (RunOfferRules); they come back if nothing else is left (OfferPool).
        // remix 8.63 (the user: Thrall, two more Evolve cards and three rerolls, and no Evolve came any more): it passes over the
        // cards, not their archetype. Whoever rerolls is looking for a better one of it, so only a skip or another pick counts.
        state.Remix.EchoShown = false;
        NoteQuest(state);
        NoteIgnored(state);
        rerolling = offer.Rerolls + 1;
        try { state.Offer = !OnVisit(state) ? BuildOffer(state, offer.Kind) : VisitDeals(state.Remix.Shop.Tab) ? RerollDealt(state)
            : state.Remix.Shop.Tab == RunShopTab.Craft || state.Remix.Shop.Tab == RunShopTab.Library ? RerollStock(state) : BuildOffer(state, offer.Kind); }
        finally { rerolling = 0; }
        TickIgnored(state, state.Offer);
        state.Offer.Rerolls = offer.Rerolls + 1;
        state.Rerolls++;
        if (own) state.OfferRerolls++;
    }

    public void Retire(RunState state)
    {
        RequireBetweenFights(state);
        state.Status = RunStatus.Retired;
        state.Offer = null;
        state.PendingRewards.Clear();
        state.NextBoss = null;
    }

    public void MarkRunEndSeen(RunState state)
    {
        if (state.Status == RunStatus.Active) throw new InvalidOperationException("The run has not ended.");
        // remix 8.25: a lost run with its revive on offer is not over: Decline first.
        if (state.Remix.RevivePending) return;
        state.RunEndSeen = true;
    }

    private void RequireBetweenFights(RunState state)
    {
        if (state == null) throw new ArgumentNullException(nameof(state));
        if (state.Definition != Definition.Id || state.DefinitionVersion != Definition.Version)
            throw new InvalidOperationException("Run " + state.Definition + " v" + state.DefinitionVersion + " is not " + Definition.Id + " v" + Definition.Version);
        if (state.Status != RunStatus.Active) throw new InvalidOperationException("The run is over (" + state.Status + ").");
    }

    // Offers the next pending reward that has options; when none is left and no boss is chosen yet, picks the next boss.
    private void Advance(RunState state)
    {
        while (state.PendingRewards.Count > 0)
        {
            RunRewardKind kind = state.PendingRewards[0];
            state.PendingRewards.RemoveAt(0);
            // A reward the Ascension level drops is still drawn, then thrown away, so the run draws the same at every level.
            bool dropped = Modifiers(state).DropRewards.Any(d => d.Key == state.BossesDefeated && d.Value == kind);
            RunOffer offer = BuildOffer(state, kind, dropped);
            if (dropped || offer.Options.Count == 0) continue;
            TickIgnored(state, offer);
            state.Offer = offer;
            return;
        }
        if (state.NextBoss != null) return;
        state.NextBoss = PickBoss(state);
        state.BossesFought.Add(state.NextBoss);
    }

    private RunOffer BuildOffer(RunState state, RunRewardKind kind, bool dropped = false)
    {
        RunOffer offer = BuildOptions(state, kind);
        // An Ascension level may show fewer options: drawn as always, then cut, so the draws stay the same.
        RunAscensionModifiers modifiers = Modifiers(state);
        int shown = kind == RunRewardKind.Loot || kind == RunRewardKind.LootPick ? modifiers.LootOptions
            : kind == RunRewardKind.PassiveTreasure || kind == RunRewardKind.ActiveTreasure || kind == RunRewardKind.BossRelic ? modifiers.TreasureOptions
            // remix UI v2: a shop page is as long as its tab says (RunShopPages.Size: six cards on the counter).
            : kind == RunRewardKind.Shop || kind == RunRewardKind.Smithy || kind == RunRewardKind.Camp ? offer.Options.Count : RunAdmission.OfferSize;
        if (offer.Options.Count > shown) offer.Options.RemoveRange(shown, offer.Options.Count - shown);
        RollAffixes(state, offer, pity: !dropped);
        return offer;
    }

    // Each card of a Loot, LootPick, CardPick or ActiveTreasure offer may roll one affix (one draw for the whole offer), when
    // the definition has affixes and admission was given the card answers. The round is the boss just beaten (the rewards'
    // round); a starting draft (Draft) rolls only when the affixes say "draft", at round 1. Passive treasures, removals and
    // the opening's hero powers and challenges never roll.
    private void RollAffixes(RunState state, RunOffer offer, bool pity = true)
    {
        RunAffixRules rules = AffixRules;
        IRunAffixCards cards = Admission.AffixCards;
        if (rules == null || cards == null || offer.Options.Count == 0) return;
        if (!Rolls(offer.Kind, rules)) return;
        Random random = Draw(state, AffixDraw);
        int round = Math.Max(1, state.BossesDefeated);
        foreach (RunOption option in offer.Options)
        {
            // remix 8.15: each card joins as a new copy, so it rolls on top of nothing (the deck's copies keep their own), and
            // never an affix a copy of the card holds or another slot of the option brings (SlotTaken).
            option.Affixes = option.Cards.Select(card => (string)null).ToList();
            for (int i = 0; i < option.Cards.Count; i++)
                option.Affixes[i] = rules.Roll(cards, option.Cards[i], null, state.Deck, random, round, taken: SlotTaken(state, option, i));
        }
        if (!pity) return;
        Pity(state, offer, rules, cards, random, round);
    }

    public static bool Rolls(RunRewardKind kind, RunAffixRules rules) => rules != null && (kind == RunRewardKind.Loot || kind == RunRewardKind.LootPick
        || kind == RunRewardKind.CardPick || kind == RunRewardKind.ActiveTreasure || kind == RunRewardKind.Draft && rules.Draft);

    // The pity rule ("pity": { "tier", "round" }): by its round, an offer shows an affix of its tier once per run. Rolled
    // after the offer's own affixes, so they stay the same; on the first card that can take one (a card without an affix
    // first). Never while no pool has the tier (remix.7: legendary folds into epic).
    private static void Pity(RunState state, RunOffer offer, RunAffixRules rules, IRunAffixCards cards, Random random, int round)
    {
        if (rules.PityTier == null || state.Remix.PityMet || !rules.Pools.Values.Any(t => t.ContainsKey(rules.PityTier))) return;
        if (round >= rules.PityRound ? Guarantee(state, offer, rules, cards, random, round, rules.PityTier) : Shows(offer, rules, cards, rules.PityTier))
            state.Remix.PityMet = true;
    }

    private static bool Shows(RunOffer offer, RunAffixRules rules, IRunAffixCards cards, string tier) =>
        offer.Options.Any(o => o.Cards.Where((c, i) => o.Affixes[i] != null && rules.TierOf(cards.TypeOf(c), o.Affixes[i]) == tier).Any());

    // Makes the offer show an affix of the tier, when none does: on the first card that can take one (a card without an affix
    // first). Whether the offer shows one now.
    private static bool Guarantee(RunState state, RunOffer offer, RunAffixRules rules, IRunAffixCards cards, Random random, int round, string tier)
    {
        if (Shows(offer, rules, cards, tier)) return true;
        var slots = offer.Options.SelectMany(o => o.Cards.Select((c, i) => new { Option = o, Index = i })).OrderBy(s => s.Option.Affixes[s.Index] == null ? 0 : 1).ToList();
        foreach (var slot in slots)
        {
            string card = slot.Option.Cards[slot.Index];
            string affix = rules.Roll(cards, card, null, state.Deck, random, round, tier, force: true, taken: SlotTaken(state, slot.Option, slot.Index));
            if (affix == null) continue;
            slot.Option.Affixes[slot.Index] = affix;
            return true;
        }
        return false;
    }

    // "classShare" (RunRemixOptions.ClassShare): whether a card is of the run's class, or null when the run has no share (or
    // admission has no card classes): then every draw is the plain one.
    private Func<string, bool> OfClass(RunState state) => Definition.Remix.ClassShare.HasValue ? ClassOf(state) : null;

    // Whether a card is of the run's class (classShare, classMix), or null when admission has no card classes.
    private Func<string, bool> ClassOf(RunState state)
    {
        if (!(Admission.AffixCards is IRunCardClasses classes)) return null;
        string cls = state.Class;
        var known = new Dictionary<string, bool>(StringComparer.Ordinal);
        return id =>
        {
            if (!known.TryGetValue(id, out bool own)) known[id] = own = classes.ClassOf(id) == cls;
            return own;
        };
    }

    private RunOffer BuildOptions(RunState state, RunRewardKind kind)
    {
        // remix 8.19: the map's places (the black market, the library, the tavern, the sanctuary), visits of the store.
        if (RunPlaceIds.Of(kind) != null) return OpenPlace(state, RunPlaceIds.Of(kind));
        if (kind == RunRewardKind.Shop || kind == RunRewardKind.Lab) return OpenShop(state, kind);
        if (kind == RunRewardKind.Event) return OpenEvent(state);
        if (kind == RunRewardKind.Smithy || kind == RunRewardKind.Camp) return OpenSmithyOrCamp(state, kind);
        var offer = new RunOffer { Kind = kind };
        if (kind == RunRewardKind.Anomaly)
        {
            // Three different anomalies the run may play (the hostile ones at a level with "hostileAnomaly"), each its own
            // option. Drawn from the anomaly choice's own seed, before the step draw below, so it takes no step of the run's
            // sequence and the bosses and offers stay the same; a reroll draws again (the current offer counts as one more).
            RunAnomalyOptions anomalies = Definition.Remix.Anomalies;
            if (anomalies != null)
            {
                int draw = state.Rerolls + (state.Offer?.Kind == RunRewardKind.Anomaly ? 1 : 0);
                foreach (string anomaly in Take(anomalies.Eligible(Modifiers(state).HostileAnomaly, Admission.CanPlay), RunAdmission.OfferSize,
                    anomalies.ChoiceRandom(state.Seed, draw)))
                    offer.Options.Add(new RunOption { Cards = { anomaly } });
            }
            return offer;
        }
        if (kind == RunRewardKind.Training)
        {
            // The class's three powers, as the definition lists them: nothing is drawn.
            foreach (string power in (Definition.Remix.Training?.Powers(state.Class) ?? new string[0]).Where(Admission.CanPlay))
                offer.Options.Add(new RunOption { Cards = { power } });
            return offer;
        }
        Random random = Draw(state, OfferDraw);
        bool cardOffer = kind == RunRewardKind.Loot || kind == RunRewardKind.LootPick || kind == RunRewardKind.CardPick || kind == RunRewardKind.Draft;
        // Card offers lean toward (remix 8.31) the deck's archetypes and key cards: a weighted draw in place
        // of the plain one, from the same seeded Random (RunEngineArchetypes.cs). The archetypes also steer the offer once drawn.
        RunDeckProfile profile = cardOffer ? OfferProfile(state) : null;
        Func<string, int> favor = cardOffer ? Leaning(profile) : null;
        // And split each card slot into class or neutral by the run's class share, from the same Random (Slot).
        Func<string, bool> ofClass = cardOffer ? OfClass(state) : null;
        double share = Definition.Remix.ClassShare ?? 0;
        // "classMix" (remix 8.17): each three cards of a card offer are exactly that many class and neutral ones (RunClassMix).
        RunClassMix mix = Definition.Remix.ClassMix;
        Func<string, bool> classOf = cardOffer && mix != null ? ClassOf(state) : null;
        if (classOf == null) mix = null;
        // remix 8.53, the offers' rules (RunEngineOfferRules.cs): one class slot less for a class short of the archetype, and
        // every neutral card of it, not only those of the class's buckets.
        mix = MixFor(state, profile, mix);
        List<string> open = cardOffer ? OpenNeutrals(state, profile) : new List<string>();
        // remix 8.39, "otherClasses": an offer's non-class card may be of another class (RunEngineOtherClasses.cs); a single pick
        // shows none the deck holds.
        bool pick = kind == RunRewardKind.CardPick || kind == RunRewardKind.Draft;
        OtherClassDraw others = cardOffer && (mix != null || ofClass != null)
            ? OfferOthers(state, profile, pick ? (Func<string, bool>)(id => !state.Deck.Contains(id)) : null) : null;
        Func<string, int> sideOf = Sides(classOf, others);
        if (kind == RunRewardKind.Loot)
        {
            // remix 8.32: a bucket that cannot fill a bundle without a second copy of a legendary is out (CanFillBundle).
            // remix 8.53: nor past the copy cap; the ignored cards are out of a bucket that can fill one without them.
            var shown = Visible(state, open, classOf);
            List<string> Seen(RunBucket bucket) => With(Admission.Pool(bucket), open).Where(shown.Contains).ToList();
            bool Ready(RunBucket bucket) => Seen(bucket) is List<string> seen && seen.Count >= RunAdmission.OfferSize && CanFillBundle(state, seen, RunAdmission.OfferSize);
            IReadOnlyList<string> BundlePool(RunBucket bucket)
            {
                IReadOnlyList<string> all = With(Admission.Pool(bucket), open);
                return OfferRules == null ? all : Ready(bucket) ? Seen(bucket) : all.Where(id => MayOffer(state, id)).ToList();
            }
            var buckets = Definition.Buckets.Where(b => b.Class == state.Class && Admission.Buckets.Contains(b.Id)
                && CanFillBundle(state, BundlePool(b), RunAdmission.OfferSize)).ToList();
            if (OfferRules != null && buckets.Count(Ready) >= RunAdmission.OfferSize) buckets = buckets.Where(Ready).ToList();
            foreach (RunBucket bucket in TakeBuckets(buckets, state, random, profile))
            {
                Random cards = Draw(state, BundleDraw);
                var option = new RunOption { BucketId = bucket.Id, Title = bucket.Title };
                IReadOnlyList<string> bundlePool = BundlePool(bucket);
                if (bucket.GuaranteedCard != null && !state.Deck.Contains(bucket.GuaranteedCard) && !Resting(state, bucket.GuaranteedCard))
                {
                    option.Cards.Add(bucket.GuaranteedCard);
                    bundlePool = bundlePool.Where(id => id != bucket.GuaranteedCard).ToList();
                }
                var fresh = bucket.ClassPool ? bundlePool.Where(id => !state.Deck.Contains(id)).ToList() : null;
                RunClassMix.Slots slots = mix?.Start(classOf, report, kind + " " + bucket.Id);
                // Upstream #372: a guaranteed card (C'Thun) already fills one of the three places.
                int remaining = RunAdmission.OfferSize - option.Cards.Count;
                if (fresh != null && fresh.Count >= remaining)
                    // A class-pool bundle: three different cards the deck does not hold.
                    option.Cards.AddRange(slots != null ? Mixed(fresh, remaining, cards, favor, slots, others)
                        : Slots(fresh, remaining, cards, favor, ofClass, share, others));
                else
                    // A bundle draws with replacement: the same card can appear more than once.
                    // remix 8.32: never a legendary the deck or the bundle holds while the run makes no golden cards (Addable).
                    for (int i = 0; i < remaining; i++)
                    {
                        IReadOnlyList<string> slotPool = OfferRules == null ? Addable(state, bundlePool, option.Cards)
                            : bundlePool.Where(id => MayOffer(state, id, option.Cards)).ToList();
                        option.Cards.Add(slots != null ? Mixed(slotPool, cards, favor, slots, others: others) : Slot(slotPool, cards, favor, ofClass, share, others));
                    }
                if (slots != null) RunClassMix.Order(option.Cards, card => card, classOf);
                offer.Options.Add(option);
            }
            SteerBundles(state, offer, profile, random, favor, sideOf, others, classOf, open, mix?.Class ?? 0);
            if (mix != null) foreach (RunOption option in offer.Options) RunClassMix.Order(option.Cards, card => card, classOf);
            return offer;
        }
        if (kind == RunRewardKind.LootPick)
        {
            // One card from each of three different buckets of the class (in a random order, so a bucket with nothing new to
            // show gives its turn to the next): drawn as a bundle draws, weights and all; a class-pool bucket shows a card the
            // deck does not hold while it has one. A card already in the deck can come back from the other buckets (affixes
            // stack on it, three copies merge). Three different cards per offer.
            var buckets = Definition.Buckets.Where(b => b.Class == state.Class && Admission.Buckets.Contains(b.Id)).ToList();
            // remix 8.31: the buckets of the deck's archetypes come first more often (TakeBuckets; the plain order without them).
            List<RunBucket> order = profile == null ? Take(buckets, buckets.Count, random) : TakeBuckets(buckets, state, random, profile, buckets.Count);
            RunClassMix.Slots slots = mix?.Start(classOf, report, kind.ToString());
            var visible = Visible(state, open, classOf);
            List<string> Candidates(RunBucket bucket)
            {
                var shown = offer.Options.Select(o => o.Cards[0]).ToList();
                var candidates = (OfferRules == null ? Addable(state, Admission.Pool(bucket)) : With(Admission.Pool(bucket), open).Where(visible.Contains))
                    .Where(id => !shown.Contains(id)).ToList();
                if (bucket.ClassPool && candidates.Any(id => !state.Deck.Contains(id))) candidates = candidates.Where(id => !state.Deck.Contains(id)).ToList();
                return candidates;
            }
            // With classMix, a bucket with no card of a side the offer still needs gives its turn to the next one, and gets
            // it back only if the buckets run out (the slot then takes the other side, reported). A bucket that holds both
            // sides gives the side the buckets after it could not cover.
            var passed = new List<RunBucket>();
            for (int b = 0; b < order.Count; b++)
            {
                RunBucket bucket = order[b];
                var candidates = Candidates(bucket);
                if (candidates.Count == 0) continue;
                if (slots != null && !slots.Fits(candidates)) { passed.Add(bucket); continue; }
                int from = b + 1;
                Func<bool, int> later = side => order.Skip(from).Count(o => Candidates(o).Any(id => classOf(id) == side));
                offer.Options.Add(new RunOption { Cards = { slots != null ? Mixed(candidates, random, favor, slots, later, others)
                    : Slot(candidates, random, favor, ofClass, share, others) } });
                if (offer.Options.Count == RunAdmission.OfferSize) break;
            }
            foreach (RunBucket bucket in passed)
            {
                if (offer.Options.Count == RunAdmission.OfferSize) break;
                var candidates = Candidates(bucket);
                if (candidates.Count > 0) offer.Options.Add(new RunOption { Cards = { Mixed(candidates, random, favor, slots, others: others) } });
            }
            // remix 8.53: the buckets left with nothing to show (the copy cap, the ignored cards) are made up from the rest.
            while (OfferRules != null && offer.Options.Count < RunAdmission.OfferSize)
            {
                var rest = visible.Where(id => offer.Options.All(o => o.Cards[0] != id)).OrderBy(id => id, StringComparer.Ordinal).ToList();
                if (rest.Count == 0) break;
                offer.Options.Add(new RunOption { Cards = { slots != null ? Mixed(rest, random, favor, slots, others: others) : Slot(rest, random, favor, ofClass, share, others) } });
            }
            SteerPicks(state, offer, profile, OfferPool(state, With(Admission.PickPool(state.Class), open), classOf), random, favor, sideOf, others, mix?.Class ?? 0);
            if (slots != null) RunClassMix.Order(offer.Options, option => option.Cards[0], classOf);
            return offer;
        }
        if (kind == RunRewardKind.CardPick || kind == RunRewardKind.Draft)
        {
            // Three different cards the deck does not hold yet, each its own option (the client's treasure screen).
            var picks = OfferPool(state, With(Admission.PickPool(state.Class), open).Where(id => !state.Deck.Contains(id)).ToList(), classOf);
            // remix 8.53: the draft's first offer, three real archetypes; the slots they leave empty are drawn as any offer's.
            if (OpeningOffer(state, kind))
            {
                var opening = OpeningCards(state, picks, random, classOf, mix);
                RunClassMix.Slots left = mix?.Start(classOf, report, kind.ToString());
                if (left != null) foreach (string card in opening) left.Took(card);
                while (opening.Count < RunAdmission.OfferSize)
                {
                    var rest = picks.Where(id => !opening.Contains(id)).ToList();
                    if (rest.Count == 0) break;
                    opening.Add(left != null ? Mixed(rest, random, favor, left) : Slot(rest, random, favor, ofClass, share));
                }
                foreach (string card in opening) offer.Options.Add(new RunOption { Cards = { card } });
                if (mix != null) RunClassMix.Order(offer.Options, option => option.Cards[0], classOf);
                return offer;
            }
            foreach (string card in mix != null ? Mixed(picks, RunAdmission.OfferSize, random, favor, mix.Start(classOf, report, kind.ToString()), others)
                : Slots(picks, RunAdmission.OfferSize, random, favor, ofClass, share, others))
                offer.Options.Add(new RunOption { Cards = { card } });
            SteerPicks(state, offer, profile, picks, random, favor, sideOf, others, mix?.Class ?? 0);
            if (mix != null) RunClassMix.Order(offer.Options, option => option.Cards[0], classOf);
            return offer;
        }
        if (kind == RunRewardKind.HeroPower)
        {
            // Three different hero powers of the class's pool (its basic one among them), each its own option.
            RunHeroPowerOptions powers = Definition.Remix.HeroPowers;
            if (powers != null)
                foreach (string power in Take(powers.Pool(state.Class, Admission.CanPlay), RunAdmission.OfferSize, random))
                    offer.Options.Add(new RunOption { Cards = { power } });
            return offer;
        }
        if (kind == RunRewardKind.Challenge)
        {
            // Up to "offer" different challenges the client can show, each its own option (its card).
            RunChallengeOptions challenges = Definition.Remix.Challenges;
            if (challenges != null)
                // remix 8.32: never one that asks for golden cards while the run makes none.
                foreach (RunChallenge challenge in Take(challenges.List.Where(c => Admission.CanShow(c.Card) && !(GoldenCardsOff && c.GoldenAtLeast.HasValue)).ToList(),
                    challenges.Offer, random))
                    offer.Options.Add(new RunOption { Cards = { challenge.Card } });
            return offer;
        }
        if (kind == RunRewardKind.LegendaryGift)
        {
            // Three different cards of the deck (never a treasure), each with an affix of the gift's tier it can take.
            RunAffixRules rules = AffixRules;
            IRunAffixCards cards = Admission.AffixCards;
            string tier = Definition.Remix.Challenges?.GiftTier;
            if (rules == null || cards == null || tier == null) return offer;
            int round = Math.Max(1, state.BossesDefeated);
            var ids = Admission.Removable(state.Deck);
            foreach (string card in Take(ids, ids.Count, random))
            {
                // remix 8.15: rolled for the copy it will go to (RunCopies.Pick).
                var held = CopyHeld(state, card);
                string affix = rules.Roll(cards, card, held, state.Deck, random, round, tier, force: true, taken: RunCopies.Taken(state, card));
                if (affix == null) continue;
                offer.Options.Add(new RunOption { Cards = { card }, Affixes = new List<string> { affix } });
                if (offer.Options.Count == RunAdmission.OfferSize) break;
            }
            return offer;
        }
        if (kind == RunRewardKind.CardRemove)
        {
            // Three different cards of the deck, each its own option (the client's treasure screen); none while one more
            // removal would take the deck below its start size.
            if (state.Deck.Count <= Admission.MinimumDeck(state.Class)) return offer;
            foreach (string card in Take(Admission.Removable(state.Deck), RunAdmission.OfferSize, random))
                offer.Options.Add(new RunOption { Cards = { card } });
            return offer;
        }
        if (kind == RunRewardKind.BossRelic)
        {
            // remix 8.19, an enhanced boss's pay: the bosses' own relics ("relics" of the admitted bosses, remix/bosses/relics.json),
            // each one the engine plays and the run does not hold; the beaten boss's own first, the rest drawn.
            // remix 8.53: with "enhancedRarity" it is what an elite paid, three of the player's passive treasures of that rarity.
            string rarity = Definition.Remix.Map.EnhancedRarity;
            if (rarity != null && Definition.Relics.HasRarity)
            {
                var held = PassivePool(state).ToList();
                foreach (string relic in LeanRelics(state, Definition.Relics.Draw(held, RunAdmission.OfferSize, Math.Max(1, state.BossesDefeated), random, rarity, RunAdmission.OfferSize), held, random, rarity))
                    offer.Options.Add(new RunOption { Cards = { relic } });
                return offer;
            }
            var relics = BossRelicPool(state);
            string beaten = state.Defeated.LastOrDefault();
            var own = beaten != null && Definition.Remix.BossRelics.TryGetValue(beaten, out var list) ? list.Where(relics.Contains).Take(1).ToList() : new List<string>();
            foreach (string relic in own.Concat(Take(relics.Where(r => !own.Contains(r)).ToList(), RunAdmission.OfferSize - own.Count, random)))
                offer.Options.Add(new RunOption { Cards = { relic } });
            return offer;
        }
        IEnumerable<string> pool = kind == RunRewardKind.PassiveTreasure
            ? PassivePool(state)
            : Definition.ActiveTreasuresFor(state.Class).Where(t => Admission.ActiveTreasures.Contains(t) && IsTreasureUnlocked(state, t) && !state.Deck.Contains(t));
        // remix 8.44: with rarities, each option's rarity is drawn by the odds of the round just won (RunRelicRules.Draw); the
        // passive offer an elite win pays has EliteSlots slots of the guaranteed rarity ("guaranteedRarityAfterElite"), its active
        // offer EliteActiveSlots (0 by the list: the plain odds).
        int eliteSlots = kind == RunRewardKind.PassiveTreasure ? Definition.Relics.EliteSlots : Definition.Relics.EliteActiveSlots;
        string guaranteed = eliteSlots > 0 && AfterEliteWin(state) ? Definition.Relics.EliteRarity : null;
        var drawn = Definition.Relics.HasRarity
            ? Definition.Relics.Draw(pool.ToList(), RunAdmission.OfferSize, Math.Max(1, state.BossesDefeated), random, guaranteed, eliteSlots)
            : Take(pool.ToList(), RunAdmission.OfferSize, random);
        if (kind == RunRewardKind.PassiveTreasure) drawn = LeanRelics(state, drawn, pool.ToList(), random, guaranteed);
        foreach (string treasure in drawn)
            offer.Options.Add(new RunOption { Cards = { treasure } });
        return offer;
    }

    // The passive treasures an offer may show the run.
    private IEnumerable<string> PassivePool(RunState state) =>
        Definition.PassiveTreasuresFor(state.Class).Where(t => Admission.PassiveTreasures.Contains(t) && IsTreasureUnlocked(state, t) && !IdleRelic(state, t)
            && (Definition.RepeatablePassives.Contains(t) || !state.Passives.Contains(t)));

    private bool IsTreasureUnlocked(RunState state, string id) =>
        !Definition.LockedTreasures.Contains(id) || state.UnlockedTreasures.Contains(id);

    // A boss of the current round whose family was not fought yet this run; if every family was, any boss of the round
    // but the one just faced (a tie in a round with one boss faces it again).
    private string PickBoss(RunState state, bool preview = false)
    {
        var round = Definition.Bosses.Where(b => b.Rounds.Contains(state.Round) && b.MatchesClass(state.Class) && Admission.Bosses.Contains(b.Id)).Select(b => b.Id).ToList();
        if (round.Count == 0 && AllowIncomplete)
            round = Definition.Bosses.Where(b => b.MatchesClass(state.Class)
                && (IsFullCatalogFinal(state) ? b.Rounds.Contains(state.Round) : Admission.Bosses.Contains(b.Id)))
                .Select(b => b.Id).ToList();
        // Never a boss the run's anomaly leaves no way to lose (AnomalyBossRules: No-Face against Terestian Illhoof).
        string anomaly = Anomaly(state);
        if (anomaly != null)
        {
            var beatable = round.Where(id => !SabberStoneCore.Actions.AnomalyBossRules.Unbeatable(anomaly, Definition.Boss(id).Hero,
                Definition.Boss(id).HeroPower)).ToList();
            if (beatable.Count > 0) round = beatable;
        }
        var foughtFamilies = new HashSet<string>(state.BossesFought.Select(id => Definition.Boss(id)?.Family ?? id), StringComparer.Ordinal);
        var fresh = round.Where(id => !foughtFamilies.Contains(Definition.Boss(id).Family)).ToList();
        var candidates = fresh.Count > 0 ? fresh : round.Where(id => id != state.NextBoss).ToList();
        if (candidates.Count == 0) candidates = round;
        if (candidates.Count == 0)
        {
            if (preview) return null;
            throw new InvalidOperationException(Definition.Id + ": round " + state.Round + " has no admitted boss.");
        }
        var random = Draw(state, BossDraw);
        // Equal weights keep the plain uniform draw (the same picks as before weights existed).
        var weights = candidates.Select(id => Definition.Boss(id).Weight).ToList();
        if (weights.Distinct().Count() == 1) return candidates[random.Next(candidates.Count)];
        int roll = random.Next(weights.Sum());
        for (int i = 0; i < candidates.Count; i++)
        {
            if (roll < weights[i]) return candidates[i];
            roll -= weights[i];
        }
        return candidates[candidates.Count - 1];
    }

    private bool IsFullCatalogFinal(RunState state) => Definition.RequiresFullAdmission && state.Round == Definition.Rounds.Count;

    private static Random Draw(RunState state, long purpose) => new Random(StableSeed.Derive(state.Seed, state.Step++, purpose));

    // Up to count distinct items in a random order (partial Fisher-Yates over a copy).
    private static List<T> Take<T>(List<T> items, int count, Random random)
    {
        var copy = items.ToList();
        int take = Math.Min(count, copy.Count);
        for (int i = 0; i < take; i++)
        {
            int j = i + random.Next(copy.Count - i);
            T swap = copy[i]; copy[i] = copy[j]; copy[j] = swap;
        }
        return copy.Take(take).ToList();
    }

    // Take with weights (the deck's archetypes): up to count distinct items, each drawn by weight among the ones left. Without
    // weights, or when every item weighs the same, the plain Take (the same draws as a run without them).
    private static List<string> Take(List<string> items, int count, Random random, Func<string, int> weight)
    {
        var weights = weight == null ? null : items.Select(weight).ToList();
        if (weights == null || weights.Distinct().Count() <= 1) return Take(items, count, random);
        var left = items.ToList();
        var taken = new List<string>();
        while (taken.Count < count && left.Count > 0)
        {
            int i = Weighted(weights, random);
            taken.Add(left[i]);
            left.RemoveAt(i);
            weights.RemoveAt(i);
        }
        return taken;
    }

    // One item (with replacement), by weight; without weights, or with equal ones, the plain uniform draw.
    private static string One(IReadOnlyList<string> items, Random random, Func<string, int> weight)
    {
        var weights = weight == null ? null : items.Select(weight).ToList();
        if (weights == null || weights.Distinct().Count() <= 1) return items[random.Next(items.Count)];
        return items[Weighted(weights, random)];
    }

    // One card slot of a card offer: with a class share (ofClass), class or neutral first (a class card with chance `share`, from
    // the same Random), then the usual draw (One) from that side; a side with no card gives its turn to the other. Without a
    // share, the plain One. remix 8.39: a neutral slot may take another class's card (others: "otherClasses").
    private static string Slot(IReadOnlyList<string> items, Random random, Func<string, int> weight, Func<string, bool> ofClass, double share,
        OtherClassDraw others = null)
    {
        if (ofClass == null) return One(items, random, weight);
        bool wantClass = random.NextDouble() < share;
        var side = items.Where(id => ofClass(id) == wantClass).ToList();
        if (!wantClass && others != null && others.Draw(side, random, weight) is string other) return other;
        return One(side.Count > 0 ? side : items, random, weight);
    }

    // Up to count distinct cards, slot by slot (Slot); without a share, the plain weighted Take.
    private static List<string> Slots(List<string> items, int count, Random random, Func<string, int> weight, Func<string, bool> ofClass, double share,
        OtherClassDraw others = null)
    {
        if (ofClass == null) return Take(items, count, random, weight);
        var left = items.ToList();
        var taken = new List<string>();
        while (taken.Count < count && left.Count > 0)
        {
            string card = Slot(left, random, weight, ofClass, share, others);
            taken.Add(card);
            left.Remove(card);
        }
        return taken;
    }

    // One card slot of a classMix offer: the side the slot may take (RunClassMix.Slots.Side), then the usual draw (One).
    // remix 8.39: the non-class slot may take another class's card (others: "otherClasses").
    private static string Mixed(IReadOnlyList<string> items, Random random, Func<string, int> weight, RunClassMix.Slots slots,
        Func<bool, int> later = null, OtherClassDraw others = null)
    {
        List<string> side = slots.Side(items, later);
        string card = (others != null && slots.NonClass(side) ? others.Draw(side, random, weight) : null) ?? One(side, random, weight);
        slots.Took(card);
        return card;
    }

    // Up to count distinct cards of a classMix offer, slot by slot.
    private static List<string> Mixed(List<string> items, int count, Random random, Func<string, int> weight, RunClassMix.Slots slots,
        OtherClassDraw others = null)
    {
        var left = items.ToList();
        var taken = new List<string>();
        while (taken.Count < count && left.Count > 0)
        {
            string card = Mixed(left, random, weight, slots, others: others);
            taken.Add(card);
            left.Remove(card);
        }
        return taken;
    }

    private static int Weighted(IReadOnlyList<int> weights, Random random)
    {
        int roll = random.Next(weights.Sum());
        for (int i = 0; i < weights.Count; i++)
        {
            if (roll < weights[i]) return i;
            roll -= weights[i];
        }
        return weights.Count - 1;
    }
}
