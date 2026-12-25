using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using Kit = NativeRunVisitKit;
using L = RunVisitLayout;
using Mock = RunVisitLayout.Box;
using ScreenBox = RunVisitLayout.Box;

// remix UI v2: a random event, «el retrato grande» (v2-3-eventos.png), on the visit grid (NativeRunVisitScreens):
//   frame: the character's title on the plaque («El herrero», a boss by its hero's name), the gold top-right;
//   left: the character's portrait (a copy of the play mat's boss portrait showing the event's card), its name plate, and
//     its line in the client's speech bubble; its voice plays once (NativeRunShop.Voice);
//   right: what to do, then one wide plate per choice: the choice's card in small at its left, its name, what it does and
//     what it costs (gold; red when it costs max Health or the gold does not cover it, the plate grey and locked; green
//     when it pays); a click on the plate (or on the card) takes it, after the client's popup;
//   bottom-right: the way out («Seguir el camino», «Dejarlo ir» with the thief).
// Behaviour and data are the event's (RunEvents, NativeRunShop's popup and choice). Not live-tested.
internal static class NativeRunEventScreen
{
    private static string Locale => NativeRunVisitScreens.Locale;
    private static readonly Color Dusk = new Color(0.95f, 0.85f, 0.8f);

    internal static Func<int, Mock?> Lay(AdventureDungeonCrawlDisplay display, RunEngine engine, RunState run)
    {
        RunShopState shop = run.Remix.Shop;
        List<RunShopEntry> page = engine.ShopPage(run);
        Kit.Backdrop("Event", Dusk);
        Kit.DeckPanel(false);
        Kit.ResetDeckRows();
        string boss = shop.Event == RunEventIds.Boss ? NativeRunVisitScreens.Name(shop.EventCard) : null;
        NativeRunVisitScreens.Frame(engine, run, RunEventScreen.Title(shop.Event, Locale, boss), null);
        Kit.Note("event=" + shop.Event + " card=" + shop.EventCard + " page=" + (shop.Page + 1) + "/" + engine.ShopPages(run));
        // Left: the character.
        if (shop.EventCard != null)
        {
            // 8.17: no talk balloon (the user wants every talk balloon gone): the portrait and its name only.
            Kit.Portrait("Event", shop.EventCard, L.Portrait, boss ?? NativeRunVisitScreens.Name(shop.EventCard));
        }
        // Right: what to do, then the choices.
        Kit.Text("EventAsk", RunEventScreen.Ask(shop.Event, Locale, shop.EventTarget == null ? null : NativeRunVisitScreens.Name(shop.EventTarget)),
            L.EventSay, L.T4, Kit.TextLight, Kit.Align.Left, true);
        int gold = engine.Balance(run);
        var plates = new List<ScreenBox>();
        int shown = Math.Min(page.Count, 3);
        for (int i = 0; i < shown; i++)
        {
            RunShopEntry entry = page[i];
            Mock plate = L.Option(i, shown);
            int price = entry.Earn ? 0 : entry.Price;
            bool locked = price > engine.Balance(run, entry.Currency);
            int index = i;
            Kit.Button("Option" + i, "", plate, locked ? "Locked" : "Option", locked ? Kit.Grey : Kit.Cream,
                locked ? (Action)null : () => NativeRunVisitSlots.Choose(AdventureDungeonCrawlDisplay.Get(), index));
            string label = NativeRunShop.EventChoiceLabel(entry);
            Kit.Text("OptionTitle" + i, NativeRunVisitScreens.Name(entry.Card), L.OptionTitle(plate), L.T4, Kit.TextDark, Kit.Align.Left, false, Kit.Z(-3));
            Kit.Text("OptionLine" + i, label, L.OptionLine(plate), L.T6, Kit.TextDark, Kit.Align.Left, true, Kit.Z(-3));
            Kit.Text("OptionCost" + i, Cost(entry, gold, locked), L.OptionCost(plate), L.T5,
                locked || RunEventScreen.CostsSomething(entry.Amount, price, gold) && entry.Amount < 0 ? Kit.TextRed : entry.Earn || price == 0 && entry.Amount > 0 ? Kit.TextGreen : Kit.TextGold,
                Kit.Align.Right, false, Kit.Z(-3));
            plates.Add(Kit.S(plate));
        }
        NativeRunPageArrows.ShowVisit(engine, run);
        NativeRunVisitScreens.Leave(RunEventScreen.LeaveLabel(shop.Event, Locale));
        // The help balloon under the choices (when there is room for it).
        Mock tip = L.EventTip(shown);
        Kit.Hover(plates, under =>
        {
            if (under < 0 || tip.Empty) { Kit.HideTip("Option"); return; }
            RunShopEntry entry = page[under];
            Kit.Tip("Option", NativeRunVisitScreens.Name(entry.Card), NativeRunShop.EventChoiceLabel(entry) + "\n" + RunVisitTexts.TapToChoose(Locale), tip);
        });
        return i => i >= 0 && i < shown ? L.OptionCard(L.Option(i, shown)) : (Mock?)null;
    }

    // ---- The result (step 4 of the mock-up): «Recibiste», the chosen card big (the option's own m_bigCardActor, moved to
    // the result's box), what it did, and «Continuar»; Continuar takes the choice (the save, then the client's flight into
    // the deck or the relics, as any choice). The portrait and the title stay.

    private static bool continuing;

    internal static void ShowResult(AdventureDungeonCrawlDisplay display, int index, string after, Action take)
    {
        if (display == null || NativeRunVisitScreens.FellBack || !NativeRunShop.Open(out RunEngine engine, out RunState run) || !Kit.Begin(display, "event result")) { take(); return; }
        continuing = false;
        RunShopState shop = run.Remix.Shop;
        // The card on the result is the option itself: no second click on it while the result is up.
        foreach (var option in NativeRunVisitSlots.Options(display.m_playMat)) { try { option.DisableInteraction(); } catch (Exception) { } }
        try
        {
            Kit.HideTip("Option");
            string boss = shop.Event == RunEventIds.Boss ? NativeRunVisitScreens.Name(shop.EventCard) : null;
            NativeRunVisitScreens.Frame(engine, run, RunEventScreen.Title(shop.Event, Locale, boss), null);
            if (shop.EventCard != null) Kit.Portrait("Event", shop.EventCard, L.Portrait, boss ?? NativeRunVisitScreens.Name(shop.EventCard));
            Kit.Text("Received", RunVisitTexts.Received(Locale), L.Received, L.T3, Kit.TextGold);
            if (!string.IsNullOrEmpty(after)) Kit.Text("ResultAfter", after, L.ResultAfter, L.T5, Kit.TextLight, Kit.Align.Center, true);
            Kit.Button("Continue", RunVisitTexts.Continue(Locale), L.Leave, "Confirm", Kit.Green, () =>
            {
                if (continuing) return;
                continuing = true;
                Kit.DeckPanelHome();
                take();
            });
            Kit.Note("result of choice " + (index + 1));
        }
        catch (Exception error) { Kit.Warn("event result not laid out: " + error.Message); }
        Kit.End();
        NativeRunVisitSlots.Where = i => i == index ? L.ResultCard : (Mock?)null;
        NativeRunVisitSlots.Lay(display.m_playMat);
        Kit.Guard(false, null, why => { NativeRunVisitScreens.FallBack(why); if (!continuing) { continuing = true; take(); } });
    }

    // What a choice costs, on its plate: its price (red with what is missing), what it pays, or «Gratis».
    private static string Cost(RunShopEntry entry, int gold, bool locked)
    {
        if (PluginText.IsChinese(Locale))
        {
            if (entry.Earn) return PluginText.Get(Locale, "run.event.cost.earn", "+{0} gold", entry.Price);
            if (entry.Price <= 0) return entry.Amount < 0
                ? PluginText.Get(Locale, "run.event.unit.max-health-negative", "{0} max Health", entry.Amount)
                : PluginText.Get(Locale, "run.event.choice.free", "Free");
            return locked ? RunShopCounter.ShortPrice(entry.Price, gold, Locale, entry.Currency) : RunShopScreen.Price(entry.Price, Locale, entry.Currency);
        }
        if (entry.Earn) return "+" + entry.Price + (Es ? " de oro" : " gold");
        if (entry.Price <= 0) return entry.Amount < 0 ? entry.Amount + (Es ? " vida máx." : " max Health") : Es ? "Gratis" : "Free";
        return locked ? RunShopCounter.ShortPrice(entry.Price, gold, Locale, entry.Currency) : RunShopScreen.Price(entry.Price, Locale, entry.Currency);
    }

    private static bool Es => (Locale ?? "").StartsWith("es", StringComparison.OrdinalIgnoreCase);
}
