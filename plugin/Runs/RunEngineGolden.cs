using System;
using System.Collections.Generic;
using System.Linq;

// remix 8.32 (the user: "Las cartas doradas las vamos a sacar; eso quiere decir que no puede haber duplicados de LEGENDARIOS en
// las ofertas", and "las legendarias tampoco se podrían duplicar"): whether the run makes golden cards, and the one rule that keeps
// a legendary unique in the run deck while it does not.
public sealed partial class RunEngine
{
    // No card of the run's deck becomes golden: no triple merge, no golden shop card, no
    // smithy gilding, no gamble that gilds a minion, no challenge that asks for a golden card. And a legendary is unique in the run deck
    // (MayAddCopy). Golden copies a saved run already holds stay golden until it ends. The bosses get no golden cards either
    // ("bossGolden" is skipped; the user chose it on 12/12, with even boss mana). The plugin sets it from [Remix] GoldenCards (NativeRunGoldenMode, off by default);
    // false keeps every rule as before.
    public bool GoldenCardsOff { get; set; }

    // Whether the card is a legendary (by the card answers; without them, no card is).
    public bool IsLegendary(string card) => card != null && RarityOf(card) == "LEGENDARY";

    // THE unique-legendary rule: whether one more copy of the card may join the run deck. False only while GoldenCardsOff, for a
    // legendary the deck holds or that `alsoAdded` brings with it (the other cards of the same option). Every source that adds
    // a card to the deck asks it: card offers and their steering, the shop, the lab's craft and duplicate (CanDuplicate), the
    // events, the places, the fights' "add it to your Dungeon Deck" cards, and every store entry (ShopEntries).
    public bool MayAddCopy(RunState state, string card, IEnumerable<string> alsoAdded = null)
    {
        if (!GoldenCardsOff || state == null || card == null || !IsLegendary(card)) return true;
        return !state.Deck.Contains(card) && (alsoAdded == null || !alsoAdded.Contains(card));
    }

    // A pool of cards to offer, without the cards MayAddCopy refuses. The pool itself while golden cards are on, so the draws
    // stay exactly as before.
    public IReadOnlyList<string> Addable(RunState state, IReadOnlyList<string> pool, IEnumerable<string> alsoAdded = null)
    {
        if (!GoldenCardsOff || pool == null) return pool;
        var added = alsoAdded?.ToList();
        return pool.Where(card => MayAddCopy(state, card, added)).ToList();
    }

    private List<string> Addable(RunState state, List<string> pool) => GoldenCardsOff ? Addable(state, (IReadOnlyList<string>)pool).ToList() : pool;

    // The card a store entry adds to the deck (a card sold or crafted, a new copy for an affix, a duplicate, an event's or a
    // place's card, a transform's or a trade's result, a cursed relic's curse), or null when it adds none.
    private static string AddedCard(RunShopEntry e)
    {
        if (e == null) return null;
        switch (e.Tab)
        {
            case RunShopTab.Cards: case RunShopTab.Craft: case RunShopTab.Affixes: case RunShopTab.Duplicate: return e.Card;
        }
        switch (e.Choice)
        {
            case RunEventChoices.Card: case RunEventChoices.Swap: case RunEventChoices.Duplicate: return e.Item?.Card ?? e.Card;
            case RunEventChoices.Transform: return e.Item?.Target;
            case RunEventChoices.Relic: return e.Item?.Target;
            case RunPlaceChoices.Trade: return e.Item?.Card;
        }
        return null;
    }

    // Every store tab (the shop, the lab, an event, the smithy, the camp, a place) shows only the entries MayAddCopy allows: a
    // legendary the deck took this visit (another tab sold it, a craft) is gone from the others. A tab with nothing left is no
    // tab (ShopTabs), and a visit with no tab left closes as a skip (ShowShop).
    public List<RunShopEntry> ShopEntries(RunState state, RunShopTab tab)
    {
        List<RunShopEntry> entries = AllShopEntries(state, tab);
        if (!GoldenCardsOff) return entries;
        entries.RemoveAll(e => AddedCard(e) is string card && !MayAddCopy(state, card));
        // remix 8.53: nor does the shop (remix 8.56: the library) sell a card the deck took its last copy of (RunOfferRules.Copies) this visit.
        if (tab == RunShopTab.Cards || tab == RunShopTab.Library) entries.RemoveAll(e => !MayOffer(state, e.Card));
        return entries;
    }
}
