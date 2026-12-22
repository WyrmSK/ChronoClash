// remix 8.18: the 8.14 visit screens again, the default (the user's choice after 8.15-8.17), restored from 55e4273b.
// The remix UI v2 screens (NativeRunVisitScreens) show instead with [Remix] VisitScreensV2 = true (NativeRunVisitMode).
using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using ScreenBox = RunScreenLayout.Box;

// remix 8.12: what goes on one of the run's store screens (shop, lab, event), top down, as RunScreenLayout places it:
// the counters on the header line, rows of buttons under the cards, and the actions row on Back's line (remix 8.54: the secondary
// action, the page arrows and Leave, one group centred on the panel). Each screen fills one (NativeRunClassicShop, NativeRunClassicLab,
// the 8.14 event screen); NativeRunScreenFrame lays it out.
internal sealed class RunScreenSpec
{
    // Plates that show a value (NativeRunClassicKit.Plate): after the gold, at the header line's left end.
    internal readonly List<UIBButton> Counters = new List<UIBButton>();
    // remix 8.48 (the user: the gold shows no coin): the run's gold, shown on the client's own counter (its coin and its
    // number, NativeCurrencyCounter) rightmost on the header line; a gold plate only while that counter is not made yet.
    internal int? Gold;
    // Rows of buttons under the cards, top down; the name is the log's.
    internal readonly List<KeyValuePair<string, List<UIBButton>>> Rows = new List<KeyValuePair<string, List<UIBButton>>>();
    internal UIBButton Secondary, Leave;
    // Remix 13/12: the page arrows and the count plate between them (NativeRunPageArrows), where "More" was.
    internal UIBButton PageBefore, PageCount, PageAfter;
    // Extra words for the log's layout line.
    internal readonly List<string> Notes = new List<string>();
    // Runs once everything is placed (the shop checks the merchant's quote here): placed boxes, cards, log parts, warnings.
    internal Action<List<KeyValuePair<string, ScreenBox>>, ScreenBox, List<string>, List<string>> After;
}

// remix 8.12: lays a run store screen out (RunScreenSpec, RunScreenLayout) with the kit's pieces (NativeRunClassicKit):
// the buttons that move are hidden while the cards come in, and shown again in their place once the cards have landed,
// so nothing is seen jumping; then one layout line in the log per distinct layout, and a warning for whatever would
// leave the screen, cover the cards, a client part or another piece. Not live-tested.
internal static class NativeRunScreenFrame
{
    private static Coroutine pending;
    private static MonoBehaviour pendingOn;
    // The buttons hidden while a layout waits, shown again when it runs. A newer layout keeps the offer's own Reroll and Skip
    // from an older one (nothing else hides them, and the store does not show them again); the store's buttons it drops,
    // since the store has just shown or hidden each one again.
    private static readonly List<UIBButton> hidden = new List<UIBButton>();
    private static readonly Dictionary<string, string> lastLogs = new Dictionary<string, string>(StringComparer.Ordinal);
    // The widest row of cards measured on this store (RunScreenLayout.Span), on a screen of this size.
    private static ScreenBox widest;
    private static Vector2 widestScreen;

    // The plate's luminance times these (NativeButtonTint): above 1 brightens.
    internal static readonly Color Secondary = new Color(0.55f, 0.85f, 1.65f), Used = new Color(0.6f, 0.6f, 0.62f);

    // Shows a screen: hides the plates of the last one and the buttons that move, waits for the cards to land, then
    // `build` says what goes where (null: nothing, the screen changed meanwhile) and it is laid out.
    internal static void Arrange(AdventureDungeonCrawlDisplay display, string tag, IEnumerable<UIBButton> moving, Func<RunScreenSpec> build) =>
        Arrange(display, tag, moving, build, false);

    private static void Arrange(AdventureDungeonCrawlDisplay display, string tag, IEnumerable<UIBButton> moving, Func<RunScreenSpec> build, bool again)
    {
        if (display == null) return;
        moving = moving.ToList();
        Stop();
        NativeRunClassicKit.HideAllPlates();
        hidden.RemoveAll(b => b == null || (b != NativeRunOfferButtons.RerollButton && b != NativeRunOfferButtons.SkipButton));
        foreach (UIBButton button in moving)
            if (button != null && button.gameObject.activeSelf && !hidden.Contains(button)) hidden.Add(button);
        foreach (UIBButton button in hidden) if (button != null) button.gameObject.SetActive(false);
        pendingOn = display;
        pending = display.StartCoroutine(NativeRunClassicKit.Settled(display, cards =>
        {
            pending = null; pendingOn = null;
            // Whatever happens next, the buttons come back (in the old stack above Back when the layout cannot be made).
            foreach (UIBButton button in hidden) if (button != null) button.gameObject.SetActive(true);
            hidden.Clear();
            try
            {
                if (display != AdventureDungeonCrawlDisplay.Get()) return;
                // 8.23: the offer is off the screen (the scene had not settled when its slots were measured): arrange the offer and
                // measure once more, instead of laying the screen out around cards nobody can see.
                if (!again && !cards.Empty && (cards.Right < 0 || cards.Left > Screen.width || cards.Top < 0 || cards.Bottom > Screen.height))
                {
                    NativeRunClassicKit.Log?.LogWarning(tag + " offer off the screen " + cards + ": arranging and measuring again");
                    NativeRunRemixUI.Rearrange();
                    Arrange(display, tag, moving, build, true);
                    return;
                }
                RunScreenSpec spec = build();
                if (spec != null) Lay(display, tag, cards, spec);
            }
            catch (Exception error) { NativeRunClassicKit.Log?.LogWarning(tag + " layout failed (the buttons stay above Back): " + error); }
        }));
    }

    // Off the store: nothing of ours stays (the offer's own buttons are placed again by the next offer).
    internal static void Hide()
    {
        Stop();
        NativeRunRelicStrips.Away();
        hidden.Clear();
        widest = default;
        NativeRunClassicKit.HideAllPlates();
        NativeRunClassicKit.TitleBack();
        // Reroll is the offer's own button on every other screen: its native plate back (grey when used up: NativeRunOfferButtons).
        if (NativeRunOfferButtons.RerollButton?.IsEnabled() == true) NativeRunClassicKit.Tint(NativeRunOfferButtons.RerollButton, null, Color.white);
    }

    private static void Stop()
    {
        try { if (pending != null && pendingOn != null) pendingOn.StopCoroutine(pending); } catch (Exception) { }
        pending = null; pendingOn = null;
    }

    // The secondary action of a store: Reroll in blue while the offer has one, else a grey "Reroll · used" plate when the
    // run gives rerolls per offer or the tab on screen is one the visit's free reroll is for (remix 8.54), else nothing.
    internal static UIBButton Reroll(RunEngine engine, RunState run, UIBButton back, string locale)
    {
        UIBButton reroll = NativeRunOfferButtons.RerollButton;
        if (reroll != null && reroll.gameObject.activeSelf && engine.RerollsLeft(run) > 0)
        {
            NativeRunClassicKit.Label(reroll, RunShopCounter.RerollLabel(false, locale));
            NativeRunClassicKit.Tint(reroll, "RunSecondary", Secondary);
            NativeRunClassicKit.HidePlate("RerollUsed");
            return reroll;
        }
        if (reroll != null && reroll.gameObject.activeSelf) reroll.gameObject.SetActive(false);
        if ((engine.Definition.RerollsPerOffer > 0 || engine.VisitRerolls(run)) && back != null)
            return NativeRunClassicKit.Plate(back, "RerollUsed", RunShopCounter.RerollLabel(true, locale), "RunUsed", Used);
        NativeRunClassicKit.HidePlate("RerollUsed");
        return null;
    }

    private static UIBButton Shown(UIBButton button) => button != null && button.gameObject.activeSelf ? button : null;

    private static void Lay(AdventureDungeonCrawlDisplay display, string tag, ScreenBox cards, RunScreenSpec spec)
    {
        if (cards.Empty) { NativeRunClassicKit.Log?.LogWarning(tag + " no cards measured: the buttons stay above Back"); return; }
        var parts = new List<string>();
        var warnings = new List<string>();
        float sw = Screen.width, sh = Screen.height;
        UIBButton back = display.m_BackButton;
        ScreenBox backBox = back == null ? default : NativeRunClassicKit.Measure(back);
        float unit = backBox.H > 0 ? backBox.H : cards.H * 0.1f, gap = unit * RunScreenLayout.ButtonGap;
        // remix 8.54: the client may have shown its Retire button again since the visit's buttons were made.
        NativeRunVisitClient.Show(display);
        ScreenBox title = NativeRunClassicKit.FitTitle(display, 0f);
        parts.Add("screen=" + (int)sw + "x" + (int)sh + " cards=" + cards + " title=" + title + " back=" + backBox);
        // A page with fewer cards is laid out on the widest row this store has shown, so nothing moves as the pages turn.
        var size = new Vector2(sw, sh);
        if (widestScreen != size) { widest = default; widestScreen = size; }
        ScreenBox span = RunScreenLayout.Span(cards, widest, unit);
        if (span.W <= cards.W) widest = cards;
        else parts.Add("span=" + span + " (the widest row shown)");
        span = RunScreenLayout.Panel(span, title, unit);
        parts.Add("panel=" + span);
        parts.AddRange(spec.Notes);
        // remix 8.80 (the user): the run's relics beside the visit, so a buy is chosen knowing them.
        if (NativeRunShop.Open(out _, out RunState held)) NativeRunRelicStrips.Beside(display, held, span.Left);
        var placed = new List<KeyValuePair<string, ScreenBox>>();

        var aligns = new List<string>();
        // Header line: the gold at the panel's right end (remix 8.48: on the client's counter, with its coin), any other counter at its left.
        GameObject gold = null;
        if (spec.Gold.HasValue)
        {
            gold = NativeRunClassicKit.GoldCounter(back, spec.Gold.Value);
            NativeRunClassicKit.HidePlate("Gold");
            if (gold == null && back != null)
                spec.Counters.Insert(0, NativeRunClassicKit.Plate(back, "Gold", RunShopCounter.GoldCounter(spec.Gold.Value, NativeRunClassicKit.Locale), "RunGold", NativeRunClassicShop.Gold));
        }
        else NativeRunClassicKit.HideGoldCounter();
        var counters = spec.Counters.Where(c => Shown(c) != null).ToList();
        foreach (UIBButton plate in counters) NativeButtonKit.FitRow(new[] { plate }, LabelMax);
        if (counters.Count > 0 || gold != null)
        {
            var widths = counters.Select(c => NativeRunClassicKit.Measure(c).W).ToList();
            // remix 8.54: as large as a button (it was Back's width, 135x29 px: the run's total read smaller than a price).
            float goldH = unit * RunVisitLayout.HeaderCounter;
            if (gold != null) widths.Insert(0, goldH * RunVisitLayout.CounterAspect);
            var boxes = RunScreenLayout.Header(span, title, widths, unit, gap, out float titleMax);
            if (title.W > titleMax)
            {
                parts.Add("title " + title + " fitted to " + (int)titleMax + "px");
                title = NativeRunClassicKit.FitTitle(display, titleMax);
            }
            int first = 0;
            ScreenBox header = RunScreenLayout.Box.FromCenter(span.CenterX, boxes[0].CenterY, span.W, unit * 1.5f);
            if (gold != null)
            {
                ScreenBox want = ScreenBox.FromCenter(boxes[0].CenterX, boxes[0].CenterY, boxes[0].W, goldH);
                ScreenBox got = NativeRunClassicKit.PlaceGoldCounter(gold, back, want);
                placed.Add(new KeyValuePair<string, ScreenBox>("gold counter", got));
                parts.Add("gold counter " + spec.Gold.Value + " " + got);
                aligns.Add(RunAlignment.Line(tag, "gold counter " + spec.Gold.Value, got, default, header) + NativeRunClassicKit.GoldParts(gold, got));
                first = 1;
            }
            for (int i = 0; i < counters.Count; i++) Put(counters[i], boxes[i + first], "counter '" + NativeRunClassicKit.TextOf(counters[i]) + "'", placed, parts, warnings, header, aligns, tag);
        }

        // The actions row, on Back's line; in its middle, the page arrows and their count (both arrows or none).
        UIBButton secondary = Shown(spec.Secondary), leave = Shown(spec.Leave);
        UIBButton before = Shown(spec.PageBefore), count = Shown(spec.PageCount), after = Shown(spec.PageAfter);
        if (before == null || after == null) before = count = after = null;
        float arrowW = Math.Max(Width(before), Width(after)), countW = Width(count);
        // The room between two bodies is what their frames draw past them (they were a quarter of a height apart, so the frames met).
        float frame = new[] { secondary, leave, before, count, after }.Where(b => b != null).Select(Frame).DefaultIfEmpty(0f).Max();
        float apart = RunScreenLayout.FrameGap(frame, unit);   // Apart, by the widest frame of the row
        // remix 8.48: Reroll and Leave at one width, their words at their own size (they read tiny at Back's width), as far as the row has room.
        var pair = new[] { secondary, leave }.Where(b => b != null).ToList();
        float most = RunScreenLayout.ActionMax(span.W, frame, apart, before == null ? 0f : RunPageArrows.GroupWidth(arrowW, countW, apart), pair.Count);
        foreach (UIBButton action in pair) NativeButtonKit.Fit(action, 1f);
        string actionFit = NativeButtonKit.FitRow(pair, backBox.W > 0 ? Mathf.Clamp(most / backBox.W, 1f, LabelMax) : LabelMax);
        if (actionFit.Length > 0) parts.Add("actions " + actionFit + " frames " + (int)frame + " apart " + (int)apart);
        // remix 8.54: the arrows' group as wide as Reroll and Leave.
        float actionW = Math.Max(Width(secondary), Width(leave));
        if (count != null && backBox.W > 0 && RunScreenLayout.CountWidth(actionW, arrowW, countW, apart) > countW + 1f)
        {
            NativeButtonKit.Fit(count, RunScreenLayout.CountWidth(actionW, arrowW, countW, apart) / backBox.W);
            countW = Width(count);
        }
        float middleW = before == null ? 0f : RunPageArrows.GroupWidth(arrowW, countW, apart);
        float actionsY = RunScreenLayout.ActionsY(cards, backBox, unit, sh);
        ScreenBox[] actions = RunScreenLayout.Actions(span, actionsY, unit, Width(secondary), middleW, Width(leave), apart);
        ScreenBox[] pager = RunPageArrows.Split(actions[1], arrowW, countW, apart);

        // The rows under the cards, top down.
        var rows = spec.Rows.Select(r => new KeyValuePair<string, List<UIBButton>>(r.Key, r.Value.Where(b => Shown(b) != null).ToList()))
            .Where(r => r.Value.Count > 0).ToList();
        // remix 8.48: one width and one text size per row, wide enough for its longest label.
        foreach (var row in rows) parts.Add(row.Key + " row " + NativeButtonKit.FitRow(row.Value, LabelMax));
        var heights = rows.Select(r => unit).ToList();
        float[] ys = RunScreenLayout.Stack(cards, actionsY + unit / 2f, heights, unit, out bool fits);
        if (!fits) warnings.Add("the rows under the cards do not fit above the actions row (cards bottom " + (int)cards.Bottom + ", actions top " + (int)(actionsY + unit / 2f) + ")");
        int at = 0;
        foreach (var row in rows)
        {
            var boxes = RunScreenLayout.Row(row.Value.Select(b => NativeRunClassicKit.Measure(b).W).ToList(), unit, gap, span.CenterX, ys[at++], span.W, out float scale);
            if (scale < 1f) parts.Add(row.Key + " row scaled " + scale.ToString("0.00", System.Globalization.CultureInfo.InvariantCulture) + " to fit the cards' width");
            ScreenBox rowBox = RunScreenLayout.Box.FromCenter(span.CenterX, ys[at - 1], span.W, unit * 1.5f);
            for (int i = 0; i < row.Value.Count; i++) Put(row.Value[i], boxes[i], row.Key + " '" + NativeRunClassicKit.TextOf(row.Value[i]) + "'", placed, parts, warnings, rowBox, aligns, tag);
        }
        ScreenBox actionsRow = RunScreenLayout.Box.FromCenter(span.CenterX, actionsY, span.W, unit * 1.5f);
        Put(secondary, actions[0], "secondary '" + (secondary == null ? "" : NativeRunClassicKit.TextOf(secondary)) + "'", placed, parts, warnings, actionsRow, aligns, tag);
        Put(before, pager[0], "page before '" + (before == null ? "" : NativeRunClassicKit.TextOf(before)) + "'" + (before != null && !before.IsEnabled() ? " off" : ""), placed, parts, warnings, actionsRow, aligns, tag);
        Put(count, pager[1], "page count '" + (count == null ? "" : NativeRunClassicKit.TextOf(count)) + "'", placed, parts, warnings, actionsRow, aligns, tag);
        Put(after, pager[2], "page after '" + (after == null ? "" : NativeRunClassicKit.TextOf(after)) + "'" + (after != null && !after.IsEnabled() ? " off" : ""), placed, parts, warnings, actionsRow, aligns, tag);
        Put(leave, actions[2], "leave '" + (leave == null ? "" : NativeRunClassicKit.TextOf(leave)) + "'", placed, parts, warnings, actionsRow, aligns, tag);
        parts.Add(NativeRunVisitClient.Describe(display));

        var client = NativeRunClassicKit.ClientParts(display);
        parts.Add("client parts: " + (client.Count == 0 ? "none" : string.Join(", ", client.Select(c => c.Key + " " + c.Value))));
        warnings.AddRange(RunScreenLayout.Problems(placed, cards, client, sw, sh, unit * RunScreenLayout.Margin * 0.5f));
        spec.After?.Invoke(placed, cards, parts, warnings);
        lastLogs.TryGetValue(tag, out string last);
        string before848 = last;
        NativeRunClassicKit.Report(tag, ref last, parts, warnings);
        lastLogs[tag] = last;
        // remix 8.48: one RUN_ALIGN line per element with each new layout (a warning for one out of line).
        if (last != before848)
            foreach (string align in aligns)
                if (align.EndsWith(" ok", StringComparison.Ordinal)) NativeRunClassicKit.Log?.LogInfo(align);
                else NativeRunClassicKit.Log?.LogWarning(align);
    }

    // remix 8.48: the widest a plate grows for its label to read at its own size (the row then scales to the cards' width).
    private const float LabelMax = 2.6f;

    // How far a plate's frame draws past its body, left or right (NativeButtonKit: about 36 px at 1080p; two thirds of a body's height
    // when it cannot be measured).
    private static float Frame(UIBButton button)
    {
        FrameMargin? margin = NativeButtonKit.FrameMarginOf(button);
        return margin.HasValue ? Math.Max(margin.Value.Left, margin.Value.Right) : NativeRunClassicKit.Measure(button).H * 0.67f;
    }

    internal static float Apart(UIBButton button, float height) => RunScreenLayout.FrameGap(Frame(button), height);

    private static float Width(UIBButton button) => button == null ? 0f : NativeRunClassicKit.Measure(button).W;

    // Puts a button on its box, measures where it landed, centres its words on it (remix 8.48) and checks its label; one
    // RUN_ALIGN line for it against `parent` (its row).
    private static void Put(UIBButton button, ScreenBox want, string name, List<KeyValuePair<string, ScreenBox>> placed, List<string> parts, List<string> warnings,
        ScreenBox parent, List<string> aligns, string tag)
    {
        if (button == null || want.Empty) return;
        NativeRunClassicKit.PlaceAt(button, want);
        ScreenBox got = NativeRunClassicKit.Measure(button);
        Camera camera = NativeRunClassicKit.CameraOf(button);
        float moved = NativeButtonKit.CentreLabel(button, camera, new Rect(got.X, got.Y, got.W, got.H));
        placed.Add(new KeyValuePair<string, ScreenBox>(name, got));
        parts.Add(name + " " + got + (Math.Abs(moved) > 0.5f ? " (words moved " + (int)Math.Round(moved) + "px to its middle)" : ""));
        NativeRunClassicKit.CheckLabel(button, name, warnings);
        aligns.Add(RunAlignment.Line(tag, name, got, NativeRunClassicKit.Of(NativeButtonKit.LabelRect(button, camera)), parent));
    }
}
