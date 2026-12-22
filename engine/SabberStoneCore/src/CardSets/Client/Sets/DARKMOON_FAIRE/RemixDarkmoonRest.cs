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
        private static void Darkmoon(Remix2019Registrar R)
        {
            R.Card(61622, "DMF_067", Both((game, me, source, target) =>
            {
                Generic.Draw(me);
                Generic.Draw(me.Opponent);
            }));
            R.Card(61235, "DMF_520", When(TriggerType.AFTER_SUMMON, TriggerSource.FRIENDLY, (game, me, source, target) =>
            {
                if (target is Minion recruit && recruit != source && recruit.IsRush)
                    Buff(game, source, recruit, 2, 0);
            }));
            R.Card(61252, "DMF_528", new Power { Aura = new AdaptiveCostEffect(p => p.Controller.BoardZone.Interactable
                .SelectMany(m => m.Card.Races).Where(r => r != Race.INVALID).Distinct().Count()) });
            R.Keep(61428, "DMF_532");
        }
    }
}
