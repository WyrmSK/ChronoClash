using System;
using System.Collections.Generic;
using System.Linq;

// remix 8.6: the lab's rules (RunLab.cs), on the run's store (RunEngineShop.cs). Its craft stock is drawn with the shop's when
// the visit opens; disenchanting and duplicating show the deck. remix 8.43: crafting and duplicating have no cap per visit (the
// gold is the limit), disenchanting stays once per visit. Duplicating is a shared helper (CanDuplicate, DuplicatePrice,
// Duplicate): 8.7's mirror event copies a deck card the same way.
public sealed partial class RunEngine
{
    private RunLabOptions LabRules => Definition.Remix.Lab ?? DefaultLab;
    private static readonly RunLabOptions DefaultLab = new RunLabOptions();

    private string RarityOf(string card) => (Admission.AffixCards as IRunCardRarity)?.RarityOf(card);

    // Whether a deck card can be copied: it is in the deck, is no treasure (the run keeps those), and the run can play it.
    // remix 8.32: never a legendary while the run makes no golden cards (MayAddCopy, RunEngineGolden.cs).
    public bool CanDuplicate(RunState state, string card) =>
        state != null && card != null && state.Deck.Contains(card) && Admission.Removable(new[] { card }).Count == 1 && Admission.CanPlay(card)
        && MayAddCopy(state, card);

    // The gold a copy costs: the card's craft price by rarity (RunLabOptions), whatever affixes the copy carries (remix 8.43:
    // the gold is not touched, the user's rule of 14/12). copy: kept for callers that name one; it changes nothing.
    // remix 8.94 (the user: the same card over and over at one price is broken): once more that price for each copy of this card the
    // run already paid for, 5, 10, 15 for a common one, on every visit. Copies paid for, not copies held: three merge into one.
    public int DuplicatePrice(RunState state, string card, int copy = -1) =>
        LabRules.CraftPrice(RarityOf(card)) * (1 + (state?.Remix != null && state.Remix.Duplicated.TryGetValue(card, out int paid) ? paid : 0));

    // One more copy of a deck card joins the deck. remix 8.43 (the user: "si tiene innate, lightened las debería duplicar con
    // ella"): the new copy carries every affix and mark of copy `copy` (RunCopies.AddCopyOf; -1: the copy with the most), never
    // its gold; three copies may merge. Pays nothing: the caller does. The lab and the mirror event both come here.
    public void Duplicate(RunState state, string card, int copy = -1)
    {
        if (!CanDuplicate(state, card)) throw new InvalidOperationException("Cannot duplicate " + card + ".");
        RunCopies.AddCopyOf(state, card, copy);
        Merge(state);
    }

    // The duplicate options of a deck: one per different copy (RunCopies.Kinds) of a card that can be copied, as the remove and
    // disenchant tabs list them, so the player picks which copy (and so which affixes) the new one carries.
    private List<KeyValuePair<string, int>> DuplicateKinds(RunState state, IEnumerable<string> cards) =>
        RunCopies.Kinds(state, cards.Where(c => CanDuplicate(state, c)).Distinct().ToList());

    // The gold a deck copy is disenchanted for: by rarity, plus a little for each affix it held (copy: -1 for RunCopies.Pick's).
    public int DisenchantValue(RunState state, string card, int copy = -1) =>
        LabRules.DisenchantValue(RarityOf(card), RunCopies.AffixesOf(state, card, copy).Count);

    private List<RunShopEntry> LabEntries(RunState state, RunShopTab tab)
    {
        var entries = new List<RunShopEntry>();
        RunLabOptions lab = Definition.Remix.Lab;
        RunShopState shop = state.Remix.Shop;
        if (lab == null || shop == null || !shop.Lab) return entries;
        switch (tab)
        {
            case RunShopTab.Craft:
                // remix 8.43: no cap unless the definition sets one (RunLabOptions.Crafts); the gold is the limit.
                if (lab.CraftsCapped && shop.Crafted >= lab.Crafts) break;
                foreach (RunShopItem item in shop.Items.Where(i => i.Tab == tab && !i.Sold))
                    entries.Add(new RunShopEntry { Tab = tab, Item = item, Card = item.Card, Price = item.Price, Currency = item.Currency });
                break;
            case RunShopTab.Disenchant:
                if (shop.Disenchanted >= lab.Disenchants || state.Deck.Count <= Admission.MinimumDeck(state.Class)) break;
                // remix 8.15: one option per different copy.
                foreach (var copy in RunCopies.Kinds(state, Admission.Removable(state.Deck)))
                    entries.Add(new RunShopEntry { Tab = tab, Card = copy.Key, Copy = copy.Value, Price = DisenchantValue(state, copy.Key, copy.Value),
                        Currency = RunCurrency.Gold, Earn = true });
                break;
            case RunShopTab.Duplicate:
                // remix 8.43: the copy carries the copied copy's affixes (Duplicate), so one option per different copy.
                foreach (var copy in Dealt(state, tab, DuplicateKinds(state, Admission.Removable(state.Deck))))
                    entries.Add(new RunShopEntry { Tab = tab, Card = copy.Key, Copy = copy.Value, Price = DuplicatePrice(state, copy.Key, copy.Value), Currency = RunCurrency.Gold });
                break;
        }
        return entries;
    }

    // remix lab UI (NativeRunLab): the craft tab by rarity, for its rarity buttons. Each rarity the stock still offers, in page
    // order: its price, how many cards, its first entry and the first page that shows it. Read-only.
    // remix 8.56: the library has the same pages and buttons (tab).
    public List<RunLabRarity> LabRarities(RunState state, RunShopTab tab = RunShopTab.Craft)
    {
        var rarities = new List<RunLabRarity>();
        List<List<RunShopEntry>> pages = Pages(state, tab);
        int at = 0;
        for (int page = 0; page < pages.Count; page++)
            foreach (RunShopEntry entry in pages[page])
            {
                string rarity = RunLabOptions.RarityKey(RarityOf(entry.Card));
                RunLabRarity known = rarities.FirstOrDefault(r => r.Rarity == rarity);
                if (known == null) rarities.Add(known = new RunLabRarity { Rarity = rarity, Price = entry.Price, First = at, Page = page });
                known.Cards++;
                at++;
            }
        return rarities;
    }

    // remix lab UI: how many crafts or disenchants the visit has left (-1: no limit: Duplicate, and Craft since 8.43), and why a lab tab shows
    // nothing: "done" (the visit's crafts or disenchants are used), "minimum" (the deck is at its minimum), "empty" (no card to
    // offer), null when it has something. Read-only.
    public int LabLeft(RunState state, RunShopTab tab)
    {
        RunLabOptions lab = Definition.Remix.Lab;
        RunShopState shop = state?.Remix.Shop;
        if (lab == null || shop == null || !shop.Lab) return 0;
        if (tab == RunShopTab.Craft) return lab.CraftsCapped ? Math.Max(0, lab.Crafts - shop.Crafted) : -1;
        if (tab == RunShopTab.Disenchant) return Math.Max(0, lab.Disenchants - shop.Disenchanted);
        return tab == RunShopTab.Duplicate ? -1 : 0;
    }

    // Whether the lab crafts at all (Balance: "perRarity" 0 leaves disenchanting and duplicating).
    public bool LabCrafts => LabRules.PerRarity > 0;

    public string LabBlocked(RunState state, RunShopTab tab)
    {
        if (!RunShopTabs.IsLab(tab) || state?.Remix.Shop == null || !state.Remix.Shop.Lab || ShopEntries(state, tab).Count > 0) return null;
        if (LabLeft(state, tab) == 0) return "done";
        if (tab == RunShopTab.Disenchant && state.Deck.Count <= Admission.MinimumDeck(state.Class)) return "minimum";
        return "empty";
    }

    // The lab's and the library's reroll (RunEngine.Reroll, one per visit). remix 8.79 (the user: "reroll debería rerollear todo"; since
    // 8.54, the rarity on screen alone): it draws the cards of every rarity again, as many as the visit opened with. The visit's
    // counts stay, and so does the rarity on screen. The library shows cards the visit has not shown; a rarity with none left keeps its own.
    private RunOffer RerollStock(RunState state)
    {
        RunShopState shop = state.Remix.Shop;
        RunShopTab tab = shop.Tab;
        string rarity = RunLabOptions.RarityKey(RarityOf(ShopPage(state)[0].Card));
        var old = shop.Items.Where(i => i.Tab == tab).ToList();
        List<RunShopItem> fresh = tab == RunShopTab.Library ? LibraryStock(state, Draw(state, PlaceDraw), again: true)
            : LabStock(state, LabRules, Draw(state, ShopDraw), null, old.Select(i => i.Card).ToList());
        if (tab == RunShopTab.Library && LibraryMixed)
        {
            if (fresh.Count > 0) { shop.Items.RemoveAll(old.Contains); shop.Items.AddRange(fresh); }
            shop.Page = 0;
            return new RunOffer { Kind = RunRewardKind.Shop, Options = Options(state, ShopPage(state)) };
        }
        ILookup<string, RunShopItem> ByRarity(List<RunShopItem> items) => items.ToLookup(i => RunLabOptions.RarityKey(RarityOf(i.Card)), StringComparer.Ordinal);
        ILookup<string, RunShopItem> were = ByRarity(old), are = ByRarity(fresh);
        int at = shop.Items.IndexOf(old[0]);
        shop.Items.RemoveAll(old.Contains);
        shop.Items.InsertRange(at, RunLabOptions.Rarities.SelectMany(r => are[r].Any() ? are[r] : were[r]));
        shop.Page = LabRarities(state, tab).FirstOrDefault(r => r.Rarity == rarity)?.Page ?? 0;
        return new RunOffer { Kind = RunRewardKind.Shop, Options = Options(state, ShopPage(state)) };
    }

    // A lab purchase (the price is paid or earned by the caller, Buy).
    private void BuyLab(RunState state, RunShopEntry entry)
    {
        RunShopState shop = state.Remix.Shop;
        RunLabOptions lab = LabRules;
        switch (entry.Tab)
        {
            case RunShopTab.Craft:
                // A card pick: the crafted card joins the deck with the affixes its offer showed.
                if (!Admission.CanPlay(entry.Card)) throw new InvalidOperationException("Lab card refused: " + entry.Card);
                AddCard(state, entry.Card, NewCopyAffixes(state, entry.Card, RunShopPages.Pack(entry.Item.Affixes)));
                entry.Item.Sold = true;
                // Counted only against a cap (the save keeps Crafted within 0..10).
                if (lab.CraftsCapped) shop.Crafted++;
                break;
            case RunShopTab.Disenchant:
                // A card removal that pays: the copy the option shows leaves the deck.
                RunCopies.Remove(state, entry.Card, entry.Copy);
                shop.Disenchanted++;
                // Its last copy may have been one of the dealt cards: another takes its place.
                DealCards(state, RunShopTab.Duplicate, keep: true);
                break;
            case RunShopTab.Duplicate:
                Duplicate(state, entry.Card, entry.Copy);
                state.Remix.Duplicated[entry.Card] = (state.Remix.Duplicated.TryGetValue(entry.Card, out int paid) ? paid : 0) + 1;
                DealCards(state, RunShopTab.Duplicate);
                break;
        }
    }

    // The craft stock: PerRarity cards of each rarity from the class's card pool (class or neutral, as a card pick draws them,
    // class share included), never one the deck has; a rarity the pool lacks shows fewer.
    // only: one rarity's cards alone, none of `not` (a sold card's place, RerollStock).
    private List<RunShopItem> LabStock(RunState state, RunLabOptions lab, Random random, string only = null, ICollection<string> not = null)
    {
        var items = new List<RunShopItem>();
        int round = Math.Max(1, state.BossesDefeated);
        var pool = Admission.PickPool(state.Class).Where(id => !state.Deck.Contains(id) && Admission.CanPlay(id)).ToList();
        var byRarity = pool.GroupBy(id => RunLabOptions.RarityKey(RarityOf(id))).ToDictionary(g => g.Key, g => g.ToList(), StringComparer.Ordinal);
        foreach (string rarity in RunLabOptions.Rarities)
        {
            if (only != null && rarity != only) continue;
            if (!byRarity.TryGetValue(rarity, out var cards)) continue;
            // A reroll shows other cards while the rarity has enough of them.
            if (not != null && cards.Count(id => !not.Contains(id)) >= lab.PerRarity) cards = cards.Where(id => !not.Contains(id)).ToList();
            foreach (string card in Slots(cards, lab.PerRarity, random, null, OfClass(state), Definition.Remix.ClassShare ?? 0))
            {
                var item = new RunShopItem { Tab = RunShopTab.Craft, Card = card, Currency = RunCurrency.Gold, Price = lab.CraftPrice(rarity) };
                item.Affixes.AddRange(NewAffixes(state, card, lab.CraftAffixes, round, random));
                items.Add(item);
            }
        }
        return items;
    }
}

// remix lab UI: one rarity of the lab's craft stock (RunEngine.LabRarities).
public sealed class RunLabRarity
{
    public string Rarity;
    // First: the index of its first entry in the craft tab; Page: the page that shows it.
    public int Price, Cards, First, Page;
}
