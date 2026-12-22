using System.Collections.Generic;
using System.IO;

// The run's cosmetics (definition block "cosmetics", remix.7). Cosmetic only: the engine plays the class's base hero and
// the run's rules whatever these say. An absent block or key keeps today's behaviour (the player's own cosmetics, the
// run's own board and mission). "random" draws once per run, when it starts, from what the client knows (the plugin's
// RunHeroSkins / RunCosmeticRolls); a future unlock system replaces the pool, not the setting.
//
//   "cosmetics": { "heroSkin": "random", "cardBack": "random", "coin": "random", "board": "themed", "bossVoices": true }
public sealed class RunCosmeticOptions
{
    public bool RandomHeroSkin, RandomCardBack, RandomCoin;
    // "board": "themed": each boss fight on its adventure's board (the plugin's RunBoards); "run" (default): client.board.
    public bool ThemedBoards;
    // "bossVoices": each boss fight on its boss's own client mission, so the client's script voices the boss (RunBossVoices).
    // remix 8.17: the lines themselves are cut while RunQuoteRules.QuotesOff is on (NativeRunQuotes); the mission stays.
    public bool BossVoices;

    public bool Any => RandomHeroSkin || RandomCardBack || RandomCoin || ThemedBoards || BossVoices;

    public static RunCosmeticOptions Parse(IDictionary<string, object> root)
    {
        var options = new RunCosmeticOptions();
        if (root == null || !root.TryGetValue("cosmetics", out object value) || value == null) return options;
        IDictionary<string, object> block = NpcWorldJson.Object(value);
        foreach (string key in block.Keys)
            if (key != "heroSkin" && key != "cardBack" && key != "coin" && key != "board" && key != "bossVoices")
                throw new InvalidDataException("cosmetics: unknown key " + key);
        options.RandomHeroSkin = Choice(block, "heroSkin", "player", "random");
        options.RandomCardBack = Choice(block, "cardBack", "player", "random");
        options.RandomCoin = Choice(block, "coin", "player", "random");
        options.ThemedBoards = Choice(block, "board", "run", "themed");
        options.BossVoices = NpcWorldJson.Boolean(block, "bossVoices");
        return options;
    }

    // True for `other`, false for `fallback` (also when absent); anything else is refused.
    private static bool Choice(IDictionary<string, object> block, string key, string fallback, string other)
    {
        string value = NpcWorldJson.Text(block, key, false) ?? fallback;
        if (value != fallback && value != other)
            throw new InvalidDataException("cosmetics." + key + " must be \"" + fallback + "\" or \"" + other + "\": " + value);
        return value == other;
    }
}
