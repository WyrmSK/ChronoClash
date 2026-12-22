using SabberStoneCore.Enums;
using SabberStoneCore.Model.Entities;

namespace SabberStoneCore.Actions
{
    // remix 8.29, the Guard set's bonus (GameConfig.Player1DeathGuard): the first time its player's hero would die this game
    // (Health 0 or less, or destroyed), it stays at 1 Health instead, once per fight. The pending guard is a private tag on the
    // player (BossRules' internal range, never sent to the client). Checked where the game looks for dead heroes.
    public static class RunGuardRules
    {
        internal const GameTag Guard = (GameTag)34711;

        internal static void Apply(Controller owner, bool guard)
        {
            if (guard) owner[Guard] = 1;
        }

        internal static void Rescue(Controller owner)
        {
            Hero hero = owner?.Hero;
            if (hero == null || owner[Guard] == 0 || !hero.ToBeDestroyed) return;
            owner[Guard] = 0;
            hero.ToBeDestroyed = false;
            if (hero.BaseHealth < 1) hero.Health = 1;
            else if (hero.Health < 1) hero.Damage = hero.BaseHealth - 1;
        }
    }
}
