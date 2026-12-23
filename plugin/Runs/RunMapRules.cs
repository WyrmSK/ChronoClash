using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;

// remix 8.12: the numbers of the run map's third layout (RunMap.cs, "forks"): how often a fight row offers an elite, what an elite
// and the optional fight pay. "map" in a run definition; remix/tools/map.py writes the shipped numbers, so they live in data and
// not in the code (the defaults here are the same ones, for a definition that has no block). Absent block: the defaults.
public sealed class RunMapRules
{
    // The chance (percent) that a fight row (from FirstRound to the one before the final boss) offers an elite in place of one of its
    // two bosses; a row has at most one. An elite is a boss of the tier TierBonus rounds up: clearly harder than its row's other one.
    public int EliteChance = 33, EliteFirstRound = 2, EliteTierBonus = 1;
    // What an elite pays on top of its round's rewards: this percent of the round's gold, and a relic pick (a passive treasure).
    public int EliteGoldPercent = 150;
    public bool EliteRelic = true;
    // The optional fight of a choice row: a boss of the tier of the fight that follows. It pays this percent of the round's gold and
    // the rewards below (a loot pick), does not count as a round, and adds OptionalHealth to the player's max Health per win.
    public int OptionalGoldPercent = 60, OptionalHealth;
    public IReadOnlyList<RunRewardKind> OptionalRewards = new[] { RunRewardKind.LootPick };
    // remix 8.39 (the user: the optional fights are never picked): false takes them off the map, so a choice row is its two visits
    // alone. Read only for a run started on layout 7 or later (RunMapLayout.OptionalOffVersion, RunEngine.OptionalFightsOn): a run
    // saved before keeps the optional fights its map shows. True when absent (the remix's map block, remix/tools/map.py, says false).
    public bool OptionalFights = true;

    // remix 8.19, layout 6: the enhanced boss. The chance (percent) that a fight row (from EnhancedFirstRound to the one before the
    // final boss) offers one in place of one of its two bosses; a row with an elite never has one (a row has at most one of either).
    // It is a boss of its row's tier, stronger in everything: it fights as the tier EnhancedTierBonus rounds up (that round's affixes,
    // golden cards, mana and deck upgrade), with EnhancedHealthPercent more Health, EnhancedMana more starting mana,
    // EnhancedAffixPoints more boss-affix points (more and higher affixes) and the first EnhancedRelics of its own relics. A win
    // counts as its round, pays EnhancedGoldPercent of the round's gold and, with EnhancedRelic, a boss relic pick
    // (RunRewardKind.BossRelic: the bosses' own relics, the beaten boss's first). 0 chance: none (the default, off unless the data asks).
    public int EnhancedChance, EnhancedFirstRound = 3, EnhancedTierBonus = 1, EnhancedHealthPercent = 50, EnhancedMana = 1,
        EnhancedAffixPoints = 4, EnhancedRelics = 1, EnhancedGoldPercent = 150;
    public bool EnhancedRelic = true;
    // Balance: false: only a round that pays a relic of its own gives the enhanced boss's in its place; the others pay the active alone.
    public bool EnhancedRelicExtra = true;
    // remix 8.53 (the user: no more elites, they are too much like the enhanced boss), both read only for a run started on layout 8
    // or later (RunMapLayout.ElitesOffVersion): Elites false takes the elites off the map (true when absent), and EnhancedMax over 0
    // makes the map hold EnhancedMin to EnhancedMax enhanced bosses in place of EnhancedChance per row.
    public bool Elites = true;
    public int EnhancedMin, EnhancedMax;
    // The enhanced boss's pick is three passive treasures of this rarity (RunRelicRules, what an elite paid; the round's odds fill in
    // when fewer are left) in place of the bosses' relics. Null: the bosses' relics.
    public string EnhancedRarity;

    // remix 8.56 (the user: the campfire, the tavern and the black market leave the map): the visits the choice rows draw from, of those
    // the run has. Read only for a run started on layout 9 or later (RunMapLayout.VisitsVersion). Null: every one the run has.
    public IReadOnlyList<RunMapKind> Visits;

    // remix 9.2 (the user: "some bosses repeat the hero power, two of them summon from the deck"): groups of Hero Powers that do the
    // same thing. A map holds at most one boss of each group, as it does of a family. Read only for a run started on layout 10 or
    // later (RunMapLayout.PowersVersion): a saved run keeps its map.
    public IReadOnlyList<IReadOnlyList<string>> SamePower = new IReadOnlyList<string>[0];

    // The group of a boss's Hero Power (its first card id), or null.
    public string PowerGroup(string heroPower) => SamePower.FirstOrDefault(g => g.Contains(heroPower))?[0];

    private static readonly string[] Keys = { "eliteChance", "eliteFirstRound", "eliteTierBonus", "eliteGoldPercent", "eliteRelic", "optionalGoldPercent", "optionalHealth", "optionalRewards", "optionalFights",
        "enhancedChance", "enhancedFirstRound", "enhancedTierBonus", "enhancedHealthPercent", "enhancedMana", "enhancedAffixPoints", "enhancedRelics",
        "enhancedGoldPercent", "enhancedRelic", "enhancedRelicExtra", "elites", "enhancedMin", "enhancedMax", "enhancedRarity", "visits", "samePower" };

    internal static RunMapRules Parse(IDictionary<string, object> row)
    {
        var rules = new RunMapRules();
        string unknown = row.Keys.FirstOrDefault(k => Array.IndexOf(Keys, k) < 0);
        if (unknown != null) throw new InvalidDataException("map: unknown key \"" + unknown + "\"");
        rules.EliteChance = Read(row, "eliteChance", rules.EliteChance, 0, 100);
        rules.EliteFirstRound = Read(row, "eliteFirstRound", rules.EliteFirstRound, 2, 30);
        rules.EliteTierBonus = Read(row, "eliteTierBonus", rules.EliteTierBonus, 0, 3);
        rules.EliteGoldPercent = Read(row, "eliteGoldPercent", rules.EliteGoldPercent, 0, 500);
        if (row.TryGetValue("eliteRelic", out object relic) && relic != null) rules.EliteRelic = relic is bool b ? b : throw new InvalidDataException("map.eliteRelic must be true or false");
        rules.OptionalGoldPercent = Read(row, "optionalGoldPercent", rules.OptionalGoldPercent, 0, 500);
        rules.OptionalHealth = Read(row, "optionalHealth", rules.OptionalHealth, 0, 20);
        if (row.TryGetValue("optionalRewards", out object rewards) && rewards != null)
        {
            var kinds = new List<RunRewardKind>();
            foreach (object item in NpcWorldJson.Array(rewards))
            {
                string name = Convert.ToString(item, System.Globalization.CultureInfo.InvariantCulture);
                if (!Enum.TryParse(name, true, out RunRewardKind kind) || kind == RunRewardKind.Shop || kind == RunRewardKind.Lab || kind == RunRewardKind.Event
                    || kind == RunRewardKind.Smithy || kind == RunRewardKind.Camp || kind == RunRewardKind.Draft || kind == RunRewardKind.HeroPower || kind == RunRewardKind.Training || kind == RunRewardKind.Challenge || kind == RunRewardKind.Anomaly
                    || RunPlaceIds.Of(kind) != null)
                    throw new InvalidDataException("map.optionalRewards: \"" + name + "\" is not a reward a fight can pay");
                kinds.Add(kind);
            }
            rules.OptionalRewards = kinds;
        }
        if (row.TryGetValue("optionalFights", out object optionalFights) && optionalFights != null)
            rules.OptionalFights = optionalFights is bool o ? o : throw new InvalidDataException("map.optionalFights must be true or false");
        rules.EnhancedChance = Read(row, "enhancedChance", rules.EnhancedChance, 0, 100);
        rules.EnhancedFirstRound = Read(row, "enhancedFirstRound", rules.EnhancedFirstRound, 2, 30);
        rules.EnhancedTierBonus = Read(row, "enhancedTierBonus", rules.EnhancedTierBonus, 0, 3);
        rules.EnhancedHealthPercent = Read(row, "enhancedHealthPercent", rules.EnhancedHealthPercent, 0, 300);
        rules.EnhancedMana = Read(row, "enhancedMana", rules.EnhancedMana, 0, 5);
        rules.EnhancedAffixPoints = Read(row, "enhancedAffixPoints", rules.EnhancedAffixPoints, 0, 30);
        rules.EnhancedRelics = Read(row, "enhancedRelics", rules.EnhancedRelics, 0, 3);
        rules.EnhancedGoldPercent = Read(row, "enhancedGoldPercent", rules.EnhancedGoldPercent, 0, 500);
        rules.EnhancedRelicExtra = NpcWorldJson.Boolean(row, "enhancedRelicExtra", true);
        if (row.TryGetValue("enhancedRelic", out object enhancedRelic) && enhancedRelic != null)
            rules.EnhancedRelic = enhancedRelic is bool e ? e : throw new InvalidDataException("map.enhancedRelic must be true or false");
        if (row.TryGetValue("elites", out object elites) && elites != null)
            rules.Elites = elites is bool on ? on : throw new InvalidDataException("map.elites must be true or false");
        rules.EnhancedMin = Read(row, "enhancedMin", rules.EnhancedMin, 0, 30);
        rules.EnhancedMax = Read(row, "enhancedMax", Math.Max(rules.EnhancedMax, rules.EnhancedMin), rules.EnhancedMin, 30);
        if (row.TryGetValue("enhancedRarity", out object rarity) && rarity != null)
            rules.EnhancedRarity = RunRelicRules.Rarities.Contains(rarity as string) ? (string)rarity
                : throw new InvalidDataException("map.enhancedRarity must be one of " + string.Join(", ", RunRelicRules.Rarities));
        if (row.TryGetValue("visits", out object visits) && visits != null)
        {
            var kinds = NpcWorldJson.Array(visits).Cast<object>().Select(item => Convert.ToString(item, System.Globalization.CultureInfo.InvariantCulture))
                .Select(name => Enum.TryParse(name, true, out RunMapKind kind) && RunMapKinds.IsVisit(kind) && kind != RunMapKind.Training ? kind
                    : throw new InvalidDataException("map.visits: \"" + name + "\" is not a visit")).ToList();
            if (kinds.Count < RunMapLayout.VisitsPerChoice || kinds.Distinct().Count() != kinds.Count)
                throw new InvalidDataException("map.visits: " + RunMapLayout.VisitsPerChoice + " or more different visits");
            rules.Visits = kinds;
        }
        if (row.TryGetValue("samePower", out object same) && same != null)
        {
            var groups = NpcWorldJson.Array(same).Cast<object>().Select(g => (IReadOnlyList<string>)NpcWorldJson.Array(g).Cast<object>().Select(id => id as string).ToList()).ToList();
            if (groups.Any(g => g.Count < 2 || g.Any(string.IsNullOrEmpty)) || groups.SelectMany(g => g).GroupBy(id => id).Any(g => g.Count() > 1))
                throw new InvalidDataException("map.samePower: lists of two or more Hero Power ids, each id in one list");
            rules.SamePower = groups;
        }
        return rules;
    }

    private static int Read(IDictionary<string, object> row, string key, int fallback, int min, int max)
    {
        int value = NpcWorldJson.Integer(row, key, fallback);
        if (value < min || value > max) throw new InvalidDataException("map." + key + " must be " + min + ".." + max + ": " + value);
        return value;
    }
}
