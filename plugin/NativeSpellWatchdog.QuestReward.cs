using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using BepInEx.Logging;
using HarmonyLib;
using MiniJSON;
using UnityEngine;

// The quest-complete backstop (QuestRewardStallRules). The general watchdog leaves a TriggerSpellController observe-only,
// so a QuestCompleteSpell that waits for ever for its reward's actor would hold the match until the player quits.
internal static partial class NativeSpellWatchdog
{
    private sealed class StuckQuest
    {
        internal double Since, LastStep;
        internal QuestRewardStallRules.Step Last;
    }
    private static readonly Dictionary<int, StuckQuest> stuckQuests = new Dictionary<int, StuckQuest>();
    private static bool questRewardWarned;

    private static void UpdateQuestRewards(GameState front, string matchId, double now, ManualLogSource log)
    {
        var seen = new HashSet<int>();
        var spells = front == null ? Enumerable.Empty<Spell>()
            : ((BlockingSpells.GetValue(front) as IEnumerable)?.Cast<Spell>() ?? Enumerable.Empty<Spell>());
        foreach (var spell in spells.Where(s => ((Component)(object)s) != null && ((object)s).GetType().Name == "QuestCompleteSpell").ToArray())
        {
            int id = ((Component)(object)spell).GetInstanceID();
            string state = BlockingDiagnostics.Get(spell, "m_activeStateType")?.ToString();
            var reward = BlockingDiagnostics.Get(spell, "m_questReward") as Entity;
            var card = reward?.GetCard();
            if (!QuestRewardStallRules.Stuck(string.Equals(state, "DEATH", StringComparison.OrdinalIgnoreCase), card != null,
                card != null && card.GetActor() != null, card != null && card.IsActorLoading(), front.IsGameOver()))
                continue;
            seen.Add(id);
            if (!stuckQuests.TryGetValue(id, out var stuck)) stuckQuests[id] = stuck = new StuckQuest { Since = now };
            var step = QuestRewardStallRules.Next(now - stuck.Since, now - stuck.LastStep, stuck.Last);
            if (step == QuestRewardStallRules.Step.None) continue;
            var tasks = BlockingDiagnostics.Get(spell, "m_taskList") as PowerTaskList;
            var detail = new JsonNode
            {
                ["matchId"] = matchId, ["step"] = step.ToString(), ["stuckSeconds"] = now - stuck.Since,
                ["quest"] = tasks?.GetSourceEntity(false)?.GetCardId(), ["questEntity"] = tasks?.GetSourceEntity(false)?.GetEntityId(),
                ["reward"] = reward.GetCardId(), ["rewardEntity"] = reward.GetEntityId(), ["rewardZone"] = reward.GetZone().ToString(),
                ["taskList"] = tasks?.GetId(), ["pendingTasks"] = BlockingDiagnostics.Get(tasks, "m_pendingTasks"),
                ["fsmState"] = BlockingDiagnostics.Get(BlockingDiagnostics.Get(spell, "m_fsm"), "ActiveStateName")?.ToString(),
                ["utc"] = DateTime.UtcNow.ToString("o")
            };
            try
            {
                // The spell's own tasks hold the reward's zone change; its coroutine then finds the actor and finishes natively.
                if (step == QuestRewardStallRules.Step.RunTasks) tasks?.DoAllTasks();
                else
                {
                    AccessTools.Method(typeof(Spell), "ForceDeactivate", Type.EmptyTypes).Invoke(spell, null);
                    card.SetDoNotSort(false);
                    card.SetDoNotWarpToNewZone(false);
                    card.GetZone()?.UpdateLayout();
                }
                detail["status"] = "done";
            }
            catch (Exception error) { detail["status"] = "failed"; detail["error"] = (error.InnerException ?? error).ToString(); }
            stuck.Last = step; stuck.LastStep = now;
            Record("QUEST_REWARD_RELEASE", detail, log);
        }
        foreach (int gone in stuckQuests.Keys.Where(k => !seen.Contains(k)).ToList()) stuckQuests.Remove(gone);
    }
}
