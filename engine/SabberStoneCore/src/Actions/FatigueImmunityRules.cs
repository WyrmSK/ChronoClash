using System.Collections.Generic;
using System.Linq;
using SabberStoneCore.Model;
using SabberStoneCore.Model.Entities;

namespace SabberStoneCore.Actions
{
    // "You are Immune to Fatigue" (Dalaran Heist's Elixir of Vim): a player enchantment registered here makes a draw from its
    // owner's empty deck draw nothing, with no Fatigue damage and no Fatigue counter step. A registry, not a Card property, so
    // card-definition snapshots stay unchanged (as PermanentStealthRules).
    public static class FatigueImmunityRules
    {
        private static readonly HashSet<int> PlayerEnchantments = new HashSet<int>();

        internal static void Mark(Card playerEnchantment) => PlayerEnchantments.Add(playerEnchantment.AssetId);

        public static bool Immune(Controller controller) => PlayerEnchantments.Count > 0
            && controller.AppliedEnchantments?.Any(e => PlayerEnchantments.Contains(e.Card.AssetId)) == true;
    }
}
