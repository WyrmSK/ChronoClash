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

namespace SabberStoneCore.CardSets.Client.Adventures.DungeonRun
{
    // The Demon Hunter and Death Knight relics (the user, 19/12): one for each of the two classes' archetypes. Fel, Freeze and the
    // small Undead have theirs already (Corrupted Felstone, Coldsnap, Restless Bones), shared in relics.json. The faces are client
    // cards no run plays, picked for their art.
    internal static partial class RemixTreasures
    {
        internal const string TwinGlaives = "BAR_891t", ExilesFocus = "TOY_400t8", DemonGate = "KARA_07_06heroic", SoulCage = "RLK_214t",
            IllidariBanner = "TOY_400t3", OpenGraves = "ICCA01_004", CrimsonVigor = "ICCA01_003", GraveWhispers = "ICCA08_022", ScourgeColossus = "ICCA08_023";

        // In list order (#170 to #178).
        public static readonly IReadOnlyList<string> RelicIdsDhDk = new[] {
            TwinGlaives, ExilesFocus, DemonGate, SoulCage, IllidariBanner, OpenGraves, CrimsonVigor, GraveWhispers, ScourgeColossus };

        private const string GlaivesEnchant = "DALA_BOSS_07e", FocusEnchant = "DALA_BOSS_44ex", FocusDiscount = "SW_037e", GateEnchant = "DALA_BOSS_62e",
            CageEnchant = "DALA_BOSS_62ex", BannerEnchant = "DALA_BOSS_52ex", BannerBuff = "LOOTA_828e3", GravesEnchant = "ICCA08_023e",
            VigorEnchant = "KARA_06_01e", VigorBuff = "REV_933e2", WhispersEnchant = "ICCA08_022e", ColossusEnchant = "ICCA08_022e2";

        internal const int BigMinionCost = 5, GateDiscount = 2, CageDamage = 2;

        // Scourge Colossus' token: a 2/2 Undead with Taunt (Menacing Zombie).
        internal const string ColossusToken = "RLK_118t3";

        private static void ApplyRelicsDhDk(Action<int, string, Action<Card>> register)
        {
            // #170 Twin Glaives: Your hero's attacks also damage the minions next to the target (CombatRules.CleaveTargets). On the
            // player, so a hero that replaces this one keeps it.
            register(63683, TwinGlaives, card => Passive(card, s => {
                AttachToPlayer(s, GlaivesEnchant);
                s.Controller[CombatRules.Cleave] = 1;
            }));
            register(55319, GlaivesEnchant, card => PlayerEnchantment(card, new Power()));

            // #171 Exile's Focus: After you play a card with its Outcast active, the card at the other end of your hand costs (1) less.
            // The end it was played from is noted as it leaves the hand (NoteOutcast); the hand is read after its effect, so a card it
            // drew can be the one.
            Relic(register, 102335, ExilesFocus, 56024, FocusEnchant, new Trigger(TriggerType.AFTER_PLAY_CARD) {
                TriggerSource = TriggerSource.FRIENDLY,
                Condition = new SelfCondition(p => Actor(p.Controller, FocusEnchant) is IPlayable actor && actor[GameTag.TAG_SCRIPT_DATA_NUM_1] / 2 == p.Id),
                SingleTask = new CustomTask((game, controller, source, target, stack) => {
                    var actor = (IPlayable)source;
                    bool fromLeft = actor[GameTag.TAG_SCRIPT_DATA_NUM_1] % 2 == 1;
                    actor[GameTag.TAG_SCRIPT_DATA_NUM_1] = 0;
                    var hand = controller.HandZone;
                    if (hand.Count > 0) Generic.AddEnchantmentBlock(game, Cards.FromId(FocusDiscount), actor, hand[fromLeft ? hand.Count - 1 : 0]);
                }) });
            register(64378, FocusDiscount, card => Enchantment(card, Effects.ReduceCost(1)));

            // #172 Demon Gate: The first Demon you play each turn that costs (5) or more costs (2) less (the Cost printed on the card).
            Relic(register, 40306, DemonGate, 54382, GateEnchant, new Power {
                Aura = new Aura(AuraType.HAND, Effects.ReduceCost(GateDiscount)) { Restless = true,
                    Condition = new SelfCondition(p => p is Minion && BigDemon(p.Card) && !p.Controller.CardsPlayedThisTurn.Any(BigDemon)) } });

            // #173 Soul Cage: Whenever a friendly Deathrattle minion dies, deal 2 damage to a random enemy.
            Relic(register, 84246, SoulCage, 57054, CageEnchant, new Trigger(TriggerType.DEATH) {
                TriggerSource = TriggerSource.MINIONS, Condition = new SelfCondition(p => p is Minion m && m.HasDeathrattle),
                SingleTask = new CustomTask((game, controller, source, target, stack) => {
                    if (RandomEnemy(controller) is ICharacter enemy) Generic.DamageCharFunc((IPlayable)source, enemy, CageDamage, false);
                }) });

            // #174 Illidari Banner: Minions you summon without playing them from your hand have +1/+1 (Summoned: tokens, copies, ones
            // put into play and ones back from Reborn).
            Relic(register, 102323, IllidariBanner, 56031, BannerEnchant, new Trigger(TriggerType.AFTER_SUMMON) {
                TriggerSource = TriggerSource.MINIONS, Condition = new SelfCondition(Summoned),
                SingleTask = new CustomTask((game, controller, source, target, stack) => {
                    if (target is Minion m && m.Zone == controller.BoardZone && !m.ToBeDestroyed)
                        Generic.AddEnchantmentBlock(game, Cards.FromId(BannerBuff), (IPlayable)source, m);
                }) });
            register(49500, BannerBuff, card => Enchantment(card, Effects.AttackHealth_N(1)));

            // #175 Open Graves: Your minions leave an extra Corpse (CorpseRules.RecordDeath).
            register(45345, OpenGraves, card => Passive(card, s => AttachToPlayer(s, GravesEnchant)));
            register(45653, GravesEnchant, card => PlayerEnchantment(card, new Power()));

            // #176 Crimson Vigor: The first time your hero is healed each turn, give a random friendly minion +2/+2. A heal with no
            // minion to take it does not use the turn's one.
            Relic(register, 45337, CrimsonVigor, 40258, VigorEnchant, new Trigger(TriggerType.HEAL) {
                TriggerSource = TriggerSource.HERO, SingleTask = new CustomTask((game, controller, source, target, stack) => {
                    var minions = controller.BoardZone.Interactable.Where(m => !m.ToBeDestroyed).ToList();
                    if (!(game.CurrentEventData?.EventNumber > 0) || minions.Count == 0 || !Spend((IPlayable)source, 1)) return;
                    Generic.AddEnchantmentBlock(game, Cards.FromId(VigorBuff), (IPlayable)source, minions[DungeonRunCards.Pick(game, minions.Count)]);
                }) });
            register(83538, VigorBuff, card => Enchantment(card, Effects.AttackHealth_N(2)));

            // #177 Grave Whispers: The first time a friendly Deathrattle minion dies each turn, draw a card (FirstDeath: renewed on your
            // turn, like Restless Bones).
            Relic(register, 45647, GraveWhispers, 45646, WhispersEnchant,
                FirstDeath(WhispersEnchant, m => m.HasDeathrattle, (game, controller, source) => Generic.Draw(controller)));

            // #178 Scourge Colossus: After you play an Undead that costs (5) or more, summon a 2/2 Undead with Taunt.
            Relic(register, 45654, ScourgeColossus, 46459, ColossusEnchant, new Trigger(TriggerType.AFTER_PLAY_MINION) {
                TriggerSource = TriggerSource.FRIENDLY, Condition = new SelfCondition(p => p.Card.Cost >= BigMinionCost && p.Card.IsRace(Race.UNDEAD)),
                SingleTask = new CustomTask((game, controller, source, target, stack) => {
                    if (controller.BoardZone.IsFull) return;
                    Generic.SummonBlock(game, (Minion)Entity.FromCard(controller, Cards.FromId(ColossusToken), new EntityData {
                        [GameTag.CREATOR] = source.Id, [GameTag.DISPLAYED_CREATOR] = source.Id }), -1, source);
                }) });
        }

        private static bool BigDemon(Card card) => card.Type == CardType.MINION && card.Cost >= BigMinionCost && card.IsRace(Race.DEMON);

        /// <summary>Exile's Focus: an Outcast card leaves the hand from one of its ends. Kept on the relic's enchantment: the card's id
        /// twice, and one more for the left end.</summary>
        internal static void NoteOutcast(IPlayable source)
        {
            if (Actor(source.Controller, FocusEnchant) is IPlayable actor)
                actor[GameTag.TAG_SCRIPT_DATA_NUM_1] = 2 * source.Id + (source.ZonePosition == 0 ? 1 : 0);
        }

        /// <summary>Open Graves: one more Corpse for each of the player's minions that dies.</summary>
        internal static int ExtraCorpses(Controller controller) => Actor(controller, GravesEnchant) != null ? 1 : 0;
    }
}
