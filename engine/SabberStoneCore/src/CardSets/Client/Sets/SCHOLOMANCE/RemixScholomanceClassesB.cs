using System;
using System.Linq;
using SabberStoneCore.Actions;
using SabberStoneCore.Auras;
using SabberStoneCore.CardSets.Client.Adventures.DungeonRun;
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
        private const string SoulFragment = "SCH_307t";

        private static bool HeroHealthChanged(Controller controller) => RemixIf.HeroHealthChangedThisTurn(controller.Hero);

        // Takes one Soul Fragment out of the deck, if there is one.
        private static bool SpendFragment(Controller controller)
        {
            var fragment = controller.DeckZone.FirstOrDefault(c => c.Card.IsSameCardAs(Cards.FromId(SoulFragment)));
            if (fragment == null) return false;
            controller.GraveyardZone.Add(controller.DeckZone.Remove(fragment));
            return true;
        }

        private static void ShuffleFragments(Controller controller, IEntity source)
        {
            for (int i = 0; i < 2; i++)
                Generic.ShuffleIntoDeck(controller, source, Entity.FromCard(controller, Cards.FromId(SoulFragment)));
        }

        private static void Priest(Remix2019Registrar R)
        {
            // Cabal Acolyte.
            R.Card(59619, "SCH_120", new Power { Trigger = OnSpellburst((game, controller, self, spell) =>
            {
                var weak = controller.Opponent.BoardZone.Interactable.Where(m => m.AttackDamage <= 2).ToArray();
                if (weak.Length > 0 && !controller.BoardZone.IsFull)
                    new ControlTask(EntityType.TARGET).Process(game, controller, self, Pick(game, weak), new TaskStack());
            }) });

            // Disciplinarian Gandling.
            R.Card(59623, "SCH_126", new Power { Trigger = new Trigger(TriggerType.AFTER_PLAY_MINION)
            {
                TriggerSource = TriggerSource.FRIENDLY,
                SingleTask = Run((game, controller, source, target, stack) =>
                {
                    if (!(game.CurrentEventData?.EventSource is Minion played) || played == source
                        || played.Zone != controller.BoardZone) return;
                    played.Destroy();
                    game.DeathProcessingAndAuraUpdate();
                    Summon(game, controller, source, Cards.FromId("SCH_126t"));
                })
            } });
            R.Keep(61092, "SCH_126t");

            // Power Word: Feast.
            R.Card(59572, "SCH_136", new Power { PowerTask = Run((game, controller, source, target, stack) =>
            {
                Enchant(game, source, "SCH_136e", target);
                Enchant(game, source, "SCH_136e2", target);
            }) }, Needs(PlayReq.REQ_TARGET_TO_PLAY, PlayReq.REQ_MINION_TARGET));
            R.Token(59573, "SCH_136e", new Power { Enchant = new Enchant(Effects.AttackHealth_N(2)) });
            R.Token(60986, "SCH_136e2", new Power { Trigger = new Trigger(TriggerType.TURN_END)
            {
                SingleTask = Run((game, controller, source, target, stack) =>
                {
                    if (!(source is Enchantment feast) || !(feast.Target is Minion fed)) return;
                    fed.Damage = 0;
                    feast.Remove();
                })
            } });

            R.Keep(59579, "SCH_137");

            // Flesh Giant.
            R.Card(59585, "SCH_140", new Power { Aura = new AdaptiveCostEffect(p =>
                p.Game.HistoryFacts.Query.HealthChanges().Count(c => c.ControllerId == p.Controller.Id
                    && c.ActiveControllerId == p.Controller.Id)) });

            Studies(R, 58974, "SCH_233", 60188, "SCH_233e", c => c.Type == CardType.MINION && c.IsRace(Race.DRAGON));

            // Brittlebone Destroyer.
            R.Card(59222, "SCH_513", new Power { PowerTask = Run((game, controller, source, target, stack) =>
            {
                if (target is Minion chosen && RemixIf.HeroHealthChangedThisTurn(source)) chosen.Destroy();
            }) }, RemixKit.GlowsWhen(RemixIf.HeroHealthChangedThisTurn, card =>
            {
                Needs(PlayReq.REQ_TARGET_IF_AVAILABLE, PlayReq.REQ_MINION_TARGET, PlayReq.REQ_NONSELF_TARGET)(card);
                card.TargetingAvailabilityPredicate = (controller, _) => HeroHealthChanged(controller);
            }));

            // Raise Dead.
            R.Card(59223, "SCH_514", new Power { PowerTask = Run((game, controller, source, target, stack) =>
            {
                Damage(source, controller.Hero, 3, true);
                foreach (var minion in Some(game, Remix2019.FriendlyDead(game, controller), 2))
                    AddToHand(controller, source, minion);
            }) });
        }

        private static void Rogue(Remix2019Registrar R)
        {
            // Shifty Sophomore.
            R.Card(58975, "SCH_234", new Power { Trigger = OnSpellburst((game, controller, self, spell) =>
                Remix2019.AddRandomToHand(game, controller, self, c => c.Combo)) });

            // Infiltrator Lilian.
            R.Card(59691, "SCH_426", new Power { DeathrattleTask = Run((game, controller, source, target, stack) =>
            {
                var lilian = Summon(game, controller, source, Cards.FromId("SCH_426t"));
                if (lilian == null || lilian.Zone != controller.BoardZone) return;
                var enemies = controller.Opponent.BoardZone.Interactable.Cast<ICharacter>()
                    .Append(controller.Opponent.Hero).ToArray();
                BossHelpers.ForcedAttack(lilian, Pick(game, enemies));
            }) });
            R.Keep(60409, "SCH_426t");

            // Vulpera Toxinblade.
            R.Card(59400, "SCH_519", new Power { Aura = new Aura(AuraType.WEAPON, "SCH_519e")
                { Condition = new SelfCondition(_ => true), Restless = true } });
            R.Token(59412, "SCH_519e", new Power { Enchant = new Enchant(Effects.Attack_N(2)) });

            // Self-Sharpening Sword.
            R.Card(59989, "SCH_622", new Power { Trigger = new Trigger(TriggerType.AFTER_ATTACK)
            {
                TriggerSource = TriggerSource.HERO,
                SingleTask = new AddEnchantmentTask("SCH_622e", EntityType.SOURCE)
            } });
            R.Token(59988, "SCH_622e", new Power { Enchant = new Enchant(Effects.Attack_N(1)) });

            // Plagiarize.
            R.Card(59877, "SCH_706", new Power { Trigger = new Trigger(TriggerType.TURN_END)
            {
                EitherTurn = true,
                TriggerSource = TriggerSource.ENEMY,
                SingleTask = ComplexTask.Secret(Run((game, controller, source, target, stack) =>
                {
                    var theirs = game.HistoryFacts.Query.Plays(game.HistoryFacts.Query.ThisTurn)
                        .Where(play => play.ControllerId == controller.Opponent.Id)
                        .Select(play => game.HistoryEntity(play.EntityId)?.Card).Where(c => c != null).ToArray();
                    foreach (var card in theirs) AddToHand(controller, source, card);
                }))
            } });
        }

        private static void Shaman(Remix2019Registrar R)
        {
            // Diligent Notetaker.
            R.Card(58977, "SCH_236", new Power { Trigger = OnSpellburst((game, controller, self, spell) =>
                AddToHand(controller, self, spell.Card)) });

            // Molten Blast: an Elemental for each damage.
            R.Card(59214, "SCH_271", new Power { PowerTask = Run((game, controller, source, target, stack) =>
            {
                int amount = 2 + controller.CurrentSpellPower;
                Damage(source, (ICharacter)target, 2, true);
                for (int i = 0; i < amount; i++) Summon(game, controller, source, Cards.FromId("SCH_271t"));
            }) }, Needs(PlayReq.REQ_TARGET_TO_PLAY));
            R.Keep(59699, "SCH_271t");

            // Rune Dagger.
            R.Card(58790, "SCH_301", new Power { Trigger = new Trigger(TriggerType.AFTER_ATTACK)
            {
                TriggerSource = TriggerSource.HERO,
                SingleTask = new AddEnchantmentTask("SCH_301e", EntityType.HERO)
            } });
            R.Token(59950, "SCH_301e", new Power
            {
                Enchant = new Enchant(new Effect(GameTag.SPELLPOWER, EffectOperator.ADD, 1)) { IsOneTurnEffect = true }
            });

            // Tidal Wave (Lifesteal is its own tag).
            R.Card(59694, "SCH_535", new Power { PowerTask = new DamageTask(3, EntityType.ALLMINIONS, true) });

            // Totem Goliath.
            R.Card(59558, "SCH_615", new Power { DeathrattleTask = Run((game, controller, source, target, stack) =>
            {
                foreach (var totem in new[] { "CS2_050", "CS2_051", "CS2_052", "NEW1_009" })
                    Summon(game, controller, source, Cards.FromId(totem));
            }) });
        }

        private static void Warlock(Remix2019Registrar R)
        {
            // Boneweb Egg: discarding it hatches it too.
            ISimpleTask Spiders() => new SummonTask("SCH_147t", 2);
            R.Card(59605, "SCH_147", new Power
            {
                DeathrattleTask = Spiders(),
                Trigger = new Trigger(TriggerType.DISCARD)
                {
                    TriggerActivation = TriggerActivation.HAND,
                    TriggerSource = TriggerSource.SELF,
                    SingleTask = Spiders()
                }
            });
            R.Keep(60256, "SCH_147t");

            Studies(R, 59628, "SCH_158", 60182, "SCH_158e", c => c.Type == CardType.MINION && c.IsRace(Race.DEMON));

            // School Spirits and the Soul Fragments.
            R.Card(58796, "SCH_307", new Power { PowerTask = Run((game, controller, source, target, stack) =>
            {
                foreach (var minion in AllMinions(game)) Damage(source, minion, 2, true);
                ShuffleFragments(controller, source);
            }) });
            R.Card(59723, "SCH_307t", new Power
            {
                TopdeckTask = ComplexTask.DrawAfter(new HealTask(2, EntityType.HERO))
            });

            // Void Drinker.
            R.Card(59192, "SCH_343", new Power { PowerTask = Run((game, controller, source, target, stack) =>
            {
                if (SpendFragment(controller)) Enchant(game, source, "SCH_343e", (IPlayable)source);
            }) });
            R.Token(59729, "SCH_343e", new Power { Enchant = new Enchant(Effects.AttackHealth_N(3)) });

            // Shadowlight Scholar.
            R.Card(59263, "SCH_517", new Power { PowerTask = Run((game, controller, source, target, stack) =>
            {
                if (target != null && SpendFragment(controller)) Damage(source, (ICharacter)target, 3);
            }) }, card =>
            {
                Needs(PlayReq.REQ_TARGET_IF_AVAILABLE, PlayReq.REQ_NONSELF_TARGET)(card);
                card.TargetingAvailabilityPredicate = (controller, _) =>
                    controller.DeckZone.Any(c => c.Card.IsSameCardAs(Cards.FromId(SoulFragment)));
            });
        }

        private static void Warrior(Remix2019Registrar R)
        {
            Studies(R, 58978, "SCH_237", 60176, "SCH_237e", c => c.Type == CardType.MINION && c[GameTag.RUSH] == 1);

            // Reaper's Scythe: after its Spellburst, the hero also hits the neighbors this turn.
            R.Card(58979, "SCH_238", new Power { Trigger = new MultiTrigger(
                OnSpellburst((game, controller, self, spell) => self[GameTag.TAG_SCRIPT_DATA_NUM_1] = game.Turn),
                new Trigger(TriggerType.ATTACK)
                {
                    TriggerSource = TriggerSource.HERO,
                    SingleTask = Run((game, controller, source, target, stack) =>
                    {
                        var scythe = (Weapon)source;
                        if (scythe[GameTag.TAG_SCRIPT_DATA_NUM_1] != game.Turn
                            || !(game.CurrentEventData?.EventTarget is Minion defender)) return;
                        var line = defender.Controller.BoardZone.ToArray(); // untouchable-ok: neighbors are by position
                        int at = Array.IndexOf(line, defender);
                        foreach (var i in new[] { at - 1, at + 1 })
                            if (i >= 0 && i < line.Length && !line[i].Untouchable)
                                Damage(controller.Hero, line[i], controller.Hero.TotalAttackDamage);
                    })
                }) });

            // Playmaker: a Rush minion's twin with 1 Health.
            R.Card(59101, "SCH_317", new Power { Trigger = new Trigger(TriggerType.AFTER_PLAY_MINION)
            {
                TriggerSource = TriggerSource.FRIENDLY,
                SingleTask = Run((game, controller, source, target, stack) =>
                {
                    if (!(game.CurrentEventData?.EventSource is Minion played) || played == source
                        || played.Card[GameTag.RUSH] != 1 || controller.BoardZone.IsFull) return;
                    Generic.Copy(controller, source, played, Zone.PLAY,
                        initialize: RemixKit.Born(twin => twin.Damage += twin.Health - 1));
                })
            } });

            // Troublemaker.
            R.Card(59175, "SCH_337", new Power { Trigger = AtTurnEnd(Run((game, controller, source, target, stack) =>
            {
                for (int i = 0; i < 2; i++)
                {
                    var ruffian = Summon(game, controller, source, Cards.FromId("SCH_337t"));
                    if (ruffian == null || ruffian.Zone != controller.BoardZone) continue;
                    var enemies = controller.Opponent.BoardZone.Interactable
                        .Where(m => m.Health > 0 && !m.ToBeDestroyed).Cast<ICharacter>()
                        .Append(controller.Opponent.Hero).ToArray();
                    BossHelpers.ForcedAttack(ruffian, Pick(game, enemies));
                }
            })) });
            R.Keep(59949, "SCH_337t");

            // In Formation!
            R.Card(59410, "SCH_525", new Power { PowerTask = Run((game, controller, source, target, stack) =>
            {
                for (int i = 0; i < 2; i++)
                    Remix2019.AddRandomToHand(game, controller, source,
                        c => c.Type == CardType.MINION && c[GameTag.TAUNT] == 1);
            }) });

            // Rattlegore comes back one smaller each time.
            R.Card(59947, "SCH_621", new Power { DeathrattleTask = Run((game, controller, source, target, stack) =>
            {
                int deaths = ((IPlayable)source)[GameTag.TAG_SCRIPT_DATA_NUM_1] + 1;
                if (deaths >= 9 || controller.BoardZone.IsFull) return;
                var next = (Minion)Entity.FromCard(controller, ((IPlayable)source).Card);
                next[GameTag.TAG_SCRIPT_DATA_NUM_1] = deaths;
                next.AttackDamage = 9 - deaths;
                next.Health = 9 - deaths;
                Generic.SummonBlock.Invoke(game, next, -1, source);
            }) });
        }
    }
}
