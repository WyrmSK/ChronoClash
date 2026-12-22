using System;
using System.Linq;
using SabberStoneCore.Enums;
using SabberStoneCore.Model;
using SabberStoneCore.Model.Entities;
using static Core2026Proof;

internal static partial class Remix2019Proof
{
    private static void LichKing()
    {
        var deck = Enumerable.Repeat(Raptor, 12).ToArray();
        var g = New(deck: deck); var p = g.Player1;
        var zombie = Mine(g, "RLK_650");
        Die(g, zombie);
        Check(p.BoardZone.Any(m => m.Card.Id == "RLK_650t"), "Lingering Zombie");
        var foe = Theirs(g, Yeti);
        Play(g, p, "RLK_843", foe);
        Check(foe.Damage == 3, "Arcane Bolt with ten crystals " + foe.Damage);

        g = New(deck: deck); p = g.Player1;
        var prey = Theirs(g, Yeti);
        var thief = Mine(g, "RLK_650");
        p.UsedMana = 0;
        Play(g, p, "RLK_655", prey);
        Check(prey.AttackDamage == 3 && prey.Health == 4 && ((Minion)thief).AttackDamage == 2, "Wither steals one Attack and Health");

        // Every other card resolves without failing on an ordinary board.
        foreach (var id in ("RLK_650 RLK_652 RLK_654a RLK_654b RLK_655 RLK_656 RLK_956 RLK_804 RLK_818 RLK_819 RLK_825 " +
            "RLK_827 RLK_828 RLK_542 RLK_543 RLK_544 RLK_545 RLK_547 RLK_548 RLK_917 RLK_918 RLK_921 RLK_922 RLK_923 RLK_924 " +
            "RLK_812 RLK_813 RLK_815 RLK_823 RLK_829 RLK_832 RLK_217 RLK_529 RLK_573 RLK_550 RLK_552 RLK_553 RLK_554 RLK_909 " +
            "RLK_910 RLK_911 RLK_913 RLK_531 RLK_533 RLK_534 RLK_536 RLK_537 RLK_539 RLK_540 RLK_600 RLK_601 RLK_602 RLK_603 " +
            "RLK_605 RLK_607 RLK_608 RLK_609 RLK_960 RLK_070 RLK_104 RLK_123 RLK_220 RLK_221 RLK_518 RLK_955 RLK_590 RLK_592 " +
            "RLK_593 RLK_653 RLK_830 RLK_834 RLK_867 RLK_926 RLK_950 RLK_951 RLK_970 NX2_012 NX2_015 NX2_021 NX2_023 NX2_019 NX2_020 NX2_004 NX2_006 NX2_007 NX2_008 " +
            "NX2_009 NX2_016 NX2_029 NX2_030").Split(' '))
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
                if (card is Minion body && body.Zone?.Type == Zone.PLAY) Die(game, body);
                Pass(game);
            }
            catch (Exception e) { throw new Exception("card " + id + ": " + e.Message, e); }
        }
    }
}
