using System.Globalization;
using System.Text;
using System.Text.Json;

// report.md and report.json from every run in runs.jsonl: win rates, where runs die, fight length and margins, deck growth,
// the hardest and easiest bosses, and the failures grouped by cause with their repro seeds.
namespace RunSim
{
    internal static class Report
    {
        internal sealed class BossRow
        {
            public string Boss, Rounds;
            public int Fights, Wins;
            public double Turns;
        }

        private static double Quantile(IReadOnlyList<double> values, double q)
        {
            if (values.Count == 0) return double.NaN;
            var sorted = values.OrderBy(v => v).ToList();
            double pos = q * (sorted.Count - 1);
            int lo = (int)Math.Floor(pos), hi = (int)Math.Ceiling(pos);
            return sorted[lo] + (sorted[hi] - sorted[lo]) * (pos - lo);
        }

        private static string F(double v, string format = "0.#") => double.IsNaN(v) ? "-" : v.ToString(format, CultureInfo.InvariantCulture);
        private static string Pct(int part, int whole) => whole == 0 ? "-" : (100.0 * part / whole).ToString("0.0", CultureInfo.InvariantCulture) + " %";

        internal static void Write(string folder, List<RunRecord> runs, Options options, int unreadable)
        {
            var md = new StringBuilder();
            var json = new Dictionary<string, object>();
            var completed = runs.Where(r => r.Status == "Won" || r.Status == "Lost").ToList();
            var aborted = runs.Where(r => r.Status == "Aborted").ToList();
            int stopped = runs.Count(r => r.Status == "Stopped");
            var fights = runs.SelectMany(r => r.Fights.Select(f => (Run: r, Fight: f))).ToList();
            var decided = fights.Where(x => x.Fight.Result == "Won" || x.Fight.Result == "Lost").ToList();
            int rounds = Math.Max(8, fights.Count == 0 ? 8 : fights.Max(x => x.Fight.Round));
            var first = runs.FirstOrDefault();

            md.AppendLine("# Run simulator report");
            md.AppendLine();
            md.AppendLine("Generated " + DateTime.UtcNow.ToString("yyyy-MM-dd HH:mm", CultureInfo.InvariantCulture) + " UTC from `runs.jsonl` ("
                + runs.Count + " runs" + (unreadable > 0 ? ", " + unreadable + " unreadable lines skipped" : "") + ").");
            if (first != null)
                md.AppendLine("Variant `" + first.Variant + "`, policy `" + first.Policy + "`, player AI `" + first.PlayerSkill + "`, boss difficulty `"
                    + first.Difficulty + "`, Ascension " + first.Ascension + ".");
            md.AppendLine();

            int won = completed.Count(r => r.Status == "Won");
            md.AppendLine("## Overall");
            md.AppendLine();
            md.AppendLine("| runs | completed | won | lost | aborted | stopped | run win rate | fights | avg run time |");
            md.AppendLine("|---|---|---|---|---|---|---|---|---|");
            md.AppendLine("| " + runs.Count + " | " + completed.Count + " | " + won + " | " + (completed.Count - won) + " | " + aborted.Count + " | " + stopped + " | "
                + Pct(won, completed.Count) + " | " + fights.Count + " | " + F(runs.Count == 0 ? double.NaN : runs.Average(r => r.Seconds), "0") + " s |");
            md.AppendLine();
            md.AppendLine("Aborted runs (a fatal failure) and stopped runs (`--max-rounds`) are left out of the run rates; their fights still count in the per-round tables.");
            md.AppendLine();
            json["overall"] = new { runs = runs.Count, completed = completed.Count, won, aborted = aborted.Count, stopped, fights = fights.Count };

            // Per round.
            md.AppendLine("## Per round");
            md.AppendLine();
            md.AppendLine("Win rate: decided fights of the round the player won (ties are fought again and not counted). Deaths: completed runs lost in that round.");
            md.AppendLine();
            md.AppendLine("| round | fights | win rate | deaths | turns median | turns p90 | player HP after a win (median) | boss HP left after a loss (median / p90) | deck | relics | affixed cards | golden | boss affixed cards |");
            md.AppendLine("|---|---|---|---|---|---|---|---|---|---|---|---|---|");
            var perRound = new List<object>();
            for (int round = 1; round <= rounds; round++)
            {
                var at = fights.Where(x => x.Fight.Round == round).ToList();
                var dec = decided.Where(x => x.Fight.Round == round).ToList();
                if (at.Count == 0) continue;
                int wins = dec.Count(x => x.Fight.Result == "Won");
                int deaths = completed.Count(r => r.Status == "Lost" && r.RoundReached == round);
                var turns = dec.Select(x => (double)x.Fight.Turns).ToList();
                var hpWon = dec.Where(x => x.Fight.Result == "Won").Select(x => (double)x.Fight.PlayerHealthEnd).ToList();
                var bossLeft = dec.Where(x => x.Fight.Result == "Lost").Select(x => (double)(x.Fight.BossHealthEnd + x.Fight.BossArmorEnd)).ToList();
                double Med(Func<FightRecord, int> f) => Quantile(at.Select(x => (double)f(x.Fight)).ToList(), 0.5);
                md.AppendLine("| " + round + " | " + at.Count + " | " + Pct(wins, dec.Count) + " | " + deaths + " | " + F(Quantile(turns, .5)) + " | " + F(Quantile(turns, .9))
                    + " | " + F(Quantile(hpWon, .5)) + " | " + F(Quantile(bossLeft, .5)) + " / " + F(Quantile(bossLeft, .9))
                    + " | " + F(Med(f => f.DeckSize)) + " | " + F(Med(f => f.Relics)) + " | " + F(Med(f => f.AffixedCards)) + " | " + F(Med(f => f.GoldenCards))
                    + " | " + F(Med(f => f.BossAffixedCards)) + " |");
                perRound.Add(new {
                    round, fights = at.Count, decided = dec.Count, wins, deaths,
                    turnsMedian = Quantile(turns, .5), turnsP90 = Quantile(turns, .9),
                    playerHpAfterWinMedian = Quantile(hpWon, .5), bossHpAfterLossMedian = Quantile(bossLeft, .5), bossHpAfterLossP90 = Quantile(bossLeft, .9),
                    deckMedian = Med(f => f.DeckSize), relicsMedian = Med(f => f.Relics), affixedMedian = Med(f => f.AffixedCards),
                    goldenMedian = Med(f => f.GoldenCards), bossAffixedMedian = Med(f => f.BossAffixedCards),
                });
            }
            json["rounds"] = perRound;
            md.AppendLine();

            // The map (--map): what the bot took on the way, and how each kind of fight went.
            var mapFights = decided.Where(x => x.Fight.Node != null).ToList();
            if (fights.Any(x => x.Fight.Node != null))
            {
                md.AppendLine("## Map");
                md.AppendLine();
                int mapRuns = runs.Count(r => r.Fights.Any(f => f.Node != null));
                md.AppendLine("Runs on the map: " + mapRuns + ". Elites offered in " + runs.Sum(r => r.EliteOffered) + " rows and taken " + fights.Count(x => x.Fight.Node == "Elite")
                    + " times (fights, ties included); optional fights offered in " + runs.Sum(r => r.OptionalOffered) + " rows and taken " + fights.Count(x => x.Fight.Node == "Optional")
                    + " times. Visits: " + string.Join(", ", runs.SelectMany(r => r.Visits).GroupBy(v => v).OrderBy(g => g.Key, StringComparer.Ordinal).Select(g => g.Key + " " + g.Count())) + ".");
                md.AppendLine();
                md.AppendLine("Win rates are of decided fights. A plain fight is a mandatory row's boss (the final boss included).");
                md.AppendLine();
                md.AppendLine("| round | plain fights | plain win rate | elite fights | elite win rate | optional fights | optional win rate |");
                md.AppendLine("|---|---|---|---|---|---|---|");
                var perMap = new List<object>();
                for (int round = 1; round <= rounds; round++)
                {
                    var plainAt = mapFights.Where(x => x.Fight.Round == round && (x.Fight.Node == "Fight" || x.Fight.Node == "FinalBoss")).ToList();
                    var eliteAt = mapFights.Where(x => x.Fight.Round == round && x.Fight.Node == "Elite").ToList();
                    var optionalAt = mapFights.Where(x => x.Fight.Round == round && x.Fight.Node == "Optional").ToList();
                    if (plainAt.Count + eliteAt.Count + optionalAt.Count == 0) continue;
                    int pw = plainAt.Count(x => x.Fight.Result == "Won"), ew = eliteAt.Count(x => x.Fight.Result == "Won"), ow = optionalAt.Count(x => x.Fight.Result == "Won");
                    md.AppendLine("| " + round + " | " + plainAt.Count + " | " + Pct(pw, plainAt.Count) + " | " + eliteAt.Count + " | " + Pct(ew, eliteAt.Count) + " | " + optionalAt.Count + " | " + Pct(ow, optionalAt.Count) + " |");
                    perMap.Add(new { round, plain = plainAt.Count, plainWins = pw, elite = eliteAt.Count, eliteWins = ew, optional = optionalAt.Count, optionalWins = ow });
                }
                md.AppendLine();
                json["map"] = new {
                    runs = mapRuns, eliteOffered = runs.Sum(r => r.EliteOffered), optionalOffered = runs.Sum(r => r.OptionalOffered),
                    visits = runs.SelectMany(r => r.Visits).GroupBy(v => v).ToDictionary(g => g.Key, g => g.Count()), rounds = perMap,
                };
            }

            // The run's money: per run, by currency, what was earned and spent, and where it went.
            var paid = runs.Where(r => r.EarnedFights.Count + r.EarnedOther.Count > 0).ToList();
            if (paid.Count > 0)
            {
                md.AppendLine("## Economy");
                md.AppendLine();
                md.AppendLine("Per run (" + paid.Count + " runs that earned money; any end): the run's money by currency. Fights: the start and the won fights; "
                    + "visits: what a visit paid (a disenchant, a bet won). Spent by where it went, the total per run over all runs.");
                md.AppendLine();
                md.AppendLine("| currency | from fights (mean) | from visits (mean) | spent (mean) | spent (median) | left at the end (mean) |");
                md.AppendLine("|---|---|---|---|---|---|");
                var economy = new List<object>();
                foreach (string currency in paid.SelectMany(r => r.EarnedFights.Keys.Concat(r.EarnedOther.Keys).Concat(r.Spent.Keys)).Distinct().OrderBy(c => c, StringComparer.Ordinal))
                {
                    double Mean(Func<RunRecord, Dictionary<string, int>> f) => paid.Average(r => f(r).TryGetValue(currency, out int v) ? v : 0);
                    var spent = paid.Select(r => (double)(r.Spent.TryGetValue(currency, out int v) ? v : 0)).ToList();
                    md.AppendLine("| " + currency + " | " + F(Mean(r => r.EarnedFights)) + " | " + F(Mean(r => r.EarnedOther)) + " | " + F(spent.Average()) + " | "
                        + F(Quantile(spent, .5)) + " | " + F(Mean(r => r.Left)) + " |");
                    economy.Add(new { currency, fights = Mean(r => r.EarnedFights), visits = Mean(r => r.EarnedOther), spent = spent.Average(), spentMedian = Quantile(spent, .5), left = Mean(r => r.Left) });
                }
                md.AppendLine();
                md.AppendLine("| spent on | per run (mean) |");
                md.AppendLine("|---|---|");
                var on = paid.SelectMany(r => r.SpentOn).GroupBy(p => p.Key).OrderByDescending(g => g.Sum(p => p.Value)).ToList();
                foreach (var g in on) md.AppendLine("| " + g.Key + " | " + F((double)g.Sum(p => p.Value) / paid.Count) + " |");
                md.AppendLine();
                json["economy"] = new { runs = paid.Count, currencies = economy, spentOn = on.ToDictionary(g => g.Key, g => (double)g.Sum(p => p.Value) / paid.Count) };
            }

            // Where runs die: a histogram.
            md.AppendLine("## Where runs end");
            md.AppendLine();
            md.AppendLine("```");
            int widest = Math.Max(1, Enumerable.Range(1, rounds).Select(r => completed.Count(x => x.Status == "Lost" && x.RoundReached == r)).DefaultIfEmpty(0).Max());
            widest = Math.Max(widest, won);
            for (int round = 1; round <= rounds; round++)
            {
                int n = completed.Count(r => r.Status == "Lost" && r.RoundReached == round);
                md.AppendLine("lost in round " + round + "  " + new string('#', (int)Math.Round(40.0 * n / widest)) + " " + n);
            }
            md.AppendLine("won the run      " + new string('#', (int)Math.Round(40.0 * won / widest)) + " " + won);
            md.AppendLine("```");
            md.AppendLine();

            // Classes.
            md.AppendLine("## By class");
            md.AppendLine();
            md.AppendLine("| class | runs | won | win rate | median round reached |");
            md.AppendLine("|---|---|---|---|---|");
            foreach (var group in completed.GroupBy(r => r.Class).OrderBy(g => g.Key, StringComparer.Ordinal))
                md.AppendLine("| " + group.Key + " | " + group.Count() + " | " + group.Count(r => r.Status == "Won") + " | " + Pct(group.Count(r => r.Status == "Won"), group.Count())
                    + " | " + F(Quantile(group.Select(r => (double)r.RoundReached).ToList(), .5)) + " |");
            md.AppendLine();

            // Bosses.
            var bosses = decided.GroupBy(x => x.Fight.Boss).Select(g => new BossRow {
                Boss = g.Key, Rounds = string.Join(",", g.Select(x => x.Fight.Round).Distinct().OrderBy(r => r)), Fights = g.Count(),
                Wins = g.Count(x => x.Fight.Result == "Won"), Turns = Quantile(g.Select(x => (double)x.Fight.Turns).ToList(), .5),
            }).ToList();
            var ranked = bosses.Where(b => b.Fights >= options.MinBossSamples).ToList();
            md.AppendLine("## Bosses");
            md.AppendLine();
            md.AppendLine(ranked.Count == 0 ? "No boss has " + options.MinBossSamples + " decided fights yet (`--min-boss-samples`); " + bosses.Count + " bosses met so far."
                : "Bosses with at least " + options.MinBossSamples + " decided fights (" + ranked.Count + " of " + bosses.Count + " met).");
            md.AppendLine();
            if (ranked.Count > 0)
            {
                void Table(string title, IEnumerable<BossRow> rows)
                {
                    md.AppendLine("### " + title);
                    md.AppendLine();
                    md.AppendLine("| boss | rounds | fights | player win rate | turns median |");
                    md.AppendLine("|---|---|---|---|---|");
                    foreach (var b in rows) md.AppendLine("| " + b.Boss + " | " + b.Rounds + " | " + b.Fights + " | " + Pct(b.Wins, b.Fights) + " | " + F(b.Turns) + " |");
                    md.AppendLine();
                }
                Table("Hardest (lowest player win rate)", ranked.OrderBy(b => (double)b.Wins / b.Fights).ThenByDescending(b => b.Fights).Take(8));
                Table("Easiest (highest player win rate)", ranked.OrderByDescending(b => (double)b.Wins / b.Fights).ThenByDescending(b => b.Fights).Take(8));
            }
            json["bosses"] = bosses;

            // Failures.
            var failures = runs.SelectMany(r => r.Failures).ToList();
            md.AppendLine("## Failures");
            md.AppendLine();
            if (failures.Count == 0) md.AppendLine("None.");
            else
            {
                md.AppendLine(failures.Count + " failures (" + failures.Count(f => f.Fatal) + " fatal) in " + runs.Count(r => r.Failures.Count > 0)
                    + " runs, " + failures.Select(f => f.Signature).Distinct().Count() + " causes. Repro one seed: `--seeds <seed> --inline --verbose --out <scratch folder>`"
                    + " with the same `--policy`, `--player-skill`, `--difficulty` and `--ascension`.");
                md.AppendLine();
                foreach (var group in failures.GroupBy(f => f.Signature).OrderByDescending(g => g.Count()))
                {
                    var example = group.First();
                    md.AppendLine("### " + group.Count() + "x `" + example.Kind + "`" + (example.Fatal ? " (fatal)" : ""));
                    md.AppendLine();
                    md.AppendLine("- cause: `" + group.Key.Replace("`", "'") + "`");
                    md.AppendLine("- seeds: " + string.Join(", ", group.Select(f => f.Seed + " (round " + f.Round + ", turn " + f.Turn + (f.Boss != null ? ", " + f.Boss : "") + ")").Distinct().Take(8)));
                    md.AppendLine("- message: " + OneLine(example.Message));
                    if (example.Cards.Count > 0) md.AppendLine("- cards: " + string.Join(", ", example.Cards));
                    if (example.CardAffixes.Count > 0) md.AppendLine("- affixes: " + string.Join("; ", example.CardAffixes.Select(p => p.Key + "=" + string.Join("+", p.Value))));
                    if (example.Anomaly != null) md.AppendLine("- anomaly: " + example.Anomaly);
                    if (example.BossRelics.Count > 0) md.AppendLine("- boss relics: " + string.Join(", ", example.BossRelics));
                    if (example.LastAction != null) md.AppendLine("- last action: `" + OneLine(example.LastAction).Replace("`", "'") + "`");
                    if (example.Stack != null)
                    {
                        md.AppendLine();
                        md.AppendLine("```");
                        foreach (string line in example.Stack.Split('\n').Take(14)) md.AppendLine(line.TrimEnd());
                        md.AppendLine("```");
                    }
                    md.AppendLine();
                }
            }
            json["failures"] = failures.GroupBy(f => f.Signature).OrderByDescending(g => g.Count()).Select(g => new {
                signature = g.Key, count = g.Count(), fatal = g.First().Fatal, kind = g.First().Kind,
                seeds = g.Select(f => f.Seed).Distinct().Take(20).ToList(), example = g.First(),
            }).ToList();

            // Warnings: AI fallbacks and affix fallbacks (not failures: the fight went on).
            var fallbacks = fights.SelectMany(x => x.Fight.FallbackReasons.Select(reason => (x.Run.Seed, Reason: reason))).ToList();
            var affixWarnings = fights.SelectMany(x => x.Fight.Warnings.Select(w => (x.Run.Seed, Text: w))).ToList();
            md.AppendLine("## Warnings (the fight went on)");
            md.AppendLine();
            md.AppendLine("AI fallbacks (the pilot threw and BotDriver chose a bounded fallback move): " + fights.Sum(x => x.Fight.PlayerFallbacks + x.Fight.BossFallbacks)
                + " in " + fights.Count(x => x.Fight.PlayerFallbacks + x.Fight.BossFallbacks > 0) + " fights.");
            md.AppendLine();
            foreach (var group in fallbacks.GroupBy(f => Signatures.Clean(f.Reason)).OrderByDescending(g => g.Count()).Take(15))
                md.AppendLine("- " + group.Count() + "x " + OneLine(group.Key) + " (seeds " + string.Join(", ", group.Select(g => g.Seed).Distinct().Take(5)) + ")");
            md.AppendLine();
            md.AppendLine("Affix fallbacks (`RUN_AFFIX_FALLBACK`: a variant the engine could not build): " + affixWarnings.Count + ".");
            md.AppendLine();
            foreach (var group in affixWarnings.GroupBy(w => Signatures.Clean(w.Text)).OrderByDescending(g => g.Count()).Take(15))
                md.AppendLine("- " + group.Count() + "x " + OneLine(group.Key) + " (seeds " + string.Join(", ", group.Select(g => g.Seed).Distinct().Take(5)) + ")");
            md.AppendLine();
            json["fallbacks"] = fallbacks.GroupBy(f => Signatures.Clean(f.Reason)).Select(g => new { reason = g.Key, count = g.Count(), seeds = g.Select(x => x.Seed).Distinct().Take(10) });
            json["affixFallbacks"] = affixWarnings.GroupBy(w => Signatures.Clean(w.Text)).Select(g => new { warning = g.Key, count = g.Count(), seeds = g.Select(x => x.Seed).Distinct().Take(10) });

            Directory.CreateDirectory(folder);
            WriteAtomic(Path.Combine(folder, "report.md"), md.ToString());
            WriteAtomic(Path.Combine(folder, "report.json"), JsonSerializer.Serialize(json, Json.Pretty));
        }

        private static string OneLine(string text) => (text ?? "").Replace('\r', ' ').Replace('\n', ' ').Trim();

        private static void WriteAtomic(string path, string text)
        {
            string temp = path + ".tmp";
            File.WriteAllText(temp, text);
            File.Move(temp, path, overwrite: true);
        }
    }
}
