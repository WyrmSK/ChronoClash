// Remix 8.17: no boss or character talks in a run (plugin/RunQuoteRules.cs, plugin/NativeRunQuotes.cs). Client-free: the rules, and
// the hooks pinned in the source (native-bindings checks that the client still has the methods they patch).
internal static class RunQuoteRulesTests
{
    private static void Check(bool ok, string name)
    {
        if (!ok) throw new Exception("run quotes: " + name);
        Console.WriteLine("PASS run quotes: " + name);
    }

    internal static void Run(string root)
    {
        Check(RunQuoteRules.QuotesOff, "the switch is off: every boss and character line in a run is cut");
        Check(RunQuoteRules.Silences(true, true, false) && RunQuoteRules.Silences(true, false, true), "a run fight and the run screen are silent");
        Check(!RunQuoteRules.Silences(true, false, false), "outside a run (ladder, hub, Tavern Brawl) the lines stay");
        Check(!RunQuoteRules.Silences(false, true, true), "with the switch on nothing is cut");
        Check(RunQuoteRules.SilencesEmote(true, true, true), "the boss's emotes in a run fight are cut");
        Check(!RunQuoteRules.SilencesEmote(true, true, false), "the player's own emotes stay");
        Check(!RunQuoteRules.SilencesEmote(true, false, true) && !RunQuoteRules.SilencesEmote(false, true, true), "an opponent outside a run, or with the switch on, keeps its emotes");

        var once = new RunQuoteRules.Once();
        Check(!once.First(null) && !once.First(""), "no match, no log");
        Check(once.First("m1") && !once.First("m1"), "RUN_QUOTES_OFF once per match");
        Check(once.First("m2") && !once.First("m2"), "the next match logs again");

        // remix 8.19: a mission's own intro steps are skipped in a run fight (Nazra Wildaxe's portal cutscene held the start).
        Check(RunQuoteRules.SkipsIntro(true, true) && !RunQuoteRules.SkipsIntro(true, false) && !RunQuoteRules.SkipsIntro(false, true),
            "an intro is skipped in a run fight with the lines off, nowhere else");
        Check(RunQuoteRules.IntroSkips(new HashSet<string> { "DoCustomIntro" }).SequenceEqual(new[] { "DoCustomIntro" }),
            "a mission's own custom intro (KAR12_Portals) is skipped");
        Check(RunQuoteRules.IntroSkips(new HashSet<string> { "DoActionsAfterIntroBeforeMulligan", "DoAlternateMulliganIntro" })
                .SequenceEqual(new[] { "DoActionsAfterIntroBeforeMulligan", "DoAlternateMulliganIntro" }),
            "an after-intro step goes with the step that hid the cards it shows again (LOE15_Boss1): nothing stays hidden");
        Check(RunQuoteRules.IntroSkips(new HashSet<string> { "DoAlternateMulliganIntro" }).Length == 0,
            "a mission's alternate mulligan alone stays (dungeon missions skip the mulligan with it)");
        Check(RunQuoteRules.IntroSkips(new HashSet<string>()).Length == 0 && RunQuoteRules.IntroSkips(null).Length == 0, "a mission with no intro of its own keeps all");

        string hooks = File.ReadAllText(Path.Combine(root, "plugin", "NativeRunQuotes.cs"));
        foreach (string pin in new[] { "InstallIntros(harmony);", "RunQuoteRules.IntroSkips(declared)", "ClientChecks.NoteSelfAdapting(method);",
            "\"RUN_INTRO_SKIPPED match=\"", "\"RUN_INTRO skips in run fights: \"", "\" cut-in-fight=\"" })
            Check(hooks.Contains(pin), "intro hook: " + pin);
        foreach (string pin in new[] {
            "typeof(MissionEntity), \"PlaySoundAndWait\"", "typeof(VoPlaybackHandler), \"PlaySoundAndWait\"",
            "typeof(MissionEntity), \"PlayCharacterQuoteAndWait\"", "typeof(NotificationManager), \"CreateCharacterQuote\"",
            "typeof(NotificationManager), \"CreateBigCharacterQuoteWithText\"", "typeof(Card), \"PlayEmote\"",
            "typeof(AdventureDungeonCrawlBossGraveyard), \"LoadBossLostToEmote\"", "\"RUN_QUOTES_OFF match=\"",
            "finishCallback?.Invoke(0)" })
            Check(hooks.Contains(pin), "hooked: " + pin);
        Check(!hooks.Contains("\"CreateSpeechBubble\""), "the plugin's own speech bubble (the shop's merchant) is not touched here");
        string boot = File.ReadAllText(Path.Combine(root, "plugin", "OfflineProbe.cs"));
        Check(boot.Contains("NativeRunQuotes.Install(harmony, Logger);") && boot.Contains("NativePlayEffectSlots.Install(Logger);"), "installed at start");
        string evt = File.ReadAllText(Path.Combine(root, "plugin", "NativeRunEventScreen.cs"));
        string shop = File.ReadAllText(Path.Combine(root, "plugin", "NativeRunShop.cs"));
        // The event screen has no balloon at all since the 8.17 merge (a balloon there would have to follow the switch).
        Check((!evt.Contains("Kit.Say(\"Event\"") || evt.Contains("if (!RunQuoteRules.QuotesOff)")) && shop.Contains("!RunQuoteRules.QuotesOff) Voice(shown)"),
            "the event screen has no balloon (or one behind the switch) and the event character's voice follows the switch");
    }
}
