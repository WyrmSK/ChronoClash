using System;
using System.Collections.Generic;
using System.Linq;

// Remix: each boss fight on its adventure's board (cosmetics.board = themed): Naxxramas for the Naxx bosses, Blackrock for
// Blackrock's, Kobolds & Catacombs for K&C's, Dalaran for the Heist's, Rastakhan's Rumble for the Rumble Run's, and so on. A boss with no themed
// board plays on a general board drawn from the run's seed and the boss's id, so the same boss keeps its board for the
// whole run. Only boards the client has (BoardChoice's verified ids, present in the client) are used.
//
// The table is remix/bosses/boards.json (RunBoardsTests keeps the two equal). Client-free.
internal static class RunBoards
{
    internal static readonly IReadOnlyDictionary<string, int> ByHeroPrefix = new Dictionary<string, int>(StringComparer.Ordinal)
    {
        { "NAX", 5 }, { "BRMA", 7 }, { "LOOTA_", 61 }, { "DALA_", 70 }, { "KARA_", 13 }, { "LOEA", 10 }, { "ULDA_", 73 },
        { "GILA_", 64 }, { "ICCA", 54 }, { "TRLA_", 68 },
    };

    // A board for one boss id, over its adventure's.
    internal static readonly IReadOnlyDictionary<string, int> ByBoss = new Dictionary<string, int>(StringComparer.Ordinal);

    internal static readonly int[] General = { 1, 2, 3, 4, 6, 8, 12, 14, 26, 65, 78, 84, 86, 89, 91, 106, 118, 120, 126,
        129, 130, 131, 133, 134, 140, 141, 142, 143 };

    // The board for a boss fight. `usable` says whether the client can load a board (null = every board); a themed board it
    // cannot load falls back to the general draw, and with no general board usable the result is 0 (keep the run's board).
    internal static int Board(string bossId, string bossHero, long runSeed, Func<int, bool> usable = null)
    {
        int themed = Themed(bossId, bossHero);
        if (themed > 0 && (usable == null || usable(themed))) return themed;
        return RunCosmeticRolls.Pick(General.Where(id => usable == null || usable(id)), runSeed ^ (long)Hash(bossId ?? bossHero ?? ""),
            RunCosmeticRolls.BoardSalt);
    }

    internal static int Themed(string bossId, string bossHero)
    {
        if (!string.IsNullOrEmpty(bossId) && ByBoss.TryGetValue(bossId, out int forced)) return forced;
        if (string.IsNullOrEmpty(bossHero)) return 0;
        foreach (var prefix in ByHeroPrefix.OrderByDescending(p => p.Key.Length))
            if (bossHero.StartsWith(prefix.Key, StringComparison.Ordinal)) return prefix.Value;
        return 0;
    }

    // FNV-1a: a stable hash of the boss id (string.GetHashCode differs between runtimes and runs).
    private static ulong Hash(string text)
    {
        ulong hash = 14695981039346656037UL;
        foreach (char c in text) { hash ^= c; hash *= 1099511628211UL; }
        return hash;
    }
}
