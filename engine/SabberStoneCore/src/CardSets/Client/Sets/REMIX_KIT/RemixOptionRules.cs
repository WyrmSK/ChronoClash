using SabberStoneCore.Model;

namespace SabberStoneCore.Actions
{
    // Choose One cards of the remix whose options are not numbered "a" and "b"; ChooseOneOptions asks here.
    internal static class RemixOptionRules
    {
        internal static Card[] Options(Card parent) => parent.Id switch
        {
            // Rising Winds and its Twinspell copy.
            "YOD_001" or "YOD_001ts" => new[] { Cards.FromId("YOD_001b"), Cards.FromId("YOD_001c") },
            // Boomkin.
            "ONY_018" => new[] { Cards.FromId("ONY_018t"), Cards.FromId("ONY_018t2") },
            // Lifebinder's Gift.
            "TTN_955" => new[] { Cards.FromId("TTN_955A"), Cards.FromId("TTN_955B") },
            // Dragon Tales.
            "WW_821" => new[] { Cards.FromId("WW_821t1"), Cards.FromId("WW_821t2") },
            // The Mini Chia Drake shares its original's two options.
            "TOY_801t" => new[] { Cards.FromId("TOY_801a"), Cards.FromId("TOY_801b") },
            // Dig up from the deck: a spell or a minion.
            "REV_311" => new[] { Cards.FromId("REV_311t"), Cards.FromId("REV_311t2") },
            // The Call of the Deep, as its Core printing.
            "TSC_650" => new[] { Cards.FromId("TSC_650a"), Cards.FromId("TSC_650d") },
            // Guff's Nurture.
            "AV_205p" => new[] { Cards.FromId("AV_205a"), Cards.FromId("AV_205pb") },
            // Rhythm and Roots.
            "ETC_387" => new[] { Cards.FromId("ETC_387b"), Cards.FromId("ETC_387c") },
            _ => null
        };
    }
}
