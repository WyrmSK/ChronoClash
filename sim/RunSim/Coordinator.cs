using System.Collections.Concurrent;
using System.Diagnostics;
using System.Text.Json;

// Hands seeds to worker processes (or plays them inline), appends each finished run to runs.jsonl at once, watches for
// hangs and crashes, keeps to the time budget, and writes the report as it goes.
namespace RunSim
{
    internal static class Coordinator
    {
        private sealed class WorkerProcess
        {
            public Process Process;
            public long? Seed;
            public bool Ready;
            public DateTime Started, LastBeat;
            public string LastBeatText;
            public readonly Queue<string> ErrorTail = new Queue<string>();
        }

        private static volatile bool stopRequested;

        internal static List<RunRecord> ReadRuns(string file, out int bad)
        {
            var runs = new List<RunRecord>();
            bad = 0;
            using (var stream = new FileStream(file, FileMode.Open, FileAccess.Read, FileShare.ReadWrite))
            using (var reader = new StreamReader(stream))
            {
                string line;
                while ((line = reader.ReadLine()) != null)
                {
                    if (line.Trim().Length == 0) continue;
                    try { runs.Add(JsonSerializer.Deserialize<RunRecord>(line, Json.Line)); }
                    catch (JsonException) { bad++; }
                }
            }
            return runs;
        }

        // What must match for runs of two sessions to be added up in one folder.
        // affixesOff and heroPowerChoiceOff only when set, so a folder of runs from before the option still resumes.
        private static Dictionary<string, string> Meta(Options o)
        {
            var meta = new Dictionary<string, string> {
                { "variant", o.Settings.VariantId }, { "policy", o.Settings.Policy }, { "playerSkill", o.Settings.Fight.PlayerSkill },
                { "difficulty", o.Settings.Fight.Difficulty }, { "ascension", o.Settings.Ascension.ToString() },
                { "turnCap", o.Settings.Fight.TurnCap.ToString() }, { "maxRounds", o.Settings.MaxRounds.ToString() },
            };
            if (o.Settings.AffixesOff) meta["affixesOff"] = "True";
            if (o.Settings.HeroPowerChoiceOff) meta["heroPowerChoiceOff"] = "True";
            if (o.Settings.GoldenOff) meta["goldenOff"] = "True";
            return meta;
        }

        internal static int Run(Options options)
        {
            Directory.CreateDirectory(options.Out);
            string file = Path.Combine(options.Out, "runs.jsonl"), metaFile = Path.Combine(options.Out, "meta.json");
            var meta = Meta(options);
            var done = new HashSet<long>();
            if (File.Exists(file) && new FileInfo(file).Length > 0)
            {
                if (!options.Resume)
                {
                    Console.Error.WriteLine("run-sim: " + file + " already has runs: pass --resume to add to it, or --out another folder");
                    return 2;
                }
                if (File.Exists(metaFile))
                {
                    var old = JsonSerializer.Deserialize<Dictionary<string, string>>(File.ReadAllText(metaFile));
                    var differ = meta.Where(p => !old.TryGetValue(p.Key, out string v) || v != p.Value).Select(p => p.Key + " (" + (old.TryGetValue(p.Key, out string v2) ? v2 : "-") + " -> " + p.Value + ")").ToList();
                    if (differ.Count > 0)
                    {
                        Console.Error.WriteLine("run-sim: --resume with other settings than the folder's runs: " + string.Join(", ", differ) + "; use another --out");
                        return 2;
                    }
                }
                foreach (var run in ReadRuns(file, out _)) done.Add(run.Seed);
                Console.WriteLine("run-sim: resuming, " + done.Count + " runs already in " + file);
            }
            File.WriteAllText(metaFile, JsonSerializer.Serialize(meta, Json.Pretty));

            IEnumerable<long> Source()
            {
                if (options.Seeds != null) { foreach (long s in options.Seeds) yield return s; yield break; }
                if (options.Runs != null)
                {
                    for (long s = options.SeedStart; s < options.SeedStart + options.Runs.Value; s++) yield return s;
                    yield break;
                }
                for (long s = options.SeedStart; ; s++) yield return s;
            }
            var seeds = Source().Where(s => !done.Contains(s)).GetEnumerator();
            var started = DateTime.UtcNow;
            DateTime? deadline = options.Minutes == null ? (DateTime?)null : started.AddMinutes(options.Minutes.Value);
            Console.CancelKeyPress += (sender, e) => { e.Cancel = true; stopRequested = true; Console.Error.WriteLine("run-sim: stopping (finished runs are saved)"); };

            var all = File.Exists(file) ? ReadRuns(file, out _) : new List<RunRecord>();
            int recorded = 0;
            var lastReport = DateTime.UtcNow;
            using (var stream = new FileStream(file, FileMode.Append, FileAccess.Write, FileShare.Read))
            using (var writer = new StreamWriter(stream) { AutoFlush = true })
            {
                void Record(RunRecord run)
                {
                    writer.WriteLine(JsonSerializer.Serialize(run, Json.Line));
                    all.Add(run);
                    recorded++;
                    int fatal = run.Failures.Count(f => f.Fatal), other = run.Failures.Count - fatal;
                    Console.WriteLine(string.Format("[{0:hh\\:mm\\:ss}] seed {1}: {2} {3} round {4}, {5} fights, {6:0}s{7}", DateTime.UtcNow - started,
                        run.Seed, run.Class, run.Status, run.RoundReached, run.Fights.Count, run.Seconds,
                        run.Failures.Count == 0 ? "" : " FAILURES " + string.Join("; ", run.Failures.Select(f => f.Kind))));
                    if (recorded % 10 == 0 || DateTime.UtcNow - lastReport > TimeSpan.FromMinutes(5))
                    {
                        Report.Write(options.Out, all, options, 0);
                        lastReport = DateTime.UtcNow;
                    }
                }
                bool More(out long seed)
                {
                    seed = 0;
                    if (stopRequested || deadline != null && DateTime.UtcNow >= deadline) return false;
                    if (!seeds.MoveNext()) return false;
                    seed = seeds.Current;
                    return true;
                }

                if (options.Inline) Inline(options, Record, More);
                else Pool(options, Record, More, deadline);
            }
            Report.Write(options.Out, all, options, 0);
            Console.WriteLine("run-sim: " + recorded + " runs played this session, " + all.Count + " in " + file);
            Console.WriteLine("run-sim: report in " + Path.Combine(options.Out, "report.md"));
            if (options.Smoke)
            {
                var session = all.Skip(all.Count - recorded).ToList();
                var failures = session.SelectMany(r => r.Failures).ToList();
                foreach (var f in failures) Console.WriteLine("FAIL seed " + f.Seed + " round " + f.Round + " turn " + f.Turn + ": " + f.Signature + "\n" + f.Stack);
                bool ok = failures.Count == 0 && session.Count == options.Seeds.Count && session.All(r => r.Fights.Count > 0);
                Console.WriteLine((ok ? "PASS" : "FAIL") + " run-sim smoke (" + session.Count + " runs, " + session.Sum(r => r.Fights.Count) + " fights, "
                    + session.Sum(r => r.Fights.Sum(f => f.SnapshotChecks)) + " snapshot round trips)");
                if (ok && options.TemporaryOut) try { Directory.Delete(options.Out, true); } catch (Exception) { }
                return ok ? 0 : 1;
            }
            return 0;
        }

        private delegate bool NextSeed(out long seed);

        private static void Inline(Options options, Action<RunRecord> record, NextSeed more)
        {
            var simulator = new RunSimulator(options.Settings);
            while (more(out long seed))
                record(simulator.Run(seed, beat => { if (options.Settings.Fight.Verbose) Console.Error.WriteLine("HB " + seed + " " + beat); }));
        }

        private static ProcessStartInfo WorkerStart(Options o)
        {
            string host = Environment.ProcessPath;
            var info = new ProcessStartInfo {
                FileName = host, RedirectStandardInput = true, RedirectStandardOutput = true, RedirectStandardError = true,
                UseShellExecute = false, CreateNoWindow = true,
            };
            if (Path.GetFileNameWithoutExtension(host).Equals("dotnet", StringComparison.OrdinalIgnoreCase))
                info.ArgumentList.Add(typeof(Program).Assembly.Location);
            foreach (string arg in new[] { "--worker", "--variant", o.Variant, "--out", o.Out, "--policy", o.Settings.Policy,
                "--player-skill", o.Settings.Fight.PlayerSkill, "--difficulty", o.Settings.Fight.Difficulty,
                "--ascension", o.Settings.Ascension.ToString(), "--turn-cap", o.Settings.Fight.TurnCap.ToString(),
                "--snapshot-every", o.Settings.Fight.SnapshotEvery.ToString() })
                info.ArgumentList.Add(arg);
            if (o.Settings.MaxRounds > 0) { info.ArgumentList.Add("--max-rounds"); info.ArgumentList.Add(o.Settings.MaxRounds.ToString()); }
            if (o.Settings.AffixesOff) info.ArgumentList.Add("--affixes-off");
            if (o.Settings.HeroPowerChoiceOff) info.ArgumentList.Add("--hero-power-choice-off");
            if (o.Settings.GoldenOff) info.ArgumentList.Add("--golden-off");
            if (o.Settings.Map)
                foreach (string arg in new[] { "--map", "--map-elite", o.Settings.EliteRate.ToString(System.Globalization.CultureInfo.InvariantCulture),
                    "--map-optional", o.Settings.OptionalRate.ToString(System.Globalization.CultureInfo.InvariantCulture) })
                    info.ArgumentList.Add(arg);
            return info;
        }

        private static RunRecord Lost(Options o, long seed, string kind, string message)
        {
            var failure = new FailureRecord { Kind = kind, Fatal = true, Seed = seed, Message = message };
            var round = System.Text.RegularExpressions.Regex.Match(message ?? "", "round (\\d+)");
            if (round.Success) failure.Round = int.Parse(round.Groups[1].Value);
            failure.Signature = Signatures.Of(failure);
            var run = new RunRecord {
                Seed = seed, Policy = o.Settings.Policy, PlayerSkill = o.Settings.Fight.PlayerSkill, Difficulty = o.Settings.Fight.Difficulty,
                Variant = o.Settings.VariantId, Ascension = o.Settings.Ascension, Status = "Aborted",
            };
            run.Failures.Add(failure);
            return run;
        }

        private static void Pool(Options options, Action<RunRecord> record, NextSeed more, DateTime? deadline)
        {
            var events = new ConcurrentQueue<(WorkerProcess Worker, string Line)>();
            var workers = new List<WorkerProcess>();
            bool exhausted = false;
            long pending = 0;
            bool havePending = false;

            WorkerProcess Spawn()
            {
                var w = new WorkerProcess { Started = DateTime.UtcNow, LastBeat = DateTime.UtcNow };
                var p = new Process { StartInfo = WorkerStart(options), EnableRaisingEvents = true };
                p.OutputDataReceived += (s, e) => { if (e.Data != null) events.Enqueue((w, e.Data)); };
                p.ErrorDataReceived += (s, e) =>
                {
                    if (e.Data == null) return;
                    lock (w.ErrorTail) { w.ErrorTail.Enqueue(e.Data); while (w.ErrorTail.Count > 40) w.ErrorTail.Dequeue(); }
                };
                p.Start();
                try { p.PriorityClass = ProcessPriorityClass.BelowNormal; } catch (Exception) { }
                p.BeginOutputReadLine();
                p.BeginErrorReadLine();
                w.Process = p;
                workers.Add(w);
                return w;
            }

            bool Take(out long seed)
            {
                if (havePending) { havePending = false; seed = pending; return true; }
                if (exhausted || !more(out seed)) { exhausted = true; seed = 0; return false; }
                return true;
            }

            void Drain()
            {
                while (events.TryDequeue(out var item))
                {
                    var w = item.Worker;
                    string line = item.Line;
                    if (line == "READY") { w.Ready = true; w.LastBeat = DateTime.UtcNow; }
                    else if (line.StartsWith("HB ", StringComparison.Ordinal)) { w.LastBeat = DateTime.UtcNow; w.LastBeatText = line.Substring(3); }
                    else if (line.StartsWith("RESULT ", StringComparison.Ordinal))
                    {
                        RunRecord run;
                        try { run = JsonSerializer.Deserialize<RunRecord>(line.Substring(7), Json.Line); }
                        catch (JsonException error) { run = Lost(options, w.Seed ?? -1, "worker-crash", "unreadable result: " + error.Message); }
                        w.Seed = null;
                        w.LastBeat = DateTime.UtcNow;
                        record(run);
                    }
                }
            }

            string Tail(WorkerProcess w) { lock (w.ErrorTail) return string.Join("\n", w.ErrorTail); }

            for (int i = 0; i < options.Parallel; i++) Spawn();
            Console.WriteLine("run-sim: " + options.Parallel + " workers, output in " + options.Out);
            var graceEnd = deadline?.AddMinutes(options.GraceMinutes);
            while (true)
            {
                Drain();
                foreach (var w in workers.ToList())
                {
                    if (w.Process.HasExited)
                    {
                        w.Process.WaitForExit();
                        Drain();
                        workers.Remove(w);
                        if (w.Seed != null && !stopRequested)
                        {
                            record(Lost(options, w.Seed.Value, "worker-crash", "the worker exited with code " + w.Process.ExitCode
                                + " during the run (last: " + (w.LastBeatText ?? "-") + ")\n" + Tail(w)));
                        }
                        else if (w.Seed == null && !w.Ready)
                        {
                            Console.Error.WriteLine("run-sim: a worker could not start (exit " + w.Process.ExitCode + "):\n" + Tail(w));
                            stopRequested = true;
                        }
                        if (!stopRequested && !exhausted) Spawn();
                        continue;
                    }
                    if (w.Seed != null && (DateTime.UtcNow - w.LastBeat).TotalSeconds > options.HangSeconds)
                    {
                        long seed = w.Seed.Value;
                        try { w.Process.Kill(entireProcessTree: true); } catch (Exception) { }
                        w.Process.WaitForExit();
                        workers.Remove(w);
                        record(Lost(options, seed, "hang", "no progress for " + options.HangSeconds + " s; last: " + (w.LastBeatText ?? "-")));
                        if (!stopRequested && !exhausted) Spawn();
                        continue;
                    }
                    if (w.Ready && w.Seed == null && !stopRequested)
                    {
                        if (!Take(out long seed)) continue;
                        try
                        {
                            w.Process.StandardInput.WriteLine("SEED " + seed);
                            w.Process.StandardInput.Flush();
                            w.Seed = seed;
                            w.LastBeat = DateTime.UtcNow;
                            w.LastBeatText = "started";
                        }
                        catch (IOException) { pending = seed; havePending = true; }
                    }
                }
                bool busy = workers.Any(w => w.Seed != null);
                if (stopRequested) break;
                if (exhausted && !busy) break;
                if (graceEnd != null && DateTime.UtcNow > graceEnd)
                {
                    Console.WriteLine("run-sim: the grace time is over; " + workers.Count(w => w.Seed != null) + " runs under way are not recorded");
                    break;
                }
                if (workers.Count == 0 && !exhausted) Spawn();
                Thread.Sleep(200);
            }
            foreach (var w in workers)
            {
                try { if (w.Seed == null) w.Process.StandardInput.Close(); } catch (Exception) { }
                try { if (!w.Process.WaitForExit(w.Seed == null ? 5000 : 0)) w.Process.Kill(entireProcessTree: true); } catch (Exception) { }
            }
            Drain();
        }
    }
}
