using System;
using SabberStoneCore.Enchants;
using SabberStoneCore.Enums;
using SabberStoneCore.Model;
using SabberStoneCore.Model.Entities;
using SabberStoneCore.Triggers;
using static SabberStoneCore.CardSets.Client.Sets.RemixKit;

namespace SabberStoneCore.CardSets.Client.Sets
{
    // Trail Mix: two Mana Crystals on the next turn only.
    internal static class RemixTrailMix
    {
        internal static void Apply(Action<int, string, Action<Card>> register)
        {
            var R = new Remix2019Registrar(register);
            R.Card(105795, "VAC_508", new Power { PowerTask = Run((game, controller, source, target, stack) =>
                Enchant(game, source, "VAC_508e", controller.Hero)) });
            R.Token(105796, "VAC_508e", new Power { Trigger = new Trigger(TriggerType.TURN_START)
            {
                TriggerSource = TriggerSource.FRIENDLY,
                SingleTask = Run((game, controller, source, target, stack) =>
                {
                    controller.TemporaryMana += 2;
                    (source as Enchantment)?.Remove();
                })
            } });
        }
    }
}
