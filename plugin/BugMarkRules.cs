using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text;

// remix 8.11: the bug mark (NativeBugMark: F10 by default, [Diagnostics] BugMarkKey) and the lines the log triage reads
// (remix/tools/log_triage.py, its "Posibles bugs" section). Client-free, so native-bindings-logic tests it.
//
// - Block: one BUG_MARK block in the BepInEx log. Its first line is "BUG_MARK #<n> <summary>", then one line per field
//   ("  <name>: <value>", one line each, no line breaks inside), then "BUG_MARK end #<n>". The triage lists every block,
//   with the lines of the log before it.
// - Ring: the last match events (MATCH_EVENT lines) the block shows.
// - TurnEnd: a PLAYER_TURN_END line each time the player ends a turn: mana left, the engine's options left besides End
//   Turn, and how long the turn had gone with no input (the log has no clock of its own). The triage flags a likely stuck
//   input: mana and options left, and StuckSeconds or more with no input before End Turn.
// - FxGap: whether a VFX telemetry observation is an effect that never ran (the client threw, or its spell never loaded).
//   NativeFxTelemetry logs one FX_GAP line per such effect when [Diagnostics] FxTelemetry is on.
internal static class BugMarkRules
{
    internal const string Tag = "BUG_MARK", TurnEndTag = "PLAYER_TURN_END", FxGapTag = "FX_GAP";
    internal const int EventLines = 12;
    // A turn with mana and options left and this long with no input before End Turn: likely stuck input (log_triage).
    internal const double StuckSeconds = 20;
    // FX_GAP lines per match at most (each distinct effect once).
    internal const int FxGapsPerMatch = 40;

    // The block's text: a first line, the fields, a last line. Values on one line each; null values as "-".
    internal static string Block(int number, string summary, IEnumerable<KeyValuePair<string, string>> fields)
    {
        var text = new StringBuilder();
        text.Append(Tag).Append(" #").Append(number.ToString(CultureInfo.InvariantCulture));
        if (!string.IsNullOrEmpty(summary)) text.Append(' ').Append(OneLine(summary));
        foreach (var field in fields ?? Enumerable.Empty<KeyValuePair<string, string>>())
            text.Append('\n').Append("  ").Append(OneLine(field.Key)).Append(": ").Append(field.Value == null ? "-" : OneLine(field.Value));
        text.Append('\n').Append(Tag).Append(" end #").Append(number.ToString(CultureInfo.InvariantCulture));
        return text.ToString();
    }

    // A value on one line: line breaks become " / ", tabs spaces, and it stops at 2000 characters.
    internal static string OneLine(string value)
    {
        if (value == null) return "";
        string text = value.Replace("\r\n", "\n").Replace('\r', '\n').Replace("\n", " / ").Replace('\t', ' ').Trim();
        return text.Length > 2000 ? text.Substring(0, 1999) + "…" : text;
    }

    // The last `size` lines added, oldest first.
    internal sealed class Ring
    {
        private readonly Queue<string> lines = new Queue<string>();
        private readonly int size;
        internal Ring(int size = EventLines) { this.size = Math.Max(1, size); }
        internal void Add(string line)
        {
            if (line == null) return;
            lines.Enqueue(line);
            while (lines.Count > size) lines.Dequeue();
        }
        internal void Clear() => lines.Clear();
        internal IReadOnlyList<string> Lines => lines.ToList();
    }

    // The line written when the player ends a turn.
    internal static string TurnEnd(string match, int turn, int mana, int maxMana, int optionsLeft, double idleSeconds, double turnSeconds) =>
        TurnEndTag + " match=" + (string.IsNullOrEmpty(match) ? "-" : match) + " turn=" + turn.ToString(CultureInfo.InvariantCulture)
        + " mana=" + mana.ToString(CultureInfo.InvariantCulture) + "/" + maxMana.ToString(CultureInfo.InvariantCulture)
        + " options=" + optionsLeft.ToString(CultureInfo.InvariantCulture)
        + " idle=" + Math.Max(0, idleSeconds).ToString("0.0", CultureInfo.InvariantCulture) + "s"
        + " turnTime=" + Math.Max(0, turnSeconds).ToString("0.0", CultureInfo.InvariantCulture) + "s"
        + (Stuck(mana, optionsLeft, idleSeconds) ? " stuck=likely" : "");

    // Mana and options left, and a long wait with no input before End Turn.
    internal static bool Stuck(int mana, int optionsLeft, double idleSeconds) => mana > 0 && optionsLeft > 0 && idleSeconds >= StuckSeconds;

    // Why an FX telemetry observation is an effect that never ran; null when it is not one. stage: the hooked method
    // ("SpellManager.CreateSpell", ...); prefab: the spell asset asked for; spellPresent: whether a spell came back.
    internal static string FxGap(string stage, string prefab, bool? spellPresent, string error)
    {
        if (!string.IsNullOrEmpty(error)) return "threw " + OneLine(error);
        if (spellPresent != false || string.IsNullOrEmpty(prefab) || stage == null) return null;
        // CreateSpell loads the asset, so a null is a load that failed; GetSpell may be a cache miss, so it is not counted.
        if (stage == "SpellManager.CreateSpell") return "spell did not load";
        if (stage == "SubSpellController.OnSubSpellLoadAttempted") return "sub-spell did not load";
        return null;
    }

    // The FX_GAP line, and the key that writes it once per match.
    internal static string FxGapLine(string match, string stage, string card, string prefab, string why, string stack = null) =>
        FxGapTag + " match=" + (string.IsNullOrEmpty(match) ? "-" : match) + " stage=" + (stage ?? "-") + " card=" + (string.IsNullOrEmpty(card) ? "-" : card)
        + " prefab=" + (string.IsNullOrEmpty(prefab) ? "-" : OneLine(prefab)) + " why=" + OneLine(why)
        + (string.IsNullOrEmpty(stack) ? "" : " stack=" + OneLine(stack));
    internal static string FxGapKey(string match, string stage, string card, string prefab, string why) =>
        (match ?? "") + "|" + (stage ?? "") + "|" + (card ?? "") + "|" + (prefab ?? "") + "|" + (why ?? "");
}
