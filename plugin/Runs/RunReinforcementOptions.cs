using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;

// "reinforcements" (remix 9.17): {"player": 3, "boss": 3}, the round from which each side can call one once a fight (0: never). The
// player's is one hero for the whole run, never its own class's; each boss's is a villain, never the boss itself. Both are drawn from
// the run's seed: nothing is saved. What they do is the engine's RemixReinforcements. No block: no fight has them.
public sealed class RunReinforcementOptions
{
    // The engine's ReinforcementKind, in its order (RunReinforcementTests compares them), each with what it never joins: the player's
    // class, or the boss's own heroes.
    private static readonly KeyValuePair<string, string[]>[] Heroes = {
        Of("illidan", "DEMONHUNTER"), Of("valeera", "ROGUE"), Of("jaina", "MAGE"), Of("malfurion", "DRUID"), Of("anduin", "PRIEST"), Of("thrall", "SHAMAN"),
        Of("guldan", "WARLOCK"), Of("garrosh", "WARRIOR"), Of("rexxar", "HUNTER"), Of("uther", "PALADIN"), Of("arthas", "DEATHKNIGHT") };
    private static readonly KeyValuePair<string, string[]>[] Villains = {
        Of("sharky", "DALA_BOSS_23h"), Of("sthara", "GILA_BOSS_45h"), Of("lanathel", "ICCA05_001"), Of("hagatha", "GILA_BOSS_61h"), Of("rafaam", "LOEA15_1", "LOEA16_1"),
        Of("gnomenapper", "GILA_BOSS_26h"), Of("bazhial", "ULDA_BOSS_52h"), Of("zaraam", "ULDA_BOSS_60h"), Of("cyanigosa", "DALA_BOSS_49h"), Of("twins", "LOOTA_BOSS_15h", "LOOTA_BOSS_32h") };
    private const long Draw = 0x5245494E;

    internal static IEnumerable<string> Kinds => Heroes.Concat(Villains).Select(k => k.Key);
    internal static IEnumerable<string> HeroKinds => Heroes.Select(k => k.Key);

    public int Player, Boss;

    /// <summary>The player's in a round, as "jaina" (RemixReinforcements.Named); null: not yet.</summary>
    public string PlayerAt(long seed, string playerClass, int round) => Player == 0 || round < Player ? null : Pick(Heroes, playerClass, StableSeed.Derive(seed, Draw));

    /// <summary>The boss's in a round, for the hero that boss is.</summary>
    public string BossAt(long seed, string bossHero, int round) => Boss == 0 || round < Boss ? null : Pick(Villains, bossHero, StableSeed.Derive(seed, Draw, round));

    private static string Pick(KeyValuePair<string, string[]>[] from, string never, int seed)
    {
        string[] left = from.Where(k => !k.Value.Contains(never)).Select(k => k.Key).ToArray();
        return left[StableSeed.Index(seed, left.Length)];
    }

    private static KeyValuePair<string, string[]> Of(string kind, params string[] never) => new KeyValuePair<string, string[]>(kind, never);

    internal static RunReinforcementOptions Parse(IDictionary<string, object> row, int rounds)
    {
        string unknown = row.Keys.FirstOrDefault(k => k != "about" && k != "player" && k != "boss");
        if (unknown != null) throw new InvalidDataException("reinforcements: unknown key \"" + unknown + "\"");
        int From(string key)
        {
            int round = NpcWorldJson.Integer(row, key, 0);
            return round >= 0 && round <= rounds ? round : throw new InvalidDataException("reinforcements." + key + ": a round from 1 to " + rounds + ", or 0");
        }
        return new RunReinforcementOptions { Player = From("player"), Boss = From("boss") };
    }
}
