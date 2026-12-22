// Remix: a run's cosmetics (remix.7): bosses that talk (RunBossVoices), boards by boss (RunBoards), the random card back and
// Coin (RunCosmeticRolls). Client-free; the tables must equal their data files in remix/bosses/.
using System.Text.Json;

internal static class RunCosmeticsTests
{
    private static void Check(bool ok, string name)
    {
        if (!ok) throw new Exception("run cosmetics: " + name);
        Console.WriteLine("PASS run cosmetics: " + name);
    }

    private static Dictionary<string, int> Map(JsonElement element) =>
        element.EnumerateObject().ToDictionary(p => p.Name, p => p.Value.GetInt32(), StringComparer.Ordinal);

    private static bool Same(IReadOnlyDictionary<string, int> code, Dictionary<string, int> data) =>
        code.Count == data.Count && code.All(p => data.TryGetValue(p.Key, out int v) && v == p.Value);

    private static List<string> Heroes(string root, string file) =>
        JsonDocument.Parse(File.ReadAllText(Path.Combine(root, "remix/bosses", file))).RootElement.GetProperty("bosses")
            .EnumerateArray().Select(b => b.GetProperty("hero").GetString()).ToList();

    internal static void Run(string root)
    {
        // The data files are the tables.
        var voices = JsonDocument.Parse(File.ReadAllText(Path.Combine(root, "remix/bosses/boss-voices.json"))).RootElement;
        Check(Same(RunBossVoices.ByHero, Map(voices.GetProperty("byHero"))) && Same(RunBossVoices.ByHeroPrefix, Map(voices.GetProperty("byHeroPrefix"))),
            "RunBossVoices equals remix/bosses/boss-voices.json");
        var boards = JsonDocument.Parse(File.ReadAllText(Path.Combine(root, "remix/bosses/boards.json"))).RootElement;
        Check(Same(RunBoards.ByHeroPrefix, Map(boards.GetProperty("byHeroPrefix"))) && Same(RunBoards.ByBoss, Map(boards.GetProperty("byBoss")))
            && RunBoards.General.SequenceEqual(boards.GetProperty("general").EnumerateArray().Select(e => e.GetInt32())),
            "RunBoards equals remix/bosses/boards.json");
        Check(RunBoards.ByHeroPrefix.Values.Concat(RunBoards.ByBoss.Values).Concat(RunBoards.General).All(BoardChoice.Allowlist.Contains),
            "every board is one the client was verified to load (BoardChoice.Allowlist)");
        Check(!RunBoards.General.Intersect(RunBoards.ByHeroPrefix.Values).Any(), "no adventure board is in the general draw");

        // Every boss of the adventure batches has its voice mission and its board.
        foreach (string file in new[] { "naxx-brm-bosses.json", "dalaran-bosses.json", "kara-loe-bosses.json", "icc-bosses.json",
            "monster-hunt-bosses.json", "tombs-of-terror-bosses.json", "rastakhan-bosses.json" })
        {
            // Medivh (KARA_00_03) has no mission of his own: in the Prologue he is the player's hero.
            var heroes = Heroes(root, file).Where(h => h != "KARA_00_03").ToList();
            Check(heroes.All(h => RunBossVoices.Lookup(h) > 0), file + ": all " + heroes.Count + " bosses have their mission");
            Check(heroes.All(h => RunBoards.Themed(null, h) > 0), file + ": all " + heroes.Count + " bosses have their adventure's board");
        }

        // Voices.
        Check(RunBossVoices.Mission("NAX1_01", 2663) == 273 && RunBossVoices.Mission("BRMA06_3", 2663) == 324, "Naxx and Blackrock bosses play on their own mission");
        Check(RunBossVoices.Mission("DALA_BOSS_01h", 2663) == 3005 && RunBossVoices.Mission("LOOTA_BOSS_04h", 2663) == 2663,
            "Dalaran bosses on a Heist mission, K&C bosses on Dungeon Run's");
        Check(RunBossVoices.Mission("GILA_BOSS_20h", 2663) == 2706 && RunBossVoices.Mission("TRLA_203h", 2663) == 2890
            && RunBossVoices.Mission("ULDA_BOSS_13h", 2663) == 3428, "Monster Hunt, Rumble Run and Uldum bosses on their dungeon's mission");
        Check(RunBossVoices.Mission("KARA_13_01", 2663) == 1767 && RunBossVoices.Mission("KARA_13_06", 2663) == 1767
            && RunBossVoices.Mission("LOEA16_1", 2663) == 1173 && RunBossVoices.Mission("ICCA08_001", 2663) == 2265,
            "Karazhan, League of Explorers and Frozen Throne bosses on their own mission");
        Check(RunBossVoices.Mission("KARA_00_03", 2663) == 2663, "Medivh keeps the run's mission");
        Check(RunBossVoices.Mission("UNKNOWN_BOSS", 2663) == 2663 && RunBossVoices.Mission(null, 2663) == 2663, "a boss with no entry keeps the run's mission");
        Check(RunBossVoices.Mission("NAX1_01", 2663, id => id != 273) == 2663, "a mission the client lacks keeps the run's");

        // Boards.
        Check(RunBoards.Board("anub-rekhan", "NAX1_01", 1) == 5 && RunBoards.Board("garr", "BRMA04_1", 1) == 7
            && RunBoards.Board("chomper", "DALA_BOSS_01h", 1) == 70 && RunBoards.Board("x", "LOOTA_BOSS_04h", 1) == 61,
            "Naxxramas, Blackrock, Dalaran and K&C bosses on their adventure's board");
        Check(RunBoards.Board("x", "TRLA_203h", 1) == 68 && RunBoards.Board("x", "KARA_00_03", 1) == 13 && RunBoards.Board("x", "LOEA16_1", 1) == 10
            && RunBoards.Board("x", "GILA_BOSS_20h", 1) == 64 && RunBoards.Board("x", "ULDA_BOSS_13h", 1) == 73 && RunBoards.Board("x", "ICCA08_001", 1) == 54,
            "Rumble Run, Karazhan, LoE, Monster Hunt, Uldum and Frozen Throne bosses on their adventure's board");
        int general = RunBoards.Board("custom-boss", "CUSTOM_01", 42);
        Check(RunBoards.General.Contains(general) && RunBoards.Board("custom-boss", "CUSTOM_01", 42) == general,
            "a boss with no themed board gets a general board, the same every time in a run");
        var perRun = Enumerable.Range(0, 50).Select(seed => RunBoards.Board("custom-boss", "CUSTOM_01", seed)).Distinct().Count();
        Check(perRun > 10, "another run can draw another general board (" + perRun + " in 50 runs)");
        Check(RunBoards.General.Contains(RunBoards.Board("anub-rekhan", "NAX1_01", 1, id => id != 5)), "a themed board the client lacks falls back to a general one");
        Check(RunBoards.Board("x", "CUSTOM_01", 1, id => false) == 0, "no usable board: 0 keeps the run's board");

        // Card back and Coin.
        Check(RunCosmeticRolls.CardBack(7, new[] { 3, 1, 2 }) == RunCosmeticRolls.CardBack(7, new[] { 2, 3, 1 }), "a draw does not depend on the pool's order");
        Check(RunCosmeticRolls.CardBack(7, new int[0]) == 0 && RunCosmeticRolls.Coin(7, null) == 0 && RunCosmeticRolls.Coin(7, new[] { 0, -1 }) == 0,
            "an empty pool draws nothing (the player's own shows)");
        var backs = Enumerable.Range(1, 100).ToArray();
        Check(Enumerable.Range(0, 30).Select(seed => RunCosmeticRolls.CardBack(seed, backs)).Distinct().Count() > 15, "card backs vary between runs");
        Check(Enumerable.Range(0, 30).Count(seed => RunCosmeticRolls.CardBack(seed, backs) == RunCosmeticRolls.Coin(seed, backs)) < 5,
            "the card back and the Coin are separate draws");
    }
}
