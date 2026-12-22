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
        private static void Barrens(Remix2019Registrar R)
        {
            R.Card(62874, "BAR_310", Rattle((game, me, source, target) =>
            {
                foreach (var ally in Mine(me).Cast<ICharacter>().Append(me.Hero)) ally.TakeHeal((IPlayable)source, 8);
            }));
            R.Card(63461, "BAR_551", Cry((game, me, source, target) =>
            {
                for (int cost = 1; cost <= 3; cost++)
                {
                    int exact = cost;
                    Draw(game, me, c => c is Spell && c.Card.Cost == exact);
                }
            }));
            R.Card(63251, "BAR_744", AfterSpell(c => School(c, Holy), (game, me, source, target) =>
            {
                var friends = Mine(me).Where(m => m.Health > 0).ToArray();
                if (friends.Length > 0) Buff(game, source, Pick(game, friends), 0, 2);
            }));
            R.Card(62933, "BAR_878", AfterSpell(c => School(c, Holy), (game, me, source, target) =>
                Summon(game, me, source, Cards.FromId("BAR_878t"))));
        }
    }
}
