using System;
using System.Collections.Generic;
using System.Linq;
using ScreenBox = RunVisitLayout.Box;

// What the mouse over a coin of the run map shows, and where (NativeRunMapPower draws it). Client-free: native-bindings-logic tests it.
// The user (23/12): an ordinary fight shows the boss's Hero Power card and nothing else; a fight that pays or plays differently
// (an elite, the optional one) shows the card and its text, never one over the other. The visits keep their text alone.
internal static class RunMapHover
{
    // A coin that names a boss shows its Hero Power.
    internal static bool ShowsPower(RunMapKind kind) => RunMapKinds.IsFight(kind);

    // The final boss has nothing of its own to tell (its coin already says what it is), so it is a plain fight here.
    internal static bool ShowsText(RunMapKind kind) => kind != RunMapKind.Fight && kind != RunMapKind.FinalBoss;

    // The card's height against what is seen of the map, and the sizes tried when it does not fit beside everything.
    internal const float High = .4f, Gap = .012f;
    private static readonly float[] Sizes = { 1f, .85f, .7f };

    // The coin's box: of what takes its click, the largest that holds its middle and is of a coin's size; else a box of that size.
    internal static ScreenBox Coin(float x, float y, IEnumerable<ScreenBox> parts, ScreenBox room)
    {
        ScreenBox best = default;
        foreach (ScreenBox part in parts)
            if (!part.Empty && part.Left <= x && part.Right >= x && part.Bottom <= y && part.Top >= y
                && part.H >= room.H * .03f && part.H <= room.H * .3f && part.W <= room.H * .3f && part.W * part.H > best.W * best.H) best = part;
        return best.Empty ? ScreenBox.FromCenter(x, y, room.H * .13f, room.H * .13f) : best;
    }

    // Where the card goes: beside the coin, at its height, on the side away from the middle of the map (the fewest coins and lines
    // are there), or on the other side when it has no room; over or under the coin last. Always whole inside `room`. It keeps off
    // `avoid` (the coin's own text, the deck list), sliding past it or, if that is not enough, getting smaller.
    internal static ScreenBox Place(ScreenBox coin, ScreenBox room, float aspect, IEnumerable<ScreenBox> avoid)
    {
        List<ScreenBox> others = (avoid ?? new ScreenBox[0]).Where(b => !b.Empty).ToList();
        float gap = room.H * Gap;
        ScreenBox best = default;
        float bestCost = float.MaxValue;
        foreach (float size in Sizes)
        {
            float h = room.H * High * size, w = h * aspect;
            if (w > room.W) { h *= room.W / w; w = room.W; }
            float right = coin.Right + gap + w / 2f, left = coin.Left - gap - w / 2f;
            bool outerRight = coin.CenterX >= room.CenterX;
            var xs = new List<float> { outerRight ? right : left, outerRight ? left : right };
            var ys = new List<float> { coin.CenterY };
            foreach (ScreenBox other in others) { ys.Add(other.Top + gap + h / 2f); ys.Add(other.Bottom - gap - h / 2f); }
            var places = xs.SelectMany(x => ys.Select(y => ScreenBox.FromCenter(x, y, w, h))).ToList();
            foreach (ScreenBox other in others)
            {
                places.Add(ScreenBox.FromCenter(other.Right + gap + w / 2f, coin.CenterY, w, h));
                places.Add(ScreenBox.FromCenter(other.Left - gap - w / 2f, coin.CenterY, w, h));
            }
            places.Add(ScreenBox.FromCenter(coin.CenterX, coin.Top + gap + h / 2f, w, h));
            places.Add(ScreenBox.FromCenter(coin.CenterX, coin.Bottom - gap - h / 2f, w, h));
            foreach (ScreenBox place in places)
            {
                ScreenBox kept = Clamp(place, room);
                float cost = Overlap(kept, coin) * 4f + others.Sum(other => Overlap(kept, other));
                if (cost < bestCost - .5f) { best = kept; bestCost = cost; }
            }
            if (bestCost < 1f) break;
        }
        return best;
    }

    internal static ScreenBox Clamp(ScreenBox box, ScreenBox room) => new ScreenBox(
        Math.Max(room.Left, Math.Min(box.X, room.Right - box.W)), Math.Max(room.Bottom, Math.Min(box.Y, room.Top - box.H)), box.W, box.H);

    internal static ScreenBox Union(ScreenBox a, ScreenBox b)
    {
        if (a.Empty || b.Empty) return a.Empty ? b : a;
        float left = Math.Min(a.Left, b.Left), bottom = Math.Min(a.Bottom, b.Bottom);
        return new ScreenBox(left, bottom, Math.Max(a.Right, b.Right) - left, Math.Max(a.Top, b.Top) - bottom);
    }

    internal static float Overlap(ScreenBox a, ScreenBox b)
    {
        float w = Math.Min(a.Right, b.Right) - Math.Max(a.Left, b.Left), h = Math.Min(a.Top, b.Top) - Math.Max(a.Bottom, b.Bottom);
        return w <= 0 || h <= 0 ? 0 : w * h;
    }

    // The coin went somewhere since it was last looked at (the map scrolls or slides in): no card until it has been still a while.
    internal const float Still = .1f;
    internal static bool Moved(float x0, float y0, float x1, float y1, float screenH) => Math.Abs(x1 - x0) + Math.Abs(y1 - y0) > screenH * .001f;
}
