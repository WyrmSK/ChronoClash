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
    // Dr. Boom's Incredible Inventions: a further set of the simpler cards.
    internal static class RemixMisadventures
    {
        internal static void Apply(Action<int, string, Action<Card>> register)
        {
            var R = new Remix2019Registrar(register);

            Power Cast(Action<Game, Controller, IEntity, IPlayable> run) => new Power
            {
                PowerTask = Run((game, controller, source, target, stack) => run(game, controller, source, target))
            };
            ISimpleTask Act(Action<Game, Controller, IEntity> run) =>
                Run((game, controller, source, target, stack) => run(game, controller, source));

            void Bombs(Controller me, IEntity source, int count)
            {
                for (int i = 0; i < count && !me.Opponent.DeckZone.IsFull; i++)
                    Generic.ShuffleIntoDeck(me.Opponent, source, Entity.FromCard(me.Opponent, Cards.FromId("BOT_511t")));
            }

            // A small copy of a drawn minion.
            void Puppet(Game game, Controller me, IEntity source, Card original, string enchantment)
            {
                if (me.HandZone.IsFull) return;
                AddToHand(me, source, original);
                Enchant(game, source, enchantment, me.HandZone.Last());
            }

            // After a minion is drawn, a 1/1 copy of it that costs (1).
            R.Card(106673, "MIS_026", new Power { Trigger = new Trigger(TriggerType.DRAW)
            {
                TriggerSource = TriggerSource.FRIENDLY,
                SingleTask = Run((game, controller, source, target, stack) =>
                {
                    var drawn = target as IPlayable ?? game.CurrentEventData?.EventSource as IPlayable;
                    if (drawn is Minion minion) Puppet(game, controller, source, minion.Card, "MIS_026e");
                })
            } });
            R.Token(106674, "MIS_026e", new Power { Enchant = new Enchant(Effects.SetAttack(1), Effects.SetMaxHealth(1), Effects.SetCost(1)) });

            // Puppet Theatre: the same, of a chosen enemy minion.
            R.Card(105282, "MIS_919", new Power
            {
                LocationActivation = new LocationActivation
                {
                    Target = LocationTargetKind.Minion,
                    TargetCondition = (controller, chosen) => chosen.Controller != controller,
                    Task = Run((game, controller, source, target, stack) =>
                    {
                        if (target is Minion minion) Puppet(game, controller, source, minion.Card, "MIS_919e");
                    })
                }
            });
            R.Token(114210, "MIS_919e", new Power { Enchant = new Enchant(Effects.SetAttack(1), Effects.SetMaxHealth(1), Effects.SetCost(1)) });

            // After a spell is played, a random one that costs (1) more is cast.
            R.Card(108620, "MIS_303", new Power { Trigger = new Trigger(TriggerType.AFTER_PLAY_CARD)
            {
                TriggerSource = TriggerSource.FRIENDLY,
                SingleTask = Run((game, controller, source, target, stack) =>
                {
                    if (!(game.CurrentEventData?.EventSource is Spell spell)) return;
                    int cost = CostRules.PlayedCost(spell) + 1;
                    new CastRandomSpellTask(c => !c.IsQuest && c.Cost == cost).Process(game, controller, source, null);
                })
            } });

            // Bombs for the opponent.
            R.Card(108980, "MIS_308", new Power { Trigger = AtTurnEnd(Act((game, me, source) => Bombs(me, source, 1))) });
            R.Card(105570, "MIS_711", new Power { DeathrattleTask = Act((game, me, source) => Bombs(me, source, 3)) });

            // Domino Effect: 2 damage, then one more for each neighbour along a line.
            R.Card(104853, "MIS_027", Cast((game, me, source, target) =>
            {
                if (!(target is Minion first)) return;
                var line = first.Controller.BoardZone.Interactable.ToList();
                int at = line.IndexOf(first);
                int step = game.Random.Next(2) == 0 ? -1 : 1;
                if (at + step < 0 || at + step >= line.Count) step = -step;
                for (int i = at, damage = 2; i >= 0 && i < line.Count; i += step, damage++)
                    Damage(source, line[i], damage, true);
            }), Targets((PlayReq.REQ_TARGET_TO_PLAY, 0), (PlayReq.REQ_MINION_TARGET, 0)));

            // Mass Production.
            R.Card(105539, "MIS_707", Cast((game, me, source, target) =>
            {
                Generic.Draw(me);
                Generic.Draw(me);
                Damage(source, me.Hero, 3, true);
                for (int i = 0; i < 2 && !me.DeckZone.IsFull; i++)
                    Generic.ShuffleIntoDeck(me, source, Entity.FromCard(me, ((IPlayable)source).Card));
            }));

            // A Paladin weapon with +1/+1.
            R.Card(105499, "MIS_700", Cast((game, me, source, target) => Discover(game, me, source,
                ClassPool(game, source, CardClass.PALADIN, c => c.Type == CardType.WEAPON), ChoiceAction.HAND,
                Run((g, c, s, found, stack) => Enchant(g, s, "MIS_700e", found)))));
            R.Token(114209, "MIS_700e", new Power { Enchant = new Enchant(
                new Effect(GameTag.ATK, EffectOperator.ADD, 1), new Effect(GameTag.DURABILITY, EffectOperator.ADD, 1)) });

            // Lose up to 5 Armor; the next Mech costs that much less.
            R.Card(102376, "MIS_902", Cast((game, me, source, target) =>
            {
                int lost = Math.Min(5, me.Hero.Armor);
                me.Hero.Armor -= lost;
                for (int i = 0; i < lost; i++)
                    Generic.AddEnchantmentBlock(game, Cards.FromId("MIS_902e"), (IPlayable)source, me);
            }));
            R.Token(114352, "MIS_902e", new Power
            {
                Aura = new Aura(AuraType.HAND, Effects.ReduceCost(1))
                {
                    Condition = new SelfCondition(p => p is Minion m && m.IsRace(Race.MECHANICAL))
                },
                Trigger = new Trigger(TriggerType.AFTER_PLAY_MINION)
                {
                    TriggerSource = TriggerSource.FRIENDLY,
                    SingleTask = Run((game, controller, source, target, stack) =>
                    {
                        if (game.CurrentEventData?.EventSource is Minion played && played.IsRace(Race.MECHANICAL))
                            (source as Enchantment)?.Remove();
                    })
                }
            });
        }
    }
}
