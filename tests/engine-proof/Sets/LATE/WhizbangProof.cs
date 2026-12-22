using System;
using System.Linq;
using SabberStoneCore.Enums;
using SabberStoneCore.Model;
using SabberStoneCore.Model.Entities;
using static Core2026Proof;

internal static partial class Remix2019Proof
{
    private static void Whizbang()
    {
        var deck = Enumerable.Repeat(Raptor, 12).ToArray();
        // Every card resolves without failing on an ordinary board.
        foreach (var id in ("TOY_805 TOY_350 TOY_352 TOY_356 TOY_357 TOY_359 TOY_370 TOY_371 TOY_716 TOY_810 TOY_812 TOY_881 " +
            "TOY_381 TOY_384 TOY_387 TOY_714 TOY_505 TOY_510 TOY_514 TOY_516 TOY_519 TOY_046 TOY_500 TOY_503 TOY_877 TOY_526 " +
            "TOY_883 TOY_884 TOY_886 TOY_602 TOY_605 TOY_606 TOY_907 TOY_000 TOY_006 TOY_390 TOY_391 TOY_517 TOY_518 TOY_530 " +
            "TOY_646 TOY_670 TOY_820 TOY_878 TOY_891 TOY_894 TOY_895").Split(' '))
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
