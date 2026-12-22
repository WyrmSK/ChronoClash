using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using ScreenBox = RunVisitLayout.Box;

// remix 8.22: the run's relics beside the board in a run fight (LISTA-IMPROVEMENTS 1). On a wide screen (the user plays at
// 3440 x 1440) the board leaves an empty strip at each side: the player's relics (the run's passive treasures, its loadout)
// go in the left strip, the boss's (its relics and the run's treasures it holds, remix 8.19's BossTreasures: its loadout) in
// the right one, each as its card in small; the mouse over one shows it large, in the same strip, so its name and text read
// (the client's own card, in the game's language). Client-free, so native-bindings-logic tests it; NativeRunRelicStrips
// measures the client's board and puts the client's card actors on these boxes.
//
// Every box is in screen pixels, y up (RunVisitLayout.Box). Every size is a share of the screen height, so 2560 x 1080 and
// 3440 x 1440 look alike.
// - The board: at least the middle 16:9 of the screen (the client keeps its board there), widened by every part of it that was
//   measured wider (the hands, the heroes, the hero powers, the end turn button, the decks). Nothing goes over it.
// - A strip: from the screen's edge (Edge) to the board, less a gap (Gap); from BottomMargin to TopMargin of the height (the
//   corners hold the client's name plates and the plugin's brand label); less the height of anything else measured there
//   (an obstacle: the tallest free stretch is kept).
// - The cards: as large as fits, at most MaxTile tall, in up to MaxColumns columns, centred in the strip. Below MinTile the side
//   shows nothing (a 16:9 screen has no strip at all), and a side with no relics shows nothing.
// - The mouse over a card: that card at up to MaxBig of the height, as wide as the strip allows, in the strip, level with the
//   card; while the mouse stays on the large card it stays.
//
// remix 9.19 (LISTA-IMPROVEMENTS 4 and LISTA-BUGS 9, the user's layout B: "B me encanta"): in a fight the relics are round coins, a
// cluster of two columns on the floor beside each hero (LayCoins): the player's to the left of the player's hero, from its level up;
// the boss's to the right of the boss's hero, from its level down. Every size is a share of the height and every place is counted
// from the hero, so any screen looks alike and nothing measured can move them from one pass to the next (8.25's name plates cut the
// strip to 108 px, or to none, with five relics or more). The mouse over a coin shows its card large beside the cluster, toward the
// board. A coin pulses with a golden halo when its relic does something (Fired). The visit screens keep their strip of cards.
internal static class RunRelicStrips
{
    internal const string Tag = "RUN_RELIC_STRIPS";
    internal const float BoardAspect = 16f / 9f;
    internal const float Edge = 0.015f, Gap = 0.025f, TopMargin = 0.12f, BottomMargin = 0.12f;
    internal const float MaxTile = 0.17f, MinTile = 0.07f, TileGap = 0.015f;
    internal const float MaxBig = 0.45f, MinGain = 1.3f;
    internal const int MaxColumns = 3;
    // A card's width over its height, until the client's card is measured (a hand card's frame).
    internal const float CardAspect = 0.7f;

    // A measured part of the match screen: a part of the board (it widens the board) or anything else (an obstacle in a strip).
    internal struct Part
    {
        internal string Name;
        internal ScreenBox Box;
        internal bool Board;
        internal Part(string name, ScreenBox box, bool board) { Name = name; Box = box; Board = board; }
    }

    internal sealed class Side
    {
        internal string Who;
        internal bool Left;
        internal List<string> Cards = new List<string>();
        // The free column (empty: none), and the cards' boxes in it, in the order of Cards.
        internal ScreenBox Strip;
        internal List<ScreenBox> Tiles = new List<ScreenBox>();
        internal int Columns, Rows;
        // Why the side shows nothing (null when it shows its cards).
        internal string Why;
        // remix 9.19: round coins beside the hero (LayCoins), not cards in a strip; Strip is then the cluster's box.
        internal bool Coins;
        internal bool Shown => Tiles.Count > 0;
    }

    internal sealed class Layout
    {
        internal float ScreenW, ScreenH, Aspect;
        internal ScreenBox Board;
        // The measured parts that made the board wider than its middle 16:9, and the parts left out (absurd boxes).
        internal List<string> Widened = new List<string>(), Ignored = new List<string>();
        internal List<Part> Parts = new List<Part>();
        internal Side Player, Boss;
        // remix 8.80: the column is beside the run screen's panel (LayVisit), not beside the board.
        internal bool Panel;
        // remix 9.19: a fight's coins beside the heroes (LayCoins).
        internal bool Coins;
    }

    // remix 8.80 (the user): a shop, library, lab or smithy shows the run's relics at the side too, where a fight shows them. A
    // screen with no room beside its middle 16:9 has it beside the run screen's panel, whose left edge is panelLeft.
    internal const float PanelBorder = 0.03f;

    internal static Layout LayVisit(float w, float h, IReadOnlyList<string> relics, float panelLeft, float aspect = CardAspect)
    {
        Layout layout = Lay(w, h, relics, null, null, aspect);
        float left = panelLeft - PanelBorder * h;
        if (layout.Player.Shown || layout.Player.Cards.Count == 0 || !(left > 0 && left < w)) return layout;
        layout.Panel = true;
        layout.Board = new ScreenBox(left, 0, w - left, h);
        layout.Player = Place("player", true, layout.Player.Cards, Column(layout, true), h, layout.Aspect);
        return layout;
    }

    // remix 9.8: the left edge of an offer's panel, as a visit's page has it (RunScreenLayout.Panel), so the relics stand in one place.
    internal static float OfferLeft(RunScreenLayout.Box cards, RunScreenLayout.Box title, float unit) => RunScreenLayout.Panel(cards, title, unit).Left;

    // How deep the run screen's relics stand: in front of the box's frame, whose nearest point is `frame` (the frame covers the
    // screen's sides), never behind the cards nor against the camera.
    internal static float InFront(float cards, float frame, float near) =>
        Math.Min(cards, Math.Max(Math.Max(cards * 0.3f, near * 3f), frame * 0.97f));

    // A loadout as the strips show it: each card once, in order, no blanks.
    internal static List<string> Relics(IEnumerable<string> loadout) =>
        (loadout ?? Enumerable.Empty<string>()).Where(c => !string.IsNullOrWhiteSpace(c)).Distinct(StringComparer.Ordinal).ToList();

    // A box no part of the board can be: empty, much wider or taller than the screen, or wholly off it.
    internal static bool Absurd(ScreenBox box, float w, float h) =>
        box.Empty || box.W > w * 1.05f || box.H > h * 1.05f || box.Right <= 0 || box.Left >= w || box.Top <= 0 || box.Bottom >= h;

    internal static Layout Lay(float w, float h, IReadOnlyList<string> player, IReadOnlyList<string> boss, IEnumerable<Part> parts, float aspect = CardAspect)
    {
        if (!(aspect >= 0.4f && aspect <= 1.2f)) aspect = CardAspect;
        var layout = new Layout { ScreenW = w, ScreenH = h, Aspect = aspect };
        foreach (Part part in parts ?? Enumerable.Empty<Part>())
        {
            if (Absurd(part.Box, w, h)) layout.Ignored.Add(part.Name + " " + part.Box);
            else layout.Parts.Add(part);
        }
        float middle = Math.Min(w, h * BoardAspect);
        float left = (w - middle) / 2f, right = left + middle;
        foreach (Part part in layout.Parts.Where(p => p.Board))
        {
            bool wider = false;
            if (part.Box.Left < left - 0.5f) { left = Math.Max(0, part.Box.Left); wider = true; }
            if (part.Box.Right > right + 0.5f) { right = Math.Min(w, part.Box.Right); wider = true; }
            if (wider) layout.Widened.Add(part.Name);
        }
        layout.Board = new ScreenBox(left, 0, right - left, h);
        layout.Player = Place("player", true, Relics(player), Column(layout, true), h, aspect);
        layout.Boss = Place("boss", false, Relics(boss), Column(layout, false), h, aspect);
        return layout;
    }

    // The free column at one side of the board: between the screen's edge and the board, inside the top and bottom margins,
    // its tallest stretch clear of every obstacle that reaches into it. Empty when there is none.
    internal static ScreenBox Column(Layout layout, bool left)
    {
        float w = layout.ScreenW, h = layout.ScreenH, gap = Gap * h;
        float x0 = left ? Edge * h : layout.Board.Right + gap, x1 = left ? layout.Board.Left - gap : w - Edge * h;
        if (x1 - x0 < 1f) return default;
        var free = new List<KeyValuePair<float, float>> { new KeyValuePair<float, float>(BottomMargin * h, h - TopMargin * h) };
        foreach (Part part in layout.Parts.Where(p => !p.Board && p.Box.Right > x0 - gap && p.Box.Left < x1 + gap))
        {
            float cut0 = part.Box.Bottom - gap, cut1 = part.Box.Top + gap;
            free = free.SelectMany(span => span.Value <= cut0 || span.Key >= cut1 ? new[] { span }
                : new[] { new KeyValuePair<float, float>(span.Key, cut0), new KeyValuePair<float, float>(cut1, span.Value) })
                .Where(span => span.Value - span.Key >= 1f).ToList();
        }
        if (free.Count == 0) return default;
        var tallest = free.OrderByDescending(span => span.Value - span.Key).First();
        return new ScreenBox(x0, tallest.Key, x1 - x0, tallest.Value - tallest.Key);
    }

    // ---- remix 9.19: a fight's coins (layout B).

    // A coin's width, and from one coin's centre to the next, as shares of the height; the inner column's centre from its hero's;
    // the least room kept to the screen's edges; at most CoinRows rows before a column is added outward; the least a coin shrinks to.
    // remix 9.21 (the user: too far apart, across and up): the step is a coin and a sliver (7px at 1440), no longer 0.107.
    internal const float Coin = 0.09f, CoinStep = 0.095f, CoinReach = 0.73f, CoinEdge = 0.012f, CoinRim = 0.05f, MinCoin = 0.04f;
    internal const int CoinRows = 5;
    // Where the heroes stand when they are not measured: the middle of the screen, at these shares of the height (the board's
    // camera at 21:9 and 16:9).
    internal const float PlayerHeroY = 0.23f, BossHeroY = 0.817f;

    // playerHero, bossHero: the heroes' places on screen (their centres; empty: not measured).
    internal static Layout LayCoins(float w, float h, IReadOnlyList<string> player, IReadOnlyList<string> boss, ScreenBox playerHero, ScreenBox bossHero,
        float aspect = CardAspect)
    {
        if (!(aspect >= 0.4f && aspect <= 1.2f)) aspect = CardAspect;
        var layout = new Layout { ScreenW = w, ScreenH = h, Aspect = aspect, Coins = true, Board = new ScreenBox(0, 0, w, h) };
        layout.Player = Cluster("player", true, Relics(player), playerHero.Empty ? w / 2f : playerHero.CenterX, playerHero.Empty ? PlayerHeroY * h : playerHero.CenterY, w, h);
        layout.Boss = Cluster("boss", false, Relics(boss), bossHero.Empty ? w / 2f : bossHero.CenterX, bossHero.Empty ? BossHeroY * h : bossHero.CenterY, w, h);
        return layout;
    }

    // One side's coins: the inner column CoinReach from the hero, the others outward; the first row level with the hero, the next
    // ones away from the board's middle (the player's up, the boss's down); in rows from the left. Smaller, all alike, when the
    // cluster would pass the screen's edge or its rim.
    internal static Side Cluster(string who, bool left, List<string> cards, float heroX, float heroY, float w, float h)
    {
        var side = new Side { Who = who, Left = left, Cards = cards ?? new List<string>(), Coins = true };
        int n = side.Cards.Count;
        if (n == 0) { side.Why = "no relics"; return side; }
        int columns = Math.Max(n == 1 ? 1 : 2, (n + CoinRows - 1) / CoinRows), rows = (n + columns - 1) / columns;
        float inner = left ? heroX - CoinReach * h : heroX + CoinReach * h;
        // How far the cluster reaches from the inner column (outward) and from the first row (away from the middle), at full size.
        float across = (columns - 1) * CoinStep * h + Coin * h / 2f, along = (rows - 1) * CoinStep * h + Coin * h / 2f;
        float roomAcross = left ? inner - CoinEdge * h : w - CoinEdge * h - inner;
        float roomAlong = left ? h - CoinRim * h - heroY : heroY - CoinRim * h;
        float k = Math.Min(1f, Math.Min(roomAcross / across, roomAlong / along));
        if (!(k * Coin >= MinCoin))
        {
            side.Why = "no room: " + n + " coin(s) would be " + R(Math.Max(0, k * Coin * h)) + "px wide beside the hero at (" + R(heroX) + "," + R(heroY) + "), the least is " + R(MinCoin * h) + "px";
            return side;
        }
        float coin = k * Coin * h, step = k * CoinStep * h;
        side.Columns = columns;
        side.Rows = rows;
        for (int i = 0; i < n; i++)
        {
            int row = i / columns, column = i % columns;
            float x = left ? inner - (columns - 1 - column) * step : inner + column * step;
            float y = left ? heroY + row * step : heroY - row * step;
            side.Tiles.Add(ScreenBox.FromCenter(x, y, coin, coin));
        }
        float x0 = side.Tiles.Min(t => t.Left), y0 = side.Tiles.Min(t => t.Bottom);
        side.Strip = new ScreenBox(x0, y0, side.Tiles.Max(t => t.Right) - x0, side.Tiles.Max(t => t.Top) - y0);
        return side;
    }

    // Which relic of a side a block of the game belongs to: the block's card itself, or the card that made it (an enchantment a
    // relic gave); -1 for none.
    internal static int Fired(IReadOnlyList<string> relics, string source, string creator)
    {
        if (relics == null) return -1;
        for (int i = 0; i < relics.Count; i++) if (!string.IsNullOrEmpty(relics[i]) && relics[i] == source) return i;
        for (int i = 0; i < relics.Count; i++) if (!string.IsNullOrEmpty(relics[i]) && relics[i] == creator) return i;
        return -1;
    }

    // The part of a relic's art a coin shows, in texture space (y up): the square the approved mock-up used. A card's art is 512 x 512
    // with white bands above and below the painting (a spell's) or white corners (a minion's oval); this square is inside both.
    internal const float ArtLeft = 0.19f, ArtBottom = 0.247f, ArtSide = 0.62f;
    // No pulse this long after the coins come (the Start of Game and first turn's triggers would make them pop as they appear).
    internal const float PulseQuiet = 2.5f;

    // How a coin looks `t` seconds into its pulse (Pulse seconds long): its size, and its halo's (0: none), as shares of its own.
    internal const float Pulse = 0.9f, PulseGrow = 0.3f, HaloGrow = 0.45f;
    internal static float PulseSize(float t) => t <= 0 || t >= Pulse ? 1f : 1f + PulseGrow * (float)Math.Sin(Math.PI * t / Pulse);
    internal static float HaloSize(float t) => t <= 0 || t >= Pulse ? 0f : 1.1f + HaloGrow * (float)Math.Sin(Math.PI * Math.Min(1f, 1.6f * t / Pulse));

    // The side's cards in its strip: as large as fits (at most MaxTile), in the fewest columns that give that size, centred.
    internal static Side Place(string who, bool left, List<string> cards, ScreenBox strip, float h, float aspect = CardAspect)
    {
        var side = new Side { Who = who, Left = left, Cards = cards ?? new List<string>(), Strip = strip };
        int n = side.Cards.Count;
        if (n == 0) { side.Why = "no relics"; return side; }
        if (strip.Empty) { side.Why = "no room beside the board"; return side; }
        float gap = TileGap * h, best = 0;
        int bestColumns = 1;
        for (int columns = 1; columns <= Math.Min(MaxColumns, n); columns++)
        {
            int rows = (n + columns - 1) / columns;
            float tile = Math.Min(MaxTile * h, Math.Min((strip.H - (rows - 1) * gap) / rows, (strip.W - (columns - 1) * gap) / columns / aspect));
            if (tile > best + 0.5f) { best = tile; bestColumns = columns; }
        }
        if (best < MinTile * h)
        {
            side.Why = "no room: " + n + " card(s) would be " + R(Math.Max(0, best)) + "px tall in a " + strip + " strip, the least is " + R(MinTile * h) + "px";
            return side;
        }
        side.Columns = bestColumns;
        side.Rows = (n + bestColumns - 1) / bestColumns;
        float tileW = best * aspect, gridW = side.Columns * tileW + (side.Columns - 1) * gap, gridH = side.Rows * best + (side.Rows - 1) * gap;
        float x = strip.CenterX - gridW / 2f, top = strip.CenterY + gridH / 2f;
        for (int i = 0; i < n; i++)
        {
            int row = i / side.Columns, column = i % side.Columns;
            // A last row that is not full is centred too.
            int inRow = Math.Min(side.Columns, n - row * side.Columns);
            float rowX = x + (side.Columns - inRow) * (tileW + gap) / 2f;
            side.Tiles.Add(new ScreenBox(rowX + column * (tileW + gap), top - (row + 1) * best - row * gap, tileW, best));
        }
        return side;
    }

    // The card under the mouse at full size, in the strip, level with its small card (inside the screen). Its small box when the
    // strip has no room to show it larger.
    internal static ScreenBox Big(Side side, int index, float h, float aspect = CardAspect)
    {
        if (side == null || index < 0 || index >= side.Tiles.Count) return default;
        ScreenBox tile = side.Tiles[index];
        if (side.Coins)
        {
            // Beside the cluster, toward the board, level with the coin (inside the screen's height).
            float tall = MaxBig * h, wide = tall * aspect, gap = Gap * h, rim = Edge * h;
            float cy = Math.Max(rim + tall / 2f, Math.Min(h - rim - tall / 2f, tile.CenterY));
            return ScreenBox.FromCenter(side.Left ? side.Strip.Right + gap + wide / 2f : side.Strip.Left - gap - wide / 2f, cy, wide, tall);
        }
        float big = Math.Min(MaxBig * h, side.Strip.W / aspect);
        if (big < tile.H * MinGain) return tile;
        float margin = Edge * h;
        float y = Math.Max(margin + big / 2f, Math.Min(h - margin - big / 2f, tile.CenterY));
        return ScreenBox.FromCenter(side.Strip.CenterX, y, big * aspect, big);
    }

    internal static bool Contains(ScreenBox box, float x, float y) => !box.Empty && x >= box.Left && x <= box.Right && y >= box.Bottom && y <= box.Top;

    // Which card is shown large with the mouse at (x, y): the one shown now while the mouse is on its large card, else the
    // small card under the mouse; -1 for none.
    internal static int Hover(Side side, int current, float x, float y, float h, float aspect = CardAspect)
    {
        if (side == null || !side.Shown) return -1;
        if (current >= 0 && current < side.Tiles.Count && Contains(Big(side, current, h, aspect), x, y)) return current;
        for (int i = 0; i < side.Tiles.Count; i++) if (Contains(side.Tiles[i], x, y)) return i;
        return -1;
    }

    // The fight's line for the log: the screen, the board and what widened it, each side's strip and every card's box.
    // landed: the boxes the cards really took on screen (by card), when they differ from the plan.
    internal static string Line(string fight, Layout layout, IReadOnlyDictionary<string, ScreenBox> landed = null)
    {
        string SideText(Side side)
        {
            string head = (side.Left ? "left" : "right") + " (" + side.Who + ")";
            if (!side.Shown) return head + ": " + (side.Cards.Count == 0 ? "none" : side.Cards.Count + " relic(s) " + string.Join(",", side.Cards) + " not shown") + ", " + side.Why
                + (side.Strip.Empty ? "" : "; strip " + side.Strip);
            var cards = side.Cards.Select((card, i) =>
            {
                string text = card + " " + side.Tiles[i];
                if (landed != null && landed.TryGetValue(side.Who + ":" + card, out ScreenBox got) && !Near(got, side.Tiles[i])) text += " landed " + got;
                return text;
            });
            return head + ": " + side.Cards.Count + " relic(s) in " + side.Columns + " column(s) x " + side.Rows + " row(s), " + (side.Coins ? "coins " + R(side.Tiles[0].W) + "px wide" : "cards " + R(side.Tiles[0].H) + "px tall") + ": "
                + string.Join(", ", cards) + "; strip " + side.Strip + "; large on hover " + R(Big(side, 0, layout.ScreenH, layout.Aspect).W) + "x" + R(Big(side, 0, layout.ScreenH, layout.Aspect).H);
        }
        return Tag + " fight " + (fight ?? "-") + " screen " + R(layout.ScreenW) + "x" + R(layout.ScreenH) + " board " + layout.Board
            + " (" + (layout.Coins ? "coins beside the heroes" : layout.Panel ? "beside the run screen's panel" : layout.Widened.Count == 0 ? "its middle 16:9" : "widened by " + string.Join(", ", layout.Widened)) + ")"
            + " | " + SideText(layout.Player) + " | " + SideText(layout.Boss)
            + " | parts " + (layout.Parts.Count == 0 ? "none" : string.Join(", ", layout.Parts.Select(p => p.Name + (p.Board ? "" : " (obstacle)") + " " + p.Box)))
            + (layout.Ignored.Count == 0 ? "" : " | ignored " + string.Join(", ", layout.Ignored));
    }

    private static bool Near(ScreenBox a, ScreenBox b) => Math.Abs(a.X - b.X) <= 3 && Math.Abs(a.Y - b.Y) <= 3 && Math.Abs(a.W - b.W) <= 3 && Math.Abs(a.H - b.H) <= 3;
    private static string R(float v) => ((int)Math.Round(v)).ToString(CultureInfo.InvariantCulture);
}
