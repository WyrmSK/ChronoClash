using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;

// remix UI v2: the grid of the run's visit screens as the user approved them (remix-ui-design.md, "Grilla, texto y
// alineación"; the mock-ups v2-1-tienda.png, v2-2-laboratorio.png and v2-3-eventos.png). Client-free, so
// native-bindings-logic tests it; NativeRunVisitKit puts the client's own pieces on these boxes.
//
// Every box is in the mock-up's pixels: a 1280 x 720 screen, x from the left, y from the top (as the HTML draws it). Stage
// fits that screen into the real one (scaled to fit, centred), and Screen turns a box into screen pixels (y up, as Unity's
// screen space). The grid, common to the three screens:
//   frame 14 + 28 margin; left column 28-242, centre 262-1018 (centre 640), right column 1038-1252, 20 gutter;
//   content from y 128 to 674; the buttons row 622-674 (secondary left, 214 wide; leave right, 214; the main action
//   centred on 640 when it has no column of its own, or the page arrows with the page count between them);
//   top: the run's info at x 28; the title plaque centred on 640 (y 14); the subtitle centred on 640 (y 84); the counters
//   with their right edge on 1252 (y 24), 22 apart.
// Text sizes are the design's type scale (T1 the title ... T7 the details), in mock-up pixels.
internal static class RunVisitLayout
{
    internal struct Box
    {
        internal float X, Y, W, H;   // left, bottom, width, height (screen space: y up); in the mock-up, Y is the top (y down)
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
        internal Box Inset(float by) => new Box(X + by, Y + by, Math.Max(0, W - 2 * by), Math.Max(0, H - 2 * by));
        internal bool Inside(Box parent, float slack = 0.5f) => Left >= parent.Left - slack && Right <= parent.Right + slack
            && Bottom >= parent.Bottom - slack && Top <= parent.Top + slack;
        public override string ToString() => Empty ? "none" : "(" + R(X) + "," + R(Y) + " " + R(W) + "x" + R(H) + ")";
        private static string R(float v) => ((int)Math.Round(v)).ToString(CultureInfo.InvariantCulture);
    }

    internal const float Width = 1280f, Height = 720f;

    // The mock-up's screen on the real one: Scale mock-up pixels per screen pixel... the other way round: screen pixels per
    // mock-up pixel; X, Y the margins left and below (a 21:9 screen keeps the 16:9 grid in its middle).
    internal struct Stage
    {
        internal float Scale, X, Y, ScreenW, ScreenH;
        public override string ToString() => "stage " + (int)ScreenW + "x" + (int)ScreenH + " scale " + Scale.ToString("0.000", CultureInfo.InvariantCulture)
            + " at (" + (int)X + "," + (int)Y + ")";
    }

    internal static Stage Fit(float screenW, float screenH) => Fit(0, 0, screenW, screenH, screenW, screenH);

    // The grid fitted inside a part of the screen (x, y its bottom-left corner, y up), centred in it. Stage.Y counts from the
    // screen's top (the grid's y goes down).
    internal static Stage Fit(float x, float y, float w, float h, float screenW, float screenH)
    {
        float scale = Math.Min(w / Width, h / Height);
        return new Stage { Scale = scale, X = x + (w - Width * scale) / 2f, Y = screenH - (y + h) + (h - Height * scale) / 2f, ScreenW = screenW, ScreenH = screenH };
    }

    // How much a piece drawn as `got` is scaled to fill `want`: "height", "width", "inside" (both), else 1.
    internal static float FitScale(Box got, Box want, string fit) =>
        got.Empty ? 1f : fit == "height" ? want.H / got.H : fit == "width" ? want.W / got.W : fit == "inside" ? Math.Min(want.W / got.W, want.H / got.H) : 1f;

    // remix 9.23 (the user: "cerciorate que anden los globos de mascotas y heroes"): a balloon the client drew as `got` at its full size,
    // about its own point (atX, atY), put in the bottom-left corner of what is seen. One too small to read (the ring quote was 8x10
    // pixels) grows to BalloonHigh of the seen height, and none is wider than BalloonWide of it. scale: how much it grows; the move
    // is of its point, after growing.
    internal const float BalloonReadable = .18f, BalloonHigh = .3f, BalloonWide = .5f, BalloonMargin = .02f;
    internal static (float Scale, float Dx, float Dy) FitBalloon(Box got, float atX, float atY, Box seen)
    {
        if (got.Empty || seen.Empty) return (1f, 0f, 0f);
        float scale = got.H < seen.H * BalloonReadable ? seen.H * BalloonHigh / got.H : 1f;
        scale = Math.Min(scale, Math.Min(seen.W * BalloonWide / got.W, seen.H * BalloonWide / got.H));
        float margin = seen.H * BalloonMargin, left = atX + (got.Left - atX) * scale, bottom = atY + (got.Bottom - atY) * scale;
        return (scale, seen.Left + margin - left, seen.Bottom + margin - bottom);
    }

    // A box no piece of a visit can be: more than three screens wide or tall, or its centre three screens away (8.16: a slot
    // measured 9482817 px wide).
    internal static bool Absurd(Box box, float screenW, float screenH) =>
        box.W > screenW * 3f || box.H > screenH * 3f || Math.Abs(box.CenterX - screenW / 2f) > screenW * 3f || Math.Abs(box.CenterY - screenH / 2f) > screenH * 3f;

    // ---- The way-out check's next step (NativeRunVisitKit.Guarding), after its first wait.
    // busy: the client is still doing something on the run screen (its option cards coming in behind its own click blocker,
    // the screen loading, a choice playing out); waitedOut: it has been busy for the whole wait. first: the visit was just
    // shown. broken: the layout's check failed. again: this layout is already the one laid out again after a failure.
    // 8.17: a client blocker is never our failure (Wait); a first failure is laid out again before deciding; a client busy
    // past the wait (its intro never ended, nothing can be clicked) and a second failure fall back.
    internal enum GuardStep { Wait, LayAgain, Pass, FallBack }

    internal static GuardStep NextGuardStep(bool busy, bool waitedOut, bool first, bool canLayAgain, bool broken, bool again)
    {
        if (busy) return waitedOut ? GuardStep.FallBack : GuardStep.Wait;
        if (first && canLayAgain) return GuardStep.LayAgain;
        if (!broken) return GuardStep.Pass;
        return !again && canLayAgain ? GuardStep.LayAgain : GuardStep.FallBack;
    }

    // A mock-up box (top-left origin, y down) in screen pixels (bottom-left origin, y up).
    internal static Box Screen(Stage stage, Box mock) =>
        new Box(stage.X + mock.X * stage.Scale, stage.ScreenH - stage.Y - (mock.Y + mock.H) * stage.Scale, mock.W * stage.Scale, mock.H * stage.Scale);

    internal static float Px(Stage stage, float mockPx) => mockPx * stage.Scale;

    // A box of the mock-up (x, y its top-left corner).
    internal static Box M(float x, float y, float w, float h) => new Box(x, y, w, h);

    // ---- Type scale (mock-up pixels).
    internal const float T1 = 36f, T2 = 28f, T3 = 22f, T4 = 21f, T5 = 17f, T6 = 15f, T7 = 12.5f;

    // ---- The frame, on every screen.
    internal static readonly Box Screen1280 = M(0, 0, Width, Height);
    internal static readonly Box Frame = M(14, 14, 1252, 692);
    internal static readonly Box LeftColumn = M(28, 128, 214, 546), Centre = M(262, 128, 756, 546), RightColumn = M(1038, 128, 214, 546);
    // The run's info: the hero's portrait in a circle (58 px and its ring), then the round and the run's line beside it.
    internal static readonly Box HeroCircle = M(26, 16, 66, 66);
    internal static readonly Box RunInfoTitle = M(102, 22, 200, 26), RunInfoLine = M(102, 48, 200, 22);
    // The title plaque and its gold frame behind it (6 px at the sides, 4 above and below), the frame on the stage's top edge.
    internal static readonly Box TitlePlaque = M(450, 18, 380, 61), TitleText = M(470, 23, 340, 50);
    internal static readonly Box TitleFrame = M(444, 14, 392, 69);
    internal static readonly Box Subtitle = M(262, 84, 756, 26);
    internal static readonly Box Secondary = M(28, 622, 214, 52), Leave = M(1038, 622, 214, 52), Primary = M(520, 622, 240, 52);
    // Remix 13/12: the page arrows and the count between them (RunPageArrows), where "More" was: inside Primary, 8 apart.
    internal static readonly Box PageBefore = M(520, 622, 72, 52), PageCount = M(600, 622, 80, 52), PageAfter = M(688, 622, 72, 52);
    internal const float CounterH = 48f, CounterGap = 22f, CounterRight = 1252f, CounterTop = 24f;

    // The counters right to left from the frame's right edge (widths in mock-up pixels; the visits show the gold, 130).
    internal static List<Box> Counters(IList<float> widths)
    {
        var boxes = new List<Box>();
        float right = CounterRight;
        foreach (float w in widths)
        {
            boxes.Add(M(right - w, CounterTop, w, CounterH));
            right -= w + CounterGap;
        }
        return boxes;
    }

    // A marker (tab) of the left column, from the top (the shop's Cartas, Afijos...; the lab's Fabricar...), 68 apart.
    internal static Box Tab(int index) => M(28, 128 + 68 * index, 214, 56);
    // The lab's marker to the shop: at the bottom of the column, 18 above the buttons row.
    internal static readonly Box TabBottom = M(28, 548, 214, 56);

    // ---- The shop: «el mostrador del mercader».
    internal static readonly Box ShopCounter = Centre;
    internal static Box ShopCard(int index) => M(334 + 236 * (index % 3), 155 + 270 * (index / 3), 140, 196);
    // The price under its card, centred on it.
    internal static Box PriceUnder(Box card) => M(card.CenterX - 60, card.Y + card.H + 8, 120, 32);
    internal static readonly Box Merchant = M(1045, 128, 200, 236), MerchantName = M(1060, 346, 170, 38), MerchantSay = M(1038, 412, 214, 118);
    // The help balloon: beside the card on its right, aligned to its top (on its left when the right has no room).
    internal static Box TipBeside(Box card, float w = 250, float h = 112)
    {
        Box right = M(card.Right + 14, card.Y, w, h);
        return right.Right <= Frame.Right - 14 ? right : M(card.Left - 14 - w, card.Y, w, h);
    }
    // The affixes tab, step 1: the three affixes on sale as a row of choices at the top of the counter; step 2: the card of
    // the deck list's row, big in the middle, its price under it.
    internal static Box AffixChoice(int index, int count)
    {
        const float w = 230, gap = 20;
        float total = count * w + Math.Max(0, count - 1) * gap;
        return M(Centre.CenterX - total / 2f + index * (w + gap), 140, w, 52);
    }

    // ---- Three big cards (the lab's craft, like the Arena's draft; the shop's relics and removals).
    internal static Box BigCard(int index, int count = 3)
    {
        const float w = 175, h = 245, step = 232;
        float first = Centre.CenterX - (count - 1) * step / 2f - w / 2f;
        return M(first + index * step, 214, w, h);
    }
    internal static Box BigCardPrice(Box card) => M(card.CenterX - 60, card.Y + card.H + 12, 120, 32);
    // The balloon of the three big cards: centred on 640 under the prices.
    internal static readonly Box BigCardTip = M(510, 512, 260, 100);

    // ---- The lab: «la mesa del alquimista».
    internal static Box Rarity(int index, int count = 4)
    {
        const float w = 166, step = 184;
        float first = Centre.CenterX - (count - 1) * step / 2f - w / 2f;
        return M(first + index * step, 128, w, 50);
    }
    internal static readonly Box Deck = M(1038, 128, 214, 480);
    internal static readonly Box DisenchantCard = M(528, 150, 224, 314);
    internal static readonly Box DuplicateCard = M(394, 160, 196, 274), DuplicateArrow = M(590, 270, 100, 48), DuplicateCopy = M(690, 160, 196, 274);
    internal static readonly Box CentreLine = M(262, 490, 756, 30), CentreNote = M(262, 524, 756, 24);
    internal static readonly Box CraftedStamp = M(390, 316, 500, 44);

    // ---- The events: «el retrato grande».
    internal static readonly Box PortraitColumn = M(28, 128, 460, 546), OptionsColumn = M(512, 128, 740, 546);
    internal static readonly Box Portrait = M(78, 170, 360, 430), PortraitName = M(158, 582, 200, 38);
    internal static readonly Box EventSay = M(512, 128, 740, 64);
    // One or two options: 104 high, 128 apart; three: 100 high, 112 apart, so the balloon still fits under them.
    internal static Box Option(int index, int count = 2) => count >= 3 ? M(512, 200 + 112 * index, 740, 100) : M(512, 228 + 128 * index, 740, 104);
    internal static Box OptionCard(Box option) => M(option.X + 16, option.Y + 5, 68, 94);
    internal static Box OptionTitle(Box option) => M(option.X + 104, option.Y + 12, option.W - 104 - 210, 30);
    internal static Box OptionLine(Box option) => M(option.X + 104, option.Y + 46, option.W - 104 - 24, 44);
    internal static Box OptionCost(Box option) => M(option.Right - 14 - 190, option.Y + 14, 190, 32);
    // The balloon: aligned to the options' left edge, under them (with three, a shorter one under the tighter options).
    internal static Box EventTip(int options) => options >= 3 ? M(512, 536, 320, 80) : M(512, 228 + 128 * options, 320, 104);
    // A rarity's gem on its button, at the left.
    internal static Box GemOn(Box button) => M(button.X + 6, button.Y + (button.H - 38) / 2f, 38, 38);
    internal static readonly Box Received = M(512, 134, 740, 34), ResultCard = M(774, 186, 217, 304), ResultAfter = M(512, 512, 740, 54);

    // ---- Remix 8.19: the client's coin counter (NativeCurrencyCounter) on screen boxes, in screen pixels (y up).

    // The counter's drawn width over its height (the map's in the 8.18 log: 253x54).
    internal const float CounterAspect = 4.7f;
    // remix 8.54: the run's gold on a visit's header line, as a share of a button's height.
    internal const float HeaderCounter = 0.9f;

    // remix 8.54 (the user: the coin was cut off at the bar's right end, the total showed none): the number and, right of it, the coin
    // as one group in the middle of the counter's bar, with room on every side. The number keeps its drawn size unless the bar is
    // too small for it. numberW 0 (not drawn yet): the coin alone. Returns the number's box, then the coin's.
    internal const float CoinHeight = 0.74f, CoinGap = 0.16f, NumberHeight = 0.8f, GroupWidth = 0.84f;
    internal static Box[] CounterGroup(Box bar, float numberW, float numberH)
    {
        if (bar.Empty) return new Box[2];
        float coin = bar.H * CoinHeight, gap = numberW > 0 ? bar.H * CoinGap : 0f;
        float k = numberW <= 0 || numberH <= 0 ? 0f : Math.Min(1f, Math.Min(bar.H * NumberHeight / numberH, (bar.W * GroupWidth - coin - gap) / numberW));
        float w = numberW * k, left = bar.CenterX - (w + gap + coin) / 2f;
        return new[] { w > 0 ? Box.FromCenter(left + w / 2f, bar.CenterY, w, numberH * k) : default, Box.FromCenter(left + w + gap + coin / 2f, bar.CenterY, coin, coin) };
    }
    // A price tag on an offered card: as tall as this share of the card, over its top-right corner, sticking out of it by this
    // share of its own height (8.18: the price ribbon under the card hid behind the 8.14 tabs).
    internal const float TagHeight = 0.085f, TagOverhang = 0.25f;

    internal static Box PriceTag(Box card)
    {
        if (card.Empty) return default;
        float h = card.H * TagHeight, w = h * CounterAspect, o = h * TagOverhang;
        return new Box(card.Right + o - w, card.Top + o - h, w, h);
    }

    // remix 8.43 (the user, 13/12: "todas las cajas de oro a la misma altura"): the tags of one page all the same size on one
    // line. A minion's card and a spell's are not the same size on screen (the 8.39 log: 396x560 and 371x516), so each tag
    // is sized and topped by the page's tallest card (`row`: the page's cards together), over its own card's right edge.
    internal static Box PriceTag(Box card, Box row)
    {
        if (card.Empty) return default;
        if (row.Empty) return PriceTag(card);
        float h = row.H * TagHeight, w = h * CounterAspect, o = h * TagOverhang;
        return new Box(card.Right + o - w, row.Top + o - h, w, h);
    }

    // Two boxes' common part (empty when they do not meet).
    internal static Box Intersect(Box a, Box b)
    {
        float left = Math.Max(a.Left, b.Left), right = Math.Min(a.Right, b.Right), bottom = Math.Max(a.Bottom, b.Bottom), top = Math.Min(a.Top, b.Top);
        return right > left && top > bottom ? new Box(left, bottom, right - left, top - bottom) : default;
    }

    // The run map's gold counter (the run's one currency since 12/12): bottom-left of what is seen of the map (`visible`: the map camera's rect, inside the
    // box's frame panels), each a twentieth of the screen tall, a margin of half that from the edges (8.18 at 21:9: placed at
    // x=69 by the screen's edge, they were not seen).
    internal static Box[] MapCounters(Box visible, float screenH)
    {
        if (visible.Empty) return new Box[0];
        float h = Math.Min(screenH * 0.055f, visible.H * 0.2f), w = h * CounterAspect, m = h * 0.5f;
        return new[] { new Box(visible.Left + m, visible.Bottom + m, w, h) };
    }

    // remix 8.43 (the user, 14/12: "volar el botón VIEW PARTY; en su lugar va el cuadro de oro que ya existe"): the gold counter
    // where the map's VIEW PARTY button was (`party`: its box before it was put away), centred on it, a little shorter than it (the
    // counter keeps its own shape inside: NativeCurrencyCounter.Fit). Empty without the button's box: the counter then stays
    // bottom-left (MapCounters).
    internal static Box MapGoldOnParty(Box party) =>
        party.Empty ? default : Box.FromCenter(party.CenterX, party.CenterY, party.W, party.H * 0.8f);

    // ---- Checks: what leaves the frame, and what meets what (the log's warnings and the tests).
    internal static bool Overlap(Box a, Box b) => !a.Empty && !b.Empty && a.Left < b.Right - 0.5f && b.Left < a.Right - 0.5f
        && a.Bottom < b.Top - 0.5f && b.Bottom < a.Top - 0.5f;

    internal static List<string> Problems(IList<KeyValuePair<string, Box>> boxes, Box within)
    {
        var problems = new List<string>();
        for (int i = 0; i < boxes.Count; i++)
        {
            Box box = boxes[i].Value;
            if (box.Empty) continue;
            if (!box.Inside(within, 1f)) problems.Add(boxes[i].Key + " " + box + " leaves " + within);
            for (int j = i + 1; j < boxes.Count; j++)
                if (Overlap(box, boxes[j].Value)) problems.Add(boxes[i].Key + " " + box + " meets " + boxes[j].Key + " " + boxes[j].Value);
        }
        return problems;
    }

    // Every box a screen draws, named (the tests check them against the frame and each other; the log names them).
    internal static List<KeyValuePair<string, Box>> ShopBoxes(int tabs)
    {
        var boxes = Frame3(tabs, true);
        for (int i = 0; i < 6; i++) { boxes.Add(P("card " + (i + 1), ShopCard(i))); boxes.Add(P("price " + (i + 1), PriceUnder(ShopCard(i)))); }
        boxes.Add(P("merchant", Merchant)); boxes.Add(P("merchant say", MerchantSay));
        return boxes;
    }

    internal static List<KeyValuePair<string, Box>> LabBoxes(int rarities)
    {
        var boxes = Frame3(3, true);
        boxes.Add(P("tab shop", TabBottom));
        for (int i = 0; i < rarities; i++) boxes.Add(P("rarity " + (i + 1), Rarity(i, rarities)));
        for (int i = 0; i < 3; i++) { boxes.Add(P("card " + (i + 1), BigCard(i))); boxes.Add(P("price " + (i + 1), BigCardPrice(BigCard(i)))); }
        boxes.Add(P("deck", Deck));
        return boxes;
    }

    internal static List<KeyValuePair<string, Box>> EventBoxes(int options)
    {
        var boxes = Frame3(0, false);
        boxes.Add(P("portrait", Portrait)); boxes.Add(P("say", EventSay));
        for (int i = 0; i < options; i++) boxes.Add(P("option " + (i + 1), Option(i, options)));
        return boxes;
    }

    private static List<KeyValuePair<string, Box>> Frame3(int tabs, bool secondary)
    {
        var boxes = new List<KeyValuePair<string, Box>> { P("title frame", TitleFrame), P("leave", Leave), P("hero", HeroCircle), P("run info", RunInfoTitle), P("run line", RunInfoLine) };
        if (secondary) boxes.Add(P("secondary", Secondary));
        for (int i = 0; i < tabs; i++) boxes.Add(P("tab " + (i + 1), Tab(i)));
        return boxes;
    }

    private static KeyValuePair<string, Box> P(string name, Box box) => new KeyValuePair<string, Box>(name, box);

    // A click on a deck row (the client's deck list: one row per card) on a tab with one entry per copy (Quitar, Desencantar,
    // since the per-copy affixes): the entry it shows. `cards` are the tab's entries' cards in order, `page` and `size` the
    // page on screen. The card's first copy; a click on a card already on screen shows its next copy, round to the first
    // after the last. -1: the card has no entry.
    internal static int RowEntry(IList<string> cards, string card, int page, int size)
    {
        var copies = Enumerable.Range(0, cards.Count).Where(i => cards[i] == card).ToList();
        if (copies.Count == 0) return -1;
        int start = page * Math.Max(1, size), end = start + Math.Max(1, size);
        var shown = copies.Where(i => i >= start && i < end).ToList();
        if (shown.Count == 0) return copies[0];
        int next = copies.FindIndex(i => i > shown[shown.Count - 1]);
        return next >= 0 ? copies[next] : copies[0];
    }
}

// remix UI v2: the visit screens' words that are not the shop's, lab's or event's own (RunShopScreen, RunLabScreen,
// RunEventScreen keep theirs).
internal static class RunVisitTexts
{
    private static bool Es(string locale) => locale != null && locale.StartsWith("es", StringComparison.Ordinal);

    // The run's info, top left: «Ronda 3 de 8» and «Vida máx. 35 · Mazo 22».
    internal static string Round(int round, int rounds, string locale)
    {
        if (PluginText.IsChinese(locale))
            return rounds > 0
                ? PluginText.Get(locale, "run.visit.round.of", "Round {0} of {1}", round, rounds)
                : PluginText.Get(locale, "run.visit.round", "Round {0}", round);
        return rounds > 0 ? (Es(locale) ? "Ronda " + round + " de " + rounds : "Round " + round + " of " + rounds) : (Es(locale) ? "Ronda " + round : "Round " + round);
    }
    internal static string RunLine(int maxHealth, int deck, string locale) => PluginText.IsChinese(locale)
        ? PluginText.Get(locale, "run.visit.run-line", "Max Health {0} · Deck {1}", maxHealth, deck)
        : (Es(locale) ? "Vida máx. " : "Max Health ") + maxHealth + " · " + (Es(locale) ? "Mazo " : "Deck ") + deck;

    // A counter's number.
    internal static string Count(int amount) => Math.Max(0, amount).ToString(CultureInfo.InvariantCulture);
    // A price tag's number (remix 8.19, NativeRunPriceTags): the price, «+5» for what a disenchant pays.
    internal static string TagAmount(int price, bool earn) => (earn ? "+" : "") + Count(price);

    // A price plate: «15» when it can be paid, «45 · faltan 8» when not, «+5» for what a disenchant pays.
    internal static string Price(int price, int balance, bool earn, string locale) =>
        earn ? "+" + price : price <= balance ? price.ToString(CultureInfo.InvariantCulture)
        : PluginText.IsChinese(locale) ? PluginText.Get(locale, "run.visit.price.short", "{0} · short {1}", price, price - balance)
            : price + (Es(locale) ? " · faltan " : " · short ") + (price - balance);

    // A marker with how many offers it has left: the client draws the number on the plate («Cartas  5»).
    internal static string Marker(string label, int left) => left > 0 ? label + "  " + left : label;

    internal static string Reroll(bool used, string locale) => PluginText.Pick(locale, used ? "run.shop.counter.reroll.used" : "run.shop.counter.reroll.free",
        "Reroll · " + (used ? "used" : "free"), "Volver a tirar · " + (used ? "usado" : "gratis"));

    internal static string Leave(string locale) => PluginText.Pick(locale, "run.visit.leave", "Leave", "Salir");
    internal static string Continue(string locale) => PluginText.Pick(locale, "run.visit.continue", "Continue", "Continuar");
    internal static string Received(string locale) => PluginText.Pick(locale, "run.visit.received", "You received", "Recibiste");
    internal static string Sold(string locale) => PluginText.Pick(locale, "run.visit.sold", "SOLD", "COMPRADA");
    internal static string TapToBuy(string locale) => PluginText.Pick(locale, "run.visit.tap.buy", "Tap to buy.", "Tocá para comprar.");
    internal static string TapToChoose(string locale) => PluginText.Pick(locale, "run.visit.tap.choose", "Tap to choose.", "Tocá para elegir.");
    internal static string TapToCraft(string locale) => PluginText.Pick(locale, "run.visit.tap.craft", "Tap to craft.", "Tocá para fabricar.");
    internal static string Short(int missing, string currency, string locale) => PluginText.IsChinese(locale)
        ? PluginText.Get(locale, "run.visit.short", "You are {0} short.", RunShopScreen.Amount(missing, currency, locale))
        : Es(locale) ? "Te faltan " + RunShopScreen.Amount(missing, currency, locale) + "." : "You are " + RunShopScreen.Amount(missing, currency, locale) + " short.";

    // The deck list's heading in the lab and in the affixes' second step.
    internal static string DeckHeading(int cards, string locale) => PluginText.Pick(locale, "run.visit.deck-heading", "Your deck · {0}", "Tu mazo · {0}", cards);
    internal static string WhichCard(string affix, string locale) => PluginText.Pick(locale, "run.visit.which-card", "Which card takes {0}?", "¿Qué carta recibe {0}?", affix);
    internal static string PickFromDeck(string tab, string locale)
    {
        if (PluginText.IsChinese(locale))
        {
            switch (tab)
            {
                case "Disenchant": return PluginText.Get(locale, "run.visit.pick.disenchant", "Tap a card of your deck to see the gold it gives.");
                case "Duplicate": return PluginText.Get(locale, "run.visit.pick.duplicate", "Tap a card of your deck to see its copy and its price.");
                default: return PluginText.Get(locale, "run.visit.pick.default", "Tap a card of your deck that can take it.");
            }
        }
        bool es = Es(locale);
        switch (tab)
        {
            case "Disenchant": return es ? "Tocá una carta de tu mazo para ver cuánto oro da." : "Tap a card of your deck to see the gold it gives.";
            case "Duplicate": return es ? "Tocá una carta de tu mazo para ver su copia y su precio." : "Tap a card of your deck to see its copy and its price.";
            default: return es ? "Tocá una carta de tu mazo que pueda llevarlo." : "Tap a card of your deck that can take it.";
        }
    }
    internal static string DisenchantPays(int gold, string locale) => PluginText.IsChinese(locale)
        ? PluginText.Get(locale, "run.visit.disenchant-pays", "Gives +{0} gold.", gold)
        : Es(locale) ? "Te da +" + gold + " de oro." : "Gives +" + gold + " gold.";
    internal static string DisenchantNote(string locale) => Es(locale)
        ? "Las cartas grises no se pueden desencantar: los tesoros, y ninguna si el mazo quedaría por debajo del mínimo."
        : PluginText.Get(locale, "run.visit.disenchant-note", "Grey cards cannot be disenchanted: treasures, and none when the deck would drop below its minimum.");
    internal static string DuplicateNote(int price, string locale) => PluginText.IsChinese(locale)
        ? PluginText.Get(locale, "run.visit.duplicate-note", "The copy keeps its upgrades. Price: {0}.", RunShopScreen.Gold(price, locale))
        : Es(locale) ? "La copia lleva sus mejoras. Precio: " + RunShopScreen.Gold(price, locale) + "." : "The copy keeps its upgrades. Price: " + RunShopScreen.Gold(price, locale) + ".";
    internal static string DisenchantButton(int gold, string locale) => Es(locale)
        ? "Desencantar · +" + gold : PluginText.Get(locale, "run.visit.disenchant-button", "Disenchant · +{0}", gold);
    internal static string DuplicateButton(int price, string locale) => Es(locale)
        ? "Duplicar · " + price : PluginText.Get(locale, "run.visit.duplicate-button", "Duplicate · {0}", price);
    internal static string BuyButton(int price, string locale) => Es(locale)
        ? "Comprar · " + price : PluginText.Get(locale, "run.visit.buy-button", "Buy · {0}", price);
    internal static string Crafted(string locale) => PluginText.Pick(locale, "run.visit.crafted", "ALREADY CRAFTED THIS VISIT", "YA FABRICASTE EN ESTA VISITA");
    internal static string Locked(string locale) => PluginText.Pick(locale, "run.visit.locked", "locked", "bloqueado");
}
