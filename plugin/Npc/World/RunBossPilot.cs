using System;
using System.IO;
using System.Linq;
using SabberStoneCore.Model;

// A mission keeps its client presentation and uses the shared NPC planner with its own deck.
internal static class RunBossPilot
{
    private static readonly Personality Mission = new Personality(0, 0, 0, 0, new EmoteProfile(0, 0), .35, 0, 0);

    // The shipped skill tiers (data/npc/skills-v1.json), read once from the embedded copy. A boss met while no opponent world
    // is installed scales by round and difficulty from these, as one met with a world does from the world's. Null in a host
    // that embeds no copy (the test harness passes its own catalog).
    private static bool shippedRead;
    private static SkillCatalog shipped;
    internal static SkillCatalog Shipped
    {
        get
        {
            if (!shippedRead) { shippedRead = true; shipped = ReadShipped(); }
            return shipped;
        }
    }

    private static SkillCatalog ReadShipped()
    {
        using (var stream = typeof(RunBossPilot).Assembly.GetManifestResourceStream(SkillCatalog.ResourceName))
        {
            if (stream == null) return null;
            using (var reader = new StreamReader(stream)) return SkillCatalog.Parse(reader.ReadToEnd());
        }
    }

    // remix 8.38: a run boss thinks at most RunTurnSearchSeconds a turn (no new search after RunTurnWallSeconds). The shipped
    // tiers allow 45 s (55 s wall); a late boss with its relics and plan swaps searches slowly (2 nodes/ms), so the final bosses
    // spent 45 s a turn on the clock and the user waited a minute per turn. The node budgets stay; only the live clock is capped.
    internal const double RunTurnSearchSeconds = 12, RunTurnWallSeconds = 16;

    internal static SkillProfile Clocked(SkillProfile skill)
    {
        if (skill == null) return null;
        return new SkillProfile(skill.Id, skill.Tier, skill.RatingMin, skill.RatingMax, ClockedBudget(skill.Budget), skill.Temperature,
            skill.TopN, skill.ReplyBlendScale, skill.Mistakes, skill.SoftmaxMaxValueLoss) { PersonalityStyle = skill.PersonalityStyle };
    }

    internal static Budget ClockedBudget(Budget b)
    {
        double search = b.TurnSearchSeconds > 0 ? Math.Min(b.TurnSearchSeconds, RunTurnSearchSeconds) : RunTurnSearchSeconds;
        double wall = b.TurnWallSeconds > 0 ? Math.Min(b.TurnWallSeconds, RunTurnWallSeconds) : RunTurnWallSeconds;
        return new Budget(b.TurnNodes, b.PlanNodes, b.LethalNodes, b.ReplyK, b.ReplyL, b.ReplyR, b.OwnBeamWidth, b.Dedupe,
            search, wall, b.Brain);
    }

    internal static IFrameSlicedGoldenPilot Create(EncounterSpec encounter, int seed, string difficultyId,
        SkillCatalog catalog, out NpcProfile profile)
    {
        string hero = encounter.NpcHero;
        string id = "run-boss:" + hero;
        int round = Math.Max(1, Math.Min(8, encounter.PlayerBossesDefeated + 1));
        var deck = new NpcDeckEntry(id, 1, encounter.NpcName ?? Cards.FromId(hero).Name, Cards.FromId(hero).Class.ToString(),
            hero, "run", "admitted", null, new NpcDeckTags(DeckArchetype.Midrange, 3, 3, 0, 3, LadderBand.Bronze, LadderBand.Legend),
            // Its extra starting hand (remix 8.19) is its deck's cards too: the plan sees every card it fights with.
            null, encounter.NpcDeck.Concat(encounter.NpcHand ?? Array.Empty<string>()).GroupBy(card => card, StringComparer.Ordinal).Select(cards => new NpcDeckCard(cards.Key, cards.Count())),
            Array.Empty<NpcDeckSideboard>());
        // With an empty deck, Derive supplies the same baseline weights and empty card rules.
        DeckPlan plan = AutoDeckPlan.Derive(deck);
        SkillCatalog tiers = catalog ?? Shipped;
        SkillProfile skill = null;
        if (tiers?.Tiers.Count > 0)
        {
            int tier = (round - 1) * (tiers.Tiers.Count - 1) / 7;
            int position = (round - 1) * LadderRules.LegendIndex / 7;
            skill = NpcDifficulties.Find(difficultyId).Apply(tiers.Tiers[tier], tiers.Tiers[0], position);
            skill = Clocked(skill);
        }
        profile = new NpcProfile(id, 1, deck.Name, deck.Id, null, 0, Mission, skill?.Budget ?? ClockedBudget(NpcCatalog.All[0].Budget), plan.Id);
        return skill == null ? (IFrameSlicedGoldenPilot)new GoldenPilot(profile, plan) : SkilledPilot.Wrap(profile, skill, seed, plan);
    }
}
