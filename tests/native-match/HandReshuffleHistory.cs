using System;
using System.Collections.Generic;
using System.Linq;
using PegasusGame;
using SabberStoneCore.Enums;
using SabberStoneCore.Model;
using SabberStoneCore.Model.Entities;
using SabberStoneCore.Tasks.PlayerTasks;
using SabberStoneCore.Tasks.SimpleTasks;
using EngineEntity = SabberStoneCore.Model.Entities.Entity;
using EngineZone = SabberStoneCore.Enums.Zone;
using EngineSpell = SabberStoneCore.Model.Entities.Spell;

// Playtest 2026-12-07 (LISTA-BUGS 1): Winslow Tobtock's Hypnotize (GILA_BOSS_64p) shuffles each hand into its deck and
// draws as many; the player's Lie in Wait (TLC_513) heard every card shuffled into its owner's deck and, not counting the
// boss's operation, still opened an empty TRIGGER block for each card. Each block ended the POWER block's task list, so the
// client flew the hand into the deck one card at a time and played the quest's trigger FX for each. A hand put back into
// the deck is one task list per side, as with no listener at all; a quest that does count keeps its one block.
internal static partial class Program
{
    private static void HandReshuffleHistory()
    {
        var captures = new List<Capture>();
        foreach (bool bot in new[] { false, true })
        foreach (bool quest in new[] { false, true })
            captures.Add(HypnotizeHistory(bot, quest));
        captures.Add(PlotTwistQuestHistory());
        foreach (var capture in captures) capture.SerializeAll();
        Console.WriteLine("PASS hand reshuffle: Hypnotize from either seat, with and without the player's Lie in Wait, puts each hand back in one task list; Plot Twist counts once for Lie in Wait with no empty quest block");
    }

    private static (NativeMatch Match, Capture Capture, EngineSpell Quest) ReshuffleMatch(bool quest)
    {
        var (match, capture) = AnimationMatch();
        var game = match.Game;
        EngineSpell lie = null;
        if (quest)
        {
            lie = (EngineSpell)EngineEntity.FromCard(game.Player1, Cards.FromId("TLC_513"), zone: game.Player1.HandZone);
            lie.Cost = 0;
            InvokeProcess(match, game.Player1.Options().First(t => t.PlayerTaskType == PlayerTaskType.PLAY_CARD && t.Source?.Id == lie.Id));
            FlushFieldHistory(match);
            Check(lie.Zone?.Type == EngineZone.SECRET, "Lie in Wait fixture: the quest is in play");
        }
        return (match, capture, lie);
    }

    private static Capture HypnotizeHistory(bool bot, bool quest)
    {
        var (match, capture, lie) = ReshuffleMatch(quest);
        var game = match.Game;
        if (bot)
        {
            InvokeProcess(match, game.Player1.Options().Single(t => t.PlayerTaskType == PlayerTaskType.END_TURN));
            FlushFieldHistory(match);
            game.CurrentPlayer.BaseMana = 10;
            game.CurrentPlayer.UsedMana = 0;
        }
        var owner = game.CurrentPlayer;
        new ReplaceHeroPower(Cards.FromId("GILA_BOSS_64p")).Process(game, owner, owner.Hero, null);
        FlushFieldHistory(match);
        var hands = new[] { game.Player1, game.Player2 }.ToDictionary(p => p, p => p.HandZone.Select(c => c.Id).ToArray());
        int progress = lie?.QuestProgress ?? 0;
        int cursor = capture.Packets.Count;
        InvokeProcess(match, owner.Options().First(t => t.PlayerTaskType == PlayerTaskType.HERO_POWER));
        FlushFieldHistory(match);
        var entries = WireHistory(capture, cursor);
        string label = "Hypnotize/bot=" + bot + "/quest=" + quest;
        DumpShuffleBatch("hypnotize-bot=" + bot + "-quest=" + quest, entries);
        Check(hands.All(h => h.Key.HandZone.Count == h.Value.Length), label + " each player draws as many as went back");
        Check(hands.Values.All(h => h.Length >= 3), label + " fixture: both hands hold several cards");
        // The quest counts its owner's own operation once (the player's Hypnotize), never the boss's.
        bool counts = lie != null && !bot;
        if (lie != null)
        {
            Check(lie.QuestProgress == progress + (counts ? 1 : 0), label + " Lie in Wait counts " + (counts ? "the player's operation once" : "nothing for the boss's"));
            var blocks = entries.Select((e, i) => (e, i)).Where(x => x.e.HasPowerStart && x.e.PowerStart.Source == lie.Id).ToArray();
            Check(blocks.Length == (counts ? 1 : 0), label + " quest blocks: one only when it counts (" + blocks.Length + ")");
            Check(blocks.All(x => x.i + 1 < entries.Count && !entries[x.i + 1].HasPowerEnd), label + " no empty quest block");
        }
        Check(entries.Count(e => e.HasPowerStart) == (counts ? 3 : 2), label + " the hero power's PLAY and POWER blocks, nested only a counting quest");
        // A counting quest's one block sits after the first card it heard; every other hand goes back in one list.
        foreach (var hand in hands.Where(h => !(counts && h.Key == game.Player1)))
            AssertOneTaskList(entries, hand.Value, label + "/player=" + hand.Key.PlayerId);
        AssertShufflePackets(capture, cursor, label);
        return capture;
    }

    // The player's own shuffle counts once per operation: one quest block with the progress, none for the other cards.
    private static Capture PlotTwistQuestHistory()
    {
        var (match, capture, lie) = ReshuffleMatch(true);
        var game = match.Game;
        var owner = game.Player1;
        var twist = EngineEntity.FromCard(owner, Cards.FromId("DAL_602"), zone: owner.HandZone);
        twist.Cost = 0;
        FlushFieldHistory(match);
        var hand = owner.HandZone.Where(c => c != twist).Select(c => c.Id).ToArray();
        int progress = lie.QuestProgress;
        int cursor = capture.Packets.Count;
        InvokeProcess(match, owner.Options().First(t => t.PlayerTaskType == PlayerTaskType.PLAY_CARD && t.Source?.Id == twist.Id));
        FlushFieldHistory(match);
        var entries = WireHistory(capture, cursor);
        const string label = "Plot Twist with Lie in Wait";
        DumpShuffleBatch("plot-twist-quest", entries);
        Check(hand.Length >= 3 && owner.HandZone.Count == hand.Length, label + " draws as many as went back");
        Check(lie.QuestProgress == progress + 1, label + " counts once");
        var blocks = entries.Select((e, i) => (e, i)).Where(x => x.e.HasPowerStart && x.e.PowerStart.Source == lie.Id).ToArray();
        Check(blocks.Length == 1, label + " one quest block, not one per card (" + blocks.Length + ")");
        Check(blocks.All(x => x.i + 1 < entries.Count && !entries[x.i + 1].HasPowerEnd), label + " the quest block is not empty");
        AssertShufflePackets(capture, cursor, label);
        return capture;
    }

    // Every card of the hand goes to the deck inside one task list: no block or sub-spell edge between the first and the
    // last move (BuildTaskList ends a list at each of them).
    private static void AssertOneTaskList(List<PowerHistoryData> entries, int[] cards, string label)
    {
        var ids = cards.ToHashSet();
        var moves = entries.Select((e, i) => (e, i)).Where(x => x.e.HasTagChange && ids.Contains(x.e.TagChange.Entity)
                && x.e.TagChange.Tag == (int)GameTag.ZONE && x.e.TagChange.Value == (int)EngineZone.DECK
                || x.e.HasHideEntity && ids.Contains(x.e.HideEntity.Entity) && x.e.HideEntity.Zone == (int)EngineZone.DECK)
            .Select(x => x.i).ToArray();
        var moved = moves.Select(i => entries[i].HasTagChange ? entries[i].TagChange.Entity : entries[i].HideEntity.Entity).ToHashSet();
        Check(moves.Length > 0 && moved.SetEquals(ids), label + " every hand card is sent to the deck");
        if (moves.Length == 0) return;
        Check(!entries.Skip(moves.Min()).Take(moves.Max() - moves.Min() + 1).Any(e => e.HasPowerStart || e.HasPowerEnd
            || e.HasSubSpellStart || e.HasSubSpellEnd || e.HasMetaData && (int)e.MetaData.Type == 21),
            label + " the whole hand goes back in one task list");
    }
}
