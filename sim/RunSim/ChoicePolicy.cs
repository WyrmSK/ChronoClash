// How the simulated player makes every run choice. Two policies, both deterministic from the run's seed:
//
// random: every offer picks an option uniformly. A challenge is taken half the time (else skipped), a card removal is
//   skipped 30 % of the time, and an offer that rerolls is rerolled 15 % of the time while more than one reroll is left.
//
// greedy (default): scores each option and takes the best (a small seeded noise breaks ties).
//   - a card scores 1 for each of the deck's two leading themes it fits (DeckThemes.Fits: minions, spells,
//     Battlecry/Deathrattle, Hero Power, cheap, defense), plus its affix tier (common 0.5, rare 1, epic 1.5, legendary 2, mythic 2.5), plus 1.5 when it makes a triple-merge golden copy, plus 0.25
//     for a cost of 3 or less and minus 0.5 for a cost of 7 or more. A bundle scores the sum of its cards.
//   - a passive treasure is picked at random (remix 8.37: the relic sets it followed are gone).
//   - a card removal takes the deck card with the lowest score (never a golden copy while another option is left).
//   - a legendary gift goes to the card with the most copies in the deck.
//   - a hero power and a challenge are picked at random (a challenge has no downside, so one is always taken).
//   - a card offer (loot, loot pick, card pick, draft) is rerolled when its best option scores under 1.5 per card, the
//     deck has 6 cards or more (so it has themes to follow), and more than one reroll is left, so the run never spends
//     its last one.
namespace RunSim
{
    internal sealed class ChoicePolicy
    {
        private readonly RunEngine engine;
        private readonly bool greedy;
        private readonly Random random;

        internal ChoicePolicy(RunEngine engine, string policy, long seed)
        {
            this.engine = engine;
            greedy = policy != "random";
            random = new Random(StableSeed.Derive(seed, 0x504F4C49 /* POLI */));
        }

        private RunDefinition Definition => engine.Definition;
        private IRunAffixCards Cards => engine.Admission.AffixCards ?? RunAffixCards.Engine;

        private static bool IsCardOffer(RunRewardKind kind) =>
            kind == RunRewardKind.Loot || kind == RunRewardKind.LootPick || kind == RunRewardKind.CardPick || kind == RunRewardKind.Draft;

        // Makes one decision on the current offer: choose, skip or reroll. Returns what it did.
        internal ChoiceRecord Decide(RunState state)
        {
            RunOffer offer = state.Offer;
            var record = new ChoiceRecord { Round = state.Round, Kind = offer.Kind.ToString() };
            int count = offer.Options.Count;
            if (offer.Kind == RunRewardKind.Shop) return Shop(state, record);
            if (greedy) return DecideGreedy(state, offer, record);

            if (IsCardOffer(offer.Kind) && engine.RerollsLeft(state) > 1 && random.NextDouble() < 0.15)
            {
                engine.Reroll(state);
                record.Action = "reroll";
                return record;
            }
            if (engine.CanSkip(state) && (offer.Kind == RunRewardKind.Challenge && random.NextDouble() < 0.5
                || offer.Kind == RunRewardKind.CardRemove && random.NextDouble() < 0.3
                || offer.Kind == RunRewardKind.Anomaly && random.NextDouble() < 0.25))
            {
                engine.Skip(state);
                record.Action = "skip";
                return record;
            }
            return Choose(state, random.Next(count), record);
        }

        // remix 8.5's run shop: one purchase per decision, then leave. greedy buys the affordable card carrying the most affixes
        // (golden counts as one more; the cheaper on a tie), else an affordable relic, else the first affordable affix; random
        // leaves half the time, else buys any affordable entry. Either leaves when nothing is affordable.
        private ChoiceRecord Shop(RunState state, ChoiceRecord record)
        {
            var affordable = new List<(RunShopTab Tab, int Index, RunShopEntry Entry)>();
            // remix 8.6: the lab's craft and duplicate too (paid in gold); a disenchant shrinks the deck, so the policies leave it.
            // remix 8.7: an event's choices too (the fountain until its max Health floor or the minimum deck).
            // remix 8.19: the smithy's jobs and the camp's choices (a camp removal shrinks the deck as a card removal does: the
            // greedy one takes it only when the power can be neither upgraded nor, remix 8.37, made cheaper, and then the
            // lowest-scoring card); the places' tabs too,
            // each place's in its order (the sanctuary purifies before it transfers); the policies keep to the place offers a player
            // would take (PlaceTaken).
            foreach (RunShopTab tab in new[] { RunShopTab.Cards, RunShopTab.Relics, RunShopTab.Affixes, RunShopTab.Craft, RunShopTab.Duplicate, RunShopTab.Event,
                RunShopTab.Golden, RunShopTab.Lighten, RunShopTab.Innate, RunShopTab.CampPower, RunShopTab.CampDiscount, RunShopTab.CampRemove,
                RunShopTab.MarketCurse, RunShopTab.MarketBlood, RunShopTab.MarketPact, RunShopTab.Library, RunShopTab.Gamble, RunShopTab.Trade, RunShopTab.Stranger,
                RunShopTab.Blessing, RunShopTab.Purify, RunShopTab.Transfer })
            {
                var entries = engine.ShopEntries(state, tab);
                for (int i = 0; i < entries.Count; i++)
                    if (entries[i].Price <= engine.Balance(state, entries[i].Currency) && PlaceTaken(state, entries[i])) affordable.Add((tab, i, entries[i]));
            }
            (RunShopTab Tab, int Index, RunShopEntry Entry)? pick = null;
            if (greedy)
            {
                var cards = affordable.Where(a => a.Tab == RunShopTab.Cards)
                    .OrderByDescending(a => a.Entry.Item.Affixes.Count + (a.Entry.Item.Golden ? 1 : 0)).ThenBy(a => a.Entry.Price).ToList();
                if (cards.Count > 0) pick = cards[0];
                else if (affordable.Any(a => a.Tab == RunShopTab.Relics)) pick = affordable.First(a => a.Tab == RunShopTab.Relics);
                // The lab: the dearest card it can craft (the highest rarity), then the rest.
                else if (affordable.Any(a => a.Tab == RunShopTab.Craft)) pick = affordable.Where(a => a.Tab == RunShopTab.Craft).OrderByDescending(a => a.Entry.Price).First();
                // The smithy: gild the copy with the most affixes, lighten the dearest card, make the cheapest card innate.
                else if (affordable.Any(a => a.Tab == RunShopTab.Golden))
                    pick = affordable.Where(a => a.Tab == RunShopTab.Golden).OrderByDescending(a => RunCopies.AffixesOf(state, a.Entry.Card, a.Entry.Copy).Count)
                        .ThenByDescending(a => Cards.CostOf(a.Entry.Card)).First();
                else if (affordable.Any(a => a.Tab == RunShopTab.Lighten))
                    pick = affordable.Where(a => a.Tab == RunShopTab.Lighten).OrderByDescending(a => Cards.CostOf(a.Entry.Card)).First();
                else if (affordable.Any(a => a.Tab == RunShopTab.Innate))
                    pick = affordable.Where(a => a.Tab == RunShopTab.Innate).OrderBy(a => Cards.CostOf(a.Entry.Card)).First();
                // The camp: the upgraded power, else the cheaper power, else the lowest-scoring card leaves.
                else if (affordable.Any(a => a.Tab == RunShopTab.CampPower)) pick = affordable.First(a => a.Tab == RunShopTab.CampPower);
                else if (affordable.Any(a => a.Tab == RunShopTab.CampDiscount)) pick = affordable.First(a => a.Tab == RunShopTab.CampDiscount);
                else if (affordable.Any(a => a.Tab == RunShopTab.CampRemove))
                {
                    var themes = Themes(state.Deck);
                    pick = affordable.Where(a => a.Tab == RunShopTab.CampRemove)
                        .OrderBy(a => CardScore(state, themes, a.Entry.Card, null, removing: true) + (RunCopies.IsGolden(state, a.Entry.Card, a.Entry.Copy) ? 100 : 0)).First();
                }
                else if (affordable.Count > 0) pick = affordable[0];
            }
            else if (affordable.Count > 0 && random.NextDouble() >= 0.5) pick = affordable[random.Next(affordable.Count)];
            if (pick == null)
            {
                engine.Skip(state);
                record.Action = "left shop";
                return record;
            }
            int slot = engine.ShopShowEntry(state, pick.Value.Tab, pick.Value.Index);
            record.Action = "bought";
            record.Tab = pick.Value.Tab.ToString();
            record.Picked = new List<string> { pick.Value.Entry.Card };
            record.Affixes = pick.Value.Tab == RunShopTab.Cards ? pick.Value.Entry.Item.Affixes.ToList()
                : pick.Value.Tab == RunShopTab.Affixes ? new List<string> { pick.Value.Entry.Item.Affix } : null;
            engine.Buy(state, slot);
            return record;
        }

        // remix 8.19: the place offers the bots take: one curse and one pact at most, max Health while 10 more than the price is
        // left, the tavern's smaller bet only with twice the stake in hand; everything else (a blessing, a trade, a transfer, a
        // purification, the library's cards) when it can be paid.
        private bool PlaceTaken(RunState state, RunShopEntry entry)
        {
            if (!RunShopTabs.IsPlace(entry.Tab)) return true;
            switch (entry.Currency)
            {
                case RunPlaceCurrency.Curse: return engine.Curses(state) == 0;
                case RunPlaceCurrency.Pact: return state.Remix.Pacts == 0;
                case RunPlaceCurrency.Health: return engine.Balance(state, RunPlaceCurrency.Health) - entry.Price >= 10;
            }
            if (entry.Choice == RunPlaceChoices.Gamble)
                return entry.Price == Definition.Remix.Places.Tavern?.Stake && engine.Balance(state) >= entry.Price * 2;
            return true;
        }

        private ChoiceRecord Choose(RunState state, int index, ChoiceRecord record)
        {
            RunOption option = state.Offer.Options[index];
            record.Action = "chose";
            record.Picked = option.Cards.ToList();
            record.Affixes = option.Affixes?.ToList();
            engine.Choose(state, index);
            return record;
        }

        private ChoiceRecord DecideGreedy(RunState state, RunOffer offer, ChoiceRecord record)
        {
            int count = offer.Options.Count;
            switch (offer.Kind)
            {
                case RunRewardKind.HeroPower:
                case RunRewardKind.Training:
                case RunRewardKind.Challenge:
                case RunRewardKind.Anomaly:
                    return Choose(state, random.Next(count), record);
                case RunRewardKind.LegendaryGift:
                    return Choose(state, Best(offer.Options.Select(o => (double)state.Deck.Count(c => c == o.Cards[0])).ToList()), record);
                case RunRewardKind.PassiveTreasure:
                case RunRewardKind.BossRelic:
                    return Choose(state, Best(offer.Options.Select(o => PassiveScore(state, o.Cards[0])).ToList()), record);
                case RunRewardKind.CardRemove:
                {
                    var themes = Themes(state.Deck);
                    // The lowest-scoring card goes; a golden copy only when nothing else is offered.
                    var scores = offer.Options.Select(o => -CardScore(state, themes, o.Cards[0], null, removing: true)
                        - (state.Remix.Golden.ContainsKey(o.Cards[0]) ? 100 : 0)).ToList();
                    return Choose(state, Best(scores), record);
                }
                default:
                {
                    var themes = Themes(state.Deck);
                    var scores = offer.Options.Select(o => o.Cards.Select((c, i) => CardScore(state, themes, c, o.Affixes?[i])).Sum()).ToList();
                    double best = scores.Max();
                    double perCard = best / Math.Max(1, offer.Options[Best(scores)].Cards.Count);
                    if (IsCardOffer(offer.Kind) && perCard < 1.5 && state.Deck.Count >= 6 && engine.RerollsLeft(state) > 1)
                    {
                        engine.Reroll(state);
                        record.Action = "reroll";
                        return record;
                    }
                    return Choose(state, Best(scores), record);
                }
            }
        }

        // The index of the highest score; seeded noise breaks ties.
        private int Best(IReadOnlyList<double> scores)
        {
            int best = 0;
            double top = double.NegativeInfinity;
            for (int i = 0; i < scores.Count; i++)
            {
                double s = scores[i] + random.NextDouble() * 0.01;
                if (s > top) { top = s; best = i; }
            }
            return best;
        }

        // The deck's two leading themes (by how many of its cards fit each), the ones a greedy pick follows.
        private List<string> Themes(IReadOnlyList<string> deck) =>
            DeckThemes.Known.Select(t => (Theme: t, Count: deck.Count(c => DeckThemes.Fits(Cards, c, t))))
                .Where(p => p.Count > 0).OrderByDescending(p => p.Count).ThenBy(p => p.Theme, StringComparer.Ordinal)
                .Take(2).Select(p => p.Theme).ToList();

        private double CardScore(RunState state, List<string> themes, string card, string affix, bool removing = false)
        {
            double score = themes.Count(t => DeckThemes.Fits(Cards, card, t));
            if (affix != null) score += 0.5 * TierRank(card, affix);
            if (removing && RunCopies.Union(state).TryGetValue(card, out var held)) score += held.Sum(a => 0.5 * TierRank(card, a));
            int cost = Cards.CostOf(card);
            if (cost <= 3) score += 0.25;
            if (cost >= 7) score -= 0.5;
            if (!removing && Definition.Remix.TripleMerge && Cards.TypeOf(card) == "MINION" && !Definition.ActiveTreasures.Contains(card))
            {
                state.Remix.Golden.TryGetValue(card, out int gold);
                if (state.Deck.Count(c => c == card) - gold == 2) score += 1.5;
            }
            return score;
        }

        private int TierRank(string card, string affix)
        {
            RunAffixRules rules = Definition.Affixes;
            string tier = rules?.TierOf(Cards.TypeOf(card), affix);
            if (tier == null) return 1;
            int index = rules.Tiers.Select(p => p.Key).ToList().IndexOf(tier);
            return Math.Max(1, index + 1);
        }

        private double PassiveScore(RunState state, string passive) => 0;
    }
}
