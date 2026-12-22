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
    // Whizbang's Workshop: a further set of cards the first two passes left out.
    internal static class RemixWhizbangThird
    {
        private static readonly GameTag[] Bonus =
            { GameTag.TAUNT, GameTag.DIVINE_SHIELD, GameTag.LIFESTEAL, GameTag.WINDFURY, GameTag.RUSH, GameTag.REBORN };

        internal static void Apply(Action<int, string, Action<Card>> register)
        {
            var R = new Remix2019Registrar(register);

            Power Cast(Action<Game, Controller, IEntity, IPlayable> run) => new Power
            {
                PowerTask = Run((game, controller, source, target, stack) => run(game, controller, source, target))
            };
            Power Rattle(Action<Game, Controller, IEntity> run) => new Power
            {
                DeathrattleTask = Run((game, controller, source, target, stack) => run(game, controller, source))
            };

            Power Location(Action<Game, Controller, IEntity> run) => new Power
            {
                LocationActivation = new LocationActivation
                { Task = Run((game, controller, source, target, stack) => run(game, controller, source)) }
            };

            // The next card this turn costs (2) less.
            R.Card(104575, "TOY_800", Cast((game, me, source, target) =>
            {
                if (target is ICharacter victim) Damage(source, victim, 2, true);
                Generic.AddEnchantmentBlock(game, Cards.FromId("TOY_800e1"), (IPlayable)source, me, source.Id);
            }), Targets((PlayReq.REQ_TARGET_TO_PLAY, 0)));
            R.Token(112880, "TOY_800e1", new Power
            {
                Aura = new Aura(AuraType.HAND, Effects.ReduceCost(2)),
                Trigger = new MultiTrigger(
                    new Trigger(TriggerType.AFTER_PLAY_CARD)
                    {
                        TriggerSource = TriggerSource.FRIENDLY,
                        SingleTask = Run((game, controller, source, target, stack) =>
                        {
                            if (source is Enchantment off && game.CurrentEventData?.EventSource is IPlayable played
                                && played.Id != off[GameTag.TAG_SCRIPT_DATA_NUM_1]) off.Remove();
                        })
                    },
                    new Trigger(TriggerType.TURN_END)
                    {
                        TriggerSource = TriggerSource.FRIENDLY,
                        SingleTask = Run((game, controller, source, target, stack) => (source as Enchantment)?.Remove())
                    })
            });

            // Discover a card from your deck; with Spell Damage, copy it.
            R.Card(104665, "TOY_851", Cast((game, me, source, target) => DiscoverFromDeck(game, me, source, c => true,
                (g, c, s, found) =>
                {
                    if (RemixIf.SpellDamage(s)) AddToHand(c, s, found.Card);
                })), RemixKit.GlowsWhen(RemixIf.SpellDamage));

            // A free copy of every (1)-Cost minion played.
            R.Card(103434, "TOY_515", new Power { Trigger = new Trigger(TriggerType.AFTER_PLAY_MINION)
            {
                TriggerSource = TriggerSource.FRIENDLY,
                SingleTask = Run((game, controller, source, target, stack) =>
                {
                    if (!(game.CurrentEventData?.EventSource is Minion played) || played == source
                        || CostRules.PlayedCost(played) != 1 || controller.HandZone.IsFull) return;
                    AddToHand(controller, source, played.Card);
                    controller.HandZone.Last()[GameTag.COST] = 0;
                })
            } });

            // All three Animal Companions, at (1) less.
            R.Card(103153, "TOY_353", Cast((game, me, source, target) =>
            {
                foreach (var id in new[] { "NEW1_032", "NEW1_033", "NEW1_034" })
                {
                    if (me.HandZone.IsFull) return;
                    AddToHand(me, source, Cards.FromId(id));
                    Enchant(game, source, "AV_114e", me.HandZone.Last());
                }
            }));

            // A weapon that brings a Hound after each attack.
            R.Card(103167, "TOY_358", new Power { Trigger = new Trigger(TriggerType.AFTER_ATTACK)
            {
                TriggerSource = TriggerSource.HERO,
                SingleTask = Run((game, controller, source, target, stack) =>
                    Summon(game, controller, source, Cards.FromId("TOY_358t")))
            } });
            R.Keep(103168, "TOY_358t");

            // Discover a Secret that costs (1).
            R.Card(102449, "TOY_037", Cast((game, me, source, target) => Discover(game, me, source,
                ClassPool(game, source, CardClass.HUNTER, c => c.IsSecret), ChoiceAction.HAND,
                Run((g, c, s, found, st) => Enchant(g, s, "TOY_037e", found)))));
            R.Token(109226, "TOY_037e", new Power { Enchant = new Enchant(Effects.SetCost(1)) });

            // Cast 5 random spells; with no minions in the deck they cost (5) or more.
            R.Card(103270, "TOY_372", Cast((game, me, source, target) =>
            {
                bool big = RemixIf.NoMinionsInDeck(source);
                var spells = new CastRandomSpellTask(c => !c.IsQuest && (!big || c.Cost >= 5));
                for (int i = 0; i < 5; i++) spells.Process(game, me, source, null);
            }), RemixKit.GlowsWhen(RemixIf.NoMinionsInDeck));

            // Discover a (3)-Cost minion to summon; with no minions in the deck, do it again.
            R.Card(103347, "TOY_374", Cast((game, me, source, target) =>
            {
                var pool = Remix2019.Pool(game, source, c => c.Type == CardType.MINION && c.Cost == 3);
                Discover(game, me, source, pool, ChoiceAction.SUMMON, !RemixIf.NoMinionsInDeck(source) ? null
                    : Run((g, c, s, made, st) => Discover(g, c, s, pool, ChoiceAction.SUMMON)));
            }), RemixKit.GlowsWhen(RemixIf.NoMinionsInDeck));

            // Five Soldiers, each with a random Bonus Effect.
            R.Card(103631, "TOY_814", Rattle((game, me, source) =>
            {
                for (int i = 0; i < 5; i++)
                {
                    var soldier = Summon(game, me, source, Cards.FromId("TOY_814t"));
                    if (soldier == null) return;
                    var tag = Pick(game, Bonus);
                    RemixKit.GainKeyword(soldier, tag);
                }
            }));
            R.Keep(103641, "TOY_814t");

            // Comes back bigger: each death doubles the stats of the copy it leaves in the deck.
            R.Card(105495, "TOY_897", Rattle((game, me, source) =>
            {
                if (me.DeckZone.IsFull || !(source is Minion dead)) return;
                var copy = (Minion)Entity.FromCard(me, dead.Card);
                int times = Math.Max(1, dead[GameTag.TAG_SCRIPT_DATA_NUM_1]) * 2;
                copy[GameTag.TAG_SCRIPT_DATA_NUM_1] = times;
                copy.AttackDamage = dead.Card.ATK * times;
                copy.BaseHealth = dead.Card.Health * times;
                Generic.ShuffleIntoDeck(me, source, copy);
            }));

            // Playing the card at either end of the hand hits a random enemy.
            R.Card(106092, "TOY_943", new Power { Trigger = new Trigger(TriggerType.AFTER_PLAY_CARD)
            {
                TriggerSource = TriggerSource.FRIENDLY,
                SingleTask = Run((game, controller, source, target, stack) =>
                {
                    var last = controller.PlayHistory.LastOrDefault();
                    if (last.SourceCard == null || last.SourceId == source.Id
                        || !last.FromLeftMostOfHand && !last.FromRightMostOfHand) return;
                    var foes = new ICharacter[] { controller.Opponent.Hero }
                        .Concat(controller.Opponent.BoardZone.Interactable.Where(m => m.Health > 0)).ToArray();
                    Damage(source, Pick(game, foes), 1);
                })
            } });

            // A (6)-Cost minion at the end of each of your next three turns.
            R.Card(103629, "TOY_808", Cast((game, me, source, target) =>
                Generic.AddEnchantmentBlock(game, Cards.FromId("TOY_383e2"), (IPlayable)source, me, 3)));
            R.Token(117387, "TOY_383e2", new Power { Trigger = new Trigger(TriggerType.TURN_END)
            {
                TriggerSource = TriggerSource.FRIENDLY,
                SingleTask = Run((game, controller, source, target, stack) =>
                {
                    if (!(source is Enchantment left)) return;
                    var pool = Remix2019.Pool(game, source, c => c.Type == CardType.MINION && c.Cost == 6);
                    if (pool.Length > 0) Summon(game, controller, source, Pick(game, pool));
                    if (--left[GameTag.TAG_SCRIPT_DATA_NUM_1] <= 0) left.Remove();
                })
            } });

            // Two free Bandages.
            R.Card(103493, "TOY_382", Rattle((game, me, source) =>
            {
                for (int i = 0; i < 2; i++) AddToHand(me, source, Cards.FromId("TOY_382t"));
            }));
            R.Card(104566, "TOY_382t", Cast((game, me, source, target) =>
                (target as ICharacter)?.TakeHeal((IPlayable)source, 3)), Targets((PlayReq.REQ_TARGET_TO_PLAY, 0)));

            // Five of your dead come back to the deck, free.
            R.Card(103494, "TOY_383", Cast((game, me, source, target) =>
            {
                foreach (var dead in Some(game, me.GraveyardZone.Where(c => c is Minion m && m.ToBeDestroyed).ToArray(), 5))
                {
                    if (me.DeckZone.IsFull) return;
                    var copy = Entity.FromCard(me, dead.Card);
                    Generic.ShuffleIntoDeck(me, source, copy);
                    Enchant(game, source, "TOY_383e", copy);
                }
            }));
            R.Token(109540, "TOY_383e", new Power { Enchant = new Enchant(Effects.SetCost(0)) });

            // The next minion summoned this turn is a 4/4.
            R.Card(103346, "TOY_512", Location((game, me, source) =>
                Generic.AddEnchantmentBlock(game, Cards.FromId("TOY_512e"), (IPlayable)source, me, game.Turn)));
            R.Token(103626, "TOY_512e", new Power { Trigger = new Trigger(TriggerType.AFTER_SUMMON)
            {
                TriggerSource = TriggerSource.FRIENDLY,
                SingleTask = Run((game, controller, source, target, stack) =>
                {
                    var summoned = target as Minion;
                    if (!(source is Enchantment next) || !(summoned is Minion arrival)) return;
                    bool today = next[GameTag.TAG_SCRIPT_DATA_NUM_1] == game.Turn;
                    next.Remove();
                    if (today) Enchant(game, controller.Hero, "TOY_512e1", arrival);
                })
            } });
            R.Token(106547, "TOY_512e1", new Power { Enchant = new Enchant(Effects.SetAttack(4), Effects.SetMaxHealth(4)) });

            // A Pirate with every swing.
            R.Card(103627, "TOY_522", new Power { Trigger = new Trigger(TriggerType.AFTER_ATTACK)
            {
                TriggerSource = TriggerSource.HERO,
                SingleTask = Run((game, controller, source, target, stack) =>
                    Charge(game, controller, Summon(game, controller, source, Cards.FromId("TOY_522t"))))
            } });
            R.Keep(107773, "TOY_522t");

            // Draw a Battlecry minion, at (1) less.
            R.Card(103332, "TOY_507", Location((game, me, source) =>
                Draw(game, me, c => c is Minion m && m.Card[GameTag.BATTLECRY] == 1, card => Enchant(game, source, "AV_114e", card))));

            // Spell Damage +1 for this turn.
            R.Card(104596, "TOY_850", Location((game, me, source) => Enchant(game, source, "TOY_850e", me.Hero)));
            R.Token(105197, "TOY_850e", new Power
            {
                Enchant = new Enchant(GameTag.SPELLPOWER, EffectOperator.ADD, 1),
                Trigger = new Trigger(TriggerType.TURN_END)
                {
                    TriggerSource = TriggerSource.FRIENDLY,
                    SingleTask = Run((game, controller, source, target, stack) => (source as Enchantment)?.Remove())
                }
            });

            // A copy of a friendly Mech charges in and then dies.
            R.Card(103440, "TOY_603", Cast((game, me, source, target) =>
            {
                if (!(target is Minion mech)) return;
                var copy = Summon(game, me, source, mech.Card);
                if (copy == null) return;
                Charge(game, me, copy);
                copy.Destroy();
            }), Targets((PlayReq.REQ_TARGET_TO_PLAY, 0), (PlayReq.REQ_MINION_TARGET, 0), (PlayReq.REQ_FRIENDLY_TARGET, 0),
                (PlayReq.REQ_TARGET_WITH_RACE, (int)Race.MECHANICAL)));

            // Two big Mechs come back swinging.
            R.Card(103443, "TOY_607", Cast((game, me, source, target) =>
            {
                var dead = me.GraveyardZone.Where(c => c is Minion m && m.ToBeDestroyed && m.IsRace(Race.MECHANICAL) && m.Card.Cost >= 5)
                    .Select(c => c.Card).Distinct(SabberStoneCore.Identity.CardIdentity.Comparer).ToArray();
                foreach (var card in Some(game, dead, 2))
                    Charge(game, me, Summon(game, me, source, card));
            }));
        }

        // The minion attacks a random enemy at once.
        private static void Charge(Game game, Controller me, Minion minion)
        {
            if (minion == null) return;
            var foes = new ICharacter[] { me.Opponent.Hero }
                .Concat(me.Opponent.BoardZone.Interactable.Where(m => m.Health > 0)).ToArray();
            ForceAttack(minion, Pick(game, foes));
        }
    }
}
