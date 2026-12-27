// remix 8.39: a short list of slow cards plays its effects faster (plugin/CardFxSpeedRules.cs, plugin/NativeCardFxSpeed.cs), and
// a run boss looks at the card it acts with for less (plugin/Npc/RunBossPacing.cs; its runner checks are in native-match-logic).
// Client-free: the list, the time-scale owner (always gives the scale back), the block timer, and the hooks pinned in the source.
internal static class CardFxSpeedTests
{
    private static void Check(bool ok, string name)
    {
        if (!ok) throw new Exception("card fx speed: " + name);
        Console.WriteLine("PASS card fx speed: " + name);
    }

    internal static void Run(string root)
    {
        List();
        Owner();
        Timer();
        LongBlocks(root);
        Pins(root);
    }

    private static void List()
    {
        Check(CardFxSpeedRules.DefaultOn, "on by default");
        Check(CardFxSpeedRules.SlowCards.Count > 0 && CardFxSpeedRules.SlowCards.Count <= 12, "a short list");
        Check(CardFxSpeedRules.Factor("MEND_300") > 1f, "Tame Pet (named by the user) is listed");
        Check(CardFxSpeedRules.Factor("EDR_851p") == 2f, "Blessing of the Wisp's grouped volley runs at 2x");
        Check(CardFxSpeedRules.SlowCards.Values.All(f => f > 1f && f <= 4f), "every listed speed is above 1 and at most 4x");
        Check(CardFxSpeedRules.Factor("CS2_029") == 1f && CardFxSpeedRules.Factor(null) == 1f && CardFxSpeedRules.Factor("") == 1f,
            "an unlisted card keeps normal speed");
        Check(CardFxSpeedRules.Describe().Contains("MEND_300x2"), "the startup line names the list");
        Check(CardFxSpeedRules.MaxFastSeconds > 0 && CardFxSpeedRules.MaxFastSeconds <= 10, "a fast block is bounded in real time");
    }

    private static void Owner()
    {
        var speed = new CardFxSpeed();
        Check(speed.Step(true, null, 1f, false, 1f, 0) == null && !speed.Owned, "no listed block: nothing written");
        Check(speed.Step(true, "7:MEND_300", 2f, false, 1f, 0) == 2f && speed.Owned, "a listed block takes the scale at its speed");
        Check(speed.Step(true, "7:MEND_300", 2f, false, 2f, .1) == null, "held: nothing more to write");
        Check(speed.Step(true, null, 1f, false, 2f, .2) == 1f && !speed.Owned, "the block ends: the scale is given back");
        Check(speed.Step(true, null, 1f, false, 1f, .3) == null, "given back once");

        // Hold (a card preview on screen, game over) and the option off give it back, and it resumes after a hold.
        speed.Step(true, "9:OG_100", 2f, false, 1f, 1);
        Check(speed.Step(true, "9:OG_100", 2f, true, 2f, 1.1) == 1f, "a card preview on screen: normal time");
        Check(speed.Step(true, "9:OG_100", 2f, false, 1f, 1.2) == 2f, "the preview closes: fast again");
        Check(speed.Step(false, "9:OG_100", 2f, false, 2f, 1.3) == 1f && !speed.Owned, "the option off: normal time at once");
        Check(speed.Step(false, "9:OG_100", 2f, false, 1f, 1.4) == null, "the option off: never takes the scale");

        // Never takes a scale that is not 1, never fights the client over it.
        var paused = new CardFxSpeed();
        Check(paused.Step(true, "3:MEND_300", 2f, false, 0f, 0) == null && !paused.Owned, "a paused client (scale 0) is left alone");
        Check(paused.Step(true, "3:MEND_300", 2f, false, .5f, 0) == null && !paused.Owned, "a slowed client is left alone");
        var other = new CardFxSpeed();
        other.Step(true, "4:MEND_300", 2f, false, 1f, 0);
        Check(other.Step(true, "4:MEND_300", 2f, false, 0f, .1) == null && !other.Owned, "the client changed the scale: let go without writing");
        Check(other.Restore() == null, "nothing to give back after letting go");

        // A block that runs too long is given back and never sped again; the next block is.
        var stuck = new CardFxSpeed();
        Check(stuck.Step(true, "5:MEND_300", 2f, false, 1f, 0) == 2f, "stuck block starts fast");
        Check(stuck.Step(true, null, 1f, false, 2f, 1) == 1f && stuck.Step(true, "5:MEND_300", 2f, false, 1f, 1.1) == 2f,
            "a frame without a task list gives the scale back; the same block resumes");
        double late = CardFxSpeedRules.MaxFastSeconds + .5;
        Check(stuck.Step(true, "5:MEND_300", 2f, false, 2f, late) == 1f && stuck.Expired("5:MEND_300"),
            "past MaxFastSeconds from its first frame: normal time");
        Check(stuck.Step(true, "5:MEND_300", 2f, false, 1f, late + 1) == null && !stuck.Owned, "an expired block is not sped again");
        Check(stuck.Step(true, "6:MEND_300", 2f, false, 1f, late + 2) == 2f, "the next block of the card is");
        Check(stuck.Restore() == 1f && stuck.Restore() == null, "Restore gives back what it found, once");
    }

    // remix 9.21: any card block that runs long plays faster, and is given back if it never ends.
    private static void LongBlocks(string root)
    {
        Check(CardFxSpeedRules.LongFactor(0) == 1f && CardFxSpeedRules.LongFactor(CardFxSpeedRules.LongBlockSeconds - .1) == 1f,
            "a short block keeps normal speed");
        Check(CardFxSpeedRules.LongFactor(CardFxSpeedRules.LongBlockSeconds + .1) == 2f && CardFxSpeedRules.LongFactor(CardFxSpeedRules.LongerBlockSeconds + .1) == 3f,
            "past 3 s twice as fast, past 8 s three times");
        var timer = new CardFxTimer();
        timer.Observe("1:EX1_384", "CARD_FX_TIME card=EX1_384", 10);
        Check(Math.Abs(timer.Elapsed("1:EX1_384", 14) - 4) < 1e-9 && timer.Elapsed("2:CS2_029", 14) == 0, "the timer says how long its block has run");
        var speed = new CardFxSpeed();
        Check(speed.Step(true, "1:EX1_384", 2f, false, 1f, 13, CardFxSpeedRules.LongMaxSeconds) == 2f, "a long block takes the scale");
        Check(speed.Step(true, "1:EX1_384", 3f, false, 2f, 19, CardFxSpeedRules.LongMaxSeconds) == 3f, "and speeds up more later");
        Check(speed.Step(true, "1:EX1_384", 3f, true, 3f, 20, CardFxSpeedRules.LongMaxSeconds) == 1f, "a choice or preview on screen: normal time");
        Check(speed.Step(true, "1:EX1_384", 3f, false, 1f, 13 + CardFxSpeedRules.LongMaxSeconds + 1, CardFxSpeedRules.LongMaxSeconds) == null
            && speed.Expired("1:EX1_384"), "a long block past LongMaxSeconds is left at normal time");
        string source = File.ReadAllText(Path.Combine(root, "plugin", "NativeCardFxSpeed.cs"));
        Check(source.Contains("CardFxSpeedRules.LongFactor(timer.Elapsed(top, now))") && source.Contains("ChoiceCardMgr.Get()?.IsShown() == true"),
            "the plugin speeds any long block and holds while a choice is on screen");
    }

    private static void Timer()
    {
        var timer = new CardFxTimer();
        Check(timer.Observe("1:MEND_300", "CARD_FX_TIME card=MEND_300", 0) == null, "a block starts: no line");
        Check(timer.Observe("1:MEND_300", "CARD_FX_TIME card=MEND_300", 1) == null, "the same block goes on");
        Check(timer.Observe(null, null, 1.1) == null, "a gap shorter than BlockGapSeconds keeps the block");
        Check(timer.Observe("1:MEND_300", null, 2.5) == null, "and the block goes on after it");
        string line = timer.Observe(null, null, 3);
        Check(line == "CARD_FX_TIME card=MEND_300 ms=2500", "a block of 2 s or more is logged with its real time: " + line);
        Check(timer.Observe("2:CS2_029", "CARD_FX_TIME card=CS2_029", 4) == null && timer.Observe("3:CS2_029", "x", 4.5) == null,
            "a short block is not logged");
    }

    private static void Pins(string root)
    {
        string fx = File.ReadAllText(Path.Combine(root, "plugin", "NativeCardFxSpeed.cs"));
        foreach (string pin in new[] {
            "config.Bind(\"Remix\", \"FastCardEffects\", CardFxSpeedRules.DefaultOn,", "write = speed.Restore();",
            "ClientBridge.OwnsLiveMatch ? GameState.Get() : null", "IsShowingBigCard() == true", "front.IsGameOver()",
            "speed.Step(On, listed, factor, hold, Time.timeScale, now, max)", "Time.timeScale = scale.Value;", "\"CARD_FX_TIME card=\"",
            "PegasusGame.HistoryBlock.Type.PLAY", "PegasusGame.HistoryBlock.Type.POWER", "PegasusGame.HistoryBlock.Type.TRIGGER" })
            Check(fx.Contains(pin), "client side: " + pin);
        Check(!fx.Contains("Time.timeScale = CardFxSpeedRules") && fx.Split("Time.timeScale =").Length == 2,
            "the time scale is written in one place, from the owner's answer");
        string boot = File.ReadAllText(Path.Combine(root, "plugin", "OfflineProbe.cs"));
        Check(boot.Contains("NativeCardFxSpeed.Initialize(Logger, Config);") && boot.Contains("NativeCardFxSpeed.Tick();"), "installed and ticked every frame");
        Check(boot.Contains("private void OnApplicationQuit() { NativeCardFxSpeed.Restore();")
            && boot.Contains("private void OnDestroy() { NativeCardFxSpeed.Restore();"), "the scale is given back when the plugin closes");
        string bindings = File.ReadAllText(Path.Combine(root, "plugin", "client-bindings.txt"));
        foreach (string row in new[] { "UnityEngine.Time\tset_timeScale\tSystem.Void(System.Single)", "PowerTaskList\tGetOrigin\tPowerTaskList()",
            "PowerTaskList\tGetParent\tPowerTaskList()", "PowerTaskList\tGetSubSpellOrigin\tPowerTaskList()" })
            Check(bindings.Contains(row), "startup binding row: " + row.Replace('\t', ' '));
        string match = File.ReadAllText(Path.Combine(root, "plugin", "NativeMatch.cs"));
        foreach (string pin in new[] { "if (RunBossPaced) RunBossPacing.Apply(npcPresentation);", "if (RunBossPaced) RunBossPacing.Apply(npcRunner);",
            "npcPresentation?.HoverDecided(npcRunner.PendingAction.Source,", "private bool RunBossPaced => BossDeck && Encounter != null;" })
            Check(match.Contains(pin), "run boss pacing: " + pin);
    }
}
