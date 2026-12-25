using System;
using System.Collections.Generic;
using System.Linq;

// remix 9.16 (the user: "tooltips with the innkeeper", the first time something happens): what the innkeeper explains, each once ever,
// not once a run. NativeRunTips shows them and says when each one's moment is on.
internal static class RunTipRules
{
    internal const string ChronoMine = "chrono", ChronoBoss = "chrono-boss", Companion = "companion", Reinforcement = "reinforcement", EliteWon = "elite-won", Defeat = "defeat",
        Lab = "lab", FinalBoss = "final-boss", EliteAhead = "elite-ahead", RunOver = "run-over";

    // In the order they are told when the moment of several is on.
    internal static readonly IReadOnlyList<KeyValuePair<string, string>> All = new List<KeyValuePair<string, string>> {
        Tip(ChronoMine, "That was a Chrono Event! You were falling behind, so time lent you a hand. Careful, it can help the boss too!"),
        Tip(ChronoBoss, "That was a Chrono Event! The boss was falling behind, so time gave it a hand. It can help you too!"),
        Tip(Companion, "A companion joined you! It fights for free: with a lightning bolt it acts on its own, with a 0 you click it."),
        Tip(Reinforcement, "A hero joined you! Once per fight, pay its mana to bring it to the board. Keep it for when you need it most!"),
        Tip(EliteWon, "You beat an elite! They're tougher, but they always pay with a Legendary relic and an active relic."),
        Tip(Defeat, "Don't give up yet! You can come back once per run."),
        Tip(Lab, "Craft and duplicate as much as your gold allows. But you can only disenchant one card per visit!"),
        Tip(FinalBoss, "This is it, the final boss. Spend your gold, you won't need it later!"),
        Tip(EliteAhead, "That one's an elite. Harder fight, better reward. Your call!"),
        Tip(RunOver, "Saw something odd? Use the bug button and tell us!"),
    };

    private static KeyValuePair<string, string> Tip(string id, string text) => new KeyValuePair<string, string>(id, text);

    // The two of a Chrono Event are one tip, told from either side.
    private static string SeenAs(string id) => id == ChronoBoss ? ChronoMine : id;

    internal static bool Seen(string seen, string id) => (seen ?? "").Split(',').Contains(SeenAs(id));

    internal static string WithSeen(string seen, string id) => Seen(seen, id) ? seen : string.IsNullOrEmpty(seen) ? SeenAs(id) : seen + "," + SeenAs(id);

    /// <summary>The first tip not told yet whose moment is on, or null. `now` is not asked about one already told.</summary>
    internal static string Due(string seen, Func<string, bool> now) => All.Select(t => t.Key).FirstOrDefault(id => !Seen(seen, id) && now(id));

    // What Balance tells otherwise: its elites give no relic of their own, and its lab crafts nothing.
    internal static readonly IReadOnlyDictionary<string, string> Balanced = new Dictionary<string, string> {
        { EliteWon, "You beat an elite! They always pay an active relic. When the fight gives a passive one too, it's a Legendary." },
        { Lab, "Duplicate as much as your gold allows. But you can only disenchant one card per visit!" },
    };

    // The text shown by the innkeeper. The ids above are persisted in "InnkeeperTipsSeen" and never translated.
    internal static string Text(string id, string locale = null)
    {
        string own = null;
        bool balanced = RemixMode.Balanced && Balanced.TryGetValue(id, out own);
        string english = balanced ? own : All.First(t => t.Key == id).Value;
        return PluginText.Get(locale, "tip." + id + (balanced ? ".balanced" : ""), english);
    }
}
