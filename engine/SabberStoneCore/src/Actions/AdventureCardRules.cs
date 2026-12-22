using System.Text.RegularExpressions;
using SabberStoneCore.Enums;
using SabberStoneCore.Model;

namespace SabberStoneCore.Actions
{
    // remix 8.45: a card that only an adventure boss plays (Netherspite's Empowerment KARA_08_04, a Dungeon Run boss card) is not
    // something the player's hand can draw: the client shows it with blank art there. The rule: an effect that copies a card of
    // the opponent's (Crystalline Oracle, Thoughtsteal, Mind Vision, Psychic Conjurer ...) never picks one; bosses keep them.
    public static class AdventureCardRules
    {
        private static readonly Regex AdventureId = new Regex(
            @"^(KARA_\d\d_|NAX\d+h?_|NAXM_|BRMA\d+|BRMC_|LOEA\d+|LOEA_|ICCA\d+|LOOTA_|DALA_|ULDA_|TRLA_|GILA_|BOTA_|DRGA_|BTA_|YODA_|PVPDR_|TB_|FB_|TUTR_)|_BOSS_",
            RegexOptions.Compiled);

        /// <summary>A non-collectible card of an adventure (boss) mission.</summary>
        public static bool BossOnly(Card card) =>
            card != null && !card.Collectible && card.Type != CardType.ENCHANTMENT && AdventureId.IsMatch(card.Id);
    }
}
