using System;
using System.Collections.Generic;
using SabberStoneCore.Enums;
using SabberStoneCore.Model;
using SabberStoneCore.Model.Entities;

namespace SabberStoneCore.Actions
{
    /// <summary>Cards that stay in the hand when played (Infinite Banana, Vision of Darkness). One rule: a play from the hand gives
    /// back one fresh card, in the slot the played one left, however often its text repeats. Call the Threshfleet! takes the same slot
    /// but is the same card coming back (Generic.RetireResolvedSpell). A cast that did not come from the
    /// hand has no slot to go back to, and a countered one never reaches its text.</summary>
    public static class StayInHandRules
    {
        // On the played card while its play lasts: its id, what it was, and its slot + 1. The id keeps a copy made with its raw
        // tags from claiming the slot. Private (HandHistoryRules.IsInternalTag): it never reaches the client.
        internal const GameTag Left = (GameTag)33345;
        private const int SlotMask = 63, WasTemporary = 64, WasGhostly = 128, IdShift = 8;

        // A list: a card's identity is settled only once every card is loaded, so it is compared when a card is played.
        private static readonly List<Card> Staying = new List<Card>();
        internal static void Declare(Card card) => Staying.Add(card);

        private static bool Stays(Card card)
        {
            foreach (var staying in Staying) if (card.IsSameCardAs(staying)) return true;
            return false;
        }

        internal static void Capture(IPlayable played)
        {
            if (!Stays(played.Card)) return;
            played[Left] = played.Id << IdShift | (TemporaryRules.IsTemporary(played) ? WasTemporary : 0)
                | (played[GameTag.GHOSTLY] == 1 ? WasGhostly : 0) | played.ZonePosition + 1;
        }

        /// <summary>The "stays in hand" part of the card's text. The new card is a fresh one (a one-off discount was spent on the
        /// play) that keeps the run's version of the card, and leaves at the end of the turn if the played one would have.</summary>
        internal static void Return(Controller c, IPlayable played)
        {
            int left = played[Left];
            if (left >> IdShift != played.Id) return;
            Finish(played);
            var tags = new EntityData { [GameTag.DISPLAYED_CREATOR] = played.Id };
            bool ghostly = (left & WasGhostly) != 0;
            if (ghostly) tags[GameTag.GHOSTLY] = 1;
            var card = Entity.FromCard(c, played.Card, tags);
            // A hand its own effects filled meanwhile has no room: the card is lost, as any other.
            if (!Generic.AddToHand(c, card, Math.Min((left & SlotMask) - 1, c.HandZone.Count))) return;
            if (ghostly) c.Game.GhostlyCards.Add(card.Id);
            if ((left & WasTemporary) != 0) TemporaryRules.Make(card);
        }

        /// <summary>The hand slot (from 0) the played card left, once; -1, the right end, for one that was not played from the hand.</summary>
        internal static int TakeSlot(IPlayable played)
        {
            int left = played[Left];
            Finish(played);
            return left >> IdShift == played.Id ? Math.Min((left & SlotMask) - 1, played.Controller.HandZone.Count) : -1;
        }

        internal static void Finish(IPlayable played)
        {
            if (played[Left] != 0) played.NativeTags.Remove(Left);
        }
    }
}
