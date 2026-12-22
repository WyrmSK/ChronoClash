// Remix: the aura behind each offered card on the Dungeon Run treasure screen (plugin/RunOfferAuraRules.cs; drawn by
// NativeRunOfferAuras with the client's rarity bursts). Which option gets which aura, and which offer option a slot shows.
// Client-free.
internal static class RunOfferAuraTests
{
    private static void Check(bool ok, string name)
    {
        if (!ok) throw new Exception("run offer aura: " + name);
        Console.WriteLine("PASS run offer aura: " + name);
    }

    internal static void Run()
    {
        string[] shown = { "epic", "legendary", "mythic" };
        Check(RunOfferAuraRules.AuraOf("CardPick", new[] { "legendary" }, shown) == "legendary", "a legendary affix gets the legendary aura");
        // remix.8.3.1: the aura follows the card's rarity (TAG_RARITY), not its affix.
        Check(RunOfferAuraRules.RarityTier(5) == "legendary" && RunOfferAuraRules.RarityTier(4) == "epic" && RunOfferAuraRules.RarityTier(3) == "rare"
            && RunOfferAuraRules.RarityTier(1) == "common" && RunOfferAuraRules.RarityTier(2) == "common" && RunOfferAuraRules.RarityTier(0) == null,
            "card rarity to aura tier");
        Check(RunOfferAuraRules.AuraOf("CardPick", new[] { RunOfferAuraRules.RarityTier(5) }, shown) == "legendary",
            "a legendary card gets the legendary aura whatever its affix");
        Check(RunOfferAuraRules.AuraOf("Draft", new[] { "epic" }, shown) == "epic" && RunOfferAuraRules.AuraOf("LootPick", new[] { "mythic" }, shown) == "mythic",
            "epic and mythic affixes get their own auras");
        Check(RunOfferAuraRules.AuraOf("CardPick", new[] { "common" }, shown) == null && RunOfferAuraRules.AuraOf("CardPick", new[] { "rare" }, shown) == null,
            "common and rare affixes get none (rare looks like the burst every option has)");
        Check(RunOfferAuraRules.AuraOf("CardPick", null, shown) == null && RunOfferAuraRules.AuraOf("CardPick", new string[] { null }, shown) == null,
            "a card without an affix gets none");
        Check(RunOfferAuraRules.AuraOf("PassiveTreasure", new[] { "rare", null, "legendary", "epic" }, shown) == "legendary",
            "an option with several affixes shows its highest tier");
        Check(RunOfferAuraRules.AuraOf("CardPick", new[] { "mythic", "epic" }, new[] { "epic" }) == null,
            "a lower tier does not stand in for a highest tier that has no aura");
        Check(RunOfferAuraRules.AuraOf("CardPick", new[] { "unknown" }, shown) == null, "an unknown tier gets none");
        Check(RunOfferAuraRules.AuraOf("CardRemove", null, shown) == RunOfferAuraRules.Remove
            && RunOfferAuraRules.AuraOf("CardRemove", new[] { "legendary" }, shown) == RunOfferAuraRules.Remove,
            "every option of a card removal gets the removal aura, whatever its affixes");
        Check(RunOfferAuraRules.AuraOf("LegendaryGift", new[] { "legendary" }, null) == null, "no shown tiers: no aura");
        // remix 8.39 (8.37's plain visit cards rolled back): a visit's cards (the run's Shop offer) get their aura like any offer.
        Check(RunOfferAuraRules.AuraOf("Shop", new[] { "legendary" }, shown) == "legendary" && RunOfferAuraRules.AuraOf("Shop", new[] { "mythic", "epic" }, shown) == "mythic"
            && RunOfferAuraRules.AuraOf("Shop", new[] { "rare" }, shown) == null,
            "a visit's card gets the aura of its highest shown tier again");
        // remix 8.43: a page a turn brought (within TurnWindow seconds) shows its cards at once; a visit's first page, another
        // offer, or a turn long ago keeps the client's intro and the auras.
        Check(RunOfferAuraRules.PlainIntro("Shop", 0.2f) && !RunOfferAuraRules.PlainIntro("Shop", -1f) && !RunOfferAuraRules.PlainIntro("Shop", RunOfferAuraRules.TurnWindow + 0.1f)
            && !RunOfferAuraRules.PlainIntro("CardPick", 0.2f) && !RunOfferAuraRules.PlainIntro("Lab", 0.2f),
            "a turned visit page comes in plain; the first page and every other offer keep the intro");
        Check(RunOfferAuraRules.Highest(new[] { "epic", "mythic", "rare" }) == "mythic" && RunOfferAuraRules.Highest(null) == null,
            "tiers rank common < rare < epic < legendary < mythic");

        // remix 8.44: a relic offer shows the relic's run rarity, every tier (common white, rare blue, epic purple, legendary gold).
        Check(RunOfferAuraRules.RelicAura("PassiveTreasure", new[] { "common" }) == "common" && RunOfferAuraRules.RelicAura("ActiveTreasure", new[] { "rare" }) == "rare"
            && RunOfferAuraRules.RelicAura("BossRelic", new[] { "epic" }) == "epic" && RunOfferAuraRules.RelicAura("PassiveTreasure", new[] { "legendary" }) == "legendary",
            "a relic offer shows each relic rarity's aura");
        Check(RunOfferAuraRules.RelicAura("CardPick", new[] { "legendary" }) == null && RunOfferAuraRules.RelicAura("Shop", new[] { "epic" }) == null,
            "only relic offers use the relic rarity");
        Check(RunOfferAuraRules.RelicAura("PassiveTreasure", new string[] { null }) == null && RunOfferAuraRules.RelicAura("PassiveTreasure", null) == null,
            "a relic without a run rarity falls back to the card aura");

        // remix 9.8: an offered card comes in under its burst: not there while the burst only begins, then growing, then its own size.
        float cover = RunOfferAuraRules.CoverSeconds, end = cover + RunOfferAuraRules.GrowSeconds;
        Check(RunOfferAuraRules.EntrySize(0f) == 0f && RunOfferAuraRules.EntrySize(cover - 0.001f) == 0f && Math.Abs(RunOfferAuraRules.EntrySize(cover) - 0.7f) < 0.001f
            && RunOfferAuraRules.EntrySize(end) == 1f && RunOfferAuraRules.EntrySize(9f) == 1f
            && Enumerable.Range(0, 25).Select(i => RunOfferAuraRules.EntrySize(cover + i * 0.01f)).All(size => size >= 0.699f && size < 1.1f),
            "a card is hidden until its burst is out, then grows to its own size");

        var options = new List<IList<string>> { new List<string> { "A" }, new List<string> { "B" }, new List<string> { "C" } };
        Check(RunOfferAuraRules.OptionIndex(options, 1, "B") == 1, "a slot shows the option of its own index");
        Check(RunOfferAuraRules.OptionIndex(options, 0, "C") == 2, "a slot whose card leads another option shows that option");
        Check(RunOfferAuraRules.OptionIndex(options, 2, null) == 2 && RunOfferAuraRules.OptionIndex(options, 1, "Z") == 1,
            "an unknown card keeps the slot's index");
        Check(RunOfferAuraRules.OptionIndex(options, 5, "Z") == -1 && RunOfferAuraRules.OptionIndex(null, 0, "A") == -1
            && RunOfferAuraRules.OptionIndex(new List<IList<string>>(), 0, "A") == -1, "nothing fits: -1");
    }
}
