// remix UI v2: the visit screens' grid (plugin/RunVisitLayout.cs): the mock-ups' 1280 x 720 boxes, fitted to any screen,
// every screen's boxes inside the frame and apart from each other, and the screens' own words. Client-free.
using System;
using System.Collections.Generic;
using System.Linq;
using L = RunVisitLayout;

internal static class RunVisitLayoutTests
{
    private static void Check(bool ok, string name)
    {
        if (!ok) throw new Exception("run visit layout: " + name);
        Console.WriteLine("PASS run visit layout: " + name);
    }

    private static bool Near(float a, float b) => Math.Abs(a - b) < 0.01f * Math.Max(1f, Math.Abs(a) / 100f);

    private static void Clean(string name, List<KeyValuePair<string, L.Box>> boxes)
    {
        List<string> problems = L.Problems(boxes, L.Frame);
        Check(problems.Count == 0, name + " stays in the frame, nothing meets" + (problems.Count == 0 ? "" : ": " + string.Join("; ", problems)));
    }

    private static List<KeyValuePair<string, L.Box>> With(List<KeyValuePair<string, L.Box>> boxes, params object[] more)
    {
        for (int i = 0; i + 1 < more.Length; i += 2) boxes.Add(new KeyValuePair<string, L.Box>((string)more[i], (L.Box)more[i + 1]));
        return boxes;
    }

    // 8.16 at 21:9 (3440 x 1440): the run screen's inside between the box's frame panels (as the screenshot showed it) holds
    // the grid; a piece placed twice lands on the same box. The piece draws `natural` at scale 1 around its position (the
    // perspective at one depth is a constant factor), as Place sees it: natural scale, the box's centre at its depth first,
    // measure, scale, centre.
    private static L.Box PlaceOnce(ref float scale, ref float cx, ref float cy, L.Box natural, L.Box want, string fit, float naturalScale)
    {
        scale = naturalScale;                                  // the natural scale, as first placed
        cx = want.CenterX; cy = want.CenterY;                  // the box's centre, at its depth
        L.Box got = L.Box.FromCenter(cx, cy, natural.W * scale, natural.H * scale);
        scale *= L.FitScale(got, want, fit);
        got = L.Box.FromCenter(cx, cy, natural.W * scale, natural.H * scale);
        cx += want.CenterX - got.CenterX; cy += want.CenterY - got.CenterY;
        return L.Box.FromCenter(cx, cy, natural.W * scale, natural.H * scale);
    }

    private static void TwentyOneByNine()
    {
        // The inside: between the frame panels (x 748..2675) and over the bottom wood (y 64..1440).
        L.Stage stage = L.Fit(748, 64, 1927, 1376, 3440, 1440);
        L.Box inside = new L.Box(748, 64, 1927, 1376), screen = new L.Box(0, 0, 3440, 1440);
        L.Box grid = L.Screen(stage, L.Screen1280);
        Check(Near(stage.Scale, 1927f / 1280f) && grid.Inside(inside, 0.5f) && Near(grid.CenterX, inside.CenterX) && Near(grid.CenterY, inside.CenterY),
            "21:9: the grid fills the run screen's inside, centred");
        var problems = new List<string>();
        foreach (var named in L.ShopBoxes(4).Concat(L.LabBoxes(3)).Concat(L.EventBoxes(3)))
            if (!L.Screen(stage, named.Value).Inside(inside, 0.5f)) problems.Add(named.Key);
        Check(problems.Count == 0, "21:9: the shop, the lab and the events stay inside the frame panels" + (problems.Count == 0 ? "" : ": " + string.Join(", ", problems)));
        // Twice, from wherever the first pass left it: the same box (a tab, a portrait, a counter).
        foreach (var piece in new[] { ("tab", L.Tab(0), "height", new L.Box(0, 0, 3.1f, 1f)), ("portrait", L.Portrait, "height", new L.Box(0, 0, 0.8f, 1.1f)), ("hero", L.HeroCircle, "inside", new L.Box(0, 0, 1f, 1f)) })
        {
            L.Box want = L.Screen(stage, piece.Item2);
            float scale = 0, cx = 0, cy = 0;
            L.Box first = PlaceOnce(ref scale, ref cx, ref cy, piece.Item4, want, piece.Item3, 37f);
            L.Box second = PlaceOnce(ref scale, ref cx, ref cy, piece.Item4, want, piece.Item3, 37f);
            Check(Near(first.X, second.X) && Near(first.Y, second.Y) && Near(first.W, second.W) && Near(first.H, second.H) && first.Inside(want, 0.5f) && first.Inside(screen, 0f),
                "21:9, scale " + stage.Scale.ToString("0.00", System.Globalization.CultureInfo.InvariantCulture) + ": the " + piece.Item1 + " placed twice lands on the same box");
        }
        Check(L.Absurd(new L.Box(-4739233, -7695, 9482817, 17256), 3440, 1440) && !L.Absurd(new L.Box(776, 619, 944, 631), 3440, 1440),
            "a slot measured 9482817 px wide is absurd; a card is not");
    }

    // 8.17: the way-out check waited out the client's own blocker as a failure and fell back mid-intro (frozen screen); a
    // Leave measured absurd on the first pass fell back at once. The check's steps, as a table.
    private static void GuardSteps()
    {
        var W = L.GuardStep.Wait; var A = L.GuardStep.LayAgain; var P = L.GuardStep.Pass; var F = L.GuardStep.FallBack;
        Check(L.NextGuardStep(true, false, false, true, true, false) == W && L.NextGuardStep(true, false, true, true, false, true) == W,
            "the client busy (its option cards coming in, a choice playing out) is waited out, never a failure");
        Check(L.NextGuardStep(true, true, false, true, false, false) == F, "a client busy past the wait (its intro never ended) falls back");
        Check(L.NextGuardStep(false, false, true, true, true, false) == A && L.NextGuardStep(false, false, true, false, false, false) == P,
            "a visit just shown is laid out once more when the client is done");
        Check(L.NextGuardStep(false, false, false, true, true, false) == A, "a first failure (Leave measured at x 12872) is laid out again before deciding");
        Check(L.NextGuardStep(false, false, false, true, true, true) == F && L.NextGuardStep(false, false, false, false, true, false) == F,
            "a failure after laying out again (or with nothing to lay again) falls back");
        Check(L.NextGuardStep(false, false, false, true, false, false) == P && L.NextGuardStep(false, false, false, true, false, true) == P, "a layout that passes is the visit's");
    }

    internal static void Run()
    {
        TwentyOneByNine();
        GuardSteps();
        // A deck row's click on a tab with one entry per copy: the first copy, then the next one on each click.
        var cards = new List<string> { "A", "B", "B", "C", "B" };
        Check(L.RowEntry(cards, "B", 0, 1) == 1 && L.RowEntry(cards, "B", 1, 1) == 2 && L.RowEntry(cards, "B", 2, 1) == 4 && L.RowEntry(cards, "B", 4, 1) == 1
            && L.RowEntry(cards, "C", 1, 1) == 3 && L.RowEntry(cards, "Z", 0, 1) == -1 && L.RowEntry(cards, "B", 0, 3) == 4 && L.RowEntry(cards, "B", 1, 3) == 1,
            "a deck row shows its card's first copy, then the next on each click");
        // The stage: the grid fitted to the screen, centred, y flipped.
        L.Stage hd = L.Fit(1920, 1080), wide = L.Fit(3440, 1440);
        Check(Near(hd.Scale, 1.5f) && Near(hd.X, 0) && Near(hd.Y, 0), "16:9 fills the screen");
        Check(Near(wide.Scale, 2f) && Near(wide.X, 440) && Near(wide.Y, 0), "21:9 is centred with bars at the sides");
        L.Box title = L.Screen(hd, L.TitlePlaque);
        Check(Near(title.X, 675) && Near(title.W, 570) && Near(title.Top, 1080 - 18 * 1.5f) && Near(title.H, 91.5f), "a mock-up box lands on screen, y up");
        Check(Near(L.Px(wide, L.T1), 72), "type sizes scale with the stage");

        // The frame's pieces.
        List<L.Box> counters = L.Counters(new[] { 130f, 130f });
        Check(Near(counters[0].Right, 1252) && Near(counters[1].Right, 1252 - 130 - 22) && !L.Overlap(counters[0], counters[1])
            && !L.Overlap(counters[1], L.TitlePlaque), "the counters right-aligned on the frame, apart from the title");

        // The shop: six cards in 2 x 3, the merchant on the right.
        Check(Near(L.ShopCard(0).X, 334) && Near(L.ShopCard(5).Y, 425) && Near(L.ShopCard(4).CenterX, L.ShopCard(1).CenterX), "the counter is 2 x 3");
        Clean("the shop", With(L.ShopBoxes(4), "lab marker", L.TabBottom, "counter 1", counters[0], "counter 2", counters[1],
            "subtitle", L.Subtitle));
        Check(Enumerable.Range(0, 6).All(i => L.TipBeside(L.ShopCard(i)).Inside(L.Frame)), "a card's balloon stays in the frame");
        var affixes = new List<KeyValuePair<string, L.Box>>();
        for (int i = 0; i < 3; i++) { affixes.Add(new KeyValuePair<string, L.Box>("affix " + i, L.AffixChoice(i, 3))); affixes.Add(new KeyValuePair<string, L.Box>("target " + i, L.BigCard(i, 3))); }
        Clean("the affixes tab", With(affixes, "deck", L.Deck, "subtitle", L.Subtitle, "tab", L.Tab(0), "leave", L.Leave,
            "page before", L.PageBefore, "page count", L.PageCount, "page after", L.PageAfter));
        // Remix 13/12: the page arrows where "More" was: inside its box, the count centred on 640 between them, apart from Reroll
        // and Leave; on the relics' and removals' three big cards (the deck list on the right for Remove), with the balloon.
        Check(L.PageBefore.Inside(L.Primary) && L.PageCount.Inside(L.Primary) && L.PageAfter.Inside(L.Primary) && Near(L.PageCount.CenterX, 640)
            && L.PageBefore.Right < L.PageCount.Left && L.PageCount.Right < L.PageAfter.Left && Near(L.PageCount.Left - L.PageBefore.Right, L.PageAfter.Left - L.PageCount.Right)
            && Near(L.PageBefore.W, L.PageAfter.W) && Near(L.PageBefore.Y, L.Leave.Y) && Near(L.PageAfter.H, L.Leave.H),
            "the page arrows: before, count, after, left to right in More's box, centred on 640, on the buttons row");
        var row = new List<KeyValuePair<string, L.Box>> { new KeyValuePair<string, L.Box>("secondary", L.Secondary), new KeyValuePair<string, L.Box>("leave", L.Leave),
            new KeyValuePair<string, L.Box>("subtitle", L.Subtitle), new KeyValuePair<string, L.Box>("tip", L.BigCardTip), new KeyValuePair<string, L.Box>("deck", L.Deck) };
        for (int i = 0; i < 4; i++) row.Add(new KeyValuePair<string, L.Box>("tab " + (i + 1), L.Tab(i)));
        for (int i = 0; i < 3; i++) { row.Add(new KeyValuePair<string, L.Box>("card " + (i + 1), L.BigCard(i))); row.Add(new KeyValuePair<string, L.Box>("price " + (i + 1), L.BigCardPrice(L.BigCard(i)))); }
        Clean("the relics and removals with their page arrows", With(row, "page before", L.PageBefore, "page count", L.PageCount, "page after", L.PageAfter));
        foreach (L.Stage stage in new[] { L.Fit(1920, 1080), L.Fit(3440, 1440), L.Fit(1280, 1024) })
            Check(new[] { L.PageBefore, L.PageCount, L.PageAfter }.Select(b => L.Screen(stage, b))
                .All(b => b.Left >= 0 && b.Right <= stage.ScreenW && b.Bottom >= 0 && b.Top <= stage.ScreenH), "both arrows and the count on screen (" + stage + ")");

        // The lab: rarities, three big cards with their prices, the deck list; Disenchant and Duplicate.
        Check(Near(L.BigCard(1).CenterX, 640) && Near(L.Rarity(0, 2).CenterX + L.Rarity(1, 2).CenterX, 1280), "the big cards and the rarities centred");
        Clean("the lab", With(L.LabBoxes(4), "subtitle", L.Subtitle, "tip", L.BigCardTip));
        // Once the visit's craft is used the craft tab has no cards: the stamp takes their place.
        Clean("the lab after its craft", With(L.LabBoxes(4).Where(b => !b.Key.StartsWith("card") && !b.Key.StartsWith("price")).ToList(), "crafted", L.CraftedStamp));
        Clean("disenchant", With(L.LabBoxes(0).Where(b => !b.Key.StartsWith("card") && !b.Key.StartsWith("price")).ToList(),
            "card", L.DisenchantCard, "line", L.CentreLine, "note", L.CentreNote, "button", L.Primary));
        Clean("duplicate", With(L.LabBoxes(0).Where(b => !b.Key.StartsWith("card") && !b.Key.StartsWith("price")).ToList(),
            "card", L.DuplicateCard, "arrow", L.DuplicateArrow, "copy", L.DuplicateCopy, "note", L.CentreNote, "button", L.Primary));

        // The events: the portrait, the options, their inner boxes, the balloon.
        Clean("an event of three", With(L.EventBoxes(3), "counter", counters[0]));
        Check(L.PortraitName.Inside(L.PortraitColumn) && L.Portrait.Inside(L.PortraitColumn) && !L.Overlap(L.PortraitColumn, L.OptionsColumn),
            "the portrait and its name plate (on its bottom edge) in the left column, apart from the options");
        Clean("an event of two with its balloon", With(L.EventBoxes(2), "tip", L.EventTip(2)));
        Clean("an event of three with its balloon and its page arrows", With(L.EventBoxes(3), "tip", L.EventTip(3),
            "page before", L.PageBefore, "page count", L.PageCount, "page after", L.PageAfter));
        Check(L.TitlePlaque.Inside(L.TitleFrame) && !L.Overlap(L.HeroCircle, L.RunInfoTitle) && L.GemOn(L.Rarity(0, 4)).Inside(L.Rarity(0, 4)),
            "the title's frame round its plaque, the hero's circle beside the run info, a gem inside its rarity button");
        foreach (L.Box option in new[] { L.Option(1), L.Option(2, 3) })
            Check(new[] { L.OptionCard(option), L.OptionTitle(option), L.OptionLine(option), L.OptionCost(option) }.All(b => b.Inside(option))
                && !L.Overlap(L.OptionTitle(option), L.OptionCost(option)) && !L.Overlap(L.OptionCard(option), L.OptionLine(option)), "an option's card, name, line and cost inside its plate " + option);
        Clean("an event's result", new List<KeyValuePair<string, L.Box>> {
            new KeyValuePair<string, L.Box>("received", L.Received), new KeyValuePair<string, L.Box>("card", L.ResultCard),
            new KeyValuePair<string, L.Box>("after", L.ResultAfter), new KeyValuePair<string, L.Box>("portrait", L.Portrait) });

        // The words.
        Check(RunVisitTexts.Price(15, 20, false, "esES") == "15" && RunVisitTexts.Price(45, 37, false, "esES") == "45 · faltan 8"
            && RunVisitTexts.Price(5, 0, true, "esES") == "+5", "a price says what is missing, a disenchant what it pays");
        Check(RunVisitTexts.Round(3, 8, "esES") == "Ronda 3 de 8" && RunVisitTexts.RunLine(35, 22, "esES") == "Vida máx. 35 · Mazo 22", "the run's info");
        Check(RunVisitTexts.Reroll(false, "esES") == "Volver a tirar · gratis" && RunVisitTexts.Reroll(true, "esES") == "Volver a tirar · usado"
            && RunVisitTexts.Sold("esES") == "COMPRADA" && RunVisitTexts.Leave("esES") == "Salir", "the frame's words");

        // Remix 8.19: the 8.14 screens' price tag, the client's coin counter over an offered card's top-right corner (a card of
        // the 8.18 log's offer: three cards in 1272x560 at 3440x1440).
        var card = new L.Box(852, 628, 400, 560);
        L.Box tag = L.PriceTag(card);
        Check(tag.Right > card.Right && tag.Top > card.Top && tag.Right - card.Right < tag.H * 0.5f && tag.Top - card.Top < tag.H * 0.5f
            && tag.CenterX > card.Left && tag.CenterX < card.Right && tag.CenterY > card.Bottom && tag.CenterY < card.Top
            && tag.W < card.W * 0.7f && tag.H > 30, "a price tag sits over the card's top-right corner, mostly on the card " + tag);
        Check(Math.Abs(tag.W / tag.H - L.CounterAspect) < 0.01f && L.PriceTag(default).Empty, "a tag has the counter's own shape; no card, no tag");
        // Remix 8.43: the page's tags all the same size on one line, whatever the size of their own card (the 8.39 log's page).
        var minion = new L.Box(852, 628, 396, 560);
        var spell = new L.Box(1309, 637, 371, 516);
        var pageRow = new L.Box(852, 628, 1680 - 852, 560);
        L.Box a = L.PriceTag(minion, pageRow), b = L.PriceTag(spell, pageRow);
        Check(Math.Abs(a.H - b.H) < 0.01f && Math.Abs(a.Top - b.Top) < 0.01f && Math.Abs(a.W - b.W) < 0.01f && Math.Abs(a.Right - b.Right - (minion.Right - spell.Right)) < 0.01f
            && L.PriceTag(minion, default).Equals(L.PriceTag(minion)), "a page's tags: one size, one line, each over its own card's right edge");
        // Remix 8.54: the number and the coin, one group in the middle of the bar, room on every side (the live log's tag of 223x48 with
        // its 41 px coin 6 px from the end, and the header's 237x50; numbers of one to four digits, 12 px a digit at 24 px).
        foreach (var size in new[] { new L.Box(1100, 1152, 223, 48), new L.Box(1890, 1214, 237, 50), new L.Box(0, 0, 112, 24) })
            for (int digits = 1; digits <= 4; digits++)
            {
                L.Box[] group = L.CounterGroup(size, digits * 12f * size.H / 24f, size.H * 0.83f);
                Check(group.All(p => p.Inside(size, 0f) && Math.Abs(p.CenterY - size.CenterY) < 0.01f) && group[0].Right < group[1].Left && group[1].Right < size.Right - size.H * 0.2f
                    && group[0].Left > size.Left + size.H * 0.2f && Math.Abs((group[0].Left + group[1].Right) / 2f - size.CenterX) < 0.01f
                    && Math.Abs(group[1].W - group[1].H) < 0.01f, digits + " digits and the coin are inside the bar " + size + ", centred on it");
            }
        Check(L.CounterGroup(tag, 0f, 0f)[0].Empty && Math.Abs(L.CounterGroup(tag, 0f, 0f)[1].CenterX - tag.CenterX) < 0.01f && L.CounterGroup(default, 9f, 9f)[1].Empty,
            "a number not drawn yet leaves the coin alone in the middle");
        Check(RunVisitTexts.TagAmount(45, false) == "45" && RunVisitTexts.TagAmount(3, true) == "+3", "a tag's number: the price, or what a disenchant pays");

        // Remix 8.19: the map's counters, bottom-left inside what is seen of the map (8.18 at 3440x1440: placed at x=69, unseen).
        foreach (L.Box seen in new[] { new L.Box(0, 0, 3440, 1440), new L.Box(440, 0, 2560, 1440), new L.Box(560, 120, 2320, 1200) })
        {
            L.Box[] map = L.MapCounters(seen, 1440);
            Check(map.Length == 1 && map.All(b => b.Inside(seen) && !b.Empty) && map[0].Left > seen.Left
                && map[0].Bottom > seen.Bottom && map[0].Left < seen.Left + seen.W * 0.1f && map[0].Bottom < seen.Bottom + seen.H * 0.1f,
                "the map's gold (the run's one currency since 12/12), bottom-left inside " + seen);
        }
        Check(L.MapCounters(default, 1440).Length == 0, "nothing seen of the map, no counters");
        // Remix 8.43: the gold where VIEW PARTY was: centred on its box, inside it.
        var party = new L.Box(1500, 40, 320, 90);
        L.Box onParty = L.MapGoldOnParty(party);
        Check(Math.Abs(onParty.CenterX - party.CenterX) < 0.01f && Math.Abs(onParty.CenterY - party.CenterY) < 0.01f && onParty.Inside(party, 0.5f)
            && L.MapGoldOnParty(default).Empty, "the map's gold stands where VIEW PARTY was; no button seen, none (bottom-left as before)");
        Check(L.Intersect(new L.Box(0, 0, 3440, 1440), new L.Box(440, -10, 2560, 2000)).ToString() == "(440,0 2560x1440)"
            && L.Intersect(new L.Box(0, 0, 10, 10), new L.Box(20, 20, 5, 5)).Empty, "two boxes' common part");
    }
}
