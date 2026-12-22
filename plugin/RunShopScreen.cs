using System;
using System.Globalization;

// remix 8.5: the run shop's texts on the Dungeon Run screen (NativeRunShop draws them). Client-free, so
// native-bindings-logic tests it. Tabs by name (RunShopTab), prices in the run's gold.
// remix 8.6: the lab's tabs (Craft, Disenchant, Duplicate) on the same screen, priced in the run's gold too (since 12/12:
// the run has no dust).
internal static class RunShopScreen
{
    internal static readonly string[] Tabs = { "Cards", "Affixes", "Remove", "Relics", "Craft", "Disenchant", "Duplicate" };

    private static bool IsSpanish(string locale) => locale != null && locale.StartsWith("es", StringComparison.Ordinal);

    internal static bool IsLab(string tab) => tab == "Craft" || tab == "Disenchant" || tab == "Duplicate";

    internal static string Gold(int amount, string locale) =>
        amount.ToString("N0", CultureInfo.InvariantCulture) + (IsSpanish(locale) ? " de oro" : " gold");

    // An amount in a run currency: gold, or remix 8.19's black market price (RunPlaceScreen.Amount: curses, max Health, pacts).
    internal static string Amount(int amount, string currency, string locale) =>
        RunPlaceScreen.Amount(amount, currency, locale) ?? Gold(amount, locale);

    // The button that switches between the shop's tabs and the lab's when a visit has both.
    internal static string GroupLabel(bool lab, string locale) => lab ? (IsSpanish(locale) ? "Laboratorio" : "Lab") : (IsSpanish(locale) ? "Tienda" : "Shop");

    internal static string TabLabel(string tab, string locale)
    {
        bool es = IsSpanish(locale);
        switch (tab)
        {
            case "Cards": return es ? "Cartas" : "Cards";
            case "Affixes": return es ? "Afijos" : "Affixes";
            case "Remove": return es ? "Quitar carta" : "Remove card";
            case "Relics": return es ? "Reliquias" : "Relics";
            case "Craft": return es ? "Fabricar" : "Craft";
            case "Disenchant": return es ? "Desencantar" : "Disenchant";
            case "Duplicate": return es ? "Duplicar" : "Duplicate";
            // remix 8.19: the smithy's jobs and the camp's choices.
            case "Golden": return es ? "Dorar" : "Gild";
            case "Innate": return es ? "Innata" : "Innate";
            case "Lighten": return es ? "Aligerar" : "Lighten";
            case "CampRemove": return es ? "Quitar carta" : "Remove card";
            case "CampPower": return es ? "Mejorar poder" : "Upgrade power";
            case "CampDiscount": return es ? "Abaratar poder" : "Cheaper power";
            // remix 8.19: a place's tab.
            default: return RunPlaceScreen.TabLabel(tab, locale) ?? tab;
        }
    }

    // remix 8.19: the smithy's and the camp's tabs (RunShopTab Golden..CampPower, and remix 8.37's CampDiscount).
    internal static bool IsPlaceTab(string tab) => tab == "Golden" || tab == "Innate" || tab == "Lighten" || tab == "CampRemove" || tab == "CampPower"
        || tab == "CampDiscount";

    // remix 8.19: the title of the smithy's or the camp's visit ("smithy", "camp": RunPlaces).
    internal static string PlaceTitle(string place, string locale)
    {
        bool es = IsSpanish(locale);
        // remix 8.19: the places' own (RunPlaceScreen).
        if (place != "camp" && place != "smithy") return RunPlaceScreen.Title(place, locale);
        return place == "camp" ? (es ? "Campamento" : "Camp") : es ? "Herrería" : "Smithy";
    }

    // remix 8.19: Skip on the smithy and the camp.
    internal static string PlaceLeaveLabel(string place, string locale)
    {
        bool es = IsSpanish(locale);
        if (place != "camp" && place != "smithy") return RunPlaceScreen.LeaveLabel(place, locale);
        return place == "camp" ? (es ? "Seguir camino" : "Move on") : es ? "Salir de la herrería" : "Leave the smithy";
    }

    // remix 8.19: the camp's choices cost nothing; their ribbon says so.
    internal static string FreeLabel(string locale) => IsSpanish(locale) ? "Gratis" : "Free";

    // Skip on the shop: leaving it goes on to the next fight. labOnly: a visit with the lab alone.
    internal static string LeaveLabel(string locale, bool labOnly = false) => labOnly
        ? (IsSpanish(locale) ? "Salir del laboratorio" : "Leave the lab")
        : IsSpanish(locale) ? "Salir de la tienda" : "Leave the shop";

    // The play mat's header while the shop is open: the gold first, then what the tab asks.
    // affix: the Affixes tab's affix on screen (its name), with its price.
    internal static string Header(string tab, int gold, string locale, string affix = null, int affixPrice = 0)
    {
        bool es = IsSpanish(locale);
        if (IsLab(tab))
        {
            string lab = (es ? "Laboratorio" : "Lab") + " · " + Gold(gold, locale) + " · ";
            switch (tab)
            {
                case "Disenchant": return lab + (es ? "Elegí una carta para DESENCANTAR (te da oro)" : "Choose a card to DISENCHANT (it pays gold)");
                case "Duplicate": return lab + (es ? "Elegí una carta para DUPLICAR con sus mejoras" : "Choose a card to DUPLICATE with its upgrades");
                default: return lab + (es ? "Elegí una carta para FABRICAR" : "Choose a card to CRAFT");
            }
        }
        string head = (es ? "Tienda" : "Shop") + " · " + Gold(gold, locale) + " · ";
        switch (tab)
        {
            case "Affixes":
                return head + (string.IsNullOrEmpty(affix) ? (es ? "Elegí un afijo" : "Choose an affix")
                    : (es ? "Afijo " + affix + " (" + affixPrice + "): elegí la carta, +1 copia" : affix + " affix (" + affixPrice + "): choose the card, +1 copy"));
            case "Remove": return head + (es ? "Elegí una carta para SACAR" : "Choose a card to REMOVE");
            case "Relics": return head + (es ? "Elegí una reliquia" : "Choose a relic");
            default: return head + (es ? "Elegí una carta para AGREGAR" : "Choose a card to ADD");
        }
    }

    // The price under each option, on its ribbon; earn: what the option pays the run (a disenchant), "+3 de oro".
    internal static string Price(int price, string locale, string currency = "gold", bool earn = false) =>
        (earn ? "+" : "") + Amount(price, currency, locale);

    internal static string ConfirmHeader(string locale, bool lab = false) => lab
        ? (IsSpanish(locale) ? "Laboratorio de la run" : "Run lab")
        : IsSpanish(locale) ? "Tienda de la run" : "Run shop";

    // "Comprar Lifesteal para Wisp por 7 de oro?" style question; what: the card's or relic's name; affix: the affix's name
    // (Affixes tab), else null.
    // currency: what the smithy's job is paid in (its tabs only; gold).
    internal static string ConfirmText(string tab, string what, string affix, int price, int gold, string locale, string currency = "gold")
    {
        bool es = IsSpanish(locale);
        if (IsPlaceTab(tab))
        {
            string paid = Amount(price, currency, locale), rest = Amount(gold - price, currency, locale);
            switch (tab)
            {
                case "Golden":
                    return es ? "¿Dorar " + what + " por " + paid + "? Sus afijos pasan a su versión +.\nTe quedan " + rest + "."
                        : "Make " + what + " golden for " + paid + "? Its affixes become their + version.\n" + rest + " left.";
                case "Innate":
                    return es ? "¿Hacer innata " + what + " por " + paid + "? Empieza en tu mano inicial.\nTe quedan " + rest + "."
                        : "Make " + what + " innate for " + paid + "? It starts in your opening hand.\n" + rest + " left.";
                case "Lighten":
                    return es ? "¿Aligerar " + what + " por " + paid + "? Todas sus copias cuestan (1) menos.\nTe quedan " + rest + "."
                        : "Lighten " + what + " for " + paid + "? All its copies cost (1) less.\n" + rest + " left.";
                case "CampRemove":
                    return es ? "¿Sacar " + what + " de tu mazo? Es tu única elección del campamento."
                        : "Remove " + what + " from your deck? It is your one choice at the camp.";
                // remix 8.56: the smithy's costs gold; the camp's (a save from before) is free.
                case "CampDiscount" when price > 0:
                    return es ? "¿Que tu poder de héroe cueste (1) menos el resto de la run por " + paid + "?\nTe quedan " + rest + "."
                        : "Make your Hero Power cost (1) less for the rest of the run for " + paid + "?\n" + rest + " left.";
                case "CampDiscount":
                    return es ? "¿Que tu poder de héroe cueste (1) menos el resto de la run? Es tu única elección del campamento."
                        : "Make your Hero Power cost (1) less for the rest of the run? It is your one choice at the camp.";
                default:
                    return es ? "¿Mejorar tu poder de héroe a " + what + "? Es tu única elección del campamento."
                        : "Upgrade your hero power to " + what + "? It is your one choice at the camp.";
            }
        }
        if (IsLab(tab))
        {
            string paid = Gold(price, locale);
            switch (tab)
            {
                case "Disenchant":
                    return es ? "¿Desencantar " + what + "? Sale de tu mazo y te da " + paid + ".\nVas a tener " + Gold(gold + price, locale) + "."
                        : "Disenchant " + what + "? It leaves your deck and pays " + paid + ".\nYou will have " + Gold(gold + price, locale) + ".";
                case "Duplicate":
                    return es ? "¿Duplicar " + what + " con sus mejoras por " + paid + "?\nTe quedan " + Gold(gold - price, locale) + "."
                        : "Duplicate " + what + " with its upgrades for " + paid + "?\n" + Gold(gold - price, locale) + " left.";
                default:
                    return es ? "¿Fabricar " + what + " por " + paid + "?\nTe quedan " + Gold(gold - price, locale) + "."
                        : "Craft " + what + " for " + paid + "?\n" + Gold(gold - price, locale) + " left.";
            }
        }
        string cost = Gold(price, locale), left = Gold(gold - price, locale);
        switch (tab)
        {
            case "Affixes":
                return es ? "¿Darle " + affix + " a " + what + " (+1 copia) por " + cost + "?\nTe quedan " + left + "."
                    : "Give " + affix + " to " + what + " (+1 copy) for " + cost + "?\n" + left + " left.";
            case "Remove":
                return es ? "¿Sacar " + what + " de tu mazo por " + cost + "?\nTe quedan " + left + "."
                    : "Remove " + what + " from your deck for " + cost + "?\n" + left + " left.";
            default:
                return es ? "¿Comprar " + what + " por " + cost + "?\nTe quedan " + left + "."
                    : "Buy " + what + " for " + cost + "?\n" + left + " left.";
        }
    }

    internal static string ShortText(int price, int gold, string locale) => IsSpanish(locale)
        ? "Cuesta " + Gold(price, locale) + " y tenés " + Gold(gold, locale) + ". Ganás oro con cada pelea."
        : "It costs " + Gold(price, locale) + " and you have " + Gold(gold, locale) + ". Every won fight pays gold.";

    // The other button, where it is not the client's Cancel (null): the Remove tab's No (remix 8.54).
    internal static string CancelLabel(string locale, string tab) => tab == "Remove" ? "No" : null;

    // The confirm button: "Comprar", or the lab's verb on its tabs.
    internal static string BuyLabel(string locale, string tab = null)
    {
        bool es = IsSpanish(locale);
        switch (tab)
        {
            case "Craft": return es ? "Fabricar" : "Craft";
            case "Disenchant": return es ? "Desencantar" : "Disenchant";
            case "Duplicate": return es ? "Duplicar" : "Duplicate";
            case "Golden": return es ? "Dorar" : "Gild";
            case "Innate": return es ? "Forjar" : "Forge";
            case "Lighten": return es ? "Aligerar" : "Lighten";
            case "CampRemove": return es ? "Sacar" : "Remove";
            // remix 8.54 (the user): the popup asks ("Remove X from your deck for 6 gold?") and its buttons answer; 8.47 said Remove, Buy before.
            case "Remove": return es ? "Sí" : "Yes";
            case "CampPower": return es ? "Mejorar" : "Upgrade";
            case "CampDiscount": return es ? "Abaratar" : "Discount";
            default: return es ? "Comprar" : "Buy";
        }
    }
}
