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
        private static void Galakrond(Remix2019Registrar R)
        {
            R.Card(56089, "YOD_014", Cry((game, me, source, target) =>
            {
                if (target is Minion doomed) Damage(source, doomed, doomed.AttackDamage);
            }), Aim(PlayReq.REQ_TARGET_IF_AVAILABLE, PlayReq.REQ_MINION_TARGET, PlayReq.REQ_NONSELF_TARGET));
            R.Card(56112, "YOD_026", Rattle((game, me, source, target) =>
            {
                var friends = Mine(me).Where(m => m != source && m.Health > 0).ToArray();
                if (source is Minion servant && friends.Length > 0) Buff(game, source, Pick(game, friends), servant.AttackDamage, 0);
            }));
            R.Card(56239, "YOD_036", Cry((game, me, source, target) =>
            {
                var foes = Foes(me);
                if (RemixIf.HoldingDragon(source) && foes.Length > 0) Pick(game, foes).Destroy();
            }), RemixKit.GlowsWhen(RemixIf.HoldingDragon));
            R.Card(56438, "YOD_043", Cry((game, me, source, target) =>
            {
                foreach (var murloc in Mine(me).Where(m => m != source && m.IsRace(Race.MURLOC))) murloc.HasDivineShield = true;
            }));
            R.Card(61972, "YOP_034", EndOfTurn((game, me, source, target) => HitRandom(game, source, Foes(me), 10)));
        }
    }
}
