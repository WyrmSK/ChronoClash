using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;

// remix 8.9, the run map (plugin/Runs/RunMap.cs, RunEngineMap.cs): the layout the client's map screen can draw (ten rows with a
// place of their own), the shop, lab and event moving from "offered after a win" to "visits chosen on the map", and a run without
// the map playing as before. The first part plays the first layout (version 1: a start node, the visits beside the next fight), which
// a run saved before remix 8.12 keeps; the second part the layout of remix 8.12 (version 2: no start, a row is the way to a
// fight, the path only goes forward).
// Program.Main calls Run with its card lookups and adds the checks to its count.
internal static class RunMapTests
{
    private static int checks;

    private static void Check(bool condition, string message)
    {
        if (!condition) throw new InvalidOperationException("FAIL: run map: " + message);
        checks++;
    }

    private static void Throws<T>(Action action, string message) where T : Exception
    {
        try { action(); }
        catch (T) { checks++; return; }
        throw new InvalidOperationException("FAIL: run map: " + message + " (no " + typeof(T).Name + ")");
    }

    private static string Read(params string[] parts) => File.ReadAllText(Path.Combine(new[] { AppContext.BaseDirectory }.Concat(parts).ToArray()));

    internal static int Run(Func<string, bool> playable, Func<string, bool> labelled, Func<string, IEnumerable<string>> classCards)
    {
        checks = 0;
        string fixture = Read("fixtures", "complete-run.json");
        string head = "\"version\": 1, \"rerollsPerOffer\": 1, \"tripleMerge\": true, " + Program.LegendaryBlock + " " + Program.ShopBlock + " " + Program.LabBlock + " ";
        RunDefinition Def(string events) =>
            RunDefinition.Parse(Program.WithLabRounds(Program.WithShopRounds(fixture)).Replace("\"version\": 1,", head + events));
        RunEngine Engine(RunDefinition definition, bool map) => new RunEngine(RunAdmission.Evaluate(definition, playable, labelled, classCards, RunAffixCards.Engine),
            allowIncomplete: true) { MapRuns = map };

        RunDefinition always = Def("\"events\": { \"chance\": 100 }, "), never = Def("\"events\": { \"chance\": 0 }, ");
        RunEngine mapped = Engine(always, true), plain = Engine(always, false);

        // A run without the map plays as before: no flag, the shop comes after the win, and the state saves nothing new.
        RunState before = plain.Start("MAGE", "HERO_08", 11);
        Check(!before.Remix.Map && !plain.MapOn(before), "a run started without the map is not on it");
        Throws<InvalidOperationException>(() => plain.MapLayout(before), "a run without the map has no layout");
        RunState old = Won(plain, 11);
        Check(old.Offer?.Kind == RunRewardKind.Event || old.Offer?.Kind == RunRewardKind.Shop || old.Offer?.Kind == RunRewardKind.Lab || old.PendingRewards.Count > 0,
            "without the map the win still offers its shop, lab or event");
        RunState emptyRemix = plain.Start("MAGE", "HERO_08", 12);
        Check(!emptyRemix.Remix.MapVisits.Any(), "without the map nothing is visited");

        // The layout: a pure function of the definition and the seed.
        RunState start = Legacy(mapped, 21);
        Check(start.Remix.Map && mapped.MapOn(start) && mapped.MapLayout(start).Version == 1, "a run saved before the layout versions is on the map with the first layout");
        RunMapLayout layout = mapped.MapLayout(start);
        int rounds = always.Rounds.Count;
        Check(layout.Nodes.Count(n => n.IsFight) == rounds && layout.Nodes.Count(n => n.Kind == RunMapKind.FinalBoss) == 1 && layout.Nodes[0].Kind == RunMapKind.Start,
            "the map has the start and one fight for each round, the last of them the final boss");
        Check(layout.Nodes.Select(n => n.Id).SequenceEqual(layout.Nodes.OrderBy(n => n.Row).ThenBy(n => n.Id).Select(n => n.Id)) && layout.Nodes.Select(n => n.Id).Distinct().Count() == layout.Nodes.Count,
            "node ids are unique and rise with the row");
        RunMapNode final = layout.Nodes.Single(n => n.Kind == RunMapKind.FinalBoss);
        Check(final.Id == layout.Nodes.Max(n => n.Id) && final.Row == layout.Rows - 1 && final.Round == rounds, "the final boss is the highest id, on the last row");
        foreach (int row in new[] { 0, 1, layout.Rows - 1 })
            Check(layout.Nodes.Count(n => n.Row == row) == 1, "the client's map screen draws row " + row + " with one node");
        Check(layout.Rows <= RunMapLayout.MaxRows && layout.Rows == rounds + 2, "the map fits the client's ten rows (the start, a row for each fight, a row for the visits before the final boss)");
        Check(layout.Nodes.All(n => layout.Nodes.Count(m => m.Row == n.Row) <= 4) && layout.Nodes.All(n => n.Children.Count <= 4), "no row has more than four nodes, no node more than four edges (the client's coin has four lines)");
        for (int r = 2; r < rounds; r++)
        {
            var sameRow = layout.Nodes.Where(n => n.Row == r).ToList();
            RunMapNode fightOfRow = layout.Fight(r);
            Check(fightOfRow.Row == r && sameRow.Count == 4 && sameRow.Count(n => n.IsFight) == 1 && sameRow.Where(n => n.IsVisit).All(n => n.Round == r - 1),
                "the fight of round " + r + " shares its row with the visits of the round before");
            Check(sameRow.IndexOf(fightOfRow) == sameRow.Count / 2 && sameRow.Select(n => n.Id).SequenceEqual(sameRow.OrderBy(n => n.Id).Select(n => n.Id)), "the fight is in the middle of its row, the nodes listed left to right");
        }
        Check(layout.Nodes.Where(n => n.Row == layout.Rows - 2).All(n => n.IsVisit && n.Round == rounds - 1) && layout.Nodes.Count(n => n.Row == layout.Rows - 2) == 3,
            "the visits of the round before the last wait on a row of their own, before the final boss");
        Check(layout.Fight(1).Row == 1 && layout.Nodes.Where(n => n.Round == 0 || n.Row == 1).Count() == 2, "the first fight is alone in row 1, after the start");
        Check(layout.Nodes.All(n => n.Children.All(c => layout.ById(c) != null && layout.ById(c).Row == n.Row + 1 && c > n.Id)), "every edge goes to the next row");
        Check(layout.Nodes.Where(n => n.Id != final.Id).All(n => n.Children.Count > 0) && layout.Nodes.Where(n => n.Kind != RunMapKind.Start).All(n => layout.Nodes.Any(p => p.Children.Contains(n.Id))),
            "every node but the final boss leads on, and every node but the start is reached");
        Check(Enumerable.Range(1, rounds - 1).All(r => layout.VisitsAfter(r).Select(n => n.Kind).SequenceEqual(new[] { RunMapKind.Shop, RunMapKind.Lab, RunMapKind.Event })),
            "with an event every time, each fight is followed by the shop, the lab and the event");
        Check(layout.VisitsAfter(rounds).Count == 0, "nothing comes after the final boss");
        RunMapLayout again = mapped.MapLayout(start);
        Check(again.Nodes.Count == layout.Nodes.Count && again.Nodes.Zip(layout.Nodes, (a, b) => a.Id == b.Id && a.Kind == b.Kind && a.Row == b.Row && a.Children.SequenceEqual(b.Children)).All(x => x),
            "the layout is the same every time it is built");
        RunMapLayout quiet = Engine(never, true).MapLayout(Engine(never, true).Start("MAGE", "HERO_08", 21));
        Check(quiet.Nodes.All(n => n.Kind != RunMapKind.Event) && quiet.Nodes.Any(n => n.Kind == RunMapKind.Shop), "at chance 0 there is no event node");
        RunMapLayout none = RunMapLayout.Build(3, round => new RunMapKind[0]);
        Check(none.Nodes.Count == 4 && none.Rows == 4 && none.Nodes.Skip(1).All(n => n.IsFight), "with no visits the map is a line of fights");
        RunMapLayout top = RunMapLayout.Build(8, round => new[] { RunMapKind.Shop, RunMapKind.Lab });
        Check(top.Rows == 10 && RunMapLayout.Fits(8) && !RunMapLayout.Fits(9) && !RunMapLayout.Fits(0), "eight rounds fill the ten rows; nine do not fit");
        Throws<ArgumentOutOfRangeException>(() => RunMapLayout.Build(9, round => new RunMapKind[0]), "a map with more rounds than rows is refused");
        RunMapLayout ends = RunMapLayout.Build(8, round => round == 7 ? new RunMapKind[0] : new[] { RunMapKind.Event });
        Check(ends.Rows == 9 && ends.Nodes.Count(n => n.Row == ends.Rows - 1) == 1 && ends.Nodes.Single(n => n.Kind == RunMapKind.FinalBoss).Row == 8
            && ends.Nodes.All(n => n.Children.All(c => ends.ById(c).Row == n.Row + 1)), "with nothing before the final boss there is no row for it");
        RunMapLayout one = RunMapLayout.Build(1, round => new RunMapKind[0]);
        Check(one.Nodes.Count == 2 && one.Nodes[1].Kind == RunMapKind.FinalBoss && one.Nodes[0].Children.SequenceEqual(new[] { 2 }), "a run of one round is the start and the final boss");

        // The states at the start: the first fight is open, the rest locked.
        var states = mapped.MapStates(start);
        Check(states[1] == RunMapNodeState.Complete && states[layout.Fight(1).Id] == RunMapNodeState.Unlocked
            && layout.Nodes.Where(n => n.Round > 1 || n.IsVisit).All(n => states[n.Id] == RunMapNodeState.Locked), "at the start only the first fight is open");
        Check(mapped.MapFightOpen(Settled(mapped, start)) && mapped.MapFight(start).Round == 1, "the first fight can be started from the map");

        // A won fight: loot and treasure come as always, the shop, the lab and the event wait on the map.
        RunState run = Settled(mapped, Legacy(mapped, 21));
        mapped.ResolveFight(run, RunFightResult.Won);
        Check(run.Offer == null || run.Offer.Kind != RunRewardKind.Shop, "a win on the map offers no shop, lab or event");
        Check(!run.PendingRewards.Any(k => k == RunRewardKind.Shop || k == RunRewardKind.Lab || k == RunRewardKind.Event), "and keeps none of them pending");
        int offers = 0;
        while (run.Offer != null) { Check(run.Offer.Kind != RunRewardKind.Shop, "no store offer while the win's own rewards are chosen"); mapped.Choose(run, 0); offers++; }
        layout = mapped.MapLayout(run);
        var visits = layout.VisitsAfter(1);
        states = mapped.MapStates(run);
        Check(states[layout.Fight(1).Id] == RunMapNodeState.Complete && visits.All(n => states[n.Id] == RunMapNodeState.Unlocked) && states[layout.Fight(2).Id] == RunMapNodeState.Unlocked
            && visits.All(n => n.Row == layout.Fight(2).Row), "after the win the visits and the next fight are open, in the same row");
        Check(mapped.MapFightOpen(run), "the next fight is open without a visit");
        Throws<InvalidOperationException>(() => mapped.VisitMapNode(run, layout.Fight(2).Id), "a fight node is not a visit");
        Throws<InvalidOperationException>(() => mapped.VisitMapNode(run, 999), "an unknown node is refused");
        Throws<InvalidOperationException>(() => mapped.VisitMapNode(run, layout.VisitsAfter(2)[0].Id), "a visit of a later round is not open");

        // A visit opens the store (or the event) as the run showed it after a win, and the others of the row are passed.
        RunMapNode shop = visits.Single(n => n.Kind == RunMapKind.Shop);
        mapped.VisitMapNode(run, shop.Id);
        Check(mapped.ShopOpen(run) && run.Offer.Kind == RunRewardKind.Shop && run.Remix.Shop != null && run.Remix.Shop.Lab == false && !mapped.EventOpen(run),
            "the shop node opens the shop alone");
        Check(run.Remix.MapVisits.SequenceEqual(new[] { shop.Id }), "the visit is kept");
        states = mapped.MapStates(run);
        Check(states[shop.Id] == RunMapNodeState.Complete && visits.Where(n => n != shop).All(n => states[n.Id] == RunMapNodeState.Blocked), "the node chosen is done and its row's others are passed");
        Throws<InvalidOperationException>(() => mapped.VisitMapNode(run, visits.First(n => n != shop).Id), "a second visit of the row is refused (and none while an offer is open)");
        Check(!mapped.MapFightOpen(run), "the fight is not open while the shop is");
        mapped.Skip(run);
        Check(run.Offer == null && mapped.MapFightOpen(run) && mapped.MapStates(run)[layout.Fight(2).Id] == RunMapNodeState.Unlocked, "leaving the shop leaves the next fight open");
        Throws<InvalidOperationException>(() => mapped.VisitMapNode(run, visits.First(n => n != shop).Id), "the row cannot be visited again after leaving");

        // A visit can be skipped: the fight is won without it and the row's nodes are passed for good.
        RunState skipper = Settled(mapped, Legacy(mapped, 22));
        mapped.ResolveFight(skipper, RunFightResult.Won);
        while (skipper.Offer != null) mapped.Choose(skipper, 0);
        RunMapLayout skipLayout = mapped.MapLayout(skipper);
        var skipped = skipLayout.VisitsAfter(1);
        mapped.ResolveFight(skipper, RunFightResult.Won);
        while (skipper.Offer != null && skipper.Status == RunStatus.Active) mapped.Choose(skipper, 0);
        Check(skipped.All(n => mapped.MapStates(skipper)[n.Id] == RunMapNodeState.Blocked) && skipper.Remix.MapVisits.Count == 0, "the visits of a round are passed once the next fight is won");
        Throws<InvalidOperationException>(() => mapped.VisitMapNode(skipper, skipped[0].Id), "a passed visit cannot be made");

        // The state survives a copy (the profile saves it), and the whole run can be played through the map.
        RunState copy = run.Clone();
        Check(copy.Remix.Map && copy.Remix.MapVisits.SequenceEqual(run.Remix.MapVisits) && mapped.MapStates(copy).All(p => mapped.MapStates(run)[p.Key] == p.Value), "a copy keeps the map and its visits");
        var seen = new HashSet<RunMapKind>();
        foreach (long seed in new long[] { 31, 32, 33 })
        {
            RunState full = Settled(mapped, Legacy(mapped, seed));
            int turn = 0;
            while (full.Status == RunStatus.Active)
            {
                Check(mapped.MapFightOpen(full) && mapped.MapFight(full).Round == full.Round, "each fight opens from the map once the last one is won");
                mapped.ResolveFight(full, RunFightResult.Won);
                while (full.Status == RunStatus.Active && full.Offer != null) mapped.Choose(full, 0);
                if (full.Status != RunStatus.Active) break;
                var row = mapped.MapLayout(full).VisitsAfter(full.BossesDefeated);
                RunMapNode pick = row[turn++ % row.Count];
                seen.Add(pick.Kind);
                mapped.VisitMapNode(full, pick.Id);
                Check(full.Offer != null || pick.Kind == RunMapKind.Event, "a visit shows its offer");
                Leave(mapped, full);
            }
            Check(full.Status == RunStatus.Won && full.Remix.MapVisits.Count == rounds - 1, "a run played through the map is won with one visit for each row (seed " + seed + ")");
        }
        Check(seen.Contains(RunMapKind.Shop) && seen.Contains(RunMapKind.Lab) && seen.Contains(RunMapKind.Event), "shop, lab and event nodes all open their visit");

        // A lost fight ends the run on the map as anywhere.
        RunState lost = Settled(mapped, Legacy(mapped, 41));
        mapped.ResolveFight(lost, RunFightResult.Lost);
        Check(lost.Status == RunStatus.Lost && !mapped.MapFightOpen(lost) && mapped.MapStates(lost).Values.All(s => s != RunMapNodeState.Unlocked), "a lost fight leaves nothing open on the map");
        // ---- Layout version 2 (remix 8.12): no start, a row is the way to one fight, the path only goes forward. ----
        RunState fresh = V2(mapped, 51);
        Check(RunMapLayout.CurrentVersion == 11 && mapped.Start("MAGE", "HERO_08", 51).Remix.MapVersion == RunMapLayout.CurrentVersion, "a new run is started with the newest layout");
        RunMapLayout ahead = mapped.MapLayout(fresh);
        Check(ahead.Version == 2 && ahead.Nodes.All(n => n.Kind != RunMapKind.Start) && ahead.Nodes.Count(n => n.IsFight) == rounds && ahead.Nodes.Count(n => n.Row == 0) == 1 && ahead.Nodes.Single(n => n.Row == 0) == ahead.Fight(1),
            "no start node: the first row is the first fight, alone");
        Check(ahead.Rows == rounds + 1 && ahead.Rows <= RunMapLayout.MaxRows && ahead.Nodes.Count(n => n.Row == ahead.Rows - 1) == 1 && ahead.Nodes.Single(n => n.Row == ahead.Rows - 1).Kind == RunMapKind.FinalBoss,
            "a row for each fight, one for the visits before the final boss; the final boss alone on the last");
        Check(ahead.Nodes.Select(n => n.Id).SequenceEqual(ahead.Nodes.OrderBy(n => n.Row).ThenBy(n => n.Id).Select(n => n.Id)) && ahead.Nodes.Select(n => n.Id).Distinct().Count() == ahead.Nodes.Count, "node ids are unique and rise with the row");
        for (int r = 1; r < rounds - 1; r++)
        {
            var sameRow = ahead.Nodes.Where(n => n.Row == r).ToList();
            Check(sameRow.Count == 4 && sameRow.Count(n => n.IsFight) == 1 && ahead.Fight(r + 1).Row == r && sameRow.Where(n => n.IsVisit).All(n => n.Round == r + 1 && !n.Alone)
                && sameRow.Where(n => n.IsVisit).Select(n => n.Kind).SequenceEqual(new[] { RunMapKind.Shop, RunMapKind.Lab, RunMapKind.Event }),
                "row " + r + " is the fight of round " + (r + 1) + " and the visits that lead to it");
            Check(sameRow.IndexOf(ahead.Fight(r + 1)) == sameRow.Count / 2 && sameRow.Select(n => n.Id).SequenceEqual(sameRow.OrderBy(n => n.Id).Select(n => n.Id)), "the plain fight is in the middle of its row");
        }
        var pure = ahead.Nodes.Where(n => n.Row == ahead.Rows - 2).ToList();
        Check(pure.Count == 3 && pure.All(n => n.IsVisit && n.Alone && n.Round == rounds) && ahead.Nodes.Count(n => n.Alone) == 3, "the visits before the final boss are a row of their own, and only they are alone");
        Check(ahead.Nodes.All(n => n.Children.All(c => ahead.ById(c).Row == n.Row + 1)), "every edge goes to the next row: the path only goes forward");
        Check(ahead.Nodes.Where(n => n.Kind != RunMapKind.FinalBoss).All(n => n.Children.OrderBy(c => c).SequenceEqual(ahead.Nodes.Where(m => m.Row == n.Row + 1).Select(m => m.Id).OrderBy(c => c))),
            "whatever is taken in a row, any node of the next row can be taken after it");
        Check(ahead.Nodes.All(n => n.Children.Count <= 4) && ahead.Nodes.Where(n => n.Row > 0).All(n => ahead.Nodes.Any(p => p.Children.Contains(n.Id))), "no node has more than four edges and every node but the first is reached");
        Check(ahead.Nodes.Where(n => n.IsVisit && !n.Alone).All(n => ahead.VisitsBefore(n.Round).Any(m => m.Id == n.Id)) && ahead.VisitsBefore(1).Count == 0, "nothing leads to the first fight");
        RunMapLayout aheadAgain = mapped.MapLayout(fresh);
        Check(aheadAgain.Nodes.Zip(ahead.Nodes, (a, b) => a.Id == b.Id && a.Kind == b.Kind && a.Row == b.Row && a.Children.SequenceEqual(b.Children)).All(x => x), "the layout is the same every time it is built");
        RunMapLayout aheadNone = RunMapLayout.Build(3, round => new RunMapKind[0], 2);
        Check(aheadNone.Nodes.Count == 3 && aheadNone.Rows == 3 && aheadNone.Nodes.All(n => n.IsFight), "with no visits the map is a line of fights, with no start");
        RunMapLayout aheadTop = RunMapLayout.Build(9, round => new[] { RunMapKind.Shop, RunMapKind.Lab, RunMapKind.Event }, 2);
        Check(aheadTop.Rows == 10 && RunMapLayout.Fits(9, 2) && !RunMapLayout.Fits(10, 2) && RunMapLayout.Fits(8, 2) && !RunMapLayout.Fits(0, 2) && !RunMapLayout.Fits(9, 1), "the newest layout fits nine rounds in the ten rows; the first one eight");
        Throws<ArgumentOutOfRangeException>(() => RunMapLayout.Build(10, round => new RunMapKind[0], 2), "ten rounds do not fit");
        Throws<ArgumentOutOfRangeException>(() => RunMapLayout.Build(3, round => new RunMapKind[0], RunMapLayout.CurrentVersion + 1), "a layout version from the future is refused");
        RunMapLayout aheadOne = RunMapLayout.Build(1, round => new RunMapKind[0], 2);
        Check(aheadOne.Nodes.Count == 1 && aheadOne.Nodes[0].Kind == RunMapKind.FinalBoss, "a run of one round is the final boss alone");
        RunMapLayout aheadEnds = RunMapLayout.Build(8, round => round == 7 ? new RunMapKind[0] : new[] { RunMapKind.Event }, 2);
        Check(aheadEnds.Rows == 8 && aheadEnds.Nodes.All(n => !n.Alone), "with nothing before the final boss there is no row for it");

        // At the start only the first fight is open.
        var aheadStates = mapped.MapStates(fresh);
        Check(aheadStates[ahead.Fight(1).Id] == RunMapNodeState.Unlocked && ahead.Nodes.Where(n => n != ahead.Fight(1)).All(n => aheadStates[n.Id] == RunMapNodeState.Locked) && mapped.MapFightOpen(Settled(mapped, fresh)),
            "at the start the first fight is open and nothing else");

        // The plain fight of a row: its visits are passed.
        RunState plainRun = Settled(mapped, V2(mapped, 52));
        mapped.ResolveFight(plainRun, RunFightResult.Won);
        while (plainRun.Offer != null) mapped.Choose(plainRun, 0);
        RunMapLayout row2 = mapped.MapLayout(plainRun);
        var row2Nodes = row2.Nodes.Where(n => n.Row == 1).ToList();
        var row2States = mapped.MapStates(plainRun);
        Check(row2States[row2.Fight(1).Id] == RunMapNodeState.Complete && row2Nodes.All(n => row2States[n.Id] == RunMapNodeState.Unlocked) && mapped.MapFightOpen(plainRun) && mapped.MapFight(plainRun).Id == row2.Fight(2).Id,
            "after a win every node of the next row is open, the plain fight among them");
        mapped.ResolveFight(plainRun, RunFightResult.Won);
        while (plainRun.Offer != null && plainRun.Status == RunStatus.Active) mapped.Choose(plainRun, 0);
        row2States = mapped.MapStates(plainRun);
        Check(row2States[row2.Fight(2).Id] == RunMapNodeState.Complete && row2Nodes.Where(n => n.IsVisit).All(n => row2States[n.Id] == RunMapNodeState.Blocked) && plainRun.Remix.MapVisits.Count == 0,
            "the plain fight skips its row's visits");
        Throws<InvalidOperationException>(() => mapped.VisitMapNode(plainRun, row2Nodes.First(n => n.IsVisit).Id), "a visit passed cannot be made");

        // A visit: it opens its offer, the node turns into the round's fight, the others of the row are passed.
        RunState routeRun = Settled(mapped, V2(mapped, 53));
        mapped.ResolveFight(routeRun, RunFightResult.Won);
        while (routeRun.Offer != null) mapped.Choose(routeRun, 0);
        RunMapLayout routeLayout = mapped.MapLayout(routeRun);
        RunMapNode lab = routeLayout.VisitsBefore(2).Single(n => n.Kind == RunMapKind.Lab);
        Throws<InvalidOperationException>(() => mapped.VisitMapNode(routeRun, routeLayout.Fight(2).Id), "a fight node is not a visit");
        Throws<InvalidOperationException>(() => mapped.VisitMapNode(routeRun, routeLayout.VisitsBefore(3)[0].Id), "a visit of a later row is not open");
        mapped.VisitMapNode(routeRun, lab.Id);
        Check(mapped.ShopOpen(routeRun) && routeRun.Remix.Shop != null && routeRun.Remix.Shop.Lab && routeRun.Remix.MapVisits.SequenceEqual(new[] { lab.Id }) && !mapped.MapFightOpen(routeRun), "the lab node opens the lab, and the fight waits");
        var routeStates = mapped.MapStates(routeRun);
        Check(routeStates[lab.Id] == RunMapNodeState.Unlocked && routeStates[routeLayout.Fight(2).Id] == RunMapNodeState.Blocked
            && routeLayout.VisitsBefore(2).Where(n => n != lab).All(n => routeStates[n.Id] == RunMapNodeState.Blocked), "the node taken is the one open, the rest of its row passed");
        Throws<InvalidOperationException>(() => mapped.VisitMapNode(routeRun, routeLayout.VisitsBefore(2).First(n => n != lab).Id), "a second way of the row is refused");
        Leave(mapped, routeRun);
        Check(mapped.MapFightOpen(routeRun) && mapped.MapFight(routeRun).Id == lab.Id && mapped.MapFight(routeRun).Round == routeRun.Round, "once the visit is left its node is the fight to play");
        Throws<InvalidOperationException>(() => mapped.VisitMapNode(routeRun, lab.Id), "a visit is made once");
        RunState routeCopy = routeRun.Clone();
        Check(routeCopy.Remix.MapVersion == 2 && mapped.MapFight(routeCopy).Id == mapped.MapFight(routeRun).Id && mapped.MapStates(routeCopy).All(p => mapped.MapStates(routeRun)[p.Key] == p.Value), "a copy keeps the layout version and the way taken");
        mapped.ResolveFight(routeRun, RunFightResult.Won);
        while (routeRun.Offer != null && routeRun.Status == RunStatus.Active) mapped.Choose(routeRun, 0);
        routeStates = mapped.MapStates(routeRun);
        Check(routeStates[lab.Id] == RunMapNodeState.Complete && routeStates[routeLayout.Fight(2).Id] == RunMapNodeState.Blocked && routeLayout.Nodes.Where(n => n.Row == 2).All(n => routeStates[n.Id] == RunMapNodeState.Unlocked),
            "winning through a visit completes its node, and the next row opens");

        // The visits before the final boss: one is made, then the final boss opens.
        RunState late = Settled(mapped, V2(mapped, 54));
        while (late.BossesDefeated < rounds - 1)
        {
            mapped.ResolveFight(late, RunFightResult.Won);
            while (late.Offer != null && late.Status == RunStatus.Active) mapped.Choose(late, 0);
        }
        RunMapLayout lateLayout = mapped.MapLayout(late);
        var lateStates = mapped.MapStates(late);
        RunMapNode finalBoss = lateLayout.Nodes.Single(n => n.Kind == RunMapKind.FinalBoss);
        Check(lateLayout.Nodes.Where(n => n.Alone).All(n => lateStates[n.Id] == RunMapNodeState.Unlocked) && lateStates[finalBoss.Id] == RunMapNodeState.Locked && !mapped.MapFightOpen(late),
            "before the final boss the visits are open and the boss waits");
        RunMapNode lastVisit = lateLayout.Nodes.First(n => n.Alone);
        mapped.VisitMapNode(late, lastVisit.Id);
        Leave(mapped, late);
        lateStates = mapped.MapStates(late);
        Check(lateStates[finalBoss.Id] == RunMapNodeState.Unlocked && mapped.MapFight(late).Id == finalBoss.Id && mapped.MapFightOpen(late) && lateStates[lastVisit.Id] == RunMapNodeState.Complete
            && lateLayout.Nodes.Where(n => n.Alone && n != lastVisit).All(n => lateStates[n.Id] == RunMapNodeState.Blocked), "once one is made the final boss opens");
        mapped.ResolveFight(late, RunFightResult.Won);
        lateStates = mapped.MapStates(late);
        Check(late.Status == RunStatus.Won && lateStates[finalBoss.Id] == RunMapNodeState.Complete && lateStates[lastVisit.Id] == RunMapNodeState.Complete && lateStates.Values.All(s => s == RunMapNodeState.Complete || s == RunMapNodeState.Blocked),
            "winning the final boss completes the map");

        // The whole run played through the map, taking every kind of way.
        var seen2 = new HashSet<RunMapKind>();
        foreach (long seed in new long[] { 61, 62, 63, 64 })
        {
            RunState full = Settled(mapped, V2(mapped, seed));
            int turn = (int)seed;
            int fights = 0, made = 0;
            while (full.Status == RunStatus.Active)
            {
                RunMapLayout fl = mapped.MapLayout(full);
                var open = mapped.MapStates(full).Where(p => p.Value == RunMapNodeState.Unlocked).Select(p => fl.ById(p.Key)).OrderBy(n => n.Id).ToList();
                Check(open.Count > 0 && open.Select(n => n.Row).Distinct().Count() == 1, "the open nodes are always one row (seed " + seed + ")");
                RunMapNode pick = open[turn++ % open.Count];
                if (pick.IsVisit && !full.Remix.MapVisits.Contains(pick.Id))
                {
                    seen2.Add(pick.Kind);
                    mapped.VisitMapNode(full, pick.Id);
                    made++;
                    Leave(mapped, full);
                    continue;
                }
                Check(mapped.MapFightOpen(full) && mapped.MapFight(full).Id == pick.Id && pick.Round == full.Round, "the node picked is the fight to play (seed " + seed + ")");
                mapped.ResolveFight(full, RunFightResult.Won);
                fights++;
                while (full.Status == RunStatus.Active && full.Offer != null) mapped.Choose(full, 0);
            }
            Check(full.Status == RunStatus.Won && fights == rounds && full.Remix.MapVisits.Count == made, "a run played through the version 2 map is won with all its fights (seed " + seed + ")");
            Check(mapped.MapStates(full).Values.All(s => s == RunMapNodeState.Complete || s == RunMapNodeState.Blocked) && mapped.MapStates(full).Count(p => p.Value == RunMapNodeState.Complete) == rounds + full.Remix.MapVisits.Count(v => mapped.MapLayout(full).ById(v).Alone),
                "a won run has one node done for each fight (a visit on its row is that fight), plus the visit before the final boss, and none for a way not taken (seed " + seed + ")");
        }
        Check(seen2.Contains(RunMapKind.Shop) && seen2.Contains(RunMapKind.Lab) && seen2.Contains(RunMapKind.Event), "shop, lab and event nodes all lead to their visit");

        // A lost fight ends the run with nothing open.
        RunState lostAhead = Settled(mapped, V2(mapped, 71));
        mapped.ResolveFight(lostAhead, RunFightResult.Lost);
        Check(lostAhead.Status == RunStatus.Lost && !mapped.MapFightOpen(lostAhead) && mapped.MapStates(lostAhead).Values.All(s => s != RunMapNodeState.Unlocked), "a lost fight leaves nothing open on the version 2 map");

        // A run saved with the first layout keeps it, whatever the newest one is.
        RunState saved = Legacy(mapped, 81);
        RunMapLayout old1 = mapped.MapLayout(saved);
        Check(saved.Remix.MapVersion == 0 && old1.Version == 1 && old1.Nodes[0].Kind == RunMapKind.Start && old1.Rows == rounds + 2 && mapped.MapLayout(saved.Clone()).Nodes.Count == old1.Nodes.Count,
            "a run saved without a layout version keeps the first layout, copy included");
        RunState oldRun = Settled(mapped, saved);
        mapped.ResolveFight(oldRun, RunFightResult.Won);
        while (oldRun.Offer != null) mapped.Choose(oldRun, 0);
        mapped.VisitMapNode(oldRun, mapped.MapLayout(oldRun).VisitsAfter(1).First(n => n.Kind == RunMapKind.Lab).Id);
        Leave(mapped, oldRun);
        Check(oldRun.Remix.MapVersion == 0 && mapped.MapFightOpen(oldRun) && mapped.MapFight(oldRun).Round == 2 && mapped.MapFight(oldRun).Kind == RunMapKind.Fight, "a run of the first layout plays on as it did");
        return checks;
    }

    // A run as one saved before remix 8.12 has it: the first layout (MapVersion 0).
    private static RunState Legacy(RunEngine engine, long seed)
    {
        RunState state = engine.Start("MAGE", "HERO_08", seed);
        state.Remix.MapVersion = 0;
        return state;
    }

    // A run of the second layout (remix 8.12 to 8.13): the newest one is the third.
    private static RunState V2(RunEngine engine, long seed)
    {
        RunState state = engine.Start("MAGE", "HERO_08", seed);
        state.Remix.MapVersion = 2;
        return state;
    }

    private static void Leave(RunEngine engine, RunState state)
    {
        while (state.Offer != null)
        {
            if (state.Offer.Kind == RunRewardKind.Shop) engine.Skip(state);
            else engine.Choose(state, 0);
        }
    }

    // The run's starting choices made (first option every time).
    private static RunState Settled(RunEngine engine, RunState state)
    {
        while (state.Offer != null) engine.Choose(state, 0);
        return state;
    }

    private static RunState Won(RunEngine engine, long seed)
    {
        RunState state = Settled(engine, engine.Start("MAGE", "HERO_08", seed));
        engine.ResolveFight(state, RunFightResult.Won);
        return state;
    }
}
