using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using SabberStoneCore.Actions;
using SabberStoneCore.Config;
using SabberStoneCore.Model;
using EngineCards = SabberStoneCore.Model.Cards;

// A player's report (22/12): the run gave Timethief Rafaam without the other nine Rafaams, so it could never win. A Fabled card the
// player gains brings its companions, once (RunEngine.AddCard); an ordinary card, a duplicate, a copy a fight adds and a curse bring none.
// Program.Main calls Run and adds the checks to its count.
internal static class RunFabledTests
{
    private static int checks;

    private static void Check(bool condition, string message)
    {
        if (!condition) throw new InvalidOperationException("FAIL: fabled: " + message);
        checks++;
    }

    private static string Read(params string[] parts) => File.ReadAllText(Path.Combine(new[] { AppContext.BaseDirectory }.Concat(parts).ToArray()));

    private static readonly Dictionary<string, string> ClassHero = new Dictionary<string, string>(StringComparer.Ordinal) {
        { "WARRIOR", "HERO_01" }, { "SHAMAN", "HERO_02" }, { "ROGUE", "HERO_03" }, { "PALADIN", "HERO_04" }, { "HUNTER", "HERO_05" },
        { "DRUID", "HERO_06" }, { "WARLOCK", "HERO_07" }, { "MAGE", "HERO_08" }, { "PRIEST", "HERO_09" } };

    internal static int Run(Func<string, bool> playable, Func<string, bool> labelled, Func<string, IEnumerable<string>> classCards)
    {
        checks = 0;
        // The shipped Dungeon Run with the stores. Its own pools hold few Fabled cards, a generated run's hold more: every class's are tried.
        string head = "\"version\": 1, \"rerollsPerOffer\": 1, \"tripleMerge\": true, " + Program.LegendaryBlock + " " + Program.ShopBlock + " " + Program.LabBlock + " ";
        RunDefinition definition = RunDefinition.Parse(Read("data", "runs", "loot-v1.json").Replace("\"version\": 1,", head));
        var engine = new RunEngine(RunAdmission.Evaluate(definition, playable, labelled, classCards, RunAffixCards.Engine), allowIncomplete: true) { GoldenCardsOff = true };
        int seen = 0;
        foreach (string cls in definition.Classes.Select(c => c.Class))
            foreach (string fabled in classCards(cls).Where(id => FabledRules.IsFabled(id) && engine.Admission.CanPlay(id)).ToList())
            {
                seen++;
                One(engine, definition, cls, fabled);
            }
        Check(seen == 9, "each of the nine classes has its Fabled card (" + seen + ")");
        Check(FabledRules.Bundle("TIME_005").Count == 9, "Timethief Rafaam brings nine Rafaams");
        Console.WriteLine("fabled: " + seen + " Fabled cards bring their companions, once");
        return checks;
    }

    private static RunState Settled(RunEngine engine, string cls)
    {
        RunState state = engine.Start(cls, ClassHero[cls], 22);
        while (state.Offer != null) { if (state.Offer.Kind == RunRewardKind.Shop) engine.Skip(state); else engine.Choose(state, 0); }
        return state;
    }

    private static void Take(RunEngine engine, RunState state, string card)
    {
        state.Offer = new RunOffer { Kind = RunRewardKind.LootPick, Options = { new RunOption { Cards = { card } } } };
        engine.Choose(state, 0);
        state.Offer = null;
        state.PendingRewards.Clear();
    }

    private static void One(RunEngine engine, RunDefinition definition, string cls, string fabled)
    {
        IReadOnlyList<string> companions = FabledRules.Bundle(fabled);
        int Count(RunState s, string card) => s.Deck.Count(c => c == card);
        bool Whole(RunState s) => new[] { fabled }.Concat(companions).All(c => Count(s, c) == 1 && RunCopies.Of(s, c).Count == 1);

        foreach (string companion in companions)
        {
            Check(engine.Admission.CanPlay(companion), companion + " of " + fabled + " may join a run deck");
            Check(engine.IsLegendary(companion), companion + " is as legendary as " + fabled);
        }

        // An offer: the card and each companion once; the next, ordinary card alone.
        RunState state = Settled(engine, cls);
        int before = state.Deck.Count;
        Take(engine, state, fabled);
        Check(Whole(state) && state.Deck.Count == before + 1 + companions.Count, "choosing " + fabled + " brings its companions exactly once");
        string plain = engine.Admission.PickPool(cls).First(c => engine.Admission.CanPlay(c) && !FabledRules.IsFabled(c) && !state.Deck.Contains(c));
        before = state.Deck.Count;
        Take(engine, state, plain);
        Check(state.Deck.Count == before + 1 && Whole(state), "an ordinary card (" + plain + ") brings none");
        Check(!engine.CanDuplicate(state, companions[0]), "a companion is never duplicated while legendaries are unique");

        // The save: the state's copy and what the client's deck list gets.
        RunState loaded = state.Clone();
        RunCopies.Sync(loaded);
        Check(Whole(loaded) && loaded.Deck.SequenceEqual(state.Deck), "a loaded run keeps them");
        long[] list = RunSaveData.Project(definition, loaded, null, 30, id => EngineCards.FromId(id).AssetId, id => 1, id => 30)[RunSaveData.DeckCardList];
        Check(companions.All(c => list.Count(dbf => dbf == EngineCards.FromId(c).AssetId) == 1), "the client's deck list holds them");

        // The next fight starts with all of them.
        EncounterSpec fight = engine.NextEncounter(loaded).ToSpec(definition);
        var deck = RunAffixCards.Deck(fight.PlayerDeck.Select(EngineCards.FromId).ToList(), fight.PlayerCopyAffixes, fight.PlayerCopyGolden, fight.PlayerGrowth, fight.PlayerGoldenBonus);
        var game = new Game(new GameConfig {
            Player1HeroCard = EngineCards.FromId(ClassHero[cls]), Player1HeroClass = EngineCards.FromId(ClassHero[cls]).Class,
            Player2HeroClass = SabberStoneCore.Enums.CardClass.WARRIOR, Player1Deck = deck, Player2Deck = Enumerable.Repeat(EngineCards.FromId("CS2_120"), 10).ToList(),
            StartPlayer = 1, Shuffle = true, SkipMulligan = true, RandomSeed = 3, History = false, Logging = false });
        game.StartGame();
        // Garona's King Llane starts the game in the enemy's deck.
        var held = new[] { game.Player1, game.Player2 }.SelectMany(p => p.HandZone.Concat(p.DeckZone)).Select(c => c.Card.Id).ToList();
        Check(new[] { fabled }.Concat(companions).All(c => held.Count(h => h == c) == 1), "the fight deals " + fabled + " with its companions");

        // The Fabled card leaves and comes back: its companions stayed, none comes twice.
        RunCopies.Remove(state, fabled);
        Take(engine, state, fabled);
        Check(Whole(state), fabled + " taken again brings no second companion");

        // A won fight that adds the card ("Add it to your Dungeon Deck": a copy of a minion in play) adds it alone.
        RunState fought = Settled(engine, cls);
        engine.ResolveFight(fought, RunFightResult.Won, new[] { fabled });
        Check(Count(fought, fabled) == 1 && !companions.Any(fought.Deck.Contains), "a fight adds " + fabled + " alone");

        // The shop.
        RunState buyer = Settled(engine, cls);
        buyer.Remix.Earn(RunCurrency.Gold, 500);
        engine.OpenVisitForTest(buyer, RunRewardKind.Shop);
        var item = new RunShopItem { Tab = RunShopTab.Cards, Card = fabled, Price = 1 };
        buyer.Remix.Shop.Items.Insert(0, item);
        engine.ShopShow(buyer, RunShopTab.Cards);
        engine.Buy(buyer, engine.ShopPage(buyer).FindIndex(e => e.Item == item));
        Check(Whole(buyer), "buying " + fabled + " brings its companions exactly once");
    }
}
