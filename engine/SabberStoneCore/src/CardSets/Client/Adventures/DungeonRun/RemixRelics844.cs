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
using static SabberStoneCore.CardSets.Client.Adventures.DungeonRun.DalaranHeistTreasures;
using static SabberStoneCore.CardSets.Client.Adventures.DungeonRun.DungeonRunTreasures;
using RemixKit = SabberStoneCore.CardSets.Client.Sets.RemixKit;

namespace SabberStoneCore.CardSets.Client.Adventures.DungeonRun
{
    // The remix 8.44 relics (remix/treasures/remix-treasures.md): thirty more passive treasures (eleven of them boss powers
    // made relics, nineteen new, thirteen of those for one class) and one active treasure, Mirror Legion. Built as the 8.4
    // relics are (RemixRelics.cs): each borrows the face of a client spell no run plays (Dalaran Heist and Tombs of Terror
    // treasures and tavern cards) and keeps its effect on a client enchantment no run, treasure, hero or boss uses, attached
    // to its owner at the Start of Game. Each acts only for its owner, a boss holder included.
    internal static partial class RemixTreasures
    {
        // Face ids, by the user's list number.
        internal const string EvilPromotion = "DALA_706", TwinPaths = "DALA_711", PartyPortal = "DALA_700", BlessingOfElune = "ULDA_304",
            MotherOfSand = "ULDA_036", FinishingBlow = "ULDA_503", ConfiscatedGoods = "ULDA_603", TogetherForever = "ULDA_006",
            FromTheSwamp = "ULDA_004", UncontrollableEnergy = "ULDA_118", MadeOfCoins = "DALA_708", Plaguebringer = "ULDA_307",
            ScarredVeterans = "DALA_907", OverflowingChalice = "DALA_906", QuickHands = "DALA_914", DesperateHour = "DALA_909",
            ExplorersSatchel = "ULDA_019", MirrorLegion = "DALA_721", SharpshootersScope = "ULDA_407", HiddenSnares = "DALA_726",
            ScentOfBlood = "ULDA_012", SearingGrace = "ULDA_010", StolenThoughts = "ULDA_306", UmbralPact = "DALA_714",
            ShieldmastersRebuke = "ULDA_406", GatekeepersPlate = "ULDA_502", PracticedMoves = "ULDA_038", LuckyPouch = "DALA_903",
            ScavengedGrimoire = "DALA_717", SharedAgony = "ULDA_008", HeartOfTheGrove = "DALA_727";

        // The 8.44 passive relics, in list order (#121 to #151 without #138).
        public static readonly IReadOnlyList<string> RelicIds844 = new[] {
            EvilPromotion, TwinPaths, PartyPortal, BlessingOfElune, MotherOfSand, FinishingBlow, ConfiscatedGoods, TogetherForever,
            FromTheSwamp, UncontrollableEnergy, MadeOfCoins, Plaguebringer, ScarredVeterans, OverflowingChalice, QuickHands,
            DesperateHour, ExplorersSatchel, SharpshootersScope, HiddenSnares, ScentOfBlood, SearingGrace, StolenThoughts, UmbralPact,
            ShieldmastersRebuke, GatekeepersPlate, PracticedMoves, LuckyPouch, ScavengedGrimoire, SharedAgony, HeartOfTheGrove };

        // The 8.44 active treasure (played from the hand, its Cost is the face's own (4)).
        public static readonly IReadOnlyList<string> ActiveIds844 = new[] { MirrorLegion };

        // The per-turn caps of the relics whose effect can feed itself through other cards.
        internal const int TogetherDrawsPerTurn = 3, GracePerTurn = 10, RebukesPerTurn = 10, GrimoireDrawsPerTurn = 10;

        // Every 4th minion its owner plays equips Confiscated Goods' weapon; Desperate Hour fires below this much Health.
        internal const int GoodsEvery = 4, DesperateHealth = 10, GroveMinions = 4;

        // Each relic's player enchantment, and the buffs they give (client enchantments no run uses, none a one-turn effect
        // (TAG_ONE_TURN_EFFECT would remove it at the end of the turn) and none with a hero-deck or Overkill tag).
        private const string EvilEnchant = "DALA_707e", TwinEnchant = "TRLA_131e", PortalEnchant = "ULDA_035e", EluneEnchant = "TRLA_801e",
            SandEnchant = "ULDA_043e", BlowEnchant = "ULDA_203e", GoodsEnchant = "ULDA_603e", TogetherEnchant = "TRLA_147e",
            SwampEnchant = "ULDA_004e", EnergyEnchant = "ULDA_044e", CoinsEnchant = "DALA_502e", PlagueEnchant = "TRLA_180e",
            VeteransEnchant = "DALA_908e", ChaliceEnchant = "ULDA_605e", ChaliceBuff = "DALA_906e", HandsEnchant = "DALA_914e",
            HourEnchant = "DALA_702e", SatchelEnchant = "ULDA_019e", ScopeEnchant = "TRLA_164e", SnaresEnchant = "ULDA_303e",
            ScentEnchant = "ULDA_402e", GraceEnchant = "TRLA_124e", ThoughtsEnchant = "DALA_913e", PactEnchant = "ULDA_403e",
            RebukeEnchant = "ULDA_406e2", PlateEnchant = "ULDA_502e", MovesEnchant = "DALA_905e", PouchEnchant = "DALA_903e",
            GrimoireEnchant = "ULDA_302e", AgonyEnchant = "DALA_725e", GroveEnchant = "DALA_727e", GroveBuff = "ULDA_505e";

        // Firekeeper's Idol's +1 Attack on its Flame Elemental (DuelsPassives.SecondBatch).
        internal const string FirekeeperBuff = "TRLA_176e";

        // The client's spell school of Shadow (tag 1635).
        private const int ShadowSchool = 6;

        private static void ApplyRelics844(Action<int, string, Action<Card>> register)
        {
            // #121 E.V.I.L. Promotion: Your Lackeys have +1/+1 (Vera Ridley's power, a fixed +1/+1), in the hand too (remix 9.2, see
            // MinionsAnywhere).
            Relic(register, 53962, EvilPromotion, 53993, EvilEnchant, new Power {
                Aura = new Aura(AuraType.HAND_AND_BOARD, Effects.AttackHealth_N(1)) { Condition = new SelfCondition(IsLackey) } });

            // #122 Twin Paths: Your Choose One cards have both effects combined (Tala Stonerage's power).
            Relic(register, 54001, TwinPaths, 54117, TwinEnchant, new Power {
                Aura = new Aura(AuraType.CONTROLLER, new Effect(GameTag.CHOOSE_BOTH, EffectOperator.SET, 1)) });

            // #123 Party Portal: After you cast a spell, summon a random minion of the same Cost (the Cost paid; Mini Portal's
            // summon). The active Party Portal (LOOTA_816) stays as it is.
            Relic(register, 53949, PartyPortal, 58538, PortalEnchant, new Trigger(TriggerType.AFTER_CAST) {
                TriggerSource = TriggerSource.FRIENDLY, SingleTask = new CustomTask(Portal) });

            // #124 Blessing of Elune: Your healing is doubled (the owner's only; Moon Priestess Nici's doubles both sides').
            Relic(register, 57013, BlessingOfElune, 50959, EluneEnchant, new Power {
                Aura = new Aura(AuraType.CONTROLLER, new Effect(GameTag.ALL_HEALING_DOUBLE, EffectOperator.ADD, 1)) });

            // #125 Mother of Sand: After you Overload, summon a Dust Devil (Ozara's power).
            Relic(register, 57990, MotherOfSand, 57998, SandEnchant, new Trigger(TriggerType.OVERLOAD) {
                TriggerSource = TriggerSource.FRIENDLY, FastExecution = true, SingleTask = new SummonTask("EX1_243") });

            // #126 Finishing Blow: At the end of your turn, deal 2 damage to the enemy with the lowest Health.
            Relic(register, 58005, FinishingBlow, 58037, BlowEnchant, new Trigger(TriggerType.TURN_END) {
                TriggerSource = TriggerSource.FRIENDLY, SingleTask = new CustomTask((game, controller, source, target, stack) => {
                    var lowest = LowestHealthEnemy(controller);
                    if (lowest != null) Generic.DamageCharFunc((IPlayable)source, lowest, 2, false);
                }) });

            // #127 Confiscated Goods: After you play 4 minions, equip a random weapon (every 4th; the count is kept across
            // turns on the player enchantment). The weapon as Mister Chu's: any class.
            Relic(register, 58165, ConfiscatedGoods, 58173, GoodsEnchant, new Trigger(TriggerType.AFTER_PLAY_MINION) {
                TriggerSource = TriggerSource.FRIENDLY, SingleTask = new CustomTask(Goods) });

            // #128 Together Forever: When a friendly minion dies, shuffle a copy of it into your deck; when you draw such a copy,
            // draw another card (at most TogetherDrawsPerTurn a turn).
            Relic(register, 57969, TogetherForever, 56325, TogetherEnchant, new Power {
                Trigger = new MultiTrigger(
                    new Trigger(TriggerType.DEATH) { TriggerSource = TriggerSource.MINIONS, SingleTask = new CustomTask(Together) },
                    new Trigger(TriggerType.DRAW) { TriggerSource = TriggerSource.FRIENDLY, SingleTask = new CustomTask(TogetherDrawn) }) });

            // #129 From the Swamp: Whenever an enemy minion dies, summon a 1/3 Bloated Zombie (Groddo's power and token).
            Relic(register, 57837, FromTheSwamp, 57844, SwampEnchant, new Trigger(TriggerType.DEATH) {
                TriggerSource = TriggerSource.OP_MINIONS, SingleTask = new SummonTask("GILA_BOSS_24t") });

            // #130 Uncontrollable Energy: After you cast a spell, deal 1 damage to all enemies (Cyanigosa's power: enemy minions
            // and hero, Spell Damage counts).
            Relic(register, 58970, UncontrollableEnergy, 58000, EnergyEnchant, new Trigger(TriggerType.AFTER_CAST) {
                TriggerSource = TriggerSource.FRIENDLY, SingleTask = new DamageTask(1, EntityType.ENEMIES, true) });

            // #131 Made of Coins: Whenever your hero takes damage, add a Coin to your hand (Gold Elemental's power).
            Relic(register, 53994, MadeOfCoins, 53575, CoinsEnchant, new Trigger(TriggerType.TAKE_DAMAGE) {
                TriggerSource = TriggerSource.HERO, SingleTask = new AddCardTo("GAME_005", EntityType.HAND) });

            // #132 Plaguebringer: Your spells cost (2) less and Overload (1) (Vessina's power).
            Relic(register, 57018, Plaguebringer, 54285, PlagueEnchant, TombsOfTerrorBosses.Plaguebringer());

            // #133 Scarred Veterans: Your damaged minions have +2 Attack.
            Relic(register, 54614, ScarredVeterans, 55137, VeteransEnchant, new Power {
                Aura = new Aura(AuraType.BOARD, Effects.Attack_N(2)) { Condition = new SelfCondition(p => p is Minion m && m.Damage > 0),
                    Restless = true } });

            // #134 Overflowing Chalice: At the end of your turn, for each unspent Mana Crystal, give a random friendly minion +1/+1.
            Relic(register, 54613, OverflowingChalice, 58174, ChaliceEnchant, new Trigger(TriggerType.TURN_END) {
                TriggerSource = TriggerSource.FRIENDLY, SingleTask = new CustomTask(Chalice) });
            register(56287, ChaliceBuff, card => Enchantment(card, Effects.AttackHealth_N(1)));

            // #135 Quick Hands: After you play your 3rd card in a turn (and each 3rd after), draw a card.
            Relic(register, 54621, QuickHands, 55603, HandsEnchant, new Trigger(TriggerType.AFTER_PLAY_CARD) {
                TriggerSource = TriggerSource.FRIENDLY,
                Condition = new SelfCondition(p => p.Controller.CardsPlayedThisTurn.Count > 0 && p.Controller.CardsPlayedThisTurn.Count % 3 == 0),
                SingleTask = new CustomTask((game, controller, source, target, stack) => Generic.Draw(controller)) });

            // #136 Desperate Hour: Once per game, when your hero drops below 10 Health, destroy all enemy minions.
            Relic(register, 54616, DesperateHour, 53953, HourEnchant, new Trigger(TriggerType.TAKE_DAMAGE) {
                TriggerSource = TriggerSource.HERO, SingleTask = new CustomTask(Desperate) });

            // #137 Explorer's Satchel: When you Discover a card, also add a second of the offered cards to your hand (a random
            // one of the others; Generic.ChoicePick asks Satchel).
            Relic(register, 58157, ExplorersSatchel, 58175, SatchelEnchant, new Power());

            // #138 Mirror Legion (4): Summon a copy of each friendly minion (as many as fit; stats, enchantments and damage, as
            // Everlasting Devotion's copies). An active treasure: a spell in the deck.
            register(55351, MirrorLegion, card => {
                card.Power = new Power { PowerTask = new CustomTask(Mirror) };
                DungeonRunCards.Plain(card);
            });

            // #139 Sharpshooter's Scope: Your Hero Power can target minions. The player's STEADY_SHOT_CAN_TARGET, which Steady
            // Shot and Ballista Shot read (REQ_STEADY_SHOT, Card); the client reads the same tag.
            register(58004, SharpshootersScope, card => Passive(card, s => {
                AttachToPlayer(s, ScopeEnchant);
                s.Controller[GameTag.STEADY_SHOT_CAN_TARGET] = 1;
            }));
            register(54029, ScopeEnchant, card => PlayerEnchantment(card, new Power()));

            // #140 Hidden Snares: Your Secrets cost (1) (the ones that cost more).
            Relic(register, 55348, HiddenSnares, 58950, SnaresEnchant, new Power {
                Aura = new Aura(AuraType.HAND, Effects.SetCost(1)) { Condition = new SelfCondition(p => p.Card.IsSecret && p.Card.Cost > 1) } });

            // #141 Scent of Blood: Whenever an enemy minion dies, deal 1 damage to the enemy hero.
            Relic(register, 57973, ScentOfBlood, 58048, ScentEnchant, new Trigger(TriggerType.DEATH) {
                TriggerSource = TriggerSource.OP_MINIONS, SingleTask = new DamageTask(1, EntityType.OP_HERO) });

            // #142 Searing Grace: Whenever you restore Health, deal 2 damage to a random enemy (at most GracePerTurn a turn).
            Relic(register, 58057, SearingGrace, 51410, GraceEnchant, new Trigger(TriggerType.HEAL) {
                TriggerSource = TriggerSource.ALL, SingleTask = new CustomTask(Grace) });

            // #143 Stolen Thoughts: At the start of your turn, add a copy of a random card in your opponent's deck to your hand.
            Relic(register, 57014, StolenThoughts, 55139, ThoughtsEnchant, new Trigger(TriggerType.TURN_START) {
                TriggerSource = TriggerSource.FRIENDLY, SingleTask = new CustomTask(Steal) });

            // #144 Umbral Pact: The first Shadow spell you cast each turn deals 2 damage to the enemy hero and restores 2 Health
            // to yours.
            Relic(register, 55858, UmbralPact, 58003, PactEnchant, new Trigger(TriggerType.AFTER_CAST) {
                TriggerSource = TriggerSource.FRIENDLY, Condition = new SelfCondition(p => p.Card[GameTag.SPELL_SCHOOL] == ShadowSchool),
                SingleTask = new CustomTask(Pact) });

            // #145 Shieldmaster's Rebuke: Whenever you gain Armor, deal 1 damage to the enemy with the lowest Health (at most
            // RebukesPerTurn a turn).
            Relic(register, 57599, ShieldmastersRebuke, 58010, RebukeEnchant, new Trigger(TriggerType.ARMOR) {
                TriggerSource = TriggerSource.HERO, SingleTask = new CustomTask(Rebuke) });

            // #146 Gatekeeper's Plate: After you play a Taunt minion, gain 3 Armor.
            Relic(register, 57600, GatekeepersPlate, 58055, PlateEnchant, new Trigger(TriggerType.AFTER_PLAY_MINION) {
                TriggerSource = TriggerSource.FRIENDLY, Condition = new SelfCondition(p => p is Minion m && m.HasTaunt),
                SingleTask = new ArmorTask(3) });

            // #147 Practiced Moves: Your Combo cards always have Combo active (the player's COMBO_ACTIVE from the start of each
            // of its turns; the turn start clears it before turn-start triggers run).
            register(58162, PracticedMoves, card => Passive(card, s => {
                AttachToPlayer(s, MovesEnchant);
                if (s.Game.CurrentPlayer == s.Controller) s.Controller.IsComboActive = true;
            }));
            register(56283, MovesEnchant, card => PlayerEnchantment(card, new Power {
                Trigger = new Trigger(TriggerType.TURN_START) { TriggerSource = TriggerSource.FRIENDLY,
                    SingleTask = new CustomTask((game, controller, source, target, stack) => controller.IsComboActive = true) } }));

            // #148 Lucky Pouch: At the start of your turn, add a Coin to your hand.
            Relic(register, 54609, LuckyPouch, 55138, PouchEnchant, new Trigger(TriggerType.TURN_START) {
                TriggerSource = TriggerSource.FRIENDLY, SingleTask = new AddCardTo("GAME_005", EntityType.HAND) });

            // #149 Scavenged Grimoire: Whenever you discard a card, draw a card (at most GrimoireDrawsPerTurn a turn).
            Relic(register, 54005, ScavengedGrimoire, 57009, GrimoireEnchant, new Trigger(TriggerType.DISCARD) {
                TriggerSource = TriggerSource.FRIENDLY, SingleTask = new CustomTask((game, controller, source, target, stack) => {
                    if (Spend((IPlayable)source, GrimoireDrawsPerTurn)) Generic.Draw(controller);
                }) });

            // #150 Shared Agony: During your turn, whenever your hero takes damage, restore half of it, rounded up (remix 9.2, the user:
            // the same damage to the enemy hero was The Demon Seed's own reward). The Health lost, never the Armor; a Quest has
            // counted the whole hit by then, and a hit that kills kills.
            Relic(register, 57970, SharedAgony, 54404, AgonyEnchant, new Trigger(TriggerType.TAKE_DAMAGE) {
                TriggerSource = TriggerSource.HERO, SingleTask = new CustomTask(Agony) });

            // #151 Heart of the Grove: At the end of your turn, if you control 4 or more minions, give them +1/+1.
            Relic(register, 54405, HeartOfTheGrove, 54406, GroveEnchant, new Trigger(TriggerType.TURN_END) {
                TriggerSource = TriggerSource.FRIENDLY, SingleTask = new CustomTask(Grove) });
            register(58056, GroveBuff, card => Enchantment(card, Effects.AttackHealth_N(1)));

            // Firekeeper's Idol's +1 Attack (DuelsPassives.SecondBatch).
            register(52933, FirekeeperBuff, card => Enchantment(card, Effects.Attack_N(1)));
        }

        // A relic whose effect is the power of its player enchantment (an aura, a trigger or both).
        private static void Relic(Action<int, string, Action<Card>> register, int dbf, string id, int enchantDbf, string enchant, Power power)
        {
            register(dbf, id, card => Passive(card, s => AttachToPlayer(s, enchant)));
            register(enchantDbf, enchant, card => PlayerEnchantment(card, power));
        }

        private static bool IsLackey(IPlayable p) => p.Card[GameTag.MARK_OF_EVIL] == 1;

        // The enemy with the lowest Health (the hero or a minion effects can see; a random one of the tied), or null.
        internal static ICharacter LowestHealthEnemy(Controller controller)
        {
            var enemies = new List<ICharacter> { controller.Opponent.Hero };
            enemies.AddRange(controller.Opponent.BoardZone.Interactable.Where(m => !m.ToBeDestroyed));
            enemies = enemies.Where(e => e.Health > 0).ToList();
            if (enemies.Count == 0) return null;
            int low = enemies.Min(e => e.Health);
            var lowest = enemies.Where(e => e.Health == low).ToList();
            return lowest[DungeonRunCards.Pick(controller.Game, lowest.Count)];
        }

        // A random enemy minion effects can see or the enemy hero, alive; null when none.
        private static ICharacter RandomEnemy(Controller controller)
        {
            var enemies = controller.Opponent.BoardZone.Interactable.Where(m => !m.ToBeDestroyed).Cast<ICharacter>()
                .Append(controller.Opponent.Hero).Where(c => !c.ToBeDestroyed && c.Health > 0).ToList();
            return enemies.Count == 0 ? null : enemies[DungeonRunCards.Pick(controller.Game, enemies.Count)];
        }

        // Firekeeper's Idol: a Flame Elemental with +1 Attack and Rush that can attack at once (RemixKit.GainRush).
        internal static void FirekeeperElemental(Game game, Controller controller, IEntity source, IPlayable target, TaskStack stack)
        {
            if (controller.BoardZone.IsFull) return;
            var elemental = (Minion)Entity.FromCard(controller, Cards.FromId("UNG_809t1"), new EntityData {
                [GameTag.CREATOR] = source.Id, [GameTag.DISPLAYED_CREATOR] = source.Id });
            Generic.SummonBlock(game, elemental, -1, source);
            if (elemental.Zone != controller.BoardZone || elemental.ToBeDestroyed) return;
            Generic.AddEnchantmentBlock(game, Cards.FromId(FirekeeperBuff), (IPlayable)source, elemental);
            RemixKit.GainRush(elemental);
        }

        private static void Portal(Game game, Controller controller, IEntity source, IPlayable target, TaskStack stack)
        {
            if (!(target is Spell spell)) return;
            DalaranHeistBosses.SummonRandomOfCost(game, controller, source, spell[GameTag.TAG_LAST_KNOWN_COST_IN_HAND], stack);
        }

        private static void Goods(Game game, Controller controller, IEntity source, IPlayable target, TaskStack stack)
        {
            var actor = (IPlayable)source;
            int played = actor[GameTag.TAG_SCRIPT_DATA_NUM_1] + 1;
            actor[GameTag.TAG_SCRIPT_DATA_NUM_1] = played % GoodsEvery;
            if (played < GoodsEvery || controller.Hero.ToBeDestroyed) return;
            ComplexTask.Create(new RandomCardTask(CardType.WEAPON, CardClass.INVALID), new WeaponTask())
                .Process(game, controller, source, null, new TaskStack());
        }

        private static void Together(Game game, Controller controller, IEntity source, IPlayable target, TaskStack stack)
        {
            if (!(target is Minion dead) || dead.Controller != controller) return;
            // The copy names the player enchantment as its creator: that is how a draw knows it.
            var copy = Entity.FromCard(controller, dead.Card, new EntityData { [GameTag.CREATOR] = source.Id });
            Generic.ShuffleIntoDeck(controller, source, copy);
        }

        private static void TogetherDrawn(Game game, Controller controller, IEntity source, IPlayable target, TaskStack stack)
        {
            if (target == null || target.Controller != controller || target[GameTag.CREATOR] != source.Id) return;
            if (Spend((IPlayable)source, TogetherDrawsPerTurn)) Generic.Draw(controller);
        }

        private static void Chalice(Game game, Controller controller, IEntity source, IPlayable target, TaskStack stack)
        {
            int unspent = controller.RemainingMana;
            var buff = Cards.FromId(ChaliceBuff);
            for (int i = 0; i < unspent; i++)
            {
                var minions = controller.BoardZone.Interactable.Where(m => !m.ToBeDestroyed).ToList();
                if (minions.Count == 0) return;
                Generic.AddEnchantmentBlock(game, buff, (IPlayable)source, minions[DungeonRunCards.Pick(game, minions.Count)]);
            }
        }

        private static void Desperate(Game game, Controller controller, IEntity source, IPlayable target, TaskStack stack)
        {
            var actor = (IPlayable)source;
            var hero = controller.Hero;
            if (actor[GameTag.TAG_SCRIPT_DATA_NUM_1] != 0 || hero.ToBeDestroyed || hero.Health <= 0 || hero.Health >= DesperateHealth) return;
            actor[GameTag.TAG_SCRIPT_DATA_NUM_1] = 1;
            new DestroyTask(EntityType.OP_MINIONS).Process(game, controller, source, null, stack);
        }

        // Explorer's Satchel (Generic.ChoicePick, a Discover that put its pick in the hand): a random other offer to the hand.
        internal static void Satchel(Controller controller, Choice choice, int chosen)
        {
            var actor = Actor(controller, SatchelEnchant);
            if (actor == null || choice.ChoiceAction != ChoiceAction.HAND || controller.HandZone.IsFull) return;
            var game = controller.Game;
            var others = choice.Choices.Where(id => id != chosen && game.IdEntityDic.ContainsKey(id)).ToList();
            if (others.Count == 0) return;
            var offer = game.IdEntityDic[others[DungeonRunCards.Pick(game, others.Count)]];
            var copy = Entity.FromCard(controller, offer.Card, new EntityData {
                [GameTag.CREATOR] = actor.Id, [GameTag.DISPLAYED_CREATOR] = actor.Id });
            Generic.AddHandPhase(controller, copy);
        }

        private static void Mirror(Game game, Controller controller, IEntity source, IPlayable target, TaskStack stack)
        {
            foreach (var minion in controller.BoardZone.Interactable.Where(m => !m.ToBeDestroyed).ToList())
            {
                if (controller.BoardZone.IsFull) return;
                if (minion.Zone != controller.BoardZone) continue;
                Generic.Copy(controller, source, minion, Zone.PLAY,
                    zonePosition: Math.Min(minion.ZonePosition + 1, controller.BoardZone.SlotCount), preserveBoardMinionState: true);
            }
        }

        private static void Grace(Game game, Controller controller, IEntity source, IPlayable target, TaskStack stack)
        {
            var heal = game.CurrentEventData;
            if (heal == null || heal.EventNumber <= 0 || heal.EventSource?.Controller != controller) return;
            var enemy = RandomEnemy(controller);
            if (enemy == null || !Spend((IPlayable)source, GracePerTurn)) return;
            Generic.DamageCharFunc((IPlayable)source, enemy, 2, false);
        }

        private static void Steal(Game game, Controller controller, IEntity source, IPlayable target, TaskStack stack)
        {
            var deck = controller.Opponent.DeckZone;
            if (deck.Count == 0 || controller.HandZone.IsFull) return;
            var card = deck[DungeonRunCards.Pick(game, deck.Count)].Card;
            Generic.AddHandPhase(controller, Entity.FromCard(controller, card, new EntityData {
                [GameTag.CREATOR] = source.Id, [GameTag.DISPLAYED_CREATOR] = source.Id }));
        }

        private static void Pact(Game game, Controller controller, IEntity source, IPlayable target, TaskStack stack)
        {
            if (!Spend((IPlayable)source, 1)) return;
            var actor = (IPlayable)source;
            if (!controller.Opponent.Hero.ToBeDestroyed) Generic.DamageCharFunc(actor, controller.Opponent.Hero, 2, false);
            if (!controller.Hero.ToBeDestroyed) HealingRules.Heal(actor, new ICharacter[] { controller.Hero }, 2);
        }

        private static void Rebuke(Game game, Controller controller, IEntity source, IPlayable target, TaskStack stack)
        {
            // (Character.GainArmor restores the event data before this runs: the amount is not known here.)
            var lowest = LowestHealthEnemy(controller);
            if (lowest == null || !Spend((IPlayable)source, RebukesPerTurn)) return;
            Generic.DamageCharFunc((IPlayable)source, lowest, 1, false);
        }

        private static void Agony(Game game, Controller controller, IEntity source, IPlayable target, TaskStack stack)
        {
            int amount = game.CurrentEventData?.EventNumber ?? 0;
            var hero = controller.Hero;
            if (game.CurrentPlayer != controller || amount <= 0 || hero.ToBeDestroyed || hero.Health <= 0) return;
            hero.TakeHeal((IPlayable)source, (amount + 1) / 2);
        }

        private static void Grove(Game game, Controller controller, IEntity source, IPlayable target, TaskStack stack)
        {
            var minions = controller.BoardZone.Interactable.Where(m => !m.ToBeDestroyed).ToList();
            if (minions.Count < GroveMinions) return;
            var buff = Cards.FromId(GroveBuff);
            foreach (var minion in minions) Generic.AddEnchantmentBlock(game, buff, (IPlayable)source, minion);
        }
    }
}
