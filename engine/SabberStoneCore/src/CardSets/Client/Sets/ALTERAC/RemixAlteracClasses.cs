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
    internal static partial class RemixAlterac
    {
        private const int Fel = 7;

        // The counts these cards print (RemixKit.Shows) and act on.
        // Bearon Gla'shear: Frost spells its owner has cast this game.
        private static int FrostCast(IPlayable card) => Played(card.Controller).Count(p => School(p.Card, Frost));
        // SI:7 Smuggler: a 1-Cost minion, 1 more for each other SI:7 card its owner has played this game (up to 10).
        private static int SmugglerCost(IPlayable card) => Math.Min(10, 1 + Played(card.Controller)
            .Count(p => p.EntityId != card.Id && p.Card.Name?.StartsWith("SI:7", StringComparison.Ordinal) == true));
        // Captain Galvangar: the Armor its owner's hero has gained this game (a player-tag threshold, tag 1828).
        private static int ArmorGained(IPlayable card) => card.Game.HistoryFacts.Query.ArmorGains()
            .Where(f => f.EntityId == card.Controller.Hero.Id).Sum(f => f.Amount);
        // The card's effect and its hand glow (RemixKit.GlowsWhen) read this one rule.
        private static bool Gained15Armor(IEntity source) => ArmorGained((IPlayable)source) >= 15;

        private static void Rogue(Remix2019Registrar R)
        {
            bool OtherClass(Controller controller, Card card) =>
                card.Class != controller.HeroClass && card.Class != CardClass.NEUTRAL;

            R.Card(66874, "AV_201", new Power { ComboTask = Run((game, controller, source, target, stack) =>
                Buff(game, source, (IPlayable)source, 3, 0)) });
            R.Card(70396, "AV_400", new Power { PowerTask = new AddEnchantmentTask("AV_400e", EntityType.CONTROLLER) });
            R.Token(70398, "AV_400e", new Power
            {
                Aura = new Aura(AuraType.CONTROLLER, new Effect(GameTag.EXTRA_DEATHRATTLES_BASE, EffectOperator.SET, 1)),
                Trigger = new Trigger(TriggerType.TURN_END)
                {
                    SingleTask = Run((game, controller, source, target, stack) =>
                    {
                        var timer = (Enchantment)source;
                        if (++timer[GameTag.TAG_SCRIPT_DATA_NUM_2] >= 3) timer.Remove();
                    })
                }
            });
            R.Card(70488, "AV_402", new Power { HonorableKillTask = Run((game, controller, source, target, stack) =>
            {
                // remix 8.45: never a card only an adventure boss plays (Actions.AdventureCardRules).
                if (controller.Opponent.DeckZone.Count > 0 && !AdventureCardRules.BossOnly(controller.Opponent.DeckZone.TopCard.Card))
                    AddToHand(controller, source, controller.Opponent.DeckZone.TopCard.Card);
            }) });
            R.Card(70202, "AV_710", new Power { PowerTask = Run((game, controller, source, target, stack) =>
                Discover(game, controller, source, Remix2019.Pool(game, source, c => IsMinion(c)
                        && c[GameTag.DEATHRATTLE] == 1 && OtherClass(controller, c)),
                    ChoiceAction.HAND, new AddEnchantmentTask("AV_710e", EntityType.TARGET))) });
            R.Token(70209, "AV_710e", new Power { Enchant = new Enchant(Effects.ReduceCost(2)) });
            R.Card(70203, "AV_711", new Power { PowerTask = Run((game, controller, source, target, stack) =>
            {
                if (RemixIf.HoldingAnotherClass(source))
                    Summon(game, controller, source, ((IPlayable)source).Card);
            }) }, RemixKit.GlowsWhen(RemixIf.HoldingAnotherClass));
            R.Card(71294, "ONY_030", new Power { PowerTask = Run((game, controller, source, target, stack) =>
            {
                int cost = SmugglerCost((IPlayable)source);
                var pool = Remix2019.Pool(game, source, c => IsMinion(c) && c.Cost == cost);
                if (pool.Length > 0) Summon(game, controller, source, Pick(game, pool));
            }) }, Shows(SmugglerCost));
            R.Card(71289, "ONY_032", new Power
            {
                PowerTask = Run((game, controller, source, target, stack) =>
                {
                    if (target is ICharacter victim) Damage(source, victim, 3, true);
                }),
                HonorableKillTask = Run((game, controller, source, target, stack) =>
                    Discover(game, controller, source, Remix2019.Pool(game, source, c => IsSpell(c) && OtherClass(controller, c))))
            }, Targets((PlayReq.REQ_TARGET_TO_PLAY, 0)));
        }

        private static void Shaman(Remix2019Registrar R)
        {
            R.Card(67192, "AV_107", new Power { PowerTask = Run((game, controller, source, target, stack) =>
                Discover(game, controller, source, DiscoverPool(game, source, controller.HeroClass, c => IsMinion(c) && c.Cost == 8),
                    ChoiceAction.SUMMON, new CustomTask((g2, c2, s2, t2, st2) =>
                    {
                        if (t2 is Minion frozen) frozen.IsFrozen = true;
                    }))) });
            R.Card(67751, "AV_250", new Power { PowerTask = Run((game, controller, source, target, stack) =>
            {
                var next = target as Minion;
                var done = new System.Collections.Generic.HashSet<int>();
                while (next != null)
                {
                    done.Add(next.Id);
                    Damage(source, next, 1, true);
                    next.IsFrozen = true;
                    if (next.Health <= 0) return;
                    var others = Foes(controller).Where(m => !done.Contains(m.Id)).ToArray();
                    next = others.Length == 0 ? null : Pick(game, others);
                }
            }) }, Targets((PlayReq.REQ_TARGET_TO_PLAY, 0), (PlayReq.REQ_MINION_TARGET, 0)));
            R.Card(67761, "AV_251", new Power { Trigger = new Trigger(TriggerType.FROZEN)
            {
                TriggerSource = TriggerSource.ENEMY,
                SingleTask = Run((game, controller, source, target, stack) =>
                {
                    var hit = target as ICharacter ?? game.CurrentEventData?.EventTarget as ICharacter;
                    if (hit != null && hit.Controller != controller) Damage(source, hit, 3);
                })
            } });
            R.Card(67769, "AV_255", new Power { PowerTask = Run((game, controller, source, target, stack) =>
            {
                foreach (var minion in AllMinions(game).Where(m => m != source)) minion.IsFrozen = true;
            }) });
            R.Card(67778, "AV_257", new Power { PowerTask = Run((game, controller, source, target, stack) =>
            {
                int casts = FrostCast((IPlayable)source);
                for (int i = 0; i < casts && !controller.BoardZone.IsFull; i++)
                    Summon(game, controller, source, Cards.FromId("AV_257t"));
            }) }, Shows(FrostCast));
            Func<Trigger> freezes = () => new Trigger(TriggerType.DEAL_DAMAGE)
            {
                TriggerSource = TriggerSource.SELF,
                SingleTask = Run((game, controller, source, target, stack) =>
                {
                    if (game.CurrentEventData?.EventTarget is ICharacter hit) hit.IsFrozen = true;
                })
            };
            R.Card(72818, "AV_257t", new Power { Trigger = freezes() });
            R.Card(67833, "AV_259", new Power
            {
                PowerTask = Run((game, controller, source, target, stack) =>
                {
                    if (target is ICharacter victim) Damage(source, victim, 3, true);
                }),
                HonorableKillTask = new AddEnchantmentTask("AV_259e", EntityType.OP_CONTROLLER)
            }, Targets((PlayReq.REQ_TARGET_TO_PLAY, 0)));
            R.Token(81891, "AV_259e", OpponentCostsMore(2, SelfCondition.IsSpell, TriggerType.CAST_SPELL));
            R.Card(67861, "AV_260", new Power { PowerTask = Run((game, controller, source, target, stack) =>
                AddToHand(controller, source, Cards.FromId("AV_266"))) });
            R.Card(67932, "AV_266", new Power { PowerTask = Run((game, controller, source, target, stack) =>
            {
                if (target is Minion minion) minion.IsFrozen = true;
                Generic.Draw(controller);
            }) }, Targets((PlayReq.REQ_TARGET_TO_PLAY, 0), (PlayReq.REQ_MINION_TARGET, 0)));
            Objective(R, 68187, "AV_268", 70229, "AV_127e", (game, controller, source) =>
                Summon(game, controller, source, Cards.FromId("AV_257t")));
            R.Card(71234, "ONY_011", new Power { PowerTask = Run((game, controller, source, target, stack) =>
            {
                for (int i = 10 + controller.CurrentSpellPower; i > 0; i--)
                {
                    var foes = Foes(controller);
                    if (foes.Length == 0) return;
                    Damage(source, Pick(game, foes), 1);
                }
            }) }, card => card.Overload = 1);
            R.Card(71235, "ONY_012", new Power { PowerTask = new AddEnchantmentTask("ONY_012e", EntityType.TARGET) },
                Targets((PlayReq.REQ_TARGET_TO_PLAY, 0), (PlayReq.REQ_MINION_TARGET, 0)));
            R.Token(71524, "ONY_012e", new Power
            {
                Enchant = new Enchant(new Effect(GameTag.DEATHRATTLE, EffectOperator.SET, 1),
                    new Effect(GameTag.SPELLPOWER, EffectOperator.ADD, 1), Effects.Attack_N(1), Effects.Health_N(2)),
                DeathrattleTask = new SummonTask("ONY_012t", SummonSide.DEATHRATTLE)
            });
            R.Keep(71525, "ONY_012t");
            R.Card(71236, "ONY_013", new Power { PowerTask = Run((game, controller, source, target, stack) =>
            {
                controller.Hero.TakeHeal((IPlayable)source, 5);
                var spells = controller.HandZone.Where(c => c is Spell).ToArray();
                if (spells.Length > 0) Enchant(game, source, "AV_710e", Pick(game, spells));
            }) });
        }

        private static void Warlock(Remix2019Registrar R)
        {
            R.Card(69986, "AV_277", new Power { PowerTask = new AddCardTo("AV_316t4", EntityType.DECK, 4) });
            R.Card(69987, "AV_316t4", new Power
            {
                PowerTask = new SummonTask("AV_316t"),
                TopdeckTask = ComplexTask.DrawAfter(new SummonTask("AV_316t"))
            });
            R.Keep(67773, "AV_316t");
            R.Card(70003, "AV_281", new Power { PowerTask = Run((game, controller, source, target, stack) =>
            {
                int amount = 2;
                Draw(game, controller, c => c is Spell, card => { if (School(card.Card, Fel)) amount = 3; });
                foreach (var foe in EnemyCharacters(controller)) Damage(source, foe, amount, true);
            }) });
            R.Card(70107, "AV_285", new Power { PowerTask = Run((game, controller, source, target, stack) =>
            {
                for (int i = 5 + controller.CurrentSpellPower; i > 0; i--)
                {
                    var foes = Foes(controller);
                    if (foes.Length == 0) return;
                    Damage(source, Pick(game, foes), 1);
                }
            }) }, card => card.Tags[GameTag.ECHO] = 1);
            R.Card(70118, "AV_286", new Power { PowerTask = Run((game, controller, source, target, stack) =>
            {
                var spells = controller.HandZone.OfType<Spell>()
                    .Where(s => School(s.Card, Fel) && !s.Card.IsSecret && !s.Card.ChooseOne).ToArray();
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
                Generic.CastSpell.Invoke(controller, game, spell, aim, 0);
            }) });
            R.Card(67826, "AV_308", new Power { PowerTask = Run((game, controller, source, target, stack) =>
            {
                // "Choose a Fel spell in your hand": the player picks which one is copied.
                var spells = controller.HandZone.Where(c => School(c.Card, Fel)).Select(c => c.Card)
                    .Distinct(SabberStoneCore.Identity.CardIdentity.Comparer).ToArray();
                if (spells.Length > 0) Discover(game, controller, source, spells, ChoiceAction.HAND);
            }) });
            R.Card(67756, "AV_312", new Power { PowerTask = Run((game, controller, source, target, stack) =>
            {
                if (!(target is Minion own)) return;
                int cost = own.Card.Cost + 1;
                own.Destroy();
                game.DeathProcessingAndAuraUpdate();
                var found = controller.DeckZone.Where(c => c is Minion && c.Card.Cost == cost).ToArray();
                if (found.Length == 0 || controller.BoardZone.IsFull) return;
                var one = (Minion)controller.DeckZone.Remove(Pick(game, found));
                Generic.SummonBlock.Invoke(game, one, -1, source);
            }) }, Targets((PlayReq.REQ_TARGET_IF_AVAILABLE, 0), (PlayReq.REQ_MINION_TARGET, 0), (PlayReq.REQ_FRIENDLY_TARGET, 0),
                (PlayReq.REQ_NONSELF_TARGET, 0)));
            R.Card(67757, "AV_313", new Power
            {
                PowerTask = Run((game, controller, source, target, stack) =>
                {
                    foreach (var foe in Foes(controller)) Damage(source, foe, 1);
                }),
                HonorableKillTask = Run((game, controller, source, target, stack) =>
                {
                    if (target is Minion dead) Buff(game, source, (IPlayable)source, dead.AttackDamage, 0);
                })
            });
            Objective(R, 72440, "AV_657", 72498, "AV_657e", (game, controller, source) =>
            {
                var mine = Mine(controller);
                if (mine.Length == 0) return;
                int low = mine.Min(m => m.AttackDamage);
                Pick(game, mine.Where(m => m.AttackDamage == low).ToArray()).Destroy();
                game.DeathProcessingAndAuraUpdate();
                Summon(game, controller, source, Cards.FromId("AV_657t"));
            });
            R.Keep(72441, "AV_657t");
            R.Card(67758, "ONY_033", new Power { PowerTask = Run((game, controller, source, target, stack) =>
            {
                foreach (var foe in Foes(controller))
                {
                    var imp = Summon(game, controller, source, Cards.FromId("AV_316t"));
                    if (imp == null) return;
                    if (foe.Health > 0 && !foe.ToBeDestroyed) Adventures.DungeonRun.BossHelpers.ForcedAttack(imp, foe);
                    game.DeathProcessingAndAuraUpdate();
                }
            }) });
            R.Card(71292, "ONY_034", new Power { PowerTask = Run((game, controller, source, target, stack) =>
            {
                for (int i = 0; i < 3; i++)
                    Generic.ShuffleIntoDeck(controller.Opponent, source,
                        Entity.FromCard(controller.Opponent, Cards.FromId("ONY_034t"), creator: source));
            }) });
            // Agony: its owner takes the next Fatigue damage, and draws again.
            ISimpleTask agony = Run((game, controller, source, target, stack) =>
            {
                controller.Hero.Fatigue += 1;
                Damage(controller.Hero, controller.Hero, controller.Hero.Fatigue);
            });
            R.Card(71291, "ONY_034t", new Power { PowerTask = agony, TopdeckTask = ComplexTask.DrawAfter(agony) });
        }

        private static void Warrior(Remix2019Registrar R)
        {
            R.Card(67193, "AV_108", new Power
            {
                Aura = new AdaptiveCostEffect(p => p.Controller.Hero.Armor),
                PowerTask = Run((game, controller, source, target, stack) =>
                {
                    foreach (var minion in AllMinions(game)) Damage(source, minion, 5, true);
                })
            });
            R.Card(67194, "AV_109", new Power { PowerTask = Run((game, controller, source, target, stack) =>
            {
                controller.Hero.GainArmor((IPlayable)source, 10);
                Enchant(game, source, "AV_109e", controller.Hero);
            }) });
            R.Token(71035, "AV_109e", new Power { Trigger = new Trigger(TriggerType.TURN_START)
            {
                TriggerSource = TriggerSource.FRIENDLY,
                SingleTask = Run((game, controller, source, target, stack) =>
                {
                    var chill = (Enchantment)source;
                    var hero = chill.Target.Controller.Hero;
                    hero.Armor = Math.Max(0, hero.Armor - 5);
                    chill.Remove();
                })
            } });
            R.Card(70012, "AV_119", new Power { PowerTask = Run((game, controller, source, target, stack) =>
            {
                foreach (var minion in controller.HandZone.Where(c => c is Minion).ToArray())
                    for (int i = CostRules.FlooredReduction(2, 1, minion.Cost); i > 0; i--) Enchant(game, source, "AV_119e", minion);
            }) });
            R.Token(70013, "AV_119e", new Power { Enchant = new Enchant(Effects.ReduceCost(1)) { IsOneTurnEffect = true } });
            R.Card(70282, "AV_145", new Power { PowerTask = Run((game, controller, source, target, stack) =>
            {
                if (!Gained15Armor(source) || !(source is Minion me)) return;
                Buff(game, source, me, 3, 3);
                RemixKit.GainCharge(me);
            }) }, RemixKit.GlowsWhen(Gained15Armor, ShowsPlayerCount(ArmorGained)));
            R.Card(68244, "AV_321", new Power { Trigger = new Trigger(TriggerType.AFTER_PLAY_MINION)
            {
                TriggerSource = TriggerSource.FRIENDLY,
                Condition = new SelfCondition(p => p is Minion m && m.HasTaunt),
                SingleTask = Run((game, controller, source, target, stack) =>
                {
                    if (game.CurrentEventData?.EventSource != source) Generic.Draw(controller);
                })
            } });
            R.Card(68246, "AV_322", new Power { PowerTask = Run((game, controller, source, target, stack) =>
            {
                if (!(target is Minion hurt)) return;
                hurt.Destroy();
                foreach (var minion in AllMinions(game).Where(m => m != hurt)) minion.IsFrozen = true;
            }) }, Targets((PlayReq.REQ_TARGET_TO_PLAY, 0), (PlayReq.REQ_MINION_TARGET, 0), (PlayReq.REQ_DAMAGED_TARGET, 0)));
            R.Card(68255, "AV_323", new Power { PowerTask = Run((game, controller, source, target, stack) =>
            {
                for (int i = 0; i < 2; i++) AddToHand(controller, source, Cards.FromId("AV_323t"));
            }) });
            R.Keep(71040, "AV_323t");
            R.Card(73459, "AV_565", new Power { HonorableKillTask = Run((game, controller, source, target, stack) =>
                Draw(game, controller, c => c is Weapon)) });
            Objective(R, 72460, "AV_660", 71376, "AV_262e2", (game, controller, source) =>
            {
                foreach (var minion in AllMinions(game)) Damage(source, minion, 1);
            });
            R.Card(71249, "ONY_023", new Power { PowerTask = new AddEnchantmentTask("ONY_023e", EntityType.HERO) });
            R.Token(71262, "ONY_023e", new Power { Enchant = new Enchant(Effects.Attack_N(10),
                new Effect(GameTag.CANNOT_ATTACK_HEROES, EffectOperator.SET, 1)) { IsOneTurnEffect = true } });
            R.Card(71250, "ONY_024", new Power { PowerTask = Run((game, controller, source, target, stack) =>
            {
                if (target is Minion victim && controller.Hero.Armor > 0) Damage(source, victim, controller.Hero.Armor);
            }) }, Targets((PlayReq.REQ_TARGET_IF_AVAILABLE, 0), (PlayReq.REQ_MINION_TARGET, 0), (PlayReq.REQ_ENEMY_TARGET, 0)));
            R.Card(71251, "ONY_025", new Power { PowerTask = Run((game, controller, source, target, stack) =>
            {
                if (!(target is Minion minion)) return;
                Buff(game, source, minion, 2, 1);
                RemixKit.GainRush(minion);
            }) }, Targets((PlayReq.REQ_TARGET_TO_PLAY, 0), (PlayReq.REQ_MINION_TARGET, 0)));
        }

        private static void Neutrals(Remix2019Registrar R)
        {
            R.Card(66875, "AV_100", new Power { PowerTask = Run((game, controller, source, target, stack) =>
            {
                var deck = controller.DeckZone.OfType<Minion>().ToArray();
                int own = ((IPlayable)source).Card.Cost;
                if (!RemixIf.CostsMoreThanDeckMinions(source) || controller.BoardZone.IsFull) return;
                var one = (Minion)controller.DeckZone.Remove(Pick(game, deck));
                Generic.SummonBlock.Invoke(game, one, -1, source);
            }) }, RemixKit.GlowsWhen(RemixIf.CostsMoreThanDeckMinions));
            R.Card(66880, "AV_101", new Power { PowerTask = Run((game, controller, source, target, stack) =>
                Draw(game, controller, c => School(c.Card, Frost))) });
            R.Card(66887, "AV_102", new Power { DeathrattleTask = Run((game, controller, source, target, stack) =>
            {
                foreach (var foe in Some(game, Foes(controller), 2)) foe.IsFrozen = true;
            }) });
            R.Card(67352, "AV_112", new Power { PowerTask = Run((game, controller, source, target, stack) =>
            {
                if (RemixIf.HoldingFrostSpell(source)) controller.Hero.GainArmor((IPlayable)source, 5);
            }) }, RemixKit.GlowsWhen(RemixIf.HoldingFrostSpell));
            R.Card(70219, "AV_121", new Power { HonorableKillTask = Run((game, controller, source, target, stack) =>
                Buff(game, source, (IPlayable)source, 2, 0)) });
            R.Card(70220, "AV_122", new Power { HonorableKillTask = Run((game, controller, source, target, stack) =>
            {
                foreach (var other in Mine(controller).Where(m => m != source)) other.HasDivineShield = true;
            }) });
            R.Card(70223, "AV_124", new Power { HonorableKillTask = new SummonTask("AV_211t") });
            R.Card(70226, "AV_126", new Power { PowerTask = Run((game, controller, source, target, stack) =>
            {
                var foes = Foes(controller);
                if (RemixIf.OpponentTwoMinions(source))
                    foreach (var foe in foes) Damage(source, foe, 1);
            }) }, RemixKit.GlowsWhen(RemixIf.OpponentTwoMinions));
            R.Card(70227, "AV_127", new Power { Trigger = new Trigger(TriggerType.AFTER_CAST)
            {
                TriggerSource = TriggerSource.FRIENDLY,
                SingleTask = Run((game, controller, source, target, stack) =>
                {
                    if (game.CurrentEventData?.EventSource is Spell spell && School(spell.Card, Frost))
                        Buff(game, source, (IPlayable)source, 2, 2);
                })
            } });
            R.Card(70228, "AV_128", new Power { Trigger = new Trigger(TriggerType.AFTER_CAST)
            {
                TriggerSource = TriggerSource.FRIENDLY,
                SingleTask = Run((game, controller, source, target, stack) =>
                {
                    if (game.CurrentEventData?.EventSource is Spell spell && School(spell.Card, Fire)
                        && source is Minion mammoth) mammoth[GameTag.CANT_ATTACK] = 0;
                })
            } }, card => card.SetPrintedCantAttack());
            R.Card(70231, "AV_129", new Power { Trigger = new Trigger(TriggerType.TAKE_DAMAGE)
            {
                TriggerSource = TriggerSource.SELF,
                SingleTask = Run((game, controller, source, target, stack) =>
                {
                    foreach (var minion in Mine(controller)) Buff(game, source, minion, 1, 0);
                })
            } });
            R.Card(70232, "AV_130", new Power { DeathrattleTask = Run((game, controller, source, target, stack) =>
            {
                foreach (var minion in controller.HandZone.Where(c => c is Minion).ToArray()) Buff(game, source, minion, 2, 2);
            }) });
            R.Card(70234, "AV_131", new Power
            {
                PowerTask = Run((game, controller, source, target, stack) =>
                {
                    if (target is ICharacter victim) Damage(source, victim, 3);
                }),
                HonorableKillTask = Run((game, controller, source, target, stack) =>
                    Buff(game, source, (IPlayable)source, 3, 3))
            }, Targets((PlayReq.REQ_TARGET_IF_AVAILABLE, 0)));
            R.Card(70235, "AV_132", new Power { HonorableKillTask = Run((game, controller, source, target, stack) =>
                Damage(source, controller.Opponent.Hero, 8)) });
            R.Card(70236, "AV_133", new Power { Trigger = new Trigger(TriggerType.DEAL_DAMAGE)
            {
                TriggerSource = TriggerSource.SELF,
                SingleTask = Run((game, controller, source, target, stack) =>
                {
                    if (game.CurrentEventData?.EventTarget is ICharacter hit) hit.IsFrozen = true;
                })
            } });
            R.Card(70238, "AV_134", new Power { Aura = new AdaptiveCostEffect(p => p.Controller.NumCardsPlayedThisTurn) });
            R.Card(70239, "AV_135", new Power { Aura = new AdaptiveCostEffect(p =>
            {
                var query = p.Game.HistoryFacts.Query;
                var last = query.PreviousTurnOf(p.Controller.Opponent.Id);
                int taken = query.HeroDamageTaken(p.Controller.Id, last);
                return taken >= 5 ? p.Card.Cost - 1 : 0;
            }) });
            R.Card(70240, "AV_136", new Power { PowerTask = Run((game, controller, source, target, stack) =>
            {
                for (int i = 0; i < 2; i++) AddToHand(controller, source, Cards.FromId("AV_136t"));
            }) });
            R.Card(71424, "AV_136t", new Power { PowerTask = Run((game, controller, source, target, stack) =>
            {
                if (target is Minion minion) Buff(game, source, minion, 0, 2);
            }) }, Targets((PlayReq.REQ_TARGET_TO_PLAY, 0), (PlayReq.REQ_MINION_TARGET, 0)));
            R.Card(70241, "AV_137", new Power { Trigger = new Trigger(TriggerType.AFTER_CAST)
            {
                TriggerSource = TriggerSource.ENEMY,
                SingleTask = Run((game, controller, source, target, stack) =>
                    Summon(game, controller, source, ((IPlayable)source).Card))
            } });
            R.Card(70243, "AV_138", new Power { PowerTask = Run((game, controller, source, target, stack) =>
            {
                if (target is Minion legend) legend.Destroy();
            }) }, Targets((PlayReq.REQ_TARGET_IF_AVAILABLE, 0), (PlayReq.REQ_MINION_TARGET, 0), (PlayReq.REQ_ENEMY_TARGET, 0),
                (PlayReq.REQ_LEGENDARY_TARGET, 0)));
            R.Card(70255, "AV_141t", new Power { Aura = new AdaptiveCostEffect(p => p.Controller.Hero.Health <= 15 ? 5 : 0) });
            R.Card(70257, "AV_142t", new Power { PowerTask = Run((game, controller, source, target, stack) =>
            {
                int mana = controller.RemainingMana;
                controller.UsedMana += mana - controller.TemporaryMana;
                controller.TemporaryMana = 0;
                if (!(source is Minion me)) return;
                for (int i = 0; i < mana; i++)
                    switch (Pick(game, new[] { 0, 1, 2, 3 }))
                    {
                        case 0: Buff(game, source, me, 2, 2); break;
                        case 1: RemixKit.GainRush(me); break;
                        case 2: me.HasDivineShield = true; break;
                        default: me.HasTaunt = true; break;
                    }
            }) });
            R.Card(70258, "AV_143", new Power
            {
                Trigger = new Trigger(TriggerType.TAKE_DAMAGE)
                {
                    TriggerSource = TriggerSource.SELF,
                    SingleTask = Run((game, controller, source, target, stack) =>
                    {
                        if (source is Minion me && me.Health == 0 && game.CurrentPlayer != controller)
                            me[GameTag.TAG_SCRIPT_DATA_NUM_1] = 1;
                    })
                },
                DeathrattleTask = Run((game, controller, source, target, stack) =>
                {
                    if (((IPlayable)source)[GameTag.TAG_SCRIPT_DATA_NUM_1] == 0)
                        Summon(game, controller, source, ((IPlayable)source).Card);
                })
            });
            R.Card(67217, "AV_215", new Power { HonorableKillTask = Run((game, controller, source, target, stack) =>
            {
                if (source is Minion me) me.HasWindfury = true;
            }) });
            R.Card(67233, "AV_219", new Power { PowerTask = Run((game, controller, source, target, stack) =>
            {
                for (int i = 0; i < 2; i++) AddToHand(controller, source, Cards.FromId("AV_219t"));
            }) });
            R.Keep(67247, "AV_219t");
            R.Card(67237, "AV_222", new Power { PowerTask = Run((game, controller, source, target, stack) =>
            {
                for (int wave = 0; wave < 30; wave++)
                {
                    bool died = false;
                    game.PowerHistory?.Wave();
                    foreach (var minion in AllMinions(game).Where(m => m != source && m.Health > 0).ToArray())
                    {
                        Damage(source, minion, 1);
                        died |= minion.Health <= 0;
                    }
                    game.DeathProcessingAndAuraUpdate();
                    if (!died) return;
                }
            }) });
            R.Card(67239, "AV_223", new Power { PowerTask = Run((game, controller, source, target, stack) =>
            {
                var deck = controller.DeckZone.OfType<Minion>().ToArray();
                int own = ((IPlayable)source).Card.Cost;
                if (!RemixIf.CostsLessThanDeckMinions(source)) return;
                foreach (var minion in deck) Enchant(game, source, "AV_223e", minion);
            }) }, RemixKit.GlowsWhen(RemixIf.CostsLessThanDeckMinions));
            R.Token(75852, "AV_223e", new Power { Enchant = new Enchant(Effects.ReduceCost(3)) });
            R.Card(67375, "AV_238", new Power { Trigger = new Trigger(TriggerType.AFTER_PLAY_MINION)
            {
                TriggerSource = TriggerSource.ENEMY,
                SingleTask = Run((game, controller, source, target, stack) =>
                {
                    if (game.CurrentEventData?.EventSource is Minion prey && source is Minion me
                        && prey.Health > 0 && !prey.ToBeDestroyed && me.Health > 0)
                        Adventures.DungeonRun.BossHelpers.ForcedAttack(me, prey);
                })
            } });
            R.Card(67753, "AV_309", new Power { DeathrattleTask = new SummonTask("AV_309t", SummonSide.DEATHRATTLE) });
            R.Keep(70303, "AV_309t");
            R.Card(70400, "AV_401", new Power { Trigger = new Trigger(TriggerType.AFTER_CAST)
            {
                TriggerSource = TriggerSource.FRIENDLY,
                SingleTask = Run((game, controller, source, target, stack) =>
                {
                    var held = controller.HandZone.Where(c => c is Minion).ToArray();
                    if (held.Length > 0) Buff(game, source, Pick(game, held), 1, 1);
                })
            } });
            R.Card(67927, "AV_704", new Power { DeathrattleTask = Run((game, controller, source, target, stack) =>
                Damage(source, Pick(game, EnemyCharacters(controller)), 8)) });
            R.Card(71227, "ONY_002", new Power { Trigger = new Trigger(TriggerType.TURN_END)
            {
                TriggerActivation = TriggerActivation.HAND,
                TriggerSource = TriggerSource.FRIENDLY,
                SingleTask = Run((game, controller, source, target, stack) =>
                {
                    if (controller.RemainingMana > 0) Enchant(game, source, "AV_114e", (IPlayable)source);
                })
            } });
            R.Card(71228, "ONY_003", new Power
            {
                Trigger = Frenzy((game, controller, me) => Generic.Draw(controller)),
                HonorableKillTask = new DrawTask()
            });
            R.Card(71333, "ONY_004", new Power
            {
                Aura = new Aura(AuraType.SELF, new Effect(GameTag.IMMUNE, EffectOperator.SET, 1))
                {
                    Condition = new SelfCondition(p => p.Controller.BoardZone.Interactable
                        .Any(m => m.Card.IsSameCardAs(Cards.FromId("ONY_001t")))),
                    Restless = true
                },
                PowerTask = new SummonTask("ONY_001t", 6)
            });
        }
    }
}
