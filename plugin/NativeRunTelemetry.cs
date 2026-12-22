using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using BepInEx.Logging;
using EngineGame = SabberStoneCore.Model.Game;

// remix.8.3: the balance lines of a run mode (RunTelemetry): RUN_FIGHT_SUMMARY when a run fight's result is saved, RUN_SUMMARY
// when the run ends (won, lost or retired). NativeRunModes calls in at staging, every frame of the fight and at the result;
// what it logs is read from the run, the encounter and the finished game, and nothing here changes either. Fail-soft: a
// line that cannot be built is skipped with a warning, never an exception into the run's flow.
internal static class NativeRunTelemetry
{
    private static ManualLogSource log;

    // The fight under way: what the run brought into it, and its heroes once the game started (after the mulligan).
    private sealed class Fight
    {
        internal string Id;
        internal RunFightRecord Record;
        internal long Staged;
        internal bool Started;
        // remix 8.23 (playlog): the turn being watched, and the turns finished. Cumulative damage at the end of the last one.
        internal RunTurnRecord Turn;
        internal int Damage1, Damage2;
        internal List<RunTurnRecord> Turns = new List<RunTurnRecord>();
    }

    // What this session logged of each run (mode and seed): fights, turns and real time, for RUN_SUMMARY.
    private sealed class Totals { internal int Fights, Turns; internal double Seconds; }

    private static Fight current;
    private static readonly Dictionary<string, Totals> totals = new Dictionary<string, Totals>(StringComparer.Ordinal);

    internal static void Install(ManualLogSource logger) => log = logger;

    private static string RunKey(string mode, long seed) => mode + "#" + seed;

    // StartFight, once the fight is marked under way: the run as it goes in. The staged match's starting Health stands until
    // the game itself has started (a fight that ends before that logs it).
    internal static void FightStaged(string fightId, RunDefinition definition, RunState run, RunEncounter encounter, EncounterSpec spec, RunEngine engine = null)
    {
        try
        {
            current = null;
            int playerHealth = spec?.PlayerStartingHealth ?? 0;
            int bossHealth = spec == null ? 0 : spec.NpcStartingHealth > 0 ? spec.NpcStartingHealth : HeroHealth(spec.NpcHero);
            current = new Fight {
                Id = fightId,
                Staged = Stopwatch.GetTimestamp(),
                Record = new RunFightRecord {
                    Mode = definition?.Id, Seed = run?.Seed ?? 0, Class = run?.Class,
                    Round = encounter?.Round ?? run?.Round ?? 0, Boss = encounter?.Boss?.Id, BossName = CardName(encounter?.Boss?.Hero),
                    Ascension = run?.Remix?.Ascension ?? 0, Anomaly = encounter?.Anomaly,
                    Deck = run?.Deck?.Count ?? 0, Relics = run?.Passives?.Count ?? 0,
                    Affixed = RunTelemetry.AffixedCards(run), Golden = RunTelemetry.GoldenCards(run),
                    HpStart = playerHealth, BossHpStart = bossHealth,
                    NodeKind = NodeKind(engine, run, encounter), Version = Version(), BossMana = encounter?.BossStartingMana ?? 0,
                    BossRelics = (encounter?.BossRelics ?? new string[0]).Concat(encounter?.BossTreasures ?? new string[0]).ToList(),
                    PlayerRelics = (encounter?.Passives ?? (IEnumerable<string>)run?.Passives ?? new string[0]).ToList(),
                },
            };
        }
        catch (Exception error) { Skip("fight " + fightId + " not tracked", error); }
    }

    // Every frame of the staged fight: the heroes' Health and Armor once the game is past its mulligan.
    internal static void Observe(string fightId, EngineGame game)
    {
        Fight fight = current;
        if (fight == null || fight.Id != fightId || game == null) return;
        if (fight.Started)
        {
            WatchTurn(fight, game);
            // remix 8.19: the lowest Health the player's hero reached (read every frame; a dip healed in the same frame is missed).
            try { if (game.State != SabberStoneCore.Enums.State.COMPLETE) fight.Record.HpLow = Math.Min(fight.Record.HpLow, game.Player1.Hero.Health); }
            catch (Exception) { }
            return;
        }
        try
        {
            if (game.Turn < 1 || game.State == SabberStoneCore.Enums.State.COMPLETE) return;
            fight.Started = true;
            fight.Record.HpStart = game.Player1.Hero.Health;
            fight.Record.HpLow = fight.Record.HpStart;
            fight.Record.ArmorStart = game.Player1.Hero.Armor;
            fight.Record.BossHpStart = game.Player2.Hero.Health;
            WatchTurn(fight, game);
        }
        catch (Exception error)
        {
            fight.Started = true;
            Skip("fight " + fightId + " start not read", error);
        }
    }

    // remix 8.23: the playlog's per-turn data. Each frame refreshes the turn under way (hands, mana, cards played); when the
    // engine's turn number moves on, the finished one is kept with the damage each hero took during it.
    private static void WatchTurn(Fight fight, EngineGame game)
    {
        try
        {
            if (game.State == SabberStoneCore.Enums.State.COMPLETE) return;
            if (fight.Turn != null && fight.Turn.Turn != game.Turn) FinishTurn(fight, game);
            if (fight.Turn == null) fight.Turn = new RunTurnRecord { Turn = game.Turn };
            RunTurnRecord t = fight.Turn;
            t.Side = game.CurrentPlayer == game.Player1 ? 1 : 2;
            t.Mana1 = game.Player1.BaseMana; t.Mana2 = game.Player2.BaseMana;
            t.Hand1 = game.Player1.HandZone.Count; t.Hand2 = game.Player2.HandZone.Count;
            t.Played = game.CurrentPlayer?.NumCardsPlayedThisTurn ?? 0;
            t.DamageTo1 = game.Player1.HeroDamageTakenThisGame - fight.Damage1;
            t.DamageTo2 = game.Player2.HeroDamageTakenThisGame - fight.Damage2;
        }
        catch (Exception) { }
    }

    private static void FinishTurn(Fight fight, EngineGame game)
    {
        if (fight.Turn == null) return;
        fight.Turns.Add(fight.Turn);
        fight.Damage1 += fight.Turn.DamageTo1;
        fight.Damage2 += fight.Turn.DamageTo2;
        fight.Turn = null;
    }

    // ---- The playlog files (remix 8.23): one JSON line per fight and per run, kept after the game restarts.

    // <install root>\playlog (the client folder's parent: BepInEx's game root is <root>\client). Null when it cannot be told.
    internal static string PlaylogFolder()
    {
        try
        {
            string game = BepInEx.Paths.GameRootPath;
            if (string.IsNullOrEmpty(game)) return null;
            string parent = Directory.GetParent(game.TrimEnd('\\', '/'))?.FullName;
            return Path.Combine(parent ?? game, "playlog");
        }
        catch (Exception) { return null; }
    }

    private static void Playlog(string file, string line)
    {
        try
        {
            string folder = PlaylogFolder();
            if (folder == null) return;
            Directory.CreateDirectory(folder);
            File.AppendAllText(Path.Combine(folder, file), line + "\n", new System.Text.UTF8Encoding(false));
        }
        catch (Exception error) { Skip("playlog " + file + " not written", error); }
    }

    // The installed remix's version (install.json's releaseVersion, next to the client folder); null when unreadable.
    internal static string Version()
    {
        try
        {
            string folder = PlaylogFolder();
            if (folder == null) return null;
            string text = File.ReadAllText(Path.Combine(Path.GetDirectoryName(folder), "install.json"));
            Match m = Regex.Match(text, "\"releaseVersion\"\\s*:\\s*\"([^\"]*)\"");
            return m.Success ? m.Groups[1].Value : null;
        }
        catch (Exception) { return null; }
    }

    private static string NodeKind(RunEngine engine, RunState run, RunEncounter encounter)
    {
        try
        {
            RunMapNode node = engine?.MapFoughtNode(run);
            return node != null ? node.Kind.ToString() : "Fight";
        }
        catch (Exception) { return null; }
    }

    // TrySettleFight, once the result is saved: one RUN_FIGHT_SUMMARY, and RUN_SUMMARY if the run ended with it.
    internal static void FightSettled(string fightId, EngineGame game, RunFightResult result, bool conceded, RunState run, RunDefinition definition)
    {
        try
        {
            Fight fight = current;
            current = null;
            if (fight != null && fight.Id == fightId)
            {
                RunFightRecord record = fight.Record;
                record.Result = RunTelemetry.FightResult(result, conceded);
                long elapsed = Stopwatch.GetTimestamp() - fight.Staged;
                record.Seconds = elapsed > 0 ? elapsed / (double)Stopwatch.Frequency : 0;
                if (game != null)
                {
                    record.GameTurns = game.Turn;
                    record.Turns = RunTelemetry.PlayerTurns(game.Turn, game.FirstPlayer == null || game.FirstPlayer == game.Player1);
                    record.HpEnd = game.Player1.Hero.Health;
                    record.ArmorEnd = game.Player1.Hero.Armor;
                    record.BossHpEnd = game.Player2.Hero.Health;
                    record.DamageTaken = game.Player1.HeroDamageTakenThisGame;
                    record.Healed = game.Player1.HeroHealedThisGame;
                    record.ArmorGained = game.Player1.HeroArmorGainedThisGame;
                    record.HpLow = fight.Started ? Math.Min(record.HpLow, record.HpEnd) : record.HpEnd;
                }
                Totals logged = TotalsOf(record.Mode, record.Seed);
                logged.Fights++;
                logged.Turns += record.Turns;
                logged.Seconds += record.Seconds;
                log?.LogInfo(RunTelemetry.FightLine(record));
                try
                {
                    if (game != null)
                    {
                        WatchTurn(fight, game);
                        // The last frame may have missed the blow that ended it: the totals come from the finished game.
                        if (fight.Turn != null)
                        {
                            fight.Turn.DamageTo1 = game.Player1.HeroDamageTakenThisGame - fight.Damage1;
                            fight.Turn.DamageTo2 = game.Player2.HeroDamageTakenThisGame - fight.Damage2;
                            fight.Turns.Add(fight.Turn);
                        }
                    }
                    record.TurnLog = fight.Turns;
                    record.Time = DateTime.UtcNow.ToString("o");
                    Playlog("fights.jsonl", RunTelemetry.FightJson(record));
                }
                catch (Exception error) { Skip("playlog fight not written", error); }
            }
        }
        catch (Exception error) { Skip("fight " + fightId + " summary not logged", error); }
        // remix 8.25: a defeat with its revive on offer records the defeat and leaves the run open (RunEnded comes with Decline).
        if (run != null && run.Status != RunStatus.Active)
        {
            if (run.Remix?.RevivePending == true) RunEvent(run, definition, "defeat");
            else RunEnded(run, definition);
        }
    }

    // remix 8.25: the DEFEAT screen calls this after RunEngine.Revive ("revive"); the defeat itself is written with the fight's result.
    internal static void RunEvent(RunState run, RunDefinition definition, string kind)
    {
        try
        {
            if (run == null) return;
            Playlog("events.jsonl", RunTelemetry.RunEventJson(definition?.Id ?? run.Definition, run.Seed, run.Class, kind,
                run.BossesDefeated + 1, run.LostTo ?? run.NextBoss, Version(), DateTime.UtcNow.ToString("o")));
        }
        catch (Exception error) { Skip("playlog run event not written", error); }
    }

    // A run that ended: with its last fight (won or lost) or retired from the run screen.
    internal static void RunEnded(RunState run, RunDefinition definition)
    {
        try
        {
            if (run == null) return;
            string mode = definition?.Id ?? run.Definition;
            Totals logged = TotalsOf(mode, run.Seed);
            totals.Remove(RunKey(mode, run.Seed));
            var summary = new RunSummaryRecord {
                Mode = mode, Seed = run.Seed, Class = run.Class, Result = RunTelemetry.RunResult(run.Status),
                Rounds = RunTelemetry.RoundsReached(run), BossesDefeated = run.BossesDefeated, Ascension = run.Remix?.Ascension ?? 0,
                Fights = logged.Fights, Turns = logged.Turns, Seconds = logged.Seconds,
                Deck = run.Deck?.Count ?? 0, Relics = run.Passives?.Count ?? 0,
            };
            log?.LogInfo(RunTelemetry.RunLine(summary));
            try
            {
                summary.Version = Version(); summary.Time = DateTime.UtcNow.ToString("o");
                summary.RelicIds = run.Passives?.ToList();
                Playlog("runs.jsonl", RunTelemetry.RunJson(summary));
            }
            catch (Exception error) { Skip("playlog run not written", error); }
        }
        catch (Exception error) { Skip("run summary not logged", error); }
    }

    private static Totals TotalsOf(string mode, long seed)
    {
        string key = RunKey(mode, seed);
        if (!totals.TryGetValue(key, out Totals found)) totals[key] = found = new Totals();
        return found;
    }

    internal static string CardName(string id)
    {
        if (id == null) return null;
        try { return SabberStoneCore.Model.Cards.FromId(id).Name; }
        catch (Exception) { return null; }
    }

    private static int HeroHealth(string id)
    {
        if (id == null) return 0;
        try { return SabberStoneCore.Model.Cards.FromId(id)[SabberStoneCore.Enums.GameTag.HEALTH]; }
        catch (Exception) { return 0; }
    }

    private static void Skip(string what, Exception error)
    {
        try { log?.LogWarning("RUN_TELEMETRY " + what + ": " + error.Message); }
        catch (Exception) { }
    }
}
