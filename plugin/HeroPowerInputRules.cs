// Client-free rules for NativeSpellWatchdog's hero power backstop (NativeSpellWatchdog.HeroPower.cs).
// Card.PlayHeroPowerAnimation turns the hero power's input off when EXHAUSTED changes and turns it back on only once the
// power's play effect (Card.GetPlaySpell(0)) is back in state NONE. A play effect that never attaches to its POWER block
// stays active for good, and the power can never be clicked again while the rest of the game goes on. remix.8.10: Undermine
// (DALA_Warrior_HP2) worked once and never again in run:1c57; with 3 mana left after Whirlwind it was the only action left,
// so the turn looked locked. The engine kept offering it (AllOptions).
// The backstop acts only when nothing can still finish that effect: the power queue is idle, no target, sub-option or choice
// is open, no card is held, and the engine offers the power (GameState.IsValidOption), all held for StuckSeconds.
internal static class HeroPowerInputRules
{
    internal const double StuckSeconds = 3, StepSeconds = 1.5;

    internal enum Step { None, Cancel, Deactivate, EnableInput }

    internal static bool Stuck(bool queueIdle, bool selecting, bool gameOver, bool validOption, bool inputEnabled)
        => queueIdle && !selecting && !gameOver && validOption && !inputEnabled;

    // stuckFor: seconds Stuck has held without a break; sinceStep: seconds since the last step taken (any value before the first).
    // First CANCEL (Card.DeactivatePlaySpell, the client's own cleanup), then Deactivate (state NONE), and only with the effect
    // already NONE turn the input back on.
    internal static Step Next(double stuckFor, double sinceStep, Step last, bool playSpellActive)
    {
        if (stuckFor < StuckSeconds) return Step.None;
        if (last != Step.None && sinceStep < StepSeconds) return Step.None;
        if (playSpellActive) return last == Step.None ? Step.Cancel : last == Step.Cancel ? Step.Deactivate : Step.None;
        return last == Step.EnableInput ? Step.None : Step.EnableInput;
    }
}
