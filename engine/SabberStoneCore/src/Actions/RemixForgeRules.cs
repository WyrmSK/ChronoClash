using System;
using System.Linq;
using SabberStoneCore.Enums;
using SabberStoneCore.Kettle;
using SabberStoneCore.Model;
using SabberStoneCore.Model.Entities;

namespace SabberStoneCore.Actions
{
    // TITANS Forge: dragging a card with FORGE onto the deck pays its deck-action cost and turns it, in hand, into the
    // card its FORGES_INTO tag names. It is the same gesture as Trade, so TradeCardTask carries both.
    public static class RemixForgeRules
    {
        public const GameTag Forge = (GameTag)2785;
        private const GameTag ForgesInto = (GameTag)3074;
        private const int MeltedMaker = 97853; // TTN_729: After you Forge a card, get a copy of it.

        internal static Card Form(IPlayable card) =>
            card != null && card.Card.Tags.TryGetValue(Forge, out int forge) && forge == 1
            && card.Card.Tags.TryGetValue(ForgesInto, out int into) ? Cards.FromAssetId(into) : null;

        public static bool CanForge(IPlayable card) => Form(card) != null;

        internal static void Apply(Controller controller, IPlayable source, int cost)
        {
            var game = controller.Game;
            var form = Form(source);
            if (game.History)
                game.PowerHistory.Add(PowerHistoryBuilder.BlockStart(BlockType.DECK_ACTION, source.Id, "", 0, 0));
            int temporary = Math.Min(controller.TemporaryMana, cost);
            controller.TemporaryMana -= temporary;
            controller.UsedMana += cost - temporary;
            controller.TotalManaSpentThisGame += cost;
            game.Facts.Paid(controller, source, cost, action: HistoryPaymentKind.Trade); // recorded as the trade gesture it is
            // A card that can be Forged endlessly is already its own forged form: each further Forge discounts it.
            IPlayable forged = source;
            if (source.Card.IsSameCardAs(form))
                Generic.AddEnchantmentBlock(game, Cards.FromAssetId(97727), source, source);
            else
                forged = Generic.ChangeEntityBlock.Invoke(controller, source, form, false);
            QuestRules.SettleHandCountChanges(controller);
            foreach (var maker in controller.BoardZone.Interactable.Where(m => m.Card.IsSameCardAs(Cards.FromAssetId(MeltedMaker)) && !m.IsSilenced).ToArray())
                if (!controller.HandZone.IsFull) Generic.Copy(controller, maker, forged, Zone.HAND);
            game.DeathProcessingAndAuraUpdate();
            if (game.History)
                game.PowerHistory.Add(PowerHistoryBuilder.BlockEnd());
        }
    }
}
