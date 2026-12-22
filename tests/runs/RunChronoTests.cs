using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;

// remix 9.13 ("chronos", RunChronoOptions): which fights of a run may give each side its chrono. Program.Main calls Run and adds the
// checks to its count; when a chrono is cast, and what it does, is engine-proof's (RunChronoProof).
internal static class RunChronoTests
{
    private static int checks;

    private static void Check(bool condition, string message)
    {
        if (!condition) throw new InvalidOperationException("FAIL: chronos: " + message);
        checks++;
    }

    internal static int Run(Func<string, bool> playable, Func<string, bool> labelled, Func<string, IEnumerable<string>> classCards)
    {
        checks = 0;
        string shipped = File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "data", "runs", "loot-v1.json"));
        RunDefinition Def(string extra) => RunDefinition.Parse(shipped.Replace("\"version\": 1,", "\"version\": 1, " + extra));
        foreach (string wrong in new[] { "{}", "{ \"fromRound\": 0, \"perRun\": 2 }", "{ \"fromRound\": 9, \"perRun\": 2 }", "{ \"fromRound\": 5, \"perRun\": 0 }", "{ \"fromRound\": 5, \"perRun\": 2, \"each\": 1 }" })
        {
            bool refused = false;
            try { Def("\"chronos\": " + wrong + ", "); }
            catch (InvalidDataException) { refused = true; }
            Check(refused, wrong + " is refused");
        }

        foreach (bool on in new[] { false, true })
        {
            RunDefinition definition = Def(on ? "\"chronos\": { \"fromRound\": 5, \"perRun\": 2 }, " : "");
            var engine = new RunEngine(RunAdmission.Evaluate(definition, playable, labelled, classCards, RunAffixCards.Engine), allowIncomplete: true);
            RunState run = engine.Start("MAGE", "HERO_08", 11);
            int fights = 0;
            while (run.Status == RunStatus.Active)
            {
                while (run.Offer != null) engine.Choose(run, 0);
                RunEncounter next = engine.NextEncounter(run);
                EncounterSpec spec = next.ToSpec(definition);
                bool late = on && next.Round >= 5;
                Check(spec.PlayerChronos == late && spec.NpcChronos == late, "only from the fifth fight, for both sides (" + on + ", " + next.Round + ")");
                if (late)
                {
                    RunState spent = run.Clone();
                    spent.Remix.PlayerChronos = 2;
                    spent.Remix.BossChronos = 1;
                    Check(!spent.Remix.IsEmpty && spent.Clone().Remix.PlayerChronos == 2 && spent.Clone().Remix.BossChronos == 1, "the uses are kept");
                    spec = engine.NextEncounter(spent).ToSpec(definition);
                    Check(!spec.PlayerChronos && spec.NpcChronos, "a side that used its two gets no more; the other still does");
                }
                engine.ResolveFight(run, RunFightResult.Won);
                fights++;
            }
            Check(fights == definition.Rounds.Count, "the whole run is played (" + fights + ")");
        }
        return checks;
    }
}
