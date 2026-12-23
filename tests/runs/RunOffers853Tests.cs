using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using SabberStoneCore.Enums;
using EngineCard = SabberStoneCore.Model.Card;
using EngineCards = SabberStoneCore.Model.Cards;

// remix 8.53, the rules of the card offers (plugin/Runs/RunOfferRules.cs, RunEngineOfferRules.cs) on the shipped Dungeon Run with the
// remix's archetypes file as it is, classMix 2:1, otherClasses and the shop: the copy cap, the ignored cards, the open neutral cards,
// the cards of other classes by the archetype's pool, the offer's shape, the keys that need two cards, the exact type mix, and the
// map's eighth layout (no elites, one or two enhanced bosses, a legendary relic pick). Program.Main calls Run.
internal static class RunOffers853Tests
{
    private static int checks;

    private static void Check(bool condition, string message)
    {
        if (!condition) throw new InvalidOperationException("FAIL: offers 8.53: " + message);
        checks++;
    }

    private static void Throws<T>(Action action, string message) where T : Exception
    {
        try { action(); }
        catch (T) { checks++; return; }
        throw new InvalidOperationException("FAIL: offers 8.53: " + message + " (no " + typeof(T).Name + ")");
    }

    private static readonly RunRewardKind[] Picks = { RunRewardKind.CardPick, RunRewardKind.LootPick, RunRewardKind.Draft };

    private static EngineCard Find(string id)
    {
        try { return EngineCards.FromId(id); }
        catch (KeyNotFoundException) { return null; }
    }

    private static string ClassOf(string id) => Find(id)?.Class.ToString();
    private static bool IsType(string id, CardType type) => Find(id)?.Type == type;
    private static bool Dragon(string id) => IsType(id, CardType.MINION) && Find(id).IsRace(Race.DRAGON);
    private static List<string> Cards(RunOffer offer) => offer.Options.SelectMany(o => o.Cards).ToList();

    private static Dictionary<string, object> Offers(Dictionary<string, object> root) =>
        (Dictionary<string, object>)((Dictionary<string, object>)root["archetypes"])["offers"];

    private static RunDefinition Definition(Action<Dictionary<string, object>> change = null) => RunArchetypeTests.Definition(true, root =>
    {
        root["classMix"] = new MiniJSON.JsonNode { { "class", 2L }, { "neutral", 1L } };
        root["classShare"] = 0.66;
        root["otherClasses"] = true;
        root["shop"] = MiniJSON.Json.Deserialize("{ \"gold\": { \"start\": 5 }, \"stock\": { \"cards\": 6, \"affixes\": 0, \"relics\": 0, \"golden\": 0 } }");
        // remix 8.63: this fixture's classes have few cards of their own; "follow" has its own check (Follow) and the variant's suite.
        Offers(root).Remove("follow");
        change?.Invoke(root);
    }, offerRules: true);

    internal static int Run(Func<string, bool> playable, Func<string, bool> labelled, Func<string, IEnumerable<string>> classCards)
    {
        checks = 0;
        RunEngine Engine(RunDefinition d) => new RunEngine(RunAdmission.Evaluate(d, playable, labelled, classCards, RunAffixCards.Engine), allowIncomplete: true) { GoldenCardsOff = true };
        RunDefinition definition = Definition();
        RunEngine engine = Engine(definition);
        Block(definition);
        Copies(engine);
        Follow(engine, Engine(Definition(root => Offers(root)["follow"] = MiniJSON.Json.Deserialize("{ \"min\": 3 }"))),
            Engine(Definition(root => Offers(root)["follow"] = MiniJSON.Json.Deserialize("{ \"min\": 3, \"also\": { \"dragon\": [\"SHAMAN\"] } }"))));
        Ignored(engine);
        string neutrals = OpenNeutrals(engine);
        string others = OtherClasses(engine, Engine);
        Shape(engine);
        Keys(engine);
        string mix = TypeMix(engine);
        Gold();
        string opening = Opening(Engine(Definition(r => r["draftStart"] = 4L)));
        string echo = Echo(engine);
        string needs = Needs(engine, Engine);
        Console.WriteLine("offers 8.53: " + neutrals + "; " + others + "; " + mix + "; " + opening + "; " + echo + "; " + needs);
        return checks;
    }

    private static void Block(RunDefinition definition)
    {
        RunOfferRules rules = definition.Remix.Archetypes.Offers;
        Check(rules != null && rules.Copies == 2 && rules.IgnoredRest == 3 && rules.IgnoredOut == 2 && rules.OpenNeutrals && rules.OwnClassMin == 6
            && rules.OtherClass.Select(s => s.Pool + ":" + s.Chance + ":" + s.Max).SequenceEqual(new[] { "20:10:2", "10:25:4", "0:50:8" }), "the remix's numbers");
        RunOfferRules bare = Definition(r => ((Dictionary<string, object>)r["archetypes"])["offers"] = new MiniJSON.JsonNode()).Remix.Archetypes.Offers;
        Check(bare.Copies == rules.Copies && bare.OtherClass.Count == 3 && bare.StepFor(20).Chance == 10 && bare.StepFor(19).Chance == 25 && bare.StepFor(9).Max == 8,
            "an empty block has the same numbers");
        Throws<InvalidDataException>(() => Definition(r => Offers(r)["copy"] = 2L), "a misspelt key is refused");
        Throws<InvalidDataException>(() => Definition(r => Offers(r)["copies"] = 0L), "no copies at all is refused");
    }

    // 1: no offer, nor the shop, shows a card the deck has two copies of (a legendary: one); the lab may still copy it.
    private static void Copies(RunEngine engine)
    {
        var pool = engine.Admission.PickPool("MAGE");
        var full = pool.Where(id => Find(id) != null && !engine.IsLegendary(id)).Where((id, i) => i % 2 == 0).ToList();
        var once = pool.Where(id => Find(id) != null && !engine.IsLegendary(id)).Where((id, i) => i % 2 == 1).Take(10).ToList();
        var legends = pool.Where(engine.IsLegendary).Take(5).ToList();
        var deck = full.Concat(full).Concat(once).Concat(legends).ToList();
        int again = 0;
        for (long seed = 1; seed <= 80; seed++)
            foreach (RunRewardKind kind in Picks.Concat(new[] { RunRewardKind.Loot }))
            {
                RunOffer offer = RunArchetypeTests.Offer(engine, "MAGE", deck, kind, seed);
                foreach (RunOption option in offer.Options)
                    foreach (var card in option.Cards.GroupBy(c => c))
                        Check(deck.Count(c => c == card.Key) + card.Count() <= (engine.IsLegendary(card.Key) ? 1 : 2), kind + " seed " + seed + ": " + card.Key + " past its copies");
                again += Cards(offer).Count(once.Contains);
            }
        Check(again > 0, "a card the deck holds once still comes back (" + again + ")");
        RunState state = engine.Start("MAGE", "HERO_08", 3);
        state.PendingRewards.Clear();
        state.Deck = deck.ToList();
        state.Copies.Clear();
        RunCopies.Sync(state);
        engine.OpenVisitForTest(state, RunRewardKind.Shop);
        var sold = state.Remix.Shop.Items.Where(i => i.Tab == RunShopTab.Cards).Select(i => i.Card).ToList();
        Check(sold.Count == 6 && sold.All(c => engine.MayOffer(state, c)), "the shop sells none of them");
        Check(!engine.MayOffer(state, full[0]) && engine.MayAddCopy(state, full[0]), "only the offers have the cap: what asks MayAddCopy (the lab's Duplicate) may go past it");
    }

    private static RunState Open(RunEngine engine, string cls, IEnumerable<string> deck, long seed, RunRewardKind kind, int rewards)
    {
        RunState state = engine.Start(cls, "HERO_08", seed);
        while (state.Offer != null && state.Offer.Kind != RunRewardKind.Shop) engine.Choose(state, 0);
        state.Remix.Ignored.Clear();
        state.Remix.OtherClass.Clear();
        state.Remix.EchoTag = null;
        state.Remix.EchoPasses = 0;
        state.Deck = deck.ToList();
        state.Copies.Clear();
        RunCopies.Sync(state);
        state.PendingRewards = Enumerable.Repeat(kind, rewards).ToList();
        state.Offer = new RunOffer { Kind = kind };
        engine.Skip(state);
        return state;
    }

    // 2: a card shown and not taken stays away three offers; twice, for the run; a reroll passes over all of its cards.
    private static void Ignored(RunEngine engine)
    {
        int back = 0, rerolled = 0;
        foreach (RunRewardKind kind in new[] { RunRewardKind.CardPick, RunRewardKind.LootPick, RunRewardKind.Loot })
            for (long seed = 1; seed <= 12; seed++)
            {
                // Bundles show nine cards each: fewer of them, or the pool runs out and the ignored cards come back.
                int rewards = kind == RunRewardKind.Loot ? 6 : 14;
                RunState state = Open(engine, "MAGE", new string[0], seed, kind, rewards);
                var shown = new List<List<string>>();
                var times = new Dictionary<string, int>();
                while (state.Offer != null)
                {
                    var cards = Cards(state.Offer).Distinct().ToList();
                    string where = kind + " seed " + seed + " offer " + shown.Count;
                    Check(!shown.AsEnumerable().Reverse().Take(3).Any(past => past.Any(cards.Contains)), where + ": a card came back within three offers");
                    Check(cards.All(c => !times.TryGetValue(c, out int n) || n < 2), where + ": a card ignored twice came back");
                    if (cards.Any(times.ContainsKey)) back++;
                    bool reroll = engine.RerollsLeft(state) > 0 && shown.Count % 2 == 0;
                    var taken = reroll ? new List<string>() : state.Offer.Options[0].Cards.ToList();
                    foreach (string c in cards.Where(c => !taken.Contains(c))) times[c] = times.TryGetValue(c, out int n) ? n + 1 : 1;
                    Check(state.Clone().Remix.Ignored.Count == state.Remix.Ignored.Count, "the run's copy keeps them");
                    // The taken cards are left out of the check: a second copy may be offered again.
                    shown.Add(cards.Where(c => !taken.Contains(c)).ToList());
                    if (reroll) { engine.Reroll(state); rerolled++; } else engine.Choose(state, 0);
                }
                Check(shown.Count >= rewards && times.All(t => state.Remix.Ignored[t.Key].Times == t.Value), kind + " seed " + seed + ": the run counted what was ignored");
            }
        Check(back > 0 && rerolled > 0, "an ignored card comes back later (" + back + " offers), and " + rerolled + " rerolls were taken");

        // Relics and treasures are no card offers; and the ignored cards give way before an offer is short.
        RunState relics = Open(engine, "MAGE", new string[0], 5, RunRewardKind.PassiveTreasure, 2);
        engine.Choose(relics, 0);
        Check(relics.Remix.Ignored.Count == 0, "treasures are not remembered");
        RunState last = Open(engine, "MAGE", new string[0], 6, RunRewardKind.CardPick, 3);
        foreach (string card in engine.Admission.PickPool("MAGE")) last.Remix.Ignored[card] = new RunIgnoredCard { Times = 2 };
        engine.Choose(last, 0);
        Check(last.Offer.Options.Count == 3, "with every card ignored, an offer still has three");
        // The cards only resting come back before the ones gone for good.
        var mine = engine.Admission.PickPool("MAGE").Where(c => ClassOf(c) == "MAGE" && !last.Deck.Contains(c)).Take(6).ToList();
        foreach (string card in mine) last.Remix.Ignored[card] = new RunIgnoredCard { Times = 1, Rest = 5 };
        engine.Choose(last, 0);
        Check(Cards(last.Offer).Where(c => ClassOf(c) == "MAGE").All(mine.Contains), "the resting class cards come before the ones gone for good");
    }

    private static List<string> DragonDeck(RunEngine engine, string cls, int dragons = 5)
    {
        var all = engine.Admission.Classes.SelectMany(c => engine.Admission.PickPool(c)).Distinct().ToList();
        bool Key(string id) => engine.Definition.Remix.Archetypes.Keys.Any(k => k.Key.Matches(engine.Definition.Remix.Archetypes, RunAffixCards.Engine, id, new string[0], null));
        // A third spells, so the type mix has nothing to say.
        return all.Where(id => Dragon(id) && ClassOf(id) == "NEUTRAL" && !Key(id)).Take(dragons)
            .Concat(engine.Admission.PickPool(cls).Where(id => IsType(id, CardType.SPELL) && !Key(id) && RunArchetypeTests.TagsOf(Find(id)).Count == 1).Take(3)).ToList();
    }

    // remix 8.63: a Shaman without three Dragons of its own: the deck holds them and nothing leans to them, unless "also" says so.
    private static void Follow(RunEngine plain, RunEngine follow, RunEngine also)
    {
        plain.ArchetypeCards("SHAMAN", "dragon", out int own, out _);
        Check(own < 3, "the fixture's Shaman has few Dragons of its own (" + own + ")");
        bool Leans(RunEngine engine) => engine.ArchetypeProfile(new RunState { Class = "SHAMAN", Deck = DragonDeck(engine, "SHAMAN") })?.Active.Contains("dragon") == true;
        Check(Leans(plain) && plain.Follows("SHAMAN", "dragon"), "without the rule five Dragons lean the offers");
        Check(!Leans(follow) && !follow.Follows("SHAMAN", "dragon"), "with it they do not");
        Check(Leans(also), "a class of \"also\" leans again");
    }

    // 3: with Dragons active, the neutral slot reaches neutral Dragons the class's own buckets do not hold.
    private static string OpenNeutrals(RunEngine engine)
    {
        var own = engine.Admission.PickPool("SHAMAN");
        var every = engine.Admission.Classes.SelectMany(c => engine.Admission.PickPool(c)).Distinct().Where(id => ClassOf(id) == "NEUTRAL" && Dragon(id)).ToList();
        var missing = every.Where(id => !own.Contains(id)).ToList();
        Check(missing.Count > 0, "the Shaman's pools lack neutral Dragons (" + missing.Count + " of " + every.Count + ")");
        var deck = DragonDeck(engine, "SHAMAN");
        var seen = new HashSet<string>();
        for (long seed = 1; seed <= 250; seed++)
            foreach (RunRewardKind kind in Picks.Concat(new[] { RunRewardKind.Loot }))
                foreach (string card in Cards(RunArchetypeTests.Offer(engine, "SHAMAN", deck, kind, seed)))
                {
                    if (missing.Contains(card)) seen.Add(card);
                    Check(ClassOf(card) == "SHAMAN" || own.Contains(card) || Dragon(card), kind + " seed " + seed + ": " + card + " is neither the class's nor a Dragon");
                    Check(engine.Admission.CanPlay(card) && engine.WorksForClass(card, "SHAMAN"), card + " passes the same filters");
                }
        Check(seen.Count * 2 > missing.Count, "the offers show them (" + seen.Count + " of " + missing.Count + ")");
        for (long seed = 1; seed <= 60; seed++)
            Check(Cards(RunArchetypeTests.Offer(engine, "SHAMAN", new string[0], RunRewardKind.LootPick, seed)).All(own.Contains), "with no archetype, the class's pools alone");
        return "Shaman Dragons: " + seen.Count + " of the " + missing.Count + " neutral ones out of its pools seen";
    }

    // 4 and 6: another class's card only of the archetype, in the step's share of the offers, one an offer, up to the cap.
    private static string OtherClasses(RunEngine engine, Func<RunDefinition, RunEngine> make)
    {
        var deckClass = (IRunCardDeckClass)RunAffixCards.Engine;
        var deck = DragonDeck(engine, "SHAMAN");
        engine.ArchetypeCards("SHAMAN", "dragon", out int own, out int all);
        // Every step of the rule, by the pool's size: the thresholds are moved around the one the shipped pools give.
        var lines = new List<string>();
        foreach (var step in new[] { (Chance: 10, Max: 2), (Chance: 25, Max: 4), (Chance: 50, Max: 8) })
        {
            RunEngine at = make(Definition(r =>
            {
                var rows = new MiniJSON.JsonList();
                rows.Add(new MiniJSON.JsonNode { { "pool", (long)all + 1 }, { "chance", 100L }, { "max", 30L } });
                rows.Add(new MiniJSON.JsonNode { { "pool", (long)all }, { "chance", (long)step.Chance }, { "max", (long)step.Max } });
                Offers(r)["otherClass"] = rows;
            }));
            int with = 0, offers = 0;
            for (long seed = 1; seed <= 400; seed++)
                foreach (RunRewardKind kind in Picks)
                {
                    var cards = Cards(RunArchetypeTests.Offer(at, "SHAMAN", deck, kind, seed));
                    var foreign = cards.Where(c => deckClass.FromAnotherClass(c, "SHAMAN")).ToList();
                    Check(foreign.Count <= 1 && foreign.All(Dragon), kind + " seed " + seed + ": at most one, a Dragon (" + string.Join(",", cards) + ")");
                    Check(cards.Any(c => ClassOf(c) == "SHAMAN"), kind + " seed " + seed + ": a class card always stays");
                    offers++;
                    if (foreign.Count > 0) with++;
                }
            double share = 100.0 * with / offers;
            lines.Add(step.Chance + "% -> " + share.ToString("0.0"));
            Check(Math.Abs(share - step.Chance) < 5, "about " + step.Chance + " % of the offers show one (" + share.ToString("0.0") + " %)");
            // The cap counts the ones the offers gave, as far as the deck holds them; not one from elsewhere.
            string[] foreignDragons = at.OtherClassPool("SHAMAN").SelectMany(p => p.Value).Where(Dragon).Take(step.Max).ToArray();
            if (foreignDragons.Length < step.Max) continue;
            RunState full = at.Start("SHAMAN", "HERO_08", 1);
            full.Deck = deck.Concat(foreignDragons).ToList();
            Check(at.OtherClassHeld(full) == 0, "cards the offers did not give do not count");
            full.Remix.OtherClass = foreignDragons.ToList();
            Check(at.OtherClassHeld(full) == step.Max, "the ones they gave do");
            full.Copies.Clear();
            RunCopies.Sync(full);
            full.PendingRewards = Enumerable.Repeat(RunRewardKind.CardPick, 40).ToList();
            full.Offer = new RunOffer { Kind = RunRewardKind.CardPick };
            at.Skip(full);
            while (full.Offer != null && full.Offer.Kind == RunRewardKind.CardPick)
            {
                Check(Cards(full.Offer).All(c => !deckClass.FromAnotherClass(c, "SHAMAN")), "at " + step.Max + " such cards no offer shows another");
                at.Skip(full);
            }
            full.Deck.Remove(foreignDragons[0]);
            Check(at.OtherClassHeld(full) == step.Max - 1, "a card that left the deck makes room");
        }
        // Taken from an offer, it is noted.
        RunEngine always = make(Definition(r => { var rows = new MiniJSON.JsonList(); rows.Add(new MiniJSON.JsonNode { { "pool", 0L }, { "chance", 100L }, { "max", 3L } }); Offers(r)["otherClass"] = rows; }));
        RunState run = Open(always, "SHAMAN", deck, 9, RunRewardKind.CardPick, 30);
        int taken = 0;
        while (run.Offer != null)
        {
            int at = run.Offer.Options.FindIndex(o => deckClass.FromAnotherClass(o.Cards[0], "SHAMAN"));
            Check(taken < 3 || at < 0, "after three, none");
            if (at >= 0) taken++;
            always.Choose(run, Math.Max(at, 0));
        }
        Check(taken == 3 && run.Remix.OtherClass.Count == 3 && run.Clone().Remix.OtherClass.Count == 3, "each one taken counts (" + taken + ")");
        for (long seed = 1; seed <= 120; seed++)
            Check(Cards(RunArchetypeTests.Offer(always, "MAGE", new string[0], RunRewardKind.LootPick, seed)).All(c => !deckClass.FromAnotherClass(c, "MAGE")),
                "a deck with no archetype is offered neutral cards");
        return "other-class offers " + string.Join(", ", lines) + " (Shaman Dragons " + own + " own, " + all + " with the neutral ones)";
    }

    // 5: one class slot less while the class has few cards of its own of the archetype.
    private static void Shape(RunEngine engine)
    {
        var deck = DragonDeck(engine, "SHAMAN");
        engine.ArchetypeCards("SHAMAN", "dragon", out int own, out _);
        Check(own < 10, "the Shaman has under ten Dragons of its own (" + own + ")");
        int one = 0, offers = 0;
        for (long seed = 1; seed <= 150; seed++)
            foreach (RunRewardKind kind in Picks)
            {
                int Mine(IEnumerable<string> cards) => cards.Count(c => ClassOf(c) == "SHAMAN");
                var dragons = Cards(RunArchetypeTests.Offer(engine, "SHAMAN", deck, kind, seed));
                var plain = Cards(RunArchetypeTests.Offer(engine, "SHAMAN", new string[0], kind, seed));
                Check(Mine(plain) == 2, kind + " seed " + seed + ": two class cards with no archetype");
                Check(Mine(dragons) >= 1 && Mine(dragons) <= 2, kind + " seed " + seed + ": one class card at least");
                offers++;
                if (Mine(dragons) == 1) one++;
            }
        Check(one * 10 >= offers * 8, "one class card and two free slots (" + one + " of " + offers + ")");
    }

    // 7: the keys that two cards of the tag activate, and the cards that reward Deathrattles, Battlecries, spells and tokens.
    private static void Keys(RunEngine engine)
    {
        var block = new Dictionary<string, object>();
        RunDefinition tagged = Definition(r =>
        {
            block = (Dictionary<string, object>)((Dictionary<string, object>)r["archetypes"])["cards"];
            foreach (var tag in new[] { ("OG_027", "evolve"), ("CFM_696", "evolve"), ("EX1_393", "enrage"), ("EX1_412", "enrage") })
                block[tag.Item1] = new MiniJSON.JsonList { tag.Item2 };
        });
        RunArchetypes archetypes = tagged.Remix.Archetypes;
        IRunAffixCards cards = RunAffixCards.Engine;
        bool Holds(string key, params string[] deck) => archetypes.Profile(deck, cards)?.Held.Any(h => h.Key.Id == key) == true;
        Check(!Holds("evolve", "OG_027") && Holds("evolve", "OG_027", "CFM_696") && Holds("evolve", "OG_027", "OG_027"), "two Evolve cards make the Evolve key, one does not");
        Check(archetypes.Profile(new[] { "OG_027", "CFM_696" }, cards).Supports("CFM_668"), "and then Doppelgangster is wanted");
        Check(!Holds("rage", "EX1_393") && Holds("rage", "EX1_393", "EX1_412") && archetypes.Profile(new[] { "EX1_393", "EX1_412" }, cards).Supports("EX1_400"),
            "two Enrage cards make the Ira key, and Whirlwind is wanted");
        Check(archetypes.Keys.Single(k => k.Id == "lackey").Key.Rules.Any(r => r.Min == 2 && r.Tags.Contains("lackey")), "and two Lackey cards make theirs");
        Check(Holds("deathrattle-payoff", "FP1_031") && !Holds("deathrattle-payoff", "EX1_012") && Holds("battlecry-payoff", "LOE_077") && Holds("spell-payoff", "NEW1_012")
            && Holds("token-payoff", "CS2_222") == new System.Text.RegularExpressions.Regex("other minions have").IsMatch(cards.TextOf("CS2_222") ?? "") && !Holds("token-payoff", "CS2_182"),
            "Baron Rivendare, Brann, Mana Wyrm and Stormwind Champion reward what they name; Bloodmage Thalnos and a Yeti do not");
        RunDeckProfile wyrm = archetypes.Profile(new[] { "NEW1_012" }, cards);
        Check(wyrm.Bonus("CS2_029") == RunArchetypes.TagStep && !wyrm.Fits("CS2_029") && wyrm.LeaningTags("CS2_029").All(t => t != "spell"),
            "Mana Wyrm leans the draw to spells a little; a spell is still no card of its archetype");
        Throws<InvalidDataException>(() => Definition(r => ((Dictionary<string, object>)((List<object>)((Dictionary<string, object>)r["archetypes"])["keys"])[0])["support"]
            = new MiniJSON.JsonNode { { "tags", new MiniJSON.JsonList { "dragon" } }, { "min", 2L } }), "\"min\" is a key rule's only");
    }

    // 8: a deck of 8 cards or more with under a quarter spells always sees exactly one spell among three cards, the class's removal
    // first; a deck of spells, one minion.
    private static string TypeMix(RunEngine engine)
    {
        IRunAffixCards cards = engine.Admission.AffixCards;
        RunArchetypes rules = engine.Definition.Remix.Archetypes;
        var pool = engine.Admission.PickPool("MAGE");
        var decks = new Dictionary<string, List<string>> {
            { "SPELL", pool.Where(c => IsType(c, CardType.MINION)).Take(10).ToList() }, { "MINION", pool.Where(c => IsType(c, CardType.SPELL)).Take(10).ToList() } };
        int removal = 0, spells = 0;
        foreach (var deck in decks)
            for (long seed = 1; seed <= 100; seed++)
                foreach (RunRewardKind kind in Picks.Concat(new[] { RunRewardKind.Loot }))
                    foreach (int beaten in new[] { 0, 5 })
                    {
                        RunOffer offer = RunArchetypeTests.Offer(engine, "MAGE", deck.Value, kind, seed, beaten);
                        var groups = kind == RunRewardKind.Loot ? offer.Options.Select(o => o.Cards.ToList()).ToList() : new List<List<string>> { Cards(offer) };
                        foreach (var group in groups)
                        {
                            Check(group.Count == 3 && group.Count(c => cards.TypeOf(c) == deck.Key) == 1, "exactly one " + deck.Key + " (" + kind + ", seed " + seed + ", " + beaten
                                + " beaten: " + string.Join(",", group.Select(c => Find(c).Name + " " + Find(c).Type)) + ")");
                            Check(group.Any(c => ClassOf(c) == "MAGE"), "a class card stays (" + kind + ", seed " + seed + ")");
                            if (deck.Key != "SPELL") continue;
                            spells++;
                            if (group.Any(c => cards.TypeOf(c) == "SPELL" && (rules.IsBoardClear(cards, c) || rules.MixPrefer.Matches(rules, cards, c, null, null)))) removal++;
                        }
                    }
        for (long seed = 1; seed <= 40; seed++)
            Check(Cards(RunArchetypeTests.Offer(engine, "MAGE", decks["SPELL"].Take(5), RunRewardKind.CardPick, seed)).Count == 3, "a small deck has no such rule");
        return "one spell in each of " + spells + " offers to a deck of minions, " + removal + " of them removal or a board clear";
    }

    // 11: the draft's first offer shows three archetypes of the class; a reroll three others.
    private static string Opening(RunEngine engine)
    {
        RunArchetypes rules = engine.Definition.Remix.Archetypes;
        int offers = 0, real = 0;
        foreach (string cls in engine.Admission.Classes)
            for (long seed = 1; seed <= 15; seed++)
            {
                var archetypes = engine.RealArchetypes(cls);
                RunState state = engine.Start(cls, "HERO_08", seed);
                Check(state.Offer.Kind == RunRewardKind.Draft, "the run starts with its draft");
                var seen = new HashSet<string>();
                for (int roll = 0; roll < 3; roll++)
                {
                    string where = cls + " seed " + seed + " roll " + roll;
                    var shown = Cards(state.Offer);
                    var tags = shown.Select(c => engine.PlateTag(c, null, state.Deck)).ToList();
                    offers++;
                    Check(shown.Distinct().Count() == 3 && shown.Any(c => ClassOf(c) == cls), where + ": three cards, one of the class at least");
                    Check(tags.All(t => t == null || rules.WeightOf(t) > 0), where + ": no generic tag on a plate");
                    if (tags.All(archetypes.Contains) && tags.Distinct().Count() == 3) real++;
                    Check(archetypes.Count < 9 || tags.Distinct().Count() == 3 && tags.All(archetypes.Contains), where + ": three real archetypes (" + string.Join(",", tags) + " of " + archetypes.Count + ")");
                    Check(archetypes.Count < 9 || !tags.Any(seen.Contains), where + ": none shown before (" + string.Join(",", tags) + " after " + string.Join(",", seen) + ")");
                    seen.UnionWith(tags);
                    Check(state.Clone().Remix.Opening.SequenceEqual(state.Remix.Opening), "the run's copy keeps what it showed");
                    if (engine.RerollsLeft(state) == 0) break;
                    engine.Reroll(state);
                }
                engine.Choose(state, 0);
                Check(state.Remix.Opening.Count == 0 && state.Offer.Kind == RunRewardKind.Draft, "the second pick is a plain one");
            }
        return "opening: three real archetypes in " + real + " of " + offers + " first offers";
    }

    // 12: the echo of the archetype last taken: every offer, half once passed over, none the second time.
    private static string Echo(RunEngine engine)
    {
        RunArchetypes rules = engine.Definition.Remix.Archetypes;
        bool Has(RunOption option) => option.Cards.Any(c => rules.TagsOf(c).Contains("dragon"));
        var filler = DragonDeck(engine, "MAGE", 0);
        string first = engine.Admission.PickPool("MAGE").First(c => Dragon(c) && engine.PlateTag(c, null, new string[0]) == "dragon");
        // The share of offers that echo after `passes` refusals.
        double Share(int passes)
        {
            int shown = 0;
            for (long seed = 1; seed <= 400; seed++)
            {
                RunState state = Open(engine, "MAGE", filler, seed, RunRewardKind.CardPick, 1);
                state.Deck.Add(first);
                state.Remix.EchoTag = "dragon";
                state.Remix.EchoPasses = passes;
                state.PendingRewards = new List<RunRewardKind> { Picks[seed % 3] };
                state.Offer = new RunOffer { Kind = RunRewardKind.PassiveTreasure };
                engine.Skip(state);
                if (!state.Remix.EchoShown) continue;
                shown++;
                Check(state.Offer.Options.Any(Has) && state.Offer.Options.Count == 3 && Cards(state.Offer).Count(c => ClassOf(c) == "MAGE") >= 1, "seed " + seed + ": the echo's offer has a Dragon");
            }
            return shown / 4.0;
        }
        double all = Share(0), half = Share(1), none = Share(2);
        Check(all == 100 && half > 42 && half < 58 && none == 0, "the echo's shares (" + all + ", " + half + ", " + none + " %)");

        // Passing over, turning back on, following the last archetype.
        RunState run = Open(engine, "MAGE", filler, 3, RunRewardKind.CardPick, 40);
        RunOffer Show(params string[] cards) { var o = new RunOffer { Kind = RunRewardKind.CardPick }; foreach (string c in cards) o.Options.Add(new RunOption { Cards = { c } }); return o; }
        void Answer(bool shown, int choice, params string[] cards)
        {
            run.Offer = Show(cards);
            run.Remix.EchoShown = shown;
            if (choice < 0) engine.Skip(run); else engine.Choose(run, choice);
        }
        string plain = engine.Admission.PickPool("MAGE").First(c => engine.PlateTag(c, null, new string[0]) == null);
        string other = engine.Admission.PickPool("MAGE").First(c => engine.PlateTag(c, null, filler) is string t && t != "dragon" && !rules.TagsOf(c).Contains("dragon"));
        Answer(false, 0, plain, first);
        Check(run.Remix.EchoTag == null, "a card of no archetype starts no echo");
        Answer(false, 0, first, plain);
        Check(run.Remix.EchoTag == "dragon" && run.Remix.EchoPasses == 0 && engine.EchoChance(run, null) == 100, "the first Dragon taken: the next offer has one");
        Answer(true, 1, first, plain);
        Check(run.Remix.EchoPasses == 1 && engine.EchoChance(run, null) == 50, "passed over: 50 %");
        Answer(false, 1, first, plain);
        Check(run.Remix.EchoPasses == 1, "a Dragon that was no echo counts for nothing");
        Answer(true, -1, first, plain);
        Check(run.Remix.EchoPasses == 2 && engine.EchoChance(run, null) == 0, "passed over twice: off");
        Answer(false, 0, first, plain);
        Check(run.Remix.EchoPasses == 0 && engine.EchoChance(run, null) == 100, "another Dragon taken turns it back on");
        Check(run.Clone().Remix.EchoTag == "dragon", "the run's copy keeps it");
        string was = engine.PlateTag(other, null, run.Deck);
        run.Deck = filler.ToList();
        run.Copies.Clear();
        RunCopies.Sync(run);
        Answer(false, 0, other, plain);
        Check(run.Remix.EchoTag == was, "it follows the archetype taken last (" + was + ")");
        // remix 8.63: two Dragons and one card of another archetype: still Dragons, and a Dragon's plate says so whatever else it is.
        run.Deck = filler.Concat(new[] { first, first }).ToList();
        run.Copies.Clear();
        RunCopies.Sync(run);
        run.Remix.EchoTag = "dragon"; run.Remix.EchoPasses = 0;
        Answer(false, 0, other, plain);
        Check(run.Remix.EchoTag == "dragon", "one card of something else keeps the echo");
        foreach (string mixed in engine.Admission.PickPool("MAGE").Where(c => rules.OwnArchetypes(c, new string[0]).Count > 1).Take(20))
        {
            var own = rules.OwnArchetypes(mixed, new string[0]);
            string built = own[own.Count - 1];
            string mate = engine.Admission.PickPool("MAGE").FirstOrDefault(c => rules.TagsOf(c).Contains(built) && !rules.TagsOf(c).Any(t => t != built && own.Contains(t)));
            if (mate != null) Check(rules.OwnArchetypes(mixed, new[] { mate, mate })[0] == built, "the plate names what the deck builds (" + mixed + ": " + built + ")");
        }
        // remix 8.64: a tool of another archetype, taken with a single Dragon in the deck or none: the echo stays, unpassed.
        string tool = engine.Admission.PickPool("MAGE").First(c => engine.IsTool(c) && rules.OwnArchetypes(c, new string[0]).Count > 0 && !rules.TagsOf(c).Contains("dragon"));
        run.Deck = filler.Concat(new[] { first }).ToList();
        run.Copies.Clear();
        RunCopies.Sync(run);
        run.Remix.EchoPasses = 1;
        Answer(true, 0, tool, plain);
        Check(run.Remix.EchoTag == "dragon" && run.Remix.EchoPasses == 1, "a tool (" + tool + ") moves no echo and passes none over");
        run.Remix.EchoTag = null; run.Remix.EchoPasses = 0;
        Answer(false, 0, tool, plain);
        // remix 8.66: with no course yet there is nothing to move: the card taken is the choice.
        Check(run.Remix.EchoTag != null && rules.TagsOf(tool).Contains(run.Remix.EchoTag), "with no echo yet, a tool's archetype is the choice (" + run.Remix.EchoTag + ")");
        run.Remix.EchoTag = "dragon";
        // Passed over twice, it rests three offers and comes back.
        run.Remix.EchoPasses = 2;
        for (int i = 0; i < 3; i++) { Check(engine.EchoChance(run, null) == 0, "the echo rests"); Answer(false, -1, plain, other); }
        Check(engine.EchoChance(run, null) == 50, "after three offers the echo is back");
        var dragons = DragonDeck(engine, "MAGE");
        run.Remix.EchoTag = "dragon";
        run.Remix.EchoPasses = 0;
        Check(engine.EchoChance(run, rules.Profile(dragons, RunAffixCards.Engine)) == 0, "once the archetype is active, the echo stops");

        // The cards passed over and the copy cap win over the echo.
        RunState gone = Open(engine, "MAGE", filler, 4, RunRewardKind.CardPick, 60);
        foreach (string c in engine.Admission.PickPool("MAGE").Where(c => rules.TagsOf(c).Contains("dragon"))) gone.Remix.Ignored[c] = new RunIgnoredCard { Times = 2 };
        for (int i = 0; i < 20; i++)
        {
            gone.Remix.EchoTag = "dragon";
            gone.Remix.EchoPasses = 0;
            engine.Skip(gone);
            Check(!gone.Offer.Options.Any(Has) && !gone.Remix.EchoShown, "the echo brings no card that is gone for the run");
        }
        return "echo: " + all + ", " + half + " and " + none + " % of the offers";
    }

    // 13: what the deck lacks pushes one slot of an offer, less than the archetype does.
    private static string Needs(RunEngine engine, Func<RunDefinition, RunEngine> make)
    {
        RunArchetypes rules = engine.Definition.Remix.Archetypes;
        RunOfferNeeds needs = rules.Needs;
        IRunAffixCards cards = engine.Admission.AffixCards;
        Check(needs != null && needs.Push > 0 && needs.Push < RunArchetypes.TagBonus && needs.Push < RunArchetypes.SupportBonus, "a need pushes less than the archetype");
        Throws<InvalidDataException>(() => Definition(r => ((Dictionary<string, object>)((Dictionary<string, object>)r["archetypes"])["needs"])["drow"] = 1L), "a misspelt need is refused");
        bool Is(string need, string c) => needs.Answers(need, rules, cards, c);
        // Plain cards: of no real archetype nor key, so the decks below lean nowhere.
        var plain = engine.Admission.PickPool("MAGE").Where(c => rules.OwnArchetypes(c, new string[0]).Count() == 0 && !engine.IsLegendary(c)
            && !rules.Keys.Any(k => k.Key.Matches(rules, cards, c, new string[0], null))).ToList();
        var removal = plain.Where(c => Is("removal", c)).ToList();
        var draw = plain.Where(c => Is("draw", c) && !Is("removal", c)).ToList();
        var none = plain.Where(c => !Is("draw", c) && !Is("removal", c) && !Is("heal", c) && !rules.IsBoardClear(cards, c) && !rules.TagsOf(c).Any(needs.AggroTags.Contains)).ToList();
        // The cards of `start`, then plain minions from `low` to `high` Mana, up to ten.
        List<string> Deck(IEnumerable<string> start, int low, int high) => start.Concat(Enumerable.Range(0, 20)
            .SelectMany(_ => none.Where(c => cards.TypeOf(c) == "MINION" && cards.CostOf(c) >= low && cards.CostOf(c) <= high))).Take(10).ToList();
        Check(removal.Count >= 1 && draw.Count >= 1, "the Mage has removal and draw of no archetype (" + removal.Count + ", " + draw.Count + ")");
        List<string> Three(List<string> of) => Enumerable.Range(0, 3).Select(i => of[i % of.Count]).ToList();
        string Urgent(List<string> held, int beaten) => needs.MostUrgent(rules, cards, held, beaten);
        var cheap = none.Where(c => cards.TypeOf(c) == "MINION" && cards.CostOf(c) <= 2).Take(3).ToList();
        Check(Urgent(Deck(cheap.Concat(Three(draw)), 4, 5), 0) == "removal", "a deck with no removal needs it");
        Check(Urgent(Deck(cheap.Concat(Three(removal)), 4, 5), 0) == "draw", "a deck with no draw needs it");
        Check(Urgent(Deck(cheap.Concat(Three(removal)).Concat(Three(draw)), 5, 6), 0) != "heal" && Urgent(Deck(cheap.Concat(Three(removal)).Concat(Three(draw)), 5, 5), 4) == "heal",
            "healing is asked for from the fourth fight on");
        Check(Urgent(Deck(Three(removal).Concat(Three(draw)), 7, 10), 0) == RunOfferNeeds.Curve, "a deck of dear cards needs cheap ones");
        Check(Urgent(none.Take(5).ToList(), 0) == null, "a small deck is not judged");
        var fast = Deck(Three(removal).Concat(Three(draw)).Where(c => cards.CostOf(c) <= 3), 1, 2);
        Check(needs.Aggressive(rules, cards, fast) && Urgent(fast, 6) != "heal", "an aggressive deck is not pushed to healing");

        // The curve's fill: a cheap card to a deck short of them, one at most, and only where the offer had none.
        RunEngine unfilled = make(Definition(r => ((Dictionary<string, object>)((Dictionary<string, object>)((Dictionary<string, object>)r["archetypes"])["needs"])["curve"]).Remove("fill")));
        bool Low(string c) => cards.CostOf(c) <= needs.FillCost;
        Check(needs.FillAfter == 0 && needs.FillFrom >= 3 && needs.FillDraft < 100 && needs.FillCost == 3, "the fill is the draft's alone, never its first picks' nor certain");
        var dear = Deck(Three(removal).Concat(Three(draw)).Where(c => cards.CostOf(c) > 3), 4, 7).Take(6).ToList();
        int filled = 0, had = 0;
        for (long seed = 1; seed <= 400; seed++)
        {
            var on = Cards(RunArchetypeTests.Offer(engine, "MAGE", dear, RunRewardKind.Draft, seed)).ToList();
            var off = Cards(RunArchetypeTests.Offer(unfilled, "MAGE", dear, RunRewardKind.Draft, seed)).ToList();
            if (off.Any(Low)) { had++; Check(on.SequenceEqual(off), "seed " + seed + ": an offer with a cheap card stays as it was"); continue; }
            int changed = Enumerable.Range(0, on.Count).Count(i => on[i] != off[i]);
            Check(changed <= 1 && on.Count(Low) == changed, "seed " + seed + ": one cheap card at most");
            filled += changed;
        }
        Check(filled * 100 >= (400 - had) * 50 && filled * 100 <= (400 - had) * 90, "a cheap card in about " + needs.FillDraft + " % of the offers without one (" + filled + " of " + (400 - had) + ")");
        // The first picks, a deck with enough cheap ones and every offer after the draft are dealt as before.
        var light = dear.Take(4).Concat(Deck(new string[0], 1, 2).Take(2)).Concat(none.Where(c => cards.CostOf(c) == 3).Take(1)).ToList();
        for (long seed = 1; seed <= 60; seed++)
            Check(Cards(RunArchetypeTests.Offer(engine, "MAGE", dear, RunRewardKind.CardPick, seed)).SequenceEqual(Cards(RunArchetypeTests.Offer(unfilled, "MAGE", dear, RunRewardKind.CardPick, seed)))
                && Cards(RunArchetypeTests.Offer(engine, "MAGE", dear.Take(2), RunRewardKind.Draft, seed)).SequenceEqual(Cards(RunArchetypeTests.Offer(unfilled, "MAGE", dear.Take(2), RunRewardKind.Draft, seed))),
                "seed " + seed + ": the first picks and the offers after the fights are dealt as before");
        for (long seed = 1; seed <= 60; seed++)
            Check(Cards(RunArchetypeTests.Offer(engine, "MAGE", light, RunRewardKind.Draft, seed)).SequenceEqual(Cards(RunArchetypeTests.Offer(unfilled, "MAGE", light, RunRewardKind.Draft, seed))),
                "seed " + seed + ": a deck with enough cheap cards is dealt as before");

        // The push: a deck with draw missing, with the rule and without it.
        RunEngine without = make(Definition(r => ((Dictionary<string, object>)r["archetypes"]).Remove("needs")));
        var deck = cheap.Concat(Three(removal)).Concat(none.Where(c => cards.TypeOf(c) == "SPELL").Take(2)).Concat(none.Where(c => cards.TypeOf(c) == "MINION" && (cards.CostOf(c) == 4 || cards.CostOf(c) == 5)).Take(2)).ToList();
        int Shown(RunEngine of, out int most)
        {
            int n = 0;
            most = 0;
            for (long seed = 1; seed <= 600; seed++)
            {
                int some = Cards(RunArchetypeTests.Offer(of, "MAGE", deck, RunRewardKind.CardPick, seed)).Count(c => Is("draw", c));
                if (some > 0) n++;
                most = Math.Max(most, some);
            }
            return n;
        }
        Check(rules.LackingType(deck, cards) == null && rules.Profile(deck, cards)?.Dominant == null && Urgent(deck, 0) == "draw", "the deck lacks draw alone (" + Urgent(deck, 0) + ", type " + rules.LackingType(deck, cards) + ", " + rules.Profile(deck, cards)?.Dominant + ")");
        int with = Shown(engine, out _), bare = Shown(without, out _);
        Check(with > bare && with < 600 * 3 / 4, "a moderate push: draw in " + with + " of 600 offers, " + bare + " without it");
        // Nothing to push while the offer has its board clear or card type to bring (the curve's fill, above, is a rule of its own).
        var minions = engine.Admission.PickPool("MAGE").Where(c => IsType(c, CardType.MINION)).Take(10).ToList();
        for (long seed = 1; seed <= 60; seed++)
            Check(Cards(RunArchetypeTests.Offer(unfilled, "MAGE", minions, RunRewardKind.CardPick, seed)).SequenceEqual(Cards(RunArchetypeTests.Offer(without, "MAGE", minions, RunRewardKind.CardPick, seed))),
                "seed " + seed + ": the type mix is the one need of the offer");
        return "needs: draw in " + with + " of 600 offers to a deck with none, " + bare + " without the rule";
    }

    // 9: the run's gold by default, 10 + the round.
    private static void Gold()
    {
        var shop = new RunShopOptions();
        Check(shop.Win == 10 && shop.PerRound == 1 && shop.GoldFor(1) == 11 && shop.GoldFor(7) == 17, "a win pays 10 and 1 per round");
    }
}
