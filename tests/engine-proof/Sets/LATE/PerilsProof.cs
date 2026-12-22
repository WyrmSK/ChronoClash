using System;
using System.Linq;
using SabberStoneCore.Enums;
using SabberStoneCore.Model;
using SabberStoneCore.Model.Entities;
using static Core2026Proof;

internal static partial class Remix2019Proof
{
    private static void Perils()
    {
        var deck = Enumerable.Repeat(Raptor, 12).ToArray();
        // Every card resolves without failing on an ordinary board.
        foreach (var id in ("VAC_518 VAC_948 VAC_950 VAC_416 VAC_428 VAC_431 VAC_953 VAC_915 VAC_917 VAC_414 VAC_419 VAC_457 VAC_330 VAC_335 VAC_460 VAC_700 VAC_329 VAC_939 VAC_940 VAC_526 VAC_528 VAC_327 VAC_430 VAC_463 VAC_934 VAC_937 VAC_938 VAC_947").Split(' '))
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
