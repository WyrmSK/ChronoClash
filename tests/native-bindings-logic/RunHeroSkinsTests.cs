// Remix: a run's random hero skin (RunHeroSkins): which skins a class can show and the seeded roll. Client-free.
internal static class RunHeroSkinsTests
{
    private static void Check(bool ok, string name)
    {
        if (!ok) throw new Exception("run hero skins: " + name);
        Console.WriteLine("PASS run hero skins: " + name);
    }

    internal static void Run()
    {
        string[] classes = { "HERO_01", "HERO_02", "HERO_03", "HERO_04", "HERO_05", "HERO_06", "HERO_07", "HERO_08", "HERO_09" };
        foreach (string hero in classes)
        {
            var skins = RunHeroSkins.Candidates(hero, null);
            Check(skins.Count > 10 && skins.All(s => HeroSkinData.All[s].BaseHero == hero) && !skins.Contains(hero)
                && skins.SequenceEqual(skins.OrderBy(s => s, StringComparer.Ordinal)),
                hero + ": " + skins.Count + " skins of its own class, the base hero left out, in a fixed order");
        }

        Check(RunHeroSkins.Roll("HERO_05", 12345, null) == RunHeroSkins.Roll("HERO_05", 12345, null), "the same seed rolls the same skin");
        var rolled = Enumerable.Range(0, 200).Select(seed => RunHeroSkins.Roll("HERO_05", seed, null)).ToList();
        Check(rolled.All(s => s != null && HeroSkinData.All[s].BaseHero == "HERO_05"), "every roll is a Hunter skin");
        Check(rolled.Distinct().Count() > 20, "200 runs show many different skins (" + rolled.Distinct().Count() + ")");

        // Only what the running client knows: the skin and its Hero Power.
        string pick = RunHeroSkins.Candidates("HERO_08", null)[0];
        Func<string, bool> onlyOne = id => id == pick || id == HeroSkinData.All[pick].Power;
        Check(RunHeroSkins.Candidates("HERO_08", onlyOne).SequenceEqual(new[] { pick }) && RunHeroSkins.Roll("HERO_08", 99, onlyOne) == pick,
            "a client that knows one Mage skin rolls that one");
        Func<string, bool> noPower = id => id == pick;
        Check(RunHeroSkins.Candidates("HERO_08", noPower).Count == (string.IsNullOrEmpty(HeroSkinData.All[pick].Power) ? 1 : 0),
            "a skin whose Hero Power the client lacks is left out");
        Check(RunHeroSkins.Roll("HERO_08", 99, id => false) == null && RunHeroSkins.Roll(null, 1, null) == null && RunHeroSkins.Roll("NOPE", 1, null) == null,
            "no skin known (or no class): no roll, the run keeps the favourite skin");
    }
}
