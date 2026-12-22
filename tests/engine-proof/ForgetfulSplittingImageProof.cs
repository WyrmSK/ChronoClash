using SabberStoneCore.Enums;
using SabberStoneCore.Model;
using SabberStoneCore.Model.Entities;
using static Core2026Proof;

// run-sim seed 1074 (remix, 12/12): a Forgetful attacker (the Dalaran anomaly here; Mogor's Champion, Ogre-Gang Outlaw and
// Darkmoon's Ogre in the pool) attacked a minion guarded by Splitting Image. The Secret saw a minion attacked; Forgetful then
// turned the attack onto the hero, and the Secret's copy of its event target cast the hero to a minion (InvalidCastException).
internal static class ForgetfulSplittingImageProof
{
    [GroupProof("forgetful-splitting-image")]
    internal static void Run()
    {
        int toHero = 0, toMinion = 0;
        for (int seed = 1; seed <= 40 && (toHero == 0 || toMinion == 0); seed++)
        {
            var game = ImbueProof.Make(CardClass.WARRIOR, seed);
            var p = game.Player1;
            // The Ogre came into play first, so its Forgetful roll resolves before the Secret.
            var ogre = Summon(p, "AT_088");
            End(game);
            var guarded = Summon(p.Opponent, "CS2_120");
            Play(game, p.Opponent, "TRL_400");
            End(game);
            var hero = p.Opponent.Hero;
            int health = hero.Health;
            Attack(game, ogre, guarded);
            bool redirected = hero.Health < health;
            if (redirected) toHero++; else toMinion++;
            Core2026Proof.Check(redirected || p.Opponent.BoardZone.Count(m => m.Card.Id == "CS2_120") == 1,
                "seed " + seed + ": a kept attack kills the minion and leaves its Splitting Image copy");
            Core2026Proof.Check(p.Opponent.BoardZone.All(m => m is Minion), "seed " + seed + ": only minions on the board");
            var loaded = Game.LoadSnapshot(game.SaveSnapshot());
            Core2026Proof.Check(loaded.Player2.BoardZone.Count == p.Opponent.BoardZone.Count, "seed " + seed + ": the snapshot loads");
        }
        Core2026Proof.Check(toHero > 0 && toMinion > 0, "the seeds cover a redirected and a kept attack (" + toHero + "/" + toMinion + ")");
        Console.WriteLine("PASS Forgetful and Splitting Image: an attack turned onto the hero copies no hero; a kept one copies the minion");
    }
}
