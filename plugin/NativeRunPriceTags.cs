using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using ScreenBox = RunVisitLayout.Box;

// remix 8.19: on the 8.14 visit screens (NativeRunVisitMode.V2 off), each offered card's price is a small copy of the client's
// own coin counter (the bottom bar's CurrencyFrame, NativeCurrencyCounter: gold; the dust frame for a black market's price) stuck over the
// card's top-right corner. It replaces the price ribbon under the card, which the 8.14 tabs covered (the user, 8.18: "el GOLD
// está tapado por los botones"). A price the run cannot pay has its number red; the frame itself keeps the client's art.
// Each tag is kept on its option (it moves, hides and leaves with it). One log line per page with every tag's box.
internal static class NativeRunPriceTags
{
    private const string Name = "SoloStoneRunPriceTag";
    // How far in front of the card's middle, as a share of its depth from the camera (the card's face is a little nearer).
    // remix 8.54: and in front of the card's nearest part (NearestOf): a minion's frame stands out more than a spell's, and it
    // covered the number and the coin of its own price. Never nearer than Nearest.
    private const float Nearer = 0.97f, Nearest = 0.85f;
    private static readonly Color Short = new Color(1f, 0.32f, 0.27f);

    private sealed class Tag
    {
        internal GameObject Counter;
        internal bool Dust;
        internal int Index;
        internal string Text;
        internal bool CannotPay;
        // remix 8.47: the number was set while the tag was not drawn (its option still hidden): set it again once it is.
        internal bool Unlabelled;
        internal Dictionary<Component, Color> Colours = new Dictionary<Component, Color>();
        internal ScreenBox Card, Drawn;
        internal float Depth;
        internal int DepthOf;   // the actor Depth was measured on
        // remix 9.8: kept on screen while the page's cards change; its old card's box, until the new card is as big.
        internal bool Kept, Settling;
        internal float KeptUntil;
    }

    private static readonly Dictionary<int, Tag> tags = new Dictionary<int, Tag>();
    private static string pageLogged;

    // Seconds an option waits for the client's counter to be made (its first copy settles over a few frames) before its
    // price falls back to the ribbon.
    private const float WaitForCounter = 4f;
    private static readonly Dictionary<int, float> firstTry = new Dictionary<int, float>();

    // True when the option has its tag (made or updated, and placed); false when it has none to show (no shop open, an event's
    // choice, v2 on) or the client's counter is not at hand: `wait` while it is still being made (the caller tries again next
    // frame), else the caller shows the ribbon.
    internal static bool Show(AdventureDungeonCrawlRewardOption option, Actor actor, int index, out bool wait)
    {
        wait = false;
        if (NativeRunVisitMode.V2 || option == null || actor == null || !NativeRunShop.Open(out RunEngine engine, out RunState run)) return false;
        try
        {
            var page = engine.ShopPage(run);
            // remix 8.19: the camp's choices are free: their ribbon says so (NativeRunShop.PriceLabels).
            if (index < 0 || index >= page.Count || page[index].Tab == RunShopTab.Event || run.Remix.Shop.Place == RunPlaces.Camp) return false;
            RunShopEntry entry = page[index];
            // remix 8.19: the black market's prices that are not money (curses, max Health, pacts) wear the client's dust frame;
            // every other price is the run's gold (the run's own dust is gone since 12/12).
            bool dust = RunPlaceCurrency.IsDark(entry.Currency);
            Camera view = NativeRunScreenKit.CameraOf(actor);
            if (view == null) return false;
            int id = option.GetInstanceID();
            if (tags.TryGetValue(id, out Tag tag) && (tag.Counter == null || tag.Dust != dust))
            {
                if (tag.Counter != null) UnityEngine.Object.Destroy(tag.Counter);
                tags.Remove(id);
                tag = null;
            }
            if (tag == null)
            {
                GameObject counter = NativeCurrencyCounter.Make(dust, option.transform, actor.gameObject.layer, view, Name + (dust ? " dust" : " gold"));
                if (counter == null)
                {
                    if (!firstTry.TryGetValue(id, out float since)) firstTry[id] = since = Time.realtimeSinceStartup;
                    if (!NativeCurrencyCounter.Failed(dust) && Time.realtimeSinceStartup - since < WaitForCounter) { wait = true; return false; }
                    NativeCurrencyCounter.Log?.LogInfo(NativeCurrencyCounter.Tag + " price tag not ready (" + (dust ? "dust" : "gold")
                        + (NativeCurrencyCounter.Failed(dust) ? ": the counter could not be made" : ": the counter is still being made") + "): the ribbon shows");
                    return false;
                }
                tag = new Tag { Counter = counter, Dust = dust };
                foreach (Component text in NativeCurrencyCounter.Numbers(counter))
                    if (ProfileFormKit.GetColor(text) is Color colour) tag.Colours[text] = colour;
                tags[id] = tag;
            }
            int balance = engine.Balance(run, entry.Currency);
            tag.Index = index;
            tag.Text = RunVisitTexts.TagAmount(entry.Price, entry.Earn);
            tag.CannotPay = !RunShopCounter.CanPay(entry.Price, balance, entry.Earn);
            // remix 8.47 (the user: the third tag of a Remove page showed no number): text set on a copy that is not drawn
            // never builds (NativeShopTilePrices, 2026-10-30), and SetLabel then skips it as already said. Active first, and
            // labelled again once its option is drawn (Place).
            if (tag.Kept) { tag.Counter.transform.SetParent(option.transform, true); tag.Settling = !tag.Card.Empty; }
            tag.Kept = false;
            tag.Counter.SetActive(true);
            NativeCurrencyCounter.Raise(tag.Counter, option.gameObject);
            tag.Unlabelled = !tag.Counter.activeInHierarchy;
            NativeCurrencyCounter.SetLabel(tag.Counter, tag.Text, force: true);
            foreach (var known in tag.Colours) ProfileFormKit.SetColor(known.Key, tag.CannotPay ? Short : known.Value);
            Place(option, actor);
            return true;
        }
        catch (Exception error)
        {
            NativeCurrencyCounter.Log?.LogWarning(NativeCurrencyCounter.Tag + " price tag not shown (the ribbon shows): " + error.Message);
            Forget(option);
            return false;
        }
    }

    // Over the card's top-right corner (RunVisitLayout.PriceTag), in front of the card; every frame of the cards' intro.
    internal static void Place(AdventureDungeonCrawlRewardOption option, Actor actor)
    {
        if (option == null || actor == null || !tags.TryGetValue(option.GetInstanceID(), out Tag tag) || tag.Counter == null || !tag.Counter.activeSelf) return;
        if (tag.Unlabelled && tag.Counter.activeInHierarchy)
        {
            tag.Unlabelled = false;
            NativeCurrencyCounter.SetLabel(tag.Counter, tag.Text, force: true);
            NativeCurrencyCounter.Log?.LogInfo(NativeCurrencyCounter.Tag + " price tag #" + tag.Index + " labelled again now that it is drawn: " + tag.Text);
        }
        Camera view = NativeRunScreenKit.CameraOf(actor);
        if (view == null) return;
        ScreenBox card = CardBox(option, actor, view);
        if (tag.Settling && Time.realtimeSinceStartup < tag.KeptUntil && card.H < tag.Card.H * 0.95f) return;
        tag.Settling = false;
        tag.Card = card;
        if (tag.Card.Empty) return;
        float depth = view.WorldToScreenPoint(actor.transform.position).z;
        // remix 8.43: every tag of the page the same size on one line (RunVisitLayout.PriceTag(card, row)); the row is the page's
        // shown cards together, so the cards still coming in move the line with them.
        // remix 9.8 (the user: after a purchase the price "titila para atrás y para adelante"): the depth follows the card only, not its
        // bursts, and on one card it only ever comes nearer.
        float share = Math.Max(Nearest, Math.Min(Nearer, NearestOf(actor, view) * 0.995f / depth));
        bool same = tag.DepthOf == actor.GetInstanceID();
        tag.DepthOf = actor.GetInstanceID();
        tag.Depth = same ? Math.Min(tag.Depth, share) : share;
        float z = tag.Depth * depth;
        tag.Drawn = NativeCurrencyCounter.FitCounter(tag.Counter, view, RunVisitLayout.PriceTag(tag.Card, Row()), z);
    }

    // The card on screen: its actor's own collider; remix 8.80 (the user: the smithy's Hero Power showed no price), the option's
    // when the actor has none or an empty one (a Hero Power's), else what the actor draws.
    private static ScreenBox CardBox(AdventureDungeonCrawlRewardOption option, Actor actor, Camera view)
    {
        Collider collider = actor.GetCollider();
        ScreenBox box = collider == null ? default : NativeRunScreenKit.Of(DeckLayout.ColliderRect(collider, view));
        if (box.W >= MinCard && box.H >= MinCard) return box;
        box = NativeRunScreenKit.Of(NativeRematchUI.ScreenRect(view, option.gameObject));
        return box.W >= MinCard && box.H >= MinCard ? box : NativeRunVisitKit.Measure(view, actor.gameObject);
    }

    // Pixels under which a box is no card.
    private const float MinCard = 20f;

    // The depth of the card's nearest drawn part. Its root only: the actor's spells hang beside it, and a burst's bounds grow and shrink
    // every frame.
    private static float NearestOf(Actor actor, Camera view)
    {
        float nearest = float.MaxValue;
        Vector3 ahead = view.transform.forward, eye = view.transform.position;
        GameObject card = actor.GetRootObject() ?? actor.gameObject;
        foreach (Renderer r in card.GetComponentsInChildren<Renderer>(false))
        {
            if (!r.enabled) continue;
            Bounds b = r.bounds;
            float z = Vector3.Dot(b.center - eye, ahead) - Math.Abs(b.extents.x * ahead.x) - Math.Abs(b.extents.y * ahead.y) - Math.Abs(b.extents.z * ahead.z);
            if (z > 0) nearest = Math.Min(nearest, z);
        }
        return nearest;
    }

    // The page's shown cards together: from the lowest bottom to the highest top (the tallest card's height when they share a
    // bottom); empty when none is measured.
    private static ScreenBox Row()
    {
        var cards = tags.Values.Where(t => t.Counter != null && t.Counter.activeInHierarchy && !t.Card.Empty).Select(t => t.Card).ToList();
        if (cards.Count == 0) return default;
        float tallest = cards.Max(c => c.H), top = cards.Max(c => c.Top), left = cards.Min(c => c.Left), right = cards.Max(c => c.Right);
        return new ScreenBox(left, top - tallest, right - left, tallest);
    }

    // Once the page's cards have settled: one line with every tag (its option, price, currency, box and its card's box).
    internal static void LogPage()
    {
        if (!NativeRunShop.Open(out RunEngine engine, out RunState run)) return;
        var shown = tags.Values.Where(t => t.Counter != null && t.Counter.activeInHierarchy).OrderBy(t => t.Index).ToList();
        if (shown.Count == 0)
        {
            if (tags.Count > 0) NativeCurrencyCounter.Log?.LogWarning(NativeCurrencyCounter.Tag + " price tags, " + run.Remix.Shop.Tab + " page " + (run.Remix.Shop.Page + 1) + ": none on screen");
            return;
        }
        // A number first drawn after its tag was placed takes its place now.
        foreach (Tag tag in shown) if (NativeRunScreenKit.CameraOf(tag.Counter.transform) is Camera view) NativeCurrencyCounter.Dress(tag.Counter, view);
        RunShopState shop = run.Remix.Shop;
        string line = (shop.Lab ? "lab " : "shop ") + shop.Tab + " page " + (shop.Page + 1) + " on " + Screen.width + "x" + Screen.height + ": "
            + string.Join(" | ", shown.Select(t => "#" + t.Index + " " + t.Text + (t.Dust ? " dust" : " gold") + (t.CannotPay ? " (cannot pay)" : "")
                + (NumberDrawn(t) ? "" : " NUMBER NOT DRAWN") + CoinOf(t)
                + " " + t.Drawn + " on card " + t.Card + " depth x" + t.Depth.ToString("0.000", System.Globalization.CultureInfo.InvariantCulture) + (t.Drawn.Empty ? " DRAWS NOTHING" : !t.Drawn.Inside(new ScreenBox(0, 0, Screen.width, Screen.height), 2f) ? " LEAVES THE SCREEN" : "")));
        if (line == pageLogged) return;
        pageLogged = line;
        NativeCurrencyCounter.Log?.LogInfo(NativeCurrencyCounter.Tag + " price tags, " + line);
    }

    // remix 8.48: the tag's coin (the client's gold icon, turned on in the counter's template) and its number: where each drew,
    // and a warning word when the coin draws nothing or either leaves the tag.
    private static string CoinOf(Tag tag)
    {
        try
        {
            var box = new RunScreenLayout.Box(tag.Drawn.X, tag.Drawn.Y, tag.Drawn.W, tag.Drawn.H);
            return NativeRunClassicKit.GoldParts(tag.Counter, box, NativeRunScreenKit.CameraOf(tag.Counter.transform));
        }
        catch (Exception error) { return " coin not checked: " + error.Message; }
    }

    // A tag's number has drawn glyphs; if not, it is set again (the next page line says whether that took).
    private static bool NumberDrawn(Tag tag)
    {
        var numbers = NativeCurrencyCounter.Numbers(tag.Counter);
        if (numbers.Count == 0 || numbers.Any(n => ProfileFormKit.RenderedBounds(n, drawnOnly: true) is Bounds b && b.size.sqrMagnitude > 0)) return true;
        NativeCurrencyCounter.SetLabel(tag.Counter, tag.Text, force: true);
        return false;
    }

    // remix 9.2 (the user: after a purchase the prices are gone): what is wrong with an option's tag, or null when it is there to
    // be seen. The page keeps asking while it is open (NativeRunRemixUI.KeepPriceTags). An option that never had a tag is fine.
    internal static string Trouble(AdventureDungeonCrawlRewardOption option)
    {
        if (option == null || !tags.TryGetValue(option.GetInstanceID(), out Tag tag)) return null;
        if (tag.Counter == null) return "its counter is gone";
        if (!tag.Counter.activeSelf) return "its counter was hidden";
        if (!tag.Counter.activeInHierarchy) return null;   // the option itself is hidden
        if (tag.Drawn.Empty) return "it draws nothing";
        return null;
    }

    // remix 9.8 (the user: on a reroll the gold tags disappear): while the cards of a page are swapped its prices stay where they are, each
    // until its new card is up and gives it the new number (Show). `but`: the option bought, whose price leaves with it (-1: none).
    // One whose option gets no new card goes away with Hide or DropKept. They wait beside their options, which the client hides.
    private const float KeepFor = 4f;
    internal static void Keep(int but)
    {
        foreach (var gone in tags.Where(p => p.Value.Counter == null).Select(p => p.Key).ToList()) tags.Remove(gone);
        foreach (Tag tag in tags.Values)
        {
            if (!tag.Counter.activeInHierarchy || tag.Index == but) { tag.Counter.SetActive(false); continue; }
            if (!tag.Kept && tag.Counter.transform.parent?.parent is Transform beside) tag.Counter.transform.SetParent(beside, true);
            tag.Kept = true;
            tag.KeptUntil = Time.realtimeSinceStartup + KeepFor;
        }
    }

    // The kept tags no new card took.
    internal static void DropKept()
    {
        foreach (Tag tag in tags.Values.Where(t => t.Kept && t.Counter != null)) tag.Counter.SetActive(false);
    }

    internal static void Hide()
    {
        foreach (var gone in tags.Where(p => p.Value.Counter == null).Select(p => p.Key).ToList()) tags.Remove(gone);
        foreach (Tag tag in tags.Values) if (tag.Counter.activeSelf) tag.Counter.SetActive(false);
    }

    private static void Forget(AdventureDungeonCrawlRewardOption option)
    {
        if (option == null || !tags.TryGetValue(option.GetInstanceID(), out Tag tag)) return;
        if (tag.Counter != null) tag.Counter.SetActive(false);
    }
}
