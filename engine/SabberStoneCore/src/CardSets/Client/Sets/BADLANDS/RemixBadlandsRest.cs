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
        private static void Badlands(Remix2019Registrar R)
        {
            R.Card(100062, "WW_329", Cry((game, me, source, target) =>
            {
                foreach (var held in me.HandZone.Where(c => c is Minion && c.Card[GameTag.TAUNT] == 1).ToArray())
                    Buff(game, source, held, 2, 2);
            }));
            R.Card(100284, "WW_344", Rattle((game, me, source, target) => Draw(game, me, c => School(c.Card, Holy))));
            R.Card(101264, "WW_367", Rattle((game, me, source, target) =>
            {
                foreach (var card in me.HandZone.Concat(me.DeckZone).Where(c => c is Minion && c.Card[GameTag.TAUNT] == 1).ToArray())
                    Buff(game, source, card, 1, 1);
            }));
            R.Card(101969, "WW_434", Cry((game, me, source, target) =>
            {
                if (target is ICharacter struck && KeywordRules.Quickdraw(source)) Damage(source, struck, 6);
            }), AimsPowered(Aim(PlayReq.REQ_TARGET_IF_AVAILABLE, PlayReq.REQ_NONSELF_TARGET)));
            R.Card(101051, "WW_819", Cry((game, me, source, target) =>
            {
                if (!RemixIf.HoldingDragon(source) || me.BaseMana >= 10) return;
                me.BaseMana++;
                me.UsedMana++;
            }), RemixKit.GlowsWhen(RemixIf.HoldingDragon));
            R.Card(101052, "WW_820", Cry((game, me, source, target) =>
            {
                if (target is Minion struck && Holding(me, source, Race.DRAGON)) Damage(source, struck, 5);
            }), Aim(PlayReq.REQ_TARGET_IF_AVAILABLE_AND_DRAGON_IN_HAND, PlayReq.REQ_MINION_TARGET, PlayReq.REQ_ENEMY_TARGET));
            R.Card(101978, "WW_826", Cry((game, me, source, target) =>
            {
                if (RemixIf.HoldingDragon(source)) me.UsedMana = Math.Max(0, me.UsedMana - 4);
            }), RemixKit.GlowsWhen(RemixIf.HoldingDragon));
            R.Card(102162, "DEEP_006", new Power(), card => card.Tags[BonusEffects.Elusive] = 1);
        }
    }
}
