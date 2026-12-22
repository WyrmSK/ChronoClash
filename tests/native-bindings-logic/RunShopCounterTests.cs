// Remix 8.11: the run shop as the merchant's counter (plugin/RunShopCounter.cs: its texts and its layout against measured
// parents) and its hooks into the shop (NativeRunShop, NativeRunShopScreen). Client-free. The layout: RunScreenLayoutTests.
internal static class RunShopCounterTests
{
    private static void Check(bool ok, string name)
    {
        if (!ok) throw new Exception("run shop counter: " + name);
        Console.WriteLine("PASS run shop counter: " + name);
    }

    internal static void Run(string root)
    {
        Check(RunShopCounter.Title("esES") == "Tienda de la run" && RunShopCounter.Title("enUS") == "Run shop", "the title");
        Check(RunShopCounter.Subtitle("Cards", "esES") == "Gastá el oro de la run. Lo que sobra queda para la próxima tienda."
            && RunShopCounter.Subtitle("Affixes", "esES", "Robo de vida", 7) == "Afijo Robo de vida por 7 de oro: elegí la carta que lo recibe (+1 copia)."
            && RunShopCounter.Subtitle("Remove", "enUS") == "Choose a card to take out of your deck.", "the subtitle says what the tab asks");
        // Remix 8.54: on the 8.14 screens what the tab asks is beside the title, no tiny line over the client's "Bosses Defeated" plate.
        Check(RunShopCounter.Header("Run shop", "Cards", "enUS") == "Run shop" && RunShopCounter.Header("Run shop", "Remove", "enUS") == "Run shop \u2014 Choose a card to remove"
            && RunShopCounter.Header(RunShopCounter.Title("esES"), "Relics", "esES") == "Tienda de la run \u2014 Elegí una reliquia"
            && "Affixes Remove Relics Golden Innate Lighten CampRemove CampPower CampDiscount MarketCurse MarketBlood MarketPact Library Gamble Trade Stranger Blessing Transfer Purify".Split(' ')
                .All(t => new[] { "enUS", "esES" }.All(l => RunShopCounter.Header("Tienda de la run", t, l).Length <= 60)),
            "the header: the title, then what the tab asks, short");
        Check(RunShopCounter.Marker("Cards", 5, "esES") == "Cartas · 5" && RunShopCounter.Marker("Remove", -1, "enUS") == "Remove card · 0", "a marker counts what is left");
        Check(RunShopCounter.GoldCounter(37, "esES") == "37 de oro", "the gold counter");
        Check(RunShopCounter.RerollLabel(false, "esES") == "Volver a tirar · gratis" && RunShopCounter.RerollLabel(true, "esES") == "Volver a tirar · usado",
            "reroll is free once, then used");
        Check(RunShopCounter.ShortPrice(45, 37, "esES") == "45 de oro · faltan 8" && !RunShopCounter.CanPay(45, 37, false)
            && RunShopCounter.CanPay(45, 0, true) && RunShopCounter.CanPay(37, 37, false), "a price the run cannot pay says what is missing");
        Check(RunShopCounter.MerchantName("esES") == "El mercader" && RunShopCounter.MerchantLine(7, 2, "esES") == RunShopCounter.MerchantLine(7, 2, "esES")
            && RunShopCounter.MerchantLine(-5, 1, "enUS").Length > 0, "the merchant's line is the same for the same visit");

        // Wiring pins.
        string Source(string file) => File.ReadAllText(Path.Combine(root, "plugin", file));
        string shop = Source("NativeRunShop.cs"), screen = Source("NativeRunShopScreen.cs"), kit = Source("NativeRunVisitKit.cs");
        Check(shop.Contains("NativeRunVisitScreens.Show(display, engine, run)") && shop.Contains("NativeRunVisitKit.Clear();") && screen.Contains("RunShopCounter.Title(Locale)")
            && !File.Exists(Path.Combine(root, "plugin", "NativeRunShopCounter.cs")),
            "the shop lays out as its screen (8.11's counter is gone) and clears it when it leaves");

        // Remix 8.18: the 8.14 screens are the default; v2 waits behind [Remix] VisitScreensV2.
        string mode = Source("NativeRunVisitMode.cs"), classic = Source("NativeRunClassicShop.cs");
        Check(mode.Contains("config.Bind(\"Remix\", \"VisitScreensV2\", false,") && mode.Contains("RunShopPages.Wide = V2;")
            && Source("OfflineProbe.cs").Contains("NativeRunVisitMode.Bind(Config, Logger);"), "v2 is an option, off by default; classic pages hold the client's three cards");
        Check(screen.Contains("FellBack => !NativeRunVisitMode.V2 ||")
            && shop.Contains("if (!NativeRunVisitMode.V2) { NativeRunVisitKit.Clear(); NativeRunClassicShop.ShowButtons(display.m_BackButton, engine, run); return; }")
            && shop.Contains("NativeRunClassicShop.HideAll();") && Source("NativeRunRemixUI.cs").Contains("NativeRunVisitMode.V2 &&"),
            "with v2 off a visit is the client's offer with the 8.14 tabs, and nothing of the v2 kit is laid out");
        Check(classic.Contains("RunScreenLayout.") && Source("NativeRunScreenFrame.cs").Contains("NativeRunClassicKit.")
            && Source("NativeRunClassicLab.cs").Contains("RunShopPages.Size(RunShopTab.Craft)"), "the 8.14 shop, lab and frame are back under their own names");

        // Remix 8.56: the library is laid out as the lab's craft tab (a button and a page per rarity), the smithy sells the Hero Power's
        // discount with its price and its own question, and the camp of a saved run still gives it free.
        string lab = Source("NativeRunClassicLab.cs"), tagsOf = Source("NativeRunPriceTags.cs");
        Check(lab.Contains("RunShopTabs.IsLab(tab) || tab == RunShopTab.Library") && lab.Contains("engine.LabRarities(run, shop.Tab)")
            && classic.Contains("NativeRunClassicLab.Shows(shop.Tab)") && lab.Contains("NativeRunShop.Actions?.ShowPage?.Invoke(run.Remix.Shop.Tab, page)"),
            "the library shows on the lab's screen, its rarity buttons open its own pages");
        Check(shop.Contains("run.Remix.Shop.Place == RunPlaces.Camp") && tagsOf.Contains("run.Remix.Shop.Place == RunPlaces.Camp")
            && shop.Contains("place != null && RunPlaceIds.All.Contains(place)"), "only the camp's choices are free; the smithy asks with its own words");
        Check(RunShopScreen.ConfirmText("CampDiscount", "Fireblast", null, 15, 20, "enUS") == "Make your Hero Power cost (1) less for the rest of the run for 15 gold?\n5 gold left."
            && RunShopScreen.ConfirmText("CampDiscount", "Fireblast", null, 15, 20, "esES").EndsWith("Te quedan 5 de oro.")
            && RunShopScreen.ConfirmText("CampDiscount", "Fireblast", null, 0, 20, "enUS").EndsWith("It is your one choice at the camp."),
            "the discount's question: its price at the smithy, the one choice at the camp");
        Check(new[] { "enUS", "esES" }.All(l => !RunPlaceScreen.Subtitle("Library", l).StartsWith("Legend") && !RunShopCounter.Header("", "Library", l).Contains("egendari")
            && !RunMapScreen.Body(RunMapKind.Library, l).StartsWith("Legend")), "the library's texts speak of cards, not legendaries alone");

        // Remix 8.19: on the 8.14 screens the price is the client's coin counter on the card, the map's counters in what is seen.
        string tags = Source("NativeRunPriceTags.cs"), ui = Source("NativeRunRemixUI.cs"), counter = Source("NativeCurrencyCounter.cs");
        Check(tags.Contains("NativeCurrencyCounter.Make(dust, option.transform") && tags.Contains("RunVisitLayout.PriceTag(tag.Card, Row())")
            && tags.Contains("if (NativeRunVisitMode.V2 ||") && tags.Contains("price tags, ") && !tags.Contains("NativeRacePlate")
            && ui.Contains("NativeRunPriceTags.Show(option, actor, data.index, out waitForTag)") && ui.Contains("NativeRunPriceTags.Hide();")
            && ui.Contains("NativeRunPriceTags.LogPage();") && ui.Contains("run.Offer.Kind == RunRewardKind.Lab && !NativeRunVisitMode.V2"),
            "an 8.14 offer's price is a coin counter over its card's corner (gold; the dust frame for a black market price), one log line per page");
        Check(tags.Contains("bool dust = RunPlaceCurrency.IsDark(entry.Currency);") && !tags.Contains("RunCurrency.Dust"),
            "the lab's prices wear the gold counter (12/12: the run has no dust)");
        Check(counter.Contains("RunVisitLayout.MapCounters(visible, Screen.height)") && counter.Contains("NativeRunVisitKit.Interior(view,")
            && counter.Contains("view.pixelRect") && counter.Contains("c.targetTexture == null") && counter.Contains("NativeCurrencyCounter.Over(view, landed, counter)"),
            "the map's counters sit inside what its screen camera shows, and the log says what covers them");

        // Remix 8.18: the test visit opens the shop or the lab on a run held in memory, never the profile's.
        string test = Source("NativeRunVisitTest.cs"), modes = Source("NativeRunModes.cs");
        Check(test.Contains("\"PVPDR\", es ? \"Probar tienda\"") && test.Contains("\"TAVERNBRAWL\", es ? \"Probar laboratorio\"")
            && test.Contains("RunVisitSample.Build(") && test.Contains("\"RUN_VISIT_TEST\"") && test.Contains("NativeModesMenu.Open();")
            && !test.Contains("LocalLadder.Profile") && !test.Contains(".Save("), "the test buttons build a sample run and never read or save the profile");
        Check(modes.Contains("internal static RunState RunOf(") && modes.Contains("WriteTest(") && modes.Contains("NativeRunVisitTest.Leave(\"Retire\")")
            && modes.Contains("if (NativeRunVisitTest.Leave(\"the visit was left\")) return true;"),
            "a test visit's choices go to the run in memory, and Retire or leaving the visit goes back to Modes");

        Check(shop.Contains("RunRemixScreen.PriceShortKey") && Source("NativeRunRemixUI.cs").Contains("RunRemixScreen.PriceShortKey")
            && RunRemixScreen.ArchetypeKind(RunRemixScreen.PriceShortKey) == "price-short", "a short price has its own red ribbon");
        Check(screen.Contains("Kit.Portrait(\"Merchant\", MerchantCard, L.Merchant") && !screen.Contains("Kit.Say("),
            "the merchant: portrait and name plate, no talk balloon (8.17)");
        Check(screen.Contains("L.ShopCard(c)") && screen.Contains("RunVisitTexts.Sold(Locale)") && Source("NativeRunVisitSlots.cs").Contains("Clone(__instance"),
            "six cards on the counter (the client's slots cloned to six), a sold card's cell stamped");
        Check(kit.Contains("overflows its plate") && kit.Contains("leaves the stage") && kit.Contains("leaves its box"),
            "the layout logs its boxes, overflows and what leaves the stage");
        Check(!screen.Contains("Profile.Gold") && screen.Contains("engine.Balance(run)"), "the screen shows the run's gold");
        // remix 9.8: a price tag's depth follows its card, not the bursts beside it (their bounds change every frame), and never goes back.
        Check(Source("NativeRunPriceTags.cs").Contains("actor.GetRootObject() ?? actor.gameObject") && Source("NativeRunPriceTags.cs").Contains("same ? Math.Min(tag.Depth, share) : share"),
            "a price tag keeps its depth while a burst plays on its card");
        Check(Source("NativeRunRemixUI.cs").Contains("|| NativeRunOfferAuras.Entering(option)) return false;"), "what hangs on an offered card waits for it to be in");
        Check(Source("NativeRunOfferButtons.cs").Contains("internal static void PressSkip() => DoSkip();")
            && Source("NativeRunOfferButtons.cs").Contains("if (offer && NativeRunShop.IsOpen && !NativeRunVisitScreens.FellBack) { HideAll(); return; }"),
            "a visit draws its own Leave and Reroll on its grid and presses the run's");
    }
}
