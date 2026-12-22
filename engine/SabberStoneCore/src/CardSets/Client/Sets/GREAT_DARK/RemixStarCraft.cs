using System;
using System.Linq;
using SabberStoneCore.Actions;
using SabberStoneCore.Auras;
using SabberStoneCore.Enchants;
using SabberStoneCore.Enums;
using SabberStoneCore.Model;
using SabberStoneCore.Model.Entities;
using static SabberStoneCore.CardSets.Client.Sets.RemixKit;

namespace SabberStoneCore.CardSets.Client.Sets
{
    // Remix: the simpler cards of Heroes of StarCraft, the mini-set of The Great Dark Beyond.
    internal static partial class RemixGreatDark
    {

        private static void StarCraft(Remix2019Registrar R)
        {
            R.Card(112867, "SC_010", Cry((game, me, source, target) => Summon(game, me, source, ((IPlayable)source).Card)));
            R.Card(112859, "SC_008", Cry((game, me, source, target) =>
            {
                for (int i = 1 + Mine(me).Count(m => m != source && Zerg(m.Card)); i > 0; i--)
                {
                    var live = Foes(me).Cast<ICharacter>().Append(me.Opponent.Hero).Where(c => c.Health > 0).ToArray();
                    if (live.Length == 0) return;
                    Damage(source, Pick(game, live), 2);
                }
            }));
            R.Card(113576, "SC_015", Cry((game, me, source, target) =>
            {
                for (int i = 0; i < 2; i++) Draw(game, me, c => Zerg(c.Card), card => Cheaper(game, source, card, 1));
            }));
            R.Card(113733, "SC_783", Cry((game, me, source, target) =>
            {
                if (source is Minion ray && RemixIf.CostsZero(source)) Buff(game, source, ray, 2, 2);
            }), RemixKit.GlowsWhen(RemixIf.CostsZero));
            R.Card(113181, "SC_760", Cry((game, me, source, target) =>
            {
                if (target is Minion struck) Damage(source, struck, 5, true);
                Remix2019.AddRandomToHand(game, me, source, c => IsSpell(c) && Protoss(c));
            }), AnyMinion);
            R.Card(113203, "SC_762", Both((game, me, source, target) =>
            {
                for (int i = 0; i < 2; i++) Remix2019.AddRandomToHand(game, me, source, c => IsMinion(c) && Protoss(c));
            }));
            R.Card(113735, "SC_763", Cry((game, me, source, target) =>
            {
                if (!(source is Minion immortal) || me.RemainingMana < 4) return;
                me.UsedMana += 4;
                Buff(game, source, immortal, immortal.AttackDamage, immortal.Health);
            }));
            R.Card(113673, "SC_023", new Power { Aura = new Aura(AuraType.SELF, Effects.Attack_N(3))
            {
                Condition = new SabberStoneCore.Conditions.SelfCondition(p => p.Controller.BoardZone.HasLocations),
                Restless = true
            } }, card => card.SetPrintedCantAttack());
        }
    }
}
