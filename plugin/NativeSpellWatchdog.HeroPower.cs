using System.Collections.Generic;
using System.Linq;
using BepInEx.Logging;
using HarmonyLib;
using MiniJSON;
using UnityEngine;

// The hero power backstop (HeroPowerInputRules). The stall watchdogs only look at pending history; a hero power whose play
// effect never ends leaves the queue idle, so neither sees it. It watches every friendly Hero Power place (FriendlyHeroPowers).
internal static partial class NativeSpellWatchdog
{
    private sealed class StuckPower
    {
        internal double Since, LastStep;
        internal HeroPowerInputRules.Step Last;
    }
    private static readonly Dictionary<int, StuckPower> stuckPowers = new Dictionary<int, StuckPower>();
    private static bool heroPowerWarned;
    private static readonly System.Reflection.MethodInfo PlaySpell = AccessTools.Method(typeof(Card), "GetPlaySpell", new[] { typeof(int), typeof(bool) });

    private static void UpdateHeroPowers(GameState front, string matchId, double now, ManualLogSource log)
    {
        var processor = front?.GetPowerProcessor();
        var player = front?.GetFriendlySidePlayer();
        if (processor == null || player == null) { stuckPowers.Clear(); return; }
        bool queueIdle = processor.GetCurrentTaskList() == null && (processor.GetPowerQueue()?.Count ?? 0) == 0;
        bool selecting = front.IsInTargetMode() || front.IsInSubOptionMode() || front.IsInChoiceMode()
            || InputManager.Get()?.GetHeldCard() != null || ChoiceCardMgr.Get()?.HasChoices() == true
            || SceneMgr.Get()?.IsTransitioning() != false || front.IsMulliganBusy() || front.IsMulliganManagerActive();
        var seen = new HashSet<int>();
        foreach (var card in FriendlyHeroPowers(player))
        {
            var entity = card?.GetEntity();
            if (entity == null || !seen.Add(entity.GetEntityId())) continue;
            int id = entity.GetEntityId();
            bool inputOn = card.IsInputEnabled();
            // Spell's base type lives in an assembly the plugin does not reference: reach it as the other watchdogs do.
            object spell = inputOn ? null : PlaySpell?.Invoke(card, new object[] { 0, false });
            bool alive = spell != null && (Component)spell != null;
            string state = alive ? BlockingDiagnostics.Get(spell, "m_activeStateType")?.ToString() : null;
            bool active = state != null && !string.Equals(state, "NONE", System.StringComparison.OrdinalIgnoreCase);
            if (!HeroPowerInputRules.Stuck(queueIdle, selecting, front.IsGameOver(), Offered(front, entity), inputOn, active))
            {
                stuckPowers.Remove(id);
                continue;
            }
            if (!stuckPowers.TryGetValue(id, out var stuck)) stuckPowers[id] = stuck = new StuckPower { Since = now };
            var step = HeroPowerInputRules.Next(now - stuck.Since, now - stuck.LastStep, stuck.Last, active);
            if (step == HeroPowerInputRules.Step.None) continue;
            var detail = new JsonNode
            {
                ["matchId"] = matchId, ["card"] = entity.GetCardId(), ["entity"] = id, ["step"] = step.ToString(),
                ["stuckSeconds"] = now - stuck.Since,
                ["spell"] = alive ? ((Component)spell).name : null,
                ["prefab"] = alive ? NativeFxTelemetry.Prefab(spell) : null,
                ["spellState"] = state,
                ["fsmState"] = alive ? BlockingDiagnostics.Get(BlockingDiagnostics.Get(spell, "m_fsm"), "ActiveStateName")?.ToString() : null,
                ["utc"] = System.DateTime.UtcNow.ToString("o")
            };
            if (step == HeroPowerInputRules.Step.Cancel) card.DeactivatePlaySpell();
            else if (step == HeroPowerInputRules.Step.Deactivate)
            {
                // A spell type without Deactivate: the step counts as taken (logged with no method), so it is not retried forever.
                var deactivate = AccessTools.Method(spell.GetType(), "Deactivate", System.Type.EmptyTypes);
                if (deactivate != null) deactivate.Invoke(spell, null);
                else detail["spellState"] = state + " (no Deactivate)";
            }
            else card.SetInputEnabled(true);
            stuck.Last = step; stuck.LastStep = now;
            Record("HERO_POWER_INPUT_RELEASE", detail, log);
        }
        foreach (int gone in stuckPowers.Keys.Where(k => !seen.Contains(k)).ToList()) stuckPowers.Remove(gone);
    }

    // The engine's own offer, off the options packet. GameState.IsValidOption asks the card's input first (IsEntityInputEnabled), so it says no
    // of every locked power, and this backstop never released one until 0.1.2.
    private static bool Offered(GameState front, Entity entity) => !front.IsResponsePacketBlocked() && !entity.IsBusy()
        && front.GetOptionsPacket()?.List?.Any(option => option.Type == Network.Options.Option.OptionType.POWER
            && option.Main.ID == entity.GetEntityId() && option.Main.PlayErrorInfo.IsValid()) == true;

    // Every Hero Power place of the friendly side, not only the client's two: the remix adds one for the companion and one for the
    // reinforcement (NativeCompanions.AddZone, indexes 2 and 3), and the client locks those the same way. remix 9.22: the Beast
    // companion (DALA_BOSS_03px) acted once on turn 3 of run:4632 and never again; on turn 13 the engine offered it, but the card
    // neither glowed nor showed itself on hover, as a power whose input is off.
    private static IEnumerable<Card> FriendlyHeroPowers(Player player)
    {
        yield return player.GetHeroPowerCard();
        yield return player.GetHeroPowerCardWithIndex(1);
        var zones = ZoneMgr.Get()?.FindZonesOfType<ZoneHeroPower>(Player.Side.FRIENDLY);
        if (zones == null) yield break;
        foreach (ZoneHeroPower zone in zones)
            if (zone != null && zone.GetFirstCard() is Card card) yield return card;
    }
}
