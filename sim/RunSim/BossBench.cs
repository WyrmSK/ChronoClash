using System.Text.Json;

// Two checks of the boss data, for a boss balance session (docs/TESTING.md, "Run simulator"):
//
// --bench-bosses A,B,C: each named boss (a boss row of the variant, e.g. jeeru-r7) fights the same players. For each seed
//   (--seeds, or --runs of them from --seed-start) a run makes its choices by the policy with every earlier fight counted as
//   won, up to the boss's round, and fights that boss there. Nothing the player does depends on the boss, so two variants
//   that differ only in a boss's deck or relics are compared against the same decks and the same match seeds. One JSON line
//   per fight in <out>/bench.jsonl, and a line per boss on the console.
// --bench-maps N: draws the run map of N seeds and prints, per round, how often each kind of fight node holds one of the
//   bosses of --bench-bosses, and how many of them a map has.
namespace RunSim
{
    internal static class BossBench
    {
        internal static int Fights(Options options)
        {
            var simulator = new RunSimulator(options.Settings);
            var seeds = options.Seeds ?? Enumerable.Range(0, options.Runs ?? 20).Select(i => options.SeedStart + i).ToList();
            Directory.CreateDirectory(options.Out);
            string file = Path.Combine(options.Out, "bench.jsonl");
            foreach (string boss in options.BenchBosses)
            {
                var fights = new List<FightRecord>();
                int failures = 0;
                foreach (long seed in seeds)
                {
                    FightOutcome fight = simulator.Bench(seed, boss);
                    fights.Add(fight.Record);
                    failures += fight.Failures.Count;
                    foreach (var failure in fight.Failures) Console.Error.WriteLine(boss + " seed " + seed + ": " + failure.Signature);
                    File.AppendAllText(file, JsonSerializer.Serialize(new { Seed = seed, Fight = fight.Record }, Json.Line) + "\n");
                }
                var ended = fights.Where(f => f.Result != "Aborted").ToList();
                double Average(Func<FightRecord, double> value) => ended.Count == 0 ? 0 : Math.Round(ended.Average(value), 2);
                var sixth = ended.Where(f => f.BossHandByTurn.Count >= 6).ToList();
                Console.WriteLine(boss + " r" + simulator.Definition.Boss(boss).Rounds[0] + ": boss wins " + ended.Count(f => f.Result == "Lost") + "/" + ended.Count
                    + ", turns " + Average(f => f.Turns) + ", boss hand on its turn 6 " + (sixth.Count == 0 ? "-" : Math.Round(sixth.Average(f => f.BossHandByTurn[5]), 2).ToString())
                    + " (" + sixth.Count + " fights), player health left " + Average(f => Math.Max(0, f.PlayerHealthEnd)) + ", boss health left " + Average(f => Math.Max(0, f.BossHealthEnd))
                    + ", failures " + failures);
            }
            return 0;
        }

        internal static int Maps(Options options)
        {
            options.Settings.Map = true;
            var simulator = new RunSimulator(options.Settings);
            var engine = simulator.Engine;
            var named = new HashSet<string>(options.BenchBosses, StringComparer.Ordinal);
            var seeds = options.Seeds ?? Enumerable.Range(0, options.BenchMaps).Select(i => options.SeedStart + i).ToList();
            var cells = new SortedDictionary<string, int[]>(StringComparer.Ordinal);   // "round kind" -> nodes, named ones
            var rows = new SortedDictionary<int, int[]>();                              // round -> fight rows with 0, 1, 2 named ones
            var perMap = new List<int>();
            var first = new List<string>();
            int repeats = 0;
            foreach (long seed in seeds)
            {
                RunState state = simulator.Begin(seed);
                var fights = engine.MapLayout(state).Nodes.Where(n => n.Boss != null).ToList();
                perMap.Add(fights.Select(n => n.Boss).Where(named.Contains).Distinct().Count());
                first.Add(string.Join("/", fights.Where(n => n.Row == 0).Select(n => n.Boss)));
                var bases = fights.Select(n => System.Text.RegularExpressions.Regex.Replace(n.Boss, "-r\\d$", "")).ToList();
                if (bases.Distinct().Count() != bases.Count) repeats++;
                foreach (var node in fights)
                {
                    string key = "round " + node.Round + " " + node.Kind;
                    if (!cells.TryGetValue(key, out var cell)) cells[key] = cell = new int[2];
                    cell[0]++;
                    if (named.Contains(node.Boss)) cell[1]++;
                }
                foreach (var row in fights.Where(n => n.IsRoundFight).GroupBy(n => n.Row))
                {
                    int round = row.First().Round;
                    if (!rows.TryGetValue(round, out var counts)) rows[round] = counts = new int[3];
                    counts[Math.Min(2, row.Count(n => named.Contains(n.Boss)))]++;
                }
            }
            foreach (var cell in cells) Console.WriteLine(cell.Key + ": " + cell.Value[1] + "/" + cell.Value[0] + " named");
            foreach (var row in rows) Console.WriteLine("round " + row.Key + " fight row: none " + row.Value[0] + ", one " + row.Value[1] + ", two " + row.Value[2]);
            Console.WriteLine("maps " + seeds.Count + ", named bosses per map " + Math.Round(perMap.Average(), 2) + " (min " + perMap.Min() + ", max " + perMap.Max()
                + "), maps where a boss stands twice in another round " + repeats);
            Console.WriteLine("first rows " + Program.Hash(System.Text.Encoding.UTF8.GetBytes(string.Join("\n", first))));
            return 0;
        }
    }
}
