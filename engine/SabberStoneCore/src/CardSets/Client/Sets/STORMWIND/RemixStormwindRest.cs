using System;
using System.Linq;
using SabberStoneCore.Actions;
using SabberStoneCore.Auras;
using SabberStoneCore.Enchants;
using SabberStoneCore.Enums;
using SabberStoneCore.Model;
using SabberStoneCore.Model.Entities;
using SabberStoneCore.Tasks;
using SabberStoneCore.Tasks.SimpleTasks;
using SabberStoneCore.Triggers;
using static SabberStoneCore.CardSets.Client.Sets.RemixKit;

namespace SabberStoneCore.CardSets.Client.Sets
{
    internal static partial class RemixRest
    {
        private static void Stormwind(Remix2019Registrar R)
        {
            R.Card(64546, "SW_047", When(TriggerType.LOSE_DIVINE_SHIELD, TriggerSource.FRIENDLY, (game, me, source, target) =>
            {
                var held = me.HandZone.Where(c => c is Minion).ToArray();
                if (held.Length > 0) Buff(game, source, Pick(game, held), 5, 5);
            }));
            R.Card(64720, "SW_072", Cry((game, me, source, target) => me.Opponent.Hero.Weapon?.Destroy()));
        }
    }
}
