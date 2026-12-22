using System;
using System.Collections.Generic;
using System.Linq;
using SabberStoneCore.Actions;
using SabberStoneCore.Auras;
using SabberStoneCore.Conditions;
using SabberStoneCore.Model.Effects;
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
    // TITANS: the Titans. Each has three abilities, one a turn, and cannot attack until it has used them all. The
    // activation itself is the Old Gods' (OldGodRules); this module only names the abilities and what they do.
    internal static class RemixTitanCards
    {
        private delegate void Ability(Game game, Controller me, Minion titan, IPlayable target);

        private sealed class Titan
        {
            internal string[] Abilities;
            internal SuspendableTask Recipe;
        }

        private static readonly Dictionary<string, Titan> Titans = Build();

        internal static string[] Catalog(string id) => Titans.TryGetValue(id, out var titan) ? titan.Abilities : Array.Empty<string>();

        internal static SuspendableTask Recipe(string id) => Titans.TryGetValue(id, out var titan) ? titan.Recipe
            : throw new InvalidOperationException("Unknown Old God.");

        private static SelectEntityThenContinueTask Choose(SelectorSide side, bool heroes = false, string group = null)
            => new SelectEntityThenContinueTask(new SelectorSpec(SelectorSource.Board, side, includeHeroes: heroes,
                cardType: heroes ? (CardType?)null : CardType.MINION, excludePlayTarget: !heroes, groupKey: group,
                excludeEarlierPicks: group != null));

        private static ISimpleTask Do(Ability ability, bool targeted = false, bool cue = true) => OldGodRules.Power((game, me, source, target, stack) =>
            ability(game, me, (Minion)source, targeted ? stack.Playables.LastOrDefault() : null), targeted, cue);

        // The ability's own client effect over the cards it is about to land on, all at once (SubSpellRecipes.AddAbilities).
        private static void Land(Game game, params IEntity[] targets)
        {
            if (game.History) game.PowerHistory.AbilityCue(game, Presentation.VisualPhase.AbilityImpact, targets);
        }

        private static ICharacter[] Enemies(Controller me) => new ICharacter[] { me.Opponent.Hero }.Concat(Foes(me)).ToArray();

        private static void Bonus(Minion minion, int attack, int health)
        {
            if (attack != 0) minion.AttackDamage += attack;
            if (health != 0) minion.BaseHealth += health;
        }

        // The enchantments are the ones Titanographer Osk already registers for the same abilities.
        // The Twisting Nether's Demons; Legion Invasion makes later ones tougher.
        private static void Nether(Game game, Controller me, IEntity source, string id, int count)
        {
            for (int i = 0; i < count; i++)
            {
                var demon = Summon(game, me, source, Cards.FromId(id));
                if (demon != null && me.AppliedEnchantments?.Any(e => e.Card.IsSameCardAs(Cards.FromAssetId(105567))) == true)
                    Enchant(game, source, "TTN_960t4e", demon);
            }
        }

        private static Dictionary<string, Titan> Build()
        {
            var titans = new Dictionary<string, Titan>(StringComparer.Ordinal);

            void Add(string id, string[] abilities, ISimpleTask[][] steps, Ability after = null)
            {
                var branches = new ISimpleTask[steps.Length];
                for (int i = 0; i < steps.Length; i++)
                {
                    var tasks = after == null ? steps[i] : steps[i].Append(Do(after, cue: false)).ToArray();
                    branches[i] = OldGodRules.Branch("remix/titan/" + id + "/" + i + "/v1", i, tasks);
                }
                titans.Add(id, new Titan { Abilities = abilities, Recipe = OldGodRules.Recipe("remix/titan/" + id + "/v1", branches) });
            }

            string[] Three(string id, string a, string b, string c) => new[] { id + a, id + b, id + c };

            // Norgannon: each use doubles the abilities still unused.
            int Power(Minion titan) => 1 << Math.Max(0, CountBits(OldGodRules.UsedAbilities(titan)) - 1);
            Add("TTN_075", Three("TTN_075", "t", "t2", "t3"), new[]
            {
                new ISimpleTask[] { Choose(SelectorSide.Both, heroes: true), Do((game, me, titan, target) =>
                {
                    if (target is ICharacter victim) Damage(titan, victim, 5 * Power(titan));
                }, true) },
                new ISimpleTask[] { Do((game, me, titan, target) =>
                {
                    for (int i = 0; i < Power(titan); i++)
                        Generic.AddEnchantmentBlock(game, Cards.FromId("TTN_075t2e"), titan, me.Opponent);
                }) },
                new ISimpleTask[] { Do((game, me, titan, target) =>
                {
                    var before = me.SecretZone.GetAll().Select(secret => secret.Id).ToArray();
                    for (int i = 0; i < Power(titan) && !me.SecretZone.IsFull; i++)
                        new CastRandomSpellTask(c => c.IsSecret && c.Class == CardClass.MAGE).Process(game, me, titan, null);
                    Land(game, me.SecretZone.GetAll().Where(secret => !before.Contains(secret.Id)).ToArray());
                }) }
            });

            // Aggramar arms the Taeshalach.
            void Arm(Game game, Controller me, Minion titan, string enchantment)
            {
                if (me.Hero.Weapon == null) return;
                Land(game, me.Hero.Weapon);
                Enchant(game, titan, enchantment, me.Hero.Weapon);
            }
            Add("TTN_092", Three("TTN_092", "t1", "t2", "t3"), new[]
            {
                new ISimpleTask[] { Do((game, me, titan, target) => Arm(game, me, titan, "TTN_092e")) },
                new ISimpleTask[] { Do((game, me, titan, target) => Arm(game, me, titan, "TTN_092e2")) },
                new ISimpleTask[] { Do((game, me, titan, target) => Arm(game, me, titan, "TTN_092e3")) }
            });

            // Khaz'goroth: after each ability it is Immune for the turn and attacks a random enemy minion.
            Add("TTN_415", Three("TTN_415", "t", "t2", "t3"), new[]
            {
                new ISimpleTask[] { Do((game, me, titan, target) =>
                {
                    Enchant(game, titan, "TTN_415te", titan);
                    Draw(game, me, c => c is Weapon);
                }) },
                new ISimpleTask[] { Do((game, me, titan, target) =>
                {
                    Land(game, titan);
                    Enchant(game, titan, "TTN_415t2e", titan);
                    Effects.Attack_N(5).ApplyTo(me.Hero, true);
                }) },
                new ISimpleTask[] { Do((game, me, titan, target) =>
                {
                    Land(game, titan);
                    Enchant(game, titan, "TTN_415t2e2", titan);
                    me.Hero.GainArmor(titan, 5);
                }) }
            }, after: (game, me, titan, target) =>
            {
                var foes = Foes(me);
                if (titan.Zone?.Type != Zone.PLAY || foes.Length == 0) return;
                titan.IsImmune = true;
                Generic.AddEnchantmentBlock(game, Cards.FromId("TTN_415e"), titan, titan);
                ForceAttack(titan, Pick(game, foes));
            });

            // Aman'Thul: every ability ends with a Legendary minion to Discover.
            Add("TTN_429", Three("TTN_429", "t", "t2", "t3"), new[]
            {
                new ISimpleTask[] { Choose(SelectorSide.Both), Do((game, me, titan, target) =>
                {
                    if (!(target is Minion chosen) || OldGodRules.HasAbilities(chosen)) return;
                    if (chosen.Zone == chosen.Controller.BoardZone && !me.BoardZone.IsFull)
                        Generic.Copy(me, titan, chosen, Zone.PLAY, preserveBoardMinionState: true,
                            initialize: copy => Enchant(game, titan, "TTN_429e", copy));
                }, true) },
                new ISimpleTask[] { Choose(SelectorSide.Enemy, group: "amanthul"), Choose(SelectorSide.Enemy, group: "amanthul"),
                    OldGodRules.Power((game, me, source, target, stack) =>
                    {
                        var struck = stack.Playables.OfType<Minion>().Distinct().ToArray();
                        Land(game, struck);
                        foreach (var minion in struck)
                            if (minion.Zone == minion.Controller.BoardZone)
                                minion.Controller.SetasideZone.Add(minion.Controller.BoardZone.Remove(minion));
                    }) },
                new ISimpleTask[] { Do((game, me, titan, target) =>
                {
                    var pool = Remix2019.Pool(game, titan, c => c.Type == CardType.MINION && c.Cost == 6);
                    if (pool.Length == 0) return;
                    Summon(game, me, titan, Pick(game, pool), born => { born.HasTaunt = true; born.HasLifeSteal = true; });
                }) }
            }, after: (game, me, titan, target) => Discover(game, me, titan,
                Remix2019.Pool(game, titan, c => c.Type == CardType.MINION && c.Rarity == Rarity.LEGENDARY)));

            // Yogg-Saron, Unleashed: two random spells follow each ability.
            Add("YOG_516", Three("YOG_516", "t", "t2", "t3"), new[]
            {
                new ISimpleTask[] { Choose(SelectorSide.Enemy), Do((game, me, titan, target) =>
                {
                    if (target is Minion victim && !me.BoardZone.IsFull)
                        new ControlTask(EntityType.TARGET).Process(game, me, titan, victim, new TaskStack());
                }, true) },
                new ISimpleTask[] { Do((game, me, titan, target) =>
                {
                    foreach (var foe in Foes(me).ToArray())
                    {
                        var others = Foes(me).Where(m => m != foe && !m.ToBeDestroyed).ToArray();
                        if (others.Length > 0 && !foe.ToBeDestroyed) ForceAttack(foe, Pick(game, others));
                    }
                }) },
                new ISimpleTask[] { Do((game, me, titan, target) =>
                {
                    while (!me.HandZone.IsFull) AddToHand(me, titan, Cards.FromId("YOG_514"));
                }) }
            }, after: (game, me, titan, target) =>
            {
                var pool = Remix2019.Pool(game, titan, c => c.Type == CardType.SPELL && !c.IsQuest && c[GameTag.QUEST] == 0);
                for (int i = 0; i < 2 && pool.Length > 0 && game.State != State.COMPLETE; i++)
                    CastCopy(game, me, titan, Pick(game, pool));
            });

            // Golganneth.
            Add("TTN_800", Three("TTN_800", "t", "t2", "t3"), new[]
            {
                new ISimpleTask[] { Do((game, me, titan, target) =>
                {
                    foreach (var foe in Enemies(me)) Damage(titan, foe, 3);
                    var friends = new ICharacter[] { me.Hero }.Concat(Mine(me)).ToArray();
                    Land(game, friends.Where(friend => friend.Damage > 0).ToArray());
                    foreach (var friend in friends) friend.TakeHeal(titan, 6);
                }) },
                new ISimpleTask[] { Choose(SelectorSide.Both), Do((game, me, titan, target) =>
                {
                    if (target is Minion victim) Damage(titan, victim, 20);
                }, true) },
                new ISimpleTask[] { Do((game, me, titan, target) =>
                {
                    for (int i = 0; i < 3; i++) Draw(game, me, c => c.Card[GameTag.OVERLOAD] > 0);
                }) }
            });

            // Amitus.
            Add("TTN_858", Three("TTN_858", "t1", "t2", "t3"), new[]
            {
                new ISimpleTask[] { Do((game, me, titan, target) =>
                {
                    for (int i = 0; i < 2; i++)
                        Draw(game, me, c => c is Minion, card =>
                        {
                            Enchant(game, titan, "TTN_858t1e", card);
                            Enchant(game, titan, "TTN_858t1e1", card);
                        });
                }) },
                new ISimpleTask[] { Do((game, me, titan, target) =>
                {
                    Land(game, Mine(me).Where(m => m != titan).ToArray());
                    foreach (var minion in Mine(me).Where(m => m != titan)) Enchant(game, titan, "TTN_858t2e1", minion);
                }) },
                new ISimpleTask[] { Do((game, me, titan, target) =>
                {
                    Land(game, Foes(me));
                    foreach (var minion in Foes(me)) Enchant(game, titan, "TTN_858t3e", minion);
                }) }
            });

            // Eonar: every ability brings an Ancient.
            Add("TTN_903", Three("TTN_903", "t", "t2", "t3"), new[]
            {
                new ISimpleTask[] { Do((game, me, titan, target) =>
                {
                    while (!me.HandZone.IsFull && me.DeckZone.Count > 0) Generic.Draw(me);
                }) },
                new ISimpleTask[] { Do((game, me, titan, target) =>
                {
                    Land(game, me.Hero);
                    me.Hero.TakeHeal(titan, me.Hero.Damage);
                }) },
                new ISimpleTask[] { Do((game, me, titan, target) => me.UsedMana = 0) }
            }, after: (game, me, titan, target) => Summon(game, me, titan, Cards.FromId("TTN_903t4")));

            // Sargeras, the portal's master.
            Add("TTN_960", Three("TTN_960", "t2", "t3", "t4"), new[]
            {
                new ISimpleTask[] { Do((game, me, titan, target) =>
                {
                    foreach (var minion in AllMinions(game).Where(m => m != titan).ToArray())
                        minion.Controller.SetasideZone.Add(minion.Controller.BoardZone.Remove(minion));
                }) },
                new ISimpleTask[] { Do((game, me, titan, target) => Nether(game, me, titan, "TTN_960t5", 2)) },
                new ISimpleTask[] { Do((game, me, titan, target) =>
                    Generic.AddEnchantmentBlock(game, Cards.FromId("TTN_960t4e2"), titan, me)) }
            });

            // T1T4N: what it does, it does again for another friendly minion.
            void Twice(Game game, Controller me, Minion titan, Action<Minion> upgrade)
            {
                upgrade(titan);
                var others = Mine(me).Where(m => m != titan).ToArray();
                if (others.Length > 0) upgrade(Pick(game, others));
            }
            Add("TTN_721", Three("TTN_721", "t", "t1", "t2"), new[]
            {
                new ISimpleTask[] { Do((game, me, titan, target) => Twice(game, me, titan, minion =>
                {
                    Enchant(game, titan, "TTN_721te", minion);
                    Damage(titan, Pick(game, Enemies(me)), 4);
                })) },
                new ISimpleTask[] { Do((game, me, titan, target) => Twice(game, me, titan, minion =>
                {
                    Land(game, minion);
                    Enchant(game, titan, "TTN_721t1e", minion);
                    Generic.Draw(me);
                })) },
                new ISimpleTask[] { Do((game, me, titan, target) => Twice(game, me, titan, minion =>
                {
                    Land(game, minion);
                    Enchant(game, titan, "TTN_721t2e2", minion);
                })) }
            });

            return titans;
        }

        private static int CountBits(int mask)
        {
            int count = 0;
            for (; mask != 0; mask >>= 1) count += mask & 1;
            return count;
        }

        internal static void Apply(Action<int, string, Action<Card>> register)
        {
            var R = new Remix2019Registrar(register);
            Power Body() => new Power();

            R.Card(96903, "TTN_075", Body());
            R.Card(97495, "TTN_092", new Power { PowerTask = new WeaponTask("TTN_092t") });
            R.Keep(97496, "TTN_092t");
            R.Token(97522, "TTN_092e", new Power { Trigger = new Trigger(TriggerType.AFTER_ATTACK)
            {
                TriggerSource = TriggerSource.HERO,
                SingleTask = Run((game, controller, source, target, stack) => Generic.Draw(controller))
            } });
            R.Token(97523, "TTN_092e2", new Power { Trigger = new Trigger(TriggerType.AFTER_ATTACK)
            {
                TriggerSource = TriggerSource.HERO,
                SingleTask = Run((game, controller, source, target, stack) =>
                    Summon(game, controller, source, Cards.FromId("TTN_092e2t")))
            } });
            R.Keep(97524, "TTN_092e2t");
            R.Token(97525, "TTN_092e3", new Power
            {
                Enchant = new Enchant(Effects.Attack_N(2)),
                Trigger = new MultiTrigger(
                    new Trigger(TriggerType.ATTACK)
                    {
                        TriggerSource = TriggerSource.HERO,
                        SingleTask = Run((game, controller, source, target, stack) => controller.Hero.IsImmune = true)
                    },
                    new Trigger(TriggerType.AFTER_ATTACK)
                    {
                        TriggerSource = TriggerSource.HERO,
                        SingleTask = Run((game, controller, source, target, stack) => controller.Hero.IsImmune = false)
                    })
            });

            R.Card(96710, "TTN_415", Body());
            R.Token(101999, "TTN_415e", new Power { Trigger = new Trigger(TriggerType.TURN_END)
            {
                SingleTask = Run((game, controller, source, target, stack) =>
                {
                    if (!(source is Enchantment forged)) return;
                    if (forged.Target is Minion titan) titan.IsImmune = false;
                    forged.Remove();
                })
            } });

            R.Card(97103, "TTN_429", Body());
            R.Card(96909, "TTN_800", new Power { Aura = new Aura(AuraType.HAND, Effects.ReduceCost(3))
            {
                Condition = new SelfCondition(p => p is Spell
                    && !p.Controller.CardsPlayedThisTurn.Any(c => c.Type == CardType.SPELL))
            } });
            // Its damage cap is CombatRules.CapMinionDamage.
            R.Card(98061, "TTN_858", Body());
            R.Card(96671, "TTN_903", Body());

            R.Card(97702, "TTN_960", new Power { PowerTask = Run((game, controller, source, target, stack) =>
                Generic.AddEnchantmentBlock(game, Cards.FromId("TTN_960t"), (IPlayable)source, controller)) });
            R.Token(97703, "TTN_960t", new Power { Trigger = new Trigger(TriggerType.TURN_END)
            {
                TriggerSource = TriggerSource.FRIENDLY,
                SingleTask = Run((game, controller, source, target, stack) => Nether(game, controller, source, "TTN_960t6", 2))
            } });
            R.Keep(101511, "TTN_960t6");
            R.Token(105567, "TTN_960t4e2", new Power());
            R.Token(100112, "TTN_960t4e", new Power
            {
                Enchant = new Enchant(Effects.Health_N(2), Effects.TauntEff)
            });

            R.Card(97642, "TTN_721", Body());
        }
    }
}
