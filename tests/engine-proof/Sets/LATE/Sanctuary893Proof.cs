using SabberStoneCore.Enums;
using SabberStoneCore.Model;
using SabberStoneCore.Model.Entities;
using static Core2026Proof;

// Remix 8.93 (the user: Sanctuary was done the very turn it was played): "Take no damage for a turn" is the opponent's turn, and its
// 3/6 comes as the owner's next turn starts.
internal static partial class Remix2019Proof
{
    [GroupProof("remix-893-sanctuary")]
    private static void Sanctuary893()
    {
        int Champions(Game game) => game.Player1.BoardZone.Count(m => m.Card.Id == "DRG_258t");
        bool Waits(Game game) => game.Player1.SecretZone.ModernQuests.Any(q => q.Card.Id == "DRG_258");
        void Hit(Game game) { game.Player1.Hero.TakeDamage(game.Player2.Hero, 1); game.DeathProcessingAndAuraUpdate(); }
        Game Played()
        {
            var game = Stage863();
            Play(game, game.Player1, "DRG_258", null);
            Check(Waits(game) && Champions(game) == 0, "893: Sanctuary is in play");
            return game;
        }

        // An untouched opponent's turn: nothing at the end of the turn it is played nor during the opponent's, the Champion right after.
        var calm = Played();
        End(calm);
        Check(Waits(calm) && Champions(calm) == 0, "893: the turn it is played does not count");
        End(calm);
        var champion = calm.Player1.BoardZone.Single(m => m.Card.Id == "DRG_258t");
        Check(!Waits(calm) && champion.AttackDamage == 3 && champion.Health == 6 && champion.HasTaunt && !champion.CanAttack, "893: after the opponent's turn, a 3/6 with Taunt that cannot attack yet");

        // Damage on the owner's own turn does not count.
        var own = Played();
        Hit(own);
        End(own); End(own);
        Check(!Waits(own) && Champions(own) == 1, "893: damage on your own turn does not count");

        // Damage on the opponent's turn keeps it waiting; the next untouched one completes it.
        var hurt = Played();
        End(hurt);
        Hit(hurt);
        End(hurt);
        Check(Waits(hurt) && Champions(hurt) == 0, "893: damage on the opponent's turn keeps it waiting");
        End(hurt);
        Check(Waits(hurt) && Champions(hurt) == 0, "893: the owner's next turn does not complete it either");
        End(hurt);
        Check(!Waits(hurt) && Champions(hurt) == 1, "893: the next untouched opponent's turn completes it");
        Console.WriteLine("PASS remix 8.93: Sanctuary counts the opponent's turn");
    }
}
