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
        private static void Nathria(Remix2019Registrar R)
        {
            R.Card(77308, "REV_251", Rattle((game, me, source, target) =>
            {
                var foes = Foes(me);
                if (foes.Length > 0) Pick(game, foes).Destroy();
            }));
            R.Card(77491, "REV_308", Cry((game, me, source, target) => Random(game, me, source, c => IsMinion(c) && c.Cost == 2)));
            R.Card(75876, "REV_901", Cry((game, me, source, target) =>
            {
                if (!RemixIf.ControlLocation(source)) return;
                Discover(game, me, source, me.DeckZone.Select(c => c.Card)
                    .Distinct(SabberStoneCore.Identity.CardIdentity.Comparer).ToArray());
            }), RemixKit.GlowsWhen(RemixIf.ControlLocation));
        }
    }
}
