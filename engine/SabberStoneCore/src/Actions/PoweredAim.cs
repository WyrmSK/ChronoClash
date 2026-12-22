using System.Collections.Concurrent;
using SabberStoneCore.Model;
using SabberStoneCore.Model.Entities;

namespace SabberStoneCore.Actions
{
    /// <summary>
    /// Cards that take a target only while their condition holds ("If you control another Murloc, deal 2 damage", a Battlecry that is
    /// all Quickdraw), or only while it does not ("Quickdraw: To all enemies instead"). The condition is the one the card glows for
    /// (PoweredUp), so the glow, the arrow and the effect never disagree. Static, and outside the Model namespace, whose types a snapshot numbers.
    /// </summary>
    internal static class PoweredAim
    {
        private static readonly ConcurrentDictionary<string, bool> Rules = new();

        internal static void Register(Card card, bool whilePowered) => Rules[card.Id] = whilePowered;

        /// <summary>Whether this card asks for no target as it stands.</summary>
        internal static bool Dropped(IPlayable entity)
        {
            for (var c = entity.Card; c != null; c = c.BehaviourSource)
                if (Rules.TryGetValue(c.Id, out bool whilePowered)) return PoweredUp.Holds(entity) != whilePowered;
            return false;
        }
    }
}
