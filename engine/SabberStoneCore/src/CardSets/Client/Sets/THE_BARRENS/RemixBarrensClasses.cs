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
    internal static partial class RemixBarrens
    {
        private static void Paladin(Remix2019Registrar R)
        {
            R.Card(63323, "BAR_550", new Power { Trigger = new Trigger(TriggerType.AFTER_PLAY_CARD)
            {
                TriggerSource = TriggerSource.ENEMY,
                Condition = new SelfCondition(p => p.Game.HistoryFacts.Query.Plays(p.Game.HistoryFacts.Query.ThisTurn)
                    .Count(play => play.ControllerId == p.Controller.Id) == 3),
                SingleTask = ComplexTask.Secret(new SummonTask("BAR_550t", SummonSide.SPELL))
            } });
            R.Keep(63324, "BAR_550t");
            AtStart(R, 63690, "BAR_871", (game, controller, source) =>
            {
                for (int i = 0; i < 2; i++) Summon(game, controller, source, Cards.FromId("CS2_101t"));
            });
            R.Card(62924, "BAR_873", new Power { PowerTask = Run((game, controller, source, target, stack) =>
                Draw(game, controller, c => School(c.Card, Holy))) });
            R.Card(62926, "BAR_875", new Power { Trigger = new Trigger(TriggerType.AFTER_ATTACK)
            {
                TriggerSource = TriggerSource.HERO,
                SingleTask = Run((game, controller, source, target, stack) =>
                {
                    var secrets = controller.DeckZone.OfType<Spell>().Where(s => s.Card.IsSecret
                        && !controller.SecretZone.Any(o => o.Card.IsSameCardAs(s.Card))).ToArray();
                    if (secrets.Length == 0 || controller.SecretZone.IsFull) return;
                    var one = Pick(game, secrets);
                    controller.DeckZone.Remove(one);
                    Generic.CastSpell.Invoke(controller, game, one, null, 0);
                })
            } });
            R.Card(62927, "BAR_876", new Power { PowerTask = Run((game, controller, source, target, stack) =>
            {
                if (SecretRules.Controls(controller)) Draw(game, controller, c => c is Minion);
            }) }, SecretRules.GlowsWithSecret);
            Ranked(R, new[] { (62947, "BAR_880"), (62948, "BAR_880t"), (62949, "BAR_880t2") }, (game, controller, source, target, rank) =>
            {
                foreach (var minion in Some(game, Mine(controller), rank)) Enchant(game, source, "BAR_880e", minion);
            });
            R.Token(63299, "BAR_880e", new Power { Enchant = new Enchant(Effects.Attack_N(3)) });
            R.Card(63079, "BAR_881", new Power { PowerTask = Run((game, controller, source, target, stack) =>
            {
                foreach (var minion in controller.HandZone.Where(c => c is Minion)
                    .Concat(controller.DeckZone.Where(c => c is Minion)).Concat(Mine(controller)).ToArray())
                    Enchant(game, source, "BAR_881e", minion);
            }) });
            R.Token(65589, "BAR_881e", new Power { Enchant = new Enchant(Effects.AttackHealth_N(1)) });
            R.Card(62993, "BAR_902", new Power { Trigger = new Trigger(TriggerType.ATTACK)
            {
                TriggerSource = TriggerSource.SELF,
                SingleTask = Run((game, controller, source, target, stack) =>
                {
                    foreach (var spell in controller.HandZone.Where(c => School(c.Card, Holy)).ToArray())
                        Enchant(game, source, "BAR_902e", spell);
                })
            } });
            R.Token(62996, "BAR_902e", new Power { Enchant = new Enchant(Effects.ReduceCost(1)) });
        }

        private static void Priest(Remix2019Registrar R)
        {
            R.Card(62871, "BAR_307", new Power { PowerTask = Run((game, controller, source, target, stack) =>
            {
                for (int i = controller.HandZone.Count(c => c is Spell); i > 0; i--)
                {
                    var foes = Foes(controller);
                    if (foes.Length == 0) return;
                    Damage(source, Pick(game, foes), 1);
                }
            }) });
            R.Card(62872, "BAR_308", new Power
            {
                Aura = new AdaptiveCostEffect(p => p.Controller.HandZone.Count(c => c is Spell && c != p)),
                PowerTask = new AddEnchantmentTask("BAR_308e", EntityType.TARGET)
            }, Targets((PlayReq.REQ_TARGET_TO_PLAY, 0), (PlayReq.REQ_MINION_TARGET, 0)));
            R.Token(62880, "BAR_308e", new Power { Enchant = new Enchant(Effects.Attack_N(3), Effects.Health_N(5)) });
            R.Card(62873, "BAR_309", new Power { PowerTask = Run((game, controller, source, target, stack) =>
            {
                controller.Hero.TakeHeal((IPlayable)source, 5);
                controller.Opponent.Hero.TakeHeal((IPlayable)source, 5);
            }) });
            R.Card(62875, "BAR_311", new Power { PowerTask = Run((game, controller, source, target, stack) =>
            {
                for (int i = 4 + controller.CurrentSpellPower; i > 0; i--)
                {
                    var foes = Foes(controller);
                    if (foes.Length == 0) return;
                    Damage(source, Pick(game, foes), 1);
                }
            }) });
            AtStart(R, 62876, "BAR_312", (game, controller, source) =>
            {
                var spells = controller.Opponent.DeckZone.Where(c => c is Spell).ToArray();
                if (spells.Length > 0) AddToHand(controller, source, Pick(game, spells).Card);
            });
            Ranked(R, new[] { (62878, "BAR_314"), (62883, "BAR_314t"), (62884, "BAR_314t2") }, (game, controller, source, target, rank) =>
            {
                foreach (var foe in Foes(controller)) Damage(source, foe, rank, true);
            });
            R.Card(62879, "BAR_315", new Power { PowerTask = Run((game, controller, source, target, stack) =>
            {
                if (!(target is Minion victim) || !(source is Minion me)) return;
                for (int i = 0; i < 40 && (me.AttackDamage <= victim.AttackDamage || me.Health <= victim.Health); i++)
                {
                    if (victim.AttackDamage > 0) { Enchant(game, source, "BAR_315e1", victim); Enchant(game, source, "BAR_315e2", me); }
                    if (victim.Health > 1) { Enchant(game, source, "BAR_315e3", victim); Enchant(game, source, "BAR_315e4", me); }
                    else if (victim.AttackDamage == 0) break;
                }
            }) }, Targets((PlayReq.REQ_TARGET_IF_AVAILABLE, 0), (PlayReq.REQ_MINION_TARGET, 0), (PlayReq.REQ_ENEMY_TARGET, 0)));
            R.Token(65593, "BAR_315e1", new Power { Enchant = new Enchant(Effects.Attack_N(-1)) });
            R.Token(65594, "BAR_315e2", new Power { Enchant = new Enchant(Effects.Attack_N(1)) });
            R.Token(68228, "BAR_315e3", new Power { Enchant = new Enchant(Effects.Health_N(-1)) });
            R.Token(68229, "BAR_315e4", new Power { Enchant = new Enchant(Effects.Health_N(1)) });
            // RemixKit.Buff's one "+X/+Y" enchantment ("Blessed", "Increased stats."): the totals ride in its script data.
            R.Token(59709, RemixKit.Increased, new Power { Enchant = Enchants.Enchants.AddAttackHealthScriptTag });
            R.Card(63188, "BAR_735", new Power { PowerTask = Run((game, controller, source, target, stack) =>
            {
                int healed = HealingRules.RestoredHealthAmountThisTurn(controller);
                if (RemixIf.RestoredHealthThisTurn(source))
                    foreach (var foe in Foes(controller)) Damage(source, foe, healed);
            }) }, RemixKit.GlowsWhen(RemixIf.RestoredHealthThisTurn));
        }

        private static void Rogue(Remix2019Registrar R)
        {
            R.Card(62887, "BAR_316", new Power { PowerTask = Run((game, controller, source, target, stack) =>
            {
                if (!(target is ICharacter victim)) return;
                bool fresh = RemixIf.MarkedThisTurn(source);
                Damage(source, victim, fresh ? 4 : 2);
            }),
                Trigger = new Trigger(TriggerType.ZONE)
                {
                    TriggerActivation = TriggerActivation.HAND,
                    TriggerSource = TriggerSource.SELF,
                    Condition = new SelfCondition(p => p.Zone?.Type == Zone.HAND),
                    SingleTask = Run((game, controller, source, target, stack) =>
                        ((IPlayable)source)[GameTag.TAG_SCRIPT_DATA_NUM_1] = game.Turn)
                }
            }, RemixKit.GlowsWhen(RemixIf.MarkedThisTurn, Targets((PlayReq.REQ_TARGET_IF_AVAILABLE, 0))));
            R.Card(62888, "BAR_317", new Power { Trigger = new Trigger(TriggerType.AFTER_PLAY_CARD)
            {
                TriggerSource = TriggerSource.FRIENDLY,
                SingleTask = Run((game, controller, source, target, stack) =>
                {
                    if (game.CurrentEventData?.EventSource is IPlayable played && played != source
                        && (played.Card[GameTag.BATTLECRY] > 0 || played.Card[GameTag.COMBO] > 0)) Generic.Draw(controller);
                })
            } });
            Ranked(R, new[] { (62890, "BAR_319"), (62897, "BAR_319t"), (62898, "BAR_319t2") }, (game, controller, source, target, rank) =>
            {
                if (target is ICharacter victim) Damage(source, victim, 2 * rank, true);
            }, Targets((PlayReq.REQ_TARGET_TO_PLAY, 0)));
            R.Card(62891, "BAR_320", new Power { Trigger = Frenzy((game, controller, me) =>
            {
                foreach (var held in controller.HandZone.ToArray()) Enchant(game, me, "BAR_320e", held);
            }) });
            R.Token(62899, "BAR_320e", new Power { Enchant = new Enchant(Effects.ReduceCost(1)) });
        }

        private static void Shaman(Remix2019Registrar R)
        {
            R.Card(62515, "BAR_040", new Power { PowerTask = Run((game, controller, source, target, stack) =>
            {
                if (target is ICharacter victim && RemixIf.ControlMurloc(source))
                    Damage(source, victim, 2);
            }) }, RemixKit.GlowsWhen(RemixIf.ControlMurloc, Targets((PlayReq.REQ_TARGET_IF_AVAILABLE, 0))));
            R.Card(63069, "BAR_041", new Power { PowerTask = Run((game, controller, source, target, stack) =>
            {
                foreach (var minion in Mine(controller))
                {
                    Enchant(game, source, "BAR_041e", minion);
                    if (minion.IsRace(Race.MURLOC)) Enchant(game, source, "BAR_041e", minion);
                }
            }) });
            R.Token(63075, "BAR_041e", new Power { Enchant = new Enchant(Effects.AttackHealth_N(1)) });
            AtStart(R, 63071, "BAR_043", (game, controller, source) => Draw(game, controller, c => c.Card.IsRace(Race.MURLOC)));
            Ranked(R, new[] { (63065, "BAR_044"), (63066, "BAR_044t"), (63067, "BAR_044t2") }, (game, controller, source, target, rank) =>
            {
                if (!(target is Minion main)) return;
                var beside = main.GetAdjacentMinions();
                int amount = 1 + rank;
                Damage(source, main, amount, true);
                if (beside.Length > 0) Damage(source, Pick(game, beside), amount, true);
            }, Targets((PlayReq.REQ_TARGET_TO_PLAY, 0), (PlayReq.REQ_MINION_TARGET, 0)));
            R.Card(63072, "BAR_045", new Power { PowerTask = Run((game, controller, source, target, stack) =>
            {
                if (RemixIf.ElementalLastTurn(source) && source is Minion me) { RemixKit.GainRush(me); me.HasWindfury = true; }
            }) }, RemixKit.GlowsWhen(RemixIf.ElementalLastTurn));
            R.Keep(63074, "BAR_048");
            R.Card(63508, "BAR_750", new Power { PowerTask = new DamageTask(1, EntityType.OP_MINIONS) });
            R.Card(63509, "BAR_751", new Power { DeathrattleTask = new SummonTask("BAR_751t", SummonSide.DEATHRATTLE) });
            R.Keep(63527, "BAR_751t");
            R.Card(63279, "BAR_848", new Power { PowerTask = Run((game, controller, source, target, stack) =>
            {
                if (target is Minion victim && controller.NumElementalsPlayedLastTurn > 0)
                    Generic.TransformBlock.Invoke(victim.Controller, Cards.FromId("hexfrog"), victim);
            }) }, Targets((PlayReq.REQ_TARGET_IF_AVAILABE_AND_ELEMENTAL_PLAYED_LAST_TURN, 0), (PlayReq.REQ_MINION_TARGET, 0),
                (PlayReq.REQ_ENEMY_TARGET, 0)));
            R.Card(63272, "BAR_860", new Power { Trigger = new Trigger(TriggerType.AFTER_PLAY_MINION)
            {
                TriggerSource = TriggerSource.FRIENDLY,
                Condition = new SelfCondition(p => p.Card.IsRace(Race.MURLOC)),
                SingleTask = new DamageTask(1, EntityType.ENEMIES)
            } });
        }

        private static void Warlock(Remix2019Registrar R)
        {
            R.Card(63191, "BAR_910", new Power { PowerTask = Run((game, controller, source, target, stack) =>
            {
                if (target is Minion own) own.Destroy();
                foreach (var foe in Foes(controller)) Damage(source, foe, 2, true);
            }) }, Targets((PlayReq.REQ_TARGET_TO_PLAY, 0), (PlayReq.REQ_MINION_TARGET, 0), (PlayReq.REQ_FRIENDLY_TARGET, 0)));
            R.Card(63192, "BAR_911", new Power { PowerTask = Run((game, controller, source, target, stack) =>
            {
                int killed = 0;
                foreach (var minion in AllMinions(game))
                {
                    bool alive = minion.Health > 0;
                    Damage(source, minion, 5, true);
                    if (alive && minion.Health <= 0) killed++;
                }
                for (int i = 0; i < killed && controller.DeckZone.Count > 0; i++)
                    controller.SetasideZone.Add(controller.DeckZone.Remove(Pick(game, controller.DeckZone.ToArray())));
            }) });
            AtStart(R, 63193, "BAR_912", (game, controller, source) =>
            {
                var found = controller.DeckZone.Where(c => c is Minion && c.Cost == 1).ToArray();
                if (found.Length == 0 || controller.BoardZone.IsFull) return;
                var one = (Minion)controller.DeckZone.Remove(Pick(game, found));
                Generic.SummonBlock.Invoke(game, one, -1, source);
            });
            R.Card(63211, "BAR_913", new Power { PowerTask = Run((game, controller, source, target, stack) =>
            {
                foreach (var player in new[] { controller, controller.Opponent })
                    for (int i = 0; i < 3 && player.DeckZone.Count > 0; i++)
                        player.SetasideZone.Add(player.DeckZone.Remove(player.DeckZone.TopCard));
            }) });
            Ranked(R, new[] { (63220, "BAR_914"), (63221, "BAR_914t"), (63222, "BAR_914t2") }, (game, controller, source, target, rank) =>
            {
                for (int i = 0; i < rank; i++) Summon(game, controller, source, Cards.FromId("BAR_914t3"));
            });
            R.Keep(63194, "BAR_914t3");
            Func<Power> outfit = () => new Power
            {
                PowerTask = Outfit(), DeathrattleTask = Outfit()
            };
            R.Card(63215, "BAR_915", outfit());
            R.Token(63223, "BAR_915e", new Power { Enchant = new Enchant(Effects.AttackHealth_N(1)) });
            R.Card(63216, "BAR_916", new Power { PowerTask = Run((game, controller, source, target, stack) =>
            {
                if (target is Minion victim && RemixIf.DeckTenOrFewer(source)) Damage(source, victim, 6);
            }) }, RemixKit.GlowsWhen(RemixIf.DeckTenOrFewer, Targets((PlayReq.REQ_TARGET_IF_AVAILABLE, 0), (PlayReq.REQ_MINION_TARGET, 0))));
            R.Card(63217, "BAR_917", new Power { Aura = new AdaptiveCostEffect(p =>
                p.Controller.DeckZone.Count <= 10 ? p.Card.Cost - 1 : 0) });
        }

        private static ISimpleTask Outfit() => Run((game, controller, source, target, stack) =>
        {
            var others = controller.BoardZone.Interactable.Where(m => m != source && m.Health > 0).ToArray();
            if (others.Length > 0) Enchant(game, source, "BAR_915e", Pick(game, others));
        });

        private static void Warrior(Remix2019Registrar R)
        {
            void Whirl(Game game, IEntity me)
            {
                foreach (var minion in AllMinions(game).Where(m => m != me).ToArray()) Damage(me, minion, 1);
            }
            R.Card(63274, "BAR_334", new Power { PowerTask = Run((game, controller, source, target, stack) =>
            {
                var dead = Remix2019.FriendlyDead(game, controller).Where(c => c.Text?.Contains("Frenzy") == true).ToArray();
                foreach (var card in Some(game, dead, 2)) RemixKit.Revive(game, controller, source, card);
                Whirl(game, source);
            }) });
            R.Card(63126, "BAR_840", new Power
            {
                PowerTask = Run((game, controller, source, target, stack) => Whirl(game, source)),
                Trigger = Frenzy((game, controller, me) => Whirl(game, me))
            });
            R.Card(63130, "BAR_841", new Power { PowerTask = Run((game, controller, source, target, stack) =>
            {
                var found = controller.HandZone.Where(c => c is Minion m && m.HasTaunt).ToArray();
                if (found.Length == 0) return;
                var one = Pick(game, found);
                Enchant(game, source, "BAR_841e", one);
                if (!controller.HandZone.IsFull) Generic.Copy(controller, source, one, Zone.HAND);
            }) });
            R.Token(63131, "BAR_841e", new Power { Enchant = new Enchant(Effects.AttackHealth_N(1)) });
            Ranked(R, new[] { (63128, "BAR_842"), (63608, "BAR_842t"), (63609, "BAR_842t2") }, (game, controller, source, target, rank) =>
            {
                foreach (var minion in controller.HandZone.Where(c => c is Minion).ToArray())
                    for (int i = 0; i < rank; i++) Enchant(game, source, "BAR_842e", minion);
            });
            R.Token(63610, "BAR_842e", new Power { Enchant = new Enchant(Effects.AttackHealth_N(1)) });
            R.Card(63117, "BAR_843", new Power { Trigger = Frenzy((game, controller, me) =>
            {
                int damaged = AllMinions(game).Count(m => m.Damage > 0)
                    + (controller.Hero.Damage > 0 ? 1 : 0) + (controller.Opponent.Hero.Damage > 0 ? 1 : 0);
                Buff(game, me, me, damaged, 0);
            }) });
            R.Card(63118, "BAR_844", new Power { Trigger = new Trigger(TriggerType.AFTER_ATTACK)
            {
                TriggerSource = TriggerSource.HERO,
                SingleTask = Run((game, controller, source, target, stack) =>
                {
                    if (game.CurrentEventData?.EventTarget is Minion victim && victim.Health <= 0) Generic.Draw(controller);
                })
            } });
            R.Card(63119, "BAR_845", new Power { PowerTask = Run((game, controller, source, target, stack) =>
            {
                int killed = 0;
                foreach (var minion in AllMinions(game))
                {
                    bool alive = minion.Health > 0;
                    Damage(source, minion, 2, true);
                    if (alive && minion.Health <= 0) killed++;
                }
                if (killed > 0) controller.Hero.GainArmor((IPlayable)source, 2 * killed);
            }) });
            R.Card(63124, "BAR_846", new Power { PowerTask = Run((game, controller, source, target, stack) =>
            {
                if (RemixIf.HeroAttackedThisTurn(source)) Summon(game, controller, source, ((IPlayable)source).Card);
            }) }, RemixKit.GlowsWhen(RemixIf.HeroAttackedThisTurn));
            R.Card(63125, "BAR_847", new Power { Trigger = new Trigger(TriggerType.AFTER_ATTACK)
            {
                TriggerSource = TriggerSource.FRIENDLY,
                SingleTask = Run((game, controller, source, target, stack) =>
                {
                    if (game.CurrentEventData?.EventSource is Minion m && m != source && m.Health > 0 && !m.ToBeDestroyed)
                        Enchant(game, source, "BAR_847e", m);
                })
            } });
            R.Token(63132, "BAR_847e", new Power { Enchant = new Enchant(Effects.AttackHealth_N(1)) });
            R.Card(63701, "BAR_896", new Power { Trigger = Frenzy((game, controller, me) => Generic.Draw(controller)) });
        }
    }
}
