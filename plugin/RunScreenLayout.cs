using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;

// remix UI kit: the layout rules the run's store screens share (shop, lab, events; the approved designs in remix-ui-design.md,
// adapted to the Dungeon Run screen they live on). Client-free, so native-bindings-logic tests it; NativeRunScreenKit
// measures the client's pieces and places ours with these rules. Boxes are screen pixels, y up (Unity's screen space).
//
// The Dungeon Run screen, as the user's log measured it (3440x1440): the play mat's three option cards fill the parchment's
// width (x 852..2124, y 628..1188), its header sits right on top of them (y 1219..1260, no room between), and the parchment
// has a free band under the cards down to the bottom line, where the screen's own Back sits (x 2494, y 77..133, in the
// right panel). So every screen is one column centred on the cards:
//   header line: the play mat's own header (the title), the counters right-aligned on the cards' right edge;
//   the cards (the client's three slots) with their price ribbons;
//   rows under the cards, top down, a gap apart: the tabs, a filter row (the lab's rarities). What the tab asks is beside the
//   title (remix 8.54: the hint line under the rows covered the client's "Bosses Defeated" plate);
//   the actions row on Back's line, one group centred on the panel (remix 8.54): the secondary action, the page arrows (remix
//   13/12: "<  2/4  >" where "More" was, RunPageArrows) and Leave, each as wide as the others.
// Nothing is placed beside the cards (there is no room on a 16:9 screen) or over the right panel.
internal static class RunScreenLayout
{
    internal struct Box
    {
        internal float X, Y, W, H;   // left, bottom, width, height
        internal Box(float x, float y, float w, float h) { X = x; Y = y; W = w; H = h; }
        internal float Left => X;
        internal float Right => X + W;
        internal float Bottom => Y;
        internal float Top => Y + H;
        internal float CenterX => X + W / 2f;
        internal float CenterY => Y + H / 2f;
        internal bool Empty => W <= 0 || H <= 0;
        internal static Box FromCenter(float cx, float cy, float w, float h) => new Box(cx - w / 2f, cy - h / 2f, w, h);
        internal Box Moved(float dx, float dy) => new Box(X + dx, Y + dy, W, H);
        internal bool Inside(Box parent, float slack = 0.5f) => Left >= parent.Left - slack && Right <= parent.Right + slack
            && Bottom >= parent.Bottom - slack && Top <= parent.Top + slack;
        public override string ToString() => Empty ? "none" : "(" + R(X) + "," + R(Y) + " " + R(W) + "x" + R(H) + ")";
        private static string R(float v) => ((int)Math.Round(v)).ToString(CultureInfo.InvariantCulture);
    }

    // Gaps in units of a button's height: between rows, between buttons in a row, and the screen's margin.
    internal const float RowGap = 0.35f, ButtonGap = 0.25f, Margin = 0.5f;
    // One width for every tab, as a multiple of the native Back's width, so their edges line up.
    internal const float TabWidth = 1.35f;
    // remix 8.43: one width for every button of the lab's rarity row (four in a row, under the three markers).
    internal const float RarityWidth = 1.1f;

    internal static bool Overlap(Box a, Box b) => !a.Empty && !b.Empty && a.Left < b.Right - 0.5f && b.Left < a.Right - 0.5f
        && a.Bottom < b.Top - 0.5f && b.Bottom < a.Top - 0.5f;

    internal static bool OnScreen(Box box, float screenW, float screenH, float margin = 0f) =>
        box.Inside(new Box(margin, margin, screenW - 2 * margin, screenH - 2 * margin), 1f);

    // A row of boxes `gap` apart, centred on cx at cy. If it is wider than maxWidth, every box shrinks by the same scale
    // (returned) so the row fits; the gap shrinks with them.
    internal static List<Box> Row(IList<float> widths, float height, float gap, float cx, float cy, float maxWidth, out float scale)
    {
        float total = widths.Sum() + gap * Math.Max(0, widths.Count - 1);
        scale = maxWidth > 0 && total > maxWidth ? maxWidth / total : 1f;
        var boxes = new List<Box>();
        float x = cx - total * scale / 2f;
        foreach (float width in widths)
        {
            boxes.Add(new Box(x, cy - height * scale / 2f, width * scale, height * scale));
            x += (width + gap) * scale;
        }
        return boxes;
    }

    // remix 8.54 (the user: "[Reroll] [< 1/4 >] [Leave]", same size, one group in the middle of the central panel): the actions on
    // one line, a gap apart, centred together on the span. A missing one is an empty box (width 0) and leaves no hole.
    internal static Box[] Actions(Box span, float cy, float height, float left, float middle, float right, float gap)
    {
        var widths = new[] { left, middle, right };
        float total = widths.Where(w => w > 0).Sum() + gap * Math.Max(0, widths.Count(w => w > 0) - 1);
        float x = span.CenterX - total / 2f;
        var boxes = new Box[3];
        for (int i = 0; i < 3; i++)
        {
            if (widths[i] <= 0) continue;
            boxes[i] = new Box(x, cy - height / 2f, widths[i], height);
            x += widths[i] + gap;
        }
        return boxes;
    }

    // The actions row by what is drawn (the user's 9.9 screenshot: the plates over each other, the page arrows under them). A plate's metal
    // frame reaches `frame` pixels past the body a click lands on, so two plates stand apart when their bodies are two frames apart.
    internal static float FrameGap(float frame, float height) => 2 * frame + height * FrameSpace;
    internal const float FrameSpace = 0.04f;

    // The widest body each of the `count` actions may have so that they, their frames and the pager beside them (its group's width, 0
    // without one) fit the span.
    internal static float ActionMax(float spanW, float frame, float gap, float pager, int count) =>
        count <= 0 ? 0f : (spanW - 2 * frame - pager - gap * (count - 1 + (pager > 0 ? 1 : 0))) / count;

    // remix 8.54: the count plate's width that makes the arrows' group as wide as the actions beside it (never under its own).
    internal static float CountWidth(float action, float arrow, float count, float gap) => Math.Max(count, action - 2 * arrow - 2 * gap);

    // remix 8.54: the central panel the header, the tabs and the actions are centred on: around the title's middle (the parchment's),
    // as wide as the three cards are from it; a page with fewer cards, which the client fills from the left, keeps it. At least
    // PanelHalf to each side, so a screen with one centred card has room for the header's counters. Without a title, the span.
    internal const float PanelHalf = 11f;
    internal static Box Panel(Box span, Box title, float unit)
    {
        if (span.Empty || title.Empty) return span;
        float half = Math.Max(Math.Max(title.CenterX - span.Left, span.Right - title.CenterX), unit * PanelHalf);
        return new Box(title.CenterX - half, span.Y, half * 2f, span.H);
    }

    // The span the screen is laid out on: the cards, or, on a page with fewer of them (a tab's last page), the widest row of
    // cards the screen has shown, when it starts where these start (the client fills its slots from the left). So the page
    // arrows, the tabs and Leave stay put while the pages turn (the 8.14 log: on the smithy's last page of two cards, "More"
    // moved about 230 px left, from under the pointer). `cards` keeps its own height; a few pixels of difference (the cards
    // settling) are not a shorter row.
    internal static Box Span(Box cards, Box widest, float unit)
    {
        if (cards.Empty || widest.Empty || widest.W <= cards.W + unit || Math.Abs(widest.Left - cards.Left) > unit) return cards;
        return new Box(widest.Left, cards.Y, widest.W, cards.H);
    }

    private static Box Grow(Box box, float by) => box.Empty ? box : new Box(box.X - by, box.Y - by, box.W + 2 * by, box.H + 2 * by);

    // The actions row's centre: on Back's line when Back is under the cards (the client's bottom line), else a gap above the
    // screen's margin.
    internal static float ActionsY(Box cards, Box back, float height, float screenH)
    {
        if (!back.Empty && back.Top < cards.Bottom - height) return back.CenterY;
        return Math.Max(height * (Margin + 0.5f), Math.Min(cards.Bottom - height * 1.5f, height * 1.5f));
    }

    // The rows under the cards, top down: each row's centre y. They start a gap under the cards; if they would reach the
    // actions row, the gaps shrink (to a fifth) and then `fits` is false when they still do.
    internal static float[] Stack(Box cards, float actionsTop, IList<float> heights, float unit, out bool fits)
    {
        var centers = new float[heights.Count];
        float need = heights.Sum(), room = cards.Bottom - actionsTop;
        float gap = unit * RowGap;
        int gaps = heights.Count;   // one under the cards and one between each row, the last one above the actions
        if (need + gap * (gaps + 1) > room) gap = Math.Max(unit * RowGap / 5f, (room - need) / (gaps + 1));
        fits = need + gap * (gaps + 1) <= room + 0.5f;
        float y = cards.Bottom - gap;
        for (int i = 0; i < heights.Count; i++)
        {
            centers[i] = y - heights[i] / 2f;
            y -= heights[i] + gap;
        }
        return centers;
    }

    // The header line (remix 8.54): the first counter (the gold) at the panel's right end, the next at its left end, both on the title's
    // line. titleMax: the widest the title may be, centred between them a gap away (NativeRunClassicKit.FitTitle).
    internal static List<Box> Header(Box panel, Box title, IList<float> widths, float height, float gap, out float titleMax)
    {
        var boxes = new List<Box>();
        float cy = title.Empty ? panel.Top + gap + height / 2f : title.CenterY, cx = title.Empty ? panel.CenterX : title.CenterX;
        float left = panel.Left, right = panel.Right;
        for (int i = 0; i < widths.Count; i++)
            if (i % 2 == 0) { boxes.Add(new Box(right - widths[i], cy - height / 2f, widths[i], height)); right -= widths[i] + gap; }
            else { boxes.Add(new Box(left, cy - height / 2f, widths[i], height)); left += widths[i] + gap; }
        titleMax = Math.Max(0f, 2f * Math.Min(right - cx, cx - left));
        return boxes;
    }

    // Every placed box against the screen, the cards, the client's own pieces and each other: one warning per problem.
    internal static List<string> Problems(IList<KeyValuePair<string, Box>> placed, Box cards, IList<KeyValuePair<string, Box>> client,
        float screenW, float screenH, float margin)
    {
        var problems = new List<string>();
        for (int i = 0; i < placed.Count; i++)
        {
            string name = placed[i].Key;
            Box box = placed[i].Value;
            if (box.Empty) continue;
            if (!OnScreen(box, screenW, screenH, margin)) problems.Add(name + " " + box + " leaves the screen (" + (int)screenW + "x" + (int)screenH + ", margin " + (int)margin + ")");
            if (Overlap(box, cards)) problems.Add(name + " " + box + " covers the cards " + cards);
            foreach (var part in client) if (Overlap(box, part.Value)) problems.Add(name + " " + box + " covers the client's " + part.Key + " " + part.Value);
            for (int j = i + 1; j < placed.Count; j++)
                if (Overlap(box, placed[j].Value)) problems.Add(name + " " + box + " meets " + placed[j].Key + " " + placed[j].Value);
        }
        return problems;
    }
}
