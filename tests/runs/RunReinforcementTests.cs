using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;

// remix 9.17 ("reinforcements", RunReinforcementOptions): which one each side can call in each fight of a run. Program.Main calls Run and
// adds the checks to its count; what they do is engine-proof's (RunReinforcementProof).
internal static class RunReinforcementTests
{
    private static int checks;

    private static void Check(bool condition, string message)
    {
        if (!condition) throw new InvalidOperationException("FAIL: reinforcements: " + message);
        checks++;
    }

    internal static int Run(Func<string, bool> playable, Func<string, bool> labelled, Func<string, IEnumerable<string>> classCards)
    {
        checks = 0;
        string shipped = File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "data", "runs", "loot-v1.json"));
        RunDefinition Def(string extra) => RunDefinition.Parse(shipped.Replace("\"version\": 1,", "\"version\": 1, " + extra));
        foreach (string wrong in new[] { "{ \"player\": 9 }", "{ \"boss\": -1 }", "{ \"player\": 3, \"each\": 1 }" })
        {
            bool refused = false;
            try { Def("\"reinforcements\": " + wrong + ", "); }
            catch (InvalidDataException) { refused = true; }
            Check(refused, wrong + " is refused");
        }
        Check(RunReinforcementOptions.Kinds.SequenceEqual(Enum.GetNames(typeof(SabberStoneCore.CardSets.Client.Adventures.DungeonRun.ReinforcementKind)).Select(n => n.ToLowerInvariant())), "the engine's, in its order");
        var heroes = RunReinforcementOptions.HeroKinds.ToList();

        var mine = new HashSet<string>();
        foreach (bool on in new[] { false, true })
            for (int seed = 1; seed <= (on ? 80 : 1); seed++)
            {
                RunDefinition definition = Def(on ? "\"reinforcements\": { \"player\": 3, \"boss\": 4 }, " : "");
                var engine = new RunEngine(RunAdmission.Evaluate(definition, playable, labelled, classCards, RunAffixCards.Engine), allowIncomplete: true);
                RunState run = engine.Start("MAGE", "HERO_08", seed);
                string kind = null;
                while (run.Status == RunStatus.Active)
                {
                    while (run.Offer != null) engine.Choose(run, 0);
                    RunEncounter next = engine.NextEncounter(run);
                    EncounterSpec spec = next.ToSpec(definition);
                    Check((spec.PlayerReinforcement != null) == (on && next.Round >= 3) && (spec.NpcReinforcement != null) == (on && next.Round >= 4), "from its round: " + next.Round);
                    if (spec.PlayerReinforcement != null)
                    {
                        Check((kind == null || kind == spec.PlayerReinforcement) && heroes.Contains(spec.PlayerReinforcement) && spec.PlayerReinforcement != "jaina", "one hero for the run, not the player's: " + spec.PlayerReinforcement);
                        mine.Add(kind = spec.PlayerReinforcement);
                        Check(spec.NpcReinforcement == null || !heroes.Contains(spec.NpcReinforcement), "the boss's is a villain");
                        EncounterSpec again = engine.NextEncounter(run.Clone()).ToSpec(definition);
                        Check(again.PlayerReinforcement == spec.PlayerReinforcement && again.NpcReinforcement == spec.NpcReinforcement, "the same after loading the run");
                    }
                    engine.ResolveFight(run, RunFightResult.Won);
                }
            }
        Check(mine.Count == heroes.Count - 1, "every other hero can join (" + mine.Count + ")");

        var options = new RunReinforcementOptions { Player = 1, Boss = 1 };
        foreach (string boss in new[] { "DALA_BOSS_23h", "LOEA16_1", "LOOTA_BOSS_15h", "LOOTA_BOSS_18h" })
        {
            var theirs = Enumerable.Range(1, 400).Select(seed => options.BossAt(seed, boss, 3)).ToHashSet();
            Check(theirs.Count == (boss == "LOOTA_BOSS_18h" ? 10 : 9) && !theirs.Contains(boss == "DALA_BOSS_23h" ? "sharky" : boss == "LOEA16_1" ? "rafaam" : boss == "LOOTA_BOSS_15h" ? "twins" : ""), "a boss never calls itself: " + boss);
        }
        return checks;
    }
}
