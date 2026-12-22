using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;

// remix 9.3 (the user: "we go from battle 1 to battle 2 out of nowhere; put a training node in the middle, only that node, and let me
// pick 3 special hero powers there"; "if you leave without picking any you go on with yours"): the map's training row
// (RunMapLayout.TrainingVersion, RunTrainingOptions), played with the starting hero power choice off, as the plugin has it.
// Program.Main calls Run and adds the checks to its count.
internal static class RunTrainingTests
{
    private static int checks;

    private static void Check(bool condition, string message)
    {
        if (!condition) throw new InvalidOperationException("FAIL: training: " + message);
        checks++;
    }

    private static void Refused(Action action, string message)
    {
        try { action(); }
        catch (InvalidDataException) { checks++; return; }
        throw new InvalidOperationException("FAIL: training: " + message);
    }

    private static string Read(params string[] parts) => File.ReadAllText(Path.Combine(new[] { AppContext.BaseDirectory }.Concat(parts).ToArray()));

    private static readonly Dictionary<string, string> ClassHero = new Dictionary<string, string>(StringComparer.Ordinal) {
        { "WARRIOR", "HERO_01" }, { "SHAMAN", "HERO_02" }, { "ROGUE", "HERO_03" }, { "PALADIN", "HERO_04" }, { "HUNTER", "HERO_05" },
        { "DRUID", "HERO_06" }, { "WARLOCK", "HERO_07" }, { "MAGE", "HERO_08" }, { "PRIEST", "HERO_09" } };

    private static string Signature(RunMapLayout map) => string.Join("|", map.Nodes.Select(n => n.Id + ":" + n.Kind + ":" + n.Boss + ":" + string.Join(",", n.Children)));

    // Every offer of the run taken (its first option; a shop is left).
    private static RunState Settle(RunEngine engine, RunState run)
    {
        while (run.Offer != null && run.Status == RunStatus.Active)
            if (run.Offer.Kind == RunRewardKind.Shop) engine.Skip(run); else engine.Choose(run, 0);
        return run;
    }

    internal static int Run(Func<string, bool> playable, Func<string, bool> labelled, Func<string, IEnumerable<string>> classCards)
    {
        checks = 0;
        string shipped = Read("data", "runs", "loot-v1.json");
        var rows = NpcWorldJson.Object(NpcWorldJson.Object(NpcWorldJson.Parser(Read("remix", "training.json")))["byClass"]);
        string Json(string cls) => "\"" + cls + "\": [" + string.Join(", ", NpcWorldJson.Strings(rows, cls, required: true).Select(id => "\"" + id + "\"")) + "]";
        string block = "\"training\": { " + string.Join(", ", rows.Keys.Select(Json)) + " }, ";
        RunDefinition Def(string extra) => RunDefinition.Parse(shipped.Replace("\"version\": 1,", "\"version\": 1, " + Program.ShopBlock + " \"smithy\": {}, \"camp\": {}, " + extra));
        RunEngine Engine(string extra) => new RunEngine(RunAdmission.Evaluate(Def(extra), playable, labelled, classCards, RunAffixCards.Engine), allowIncomplete: true)
            { HeroPowerChoiceOff = true, MapRuns = true };
        RunEngine engine = Engine(block), without = Engine("");

        Refused(() => Def("\"training\": { \"BARD\": [\"A\", \"B\", \"C\"] }, "), "an unknown class is refused");
        Refused(() => Def("\"training\": { \"MAGE\": [\"A\", \"B\"] }, "), "two powers are refused");
        Refused(() => Def("\"training\": { \"MAGE\": [\"A\", \"B\", \"B\"] }, "), "a power listed twice is refused");
        Refused(() => Def("\"map\": { \"visits\": [\"shop\", \"training\"] }, "), "the training is no visit of the choice rows");
        Check(RunMapLayout.TrainingVersion == 11 && RunMapLayout.CurrentVersion >= RunMapLayout.TrainingVersion, "new runs are on a layout with the training");

        int fights = 0;
        foreach (string cls in ClassHero.Keys)
        {
            var powers = NpcWorldJson.Strings(rows, cls, required: true).ToList();
            for (long seed = 1; seed <= 6; seed++)
            {
                RunState run = engine.Start(cls, ClassHero[cls], seed);
                RunState old = run.Clone();
                Settle(engine, run);
                RunMapLayout map = engine.MapLayout(run);
                var training = map.Nodes.Where(n => n.Kind == RunMapKind.Training).ToList();
                string where = " (" + cls + ", seed " + seed + ")";
                Check(training.Count == 1 && training[0].Row == 1 && map.Nodes.Count(n => n.Row == 1) == 1 && map.Nodes.Where(n => n.Row == 0).All(n => n.IsFight && n.Round == 1 && n.Children.SequenceEqual(new[] { training[0].Id }))
                    && map.Nodes.Where(n => n.Row == 2).All(n => n.IsRoundFight && n.Round == 2) && training[0].Children.SequenceEqual(map.Nodes.Where(n => n.Row == 2).Select(n => n.Id)),
                    "one node alone between the first fight and the second one's two bosses" + where);
                Check(run.NextBoss == engine.PreviewFirstBoss(seed, cls) && run.NextBoss == engine.PreviewFirstBoss(seed), "the first boss is the one the picker showed" + where);
                Check(engine.MapState(run, map, training[0]) == RunMapNodeState.Locked, "closed until the first fight is won" + where);

                // A run saved on the layout before keeps its map, training or not in the definition.
                old.Remix.MapVersion = RunMapLayout.TrainingVersion - 1;
                RunState twin = without.Start(cls, ClassHero[cls], seed);
                twin.Remix.MapVersion = old.Remix.MapVersion;
                Check(Signature(engine.MapLayout(old)) == Signature(without.MapLayout(twin)) && engine.MapLayout(old).Nodes.All(n => n.Kind != RunMapKind.Training), "a run saved before keeps its map" + where);
                old.Remix.HeroPower = powers[0];
                Check(engine.ServedHeroPower(old) == null, "a power a run saved before holds stays off" + where);

                engine.SelectMapFight(run, map.Nodes.First(n => n.Row == 0).Id);
                Check(engine.NextEncounter(run).HeroPower == null, "the first fight is played with the hero's own power" + where);
                engine.ResolveFight(run, RunFightResult.Won);
                Settle(engine, run);
                Check(engine.MapStates(run).Where(p => p.Value == RunMapNodeState.Unlocked).Select(p => p.Key).SequenceEqual(new[] { training[0].Id }), "after it the training is the one way on" + where);
                int step = run.Step;
                string boss = run.NextBoss;
                engine.VisitMapNode(run, training[0].Id);
                Check(run.Offer?.Kind == RunRewardKind.Training && run.Offer.Options.Select(o => o.Cards.Single()).SequenceEqual(powers) && run.Step == step,
                    "it shows the class's three powers, the same every run, drawing nothing" + where);
                Check(engine.CanSkip(run) && engine.RerollsLeft(run) == 0 && !engine.ShopOpen(run), "it can be left, never rerolled, and is no shop" + where);

                // Left without choosing: the hero's own power, and the way on is open.
                RunState left = run.Clone();
                int deck = left.Deck.Count;
                engine.Skip(left);
                Check(left.Offer == null && left.Remix.HeroPower == null && engine.ServedHeroPower(left) == null && left.Deck.Count == deck
                    && engine.MapStates(left).Where(p => p.Value == RunMapNodeState.Unlocked).Select(p => p.Key).SequenceEqual(training[0].Children), "leaving it keeps the run's own power" + where);
                engine.SelectMapFight(left, training[0].Children[0]);
                Check(engine.NextEncounter(left).HeroPower == null, "and the second fight is played with it" + where);

                int pick = (int)(seed % 3);
                engine.Choose(run, pick);
                Check(run.Offer == null && run.Deck.Count == deck && run.NextBoss == boss && run.Remix.HeroPower == powers[pick] && engine.ServedHeroPower(run) == powers[pick]
                    && run.Clone().Remix.HeroPower == powers[pick] && engine.FightHeroPower(run) == powers[pick], "the power chosen is the run's, and joins no deck" + where);

                // The rest of the run: every fight plays it, no other row has a training, and the discount never takes it below (1).
                int cost = engine.HeroPowerCost(run);
                run.Remix.HeroPowerDiscount = 5;
                Check(engine.CampHeroPowerDiscount(run) == Math.Max(0, cost - 1), "the smithy's discount stops at (1): " + powers[pick] + " costs (" + cost + ")" + where);
                run.Remix.HeroPowerDiscount = 0;
                for (int guard = 0; guard < 200 && run.Status == RunStatus.Active; guard++)
                {
                    Settle(engine, run);
                    var open = engine.MapStates(run).Where(p => p.Value == RunMapNodeState.Unlocked).Select(p => map.ById(p.Key)).OrderBy(n => n.Id).ToList();
                    RunMapNode fight = open.FirstOrDefault(n => n.IsRoundFight);
                    if (fight == null) { engine.VisitMapNode(run, open.First(n => n.IsVisit).Id); Check(run.Offer?.Kind != RunRewardKind.Training, "one training a run" + where); continue; }
                    engine.SelectMapFight(run, fight.Id);
                    RunEncounter encounter = engine.NextEncounter(run);
                    Check(encounter.HeroPower == powers[pick] && encounter.ToSpec(engine.Definition).PlayerHeroPower == powers[pick], "every later fight plays the power" + where);
                    fights++;
                    engine.ResolveFight(run, RunFightResult.Won);
                }
                Check(run.Status == RunStatus.Won, "the run is won through every round" + where);
            }
        }
        Check(without.MapLayout(Settle(without, without.Start("MAGE", "HERO_08", 5))).Nodes.All(n => n.Kind != RunMapKind.Training), "no training without the definition's block");
        Console.WriteLine("training 9.3: 9 classes, " + fights + " fights played with a power of the training");
        return checks;
    }
}
