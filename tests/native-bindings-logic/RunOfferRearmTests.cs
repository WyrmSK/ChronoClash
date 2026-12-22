// remix 8.34: a visit's offer takes another purchase after one (plugin/RunOfferRearm.cs, NativeRunRemixUI.ReArm). Client-free.
internal static class RunOfferRearmTests
{
    private static void Check(bool ok, string name)
    {
        if (!ok) throw new Exception("run offer re-arm: " + name);
        Console.WriteLine("PASS run offer re-arm: " + name);
    }

    private static RunOfferRearm.Slot Armed(int number) => new RunOfferRearm.Slot {
        Number = number, Offered = true, HasCard = true, CardShown = true, Active = true, ColliderOn = true, ButtonOn = true };

    // The slots as the purchase leaves them: the client's DisableInteraction on every one (NativeRunRemixUI.Choose).
    private static RunOfferRearm.Slot Chosen(int number) => new RunOfferRearm.Slot {
        Number = number, Offered = true, HasCard = true, CardShown = true, Active = true, ColliderOn = false, ButtonOn = false };

    internal static void Run(string root)
    {
        var armed = new[] { Armed(1), Armed(2), Armed(3) };
        Check(RunOfferRearm.Next(armed, false, 0.1f, 0f) == RunOfferRearm.Step.Act && RunOfferRearm.Fixes(armed, false).Count == 0
            && RunOfferRearm.Clickable(armed, false) == 3, "an offer the client armed itself is left alone: three cards take a click");

        // The page again after a purchase (the user's case: Duplicate, the same three cards, option 3 bought).
        var afterBuy = new[] { Armed(1), Armed(2), Chosen(3) };
        Check(RunOfferRearm.Clickable(afterBuy, false) == 2 && RunOfferRearm.Clickable(afterBuy, true) == 0,
            "the bought slot left without its clicks, or the client's blocker left up, stops the next purchase");
        var fixes = RunOfferRearm.Fixes(afterBuy, true);
        Check(fixes.SequenceEqual(new[] { "option 3 clickable again (its card and its button)", "the client's click blocker taken down" }),
            "the re-arm gives the bought slot its clicks back and takes the blocker down");

        // It waits for the client: the cards coming in, then its own blocker, each with a cap.
        var loading = new[] { Armed(1), new RunOfferRearm.Slot { Number = 2, Offered = true }, Armed(3) };
        Check(RunOfferRearm.Next(loading, true, 1f, -1f) == RunOfferRearm.Step.WaitForCards
            && RunOfferRearm.Next(loading, true, RunOfferRearm.CardsCap, -1f) == RunOfferRearm.Step.Act,
            "it waits for the cards to come in, up to its cap");
        Check(RunOfferRearm.Next(armed, true, 1f, 0.2f) == RunOfferRearm.Step.WaitForBlocker
            && RunOfferRearm.Next(armed, true, 2f, RunOfferRearm.BlockerGrace) == RunOfferRearm.Step.Act
            && RunOfferRearm.Next(armed, false, 1f, 0.2f) == RunOfferRearm.Step.Act,
            "with the cards in it gives the client's intro its time to drop the blocker, then acts");
        Check(RunOfferRearm.Fixes(loading, false).Count == 0, "a slot whose card has not come in is not touched");

        // A short offer (two options) leaves the third slot as the client has it.
        var shortOffer = new[] { Chosen(1), Armed(2), new RunOfferRearm.Slot { Number = 3, Offered = false, HasCard = true } };
        Check(RunOfferRearm.Fixes(shortOffer, false).SequenceEqual(new[] { "option 1 clickable again (its card and its button)" })
            && RunOfferRearm.Next(shortOffer, false, 0.1f, 0f) == RunOfferRearm.Step.Act, "an empty slot of a short offer is not armed");
        var hidden = new[] { new RunOfferRearm.Slot { Number = 1, Offered = true, HasCard = true, CardShown = true, Active = false, ColliderOn = true, ButtonOn = true } };
        Check(RunOfferRearm.Fixes(hidden, false).SequenceEqual(new[] { "option 1 shown" }), "a slot left hidden is shown again");

        // Wiring pins: every visit (shop, lab, places, events; 8.14 and v2) re-arms each time it shows its options.
        string ui = File.ReadAllText(Path.Combine(root, "plugin", "NativeRunRemixUI.cs"));
        Check(ui.Contains("StartReArm(__instance, __0?.Count ?? 0);") && ui.Contains("!NativeRunShop.IsOpen) return;")
            && ui.Contains("RunOfferRearm.Next(") && ui.Contains("RunOfferRearm.Fixes(") && ui.Contains("EnableOptionInteraction.Invoke(option, null)")
            && ui.Contains("m_selectedOptionClickBlocker.SetActive(false)") && ui.Contains("rearmWhy = why;"),
            "the run screen re-arms a visit's options after every showing, the page after a purchase included");
        Check(ui.Contains("RUN_REMIX_UI offer re-armed (") && ui.Contains("RUN_REMIX_UI a click on the offer did not reach it ("),
            "what the re-arm puts back, and a click that does not reach a card, are named in the log");
    }
}
