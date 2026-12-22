using System;
using System.Linq;
using PegasusGame;
using SabberStoneCore.Enums;
using SabberStoneCore.Model;
using SabberStoneCore.Model.Entities;
using EngineEntity = SabberStoneCore.Model.Entities.Entity;
using EngineZone = SabberStoneCore.Enums.Zone;

internal static partial class Program
{
    // remix 8.37 (run:2494): the engine refused a played card (Ogrefist Boulder, a Location scripted as a targeted play, sent
    // without a board slot) and the human's option set stayed as it was. The client re-sent the same refused option on every
    // try and the hand stayed dead. A refused option now leaves the engine untouched, sends a fresh option set (the old id is
    // stale) and raises OptionRefusedException, which the bridge answers with the client's own option rejection.
    private static void OptionRefusalRecovery()
    {
        var (match, capture) = AnimationMatch();
        var game = match.Game; var owner = game.CurrentPlayer;
        while (owner.HandZone.Count > 0) owner.SetasideZone.Add(owner.HandZone.Remove(owner.HandZone[0]));
        var ogre = (IPlayable)EngineEntity.FromCard(owner, Cards.FromId("CS2_200"), zone: owner.HandZone);
        owner.BaseMana = 10; owner.UsedMana = 0;
        FlushFieldHistory(match);
        typeof(NativeMatch).GetMethod("SendHumanOptions", System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic).Invoke(match, null);
        var sent = capture.Last<AllOptions>(14);
        int play = sent.Options.FindIndex(option => option.MainOption?.Id == ogre.Id);
        Check(play > 0, "the option set offers the minion");
        int board = owner.BoardZone.Count, mana = owner.RemainingMana, packets = capture.Packets.Count;

        // A minion sent with no board slot: refused, the engine untouched, a fresh option set out.
        OptionRefusedException refused = null;
        try { match.SendOption(sent.Id, play, 0, -1, 0); }
        catch (OptionRefusedException error) { refused = error; }
        Check(refused != null && refused.OptionId == sent.Id, "a minion with no board slot raises OptionRefusedException for its option id");
        Check(ogre.Zone == owner.HandZone && owner.BoardZone.Count == board && owner.RemainingMana == mana,
            "a refused option changed the engine");
        var fresh = capture.Packets.Skip(packets).Select(packet => packet.Message).OfType<AllOptions>().ToList();
        Check(fresh.Count == 1 && fresh[0].Id != sent.Id, "a refused option sends one fresh option set with a new id");
        Check(fresh[0].Options.Any(option => option.MainOption?.Id == ogre.Id), "the fresh option set still offers the minion");

        // The refused id again (the client sent it before the fresh set reached it): stale, refused, a fresh set again.
        packets = capture.Packets.Count;
        refused = null;
        try { match.SendOption(sent.Id, play, 0, -1, 1); }
        catch (OptionRefusedException error) { refused = error; }
        Check(refused != null, "a stale option id raises OptionRefusedException");
        var again = capture.Packets.Skip(packets).Select(packet => packet.Message).OfType<AllOptions>().ToList();
        Check(again.Count == 1 && again[0].Id != fresh[0].Id, "a stale option id sends a fresh option set too");

        // The hand is alive: the fresh set plays the card.
        int index = again[0].Options.FindIndex(option => option.MainOption?.Id == ogre.Id);
        match.SendOption(again[0].Id, index, 0, -1, 1);
        Check(ogre.Zone == owner.BoardZone, "the fresh option set plays the card");

        Console.WriteLine("PASS a refused option leaves the engine untouched, re-sends the options and keeps the hand playable");
    }
}
