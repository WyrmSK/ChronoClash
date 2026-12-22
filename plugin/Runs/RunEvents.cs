using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;

// remix 8.7: random events between fights (remix/ROADMAP.md, "Eventos aleatorios entre peleas"). After a won fight, with the
// block's chance, a character of the client (a card: its art, and its voice where the client has one) shows up with 2 or 3
// choices. An event is one more visit of the run's store (RunEngineShop.cs: RunRewardKind.Shop on screen, its own tab
// RunShopTab.Event), so the run screen shows it as it shows the shop: the choices are cards on the treasure slots, each with
// a ribbon saying what it does. Every result is a run reward or the wallet: an affix joins a card (a legendary gift), a card
// joins or leaves the deck (a card pick or removal), a relic (a passive treasure), the run's gold, and the run's max Health
// (RunRemixState.Health). Skip walks away (the thief takes his card). Pure model: no client or engine types.
public static class RunEventIds
{
    public const string Innkeeper = "innkeeper", Boss = "boss", Devil = "devil", Gambler = "gambler", Alchemist = "alchemist",
        Smith = "smith", Thief = "thief", Mirror = "mirror", Fountain = "fountain";

    public static readonly string[] All = { Innkeeper, Boss, Devil, Gambler, Alchemist, Smith, Thief, Mirror, Fountain };
}

// What an event choice does (RunShopItem.Choice).
public static class RunEventChoices
{
    public const string Affix = "affix", Health = "health", Card = "card", Relic = "relic", Gamble = "gamble", Transform = "transform",
        Upgrade = "upgrade", Temper = "temper", Ransom = "ransom", Swap = "swap", Duplicate = "duplicate", Cleanse = "cleanse";

    // A gamble's outcome, drawn when the event opens (RunShopItem.Target). remix 8.39: the tavern's third outcome is a card for
    // the deck (Prize, the card in RunShopItem.Affix), no longer a golden one; an event's gamble and a tavern bet saved before
    // still say Golden.
    public const string Double = "double", Nothing = "nothing", Golden = "golden", Prize = "card";
}

// "events" in a run definition. Every number has a default, so "events": {} works; remix/tools/events.py writes them.
public sealed class RunEventOptions
{
    // Percent chance that a won fight (never the last) brings an event.
    public int Chance = 33;
    // remix 8.17 ("eventos los vamos a rajar"): false, a run started from now on gets no event (RunEngine.EventsOn); a run saved
    // with them keeps the events its map shows, and an event pending or open is served. The rest of the block stays for those.
    public bool NewRuns = true;
    // The events the run may show (RunEventIds), each at most once per run while others are left.
    public IReadOnlyList<string> List = RunEventIds.All;
    // The character each event shows (a client card: its art and, where the client has one, its voice line); the boss event
    // shows the beaten boss's own hero.
    public IReadOnlyDictionary<string, string> Characters = new Dictionary<string, string>(StringComparer.Ordinal) {
        { RunEventIds.Innkeeper, "CS2_117" }, { RunEventIds.Devil, "EX1_323" }, { RunEventIds.Gambler, "EX1_095" },
        { RunEventIds.Alchemist, "EX1_059" }, { RunEventIds.Smith, "EX1_402" }, { RunEventIds.Thief, "EX1_134" },
        { RunEventIds.Mirror, "EX1_294" }, { RunEventIds.Fountain, "EX1_575" } };
    // The innkeeper's max Health; the devil's price in max Health and his cursed card (Curse of Rafaam's "Cursed!"); the
    // gambler's stake in the run's gold (and twice it); the thief's ransom in gold; the fountain's price per card in max Health.
    // No choice takes max Health below MinHealth.
    public int InnHealth = 5, DevilHealth = 8, Stake = 10, Ransom = 10, FountainHealth = 3, MinHealth = 10;
    public string Curse = "LOE_007t";
    // A gamble's outcomes, by weight: double the stake back, nothing, or a deck minion turns golden (only with "tripleMerge").
    public int DoubleWeight = 45, NothingWeight = 35, GoldenWeight = 20;

    // The numbers that stack on a card (RunAffixes in the engine): the smith's temper adds one more of a number the card holds.
    public static readonly string[] Numbers = { "spell-damage", "empowered", "cost-1", "cost-2", "durability", "veteran", "reinforced", "sharpened" };

    public string CharacterOf(string id) => id != null && Characters.TryGetValue(id, out string card) ? card : null;

    internal static RunEventOptions Parse(IDictionary<string, object> row)
    {
        var events = new RunEventOptions();
        string unknown = row.Keys.FirstOrDefault(k => Array.IndexOf(Keys, k) < 0);
        if (unknown != null) throw new InvalidDataException("events: unknown key \"" + unknown + "\"");
        events.Chance = Read(row, "chance", events.Chance, 0, 100);
        events.NewRuns = NpcWorldJson.Boolean(row, "newRuns", true);
        if (row.TryGetValue("list", out object list) && list != null)
        {
            var ids = NpcWorldJson.Array(list).Cast<object>().Select(v => Convert.ToString(v, System.Globalization.CultureInfo.InvariantCulture)).ToList();
            string bad = ids.FirstOrDefault(id => Array.IndexOf(RunEventIds.All, id) < 0);
            if (bad != null) throw new InvalidDataException("events.list: unknown event \"" + bad + "\"");
            if (ids.Count == 0 || ids.Distinct().Count() != ids.Count) throw new InvalidDataException("events.list: one or more events, each once.");
            events.List = ids;
        }
        if (row.TryGetValue("characters", out object characters) && characters != null)
        {
            var table = events.Characters.ToDictionary(p => p.Key, p => p.Value, StringComparer.Ordinal);
            foreach (var pair in NpcWorldJson.Object(characters))
            {
                if (Array.IndexOf(RunEventIds.All, pair.Key) < 0 || pair.Key == RunEventIds.Boss) throw new InvalidDataException("events.characters: no event \"" + pair.Key + "\" takes a character");
                string card = Convert.ToString(pair.Value, System.Globalization.CultureInfo.InvariantCulture);
                if (string.IsNullOrEmpty(card) || card.Length > 64) throw new InvalidDataException("events.characters." + pair.Key + ": a card id");
                table[pair.Key] = card;
            }
            events.Characters = table;
        }
        events.InnHealth = Read(row, "innHealth", events.InnHealth, 0, 100);
        events.DevilHealth = Read(row, "devilHealth", events.DevilHealth, 0, 100);
        events.Stake = Read(row, "stake", events.Stake, 1, 1000);
        events.Ransom = Read(row, "ransom", events.Ransom, 0, 1000);
        events.FountainHealth = Read(row, "fountainHealth", events.FountainHealth, 0, 100);
        events.MinHealth = Read(row, "minHealth", events.MinHealth, 1, 100);
        if (row.ContainsKey("curse")) events.Curse = NpcWorldJson.Text(row, "curse");
        events.DoubleWeight = Read(row, "doubleWeight", events.DoubleWeight, 0, 1000);
        events.NothingWeight = Read(row, "nothingWeight", events.NothingWeight, 0, 1000);
        events.GoldenWeight = Read(row, "goldenWeight", events.GoldenWeight, 0, 1000);
        if (events.DoubleWeight + events.NothingWeight + events.GoldenWeight <= 0) throw new InvalidDataException("events: the gamble's weights are all 0.");
        return events;
    }

    private static readonly string[] Keys = { "chance", "newRuns", "list", "characters", "innHealth", "devilHealth", "stake", "ransom", "fountainHealth",
        "minHealth", "curse", "doubleWeight", "nothingWeight", "goldenWeight" };

    private static int Read(IDictionary<string, object> row, string key, int fallback, int min, int max)
    {
        int value = NpcWorldJson.Integer(row, key, fallback);
        if (value < min || value > max) throw new InvalidDataException("events." + key + " must be " + min + ".." + max + ": " + value);
        return value;
    }
}
