// Remix 8.5: the run shop on the Dungeon Run screen (plugin/RunShopScreen.cs texts, the shop's hooks into the run screen, and
// a shop card's packed affixes on the card). Client-free.
internal static class RunShopScreenTests
{
    private static void Check(bool ok, string name)
    {
        if (!ok) throw new Exception("run shop screen: " + name);
        Console.WriteLine("PASS run shop screen: " + name);
    }

    internal static void Run(string root)
    {
        Check(RunShopScreen.Tabs.SequenceEqual(new[] { "Cards", "Affixes", "Remove", "Relics", "Craft", "Disenchant", "Duplicate" }),
            "the tabs, in the engine's order (RunShopTab), the lab's last");
        Check(RunShopScreen.TabLabel("Cards", "esES") == "Cartas" && RunShopScreen.TabLabel("Remove", "esMX") == "Quitar carta"
            && RunShopScreen.TabLabel("Relics", "enUS") == "Relics", "tab labels in Spanish and English");
        Check(RunShopScreen.Gold(1234, "esES") == "1,234 de oro" && RunShopScreen.Gold(7, "enUS") == "7 gold", "gold amounts");
        // Remix 13/12: the page arrows replaced "More (1/2)"; their count is RunPageArrows.Count (RunScreenLayoutTests).
        Check(RunPageArrows.Count(0, 2) == "1/2", "the page count counts pages from 1");
        Check(RunShopScreen.Header("Cards", 35, "esES") == "Tienda · 35 de oro · Elegí una carta para AGREGAR", "the header names the run's gold first");
        Check(RunShopScreen.Header("Affixes", 35, "esES", "Robo de vida", 7) == "Tienda · 35 de oro · Afijo Robo de vida (7): elegí la carta, +1 copia",
            "the affixes header names the affix on screen and its price");
        Check(RunShopScreen.ConfirmText("Remove", "Wisp", null, 6, 20, "esES") == "¿Sacar Wisp de tu mazo por 6 de oro?\nTe quedan 14 de oro.",
            "a removal asks with what is left");
        Check(RunShopScreen.ConfirmText("Affixes", "Wisp", "Provocar", 5, 5, "enUS") == "Give Provocar to Wisp (+1 copy) for 5 gold?\n0 gold left.",
            "an affix asks which card it goes to");
        Check(RunShopScreen.LeaveLabel("esES") == "Salir de la tienda", "Skip leaves the shop");
        // remix 8.6: the lab's tabs, in the run's gold (12/12: the run has no dust).
        Check(RunShopScreen.TabLabel("Craft", "esES") == "Fabricar" && RunShopScreen.TabLabel("Disenchant", "esMX") == "Desencantar"
            && RunShopScreen.TabLabel("Duplicate", "enUS") == "Duplicate" && RunShopScreen.IsLab("Craft") && !RunShopScreen.IsLab("Cards"), "the lab's tab labels");
        Check(RunShopScreen.Amount(3, "gold", "enUS") == "3 gold" && RunShopScreen.Amount(3, "gold", "esES") == "3 de oro", "gold amounts");
        Check(RunShopScreen.Header("Craft", 45, "esES") == "Laboratorio · 45 de oro · Elegí una carta para FABRICAR"
            && RunShopScreen.Header("Disenchant", 0, "enUS") == "Lab · 0 gold · Choose a card to DISENCHANT (it pays gold)",
            "the lab's header names the run's gold");
        Check(RunShopScreen.Price(5, "esES", "gold", earn: true) == "+5 de oro" && RunShopScreen.Price(10, "esES", "gold") == "10 de oro"
            && RunShopScreen.Price(6, "esES") == "6 de oro", "a disenchant's ribbon shows the gold it pays");
        Check(RunShopScreen.ConfirmText("Disenchant", "Wisp", null, 2, 10, "esES") == "¿Desencantar Wisp? Sale de tu mazo y te da 2 de oro.\nVas a tener 12 de oro."
            && RunShopScreen.ConfirmText("Duplicate", "Wisp", null, 15, 20, "enUS") == "Duplicate Wisp with its upgrades for 15 gold?\n5 gold left."
            && RunShopScreen.ConfirmText("Craft", "Wisp", null, 5, 5, "esES") == "¿Fabricar Wisp por 5 de oro?\nTe quedan 0 de oro.", "the lab asks in gold");
        Check(RunShopScreen.BuyLabel("esES", "Craft") == "Fabricar" && RunShopScreen.BuyLabel("esES") == "Comprar"
            && RunShopScreen.ConfirmHeader("esES", lab: true) == "Laboratorio de la run" && RunShopScreen.LeaveLabel("esES", labOnly: true) == "Salir del laboratorio"
            && RunShopScreen.GroupLabel(true, "esES") == "Laboratorio" && RunShopScreen.GroupLabel(false, "enUS") == "Shop",
            "the lab's buttons and popup");
        Check(RunShopScreen.ShortText(40, 30, "esES") == "Cuesta 40 de oro y tenés 30 de oro. Ganás oro con cada pelea.", "not enough gold says so, the lab's too");
        Check(RunRemixScreen.OwnsChoice("Shop") && RunRemixScreen.ArchetypeKind(RunRemixScreen.PriceKey) == "price"
            && RunRemixScreen.ArchetypeKind("kw:190") == "kw", "a purchase is the plugin's own choice; the price ribbon is its own kind");

        // A shop card carries its affixes packed in one slot: all of them show on the card.
        var packed = RunAffixDisplay.Build(null, new[] { new KeyValuePair<string, string>("C", "taunt|lifesteal") });
        Check(packed.Ambiguous.Count == 0 && packed.Entries.Single().AddKeywords.SequenceEqual(new[] { 190, 685 }), "a packed shop card shows every affix it carries");
        var held = RunAffixDisplay.Build(new Dictionary<string, List<string>> { { "C", new List<string> { "taunt" } } },
            new[] { new KeyValuePair<string, string>("C", "taunt|lifesteal") });
        Check(held.Entries.Single().AddKeywords.SequenceEqual(new[] { 190, 685 }), "an affix the card holds shows once");
        var two = RunAffixDisplay.Build(null, new[] { new KeyValuePair<string, string>("C", "taunt|lifesteal"), new KeyValuePair<string, string>("C", "rush") });
        Check(two.Ambiguous.SequenceEqual(new[] { "C" }), "two different offers on one id still show only what it holds");

        // Wiring pins: the shop is installed, a purchase asks first, and the gold shown is the run's.
        string Source(string file) => File.ReadAllText(Path.Combine(root, "plugin", file));
        Check(Source("OfflineProbe.cs").Contains("NativeRunShop.Install(harmony, Logger);"), "the shop's hooks are installed");
        Check(Source("NativeRunRemixUI.cs").Contains("NativeRunShop.AskToBuy(display, data.index"), "a shop click asks before it buys");
        string shop = Source("NativeRunShop.cs");
        Check(shop.Contains("engine.Balance(run") && !shop.Contains("Profile.Gold") && !shop.Contains(".Gold ="), "the shop shows the run's gold, never the profile's");
        Check(Source("NativeRunModes.cs").Contains("NativeRunShop.Actions = new NativeRunShop.ShopActions"), "the run modes wire the shop's tabs and pages");
        // Remix 13/12: every screen that had "More" has the page arrows of the one helper, wired to the run's page turn.
        Check(Source("NativeRunModes.cs").Contains("engine.ShopTurnPage(run, step)") && Source("NativeRunPageArrows.cs").Contains("NativeRunShop.Actions?.Turn?.Invoke(step)")
            && Source("NativeRunShopScreen.cs").Contains("NativeRunPageArrows.ShowVisit(engine, run)") && Source("NativeRunEventScreen.cs").Contains("NativeRunPageArrows.ShowVisit(engine, run)")
            && Source("NativeRunClassicShop.cs").Contains("NativeRunPageArrows.ShowClassic(") && Source("NativeRunClassicShop.cs").Contains("NativeRunPageArrows.Fill(spec")
            && Source("NativeRunClassicLab.cs").Contains("NativeRunPageArrows.Fill(spec") && Source("NativeRunScreenFrame.cs").Contains("RunPageArrows.Split(actions[1]"),
            "the shop, the lab, the places and the events (8.14 and v2) page with the shared arrows");
        Check(!Directory.GetFiles(Path.Combine(root, "plugin"), "*.cs").Any(f => { string s = File.ReadAllText(f); return s.Contains("SoloStoneRunShopMore") || s.Contains("Kit.Button(\"More\"") || s.Contains("ShopNextPage"); }),
            "no \"More\" button is left");
        Check(shop.Contains("RunShopTab.Disenchant") && shop.Contains("RunShopScreen.Header(tab.ToString(), engine.Balance(run), Locale") && !shop.Contains("RunCurrency.Dust")
            && Source("NativeRunOfferButtons.cs").Contains("NativeRunShop.LeaveLabel()"),
            "a disenchant dissipates its card, the lab shows the run's gold (12/12: no dust), and Skip says which store it leaves");
    }
}
