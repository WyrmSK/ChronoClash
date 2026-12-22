using System;
using System.Collections.Generic;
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
using static SabberStoneCore.CardSets.Client.Adventures.DungeonRun.DalaranAnomalies;
using static SabberStoneCore.CardSets.Client.Adventures.DungeonRun.DalaranHeistTreasures;
using static SabberStoneCore.CardSets.Client.Adventures.DungeonRun.DungeonRunTreasures;

namespace SabberStoneCore.CardSets.Client.Adventures.DungeonRun
{
    // Tombs of Terror's anomalies (ULDA_702..729, https://hearthstone.wiki.gg/wiki/Tombs_of_Terror), resolved like Dalaran
    // Heist's (DalaranAnomalies): each player's own copy from the loadout, its own player enchantment (ULDA_7xxe).
    // Battle Scars and Multiclassing change the run, not the match: the engine only shows them (RunAnomalies.RunLevel).
    // Angelic Presence ("Attack is always equal to Health" for every minion) is not here: the engine's Lightspawn aura
    // (AdaptiveEffect) needs the minion as its owner and cannot be granted by an enchantment without core work.
    internal static class TombsOfTerrorAnomalies
    {
        internal static readonly string[] Ids = {
            "ULDA_702", "ULDA_705", "ULDA_706", "ULDA_707", "ULDA_708", "ULDA_710", "ULDA_711", "ULDA_712", "ULDA_713",
            "ULDA_714", "ULDA_715", "ULDA_719", "ULDA_720", "ULDA_721", "ULDA_724", "ULDA_729"
        };

        internal static readonly string[] RunLevel = { "ULDA_720", "ULDA_729" };

        internal static void Apply(Action<int, string, Action<Card>> register)
        {
            // Loot-Filled: After a minion is played, its player's opponent gets a Coin.
            register(58776, "ULDA_702", card => Anomaly(card, "ULDA_702e"));
            register(58777, "ULDA_702e", card => PlayerEnchantment(card, new Power {
                Trigger = new Trigger(TriggerType.AFTER_PLAY_MINION) { TriggerSource = TriggerSource.FRIENDLY,
                    SingleTask = new AddCardTo("GAME_005", EntityType.OP_HAND) } }));

            // Booms Away: Each time a minion dies, a Bomb (BOT_511t: Casts When Drawn, you take 5 damage) is shuffled into its
            // owner's deck.
            register(58800, "ULDA_705", card => Anomaly(card, "ULDA_705e"));
            register(58801, "ULDA_705e", card => PlayerEnchantment(card, new Power {
                Trigger = new Trigger(TriggerType.DEATH) { TriggerSource = TriggerSource.MINIONS,
                    SingleTask = new CustomTask((game, controller, source, target, stack) => {
                        if (!controller.DeckZone.IsFull)
                            Generic.ShuffleIntoDeck(controller, source, Entity.FromCard(controller, Cards.FromId("BOT_511t")));
                    }) } }));

            // No-Face: Heroes are Immune while they control minions.
            register(58803, "ULDA_706", card => Anomaly(card, "ULDA_706e"));
            register(58804, "ULDA_706e", card => PlayerEnchantment(card, new Power {
                Aura = new Aura(AuraType.HERO, Effects.Immune) { Restless = true, Condition = new SelfCondition(p => p.Controller.BoardZone.CountExceptUntouchables > 0) } }));

            // Eternal Army: After a minion dies, a copy of it (the plain card) is shuffled into its owner's deck.
            register(58807, "ULDA_707", card => Anomaly(card, "ULDA_707e"));
            register(58808, "ULDA_707e", card => PlayerEnchantment(card, new Power {
                Trigger = new Trigger(TriggerType.DEATH) { TriggerSource = TriggerSource.MINIONS,
                    SingleTask = new CustomTask((game, controller, source, target, stack) => {
                        if (target != null && !controller.DeckZone.IsFull)
                            Generic.ShuffleIntoDeck(controller, source, Entity.FromCard(controller, Cards.FromId(target.Card.Id)));
                    }) } }));

            // Dizzying Blows: After a hero is damaged, the cards in that player's hand get a random Cost (0 to 10, as Togwaggle's
            // Dice); each roll replaces the card's earlier one.
            register(58820, "ULDA_708", card => Anomaly(card, "ULDA_708e"));
            register(58821, "ULDA_708e", card => PlayerEnchantment(card, new Power {
                Trigger = new Trigger(TriggerType.TAKE_DAMAGE) { TriggerSource = TriggerSource.HERO,
                    SingleTask = new CustomTask((game, controller, source, target, stack) => RandomizeHand(game, controller, (IPlayable)source, "ULDA_708e2")) } }));
            register(59528, "ULDA_708e2", card => {
                card.Power = new Power { Enchant = new Enchant(Effects.SetCost(0)) { UseScriptTag = true } };
                DungeonRunCards.Plain(card);
            });

            // CHARGE!: All minions have Charge. Relentless: All minions have Windfury (each player's board aura).
            register(58839, "ULDA_710", card => Anomaly(card, "ULDA_710e"));
            register(58840, "ULDA_710e", card => PlayerEnchantment(card, new Power { Aura = new Aura(AuraType.BOARD, "ULDA_710e2") }));
            register(59532, "ULDA_710e2", card => Enchantment(card, Effects.Charge));
            register(58846, "ULDA_711", card => Anomaly(card, "ULDA_711e"));
            register(58847, "ULDA_711e", card => PlayerEnchantment(card, new Power { Aura = new Aura(AuraType.BOARD, "ULDA_711e2") }));
            register(58918, "ULDA_711e2", card => Enchantment(card, Effects.Windfury));

            // Holograms: After a minion is played, a 1/1 copy of it (the plain card, Nesting's 1/1 enchantment) is summoned for
            // the opposing side.
            register(58850, "ULDA_712", card => Anomaly(card, "ULDA_712e"));
            register(58852, "ULDA_712e", card => PlayerEnchantment(card, new Power {
                Trigger = new Trigger(TriggerType.AFTER_PLAY_MINION) { TriggerSource = TriggerSource.FRIENDLY,
                    SingleTask = new CustomTask((game, controller, source, target, stack) => {
                        var side = controller.Opponent;
                        if (target == null || side.BoardZone.IsFull) return;
                        var copy = (Minion)Entity.FromCard(side, Cards.FromId(target.Card.Id));
                        var creator = (IPlayable)source;
                        copy.SummonedWith = born => Generic.AddEnchantmentBlock(born.Game, Cards.FromId("DALA_854e3"), creator, born);
                        Generic.SummonBlock(game, copy, -1, creator);
                    }) } }));

            // Whirling Winds: At the start of every turn, deal 1 damage to all minions (the current player's enchantment).
            register(58856, "ULDA_713", card => Anomaly(card, "ULDA_713e"));
            register(58857, "ULDA_713e", card => PlayerEnchantment(card, new Power {
                Trigger = new Trigger(TriggerType.TURN_START) { TriggerSource = TriggerSource.FRIENDLY,
                    SingleTask = new DamageTask(1, EntityType.ALLMINIONS) } }));

            // In the Face: Heroes take double damage (each player's hero, as the damage is about to land).
            register(58859, "ULDA_714", card => Anomaly(card, "ULDA_714e"));
            register(58860, "ULDA_714e", card => PlayerEnchantment(card, new Power {
                Trigger = new Trigger(TriggerType.PREDAMAGE) { TriggerSource = TriggerSource.HERO, FastExecution = true,
                    Condition = new SelfCondition(p => p.Game.CurrentEventData.EventNumber > 0),
                    SingleTask = new CustomTask((game, controller, source, target, stack) => {
                        int amount = game.CurrentEventData.EventNumber;
                        game.CurrentEventData.EventNumber = DamageArithmetic.Add(amount, amount);
                    }) } }));

            // Bountiful: Both players start with 9 cards in their hand (they draw up to 9 after the mulligans).
            register(58864, "ULDA_715", card => Passive(card, s => {
                for (int missing = 9 - s.Controller.HandZone.Count; missing > 0; missing--) Generic.Draw(s.Controller);
            }));

            // Marin's Return: Both players start with a Treasure Chest (Marin's Master Chest, LOOT_357l, on their own side:
            // "Deathrattle: Give your opponent a fantastic treasure", so breaking the enemy's chest pays its breaker).
            register(58884, "ULDA_719", card => Passive(card, s => {
                if (s.Controller.BoardZone.IsFull) return;
                Generic.SummonBlock(s.Game, (Minion)Entity.FromCard(s.Controller, Cards.FromId("LOOT_357l")), -1, s);
            }));

            // Battle Scars (Start with 100 Health. You don't heal between fights.) and Multiclassing (Loot can be from any
            // class.): run rules. The match only shows the anomaly.
            register(58929, "ULDA_720", card => Passive(card, s => { }));
            register(58930, "ULDA_729", card => Passive(card, s => { }));

            // Aleatory: At the start of the game, both decks are shuffled together and each player gets half (the first player
            // the odd card). It runs once, from Player 1's copy.
            register(58889, "ULDA_721", card => Passive(card, s => { if (s.Controller == s.Game.Player1) Aleatory(s.Game); }));

            // Spellshields: After a player casts a spell, they gain 2 Armor.
            register(58899, "ULDA_724", card => Anomaly(card, "ULDA_724e"));
            register(58900, "ULDA_724e", card => PlayerEnchantment(card, new Power {
                Trigger = new Trigger(TriggerType.AFTER_CAST) { TriggerSource = TriggerSource.FRIENDLY, SingleTask = new ArmorTask(2) } }));
        }

        private static void RandomizeHand(Game game, Controller controller, IPlayable source, string enchantmentId)
        {
            Card roll = Cards.FromId(enchantmentId);
            foreach (var card in controller.HandZone.ToList())
            {
                foreach (var old in card.AppliedEnchantments?.Where(e => e.Card == roll).ToList() ?? new List<Enchantment>())
                    old.Remove();
                Generic.AddEnchantmentBlock(game, roll, source, card, DungeonRunCards.Pick(game, 11));
            }
        }

        private static void Aleatory(Game game)
        {
            var players = new[] { game.FirstPlayer, game.FirstPlayer.Opponent };
            var all = players.SelectMany(p => p.DeckZone.ToList()).ToList();
            if (all.Count == 0) return;
            game.OnRandomHappened(true);
            // A seeded Fisher-Yates over both decks, then the first half (rounded up) to the first player.
            for (int i = all.Count - 1; i > 0; i--)
            {
                int j = game.Random.Next(i + 1);
                (all[i], all[j]) = (all[j], all[i]);
            }
            int firstHalf = (all.Count + 1) / 2;
            for (int i = 0; i < all.Count; i++)
            {
                var card = all[i];
                var owner = i < firstHalf ? players[0] : players[1];
                if (card.Controller == owner) continue;
                card.Controller.DeckZone.Remove(card);
                card.Controller = owner;
                card[GameTag.CONTROLLER] = owner.PlayerId;
                owner.DeckZone.Add(card);
            }
            foreach (var p in players) p.DeckZone.Shuffle();
        }
    }
}
