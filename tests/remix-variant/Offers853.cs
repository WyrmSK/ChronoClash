using System;
using System.Collections.Generic;
using System.Linq;
using SabberStoneCore.Enums;
using EngineCard = SabberStoneCore.Model.Card;
using EngineCards = SabberStoneCore.Model.Cards;

// remix 8.53: the offers' rules on the real variant, its curation and tags included. A seeded simulation of a few hundred offers
// for a Shaman with Dragon, Overload, Spell Damage and Starship decks prints what they show (the shares of class, neutral and
// other-class cards, and of cards of the archetype), and the enhanced boss's legendary relic pick. Program.Main calls Run.
internal static class Offers853
{
    private static string ClassOf(string id) => EngineCards.FromId(id).Class.ToString();

    // A deck that builds the archetype: five or six cards of it and as many fillers, a third spells so the type mix stays out of it.
    internal static List<string> Deck(RunDefinition def, RunEngine engine, string cls, string tag, int cards = 6)
    {
        RunArchetypes archetypes = def.Remix.Archetypes;
        IRunAffixCards answers = engine.Admission.AffixCards;
        bool Plain(string id) => !engine.IsLegendary(id) && !archetypes.Keys.Any(k => !k.WeighOnly && k.Id != tag && k.Key.Matches(archetypes, answers, id, new string[0], null));
        var pool = engine.Admission.Classes.SelectMany(c => engine.Admission.PickPool(c)).Distinct().Where(id => ClassOf(id) == cls || ClassOf(id) == "NEUTRAL")
            .OrderBy(id => ClassOf(id) == cls ? 0 : 1).ThenBy(id => id, StringComparer.Ordinal).ToList();
        var mine = pool.Where(id => archetypes.TagsOf(id).Contains(tag) && Plain(id)).Take(cards).ToList();
        var filler = engine.Admission.PickPool(cls).Where(id => answers.TypeOf(id) == "SPELL" && Plain(id) && archetypes.TagsOf(id).All(t => archetypes.WeightOf(t) == 0)).Take(5).ToList();
        return mine.Concat(filler).ToList();
    }

    private static RunState Open(RunEngine engine, string cls, List<string> deck, long seed, int beaten, int offers)
    {
        RunState state = engine.Start(cls, "HERO_02", seed);
        state.Deck = deck.ToList();
        state.Copies.Clear();
        RunCopies.Sync(state);
        state.BossesDefeated = beaten;
        state.Remix.Map = false;
        state.PendingRewards = Enumerable.Repeat(RunRewardKind.LootPick, offers).ToList();
        state.Offer = new RunOffer { Kind = RunRewardKind.LootPick };
        engine.Skip(state);
        return state;
    }

    private static string Percent(int n, int of) => (100.0 * n / of).ToString("0.0", System.Globalization.CultureInfo.InvariantCulture) + " %";

    // Whole drafts of every class, 40 seeds each: the first offer's three archetypes (and a reroll's), and how often the later
    // offers echo the archetype last taken. The player takes a card of the echoed archetype when there is one, else the first card.
    private static void Echo(RunDefinition def, RunEngine engine, Action<bool, string> check)
    {
        RunArchetypes archetypes = def.Remix.Archetypes;
        int first = 0, three = 0, rerolls = 0, repeated = 0, later = 0, live = 0, echoed = 0, has = 0;
        foreach (string cls in engine.Admission.Classes)
            for (long seed = 1; seed <= 40; seed++)
            {
                RunState state = engine.Start(cls, "HERO_08", seed);
                while (state.Offer != null && state.Offer.Kind != RunRewardKind.Draft) engine.Choose(state, 0);
                var plates = new List<string>();
                for (int roll = 0; roll < 2 && state.Offer != null; roll++)
                {
                    var tags = state.Offer.Options.Select(o => engine.PlateTag(o.Cards[0], null, state.Deck, cls)).ToList();
                    first++;
                    if (tags.Distinct().Count() == 3 && tags.All(t => t != null)) three++;
                    if (roll > 0) { rerolls++; if (tags.Any(plates.Contains)) repeated++; }
                    check(state.Offer.Options.Count == 3 && state.Offer.Options.Any(o => ClassOf(o.Cards[0]) == cls), cls + " seed " + seed + ": the first offer has a class card");
                    plates.AddRange(tags);
                    if (roll > 0 || engine.RerollsLeft(state) == 0) break;
                    engine.Reroll(state);
                }
                engine.Choose(state, 0);
                while (state.Offer != null && state.Offer.Kind == RunRewardKind.Draft)
                {
                    later++;
                    string tag = state.Remix.EchoTag;
                    int take = tag == null ? -1 : state.Offer.Options.FindIndex(o => archetypes.TagsOf(o.Cards[0]).Contains(tag));
                    if (engine.EchoChance(state, archetypes.Profile(state.Deck, engine.Admission.AffixCards)) > 0)
                    {
                        live++;
                        if (state.Remix.EchoShown) echoed++;
                        if (take >= 0) has++;
                    }
                    engine.Choose(state, Math.Max(0, take));
                }
            }
        Console.WriteLine("  first draft offer: three archetypes in " + Percent(three, first) + " of " + first + "; " + repeated + " of " + rerolls + " rerolls repeat one");
        Console.WriteLine("  echo: " + live + " of " + later + " later draft offers come before the archetype is active; " + Percent(echoed, live) + " of them roll the echo, " + Percent(has, live) + " have an option of the archetype");
        check(three == first && repeated == 0, "every first draft offer shows three archetypes, a reroll three others (" + three + " of " + first + ", " + repeated + " repeats)");
        check(echoed * 100 >= live * 95, "the offers echo the archetype taken until it is active (" + echoed + " of " + live + ")");
    }

    // remix 8.63 (the user): Thrall, Deathseer and rerolls. Every offer and every reroll still has a card that goes with Evolve.
    private static void Rerolled(RunDefinition def, RunEngine engine, Action<bool, string> check)
    {
        var deck = Deck(def, engine, "SHAMAN", "overload", 0).Concat(new[] { "ICC_481" }).ToList();
        int offers = 0, has = 0, repeated = 0;
        for (long seed = 1; seed <= 40; seed++)
        {
            RunState state = Open(engine, "SHAMAN", deck, seed, 0, 3);
            var before = new List<string>();
            while (state.Offer != null && state.Offer.Kind == RunRewardKind.LootPick)
            {
                RunDeckProfile profile = engine.OfferProfile(state);
                offers++;
                repeated += state.Offer.Options.Count(o => before.Contains(o.Cards[0]));
                before = state.Offer.Options.Select(o => o.Cards[0]).ToList();
                if (profile != null && profile.Held.Where(h => h.Key.Id == "evolve").Any(h => state.Offer.Options.Any(o => profile.Supports(h, o.Cards[0])))) has++;
                if (engine.RerollsLeft(state) > 0) engine.Reroll(state); else break;
            }
            check(state.Remix.KeyPasses.Count == 0, "a reroll passes no key card over");
        }
        Console.WriteLine("  rerolls: an Evolve card in " + has + " of " + offers + " offers and rerolls with Thrall, Deathseer");
        check(repeated == 0, "a reroll shows other cards (" + repeated + " repeated)");
        check(offers > 80 && has == offers, "Thrall's offers keep their Evolve card through the rerolls (" + has + " of " + offers + ")");
    }

    // remix 9.12 (the user: "if I play Void Soul cards it should push more Void Souls, no? the same for every class's archetypes"):
    // with two cards of a named theme in the deck, the theme is what it builds and most offers show one more.
    private static void Themes(RunDefinition def, RunEngine engine, Action<bool, string> check)
    {
        RunArchetypes archetypes = def.Remix.Archetypes;
        foreach (var (cls, tag, words) in new[] { ("DEMONHUNTER", "void-soul", @"Void\s+Soul"), ("DRUID", "treant", @"Treant"), ("PALADIN", "silver-hand", @"Silver\s+Hand\s+Recruit"),
            ("WARLOCK", "imp", @"\bImps?\b(?!-)"), ("WARLOCK", "soul-fragment", @"Soul\s+Fragment"), ("WARLOCK", "abyssal-curse", @"Abyssal\s+Curse"), ("MAGE", "volatile-skeleton", @"Volatile\s+Skeleton") })
        {
            bool Of(string id) => System.Text.RegularExpressions.Regex.IsMatch(engine.Admission.AffixCards.TextOf(id) ?? "", words);
            var pool = engine.Admission.PickPool(cls).OrderBy(id => id, StringComparer.Ordinal).ToList();
            var filler = pool.Where(id => engine.Admission.AffixCards.TypeOf(id) == "SPELL" && !Of(id) && archetypes.TagsOf(id).All(t => archetypes.WeightOf(t) == 0)).Take(4);
            var deck = pool.Where(id => ClassOf(id) == cls && Of(id) && !engine.IsLegendary(id)).Take(2).Concat(filler).ToList();
            const int offers = 200;
            int has = Enumerable.Range(1, offers).Count(seed => Open(engine, cls, deck, seed, 0, 3).Offer.Options.Any(o => Of(o.Cards[0])));
            Console.WriteLine("  theme " + cls + " " + tag + ": one more in " + Percent(has, offers) + " of the offers");
            check(engine.Follows(cls, tag) && has * 2 >= offers, cls + " offers push " + tag + " (" + has + " of " + offers + ")");
        }
    }

    // remix 8.64 (the user: an Undead Shaman never saw the Shaman's Undead): for each class and each archetype it plays with six cards
    // of its own or more, a deck of neutral cards of it: the offers show the class's own ones, and keep two class cards.
    private static void ClassFirst(RunDefinition def, RunEngine engine, Action<bool, string> check)
    {
        RunArchetypes archetypes = def.Remix.Archetypes;
        int decks = 0, alone = 0, left = 0;
        foreach (string cls in engine.Admission.Classes)
        {
            var pool = engine.Admission.PickPool(cls).ToList();
            var spells = pool.Where(id => engine.Admission.AffixCards.TypeOf(id) == "SPELL" && archetypes.OwnArchetypes(id, new string[0]).Count == 0).Take(3).ToList();
            var line = new List<string>();
            foreach (string tag in archetypes.Cards.Values.SelectMany(t => t).Distinct().OrderBy(t => t, StringComparer.Ordinal))
            {
                engine.ArchetypeCards(cls, tag, out int own, out _);
                if (archetypes.WeightOf(tag) <= 0 || own < def.Remix.Archetypes.Offers.OwnClassMin || !engine.Follows(cls, tag)) continue;
                var deck = pool.Where(id => ClassOf(id) == "NEUTRAL" && archetypes.TagsOf(id).Contains(tag) && !engine.IsLegendary(id))
                    .OrderBy(id => archetypes.OwnArchetypes(id, new string[0]).Count).Take(5).Concat(spells).ToList();
                if (deck.Count < 8 || engine.ArchetypeProfile(new RunState { Class = cls, Deck = deck })?.Dominant != tag) continue;
                int offers = 0, has = 0, classCards = 0;
                for (long seed = 1; seed <= 20; seed++)
                {
                    var shown = Open(engine, cls, deck, seed, 0, 3).Offer.Options.Select(o => o.Cards[0]).ToList();
                    offers++;
                    classCards += shown.Count(id => ClassOf(id) == cls);
                    if (shown.Any(id => ClassOf(id) == cls && archetypes.TagsOf(id).Contains(tag))) has++;
                    var ofIt = Enumerable.Range(0, 3).Where(i => ClassOf(shown[i]) == cls && archetypes.TagsOf(shown[i]).Contains(tag)).ToList();
                    if (ofIt.Count == 1) { alone++; if (ofIt[0] == 0) left++; }
                }
                decks++;
                line.Add(tag + " " + own + ":" + Percent(has, offers));
                check(has * 100 >= offers * 80, cls + " " + tag + ": the class's own cards come (" + has + " of " + offers + ", " + own + " own)");
                check(classCards * 10 >= offers * 18, cls + " " + tag + ": two class cards an offer (" + classCards + " in " + offers + ")");
            }
            Console.WriteLine("  Class first: " + cls + " " + string.Join(", ", line));
        }
        Console.WriteLine("  Class first: the only class card of the archetype is the left one in " + Percent(left, alone) + " of " + alone + " offers");
        check(left * 100 >= alone * 35 && left * 100 <= alone * 65, "the class card of the archetype is on either side (" + left + " of " + alone + ")");
        check(decks >= 40, "the check saw many archetypes (" + decks + ")");
    }

    // remix 8.65 (the user: the draft must not play itself): nine offers in a row to a deck that follows an archetype. Never all of it,
    // never two in a row with none, and at least two cards with a reason to be taken: the archetype, what the deck lacks or a
    // tool, good alone.
    private static void Bag(RunDefinition def, RunEngine engine, Action<bool, string> check)
    {
        RunArchetypes archetypes = def.Remix.Archetypes;
        IRunAffixCards cards = engine.Admission.AffixCards;
        // A reroll draws for the same tokens; an answer uses them up, and nine make a bag.
        {
            RunState state = Open(engine, "SHAMAN", Deck(def, engine, "SHAMAN", "overload"), 11, 3, 9);
            state.Rerolls = 3;
            var bag = state.Remix.Bag.ToList();
            check(bag.Count == 9 && bag.Count(t => t == RunEngine.BagArchetype) == 4 && bag.Count(t => t == RunEngine.BagNeed) == 2 && bag.Count(t => t == RunEngine.BagAlone) == 2, "the bag has its nine tokens (" + string.Join(" ", bag) + ")");
            var shown = state.Offer.Options.Select(o => o.Cards[0]).ToList();
            engine.Reroll(state);
            check(state.Remix.Bag.SequenceEqual(bag) && !state.Offer.Options.Select(o => o.Cards[0]).SequenceEqual(shown), "a reroll keeps the tokens and changes the cards");
            check(state.Remix.Clone().Bag.SequenceEqual(bag), "the run's copy keeps the bag");
            engine.Choose(state, 0);
            check(state.Remix.Bag.SequenceEqual(bag.Skip(3)), "an answer uses three tokens");
        }
        foreach (var (cls, tag) in new[] { ("SHAMAN", "overload"), ("SHAMAN", "deathrattle"), ("HUNTER", "beast"), ("PRIEST", "dragon"), ("ROGUE", "pirate"), ("WARLOCK", "demon"), ("MAGE", "secret"), ("WARRIOR", "armor") })
        {
            var deck = Deck(def, engine, cls, tag);
            int offers = 0, none = 0, one = 0, two = 0, all = 0, dry = 0, tempting = 0, alone = 0, needed = 0, noClass = 0;
            var lost = new Dictionary<string, int>();
            for (long seed = 1; seed <= 30; seed++)
            {
                RunState state = Open(engine, cls, deck, seed, 3, 9);
                bool before = true;
                while (state.Offer != null && state.Offer.Kind == RunRewardKind.LootPick)
                {
                    string now = engine.OfferProfile(state)?.Dominant;
                    if (now == null) { engine.Choose(state, 0); before = true; continue; }
                    var shown = state.Offer.Options.Select(o => o.Cards[0]).ToList();
                    var lacks = archetypes.Needs.Lacking(archetypes, cards, state.Deck, state.BossesDefeated);
                    bool clear = archetypes.WantsBoardClear(state.Deck, cards, state.BossesDefeated);
                    // Galakrond's Invoke cards are the plan as well.
                    RunDeckProfile plan = engine.OfferProfile(state);
                    bool On(string id) => archetypes.TagsOf(id).Contains(now) || plan.Held.Any(h => h.Key.Needed && plan.Supports(h, id)) || plan.Needed.Any(k => plan.Is(k, id));
                    bool Need(string id) => engine.IsTool(id) || clear && archetypes.IsBoardClear(cards, id) || lacks.Any(n => archetypes.Needs.Answers(n, archetypes, cards, id));
                    int on = shown.Count(On);
                    offers++;
                    if (on == 0) none++; else if (on == 1) one++; else if (on == 2) two++; else all++;
                    if (on == 0) lost[now + (state.Remix.EchoTag == now ? "" : "/" + state.Remix.EchoTag)] = (lost.TryGetValue(now + (state.Remix.EchoTag == now ? "" : "/" + state.Remix.EchoTag), out int was) ? was : 0) + 1;
                    if (on == 0 && !before) dry++;
                    before = on > 0;
                    if (shown.Count(id => On(id) || Need(id) || engine.IsAlone(id)) >= 2) tempting++;
                    if (shown.Any(id => !On(id) && engine.IsAlone(id))) alone++;
                    if (shown.Any(id => !On(id) && Need(id))) needed++;
                    if (!shown.Any(id => ClassOf(id) == cls)) noClass++;
                    engine.Choose(state, (int)((seed + offers) % 3));
                }
            }
            Console.WriteLine("  Bag: " + cls + " " + tag + ", " + offers + " offers: of the archetype none " + Percent(none, offers) + ", one " + Percent(one, offers) + ", two " + Percent(two, offers) + ", all " + Percent(all, offers)
                + "; two or more worth taking " + Percent(tempting, offers) + "; a tool or what it lacks " + Percent(needed, offers) + ", good alone " + Percent(alone, offers) + "; none of " + string.Join(" ", lost.Select(p => p.Key + " " + p.Value)));
            check(offers >= 200, cls + " " + tag + ": the bag saw its offers (" + offers + ")");
            check(dry <= offers / 50, cls + " " + tag + ": no two offers in a row without the archetype (" + dry + " of " + offers + ")");
            check(all * 100 <= offers * 3, cls + " " + tag + ": an offer is not all of the archetype (" + all + " of " + offers + ")");
            check(tempting * 100 >= offers * 80, cls + " " + tag + ": two cards worth taking (" + tempting + " of " + offers + ")");
            check(noClass == 0, cls + " " + tag + ": every offer has a class card (" + noClass + " without)");
        }
    }

    // remix 8.65 (the user: "would a great part of the pool not never appear?"): whole runs of card offers, a card taken at random.
    // Over them every class's pool comes up, the cards of no archetype as well.
    private static void Coverage(RunDefinition def, RunEngine engine, Action<bool, string> check)
    {
        RunArchetypes archetypes = def.Remix.Archetypes;
        int runs = int.TryParse(Environment.GetEnvironmentVariable("REMIX_COVER"), out int asked) ? asked : 25;
        var clock = System.Diagnostics.Stopwatch.StartNew();
        var seen = new Dictionary<string, int>();
        var pools = new HashSet<string>();
        foreach (string cls in engine.Admission.Classes)
        {
            var mine = new Dictionary<string, int>();
            var pool = engine.Admission.PickPool(cls).Distinct().ToList();
            pools.UnionWith(pool);
            for (long seed = 1; seed <= runs; seed++)
            {
                RunState state = Open(engine, cls, new List<string>(), 7000 + seed, (int)(seed % 8), 30);
                var random = new Random((int)seed);
                while (state.Offer != null && state.Offer.Kind == RunRewardKind.LootPick)
                {
                    foreach (RunOption o in state.Offer.Options) mine[o.Cards[0]] = (mine.TryGetValue(o.Cards[0], out int n) ? n : 0) + 1;
                    engine.Choose(state, random.Next(state.Offer.Options.Count));
                }
            }
            foreach (var p in mine) seen[p.Key] = (seen.TryGetValue(p.Key, out int n) ? n : 0) + p.Value;
            var own = pool.Where(id => ClassOf(id) == cls).ToList();
            Console.WriteLine("  Coverage: " + cls + ", " + runs + " runs: " + pool.Count(mine.ContainsKey) + " of " + pool.Count + " cards seen; of its own " + own.Count(mine.ContainsKey) + " of " + own.Count);
        }
        var none = pools.Where(id => !archetypes.TagsOf(id).Any(t => archetypes.WeightOf(t) > 0)).ToList();
        double Mean(IEnumerable<string> ids) => ids.Select(id => seen.TryGetValue(id, out int n) ? n : 0).DefaultIfEmpty(0).Average();
        var never = pools.Where(id => !seen.ContainsKey(id)).ToList();
        Console.WriteLine("  Coverage: all the classes " + (pools.Count - never.Count) + " of " + pools.Count + "; of no archetype " + none.Count(seen.ContainsKey) + " of " + none.Count
            + "; times each: no archetype " + Mean(none).ToString("0.0") + " (" + Mean(none.Where(id => !engine.IsAlone(id))).ToString("0.0") + " the common ones, " + Mean(none.Where(engine.IsAlone)).ToString("0.0") + " the " + none.Count(engine.IsAlone) + " good alone), the others " + Mean(pools.Except(none)).ToString("0.0") + "; " + clock.Elapsed.TotalSeconds.ToString("0") + " s");
        check((pools.Count - never.Count) * 100 >= pools.Count * 80, "the pool comes up over " + runs + " runs a class (" + never.Count + " of " + pools.Count + " never did)");
        check(Mean(none.Where(id => !engine.IsAlone(id))) >= Mean(pools.Except(none)) * 0.35, "a card of no archetype is not forgotten");
        Console.WriteLine("  Coverage: never seen: " + string.Join(", ", never.Take(60).Select(id => (EngineCards.FromId(id).Name ?? id) + " " + ClassOf(id))));
    }

    // remix 8.67 (the user: "are you going to test it for all the classes? I can't give you these one by one"): drafts of every class.
    // No card that asks for what is not there, no plate of what the class does not play, and an archetype refused twice rests.
    private static void Audit867(RunDefinition def, RunEngine engine, Action<bool, string> check)
    {
        RunArchetypes archetypes = def.Remix.Archetypes;
        var shaman = engine.Start("SHAMAN", "HERO_02", 1);
        shaman.Deck.Clear();
        check(engine.Unanswered(shaman, "GDB_444"), "Planetary Navigator asks a Shaman for Draenei it has not");
        shaman.Deck.Add(archetypes.Offers.Asks.First(a => a.Id == "draenei").Gives.OrderBy(id => id, StringComparer.Ordinal).First(id => id != "GDB_444"));
        check(!engine.Unanswered(shaman, "GDB_444"), "with another Draenei it may come");
        var warrior = engine.Start("WARRIOR", "HERO_01", 1);
        warrior.Deck.Clear();
        check(engine.Unanswered(warrior, "TRL_126", otherClass: true), "Captain Hooktusk asks a Warrior for Pirates in the deck");
        int offers = 0, dead = 0, plates = 0, refused = 0, again = 0, drafts = 0, once = 0, pushed = 0, closed = 0;
        string which = "";
        foreach (string cls in engine.Admission.Classes)
            for (int policy = 0; policy < 2; policy++)
                for (long seed = 1; seed <= 40; seed++)
                {
                    RunState state = engine.Start(cls, "HERO_08", 90000 + seed);
                    while (state.Offer != null && state.Offer.Kind != RunRewardKind.Draft) engine.Choose(state, 0);
                    var random = new Random((int)seed * 7 + policy);
                    string course = null;
                    int passes = 0;
                    drafts++;
                    while (state.Offer != null && state.Offer.Kind == RunRewardKind.Draft)
                    {
                        offers++;
                        RunDeckProfile profile = engine.OfferProfile(state);
                        string now = profile?.Dominant ?? state.Remix.EchoTag;
                        if (now != course) { course = now; passes = 0; }
                        bool Of(string id) => course != null && archetypes.TagsOf(id).Contains(course);
                        var cards = state.Offer.Options.Select(o => o.Cards[0]).ToList();
                        foreach (string id in cards)
                        {
                            bool other = ((IRunCardDeckClass)engine.Admission.AffixCards).FromAnotherClass(id, cls);
                            if (engine.Unanswered(state, id, other)) { dead++; which += " " + cls + ":" + (EngineCards.FromId(id).Name ?? id); }
                            string plate = engine.PlateTag(id, profile, state.Deck, cls);
                            if (plate != null && !engine.Follows(cls, plate) && archetypes.DeckCount(state.Deck, plate) < 3) plates++;
                        }
                        // Galakrond and C'Thun still come: their cards are nothing without them.
                        bool free = !(profile?.Needed.Any() == true || profile?.Held.Any(h => h.Key.Needed) == true);
                        if (passes >= 2 && free) { refused++; if (cards.Any(Of)) again++; }
                        // remix 8.67 (the user: refused once, "offer it again, but less, and other archetypes").
                        if (passes == 1 && free)
                        {
                            once++;
                            if (cards.Count(Of) > 1) pushed++;
                            if (!cards.Any(id => !Of(id) && engine.OwnArchetypes(id, state.Deck, cls).Count > 0)) closed++;
                        }
                        // 0: never the course's card when there is another; 1: any.
                        var off = Enumerable.Range(0, cards.Count).Where(i => !Of(cards[i])).ToList();
                        int pick = policy == 0 && off.Count > 0 ? off[random.Next(off.Count)] : random.Next(cards.Count);
                        passes = Of(cards[pick]) ? 0 : passes >= 2 ? 1 : cards.Any(Of) ? passes + 1 : passes;
                        engine.Choose(state, pick);
                    }
                }
        Console.WriteLine("  Audit: " + drafts + " drafts, " + offers + " offers; cards that ask for what is not there: " + dead + "; plates of what the class does not play: " + plates
            + "; after two refusals " + refused + " offers, " + again + " with the archetype still; after one " + once + ", " + pushed + " with more than one card of it, " + closed + " with no other archetype" + which);
        check(once > 500 && pushed * 100 <= once * 3 && closed * 100 <= once * 5, "an archetype refused once asks with one card beside another archetype (" + pushed + ", " + closed + " of " + once + ")");
        check(offers > 5000 && dead == 0, "no offer shows a card that asks for what neither deck nor class has (" + dead + ")");
        check(plates == 0, "no plate names what the class does not play (" + plates + ")");
        check(refused > 200 && again * 100 <= refused * 2, "an archetype refused twice rests for an offer (" + again + " of " + refused + " did not)");
    }

    // remix 8.66 (the user: "I took a Dragon first and saw no more Dragons"): whatever the first offer's card is, a tool as well, the
    // archetype on its plate is in the next offer when the class plays it.
    private static void FirstPick(RunDefinition def, RunEngine engine, Action<bool, string> check)
    {
        RunArchetypes archetypes = def.Remix.Archetypes;
        foreach (string cls in engine.Admission.Classes)
        {
            var foreign = engine.Admission.PickPool(cls).Where(id => engine.PlateTag(id, null, new string[0], cls) is string plate && !engine.Follows(cls, plate)).ToList();
            check(foreign.Count == 0, cls + ": no plate names what the class does not play (" + foreign.Count + ": " + string.Join(",", foreign.Take(5)) + ")");
        }
        string mummy = engine.Admission.PickPool("WARRIOR").First(id => EngineCards.FromId(id).Name == "Restless Mummy");
        check(engine.PlateTag(mummy, null, new string[0], "WARRIOR") == "rush", "Restless Mummy is Rush to a Warrior (" + engine.PlateTag(mummy, null, new string[0], "WARRIOR") + ")");
        int picks = 0, follow = 0, tools = 0, lost = 0, pushy = 0, shut = 0, again = 0, many = 0, closed = 0;
        string which = "";
        foreach (string cls in engine.Admission.Classes)
            for (long seed = 1; seed <= 40; seed++)
                for (int option = 0; option < 3; option++)
                {
                    RunState state = engine.Start(cls, "HERO_08", seed);
                    while (state.Offer != null && state.Offer.Kind != RunRewardKind.Draft) engine.Choose(state, 0);
                    string card = state.Offer.Options[option].Cards[0], plate = engine.PlateTag(card, null, state.Deck, cls);
                    picks++;
                    if (plate == null || !engine.Follows(cls, plate)) continue;
                    follow++;
                    if (engine.IsTool(card)) tools++;
                    engine.Choose(state, option);
                    // remix 8.66 (the user: six Lifesteals passed over, "never a way out"): one card of it and one of another archetype; a
                    // second reroll has none of it.
                    bool Of(RunOption o) => archetypes.IsOf(o.Cards[0], plate, state.Deck, engine.Admission.AffixCards);
                    bool Way(RunOption o) => !Of(o) && engine.OwnArchetypes(o.Cards[0], new string[0], cls).Count > 0;
                    bool there = state.Offer != null && state.Offer.Options.Any(Of);
                    if (there && state.Remix.EchoTag == plate && engine.OfferProfile(state)?.Dominant == null)
                    {
                        pushy++;
                        if (state.Offer.Options.Count(Of) > 1) many++;
                        if (!state.Offer.Options.Any(Way)) shut++;
                        state.Offer.Rerolls = 0;
                        for (int roll = 0; roll < 2 && engine.RerollsLeft(state) > 0; roll++) engine.Reroll(state);
                        if (state.Offer.Rerolls >= 2) { again++; if (state.Offer.Options.Any(Of) || !state.Offer.Options.Any(Way)) closed++; }
                    }
                    if (there) continue;
                    lost++;
                    which += " " + cls + ":" + (EngineCards.FromId(card).Name ?? card) + "/" + plate;
                }
        Console.WriteLine("  First pick: " + picks + " picks, " + follow + " with a plate the class plays (" + tools + " tools); the next offer without it: " + lost + which);
        Console.WriteLine("  First pick: " + pushy + " second offers, " + many + " with more than one card of it, " + shut + " with no other archetype; " + again + " rerolled twice, " + closed + " with no way out");
        check(pushy > 300 && many * 100 <= pushy * 3 && shut * 100 <= pushy * 3, "one card is no course: one of it, one of another (" + many + ", " + shut + " of " + pushy + ")");
        check(again > 300 && closed * 100 <= again * 3, "a second reroll leaves it (" + closed + " of " + again + ")");
        check(follow * 100 >= picks * 80 && tools > 0, "the first offers show what the class plays (" + follow + " of " + picks + ", " + tools + " tools)");
        check(lost == 0, "the first pick's archetype is in the next offer (" + lost + " of " + follow + " not:" + which + ")");
    }

    // remix 8.63 (the user): a Shaman's Demons, a Priest's Murlocs. Taken, they are in the deck; nothing is pushed for them.
    // remix 8.71 (the user: Corrupt the Waters first, "I have to play Battlecries, that is an anchor already", and the next offer had
    // another Quest): every Quest of the pool pushes what it asks for, by its own text, from the next offer on.
    private static void Quests(RunDefinition def, RunEngine engine, Action<bool, string> check)
    {
        RunArchetypes archetypes = def.Remix.Archetypes;
        IRunAffixCards cards = engine.Admission.AffixCards;
        // remix 8.98 (the user: Sanctuary is a little mission of its own): a Sidequest is no Quest here, it steers nothing.
        var isQuest = new System.Text.RegularExpressions.Regex("^\\W*(Repeatable\\s+)?[Qq]uest(line)?\\s*:");
        var sides = engine.Admission.Classes.SelectMany(cls => engine.Admission.PickPool(cls)).Distinct()
            .Where(id => System.Text.RegularExpressions.Regex.IsMatch(cards.TextOf(id) ?? "", "\\bSidequest\\b[^:.]{0,8}:")).ToList();
        check(new[] { "DRG_008", "DRG_051", "DRG_251", "DRG_255", "DRG_258", "DRG_317", "DRG_323", "DRG_324", "TLC_EVENT_400" }.All(sides.Contains) && sides.All(id => !archetypes.TagsOf(id).Contains("quest") && !archetypes.Keys.Any(k => k.Key.Rules.Any(r => r.Cards.Contains(id)))),
            "the Sidequests are no course (" + string.Join(", ", sides) + ")");
        RunDeckProfile mummies = archetypes.Profile(new[] { "ULD_431", "DRG_258" }, cards);
        check(mummies.Count["quest"] == 1 && !archetypes.IsOf("CORE_EX1_383", "quest", new[] { "ULD_431", "DRG_258" }, cards),
            "with Making Mummies and Sanctuary, a Taunt is no Quest card");
        var clock = System.Diagnostics.Stopwatch.StartNew();
        int seen = 0, next = 0, empty = 0, others = 0, offers = 0, plates = 0, twice = 0;
        string which = "", missing = "", lines = "";
        foreach (string cls in engine.Admission.Classes)
            foreach (string quest in engine.Admission.PickPool(cls).Where(id => isQuest.IsMatch(System.Text.RegularExpressions.Regex.Replace(cards.TextOf(id) ?? "", "<[^>]*>|\\[x\\]", ""))).Distinct())
            {
                string name = EngineCards.FromId(quest).Name;
                if (!archetypes.Keys.Any(k => k.Course == "quest" && k.Key.Rules.Any(r => r.Cards.Contains(quest)))) { missing += " " + name; continue; }
                seen++;
                int fed = engine.Admission.PickPool(cls).Count(id => archetypes.IsOf(id, "quest", new[] { quest }, cards)), taken = 0, shown = 0;
                for (long seed = 1; seed <= 12; seed++)
                {
                    RunState state = engine.Start(cls, "HERO_08", seed);
                    while (state.Offer != null && state.Offer.Kind != RunRewardKind.Draft) engine.Choose(state, 0);
                    state.Offer.Options[0].Cards[0] = quest;
                    engine.Choose(state, 0);
                    bool bare = false;
                    for (int pick = 0; pick < 5 && state.Offer != null && state.Offer.Kind == RunRewardKind.Draft; pick++)
                    {
                        bool Feeds(RunOption o) => archetypes.IsOf(o.Cards[0], "quest", state.Deck, cards);
                        offers++; shown++;
                        others += state.Offer.Options.Count(o => isQuest.IsMatch(System.Text.RegularExpressions.Regex.Replace(cards.TextOf(o.Cards[0]) ?? "", "<[^>]*>|\\[x\\]", "")));
                        int at = state.Offer.Options.FindIndex(Feeds);
                        if (at < 0 && bare) { twice++; which += " twice:" + name + "#" + seed + "[" + string.Join(",", state.Deck) + " -> " + engine.OfferProfile(state)?.Dominant + "/" + state.Remix.EchoTag + " | " + string.Join(",", state.Offer.Options.Select(o => o.Cards[0])) + " bag " + string.Join(",", state.Remix.Bag) + " passes " + string.Join(",", state.Remix.KeyPasses) + "]"; }
                        bare = at < 0;
                        if (at < 0) { if (pick == 0) { next++; which += " " + name + "#" + seed; } else empty++; }
                        else { taken++; if (engine.PlateTag(state.Offer.Options[at].Cards[0], engine.ArchetypeProfile(state), state.Deck, cls) == null) { plates++; which += " plate:" + name + "/" + state.Offer.Options[at].Cards[0]; } }
                        engine.Choose(state, Math.Max(at, 0));
                    }
                }
                lines += "; " + name + " " + fed + " cards, " + taken + "/" + shown;
            }
        Console.WriteLine("  Quests 8.71 (" + clock.ElapsedMilliseconds / Math.Max(1, offers) + " ms an offer): " + seen + " quests, " + offers + " offers after one; the next without what it asks: " + next + which + "; later ones without: " + empty + "; another Quest shown " + others + " times; fed with no plate " + plates + lines);
        check(missing == "" && seen >= 30, "every Quest of the pool says what it asks for (" + seen + "; missing:" + missing + ")");
        check(next == 0, "the offer after a Quest has what the Quest asks for (" + next + ":" + which + ")");
        // The bag (4 of 9) leaves an offer without it now and then, never two in a row.
        check(twice == 0 && empty * 100 <= offers * 10, "and no two offers in a row lack it (" + twice + "; " + empty + " of " + offers + " without:" + which + ")");
        check(others * 100 <= offers * 5, "a Quest does not bring another Quest (" + others + " in " + offers + " offers)");
        // Taken late, it is no change of plan: Elementals stay the deck's course.
        var elementals = engine.Admission.PickPool("SHAMAN").Where(id => archetypes.TagsOf(id).Contains("elemental") && archetypes.IsOf(id, "quest", new[] { "ULD_291" }, cards)).Take(5).ToList();
        check(archetypes.Profile(elementals.Concat(new[] { "ULD_291" }).ToList(), cards).Dominant == "elemental"
            && archetypes.Profile(new[] { "ULD_291" }.Concat(elementals).ToList(), cards).Dominant == "quest", "a Quest leads what is taken after it, not what came before");
        check(plates == 0, "what a Quest asks for has a plate (" + plates + " without:" + which + ")");
    }

    // remix 9.01 (the user: "Reborn, Reborn, Reborn as a Paladin, the Reborn Quest should come"): three cards of what a Quest asks for
    // bring it to the next offer, once; two do not, a deck with a Quest does not, and the Quests any deck meets never are.
    private static void CalledQuests(RunDefinition def, RunEngine engine, Action<bool, string> check)
    {
        RunArchetypes archetypes = def.Remix.Archetypes;
        IRunAffixCards cards = engine.Admission.AffixCards;
        var open = new HashSet<string> { "ULD_131", "UNG_116", "ULD_433", "SW_450", "TLC_817", "SW_433", "TLC_229", "ULD_291", "ULD_140", "TLC_602" };
        int called = 0, left = 0, offers = 0, came = 0, two = 0, again = 0, held = 0, shut = 0, clears = 0, stuck = 0;
        string which = "", lines = "";
        foreach (string cls in engine.Admission.Classes)
            foreach (RunKeyCard key in archetypes.Keys.Where(k => k.Course == "quest" && engine.Admission.PickPool(cls).Contains(k.Key.Rules[0].Cards.First())))
            {
                string quest = key.Key.Rules[0].Cards.First();
                check(key.Calls == (open.Contains(quest) ? 0 : 3), key.Name + " is called for by " + key.Calls + " cards");
                if (key.Calls == 0) { left++; continue; }
                called++;
                // Cards this Quest asks for and that feed no other as much: the one the deck calls for first is this one.
                var feeds = engine.Admission.PickPool(cls).Where(id => engine.Admission.CanPlay(id) && archetypes.IsOf(id, "quest", new[] { quest }, cards)).Distinct()
                    .OrderBy(id => archetypes.Keys.Count(k => k.Calls > 0 && k != key && engine.Admission.PickPool(cls).Contains(k.Key.Rules[0].Cards.First()) && k.Support.Matches(archetypes, cards, id, null, null)))
                    .ThenBy(id => id, StringComparer.Ordinal).ToList();
                int good = 0, tries = 0;
                for (long seed = 1; seed <= 6; seed++)
                {
                    // `count` cards of it in the deck and the rest of the draft off it, up to the next offer.
                    RunState At(int count, string extra)
                    {
                        RunState made = engine.Start(cls, "HERO_08", seed);
                        while (made.Offer != null && made.Offer.Kind != RunRewardKind.Draft) engine.Choose(made, 0);
                        var want = Enumerable.Range(0, count).Select(i => feeds[(int)(seed + i) % Math.Min(feeds.Count, 12)]).ToList();
                        if (extra != null) want.Add(extra);
                        foreach (string card in want)
                        {
                            // What the offer before it showed by luck is no pass of this test's.
                            for (int i = 0; i < made.Offer.Options.Count; i++) made.Offer.Options[i].Cards[0] = card;
                            engine.Choose(made, 0);
                        }
                        return made;
                    }
                    bool Shows(RunState run) => run.Offer != null && run.Offer.Options.Any(o => o.Cards.Contains(quest));
                    RunState state = At(3, null);
                    if (archetypes.Called(state.Deck, cards).FirstOrDefault(k => engine.Admission.PickPool(cls).Contains(k.Key.Rules[0].Cards.First())) != key) continue;
                    offers++; tries++;
                    if (!Shows(state)) { which += " " + key.Name + "#" + seed + "[" + string.Join(",", state.Deck) + " -> " + string.Join(",", state.Offer.Options.Select(o => o.Cards[0])) + "]"; continue; }
                    came++; good++;
                    if (state.Offer.Options.Count != 3 || state.Offer.Options.Select(o => o.Cards[0]).Distinct().Count() != 3) shut++;
                    RunDeckProfile builds = engine.OfferProfile(state);
                    if (builds != null && state.Offer.Options.All(o => o.Cards.Contains(quest) || builds.OnArchetype(o.Cards[0]))) stuck++;
                    // Taken: no other Quest is called for. Passed over: it does not come back on its own.
                    RunState taken = At(3, null);
                    engine.Choose(taken, taken.Offer.Options.FindIndex(o => o.Cards.Contains(quest)));
                    if (archetypes.Called(taken.Deck, cards).Count > 0) held++;
                    engine.Choose(state, state.Offer.Options.FindIndex(o => !o.Cards.Contains(quest)));
                    if (state.Remix.KeyPasses.TryGetValue("call-" + key.Id, out int passed) && passed == 1) clears++;
                    for (int i = 0; i < 3 && state.Offer != null && state.Offer.Kind == RunRewardKind.Draft; i++) { if (Shows(state)) again++; engine.Choose(state, 0); }
                    if (Shows(At(2, null))) two++;
                }
                lines += "; " + key.Name + " " + good + "/" + tries + " of " + feeds.Count;
            }
        Console.WriteLine("  Quests called 9.01: " + called + " called, " + left + " not; shown in " + came + " of " + offers + " offers; with two cards " + two + "; again " + again + "; no way out " + stuck + lines);
        check(called == 28 && left == 10, "28 Quests are called for, 10 are not (" + called + ", " + left + ")");
        check(offers >= called * 3 && came == offers, "three cards of what a Quest asks for bring it to the next offer (" + came + " of " + offers + ":" + which + ")");
        check(shut == 0, "as one of three different options (" + shut + ")");
        check(lines.IndexOf(" 0/0 ", StringComparison.Ordinal) < 0, "every one of them was tried (" + lines + ")");
        check(stuck * 100 <= came * 5, "the offer keeps a card off the deck's archetype (" + stuck + " of " + came + " without)");
        check(clears == came && again == 0, "once: passed over, it does not come back (" + clears + " noted of " + came + ", " + again + " again)");
        check(held == 0, "a deck with a Quest calls for no other (" + held + ")");
        check(two * 100 <= offers * 5, "two cards do not bring it (" + two + " of " + offers + ")");
        var reborn = engine.Admission.PickPool("PALADIN").Where(id => archetypes.IsOf(id, "quest", new[] { "ULD_431" }, cards)).Take(3).ToList();
        check(archetypes.Called(reborn, cards).FirstOrDefault()?.Id == "quest-uld-431", "Reborn, Reborn, Reborn: Making Mummies (" + string.Join(", ", reborn) + ")");
        var hurt = new[] { "YOP_033", "GIL_565", "GIL_543", "LOOT_043", "TIME_025", "LOOT_018", "FIR_955" };
        check(archetypes.Called(hurt, cards).FirstOrDefault()?.Id == "quest-sw-091" && archetypes.Called(hurt.Concat(new[] { "SW_091" }).ToList(), cards).Count == 0,
            "the user's Warlock: The Demon Seed, and nothing more once it is in");
    }

    private static void ClassIdentity(RunDefinition def, RunEngine engine, Action<bool, string> check)
    {
        RunArchetypes archetypes = def.Remix.Archetypes;
        foreach (var (cls, tag) in new[] { ("SHAMAN", "demon"), ("PRIEST", "murloc"), ("ROGUE", "divine-shield"), ("DRUID", "evolve"), ("WARLOCK", "jade"), ("SHAMAN", "undead"), ("ROGUE", "beast"), ("ROGUE", "big") })
        {
            check(!engine.Follows(cls, tag), cls + " does not play " + tag);
            var mine = engine.Admission.PickPool(cls).Concat(engine.Admission.PickPool("HUNTER")).Concat(archetypes.Cards.Keys).Distinct()
                .Where(id => archetypes.TagsOf(id).Contains(tag)).Take(4).ToList();
            var deck = engine.Admission.PickPool(cls).Where(id => archetypes.OwnArchetypes(id, new string[0]).Count == 0).Take(6).Concat(mine).ToList();
            int pushed = 0, classCards = 0, offers = 0;
            for (long seed = 1; seed <= 40; seed++)
            {
                RunState state = Open(engine, cls, deck, seed, 0, 3);
                state.Remix.EchoTag = tag;
                check(engine.EchoChance(state, engine.OfferProfile(state)) == 0, cls + ": no echo of " + tag);
                RunDeckProfile profile = engine.ArchetypeProfile(state);
                if (profile != null && (profile.Active.Contains(tag) || profile.Dominant == tag)) pushed++;
                offers++;
                classCards += state.Offer.Options.Count(o => ClassOf(o.Cards[0]) == cls);
            }
            Console.WriteLine("  Identity: " + cls + " with four " + tag + " cards: " + classCards + " class cards in " + offers + " offers");
            check(pushed == 0, cls + ": " + tag + " is not pushed");
            check(classCards >= offers * 2, cls + ": two class cards an offer (" + classCards + " in " + offers + ")");
        }
        foreach (var (cls, id, tag) in new[] { ("SHAMAN", "EDR_238", "big"), ("WARLOCK", "CORE_LOOT_368", "demon"), ("PALADIN", "DINO_404", "murloc"), ("HUNTER", "EX1_543", "beast"), ("WARRIOR", "CORE_WW_329", "mech") })
            check(engine.PlateTag(id, null, new string[0], cls) == tag, cls + ": " + id + " is first of all " + tag + " (" + engine.PlateTag(id, null, new string[0], cls) + ")");
        // Voidlord in a Warlock deck with as many Demons as Deathrattles, then with more Deathrattles.
        string Voidlord(int demons, int deathrattles)
        {
            List<string> Only(string tag, string not) => engine.Admission.PickPool("WARLOCK").Where(id => id != "CORE_LOOT_368" && archetypes.TagsOf(id).Contains(tag) && !archetypes.TagsOf(id).Contains(not)).ToList();
            var with = Only("demon", "deathrattle").Take(demons).Concat(Only("deathrattle", "demon").Take(deathrattles)).ToList();
            return engine.PlateTag("CORE_LOOT_368", engine.ArchetypeProfile(new RunState { Class = "WARLOCK", Deck = with }), with, "WARLOCK");
        }
        check(Voidlord(0, 3) == "deathrattle" && Voidlord(2, 4) == "deathrattle", "Voidlord is a Deathrattle to a Deathrattle deck (" + Voidlord(0, 3) + ", " + Voidlord(2, 4) + ")");
        check(Voidlord(3, 3) == "demon" && Voidlord(3, 0) == "demon", "and a Demon to a Warlock with as many of each (" + Voidlord(3, 3) + ", " + Voidlord(3, 0) + ")");
        // One card, the archetype of the moment: Nithogg (a Dragon that leaves two Eggs) in three Shaman decks.
        string Plate(string tag)
        {
            var with = engine.Admission.PickPool("SHAMAN").Where(id => id != "DRG_224" && archetypes.TagsOf(id).Contains(tag)
                && !archetypes.TagsOf(id).Any(t => t != tag && new[] { "dragon", "evolve", "token" }.Contains(t))).Take(4).ToList();
            check(with.Count == 4, "four " + tag + " cards for a Shaman (" + with.Count + ")");
            return engine.PlateTag("DRG_224", engine.ArchetypeProfile(new RunState { Class = "SHAMAN", Deck = with }), with);
        }
        check(Plate("evolve") == "evolve", "Nithogg is offered as Evolve to an Evolve deck (" + Plate("evolve") + ")");
        check(Plate("dragon") == "dragon", "Nithogg is offered as a Dragon to a Dragon deck (" + Plate("dragon") + ")");
        check(Plate("token") == "token", "Nithogg is offered for the board to a wide-board deck (" + Plate("token") + ")");
        foreach (var (cls, tag) in new[] { ("ROGUE", "starship"), ("SHAMAN", "starship"), ("MAGE", "excavate"), ("ROGUE", "lackey"), ("MAGE", "cthun"), ("WARRIOR", "invoke"), ("SHAMAN", "murloc"), ("WARLOCK", "demon"), ("SHAMAN", "totem"),
            ("SHAMAN", "overload"), ("SHAMAN", "big"), ("PRIEST", "undead"), ("HUNTER", "beast"), ("WARRIOR", "pirate"), ("PALADIN", "divine-shield") })
            check(engine.Follows(cls, tag), cls + " plays " + tag);
    }

    // remix 8.63 (the user): two Big cards, for each class. Every next offer has a Big card, and some of them are spells.
    private static void Big(RunDefinition def, RunEngine engine, Action<bool, string> check)
    {
        RunArchetypes archetypes = def.Remix.Archetypes;
        bool Is(string id) => archetypes.TagsOf(id).Contains("big");
        check(new[] { "EX1_543", "EX1_298", "EX1_573" }.All(Is), "King Krush, Ragnaros and Cenarius are Big");
        foreach (string cls in new[] { "SHAMAN", "DRUID", "PRIEST", "WARRIOR", "MAGE", "PALADIN", "HUNTER", "WARLOCK" })
        {
            bool Body(string id) => Is(id) && engine.Admission.AffixCards.TypeOf(id) == "MINION" && engine.Admission.AffixCards.CostOf(id) >= 7;
            var big = engine.Admission.PickPool(cls).Where(Is).ToList();
            RunKeyCard bodies = archetypes.Keys.Single(k => k.Id == "big-bodies");
            bool Helps(string id) => bodies.Support.Matches(archetypes, engine.Admission.AffixCards, id, null, null);
            var deck = Deck(def, engine, cls, "overload", 0).Take(8).Where(id => !Is(id) && !Helps(id)).Concat(big.Where(Body).Take(2)).ToList();
            // remix 8.68: a Druid's deck with two such cards already is short of big minions instead.
            RunDeckProfile lean = engine.ArchetypeProfile(new RunState { Class = cls, Deck = deck });
            bool enough = lean.Held.Any(h => h.Key.Id == "big-bodies" && lean.Missing(h, new string[0]) <= 0);
            int offers = 0, has = 0, spells = 0, helped = 0;
            for (long seed = 1; seed <= 40; seed++)
            {
                RunState state = Open(engine, cls, deck, seed, 0, 3);
                offers++;
                var shown = state.Offer.Options.Select(o => o.Cards[0]).Where(Is).ToList();
                if (shown.Count > 0) has++;
                if (state.Offer.Options.Any(o => enough ? Body(o.Cards[0]) : Helps(o.Cards[0]))) helped++;
                spells += shown.Count(id => engine.Admission.AffixCards.TypeOf(id) == "SPELL");
            }
            Console.WriteLine("  Big: " + cls + " has " + big.Count + " cards (" + big.Count(id => engine.Admission.AffixCards.TypeOf(id) == "SPELL") + " spells); two in the deck: in "
                + Percent(has, offers) + " of the next offers, " + spells + " spells; " + (enough ? "another big minion" : "a card that brings them down") + " in " + Percent(helped, offers));
            check(helped * 100 >= offers * 60, cls + ": two big minions bring what plays them early (" + helped + " of " + offers + ")");
            check(has * 100 >= offers * 60, cls + ": two Big cards bring more (" + has + " of " + offers + ")");
        }
    }

    // remix 8.62: one card that needs a key card is enough for the next offer to have it, for every class that can hold it.
    private static void Needed(RunDefinition def, RunEngine engine, Action<bool, string> check)
    {
        foreach (var (cls, card, keys) in new[] { ("SHAMAN", "DRG_248", "DRG_620"), ("ROGUE", "DRG_247", "DRG_610"), ("PRIEST", "DRG_246", "DRG_660"),
            ("WARLOCK", "DRG_250", "DRG_600"), ("WARRIOR", "DRG_249", "DRG_650"), ("MAGE", "OG_283", "OG_280 OG_279 BE_013 DMF_254"), ("HUNTER", "FP1_015", "FP1_014"), ("HUNTER", "FP1_014", "FP1_015") })
        {
            if (!engine.Admission.PickPool(cls).Any(id => keys.Contains(id))) { Console.WriteLine("  needed: no " + keys + " in the pool of " + cls); continue; }
            var deck = Deck(def, engine, cls, "overload", 0).Concat(new[] { card }).ToList();
            int first = 0, second = 0, gone = 0;
            for (long seed = 1; seed <= 40; seed++)
            {
                RunState state = Open(engine, cls, deck, seed, 0, 12);
                bool Has() => state.Offer.Options.Any(o => keys.Contains(o.Cards[0]));
                if (Has()) first++;
                int shown = 0;
                while (state.Offer != null && state.Offer.Kind == RunRewardKind.LootPick) { if (Has()) shown++; engine.Skip(state); }
                if (shown >= 2) second++;
                if (shown <= 2 * keys.Split(' ').Length) gone++;
            }
            Console.WriteLine("  needed: " + cls + " with one " + card + ": the key card in " + first + " of 40 next offers");
            check(first == 40, cls + ": the card that " + card + " needs is in the next offer (" + first + " of 40)");
            check(second == 40 && gone == 40, cls + ": passed over, it comes back once and then goes (" + second + ", " + gone + ")");
        }
    }

    // remix 8.59: a Shaman with Galakrond. While the player takes the Invoke cards every offer has one, until the pool has no more;
    // passed over in two offers in a row, they come no more than any other card, and taking one brings them back.
    private static void Galakrond(RunDefinition def, RunEngine engine, Action<bool, string> check)
    {
        RunArchetypes archetypes = def.Remix.Archetypes;
        bool Invoke(RunOption o) => archetypes.TagsOf(o.Cards[0]).Contains("invoke");
        var deck = Deck(def, engine, "SHAMAN", "overload", 0).Concat(new[] { "DRG_620" }).ToList();
        int before = 0, beforeHas = 0, after = 0, afterHas = 0, fed = 0, fedHas = 0, back = 0, again = 0;
        for (long seed = 1; seed <= 60; seed++)
        {
            RunState state = Open(engine, "SHAMAN", deck, seed, 0, 12);
            int passed = 0, rested = 0;
            while (state.Offer != null && state.Offer.Kind == RunRewardKind.LootPick)
            {
                bool has = state.Offer.Options.Any(Invoke);
                if (passed < 2) { before++; if (has) beforeHas++; }
                else if (rested++ < 3) { after++; if (has) afterHas++; }
                else
                {
                    back++;
                    check(has, "seed " + seed + ": after three offers at rest, Invoke comes back");
                    if (!has) break;
                    engine.Choose(state, state.Offer.Options.FindIndex(Invoke));
                    if (state.Remix.KeyPasses.Count == 0 && engine.OfferProfile(state).Held.Any(h => h.Key.Id == "galakrond")) again++;
                    break;
                }
                if (has) passed++;
                engine.Skip(state);
            }
            state = Open(engine, "SHAMAN", deck, seed, 0, 5);
            while (state.Offer != null && state.Offer.Kind == RunRewardKind.LootPick)
            {
                int take = state.Offer.Options.FindIndex(Invoke);
                fed++;
                if (take >= 0) fedHas++;
                engine.Choose(state, Math.Max(0, take));
            }
        }
        Console.WriteLine("  Galakrond: Invoke in " + Percent(beforeHas, before) + " of the offers until two are passed over, " + Percent(afterHas, after)
            + " after; taking them, in " + Percent(fedHas, fed) + " of the first five");
        check(beforeHas == before && before > 0, "every offer has an Invoke card while Galakrond steers (" + beforeHas + " of " + before + ")");
        check(after > 100 && afterHas * 100 < after * 15, "passed over twice, the Invoke cards stop coming (" + afterHas + " of " + after + ")");
        check(back > 40, "the Invoke cards come back after the rest (" + back + ")");
        check(fedHas * 100 >= fed * 95, "taking them keeps them coming (" + fedHas + " of " + fed + ")");
        check(again == back, "taking one again turns them back on (" + again + " of " + back + ")");
    }

    // A Shaman's deck that leans nowhere and lacks card draw: how many offers show draw, with the needs and without them.
    private static void Needs(RunDefinition def, RunAdmission admission, RunEngine engine, Action<bool, string> check)
    {
        RunArchetypes archetypes = def.Remix.Archetypes;
        RunOfferNeeds needs = archetypes.Needs;
        IRunAffixCards cards = admission.AffixCards;
        check(needs != null && needs.Push > 0, "the variant has the offers' needs");
        if (needs == null) return;
        bool Is(string need, string card) => needs.Answers(need, archetypes, cards, card);
        foreach (string cls in new[] { "SHAMAN", "WARRIOR" })
        {
            var plain = engine.Admission.PickPool(cls).Where(c => !Is("draw", c) && !engine.IsLegendary(c) && !archetypes.OwnArchetypes(c, new string[0]).Any()
                && !archetypes.Keys.Any(k => k.Key.Matches(archetypes, cards, c, new string[0], null))).ToList();
            var deck = plain.Where(c => Is("removal", c)).Take(3).ToList();
            foreach (string type in new[] { "SPELL", "MINION", "MINION" })
                deck.AddRange(plain.Where(c => cards.TypeOf(c) == type && !deck.Contains(c) && cards.CostOf(c) <= 4).Take(3));
            check(deck.Count >= needs.MinDeck && archetypes.LackingType(deck, cards) == null && needs.MostUrgent(archetypes, cards, deck, 0) == "draw",
                "the " + cls + " deck lacks draw alone (" + needs.MostUrgent(archetypes, cards, deck, 0) + ", " + deck.Count + " cards)");
            int Offers(out int many)
            {
                int n = 0;
                many = 0;
                for (long seed = 1; seed <= 100; seed++)
                {
                    RunState state = Open(engine, cls, deck, seed, 0, 4);
                    while (state.Offer != null && state.Offer.Kind == RunRewardKind.LootPick)
                    {
                        int draw = state.Offer.Options.Count(o => Is("draw", o.Cards[0]));
                        if (draw > 0) n++;
                        if (draw > 1) many++;
                        engine.Skip(state);
                    }
                }
                return n;
            }
            int with = Offers(out int two);
            archetypes.Needs = null;
            int without = Offers(out int before);
            archetypes.Needs = needs;
            Console.WriteLine("  needs, a " + cls + " deck with no draw: " + Percent(with, 400) + " of 400 loot picks show card draw (two or more: " + Percent(two, 400) + "), "
                + Percent(without, 400) + " without the rule (" + Percent(before, 400) + ")");
            check(with > without && with - without < 120, cls + ": a moderate push to draw (" + with + " against " + without + ")");
        }
    }

    internal static void Run(RunDefinition def, RunAdmission admission, Action<bool, string> check)
    {
        var engine = new RunEngine(admission, allowIncomplete: true) { GoldenCardsOff = true };
        var deckClass = (IRunCardDeckClass)RunAffixCards.Engine;
        RunArchetypes archetypes = def.Remix.Archetypes;
        check(archetypes?.Offers != null && archetypes.MixExact && archetypes.MixChance == 100 && archetypes.MixPrefer != null, "the variant has the offers' rules and the exact type mix");
        if (archetypes?.Offers == null) return;
        Quests(def, engine, check);
        CalledQuests(def, engine, check);

        Console.WriteLine("offers 8.53, a Shaman's loot picks (400 offers each, 4 a run, the deck as it stands):");
        foreach (string tag in new[] { "murloc", "overload", "spell-damage", "starship" }) // remix 8.64: no Dragons, which the Shaman does not play
        {
            var deck = Deck(def, engine, "SHAMAN", tag);
            RunDeckProfile profile = archetypes.Profile(deck, admission.AffixCards);
            engine.ArchetypeCards("SHAMAN", tag, out int own, out int all);
            check(profile?.Dominant == tag, "the " + tag + " deck builds it (" + profile?.Dominant + ")");
            RunOtherClassStep step = archetypes.Offers.StepFor(all);
            int offers = 0, cards = 0, mine = 0, neutral = 0, foreign = 0, on = 0, with = 0, held = 0;
            for (long seed = 1; seed <= 400; seed++)
            {
                RunState state = Open(engine, "SHAMAN", deck, seed, 1, 4);
                if (state.Offer != null && state.Offer.Kind == RunRewardKind.LootPick)
                {
                    // One offer a run, of a player who refused nothing yet: an archetype passed over brings no card of another class (remix 8.67).
                    var shown = state.Offer.Options.Select(o => o.Cards[0]).ToList();
                    offers++;
                    cards += shown.Count;
                    int other = shown.Count(c => deckClass.FromAnotherClass(c, "SHAMAN")), classCards = shown.Count(c => ClassOf(c) == "SHAMAN");
                    foreign += other;
                    mine += classCards;
                    neutral += shown.Count - other - classCards;
                    if (other > 0) with++;
                    on += shown.Count(c => archetypes.TagsOf(c).Contains(tag));
                    held += shown.Count(deck.Contains);
                    check(shown.Count == 3 && classCards >= 1 && classCards <= 2 && other <= 1 && shown.Distinct().Count() == 3, tag + " seed " + seed + ": three cards, one or two of the class, at most one of another");
                    check(shown.Where(c => deckClass.FromAnotherClass(c, "SHAMAN")).All(c => archetypes.TagsOf(c).Contains(tag)), tag + " seed " + seed + ": another class's card is of the archetype (" + string.Join(", ", shown.Select(c => c + " " + ClassOf(c))) + ")");
                    check(shown.All(c => engine.MayOffer(state, c)), tag + " seed " + seed + ": within the copy cap");
                }
            }
            string P(int n, int of) => (100.0 * n / of).ToString("0.0", System.Globalization.CultureInfo.InvariantCulture) + " %";
            Console.WriteLine("  " + tag + " (" + own + " own, " + all + " with neutral; other classes " + step.Chance + " %, max " + step.Max + "): class " + P(mine, cards)
                + ", neutral " + P(neutral, cards) + ", other class " + P(foreign, cards) + " (" + P(with, offers) + " of " + offers + " offers); of the archetype " + P(on, cards));
            bool any = engine.OtherClassPool("SHAMAN").Any(p => p.Value.Any(id => archetypes.TagsOf(id).Contains(tag)));
            check(any ? Math.Abs(100.0 * with / offers - step.Chance) < 7 : with == 0, tag + ": about " + step.Chance + " % of the offers show another class's card (" + P(with, offers) + ")");
            check(own < archetypes.Offers.OwnClassMin == mine < offers * 1.5, tag + ": " + own + " cards of its own, " + P(mine, cards) + " class cards");
        }

        Echo(def, engine, check);
        Galakrond(def, engine, check);
        Needed(def, engine, check);
        Rerolled(def, engine, check);
        Big(def, engine, check);
        ClassIdentity(def, engine, check);
        ClassFirst(def, engine, check);
        Themes(def, engine, check);
        Bag(def, engine, check);
        Coverage(def, engine, check);
        FirstPick(def, engine, check);
        Audit867(def, engine, check);
        Needs(def, admission, engine, check);

        // Every legendary relic pick of an enhanced boss: three different legendary passives the run does not hold.
        int picks = 0;
        foreach (RunClassStart start in def.Classes)
            for (long seed = 1; seed <= 5; seed++)
            {
                RunState state = engine.Start(start.Class, "HERO_08", seed);
                state.BossesDefeated = 4;
                state.Remix.Map = false;
                state.PendingRewards = new List<RunRewardKind> { RunRewardKind.BossRelic };
                state.Offer = new RunOffer { Kind = RunRewardKind.BossRelic };
                engine.Skip(state);
                var relics = state.Offer.Options.Select(o => o.Cards[0]).ToList();
                picks++;
                check(state.Offer.Kind == RunRewardKind.BossRelic && relics.Distinct().Count() == 3 && relics.All(r => def.Relics.RarityOf(r) == "legendary"
                    && def.PassiveTreasuresFor(start.Class).Contains(r) && !state.Passives.Contains(r)), start.Class + " seed " + seed + ": the enhanced boss pays a legendary relic of three (" + string.Join(",", relics) + ")");
                string pick = relics[1];
                engine.Choose(state, 1);
                check(state.Passives.Contains(pick), "the one picked joins the run's passives");
            }
        Console.WriteLine("  enhanced boss: " + picks + " picks of three legendary relics");
    }
}
