// remix 8.33: the Priest questline's last reward froze run:8c60 in the client's QuestCompleteSpell (Death state, waiting for
// the reward's actor). Client-free model of the quest-complete backstop (QuestRewardStallRules) and the source pin of its hook
// in NativeSpellWatchdog. The engine half (the reward published in its zone) is in native-match-logic, --questline-reward-only.
internal static class QuestRewardStallTests
{
    private static void Check(bool ok, string name)
    {
        if (!ok) throw new Exception("quest reward stall: " + name);
        Console.WriteLine("PASS quest reward stall: " + name);
    }

    internal static void Run(string root)
    {
        Check(QuestRewardStallRules.Stuck(deathState: true, rewardKnown: true, rewardHasActor: false, rewardActorLoading: false, gameOver: false),
            "a quest-complete spell in Death whose reward has no actor and loads none is stuck");
        Check(!QuestRewardStallRules.Stuck(false, true, false, false, false), "before Death the reward has no actor yet: left alone");
        Check(!QuestRewardStallRules.Stuck(true, false, false, false, false), "no reward found: left alone");
        Check(!QuestRewardStallRules.Stuck(true, true, true, false, false), "a reward with its actor finishes by itself");
        Check(!QuestRewardStallRules.Stuck(true, true, false, true, false), "a reward still loading its actor is left alone");
        Check(!QuestRewardStallRules.Stuck(true, true, false, false, true), "game over is left alone");

        var none = QuestRewardStallRules.Step.None;
        Check(QuestRewardStallRules.Next(QuestRewardStallRules.StuckSeconds - 0.1, 99, none) == none,
            "no step inside the grace, longer than the animation and its hold");
        Check(QuestRewardStallRules.Next(QuestRewardStallRules.StuckSeconds, 99, none) == QuestRewardStallRules.Step.RunTasks,
            "first the spell's own task list runs to its end, carrying the reward's zone change");
        Check(QuestRewardStallRules.Next(30, 1, QuestRewardStallRules.Step.RunTasks) == none, "each step waits for the previous one");
        Check(QuestRewardStallRules.Next(30, QuestRewardStallRules.StepSeconds, QuestRewardStallRules.Step.RunTasks) == QuestRewardStallRules.Step.Deactivate,
            "a spell still stuck after its tasks ran is deactivated");
        Check(QuestRewardStallRules.Next(60, 99, QuestRewardStallRules.Step.Deactivate) == none, "nothing stronger than a deactivate");

        string hook = File.ReadAllText(Path.Combine(root, "plugin", "NativeSpellWatchdog.QuestReward.cs"));
        string watchdog = File.ReadAllText(Path.Combine(root, "plugin", "NativeSpellWatchdog.cs"));
        Check(watchdog.Contains("UpdateQuestRewards(front, matchId, now, log)") && watchdog.Contains("stuckQuests.Clear();"),
            "the watchdog runs the quest-complete check every sample and forgets it outside a native match");
        Check(hook.Contains("\"QuestCompleteSpell\"") && hook.Contains("\"m_questReward\"") && hook.Contains("card.IsActorLoading()")
            && hook.Contains("tasks?.DoAllTasks()") && hook.Contains("\"ForceDeactivate\"") && hook.Contains("Record(\"QUEST_REWARD_RELEASE\""),
            "the hook reads the spell's own reward, runs its own tasks, uses the client's own deactivate and logs each step");
    }
}
