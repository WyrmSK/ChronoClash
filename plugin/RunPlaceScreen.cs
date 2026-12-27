using System;
using System.Globalization;

// remix 8.19: the map's places (RunPlaces.cs) on the 8.14 visit screens: their titles, tabs, hints, prices and the client's popups'
// texts, in Spanish or English. Client-free, so native-bindings-logic tests it. Places, tabs, choices and currencies by name
// (RunPlaceIds, RunShopTab, RunPlaceChoices, RunPlaceCurrency, RunBlessings).
internal static class RunPlaceScreen
{
    private static bool IsSpanish(string locale) => locale != null && locale.StartsWith("es", StringComparison.Ordinal);

    private static string N(int amount) => amount.ToString("N0", CultureInfo.InvariantCulture);

    internal static string Title(string place, string locale)
    {
        if (PluginText.IsChinese(locale))
        {
            switch (place)
            {
                case "market": return PluginText.Get(locale, "run.place.title.market", "Black market");
                case "library": return PluginText.Get(locale, "run.place.title.library", "Forbidden library");
                case "tavern": return PluginText.Get(locale, "run.place.title.tavern", "Tavern");
                default: return PluginText.Get(locale, "run.place.title.sanctuary", "Sanctuary");
            }
        }
        bool es = IsSpanish(locale);
        switch (place)
        {
            case "market": return es ? "Mercado negro" : "Black market";
            case "library": return es ? "Biblioteca prohibida" : "Forbidden library";
            case "tavern": return es ? "Taberna" : "Tavern";
            default: return es ? "Santuario" : "Sanctuary";
        }
    }

    internal static string LeaveLabel(string place, string locale)
    {
        if (PluginText.IsChinese(locale))
        {
            switch (place)
            {
                case "market": return PluginText.Get(locale, "run.place.leave.market", "Leave the market");
                case "library": return PluginText.Get(locale, "run.place.leave.library", "Leave the library");
                case "tavern": return PluginText.Get(locale, "run.place.leave.tavern", "Leave the tavern");
                default: return PluginText.Get(locale, "run.place.leave.sanctuary", "Leave the sanctuary");
            }
        }
        bool es = IsSpanish(locale);
        switch (place)
        {
            case "market": return es ? "Salir del mercado" : "Leave the market";
            case "library": return es ? "Salir de la biblioteca" : "Leave the library";
            case "tavern": return es ? "Salir de la taberna" : "Leave the tavern";
            default: return es ? "Salir del santuario" : "Leave the sanctuary";
        }
    }

    // A place's tab; null for any other tab.
    internal static string TabLabel(string tab, string locale)
    {
        if (PluginText.IsChinese(locale))
        {
            switch (tab)
            {
                case "MarketCurse": return PluginText.Get(locale, "run.place.tab.market-curse", "Curses");
                case "MarketBlood": return PluginText.Get(locale, "run.place.tab.market-blood", "Blood");
                case "MarketPact": return PluginText.Get(locale, "run.place.tab.market-pact", "Pacts");
                case "Library": return PluginText.Get(locale, "run.place.tab.library", "Shelves");
                case "Gamble": return PluginText.Get(locale, "run.place.tab.gamble", "Bets");
                case "Trade": return PluginText.Get(locale, "run.place.tab.trade", "Trades");
                case "Stranger": return PluginText.Get(locale, "run.place.tab.stranger", "Stranger");
                case "Blessing": return PluginText.Get(locale, "run.place.tab.blessing", "Blessing");
                case "Transfer": return PluginText.Get(locale, "run.place.tab.transfer", "Transfer");
                case "Purify": return PluginText.Get(locale, "run.place.tab.purify", "Purify");
                default: return null;
            }
        }
        bool es = IsSpanish(locale);
        switch (tab)
        {
            case "MarketCurse": return es ? "Maldiciones" : "Curses";
            case "MarketBlood": return es ? "Sangre" : "Blood";
            case "MarketPact": return es ? "Pactos" : "Pacts";
            case "Library": return es ? "Estantes" : "Shelves";
            case "Gamble": return es ? "Apuestas" : "Bets";
            case "Trade": return es ? "Trueques" : "Trades";
            case "Stranger": return es ? "Forastero" : "Stranger";
            case "Blessing": return es ? "Bendición" : "Blessing";
            case "Transfer": return es ? "Traspaso" : "Transfer";
            case "Purify": return es ? "Purificar" : "Purify";
            default: return null;
        }
    }

    internal static bool IsDark(string currency) => currency == "curse" || currency == "health" || currency == "pact";

    // A black market price: "1 maldición", "6 de vida máx.", "1 pacto". Null for the wallet's currencies.
    internal static string Amount(int amount, string currency, string locale)
    {
        if (PluginText.IsChinese(locale))
        {
            switch (currency)
            {
                case "curse": return PluginText.Get(locale, "run.place.amount.curse", "{0} curses", N(amount));
                case "health": return PluginText.Get(locale, "run.place.amount.health", "{0} max Health", N(amount));
                case "pact": return PluginText.Get(locale, "run.place.amount.pact", "{0} pacts", N(amount));
                default: return null;
            }
        }
        bool es = IsSpanish(locale);
        switch (currency)
        {
            case "curse": return N(amount) + (es ? (amount == 1 ? " maldición" : " maldiciones") : (amount == 1 ? " curse" : " curses"));
            case "health": return N(amount) + (es ? " de vida máx." : " max Health");
            case "pact": return N(amount) + (es ? (amount == 1 ? " pacto" : " pactos") : (amount == 1 ? " pact" : " pacts"));
            default: return null;
        }
    }

    // The plate beside the gold on a black market tab: what is left to pay with.
    internal static string Counter(string currency, int balance, string locale)
    {
        if (PluginText.IsChinese(locale))
        {
            switch (currency)
            {
                case "curse": return PluginText.Get(locale, "run.place.counter.curse", "Room for {0}", Amount(balance, currency, locale));
                case "health": return PluginText.Get(locale, "run.place.counter.health", "You can give {0}", Amount(balance, currency, locale));
                default: return PluginText.Get(locale, "run.place.counter.default", "{0} left", Amount(balance, currency, locale));
            }
        }
        bool es = IsSpanish(locale);
        switch (currency)
        {
            case "curse": return es ? "Lugar para " + Amount(balance, currency, locale) : "Room for " + Amount(balance, currency, locale);
            case "health": return es ? "Podés dar " + Amount(balance, currency, locale) : "You can give " + Amount(balance, currency, locale);
            default: return es ? "Te quedan " + Amount(balance, currency, locale) : Amount(balance, currency, locale) + " left";
        }
    }

    // The one line under the cards: what the tab on screen asks. fights: the sanctuary's blessing's length.
    internal static string Subtitle(string tab, string locale, int fights = 3)
    {
        if (PluginText.IsChinese(locale))
        {
            switch (tab)
            {
                case "MarketCurse": return PluginText.Get(locale, "run.place.subtitle.market-curse", "Pay in curses: cards that join your deck and hurt you from your hand.");
                case "MarketBlood": return PluginText.Get(locale, "run.place.subtitle.market-blood", "Pay in max Health, for the rest of the run.");
                case "MarketPact": return PluginText.Get(locale, "run.place.subtitle.market-pact", "Pay in pacts: every boss starts with 1 more mana crystal.");
                case "Library": return PluginText.Get(locale, "run.place.subtitle.library", "Cards of other classes, common to legendary, for gold.");
                case "Gamble": return PluginText.Get(locale, "run.place.subtitle.gamble", "Bet gold: double, nothing or a rare or better card for your deck.");
                case "Trade": return PluginText.Get(locale, "run.place.subtitle.trade", "Trade a deck card for one of its cost and a higher rarity.");
                case "Stranger": return PluginText.Get(locale, "run.place.subtitle.stranger", "A stranger offers max Health for gold.");
                case "Blessing": return PluginText.Get(locale, "run.place.subtitle.blessing", "Free: choose one for your next {0} won fights.", fights);
                case "Transfer": return PluginText.Get(locale, "run.place.subtitle.transfer", "Sacrifice a card: its affix moves to the card shown.");
                case "Purify": return PluginText.Get(locale, "run.place.subtitle.purify", "Choose a curse to take out of your deck.");
                default: return "";
            }
        }
        bool es = IsSpanish(locale);
        switch (tab)
        {
            case "MarketCurse": return es ? "Pagás con maldiciones: cartas que entran a tu mazo y te dañan desde la mano." : "Pay in curses: cards that join your deck and hurt you from your hand.";
            case "MarketBlood": return es ? "Pagás con vida máxima, para toda la run." : "Pay in max Health, for the rest of the run.";
            case "MarketPact": return es ? "Pagás con pactos: cada jefe empieza con 1 cristal de maná más." : "Pay in pacts: every boss starts with 1 more mana crystal.";
            case "Library": return es ? "Cartas de otras clases, de común a legendaria, por oro." : "Cards of other classes, common to legendary, for gold.";
            case "Gamble": return es ? "Apostá oro: doble, nada o una carta rara o mejor para tu mazo." : "Bet gold: double, nothing or a rare or better card for your deck.";
            case "Trade": return es ? "Cambiá una carta de tu mazo por una del mismo coste y más rara." : "Trade a deck card for one of its cost and a higher rarity.";
            case "Stranger": return es ? "Un forastero ofrece vida máxima por oro." : "A stranger offers max Health for gold.";
            case "Blessing": return es ? "Gratis: elegí una para tus próximas " + fights + " peleas ganadas." : "Free: choose one for your next " + fights + " won fights.";
            case "Transfer": return es ? "Sacrificá una carta: su afijo pasa a la carta que ves." : "Sacrifice a card: its affix moves to the card shown.";
            case "Purify": return es ? "Elegí una maldición para sacar de tu mazo." : "Choose a curse to take out of your deck.";
            default: return "";
        }
    }

    internal static string BlessingLabel(string blessing, int health, string locale)
    {
        if (PluginText.IsChinese(locale))
        {
            switch (blessing)
            {
                case "health": return PluginText.Get(locale, "run.place.blessing.health", "+{0} Health at the start of each fight", health);
                case "mana": return PluginText.Get(locale, "run.place.blessing.mana", "The Coin in your opening hand (1 extra mana)");
                default: return PluginText.Get(locale, "run.place.blessing.divine-shield", "Divine Shield on your first minion");
            }
        }
        bool es = IsSpanish(locale);
        switch (blessing)
        {
            case "health": return es ? "+" + health + " de vida al empezar cada pelea" : "+" + health + " Health at the start of each fight";
            case "mana": return es ? "La Moneda en tu mano inicial (1 maná extra)" : "The Coin in your opening hand (1 extra mana)";
            default: return es ? "Escudo divino para tu primer esbirro" : "Divine Shield on your first minion";
        }
    }

    // What paying costs the run, after the question (a black market price says what it does; gold, what is left).
    private static string Consequence(int price, string currency, int balance, string locale)
    {
        if (PluginText.IsChinese(locale))
        {
            switch (currency)
            {
                case "curse": return PluginText.Get(locale, "run.place.consequence.curse", "{0} join your deck.", Amount(price, currency, locale));
                case "health": return PluginText.Get(locale, "run.place.consequence.health", "Your max Health drops by {0} for the run.", N(price));
                case "pact": return PluginText.Get(locale, "run.place.consequence.pact", "Every boss starts with {0} more mana.", N(price));
                default: return PluginText.Get(locale, "run.place.consequence.default", "{0} left.", RunShopScreen.Gold(balance - price, locale));
            }
        }
        bool es = IsSpanish(locale);
        switch (currency)
        {
            case "curse": return es ? (price == 1 ? "Entra " : "Entran ") + Amount(price, currency, locale) + " a tu mazo." : Amount(price, currency, locale) + (price == 1 ? " joins your deck." : " join your deck.");
            case "health": return es ? "Tu vida máxima baja " + N(price) + " para toda la run." : "Your max Health drops by " + N(price) + " for the run.";
            case "pact": return es ? "Cada jefe empieza con " + N(price) + " de maná más." : "Every boss starts with " + N(price) + " more mana.";
            default: return es ? "Te quedan " + RunShopScreen.Gold(balance - price, locale) + "." : RunShopScreen.Gold(balance - price, locale) + " left.";
        }
    }

    private static string Cost(int price, string currency, string locale) => Amount(price, currency, locale) ?? RunShopScreen.Gold(price, locale);

    // The popup's question for a place's option. what: the card shown; affix: the affix it gives; other: the trade's or the
    // transfer's other card; amount: max Health; blessing: the blessing's label; fights: how long it lasts.
    internal static string ConfirmText(string choice, string what, string affix, string other, int price, string currency, int balance, int amount,
        string blessing, int fights, string locale)
    {
        if (PluginText.IsChinese(locale))
        {
            string chineseCost = Cost(price, currency, locale), chineseThen = "\n" + Consequence(price, currency, balance, locale);
            switch (choice)
            {
                case "affix": return PluginText.Get(locale, "run.place.confirm.affix", "Give {0} to {1} for {2}?", affix, what, chineseCost) + chineseThen;
                case "health": return PluginText.Get(locale, "run.place.confirm.health", "+{0} max Health for {1}?", amount, chineseCost) + chineseThen;
                case "gamble": return PluginText.Get(locale, "run.place.confirm.gamble", "Bet {0}?", chineseCost) + chineseThen;
                case "trade": return PluginText.Get(locale, "run.place.confirm.trade", "Trade {0} for {1} for {2}?", other, what, chineseCost) + chineseThen;
                case "blessing": return PluginText.Get(locale, "run.place.confirm.blessing", "Take the blessing: {0}, for {1} won fights?", blessing, fights) + chineseThen;
                case "transfer": return PluginText.Get(locale, "run.place.confirm.transfer", "Sacrifice {0} and move {1} to {2} for {3}?", other, affix, what, chineseCost) + chineseThen;
                case "purify": return PluginText.Get(locale, "run.place.confirm.purify", "Purify {0} for {1}?", what, chineseCost) + chineseThen;
                default: return PluginText.Get(locale, "run.place.confirm.take", "Take {0} for {1}?", what, chineseCost) + chineseThen;
            }
        }
        bool es = IsSpanish(locale);
        string cost = Cost(price, currency, locale), then = "\n" + Consequence(price, currency, balance, locale);
        switch (choice)
        {
            case "affix": return (es ? "¿Darle " + affix + " a " + what + " por " + cost + "?" : "Give " + affix + " to " + what + " for " + cost + "?") + then;
            case "health": return (es ? "¿+" + amount + " de vida máx. por " + cost + "?" : "+" + amount + " max Health for " + cost + "?") + then;
            case "gamble": return (es ? "¿Apostar " + cost + "?" : "Bet " + cost + "?") + then;
            case "trade": return (es ? "¿Cambiar " + other + " por " + what + " por " + cost + "?" : "Trade " + other + " for " + what + " for " + cost + "?") + then;
            case "blessing": return es ? "¿Tomar la bendición: " + blessing + ", por " + fights + " peleas ganadas?" : "Take the blessing: " + blessing + ", for " + fights + " won fights?";
            case "transfer":
                return (es ? "¿Sacrificar " + other + " y pasar " + affix + " a " + what + " por " + cost + "?" : "Sacrifice " + other + " and move " + affix + " to " + what + " for " + cost + "?") + then;
            case "purify": return (es ? "¿Purificar " + what + " por " + cost + "?" : "Purify " + what + " for " + cost + "?") + then;
            default: return (es ? "¿Llevarte " + what + " por " + cost + "?" : "Take " + what + " for " + cost + "?") + then;
        }
    }

    // The popup when the price cannot be paid.
    internal static string ShortText(int price, int balance, string currency, string locale)
    {
        if (PluginText.IsChinese(locale))
        {
            switch (currency)
            {
                case "curse": return PluginText.Get(locale, "run.place.short.curse", "You carry as many curses as the market allows. Purify one at a sanctuary.");
                case "health": return PluginText.Get(locale, "run.place.short.health", "Your max Health cannot drop that far: you can give {0}.", N(balance));
                case "pact": return PluginText.Get(locale, "run.place.short.pact", "You have made as many pacts as the market allows.");
                default: return RunShopScreen.ShortText(price, balance, locale);
            }
        }
        bool es = IsSpanish(locale);
        switch (currency)
        {
            case "curse": return es ? "Ya cargás todas las maldiciones que el mercado admite. Purificá alguna en un santuario." : "You carry as many curses as the market allows. Purify one at a sanctuary.";
            case "health": return es ? "Tu vida máxima no puede bajar tanto: podés dar " + N(balance) + "." : "Your max Health cannot drop that far: you can give " + N(balance) + ".";
            case "pact": return es ? "Ya hiciste todos los pactos que el mercado admite." : "You have made as many pacts as the market allows.";
            default: return RunShopScreen.ShortText(price, balance, locale);
        }
    }

    // The popup's confirm button.
    internal static string BuyLabel(string tab, string locale)
    {
        if (PluginText.IsChinese(locale))
        {
            switch (tab)
            {
                case "MarketCurse": case "MarketBlood": case "MarketPact": return PluginText.Get(locale, "run.place.buy.deal", "Deal");
                case "Gamble": return PluginText.Get(locale, "run.place.buy.gamble", "Bet");
                case "Trade": return PluginText.Get(locale, "run.place.buy.trade", "Trade");
                case "Blessing": return PluginText.Get(locale, "run.place.buy.blessing", "Take");
                case "Transfer": return PluginText.Get(locale, "run.place.buy.transfer", "Transfer");
                case "Purify": return PluginText.Get(locale, "run.place.buy.purify", "Purify");
                default: return PluginText.Get(locale, "run.place.buy.default", "Buy");
            }
        }
        bool es = IsSpanish(locale);
        switch (tab)
        {
            case "MarketCurse": case "MarketBlood": case "MarketPact": return es ? "Trato hecho" : "Deal";
            case "Gamble": return es ? "Apostar" : "Bet";
            case "Trade": return es ? "Cambiar" : "Trade";
            case "Blessing": return es ? "Tomar" : "Take";
            case "Transfer": return es ? "Traspasar" : "Transfer";
            case "Purify": return es ? "Purificar" : "Purify";
            default: return es ? "Comprar" : "Buy";
        }
    }
}
