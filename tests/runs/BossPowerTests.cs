using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;

// remix 8.9, stronger bosses by rule: the affix floor (bossAffixes.floor) and the per-round deck upgrade (bossDeckUpgrade),
// on the shipped bosses' decks. Program.Main calls Run with its card lookups and adds the checks to its count.
internal static class BossPowerTests
{
    private static int checks;

    private static void Check(bool condition, string message)
    {
        if (!condition) throw new InvalidOperationException("FAIL: " + message);
        checks++;
    }

    private static void Throws<T>(Action action, string message) where T : Exception
    {
        try { action(); }
        catch (T) { checks++; return; }
        throw new InvalidOperationException("FAIL (no " + typeof(T).Name + "): " + message);
    }

    private static string Read(params string[] parts) => File.ReadAllText(Path.Combine(new[] { AppContext.BaseDirectory }.Concat(parts).ToArray()));

    private const string Floor = "\"floor\": { \"tier\": \"common\", \"fromRound\": 2 }, ";
    private const string Upgrade = "\"bossDeckUpgrade\": { \"swaps\": [0, 2, 3, 4, 5, 6, 8, 10], \"costGain\": [1, 1, 1, 2, 2, 2, 3, 3], \"themeBuckets\": 2 }, ";

    internal static int Run(Func<string, bool> playable, Func<string, bool> labelled, Func<string, IEnumerable<string>> classCards)
    {
        checks = 0;
        AffixFloor();
        DeckUpgrade(playable, labelled, classCards);
        return checks;
    }

    private static RunDefinition WithBossAffixes(string floor)
    {
        string fixture = Read("fixtures", "complete-run.json");
        string block = Program.BossAffixBlock.Replace("\"targets\":", floor + "\"targets\":");
        return RunDefinition.Parse(fixture.Replace("\"version\": 1,", "\"version\": 1, " + Program.AffixBlock + " " + block));
    }

    private static void AffixFloor()
    {
        RunDefinition plain = WithBossAffixes(""), floored = WithBossAffixes(Floor);
        Check(plain.Remix.BossAffixes.FloorTier == null, "boss affix floor: off unless asked");
        Check(floored.Remix.BossAffixes.FloorTier == "common" && floored.Remix.BossAffixes.FloorFromRound == 2, "boss affix floor: parsed");
        Throws<InvalidDataException>(() => WithBossAffixes("\"floor\": { \"tier\": \"shiny\" }, "), "boss affix floor: a tier the affixes do not have");

        RunDefinition shipped = RunDefinition.Parse(Read("data", "runs", "loot-v1.json"));
        RunAffixRules affixRules = floored.Affixes;
        IRunAffixCards cards = RunAffixCards.Engine;
        RunBossAffixRules without = plain.Remix.BossAffixes, with = floored.Remix.BossAffixes;
        int floorEntries = 0;
        foreach (RunBoss boss in shipped.Bosses.Where(b => b.Deck.Count > 0))
            foreach (int round in boss.Rounds.Concat(new[] { 1, 8 }).Distinct())
            {
                string what = "boss affix floor " + boss.Id + " r" + round;
                var budget = without.Draw(affixRules, cards, boss, null, round, 11);
                var draw = with.Draw(affixRules, cards, boss, null, round, 11);
                // The budget's entries are the same with the floor or without; the floor adds free entries only.
                var paid = draw.Affixes.Where(p => draw.Tiers[p.Key] != RunBossAffixRules.Floor).ToList();
                Check(paid.Count == budget.Affixes.Count && draw.Spent == budget.Spent
                    && paid.All(p => budget.Affixes.TryGetValue(p.Key, out var l) && l.SequenceEqual(p.Value) && budget.Tiers[p.Key] == draw.Tiers[p.Key]),
                    what + ": the budget's entries unchanged");
                var free = draw.Affixes.Where(p => draw.Tiers[p.Key] == RunBossAffixRules.Floor).ToList();
                if (round < 2)
                {
                    Check(free.Count == 0, what + ": no floor before its round");
                    continue;
                }
                foreach (var pair in free)
                {
                    string type = cards.TypeOf(pair.Key);
                    Check(pair.Value.Count == 1 && affixRules.Pools[type]["common"].Contains(pair.Value[0]) && cards.CanTake(pair.Key, new string[0], pair.Value[0]),
                        what + ": " + pair.Key + " " + string.Join("+", pair.Value) + " is one valid common affix");
                }
                // Every distinct card that can take a common affix has an entry.
                var bare = boss.Deck.Distinct().Where(id => !draw.Affixes.ContainsKey(id) && cards.TypeOf(id) != null && affixRules.Pools.ContainsKey(cards.TypeOf(id))
                    && affixRules.Pools[cards.TypeOf(id)].TryGetValue("common", out var pool) && pool.Any(a => affixRules.Allowed(cards, id, new string[0], a))).ToList();
                Check(bare.Count == 0, what + ": no card left without an affix (" + string.Join(", ", bare) + ")");
                var again = with.Draw(affixRules, cards, boss, null, round, 11);
                Check(again.Affixes.Count == draw.Affixes.Count && again.Affixes.All(p => draw.Affixes[p.Key].SequenceEqual(p.Value)), what + ": the same for the seed");
                floorEntries += free.Count;
            }
        Check(floorEntries > 0, "boss affix floor: the shipped bosses get floor entries");
        Console.WriteLine("boss affix floor: " + floorEntries + " free common entries on the shipped bosses");
    }

    private static void DeckUpgrade(Func<string, bool> playable, Func<string, bool> labelled, Func<string, IEnumerable<string>> classCards)
    {
        string text = Read("data", "runs", "loot-v1.json");
        // The remix variant (make_remix.py --boss-deck-upgrade) carries its own block: take it out, so "off unless asked"
        // and the blocks below are this test's own.
        if (System.Text.Json.Nodes.JsonNode.Parse(text) is System.Text.Json.Nodes.JsonObject root && root.Remove("bossDeckUpgrade"))
            text = root.ToJsonString(new System.Text.Json.JsonSerializerOptions { WriteIndented = true });
        RunDefinition def = RunDefinition.Parse(text.Replace("\"version\": 1,", "\"version\": 1, " + Upgrade));
        RunBossDeckUpgrade upgrade = def.Remix.BossDeckUpgrade;
        Check(RunDefinition.Parse(text).Remix.BossDeckUpgrade == null, "boss deck upgrade: off unless asked");
        Check(upgrade != null && upgrade.SwapsAt(1) == 0 && upgrade.SwapsAt(8) == 10 && upgrade.SwapsAt(12) == 10 && upgrade.CostGainAt(4) == 2
            && upgrade.ThemeBuckets == 2, "boss deck upgrade: parsed, a round past the list uses the last value");
        Throws<InvalidDataException>(() => RunDefinition.Parse(text.Replace("\"version\": 1,", "\"version\": 1, \"bossDeckUpgrade\": { \"swaps\": [1], \"costGain\": [0] }, ")),
            "boss deck upgrade: a cost gain under 1");
        Throws<InvalidDataException>(() => RunDefinition.Parse(text.Replace("\"version\": 1,", "\"version\": 1, \"bossDeckUpgrade\": { \"swaps\": [1], \"costGain\": [1], \"extra\": 1 }, ")),
            "boss deck upgrade: an unknown key");

        RunAdmission admission = RunAdmission.Evaluate(def, playable, labelled, classCards, RunAffixCards.Engine);
        IRunAffixCards cards = admission.AffixCards;
        var buckets = def.Buckets.Where(b => admission.Buckets.Contains(b.Id)).ToList();
        var filler = new HashSet<string>(buckets.SelectMany(admission.Pool), StringComparer.Ordinal);
        var swapsAt = new int[9];
        int upgraded = 0;
        foreach (RunBoss boss in def.Bosses.Where(b => b.Deck.Count > 0))
        {
            var core = boss.Deck.Distinct().Take(3).ToList();
            Check(upgrade.Apply(def, admission, boss, core, 1, 7) == null, "boss deck upgrade " + boss.Id + ": nothing at round 1");
            for (int round = 2; round <= 8; round++)
            {
                string what = "boss deck upgrade " + boss.Id + " r" + round;
                var deck = upgrade.Apply(def, admission, boss, core, round, 7);
                if (deck == null) continue;
                Check(deck.Count == boss.Deck.Count, what + ": the same size");
                Check(deck.SequenceEqual(upgrade.Apply(def, admission, boss, core, round, 7)), what + ": the same for the seed");
                int changed = 0;
                for (int i = 0; i < deck.Count; i++)
                {
                    if (deck[i] == boss.Deck[i]) continue;
                    changed++;
                    string old = boss.Deck[i], now = deck[i];
                    Check(filler.Contains(old) && !core.Contains(old) && !(boss.Board ?? new string[0]).Contains(old), what + ": " + old + " is filler, not core or board");
                    Check(!boss.Deck.Contains(now) && admission.CanPlay(now), what + ": " + now + " is new and playable");
                    Check(cards.CostOf(now) > cards.CostOf(old) && cards.CostOf(now) <= cards.CostOf(old) + upgrade.CostGainAt(round),
                        what + ": " + old + " (" + cards.CostOf(old) + ") to " + now + " (" + cards.CostOf(now) + ") within the cost gain");
                }
                Check(changed > 0 && changed <= upgrade.SwapsAt(round) && deck.Distinct().Count() - boss.Deck.Distinct().Count() <= changed,
                    what + ": " + changed + " swaps of at most " + upgrade.SwapsAt(round));
                swapsAt[round] += changed;
                upgraded++;
            }
        }
        Check(upgraded > 0, "boss deck upgrade: the shipped bosses get upgraded decks");
        Console.WriteLine("boss deck upgrade: " + upgraded + " upgraded decks; swaps by round 2..8: " + string.Join("/", swapsAt.Skip(2)));
        Check(swapsAt[8] > swapsAt[2], "boss deck upgrade: more swaps in later rounds (" + swapsAt[2] + " at round 2, " + swapsAt[8] + " at round 8)");

        // "keep" (remix 8.10): a boss it names is never upgraded (the midrange finals); the others are as before.
        RunBoss someone = def.Bosses.First(b => b.Deck.Count > 0 && upgrade.Apply(def, admission, b, null, 8, 7) != null);
        RunDefinition keeping = RunDefinition.Parse(text.Replace("\"version\": 1,", "\"version\": 1, "
            + Upgrade.Replace("\"themeBuckets\": 2", "\"themeBuckets\": 2, \"keep\": [\"" + someone.Id + "\"]")));
        RunBossDeckUpgrade kept = keeping.Remix.BossDeckUpgrade;
        Check(kept.Keep.Contains(someone.Id) && upgrade.Keep.Count == 0, "boss deck upgrade keep: parsed");
        Check(kept.Apply(keeping, admission, keeping.Boss(someone.Id), null, 8, 7) == null, "boss deck upgrade keep: " + someone.Id + " keeps its deck");
        RunBoss other = def.Bosses.First(b => b.Id != someone.Id && b.Deck.Count > 0 && upgrade.Apply(def, admission, b, null, 8, 7) != null);
        Check(kept.Apply(keeping, admission, keeping.Boss(other.Id), null, 8, 7).SequenceEqual(upgrade.Apply(def, admission, other, null, 8, 7)),
            "boss deck upgrade keep: " + other.Id + " is upgraded as before");
    }
}
