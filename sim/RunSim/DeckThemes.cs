using System.Collections.Generic;
using System.Linq;

namespace RunSim
{
    // The themes the greedy policy follows (ChoicePolicy), and which cards fit them. A card fits from what the engine knows of
    // it (IRunAffixCards): its type, printed cost, printed keywords (RunAffixes.Native, the shared helper) and English rules
    // text. Until remix 8.37 this was RunRelicThemes, the relic sets' "favor"; the sets are gone and only the simulator uses it.
    internal static class DeckThemes
    {
        public const string Minions = "minions", Spells = "spells", BattlecryDeathrattle = "battlecry-deathrattle",
            HeroPower = "hero-power", Cheap = "cheap", Defense = "defense";
        public static readonly IReadOnlyList<string> Known = new[] { Minions, Spells, BattlecryDeathrattle, HeroPower, Cheap, Defense };
        // The cost a Cheap card has at most.
        public const int CheapCost = 2;

        private static readonly System.Text.RegularExpressions.Regex Markup = new System.Text.RegularExpressions.Regex("<[^>]*>|[\\[\\]$#@]");
        private static readonly System.Text.RegularExpressions.Regex HeroPowerText =
            new System.Text.RegularExpressions.Regex("\\bhero power\\b|\\binspire\\b", System.Text.RegularExpressions.RegexOptions.IgnoreCase);
        // Armor, or healing ("Restore", "heal", "heals", "healed", "healing"; never "Health").
        private static readonly System.Text.RegularExpressions.Regex DefenseText =
            new System.Text.RegularExpressions.Regex("\\barmor\\b|\\brestores?\\b|\\bheal(s|ed|ing)?\\b", System.Text.RegularExpressions.RegexOptions.IgnoreCase);

        // Whether the card fits the theme: minions; spells; a printed Battlecry or Deathrattle; Inspire or a text that names the
        // Hero Power; a printed cost of 2 or less; Taunt, Lifesteal, Armor or healing. An unknown card fits nothing.
        public static bool Fits(IRunAffixCards cards, string cardId, string theme)
        {
            string type = cards?.TypeOf(cardId);
            if (type == null) return false;
            switch (theme)
            {
                case Minions: return type == "MINION";
                case Spells: return type == "SPELL";
                case Cheap: return cards.CostOf(cardId) <= CheapCost;
                case BattlecryDeathrattle:
                {
                    var native = cards.Native(cardId);
                    return native.Contains("battlecry-discover") || native.Contains("deathrattle-copy");
                }
                case HeroPower: return HeroPowerText.IsMatch(Text(cards, cardId));
                case Defense:
                {
                    var native = cards.Native(cardId);
                    return native.Contains("taunt") || native.Contains("lifesteal") || DefenseText.IsMatch(Text(cards, cardId));
                }
                default: return false;
            }
        }

        private static string Text(IRunAffixCards cards, string cardId) => Markup.Replace(cards.TextOf(cardId) ?? "", " ");
    }
}
