using System;
using System.Collections.Generic;
using System.Linq;
using SabberStoneCore.Actions;
using SabberStoneCore.Config;
using SabberStoneCore.Enums;
using SabberStoneCore.Model;
using SabberStoneCore.Model.Entities;
using SabberStoneCore.Tasks.PlayerTasks;
using EngineCard = SabberStoneCore.Model.Card;
using EngineCards = SabberStoneCore.Model.Cards;

// remix 8.39, "otherClasses" (plugin/Runs/RunEngineOtherClasses.cs; the user: "le da un poco de sazón a las runs"), on the shipped
// Dungeon Run with classMix 2:1, classShare 0.66, the shop and the remix's archetypes: an offer's non-class card is neutral or of
// another class, each with the same chance (a chi-square over many offers of each kind; the shop sells none since 8.56); the class slots
// and the offer's size stay; within another class the card fits the deck's archetype while that class has one (a murloc Shaman
// gets other classes' murlocs); what another class gives works away from its class; off, the offers are drawn as before; an
// off-class card joins the deck and plays in an engine game as the fight builds it. The tavern's bet: its third outcome is a
// rare-or-better card of the class or neutral that fits the deck, never a golden one. Program.Main calls Run.
internal static class RunOtherClassesTests
{
    private static int checks;

    private static void Check(bool condition, string message)
    {
        if (!condition) throw new InvalidOperationException("FAIL: other classes: " + message);
        checks++;
    }

    private static EngineCard Find(string id)
    {
        try { return EngineCards.FromId(id); }
        catch (KeyNotFoundException) { return null; }
    }

    private static readonly string[] Galakronds = { "PRIEST", "ROGUE", "SHAMAN", "WARLOCK", "WARRIOR" };

    private static string ClassOf(string id) => Find(id)?.Class.ToString();

    private const string ShopJson = "{ \"gold\": { \"start\": 5, \"win\": 12, \"perRound\": 2, \"challenge\": 5 }, "
        + "\"stock\": { \"cards\": 6, \"affixes\": 0, \"relics\": 0, \"affixCounts\": [50, 35, 15], \"golden\": 0 } }";

    // The shipped run with the remix's archetypes, classMix 2:1, classShare 0.66 and the shop; otherClasses on or off.
    private static RunDefinition Definition(bool others, bool tavern = false) => RunArchetypeTests.Definition(true, root =>
    {
        root["classMix"] = new MiniJSON.JsonNode { { "class", 2L }, { "neutral", 1L } };
        root["classShare"] = 0.66;
        root["shop"] = MiniJSON.Json.Deserialize(ShopJson);
        if (tavern) root["tavern"] = new MiniJSON.JsonNode();
        if (others) root["otherClasses"] = true;
    });

    // The 99.9 % point of the chi-square with 8 degrees of freedom (9 sides): a fair draw passes it 999 times in 1000.
    private const double ChiSquare8 = 26.12;

    // The side of a non-class card: its class when it is of another class for the hero, else neutral.
    private static string Side(string card, string cls) =>
        ((IRunCardDeckClass)RunAffixCards.Engine).FromAnotherClass(card, cls) ? ClassOf(card) : "NEUTRAL";

    // Whether the counts of the sides are a fair draw among them (the chi-square, every side seen).
    private static double Chi(Dictionary<string, int> counts, IReadOnlyCollection<string> sides)
    {
        double total = sides.Sum(s => counts.TryGetValue(s, out int n) ? n : 0), expected = total / sides.Count;
        return sides.Sum(s => { double o = counts.TryGetValue(s, out int n) ? n : 0; return (o - expected) * (o - expected) / expected; });
    }

    private static string Counts(Dictionary<string, int> counts) => string.Join(", ", counts.OrderBy(p => p.Key, StringComparer.Ordinal).Select(p => p.Key + " " + p.Value));

    internal static int Run(Func<string, bool> playable, Func<string, bool> labelled, Func<string, IEnumerable<string>> classCards)
    {
        checks = 0;
        RunDefinition offDefinition = Definition(false), definition = Definition(true);
        RunEngine Engine(RunDefinition d) => new RunEngine(RunAdmission.Evaluate(d, playable, labelled, classCards, RunAffixCards.Engine), allowIncomplete: true)
            { GoldenCardsOff = true };
        RunEngine off = Engine(offDefinition), on = Engine(definition);
        var deckClass = (IRunCardDeckClass)RunAffixCards.Engine;
        var classes = definition.Classes.Select(c => c.Class).OrderBy(c => c, StringComparer.Ordinal).ToList();

        // ---- The option and what another class gives ----
        Check(definition.Remix.OtherClasses && !offDefinition.Remix.OtherClasses && on.OtherClassesOn && !off.OtherClassesOn,
            "\"otherClasses\": true turns it on; absent, off");
        foreach (string cls in classes)
        {
            var pools = on.OtherClassPool(cls);
            Check(pools.Select(p => p.Key).SequenceEqual(classes.Where(c => c != cls)), cls + " draws from each other class of the run ("
                + string.Join(", ", pools.Select(p => p.Key + " " + p.Value.Count)) + ")");
            foreach (var pool in pools)
            {
                var wrong = pool.Value.Where(id => !(ClassOf(id) == pool.Key && deckClass.FromAnotherClass(id, cls) && playable(id)
                    && on.Admission.PickPool(pool.Key).Contains(id) && Find(id).Type != CardType.HERO && Find(id).Type != CardType.HERO_POWER
                    && (Galakronds.Contains(cls) || !(Find(id).Text ?? "").Contains("Invok") && !(Find(id).Text ?? "").Contains("Galakrond") && !Find(id).Name.Contains("Galakrond")))).ToList();
                Check(pool.Value.Count > 0 && wrong.Count == 0,
                    cls + ": " + pool.Key + "'s cards are its own, from its pools, playable, and work away from it (no hero; no Galakrond or Invoke card for a class with no Galakrond, 8.53): "
                    + string.Join(", ", wrong.Select(id => id + " " + Find(id).Name)));
            }
        }
        // The cards that do not work away from their class are left out (heroes, Galakrond, Invoke), the rest stay.
        string invoke = EngineCards.All.First(c => c.Collectible && c.Type == CardType.SPELL && (c.Text ?? "").Contains("Invoke")).Id;
        Check(!on.WorksAwayFromClass("DRG_600") && !on.WorksAwayFromClass("DRG_610") && !on.WorksAwayFromClass("ICC_481") && !on.WorksAwayFromClass(invoke)
            && on.WorksAwayFromClass("EX1_506") && on.WorksAwayFromClass("CS2_029") && on.WorksAwayFromClass("CS2_106"),
            "a Galakrond, a Death Knight hero and an Invoke card (" + invoke + ") do not work away from their class; a minion, a spell and a weapon do");
        // remix 8.53: the five classes with a Galakrond Invoke it with any class's Invoke card; another's Galakrond is still out.
        foreach (string cls in classes)
        {
            bool has = Galakronds.Contains(cls);
            Check(on.WorksAwayFromClass(invoke, cls) == has && !on.WorksAwayFromClass("DRG_600", cls) && !on.WorksAwayFromClass("DRG_610", cls),
                cls + (has ? " can" : " cannot") + " use another class's Invoke card (" + invoke + "), and never its Galakrond");
            var invokes = on.OtherClassPool(cls).SelectMany(p => p.Value).Where(id => (Find(id).Text ?? "").Contains("Invoke")).ToList();
            Check(has ? invokes.Count > 0 : invokes.Count == 0, cls + ": " + invokes.Count + " Invoke cards of other classes");
        }
        // remix 8.46 (8.39: Aegis of Light in a Warrior offer, its Imbue did nothing): an Imbue card for a class with no Imbue
        // Blessing, a Corpse card away from the Death Knight, a card naming another class's basic Hero Power are left out.
        string imbue = EngineCards.All.First(c => ImbueRules.IsConsumer(c)).Id;
        string corpse = EngineCards.All.First(c => c.Collectible && c.Type == CardType.SPELL && System.Text.RegularExpressions.Regex.IsMatch(c.Text ?? "", @"\bCorpses?\b")).Id;
        Check(!on.WorksForClass(imbue, "WARRIOR") && !on.WorksForClass(imbue, "WARLOCK") && !on.WorksForClass(imbue, "DEMONHUNTER")
            && on.WorksForClass(imbue, "PALADIN") && on.WorksForClass(imbue, "MAGE"),
            "an Imbue card (" + imbue + ") works for a Paladin or a Mage, not for a Warrior, a Warlock or a Demon Hunter");
        Check(!on.WorksForClass(corpse, "MAGE") && on.WorksForClass(corpse, "DEATHKNIGHT") && on.WorksForClass("EX1_506", "WARRIOR"),
            "a Corpse card (" + corpse + ") works only for the Death Knight; a murloc for anyone");
        foreach (string cls in classes)
            foreach (var pool in on.OtherClassPool(cls))
            {
                var broken = pool.Value.Where(id => ImbueRules.IsConsumer(Find(id)) && ImbueRules.Blessing((CardClass)Enum.Parse(typeof(CardClass), cls)) == null).ToList();
                Check(broken.Count == 0, cls + " is offered no Imbue card it cannot Imbue: " + string.Join(", ", broken));
            }

        // ---- Off: the offers are drawn exactly as before ----
        RunDefinition plainMix = RunArchetypeTests.Definition(true, root =>
        {
            root["classMix"] = new MiniJSON.JsonNode { { "class", 2L }, { "neutral", 1L } };
            root["classShare"] = 0.66;
            root["shop"] = MiniJSON.Json.Deserialize(ShopJson);
        });
        RunEngine plain = Engine(plainMix);
        for (long seed = 1; seed <= 30; seed++)
            foreach (RunRewardKind kind in new[] { RunRewardKind.Loot, RunRewardKind.LootPick, RunRewardKind.CardPick })
                Check(string.Join(",", RunArchetypeTests.Offer(off, "SHAMAN", new string[0], kind, seed).Options.SelectMany(o => o.Cards))
                    == string.Join(",", RunArchetypeTests.Offer(plain, "SHAMAN", new string[0], kind, seed).Options.SelectMany(o => o.Cards)),
                    "off, an offer is drawn as before (" + kind + ", seed " + seed + ")");

        // ---- The non-class card: neutral or each other class, the same share ----
        var summary = new List<string>();
        foreach (string cls in new[] { "MAGE", "SHAMAN" })
        {
            var sides = new[] { "NEUTRAL" }.Concat(classes.Where(c => c != cls)).ToList();
            foreach (RunRewardKind kind in new[] { RunRewardKind.CardPick, RunRewardKind.LootPick, RunRewardKind.Loot, RunRewardKind.Draft })
            {
                var counts = new Dictionary<string, int>(StringComparer.Ordinal);
                int offers = kind == RunRewardKind.Loot ? 600 : 2400, classOnly = 0, seen = 0;
                for (long seed = 1; seed <= offers; seed++)
                {
                    RunOffer offer = RunArchetypeTests.Offer(on, cls, new string[0], kind, seed);
                    Check(offer.Options.Count == RunAdmission.OfferSize && offer.Options.All(o => o.Cards.Count == (kind == RunRewardKind.Loot ? 3 : 1)),
                        "the offer's size stays (" + kind + ", seed " + seed + ")");
                    var groups = kind == RunRewardKind.Loot ? offer.Options.Select(o => o.Cards.ToList()).ToList()
                        : new List<List<string>> { offer.Options.Select(o => o.Cards[0]).ToList() };
                    for (int g = 0; g < groups.Count; g++)
                    {
                        var cards = groups[g];
                        seen++;
                        // A bundle whose bucket holds no card but the class's fills its third card from the class, as before (RUN_CLASS_MIX).
                        if (ClassOf(cards[2]) == cls)
                        {
                            classOnly++;
                            RunBucket bucket = definition.Buckets.Single(b => b.Id == offer.Options[g].BucketId);
                            Check(kind == RunRewardKind.Loot && on.Admission.Pool(bucket).All(c => ClassOf(c) == cls),
                                cls + " " + kind + " seed " + seed + ": only a bundle of class cards only has no non-class card (" + string.Join(",", cards) + ")");
                            continue;
                        }
                        // 2 of the class, then the non-class card (the classMix order), never a second card of another class.
                        Check(cards.Take(2).All(c => ClassOf(c) == cls) && ClassOf(cards[2]) != cls && cards.Count(c => deckClass.FromAnotherClass(c, cls)) <= 1,
                            cls + " " + kind + " seed " + seed + ": two class cards, then the non-class one (" + string.Join(",", cards) + ")");
                        string side = Side(cards[2], cls);
                        counts[side] = counts.TryGetValue(side, out int n) ? n + 1 : 1;
                    }
                    if (kind == RunRewardKind.CardPick || kind == RunRewardKind.Draft)
                        Check(offer.Options.Select(o => o.Cards[0]).Distinct().Count() == RunAdmission.OfferSize, "a single pick shows different cards");
                }
                double chi = Chi(counts, sides);
                summary.Add(cls + " " + kind + " chi " + chi.ToString("0.0") + (classOnly > 0 ? " (" + classOnly + " class only)" : "") + " [" + Counts(counts) + "]");
                Check(classOnly * 3 < seen, cls + " " + kind + ": the non-class card is there in most offers (" + classOnly + " of " + seen + " without)");
                Check(counts.Keys.All(sides.Contains) && sides.All(counts.ContainsKey) && chi < ChiSquare8,
                    cls + " " + kind + ": neutral and each other class share the non-class card alike (chi-square " + chi.ToString("0.0") + " < " + ChiSquare8 + "; " + Counts(counts) + ")");
            }
        }

        // The shop's cards (remix 8.56): the class's and neutral ones; other classes' cards are the library's (RunVisits856Tests).
        {
            int classCardsShown = 0, shown = 0;
            for (long seed = 1; seed <= 600; seed++)
            {
                RunState state = on.Start("MAGE", "HERO_08", seed);
                state.PendingRewards.Clear();
                on.OpenVisitForTest(state, RunRewardKind.Shop);
                var cards = state.Remix.Shop.Items.Where(i => i.Tab == RunShopTab.Cards).Select(i => i.Card).ToList();
                Check(cards.Count == 6 && cards.Distinct().Count() == 6, "the shop shows its 6 different cards (seed " + seed + ")");
                Check(cards.All(card => Side(card, "MAGE") == "NEUTRAL"), "the shop sells no card of another class (seed " + seed + ")");
                shown += cards.Count;
                classCardsShown += cards.Count(card => ClassOf(card) == "MAGE");
            }
            double classShare = classCardsShown / (double)shown;
            summary.Add("shop class " + (classShare * 100).ToString("0") + " %");
            Check(classShare > 0.60 && classShare < 0.72, "the shop: about 66 % class cards, the rest neutral (" + (classShare * 100).ToString("0") + " %)");
        }

        // ---- Within another class, a card that fits the deck: a murloc Shaman gets murlocs ----
        bool Murloc(string id) => Find(id)?.Type == CardType.MINION && Find(id).IsRace(Race.MURLOC);
        // No key card in the deck (Brann would lean it to every Battlecry): only the murlocs lean it.
        bool KeyCard(string id) => definition.Remix.Archetypes.Keys.Any(k => k.Key.Matches(definition.Remix.Archetypes, RunAffixCards.Engine, id, new string[0], null));
        var shamanMurlocs = on.Admission.PickPool("SHAMAN").Where(id => Murloc(id) && !KeyCard(id)).ToList();
        var filler = on.Admission.PickPool("SHAMAN").Where(id => Find(id) != null && RunArchetypeTests.TagsOf(Find(id)).Count == 0 && !KeyCard(id)).ToList();
        Check(shamanMurlocs.Count >= 4 && filler.Count >= 6, "the Shaman has murlocs (" + shamanMurlocs.Count + ") and untagged cards (" + filler.Count + ")");
        var murlocDeck = shamanMurlocs.Take(4).Concat(filler.Take(6)).ToList();
        RunState holder = on.Start("SHAMAN", "HERO_08", 1);
        holder.Deck = murlocDeck.ToList();
        RunDeckProfile profile = on.ArchetypeProfile(holder);
        Check(profile != null && profile.Dominant == "murloc" && profile.Held.Count == 0, "four murlocs make Murloc the Shaman deck's archetype, no key card held");
        var withMurlocs = on.OtherClassPool("SHAMAN").Where(p => p.Value.Any(Murloc)).Select(p => p.Key).ToList();
        Check(withMurlocs.Contains("PALADIN"), "the Paladin's pools hold murlocs (classes with murlocs: " + string.Join(", ", withMurlocs) + ")");
        int offClass = 0, murlocs = 0, paladin = 0, paladinMurlocs = 0, steered = 0, murlocOffers = 0, typeMixed = 0;
        for (long seed = 1; seed <= 600; seed++)
            foreach (RunRewardKind kind in new[] { RunRewardKind.CardPick, RunRewardKind.LootPick })
            {
                var shown = RunArchetypeTests.Offer(on, "SHAMAN", murlocDeck, kind, seed).Options.Select(o => o.Cards[0]).ToList();
                murlocOffers++;
                Check(shown.Count == 3 && shown.Take(2).All(c => ClassOf(c) == "SHAMAN") && ClassOf(shown[2]) != "SHAMAN",
                    "seed " + seed + " " + kind + ": the steered offer keeps two Shaman cards and the non-class one (" + string.Join(",", shown) + ")");
                string card = shown[2];
                if (!deckClass.FromAnotherClass(card, "SHAMAN")) continue;
                offClass++;
                string side = ClassOf(card);
                // remix 8.46 (typeMix): a deck with no spell offered none may see a card traded for a spell of its side.
                if (definition.Remix.Archetypes.LackingType(murlocDeck, RunAffixCards.Engine) == "SPELL" && Find(card).Type == CardType.SPELL
                    && shown.Take(2).All(c => Find(c).Type != CardType.SPELL || c == "UNG_942")) { typeMixed++; continue; }
                if (Murloc(card)) murlocs++;
                if (side == "PALADIN") { paladin++; if (Murloc(card)) paladinMurlocs++; }
                // A class with a card that fits the deck gives one that fits, unless it is the option the offer keeps off the deck's
                // archetype (RunEngine.SteerPicks: the others all on it), which steering draws from the same class.
                if (profile.Bonus(card) > 0 || !on.OtherClassPool("SHAMAN").Single(p => p.Key == side).Value.Any(c => profile.Bonus(c) > 0)) continue;
                steered++;
                // remix 9.01: or the Quest those murlocs call for (Unite the Murlocs), shown once in the place of one of them.
                Check(!profile.OnArchetype(card) && shown.Take(2).All(c => profile.OnArchetype(c) || c == "UNG_942"), "seed " + seed + " " + kind + ": " + side
                    + " has cards that fit the murloc deck, and gave " + card + " (" + Find(card).Name + "), the offer's one option off its archetype (" + string.Join(",", shown) + ")");
            }
        summary.Add("murloc Shaman: " + offClass + " other-class cards in " + murlocOffers + " offers, " + murlocs + " murlocs, " + steered
            + " kept off the archetype, " + typeMixed + " spells for a deck of minions (8.46); Paladin " + paladinMurlocs + "/" + paladin + " murlocs");
        Check(offClass * 9 > murlocOffers * 8 * 0.85 && paladin > 60 && paladinMurlocs * 10 >= paladin * 9 && murlocs >= paladinMurlocs,
            "a murloc Shaman that draws Paladin gets a Paladin murloc (classes with murlocs in their pools: " + string.Join(", ", withMurlocs) + "): " + summary.Last());

        // ---- An off-class card joins the deck, survives the save's copy and plays in the fight ----
        // A minion: the game below has an empty board, so a spell may have no target.
        RunState run = null;
        string taken = null;
        for (long seed = 1; seed <= 200 && taken == null; seed++)
        {
            RunState state = on.Start("MAGE", "HERO_08", seed);
            while (state.Offer != null) on.Choose(state, 0);
            on.ResolveFight(state, RunFightResult.Won);
            while (state.Offer != null && taken == null)
            {
                int index = state.Offer.Kind == RunRewardKind.Shop ? -1
                    : state.Offer.Options.FindIndex(o => o.Cards.Any(c => deckClass.FromAnotherClass(c, "MAGE") && Find(c).Type == CardType.MINION));
                if (state.Offer.Kind == RunRewardKind.Shop) { on.Skip(state); continue; }
                if (index < 0) { on.Choose(state, 0); continue; }
                taken = state.Offer.Options[index].Cards.First(c => deckClass.FromAnotherClass(c, "MAGE") && Find(c).Type == CardType.MINION);
                on.Choose(state, index);
                run = state;
            }
        }
        Check(run != null && run.Deck.Contains(taken) && RunCopies.Of(run, taken).Count >= 1, "a card of another class (" + taken + ") joins the run deck from an offer");
        RunState copy = run.Clone();
        Check(copy.Deck.SequenceEqual(run.Deck) && copy.Deck.Contains(taken), "the run's copy (the save's) keeps it");
        while (run.Offer != null) { if (run.Offer.Kind == RunRewardKind.Shop) on.Skip(run); else on.Choose(run, 0); }
        EncounterSpec spec = on.NextEncounter(run).ToSpec(definition);
        Check(spec.PlayerDeck.Contains(taken), "the fight's deck holds the card of another class");
        Play(spec, taken);
        // Every card another class gives a Mage (and a Warrior: a weapon class) plays in its game, a board of minions on both sides:
        // every minion and weapon that costs what the hero has (10), and every spell but the few whose target the board lacks or
        // that split when drawn (Shatter); none throws or stays in the hand once played. The cards that do not play are reported.
        var unplayable = new List<string>();
        foreach (string hero in new[] { "MAGE", "WARRIOR" })
            foreach (var pool in on.OtherClassPool(hero))
                foreach (string id in pool.Value)
                {
                    string why = Plays(hero, id);
                    if (why == null) continue;
                    bool board = why == "not drawn" || why.StartsWith("not offered: cost ") && (Find(id).Type == CardType.SPELL
                        || int.Parse(why.Substring("not offered: cost ".Length).Split(',')[0]) > 10);
                    Check(board, hero + ": " + id + " (" + Find(id).Name + ", " + pool.Key + ") does not play: " + why);
                    unplayable.Add(hero + " " + id + " " + Find(id).Name + " (" + why + ")");
                }
        summary.Add("cards that do not play on the test board: " + unplayable.Count + (unplayable.Count > 0 ? " [" + string.Join(", ", unplayable) + "]" : ""));

        // ---- The tavern's bet: double, nothing or a card for the deck ----
        summary.Add(Tavern(Engine(Definition(true, tavern: true))));

        Console.WriteLine("other classes 8.39: " + string.Join("; ", summary));
        return checks;
    }

    // A Mage game with the fight's deck: the card is drawn and the engine offers to play it, and playing it takes it from the hand.
    private static void Play(EncounterSpec spec, string card)
    {
        var game = new Game(new GameConfig {
            StartPlayer = 1, Player1HeroClass = CardClass.MAGE, Player2HeroClass = CardClass.WARRIOR,
            Player1Deck = spec.PlayerDeck.Select(EngineCards.FromId).ToList(),
            Player2Deck = Enumerable.Repeat("CS2_182", 10).Select(EngineCards.FromId).ToList(),
            Shuffle = false, SkipMulligan = true, History = true, RandomSeed = 7, SkipCoin = true,
        });
        game.StartGame();
        Controller p = game.Player1;
        p.BaseMana = 10; p.UsedMana = 0;
        IPlayable held = Generic.DrawCard(p, EngineCards.FromId(card));
        Check(held != null && p.HandZone.Contains(held), card + " is drawn into a Mage's hand");
        var plays = p.Options().OfType<PlayCardTask>().Where(t => t.Source == held).ToList();
        Check(plays.Count > 0, "the engine offers to play " + card + " (" + held.Card.Name + ", " + held.Card.Class + ") in a Mage's game");
        game.Process(plays[0]);
        Check(!p.HandZone.Contains(held) && game.State != State.INVALID, "a Mage plays " + card + " (" + held.Card.Name + ")");
    }

    // Null when a hero of the class draws the card and plays it (two minions on each side, 10 mana); else why not.
    private static string Plays(string hero, string card)
    {
        try
        {
            var game = new Game(new GameConfig {
                StartPlayer = 1, Player1HeroClass = (CardClass)Enum.Parse(typeof(CardClass), hero), Player2HeroClass = CardClass.WARRIOR,
                Player1Deck = Enumerable.Repeat("CS2_182", 10).Select(EngineCards.FromId).ToList(),
                Player2Deck = Enumerable.Repeat("CS2_182", 10).Select(EngineCards.FromId).ToList(),
                Shuffle = false, SkipMulligan = true, History = false, RandomSeed = 11, SkipCoin = true,
            });
            game.StartGame();
            Controller p = game.Player1;
            foreach (Controller side in new[] { p, game.Player2 })
                for (int i = 0; i < 2; i++) Generic.SummonBlock.Invoke(game, (Minion)Entity.FromCard(side, EngineCards.FromId(i == 0 ? "CS2_182" : "CS2_120")), -1, null);
            Generic.DamageCharFunc(game.Player2.BoardZone[0], p.BoardZone[0], 1, false);
            Generic.DamageCharFunc(p.BoardZone[1], game.Player2.BoardZone[1], 1, false);
            p.BaseMana = 10; p.UsedMana = 0;
            IPlayable held = Generic.DrawCard(p, EngineCards.FromId(card));
            if (held == null || !p.HandZone.Contains(held)) return "not drawn";
            var plays = p.Options().OfType<PlayCardTask>().Where(t => t.Source == held).ToList();
            if (plays.Count == 0) return "not offered: cost " + held.Cost + ", mana " + p.RemainingMana + ", hand " + p.HandZone.Count + ", board " + p.BoardZone.Count;
            game.Process(plays[0]);
            return p.HandZone.Contains(held) ? "stays in hand" : null;
        }
        catch (Exception error) { return error.GetType().Name + ": " + error.Message; }
    }

    private static string Tavern(RunEngine engine)
    {
        int murlocTavern = 0;
        bool Murloc(string id) => Find(id)?.Type == CardType.MINION && Find(id).IsRace(Race.MURLOC);
        var deckClass = (IRunCardDeckClass)RunAffixCards.Engine;
        var murlocDeck = engine.Admission.PickPool("SHAMAN").Where(Murloc).Take(4)
            .Concat(engine.Admission.PickPool("SHAMAN").Where(id => Find(id) != null && RunArchetypeTests.TagsOf(Find(id)).Count == 0).Take(6)).ToList();
        int prizes = 0, doubled = 0, lost = 0;
        var outcomes = new HashSet<string>(StringComparer.Ordinal);
        for (long seed = 1; seed <= 120; seed++)
        {
            RunState state = engine.Start("SHAMAN", "HERO_08", seed);
            state.PendingRewards.Clear();
            state.Offer = null;
            state.Deck = murlocDeck.ToList();
            state.Copies.Clear();
            RunCopies.Sync(state);
            state.Remix.Earn(RunCurrency.Gold, 100);
            RunDeckProfile profile = engine.ArchetypeProfile(state);
            var pool = engine.GamblePrizes(state);
            Check(pool.Count > 0 && pool.All(c => !deckClass.FromAnotherClass(c, "SHAMAN") && Array.IndexOf(new[] { "RARE", "EPIC", "LEGENDARY" }, Find(c).Rarity.ToString()) >= 0
                && !state.Deck.Contains(c) && profile.Bonus(c) > 0), "the bet's cards: rare or better, of the Shaman or neutral, new to the deck, fitting it");
            engine.OpenVisitForTest(state, RunRewardKind.Tavern);
            var bets = engine.ShopEntries(state, RunShopTab.Gamble);
            Check(bets.Count == 2 && bets.All(b => b.Item.Target != RunEventChoices.Golden), "no bet gilds a card any more (seed " + seed + ")");
            foreach (RunShopEntry bet in bets)
            {
                outcomes.Add(bet.Item.Target);
                if (bet.Item.Target == RunEventChoices.Prize)
                    Check(pool.Contains(bet.Item.Affix), "a won card is one of the bet's cards (" + bet.Item.Affix + ")");
            }
            RunShopEntry first = bets[0];
            int gold = engine.Balance(state), size = state.Deck.Count;
            engine.ShopShow(state, RunShopTab.Gamble);
            engine.Buy(state, 0);
            switch (first.Item.Target)
            {
                case RunEventChoices.Double: doubled++; Check(engine.Balance(state) == gold + first.Price && state.Deck.Count == size, "a won bet pays the stake doubled"); break;
                case RunEventChoices.Prize:
                    prizes++;
                    Check(engine.Balance(state) == gold - first.Price && state.Deck.Count == size + 1 && state.Deck.Contains(first.Item.Affix)
                        && RunCopies.Of(state, first.Item.Affix).All(c => !c.Golden) && state.Remix.Golden.Count == 0,
                        "a bet that wins a card puts it in the deck, plain (" + first.Item.Affix + ", " + Find(first.Item.Affix).Name + ")");
                    if (Murloc(first.Item.Affix)) murlocTavern++;
                    break;
                default: lost++; Check(engine.Balance(state) == gold - first.Price && state.Deck.Count == size, "a lost bet keeps the stake"); break;
            }
            // remix 8.43 (the user: every visit action is unlimited while the gold lasts): each bet once, the other one stays.
            Check(engine.ShopEntries(state, RunShopTab.Gamble).Count == 1 && engine.ShopEntries(state, RunShopTab.Gamble)[0].Item != first.Item, "each bet once a visit, the other stays on offer");
        }
        string result = "tavern: " + doubled + " doubled, " + lost + " lost, " + prizes + " cards (" + murlocTavern + " murlocs)";
        Check(outcomes.SetEquals(new[] { RunEventChoices.Double, RunEventChoices.Nothing, RunEventChoices.Prize }) && prizes >= 10 && doubled > 0 && lost > 0,
            "bets pay double, nothing or a card: " + result);
        return result;
    }
}
