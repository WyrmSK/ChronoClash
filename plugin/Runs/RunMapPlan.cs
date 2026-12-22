using System;
using System.Collections.Generic;
using System.Linq;

// remix 8.12: the shape of the run map's third layout ("forks", RunMap.cs) and the bosses that stand on it.
//
//   row 0: fight 1 (two bosses)   row 1: fight 2 (two bosses)   then, for each round 3 to the last:
//   a choice row (two visits and an optional fight), and the round's fight row (two bosses; the last round is the final boss alone)
//
// You pick one node of each row and then move to the row ahead, never sideways; every node of a row joins every node of the next.
// The fights of the rows are never skippable. A fight row's two nodes are two different bosses of that round: you pick the one you
// want. Now and then (RunMapRules.EliteChance) one of the two is an elite: a boss of the next tier. A choice row has two visits of
// different kinds (a shop, a lab, an event) and an optional fight, a boss like the ones of the fight to come. The whole map, bosses
// included, is a function of the definition and the seed: nothing on it moves or is drawn again while the run goes on, and no boss
// stands twice on it.
public static class RunMapPlan
{
    // The rows of a run drawn from the bosses of each round. `tier(round)`: the bosses of that round, in a fixed order, each with its
    // family (a boss of a family is never drawn once another of it stands on the map). Pure in the seed. `report` hears about every
    // round that ran out of bosses and borrowed a neighbouring tier. An elite takes the tier `rules.EliteTierBonus` rounds up.
    // `version` (the layout's) 6 and up: a fight row may hold an enhanced boss (rules.EnhancedChance), drawn on a generator of its own
    // so the elites and the bosses are the ones the same seed draws without it; the enhanced one is the boss its slot would have had.
    // 8 and up: no elite when rules.Elites is off, and with rules.EnhancedMax the rows with an enhanced boss are drawn for the whole
    // map, rules.EnhancedMin to EnhancedMax of them (EnhancedRows).
    public static void Draw(IReadOnlyList<RunMapRowPlan> rows, int rounds, long seed, RunMapRules rules, Func<int, IReadOnlyList<RunMapBossRef>> tier,
        Action<string> report = null, int version = RunMapLayout.CurrentVersion)
    {
        const long PlanDraw = 0x504C414E, EnhancedDraw = 0x454E4843;
        var usedIds = new HashSet<string>(StringComparer.Ordinal);
        var usedFamilies = new HashSet<string>(StringComparer.Ordinal);
        // The power groups on the map already; null on a layout before they counted.
        var usedPowers = version >= RunMapLayout.PowersVersion ? new HashSet<string>(StringComparer.Ordinal) : null;
        bool counted = version >= RunMapLayout.ElitesOffVersion && rules.EnhancedMax > 0;
        HashSet<int> enhancedRows = counted ? EnhancedRows(rows, rounds, rules, new Random(StableSeed.Derive(seed, -1, EnhancedDraw))) : null;
        for (int r = 0; r < rows.Count; r++)
        {
            RunMapRowPlan row = rows[r];
            var random = new Random(StableSeed.Derive(seed, r, PlanDraw));
            // An elite: one fight row in `chance`, from its first round, never the first row or the final boss's.
            int elite = -1;
            if (!row.Choice && row.Round >= rules.EliteFirstRound && row.Round < rounds && row.Slots.Count == 2)
            {
                bool rolled = random.Next(100) < rules.EliteChance;
                int slot = random.Next(2);
                if (rolled && (rules.Elites || version < RunMapLayout.ElitesOffVersion)) elite = slot;
            }
            // An enhanced boss: the same, on a row with no elite.
            int enhanced = -1;
            if (version >= RunMapLayout.RotationVersion && MayBeEnhanced(row, rounds, rules))
            {
                var roll = new Random(StableSeed.Derive(seed, r, EnhancedDraw));
                bool rolled = roll.Next(100) < rules.EnhancedChance;
                if (counted) rolled = enhancedRows.Contains(r);
                int slot = roll.Next(2);
                if (rolled && elite < 0) enhanced = slot;
            }
            for (int s = 0; s < row.Slots.Count; s++)
            {
                RunMapSlot slot = row.Slots[s];
                if (slot.Kind != RunMapKind.Fight && slot.Kind != RunMapKind.FinalBoss && slot.Kind != RunMapKind.Optional) continue;
                string boss = null;
                bool isElite = false;
                var rowIds = row.Slots.Where(x => x.Boss != null).Select(x => x.Boss).ToList();
                // An elite is of the tier above and never borrows a lower one: when that tier has no boss left the slot stays plain.
                if (s == elite)
                {
                    boss = Pick(row.Round + rules.EliteTierBonus, rounds, tier, usedIds, usedFamilies, usedPowers, random, report, "row " + r + " slot " + s, rowIds, strict: true);
                    isElite = boss != null;
                }
                if (boss == null) boss = Pick(row.Round, rounds, tier, usedIds, usedFamilies, usedPowers, random, report, "row " + r + " slot " + s, rowIds);
                if (boss == null) continue;
                slot.Boss = boss;
                if (isElite) slot.Kind = RunMapKind.Elite;
                else if (s == enhanced) slot.Kind = RunMapKind.Enhanced;
            }
        }
    }

    // A fight row that can hold an enhanced boss: from its first round to the one before the final boss, of two bosses.
    private static bool MayBeEnhanced(RunMapRowPlan row, int rounds, RunMapRules rules) =>
        !row.Choice && row.Round >= rules.EnhancedFirstRound && row.Round < rounds && row.Slots.Count == 2;

    // The rows of the map with an enhanced boss, EnhancedMin to EnhancedMax of them (layout 8, remix 8.53).
    private static HashSet<int> EnhancedRows(IReadOnlyList<RunMapRowPlan> rows, int rounds, RunMapRules rules, Random random)
    {
        var left = Enumerable.Range(0, rows.Count).Where(r => MayBeEnhanced(rows[r], rounds, rules)).ToList();
        var picked = new HashSet<int>();
        for (int count = rules.EnhancedMin + random.Next(rules.EnhancedMax - rules.EnhancedMin + 1); picked.Count < count && left.Count > 0;)
        {
            int at = random.Next(left.Count);
            picked.Add(left[at]);
            left.RemoveAt(at);
        }
        return picked;
    }

    // A boss of the round's tier no other node holds (and, when it can, of a family and a power none holds); a tier that ran out borrows the
    // nearest one that has one. Null: no boss at all.
    private static string Pick(int round, int rounds, Func<int, IReadOnlyList<RunMapBossRef>> tier, HashSet<string> usedIds, HashSet<string> usedFamilies,
        HashSet<string> usedPowers, Random random, Action<string> report, string where, IReadOnlyCollection<string> rowIds, bool strict = false)
    {
        for (int distance = 0; distance < (strict ? 1 : Math.Max(2, rounds + 1)); distance++)
            foreach (int candidateRound in distance == 0 ? new[] { round } : new[] { round - distance, round + distance })
            {
                if (candidateRound < 1 || candidateRound > rounds) continue;
                var all = tier(candidateRound).Where(b => !usedIds.Contains(b.Id)).ToList();
                var fresh = all.Where(b => !usedFamilies.Contains(b.Family)).ToList();
                // Of those, one whose power is new to the map; with none left, the family rule alone.
                var newPower = usedPowers == null ? fresh : fresh.Where(b => b.Power == null || !usedPowers.Contains(b.Power)).ToList();
                if (newPower.Count > 0) fresh = newPower;
                else if (fresh.Count > 0) report?.Invoke("Run map: " + where + " repeats a Hero Power of round " + round);
                var from = fresh.Count > 0 ? fresh : all;
                if (from.Count == 0) continue;
                RunMapBossRef boss = Weighted(from, random);
                usedIds.Add(boss.Id);
                usedFamilies.Add(boss.Family);
                if (boss.Power != null) usedPowers?.Add(boss.Power);
                if (candidateRound != round) report?.Invoke("Run map: " + where + " needed a boss of round " + round + " and used one of round " + candidateRound + " (" + boss.Id + ")");
                else if (fresh.Count == 0) report?.Invoke("Run map: " + where + " repeats a boss family of round " + round + " (" + boss.Id + ")");
                return boss.Id;
            }
        if (strict) return null;
        // Every boss of every tier is on the map already (a small definition): one stands twice, and the log says so.
        for (int distance = 0; distance < Math.Max(2, rounds + 1); distance++)
            foreach (int candidateRound in distance == 0 ? new[] { round } : new[] { round - distance, round + distance })
            {
                if (candidateRound < 1 || candidateRound > rounds) continue;
                var all = tier(candidateRound).Where(b => !rowIds.Contains(b.Id)).ToList();
                if (all.Count == 0) all = tier(candidateRound).ToList();
                if (all.Count == 0) continue;
                RunMapBossRef boss = Weighted(all, random);
                report?.Invoke("Run map: " + where + " has no boss left (every one stands on the map): " + boss.Id + " of round " + candidateRound + " stands twice");
                return boss.Id;
            }
        return null;
    }

    private static RunMapBossRef Weighted(IReadOnlyList<RunMapBossRef> from, Random random)
    {
        if (from.Select(b => b.Weight).Distinct().Count() == 1) return from[random.Next(from.Count)];
        int roll = random.Next(from.Sum(b => b.Weight));
        foreach (RunMapBossRef boss in from)
        {
            if (roll < boss.Weight) return boss;
            roll -= boss.Weight;
        }
        return from[from.Count - 1];
    }
}

// A boss as the plan sees it: its id, family, power group and draw weight.
public sealed class RunMapBossRef
{
    public string Id, Family;
    // The group of bosses whose Hero Power does the same (RunMapRules.SamePower); null: none.
    public string Power;
    public int Weight = 1;
}
