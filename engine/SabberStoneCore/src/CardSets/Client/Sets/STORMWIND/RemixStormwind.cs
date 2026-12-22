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
    // Remix: United in Stormwind without Demon Hunter and Death Knight cards and without questlines.
    internal static partial class RemixStormwind
    {
        private static Enchant Stats(int attack, int health) =>
            new Enchant(Effects.Attack_N(attack), Effects.Health_N(health));

        // An enchantment that grants a Deathrattle, with or without stats.
        private static Power Leaves(ISimpleTask task, params IEffect[] effects) => new Power
        {
            Enchant = new Enchant(new IEffect[] { new Effect(GameTag.DEATHRATTLE, EffectOperator.SET, 1) }.Concat(effects).ToArray()),
            DeathrattleTask = task
        };

        private static Power Summons(string id, int count = 1) =>
            new Power { DeathrattleTask = new SummonTask(id, count, SummonSide.DEATHRATTLE) };

        // A weapon that does something and then wears by one.
        private static void Wear(Controller controller, IEntity source)
        {
            if (controller.Hero.Weapon == source) controller.Hero.Weapon.Damage += 1;
        }

        // Grand Magus Antonidas: the turns its owner cast a Fire spell, and the run of them it prints "(@/3)": its own turns in a
        // row, back from this one (or from the last one while this one has none yet), up to 3.
        private static int[] FireTurns(Controller me) => Played(me).Where(p => School(p.Card, Fire)).Select(p => p.Turn).Distinct().ToArray();
        // The card's effect and its hand glow (RemixKit.GlowsWhen) read this one rule.
        private static bool FireOnLastThreeTurns(IEntity source) =>
            FireTurns(source.Controller).Contains(source.Game.Turn) && FireStreak((IPlayable)source) >= 3;
        private static int FireStreak(IPlayable card)
        {
            var turns = FireTurns(card.Controller);
            int turn = card.Game.Turn, count = 0;
            if (!turns.Contains(turn)) turn -= 2;
            for (; count < 3 && turn > 0 && turns.Contains(turn); turn -= 2) count++;
            return count;
        }

        internal static void Apply(Action<int, string, Action<Card>> register)
        {
            var R = new Remix2019Registrar(register);
            Druid(R);
            Hunter(R);
            Mage(R);
            Paladin(R);
            Priest(R);
            Rogue(R);
            Shaman(R);
            Warlock(R);
            Warrior(R);
            Neutrals(R);
            Deadmines(R);
        }

        private static void Druid(Remix2019Registrar R)
        {
            R.Card(64201, "SW_419", new Power { Trigger = new Trigger(TriggerType.AFTER_PLAY_MINION)
            {
                TriggerSource = TriggerSource.FRIENDLY,
                SingleTask = Run((game, controller, source, target, stack) =>
                {
                    if (game.CurrentEventData?.EventSource is Minion played && played != source && CostRules.PlayedCost(played) <= 2)
                        Summon(game, controller, source, played.Card);
                })
            } });
            R.Card(64236, "SW_422", new Power(), card => card.Tags[GameTag.CHOOSE_ONE] = 1);
            R.Card(65545, "SW_422a", new Power { PowerTask = new SummonTask("SW_422t", SummonSide.SPELL) });
            R.Card(65546, "SW_422b", new Power { PowerTask = new AddEnchantmentTask("SW_422e", EntityType.MINIONS) });
            R.Token(64237, "SW_422e", new Power { Enchant = new Enchant(Effects.Attack_N(1)) });
            R.Keep(68188, "SW_422t");
            R.Card(64337, "SW_431", new Power { Trigger = new Trigger(TriggerType.ATTACK)
            {
                TriggerSource = TriggerSource.SELF,
                SingleTask = new AddEnchantmentTask("SW_431e", EntityType.HERO)
            } });
            R.Token(65505, "SW_431e", new Power { Enchant = new Enchant(Effects.Attack_N(3)) { IsOneTurnEffect = true } });
            R.Card(64346, "SW_432", new Power { PowerTask = Run((game, controller, source, target, stack) =>
            {
                if (!(target is Minion minion)) return;
                Enchant(game, source, "SW_432e", minion);
                RemixKit.GainRush(minion);
            }) }, Targets((PlayReq.REQ_TARGET_TO_PLAY, 0), (PlayReq.REQ_MINION_TARGET, 0)));
            R.Token(64345, "SW_432e", Leaves(new SummonTask("SW_432t", SummonSide.DEATHRATTLE), Effects.Attack_N(4), Effects.Health_N(2)));
            R.Keep(64347, "SW_432t");
            R.Card(64385, "SW_437", new Power { PowerTask = new AddEnchantmentTask("SW_437e", EntityType.MINIONS) });
            R.Token(65544, "SW_437e", Leaves(new DrawTask()));
        }

        private static void Hunter(Remix2019Registrar R)
        {
            R.Card(64627, "SW_320", new Power { PowerTask = Run((game, controller, source, target, stack) =>
            {
                for (int i = 0; i < 7; i++)
                {
                    if (!controller.BoardZone.IsFull) { Summon(game, controller, source, Cards.FromId("SW_455t")); continue; }
                    if (controller.HandZone.IsFull) return;
                    var rat = Entity.FromCard(controller, Cards.FromId("SW_455t"), zone: controller.HandZone, creator: source);
                    Enchant(game, source, "SW_320e", rat);
                }
            }) });
            R.Keep(64961, "SW_455t");
            R.Token(64628, "SW_320e", new Power { Enchant = Stats(4, 4) });
            R.Card(64960, "SW_455", Summons("SW_455t", 5));
            R.Card(64964, "SW_457", new Power { Trigger = new Trigger(TriggerType.DEATH)
            {
                TriggerSource = TriggerSource.FRIENDLY,
                Condition = new SelfCondition(p => p.Card.IsRace(Race.BEAST)),
                SingleTask = Run((game, controller, source, target, stack) =>
                {
                    var kit = (IPlayable)source;
                    if (++kit[GameTag.TAG_SCRIPT_DATA_NUM_1] < 3) return;
                    kit[GameTag.TAG_SCRIPT_DATA_NUM_1] = 0;
                    Draw(game, controller, c => c.Card.IsRace(Race.BEAST), card => Enchant(game, source, "SW_457e", card));
                    Wear(controller, source);
                })
            } });
            R.Token(71220, "SW_457e", new Power { Enchant = Stats(1, 1) });
            R.Card(64965, "SW_458", new Power { PowerTask = Run((game, controller, source, target, stack) =>
            {
                if (!(target is Minion minion)) return;
                Enchant(game, source, "SW_458e", minion);
                minion[GameTag.IMMUNE_WHILE_ATTACKING] = 1;
            }) }, Targets((PlayReq.REQ_TARGET_TO_PLAY, 0), (PlayReq.REQ_MINION_TARGET, 0)));
            R.Token(64967, "SW_458e", Leaves(new SummonTask("SW_458t", SummonSide.DEATHRATTLE), Effects.Attack_N(2), Effects.Health_N(2)));
            R.Card(64966, "SW_458t", new Power { PowerTask = null }, card => card.Tags[GameTag.IMMUNE_WHILE_ATTACKING] = 1);
            R.Card(64968, "SW_459", new Power { Trigger = new Trigger(TriggerType.AFTER_ATTACK)
            {
                TriggerSource = TriggerSource.SELF,
                SingleTask = Run((game, controller, source, target, stack) =>
                {
                    foreach (var beast in Mine(controller).Where(m => m.IsRace(Race.BEAST))) Enchant(game, source, "SW_459e", beast);
                })
            } });
            R.Token(64969, "SW_459e", new Power { Enchant = Stats(1, 1) });
            R.Card(65044, "SW_460", new Power { PowerTask = Run((game, controller, source, target, stack) =>
            {
                if (!(target is Minion prey)) return;
                foreach (var minion in Mine(controller))
                {
                    if (prey.Health <= 0 || prey.ToBeDestroyed) break;
                    Adventures.DungeonRun.BossHelpers.ForcedAttack(minion, prey);
                    if ((minion.Health <= 0 || minion.ToBeDestroyed) && !controller.HandZone.IsFull)
                        AddToHand(controller, source, minion.Card);
                }
            }) }, Targets((PlayReq.REQ_TARGET_TO_PLAY, 0), (PlayReq.REQ_MINION_TARGET, 0), (PlayReq.REQ_ENEMY_TARGET, 0)));
            R.Card(65159, "SW_463", Summons("SW_463t", 2));
            R.Keep(66667, "SW_463t");
        }

        private static void Mage(Remix2019Registrar R)
        {
            R.Card(63673, "SW_001", new Power { Trigger = new Trigger(TriggerType.AFTER_CAST)
            {
                TriggerSource = TriggerSource.FRIENDLY,
                SingleTask = Run((game, controller, source, target, stack) =>
                {
                    if (!(game.CurrentEventData?.EventSource is Spell spell)) return;
                    var kit = (IPlayable)source;
                    kit[GameTag.TAG_SCRIPT_DATA_NUM_1] += CostRules.PlayedCost(spell);
                    if (kit[GameTag.TAG_SCRIPT_DATA_NUM_1] < 5) return;
                    kit[GameTag.TAG_SCRIPT_DATA_NUM_1] -= 5;
                    var held = controller.HandZone.Where(c => c is Spell).ToArray();
                    if (held.Length > 0) Enchant(game, source, "SW_001e", Pick(game, held));
                    Wear(controller, source);
                })
            } });
            R.Token(63674, "SW_001e", new Power { Enchant = new Enchant(Effects.ReduceCost(5)) });
            R.Card(64423, "SW_107", new Power { PowerTask = Run((game, controller, source, target, stack) =>
            {
                foreach (var minion in AllMinions(game)) Damage(source, minion, 3, true);
            }) });
            R.Card(64430, "SW_108", new Power { PowerTask = Run((game, controller, source, target, stack) =>
            {
                if (target is Minion minion) Damage(source, minion, 2, true);
                AddToHand(controller, source, Cards.FromId("SW_108t"));
            }) }, Targets((PlayReq.REQ_TARGET_TO_PLAY, 0), (PlayReq.REQ_MINION_TARGET, 0)));
            R.Card(64433, "SW_109", new Power { PowerTask = Run((game, controller, source, target, stack) =>
            {
                var spells = controller.HandZone.OfType<Spell>().Where(s => !s.Card.IsSecret || !controller.SecretZone.IsFull).ToArray();
                if (spells.Length == 0) return;
                int top = spells.Max(s => s.Cost);
                var spell = Pick(game, spells.Where(s => s.Cost == top).ToArray());
                ICharacter aim = null;
                if (spell.Card.RequiresTarget || spell.Card.RequiresTargetIfAvailable)
                {
                    var targets = spell.ValidPlayTargets.ToArray();
                    if (targets.Length == 0 && spell.Card.RequiresTarget) return;
                    if (targets.Length > 0) aim = Pick(game, targets);
                }
                controller.HandZone.Remove(spell);
                Generic.CastSpell.Invoke(controller, game, spell, aim, spell.Card.ChooseOne ? 1 : 0);
            }) });
            R.Card(64434, "SW_110", new Power { PowerTask = Run((game, controller, source, target, stack) =>
            {
                int power = ((IPlayable)source)[GameTag.TAG_SCRIPT_DATA_NUM_1];
                if (target is ICharacter victim) Damage(source, victim, power, true);
                var next = Entity.FromCard(controller, ((IPlayable)source).Card, creator: source);
                next[GameTag.TAG_SCRIPT_DATA_NUM_1] = power + 1;
                Generic.ShuffleIntoDeck(controller, source, next);
            }) }, Targets((PlayReq.REQ_TARGET_TO_PLAY, 0)));
            R.Card(64435, "SW_111", new Power { Trigger = new Trigger(TriggerType.AFTER_CAST)
            {
                TriggerSource = TriggerSource.FRIENDLY,
                SingleTask = Run((game, controller, source, target, stack) =>
                {
                    if (game.CurrentEventData?.EventSource is Spell spell && School(spell.Card, Fire))
                        Draw(game, controller, c => c is Spell);
                })
            } });
            R.Card(64438, "SW_113", new Power { PowerTask = Run((game, controller, source, target, stack) =>
            {
                if (!FireOnLastThreeTurns(source)) return;
                // Three real Fireballs, each cast at a random enemy (Spell Damage and cast triggers apply).
                for (int i = 0; i < 3; i++)
                {
                    var foes = Foes(controller).Cast<ICharacter>().Append(controller.Opponent.Hero)
                        .Where(f => !f.ToBeDestroyed && f.Health > 0).ToArray();
                    if (foes.Length == 0) return;
                    var fireball = (Spell)Entity.FromCard(controller, Cards.FromId("CS2_029"), creator: source);
                    Generic.CastSpell.Invoke(controller, game, fireball, Pick(game, foes), 0);
                }
            }) }, RemixKit.GlowsWhen(FireOnLastThreeTurns, Shows(FireStreak)));
            R.Card(65140, "SW_462", new Power { PowerTask = new AddEnchantmentTask("SW_462e", EntityType.CONTROLLER) });
            R.Token(65141, "SW_462e", NextSpellDiscount.Mark(Effects.ReduceCost(2), thisTurn: true, new SelfCondition(p => School(p.Card, Fire))));
        }

        private static void Paladin(Remix2019Registrar R)
        {
            R.Card(64523, "SW_046", new Power { PowerTask = Run((game, controller, source, target, stack) =>
            {
                foreach (var foe in Foes(controller)) Damage(source, foe, 1, true);
            }) });
            R.Card(64554, "SW_048", new Power { Trigger = new Trigger(TriggerType.LOSE_DIVINE_SHIELD)
            {
                TriggerSource = TriggerSource.MINIONS,
                SingleTask = Run((game, controller, source, target, stack) =>
                {
                    foreach (var held in controller.HandZone.Where(c => c is Minion).ToArray()) Enchant(game, source, "SW_048e", held);
                    Wear(controller, source);
                })
            } });
            R.Token(64561, "SW_048e", new Power { Enchant = Stats(1, 1) });
            R.Card(64661, "SW_049", new Power { PowerTask = Run((game, controller, source, target, stack) =>
                Discover(game, controller, source, ClassPool(game, source, CardClass.PALADIN,
                    c => c.IsSecret || c.Type == CardType.WEAPON || IsMinion(c) && c[GameTag.DIVINE_SHIELD] == 1))) });
            R.Card(64007, "SW_305", new Power { PowerTask = Run((game, controller, source, target, stack) =>
            {
                if (RemixIf.FourAttack(source) && source is Minion me) RemixKit.GainRush(me);
            }) }, RemixKit.GlowsWhen(RemixIf.FourAttack));
            R.Keep(64367, "SW_314");
            R.Card(64368, "SW_315", new Power { PowerTask = Run((game, controller, source, target, stack) =>
            {
                Draw(game, controller, c => c is Minion);
                foreach (var held in controller.HandZone.Where(c => c is Minion).ToArray()) Enchant(game, source, "SW_048e", held);
            }) });
            R.Card(64525, "SW_316", new Power { PowerTask = Run((game, controller, source, target, stack) =>
            {
                if (!(target is Minion minion)) return;
                Enchant(game, source, "SW_316e", minion);
                minion.HasDivineShield = true;
            }) }, Targets((PlayReq.REQ_TARGET_TO_PLAY, 0), (PlayReq.REQ_MINION_TARGET, 0)));
            R.Token(64526, "SW_316e", Leaves(new SummonTask("SW_316t", SummonSide.DEATHRATTLE), Effects.Attack_N(1), Effects.Health_N(1)));
            R.Keep(64370, "SW_316t");
            R.Card(64371, "SW_317", new Power { PowerTask = Run((game, controller, source, target, stack) =>
            {
                if (target is Minion victim && source is Minion me) Damage(source, victim, me.AttackDamage);
            }) }, Targets((PlayReq.REQ_TARGET_IF_AVAILABLE, 0), (PlayReq.REQ_MINION_TARGET, 0), (PlayReq.REQ_ENEMY_TARGET, 0)));
        }

        private static void Priest(Remix2019Registrar R)
        {
            R.Card(63732, "SW_012", new Power { Trigger = new Trigger(TriggerType.AFTER_CAST)
            {
                TriggerSource = TriggerSource.FRIENDLY,
                SingleTask = Run((game, controller, source, target, stack) =>
                {
                    if (!(game.CurrentEventData?.EventSource is Spell spell) || !School(spell.Card, Shadow)) return;
                    foreach (var foe in Foes(controller).Cast<ICharacter>().Append(controller.Opponent.Hero).ToArray())
                        Damage(source, foe, 1);
                    Wear(controller, source);
                })
            } });
            R.Card(64391, "SW_441", new Power { PowerTask = Run((game, controller, source, target, stack) =>
            {
                foreach (var foe in Foes(controller)) foe.Silence();
            }) });
            R.Card(64392, "SW_442", new Power { PowerTask = Run((game, controller, source, target, stack) =>
            {
                if (target is ICharacter victim) Damage(source, victim, 4, true);
            }) }, Targets((PlayReq.REQ_TARGET_TO_PLAY, 0)));
            R.Card(64416, "SW_443", new Power { PowerTask = new AddEnchantmentTask("SW_443e", EntityType.TARGET) },
                Targets((PlayReq.REQ_TARGET_TO_PLAY, 0), (PlayReq.REQ_MINION_TARGET, 0)));
            R.Token(64417, "SW_443e", new Power
            {
                Enchant = new Enchant(new Effect(GameTag.DEATHRATTLE, EffectOperator.SET, 1),
                    new Effect(GameTag.TAUNT, EffectOperator.SET, 1), Effects.Attack_N(4), Effects.Health_N(7)),
                DeathrattleTask = new SummonTask("SW_443t", SummonSide.DEATHRATTLE)
            });
            R.Keep(64418, "SW_443t");
            R.Card(64419, "SW_444", new Power { PowerTask = Run((game, controller, source, target, stack) =>
            {
                var query = game.HistoryFacts.Query;
                if (RemixIf.AnyHeroDamagedThisTurn(source))
                    Draw(game, controller, c => School(c.Card, Shadow));
            }) }, RemixKit.GlowsWhen(RemixIf.AnyHeroDamagedThisTurn));
            R.Card(64425, "SW_445", new Power { Trigger = new Trigger(TriggerType.AFTER_CAST)
            {
                TriggerSource = TriggerSource.FRIENDLY,
                SingleTask = Run((game, controller, source, target, stack) =>
                {
                    if (!(game.CurrentEventData?.EventSource is Spell spell) || !School(spell.Card, Shadow)) return;
                    Damage(source, controller.Hero, 2);
                    Damage(source, controller.Opponent.Hero, 2);
                })
            } });
        }
    }
}
