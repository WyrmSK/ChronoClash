// remix 8.12: the layout the run's store screens share (plugin/RunScreenLayout.cs), on the Dungeon Run screen the user's log
// measured (3440x1440: the cards at (852,628 1272x560), the header at (1416,1219 154x41), Back at (2494,77 135x56)). Client-free.
using ScreenBox = RunScreenLayout.Box;

internal static class RunScreenLayoutTests
{
    private static ScreenBox Scaled(ScreenBox box, float k) => new ScreenBox(box.X * k, box.Y * k, box.W * k, box.H * k);

    private static void Check(bool ok, string name)
    {
        if (!ok) throw new Exception("run screen layout: " + name);
        Console.WriteLine("PASS run screen layout: " + name);
    }

    internal static void Run()
    {
        // remix 9.23: the companion's balloon, as 9.22 drew it (8x10 pixels at 3440x1440), grows to be read, in the corner of the seen map.
        foreach (var (got, atX, atY) in new[] { (new RunVisitLayout.Box(896, 219, 8, 10), 896f, 219f), (new RunVisitLayout.Box(700, 100, 500, 400), 900f, 220f), (new RunVisitLayout.Box(-900, 0, 3000, 2600), 0f, 0f) })
        {
            var map = new RunVisitLayout.Box(820, 0, 1791, 1440);
            var fit = RunVisitLayout.FitBalloon(got, atX, atY, map);
            var after = new RunVisitLayout.Box(atX + (got.X - atX) * fit.Scale + fit.Dx, atY + (got.Y - atY) * fit.Scale + fit.Dy, got.W * fit.Scale, got.H * fit.Scale);
            Check(after.Inside(map) && after.H >= map.H * RunVisitLayout.BalloonReadable && after.CenterX < map.CenterX, "a balloon of " + got + " is readable in the map's corner: " + after);
        }
        Check(RunVisitLayout.FitBalloon(new RunVisitLayout.Box(0, 0, 400, 400), 0, 0, new RunVisitLayout.Box(0, 0, 3440, 1440)).Scale == 1f, "a balloon of a readable size keeps it");
        var cards = new ScreenBox(852, 628, 1272, 560);
        var title = new ScreenBox(1416, 1219, 154, 41);
        var back = new ScreenBox(2494, 77, 135, 56);
        float unit = back.H, gap = unit * RunScreenLayout.ButtonGap;

        // remix 8.54, the header line as the live log measured it (3440x1440): the gold with its coin at the panel's right end, as tall as
        // a button's 0.9, another counter at the left end, and the title between them.
        ScreenBox panel = RunScreenLayout.Panel(cards, title, unit);
        Check(Math.Abs(panel.CenterX - title.CenterX) < 0.01f && panel.Left <= cards.Left + 0.5f && panel.Right >= cards.Right - 0.5f && panel.W < cards.W + unit
            && RunScreenLayout.Panel(new ScreenBox(860, 628, 901, 560), title, unit).W > cards.W - unit && RunScreenLayout.Panel(cards, default, unit).Equals(cards),
            "the panel: centred on the title, as wide as three cards, whatever the page holds " + panel);
        float goldH = unit * RunVisitLayout.HeaderCounter, goldW = goldH * RunVisitLayout.CounterAspect;
        var header = RunScreenLayout.Header(panel, title, new[] { goldW, 342f }, unit, gap, out float titleMax);
        Check(Math.Abs(header[0].Right - panel.Right) < 0.01f && Math.Abs(header[0].CenterY - title.CenterY) < 0.01f && Math.Abs(header[1].Left - panel.Left) < 0.01f
            && title.CenterX - titleMax / 2f >= header[1].Right && title.CenterX + titleMax / 2f <= header[0].Left && titleMax > 448f,
            "the header: the gold right, the other counter left, the title's room between them (" + (int)titleMax + " px)");
        RunScreenLayout.Header(panel, title, new[] { goldW }, unit, gap, out float alone);
        // The lab's "Lab - Choose a rarity to craft" drew 482 px for 30 characters: the longest asking header fits at its own size or little less.
        Check(alone > 730f && goldH > 45f, "with the gold alone a title of " + (int)alone + " px reads at its own size");
        // The price tags' tops are at 1200 (the same log): the gold does not reach them.
        Check(title.CenterY - goldH / 2f > 1200f, "the gold stays above the price tags");

        // The actions row on Back's line (remix 8.54): one group, centred on the panel, nothing on Back; no hole for a missing one.
        float y = RunScreenLayout.ActionsY(cards, back, unit, 1440);
        float arrow0 = unit * RunPageArrows.ArrowWidth, count0 = RunScreenLayout.CountWidth(343f, arrow0, unit * RunPageArrows.CountWidth, gap);
        float pagerW = RunPageArrows.GroupWidth(arrow0, count0, gap);
        Check(Math.Abs(pagerW - 343f) < 0.5f && RunScreenLayout.CountWidth(180f, arrow0, 95f, gap) == 95f, "the arrows' group is as wide as Reroll and Leave");
        var actions = RunScreenLayout.Actions(panel, y, unit, 343f, pagerW, 343f, gap);
        Check(y == back.CenterY && Math.Abs((actions[0].Left + actions[2].Right) / 2f - panel.CenterX) < 0.01f && Math.Abs(actions[1].CenterX - panel.CenterX) < 0.5f
            && Math.Abs(actions[1].Left - actions[0].Right - gap) < 0.01f && Math.Abs(actions[2].Left - actions[1].Right - gap) < 0.01f
            && actions.All(a => a.H == unit && a.CenterY == y) && actions[0].Left > cards.Left && actions[2].Right < cards.Right && !RunScreenLayout.Overlap(actions[2], back),
            "the actions: Reroll, the arrows and Leave, one size, one line, centred together");
        var two = RunScreenLayout.Actions(panel, y, unit, 343f, 0f, 343f, gap);
        Check(two[1].Empty && Math.Abs((two[0].Left + two[2].Right) / 2f - panel.CenterX) < 0.01f && Math.Abs(two[2].Left - two[0].Right - gap) < 0.01f
            && Math.Abs(RunScreenLayout.Actions(panel, y, unit, 0f, 0f, 343f, gap)[2].CenterX - panel.CenterX) < 0.01f, "with one page, or Leave alone, the group closes up and stays centred");
        // The 9.9 screenshot: frames about 48 px past the bodies. With both actions, the arrows and the count, nothing drawn meets and the
        // row stays inside the panel; the longest label (227 px of words) still has its body.
        foreach (float frame in new[] { 34f, 48f, 52f })
        {
            float apart = RunScreenLayout.FrameGap(frame, unit), pages = RunPageArrows.GroupWidth(67f, 101f, apart);
            float most = RunScreenLayout.ActionMax(panel.W, frame, apart, pages, 2);
            var drawn = RunScreenLayout.Actions(panel, y, unit, most, pages, most, apart);
            var all = new[] { drawn[0] }.Concat(RunPageArrows.Split(drawn[1], 67f, 101f, apart)).Concat(new[] { drawn[2] }).ToList();
            Check(most > 240f && all[0].Left - frame >= panel.Left - 0.5f && all[4].Right + frame <= panel.Right + 0.5f
                && Enumerable.Range(0, 4).All(i => all[i].Right + frame <= all[i + 1].Left - frame + 0.01f),
                "the actions row by what it draws: no frame over another, inside the panel (frames " + frame + ", actions " + (int)most + ")");
        }
        Check(RunScreenLayout.ActionMax(panel.W, 48f, 98f, 0f, 1) > 1000f, "Leave alone has the row");
        Check(RunScreenLayout.ActionsY(cards, new ScreenBox(2494, 700, 135, 56), unit, 1440) < cards.Bottom, "with Back beside the cards, the actions row still sits under them");

        // Remix 13/12: the page arrows and their count where "More" was, centred on the cards, apart from Reroll, Leave, the cards
        // and Back, inside the screen; on a 16:9 screen (the same screen at 1920x1080) too.
        foreach (float k in new[] { 1f, 0.75f })
        {
            ScreenBox c = Scaled(cards, k), b = Scaled(back, k);
            float u = b.H, g = u * RunScreenLayout.ButtonGap, arrow = u * RunPageArrows.ArrowWidth, count = u * RunPageArrows.CountWidth;
            float ay = RunScreenLayout.ActionsY(c, b, u, 1440 * k);
            var row = RunScreenLayout.Actions(c, ay, u, 200 * k, RunPageArrows.GroupWidth(arrow, count, g), 200 * k, g);
            var pager = RunPageArrows.Split(row[1], arrow, count, g);
            var pieces = new List<KeyValuePair<string, ScreenBox>> {
                new KeyValuePair<string, ScreenBox>("secondary", row[0]), new KeyValuePair<string, ScreenBox>("page before", pager[0]),
                new KeyValuePair<string, ScreenBox>("page count", pager[1]), new KeyValuePair<string, ScreenBox>("page after", pager[2]),
                new KeyValuePair<string, ScreenBox>("leave", row[2]) };
            var found = RunScreenLayout.Problems(pieces, c, new List<KeyValuePair<string, ScreenBox>> { new KeyValuePair<string, ScreenBox>("BackButton", b) },
                3440 * k, 1440 * k, u * RunScreenLayout.Margin * 0.5f);
            Check(found.Count == 0 && pager[0].Right <= pager[1].Left && pager[1].Right <= pager[2].Left && Math.Abs(pager[1].CenterX - c.CenterX) < 0.01f
                && pager.All(p => Math.Abs(p.CenterY - b.CenterY) < 0.01f && p.Inside(row[1])),
                "the page arrows: before, count, after, centred on the cards on Back's line, clear of everything, on screen (x" + k + ")"
                + (found.Count == 0 ? "" : ": " + string.Join("; ", found)));
        }
        // A tab's last page with two cards (the 8.14 log: the smithy's 8/8, cards (852,628 828x560)): laid out on the widest row
        // shown, the arrows do not move; a row that starts elsewhere, or one a few pixels narrower, is its own span.
        var lastPage = new ScreenBox(852, 628, 828, 560);
        ScreenBox span = RunScreenLayout.Span(lastPage, cards, unit);
        Check(span.Left == cards.Left && span.W == cards.W && span.Y == lastPage.Y && span.H == lastPage.H, "a page with fewer cards keeps the widest row's span");
        float groupW = RunPageArrows.GroupWidth(unit * RunPageArrows.ArrowWidth, unit * RunPageArrows.CountWidth, gap);
        Check(Math.Abs(RunScreenLayout.Actions(span, y, unit, 200, groupW, 200, gap)[1].CenterX - RunScreenLayout.Actions(cards, y, unit, 200, groupW, 200, gap)[1].CenterX) < 0.01f,
            "the page arrows stay put on the last page");
        Check(RunScreenLayout.Span(new ScreenBox(1300, 628, 828, 560), cards, unit).Left == 1300 && RunScreenLayout.Span(new ScreenBox(860, 637, 1264, 516), cards, unit).W == 1264
            && RunScreenLayout.Span(lastPage, default, unit).W == lastPage.W, "a row that starts elsewhere, one barely narrower, or the first row seen is its own span");
        // The 8.14 event (no frame): the arrows and the count on one line of the old stack, around Back's centre, above it.
        float[] xs = RunPageArrows.StackCentres(back.CenterX, unit * RunPageArrows.ArrowWidth, unit * RunPageArrows.CountWidth, gap);
        var stack = new[] { ScreenBox.FromCenter(xs[0], back.CenterY + unit * 1.2f * 2, unit * RunPageArrows.ArrowWidth, unit),
            ScreenBox.FromCenter(xs[1], back.CenterY + unit * 1.2f * 2, unit * RunPageArrows.CountWidth, unit),
            ScreenBox.FromCenter(xs[2], back.CenterY + unit * 1.2f * 2, unit * RunPageArrows.ArrowWidth, unit) };
        Check(Math.Abs(xs[1] - back.CenterX) < 0.01f && stack.All(s => !RunScreenLayout.Overlap(s, back) && RunScreenLayout.OnScreen(s, 3440, 1440))
            && !RunScreenLayout.Overlap(stack[0], stack[1]) && !RunScreenLayout.Overlap(stack[1], stack[2]), "the 8.14 event's arrows on one stack line above Back, on screen");

        // Which arrow works (remix 8.37: they wrap around): none on one page; with two or more pages both, on every page.
        Check(!RunPageArrows.Shown(0) && !RunPageArrows.Shown(1) && RunPageArrows.Shown(2), "the arrows show only with more than one page");
        Check(RunPageArrows.CanTurn(0, 4, RunPageArrows.Before) && RunPageArrows.CanTurn(0, 4, RunPageArrows.After), "page 1: both arrows on (the one before goes to the last)");
        Check(RunPageArrows.CanTurn(3, 4, RunPageArrows.Before) && RunPageArrows.CanTurn(3, 4, RunPageArrows.After), "the last page: both arrows on (the one after goes to the first)");
        Check(RunPageArrows.CanTurn(1, 4, RunPageArrows.Before) && RunPageArrows.CanTurn(1, 4, RunPageArrows.After), "a middle page: both arrows on");
        Check(RunPageArrows.CanTurn(0, 2, RunPageArrows.Before) && RunPageArrows.CanTurn(1, 2, RunPageArrows.After), "two pages: both arrows on, on each");
        Check(!RunPageArrows.CanTurn(0, 1, RunPageArrows.After) && !RunPageArrows.CanTurn(0, 1, RunPageArrows.Before), "one page: neither arrow goes anywhere");
        Check(RunPageArrows.Target(7, 8, 1) == 0 && RunPageArrows.Target(0, 8, -1) == 7 && RunPageArrows.Target(2, 4, -1) == 1 && RunPageArrows.Target(2, 4, 1) == 3
            && RunPageArrows.Target(7, 4, 0) == 3 && RunPageArrows.Target(9, 4, 1) == 0 && RunPageArrows.Target(0, 1, 1) == 0,
            "an arrow's page goes round: 8/8 then 1/8, 1/8 back to 8/8");
        Check(RunPageArrows.Count(1, 4) == "2/4" && RunPageArrows.Count(11, 12) == "12/12" && RunPageArrows.Glyph(-1) == "<" && RunPageArrows.Glyph(1) == ">",
            "the count between the arrows and their glyphs");
        Check(RunPageArrows.Describe(0, 4) == "page 1/4 <on >on" && RunPageArrows.Describe(3, 4) == "page 4/4 <on >on" && RunPageArrows.Describe(0, 1) == "none",
            "the log's line for the arrows");

        // The rows under the cards, a gap apart, above the actions row.
        float[] rows = RunScreenLayout.Stack(cards, y + unit / 2f, new[] { unit, 30f }, unit, out bool fits);
        Check(fits && rows[0] + unit / 2f < cards.Bottom && rows[1] < rows[0] && rows[1] - 15f > y + unit / 2f, "the tabs and the hint fit between the cards and the actions");
        RunScreenLayout.Stack(new ScreenBox(852, 200, 1272, 560), 160, new[] { unit, unit, 30f }, unit, out bool tight);
        Check(!tight, "rows that cannot fit are reported");

        // A row of tabs: centred on the cards; one too wide for them shrinks to fit.
        var tabs = RunScreenLayout.Row(new[] { 182f, 182f, 182f, 182f, 182f }, unit, gap, cards.CenterX, rows[0], cards.W, out float scale);
        Check(scale == 1f && Math.Abs((tabs[0].Left + tabs[4].Right) / 2f - cards.CenterX) < 0.01f && tabs.Zip(tabs.Skip(1), (a, b) => a.Right <= b.Left).All(x => x),
            "the tabs: one row centred on the cards, never touching");
        var many = RunScreenLayout.Row(Enumerable.Repeat(400f, 5).ToList(), unit, gap, cards.CenterX, rows[0], cards.W, out float shrink);
        Check(shrink < 1f && many[0].Left >= cards.Left - 0.5f && many[4].Right <= cards.Right + 0.5f, "a row wider than the cards shrinks to their width");

        // Problems: off screen, over the cards, over a client part, over another piece.
        var placed = new List<KeyValuePair<string, ScreenBox>> {
            new KeyValuePair<string, ScreenBox>("ok", actions[0]), new KeyValuePair<string, ScreenBox>("off", new ScreenBox(3400, 10, 100, 40)),
            new KeyValuePair<string, ScreenBox>("on cards", new ScreenBox(900, 700, 100, 40)), new KeyValuePair<string, ScreenBox>("on ok", actions[0].Moved(10, 0)),
        };
        var client = new List<KeyValuePair<string, ScreenBox>> { new KeyValuePair<string, ScreenBox>("BackButton", back) };
        var problems = RunScreenLayout.Problems(placed, cards, client, 3440, 1440, 10);
        Check(problems.Any(p => p.StartsWith("off ") && p.Contains("leaves the screen")) && problems.Any(p => p.StartsWith("on cards ") && p.Contains("covers the cards"))
            && problems.Any(p => p.StartsWith("ok ") && p.Contains("meets on ok")) && !problems.Any(p => p.Contains("BackButton")),
            "pieces off screen, over the cards or over each other are reported; clear ones are not");
        Check(RunScreenLayout.Problems(new List<KeyValuePair<string, ScreenBox>> { new KeyValuePair<string, ScreenBox>("x", back.Moved(-20, 0)) }, cards, client, 3440, 1440, 10)
            .Any(p => p.Contains("covers the client's BackButton")), "a piece over the client's own button is reported");
    }
}
