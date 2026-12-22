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

// The remix 9.2 relics (RemixRelics902.cs: Jade Reflection and Ancient Bark), Shared Agony and Overtime as they are now, and the
// fixed bonuses in the hand (MinionsAnywhere), as the fight starts and after a snapshot.
internal static class RemixRelics902Proof
{
    private static void Check(bool value, string message) => Core2026Proof.Check(value, "remix relics 9.2: " + message);

    private static Game Fight(CardClass hero, params string[] loadout)
    {
        var game = new Game(new GameConfig {
            StartPlayer = 1, Player1HeroClass = hero, Player2HeroCard = Cards.FromId("LOOTA_BOSS_42h"), Player2HeroClass = CardClass.SHAMAN,
            Player1Deck = Enumerable.Repeat("CS2_182", 20).Select(Cards.FromId).ToList(),
            Player2Deck = Enumerable.Repeat("CS2_120", 20).Select(Cards.FromId).ToList(), FormatType = FormatType.FT_WILD,
            Shuffle = false, SkipMulligan = true, History = true, RandomSeed = 902, SkipCoin = true, Player1Loadout = loadout });
        game.StartGame();
        foreach (var p in new[] { game.Player1, game.Player2 })
            while (p.HandZone.Count > 0) p.SetasideZone.Add(p.HandZone.Remove(p.HandZone[0]));
        Mana(game.Player1);
        return game;
    }

    private static Game[] Both(CardClass hero, params string[] loadout) =>
        new[] { Fight(hero, loadout), Game.LoadSnapshot(Fight(hero, loadout).SaveSnapshot()) };

    private static void Mana(Controller p) { p.BaseMana = 10; p.UsedMana = 0; }

    private static IPlayable Play(Game game, string id, ICharacter target = null)
    {
        var p = game.CurrentPlayer;
        Mana(p);
        var card = Add(p, id);
        game.DeathProcessingAndAuraUpdate();
        Check(game.Process(PlayCardTask.Any(p, card, target)), id + " is played");
        return card;
    }

    private static Minion Put(Controller side, string id)
    {
        var made = (Minion)Entity.FromCard(side, Cards.FromId(id));
        Generic.SummonBlock(side.Game, made, -1, null);
        side.Game.DeathProcessingAndAuraUpdate();
        return made;
    }

    private static void End(Game game) => Check(game.Process(EndTurnTask.Any(game.CurrentPlayer)), "the turn ends");

    private static int Golems(Controller p) => p.BoardZone.Count(m => m.Card.Name == "Jade Golem");

    [GroupProof("remix-relics-902")]
    internal static void Run()
    {
        foreach (string id in R.RelicIds902)
        {
            var card = Cards.FromId(id);
            Check(card != null && card.Type == CardType.SPELL && card.Implemented && StartOfGameRules.HasEffect(card), id + ": a passive treasure the loadout accepts");
        }
        Jade(); Bark(); Agony(); Overtime(); InHand();
        Console.WriteLine("PASS remix relics 9.2: Jade Reflection, Ancient Bark, Shared Agony, Overtime and the fixed bonuses in the hand");
    }

    private static void Jade()
    {
        foreach (var game in Both(CardClass.DRUID, R.JadeReflection))
        {
            var p = game.Player1;
            Play(game, "CFM_713");   // Jade Blossom
            Check(Golems(p) == 2 && p.BoardZone.Select(m => m.Health).OrderBy(h => h).SequenceEqual(new[] { 1, 2 }), "Jade Reflection: a 1/1 and the next one, a 2/2 ("
                + string.Join(",", p.BoardZone.Select(m => m.Health)) + ")");
            Play(game, "CFM_713");
            Check(Golems(p) == 3, "Jade Reflection: the first Golem of the turn only (" + Golems(p) + ")");
            Play(game, "CS2_182");
            Check(p.BoardZone.Count == 4, "Jade Reflection: another minion brings no Golem");
            End(game); End(game);
            Play(game, "CFM_713");
            Check(Golems(p) == 5, "Jade Reflection: again the next turn (" + Golems(p) + ")");
        }
    }

    private static void Bark()
    {
        foreach (var game in Both(CardClass.DRUID, R.AncientBark))
        {
            var p = game.Player1;
            Play(game, "CS2_182");
            Check(p.Hero.Armor == 0, "Ancient Bark: not a 4-Cost");
            var golem = Add(p, "CS2_186");   // War Golem (7)
            golem.Cost = 1;
            Mana(p);
            Check(game.Process(PlayCardTask.Any(p, golem)), "War Golem is played");
            Check(p.Hero.Armor == R.BarkArmor, "Ancient Bark: 5 Armor for a 7-Cost played for (1), once (" + p.Hero.Armor + ")");
            Put(p, "CS2_186");
            Check(p.Hero.Armor == 2 * R.BarkArmor, "Ancient Bark: and for one summoned (" + p.Hero.Armor + ")");
            Put(game.Player2, "CS2_186");
            Check(p.Hero.Armor == 2 * R.BarkArmor && game.Player2.Hero.Armor == 0, "Ancient Bark: not the boss's");
        }
    }

    private static void Agony()
    {
        foreach (var game in Both(CardClass.WARLOCK, R.SharedAgony))
        {
            var p = game.Player1;
            Play(game, "CS2_008", p.Hero);   // Moonfire: 1
            Check(p.Hero.Damage == 0, "Shared Agony: half of 1, rounded up, is 1");
            p.Hero.Armor = 4;
            Play(game, "CS2_029", p.Hero);   // Fireball: 6, 2 of them past the Armor
            Check(p.Hero.Armor == 0 && p.Hero.Damage == 1, "Shared Agony: the Health lost, not the Armor (" + p.Hero.Damage + ")");
            Check(game.Player2.Hero.Damage == 0, "Shared Agony: nothing to the enemy hero");
            End(game);
            Play(game, "CS2_029", p.Hero);
            Check(p.Hero.Damage == 7, "Shared Agony: not in the boss's turn (" + p.Hero.Damage + ")");
            End(game);
            p.Hero.Damage = p.Hero.BaseHealth - 6;
            Play(game, "CS2_029", p.Hero);
            Check(game.State == State.COMPLETE && p.PlayState == PlayState.LOST, "Shared Agony: a hit that kills kills");
        }
        // The Demon Seed counts the whole hit, not what is left after the heal.
        foreach (var game in Both(CardClass.WARLOCK, R.SharedAgony))
        {
            var p = game.Player1;
            Play(game, "SW_091");
            var quest = p.SecretZone.ModernQuests.First();
            int before = quest[GameTag.QUEST_PROGRESS];
            Play(game, "CS2_029", p.Hero);
            Check(quest[GameTag.QUEST_PROGRESS] == before + 6 && p.Hero.Damage == 3, "Shared Agony: The Demon Seed counts 6 and the hero keeps 3 ("
                + quest[GameTag.QUEST_PROGRESS] + ", " + p.Hero.Damage + ")");
        }
    }

    private static void Overtime()
    {
        foreach (var game in Both(CardClass.PRIEST, "GILA_911", R.HeartOfTheGrove))
        {
            var p = game.Player1;
            for (int i = 0; i < 4; i++) Put(p, "CS2_182");
            Put(p, "EX1_597");   // Imp Master
            End(game);
            Check(p.BoardZone.Count(m => m.Card.Id == "EX1_598") == 2, "Overtime: Imp Master twice");
            // Heart of the Grove, another relic: +1/+1 at the end of the turn, once.
            Check(p.BoardZone.Where(m => m.Card.Id == "CS2_182").All(m => m.AttackDamage == 5 && m.Health == 6), "Overtime: the other relics once ("
                + string.Join(",", p.BoardZone.Select(m => m.AttackDamage)) + ")");
            Put(game.Player2, "EX1_597");
            End(game);
            Check(game.Player2.BoardZone.Count(m => m.Card.Id == "EX1_598") == 1, "Overtime: the boss's once");
        }
    }

    // A fixed bonus shows in the hand and is on the board once: played, summoned, returned and copied.
    private static void InHand()
    {
        foreach (var (relic, id, attack, health, other) in new[] { ("GILA_805", "CS2_182", 0, 2, (string)null), ("LOOTA_828", "CS2_182", 1, 1, null), ("PVPDR_SW_Passive_03", "CS2_182", 2, 2, null),
            ("PVPDR_SW_Passive_04", "CS2_182", 1, 1, "CS2_033"), ("ULDA_208", "CS2_182", 0, 1, null), (R.EvilPromotion, "DAL_613", 1, 1, "CS2_182") })
        foreach (var game in Both(CardClass.PALADIN, relic))
        {
            var p = game.Player1;
            var card = Cards.FromId(id);
            var held = (Minion)Add(p, id);
            var spell = Add(p, "CS2_008");
            var plain = other == null ? null : (Minion)Add(p, other);
            game.DeathProcessingAndAuraUpdate();
            string Where(Minion m) => relic + " (" + m.AttackDamage + "/" + m.Health + ")";
            bool Has(Minion m) => m.AttackDamage == card.ATK + attack && m.Health == card.Health + health;
            Check(Has(held), "in the hand: " + Where(held));
            Check(plain == null || plain.AttackDamage == plain.Card.ATK && plain.Health == plain.Card.Health, "only the minions of the relic: " + relic);
            Mana(p);
            Check(game.Process(PlayCardTask.Any(p, held)), id + " is played");
            Check(Has(held), "once on the board: " + Where(held));
            Check(Has(Put(p, id)), "a summoned one: " + relic);
            var copy = (Minion)Generic.Copy(p, held, held, Zone.PLAY);
            game.DeathProcessingAndAuraUpdate();
            Check(Has(copy), "a copy on the board: " + Where(copy));
            var inHand = (Minion)Generic.Copy(p, held, held, Zone.HAND);
            game.DeathProcessingAndAuraUpdate();
            Check(Has(inHand), "a copy in the hand: " + Where(inHand));
            var again = (Minion)Generic.Copy(p, inHand, inHand, Zone.HAND);
            game.DeathProcessingAndAuraUpdate();
            Check(Has(again), "a copy of the card in the hand: " + Where(again));
            int hand = p.HandZone.Count;
            Generic.ReturnToHandBlock(p, held);
            game.DeathProcessingAndAuraUpdate();
            var back = (Minion)p.HandZone.Last();
            Check(p.HandZone.Count == hand + 1 && back.Card.Id == id && Has(back), "returned to the hand: " + Where(back));
            Mana(p);
            Check(game.Process(PlayCardTask.Any(p, back)) && Has(back), "and played again: " + Where(back));
            var theirs = (Minion)Add(game.Player2, id);
            game.DeathProcessingAndAuraUpdate();
            Check(theirs.AttackDamage == card.ATK && theirs.Health == card.Health, "not the boss's hand: " + relic);
            Check(Game.LoadSnapshot(game.SaveSnapshot()).Player1.HandZone.OfType<Minion>().Where(m => m.Card.Id == id).All(Has), "in the hand after a snapshot: " + relic);
        }
    }
}
