using System.Linq;
using SabberStoneCore.Enums;
using SabberStoneCore.Model.Entities;

namespace SabberStoneCore.Actions
{
    /// <summary>
    /// Keyword conditions that a card's effect and its hand glow (Model.PoweredUp) both ask, so the two never disagree. The
    /// card sets call these, not a check of their own (AGENTS.md: shared helpers).
    /// </summary>
    public static class KeywordRules
    {
        /// <summary>The client's marks: FINALE (1 on the card), MANATHIRST (the card's number of Mana Crystals), QUICKDRAW.</summary>
        public const GameTag FinaleTag = (GameTag)2820, ManathirstTag = (GameTag)2498, QuickdrawTag = (GameTag)2905;

        /// <summary>
        /// Finale: the card's play spends the last of the player's Mana, temporary Mana included. An effect asks after paying
        /// (<paramref name="cost"/> 0: no Mana left); the hand glow asks with the card's current Cost still to pay.
        /// </summary>
        public static bool Finale(Controller me, int cost = 0) => me.RemainingMana - cost == 0;

        /// <summary>Manathirst (N): the player has at least N Mana Crystals.</summary>
        public static bool Manathirst(Controller me, int crystals) => me.BaseMana >= crystals;

        /// <summary>Quickdraw: the card is played (or held) the turn it reached the hand.</summary>
        public static bool Quickdraw(IEntity card)
        {
            var query = card.Game.HistoryFacts.Query;
            return query.HandEntries(query.ThisTurn).Any(f => f.EntityId == card.Id);
        }
    }
}
