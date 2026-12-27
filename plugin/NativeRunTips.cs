#if ENGINE_SOURCE
using System;
using System.Linq;
using BepInEx.Configuration;
using BepInEx.Logging;
using SabberStoneCore.Actions;
using UnityEngine;

// remix 9.16: the innkeeper's tips (RunTipRules), in the client's own quote, bottom left. One at a time, never over a click, and only
// once the screen (or the board) has been still a moment. [Remix] InnkeeperTipsSeen keeps the ones told; turning the option back on
// empties it, so they are told again.
internal static class NativeRunTips
{
    internal const string OptionId = "options.innkeeperTips", OptionObject = "SoloStoneInnkeeperTipsCheckbox", OptionLabel = "Innkeeper Tips";
    private const float Still = 1.5f, Shown = 8f, Between = 2f, Look = .5f, StillAfterNews = .2f;

    private static ManualLogSource log;
    private static ConfigEntry<bool> enabled;
    private static ConfigEntry<string> seen;
    private static CheckBox checkbox;
    private static float nextLook, stillSince, quietUntil;
    // A run was seen under way this session: its end is news.
    private static bool underWay;
    private static bool failed;

    /// <summary>The innkeeper has yet to tell this one.</summary>
    internal static bool Awaits(string id) => On && id != null && !RunTipRules.Seen(seen.Value, id);

    // What just joined you was told by its own balloon, with the screen already still.
    private static bool AfterNews => NativeCompanions.Told && Awaits(RunTipRules.Companion) || NativeReinforcements.Told && Awaits(RunTipRules.Reinforcement);

    private static bool On => enabled != null && enabled.Value && !failed;

    internal static void Install(ManualLogSource logger, ConfigFile config)
    {
        log = logger;
        enabled = config.Bind("Remix", "InnkeeperTips", true,
            "In a Dungeon Run, the innkeeper explains some things the first time they happen. Also in the game's options: Innkeeper Tips. Turning it on again repeats them all.");
        seen = config.Bind("Remix", "InnkeeperTipsSeen", "", "The innkeeper's tips already told. Empty: none.");
    }

    // The options' row, built once (NativeOptionsPanels); it stays for the session.
    internal static void Attach(CheckBox box)
    {
        if (enabled == null) throw new InvalidOperationException("the innkeeper's tips are not installed");
        box.AddEventListener(UIEventType.RELEASE, _ => {
            try
            {
                if (box.IsChecked() && !enabled.Value) seen.Value = "";
                enabled.Value = box.IsChecked();
                log.LogInfo("RUN_TIPS option on=" + enabled.Value);
            }
            catch (Exception error) { log.LogWarning("RUN_TIPS option not saved: " + error.Message); }
            box.SetChecked(enabled.Value);
        });
        checkbox = box;
        box.SetChecked(enabled.Value);
    }

    internal static void Sync() { if (checkbox != null && enabled != null) checkbox.SetChecked(enabled.Value); }

    internal static void Tick()
    {
        float time = Time.realtimeSinceStartup;
        if (!On || time < nextLook) return;
        nextLook = time + Look;
        try
        {
            RunDefinition definition = NativeRunModes.Current;
            RunState run = definition == null || NativeRunVisitTest.Active ? null : LocalLadder.Profile?.RunOf(definition);
            if (run == null) { underWay = false; return; }
            if (run.Status == RunStatus.Active || run.Remix.RevivePending) underWay = true;

            SceneMgr scene = SceneMgr.IsInitialized() ? SceneMgr.Get() : null;
            bool fight = scene != null && scene.GetMode() == SceneMgr.Mode.GAMEPLAY;
            bool still = scene != null && !scene.IsTransitioning() && scene.IsSceneLoaded() && (!fight || ClientBridge.BoardSettled());
            if (!still) { stillSince = 0; return; }
            if (stillSince == 0) stillSince = time;
            if (time - stillSince < (AfterNews ? StillAfterNews : Still) || time < quietUntil || NativeCompanions.Telling) return;

            string due = RunTipRules.Due(seen.Value, id => Now(id, definition, run, fight));
            if (due == null) return;
            Notification tip = NotificationManager.Get()?.CreateInnkeeperQuote(UserAttentionBlocker.NONE, RunTipRules.Text(due, LocalNativeText.ClientLocale()), "", Shown);
            if (tip == null) return;
            // Inside what is seen of the map (at 3440x1440 the corner is behind the box's frame), and readable.
            string moved = NativeRunMapCounters.Place(tip, NativeCompanions.SmallQuote);
            quietUntil = time + Shown + Between;
            NativeRunBalloon.Told(tip, () => quietUntil = Time.realtimeSinceStartup + Between, log);
            seen.Value = RunTipRules.WithSeen(seen.Value, due);
            log.LogInfo("RUN_TIPS told " + due + "; balloon " + moved);
        }
        catch (Exception error) { failed = true; log.LogWarning("RUN_TIPS off for this session: " + error); }
    }

    private static bool Now(string id, RunDefinition definition, RunState run, bool fight)
    {
        if (id == RunTipRules.ChronoMine || id == RunTipRules.ChronoBoss)
            return fight && NativeRunModes.FightGame is { } game && RunChronoRules.UsedBy(id == RunTipRules.ChronoMine ? game.Player1 : game.Player2) >= 0;
        if (fight) return false;
        bool active = run.Status == RunStatus.Active;
        switch (id)
        {
            case RunTipRules.Companion: return NativeCompanions.Told;
            case RunTipRules.Reinforcement: return NativeReinforcements.Told;
            case RunTipRules.RunOver: return underWay && !active && !run.Remix.RevivePending;
            case RunTipRules.Defeat: return NativeRunModes.OnRunScreen && NativeRunModes.RunEngineOf(definition).CanRevive(run);
            case RunTipRules.Lab: return active && NativeRunModes.OnRunScreen && NativeRunVisitKit.OnVisit && run.Remix.Shop is { Lab: true } shop && RunShopTabs.IsLab(shop.Tab);
            case RunTipRules.EliteWon: return active && NativeRunModes.OnRunScreen && NativeRunModes.RunEngineOf(definition).AfterEnhancedWin(run);
            case RunTipRules.FinalBoss: return active && NativeRunMapProbe.RunMapOpen && run.BossesDefeated == definition.Rounds.Count - 1;
            case RunTipRules.EliteAhead:
                if (!active || !NativeRunMapProbe.RunMapOpen) return false;
                RunEngine engine = NativeRunModes.RunEngineOf(definition);
                RunMapLayout layout = engine.MapLayout(run);
                return layout.Nodes.Any(n => n.Kind == RunMapKind.Enhanced && engine.MapState(run, layout, n) == RunMapNodeState.Unlocked);
            default: return false;
        }
    }
}
#endif
