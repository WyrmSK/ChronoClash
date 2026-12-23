using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;

// remix 8.19: the map's places (remix/ROADMAP.md, "Decidido el 2026-12-07"). Each is a node of the run map's choice rows and a visit
// of the run's store (RunRewardKind.Shop on screen, RunEngineShop.cs), with a group of tabs of its own (RunShopTabs.PlaceOf), as the
// 8.6 lab joined the shop's visit. The 8.14 screens show it: the options on the treasure slots, the price over each card's corner.
// - The black market ("market"): very strong cards (the only cards of other classes in the run), relics and upgrades, paid in
//   curses (cards in the deck that hurt), max Health or pacts (every boss starts with one more mana crystal), one tab each.
// - The forbidden library ("library"): cards of other classes, for gold (8.25: only other classes, by the user's rule). Remix 8.56:
//   common to legendary, a page per rarity as the lab's craft tab, pushed to the deck's archetype: the way to mix classes on purpose
//   (13/12 to 8.55 it sold their legendaries alone).
// - The tavern ("tavern"): the 8.7 gambler's bets with the run's gold, the alchemist's trades and a stranger's offers.
// - The sanctuary ("sanctuary"): a blessing for the next fights, an affix moved from a sacrificed card to another, a curse purified.
// remix 8.56 (the user): new runs draw only the shop, the library, the lab and the smithy ("visits" of the definition's map rules,
// RunMapRules.Visits); the market, the tavern and the sanctuary stay for the maps of runs saved before.
// A definition turns a place on with its block; a run started on the map with any of them (RunRemixState.Places) gets them on its
// choice rows. Pure model: no client or engine types.
public static class RunPlaceIds
{
    public const string Market = "market", Library = "library", Tavern = "tavern", Sanctuary = "sanctuary";

    public static readonly string[] All = { Market, Library, Tavern, Sanctuary };

    // The place a reward or a map node opens; null for any other.
    public static string Of(RunRewardKind kind) =>
        kind == RunRewardKind.Market ? Market : kind == RunRewardKind.Library ? Library : kind == RunRewardKind.Tavern ? Tavern : kind == RunRewardKind.Sanctuary ? Sanctuary : null;

    public static RunRewardKind? Reward(RunMapKind kind) =>
        kind == RunMapKind.Market ? RunRewardKind.Market : kind == RunMapKind.Library ? RunRewardKind.Library
        : kind == RunMapKind.Tavern ? RunRewardKind.Tavern : kind == RunMapKind.Sanctuary ? RunRewardKind.Sanctuary : (RunRewardKind?)null;

    public static RunMapKind Node(string place) =>
        place == Market ? RunMapKind.Market : place == Library ? RunMapKind.Library : place == Tavern ? RunMapKind.Tavern : RunMapKind.Sanctuary;

    // The tabs of a place, in tab order.
    public static IReadOnlyList<RunShopTab> Tabs(string place) =>
        ((RunShopTab[])Enum.GetValues(typeof(RunShopTab))).Where(t => RunShopTabs.PlaceOf(t) == place).ToList();
}

// What a place's option does (RunShopItem.Choice; the events' choices, RunEventChoices, where it is the same thing).
public static class RunPlaceChoices
{
    public const string Card = RunEventChoices.Card, Relic = RunEventChoices.Relic, Affix = RunEventChoices.Affix, Health = RunEventChoices.Health,
        Gamble = RunEventChoices.Gamble, Trade = "trade", Blessing = "blessing", Transfer = "transfer", Purify = "purify";
}

// The black market's prices that are not gold (RunShopItem.Currency): each is paid by RunEngine.Pay and has a balance
// (RunEngine.Balance): curses (cards put in the deck, up to the market's MaxCurses held), max Health (down to its MinHealth),
// pacts (bosses' mana, up to MaxPacts).
public static class RunPlaceCurrency
{
    public const string Curse = "curse", Health = "health", Pact = "pact";

    public static bool IsDark(string currency) => currency == Curse || currency == Health || currency == Pact;
}

// The sanctuary's blessings (RunRemixState.Blessing): +Health at the start of each fight, The Coin in the opening hand (one more
// mana on a turn, the first), or Divine Shield on the first minion played. Each lasts the sanctuary's Fights won fights.
public static class RunBlessings
{
    public const string Health = "health", Mana = "mana", Shield = "shield";
    public const string Coin = "GAME_005";

    public static readonly string[] All = { Health, Mana, Shield };

    // The hand the fight adds after the mulligans: the boss's own, then The Coin for the mana blessing. Null for none.
    public static List<string> Hand(IReadOnlyList<string> boss, string blessing)
    {
        var hand = (boss ?? new string[0]).ToList();
        if (blessing == Mana) hand.Add(Coin);
        return hand.Count == 0 ? null : hand;
    }
}

// The four blocks; null where the definition has none.
public sealed class RunPlaceOptions
{
    public RunMarketOptions Market;
    public RunLibraryOptions Library;
    public RunTavernOptions Tavern;
    public RunSanctuaryOptions Sanctuary;

    public bool Any => Market != null || Library != null || Tavern != null || Sanctuary != null;

    public bool Has(string place) =>
        place == RunPlaceIds.Market ? Market != null : place == RunPlaceIds.Library ? Library != null
        : place == RunPlaceIds.Tavern ? Tavern != null : place == RunPlaceIds.Sanctuary && Sanctuary != null;

    internal static RunPlaceOptions Parse(IDictionary<string, object> root)
    {
        var places = new RunPlaceOptions();
        if (root.TryGetValue(RunPlaceIds.Market, out object market) && market != null) places.Market = RunMarketOptions.Parse(NpcWorldJson.Object(market));
        if (root.TryGetValue(RunPlaceIds.Library, out object library) && library != null) places.Library = RunLibraryOptions.Parse(NpcWorldJson.Object(library));
        if (root.TryGetValue(RunPlaceIds.Tavern, out object tavern) && tavern != null) places.Tavern = RunTavernOptions.Parse(NpcWorldJson.Object(tavern));
        if (root.TryGetValue(RunPlaceIds.Sanctuary, out object sanctuary) && sanctuary != null) places.Sanctuary = RunSanctuaryOptions.Parse(NpcWorldJson.Object(sanctuary));
        return places;
    }

    internal static void Known(IDictionary<string, object> row, string block, params string[] keys)
    {
        string unknown = row.Keys.FirstOrDefault(k => Array.IndexOf(keys, k) < 0);
        if (unknown != null) throw new InvalidDataException(block + ": unknown key \"" + unknown + "\"");
    }

    internal static int Read(IDictionary<string, object> row, string key, int fallback, int min, int max, string block)
    {
        int value = NpcWorldJson.Integer(row, key, fallback);
        if (value < min || value > max) throw new InvalidDataException(block + "." + key + " must be " + min + ".." + max + ": " + value);
        return value;
    }

    internal static IReadOnlyList<string> Cards(IDictionary<string, object> row, string key, IReadOnlyList<string> fallback, string block)
    {
        if (!row.TryGetValue(key, out object value) || value == null) return fallback;
        var ids = NpcWorldJson.Array(value).Cast<object>().Select(v => Convert.ToString(v, System.Globalization.CultureInfo.InvariantCulture)).ToList();
        if (ids.Any(id => string.IsNullOrEmpty(id) || id.Length > 64) || ids.Distinct().Count() != ids.Count)
            throw new InvalidDataException(block + "." + key + ": distinct card ids");
        return ids;
    }

    internal static string Card(IDictionary<string, object> row, string key, string fallback, string block)
    {
        if (!row.ContainsKey(key)) return fallback;
        string id = NpcWorldJson.Text(row, key);
        if (string.IsNullOrEmpty(id) || id.Length > 64) throw new InvalidDataException(block + "." + key + ": a card id");
        return id;
    }
}

// "market": the black market. Each of its tabs (curses, max Health, pacts) offers up to three options: a card of another class
// (Affixes affixes; StrongAffixes on the pact tab), then two of: an epic or legendary class card with StrongAffixes affixes, an
// upgrade (a deck card takes the strongest affix it can roll), a relic. Curses: card CurseCard, relic CurseRelic; max Health:
// card HealthCard, upgrade HealthUpgrade, relic HealthRelic; pacts: card PactCard, upgrade PactUpgrade. Prices are in the
// tab's currency: curses put in the deck, max Health lost, pacts made.
public sealed class RunMarketOptions
{
    // The curses (negative cards; the engine must implement them). Default: Curse of Rafaam's «Cursed!».
    public IReadOnlyList<string> Curses = new[] { "LOE_007t" };
    public int MaxCurses = 3, MinHealth = 10, MaxPacts = 1;
    public int Affixes = 2, StrongAffixes = 3;
    public int CurseCard = 1, CurseRelic = 2, HealthCard = 5, HealthUpgrade = 4, HealthRelic = 8, PactCard = 1, PactUpgrade = 1;

    internal static RunMarketOptions Parse(IDictionary<string, object> row)
    {
        const string block = "market";
        RunPlaceOptions.Known(row, block, "curses", "maxCurses", "minHealth", "maxPacts", "affixes", "strongAffixes", "curseCard", "curseRelic",
            "healthCard", "healthUpgrade", "healthRelic", "pactCard", "pactUpgrade");
        var market = new RunMarketOptions();
        market.Curses = RunPlaceOptions.Cards(row, "curses", market.Curses, block);
        if (market.Curses.Count == 0) throw new InvalidDataException("market.curses: one curse or more");
        market.MaxCurses = RunPlaceOptions.Read(row, "maxCurses", market.MaxCurses, 0, 10, block);
        market.MinHealth = RunPlaceOptions.Read(row, "minHealth", market.MinHealth, 1, 100, block);
        market.MaxPacts = RunPlaceOptions.Read(row, "maxPacts", market.MaxPacts, 0, 5, block);
        market.Affixes = RunPlaceOptions.Read(row, "affixes", market.Affixes, 0, 3, block);
        market.StrongAffixes = RunPlaceOptions.Read(row, "strongAffixes", market.StrongAffixes, 0, 3, block);
        market.CurseCard = RunPlaceOptions.Read(row, "curseCard", market.CurseCard, 1, 5, block);
        market.CurseRelic = RunPlaceOptions.Read(row, "curseRelic", market.CurseRelic, 1, 5, block);
        market.HealthCard = RunPlaceOptions.Read(row, "healthCard", market.HealthCard, 1, 50, block);
        market.HealthUpgrade = RunPlaceOptions.Read(row, "healthUpgrade", market.HealthUpgrade, 1, 50, block);
        market.HealthRelic = RunPlaceOptions.Read(row, "healthRelic", market.HealthRelic, 1, 50, block);
        market.PactCard = RunPlaceOptions.Read(row, "pactCard", market.PactCard, 1, 5, block);
        market.PactUpgrade = RunPlaceOptions.Read(row, "pactUpgrade", market.PactUpgrade, 1, 5, block);
        return market;
    }
}

// "library": the forbidden library: a visit shows PerRarity cards of other classes of each rarity, common to legendary (remix 8.56,
// RunEngine.LibraryStock), each with Affixes affixes, priced by rarity plus each affix by the shop's tier prices.
public sealed class RunLibraryOptions
{
    // PerRarity: at most a page (RunShopPages.PerPage), so each rarity is one.
    public int PerRarity = 3, Affixes = 1;
    // Balance (the user, 22/12): this many cards of any rarity in all, as the shop's counter, instead of PerRarity of each. 0: off.
    public int Mixed;
    public IReadOnlyDictionary<string, int> Rarity = new Dictionary<string, int>(StringComparer.Ordinal) {
        { "COMMON", 5 }, { "RARE", 7 }, { "EPIC", 10 }, { "LEGENDARY", 20 } };

    public int RarityPrice(string rarity) => Rarity.TryGetValue(RunLabOptions.RarityKey(rarity), out int price) ? price : 0;

    internal static RunLibraryOptions Parse(IDictionary<string, object> row)
    {
        const string block = "library";
        RunPlaceOptions.Known(row, block, "perRarity", "affixes", "rarity", "mixed");
        var library = new RunLibraryOptions();
        library.Mixed = RunPlaceOptions.Read(row, "mixed", library.Mixed, 0, 6, block);
        library.PerRarity = RunPlaceOptions.Read(row, "perRarity", library.PerRarity, 1, 3, block);
        library.Affixes = RunPlaceOptions.Read(row, "affixes", library.Affixes, 0, 3, block);
        if (row.TryGetValue("rarity", out object rarity) && rarity != null)
        {
            var table = library.Rarity.ToDictionary(p => p.Key, p => p.Value, StringComparer.Ordinal);
            foreach (var pair in NpcWorldJson.Object(rarity))
            {
                int price = Convert.ToInt32(pair.Value, System.Globalization.CultureInfo.InvariantCulture);
                if (price < 0 || price > 1000) throw new InvalidDataException("library.rarity." + pair.Key + " must be 0..1000: " + price);
                table[pair.Key] = price;
            }
            library.Rarity = table;
        }
        return library;
    }
}

// "tavern": the gambler's bets (Stake and twice it, each outcome drawn when the tavern opens: the stake back doubled, nothing, or
// since remix 8.39 a card for the deck, rare or better, of the class or neutral, that fits the deck's archetype: RunEngine.GamblePrizes;
// it was a deck minion turned golden, and golden cards are off since 8.32), the alchemist's trades (Trades deck cards, each for a card of its cost and a higher rarity, for
// Trade gold) and the innkeeper's offers (StrangerAffixes affixes on a copy of a deck card, at the shop's tier prices, and
// StrangerHealth max Health for HealthPrice gold).
public sealed class RunTavernOptions
{
    public string Gambler = "EX1_095", Innkeeper = "CS2_117";
    public int Stake = 10, DoubleWeight = 45, NothingWeight = 35, CardWeight = 20;
    public int Trades = 3, Trade = 6;
    public int StrangerAffixes = 2, StrangerHealth = 4, HealthPrice = 10;

    internal static RunTavernOptions Parse(IDictionary<string, object> row)
    {
        const string block = "tavern";
        RunPlaceOptions.Known(row, block, "gambler", "innkeeper", "stake", "doubleWeight", "nothingWeight", "cardWeight", "goldenWeight", "trades", "trade",
            "strangerAffixes", "strangerHealth", "healthPrice");
        var tavern = new RunTavernOptions();
        tavern.Gambler = RunPlaceOptions.Card(row, "gambler", tavern.Gambler, block);
        tavern.Innkeeper = RunPlaceOptions.Card(row, "innkeeper", tavern.Innkeeper, block);
        tavern.Stake = RunPlaceOptions.Read(row, "stake", tavern.Stake, 1, 1000, block);
        tavern.DoubleWeight = RunPlaceOptions.Read(row, "doubleWeight", tavern.DoubleWeight, 0, 1000, block);
        tavern.NothingWeight = RunPlaceOptions.Read(row, "nothingWeight", tavern.NothingWeight, 0, 1000, block);
        // "cardWeight" (remix 8.39); "goldenWeight", its name before, still reads as it.
        tavern.CardWeight = RunPlaceOptions.Read(row, row.ContainsKey("cardWeight") ? "cardWeight" : "goldenWeight", tavern.CardWeight, 0, 1000, block);
        if (tavern.DoubleWeight + tavern.NothingWeight + tavern.CardWeight <= 0) throw new InvalidDataException("tavern: the bet's weights are all 0.");
        tavern.Trades = RunPlaceOptions.Read(row, "trades", tavern.Trades, 0, 3, block);
        tavern.Trade = RunPlaceOptions.Read(row, "trade", tavern.Trade, 0, 1000, block);
        tavern.StrangerAffixes = RunPlaceOptions.Read(row, "strangerAffixes", tavern.StrangerAffixes, 0, 3, block);
        tavern.StrangerHealth = RunPlaceOptions.Read(row, "strangerHealth", tavern.StrangerHealth, 0, 100, block);
        tavern.HealthPrice = RunPlaceOptions.Read(row, "healthPrice", tavern.HealthPrice, 0, 1000, block);
        return tavern;
    }
}

// "sanctuary": a blessing, free, one per visit, for the next Fights won fights (Health more Health, The Coin, or Divine Shield on
// the first minion; the card each shows: Cards); Transfers offers to move an affix of a sacrificed deck copy to another deck card
// (Transfer gold); purifying a curse from the deck (Purify gold).
public sealed class RunSanctuaryOptions
{
    public int Fights = 3, Health = 5, Transfers = 3, Transfer = 6, Purify = 10;
    public IReadOnlyDictionary<string, string> Cards = new Dictionary<string, string>(StringComparer.Ordinal) {
        { RunBlessings.Health, "CS2_007" }, { RunBlessings.Mana, RunBlessings.Coin }, { RunBlessings.Shield, "EX1_008" } };

    public string CardOf(string blessing) => blessing != null && Cards.TryGetValue(blessing, out string card) ? card : null;

    internal static RunSanctuaryOptions Parse(IDictionary<string, object> row)
    {
        const string block = "sanctuary";
        RunPlaceOptions.Known(row, block, "fights", "health", "transfers", "transfer", "purify", "cards");
        var sanctuary = new RunSanctuaryOptions();
        sanctuary.Fights = RunPlaceOptions.Read(row, "fights", sanctuary.Fights, 1, 10, block);
        sanctuary.Health = RunPlaceOptions.Read(row, "health", sanctuary.Health, 0, 100, block);
        sanctuary.Transfers = RunPlaceOptions.Read(row, "transfers", sanctuary.Transfers, 0, 3, block);
        sanctuary.Transfer = RunPlaceOptions.Read(row, "transfer", sanctuary.Transfer, 0, 1000, block);
        sanctuary.Purify = RunPlaceOptions.Read(row, "purify", sanctuary.Purify, 0, 1000, block);
        if (row.TryGetValue("cards", out object cards) && cards != null)
        {
            var table = sanctuary.Cards.ToDictionary(p => p.Key, p => p.Value, StringComparer.Ordinal);
            var cardsRow = NpcWorldJson.Object(cards);
            foreach (string key in cardsRow.Keys)
            {
                if (Array.IndexOf(RunBlessings.All, key) < 0) throw new InvalidDataException("sanctuary.cards: no blessing \"" + key + "\"");
                table[key] = RunPlaceOptions.Card(cardsRow, key, null, block + ".cards");
            }
            sanctuary.Cards = table;
        }
        return sanctuary;
    }
}
