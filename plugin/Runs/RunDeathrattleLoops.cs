using System;
using System.Collections.Generic;
using System.Linq;

// remix 9.21 (the user: Greybough against Chronomancer Inara made the board endless): a boss never has, for the whole fight, both
// something that makes its Deathrattles trigger twice and a card whose Deathrattle brings itself back or passes itself on.
// Alone each is fair (Greybough leaves one mark, which brings one back); doubled they grow without end: every death leaves two
// marks and every mark brings two (one Pterrordax with four marks brought seven Greyboughs).
// - Doublers: what doubles them for the whole fight (a relic, or a passive Hero Power). A minion that does (Baron Rivendare) can
//   be killed, so it is not one.
// - Loops: Greybough (gives its Deathrattle to another minion), Grave Rune (two copies that keep the rune), Dreadsteed (comes
//   back each turn).
// Used by the boss's deck upgrade and curve fix (no loop card while its Hero Power doubles) and by its treasures (no doubler while
// its deck holds a loop card).
public static class RunDeathrattleLoops
{
    public static readonly IReadOnlyCollection<string> Doublers = new HashSet<string>(new[] {
        "LOOTA_845", "LOOTA_BOSS_16p", "LOOTA_BOSS_38p", "GILA_BOSS_43p" }, StringComparer.Ordinal);
    public static readonly IReadOnlyCollection<string> Loops = new HashSet<string>(new[] {
        "DMF_734", "DRG_302", "AT_019" }, StringComparer.Ordinal);

    public static bool Doubles(IEnumerable<string> loadout) => loadout != null && loadout.Any(id => id != null && Doublers.Contains(id));
    public static bool HasLoop(IEnumerable<string> deck) => deck != null && deck.Any(id => id != null && Loops.Contains(id));
}
