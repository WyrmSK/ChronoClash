// remix 8.39: a run boss's own pauses between actions (the user: "se puede acelerar algunas animaciones?"). A run boss has no
// personality pauses (RunBossPilot's Mission personality), so its artificial delay is the look at the card it acts with
// (NpcPresentation.ActedCardDwell): the live log of 8.38 (60 boss turns) had pauseMs 45 s of 419 s of boss turns, up to
// 3.9 s in one turn. A run boss now hovers the card it decided on while the client still shows its previous action
// (NpcPresentation.HoverDecided, called by NativeMatch while the runner waits for the board to settle), looks at it for half
// as long, and stops looking after 1.5 s a turn. What the runner waits for is unchanged: it still acts only once the client
// is idle (or after the runner's guard), so no action is sent earlier than before.
internal static class RunBossPacing
{
    internal const double DwellMilliseconds = 150;
    internal const double HoverGapMilliseconds = 300;
    internal const double ArtificialDelayBudgetMilliseconds = 1500;
    // remix 8.69 (the user: minions on top of each other after Ohn'ahra's three cards): the boss starts its turn once the human's
    // end of turn has been shown (some 5 s a card there; it waited 1.5 s in all). Its later actions keep the short guard: they
    // only queue behind its own, and it thinks meanwhile.
    internal const double FirstIdleWaitMilliseconds = 20000;

    internal static void Apply(NpcPresentation presentation)
    {
        if (presentation == null) return;
        presentation.DwellMilliseconds = DwellMilliseconds;
        presentation.HoverGapMilliseconds = HoverGapMilliseconds;
    }

    internal static void Apply(NpcTurnRunner runner)
    {
        if (runner == null) return;
        runner.ArtificialDelayBudgetMilliseconds = ArtificialDelayBudgetMilliseconds;
        runner.FirstIdleWaitMilliseconds = FirstIdleWaitMilliseconds;
    }
}
