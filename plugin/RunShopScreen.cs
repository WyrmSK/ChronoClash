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

    internal static string Gold(int amount, string locale) => PluginText.IsChinese(locale)
        ? PluginText.Get(locale, "run.shop.gold", "{0} gold", amount.ToString("N0", CultureInfo.InvariantCulture))
        : amount.ToString("N0", CultureInfo.InvariantCulture) + (IsSpanish(locale) ? " de oro" : " gold");

    // An amount in a run currency: gold, or remix 8.19's black market price (RunPlaceScreen.Amount: curses, max Health, pacts).
    internal static string Amount(int amount, string currency, string locale) =>
        RunPlaceScreen.Amount(amount, currency, locale) ?? Gold(amount, locale);

    // The button that switches between the shop's tabs and the lab's when a visit has both.
    internal static string GroupLabel(bool lab, string locale) => lab
        ? PluginText.Pick(locale, "run.shop.group.lab", "Lab", "Laboratorio")
        : PluginText.Pick(locale, "run.shop.group.shop", "Shop", "Tienda");

    internal static string TabLabel(string tab, string locale)
    {
        if (PluginText.IsChinese(locale))
        {
            switch (tab)
            {
                case "Cards": return PluginText.Get(locale, "run.shop.tab.cards", "Cards");
                case "Affixes": return PluginText.Get(locale, "run.shop.tab.affixes", "Affixes");
                case "Remove": case "CampRemove": return PluginText.Get(locale, "run.shop.tab.remove", "Remove card");
                case "Relics": return PluginText.Get(locale, "run.shop.tab.relics", "Relics");
                case "Craft": return PluginText.Get(locale, "run.shop.tab.craft", "Craft");
                case "Disenchant": return PluginText.Get(locale, "run.shop.tab.disenchant", "Disenchant");
                case "Duplicate": return PluginText.Get(locale, "run.shop.tab.duplicate", "Duplicate");
                case "Golden": return PluginText.Get(locale, "run.shop.tab.golden", "Gild");
                case "Innate": return PluginText.Get(locale, "run.shop.tab.innate", "Innate");
                case "Lighten": return PluginText.Get(locale, "run.shop.tab.lighten", "Lighten");
                case "CampPower": return PluginText.Get(locale, "run.shop.tab.camp-power", "Upgrade power");
                case "CampDiscount": return PluginText.Get(locale, "run.shop.tab.camp-discount", "Cheaper power");
                default: return RunPlaceScreen.TabLabel(tab, locale) ?? tab;
            }
        }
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
        if (PluginText.IsChinese(locale) && place != "camp" && place != "smithy") return RunPlaceScreen.Title(place, locale);
        bool es = IsSpanish(locale);
        // remix 8.19: the places' own (RunPlaceScreen).
        if (place != "camp" && place != "smithy") return RunPlaceScreen.Title(place, locale);
        if (PluginText.IsChinese(locale)) return place == "camp" ? PluginText.Get(locale, "run.shop.place.camp", "Camp")
            : PluginText.Get(locale, "run.shop.place.smithy", "Smithy");
        return place == "camp" ? (es ? "Campamento" : "Camp") : es ? "Herrería" : "Smithy";
    }

    // remix 8.19: Skip on the smithy and the camp.
    internal static string PlaceLeaveLabel(string place, string locale)
    {
        if (PluginText.IsChinese(locale) && place != "camp" && place != "smithy") return RunPlaceScreen.LeaveLabel(place, locale);
        bool es = IsSpanish(locale);
        if (place != "camp" && place != "smithy") return RunPlaceScreen.LeaveLabel(place, locale);
        if (PluginText.IsChinese(locale)) return place == "camp" ? PluginText.Get(locale, "run.shop.leave.camp", "Move on")
            : PluginText.Get(locale, "run.shop.leave.smithy", "Leave the smithy");
        return place == "camp" ? (es ? "Seguir camino" : "Move on") : es ? "Salir de la herrería" : "Leave the smithy";
    }

    // remix 8.19: the camp's choices cost nothing; their ribbon says so.
    internal static string FreeLabel(string locale) => PluginText.Pick(locale, "run.shop.free", "Free", "Gratis");

    // Skip on the shop: leaving it goes on to the next fight. labOnly: a visit with the lab alone.
    internal static string LeaveLabel(string locale, bool labOnly = false) => labOnly
        ? PluginText.Pick(locale, "run.shop.leave.lab", "Leave the lab", "Salir del laboratorio")
        : PluginText.Pick(locale, "run.shop.leave.shop", "Leave the shop", "Salir de la tienda");

    // The play mat's header while the shop is open: the gold first, then what the tab asks.
    // affix: the Affixes tab's affix on screen (its name), with its price.
    internal static string Header(string tab, int gold, string locale, string affix = null, int affixPrice = 0)
    {
        if (PluginText.IsChinese(locale))
        {
            string amount = Gold(gold, locale);
            if (IsLab(tab))
            {
                switch (tab)
                {
                    case "Disenchant": return PluginText.Get(locale, "run.shop.header.lab.disenchant", "Lab · {0} · Choose a card to DISENCHANT (it pays gold)", amount);
                    case "Duplicate": return PluginText.Get(locale, "run.shop.header.lab.duplicate", "Lab · {0} · Choose a card to DUPLICATE with its upgrades", amount);
                    default: return PluginText.Get(locale, "run.shop.header.lab.craft", "Lab · {0} · Choose a card to CRAFT", amount);
                }
            }
            switch (tab)
            {
                case "Affixes":
                    return string.IsNullOrEmpty(affix)
                        ? PluginText.Get(locale, "run.shop.header.store.affixes", "Shop · {0} · Choose an affix", amount)
                        : PluginText.Get(locale, "run.shop.header.store.affix", "Shop · {0} · {1} affix ({2}): choose the card, +1 copy", amount, affix, affixPrice);
                case "Remove": return PluginText.Get(locale, "run.shop.header.store.remove", "Shop · {0} · Choose a card to REMOVE", amount);
                case "Relics": return PluginText.Get(locale, "run.shop.header.store.relics", "Shop · {0} · Choose a relic", amount);
                default: return PluginText.Get(locale, "run.shop.header.store.add", "Shop · {0} · Choose a card to ADD", amount);
            }
        }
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
        ? PluginText.Pick(locale, "run.shop.confirm.header.lab", "Run lab", "Laboratorio de la run")
        : PluginText.Pick(locale, "run.shop.confirm.header", "Run shop", "Tienda de la run");

    // "Comprar Lifesteal para Wisp por 7 de oro?" style question; what: the card's or relic's name; affix: the affix's name
    // (Affixes tab), else null.
    // currency: what the smithy's job is paid in (its tabs only; gold).
    internal static string ConfirmText(string tab, string what, string affix, int price, int gold, string locale, string currency = "gold")
    {
        if (PluginText.IsChinese(locale))
        {
            string chinesePaid = Amount(price, currency, locale), chineseLeft = Amount(Math.Max(0, gold - price), currency, locale);
            if (IsPlaceTab(tab))
            {
                switch (tab)
                {
                    case "Golden": return PluginText.Get(locale, "run.shop.confirm.golden", "Make {0} golden for {1}? Its affixes become their + version.\n{2} left.", what, chinesePaid, chineseLeft);
                    case "Innate": return PluginText.Get(locale, "run.shop.confirm.innate", "Make {0} innate for {1}? It starts in your opening hand.\n{2} left.", what, chinesePaid, chineseLeft);
                    case "Lighten": return PluginText.Get(locale, "run.shop.confirm.lighten", "Lighten {0} for {1}? All its copies cost (1) less.\n{2} left.", what, chinesePaid, chineseLeft);
                    case "CampRemove": return PluginText.Get(locale, "run.shop.confirm.camp-remove", "Remove {0} from your deck? It is your one choice at the camp.", what);
                    case "CampDiscount" when price > 0: return PluginText.Get(locale, "run.shop.confirm.camp-discount.paid", "Make your Hero Power cost (1) less for the rest of the run for {0}?\n{1} left.", chinesePaid, chineseLeft);
                    case "CampDiscount": return PluginText.Get(locale, "run.shop.confirm.camp-discount.free", "Make your Hero Power cost (1) less for the rest of the run? It is your one choice at the camp.");
                    default: return PluginText.Get(locale, "run.shop.confirm.camp-power", "Upgrade your hero power to {0}? It is your one choice at the camp.", what);
                }
            }
            if (IsLab(tab))
            {
                switch (tab)
                {
                    case "Disenchant": return PluginText.Get(locale, "run.shop.confirm.disenchant", "Disenchant {0}? It leaves your deck and pays {1}.\nYou will have {2}.", what, chinesePaid, Gold(gold + price, locale));
                    case "Duplicate": return PluginText.Get(locale, "run.shop.confirm.duplicate", "Duplicate {0} with its upgrades for {1}?\n{2} left.", what, chinesePaid, chineseLeft);
                    default: return PluginText.Get(locale, "run.shop.confirm.craft", "Craft {0} for {1}?\n{2} left.", what, chinesePaid, chineseLeft);
                }
            }
            switch (tab)
            {
                case "Affixes": return PluginText.Get(locale, "run.shop.confirm.affix", "Give {0} to {1} (+1 copy) for {2}?\n{3} left.", affix, what, chinesePaid, chineseLeft);
                case "Remove": return PluginText.Get(locale, "run.shop.confirm.remove", "Remove {0} from your deck for {1}?\n{2} left.", what, chinesePaid, chineseLeft);
                default: return PluginText.Get(locale, "run.shop.confirm.buy", "Buy {0} for {1}?\n{2} left.", what, chinesePaid, chineseLeft);
            }
        }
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

    internal static string ShortText(int price, int gold, string locale) => PluginText.IsChinese(locale)
        ? PluginText.Get(locale, "run.shop.short", "It costs {0} and you have {1}. Every won fight pays gold.", Gold(price, locale), Gold(gold, locale))
        : IsSpanish(locale) ? "Cuesta " + Gold(price, locale) + " y tenés " + Gold(gold, locale) + ". Ganás oro con cada pelea."
            : "It costs " + Gold(price, locale) + " and you have " + Gold(gold, locale) + ". Every won fight pays gold.";

    // The other button, where it is not the client's Cancel (null): the Remove tab's No (remix 8.54).
    internal static string CancelLabel(string locale, string tab) => tab == "Remove"
        ? PluginText.Get(locale, "run.shop.cancel.remove", "No") : null;

    // The confirm button: "Comprar", or the lab's verb on its tabs.
    internal static string BuyLabel(string locale, string tab = null)
    {
        if (PluginText.IsChinese(locale))
        {
            switch (tab)
            {
                case "Craft": return PluginText.Get(locale, "run.shop.buy.craft", "Craft");
                case "Disenchant": return PluginText.Get(locale, "run.shop.buy.disenchant", "Disenchant");
                case "Duplicate": return PluginText.Get(locale, "run.shop.buy.duplicate", "Duplicate");
                case "Golden": return PluginText.Get(locale, "run.shop.buy.golden", "Gild");
                case "Innate": return PluginText.Get(locale, "run.shop.buy.innate", "Forge");
                case "Lighten": return PluginText.Get(locale, "run.shop.buy.lighten", "Lighten");
                case "CampRemove": return PluginText.Get(locale, "run.shop.buy.camp-remove", "Remove");
                case "Remove": return PluginText.Get(locale, "run.shop.buy.remove", "Yes");
                case "CampPower": return PluginText.Get(locale, "run.shop.buy.camp-power", "Upgrade");
                case "CampDiscount": return PluginText.Get(locale, "run.shop.buy.camp-discount", "Discount");
                default: return PluginText.Get(locale, "run.shop.buy.default", "Buy");
            }
        }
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
