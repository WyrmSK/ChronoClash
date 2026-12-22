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
        private static void Perils(Remix2019Registrar R)
        {
            R.Card(110850, "WORK_032", Cry((game, me, source, target) =>
            {
                if (RemixIf.HeroDamagedThisTurn(source))
                    Summon(game, me, source, ((IPlayable)source).Card);
            }), RemixKit.GlowsWhen(RemixIf.HeroDamagedThisTurn));
        }
    }
}
