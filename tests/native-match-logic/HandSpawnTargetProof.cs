using System;
using SabberStoneCore.Enums;
using SabberStoneCore.Presentation;

// 0.1.3: which effects send a new card to a hand. The native match names no public target for these (NativeMatch.SafeImpactTargets):
// the client's shrinks what it is given and leaves it so. Any other effect keeps its target. The packet itself is proved by the
// client-tier proof remix-013-hand-spawn-target.
internal static class HandSpawnTargetProof
{
    internal static void Run()
    {
        const string hand = "Own_SpawnToHand_Super.prefab:0123", blow = "Own_Missile_Super.prefab:0124";
        foreach (string prefab in new[] { hand, "SpawnToHand_FX.prefab:01", "Own_SpawntoHand.prefab:01", "Own_SpawninHand_Super.prefab:01" })
            Check(AuthoredSubSpells.IsHandSpawn(prefab), prefab + " sends a card to a hand");
        // The last one spells it only in its folder.
        foreach (string prefab in new[] { null, "", blow, "Own_SpawnToDeck_Super.prefab:01", "Own_BuffImpact_Small_Super.prefab:01",
            "Own_CardsInHand_Impact.prefab:01", "SpawnToHand/Own_Missile_Super.prefab:01" })
            Check(!AuthoredSubSpells.IsHandSpawn(prefab), prefab + " does not");

        var before = AuthoredSubSpells.Client;
        bool Starts(BlockType type, int option, int effect) => AuthoredSubSpells.StartsHandSpawn("CARD", type, option, effect);
        void Slots(string play, string[] additional, string[] options, string[] triggers, params string[] named) =>
            AuthoredSubSpells.Client = id => id == "CARD" ? new[] { new[] { play }, additional, options, triggers, named } : null;
        var none = Array.Empty<string>();
        try
        {
            Slots(hand, none, none, none);
            Check(Starts(BlockType.POWER, -1, 0), "a Battlecry's own hand spawn");
            Check(!Starts(BlockType.POWER, -1, 1) && !Starts(BlockType.POWER, -1, -1) && !Starts(BlockType.TRIGGER, -1, 0) && !Starts(BlockType.PLAY, -1, 0),
                "not its other blocks");
            Check(!AuthoredSubSpells.StartsHandSpawn("OTHER", BlockType.POWER, -1, 0), "nor a card the client does not know");
            Slots("", new[] { hand }, none, none);
            Check(Starts(BlockType.POWER, -1, 0) && Starts(BlockType.POWER, -1, 1), "the additional slot stands in for an empty first one");
            Slots(blow, none, none, new[] { blow, hand }, hand);
            Check(!Starts(BlockType.POWER, -1, 0), "a missile keeps its target, whatever sub-spell the card also has");
            Check(!Starts(BlockType.TRIGGER, -1, 0) && Starts(BlockType.TRIGGER, -1, 1), "a trigger by its slot");
            Slots(blow, none, new[] { blow, hand }, none);
            Check(!Starts(BlockType.POWER, 0, 0) && Starts(BlockType.POWER, 1, 0), "a Choose One by its option");
            AuthoredSubSpells.Client = null;
            Check(!Starts(BlockType.POWER, -1, 0), "no client, no answer");
        }
        finally { AuthoredSubSpells.Client = before; }
        Console.WriteLine("PASS hand spawns: told from every other effect, by the slot its block plays");
    }

    private static void Check(bool condition, string message) { if (!condition) throw new InvalidOperationException("TEST: " + message); }
}
