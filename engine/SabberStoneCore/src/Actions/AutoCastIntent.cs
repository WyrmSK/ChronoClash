using System.Linq;
using System.Text.RegularExpressions;
using SabberStoneCore.Model;
using SabberStoneCore.Model.Entities;

namespace SabberStoneCore.Actions
{
    /// <summary>
    /// remix 8.44 (Arcane Rain): which side an automatic cast aims at, read from the spell's text. A spell that hurts or takes
    /// what it targets (damage, destroy, silence, freeze, transform, steal, stat loss) aims at an enemy; one that helps it
    /// (a buff, a keyword, healing) aims at a friend. Unknown: no side, the plain random target. Only casts that ask for it
    /// (AutoPlayRules.Play with targetByIntent) use it; every other random cast stays fully random.
    /// </summary>
    public static class AutoCastIntent
    {
        public const int Enemy = -1, None = 0, Friendly = 1;

        private static readonly Regex Markup = new Regex(@"<[^>]+>|\[x\]|\$|#", RegexOptions.Compiled);
        private static readonly Regex Harmful = new Regex(
            @"\bdeal\b|\bdamage\b|\bdestroy\b|\bsilence\b|\bfreeze\b|\bfrozen\b|\btransform\b|\btake control\b|\bsteal\b"
            + @"|-\d+ (attack|health)\b|-\d+/-\d+|\b(set|change)\b[^.]*\b(attack|health)\b[^.]*\bto\b|\bcan't attack\b",
            RegexOptions.Compiled | RegexOptions.IgnoreCase);
        private static readonly Regex Helpful = new Regex(
            @"\brestore\b|\bheal\b|\+\d+|\bgive\b[^.]*\b(taunt|divine shield|windfury|rush|charge|lifesteal|stealth|reborn|poisonous|immune|elusive|spell damage)\b",
            RegexOptions.Compiled | RegexOptions.IgnoreCase);

        /// <summary>Enemy, Friendly or None for the card's text (a harmful word wins over a helpful one).</summary>
        public static int Of(Card card)
        {
            string text = card?.Text;
            if (string.IsNullOrEmpty(text)) return None;
            text = Markup.Replace(text, "");
            if (Harmful.IsMatch(text)) return Enemy;
            if (Helpful.IsMatch(text)) return Friendly;
            return None;
        }

        /// <summary>The legal targets on the intent's side; all of them when the intent is None or that side has none.</summary>
        internal static ICharacter[] Narrow(ICharacter[] legal, Controller caster, Card card)
        {
            int intent = Of(card);
            if (intent == None || legal.Length == 0) return legal;
            var side = legal.Where(t => intent == Enemy ? t.Controller != caster : t.Controller == caster).ToArray();
            return side.Length != 0 ? side : legal;
        }
    }
}
