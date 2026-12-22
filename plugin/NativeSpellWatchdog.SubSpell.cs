using System;
using System.Collections;
using System.Linq;
using BepInEx.Logging;
using HarmonyLib;
using MiniJSON;
using UnityEngine;

// The sub-spell backstop (remix 9.2). A match shows many more sub-spells now (AuthoredSubSpells), and the stall watchdogs only
// observe a SubSpellController: one whose effect never says it finished would hold the match for good. After SubSpellSeconds
// with no sign of life its spell is finished by the client's own call, whose callback closes the scope and goes on with the tasks.
internal static partial class NativeSpellWatchdog
{
    internal const double SubSpellSeconds = 12;
    private static NativeStallClock subSpellClock = new NativeStallClock();
    private static bool subSpellWarned;

    private static void UpdateSubSpell(GameState front, string matchId, double now, ManualLogSource log)
    {
        var task = front?.GetPowerProcessor()?.GetCurrentTaskList();
        var controller = task == null ? null : (Controllers?.GetValue(front) as IEnumerable)?.Cast<SpellController>()
            .FirstOrDefault(c => c != null && c.GetType() == typeof(SubSpellController) && ReferenceEquals(c.GetPowerTaskList(), task));
        object instance = ((controller == null ? null : BlockingDiagnostics.Get(controller, "m_subSpellInstanceStack")) as IEnumerable)
            ?.Cast<object>().FirstOrDefault();
        var spell = BlockingDiagnostics.Get(instance, "SpellInstance") as Spell;
        bool alive = ((Component)(object)spell) != null;
        bool eligible = alive && SceneMgr.Get()?.IsTransitioning() == false && Time.timeScale >= 1
            && !front.IsMulliganBusy() && !front.IsMulliganManagerActive() && ChoiceCardMgr.Get()?.HasChoices() == false;
        if (!eligible) { subSpellClock.Observe(false, null, null, null, null, now); return; }
        string state = BlockingDiagnostics.Get(spell, "m_activeStateType")?.ToString();
        string fsm = BlockingDiagnostics.Get(BlockingDiagnostics.Get(spell, "m_fsm"), "ActiveStateName")?.ToString();
        string progress = ((Component)(object)spell).GetInstanceID() + ":" + state + ":" + fsm + ":" + BlockingDiagnostics.Get(task, "m_pendingTasks")
            + ":" + NativeFxTelemetry.TaskProgress + AnimationProgress(spell);
        if (!subSpellClock.Observe(true, matchId, controller, task, progress, now, SubSpellSeconds)) return;
        var detail = new JsonNode
        {
            ["matchId"] = matchId, ["taskList"] = task.GetId(), ["sourceEntity"] = task.GetSourceEntity(false)?.GetEntityId(),
            ["sourceCardId"] = task.GetSourceEntity(false)?.GetCardId(), ["prefab"] = NativeFxTelemetry.Prefab(spell) ?? ((Component)(object)spell).name,
            ["spellState"] = state, ["fsmState"] = fsm, ["stuckSeconds"] = subSpellClock.Elapsed(now), ["utc"] = DateTime.UtcNow.ToString("o")
        };
        try
        {
            AccessTools.Method(typeof(Spell), "OnSpellFinished", Type.EmptyTypes).Invoke(spell, null);
            if (((Component)(object)spell) != null) AccessTools.Method(typeof(Spell), "ForceDeactivate", Type.EmptyTypes).Invoke(spell, null);
            detail["status"] = "finished";
        }
        catch (Exception error) { detail["status"] = "failed"; detail["error"] = (error.InnerException ?? error).ToString(); }
        Record("SUB_SPELL_RELEASE", detail, log);
    }
}
