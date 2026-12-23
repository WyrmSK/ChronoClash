using System;
using System.Collections.Generic;
using System.Linq;
using SabberStoneCore.CardSets.Client.Sets;
using SabberStoneCore.Enums;
using SabberStoneCore.Model;
using SabberStoneCore.Model.Entities;
using SabberStoneCore.Presentation;
using SabberStoneCore.Tasks.PlayerTasks;
using static Core2026Proof;

// 0.1.3 (a player, 22/12: a minion that gives the opponent an Abyssal Curse leaves a tiny portrait in the middle of the board): an
// effect that sends a new card to a hand shrinks and moves whatever it is given as a target, so the packet names none for it.
internal static partial class Remix2019Proof
{
#if CLIENT_TRANSPORT
    [GroupProof("remix-013-hand-spawn-target")]
    private static void HandSpawnTarget013()
    {
        const string hand = "Own_SpawnToHand_Super.prefab:0123", blow = "Own_Missile_Super.prefab:0124";
        AuthoredSubSpells.Client = card => Own923.TryGetValue(card, out var own) ? own : null;
        void Shows(string id, string play, params string[] named) =>
            Own923[id] = new[] { new[] { play }, new string[0], new string[0], new string[0], named };
        try
        {
            Shows("TSC_955", hand);
            Shows("TSC_959", hand, hand);
            Shows("TSC_956", blow, hand);
            Shows("TSC_924", "", hand);
            Shows("DRG_020", hand);
            foreach (string id in new[] { "TSC_955", "TSC_959", "TSC_924", "DRG_020", "TSC_956" })
            {
                var (rows, me, foe, aimed) = Played013(id, boss: id == "DRG_020");
                var named = Targets013(rows);
                Check(rows.Any(row => row.HasPowerStart && (int)row.PowerStart.Type == (int)BlockType.POWER), id + ": it was played");
                Check(!named.Contains(me.Hero.Id) && !named.Contains(foe.Hero.Id), id + ": no portrait is the target of the hand's effect: " + string.Join(",", named));
                // Dragged Below's own effect is a missile: it keeps the minion it was aimed at.
                Check(id == "TSC_956" ? named.SequenceEqual(new[] { aimed }) : !named.Except(new[] { aimed }).Any(), id + ": targets " + string.Join(",", named));
            }
            // A card for each hand: the one the player sees still comes out of the minion.
            Shows("AT_007", hand);
            var both = Played013("AT_007", boss: false);
            Check(Targets013(both.Rows).SequenceEqual(new[] { both.Me.HandZone.Last().Id }), "the new card itself may be named");
            // The same play with an effect that lands on something keeps the public target: a hidden card there can hang the client.
            Shows("TSC_955", blow);
            var kept = Played013("TSC_955", boss: false);
            Check(Targets013(kept.Rows).SequenceEqual(new[] { kept.Foe.Hero.Id }), "an impact keeps its public target");
        }
        finally { AuthoredSubSpells.Client = null; Own923.Clear(); }
        Console.WriteLine("remix 0.1.3: an effect that sends a card to a hand is given no other target");
    }

    private static List<int> Targets013(List<PegasusGame.PowerHistoryData> rows) =>
        rows.Where(row => row.HasMetaData && (int)row.MetaData.Type == (int)MetaDataType.TARGET).SelectMany(row => row.MetaData.Info)
            .Concat(rows.Where(row => row.HasSubSpellStart).SelectMany(row => row.SubSpellStart.TargetEntityIds)).Distinct().ToList();

    private static (List<PegasusGame.PowerHistoryData> Rows, Controller Me, Controller Foe, int Aimed) Played013(string id, bool boss)
    {
        var (match, rows, me) = Wire923();
        var foe = me.Opponent;
        var target = (Minion)RemixKit.Summon(match.Game, foe, foe.Hero, Cards.FromId("CS2_182"));
        var owner = boss ? foe : me;
        if (boss)
        {
            while (foe.HandZone.Count > 3) foe.HandZone.Remove(foe.HandZone[0]);
            match.Game.CurrentPlayer = foe;
            foe.BaseMana = 10; foe.UsedMana = 0;
        }
        var card = Entity.FromCard(owner, Cards.FromId(id), zone: owner.HandZone);
        Send923(match);
        rows.Clear();
        var play = PlayCardTask.Any(owner, card, id == "TSC_956" ? target : null);
        if (boss) { Check(match.Game.Process(play), id + ": the boss plays it"); Send923(match); }
        else Act923(match, play);
        return (rows, me, foe, target.Id);
    }
#endif
}
