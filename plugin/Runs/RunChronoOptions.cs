using System.Collections.Generic;
using System.IO;
using System.Linq;

// "chronos" (remix 9.13): {"fromRound": R, "perRun": N}. From round R on, the side that is far behind in a fight gets a chrono, once a
// fight (the engine's RunChronoRules says when), and at most N times in the run for each side (RunRemixState.PlayerChronos, BossChronos).
// No block: no fight has them.
public sealed class RunChronoOptions
{
    public int FromRound, PerRun;

    public bool Allows(int round, int used) => round >= FromRound && used < PerRun;

    internal static RunChronoOptions Parse(IDictionary<string, object> row, int rounds)
    {
        string unknown = row.Keys.FirstOrDefault(k => k != "about" && k != "fromRound" && k != "perRun");
        if (unknown != null) throw new InvalidDataException("chronos: unknown key \"" + unknown + "\"");
        return new RunChronoOptions { FromRound = RunRemixOptions.Int(row, "fromRound", 1, rounds, "chronos"), PerRun = RunRemixOptions.Int(row, "perRun", 1, 100, "chronos") };
    }
}
