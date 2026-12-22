using System;
using System.IO;
using LayoutBox = RunScreenLayout.Box;

// remix 8.48: the map's VIEW PARTY found by its label (8.43 put away the party panel instead), the gold counter with the
// client's coin on (its template carried every currency's art turned off), and the alignment check every remix-made button,
// plate, counter and line now logs (RUN_ALIGN), with labels at their own size and one size per row.
internal static class Ui848Tests
{
    private static void Check(bool ok, string name)
    {
        if (!ok) throw new Exception("UI 8.48: " + name);
        Console.WriteLine("PASS UI 8.48: " + name);
    }

    internal static void Run(string root)
    {
        // Alignment: centred text inside its box and the box inside its parent is ok; off-centre, overflow and a box out of its
        // parent each say so.
        var plate = new LayoutBox(100, 100, 200, 60);
        var row = new LayoutBox(0, 80, 1000, 100);
        Check(RunAlignment.Problems(plate, new LayoutBox(150, 115, 100, 30), row).Count == 0, "centred words inside their plate, inside their row: no problem");
        Check(RunAlignment.Line("RUN_SHOP_UI", "tab 'Cards · 6'", plate, new LayoutBox(150, 115, 100, 30), row).EndsWith(" ok", StringComparison.Ordinal),
            "the RUN_ALIGN line ends ok for an aligned element");
        Check(RunAlignment.Problems(plate, new LayoutBox(110, 115, 100, 30), row).Exists(p => p.Contains("off-centre")), "words 40px left of the middle are off-centre");
        Check(RunAlignment.Problems(plate, new LayoutBox(90, 115, 220, 30), row).Exists(p => p.Contains("overflows")), "words wider than the plate overflow");
        Check(RunAlignment.Problems(plate, default, new LayoutBox(150, 0, 100, 300)).Exists(p => p.Contains("parent")), "a plate past its parent says so");
        Check(RunAlignment.Line("map", "gold", default, default, row).Contains("DRAWS NOTHING"), "an element that draws nothing says so");
        Check(RunAlignment.CentreShift(plate, new LayoutBox(110, 115, 100, 30)) == 40f && RunAlignment.CentreShift(plate, new LayoutBox(150, 115, 100, 30)) == 0f,
            "the words move by what they are off the middle, and not at all when centred");

        // Labels at their own size: a label shrunk to half asks for twice the width (and a little room), never past the most,
        // never narrower than it is; a row takes the widest any of its labels asks for.
        Check(RunAlignment.WidthForLabel(1.35f, 1f, 2.6f) == 1.35f, "a label at its own size keeps its plate");
        Check(Math.Abs(RunAlignment.WidthForLabel(1f, 0.5f, 2.6f) - 2f * RunAlignment.WidenMargin) < 1e-4f, "a label shrunk to half gets twice the width");
        Check(RunAlignment.WidthForLabel(1.35f, 0.2f, 2.6f) == 2.6f, "never wider than the most");
        Check(Math.Abs(RunAlignment.RowWidth(new[] { 1.35f, 1.35f }, new[] { 1f, 0.6f }, 2.6f) - 1.35f / 0.6f * RunAlignment.WidenMargin) < 1e-4f,
            "a row is as wide as its longest label asks (Cards · 6 beside Remove card · 14)");

        // The currency icon: gold shows the coin (GoldCoinFlat, material GoldCoin), never the dust jar or a runestone.
        Check(RunAlignment.IsCurrencyPart("GoldCoinFlat", "GoldCoin (Instance)", false), "the gold coin is gold's part");
        Check(!RunAlignment.IsCurrencyPart("DustJar", "DustJarIcon (Instance)", false) && !RunAlignment.IsCurrencyPart("Runestone", "Shop_VC1_Runestone_Icon (Instance)", false)
            && !RunAlignment.IsCurrencyPart("ArcaneOrb", "Shop_VC2_ArcaneOrb_Icon (Instance)", false), "the other currencies are not gold's");
        Check(RunAlignment.IsCurrencyPart("DustJar", "DustJarIcon (Instance)", true) && !RunAlignment.IsCurrencyPart("GoldCoinFlat", "GoldCoin (Instance)", true), "dust shows its jar");

        // VIEW PARTY by its label: the key, the English words in any case, the client's localized words.
        Check(RunAlignment.IsViewParty("GLUE_VIEW_TEAM", null) && RunAlignment.IsViewParty("VIEW PARTY", null) && RunAlignment.IsViewParty(" View Party ", "View Party")
            && RunAlignment.IsViewParty("Ver grupo", "Ver grupo"), "VIEW PARTY's label is found by its key or its words");
        Check(!RunAlignment.IsViewParty("Play", "View Party") && !RunAlignment.IsViewParty("", "View Party") && !RunAlignment.IsViewParty("Retire", null), "Play, Retire and empty text are not it");

        // The archetype plate with nothing leaned (remix 8.48): the card's own tag, its name alone at 0 deck cards, the count after.
        var dragonPlate = RunArchetypePlates.Plate(new[] { "dragon" }, tag => 0, null, null, "esES");
        Check(dragonPlate.HasValue && dragonPlate.Value.Value == "Dragón" && dragonPlate.Value.Key == "race:24", "an opening draft Dragon shows \"Dragón\", no \"(0)\"");
        Check(RunArchetypePlates.Plate(new[] { "dragon" }, tag => 3, null, null, "enUS")?.Value == "Dragon (3)", "with three deck Dragons: \"Dragon (3)\"");
        Check(RunArchetypePlates.Plate(new string[0], tag => 0, null, null, "esES") == null, "a vanilla spell (no real tag) shows nothing");
        Check(RunArchetypePlates.LeansLine(new string[0]).Contains("nowhere") && RunArchetypePlates.LeansLine(null).Contains("nowhere")
            && RunArchetypePlates.LeansLine(new[] { "starship", "key starship" }) == "deck leans to starship, key starship", "the leaning line says nowhere, never \"leans to \" and nothing");
        Check(RunArchetypePlates.PlateWait(true, false, false, null) == null && RunArchetypePlates.PlateWait(false, true, false, null) == RunArchetypePlates.Wait
            && RunArchetypePlates.PlateWait(false, false, true, null) != RunArchetypePlates.Wait && RunArchetypePlates.PlateWait(false, false, false, "x").Contains("x"),
            "an offer's plate is made once the template is there, waits while the stock one loads, and says why otherwise");
        string ui = Read("NativeRunRemixUI.cs");
        int archetypePath = ui.IndexOf("private static bool TryPlaceArchetype", StringComparison.Ordinal);
        int shopPath = ui.IndexOf("if (ShowRibbons(option, actor, labels))", archetypePath, StringComparison.Ordinal);
        string archetypeBranch = archetypePath < 0 || shopPath < 0 ? "" : ui.Substring(archetypePath, shopPath - archetypePath);
        Check(archetypeBranch.Contains("NativeRunArchetypePlates.Show(") && !archetypeBranch.Contains("PlainLine(")
            && archetypeBranch.Contains("RunArchetypePlates.PlateWait(") && ui.Contains("NativeRacePlate.LoadStock()"),
            "an archetype (pushed or the card's own) is a plate or nothing, never the plain line; the stock template loads before the first offer");
        Check(Read("NativeRacePlate.cs").Contains("internal static void LoadStock()"), "the stock template loader is there");
        Check(ui.Contains("OwnArchetypes(card, out List<string> own") && ui.Contains("RunArchetypePlates.LeansLine("), "the offer's plate falls back to the card's own archetype");

        // Source pins: what 8.43 got wrong stays fixed.
        string Read(string file) => File.ReadAllText(Path.Combine(root, "plugin", file));
        string counter = Read("NativeCurrencyCounter.cs");
        Check(!counter.Contains("\"m_teamPreviewVisualController\"") && counter.Contains("RunAlignment.IsViewParty") && counter.Contains("FindPartyButton"),
            "the map puts away the button found by its label, not the party panel (m_teamPreviewVisualController)");
        Check(counter.Contains("ShowCurrency(one.Icon"), "the counter's template turns its own currency's icon on");
        string frame = Read("NativeRunScreenFrame.cs");
        Check(frame.Contains("NativeButtonKit.FitRow(row.Value") && frame.Contains("pair = new[] { secondary, leave }") && frame.Contains("NativeButtonKit.FitRow(pair")
            && frame.Contains("NativeButtonKit.CentreLabel") && frame.Contains("RunAlignment.Line"), "the store frame fits each row to its labels, centres the words and logs RUN_ALIGN");
        Check(Read("NativeRunClassicShop.cs").Contains("spec.Gold = engine.Balance(run)") && Read("NativeRunClassicLab.cs").Contains("spec.Gold = gold"),
            "the shop's and the lab's gold are on the client's counter (with its coin), not a plate");
        Check(Read("NativeRunPriceTags.cs").Contains("CoinOf(t)"), "the price tags' log line says where each coin drew");
        Check(Read("NativeRunShop.cs").Contains("AuditPopupSoon(display)"), "the Buy/Remove popup's buttons are checked once it is up");
    }
}
