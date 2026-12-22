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

// remix 9.23: a card that changes in the hand is the target of its own effect (Corrupt, Infuse, the ranked spells).
internal static partial class Remix2019Proof
{
#if CLIENT_TRANSPORT
    private static readonly Dictionary<string, string[][]> Own923 = new Dictionary<string, string[][]>();
    private static void Slots923(string id, string[] trigger, params string[] effects) =>
        Own923[id] = new[] { new[] { "" }, new string[0], new string[0], trigger, effects };
    private static (NativeMatch Match, List<PegasusGame.PowerHistoryData> Rows, Controller Me) Wire923()
    {
        var rows = new List<PegasusGame.PowerHistoryData>();
        var match = new NativeMatch((id, message) => { if (message is PegasusGame.PowerHistory sent) rows.AddRange(sent.List); else last923 = message as PegasusGame.EntityChoices ?? last923; }, "mage", "priest", 73);
        match.Start();
        match.SendChoices(last923.Id, new List<int>());
        for (int guard = 0; guard < 2000 && match.Game.CurrentPlayer != match.Game.Player1; guard++) { System.Threading.Thread.Sleep(5); match.TickNpc(); }
        var me = match.Game.Player1;
        Check(match.Game.CurrentPlayer == me, "the player's turn");
        me.BaseMana = 10; me.UsedMana = 0;
        return (match, rows, me);
    }
    private static PegasusGame.EntityChoices last923;
    private static void Private923(NativeMatch match, string name, object argument) => typeof(NativeMatch).GetMethod(name,
        System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic).Invoke(match, new[] { argument });
    private static void Send923(NativeMatch match)
    {
        Private923(match, "SendHistory", match.Game.PowerHistory.Last);
        match.Game.PowerHistory.Last.Clear();
    }
    private static void Act923(NativeMatch match, PlayerTask task) { Private923(match, "Process", task); Send923(match); }
    private static List<PegasusGame.PowerHistorySubSpellStart> Cues923(List<PegasusGame.PowerHistoryData> rows) =>
        rows.Where(row => row.HasSubSpellStart).Select(row => row.SubSpellStart).ToList();

    [GroupProof("remix-923-hand-wire")]
    private static void HandWire923()
    {
        AuthoredSubSpells.Client = card => Own923.TryGetValue(card, out var own) ? own : null;
        try
        {
            string[] corrupt = { "Own_Corrupt_Impact.prefab:0123" };
            foreach (string id in new[] { "DMF_124", "DMF_054" }) // a minion, a spell
            {
                Slots923(id, corrupt);
                var (match, rows, me) = Wire923();
                var held = Entity.FromCard(me, Cards.FromId(id), zone: me.HandZone);
                var big = Entity.FromCard(me, Cards.FromId("CS2_186"), zone: me.HandZone);
                Send923(match); rows.Clear();
                Act923(match, PlayCardTask.Any(me, big));
                var cue = Cues923(rows).Single(start => start.SpellPrefabGuid == corrupt[0]);
                Check(cue.SourceEntityId == held.Id && cue.TargetEntityIds.SequenceEqual(new[] { held.Id }), id + ": the effect fastens itself to the card");
                int at = rows.FindIndex(row => row.HasSubSpellStart && row.SubSpellStart == cue);
                Check(rows[at - 1].HasPowerStart && rows[at - 1].PowerStart.Source == held.Id && rows[at - 1].PowerStart.EffectIndex == -1,
                    id + ": its block starts no second one");
                Check(rows.Skip(at).TakeWhile(row => !row.HasSubSpellEnd).Any(row => row.HasChangeEntity), id + ": the card changes under it");
            }
        }
        finally { AuthoredSubSpells.Client = null; Own923.Clear(); }
        Console.WriteLine("remix 9.23: the client is told which card of the hand changes");
    }
#endif
}
