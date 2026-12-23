using System;
using System.IO;
using System.Linq;

// remix 9.16: the innkeeper's tips (RunTipRules): each once ever, one at a time.
internal static class RunTipRulesTests
{
    internal static void Run(string root)
    {
        void Check(bool ok, string what) { if (!ok) throw new Exception("run tips: " + what); }
        Check(RunTipRules.Due("", _ => false) == null, "nothing happened, nothing is told");
        Check(RunTipRules.Due(null, _ => true) == RunTipRules.ChronoMine, "the first of several");
        string seen = "";
        int told = 0;
        while (RunTipRules.Due(seen, _ => true) is { } id) { seen = RunTipRules.WithSeen(seen, id); Check(++told <= RunTipRules.All.Count, "a tip is told again"); }
        Check(told == RunTipRules.All.Count - 1, "each is told once, the Chrono Event's from one side only: " + seen);
        Check(RunTipRules.Due(RunTipRules.WithSeen("", RunTipRules.ChronoBoss), id => id == RunTipRules.ChronoMine) == null, "the boss's Chrono Event counts for yours");
        Check(RunTipRules.WithSeen("lab", RunTipRules.Lab) == "lab" && RunTipRules.WithSeen("lab", RunTipRules.Defeat) == "lab,defeat", "what was told is kept once");
        Check(RunTipRules.Due("elite-won", id => id == RunTipRules.EliteAhead) == RunTipRules.EliteAhead, "one id is not part of another");
        Check(RunTipRules.Due("lab", id => id == RunTipRules.Lab ? throw new Exception("asked about a told one") : false) == null, "a told one is not asked about");
        Check(RunTipRules.All.All(t => t.Value.Length <= 120 && !t.Value.Contains("Chrono Action")) && RunTipRules.Text(RunTipRules.EliteWon).Contains("Legendary relic and an active relic"), "short texts");
        Check(RemixMode.Asked(new[] { "Hearthstone.exe", "-launch", "-chronoclash-mode", "balance" }) && !RemixMode.Asked(new[] { "Hearthstone.exe", "-launch" })
            && !RemixMode.Asked(new[] { "-chronoclash-mode" }) && !RemixMode.Asked(new[] { "-chronoclash-mode", "other" }) && !RemixMode.Asked(null), "the normal mode unless the launcher asks for Balance");
        try
        {
            RemixMode.Balanced = true;
            Check(RemixMode.Definition == "balance" && RunTipRules.Balanced.Values.All(t => t.Length <= 120) && RunTipRules.Text(RunTipRules.EliteWon).Contains("always pay an active relic")
                && !RunTipRules.Text(RunTipRules.Lab).Contains("Craft") && RunTipRules.Text(RunTipRules.Defeat).StartsWith("Don't give up"), "Balance's own tips");
        }
        finally { RemixMode.Balanced = false; }
        // remix 9.21 (the user: the companion's balloon did not show on the map; at 3440x1440 the corner is behind the box's frame):
        // the companions' and reinforcements' balloon and the innkeeper's tips go inside what is seen of the map, and only on it.
        string tips = File.ReadAllText(Path.Combine(root, "plugin", "NativeRunTips.cs"));
        string companions = File.ReadAllText(Path.Combine(root, "plugin", "NativeCompanions.cs"));
        string map = File.ReadAllText(Path.Combine(root, "plugin", "NativeCurrencyCounter.cs"));
        Check(tips.Contains("NativeRunMapCounters.Place(tip,") && companions.Contains("NativeRunMapCounters.Place(told,")
            && companions.Contains("NativeRunMapCounters.Seen(shown)") && map.Contains("seen = visible;")
            && map.Contains("onMap && !seen.Empty ? seen") && companions.Contains("CreateBigCharacterQuoteWithText(RingQuote") && map.Contains("partyBox = default; seen = default;"),
            "balloons on the map are moved inside what is seen of it, and measured in the log");
        // The user, 22/12: a balloon still up when its screen goes stood over the book and the cards to choose.
        string balloon = File.ReadAllText(Path.Combine(root, "plugin", "NativeRunBalloon.cs"));
        Check(tips.Contains("NativeRunBalloon.Told(tip,") && companions.Contains("NativeRunBalloon.Told(told,") && balloon.Contains("scenes.GetMode() == told && !scenes.IsTransitionNowOrPending()")
            && File.ReadAllText(Path.Combine(root, "plugin", "OfflineProbe.cs")).Contains("NativeRunBalloon.Tick();"), "every balloon of the run closes as the screen it was told on goes");
        // The user, 22/12: the tip says what joined you, and comes as its balloon goes.
        Check(RunTipRules.Text(RunTipRules.Companion).StartsWith("A companion joined you!") && RunTipRules.Text(RunTipRules.Reinforcement).StartsWith("A hero joined you!")
            && companions.Contains("NativeRunTips.Awaits(one.Tip) ? NewsBeforeTip : NewsLast") && tips.Contains("(AfterNews ? StillAfterNews : Still)"), "what joined you is said, and soon");
        Console.WriteLine("PASS run tips");
    }
}
