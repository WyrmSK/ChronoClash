using System;
using System.Globalization;

// remix lab UI: the texts of the run's lab screen, "la mesa del alquimista" (the user's approved mockup,
// remix-ui-design.md, v2-2-laboratorio.png). NativeRunLab draws it on the Dungeon Run screen with the client's own pieces.
// Client-free, so native-bindings-logic tests it. Rarities by the engine's keys (COMMON, RARE, EPIC, LEGENDARY), amounts in
// the run's gold (its one currency since 12/12).
internal static class RunLabScreen
{
    internal static readonly string[] Rarities = { "COMMON", "RARE", "EPIC", "LEGENDARY" };

    private static bool IsSpanish(string locale) => locale != null && locale.StartsWith("es", StringComparison.Ordinal);

    // The rarity as a button names it: "Común", "Legendaria" / "Common", "Legendary".
    internal static string RarityName(string rarity, string locale)
    {
        if (PluginText.IsChinese(locale))
        {
            switch (rarity)
            {
                case "RARE": return PluginText.Get(locale, "run.lab.rarity.rare", "Rare");
                case "EPIC": return PluginText.Get(locale, "run.lab.rarity.epic", "Epic");
                case "LEGENDARY": return PluginText.Get(locale, "run.lab.rarity.legendary", "Legendary");
                default: return PluginText.Get(locale, "run.lab.rarity.common", "Common");
            }
        }
        bool es = IsSpanish(locale);
        switch (rarity)
        {
            case "RARE": return es ? "Rara" : "Rare";
            case "EPIC": return es ? "Épica" : "Epic";
            case "LEGENDARY": return es ? "Legendaria" : "Legendary";
            default: return es ? "Común" : "Common";
        }
    }

    // The rarity inside a sentence: "épica" / "epic".
    private static string RarityWord(string rarity, string locale) => RarityName(rarity, locale).ToLowerInvariant();

    // A rarity button: its name and price, or what is missing when the gold does not cover it.
    // "Épica · 20" / "Legendaria · faltan 15"; "Epic · 20" / "Legendary · 15 short".
    internal static string RarityLabel(string rarity, int price, int gold, string locale)
    {
        if (PluginText.IsChinese(locale))
        {
            string chineseName = RarityName(rarity, locale);
            return gold >= price
                ? PluginText.Get(locale, "run.lab.rarity-label", "{0} · {1}", chineseName, price)
                : PluginText.Get(locale, "run.lab.rarity-label.short", "{0} · {1} short", chineseName, price - gold);
        }
        bool es = IsSpanish(locale);
        string name = RarityName(rarity, locale);
        if (gold >= price) return name + " · " + price.ToString(CultureInfo.InvariantCulture);
        int missing = price - gold;
        return name + " · " + (es ? "faltan " + missing : missing + " short");
    }

    // A lab marker (tab): its name, what the visit has left, or why it is closed.
    // left: crafts or disenchants left this visit, -1 for no limit (Duplicate). blocked: RunEngine.LabBlocked ("done",
    // "minimum", "empty") or null.
    internal static string TabLabel(string tab, int left, string blocked, string locale)
    {
        if (PluginText.IsChinese(locale))
        {
            string chineseName = RunShopScreen.TabLabel(tab, locale);
            switch (blocked)
            {
                case "done": return PluginText.Get(locale, "run.lab.tab.done", "{0}: done", chineseName);
                case "minimum": return PluginText.Get(locale, "run.lab.tab.minimum", "{0}: deck at minimum", chineseName);
                case "empty": return PluginText.Get(locale, "run.lab.tab.empty", "{0}: no cards", chineseName);
            }
            return left > 0 ? PluginText.Get(locale, "run.lab.tab.count", "{0} ({1})", chineseName, left) : chineseName;
        }
        bool es = IsSpanish(locale);
        string name = RunShopScreen.TabLabel(tab, locale);
        switch (blocked)
        {
            case "done": return name + (es ? ": hecho" : ": done");
            case "minimum": return name + (es ? ": mazo mínimo" : ": deck at minimum");
            case "empty": return name + (es ? ": sin cartas" : ": no cards");
        }
        return left > 0 ? name + " (" + left + ")" : name;
    }

    // ---- remix 8.43: the 8.14 lab as the user approved it on 14/12 (MAQUETA-LAB-APROBADA: "Sí, así queda"). Tabs Craft,
    // Disenchant (1), Duplicate; a row of the four rarities, each a plain button with its gem and its name only (the prices are
    // the cards' own coin tags); the header "Lab — <what the tab asks>" (the user, 13/12: the white subtitle beside the title,
    // with a long dash, not a line of its own that the client's "Bosses Defeated" panel covered).

    // The long dash between the title and what the tab asks.
    internal const string Dash = " \u2014 ";

    // The tab's marker: its name, "(n)" for what a capped tab has left ("Disenchant (1)"; Craft and Duplicate have no cap),
    // "(0)" once done; a tab closed for another reason (deck at minimum, no cards) shows its name only, greyed by the screen.
    internal static string ClassicTabLabel(string tab, int left, string blocked, string locale)
    {
        string name = RunShopScreen.TabLabel(tab, locale);
        if (blocked == "done") return name + " (0)";
        if (blocked != null) return name;
        return left >= 0 ? name + " (" + left + ")" : name;
    }

    // What the tab asks, short: "Choose a rarity to craft" (the mock-up's line), "Choose a card to disenchant", "... to duplicate".
    internal static string Subtitle(string tab, string locale)
    {
        if (PluginText.IsChinese(locale))
        {
            switch (tab)
            {
                case "Disenchant": return PluginText.Get(locale, "run.lab.subtitle.disenchant", "Choose a card to disenchant");
                case "Duplicate": return PluginText.Get(locale, "run.lab.subtitle.duplicate", "Choose a card to duplicate");
                default: return PluginText.Get(locale, "run.lab.subtitle.craft", "Choose a rarity to craft");
            }
        }
        bool es = IsSpanish(locale);
        switch (tab)
        {
            case "Disenchant": return es ? "Elegí una carta para desencantar" : "Choose a card to disenchant";
            case "Duplicate": return es ? "Elegí una carta para duplicar" : "Choose a card to duplicate";
            default: return es ? "Elegí una rareza para fabricar" : "Choose a rarity to craft";
        }
    }

    // The play mat's header on the 8.14 lab: "Lab — Choose a rarity to craft".
    internal static string Header(string tab, string locale) => Title(locale) + Dash + Subtitle(tab, locale);

    // The play mat's header on the lab: the screen's title (remix 8.12; the gold is its counter, what the tab asks the hint).
    internal static string Title(string locale) => PluginText.Pick(locale, "run.lab.title", "Lab", "Laboratorio");

    // The hint line under the rows: what the tab asks. gold: the run's; rarity: the craft page's (null when unknown);
    // price: its craft price.
    internal static string Hint(string tab, int gold, string rarity, int price, string locale)
    {
        if (PluginText.IsChinese(locale))
        {
            switch (tab)
            {
                case "Disenchant": return PluginText.Get(locale, "run.lab.hint.disenchant", "Choose a card of your deck to disenchant: it pays gold.");
                case "Duplicate": return PluginText.Get(locale, "run.lab.hint.duplicate", "Choose a card to duplicate: the copy keeps its upgrades.");
            }
            if (rarity == null) return PluginText.Get(locale, "run.lab.hint.any", "Choose 1 of 3 cards.");
            string chineseCost = RunShopScreen.Gold(price, locale)
                + (gold < price ? PluginText.Get(locale, "run.lab.hint.short", " ({0} short)", price - gold) : "");
            return PluginText.Get(locale, "run.lab.hint.card", "Choose 1 {1} card: {0}.", chineseCost, RarityName(rarity, locale));
        }
        bool es = IsSpanish(locale);
        switch (tab)
        {
            case "Disenchant":
                return es ? "Elegí una carta de tu mazo para desencantar: te da oro." : "Choose a card of your deck to disenchant: it pays gold.";
            case "Duplicate":
                return es ? "Elegí una carta para duplicar: la copia lleva sus mejoras." : "Choose a card to duplicate: the copy keeps its upgrades.";
        }
        if (rarity == null) return es ? "Elegí 1 de 3 cartas." : "Choose 1 of 3 cards.";
        string cost = RunShopScreen.Gold(price, locale) + (gold < price ? (es ? " (faltan " + (price - gold) + ")" : " (" + (price - gold) + " short)") : "");
        return es ? "Elegí 1 carta " + RarityWord(rarity, locale) + ": " + cost + "."
            : "Choose 1 " + RarityWord(rarity, locale) + " card: " + cost + ".";
    }
}
