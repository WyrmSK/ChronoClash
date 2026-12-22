using SabberStoneCore.Config;
using SabberStoneCore.Enums;
using SabberStoneCore.Model;
using SabberStoneCore.Model.Entities;
using static Core2026Proof;

// Shared fixture for the remix's Saviors of Uldum and Descent of Dragons proofs.
internal static partial class Remix2019Proof
{
    private static void Check(bool value, string message) => Core2026Proof.Check(value, "remix 2019: " + message);

    private const string Yeti = "CS2_182";      // 4/5
    private const string Raptor = "CS2_172";    // 3/2 Beast
    private const string Boar = "CS2_171";      // 1/1 Charge Beast

    private static Game New(CardClass mine = CardClass.MAGE, int seed = 5, string[] deck = null, string[] foeDeck = null)
    {
        var game = new Game(new GameConfig { RandomSeed = seed, StartPlayer = 1, Shuffle = false, SkipMulligan = true,
            History = true, Logging = false, FormatType = FormatType.FT_WILD, Player1HeroClass = mine,
            Player2HeroClass = CardClass.WARRIOR,
            Player1Deck = Enumerable.Repeat(Yeti, 20).Select(Cards.FromId).ToList(),
            Player2Deck = (foeDeck ?? Enumerable.Repeat(Yeti, 20).ToArray()).Select(Cards.FromId).ToList() });
        game.StartGame();
        foreach (var p in new[] { game.Player1, game.Player2 })
        {
            foreach (var card in p.HandZone.ToArray()) p.SetasideZone.Add(p.HandZone.Remove(card));
            p.BaseMana = 10;
        }
        if (deck != null) Deck(game.Player1, deck);
        return game;
    }

    // Replaces the deck after the opening draw.
    private static void Deck(Controller p, params string[] ids)
    {
        foreach (var card in p.DeckZone.ToArray()) p.SetasideZone.Add(p.DeckZone.Remove(card));
        foreach (var id in ids) Entity.FromCard(p, Cards.FromId(id), null, p.DeckZone);
    }

    // The deck as it is now is the one the player started with (Controller.DeckCards), for "If your deck started with no
    // duplicates" (RemixKit.StartedUnique): New deals a deck of Yetis and Deck replaces it after the opening draw.
    private static void Started(Controller p)
    {
        p.DeckCards.Clear();
        p.DeckCards.AddRange(p.DeckZone.Select(c => c.Card));
    }

    private static Minion Mine(Game game, string id) => Summon(game.Player1, id);
    private static Minion Theirs(Game game, string id) => Summon(game.Player2, id);
    private static Minion Cast(Game game, string id, ICharacter target = null) => (Minion)Play(game, game.Player1, id, target);
    private static int Count(Controller p, string id) => p.BoardZone.Count(m => m.Card.Id == id);
    private static void Pass(Game game) { End(game); End(game); }
    private static void Die(Game game, Minion minion) => Kill(game, minion);
}
