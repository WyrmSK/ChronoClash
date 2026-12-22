using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;

// remix 8.44 (the user, 14/12): the run's relics (its passive and active treasures) have a rarity and may belong to classes.
// make_remix.py --relic-list writes them from remix/treasures/relics.json into the definition's "treasures" block:
//   "rarity":     { card id: "common" | "rare" | "epic" | "legendary" }  every treasure of the pools, or none at all;
//   "rarityOdds": [ { "fromRound": R, "common": c, "rare": r, "epic": e, "legendary": l } ]  each row sums to 100 and holds
//                 from its round until the next row (the round is the fight just won, as the rewards' round);
//   "classes":    { card id: [ CLASS, ... ] }  a class relic (absent: neutral); the class pools ("passiveByClass") hold it
//                 only for those classes;
//   "fightsOnly": true  relics come only from fights: the shop, the events and the black market sell or give none;
//   "guaranteedRarityAfterElite": "legendary", "guaranteedSlotsAfterElite": 3  (the user, 14/12) the passive treasure offer
//                 an elite win pays has that many slots of that rarity (all 3 of 3 by default of the list; 1 when the count is
//                 absent); with fewer of it left in the class pool, the rest of the slots draw by the round's odds;
//   "guaranteedActiveSlotsAfterElite": 0  the same for the active treasure offer the elite pays (0: the plain odds).
//   "suits": { "chance": 80, "passed": 40, "relics": { card id: { "match": [ RunCardRule, ... ], "share": 25, "must": true,
//                 "always": [ CLASS ] } } }  (remix 8.68) what a passive treasure rewards. From 3 such cards and that share of the deck
//                 on, an offer has one that suits it, `chance` times in 100 (`passed` after one was passed over); with "must" the
//                 deck needs one such card for the treasure to be offered at all, but for the classes of "always".
// An offer of passive or active treasures draws each option's rarity by the round's odds among the rarities that still have
// a treasure to give (a rarity with none left gives its share to the others, in proportion), then a treasure of that rarity.
// Without "rarity" the offers draw as before (every treasure the same). Pure model, no client or engine types.
public sealed class RunRelicRules
{
    public static readonly string[] Rarities = { "common", "rare", "epic", "legendary" };

    public IReadOnlyDictionary<string, string> Rarity = new Dictionary<string, string>(StringComparer.Ordinal);
    public IReadOnlyList<RunRelicOdds> Odds = new RunRelicOdds[0];
    public IReadOnlyDictionary<string, IReadOnlyList<string>> Classes = new Dictionary<string, IReadOnlyList<string>>(StringComparer.Ordinal);
    public bool FightsOnly;
    // The rarity EliteSlots slots of an elite win's passive treasure offer always have; null: none.
    public string EliteRarity;
    public int EliteSlots, EliteActiveSlots;
    // remix 8.68: RunEngine.LeanRelics.
    public IReadOnlyDictionary<string, RunRelicSuit> Suits = new Dictionary<string, RunRelicSuit>(StringComparer.Ordinal);
    public int SuitChance, SuitPassed;

    public bool HasRarity => Rarity.Count > 0;

    // The treasure's rarity, or null when the definition gives none.
    public string RarityOf(string id) => id != null && Rarity.TryGetValue(id, out string tier) ? tier : null;

    // The treasure's classes (empty: neutral).
    public IReadOnlyList<string> ClassesOf(string id) =>
        id != null && Classes.TryGetValue(id, out IReadOnlyList<string> list) ? list : (IReadOnlyList<string>)new string[0];

    public bool IsClassRelic(string id) => ClassesOf(id).Count > 0;

    // The odds of the round (the last row starting at or before it; the first row before any).
    public RunRelicOdds OddsAt(int round)
    {
        RunRelicOdds pick = null;
        foreach (RunRelicOdds row in Odds.OrderBy(o => o.FromRound))
            if (pick == null || row.FromRound <= round) pick = row;
        return pick;
    }

    // Up to count distinct treasures of `pool`, each slot's rarity drawn by the round's odds among the rarities left (in
    // proportion), then a treasure of that rarity. A treasure with no rarity, or a definition without odds, draws as one more
    // "rarity" of weight 0 only when nothing else is left: the plain uniform draw stands in.
    // guaranteed, slots: up to `slots` options (at random places) are of that rarity, as many as the pool still holds (EliteRarity
    // and EliteSlots after an elite); the other options draw by the odds.
    public List<string> Draw(IList<string> pool, int count, int round, Random random, string guaranteed = null, int slots = 0)
    {
        var left = pool.Distinct().ToList();
        var taken = new List<string>();
        var kept = new List<string>();
        if (guaranteed != null)
        {
            var sure = left.Where(id => RarityOf(id) == guaranteed).ToList();
            while (kept.Count < Math.Min(slots, count) && sure.Count > 0)
            {
                string one = sure[random.Next(sure.Count)];
                sure.Remove(one);
                left.Remove(one);
                kept.Add(one);
            }
            count -= kept.Count;
        }
        RunRelicOdds odds = OddsAt(round);
        while (taken.Count < count && left.Count > 0)
        {
            var weights = Rarities.Select(r => left.Any(id => RarityOf(id) == r) ? (odds?.Of(r) ?? 0) : 0).ToArray();
            int total = weights.Sum();
            List<string> bucket;
            if (total <= 0) bucket = left;
            else
            {
                int roll = random.Next(total), i = 0;
                while (roll >= weights[i]) { roll -= weights[i]; i++; }
                bucket = left.Where(id => RarityOf(id) == Rarities[i]).ToList();
            }
            string pick = bucket[random.Next(bucket.Count)];
            taken.Add(pick);
            left.Remove(pick);
        }
        foreach (string one in kept) taken.Insert(random.Next(taken.Count + 1), one);
        return taken;
    }

    internal static RunRelicRules Parse(IDictionary<string, object> treasures, IReadOnlyList<string> passive, IReadOnlyList<string> active,
        IEnumerable<string> classes)
    {
        var rules = new RunRelicRules();
        var all = new HashSet<string>(passive.Concat(active), StringComparer.Ordinal);
        if (treasures.TryGetValue("rarity", out object rarityValue) && rarityValue != null)
        {
            var map = new Dictionary<string, string>(StringComparer.Ordinal);
            foreach (KeyValuePair<string, object> pair in NpcWorldJson.Object(rarityValue))
            {
                if (!all.Contains(pair.Key)) throw new InvalidDataException("treasures.rarity: " + pair.Key + " is not a passive or active treasure.");
                string tier = pair.Value as string;
                if (!Rarities.Contains(tier)) throw new InvalidDataException("treasures.rarity." + pair.Key + ": unknown rarity " + pair.Value);
                map[pair.Key] = tier;
            }
            string missing = all.FirstOrDefault(id => !map.ContainsKey(id));
            if (map.Count > 0 && missing != null) throw new InvalidDataException("treasures.rarity: " + missing + " has no rarity.");
            rules.Rarity = map;
        }
        var odds = new List<RunRelicOdds>();
        foreach (object item in NpcWorldJson.List(treasures, "rarityOdds", false))
        {
            var row = NpcWorldJson.Object(item);
            string unknown = row.Keys.FirstOrDefault(k => k != "fromRound" && !Rarities.Contains(k));
            if (unknown != null) throw new InvalidDataException("treasures.rarityOdds: unknown key \"" + unknown + "\".");
            var entry = new RunRelicOdds { FromRound = NpcWorldJson.Integer(row, "fromRound") };
            foreach (string r in Rarities)
            {
                int value = row.ContainsKey(r) ? NpcWorldJson.Integer(row, r) : 0;
                if (value < 0 || value > 100) throw new InvalidDataException("treasures.rarityOdds: " + r + " out of range.");
                entry.Weights[r] = value;
            }
            if (entry.FromRound < 1) throw new InvalidDataException("treasures.rarityOdds.fromRound must be 1 or more.");
            if (entry.Total != 100) throw new InvalidDataException("treasures.rarityOdds from round " + entry.FromRound + " sums to " + entry.Total + ", not 100.");
            if (odds.Any(o => o.FromRound == entry.FromRound)) throw new InvalidDataException("treasures.rarityOdds: round " + entry.FromRound + " twice.");
            odds.Add(entry);
        }
        if (odds.Count > 0 && rules.Rarity.Count == 0) throw new InvalidDataException("treasures.rarityOdds needs treasures.rarity.");
        rules.Odds = odds.OrderBy(o => o.FromRound).ToList();
        if (treasures.TryGetValue("classes", out object classValue) && classValue != null)
        {
            var known = new HashSet<string>(classes ?? Enumerable.Empty<string>(), StringComparer.Ordinal);
            var map = new Dictionary<string, IReadOnlyList<string>>(StringComparer.Ordinal);
            foreach (KeyValuePair<string, object> pair in NpcWorldJson.Object(classValue))
            {
                if (!all.Contains(pair.Key)) throw new InvalidDataException("treasures.classes: " + pair.Key + " is not a passive or active treasure.");
                var list = NpcWorldJson.Strings(new Dictionary<string, object> { { "c", pair.Value } }, "c").ToList();
                string bad = list.FirstOrDefault(c => !known.Contains(c));
                if (list.Count == 0 || bad != null) throw new InvalidDataException("treasures.classes." + pair.Key + ": unknown class " + bad);
                map[pair.Key] = list.Distinct().ToList();
            }
            rules.Classes = map;
        }
        if (treasures.TryGetValue("suits", out object suitValue) && suitValue != null)
        {
            var row = NpcWorldJson.Object(suitValue);
            rules.SuitChance = RunRemixOptions.Int(row, "chance", 0, 100, "treasures.suits");
            rules.SuitPassed = RunRemixOptions.Int(row, "passed", 0, 100, "treasures.suits");
            var map = new Dictionary<string, RunRelicSuit>(StringComparer.Ordinal);
            foreach (KeyValuePair<string, object> pair in NpcWorldJson.Object(row["relics"]))
            {
                string what = "treasures.suits." + pair.Key;
                if (!passive.Contains(pair.Key)) throw new InvalidDataException(what + ": not a passive treasure.");
                var entry = NpcWorldJson.Object(pair.Value);
                map[pair.Key] = new RunRelicSuit {
                    Match = RunCardMatch.Parse(entry.TryGetValue("match", out object match) ? match : null, what + ".match"),
                    Share = RunRemixOptions.Int(entry, "share", 0, 100, what), Must = NpcWorldJson.Boolean(entry, "must", false),
                    Always = NpcWorldJson.Strings(entry, "always").ToList(),
                };
            }
            rules.Suits = map;
        }
        rules.FightsOnly = NpcWorldJson.Boolean(treasures, "fightsOnly", false);
        if (treasures.TryGetValue("guaranteedRarityAfterElite", out object elite) && elite != null)
        {
            string tier = elite as string;
            if (!Rarities.Contains(tier)) throw new InvalidDataException("treasures.guaranteedRarityAfterElite: unknown rarity " + elite);
            if (rules.Rarity.Count == 0) throw new InvalidDataException("treasures.guaranteedRarityAfterElite needs treasures.rarity.");
            rules.EliteRarity = tier;
            rules.EliteSlots = treasures.ContainsKey("guaranteedSlotsAfterElite") ? NpcWorldJson.Integer(treasures, "guaranteedSlotsAfterElite") : 1;
            if (rules.EliteSlots < 1 || rules.EliteSlots > 3) throw new InvalidDataException("treasures.guaranteedSlotsAfterElite goes from 1 to 3.");
            rules.EliteActiveSlots = treasures.ContainsKey("guaranteedActiveSlotsAfterElite") ? NpcWorldJson.Integer(treasures, "guaranteedActiveSlotsAfterElite") : 0;
            if (rules.EliteActiveSlots < 0 || rules.EliteActiveSlots > 3) throw new InvalidDataException("treasures.guaranteedActiveSlotsAfterElite goes from 0 to 3.");
        }
        else if (treasures.ContainsKey("guaranteedSlotsAfterElite") || treasures.ContainsKey("guaranteedActiveSlotsAfterElite"))
            throw new InvalidDataException("treasures.guaranteedSlotsAfterElite needs guaranteedRarityAfterElite.");
        return rules;
    }
}

// What a passive treasure rewards ("suits").
public sealed class RunRelicSuit
{
    public RunCardMatch Match;
    public int Share;
    public bool Must;
    public IReadOnlyList<string> Always = new string[0];
}

public sealed class RunRelicOdds
{
    public int FromRound;
    public Dictionary<string, int> Weights = new Dictionary<string, int>(StringComparer.Ordinal);
    public int Of(string rarity) => Weights.TryGetValue(rarity, out int value) ? value : 0;
    public int Total => Weights.Values.Sum();
}
