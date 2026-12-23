using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;

// remix 8.43 (the user, 14/12: "elegir la carta con click en la columna del mazo, en todas las pantallas donde se elige una
// carta tuya"): on the 8.14 visit screens, a tab whose options are the run's own deck copies (RunShopTabs.PicksDeckCard: the
// shop's and the camp's removal, the lab's disenchant and duplicate, the smithy's jobs, the sanctuary's purification, the
// mirror's and the fountain's events) makes the deck column's rows clickable: a click on a row is a click on that card's
// option. On the page on screen it is chosen at once (the client's popup asks first, as for a click on the card); on another
// page the tab turns to it, and the card is chosen once that page has come in. The rows of the page's cards are lit, those
// that cannot be picked greyed (NativeRunVisitKit.DeckRowsOn, the v2 screens' own rows). Log lines start RUN_DECK_PICK.
// Not live-tested.
internal static class NativeRunDeckPick
{
    private const string Tag = "RUN_DECK_PICK";
    // A pick that turned the page: the card and the tab, and until when it waits for the page.
    private static string pendingCard;
    private static RunShopTab pendingTab;
    private static float pendingUntil;
    private static Coroutine waiting;
    private static bool shown;

    // NativeRunClassicShop.ShowButtons: every time an 8.14 visit page is shown.
    internal static void Show(AdventureDungeonCrawlDisplay display, RunEngine engine, RunState run)
    {
        try
        {
            RunShopState shop = run?.Remix.Shop;
            if (display == null || engine == null || shop == null || NativeRunVisitMode.V2 || !RunShopTabs.PicksDeckCard(shop.Tab, shop.Event)
                || engine.SmithyDeals(shop.Tab)) // the user, 22/12: only the dealt cards can be picked, never a deck row
            {
                Reset();
                return;
            }
            var pickable = new HashSet<string>(engine.ShopEntries(run, shop.Tab).Select(e => e.Card).Where(c => c != null), StringComparer.Ordinal);
            var onPage = new HashSet<string>(engine.ShopPage(run).Select(e => e.Card).Where(c => c != null), StringComparer.Ordinal);
            NativeRunVisitKit.DeckRowsOn(display,
                card => onPage.Contains(card) ? NativeRunVisitKit.RowState.Lit : pickable.Contains(card) ? NativeRunVisitKit.RowState.Plain : NativeRunVisitKit.RowState.Grey,
                Pick, "8.14 " + shop.Tab);
            shown = true;
            ChoosePending(display, engine, run);
        }
        catch (Exception error) { NativeRunClassicKit.Log?.LogWarning(Tag + " deck rows not set: " + error.Message); }
    }

    // Off the deck-pick tabs: the rows as the client had them. A pick waiting for its page stays (the page turn hides the visit's
    // pieces between two pages).
    internal static void Reset()
    {
        if (!shown) return;
        shown = false;
        NativeRunVisitKit.ResetDeckRows();
    }

    private static void Pick(string card)
    {
        try
        {
            AdventureDungeonCrawlDisplay display = AdventureDungeonCrawlDisplay.Get();
            if (display == null || NativeRunRemixUI.Choosing || !NativeRunShop.Open(out RunEngine engine, out RunState run)) return;
            RunShopState shop = run.Remix.Shop;
            if (!RunShopTabs.PicksDeckCard(shop.Tab, shop.Event) || engine.SmithyDeals(shop.Tab)) return;
            if (Removes(shop)) { AskToRemove(display, engine, run, card); return; }
            int here = engine.ShopPage(run).FindIndex(e => e.Card == card);
            if (here >= 0)
            {
                NativeRunClassicKit.Log?.LogInfo(Tag + " " + card + ": option " + (here + 1) + " of the page on screen");
                NativeRunVisitSlots.Choose(display, here);
                return;
            }
            int at = engine.ShopEntries(run, shop.Tab).FindIndex(e => e.Card == card);
            if (at < 0) { NativeRunClassicKit.Log?.LogInfo(Tag + " " + card + ": not an option of " + shop.Tab); return; }
            int page = at / RunShopPages.Size(shop.Tab);
            RunShopTab tab = shop.Tab;
            pendingCard = card;
            pendingTab = tab;
            pendingUntil = Time.realtimeSinceStartup + 8f;
            NativeRunClassicKit.Log?.LogInfo(Tag + " " + card + ": on page " + (page + 1) + " of " + tab + ", turning to it");
            NativeRunShop.Press("deck row " + card + " (page " + (page + 1) + ")", () => NativeRunShop.Actions?.ShowPage?.Invoke(tab, page) == true);
        }
        catch (Exception error) { NativeRunClassicKit.Log?.LogWarning(Tag + " " + card + " not picked: " + error.Message); }
    }

    // ---- remix 8.54 (the user: "click en la carta → cartelito Yes/No"; until then a first click only marked the row and a second one
    // removed the card with no question): on the shop's Remove tab a click on a row opens the client's popup with the card and its
    // price, whatever page it is on; only Yes removes it and pays (RunEngine.ShopRemoveCard), and the page on screen stays.

    private static bool Removes(RunShopState shop) => shop.Tab == RunShopTab.Remove && shop.Place == null && shop.Event == null;

    private static void AskToRemove(AdventureDungeonCrawlDisplay display, RunEngine engine, RunState run, string card)
    {
        RunShopEntry entry = engine.ShopEntries(run, run.Remix.Shop.Tab).FirstOrDefault(e => e.Card == card);
        if (entry == null) { NativeRunClassicKit.Log?.LogInfo(Tag + " " + card + ": not an option of " + run.Remix.Shop.Tab); return; }
        int gold = engine.Balance(run, entry.Currency);
        NativeRunClassicKit.Log?.LogInfo(Tag + " asks to remove " + card + " for " + entry.Price + " " + entry.Currency + " (the run has " + gold + ")");
        NativeRunShop.AskToRemove(display, entry, gold, () =>
        {
            int before = run.Deck.Count;
            NativeRunClassicKit.Log?.LogInfo(Tag + " remove " + card + ": yes");
            NativeRunShop.Press("remove " + card, () => NativeRunShop.Actions?.RemoveCard?.Invoke(card) == true);
            if (NativeRunShop.Open(out _, out RunState after) && after.Deck.Count < before) NativeRunRemixUI.RebuildDeckList(display, "shop removal of " + card);
        });
    }

    // The page a pick turned to is on screen: its card is chosen once the page's cards have come in.
    private static void ChoosePending(AdventureDungeonCrawlDisplay display, RunEngine engine, RunState run)
    {
        if (pendingCard == null) return;
        if (Time.realtimeSinceStartup > pendingUntil || run.Remix.Shop.Tab != pendingTab) { pendingCard = null; return; }
        int index = engine.ShopPage(run).FindIndex(e => e.Card == pendingCard);
        if (index < 0) return;
        string card = pendingCard;
        pendingCard = null;
        if (waiting != null) { try { display.StopCoroutine(waiting); } catch (Exception) { } }
        waiting = display.StartCoroutine(ChooseWhenIn(display, index, card));
    }

    private static IEnumerator ChooseWhenIn(AdventureDungeonCrawlDisplay display, int index, string card)
    {
        float until = Time.realtimeSinceStartup + 4f, steady = 0f;
        while (Time.realtimeSinceStartup < until && display != null)
        {
            bool ready = !NativeRunRemixUI.Choosing && NativeRunVisitSlots.Slot(display.m_playMat, index) != null;
            steady = ready ? steady + Time.unscaledDeltaTime : 0f;
            if (steady >= 0.35f) break;
            yield return null;
        }
        waiting = null;
        if (display == null || display != AdventureDungeonCrawlDisplay.Get()) yield break;
        NativeRunClassicKit.Log?.LogInfo(Tag + " " + card + ": option " + (index + 1) + " of the page it turned to");
        NativeRunVisitSlots.Choose(display, index);
    }
}
