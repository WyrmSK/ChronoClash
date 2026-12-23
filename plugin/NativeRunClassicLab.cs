// remix 8.18: the 8.14 visit screens again, the default (the user's choice after 8.15-8.17), restored from 55e4273b.
// The remix UI v2 screens (NativeRunVisitScreens) show instead with [Remix] VisitScreensV2 = true (NativeRunVisitMode).
using System;
using System.Collections.Generic;
using System.Linq;
using BepInEx.Logging;
using HarmonyLib;
using UnityEngine;
using ScreenBox = RunScreenLayout.Box;

// remix lab UI: the run's lab as the user approved it, "la mesa del alquimista" (remix-ui-design.md, v2-2-laboratorio.png:
// pick 1 of 3 as in the Arena, the money always in sight, violet markers). Drawn on the Dungeon Run screen the lab already
// uses (NativeRunShop: the run's store on the play mat's three treasure slots), with the client's own pieces at run time.
//
// remix 8.12: laid out like the shop (NativeRunScreenFrame, RunScreenLayout: one column centred on the cards, because the
// cards fill the parchment's width and the header sits right on top of them), so the two read as one game:
//   header line: the play mat's header «Laboratorio»; the run's gold as a gold plate right-aligned on the cards, as the
//     shop's (12/12: the lab is paid in gold; the violet dust plate is gone);
//   the cards: the client's three slots with their price ribbons (gold);
//   under the cards, top down:
//   - the markers in one row: Fabricar, Desencantar, Duplicar (violet, the one on screen lit, with what the visit has left,
//     «Desencantar (1)», or why one is closed, grey: «Fabricar: hecho», «Desencantar: mazo mínimo») and «Tienda» on a
//     visit with the shop;
//   - on Craft, the rarity row: one button per rarity the visit offers, tinted its rarity's colour with its price
//     («Épica · 20»), grey with what is missing when the gold does not cover it («Legendaria · faltan 15»), the one on
//     screen lit and pressed. A press shows that rarity's page (one rarity per page): nothing is bought;
//   - the hint: what the tab asks, with the craft page's rarity and price;
//   the actions row on Back's line: «Volver a tirar» (blue, or grey «usado») left, the page arrows «<  1/2  >» centred
//     (remix 13/12, NativeRunPageArrows; «Más» before; on Craft the rarity row takes their place when every page starts a
//     rarity), «Salir del laboratorio» right.
// 8.12 replaced the first lab look (markers stacked above Back, the rarity row squeezed between the header and the cards,
// the money inside the header). Behaviour and data are the lab's own (RunEngineLab, NativeRunShop's popup and purchase):
// this is the look only. Log lines start RUN_LAB_UI. Not live-tested.
//
// remix 8.43: the lab as the user approved it on 14/12 (MAQUETA-LAB-APROBADA, "Sí, así queda"):
//   header line: «Lab — Choose a rarity to craft» (RunLabScreen.Header: what the tab asks beside the title, with a long dash;
//     the hint line under the rows is gone, the client's "Bosses Defeated" panel covered it, and that panel is put away while
//     the lab is up), the gold plate right-aligned as before;
//   the cards with their price tags (NativeRunPriceTags: the client's coin counter, every tag of a page the same size on one line);
//   under the cards: the markers «Craft», «Disenchant (1)», «Duplicate» (crafts and duplicates have no cap since 8.43), one
//     width; on Craft the four rarities, plain buttons of one width with the rarity's gem (the client's own gem mesh, copied
//     from an offered card) and its name only, the page's rarity pressed;
//   the actions row, one centred group under the rarities (remix 8.54, the user: «Leave the lab» over the client's Back covered the
//     deck's card counter): «Reroll» (the cards of every rarity, free once a visit), the page arrows, «Leave the lab».
// remix 8.56: the library shows here too: the craft tab's rarity row, pages and actions, with no markers (it has one tab).
internal static class NativeRunClassicLab
{
    private const string Tag = "RUN_LAB_UI";
    private static ManualLogSource log;
    private static readonly RunShopTab[] LabTabs = { RunShopTab.Craft, RunShopTab.Disenchant, RunShopTab.Duplicate };
    private static readonly Dictionary<RunShopTab, UIBButton> markers = new Dictionary<RunShopTab, UIBButton>();
    private static readonly Dictionary<string, UIBButton> rarityButtons = new Dictionary<string, UIBButton>(StringComparer.Ordinal);
    // The page each rarity button leads to, read when pressed (a button keeps the action it was made with).
    private static readonly Dictionary<string, int> rarityPages = new Dictionary<string, int>(StringComparer.Ordinal);
    private static bool busy;
    private static string lastShown;

    private static readonly System.Reflection.FieldInfo ServerKey = AccessTools.Field(typeof(AdventureDungeonCrawlDisplay), "m_gameSaveDataServerKey");
    // remix 8.43: the client's "Bosses Defeated / Runs Completed" panel, put away while the lab is up (the mock-up has none).
    private static readonly System.Reflection.FieldInfo KillCounter = AccessTools.Field(typeof(AdventureDungeonCrawlDisplay), "m_bossKillCounter");
    private static readonly System.Reflection.FieldInfo BigCard = AccessTools.Field(typeof(AdventureDungeonCrawlRewardOption), "m_bigCardActor");
    private static GameObject killCounter;
    private static readonly Dictionary<string, GameObject> gems = new Dictionary<string, GameObject>(StringComparer.Ordinal);
    private static readonly System.Reflection.MethodInfo Refresh = AccessTools.Method(typeof(AdventureDungeonCrawlDisplay), "SetPlayMatStateFromGameSaveData");

    // The plate's luminance times these (NativeButtonTint): above 1 brightens.
    private static readonly Color Marker = new Color(0.8f, 0.55f, 1.25f), MarkerOn = new Color(1.25f, 0.9f, 1.7f), Off = new Color(0.55f, 0.55f, 0.6f);

    private static string Locale => LocalNativeText.ClientLocale();

    internal static void Init(ManualLogSource logger) => log = logger;

    // The tabs this screen lays out: the lab's and the library's. The ones of them with a page per rarity.
    internal static bool Shows(RunShopTab tab) => RunShopTabs.IsLab(tab) || tab == RunShopTab.Library;
    private static bool ByRarity(RunEngine engine, RunShopTab tab) => tab == RunShopTab.Craft || tab == RunShopTab.Library && !engine.LibraryMixed;

    // The rarity the page on screen starts with. A page of the library never mixes two (RunEngine.Pages).
    private static RunLabRarity Current(List<RunLabRarity> rarities, RunShopTab tab, int page) =>
        rarities.LastOrDefault(r => tab == RunShopTab.Library ? r.Page <= page : r.First <= page * RunShopPages.Size(RunShopTab.Craft)) ?? rarities.FirstOrDefault();

    // ---- The screen (NativeRunShop.ShowButtons calls this once it has made the store's buttons).

    internal static void ButtonsShown(UIBButton back, RunEngine engine, RunState run)
    {
        try
        {
            RunShopState shop = run?.Remix.Shop;
            AdventureDungeonCrawlDisplay display = AdventureDungeonCrawlDisplay.Get();
            if (display == null || back == null || engine == null || shop == null || shop.Event != null || !Shows(shop.Tab) || RunShopTabs.IsLab(shop.Tab) && !shop.Lab) { HideAll(); return; }
            PutAwayKillCounter(display);
            Transform parent = back.transform.parent;
            // The store's own lab tabs give way to the markers.
            bool lab = RunShopTabs.IsLab(shop.Tab);
            foreach (RunShopTab tab in LabTabs) Hide(Find(parent, "SoloStoneRunShopTab" + tab));
            Hide(Find(parent, "SoloStoneRunShopTab" + RunShopTab.Library));
            UIBButton group = Shown(Find(parent, "SoloStoneRunShopGroup"));
            List<RunLabRarity> rarities = ByRarity(engine, shop.Tab) ? engine.LabRarities(run, shop.Tab) : new List<RunLabRarity>();
            int pages = engine.ShopPages(run);
            bool rowCovers = rarities.Count > 0 && rarities.Select(r => r.Page).Distinct().Count() >= pages;
            if (rowCovers) NativeRunPageArrows.HideClassic();
            bool arrows = NativeRunPageArrows.Before != null && NativeRunPageArrows.After != null;
            var states = new List<string>();
            var row = new List<UIBButton>();
            if (lab) foreach (RunShopTab tab in LabTabs)
            {
                if (tab != RunShopTab.Craft || engine.LabCrafts) states.Add(ShowMarker(back, engine, run, tab, row));
                else if (markers.TryGetValue(tab, out UIBButton none)) Hide(none);
            }
            else foreach (UIBButton marker in markers.Values) Hide(marker);
            if (group != null)
            {
                NativeRunClassicKit.Label(group, RunShopScreen.GroupLabel(false, Locale), RunScreenLayout.TabWidth);
                NativeRunClassicKit.Tint(group, null, Color.white);
                row.Add(group);
            }
            int gold = engine.Balance(run);
            var rarityRow = ShowRarities(back, rarities, Current(rarities, shop.Tab, shop.Page), gold);
            string shown = "tab=" + shop.Tab + " page=" + (shop.Page + 1) + "/" + pages + " gold=" + gold + " markers=" + string.Join(",", states)
                + " rarities=" + (rarities.Count == 0 ? "none" : string.Join(",", rarities.Select(r => r.Rarity + ":" + r.Price + "x" + r.Cards + "@p" + (r.Page + 1)
                    + (gold < r.Price ? "(short " + (r.Price - gold) + ")" : ""))))
                + " group=" + (group != null) + " arrows=" + (arrows ? RunPageArrows.Describe(shop.Page, pages) : rowCovers && pages > 1 ? "replaced by rarities" : "none");
            if (shown != lastShown) { lastShown = shown; log?.LogInfo(Tag + " show " + shown); }
            NativeRunScreenFrame.Arrange(display, Tag,
                row.Concat(rarityRow).Concat(NativeRunPageArrows.Arrows).Concat(new[] { NativeRunOfferButtons.RerollButton, NativeRunOfferButtons.SkipButton }),
                () => Build(display, row, rarityRow));
        }
        catch (Exception error) { log?.LogWarning(Tag + " not shown: " + error); HideAll(); }
    }

    private static string ShowMarker(UIBButton back, RunEngine engine, RunState run, RunShopTab tab, List<UIBButton> row)
    {
        markers.TryGetValue(tab, out UIBButton marker);
        marker = Ensure(marker, back, "SoloStoneRunLabTab" + tab, () => Press("tab " + tab, () => NativeRunShop.Actions?.Show?.Invoke(tab) == true));
        string blocked = engine.LabBlocked(run, tab);
        int left = engine.LabLeft(run, tab);
        bool on = tab == run.Remix.Shop.Tab;
        NativeRunOfferButtons.Place(marker, back, 0);
        NativeRunClassicKit.Label(marker, RunLabScreen.ClassicTabLabel(tab.ToString(), left, blocked, Locale), RunScreenLayout.TabWidth);
        marker.gameObject.SetActive(true);
        NativeRunClassicKit.Tint(marker, blocked != null ? "LabOff" : on ? "LabOn" : "Lab", blocked != null ? Off : on ? MarkerOn : Marker);
        marker.SetEnabled(!busy && blocked == null && !on);
        markers[tab] = marker;
        row.Add(marker);
        return tab + (on ? ":on" : blocked != null ? ":" + blocked : left >= 0 ? ":" + left : ":open");
    }

    private static List<UIBButton> ShowRarities(UIBButton back, List<RunLabRarity> rarities, RunLabRarity current, int gold)
    {
        var row = new List<UIBButton>();
        foreach (string rarity in RunLabScreen.Rarities)
        {
            RunLabRarity known = rarities.FirstOrDefault(r => r.Rarity == rarity);
            rarityButtons.TryGetValue(rarity, out UIBButton button);
            if (known == null) { Hide(button); continue; }
            string key = rarity;
            button = Ensure(button, back, "SoloStoneRunLabRarity" + rarity, () => PressRarity(key));
            rarityPages[rarity] = known.Page;
            // remix 8.43 (the approved mock-up): a plain button of the row's one width, the rarity's gem and its name; the price is
            // on the cards. The page's rarity is pressed (lit, not pressable).
            bool on = known == current;
            NativeRunOfferButtons.Place(button, back, 0);
            NativeRunClassicKit.Label(button, GemRoom + RunLabScreen.RarityName(rarity, Locale), RunScreenLayout.RarityWidth);
            button.gameObject.SetActive(true);
            NativeRunClassicKit.Tint(button, on ? "LabRarityOn" : null, on ? RarityOn : Color.white);
            button.SetEnabled(!busy && !on);
            rarityButtons[rarity] = button;
            row.Add(button);
        }
        return row;
    }

    // ---- What goes where (NativeRunScreenFrame lays it out).

    private static RunScreenSpec Build(AdventureDungeonCrawlDisplay display, List<UIBButton> markerRow, List<UIBButton> rarityRow)
    {
        if (!NativeRunShop.Open(out RunEngine engine, out RunState run)) return null;
        RunShopState shop = run.Remix.Shop;
        if (shop.Event != null || !Shows(shop.Tab)) return null;
        UIBButton back = display.m_BackButton;
        var spec = new RunScreenSpec();
        spec.Notes.Add("tab=" + shop.Tab + " page=" + (shop.Page + 1));
        int gold = engine.Balance(run);
        // Header line: the run's gold, as the shop's.
        // remix 8.48: on the client's gold counter, with its coin (NativeRunScreenFrame; the plate while it is being made).
        if (back != null) spec.Gold = gold;
        if (markerRow.Count > 0) spec.Rows.Add(new KeyValuePair<string, List<UIBButton>>("marker", markerRow));
        if (ByRarity(engine, shop.Tab)) spec.Rows.Add(new KeyValuePair<string, List<UIBButton>>("rarity", rarityRow));
        // remix 8.43: what the tab asks is on the header line (RunLabScreen.Header), no hint line under the rows.
        spec.Secondary = NativeRunScreenFrame.Reroll(engine, run, back, Locale);
        NativeRunPageArrows.Fill(spec, back, engine, run);
        spec.Leave = NativeRunOfferButtons.SkipButton;
        var rows = rarityRow.ToList();
        spec.After = (placed, cards, parts, warnings) =>
        {
            var made = new List<string>();
            foreach (UIBButton button in rows)
            {
                string rarity = rarityButtons.FirstOrDefault(p => p.Value == button).Key;
                if (rarity != null && button != null && button.gameObject.activeSelf) made.Add(rarity + ":" + PlaceGem(display, button, rarity));
            }
            if (made.Count > 0) parts.Add("gems " + string.Join(",", made));
        };
        return spec;
    }

    // ---- Presses: the run changes and is saved, the plugin serves it again and the display re-reads it (NativeRunShop.Press).

    private static void PressRarity(string rarity)
    {
        if (!rarityPages.TryGetValue(rarity, out int page)) return;
        Press("rarity " + rarity + " (page " + (page + 1) + ")", () => NativeRunShop.Open(out RunEngine engine, out RunState run) && ByRarity(engine, run.Remix.Shop.Tab)
            && NativeRunShop.Actions?.ShowPage?.Invoke(run.Remix.Shop.Tab, page) == true);
    }

    private static void Press(string what, Func<bool> change)
    {
        if (busy || NativeRunRemixUI.Choosing) { log?.LogInfo(Tag + " " + what + " ignored: a change is under way"); return; }
        busy = true;
        bool replaced = false;
        try
        {
            AdventureDungeonCrawlDisplay display = AdventureDungeonCrawlDisplay.Get();
            var key = (GameSaveKeyId)ServerKey.GetValue(null);
            if (display == null || !NativeRunModes.OwnsKey(key)) { log?.LogInfo(Tag + " " + what + " ignored: not the run screen"); return; }
            foreach (UIBButton button in markers.Values.Concat(rarityButtons.Values))
                if (button != null && button.gameObject.activeSelf) button.SetEnabled(false);
            log?.LogInfo(Tag + " " + what + " pressed");
            if (!change()) { log?.LogInfo(Tag + " " + what + " refused by the run"); return; }
            NativeRunOfferAuras.PageTurned();   // remix 8.43: the page it brings shows its cards at once
            NativeRunModes.Serve(key, GameSaveDataManager.Get().ApplyGameSaveDataUpdate);
            busy = false;
            replaced = NativeRunRemixUI.ReplaceOffer(display, "lab " + what);
            if (!replaced) Refresh.Invoke(display, null);
            log?.LogInfo(Tag + " " + what + " shown" + (replaced ? " (the cards play out, the new ones come in)" : " (page read again)"));
        }
        catch (Exception error) { log?.LogError(Tag + " " + what + " failed: " + error); }
        finally
        {
            busy = false;
            // After a replace the next page's StateSet shows the buttons again; otherwise they are set again now.
            try
            {
                if (!replaced && NativeRunShop.Open(out RunEngine engine, out RunState run))
                    ButtonsShown(AdventureDungeonCrawlDisplay.Get()?.m_BackButton, engine, run);
            }
            catch (Exception) { }
        }
    }

    // ---- Clones.

    private static UIBButton Ensure(UIBButton button, UIBButton back, string name, Action press)
    {
        if (button != null && button.transform.parent == back.transform.parent) return button;
        if (button != null) UnityEngine.Object.Destroy(button.gameObject);
        button = NativeRunOfferButtons.Create(back, name, press);
        NativeRunClassicKit.Remember(button);
        return button;
    }

    private static UIBButton Find(Transform parent, string name)
    {
        if (parent == null) return null;
        Transform child = parent.Find(name);
        return child == null ? null : child.GetComponent<UIBButton>();
    }

    private static UIBButton Shown(UIBButton button) => button != null && button.gameObject.activeSelf ? button : null;

    private static void Hide(UIBButton button)
    {
        if (button != null && button.gameObject.activeSelf) button.gameObject.SetActive(false);
    }

    internal static void HideAll()
    {
        foreach (UIBButton button in markers.Values.Concat(rarityButtons.Values)) Hide(button);
        lastShown = null;
        BringBackKillCounter();
    }

    // ---- remix 8.43: the rarity's gem, the client's "Bosses Defeated" panel.

    // Room at the label's start for the gem (the label is centred on the plate).
    private const string GemRoom = "    ";
    private static readonly Color RarityOn = new Color(1.2f, 1.1f, 0.85f);

    // The rarity's gem at the button's left end: a copy of the gem mesh of an offered card (any card actor carries every
    // rarity's gem), a child of the button so it shows, moves and hides with it. Returns what the log says.
    private static string PlaceGem(AdventureDungeonCrawlDisplay display, UIBButton button, string rarity)
    {
        try
        {
            string key = rarity;
            gems.TryGetValue(key, out GameObject gem);
            if (gem != null && gem.transform.parent != button.transform) { UnityEngine.Object.Destroy(gem); gem = null; }
            if (gem == null)
            {
                Actor actor = NativeRunClassicKit.Options(display).Select(o => o == null ? null : BigCard?.GetValue(o) as Actor)
                    .FirstOrDefault(a => a != null && a.IsShown());
                if (actor == null) return "no card to copy it from";
                gem = NativeRunVisitKit.CopyGem(actor, rarity, button.transform, button.gameObject.layer, "SoloStoneRunLabGem " + rarity);
                if (gem == null) return "the card has no " + rarity + " gem";
                gems[key] = gem;
            }
            gem.SetActive(true);
            Camera view = NativeRunClassicKit.CameraOf(button);
            ScreenBox plate = NativeRunClassicKit.Measure(button);
            if (view == null || plate.Empty) return "button not measured";
            float side = plate.H * 0.62f;
            var want = RunVisitLayout.Box.FromCenter(plate.Left + plate.H * 0.75f, plate.CenterY, side, side);
            float depth = view.WorldToScreenPoint(button.transform.position).z * 0.995f;
            RunVisitLayout.Box got = NativeCurrencyCounter.Fit(gem, view, want, depth);
            return got.Empty ? "not drawn" : got.ToString();
        }
        catch (Exception error) { return "failed: " + error.Message; }
    }

    private static void PutAwayKillCounter(AdventureDungeonCrawlDisplay display)
    {
        try
        {
            if (!(KillCounter?.GetValue(display) is Component panel) || panel == null) return;
            if (panel.gameObject.activeSelf) { killCounter = panel.gameObject; killCounter.SetActive(false); log?.LogInfo(Tag + " the client's kill counter put away"); }
        }
        catch (Exception error) { log?.LogWarning(Tag + " kill counter not put away: " + error.Message); }
    }

    private static void BringBackKillCounter()
    {
        if (killCounter == null) return;
        try { killCounter.SetActive(true); } catch (Exception) { }
        killCounter = null;
    }
}
