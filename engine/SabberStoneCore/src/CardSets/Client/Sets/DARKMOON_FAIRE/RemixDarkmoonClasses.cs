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
    internal static partial class RemixDarkmoon
    {
        // After a summon the minion is the trigger's target; the event source is whatever summoned it.
        private static Minion Summoned(Game game, IPlayable target) =>
            target as Minion ?? game.CurrentEventData?.EventSource as Minion;

        private static bool IsRecruit(IPlayable m) => m.Card.IsSameCardAs(Cards.FromId("CS2_101t"));

        private static void Paladin(Remix2019Registrar R)
        {
            R.Card(61581, "DMF_064", Corruptible(new Power(), "DMF_064t"));
            R.Keep(62076, "DMF_064t");
            R.Card(61305, "DMF_194", new Power { DeathrattleTask = Run((game, controller, source, target, stack) =>
                Draw(game, controller, c => c.Card.IsRace(Race.DRAGON))) });
            R.Card(61306, "DMF_195", new Power { PowerTask = Run((game, controller, source, target, stack) =>
                Discover(game, controller, source, ClassPool(game, source, CardClass.PALADIN, IsSpell), ChoiceAction.HAND,
                    Run((g, c, s, chosen, st) => c.Hero.TakeHeal((IPlayable)s, chosen.Card.Cost)))) });
            R.Card(61186, "DMF_235", new Power { PowerTask = Run((game, controller, source, target, stack) =>
            {
                foreach (var recruit in controller.BoardZone.Interactable.Where(IsRecruit).ToArray())
                    Enchant(game, source, "DMF_235e", recruit);
            }) });
            R.Token(61194, "DMF_235e", new Power { Enchant = new Enchant(Effects.Attack_N(1), new Effect(GameTag.DIVINE_SHIELD, EffectOperator.SET, 1)) });
            R.Card(61188, "DMF_237", new Power { Trigger = new Trigger(TriggerType.AFTER_SUMMON)
            {
                TriggerSource = TriggerSource.FRIENDLY,
                SingleTask = Run((game, controller, source, target, stack) =>
                {
                    if (Summoned(game, target) is Minion m && m != source && m.Health == 1)
                        Enchant(game, source, "DMF_237e", m);
                })
            } });
            R.Token(61704, "DMF_237e", new Power { Enchant = new Enchant(Effects.Attack_N(1), Effects.Health_N(2)) });
            R.Card(61189, "DMF_238", new Power { PowerTask = new SummonTask("DMF_238t", SummonSide.SPELL) });
            R.Keep(62190, "DMF_238t");
            // Lothraxion: a controller enchantment that shields every later recruit.
            R.Card(61191, "DMF_240", new Power { PowerTask = new AddEnchantmentTask("DMF_240e", EntityType.CONTROLLER) });
            R.Token(61200, "DMF_240e", new Power { Trigger = new Trigger(TriggerType.AFTER_SUMMON)
            {
                TriggerSource = TriggerSource.FRIENDLY,
                SingleTask = Run((game, controller, source, target, stack) =>
                {
                    if (Summoned(game, target) is Minion m && IsRecruit(m)) m.HasDivineShield = true;
                })
            } });
            R.Card(61192, "DMF_241", new Power { PowerTask = Run((game, controller, source, target, stack) =>
            {
                if (!RemixIf.NoNeutralsInDeck(source)) return;
                var yrel = (Minion)source;
                RemixKit.GainRush(yrel);
                yrel.HasLifeSteal = true;
                yrel.HasTaunt = true;
                yrel.HasDivineShield = true;
            }) }, RemixKit.GlowsWhen(RemixIf.NoNeutralsInDeck));
            Func<int, Power> faire = count => new Power { PowerTask = new SummonTask("CS2_101t", count) };
            R.Card(61218, "DMF_244", Corruptible(faire(3), "DMF_244t"));
            R.Card(61219, "DMF_244t", faire(5));
        }

        private static void Priest(Remix2019Registrar R)
        {
            void SummonSized(Game game, Controller controller, IEntity source, string enchantment)
            {
                var found = controller.DeckZone.Where(c => c is Minion).ToArray();
                if (found.Length == 0) return;
                Summon(game, controller, source, Pick(game, found).Card,
                    with: born => Enchant(game, source, enchantment, born));
            }
            R.Card(61434, "DMF_053", new Power { Trigger = AtTurnEnd(Run((game, controller, source, target, stack) =>
                SummonSized(game, controller, source, "DMF_053e"))) });
            R.Token(62043, "DMF_053e", new Power { Enchant = new Enchant(Effects.SetAttack(5), Effects.SetMaxHealth(5)) });
            R.Card(61436, "DMF_055", new Power { PowerTask = Run((game, controller, source, target, stack) =>
                SummonSized(game, controller, source, "DMF_055e")) });
            R.Token(62044, "DMF_055e", new Power { Enchant = new Enchant(Effects.SetAttack(10), Effects.SetMaxHealth(10)) });
            R.Card(61435, "DMF_054", Corruptible(new Power { PowerTask = Run((game, controller, source, target, stack) =>
                Draw(game, controller, c => c is Minion)) }, "DMF_054t"));
            R.Card(62151, "DMF_054t", new Power { PowerTask = Run((game, controller, source, target, stack) =>
                Draw(game, controller, c => c is Minion, card => Enchant(game, source, "DMF_054e", card))) });
            R.Token(66622, "DMF_054e", new Power { Enchant = new Enchant(Effects.ReduceCost(2)) });
            R.Card(61437, "DMF_056", new Power { PowerTask = Run((game, controller, source, target, stack) =>
            {
                for (int i = 0; i < 2; i++)
                {
                    var card = Generic.Draw(controller);
                    if (card != null && card.Zone == controller.HandZone) Enchant(game, source, "DMF_056e", card);
                }
            }) });
            R.Token(61440, "DMF_056e", new Power { Enchant = new Enchant(new Effect(GameTag.CARD_COSTS_HEALTH, EffectOperator.SET, 1)) });
            R.Card(61208, "DMF_116", new Power { PowerTask = Run((game, controller, source, target, stack) =>
            {
                if (!(target is Minion chosen) || !(source is Minion self)) return;
                new TransformCopyTask().Process(game, controller, self, chosen, new TaskStack());
                // untouchable-ok: finds this card's own entity after the copy.
                var now = controller.BoardZone.LastOrDefault(m => m.Id == self.Id) ?? self;
                Enchant(game, now, "DMF_116e", now);
                chosen.Silence();
            }) }, Targets((PlayReq.REQ_TARGET_IF_AVAILABLE, 0), (PlayReq.REQ_MINION_TARGET, 0)));
            R.Token(63585, "DMF_116e", new Power { Enchant = new Enchant(Effects.SetAttack(4), Effects.SetMaxHealth(4)) });
            R.Card(61642, "DMF_120", new Power { Trigger = new Trigger(TriggerType.AFTER_CAST)
            {
                TriggerSource = TriggerSource.FRIENDLY,
                SingleTask = Run((game, controller, source, target, stack) =>
                {
                    var held = controller.HandZone.Where(c => c.Cost > 0).ToArray();
                    if (held.Length > 0) Enchant(game, source, "DMF_120e2", Pick(game, held));
                })
            } });
            R.Token(63483, "DMF_120e2", new Power { Enchant = new Enchant(Effects.ReduceCost(1)) });
            R.Card(61643, "DMF_121", new Power { PowerTask = Run((game, controller, source, target, stack) =>
            {
                for (int i = controller.HandZone.Count(c => c is Spell); i > 0; i--)
                    Enchant(game, source, "DMF_121e2", (IPlayable)source);
            }) });
            R.Token(62100, "DMF_121e2", new Power { Enchant = new Enchant(Effects.AttackHealth_N(1)) });
            R.Card(61268, "DMF_184", Corruptible(new Power(), "DMF_184t"));
            R.Keep(61277, "DMF_184t");
            Func<int, Power> spirits = cost => new Power { PowerTask = Run((game, controller, source, target, stack) =>
            {
                var pool = Remix2019.Pool(game, source, c => IsMinion(c) && c.Cost == cost);
                if (pool.Length > 0) Summon(game, controller, source, Pick(game, pool));
            }) };
            R.Card(61283, "DMF_186", Corruptible(spirits(4), "DMF_186a"));
            R.Card(61668, "DMF_186a", spirits(7));
            R.Card(61282, "DMF_187", new Power { PowerTask = Run((game, controller, source, target, stack) =>
            {
                foreach (var spell in controller.HandZone.Where(c => c is Spell && c != source).ToArray())
                    Enchant(game, source, "DMF_187e", spell);
                Discover(game, controller, source, ClassPool(game, source, CardClass.PRIEST, IsSpell));
            }) });
            R.Token(62042, "DMF_187e", new Power { Enchant = new Enchant(Effects.ReduceCost(1)) });
        }

        private static void Rogue(Remix2019Registrar R)
        {
            R.Card(61635, "DMF_071", new Power { PowerTask = Run((game, controller, source, target, stack) =>
            {
                if (!(target is Minion minion)) return;
                int id = minion.Id;
                new ReturnHandTask(EntityType.TARGET).Process(game, controller, source, target, new TaskStack());
                var held = controller.HandZone.FirstOrDefault(c => c.Id == id) ?? controller.HandZone.LastOrDefault();
                if (held != null) Enchant(game, source, "DMF_071e", held);
            }) }, Targets((PlayReq.REQ_TARGET_IF_AVAILABLE, 0), (PlayReq.REQ_MINION_TARGET, 0), (PlayReq.REQ_FRIENDLY_TARGET, 0)));
            R.Token(61634, "DMF_071e", new Power { Enchant = new Enchant(Effects.SetCost(1)) { IsOneTurnEffect = true } });
            // Foxy Fraud is the Core reprint's own behaviour; its discount enchantment is already registered there.
            R.Card(61151, "DMF_511", new Power(), FoxyFraud.Configure);
            R.Card(61156, "DMF_513", new Power { Trigger = new Trigger(TriggerType.AFTER_ATTACK)
            {
                TriggerSource = TriggerSource.ENEMY,
                SingleTask = ComplexTask.Secret(Run((game, controller, source, target, stack) =>
                {
                    if (!(game.CurrentEventData?.EventSource is Minion attacker) || controller.BoardZone.IsFull) return;
                    Summon(game, controller, source, attacker.Card,
                        with: born => born.HasStealth = true);
                })),
                Condition = new SelfCondition(p => p is Minion && p.Game.CurrentEventData?.EventTarget == p.Controller.Opponent.Hero)
            } });
            R.Card(61157, "DMF_514", new Power { DeathrattleTask = Run((game, controller, source, target, stack) =>
            {
                for (int i = 0; i < 3; i++)
                    Generic.ShuffleIntoDeck(controller, source, Entity.FromCard(controller, Cards.FromId("DMF_514t")));
            }) });
            R.Card(61591, "DMF_514t", new Power { TopdeckTask = ComplexTask.DrawAfter(new SummonTask("DMF_514t2", SummonSide.DEFAULT)) });
            R.Keep(61592, "DMF_514t2");
            R.Card(61159, "DMF_515", new Power
            {
                PowerTask = Run((game, controller, source, target, stack) => Draw(game, controller, c => c is Spell)),
                ComboTask = Run((game, controller, source, target, stack) =>
                {
                    Draw(game, controller, c => c is Spell);
                    Draw(game, controller, c => c is Minion);
                })
            });
            R.Card(61162, "DMF_516", new Power { PowerTask = Run((game, controller, source, target, stack) =>
                Discover(game, controller, source,
                    controller.DeckZone.Select(c => c.Card).Distinct(SabberStoneCore.Identity.CardIdentity.Comparer).ToArray(),
                    ChoiceAction.STACK, Run((g, c, s, chosen, st) =>
                    {
                        foreach (var copy in c.DeckZone.Where(d => d.Card.IsSameCardAs(chosen.Card)).ToArray())
                            Generic.Draw(c, copy);
                    }))) });
            R.Card(61168, "DMF_517", Corruptible(new Power(), "DMF_517a"));
            R.Keep(61630, "DMF_517a");
            // Prize Plunderer: 1 damage per OTHER card played this turn (the count already holds this one), one hit at a time.
            R.Card(61171, "DMF_519", new Power { ComboTask = Run((game, controller, source, target, stack) =>
            {
                if (!(target is ICharacter victim)) return;
                for (int i = controller.NumCardsPlayedThisTurn - 1; i > 0 && victim.Zone?.Type == Zone.PLAY && victim.Health > 0; i--)
                    Damage(source, victim, 1);
            }) }, Targets((PlayReq.REQ_TARGET_FOR_COMBO, 0), (PlayReq.REQ_MINION_TARGET, 0)));
        }

        /// <summary>A step of a spell under its own sub-spell from the hero: around the step when it flies at the target, else before it.</summary>
        private static ISimpleTask Shown(string prefab, ISimpleTask step, bool atTarget) => new CustomTask((game, controller, source, target, stack) =>
        {
            var cue = !game.History ? null : atTarget && target != null ? game.PowerHistory.Cue(prefab, controller.Hero, target)
                : game.PowerHistory.Cue(prefab, controller.Hero);
            if (!atTarget) cue?.Dispose();
            step.Process(game, controller, source, target, stack);
            if (atTarget) cue?.Dispose();
        });

        private static void Shaman(Remix2019Registrar R)
        {
            R.Card(61222, "DMF_700", new Power { PowerTask = new TransformMinionTask(EntityType.ALLMINIONS, 0) });
            R.Card(61223, "DMF_701", Corruptible(new Power { PowerTask = new DamageTask(4, EntityType.TARGET, true) }, "DMF_701t"),
                Targets((PlayReq.REQ_TARGET_TO_PLAY, 0)));
            // The corrupted form authors only its wave of water, as a sub-spell; the ball is the plain card's.
            R.Card(61655, "DMF_701t", new Power { PowerTask = ComplexTask.Create(
                Shown("Rock_Missile_FX_Small:ff4e8608c719bde45b8398d1f0d1e95b", new DamageTask(4, EntityType.TARGET, true), true),
                Shown("DMFFX_Water_AE_HalfBoard_DunkTank_FX:cc974d4c00df7814f84c27a3942b96b5", new DamageTask(2, EntityType.OP_MINIONS, true), false)) }, Targets((PlayReq.REQ_TARGET_TO_PLAY, 0)));
            R.Card(61224, "DMF_702", new Power { PowerTask = ComplexTask.Create(new DamageTask(3, EntityType.TARGET, true),
                new AddEnchantmentTask("DMF_702e", EntityType.HERO)) },
                Targets((PlayReq.REQ_TARGET_TO_PLAY, 0), (PlayReq.REQ_MINION_TARGET, 0)));
            R.Token(61232, "DMF_702e", new Power { Enchant = new Enchant(Effects.Attack_N(3)) { IsOneTurnEffect = true } });
            R.Card(61225, "DMF_703", Corruptible(new Power { PowerTask = new SummonTask("DMF_703t2", SummonSide.RIGHT) }, "DMF_703t"));
            R.Card(63268, "DMF_703t", new Power { PowerTask = ComplexTask.Create(new SummonTask("DMF_703t2", SummonSide.RIGHT),
                new SummonTask("DMF_703t2", SummonSide.LEFT)) });
            R.Keep(63269, "DMF_703t2");
            R.Card(61226, "DMF_704", new Power { PowerTask = Run((game, controller, source, target, stack) =>
                Draw(game, controller, c => c is Weapon)) });
            R.Card(61227, "DMF_705", new Power { Trigger = new Trigger(TriggerType.AFTER_ATTACK)
            {
                TriggerSource = TriggerSource.HERO,
                SingleTask = Run((game, controller, source, target, stack) =>
                {
                    var mine = controller.BoardZone.Interactable.ToArray();
                    if (mine.Length > 0) Enchant(game, source, "DMF_705e", Pick(game, mine));
                })
            } });
            R.Token(63225, "DMF_705e", new Power { Enchant = new Enchant(Effects.AttackHealth_N(1)) });
            R.Card(61228, "DMF_706", new Power { PowerTask = Run((game, controller, source, target, stack) =>
            {
                int count = RemixIf.HeroAttackedThisTurn(source) ? 2 : 1;
                for (int i = 0; i < count; i++) Summon(game, controller, source, Cards.FromId("DMF_706t"));
            }) }, RemixKit.GlowsWhen(RemixIf.HeroAttackedThisTurn));
            R.Keep(63226, "DMF_706t");
            R.Card(61229, "DMF_707", new Power { Trigger = new Trigger(TriggerType.DEATH)
            {
                TriggerSource = TriggerSource.FRIENDLY,
                Condition = new SelfCondition(p => p is Minion m && m.IsRace(Race.MURLOC)),
                SingleTask = Run((game, controller, source, target, stack) =>
                    Remix2019.AddRandomToHand(game, controller, source, c => IsMinion(c) && c.Rarity == Rarity.LEGENDARY))
            } });
            R.Card(61230, "DMF_708", new Power { Aura = new Aura(AuraType.HERO, "DMF_708e")
                { Condition = SelfCondition.IsMyTurn, Restless = true } });
            R.Token(61662, "DMF_708e", new Power { Enchant = new Enchant(Effects.Attack_N(2), new Effect(GameTag.WINDFURY, EffectOperator.SET, 1)) });
            R.Card(61663, "DMF_709", new Power { Trigger = AtTurnEnd(Run((game, controller, source, target, stack) =>
            {
                foreach (var totem in controller.BoardZone.Interactable.Where(m => m != source && m.IsRace(Race.TOTEM))
                    .Cast<IPlayable>().Concat(controller.HandZone.Where(c => c is Minion m && m.IsRace(Race.TOTEM)))
                    .Concat(controller.DeckZone.Where(c => c is Minion m && m.IsRace(Race.TOTEM))).ToArray())
                    Enchant(game, source, "DMF_709e", totem);
            })) });
            R.Token(61664, "DMF_709e", new Power { Enchant = new Enchant(Effects.AttackHealth_N(1)) });
        }

        private static void Warlock(Remix2019Registrar R)
        {
            R.Card(61202, "DMF_110", new Power { PowerTask = Run((game, controller, source, target, stack) =>
            {
                foreach (var minion in AllMinions(game).Where(m => m != source && !m.IsRace(Race.DEMON)).ToArray())
                    Damage(source, minion, 2);
            }) });
            R.Card(61203, "DMF_111", new Power { PowerTask = new AddEnchantmentTask("DMF_111e", EntityType.TARGET) },
                Targets((PlayReq.REQ_TARGET_IF_AVAILABLE, 0), (PlayReq.REQ_MINION_TARGET, 0), (PlayReq.REQ_FRIENDLY_TARGET, 0),
                    (PlayReq.REQ_TARGET_WITH_RACE, 15)));
            R.Token(61881, "DMF_111e", new Power { Enchant = new Enchant(Effects.Attack_N(3), new Effect(GameTag.LIFESTEAL, EffectOperator.SET, 1))
                { IsOneTurnEffect = true } });
            R.Card(61205, "DMF_113", new Power { PowerTask = Run((game, controller, source, target, stack) =>
            {
                var drawn = new System.Collections.Generic.List<IPlayable>();
                for (int i = 0; i < 2; i++) Draw(game, controller, c => c is Minion, drawn.Add);
                if (drawn.Count == 2 && drawn.All(c => c.Card.IsRace(Race.DEMON)))
                    foreach (var demon in drawn) Enchant(game, source, "DMF_113e", demon);
            }) });
            R.Token(61209, "DMF_113e", new Power { Enchant = new Enchant(Effects.ReduceCost(2)) });
            R.Keep(61206, "DMF_114");
            R.Card(61207, "DMF_115", new Power { PowerTask = Run((game, controller, source, target, stack) =>
            {
                foreach (var player in new[] { controller, controller.Opponent })
                    if (player.BaseMana > 0) player.BaseMana--;
            }) });
            Func<int, Power> disaster = count => new Power { PowerTask = Run((game, controller, source, target, stack) =>
            {
                foreach (var minion in Some(game, controller.Opponent.BoardZone.Interactable, count)) minion.Destroy();
            }) };
            R.Card(61254, "DMF_117", Corruptible(disaster(1), "DMF_117t"));
            R.Card(61666, "DMF_117t", Corruptible(disaster(2), "DMF_117t2"));
            R.Card(61667, "DMF_117t2", disaster(3));
            Func<bool, Power> tickatus = enemy => new Power { PowerTask = Run((game, controller, source, target, stack) =>
            {
                var victim = enemy ? controller.Opponent : controller;
                for (int i = 0; i < 5 && victim.DeckZone.Count > 0; i++)
                    victim.SetasideZone.Add(victim.DeckZone.Remove(victim.DeckZone.TopCard));
            }) };
            R.Card(61646, "DMF_118", Corruptible(tickatus(false), "DMF_118t"));
            R.Card(62039, "DMF_118t", tickatus(true));
            R.Card(61648, "DMF_119", new Power { PowerTask = Run((game, controller, source, target, stack) =>
            {
                var held = controller.HandZone.Where(c => c != source).ToArray();
                if (held.Length > 0)
                {
                    int low = held.Min(c => c.Cost);
                    Generic.DiscardBlock.Invoke(controller, Pick(game, held.Where(c => c.Cost == low).ToArray()));
                }
                foreach (var minion in controller.BoardZone.Interactable.ToArray()) Enchant(game, source, "DMF_119e", minion);
            }) });
            R.Token(61883, "DMF_119e", new Power { Enchant = new Enchant(Effects.AttackHealth_N(1)) });
            R.Card(61884, "DMF_533", new Power { DeathrattleTask = new SummonTask("DMF_533t", 2) });
            R.Keep(63273, "DMF_533t");
        }

        private static void Warrior(Remix2019Registrar R)
        {
            R.Card(61237, "DMF_521", new Power { PowerTask = new WeaponTask("DMF_521t") });
            R.Keep(62240, "DMF_521t");
            R.Card(61238, "DMF_522", new Power { PowerTask = Run((game, controller, source, target, stack) =>
                Split(game, controller, source, 5, () => AllMinions(game).Where(Attack).Cast<ICharacter>().ToArray())) });
            R.Card(61242, "DMF_523", new Power { DeathrattleTask = ComplexTask.Create(new AddCardTo("DMF_523t", EntityType.HAND),
                new AddCardTo("DMF_523t", EntityType.HAND)) });
            Action<Game, Controller, IEntity, string> hand = (game, controller, source, buff) =>
            {
                foreach (var race in new[] { Race.MECHANICAL, Race.DRAGON, Race.PIRATE })
                {
                    var found = controller.HandZone.Where(c => c is Minion m && m.IsRace(race)).ToArray();
                    if (found.Length > 0) Enchant(game, source, buff, Pick(game, found));
                }
            };
            R.Card(61246, "DMF_524", new Power { Trigger = new Trigger(TriggerType.AFTER_ATTACK)
            {
                TriggerSource = TriggerSource.HERO,
                SingleTask = Run((game, controller, source, target, stack) => hand(game, controller, source, "DMF_524e"))
            } });
            R.Token(61247, "DMF_524e", new Power { Enchant = new Enchant(Effects.AttackHealth_N(1)) });
            R.Card(61248, "DMF_525", new Power { PowerTask = Run((game, controller, source, target, stack) =>
            {
                foreach (var race in new[] { Race.MECHANICAL, Race.DRAGON, Race.PIRATE })
                    Draw(game, controller, c => c is Minion m && m.IsRace(race));
            }) });
            R.Card(61249, "DMF_526", Corruptible(new Power { PowerTask = Run((game, controller, source, target, stack) =>
                Draw(game, controller, c => c is Minion m && m.IsRush)) }, "DMF_526a"));
            R.Card(61427, "DMF_526a", new Power { PowerTask = Run((game, controller, source, target, stack) =>
                Draw(game, controller, c => c is Minion m && m.IsRush, card => Enchant(game, source, "DMF_526e", card))) });
            R.Token(61250, "DMF_526e", new Power { Enchant = new Enchant(Effects.Attack_N(2), Effects.Health_N(1)) });
            R.Card(61262, "DMF_529", new Power { Trigger = new Trigger(TriggerType.AFTER_ATTACK)
            {
                TriggerSource = TriggerSource.FRIENDLY,
                SingleTask = Run((game, controller, source, target, stack) =>
                {
                    if (game.CurrentEventData?.EventSource is Minion m && m.IsRush)
                        Damage(source, controller.Opponent.Hero, 2);
                })
            } });
            R.Card(61263, "DMF_530", new Power { PowerTask = Run((game, controller, source, target, stack) =>
            {
                var found = controller.HandZone.Where(c => c is Minion m && m.HasTaunt).ToArray();
                if (found.Length > 0) Enchant(game, source, "DMF_530e", Pick(game, found));
            }) });
            R.Token(63566, "DMF_530e", new Power { Enchant = new Enchant(Effects.AttackHealth_N(5)) });
            R.Card(61426, "DMF_531", new Power { PowerTask = Run((game, controller, source, target, stack) =>
            {
                var found = controller.HandZone.Where(c => c is Minion && c != source).ToArray();
                if (found.Length > 0) Enchant(game, source, "DMF_531e", Pick(game, found));
            }) });
            R.Token(63160, "DMF_531e", new Power { Enchant = new Enchant(Effects.AttackHealth_N(1)) });
        }
    }
}
