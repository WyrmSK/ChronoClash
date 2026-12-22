using System;
using System.Collections.Generic;
using System.Linq;
using BepInEx.Logging;
using UnityEngine;
using Kit = NativeRunVisitKit;
using L = RunVisitLayout;
using Mock = RunVisitLayout.Box;

// remix UI v2: the run's lab, «la mesa del alquimista» (v2-2-laboratorio.png), on the visit grid (NativeRunVisitScreens):
//   frame: «Laboratorio», what the tab asks as the subtitle, the run's gold (12/12: the lab is paid in gold, no dust);
//   left column: the markers Fabricar, Desencantar, Duplicar (violet, the one on screen lit, grey with why when closed:
//     «Fabricar: hecho», «Desencantar: mazo mínimo»), and «Tienda» at the bottom on a visit with the shop;
//   right column: the deck list (the client's deck panel), its rows clickable on Desencantar and Duplicar;
//   Fabricar: one button per rarity the visit offers, tinted its rarity's colour, with its price (grey with what is missing
//     when the gold does not cover it), the one on screen lit; three big cards (pick 1 of 3, as in the Arena) with their
//     gold price; once the visit's craft is used, the stamp «YA FABRICASTE EN ESTA VISITA»;
//   Desencantar: the card picked in the deck list, big, what it pays and the red «Desencantar · +N» (the client's
//     dissipate when taken);
//   Duplicar: the card picked, an arrow and its copy (faded), the green «Duplicar · N».
// Behaviour and data are the lab's own (RunEngineLab, NativeRunShop's popup and purchase). Log lines start RUN_VISIT_UI.
// Not live-tested.
internal static class NativeRunLab
{
    internal sealed class LabActions
    {
        // Shows the craft tab's page `page` (a rarity's first page); false when the run refused.
        internal Func<int, bool> ShowCraftPage;
    }

    internal static LabActions Actions;

    private const string Tag = "RUN_LAB_UI";
    private static ManualLogSource log;
    private static readonly RunShopTab[] LabTabs = { RunShopTab.Craft, RunShopTab.Disenchant, RunShopTab.Duplicate };
    private static readonly Color Violet = new Color(0.9f, 0.72f, 1.3f);
    // The plate's luminance times these (NativeButtonTint): above 1 brightens.
    private static readonly Dictionary<string, Color> RarityColours = new Dictionary<string, Color>(StringComparer.Ordinal) {
        { "COMMON", new Color(1.0f, 1.0f, 1.05f) }, { "RARE", new Color(0.45f, 0.8f, 1.75f) },
        { "EPIC", new Color(1.2f, 0.55f, 1.65f) }, { "LEGENDARY", new Color(1.75f, 1.0f, 0.3f) },
    };

    private static string Locale => LocalNativeText.ClientLocale();

    internal static void Install(ManualLogSource logger)
    {
        log = logger;
        log.LogInfo(Tag + " installed");
    }

    // The header (NativeRunShop.Header asks here first on the lab's tabs): the screen's title; remix 8.43, on the 8.14 screens,
    // with what the tab asks beside it ("Lab — Choose a rarity to craft", RunLabScreen.Header).
    internal static string Header(RunEngine engine, RunState run)
    {
        RunShopState shop = run?.Remix.Shop;
        if (engine == null || shop == null || !RunShopTabs.IsLab(shop.Tab)) return null;
        return NativeRunVisitMode.V2 ? RunLabScreen.Title(Locale) : RunLabScreen.Header(shop.Tab.ToString(), Locale);
    }

    // The rarity the craft page starts with.
    private static RunLabRarity Current(List<RunLabRarity> rarities, int page) =>
        rarities.LastOrDefault(r => r.First <= page * RunShopPages.Size(RunShopTab.Craft)) ?? rarities.FirstOrDefault();

    internal static Func<int, Mock?> Lay(AdventureDungeonCrawlDisplay display, RunEngine engine, RunState run)
    {
        RunShopState shop = run.Remix.Shop;
        List<RunShopEntry> page = engine.ShopPage(run);
        int gold = engine.Balance(run);
        List<RunLabRarity> rarities = shop.Tab == RunShopTab.Craft ? engine.LabRarities(run) : new List<RunLabRarity>();
        RunLabRarity rarity = Current(rarities, shop.Page);
        Kit.Backdrop("Lab", Violet);
        string subtitle = shop.Tab == RunShopTab.Craft ? RunLabScreen.Hint(shop.Tab.ToString(), gold, rarity?.Rarity, rarity?.Price ?? 0, Locale)
            : page.Count == 0 ? RunLabScreen.Hint(shop.Tab.ToString(), gold, null, 0, Locale) : RunVisitTexts.PickFromDeck(shop.Tab.ToString(), Locale);
        NativeRunVisitScreens.Frame(engine, run, RunLabScreen.Title(Locale), subtitle);
        Kit.Note("tab=" + shop.Tab + " page=" + (shop.Page + 1) + "/" + engine.ShopPages(run) + " gold=" + gold
            + " rarities=" + string.Join(",", rarities.Select(r => r.Rarity + ":" + r.Price + "@p" + (r.Page + 1))));
        // Left column: the markers.
        for (int i = 0; i < LabTabs.Length; i++)
        {
            RunShopTab tab = LabTabs[i];
            string blocked = engine.LabBlocked(run, tab);
            NativeRunVisitScreens.Marker("Lab" + tab, RunLabScreen.TabLabel(tab.ToString(), engine.LabLeft(run, tab), blocked, Locale), L.Tab(i),
                tab == shop.Tab, blocked != null && tab != shop.Tab, "Lab", Kit.Violet, () => NativeRunVisitScreens.ShowTab(tab));
        }
        if (!shop.NoShop)
            NativeRunVisitScreens.Marker("ToShop", RunShopScreen.GroupLabel(false, Locale), L.TabBottom, false, false, "Shop", Kit.Brown,
                () => NativeRunVisitScreens.ShowTab(engine.ShopTabs(run).FirstOrDefault(t => !RunShopTabs.IsLab(t))));
        NativeRunVisitScreens.Reroll(engine, run);
        NativeRunVisitScreens.Leave(RunVisitTexts.Leave(Locale));
        Kit.DeckPanel(true);
        switch (shop.Tab)
        {
            case RunShopTab.Craft: return Craft(engine, run, page, rarities, rarity, gold);
            case RunShopTab.Disenchant:
            case RunShopTab.Duplicate: return OneCard(engine, run, page, shop.Tab);
            default: return null;
        }
    }

    // ---- Fabricar: the rarity buttons, three big cards.

    private static Func<int, Mock?> Craft(RunEngine engine, RunState run, List<RunShopEntry> page, List<RunLabRarity> rarities, RunLabRarity current, int gold)
    {
        Kit.ResetDeckRows();
        for (int i = 0; i < rarities.Count; i++)
        {
            RunLabRarity known = rarities[i];
            bool on = known == current, short_ = gold < known.Price;
            Color colour = short_ ? Kit.Grey : RarityColours.TryGetValue(known.Rarity, out Color c) ? c * (on ? 1.2f : 0.85f) : Kit.Brown;
            colour.a = 1f;
            int target = known.Page;
            Mock box = L.Rarity(i, rarities.Count);
            Kit.Button("Rarity" + known.Rarity, "     " + RunLabScreen.RarityLabel(known.Rarity, known.Price, gold, Locale), box,
                short_ ? "Short" : known.Rarity + (on ? "On" : ""), colour,
                on ? (Action)null : () => Press("rarity " + known.Rarity, () => Actions?.ShowCraftPage?.Invoke(target) == true));
            // The rarity's gem, the client's own (from a card on the page, with that rarity's offset and tint).
            Kit.Gem("Rarity" + i, () => NativeRunVisitSlots.CardOf(NativeRunVisitSlots.Slot(AdventureDungeonCrawlDisplay.Get()?.m_playMat, 0)), known.Rarity, L.GemOn(box));
        }
        if (engine.LabBlocked(run, RunShopTab.Craft) == "done")
            Kit.Button("Crafted", RunVisitTexts.Crafted(Locale), L.CraftedStamp, "Locked", Kit.Grey, null);
        int count = page.Count;
        NativeRunShopScreen.Tips(engine, run, page, i => L.BigCard(i, count), card => L.BigCardTip, RunVisitTexts.TapToCraft(Locale));
        return i => i >= 0 && i < count ? L.BigCard(i, count) : (Mock?)null;
    }

    // ---- Desencantar and Duplicar: the deck card picked in the deck list, big in the middle, and the action.

    private static Func<int, Mock?> OneCard(RunEngine engine, RunState run, List<RunShopEntry> page, RunShopTab tab)
    {
        var entries = engine.ShopEntries(run, tab);
        var open = new HashSet<string>(entries.Select(e => e.Card));
        RunShopEntry entry = page.FirstOrDefault();
        Kit.DeckRows(card => entry != null && card == entry.Card ? Kit.RowState.Lit : open.Contains(card) ? Kit.RowState.Plain : Kit.RowState.Grey,
            card => { int at = NativeRunVisitScreens.EntryOf(entries, card, tab, run.Remix.Shop.Page); if (at >= 0) NativeRunVisitScreens.ShowPage(tab, at / RunShopPages.Size(tab)); },
            card => null);
        if (entry == null) return null;
        AdventureDungeonCrawlDisplay display = AdventureDungeonCrawlDisplay.Get();
        if (tab == RunShopTab.Disenchant)
        {
            Kit.Text("LabLine", RunVisitTexts.DisenchantPays(entry.Price, Locale), L.CentreLine, L.T4, Kit.TextViolet);
            Kit.Text("LabNote", RunVisitTexts.DisenchantNote(Locale), L.CentreNote, L.T6, Kit.TextMuted);
            Kit.Button("LabAction", RunVisitTexts.DisenchantButton(entry.Price, Locale), L.Primary, "Danger", Kit.Red, () => NativeRunVisitSlots.Choose(display, 0));
            return i => i == 0 ? L.DisenchantCard : (Mock?)null;
        }
        int gold = engine.Balance(run);
        bool short_ = gold < entry.Price;
        Kit.Text("LabArrow", "→", L.DuplicateArrow, L.T1, Kit.TextViolet);
        Kit.Text("LabNote", short_ ? RunVisitTexts.Short(entry.Price - gold, RunCurrency.Gold, Locale) : RunVisitTexts.DuplicateNote(entry.Price, Locale),
            L.CentreNote, L.T6, short_ ? Kit.TextRed : Kit.TextMuted);
        Kit.Button("LabAction", RunVisitTexts.DuplicateButton(entry.Price, Locale), L.Primary, short_ ? "Locked" : "Confirm", short_ ? Kit.Grey : Kit.Green,
            short_ ? (Action)null : () => NativeRunVisitSlots.Choose(display, 0));
        // The copy: the card's own actor, copied and faded, once it has loaded.
        Kit.CardCopyWhenShown("Duplicate", () => NativeRunVisitSlots.CardOf(NativeRunVisitSlots.Slot(display?.m_playMat, 0)), L.DuplicateCopy);
        return i => i == 0 ? L.DuplicateCard : (Mock?)null;
    }

    private static void Press(string what, Func<bool> change) => NativeRunShop.Press(what, change);

    internal static void HideAll() { }
}
