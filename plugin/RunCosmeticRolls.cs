using System;
using System.Collections.Generic;
using System.Linq;

// Remix: a run's random cosmetics (card back, Coin; the hero skin is RunHeroSkins), drawn once when the run starts and kept
// in the run state. Each draw uses its own generator seeded from the run's seed and a salt of its own: it takes no draw
// from the run's sequence, so bosses and offers are the same whatever the cosmetics settings. The pools are what the
// running client knows (the caller filters them); a future unlock system replaces the pool, not the draw.
// Client-free, so native-bindings-logic tests it.
internal static class RunCosmeticRolls
{
    internal const ulong HeroSkinSalt = 0x5EED_0F5C_1A55_0001UL, CardBackSalt = 0x5EED_0F5C_1A55_0002UL,
        CoinSalt = 0x5EED_0F5C_1A55_0003UL, BoardSalt = 0x5EED_0F5C_1A55_0004UL;

    // The run's card back, or 0 for none (the player's own then shows).
    internal static int CardBack(long seed, IEnumerable<int> pool) => Pick(pool?.Where(id => id > 0), seed, CardBackSalt);

    // The run's Coin skin, or 0 for none. Coin 1 is the plain Coin, a valid draw.
    internal static int Coin(long seed, IEnumerable<int> pool) => Pick(pool?.Where(id => id > 0), seed, CoinSalt);

    // One id of the pool, the same for the same seed and pool whatever the pool's order; 0 for an empty pool.
    internal static int Pick(IEnumerable<int> pool, long seed, ulong salt)
    {
        int[] ids = (pool ?? Enumerable.Empty<int>()).Distinct().OrderBy(id => id).ToArray();
        return ids.Length == 0 ? 0 : ids[(int)(Mix((ulong)seed ^ salt) % (ulong)ids.Length)];
    }

    // SplitMix64's finalizer: the same number on every runtime (System.Random's sequence is not promised across them).
    internal static ulong Mix(ulong z)
    {
        z += 0x9E3779B97F4A7C15UL;
        z = (z ^ (z >> 30)) * 0xBF58476D1CE4E5B9UL;
        z = (z ^ (z >> 27)) * 0x94D049BB133111EBUL;
        return z ^ (z >> 31);
    }
}
