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
    // Cards from Stormwind, Castle Nathria, the Titans and the Badlands that the earlier passes left out.
    internal static class RemixOddsAndEnds
    {
        private const GameTag QuickdrawTag = (GameTag)2905;

        // Soulciologist Malicia "(@)": the Soul Fragments in its owner's deck (RemixKit.Shows).
        private static int SoulFragments(IPlayable card) =>
            card.Controller.DeckZone.Count(c => c.Card.IsSameCardAs(Cards.FromId("SCH_307t")));

        internal static void Apply(Action<int, string, Action<Card>> register)
        {
            var R = new Remix2019Registrar(register);

            Power Cast(Action<Game, Controller, IEntity, IPlayable> run) => new Power
            {
                PowerTask = Run((game, controller, source, target, stack) => run(game, controller, source, target))
            };
            ISimpleTask Act(Action<Game, Controller, IEntity> run) =>
                Run((game, controller, source, target, stack) => run(game, controller, source));
            bool Recruit(Minion minion) => minion.Card.IsSameCardAs(Cards.FromId("CS2_101t"));

            // Best in Shell: two Turtles.
            R.Card(64292, "SW_429", Cast((game, me, source, target) =>
            {
                for (int i = 0; i < 2; i++) Summon(game, me, source, Cards.FromId("SW_429t"));
            }));

            // Entrapped Sorceress.
            R.Card(63821, "SW_400", Cast((game, me, source, target) =>
            {
                if (!RemixIf.ControlQuest(source)) return;
                Discover(game, me, source, ClassPool(game, source, me.HeroClass, c => c.Type == CardType.SPELL));
            }), RemixKit.GlowsWhen(RemixIf.ControlQuest));

            // Draw a Deathrattle minion that costs (4) or less and set off its Deathrattle.
            R.Card(63955, "SW_405", Cast((game, me, source, target) =>
                Draw(game, me, c => c is Minion m && m.HasDeathrattle && m.Cost <= 4, drawn =>
                    new ActivateDeathrattleTask(EntityType.TARGET).Process(game, me, source, drawn))));

            // Flustered Librarian.
            R.Card(77057, "REV_242", new Power
            {
                Aura = new AdaptiveEffect(GameTag.ATK, EffectOperator.ADD,
                    p => p.Controller.BoardZone.Interactable.Count(m => m != p && IsImp(m.Card)))
            });

            // Hedge Maze: a location.
            R.Card(78202, "REV_333", new Power
            {
                LocationActivation = new LocationActivation
                {
                    Target = LocationTargetKind.Minion,
                    TargetCondition = (controller, chosen) => chosen is Minion m && m.Controller == controller && m.HasDeathrattle,
                    Task = Run((game, controller, source, target, stack) =>
                        new ActivateDeathrattleTask(EntityType.TARGET).Process(game, controller, source, target))
                }
            });

            // Stewart the Steward.
            R.Card(78146, "REV_955", new Power { DeathrattleTask = Act((game, me, source) =>
                Generic.AddEnchantmentBlock(game, Cards.FromId("REV_955e"), (IPlayable)source, me)) });
            R.Token(78151, "REV_955e", new Power { Trigger = new Trigger(TriggerType.AFTER_SUMMON)
            {
                TriggerSource = TriggerSource.FRIENDLY,
                SingleTask = Run((game, controller, source, target, stack) =>
                {
                    var arrival = target as Minion;
                    if (!(source is Enchantment next) || arrival == null || !Recruit(arrival)) return;
                    next.Remove();
                    Enchant(game, controller.Hero, "REV_955e2", arrival);
                })
            } });
            R.Token(78152, "REV_955e2", new Power
            {
                Enchant = new Enchant(Effects.AttackHealth_N(3)),
                DeathrattleTask = Run((game, controller, source, target, stack) =>
                    Generic.AddEnchantmentBlock(game, Cards.FromId("REV_955e"), (IPlayable)source, controller))
            });

            // Ashen Elemental: the opponent's next draws burn.
            R.Card(78375, "REV_960", Cast((game, me, source, target) =>
                Generic.AddEnchantmentBlock(game, Cards.FromId("REV_960e"), (IPlayable)source, me)));
            R.Token(78385, "REV_960e", new Power { Trigger = new MultiTrigger(
                new Trigger(TriggerType.DRAW)
                {
                    TriggerSource = TriggerSource.ENEMY,
                    SingleTask = Run((game, controller, source, target, stack) =>
                        Damage(source, controller.Opponent.Hero, 2))
                },
                new Trigger(TriggerType.TURN_START)
                {
                    TriggerSource = TriggerSource.FRIENDLY,
                    SingleTask = Run((game, controller, source, target, stack) => (source as Enchantment)?.Remove())
                }) });

            // Tome Tampering.
            R.Card(76921, "REV_240", Cast((game, me, source, target) =>
            {
                var held = me.HandZone.ToArray();
                foreach (var card in held)
                {
                    if (me.DeckZone.IsFull) break;
                    var copy = Entity.FromCard(me, card.Card);
                    Generic.ShuffleIntoDeck(me, source, copy);
                    copy[GameTag.COST] = 1;
                }
                foreach (var card in held)
                    if (card.Zone == me.HandZone) Generic.DiscardBlock.Invoke(me, card);
            }));

            // Conqueror's Banner. remix 8.39: each round is shown as a joust (Generic.JoustRevealBlock), the two revealed cards
            // and the winner; before, the cards were compared and drawn with nothing revealed.
            R.Card(77296, "REV_931", Cast((game, me, source, target) =>
            {
                for (int i = 0; i < 3 && me.DeckZone.Count > 0 && me.Opponent.DeckZone.Count > 0; i++)
                {
                    var mine = Pick(game, me.DeckZone.ToArray());
                    var theirs = Pick(game, me.Opponent.DeckZone.ToArray());
                    bool won = mine.Card.Cost > theirs.Card.Cost;
                    // A tie names no winner (META_DATA JOUST Data 0), as a joust's tie.
                    Generic.JoustRevealBlock((IPlayable)source, mine, theirs,
                        won ? mine : theirs.Card.Cost > mine.Card.Cost ? theirs : null);
                    if (won) Generic.Draw(me, mine);
                }
            }));

            // Careless Mechanist.
            R.Card(98019, "TTN_731", new Power { Trigger = new Trigger(TriggerType.DRAW)
            {
                TriggerSource = TriggerSource.FRIENDLY,
                SingleTask = Act((game, me, source) =>
                {
                    if (source is Minion careless && careless.Zone?.Type == Zone.PLAY && me.NumCardsDrawnThisTurn >= 2)
                        careless.Destroy();
                })
            } });

            // Ogre-Gang Ace.
            R.Card(101551, "WW_420", new Power { Trigger = new Trigger(TriggerType.ATTACK)
            {
                TriggerSource = TriggerSource.SELF,
                SingleTask = Act((game, me, source) =>
                {
                    if (!(source is Minion ace)) return;
                    if (game.Random.Next(2) == 0) ace.HasDivineShield = true;
                    else ace.HasLifeSteal = true;
                })
            } });

            // Stick Up.
            R.Card(100936, "WW_411", Cast((game, me, source, target) => Discover(game, me, source,
                Remix2019.Pool(game, source, c => c[QuickdrawTag] == 1 && c.Class != me.HeroClass
                    && c.Class != CardClass.NEUTRAL))));

            // Scholomance Soul Fragments.
            void Fragments(Controller me, IEntity source)
            {
                for (int i = 0; i < 2 && !me.DeckZone.IsFull; i++)
                    Generic.ShuffleIntoDeck(me, source, Entity.FromCard(me, Cards.FromId("SCH_307t")));
            }
            R.Card(59724, "SCH_700", Cast((game, me, source, target) => Fragments(me, source)));
            R.Card(59725, "SCH_701", Cast((game, me, source, target) =>
            {
                if (target is Minion minion) Damage(source, minion, 3, true);
                Fragments(me, source);
            }), Targets((PlayReq.REQ_TARGET_TO_PLAY, 0), (PlayReq.REQ_MINION_TARGET, 0)));
            R.Card(59727, "SCH_703", Cast((game, me, source, target) =>
            {
                int fragments = SoulFragments((IPlayable)source);
                for (int i = 0; i < fragments && !me.BoardZone.IsFull; i++)
                    Summon(game, me, source, Cards.FromId("SCH_703t"));
            }), Shows(SoulFragments));
            R.Keep(59890, "SCH_703t");

            // A Demon from the hand and another from the deck.
            R.Card(59252, "SCH_181", Cast((game, me, source, target) =>
            {
                foreach (var zone in new[] { me.HandZone.ToArray(), me.DeckZone.ToArray() })
                {
                    var demons = zone.Where(c => c is Minion m && m.IsRace(Race.DEMON)).ToArray();
                    if (demons.Length == 0 || me.BoardZone.IsFull) continue;
                    var chosen = (Minion)Pick(game, demons);
                    if (chosen.Zone == me.HandZone) me.HandZone.Remove(chosen);
                    else me.DeckZone.Remove(chosen);
                    Generic.SummonBlock(game, chosen, -1, (IPlayable)source);
                }
            }));

            // A killed target leaves a new copy of itself.
            R.Card(59221, "SCH_512", Cast((game, me, source, target) =>
            {
                if (!(target is Minion minion)) return;
                var owner = minion.Controller;
                Damage(source, minion, 4, true);
                if (minion.Health <= 0 || minion.ToBeDestroyed) Summon(game, owner, source, minion.Card);
            }), Targets((PlayReq.REQ_TARGET_TO_PLAY, 0), (PlayReq.REQ_MINION_TARGET, 0)));

            // The deck is stacked from the highest Cost down.
            R.Card(60278, "SCH_428", Cast((game, me, source, target) =>
            {
                foreach (var card in me.DeckZone.ToArray().OrderBy(c => c.Cost)) me.DeckZone.PutOnTop(card);
            }));

            // A (1)-Cost copy of everything the opponent draws.
            R.Card(61174, "SCH_717", new Power { Trigger = new Trigger(TriggerType.DRAW)
            {
                TriggerSource = TriggerSource.ENEMY,
                SingleTask = Run((game, controller, source, target, stack) =>
                {
                    var drawn = target as IPlayable ?? game.CurrentEventData?.EventSource as IPlayable;
                    if (drawn == null || controller.HandZone.IsFull) return;
                    AddToHand(controller, source, drawn.Card);
                    controller.HandZone.Last()[GameTag.COST] = 1;
                })
            } });

            // Swaps Attack and Health of the minions in both hands.
            R.Card(79979, "AV_256", Cast((game, me, source, target) =>
            {
                foreach (var held in me.HandZone.Concat(me.Opponent.HandZone).OfType<Minion>().Where(m => m != source).ToArray())
                {
                    int attack = held.AttackDamage, health = held.Health;
                    held.AttackDamage = health;
                    held.BaseHealth = attack;
                }
            }));

            // No Mana Crystals left, but every card costs (1).
            R.Card(63040, "BAR_539", Cast((game, me, source, target) =>
            {
                me.BaseMana = 0;
                me.UsedMana = 0;
                me.TemporaryMana = 0;
                foreach (var card in me.HandZone.ToArray().Concat(me.DeckZone.ToArray())) card[GameTag.COST] = 1;
            }));

            // The weapon draws a card after each attack.
            R.Card(62889, "BAR_318", Cast((game, me, source, target) =>
            {
                if (me.Hero.Weapon != null) Enchant(game, source, "BAR_318e", me.Hero.Weapon);
            }));
            R.Token(62896, "BAR_318e", new Power { Trigger = new Trigger(TriggerType.AFTER_ATTACK)
            {
                TriggerSource = TriggerSource.HERO,
                SingleTask = Run((game, controller, source, target, stack) => Generic.Draw(controller))
            } });
        }
    }
}
