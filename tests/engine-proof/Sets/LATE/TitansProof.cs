using System;
using System.Linq;
using SabberStoneCore.Enums;
using SabberStoneCore.Model;
using SabberStoneCore.Model.Entities;
using static Core2026Proof;

internal static partial class Remix2019Proof
{
    private static void Titans()
    {
        var deck = Enumerable.Repeat(Raptor, 12).ToArray();
        var g = New(deck: deck); var p = g.Player1;
        var mech = (Minion)Mine(g, "GVG_085");
        var bot = Add(p, "TTN_719t1");
        p.UsedMana = 0;
        int attack = mech.AttackDamage, health = mech.Health;
        g.Process(SabberStoneCore.Tasks.PlayerTasks.PlayCardTask.Any(p, bot, null, 0));
        Check(bot.Zone?.Type != Zone.PLAY && mech.AttackDamage == attack + 1 && mech.Health == health + 1,
            "a Sparkbot magnetizes into the Mech on its right");

        // The locations of these sets do their work when used, not when placed.
        foreach (var id in new[] { "ETC_449", "JAM_009", "TTN_465", "TOY_359" })
        {
            var game = New(deck: deck); var me = game.Player1;
            var ally = (Minion)Mine(game, Raptor);
            Theirs(game, Yeti);
            var card = Add(me, id);
            me.UsedMana = 0;
            game.Process(SabberStoneCore.Tasks.PlayerTasks.PlayCardTask.Any(me, card));
            Check(card.Zone?.Type == Zone.PLAY && !ally.IsRush, id + " is placed and waits to be used");
            SabberStoneCore.Actions.LocationRules.Activate(me, card, id == "TTN_465" ? ally : null);
            game.DeathProcessingAndAuraUpdate();
            if (id == "JAM_009") Check(ally.IsRush, "Dance Floor gives Rush");
            if (id == "TTN_465") Check(me.BoardZone.Interactable.Count() == 2, "Forge of Wills makes a Giant");
        }

        // Played on its own, a Magnetic minion keeps its Deathrattle.
        {
            var game = New(deck: deck); var me = game.Player1;
            var box = Add(me, "TTN_700");
            me.UsedMana = 0;
            game.Process(SabberStoneCore.Tasks.PlayerTasks.PlayCardTask.Any(me, box));
            Die(game, (Minion)box);
            Check(me.BoardZone.Interactable.Any(m => m.Card.Cost == 8), "Mech Containment Unit unpacks an 8-Cost minion");
        }

        // Capture Coldtooth Mine: each branch draws from its own end of the deck.
        foreach (var branch in new[] { 1, 2 })
        {
            var game = New(deck: new[] { "CS2_231", Raptor, Raptor, Raptor, Yeti, "EX1_298" }); var me = game.Player1;
            var mine = Add(me, "AV_295");
            var before = me.HandZone.Count;
            me.UsedMana = 0;
            var expected = branch == 1 ? me.DeckZone.Min(c => c.Cost) : me.DeckZone.Max(c => c.Cost);
            game.Process(SabberStoneCore.Tasks.PlayerTasks.PlayCardTask.Any(me, mine, null, 0, branch));
            Check(me.HandZone.Count == before && me.HandZone[me.HandZone.Count - 1].Cost == expected,
                "Capture Coldtooth Mine branch " + branch + " draws a card of Cost " + expected);
        }

        // Every other card resolves without failing on an ordinary board.
        foreach (var id in ("TTN_926a TTN_926b TTN_927 TTN_930 TTN_930t TTN_950 TTN_950t3 TTN_940a TTN_940b TTN_954 TTN_955A " +
            "TTN_955B TTN_078 TTN_080 TTN_081 TTN_504 TTN_752 TTN_071 TTN_077 TTN_085 TTN_095 TTN_475 TTN_476 TTN_478 TTN_480 " +
            "TTN_852 TTN_853 TTN_854 TTN_908 TTN_856 TTN_900 TTN_857 TTN_401 TTN_441 TTN_481 TTN_482 TTN_483 TTN_484 TTN_485 " +
            "TTN_745 TTN_719 TTN_719t TTN_726 TTN_728 TTN_921 TTN_922 TTN_923 TTN_925 TTN_722 TTN_725 TTN_727 TTN_830 TTN_831 " +
            "TTN_833 TTN_835 TTN_456 TTN_460 TTN_462 TTN_463 TTN_465 TTN_486 TTN_487 TTN_932 TTN_466 TTN_467 TTN_468 TTN_469 " +
            "TTN_470 TTN_803 TTN_811 TTN_083 TTN_479 TTN_700 TTN_710 TTN_711 TTN_712 TTN_713 TTN_714 TTN_715 TTN_716 TTN_723 " +
            "TTN_733 TTN_734 TTN_742 TTN_754 TTN_812 TTN_832 TTN_859 TTN_860 TTN_931 YOG_403 YOG_528 YOG_529a YOG_529b YOG_505 " +
            "YOG_506 YOG_507 YOG_518 YOG_519 YOG_411 YOG_515 YOG_509 YOG_510 YOG_508 YOG_520 YOG_410 YOG_526 YOG_527 YOG_523 " +
            "YOG_524 YOG_301 YOG_517 YOG_500 YOG_501").Split(' '))
        {
            try
            {
                var game = New(deck: deck); var me = game.Player1;
                var ally = Mine(game, Raptor);
                var theirs = Theirs(game, Yeti);
                var card = Add(me, id);
                ICharacter aim = null;
                if (card.Card.RequiresTarget || card.Card.RequiresTargetIfAvailable)
                    aim = card.ValidPlayTargets.FirstOrDefault(t => t == theirs) ?? card.ValidPlayTargets.FirstOrDefault();
                me.UsedMana = 0;
                game.Process(SabberStoneCore.Tasks.PlayerTasks.PlayCardTask.Any(me, card, aim));
                while (me.Choice != null) Answer(game);
                game.DeathProcessingAndAuraUpdate();
                if (!ally.ToBeDestroyed && ally.Zone?.Type == Zone.PLAY) Die(game, ally);
                if (card is Minion body && body.Zone?.Type == Zone.PLAY) Die(game, body);
                Pass(game);
                Pass(game);
            }
            catch (Exception e) { throw new Exception("card " + id + ": " + e.Message, e); }
        }
    }
}
