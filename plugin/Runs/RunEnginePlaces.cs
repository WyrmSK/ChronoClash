using System;
using System.Collections.Generic;
using System.Linq;

// remix 8.19: the map's places (RunPlaces.cs) on the run's store (RunEngineShop.cs). A place opens as the shop does: its stock is one
// draw of the run's sequence when it opens, its pages are rebuilt from it; Buy pays (gold, or the black market's curses, max Health
// or pacts: Pay) and the visit stays open until the player leaves or nothing is left.
public sealed partial class RunEngine
{
    private const long PlaceDraw = 0x504C4345;

    // The smithy, the camp (RunEngineSmithy.cs) or a place is on screen.
    public bool PlaceOpen(RunState state) => ShopOpen(state) && state.Remix.Shop?.Place != null;

    // Whether the definition has the place (RunPlaceIds); the map offers it through MapVisitKinds.
    public bool HasPlace(string place) => Definition.Remix.Places.Has(place);

    // ---- The sanctuary's blessing on the next fights.

    // The blessing the next fight plays with (RunBlessings), or null.
    public string Blessing(RunState state) =>
        state?.Remix.Blessing != null && state.Remix.BlessingFights > 0 && Array.IndexOf(RunBlessings.All, state.Remix.Blessing) >= 0 ? state.Remix.Blessing : null;

    private int BlessingHealth(RunState state) => Blessing(state) == RunBlessings.Health ? Definition.Remix.Places.Sanctuary?.Health ?? 5 : 0;

    // A won fight uses up one of the blessing's fights.
    private static void SpendBlessing(RunState state)
    {
        if (state.Remix.BlessingFights > 0) state.Remix.BlessingFights--;
        if (state.Remix.BlessingFights == 0) state.Remix.Blessing = null;
    }

    // The black market's pacts: each makes every boss start with one more mana crystal (at most 10).
    private static int PactMana(RunState state, int mana) => Math.Min(10, mana + Math.Max(0, state.Remix.Pacts));

    // ---- The black market's prices that are not gold.

    private IReadOnlyList<string> CurseCards => Definition.Remix.Places.Market?.Curses ?? new[] { "LOE_007t" };

    public bool IsCurse(string card) => card != null && CurseCards.Contains(card);

    public int Curses(RunState state) => state.Deck.Count(IsCurse);

    // The balance of a place's price that is not money (RunPlaceCurrency), or null for the wallet's currencies.
    private int? PlaceBalance(RunState state, string currency)
    {
        if (!RunPlaceCurrency.IsDark(currency)) return null;
        RunMarketOptions market = Definition.Remix.Places.Market;
        if (market == null) return 0;
        switch (currency)
        {
            case RunPlaceCurrency.Curse: return Math.Max(0, market.MaxCurses - Curses(state));
            case RunPlaceCurrency.Health: return Math.Max(0, PlayerHealth(state) - BlessingHealth(state) - market.MinHealth);
            default: return Math.Max(0, market.MaxPacts - state.Remix.Pacts);
        }
    }

    // Pays a purchase: the wallet's money, or the black market's price.
    private void Pay(RunState state, string currency, int price)
    {
        switch (currency)
        {
            case RunPlaceCurrency.Curse:
                var curses = CurseCards.Where(Admission.CanPlay).ToList();
                if (curses.Count == 0) throw new InvalidOperationException("No curse the run can play.");
                for (int i = 0; i < price; i++) RunCopies.Add(state, curses[Curses(state) % curses.Count]);
                break;
            case RunPlaceCurrency.Health: state.Remix.Health -= price; break;
            case RunPlaceCurrency.Pact: state.Remix.Pacts += price; break;
            default: state.Remix.Spend(currency, price); break;
        }
    }

    // ---- Opening a place.

    private RunOffer OpenPlace(RunState state, string place)
    {
        var offer = new RunOffer { Kind = RunRewardKind.Shop };
        if (!Definition.Remix.Places.Has(place)) return offer;
        Random random = Draw(state, PlaceDraw);
        List<RunShopItem> items;
        switch (place)
        {
            case RunPlaceIds.Market: items = MarketStock(state, random); break;
            case RunPlaceIds.Library: items = LibraryStock(state, random); break;
            case RunPlaceIds.Tavern: items = TavernStock(state, random); break;
            default: items = SanctuaryStock(state, random); break;
        }
        RunShopState shop = state.Remix.Shop ?? (state.Remix.Shop = new RunShopState());
        shop.Visit = Math.Max(1, state.BossesDefeated);
        shop.Place = place;
        shop.NoShop = true;
        shop.Lab = false;
        shop.Event = null;
        shop.Crafted = 0;
        shop.Disenchanted = 0;
        shop.Items = items;
        shop.Page = 0;
        var tabs = ShopTabs(state);
        if (tabs.Count == 0) { CloseShop(state); return offer; }
        shop.Tab = tabs[0];
        offer.Options = Options(state, ShopPage(state));
        return offer;
    }

    // The deck cards a place may name: never a treasure, never a curse.
    private List<string> PlaceDeck(RunState state) => DeckCards(state).Where(c => !IsCurse(c)).ToList();

    // remix 8.44 ("fightsOnly"): relics come only from fights, so the black market sells none.
    private List<string> FreeRelics(RunState state, ICollection<string> taken) => Definition.Relics.FightsOnly ? new List<string>() :
        Definition.PassiveTreasures.Where(t => Admission.PassiveTreasures.Contains(t) && !state.Passives.Contains(t) && !taken.Contains(t)).ToList();

    // Up to `count` affixes for a new copy of the card, rolled as the shop's cards roll them (late rounds' weights for `round`).
    private List<string> NewAffixes(RunState state, string card, int count, int round, Random random)
    {
        var affixes = new List<string>();
        RunAffixRules rules = AffixRules;
        IRunAffixCards cards = Admission.AffixCards;
        if (rules == null || cards == null) return affixes;
        var taken = RunCopies.Taken(state, card);
        for (int i = 0; i < count; i++)
        {
            string affix = rules.Roll(cards, card, affixes, state.Deck, random, round, force: true, taken: taken);
            if (affix == null) break;
            affixes.Add(affix);
            taken.Add(affix);
        }
        return affixes;
    }

    private int TierPrice(string card, IEnumerable<string> affixes)
    {
        RunShopOptions shop = Definition.Remix.Shop;
        RunAffixRules rules = AffixRules;
        IRunAffixCards cards = Admission.AffixCards;
        if (shop == null || rules == null || cards == null) return 0;
        return affixes.Sum(a => shop.TierPrice(rules.TierOf(cards.TypeOf(card), a)));
    }

    // ---- The black market.

    // Cards of other classes: every other class's pools, the cards that a deck of the run's class could not hold.
    public List<string> OtherClassCards(RunState state) =>
        Admission.Classes.Where(c => c != state.Class).OrderBy(c => c, StringComparer.Ordinal).SelectMany(c => Admission.PickPool(c))
            .Distinct(StringComparer.Ordinal).Where(id => Admission.CanPlay(id) && FromAnotherClass(id, state.Class)).ToList();

    private bool FromAnotherClass(string card, string cls)
    {
        if (Admission.AffixCards is IRunCardDeckClass deck) return deck.FromAnotherClass(card, cls);
        string own = (Admission.AffixCards as IRunCardClasses)?.ClassOf(card);
        return own != null && own != cls && own != "NEUTRAL";
    }

    private static readonly string[] StrongRarities = { "EPIC", "LEGENDARY" };

    private List<RunShopItem> MarketStock(RunState state, Random random)
    {
        RunMarketOptions market = Definition.Remix.Places.Market;
        var items = new List<RunShopItem>();
        int late = Math.Max(Math.Max(1, state.BossesDefeated), Definition.Rounds.Count - 1);
        var others = Addable(state, OtherClassCards(state));
        var strong = Addable(state, Admission.PickPool(state.Class).Where(c => Admission.CanPlay(c) && Array.IndexOf(StrongRarities, RunLabOptions.RarityKey(RarityOf(c))) >= 0).ToList());
        var used = new HashSet<string>(StringComparer.Ordinal);
        string Pick(List<string> pool)
        {
            var left = pool.Where(c => !used.Contains(c)).ToList();
            string card = Take(left, 1, random).FirstOrDefault();
            if (card != null) used.Add(card);
            return card;
        }
        RunShopItem CardItem(RunShopTab tab, string currency, List<string> pool, int affixes, int price)
        {
            string card = Pick(pool);
            if (card == null) return null;
            var item = new RunShopItem { Tab = tab, Choice = RunPlaceChoices.Card, Card = card, Currency = currency, Price = price };
            item.Affixes.AddRange(NewAffixes(state, card, affixes, late, random));
            return item;
        }
        RunShopItem RelicItem(RunShopTab tab, string currency, int price)
        {
            string relic = Take(FreeRelics(state, used), 1, random).FirstOrDefault();
            if (relic == null) return null;
            used.Add(relic);
            return new RunShopItem { Tab = tab, Choice = RunPlaceChoices.Relic, Card = relic, Currency = currency, Price = price };
        }
        RunShopItem Upgrade(RunShopTab tab, string currency, int price)
        {
            RunAffixRules rules = AffixRules;
            IRunAffixCards cards = Admission.AffixCards;
            if (rules == null || cards == null) return null;
            // The strongest tier the card can roll (a definition without legendary pools upgrades to its epic ones).
            var tiers = rules.Tiers.Select(t => t.Key).Reverse().ToList();
            foreach (string card in PlaceDeck(state).Where(c => !used.Contains(c)).OrderBy(_ => random.Next()).ToList())
                foreach (string tier in tiers)
                {
                    string affix = rules.Roll(cards, card, CopyHeld(state, card), state.Deck, random, late, tier, force: true, taken: RunCopies.Taken(state, card));
                    if (affix == null) continue;
                    used.Add(card);
                    return new RunShopItem { Tab = tab, Choice = RunPlaceChoices.Affix, Card = card, Affix = affix, Currency = currency, Price = price };
                }
            return null;
        }
        void Add(RunShopItem item) { if (item != null) items.Add(item); }

        if (CurseCards.Any(Admission.CanPlay) && market.MaxCurses > 0)
        {
            Add(CardItem(RunShopTab.MarketCurse, RunPlaceCurrency.Curse, others, market.Affixes, market.CurseCard));
            Add(CardItem(RunShopTab.MarketCurse, RunPlaceCurrency.Curse, strong, market.StrongAffixes, market.CurseCard));
            Add(RelicItem(RunShopTab.MarketCurse, RunPlaceCurrency.Curse, market.CurseRelic));
        }
        Add(CardItem(RunShopTab.MarketBlood, RunPlaceCurrency.Health, others, market.Affixes, market.HealthCard));
        Add(Upgrade(RunShopTab.MarketBlood, RunPlaceCurrency.Health, market.HealthUpgrade));
        Add(RelicItem(RunShopTab.MarketBlood, RunPlaceCurrency.Health, market.HealthRelic));
        if (market.MaxPacts > 0)
        {
            Add(CardItem(RunShopTab.MarketPact, RunPlaceCurrency.Pact, others, market.StrongAffixes, market.PactCard));
            Add(CardItem(RunShopTab.MarketPact, RunPlaceCurrency.Pact, strong, market.StrongAffixes, market.PactCard));
            Add(Upgrade(RunShopTab.MarketPact, RunPlaceCurrency.Pact, market.PactUpgrade));
        }
        return items;
    }

    // ---- The forbidden library.

    // The library's cards for the run (remix 8.56; 13/12 to 8.55: the other classes' legendaries alone): what the other classes' pools
    // hold of their own, common to legendary, that works away from its class and for the run's (OtherClassPool); never a neutral card
    // or one of the run's class, one past its copies (MayOffer: a legendary the deck holds) or one the run passed over lately (Resting).
    public List<string> LibraryCards(RunState state) =>
        Definition.Remix.Places.Library == null ? new List<string>() : OtherClassPool(state.Class).SelectMany(p => p.Value)
            .Where(card => MayOffer(state, card) && !Resting(state, card) && !(IsLegendary(card) && state.Deck.Contains(card))).ToList();

    // Up to `count` of the cards, spread over their classes: the classes come in a random order and each gives one card per pass.
    private List<string> LibraryDraw(IReadOnlyList<string> cards, int count, Random random)
    {
        var classes = Admission.AffixCards as IRunCardClasses;
        var groups = cards.GroupBy(card => classes?.ClassOf(card) ?? "", StringComparer.Ordinal).OrderBy(g => g.Key, StringComparer.Ordinal).Select(g => g.ToList()).ToList();
        var order = Take(groups, groups.Count, random).Select(g => Take(g, g.Count, random)).ToList();
        var drawn = new List<string>();
        for (int pass = 0; drawn.Count < count && order.Any(g => g.Count > pass); pass++)
            foreach (var group in order)
                if (drawn.Count < count && group.Count > pass) drawn.Add(group[pass]);
        return drawn;
    }

    // A visit's stock: PerRarity cards of each rarity, a page each, as the lab's craft stock. Once the deck builds an archetype they
    // are pushed to it and one is a surprise (Pushed; with the offers' bag, LibraryPages); before, they are spread over the classes. only: one rarity's alone (a
    // sold card's place); then, and again (RerollStock), none the visit has shown.
    private List<RunShopItem> LibraryStock(RunState state, Random random, string only = null, bool again = false)
    {
        RunLibraryOptions library = Definition.Remix.Places.Library;
        var items = new List<RunShopItem>();
        int round = Math.Max(1, state.BossesDefeated);
        RunDeckProfile profile = ArchetypeProfile(state);
        var shown = only == null && !again ? new List<string>() : state.Remix.Shop.Items.Where(i => i.Tab == RunShopTab.Library).Select(i => i.Card).ToList();
        var byRarity = LibraryCards(state).Where(card => !shown.Contains(card)).ToLookup(card => RunLabOptions.RarityKey(RarityOf(card)), StringComparer.Ordinal);
        var pages = LibraryPages(state, profile, random);
        // Balance: the mixed counter draws from every rarity at once, a page at a time.
        if (library.Mixed > 0 && only == null)
        {
            var left = byRarity.SelectMany(g => g).ToList();
            while (items.Count < library.Mixed)
            {
                int count = Math.Min(RunShopPages.PerPage, library.Mixed - items.Count);
                var page = pages != null ? pages(left, count) : Pushes(profile) ? Pushed(profile, left, count, (cards, n) => Take(cards, n, random, Leaning(profile)), (cards, n) => LibraryDraw(cards, n, random))
                    : LibraryDraw(left, count, random);
                if (page.Count == 0) break;
                foreach (string card in page) items.Add(LibraryItem(state, library, card, round, random));
                left.RemoveAll(page.Contains);
            }
            return items;
        }
        foreach (string rarity in RunLabOptions.Rarities.Where(r => only == null || r == only))
        {
            List<string> Spread(List<string> cards, int count) => LibraryDraw(cards, count, random);
            var pool = byRarity[rarity].ToList();
            var drawn = pages != null ? pages(pool, library.PerRarity) : Pushes(profile) ? Pushed(profile, pool, library.PerRarity, (cards, count) => Take(cards, count, random, Leaning(profile)), Spread)
                : Spread(pool, library.PerRarity);
            foreach (string card in drawn) items.Add(LibraryItem(state, library, card, round, random));
        }
        return items;
    }

    private RunShopItem LibraryItem(RunState state, RunLibraryOptions library, string card, int round, Random random)
    {
        var item = new RunShopItem { Tab = RunShopTab.Library, Choice = RunPlaceChoices.Card, Card = card };
        item.Affixes.AddRange(NewAffixes(state, card, library.Affixes, round, random));
        item.Price = library.RarityPrice(RunLabOptions.RarityKey(RarityOf(card))) + TierPrice(card, item.Affixes);
        return item;
    }

    // Whether the library's counter mixes the rarities (no page nor button per rarity).
    public bool LibraryMixed => Definition.Remix.Places.Library?.Mixed > 0;

    // ---- The tavern.

    private static readonly string[] PrizeRarities = { "RARE", "EPIC", "LEGENDARY" };

    // remix 8.39 (the user: the gambler was useless, golden cards are off and gold is plentiful): what a won bet's card may be. A
    // rare, epic or legendary card of the class's pools (the class's or neutral, never another class's) the engine plays, one the
    // deck does not hold while there is one; of those, the ones that fit the deck's archetype (RunDeckProfile.Bonus above 0) while
    // there are any. Never a legendary the deck holds while the run makes no golden cards.
    public List<string> GamblePrizes(RunState state)
    {
        var pool = Addable(state, Admission.PickPool(state.Class).Where(c => Admission.CanPlay(c) && !FromAnotherClass(c, state.Class)
            && Array.IndexOf(PrizeRarities, RunLabOptions.RarityKey(RarityOf(c))) >= 0).Distinct(StringComparer.Ordinal).ToList());
        var fresh = pool.Where(c => !state.Deck.Contains(c)).ToList();
        if (fresh.Count > 0) pool = fresh;
        RunDeckProfile profile = ArchetypeProfile(state);
        var fit = profile == null ? new List<string>() : pool.Where(profile.Fits).ToList();
        return fit.Count > 0 ? fit : pool;
    }

    private List<RunShopItem> TavernStock(RunState state, Random random)
    {
        RunTavernOptions tavern = Definition.Remix.Places.Tavern;
        IRunAffixCards cards = Admission.AffixCards;
        RunAffixRules rules = AffixRules;
        var items = new List<RunShopItem>();
        int round = Math.Max(1, state.BossesDefeated);
        // The gambler: the stake and twice it, each outcome drawn now (as the 8.7 event's): the stake doubled, nothing, or (remix
        // 8.39) a card for the deck drawn by the deck's leaning (GamblePrizes), in the bet's Affix.
        if (Admission.CanShow(tavern.Gambler))
        {
            var prizes = cards != null ? GamblePrizes(state) : new List<string>();
            Func<string, int> leaning = Leaning(ArchetypeProfile(state));
            foreach (int stake in new[] { tavern.Stake, tavern.Stake * 2 })
            {
                var weights = new List<int> { tavern.DoubleWeight, tavern.NothingWeight, prizes.Count > 0 ? tavern.CardWeight : 0 };
                int outcome = Weighted(weights, random);
                var bet = new RunShopItem { Tab = RunShopTab.Gamble, Choice = RunPlaceChoices.Gamble, Card = tavern.Gambler, Price = stake,
                    Target = outcome == 0 ? RunEventChoices.Double : outcome == 1 ? RunEventChoices.Nothing : RunEventChoices.Prize };
                if (outcome == 2) bet.Affix = One(prizes, random, leaning);
                items.Add(bet);
            }
        }
        // A legendary a bet may give is never also a trade's (a visit adds one copy of it at most).
        var prized = new HashSet<string>(items.Where(i => i.Target == RunEventChoices.Prize && IsLegendary(i.Affix)).Select(i => i.Affix), StringComparer.Ordinal);
        // The alchemist's trades: a deck card for one of its cost and a higher rarity from the class's pool.
        if (cards != null && tavern.Trades > 0)
        {
            var pool = Addable(state, Admission.PickPool(state.Class).Where(Admission.CanPlay).ToList());
            int Rank(string card) => Array.IndexOf(RunLabOptions.Rarities, RunLabOptions.RarityKey(RarityOf(card)));
            int trades = 0;
            foreach (string card in PlaceDeck(state).OrderBy(_ => random.Next()).ToList())
            {
                if (trades == tavern.Trades) break;
                var higher = pool.Where(c => c != card && cards.CostOf(c) == cards.CostOf(card) && Rank(c) > Rank(card) && !prized.Contains(c)).ToList();
                if (higher.Count == 0) continue;
                items.Add(new RunShopItem { Tab = RunShopTab.Trade, Choice = RunPlaceChoices.Trade, Card = higher[random.Next(higher.Count)], Target = card, Price = tavern.Trade });
                trades++;
            }
        }
        // The innkeeper: an affix for a copy of a deck card (at the shop's tier price), or max Health.
        if (rules != null && cards != null)
            foreach (string card in Take(PlaceDeck(state), tavern.StrangerAffixes, random))
            {
                string affix = rules.Roll(cards, card, CopyHeld(state, card), state.Deck, random, round, force: true, taken: RunCopies.Taken(state, card));
                if (affix != null)
                    items.Add(new RunShopItem { Tab = RunShopTab.Stranger, Choice = RunPlaceChoices.Affix, Card = card, Affix = affix, Price = TierPrice(card, new[] { affix }) });
            }
        if (tavern.StrangerHealth > 0 && Admission.CanShow(tavern.Innkeeper))
            items.Add(new RunShopItem { Tab = RunShopTab.Stranger, Choice = RunPlaceChoices.Health, Card = tavern.Innkeeper, Amount = tavern.StrangerHealth, Price = tavern.HealthPrice });
        return items;
    }

    // ---- The sanctuary.

    private List<RunShopItem> SanctuaryStock(RunState state, Random random)
    {
        RunSanctuaryOptions sanctuary = Definition.Remix.Places.Sanctuary;
        RunAffixRules rules = AffixRules;
        IRunAffixCards cards = Admission.AffixCards;
        var items = new List<RunShopItem>();
        foreach (string blessing in RunBlessings.All)
        {
            string card = sanctuary.CardOf(blessing);
            if (card == null || !Admission.CanShow(card) || blessing == RunBlessings.Health && sanctuary.Health == 0) continue;
            items.Add(new RunShopItem { Tab = RunShopTab.Blessing, Choice = RunPlaceChoices.Blessing, Card = card, Target = blessing,
                Amount = blessing == RunBlessings.Health ? sanctuary.Health : 0 });
        }
        // Transfers: an affix of a deck copy (that copy is sacrificed) to a copy of another deck card that can take it.
        if (rules != null && cards != null && state.Deck.Count > Admission.MinimumDeck(state.Class))
        {
            var deck = PlaceDeck(state);
            var sources = deck.SelectMany(c => RunCopies.Of(state, c).SelectMany(k => k.Affixes).Distinct().Select(a => new { Card = c, Affix = a }))
                .OrderBy(_ => random.Next()).ToList();
            var used = new HashSet<string>(StringComparer.Ordinal);
            foreach (var source in sources)
            {
                if (items.Count(i => i.Tab == RunShopTab.Transfer) == sanctuary.Transfers) break;
                if (!used.Add(source.Card)) continue;
                string target = deck.Where(c => c != source.Card && !used.Contains(c)).OrderBy(_ => random.Next())
                    .FirstOrDefault(c => RunCopies.Pick(state, c, held => rules.Allowed(cards, c, held, source.Affix, RunCopies.Taken(state, c))) >= 0);
                if (target == null) continue;
                used.Add(target);
                items.Add(new RunShopItem { Tab = RunShopTab.Transfer, Choice = RunPlaceChoices.Transfer, Card = target, Target = source.Card, Affix = source.Affix,
                    Price = sanctuary.Transfer });
            }
        }
        return items;
    }

    // The sanctuary's purification lists the deck's curses (no stock: the deck shows them).
    private List<RunShopEntry> PurifyEntries(RunState state)
    {
        var entries = new List<RunShopEntry>();
        RunSanctuaryOptions sanctuary = Definition.Remix.Places.Sanctuary;
        if (sanctuary == null) return entries;
        foreach (var copy in RunCopies.Kinds(state, state.Deck.Where(IsCurse).Distinct()))
            entries.Add(new RunShopEntry { Tab = RunShopTab.Purify, Card = copy.Key, Copy = copy.Value, Price = sanctuary.Purify, Choice = RunPlaceChoices.Purify });
        return entries;
    }

    // ---- A place's entries and purchases.

    private List<RunShopEntry> PlaceEntries(RunState state, RunShopTab tab)
    {
        RunShopState shop = state.Remix.Shop;
        if (shop.Place == null || RunShopTabs.PlaceOf(tab) != shop.Place) return new List<RunShopEntry>();
        if (tab == RunShopTab.Purify) return PurifyEntries(state);
        var entries = new List<RunShopEntry>();
        foreach (RunShopItem item in shop.Items.Where(i => i.Tab == tab && !i.Sold))
        {
            // A choice about a deck card that is gone (sold, transformed) is no longer shown.
            if ((item.Choice == RunPlaceChoices.Affix || item.Choice == RunPlaceChoices.Transfer) && !state.Deck.Contains(item.Card)) continue;
            if ((item.Choice == RunPlaceChoices.Trade || item.Choice == RunPlaceChoices.Transfer) && !state.Deck.Contains(item.Target)) continue;
            if (item.Choice == RunPlaceChoices.Transfer && state.Deck.Count <= Admission.MinimumDeck(state.Class)) continue;
            entries.Add(new RunShopEntry { Tab = tab, Item = item, Card = item.Card, Price = item.Price, Currency = item.Currency, Choice = item.Choice, Amount = item.Amount });
        }
        return entries;
    }

    private void BuyPlace(RunState state, RunShopEntry entry)
    {
        RunShopState shop = state.Remix.Shop;
        RunAffixRules rules = AffixRules;
        IRunAffixCards cards = Admission.AffixCards;
        RunShopItem item = entry.Item;
        switch (entry.Choice)
        {
            case RunPlaceChoices.Card:
                // A new copy with its affixes (a card of another class is the black market's: the run plays it all the same).
                if (!Admission.CanPlay(item.Card)) throw new InvalidOperationException("Place card refused: " + item.Card);
                AddCard(state, item.Card, NewCopyAffixes(state, item.Card, RunShopPages.Pack(item.Affixes)));
                break;
            case RunPlaceChoices.Relic:
                state.Passives.Add(item.Card);
                break;
            case RunPlaceChoices.Affix:
                // An upgrade, or the innkeeper's affix: one copy of the deck card takes it (RunCopies.Pick).
                if (!GiveAffix(state, item.Card, -1, item.Affix)) throw new InvalidOperationException("Affix " + item.Affix + " cannot join " + item.Card + ".");
                break;
            case RunPlaceChoices.Health:
                state.Remix.Health += item.Amount;
                break;
            case RunPlaceChoices.Gamble:
                // The stake is paid by Buy; the outcome was drawn when the tavern opened. remix 8.43: each bet once, both in one visit
                // while the gold lasts (every visit action is unlimited while the gold lasts, the user's rule of 14/12). A won card joins the deck
                // as a new copy (remix 8.39); a bet saved with the golden outcome before still gilds while golden cards are on.
                if (item.Target == RunEventChoices.Double) state.Remix.Earn(RunCurrency.Gold, item.Price * 2);
                else if (item.Target == RunEventChoices.Prize)
                {
                    if (item.Affix != null && Admission.CanPlay(item.Affix) && MayAddCopy(state, item.Affix)) AddCard(state, item.Affix);
                    else report?.Invoke("RUN_TAVERN the bet's card cannot join the deck: " + item.Affix);
                }
                else if (item.Target == RunEventChoices.Golden && !GoldenCardsOff && item.Affix != null && state.Deck.Contains(item.Affix)) RunCopies.Gild(state, item.Affix);
                break;
            case RunPlaceChoices.Trade:
            {
                // The deck card (a plain copy first) becomes the new one; the new copy takes the old one's affixes it can hold.
                RunCopy old = RunCopies.Remove(state, item.Target) ?? throw new InvalidOperationException("No " + item.Target + " in the deck.");
                AddCard(state, item.Card, NewCopyAffixes(state, item.Card, RunShopPages.Pack(old.Affixes)));
                break;
            }
            case RunPlaceChoices.Blessing:
            {
                RunSanctuaryOptions sanctuary = Definition.Remix.Places.Sanctuary;
                state.Remix.Blessing = item.Target;
                state.Remix.BlessingFights = sanctuary?.Fights ?? 3;
                foreach (RunShopItem other in shop.Items.Where(i => i.Tab == RunShopTab.Blessing)) other.Sold = true;
                break;
            }
            case RunPlaceChoices.Transfer:
            {
                // The copy of the source that holds the affix is sacrificed; the affix joins a copy of the target that can take it.
                int index = RunCopies.Of(state, item.Target).FindIndex(c => c.Affixes.Contains(item.Affix));
                if (index < 0) throw new InvalidOperationException("No " + item.Affix + " on " + item.Target + ".");
                if (rules == null || cards == null) throw new InvalidOperationException("The run has no affixes.");
                Func<IReadOnlyCollection<string>, bool> allowed = held => rules.Allowed(cards, item.Card, held, item.Affix, RunCopies.Taken(state, item.Card));
                int to = RunCopies.Pick(state, item.Card, allowed);
                if (to < 0) throw new InvalidOperationException("Affix " + item.Affix + " cannot join " + item.Card + ".");
                RunCopies.Remove(state, item.Target, index);
                RunCopies.Give(state, item.Card, to, item.Affix, allowed);
                break;
            }
            case RunPlaceChoices.Purify:
                RunCopies.Remove(state, entry.Card, entry.Copy);
                break;
            default:
                throw new InvalidOperationException("Unknown place choice " + entry.Choice);
        }
        if (item != null) item.Sold = true;
    }
}
