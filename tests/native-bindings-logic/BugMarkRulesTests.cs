// remix 8.11: the bug mark's block, the turn-end line and the FX gap rule (plugin/BugMarkRules.cs), which
// remix/tools/log_triage.py reads. Client-free.
internal static class BugMarkRulesTests
{
    private static void Check(bool ok, string name)
    {
        if (!ok) throw new Exception("bug mark: " + name);
        Console.WriteLine("PASS bug mark: " + name);
    }

    internal static void Run()
    {
        string block = BugMarkRules.Block(3, "match run:41b6 turn 7", new[] {
            new KeyValuePair<string, string>("player", "Jaina: health 22\nsecond line"),
            new KeyValuePair<string, string>("options", null) });
        string[] lines = block.Split('\n');
        Check(lines.Length == 4 && lines[0] == "BUG_MARK #3 match run:41b6 turn 7" && lines[3] == "BUG_MARK end #3",
            "a block: a first line with the number and the summary, the fields, an end line");
        Check(lines[1].StartsWith("  player: ") && lines[2] == "  options: -", "one indented line per field; a missing value is '-'");
        Check(BugMarkRules.OneLine("a\r\nb\tc") == "a / b c" && BugMarkRules.OneLine(new string('x', 3000)).Length == 2000,
            "a value stays on one line and is cut at 2000 characters");
        Check(!BugMarkRules.Block(1, "x\ny", null).Split('\n')[0].Contains("\n") && BugMarkRules.Block(1, "x\ny", null).Split('\n').Length == 2,
            "a summary with a line break stays on the first line");

        var ring = new BugMarkRules.Ring(3);
        foreach (string line in new[] { "a", "b", "c", "d", null }) ring.Add(line);
        Check(string.Join(",", ring.Lines) == "b,c,d", "the ring keeps the last lines, oldest first");
        ring.Clear();
        Check(ring.Lines.Count == 0, "a new match empties the ring");

        string stuck = BugMarkRules.TurnEnd("run:1c57", 6, 3, 6, 2, 25.04, 41.5);
        Check(stuck == "PLAYER_TURN_END match=run:1c57 turn=6 mana=3/6 options=2 idle=25.0s turnTime=41.5s stuck=likely", "the turn-end line: " + stuck);
        Check(!BugMarkRules.TurnEnd("m", 1, 0, 1, 2, 60, 60).Contains("stuck") && !BugMarkRules.TurnEnd("m", 1, 2, 2, 0, 60, 60).Contains("stuck")
            && !BugMarkRules.TurnEnd("m", 1, 2, 2, 2, 19.9, 30).Contains("stuck"), "no mana, no options, or a short wait: not stuck");
        Check(BugMarkRules.Stuck(1, 1, BugMarkRules.StuckSeconds) && BugMarkRules.StuckSeconds == 20, "20 s with mana and options left: likely stuck");

        Check(BugMarkRules.FxGap("Spell.ActivateState", null, true, "NullReferenceException: x") == "threw NullReferenceException: x", "a hook that threw is a gap");
        Check(BugMarkRules.FxGap("SpellManager.CreateSpell", "Assets/Fx/Fireball.prefab", false, null) == "spell did not load", "a spell that did not load is a gap");
        Check(BugMarkRules.FxGap("SubSpellController.OnSubSpellLoadAttempted", "abc", false, null) == "sub-spell did not load", "a sub-spell that did not load is a gap");
        Check(BugMarkRules.FxGap("SpellManager.CreateSpell", "", false, null) == null && BugMarkRules.FxGap("SpellManager.CreateSpell", "x", true, null) == null
            && BugMarkRules.FxGap("PowerSpellController.ActivatePowerSpell", "x", false, null) == null
            && BugMarkRules.FxGap("SpellManager.GetSpell", "x", false, null) == null && BugMarkRules.FxGap(null, "x", false, null) == null,
            "no prefab, a spell that loaded, a cache lookup, or a stage that may have no spell: not a gap");
        Check(BugMarkRules.FxGapLine("run:1", "SpellManager.CreateSpell", "EX1_277", "a\nb", "spell did not load")
            == "FX_GAP match=run:1 stage=SpellManager.CreateSpell card=EX1_277 prefab=a / b why=spell did not load", "the FX_GAP line");
        Check(BugMarkRules.FxGapLine("run:1", "AttackSpellController.OnProcessTaskList", "KAR_005", null, "threw NullReferenceException: x", "  at A.B ()\r\n  at C.D ()")
            == "FX_GAP match=run:1 stage=AttackSpellController.OnProcessTaskList card=KAR_005 prefab=- why=threw NullReferenceException: x stack=at A.B () /   at C.D ()",
            "a gap that threw carries its stack on the same line");
        Check(BugMarkRules.FxGapKey("m", "s", "c", "p", "w") != BugMarkRules.FxGapKey("m", "s", "c2", "p", "w"), "one key per card and effect");
    }
}
