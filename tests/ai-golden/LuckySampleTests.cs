using System;
using System.Collections.Generic;
using System.Linq;
using SabberStoneCore.Enums;
using SabberStoneCore.Model;
using SabberStoneCore.Model.Entities;
using SabberStoneCore.Tasks.PlayerTasks;
using static ReplyTests;

// The lucky-sample fix: a random effect is weighed by its average, not by the one roll the search played out (Baran the Blind's
// Bulldoze, GILA_BOSS_42p: lose all Armor, deal that much damage to a random minion of either side).
public static class LuckySampleTests
{
    private static Game Baran(int armor, bool ownBig, params string[] enemies)
    {
        var g = Fixture();
        var power = (HeroPower)Entity.FromCard(g.Player1, Cards.FromId("GILA_BOSS_42p"));
        g.Player1.Hero.HeroPower = power;
        g.Player1.Hero.Armor = armor;
        g.Player1.UsedMana = g.Player1.BaseMana - power.Cost;
        Board(g, true, ownBig ? "CS2_200" : "CS2_120");
        foreach (string id in enemies) Board(g, false, id);
        return g;
    }
    private static GoldenDecision Decide(Game g, int seed, params string[] off)
    {
        var pilot = new GoldenPilot(NpcCatalog.All[0].WithFixes(new AiFixes(off)));
        var view = pilot.Options.FairViewFactory(g, 1, seed, DeckStyle.Tempo);
        var job = pilot.Job(view, new GoldenContext(g.Turn, 1, seed, pilot.Profile, pilot.PublicInputs));
        for (int i = 0; !job.IsDone && i < 2_000_000; i++) job.StepNode();
        Check(job.IsDone, "decision did not finish");
        return job.Result;
    }
    private static string Why(Func<Game> fight) => string.Join(" ", Enumerable.Range(1, 12).Select(seed => Decide(fight(), seed * 7919))
        .Select(d => d.Action.Type + ":" + d.Value.ToString("0.#") + ":" + d.SearchInfo.FallbackWhy));
    private static int Uses(Func<Game> fight, params string[] off) =>
        Enumerable.Range(1, 12).Count(seed => Decide(fight(), seed * 7919, off).Action.Type == PlayerTaskType.HERO_POWER);

    // His own big minion and one small enemy: a coin flip that loses far more than it wins.
    public static void TestABadGambleIsNotTakenForOneKindRoll()
    {
        Game Fight() => Baran(10, true, "CS2_120");
        int before = Uses(Fight, "lucky-sample"), after = Uses(Fight);
        Check(before > 0, "fixture: one kind roll makes the old search gamble (" + before + " of 12)");
// A roll can still be taken now and then: a plan whose worth comes later than the power itself is left alone (OnlyByLuck).
        Check(after * 4 <= before, "the gamble loses on average and is all but never taken (" + before + " before, " + after + " after, of 12) " + Why(Fight));
        Console.WriteLine("lucky-sample: the losing gamble " + before + " -> " + after + " of 12");
    }
    // Mostly enemies, and worth more than the Armor: the same power is still used.
    public static void TestAGoodGambleIsStillTaken()
    {
        Game Fight() => Baran(7, false, "CS2_200", "CS2_200", "CS2_200", "CS2_200");
        int after = Uses(Fight);
        Check(after >= 6, "a gamble that wins on average is taken (" + after + " of 12)");
    }
}
