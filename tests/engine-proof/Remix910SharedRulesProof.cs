using System.Collections.Generic;
using System.Linq;
using SabberStoneCore.Actions;
using SabberStoneCore.Enums;
using SabberStoneCore.Model;
using SabberStoneCore.Model.Entities;
using SabberStoneCore.Tasks.SimpleTasks;

// Four reports of 17 to 20/12, each fixed where every card of its kind reads it.
internal static class Remix910SharedRulesProof
{
    private static void Ok(bool value, string message) => Core2026Proof.Check(value, "9.10 shared rules: " + message);

    [GroupProof("remix-910")]
    internal static void Run()
    {
        DeckConditionsGlow();
        CostOneStays();
        TransformedCardsAreNotFromTheDeck();
        AdaptOffersWhatIsMissing();
        System.Console.WriteLine("PASS 9.10 shared rules: deck conditions glow, \"costs (1)\" stays, a transformed card did not start in the deck, Adapt offers no keyword twice");
    }

    private static Game Fixture(params string[] deck)
    {
        var game = ImbueProof.Make(CardClass.WARLOCK);
        var me = game.Player1;
        foreach (var card in me.DeckZone.ToArray()) me.DeckZone.Remove(card);
        foreach (var card in me.HandZone.ToArray()) me.HandZone.Remove(card);
        foreach (string id in deck) Entity.FromCard(me, Cards.FromId(id), zone: me.DeckZone);
        return game;
    }
    private static IPlayable Hold(Game game, string id) => Entity.FromCard(game.Player1, Cards.FromId(id), zone: game.Player1.HandZone);

    private static bool Glows(IPlayable card) => PoweredUp.IsMet(card);

    private static void DeckConditionsGlow()
    {
        // Prince Keleseth (no 2-Cost), Taldaram (no 3), Valanar (no 4): yellow exactly while the deck answers.
        foreach (var (prince, blocker) in new[] { ("ICC_851", "CS2_120"), ("ICC_852", "CS2_124"), ("ICC_853", "CS2_182") })
        {
            var clean = Fixture("CS2_200", "CS2_200");
            Ok(PoweredUp.HasCondition(Cards.FromId(prince)) && Glows(Hold(clean, prince)), prince + " glows with none of its Cost in the deck");
            Ok(!Glows(Hold(Fixture("CS2_200", blocker), prince)), prince + " does not with one there");
        }
    }

    private static void CostOneStays()
    {
        foreach (string id in new[] { "ETC_079e", "DMF_071e" })
            Ok(id != RemixKitCostsOne, "the lasting mark is not a one-turn one");
        var game = Fixture(Enumerable.Repeat("CS2_120", 10).ToArray());
        var me = game.Player1;
        var held = Hold(game, "CS2_200");
        Generic.AddEnchantmentBlock(game, Cards.FromId(RemixKitCostsOne), me.Hero, held);
        Ok(held.Cost == 1, "it costs (1)");
        game.Process(SabberStoneCore.Tasks.PlayerTasks.EndTurnTask.Any(me));
        game.Process(SabberStoneCore.Tasks.PlayerTasks.EndTurnTask.Any(me.Opponent));
        Ok(held.Cost == 1, "and still does on the next turn");
    }
    private const string RemixKitCostsOne = SabberStoneCore.CardSets.Client.Sets.RemixKit.CostsOne;

    private static void TransformedCardsAreNotFromTheDeck()
    {
        var game = ImbueProof.Make(CardClass.WARLOCK);
        var me = game.Player1;
        var own = me.DeckZone.First();
        var other = me.DeckZone.Last();
        Ok(game.HistoryFacts.Query.StartedInDeck(own.Id, me.Id), "a card of the deck started in it");
        // Arch-Villain Rafaam's replacement: a random card in its place.
        new ChangeEntityTask(EntityType.TARGET, CardType.MINION, rarity: Rarity.LEGENDARY).Process(game, me, me.Hero, own);
        Ok(!game.HistoryFacts.Query.StartedInDeck(own.Id, me.Id) && SabberStoneCore.Conditions.SelfCondition.IsNotStartInDeck.Eval(game.IdEntityDic[own.Id]),
            "once it is another card, it did not");
        Ok(game.HistoryFacts.Query.StartedInDeck(other.Id, me.Id) && !SabberStoneCore.Conditions.SelfCondition.IsNotStartInDeck.Eval(other), "the rest still did");
        var copy = game.CloneExact();
        Ok(!copy.HistoryFacts.Query.StartedInDeck(own.Id, copy.Player1.Id), "a copy of the game knows it too");
        new ChangeEntityTask(EntityType.TARGET, CardType.MINION, rarity: Rarity.LEGENDARY).Process(copy, copy.Player1, copy.Player1.Hero, copy.Player1.DeckZone.Last());
        Ok(game.HistoryFacts.Query.StartedInDeck(other.Id, me.Id), "and what happens in the copy stays there");
        // What was recorded before and after the change both stand in a saved fight.
        Generic.Draw(me, own);
        var saved = Game.LoadSnapshot(game.SaveSnapshot());
        Ok(!saved.HistoryFacts.Query.StartedInDeck(own.Id, saved.Player1.Id) && saved.HistoryFacts.Query.StartedInDeck(other.Id, saved.Player1.Id), "a saved fight loads and knows it");
        // A transform into a set card keeps the physical origin (upstream's origin proofs: Story of the Waygate, Smuggled Shovel).
        var kept = game.Player1.DeckZone.First(c => c.Id != own.Id && c.Id != other.Id);
        Generic.ChangeEntityBlock(me, kept, Cards.FromId("EX1_016"), true);
        Ok(game.HistoryFacts.Query.StartedInDeck(kept.Id, me.Id), "a card transformed into a set card still started in the deck");
        // Its own next form is the same card (a Spellstone upgraded in hand).
        Ok(RunAffixes.SameFamily(Cards.FromId("LOOT_103"), Cards.FromId("LOOT_103t1")), "an upgrade is the same family, so it keeps its origin");
    }

    private static void AdaptOffersWhatIsMissing()
    {
        var seen = new HashSet<string>();
        for (int seed = 1; seed <= 60; seed++)
        {
            var game = Fixture();
            game.SetRandomSeed(seed);
            var me = game.Player1;
            var minion = (Minion)Entity.FromCard(me, Cards.FromId("CS2_182"), zone: me.BoardZone);
            minion.HasTaunt = true; minion.HasDivineShield = true; minion.HasWindfury = true; minion.Poisonous = true;
            new AdaptTask(EntityType.SOURCE).Process(game, me, minion, null);
            foreach (int id in me.Choice.Choices) seen.Add(game.IdEntityDic[id].Card.Id);
        }
        Ok(!seen.Overlaps(new[] { "UNG_999t6", "UNG_999t7", "UNG_999t8", "UNG_999t13" }), "no keyword the minion has: " + string.Join(", ", seen));
        Ok(seen.SetEquals(new[] { "UNG_999t2", "UNG_999t3", "UNG_999t4", "UNG_999t5", "UNG_999t10", "UNG_999t14" }), "everything else still comes: " + string.Join(", ", seen));
    }
}
