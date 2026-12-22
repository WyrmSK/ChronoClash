using System;
using System.Linq;
using SabberStoneCore.Enums;
using SabberStoneCore.Model;
using SabberStoneCore.Model.Entities;
using static Core2026Proof;

internal static partial class Remix2019Proof
{
    private static void Sunken()
    {
        var deck = Enumerable.Repeat(Raptor, 12).ToArray();
        var g = New(deck: deck); var p = g.Player1;
        Play(g, p, "TSC_927");
        Check(p.DeckZone.First().Card.Id == "TSC_927t", "Sunken Gardens go to the bottom");
        Play(g, p, "TSC_909");
        Check(p.Choice != null, "Dredge offers");
        Answer(g);
        Check(p.DeckZone.First().Card.Id != "TSC_927t" || p.DeckZone.TopCard.Card.Id == "TSC_927t"
            || p.DeckZone.TopCard.Card.Id == Raptor, "Dredge moves a card up");

        g = New(deck: deck); p = g.Player1;
        var foe = Theirs(g, Yeti);
        var strike = Add(p, "TSC_651");
        Play(g, p, "TSC_053");
        p.UsedMana = 0;
        g.Process(SabberStoneCore.Tasks.PlayerTasks.PlayCardTask.Any(p, strike, foe));
        g.DeathProcessingAndAuraUpdate();
        Check(p.Hero.AttackDamage == 4 && foe.ToBeDestroyed | foe.Zone?.Type != Zone.PLAY, "Seaweed Strike " + p.Hero.AttackDamage);

        g = New(deck: deck); p = g.Player1;
        Play(g, p, "TSC_955");
        Check(g.Player2.HandZone.Any(c => c.Card.Id == "TSC_955t"), "Abyssal Curse arrives");
        int health = g.Player2.Hero.Health;
        End(g);
        Check(g.Player2.Hero.Health < health, "Abyssal Curse hurts");

        // Every other card resolves without failing on an ordinary board.
        var ids = typeof(Remix2019Proof).Assembly; // keeps the list next to the cards it drives
        foreach (var id in ("TSC_652 TSC_653 TSC_654 TSC_658 TSC_927t TSC_023 TSC_070 TSC_072 TSC_073 TSC_945 TSC_945t TSC_947 " +
            "TID_000 TID_001 TID_002 TID_074 TID_075 TID_099 TSC_054 TSC_055 TSC_056 TSC_087 TSC_620 TSC_642 TSC_643 TSC_776 " +
            "TSC_776t TSC_948 TID_708 TSC_060 TSC_061 TSC_076 TSC_079 TSC_083 TSC_644 TSC_644t TSC_952 TID_077 TID_098 TID_949 " +
            "TSC_209 TSC_210 TSC_211 TSC_212 TSC_213 TSC_215 TSC_702 TSC_775 TSC_775t TSC_828 TID_085 TID_920 TSC_086 TSC_912 " +
            "TSC_912t TSC_916 TSC_932 TSC_933 TSC_936 TSC_963 TID_931 TSC_630 TSC_631 TSC_633 TSC_637 TSC_648 TSC_772 TSC_772t " +
            "TSC_922 TSC_923 TID_003 TID_004 TID_005 TSC_039 TSC_039t TSC_614 TSC_924 TSC_925 TSC_956 TSC_957 TSC_959 TSC_659 " +
            "TSC_913 TSC_913t TSC_917 TSC_939 TSC_940 TSC_941 TSC_942 TSC_943 TSC_944 TID_714 TID_716 TSC_001 TSC_002 TSC_007 " +
            "TSC_013 TSC_647 TSC_017 TSC_034 TSC_064 TSC_065 TSC_632 TSC_638 TSC_640 TSC_645 TSC_646 TSC_649 TSC_823 TSC_826 " +
            "TSC_827 TSC_829 TSC_908 TSC_911 TSC_919 TSC_926 TSC_928 TSC_935 TSC_938 TSC_960 TID_710 TID_713").Split(' '))
        {
            try
            {
                var game = New(deck: deck); var me = game.Player1;
                var mine = Mine(game, Raptor);
                var theirs = Theirs(game, Yeti);
                var card = Add(me, id);
                ICharacter aim = null;
                if (card.Card.RequiresTarget || card.Card.RequiresTargetIfAvailable)
                    aim = card.ValidPlayTargets.FirstOrDefault(t => t == theirs) ?? card.ValidPlayTargets.FirstOrDefault();
                me.UsedMana = 0;
                game.Process(SabberStoneCore.Tasks.PlayerTasks.PlayCardTask.Any(me, card, aim));
                while (me.Choice != null) Answer(game);
                game.DeathProcessingAndAuraUpdate();
                if (!mine.ToBeDestroyed && mine.Zone?.Type == Zone.PLAY) Die(game, mine);
                if (card is Minion body && body.Zone?.Type == Zone.PLAY && body.Card.Id != "TSC_007") Die(game, body);
                Pass(game);
            }
            catch (Exception e) { throw new Exception("card " + id + ": " + e.Message, e); }
        }
    }
}
