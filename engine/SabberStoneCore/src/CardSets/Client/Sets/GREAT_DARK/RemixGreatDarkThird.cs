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
    // The Great Dark Beyond: a further set of cards that need no Starship.
    internal static class RemixGreatDarkThird
    {
        private const int Fire = 2;

        internal static void Apply(Action<int, string, Action<Card>> register)
        {
            var R = new Remix2019Registrar(register);

            Power Cry(Action<Game, Controller, IEntity, IPlayable> run) => new Power
            {
                PowerTask = Run((game, controller, source, target, stack) => run(game, controller, source, target))
            };
            ISimpleTask Act(Action<Game, Controller, IEntity> run) =>
                Run((game, controller, source, target, stack) => run(game, controller, source));

            // Spellburst: +8 Attack for the hero this turn and 8 Armor.
            R.Card(111005, "GDB_855", new Power { Trigger = OnSpellburst((game, controller, holder, spell) =>
            {
                Enchant(game, holder, "GDB_855e", controller.Hero);
                controller.Hero.GainArmor(holder, 8);
            }) });
            R.Token(111007, "GDB_855e", new Power { Enchant = new Enchant(Effects.Attack_N(8)) { IsOneTurnEffect = true } });

            // Three Elementals; a full board then makes the minions bigger.
            R.Card(114581, "GDB_882", Cry((game, me, source, target) =>
            {
                for (int i = 0; i < 3; i++) Summon(game, me, source, Cards.FromId("GDB_882t"));
                if (me.BoardZone.IsFull)
                    foreach (var minion in Mine(me)) Buff(game, source, minion, 1, 1);
            }));
            R.Keep(114583, "GDB_882t");

            // Leaves a Beast that goes for the weakest enemy.
            R.Card(110867, "GDB_840", new Power { DeathrattleTask = Act((game, me, source) =>
            {
                var beast = Summon(game, me, source, Cards.FromId("GDB_840t"));
                if (beast == null) return;
                var weakest = new ICharacter[] { me.Opponent.Hero }.Concat(Foes(me))
                    .OrderBy(c => c is Hero hero ? hero.Health + hero.Armor : c.Health).First();
                ForceAttack(beast, weakest);
            }) });
            R.Keep(112024, "GDB_840t");

            // Burns the top three cards of its own deck, keeping the Fire spells and Elementals.
            R.Card(111897, "GDB_302", Cry((game, me, source, target) =>
            {
                for (int i = 0; i < 3 && me.DeckZone.Count > 0; i++)
                {
                    var top = me.DeckZone.TopCard;
                    if (School(top.Card, Fire) || top is Minion m && m.IsRace(Race.ELEMENTAL)) Generic.Draw(me, top);
                    else me.SetasideZone.Add(me.DeckZone.Remove(top));
                }
            }));

            // Five cheaper Fire spells go into the deck.
            R.Card(111899, "GDB_303", Cry((game, me, source, target) =>
            {
                var pool = Remix2019.Pool(game, source, c => School(c, Fire));
                for (int i = 0; i < 5 && pool.Length > 0 && !me.DeckZone.IsFull; i++)
                {
                    var spell = Entity.FromCard(me, Pick(game, pool));
                    Generic.ShuffleIntoDeck(me, source, spell);
                    spell[GameTag.COST] = Math.Max(0, spell.Card.Cost - 2);
                }
            }));

            // Deathrattle: the next weapon costs (1) less.
            R.Card(112049, "GDB_333", new Power { DeathrattleTask = Act((game, me, source) =>
                Generic.AddEnchantmentBlock(game, Cards.FromId("GDB_333e"), (IPlayable)source, me)) });
            R.Token(116253, "GDB_333e", new Power
            {
                Aura = new Aura(AuraType.HAND, Effects.ReduceCost(1)) { Condition = new SelfCondition(p => p is Weapon) },
                Trigger = new Trigger(TriggerType.AFTER_PLAY_CARD)
                {
                    TriggerSource = TriggerSource.FRIENDLY,
                    SingleTask = Run((game, controller, source, target, stack) =>
                    {
                        if (game.CurrentEventData?.EventSource is Weapon) (source as Enchantment)?.Remove();
                    })
                }
            });

            R.Keep(112084, "GDB_343");
            R.Keep(110973, "GDB_452");

            // A random spell in hand takes this minion's Cost.
            R.Card(111183, "GDB_863", Cry((game, me, source, target) =>
            {
                var spells = me.HandZone.Where(c => c is Spell).ToArray();
                if (spells.Length > 0) Pick(game, spells)[GameTag.COST] = ((IPlayable)source).Card.Cost;
            }));

            // A spell to Discover at the start of the next turn.
            R.Card(111412, "GDB_874", Cry((game, me, source, target) =>
                Generic.AddEnchantmentBlock(game, Cards.FromId("GDB_874e"), (IPlayable)source, me)));
            R.Token(111413, "GDB_874e", new Power { Trigger = new Trigger(TriggerType.TURN_START)
            {
                TriggerSource = TriggerSource.FRIENDLY,
                SingleTask = Run((game, controller, source, target, stack) =>
                {
                    var pool = ClassPool(game, source, controller.HeroClass, c => c.Type == CardType.SPELL);
                    Discover(game, controller, source, pool, ChoiceAction.HAND);
                    (source as Enchantment)?.Remove();
                })
            } });

            // Deathrattle: the neighbours get +1/+1 and Rush.
            R.Card(111410, "GDB_877", new Power { DeathrattleTask = Act((game, me, source) =>
            {
                if (!(source is Minion dead)) return;
                int position = dead.LastBoardPosition;
                var beside = Mine(me).Where(m => m.ZonePosition == position || m.ZonePosition == position - 1).ToArray();
                foreach (var minion in beside)
                {
                    Buff(game, source, minion, 1, 1);
                    GainRush(minion);
                }
            }) });

            // The other Murlocs gain "Deathrattle: Draw a card".
            R.Card(111415, "GDB_878", Cry((game, me, source, target) =>
            {
                foreach (var minion in Mine(me).Where(m => m != source && m.IsRace(Race.MURLOC)).ToArray())
                    Enchant(game, source, "GDB_878e", minion);
            }));
            R.Token(111416, "GDB_878e", new Power { DeathrattleTask = Run((game, controller, source, target, stack) =>
                Generic.Draw(controller)) });

            // Both heroes adding up to exactly 42 sets your Health to 42.
            R.Card(110839, "GDB_440", Cry((game, me, source, target) =>
            {
                if (!RemixIf.HeroesHealth42(source)) return;
                if (me.Hero.BaseHealth < 42) me.Hero.BaseHealth = 42;
                me.Hero.Damage = me.Hero.BaseHealth - 42;
            }), RemixKit.GlowsWhen(RemixIf.HeroesHealth42));

            // Combo and Spellburst: +2 Attack and Stealth.
            void Sharpen(Game game, IEntity source)
            {
                if (!(source is Minion minion) || minion.Zone?.Type != Zone.PLAY) return;
                Buff(game, source, minion, 2, 0);
                minion[GameTag.STEALTH] = 1;
            }
            R.Card(111263, "GDB_870", new Power
            {
                ComboTask = Act((game, me, source) => Sharpen(game, source)),
                Trigger = OnSpellburst((game, controller, holder, spell) => Sharpen(game, holder))
            });

            // The next Combo card costs (1) less.
            R.Card(111338, "GDB_875", Cry((game, me, source, target) =>
                Generic.AddEnchantmentBlock(game, Cards.FromId("GDB_875e"), (IPlayable)source, me)));
            R.Token(111339, "GDB_875e", new Power
            {
                Aura = new Aura(AuraType.HAND, Effects.ReduceCost(1))
                {
                    Condition = new SelfCondition(p => p.Card[GameTag.COMBO] == 1)
                },
                Trigger = new Trigger(TriggerType.AFTER_PLAY_CARD)
                {
                    TriggerSource = TriggerSource.FRIENDLY,
                    SingleTask = Run((game, controller, source, target, stack) =>
                    {
                        if (game.CurrentEventData?.EventSource is IPlayable played && played.Card[GameTag.COMBO] == 1)
                            (source as Enchantment)?.Remove();
                    })
                }
            });

            // Battlecry, Spellburst and Deathrattle: 2 damage to every other minion.
            void Blast(Game game, IEntity source)
            {
                foreach (var minion in AllMinions(game).Where(m => m != source && m.Health > 0).ToArray())
                    Damage(source, minion, 2);
            }
            R.Card(110896, "GDB_226", new Power
            {
                PowerTask = Act((game, me, source) => Blast(game, source)),
                DeathrattleTask = Act((game, me, source) => Blast(game, source)),
                Trigger = OnSpellburst((game, controller, holder, spell) => Blast(game, holder))
            });

            // Immune while attacking; Attack and Health trade places at the end of each turn.
            var swap = new Trigger(TriggerType.TURN_END)
            {
                EitherTurn = true,
                SingleTask = Act((game, me, source) =>
                {
                    if (!(source is Minion minion) || minion.Zone?.Type != Zone.PLAY) return;
                    int attack = minion.AttackDamage, health = minion.Health;
                    minion.AttackDamage = health;
                    minion.BaseHealth = attack;
                    minion.Damage = 0;
                    if (attack <= 0) minion.Destroy();
                })
            };
            R.Card(110910, "GDB_230", new Power { Trigger = swap },
                card => card.Tags[GameTag.IMMUNE_WHILE_ATTACKING] = 1);

            // After it attacks, the other friendly minions may attack again.
            R.Card(110922, "GDB_235", new Power { Trigger = new Trigger(TriggerType.AFTER_ATTACK)
            {
                TriggerSource = TriggerSource.SELF,
                SingleTask = Act((game, me, source) =>
                {
                    foreach (var other in Mine(me).Where(m => m != source && m.NumAttacksThisTurn > 0
                        && !m.Card.IsSameCardAs(((IPlayable)source).Card)))
                    {
                        other.NumAttacksThisTurn = 0;
                        other.IsExhausted = false;
                    }
                })
            } });

            // A random Demon, (2) cheaper; the spell can be cast again this turn.
            R.Card(111169, "GDB_123", Cry((game, me, source, target) =>
            {
                var pool = Remix2019.Pool(game, source, c => c.Type == CardType.MINION && c.IsRace(Race.DEMON));
                if (pool.Length > 0 && !me.HandZone.IsFull)
                {
                    var demon = Pick(game, pool);
                    AddToHand(me, source, demon);
                    me.HandZone.Last()[GameTag.COST] = Math.Max(0, demon.Cost - 2);
                }
                if (me.HandZone.IsFull) return;
                AddToHand(me, source, Cards.FromId("GDB_123"));
                TemporaryRules.Make(me.HandZone.Last());
            }));
        }
    }
}
