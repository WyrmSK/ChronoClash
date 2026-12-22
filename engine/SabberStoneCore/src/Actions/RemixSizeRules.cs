using SabberStoneCore.Enums;
using SabberStoneCore.Model;
using SabberStoneCore.Model.Entities;

namespace SabberStoneCore.Actions
{
    // Whizbang's Workshop: playing a Miniaturize card gives a 1-Cost 1/1 copy of it, a Gigantify card an 8-Cost 8/8 one.
    // The copies are their own definitions, the card's id plus a "t" suffix, told apart by the MINI or GIANT tag.
    internal static class RemixSizeRules
    {
        private const GameTag Miniaturize = (GameTag)3318, Mini = (GameTag)3319, Gigantify = (GameTag)3399, Giant = (GameTag)3400;
        private static readonly string[] Suffixes = { "t", "t1", "t2" };

        internal static void OnPlayed(IPlayable played)
        {
            var card = played.Card;
            if (card.Tags.TryGetValue(Miniaturize, out int small) && small == 1) Give(played, Mini);
            if (card.Tags.TryGetValue(Gigantify, out int big) && big == 1) Give(played, Giant);
        }

        private static void Give(IPlayable played, GameTag form)
        {
            var me = played.Controller;
            foreach (var suffix in Suffixes)
            {
                var copy = Cards.Find(played.Card.Id + suffix);
                if (copy == null || !copy.Tags.TryGetValue(form, out int is_) || is_ != 1) continue;
                if (!me.HandZone.IsFull)
                    Generic.AddHandPhase.Invoke(me, Entity.FromCard(me, copy,
                        new EntityData { { GameTag.DISPLAYED_CREATOR, played.Id } }));
                return;
            }
        }
    }
}
