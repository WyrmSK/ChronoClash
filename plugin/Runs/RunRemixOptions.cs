using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;

// remix.8 options of a run definition (remix/DISENO.md, "Etapas"). Each one is off unless the definition has its block, so a
// definition without them (retail, remix.7) plays exactly as before. Pure model and rules, no engine types: the CI suite
// `runs` builds it. RunDefinition.Parse reads it from the root and the bosses' rows.
public sealed class RunRemixOptions
{
    // "tripleMerge": true: three plain copies of a minion in the run deck (never a treasure) merge into one golden copy.
    public bool TripleMerge;
    // "anomalies": one match rule for the whole run (or every N rounds), for the player and the boss.
    public RunAnomalyOptions Anomalies;
    // "heroPowers": the run starts with a choice of 1 of 3 hero powers of the class (or one at random).
    public RunHeroPowerOptions HeroPowers;
    // "training": the map's training row, with three special Hero Powers for each class (remix 9.3).
    public RunTrainingOptions Training;
    // "bossAffixes": the boss's deck cards roll affixes from the "affixes" block, by round.
    public RunBossAffixRules BossAffixes;
    // "ascension": the difficulty levels 1..N, each adding its modifier to the levels below it. Empty: no Ascension.
    public IReadOnlyList<RunAscensionLevel> Ascension = new RunAscensionLevel[0];
    // "bossRelics": { "rounds": [8], "count": 1 }: the rounds whose boss starts with its relics at Ascension 0, and how many.
    public IReadOnlyList<int> BossRelicRounds = new int[0];
    public int BossRelicCount = 1;
    // A boss's "relics" (its own first) and "core" (the cards of its deck that are its identity; epic and legendary boss
    // affixes go there). Boss id -> ids. Absent: none.
    public IReadOnlyDictionary<string, IReadOnlyList<string>> BossRelics = new Dictionary<string, IReadOnlyList<string>>();
    public IReadOnlyDictionary<string, IReadOnlyList<string>> BossCore = new Dictionary<string, IReadOnlyList<string>>();
    // "challenges": an optional challenge picked at the start of the run; met, it gives an affix gift (RunChallenges.cs).
    public RunChallengeOptions Challenges;
    // "classShare": 0.66 (remix.8.3): each card slot of a card offer (bundle, loot pick, card pick, draft) is a card of the
    // hero's class with this chance and a neutral one otherwise (RunEngine). Null: the plain draw, class and neutral alike.
    public double? ClassShare;
    // "classMix": { "class": 2, "neutral": 1 } (remix 8.17): every three-card offer shows exactly that many class and neutral
    // cards (RunClassMix.cs); it takes the place of classShare there. Null: the offers as before.
    public RunClassMix ClassMix;
    // "otherClasses": true (remix 8.39; the user: "le da un poco de sazón a las runs"): the card of a card offer that is not of the
    // hero's class (classMix's neutral slot, or a slot classShare drew neutral: the shop's cards too) is drawn first among neutral
    // and each other class of the run, all with the same chance, and then from that side by the deck's leaning (a card of another
    // class that fits the deck's archetype first). RunEngineOtherClasses.cs. False: that card is neutral, as before.
    public bool OtherClasses;
    // "bossDeckMatch": true (remix.8.3; user: "deberíamos ir juntos en cuanto a cartas"): a boss fights with as many deck
    // cards as the player's run deck holds, never more than its own deck. RunEngine.BossDeck keeps its core and its affixed
    // cards first, the rest drawn from the run's seed.
    public bool BossDeckMatch;
    // "bossDeckUpgrade" (remix 8.9): from a round on, bosses trade their cheapest filler cards for dearer cards of their theme
    // (RunBossDeckUpgrade.cs). Null: their own decks.
    public RunBossDeckUpgrade BossDeckUpgrade;
    // "bossDeckSize": [10, 14, ...] (remix 8.90; the user: with as many cards as yours, passing on cards costs nothing): the fewest
    // cards a boss fights with at each round (index 0 = round 1), in place of "bossDeckMatch". A player's deck with more raises it to
    // the same number (remix 8.92; the user had 25 cards at round 4, so gold bought an edge). A round past the list keeps its whole deck.
    public IReadOnlyList<int> BossDeckSize = new int[0];
    // "relicFaces" (remix 8.4): the remix's own passive treasures' names and texts on their client cards (RunRelicFaces.cs).
    // A face marked "playerOnly" is a relic no boss row may list.
    public IReadOnlyList<RunRelicFace> RelicFaces = new RunRelicFace[0];
    // "bossFaces" (remix 8.86): the remix's own text of cards only a boss has, shown on the boss's side of a fight.
    public IReadOnlyList<RunRelicFace> BossFaces = new RunRelicFace[0];
    // "shop" (remix 8.5): the run's gold and the run shop (RunShop.cs); a round opens it with "shop" in its rewards. Null: none.
    public RunShopOptions Shop;
    // "lab" (remix 8.6): the lab (RunLab.cs), paid in the shop's gold; a round opens it with "lab" in its rewards. Null: none.
    public RunLabOptions Lab;
    // "events" (remix 8.7): random events between fights (RunEvents.cs). Null: none.
    public RunEventOptions Events;
    // "map" (remix 8.12): the numbers of the run map's elites and optional fights (RunMapRules.cs). Null: the defaults.
    public RunMapRules MapRules;
    // "smithy" and "camp" (remix 8.19): the map's smithy and camp nodes (RunSmithy.cs), only on a run played on the map. Null: none.
    public RunSmithyOptions Smithy;
    public RunCampOptions Camp;
    // "market", "library", "tavern", "sanctuary" (remix 8.19): the map's places (RunPlaces.cs). Each null without its block.
    public RunPlaceOptions Places = new RunPlaceOptions();
    // The rules the map plays with: the block's, or the defaults.
    public RunMapRules Map => MapRules ?? DefaultMapRules;
    private static readonly RunMapRules DefaultMapRules = new RunMapRules();

    // remix 8.16 ("bossGolden"): from each round on, how many cards of the boss's deck are golden (fromRound -> cards, rounds
    // going up), with the player's golden rules (RunAffixes.Golden: a minion or weapon x2, a spell casts twice, its affixes in
    // "+"). Which cards: RunEngine.BossGolden. Empty: none.
    public IReadOnlyList<KeyValuePair<int, int>> BossGolden = new List<KeyValuePair<int, int>>();

    // How many boss cards are golden at the round (an elite passes the next round's): the last step that started by then.
    public int BossGoldenAt(int round) => RunSchedule.At(BossGolden, round);

    // "bossPower" (remix 8.19): the boss's curve fix, board clears, extra hand and the run's passive treasures, from a round on
    // (RunBossPower.cs). Null: none.
    public RunBossPower BossPower;
    // remix 9.13 (RunChronoOptions); null: no chronos.
    public RunChronoOptions Chronos;
    // remix 9.14 (RunCompanionOptions); null: no companions.
    public RunCompanionOptions Companions;
    // remix 9.17 (RunReinforcementOptions); null: no reinforcements.
    public RunReinforcementOptions Reinforcements;

    // "archetypes" (remix 8.31): the card offers follow the archetype the run deck builds and its key cards (RunArchetypes.cs,
    // RunEngineArchetypes.cs). Null: the offers as before.
    public RunArchetypes Archetypes;

    public int MaxAscension => Ascension.Count;

    // remix 8.72 (the user: "then we have 6 Ascensions"): ten levels became six, the four that did nothing any more gone. A level a save
    // gives above the last one is of the old scale: the level it is now, by the number each one had ("was").
    public int AscensionOf(int saved) => saved <= MaxAscension ? Math.Max(0, saved)
        : Ascension.Any(l => l.Was > 0) ? Ascension.Count(l => l.Was > 0 && l.Was <= saved) : MaxAscension;
    public bool Any => Archetypes != null || TripleMerge || BossGolden.Count > 0 || BossPower != null || Anomalies != null || HeroPowers != null || Training != null || BossAffixes != null || Ascension.Count > 0
        || BossRelicRounds.Count > 0 || Challenges != null || ClassShare.HasValue || ClassMix != null || OtherClasses || BossDeckMatch || BossDeckSize.Count > 0 || BossDeckUpgrade != null || Shop != null || Lab != null || Events != null || MapRules != null
        || Smithy != null || Camp != null || Places.Any;

    // The modifiers of a level, every level up to it combined (remix/bosses/ascension.md, "Reglas de combinación").
    public RunAscensionModifiers Modifiers(int level)
    {
        if (level < 0 || level > MaxAscension) throw new ArgumentOutOfRangeException(nameof(level), "Ascension " + level + " is not 0.." + MaxAscension);
        var levels = Ascension.Take(level).ToList();
        bool anomalies = Anomalies != null;
        var modifiers = new RunAscensionModifiers { Level = level };
        T Highest<T>(Func<RunAscensionLevel, T?> field, T fallback) where T : struct
        {
            for (int i = levels.Count - 1; i >= 0; i--)
            {
                T? value = field(levels[i]);
                if (value.HasValue) return value.Value;
            }
            return fallback;
        }
        modifiers.PlayerHealthBase = Highest(l => l.PlayerHealthBase, 0);
        modifiers.PlayerHealthPerWin = Highest<int>(l => l.PlayerHealthPerWin, -1);
        modifiers.BossHealthPercent = Highest(l => l.BossHealthPercent, 0);
        modifiers.LootOptions = Highest(l => l.LootOptions, RunAdmission.OfferSize);
        modifiers.TreasureOptions = Highest(l => l.TreasureOptions, RunAdmission.OfferSize);
        modifiers.FinalBossRelics = Highest(l => l.FinalBossRelics, BossRelicCount);
        modifiers.HostileAnomaly = anomalies && Highest<bool>(l => l.HostileAnomaly, false);
        var mana = levels.LastOrDefault(l => l.BossManaBonus > 0);
        if (mana != null) { modifiers.BossManaFromRound = mana.BossManaFromRound; modifiers.BossManaBonus = mana.BossManaBonus; }
        modifiers.BossRelicRounds = BossRelicRounds.Concat(levels.SelectMany(l => l.BossRelicRounds)).Distinct().OrderBy(r => r).ToList();
        modifiers.DropRewards = levels.SelectMany(l => l.DropRewards).ToList();
        // A level's boss affixes add up; "untilAnomalies" stands in for a level's rule while the run has no anomalies.
        modifiers.BossAffixes = levels.SelectMany(l => l.BossAffixes.Concat(anomalies ? new RunAscensionAffixes[0] : l.UntilAnomaliesBossAffixes)).ToList();
        return modifiers;
    }

    internal static RunRemixOptions Parse(IDictionary<string, object> root, RunDefinition definition)
    {
        var options = new RunRemixOptions { TripleMerge = NpcWorldJson.Boolean(root, "tripleMerge", false),
            BossDeckMatch = NpcWorldJson.Boolean(root, "bossDeckMatch", false) };
        if (root.TryGetValue("bossDeckSize", out object sizes) && sizes != null)
        {
            options.BossDeckSize = NpcWorldJson.List(root, "bossDeckSize").Cast<object>().Select(v => Convert.ToInt32(v, System.Globalization.CultureInfo.InvariantCulture)).ToList();
            if (options.BossDeckSize.Any(n => n < 1)) throw new InvalidDataException("bossDeckSize: every round needs at least 1 card.");
        }
        int rounds = definition.Rounds.Count;
        if (root.TryGetValue("bossDeckUpgrade", out object upgrade) && upgrade != null)
            options.BossDeckUpgrade = RunBossDeckUpgrade.Parse(NpcWorldJson.Object(upgrade));
        if (root.TryGetValue("classShare", out object share) && share != null)
        {
            double value = NpcWorldJson.Number(root, "classShare");
            if (value < 0 || value > 1) throw new InvalidDataException("classShare must be 0..1 (the chance a card slot is a class card): " + NpcWorldJson.Invariant(value));
            options.ClassShare = value;
        }
        options.ClassMix = RunClassMix.Parse(root);
        options.OtherClasses = NpcWorldJson.Boolean(root, "otherClasses", false);
        if (root.TryGetValue("archetypes", out object archetypes) && archetypes != null)
            options.Archetypes = RunArchetypes.Parse(NpcWorldJson.Object(archetypes));
        if (root.TryGetValue("anomalies", out object anomalies) && anomalies != null)
            options.Anomalies = RunAnomalyOptions.Parse(NpcWorldJson.Object(anomalies), rounds);
        if (root.TryGetValue("heroPowers", out object powers) && powers != null)
            options.HeroPowers = RunHeroPowerOptions.Parse(NpcWorldJson.Object(powers));
        if (root.TryGetValue("training", out object training) && training != null)
            options.Training = RunTrainingOptions.Parse(NpcWorldJson.Object(training));
        if (root.TryGetValue("bossAffixes", out object bossAffixes) && bossAffixes != null)
        {
            if (definition.Affixes == null) throw new InvalidDataException("bossAffixes needs the \"affixes\" block: it rolls from its pools.");
            options.BossAffixes = RunBossAffixRules.Parse(NpcWorldJson.Object(bossAffixes), definition.Affixes, rounds);
        }
        options.BossGolden = RunSchedule.Parse(root, "bossGolden", "cards", 0, 30, rounds);
        if (root.TryGetValue("bossPower", out object bossPower) && bossPower != null)
            options.BossPower = RunBossPower.Parse(NpcWorldJson.Object(bossPower), rounds);
        if (root.TryGetValue("chronos", out object chronos) && chronos != null)
            options.Chronos = RunChronoOptions.Parse(NpcWorldJson.Object(chronos), rounds);
        if (root.TryGetValue("companions", out object companions) && companions != null)
            options.Companions = RunCompanionOptions.Parse(NpcWorldJson.Object(companions), rounds);
        if (root.TryGetValue("reinforcements", out object reinforcements) && reinforcements != null)
            options.Reinforcements = RunReinforcementOptions.Parse(NpcWorldJson.Object(reinforcements), rounds);
        if (root.TryGetValue("bossRelics", out object relics) && relics != null)
        {
            var row = NpcWorldJson.Object(relics);
            options.BossRelicRounds = Rounds(NpcWorldJson.List(row, "rounds"), rounds, "bossRelics.rounds");
            options.BossRelicCount = NpcWorldJson.Integer(row, "count", 1);
            if (options.BossRelicCount < 1 || options.BossRelicCount > 3) throw new InvalidDataException("bossRelics.count must be 1..3: " + options.BossRelicCount);
        }
        if (root.TryGetValue("shop", out object shop) && shop != null)
            options.Shop = RunShopOptions.Parse(NpcWorldJson.Object(shop));
        if (options.Shop == null && definition.Rounds.Any(r => r.Rewards.Contains(RunRewardKind.Shop)))
            throw new InvalidDataException("A round opens the shop (\"shop\" in its rewards) but the definition has no \"shop\" block.");
        if (root.TryGetValue("events", out object events) && events != null)
            options.Events = RunEventOptions.Parse(NpcWorldJson.Object(events));
        options.Places = RunPlaceOptions.Parse(root);
        if (root.TryGetValue("map", out object mapRules) && mapRules != null)
            options.MapRules = RunMapRules.Parse(NpcWorldJson.Object(mapRules));
        if (root.TryGetValue("lab", out object lab) && lab != null)
            options.Lab = RunLabOptions.Parse(NpcWorldJson.Object(lab));
        if (options.Lab == null && definition.Rounds.Any(r => r.Rewards.Contains(RunRewardKind.Lab)))
            throw new InvalidDataException("A round opens the lab (\"lab\" in its rewards) but the definition has no \"lab\" block.");
        // remix 12/12: the lab is paid in the run's gold, which the shop's block gives.
        if (options.Lab != null && options.Shop == null)
            throw new InvalidDataException("The \"lab\" block is paid in the run's gold, but the definition has no \"shop\" block (the run's gold).");
        if (root.TryGetValue("smithy", out object smithy) && smithy != null)
            options.Smithy = RunSmithyOptions.Parse(NpcWorldJson.Object(smithy), options.Shop != null);
        if (root.TryGetValue("camp", out object camp) && camp != null)
            options.Camp = RunCampOptions.Parse(NpcWorldJson.Object(camp));
        if (root.TryGetValue("relicFaces", out object faces) && faces != null)
            options.RelicFaces = RunRelicFace.ParseAll(NpcWorldJson.Array(faces), definition.PassiveTreasures.Concat(definition.ActiveTreasures));
        if (root.TryGetValue("bossFaces", out object bossFaces) && bossFaces != null)
            options.BossFaces = RunRelicFace.ParseBoss(NpcWorldJson.Array(bossFaces));
        var bossRelics = new Dictionary<string, IReadOnlyList<string>>(StringComparer.Ordinal);
        var bossCore = new Dictionary<string, IReadOnlyList<string>>(StringComparer.Ordinal);
        foreach (object item in NpcWorldJson.List(root, "bosses"))
        {
            var row = NpcWorldJson.Object(item);
            string id = NpcWorldJson.Text(row, "id");
            var list = NpcWorldJson.Strings(row, "relics");
            if (list.Count > 0)
            {
                if (list.Any(string.IsNullOrEmpty) || list.Distinct().Count() != list.Count) throw new InvalidDataException(id + ": relics must be distinct card ids.");
                string playerOnly = RunRelicFace.PlayerOnlyOf(options.RelicFaces, list);
                if (playerOnly != null) throw new InvalidDataException(id + ": relic " + playerOnly + " is the player's only; a boss never gets it.");
                bossRelics[id] = list;
            }
            if (row.TryGetValue("core", out object core) && core != null)
            {
                // A run's deck rows are {id, count} (RunDefinition); a plain id list is read too.
                var deck = (row.TryGetValue("deck", out object rows) && rows != null ? NpcWorldJson.Array(rows).Cast<object>() : Enumerable.Empty<object>()).Select(c => c is string s ? s : NpcWorldJson.Text(NpcWorldJson.Object(c), "id")).ToList();
                var ids = NpcWorldJson.Array(core).Cast<object>().Select(c => c is string s ? s : NpcWorldJson.Text(NpcWorldJson.Object(c), "id")).ToList();
                string missing = ids.FirstOrDefault(c => !deck.Contains(c));
                if (missing != null) throw new InvalidDataException(id + ": core card " + missing + " is not in its deck.");
                bossCore[id] = ids.Distinct().ToList();
            }
        }
        options.BossRelics = bossRelics;
        options.BossCore = bossCore;
        if (root.TryGetValue("challenges", out object challenges) && challenges != null)
            options.Challenges = RunChallengeOptions.Parse(NpcWorldJson.Object(challenges), definition, options);
        if (root.TryGetValue("ascension", out object ascension) && ascension != null)
        {
            var levels = new List<RunAscensionLevel>();
            foreach (object item in NpcWorldJson.Array(ascension))
                levels.Add(RunAscensionLevel.Parse(NpcWorldJson.Object(item), levels.Count + 1, definition, options));
            if (levels.Count > 20) throw new InvalidDataException("ascension: at most 20 levels, not " + levels.Count);
            options.Ascension = levels;
        }
        return options;
    }

    internal static List<int> Rounds(System.Collections.IList list, int rounds, string what)
    {
        var result = new List<int>();
        foreach (object value in list)
        {
            int round = NpcWorldJson.Integer(new Dictionary<string, object> { { "r", value } }, "r");
            if (round < 1 || round > rounds) throw new InvalidDataException(what + ": round " + round + " is not 1.." + rounds);
            if (!result.Contains(round)) result.Add(round);
        }
        return result;
    }

    internal static int Int(IDictionary<string, object> row, string key, int min, int max, string what)
    {
        int value = NpcWorldJson.Integer(row, key);
        if (value < min || value > max) throw new InvalidDataException(what + "." + key + " must be " + min + ".." + max + ": " + value);
        return value;
    }

    internal static RunRewardKind Reward(string text)
    {
        switch (text)
        {
            case "loot": return RunRewardKind.Loot;
            case "passiveTreasure": return RunRewardKind.PassiveTreasure;
            case "activeTreasure": return RunRewardKind.ActiveTreasure;
            case "cardPick": return RunRewardKind.CardPick;
            case "cardRemove": return RunRewardKind.CardRemove;
            case "shop": return RunRewardKind.Shop;
            case "lab": return RunRewardKind.Lab;
            case "lootPick": return RunRewardKind.LootPick;
            default: throw new InvalidDataException("Unknown reward: " + text);
        }
    }

    // A stable number for a text (FNV-1a), to seed draws by id without taking a step of the run's own sequence.
    internal static long Hash(string text)
    {
        unchecked
        {
            ulong hash = 14695981039346656037UL;
            foreach (char c in text ?? "") { hash ^= c; hash *= 1099511628211UL; }
            return (long)hash;
        }
    }
}

// Boss-affix budget an Ascension level adds: from a round on, Points more to spend (RunBossAffixRules).
public sealed class RunAscensionAffixes
{
    public int FromRound, Points;
}

public sealed class RunAscensionLevel
{
    public int Level, Was;
    public int? PlayerHealthBase, PlayerHealthPerWin, BossHealthPercent, LootOptions, TreasureOptions, FinalBossRelics;
    public bool? HostileAnomaly;
    public int BossManaFromRound, BossManaBonus;
    public IReadOnlyList<int> BossRelicRounds = new int[0];
    public IReadOnlyList<KeyValuePair<int, RunRewardKind>> DropRewards = new KeyValuePair<int, RunRewardKind>[0];
    public IReadOnlyList<RunAscensionAffixes> BossAffixes = new RunAscensionAffixes[0];
    public IReadOnlyList<RunAscensionAffixes> UntilAnomaliesBossAffixes = new RunAscensionAffixes[0];

    private static readonly string[] Keys = {
        "level", "was", "bossAffixes", "playerHealthBase", "playerHealthPerWin", "bossRelicRounds", "finalBossRelics", "lootOptions",
        "treasureOptions", "dropRewards", "bossHealthPercent", "bossStartingManaBonus", "hostileAnomaly", "untilAnomalies" };

    internal static RunAscensionLevel Parse(IDictionary<string, object> row, int expected, RunDefinition definition, RunRemixOptions options)
    {
        string what = "ascension level " + expected;
        string unknown = row.Keys.FirstOrDefault(k => !Keys.Contains(k));
        if (unknown != null) throw new InvalidDataException(what + ": unknown key \"" + unknown + "\"");
        int number = NpcWorldJson.Integer(row, "level");
        if (number != expected) throw new InvalidDataException("ascension: levels must be 1..N in order; found " + number + " where " + expected + " goes.");
        int rounds = definition.Rounds.Count;
        var level = new RunAscensionLevel { Level = number };
        int? Optional(string key, int min, int max) =>
            row.ContainsKey(key) ? RunRemixOptions.Int(row, key, min, max, what) : (int?)null;
        level.Was = Optional("was", 1, 20) ?? 0;
        level.PlayerHealthBase = Optional("playerHealthBase", -100, 100);
        level.PlayerHealthPerWin = Optional("playerHealthPerWin", 0, 100);
        level.BossHealthPercent = Optional("bossHealthPercent", 0, 500);
        level.LootOptions = Optional("lootOptions", 1, RunAdmission.OfferSize);
        level.TreasureOptions = Optional("treasureOptions", 1, RunAdmission.OfferSize);
        level.FinalBossRelics = Optional("finalBossRelics", 1, 3);
        if (row.ContainsKey("hostileAnomaly")) level.HostileAnomaly = NpcWorldJson.Boolean(row, "hostileAnomaly");
        if (row.ContainsKey("bossRelicRounds")) level.BossRelicRounds = RunRemixOptions.Rounds(NpcWorldJson.List(row, "bossRelicRounds"), rounds, what + ".bossRelicRounds");
        if (row.TryGetValue("bossStartingManaBonus", out object mana) && mana != null)
        {
            var m = NpcWorldJson.Object(mana);
            level.BossManaFromRound = RunRemixOptions.Int(m, "fromRound", 1, rounds, what + ".bossStartingManaBonus");
            level.BossManaBonus = RunRemixOptions.Int(m, "mana", 1, 10, what + ".bossStartingManaBonus");
        }
        if (row.ContainsKey("dropRewards"))
        {
            var drops = new List<KeyValuePair<int, RunRewardKind>>();
            foreach (object item in NpcWorldJson.List(row, "dropRewards"))
            {
                var d = NpcWorldJson.Object(item);
                int round = RunRemixOptions.Int(d, "round", 1, rounds, what + ".dropRewards");
                RunRewardKind kind = RunRemixOptions.Reward(NpcWorldJson.Text(d, "reward"));
                if (!definition.Round(round).Rewards.Contains(kind))
                    throw new InvalidDataException(what + ".dropRewards: round " + round + " offers no " + kind);
                drops.Add(new KeyValuePair<int, RunRewardKind>(round, kind));
            }
            level.DropRewards = drops;
        }
        level.BossAffixes = Affixes(row, "bossAffixes", rounds, what);
        if (row.TryGetValue("untilAnomalies", out object until) && until != null)
            level.UntilAnomaliesBossAffixes = Affixes(NpcWorldJson.Object(until), "bossAffixes", rounds, what + ".untilAnomalies");
        return level;
    }

    // { "fromRound": 4, "points": 2 }: budget points added to the boss affixes of every round from fromRound on.
    private static IReadOnlyList<RunAscensionAffixes> Affixes(IDictionary<string, object> row, string key, int rounds, string what)
    {
        if (!row.TryGetValue(key, out object value) || value == null) return new RunAscensionAffixes[0];
        var block = NpcWorldJson.Object(value);
        string where = what + "." + key;
        string unknown = block.Keys.FirstOrDefault(k => k != "fromRound" && k != "points");
        if (unknown != null)
            throw new InvalidDataException(where + ": unknown key \"" + unknown + "\"" + (unknown == "add" ? " (boss affixes are a budget of points: \"points\")" : ""));
        return new[] { new RunAscensionAffixes {
            FromRound = RunRemixOptions.Int(block, "fromRound", 1, rounds, where), Points = RunRemixOptions.Int(block, "points", 1, 100, where) } };
    }
}

// What a run's Ascension level changes, every level up to it combined (RunRemixOptions.Modifiers).
public sealed class RunAscensionModifiers
{
    public int Level;
    // Added to the definition's base Health; PlayerHealthPerWin -1: the definition's own.
    public int PlayerHealthBase, PlayerHealthPerWin = -1;
    public int BossHealthPercent;
    public int LootOptions = RunAdmission.OfferSize, TreasureOptions = RunAdmission.OfferSize;
    public int FinalBossRelics = 1;
    public bool HostileAnomaly;
    public int BossManaFromRound, BossManaBonus;
    public IReadOnlyList<int> BossRelicRounds = new int[0];
    public IReadOnlyList<KeyValuePair<int, RunRewardKind>> DropRewards = new KeyValuePair<int, RunRewardKind>[0];
    public IReadOnlyList<RunAscensionAffixes> BossAffixes = new RunAscensionAffixes[0];

    // The round's rewards without the ones the level drops (every reward of that kind in that round). The run still draws a
    // dropped reward and throws it away (RunEngine.Advance), so a seed draws the same at every level.
    public List<RunRewardKind> Rewards(RunRound round)
    {
        var rewards = round.Rewards.ToList();
        foreach (var drop in DropRewards.Where(d => d.Key == round.Number)) rewards.Remove(drop.Value);
        return rewards;
    }

    // The boss's Health at the round: base x (100 + percent) / 100, rounded to 5, at most 1000 (0 keeps 0: the hero's own).
    // bonusPercent (remix 8.19, an enhanced boss of the map) adds to the level's percent, in any round.
    public int BossHealth(int baseHealth, int round, int bonusPercent = 0)
    {
        int percent = (round < 2 ? 0 : BossHealthPercent) + bonusPercent;
        if (baseHealth <= 0 || percent == 0) return baseHealth;
        int health = (int)Math.Round(baseHealth * (100 + percent) / 100.0 / 5, MidpointRounding.AwayFromZero) * 5;
        return Math.Min(1000, Math.Max(5, health));
    }

    public int BossMana(int mana, int round) => BossManaBonus > 0 && round >= BossManaFromRound ? mana + BossManaBonus : mana;

    // The relics the boss starts with at the round: none outside the relic rounds; the final round takes FinalBossRelics.
    public IReadOnlyList<string> BossRelics(IReadOnlyList<string> relics, int round, int finalRound, int count)
    {
        if (relics == null || relics.Count == 0 || !BossRelicRounds.Contains(round)) return new string[0];
        return relics.Take(round == finalRound ? Math.Max(count, FinalBossRelics) : count).ToList();
    }

    // Boss-affix budget points the level adds at the round.
    public int BossAffixPointsAt(int round) => BossAffixes.Where(a => round >= a.FromRound).Sum(a => a.Points);
}

// "anomalies": { "pool": [ids], "hostile": [ids], "every": 0 }. One anomaly of the pool for the run (every: 0) or a new one
// every N rounds, drawn from the run's seed (no step of its own sequence, so the bosses and offers stay the same). The
// hostile ones (a subset of the pool) are the only ones at an Ascension level with "hostileAnomaly".
// "choose": true (remix.8.3): the run starts with a choice of 3 (RunRewardKind.Anomaly, after the hero power) or none; the
// choice holds for the whole run (RunRemixState.Anomaly), so "every" must stay 0.
public sealed class RunAnomalyOptions
{
    public IReadOnlyList<string> Pool, Hostile;
    public int Every;
    public bool Choose;
    private const long AnomalyDraw = 0x414E4F4D, ChoiceDraw = 0x414E4348;
    // Tombs of Terror's Battle Scars and Multiclassing: their rule belongs to the run (Health between fights, loot from any
    // class), which the run does not apply yet (SabberStoneCore RunAnomalies.RunLevel).
    public static readonly IReadOnlyList<string> RunLevel = new[] { "ULDA_720", "ULDA_729" };

    internal static RunAnomalyOptions Parse(IDictionary<string, object> row, int rounds)
    {
        var options = new RunAnomalyOptions {
            Pool = NpcWorldJson.Strings(row, "pool", required: true), Hostile = NpcWorldJson.Strings(row, "hostile"),
            Every = row.ContainsKey("every") ? RunRemixOptions.Int(row, "every", 0, rounds, "anomalies") : 0,
            Choose = row.ContainsKey("choose") && NpcWorldJson.Boolean(row, "choose"),
        };
        if (options.Choose && options.Every > 0) throw new InvalidDataException("anomalies: \"choose\" holds one anomaly for the whole run; \"every\" must be 0.");
        if (options.Pool.Count == 0) throw new InvalidDataException("anomalies.pool is empty.");
        if (options.Pool.Distinct().Count() != options.Pool.Count) throw new InvalidDataException("anomalies.pool lists an id twice.");
        string runLevel = options.Pool.FirstOrDefault(RunLevel.Contains);
        if (runLevel != null) throw new InvalidDataException("anomalies.pool: " + runLevel + " is a run rule the run does not apply yet.");
        string stray = options.Hostile.FirstOrDefault(h => !options.Pool.Contains(h));
        if (stray != null) throw new InvalidDataException("anomalies.hostile: " + stray + " is not in the pool.");
        return options;
    }

    // The anomaly of the round for the run's seed, among the admitted ones (admitted: the engine has it and it is a match rule).
    public string At(long seed, int round, bool hostile, Func<string, bool> admitted)
    {
        var pool = Eligible(hostile, admitted);
        if (pool.Count == 0) return null;
        int window = Every > 0 ? (Math.Max(1, round) - 1) / Every : 0;
        return pool[new Random(StableSeed.Derive(seed, AnomalyDraw, window)).Next(pool.Count)];
    }

    // The admitted anomalies a run may be offered or play (the hostile ones only, when the level asks and there are any).
    public List<string> Eligible(bool hostile, Func<string, bool> admitted) =>
        (hostile && Hostile.Count > 0 ? Hostile : Pool).Where(id => admitted == null || admitted(id)).ToList();

    // The seeded draw of a choice offer (RunRewardKind.Anomaly): its own purpose over the run's seed and the offer's draw count
    // (0 for the opening, 1, 2... per reroll), so it takes no step of the run's sequence and the bosses and offers stay the same.
    public Random ChoiceRandom(long seed, int draw) => new Random(StableSeed.Derive(seed, ChoiceDraw, draw));
}

// "heroPowers": { "pick": "choose" | "random", "byClass": { CLASS: [ids] }, "basic": { CLASS: id }, "any": [ids] }
// (remix/heropowers/heropowers.json). "choose": the run starts with a choice of 3 (before the draft); "random": one is drawn
// from the same pool without a screen. The class's basic power is not offered (8.25, the user's rule: the upgraded AT_132 forms
// stay, the plain basic goes); "basic" only names it, for IsBasic.
public sealed class RunHeroPowerOptions
{
    public bool Choose;
    public IReadOnlyDictionary<string, IReadOnlyList<string>> ByClass;
    public IReadOnlyDictionary<string, string> Basic;
    public IReadOnlyList<string> Any;
    private const long HeroPowerDraw = 0x48455250;

    internal static RunHeroPowerOptions Parse(IDictionary<string, object> row)
    {
        string pick = row.ContainsKey("pick") ? NpcWorldJson.Text(row, "pick") : "choose";
        if (pick != "choose" && pick != "random") throw new InvalidDataException("heroPowers.pick must be \"choose\" or \"random\": " + pick);
        var byClass = NpcWorldJson.Object(row.TryGetValue("byClass", out object c) ? c : null);
        var basic = row.TryGetValue("basic", out object b) && b != null ? NpcWorldJson.Object(b) : new Dictionary<string, object>();
        var options = new RunHeroPowerOptions {
            Choose = pick == "choose",
            ByClass = byClass.ToDictionary(p => p.Key, p => (IReadOnlyList<string>)NpcWorldJson.Strings(byClass, p.Key, required: true), StringComparer.Ordinal),
            Basic = basic.ToDictionary(p => p.Key, p => NpcWorldJson.Text(basic, p.Key), StringComparer.Ordinal),
            Any = NpcWorldJson.Strings(row, "any"),
        };
        string unknown = options.ByClass.Keys.Concat(options.Basic.Keys).FirstOrDefault(k => !RunDefinition.KnownClasses.Contains(k));
        if (unknown != null) throw new InvalidDataException("heroPowers: unknown class " + unknown);
        return options;
    }

    // The class's pool: its own powers and the ones for every class, each once, admitted ones only; never the basic power.
    public List<string> Pool(string cls, Func<string, bool> admitted)
    {
        var pool = new List<string>();
        if (ByClass.TryGetValue(cls, out var own)) pool.AddRange(own);
        pool.AddRange(Any);
        return pool.Distinct().Where(id => (admitted == null || admitted(id)) && !IsBasic(cls, id)).ToList();
    }

    public bool IsBasic(string cls, string id) => Basic.TryGetValue(cls, out string basic) && basic == id;

    // "random": the run's power, drawn from the seed (no step of the run's sequence). Null: the hero's own.
    public string Random(string cls, long seed, Func<string, bool> admitted)
    {
        var pool = Pool(cls, admitted);
        if (pool.Count == 0) return null;
        string id = pool[new Random(StableSeed.Derive(seed, HeroPowerDraw)).Next(pool.Count)];
        return IsBasic(cls, id) ? null : id;
    }
}

// "training": { CLASS: [three Hero Power ids] } (remix 9.3, remix/heropowers/training.json): what the map's training offers, the
// same three every run (the user: special powers found nowhere else in a run). It has nothing to do with "heroPowers", the old
// choice at the start, and works with that one off (RunEngine.HeroPowerChoiceOff).
public sealed class RunTrainingOptions
{
    private IReadOnlyDictionary<string, IReadOnlyList<string>> byClass;

    internal static RunTrainingOptions Parse(IDictionary<string, object> row)
    {
        string unknown = row.Keys.FirstOrDefault(k => !RunDefinition.KnownClasses.Contains(k));
        if (unknown != null) throw new InvalidDataException("training: unknown class " + unknown);
        var options = new RunTrainingOptions {
            byClass = row.Keys.ToDictionary(k => k, k => (IReadOnlyList<string>)NpcWorldJson.Strings(row, k, required: true), StringComparer.Ordinal),
        };
        string wrong = options.byClass.Where(p => p.Value.Distinct().Count() != RunAdmission.OfferSize || p.Value.Count != RunAdmission.OfferSize).Select(p => p.Key).FirstOrDefault();
        if (wrong != null) throw new InvalidDataException("training." + wrong + ": " + RunAdmission.OfferSize + " different Hero Powers");
        return options;
    }

    // The class's powers, in the order they are shown; none for a class without them.
    public IReadOnlyList<string> Powers(string cls) => cls != null && byClass.TryGetValue(cls, out var own) ? own : new string[0];
}

// "bossAffixes": { "points": { "common": 1, "rare": 2, "epic": 4, "legendary": 8 }, "budget": { "1": 2, "2": 4, ... },
// "weights": { "1": { "common": 4, "rare": 1 }, "5": { ... } }, "legendary": { "tiers": ["epic", "rare", "rare"] },
// "targets": { tier: "core" | "deck" } } (remix/bosses/README.md, "Afijos de jefe"). Each boss spends the round's budget of
// points: it draws a tier the points left can pay, by the weights of the round's band (the band with the highest starting
// round at or below the round), and puts an entry of it on one card of its deck (every copy), an affix rolled with the
// "affixes" rules; a tier no card can take any more is out. It stops when no tier left fits. The boss-only "legendary"
// tier is one core card with an affix of each of its tiers. Seeded by (run seed, boss id): a fight against the same boss
// has the same affixes, and nothing is saved.
public sealed class RunBossAffixRules
{
    // Tier -> what an entry costs. Round -> points to spend: rounds 1..N with no gap, N at least the run's rounds (a table
    // for a longer run serves a shorter one).
    public IReadOnlyDictionary<string, int> Points;
    public IReadOnlyDictionary<int, int> Budget;
    // The weight bands by starting round, in order; the first starts at round 1 and the last serves every later round.
    public IReadOnlyList<RunBossAffixBand> Bands;
    public IReadOnlyList<string> LegendaryTiers;
    public IReadOnlyDictionary<string, bool> CoreTargets;
    // "floor" (remix 8.9, opt-in): from FloorFromRound on, every deck card the budget left bare that can take an affix gets
    // one of FloorTier, for free, after the budget's draw (so the budget's entries are the same with or without it). Null: none.
    public string FloorTier;
    public int FloorFromRound = 1;
    public const string Legendary = "legendary", Floor = "floor";
    private const long BossAffixDraw = 0x42414658;
    private static readonly string[] Keys = { "points", "budget", "weights", "legendary", "targets", "floor" };

    public int BudgetAt(int round) => Budget.TryGetValue(round, out int points) ? points : 0;

    public RunBossAffixBand BandAt(int round) => Bands.LastOrDefault(b => b.FromRound <= round) ?? Bands[0];

    internal static RunBossAffixRules Parse(IDictionary<string, object> row, RunAffixRules affixes, int rounds)
    {
        string unknown = row.Keys.FirstOrDefault(k => k != "about" && !Keys.Contains(k));
        if (unknown != null)
            throw new InvalidDataException("bossAffixes: unknown key \"" + unknown + "\"" + (unknown == "perRound" ? " (the rounds are a budget of points now: \"budget\")" : ""));
        IDictionary<string, object> Block(string key) =>
            row.TryGetValue(key, out object value) && value != null ? NpcWorldJson.Object(value) : throw new InvalidDataException("bossAffixes needs \"" + key + "\".");
        IEnumerable<string> Entries(IDictionary<string, object> block) => block.Keys.Where(k => k != "about");
        int Round(string key, string what)
        {
            if (!int.TryParse(key, out int round) || round < 1 || round.ToString() != key) throw new InvalidDataException(what + ": " + key + " is not a round (1, 2, ...).");
            return round;
        }

        var tiers = new HashSet<string>(affixes.Tiers.Select(t => t.Key), StringComparer.Ordinal);
        var pointsRow = Block("points");
        var points = new Dictionary<string, int>(StringComparer.Ordinal);
        foreach (string tier in Entries(pointsRow))
        {
            if (tier != Legendary && !tiers.Contains(tier)) throw new InvalidDataException("bossAffixes.points: tier " + tier + " is not in affixes.tiers.");
            points[tier] = RunRemixOptions.Int(pointsRow, tier, 1, 100, "bossAffixes.points");
        }
        if (points.Count == 0) throw new InvalidDataException("bossAffixes.points names no tier.");

        var budgetRow = Block("budget");
        var budget = new Dictionary<int, int>();
        foreach (string key in Entries(budgetRow))
            budget[Round(key, "bossAffixes.budget")] = RunRemixOptions.Int(budgetRow, key, 0, 1000, "bossAffixes.budget");
        int last = Math.Max(rounds, budget.Count == 0 ? 0 : budget.Keys.Max());
        int missing = Enumerable.Range(1, last).FirstOrDefault(r => !budget.ContainsKey(r));
        if (missing > 0) throw new InvalidDataException("bossAffixes.budget: round " + missing + " is missing (every round 1.." + last + ").");

        var weightRow = Block("weights");
        var bands = new List<RunBossAffixBand>();
        foreach (string key in Entries(weightRow))
        {
            string what = "bossAffixes.weights." + key;
            var band = new RunBossAffixBand { FromRound = Round(key, "bossAffixes.weights") };
            var weights = NpcWorldJson.Object(weightRow[key]);
            var list = new List<KeyValuePair<string, int>>();
            foreach (string tier in Entries(weights))
            {
                if (!points.ContainsKey(tier)) throw new InvalidDataException(what + ": tier " + tier + " has no points.");
                list.Add(new KeyValuePair<string, int>(tier, RunRemixOptions.Int(weights, tier, 0, 1000, what)));
            }
            if (list.Sum(p => p.Value) == 0) throw new InvalidDataException(what + ": every weight is 0.");
            // The draw walks the tiers in a fixed order (dearest first), whatever the JSON's order.
            band.Weights = list.OrderByDescending(p => points[p.Key]).ThenBy(p => p.Key, StringComparer.Ordinal).ToList();
            bands.Add(band);
        }
        bands = bands.OrderBy(b => b.FromRound).ToList();
        if (bands.Count == 0 || bands[0].FromRound != 1) throw new InvalidDataException("bossAffixes.weights: the first band must start at round 1.");

        var legendary = row.TryGetValue(Legendary, out object l) && l != null ? NpcWorldJson.Strings(NpcWorldJson.Object(l), "tiers") : new List<string> { "epic", "rare", "rare" };
        string bad = legendary.FirstOrDefault(name => !tiers.Contains(name));
        if (bad != null) throw new InvalidDataException("bossAffixes.legendary.tiers: " + bad + " is not in affixes.tiers.");
        if (legendary.Count == 0 || legendary.Count > affixes.MaxPerCard)
            throw new InvalidDataException("bossAffixes.legendary.tiers: 1.." + affixes.MaxPerCard + " tiers (affixes.maxPerCard), not " + legendary.Count + ".");
        var targets = row.TryGetValue("targets", out object targetRow) && targetRow != null ? NpcWorldJson.Object(targetRow) : new Dictionary<string, object>();
        var core = new Dictionary<string, bool>(StringComparer.Ordinal) { { Legendary, true }, { "epic", true } };
        foreach (string target in Entries(targets))
        {
            string value = NpcWorldJson.Text(targets, target);
            if (value != "core" && value != "deck") throw new InvalidDataException("bossAffixes.targets." + target + " must be \"core\" or \"deck\": " + value);
            core[target] = value == "core";
        }
        var rules = new RunBossAffixRules { Points = points, Budget = budget, Bands = bands, LegendaryTiers = legendary, CoreTargets = core };
        if (row.TryGetValue(Floor, out object floorRow) && floorRow != null)
        {
            var floor = NpcWorldJson.Object(floorRow);
            string unknownFloor = floor.Keys.FirstOrDefault(k => k != "about" && k != "tier" && k != "fromRound");
            if (unknownFloor != null) throw new InvalidDataException("bossAffixes.floor: unknown key \"" + unknownFloor + "\"");
            rules.FloorTier = NpcWorldJson.Text(floor, "tier");
            if (!tiers.Contains(rules.FloorTier)) throw new InvalidDataException("bossAffixes.floor.tier: " + rules.FloorTier + " is not in affixes.tiers.");
            rules.FloorFromRound = floor.ContainsKey("fromRound") ? RunRemixOptions.Int(floor, "fromRound", 1, 1000, "bossAffixes.floor") : 1;
        }
        return rules;
    }

    // The boss deck's affixes at the round: card id -> affixes (RunBossAffixDraw.Affixes).
    public Dictionary<string, List<string>> Roll(RunAffixRules rules, IRunAffixCards cards, RunBoss boss, IReadOnlyList<string> core,
        int round, long seed, int extraPoints = 0) => Draw(rules, cards, boss, core, round, seed, extraPoints).Affixes;

    // Spends the round's budget, plus extraPoints (the Ascension level's), on the boss's deck. core: the boss's own cards
    // (none: its minions, most expensive first). A tier no card can take is out for the rest of the draw, never an error.
    public RunBossAffixDraw Draw(RunAffixRules rules, IRunAffixCards cards, RunBoss boss, IReadOnlyList<string> core,
        int round, long seed, int extraPoints = 0)
    {
        var draw = new RunBossAffixDraw { Budget = BudgetAt(round) + Math.Max(0, extraPoints) };
        bool floor = FloorTier != null && round >= FloorFromRound;
        if (rules == null || cards == null || boss == null || boss.Deck.Count == 0 || draw.Budget == 0 && !floor) return draw;
        var random = new Random(StableSeed.Derive(seed, BossAffixDraw, RunRemixOptions.Hash(boss.Id)));
        var deck = boss.Deck.Distinct().Where(id => cards.TypeOf(id) != null).ToList();
        var coreIds = (core != null && core.Count > 0 ? core.Where(deck.Contains)
            : deck.Where(id => cards.TypeOf(id) == "MINION").OrderByDescending(cards.CostOf)).ToList();
        var used = new HashSet<string>(StringComparer.Ordinal);
        var closed = new HashSet<string>(StringComparer.Ordinal);
        List<string> Shuffled(IEnumerable<string> ids)
        {
            var list = ids.Where(id => !used.Contains(id)).ToList();
            for (int i = list.Count - 1; i > 0; i--) { int j = random.Next(i + 1); string s = list[i]; list[i] = list[j]; list[j] = s; }
            return list;
        }
        bool Place(string tier)
        {
            // The core in order (its strongest card first, when it is the minions by cost); the deck at random.
            bool toCore = CoreTargets.TryGetValue(tier, out bool c) && c;
            var tiers = tier == Legendary ? LegendaryTiers : (IReadOnlyList<string>)new[] { tier };
            foreach (string card in toCore ? coreIds.Where(id => !used.Contains(id)).ToList() : Shuffled(deck))
            {
                var held = new List<string>();
                foreach (string t in tiers)
                {
                    string affix = rules.Roll(cards, card, held, boss.Deck, random, round, onlyTier: t, force: true);
                    if (affix == null) break;
                    held.Add(affix);
                }
                // An entry is whole or not at all: the legendary card takes every one of its tiers, for its points.
                if (held.Count < tiers.Count) continue;
                used.Add(card);
                draw.Affixes[card] = held;
                draw.Tiers[card] = tier;
                return true;
            }
            return false;
        }
        var band = BandAt(round).Weights;
        while (true)
        {
            int left = draw.Budget - draw.Spent;
            var open = band.Where(p => p.Value > 0 && Points[p.Key] <= left && !closed.Contains(p.Key)).ToList();
            if (open.Count == 0) break;
            int pick = random.Next(open.Sum(p => p.Value));
            string tier = open.First(p => (pick -= p.Value) < 0).Key;
            if (Place(tier)) draw.Spent += Points[tier];
            else closed.Add(tier);
        }
        // The floor: every card the budget left bare, in deck order, takes one affix of the floor's tier when one fits.
        if (floor)
            foreach (string card in deck.Where(id => !used.Contains(id)))
            {
                string affix = rules.Roll(cards, card, new List<string>(), boss.Deck, random, round, onlyTier: FloorTier, force: true);
                if (affix == null) continue;
                used.Add(card);
                draw.Affixes[card] = new List<string> { affix };
                draw.Tiers[card] = Floor;
            }
        return draw;
    }
}

// One band of boss-affix tier weights: from FromRound on (until the next band), tier -> weight, dearest tier first.
public sealed class RunBossAffixBand
{
    public int FromRound;
    public IReadOnlyList<KeyValuePair<string, int>> Weights;
}

// What a boss's draw bought: card id -> affixes, card id -> the tier its entry paid for, and the points spent of the budget.
public sealed class RunBossAffixDraw
{
    public int Budget, Spent;
    public Dictionary<string, List<string>> Affixes = new Dictionary<string, List<string>>(StringComparer.Ordinal);
    public Dictionary<string, string> Tiers = new Dictionary<string, string>(StringComparer.Ordinal);
}
