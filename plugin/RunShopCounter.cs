using System;

// remix 8.11: the run shop's "merchant's counter" (the approved design, remix-ui-design.md "1. Tienda: el mostrador del
// mercader"): its texts and its layout, client-free so native-bindings-logic tests them. NativeRunShopScreen draws it with
// the client's own pieces.
//
// remix 8.12: the layout moved to RunScreenLayout (shared by the shop, the lab and the events); this file keeps the texts.
internal static class RunShopCounter
{
    // The tabs' width as a multiple of the native Back's width: one width for every tab, so their edges line up.
    internal const float MarkerWidth = 1.35f;

    private static bool IsSpanish(string locale) => locale != null && locale.StartsWith("es", StringComparison.Ordinal);

    // ---- Texts (design: T1 title, T5 subtitle, T2 counter, T6 markers, T7 details).

    internal static string Title(string locale) => PluginText.Pick(locale, "run.shop.counter.title", "Run shop", "Tienda de la run");

    // The one line under the title: what the tab on screen asks.
    internal static string Subtitle(string tab, string locale, string affix = null, int affixPrice = 0)
    {
        if (PluginText.IsChinese(locale))
        {
            switch (tab)
            {
                case "Affixes":
                    return string.IsNullOrEmpty(affix)
                        ? PluginText.Get(locale, "run.shop.counter.subtitle.affixes", "Choose an affix, then the card that takes it (+1 copy).")
                        : PluginText.Get(locale, "run.shop.counter.subtitle.affix", "{0} affix for {1}: choose the card that takes it (+1 copy).", RunShopScreen.Gold(affixPrice, locale), affix);
                case "Remove": return PluginText.Get(locale, "run.shop.counter.subtitle.remove", "Choose a card to take out of your deck.");
                case "Relics": return PluginText.Get(locale, "run.shop.counter.subtitle.relics", "Choose a relic: it lasts the whole run.");
                case "Golden": return PluginText.Get(locale, "run.shop.counter.subtitle.golden", "Gild a card: its affixes go +, and it rolls up to 3.");
                case "Innate": return PluginText.Get(locale, "run.shop.counter.subtitle.innate", "Choose a card: it always starts in your opening hand.");
                case "Lighten": return PluginText.Get(locale, "run.shop.counter.subtitle.lighten", "Choose a card: all its copies cost (1) less for the whole run.");
                case "CampRemove": return PluginText.Get(locale, "run.shop.counter.subtitle.camp-remove", "One choice: take a card out of your deck.");
                case "CampPower": return PluginText.Get(locale, "run.shop.counter.subtitle.camp-power", "One choice: upgrade your hero power.");
                case "CampDiscount": return PluginText.Get(locale, "run.shop.counter.subtitle.camp-discount", "Your Hero Power costs (1) less for the rest of the run.");
                default: return PluginText.Get(locale, "run.shop.counter.subtitle.default", "Spend the run's gold. What is left stays for the next shop.");
            }
        }
        bool es = IsSpanish(locale);
        switch (tab)
        {
            case "Affixes":
                return string.IsNullOrEmpty(affix) ? (es ? "Elegí un afijo y después la carta que lo recibe (+1 copia)." : "Choose an affix, then the card that takes it (+1 copy).")
                    : es ? "Afijo " + affix + " por " + RunShopScreen.Gold(affixPrice, locale) + ": elegí la carta que lo recibe (+1 copia)."
                    : affix + " affix for " + RunShopScreen.Gold(affixPrice, locale) + ": choose the card that takes it (+1 copy).";
            case "Remove": return es ? "Elegí una carta para sacar de tu mazo." : "Choose a card to take out of your deck.";
            case "Relics": return es ? "Elegí una reliquia: dura toda la run." : "Choose a relic: it lasts the whole run.";
            // remix 8.19: the smithy's jobs (each once per visit) and the camp's one choice.
            case "Golden": return es ? "Dorá una carta: sus afijos pasan a +, y suma afijos hasta 3." : "Gild a card: its affixes go +, and it rolls up to 3.";
            case "Innate": return es ? "Elegí una carta: empieza siempre en tu mano inicial." : "Choose a card: it always starts in your opening hand.";
            case "Lighten": return es ? "Elegí una carta: todas sus copias cuestan (1) menos para toda la run." : "Choose a card: all its copies cost (1) less for the whole run.";
            case "CampRemove": return es ? "Una sola elección: sacá una carta de tu mazo." : "One choice: take a card out of your deck.";
            case "CampPower": return es ? "Una sola elección: mejorá tu poder de héroe." : "One choice: upgrade your hero power.";
            // remix 8.37: never below (1). 0.1.5: once a run.
            case "CampDiscount": return es ? "Una vez por run: tu poder de héroe cuesta (1) menos el resto de la run." : "Once per run: your Hero Power costs (1) less for the rest of the run.";
            default: return es ? "Gastá el oro de la run. Lo que sobra queda para la próxima tienda." : "Spend the run's gold. What is left stays for the next shop.";
        }
    }

    // remix 8.54 (the user: the hint under the tabs was tiny and lay over the client's "Bosses Defeated" plate): an 8.14 visit's header
    // line, the title and what the tab asks, as the lab's (RunLabScreen.Header): "Run shop — Choose a card to remove". A tab
    // that asks nothing shows the title alone. Short: the gold is on the same line.
    internal static string Header(string title, string tab, string locale)
    {
        string ask = Ask(tab, locale);
        return ask == null ? title : title + RunLabScreen.Dash + ask;
    }

    private static string Ask(string tab, string locale)
    {
        if (PluginText.IsChinese(locale))
        {
            switch (tab)
            {
                case "Affixes": return PluginText.Get(locale, "run.shop.counter.ask.affixes", "Choose an affix, then its card");
                case "Remove": return PluginText.Get(locale, "run.shop.counter.ask.remove", "Choose a card to remove");
                case "Relics": return PluginText.Get(locale, "run.shop.counter.ask.relics", "Choose a relic");
                case "Golden": return PluginText.Get(locale, "run.shop.counter.ask.golden", "Choose a card to gild");
                case "Innate": return PluginText.Get(locale, "run.shop.counter.ask.innate", "Choose a card: it starts in your hand");
                case "Lighten": return PluginText.Get(locale, "run.shop.counter.ask.lighten", "Choose a card: copies cost (1) less");
                case "CampRemove": return PluginText.Get(locale, "run.shop.counter.ask.camp-remove", "One choice: remove a card");
                case "CampPower": return PluginText.Get(locale, "run.shop.counter.ask.camp-power", "One choice: upgrade your power");
                case "CampDiscount": return PluginText.Get(locale, "run.shop.counter.ask.camp-discount", "Your Hero Power costs (1) less");
                case "MarketCurse": return PluginText.Get(locale, "run.shop.counter.ask.market-curse", "Pay in curses");
                case "MarketBlood": return PluginText.Get(locale, "run.shop.counter.ask.market-blood", "Pay in max Health");
                case "MarketPact": return PluginText.Get(locale, "run.shop.counter.ask.market-pact", "Pay in pacts");
                case "Library": return PluginText.Get(locale, "run.shop.counter.ask.library", "Cards of other classes");
                case "Gamble": return PluginText.Get(locale, "run.shop.counter.ask.gamble", "Bet gold: double, nothing or a card");
                case "Trade": return PluginText.Get(locale, "run.shop.counter.ask.trade", "Trade a card for a rarer one");
                case "Stranger": return PluginText.Get(locale, "run.shop.counter.ask.stranger", "Max Health for gold");
                case "Blessing": return PluginText.Get(locale, "run.shop.counter.ask.blessing", "Free: choose a blessing");
                case "Transfer": return PluginText.Get(locale, "run.shop.counter.ask.transfer", "Sacrifice a card: its affix moves");
                case "Purify": return PluginText.Get(locale, "run.shop.counter.ask.purify", "Choose a curse to remove");
                default: return null;
            }
        }
        bool es = IsSpanish(locale);
        switch (tab)
        {
            case "Affixes": return es ? "Elegí un afijo y su carta" : "Choose an affix, then its card";
            case "Remove": return es ? "Elegí una carta para sacar" : "Choose a card to remove";
            case "Relics": return es ? "Elegí una reliquia" : "Choose a relic";
            case "Golden": return es ? "Elegí una carta para dorar" : "Choose a card to gild";
            case "Innate": return es ? "Elegí una carta: empieza en tu mano" : "Choose a card: it starts in your hand";
            case "Lighten": return es ? "Elegí una carta: copias a (1) menos" : "Choose a card: copies cost (1) less";
            case "CampRemove": return es ? "Una elección: sacá una carta" : "One choice: remove a card";
            case "CampPower": return es ? "Una elección: mejorá tu poder" : "One choice: upgrade your power";
            case "CampDiscount": return es ? "Tu poder de héroe cuesta (1) menos" : "Your Hero Power costs (1) less";
            case "MarketCurse": return es ? "Pagás con maldiciones" : "Pay in curses";
            case "MarketBlood": return es ? "Pagás con vida máxima" : "Pay in max Health";
            case "MarketPact": return es ? "Pagás con pactos" : "Pay in pacts";
            case "Library": return es ? "Cartas de otras clases" : "Cards of other classes";
            case "Gamble": return es ? "Apostá oro: doble, nada o una carta" : "Bet gold: double, nothing or a card";
            case "Trade": return es ? "Cambiá una carta por una más rara" : "Trade a card for a rarer one";
            case "Stranger": return es ? "Vida máxima por oro" : "Max Health for gold";
            case "Blessing": return es ? "Gratis: elegí una bendición" : "Free: choose a blessing";
            case "Transfer": return es ? "Sacrificá una carta: pasa su afijo" : "Sacrifice a card: its affix moves";
            case "Purify": return es ? "Elegí una maldición para sacar" : "Choose a curse to remove";
            default: return null;
        }
    }

    // The counter at the top right: the run's gold.
    internal static string GoldCounter(int gold, string locale) => RunShopScreen.Gold(gold, locale);

    // A marker (a tab) with how many of its offers are left: "Cartas · 5".
    internal static string Marker(string tab, int left, string locale) => RunShopScreen.TabLabel(tab, locale) + " · " + Math.Max(0, left);

    // Reroll on the shop: free once per offer, then grey with "used".
    internal static string RerollLabel(bool used, string locale) => PluginText.IsChinese(locale)
        ? PluginText.Get(locale, used ? "run.shop.counter.reroll.used" : "run.shop.counter.reroll.free", used ? "Reroll · used" : "Reroll · free")
        : IsSpanish(locale) ? "Volver a tirar · " + (used ? "usado" : "gratis")
            : "Reroll · " + (used ? "used" : "free");

    // A price the run cannot pay: the price and what is missing ("45 de oro · faltan 8"); it shows in red.
    internal static string ShortPrice(int price, int balance, string locale, string currency = "gold") =>
        PluginText.IsChinese(locale)
            ? PluginText.Get(locale, "run.shop.counter.short-price", "{0} · {1} short", RunShopScreen.Amount(price, currency, locale), Math.Max(0, price - balance))
            : RunShopScreen.Amount(price, currency, locale) + (IsSpanish(locale) ? " · faltan " : " · short ") + Math.Max(0, price - balance);

    internal static bool CanPay(int price, int balance, bool earn) => earn || price <= balance;

    internal static string MerchantName(string locale) => PluginText.Pick(locale, "run.shop.counter.merchant", "The merchant", "El mercader");

    private static readonly string[] LinesEs = {
        "¡Todo fresco, recién llegado de las minas!", "Mirá, tocá, pero pagá antes de llevarte nada.",
        "Para un aventurero con oro, siempre hay algo.", "¿Otra vez por acá? Traje cosas nuevas.",
    };
    private static readonly string[] LinesEn = {
        "All of it fresh from the mines!", "Look all you like, but pay before you take.",
        "There's always something for an adventurer with gold.", "Back again? I've brought new wares.",
    };

    // The merchant's greeting when the shop opens: one line per visit, the same line for the same visit.
    internal static string MerchantLine(long seed, int visit, string locale)
    {
        long mix = seed * 31 + visit;
        int index = (int)(((mix % LinesEn.Length) + LinesEn.Length) % LinesEn.Length);
        return PluginText.Pick(locale, "run.shop.counter.line." + index, LinesEn[index], LinesEs[index]);
    }
}
