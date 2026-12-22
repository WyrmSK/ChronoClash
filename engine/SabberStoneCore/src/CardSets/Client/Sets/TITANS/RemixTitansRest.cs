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
        private static void Titans(Remix2019Registrar R)
        {
            R.Card(100984, "TTN_907", EndOfTurn((game, me, source, target) =>
            {
                if (!(source is Minion serpent) || serpent.NumAttacksThisTurn > 0) return;
                Generic.Draw(me);
                Generic.Draw(me);
            }));
        }
    }
}
