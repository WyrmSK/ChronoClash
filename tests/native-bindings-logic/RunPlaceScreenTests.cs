// Remix 8.19: the map's places on the visit screens (plugin/RunPlaceScreen.cs): titles, tabs, the black market's prices and the
// popups' texts, and their nodes on the map (plugin/RunMapScreen.cs). Client-free.
internal static class RunPlaceScreenTests
{
    private static void Check(bool ok, string name)
    {
        if (!ok) throw new Exception("run place screen: " + name);
        Console.WriteLine("PASS run place screen: " + name);
    }

    internal static void Run(string root)
    {
        var places = new[] { "market", "library", "tavern", "sanctuary" };
        var locales = new[] { "enUS", "esES", "esMX" };
        Check(places.Select(p => RunPlaceScreen.Title(p, "enUS")).SequenceEqual(new[] { "Black market", "Forbidden library", "Tavern", "Sanctuary" })
            && RunPlaceScreen.Title("market", "esES") == "Mercado negro" && RunPlaceScreen.Title("sanctuary", "esMX") == "Santuario", "each place has its title, in Spanish and English");
        Check(places.All(p => locales.All(l => RunPlaceScreen.LeaveLabel(p, l).Length is > 0 and <= 26)) && RunPlaceScreen.LeaveLabel("tavern", "esES") == "Salir de la taberna",
            "each place has a leave button short enough for the client's button");

        var tabs = new[] { "MarketCurse", "MarketBlood", "MarketPact", "Library", "Gamble", "Trade", "Stranger", "Blessing", "Transfer", "Purify" };
        Check(tabs.All(t => locales.All(l => RunPlaceScreen.TabLabel(t, l) is { Length: > 0 and <= 14 })) && tabs.Select(t => RunPlaceScreen.TabLabel(t, "enUS")).Distinct().Count() == tabs.Length,
            "each place tab has a short label of its own");
        Check(RunPlaceScreen.TabLabel("Cards", "enUS") == null && RunShopScreen.TabLabel("MarketCurse", "esES") == "Maldiciones" && RunShopScreen.TabLabel("Cards", "esES") == "Cartas",
            "the shop's tabs keep their labels and the shop screen names a place's tab");
        Check(tabs.All(t => RunPlaceScreen.Subtitle(t, "enUS").Length > 0 && RunPlaceScreen.Subtitle(t, "esES").Length is > 0 and <= 90) && RunPlaceScreen.Subtitle("Cards", "enUS") == "",
            "each place tab has a one-line hint");
        Check(RunPlaceScreen.Subtitle("Blessing", "enUS", 4).Contains("4") && RunPlaceScreen.Subtitle("Blessing", "esES").Contains("3"), "the blessing's hint says how many fights it lasts");

        // The black market's currencies.
        Check(RunPlaceScreen.IsDark("curse") && RunPlaceScreen.IsDark("health") && RunPlaceScreen.IsDark("pact") && !RunPlaceScreen.IsDark("gold") && !RunPlaceScreen.IsDark("dust"),
            "curses, max Health and pacts are the black market's prices");
        Check(RunPlaceScreen.Amount(1, "curse", "esES") == "1 maldición" && RunPlaceScreen.Amount(2, "curse", "enUS") == "2 curses" && RunPlaceScreen.Amount(6, "health", "enUS") == "6 max Health"
            && RunPlaceScreen.Amount(1, "pact", "esMX") == "1 pacto" && RunPlaceScreen.Amount(5, "gold", "enUS") == null, "prices name their currency, singular and plural");
        Check(RunShopScreen.Amount(3, "curse", "enUS") == "3 curses" && RunShopScreen.Amount(3, "gold", "enUS") == "3 gold"
            && RunShopScreen.Price(2, "esES", "pact") == "2 pactos", "the shop's price ribbons show a black market price as it is paid");
        Check(RunPlaceScreen.Counter("curse", 2, "enUS") == "Room for 2 curses" && RunPlaceScreen.Counter("health", 14, "esES") == "Podés dar 14 de vida máx." && RunPlaceScreen.Counter("pact", 1, "enUS") == "1 pact left",
            "the counter says what is left to pay with");

        // The popups.
        Check(RunPlaceScreen.ConfirmText("card", "Fireball", null, null, 1, "curse", 3, 0, null, 0, "enUS") == "Take Fireball for 1 curse?\n1 curse joins your deck."
            && RunPlaceScreen.ConfirmText("card", "Fireball", null, null, 2, "curse", 3, 0, null, 0, "esES") == "¿Llevarte Fireball por 2 maldiciones?\nEntran 2 maldiciones a tu mazo.", "a black market card says what it costs");
        Check(RunPlaceScreen.ConfirmText("card", "Fireball", null, null, 6, "health", 20, 0, null, 0, "esES").Contains("baja 6"), "a price in max Health says it drops for the run");
        Check(RunPlaceScreen.ConfirmText("card", "Fireball", null, null, 7, "gold", 20, 0, null, 0, "enUS").EndsWith("13 gold left."), "a library card says the gold left");
        Check(RunPlaceScreen.ConfirmText("trade", "Fireball", null, "Frostbolt", 4, "gold", 10, 0, null, 0, "enUS").StartsWith("Trade Frostbolt for Fireball for 4 gold?"), "a trade names both cards");
        Check(RunPlaceScreen.ConfirmText("transfer", "Wisp", "Taunt", "Yeti", 6, "gold", 10, 0, null, 0, "esES").StartsWith("¿Sacrificar Yeti y pasar Taunt a Wisp por 6 de oro?"),
            "a transfer names the card sacrificed, the affix and the card that takes it");
        Check(RunPlaceScreen.ConfirmText("blessing", "Healing", null, null, 0, "gold", 10, 0, RunPlaceScreen.BlessingLabel("health", 5, "enUS"), 3, "enUS")
            == "Take the blessing: +5 Health at the start of each fight, for 3 won fights?", "a blessing is free and says how long it lasts");
        Check(new[] { "health", "mana", "shield" }.All(b => locales.All(l => RunPlaceScreen.BlessingLabel(b, 5, l).Length > 0)) && RunPlaceScreen.BlessingLabel("mana", 5, "enUS").Contains("Coin"),
            "each blessing has its label");
        Check(RunPlaceScreen.ShortText(1, 0, "curse", "enUS").Contains("sanctuary") && RunPlaceScreen.ShortText(6, 2, "health", "esES").Contains("2")
            && RunPlaceScreen.ShortText(5, 2, "gold", "enUS") == RunShopScreen.ShortText(5, 2, "enUS"), "a price that cannot be paid says why");
        Check(RunPlaceScreen.BuyLabel("MarketBlood", "enUS") == "Deal" && RunPlaceScreen.BuyLabel("Gamble", "esES") == "Apostar" && RunPlaceScreen.BuyLabel("Library", "enUS") == "Buy",
            "the confirm button says what it does");

        // The map: the places are visits with their own headers, icons the client draws, and an Enter button.
        var placeKinds = new[] { RunMapKind.Market, RunMapKind.Library, RunMapKind.Tavern, RunMapKind.Sanctuary };
        Check(placeKinds.All(RunMapNode.IsPlace) && !RunMapNode.IsPlace(RunMapKind.Shop) && !RunMapNode.IsPlace(RunMapKind.Fight), "the four places are the map's place kinds");
        Check(placeKinds.All(k => new RunMapNode { Kind = k }.IsVisit && !new RunMapNode { Kind = k }.IsFight), "a place node is a visit, not a fight");
        Check(placeKinds.All(k => RunMapScreen.Play(k, "esES") == "Entrar" && RunMapScreen.Play(k, "enUS") == "Enter" && !RunMapScreen.UsesGameplayScene(k) && RunMapScreen.BossType(k) == "NONE"),
            "a place's button enters it, out of the gameplay scene");
        Check(placeKinds.Select(k => RunMapScreen.Header(k, "enUS")).SequenceEqual(new[] { "Black market", "Forbidden library", "Tavern", "Sanctuary" })
            && placeKinds.All(k => RunMapScreen.Header(k, "esES") == RunPlaceScreen.Title(k.ToString().ToLowerInvariant(), "esES")),
            "the map's header of a place is its title");
    }
}
