// Client-free rules for NativeSpellWatchdog's quest-complete backstop (NativeSpellWatchdog.QuestReward.cs).
// The client's QuestCompleteSpell, in its Death state, runs its block's tasks up to the reward's FULL_ENTITY and then waits
// until the reward card has an actor (WaitForRewardActor). A card gets an actor only in a zone, so a reward published with
// no zone and moved by a later TAG_CHANGE never gets one, and the spell blocks the history for good. remix 8.33: the Priest
// questline's last reward (SW_433t3) froze run:8c60 that way; the engine now publishes it in the hand (QuestRules.GrantCardReward).
// The backstop acts only on a QuestCompleteSpell held in Death, with a reward card that has no actor and is loading none,
// for StuckSeconds: first it runs the rest of the spell's own task list, which carries the later zone change, so the spell's
// own coroutine finds the actor and finishes as usual; only if that does not end it, the spell is deactivated.
internal static class QuestRewardStallRules
{
    internal const double StuckSeconds = 8, StepSeconds = 4;

    internal enum Step { None, RunTasks, Deactivate }

    internal static bool Stuck(bool deathState, bool rewardKnown, bool rewardHasActor, bool rewardActorLoading, bool gameOver)
        => deathState && rewardKnown && !rewardHasActor && !rewardActorLoading && !gameOver;

    // stuckFor: seconds Stuck has held without a break; sinceStep: seconds since the last step taken (any value before the first).
    internal static Step Next(double stuckFor, double sinceStep, Step last)
    {
        if (stuckFor < StuckSeconds) return Step.None;
        if (last != Step.None && sinceStep < StepSeconds) return Step.None;
        return last == Step.None ? Step.RunTasks : last == Step.RunTasks ? Step.Deactivate : Step.None;
    }
}
