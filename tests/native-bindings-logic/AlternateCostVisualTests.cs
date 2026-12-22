// remix.8.3.1: Call the Threshfleet! (TLC_241t) back in hand under Elixir of Vile showed its mana gem. Client-free model of
// Actor.ActivateAlternateCost / DeactivateAllSpells bookkeeping (AlternateCostVisualRules) and the source pin of its hook.
internal static class AlternateCostVisualTests
{
    private const int Health = 1, Armor = 2, Hand = 3, Play = 1;

    private static void Check(bool ok, string name)
    {
        if (!ok) throw new Exception("alternate cost visual: " + name);
        Console.WriteLine("PASS alternate cost visual: " + name);
    }

    internal static void Run(string root)
    {
        // A new Health-cost spell in hand: a fresh actor (MANA, INVALID) births the visual.
        Check(AlternateCostVisualRules.Births(AlternateCostVisualRules.Mana, AlternateCostVisualRules.NoZone, Health, Hand),
            "a fresh actor births the Health visual in hand");
        // Cast: DeactivateAllSpells turns it off but the stale pair still says (HEALTH, HAND). Back in hand on the same actor,
        // ActivateAlternateCost sees no change: the bug, the mana gem shows.
        Check(!AlternateCostVisualRules.Births(Health, Hand, Health, Hand), "the stale pair blocks the visual of a spell back in hand");
        // With the pair forgotten after DeactivateAllSpells, the return births it again.
        Check(AlternateCostVisualRules.Births(AlternateCostVisualRules.Mana, AlternateCostVisualRules.NoZone, Health, Hand),
            "a forgotten pair births the Health visual again");
        Check(AlternateCostVisualRules.Births(Health, Hand, Armor, Hand) && AlternateCostVisualRules.Births(Health, Play, Health, Hand),
            "a new cost type or zone still births by itself");
        Check(AlternateCostVisualRules.Mana == 0 && AlternateCostVisualRules.NoZone == 0,
            "the forgotten pair is TAG_CARD_ALTERNATE_COST.MANA and TAG_ZONE.INVALID, a fresh actor's values");

        // The hook: a postfix on Actor.DeactivateAllSpells that writes both fields, only in a native match.
        string bridge = File.ReadAllText(Path.Combine(root, "plugin", "ClientBridge.cs"));
        Check(bridge.Contains("AccessTools.Method(typeof(Actor), \"DeactivateAllSpells\", Type.EmptyTypes)")
            && bridge.Contains("postfix: new HarmonyMethod(typeof(ClientBridge), nameof(ForgetAlternateCostVisual))"),
            "ClientBridge installs the postfix on Actor.DeactivateAllSpells");
        int hook = bridge.IndexOf("private static void ForgetAlternateCostVisual(", StringComparison.Ordinal);
        string body = hook < 0 ? "" : bridge.Substring(hook, Math.Min(700, bridge.Length - hook));
        Check(body.Contains("ref TAG_CARD_ALTERNATE_COST ___m_lastCardAlternateCostType")
            && body.Contains("ref TAG_ZONE ___m_lastCardAlternateCostZone")
            && body.Contains("if (!staged || match == null) return;")
            && body.Contains("AlternateCostVisualRules.Mana") && body.Contains("AlternateCostVisualRules.NoZone"),
            "the postfix forgets both fields, in a native match only");
    }
}
