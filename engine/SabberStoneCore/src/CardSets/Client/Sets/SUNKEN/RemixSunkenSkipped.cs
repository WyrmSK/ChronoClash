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
        private static void Sunken(Remix2019Registrar R)
        {
            R.Card(73906, "TSC_069", Cry((game, me, source, target) =>
            {
                if (!(target is Minion kin)) return;
                var races = kin.Card.Races.Where(r => r != Race.INVALID).ToArray();
                if (races.Length == 0) return;
                Discover(game, me, source, Remix2019.Pool(game, source, c => IsMinion(c) && races.Any(c.IsRace)));
            }), Aim(PlayReq.REQ_TARGET_IF_AVAILABLE, PlayReq.REQ_MINION_TARGET, PlayReq.REQ_FRIENDLY_TARGET,
                PlayReq.REQ_NONSELF_TARGET));
            R.Card(77208, "TSC_085", When(TriggerType.AFTER_ATTACK, TriggerSource.HERO, (game, me, source, target) =>
                Draw(game, me, c => c is Minion && c.Card.IsRace(Race.PIRATE))));
        }
    }
}
