using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text;

// remix.8.3 balance logs: how a run fight went (RUN_FIGHT_SUMMARY) and how the whole run went (RUN_SUMMARY), each a small
// JSON object on one line after its tag. remix/tools/log_triage.py reads them into its "Runs" section. Pure: the plugin
// fills the records from what it already has (NativeRunTelemetry) and nothing here changes a run. A run simulator can
// write the same lines, so a played run and a simulated one compare field by field.
public sealed class RunFightRecord
{
    public string Mode, Class, Boss, BossName, Result, Anomaly;
    public long Seed;
    // Round: the run's round of this fight (1 = the first boss). Ascension: the run's level (remix.8).
    public int Round, Ascension;
    // Turns: the player's own turns; GameTurns: the engine's turn count (both players' turns).
    public int Turns, GameTurns;
    // The player's hero and the boss's hero once the game has started (after the mulligan), and when it ended.
    public int HpStart, ArmorStart, HpEnd, ArmorEnd, BossHpStart, BossHpEnd;
    // remix 8.19 (the user heals, so the Health at the end says little): what the player's hero took over the game (Armor and
    // Health lost), the Health restored to it, the Armor it gained, and its lowest Health seen during the fight.
    public int DamageTaken, Healed, ArmorGained, HpLow;
    // The run as it went into the fight: deck size, passive treasures (relics), deck cards with an affix, golden copies.
    public int Deck, Relics, Affixed, Golden;
    // Real time from staging the fight to its result, in seconds.
    public double Seconds;
    // remix 8.23 (the playlog file only, never the log line): the map node's kind (Fight, Elite, Enhanced, Optional, FinalBoss),
    // the remix's version, the time of the result, the boss's relics and starting mana, the player's relics, and each turn.
    public string NodeKind, Version, Time;
    public int BossMana;
    public IList<string> BossRelics, PlayerRelics;
    public IList<RunTurnRecord> TurnLog;
}

// One game turn of a fight: whose it was, each side's mana (its maximum) and hand size at the end of it, the cards its player
// played, and the damage each hero took during it. Side 1 is the player, 2 the boss.
public sealed class RunTurnRecord
{
    public int Turn, Side, Mana1, Mana2, Hand1, Hand2, Played, DamageTo1, DamageTo2;
}

public sealed class RunSummaryRecord
{
    public string Mode, Class, Result;
    public long Seed;
    // Rounds: the furthest round reached (the last one fought or about to be). Fights, Turns, Seconds: what this session
    // logged of the run (a run continued over several sessions counts only the fights of this one).
    public int Rounds, BossesDefeated, Ascension, Fights, Turns, Deck, Relics;
    public double Seconds;
    // remix 8.23 (the playlog file only): the remix's version, the time it ended, and the passive treasures the run held.
    public string Version, Time;
    public IList<string> RelicIds;
}

public static class RunTelemetry
{
    public const string FightTag = "RUN_FIGHT_SUMMARY", RunTag = "RUN_SUMMARY";

    // How a fight ended, in the log's words: win, loss, concede (a loss the player conceded) or tie.
    public static string FightResult(RunFightResult result, bool conceded)
    {
        if (conceded && result != RunFightResult.Won) return "concede";
        switch (result)
        {
            case RunFightResult.Won: return "win";
            case RunFightResult.Lost: return "loss";
            case RunFightResult.Tied: return "tie";
            default: return "interrupted";
        }
    }

    // How a run ended: won, lost or abandoned (retired); active for a run still on.
    public static string RunResult(RunStatus status)
    {
        switch (status)
        {
            case RunStatus.Won: return "won";
            case RunStatus.Lost: return "lost";
            case RunStatus.Retired: return "abandoned";
            default: return "active";
        }
    }

    // The player's own turns out of the engine's turn count: the player who goes first has the odd turns.
    public static int PlayerTurns(int gameTurns, bool playerFirst) => Math.Max(0, playerFirst ? (gameTurns + 1) / 2 : gameTurns / 2);

    // Deck cards (copies) whose id plays with at least one affix.
    public static int AffixedCards(RunState run)
    {
        if (run?.Deck == null) return 0;
        // remix 8.15: each copy has its own affixes.
        return RunCopies.Affixed(run);
    }

    // Golden copies in the deck (triple merge, remix.8): at most as many as the deck holds of each card.
    public static int GoldenCards(RunState run)
    {
        if (run?.Deck == null || run.Remix?.Golden == null) return 0;
        int golden = 0;
        foreach (var card in run.Remix.Golden)
            golden += Math.Max(0, Math.Min(card.Value, run.Deck.Count(id => id == card.Key)));
        return golden;
    }

    // The furthest round a run reached: a won run its last boss's, any other the one it fought last or was about to.
    public static int RoundsReached(RunState run) => run == null ? 0 : run.Status == RunStatus.Won ? run.BossesDefeated : run.BossesDefeated + 1;

    public static string FightLine(RunFightRecord r) => FightTag + " " + new JsonLine()
        .Add("mode", r.Mode).Add("seed", r.Seed).Add("class", r.Class).Add("round", r.Round).Add("boss", r.Boss).Add("bossName", r.BossName)
        .Add("asc", r.Ascension).Add("result", r.Result).Add("turns", r.Turns).Add("gameTurns", r.GameTurns)
        .Add("hpStart", r.HpStart).Add("armorStart", r.ArmorStart).Add("hpEnd", r.HpEnd).Add("armorEnd", r.ArmorEnd)
        .Add("bossHpStart", r.BossHpStart).Add("bossHpEnd", r.BossHpEnd)
        .Add("damageTaken", r.DamageTaken).Add("healed", r.Healed).Add("armorGained", r.ArmorGained).Add("hpLow", r.HpLow)
        .Add("deck", r.Deck).Add("relics", r.Relics).Add("affixed", r.Affixed).Add("golden", r.Golden)
        .Add("anomaly", r.Anomaly).Add("seconds", r.Seconds).Close();

    public static string RunLine(RunSummaryRecord r) => RunTag + " " + new JsonLine()
        .Add("mode", r.Mode).Add("seed", r.Seed).Add("class", r.Class).Add("result", r.Result).Add("rounds", r.Rounds)
        .Add("bossesDefeated", r.BossesDefeated).Add("asc", r.Ascension).Add("fights", r.Fights).Add("turns", r.Turns)
        .Add("seconds", r.Seconds).Add("deck", r.Deck).Add("relics", r.Relics).Close();

    // The playlog file's lines (plugin/NativeRunTelemetry): the summary fields of the log line plus what only the file carries.
    // One JSON object per line, no tag. remix/tools/playlog.py reads them as it reads the log's.
    public static string FightJson(RunFightRecord r)
    {
        var turns = new StringBuilder("[");
        if (r.TurnLog != null)
            foreach (RunTurnRecord t in r.TurnLog)
            {
                if (turns.Length > 1) turns.Append(',');
                turns.Append(new JsonLine().Add("turn", t.Turn).Add("side", t.Side).Add("mana1", t.Mana1).Add("mana2", t.Mana2)
                    .Add("hand1", t.Hand1).Add("hand2", t.Hand2).Add("played", t.Played).Add("dmgTo1", t.DamageTo1).Add("dmgTo2", t.DamageTo2).Close());
            }
        turns.Append(']');
        return new JsonLine()
            .Add("mode", r.Mode).Add("seed", r.Seed).Add("class", r.Class).Add("round", r.Round).Add("boss", r.Boss).Add("bossName", r.BossName)
            .Add("asc", r.Ascension).Add("result", r.Result).Add("turns", r.Turns).Add("gameTurns", r.GameTurns)
            .Add("hpStart", r.HpStart).Add("armorStart", r.ArmorStart).Add("hpEnd", r.HpEnd).Add("armorEnd", r.ArmorEnd)
            .Add("bossHpStart", r.BossHpStart).Add("bossHpEnd", r.BossHpEnd)
            .Add("damageTaken", r.DamageTaken).Add("healed", r.Healed).Add("armorGained", r.ArmorGained).Add("hpLow", r.HpLow)
            .Add("deck", r.Deck).Add("relics", r.Relics).Add("affixed", r.Affixed).Add("golden", r.Golden)
            .Add("anomaly", r.Anomaly).Add("seconds", r.Seconds)
            .Add("nodeKind", r.NodeKind).Add("version", r.Version).Add("time", r.Time).Add("bossMana", r.BossMana)
            .AddRaw("bossRelics", Strings(r.BossRelics)).AddRaw("playerRelics", Strings(r.PlayerRelics)).AddRaw("turnLog", turns.ToString()).Close();
    }

    public static string RunJson(RunSummaryRecord r) => new JsonLine()
        .Add("mode", r.Mode).Add("seed", r.Seed).Add("class", r.Class).Add("result", r.Result).Add("rounds", r.Rounds)
        .Add("bossesDefeated", r.BossesDefeated).Add("asc", r.Ascension).Add("fights", r.Fights).Add("turns", r.Turns)
        .Add("seconds", r.Seconds).Add("deck", r.Deck).Add("relics", r.Relics)
        .Add("version", r.Version).Add("time", r.Time).AddRaw("relicIds", Strings(r.RelicIds)).Close();

    // remix 8.25: a run event that does not close the run (events.jsonl): "defeat" (the revive is on offer) and "revive".
    public static string RunEventJson(string mode, long seed, string cls, string kind, int round, string boss, string version, string time) => new JsonLine()
        .Add("mode", mode).Add("seed", seed).Add("class", cls).Add("event", kind).Add("round", round).Add("boss", boss)
        .Add("version", version).Add("time", time).Close();

    private static string Strings(IList<string> ids)
    {
        var text = new StringBuilder("[");
        if (ids != null)
            foreach (string id in ids)
            {
                if (text.Length > 1) text.Append(',');
                string one = new JsonLine().Add("v", id).Close();   // {"v":<escaped id>}
                text.Append(one, 5, one.Length - 6);
            }
        return text.Append(']').ToString();
    }

    // A flat JSON object on one line: strings escaped (no line break can get through), numbers in invariant form.
    private sealed class JsonLine
    {
        private readonly StringBuilder text = new StringBuilder("{");

        private JsonLine Key(string key)
        {
            if (text.Length > 1) text.Append(',');
            text.Append('"').Append(key).Append("\":");
            return this;
        }

        public JsonLine Add(string key, long value) { Key(key).text.Append(value.ToString(CultureInfo.InvariantCulture)); return this; }

        public JsonLine Add(string key, double value)
        {
            Key(key).text.Append(double.IsNaN(value) || double.IsInfinity(value) ? "0" : Math.Round(value, 1).ToString("0.0", CultureInfo.InvariantCulture));
            return this;
        }

        public JsonLine Add(string key, string value)
        {
            Key(key);
            if (value == null) { text.Append("null"); return this; }
            text.Append('"');
            foreach (char c in value)
            {
                if (c == '"' || c == '\\') text.Append('\\').Append(c);
                else if (c < ' ' || c == (char)0x2028 || c == (char)0x2029) text.Append("\\u").Append(((int)c).ToString("x4", CultureInfo.InvariantCulture));
                else text.Append(c);
            }
            text.Append('"');
            return this;
        }

        public JsonLine AddRaw(string key, string json) { Key(key).text.Append(json); return this; }

        public string Close() => text.Append('}').ToString();
    }
}
