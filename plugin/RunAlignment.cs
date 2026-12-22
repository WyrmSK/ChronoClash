using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using LayoutBox = RunScreenLayout.Box;

// remix 8.48 (the user: "el BUY no estaba centrado, y hay varios, hay que revisar"): the alignment rules every remix-made
// button, plate, counter, price tag and line of text on the run's screens is checked against, client-free so
// native-bindings-logic tests them. Boxes are screen pixels, y up. The plugin measures each element, its text and its parent
// and writes one RUN_ALIGN line per element (Line), so a live log proves the alignment without the user.
internal static class RunAlignment
{
    internal const string Tag = "RUN_ALIGN";
    // Text is centred when its middle is within this share of the element's width (and never less than MinSlack pixels).
    internal const float CentreShare = 0.04f, MinSlack = 3f;
    // Vertically, glyph boxes move with descenders ("p", "g"): a wider share.
    internal const float VerticalShare = 0.18f;
    // A label shrunk by the client's ResizeToFit below this (its own size = 1) asks for a wider plate.
    internal const float Shrunk = 0.97f;
    // The extra room a widened plate gets over what the label measured, so it is not shrunk again by a hair.
    internal const float WidenMargin = 1.06f;

    // What is wrong with one element: its text off its middle or past its edges, itself past its parent. Empty: aligned.
    internal static List<string> Problems(LayoutBox element, LayoutBox text, LayoutBox parent)
    {
        var problems = new List<string>();
        if (element.Empty) return problems;
        if (!text.Empty)
        {
            float dx = text.CenterX - element.CenterX, dy = text.CenterY - element.CenterY;
            if (Math.Abs(dx) > Math.Max(MinSlack, element.W * CentreShare)) problems.Add("text off-centre by " + R(dx) + "px across");
            if (Math.Abs(dy) > Math.Max(MinSlack, element.H * VerticalShare)) problems.Add("text off-centre by " + R(dy) + "px up");
            if (!text.Inside(element, 2f)) problems.Add("text " + text + " overflows");
        }
        if (!parent.Empty && !element.Inside(parent, 2f)) problems.Add("leaves its parent " + parent);
        return problems;
    }

    // The log's line for one element: "RUN_ALIGN <screen> <name> rect=… text=… parent=… ok" (or the problems).
    internal static string Line(string screen, string name, LayoutBox element, LayoutBox text, LayoutBox parent)
    {
        var problems = Problems(element, text, parent);
        return Tag + " " + screen + " " + name + " rect=" + element + " text=" + text + " parent=" + parent
            + (element.Empty ? " DRAWS NOTHING" : problems.Count == 0 ? " ok" : " " + string.Join("; ", problems.Select(p => p.ToUpperInvariant())));
    }

    // How far the label's middle must move to sit on the element's (0 when it already does, within the slack).
    internal static float CentreShift(LayoutBox element, LayoutBox text)
    {
        if (element.Empty || text.Empty) return 0f;
        float dx = element.CenterX - text.CenterX;
        return Math.Abs(dx) > Math.Max(1f, element.W * 0.01f) ? dx : 0f;
    }

    // A plate's width scale so its label reads at its own size: `shrink` is how much ResizeToFit shrank it at `scale`
    // (1: not at all). Never narrower than `scale`, never wider than `max`.
    internal static float WidthForLabel(float scale, float shrink, float max)
    {
        if (shrink <= 0f || shrink >= Shrunk) return scale;
        return Math.Max(scale, Math.Min(max, scale / shrink * WidenMargin));
    }

    // One width for a row: the widest any of its labels asks for.
    internal static float RowWidth(IList<float> scales, IList<float> shrinks, float max)
    {
        float width = 0f;
        for (int i = 0; i < scales.Count; i++) width = Math.Max(width, WidthForLabel(scales[i], i < shrinks.Count ? shrinks[i] : 1f, max));
        return width;
    }

    // remix 8.48: the parts of the client's currency icon that draw a currency (the icon holds every currency's art: the gold
    // coin, the dust jar, runestones, arcane orbs...; the client's Bind turns on the one it shows). Gold: the coin (GoldCoinFlat,
    // its material GoldCoin). Dust: the jar (DustJar).
    internal static bool IsCurrencyPart(string name, string material, bool dust)
    {
        string text = ((name ?? "") + " " + (material ?? "")).ToLowerInvariant();
        return text.Contains(dust ? "dust" : "gold");
    }

    // remix 8.48: the map's VIEW PARTY label: the client's GLUE_VIEW_TEAM, as its key (an UberText that looks its text up) or
    // as the words it shows in any case.
    internal const string ViewPartyKey = "GLUE_VIEW_TEAM";

    internal static bool IsViewParty(string text, string localized)
    {
        string t = (text ?? "").Trim();
        if (t.Length == 0) return false;
        if (string.Equals(t, ViewPartyKey, StringComparison.Ordinal)) return true;
        if (!string.IsNullOrEmpty(localized) && string.Equals(t, localized.Trim(), StringComparison.OrdinalIgnoreCase)) return true;
        return string.Equals(t, "View Party", StringComparison.OrdinalIgnoreCase);
    }

    private static string R(float v) => ((int)Math.Round(v)).ToString(CultureInfo.InvariantCulture);
}
