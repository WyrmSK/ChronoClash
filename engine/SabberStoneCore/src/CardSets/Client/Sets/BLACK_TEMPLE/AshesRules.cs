using System.Linq;
using SabberStoneCore.Model.Entities;

namespace SabberStoneCore.Actions
{
    // Remix: rules of Ashes of Outland cards that the damage step has to ask about.
    internal static class AshesRules
    {
        // Mo'arg Artificer: each one on either board doubles the damage minions take from spells.
        internal static int SpellDamage(Minion minion, IPlayable source, int damage)
        {
            if (minion == null || !(source is Spell) || damage <= 0) return damage;
            var game = minion.Game;
            int artificers = game.Player1.BoardZone.Interactable.Concat(game.Player2.BoardZone.Interactable)
                .Count(m => m.Card.Id == "BT_733" && !m.IsSilenced);
            for (int i = 0; i < artificers; i++) damage = DamageArithmetic.Add(damage, damage);
            return damage;
        }
    }
}
