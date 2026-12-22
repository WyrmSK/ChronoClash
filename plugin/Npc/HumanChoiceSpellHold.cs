using System;
using System.Collections.Generic;

// The human's side of #238 (remix.8.2, Nellie, the Great Thresher: three Discovers, then the board stayed dark).
// A decision battlecry answers in steps, and each answer opens a new POWER block of the source. For every such block the
// client's PowerSpellController.InitPowerSpell takes the card's one shared play spell and, if that spell is still active,
// sets it to NONE before running it again; a fullscreen part of the cut spell (Nellie's darkened board, Elise's leaves)
// then never ends. The client shows the choice once the choice's pre-task list is done, which is often before the spell's
// tail has ended, so a quick pick lands on a live spell. The answer is held until the source's play spell has ended, at
// most SpellWaitMilliseconds, and goes at once near the turn's deadline. The client has already hidden the choice and
// waits for EntitiesChosen, as it would for a slow server. Only decision battlecries: an ordinary Discover keeps its
// block open across the choice and starts no new POWER block.
internal sealed class HumanChoiceSpellHold
{
    internal const double SpellWaitMilliseconds = OpposingChoicePacing.SpellWaitMilliseconds;
    // The held answer goes this long before the turn's deadline, so the timer never answers in its place.
    internal const double DeadlineMarginMilliseconds = 1000;

    internal int ChoiceId { get; }
    internal List<int> Picks { get; }
    internal string SourceCard { get; }
    private readonly double started;
    // Set once on release: spell (the play spell ended), cap (it did not end in time), deadline, or a drop reason.
    internal string Released { get; private set; }
    internal double WaitedMilliseconds { get; private set; }

    private HumanChoiceSpellHold(int choiceId, List<int> picks, string sourceCard, double now)
    {
        ChoiceId = choiceId; Picks = picks; SourceCard = sourceCard; started = now;
    }

    // Null: answer at once. sourceSpellActive may be null (nothing to probe) and may throw; both count as ended.
    internal static HumanChoiceSpellHold Begin(int choiceId, List<int> picks, string sourceCard, bool general,
        bool sourceIsDecisionBattlecry, Func<bool> sourceSpellActive, double now, double deadlineLeft)
    {
        if (!general || !sourceIsDecisionBattlecry || picks == null || deadlineLeft <= DeadlineMarginMilliseconds
            || !SpellActive(sourceSpellActive)) return null;
        return new HumanChoiceSpellHold(choiceId, new List<int>(picks), sourceCard, now);
    }

    // True once the held answer may go.
    internal bool Ready(double now, Func<bool> sourceSpellActive, double deadlineLeft)
    {
        if (Released != null) return true;
        string reason = !SpellActive(sourceSpellActive) ? "spell"
            : now - started >= SpellWaitMilliseconds ? "cap"
            : deadlineLeft <= DeadlineMarginMilliseconds ? "deadline" : null;
        if (reason == null) return false;
        Release(now, reason);
        return true;
    }

    // The choice was answered or withdrawn another way (timer, game over, a new match): the held answer is dropped.
    internal void Drop(double now, string reason)
    {
        if (Released == null) Release(now, reason);
    }

    private void Release(double now, string reason)
    {
        Released = reason;
        WaitedMilliseconds = Math.Max(0, now - started);
    }

    private static bool SpellActive(Func<bool> probe)
    {
        if (probe == null) return false;
        try { return probe(); } catch (Exception) { return false; }
    }
}
