using System.Diagnostics;
using System.Text.Json;

// The run simulator: plays many whole remix runs with no game client, the NPC AI on both sides, and reports how hard each
// round is and what broke. docs/TESTING.md, "Run simulator", has the commands; `--help` lists the options.
//
// Layout: the coordinator (the default mode) hands seeds to K worker processes (this program with --worker), each playing
// one run at a time and printing its record as one JSON line. The coordinator appends every finished run to runs.jsonl at
// once, so stopping at any time loses only the runs under way; --resume skips the seeds already in the file. A worker that
// stops printing for --hang-seconds is killed and its run recorded as a hang; one that dies is recorded as a crash.
namespace RunSim
{
    internal sealed class Options
    {
        public int? Runs;
        public long SeedStart = 1;
        public List<long> Seeds;
        public int Parallel = Math.Max(1, Environment.ProcessorCount - 1);
        public double? Minutes;
        public double GraceMinutes = 15, HangSeconds = 900;
        public string Variant, Out;
        public bool Resume, Worker, Inline, ReportOnly, Smoke, TemporaryOut;
        public int MinBossSamples = 5;
        public List<string> BenchBosses;
        public int BenchMaps;
        public SimSettings Settings = new SimSettings();
    }

    internal static class Program
    {
        private const string Usage = @"RunSim: plays whole remix runs headless and reports balance and failures.

  --runs N            runs to play (default 20 when no --minutes is given)
  --seed-start S      first run seed (default 1); seeds go S, S+1, ...
  --seeds A,B,C       play exactly these seeds (a repro)
  --parallel K        worker processes (default: cores - 1)
  --minutes M         time budget: no new run starts after M minutes; runs under way finish (see --grace-minutes)
  --grace-minutes G   after the budget, wait this long for runs under way, then stop them (default 15; they are not
                      recorded, so --resume plays them again)
  --variant FILE      the run definition (default: the remix.8 variant the build made with the README command)
  --out DIR           output folder (default: sim/out/run-sim)
  --resume            add to an existing output folder, skipping seeds it already has
  --policy P          greedy (default) or random: how run choices are made
  --player-skill T    the player's AI tier: novice, casual, regular, skilled, expert, master (default), elite, or
                      same (the boss's tier of each round)
  --difficulty D      the boss difficulty: easy, medium, hard (default)
  --ascension N       Ascension level (default 0)
  --map               play on the run map (layout 3): pick a boss of each fight row, take visits and optional fights
  --map-elite P       with --map: the chance (0..1, default 0.5) the bot takes the elite of a row that has one
  --map-optional P    with --map: the chance (0..1, default 0.5) the bot takes the optional fight of a choice row
  --turn-cap N        a fight with no result after N turns is a stuck fight (default 60)
  --snapshot-every N  save/load round trip every N actions, and at every turn start (default 20; 0: turn starts only)
  --max-rounds N      stop each run after N rounds (smoke tests; such runs count as Aborted, without a failure)
  --affixes-off       the run gives no affixes, as the plugin with [Remix] Affixes = false (RunEngine.AffixesOff)
  --hero-power-choice-off  the run plays the class's own hero power, as the plugin with [Remix] HeroPowerChoice = false
                      (RunEngine.HeroPowerChoiceOff)
  --golden-off        no golden cards and unique legendaries, as the plugin with [Remix] GoldenCards = false (RunEngine.GoldenCardsOff)
  --hang-seconds N    a worker silent this long is killed and its run recorded as a hang (default 900)
  --min-boss-samples N  fights a boss needs to be ranked in the report (default 5)
  --bench-bosses A,B  no runs: each named boss row fights the same players (--runs seeds; BossBench.cs)
  --bench-maps N      no runs: how often the maps of N seeds hold the bosses of --bench-bosses
  --inline            play in this process, one run at a time (no workers, no hang watch)
  --report-only       rebuild report.md and report.json from runs.jsonl and exit
  --smoke             the smoke check: --inline, seeds 101, 202 and 303, 3 rounds each; exit 1 on any failure
  --verbose           print every action (to stderr)";

        private static int Main(string[] args)
        {
            Options options;
            try { options = Parse(args); }
            catch (ArgumentException error)
            {
                Console.Error.WriteLine("run-sim: " + error.Message);
                Console.Error.WriteLine(Usage);
                return 2;
            }
            if (options == null) { Console.WriteLine(Usage); return 0; }
            try { Process.GetCurrentProcess().PriorityClass = ProcessPriorityClass.BelowNormal; } catch (Exception) { }
            if (options.Worker) return Worker(options);
            if (options.ReportOnly) return ReportOnly(options);
            if (options.BenchBosses != null) return options.BenchMaps > 0 ? BossBench.Maps(options) : BossBench.Fights(options);
            return Coordinator.Run(options);
        }

        internal static string RepositoryRoot()
        {
            foreach (string start in new[] { Environment.CurrentDirectory, AppContext.BaseDirectory })
                for (var dir = new DirectoryInfo(start); dir != null; dir = dir.Parent)
                    if (File.Exists(Path.Combine(dir.FullName, "AGENTS.md")) && Directory.Exists(Path.Combine(dir.FullName, "plugin", "Runs")))
                        return dir.FullName;
            return null;
        }

        private static Options Parse(string[] args)
        {
            var o = new Options();
            string Next(ref int i, string name)
            {
                if (i + 1 >= args.Length) throw new ArgumentException(name + " needs a value");
                return args[++i];
            }
            int Int(ref int i, string name, int min)
            {
                string text = Next(ref i, name);
                if (!int.TryParse(text, out int value) || value < min) throw new ArgumentException(name + ": " + text + " is not a whole number >= " + min);
                return value;
            }
            double Number(ref int i, string name)
            {
                string text = Next(ref i, name);
                if (!double.TryParse(text, System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out double value) || value <= 0)
                    throw new ArgumentException(name + ": " + text + " is not a positive number");
                return value;
            }
            for (int i = 0; i < args.Length; i++)
            {
                string a = args[i];
                switch (a)
                {
                    case "-h": case "--help": return null;
                    case "--runs": o.Runs = Int(ref i, a, 1); break;
                    case "--seed-start": if (!long.TryParse(Next(ref i, a), out o.SeedStart)) throw new ArgumentException("--seed-start needs a number"); break;
                    case "--seeds":
                        o.Seeds = Next(ref i, a).Split(',', StringSplitOptions.RemoveEmptyEntries)
                            .Select(s => long.TryParse(s.Trim(), out long v) ? v : throw new ArgumentException("--seeds: " + s + " is not a number")).ToList();
                        break;
                    case "--parallel": o.Parallel = Int(ref i, a, 1); break;
                    case "--minutes": o.Minutes = Number(ref i, a); break;
                    case "--grace-minutes": o.GraceMinutes = Number(ref i, a); break;
                    case "--hang-seconds": o.HangSeconds = Number(ref i, a); break;
                    case "--variant": o.Variant = Next(ref i, a); break;
                    case "--out": o.Out = Next(ref i, a); break;
                    case "--resume": o.Resume = true; break;
                    case "--worker": o.Worker = true; break;
                    case "--inline": o.Inline = true; break;
                    case "--report-only": o.ReportOnly = true; break;
                    case "--smoke": o.Smoke = true; break;
                    case "--bench-bosses": o.BenchBosses = Next(ref i, a).Split(',', StringSplitOptions.RemoveEmptyEntries).ToList(); break;
                    case "--bench-maps": o.BenchMaps = Int(ref i, a, 1); break;
                    case "--verbose": o.Settings.Fight.Verbose = true; break;
                    case "--min-boss-samples": o.MinBossSamples = Int(ref i, a, 1); break;
                    case "--policy":
                        o.Settings.Policy = Next(ref i, a);
                        if (o.Settings.Policy != "greedy" && o.Settings.Policy != "random") throw new ArgumentException("--policy is greedy or random");
                        break;
                    case "--player-skill":
                        o.Settings.Fight.PlayerSkill = Next(ref i, a);
                        if (o.Settings.Fight.PlayerSkill != "same" && !SimPilots.Tiers.Contains(o.Settings.Fight.PlayerSkill))
                            throw new ArgumentException("--player-skill is same or one of " + string.Join(", ", SimPilots.Tiers));
                        break;
                    case "--difficulty":
                        o.Settings.Fight.Difficulty = Next(ref i, a);
                        if (!new[] { "easy", "medium", "hard" }.Contains(o.Settings.Fight.Difficulty)) throw new ArgumentException("--difficulty is easy, medium or hard");
                        break;
                    case "--ascension": o.Settings.Ascension = Int(ref i, a, 0); break;
                    case "--map": o.Settings.Map = true; break;
                    case "--map-elite": o.Settings.EliteRate = Rate(Next(ref i, a), a); break;
                    case "--map-optional": o.Settings.OptionalRate = Rate(Next(ref i, a), a); break;
                    case "--turn-cap": o.Settings.Fight.TurnCap = Int(ref i, a, 4); break;
                    case "--snapshot-every": o.Settings.Fight.SnapshotEvery = Int(ref i, a, 0); break;
                    case "--max-rounds": o.Settings.MaxRounds = Int(ref i, a, 1); break;
                    case "--affixes-off": o.Settings.AffixesOff = true; break;
                    case "--hero-power-choice-off": o.Settings.HeroPowerChoiceOff = true; break;
                    case "--golden-off": o.Settings.GoldenOff = true; break;
                    default: throw new ArgumentException("unknown option " + a);
                }
            }
            if (o.Smoke)
            {
                o.Inline = true;
                if (o.Seeds == null) o.Seeds = new List<long> { 101, 202, 303 };
                if (o.Settings.MaxRounds == 0) o.Settings.MaxRounds = 3;
            }
            if (o.Variant == null)
            {
                string built = Path.Combine(AppContext.BaseDirectory, "variant", "loot-v1.remix8.json");
                if (!File.Exists(built)) throw new ArgumentException("no variant next to the program (" + built + "): build sim/RunSim, or pass --variant");
                o.Variant = built;
            }
            else if (!File.Exists(o.Variant)) throw new ArgumentException("--variant " + o.Variant + " does not exist");
            o.Variant = Path.GetFullPath(o.Variant);
            if (o.Out == null)
            {
                string root = RepositoryRoot();
                o.Out = root != null ? Path.Combine(root, "sim", "out", "run-sim") : Path.Combine(Environment.CurrentDirectory, "run-sim-out");
                if (o.Smoke) { o.Out = Path.Combine(Path.GetTempPath(), "solostone-run-sim-smoke-" + Environment.ProcessId); o.TemporaryOut = true; }
            }
            o.Out = Path.GetFullPath(o.Out);
            o.Settings.VariantPath = o.Variant;
            o.Settings.VariantId = Path.GetFileName(o.Variant) + "#" + Hash(File.ReadAllBytes(o.Variant));
            if (o.Runs == null && o.Minutes == null && o.Seeds == null) o.Runs = 20;
            return o;
        }

        private static double Rate(string text, string name) =>
            double.TryParse(text, System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out double value) && value >= 0 && value <= 1
                ? value : throw new ArgumentException(name + " needs a number from 0 to 1");

        internal static string Hash(byte[] bytes) =>
            Convert.ToHexString(System.Security.Cryptography.SHA256.HashData(bytes)).Substring(0, 12).ToLowerInvariant();

        // A worker: reads "SEED n" lines, plays each run, prints "HB ..." while it plays and "RESULT {json}" when done.
        private static int Worker(Options options)
        {
            var simulator = new RunSimulator(options.Settings);
            var output = Console.Out;
            output.WriteLine("READY");
            output.Flush();
            string line;
            while ((line = Console.In.ReadLine()) != null)
            {
                if (!line.StartsWith("SEED ", StringComparison.Ordinal)) continue;
                long seed = long.Parse(line.Substring(5));
                RunRecord record = simulator.Run(seed, beat => { output.WriteLine("HB " + seed + " " + beat); output.Flush(); });
                output.WriteLine("RESULT " + JsonSerializer.Serialize(record, Json.Line));
                output.Flush();
            }
            return 0;
        }

        private static int ReportOnly(Options options)
        {
            string file = Path.Combine(options.Out, "runs.jsonl");
            if (!File.Exists(file)) { Console.Error.WriteLine("run-sim: no " + file); return 2; }
            var runs = Coordinator.ReadRuns(file, out int bad);
            Report.Write(options.Out, runs, options, bad);
            Console.WriteLine("run-sim: report for " + runs.Count + " runs in " + Path.Combine(options.Out, "report.md"));
            return 0;
        }
    }
}
