using System;
using System.Linq;

// remix 8.25: one revive per run. The first defeat of a run (a conceded fight too) can be revived once, free; a defeat in an optional
// fight ends the run. While the revive is on offer the run is Lost with Remix.RevivePending: it is not finished (no run-end
// bookkeeping) and a reload keeps it. The DEFEAT screen calls CanRevive, then Revive or Decline.
public sealed partial class RunEngine
{
    // Off until the DEFEAT screen offers the choice (NativeRunModes): a defeat then ends the run as it always did.
    public bool ReviveEnabled { get; set; }

    // The run is lost and its one revive is still on offer.
    public bool CanRevive(RunState state) =>
        ReviveEnabled && state != null && state.Status == RunStatus.Lost && state.Remix.RevivePending && !state.Remix.ReviveUsed;

    // Takes the revive: the run is Active again, with the fight that killed the player to play again. On the map the row is given back
    // (remix 8.37, ReopenMapRow): every round fight of it can be picked, the killer too, an elite or an enhanced one as well; a row with
    // no other fight (the final boss, a single fight) plays the same one again. (Until 8.37 the killer was locked.)
    public void Revive(RunState state)
    {
        if (!CanRevive(state)) throw new InvalidOperationException("The run has no revive to take.");
        RunRemixState remix = state.Remix;
        string killer = state.LostTo ?? throw new InvalidOperationException("The run was not lost to a boss.");
        remix.RevivePending = false;
        remix.ReviveUsed = true;
        state.Status = RunStatus.Active;
        state.LostTo = null;
        state.RunEndSeen = false;
        state.NextBoss = killer;
        ReopenMapRow(state);
    }

    // The player turned the revive down: the run ends as lost, and its end can be finalized (MarkRunEndSeen).
    public void Decline(RunState state)
    {
        if (state == null) throw new ArgumentNullException(nameof(state));
        if (state.Status == RunStatus.Lost) state.Remix.RevivePending = false;
    }
}
