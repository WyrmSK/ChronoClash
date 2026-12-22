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
        private static Trigger AtTurnEnd(ISimpleTask task) => new Trigger(TriggerType.TURN_END)
        {
            TriggerSource = TriggerSource.FRIENDLY,
            SingleTask = task
        };

        private static void Neutrals(Remix2019Registrar R)
        {
            // Voracious Reader.
            R.Card(59590, "SCH_142", new Power { Trigger = AtTurnEnd(Run((game, controller, source, target, stack) =>
            {
                for (int held = controller.HandZone.Count; held < 3; held++) Generic.Draw(controller);
            })) });

            R.Keep(59595, "SCH_143");
            R.Keep(59599, "SCH_145");

            // Robes of Protection.
            R.Card(59601, "SCH_146", new Power { Aura = new Aura(AuraType.BOARD, "SCH_146e") });
            R.Token(62298, "SCH_146e", new Power { Enchant = new Enchant(
                new Effect(GameTag.CANT_BE_TARGETED_BY_SPELLS, EffectOperator.SET, 1),
                new Effect(GameTag.CANT_BE_TARGETED_BY_HERO_POWERS, EffectOperator.SET, 1)) });

            // Enchanted Cauldron.
            R.Card(59627, "SCH_157", new Power { Trigger = OnSpellburst((game, controller, self, spell) =>
            {
                int cost = CostRules.PlayedCost(spell);
                new CastRandomSpellTask(c => c.Type == CardType.SPELL && c.Cost == cost && !c.IsQuest)
                    .Process(game, controller, self, null, new TaskStack());
            }) });

            // Wandmaker.
            R.Card(59646, "SCH_160", new Power { PowerTask = Run((game, controller, source, target, stack) =>
            {
                var spells = ClassPool(game, source, controller.BaseClass, c => c.Type == CardType.SPELL && c.Cost == 1);
                if (spells.Length > 0) AddToHand(controller, source, Pick(game, spells));
            }) });

            // Vectus: two Whelps with the Deathrattles of your dead.
            R.Card(59658, "SCH_162", new Power { PowerTask = Run((game, controller, source, target, stack) =>
            {
                for (int i = 0; i < 2; i++)
                {
                    var whelp = Summon(game, controller, source, Cards.FromId("SCH_162t"));
                    if (whelp == null) return;
                    var donors = game.HistoryFacts.Query.FriendlyDeaths(controller.Id)
                        .Where(d => d.HadDeathrattle).Select(d => game.HistoryEntity(d.EntityId)).Where(e => e != null).ToArray();
                    if (donors.Length > 0) PayloadRules.GainDeathrattles(whelp, Pick(game, donors), "SCH_162e");
                }
            }) });
            R.Keep(59659, "SCH_162t");
            R.Token(61850, "SCH_162e", new Power());

            // Speaker Gidra: Attack and Health equal to the spell's Cost.
            R.Card(59253, "SCH_182", new Power { Trigger = OnSpellburst((game, controller, self, spell) =>
            {
                // remix 8.45: its own "Increased stats." once with the total (script data), not one per Mana.
                int cost = CostRules.PlayedCost(spell);
                if (cost > 0) Generic.AddEnchantmentBlock(game, Cards.FromId("SCH_182e"), (IPlayable)self, self, cost, cost);
            }) });
            R.Token(62032, "SCH_182e", new Power { Enchant = Enchants.Enchants.AddAttackHealthScriptTag });

            // Onyx Magescribe.
            R.Card(58971, "SCH_230", new Power { Trigger = OnSpellburst((game, controller, self, spell) =>
            {
                var spells = ClassPool(game, self, controller.BaseClass, c => c.Type == CardType.SPELL);
                for (int i = 0; i < 2 && spells.Length > 0; i++) AddToHand(controller, self, Pick(game, spells));
            }) });

            // Intrepid Initiate.
            R.Card(58972, "SCH_231", new Power { Trigger = OnSpellburst((game, controller, self, spell) =>
                Enchant(game, self, "SCH_231e", self)) });
            R.Token(58982, "SCH_231e", new Power { Enchant = new Enchant(Effects.Attack_N(2)) });

            // Crimson Hothead.
            R.Card(58973, "SCH_232", new Power { Trigger = OnSpellburst((game, controller, self, spell) =>
                Enchant(game, self, "SCH_232e", self)) });
            R.Token(58983, "SCH_232e", new Power { Enchant = new Enchant(Effects.Attack_N(1), Effects.TauntEff) });

            // Devolving Missiles.
            R.Card(58976, "SCH_235", new Power { PowerTask = Run((game, controller, source, target, stack) =>
            {
                for (int i = 0; i < 3; i++)
                {
                    var enemies = controller.Opponent.BoardZone.Interactable.ToArray();
                    if (enemies.Length == 0) return;
                    new TransformMinionTask(EntityType.TARGET, -1)
                        .Process(game, controller, source, Pick(game, enemies), new TaskStack());
                }
            }) });

            // Steward of Scrolls.
            R.Card(59027, "SCH_245", new Power { PowerTask = new DiscoverTask(CardType.SPELL) });

            // Pen Flinger: comes back, and its Spellburst with it.
            R.Card(59039, "SCH_248", new Power
            {
                PowerTask = new DamageTask(1, EntityType.TARGET),
                Trigger = OnSpellburst((game, controller, self, spell) =>
                {
                    new ReturnHandTask(EntityType.SOURCE).Process(game, controller, self, null, new TaskStack());
                    self[Spellburst] = 1;
                })
            }, Needs(PlayReq.REQ_TARGET_IF_AVAILABLE, PlayReq.REQ_MINION_TARGET, PlayReq.REQ_NONSELF_TARGET));

            Studies(R, 59213, "SCH_270", 59700, "SCH_270e",
                c => c.Type == CardType.MINION && c[GameTag.SPELLPOWER] > 0);

            // Ras Frostwhisper.
            R.Card(59216, "SCH_273", new Power { Trigger = AtTurnEnd(Run((game, controller, source, target, stack) =>
            {
                int amount = 1 + controller.CurrentSpellPower;
                var enemies = controller.Opponent.BoardZone.Interactable.Cast<ICharacter>()
                    .Append(controller.Opponent.Hero).ToArray();
                foreach (var enemy in enemies) Damage(source, enemy, amount);
            })) });

            // Manafeeder Panthara.
            R.Card(59259, "SCH_283", new Power { PowerTask = Run((game, controller, source, target, stack) =>
            {
                if (RemixIf.HeroPowerUsedThisTurn(source)) Generic.Draw(controller);
            }) }, RemixKit.GlowsWhen(RemixIf.HeroPowerUsedThisTurn));

            // Animated Broomstick.
            R.Card(59029, "SCH_311", new Power { PowerTask = Run((game, controller, source, target, stack) =>
            {
                foreach (var minion in controller.BoardZone.Interactable.Where(m => m != source).ToArray())
                    RemixKit.GainRush(minion);
            }) });

            // Tour Guide: the next Hero Power is free.
            R.Card(59035, "SCH_312", new Power { PowerTask = new AddEnchantmentTask("SCH_312e", EntityType.CONTROLLER) });
            R.Token(60564, "SCH_312e", new Power { Aura = new Aura(AuraType.HEROPOWER, Effects.SetCost(0))
            {
                RemoveTrigger = (TriggerType.INSPIRE, null)
            } });

            // Wretched Tutor.
            R.Card(59036, "SCH_313", new Power { Trigger = OnSpellburst((game, controller, self, spell) =>
            {
                foreach (var minion in AllMinions(game).Where(m => m != self)) Damage(self, minion, 2);
            }) });

            // Wand Thief.
            R.Card(59556, "SCH_350", new Power { ComboTask = new DiscoverTask(CardType.SPELL, CardClass.MAGE) });

            // Potion of Illusion: 1/1 copies of your minions.
            R.Card(59621, "SCH_352", new Power { PowerTask = Run((game, controller, source, target, stack) =>
            {
                foreach (var minion in controller.BoardZone.Interactable.ToArray())
                {
                    if (controller.HandZone.IsFull) return;
                    var copy = Entity.FromCard(controller, minion.Card,
                        new EntityData { { GameTag.DISPLAYED_CREATOR, source.Id } });
                    Generic.AddHandPhase.Invoke(controller, copy);
                    Enchant(game, source, "SCH_352e", copy);
                    Enchant(game, source, "SCH_352e2", copy);
                }
            }) });
            R.Token(59846, "SCH_352e", new Power { Enchant = new Enchant(Effects.SetAttackHealth(1)) });
            R.Token(66896, "SCH_352e2", new Power { Enchant = new Enchant(Effects.SetCost(1)) { RemoveWhenPlayed = true } });

            // Doctor Krastinov.
            R.Card(59690, "SCH_425", new Power { Trigger = new Trigger(TriggerType.ATTACK)
            {
                TriggerSource = TriggerSource.SELF,
                SingleTask = Run((game, controller, source, target, stack) =>
                {
                    var weapon = controller.Hero.Weapon;
                    if (weapon != null) Enchant(game, source, "SCH_425e", weapon);
                })
            } });
            R.Token(62279, "SCH_425e", new Power { Enchant = new Enchant(
                Effects.Attack_N(1), new Effect(GameTag.DURABILITY, EffectOperator.ADD, 1)) });

            // Brain Freeze.
            R.Card(59207, "SCH_509", new Power
            {
                PowerTask = new SetGameTagTask(GameTag.FROZEN, 1, EntityType.TARGET),
                ComboTask = ComplexTask.Create(new SetGameTagTask(GameTag.FROZEN, 1, EntityType.TARGET),
                    new DamageTask(3, EntityType.TARGET, true))
            }, Needs(PlayReq.REQ_TARGET_TO_PLAY, PlayReq.REQ_MINION_TARGET));

            // Coerce: a damaged minion, or with Combo any.
            R.Card(59402, "SCH_521", new Power
            {
                PowerTask = new DestroyTask(EntityType.TARGET),
                ComboTask = new DestroyTask(EntityType.TARGET)
            }, card =>
            {
                Needs(PlayReq.REQ_TARGET_TO_PLAY, PlayReq.REQ_MINION_TARGET)(card);
                card.SourceTargetingPredicate = (source, chosen) => chosen is Minion m
                    && (source.Controller.IsComboActive || m.Damage > 0);
                card.TargetingAvailabilityPredicate = (controller, _) => controller.IsComboActive
                    || controller.BoardZone.AnyInteractable(m => m.Damage > 0)
                    || controller.Opponent.BoardZone.AnyInteractable(m => m.Damage > 0);
            });

            // Steeldancer.
            R.Card(59403, "SCH_522", new Power { PowerTask = Run((game, controller, source, target, stack) =>
            {
                int cost = controller.Hero.Weapon?.AttackDamage ?? 0;
                var minions = Remix2019.Pool(game, source, c => c.Type == CardType.MINION && c.Cost == cost,
                    PoolDestination.Summon);
                if (minions.Length > 0) Summon(game, controller, source, Pick(game, minions));
            }) });

            // Sorcerous Substitute.
            R.Card(59576, "SCH_530", new Power { PowerTask = Run((game, controller, source, target, stack) =>
            {
                if (RemixIf.SpellDamage(source) && !controller.BoardZone.IsFull)
                    Generic.Copy(controller, source, (IPlayable)source, Zone.PLAY);
            }) }, RemixKit.GlowsWhen(RemixIf.SpellDamage));

            // Trick Totem.
            R.Card(59703, "SCH_537", new Power { Trigger = AtTurnEnd(new CastRandomSpellTask(
                c => c.Type == CardType.SPELL && c.Cost <= 3 && !c.IsQuest)) });

            // Cutting Class.
            R.Card(60023, "SCH_623", new Power
            {
                Aura = new AdaptiveCostEffect(p => p.Controller.Hero.Weapon?.AttackDamage ?? 0),
                PowerTask = new DrawTask(2)
            });

            // The three seniors leave a ghost in hand.
            R.Card(59911, "SCH_707", new Power { DeathrattleTask = new AddCardTo("SCH_707t", EntityType.HAND) });
            R.Keep(59912, "SCH_707t");
            R.Card(59914, "SCH_708", new Power { DeathrattleTask = new AddCardTo("SCH_708t", EntityType.HAND) });
            R.Keep(59915, "SCH_708t");
            R.Card(59916, "SCH_709", new Power { DeathrattleTask = new AddCardTo("SCH_709t", EntityType.HAND) });
            R.Keep(59917, "SCH_709t");

            // Ogremancer.
            R.Card(59918, "SCH_710", new Power { Trigger = new Trigger(TriggerType.CAST_SPELL)
            {
                TriggerSource = TriggerSource.ENEMY,
                SingleTask = new SummonTask("SCH_710t", SummonSide.DEFAULT)
            } });
            R.Keep(59919, "SCH_710t");

            R.Card(59948, "SCH_711", new Power { DeathrattleTask = Run((game, controller, source, target, stack) =>
            {
                var minions = Remix2019.Pool(game, source, c => c.Type == CardType.MINION && c.Cost == 7,
                    PoolDestination.Summon);
                if (minions.Length > 0) Summon(game, controller, source, Pick(game, minions));
            }) });

            // Educated Elekk remembers every spell and puts them back into your deck.
            R.Card(60090, "SCH_714", new Power
            {
                Trigger = new Trigger(TriggerType.CAST_SPELL)
                {
                    TriggerSource = TriggerSource.ALL,
                    SingleTask = Run((game, controller, source, target, stack) =>
                    {
                        if (game.CurrentEventData?.EventSource is Spell spell)
                            PayloadRules.StoreCard(source, 1, spell.Card);
                    })
                },
                DeathrattleTask = Run((game, controller, source, target, stack) =>
                {
                    foreach (var kept in PayloadRules.Entries((IPlayable)source, 1).ToArray())
                        Generic.ShuffleIntoDeck(controller, source, Entity.FromCard(controller, kept.Card));
                })
            });

        }
    }
}
