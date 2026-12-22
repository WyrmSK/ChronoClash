using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;

// remix 9.14 ("companions", RunCompanionOptions): which companion each side has in each fight of a run. Program.Main calls Run and adds
// the checks to its count; what a companion does is engine-proof's (RunCompanionProof).
internal static class RunCompanionTests
{
    private static int checks;

    private static void Check(bool condition, string message)
    {
        if (!condition) throw new InvalidOperationException("FAIL: companions: " + message);
        checks++;
    }

    internal static int Run(Func<string, bool> playable, Func<string, bool> labelled, Func<string, IEnumerable<string>> classCards)
    {
        checks = 0;
        string shipped = File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "data", "runs", "loot-v1.json"));
        RunDefinition Def(string extra) => RunDefinition.Parse(shipped.Replace("\"version\": 1,", "\"version\": 1, " + extra));
        foreach (string wrong in new[] { "{ \"player\": [0], \"boss\": [] }", "{ \"player\": [2, 2], \"boss\": [] }", "{ \"player\": [5, 2], \"boss\": [] }", "{ \"player\": [2], \"boss\": [9] }",
            "{ \"player\": [1, 2, 3, 4], \"boss\": [] }", "{ \"player\": [2], \"boss\": [2], \"each\": 1 }" })
        {
            bool refused = false;
            try { Def("\"companions\": " + wrong + ", "); }
            catch (InvalidDataException) { refused = true; }
            Check(refused, wrong + " is refused");
        }
        Check(RunCompanionOptions.Kinds.SequenceEqual(Enum.GetNames(typeof(SabberStoneCore.CardSets.Client.Adventures.DungeonRun.CompanionKind)).Select(n => n.ToLowerInvariant())), "the engine's kinds");

        var mine = new HashSet<string>();
        foreach (bool on in new[] { false, true })
            for (int seed = 1; seed <= (on ? 40 : 1); seed++)
            {
                RunDefinition definition = Def(on ? "\"companions\": { \"player\": [2, 5, 7], \"boss\": [3, 5, 7] }, " : "");
                var engine = new RunEngine(RunAdmission.Evaluate(definition, playable, labelled, classCards, RunAffixCards.Engine), allowIncomplete: true);
                RunState run = engine.Start("MAGE", "HERO_08", seed);
                string kind = null;
                while (run.Status == RunStatus.Active)
                {
                    while (run.Offer != null) engine.Choose(run, 0);
                    RunEncounter next = engine.NextEncounter(run);
                    EncounterSpec spec = next.ToSpec(definition);
                    int Form(string key) => key == null ? 0 : int.Parse(key.Split('-')[1]);
                    Check(Form(spec.PlayerCompanion) == (!on || next.Round < 2 ? 0 : next.Round < 5 ? 1 : next.Round < 7 ? 2 : 3), "the player's form in round " + next.Round + ": " + spec.PlayerCompanion);
                    Check(Form(spec.NpcCompanion) == (!on || next.Round < 3 ? 0 : next.Round < 5 ? 1 : next.Round < 7 ? 2 : 3), "the boss's form in round " + next.Round + ": " + spec.NpcCompanion);
                    if (spec.PlayerCompanion != null)
                    {
                        string now = spec.PlayerCompanion.Split('-')[0];
                        Check(kind == null || kind == now, "the same one all the run");
                        mine.Add(kind = now);
                        Check(spec.NpcCompanion == null || spec.NpcCompanion.Split('-')[0] != kind, "the boss's is another kind");
                        EncounterSpec again = engine.NextEncounter(run.Clone()).ToSpec(definition);
                        Check(again.PlayerCompanion == spec.PlayerCompanion && again.NpcCompanion == spec.NpcCompanion, "the same after loading the run");
                    }
                    engine.ResolveFight(run, RunFightResult.Won);
                }
            }
        Check(mine.Count == RunCompanionOptions.Kinds.Length, "every kind can be found (" + mine.Count + ")");
        Sounds();
        return checks;
    }

    // The sound a companion joins with (RunWave): a mono 16-bit file with a chunk of another kind before its samples.
    private static void Sounds()
    {
        byte[] Text(string s) => s.Select(c => (byte)c).ToArray();
        byte[] Long(int v) => BitConverter.GetBytes(v);
        byte[] Short(int v) => BitConverter.GetBytes((short)v);
        byte[] Wave(int bits) => new[] { Text("RIFF"), Long(0), Text("WAVE"), Text("fmt "), Long(16), Short(1), Short(1), Long(22050), Long(44100), Short(2), Short(bits),
            Text("LIST"), Long(3), new byte[4], Text("data"), Long(6), Short(0), Short(16384), Short(-32768) }.SelectMany(b => b).ToArray();
        float[] read = RunWave.Read(Wave(16), out int channels, out int rate);
        Check(channels == 1 && rate == 22050 && read.SequenceEqual(new[] { 0f, .5f, -1f }), "a WAV file's samples");
        foreach (byte[] wrong in new[] { null, new byte[4], Wave(8), Wave(16).Take(50).ToArray() })
        {
            bool refused = false;
            try { RunWave.Read(wrong, out _, out _); } catch (FormatException) { refused = true; }
            Check(refused, "a wrong WAV file is refused");
        }
    }
}
