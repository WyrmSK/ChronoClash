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
using static SabberStoneCore.CardSets.Client.Adventures.DungeonRun.DalaranHeistTreasures;
using static SabberStoneCore.CardSets.Client.Adventures.DungeonRun.DungeonRunTreasures;

namespace SabberStoneCore.CardSets.Client.Adventures.DungeonRun
{
    // Dalaran Heist's anomalies (DALA_850..867, https://hearthstone.wiki.gg/wiki/The_Dalaran_Heist): one rule for the whole
    // match, for both players. RunAnomalies.Apply puts the anomaly in both players' loadouts, so each player resolves its own
    // copy as Start of Game and gets the client's player enchantment (DALA_8xxe) with the rule as it applies to that player:
    // "after a player casts a spell" is each player's own trigger, "all spells cost (2) less" each player's own hand aura.
    internal static class DalaranAnomalies
    {
        internal static readonly string[] Ids = {
            "DALA_850", "DALA_851", "DALA_852", "DALA_853", "DALA_854", "DALA_855", "DALA_856", "DALA_857", "DALA_858",
            "DALA_859", "DALA_860", "DALA_861", "DALA_862", "DALA_863", "DALA_864", "DALA_865", "DALA_866", "DALA_867"
        };

        // Fishy's "occasionally": the wiki gives only "a small chance" each turn; one in four.
        internal const int FishyOdds = 4;

        internal static void Apply(Action<int, string, Action<Card>> register)
        {
            // Arcane: All spells cost (2) less (each player's hand).
            register(55878, "DALA_850", card => Anomaly(card, "DALA_850e"));
            register(55879, "DALA_850e", card => PlayerEnchantment(card, new Power {
                Aura = new Aura(AuraType.HAND, Effects.ReduceCost(2)) { Condition = SelfCondition.IsSpell } }));

            // Summons: After a spell is played, its caster summons a random minion of the same Cost.
            register(55881, "DALA_851", card => Anomaly(card, "DALA_851e"));
            register(55882, "DALA_851e", card => PlayerEnchantment(card, new Power {
                Trigger = new Trigger(TriggerType.AFTER_CAST) { TriggerSource = TriggerSource.FRIENDLY,
                    SingleTask = ComplexTask.Create(
                        new CustomTask((game, controller, source, target, stack) => stack.Number = CostRules.PlayedCost((IPlayable)target)),
                        new RandomMinionNumberTask(GameTag.COST), new SummonTask()) } }));

            // Crying: All Battlecries trigger twice. Rattling: All Deathrattles trigger twice (Battle Totem's and Totem of the
            // Dead's controller tags, which do not stack with them).
            register(55884, "DALA_852", card => Anomaly(card, "DALA_852e"));
            register(55886, "DALA_852e", card => PlayerEnchantment(card, new Power {
                Aura = new Aura(AuraType.CONTROLLER, new Effect(GameTag.EXTRA_BATTLECRIES_BASE, EffectOperator.SET, 1)) }));
            register(55888, "DALA_853", card => Anomaly(card, "DALA_853e"));
            register(55887, "DALA_853e", card => PlayerEnchantment(card, new Power {
                Aura = new Aura(AuraType.CONTROLLER, new Effect(GameTag.EXTRA_DEATHRATTLES_BASE, EffectOperator.SET, 1)) }));

            // Nesting: After a minion is played, it gains "Deathrattle: Summon a 1/1 copy of this minion." The copy is the plain
            // card (it was summoned, not played, so it does not nest again).
            register(55912, "DALA_854", card => Anomaly(card, "DALA_854e"));
            register(55913, "DALA_854e", card => PlayerEnchantment(card, new Power {
                Trigger = new Trigger(TriggerType.AFTER_PLAY_MINION) { TriggerSource = TriggerSource.FRIENDLY,
                    SingleTask = new AddEnchantmentTask("DALA_854e2", EntityType.TARGET) } }));
            register(55914, "DALA_854e2", card => {
                card.Power = new Power { DeathrattleTask = new CustomTask((game, controller, source, target, stack) => {
                    if (!(source is Minion dead)) return;
                    var summon = new SummonTask(SummonSide.DEATHRATTLE, Cards.FromId(dead.Card.Id), addToStack: true);
                    var copies = new TaskStack();
                    summon.Process(game, controller, source, target, copies);
                    // Nothing summoned (a full board) leaves the stack's Playables null: no copy to shrink (run-sim seed 28).
                    if (copies.Playables == null) return;
                    foreach (var copy in copies.Playables.OfType<Minion>().Where(m => m.Zone == m.Controller.BoardZone).ToList())
                        Generic.AddEnchantmentBlock(game, Cards.FromId("DALA_854e3"), (IPlayable)source, copy);
                }) };
                DungeonRunCards.Plain(card);
            });
            register(55915, "DALA_854e3", card => Enchantment(card, Effects.SetAttackHealth(1)));

            // Refreshing: At the end of each player's turn, that player draws until they have 5 cards (one draw per missing card,
            // so an empty deck costs Fatigue for each and never loops).
            register(55889, "DALA_855", card => Anomaly(card, "DALA_855e"));
            register(55890, "DALA_855e", card => PlayerEnchantment(card, new Power {
                Trigger = new Trigger(TriggerType.TURN_END) { TriggerSource = TriggerSource.FRIENDLY,
                    SingleTask = new CustomTask((game, controller, source, target, stack) => {
                        for (int missing = 5 - controller.HandZone.Count; missing > 0; missing--) Generic.Draw(controller);
                    }) } }));

            // Wild Magic: All spells cast an additional time, targets chosen randomly (Double Time's copy, after the original,
            // for every spell). The copy carries the player enchantment as its creator and is not copied again.
            register(55891, "DALA_856", card => Anomaly(card, "DALA_856e"));
            register(55892, "DALA_856e", card => PlayerEnchantment(card, new Power {
                Trigger = new Trigger(TriggerType.AFTER_CAST) { TriggerSource = TriggerSource.FRIENDLY,
                    SingleTask = new CustomTask((game, controller, source, target, stack) => {
                        if (target == null || target[GameTag.CREATOR] == source.Id) return;
                        var copy = (Spell)Entity.FromCard(controller, Cards.FromId(target.Card.Id));
                        copy[GameTag.CREATOR] = source.Id;
                        new CastRandomSpellTask().Process(game, controller, source, copy);
                    }) } }));

            // Glittering: After a player plays a card that cost (8) or more (the Cost it was played for), that player adds a
            // random Treasure to their hand (the Dungeon Run's active treasures: the remix has no Heist treasure pool).
            register(55916, "DALA_857", card => Anomaly(card, "DALA_857e"));
            register(55917, "DALA_857e", card => PlayerEnchantment(card, new Power {
                Trigger = new Trigger(TriggerType.AFTER_PLAY_CARD) { TriggerSource = TriggerSource.FRIENDLY,
                    Condition = SelfCondition.IsPlayedCost(8, RelaSign.GEQ),
                    SingleTask = new CustomTask((game, controller, source, target, stack) => {
                        if (controller.HandZone.IsFull) return;
                        var pool = DungeonRunCards.ActiveTreasures.Select(Cards.FromId).Where(c => c.Implemented).ToList();
                        if (pool.Count == 0) return;
                        Generic.AddHandPhase(controller, Entity.FromCard(controller, pool[DungeonRunCards.Pick(game, pool.Count)]));
                    }) } }));

            // Fishy: Murlocs occasionally join the battle: at the start of each player's turn, a one-in-four chance that a random
            // Murloc is summoned for that player.
            register(55893, "DALA_858", card => Anomaly(card, "DALA_858e"));
            register(55894, "DALA_858e", card => PlayerEnchantment(card, new Power {
                Trigger = new Trigger(TriggerType.TURN_START) { TriggerSource = TriggerSource.FRIENDLY,
                    SingleTask = new CustomTask((game, controller, source, target, stack) => {
                        if (controller.BoardZone.IsFull || DungeonRunCards.Pick(game, FishyOdds) != 0) return;
                        ComplexTask.Create(new RandomMinionTask(GameTag.CARDRACE, (int)Race.MURLOC), new SummonTask())
                            .Process(game, controller, source, null, new TaskStack());
                    }) } }));

            // Gorged: Both players start the game with two extra cards and two extra Mana Crystals (Crystal Gem's crystals).
            register(55895, "DALA_859", card => Passive(card, s => {
                Generic.Draw(s.Controller); Generic.Draw(s.Controller);
                Generic.ChangeManaCrystal(s.Controller, 2, true);
            }));

            // Dragon Soul: After a player casts 3 spells in a turn, that player summons a 5/5 Dragon (Dragon Soul's Dragon Spirit,
            // LOOT_209t, at 3, 6, 9... spells as the K&C card does). The enchantment counts the turn's spells.
            register(55896, "DALA_860", card => Anomaly(card, "DALA_860e"));
            register(55928, "DALA_860e", card => PlayerEnchantment(card, new Power {
                Trigger = new Trigger(TriggerType.AFTER_CAST) { TriggerSource = TriggerSource.FRIENDLY,
                    SingleTask = new CustomTask((game, controller, source, target, stack) => {
                        var counter = (Enchantment)source;
                        if (counter[GameTag.TAG_SCRIPT_DATA_NUM_2] != game.Turn)
                        {
                            counter[GameTag.TAG_SCRIPT_DATA_NUM_2] = game.Turn;
                            counter[GameTag.TAG_SCRIPT_DATA_NUM_1] = 0;
                        }
                        int cast = counter[GameTag.TAG_SCRIPT_DATA_NUM_1] + 1;
                        counter[GameTag.TAG_SCRIPT_DATA_NUM_1] = cast;
                        if (cast % 3 == 0) new SummonTask("LOOT_209t").Process(game, controller, source, null, new TaskStack());
                    }) } }));

            // Ogreish: All minions have a 50% chance to attack the wrong enemy (Forgetful, for each player's attacking minions).
            register(55897, "DALA_861", card => Anomaly(card, "DALA_861e"));
            register(55898, "DALA_861e", card => {
                var forgetful = ForgetfulRules.Trigger();
                forgetful.TriggerSource = TriggerSource.MINIONS;
                PlayerEnchantment(card, new Power { Trigger = forgetful });
            });

            // Reductive: At the end of each player's turn, the cards in their hand cost (1) less (Alchemist's Stone's per-card
            // enchantment, the same effect).
            register(56473, "DALA_862", card => Anomaly(card, "DALA_862e"));
            register(56533, "DALA_862e", card => PlayerEnchantment(card, new Power {
                Trigger = new Trigger(TriggerType.TURN_END) { TriggerSource = TriggerSource.FRIENDLY,
                    SingleTask = new AddEnchantmentTask("ULDA_103e2", EntityType.HAND) } }));

            // Hallucinating: Both players start the game with 10 'Hallucinations' (UNG_856, since renamed Spore Hallucination)
            // shuffled into their deck.
            register(56475, "DALA_863", card => Passive(card, s => {
                for (int i = 0; i < 10 && !s.Controller.DeckZone.IsFull; i++)
                    Generic.ShuffleIntoDeck(s.Controller, s, Entity.FromCard(s.Controller, Cards.FromId("UNG_856")));
            }));

            // Growing: Minions gain +1/+1 at the end of their owner's turn.
            register(55899, "DALA_864", card => Anomaly(card, "DALA_864e"));
            register(55900, "DALA_864e", card => PlayerEnchantment(card, new Power {
                Trigger = new Trigger(TriggerType.TURN_END) { TriggerSource = TriggerSource.FRIENDLY,
                    SingleTask = new AddEnchantmentTask("DALA_864e2", EntityType.MINIONS) } }));
            register(55901, "DALA_864e2", card => Enchantment(card, Effects.AttackHealth_N(1)));

            // Explosive: After a minion is summoned, it gains "Deathrattle: Deal 1 damage to all minions."
            register(56477, "DALA_865", card => Anomaly(card, "DALA_865e"));
            register(56797, "DALA_865e", card => PlayerEnchantment(card, new Power {
                Trigger = new Trigger(TriggerType.AFTER_SUMMON) { TriggerSource = TriggerSource.MINIONS,
                    SingleTask = new AddEnchantmentTask("DALA_865e2", EntityType.TARGET) } }));
            register(56798, "DALA_865e2", card => {
                card.Power = new Power { DeathrattleTask = new DamageTask(1, EntityType.ALLMINIONS) };
                DungeonRunCards.Plain(card);
            });

            // Rejuvenating: At the start of each player's turn, that player restores 2 Health to their hero.
            register(56476, "DALA_866", card => Anomaly(card, "DALA_866e"));
            register(56805, "DALA_866e", card => PlayerEnchantment(card, new Power {
                Trigger = new Trigger(TriggerType.TURN_START) { TriggerSource = TriggerSource.FRIENDLY,
                    SingleTask = new HealTask(2, EntityType.HERO) } }));

            // Infused: After a minion is summoned, it gains Taunt, Divine Shield, Rush or Windfury at random.
            register(55923, "DALA_867", card => Anomaly(card, "DALA_867e"));
            register(55924, "DALA_867e", card => PlayerEnchantment(card, new Power {
                Trigger = new Trigger(TriggerType.AFTER_SUMMON) { TriggerSource = TriggerSource.MINIONS,
                    SingleTask = new CustomTask((game, controller, source, target, stack) => {
                        if (!(target is Minion m)) return;
                        switch (DungeonRunCards.Pick(game, 4))
                        {
                            case 0: m.HasTaunt = true; break;
                            case 1: m.HasDivineShield = true; break;
                            case 2: SabberStoneCore.CardSets.Client.Sets.RemixKit.GainRush(m); break;
                            default: m.HasWindfury = true; break;
                        }
                    }) } }));
        }

        // An anomaly whose whole rule is its player enchantment: attached to the player at the Start of Game.
        internal static void Anomaly(Card card, string playerEnchantment) => Passive(card, s => PlayerEnchant(s, playerEnchantment));
    }
}
