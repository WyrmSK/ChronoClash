using System;
using System.Collections.Generic;
using System.Linq;

// Remix: bosses that talk (cosmetics.bossVoices). The client voices an adventure boss from its mission script: GameMgr's
// CreateGameEntity picks the game entity class from the mission (ScenarioDbId) the game is played on. Naxxramas and
// Blackrock have one mission per boss (NAX01_AnubRekhan, BRM06_Majordomo, ...); the dungeon adventures pick the boss's
// script from the opposing hero card (LOOT_Dungeon.InstantiateLootDungeonMissionEntityForBoss,
// DALA_Dungeon.InstantiateDALADungeonMissionEntityForBoss, and likewise GIL_, TRL_ and ULDA_Dungeon). Those scripts play the boss's intro, its reactions to cards
// played (RespondToPlayedCardWithTiming), its start-of-turn and low-Health lines (HandleStartOfTurnWithTiming) and its
// defeat and victory lines (HandleGameOverWithTiming). So a run fight is played on its boss's own mission.
// remix 8.17: every boss and character line in a run is cut (RunQuoteRules.QuotesOff, NativeRunQuotes), balloon and voice. The
// fight still plays on its boss's mission: the scripts also drive visuals (George and Karl's banner, Majordomo's swap).
//
// The table is remix/bosses/boss-voices.json (RunBossVoicesTests keeps the two equal). Client-free.
internal static class RunBossVoices
{
    internal static readonly IReadOnlyDictionary<string, int> ByHero = new Dictionary<string, int>(StringComparer.Ordinal)
    {
        { "NAX1_01", 273 }, { "NAX2_01", 274 }, { "NAX3_01", 278 }, { "NAX4_01", 275 }, { "NAX5_01", 276 }, { "NAX6_01", 277 },
        { "NAX7_01", 279 }, { "NAX8_01", 280 }, { "NAX9_01", 281 }, { "NAX10_01", 282 }, { "NAX11_01", 283 }, { "NAX12_01", 284 },
        { "NAX13_01", 285 }, { "NAX14_01", 287 }, { "NAX15_01", 286 },
        { "BRMA01_1", 319 }, { "BRMA02_1", 320 }, { "BRMA03_1", 321 }, { "BRMA04_1", 322 }, { "BRMA05_1", 323 }, { "BRMA06_1", 324 },
        { "BRMA06_3", 324 }, { "BRMA07_1", 325 }, { "BRMA08_1", 326 }, { "BRMA09_1", 327 }, { "BRMA10_1", 328 }, { "BRMA11_1", 329 },
        { "BRMA12_1", 330 }, { "BRMA13_3", 331 }, { "BRMA14_1", 332 }, { "BRMA15_1", 333 }, { "BRMA16_1", 334 }, { "BRMA17_2", 335 },
        // Karazhan (Nazra and Malchezaar share Free Medivh!; Medivh has no mission of his own: in the Prologue he is the player).
        { "KARA_04_01h", 1723 }, { "KARA_05_01h", 1724 }, { "KARA_06_02", 1753 }, { "KARA_07_01", 1756 }, { "KARA_08_01", 1761 },
        { "KARA_09_01", 1758 }, { "KARA_11_01", 1759 }, { "KARA_12_01", 1760 }, { "KARA_13_01", 1767 }, { "KARA_13_06", 1767 },
        // League of Explorers.
        { "LOEA01_01", 1040 }, { "LOEA02_01", 1041 }, { "LOEA05_01", 1060 }, { "LOEA08_01", 1084 }, { "LOEA09_1", 1283 },
        { "LOEA10_1", 1000 }, { "LOEA12_1", 1086 }, { "LOEA13_1", 1143 }, { "LOEA14_1", 1183 }, { "LOEA15_1", 1146 }, { "LOEA16_1", 1173 },
        // Frozen Throne.
        { "ICCA04_001", 2212 }, { "ICCA05_001", 2262 }, { "ICCA07_001", 2264 }, { "ICCA08_001", 2265 }, { "ICCA10_009", 2495 },
    };

    internal static readonly IReadOnlyDictionary<string, int> ByHeroPrefix = new Dictionary<string, int>(StringComparer.Ordinal)
    {
        { "LOOTA_BOSS_", 2663 }, { "DALA_BOSS_", 3005 }, { "GILA_BOSS_", 2706 }, { "TRLA_", 2890 }, { "ULDA_BOSS_", 3428 },
    };

    // The mission the boss's fight is played on: its own when the table has one and the client knows that mission
    // (`clientHasMission`, null = assume it does), else `runMission` (the run's own, Dungeon Run 2663).
    internal static int Mission(string bossHero, int runMission, Func<int, bool> clientHasMission = null)
    {
        int mission = Lookup(bossHero);
        return mission > 0 && (clientHasMission == null || clientHasMission(mission)) ? mission : runMission;
    }

    internal static int Lookup(string bossHero)
    {
        if (string.IsNullOrEmpty(bossHero)) return 0;
        if (ByHero.TryGetValue(bossHero, out int exact)) return exact;
        foreach (var prefix in ByHeroPrefix.OrderByDescending(p => p.Key.Length))
            if (bossHero.StartsWith(prefix.Key, StringComparison.Ordinal)) return prefix.Value;
        return 0;
    }
}
