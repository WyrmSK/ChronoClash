using System;
using System.Collections.Generic;
using System.Linq;
using SabberStoneCore.Enums;
using SabberStoneCore.Kettle;
using SabberStoneCore.Model;
using SabberStoneCore.Model.Entities;
using SabberStoneCore.Tasks.PlayerTasks;

// remix 8.45, the end of the 8.42 sweep ("animaciones sin blanco"): the scripts that rolled their own random pick now pick through
// RemixKit.Pick, so a hit from a TRIGGER block carries its TARGET; the board steals written by hand name the minion that changes
// hands (PowerHistory.AimAt) or go through ControlTask. Plus the 8.45 history fixes: one block per played adventure card.
internal static class Fx845Proof
{
    internal static void Run()
    {
        var failures = new List<string>();
        foreach (var proof in new (string Name, Action Run)[] {
            ("random damage from a trigger: Xhilag's stalk names its victim at the end of the turn", XhilagStalk),
            ("random damage from a trigger: Reno the Relicologist's ten hits each name their victim", RenoRelicologist),
            ("board swap: Silas Darkmoon's rotation names each minion that crosses before it changes hands", SilasRotate),
            ("borrowed minion: the amulet's minion goes back with CONTROLLER and a TARGET at the end of the turn", AmuletReturn) })
        {
            try { proof.Run(); Console.WriteLine("PASS " + proof.Name); }
            catch (Exception error) { failures.Add(proof.Name + ": " + error.Message); Console.WriteLine("FAIL " + failures[^1]); }
        }
        Check(failures.Count == 0, string.Join("; ", failures));
        Console.WriteLine("PASS FX 8.45: hand-rolled random hits and steals name their target");
    }

    private static Game Fixture() => TransformFxHistoryProof.Fixture();
    private static Minion Summon(Controller owner, string id) => (Minion)Entity.FromCard(owner, Cards.FromId(id), zone: owner.BoardZone);

    private static int Play(Game game, string id, ICharacter target = null)
    {
        var card = Entity.FromCard(game.Player1, Cards.FromId(id), zone: game.Player1.HandZone);
        int from = game.PowerHistory.Full.Count;
        Check(game.Process(PlayCardTask.Any(game.Player1, card, target)), "play " + id);
        return from;
    }

    // Each block of `type` from `source` after `from`, with its own rows (nested blocks left out).
    private static List<List<IPowerHistoryEntry>> Blocks(Game game, BlockType type, int source, int from)
    {
        var full = game.PowerHistory.Full;
        var found = new List<List<IPowerHistoryEntry>>();
        for (int at = from; at < full.Count; at++)
        {
            if (!(full[at] is PowerHistoryBlockStart start) || start.BlockType != type || start.Source != source) continue;
            var rows = new List<IPowerHistoryEntry>();
            for (int next = at + 1, depth = 0; next < full.Count; next++)
            {
                if (full[next] is PowerHistoryBlockStart) { depth++; continue; }
                if (full[next] is PowerHistoryBlockEnd) { if (depth-- == 0) break; continue; }
                if (depth == 0) rows.Add(full[next]);
            }
            found.Add(rows);
        }
        Check(found.Count > 0, "no " + type + " block of #" + source);
        return found;
    }

    // Every DAMAGE of the rows is preceded by a TARGET (Data 0 or the source) that names its victim; the hits are counted.
    private static int TargetedHits(List<IPowerHistoryEntry> rows, int source)
    {
        var named = new List<int>();
        int hits = 0;
        foreach (var row in rows.OfType<PowerHistoryMetaData>())
        {
            if (row.Type == MetaDataType.TARGET && (row.Data == 0 || row.Data == source)) named.AddRange(row.Info);
            else if (row.Type == MetaDataType.DAMAGE)
                foreach (int victim in row.Info) { Check(named.Remove(victim), "the hit on #" + victim + " has no TARGET before it"); hits++; }
        }
        return hits;
    }

    private static void XhilagStalk()
    {
        var game = Fixture();
        var stalk = Summon(game.Player1, "TSC_219t4");
        stalk[GameTag.TAG_SCRIPT_DATA_NUM_1] = 2;
        Summon(game.Player2, "CS2_182");
        int from = game.PowerHistory.Full.Count;
        game.Process(EndTurnTask.Any(game.Player1));
        Check(Blocks(game, BlockType.TRIGGER, stalk.Id, from).Sum(rows => TargetedHits(rows, stalk.Id)) == 1, "one named hit");
    }

    private static void RenoRelicologist()
    {
        var game = Fixture();
        game.Player1.DeckZone.GetAll().Skip(1).ToList().ForEach(p => game.Player1.DeckZone.Remove(p));
        Summon(game.Player2, "CS2_182");
        Summon(game.Player2, "CS2_200");
        int from = Play(game, "ULD_238");
        var reno = game.Player1.BoardZone.Single(m => m.Card.Id == "ULD_238");
        Check(Blocks(game, BlockType.POWER, reno.Id, from).Sum(rows => TargetedHits(rows, reno.Id)) == 10, "ten named hits");
    }

    private static void SilasRotate()
    {
        var game = Fixture();
        var mine = Summon(game.Player1, "CS2_120");
        var theirs = Summon(game.Player2, "CS2_182");
        int from = Play(game, "DMF_074");
        Check(game.Player1.Choice != null, "Silas offers a choice");
        // The left ends: Silas himself is the right end of his own board.
        game.Process(ChooseTask.Pick(game.Player1, game.Player1.Choice.Choices.First(id => game.IdEntityDic[id].Card.Id == "DMF_074b")));
        Check(mine.Controller == game.Player2 && theirs.Controller == game.Player1, "the two end minions crossed");
        var full = game.PowerHistory.Full;
        foreach (var moved in new[] { mine, theirs })
        {
            int target = full.FindIndex(from, r => r is PowerHistoryMetaData m && m.Type == MetaDataType.TARGET && m.Info.Contains(moved.Id));
            int control = full.FindIndex(from, r => r is PowerHistoryTagChange t && t.EntityId == moved.Id && t.Tag == GameTag.CONTROLLER);
            Check(target >= 0 && target < control, "a TARGET names #" + moved.Id + " before it changes hands");
        }
    }

    private static void AmuletReturn()
    {
        var game = Fixture();
        var yeti = Summon(game.Player2, "CS2_182");
        Play(game, "VAC_959t01t", yeti);
        Check(yeti.Controller == game.Player1, "the amulet took the Yeti");
        int from = game.PowerHistory.Full.Count;
        game.Process(EndTurnTask.Any(game.Player1));
        Check(yeti.Controller == game.Player2 && yeti.Zone == game.Player2.BoardZone, "the Yeti went back");
        var full = game.PowerHistory.Full;
        int target = full.FindIndex(from, r => r is PowerHistoryMetaData m && m.Type == MetaDataType.TARGET && m.Info.Contains(yeti.Id));
        int control = full.FindIndex(from, r => r is PowerHistoryTagChange t && t.EntityId == yeti.Id && t.Tag == GameTag.CONTROLLER
            && t.Value == game.Player2.PlayerId);
        Check(control >= 0, "the client is told the Yeti changed hands back (CONTROLLER)");
        Check(target >= 0 && target < control, "a TARGET names the Yeti before it goes back");
    }

    private static void Check(bool value, string message) { if (!value) throw new Exception(message); }
}
