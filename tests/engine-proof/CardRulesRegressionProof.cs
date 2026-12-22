using System.Xml.Linq;
using SabberStoneCore.Actions;
using SabberStoneCore.Config;
using SabberStoneCore.Enchants;
using SabberStoneCore.Enums;
using SabberStoneCore.Model;
using SabberStoneCore.Model.Entities;
using SabberStoneCore.Tasks.PlayerTasks;
using static Core2026Proof;

internal static class CardRulesRegressionProof
{
    [GroupProof("card-rules-regression")]
    internal static void Run()
    {
        Renounce();
        Ransom();
        Mirror();
        MirrorImages();
        Console.WriteLine("PASS card rules regressions");
    }

    private static void Renounce()
    {
        foreach (bool mixed in new[] { false, true })
        {
            var game = HeraldProof.New(CardClass.DEATHKNIGHT);
            var p = game.Player1;
            var kept = Add(p, "CS2_182");
            if (mixed)
            {
                Add(p, "EX1_319");
                Add(p, "SCH_514");
                Entity.FromCard(p, Cards.FromId("EX1_319"), zone: p.DeckZone, zonePos: 2);
                Entity.FromCard(p, Cards.FromId("SCH_514"), zone: p.DeckZone, zonePos: 7);
            }
            var hand = p.HandZone.ToArray();
            var deck = p.DeckZone.ToArray();
            Play(game, p, "OG_118");
            var chosen = p.Hero.HeroPower.Card.Class;
            bool Replaced(IPlayable old, IPlayable card) => old.Zone == p.SetasideZone && old != card
                && CardClassRules.IsClassCard(card.Card, chosen) && card.Cost == Math.Max(0, card.Card.Cost - 1);
            Core2026Proof.Check(p.DeckZone.Count == deck.Length && deck.Select((old, i) => old.Card.Id is "EX1_319" or "SCH_514"
                ? Replaced(old, p.DeckZone[i]) : p.DeckZone[i] == old).All(ok => ok),
                "#577 preserve deck order and replace single- and dual-class Warlock cards");
            Core2026Proof.Check(p.HandZone[0] == kept && p.HandZone.Count == hand.Length
                && hand.Skip(1).Select((old, i) => Replaced(old, p.HandZone[i + 1])).All(ok => ok),
                "#577 replace consecutive single- and dual-class Warlock cards in hand");
        }
    }

    private static void Ransom()
    {
        foreach (var (brann, space) in new[] { (false, 10), (true, 10), (true, 1), (false, 0) })
        {
            var game = HeraldProof.New(CardClass.DRUID);
            var p = game.Player1;
            var other = p.Opponent;
            if (brann) Summon(p, "LOE_077");
            for (int i = 0; i < 10 - space; i++) Add(other, "CS2_182");
            var mine = p.DeckZone.ToArray();
            var theirs = other.DeckZone.ToArray();
            Play(game, p, "LOOT_541");
            Core2026Proof.Check(other.HandZone.Count(c => c.Card.Id == "LOOT_541t") == Math.Min(space, brann ? 2 : 1)
                && p.DeckZone.SequenceEqual(brann ? mine : theirs) && other.DeckZone.SequenceEqual(brann ? theirs : mine),
                $"#554 each swap gives one Ransom subject to hand capacity, Brann={brann}, space={space}");
        }
    }

    private static void Mirror()
    {
        var game = HeraldProof.New(CardClass.MAGE, opponent: CardClass.DRUID);
        var p = game.Player1;
        Play(game, p, "EX1_294");
        End(game);
        var claw = Add(p.Opponent, "EX1_165");
        Core2026Proof.Check(game.Process(p.Opponent.Options().OfType<PlayCardTask>().First(t => t.Source == claw && t.ChooseOne == 1)), "play Cat");
        var copy = p.BoardZone.Single();
        Core2026Proof.Check(copy.IsRush && p.Opponent.BoardZone.Single().AttackableByRush, "Mirror copies the Rush form");
        End(game);
        Core2026Proof.Check(p.Options().Any(t => t is MinionAttackTask && t.Source == copy && t.Target == p.Opponent.Hero),
            "#576 copied Cat can attack face next turn");
    }

    private static void MirrorImages()
    {
        var game = HeraldProof.New(CardClass.MAGE);
        var p = game.Player1;
        Summon(p, "CS2_122"); // Raid Leader gives the 0/2 tokens enough Attack to attack.
        Play(game, p, "CS2_027");
        Play(game, p, "EX1_277");
        End(game);
        End(game);
        var images = p.BoardZone.Where(m => m.Card.Id == "CS2_mirror").ToArray();
        Core2026Proof.Check(images.Length == 2 && images.All(m => p.Options().Any(t => t is MinionAttackTask
            && t.Source == m && t.Target == p.Opponent.Hero)), "#566 buffed Mirror Images can attack face after Arcane Missiles");
    }

}
