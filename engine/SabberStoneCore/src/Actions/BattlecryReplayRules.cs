using System;
using System.Linq;
using SabberStoneCore.Enums;
using SabberStoneCore.Model;
using SabberStoneCore.Model.Entities;

namespace SabberStoneCore.Actions
{
    /// <summary>
    /// A friendly minion's Battlecry triggered again where it stands, with no player choice (the remix's War Echoes and
    /// Battle Echo relics, RemixTreasures). It follows the engine's rule for Battlecries nobody chooses for (automatic plays,
    /// AutoPlayRules, and Shudderwock's replays): a random legal target, never the minion itself; a Battlecry that must have a
    /// target and has none is skipped; one whose target is optional resolves with none; any choice it opens (Discover, a
    /// decision Battlecry) is picked at random. A Battle Totem does not double it (the totem doubles played Battlecries). Deaths
    /// resolve with the caller's (a summon or play that triggered it): it may run inside death processing, as a Reborn does.
    /// </summary>
    public static class BattlecryReplayRules
    {
        /// <summary>Whether the minion is a body whose Battlecry can be triggered now.</summary>
        public static bool CanReplay(Minion minion) =>
            minion != null && minion.HasBattleCry && minion.Power?.PowerTask != null && minion.Zone == minion.Controller.BoardZone
            && !minion.ToBeDestroyed && !minion.IsSilenced && minion.Game.State != State.COMPLETE;

        private const string ReplayPulse = "ReuseFX_Generic_BuffImpact_Musical_Super:b7310b6694c808d4387ea674579bdf81";

        /// <summary>Triggers the minion's Battlecry once; false when it could not (see the class rule).</summary>
        public static bool Replay(Minion minion, IEntity source)
        {
            if (!CanReplay(minion)) return false;
            var c = minion.Controller; var game = c.Game;
            // A pending decision belongs to the player; nothing resolves over it.
            if (game.Resolution.HasSuspendedEffect) return false;
            var legal = minion.ValidPlayTargets.Where(t => t != minion && minion.IsValidPlayTarget(t)).ToArray();
            ICharacter target = legal.Length == 0 ? null : legal[game.Random.Next(legal.Length)];
            if (target == null && minion.Card.MustHaveTargetToPlay) return false;
            // remix 8.74: which minion repeats its Battlecry is shown on it; the effect itself can be out of sight (a card put into a deck).
            if (game.History) using (game.PowerHistory.Cue(ReplayPulse, c.Hero, minion)) { }
            int automatic = c[Generic.AutomaticDecisionTag];
            var pending = c.Choice;
            c[Generic.AutomaticDecisionTag] = 1; c.Choice = null;
            if (target != null) minion.CardTarget = target.Id;
            game.TaskQueue.StartEvent();
            try
            {
                minion.ActivateTask(PowerActivation.POWER, target);
                game.ProcessTasks();
                while (c.Choice != null && game.State != State.COMPLETE)
                    Generic.ChoicePick(c, game, c.Choice.Choices.Choose(game.Random));
                return true;
            }
            finally
            {
                game.TaskQueue.EndEvent();
                c.Choice = pending; c[Generic.AutomaticDecisionTag] = automatic;
            }
        }
    }
}
