using System;
using System.Linq;
using SabberStoneCore.Actions;
using SabberStoneCore.Auras;
using SabberStoneCore.Conditions;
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
    // Remix: the Audiopocalypse mini-set of Festival of Legends.
    internal static partial class RemixFestival
    {
        private static void Audiopocalypse(Remix2019Registrar R)
        {
            R.Card(95395, "JAM_026", new Power(), card => card.Tags[GameTag.CHOOSE_ONE] = 1);
            R.Card(95400, "JAM_026a", Cry((game, me, source, target) => me.Hero.HeroPower.IsExhausted = false));
            R.Card(95403, "JAM_026b", Cry((game, me, source, target) => Enchant(game, source, "JAM_026e", me.Hero.HeroPower)));
            R.Token(95399, "JAM_026e", new Power { Enchant = new Enchant(Effects.SetCost(0)) });
            R.Card(96618, "JAM_003", new Power { Trigger = new Trigger(TriggerType.TURN_END)
            {
                TriggerSource = TriggerSource.ENEMY,
                EitherTurn = true,
                OwnerCondition = new SelfCondition(p => p.Game.CurrentPlayer != p.Controller
                    && p.Controller.Opponent.RemainingMana == 0 && !p.Controller.BoardZone.IsFull),
                SingleTask = ComplexTask.Secret(Do((game, me, source, target) =>
                    Random(game, me, source, c => IsMinion(c) && c.Cost == 3)))
            } });
            R.Card(95336, "JAM_001", EndOfTurn((game, me, source, target) =>
                Draw(game, me, c => c is Spell s && s.IsSecret)));
            R.Card(96627, "JAM_002", Cry((game, me, source, target) =>
            {
                for (int amount = 5; amount > 0; amount--)
                {
                    var foes = Foes(me).Where(m => m.Health > 0).ToArray();
                    if (foes.Length == 0) return;
                    Damage(source, Pick(game, foes), amount, true);
                }
            }));
            R.Card(95405, "JAM_034", Cry((game, me, source, target) =>
                new AddEnchantmentTask("JAM_034e", EntityType.OP_CONTROLLER).Process(game, me, source, null)));
            R.Token(95406, "JAM_034e", OpponentCostsMore(2, SelfCondition.IsSpell));
            R.Card(95630, "JAM_035", Cry((game, me, source, target) =>
            {
                var weapons = me.HandZone.Where(c => c is Weapon).ToArray();
                if (weapons.Length == 0) return;
                Generic.DiscardBlock.Invoke(me, Pick(game, weapons));
                for (int i = 0; i < 3; i++) Generic.Draw(me);
            }));
            R.Card(94822, "JAM_036", Cry((game, me, source, target) =>
            {
                for (int i = 0; i < 5 && me.DeckZone.Count > 0; i++)
                {
                    var top = me.DeckZone.TopCard;
                    var card = top.Card;
                    Generic.Draw(me, top);
                    if (IsSpell(card) && top.Zone == me.HandZone && !me.Opponent.HandZone.IsFull)
                    {
                        me.HandZone.Remove(top);
                        AddToHand(me.Opponent, source, card);
                    }
                }
            }));
            R.Card(98411, "JAM_009", new Power { LocationActivation = new LocationActivation
            {
                Target = LocationTargetKind.None,
                Task = Do((game, me, source, target) =>
            {
                foreach (var minion in Mine(me)) RemixKit.GainRush(minion);
            })
            } });
            R.Card(98377, "JAM_022", new Power
            {
                PowerTask = Do((game, me, source, target) =>
                {
                    if (target is Minion minion) minion.Silence();
                }),
                ComboTask = Do((game, me, source, target) =>
                {
                    if (!(target is Minion minion)) return;
                    minion.Silence();
                    Damage(source, minion, 2, true);
                })
            }, AnyMinion);
            R.Card(95825, "JAM_023", Cry((game, me, source, target) =>
            {
                var top = me.Opponent.DeckZone.TopCard;
                if (top != null) AddToHand(me, source, top.Card);
            }));
            R.Card(95394, "JAM_025", Cry((game, me, source, target) =>
            {
                if (!(target is Minion centre)) return;
                var near = centre.GetAdjacentMinions().Append(centre).ToArray();
                int full = 0;
                foreach (var minion in near)
                {
                    if (minion.Damage < 3) full++;
                    minion.TakeHeal((IPlayable)source, 3);
                }
                me.UsedMana = Math.Max(0, me.UsedMana - full);
            }), AnyMinion);
            R.Card(98413, "JAM_027", new Power(), card =>
            {
                card.Tags[GameTag.CHOOSE_ONE] = 1;
                Targets((PlayReq.REQ_TARGET_IF_AVAILABLE, 0), (PlayReq.REQ_MINION_TARGET, 0), (PlayReq.REQ_FRIENDLY_TARGET, 0),
                    (PlayReq.REQ_NONSELF_TARGET, 0))(card);
            });
            R.Card(98414, "JAM_027a", Cry((game, me, source, target) =>
            {
                if (!(target is Minion minion)) return;
                Buff(game, source, minion, 2, 0);
                RemixKit.GainRush(minion);
            }), FanboyAim);
            R.Card(98415, "JAM_027b", Cry((game, me, source, target) =>
            {
                if (!(target is Minion minion)) return;
                Buff(game, source, minion, 0, 2);
                minion.HasLifeSteal = true;
            }), FanboyAim);
            R.Card(94802, "JAM_019", When(TriggerType.AFTER_ATTACK, TriggerSource.HERO, (game, me, source, target) =>
            {
                if (!(source is Minion risa) || risa.Zone?.Type != Zone.PLAY) return;
                Generic.ReturnToHandBlock.Invoke(me, risa);
                if (risa.Zone == me.HandZone) Enchant(game, source, RemixKit.CostsOne, risa);
            }));
            R.Card(95350, "JAM_011", When(TriggerType.ATTACK, TriggerSource.HERO, (game, me, source, target) =>
            {
                if (game.CurrentEventData?.EventTarget is Minion small) Enchant(game, source, "JAM_011e", small);
            }));
            R.Token(96980, "JAM_011e", new Power { Enchant = new Enchant(Effects.SetAttack(3), Effects.SetMaxHealth(3)) });
            R.Card(95404, "JAM_030", new Power { Aura = new AdaptiveCostEffect(p => p.Card.Cost - p.Controller.DeckZone.Count) });
            R.Card(98417, "JAM_031", Cry((game, me, source, target) =>
            {
                if (!(target is Minion echoed)) return;
                Summon(game, me, source, echoed.Card,
                    with: born => Enchant(game, source, "JAM_031e", born));
            }), AnyMinion);
            R.Token(98418, "JAM_031e", new Power { Trigger = new Trigger(TriggerType.TAKE_DAMAGE)
            {
                TriggerSource = TriggerSource.ENCHANTMENT_TARGET,
                SingleTask = Do((game, me, source, target) => (((Enchantment)source).Target as Minion)?.Destroy())
            } });
            R.Card(94852, "JAM_032", Cry((game, me, source, target) =>
            {
                Remix2019.AddRandomToHand(game, me, source, c => IsSpell(c) && c.Class == CardClass.MAGE && School(c, Fire));
                Remix2019.AddRandomToHand(game, me, source, c => IsSpell(c) && c.Class == CardClass.WARLOCK && School(c, Fire));
            }));
            R.Card(96628, "JAM_013", Cry((game, me, source, target) =>
            {
                if (!(target is Minion soloist)) return;
                Buff(game, source, soloist, 3, 3);
                foreach (var other in AllMinions(game).Where(m => m != soloist)) Damage(source, other, 1, true);
            }), card =>
            {
                Friend(card);
                card.Overload = 1;
            });
            R.Card(94821, "JAM_014", Cry((game, me, source, target) =>
            {
                if (target is Minion fan && source is Minion bouncer)
                    Generic.TransformBlock.Invoke(me, bouncer.Card, fan);
            }), Aim(PlayReq.REQ_TARGET_IF_AVAILABLE, PlayReq.REQ_MINION_TARGET, PlayReq.REQ_FRIENDLY_TARGET,
                PlayReq.REQ_NONSELF_TARGET));
            R.Card(94820, "JAM_017", Cry((game, me, source, target) =>
            {
                if (!(target is Minion rider)) return;
                bool finale = Finale(me);
                RemixKit.GainRush(rider);
                if (finale) Buff(game, source, rider, 1, 1);
            }), AnyMinion);
        }

        private static Action<Card> FanboyAim => Aim(PlayReq.REQ_TARGET_IF_AVAILABLE, PlayReq.REQ_MINION_TARGET,
            PlayReq.REQ_FRIENDLY_TARGET, PlayReq.REQ_NONSELF_TARGET);
    }
}
