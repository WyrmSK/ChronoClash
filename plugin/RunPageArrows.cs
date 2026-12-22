using System;
using System.Globalization;

// Remix 13/12: the page arrows that replaced "More" on every visit screen whose offer spans pages (the shop's and the lab's
// tabs, the black market, the library, the tavern, the smithy, the events), on the 8.14 screens and the v2 ones alike:
//   [<]  2/4  [>]
// the arrow before goes one page back, the one after one page forward, and the page count sits between them on a plate.
// remix 8.37 (the user: at 8/8 ">" goes to 1/8): the arrows wrap around, ">" on the last page goes to the first and "<" on
// the first to the last, so neither is ever off; RunEngine.ShopTurnPage wraps the same way. The pieces are
// the client's own (NativeRunPageArrows makes them); this file is the client-free part, so native-bindings-logic tests it.
//
// The glyphs are plain ASCII: the client's fonts lack the triangle arrows (NativeReportText: they lack checkbox glyphs too).
// The client's own page arrow (PagingArrow.prefab, the collection book's) is a bare mesh with no click of its own, turned by
// the book's bones, so which way it points cannot be told offline; the arrows are Back clones as every other visit button.
internal static class RunPageArrows
{
    internal const int Before = -1, After = 1;
    internal const string BeforeGlyph = "<", AfterGlyph = ">";

    // Widths in units of the row's height (Back's height on the 8.14 screens): the arrows square-ish, the count wide enough
    // for "12/12".
    internal const float ArrowWidth = 1.2f, CountWidth = 1.7f;
    // An arrow's width as a share of Back's (NativeButtonKit.Fit: half Back is the narrowest a sliced plate goes).
    internal const float ArrowFit = 0.5f, CountFit = 0.75f;

    // The arrows show only when the tab has more than one page.
    internal static bool Shown(int pages) => pages > 1;

    // Whether the arrow `step` pages away (Before or After) goes anywhere from `page`: always, once the tab has two pages.
    internal static bool CanTurn(int page, int pages, int step) => Shown(pages) && Target(page, pages, step) != Target(page, pages, 0);

    // The page an arrow shows, going round past either end (the engine's RunShopPages.Turn, which this UI cannot see); a page
    // out of range counts as the nearest end first.
    internal static int Target(int page, int pages, int step)
    {
        if (pages <= 1) return 0;
        int from = Math.Max(0, Math.Min(pages - 1, page));
        return ((from + step) % pages + pages) % pages;
    }

    // The count between the arrows: "2/4" (pages counted from 1).
    internal static string Count(int page, int pages) =>
        (Target(page, pages, 0) + 1).ToString(CultureInfo.InvariantCulture) + "/" + Math.Max(1, pages).ToString(CultureInfo.InvariantCulture);

    internal static string Glyph(int step) => step < 0 ? BeforeGlyph : AfterGlyph;

    // The log's word for an arrow press.
    internal static string Press(int step) => step < 0 ? "previous page" : "next page";

    // The log's line for the arrows: "page 2/4 <on >off".
    internal static string Describe(int page, int pages) => !Shown(pages) ? "none"
        : "page " + Count(page, pages) + " <" + (CanTurn(page, pages, Before) ? "on" : "off") + " >" + (CanTurn(page, pages, After) ? "on" : "off");

    // ---- 8.14 screens (RunScreenLayout): the group's width, then its three boxes inside the actions row's middle box.

    internal static float GroupWidth(float arrow, float count, float gap) => 2 * arrow + count + 2 * gap;

    // The arrow before, the count and the arrow after, left to right, centred on `middle` and on its line.
    internal static RunScreenLayout.Box[] Split(RunScreenLayout.Box middle, float arrow, float count, float gap)
    {
        if (middle.Empty) return new RunScreenLayout.Box[3];
        float width = GroupWidth(arrow, count, gap), left = middle.CenterX - width / 2f, cy = middle.CenterY, h = middle.H;
        return new[] {
            RunScreenLayout.Box.FromCenter(left + arrow / 2f, cy, arrow, h),
            RunScreenLayout.Box.FromCenter(left + arrow + gap + count / 2f, cy, count, h),
            RunScreenLayout.Box.FromCenter(left + width - arrow / 2f, cy, arrow, h),
        };
    }

    // The 8.14 event screen keeps its buttons in the old stack above Back (no frame lays it out): the group's three centres
    // on one slot's line, around Back's centre x.
    internal static float[] StackCentres(float backCenterX, float arrow, float count, float gap)
    {
        float width = GroupWidth(arrow, count, gap), left = backCenterX - width / 2f;
        return new[] { left + arrow / 2f, left + arrow + gap + count / 2f, left + width - arrow / 2f };
    }
}
