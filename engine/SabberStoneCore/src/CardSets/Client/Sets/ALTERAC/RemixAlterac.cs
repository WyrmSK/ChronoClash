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
    // Remix: Fractured in Alterac Valley and Onyxia's Lair without Demon Hunter and Death Knight cards and hero cards.
    internal static partial class RemixAlterac
    {
        private static Enchant Stats(int attack, int health) =>
            new Enchant(Effects.Attack_N(attack), Effects.Health_N(health));

        private static ICharacter[] EnemyCharacters(Controller controller) =>
            Foes(controller).Cast<ICharacter>().Append(controller.Opponent.Hero).ToArray();

        // "Lasts 3 turns": an enchantment on the controller that acts at the end of each of their next three turns.
        private static void Objective(Remix2019Registrar R, int dbf, string id, int markDbf, string mark,
            Action<Game, Controller, IEntity> run)
        {
            R.Card(dbf, id, new Power { PowerTask = new AddEnchantmentTask(mark, EntityType.CONTROLLER) });
            R.Token(markDbf, mark, new Power { Trigger = new Trigger(TriggerType.TURN_END)
            {
                SingleTask = Run((game, controller, source, target, stack) =>
                {
                    var timer = (Enchantment)source;
                    var owner = timer.Target.Controller;
                    run(game, owner, owner.Hero);
                    if (++timer[GameTag.TAG_SCRIPT_DATA_NUM_2] >= 3) timer.Remove();
                })
            } });
        }

        // Deep Breath's "Deal $@ damage": its printed damage and 1 more for each other spell in its owner's hand (RemixKit.Shows).
        // The printed damage is the card's own TAG_SCRIPT_DATA_NUM_1: the entity's is the number it shows.
        private static int DeepBreathDamage(IPlayable card) =>
            card.Card[GameTag.TAG_SCRIPT_DATA_NUM_1] + card.Controller.HandZone.Count(c => c is Spell && c != card);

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
        }

        private static void Druid(Remix2019Registrar R)
        {
            R.Card(67209, "AV_211", new Power { DeathrattleTask = new SummonTask("AV_211t", SummonSide.DEATHRATTLE) });
            R.Keep(72718, "AV_211t");
            R.Card(70247, "AV_291", new Power { Aura = new AdaptiveCostEffect(p =>
                p.Game.HistoryFacts.Query.Summons().Count(f => p.Game.HistoryEntity(f.EntityId) is Minion m
                    && m.Controller == p.Controller && m.Card.IsRace(Race.BEAST))) });
            R.Card(70249, "AV_292", new Power { PowerTask = Run((game, controller, source, target, stack) =>
            {
                if (target is Minion minion) Enchant(game, source, "AV_292e", minion);
                foreach (var beast in Mine(controller).Where(m => m.IsRace(Race.BEAST))) Buff(game, source, beast, 1, 1);
            }) }, Targets((PlayReq.REQ_TARGET_TO_PLAY, 0), (PlayReq.REQ_MINION_TARGET, 0)));
            R.Token(70250, "AV_292e", new Power { Enchant = Stats(2, 2) });
            R.Card(70292, "AV_293", new Power { Trigger = new Trigger(TriggerType.DEAL_DAMAGE)
            {
                TriggerSource = TriggerSource.MINIONS,
                SingleTask = Run((game, controller, source, target, stack) =>
                {
                    if (game.CurrentPlayer == controller && game.CurrentEventData?.EventTarget is Minion { Health: 0 })
                        Summon(game, controller, source, Cards.FromId("AV_293t"));
                })
            } });
            R.Keep(71263, "AV_293t");
            R.Card(70295, "AV_294", new Power { PowerTask = Run((game, controller, source, target, stack) =>
            {
                foreach (var ally in Mine(controller).Where(m => m != source)) Enchant(game, source, "AV_294e", ally);
                game.DeathProcessingAndAuraUpdate();
                Enchant(game, source, "AV_294e", controller.Hero);
            }) });
            R.Token(70296, "AV_294e", new Power { Enchant = new Enchant(Effects.Attack_N(1)) { IsOneTurnEffect = true } });
            R.Card(70320, "AV_295", new Power(), card => card.Tags[GameTag.CHOOSE_ONE] = 1);
            R.Card(70321, "AV_295a", new Power { PowerTask = Run((game, controller, source, target, stack) =>
            {
                var deck = controller.DeckZone.ToArray();
                if (deck.Length == 0) return;
                int low = deck.Min(c => c.Cost);
                Generic.Draw(controller, Pick(game, deck.Where(c => c.Cost == low).ToArray()));
            }) });
            R.Card(70322, "AV_295b", new Power { PowerTask = Run((game, controller, source, target, stack) =>
            {
                var deck = controller.DeckZone.ToArray();
                if (deck.Length == 0) return;
                int high = deck.Max(c => c.Cost);
                Generic.Draw(controller, Pick(game, deck.Where(c => c.Cost == high).ToArray()));
            }) });
            R.Card(70333, "AV_296", new Power { PowerTask = new AddEnchantmentTask("AV_296e", EntityType.CONTROLLER) });
            R.Token(70334, "AV_296e", new Power { Aura = new Aura(AuraType.HAND, Effects.ReduceCost(2))
            {
                Condition = new SelfCondition(p => p.Card.ChooseOne),
                RemoveTrigger = (TriggerType.PLAY_CARD, new SelfCondition(p => p.Card.ChooseOne))
            } });
            Objective(R, 73528, "AV_360", 68060, "AV_261e", (game, controller, source) =>
                Summon(game, controller, source, Cards.FromId("AV_211t")));
            // Boomkin; its options are registered with the Core printing.
            R.Card(71241, "ONY_018", new Power(), CoreBoomkin.Configure);
        }

        private static void Hunter(Remix2019Registrar R)
        {
            void SpringSecrets(Game game, Controller controller, int count)
            {
                for (int i = 0; i < count && !controller.SecretZone.IsFull; i++)
                {
                    var secrets = controller.DeckZone.OfType<Spell>().Where(s => s.Card.IsSecret
                        && !controller.SecretZone.Any(o => o.Card.IsSameCardAs(s.Card))).ToArray();
                    if (secrets.Length == 0) return;
                    var one = Pick(game, secrets);
                    controller.DeckZone.Remove(one);
                    Generic.CastSpell.Invoke(controller, game, one, null, 0);
                }
            }
            R.Card(67241, "AV_224", new Power
            {
                PowerTask = Run((game, controller, source, target, stack) =>
                {
                    if (!(target is Minion minion)) return;
                    bool alive = minion.Health > 0;
                    Damage(source, minion, 3, true);
                    // Honorable Kill casts the second Secret; the first one is cast either way.
                    SpringSecrets(game, controller, alive && minion.Health == 0 ? 2 : 1);
                })
            }, Targets((PlayReq.REQ_TARGET_TO_PLAY, 0), (PlayReq.REQ_MINION_TARGET, 0)));
            R.Card(67574, "AV_244", new Power { HonorableKillTask = Run((game, controller, source, target, stack) =>
            {
                if (controller.Hero.Weapon is Weapon bow) Enchant(game, source, "AV_244e", bow);
            }) });
            // A weapon's +1/+1 is Attack and Durability (Bloodseeker, Obsidiansmith, Lady Ashvane, Weapons Expert use it on weapons
            // only): Health on a weapon threw "Cannot apply ADD Health to a Weapon" (run-sim seed 1040, Lady Ashvane).
            R.Token(67814, "AV_244e", new Power { Enchant = new Enchant(Effects.Attack_N(1), new Effect(GameTag.DURABILITY, EffectOperator.ADD, 1)) });
            R.Card(70103, "AV_333", new Power { PowerTask = Run((game, controller, source, target, stack) =>
                Discover(game, controller, source, Remix2019.FriendlyDead(game, controller)
                    .Where(c => c.IsRace(Race.BEAST)).Distinct(SabberStoneCore.Identity.CardIdentity.Comparer).ToArray(),
                    ChoiceAction.SUMMON)) });
            R.Card(70104, "AV_334", new Power { DeathrattleTask = new AddEnchantmentTask("AV_334e", EntityType.CONTROLLER) });
            R.Token(70110, "AV_334e", new Power { Aura = new Aura(AuraType.HAND, Effects.ReduceCost(2))
            {
                Condition = new SelfCondition(p => p is Minion && p.Card.IsRace(Race.BEAST)),
                RemoveTrigger = (TriggerType.PLAY_CARD, new SelfCondition(p => p is Minion && p.Card.IsRace(Race.BEAST)))
            } });
            R.Card(70105, "AV_335", new Power { PowerTask = Run((game, controller, source, target, stack) =>
            {
                if (!(source is Minion me) || !SecretRules.Controls(controller)) return;
                Buff(game, source, me, 1, 1);
                me.HasStealth = true;
            }) }, SecretRules.GlowsWithSecret);
            Objective(R, 71321, "AV_147", 72817, "AV_147e", (game, controller, source) =>
                Draw(game, controller, c => c.Card.IsSecret, card => Enchant(game, source, "AV_139e", card)));
            R.Token(70251, "AV_139e", new Power { Enchant = new Enchant(Effects.SetCost(1)) });
            R.Card(71231, "ONY_008", new Power { PowerTask = Run((game, controller, source, target, stack) =>
            {
                do
                {
                    if (controller.DeckZone.Count == 0 || controller.HandZone.IsFull) { Generic.Draw(controller); return; }
                    Generic.Draw(controller);
                }
                while (controller.HandZone.Count < 3);
            }) });
            R.Card(71232, "ONY_009", new Power { PowerTask = Run((game, controller, source, target, stack) =>
            {
                var found = controller.DeckZone.Where(c => c is Minion && c.Card.IsRace(Race.BEAST) && c.Cost <= 5).ToArray();
                if (found.Length == 0 || controller.BoardZone.IsFull) return;
                var one = (Minion)controller.DeckZone.Remove(Pick(game, found));
                Generic.SummonBlock.Invoke(game, one, -1, source);
            }) });
            R.Card(71233, "ONY_010", new Power
            {
                PowerTask = Run((game, controller, source, target, stack) =>
                {
                    if (target is ICharacter victim) Damage(source, victim, 2, true);
                }),
                HonorableKillTask = Run((game, controller, source, target, stack) =>
                    AddToHand(controller, source, ((IPlayable)source).Card))
            }, Targets((PlayReq.REQ_TARGET_TO_PLAY, 0)));
        }

        private static void Mage(Remix2019Registrar R)
        {
            R.Card(67871, "AV_114", new Power { PowerTask = Run((game, controller, source, target, stack) =>
            {
                var spells = controller.HandZone.Where(c => c is Spell).ToArray();
                if (spells.Length == 0) return;
                int top = spells.Max(s => s.Cost);
                Enchant(game, source, "AV_114e", Pick(game, spells.Where(s => s.Cost == top).ToArray()));
            }) });
            R.Token(67872, "AV_114e", new Power { Enchant = new Enchant(Effects.ReduceCost(1)) });
            R.Card(67874, "AV_116", new Power { PowerTask = Run((game, controller, source, target, stack) =>
            {
                for (int cost = 7; cost <= 10; cost++)
                {
                    var found = controller.DeckZone.Where(c => c is Spell && c.Card.Cost == cost).ToArray();
                    if (found.Length > 0) AddToHand(controller, source, Pick(game, found).Card);
                }
            }) });
            R.Card(67210, "AV_212", new Power
            {
                PowerTask = Run((game, controller, source, target, stack) =>
                {
                    if (target is ICharacter victim) Damage(source, victim, 2, true);
                }),
                HonorableKillTask = Run((game, controller, source, target, stack) =>
                {
                    foreach (var spell in controller.HandZone.Where(c => c is Spell).ToArray())
                        Enchant(game, source, "AV_114e", spell);
                })
            }, Targets((PlayReq.REQ_TARGET_TO_PLAY, 0)));
            R.Card(67224, "AV_218", new Power { PowerTask = Run((game, controller, source, target, stack) =>
            {
                foreach (var minion in AllMinions(game))
                    Generic.TransformBlock.Invoke(minion.Controller, Cards.FromId("AV_218t"), minion);
            }) });
            R.Keep(72677, "AV_218t");
            Func<Trigger> freezes = () => new Trigger(TriggerType.DEAL_DAMAGE)
            {
                TriggerSource = TriggerSource.SELF,
                SingleTask = Run((game, controller, source, target, stack) =>
                {
                    if (game.CurrentEventData?.EventTarget is ICharacter hit) hit.IsFrozen = true;
                })
            };
            void Build(int dbf, string id, string snowman, string next)
            {
                R.Card(dbf, id, new Power { PowerTask = Run((game, controller, source, target, stack) =>
                {
                    Summon(game, controller, source, Cards.FromId(snowman));
                    if (next != null) AddToHand(controller, source, Cards.FromId(next));
                }) });
            }
            Build(70005, "AV_282", "AV_282t", "AV_282t2");
            Build(70007, "AV_282t2", "AV_282t3", "AV_282t4");
            Build(70009, "AV_282t4", "AV_282t5", null);
            R.Card(70006, "AV_282t", new Power { Trigger = freezes() });
            R.Card(70008, "AV_282t3", new Power { Trigger = freezes() });
            R.Card(70010, "AV_282t5", new Power { Trigger = freezes() });
            Objective(R, 70204, "AV_290", 75815, "AV_284e", (game, controller, source) =>
            {
                var spells = controller.DeckZone.OfType<Spell>()
                    .Where(s => !s.Card.IsSecret && !s.Card.ChooseOne && !s.Card.IsQuest).ToArray();
                if (spells.Length == 0) return;
                var spell = Pick(game, spells);
                ICharacter aim = null;
                if (spell.Card.RequiresTarget || spell.Card.RequiresTargetIfAvailable)
                {
                    var targets = spell.ValidPlayTargets.ToArray();
                    if (targets.Length == 0 && spell.Card.RequiresTarget) return;
                    if (targets.Length > 0) aim = Pick(game, targets);
                }
                controller.DeckZone.Remove(spell);
                Generic.CastSpell.Invoke(controller, game, spell, aim, 0);
            });
            R.Card(71229, "ONY_006", new Power { PowerTask = Run((game, controller, source, target, stack) =>
            {
                if (!(target is Minion middle)) return;
                int amount = DeepBreathDamage((IPlayable)source);
                foreach (var one in middle.GetAdjacentMinions().Append(middle).ToArray()) Damage(source, one, amount, true);
            }) }, Both(Targets((PlayReq.REQ_TARGET_TO_PLAY, 0), (PlayReq.REQ_MINION_TARGET, 0)), Shows(DeepBreathDamage)));
            R.Card(71290, "ONY_029", new Power { PowerTask = Run((game, controller, source, target, stack) =>
            {
                Card[] Dragons() => DiscoverPool(game, source, controller.HeroClass, c => IsMinion(c) && c.IsRace(Race.DRAGON));
                Discover(game, controller, source, Dragons(), ChoiceAction.SUMMON,
                    Run((g2, c2, s2, t2, st2) => Discover(g2, c2, s2, Dragons(), ChoiceAction.SUMMON)));
            }) });
        }

        private static void Paladin(Remix2019Registrar R)
        {
            R.Card(67211, "AV_213", new Power { PowerTask = Run((game, controller, source, target, stack) =>
                Draw(game, controller, c => c is Minion, card => controller.Hero.TakeHeal((IPlayable)source, card.Cost))) });
            R.Card(70260, "AV_338", new Power { PowerTask = Run((game, controller, source, target, stack) =>
            {
                if (!(target is Minion minion)) return;
                Enchant(game, source, "AV_338e", minion);
                Enchant(game, source, "AV_338e2", minion);
                minion.HasDivineShield = true;
            }) }, Targets((PlayReq.REQ_TARGET_TO_PLAY, 0), (PlayReq.REQ_MINION_TARGET, 0)));
            R.Token(74887, "AV_338e", new Power { Enchant = Stats(2, 1) });
            R.Token(74888, "AV_338e2", new Power { Enchant = new Enchant(new Effect(GameTag.LIFESTEAL, EffectOperator.SET, 1))
                { IsOneTurnEffect = true } });
            R.Card(70262, "AV_339", new Power { Trigger = new Trigger(TriggerType.AFTER_ATTACK)
            {
                TriggerSource = TriggerSource.SELF,
                SingleTask = Run((game, controller, source, target, stack) =>
                {
                    if (game.CurrentEventData?.EventTarget is Minion)
                        Summon(game, controller, source, Cards.FromId("AV_342t"));
                })
            } });
            R.Keep(71151, "AV_342t");
            R.Card(70261, "AV_340", new Power
            {
                Trigger = AtTurnEnd(Run((game, controller, source, target, stack) =>
                {
                    foreach (var foe in EnemyCharacters(controller)) Damage(source, foe, 2);
                })),
                HonorableKillTask = Run((game, controller, source, target, stack) =>
                    controller.Hero.TakeHeal((IPlayable)source, 4))
            });
            R.Card(70264, "AV_341", new Power { DeathrattleTask = Run((game, controller, source, target, stack) =>
            {
                var held = controller.HandZone.OfType<Minion>().ToArray();
                if (held.Length == 0 || controller.BoardZone.IsFull) return;
                int low = held.Min(m => m.Cost);
                var one = Pick(game, held.Where(m => m.Cost == low).ToArray());
                controller.HandZone.Remove(one);
                Generic.SummonBlock.Invoke(game, one, -1, source);
            }) });
            R.Card(70263, "AV_342", new Power { PowerTask = Run((game, controller, source, target, stack) =>
            {
                Summon(game, controller, source, Cards.FromId("AV_342t"));
                if (RemixIf.HeroHealedThisTurn(source))
                    Summon(game, controller, source, Cards.FromId("AV_342t"));
            }) }, RemixKit.GlowsWhen(RemixIf.HeroHealedThisTurn));
            R.Card(70265, "AV_343", new Power { PowerTask = Run((game, controller, source, target, stack) =>
                Draw(game, controller, c => c is Spell && c.Card.Cost <= 3,
                    card => Enchant(game, source, "AV_343e", card))) });
            R.Token(71152, "AV_343e", new Power { Enchant = new Enchant(Effects.SetCost(0)) { IsOneTurnEffect = true } });
            R.Card(72807, "AV_344", new Power { PowerTask = new AddEnchantmentTask("AV_344e", EntityType.CONTROLLER) });
            R.Token(72819, "AV_344e", new Power { Trigger = new MultiTrigger(
                new Trigger(TriggerType.AFTER_SUMMON)
                {
                    TriggerSource = TriggerSource.FRIENDLY,
                    SingleTask = Run((game, controller, source, target, stack) =>
                    {
                        var summoned = target as Minion ?? game.CurrentEventData?.EventSource as Minion;
                        if (summoned != null) Buff(game, summoned, summoned, 2, 2);
                    })
                },
                new Trigger(TriggerType.TURN_END)
                {
                    SingleTask = Run((game, controller, source, target, stack) =>
                    {
                        var timer = (Enchantment)source;
                        if (++timer[GameTag.TAG_SCRIPT_DATA_NUM_2] >= 3) timer.Remove();
                    })
                }) });
            R.Card(71244, "ONY_020", new Power { Trigger = new Trigger(TriggerType.AFTER_CAST)
            {
                TriggerSource = TriggerSource.FRIENDLY,
                SingleTask = Run((game, controller, source, target, stack) =>
                {
                    if (game.CurrentEventData?.EventTarget == source) Buff(game, source, (IPlayable)source, 2, 0);
                })
            } });
            R.Card(71253, "ONY_027", new Power { PowerTask = Run((game, controller, source, target, stack) =>
            {
                if (!(target is Minion minion)) return;
                int grown = 1 + controller.Opponent.BoardZone.Interactable.Count();
                Buff(game, source, minion, grown, grown);
            }) }, Targets((PlayReq.REQ_TARGET_TO_PLAY, 0), (PlayReq.REQ_MINION_TARGET, 0)));
        }

        private static void Priest(Remix2019Registrar R)
        {
            R.Card(67759, "AV_315", new Power
            {
                PowerTask = Run((game, controller, source, target, stack) =>
                {
                    if (target is Minion minion) Damage(source, minion, 3, true);
                }),
                HonorableKillTask = Run((game, controller, source, target, stack) =>
                {
                    if (!(target is Minion dead)) return;
                    Summon(game, controller, source, dead.Card,
                        with: born => Enchant(game, source, "AV_315e2", born));
                })
            }, Targets((PlayReq.REQ_TARGET_TO_PLAY, 0), (PlayReq.REQ_MINION_TARGET, 0)));
            R.Token(67869, "AV_315e2", new Power { Enchant = new Enchant(Effects.SetAttack(3), Effects.SetMaxHealth(3)) });
            R.Card(70020, "AV_324", new Power { PowerTask = Run((game, controller, source, target, stack) =>
            {
                if (!(target is Minion thief)) return;
                foreach (var minion in AllMinions(game).Where(m => m != thief && m.Health > 0))
                {
                    Enchant(game, source, "BAR_315e3", minion);
                    Enchant(game, source, "BAR_315e4", thief);
                }
            }) }, Targets((PlayReq.REQ_TARGET_TO_PLAY, 0), (PlayReq.REQ_MINION_TARGET, 0)));
            R.Card(70021, "AV_325", new Power { DeathrattleTask = Run((game, controller, source, target, stack) =>
            {
                int attack = ((Minion)source).AttackDamage;
                if (attack > 0)
                    foreach (var foe in Foes(controller)) Damage(source, foe, attack);
            }) });
            R.Card(70022, "AV_326", new Power { Trigger = new Trigger(TriggerType.HEAL)
            {
                TriggerSource = TriggerSource.MINIONS,
                SingleTask = Run((game, controller, source, target, stack) =>
                {
                    if ((target as Minion ?? game.CurrentEventData?.EventTarget as Minion) is Minion healed && healed.Controller == controller)
                        Buff(game, source, healed, 2, 0);
                })
            } });
            R.Card(70024, "AV_328", new Power { DeathrattleTask = Run((game, controller, source, target, stack) =>
            {
                Draw(game, controller, c => School(c.Card, Holy));
                Draw(game, controller, c => School(c.Card, Shadow));
            }) });
            R.Card(70025, "AV_329", new Power { PowerTask = Run((game, controller, source, target, stack) =>
            {
                if (!(target is Minion minion)) return;
                Buff(game, source, minion, 0, 2);
                game.DeathProcessingAndAuraUpdate();
                minion.AttackDamage = minion.Health;
            }) }, Targets((PlayReq.REQ_TARGET_TO_PLAY, 0), (PlayReq.REQ_MINION_TARGET, 0)));
            R.Card(70026, "AV_330", new Power { PowerTask = Run((game, controller, source, target, stack) =>
            {
                var all = AllMinions(game).Cast<ICharacter>().Append(controller.Hero).Append(controller.Opponent.Hero).ToArray();
                foreach (var one in all) one.TakeHeal((IPlayable)source, 3);
                if (all.Any(c => c.Damage > 0)) Generic.Draw(controller);
            }) });
            R.Card(70027, "AV_331", new Power
            {
                PowerTask = Run((game, controller, source, target, stack) =>
                {
                    if (!(target is Minion taken) || controller.BoardZone.IsFull) return;
                    new ControlTask(EntityType.TARGET).Process(game, controller, source, taken);
                    ((IPlayable)source)[GameTag.TAG_SCRIPT_DATA_NUM_1] = taken.Id;
                }),
                DeathrattleTask = Run((game, controller, source, target, stack) =>
                {
                    int id = ((IPlayable)source)[GameTag.TAG_SCRIPT_DATA_NUM_1];
                    if (id > 0 && game.IdEntityDic[id] is Minion held && held.Zone?.Type == Zone.PLAY
                        && held.Controller == controller && !controller.Opponent.BoardZone.IsFull)
                        new ControlTask(EntityType.TARGET, true).Process(game, controller, source, held);
                })
            }, Targets((PlayReq.REQ_TARGET_IF_AVAILABLE, 0), (PlayReq.REQ_MINION_TARGET, 0), (PlayReq.REQ_ENEMY_TARGET, 0)));
            Objective(R, 72563, "AV_664", 73454, "AV_664e2", (game, controller, source) =>
            {
                foreach (var minion in Mine(controller)) Buff(game, source, minion, 0, 2);
            });
            R.Card(71240, "ONY_017", new Power { PowerTask = Run((game, controller, source, target, stack) =>
                Draw(game, controller, c => c is Minion, card =>
                {
                    if (!card.Card.IsRace(Race.DRAGON)) return;
                    for (int i = 0; i < 2; i++) Summon(game, controller, source, Cards.FromId("ONY_001t"));
                })) });
            R.Card(71254, "ONY_028", new Power { DeathrattleTask = new AddCardTo("ONY_028t", EntityType.DECK) });
            R.Card(71255, "ONY_028t", new Power
            {
                PowerTask = new SummonTask("ONY_028"),
                TopdeckTask = ComplexTask.DrawAfter(new SummonTask("ONY_028"))
            });
        }
    }
}
