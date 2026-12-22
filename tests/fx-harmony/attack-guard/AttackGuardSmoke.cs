using System;
using System.Collections.Generic;
using System.Linq;
using System.Runtime.CompilerServices;
using HarmonyLib;

// The production plugin/NativeAttackGuard.cs, patched by the real Harmony library onto doubles that keep the client's order of
// events: a controller is busy while its card loads, OnProcessTaskList gives up on an attacker with no actor through
// FinishEverything, and FinishEverything touches the actor before it hands the task list back.
public static class AttackGuardSmokeEntry { public static void Run() => AttackGuardSmoke.Run(); }

internal static class AttackGuardSmoke
{
    private static void Check(bool value, string name) { if (!value) throw new Exception(name); }

    internal static void Run()
    {
        var log = new BepInEx.Logging.ManualLogSource();
        var harmony = new Harmony("solostone.attack-guard-smoke");
        // As NativeFxTelemetry: an observer on the same method, installed at normal priority.
        harmony.Patch(AccessTools.Method(typeof(AttackSpellController), "OnProcessTaskList"),
            finalizer: new HarmonyMethod(typeof(AttackGuardSmoke), nameof(Observe)));

        // Befuddled Summoner's freeze, as the client does it alone.
        var frozen = Attack(new Card());
        Check(Throws(() => frozen.Process()) && frozen.IsProcessingTaskList() && frozen.TaskListsReturned == 0,
            "without the guard an attacker with no actor leaves the task list open");
        GameState.Reset();

        NativeAttackGuard.Initialize(harmony, log);
        Check(log.Lines.Count == 0, "every guard installed: " + string.Join(" | ", log.Lines));

        // The attack waits for the new minion's move to the board, then plays.
        var card = new Card();
        var waiting = Attack(card);
        Check(waiting.Busy(card), "an attacker in play whose card has not reached the board is still loading");
        card.Zone = new Zone(); card.Actor = new Actor();
        Check(!waiting.Busy(card), "the attack starts once its attacker has an actor on the board");
        waiting.Process();
        Check(waiting.Launched && waiting.IsProcessingTaskList(), "a ready attacker attacks natively");
        GameState.Reset();

        // The wait is only for an attacker the rules have in play, and only for attacks.
        Check(!Attack(card).Busy(new Card { Entity = new Entity { TagZone = TAG_ZONE.GRAVEYARD } }), "a card that left play is not waited for");
        Check(!new SpellController().Busy(new Card()), "other controllers keep the client's own readiness check");
        ClientBridge.OwnsLiveMatch = false;
        Check(!Attack(new Card()).Busy(new Card()), "a match that is not ours is left alone");
        ClientBridge.OwnsLiveMatch = true;
        GameState.Reset();

        // No actor at all: the attack ends without its visual, natively.
        var bare = Attack(new Card());
        bare.Process();
        CheckClosed(bare, "an attacker with no actor");
        Check(log.Lines.Count == 0, "and nothing had to be released");

        // Any other exception: the attack is released, and the observer still saw it.
        observed = null;
        var broken = Attack(new Card { Actor = new Actor(), Zone = new Zone() });
        broken.Fault = new InvalidOperationException("first fault");
        broken.Process();
        CheckClosed(broken, "an attack that throws");
        Check(observed?.Message == "first fault", "the telemetry finalizer still sees the exception");
        Check(log.Lines.Count == 1 && log.Lines[0].StartsWith("ATTACK_RELEASED match=run:1 task=121 attacker=BE_196")
            && log.Lines[0].Contains("first fault") && log.Lines[0].Contains("OnProcessTaskList") && !log.Lines[0].Contains("\n"),
            "one line names the attack, the fault and its stack: " + string.Join(" | ", log.Lines));

        // Even when the client's own clean-up throws as well.
        log.Lines.Clear();
        var worse = Attack(new Card { Actor = new Actor(), Zone = new Zone() });
        worse.Fault = new InvalidOperationException("first fault"); worse.CleanupFault = new InvalidOperationException("cleanup fault");
        worse.Process();
        CheckClosed(worse, "an attack whose clean-up throws too");
        Check(log.Lines.Any(l => l.Contains("step=finish") && l.Contains("cleanup fault")) && log.Lines.Last().StartsWith("ATTACK_RELEASED"),
            "the failed step is logged: " + string.Join(" | ", log.Lines));

        ClientBridge.OwnsLiveMatch = false;
        var other = Attack(new Card { Actor = new Actor(), Zone = new Zone() });
        other.Fault = new InvalidOperationException("not ours");
        Check(Throws(() => other.Process()) && other.IsProcessingTaskList(), "another match's exception is not swallowed");
        ClientBridge.OwnsLiveMatch = true;
        GameState.Reset();
        Console.WriteLine("PASS an attack waits for its attacker's actor, and one that throws returns its task list exactly once");
    }

    private static Exception observed;
    private static void Observe(Exception __exception) { if (__exception != null) observed = __exception; }

    private static bool Throws(Action action) { try { action(); return false; } catch (Exception) { return true; } }

    private static void CheckClosed(AttackSpellController attack, string name) =>
        Check(!attack.IsProcessingTaskList() && attack.TaskListsReturned == 1 && attack.Finishes == 1 && GameState.Get().Blocking.Count == 0,
            name + " returns its task list once, finishes once and unblocks the queue");

    private static AttackSpellController Attack(Card source)
    {
        var attack = new AttackSpellController { Source = source, Target = new Card { Actor = new Actor(), Zone = new Zone() } };
        attack.Begin();
        return attack;
    }
}

internal enum TAG_ZONE { INVALID, PLAY, DECK, HAND, GRAVEYARD }
internal sealed class Actor { internal void ActivateSpellDeathState() { } }
internal sealed class Zone { internal void UpdateLayout() { } }
internal sealed class Entity
{
    internal TAG_ZONE TagZone = TAG_ZONE.PLAY;
    internal TAG_ZONE GetZone() => TagZone;
    internal string GetCardId() => "BE_196";
}
internal sealed class Card
{
    internal Actor Actor; internal Zone Zone; internal Entity Entity = new Entity();
    internal Actor GetActor() => Actor;
    internal Zone GetZone() => Zone;
    internal Entity GetEntity() => Entity;
    internal void SetDoNotSort(bool on) { }
}
internal sealed class PowerTaskList { internal int GetId() => 121; }
internal sealed class GameState
{
    private static GameState current = new GameState();
    internal readonly List<SpellController> Blocking = new List<SpellController>();
    internal static GameState Get() => current;
    internal static void Reset() => current = new GameState();
    internal bool RemoveServerBlockingSpellController(SpellController controller) => Blocking.Remove(controller);
}
internal class SpellController
{
    protected bool m_processingTaskList;
    private bool m_pendingFinish;
    internal int TaskListsReturned, Finishes;
    internal void Begin() { m_processingTaskList = true; GameState.Get().Blocking.Add(this); }
    internal bool IsProcessingTaskList() => m_processingTaskList;
    internal PowerTaskList GetPowerTaskList() => new PowerTaskList();
    internal bool Busy(Card card) => IsCardBusy(card);
    internal void Process() => OnProcessTaskList();
    [MethodImpl(MethodImplOptions.NoInlining)] protected bool IsCardBusy(Card card) => card == null;
    protected virtual void OnProcessTaskList() { OnFinishedTaskList(); OnFinished(); }
    protected virtual void OnFinishedTaskList()
    {
        GameState.Get().RemoveServerBlockingSpellController(this);
        m_processingTaskList = false;
        FireFinishedTaskListCallbacks();
        if (m_pendingFinish) { m_pendingFinish = false; OnFinished(); }
    }
    protected virtual void OnFinished() { if (m_processingTaskList) m_pendingFinish = true; else Finishes++; }
    private void FireFinishedTaskListCallbacks() => TaskListsReturned++;
}
internal sealed class AttackSpellController : SpellController
{
    internal Card Source, Target;
    internal Exception Fault, CleanupFault;
    internal bool Launched;
    internal Card GetSource() => Source;
    internal Card GetTarget() => Target;
    protected override void OnProcessTaskList()
    {
        if (Source.GetActor() == null) { FinishEverything(); return; }
        if (Fault != null) throw Fault;
        Launched = true;
    }
    [MethodImpl(MethodImplOptions.NoInlining)] private void ActivateSpellDeathState(Card source) => (source ?? GetSource()).GetActor().ActivateSpellDeathState();
    [MethodImpl(MethodImplOptions.NoInlining)] private void FinishEverything()
    {
        if (CleanupFault != null) throw CleanupFault;
        ActivateSpellDeathState(null); OnFinishedTaskList(); OnFinished();
    }
}
internal static class ClientBridge { internal static bool OwnsLiveMatch = true; internal const string DiagnosticMatchId = "run:1"; }
internal static class NativeSpellWatchdog
{
    internal static void DetachPresentation(SpellController controller) { }
    internal static void StopTweens(Card card) { }
}
namespace BepInEx.Logging
{
    internal sealed class ManualLogSource { internal readonly List<string> Lines = new List<string>(); internal void LogWarning(object line) => Lines.Add(line.ToString()); }
}
