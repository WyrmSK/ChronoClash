// Remix 8.7: a random event's texts on the Dungeon Run screen (plugin/RunEventScreen.cs) and its hooks into the run's store
// (NativeRunShop). Client-free.
internal static class RunEventScreenTests
{
    private static void Check(bool ok, string name)
    {
        if (!ok) throw new Exception("run event screen: " + name);
        Console.WriteLine("PASS run event screen: " + name);
    }

    internal static void Run(string root)
    {
        foreach (string id in new[] { "innkeeper", "boss", "devil", "gambler", "alchemist", "smith", "thief", "mirror", "fountain" })
            Check(RunEventScreen.Title(id, "esES") != id && RunEventScreen.Title(id, "enUS") != id && RunEventScreen.Line(id, "esES").Length > 0
                && RunEventScreen.Line(id, "enUS").Length > 0, id + ": a title and a line in Spanish and English");
        Check(RunEventScreen.Title("boss", "esES", "Hoja Fantasma") == "Hoja Fantasma" && RunEventScreen.Title("boss", "enUS") == "A beaten boss",
            "the boss event names the boss");
        Check(RunEventScreen.Quote("innkeeper", "esES") == "«¡Invita la casa! ¿Qué te sirvo?»" && RunEventScreen.Quote("nobody", "esES") == ""
            && RunEventScreen.Ask("innkeeper", "esES") == "Elegí una opción.", "the lines under the cards: the character's line, then what to do");
        Check(RunEventScreen.Ask("thief", "esES", "Wisp") == "Se llevó Wisp: recuperala o aceptá lo suyo.", "the thief's line names the stolen card");
        Check(RunEventScreen.ShortLabel("Apostar 10 de oro", 4, "esES") == "Apostar 10 de oro · faltan 4" && RunEventScreen.ShortLabel("Bet 10 gold", 4, "enUS") == "Bet 10 gold · 4 short"
            && RunEventScreen.CostsSomething(-3, 0, 0) && RunEventScreen.CostsSomething(0, 10, 6) && !RunEventScreen.CostsSomething(5, 10, 10),
            "a ribbon is red when the choice costs max Health or the gold does not cover it");
        Check(RunEventScreen.ChoiceLabel("health", 5, 0, null, null, false, "esES") == "+5 vida máx."
            && RunEventScreen.ChoiceLabel("cleanse", -3, 0, null, null, false, "enUS") == "-3 max Health", "a max Health ribbon has its sign");
        Check(RunEventScreen.ChoiceLabel("relic", -8, 0, null, null, false, "esES") == "-8 vida máx."
            && RunEventScreen.ChoiceLabel("relic", 0, 0, null, "Maldición", true, "esES") == "+ carta maldita"
            && RunEventScreen.ChoiceLabel("relic", 0, 0, null, null, false, "enUS") == "Relic", "the devil's two prices, and a plain relic");
        Check(RunEventScreen.ChoiceLabel("gamble", 0, 10, null, null, false, "esES") == "Apostar 10 de oro"
            && RunEventScreen.ChoiceLabel("ransom", 0, 10, null, null, false, "enUS") == "Get it back: 10 gold", "gold choices say how much");
        Check(RunEventScreen.ChoiceLabel("affix", 0, 0, "Provocar", null, false, "esES") == "+ Provocar"
            && RunEventScreen.ChoiceLabel("upgrade", 0, 0, "Provocar", "Escudo divino", false, "esES") == "Provocar → Escudo divino"
            && RunEventScreen.ChoiceLabel("transform", 0, 0, null, "Wisp", false, "esES") == "→ Wisp", "affix and card choices name them");
        Check(RunEventScreen.ConfirmText("Wisp", "+ Provocar", "esES") == "Wisp: + Provocar. ¿Aceptás?" && RunEventScreen.AcceptLabel("enUS") == "Accept",
            "a choice asks first");
        Check(RunEventScreen.LeaveLabel("thief", "esES") == "Dejarlo ir" && RunEventScreen.LeaveLabel("fountain", "esES") == "Seguir el camino"
            && RunEventScreen.LeaveLabel("innkeeper", "enUS") == "Move on", "the way out is «Seguir el camino»");
        Check(RunEventScreen.GambleResult("double", 10, null, "esES") == "¡Doble! Ganaste 20 de oro."
            && RunEventScreen.GambleResult("golden", 10, "Wisp", "enUS") == "Wisp is golden now!"
            && RunEventScreen.GambleResult("card", 10, "Wisp", "esES") == "¡Ganaste Wisp! Entra a tu mazo."
            && RunEventScreen.GambleResult("card", 10, "Wisp", "enUS") == "You win Wisp! It joins your deck."
            && RunEventScreen.GambleResult("nothing", 10, null, "esES") == "Nada esta vez. La casa gana.", "a bet's result");

        // Wiring pins: an event is the store's visit with its own header, ribbons, popup and voice line; it shows no tabs.
        string shop = File.ReadAllText(Path.Combine(root, "plugin", "NativeRunShop.cs"));
        string screen = File.ReadAllText(Path.Combine(root, "plugin", "NativeRunEventScreen.cs"));
        string visits = File.ReadAllText(Path.Combine(root, "plugin", "NativeRunShopScreen.cs"));
        Check(shop.Contains("NativeRunVisitScreens.Show(display, engine, run)") && visits.Contains("NativeRunEventScreen.Lay(") && !screen.Contains("RunEventScreen.Quote(")
            && screen.Contains("RunEventScreen.Ask(") && screen.Contains("Kit.Portrait(\"Event\"") && screen.Contains("L.Option(i, shown)")
            && screen.Contains("L.OptionCard(L.Option(i, shown))") && screen.Contains("L.ResultCard") && shop.Contains("NativeRunEventScreen.ShowResult(display, index, result, buy)") && shop.Contains("RunEventScreen.ShortLabel("),
            "an event is the mock-up: the character's portrait (no talk balloon since 8.17), one wide plate per choice with its card in small");
        Check(shop.Contains("RunEventScreen.Title(shop.Event") && shop.Contains("RunEventScreen.ChoiceLabel(") && shop.Contains("RunEventScreen.ConfirmText(")
            && shop.Contains("RunEventScreen.LeaveLabel("), "the store draws the event's texts");
        Check(shop.Contains("Voice(shown)") && shop.Contains("m_AnnouncerLinePath") && shop.Contains("LoadAndPlay"),
            "the character's voice line is loaded from the client at runtime, never shipped");
        Check(!screen.Contains("Marker(") && screen.Contains("RunEventScreen.LeaveLabel(shop.Event, Locale)"), "an event shows no tabs, only its way out");
        // 8.15: the shop came up black with no way out (a run resumed on a visit). The play mat is never tinted, every
        // visit checks its way out (the client's Back stays when ours cannot be clicked), and a visit just shown is laid
        // out once more after the client sets its screen up.
        string kit = File.ReadAllText(Path.Combine(root, "plugin", "NativeRunVisitKit.cs"));
        Check(!kit.Contains("Recolored(material.mainTexture") && kit.Contains("not tinted"), "the visit never tints the play mat");
        Check(visits.Contains("Kit.Guard(first, () =>") && screen.Contains("Kit.Guard(false, null, why =>") && kit.Contains("WayOutBlocked()") && kit.Contains("ShowBack()")
            && !kit.Substring(kit.IndexOf("private static void PutAwayClient")).Split(new[] { "internal static void DeckPanel" }, System.StringSplitOptions.None)[0].Contains("m_BackButton"),
            "every visit checks its way out; the client's Back goes only after that check");
        // The run's gold is the client's own counter (the bar's CurrencyFrame, switched by its widget's event as
        // CurrencyFrame.Bind does), made by one helper for the visits and the run map; never a plate of ours.
        string counter = File.ReadAllText(Path.Combine(root, "plugin", "NativeCurrencyCounter.cs"));
        string probe = File.ReadAllText(Path.Combine(root, "plugin", "NativeRunMapProbe.cs"));
        Check(kit.Contains("NativeCurrencyCounter.Make(false, root.transform") && !kit.Contains("Button(\"Counter\"") && !kit.Contains("VisitDustFrame")
            && counter.Contains("class NativeRunMapCounters") && counter.Contains("NativeCurrencyCounter.Make(false, display.transform") && probe.Contains("NativeRunMapCounters.Tick()")
            && counter.Contains("widget.TriggerEvent(type.ToString()") && counter.Contains("leaves the screen"),
            "the visits and the run map show the run's gold on the client's counter, through one helper");
        // 8.15: balloons came up turned over («carteles dados vuelta»): Back's rotation was copied onto the client's tooltip
        // panel. Every balloon, button and counter lies as the play mat's header does (Upright), and logs its facing.
        // 8.16: turned by it, the buttons drew as grey slabs seen edge-on; only the balloon goes through Upright.
        Check(kit.Contains("Upright(tip.gameObject, \"tip \" + key, true)") && !kit.Contains("Upright(button.gameObject") && !kit.Contains("Upright(frame")
            && !kit.Contains("tip.transform.rotation = display.m_BackButton.transform.rotation") && kit.Contains("in the camera's space") && kit.Contains("turned over or mirrored"),
            "the balloon lies as the client's header does and says how it faces; buttons keep Back's rotation");
        // 8.16: never unusable. A layout that fails its check (a piece off the stage or absurd, the way out covered, a card
        // off the screen) falls back to the client's offer screen with Skip and Reroll, to the visit's end.
        string slots = File.ReadAllText(Path.Combine(root, "plugin", "NativeRunVisitSlots.cs"));
        string buttons = File.ReadAllText(Path.Combine(root, "plugin", "NativeRunOfferButtons.cs"));
        Check(visits.Contains("if (FellBack) { Kit.Clear(); return; }") && visits.Contains("NativeRunVisitSlots.Restore(mat)") && visits.Contains("NativeRunOfferButtons.ShowNow()")
            && visits.Contains(", FallBack);") && visits.Contains("falls back to the client's offer screen (8.14)") && kit.Contains("fail?.Invoke(broken)")
            && slots.Contains("NativeRunVisitScreens.FallBack(\"slot ") && slots.Contains("!NativeRunVisitScreens.FellBack") && buttons.Contains("!NativeRunVisitScreens.FellBack")
            && screen.Contains("NativeRunVisitScreens.FellBack ||"),
            "a visit whose layout fails its check falls back to the client's offer screen, with Skip and Reroll");
        // 8.16 at 21:9: the stage is the run screen's inside, between the box's frame panels; placing starts from the natural
        // scale at the final depth and measures an actor by its own mesh.
        Check(kit.Contains("Interior(camera, out string panels)") && kit.Contains("TheBox_Frame") && kit.Contains("naturals.TryGetValue(piece.GetInstanceID()")
            && kit.Contains("actor.GetMeshRenderer()") && slots.Contains("NativeRunVisitKit.Measure(camera, card.gameObject)"),
            "the visit is laid out inside the frame panels, the same on every pass");
        // 8.17: the check fell back while the client's option cards were still coming in behind its own
        // SelectedOptionClickBlocker; the fallback took the clones out of the list the client's intro was walking, the
        // intro stopped with the blocker up and no card shown, and nothing could be clicked.
        Check(kit.Contains("internal static string ClientBusy()") && kit.Contains("mat.m_selectedOptionClickBlocker") && kit.Contains("m_subsceneTransitionComplete")
            && kit.Contains("RunVisitLayout.NextGuardStep(busy != null") && kit.Contains("laid out again before deciding"),
            "the way-out check waits while the client is busy and lays out again before deciding");
        Check(visits.Contains("display.StartCoroutine(FallingBack(display, visit))") && visits.Contains("Kit.ClientBusy()") && visits.Contains("NativeRunVisitSlots.ShowClientOptions(mat)")
            && visits.Contains("Unusable(display)") && visits.Contains("Kit.Unclickable(exit") && visits.Contains("Kit.StageColliders()") && visits.Contains("NativeRunOfferButtons.PressSkip()")
            && visits.Contains("the visit is left") && slots.Contains("m_selectedOptionClickBlocker") && slots.Contains("\"EnableInteraction\"")
            && kit.Contains("root.SetActive(false)"),
            "the fallback waits for the client, shows its cards, checks clicks reach Skip or Back and the cards, else leaves the visit");
        // 8.17: no talk balloon on a visit (the user wants every talk balloon gone).
        Check(!kit.Contains("CreateSpeechBubble") && !kit.Contains("internal static void Say(") && !visits.Contains("Kit.Say(") && !screen.Contains("Kit.Say("),
            "no talk balloon on a visit");
        // Every deck row a visit touched is put back, and the rows are logged.
        Check(kit.Contains("rowsTouched.Add(row)") && kit.Contains("foreach (DeckTrayDeckTileVisual row in rowsTouched)") && kit.Contains("deck rows (+ lit, - grey)"),
            "every deck row a visit lit or greyed is put back, and the log says which");
    }
}
