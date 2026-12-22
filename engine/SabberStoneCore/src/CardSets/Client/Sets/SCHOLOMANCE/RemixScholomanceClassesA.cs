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

namespace SabberStoneCore.CardSets.Client.Sets
{
    internal static partial class RemixScholomance
    {
        // "Discover a X. Your next one costs (1) less."
        private static void Studies(Remix2019Registrar R, int dbf, string id, int effectDbf, string effect,
            Func<Card, bool> match)
        {
            R.Card(dbf, id, new Power { PowerTask = Run((game, controller, source, target, stack) =>
            {
                var offer = Some(game, RemixKit.DiscoverPool(game, source, controller.BaseClass, match), 3);
                if (offer.Length > 0)
                    Generic.CreateChoiceCards.Invoke(controller, source, null, ChoiceType.GENERAL, ChoiceAction.HAND,
                        offer, null);
                Enchant(game, source, effect, controller.Hero);
            }) });
            var next = new SelfCondition(p => match(p.Card));
            R.Token(effectDbf, effect, new Power { Aura = new Aura(AuraType.HAND, Effects.ReduceCost(1))
            {
                Condition = next,
                RemoveTrigger = (TriggerType.PLAY_CARD, next)
            } });
        }

        private static int BeastCount(Controller controller) =>
            controller.BoardZone.CountInteractable(m => m.Card.IsRace(Race.BEAST));

        private static void Druid(Remix2019Registrar R)
        {
            // Gibberling.
            R.Card(59001, "SCH_242", new Power { Trigger = OnSpellburst((game, controller, self, spell) =>
                Summon(game, controller, self, Cards.FromId("SCH_242"))) });

            Studies(R, 59163, "SCH_333", 60329, "SCH_333e", c => c.Type == CardType.SPELL);

            // Lightning Bloom.
            R.Card(60016, "SCH_427", new Power { PowerTask = Run((game, controller, source, target, stack) =>
                controller.UsedMana = Math.Max(0, controller.UsedMana - 2)) }, card => card.Overload = 2);

            // Partner Assignment.
            R.Card(59456, "SCH_606", new Power { PowerTask = Run((game, controller, source, target, stack) =>
            {
                foreach (int cost in new[] { 2, 3 })
                    Remix2019.AddRandomToHand(game, controller, source,
                        c => c.Type == CardType.MINION && c.Cost == cost && c.IsRace(Race.BEAST));
            }) });

            // Runic Carvings.
            // Only the Rush option is overloaded, and by two.
            R.Card(59542, "SCH_612", new Power(), card => card.Overload = 0);
            ISimpleTask Totems(bool rush) => Run((game, controller, source, target, stack) =>
            {
                for (int i = 0; i < 4; i++)
                {
                    Summon(game, controller, source, Cards.FromId("SCH_612t"),
                        with: born => { if (rush) RemixKit.GainRush(born); });
                }
                if (rush) Generic.Overload(controller, (IPlayable)source, 2);
            });
            R.Card(59543, "SCH_612a", new Power { PowerTask = Totems(false) });
            R.Card(59544, "SCH_612b", new Power { PowerTask = Totems(true) }, card => card.Overload = 0);
            R.Keep(59552, "SCH_612t");

            // Groundskeeper.
            R.Card(59553, "SCH_613", new Power { PowerTask = Run((game, controller, source, target, stack) =>
            {
                if (target == null || !RemixIf.HoldingBigSpell(source)) return;
                new HealTask(5, EntityType.TARGET).Process(game, controller, source, target, new TaskStack());
            }) }, RemixKit.GlowsWhen(RemixIf.HoldingBigSpell, Needs(PlayReq.REQ_TARGET_IF_AVAILABLE)));

            // Forest Warden Omu.
            R.Card(59555, "SCH_614", new Power { Trigger = OnSpellburst((game, controller, self, spell) =>
                controller.UsedMana = 0) });

            // Twilight Runner.
            R.Card(59614, "SCH_616", new Power { Trigger = new Trigger(TriggerType.ATTACK)
            {
                TriggerSource = TriggerSource.SELF,
                SingleTask = new DrawTask(2)
            } });
        }

        private static void Hunter(Remix2019Registrar R)
        {
            // Wolpertinger.
            R.Card(59170, "SCH_133", new Power { PowerTask = Run((game, controller, source, target, stack) =>
            {
                if (!controller.BoardZone.IsFull) Generic.Copy(controller, source, (IPlayable)source, Zone.PLAY);
            }) });

            // Krolusk Barkstripper.
            R.Card(58980, "SCH_239", new Power { Trigger = OnSpellburst((game, controller, self, spell) =>
            {
                var enemies = controller.Opponent.BoardZone.Interactable.ToArray();
                if (enemies.Length > 0) Pick(game, enemies).Destroy();
            }) });

            // Teacher's Pet.
            R.Card(59026, "SCH_244", new Power { DeathrattleTask = Run((game, controller, source, target, stack) =>
            {
                var beasts = Remix2019.Pool(game, source,
                    c => c.Type == CardType.MINION && c.Cost == 3 && c.IsRace(Race.BEAST), PoolDestination.Summon);
                if (beasts.Length > 0) Summon(game, controller, source, Pick(game, beasts));
            }) });

            Studies(R, 58782, "SCH_300", 60183, "SCH_300e",
                c => c.Type == CardType.MINION && c[GameTag.DEATHRATTLE] == 1);

            // Bloated Python.
            R.Card(59188, "SCH_340", new Power { DeathrattleTask = new SummonTask("SCH_340t", SummonSide.DEATHRATTLE) });
            R.Keep(61173, "SCH_340t");

            // Professor Slate.
            R.Card(60004, "SCH_539", new Power { Trigger = new Trigger(TriggerType.CAST_SPELL)
            {
                TriggerSource = TriggerSource.FRIENDLY,
                SingleTask = Run((game, controller, source, target, stack) =>
                {
                    if (game.CurrentEventData?.EventSource is Spell spell) spell[GameTag.POISONOUS] = 1;
                })
            } });

            // Overwhelm.
            R.Card(59449, "SCH_604", new Power { PowerTask = Run((game, controller, source, target, stack) =>
                Damage(source, (ICharacter)target, 2 + BeastCount(controller), true)) },
                Needs(PlayReq.REQ_TARGET_TO_PLAY, PlayReq.REQ_MINION_TARGET));

            // Shan'do Wildclaw.
            R.Card(59457, "SCH_607", new Power());
            R.Card(59896, "SCH_607a", new Power { PowerTask = Run((game, controller, source, target, stack) =>
            {
                if (source is Minion self && target is Minion beast)
                    new TransformCopyTask().Process(game, controller, self, beast, new TaskStack());
            }) }, card =>
            {
                Needs(PlayReq.REQ_TARGET_IF_AVAILABLE, PlayReq.REQ_MINION_TARGET, PlayReq.REQ_FRIENDLY_TARGET,
                    PlayReq.REQ_NONSELF_TARGET)(card);
                card.SourceTargetingPredicate = (source, chosen) => chosen.Card.IsRace(Race.BEAST);
            });
            R.Card(59898, "SCH_607b", new Power { PowerTask = Run((game, controller, source, target, stack) =>
            {
                foreach (var beast in controller.DeckZone.Where(c => c is Minion && c.Card.IsRace(Race.BEAST)).ToArray())
                    Enchant(game, source, "SCH_607e", beast);
            }) });
            R.Token(59695, "SCH_607e", new Power { Enchant = new Enchant(Effects.AttackHealth_N(1)) });

            // Guardian Animals.
            R.Card(59539, "SCH_610", new Power { PowerTask = Run((game, controller, source, target, stack) =>
            {
                for (int i = 0; i < 2 && !controller.BoardZone.IsFull; i++)
                {
                    var beasts = controller.DeckZone
                        .Where(c => c is Minion && c.Card.IsRace(Race.BEAST) && c.Card.Cost <= 5).ToArray();
                    if (beasts.Length == 0) return;
                    var beast = (Minion)controller.DeckZone.Remove(Pick(game, beasts));
                    Generic.SummonBlock.Invoke(game, beast, -1, source);
                    RemixKit.GainRush(beast);
                }
            }) });

            // Adorable Infestation.
            R.Card(59705, "SCH_617", new Power { PowerTask = Run((game, controller, source, target, stack) =>
            {
                Enchant(game, source, "SCH_617e", target);
                Summon(game, controller, source, Cards.FromId("SCH_617t"));
                AddToHand(controller, source, Cards.FromId("SCH_617t"));
            }) }, Needs(PlayReq.REQ_TARGET_TO_PLAY, PlayReq.REQ_MINION_TARGET));
            R.Token(59708, "SCH_617e", new Power { Enchant = new Enchant(Effects.AttackHealth_N(1)) });
            R.Keep(59706, "SCH_617t");
        }

        private static void Mage(Remix2019Registrar R)
        {
            // Firebrand.
            R.Card(59000, "SCH_241", new Power { Trigger = OnSpellburst((game, controller, self, spell) =>
            {
                for (int i = 0; i < 4; i++)
                {
                    var enemies = controller.Opponent.BoardZone.Interactable
                        .Where(m => m.Health > 0 && !m.ToBeDestroyed).ToArray();
                    if (enemies.Length == 0) return;
                    Damage(self, Pick(game, enemies), 1);
                }
            }) });

            // Wyrm Weaver.
            R.Card(59002, "SCH_243", new Power { Trigger = OnSpellburst((game, controller, self, spell) =>
            {
                for (int i = 0; i < 2; i++) Summon(game, controller, self, Cards.FromId("NEW1_012"));
            }) });

            R.Keep(59013, "SCH_310");

            // Combustion: the excess spills onto both neighbors.
            R.Card(59540, "SCH_348", new Power { PowerTask = Run((game, controller, source, target, stack) =>
            {
                if (!(target is Minion victim)) return;
                var line = victim.Controller.BoardZone.ToArray(); // untouchable-ok: neighbors are by position
                int at = Array.IndexOf(line, victim);
                var beside = new[] { at - 1, at + 1 }.Where(i => i >= 0 && i < line.Length).Select(i => line[i])
                    .Where(m => !m.Untouchable).ToArray();
                int amount = 4 + controller.CurrentSpellPower, excess = amount - Math.Max(0, victim.Health);
                Damage(source, victim, 4, true);
                if (excess > 0)
                    foreach (var neighbor in beside) Damage(source, neighbor, excess);
            }) }, Needs(PlayReq.REQ_TARGET_TO_PLAY, PlayReq.REQ_MINION_TARGET));

            // Cram Session.
            R.Card(59639, "SCH_353", new Power { PowerTask = Run((game, controller, source, target, stack) =>
            {
                int count = 1 + controller.CurrentSpellPower;
                for (int i = 0; i < count; i++) Generic.Draw(controller);
            }) });

            // Mozaki, Master Duelist.
            R.Card(58770, "SCH_400", new Power { Trigger = new Trigger(TriggerType.AFTER_CAST)
            {
                TriggerSource = TriggerSource.FRIENDLY,
                SingleTask = new AddEnchantmentTask("SCH_400e2", EntityType.SOURCE)
            } });
            R.Token(61093, "SCH_400e2", new Power
            {
                Enchant = new Enchant(new Effect(GameTag.SPELLPOWER, EffectOperator.ADD, 1))
            });
        }

        private static void Paladin(Remix2019Registrar R)
        {
            // Turalyon, the Tenured.
            R.Card(59569, "SCH_135", new Power { Trigger = new Trigger(TriggerType.ATTACK)
            {
                TriggerSource = TriggerSource.SELF,
                SingleTask = Run((game, controller, source, target, stack) =>
                {
                    if (game.CurrentEventData?.EventTarget is Minion defender) Enchant(game, source, "SCH_135e", defender);
                })
            } });
            R.Token(59900, "SCH_135e", new Power { Enchant = new Enchant(Effects.SetAttackHealth(3)) });

            // Blessing of Authority.
            R.Card(59583, "SCH_138", new Power { PowerTask = Run((game, controller, source, target, stack) =>
            {
                Enchant(game, source, "SCH_138e", target);
                Enchant(game, source, "SCH_138e2", target);
            }) }, Needs(PlayReq.REQ_TARGET_TO_PLAY, PlayReq.REQ_MINION_TARGET));
            R.Token(59901, "SCH_138e", new Power { Enchant = new Enchant(Effects.AttackHealth_N(8)) });
            R.Token(60248, "SCH_138e2", new Power
            {
                Enchant = new Enchant(new Effect(GameTag.CANNOT_ATTACK_HEROES, EffectOperator.SET, 1))
                {
                    IsOneTurnEffect = true
                }
            });

            // Devout Pupil.
            R.Card(59584, "SCH_139", new Power { Aura = new AdaptiveCostEffect(p =>
                p.Game.HistoryFacts.Query.PlayerActions().Count(a => a.Kind == HistoryPlayerActionKind.PlayCard
                    && a.TargetId > 0
                    && p.Game.IdEntityDic.TryGetValue(a.SourceId, out var spell) && spell is Spell
                    && spell.Controller == p.Controller
                    && p.Game.IdEntityDic.TryGetValue(a.TargetId, out var on) && on.Controller == p.Controller)) });

            // High Abbess Alura.
            R.Card(59587, "SCH_141", new Power { Trigger = OnSpellburst((game, controller, self, cast) =>
            {
                var spells = controller.DeckZone.OfType<Spell>().Where(s => !s.Card.IsQuest && !s.Card.IsSecret).ToArray();
                if (spells.Length == 0) return;
                var spell = (Spell)controller.DeckZone.Remove(Pick(game, spells));
                var targets = spell.ValidPlayTargets?.ToArray() ?? Array.Empty<ICharacter>();
                var target = targets.Contains((ICharacter)self) ? (ICharacter)self
                    : targets.Length > 0 ? Pick(game, targets) : null;
                controller.SetasideZone.Add(spell);
                Generic.CastSpell.Invoke(controller, game, spell, target,
                    spell.Card.ChooseOne ? 1 : 0);
            }) });

            // Argent Braggart.
            R.Card(59616, "SCH_149", new Power { PowerTask = Run((game, controller, source, target, stack) =>
            {
                var self = (Minion)source;
                var others = AllMinions(game).Where(m => m != source).ToArray();
                if (others.Length == 0) return;
                self.AttackDamage = Math.Max(self.AttackDamage, others.Max(m => m.AttackDamage));
                self.Health = Math.Max(self.Health, others.Max(m => m.Health));
            }) });

            // First Day of School.
            R.Card(59038, "SCH_247", new Power { PowerTask = Run((game, controller, source, target, stack) =>
            {
                for (int i = 0; i < 2; i++)
                    Remix2019.AddRandomToHand(game, controller, source, c => c.Type == CardType.MINION && c.Cost == 1);
            }) });

            // Wave of Apathy: 1 Attack until your next turn.
            R.Card(59083, "SCH_250", new Power { PowerTask = Run((game, controller, source, target, stack) =>
            {
                // One -1 per point above 1: a "set" could not be lifted again when your turn starts.
                foreach (var enemy in controller.Opponent.BoardZone.Interactable)
                    for (int over = enemy.AttackDamage - 1; over > 0; over--)
                        Enchant(game, source, "SCH_250e", enemy);
            }) });
            R.Token(59084, "SCH_250e", new Power
            {
                Enchant = new Enchant(Effects.Attack_N(-1)),
                Trigger = new Trigger(TriggerType.TURN_START)
                {
                    TriggerSource = TriggerSource.FRIENDLY,
                    SingleTask = RemoveEnchantmentTask.Task
                }
            });

            // Gift of Luminance.
            R.Card(58791, "SCH_302", new Power { PowerTask = Run((game, controller, source, target, stack) =>
            {
                if (!(target is Minion minion)) return;
                minion.HasDivineShield = true;
                if (!controller.BoardZone.IsFull)
                    Generic.Copy(controller, source, minion, Zone.PLAY,
                        initialize: RemixKit.Born(born => Enchant(game, source, "SCH_302e", born)));
            }) }, Needs(PlayReq.REQ_TARGET_TO_PLAY, PlayReq.REQ_MINION_TARGET));
            R.Token(59904, "SCH_302e", new Power { Enchant = new Enchant(Effects.SetAttackHealth(1)) });

            // Ceremonial Maul.
            R.Card(59408, "SCH_523", new Power { Trigger = OnSpellburst((game, controller, self, spell) =>
            {
                if (controller.BoardZone.IsFull) return;
                var student = Summon(game, controller, self, Cards.FromId("SCH_523t"));
                if (student == null) return;
                student.AttackDamage = CostRules.PlayedCost(spell);
                student.Health = CostRules.PlayedCost(spell);
            }) });
            R.Keep(59954, "SCH_523t");

            // Shield of Honor.
            R.Card(59409, "SCH_524", new Power { PowerTask = Run((game, controller, source, target, stack) =>
            {
                Enchant(game, source, "SCH_524e", target);
                if (target is Minion minion) minion.HasDivineShield = true;
            }) }, card =>
            {
                Needs(PlayReq.REQ_TARGET_TO_PLAY, PlayReq.REQ_MINION_TARGET, PlayReq.REQ_DAMAGED_TARGET)(card);
            });
            R.Token(61083, "SCH_524e", new Power { Enchant = new Enchant(Effects.Attack_N(3)) });

            // Lord Barov.
            R.Card(59411, "SCH_526", new Power
            {
                PowerTask = Run((game, controller, source, target, stack) =>
                {
                    foreach (var minion in AllMinions(game).Where(m => m != source))
                        Enchant(game, source, "SCH_526e", minion);
                }),
                DeathrattleTask = Run((game, controller, source, target, stack) =>
                {
                    foreach (var minion in AllMinions(game)) Damage(source, minion, 1);
                })
            });
            R.Token(60005, "SCH_526e", new Power { Enchant = new Enchant(Effects.SetMaxHealth(1)) });

            // Goody Two-Shields.
            R.Card(59594, "SCH_532", new Power { Trigger = OnSpellburst((game, controller, self, spell) =>
                ((Minion)self).HasDivineShield = true) });

            // Commencement.
            R.Card(59602, "SCH_533", new Power { PowerTask = Run((game, controller, source, target, stack) =>
            {
                var minions = controller.DeckZone.Where(c => c is Minion).ToArray();
                if (minions.Length == 0 || controller.BoardZone.IsFull) return;
                var minion = (Minion)controller.DeckZone.Remove(Pick(game, minions));
                Generic.SummonBlock.Invoke(game, minion, -1, source);
                Enchant(game, source, "SCH_533e", minion);
                minion.HasDivineShield = true;
            }) });
            R.Token(59603, "SCH_533e", new Power { Enchant = new Enchant(Effects.TauntEff) });

            R.Keep(59963, "SCH_712");
        }
    }
}
