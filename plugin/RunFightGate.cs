// Remix: whether Play on a run mode's screen starts the run's next fight. A run that waits for a choice (a new run's opening
// offer: hero power, challenge or draft; or a run left mid-choice) has no fight to start: the engine refuses it ("Choose
// the pending reward before the next fight"), so the run screen shows the choice first (NativeRunModes.StartFight).
// A started run with nothing to choose plays from the run screen without the hero picker (NativeRunModes.HeroSelectAsked).
// Client-free.
internal static class RunFightGate
{
    internal static bool AwaitsChoice(RunState run) => run != null && run.Status == RunStatus.Active && run.Offer != null;

    // Play on the run screen asks for the fight straight away, with no hero picker: the run has started and chosen what it
    // waited for. The client sends a run with no boss defeated to its hero picker, whose hero the started run ignores.
    internal static bool PlaysDirectly(RunState run) => run != null && run.Status == RunStatus.Active && run.Offer == null;
}
