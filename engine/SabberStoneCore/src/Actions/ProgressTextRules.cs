using System;
using System.Collections.Concurrent;
using SabberStoneCore.Enums;
using SabberStoneCore.Model;

namespace SabberStoneCore.Actions
{
    /// <summary>
    /// "N left!" progress text (remix 8.11, from Merithra of the Dream: "the N left! doesn't go down"). A card printed as three
    /// whole-text variants, "...({0} left!)@...(Ready!)@..." (Broodwatcher, Merithra, Deathwing's Lackey and the rest), shows the
    /// first while its counter (TAG_SCRIPT_DATA_NUM_1, the amount left) is above 0, the second once it is 0, and the third, with
    /// no progress, in play. The client picks the variant by USE_ALTERNATE_CARD_TEXT (955); it never compares the number itself.
    /// </summary>
    public static class ProgressTextRules
    {
        private static readonly ConcurrentDictionary<string, bool> Shapes = new ConcurrentDictionary<string, bool>(StringComparer.Ordinal);

        /// <summary>The card's text is the three progress variants: counting, ready, and in play.</summary>
        public static bool HasReadyVariants(Card card) => card?.Text != null && Shapes.GetOrAdd(card.Id + "\u0001" + card.Text, _ =>
        {
            var variants = card.Text.Split('@');
            return variants.Length == 3 && variants[0].Contains("{0} left!") && variants[1].Contains("(Ready!)")
                && !variants[2].Contains("left!") && !variants[2].Contains("(Ready!)");
        });

        /// <summary>The variant to show for a card in a zone with this many left; any other card keeps <paramref name="current"/>.</summary>
        public static int Variant(Card card, Zone zone, int left, int current) =>
            !HasReadyVariants(card) ? current : zone == Zone.PLAY ? 2 : left <= 0 ? 1 : 0;
    }
}
