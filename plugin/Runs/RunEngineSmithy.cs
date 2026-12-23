using System;
using System.Collections.Generic;
using System.Linq;

// remix 8.19: the smithy's and the camp's rules (RunSmithy.cs) on the run's store (RunEngineShop.cs). A map node of either kind
// opens it as an event opens (OpenEvent): no stock, the place's tabs only. The smithy's entries are the deck's copies (one per
// different copy, RunCopies.Kinds) a job can still be done on; the camp's are the removal (the same), the upgraded power and
// (remix 8.37) the Hero Power's discount.
public sealed partial class RunEngine
{
    // The golden job's rolled affixes: their own generator (the run's seed, the visit, the card and its copy), never a step of the
    // run's sequence, so the option shows the copy exactly as buying it makes it and a page change draws nothing.
    private const long SmithyDraw = 0x534D4954;

    // Opens the smithy (kind Smithy) or the camp (Camp); nothing to show (a definition without the block, an empty deck): no visit.
    // (PlaceOpen, RunEnginePlaces.cs, says one of them or a place is on screen.)
    private RunOffer OpenSmithyOrCamp(RunState state, RunRewardKind kind)
    {
        var offer = new RunOffer { Kind = RunRewardKind.Shop };
        string place = kind == RunRewardKind.Smithy ? RunPlaces.Smithy : RunPlaces.Camp;
        if (place == RunPlaces.Smithy ? Definition.Remix.Smithy == null : Definition.Remix.Camp == null) return offer;
        RunShopState shop = state.Remix.Shop ?? (state.Remix.Shop = new RunShopState());
        shop.Visit = Math.Max(1, state.BossesDefeated);
        shop.Place = place;
        shop.Jobs = 0;
        shop.Event = null;
        shop.EventCard = null;
        shop.EventTarget = null;
        shop.Lab = false;
        shop.NoShop = true;
        shop.Crafted = 0;
        shop.Disenchanted = 0;
        shop.Items = new List<RunShopItem>();
        shop.Page = 0;
        if (place == RunPlaces.Smithy) { DealCards(state, RunShopTab.Innate); DealCards(state, RunShopTab.Lighten); }
        var tabs = ShopTabs(state);
        if (tabs.Count == 0) { CloseShop(state); return offer; }
        shop.Tab = tabs[0];
        offer.Options = Options(state, ShopPage(state));
        return offer;
    }

    // Whether a visit's tab offers a few dealt cards (RunSmithyOptions.Offer, RunLabOptions.Offer): the deck column is then only to look at.
    public bool VisitDeals(RunShopTab tab) => Definition.Remix.Smithy?.Deals(tab) == true || Definition.Remix.Lab?.Deals(tab) == true;

    // Deals the tab's cards: Offer different ones of the deck that can take the job, none of those on offer until now while there are
    // enough others. Seeded by the run, the visit and the marks the deck holds or the copies it paid for, so each job done deals again.
    // keep: those on offer stay while they can take it, and only the missing are dealt.
    private void DealCards(RunState state, RunShopTab tab, bool keep = false)
    {
        if (!VisitDeals(tab)) return;
        RunShopState shop = state.Remix.Shop;
        bool lab = tab == RunShopTab.Duplicate;
        int offer = lab ? Definition.Remix.Lab.Offer : Definition.Remix.Smithy.Offer;
        var shown = shop.Items.Where(i => i.Tab == tab).Select(i => i.Card).ToList();
        shop.Items.RemoveAll(i => i.Tab == tab);
        List<string> takes = Takers(state, tab);
        int marks = lab ? state.Remix.Duplicated.Values.Sum() : RunCopies.DeckAffixes(state).Sum(held => held.Count(RunPlaces.IsMark));
        var random = new Random(StableSeed.Derive(state.Seed, SmithyDraw, shop.Visit, state.Remix.MapPath.Count, (int)tab, marks));
        var dealt = keep ? shown.Where(takes.Contains).ToList() : new List<string>();
        dealt.AddRange(Take(takes.Where(card => !shown.Contains(card)).ToList(), offer - dealt.Count, random));
        if (dealt.Count < offer) dealt.AddRange(Take(takes.Where(card => shown.Contains(card) && !dealt.Contains(card)).ToList(), offer - dealt.Count, random));
        shop.Items.AddRange(dealt.Select(card => new RunShopItem { Tab = tab, Card = card, Currency = RunCurrency.Gold }));
    }

    // The deck's cards that can take a dealing tab's job.
    private List<string> Takers(RunState state, RunShopTab tab) => (tab == RunShopTab.Duplicate ? DuplicateKinds(state, Admission.Removable(state.Deck))
            : RunCopies.Kinds(state, Admission.Removable(state.Deck)).Where(copy => SmithyTakes(state, tab, copy.Key, copy.Value)))
        .Select(copy => copy.Key).Distinct().OrderBy(id => id, StringComparer.Ordinal).ToList();

    // Whether the deck has a card for the tab that is not on offer: with none, a reroll would show the same ones.
    private bool DealsOthers(RunState state, RunShopTab tab)
    {
        var shown = new HashSet<string>(state.Remix.Shop.Items.Where(i => i.Tab == tab).Select(i => i.Card), StringComparer.Ordinal);
        return Takers(state, tab).Any(card => !shown.Contains(card));
    }

    // The visit's reroll on a tab that deals: every tab of the visit that does deals others (as RerollStock: "reroll debería rerollear todo").
    private RunOffer RerollDealt(RunState state)
    {
        foreach (RunShopTab tab in ShopTabs(state).Where(VisitDeals).ToList()) DealCards(state, tab);
        state.Remix.Shop.Page = 0;
        return new RunOffer { Kind = RunRewardKind.Shop, Options = Options(state, ShopPage(state)) };
    }

    // Of a tab's copies, the dealt cards alone, one option each: its copy with the most marks and affixes. A visit saved before it dealt
    // any lists the deck as before.
    private IEnumerable<KeyValuePair<string, int>> Dealt(RunState state, RunShopTab tab, IEnumerable<KeyValuePair<string, int>> copies)
    {
        var dealt = VisitDeals(tab) ? state.Remix.Shop.Items.Where(i => i.Tab == tab).Select(i => i.Card).ToList() : new List<string>();
        return dealt.Count == 0 ? copies : copies.Where(copy => dealt.Contains(copy.Key)).GroupBy(copy => copy.Key)
            .Select(kinds => tab == RunShopTab.Duplicate ? kinds.OrderByDescending(copy => RunCopies.AffixesOf(state, copy.Key, copy.Value).Count).First() : kinds.First())
            .OrderBy(copy => dealt.IndexOf(copy.Key));
    }

    private List<RunShopEntry> SmithyCampEntries(RunState state, RunShopTab tab)
    {
        var entries = new List<RunShopEntry>();
        RunShopState shop = state.Remix.Shop;
        // remix 8.43 (the user: every visit action is unlimited while the gold lasts): a job is offered again after it was done,
        // on every copy that can still take it (SmithyTakes); only the gold stops it.
        if (shop?.Place == RunPlaces.Smithy && RunShopTabs.IsSmithy(tab) && Definition.Remix.Smithy is RunSmithyOptions smithy)
        {
            RunSmithyJob job = smithy.Job(tab);
            var copies = RunCopies.Kinds(state, Admission.Removable(state.Deck)).Where(copy => SmithyTakes(state, tab, copy.Key, copy.Value));
            // remix 8.78 (the user): one Lighten is for every copy of the card, so each card is one option: its most lightened copy.
            if (tab == RunShopTab.Lighten)
                copies = copies.GroupBy(copy => copy.Key).Select(kinds => kinds.OrderByDescending(copy => RunCopies.Lightened(state, copy.Key, copy.Value)).First());
            foreach (var copy in Dealt(state, tab, copies).ToList())
            {
                var entry = new RunShopEntry { Tab = tab, Card = copy.Key, Copy = copy.Value, Currency = job.Currency,
                    Price = job.PriceOf(RarityOf(copy.Key)) + (tab == RunShopTab.Lighten ? RunSmithyOptions.LightenStep * RunCopies.Lightened(state, copy.Key, copy.Value) : 0) };
                // The golden job shows the copy as it will be: golden, with the affixes it rolls.
                if (tab == RunShopTab.Golden)
                    entry.Item = new RunShopItem { Tab = tab, Card = copy.Key, Golden = true, Currency = job.Currency, Price = entry.Price,
                        Affixes = RunCopies.AffixesOf(state, copy.Key, copy.Value).Concat(GoldenRolls(state, smithy, copy.Key, copy.Value)).ToList() };
                entries.Add(entry);
            }
        }
        // remix 8.56: the smithy's third job, the camp's discount for gold.
        else if (shop?.Place == RunPlaces.Smithy && tab == RunShopTab.CampDiscount && Definition.Remix.Smithy is RunSmithyOptions forge)
        {
            if (DiscountLeft(state) && FightHeroPower(state) is string cheaper)
                entries.Add(new RunShopEntry { Tab = tab, Card = cheaper, Currency = forge.Discount.Currency, Price = forge.Discount.Price });
        }
        else if (shop?.Place == RunPlaces.Camp && RunShopTabs.IsCamp(tab) && Definition.Remix.Camp is RunCampOptions camp && shop.Jobs == 0)
        {
            if (tab == RunShopTab.CampRemove && camp.Remove && state.Deck.Count > Admission.MinimumDeck(state.Class))
                foreach (var copy in RunCopies.Kinds(state, Admission.Removable(state.Deck)))
                    entries.Add(new RunShopEntry { Tab = tab, Card = copy.Key, Copy = copy.Value });
            if (tab == RunShopTab.CampPower && CampUpgrade(state) is string up)
                entries.Add(new RunShopEntry { Tab = tab, Card = up });
            // remix 8.37: the option shows the Hero Power the fights start with.
            if (tab == RunShopTab.CampDiscount && CampDiscountOffered(state) && FightHeroPower(state) is string power)
                entries.Add(new RunShopEntry { Tab = tab, Card = power });
        }
        return entries;
    }

    // remix 8.37 (the user: "tu poder de héroe cuesta (1) menos"): the camp's third choice. Each camp that takes it lowers the run's
    // Hero Power by (1) (RunRemixState.HeroPowerDiscount), whatever power the run plays; the fights apply it through
    // GameConfig.Player1HeroPowerDiscount. It is offered at every camp, but the power never goes below (1): the discount the fights
    // get stops at its cost minus 1 (an upgrade or a hero power choice can change the power after the discounts were taken), and
    // the camp no longer offers it once one more would take the power below (1).
    public const int HeroPowerFloor = 1;

    // The Hero Power the run's fights start with: the served one (ServedHeroPower), else the hero's own; null when unknown.
    public string FightHeroPower(RunState state) =>
        state == null ? null : ServedHeroPower(state) ?? (Admission.AffixCards as IRunHeroPowers)?.HeroPowerOf(state.Hero);

    // Its printed cost, before the camp's discount: (2), a basic power's, when the card answers do not know it.
    public int HeroPowerCost(RunState state)
    {
        string power = FightHeroPower(state);
        IRunAffixCards cards = Admission.AffixCards;
        return power == null || cards == null ? 2 : cards.CostOf(power);
    }

    // The discount the next fight applies: the run's, never below (1). The engine keeps it for the player and floors every power they
    // get on its own (RunProgressRules.HeroPowerDiscount): a discount is only given while the run's power can take it, so this cap
    // never takes one from a later power (Galakrond's costs (2), as the class's).
    public int CampHeroPowerDiscount(RunState state) =>
        state == null ? 0 : Math.Max(0, Math.Min(state.Remix.HeroPowerDiscount, HeroPowerCost(state) - HeroPowerFloor));

    // Whether the camp offers the discount: the definition's camp has it and one more still leaves the power at (1) or more.
    public bool CampDiscountOffered(RunState state) => state != null && Definition.Remix.Camp?.Discount == true && DiscountLeft(state);

    // Whether one discount more still leaves the power at (1) or more (the smithy's job asks this alone).
    private bool DiscountLeft(RunState state) => HeroPowerCost(state) - state.Remix.HeroPowerDiscount - 1 >= HeroPowerFloor;

    // The hero power the camp upgrades the run's to, or null (RunCampOptions.Upgrade; one the run cannot play is none).
    // None while HeroPowerChoiceOff: the run keeps the hero's own power and the camp offers its removal only.
    public string CampUpgrade(RunState state)
    {
        if (HeroPowerChoiceOff) return null;
        string up = Definition.Remix.Camp?.Upgrade(state?.Class, state?.Remix.HeroPower);
        return up != null && Admission.CanPlay(up) ? up : null;
    }

    // The hero power the fights play and the portrait shows, or null for the hero's own: a power of the definition's pool
    // ("heroPowers"), or the camp's upgrade of the class's basic one. A power the definition no longer lists or the engine no
    // longer implements (an old save) falls back to the hero's own; while HeroPowerChoiceOff every run plays the hero's own.
    // remix 9.3: but the power a run took at the map's training (TrainingOn), which is played with that choice off too.
    public string ServedHeroPower(RunState state)
    {
        string power = state?.Remix.HeroPower;
        if (power == null || !Admission.CanPlay(power)) return null;
        if (TrainingOn(state) && Definition.Remix.Training.Powers(state.Class).Contains(power)) return power;
        if (HeroPowerChoiceOff) return null;
        RunRemixOptions remix = Definition.Remix;
        if (remix.HeroPowers != null && remix.HeroPowers.Pool(state.Class, Admission.CanPlay).Contains(power)) return power;
        return remix.Camp?.Upgrade(state.Class, null) == power ? power : null;
    }

    // Whether the smithy's job can be done on copy `copy` of the card: a minion, spell or weapon the run plays (a mark: a hero card or a location too, remix 9.23; TypeOf names neither, the engine's CanTake knows them); golden: a copy
    // that is not golden yet; innate: one not innate yet; lighten: one that still costs (1) or more (the engine's
    // rule, RunAffixes.CanTake: never an Echo card down to 0), remix 8.54: however often it was lightened before.
    private bool SmithyTakes(RunState state, RunShopTab tab, string card, int copy)
    {
        IRunAffixCards cards = Admission.AffixCards;
        if (cards == null || tab == RunShopTab.Golden && !RunAffixRules.Types.Contains(cards.TypeOf(card)) || !Admission.CanPlay(card)) return false;
        IReadOnlyList<string> held = RunCopies.AffixesOf(state, card, copy);
        switch (tab)
        {
            // remix 8.32: no gilding while the run makes no golden cards (GoldenCardsOff): the tab shows nothing and is no tab.
            case RunShopTab.Golden: return !GoldenCardsOff && !RunCopies.IsGolden(state, card, copy);
            case RunShopTab.Innate: return !held.Contains(RunPlaces.Innate) && cards.CanTake(card, held.ToList(), RunPlaces.Innate);
            case RunShopTab.Lighten: return cards.CanTake(card, held.ToList(), RunPlaces.Lightened);
            default: return false;
        }
    }

    // The affixes the golden job adds to the copy: up to GoldenAffixes of its own (marks aside), rolled by the affix rules on top of
    // what it holds, never one a copy of the card holds (RunCopies.Taken). None without the affixes block.
    private List<string> GoldenRolls(RunState state, RunSmithyOptions smithy, string card, int copy)
    {
        var added = new List<string>();
        RunAffixRules rules = AffixRules;
        IRunAffixCards cards = Admission.AffixCards;
        if (rules == null || cards == null) return added;
        var held = RunCopies.AffixesOf(state, card, copy).ToList();
        var taken = RunCopies.Taken(state, card);
        var random = new Random(StableSeed.Derive(state.Seed, SmithyDraw, state.Remix.Shop?.Visit ?? 0, state.Remix.MapPath.Count,
            RunRemixOptions.Hash(card), copy));
        int round = Math.Max(1, state.BossesDefeated);
        while (held.Count(a => !RunPlaces.IsMark(a)) < smithy.GoldenAffixes)
        {
            string affix = rules.Roll(cards, card, held, state.Deck, random, round, force: true, taken: taken);
            if (affix == null) break;
            held.Add(affix);
            taken.Add(affix);
            added.Add(affix);
        }
        return added;
    }

    // A smithy or camp choice (the price is paid by the caller, Buy). The smithy's job is noted (RunPlaces.Done) and offered again
    // (remix 8.43); the camp's one choice ends it (its tabs show nothing more, so ShowShop closes the visit and the run moves on).
    private void BuySmithyOrCamp(RunState state, RunShopEntry entry)
    {
        RunShopState shop = state.Remix.Shop;
        switch (entry.Tab)
        {
            case RunShopTab.Golden:
            {
                // What the option showed (the rolls are the same draw): golden first, then each rolled affix that may still join.
                List<string> rolls = GoldenRolls(state, Definition.Remix.Smithy, entry.Card, entry.Copy);
                if (!RunCopies.Gild(state, entry.Card, entry.Copy)) throw new InvalidOperationException("Cannot make " + entry.Card + " golden.");
                RunAffixRules rules = AffixRules;
                IRunAffixCards cards = Admission.AffixCards;
                foreach (string affix in rolls)
                    RunCopies.Give(state, entry.Card, entry.Copy, affix, held => rules.Allowed(cards, entry.Card, held, affix));
                break;
            }
            case RunShopTab.Innate:
                if (!RunCopies.Mark(state, entry.Card, entry.Copy, RunPlaces.Innate)) throw new InvalidOperationException("Cannot mark " + entry.Card + ".");
                break;
            case RunShopTab.Lighten:
            {
                var taking = Enumerable.Range(0, RunCopies.Of(state, entry.Card).Count).Where(copy => SmithyTakes(state, entry.Tab, entry.Card, copy)).ToList();
                if (taking.Count == 0 || !taking.All(copy => RunCopies.Mark(state, entry.Card, copy, RunPlaces.Lightened)))
                    throw new InvalidOperationException("Cannot mark " + entry.Card + ".");
                break;
            }
            case RunShopTab.CampRemove:
                RunCopies.Remove(state, entry.Card, entry.Copy);
                break;
            case RunShopTab.CampPower:
                state.Remix.HeroPower = entry.Card;
                break;
            case RunShopTab.CampDiscount:
                state.Remix.HeroPowerDiscount++;
                break;
        }
        shop.Jobs |= RunPlaces.Bit(entry.Tab);
        DealCards(state, entry.Tab);
    }
}
