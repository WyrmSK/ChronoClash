using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;

// remix 8.25, one revive per run (plugin/Runs/RunEngineRevive.cs): the first defeat can be revived and (remix 8.37) its row is given
// back, the killer included; a second defeat or a defeat in an optional fight ends the run; the final boss is fought again.
internal static class RunRevive825Tests
{
    private static int checks;

    private static void Check(bool condition, string message)
    {
        if (!condition) throw new InvalidOperationException("FAIL: revive 8.25: " + message);
        checks++;
    }

    internal static int Run(Func<string, bool> isPlayable, Func<string, bool> isLabelled, Func<string, IEnumerable<string>> cardsOfClass)
    {
        checks = 0;
        string fixture = File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "fixtures", "complete-run.json"));
        string head = "\"version\": 1, \"rerollsPerOffer\": 1, " + Program.ShopBlock + " " + Program.LabBlock + " \"map\": { \"eliteChance\": 0 }, ";
        RunDefinition def = RunDefinition.Parse(Program.WithLabRounds(Program.WithShopRounds(fixture)).Replace("\"version\": 1,", head));
        var engine = new RunEngine(RunAdmission.Evaluate(def, isPlayable, isLabelled, cardsOfClass, RunAffixCards.Engine), allowIncomplete: true) { MapRuns = true };

        // Off by default: a defeat ends the run as before.
        RunState plain = Settled(engine, engine.Start("MAGE", "HERO_08", 301));
        engine.SelectMapFight(plain, FirstFight(engine, plain).Id);
        engine.ResolveFight(plain, RunFightResult.Lost);
        Check(plain.Status == RunStatus.Lost && !engine.CanRevive(plain) && !plain.Remix.RevivePending, "revive is off until the screen asks for it");

        engine.ReviveEnabled = true;
        FirstDefeat(engine, def);
        SecondDefeat(engine);
        OptionalDefeat(engine);
        FinalBoss(engine, def);
        NoMap(engine);
        return checks;
    }

    private static RunState Settled(RunEngine engine, RunState state)
    {
        while (state.Offer != null && state.Status == RunStatus.Active)
        {
            if (state.Offer.Kind == RunRewardKind.Shop) engine.Skip(state);
            else engine.Choose(state, 0);
        }
        return state;
    }

    // Plays (and wins) rows until the one to play has two round fights open.
    private static RunState ToRowWithTwo(RunEngine engine)
    {
        RunState run = Settled(engine, engine.Start("MAGE", "HERO_08", 301));
        for (int guard = 0; guard < 12; guard++)
        {
            RunMapLayout layout = engine.MapLayout(run);
            var open = layout.Nodes.Where(n => engine.MapState(run, layout, n) == RunMapNodeState.Unlocked).OrderBy(n => n.Id).ToList();
            if (open.Count(n => n.IsRoundFight) >= 2) return run;
            RunMapNode fight = open.FirstOrDefault(n => n.IsRoundFight);
            if (fight != null) { engine.SelectMapFight(run, fight.Id); engine.ResolveFight(run, RunFightResult.Won); }
            else engine.VisitMapNode(run, open.First(n => n.IsVisit).Id);
            Settled(engine, run);
        }
        throw new InvalidOperationException("FAIL: revive 8.25: no row with two fights");
    }

    private static RunMapNode FirstFight(RunEngine engine, RunState state)
    {
        RunMapLayout layout = engine.MapLayout(state);
        return layout.Nodes.Where(n => n.IsRoundFight && engine.MapState(state, layout, n) == RunMapNodeState.Unlocked).OrderBy(n => n.Id).First();
    }

    private static void FirstDefeat(RunEngine engine, RunDefinition def)
    {
        RunState run = ToRowWithTwo(engine);
        RunMapLayout layout = engine.MapLayout(run);
        RunMapNode killer = FirstFight(engine, run);
        var siblings = layout.Nodes.Where(n => n.Row == killer.Row && n.IsRoundFight && n.Id != killer.Id).ToList();
        Check(siblings.Count > 0, "the row has two fights");
        engine.SelectMapFight(run, killer.Id);
        engine.ResolveFight(run, RunFightResult.Lost);
        Check(run.Status == RunStatus.Lost && run.Remix.RevivePending && engine.CanRevive(run) && run.LostTo == killer.Boss, "the first defeat can be revived");

        // Not finalized while the revive is on offer; a reload keeps it (the state copies as the save does).
        engine.MarkRunEndSeen(run);
        Check(!run.RunEndSeen, "the run end is not seen while the revive is on offer");
        RunState again = run.Clone();
        Check(engine.CanRevive(again), "a copy of the state keeps the pending revive");

        engine.Revive(run);
        Check(run.Status == RunStatus.Active && run.NextBoss != null && run.Remix.ReviveUsed && !run.Remix.RevivePending && !engine.CanRevive(run), "revive: the run is active, its revive used");
        var states = engine.MapStates(run);
        // remix 8.37: the row is given back, the killer too (no fight is locked).
        Check(states[killer.Id] == RunMapNodeState.Unlocked && run.Remix.LockedNodes.Count == 0 && run.Remix.MapFightNode == 0 && !run.Remix.MapPath.Contains(killer.Id),
            "revive: the killer can be picked again");
        Check(siblings.Any(s => states[s.Id] == RunMapNodeState.Unlocked), "revive: the other fight of the row is open too");
        RunState rematch = run.Clone();
        engine.SelectMapFight(rematch, killer.Id);
        Check(rematch.Remix.MapFightNode == killer.Id && rematch.NextBoss == killer.Boss, "revive: the killer is fought again when picked");
        engine.SelectMapFight(run, siblings.First(s => states[s.Id] == RunMapNodeState.Unlocked).Id);
        Check(run.Remix.MapFightNode != killer.Id && run.Remix.MapFightNode != 0 && !run.Remix.MapPath.Contains(killer.Id), "revive: the sibling is the fight");

        // Declined: ends the run.
        RunState declined = again.Clone();
        engine.Decline(declined);
        Check(!engine.CanRevive(declined) && declined.Status == RunStatus.Lost && !declined.Remix.RevivePending, "decline: the run is lost for good");
        engine.MarkRunEndSeen(declined);
        Check(declined.RunEndSeen, "decline: its end can be seen");
        Throws(() => engine.Revive(declined), "decline: no revive after it");
        // A conceded fight is a Lost result: it can be revived as well (same path).
    }

    private static void SecondDefeat(RunEngine engine)
    {
        RunState run = ToRowWithTwo(engine);
        engine.SelectMapFight(run, FirstFight(engine, run).Id);
        engine.ResolveFight(run, RunFightResult.Lost);
        engine.Revive(run);
        engine.EnsureMapFight(run);
        engine.ResolveFight(run, RunFightResult.Lost);
        Check(run.Status == RunStatus.Lost && !run.Remix.RevivePending && !engine.CanRevive(run), "the second defeat ends the run");
        engine.MarkRunEndSeen(run);
        Check(run.RunEndSeen, "the second defeat's end is seen at once");
    }

    private static void OptionalDefeat(RunEngine engine)
    {
        RunState run = null;
        RunMapNode optional = null;
        for (int seed = 301; seed < 401; seed++)
        {
            run = Settled(engine, engine.Start("MAGE", "HERO_08", seed));
            RunMapLayout map = engine.MapLayout(run);
            optional = map.Nodes.Single(n => n.Row == 2 && n.Kind == RunMapKind.Optional);
            if (optional.Children.Count == map.Nodes.Count(n => n.Row == 3)) break;
        }
        RunMapLayout layout = engine.MapLayout(run);
        for (int guard = 0; guard < 10 && run.Remix.MapPath.Count < 2; guard++)
        {
            engine.SelectMapFight(run, layout.Nodes.First(n => n.Row == run.Remix.MapPath.Count && engine.MapStates(run)[n.Id] == RunMapNodeState.Unlocked
                && n.IsFight && layout.Reachable(new[] { n.Id }).Contains(optional.Id)).Id);
            engine.ResolveFight(run, RunFightResult.Won);
            Settled(engine, run);
        }
        engine.SelectMapFight(run, optional.Id);
        engine.ResolveFight(run, RunFightResult.Lost);
        Check(run.Status == RunStatus.Lost && !run.Remix.RevivePending && !engine.CanRevive(run), "a defeat in an optional fight ends the run");
    }

    private static void FinalBoss(RunEngine engine, RunDefinition def)
    {
        RunState run = Settled(engine, engine.Start("MAGE", "HERO_08", 301));
        RunMapLayout layout = engine.MapLayout(run);
        RunMapNode final = layout.Nodes.Single(n => n.Kind == RunMapKind.FinalBoss);
        // Walk to the row before the final boss through the first child of each node.
        RunMapNode node = layout.Nodes.First(n => n.Row == 0);
        var path = new List<int> { node.Id };
        while (node.Row < final.Row - 1) { node = layout.ById(node.Children[0]); path.Add(node.Id); }
        run.Remix.MapPath = path;
        run.BossesDefeated = def.Rounds.Count - 1;
        engine.SelectMapFight(run, final.Id);
        engine.ResolveFight(run, RunFightResult.Lost);
        Check(engine.CanRevive(run), "the final boss defeat can be revived");
        engine.Revive(run);
        Check(run.Status == RunStatus.Active && run.Remix.MapFightNode == final.Id && run.NextBoss == final.Boss && run.Remix.LockedNodes.Count == 0, "the final boss is fought again, not locked");
        engine.ResolveFight(run, RunFightResult.Lost);
        Check(run.Status == RunStatus.Lost && !engine.CanRevive(run), "the final boss second defeat ends the run");
    }

    private static void NoMap(RunEngine engine)
    {
        var plain = new RunEngine(engine.Admission, allowIncomplete: true) { ReviveEnabled = true };
        RunState run = Settled(plain, plain.Start("MAGE", "HERO_08", 301));
        string boss = run.NextBoss;
        plain.ResolveFight(run, RunFightResult.Lost);
        Check(plain.CanRevive(run), "no map: the defeat can be revived");
        plain.Revive(run);
        Check(run.Status == RunStatus.Active && run.NextBoss == boss, "no map: the same boss is fought again");
    }

    private static void Throws(Action action, string message)
    {
        try { action(); }
        catch (InvalidOperationException) { checks++; return; }
        throw new InvalidOperationException("FAIL: revive 8.25: " + message);
    }
}
