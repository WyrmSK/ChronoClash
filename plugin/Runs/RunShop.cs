using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;

// remix 8.5: the run's own gold and the run shop (remix/ROADMAP.md, "Oro y tienda de la run"). The gold is the run's: it is
// earned per won fight and lost with the run, kept in RunRemixState.Wallet and never in the profile (LocalProfile.Gold and
// the end-of-run reward, RunRewardTable, never read it). The wallet is keyed by currency and a shop's stock names the currency
// each item is paid in: gold, or a black market's price (RunPlaceCurrency). remix 8.6's run dust is gone since 12/12 (RunLab.cs).
//
// The shop is a run offer (RunRewardKind.Shop, "shop" in a round's rewards): it opens after the fight's other rewards and
// stays open while the player buys; Skip leaves it. Its stock is drawn once per visit from the run's seed; what the offer
// shows (RunOffer.Options) is one page of one tab, rebuilt from the stock without drawing. Every purchase is an existing
// run reward: a card joins the deck with its affixes (a card pick), an affix joins a deck card (a legendary gift), a card
// leaves the deck (a card removal), a relic joins the passives (a passive treasure). Pure model: no client or engine types.

// An optional card answer (like IRunCardClasses): a card's rarity as the engine names it (COMMON, RARE, EPIC, LEGENDARY,
// FREE). Without it every card is priced as a common.
public interface IRunCardRarity
{
    string RarityOf(string cardId);
}

// An optional card answer (like IRunCardRarity): the cards that come with this one into a deck (Fabled: Timethief Rafaam brings the other
// nine Rafaams), none for any other card.
public interface IRunCardCompanions
{
    IReadOnlyList<string> CompanionsOf(string cardId);
}

public static class RunCurrency
{
    public const string Gold = "gold";
    // remix 8.6 to 12/12: the run's dust, read only from an older save (RunRemixState.DropDust turns it into gold).
    public const string LegacyDust = "dust";
}

// Craft, Disenchant and Duplicate (remix 8.6) are the lab's tabs (RunLab.cs), paid in the run's gold.
// Event (remix 8.7): a random event's choices (RunEvents.cs), the only tab of its visit.
// remix 8.19: Golden, Innate and Lighten are the smithy's jobs, CampRemove and CampPower the camp's choices (RunSmithy.cs), each
// the only tabs of its visit; then the places' tabs (RunPlaces.cs): the black market's three (by what it charges), the library's,
// the tavern's three and the sanctuary's three. remix 8.37: CampDiscount, the camp's third choice. Kept last: saves store tabs
// by name.
public enum RunShopTab { Cards, Affixes, Remove, Relics, Craft, Disenchant, Duplicate, Event, Golden, Innate, Lighten, CampRemove, CampPower,
    MarketCurse, MarketBlood, MarketPact, Library, Gamble, Trade, Stranger, Blessing, Transfer, Purify,
    CampDiscount }

public static class RunShopTabs
{
    public static bool IsLab(RunShopTab tab) => tab >= RunShopTab.Craft && tab <= RunShopTab.Duplicate;
    public static bool IsSmithy(RunShopTab tab) => tab >= RunShopTab.Golden && tab <= RunShopTab.Lighten;
    public static bool IsCamp(RunShopTab tab) => tab == RunShopTab.CampRemove || tab == RunShopTab.CampPower || tab == RunShopTab.CampDiscount;
    // remix 8.19: a place's tab, and the place it belongs to (RunPlaceIds' ids, written out: some test projects compile this file
    // alone; null for the shop's, the lab's and the event's).
    public static bool IsPlace(RunShopTab tab) => PlaceOf(tab) != null;
    // remix 8.43 (the user: pick the card by clicking it in the deck column, "en TODOS los nodos donde se elige una carta propia"):
    // a tab whose options are the run's own deck copies, one per entry, the entry's Card being the deck card (the shop's and the
    // camp's removal, the lab's disenchant and duplicate, the smithy's jobs, the sanctuary's purification, and the mirror's and
    // the fountain's events; the event ids written out for the same reason as PlaceOf's).
    public static bool PicksDeckCard(RunShopTab tab, string eventId) =>
        tab == RunShopTab.Remove || tab == RunShopTab.Disenchant || tab == RunShopTab.Duplicate || IsSmithy(tab) || tab == RunShopTab.CampRemove
        || tab == RunShopTab.Purify || tab == RunShopTab.Event && (eventId == "mirror" || eventId == "fountain");
    public static string PlaceOf(RunShopTab tab)
    {
        switch (tab)
        {
            case RunShopTab.MarketCurse: case RunShopTab.MarketBlood: case RunShopTab.MarketPact: return "market";
            case RunShopTab.Library: return "library";
            case RunShopTab.Gamble: case RunShopTab.Trade: case RunShopTab.Stranger: return "tavern";
            case RunShopTab.Blessing: case RunShopTab.Transfer: case RunShopTab.Purify: return "sanctuary";
            default: return null;
        }
    }
}

public sealed class RunShopItem
{
    // Cards, Affixes, Relics or Craft (Remove, Disenchant and Duplicate have no stock: they show the deck).
    public RunShopTab Tab;
    // Cards and Craft: the card; Relics: the passive treasure; Affixes: null.
    public string Card;
    // Affixes: the affix sold. It goes to one of Targets, chosen when it is bought.
    public string Affix;
    // remix 8.10, Affixes: the deck cards the affix may go to, fixed when the stock is drawn (RunEngine.Stock): the card it
    // was rolled for, then up to MaxAffixTargets - 1 other cards that could take it. A later deck change does not redraw
    // them. Empty (a save from before): every deck card that can take it. remix 8.15: buying it brings a new copy of the
    // chosen card with the affix (that copy only; RunEngine.Buy).
    public List<string> Targets = new List<string>();
    public const int MaxAffixTargets = 3;
    // Cards: the affixes the card carries (1 to 3), in roll order.
    public List<string> Affixes = new List<string>();
    public bool Golden;
    public string Currency = RunCurrency.Gold;
    public int Price;
    public bool Sold;
    // remix 8.7, an event's choice: what it does (RunEventChoices), its other card or outcome (a transform's result, an
    // upgrade's new affix, a gamble's outcome, a swap's stolen card, a relic's curse) and its max Health (+ gained, - paid).
    public string Choice, Target;
    public int Amount;

    public RunShopItem Clone() => new RunShopItem { Tab = Tab, Card = Card, Affix = Affix, Affixes = Affixes.ToList(), Golden = Golden,
        Currency = Currency, Price = Price, Sold = Sold, Choice = Choice, Target = Target, Amount = Amount, Targets = Targets.ToList() };
}

public sealed class RunShopState
{
    // The round whose win opened the visit (BossesDefeated when the stock was drawn); 0 while closed.
    public int Visit;
    public List<RunShopItem> Items = new List<RunShopItem>();
    // What the offer shows: the tab and its page (0-based).
    public RunShopTab Tab;
    public int Page;
    // Cards the run removed in the shop (each removal costs more).
    public int Removals;
    // remix 8.6: the visit has the lab's tabs (Lab) and lacks the shop's (NoShop: a round with "lab" and no "shop"); the
    // crafts and disenchants this visit made (RunLabOptions.Crafts, Disenchants).
    public bool Lab, NoShop;
    public int Crafted, Disenchanted;
    // remix 8.7: an event's visit (RunEventIds; null: the shop or the lab), the character it shows and the card it is about
    // (the thief's stolen card).
    public string Event, EventCard, EventTarget;
    // remix 8.19: the smithy's or the camp's visit (RunPlaces; null: none) and the jobs it did (RunPlaces.Done: one bit per tab).
    public string Place;
    public int Jobs;

    public bool IsEmpty => Visit == 0 && Items.Count == 0 && Tab == RunShopTab.Cards && Page == 0 && Removals == 0 && !Lab && !NoShop
        && Crafted == 0 && Disenchanted == 0 && Event == null && EventCard == null && EventTarget == null && Place == null && Jobs == 0;

    public RunShopState Clone() => new RunShopState { Visit = Visit, Items = Items.Select(i => i.Clone()).ToList(), Tab = Tab, Page = Page,
        Removals = Removals, Lab = Lab, NoShop = NoShop, Crafted = Crafted, Disenchanted = Disenchanted, Event = Event, EventCard = EventCard,
        EventTarget = EventTarget, Place = Place, Jobs = Jobs };
}

// "shop" in a run definition. Every number has a default, so "shop": {} is a working shop; remix/tools/shop.py writes them.
public sealed class RunShopOptions
{
    // Gold the run starts with, and what each won fight pays: Win + PerRound x the round just won, plus Challenge when the
    // win meets the run's challenge (on top of its affix gift; RunChallenge.Texts names it). Win was 12 until 12/12: the 6
    // more stand for the run's dust that is gone (30 every 2 rounds, 15 gold at RunLabOptions.DustRate: 45 a run, 42 now).
    // remix 8.53 (the user: too much gold): 18 + 2 x the round until then, 182 a run; 98 now, at the same prices.
    public int StartGold, Win = 10, PerRound = 1, Challenge = 30;
    // Stock per visit.
    public int Cards = 6, Affixes = 3, Relics = 3;
    // How many affixes a shop card carries: weights for 1, 2 and 3.
    public IReadOnlyList<int> AffixCounts = new[] { 50, 35, 15 };
    // Percent chance a shop minion is golden (only with "tripleMerge").
    public int GoldenChance = 10;
    // Prices: a card by rarity, plus each affix by tier, plus golden; an affix alone is its tier's price plus AffixExtra;
    // a removal costs Remove plus RemoveStep for each earlier one; a relic Relic.
    public IReadOnlyDictionary<string, int> Rarity = new Dictionary<string, int>(StringComparer.Ordinal) {
        { "COMMON", 4 }, { "RARE", 6 }, { "EPIC", 9 }, { "LEGENDARY", 12 } };
    public IReadOnlyDictionary<string, int> Tier = new Dictionary<string, int>(StringComparer.Ordinal) {
        { "common", 3 }, { "rare", 5 }, { "epic", 8 }, { "legendary", 12 }, { "mythic", 16 } };
    public int Golden = 4, AffixExtra = 2, Remove = 6, RemoveStep = 3, Relic = 15;

    public int GoldFor(int round) => Math.Max(0, Win + PerRound * round);
    public int RarityPrice(string rarity) => rarity != null && Rarity.TryGetValue(rarity, out int price) ? price : Rarity.TryGetValue("COMMON", out int common) ? common : 0;
    public int TierPrice(string tier) => tier != null && Tier.TryGetValue(tier, out int price) ? price : Tier.TryGetValue("common", out int common) ? common : 0;
    public int RemovePrice(int removals) => Remove + RemoveStep * Math.Max(0, removals);

    internal static RunShopOptions Parse(IDictionary<string, object> row)
    {
        var shop = new RunShopOptions();
        if (row.TryGetValue("gold", out object gold) && gold != null)
        {
            var g = NpcWorldJson.Object(gold);
            shop.StartGold = Read(g, "start", shop.StartGold, 0, 1000, "shop.gold");
            shop.Win = Read(g, "win", shop.Win, 0, 1000, "shop.gold");
            shop.PerRound = Read(g, "perRound", shop.PerRound, 0, 1000, "shop.gold");
            shop.Challenge = Read(g, "challenge", shop.Challenge, 0, 1000, "shop.gold");
        }
        if (row.TryGetValue("stock", out object stock) && stock != null)
        {
            var s = NpcWorldJson.Object(stock);
            shop.Cards = Read(s, "cards", shop.Cards, 0, 12, "shop.stock");
            shop.Affixes = Read(s, "affixes", shop.Affixes, 0, 6, "shop.stock");
            shop.Relics = Read(s, "relics", shop.Relics, 0, 6, "shop.stock");
            shop.GoldenChance = Read(s, "golden", shop.GoldenChance, 0, 100, "shop.stock");
            if (s.TryGetValue("affixCounts", out object counts) && counts != null)
            {
                var list = NpcWorldJson.Array(counts).Cast<object>().Select(v => Convert.ToInt32(v, System.Globalization.CultureInfo.InvariantCulture)).ToList();
                if (list.Count != 3 || list.Any(n => n < 0) || list.Sum() <= 0)
                    throw new InvalidDataException("shop.stock.affixCounts: three weights (1, 2 and 3 affixes), none negative, not all 0.");
                shop.AffixCounts = list;
            }
        }
        if (row.TryGetValue("prices", out object prices) && prices != null)
        {
            var p = NpcWorldJson.Object(prices);
            shop.Rarity = Table(p, "rarity", shop.Rarity);
            shop.Tier = Table(p, "tier", shop.Tier);
            shop.Golden = Read(p, "golden", shop.Golden, 0, 1000, "shop.prices");
            shop.AffixExtra = Read(p, "affix", shop.AffixExtra, 0, 1000, "shop.prices");
            shop.Remove = Read(p, "remove", shop.Remove, 0, 1000, "shop.prices");
            shop.RemoveStep = Read(p, "removeStep", shop.RemoveStep, 0, 1000, "shop.prices");
            shop.Relic = Read(p, "relic", shop.Relic, 0, 1000, "shop.prices");
        }
        return shop;
    }

    private static int Read(IDictionary<string, object> row, string key, int fallback, int min, int max, string what)
    {
        int value = NpcWorldJson.Integer(row, key, fallback);
        if (value < min || value > max) throw new InvalidDataException(what + "." + key + " must be " + min + ".." + max + ": " + value);
        return value;
    }

    private static IReadOnlyDictionary<string, int> Table(IDictionary<string, object> row, string key, IReadOnlyDictionary<string, int> fallback)
    {
        if (!row.TryGetValue(key, out object value) || value == null) return fallback;
        var table = new Dictionary<string, int>(StringComparer.Ordinal);
        foreach (var pair in NpcWorldJson.Object(value))
        {
            int price = Convert.ToInt32(pair.Value, System.Globalization.CultureInfo.InvariantCulture);
            if (price < 0 || price > 1000) throw new InvalidDataException("shop.prices." + key + "." + pair.Key + " must be 0..1000: " + price);
            table[pair.Key] = price;
        }
        return table;
    }
}

// One entry of the shop's current tab: what one option of the offer shows and what buying it does.
public sealed class RunShopEntry
{
    public RunShopTab Tab;
    // The stock item (Cards, Affixes, Relics, Craft); null for a removal, a disenchant or a duplicate.
    public RunShopItem Item;
    // The card the option shows: the card sold, the affix's target, the card removed, the relic.
    public string Card;
    // remix 8.15: the deck copy the option is about (an index into RunCopies.Of(state, Card)): the copy removed, disenchanted,
    // duplicated or cleansed. -1: no copy of the deck (a card sold, a relic) or the one the engine picks. RunEngine.EntryAffixes
    // says what the option's card shows.
    public int Copy = -1;
    public int Price;
    public string Currency = RunCurrency.Gold;
    // remix 8.6: Price is paid to the run, not by it (a disenchant).
    public bool Earn;
    // remix 8.7, an event's choice: what it does (RunEventChoices) and its max Health (+ gained, - paid).
    public string Choice;
    public int Amount;
}

// The client-free rules of the shop's pages, shared by the engine and the run screen.
public static class RunShopPages
{
    public const int PerPage = 3;

    // remix UI v2 (the approved mock-ups): the shop's cards tab shows its six cards at once (2 x 3 on the counter); the lab's
    // Disenchant and Duplicate show the one deck card picked from the deck list, big in the middle; the affixes tab shows
    // every affix's target cards at once (the screen shows the ones of the affix picked on it); every other tab shows three
    // options a page.
    // remix 8.18: false while the visits show the 8.14 screens (the client's three slots): every tab shows three a page.
    public static bool Wide = true;

    public static int Size(RunShopTab tab)
    {
        if (!Wide) return PerPage;
        switch (tab)
        {
            case RunShopTab.Cards: return 6;
            case RunShopTab.Affixes: return PerPage * RunShopItem.MaxAffixTargets;
            case RunShopTab.Disenchant:
            case RunShopTab.Duplicate: return 1;
            default: return PerPage;
        }
    }

    public static int Count(int entries) => Count(entries, PerPage);

    public static int Count(int entries, int size) => entries <= 0 ? 0 : (entries + Math.Max(1, size) - 1) / Math.Max(1, size);

    // The page `step` pages from `page` (-1 the one before, +1 the one after) among `pages`, going round past either end (remix
    // 8.37): after the last comes the first, before the first the last (RunEngine.ShopTurnPage, the visit screens' page arrows).
    // A page out of range counts as the nearest end first.
    public static int Turn(int page, int pages, int step)
    {
        if (pages <= 1) return 0;
        int from = Math.Max(0, Math.Min(pages - 1, page));
        return ((from + step) % pages + pages) % pages;
    }

    // Several affixes of one shop card travel in one RunOption.Affixes slot, joined by '|' (RunAffixDisplay.Build shows them
    // all on the card); every other offer holds one affix per slot.
    public const char Join = '|';
    public static string Pack(IEnumerable<string> affixes)
    {
        var list = (affixes ?? Enumerable.Empty<string>()).Where(a => !string.IsNullOrEmpty(a)).ToList();
        return list.Count == 0 ? null : string.Join(Join.ToString(), list);
    }
    public static List<string> Unpack(string affixes) =>
        string.IsNullOrEmpty(affixes) ? new List<string>() : affixes.Split(Join).Where(a => a.Length > 0).ToList();
}
