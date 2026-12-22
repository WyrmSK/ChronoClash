using SabberStoneCore.Enums;
using SabberStoneCore.Model;
using SabberStoneCore.Model.Entities;

// remix pool stress (12/12): Wave Pool Thrasher's -1/-1 and Shadow Word: Devour's "steals 1 Health" left 1-Health minions on
// the board at 0 Health, alive until something else touched them. A Health loss that leaves a minion on the board at 0 Health
// kills it; one in hand keeps its card.
internal static class HealthLossDeathProof
{
    [GroupProof("health-loss-death")]
    internal static void Run()
    {
        // Wave Pool Thrasher: the enemy Murloc Tidehunter (2/1) dies, the Chillwind Yeti (4/5) lives as 3/4.
        var game = ImbueProof.Make(CardClass.MAGE);
        var p = game.Player1;
        var murloc = Core2026Proof.Summon(p.Opponent, "EX1_506");
        var yeti = Core2026Proof.Summon(p.Opponent, "CS2_182");
        Core2026Proof.Play(game, p, "VAC_947");
        Core2026Proof.Check(murloc.Zone?.Type == Zone.GRAVEYARD, "Wave Pool Thrasher: the 2/1 dies to -1/-1");
        Core2026Proof.Check(yeti.Zone?.Type == Zone.PLAY && yeti.AttackDamage == 3 && yeti.Health == 4, "Wave Pool Thrasher: the 4/5 is 3/4");
        Game.LoadSnapshot(game.SaveSnapshot());

        // Shadow Word: Devour on the Yeti: a 1-Health minion it steals from dies; the Yeti gains the stolen Health.
        game = ImbueProof.Make(CardClass.PRIEST);
        p = game.Player1;
        murloc = Core2026Proof.Summon(p.Opponent, "EX1_506");
        var wisp = Core2026Proof.Summon(p, "CS2_231");
        yeti = Core2026Proof.Summon(p, "CS2_182");
        Core2026Proof.Play(game, p, "AV_324", yeti);
        Core2026Proof.Check(murloc.Zone?.Type == Zone.GRAVEYARD && wisp.Zone?.Type == Zone.GRAVEYARD, "Shadow Word: Devour: the 1-Health minions die");
        Core2026Proof.Check(yeti.Zone?.Type == Zone.PLAY && yeti.Health >= 6, "Shadow Word: Devour: the chosen minion keeps the Health");
        Game.LoadSnapshot(game.SaveSnapshot());

        Console.WriteLine("PASS health loss: a minion a Health loss leaves at 0 Health on the board dies (Wave Pool Thrasher, Shadow Word: Devour)");
    }
}
