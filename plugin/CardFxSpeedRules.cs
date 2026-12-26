using System;
using System.Collections.Generic;
using System.Linq;

// remix 8.39: a few cards whose effects the client shows for a long time run faster (the user: "se puede acelerar algunas
// animaciones? por ejemplo Tame Pet y esas"). Client-free rules for NativeCardFxSpeed: the list, the speed, and the state that
// owns Unity's time scale while a listed card's block plays and always gives it back. Not a game speed: every other card,
// attack, turn and screen plays as before. Off with the config entry [Remix] FastCardEffects = false.
internal static class CardFxSpeedRules
{
    // The config entry's default: on.
    internal const bool DefaultOn = true;

    // Card id -> how much faster its PLAY, POWER and TRIGGER blocks play (and every block nested in them). Keep it short: one
    // line per card, with why it is here. A boss card's preview (the big card on the left) keeps its normal time: the speed-up
    // waits for it to close. From the live log of 13/12 (60 run-boss turns; it has no clock per block, so a boss card counts
    // when it started on an idle board and still kept the client busy past the runner's 1.5 s idle guard after the next
    // decision). From the next session on, CARD_FX_TIME lines (below) measure every card block of 2 s or more.
    internal static readonly IReadOnlyDictionary<string, float> SlowCards = new Dictionary<string, float>(StringComparer.Ordinal)
    {
        ["MEND_300"] = 2f,       // Tame Pet: named by the user ("por ejemplo Tame Pet y esas").
        ["ULDA_BOSS_74p"] = 2f,  // Burst of Light (Uldum boss hero power): client busy >= 3.6 s from an idle board.
        ["OG_100"] = 2f,         // Shadow Word: Horror: client busy >= 2.6 s from an idle board.
        ["EDR_851p"] = 2f,       // Blessing of the Wisp: its single volley scope holds one client cue per hit; run at 2x.
    };

    // A listed block that is still running after this much real time gives the time scale back and is not sped up again: a
    // block that long is stuck or waiting on something else, and the board must never stay fast.
    internal const double MaxFastSeconds = 8;
    // Any card block (listed or not) that takes at least this long is logged as CARD_FX_TIME, to measure the list.
    internal const double LogBlockSeconds = 2;
    // A block's task lists can leave a frame without a current list between them; this long without one ends the block.
    internal const double BlockGapSeconds = .25;

    // remix 9.21 (the user: "empecé el turno y mi Murgurgle no puede atacar", then "ahora sí, pero tardó un rato": the boss's
    // Avenging Wrath took 10.5 s on screen): any card block, listed or not, that is still playing after LongBlockSeconds plays
    // faster, more so past LongerBlockSeconds. The measured worst (CARD_FX_TIME, 20-21/12): Meteorologist 20.8 s, Death Speaker
    // Blackthorn 12.8 s, Avenging Wrath 10.5 s. Same holds as a listed card (a card preview on screen, the game over, a choice
    // on screen); a block still running after LongMaxSeconds is given back (stuck, or waiting on something else).
    internal const double LongBlockSeconds = 3, LongerBlockSeconds = 8, LongMaxSeconds = 30;
    internal const float LongFactorValue = 2f, LongerFactorValue = 3f;

    internal static float LongFactor(double seconds) =>
        seconds < LongBlockSeconds ? 1f : seconds < LongerBlockSeconds ? LongFactorValue : LongerFactorValue;

    internal static float Factor(string cardId) =>
        cardId != null && SlowCards.TryGetValue(cardId, out float factor) && factor > 1f && factor <= 4f ? factor : 1f;

    internal static string Describe() =>
        string.Join(",", SlowCards.OrderBy(pair => pair.Key, StringComparer.Ordinal).Select(pair => pair.Key + "x" + pair.Value.ToString("0.##", System.Globalization.CultureInfo.InvariantCulture)));
}

// Owns Unity's time scale for one listed block at a time. Step returns the value to write this frame (null: write nothing).
// It only takes the scale when it is exactly 1 (never on a paused or slowed client), it lets go without writing when someone
// else changed the scale meanwhile, and Restore gives back what it found.
internal sealed class CardFxSpeed
{
    private float? owned;
    private float saved = 1f;
    private string key, expired;
    private double since;

    internal bool Owned => owned.HasValue;
    internal string Key => key;

    // on: the option; block: a key for the running listed block (null: none); factor: its speed; hold: keep normal time now
    // (a card preview on screen, the game over); current: Time.timeScale; now: real seconds.
    // maxSeconds: how long a block may stay fast (CardFxSpeedRules.MaxFastSeconds for a listed card, LongMaxSeconds for a long one).
    internal float? Step(bool on, string block, float factor, bool hold, float current, double now, double maxSeconds = CardFxSpeedRules.MaxFastSeconds)
    {
        if (owned.HasValue && Math.Abs(current - owned.Value) > .001f) { owned = null; return null; }
        // The clock of a block starts when it is first seen and survives frames without a current task list.
        if (block != null && block != key) { key = block; since = now; }
        bool want = on && block != null && factor > 1f && !hold && block != expired;
        if (want && now - since > maxSeconds) { expired = block; want = false; }
        if (!want) return Restore();
        if (owned.HasValue) return owned.Value == factor ? (float?)null : (owned = factor);
        if (Math.Abs(current - 1f) > .001f) return null;
        saved = current; owned = factor;
        return factor;
    }

    // The scale to write to give it back (null: not held).
    internal float? Restore()
    {
        if (!owned.HasValue) return null;
        owned = null;
        return saved;
    }

    internal bool Expired(string block) => block != null && block == expired;
}

// Measures card blocks for CARD_FX_TIME: one line when a top-level PLAY, POWER or TRIGGER block that took at least
// CardFxSpeedRules.LogBlockSeconds of real time ends.
internal sealed class CardFxTimer
{
    private string key, line;
    private double started, seen;

    // The block being timed is this one (its log fields are already kept).
    internal bool Running(string block) => block != null && block == key;

    // How long the block being timed has run (0 for another block).
    internal double Elapsed(string block, double now) => Running(block) ? now - started : 0;

    // block: a key for the running top-level card block (null: none); describe: its log fields; now: real seconds.
    // Returns a finished block's line, or null.
    internal string Observe(string block, string describe, double now)
    {
        if (block != null && block == key) { seen = now; return null; }
        if (block == null && key != null && now - seen < CardFxSpeedRules.BlockGapSeconds) return null;
        string done = key != null && seen - started >= CardFxSpeedRules.LogBlockSeconds
            ? line + " ms=" + ((int)Math.Round(1000 * (seen - started))).ToString(System.Globalization.CultureInfo.InvariantCulture) : null;
        key = block; line = describe; started = seen = now;
        return done;
    }
}
