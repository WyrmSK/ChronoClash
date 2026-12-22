using System;
using System.Collections.Generic;
using System.Linq;
using SabberStoneCore.Actions;
using SabberStoneCore.CardSets.Client.Adventures.DungeonRun;
using SabberStoneCore.Config;
using SabberStoneCore.Enums;
using SabberStoneCore.Model;
using SabberStoneCore.Model.Entities;
using SabberStoneCore.Tasks.PlayerTasks;

// remix 9.13, the chronos (Actions/RunChronoRules.cs, CardSets/.../RemixChronos.cs): off unless the fight asks; far behind two turns
// in a row from the 5th turn on gets one, once per side, and the other side waits; each action and each guardian does what it says;
// a snapshot carries it all.
internal static class RunChronoProof
{
    private static Game Start(Action<GameConfig> setup = null, int deck = 30)
    {
        var config = new GameConfig {
            StartPlayer = 1, Player1HeroClass = CardClass.MAGE, Player2HeroClass = CardClass.WARRIOR,
            Player1Deck = Enumerable.Repeat("CS2_182", deck).Select(Cards.FromId).ToList(),
            Player2Deck = Enumerable.Repeat("CS2_182", deck).Select(Cards.FromId).ToList(),
            Shuffle = false, SkipMulligan = true, SkipCoin = true, History = true, RandomSeed = 7,
        };
        setup?.Invoke(config);
        var game = new Game(config);
        game.StartGame();
        return game;
    }

    private static void Check(bool ok, string what) => Core2026Proof.Check(ok, "chronos: " + what);
    private static void End(Game g) => Check(g.Process(EndTurnTask.Any(g.CurrentPlayer)), "the turn ends");
    private static void Round(Game g) { End(g); End(g); }
    private static Minion Put(Controller c, string id) => (Minion)Entity.FromCard(c, Cards.FromId(id), zone: c.BoardZone);
    private static string[] Board(Controller c) => c.BoardZone.Select(m => m.Card.Id).ToArray();

    // The side casts the action at the start of its next turn (the try-out's way in).
    private static Game Asked(int player, int action, Action<Game> before = null, int deck = 30, Action<GameConfig> setup = null)
    {
        Game g = Start(setup, deck);
        if (player == 1) End(g);
        before?.Invoke(g);
        RunChronoRules.OnScreen = g;
        RunChronoRules.Ask(player, action);
        End(g);
        Check(Board(player == 1 ? g.Player1 : g.Player2).Contains((player == 1 ? RemixChronos.Sanctified : RemixChronos.Corrupted)[action]),
            "the asked action is cast (" + player + ", " + action + ")");
        Check(RunChronoRules.UsedBy(g.Player1) == -1 && RunChronoRules.UsedBy(g.Player2) == -1, "a try-out uses up nothing");
        return g;
    }

    private static void Kill(Game g, params Minion[] minions)
    {
        foreach (Minion m in minions) m.Destroy();
        g.DeathProcessingAndAuraUpdate();
    }

    [GroupProof("run-chronos")]
    internal static void Run()
    {
        Rules();
        Actions();
        Guardians();
        Life();
    }

    private static void Rules()
    {
        // Player 1 keeps six 4/5 (54): the boss, with nothing, is far behind.
        void Stack(Game g) { for (int i = 0; i < 6; i++) Put(g.Player1, "CS2_182"); }

        Game off = Start();
        Stack(off);
        for (int i = 0; i < 7; i++) Round(off);
        Check(RunChronoRules.UsedBy(off.Player2) == -1 && Enumerable.Range(34715, 5).All(t => off.Player1[(GameTag)t] == 0 && off.Player2[(GameTag)t] == 0),
            "off: nothing is cast and no tag is written");

        Game on = Start(c => { c.Player1Chronos = true; c.Player2Chronos = true; });
        Stack(on);
        Check(RunChronoRules.Score(on.Player1) - RunChronoRules.Score(on.Player2) >= RunChronoRules.Gap, "six 4/5 against nothing is far behind");
        RunChronoRules.OnScreen = on;
        RunChronoRules.TakeOmen();
        for (int i = 0; i < 3; i++) Round(on);
        Check(!RunChronoRules.TakeOmen(), "no omen two turns before");
        End(on.Clone());
        // remix 9.16, in game: a copy that keeps its history gave them while the boss thought.
        foreach (Game ahead in new[] { on.Clone(), on.Clone(history: true), Game.LoadSnapshot(on.SaveSnapshot()) }) for (int i = 0; i < 4; i++) Round(ahead);
        Check(!RunChronoRules.TakeOmen(), "a search copy gives no omen");
        Round(on);
        Check(RunChronoRules.TakeOmen() && !RunChronoRules.TakeOmen(), "the turn before gives one omen");
        Check(RunChronoRules.UsedBy(on.Player2) == -1, "not before its 5th turn");
        Game frozen = Game.LoadSnapshot(on.SaveSnapshot());
        Check(HsSim.Canonical.State(frozen) == HsSim.Canonical.State(on), "a snapshot round-trips");
        foreach (Game g in new[] { on, frozen })
        {
            End(g);
            int used = RunChronoRules.UsedBy(g.Player2);
            Check(!RunChronoRules.TakeOmen(), "none with the chrono itself");
            Check(used == RemixChronos.Break || used == RemixChronos.Invasion, "its 5th turn casts one that fits (break or invasion): " + used);
            Check(Board(g.Player2).Contains(RemixChronos.Corrupted[used]), "the boss's guardian is the corrupted one");
        }

        // The player right after it waits three of its turns; then it gets its own.
        Game both = Start(c => { c.Player1Chronos = true; c.Player2Chronos = true; });
        Stack(both);
        for (int i = 0; i < 5; i++) Round(both);
        Check(RunChronoRules.UsedBy(both.Player2) >= 0 && RunChronoRules.UsedBy(both.Player1) == -1, "the boss has used its own");
        Kill(both, both.Player1.BoardZone.ToArray());
        int waited = 0;
        while (RunChronoRules.UsedBy(both.Player1) == -1 && waited < 9)
        {
            while (both.Player2.BoardZone.Count < 7) Put(both.Player2, "CS2_182");
            Round(both);
            waited++;
        }
        Check(waited >= RunChronoRules.RivalWait - 1 && waited <= RunChronoRules.RivalWait + 1, "the rival waits before its own (" + waited + " turns)");
        Check(Board(both.Player1).Contains(RemixChronos.Sanctified[RunChronoRules.UsedBy(both.Player1)]), "the player's guardian is the sanctified one");

        // Even: never.
        Game even = Start(c => { c.Player1Chronos = true; c.Player2Chronos = true; });
        RunChronoRules.OnScreen = even;
        RunChronoRules.TakeOmen(); // the last fight's
        for (int i = 0; i < 8; i++) Round(even);
        Check(!RunChronoRules.TakeOmen(), "an even fight gives no omen");
        Check(RunChronoRules.UsedBy(even.Player1) == -1 && RunChronoRules.UsedBy(even.Player2) == -1, "an even fight sees none");
        Check(Enumerable.Range(34715, 5).All(t => BossRules.IsInternalTag((GameTag)t)), "its tags stay private");
    }

    private static void Actions()
    {
        // The boss's search plays the player's next turn in copies: none of them takes the request from the game on screen.
        Game searched = Start(deck: 30);
        End(searched);
        RunChronoRules.OnScreen = searched;
        RunChronoRules.Ask(1, RemixChronos.Invasion);
        Game copy = searched.Clone();
        End(copy);
        Check(!Board(copy.Player1).Contains(RemixChronos.Sanctified[RemixChronos.Invasion]), "a search copy casts no try-out");
        End(searched);
        Check(Board(searched.Player1).Contains(RemixChronos.Sanctified[RemixChronos.Invasion]), "a search copy does not take the try-out");
        foreach (string id in RemixChronos.Actions) Check(Cards.FromId(id)[GameTag.CLASS] == (int)CardClass.MAGE, "an action has the Mage frame");
        foreach (string id in RemixChronos.Corrupted) Check(Cards.FromId(id)[GameTag.CLASS] == (int)CardClass.WARLOCK, "a corrupted guardian has the Warlock frame");
        foreach (string id in RemixChronos.Sanctified) Check(Cards.FromId(id)[GameTag.CLASS] == (int)CardClass.PRIEST, "a sanctified guardian has the Priest frame");

        // Revive: the three strongest, with Rush; not the weakest.
        Game revive = Asked(2, RemixChronos.Revive, g => Kill(g, Put(g.Player2, "CS2_182"), Put(g.Player2, "CS2_120"), Put(g.Player2, "CS2_182"), Put(g.Player2, "CS2_200")));
        Check(Board(revive.Player2).OrderBy(x => x).SequenceEqual(new[] { "CS2_182", "CS2_182", "CS2_200", RemixChronos.Corrupted[0] }.OrderBy(x => x)), "revive: the 3 strongest and the guardian");
        Check(revive.Player2.BoardZone.Where(m => m.Card.Id != RemixChronos.Corrupted[0]).All(m => m.IsRush && !m.IsExhausted), "revive: they have Rush");

        Game broken = Asked(1, RemixChronos.Break, g => { for (int i = 0; i < 5; i++) Put(g.Player2, "CS2_182"); Put(g.Player1, "CS2_120"); });
        Check(broken.Player2.BoardZone.Count == 0 && Board(broken.Player1).SequenceEqual(new[] { "CS2_120", RemixChronos.Sanctified[1] }), "break: the enemy board is gone, the side's own stays");

        // Refill: 5 of the dearest in hand, (3) less this turn; 5 to the deck.
        Game refill = Asked(1, RemixChronos.Refill, setup: c => c.Player1Deck = new[] { "CS2_182", "CS2_120", "CS2_200", "CS2_182", "CS2_120", "CS2_200", "CS2_182", "CS2_120" }.Select(Cards.FromId).ToList());
        var given = refill.Player1.HandZone.Where(c => c.AppliedEnchantments?.Any(e => e.Card.Id == RemixChronos.Discount) == true).ToList();
        Check(given.Count == 5 && given.All(c => c.Cost == Math.Max(0, c.Card.Cost - 3)), "refill: 5 cards for (3) less");
        Check(given.Any(c => c.Card.Id == "CS2_200"), "refill: the dearest is among them");
        int deck = refill.Player1.DeckZone.Count;
        Check(deck == 8 - 3 - 2 + 5, "refill: 5 to the deck (" + deck + ")");
        End(refill);
        Check(given.All(c => c.Cost == c.Card.Cost), "refill: the discount ends with the turn");

        Game invasion = Asked(2, RemixChronos.Invasion);
        Check(invasion.Player2.BoardZone.Count >= 5 && Board(invasion.Player2).Contains(RemixChronos.Corrupted[3])
            && Board(invasion.Player2).Where(id => id != RemixChronos.Corrupted[3]).Distinct().Count() >= 4, "invasion: 4 different minions and the guardian");
        Game crowded = Asked(2, RemixChronos.Invasion, g => { for (int i = 0; i < 5; i++) Put(g.Player2, "CS2_182"); });
        Check(Board(crowded.Player2).Contains(RemixChronos.Corrupted[3]), "invasion: a crowded side keeps a place for the guardian");

        Game future = Start();
        int before = future.Player2.HandZone.Count;
        RunChronoRules.OnScreen = future;
        RunChronoRules.Ask(2, RemixChronos.Future);
        End(future);
        Check(future.Player2.HandZone.Count == Math.Min(10, before + 1 + 5), "future: the turn's card and 5 more");
        Game dry = Asked(2, RemixChronos.Future, deck: 7);
        Check(dry.Player2.DeckZone.Count == 0 && dry.Player2.Hero.Health == dry.Player2.Hero.BaseHealth, "future: an empty deck never hurts");
    }

    private static void Guardians()
    {
        var bodies = new[] { (5, 4, 6), (8, 6, 6), (5, 4, 5), (7, 6, 7), (7, 5, 7), (7, 4, 8) };
        for (int i = 0; i < RemixChronos.Count; i++)
            foreach (string id in new[] { RemixChronos.Corrupted[i], RemixChronos.Sanctified[i] })
            {
                Card card = Cards.FromId(id);
                Check((card.Cost, card.ATK, card.Health) == bodies[i] && card.Rarity == Rarity.LEGENDARY && !card.Collectible, id + " has its body");
                bool dragon = i == RemixChronos.Break || i == RemixChronos.Invasion || i == RemixChronos.Life;
                Check(card.IsRace(Race.DRAGON) == dragon && RemixChronos.IsDragon(id) == dragon, id + (dragon ? " is a Dragon" : " has no minion type"));
                Check(!new[] { GameTag.BATTLECRY, GameTag.DEATHRATTLE, GameTag.RUSH }.Any(t => card[t] != 0), id + " has no keyword of the card it borrows");
                Check((card[GameTag.TAUNT] != 0) == (i == RemixChronos.Life), id + ": only Alexstrasza has Taunt");
            }

        Game lives = Start();
        Kill(lives, Put(lives.Player1, "CS2_182"));
        Put(lives.Player1, RemixChronos.Sanctified[0]);
        End(lives);
        Check(Board(lives.Player1).SequenceEqual(new[] { RemixChronos.Sanctified[0], "CS2_182" }), "Chromie resurrects a friendly minion");

        Game dear = Asked(1, RemixChronos.Break);
        End(dear);
        Check(dear.Player2.HandZone.All(c => c.Cost == c.Card.Cost + 1), "Nozdormu: the opponent's cards cost (1) more");
        Kill(dear, dear.Player1.BoardZone.ToArray());
        Check(dear.Player2.HandZone.All(c => c.Cost == c.Card.Cost), "Nozdormu: only while it is on the board");

        Game toki = Start();
        Put(toki.Player1, RemixChronos.Sanctified[2]);
        End(toki);
        Check(toki.Player1.HandZone.Last().Card is Card legend && legend.Type == CardType.MINION && legend.Rarity == Rarity.LEGENDARY, "Toki gets a Legendary minion");

        Game dragons = Start();
        Put(dragons.Player1, RemixChronos.Sanctified[3]);
        End(dragons);
        Check(dragons.Player1.BoardZone.Count >= 2 && dragons.Player1.BoardZone[1].Card.IsRace(Race.DRAGON), "Anachronos summons a Dragon");

        Game velen = Start();
        int held = velen.Player1.HandZone.Count;
        Put(velen.Player1, RemixChronos.Sanctified[4]);
        End(velen);
        Check(velen.Player1.HandZone.Count == held + 1, "Velen draws a card");
    }

    // remix 9.16 (the user: dying, and nothing came; not with nothing in hand): a third of the Health or less, losing, with cards to play.
    private static void Life()
    {
        // The player opens its 4th turn with 4 Health; the boss has three 4/5. An empty deck would kill it on the draw.
        Game Dying(Action<Game> change = null, int health = 4, int rounds = 2, bool on = true)
        {
            Game g = Start(c => { c.Player1Chronos = on; c.Player2Chronos = on; });
            for (int i = 0; i < rounds; i++) Round(g);
            End(g);
            for (int i = 0; i < 3; i++) Put(g.Player2, "CS2_182");
            g.Player1.BaseMana = 9;
            g.Player1.Hero.Damage = g.Player1.Hero.BaseHealth - health;
            foreach (var card in g.Player1.DeckZone.ToArray()) g.Player1.SetasideZone.Add(g.Player1.DeckZone.Remove(card));
            g.Player1.Hero.Fatigue = 3;
            change?.Invoke(g);
            End(g);
            return g;
        }
        void Hold(Game g, int cards) { while (g.Player1.HandZone.Count > cards) g.Player1.SetasideZone.Add(g.Player1.HandZone.Remove(g.Player1.HandZone[0])); }
        bool Cast(Game g) => RunChronoRules.UsedBy(g.Player1) == RemixChronos.Life;

        Game saved = Dying();
        Check(Cast(saved) && saved.State != State.COMPLETE && saved.Player1.Hero.Health == 4 + 20 - 4, "life: cast before the draw that would have killed (" + saved.Player1.Hero.Health + ")");
        Check(Board(saved.Player1).SequenceEqual(new[] { RemixChronos.Sanctified[RemixChronos.Life] }), "life: the player's guardian is the sanctified one");
        int health = saved.Player1.Hero.Health;
        End(saved);
        Check(saved.Player1.Hero.Health == health + 5, "Alexstrasza restores 5 at the end of the turn");
        Check(HsSim.Canonical.State(Game.LoadSnapshot(saved.SaveSnapshot())) == HsSim.Canonical.State(saved), "life: a snapshot round-trips");

        Check(!Cast(Dying(on: false)), "life: off, none");
        Check(!Cast(Dying(g => Hold(g, 2))), "life: none with two cards in hand");
        Check(!Cast(Dying(g => g.Player1.BaseMana = 1)), "life: none with nothing it could play");
        Check(!Cast(Dying(health: 11)) && Cast(Dying(health: 10)), "life: a third of the Health, no more");
        Check(!Cast(Dying(g => { for (int i = 0; i < 6; i++) Put(g.Player1, "CS2_182"); })), "life: none when it is not losing");
        Check(!Cast(Dying(rounds: 0)), "life: not in the first turns");

        // The boss's, by the same numbers.
        Game boss = Start(c => { c.Player1Chronos = true; c.Player2Chronos = true; });
        Round(boss); Round(boss);
        for (int i = 0; i < 3; i++) Put(boss.Player1, "CS2_182");
        boss.Player2.BaseMana = 9;
        boss.Player2.Hero.Damage = boss.Player2.Hero.BaseHealth - 5;
        End(boss);
        Check(RunChronoRules.UsedBy(boss.Player2) == RemixChronos.Life && boss.Player2.Hero.Health == 25
            && Board(boss.Player2).SequenceEqual(new[] { RemixChronos.Corrupted[RemixChronos.Life] }), "life: the boss has its own, with the corrupted guardian");
    }
}
