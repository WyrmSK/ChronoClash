// Remix (remix.8.4): the run affixes' plates on the run screens (plugin/RunAffixPlates.cs): the hexagon, rows, sizes, the
// tier colours, and the card text without the affix names where plates show them. Client-free.
internal static class RunAffixPlatesTests
{
    private static void Check(bool ok, string name)
    {
        if (!ok) throw new Exception("run affix plates: " + name);
        Console.WriteLine("PASS run affix plates: " + name);
    }

    private static bool Near(float a, float b, float within = 1e-4f) => Math.Abs(a - b) <= within;

    private static string Keyword(int tag) => tag == 685 ? "Robo de vida" : tag == 192 ? "Daño de hechizos" : null;

    internal static void Run()
    {
        Shape();
        Rows();
        Sizes();
        Colours();
        Text();
    }

    private static void Rows()
    {
        var one = RunAffixPlates.Layout(new[] { 3f }, 10f);
        Check(one.Count == 1 && one[0].Row == 0 && Near(one[0].X, 0) && Near(one[0].Y, 0.5f) && Near(one[0].Width, 3f) && Near(one[0].Scale, 1),
            "one plate: centred, its top at the top");
        Check(Near(RunAffixPlates.Height(one), 1f), "one row is one plate tall");

        var two = RunAffixPlates.Layout(new[] { 3f, 2f }, 10f);
        float total = 3f + RunAffixPlates.Gap + 2f;
        Check(two.All(p => p.Row == 0) && Near(two[0].X, -total / 2 + 1.5f) && Near(two[1].X, total / 2 - 1f)
            && Near(two[1].X - two[0].X, 1.5f + RunAffixPlates.Gap + 1f), "two plates side by side, the pair centred, the gap between them");

        var three = RunAffixPlates.Layout(new[] { 4f, 4f, 3f }, 9f);
        Check(three[0].Row == 0 && three[1].Row == 0 && three[2].Row == 1, "a plate that does not fit goes to the next row");
        Check(Near(three[2].X, 0) && Near(three[2].Y, 1 + RunAffixPlates.RowGap + 0.5f), "the second row is centred under the first, a row gap below it");
        Check(Near(RunAffixPlates.Height(three), 2 + RunAffixPlates.RowGap), "two rows are two plates and a gap tall");
        Check(Near(three[0].X, -(8f + RunAffixPlates.Gap) / 2 + 2f), "the first row centred on its own width");

        var exact = RunAffixPlates.Layout(new[] { 4f, 4f }, 8f + RunAffixPlates.Gap);
        Check(exact.All(p => p.Row == 0), "plates that just fit share the row");

        var wide = RunAffixPlates.Layout(new[] { 12f, 2f }, 6f);
        Check(Near(wide[0].Width, 6f) && Near(wide[0].Scale, 0.5f) && Near(wide[0].X, 0) && wide[1].Row == 1 && Near(wide[1].Scale, 1),
            "a plate wider than the row is scaled down to fit it, alone on its row");

        var many = RunAffixPlates.Layout(new[] { 2f, 2f, 2f, 2f, 2f }, 6.5f);
        Check(string.Join(",", many.Select(p => p.Row)) == "0,0,0,1,1", "five plates wrap three and two");
        Check(RunAffixPlates.Layout(new float[0], 5f).Count == 0 && Near(RunAffixPlates.Height(new List<RunAffixPlates.Place>()), 0), "no plates, no rows");
    }

    private static void Shape()
    {
        const float h = 2f;
        // The user's mockup: 5 heights wide, each point 9% of the width.
        float[] hex = RunAffixPlates.Hexagon(h, 5f);
        float w = h * 5f, point = h * RunAffixPlates.Point;
        var xs = Enumerable.Range(0, 6).Select(i => hex[2 * i]).ToArray();
        var ys = Enumerable.Range(0, 6).Select(i => hex[2 * i + 1]).ToArray();
        Check(hex.Length == 12, "the plate is a hexagon");
        Check(Near(xs.Max() - xs.Min(), w) && Near(ys.Max() - ys.Min(), h), "the hexagon is as wide as asked, in its heights");
        Check(Enumerable.Range(0, 6).Count(i => Near(ys[i], h / 2)) == 2 && Enumerable.Range(0, 6).Count(i => Near(ys[i], -h / 2)) == 2,
            "a flat top and a flat bottom");
        Check(Enumerable.Range(0, 6).Where(i => Near(Math.Abs(xs[i]), w / 2)).All(i => Near(ys[i], 0))
            && Enumerable.Range(0, 6).Count(i => Near(Math.Abs(xs[i]), w / 2)) == 2, "both ends come to a point at mid-height");
        Check(Near(w / 2 - xs.Where((x, i) => Near(ys[i], h / 2)).Max(), point) && Near(point / w, 0.09f),
            "each point is the mockup's: 9% of a 5:1 plate, the same length on any width");
        Check(Near(xs.Sum(), 0) && Near(ys.Sum(), 0), "centred");

        float border = h * RunAffixPlates.BorderShare;
        float[] inner = RunAffixPlates.Inset(hex, border);
        bool even = true, inside = true;
        for (int i = 0; i < 6; i++)
        {
            int j = (i + 1) % 6;
            double dx = hex[2 * j] - hex[2 * i], dy = hex[2 * j + 1] - hex[2 * i + 1], length = Math.Sqrt(dx * dx + dy * dy);
            // The inner edge: parallel to the outer, `border` in from it.
            double ix = inner[2 * j] - inner[2 * i], iy = inner[2 * j + 1] - inner[2 * i + 1];
            if (Math.Abs(dx * iy - dy * ix) > 1e-4) even = false;
            foreach (int k in new[] { i, j })
            {
                double away = Math.Abs((inner[2 * k] - hex[2 * i]) * dy - (inner[2 * k + 1] - hex[2 * i + 1]) * dx) / length;
                if (Math.Abs(away - border) > 1e-4) even = false;
            }
            if (Math.Abs(inner[2 * i]) >= Math.Abs(hex[2 * i]) + 1e-6 && Math.Abs(hex[2 * i]) > 0) inside = false;
            if (Math.Abs(inner[2 * i + 1]) > Math.Abs(hex[2 * i + 1]) + 1e-6) inside = false;
        }
        Check(even, "the border is the same thickness all round, its inner edge parallel to the outer");
        Check(inside && Near(inner.Where((v, k) => k % 2 == 1).Max(), h / 2 - border), "the inner hexagon is inside, a border below the top");
        Check(RunAffixPlates.BorderShare > 0.03f && RunAffixPlates.BorderShare < 0.12f, "a thin border");
        float[] reversed = Enumerable.Range(0, 6).Reverse().SelectMany(i => new[] { hex[2 * i], hex[2 * i + 1] }).ToArray();
        float[] back = RunAffixPlates.Inset(reversed, border);
        Check(Near(back.Where((v, k) => k % 2 == 1).Max(), h / 2 - border), "inset either way round");
        // The name sits on the flat part, clear of the points and the border, with the padding each side.
        Check(RunAffixPlates.Padding > RunAffixPlates.BorderShare && Near(RunAffixPlates.Width(3f), 3f + 2 * (RunAffixPlates.Point + RunAffixPlates.Padding)),
            "a plate is its name, the padding and the two points wide");
        Check(Near(RunAffixPlates.Width(-1f), RunAffixPlates.Width(0f)), "no name: the points and padding alone");
    }

    // Relative luminance (WCAG) of an sRGB colour, and its hue in degrees.
    private static double Luminance(float[] c) => 0.2126 * Linear(c[0]) + 0.7152 * Linear(c[1]) + 0.0722 * Linear(c[2]);
    private static double Linear(float v) => v <= 0.04045 ? v / 12.92 : Math.Pow((v + 0.055) / 1.055, 2.4);
    private static double Hue(float[] c)
    {
        float max = c.Max(), min = c.Min(), d = max - min;
        if (d <= 0) return 0;
        double h = max == c[0] ? (c[1] - c[2]) / d % 6 : max == c[1] ? (c[2] - c[0]) / d + 2 : (c[0] - c[1]) / d + 4;
        return (h * 60 + 360) % 360;
    }
    private static double Apart(double a, double b) { double d = Math.Abs(a - b) % 360; return Math.Min(d, 360 - d); }

    private static void Colours()
    {
        var tiers = new[] { "common", "rare", "epic", "legendary", "mythic" };
        Check(RunAffixPlates.TierFill("rare") == "#185FA5" && RunAffixPlates.TierBorder("rare") == "#85B7EB", "rare is the chosen blue sample");
        Check(RunAffixPlates.TierFill("legendary") == "#854F0B" && RunAffixPlates.TierBorder("legendary") == "#EF9F27", "legendary is the chosen amber sample");
        var hue = new Dictionary<string, double>();
        foreach (string t in tiers)
        {
            float[] fill = RunAffixPlates.Rgb(RunAffixPlates.TierFill(t)), border = RunAffixPlates.Rgb(RunAffixPlates.TierBorder(t));
            hue[t] = Hue(fill);
            double white = 1.05 / (Luminance(fill) + 0.05);
            Check(white >= 4.5 && Luminance(fill) >= 0.05, t + ": a mid-dark fill, white text reads on it (" + white.ToString("0.0") + ":1)");
            Check(Luminance(border) > 3 * Luminance(fill), t + ": the border is lighter than the fill");
            Check(Apart(Hue(border), hue[t]) <= 12, t + ": the border has the fill's hue");
            float max = fill.Max(), min = fill.Min();
            Check((max - min) / max <= 0.92f, t + ": the fill is calm, not a pure colour");
            // The same family as the name's colour in the card text.
            Check(Apart(hue[t], Hue(RunAffixPlates.Rgb(RunAffixDisplay.TierColor(t)))) <= 30, t + ": the hue of its name (" + RunAffixDisplay.TierColor(t) + ")");
        }
        Check(hue["common"] > 90 && hue["common"] < 160, "common is green");
        Check(hue["rare"] > 190 && hue["rare"] < 235, "rare is blue");
        Check(hue["epic"] > 255 && hue["epic"] < 300, "epic is violet");
        Check(hue["legendary"] > 22 && hue["legendary"] < 45, "legendary is orange");
        Check(hue["mythic"] < 15 || hue["mythic"] > 345, "mythic is red");
        foreach (string a in tiers)
            foreach (string b in tiers.Where(o => string.CompareOrdinal(a, o) < 0))
                Check(Apart(hue[a], hue[b]) >= 25, a + " and " + b + " are far apart (" + Apart(hue[a], hue[b]).ToString("0") + " degrees)");
        // Alike in lightness: no tier shouts over the others.
        var light = tiers.Select(t => Luminance(RunAffixPlates.Rgb(RunAffixPlates.TierFill(t)))).ToList();
        Check(light.Max() / light.Min() < 2, "the fills are alike in lightness");
        Check(RunAffixPlates.TierFill(null) == RunAffixPlates.TierFill("common") && RunAffixPlates.TierBorder("unknown") == RunAffixPlates.TierBorder("common"),
            "no tier is common");
    }

    private static void Sizes()
    {
        // In client plate heights: the names about 0.4 tall at the client's own size, a letter about 0.33 wide; the text box
        // about 7.4 wide (the 8.8 log puts it between 6.2 and 10.2).
        const float textH = 0.4f, letter = 0.33f, box = 7.4f;
        float W(string name) => name.Length * letter;
        float pad = 2 * (RunAffixPlates.Point + RunAffixPlates.Padding);

        var one = RunAffixPlates.FitRow(new[] { W("Lifesteal") }, textH, box);
        float tallAsText = textH / RunAffixPlates.TextShare;
        Check(one.Rows == 1 && Near(one.Size, tallAsText) && Near(one.Text, 1f) && !one.Shorten && one.Size < RunAffixPlates.MaxSize,
            "one affix: the client's own text size, the plate as tall as its name makes it");

        var names = new[] { W("Taunt"), W("Rush"), W("Lifesteal") };
        var three = RunAffixPlates.FitRow(names, textH, box);
        float used = names.Sum(n => n * three.Text) + three.Size * (3 * pad + 2 * RunAffixPlates.Gap);
        Check(three.Rows == 1 && !three.Shorten && three.Text >= RunAffixPlates.MinText && Near(used, box, 1e-3f),
            "Taunt, Rush, Lifesteal: one row that fills the box on their real widths (text " + three.Text.ToString("0.00") + ")");
        Check(Near(three.Size, three.Text * tallAsText) && three.Text <= 1f, "every plate as tall as its name makes it: the same look on every card");
        // Three equal 5:1 plates (the last round): the row's text was the tightest name's fit, 80% of a plate's width.
        float even = box / (3 * 5f + 2 * RunAffixPlates.Gap);
        float evenText = Math.Min(1f, Math.Min(even * 0.78f / textH, even * 5f * 0.8f / W("Lifesteal")));
        Check(three.Text > evenText + 0.1f, "plates as wide as their names give larger names than three equal plates ("
            + three.Text.ToString("0.00") + " > " + evenText.ToString("0.00") + ")");
        var widths = names.Select(n => RunAffixPlates.Width(n * three.Text / three.Size)).ToList();
        Check(widths[1] < widths[0] && widths[0] < widths[2], "Rush is the shortest plate, Lifesteal the longest");
        var row = RunAffixPlates.Layout(widths, box / three.Size * 1.0005f);
        Check(row.All(p => p.Row == 0 && Near(p.Scale, 1)) && Near(row.Min(p => p.X - p.Width / 2), -row.Max(p => p.X + p.Width / 2), 1e-3f) && Near(RunAffixPlates.Height(row), 1f),
            "the layout keeps them in one centred row, one plate tall");

        var wide = RunAffixPlates.FitRow(names, textH, 40f);
        Check(Near(wide.Size, tallAsText) && Near(wide.Text, 1f), "a wide box: the client's own text size");
        var tallText = RunAffixPlates.FitRow(new[] { W("Rush") }, 0.7f, 40f);
        Check(Near(tallText.Size, RunAffixPlates.MaxSize) && tallText.Text < 1f, "a client text tall on its plate: the plate at most MaxSize, the name smaller");
        var bigText = RunAffixPlates.FitRow(new[] { W("Rush") }, 0.3f, box);
        Check(Near(bigText.Text, 1f) && Near(bigText.Size, 0.3f / RunAffixPlates.TextShare), "the names never grow past the client's own size, nor the plates past them");

        // Too tight: the longest names are cut, all to the same width, at the least text size.
        var longNames = new[] { W("Spell Damage +1"), W("Self-Repairing"), W("Rush") };
        var tight = RunAffixPlates.FitRow(longNames, textH, 6.2f);
        float tightSize = RunAffixPlates.MinText * tallAsText;
        Check(tight.Shorten && tight.Rows == 1 && Near(tight.Text, RunAffixPlates.MinText) && Near(tight.Size, tightSize),
            "three long names in a narrow box: one row at the least text size, the long ones cut");
        float cutUsed = longNames.Sum(n => Math.Min(n, tight.Cap)) * tight.Text + tight.Size * (3 * pad + 2 * RunAffixPlates.Gap);
        Check(Near(cutUsed, 6.2f, 1e-3f) && tight.Cap > W("Rush") && tight.Cap < W("Self-Repairing"), "cut to fill the box; Rush is not cut");

        // Last resort: so tight a name would keep less than MinLabel.
        var wrap = RunAffixPlates.FitRow(new[] { W("Spell Damage +1"), W("Self-Repairing"), W("Necromancer") }, textH, 3f);
        Check(wrap.Rows > 1 && !wrap.Shorten && Near(wrap.Text, RunAffixPlates.MinText), "a box too narrow to cut into: more rows, at the least text size");
        Check(RunAffixPlates.FitRow(new float[0], textH, box).Rows == 0, "no plates, no rows");

        // A long card text (remix 8.12): the plates give way before the card text gets smaller.
        float full = RunAffixPlates.FitRow(new[] { W("Lifesteal") }, textH, box).Size;
        Check(float.IsNaN(RunAffixPlates.Squeeze(RunAffixPlates.Keep, full, textH)) && float.IsNaN(RunAffixPlates.Squeeze(0.95f, full, textH)),
            "a card text that keeps its size: the plates stay as they are");
        float least = RunAffixPlates.SqueezedText * tallAsText, step = full, steps = 0;
        for (float next; !float.IsNaN(next = RunAffixPlates.Squeeze(0.7f, step, textH)); steps++)
        {
            Check(next < step && next >= least - 1e-4f, "each squeeze is smaller, never below names at SqueezedText (" + next.ToString("0.000") + ")");
            step = next;
            if (steps > 10) break;
        }
        Check(Near(step, least) && steps >= 2 && steps <= 4, "a text that stays small: the plates step down to their least in a few tries (" + steps + ")");
        var squeezed = RunAffixPlates.FitRow(new[] { W("Spell Damage +1"), W("Self-Repairing"), W("Rush") }, textH, 6.2f, least, floor: RunAffixPlates.SqueezedText);
        Check(Near(squeezed.Size, least) && Near(squeezed.Text, RunAffixPlates.SqueezedText) && squeezed.Text < RunAffixPlates.MinText && squeezed.Rows == 1,
            "a squeezed row: smaller plates, the names at SqueezedText (cut only past that)");
        Check(RunAffixPlates.SqueezedText >= 0.55f && RunAffixPlates.Keep >= 0.8f, "squeezed names stay readable; the card text keeps most of its size");

        // Fill: the cap that makes the cut widths add up.
        Check(float.IsInfinity(RunAffixPlates.Fill(new[] { 1f, 2f }, 3f)), "everything fits: no cap");
        Check(Near(RunAffixPlates.Fill(new[] { 1f, 4f, 5f }, 7f), 3f), "the longest cut to the same width, the short one kept");
        Check(Near(RunAffixPlates.Fill(new[] { 2f, 2f }, 2f), 1f), "all cut alike when all are long");
        Check(Near(RunAffixPlates.Fill(new[] { 2f }, 0f), 0f), "no room: nothing");
        Check(RunAffixPlates.MinText >= 0.7f - 1e-4f && RunAffixPlates.TextShare < 1 - 2 * RunAffixPlates.BorderShare,
            "names at least 70% of the client's plate text, clear of the border");

        // Shortening.
        string e = RunAffixPlates.Ellipsis;
        Check(RunAffixPlates.Shorten("Self-Repairing", 0.6f) == "Self-Re" + e, "a long name is cut with an ellipsis: " + RunAffixPlates.Shorten("Self-Repairing", 0.6f));
        string spell = RunAffixPlates.Shorten("Spell Damage +1", 0.7f);
        Check(spell != null && spell.EndsWith(e + " +1") && spell.StartsWith("Spell") && spell.Length < "Spell Damage +1".Length,
            "an amount at the end stays: " + spell);
        string twice = RunAffixPlates.Shorten("Necromancer x2", 0.6f);
        Check(twice != null && twice.EndsWith(e + " x2"), "x2 stays: " + twice);
        string again = RunAffixPlates.Shorten("Self-Rep" + e, 0.9f);
        Check(again != null && again.EndsWith(e) && !again.EndsWith(e + e) && again.Length < ("Self-Rep" + e).Length, "shortening again gets shorter: " + again);
        Check(RunAffixPlates.Shorten("Rush", 0.99f) == "Ru" + e, "never as long as it was");
        Check(RunAffixPlates.Shorten("Ab", 0.5f) == null && RunAffixPlates.Shorten("", 0.5f) == null, "too short to shorten: null");
        Check(RunAffixPlates.Shorten("Forjado en hechizos", 0.65f) == "Forjado en" + e, "a cut at a space drops the space: " + RunAffixPlates.Shorten("Forjado en hechizos", 0.65f));
    }

    private static void Text()
    {
        var held = new Dictionary<string, List<string>> {
            { "C", new List<string> { "lifesteal", "cost-1", "cost-1", "eternal" } } };
        Func<string, string, string> tiers = (card, affix) => affix == "eternal" ? "legendary" : affix == "lifesteal" ? "rare" : null;
        CardDefOverride entry = RunAffixDisplay.Build(held, null, tiers).Entries.Single();
        var plates = CardDefOverrideRules.PlateTexts(entry, "esES", Keyword);
        Check(string.Join(" | ", plates.Select(p => p.Key + "/" + p.Value)) == "Robo de vida/rare | Barato x2/common | Eterno/legendary",
            "a plate per affix, in order: the client's keyword, a stacked number with x2, no tier name (the colour says it): "
            + string.Join(" | ", plates.Select(p => p.Key + "/" + p.Value)));
        Check(string.Join(" | ", CardDefOverrideRules.PlateTexts(entry, null, Keyword).Select(p => p.Key)) == "Robo de vida | Cheap x2 | Eternal",
            "English plates");

        string text = CardDefOverrideRules.Text(entry, "esES", "Roba una carta.", Keyword);
        string plated = CardDefOverrideRules.Text(entry, "esES", "Roba una carta.", Keyword, plated: true);
        Check(text.StartsWith("<color=") && text.Contains("Eterno") && text.EndsWith("Roba una carta."), "without plates the text names the affixes");
        Check(plated.StartsWith("Roba una carta.") && !plated.Contains("Barato") && !plated.Contains("Eterno") && !plated.Contains("<color")
            && plated.EndsWith("Roba una carta."), "with plates the names leave the text (" + plated + ")");
        Check(CardDefOverrideRules.Text(entry, "esES", "[x]Roba\nuna carta.", Keyword, plated: true) == "[x]Roba\nuna carta.",
            "with plates a hand-laid text keeps its [x] first");
        Check(CardDefOverrideRules.Text(entry, "esES", "", Keyword, plated: true) == "", "with plates a card with no text has none");

        // A card text with no plates (a challenge, a relic set's line) is the same either way.
        var challenge = new CardDefOverride { CardId = "X" };
        challenge.Lead.Add(new Dictionary<string, string> { { "enUS", "<b>Lead</b>" } });
        Check(CardDefOverrideRules.Text(challenge, null, "Text", Keyword, plated: true) == "<b>Lead</b>\nText", "an entry with no plates keeps its lead");

        // Merged with a relic set's line (RunRemixScreen.Merge), the plates come along.
        var relic = new CardDefOverride { CardId = "C" };
        relic.Lines.Add(new Dictionary<string, string> { { "enUS", "Set 1/3" } });
        var merged = RunRemixScreen.Merge(new[] { entry, relic }).Single();
        Check(merged.Plates.Count == 3 && CardDefOverrideRules.Text(merged, null, "Draw.", Keyword, plated: true) == "Draw.\nSet 1/3",
            "a merged card keeps its plates and its other lines");

        var spell = RunAffixDisplay.Build(new Dictionary<string, List<string>> { { "S", new List<string> { "empowered", "spell-damage" } } }, null).Entries.Single();
        Check(string.Join(" | ", CardDefOverrideRules.PlateTexts(spell, "esMX", Keyword).Select(p => p.Key + "/" + p.Value))
            == "Daño de hechizos +2/common | Daño de hechizos +1/common", "Spell Damage plates carry their amount");
    }
}
