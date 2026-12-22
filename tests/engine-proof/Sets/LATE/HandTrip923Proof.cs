using System;
using System.Collections.Generic;
using System.Linq;
using SabberStoneCore.Enums;
using SabberStoneCore.Kettle;
using SabberStoneCore.Model;
using SabberStoneCore.Model.Entities;
using SabberStoneCore.Presentation;
using SabberStoneCore.Tasks.PlayerTasks;
using static Core2026Proof;

// remix 9.23: a hand that goes away and comes back, by the effects of the card that sends it.
internal static partial class Remix2019Proof
{
    [GroupProof("remix-923-hand-trip")]
    private static void HandTrip923()
    {
        try
        {
            var t = Table923("TIME_EVENT_998", "", "Own_CardsInHand_Impact_Conceal_Super", "Own_CardsInHand_OverrideSpawn_Super");
            var held = new[] { Hold902(t.Me, Cards.FromId("CS2_182")), Hold902(t.Me, Cards.FromId("CS2_186")) };
            Hold902(t.Me, Cards.FromId("CS2_029")); Cast923(t, "TIME_EVENT_998");
            Check(held.All(card => card.Zone == t.Me.SetasideZone), "the minions of the hand are gone");
            Check(Seen923(t.Game) == "Own_CardsInHand_Impact_Conceal_Super/2" && Shown923(t.Game)[0].Targets.SequenceEqual(held.Select(card => card.Id)),
                "each is taken where it is: " + Seen923(t.Game));
            Check(t.Game.PowerHistory.Last.FindIndex(row => row is PowerHistorySubSpellStart) < t.Game.PowerHistory.Last.FindIndex(row =>
                row is PowerHistoryTagChange { Tag: GameTag.ZONE } move && held.Any(card => card.Id == move.EntityId)), "before it leaves");
            Balanced923(t.Game);
            int waited = 0;
            while (held[0].Zone != t.Me.HandZone && waited++ < 6)
            {
                Check(t.Game.Process(EndTurnTask.Any(t.Game.CurrentPlayer)), "the turn ends");
                if (held[0].Zone != t.Me.HandZone) Check(!Seen923(t.Game).Contains("Own_"), "nothing shows while they are away: " + Seen923(t.Game));
            }
            var back = Shown923(t.Game).Where(start => AuthoredSubSpells.Name(start.SpellPrefabGuid).StartsWith("Own_", StringComparison.Ordinal)).ToList();
            Check(held.All(card => card.Zone == t.Me.HandZone) && back.Count == 1 && AuthoredSubSpells.Name(back[0].SpellPrefabGuid) == "Own_CardsInHand_OverrideSpawn_Super"
                && back[0].Targets.SequenceEqual(held.Select(card => card.Id)), "they come back by the effect of the card that sent them: " + Seen923(t.Game));
            Balanced923(t.Game);
        }
        finally { AuthoredSubSpells.Client = null; }
        Console.WriteLine("remix 9.23: a hand's trip shows both ways");
    }

#if CLIENT_TRANSPORT
    [GroupProof("remix-923-hand-trip-wire")]
    private static void HandTripWire923()
    {
        AuthoredSubSpells.Client = card => Own923.TryGetValue(card, out var own) ? own : null;
        try
        {
            Slots923("TIME_EVENT_998", new string[0], "Own_CardsInHand_Impact_Conceal_Super.prefab:0123", "Own_CardsInHand_OverrideSpawn_Super.prefab:0123");
            var (match, rows, me) = Wire923();
            var held = new[] { "CS2_182", "CS2_186" }.Select(id => Entity.FromCard(me, Cards.FromId(id), zone: me.HandZone)).ToArray();
            var runi = Entity.FromCard(me, Cards.FromId("TIME_EVENT_998"), zone: me.HandZone);
            Send923(match); rows.Clear();
            Act923(match, PlayCardTask.Any(me, runi));
            var gone = Cues923(rows).Single(start => start.SpellPrefabGuid.StartsWith("Own_CardsInHand_Impact_Conceal", StringComparison.Ordinal));
            Check(held.All(card => gone.TargetEntityIds.Contains(card.Id)), "the client is told which cards leave");
            for (int turn = 0; turn < 6 && held[0].Zone != me.HandZone; turn++) Act923(match, EndTurnTask.Any(match.Game.CurrentPlayer));
            var back = Cues923(rows).Single(start => start.SpellPrefabGuid.StartsWith("Own_CardsInHand_OverrideSpawn", StringComparison.Ordinal));
            Check(held.All(card => back.TargetEntityIds.Contains(card.Id)), "and which come back");
        }
        finally { AuthoredSubSpells.Client = null; Own923.Clear(); }
        Console.WriteLine("remix 9.23: the client is told which cards leave the hand and come back");
    }
#endif
}
