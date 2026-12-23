using System;
using System.Collections.Generic;
using System.Linq;

// remix 8.5: the run shop's rules (RunShop.cs). The stock is drawn when the shop opens (one draw of the run's sequence, like
// any offer); its pages are rebuilt from the stock and the run, never drawn, so a page change draws nothing. remix 8.68: a card bought is replaced (Restock).
public sealed partial class RunEngine
{
    private const long ShopDraw = 0x53484F50;
    // remix 8.10: an affix's target cards, from their own generator so the stock's draw sequence stays as it was.
    private const long AffixTargetsDraw = 0x54475453;

    // The run's balance in a currency (RunCurrency).
    // remix 8.19: the black market's prices that are not money have a balance of their own (RunEnginePlaces: PlaceBalance).
    public int Balance(RunState state, string currency = RunCurrency.Gold) => state == null ? 0 : PlaceBalance(state, currency) ?? state.Remix.Balance(currency);

    public bool ShopOpen(RunState state) => state?.Offer?.Kind == RunRewardKind.Shop && state.Status == RunStatus.Active;

    // The current tab's entries (every page), in the order its pages show them, before the unique-legendary rule (ShopEntries,
    // RunEngineGolden.cs).
    private List<RunShopEntry> AllShopEntries(RunState state, RunShopTab tab)
    {
        var entries = new List<RunShopEntry>();
        RunShopOptions options = Definition.Remix.Shop;
        RunShopState shop = state?.Remix.Shop;
        if (shop == null) return entries;
        // remix 8.19: the smithy's, the camp's and the places' visits show their own tabs and nothing else.
        if (shop.Place != null || RunShopTabs.IsSmithy(tab) || RunShopTabs.IsCamp(tab) || RunShopTabs.IsPlace(tab))
            return shop.Place == null ? entries : RunPlaceIds.All.Contains(shop.Place) ? PlaceEntries(state, tab) : SmithyCampEntries(state, tab);
        // remix 8.7: an event's visit shows its choices and nothing else.
        if (shop.Event != null || tab == RunShopTab.Event) return shop.Event != null && tab == RunShopTab.Event ? EventEntries(state) : entries;
        // remix 8.6: the lab's tabs, when the visit has the lab; the shop's, unless the visit is the lab alone.
        if (RunShopTabs.IsLab(tab)) return LabEntries(state, tab);
        if (options == null || shop.NoShop) return entries;
        switch (tab)
        {
            case RunShopTab.Cards:
            case RunShopTab.Relics:
                foreach (RunShopItem item in shop.Items.Where(i => i.Tab == tab && !i.Sold))
                    entries.Add(new RunShopEntry { Tab = tab, Item = item, Card = item.Card, Price = item.Price, Currency = item.Currency });
                break;
            case RunShopTab.Affixes:
                RunAffixRules rules = AffixRules;
                IRunAffixCards cards = Admission.AffixCards;
                if (rules == null || cards == null) break;
                // Each affix for sale, then the deck cards that can take it (one option each): its fixed targets still in the
                // deck, or (a save from before the targets) every deck card. remix 8.15: it comes on a new copy of the card, so a
                // card that can be copied and can take it on a copy of its own, while no copy of it holds the affix (RunCopies.Taken).
                foreach (RunShopItem item in shop.Items.Where(i => i.Tab == tab && !i.Sold))
                    foreach (string card in AffixCandidates(state, item))
                    {
                        if (CanDuplicate(state, card) && rules.Allowed(cards, card, null, item.Affix, RunCopies.Taken(state, card)))
                            entries.Add(new RunShopEntry { Tab = tab, Item = item, Card = card, Price = item.Price, Currency = item.Currency });
                    }
                break;
            case RunShopTab.Remove:
                if (state.Deck.Count <= Admission.MinimumDeck(state.Class)) break;
                int price = options.RemovePrice(shop.Removals);
                // remix 8.15: one option per different copy, so the player picks which copy leaves.
                foreach (var copy in RunCopies.Kinds(state, Admission.Removable(state.Deck)))
                    entries.Add(new RunShopEntry { Tab = tab, Card = copy.Key, Copy = copy.Value, Price = price });
                break;
        }
        return entries;
    }

    // The page the offer shows, as entries (at most RunShopPages.Size of the tab).
    public List<RunShopEntry> ShopPage(RunState state)
    {
        RunShopState shop = state?.Remix.Shop;
        if (shop == null) return new List<RunShopEntry>();
        return Pages(state, shop.Tab).ElementAtOrDefault(shop.Page) ?? new List<RunShopEntry>();
    }

    public int ShopPages(RunState state) => state?.Remix.Shop == null ? 0 : Pages(state, state.Remix.Shop.Tab).Count;

    // A tab's entries page by page, RunShopPages.Size of them each. remix 8.56: a page of the library never mixes two rarities, also
    // after a card was bought; remix 8.68: nor one of the lab's craft.
    private List<List<RunShopEntry>> Pages(RunState state, RunShopTab tab)
    {
        int size = RunShopPages.Size(tab);
        var pages = new List<List<RunShopEntry>>();
        string shown = null;
        foreach (RunShopEntry entry in ShopEntries(state, tab))
        {
            string rarity = tab == RunShopTab.Library && !LibraryMixed || tab == RunShopTab.Craft ? RunLabOptions.RarityKey(RarityOf(entry.Card)) : null;
            if (pages.Count == 0 || pages[pages.Count - 1].Count >= size || rarity != shown) pages.Add(new List<RunShopEntry>());
            pages[pages.Count - 1].Add(entry);
            shown = rarity;
        }
        return pages;
    }

    // The tabs with something to show, in tab order.
    public List<RunShopTab> ShopTabs(RunState state) =>
        ((RunShopTab[])Enum.GetValues(typeof(RunShopTab))).Where(tab => ShopEntries(state, tab).Count > 0).ToList();

    // Shows a tab (its first page) or one page of it.
    public void ShopShow(RunState state, RunShopTab tab, int page = 0)
    {
        RequireShop(state);
        state.Remix.Shop.Tab = tab;
        state.Remix.Shop.Page = page;
        ShowShop(state);
    }

    // Shows the page that holds entry `index` of the tab (ShopEntries' order) and returns its place there (what Buy takes).
    public int ShopShowEntry(RunState state, RunShopTab tab, int index)
    {
        List<List<RunShopEntry>> pages = Pages(state, tab);
        int page = 0;
        while (page < pages.Count - 1 && index >= pages[page].Count) index -= pages[page++].Count;
        ShopShow(state, tab, page);
        return index;
    }

    // The page before (step -1) or after (step +1) the one on screen, on the tab on screen (the visit screens' page arrows).
    // Remix 13/12 stopped at the first and the last page; remix 8.37 (the user) goes round again: after the last page the first,
    // before the first the last (RunShopPages.Turn).
    public void ShopTurnPage(RunState state, int step)
    {
        RequireShop(state);
        state.Remix.Shop.Page = RunShopPages.Turn(state.Remix.Shop.Page, ShopPages(state), step);
        ShowShop(state);
    }

    // remix 8.47 (the user): a deck row clicked twice on the shop's Remove tab removes that card where it is listed, without
    // turning the page on screen: the card's page is bought from and the page on screen comes back (the last one when the
    // removal shortened the tab).
    public void ShopRemoveCard(RunState state, string card)
    {
        RequireShop(state);
        if (state.Remix.Shop.Tab != RunShopTab.Remove) throw new InvalidOperationException("The Remove tab is not on screen.");
        List<RunShopEntry> entries = ShopEntries(state, RunShopTab.Remove);
        int at = entries.FindIndex(e => e.Card == card);
        if (at < 0) throw new InvalidOperationException(card + " is not offered for removal.");
        int size = RunShopPages.Size(RunShopTab.Remove), keep = state.Remix.Shop.Page;
        state.Remix.Shop.Page = at / size;
        ShowShop(state);
        Buy(state, at % size);
        // The visit closed, or the tab left (nothing more to remove): the shop already shows what it shows now.
        if (!ShopOpen(state) || state.Remix.Shop == null || state.Remix.Shop.Tab != RunShopTab.Remove) return;
        int pages = RunShopPages.Count(ShopEntries(state, RunShopTab.Remove).Count, size);
        state.Remix.Shop.Page = Math.Max(0, Math.Min(keep, pages - 1));
        ShowShop(state);
    }

    public bool CanAfford(RunState state, int index)
    {
        if (!ShopOpen(state)) return false;
        var page = ShopPage(state);
        return index >= 0 && index < page.Count && (page[index].Earn || Balance(state, page[index].Currency) >= page[index].Price);
    }

    // Buys option `index` of the page on screen: pays, then the item becomes its run reward. The shop stays open.
    public void Buy(RunState state, int index)
    {
        RequireShop(state);
        var page = ShopPage(state);
        if (index < 0 || index >= page.Count) throw new ArgumentOutOfRangeException(nameof(index));
        RunShopEntry entry = page[index];
        int balance = Balance(state, entry.Currency);
        if (!entry.Earn && balance < entry.Price) throw new InvalidOperationException("Not enough " + entry.Currency + ": " + balance + " of " + entry.Price + ".");
        RunAffixRules rules = AffixRules;
        IRunAffixCards cards = Admission.AffixCards;
        switch (entry.Tab)
        {
            case RunShopTab.Cards:
                // A card pick: the card joins the deck as a new copy with its affixes (remix 8.15: that copy only), a golden one as
                // a golden copy (its affixes in their "+" version).
                if (!Admission.CanPlay(entry.Card)) throw new InvalidOperationException("Shop card refused: " + entry.Card);
                AddCard(state, entry.Card, NewCopyAffixes(state, entry.Card, RunShopPages.Pack(entry.Item.Affixes)), entry.Item.Golden && !GoldenCardsOff);
                entry.Item.Sold = true;
                break;
            case RunShopTab.Affixes:
                // remix 8.15: the purchase brings one more copy of the chosen deck card, and the affix is that new copy's (the
                // copies the deck had keep theirs), a step toward a triple merge.
                if (entry.Item.Targets.Count > 0 && !entry.Item.Targets.Contains(entry.Card))
                    throw new InvalidOperationException("Affix " + entry.Item.Affix + " is not offered for " + entry.Card + ".");
                if (rules == null || cards == null || !CanDuplicate(state, entry.Card) || !rules.Allowed(cards, entry.Card, null, entry.Item.Affix, RunCopies.Taken(state, entry.Card)))
                    throw new InvalidOperationException("Affix " + entry.Item.Affix + " cannot join " + entry.Card + ".");
                RunCopies.Add(state, entry.Card, new[] { entry.Item.Affix });
                entry.Item.Sold = true;
                break;
            case RunShopTab.Remove:
                // A card removal: the copy the option shows leaves the deck.
                RunCopies.Remove(state, entry.Card, entry.Copy);
                state.Remix.Shop.Removals++;
                break;
            case RunShopTab.Relics:
                // A passive treasure.
                state.Passives.Add(entry.Card);
                entry.Item.Sold = true;
                break;
            case RunShopTab.Event:
                // remix 8.7: an event's choice.
                BuyEvent(state, entry);
                break;
            case RunShopTab.Golden:
            case RunShopTab.Innate:
            case RunShopTab.Lighten:
            case RunShopTab.CampRemove:
            case RunShopTab.CampPower:
            case RunShopTab.CampDiscount:
                // remix 8.19: the smithy's jobs and the camp's choices.
                BuySmithyOrCamp(state, entry);
                break;
            default:
                // remix 8.19: a place's option; remix 8.6: the lab (craft, disenchant, duplicate).
                if (RunShopTabs.IsPlace(entry.Tab)) BuyPlace(state, entry);
                else BuyLab(state, entry);
                break;
        }
        if (entry.Earn) state.Remix.Earn(entry.Currency, entry.Price);
        else Pay(state, entry.Currency, entry.Price);
        Merge(state);
        if (entry.Item?.Sold == true) Restock(state, entry.Item);
        ShowShop(state);
    }

    // remix 8.68 (the user: buying a common moved a rare into its place; "it should offer another one of that rarity"): a card
    // bought from the shop, the lab's craft or the library gives its place to another of its rarity that the visit has not shown,
    // and the others stay where they are. None left: the rarity shows one less. The sold item goes last, so it is not shown again.
    private void Restock(RunState state, RunShopItem sold)
    {
        RunShopState shop = state.Remix.Shop;
        if (shop == null || sold.Card == null || sold.Tab != RunShopTab.Cards && sold.Tab != RunShopTab.Craft && sold.Tab != RunShopTab.Library) return;
        int at = shop.Items.IndexOf(sold);
        if (at < 0) return;
        string rarity = RunLabOptions.RarityKey(RarityOf(sold.Card));
        var shown = shop.Items.Where(i => i.Tab == sold.Tab).Select(i => i.Card).ToList();
        int place = shop.Items.Take(at).Count(i => i.Tab == sold.Tab && !i.Sold && RunLabOptions.RarityKey(RarityOf(i.Card)) == rarity);
        List<RunShopItem> fresh = (sold.Tab == RunShopTab.Library ? LibraryStock(state, Draw(state, PlaceDraw), rarity)
            : sold.Tab == RunShopTab.Craft ? LabStock(state, LabRules, Draw(state, ShopDraw), rarity, shown)
            : Stock(state, Definition.Remix.Shop, Draw(state, ShopDraw), rarity, shown)).Where(i => !shown.Contains(i.Card)).ToList();
        shop.Items.RemoveAt(at);
        shop.Items.Add(sold);
        // The library deals a page by its places (the archetype, a tool, one strong alone): the same place comes back.
        if (fresh.Count > 0) shop.Items.Insert(at, fresh[sold.Tab == RunShopTab.Library ? Math.Min(place, fresh.Count - 1) : 0]);
    }

    private void RequireShop(RunState state)
    {
        RequireBetweenFights(state);
        if (!ShopOpen(state) || state.Remix.Shop == null) throw new InvalidOperationException("The shop is not open.");
    }

    // remix 8.18: the visit test (RunVisitSample, an in-memory run never saved) opens a shop or lab visit as its map node would.
    // remix 8.19: or a place.
    public void OpenVisitForTest(RunState state, RunRewardKind kind)
    {
        if (state == null) throw new ArgumentNullException(nameof(state));
        // remix 8.19: the smithy, the camp and the places too.
        string place = RunPlaceIds.Of(kind);
        state.Offer = kind == RunRewardKind.Smithy || kind == RunRewardKind.Camp ? OpenSmithyOrCamp(state, kind) : place != null ? OpenPlace(state, place) : OpenShop(state, kind);
    }

    // Opens a visit: draws the stock (one draw of the run's sequence) and shows the first tab with something in it.
    // remix 8.6: kind is the reward that opens it, "shop" or "lab"; the other one, pending in the same round, joins this visit
    // (one store, the shop's tabs and the lab's). A reroll (the store on screen) keeps the visit's parts and its counts.
    private RunOffer OpenShop(RunState state, RunRewardKind kind = RunRewardKind.Shop)
    {
        RunShopOptions options = Definition.Remix.Shop;
        RunLabOptions lab = Definition.Remix.Lab;
        var offer = new RunOffer { Kind = RunRewardKind.Shop };
        bool reroll = state.Offer?.Kind == RunRewardKind.Shop && state.Remix.Shop != null && state.Remix.Shop.Visit > 0;
        bool hasShop, hasLab;
        if (reroll) { hasShop = !state.Remix.Shop.NoShop; hasLab = state.Remix.Shop.Lab; }
        else
        {
            RunRewardKind other = kind == RunRewardKind.Lab ? RunRewardKind.Shop : RunRewardKind.Lab;
            bool joins = state.PendingRewards.Remove(other);
            hasShop = options != null && (kind == RunRewardKind.Shop || joins);
            hasLab = lab != null && (kind == RunRewardKind.Lab || joins);
        }
        hasShop &= options != null;
        hasLab &= lab != null;
        if (!hasShop && !hasLab) return offer;
        RunShopState shop = state.Remix.Shop ?? (state.Remix.Shop = new RunShopState());
        shop.Visit = Math.Max(1, state.BossesDefeated);
        shop.NoShop = !hasShop;
        shop.Lab = hasLab;
        if (!reroll) { shop.Crafted = 0; shop.Disenchanted = 0; }
        Random random = Draw(state, ShopDraw);
        shop.Items = hasShop ? Stock(state, options, random) : new List<RunShopItem>();
        if (hasLab) { shop.Items.AddRange(LabStock(state, lab, random)); DealCards(state, RunShopTab.Duplicate); }
        shop.Tab = RunShopTab.Cards;
        shop.Page = 0;
        var tabs = ShopTabs(state);
        if (tabs.Count == 0) { CloseShop(state); return offer; }
        shop.Tab = tabs[0];
        offer.Options = Options(state, ShopPage(state));
        return offer;
    }

    // The offer shows the current page again; a tab with nothing left gives way to the next one with something, and a shop
    // with nothing left closes (the run moves on, as a skip).
    private void ShowShop(RunState state)
    {
        RunShopState shop = state.Remix.Shop;
        var tabs = ShopTabs(state);
        if (tabs.Count == 0)
        {
            CloseShop(state);
            state.Offer = null;
            Advance(state);
            return;
        }
        if (!tabs.Contains(shop.Tab)) { shop.Tab = tabs.FirstOrDefault(t => t > shop.Tab); if (!tabs.Contains(shop.Tab)) shop.Tab = tabs[0]; shop.Page = 0; }
        int pages = ShopPages(state);
        if (shop.Page >= pages) shop.Page = Math.Max(0, pages - 1);
        // The same visit: a tab, a page or a purchase keeps the rerolls the visit took (RunDefinition.RerollsPerOffer).
        int rerolls = state.Offer?.Kind == RunRewardKind.Shop ? state.Offer.Rerolls : 0;
        state.Offer = new RunOffer { Kind = RunRewardKind.Shop, Options = Options(state, ShopPage(state)), Rerolls = rerolls };
    }

    // Leaving drops the visit's stock; the removal count stays for the run.
    private static void CloseShop(RunState state)
    {
        RunShopState shop = state.Remix.Shop;
        if (shop == null) return;
        shop.Visit = 0;
        shop.Items.Clear();
        shop.Tab = RunShopTab.Cards;
        shop.Page = 0;
        shop.Lab = false;
        shop.NoShop = false;
        shop.Crafted = 0;
        shop.Disenchanted = 0;
        shop.Event = null;
        shop.EventCard = null;
        shop.EventTarget = null;
        shop.Place = null;
        shop.Jobs = 0;
        if (shop.IsEmpty) state.Remix.Shop = null;
    }

    private static List<RunOption> Options(RunState state, IEnumerable<RunShopEntry> page) => page.Select(e => new RunOption {
        Cards = { e.Card },
        Affixes = RunShopPages.Pack(EntryAffixes(state, e)) is string packed ? new List<string> { packed } : null,
    }).ToList();

    // remix 8.15, for the screens: the affixes the option's card shows. A card sold or an affix's new copy: what that new copy
    // holds; an option about a deck copy (removal, disenchant, duplicate, the mirror, the fountain): that copy's own
    // (RunCopies.AffixesOf); an event's choice: the affix it puts on its card.
    public static IReadOnlyList<string> EntryAffixes(RunState state, RunShopEntry e)
    {
        if (e == null) return new string[0];
        if (e.Tab == RunShopTab.Cards) return e.Item.Affixes;
        if (e.Tab == RunShopTab.Affixes) return new[] { e.Item.Affix };
        // An event's choice that puts an affix on its card shows it; one about a deck copy (the mirror, the fountain) shows the copy's.
        if (e.Tab == RunShopTab.Event && EventAffixes(e)?.FirstOrDefault() is string shown) return RunShopPages.Unpack(shown);
        // remix 8.19: the smithy's option shows the copy as the job leaves it (golden with its rolls, or with its new mark).
        if (e.Tab == RunShopTab.Golden && e.Item != null) return e.Item.Affixes;
        if ((e.Tab == RunShopTab.Innate || e.Tab == RunShopTab.Lighten) && state != null)
            return RunCopies.AffixesOf(state, e.Card, e.Copy).Concat(new[] { e.Tab == RunShopTab.Innate ? RunPlaces.Innate : RunPlaces.Lightened }).ToList();
        // remix 8.19: a place's card shows the affixes it comes with; an upgrade, an innkeeper's affix or a transfer the affix it gives.
        if (RunShopTabs.IsPlace(e.Tab) && e.Item != null)
            return e.Choice == RunPlaceChoices.Card ? e.Item.Affixes
                : e.Choice == RunPlaceChoices.Affix || e.Choice == RunPlaceChoices.Transfer ? new[] { e.Item.Affix } : (IReadOnlyList<string>)new string[0];
        return e.Copy >= 0 && state != null ? RunCopies.AffixesOf(state, e.Card, e.Copy) : (IReadOnlyList<string>)new string[0];
    }

    // remix 8.15, for the screens: whether the option's card is golden (a golden card sold, a golden deck copy). remix 8.43: a
    // duplicate shows the copy it makes, which never comes golden (RunCopies.AddCopyOf).
    public static bool EntryGolden(RunState state, RunShopEntry e) =>
        e != null && e.Tab != RunShopTab.Duplicate && e.Choice != RunEventChoices.Duplicate && (e.Tab == RunShopTab.Cards || e.Tab == RunShopTab.Golden ? e.Item?.Golden == true : e.Copy >= 0 && state != null && RunCopies.IsGolden(state, e.Card, e.Copy));

    // remix 8.7: the affix an event's choice puts on its card shows on it (a boss card's packed, as a shop card's).
    private static List<string> EventAffixes(RunShopEntry e)
    {
        if (e.Item == null) return null;
        string shown = e.Choice == RunEventChoices.Affix || e.Choice == RunEventChoices.Temper ? e.Item.Affix
            : e.Choice == RunEventChoices.Upgrade ? e.Item.Target
            : e.Choice == RunEventChoices.Card ? RunShopPages.Pack(e.Item.Affixes) : null;
        return shown == null ? null : new List<string> { shown };
    }

    // The deck cards an affix for sale may go to, before the affix rules: its fixed targets still in the deck, in their order;
    // with none fixed (a save from before remix 8.10), every deck card.
    private List<string> AffixCandidates(RunState state, RunShopItem item)
    {
        var deck = Admission.Removable(state.Deck);
        return item.Targets.Count == 0 ? deck : item.Targets.Where(deck.Contains).Distinct().ToList();
    }

    // The card the affix was rolled for, then up to MaxAffixTargets - 1 other deck cards that can take it, drawn from a
    // generator of their own (the run's seed, the draw step, the affix), never from the stock's.
    private List<string> AffixTargets(RunState state, string rolledFor, string affix, IReadOnlyList<string> deck)
    {
        RunAffixRules rules = AffixRules;
        IRunAffixCards cards = Admission.AffixCards;
        var targets = new List<string> { rolledFor };
        var others = deck.Distinct().Where(c => c != rolledFor && rules.Allowed(cards, c, null, affix, RunCopies.Taken(state, c))).ToList();
        var random = new Random(StableSeed.Derive(state.Seed, state.Step, AffixTargetsDraw, RunRemixOptions.Hash(affix)));
        while (targets.Count < RunShopItem.MaxAffixTargets && others.Count > 0)
        {
            int at = random.Next(others.Count);
            targets.Add(others[at]);
            others.RemoveAt(at);
        }
        return targets;
    }

    // only: one card of that rarity alone, none of `not` (Restock).
    private List<RunShopItem> Stock(RunState state, RunShopOptions options, Random random, string only = null, ICollection<string> not = null)
    {
        var items = new List<RunShopItem>();
        RunAffixRules rules = AffixRules;
        IRunAffixCards cards = Admission.AffixCards;
        int round = Math.Max(1, state.BossesDefeated);
        string TierOf(string card, string affix) => rules == null || cards == null ? null : rules.TierOf(cards.TypeOf(card), affix);

        // Cards: drawn as a card pick draws (class share included), any card of the class's pool.
        // remix 8.31: and the deck's archetypes (RunEngineArchetypes.cs, weighting only: the shop steers nothing).
        // remix 8.56: only the class's and neutral cards (other classes' are the library's; 8.39 sold them here too), and once the deck
        // builds an archetype, the neutral ones are that archetype's and the counter is pushed to it (Pushed).
        RunDeckProfile profile = ArchetypeProfile(state);
        Func<string, bool> ofClass = OfClass(state);
        List<string> pool = OfferPool(state, With(Admission.PickPool(state.Class), OpenNeutrals(state, profile)), ClassOf(state), need: options.Cards);
        Func<List<string>, int, List<string>> Draw(Func<string, int> weight) => (from, count) => Slots(from, count, random, weight, ofClass, Definition.Remix.ClassShare ?? 0);
        if (Pushes(profile) && cards is IRunCardClasses classes)
            pool = pool.Where(card => classes.ClassOf(card) != "NEUTRAL" || profile.InDominantArchetype(card)).ToList();
        if (only != null) pool = pool.Where(card => RunLabOptions.RarityKey(RarityOf(card)) == only && !not.Contains(card)).ToList();
        foreach (string card in only != null ? Draw(Leaning(profile))(pool, 1) : Pushes(profile) ? Pushed(profile, pool, options.Cards, Draw(Leaning(profile)), Draw(null)) : Draw(Leaning(profile))(pool, options.Cards))
        {
            var item = new RunShopItem { Tab = RunShopTab.Cards, Card = card };
            if (rules != null && cards != null)
            {
                int count = 1 + Weighted(options.AffixCounts.ToList(), random);
                // remix 8.15: the card comes as a new copy, so its affixes are its own, never one a copy of the card holds nor
                // twice the same (RunCopies.Taken).
                var carried = new List<string>();
                var taken = RunCopies.Taken(state, card);
                for (int i = 0; i < count; i++)
                {
                    string affix = rules.Roll(cards, card, carried, state.Deck, random, round, force: true, taken: taken);
                    if (affix == null) break;
                    carried.Add(affix);
                    taken.Add(affix);
                    item.Affixes.Add(affix);
                }
            }
            // remix 8.32: drawn as before, golden only while the run makes golden cards (GoldenCardsOff).
            item.Golden = Definition.Remix.TripleMerge && cards != null && cards.TypeOf(card) == "MINION" && random.Next(100) < options.GoldenChance && !GoldenCardsOff;
            string rarity = (cards as IRunCardRarity)?.RarityOf(card);
            item.Price = options.RarityPrice(rarity == "FREE" ? "COMMON" : rarity) + item.Affixes.Sum(a => options.TierPrice(TierOf(card, a)))
                + (item.Golden ? options.Golden : 0);
            items.Add(item);
        }

        if (only != null) return items;

        // Affixes: each rolled for a deck card that can take it on a new copy (so it has at least one card to go to), all different.
        var deck = Admission.Removable(state.Deck);
        if (rules != null && cards != null && deck.Count > 0)
            for (int tries = 0; tries < options.Affixes * 4 && items.Count(i => i.Tab == RunShopTab.Affixes) < options.Affixes; tries++)
            {
                string card = deck[random.Next(deck.Count)];
                string affix = rules.Roll(cards, card, null, state.Deck, random, round, force: true, taken: RunCopies.Taken(state, card));
                if (affix == null || items.Any(i => i.Affix == affix)) continue;
                items.Add(new RunShopItem { Tab = RunShopTab.Affixes, Affix = affix, Price = options.TierPrice(TierOf(card, affix)) + options.AffixExtra,
                    Targets = AffixTargets(state, card, affix, deck) });
            }

        // Relics: passive treasures the run does not hold, as a passive treasure offer draws them.
        // remix 8.44 ("fightsOnly"): relics come only from fights, so the shop sells none.
        var relics = Definition.Relics.FightsOnly ? new List<string>()
            : Definition.PassiveTreasures.Where(t => Admission.PassiveTreasures.Contains(t) && !state.Passives.Contains(t)).ToList();
        foreach (string relic in Take(relics, options.Relics, random))
            items.Add(new RunShopItem { Tab = RunShopTab.Relics, Card = relic, Price = options.Relic });
        return items;
    }
}
