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
using static SabberStoneCore.CardSets.Client.Adventures.Classic.NaxxramasBosses;

namespace SabberStoneCore.CardSets.Client.Adventures.Classic
{
    // League of Explorers bosses (LOEA*), Normal mode, as run bosses (remix.9, batch 3;
    // https://hearthstone.wiki.gg/wiki/League_of_Explorers). Names, Health, costs and text come from the facts file; this
    // module adds the behaviour of each Hero Power and of the boss cards their run decks use. What is left out (the two
    // escapes) is in remix/bosses/kara-loe.md. Looming Presence (LOEA_01) is registered by
    // DungeonRunRounds4To5; The Steel Sentinel's damage cap lives in Actions.CombatRules.CapHeroDamage, next to Animated
    // Armor's.
    internal static class ExplorersBosses
    {
        internal const string Rod = "LOEA01_11", Statue = "LOEA06_02t", HungryNaga = "LOEA09_5";
        internal const string HateMinions = "LOEA05_02", HateSpells = "LOEA05_03", Platemail = "LOEA14_2";
        // Zinaar's Wishes: Power, Valor, Glory, More Wishes and Companionship (the Normal ones).
        internal static readonly string[] Wishes = { "LOEA02_03", "LOEA02_04", "LOEA02_05", "LOEA02_06", "LOEA02_10" };
        internal const string Staff = "LOEA16_2", Rummage = "LOEA16_16", SteelSentinel = "LOEA16_27";
        // Rafaam Unleashed: the player's artifacts (Rummage), and the boss minions his charged Staff summons (Normal).
        internal static readonly string[] Artifacts = { "LOEA16_6", "LOEA16_7", "LOEA16_8", "LOEA16_9", "LOEA16_10",
            "LOEA16_11", "LOEA16_12", "LOEA16_13", "LOEA16_14", "LOEA16_15" };
        internal static readonly string[] StaffMinions = { "LOEA16_18", "LOEA16_19", "LOEA16_21", "LOEA16_22", "LOEA16_23",
            "LOEA16_24", "LOEA16_25", "LOEA16_26", "LOEA16_27" };
        // On the Staff: how far it has charged (1-3 charging, 4 charged), and whether the opponent has Rummage yet.
        private const GameTag StaffCharge = GameTag.TAG_SCRIPT_DATA_NUM_1, StaffGaveRummage = GameTag.TAG_SCRIPT_DATA_NUM_2;
        private const int Charged = 4;

        internal static void Apply(Action<int, string, Action<Card>> register)
        {
            // Sun Raider Phaerix: starts with the Rod of the Sun (0/5) in play. Blessings of the Sun (passive): Whoever controls
            // the Rod of the Sun is Immune (the Rod's own aura). The Rod: Deathrattle: Surrender this to your opponent. Tol'vir
            // Hoplite (3, 5/2): Deathrattle: Deal 5 damage to both heroes.
            register(14018, "LOEA01_01", Plain);
            register(14019, "LOEA01_02", card => {
                Actions.PassiveHeroPowerRules.Mark(card);
                Plain(card);
            });
            register(25119, Rod, card => {
                card.Power = new Power {
                    Aura = new Aura(AuraType.HERO, Effects.Immune),
                    DeathrattleTask = new SummonOpTask(Rod)
                };
                Plain(card);
            });
            register(36023, "LOEA01_12", card => {
                card.Power = new Power { DeathrattleTask = ComplexTask.Create(
                    new DamageTask(5, EntityType.HERO), new DamageTask(5, EntityType.OP_HERO)) };
                Plain(card);
            });

            // Zinaar. Djinn's Intuition (0): Draw a card. Give your opponent a Wish (one of the five, at random). The Wishes (0):
            // Power: Discover a spell. Valor: Discover a (4)-Cost card. Glory: Discover a minion. More Wishes: Gain 2 Wishes.
            // Companionship: Discover a Companion (Huffer, Leokk or Misha).
            register(14193, "LOEA02_01", Plain);
            register(14203, "LOEA02_02", card => Untargeted(card, ComplexTask.Create(
                new DrawTask(),
                new CustomTask((game, controller, source, target, stack) => GiveWishes(game, controller.Opponent, 1)))));
            register(14282, "LOEA02_03", card => Untargeted(card, new DiscoverTask(CardType.SPELL)));
            register(14283, "LOEA02_04", card => Untargeted(card, new DiscoverTask(CardType.INVALID, CardClass.INVALID, (GameTag.COST, RelaSign.EQ, 4))));
            register(14284, "LOEA02_05", card => Untargeted(card, new DiscoverTask(CardType.MINION)));
            register(14285, "LOEA02_06", card => Untargeted(card, new CustomTask((game, controller, source, target, stack) => GiveWishes(game, controller, 2))));
            register(25073, "LOEA02_10", card => Untargeted(card, new CustomTask((game, controller, source, target, stack) =>
                Actions.Generic.CreateChoiceCards.Invoke(controller, source, null, ChoiceType.GENERAL, ChoiceAction.HAND,
                    new[] { "NEW1_034", "NEW1_033", "NEW1_032" }.Select(Cards.FromId).ToArray(), null))));

            // Chieftain Scarvash. Trogg Hate Minions! / Trogg Hate Spells! (passive): Enemy minions (or spells) cost (2) more;
            // swap to the other at the start of your turn.
            register(15352, "LOEA05_01", Plain);
            register(15353, HateMinions, card => Hate(card, SelfCondition.IsMinion, HateSpells));
            register(15354, HateSpells, card => Hate(card, SelfCondition.IsSpell, HateMinions));

            // Archaedas. Stonesculpting (1): Summon a 0/2 Statue for both players. Animate Earthen (2): Give your minions +1/+1
            // and Taunt.
            register(17099, "LOEA08_01", Plain);
            register(17145, "LOEA06_02", card => Summoner(card, ComplexTask.Create(new SummonTask(Statue), new SummonOpTask(Statue))));
            register(17146, Statue, Plain);
            register(17147, "LOEA06_03", card => Untargeted(card, new AddEnchantmentTask("LOEA06_03e", EntityType.MINIONS)));
            register(17148, "LOEA06_03e", card => Enchantment(card, Effects.AttackHealth_N(1).Append(Effects.TauntEff).ToArray()));

            // Lord Slitherspear (without Sir Finley's Cauldron). Getting Hungry (0): Summon a 1/1 Hungry Naga. Slithering Archer
            // (2, 2/2): Battlecry: Deal 1 damage. Slithering Guard: a 3/6 Taunt (facts tags).
            register(24383, "LOEA09_1", Plain);
            register(24427, "LOEA09_3", card => Summoner(card, new SummonTask(HungryNaga)));
            register(24429, HungryNaga, Plain);
            register(24430, "LOEA09_6", card => {
                card.SetPlayRequirements(new Dictionary<PlayReq, int> { { PlayReq.REQ_TARGET_IF_AVAILABLE, 0 } });
                card.Power = new Power { PowerTask = new DamageTask(1, EntityType.TARGET) };
                Plain(card);
            });
            register(24435, "LOEA09_8", Plain);

            // Giantfin. Mrglmrgl MRGL! (0): Draw cards until you have as many in hand as your opponent.
            register(10109, "LOEA10_1", Plain);
            register(10045, "LOEA10_2", card => {
                card.PlayAvailabilityPredicate = (c, _) => c.HandZone.Count < c.Opponent.HandZone.Count && !c.DeckZone.IsEmpty;
                Untargeted(card, new CustomTask((game, controller, source, target, stack) => {
                    // The Hero Power leaves the hand count fixed, so the loop ends when the hand catches up or the deck is out.
                    while (controller.HandZone.Count < controller.Opponent.HandZone.Count && !controller.HandZone.IsFull
                        && !controller.DeckZone.IsEmpty)
                        Actions.Generic.Draw(controller);
                }));
            });

            // Lady Naz'jar. Pearl of the Tides (passive): At the end of your turn, replace all minions with new ones that cost
            // (1) more.
            register(17192, "LOEA12_1", Plain);
            register(17193, "LOEA12_2", card => {
                Actions.PassiveHeroPowerRules.Mark(card);
                card.Power = new Power { Trigger = new Trigger(TriggerType.TURN_END) {
                    SingleTask = new TransformMinionTask(EntityType.ALLMINIONS, 1) } };
                Plain(card);
            });

            // Skelesaurus Hex. Ancient Power (0): Give each player a random card. It costs (0).
            register(19116, "LOEA13_1", Plain);
            register(19795, "LOEA13_2", card => Untargeted(card, ComplexTask.Create(
                new RandomCardTask(CardType.INVALID, CardClass.INVALID),
                new AddStackTo(EntityType.HAND),
                new AddAuraEffect(Effects.SetCost(0), EntityType.STACK),
                new RandomCardTask(CardType.INVALID, CardClass.INVALID, opposite: true),
                new AddStackTo(EntityType.OP_HAND),
                new AddAuraEffect(Effects.SetCost(0), EntityType.STACK))));

            // The Steel Sentinel. Platemail Armor (passive): Your hero can only take 1 damage at a time.
            register(19793, "LOEA14_1", Plain);
            register(19117, Platemail, card => {
                Actions.PassiveHeroPowerRules.Mark(card);
                Plain(card);
            });

            // Rafaam (Archaedas' wing, not the final fight). Unstable Portal (2): Add a random minion to your hand. It costs (3)
            // less (the engine's Unstable Portal).
            register(19291, "LOEA15_1", Plain);
            register(19292, "LOEA15_2", card => {
                card.PlayAvailabilityPredicate = (c, _) => !c.HandZone.IsFull;
                Untargeted(card, ComplexTask.Create(
                    new RandomCardTask(CardType.MINION, CardClass.INVALID),
                    new AddStackTo(EntityType.HAND),
                    new AddAuraEffect(Effects.ReduceCost(3), EntityType.STACK)));
            });

            // Rafaam Unleashed (the final fight). Staff of Origination (passive): Your hero is Immune while the staff charges.
            // It charges for three of his turns; at the start of the fourth it is charged: it summons one of the boss minions
            // below, at random, and Rafaam is not Immune until the start of his next turn, when the cycle begins again. At the
            // start of the first turn the opponent's Hero Power becomes Rummage (0): Discover an artifact you haven't had yet;
            // once you have had all ten, add a Boom Bot instead. His deck has Lantern of Power, Timepiece of Horror and Mirror
            // of Doom (LoeCardsGen).
            register(19612, "LOEA16_1", Plain);
            register(19613, Staff, card => {
                Actions.PassiveHeroPowerRules.Mark(card);
                card.Power = new Power {
                    Aura = new Aura(AuraType.HERO, Effects.Immune) {
                        Restless = true, Condition = new SelfCondition(p => p is Hero h && h.HeroPower?[StaffCharge] != Charged) },
                    Trigger = new Trigger(TriggerType.TURN_START) { EitherTurn = true, SingleTask = new CustomTask(StaffTurn) }
                };
                Plain(card);
            });
            register(35040, Rummage, card => Untargeted(card, new CustomTask((game, controller, source, target, stack) => {
                var had = new HashSet<string>(controller.HandZone.Concat(controller.GraveyardZone).Select(p => p.Card.Id));
                var left = Artifacts.Where(id => !had.Contains(id)).ToList();
                if (left.Count == 0)
                {
                    Actions.Generic.AddHandPhase.Invoke(controller, Entity.FromCard(controller, Cards.FromId("GVG_110t")));
                    return;
                }
                var offer = new List<Card>();
                while (offer.Count < 3 && left.Count > 0)
                {
                    int i = DungeonRunCards.Pick(game, left.Count);
                    offer.Add(Cards.FromId(left[i])); left.RemoveAt(i);
                }
                Actions.Generic.CreateChoiceCards.Invoke(controller, source, null, ChoiceType.GENERAL, ChoiceAction.HAND, offer.ToArray(), null);
            })));

            // The artifacts (0). Shard of Sulfuras: Deal 5 damage to ALL characters. Benediction Splinter: Restore 10 Health to
            // ALL characters. Putress' Vial: Destroy a random enemy minion. Lothar's Left Greave: Deal 3 damage to all enemies.
            // Hakkari Blood Goblet: Transform a minion into a 2/1 Pit Snake. Crown of Kael'thas: Deal 10 damage randomly split
            // among ALL characters. Medivh's Locket: Replace your hand with Unstable Portals. Eye of Orsis: Discover a minion and
            // gain 3 copies of it. Khadgar's Pipe: Put a random spell into each player's hand; yours costs (0). Ysera's Tear:
            // Gain 4 Mana Crystals this turn only.
            register(25396, "LOEA16_6", card => Untargeted(card, new DamageTask(5, EntityType.ALL, true)));
            register(25397, "LOEA16_7", card => Untargeted(card, new HealTask(10, EntityType.ALL)));
            register(25398, "LOEA16_8", card => Untargeted(card, ComplexTask.DestroyRandomTargets(1, EntityType.OP_MINIONS)));
            register(25399, "LOEA16_9", card => Untargeted(card, new DamageTask(3, EntityType.ENEMIES, true)));
            register(25400, "LOEA16_10", card => Targeted(card, new TransformTask("LOE_010", EntityType.TARGET), PlayReq.REQ_MINION_TARGET));
            register(25401, "LOEA16_11", card => Untargeted(card, new EnqueueTask(10, ComplexTask.DamageRandomTargets(1, EntityType.ALL, 1), true)));
            register(25402, "LOEA16_12", card => Untargeted(card, new ChangeEntityTask("GVG_003", EntityType.HAND)));
            register(25393, "LOEA16_13", card => Untargeted(card, new DiscoverTask(CardType.MINION, choiceAction: ChoiceAction.STACK,
                afterDiscoverTask: ComplexTask.Create(new CopyTask(EntityType.STACK, Zone.HAND, 2), new AddStackTo(EntityType.HAND)))));
            register(25394, "LOEA16_14", card => Untargeted(card, ComplexTask.Create(
                new RandomCardTask(CardType.SPELL, CardClass.INVALID),
                new AddStackTo(EntityType.HAND),
                new AddAuraEffect(Effects.SetCost(0), EntityType.STACK),
                new RandomCardTask(CardType.SPELL, CardClass.INVALID, opposite: true),
                new AddStackTo(EntityType.OP_HAND))));
            register(25395, "LOEA16_15", card => Untargeted(card, new TempManaTask(4)));

            // The boss minions (5, 5/5). Zinaar: At the end of your turn, gain a Wish. Sun Raider Phaerix: At the end of your
            // turn, add a Blessing of the Sun to your hand (1: give a minion Immune this turn). Chieftain Scarvash: Enemy cards
            // cost (1) more. Archaedas: At the end of your turn, turn a random enemy minion into a 0/2 Statue. Lord Slitherspear:
            // At the end of your turn, summon a 1/1 Hungry Naga for each enemy minion. Giantfin: At the end of your turn, draw
            // until you have as many cards as your opponent. Lady Naz'jar: At the end of your turn, replace all other minions
            // with new ones of the same Cost. Skelesaurus Hex: At the end of your turn, give each player a random card; it costs
            // (0). The Steel Sentinel: This minion can only take 1 damage at a time (Actions.CombatRules.CapMinionDamage).
            register(38678, "LOEA16_18", card => EndOfTurn(card, new CustomTask((game, controller, source, target, stack) => GiveWishes(game, controller, 1))));
            register(38685, "LOEA16_19", card => EndOfTurn(card, new CustomTask((game, controller, source, target, stack) =>
                Actions.Generic.AddHandPhase.Invoke(controller, Entity.FromCard(controller, Cards.FromId("LOEA16_20"))))));
            register(38684, "LOEA16_20", card => Targeted(card, new AddEnchantmentTask("LOEA16_20e", EntityType.TARGET), PlayReq.REQ_MINION_TARGET));
            register(38688, "LOEA16_20e", card => {
                card.Power = new Power { Enchant = new Enchant(Effects.Immune) { IsOneTurnEffect = true } };
                Plain(card);
            });
            register(38687, "LOEA16_21", card => {
                card.Power = new Power { Aura = new Aura(AuraType.OP_HAND, Effects.AddCost(1)) };
                Plain(card);
            });
            register(38686, "LOEA16_22", card => EndOfTurn(card, ComplexTask.Create(
                new IncludeTask(EntityType.OP_MINIONS),
                new RandomTask(1, EntityType.STACK),
                new TransformTask(Statue, EntityType.STACK))));
            register(38683, "LOEA16_23", card => EndOfTurn(card, new CustomTask((game, controller, source, target, stack) => {
                int enemies = controller.Opponent.BoardZone.CountInteractable();
                for (int i = 0; i < enemies && !controller.BoardZone.IsFull; i++)
                    Actions.Generic.SummonBlock(game, (Minion)Entity.FromCard(controller, Cards.FromId(HungryNaga)), -1, source);
            })));
            register(38680, "LOEA16_24", card => EndOfTurn(card, new CustomTask((game, controller, source, target, stack) => {
                while (controller.HandZone.Count < controller.Opponent.HandZone.Count && !controller.HandZone.IsFull
                    && !controller.DeckZone.IsEmpty)
                    Actions.Generic.Draw(controller);
            })));
            register(38679, "LOEA16_25", card => EndOfTurn(card, new TransformMinionTask(EntityType.ALLMINIONS_NOSOURCE, 0)));
            register(38682, "LOEA16_26", card => EndOfTurn(card, ComplexTask.Create(
                new RandomCardTask(CardType.INVALID, CardClass.INVALID),
                new AddStackTo(EntityType.HAND),
                new AddAuraEffect(Effects.SetCost(0), EntityType.STACK),
                new RandomCardTask(CardType.INVALID, CardClass.INVALID, opposite: true),
                new AddStackTo(EntityType.OP_HAND),
                new AddAuraEffect(Effects.SetCost(0), EntityType.STACK))));
            register(38681, SteelSentinel, Plain);
        }

        private static void EndOfTurn(Card card, ISimpleTask task)
        {
            card.Power = new Power { Trigger = new Trigger(TriggerType.TURN_END) { SingleTask = task } };
            Plain(card);
        }

        // The Staff at the start of each turn. First, once: the opponent's Hero Power becomes Rummage (its old aura or trigger
        // taken off, as SwapPassive does). Then, on Rafaam's turns only, one step of the charge: 1, 2, 3 charging, 4 charged.
        private static void StaffTurn(Game game, Controller controller, IEntity source, IPlayable target, TaskStack stack)
        {
            var staff = (IPlayable)source;
            if (staff[StaffGaveRummage] == 0)
            {
                staff[StaffGaveRummage] = 1;
                var foe = controller.Opponent;
                var old = foe.Hero.HeroPower;
                old.ActivatedTrigger?.Remove();
                old.OngoingEffect?.Remove();
                new ReplaceHeroPower(Cards.FromId(Rummage)).Process(game, foe, foe.Hero, null);
            }
            if (game.CurrentPlayer != controller) return;
            int charge = staff[StaffCharge] % Charged + 1;
            staff[StaffCharge] = charge;
            if (charge == Charged && !controller.BoardZone.IsFull)
            {
                var boss = Cards.FromId(StaffMinions[DungeonRunCards.Pick(game, StaffMinions.Length)]);
                Actions.Generic.SummonBlock(game, (Minion)Entity.FromCard(controller, boss), -1, staff);
            }
            game.AuraUpdate();
        }

        // Random Wishes into a player's hand (a full hand burns them, as any card).
        private static void GiveWishes(Game game, Controller to, int count)
        {
            for (int i = 0; i < count; i++)
            {
                var wish = Cards.FromId(Wishes[DungeonRunCards.Pick(game, Wishes.Length)]);
                Actions.Generic.AddHandPhase.Invoke(to, Entity.FromCard(to, wish));
            }
        }

        // A Trogg Hate power: the opponent's cards of one kind cost (2) more; at the start of your turn, the other power.
        private static void Hate(Card card, SelfCondition kind, string next)
        {
            Actions.PassiveHeroPowerRules.Mark(card);
            card.Power = new Power {
                Aura = new Aura(AuraType.OP_HAND, Effects.AddCost(2)) { Condition = kind },
                Trigger = new Trigger(TriggerType.TURN_START) { SingleTask = SwapPassive(next) }
            };
            Plain(card);
        }

        // ReplaceHeroPower moves no passive's aura or trigger (Game.ActivatePassivePower does that once, at the start of the
        // game): take the old power's off, then put the new one's on. A trigger added during TURN_START waits for the next.
        private static ISimpleTask SwapPassive(string next) => new CustomTask((game, controller, source, target, stack) => {
            var old = controller.Hero.HeroPower;
            old.ActivatedTrigger?.Remove();
            old.OngoingEffect?.Remove();
            new ReplaceHeroPower(Cards.FromId(next)).Process(game, controller, controller.Hero, null);
            var power = controller.Hero.HeroPower;
            power.Power?.Trigger?.Activate(power);
            power.Power?.Aura?.Activate(power);
            game.AuraUpdate();
        });

        // Platemail Armor: the hero of the side whose Hero Power it is.
        internal static bool HasPlatemail(Hero hero) =>
            hero?.HeroPower != null && hero.HeroPower.Card.IsSameCardAs(Cards.FromId(Platemail));
    }
}
