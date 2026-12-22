// remix lab UI: the run's lab screen as the user approved it ("la mesa del alquimista"): plugin/RunLabScreen.cs texts and
// the lab's hooks into the run screen (NativeRunLab). Client-free.
internal static class RunLabScreenTests
{
    private static void Check(bool ok, string name)
    {
        if (!ok) throw new Exception("run lab screen: " + name);
        Console.WriteLine("PASS run lab screen: " + name);
    }

    internal static void Run(string root)
    {
        Check(RunLabScreen.Rarities.SequenceEqual(new[] { "COMMON", "RARE", "EPIC", "LEGENDARY" }), "the rarity row's order");
        Check(RunLabScreen.RarityName("EPIC", "esES") == "Épica" && RunLabScreen.RarityName("LEGENDARY", "enUS") == "Legendary"
            && RunLabScreen.RarityName("FREE", "esMX") == "Común", "rarity names; an unknown rarity reads as common");
        Check(RunLabScreen.RarityLabel("EPIC", 20, 25, "esES") == "Épica · 20" && RunLabScreen.RarityLabel("LEGENDARY", 40, 25, "esES") == "Legendaria · faltan 15"
            && RunLabScreen.RarityLabel("RARE", 10, 10, "enUS") == "Rare · 10" && RunLabScreen.RarityLabel("LEGENDARY", 40, 0, "enUS") == "Legendary · 40 short",
            "a rarity button says its price, or what is missing");
        Check(RunLabScreen.TabLabel("Craft", 1, null, "esES") == "Fabricar (1)" && RunLabScreen.TabLabel("Duplicate", -1, null, "esES") == "Duplicar"
            && RunLabScreen.TabLabel("Craft", 0, "done", "esES") == "Fabricar: hecho" && RunLabScreen.TabLabel("Disenchant", 1, "minimum", "esES") == "Desencantar: mazo mínimo"
            && RunLabScreen.TabLabel("Duplicate", -1, "empty", "enUS") == "Duplicate: no cards", "a marker says what is left or why it is closed");
        Check(RunLabScreen.Title("esES") == "Laboratorio" && RunLabScreen.Title("enUS") == "Lab", "the header is the screen's title");
        // remix 8.43: the approved mock-up's words on the 8.14 lab.
        Check(RunLabScreen.ClassicTabLabel("Craft", -1, null, "enUS") == "Craft" && RunLabScreen.ClassicTabLabel("Disenchant", 1, null, "enUS") == "Disenchant (1)"
            && RunLabScreen.ClassicTabLabel("Duplicate", -1, null, "enUS") == "Duplicate" && RunLabScreen.ClassicTabLabel("Disenchant", 0, "done", "enUS") == "Disenchant (0)"
            && RunLabScreen.ClassicTabLabel("Disenchant", 1, "minimum", "esES") == "Desencantar" && RunLabScreen.ClassicTabLabel("Duplicate", -1, "empty", "enUS") == "Duplicate",
            "the markers as the mock-up: Craft, Disenchant (1), Duplicate; (0) once done, the name alone when closed for another reason");
        Check(RunLabScreen.Header("Craft", "enUS") == "Lab \u2014 Choose a rarity to craft" && RunLabScreen.Header("Disenchant", "enUS") == "Lab \u2014 Choose a card to disenchant"
            && RunLabScreen.Header("Duplicate", "esES") == "Laboratorio \u2014 Elegí una carta para duplicar" && RunLabScreen.Subtitle("Craft", "esES") == "Elegí una rareza para fabricar",
            "the header: the title, a long dash, what the tab asks");
        Check(RunLabScreen.Hint("Craft", 25, "EPIC", 20, "esES") == "Elegí 1 carta épica: 20 de oro."
            && RunLabScreen.Hint("Craft", 25, "LEGENDARY", 40, "esES") == "Elegí 1 carta legendaria: 40 de oro (faltan 15)."
            && RunLabScreen.Hint("Craft", 2, "COMMON", 5, "enUS") == "Choose 1 common card: 5 gold (3 short)."
            && RunLabScreen.Hint("Craft", 5, null, 0, "esES") == "Elegí 1 de 3 cartas."
            && RunLabScreen.Hint("Disenchant", 0, null, 0, "esES") == "Elegí una carta de tu mazo para desencantar: te da oro."
            && RunLabScreen.Hint("Disenchant", 0, null, 0, "enUS") == "Choose a card of your deck to disenchant: it pays gold."
            && RunLabScreen.Hint("Duplicate", 12, null, 0, "enUS") == "Choose a card to duplicate: the copy keeps its upgrades.",
            "the hint says what the tab asks, with the craft page's rarity and price");

        // Wiring pins: the lab's look rides on the store's buttons and header; its behaviour stays the store's.
        string Source(string file) => File.ReadAllText(Path.Combine(root, "plugin", file));
        string shop = Source("NativeRunShop.cs"), lab = Source("NativeRunLab.cs");
        Check(Source("NativeRunShopScreen.cs").Contains("NativeRunLab.Lay(") && lab.Contains("RunLabScreen.Hint(") && lab.Contains("NativeRunVisitScreens.Reroll(")
            && lab.Contains("L.Rarity(i, rarities.Count)") && lab.Contains("L.BigCard(i, count)") && lab.Contains("Kit.DeckPanel(true)")
            && lab.Contains("L.DisenchantCard") && lab.Contains("L.DuplicateCopy") && !lab.Contains("NativeRunOfferButtons.Place("),
            "the lab is the mock-up: markers, rarities, three big cards, the deck list; nothing stacked above Back");
        Check(Source("OfflineProbe.cs").Contains("NativeRunLab.Install(Logger);")
            && shop.Contains("NativeRunLab.HideAll();") && shop.Contains("NativeRunLab.Header(engine, run)"), "the lab's look is installed on the store's screen");
        Check(Source("NativeRunModes.cs").Contains("NativeRunLab.Actions = new NativeRunLab.LabActions")
            && Source("LocalProfileLab.cs").Contains("engine.ShopShow(state, RunShopTab.Craft, page)"), "a rarity button shows a craft page; nothing is bought");
        Check(!lab.Contains("engine.Buy(") && !lab.Contains("BuyRunShopItem") && lab.Contains("int gold = engine.Balance(run);") && !lab.Contains("RunCurrency.Dust")
            && !lab.Contains("Profile.Gold"), "the lab's look buys nothing and shows the run's gold (12/12: no dust)");
        string classic = Source("NativeRunClassicLab.cs"), counter = Source("NativeCurrencyCounter.cs"), frame = Source("NativeRunShopScreen.cs");
        Check(!classic.Contains("\"RunDust\"") && !Source("NativeRunClassicShop.cs").Contains("\"RunDust\"") && !frame.Contains("Kit.Counter(\"Dust\"")
            && frame.Contains("Kit.Counter(\"Gold\", engine.Balance(run)") && !counter.Contains("RunCurrency.Dust"),
            "no screen shows a dust counter: the 8.14 lab and shop plates, the v2 frame and the run map show the gold only");
        // remix 8.43: the approved mock-up on the 8.14 lab, and the deck rows that pick a card on every 8.14 visit.
        string pick = Source("NativeRunDeckPick.cs"), frameClassic = Source("NativeRunScreenFrame.cs");
        Check(classic.Contains("RunLabScreen.ClassicTabLabel(") && classic.Contains("RunLabScreen.RarityName(rarity, Locale), RunScreenLayout.RarityWidth")
            && !classic.Contains("\"LabHint\"") && !classic.Contains("LeaveOverBack") && classic.Contains("NativeRunScreenFrame.Reroll(engine, run, back, Locale)") && classic.Contains("PlaceGem(display, button, rarity)") && classic.Contains("NativeRunVisitKit.CopyGem(actor, rarity")
            && classic.Contains("PutAwayKillCounter(display);") && classic.Contains("BringBackKillCounter();")
            && lab.Contains("RunLabScreen.Header(shop.Tab.ToString(), Locale)") && frameClassic.Contains("RunScreenLayout.Actions(span, actionsY")
            && frameClassic.Contains("engine.VisitRerolls(run)"),
            "the 8.14 lab: the mock-up's markers and rarities (gem and name), what the tab asks on the header line, Reroll, the arrows and Leave in one row");
        Check(pick.Contains("RunShopTabs.PicksDeckCard(shop.Tab, shop.Event)") && pick.Contains("NativeRunVisitKit.DeckRowsOn(display,")
            && pick.Contains("NativeRunVisitSlots.Choose(display, here);") && pick.Contains("NativeRunShop.Actions?.ShowPage?.Invoke(tab, page)")
            && Source("NativeRunClassicShop.cs").Contains("NativeRunDeckPick.Show(") && Source("NativeRunClassicShop.cs").Contains("NativeRunDeckPick.Reset();"),
            "a deck row picks its card on every 8.14 tab that picks a deck copy, turning the page when it is on another one");
    }
}
