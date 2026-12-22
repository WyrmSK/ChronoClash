using System;
using System.Collections.Generic;
using System.Linq;
using SabberStoneCore.Enums;
using SabberStoneCore.Model;
using SabberStoneCore.Model.Entities;
using SabberStoneCore.Tasks.PlayerTasks;

// remix 8.37 (run:2494): Ogrefist Boulder, a Location, was scripted as a targeted play. The client sends a Location's play
// with its board slot and no target; a play option that carries targets made it send a target and no slot, the engine refused
// it, and the hand stayed dead. A Location chooses its target when it is activated, so no Location may carry a play target.
internal static class LocationPlayProof
{
    internal static void Run()
    {
        var targeted = Cards.All.Where(card => card.Type == CardType.LOCATION && (card.RequiresTarget || card.TargetingType != TargetingType.None
            || card.PlayRequirements.Keys.Any(req => req == PlayReq.REQ_TARGET_TO_PLAY || req == PlayReq.REQ_TARGET_IF_AVAILABLE
                || req == PlayReq.REQ_TARGET_FOR_COMBO || req == PlayReq.REQ_TARGET_WITH_RACE)))
            .Select(card => card.Id).ToList();
        Check(targeted.Count == 0, "Locations with a play target: " + string.Join(", ", targeted));
        Console.WriteLine("PASS no Location carries a play target");

        foreach (var (id, damaged) in new[] { ("WW_001t11", false), ("DEEP_019", true) })
        {
            var game = TransformFxHistoryProof.Fixture();
            var me = game.Player1;
            var ogre = (Minion)Entity.FromCard(me, Cards.FromId("CS2_200"), zone: me.BoardZone);
            if (damaged) ogre.Damage = 1;
            var location = (IPlayable)Entity.FromCard(me, Cards.FromId(id), zone: me.HandZone);
            var plays = me.Options().OfType<PlayCardTask>().Where(task => task.Source == location).ToList();
            Check(plays.Count > 0 && plays.All(task => task.Target == null), id + ": its play has a target");
            Check(game.Process(plays[0]), id + ": play");
            Check(location.Zone == me.BoardZone, id + ": not on the board after its play");
            game.Process(EndTurnTask.Any(me));
            game.Process(EndTurnTask.Any(game.Player2));
            var use = me.Options().OfType<ActivateLocationTask>().FirstOrDefault(task => task.Source == location && task.Target == ogre);
            Check(use != null, id + ": no activation on the minion");
            int board = me.BoardZone.Count;
            Check(game.Process(use), id + ": activation");
            if (id == "WW_001t11") Check(ogre.AttackDamage == 6 && ogre.Health == 7, id + ": stats " + ogre.AttackDamage + "/" + ogre.Health + ", not 6/7");
            else Check(me.BoardZone.Count == board + 1 && me.BoardZone.Any(m => m != ogre && m.Card.Id == "CS2_200"), id + ": no copy summoned");
            Console.WriteLine("PASS " + id + " plays to a board slot and picks its minion when activated");
        }
    }

    private static void Check(bool value, string message) { if (!value) throw new Exception(message); }
}
