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
    internal static partial class RemixSunken
    {
        private static void RogueShaman(Remix2019Registrar R)
        {
            bool Pirate(Card card) => IsMinion(card) && card.IsRace(Race.PIRATE);

            On(R, 77210, "TSC_086", (game, controller, source) => Dredge(game, controller, source, card =>
            {
                if (!Pirate(card.Card)) return;
                Buff(game, source, card, 2, 0);
                Buff(game, source, (IPlayable)source, 2, 0);
            }));
            On(R, 72111, "TSC_912", (game, controller, source) =>
            {
                for (int i = 0; i < 2; i++) Summon(game, controller, source, Cards.FromId("TSC_912t3"));
                Bottom(controller, source, "TSC_912t");
            });
            ISimpleTask raid = Run((game, controller, source, target, stack) =>
            {
                for (int i = 0; i < 2; i++) Summon(game, controller, source, Cards.FromId("TSC_912t2"));
            });
            R.Card(72112, "TSC_912t", new Power { PowerTask = raid, TopdeckTask = ComplexTask.DrawAfter(raid) });
            R.Keep(72118, "TSC_912t2"); R.Keep(72579, "TSC_912t3");
            R.Card(72119, "TSC_916", new Power
            {
                PowerTask = Run((game, controller, source, target, stack) => Dredge(game, controller, source)),
                ComboTask = Run((game, controller, source, target, stack) =>
                    Dredge(game, controller, source, card => Generic.Draw(controller)))
            });
            At(R, 72473, "TSC_932", (game, controller, source, target) =>
            {
                if (target is ICharacter victim) Damage(source, victim, 3, true);
                Summon(game, controller, source, Cards.FromId("TSC_932t"));
            }, Targets((PlayReq.REQ_TARGET_TO_PLAY, 0), (PlayReq.REQ_ENEMY_TARGET, 0)));
            R.Keep(72532, "TSC_932t");
            R.Card(72480, "TSC_933", new Power { ComboTask = Run((game, controller, source, target, stack) =>
            {
                if (target is Minion sunk && sunk.Zone == sunk.Controller.BoardZone) Generic.PutOnBottomFromBoard(sunk.Controller, sunk);
            }) }, Targets((PlayReq.REQ_TARGET_FOR_COMBO, 0), (PlayReq.REQ_MINION_TARGET, 0), (PlayReq.REQ_ENEMY_TARGET, 0)));
            On(R, 72533, "TSC_936", (game, controller, source) => new AddEnchantmentTask("TSC_936e", EntityType.CONTROLLER).Process(game, controller, source, null));
            R.Token(72535, "TSC_936e", NextSpellDiscount.Mark(Effects.ReduceCost(25), thisTurn: true));
            At(R, 74890, "TSC_963", (game, controller, source, target) =>
            {
                if (target is ICharacter victim) Damage(source, victim, 1);
            }, Targets((PlayReq.REQ_TARGET_IF_AVAILABLE, 0)));
            On(R, 80121, "TID_931", (game, controller, source) =>
            {
                var pool = Remix2019.Pool(game, source, c => IsSpell(c) && c.Cost >= 5
                    && c.Class != controller.HeroClass && c.Class != CardClass.NEUTRAL);
                for (int i = 0; i < 2 && pool.Length > 0; i++) AddToHand(controller, source, Pick(game, pool));
            });

            On(R, 72415, "TSC_630", (game, controller, source) =>
            {
                foreach (int school in new[] { Fire, Frost, Nature })
                {
                    var held = controller.HandZone.Where(c => c is Spell && School(c.Card, school)
                        && !c.Card.IsSecret && !c.Card.ChooseOne && !c.Card.IsQuest).ToArray();
                    if (held.Length > 0) CastCopy(game, controller, source, Pick(game, held).Card);
                }
            });
            On(R, 72416, "TSC_631", (game, controller, source) =>
            {
                for (int i = 0; i < 3; i++) AddToHand(controller, source, Cards.FromId("TSC_638t"));
            });
            R.Card(72418, "TSC_633", new Power { Trigger = AtTurnEnd(Run((game, controller, source, target, stack) =>
                AddToHand(controller, source, Cards.FromId("TSC_638t")))) });
            At(R, 72508, "TSC_637", (game, controller, source, target) =>
            {
                if (target is ICharacter victim) Damage(source, victim, 2, true);
                Dredge(game, controller, source);
            }, Targets((PlayReq.REQ_TARGET_TO_PLAY, 0)));
            On(R, 72973, "TSC_648", (game, controller, source) =>
            {
                var cast = game.HistoryFacts.Query.Plays().Where(p => p.ControllerId == controller.Id)
                    .Select(p => game.HistoryEntity(p.EntityId)?.Card).Where(c => c != null && IsSpell(c)).ToArray();
                int schools = Enumerable.Range(1, 7).Count(s => cast.Any(c => School(c, s)));
                for (int i = 0; i < schools; i++) Summon(game, controller, source, Cards.FromId("TSC_648t"));
            });
            R.Keep(73579, "TSC_648t");
            On(R, 77209, "TSC_772", (game, controller, source) =>
            {
                Discover(game, controller, source, Remix2019.Pool(game, source, c => IsSpell(c)
                    && (c.Class == controller.HeroClass || c.Class == CardClass.NEUTRAL)
                    && (School(c, Fire) || School(c, Frost) || School(c, Nature))));
                Bottom(controller, source, "TSC_772t");
            });
            On(R, 77211, "TSC_772t", (game, controller, source) =>
            {
                foreach (int school in new[] { Fire, Frost, Nature })
                {
                    var pool = Remix2019.Pool(game, source, c => IsSpell(c) && c.Class == controller.HeroClass && School(c, school));
                    if (pool.Length > 0) AddToHand(controller, source, Pick(game, pool));
                }
            });
            R.Card(72314, "TSC_922", new Power { Trigger = new Trigger(TriggerType.AFTER_SUMMON)
            {
                TriggerSource = TriggerSource.FRIENDLY,
                SingleTask = Run((game, controller, source, target, stack) =>
                {
                    var summoned = target as Minion ?? game.CurrentEventData?.EventSource as Minion;
                    if (summoned != null && summoned != source && summoned.Card.Cost == 1) Buff(game, source, summoned, 2, 1);
                })
            } });
            On(R, 72316, "TSC_923", (game, controller, source) =>
            {
                foreach (var minion in Mine(controller)) Enchant(game, source, "TSC_923e", minion);
            });
            R.Token(73825, "TSC_923e", new Power { Enchant = new Enchant(new Effect(GameTag.SPELLPOWER, EffectOperator.ADD, 1)) });
            On(R, 75586, "TID_003", (game, controller, source) => Dredge(game, controller, source, card =>
            {
                if (!card.Card.IsRace(Race.MURLOC)) return;
                Summon(game, controller, source, card.Card,
                    with: born => Enchant(game, source, "TID_000e", born));
            }));
            R.Token(75559, "TID_000e", new Power { Enchant = new Enchant(Effects.SetAttack(2), Effects.SetMaxHealth(2)) });
            On(R, 75589, "TID_004", (game, controller, source) => new AddEnchantmentTask("TID_004e", EntityType.CONTROLLER).Process(game, controller, source, null));
            R.Token(77566, "TID_004e", new Power
            {
                Aura = new Aura(AuraType.HAND, Effects.ReduceCost(2))
                {
                    Condition = new SelfCondition(p => p is Minion && p.Card.IsRace(Race.MURLOC))
                },
                Trigger = new Trigger(TriggerType.AFTER_PLAY_MINION)
                {
                    TriggerSource = TriggerSource.FRIENDLY,
                    SingleTask = Run((game, controller, source, target, stack) =>
                    {
                        var left = (Enchantment)source;
                        if (game.CurrentEventData?.EventSource is Minion m && m.Card.IsRace(Race.MURLOC)
                            && m.Card.Name != "Clownfish" && ++left[GameTag.TAG_SCRIPT_DATA_NUM_2] >= 2) left.Remove();
                    })
                }
            });
            On(R, 75590, "TID_005", (game, controller, source) =>
            {
                for (int i = 0; i < 2; i++) Summon(game, controller, source, Cards.FromId("TID_005t"));
            }, card => card.Overload = 1);
            R.Keep(75591, "TID_005t");
        }

        private static void WarlockWarrior(Remix2019Registrar R)
        {
            bool Murloc(IPlayable card) => card is Minion && card.Card.IsRace(Race.MURLOC);

            On(R, 72254, "TSC_039", (game, controller, source) => Bottom(controller, source, "TSC_039t"));
            On(R, 78672, "TSC_039t", (game, controller, source) =>
            {
                foreach (var murloc in Everywhere(controller, c => c != source && Murloc(c))) Buff(game, source, murloc, 1, 1);
            });
            Rattle(R, 71924, "TSC_614", (game, controller, source) =>
            {
                foreach (var murloc in controller.HandZone.Where(Murloc).ToArray()) Buff(game, source, murloc, 1, 1);
            });
            On(R, 72318, "TSC_924", (game, controller, source) =>
            {
                foreach (var minion in AllMinions(game)) Damage(source, minion, 4, true);
                Curse(game, source, controller.Opponent);
            });
            On(R, 72320, "TSC_925", (game, controller, source) =>
            {
                Summon(game, controller, source, Cards.FromId("TSC_925t"));
                Dredge(game, controller, source, card =>
                {
                    if (Murloc(card)) Summon(game, controller, source, Cards.FromId("TSC_925t"));
                });
            });
            R.Keep(73733, "TSC_925t");
            On(R, 73436, "TSC_955", (game, controller, source) => Curse(game, source, controller.Opponent));
            At(R, 73442, "TSC_956", (game, controller, source, target) =>
            {
                if (target is Minion minion) Damage(source, minion, 4, true);
                Curse(game, source, controller.Opponent);
            }, Targets((PlayReq.REQ_TARGET_TO_PLAY, 0), (PlayReq.REQ_MINION_TARGET, 0)));
            On(R, 73443, "TSC_957", (game, controller, source) =>
            {
                for (int i = Mine(controller).Count(Murloc) + 1; i > 0; i--)
                    foreach (var murloc in controller.HandZone.Where(Murloc).ToArray()) Buff(game, source, murloc, 1, 1);
            });
            On(R, 73446, "TSC_959", (game, controller, source) => Curse(game, source, controller.Opponent));
            R.Card(74927, "TSC_955t", new Power
            {
                PowerTask = Run((game, controller, source, target, stack) => { }),
                Trigger = new Trigger(TriggerType.TURN_START)
                {
                    TriggerActivation = TriggerActivation.HAND,
                    TriggerSource = TriggerSource.FRIENDLY,
                    SingleTask = Run((game, controller, source, target, stack) =>
                    {
                        int amount = ((IPlayable)source)[GameTag.TAG_SCRIPT_DATA_NUM_1];
                        Damage(source, controller.Hero, amount);
                        if (Mine(controller.Opponent).Any(m => m.Card.IsSameCardAs(Cards.FromId("TSC_959"))))
                            controller.Opponent.Hero.TakeHeal((IPlayable)source, amount);
                    })
                }
            });

            On(R, 74672, "TSC_659", (game, controller, source) =>
            {
                foreach (var enemy in Some(game, Enemies(controller), 3))
                {
                    if (!(source is Minion me) || me.Health <= 0 || me.ToBeDestroyed) return;
                    if (enemy.Health > 0) Adventures.DungeonRun.BossHelpers.ForcedAttack(me, enemy);
                }
            });
            R.Card(72113, "TSC_913", new Power { DeathrattleTask = Run((game, controller, source, target, stack) =>
                Bottom(controller, source, "TSC_913t")) });
            R.Card(72114, "TSC_913t", new Power { Trigger = new Trigger(TriggerType.AFTER_ATTACK)
            {
                TriggerSource = TriggerSource.HERO,
                SingleTask = Run((game, controller, source, target, stack) =>
                {
                    foreach (var foe in Foes(controller)) Damage(source, foe, 2);
                })
            } });
            On(R, 72120, "TSC_917", (game, controller, source) =>
            {
                if (RemixIf.WeaponEquipped(source)) Summon(game, controller, source, Cards.FromId("TSC_917t"));
            }, RemixKit.GlowsWhen(RemixIf.WeaponEquipped));
            R.Keep(87697, "TSC_917t");
            On(R, 72587, "TSC_939", (game, controller, source) =>
            {
                if (!(controller.Hero.Weapon is Weapon weapon)) return;
                int cards = weapon.AttackDamage;
                weapon.ToBeDestroyed = true;
                game.DeathProcessingAndAuraUpdate();
                for (int i = 0; i < cards; i++) Generic.Draw(controller);
            });
            On(R, 72588, "TSC_940", (game, controller, source) =>
            {
                foreach (var card in controller.DeckZone.Take(5).ToArray())
                    for (int i = 0; i < 3; i++) Enchant(game, source, "AV_114e", card);
                Dredge(game, controller, source);
            });
            On(R, 72590, "TSC_941", (game, controller, source) =>
            {
                controller.Hero.GainArmor((IPlayable)source, 3);
                Summon(game, controller, source, Cards.FromId("TSC_941t"));
            });
            R.Keep(74675, "TSC_941t");
            On(R, 72592, "TSC_942", (game, controller, source) => Dredge(game, controller, source, card =>
            {
                if (card is Minion) Buff(game, source, card, 1, 1);
                else if (card is Weapon) Enchant(game, source, "AV_244e", card);
            }));
            On(R, 72594, "TSC_943", (game, controller, source) =>
            {
                var weapons = controller.HandZone.Concat(controller.DeckZone).Where(c => c is Weapon).ToList();
                if (controller.Hero.Weapon != null) weapons.Add(controller.Hero.Weapon);
                foreach (var weapon in weapons) Enchant(game, source, "AV_244e", weapon);
            });
            On(R, 72632, "TSC_944", (game, controller, source) =>
            {
                var pool = Remix2019.Pool(game, source, c => IsMinion(c) && c.Cost >= 5);
                if (pool.Length == 0) return;
                int count = controller.DeckZone.Count;
                foreach (var old in controller.DeckZone.ToArray()) controller.SetasideZone.Add(controller.DeckZone.Remove(old));
                for (int i = 0; i < count; i++)
                {
                    var minion = Entity.FromCard(controller, Pick(game, pool), creator: source);
                    controller.DeckZone.Add(minion);
                    Enchant(game, source, "TSC_944e", minion);
                }
            });
            R.Token(74893, "TSC_944e", new Power { Enchant = new Enchant(Effects.SetCost(5)) });
            On(R, 75631, "TID_714", (game, controller, source) => Dredge(game, controller, source, card =>
                controller.Hero.GainArmor((IPlayable)source, card.Cost)));
            At(R, 75635, "TID_716", (game, controller, source, target) =>
            {
                if (target is ICharacter victim) Damage(source, victim, 5);
                controller.Hero.GainArmor((IPlayable)source, 8);
            }, Targets((PlayReq.REQ_TARGET_IF_AVAILABLE, 0)));
        }

        private static void Neutrals(Remix2019Registrar R)
        {
            bool Mech(Card card) => IsMinion(card) && card.IsRace(Race.MECHANICAL);

            Rattle(R, 71688, "TSC_001", (game, controller, source) => Damage(source, controller.Opponent.Hero, 4));
            R.Card(71690, "TSC_002", new Power { Trigger = new Trigger(TriggerType.AFTER_ATTACK)
            {
                TriggerSource = TriggerSource.HERO,
                SingleTask = Run((game, controller, source, target, stack) =>
                {
                    foreach (var enemy in Enemies(controller)) Damage(source, enemy, 1);
                })
            } });
            R.Token(73788, "TSC_647e", new Power());
            foreach (var (number, sleeper) in new[] { (71695, "TSC_007"), (71729, "TSC_013"), (72938, "TSC_647") })
                R.Card(number, sleeper, new Power(), card => card.Dormant = new DormantDefinition(1, "TSC_647e"));
            Held(R, 71701, "TSC_017", (game, controller, source) =>
            {
                if (RemixIf.SpellWhileHeld(source)) Damage(source, Pick(game, Enemies(controller)), 3);
            }, RemixKit.GlowsWhen(RemixIf.SpellWhileHeld));
            On(R, 72021, "TSC_034", (game, controller, source) =>
            {
                for (int i = 0; i < 3; i++) Draw(game, controller, c => c is Minion && c.Card.IsRace(Race.MURLOC));
            });
            R.Keep(72648, "TSC_053");
            Held(R, 73792, "TSC_064", (game, controller, source) =>
            {
                if (RemixIf.ThreeSpellsWhileHeld(source))
                    foreach (var enemy in Enemies(controller)) Damage(source, enemy, 3);
            }, RemixKit.GlowsWhen(RemixIf.ThreeSpellsWhileHeld));
            R.Card(73799, "TSC_065", new Power(), card => card.SetPrintedCantAttack());
            On(R, 72417, "TSC_632", (game, controller, source) =>
            {
                var mechs = controller.HandZone.Where(c => Mech(c.Card)).ToArray();
                if (mechs.Length > 0) Buff(game, source, Pick(game, mechs), 1, 1);
            });
            R.Card(72509, "TSC_638", new Power { Trigger = Piranha() });
            foreach (var (number, id) in new[] { (80169, "TSC_638t"), (80170, "TSC_638t2"), (80171, "TSC_638t3"), (80172, "TSC_638t4") })
                R.Card(number, id, new Power { Trigger = Piranha() });
            R.Card(72586, "TSC_640", new Power
            {
                PowerTask = new SummonTask("TSC_638t"),
                DeathrattleTask = new SummonTask("TSC_638t", SummonSide.DEATHRATTLE)
            });
            Rattle(R, 72931, "TSC_645", (game, controller, source) =>
            {
                var pool = Remix2019.Pool(game, source, c => Mech(c) && c.Cost <= 3);
                for (int i = 0; i < 2 && pool.Length > 0; i++) Summon(game, controller, source, Pick(game, pool));
            });
            On(R, 72932, "TSC_646", (game, controller, source) =>
            {
                if (!RemixIf.ControlMech(source)) return;
                for (int i = 0; i < 2; i++) Summon(game, controller, source, Cards.FromId("TSC_646t"));
            }, RemixKit.GlowsWhen(RemixIf.ControlMech));
            R.Keep(72934, "TSC_646t");
            At(R, 73068, "TSC_649", (game, controller, source, target) =>
            {
                if (!(target is Minion mech)) return;
                Summon(game, controller, source, mech.Card, born =>
                {
                    RemixKit.GainRush(born);
                    born.HasWindfury = true;
                    born.HasDivineShield = true;
                });
            }, card => Targets((PlayReq.REQ_TARGET_IF_AVAILABLE, 0), (PlayReq.REQ_MINION_TARGET, 0),
                (PlayReq.REQ_FRIENDLY_TARGET, 0), (PlayReq.REQ_TARGET_WITH_RACE, (int)Race.MECHANICAL))(card));
            On(R, 71917, "TSC_823", (game, controller, source) => new AddEnchantmentTask("TSC_823e", EntityType.CONTROLLER).Process(game, controller, source, null));
            Lasting(R, 71918, "TSC_823e", NextSpellDiscount.HandAura(Effects.ReduceCost(1)));
            Held(R, 71940, "TSC_826", (game, controller, source) =>
            {
                if (RemixIf.SpellWhileHeld(source))
                    Draw(game, controller, c => c is Minion && c.Card.IsRace(Race.NAGA));
            }, RemixKit.GlowsWhen(RemixIf.SpellWhileHeld));
            R.Card(71944, "TSC_827", new Power { Trigger = new Trigger(TriggerType.AFTER_CAST)
            {
                TriggerSource = TriggerSource.FRIENDLY,
                SingleTask = Run((game, controller, source, target, stack) => Enchant(game, source, "TSC_827e", (IPlayable)source))
            } });
            R.Token(75175, "TSC_827e", new Power
            {
                Enchant = new Enchant(Effects.Attack_N(1)),
                Trigger = new Trigger(TriggerType.TURN_START)
                {
                    TriggerSource = TriggerSource.FRIENDLY,
                    SingleTask = Run((game, controller, source, target, stack) => ((Enchantment)source).Remove())
                }
            });
            R.Card(71949, "TSC_829", new Power { Aura = new AdaptiveCostEffect(p => p.Game.HistoryFacts.Query.Plays()
                .Where(f => f.ControllerId == p.Controller.Id && p.Game.HistoryEntity(f.EntityId) is IPlayable played && IsSpell(played.Card))
                .Sum(f => f.PaidCost)) });
            On(R, 71781, "TSC_908", (game, controller, source) =>
            {
                var hand = controller.HandZone.Where(c => c != source).ToArray();
                var bottom = controller.DeckZone.Take(hand.Length).ToArray();
                foreach (var card in bottom) controller.DeckZone.Remove(card);
                foreach (var card in hand)
                {
                    controller.HandZone.Remove(card);
                    controller.DeckZone.Add(card, 0);
                }
                foreach (var card in bottom) Generic.AddHandPhase.Invoke(controller, card);
            });
            On(R, 72105, "TSC_909", (game, controller, source) => Dredge(game, controller, source));
            On(R, 72109, "TSC_911", (game, controller, source) =>
                Dredge(game, controller, source, card => Enchant(game, source, "AV_114e", card)));
            Rattle(R, 72212, "TSC_919", (game, controller, source) => Bottom(controller, source, "TSC_919t"));
            R.Keep(72213, "TSC_919t");
            On(R, 72333, "TSC_926", (game, controller, source) =>
            {
                foreach (var minion in AllMinions(game).Where(m => m != source)) minion.Silence();
            });
            R.Card(72338, "TSC_928", new Power { Trigger = new Trigger(TriggerType.AFTER_SUMMON)
            {
                TriggerSource = TriggerSource.FRIENDLY,
                SingleTask = Run((game, controller, source, target, stack) =>
                {
                    var summoned = target as Minion ?? game.CurrentEventData?.EventSource as Minion;
                    if (summoned != null && summoned != source && summoned.Card.IsRace(Race.MECHANICAL))
                        Buff(game, source, (IPlayable)source, 1, 1);
                })
            } });
            Rattle(R, 72504, "TSC_935", (game, controller, source) =>
            {
                for (int i = 0; i < 2; i++) Generic.Draw(controller.Opponent);
            });
            R.Card(72583, "TSC_938", new Power { DeathrattleTask = new DrawTask() });
            On(R, 74652, "TSC_960", (game, controller, source) => Summon(game, controller, source, ((IPlayable)source).Card));
            On(R, 75579, "TID_710", (game, controller, source) =>
            {
                foreach (var minion in controller.DeckZone.Where(c => c is Minion && c.Card[GameTag.BATTLECRY] == 1).ToArray())
                    Buff(game, source, minion, 1, 1);
            });
            R.Card(71646, "TID_713", new Power { Trigger = new Trigger(TriggerType.TAKE_DAMAGE)
            {
                TriggerSource = TriggerSource.SELF,
                SingleTask = Run((game, controller, source, target, stack) =>
                {
                    if (game.CurrentEventData?.EventNumber == 1) ((Minion)source).Destroy();
                })
            } });
        }

        private static Trigger Piranha() => new Trigger(TriggerType.AFTER_SUMMON)
        {
            TriggerSource = TriggerSource.FRIENDLY,
            SingleTask = Run((game, controller, source, target, stack) =>
            {
                var summoned = target as Minion ?? game.CurrentEventData?.EventSource as Minion;
                if (summoned != null && summoned != source && summoned.Card.Name == "Piranha Swarmer")
                    Buff(game, source, (IPlayable)source, 1, 0);
            })
        };
    }
}
