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

// remix 9.23: a blow the client keeps in two sizes. The prefab names of the cards' own effects are invented, as in OwnEffects902Proof.
internal static partial class Remix2019Proof
{
    private static (Game Game, Controller Me, Controller Foe) Table923(string id, string play, params string[] effects)
    {
        var game = Stage863();
        foreach (var side in new[] { game.Player1, game.Player2 })
        {
            foreach (var old in side.BoardZone.ToArray()) side.SetasideZone.Add(side.BoardZone.Remove(old));
            foreach (var old in side.HandZone.ToArray()) side.SetasideZone.Add(side.HandZone.Remove(old));
            for (int i = 0; i < 8; i++) Entity.FromCard(side, Cards.FromId("CS2_231"), zone: side.DeckZone);
        }
        string Fx(string name) => name.Length == 0 ? "" : name + ".prefab:0123";
        AuthoredSubSpells.Client = card => card == id
            ? new[] { new[] { Fx(play) }, new string[0], new string[0], new string[0], effects.Select(Fx).ToArray() } : null;
        return (game, game.Player1, game.Player2);
    }
    private static List<PowerHistorySubSpellStart> Shown923(Game game) => game.PowerHistory.Last.OfType<PowerHistorySubSpellStart>().ToList();
    private static string Seen923(Game game) => string.Join(" ", Shown923(game).Select(start => AuthoredSubSpells.Name(start.SpellPrefabGuid) + "/" + start.Targets.Count));
    private static void Cast923((Game Game, Controller Me, Controller Foe) t, string id, ICharacter aim = null) =>
        Check(t.Game.Process(PlayCardTask.Any(t.Me, Hold902(t.Me, Cards.FromId(id)), aim)), id + " is played");
    private static void Balanced923(Game game)
    {
        int open = 0;
        foreach (var row in game.PowerHistory.Last) { open += row is PowerHistorySubSpellStart ? 1 : row is PowerHistorySubSpellEnd ? -1 : 0; Check(open >= 0, "a scope ends after it begins"); }
        Check(open == 0, "every scope ends");
    }

    [GroupProof("remix-923-two-sizes")]
    private static void TwoSizes923()
    {
        bool Damaged(IPowerHistoryEntry row) => row is PowerHistoryMetaData { Type: MetaDataType.DAMAGE };
        try
        {
            // Lightning Breath: its play effect only charges, and the bolt is one of two sizes.
            string[] sizes = { "Own_Single_Target_FX", "Own_Multiple_Target_FX" };
            var t = Table923("DRG_219", "Own_Idle_Base_FX", sizes);
            var line = new[] { Put902(t.Foe, "CS2_186"), Put902(t.Foe, "CS2_186"), Put902(t.Foe, "CS2_186") };
            Cast923(t, "DRG_219", line[1]);
            Check(Seen923(t.Game) == "Own_Single_Target_FX/1" && Shown923(t.Game)[0].Targets[0] == line[1].Id && Shown923(t.Game)[0].Source == t.Me.Hero.Id,
                "one minion hit takes the small bolt, from the hero: " + Seen923(t.Game));
            Balanced923(t.Game);
            t = Table923("DRG_219", "Own_Idle_Base_FX", sizes);
            line = new[] { Put902(t.Foe, "CS2_186"), Put902(t.Foe, "CS2_186"), Put902(t.Foe, "CS2_186") };
            Hold902(t.Me, Cards.FromId("NEW1_023"));
            Cast923(t, "DRG_219", line[1]);
            Check(line.All(minion => minion.Damage == 4), "holding a Dragon it hits the three");
            Check(Seen923(t.Game) == "Own_Multiple_Target_FX/3" && Shown923(t.Game)[0].Targets.SequenceEqual(new[] { line[1].Id, line[0].Id, line[2].Id }),
                "the three are one wide bolt, the one aimed at first: " + Seen923(t.Game));
            var rows = t.Game.PowerHistory.Last;
            int opens = rows.FindIndex(row => row is PowerHistorySubSpellStart), closes = rows.FindIndex(row => row is PowerHistorySubSpellEnd);
            Check(rows.Count(Damaged) == 3 && rows.FindIndex(Damaged) > opens && rows.FindLastIndex(Damaged) < closes, "the bolt leaves before the first hit and ends after the last");
            Balanced923(t.Game);
            t = Table923("DRG_006", "Own_Idle_Base_FX", "Own_SingleTarget_FX", "Own_MultipleTarget_FX");
            Hold902(t.Me, Cards.FromId("NEW1_023"));
            var one = Put902(t.Foe, "CS2_186"); Cast923(t, "DRG_006", one);
            Check(Seen923(t.Game) == "Own_MultipleTarget_FX/2" && Shown923(t.Game)[0].Targets.SequenceEqual(new[] { one.Id, t.Foe.Hero.Id }),
                "Corrosive Breath is the same case, on a minion and the hero: " + Seen923(t.Game));
            Balanced923(t.Game);
        }
        finally { AuthoredSubSpells.Client = null; }
        Console.WriteLine("remix 9.23: a blow kept in two sizes is one cue for everything it hits");
    }
}
