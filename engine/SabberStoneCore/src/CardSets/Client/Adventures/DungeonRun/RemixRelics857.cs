using System;
using System.Collections.Generic;
using System.Linq;
using SabberStoneCore.Actions;
using SabberStoneCore.Auras;
using SabberStoneCore.Conditions;
using SabberStoneCore.Enchants;
using SabberStoneCore.Enums;
using SabberStoneCore.Loader;
using SabberStoneCore.Model;
using SabberStoneCore.Model.Entities;
using SabberStoneCore.Tasks;
using SabberStoneCore.Tasks.SimpleTasks;
using SabberStoneCore.Triggers;
using static SabberStoneCore.CardSets.Client.Adventures.DungeonRun.DalaranHeistTreasures;
using static SabberStoneCore.CardSets.Client.Adventures.DungeonRun.DungeonRunTreasures;

namespace SabberStoneCore.CardSets.Client.Adventures.DungeonRun
{
    // The remix 8.57 relics (remix/treasures/remix-treasures.md): one passive treasure each for Elementals, Totems, Undead, Mechs
    // and Starships. Built as the 8.4 and 8.44 relics are; the faces are Duels cards no run plays (code cards, RemixCodeCards)
    // and one Dalaran Heist treasure, picked for their art.
    internal static partial class RemixTreasures
    {
        // Face ids, by the list number (relics.json).
        internal const string ElementalMomentum = "PVPDR_AV_Neutralt8", CircleOfTotems = "PVPDR_AV_Passive31",
            RestlessBones = "PVPDR_REV_Passive4", SalvageKit = "PVPDR_TSC_Passive3", StarshipHangar = "DALA_716";

        // The 8.57 passive relics, in list order (#158 to #162).
        public static readonly IReadOnlyList<string> RelicIds857 = new[] { ElementalMomentum, CircleOfTotems, RestlessBones, SalvageKit, StarshipHangar };

        internal const int CircleTotems = 2;

        // Restless Bones' token (Grim Necromancer's 1/1 Skeleton) and Salvage Kit's cards.
        internal const string BonesSkeleton = "ICC_026t";
        internal static readonly string[] SpareParts = { "PART_001", "PART_002", "PART_003", "PART_004", "PART_005", "PART_006", "PART_007" };

        private const string MomentumEnchant = "PVPDR_AV_Neutralp5e1", CircleEnchant = "PVPDR_AV_Passive31e1", CircleBuff = "ULDA_BOSS_39me",
            BonesEnchant = "PVPDR_REV_Passive4e", SalvageEnchant = "PVPDR_TSC_Passive3e1", HangarEnchant = "ULDA_102e";

        private static void ApplyRelics857(Action<int, string, Action<Card>> register)
        {
            // #158 Elemental Momentum: If you played an Elemental last turn, your first Elemental each turn costs (2) less.
            Relic(register, RemixCodeCards.AssetId(ElementalMomentum), ElementalMomentum, RemixCodeCards.AssetId(MomentumEnchant), MomentumEnchant, new Power {
                Aura = new Aura(AuraType.HAND, Effects.ReduceCost(2)) { Restless = true,
                    Condition = new SelfCondition(p => p is Minion && p.Card.IsRace(Race.ELEMENTAL) && p.Controller.NumElementalsPlayedLastTurn > 0
                        && !p.Controller.CardsPlayedThisTurn.Any(c => c.Type == CardType.MINION && c.IsRace(Race.ELEMENTAL))) } });

            // #159 Circle of Totems: At the end of your turn, if you control 2 or more Totems, give your Totems +1/+1.
            Relic(register, RemixCodeCards.AssetId(CircleOfTotems), CircleOfTotems, RemixCodeCards.AssetId(CircleEnchant), CircleEnchant, new Trigger(TriggerType.TURN_END) {
                TriggerSource = TriggerSource.FRIENDLY, SingleTask = new CustomTask(Circle) });
            register(56181, CircleBuff, card => Enchantment(card, Effects.AttackHealth_N(1)));

            // #160 Restless Bones: The first time a friendly Undead dies each turn, summon a 1/1 Skeleton with Taunt. The Skeleton
            // is Undead too; FirstDeath keeps the chain to one a round.
            Relic(register, RemixCodeCards.AssetId(RestlessBones), RestlessBones, RemixCodeCards.AssetId(BonesEnchant), BonesEnchant,
                FirstDeath(BonesEnchant, Race.UNDEAD, (game, controller, source) => {
                    if (controller.BoardZone.IsFull) return;
                    var skeleton = (Minion)Entity.FromCard(controller, Cards.FromId(BonesSkeleton), new EntityData {
                        [GameTag.CREATOR] = source.Id, [GameTag.DISPLAYED_CREATOR] = source.Id });
                    skeleton.HasTaunt = true;
                    Generic.SummonBlock(game, skeleton, -1, source);
                }));

            // #161 Salvage Kit: The first time a friendly Mech dies each turn, add a random Spare Part to your hand.
            Relic(register, RemixCodeCards.AssetId(SalvageKit), SalvageKit, RemixCodeCards.AssetId(SalvageEnchant), SalvageEnchant,
                FirstDeath(SalvageEnchant, Race.MECHANICAL, (game, controller, source) => {
                    if (controller.HandZone.IsFull) return;
                    Generic.AddHandPhase(controller, Entity.FromCard(controller, Cards.FromId(SpareParts[DungeonRunCards.Pick(game, SpareParts.Length)]),
                        new EntityData { [GameTag.CREATOR] = source.Id, [GameTag.DISPLAYED_CREATOR] = source.Id }));
                }));

            // #162 Starship Hangar: Your Starship costs (1) less to launch for each piece in it (StarshipRules.Cost, never below 0).
            register(54021, StarshipHangar, card => Passive(card, s => {
                AttachToPlayer(s, HangarEnchant);
                s.Controller[StarshipRules.PieceDiscount] = 1;
            }));
            register(57829, HangarEnchant, card => PlayerEnchantment(card, new Power()));
        }

        // "The first time a friendly [race] dies each turn": once from the start of one of the owner's turns to the next, so a
        // death in the opponent's turn counts for the turn the owner had before it.
        private static Trigger FirstDeath(string enchant, Race race, Action<Game, Controller, IPlayable> act) => FirstDeath(enchant, m => m.IsRace(race), act);

        private static Trigger FirstDeath(string enchant, Func<Minion, bool> kind, Action<Game, Controller, IPlayable> act) => new Trigger(TriggerType.DEATH) {
            TriggerSource = TriggerSource.MINIONS,
            Condition = new SelfCondition(p => p is Minion m && kind(m) && Actor(m.Controller, enchant) is IPlayable actor && !DeathSpent(actor)),
            SingleTask = new CustomTask((game, controller, source, target, stack) => {
                var actor = (IPlayable)source;
                if (DeathSpent(actor)) return;
                actor[GameTag.TAG_SCRIPT_DATA_NUM_2] = game.Turn;
                act(game, controller, actor);
            }) };

        // NUM_2: the turn (Game.Turn) of the last death that counted; 0 for none.
        private static bool DeathSpent(IPlayable actor)
        {
            int last = actor[GameTag.TAG_SCRIPT_DATA_NUM_2], turn = actor.Game.Turn;
            return last != 0 && last >= (actor.Game.CurrentPlayer == actor.Controller ? turn : turn - 1);
        }

        private static void Circle(Game game, Controller controller, IEntity source, IPlayable target, TaskStack stack)
        {
            var totems = controller.BoardZone.Interactable.Where(m => !m.ToBeDestroyed && m.IsRace(Race.TOTEM)).ToList();
            if (totems.Count < CircleTotems) return;
            var buff = Cards.FromId(CircleBuff);
            foreach (var totem in totems) Generic.AddEnchantmentBlock(game, buff, (IPlayable)source, totem);
        }
    }
}
