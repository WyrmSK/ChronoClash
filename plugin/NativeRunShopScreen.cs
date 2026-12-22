using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using BepInEx.Logging;
using UnityEngine;
using Kit = NativeRunVisitKit;
using L = RunVisitLayout;
using Mock = RunVisitLayout.Box;
using ScreenBox = RunVisitLayout.Box;

// remix UI v2: the run's three visit screens as the user approved them (remix-ui-design.md, v2-1-tienda.png,
// v2-2-laboratorio.png, v2-3-eventos.png), on the mock-up's 1280 x 720 grid (RunVisitLayout) with the client's own pieces
// made at run time (NativeRunVisitKit). The 8.12 screens were the play mat with our buttons stacked around its cards; these
// are the mock-ups: a frame (run info top-left, the title plaque top-centre, the gold top-right, Reroll bottom-left,
// Leave bottom-right), the markers in the left column and each screen's own centre and right column.
// NativeRunShop.StateSet shows the screen of the visit on screen (Show); NativeRunShop.HideAll takes it down.
internal static class NativeRunVisitScreens
{
    internal static ManualLogSource Log;
    internal static string Locale => LocalNativeText.ClientLocale();

    internal static void Init(ManualLogSource logger)
    {
        Log = logger; Kit.Log = logger; NativeRunScreenKit.Log = logger; NativeCurrencyCounter.Log = logger;
        // A counter that waited for the client's frame: the visit on screen is laid out again with it.
        NativeCurrencyCounter.Ready += () => { if (Kit.Up && Kit.ScreenName != "event result" && !NativeRunRemixUI.Choosing) Relay(); };
    }

    // The visit on screen laid out again (a counter came, the client set its screen up).
    internal static void Relay()
    {
        if (NativeRunShop.Open(out RunEngine engine, out RunState run)) Show(AdventureDungeonCrawlDisplay.Get(), engine, run);
    }

    internal static void Show(AdventureDungeonCrawlDisplay display, RunEngine engine, RunState run)
    {
        RunShopState shop = run?.Remix.Shop;
        if (display == null || engine == null || shop == null) return;
        // A visit whose layout failed its check stays on the client's offer screen (8.14) to its end.
        if (FellBack) { Kit.Clear(); return; }
        string name = shop.Event != null ? "event" : RunShopTabs.IsLab(shop.Tab) ? "lab" : "shop";
        bool first = !Kit.OnVisit;
        if (!Kit.Begin(display, name)) { FallBack("no camera to lay the visit out"); return; }
        Func<int, Mock?> where = null;
        try
        {
            if (shop.Event != null) where = NativeRunEventScreen.Lay(display, engine, run);
            else if (RunShopTabs.IsLab(shop.Tab)) where = NativeRunLab.Lay(display, engine, run);
            else where = NativeRunShopScreen.Lay(display, engine, run);
        }
        catch (Exception error) { Kit.Warn("screen not laid out: " + error); }
        Kit.End();
        NativeRunVisitSlots.Where = where;
        NativeRunVisitSlots.Lay(display.m_playMat);
        // The way out checked (the client's Back stays when ours cannot be clicked); a visit just shown is laid out once
        // more first, as the client may still be setting the run screen up (8.15: a run resumed on a visit).
        // A layout that fails its check (a piece off the stage or measured absurd, the way out covered) falls back.
        Kit.Guard(first, () => { if (!NativeRunRemixUI.Choosing) Relay(); }, FallBack);
    }

    // ---- Never unusable (8.16: a shop laid out wrong at 21:9 left only the client's Back): when the visit's layout fails its
    // check, the visit falls back on its own to the 8.14 presentation, the client's offer screen: its option cards where the
    // client puts them (the page's first three), its Back, the run's Skip (leave) and Reroll above Back, the play mat's
    // header. Until the visit ends (another visit, or no visit: NativeRunShop.HideAll resets it with the screen).

    private static string fellBackVisit;

    private static string VisitId(RunState run) => run == null ? null : run.Seed + "/" + run.Remix.Shop.Visit;

    // remix 8.18: with [Remix] VisitScreensV2 off every visit is on the 8.14 screens, as a fallen-back one.
    internal static bool FellBack => !NativeRunVisitMode.V2 || (fellBackVisit != null && NativeRunShop.Open(out _, out RunState run) && VisitId(run) == fellBackVisit);

    // 8.17: the fallback ran while the client's option cards were still coming in: its intro walks the play mat's option
    // list, the clones were taken out of that list under it, the intro stopped with the client's click blocker up and the
    // cards hidden, and nothing could be clicked. Now our pieces go at once, the client's list is touched only once the
    // client is done (Kit.ClientBusy), and the screen left is checked: the option cards shown, the client's blocker down,
    // nothing of ours catching clicks, a click on Skip (or Back) and on a card reaching it. A screen that fails that check
    // leaves the visit (Skip), with a line in the log; it never stays frozen.
    internal static void FallBack(string why)
    {
        try
        {
            if (!NativeRunShop.Open(out _, out RunState run) || VisitId(run) == fellBackVisit) return;
            string visit = fellBackVisit = VisitId(run);
            Log?.LogWarning(Kit.Tag + " " + (Kit.ScreenName ?? "visit") + " falls back to the client's offer screen (8.14): " + why);
            Kit.Clear();
            AdventureDungeonCrawlDisplay display = AdventureDungeonCrawlDisplay.Get();
            if (display == null) return;
            display.StartCoroutine(FallingBack(display, visit));
        }
        catch (Exception error) { Log?.LogError(Kit.Tag + " fallback failed: " + error); LeaveVisit("the fallback failed: " + error.Message); }
    }

    private static bool Same(string visit) => fellBackVisit == visit && NativeRunShop.Open(out _, out RunState run) && VisitId(run) == visit;

    private static IEnumerator FallingBack(AdventureDungeonCrawlDisplay display, string visit)
    {
        float cap = Time.realtimeSinceStartup + Kit.BusyCap;
        string busy = null;
        while (!Kit.ClientStuck && (busy = Kit.ClientBusy()) != null && Time.realtimeSinceStartup < cap) yield return null;
        if (!Same(visit) || display == null) yield break;
        if (busy != null) Log?.LogWarning(Kit.Tag + " fallback: the client is still busy (" + busy + "): its options are put back anyway");
        AdventureDungeonCrawlPlayMat mat = display.m_playMat;
        try
        {
            NativeRunVisitSlots.Restore(mat);
            NativeRunVisitSlots.ShowClientOptions(mat);
            NativeRunOfferButtons.ShowNow();
        }
        catch (Exception error) { Log?.LogWarning(Kit.Tag + " fallback: the client's offer screen not set up: " + error.Message); }
        // The screen left is checked a few times while it settles (the buttons come in); never while the client is busy
        // (a new offer coming in, a choice playing out: a choice means the screen works).
        string broken = null;
        cap = Time.realtimeSinceStartup + Kit.BusyCap;
        for (int tries = 0; tries < 4; tries++)
        {
            float until = Time.realtimeSinceStartup + 0.5f;
            while (Time.realtimeSinceStartup < until || (Kit.ClientBusy() != null && Time.realtimeSinceStartup < cap))
            {
                if (NativeRunRemixUI.Choosing || !Same(visit) || display == null) yield break;
                yield return null;
            }
            if (!Same(visit) || display == null) yield break;
            try { broken = Unusable(display); }
            catch (Exception error) { broken = "not checked: " + error.Message; }
            if (broken == null) { Log?.LogInfo(Kit.Tag + " fallback checked: the option cards, Skip and Back can be clicked"); yield break; }
        }
        LeaveVisit(broken);
    }

    // Null when the fallback screen can be used: the option cards the client has shown, its blocker down, nothing of ours
    // catching clicks, and a click on the way out (Skip, else Back) reaching it. A card a click does not reach first is
    // only logged (the client's own parts may sit over its middle): only the client's blocker or a piece of ours there
    // makes the screen unusable.
    internal static string Unusable(AdventureDungeonCrawlDisplay display)
    {
        AdventureDungeonCrawlPlayMat mat = display == null ? null : display.m_playMat;
        if (mat == null) return "no play mat";
        if (mat.m_selectedOptionClickBlocker != null && mat.m_selectedOptionClickBlocker.activeInHierarchy) return "the client's " + mat.m_selectedOptionClickBlocker.name + " is still up";
        int ours = Kit.StageColliders();
        if (ours > 0) return ours + " of our pieces still catch clicks";
        UIBButton exit = NativeRunOfferButtons.SkipButton != null && NativeRunOfferButtons.SkipButton.gameObject.activeInHierarchy ? NativeRunOfferButtons.SkipButton : display.m_BackButton;
        if (exit == null || !exit.gameObject.activeInHierarchy) return "no Skip and no Back on screen";
        string way = Kit.Unclickable(exit, exit == display.m_BackButton ? "Back" : "Skip");
        if (way != null) return way;
        int cards = 0;
        foreach (var option in NativeRunVisitSlots.ClientOptions(mat))
        {
            Actor card = NativeRunVisitSlots.CardOf(option);
            Camera view = NativeRunScreenKit.CameraOf(option);
            if (card == null || view == null) continue;
            if (!option.gameObject.activeInHierarchy) return "option " + (cards + 1) + " is not shown";
            string hit = Kit.Unclickable(view, option.transform, Kit.Measure(view, card.gameObject), "option " + (cards + 1));
            if (hit != null && (hit.Contains(mat.m_selectedOptionClickBlocker != null ? mat.m_selectedOptionClickBlocker.name : "SelectedOptionClickBlocker") || hit.Contains("SoloStone"))) return hit;
            if (hit != null) Log?.LogInfo(Kit.Tag + " fallback: " + hit + " (the client's own, not ours)");
            cards++;
        }
        return null;
    }

    // The last way out: the visit is left (Skip) and the log says why.
    private static void LeaveVisit(string why)
    {
        Log?.LogError(Kit.Tag + " the fallback screen cannot be used (" + why + "): the visit is left");
        try { NativeRunOfferButtons.PressSkip(); }
        catch (Exception error) { Log?.LogError(Kit.Tag + " the visit could not be left: " + error.Message); }
    }

    // The frame every visit shares: run info, the title plaque, the subtitle, the run's gold (its one currency since 12/12;
    // the lab's dust counter beside it is gone).
    internal static void Frame(RunEngine engine, RunState run, string title, string subtitle)
    {
        // The run's hero in a circle (a copy of the run screen's hero actor), then the round and the run's line.
        if (!string.IsNullOrEmpty(run.Hero)) Kit.HeroHealth(engine.FightStartHealth(run), Kit.Portrait("Hero", run.Hero, L.HeroCircle, null, true));
        Kit.Text("RunInfo", RunVisitTexts.Round(run.Round, engine.Definition.Rounds.Count, Locale), L.RunInfoTitle, L.T5, Kit.TextGold, Kit.Align.Left);
        Kit.Text("RunLine", RunVisitTexts.RunLine(engine.PlayerHealth(run), run.Deck.Count, Locale), L.RunInfoLine, L.T6, Kit.TextLight, Kit.Align.Left);
        // The title plaque (the native brown plate) on its gold frame (a brighter gold plate behind it).
        Kit.Button("TitleFrame", "", L.TitleFrame, "Frame", Kit.Gold * 1.2f, null, Kit.Z(1.5f));
        Kit.Button("Title", title, L.TitlePlaque, null, Kit.Brown, null);
        if (!string.IsNullOrEmpty(subtitle)) Kit.Text("Subtitle", subtitle, L.Subtitle, L.T5, Kit.TextLight);
        Kit.Counter("Gold", engine.Balance(run), L.Counters(new List<float> { 130f })[0]);
    }

    // Bottom-left: Reroll in blue while the offer has one; a grey «· usado» plate once the run's reroll is spent.
    internal static void Reroll(RunEngine engine, RunState run)
    {
        if (engine.RerollsLeft(run) > 0)
            Kit.Button("Reroll", RunVisitTexts.Reroll(false, Locale), L.Secondary, "Secondary", Kit.Blue, NativeRunOfferButtons.PressReroll);
        else if (engine.Definition.RerollsPerOffer > 0)
            Kit.Button("Reroll", RunVisitTexts.Reroll(true, Locale), L.Secondary, "Used", Kit.Grey, null);
    }

    // Bottom-right: the way out (Skip), brown.
    internal static void Leave(string label) => Kit.Button("Leave", label, L.Leave, null, Kit.Brown, NativeRunOfferButtons.PressSkip);

    // A marker in the left column: lit gold (and not pressable) when its tab is on screen, grey when closed.
    internal static void Marker(string key, string label, Mock box, bool on, bool closed, string tint, Color colour, Action press) =>
        Kit.Button(key, label, box, closed ? "Locked" : on ? "On" + tint : tint, closed ? Kit.Grey : on ? colour * 1.25f : colour, on || closed ? null : press);

    // A tab (or a page of one) through the run's own change, as the 8.5 tabs did (NativeRunShop.Press).
    internal static void ShowTab(RunShopTab tab) => NativeRunShop.Press("tab " + tab, () => NativeRunShop.Actions?.Show?.Invoke(tab) == true);
    internal static void ShowPage(RunShopTab tab, int page) =>
        NativeRunShop.Press("page " + (page + 1) + " of " + tab, () => NativeRunShop.Actions?.ShowPage?.Invoke(tab, page) == true);

    internal static string Name(string card) => NativeRunShop.CardName(card);

    // The deck card a page entry `index` shows when the page has one entry per deck card (index in the tab's entries).
    // The entry a deck row's click shows on `tab` (its page on screen): the card's first copy, or its next copy when one is on
    // screen (RunVisitLayout.RowEntry: one entry per copy since the per-copy affixes).
    internal static int EntryOf(List<RunShopEntry> entries, string card, RunShopTab tab, int page) =>
        L.RowEntry(entries.Select(e => e.Card).ToList(), card, page, RunShopPages.Size(tab));
}

// remix UI v2: the run shop, «el mostrador del mercader» (v2-1-tienda.png):
//   frame: «Tienda de la run», the hint as the subtitle, the gold;
//   left column: the markers (Cartas · 5, Afijos · 3, Quitar carta, Reliquias), the one on screen lit gold, and
//     «Laboratorio» at the bottom on a visit with the lab;
//   centre: the counter's six cards in 2 x 3, each with its price ribbon (red «faltan N» when the gold does not cover it);
//     a sold card leaves a red «COMPRADA» stamp in its cell; mouse-over shows the help balloon beside the card;
//   right column: the merchant (portrait, name plate, speech bubble with his line), or, on the tabs that pick a deck card
//     (Afijos, Quitar carta), the deck list, its rows clickable;
//   Afijos: the affixes for sale as a row of buttons (name · price), then the cards the picked one may go to (step 2),
//     lit in the deck list too;
//   bottom: «Volver a tirar · gratis» (blue), «Salir» (brown).
// Buying is the 8.5 flow: a card's click asks with the client's popup (now with the card in small) and buys.
internal static class NativeRunShopScreen
{
    private static string Locale => NativeRunVisitScreens.Locale;
    private const string MerchantCard = "EX1_095";
    private static readonly Color Amber = new Color(1.12f, 0.9f, 0.62f);
    // The affix picked on the Afijos tab (step 1), per visit.
    private static string pickedVisit, pickedAffix;

    internal static Func<int, Mock?> Lay(AdventureDungeonCrawlDisplay display, RunEngine engine, RunState run)
    {
        RunShopState shop = run.Remix.Shop;
        List<RunShopEntry> page = engine.ShopPage(run);
        Kit.Backdrop("Shop", Amber);
        NativeRunVisitScreens.Frame(engine, run, RunShopCounter.Title(Locale), Hint(engine, run));
        Kit.Note("tab=" + shop.Tab + " page=" + (shop.Page + 1) + "/" + engine.ShopPages(run) + " entries=" + page.Count);
        // Left column: the markers.
        var tabs = engine.ShopTabs(run).Where(t => !RunShopTabs.IsLab(t)).ToList();
        if (!tabs.Contains(shop.Tab)) tabs.Insert(0, shop.Tab);
        for (int i = 0; i < tabs.Count && i < 6; i++)
        {
            RunShopTab tab = tabs[i];
            int left = tab == RunShopTab.Affixes ? shop.Items.Count(it => it.Tab == tab && !it.Sold) : engine.ShopEntries(run, tab).Count;
            NativeRunVisitScreens.Marker("Tab" + tab, RunVisitTexts.Marker(RunShopScreen.TabLabel(tab.ToString(), Locale), tab == RunShopTab.Remove ? 0 : left),
                L.Tab(i), tab == shop.Tab, false, "Tab", Kit.Gold, () => NativeRunVisitScreens.ShowTab(tab));
        }
        if (shop.Lab)
            NativeRunVisitScreens.Marker("ToLab", RunShopScreen.GroupLabel(true, Locale), L.TabBottom, false, false, "Lab", Kit.Violet,
                () => NativeRunVisitScreens.ShowTab(engine.ShopTabs(run).FirstOrDefault(RunShopTabs.IsLab)));
        NativeRunVisitScreens.Reroll(engine, run);
        NativeRunVisitScreens.Leave(RunVisitTexts.Leave(Locale));
        switch (shop.Tab)
        {
            case RunShopTab.Cards: return Counter(engine, run, page);
            case RunShopTab.Affixes: return Affixes(engine, run, page);
            default: return Row(engine, run, page);
        }
    }

    // What the tab on screen asks (the affix named as the client names its keyword).
    private static string Hint(RunEngine engine, RunState run)
    {
        RunShopState shop = run.Remix.Shop;
        if (shop.Tab == RunShopTab.Affixes)
        {
            RunShopItem item = Picked(run);
            return item == null ? RunShopCounter.Subtitle(shop.Tab.ToString(), Locale)
                : RunVisitTexts.WhichCard(NativeRunScreenKit.Resolve(RunAffixDisplay.PlateName(item.Affix, 1, Locale)), Locale);
        }
        if (shop.Tab == RunShopTab.Remove) return RunVisitTexts.PickFromDeck(shop.Tab.ToString(), Locale);
        return RunShopCounter.Subtitle(shop.Tab.ToString(), Locale);
    }

    // ---- Cartas: the six cards on the counter, the merchant on the right.

    private static Func<int, Mock?> Counter(RunEngine engine, RunState run, List<RunShopEntry> page)
    {
        RunShopState shop = run.Remix.Shop;
        Merchant(run);
        Kit.DeckPanel(false);
        Kit.ResetDeckRows();
        // Each card's cell is its place in the visit's stock: a sold card leaves its cell stamped.
        var stock = shop.Items.Where(i => i.Tab == RunShopTab.Cards).ToList();
        var cells = new Dictionary<int, int>();
        for (int i = 0; i < page.Count; i++)
        {
            int cell = stock.IndexOf(page[i].Item);
            cells[i] = cell >= 0 && cell < 6 ? cell : i;
        }
        for (int cell = 0; cell < 6 && cell < stock.Count; cell++)
            if (stock[cell].Sold)
            {
                Mock card = L.ShopCard(cell);
                Kit.Button("Sold" + cell, RunVisitTexts.Sold(Locale), L.M(card.CenterX - 70, card.CenterY - 22, 140, 44), "Sold", Kit.Red, null);
            }
        Tips(engine, run, page, i => cells.TryGetValue(i, out int c) ? L.ShopCard(c) : (Mock?)null, card => L.TipBeside(card), RunVisitTexts.TapToBuy(Locale));
        return i => cells.TryGetValue(i, out int c) ? L.ShopCard(c) : (Mock?)null;
    }

    // ---- Reliquias, Quitar carta: three cards a page in the middle.

    private static Func<int, Mock?> Row(RunEngine engine, RunState run, List<RunShopEntry> page)
    {
        RunShopState shop = run.Remix.Shop;
        int count = page.Count;
        if (shop.Tab == RunShopTab.Remove)
        {
            // The deck list on the right, every removable card lit; a click shows that card's page.
            Kit.DeckPanel(true);
            var entries = engine.ShopEntries(run, RunShopTab.Remove);
            var removable = new HashSet<string>(entries.Select(e => e.Card));
            Kit.DeckRows(card => page.Any(e => e.Card == card) ? Kit.RowState.Lit : removable.Contains(card) ? Kit.RowState.Plain : Kit.RowState.Grey,
                card => { int at = NativeRunVisitScreens.EntryOf(entries, card, RunShopTab.Remove, shop.Page); if (at >= 0) NativeRunVisitScreens.ShowPage(RunShopTab.Remove, at / RunShopPages.Size(RunShopTab.Remove)); },
                card => null);
        }
        else { Merchant(run); Kit.DeckPanel(false); Kit.ResetDeckRows(); }
        NativeRunPageArrows.ShowVisit(engine, run);
        Tips(engine, run, page, i => L.BigCard(i, count), card => L.BigCardTip, RunVisitTexts.TapToBuy(Locale));
        return i => i >= 0 && i < count ? L.BigCard(i, count) : (Mock?)null;
    }

    // ---- Afijos, step 1: the affixes as a row of buttons; step 2: the cards the picked one may go to.

    private static RunShopItem Picked(RunState run)
    {
        RunShopState shop = run.Remix.Shop;
        var forSale = shop.Items.Where(i => i.Tab == RunShopTab.Affixes && !i.Sold).ToList();
        string visit = run.Seed + "/" + shop.Visit;
        RunShopItem picked = pickedVisit == visit ? forSale.FirstOrDefault(i => i.Affix == pickedAffix) : null;
        return picked ?? forSale.FirstOrDefault();
    }

    private static Func<int, Mock?> Affixes(RunEngine engine, RunState run, List<RunShopEntry> page)
    {
        RunShopState shop = run.Remix.Shop;
        var forSale = shop.Items.Where(i => i.Tab == RunShopTab.Affixes && !i.Sold).ToList();
        RunShopItem picked = Picked(run);
        int gold = engine.Balance(run);
        for (int i = 0; i < forSale.Count; i++)
        {
            RunShopItem item = forSale[i];
            string label = NativeRunScreenKit.Resolve(RunAffixDisplay.PlateName(item.Affix, 1, Locale)) + " · " + RunVisitTexts.Price(item.Price, gold, false, Locale);
            bool on = item == picked;
            Kit.Button("Affix" + i, label, L.AffixChoice(i, forSale.Count), on ? "OnTab" : gold < item.Price ? "Short" : "Affix",
                on ? Kit.Gold * 1.25f : gold < item.Price ? Kit.Red : Kit.Brown, on ? (Action)null : () => Pick(run, item));
        }
        // Step 2: the picked affix's targets, big, and lit in the deck list (a click on a lit row buys it for that card).
        var targets = new List<int>();
        for (int i = 0; i < page.Count; i++) if (page[i].Item == picked) targets.Add(i);
        Kit.DeckPanel(true);
        Kit.DeckRows(card => targets.Any(t => page[t].Card == card) ? Kit.RowState.Lit : Kit.RowState.Plain,
            card => { int at = targets.FirstOrDefault(t => page[t].Card == card); if (targets.Count > 0 && page[at].Card == card) NativeRunVisitSlots.Choose(AdventureDungeonCrawlDisplay.Get(), at); },
            card => null);
        Kit.Note("affix " + (picked?.Affix ?? "none") + " targets " + targets.Count);
        Func<int, Mock?> where = i => { int k = targets.IndexOf(i); return k < 0 ? (Mock?)null : L.BigCard(k, targets.Count); };
        Tips(engine, run, page, where, card => L.BigCardTip, RunVisitTexts.TapToBuy(Locale));
        return where;
    }

    private static void Pick(RunState run, RunShopItem item)
    {
        NativeRunOfferButtons.Click();
        pickedVisit = run.Seed + "/" + run.Remix.Shop.Visit;
        pickedAffix = item.Affix;
        if (NativeRunShop.Open(out RunEngine engine, out RunState now)) NativeRunVisitScreens.Show(AdventureDungeonCrawlDisplay.Get(), engine, now);
    }

    // ---- The merchant: portrait and name plate (8.17: no talk balloon; the user wants every talk balloon gone).

    private static void Merchant(RunState run)
    {
        if (run.Remix.Shop.NoShop) return;
        Kit.Portrait("Merchant", MerchantCard, L.Merchant, RunShopCounter.MerchantName(Locale));
    }

    // ---- The help balloon beside the card under the mouse: its name, its price, what a click does.

    internal static void Tips(RunEngine engine, RunState run, List<RunShopEntry> page, Func<int, Mock?> boxOf, Func<Mock, Mock> tipBox, string action)
    {
        var targets = new List<ScreenBox>();
        var entries = new List<int>();
        for (int i = 0; i < page.Count; i++)
        {
            Mock? box = boxOf(i);
            if (box == null) continue;
            targets.Add(Kit.S(box.Value));
            entries.Add(i);
        }
        Kit.Hover(targets, under =>
        {
            if (under < 0) { Kit.HideTip("Card"); return; }
            RunShopEntry entry = page[entries[under]];
            int balance = engine.Balance(run, entry.Currency);
            string price = RunShopCounter.CanPay(entry.Price, balance, entry.Earn) ? RunShopScreen.Price(entry.Price, Locale, entry.Currency, entry.Earn)
                : RunShopCounter.ShortPrice(entry.Price, balance, Locale, entry.Currency);
            string affix = entry.Item?.Affix != null ? NativeRunScreenKit.Resolve(RunAffixDisplay.PlateName(entry.Item.Affix, 1, Locale)) + "\n" : "";
            Kit.Tip("Card", NativeRunVisitScreens.Name(entry.Card), affix + price + "\n" + action, tipBox(boxOf(entries[under]).Value));
        });
    }
}
