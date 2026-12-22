using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;

// "companions" (remix 9.14): {"player": [2, 5, 7], "boss": [2, 5, 7]}, the round from which each form stands beside its side (the first:
// the one it is found for). The player's is one kind for the whole run, each boss's another kind, drawn from the run's seed: nothing is
// saved. What they do is the engine's RemixCompanions. No block: no fight has them.
public sealed class RunCompanionOptions
{
    // The engine's CompanionKind, in its order (RunCompanionTests compares them).
    internal static readonly string[] Kinds = { "dragon", "beast", "elemental", "mech", "murloc", "undead", "demon", "naga", "totem", "quilboar" };
    private const int Forms = 3;
    private const long Draw = 0x434F4D50;

    public IReadOnlyList<int> Player, Boss;

    /// <summary>The player's companion in a round, as "dragon-2" (RemixCompanions.Id); null: not yet.</summary>
    public string PlayerAt(long seed, int round) => Key(Player, round, PlayerKind(seed));

    /// <summary>The boss's in a round: never the player's kind.</summary>
    public string BossAt(long seed, int round) =>
        Key(Boss, round, (PlayerKind(seed) + 1 + StableSeed.Index(StableSeed.Derive(seed, Draw, round), Kinds.Length - 1)) % Kinds.Length);

    private static int PlayerKind(long seed) => StableSeed.Index(StableSeed.Derive(seed, Draw), Kinds.Length);

    private static string Key(IReadOnlyList<int> from, int round, int kind)
    {
        int form = from.Count(r => r <= round);
        return form == 0 ? null : Kinds[kind] + "-" + form;
    }

    internal static RunCompanionOptions Parse(IDictionary<string, object> row, int rounds)
    {
        string unknown = row.Keys.FirstOrDefault(k => k != "about" && k != "player" && k != "boss");
        if (unknown != null) throw new InvalidDataException("companions: unknown key \"" + unknown + "\"");
        return new RunCompanionOptions { Player = Steps(row, "player", rounds), Boss = Steps(row, "boss", rounds) };
    }

    private static IReadOnlyList<int> Steps(IDictionary<string, object> row, string key, int rounds)
    {
        int[] steps = NpcWorldJson.List(row, key).Cast<object>().Select(Convert.ToInt32).ToArray();
        if (steps.Length > Forms || steps.Any(r => r < 1 || r > rounds) || steps.Zip(steps.Skip(1), (a, b) => a < b).Contains(false))
            throw new InvalidDataException("companions." + key + ": up to " + Forms + " rounds from 1 to " + rounds + ", going up");
        return steps;
    }
}
