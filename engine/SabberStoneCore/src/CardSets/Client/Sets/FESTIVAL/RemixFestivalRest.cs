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
        private static void Festival(Remix2019Registrar R)
        {
            R.Card(91080, "ETC_088", Cry((game, me, source, target) =>
            {
                var spells = Remix2019.Pool(game, source, c => IsSpell(c) && (c.Class == me.HeroClass || c.Class == CardClass.NEUTRAL));
                bool finale = KeywordRules.Finale(me);
                Discover(game, me, source, spells);
                if (finale) Discover(game, me, source, spells);
            }));
            R.Card(91659, "ETC_099", Cry((game, me, source, target) =>
            {
                if (KeywordRules.Finale(me) && target is Minion doomed) doomed.Destroy();
            }), Aim(PlayReq.REQ_TARGET_IF_AVAILABLE, PlayReq.REQ_MINION_TARGET, PlayReq.REQ_ENEMY_TARGET));
            R.Card(91872, "ETC_349", Rattle((game, me, source, target) => Random(game, me, source, c => IsMinion(c) && c.Cost == 5)));
            R.Card(95377, "JAM_021", new Power { ComboTask = Do((game, me, source, target) =>
            {
                if (source is Minion wonder) wonder.Poisonous = true;
            }) });
        }
    }
}
