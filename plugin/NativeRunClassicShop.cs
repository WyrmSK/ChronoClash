// remix 8.18: the 8.14 visit screens again, the default (the user's choice after 8.15-8.17), restored from 55e4273b.
// The remix UI v2 screens (NativeRunVisitScreens) show instead with [Remix] VisitScreensV2 = true (NativeRunVisitMode).
using System;
using System.Collections.Generic;
using System.Linq;
using BepInEx.Logging;
using UnityEngine;
using ScreenBox = RunScreenLayout.Box;

// remix 8.12: the run shop, «el mostrador del mercader» (the user's approved design, remix-ui-design.md, v2-1-tienda.png),
// adapted to the Dungeon Run screen it lives on (RunScreenLayout says why: the cards fill the parchment's width, so the
// screen is one column centred on them). It replaces 8.11's counter (NativeRunShopCounter), which the user found cluttered,
// overlapping and partly off screen. Every piece is the client's own, made at run time (NativeRunClassicKit):
//   header line: the play mat's header «Tienda de la run» and, remix 8.54, what the tab asks beside it (RunShopCounter.Header), the
//     run's gold with its coin at the right (the run's one currency since 12/12: the dust plate beside it is gone);
//   the cards: the client's three slots, each with its price ribbon (red with «faltan N» when the gold does not cover it);
//   under the cards, top down: the tabs in one row (Cartas · 5, Afijos · 9, Quitar carta · 16, Reliquias · 3, and
//     Laboratorio on a visit with the lab), one width, the tab on screen lit gold;
//   the actions row on Back's line, one centred group (remix 8.54): «Volver a tirar · gratis» (blue; grey «· usado» once used),
//     the page arrows «<  1/2  >» (remix 13/12, NativeRunPageArrows; «Más (1/2)» before), «Salir de la tienda».
// Nothing stays in the old stack above Back, and nothing sits beside the cards or over the right panel. 8.18: the merchant
// no longer greets (8.14's innkeeper quote): the user wants every talk balloon gone.
// Behaviour and data are the shop's (NativeRunShop, RunEngineShop): only the look changed. NativeRunScreenFrame lays it out
// (the lab and the events use the same frame). Log lines start RUN_SHOP_UI. Not live-tested.
internal static class NativeRunClassicShop
{
    private const string Tag = "RUN_SHOP_UI";
    private static ManualLogSource log;

    // The plate's luminance times these (NativeButtonTint): above 1 brightens.
    internal static readonly Color TabOn = new Color(1.45f, 1.15f, 0.5f), Gold = new Color(1.7f, 1.3f, 0.45f), Violet = new Color(1.15f, 0.75f, 1.65f);

    private static string Locale => NativeRunClassicKit.Locale;

    internal static void Init(ManualLogSource logger) { log = logger; NativeRunClassicKit.Log = logger; }

    // NativeRunShop.ShowButtons has made the tabs and the page arrows (in the old stack above Back): on a shop tab, the frame
    // hides them and the offer buttons until the cards have landed, then lays the screen out. Lab and event visits have their own.
    internal static void Arrange(AdventureDungeonCrawlDisplay display, RunEngine engine, RunState run, List<UIBButton> tabs)
    {
        try
        {
            RunShopState shop = run?.Remix.Shop;
            if (display == null || shop == null || shop.Event != null || NativeRunClassicLab.Shows(shop.Tab)) return;
            var order = tabs.Where(b => b != null && b.gameObject.activeSelf).ToList();
            NativeRunScreenFrame.Arrange(display, Tag, order.Concat(NativeRunPageArrows.Arrows).Concat(new[] { NativeRunOfferButtons.RerollButton, NativeRunOfferButtons.SkipButton }),
                () => Build(display, order));
        }
        catch (Exception error) { log?.LogWarning(Tag + " not arranged: " + error.Message); }
    }

    internal static void Hide() => NativeRunScreenFrame.Hide();

    // ---- What goes where (NativeRunScreenFrame lays it out).

    private static RunScreenSpec Build(AdventureDungeonCrawlDisplay display, List<UIBButton> tabs)
    {
        if (!NativeRunShop.Open(out RunEngine engine, out RunState run)) return null;
        RunShopState shop = run.Remix.Shop;
        if (shop.Event != null || NativeRunClassicLab.Shows(shop.Tab)) return null;
        UIBButton back = display.m_BackButton;
        var spec = new RunScreenSpec();
        spec.Notes.Add("tab=" + shop.Tab + " page=" + (shop.Page + 1));
        // Header line: the run's gold.
        if (back != null)
        {
            // remix 8.48: on the client's gold counter, with its coin (NativeRunScreenFrame; the plate while it is being made).
            spec.Gold = engine.Balance(run);
            // remix 8.19: a black market tab also says what is left to pay with (curses, max Health, pacts), in violet.
            string dark = engine.ShopEntries(run, shop.Tab).Select(e => e.Currency).FirstOrDefault(RunPlaceCurrency.IsDark);
            if (dark != null) spec.Counters.Add(NativeRunClassicKit.Plate(back, "Dark", RunPlaceScreen.Counter(dark, engine.Balance(run, dark), Locale), "RunDark", Violet));
        }
        // Under the cards: the tabs (the one on screen lit gold). What the tab asks is on the header line (NativeRunShop.Header).
        foreach (UIBButton tab in tabs) NativeRunClassicKit.Tint(tab, IsCurrent(tab, shop.Tab) ? "RunTabOn" : null, TabOn);
        spec.Rows.Add(new KeyValuePair<string, List<UIBButton>>("tab", tabs));
        // The actions row.
        spec.Secondary = NativeRunScreenFrame.Reroll(engine, run, back, Locale);
        NativeRunPageArrows.Fill(spec, back, engine, run);
        spec.Leave = NativeRunOfferButtons.SkipButton;
        return spec;
    }

    private static bool IsCurrent(UIBButton tab, RunShopTab current) => tab != null && tab.name == "SoloStoneRunShopTab" + current;

    // ---- 8.14's buttons (NativeRunShop.ShowButtons then): above Back, Skip and Reroll (the offer's own), the tabs of the
    // group on screen, the other group behind one button, and the page arrows; then the screen lays them out (Arrange, the
    // lab's ButtonsShown). An event has no frame: its arrows and page count stay on one line of that stack.

    private static readonly Dictionary<RunShopTab, UIBButton> tabButtons = new Dictionary<RunShopTab, UIBButton>();
    private static UIBButton groupButton;
    private static RunShopTab groupTarget;

    internal static void ShowButtons(UIBButton back, RunEngine engine, RunState run)
    {
        if (back == null || engine == null || run == null) { HideAll(); return; }
        NativeRunVisitClient.Show(AdventureDungeonCrawlDisplay.Get());
        int slot = 2 + (engine.RerollsLeft(run) > 0 ? 1 : 0);
        bool labNow = RunShopTabs.IsLab(run.Remix.Shop.Tab);
        var all = run.Remix.Shop.Event != null ? new List<RunShopTab>() : engine.ShopTabs(run);
        var tabs = all.Where(t => RunShopTabs.IsLab(t) == labNow).ToList();
        bool counter = run.Remix.Shop.Event == null && !labNow;
        var markers = new List<UIBButton>();
        foreach (RunShopTab tab in Enum.GetValues(typeof(RunShopTab)))
        {
            tabButtons.TryGetValue(tab, out UIBButton button);
            RunShopTab pressed = tab;
            string label = counter && tabs.Contains(tab) ? RunShopCounter.Marker(tab.ToString(), engine.ShopEntries(run, tab).Count, Locale)
                : RunShopScreen.TabLabel(tab.ToString(), Locale);
            button = Place(button, tabs.Contains(tab), back, "SoloStoneRunShopTab" + tab, label,
                tabs.Contains(tab) ? slot++ : 0, () => NativeRunShop.Press("tab " + pressed, () => NativeRunShop.Actions?.Show?.Invoke(pressed) == true), counter ? RunShopCounter.MarkerWidth : 1f);
            if (counter && tabs.Contains(tab)) markers.Add(button);
            tabButtons[tab] = button;
            if (button != null && button.gameObject.activeSelf) button.SetEnabled(tab != run.Remix.Shop.Tab);
        }
        var others = all.Where(t => RunShopTabs.IsLab(t) != labNow).ToList();
        // The button keeps the action it was made with, so it reads the target when pressed.
        groupTarget = others.FirstOrDefault();
        groupButton = Place(groupButton, others.Count > 0, back, "SoloStoneRunShopGroup", RunShopScreen.GroupLabel(!labNow, Locale),
            others.Count > 0 ? slot++ : 0, () => { RunShopTab target = groupTarget; NativeRunShop.Press("tab " + target, () => NativeRunShop.Actions?.Show?.Invoke(target) == true); },
            counter ? RunShopCounter.MarkerWidth : 1f);
        if (counter && others.Count > 0) markers.Add(groupButton);
        NativeRunPageArrows.ShowClassic(back, engine, run, slot, run.Remix.Shop.Event != null);
        Arrange(AdventureDungeonCrawlDisplay.Get(), engine, run, markers);
        NativeRunClassicLab.ButtonsShown(back, engine, run);
        // remix 8.43: a tab that picks one of the deck's cards picks it from the deck column too.
        NativeRunDeckPick.Show(AdventureDungeonCrawlDisplay.Get(), engine, run);
    }

    private static UIBButton Place(UIBButton button, bool shown, UIBButton back, string name, string label, int slot, Action press, float width = 1f)
    {
        if (!shown)
        {
            if (button != null) button.gameObject.SetActive(false);
            return button;
        }
        if (button == null || button.transform.parent != back.transform.parent)
        {
            if (button != null) UnityEngine.Object.Destroy(button.gameObject);
            button = NativeRunOfferButtons.Create(back, name, press);
        }
        button.SetText(label);
        NativeButtonKit.Fit(button, width);
        NativeRunOfferButtons.Place(button, back, slot);
        button.gameObject.SetActive(true);
        return button;
    }

    internal static void HideAll()
    {
        Hide();
        foreach (var button in tabButtons.Values) if (button != null) button.gameObject.SetActive(false);
        NativeRunPageArrows.HideClassic();
        if (groupButton != null) groupButton.gameObject.SetActive(false);
        NativeRunClassicLab.HideAll();
        NativeRunDeckPick.Reset();
        NativeRunVisitClient.Hide();
    }
}
