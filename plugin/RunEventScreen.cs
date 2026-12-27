using System;

// remix 8.7: a random event's texts on the Dungeon Run screen (NativeRunShop and, since 8.12, NativeRunEventScreen draw
// them, RunEvents.cs). Client-free, so
// native-bindings-logic tests it. Our own words: the character's line is written here, never taken from the client.
internal static class RunEventScreen
{
    private static bool IsSpanish(string locale) => locale != null && locale.StartsWith("es", StringComparison.Ordinal);

    // Who shows up; the boss event names the boss (bossName, the client's name for its hero).
    internal static string Title(string id, string locale, string bossName = null)
    {
        if (PluginText.IsChinese(locale))
        {
            if (id == "boss") return string.IsNullOrEmpty(bossName) ? PluginText.Get(locale, "run.event.title.boss", "A beaten boss") : bossName;
            string key = "run.event.title." + id, english = null;
            switch (id)
            {
                case "innkeeper": english = "The innkeeper"; break;
                case "devil": english = "The devil"; break;
                case "gambler": english = "The gambler"; break;
                case "alchemist": english = "The alchemist"; break;
                case "smith": english = "The smith"; break;
                case "thief": english = "The thief"; break;
                case "mirror": english = "The mirror"; break;
                case "fountain": english = "The fountain"; break;
            }
            return english == null ? id : PluginText.Get(locale, key, english);
        }
        bool es = IsSpanish(locale);
        switch (id)
        {
            case "innkeeper": return es ? "El tabernero" : "The innkeeper";
            case "boss": return string.IsNullOrEmpty(bossName) ? (es ? "Un jefe vencido" : "A beaten boss") : bossName;
            case "devil": return es ? "El diablo" : "The devil";
            case "gambler": return es ? "El apostador" : "The gambler";
            case "alchemist": return es ? "El alquimista" : "The alchemist";
            case "smith": return es ? "El herrero" : "The smith";
            case "thief": return es ? "El ladrón" : "The thief";
            case "mirror": return es ? "El espejo" : "The mirror";
            case "fountain": return es ? "La fuente" : "The fountain";
            default: return id;
        }
    }

    // The character's line.
    internal static string Line(string id, string locale)
    {
        if (PluginText.IsChinese(locale))
        {
            switch (id)
            {
                case "innkeeper": return PluginText.Get(locale, "run.event.line.innkeeper", "It's on the house! What'll it be?");
                case "boss": return PluginText.Get(locale, "run.event.line.boss", "You beat me fair. Take something of mine.");
                case "devil": return PluginText.Get(locale, "run.event.line.devil", "Everything has a price, traveller.");
                case "gambler": return PluginText.Get(locale, "run.event.line.gambler", "Care for a little wager?");
                case "alchemist": return PluginText.Get(locale, "run.event.line.alchemist", "Give me a card and see what comes out.");
                case "smith": return PluginText.Get(locale, "run.event.line.smith", "That affix could be better.");
                case "thief": return PluginText.Get(locale, "run.event.line.thief", "This is mine now!");
                case "mirror": return PluginText.Get(locale, "run.event.line.mirror", "Look closely... which one would you see twice?");
                case "fountain": return PluginText.Get(locale, "run.event.line.fountain", "Leave in the water what weighs you down.");
                default: return "";
            }
        }
        bool es = IsSpanish(locale);
        switch (id)
        {
            case "innkeeper": return es ? "¡Invita la casa! ¿Qué te sirvo?" : "It's on the house! What'll it be?";
            case "boss": return es ? "Me ganaste limpio. Llevate algo mío." : "You beat me fair. Take something of mine.";
            case "devil": return es ? "Todo tiene un precio, viajero." : "Everything has a price, traveller.";
            case "gambler": return es ? "¿Te animás a una apuesta?" : "Care for a little wager?";
            case "alchemist": return es ? "Dame una carta y mirá lo que sale." : "Give me a card and see what comes out.";
            case "smith": return es ? "Ese afijo se puede mejorar." : "That affix could be better.";
            case "thief": return es ? "¡Esto ahora es mío!" : "This is mine now!";
            case "mirror": return es ? "Mirate bien... ¿cuál querés ver dos veces?" : "Look closely... which one would you see twice?";
            case "fountain": return es ? "Dejá en el agua lo que te pesa." : "Leave in the water what weighs you down.";
            default: return "";
        }
    }

    // remix 8.12: the character's line as the screen shows it, under the cards: «…».
    internal static string Quote(string id, string locale)
    {
        string line = Line(id, locale);
        return line.Length == 0 ? "" : PluginText.IsChinese(locale) ? "“" + line + "”" : "«" + line + "»";
    }

    // remix 8.12: what to do, the line under the quote. stolen: the thief's card (its name).
    internal static string Ask(string id, string locale, string stolen = null)
    {
        if (PluginText.IsChinese(locale))
        {
            switch (id)
            {
                case "mirror": return PluginText.Get(locale, "run.event.ask.mirror", "Choose a card to COPY with its affixes.") + "。";
                case "fountain": return PluginText.Get(locale, "run.event.ask.fountain", "Choose cards to REMOVE, each costs max Health.") + "。";
                case "thief":
                    return string.IsNullOrEmpty(stolen)
                        ? PluginText.Get(locale, "run.event.ask.thief.none", "Choose") + "。"
                        : PluginText.Get(locale, "run.event.ask.thief", "He took {0}: get it back or take his loot.", stolen) + "。";
                default: return PluginText.Get(locale, "run.event.ask.default", "Make your choice") + "。";
            }
        }
        bool es = IsSpanish(locale);
        string ask;
        switch (id)
        {
            case "mirror": ask = es ? "Elegí una carta para COPIAR con sus afijos" : "Choose a card to COPY with its affixes"; break;
            case "fountain": ask = es ? "Elegí las cartas para SACAR, cada una cuesta vida máxima" : "Choose cards to REMOVE, each costs max Health"; break;
            case "thief":
                ask = string.IsNullOrEmpty(stolen) ? (es ? "Elegí" : "Choose")
                    : es ? "Se llevó " + stolen + ": recuperala o aceptá lo suyo" : "He took " + stolen + ": get it back or take his loot";
                break;
            default: ask = es ? "Elegí una opción" : "Make your choice"; break;
        }
        return ask + ".";
    }

    // remix 8.12: a choice the run's gold does not cover: its ribbon, and what is missing ("Apostar 10 de oro · faltan 4").
    internal static string ShortLabel(string label, int missing, string locale) =>
        PluginText.IsChinese(locale) ? PluginText.Get(locale, "run.event.short-label", "{0} · {1} short", label, missing)
            : label + (IsSpanish(locale) ? " · faltan " + missing : " · " + missing + " short");

    // remix 8.12: the ribbon is red when the choice costs max Health or cannot be paid, gold otherwise.
    internal static bool CostsSomething(int amount, int price, int balance) => amount < 0 || price > balance;

    // The ribbon under a choice. amount: max Health (+/-); price: the run's gold; affix, other: display names (an affix, the
    // other card); outcome is never shown before the choice.
    internal static string ChoiceLabel(string choice, int amount, int price, string affix, string other, bool cursed, string locale)
    {
        if (PluginText.IsChinese(locale))
        {
            string chineseHealth = (amount > 0 ? "+" : "") + amount + PluginText.Get(locale, "run.event.unit.max-health", " max Health");
            string chineseGold = PluginText.Get(locale, "run.event.unit.gold", "{0} gold", price);
            switch (choice)
            {
                case "affix": return "+ " + affix;
                case "health": return chineseHealth;
                case "card": return PluginText.Get(locale, "run.event.choice.free", "Free");
                case "relic": return cursed ? PluginText.Get(locale, "run.event.choice.cursed", "+ a cursed card") : amount != 0 ? chineseHealth : PluginText.Get(locale, "run.event.choice.relic", "Relic");
                case "gamble": return PluginText.Get(locale, "run.event.choice.gamble", "Bet {0}", chineseGold);
                case "transform": return "→ " + other;
                case "upgrade": return affix + " → " + other;
                case "temper": return "+1 " + affix;
                case "ransom": return PluginText.Get(locale, "run.event.choice.ransom", "Get it back: {0}", chineseGold);
                case "swap": return PluginText.Get(locale, "run.event.choice.swap", "In exchange for {0}", other);
                case "duplicate": return PluginText.Get(locale, "run.event.choice.duplicate", "Copy");
                case "cleanse": return chineseHealth;
                default: return choice;
            }
        }
        bool es = IsSpanish(locale);
        string health = (amount > 0 ? "+" : "") + amount + (es ? " vida máx." : " max Health");
        string gold = price + (es ? " de oro" : " gold");
        switch (choice)
        {
            case "affix": return "+ " + affix;
            case "health": return health;
            case "card": return es ? "Gratis" : "Free";
            case "relic": return cursed ? (es ? "+ carta maldita" : "+ a cursed card") : amount != 0 ? health : (es ? "Reliquia" : "Relic");
            case "gamble": return (es ? "Apostar " : "Bet ") + gold;
            case "transform": return "→ " + other;
            case "upgrade": return affix + " → " + other;
            case "temper": return "+1 " + affix;
            case "ransom": return (es ? "Recuperarla: " : "Get it back: ") + gold;
            case "swap": return (es ? "A cambio de " : "In exchange for ") + other;
            case "duplicate": return es ? "Copiar" : "Copy";
            case "cleanse": return health;
            default: return choice;
        }
    }

    internal static string ConfirmText(string what, string label, string locale) =>
        PluginText.IsChinese(locale) ? PluginText.Get(locale, "run.event.confirm", "{0}: {1}. Deal?", what, label)
            : what + ": " + label + (IsSpanish(locale) ? ". ¿Aceptás?" : ". Deal?");

    internal static string AcceptLabel(string locale) => PluginText.Pick(locale, "run.event.accept", "Accept", "Aceptar");

    // Skip on an event: going on (the thief keeps his card). remix 8.12: «Seguir el camino», as the approved design says.
    internal static string LeaveLabel(string id, string locale) => id == "thief"
        ? PluginText.Pick(locale, "run.event.leave.thief", "Let him go", "Dejarlo ir")
        : PluginText.Pick(locale, "run.event.leave", "Move on", "Seguir el camino");

    // What a bet brought (shown after it): double, nothing, a card for the deck (remix 8.39, the tavern's) or a golden card (an
    // event's, or a bet saved before; card: its name).
    internal static string GambleResult(string outcome, int stake, string card, string locale)
    {
        if (PluginText.IsChinese(locale))
        {
            switch (outcome)
            {
                case "double": return PluginText.Get(locale, "run.event.gamble.double", "Double! You win {0} gold.", stake * 2);
                case "card": return PluginText.Get(locale, "run.event.gamble.card", "You win {0}! It joins your deck.", card);
                case "golden": return PluginText.Get(locale, "run.event.gamble.golden", "{0} is golden now!", card);
                default: return PluginText.Get(locale, "run.event.gamble.nothing", "Nothing this time. The house wins.");
            }
        }
        bool es = IsSpanish(locale);
        switch (outcome)
        {
            case "double": return es ? "¡Doble! Ganaste " + (stake * 2) + " de oro." : "Double! You win " + (stake * 2) + " gold.";
            case "card": return es ? "¡Ganaste " + card + "! Entra a tu mazo." : "You win " + card + "! It joins your deck.";
            case "golden": return es ? "¡" + card + " ahora es dorada!" : card + " is golden now!";
            default: return es ? "Nada esta vez. La casa gana." : "Nothing this time. The house wins.";
        }
    }
}
