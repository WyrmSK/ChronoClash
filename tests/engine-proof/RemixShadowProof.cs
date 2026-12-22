using System;
using SabberStoneCore.CardSets.Client;

// remix 9.21: upstream's Monster Hunt proofs (#460) test upstream's definition of a card. Where the remix defines the card
// first (EffectModules.ShadowedByRemix: Spoils of War on Bestiary's face, Overtime on Rewind's, the remix's Monster Hunt bosses
// and treasures), upstream's never loads, and its proof says so instead of failing. One rule for every such card.
internal static class RemixShadowProof
{
    // True: upstream's definition of `id` is the one loaded, so its proof runs. False: it printed why it is skipped.
    internal static bool Upstream(string id, string what)
    {
        if (!EffectModules.ShadowedByRemix(id)) return true;
        Console.WriteLine("SKIP " + id + " (" + what + "): the remix's definition replaces upstream's (EffectModules.ShadowedByRemix)");
        return false;
    }
}
