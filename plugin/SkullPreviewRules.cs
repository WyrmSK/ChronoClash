// remix 8.39: skulls were missing on some hovered attacks. The pinned client (37.0) draws the mark from its own real-time tags
// (InputManager.ShowSkull): the attacker's ATK against the defender's Health and Armor, Divine Shield and Immune. It cannot
// see what the engine adds on the board (Goldrinn doubling a Beast's damage, race bonuses, damage caps) and it can hold a stale
// Immune, so a lethal attack showed no skull. The plugin decides from the engine instead (SabberStoneCore's
// CombatRules.PreviewAttackDamage and PreviewLethalDamage); the client still draws its own marks. Client-free: NativeSkullPreview
// applies it to each ShowSkull and native-bindings-logic tests it.
internal static class SkullPreviewRules
{
    internal enum Mark { None, Skull, Poison }

    // The client's rule with the engine's numbers: a hit that empties the defender's Health shows the skull; a poisonous attacker
    // shows its splat instead, and on any minion it actually damages. No damage, no mark.
    internal static Mark For(int damage, int lethal, bool poisonous, bool defenderIsMinion)
    {
        if (damage <= 0) return Mark.None;
        if (damage < lethal && !(poisonous && defenderIsMinion)) return Mark.None;
        return poisonous ? Mark.Poison : Mark.Skull;
    }

    // What the client draws from its real-time tags (InputManager.ShowSkull, 37.0.0.254477), for the drift line: whether the
    // defender can be damaged (Divine Shield, Immune) and whether the attacker's ATK (capped at 1 by HEAVILY_ARMORED) empties it.
    internal static Mark Client(bool canBeDamaged, bool wouldZero, bool poisonous, bool defenderIsMinion)
    {
        if (!canBeDamaged || !wouldZero && !(poisonous && defenderIsMinion)) return Mark.None;
        return poisonous ? Mark.Poison : Mark.Skull;
    }
}
