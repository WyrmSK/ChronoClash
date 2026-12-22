using SabberStoneCore.Model;

// The simulated player's pilot: RunBossPilot.Create's recipe (AutoDeckPlan from the deck, the shipped skill tiers,
// SkilledPilot.Wrap at Hard), on the player's hero and run deck, at one fixed skill tier for every round, or with "same"
// at the tier the boss of that round gets, so both sides play at the same strength.
//
// Against a boss whose hero class has no class population (CardFrequencies; a NEUTRAL boss hero), this pilot cannot
// model the boss's hand: its search throws on every decision. FightRunner then plays the player with the plain ladder
// search instead (LegacyAgainst); the live game never meets this, as there the player is a human.
namespace RunSim
{
    internal static class SimPilots
    {
        // Whether the player's golden pilot cannot model this boss (no class population for its hero's class).
        internal static bool LegacyAgainst(string bossHero) => CardFrequencies.ForOrEmpty(Cards.FromId(bossHero).Class).Count == 0;

        internal static readonly string[] Tiers = { "novice", "casual", "regular", "skilled", "expert", "master", "elite" };

        internal static IFrameSlicedGoldenPilot Player(EncounterSpec fight, int seed, string skill, out NpcProfile profile)
        {
            string hero = fight.PlayerHero;
            string id = "run-player:" + hero;
            var deck = new NpcDeckEntry(id, 1, "Player", Cards.FromId(hero).Class.ToString(), hero, "run", "admitted", null,
                new NpcDeckTags(DeckArchetype.Midrange, 3, 3, 0, 3, LadderBand.Bronze, LadderBand.Legend), null,
                fight.PlayerDeck.GroupBy(card => card, StringComparer.Ordinal).Select(cards => new NpcDeckCard(cards.Key, cards.Count())),
                Array.Empty<NpcDeckSideboard>());
            DeckPlan plan = AutoDeckPlan.Derive(deck);
            SkillCatalog tiers = RunBossPilot.Shipped ?? throw new InvalidOperationException("no shipped skill tiers embedded");
            int round = Math.Max(1, Math.Min(8, fight.PlayerBossesDefeated + 1));
            int tier;
            if (skill == "same") tier = (round - 1) * (tiers.Tiers.Count - 1) / 7;   // as RunBossPilot.Create
            else
            {
                tier = Array.IndexOf(Tiers, skill);
                if (tier < 0 || tier >= tiers.Tiers.Count) throw new ArgumentException("unknown player skill " + skill);
                round = Math.Min(8, 1 + (int)Math.Ceiling(tier * 7.0 / (tiers.Tiers.Count - 1)));
            }
            int position = (round - 1) * LadderRules.LegendIndex / 7;
            SkillProfile chosen = NpcDifficulties.Find(NpcDifficultyIds.Hard).Apply(tiers.Tiers[tier], tiers.Tiers[0], position);
            profile = new NpcProfile(id, 1, deck.Name, deck.Id, null, 0, new Personality(0, 0, 0, 0, new EmoteProfile(0, 0), .35, 0, 0),
                chosen.Budget, plan.Id);
            return SkilledPilot.Wrap(profile, chosen, seed, plan);
        }
    }
}
