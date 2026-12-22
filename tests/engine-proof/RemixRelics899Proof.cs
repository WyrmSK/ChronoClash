using System;
using System.Linq;
using SabberStoneCore.Actions;
using SabberStoneCore.Config;
using SabberStoneCore.Enums;
using SabberStoneCore.Model;
using SabberStoneCore.Model.Entities;
using SabberStoneCore.Tasks.PlayerTasks;
using static Core2026Proof;
using R = SabberStoneCore.CardSets.Client.Adventures.DungeonRun.RemixTreasures;

// The remix 8.99 Mage relics (RemixRelics899.cs): Trade Secrets, Coldsnap and Go Big, as the fight starts and after a snapshot.
internal static class RemixRelics899Proof
{
    private static void Check(bool value, string message) => Core2026Proof.Check(value, "remix relics 8.99: " + message);

    private static Game Fight(int seed, params string[] loadout)
    {
        var game = new Game(new GameConfig {
            StartPlayer = 1, Player1HeroClass = CardClass.MAGE, Player2HeroCard = Cards.FromId("LOOTA_BOSS_42h"), Player2HeroClass = CardClass.SHAMAN,
            Player1Deck = Enumerable.Repeat("CS2_182", 20).Select(Cards.FromId).ToList(),
            Player2Deck = Enumerable.Repeat("CS2_120", 20).Select(Cards.FromId).ToList(), FormatType = FormatType.FT_WILD,
            Shuffle = false, SkipMulligan = true, History = true, RandomSeed = seed, SkipCoin = true, Player1Loadout = loadout });
        game.StartGame();
        foreach (var p in new[] { game.Player1, game.Player2 })
            while (p.HandZone.Count > 0) p.SetasideZone.Add(p.HandZone.Remove(p.HandZone[0]));
        Mana(game.Player1);
        return game;
    }

    private static Game[] Both(int seed, params string[] loadout)
    {
        var game = Fight(seed, loadout);
        return new[] { game, Game.LoadSnapshot(Fight(seed, loadout).SaveSnapshot()) };
    }

    private static void Mana(Controller p) { p.BaseMana = 10; p.UsedMana = 0; }

    private static void Cast(Game game, string id, ICharacter target = null)
    {
        var p = game.CurrentPlayer;
        var card = Add(p, id);
        game.DeathProcessingAndAuraUpdate();
        Check(game.Process(target == null ? PlayCardTask.Any(p, card) : PlayCardTask.SpellTarget(p, card, target)), id + " is played");
    }

    private static Minion Enemy(Game game, string id = "CS2_182")
    {
        var minion = (Minion)Entity.FromCard(game.Player2, Cards.FromId(id));
        Generic.SummonBlock(game, minion, -1, null);
        return minion;
    }

    private static void Turn(Game game) { Check(game.Process(EndTurnTask.Any(game.CurrentPlayer)), "the turn ends"); }

    [GroupProof("remix-relics-899")]
    internal static void Run()
    {
        Check(!R.RelicIds899.Intersect(R.RelicIds844.Concat(R.RelicIds857).Concat(R.RelicIds888).Concat(R.RelicIds).Concat(R.Ids)).Any(), "new faces only");
        foreach (string id in R.RelicIds899)
        {
            var card = Cards.FromId(id);
            Check(card != null && card.Type == CardType.SPELL && card.Implemented && StartOfGameRules.HasEffect(card), id + ": a passive treasure the loadout accepts");
        }
        TradeSecrets(); Coldsnap(); GoBig();
        Console.WriteLine("PASS remix relics 8.99: Trade Secrets, Coldsnap and Go Big");
    }

    private static void TradeSecrets()
    {
        var brought = new System.Collections.Generic.HashSet<CardClass>();
        for (int seed = 1; seed <= 12; seed++)
            foreach (var game in Both(seed, R.TradeSecrets))
            {
                var p = game.Player1;
                Cast(game, "EX1_287");
                Check(p.SecretZone.Count == 2, "Trade Secrets: a Secret brings one more, not a chain: " + p.SecretZone.Count);
                Check(p.SecretZone.All(s => s.Card.IsSecret) && p.SecretZone.Select(s => s.Card.Name).Distinct().Count() == 2, "Trade Secrets: another Secret");
                brought.UnionWith(p.SecretZone.Skip(1).Select(s => s.Card.Class));
                Cast(game, "CS2_023");
                Check(p.SecretZone.Count == 2, "Trade Secrets: no other spell brings one");
                Mana(p);
                string third = new[] { "EX1_289", "EX1_294", "EX1_295" }.First(id => !p.SecretZone.HasSameCard(Cards.FromId(id)));
                Cast(game, third);
                Check(p.SecretZone.Count == 4, "Trade Secrets: each Secret played brings one");
                Mana(p);
                string fifth = new[] { "EX1_289", "EX1_294", "EX1_295", "FP1_018", "EX1_594" }.First(id => !p.SecretZone.HasSameCard(Cards.FromId(id)));
                Cast(game, fifth);
                Check(p.SecretZone.Count == 5, "Trade Secrets: nothing more with the zone full");
            }
        Check(brought.Count >= 2, "Trade Secrets: Secrets of any class: " + string.Join(", ", brought));
        // A fight saved with the first faces (8.99) plays the same relics.
        var old = Fight(3, "DALA_Mage_10", "DALA_Mage_02", "DALA_Mage_05");
        Cast(old, "EX1_287");
        Check(old.Player1.SecretZone.Count == 2, "Trade Secrets: its first face still plays");
    }

    private static void Coldsnap()
    {
        foreach (var game in Both(7, R.Coldsnap))
        {
            var p = game.Player1;
            var first = Enemy(game); var second = Enemy(game); var mine = (Minion)Entity.FromCard(p, Cards.FromId("CS2_182"));
            Generic.SummonBlock(game, mine, -1, null);
            Cast(game, "CS2_026");
            Check(first.IsFrozen && second.IsFrozen && first.Health == 3 && second.Health == 3 && mine.Health == 5, "Coldsnap: Frost Nova deals 2 to each enemy minion, none to mine");
            int hero = game.Player2.Hero.Health + game.Player2.Hero.Armor;
            Cast(game, "CS2_024", game.Player2.Hero);
            Check(hero - game.Player2.Hero.Health - game.Player2.Hero.Armor == 5, "Coldsnap: Frostbolt on the hero deals 3 and 2");
            Mana(p);
            var small = Enemy(game, "CS2_120");
            Cast(game, "CS2_024", small);
            Check(small.Zone != game.Player2.BoardZone, "Coldsnap: a minion that the spell kills dies once");
            Cast(game, "CS2_023");
            Check(first.Health == 3, "Coldsnap: nothing without a Freeze");
        }
        // Their Freeze on my side does nothing, and neither does mine without the relic.
        var theirs = Fight(7, R.Coldsnap);
        var own = (Minion)Entity.FromCard(theirs.Player1, Cards.FromId("CS2_182"));
        Generic.SummonBlock(theirs, own, -1, null);
        Turn(theirs); Mana(theirs.Player2);
        Cast(theirs, "CS2_026");
        Check(own.IsFrozen && own.Health == 5, "Coldsnap: my own Frozen minions take nothing");
        var plain = Fight(7);
        var enemy = Enemy(plain);
        Cast(plain, "CS2_026");
        Check(enemy.IsFrozen && enemy.Health == 5, "no relic: Frost Nova deals no damage");
    }

    private static void GoBig()
    {
        foreach (var game in Both(5, R.GoBig))
        {
            var p = game.Player1;
            Cast(game, "CS2_023");
            Check(p.RemainingMana == 7, "Go Big: a 3-Cost spell refreshes nothing");
            Mana(p);
            Cast(game, "CS2_032");
            int cost = Cards.FromId("CS2_032").Cost;
            Check(cost >= 5 && p.RemainingMana == 10 - cost + 3, "Go Big: the first big spell refreshes 3: " + p.RemainingMana);
            Mana(p);
            Cast(game, "CS2_032");
            Check(p.RemainingMana == 10 - cost, "Go Big: the second of the turn does not");
            Turn(game); Turn(game); Mana(p);
            Cast(game, "CS2_032");
            Check(p.RemainingMana == 10 - cost + 3, "Go Big: again on the next turn");
            // The Cost paid counts.
            Turn(game); Turn(game); Mana(p);
            var cheap = Add(p, "CS2_032"); cheap.Cost = 4;
            Check(game.Process(PlayCardTask.Any(p, cheap)) && p.RemainingMana == 6, "Go Big: a reduced spell that cost 4 refreshes nothing: " + p.RemainingMana);
        }
    }
}
