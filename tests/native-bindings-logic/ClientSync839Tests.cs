using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;

// remix 8.39 client sync, the client-free rules: a starting-hand gift held until the opening MAIN_READY (an invisible Coin),
// a TRIGGER block that never touches its Target sent without one (a buff's FX flew to the enemy), the engine's skull mark,
// and source pins that NativeMatch and the bridge apply them.
internal static class ClientSync839Tests
{
    private static void Check(bool ok, string name)
    {
        if (!ok) throw new Exception("client sync 8.39: " + name);
        Console.WriteLine("PASS client sync 8.39: " + name);
    }

    // A row of the stand-in history: entity, a creation flag, or the game's opening STEP=MAIN_READY.
    private sealed record Row(int Entity, bool Creation = false, bool Ready = false, string Name = "");

    private static int Defer(List<Row> rows, ISet<int> staged, List<Row> held) =>
        OpeningHandRules.Defer(rows, staged, held, row => row.Entity, row => row.Creation, row => row.Ready);

    internal static void Run(string root)
    {
        // The Mana blessing's Coin (entity 70) staged for a player going first: its rows wait for the opening MAIN_READY.
        var staged = new HashSet<int> { 70 };
        var held = new List<Row>();
        var rows = new List<Row> { new(70, Creation: true, Name: "full"), new(2, Name: "mulligan"), new(70, Name: "zone hand"),
            new(70, Name: "position"), new(1, Ready: true, Name: "ready"), new(2, Name: "draw") };
        int released = Defer(rows, staged, held);
        Check(released == 2 && rows.Select(r => r.Name).SequenceEqual(new[] { "full", "mulligan", "ready", "zone hand", "position", "draw" }),
            "a starting-hand gift's rows follow the opening MAIN_READY, its creation stays where it was");
        Check(staged.Count == 0 && held.Count == 0, "once MAIN_READY is out the rule stands down");
        var later = new List<Row> { new(70, Name: "played") };
        Check(Defer(later, staged, held) == 0 && later.Count == 1, "after the opening, the card's rows pass untouched");

        // A packet that ends before MAIN_READY keeps the gift's rows for the next one.
        staged = new HashSet<int> { 70, 71 };
        held = new List<Row>();
        var first = new List<Row> { new(70, Name: "zone hand"), new(3, Name: "other") };
        Check(Defer(first, staged, held) == 0 && first.Count == 1 && first[0].Name == "other" && held.Count == 1,
            "rows before a MAIN_READY that has not come yet are held");
        var second = new List<Row> { new(71, Name: "boss gift"), new(1, Ready: true, Name: "ready") };
        Check(Defer(second, staged, held) == 2 && second.Select(r => r.Name).SequenceEqual(new[] { "ready", "zone hand", "boss gift" }),
            "held rows and this packet's come out after MAIN_READY, in their order");
        Check(Defer(new List<Row> { new(5) }, new HashSet<int>(), new List<Row>()) == 0, "with nothing staged nothing moves");

        // A TRIGGER block keeps its Target only when its rows touch it (Knife Juggler's knife flew to the summoned minion).
        Check(TriggerPresentationRules.KeepsTarget(0, new HashSet<int>()), "no Target, nothing to clear");
        Check(TriggerPresentationRules.KeepsTarget(73, new HashSet<int> { 73, 71 }), "a trigger that changes its Target keeps it");
        Check(!TriggerPresentationRules.KeepsTarget(73, new HashSet<int> { 71 }), "a trigger whose effect lands elsewhere loses it");

        // The skull from the engine's numbers: the client's own rule with the damage the engine says the hit deals.
        Check(SkullPreviewRules.For(6, 6, false, true) == SkullPreviewRules.Mark.Skull, "a hit that empties the Health shows the skull");
        Check(SkullPreviewRules.For(6, 4, false, true) == SkullPreviewRules.Mark.Skull, "Goldrinn's doubled hit (3 ATK, 6 damage) kills a 4 Health minion: skull");
        Check(SkullPreviewRules.For(3, 4, false, true) == SkullPreviewRules.Mark.None, "a hit that leaves Health shows nothing");
        Check(SkullPreviewRules.For(0, 1, false, true) == SkullPreviewRules.Mark.None, "Immune or a Divine Shield (no damage) shows nothing");
        Check(SkullPreviewRules.For(0, 1, true, true) == SkullPreviewRules.Mark.None, "a poisonous hit on a Divine Shield shows nothing");
        Check(SkullPreviewRules.For(1, 5, true, true) == SkullPreviewRules.Mark.Poison, "a poisonous hit on a minion shows the splat");
        Check(SkullPreviewRules.For(1, 30, true, false) == SkullPreviewRules.Mark.None, "a poisonous hit that leaves a hero alive shows nothing");
        Check(SkullPreviewRules.For(30, 30, true, false) == SkullPreviewRules.Mark.Poison, "the client draws a poisonous lethal hit on a hero as its splat");
        Check(SkullPreviewRules.Client(true, true, false, true) == SkullPreviewRules.Mark.Skull
            && SkullPreviewRules.Client(false, true, false, true) == SkullPreviewRules.Mark.None
            && SkullPreviewRules.Client(true, false, true, true) == SkullPreviewRules.Mark.Poison,
            "the drift line reads the client's own decision");

        // Source pins: NativeMatch applies each rule to every packet it sends, and the bridge installs the skull preview.
        string match = File.ReadAllText(Path.Combine(root, "plugin", "NativeMatch.cs"));
        int send = match.IndexOf("private void SendPowerHistory(", StringComparison.Ordinal);
        string body = match.Substring(send, match.IndexOf("send(19, packet)", send, StringComparison.Ordinal) - send);
        foreach (var step in new[] { "DeferStartingHand(packet);", "AimUntouchedTriggerTargets(packet);", "PlaceTransformedInPlay(packet);" })
            Check(body.Contains(step), "SendPowerHistory runs " + step);
        Check(body.IndexOf("PlaceTransformedInPlay", StringComparison.Ordinal) < body.IndexOf("PrepareDormantEntries", StringComparison.Ordinal),
            "a transformed minion is placed before Dormant entries are prepared");
        Check(match.Contains("IdentifyStagedStartingHand();"), "the staged starting hand is read when the match starts");
        Check(File.ReadAllText(Path.Combine(root, "plugin", "ClientBridge.cs")).Contains("NativeSkullPreview.Initialize(harmony, logger);"),
            "the bridge installs the skull preview");
    }
}
