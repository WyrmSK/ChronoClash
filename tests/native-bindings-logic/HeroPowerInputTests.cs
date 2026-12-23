// remix.8.10: Undermine (DALA_Warrior_HP2) could not be used again after its first use. Client-free model of the hero power
// backstop (HeroPowerInputRules) and the source pin of its hook in NativeSpellWatchdog.
internal static class HeroPowerInputTests
{
    private static void Check(bool ok, string name)
    {
        if (!ok) throw new Exception("hero power input: " + name);
        Console.WriteLine("PASS hero power input: " + name);
    }

    internal static void Run(string root)
    {
        // Stuck only when nothing can still finish the effect and the engine offers the power.
        Check(HeroPowerInputRules.Stuck(queueIdle: true, selecting: false, gameOver: false, validOption: true, inputEnabled: false),
            "an offered power with its input off and an idle queue is stuck");
        Check(!HeroPowerInputRules.Stuck(false, false, false, true, false), "a pending power queue can still finish the effect");
        Check(!HeroPowerInputRules.Stuck(true, true, false, true, false), "a target, sub-option or choice in progress is left alone");
        Check(!HeroPowerInputRules.Stuck(true, false, true, true, false), "game over is left alone");
        Check(!HeroPowerInputRules.Stuck(true, false, false, false, false), "a power the engine does not offer (used, no mana) is left alone");
        Check(HeroPowerInputRules.Stuck(true, false, false, false, false, effectActive: true),
            "a used power whose effect outlives its block is not left until the next offer");
        Check(!HeroPowerInputRules.Stuck(false, false, false, false, false, true) && !HeroPowerInputRules.Stuck(true, true, false, false, false, true)
            && !HeroPowerInputRules.Stuck(true, false, true, false, false, true) && !HeroPowerInputRules.Stuck(true, false, false, false, true, true),
            "an effect whose block still runs, that still picks a target, or that holds no input is left alone");
        Check(!HeroPowerInputRules.Stuck(true, false, false, true, true), "a clickable power is left alone");

        var none = HeroPowerInputRules.Step.None;
        Check(HeroPowerInputRules.Next(HeroPowerInputRules.StuckSeconds - 0.1, 99, none, true) == none, "no step before the grace");
        Check(HeroPowerInputRules.Next(HeroPowerInputRules.StuckSeconds, 99, none, true) == HeroPowerInputRules.Step.Cancel,
            "first the client's own cancel of the play effect");
        Check(HeroPowerInputRules.Next(10, 0.5, HeroPowerInputRules.Step.Cancel, true) == none, "each step waits for the previous one");
        Check(HeroPowerInputRules.Next(10, HeroPowerInputRules.StepSeconds, HeroPowerInputRules.Step.Cancel, true) == HeroPowerInputRules.Step.Deactivate,
            "a cancel that did not end it is followed by a deactivate");
        Check(HeroPowerInputRules.Next(10, HeroPowerInputRules.StepSeconds, HeroPowerInputRules.Step.Deactivate, true) == none,
            "nothing stronger than a deactivate");
        Check(HeroPowerInputRules.Next(10, HeroPowerInputRules.StepSeconds, HeroPowerInputRules.Step.Cancel, false) == HeroPowerInputRules.Step.EnableInput,
            "with the effect over and the input still off, the input comes back");
        Check(HeroPowerInputRules.Next(10, 99, HeroPowerInputRules.Step.EnableInput, false) == none, "the input is turned on once");

        string hook = File.ReadAllText(Path.Combine(root, "plugin", "NativeSpellWatchdog.HeroPower.cs"));
        string watchdog = File.ReadAllText(Path.Combine(root, "plugin", "NativeSpellWatchdog.cs"));
        Check(watchdog.Contains("UpdateHeroPowers(front, matchId, now, log)") && watchdog.Contains("stuckPowers.Clear();"),
            "the watchdog runs the hero power check every sample and forgets it outside a native match");
        Check(!hook.Contains("front.IsValidOption(") && hook.Contains("front.GetOptionsPacket()?.List") && hook.Contains("card.IsInputEnabled()")
            && hook.Contains("Offered(front, entity), inputOn, active)") && hook.Contains("processor.GetCurrentTaskList() == null") && hook.Contains("front.IsInTargetMode()")
            && hook.Contains("card.DeactivatePlaySpell()") && hook.Contains("card.SetInputEnabled(true)")
            && hook.Contains("Record(\"HERO_POWER_INPUT_RELEASE\""),
            "the hook reads the engine's offer (never through the locked card), uses the client's own cleanup and logs each step");

        // The client starts a clicked power's play effect by itself; a companion borrows its card's id, not that effect, so nothing would end it.
        string bridge = File.ReadAllText(Path.Combine(root, "plugin", "ClientBridge.cs"));
        Check(bridge.Contains("PlayEffectSlots.Borrowed(") && bridge.Contains("\"ActivatePlaySpell\", nameof(BeforeLocalPlaySpell)"),
            "a click on a companion or a reinforcement never starts the effect of the card it borrows");
    }
}
