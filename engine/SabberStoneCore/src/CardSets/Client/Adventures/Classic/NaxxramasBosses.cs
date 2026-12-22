using System;
using System.Collections.Generic;
using SabberStoneCore.Auras;
using SabberStoneCore.Conditions;
using SabberStoneCore.Enchants;
using SabberStoneCore.Enums;
using SabberStoneCore.Model;
using SabberStoneCore.Model.Entities;
using SabberStoneCore.Tasks;
using SabberStoneCore.Tasks.SimpleTasks;
using SabberStoneCore.Triggers;

namespace SabberStoneCore.CardSets.Client.Adventures.Classic
{
    // Curse of Naxxramas bosses (NAX*), Normal mode, as run bosses (remix.9; https://hearthstone.wiki.gg/wiki/Curse_of_Naxxramas).
    // Names, Health, costs and text come from the facts file; this module adds the behaviour of each Hero Power and of the
    // boss cards their run decks use. The inventory and what is left out (Sapphiron, Kel'Thuzad's second phase, the
    // Understudy crystal) is in remix/bosses/naxx-brm.md.
    internal static class NaxxramasBosses
    {
        internal const string Nerubian = "NAX1_03", Skeleton = "NAX4_03", Slime = "NAX11_03", Spore = "NAX6_03t";

        internal static void Apply(Action<int, string, Action<Card>> register)
        {
            // Anub'Rekhan. Skitter (2): Summon a 3/1 Nerubian. Locust Swarm (7): 3 damage to all enemy minions, restore 3 Health
            // to your hero.
            register(1837, "NAX1_01", Plain);
            register(1831, "NAX1_04", card => Summoner(card, new SummonTask(Nerubian)));
            register(1830, Nerubian, Plain);
            register(1832, "NAX1_05", card => Untargeted(card, ComplexTask.Create(
                new DamageTask(3, EntityType.OP_MINIONS, true),
                new HealTask(3, EntityType.HERO))));

            // Grand Widow Faerlina. Rain of Fire (2): Fire a missile (1 damage to a random enemy) for each card in your
            // opponent's hand.
            register(1817, "NAX2_01", Plain);
            register(1840, "NAX2_03", card => {
                card.PlayAvailabilityPredicate = (c, _) => !c.Opponent.HandZone.IsEmpty;
                Untargeted(card, new CustomTask((game, controller, source, target, stack) => SplitHits.Inline(game, controller, source,
                    controller.Opponent.HandZone.Count, ComplexTask.DamageRandomTargets(1, EntityType.ENEMIES, 1), deathProcessing: false)));
            });

            // Maexxna. Web Wrap (3): Return a random enemy minion to your opponent's hand. Necrotic Poison (2): Destroy a minion.
            register(1818, "NAX3_01", Plain);
            register(1867, "NAX3_02", card => {
                card.SetPlayRequirements(new Dictionary<PlayReq, int> { { PlayReq.REQ_MINIMUM_ENEMY_MINIONS, 1 } });
                Untargeted(card, ComplexTask.Create(new RandomTask(1, EntityType.OP_MINIONS), new ReturnHandTask(EntityType.STACK)));
            });
            register(1868, "NAX3_03", card => Targeted(card, new DestroyTask(EntityType.TARGET), PlayReq.REQ_MINION_TARGET));

            // Noth the Plaguebringer. Raise Dead (passive): Whenever an enemy minion dies, raise a 1/1 Skeleton. Plague (6):
            // Destroy all non-Skeleton minions.
            register(1819, "NAX4_01", Plain);
            register(1849, "NAX4_04", card => {
                Actions.PassiveHeroPowerRules.Mark(card);
                card.Power = new Power {
                    Trigger = new Trigger(TriggerType.DEATH) { TriggerSource = TriggerSource.OP_MINIONS, SingleTask = new SummonTask(Skeleton) }
                };
                Plain(card);
            });
            register(1848, Skeleton, Plain);
            register(1850, "NAX4_05", card => Untargeted(card, ComplexTask.Create(
                new IncludeTask(EntityType.ALLMINIONS),
                new FilterStackTask(new SelfCondition(p => !p.Card.IsSameCardAs(Cards.FromId(Skeleton)))),
                new DestroyTask(EntityType.STACK))));

            // Heigan the Unclean. Eruption (1): Deal 2 damage to the left-most enemy minion. Mindpocalypse (2): Both players
            // draw 2 cards and gain a Mana Crystal.
            register(1820, "NAX5_01", Plain);
            register(1854, "NAX5_02", card => {
                card.PlayAvailabilityPredicate = (c, _) => c.Opponent.BoardZone.FirstInteractable != null;
                Untargeted(card, ComplexTask.Create(LeftMostEnemy(), new DamageTask(2, EntityType.STACK)));
            });
            register(1855, "NAX5_03", card => Untargeted(card, ComplexTask.Create(
                new EnqueueTask(2, new DrawTask()), new EnqueueTask(2, new DrawOpTask()),
                new ManaCrystalFullTask(1, both: true))));

            // Loatheb (75 Health in retail; the run sets its own). Necrotic Aura (2): Deal 3 damage to the enemy hero.
            // Deathbloom (4): 5 damage to a minion, summon a Spore. Sporeburst (1): 1 damage to all enemy minions, summon a
            // Spore. Spore (0/1): Deathrattle: Give all enemy minions +8 Attack.
            register(1821, "NAX6_01", Plain);
            register(1862, "NAX6_02", card => Untargeted(card, new DamageTask(3, EntityType.OP_HERO)));
            register(1864, "NAX6_03", card => Targeted(card, ComplexTask.Create(
                new DamageTask(5, EntityType.TARGET, true), new SummonTask(Spore)), PlayReq.REQ_MINION_TARGET));
            register(2089, "NAX6_04", card => Untargeted(card, ComplexTask.Create(
                new DamageTask(1, EntityType.OP_MINIONS, true), new SummonTask(Spore))));
            register(1865, Spore, card => {
                card.Power = new Power { DeathrattleTask = new AddEnchantmentTask("NAX6_03te", EntityType.OP_MINIONS) };
                Plain(card);
            });
            register(1866, "NAX6_03te", card => Enchantment(card, Effects.Attack_N(8)));

            // Instructor Razuvious (40 Health in retail). Unbalancing Strike (2): Deal 3 damage. Understudy: a 0/7 Taunt
            // (facts tags). The Mind Control Crystal fight is left out.
            register(1822, "NAX7_01", Plain);
            register(1870, "NAX7_03", card => Targeted(card, new DamageTask(3, EntityType.TARGET)));
            register(1869, "NAX7_02", Plain);

            // Gothik the Harvester. Harvest (2): Draw a card. Unrelenting Trainee, Warrior and Rider: Deathrattle: Summon their
            // Spectral twin for your opponent. A Spectral: At the start of your turn, deal 1 damage to your hero.
            register(1823, "NAX8_01", Plain);
            register(1872, "NAX8_02", card => Untargeted(card, new DrawTask()));
            Unrelenting(register, 1873, "NAX8_03", 1874, "NAX8_03t");
            Unrelenting(register, 1875, "NAX8_04", 1876, "NAX8_04t");
            Unrelenting(register, 1877, "NAX8_05", 1878, "NAX8_05t");

            // The Four Horsemen: Baron Rivendare (7 Health in retail). Unholy Shadow (5): Draw 2 cards. Lady Blaumeux, Thane
            // Korth'azz, Sir Zeliek: Your hero is Immune. Mark of the Horsemen (5): Give your minions and your weapon +1/+1.
            register(1824, "NAX9_01", Plain);
            register(1883, "NAX9_06", card => Untargeted(card, new EnqueueTask(2, new DrawTask())));
            foreach (var (dbf, id) in new[] { (1879, "NAX9_02"), (1880, "NAX9_03"), (1881, "NAX9_04") })
                register(dbf, id, card => {
                    card.Power = new Power { Aura = new Aura(AuraType.HERO, Effects.Immune) };
                    Plain(card);
                });
            register(1884, "NAX9_07", card => Untargeted(card, ComplexTask.Create(
                new AddEnchantmentTask("NAX9_07e", EntityType.MINIONS),
                new AddEnchantmentTask("NAX9_07e", EntityType.WEAPON))));
            register(1924, "NAX9_07e", card => Enchantment(card, Effects.AttackHealth_N(1)));

            // Patchwerk. Hateful Strike (4): Destroy a minion. Hook (3, 5/8 weapon): Deathrattle: Put this weapon into your hand.
            register(1825, "NAX10_01", Plain);
            register(1886, "NAX10_03", card => Targeted(card, new DestroyTask(EntityType.TARGET), PlayReq.REQ_MINION_TARGET));
            register(1885, "NAX10_02", card => {
                card.Power = new Power { DeathrattleTask = new AddCardTo("NAX10_02", EntityType.HAND) };
                Plain(card);
            });

            // Grobbulus. Poison Cloud (2): Deal 1 damage to all minions. If any die, summon a slime (one 1/2 Fallout Slime, as
            // written). Mutating Injection (3): Give a minion +4/+4 and Taunt.
            register(1826, "NAX11_01", Plain);
            register(1888, "NAX11_02", card => Untargeted(card, new CustomTask((game, controller, source, target, stack) => {
                new DamageTask(1, EntityType.ALLMINIONS).Process(game, controller, source, null, stack);
                bool died = controller.BoardZone.AnyInteractable(m => m.ToBeDestroyed)
                    || controller.Opponent.BoardZone.AnyInteractable(m => m.ToBeDestroyed);
                if (died) new SummonTask(Slime).Process(game, controller, source, null, stack);
            })));
            register(1889, Slime, Plain);
            register(1925, "NAX11_04", card => Targeted(card, new AddEnchantmentTask("NAX11_04e", EntityType.TARGET), PlayReq.REQ_MINION_TARGET));
            register(1926, "NAX11_04e", card => Enchantment(card, Effects.Attack_N(4), Effects.Health_N(4), Effects.TauntEff));

            // Gluth. Decimate (2): Change the Health of all minions to 1. Jaws (1/5 weapon): Whenever a minion with Deathrattle
            // dies, gain +2 Attack. Enrage (3): Give your hero +6 Attack this turn.
            register(1827, "NAX12_01", Plain);
            register(1891, "NAX12_02", card => {
                card.PlayAvailabilityPredicate = (c, _) => c.BoardZone.AnyInteractable() || c.Opponent.BoardZone.AnyInteractable();
                Untargeted(card, new AddEnchantmentTask("NAX12_02e", EntityType.ALLMINIONS));
            });
            register(1894, "NAX12_02e", card => Enchantment(card, Effects.SetMaxHealth(1)));
            register(1892, "NAX12_03", card => {
                card.Power = new Power {
                    Trigger = new Trigger(TriggerType.DEATH) {
                        TriggerSource = TriggerSource.ALL_MINIONS, Condition = SelfCondition.IsDeathrattleMinion,
                        SingleTask = new AddEnchantmentTask("NAX12_03e", EntityType.SOURCE)
                    }
                };
                Plain(card);
            });
            register(1895, "NAX12_03e", card => Enchantment(card, Effects.Attack_N(2)));
            register(1893, "NAX12_04", card => Untargeted(card, new AddEnchantmentTask("NAX12_04e", EntityType.HERO)));
            register(1896, "NAX12_04e", card => {
                card.Power = new Power { Enchant = new Enchant(Effects.Attack_N(6)) { IsOneTurnEffect = true } };
                Plain(card);
            });

            // Thaddius. Polarity Shift (0): Swap the Attack and Health of all minions. Supercharge (2): Give your minions +2
            // Health.
            register(1828, "NAX13_01", Plain);
            register(1897, "NAX13_02", card => {
                card.PlayAvailabilityPredicate = (c, _) => c.BoardZone.AnyInteractable() || c.Opponent.BoardZone.AnyInteractable();
                Untargeted(card, new SwapAttackHealthTask(EntityType.ALLMINIONS, "NAX13_02e"));
            });
            // The swap itself is SwapAttackHealthTask's; the enchantment only records it for the history.
            register(1898, "NAX13_02e", card => {
                card.Power = new Power();
                Plain(card);
            });
            register(1976, "NAX13_03", card => Untargeted(card, new AddEnchantmentTask("NAX13_03e", EntityType.MINIONS)));
            register(1977, "NAX13_03e", card => Enchantment(card, Effects.Health_N(2)));

            // Kel'Thuzad, first phase only. Frost Blast (0): Deal 2 damage to the enemy hero and Freeze it. Guardian of Icecrown:
            // a 3/5 Taunt (facts tags).
            register(1900, "NAX15_01", Plain);
            register(1901, "NAX15_02", card => Untargeted(card, ComplexTask.Create(
                new DamageTask(2, EntityType.OP_HERO), ComplexTask.Freeze(EntityType.OP_HERO))));
            register(1903, "NAX15_03t", Plain);
        }

        // An Unrelenting minion: Deathrattle: Summon its Spectral twin for your opponent. The twin hurts its own hero.
        private static void Unrelenting(Action<int, string, Action<Card>> register, int dbf, string id, int twinDbf, string twin)
        {
            register(dbf, id, card => {
                card.Power = new Power { DeathrattleTask = new SummonOpTask(twin) };
                Plain(card);
            });
            register(twinDbf, twin, card => {
                card.Power = new Power { Trigger = new Trigger(TriggerType.TURN_START) {
                    TriggerSource = TriggerSource.FRIENDLY, SingleTask = new DamageTask(1, EntityType.HERO) } };
                Plain(card);
            });
        }

        // The left-most enemy minion that effects can see, onto the stack.
        private static ISimpleTask LeftMostEnemy() => new CustomTask((game, controller, source, target, stack) => {
            Minion first = controller.Opponent.BoardZone.FirstInteractable;
            stack.Playables = first == null ? new List<IPlayable>() : new List<IPlayable> { first };
        });

        internal static void Plain(Card card) => DungeonRunCards.Plain(card);

        internal static void Untargeted(Card card, ISimpleTask task)
        {
            card.Power = new Power { PowerTask = task };
            Plain(card);
        }

        internal static void Summoner(Card card, ISimpleTask task)
        {
            card.SetPlayRequirements(new Dictionary<PlayReq, int> { { PlayReq.REQ_NUM_MINION_SLOTS, 1 } });
            Untargeted(card, task);
        }

        internal static void Targeted(Card card, ISimpleTask task, params PlayReq[] requirements)
        {
            var reqs = new Dictionary<PlayReq, int> { { PlayReq.REQ_TARGET_TO_PLAY, 0 } };
            foreach (var req in requirements) reqs[req] = 0;
            card.SetPlayRequirements(reqs);
            Untargeted(card, task);
        }

        internal static void Enchantment(Card card, params IEffect[] effects)
        {
            card.Power = new Power { Enchant = new Enchant(effects) };
            Plain(card);
        }
    }
}
