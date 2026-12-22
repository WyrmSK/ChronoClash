using SabberStoneCore.Enums;
using SabberStoneCore.Model;
using SabberStoneCore.Model.Entities;
using static Core2026Proof;

// run-sim seed 1049 (remix, 12/12): Spirit of the Tiger after a 0-cost spell left a 0/0 Tiger on the board. A Snake attacked
// it the next turn, and the snapshot saved then did not load (an attack on a minion with 0 Health is no valid history).
internal static class SpiritTigerZeroProof
{
    [GroupProof("spirit-tiger-zero")]
    internal static void Run()
    {
        foreach (int cost in new[] { 0, 2 })
        {
            var game = ImbueProof.Make(CardClass.SHAMAN);
            var p = game.Player1;
            Summon(p, "TRL_309");
            var spell = Add(p, "EX1_169");
            spell.Cost = cost;
            PlayEntity(game, p, spell);
            var tigers = p.BoardZone.Where(m => m.Card.Id == "TRL_309t").ToList();
            if (cost == 0)
                Core2026Proof.Check(tigers.Count == 0, "a 0-cost spell's 0/0 Tiger dies at once");
            else
                Core2026Proof.Check(tigers.Count == 1 && tigers[0].AttackDamage == cost && tigers[0].Health == cost, "a " + cost + "-cost spell summons a " + cost + "/" + cost + " Tiger");
            var loaded = Game.LoadSnapshot(game.SaveSnapshot());
            Core2026Proof.Check(loaded.Player1.BoardZone.Count == p.BoardZone.Count, "cost " + cost + ": the snapshot loads");
        }
        Console.WriteLine("PASS Spirit of the Tiger: a 0-cost spell's 0/0 Tiger dies at once; others keep the spell's cost");
    }
}
