using SabberStoneCore.Enums;
using SabberStoneCore.Model;
using SabberStoneCore.Model.Entities;
using static Core2026Proof;

// run-sim seed 1001 (remix, 12/12): under the Crying anomaly (DALA_852, Battlecries trigger twice) the boss's Cabal Shadow Priest
// took the same minion twice. The second take moved a minion it already had: the minion re-entered the board with no history
// fact, and the snapshot saved at the next turn start did not load ("Invalid history resolution links"). Taking a minion you
// already control does nothing now (ControlTask), and a full board no longer destroys it.
internal static class DoubleStealSnapshotProof
{
    [GroupProof("double-steal-snapshot")]
    internal static void Run()
    {
        foreach (string stealer in new[] { "EX1_091", "CS1_113" })
        foreach (bool twice in new[] { false, true })
        foreach (bool fullAfter in new[] { false, true })
        {
            string label = stealer + (twice ? " twice" : " once") + (fullAfter ? ", board full after the take" : "");
            var game = ImbueProof.Make(CardClass.PRIEST);
            var p = game.Player1;
            if (twice) p.ExtraBattlecry = true;
            // The stolen minion is the seventh: five beside Cabal Shadow Priest, six beside Mind Control.
            for (int i = 0; i < (fullAfter ? (stealer == "EX1_091" ? 5 : 6) : 0); i++) Summon(p, "CS2_120");
            End(game);
            var victim = (Minion)Play(game, p.Opponent, "ULD_174");
            End(game);
            Play(game, p, stealer, victim);
            Core2026Proof.Check(victim.Controller == p && victim.Zone == p.BoardZone, label + ": takes the minion and keeps it");
            var loaded = Game.LoadSnapshot(game.SaveSnapshot());
            Core2026Proof.Check(loaded.IdEntityDic[victim.Id].Controller.Id == p.Id && loaded.IdEntityDic[victim.Id].Zone.Type == Zone.PLAY,
                label + ": the snapshot loads with the stolen minion");
        }
        Console.WriteLine("PASS double steal snapshot: a take-control Battlecry that resolves twice keeps the minion and the snapshot loads");
    }
}
