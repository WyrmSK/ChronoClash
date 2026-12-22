using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using R = TriggerPresentationRules;

// remix 8.42 "animaciones sin blanco": the header Target of a sent TRIGGER block, one family per check. 8.39 sent Target 0 for
// every block whose rows never touch its Target; a block now names the card its own rows aim at, and only a block that aims at
// no character goes with 0. Entities 1-3 are the game and players, 4-9 heroes, 10+ minions, 50+ enchantments.
internal static class Fx842Tests
{
    private static void Check(bool ok, string name)
    {
        if (!ok) throw new Exception("FX 8.42: " + name);
        Console.WriteLine("PASS FX 8.42: " + name);
    }

    private static bool Character(int id) => id >= 4 && id < 50;
    private static R.AimRow Start(int source, int target, int type = R.TriggerBlock) => R.AimRow.BlockStart(type, source, target);
    private static R.AimRow End() => R.AimRow.BlockEnd();
    private static R.AimRow Tag(int entity, int tag = 44) => new R.AimRow { Entity = entity, Tag = tag };
    private static R.AimRow Meta(int type, int data, params int[] info) => new R.AimRow { MetaType = type, MetaData = data, Info = info };
    private static R.AimRow Enchant(int id, int attached) => new R.AimRow { Entity = id, Attached = attached, Created = true };
    private static R.AimRow Full(int id) => new R.AimRow { Entity = id, Created = true };
    private static int Aim(params R.AimRow[] rows) => R.AimedTarget(rows, 0, Character);

    internal static void Run(string root)
    {
        // Random damage from a trigger (Knife Juggler: the event's card is the summoned minion, the knife hits the hero).
        Check(Aim(Start(10, 11), Meta(R.MetaTarget, 10, 4), Meta(R.MetaDamage, 1, 4), Tag(4), End()) == 4,
            "Knife Juggler's knife names the character it hits, not the summoned minion");
        // A trigger fired by a spell whose random hits now carry their TARGET (Haleh after Deathborne: the header was the spell).
        Check(Aim(Start(10, 60), Meta(R.MetaTarget, 10, 12), Meta(R.MetaDamage, 1, 12), Tag(12),
                Meta(R.MetaTarget, 10, 5), Meta(R.MetaDamage, 1, 5), Tag(5), End()) == 12,
            "split hits of a trigger fired by a spell name their first victim");
        // Hits with no TARGET row at all still name the character hit, never the event's card.
        Check(Aim(Start(10, 60), Meta(R.MetaDamage, 1, 5), Tag(5), End()) == 5, "an untargeted hit names the character it hits");
        // Deathrattle with a random target, headed by the killer (Soldier of Ragnaros in combat).
        Check(Aim(Start(20, 13), Meta(R.MetaTarget, 20, 5), Meta(R.MetaDamage, 2, 5), Tag(5), End()) == 5,
            "a random-target Deathrattle names its victim, not the minion that killed it");
        // A Deathrattle whose header the engine left at 0 stays 0: the client reads its TARGET row.
        Check(Aim(Start(20, 0), Meta(R.MetaTarget, 20, 5), Meta(R.MetaDamage, 2, 5), End()) == 0, "a header of 0 is left alone");
        // Control steal (Sylvanas): no TARGET row in 8.39; the stolen minion's CONTROLLER change is the aim.
        Check(Aim(Start(20, 13), Tag(14, R.ControllerTag), Tag(14, 43), End()) == 14,
            "a steal names the stolen minion, not the minion that killed Sylvanas");
        Check(Aim(Start(20, 13), Meta(R.MetaTarget, 20, 14), Tag(14, R.ControllerTag), End()) == 14,
            "a steal with its TARGET row names the stolen minion");
        // A buff to another minion (the 8.39 report): the enchantment's ATTACHED is the aim.
        Check(Aim(Start(52, 15), Enchant(53, 16), Tag(16, 47), End()) == 16, "a buff names the minion it is attached to");
        // Resurrect from a trigger: a minion summoned with its TARGET row.
        Check(Aim(Start(21, 13), Full(17), Meta(R.MetaTarget, 21, 17), End()) == 17, "a revived minion with its TARGET row is the aim");
        // Nothing aimed at a character: Target 0, as in 8.39 (a draw, a card to the hand).
        Check(Aim(Start(21, 13), Tag(70, 49), End()) == 0, "a block that aims at no character goes with Target 0");
        // What is kept.
        Check(Aim(Start(10, 11), Tag(11, 47), End()) == 11, "a block that changes its Target keeps it");
        Check(Aim(Start(10, 11), Meta(R.MetaTarget, 10, 4)) == 11, "a block still open at the packet's end keeps its Target");
        Check(Aim(Start(10, 11, type: 3), Meta(R.MetaTarget, 10, 4), End()) == 11, "only TRIGGER blocks are re-aimed");
        Check(Aim(Start(10, 11), Start(30, 4), Meta(R.MetaTarget, 30, 4), Tag(4), End(), End()) == 0,
            "a nested block's aim is its own: the outer block has none");
        Check(Aim(Start(10, 11), Start(30, 11), End(), Meta(R.MetaTarget, 10, 4), End()) == 11,
            "a Target named by a nested block counts as touched");
        Check(Aim(Start(10, 11), Meta(R.MetaTarget, 7, 4), Meta(R.MetaDamage, 1, 5), End()) == 5,
            "a TARGET row of another source is not this block's aim");
        Check(Aim(Start(10, 11), Meta(R.MetaTarget, 0, 10, 4), End()) == 4, "the block's own source is never its aim");

        // Source pins: SendPowerHistory re-aims every TRIGGER block it sends and traces each change.
        string match = File.ReadAllText(Path.Combine(root, "plugin", "NativeMatch.cs"));
        Check(match.Contains("TriggerPresentationRules.AimedTarget(view, at, WireCharacter)") && match.Contains("TRIGGER_TARGET_AIMED"),
            "NativeMatch re-aims with the shared rule and logs TRIGGER_TARGET_AIMED");
        Check(!match.Contains("ClearUntouchedTriggerTargets"), "the 8.39 clearing step is gone");
    }
}
