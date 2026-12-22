using System;
using System.Diagnostics;
using System.Reflection;
using System.Runtime.CompilerServices;
using BepInEx.Logging;
using HarmonyLib;

// remix 8.23 bug 23: Befuddled Summoner (BE_196) copied a minion, the copy attacked at once, and the client froze.
//
// Cause, read in the pinned client: a printed trigger with a bauble runs its tasks twice. TriggerSpellController plays the
// bauble, starts the list's tasks, and one frame later hands the list back to PowerProcessor, which finds every task done and
// ends the list without waiting for the zone change that is still loading the new minion. The ATTACK list then starts, and
// IsCardBusy calls the attacker ready in the moment between its card loading and its move to the board (the actor-ready flag
// starts true). OnProcessTaskList finds no actor and calls FinishEverything, whose ActivateSpellDeathState uses the actor
// without a check: NullReferenceException, the list is never closed and the match stops. Any trigger that creates a minion
// and makes it attack can hit it (upstream saw it with Corpse Cannon, #342).
//
// Three guards: the attack waits for that move to the board; an attacker with no actor skips the visual that threw; and an
// attack whose OnProcessTaskList throws for any reason is closed, so the match loses an animation and goes on.
internal static class NativeAttackGuard
{
    private const double MaxActorWaitSeconds = 5;

    private sealed class ActorWait { internal readonly Stopwatch Clock = Stopwatch.StartNew(); internal bool Expired; }

    private static ConditionalWeakTable<SpellController, ActorWait> waits = new ConditionalWeakTable<SpellController, ActorWait>();
    private static MethodInfo finishEverything, finished, fireTaskListCallbacks;
    private static FieldInfo processing;
    private static ManualLogSource log;

    internal static void Initialize(Harmony harmony, ManualLogSource logger)
    {
        log = logger;
        Install("readiness", () => harmony.Patch(Method(typeof(SpellController), "IsCardBusy", typeof(bool), typeof(Card)),
            postfix: new HarmonyMethod(typeof(NativeAttackGuard), nameof(AfterIsCardBusy))));
        Install("death-visual", () => harmony.Patch(Method(typeof(AttackSpellController), "ActivateSpellDeathState", typeof(void), typeof(Card)),
            prefix: new HarmonyMethod(typeof(NativeAttackGuard), nameof(BeforeDeathVisual))));
        Install("release", () =>
        {
            finishEverything = Method(typeof(AttackSpellController), "FinishEverything", typeof(void));
            finished = Method(typeof(SpellController), "OnFinished", typeof(void));
            fireTaskListCallbacks = Method(typeof(SpellController), "FireFinishedTaskListCallbacks", typeof(void));
            processing = AccessTools.Field(typeof(SpellController), "m_processingTaskList");
            if (processing?.FieldType != typeof(bool)) throw new MissingFieldException(typeof(SpellController).Name, "m_processingTaskList");
            // Last: NativeFxTelemetry's finalizer on the same method must still see the exception and write its FX_GAP.
            harmony.Patch(Method(typeof(AttackSpellController), "OnProcessTaskList", typeof(void)),
                finalizer: new HarmonyMethod(typeof(NativeAttackGuard), nameof(AfterProcessTaskList)) { priority = Priority.Last });
        });
    }

    private static void Install(string guard, Action patch)
    {
        try { patch(); }
        catch (Exception error) { log?.LogWarning("ATTACK_GUARD_INSTALL_FAILED guard=" + guard + " " + error); }
    }

    private static MethodInfo Method(Type type, string name, Type result, params Type[] args)
    {
        var method = AccessTools.DeclaredMethod(type, name, args);
        return method?.ReturnType == result ? method : throw new MissingMethodException(type.Name, name);
    }

    // In play for the rules, but its card has not been moved to the board yet, so it has no actor: still loading. Bounded: a
    // move that never comes must not turn into the freeze this prevents.
    private static void AfterIsCardBusy(SpellController __instance, Card __0, ref bool __result)
    {
        if (__result || !(__instance is AttackSpellController) || __0 == null || !ClientBridge.OwnsLiveMatch) return;
        try
        {
            if (__0.GetActor() != null || __0.GetZone() != null || __0.GetEntity()?.GetZone() != TAG_ZONE.PLAY) return;
            var wait = waits.GetValue(__instance, _ => new ActorWait());
            if (wait.Clock.Elapsed.TotalSeconds < MaxActorWaitSeconds) { __result = true; return; }
            if (wait.Expired) return;
            wait.Expired = true;
            log?.LogWarning("ATTACK_ACTOR_WAIT_EXPIRED match=" + ClientBridge.DiagnosticMatchId + " card=" + __0.GetEntity().GetCardId());
        }
        catch (Exception error) { log?.LogWarning("ATTACK_ACTOR_WAIT_FAILED " + error.Message); }
    }

    // The native method uses the card's actor without a check. With no actor there is no visual to end.
    private static bool BeforeDeathVisual(AttackSpellController __instance, Card __0)
    {
        if (!ClientBridge.OwnsLiveMatch) return true;
        var card = __0 == null ? __instance.GetSource() : __0;
        return card == null || card.GetActor() != null;
    }

    private static Exception AfterProcessTaskList(AttackSpellController __instance, Exception __exception)
    {
        if (__exception == null || !ClientBridge.OwnsLiveMatch) return __exception;
        string context = " match=" + ClientBridge.DiagnosticMatchId;
        try
        {
            var task = __instance.GetPowerTaskList();
            context += " task=" + task?.GetId() + " attacker=" + __instance.GetSource()?.GetEntity()?.GetCardId();
            bool released = Release(__instance);
            log?.LogWarning((released ? "ATTACK_RELEASED" : "ATTACK_RELEASE_FAILED") + context + " fault=" + BugMarkRules.OneLine(__exception.ToString()));
            return released ? null : __exception;
        }
        catch (Exception error)
        {
            log?.LogWarning("ATTACK_RELEASE_FAILED" + context + " error=" + error + " fault=" + __exception);
            return __exception;
        }
    }

    // Closes the attack as the client's own early exits do (FinishEverything), and by hand if that throws too. The task list
    // goes back to PowerProcessor, which then applies its damage and tags without the attack animation.
    internal static bool Release(AttackSpellController controller)
    {
        var source = controller.GetSource();
        var target = controller.GetTarget();
        Try("detach", () => NativeSpellWatchdog.DetachPresentation(controller));
        Try("tweens", () => { NativeSpellWatchdog.StopTweens(source); NativeSpellWatchdog.StopTweens(target); });
        if (target != null) Try("target", () => { target.SetDoNotSort(false); target.GetZone()?.UpdateLayout(); });
        if (controller.IsProcessingTaskList()) Try("finish", () => finishEverything.Invoke(controller, null));
        if (controller.IsProcessingTaskList())
        {
            // What SpellController.OnFinishedTaskList and OnFinished do, without the attack's own cleanup that just threw.
            Try("unblock", () => GameState.Get()?.RemoveServerBlockingSpellController(controller));
            processing.SetValue(controller, false);
            Try("task-list", () => fireTaskListCallbacks.Invoke(controller, null));
            Try("finished", () => finished.Invoke(controller, null));
        }
        return !controller.IsProcessingTaskList();
    }

    private static void Try(string step, Action action)
    {
        try { action(); }
        catch (Exception error)
        {
            var cause = error is TargetInvocationException && error.InnerException != null ? error.InnerException : error;
            log?.LogWarning("ATTACK_RELEASE_STEP step=" + step + " " + BugMarkRules.OneLine(cause.ToString()));
        }
    }
}
