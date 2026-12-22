using SabberStoneCore.Actions;
using SabberStoneCore.Enums;
using SabberStoneCore.Model;
using SabberStoneCore.Model.Entities;

// run-sim seed 1097 (remix, 12/12): Big Bad Wolf's Trembling makes enemy minions 1/1. A Reborn Claw Machine came back
// with its damage counted from its printed Health (2 of 3), so under Trembling it sat on the board at -1 Health, alive,
// and the snapshot after a Stegodon attacked it did not load. A Reborn minion returns with 1 Health on the board it
// enters, and any minion a Health aura leaves at 0 or less Health dies in the next Death Phase.
internal static class HealthAuraDeathProof
{
    [GroupProof("health-aura-death")]
    internal static void Run()
    {
        // A damaged Yeti (1 Health left of 5) summoned under Trembling: 1/1 with 4 damage is dead.
        var game = DungeonRunRound1Proof.Fight("KARA_05_01h");
        var p = game.Player1;
        var hurt = (Minion)Entity.FromCard(p, Cards.FromId("CS2_182"));
        hurt.Damage = 4;
        Generic.SummonBlock(game, hurt, -1, null);
        game.DeathProcessingAndAuraUpdate();
        Core2026Proof.Check(hurt.Zone?.Type == Zone.GRAVEYARD, "a damaged minion that Trembling leaves at -3 Health dies (zone " + hurt.Zone?.Type + ")");
        Game.LoadSnapshot(game.SaveSnapshot());

        // A Reborn Yeti under Trembling: it dies and comes back 1/1, alive.
        game = DungeonRunRound1Proof.Fight("KARA_05_01h");
        p = game.Player1;
        var yeti = Core2026Proof.Summon(p, "CS2_182");
        yeti[GameTag.REBORN] = 1;
        Core2026Proof.Kill(game, yeti);
        var back = p.BoardZone.SingleOrDefault(m => m.Card.Id == "CS2_182");
        Core2026Proof.Check(back != null && back.Health == 1 && back.AttackDamage == 1 && !back.ToBeDestroyed,
            "a Reborn minion under Trembling returns 1/1 (" + back?.AttackDamage + "/" + back?.Health + ")");
        Game.LoadSnapshot(game.SaveSnapshot());

        // Without an aura Reborn still returns with 1 Health of its printed 5.
        game = ImbueProof.Make(CardClass.PRIEST);
        p = game.Player1;
        yeti = Core2026Proof.Summon(p, "CS2_182");
        yeti[GameTag.REBORN] = 1;
        Core2026Proof.Kill(game, yeti);
        back = p.BoardZone.SingleOrDefault(m => m.Card.Id == "CS2_182");
        Core2026Proof.Check(back != null && back.Health == 1 && back.BaseHealth == 5 && back.Damage == 4, "Reborn returns with 1 Health and 4 damage");
        Console.WriteLine("PASS health aura: a minion a Health aura leaves at 0 Health dies; a Reborn minion under Trembling returns 1/1");
    }
}
