using System;
using System.Collections.Generic;
using System.Linq;
using System.Globalization;

// remix.8.4: each run affix's name on a small plate of its own on the run screens (offer cards, the deck list's big card,
// rewards), instead of the coloured name at the start of the card text. The plate is a flat elongated hexagon drawn in
// code (NativeAffixHex: our own mesh and colours, nothing shipped), in the affix tier's colours, with the white outlined
// text of the client's minion-type plate (NativeRacePlate). Client-free, so native-bindings-logic tests it;
// NativeRunAffixPlates draws it on the client's cards: on the run screens and, from remix 8.12, on the cards of a match
// (hand, the big card on hover); where it cannot, the names stay coloured text (RunAffixDisplay.Header).
//
// - Shape: a flat top and bottom, both ends cut to a point at mid-height (Hexagon), a thin lighter border (Inset).
// - One row: a card's plates side by side, centred, each as wide as its own name (Width), all as tall, as large as the
//   text box's width allows (FitRow, on the names' real widths). The names are at least MinText of the client's own plate
//   text; when the row is too tight for that, the longest names are shortened with an ellipsis (Fill, Shorten), and only
//   when that would leave too little of a name, a second row (logged). Sizes are in plate heights.
// - Colour by tier (TierFill, TierBorder): calm, mid-dark fills with a lighter border of the same hue, in the hues of the
//   names in the card text (RunAffixDisplay.TierColor): common green, rare blue, epic violet, legendary orange, mythic red.
internal static class RunAffixPlates
{
    // The gap between plates and between rows.
    internal const float Gap = 0.12f, RowGap = 0.1f;
    // The plate's size against the client's plate on the same card: the largest (for a client text tall on its plate).
    internal const float MaxSize = 0.85f;
    // The name's least size against the client's own plate text: it never gets smaller than this to fit.
    internal const float MinText = 0.7f;
    // The hexagon: each pointed end's length and the padding beside the name, in plate heights (the points keep the angle
    // of the user's 5:1 mockup, 9% of its width); the border's share of the height. A plate is as wide as its name, the
    // padding and the two points (Width); every plate in a row is as tall as the others.
    internal const float Point = 0.45f, Padding = 0.18f, BorderShare = 0.07f;
    // The name's height as a share of its plate's: every plate is as tall as its name makes it, so plates look alike on every
    // card, only their scale differs (clear of the border, the name's outline included).
    internal const float TextShare = 0.66f;
    // The least a shortened name keeps, in its own heights (about four letters and the ellipsis): less than this and the
    // row wraps instead.
    internal const float MinLabel = 3f;
    // A long card text: the plates take the top of its text box, so the client shrinks the text to fit what is left. When
    // that leaves it below Keep of its size with the whole box, the plates give way first (Squeeze): their largest size
    // steps down by SqueezeStep, their names down to SqueezedText of the client's text, before the card text gets smaller.
    internal const float Keep = 0.85f, SqueezedText = 0.6f, SqueezeStep = 0.85f;

    // A plate's width in its own heights, for a name `text` plate heights wide.
    internal static float Width(float text) => Math.Max(0f, text) + 2 * (Point + Padding);

    // The row as it fits: the plates' size against the client's plate, the names' size against the client's plate text,
    // the widest a name may be at the client's text size (Cap: shorten the names past it; infinity when none), and the rows.
    internal struct RowFit
    {
        internal float Size, Text, Cap;
        internal int Rows;
        internal bool Shorten => !float.IsInfinity(Cap);
    }

    // The plates for names `widths` wide and `textH` tall at the client's own text size (in client plate heights), in a row
    // `row` client plate heights wide. Each plate as wide as its name (Width) and as tall as its name makes it (TextShare),
    // all as tall; the names as large as the row allows, at most the client's own size. When that puts them below
    // MinText: at MinText, the longest names cut to Cap so the row fits; when that would cut a name below MinLabel, more
    // rows instead (a last resort; Layout's rows). floor: the names' least size, MinText (SqueezedText for a squeezed row).
    internal static RowFit FitRow(IReadOnlyList<float> widths, float textH, float row, float max = MaxSize, float gap = Gap, float floor = MinText)
    {
        int n = widths?.Count ?? 0;
        if (n == 0 || textH <= 0 || row <= 0) return new RowFit { Size = max, Text = 1f, Cap = float.PositiveInfinity, Rows = n == 0 ? 0 : 1 };
        float sum = widths.Sum(w => Math.Max(0f, w)), fixedPart = n * Width(0) + (n - 1) * gap;
        // The plate's height for each unit of the names' size.
        float perText = textH / TextShare;
        float text = Math.Min(1f, Math.Min(row / (sum + perText * fixedPart), max / perText));
        if (text >= floor - 1e-4f) return new RowFit { Size = text * perText, Text = text, Cap = float.PositiveInfinity, Rows = 1 };

        text = floor;
        float size = Math.Min(max, text * perText);
        float cap = Fill(widths, (row - size * fixedPart) / text);
        if (cap >= MinLabel * textH) return new RowFit { Size = size, Text = text, Cap = cap, Rows = 1 };
        var places = Layout(widths.Select(w => Width(w * text / size)).ToList(), row / size, gap);
        return new RowFit { Size = size, Text = text, Cap = float.PositiveInfinity, Rows = places.Max(p => p.Row) + 1 };
    }

    // The plates' next largest size (client plate heights) when the card text came out `kept` of its own size (with the whole
    // box) under plates `size` tall, their names `textH` tall at the client's text size: SqueezeStep smaller, no smaller than
    // names at SqueezedText. NaN when the text keeps enough of its size, or the plates are as small as they go.
    internal static float Squeeze(float kept, float size, float textH)
    {
        float least = SqueezedText * textH / TextShare;
        if (!(kept < Keep) || textH <= 0 || size <= least + 1e-4f) return float.NaN;
        return Math.Max(least, size * SqueezeStep);
    }

    // The width `cap` at which `widths`, each cut to at most cap, add up to `budget` (the longest are cut first, to the same
    // width); infinity when they fit uncut; 0 when nothing fits.
    internal static float Fill(IReadOnlyList<float> widths, float budget)
    {
        var sorted = widths.Select(w => Math.Max(0f, w)).OrderBy(w => w).ToList();
        if (sorted.Sum() <= budget) return float.PositiveInfinity;
        if (budget <= 0) return 0f;
        float below = 0;
        for (int i = 0; i < sorted.Count; i++)
        {
            int left = sorted.Count - i;
            float cap = (budget - below) / left;
            if (cap <= sorted[i]) return cap;
            below += sorted[i];
        }
        return float.PositiveInfinity;
    }

    internal const string Ellipsis = "\u2026";

    // `label` cut to about `share` of its length (0 to 1), ending in an ellipsis. An amount at its end (" +2", " x2")
    // stays and the words before it are cut. Always shorter than `label`; null when it cannot get shorter.
    internal static string Shorten(string label, float share)
    {
        if (string.IsNullOrEmpty(label)) return null;
        string suffix = "";
        int space = label.LastIndexOf(' ');
        if (space > 0 && space + 2 < label.Length && (label[space + 1] == '+' || label[space + 1] == 'x')
            && label.Substring(space + 2).All(char.IsDigit))
        {
            suffix = label.Substring(space);
            label = label.Substring(0, space);
        }
        string head = label.EndsWith(Ellipsis, StringComparison.Ordinal) ? label.Substring(0, label.Length - Ellipsis.Length) : label;
        int keep = (int)Math.Floor((label.Length + suffix.Length) * Math.Max(0f, Math.Min(1f, share))) - suffix.Length - Ellipsis.Length;
        // Shorter than it was: at least one letter less, counting the ellipsis it gains.
        keep = Math.Min(keep, head.Length - (head.Length == label.Length ? 2 : 1));
        if (keep < 1) return null;
        return head.Substring(0, keep).TrimEnd(' ', '-', ',') + Ellipsis + suffix;
    }

    internal struct Place
    {
        internal int Row;
        // The plate's centre: X from the middle of its row, Y below the top of the first row.
        internal float X, Y;
        // Its width as drawn, and its scale (below 1 only for a plate wider than a row).
        internal float Width, Scale;
    }

    // The plates `widths` wide, in order, side by side in rows no wider than maxRow, each row centred, the first row's top at 0.
    internal static List<Place> Layout(IReadOnlyList<float> widths, float maxRow, float gap = Gap, float rowGap = RowGap)
    {
        var places = new List<Place>();
        if (widths == null || widths.Count == 0) return places;
        maxRow = Math.Max(0.01f, maxRow);
        var rows = new List<List<int>>();
        var drawn = new float[widths.Count];
        var scale = new float[widths.Count];
        float used = 0;
        for (int i = 0; i < widths.Count; i++)
        {
            float w = Math.Max(0.01f, widths[i]);
            scale[i] = w > maxRow ? maxRow / w : 1f;
            drawn[i] = w * scale[i];
            if (rows.Count == 0 || used + gap + drawn[i] > maxRow + 1e-4f)
            {
                rows.Add(new List<int>());
                used = drawn[i];
            }
            else used += gap + drawn[i];
            rows[rows.Count - 1].Add(i);
        }
        var byIndex = new Place[widths.Count];
        for (int r = 0; r < rows.Count; r++)
        {
            float total = 0;
            foreach (int i in rows[r]) total += drawn[i];
            total += gap * (rows[r].Count - 1);
            float x = -total / 2;
            foreach (int i in rows[r])
            {
                byIndex[i] = new Place { Row = r, X = x + drawn[i] / 2, Y = r * (1 + rowGap) + 0.5f, Width = drawn[i], Scale = scale[i] };
                x += drawn[i] + gap;
            }
        }
        places.AddRange(byIndex);
        return places;
    }

    // How tall the rows of `places` are together.
    internal static float Height(IReadOnlyList<Place> places, float rowGap = RowGap)
    {
        int rows = 0;
        foreach (var place in places ?? new List<Place>()) rows = Math.Max(rows, place.Row + 1);
        return rows == 0 ? 0 : rows + (rows - 1) * rowGap;
    }

    // The hexagon `height` tall and `width` heights wide (Width), centred on 0: x, y pairs going round, starting at the right
    // point.
    internal static float[] Hexagon(float height, float width) => Hexagon(height * width, height, height * Point);

    internal static float[] Hexagon(float width, float height, float point)
    {
        float w = width / 2, h = height / 2, flat = w - point;
        return new[] { w, 0f, flat, h, -flat, h, -w, 0f, -flat, -h, flat, -h };
    }

    // A convex polygon (x, y pairs, either way round) moved in by `by` on every edge: the border's inner edge, the same
    // thickness all round.
    internal static float[] Inset(float[] polygon, float by)
    {
        int n = polygon.Length / 2;
        double area = 0;
        for (int i = 0; i < n; i++)
        {
            int j = (i + 1) % n;
            area += polygon[2 * i] * polygon[2 * j + 1] - polygon[2 * j] * polygon[2 * i + 1];
        }
        double turn = area >= 0 ? 1 : -1;
        // Each edge's line moved inward: a point on it and its direction.
        var lines = new double[n, 4];
        for (int i = 0; i < n; i++)
        {
            int j = (i + 1) % n;
            double dx = polygon[2 * j] - polygon[2 * i], dy = polygon[2 * j + 1] - polygon[2 * i + 1], length = Math.Sqrt(dx * dx + dy * dy);
            double nx = -dy / length * turn, ny = dx / length * turn;
            lines[i, 0] = polygon[2 * i] + nx * by;
            lines[i, 1] = polygon[2 * i + 1] + ny * by;
            lines[i, 2] = dx;
            lines[i, 3] = dy;
        }
        var inner = new float[polygon.Length];
        for (int i = 0; i < n; i++)
        {
            // Vertex i: where the moved edge before it meets the moved edge after it.
            int a = (i + n - 1) % n, b = i;
            double cross = lines[a, 2] * lines[b, 3] - lines[a, 3] * lines[b, 2];
            double t = Math.Abs(cross) < 1e-12 ? 0 : ((lines[b, 0] - lines[a, 0]) * lines[b, 3] - (lines[b, 1] - lines[a, 1]) * lines[b, 2]) / cross;
            inner[2 * i] = (float)(lines[a, 0] + lines[a, 2] * t);
            inner[2 * i + 1] = (float)(lines[a, 1] + lines[a, 3] * t);
        }
        return inner;
    }

    // The plate's colours by tier, sRGB: a calm, mid-dark fill (white text reads on it) and a lighter border of the same
    // hue. Rare and legendary are the user's chosen samples; common, epic and mythic match them in lightness and colour
    // strength (OKLCH 0.48 and 0.765). A missing or unknown tier is common.
    internal static string TierFill(string tier)
    {
        switch (tier)
        {
            case "rare": return "#185FA5";
            case "epic": return "#6E4993";
            case "legendary": return "#854F0B";
            case "mythic": return "#9A3936";
            default: return "#2F6D34";
        }
    }

    internal static string TierBorder(string tier)
    {
        switch (tier)
        {
            case "rare": return "#85B7EB";
            case "epic": return "#C3A1EB";
            case "legendary": return "#EF9F27";
            case "mythic": return "#F1968F";
            default: return "#8AC48B";
        }
    }

    // "#RRGGBB" as red, green and blue from 0 to 1.
    internal static float[] Rgb(string hex)
    {
        hex = hex.TrimStart('#');
        var rgb = new float[3];
        for (int c = 0; c < 3; c++) rgb[c] = int.Parse(hex.Substring(c * 2, 2), NumberStyles.HexNumber, CultureInfo.InvariantCulture) / 255f;
        return rgb;
    }
}
