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
    // Blackrock Mountain bosses (BRMA*), Normal mode, as run bosses (remix.9; https://hearthstone.wiki.gg/wiki/Blackrock_Mountain).
    // Names, Health, costs and text come from the facts file; this module adds the behaviour of each Hero Power and of the
    // boss cards their run decks use. The inventory and what is left out (Thaurissan and Moira, the Majordomo-Ragnaros and
    // Victor Nefarius phase changes, Onyxia) is in remix/bosses/naxx-brm.md.
    internal static class BlackrockBosses
    {
        internal const string Egg = "BRMA10_4", Firesworn = "BRMA04_3";

        private static readonly string[] Afflictions = { "BRMA12_3", "BRMA12_4", "BRMA12_5", "BRMA12_6", "BRMA12_7" };
        private const string AfflictionBlue = "BRMA12_5", AfflictionBronze = "BRMA12_7";

        private static readonly string[] Trons = { "BRMA14_3", "BRMA14_5", "BRMA14_7", "BRMA14_9" };

        internal static void Apply(Action<int, string, Action<Card>> register)
        {
            // Coren Direbrew. Pile On! (0): Put a minion from each deck into the battlefield (he first, then the opponent, as
            // a Recruit). Get 'em! (3): Summon four 1/1 Dwarves with Taunt.
            register(2313, "BRMA01_1", Plain);
            register(2314, "BRMA01_2", card => {
                card.PlayAvailabilityPredicate = (c, _) => c.DeckZone.Any(p => p is Minion) && !c.BoardZone.IsFull;
                Untargeted(card, new CustomTask((game, controller, source, target, stack) => {
                    new RecruitTask(1).Process(game, controller, source, null, stack);
                    new RecruitTask(1).Process(game, controller.Opponent, source, null, stack);
                }));
            });
            register(2413, "BRMA01_4", card => Summoner(card, new SummonTask("BRMA01_4t", 4)));
            register(2414, "BRMA01_4t", Plain);

            // High Justice Grimstone. Jeering Crowd (1): Summon a 1/1 Spectator with Taunt.
            register(2316, "BRMA02_1", Plain);
            register(2317, "BRMA02_2", card => Summoner(card, new SummonTask("BRMA02_2t")));
            register(2424, "BRMA02_2t", Plain);

            // Garr. Magma Pulse (1): Deal 1 damage to all minions. Firesworn (0/5): Deathrattle: Deal 1 damage to the enemy hero
            // for each Firesworn that died this turn (itself included). Rock Out (3): Summon 3 Firesworn. Overload: (2).
            register(2324, "BRMA04_1", Plain);
            register(2325, "BRMA04_2", card => Untargeted(card, new DamageTask(1, EntityType.ALLMINIONS)));
            register(2326, Firesworn, card => {
                card.Power = new Power { DeathrattleTask = new CustomTask((game, controller, source, target, stack) => {
                    int dead = DiedThisTurn(controller, Firesworn);
                    if (dead > 0) new DamageTask(dead, EntityType.OP_HERO).Process(game, controller, source, null, stack);
                }) };
                Plain(card);
            });
            register(2343, "BRMA04_4", card => Summoner(card, new SummonTask(Firesworn, 3)));

            // Baron Geddon. Ignite Mana (0): Deal 5 damage to the enemy hero if they have any unspent Mana (what they left at the
            // end of their turn). Living Bomb (4): Choose an enemy minion. If it lives until your next turn, deal 5 damage to
            // all enemies.
            register(2328, "BRMA05_1", Plain);
            register(2329, "BRMA05_2", card => {
                card.PlayAvailabilityPredicate = (c, _) => c.Opponent.RemainingMana > 0;
                Untargeted(card, new CustomTask((game, controller, source, target, stack) => {
                    if (controller.Opponent.RemainingMana > 0) new DamageTask(5, EntityType.OP_HERO).Process(game, controller, source, null, stack);
                }));
            });
            register(2330, "BRMA05_3", card => Targeted(card, new AddEnchantmentTask("BRMA05_3e", EntityType.TARGET),
                PlayReq.REQ_MINION_TARGET, PlayReq.REQ_ENEMY_TARGET));
            // The enchantment belongs to Geddon: its turn-start trigger fires at the start of his next turn.
            register(2331, "BRMA05_3e", card => {
                card.Power = new Power { Trigger = new Trigger(TriggerType.TURN_START) {
                    RemoveAfterTriggered = true, SingleTask = new DamageTask(5, EntityType.ENEMIES) } };
                Plain(card);
            });

            // Majordomo Executus, first phase only. The Majordomo (2): Summon a 1/3 Flamewaker Acolyte.
            register(2334, "BRMA06_1", Plain);
            register(2335, "BRMA06_2", card => Summoner(card, new SummonTask("BRMA06_4")));
            register(2477, "BRMA06_4", Plain);
            // Ragnaros the Firelord (his second phase, as a boss of his own): DIE, INSECT! (BRM_027p, the engine's).
            register(2336, "BRMA06_3", Plain);

            // Highlord Omokk. ME SMASH (1): Destroy a random damaged enemy minion. TIME FOR SMASH (4): Deal 5 damage to a random
            // enemy. Gain 5 Armor.
            register(2337, "BRMA07_1", Plain);
            register(2338, "BRMA07_2", card => {
                card.PlayAvailabilityPredicate = (c, _) => c.Opponent.BoardZone.AnyInteractable(m => m.Damage > 0);
                Untargeted(card, ComplexTask.Create(
                    new IncludeTask(EntityType.OP_MINIONS),
                    new FilterStackTask(SelfCondition.IsDamaged),
                    new RandomTask(1, EntityType.STACK),
                    new DestroyTask(EntityType.STACK)));
            });
            register(2339, "BRMA07_3", card => Untargeted(card, ComplexTask.Create(
                ComplexTask.DamageRandomTargets(1, EntityType.ENEMIES, 5, true), new ArmorTask(5))));

            // General Drakkisath. Intense Gaze (passive): All cards cost (1). Players are capped at 1 Mana Crystal (from the
            // start of each turn). Drakkisath's Command (1): Destroy a minion. Gain 10 Armor.
            register(2340, "BRMA08_1", Plain);
            register(2341, "BRMA08_2", card => {
                Actions.PassiveHeroPowerRules.Mark(card);
                card.Power = new Power {
                    Aura = new Aura(AuraType.HANDS, Effects.SetCost(1)),
                    Trigger = new Trigger(TriggerType.TURN_START) {
                        EitherTurn = true,
                        SingleTask = new CustomTask((game, controller, source, target, stack) => {
                            CapMana(controller, 1);
                            CapMana(controller.Opponent, 1);
                        })
                    }
                };
                Plain(card);
            });
            register(2342, "BRMA08_3", card => Targeted(card, ComplexTask.Create(
                new DestroyTask(EntityType.TARGET), new ArmorTask(10)), PlayReq.REQ_MINION_TARGET));

            // Rend Blackhand. Each power summons and gives the next: Open the Gates (2, three 1/1 Whelps), Old Horde (2, two 1/1
            // Taunt Orcs), Blackwing (1, a 3/1 Dragonkin), Dismount (4, Gyth, an 8/4), then Open the Gates again. The True
            // Warchief (1): Destroy a Legendary minion.
            register(2344, "BRMA09_1", Plain);
            Chain(register, 2345, "BRMA09_2", new SummonTask("BRMA09_2t", 3), "BRMA09_3");
            Chain(register, 2347, "BRMA09_3", new SummonTask("BRMA09_3t", 2), "BRMA09_4");
            Chain(register, 2349, "BRMA09_4", new SummonTask("BRMA09_4t"), "BRMA09_5");
            Chain(register, 2351, "BRMA09_5", new SummonTask("BRMA09_5t"), "BRMA09_2");
            register(2346, "BRMA09_2t", Plain);
            register(2348, "BRMA09_3t", Plain);
            register(2350, "BRMA09_4t", Plain);
            register(2352, "BRMA09_5t", Plain);
            register(2353, "BRMA09_6", card => Targeted(card, new DestroyTask(EntityType.TARGET), PlayReq.REQ_MINION_TARGET,
                PlayReq.REQ_LEGENDARY_TARGET));

            // Razorgore the Untamed. The Rookery (1): Give all Corrupted Eggs +1 Health, then summon one. A Corrupted Egg (0/1)
            // with 4 or more Health hatches into a 7/3 Chromatic Drake (checked when the Rookery resolves). Razorgore's Claws
            // (1/5 weapon): Whenever a Corrupted Egg dies, gain +1 Attack.
            register(2354, "BRMA10_1", Plain);
            register(2356, "BRMA10_3", card => Untargeted(card, ComplexTask.Create(
                new IncludeTask(EntityType.MINIONS),
                new FilterStackTask(new SelfCondition(p => Is(p.Card, Egg))),
                new AddEnchantmentTask("BRMA10_3e", EntityType.STACK),
                new SummonTask(Egg),
                Hatch())));
            register(2604, "BRMA10_3e", card => Enchantment(card, Effects.Health_N(1)));
            register(2418, Egg, Plain);
            register(2607, "BRMA10_5", Plain);
            register(2420, "BRMA10_6", card => {
                card.Power = new Power { Trigger = new Trigger(TriggerType.DEATH) {
                    TriggerSource = TriggerSource.FRIENDLY, Condition = new SelfCondition(p => Is(p.Card, Egg)),
                    SingleTask = new AddEnchantmentTask("BRMA10_6e", EntityType.SOURCE) } };
                Plain(card);
            });
            register(2538, "BRMA10_6e", card => Enchantment(card, Effects.Attack_N(1)));

            // Vaelastrasz the Corrupt. Essence of the Red (0): Each player draws 2 cards. Burning Adrenaline (0): Deal 2 damage
            // to the enemy hero.
            register(2357, "BRMA11_1", Plain);
            register(2358, "BRMA11_2", card => Untargeted(card, ComplexTask.Create(
                new EnqueueTask(2, new DrawTask()), new EnqueueTask(2, new DrawOpTask()))));
            register(2359, "BRMA11_3", card => Untargeted(card, new DamageTask(2, EntityType.OP_HERO, true)));

            // Chromaggus. Brood Affliction (passive): At the end of your turn, add a random Brood Affliction (one of five) to
            // your opponent's hand. Each costs (1) and does nothing when played; while held:
            //   Red: take 1 damage at the start of your turn; Green: restore 2 Health to Chromaggus at the start of your turn;
            //   Blue: Chromaggus' spells cost (1) less; Black: whenever Chromaggus draws a card, he gets another copy of it;
            //   Bronze: Chromaggus' minions cost (1) less.
            // Blue and Bronze are a cost aura on Chromaggus' hand while the opponent holds at least one (two do not stack).
            register(2360, "BRMA12_1", Plain);
            register(2361, "BRMA12_2", card => {
                Actions.PassiveHeroPowerRules.Mark(card);
                card.Power = new Power {
                    Trigger = new Trigger(TriggerType.TURN_END) { SingleTask = new CustomTask((game, controller, source, target, stack) => {
                        var opponent = controller.Opponent;
                        if (opponent.HandZone.IsFull) return;
                        var affliction = Entity.FromCard(opponent, Cards.FromId(Afflictions[DungeonRunCards.Pick(game, Afflictions.Length)]));
                        affliction[GameTag.DISPLAYED_CREATOR] = source.Id;
                        Actions.Generic.AddHandPhase.Invoke(opponent, affliction);
                    }) },
                    Aura = new Aura(AuraType.HAND, Effects.ReduceCost(1)) {
                        Restless = true,
                        Condition = new SelfCondition(p =>
                            p is Spell && Holds(p.Controller.Opponent, AfflictionBlue) || p is Minion && Holds(p.Controller.Opponent, AfflictionBronze))
                    }
                };
                Plain(card);
            });
            register(2362, "BRMA12_3", card => Affliction(card, new Trigger(TriggerType.TURN_START) {
                TriggerActivation = TriggerActivation.HAND, SingleTask = new DamageTask(1, EntityType.HERO) }));
            register(2363, "BRMA12_4", card => Affliction(card, new Trigger(TriggerType.TURN_START) {
                TriggerActivation = TriggerActivation.HAND, SingleTask = new HealTask(2, EntityType.OP_HERO) }));
            register(2364, AfflictionBlue, card => Affliction(card, null));
            register(2365, "BRMA12_6", card => Affliction(card, new Trigger(TriggerType.DRAW) {
                TriggerActivation = TriggerActivation.HAND, TriggerSource = TriggerSource.ENEMY,
                SingleTask = new CustomTask((game, controller, source, target, stack) => {
                    if (target == null || target.Controller.HandZone.IsFull) return;
                    var copy = Entity.FromCard(target.Controller, target.Card);
                    copy[GameTag.DISPLAYED_CREATOR] = source.Id;
                    Actions.Generic.AddHandPhase.Invoke(target.Controller, copy);
                }) }));
            register(2366, AfflictionBronze, card => Affliction(card, null));

            // Lord Victor Nefarius, as his second phase: Nefarian (BRMA13_3). Wild Magic (1): Put a random spell from your
            // opponent's class into your hand.
            register(2380, "BRMA13_3", Plain);
            register(2381, "BRMA13_4", card => {
                card.PlayAvailabilityPredicate = (c, _) => !c.HandZone.IsFull;
                Untargeted(card, ComplexTask.Create(new RandomCardTask(EntityType.OP_HERO), new AddStackTo(EntityType.HAND)));
            });

            // Omnotron Defense System. Activate Arcanotron (2) -> Toxitron (4) -> Electron (6) -> Magmatron (8), each power
            // summoning its Tron and giving the next; then Activate! (4): Activate a random Tron.
            //   Arcanotron (2/2): Both players have Spell Damage +2. Toxitron (3/3): At the start of your turn, deal 1 damage to
            //   all other minions. Electron (5/5): All spells cost (3) less. Magmatron (7/7): Whenever a player plays a card,
            //   Magmatron deals 2 damage to them.
            register(2385, "BRMA14_1", Plain);
            Chain(register, 2388, "BRMA14_2", new SummonTask(Trons[0]), "BRMA14_4");
            Chain(register, 2390, "BRMA14_4", new SummonTask(Trons[1]), "BRMA14_6");
            Chain(register, 2392, "BRMA14_6", new SummonTask(Trons[2]), "BRMA14_8");
            Chain(register, 2394, "BRMA14_8", new SummonTask(Trons[3]), "BRMA14_10");
            register(2386, "BRMA14_10", card => Summoner(card, new CustomTask((game, controller, source, target, stack) =>
                new SummonTask(Trons[DungeonRunCards.Pick(game, Trons.Length)]).Process(game, controller, source, null, stack))));
            register(2389, "BRMA14_3", card => {
                card.Power = new Power { Aura = new Aura(AuraType.OPPONENT, new Effect(GameTag.SPELLPOWER, EffectOperator.ADD, 2)) };
                Plain(card);
            });
            register(2391, "BRMA14_5", card => {
                card.Power = new Power { Trigger = new Trigger(TriggerType.TURN_START) {
                    SingleTask = new DamageTask(1, EntityType.ALLMINIONS_NOSOURCE) } };
                Plain(card);
            });
            register(2393, "BRMA14_7", card => {
                card.Power = new Power { Aura = new Aura(AuraType.HANDS, Effects.ReduceCost(3)) { Condition = SelfCondition.IsSpell } };
                Plain(card);
            });
            register(2395, "BRMA14_9", card => {
                card.Power = new Power { Trigger = new Trigger(TriggerType.PLAY_CARD) {
                    TriggerSource = TriggerSource.ALL,
                    SingleTask = new CustomTask((game, controller, source, target, stack) => {
                        if (target != null) new DamageTask(2, EntityType.HERO).Process(game, target.Controller, source, null, stack);
                    }) } };
                Plain(card);
            });
            register(2422, "BRMA14_12", Plain);
            register(2387, "BRMA14_11", card => Untargeted(card, new CustomTask((game, controller, source, target, stack) => {
                controller.UsedMana = 0;
            })));

            // Maloriak. The Alchemist (passive): Whenever a minion is summoned, swap its Attack and Health. Release the
            // Aberrations! (2): Summon 3 Aberrations (1/1 Charge).
            register(2396, "BRMA15_1", Plain);
            register(2397, "BRMA15_2", card => {
                Actions.PassiveHeroPowerRules.Mark(card);
                card.Power = new Power { Trigger = new Trigger(TriggerType.SUMMON) {
                    TriggerSource = TriggerSource.ALL_MINIONS, SingleTask = new SwapAttackHealthTask(EntityType.TARGET, "NAX13_02e") } };
                Plain(card);
            });
            register(2398, "BRMA15_3", card => Summoner(card, new SummonTask("BRMA15_4", 3)));
            register(2399, "BRMA15_4", Plain);

            // Atramedes. Echolocate (1): Equip Dragonteeth (1/6): Whenever your opponent plays a card, gain +1 Attack. Sonic
            // Breath (4): Deal 3 damage to a minion. Give your weapon +3 Attack. Reverberating Gong (1): Destroy your opponent's
            // weapon.
            register(2400, "BRMA16_1", Plain);
            register(2401, "BRMA16_2", card => Untargeted(card, new WeaponTask("BRMA16_5")));
            register(2425, "BRMA16_5", card => {
                card.Power = new Power { Trigger = new Trigger(TriggerType.PLAY_CARD) {
                    TriggerSource = TriggerSource.ENEMY, SingleTask = new AddEnchantmentTask("BRMA16_5e", EntityType.SOURCE) } };
                Plain(card);
            });
            register(2427, "BRMA16_5e", card => Enchantment(card, Effects.Attack_N(1)));
            register(2402, "BRMA16_3", card => Targeted(card, ComplexTask.Create(
                new DamageTask(3, EntityType.TARGET, true), new AddEnchantmentTask("BRMA16_3e", EntityType.WEAPON)), PlayReq.REQ_MINION_TARGET));
            register(2426, "BRMA16_3e", card => Enchantment(card, Effects.Attack_N(3)));
            register(2423, "BRMA16_4", card => Untargeted(card, new DestroyTask(EntityType.OP_WEAPON)));

            // Nefarian (the final fight's second phase, as a boss of his own). Bone Minions (2): Summon two 2/1 Bone Constructs.
            // LAVA! (2): Deal 2 damage to all minions. Chromatic Prototype: a 1/4 Taunt (facts tags).
            register(2430, "BRMA17_2", Plain);
            register(2433, "BRMA17_5", card => Summoner(card, new SummonTask("BRMA17_6", 2)));
            register(2434, "BRMA17_6", Plain);
            register(2432, "BRMA17_4", card => Untargeted(card, new DamageTask(2, EntityType.ALLMINIONS, true)));
            register(2435, "BRMA17_7", Plain);

            // Flameheart (3; Blackrock's shared boss spell): Draw 2 cards. Gain 4 Armor.
            register(2323, "BRMA_01", card => Untargeted(card, ComplexTask.Create(new EnqueueTask(2, new DrawTask()), new ArmorTask(4))));
        }

        // A power that does its work and then gives its owner the next power of the chain.
        private static void Chain(Action<int, string, Action<Card>> register, int dbf, string id, ISimpleTask task, string next) =>
            register(dbf, id, card => Summoner(card, ComplexTask.Create(task, new ReplaceHeroPower(Cards.FromId(next)))));

        // Corrupted Eggs with 4 or more Health hatch into Chromatic Drakes.
        private static ISimpleTask Hatch() => ComplexTask.Create(
            new IncludeTask(EntityType.MINIONS),
            new FilterStackTask(new SelfCondition(p => Is(p.Card, Egg) && p is Minion m && m.Health >= 4)),
            new TransformTask("BRMA10_5", EntityType.STACK));

        private static void Affliction(Card card, Trigger trigger)
        {
            card.Power = new Power { Trigger = trigger };
            Plain(card);
        }

        private static bool Is(Card card, string id) => card.IsSameCardAs(Cards.FromId(id));

        private static bool Holds(Controller controller, string id) => controller.HandZone.Any(p => Is(p.Card, id));

        // The friendly minions of this card that died this turn, read from the graveyard as the engine's race requirement
        // does (the last NumFriendlyMinionsThatDiedThisTurn minions that went there by dying).
        private static int DiedThisTurn(Controller controller, string id)
        {
            int num = controller.NumFriendlyMinionsThatDiedThisTurn, found = 0;
            ReadOnlySpan<IPlayable> span = controller.GraveyardZone.GetSpan();
            for (int i = span.Length - 1, k = 0; i >= 0 && k < num; --i)
            {
                if (span[i].Card.Type != CardType.MINION || !span[i].ToBeDestroyed) continue;
                k++;
                if (Is(span[i].Card, id)) found++;
            }
            return found;
        }

        private static void CapMana(Controller controller, int cap)
        {
            controller[GameTag.MAXRESOURCES] = cap;
            if (controller.BaseMana <= cap) return;
            controller.UsedMana = Math.Max(0, controller.UsedMana - (controller.BaseMana - cap));
            controller.BaseMana = cap;
        }
    }
}
