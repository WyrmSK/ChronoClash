using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;

// remix 8.13, the run map's third layout ("forks", plugin/Runs/RunMap.cs, RunMapPlan.cs, RunMapRules.cs, RunEngineMap.cs): two bosses to pick
// from in every fight row, a choice row between them (two visits and an optional fight), elites, bosses that stand once on the map.
// Program.Main calls Run with its card lookups and adds the checks to its count.
internal static class RunMapForksTests
{
    private static int checks;

    private static void Check(bool condition, string message)
    {
        if (!condition) throw new InvalidOperationException("FAIL: run map forks: " + message);
        checks++;
    }

    private static void Throws<T>(Action action, string message) where T : Exception
    {
        try { action(); }
        catch (T) { checks++; return; }
        throw new InvalidOperationException("FAIL: run map forks: " + message + " (no " + typeof(T).Name + ")");
    }

    private static string Read(params string[] parts) => File.ReadAllText(Path.Combine(new[] { AppContext.BaseDirectory }.Concat(parts).ToArray()));

    // The boss counts of each round of the shipped definition (47 bosses over 8 rounds): the real data's tiers.
    private static readonly int[] TierSizes = { 3, 6, 6, 15, 15, 16, 14, 5 };

    private static IReadOnlyList<RunMapBossRef> Tier(int round) =>
        round < 1 || round > TierSizes.Length ? (IReadOnlyList<RunMapBossRef>)new RunMapBossRef[0]
            : Enumerable.Range(0, TierSizes[round - 1]).Select(i => new RunMapBossRef { Id = "r" + round + "-" + i, Family = "f" + round + "-" + i, Weight = 4 }).ToList();

    // The layout the shape checks below pin (remix 8.19's: an optional fight on every choice row); layout 7's are MapVisits839's.
    private const int V6 = RunMapLayout.RotationVersion;

    private static int RoundOf(string boss) => int.Parse(boss.Substring(1, boss.IndexOf('-') - 1));

    internal static int Run(Func<string, bool> playable, Func<string, bool> labelled, Func<string, IEnumerable<string>> classCards)
    {
        checks = 0;

        // ---- The shape: a fixed pattern of rows, every node to every node of the next ----
        var shape = RunMapLayout.Shape(8, round => new[] { RunMapKind.Shop, RunMapKind.Lab }, V6);
        Check(shape.Count == 14 && shape.Count == 2 * 8 - 2, "eight rounds are fourteen rows");
        Check(shape[0].Round == 1 && shape[1].Round == 2 && shape.Take(2).All(r => !r.Choice && r.Slots.All(s => s.Kind == RunMapKind.Fight)) && shape[0].Slots.Count == 1 && shape[1].Slots.Count == 2,
            "the first row is a single boss, the second a fight with two");
        var shape3 = RunMapLayout.Shape(8, round => new[] { RunMapKind.Shop, RunMapKind.Lab }, 3);
        Check(shape3.Count == 14 && shape3.Take(2).All(r => !r.Choice && r.Slots.Count == 2 && r.Slots.All(s => s.Kind == RunMapKind.Fight)), "the third layout keeps two bosses on its first two rows");
        for (int round = 3; round <= 8; round++)
        {
            RunMapRowPlan choiceRow = shape[2 * (round - 2)], fight = shape[2 * (round - 2) + 1];
            Check(choiceRow.Choice && choiceRow.Round == round && choiceRow.Slots.Select(s => s.Kind).SequenceEqual(new[] { RunMapKind.Shop, RunMapKind.Optional, RunMapKind.Lab }),
                "the choice row before round " + round + " is two visits with the optional fight between them");
            Check(!fight.Choice && fight.Round == round && (round == 8 ? fight.Slots.Select(s => s.Kind).SequenceEqual(new[] { RunMapKind.FinalBoss }) : fight.Slots.Count == 2 && fight.Slots.All(s => s.Kind == RunMapKind.Fight)),
                "round " + round + " is a fight row: " + (round == 8 ? "the final boss alone" : "two bosses"));
        }
        var sameKind = RunMapLayout.Shape(4, round => new[] { RunMapKind.Event, RunMapKind.Event, RunMapKind.Shop }, V6);
        Check(sameKind[2].Slots.Select(s => s.Kind).SequenceEqual(new[] { RunMapKind.Event, RunMapKind.Optional, RunMapKind.Shop }), "two visits of a row are of different kinds");
        Check(RunMapLayout.Shape(4, round => new RunMapKind[0], V6)[2].Slots.Select(s => s.Kind).SequenceEqual(new[] { RunMapKind.Optional }), "with nothing to visit the row is the optional fight alone");
        Check(RunMapLayout.Shape(1, round => new RunMapKind[0], V6).Count == 1 && RunMapLayout.Shape(2, round => new RunMapKind[0], V6).Count == 2, "a run of one round is the final boss, of two the two");

        RunMapLayout built = RunMapLayout.Build(8, round => new[] { RunMapKind.Shop, RunMapKind.Lab, RunMapKind.Event }, 3);
        Check(built.Version == 3 && built.Rows == 14 && built.Nodes.Select(n => n.Id).SequenceEqual(built.Nodes.OrderBy(n => n.Row).ThenBy(n => n.Id).Select(n => n.Id))
            && built.Nodes.Select(n => n.Id).Distinct().Count() == built.Nodes.Count, "the third layout has fourteen rows and ids that rise with the row");
        Check(built.Nodes.All(n => built.Nodes.Count(m => m.Row == n.Row) <= 3 && n.Children.Count <= 3), "no row has more than three nodes, no node more than three edges");
        Check(built.Nodes.Where(n => n.Row + 1 < built.Rows).All(n => n.Children.OrderBy(c => c).SequenceEqual(built.Nodes.Where(m => m.Row == n.Row + 1).Select(m => m.Id).OrderBy(c => c)))
            && built.Nodes.Where(n => n.Row + 1 == built.Rows).All(n => n.Children.Count == 0), "every node joins every node of the next row, and only those");
        Check(built.Nodes.Count(n => n.Kind == RunMapKind.FinalBoss) == 1 && built.Nodes.Single(n => n.Kind == RunMapKind.FinalBoss).Row == 13, "the final boss is alone on the last row");

        // ---- The fourth layout ("paths"): a node leads only to the nodes beside it, and no two edges cross ----
        RunMapLayout paths = RunMapLayout.Build(8, round => new[] { RunMapKind.Shop, RunMapKind.Lab, RunMapKind.Event }, 4);
        Check(paths.Version == 4 && paths.Rows == 14 && paths.Nodes.Count(n => n.Row == 0) == 1 && paths.Nodes.Count(n => n.Row == 1) == 2, "the fourth layout starts with a single boss, then two");
        List<RunMapNode> RowOf(RunMapLayout l, int r) => l.Nodes.Where(n => n.Row == r).OrderBy(n => n.Id).ToList();
        bool crossed = false, orphan = false, wrongRow = false;
        for (int r = 0; r + 1 < paths.Rows; r++)
        {
            List<RunMapNode> here = RowOf(paths, r), next = RowOf(paths, r + 1);
            var edges = here.SelectMany(n => n.Children.Select(c => new { From = here.IndexOf(n), To = next.FindIndex(m => m.Id == c) })).ToList();
            wrongRow |= edges.Any(edge => edge.To < 0);
            crossed |= edges.Any(a => edges.Any(b => a.From < b.From && a.To > b.To));
            orphan |= next.Any(m => here.All(n => !n.Children.Contains(m.Id))) || here.Any(n => n.Children.Count == 0);
        }
        Check(!crossed && !orphan && !wrongRow && paths.Nodes.All(n => n.Children.Count <= 2 || n.Row == 0), "edges go to the next row only, never cross, and every node is reached and leads on");
        List<RunMapNode> fight2 = RowOf(paths, 1), choice3 = RowOf(paths, 2), fight3 = RowOf(paths, 3);
        Check(RowOf(paths, 0)[0].Children.SequenceEqual(fight2.Select(n => n.Id)), "the first boss leads to both bosses of the next row");
        Check(fight2[0].Children.SequenceEqual(new[] { choice3[0].Id, choice3[1].Id }) && fight2[1].Children.SequenceEqual(new[] { choice3[1].Id, choice3[2].Id }),
            "the left boss leads to the left visit or the optional fight, the right one to the optional fight or the right visit");
        Check(choice3[0].Children.SequenceEqual(new[] { fight3[0].Id }) && choice3[1].Children.SequenceEqual(fight3.Select(n => n.Id)) && choice3[2].Children.SequenceEqual(new[] { fight3[1].Id }),
            "a visit leads to the boss on its side, the optional fight to either");
        Check(paths.Reachable(new[] { fight2[0].Id }).SetEquals(paths.Nodes.Where(n => n.Row >= 2).Select(n => n.Id).Where(id => id != choice3[2].Id).Concat(new[] { fight2[0].Id })),
            "from the left boss every node ahead but the right visit of the next row can still be reached");
        Check(paths.Reachable(new[] { RowOf(paths, 0)[0].Id, fight2[0].Id, choice3[0].Id }).Contains(fight3[0].Id) && !paths.Reachable(new[] { RowOf(paths, 0)[0].Id, fight2[0].Id, choice3[0].Id }).Contains(fight3[1].Id),
            "a visit taken commits the way to the boss on its side");
        Check(RunMapLayout.Fits(40, 3) && !RunMapLayout.Fits(41, 3) && !RunMapLayout.Fits(0, 3) && RunMapLayout.Fits(20, 3) && !RunMapLayout.Fits(20, 2), "the third layout has no ten-row limit");
        Check(Enumerable.Range(0, 14).Select(r => RunMapLayout.WindowStart(r, 14)).SequenceEqual(new[] { 0, 0, 1, 2, 3, 4, 4, 4, 4, 4, 4, 4, 4, 4 })
            && RunMapLayout.WindowStart(5, 10) == 0 && RunMapLayout.WindowStart(3, 12) == 2, "the client's ten rows follow the row to play and stop at the map's ends");

        // ---- The bosses: drawn from the seed, none twice, elites by the rules ----
        var rules = new RunMapRules();
        Check(rules.EliteChance == 33 && rules.EliteFirstRound == 2 && rules.EliteTierBonus == 1 && rules.EliteGoldPercent == 150 && rules.EliteRelic && rules.OptionalGoldPercent == 60 && rules.OptionalHealth == 0
            && rules.OptionalRewards.SequenceEqual(new[] { RunRewardKind.LootPick }), "the rules have the shipped numbers when the definition has no block");
        int elites = 0, eligible = 0, fallbacks = 0;
        for (long seed = 1; seed <= 300; seed++)
        {
            var rows = RunMapLayout.Shape(8, round => new[] { RunMapKind.Shop, RunMapKind.Lab }, V6);
            var notes = new List<string>();
            RunMapPlan.Draw(rows, 8, seed, rules, Tier, notes.Add);
            var bosses = rows.SelectMany(r => r.Slots).Where(s => s.Boss != null).Select(s => s.Boss).ToList();
            Check(bosses.Count == 20 && bosses.Distinct().Count() == bosses.Count, "no boss stands twice on a map (seed " + seed + ")");
            Check(rows.All(r => r.Slots.Where(s => s.Kind == RunMapKind.Fight || s.Kind == RunMapKind.Elite || s.Kind == RunMapKind.FinalBoss || s.Kind == RunMapKind.Optional).All(s => s.Boss != null)), "every fight has a boss");
            for (int r = 0; r < rows.Count; r++)
            {
                var row = rows[r];
                int eliteCount = row.Slots.Count(s => s.Kind == RunMapKind.Elite);
                Check(eliteCount <= 1, "at most one elite in a row (seed " + seed + ")");
                if (!row.Choice && row.Round >= 2 && row.Round < 8) eligible++;
                foreach (RunMapSlot slot in row.Slots.Where(s => s.Boss != null))
                {
                    int tier = RoundOf(slot.Boss);
                    if (slot.Kind == RunMapKind.Elite)
                    {
                        elites++;
                        Check(row.Round >= 2 && row.Round < 8 && !row.Choice && tier == row.Round + 1, "an elite is a boss of the next tier, never in round 1 or the final row (seed " + seed + ")");
                    }
                    else if (tier != row.Round) fallbacks++;
                }
            }
            var again = RunMapLayout.Shape(8, round => new[] { RunMapKind.Shop, RunMapKind.Lab }, V6);
            RunMapPlan.Draw(again, 8, seed, rules, Tier);
            Check(again.SelectMany(r => r.Slots).Select(s => s.Boss + s.Kind).SequenceEqual(rows.SelectMany(r => r.Slots).Select(s => s.Boss + s.Kind)), "the same seed draws the same map (seed " + seed + ")");
        }
        double share = elites / (double)eligible;
        Check(share > 0.28 && share < 0.38, "about one fight row in three offers an elite (" + share.ToString("0.00") + ")");
        var none = RunMapLayout.Shape(8, round => new RunMapKind[0], V6);
        RunMapPlan.Draw(none, 8, 7, new RunMapRules { EliteChance = 0 }, Tier);
        Check(none.SelectMany(r => r.Slots).All(s => s.Kind != RunMapKind.Elite), "at chance 0 there are no elites");
        var always = RunMapLayout.Shape(8, round => new RunMapKind[0], V6);
        RunMapPlan.Draw(always, 8, 7, new RunMapRules { EliteChance = 100 }, Tier);
        Check(always.Where(r => !r.Choice && r.Round >= 2 && r.Round < 8).All(r => r.Slots.Count(s => s.Kind == RunMapKind.Elite) == 1)
            && always.Where(r => r.Round == 1 || r.Round == 8).All(r => r.Slots.All(s => s.Kind != RunMapKind.Elite)), "at chance 100 every fight row but the first and the last has one elite");
        // A tier that runs out borrows the nearest, and the log says so; a map with fewer bosses than nodes repeats rather than leave a node empty.
        var smallNotes = new List<string>();
        var small = RunMapLayout.Shape(3, round => new RunMapKind[0], V6);
        RunMapPlan.Draw(small, 3, 5, new RunMapRules { EliteChance = 0 }, round => round == 1 ? Tier(1) : round == 2 ? Tier(2).Take(1).ToList() : Tier(3).Take(1).ToList(), smallNotes.Add);
        Check(small.SelectMany(r => r.Slots).All(s => s.Boss != null) && smallNotes.Count > 0 && smallNotes.Any(n => n.Contains("used one of round") || n.Contains("stands twice")), "a tier that ran out borrows a neighbour (or repeats) and says so");
        Check(small[1].Slots.Select(s => s.Boss).Distinct().Count() == 2, "the two bosses of a fight row are different while any boss is left");

        // ---- The rules block ----
        string fixture = Read("fixtures", "complete-run.json");
        string head = "\"version\": 1, \"rerollsPerOffer\": 1, \"tripleMerge\": true, " + Program.LegendaryBlock + " " + Program.ShopBlock + " " + Program.LabBlock + " ";
        RunDefinition Def(string events) =>
            RunDefinition.Parse(Program.WithLabRounds(Program.WithShopRounds(fixture)).Replace("\"version\": 1,", head + events));
        RunEngine Engine(RunDefinition definition) => new RunEngine(RunAdmission.Evaluate(definition, playable, labelled, classCards, RunAffixCards.Engine),
            allowIncomplete: true) { MapRuns = true };
        RunDefinition plain = Def("\"events\": { \"chance\": 100 }, "), elite = Def("\"events\": { \"chance\": 100 }, \"map\": { \"eliteChance\": 100, \"optionalHealth\": 5, \"optionalGoldPercent\": 50 }, "
            + "\"bossGolden\": [{ \"fromRound\": 3, \"cards\": 2 }], ");
        Check(plain.Remix.Map.EliteChance == 33 && elite.Remix.Map.EliteChance == 100 && elite.Remix.Map.OptionalHealth == 5 && elite.Remix.Map.OptionalGoldPercent == 50 && elite.Remix.Map.EliteGoldPercent == 150, "a map block changes only the numbers it names");
        Throws<InvalidDataException>(() => Def("\"map\": { \"eliteChanse\": 5 }, "), "a misspelt key is refused");
        Throws<InvalidDataException>(() => Def("\"map\": { \"eliteChance\": 101 }, "), "a chance over 100 is refused");
        Throws<InvalidDataException>(() => Def("\"map\": { \"optionalRewards\": [\"Shop\"] }, "), "a store is not a reward of a fight");

        // ---- The run on the map ----
        RunEngine engine = Engine(plain), eliteEngine = Engine(elite);
        long Seed = 101;
        RunState start = Settled(engine, engine.Start("MAGE", "HERO_08", Seed));
        RunMapLayout layout = engine.MapLayout(start);
        int rounds = plain.Rounds.Count;
        Check(start.Remix.Map && start.Remix.MapVersion == RunMapLayout.CurrentVersion && layout.Version == RunMapLayout.CurrentVersion && layout.Rows == 2 * rounds - 2,
            "a new run is on the newest layout (the fourth's map, its visits drawn)");
        Check(engine.PreviewFirstBoss(Seed) == layout.Nodes.First(n => n.Row == 0).Boss && start.BossesFought[0] == layout.Nodes.First(n => n.Row == 0).Boss, "the first boss shown is the first node's");
        Check(layout.Nodes.Where(n => n.IsFight).All(n => n.Boss != null && plain.Boss(n.Boss) != null), "every fight node of a run stands for one of the definition's bosses");
        var states = engine.MapStates(start);
        Check(layout.Nodes.Where(n => n.Row == 0).All(n => states[n.Id] == RunMapNodeState.Unlocked) && layout.Nodes.Where(n => n.Row > 0).All(n => states[n.Id] == RunMapNodeState.Locked)
            && !engine.MapFightOpen(start) && layout.Nodes.Count(n => n.Row == 0) == 1, "at the start the first row is open, a single boss, and nothing is picked");
        Throws<InvalidOperationException>(() => engine.ResolveFight(start, RunFightResult.Won), "a result needs a fight picked on the map");
        Throws<InvalidOperationException>(() => engine.SelectMapFight(start, layout.Nodes.First(n => n.Row == 1).Id), "a fight of a later row is not open");
        Throws<InvalidOperationException>(() => engine.VisitMapNode(start, layout.Nodes.First(n => n.IsVisit).Id), "a visit of a later row is not open");

        RunMapNode first = layout.Nodes.Single(n => n.Row == 0);
        engine.SelectMapFight(start, first.Id);
        Check(start.NextBoss == first.Boss && start.BossesFought.Last() == first.Boss && start.Remix.MapFightNode == first.Id && start.Remix.MapPath.SequenceEqual(new[] { first.Id }) && engine.MapFightOpen(start)
            && engine.MapFight(start).Id == first.Id, "picking a boss makes it the fight to play");
        states = engine.MapStates(start);
        Check(states[first.Id] == RunMapNodeState.Unlocked && layout.Nodes.Where(n => n.Row == 0 && n != first).All(n => states[n.Id] == RunMapNodeState.Blocked) && layout.Nodes.Where(n => n.Row == 1).All(n => states[n.Id] == RunMapNodeState.Locked),
            "the boss picked is the one open, its row's other is passed, the next row waits");
        Throws<InvalidOperationException>(() => engine.SelectMapFight(start, layout.Nodes.First(n => n.Row == 1).Id), "no second fight while one is picked");
        RunState copy = start.Clone();
        Check(copy.Remix.MapPath.SequenceEqual(start.Remix.MapPath) && copy.Remix.MapFightNode == first.Id && engine.MapStates(copy).All(p => states[p.Key] == p.Value), "a copy keeps the way taken and the fight picked");
        RunEncounter encounter = engine.NextEncounter(start);
        Check(encounter.Boss.Id == first.Boss && encounter.Round == 1, "the encounter is the boss picked");
        int gold = start.Remix.Balance(RunCurrency.Gold);
        engine.ResolveFight(start, RunFightResult.Won);
        Check(start.BossesDefeated == 1 && start.Defeated.SequenceEqual(new[] { first.Boss }) && start.Remix.MapFightNode == 0 && start.Remix.Balance(RunCurrency.Gold) == gold + plain.Remix.Shop.GoldFor(1)
            && start.NextBoss != null, "a win counts its round and pays its gold, and the run still has a boss to show");
        Check(!start.PendingRewards.Any(k => k == RunRewardKind.Shop || k == RunRewardKind.Lab || k == RunRewardKind.Event), "a win offers no store (they are nodes of the map)");
        while (start.Offer != null) engine.Choose(start, 0);
        states = engine.MapStates(start);
        Check(states[first.Id] == RunMapNodeState.Complete && layout.Nodes.Where(n => n.Row == 1).All(n => states[n.Id] == RunMapNodeState.Unlocked), "after the win the next row is open and the one won is done");

        // Row 1 (round 2), then the choice row before round 3: a visit, the optional fight, the other visit.
        engine.SelectMapFight(start, layout.Nodes.First(n => n.Row == 1).Id);
        engine.ResolveFight(start, RunFightResult.Won);
        while (start.Offer != null) engine.Choose(start, 0);
        var choice = layout.Nodes.Where(n => n.Row == 2).OrderBy(n => n.Id).ToList();
        states = engine.MapStates(start);
        Check(states[choice[0].Id] == RunMapNodeState.Unlocked && states[choice[1].Id] == RunMapNodeState.Unlocked && states[choice[2].Id] == RunMapNodeState.Blocked,
            "after the left boss the left visit and the optional fight are open, the right visit is out of reach");
        Throws<InvalidOperationException>(() => engine.VisitMapNode(start.Clone(), choice[2].Id), "a node out of reach is refused");
        Check(choice.Count == 3 && choice.Count(n => n.IsVisit) == 2 && choice.Count(n => n.Kind == RunMapKind.Optional) == 1 && choice.Where(n => n.IsVisit).Select(n => n.Kind).Distinct().Count() == 2, "the choice row has two visits of different kinds and an optional fight");
        RunMapNode optional = choice.Single(n => n.Kind == RunMapKind.Optional);
        Check(RoundOf2(plain, optional.Boss) && optional.Round == 3, "the optional fight's boss is of the round to come");
        RunMapNode visit = choice.First(n => n.IsVisit);
        // The optional fight first (a separate copy), to see what it pays and that it is no round.
        RunState viaOptional = start.Clone();
        int goldBefore = viaOptional.Remix.Balance(RunCurrency.Gold), healthBefore = engine.PlayerHealth(viaOptional);
        engine.SelectMapFight(viaOptional, optional.Id);
        Check(viaOptional.NextBoss == optional.Boss && engine.NextEncounter(viaOptional).Round == 3, "the optional fight is a boss of round 3");
        engine.ResolveFight(viaOptional, RunFightResult.Won);
        Check(viaOptional.BossesDefeated == 2 && viaOptional.Defeated.Count == 2 && viaOptional.Remix.OptionalWins == 1 && viaOptional.Remix.MapFightNode == 0 && viaOptional.Round == 3, "the optional fight is no round");
        Check(viaOptional.Remix.Balance(RunCurrency.Gold) == goldBefore + plain.Remix.Shop.GoldFor(2) * 60 / 100, "it pays the share of the round's gold the rules say");
        Check(viaOptional.Offer?.Kind == RunRewardKind.LootPick, "the loot pick is offered");
        Check(engine.PlayerHealth(viaOptional) == healthBefore, "no max Health by default");
        while (viaOptional.Offer != null) engine.Choose(viaOptional, 0);
        states = engine.MapStates(viaOptional);
        Check(states[optional.Id] == RunMapNodeState.Complete && choice.Where(n => n != optional).All(n => states[n.Id] == RunMapNodeState.Blocked)             // Layout 6: the optional fight may stand at a side of its row (remix 8.19), so it opens the fights it joins, at least one.
            && optional.Children.Count > 0 && layout.Nodes.Where(n => n.Row == 3 && optional.Children.Contains(n.Id)).All(n => states[n.Id] == RunMapNodeState.Unlocked),
            "after the optional fight the choice row is passed and the fight row is open");
        Check(viaOptional.NextBoss == layout.Nodes.First(n => n.Row == 3).Boss && viaOptional.BossesFought.Last() == viaOptional.NextBoss, "the run shows the fight row's boss meanwhile");
        RunState healthRun = Settled(eliteEngine, eliteEngine.Start("MAGE", "HERO_08", Seed));
        while (healthRun.BossesDefeated < 2)
        {
            RunMapLayout hl = eliteEngine.MapLayout(healthRun);
            eliteEngine.SelectMapFight(healthRun, hl.Nodes.First(n => n.Row == healthRun.Remix.MapPath.Count).Id);
            eliteEngine.ResolveFight(healthRun, RunFightResult.Won);
            while (healthRun.Offer != null) eliteEngine.Choose(healthRun, 0);
        }
        int hp = eliteEngine.PlayerHealth(healthRun);
        eliteEngine.SelectMapFight(healthRun, eliteEngine.MapLayout(healthRun).Nodes.Single(n => n.Row == 2 && n.Kind == RunMapKind.Optional).Id);
        eliteEngine.ResolveFight(healthRun, RunFightResult.Won);
        Check(eliteEngine.PlayerHealth(healthRun) == hp + 5, "an optional win adds the max Health the rules name");

        // A visit instead: it opens its offer, the row is passed, the fight row opens once it is left.
        RunState viaVisit = start.Clone();
        engine.VisitMapNode(viaVisit, visit.Id);
        Check(viaVisit.Remix.MapPath.Last() == visit.Id && viaVisit.Remix.MapVisits.SequenceEqual(new[] { visit.Id }) && viaVisit.Offer != null && !engine.MapFightOpen(viaVisit), "a visit opens its offer");
        Throws<InvalidOperationException>(() => engine.SelectMapFight(viaVisit, layout.Nodes.First(n => n.Row == 3).Id), "no fight while the visit is open");
        Throws<InvalidOperationException>(() => engine.VisitMapNode(viaVisit, choice.First(n => n.IsVisit && n != visit).Id), "a second node of the row is refused");
        Leave(engine, viaVisit);
        states = engine.MapStates(viaVisit);
        var fightRow = layout.Nodes.Where(n => n.Row == 3).OrderBy(n => n.Id).ToList();
        // Layout 6 moves the optional fight within its row (remix 8.19), so the visit may stand at a side or in the middle: it opens
        // the bosses it joins, and only those.
        var joined = fightRow.Where(n => visit.Children.Contains(n.Id)).ToList();
        var apart = fightRow.Where(n => !visit.Children.Contains(n.Id)).ToList();
        Check(states[visit.Id] == RunMapNodeState.Complete && choice.Where(n => n != visit).All(n => states[n.Id] == RunMapNodeState.Blocked)
            && joined.Count > 0 && joined.All(n => states[n.Id] == RunMapNodeState.Unlocked) && apart.All(n => states[n.Id] == RunMapNodeState.Blocked)
            && viaVisit.NextBoss == joined[0].Boss, "leaving a visit opens the bosses it joins only");
        if (apart.Count > 0)
            Throws<InvalidOperationException>(() => engine.SelectMapFight(viaVisit.Clone(), apart[0].Id), "a boss the visit does not join is refused");
        Throws<InvalidOperationException>(() => engine.SelectMapFight(viaVisit, optional.Id), "the optional fight of a passed row is refused");

        // A loss ends the run with nothing open. remix 8.37: a tie or an interrupted fight gives the row back (RunEngine.ReopenMapRow):
        // every round fight of it can be picked again, the same one too.
        RunState lost = Settled(engine, engine.Start("MAGE", "HERO_08", 102));
        RunMapLayout lostLayout = engine.MapLayout(lost);
        var lostRow = lostLayout.Nodes.Where(n => n.Row == 0 && n.IsRoundFight).ToList();
        RunMapNode lostNode = lostRow.Last();
        int lostFought = lost.BossesFought.Count;
        engine.SelectMapFight(lost, lostNode.Id);
        engine.ResolveFight(lost, RunFightResult.Tied);
        if (lostRow.Count >= 2)
        {
            var afterTie = engine.MapStates(lost);
            Check(lost.Status == RunStatus.Active && lost.Remix.MapFightNode == 0 && !lost.Remix.MapPath.Contains(lostNode.Id) && !engine.MapFightOpen(lost)
                && lostRow.All(n => afterTie[n.Id] == RunMapNodeState.Unlocked) && lost.NextBoss == lostRow.OrderBy(n => n.Id).First().Boss
                && lost.BossesFought.Count == lostFought && lost.BossesFought.Last() == lost.NextBoss,
                "a tie gives the row back: each of its fights can be picked, the first one shown");
            engine.SelectMapFight(lost, lostNode.Id);
        }
        Check(lost.NextBoss == lostNode.Boss && lost.Remix.MapFightNode == lostNode.Id && engine.MapFightOpen(lost) && lost.BossesFought.Count == lostFought,
            "after a tie the same fight is played again (picked again, or the row's only fight)");
        engine.ResolveFight(lost, RunFightResult.Interrupted);
        Check(lostRow.Count >= 2 ? lost.Remix.MapFightNode == 0 && lostRow.All(n => engine.MapStates(lost)[n.Id] == RunMapNodeState.Unlocked)
            : lost.NextBoss == lostNode.Boss && engine.MapFightOpen(lost),
            "a fight interrupted gives the row back too");
        if (lost.Remix.MapFightNode == 0) engine.SelectMapFight(lost, lostNode.Id);
        engine.ResolveFight(lost, RunFightResult.Lost);
        Check(lost.Status == RunStatus.Lost && lost.LostTo == lostNode.Boss && !engine.MapFightOpen(lost) && engine.MapStates(lost).Values.All(s => s != RunMapNodeState.Unlocked), "a lost fight leaves nothing open");

        // The elite: a boss of the next tier, harder (the next round's affixes), paying more.
        RunState e = Settled(eliteEngine, eliteEngine.Start("MAGE", "HERO_08", 103));
        eliteEngine.SelectMapFight(e, eliteEngine.MapLayout(e).Nodes.First(n => n.Row == 0).Id);
        eliteEngine.ResolveFight(e, RunFightResult.Won);
        while (e.Offer != null) eliteEngine.Choose(e, 0);
        RunMapLayout el = eliteEngine.MapLayout(e);
        RunMapNode eliteNode = el.Nodes.Single(n => n.Row == 1 && n.Kind == RunMapKind.Elite);
        RunMapNode otherNode = el.Nodes.Single(n => n.Row == 1 && n.Kind == RunMapKind.Fight);
        Check(eliteNode.Boss != otherNode.Boss && RoundOf2(elite, eliteNode.Boss, 3) && RoundOf2(elite, otherNode.Boss, 2), "a row with an elite has a plain boss and an elite of the next tier");
        RunState plainFight = e.Clone();
        eliteEngine.SelectMapFight(plainFight, otherNode.Id);
        Check(eliteEngine.NextEncounter(plainFight).BossGolden == null, "a plain boss of round 2 has no golden card (bossGolden starts at round 3)");
        RunState eliteBefore = e.Clone();
        eliteEngine.SelectMapFight(e, eliteNode.Id);
        Check(eliteEngine.NextEncounter(e).Round == 2, "an elite is fought in its own round");
        Check(eliteEngine.NextEncounter(e).BossGolden?.Values.Sum() == 2, "an elite has the next round's golden cards (2 from round 3), as the rest of its strength");
        int eliteGold = e.Remix.Balance(RunCurrency.Gold);
        eliteEngine.ResolveFight(e, RunFightResult.Won);
        Check(e.BossesDefeated == 2 && e.Remix.EliteWins == 1 && e.Remix.Balance(RunCurrency.Gold) == eliteGold + elite.Remix.Shop.GoldFor(2) * 150 / 100, "an elite counts as its round and pays more gold");
        List<RunRewardKind> elitePaid = (e.Offer != null ? new[] { e.Offer.Kind } : new RunRewardKind[0]).Concat(e.PendingRewards).ToList();
        Check(elitePaid.Count(k => k == RunRewardKind.PassiveTreasure) == 1 && elitePaid.Count(k => k == RunRewardKind.ActiveTreasure) == 1, "an elite pays exactly one passive and one active treasure (13/12): " + string.Join(",", elitePaid));
        EliteRematch(eliteEngine, eliteBefore, eliteNode, otherNode);

        // Whole runs: every path through the map is won with its fights, whatever is taken on the way.
        foreach (long seed in new long[] { 111, 112, 113, 114, 115, 116 })
        {
            RunState full = Settled(eliteEngine, eliteEngine.Start("MAGE", "HERO_08", seed));
            RunMapLayout fl = eliteEngine.MapLayout(full);
            int turn = (int)seed, fights = 0, extra = 0, visits = 0, elitesWon = 0;
            var rowsSeen = new List<int>();
            while (full.Status == RunStatus.Active)
            {
                int row = full.Remix.MapPath.Count;
                var open = eliteEngine.MapStates(full).Where(p => p.Value == RunMapNodeState.Unlocked).Select(p => fl.ById(p.Key)).OrderBy(n => n.Id).ToList();
                Check(open.Count > 0 && open.All(n => n.Row == row), "the open nodes are always the row to play (seed " + seed + ")");
                RunMapNode pick = open[turn++ % open.Count];
                rowsSeen.Add(row);
                if (pick.IsVisit) { eliteEngine.VisitMapNode(full, pick.Id); visits++; Leave(eliteEngine, full); continue; }
                eliteEngine.SelectMapFight(full, pick.Id);
                Check(eliteEngine.MapFightOpen(full) && full.NextBoss == pick.Boss, "the fight picked is the one open (seed " + seed + ")");
                eliteEngine.NextEncounter(full);
                eliteEngine.ResolveFight(full, RunFightResult.Won);
                if (pick.Kind == RunMapKind.Optional) extra++; else fights++;
                if (pick.Kind == RunMapKind.Elite) elitesWon++;
                while (full.Status == RunStatus.Active && full.Offer != null) eliteEngine.Choose(full, 0);
            }
            Check(full.Status == RunStatus.Won && fights == rounds && full.BossesDefeated == rounds && full.Defeated.Count == rounds, "a run played through the map is won with a fight for each round (seed " + seed + ")");
            Check(rowsSeen.SequenceEqual(Enumerable.Range(0, fl.Rows)) && full.Remix.MapPath.Count == fl.Rows, "one node is taken on each row, in order (seed " + seed + ")");
            Check(full.Remix.OptionalWins == extra && full.Remix.EliteWins == elitesWon && full.Remix.MapVisits.Count == visits, "the run counts what it did (seed " + seed + ")");
            Check(eliteEngine.MapStates(full).Values.All(s => s == RunMapNodeState.Complete || s == RunMapNodeState.Blocked), "a won run has nothing open or locked (seed " + seed + ")");
        }

        // The map does not move: what a run does never changes the nodes or their bosses (a run's layout at its end is the one at its start).
        RunState steady = Settled(engine, engine.Start("MAGE", "HERO_08", 121));
        string signature(RunMapLayout l) => string.Join("|", l.Nodes.Select(n => n.Id + n.Kind.ToString() + n.Boss + string.Join(",", n.Children)));
        string before = signature(engine.MapLayout(steady));
        for (int i = 0; i < 6 && steady.Status == RunStatus.Active; i++)
        {
            RunMapLayout sl = engine.MapLayout(steady);
            var open = engine.MapStates(steady);
            RunMapNode n = sl.Nodes.First(m => m.Row == steady.Remix.MapPath.Count && open[m.Id] == RunMapNodeState.Unlocked);
            if (n.IsVisit) { engine.VisitMapNode(steady, n.Id); Leave(engine, steady); continue; }
            engine.SelectMapFight(steady, n.Id);
            engine.ResolveFight(steady, RunFightResult.Won);
            while (steady.Offer != null && steady.Status == RunStatus.Active) engine.Choose(steady, 0);
            Check(signature(engine.MapLayout(steady)) == before, "the map does not change as the run goes on");
        }
        RunState rerolled = Settled(engine, engine.Start("MAGE", "HERO_08", 121));
        Check(signature(engine.MapLayout(rerolled)) == before, "the same seed is the same map, however the run drew its offers");
        Check(signature(engine.MapLayout(Settled(engine, engine.Start("MAGE", "HERO_08", 122)))) != before, "another seed is another map");

        // A run saved with an older layout plays on with it.
        RunState old = engine.Start("MAGE", "HERO_08", 131);
        old.Remix.MapVersion = 2;
        Check(engine.MapLayout(old).Version == 2 && engine.MapLayout(old).Nodes.All(n => n.Boss == null), "a run of the second layout keeps it");
        RunState old3 = engine.Start("MAGE", "HERO_08", 132);
        old3.Remix.MapVersion = 3;
        RunMapLayout l3 = engine.MapLayout(old3);
        Check(l3.Version == 3 && l3.Nodes.Count(n => n.Row == 0) == 2 && l3.Nodes.Where(n => n.Row + 1 < l3.Rows).All(n => n.Children.Count == l3.Nodes.Count(m => m.Row == n.Row + 1)),
            "a run of the third layout keeps its two first bosses and its open edges");
        Check(engine.MapStates(old3).Where(p => l3.ById(p.Key).Row == 0).All(p => p.Value == RunMapNodeState.Unlocked), "and its first row is open, both bosses");

        EventsRetired(engine, Engine(Def("\"events\": { \"chance\": 100, \"newRuns\": false }, ")), signature,
            () => Def("\"events\": { \"newRuns\": 1 }, "),
            new RunEngine(RunAdmission.Evaluate(Def("\"events\": { \"chance\": 100, \"newRuns\": false }, "), playable, labelled, classCards, RunAffixCards.Engine), allowIncomplete: true));
        MapVisits839(blocks => Engine(Def(blocks)), eliteEngine, rounds);
        MapElites853(blocks => Engine(Def(blocks)), rounds);
        MapPowers902(blocks => Engine(Def(blocks)));
        return checks;
    }

    // remix 8.53 (the user: no more elites, they are too much like the enhanced boss): on layout 8 the remix's map has no elite and
    // one or two enhanced bosses from round 3; a run saved on layout 7 rebuilds its map as it was, elites included, and plays on.
    // remix 9.2 (the user): no two bosses with the same Hero Power on one map, when the round has another; a saved map is not drawn again.
    private static void MapPowers902(Func<string, RunEngine> engineOf)
    {
        // Three bosses a round, the first of each round of one power group.
        IReadOnlyList<RunMapBossRef> Tier(int round) => Enumerable.Range(0, 5).Select(i => new RunMapBossRef { Id = "b" + round + "-" + i, Family = "f" + round + "-" + i,
            Power = i == 0 ? "same" : null }).ToList();
        int repeatedBefore = 0;
        for (long seed = 0; seed < 300; seed++)
            foreach (int version in new[] { RunMapLayout.PowersVersion - 1, RunMapLayout.PowersVersion })
            {
                var rows = RunMapLayout.Shape(8, round => new[] { RunMapKind.Shop, RunMapKind.Lab }, version);
                var notes = new List<string>();
                RunMapPlan.Draw(rows, 8, seed, new RunMapRules { EliteChance = 0, Elites = false }, Tier, notes.Add, version);
                int same = rows.SelectMany(r => r.Slots).Count(s => s.Boss != null && s.Boss.EndsWith("-0", StringComparison.Ordinal));
                if (version < RunMapLayout.PowersVersion) { if (same > 1) repeatedBefore++; }
                else Check(same <= 1 && notes.Count == 0, "9.2: one boss of a power group on the map (seed " + seed + ": " + same + ", " + string.Join("; ", notes) + ")");
            }
        Check(repeatedBefore > 100, "9.2: a saved run keeps the map it has, powers repeated or not (" + repeatedBefore + ")");
        // With nothing else to draw the power repeats, and the log says so.
        var only = RunMapLayout.Shape(2, round => new[] { RunMapKind.Shop, RunMapKind.Lab });
        var told = new List<string>();
        RunMapPlan.Draw(only, 2, 3, new RunMapRules { EliteChance = 0 }, round => Tier(round).Take(1).Concat(Tier(round + 2).Take(1)).ToList(), told.Add);
        Check(told.Any(n => n.Contains("repeats a Hero Power")) && only.SelectMany(r => r.Slots).Where(s => s.Kind == RunMapKind.Fight || s.Kind == RunMapKind.FinalBoss).All(s => s.Boss != null),
            "9.2: a round with nothing else repeats the power (" + string.Join("; ", told) + ")");
        RunMapRules rules = engineOf("\"map\": { \"samePower\": [[\"LOOTA_BOSS_17p\", \"GILA_BOSS_47p\"]] }, ").Definition.Remix.Map;
        Check(rules.PowerGroup("GILA_BOSS_47p") == "LOOTA_BOSS_17p" && rules.PowerGroup("LOOTA_BOSS_17p") == "LOOTA_BOSS_17p" && rules.PowerGroup("LOOTA_BOSS_41p") == null && rules.PowerGroup(null) == null,
            "9.2: \"samePower\" is read");
        Throws<InvalidDataException>(() => engineOf("\"map\": { \"samePower\": [[\"A\", \"B\"], [\"B\", \"C\"]] }, "), "9.2: a Hero Power is in one group");
        Throws<InvalidDataException>(() => engineOf("\"map\": { \"samePower\": [[\"A\"]] }, "), "9.2: a group has two or more");
    }

    private static void MapElites853(Func<string, RunEngine> engineOf, int rounds)
    {
        const string before = "\"eliteChance\": 100, \"optionalFights\": false, \"enhancedChance\": 30";
        RunEngine engine = engineOf("\"map\": { " + before + ", \"elites\": false, \"enhancedMin\": 1, \"enhancedMax\": 2 }, "), old = engineOf("\"map\": { " + before + " }, ");
        Check(new RunMapRules().Elites && new RunMapRules().EnhancedMax == 0 && old.Definition.Remix.Map.Elites && !engine.Definition.Remix.Map.Elites, "8.53: elites and the chance per row when the block says nothing");
        Throws<InvalidDataException>(() => engineOf("\"map\": { \"enhancedMin\": 2, \"enhancedMax\": 1 }, "), "8.53: enhancedMax is no less than enhancedMin");
        Throws<InvalidDataException>(() => engineOf("\"map\": { \"enhancedRarity\": \"mythic\" }, "), "8.53: enhancedRarity is a relic's rarity");
        var counts = new Dictionary<int, int>();
        for (long seed = 500; seed < 600; seed++)
        {
            RunState run = Settled(engine, engine.Start("MAGE", "HERO_08", seed));
            RunMapLayout map = engine.MapLayout(run);
            var enhanced = map.Nodes.Where(n => n.Kind == RunMapKind.Enhanced).ToList();
            Check(run.Remix.MapVersion == RunMapLayout.CurrentVersion && map.Nodes.All(n => n.Kind != RunMapKind.Elite), "8.53: a new run has no elite (seed " + seed + ")");
            Check(enhanced.Count >= Math.Min(1, rounds - 3) && enhanced.Count <= 2 && enhanced.All(n => n.Round >= 3 && n.Round < rounds) && enhanced.Select(n => n.Row).Distinct().Count() == enhanced.Count,
                "8.53: one or two enhanced bosses, from round 3, never the final boss nor two in a row of the map (seed " + seed + ": " + enhanced.Count + ")");
            counts[enhanced.Count] = counts.TryGetValue(enhanced.Count, out int n1) ? n1 + 1 : 1;
            NoEliteOnlyExit(map, "8.53, seed " + seed);
            // The same run saved on layout 7: the map the definition before 8.53 gave it.
            run.Remix.MapVersion = 7;
            RunState twin = Settled(old, old.Start("MAGE", "HERO_08", seed));
            twin.Remix.MapVersion = 7;
            RunMapLayout saved = engine.MapLayout(run), was = old.MapLayout(twin);
            Check(saved.Nodes.Any(n => n.Kind == RunMapKind.Elite) && saved.Nodes.Select(n => n.Kind + " " + n.Boss).SequenceEqual(was.Nodes.Select(n => n.Kind + " " + n.Boss)),
                "8.53: a run saved on layout 7 keeps its map, elites included (seed " + seed + ")");
            if (seed >= 503) continue;
            int elites = 0;
            while (run.Status == RunStatus.Active)
            {
                var open = engine.MapStates(run).Where(p => p.Value == RunMapNodeState.Unlocked).Select(p => saved.ById(p.Key)).OrderBy(n => n.Kind == RunMapKind.Elite ? 0 : 1).ThenBy(n => n.Id).ToList();
                if (open[0].IsVisit) { engine.VisitMapNode(run, open[0].Id); Leave(engine, run); continue; }
                if (open[0].Kind == RunMapKind.Elite) elites++;
                engine.SelectMapFight(run, open[0].Id);
                engine.ResolveFight(run, RunFightResult.Won);
                Leave(engine, run);
            }
            Check(run.Status == RunStatus.Won && elites > 0 && run.Remix.EliteWins == elites, "8.53: and it is played to the end through its elites (" + elites + ")");
        }
        Check(rounds < 5 || counts.Count == 2 && counts[1] > 25 && counts[2] > 25, "8.53: one enhanced boss about as often as two (" + string.Join(", ", counts.Select(c => c.Key + ": " + c.Value)) + ")");
    }

    // remix 8.39 (the user, live on 8.38): no optional fight on the remix's map, the elite never the only way on, and a round fight not
    // won gives back every round fight of its row, whether the way taken reaches it or not.
    private static void MapVisits839(Func<string, RunEngine> engineOf, RunEngine eliteEngine, int rounds)
    {
        // ---- No optional fight: "optionalFights": false (the remix's map block) leaves a choice row its two visits ----
        RunEngine off = engineOf("\"events\": { \"chance\": 100, \"newRuns\": false }, \"map\": { \"eliteChance\": 100, \"optionalFights\": false }, ");
        Check(!off.Definition.Remix.Map.OptionalFights && new RunMapRules().OptionalFights && eliteEngine.Definition.Remix.Map.OptionalFights,
            "8.39: \"optionalFights\" is read, true when absent");
        Throws<InvalidDataException>(() => engineOf("\"map\": { \"optionalFights\": 0 }, "), "8.39: \"optionalFights\" is a boolean");
        Check(RunMapLayout.CurrentVersion >= 7 && RunMapLayout.OptionalOffVersion == 7, "8.39: new runs are on layout 7 or later");
        int choiceRows = 0;
        for (long seed = 400; seed < 440; seed++)
        {
            RunState run = Settled(off, off.Start("MAGE", "HERO_08", seed));
            RunMapLayout map = off.MapLayout(run);
            Check(run.Remix.MapVersion == RunMapLayout.CurrentVersion && map.Version == RunMapLayout.CurrentVersion && !off.OptionalFightsOn(run) && map.Rows == 2 * rounds - 2,
                "8.39: a new remix run is on the newest layout, without optional fights, rows as before (seed " + seed + ")");
            Check(map.Nodes.All(n => n.Kind != RunMapKind.Optional), "8.39: no optional fight in a remix run (seed " + seed + ")");
            foreach (var row in map.Nodes.Where(n => n.IsVisit).GroupBy(n => n.Row))
            {
                var line = map.Nodes.Where(n => n.Row == row.Key).ToList();
                Check(line.Count == 2 && line.All(n => n.IsVisit) && line.Select(n => n.Kind).Distinct().Count() == 2,
                    "8.39: a choice row is two visits of different kinds and nothing else (seed " + seed + ", row " + row.Key + ")");
                choiceRows++;
            }
            for (int r = 0; r + 1 < map.Rows; r++)
            {
                var here = map.Nodes.Where(n => n.Row == r).ToList();
                var next = map.Nodes.Where(n => n.Row == r + 1).Select(n => n.Id).OrderBy(id => id).ToList();
                if (here.Count <= 2 && next.Count <= 2)
                    Check(here.All(n => n.Children.OrderBy(c => c).SequenceEqual(next)), "8.39: two rows of two join every node to every node (seed " + seed + ", row " + r + ")");
            }
            NoEliteOnlyExit(map, "layout 7 without optional fights, seed " + seed);
        }
        Check(choiceRows == 40 * (rounds - 2), "8.39: every round from the third has its choice row (" + choiceRows + ")");

        // A whole remix run is played through visits and fights, never an optional one.
        foreach (long seed in new long[] { 441, 442, 443 })
        {
            RunState full = Settled(off, off.Start("MAGE", "HERO_08", seed));
            RunMapLayout fl = off.MapLayout(full);
            int turn = (int)seed, visits = 0;
            while (full.Status == RunStatus.Active)
            {
                var open = off.MapStates(full).Where(p => p.Value == RunMapNodeState.Unlocked).Select(p => fl.ById(p.Key)).OrderBy(n => n.Id).ToList();
                Check(open.Count > 0 && open.All(n => n.Row == full.Remix.MapPath.Count), "8.39: the open nodes are the row to play (seed " + seed + ")");
                RunMapNode pick = open[turn++ % open.Count];
                if (pick.IsVisit) { off.VisitMapNode(full, pick.Id); visits++; Leave(off, full); continue; }
                off.SelectMapFight(full, pick.Id);
                off.ResolveFight(full, RunFightResult.Won);
                Leave(off, full);
            }
            Check(full.Status == RunStatus.Won && full.Remix.OptionalWins == 0 && visits == rounds - 2 && full.Remix.MapPath.Count == fl.Rows,
                "8.39: a remix run is won with a visit on every choice row and no optional fight (seed " + seed + ")");
        }

        // A run saved on layout 6 keeps its optional fights, and one can still be fought.
        RunState old = Settled(off, off.Start("MAGE", "HERO_08", 460));
        old.Remix.MapVersion = 6;
        RunMapLayout oldMap = off.MapLayout(old);
        Check(off.OptionalFightsOn(old) && oldMap.Version == 6 && oldMap.Nodes.Count(n => n.Kind == RunMapKind.Optional) == rounds - 2
            && oldMap.Nodes.Where(n => n.Kind == RunMapKind.Optional).All(n => n.Boss != null), "8.39: a run saved on layout 6 keeps an optional fight on each choice row");
        RunMapNode oldOptional = oldMap.Nodes.Single(n => n.Row == 2 && n.Kind == RunMapKind.Optional);
        off.SelectMapFight(old, oldMap.Nodes.Single(n => n.Row == 0).Id);
        off.ResolveFight(old, RunFightResult.Won);
        Leave(off, old);
        off.SelectMapFight(old, oldMap.Nodes.First(n => n.Row == 1 && n.Children.Contains(oldOptional.Id)).Id);
        off.ResolveFight(old, RunFightResult.Won);
        Leave(off, old);
        off.SelectMapFight(old, oldOptional.Id);
        off.ResolveFight(old, RunFightResult.Won);
        Check(old.Remix.OptionalWins == 1 && old.Status == RunStatus.Active, "8.39: the old run's optional fight is played and won");

        // ---- The elite is never the only way on (layouts 4 and up, saved runs too) ----
        int guarded = 0;
        for (long seed = 470; seed < 530; seed++)
        {
            RunState run = Settled(eliteEngine, eliteEngine.Start("MAGE", "HERO_08", seed));
            RunMapLayout map = eliteEngine.MapLayout(run);
            NoEliteOnlyExit(map, "layout 7 with optional fights, seed " + seed);
            run.Remix.MapVersion = 6;
            RunMapLayout six = eliteEngine.MapLayout(run);
            NoEliteOnlyExit(six, "layout 6, seed " + seed);
            run.Remix.MapVersion = 4;
            NoEliteOnlyExit(eliteEngine.MapLayout(run), "layout 4, seed " + seed);
            // How many nodes the plain way had to be added to (their neighbours alone led only to the elite).
            for (int r = 0; r + 1 < six.Rows; r++)
            {
                var here = six.Nodes.Where(n => n.Row == r).OrderBy(n => n.Id).ToList();
                var next = six.Nodes.Where(n => n.Row == r + 1).OrderBy(n => n.Id).ToList();
                if (!next.All(n => n.IsRoundFight)) continue;
                for (int i = 0; i < here.Count; i++)
                    if (Enumerable.Range(0, next.Count).Where(j => RunMapLayout.Joins(i, here.Count, j, next.Count)).All(j => !RunMapLayout.IsPlainFight(next[j].Kind))) guarded++;
            }
        }
        Check(guarded > 0, "8.39: the 8.38 case comes up (a node whose neighbours were only the elite) and is given the plain way (" + guarded + " nodes)");

        // The 8.38 case played: a visit whose neighbour on the fight row is the elite also opens the plain boss.
        bool revive = eliteEngine.ReviveEnabled;
        eliteEngine.ReviveEnabled = true;
        try
        {
            // A visit at a side of the first choice row leads (by its neighbours) to the boss on its side only: `live` has the elite
            // there (the 8.38 case), `apart` on the other side.
            RunState live = null, apart = null;
            int liveSide = 0, apartSide = 0;
            for (long seed = 600; seed < 800 && (live == null || apart == null); seed++)
            {
                RunState run = Settled(eliteEngine, eliteEngine.Start("MAGE", "HERO_08", seed));
                RunMapLayout map = eliteEngine.MapLayout(run);
                var choice = map.Nodes.Where(n => n.Row == 2).OrderBy(n => n.Id).ToList();
                var fights = map.Nodes.Where(n => n.Row == 3).OrderBy(n => n.Id).ToList();
                if (choice.Count != 3 || fights.Count != 2 || !fights.Any(n => n.Kind == RunMapKind.Elite)) continue;
                int elite = fights.FindIndex(n => n.Kind == RunMapKind.Elite);
                foreach (int side in new[] { 0, 2 }.Where(i => choice[i].IsVisit))
                    if (side / 2 == elite && live == null) { live = run; liveSide = side; break; }
                    else if (side / 2 != elite && apart == null) { apart = run; apartSide = side; break; }
            }
            Check(live != null && apart != null, "8.39: seeds with the elite beside a side visit, and away from it");

            // The elite beside the visit (8.38): both bosses open after the visit; the elite lost and revived gives the row back.
            RunMapLayout lm = ToVisit(eliteEngine, live, liveSide);
            var liveRow = lm.Nodes.Where(n => n.Row == 3).OrderBy(n => n.Id).ToList();
            RunMapNode liveElite = liveRow[liveSide / 2], livePlain = liveRow[1 - liveSide / 2];
            var states = eliteEngine.MapStates(live);
            Check(liveElite.Kind == RunMapKind.Elite && livePlain.Kind == RunMapKind.Fight && states[liveElite.Id] == RunMapNodeState.Unlocked && states[livePlain.Id] == RunMapNodeState.Unlocked,
                "8.39: after the visit beside the elite, the plain boss is open too");
            eliteEngine.SelectMapFight(live, liveElite.Id);
            eliteEngine.ResolveFight(live, RunFightResult.Lost);
            eliteEngine.Revive(live);
            states = eliteEngine.MapStates(live);
            Check(live.Status == RunStatus.Active && live.Remix.MapRowOpen && live.Remix.MapFightNode == 0 && liveRow.All(n => states[n.Id] == RunMapNodeState.Unlocked),
                "8.39: the elite lost and revived: both bosses of its row are open");
            eliteEngine.SelectMapFight(live, livePlain.Id);
            Check(!live.Remix.MapRowOpen && live.NextBoss == livePlain.Boss, "8.39: the plain boss is picked after the revive");

            // The elite away from the visit: a round fight not won opens it too, though the way taken does not reach it.
            RunMapLayout am = ToVisit(eliteEngine, apart, apartSide);
            var apartRow = am.Nodes.Where(n => n.Row == 3).OrderBy(n => n.Id).ToList();
            RunMapNode apartPlain = apartRow[apartSide / 2], apartElite = apartRow[1 - apartSide / 2];
            RunMapNode visit = am.ById(apart.Remix.MapPath.Last());
            states = eliteEngine.MapStates(apart);
            Check(apartElite.Kind == RunMapKind.Elite && !visit.Children.Contains(apartElite.Id) && states[apartPlain.Id] == RunMapNodeState.Unlocked && states[apartElite.Id] == RunMapNodeState.Blocked,
                "8.39: the side visit reaches only the plain boss on its side; the elite is out of reach");
            eliteEngine.SelectMapFight(apart, apartPlain.Id);
            eliteEngine.ResolveFight(apart, RunFightResult.Tied);
            states = eliteEngine.MapStates(apart);
            Check(apart.Remix.MapRowOpen && apartRow.All(n => states[n.Id] == RunMapNodeState.Unlocked) && apart.NextBoss == apartRow[0].Boss
                && eliteEngine.MapEdges(apart, am, visit).SequenceEqual(apartRow.Select(n => n.Id)) && eliteEngine.MapEdges(apart, am, apartPlain).SequenceEqual(apartPlain.Children),
                "8.39: a tie gives back every round fight of the row, the one off the way too, and the screen draws the way to each");
            RunState lost = apart.Clone();
            eliteEngine.SelectMapFight(lost, apartPlain.Id);
            eliteEngine.ResolveFight(lost, RunFightResult.Lost);
            eliteEngine.Revive(lost);
            states = eliteEngine.MapStates(lost);
            Check(lost.Remix.MapRowOpen && apartRow.All(n => states[n.Id] == RunMapNodeState.Unlocked), "8.39: a revived defeat gives them all back too");
            eliteEngine.SelectMapFight(lost, apartElite.Id);
            Check(!lost.Remix.MapRowOpen && lost.NextBoss == apartElite.Boss && lost.Remix.MapFightNode == apartElite.Id && eliteEngine.MapFightOpen(lost),
                "8.39: the elite off the way is picked");
            eliteEngine.ResolveFight(lost, RunFightResult.Won);
            List<RunRewardKind> paid = (lost.Offer != null ? new[] { lost.Offer.Kind } : new RunRewardKind[0]).Concat(lost.PendingRewards).ToList();
            Check(lost.Remix.EliteWins == 1 && paid.Count(k => k == RunRewardKind.PassiveTreasure) == 1 && paid.Count(k => k == RunRewardKind.ActiveTreasure) == 1,
                "8.39: that elite pays one passive and one active treasure: " + string.Join(",", paid));
            Leave(eliteEngine, lost);
            Check(eliteEngine.MapStates(lost)[apartPlain.Id] == RunMapNodeState.Blocked && eliteEngine.MapStates(lost)[apartElite.Id] == RunMapNodeState.Complete,
                "8.39: once won, the row is done and its other fight passed");

            // Two lanes (no optional fight): a lost round fight gives its row back as well.
            RunState lane = Settled(off, off.Start("MAGE", "HERO_08", 444));
            RunMapLayout laneMap = off.MapLayout(lane);
            off.SelectMapFight(lane, laneMap.Nodes.Single(n => n.Row == 0).Id);
            off.ResolveFight(lane, RunFightResult.Won);
            Leave(off, lane);
            var laneRow = laneMap.Nodes.Where(n => n.Row == 1).OrderBy(n => n.Id).ToList();
            off.SelectMapFight(lane, laneRow[0].Id);
            off.ResolveFight(lane, RunFightResult.Interrupted);
            Check(lane.Remix.MapRowOpen && laneRow.All(n => off.MapStates(lane)[n.Id] == RunMapNodeState.Unlocked), "8.39: an interrupted fight gives its row back on layout 7");
        }
        finally { eliteEngine.ReviveEnabled = revive; }
    }

    // Plays the first two rows (on the second, the boss that leads to `side` of the first choice row) and visits that node; returns the map.
    private static RunMapLayout ToVisit(RunEngine engine, RunState run, int side)
    {
        RunMapLayout map = engine.MapLayout(run);
        RunMapNode visit = map.Nodes.Where(n => n.Row == 2).OrderBy(n => n.Id).ElementAt(side);
        foreach (int row in new[] { 0, 1 })
        {
            engine.SelectMapFight(run, map.Nodes.Where(n => n.Row == row).OrderBy(n => n.Id).First(n => row == 0 || n.Children.Contains(visit.Id)).Id);
            engine.ResolveFight(run, RunFightResult.Won);
            Leave(engine, run);
        }
        engine.VisitMapNode(run, visit.Id);
        Leave(engine, run);
        return map;
    }

    // remix 8.39: every node that leads into a fight row reaches at least one plain boss of it (never only an elite or an enhanced one).
    private static void NoEliteOnlyExit(RunMapLayout map, string what)
    {
        foreach (RunMapNode node in map.Nodes.Where(n => n.Children.Count > 0))
        {
            var next = map.Nodes.Where(n => n.Row == node.Row + 1).ToList();
            if (!next.All(n => n.IsRoundFight)) continue;
            Check(node.Children.Any(c => RunMapLayout.IsPlainFight(map.ById(c).Kind)),
                "8.39: node " + node.Id + " (" + node.Kind + ") leads to a plain boss, not only to " + string.Join(",", node.Children.Select(c => map.ById(c).Kind)) + " (" + what + ")");
            Check(node.Children.Count <= 4, "8.39: a coin has at most four lines (" + what + ")");
        }
    }

    // remix 8.17 ("eventos los vamos a rajar", RunEngine.EventsOn): with "newRuns": false a new run gets no event, on the map or off
    // it; the shop and the lab take the events' places. A run saved on layout 4 keeps the events its map shows and is served.
    private static void EventsRetired(RunEngine withEvents, RunEngine retired, Func<RunMapLayout, string> signature, Action badKey, RunEngine offMap)
    {
        Check(withEvents.Definition.Remix.Events.NewRuns && !retired.Definition.Remix.Events.NewRuns, "events: \"newRuns\" is read, true when absent");
        Throws<InvalidDataException>(badKey, "events: \"newRuns\" is a boolean");
        int eventNodes = 0, eventsBefore = 0, choiceRows = 0;
        for (long seed = 200; seed < 240; seed++)
        {
            RunState fresh = Settled(retired, retired.Start("MAGE", "HERO_08", seed));
            RunMapLayout map = retired.MapLayout(fresh), before = withEvents.MapLayout(Settled(withEvents, withEvents.Start("MAGE", "HERO_08", seed)));
            Check(fresh.Remix.MapVersion >= RunMapLayout.NoEventsVersion && !retired.EventsOn(fresh), "events: a new run is on layout 5 or later, without events (seed " + seed + ")");
            eventNodes += map.Nodes.Count(n => n.Kind == RunMapKind.Event);
            eventsBefore += before.Nodes.Count(n => n.Kind == RunMapKind.Event);
            Check(map.Nodes.Count == before.Nodes.Count && map.Nodes.Count(n => n.IsVisit) == before.Nodes.Count(n => n.IsVisit)
                && map.Nodes.Where(n => n.IsFight).Select(n => n.Kind).SequenceEqual(before.Nodes.Where(n => n.IsFight).Select(n => n.Kind)),
                "events: the map has as many visits as with events, and the same fights (seed " + seed + ")");
            foreach (var row in map.Nodes.Where(n => n.IsVisit).GroupBy(n => n.Row))
            {
                Check(row.Count() == RunMapLayout.VisitsPerChoice && row.Select(n => n.Kind).OrderBy(k => k).SequenceEqual(new[] { RunMapKind.Shop, RunMapKind.Lab }),
                    "events: a choice row's two visits are the shop and the lab (seed " + seed + ", row " + row.Key + ")");
                choiceRows++;
            }
        }
        Check(eventNodes == 0 && eventsBefore > 0 && choiceRows > 0, "events: no generated map has an event node (" + eventsBefore + " with events on, " + choiceRows + " choice rows)");

        // A run played through visits only the shop and the lab, and off the map a win brings no event.
        RunState played = Settled(retired, retired.Start("MAGE", "HERO_08", 250));
        for (int i = 0; i < 12 && played.Status == RunStatus.Active; i++)
        {
            RunMapLayout map = retired.MapLayout(played);
            var open = retired.MapStates(played);
            RunMapNode n = map.Nodes.First(m => m.Row == played.Remix.MapPath.Count && open[m.Id] == RunMapNodeState.Unlocked);
            if (n.IsVisit) { retired.VisitMapNode(played, n.Id); Check(!retired.EventOpen(played), "events: a visit of a new run is never an event"); Leave(retired, played); continue; }
            retired.SelectMapFight(played, n.Id);
            retired.ResolveFight(played, RunFightResult.Won);
            Check(!played.PendingRewards.Contains(RunRewardKind.Event), "events: a win of a new run brings no event");
            while (played.Offer != null && played.Status == RunStatus.Active) retired.Choose(played, 0);
        }
        Check(played.Remix.Events.Count == 0, "events: the run saw no event");
        RunState plain = Settled(offMap, offMap.Start("MAGE", "HERO_08", 251));
        Check(!plain.Remix.Map, "events: the run off the map");
        for (int i = 0; i < 4 && plain.Status == RunStatus.Active; i++)
        {
            offMap.ResolveFight(plain, RunFightResult.Won);
            Check(!plain.PendingRewards.Contains(RunRewardKind.Event) && plain.Offer?.Kind != RunRewardKind.Event, "events: off the map a win brings no event");
            Leave(offMap, plain);
        }

        // A run saved on layout 4 with events on: the same map, its event nodes included, and its event opens and closes.
        RunState old = Settled(withEvents, withEvents.Start("MAGE", "HERO_08", 260));
        old.Remix.MapVersion = 4;
        Check(retired.EventsOn(old) && signature(retired.MapLayout(old)) == signature(withEvents.MapLayout(old)) && retired.MapLayout(old).Nodes.Any(n => n.Kind == RunMapKind.Event),
            "events: a run saved on layout 4 keeps its map, event nodes included");
        RunMapLayout oldMap = retired.MapLayout(old);
        RunMapNode eventNode = null;
        while (eventNode == null && old.Status == RunStatus.Active)
        {
            var open = retired.MapStates(old);
            var row = oldMap.Nodes.Where(m => m.Row == old.Remix.MapPath.Count && open[m.Id] == RunMapNodeState.Unlocked).ToList();
            eventNode = row.FirstOrDefault(m => m.Kind == RunMapKind.Event);
            if (eventNode != null) break;
            // A fight whose way leads to an event, if the row has one.
            RunMapNode fight = row.Where(m => m.IsFight).OrderByDescending(m => m.Children.Any(c => oldMap.ById(c).Kind == RunMapKind.Event)).FirstOrDefault();
            if (fight == null) { retired.VisitMapNode(old, row.First().Id); Leave(retired, old); continue; }
            retired.SelectMapFight(old, fight.Id);
            retired.ResolveFight(old, RunFightResult.Won);
            Settled(retired, old);
        }
        Check(eventNode != null, "events: the old run reaches an event node");
        retired.VisitMapNode(old, eventNode.Id);
        Check(retired.EventOpen(old) && old.Offer != null && old.Remix.Events.Count == 1, "events: its event node opens its event");
        Leave(retired, old);
        Check(!retired.EventOpen(old) && oldMap.ById(eventNode.Id).Children.All(c => retired.MapStates(old)[c] == RunMapNodeState.Unlocked), "events: and closes as always, opening the way on");
    }

    private static bool RoundOf2(RunDefinition definition, string boss, int round = 0) =>
        definition.Boss(boss) != null && (round == 0 || definition.Boss(boss).Rounds.Contains(round));

    // remix 8.37 (the user: an elite can be rematched): a fight of the elite's row that was not won gives the row back, the elite
    // included (RunEngine.ReopenMapRow), and the elite won at the rematch pays as an elite.
    private static void EliteRematch(RunEngine engine, RunState before, RunMapNode eliteNode, RunMapNode otherNode)
    {
        bool reviveWas = engine.ReviveEnabled;
        engine.ReviveEnabled = true;
        try
        {
            RunState run = before.Clone();
            engine.SelectMapFight(run, eliteNode.Id);
            engine.ResolveFight(run, RunFightResult.Lost);
            engine.Revive(run);
            var states = engine.MapStates(run);
            Check(run.Status == RunStatus.Active && run.Remix.MapFightNode == 0 && run.Remix.LockedNodes.Count == 0 && !run.Remix.MapPath.Contains(eliteNode.Id)
                && states[eliteNode.Id] == RunMapNodeState.Unlocked && states[otherNode.Id] == RunMapNodeState.Unlocked,
                "elite rematch: a revived defeat at the elite gives its row back, the elite too");
            RunState plain = run.Clone();
            engine.SelectMapFight(plain, otherNode.Id);
            Check(plain.NextBoss == otherNode.Boss && engine.MapFightOpen(plain), "elite rematch: the plain fight can be picked instead");
            engine.SelectMapFight(run, eliteNode.Id);
            Check(run.NextBoss == eliteNode.Boss && engine.MapFightOpen(run) && run.BossesFought.Last() == eliteNode.Boss, "elite rematch: the elite can be picked again");
            engine.ResolveFight(run, RunFightResult.Won);
            List<RunRewardKind> paid = (run.Offer != null ? new[] { run.Offer.Kind } : new RunRewardKind[0]).Concat(run.PendingRewards).ToList();
            Check(run.Remix.EliteWins == 1 && paid.Count(k => k == RunRewardKind.PassiveTreasure) == 1 && paid.Count(k => k == RunRewardKind.ActiveTreasure) == 1,
                "elite rematch: the elite won at its rematch pays one passive and one active treasure: " + string.Join(",", paid));

            // A tie at the plain fight: the elite can be picked next.
            RunState tie = before.Clone();
            engine.SelectMapFight(tie, otherNode.Id);
            engine.ResolveFight(tie, RunFightResult.Tied);
            var tieStates = engine.MapStates(tie);
            Check(tieStates[eliteNode.Id] == RunMapNodeState.Unlocked && tieStates[otherNode.Id] == RunMapNodeState.Unlocked, "elite rematch: a tie at the plain fight opens the elite too");
            engine.SelectMapFight(tie, eliteNode.Id);
            Check(tie.NextBoss == eliteNode.Boss && tie.Remix.MapFightNode == eliteNode.Id, "elite rematch: the elite is picked after the tie");
        }
        finally { engine.ReviveEnabled = reviveWas; }
    }

    private static void Leave(RunEngine engine, RunState state)
    {
        while (state.Offer != null)
        {
            if (state.Offer.Kind == RunRewardKind.Shop) engine.Skip(state);
            else engine.Choose(state, 0);
        }
    }

    private static RunState Settled(RunEngine engine, RunState state)
    {
        while (state.Offer != null) engine.Choose(state, 0);
        return state;
    }
}
