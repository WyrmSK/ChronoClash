using System;
using System.Collections.Generic;
using System.Linq;
using SabberStoneCore.Auras;
using SabberStoneCore.Conditions;
using SabberStoneCore.Enchants;
using SabberStoneCore.Enums;
using SabberStoneCore.Model;
using SabberStoneCore.Model.Entities;
using SabberStoneCore.Tasks;
using SabberStoneCore.Tasks.SimpleTasks;
using SabberStoneCore.Triggers;

namespace SabberStoneCore.CardSets.Client.Adventures.DungeonRun
{
    // Tombs of Terror bosses (ULDA_BOSS_*, https://hearthstone.wiki.gg/wiki/Tombs_of_Terror), drawn by the SoloStone
    // remix run (remix.9; remix/bosses/tombs-of-terror.md lists which are here and why the others are not). Each hero
    // is plain; the hero power, its tokens and enchantments follow the card text (the facts file). Costs, Health and
    // keywords (Burst of Light's Lifesteal) come from the facts tags.
    internal static class TombsOfTerrorBosses
    {
        // Plaguebringer's effect (the power's, and the remix relic's on its player enchantment, RemixRelics844).
        internal static Power Plaguebringer() => new Power {
            Aura = new Aura(AuraType.HAND, Effects.ReduceCost(2)) { Condition = SelfCondition.IsSpell },
            Trigger = new Trigger(TriggerType.CAST_SPELL) {
                TriggerSource = TriggerSource.FRIENDLY,
                SingleTask = new CustomTask((game, controller, source, target, stack) =>
                    SabberStoneCore.Actions.Generic.Overload(controller, source as IPlayable ?? controller.Hero, 1)) } };

        internal static readonly string[] Lackeys = { "DAL_613", "DAL_614", "DAL_615", "DAL_739", "DAL_741", "ULD_616", "DRG_052" };

        internal static void Apply(Action<int, string, Action<Card>> register)
        {
            // Waste Wanderer Cardish. Boom Bullets (2): Summon a 0/2 Goblin Bomb. Give all other Goblin Bombs +1 Attack.
            register(57084, "ULDA_BOSS_01h", DungeonRunCards.Plain);
            register(57085, "ULDA_BOSS_01p", card => {
                card.PlayAvailabilityPredicate = (c, _) => !c.BoardZone.IsFull;
                Untargeted(card, new CustomTask((game, controller, source, target, stack) => {
                    var others = BossHelpers.AllInteractable(controller).Where(m => m.Card.Id == "BOT_031").ToList();
                    new SummonTask("BOT_031").Process(game, controller, source, null, stack);
                    foreach (var bomb in others)
                        new AddEnchantmentTask("ULDA_BOSS_01e", EntityType.TARGET).Process(game, controller, source, bomb, stack);
                }));
            });
            register(57707, "ULDA_BOSS_01e", card => Enchantment(card, Effects.Attack_N(1)));

            // Nash the Greatworm. Belch (3): Summon a minion that died this game (either side).
            register(57092, "ULDA_BOSS_04h", DungeonRunCards.Plain);
            register(57091, "ULDA_BOSS_04p", card => {
                card.PlayAvailabilityPredicate = (c, _) => !c.BoardZone.IsFull && DeadMinions(c).Any();
                Untargeted(card, new CustomTask((game, controller, source, target, stack) => {
                    var dead = BossHelpers.RandomOf(game, DeadMinions(controller));
                    if (dead != null) new SummonTask(SummonSide.DEFAULT, dead.Card).Process(game, controller, source, null, stack);
                }));
            });

            // Squeamlish. Druid of the Rat (2): Give your minions +1/+1.
            register(57102, "ULDA_BOSS_07h", DungeonRunCards.Plain);
            register(57103, "ULDA_BOSS_07p", card => {
                card.PlayAvailabilityPredicate = (c, _) => c.BoardZone.AnyInteractable();
                Untargeted(card, new AddEnchantmentTask("ULDA_BOSS_07e", EntityType.MINIONS));
            });
            register(57708, "ULDA_BOSS_07e", card => Enchantment(card, Effects.AttackHealth_N(1)));

            // Demolisher 3V-11. Armor Repairs (2): Gain 2 Armor. If you have less than 10 Armor, gain 4 instead.
            register(57104, "ULDA_BOSS_09h", DungeonRunCards.Plain);
            register(57105, "ULDA_BOSS_09p", card => Untargeted(card, new CustomTask((game, controller, source, target, stack) =>
                new ArmorTask(controller.Hero.Armor < 10 ? 4 : 2).Process(game, controller, source, null, stack))));

            // Terraviss. Well Equipped (2): Put a random Rogue spell or weapon into your hand.
            register(57106, "ULDA_BOSS_10h", DungeonRunCards.Plain);
            register(57107, "ULDA_BOSS_10p", card => {
                card.PlayAvailabilityPredicate = (c, _) => !c.HandZone.IsFull;
                Untargeted(card, RandomToHand(c => c.Class == CardClass.ROGUE && (c.Type == CardType.SPELL || c.Type == CardType.WEAPON)));
            });

            // R.O.B.O.L.D. Unstable Weaponry (passive): After you summon a Mech, deal 2 damage to a random enemy.
            register(57313, "ULDA_BOSS_11h", DungeonRunCards.Plain);
            register(57223, "ULDA_BOSS_11p", card => {
                Actions.PassiveHeroPowerRules.Mark(card);
                card.Power = new Power { Trigger = new Trigger(TriggerType.AFTER_SUMMON) {
                    TriggerSource = TriggerSource.MINIONS, Condition = SelfCondition.IsRace(Race.MECHANICAL),
                    SingleTask = ComplexTask.DamageRandomTargets(1, EntityType.ENEMIES, 2) } };
                DungeonRunCards.Plain(card);
            });

            // Snakeflinger Scalesnout. Snakeshot (2): Summon a 1/1 Snake and give it Poisonous.
            register(57317, "ULDA_BOSS_13h", DungeonRunCards.Plain);
            register(57229, "ULDA_BOSS_13p", card => SummonWith(card, "EX1_554t", "ULDA_BOSS_13e"));
            register(59419, "ULDA_BOSS_13e", card => Enchantment(card, new Effect(GameTag.POISONOUS, EffectOperator.SET, 1)));

            // Lt. Herring. Puffertrooper (2): Give your Murlocs Rush.
            register(57319, "ULDA_BOSS_15h", DungeonRunCards.Plain);
            register(57231, "ULDA_BOSS_15p", card => {
                card.PlayAvailabilityPredicate = (c, _) => c.BoardZone.AnyInteractable(m => m.Card.IsRace(Race.MURLOC));
                Untargeted(card, ComplexTask.Create(
                    new IncludeTask(EntityType.MINIONS), new FilterStackTask(SelfCondition.IsRace(Race.MURLOC)),
                    new AddEnchantmentTask("ULDA_BOSS_15e", EntityType.STACK)));
            });
            register(57461, "ULDA_BOSS_15e", card => Enchantment(card, Effects.Rush));

            // Battrund. Under Wraps (passive): After you play a minion, give it Reborn.
            register(57320, "ULDA_BOSS_16h", DungeonRunCards.Plain);
            register(57232, "ULDA_BOSS_16p", card => PassiveTrigger(card, TriggerType.AFTER_PLAY_MINION, TriggerSource.FRIENDLY,
                new AddEnchantmentTask("ULDA_BOSS_16e", EntityType.TARGET)));
            register(57462, "ULDA_BOSS_16e", card => Enchantment(card, new Effect(GameTag.REBORN, EffectOperator.SET, 1)));

            // Ichabod the Cursed. Spreading the Curse (2): Summon a Leper Gnome and give it Rush.
            register(57321, "ULDA_BOSS_17h", DungeonRunCards.Plain);
            register(57233, "ULDA_BOSS_17p", card => SummonWith(card, "EX1_029", "ULDA_BOSS_17e"));
            register(57463, "ULDA_BOSS_17e", card => Enchantment(card, Effects.Rush));

            // Twizzleflux. Plagued Horde (2): Give a minion "Deathrattle: Deal 2 damage to the enemy hero."
            register(57322, "ULDA_BOSS_18h", DungeonRunCards.Plain);
            register(57234, "ULDA_BOSS_18p", card => Targeted(card, new AddEnchantmentTask("ULDA_BOSS_18e", EntityType.TARGET), PlayReq.REQ_MINION_TARGET));
            register(57464, "ULDA_BOSS_18e", card => {
                card.Power = new Power { DeathrattleTask = new DamageTask(2, EntityType.OP_HERO) };
                DungeonRunCards.Plain(card);
            });

            // Sothis. Titan Ritual (2): Summon two 1/1 Mogu Cultists.
            register(57323, "ULDA_BOSS_19h", DungeonRunCards.Plain);
            register(57237, "ULDA_BOSS_19p", card => {
                card.PlayAvailabilityPredicate = (c, _) => !c.BoardZone.IsFull;
                Untargeted(card, new SummonTask("ULD_705", 2));
            });

            // Colossus of the Sun. Power of Wrath (0): Deal 1 damage to all damaged minions.
            register(57344, "ULDA_BOSS_22h", DungeonRunCards.Plain);
            register(57240, "ULDA_BOSS_22p", card => {
                card.PlayAvailabilityPredicate = (c, _) => BossHelpers.AllInteractable(c).Any(m => m.Damage > 0);
                Untargeted(card, new CustomTask((game, controller, source, target, stack) => {
                    foreach (var m in BossHelpers.AllInteractable(controller).Where(m => m.Damage > 0).ToList())
                        new DamageTask(1, EntityType.TARGET).Process(game, controller, source, m, stack);
                }));
            });

            // Skarik. Hatching Time (2): Reduce the Cost of Beasts in your hand by (1).
            register(57345, "ULDA_BOSS_23h", DungeonRunCards.Plain);
            register(57241, "ULDA_BOSS_23p", card => {
                card.PlayAvailabilityPredicate = (c, _) => c.HandZone.Any(p => p is Minion && p.Card.IsRace(Race.BEAST));
                Untargeted(card, ComplexTask.Create(
                    new IncludeTask(EntityType.HAND), new FilterStackTask(SelfCondition.IsRace(Race.BEAST)),
                    new AddEnchantmentTask("ULDA_BOSS_23e", EntityType.STACK)));
            });
            register(57466, "ULDA_BOSS_23e", card => Enchantment(card, Effects.ReduceCost(1)));

            // Suspicious Palm Tree. Corrupted Oasis (2): Add two 2/2 Treants to your hand.
            register(57346, "ULDA_BOSS_24h", DungeonRunCards.Plain);
            register(57242, "ULDA_BOSS_24p", card => {
                card.PlayAvailabilityPredicate = (c, _) => !c.HandZone.IsFull;
                Untargeted(card, new AddCardTo("EX1_158t", EntityType.HAND, 2));
            });

            // Beetle Herder Zenda. Beetle Stampede (2): Summon a Plated Beetle.
            register(57347, "ULDA_BOSS_25h", DungeonRunCards.Plain);
            register(57243, "ULDA_BOSS_25p", card => {
                card.PlayAvailabilityPredicate = (c, _) => !c.BoardZone.IsFull;
                Untargeted(card, new SummonTask("LOOT_413"));
            });

            // Thudd Lockspring. Gatling Wand (2): Deal 2 damage split among enemy minions.
            register(57348, "ULDA_BOSS_26h", DungeonRunCards.Plain);
            register(57244, "ULDA_BOSS_26p", card => {
                card.PlayAvailabilityPredicate = (c, _) => c.Opponent.BoardZone.AnyInteractable();
                Untargeted(card, new EnqueueTask(2, ComplexTask.DamageRandomTargets(1, EntityType.OP_MINIONS, 1)));
            });

            // Ol' Toomba. "Retired" Treasure Hunter (2): Copy a card from your opponent's hand (a random one).
            register(57349, "ULDA_BOSS_27h", DungeonRunCards.Plain);
            register(57245, "ULDA_BOSS_27p", card => {
                card.PlayAvailabilityPredicate = (c, _) => !c.HandZone.IsFull && c.Opponent.HandZone.Count > 0;
                Untargeted(card, new CustomTask((game, controller, source, target, stack) => {
                    var copy = BossHelpers.RandomOf(game, controller.Opponent.HandZone);
                    if (copy != null) new AddCardTo(copy.Card, EntityType.HAND).Process(game, controller, source, null, stack);
                }));
            });

            // Ozara. Mother of Sand (passive): After you Overload, summon a Dust Devil.
            register(57351, "ULDA_BOSS_29h", DungeonRunCards.Plain);
            // The Overload event comes after the card's own tasks have run, so the trigger executes at once (as LOOT_064's).
            register(57247, "ULDA_BOSS_29p", card => {
                Actions.PassiveHeroPowerRules.Mark(card);
                card.Power = new Power { Trigger = new Trigger(TriggerType.OVERLOAD) {
                    TriggerSource = TriggerSource.FRIENDLY, FastExecution = true, SingleTask = new SummonTask("EX1_243") } };
                DungeonRunCards.Plain(card);
            });

            // Ermavar. Fireshaper (passive): After you cast a spell, deal 2 damage randomly split among all enemies.
            register(57352, "ULDA_BOSS_30h", DungeonRunCards.Plain);
            register(57248, "ULDA_BOSS_30p", card => PassiveTrigger(card, TriggerType.AFTER_CAST, TriggerSource.FRIENDLY,
                new EnqueueTask(2, ComplexTask.DamageRandomTargets(1, EntityType.ENEMIES, 1))));

            // Pillager Drasar. Pillaged Relics (2): Give a minion +1/+1, Divine Shield or Taunt at random.
            register(57353, "ULDA_BOSS_31h", DungeonRunCards.Plain);
            register(57249, "ULDA_BOSS_31p", card => Targeted(card, new CustomTask((game, controller, source, target, stack) => {
                if (!(target is Minion minion)) return;
                switch (DungeonRunCards.Pick(game, 3))
                {
                    case 0: new AddEnchantmentTask("ULDA_BOSS_31e1", EntityType.TARGET).Process(game, controller, source, minion, stack); break;
                    case 1: new SetGameTagTask(GameTag.DIVINE_SHIELD, 1, EntityType.TARGET).Process(game, controller, source, minion, stack); break;
                    default: new SetGameTagTask(GameTag.TAUNT, 1, EntityType.TARGET).Process(game, controller, source, minion, stack); break;
                }
            }), PlayReq.REQ_MINION_TARGET));
            register(57509, "ULDA_BOSS_31e1", card => Enchantment(card, Effects.AttackHealth_N(1)));

            // Edra. Whispering Sentinel (1): Summon a 1/1 Wisp. Give it Lifesteal.
            register(57354, "ULDA_BOSS_32h", DungeonRunCards.Plain);
            register(57251, "ULDA_BOSS_32p", card => {
                card.PlayAvailabilityPredicate = (c, _) => !c.BoardZone.IsFull;
                Untargeted(card, ComplexTask.Create(
                    new SummonTask("CS2_231", SummonSide.DEFAULT, true), new SetGameTagTask(GameTag.LIFESTEAL, 1, EntityType.STACK)));
            });

            // Dovo Fastfuse. Tomb Boomin' (2): Deal 4 damage split randomly between all characters.
            register(57356, "ULDA_BOSS_34h", DungeonRunCards.Plain);
            register(57255, "ULDA_BOSS_34p", card => Untargeted(card, new EnqueueTask(4, ComplexTask.DamageRandomTargets(1, EntityType.ALL, 1))));

            // Alda Petrik. Running Wild (2): Draw a minion from your deck. If it's a Beast, add another copy to your hand.
            register(57363, "ULDA_BOSS_41h", DungeonRunCards.Plain);
            register(57270, "ULDA_BOSS_41p", card => {
                card.PlayAvailabilityPredicate = (c, _) => c.DeckZone.Any(p => p is Minion);
                Untargeted(card, new CustomTask((game, controller, source, target, stack) => {
                    var pick = BossHelpers.RandomOf(game, controller.DeckZone.Where(p => p is Minion));
                    if (pick == null) return;
                    var drawn = Actions.Generic.Draw(controller, pick);
                    if (drawn != null && drawn.Card.IsRace(Race.BEAST) && !controller.HandZone.IsFull)
                        new AddCardTo(drawn.Card, EntityType.HAND).Process(game, controller, source, null, stack);
                }));
            });

            // Jolene Knottley. Spoil the Ending (2): Copy a spell in your opponent's hand. It costs (2) less.
            register(57365, "ULDA_BOSS_43h", DungeonRunCards.Plain);
            register(57272, "ULDA_BOSS_43p", card => {
                card.PlayAvailabilityPredicate = (c, _) => !c.HandZone.IsFull && c.Opponent.HandZone.Any(p => p is Spell);
                Untargeted(card, new CustomTask((game, controller, source, target, stack) => {
                    var spell = BossHelpers.RandomOf(game, controller.Opponent.HandZone.Where(p => p is Spell));
                    if (spell == null || controller.HandZone.IsFull) return;
                    new AddCardTo(spell.Card, EntityType.HAND).Process(game, controller, source, null, stack);
                    new AddEnchantmentTask("ULDA_BOSS_43e1", EntityType.TARGET)
                        .Process(game, controller, source, controller.HandZone[controller.HandZone.Count - 1], stack);
                }));
            });
            register(57530, "ULDA_BOSS_43e1", card => Enchantment(card, Effects.ReduceCost(2)));

            // Belloc Brightblade. Reliquary's Relics (passive): After your opponent casts a spell, put a copy into your hand.
            register(57367, "ULDA_BOSS_45h", DungeonRunCards.Plain);
            register(57274, "ULDA_BOSS_45p", card => PassiveTrigger(card, TriggerType.AFTER_CAST, TriggerSource.ENEMY,
                new CustomTask((game, controller, source, target, stack) => {
                    if (target != null && !controller.HandZone.IsFull)
                        new AddCardTo(target.Card, EntityType.HAND).Process(game, controller, source, null, stack);
                })));

            // Wildtooth. Maw of the Desert (0): Destroy the minion with the lowest Health (a random one of the tied).
            register(57368, "ULDA_BOSS_46h", DungeonRunCards.Plain);
            register(57275, "ULDA_BOSS_46p", card => {
                card.PlayAvailabilityPredicate = (c, _) => BossHelpers.AllInteractable(c).Any();
                Untargeted(card, new CustomTask((game, controller, source, target, stack) =>
                    BossHelpers.Lowest(game, BossHelpers.AllInteractable(controller), m => m.Health)?.Destroy()));
            });

            // Totally Normal Jar. What's in the Jar? (2): Choose a minion. Summon a 1/1 copy of it.
            register(57369, "ULDA_BOSS_47h", DungeonRunCards.Plain);
            register(57276, "ULDA_BOSS_47p", card => Targeted(card, new CustomTask((game, controller, source, target, stack) => {
                if (target == null || controller.BoardZone.IsFull) return;
                new SummonTask(SummonSide.DEFAULT, target.Card).Process(game, controller, source, null, stack);
                var copy = controller.BoardZone.Interactable.LastOrDefault(m => m.Card == target.Card);
                if (copy != null) new AddEnchantmentTask("ULDA_BOSS_47e", EntityType.TARGET).Process(game, controller, source, copy, stack);
            }), PlayReq.REQ_MINION_TARGET, PlayReq.REQ_NUM_MINION_SLOTS));
            register(57531, "ULDA_BOSS_47e", card => Enchantment(card, Effects.SetAttackHealth(1)));

            // Craz. Demon Emissary (2): Summon a random Demon that costs (3) or less.
            register(57371, "ULDA_BOSS_49h", DungeonRunCards.Plain);
            register(57278, "ULDA_BOSS_49p", card => {
                card.PlayAvailabilityPredicate = (c, _) => !c.BoardZone.IsFull;
                Untargeted(card, new CustomTask((game, controller, source, target, stack) => {
                    var pool = Cards.RandomPool(game, PoolDestination.Other, source).All
                        .Where(c => c.Type == CardType.MINION && c.IsRace(Race.DEMON) && c.Cost <= 3).ToList();
                    if (pool.Count > 0) new SummonTask(SummonSide.DEFAULT, pool[DungeonRunCards.Pick(game, pool.Count)]).Process(game, controller, source, null, stack);
                }));
            });

            // Taskmaster Maru. E.V.I.L. Conscription (1): Add a random Lackey to your hand.
            register(57375, "ULDA_BOSS_53h", DungeonRunCards.Plain);
            register(57283, "ULDA_BOSS_53p", card => {
                card.PlayAvailabilityPredicate = (c, _) => !c.HandZone.IsFull;
                Untargeted(card, new CustomTask((game, controller, source, target, stack) =>
                    new AddCardTo(Lackeys[DungeonRunCards.Pick(game, Lackeys.Length)], EntityType.HAND).Process(game, controller, source, null, stack)));
            });

            // Janak. Cavalry of E.V.I.L. (1): Deal 1 damage to a minion and give it Charge.
            register(57376, "ULDA_BOSS_54h", DungeonRunCards.Plain);
            register(57284, "ULDA_BOSS_54p", card => Targeted(card, ComplexTask.Create(
                new DamageTask(1, EntityType.TARGET), new AddEnchantmentTask("ULDA_BOSS_54e", EntityType.TARGET)), PlayReq.REQ_MINION_TARGET));
            register(57541, "ULDA_BOSS_54e", card => Enchantment(card, Effects.Charge));

            // Water-Toting Murlocs. Fish Food (1): Restore 2 Health to all Murlocs.
            register(57377, "ULDA_BOSS_55h", DungeonRunCards.Plain);
            register(57286, "ULDA_BOSS_55p", card => Untargeted(card, ComplexTask.Create(
                new IncludeTask(EntityType.ALLMINIONS), new FilterStackTask(SelfCondition.IsRace(Race.MURLOC)),
                new HealTask(2, EntityType.STACK))));

            // Sand Puffer Frog. Sandy Surprise (passive): After you play a 1-Cost minion, give it Stealth.
            register(57378, "ULDA_BOSS_56h", DungeonRunCards.Plain);
            register(57287, "ULDA_BOSS_56p", card => {
                Actions.PassiveHeroPowerRules.Mark(card);
                card.Power = new Power { Trigger = new Trigger(TriggerType.AFTER_PLAY_MINION) {
                    TriggerSource = TriggerSource.FRIENDLY, Condition = SelfCondition.IsPlayedCost(1),
                    SingleTask = new AddEnchantmentTask("ULDA_BOSS_56e", EntityType.TARGET) } };
                DungeonRunCards.Plain(card);
            });
            register(57542, "ULDA_BOSS_56e", card => Enchantment(card, Effects.StealthEff));

            // Winged Guardian. Titan's Beast (2): Set a minion's Attack and Health to 3.
            register(57379, "ULDA_BOSS_57h", DungeonRunCards.Plain);
            register(57288, "ULDA_BOSS_57p", card => Targeted(card, new AddEnchantmentTask("ULDA_BOSS_57e", EntityType.TARGET), PlayReq.REQ_MINION_TARGET));
            register(57543, "ULDA_BOSS_57e", card => Enchantment(card, Effects.SetAttackHealth(3)));

            // Dire Bat. Food Chain (2): Deal 2 damage to a minion. If it dies, restore 5 Health to your hero.
            register(57381, "ULDA_BOSS_59h", DungeonRunCards.Plain);
            register(57290, "ULDA_BOSS_59p", card => Targeted(card, MonsterHuntBosses.KillThenHeal(2, 5), PlayReq.REQ_MINION_TARGET));

            // Zaraam. Forbidden Power (4): Deal @ damage to a random enemy (+1 whenever a friendly minion dies). The damage is
            // the power's TAG_SCRIPT_DATA_NUM_1, which the card starts at 1 (the @ in its text).
            register(57382, "ULDA_BOSS_60h", DungeonRunCards.Plain);
            register(57291, "ULDA_BOSS_60p", card => {
                Untargeted(card, new CustomTask((game, controller, source, target, stack) => {
                    int amount = Math.Max(1, source[GameTag.TAG_SCRIPT_DATA_NUM_1]);
                    var enemy = BossHelpers.RandomOf(game, controller.Opponent.BoardZone.Interactable.Cast<ICharacter>()
                        .Append(controller.Opponent.Hero).Where(c => !c.ToBeDestroyed));
                    // remix 8.95 (the user: it one-shots you out of nowhere; 8, 14, 29, 32 and 39 in one fight): what it grew is spent with
                    // the use, so it counts the deaths since the last one. The remix's text says so (bossFaces).
                    source[GameTag.TAG_SCRIPT_DATA_NUM_1] = 1;
                    if (enemy != null) new DamageTask(amount, EntityType.TARGET).Process(game, controller, source, enemy, stack);
                }));
                Actions.BossRules.MarkStandingTrigger(card);
                card.Power.Trigger = new Trigger(TriggerType.DEATH) {
                    TriggerSource = TriggerSource.MINIONS,
                    SingleTask = new CustomTask((game, controller, source, target, stack) =>
                        source[GameTag.TAG_SCRIPT_DATA_NUM_1] = Math.Max(1, source[GameTag.TAG_SCRIPT_DATA_NUM_1]) + 1)
                };
            });

            // Thrud. Ogre-Sized Thief (3): Put a copy of a random card from your opponent's deck into your hand (remix 9.2, the user:
            // in a run the deck is what the player built, so it copies and no longer steals).
            register(57386, "ULDA_BOSS_65h", DungeonRunCards.Plain);
            register(57295, "ULDA_BOSS_65p", card => {
                card.PlayAvailabilityPredicate = (c, _) => c.Opponent.DeckZone.Count > 0 && !c.HandZone.IsFull;
                Untargeted(card, new CustomTask((game, controller, source, target, stack) => {
                    var seen = BossHelpers.RandomOf(game, controller.Opponent.DeckZone);
                    if (seen != null && !controller.HandZone.IsFull) Actions.Generic.Copy(controller, source, seen, Zone.HAND);
                }));
            });

            // Weaponized Wasp. "Upgraded" Fauna (2): Deal 1 damage to an enemy minion for each Beast you control.
            register(57389, "ULDA_BOSS_68h", DungeonRunCards.Plain);
            register(57301, "ULDA_BOSS_68p", card => {
                card.PlayAvailabilityPredicate = (c, _) => c.BoardZone.AnyInteractable(m => m.Card.IsRace(Race.BEAST));
                Targeted(card, new CustomTask((game, controller, source, target, stack) => {
                    int beasts = controller.BoardZone.CountInteractable(m => m.Card.IsRace(Race.BEAST));
                    if (beasts > 0 && target != null) new DamageTask(beasts, EntityType.TARGET).Process(game, controller, source, target, stack);
                }), PlayReq.REQ_MINION_TARGET, PlayReq.REQ_ENEMY_TARGET);
            });

            // Rajh. Lord of the Sun (1): Gain Spell Damage +3 this turn (on the hero: a one-turn enchantment on the player
            // breaks the end-of-turn cleanup, which looks it up among the entities).
            register(57391, "ULDA_BOSS_70h", DungeonRunCards.Plain);
            register(57303, "ULDA_BOSS_70p", card => Untargeted(card, new AddEnchantmentTask("ULDA_BOSS_70e", EntityType.HERO)));
            register(57552, "ULDA_BOSS_70e", card => {
                card.Power = new Power { Enchant = new Enchant(new Effect(GameTag.SPELLPOWER, EffectOperator.ADD, 3)) { IsOneTurnEffect = true } };
                DungeonRunCards.Plain(card);
            });

            // Ammunae. Lord of Life (2): Restore a minion's Health to full.
            register(57392, "ULDA_BOSS_71h", DungeonRunCards.Plain);
            register(57304, "ULDA_BOSS_71p", card => Targeted(card, new HealFullTask(EntityType.TARGET), PlayReq.REQ_MINION_TARGET));

            // General Husam. Shockwave (passive): All your minions have Rush.
            register(57394, "ULDA_BOSS_73h", DungeonRunCards.Plain);
            register(57306, "ULDA_BOSS_73p", card => {
                Actions.PassiveHeroPowerRules.Mark(card);
                card.Power = new Power { Aura = new Aura(AuraType.BOARD, "ULDA_BOSS_73e") };
                DungeonRunCards.Plain(card);
            });
            register(57710, "ULDA_BOSS_73e", card => Enchantment(card, Effects.Rush));

            // High Prophet Barim. Burst of Light (3): Lifesteal. Deal 1 damage to all enemy minions.
            register(57395, "ULDA_BOSS_74h", DungeonRunCards.Plain);
            register(57307, "ULDA_BOSS_74p", card => {
                card.PlayAvailabilityPredicate = (c, _) => c.Opponent.BoardZone.AnyInteractable();
                Untargeted(card, new DamageTask(1, EntityType.OP_MINIONS, true));
            });

            // Tarkus. Noble Champion (4): Deal damage to a random enemy minion equal to its Attack.
            register(57397, "ULDA_BOSS_76h", DungeonRunCards.Plain);
            register(57309, "ULDA_BOSS_76p", card => {
                card.PlayAvailabilityPredicate = (c, _) => c.Opponent.BoardZone.AnyInteractable(m => m.AttackDamage > 0);
                Untargeted(card, new CustomTask((game, controller, source, target, stack) => {
                    var minion = BossHelpers.RandomOf(game, controller.Opponent.BoardZone.Interactable.Where(m => !m.ToBeDestroyed));
                    if (minion != null && minion.AttackDamage > 0)
                        new DamageTask(minion.AttackDamage, EntityType.TARGET).Process(game, controller, source, minion, stack);
                }));
            });

            // Octosari. Massive Tentacles (0): If there are 8 or more minions on the battlefield, destroy them all.
            register(57399, "ULDA_BOSS_78h", DungeonRunCards.Plain);
            register(57311, "ULDA_BOSS_78p", card => {
                card.PlayAvailabilityPredicate = (c, _) => BossHelpers.AllInteractable(c).Count() >= 8;
                Untargeted(card, new CustomTask((game, controller, source, target, stack) => {
                    if (BossHelpers.AllInteractable(controller).Count() < 8) return;
                    foreach (var m in BossHelpers.AllInteractable(controller).ToList()) m.Destroy();
                }));
            });

            // Second pass (remix.9): the bosses the first pass left out for want of a helper.

            // Dark Ritualist Zafarr. Mummy Ritual (3): Resurrect a friendly Reborn minion with 1 Health (a fresh copy, which
            // has Reborn again).
            register(57087, "ULDA_BOSS_02h", DungeonRunCards.Plain);
            register(57086, "ULDA_BOSS_02p", card => {
                card.PlayAvailabilityPredicate = (c, _) => !c.BoardZone.IsFull && FriendlyDead(c).Any(p => p.Card[GameTag.REBORN] == 1);
                Untargeted(card, new CustomTask((game, controller, source, target, stack) => {
                    var dead = BossHelpers.RandomOf(game, FriendlyDead(controller).Where(p => p.Card[GameTag.REBORN] == 1));
                    if (dead == null || controller.BoardZone.IsFull) return;
                    var minion = (Minion)Entity.FromCard(controller, Cards.FromId(dead.Card.Id));
                    Actions.Generic.SummonBlock(game, minion, -1, source);
                    Tasks.ComplexTask.AimAtRevived(game, minion);
                    if (minion.Zone == controller.BoardZone && minion.Health > 1) minion.Damage += minion.Health - 1;
                }));
            });

            // Vera Ridley. E.V.I.L. Promotion (passive): After you play a Lackey, give it +@/+@ (upgrades each time you play
            // a Lackey). @ is the power's TAG_SCRIPT_DATA_NUM_1, printed 1; it grows by 1 after each Lackey (the wiki does
            // not say by how much).
            register(57088, "ULDA_BOSS_03h", DungeonRunCards.Plain);
            register(57089, "ULDA_BOSS_03p", card => PassiveTrigger(card, TriggerType.AFTER_PLAY_MINION, TriggerSource.FRIENDLY,
                new CustomTask((game, controller, source, target, stack) => {
                    if (!(target is Minion lackey) || !Lackeys.Any(id => lackey.Card.IsSameCardAs(Cards.FromId(id))) || !(source is IPlayable power)) return;
                    int bonus = Math.Max(1, power[GameTag.TAG_SCRIPT_DATA_NUM_1]);
                    if (BossHelpers.Standing(lackey))
                        Actions.Generic.AddEnchantmentBlock(game, Cards.FromId("ULDA_BOSS_03e"), power, lackey, bonus, bonus);
                    power[GameTag.TAG_SCRIPT_DATA_NUM_1] = bonus + 1;
                })));
            register(57090, "ULDA_BOSS_03e", card => {
                card.Power = new Power { Enchant = new Enchant(Effects.AttackHealth_N(0)) { UseScriptTag = true } };
                DungeonRunCards.Plain(card);
            });

            // Mister Chu. "Confiscated" Goods (passive): After your hero attacks and kills a minion, equip a random weapon
            // (any class, as Blingtron 3000).
            register(57099, "ULDA_BOSS_06h", DungeonRunCards.Plain);
            register(57098, "ULDA_BOSS_06p", card => PassiveTrigger(card, TriggerType.AFTER_ATTACK, TriggerSource.HERO,
                new CustomTask((game, controller, source, target, stack) => {
                    if (!(game.CurrentEventData?.EventTarget is Minion victim) || !(victim.ToBeDestroyed || victim.Health <= 0)) return;
                    if (controller.Hero.ToBeDestroyed) return;
                    ComplexTask.Create(new RandomCardTask(CardType.WEAPON, CardClass.INVALID), new WeaponTask())
                        .Process(game, controller, source, null, new TaskStack());
                })));

            // Sinkhole. Sand Surge (1): Shuffle a Sand Trap (ULDA_030: Casts When Drawn. Remove the top 2 cards of your deck)
            // into your opponent's deck. Drawn, it removes two cards and its drawer draws another, as every Casts When Drawn
            // card here does (DALA_Warrior_HP2t, Boomsday's Bomb).
            register(57573, "ULDA_BOSS_08h", DungeonRunCards.Plain);
            register(57574, "ULDA_BOSS_08p", card => {
                card.PlayAvailabilityPredicate = (c, _) => !c.Opponent.DeckZone.IsFull;
                Untargeted(card, new CustomTask((game, controller, source, target, stack) =>
                    Actions.Generic.ShuffleIntoDeck(controller.Opponent, source, Entity.FromCard(controller.Opponent, Cards.FromId("ULDA_030")))));
            });
            register(57576, "ULDA_030", card => {
                var remove = new CustomTask((game, controller, source, target, stack) => {
                    for (int i = 0; i < 2 && controller.DeckZone.Count > 0; i++)
                    {
                        var top = controller.DeckZone.TopCard;
                        controller.DeckZone.Remove(top);
                        controller.GraveyardZone.Add(top);
                    }
                });
                card.Power = new Power { PowerTask = remove, TopdeckTask = ComplexTask.Create(remove, new DrawTask()) };
                DungeonRunCards.Plain(card);
            });

            // Glack the Scorpid. Venomous Stinger (2): Sting a minion. When it takes damage, destroy it.
            register(57093, "ULDA_BOSS_05h", DungeonRunCards.Plain);
            register(57094, "ULDA_BOSS_05p", card => Targeted(card, new AddEnchantmentTask("ULDA_BOSS_05e", EntityType.TARGET), PlayReq.REQ_MINION_TARGET));
            register(57095, "ULDA_BOSS_05e", card => {
                card.Power = new Power { Trigger = new Trigger(TriggerType.TAKE_DAMAGE) {
                    TriggerSource = TriggerSource.ENCHANTMENT_TARGET,
                    SingleTask = new CustomTask((game, controller, source, target, stack) => {
                        if (source is Enchantment e && e.Target is Minion m && !m.ToBeDestroyed) m.Destroy();
                    }) } };
                DungeonRunCards.Plain(card);
            });

            // Kham. Spectral Swordsman (passive): Your hero is Stealthed while you have a weapon equipped. Stealth is a base
            // tag (an aura cannot carry it), so the power sets it to "has a weapon" after every event that can change either:
            // a weapon equipped, any card played or cast, any attack (the hero's own breaks Stealth and may break the weapon),
            // and each turn's start and end.
            register(57324, "ULDA_BOSS_20h", DungeonRunCards.Plain);
            register(57238, "ULDA_BOSS_20p", card => {
                Actions.PassiveHeroPowerRules.Mark(card);
                var sync = new CustomTask((game, controller, source, target, stack) => {
                    var hero = controller.Hero;
                    var weapon = hero.Weapon;
                    bool armed = weapon != null && !weapon.ToBeDestroyed && weapon.Durability > 0;
                    if (hero.HasStealth != armed) hero.HasStealth = armed;
                });
                Trigger On(TriggerType type, TriggerSource from) => new Trigger(type) { TriggerSource = from, EitherTurn = true, FastExecution = true, SingleTask = sync };
                card.Power = new Power { Trigger = new MultiTrigger(
                    On(TriggerType.EQUIP_WEAPON, TriggerSource.FRIENDLY), On(TriggerType.AFTER_PLAY_CARD, TriggerSource.ALL),
                    On(TriggerType.AFTER_CAST, TriggerSource.ALL), On(TriggerType.AFTER_ATTACK, TriggerSource.ALL),
                    On(TriggerType.TURN_START, TriggerSource.ALL), On(TriggerType.TURN_END, TriggerSource.ALL)) };
                DungeonRunCards.Plain(card);
            });

            // Illidara Sunsdawn. Staking A Claim (passive): Whenever a Discover card is played (by either player), all minions
            // gain +1/+1.
            register(57325, "ULDA_BOSS_21h", DungeonRunCards.Plain);
            register(57239, "ULDA_BOSS_21p", card => {
                Actions.PassiveHeroPowerRules.Mark(card);
                card.Power = new Power { Trigger = new Trigger(TriggerType.PLAY_CARD) {
                    TriggerSource = TriggerSource.ALL, Condition = new SelfCondition(p => p.Card[GameTag.DISCOVER] == 1),
                    SingleTask = new AddEnchantmentTask("ULDA_BOSS_21e", EntityType.ALLMINIONS) } };
                DungeonRunCards.Plain(card);
            });
            register(57465, "ULDA_BOSS_21e", card => Enchantment(card, Effects.AttackHealth_N(1)));

            // Earthrager Ptah. Vengeful Construct (3): Choose a minion with 2 or less Health. Destroy it and its neighbors.
            register(57357, "ULDA_BOSS_35h", DungeonRunCards.Plain);
            register(57257, "ULDA_BOSS_35p", card => {
                Targeted(card, new CustomTask((game, controller, source, target, stack) => {
                    if (!(target is Minion minion)) return;
                    var doomed = BossHelpers.Neighbours(minion).Prepend(minion).ToList();
                    foreach (var m in doomed) m.Destroy();
                }), PlayReq.REQ_MINION_TARGET);
                card.SourceTargetingPredicate = (_, target) => target.Health <= 2;
            });

            // Kasa Softspeaker. Madness Incarnate (1): Gain +1 Attack this turn and attack 3 different random enemy minions
            // (fewer if there are fewer; it stops if the hero dies).
            register(57358, "ULDA_BOSS_36h", DungeonRunCards.Plain);
            register(57258, "ULDA_BOSS_36p", card => {
                card.PlayAvailabilityPredicate = (c, _) => c.Opponent.BoardZone.AnyInteractable(m => true);
                Untargeted(card, new CustomTask((game, controller, source, target, stack) => {
                    new AddEnchantmentTask("ULDA_BOSS_36e", EntityType.HERO).Process(game, controller, source, null, stack);
                    var attacked = new HashSet<int>();
                    for (int i = 0; i < 3; i++)
                    {
                        var hero = controller.Hero;
                        if (hero.ToBeDestroyed || hero.Health <= 0) break;
                        var victim = BossHelpers.RandomOf(game, controller.Opponent.BoardZone.Interactable
                            .Where(m => BossHelpers.Standing(m) && !attacked.Contains(m.Id)));
                        if (victim == null) break;
                        attacked.Add(victim.Id);
                        BossHelpers.ForcedAttack(hero, victim);
                    }
                }));
            });
            register(57514, "ULDA_BOSS_36e", card => {
                card.Power = new Power { Enchant = new Enchant(Effects.Attack_N(1)) { IsOneTurnEffect = true } };
                DungeonRunCards.Plain(card);
            });

            // Runaway Ruby. Out of Control (1): Deal 1 damage to the center-most minions: on each board, the middle minion
            // (the two middle ones when the count is even).
            register(57355, "ULDA_BOSS_33h", DungeonRunCards.Plain);
            register(57253, "ULDA_BOSS_33p", card => {
                card.PlayAvailabilityPredicate = (c, _) => BossHelpers.AllInteractable(c).Any();
                Untargeted(card, new CustomTask((game, controller, source, target, stack) => {
                    // remix 9.21 (the user: its animation played twice): every hit in one damage wave, one effect for both boards.
                    var hit = Centre(controller).Concat(Centre(controller.Opponent)).Cast<IPlayable>().ToList();
                    if (hit.Count > 0) new DamageTask(1, EntityType.STACK).Process(game, controller, source, target, new TaskStack { Playables = hit });
                }));
            });

            // Sandshaper Rhogi. Sand Shapin' (3): Shuffle a copy of an enemy minion into your deck; summon it when drawn. The
            // copy carries Sand Rush (ULDA_BOSS_42e); the hero power's own trigger summons a drawn card that has it.
            register(57364, "ULDA_BOSS_42h", DungeonRunCards.Plain);
            register(57271, "ULDA_BOSS_42p", card => {
                Targeted(card, new CustomTask((game, controller, source, target, stack) => {
                    if (!(target is Minion minion) || controller.DeckZone.IsFull) return;
                    var copy = Entity.FromCard(controller, Cards.FromId(minion.Card.Id));
                    Actions.Generic.ShuffleIntoDeck(controller, source, copy);
                    Actions.Generic.AddEnchantmentBlock(game, Cards.FromId("ULDA_BOSS_42e"), (IPlayable)source, copy);
                }), PlayReq.REQ_MINION_TARGET, PlayReq.REQ_ENEMY_TARGET);
                card.PlayAvailabilityPredicate = (c, _) => !c.DeckZone.IsFull;
                Actions.BossRules.MarkStandingTrigger(card);
                card.Power.Trigger = new Trigger(TriggerType.DRAW) {
                    TriggerSource = TriggerSource.FRIENDLY,
                    SingleTask = new CustomTask((game, controller, source, target, stack) => {
                        if (!(target is Minion drawn) || drawn.Zone != controller.HandZone || controller.BoardZone.IsFull
                            || drawn.AppliedEnchantments?.Any(e => e.Card.Id == "ULDA_BOSS_42e") != true) return;
                        controller.HandZone.Remove(drawn);
                        Actions.Generic.SummonBlock(game, drawn, -1, source);
                    }) };
            });
            register(57524, "ULDA_BOSS_42e", card => { card.Power = new Power(); DungeonRunCards.Plain(card); });

            // Kyriss. Chain Lightning (4): Deal 1 damage to a minion; while none has died, jump to a random neighbour of the
            // last one hit (same board) and deal 1 again. At most 20 hits, so a board of Divine Shields cannot loop.
            register(57383, "ULDA_BOSS_61h", DungeonRunCards.Plain);
            register(57292, "ULDA_BOSS_61p", card => Targeted(card, new CustomTask((game, controller, source, target, stack) => {
                var current = target as Minion;
                for (int i = 0; i < 20 && current != null; i++)
                {
                    new DamageTask(1, EntityType.TARGET, true).Process(game, controller, source, current, stack);
                    if (current.ToBeDestroyed || current.Health <= 0) break;
                    current = BossHelpers.RandomOf(game, BossHelpers.Neighbours(current).Where(BossHelpers.Standing));
                }
            }), PlayReq.REQ_MINION_TARGET));

            // Siamat. Masterful Djinn (2): Summon a 1/4 Servant of Siamat (ULDA_026) with Taunt, Rush, Windfury or Divine
            // Shield (at random).
            register(57387, "ULDA_BOSS_66h", DungeonRunCards.Plain);
            register(57296, "ULDA_BOSS_66p", card => {
                card.PlayAvailabilityPredicate = (c, _) => !c.BoardZone.IsFull;
                Untargeted(card, new CustomTask((game, controller, source, target, stack) => {
                    if (controller.BoardZone.IsFull) return;
                    var servant = (Minion)Entity.FromCard(controller, Cards.FromId("ULDA_026"));
                    var keywords = new[] { GameTag.TAUNT, GameTag.RUSH, GameTag.WINDFURY, GameTag.DIVINE_SHIELD };
                    servant[keywords[DungeonRunCards.Pick(game, keywords.Length)]] = 1;
                    Actions.Generic.SummonBlock(game, servant, -1, source);
                }));
            });

            // Isiset. Mistress of Magic (passive): Whenever a player casts their first spell of the turn, add a copy to their
            // hand (the wiki tags the power as turn-related).
            register(57390, "ULDA_BOSS_69h", DungeonRunCards.Plain);
            register(57302, "ULDA_BOSS_69p", card => PassiveTrigger(card, TriggerType.CAST_SPELL, TriggerSource.ALL,
                new CustomTask((game, controller, source, target, stack) => {
                    if (!(target is Spell spell)) return;
                    var caster = spell.Controller;
                    if (caster.CardsPlayedThisTurn.Count(c => c.Type == CardType.SPELL) != 1 || caster.HandZone.IsFull) return;
                    Actions.Generic.AddHandPhase(caster, Entity.FromCard(caster, Cards.FromId(spell.Card.Id)));
                })));

            // Armadillobot. Mech "Pilot" (1): Give a friendly Mech +2 Attack this turn and force it to attack a random enemy
            // minion.
            register(57400, "ULDA_BOSS_79h", DungeonRunCards.Plain);
            register(57312, "ULDA_BOSS_79p", card => {
                Targeted(card, new CustomTask((game, controller, source, target, stack) => {
                    if (!(target is Minion mech)) return;
                    new AddEnchantmentTask("ULDA_BOSS_79e", EntityType.TARGET).Process(game, controller, source, mech, stack);
                    var victim = BossHelpers.RandomOf(game, controller.Opponent.BoardZone.Interactable.Where(BossHelpers.Standing));
                    if (victim != null && BossHelpers.Standing(mech)) BossHelpers.ForcedAttack(mech, victim);
                }), PlayReq.REQ_MINION_TARGET, PlayReq.REQ_FRIENDLY_TARGET);
                card.SourceTargetingPredicate = (_, target) => target.Card.IsRace(Race.MECHANICAL);
                card.PlayAvailabilityPredicate = (c, _) => c.Opponent.BoardZone.AnyInteractable(m => true);
            });
            register(57571, "ULDA_BOSS_79e", card => {
                card.Power = new Power { Enchant = new Enchant(Effects.Attack_N(2)) { IsOneTurnEffect = true } };
                DungeonRunCards.Plain(card);
            });

            // Trap Room. Tricks and Traps (2): Play a random Secret from your hand or deck (one you do not have up already).
            register(57366, "ULDA_BOSS_44h", DungeonRunCards.Plain);
            register(57273, "ULDA_BOSS_44p", card => {
                card.PlayAvailabilityPredicate = (c, _) => !c.SecretZone.IsFull && Secrets(c).Any();
                Untargeted(card, new CustomTask((game, controller, source, target, stack) => {
                    if (controller.SecretZone.IsFull || !(BossHelpers.RandomOf(game, Secrets(controller)) is Spell secret)) return;
                    if (secret.Zone == controller.HandZone) controller.HandZone.Remove(secret);
                    else controller.DeckZone.Remove(secret);
                    secret.Power.Trigger?.Activate(secret);
                    controller.SecretZone.Add(secret);
                    if (controller == game.CurrentPlayer) secret.IsExhausted = true;
                }));
            });

            // Ilza Grimdrum. Arena Expert (0): Summon a minion from each player's deck. They fight (hers attacks).
            register(57370, "ULDA_BOSS_48h", DungeonRunCards.Plain);
            register(57277, "ULDA_BOSS_48p", card => {
                card.PlayAvailabilityPredicate = (c, _) => !c.BoardZone.IsFull && c.DeckZone.Any(p => p is Minion);
                Untargeted(card, new CustomTask((game, controller, source, target, stack) => {
                    var mine = FromDeckToBoard(game, controller, source);
                    var theirs = FromDeckToBoard(game, controller.Opponent, source);
                    if (mine != null && theirs != null && BossHelpers.Standing(mine) && BossHelpers.Standing(theirs))
                        BossHelpers.ForcedAttack(mine, theirs);
                }));
            });

            // Kasmut. Tol'vir Necromancy (passive): After a minion is Reborn (either side), restore its Health to full. The
            // Reborn copy is the only summon that arrives with HAS_BEEN_REBORN set.
            register(57373, "ULDA_BOSS_51h", DungeonRunCards.Plain);
            register(57280, "ULDA_BOSS_51p", card => PassiveTrigger(card, TriggerType.AFTER_SUMMON, TriggerSource.ALL_MINIONS,
                new CustomTask((game, controller, source, target, stack) => {
                    if (target is Minion m && m[GameTag.HAS_BEEN_REBORN] == 1 && m.Damage > 0 && !m.ToBeDestroyed)
                        new HealTask(m.Damage, EntityType.TARGET).Process(game, controller, source, m, stack);
                })));

            // Lich Baz'hial. Lich's Phylactery (0): Restore @ Health to your Hero; @ is the power's TAG_SCRIPT_DATA_NUM_1, which
            // the card starts at its printed value, and drops by 1 (not below 0) for every friendly minion that dies.
            register(57374, "ULDA_BOSS_52h", DungeonRunCards.Plain);
            register(57281, "ULDA_BOSS_52p1", card => {
                Untargeted(card, new CustomTask((game, controller, source, target, stack) => {
                    int amount = source[GameTag.TAG_SCRIPT_DATA_NUM_1];
                    if (amount > 0) new HealTask(amount, EntityType.HERO).Process(game, controller, source, null, stack);
                }));
                Actions.BossRules.MarkStandingTrigger(card);
                card.Power.Trigger = new Trigger(TriggerType.DEATH) {
                    TriggerSource = TriggerSource.MINIONS,
                    SingleTask = new CustomTask((game, controller, source, target, stack) =>
                        source[GameTag.TAG_SCRIPT_DATA_NUM_1] = Math.Max(0, source[GameTag.TAG_SCRIPT_DATA_NUM_1] - 1))
                };
            });

            // Vessina. Plaguebringer (passive): Your spells Overload (1) but cost (2) less. The discount is a hand aura; the
            // Overload is owed when a spell is cast (the engine reads Overload from the card, so an aura cannot add it).
            register(57384, "ULDA_BOSS_63h", DungeonRunCards.Plain);
            register(57293, "ULDA_BOSS_63p", card => {
                Actions.PassiveHeroPowerRules.Mark(card);
                card.Power = Plaguebringer();
                DungeonRunCards.Plain(card);
            });

            // Setesh. Lord of Destruction (0): Curse a random enemy minion: at the end of its owner's turn, 2 damage to its
            // owner's hero (the enchantment's text).
            register(57393, "ULDA_BOSS_72h", DungeonRunCards.Plain);
            register(57305, "ULDA_BOSS_72p", card => {
                card.PlayAvailabilityPredicate = (c, _) => c.Opponent.BoardZone.AnyInteractable(m => true);
                Untargeted(card, new CustomTask((game, controller, source, target, stack) => {
                    var minion = BossHelpers.RandomOf(game, controller.Opponent.BoardZone.Interactable.Where(BossHelpers.Standing));
                    if (minion != null) new AddEnchantmentTask("ULDA_BOSS_72e", EntityType.TARGET).Process(game, controller, source, minion, stack);
                }));
            });
            register(57568, "ULDA_BOSS_72e", card => {
                card.Power = new Power { Trigger = new Trigger(TriggerType.TURN_END) { EitherTurn = true,
                    SingleTask = new CustomTask((game, controller, source, target, stack) => {
                        if (source is Enchantment e && e.Target is Minion m && game.CurrentPlayer == m.Controller)
                            new DamageTask(2, EntityType.HERO).Process(game, m.Controller, e, null, stack);
                    }) } };
                DungeonRunCards.Plain(card);
            });

            // Avozu. Hunt the Weak (2): Deal @ damage to a minion and gain 1 bonus damage; if it dies, lose all bonus damage.
            // @ is the power's TAG_SCRIPT_DATA_NUM_1; the card's printed value is the base it falls back to.
            register(57396, "ULDA_BOSS_75h", DungeonRunCards.Plain);
            register(57308, "ULDA_BOSS_75p", card => Targeted(card, new CustomTask((game, controller, source, target, stack) => {
                if (!(target is Minion minion)) return;
                int printed = Math.Max(1, source.Card[GameTag.TAG_SCRIPT_DATA_NUM_1]);
                int amount = Math.Max(printed, source[GameTag.TAG_SCRIPT_DATA_NUM_1]);
                new DamageTask(amount, EntityType.TARGET, true).Process(game, controller, source, minion, stack);
                source[GameTag.TAG_SCRIPT_DATA_NUM_1] = minion.ToBeDestroyed || minion.Health <= 0 ? printed : amount + 1;
            }), PlayReq.REQ_MINION_TARGET));

            // Gorebite. Snapping Jaw (2): Double your hero's Attack this turn (+its current Attack, this turn only).
            register(57398, "ULDA_BOSS_77h", DungeonRunCards.Plain);
            register(57310, "ULDA_BOSS_77p", card => {
                card.PlayAvailabilityPredicate = (c, _) => c.Hero.AttackDamage > 0;
                Untargeted(card, new CustomTask((game, controller, source, target, stack) => {
                    int attack = controller.Hero.AttackDamage;
                    if (attack > 0) Actions.Generic.AddEnchantmentBlock(game, Cards.FromId("ULDA_BOSS_77e"), (IPlayable)source, controller.Hero, attack);
                }));
            });
            register(57570, "ULDA_BOSS_77e", card => {
                card.Power = new Power { Enchant = new Enchant(Effects.Attack_N(0)) { UseScriptTag = true, IsOneTurnEffect = true } };
                DungeonRunCards.Plain(card);
            });
        }

        // The middle minion of a board, or the two middle ones when the count is even.
        private static IEnumerable<Minion> Centre(Controller side)
        {
            var row = side.BoardZone.Interactable.Where(BossHelpers.Standing).ToList();
            if (row.Count == 0) return Enumerable.Empty<Minion>();
            return row.Count % 2 == 1 ? new[] { row[row.Count / 2] } : new[] { row[row.Count / 2 - 1], row[row.Count / 2] };
        }

        private static IEnumerable<IPlayable> FriendlyDead(Controller controller) =>
            controller.GraveyardZone.Where(p => p is Minion m && m.ToBeDestroyed);

        private static IEnumerable<IPlayable> Secrets(Controller controller) =>
            controller.HandZone.Concat(controller.DeckZone).Where(p => p is Spell && p.Card.IsSecret && !controller.SecretZone.HasSameCard(p.Card));

        // A random minion from this player's deck onto its board (null if the board is full or there is none).
        private static Minion FromDeckToBoard(Game game, Controller owner, IEntity source)
        {
            if (owner.BoardZone.IsFull || !(BossHelpers.RandomOf(game, owner.DeckZone.Where(p => p is Minion)) is Minion minion)) return null;
            owner.DeckZone.Remove(minion);
            Actions.Generic.SummonBlock(game, minion, -1, source);
            return minion;
        }

        // Minions that died this game, both sides (the graveyard also holds discarded minions, which never died).
        private static IEnumerable<IPlayable> DeadMinions(Controller controller) =>
            FriendlyDead(controller).Concat(FriendlyDead(controller.Opponent));

        private static ISimpleTask RandomToHand(Func<Card, bool> filter) => new CustomTask((game, controller, source, target, stack) => {
            var pool = Cards.RandomPool(game, PoolDestination.Hand, source).All.Where(filter).ToList();
            if (pool.Count > 0) new AddCardTo(pool[DungeonRunCards.Pick(game, pool.Count)], EntityType.HAND).Process(game, controller, source, null, stack);
        });

        private static void SummonWith(Card card, string minion, string enchantment)
        {
            card.PlayAvailabilityPredicate = (c, _) => !c.BoardZone.IsFull;
            Untargeted(card, ComplexTask.Create(
                new SummonTask(minion, SummonSide.DEFAULT, true), new AddEnchantmentTask(enchantment, EntityType.STACK)));
        }

        private static void Untargeted(Card card, ISimpleTask task) => BossHelpers.Untargeted(card, task);
        private static void Targeted(Card card, ISimpleTask task, params PlayReq[] requirements) => BossHelpers.Targeted(card, task, requirements);
        private static void PassiveTrigger(Card card, TriggerType type, TriggerSource source, ISimpleTask task) => BossHelpers.PassiveTrigger(card, type, source, task);
        private static void Enchantment(Card card, params IEffect[] effects) => BossHelpers.Enchantment(card, effects);
    }
}
