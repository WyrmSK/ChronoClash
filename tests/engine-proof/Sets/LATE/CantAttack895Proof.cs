using System.Linq;
using System.Text.RegularExpressions;
using SabberStoneCore.Enums;
using SabberStoneCore.Model;
using SabberStoneCore.Model.Entities;
using static Core2026Proof;

// Remix 8.95 (the user: Crossroads Watch Post says it can't attack, and attacked for 7): every minion the engine plays whose text says
// a plain "Can't attack." holds the mark the engine reads (Card.CantAttack; the tag alone did nothing), or an aura of its own that gives it in play.
internal static partial class Remix2019Proof
{
    [GroupProof("remix-895-cant-attack")]
    private static void CantAttack895()
    {
        var says = Cards.All.Where(c => c.Type == CardType.MINION && c.Implemented && c.Text != null
            && Regex.IsMatch(Regex.Replace(c.Text, "<[^>]+>|\\[x\\]", " "), "(^|[.\\s])Can.t attack\\s*[.]", RegexOptions.IgnoreCase)).ToList();
        foreach (string id in new[] { "BAR_074", "BAR_075", "BAR_076", "EX1_045" }) Check(says.Any(c => c.Id == id), "895: " + id + " is read");
        var loose = says.Where(c => !c.CantAttack && c.Power?.Aura == null).Select(c => c.Id + " " + c.Name).ToList();
        Check(loose.Count == 0, "895: can attack though its text says no: " + string.Join(", ", loose));
        foreach (string id in new[] { "BAR_074", "BAR_075", "BAR_076" })
        {
            var game = Stage863();
            var post = (Minion)Entity.FromCard(game.Player1, Cards.FromId(id));
            SabberStoneCore.Actions.Generic.SummonBlock(game, post, -1, null);
            End(game); End(game);
            Check(post.Zone == game.Player1.BoardZone && !post.CanAttack, "895: " + id + " cannot attack");
            post.AttackDamage += 2;
            Check(!post.CanAttack, "895: " + id + " cannot attack with more Attack either");
            post.Silence();
            Check(post.CanAttack, "895: " + id + " attacks once silenced");
        }
        System.Console.WriteLine("remix 8.95: " + says.Count + " minions say they can't attack, and none can");
    }
}
