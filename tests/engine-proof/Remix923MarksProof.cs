using System;
using System.Collections.Generic;
using System.Linq;
using SabberStoneCore.Actions;
using SabberStoneCore.Config;
using SabberStoneCore.Enums;
using SabberStoneCore.Model;
using SabberStoneCore.Model.Entities;
using SabberStoneCore.Tasks.PlayerTasks;

// remix 9.23 (the user: "no me deja hacer lighten a cariel"): the smithy's marks go on hero cards and locations. Every one of them, marked,
// costs (1) less and plays as the card without the mark.
internal static class Remix923MarksProof
{
    private static void Ok(bool value, string message) => Core2026Proof.Check(value, "923 marks: " + message);

    private static Controller Fight()
    {
        var game = new Game(new GameConfig {
            StartPlayer = 1, Player1HeroClass = CardClass.PALADIN, Player2HeroClass = CardClass.MAGE,
            Player1Deck = Enumerable.Repeat(Cards.FromId("CS2_182"), 20).ToList(), Player2Deck = Enumerable.Repeat(Cards.FromId("CS2_182"), 20).ToList(),
            Shuffle = false, SkipMulligan = true, History = true, RandomSeed = 11, SkipCoin = true });
        game.StartGame();
        game.Player1.BaseMana = 10;
        Core2026Proof.Summon(game.Player1, "CS2_182");
        Core2026Proof.Summon(game.Player2, "CS2_182");
        return game.Player1;
    }

    // What playing the card did, as far as both players can see; null: it could not be played here.
    private static string Played(Card card, out int cost)
    {
        Controller me = Fight();
        IPlayable held = Generic.DrawCard(me, card);
        cost = held.Cost;
        PlayerTask play = me.Options().FirstOrDefault(t => t is PlayCardTask && t.Source == held);
        if (play == null || !me.Game.Process(play)) return null;
        string Side(Controller c) => c.Hero.Card.Id + ":" + c.Hero.Health + "+" + c.Hero.Armor + " " + c.Hero.HeroPower.Card.Id + " " + c.Hero.Weapon?.Card.Id
            + " hand " + c.HandZone.Count + " deck " + c.DeckZone.Count + " board " + string.Join(",", c.BoardZone.Select(m => m.Card.Id + m.AttackDamage + "/" + m.Health));
        return Side(me) + " | " + Side(me.Opponent) + " | " + me.Choice?.Choices.Count;
    }

    [GroupProof("remix-923-marks")]
    internal static void Marks()
    {
        foreach (CardType type in new[] { CardType.HERO, CardType.LOCATION })
        {
            int played = 0;
            var wrong = new List<string>();
            foreach (Card card in Cards.All.Where(c => c.Collectible && c.Implemented && c.Type == type && c.Cost > 0).OrderBy(c => c.Id, StringComparer.Ordinal))
            {
                Card marked = RunAffixes.Apply(card, new[] { "lightened", "innate" });
                string plain = Played(card, out int full), light = Played(marked, out int less);
                if (less != full - 1) wrong.Add(card.Id + " costs " + less + ", not " + (full - 1));
                if (plain != light) wrong.Add(card.Id + "\n  " + plain + "\n  " + light);
                if (plain != null) played++;
            }
            Console.WriteLine(type + ": " + played + " played");
            Ok(played > 5 && wrong.Count == 0, type + ": the marked card plays as the plain one\n" + string.Join("\n", wrong));
        }
        // Drawn, played and used from a saved fight.
        Controller me = Fight();
        IPlayable cariel = Generic.DrawCard(me, RunAffixes.Apply(Cards.FromId("AV_206"), new[] { "lightened" }));
        Game back = Game.LoadSnapshot(me.Game.SaveSnapshot());
        Ok(cariel.Cost == Cards.FromId("AV_206").Cost - 1 && back.Player1.HandZone.Single(c => c.Card.Id == "AV_206").Cost == cariel.Cost, "a saved fight keeps the discount");
    }
}
