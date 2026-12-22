using System.Text.Json;
using SabberStoneCore.Actions;
using SabberStoneCore.Config;
using SabberStoneCore.Enums;
using SabberStoneCore.Model;
using SabberStoneCore.Model.Entities;
using SabberStoneCore.Tasks.PlayerTasks;
using static Core2026Proof;

// Five Rogue "Thief" cards and Shade of Naxxramas as the 37.0 client plays them (HearthstoneJSON 254477). The card file keeps
// the 38377 rows (facts/drift, class script) and so the engine's English text; the client shows its own 37.0 text, so only the
// behaviour, stats and races are set after load. Burgle gets 3 cards; Swashburglar (1/2) and Shaku (2/4) add a card from another
// class (any class but the player's, never neutral, as their Core reprints); Undercity Huckster is a 2/3 Undead; Obsidian Shard
// counts non-Rogue class cards added to its owner's hand this game; Shade of Naxxramas is Undead. The opponent's-class cards are
// checked against Dungeon Run bosses set up as NativeMatch.Configure sets them up (the boss hero card and its class): every card
// they give is a class card of the boss's class.
internal static class ThiefCards37Proof
{
    private const int Rounds = 6;

    [GroupProof("thief-cards-37", ProofKind.Cards)]
    internal static void Run()
    {
        Definitions();
        ObsidianShard();
        var classes = BossClasses();
        foreach (var hero in new[] { "LOOTA_BOSS_18h", "LOOTA_BOSS_45h", "LOOTA_BOSS_41h" })
            AgainstBoss(hero);
        Console.WriteLine("PASS thief-cards-37; boss hero classes " + string.Join(" ", classes.OrderBy(p => p.Key.ToString())
            .Select(p => p.Key + "=" + p.Value)));
    }

    private static void Definitions()
    {
        var swash = Cards.FromId("KAR_069");
        Core2026Proof.Check(swash.ATK == 1 && swash.Health == 2 && swash[GameTag.HEALTH] == 2 && swash.IsRace(Race.PIRATE) && swash.Cost == 1,
            "KAR_069: a 1/2 Pirate");
        var huckster = Cards.FromId("OG_330");
        Core2026Proof.Check(huckster.ATK == 2 && huckster.Health == 3 && huckster[GameTag.HEALTH] == 3 && huckster.IsRace(Race.UNDEAD)
            && huckster[GameTag.CARDRACE] == (int)Race.UNDEAD && huckster.Deathrattle, "OG_330: a 2/3 Undead");
        Core2026Proof.Check(Cards.FromId("UNG_061").Cost == 4, "UNG_061 costs 4");
        var shaku = Cards.FromId("CFM_781");
        Core2026Proof.Check(shaku.ATK == 2 && shaku.Health == 4 && shaku[GameTag.HEALTH] == 4 && shaku[GameTag.STEALTH] == 1, "CFM_781: a 2/4 with Stealth");
        var shade = Cards.FromId("FP1_005");
        Core2026Proof.Check(shade.IsRace(Race.UNDEAD) && shade[GameTag.CARDRACE] == (int)Race.UNDEAD && shade.ATK == 2 && shade.Health == 2
            && shade[GameTag.STEALTH] == 1, "FP1_005: Undead");
        foreach (var id in new[] { "AT_033", "KAR_069", "OG_330", "UNG_061", "CFM_781", "FP1_005" })
            Core2026Proof.Check(Cards.FromId(id).Implemented, id + " implemented");
    }

    private static Game NewGame(Card opponentHero, int seed)
    {
        var hero = Cards.FromId("HERO_03");
        var game = new Game(new GameConfig { RandomSeed = seed, StartPlayer = 1, Shuffle = false, SkipMulligan = true,
            Player1HeroCard = hero, Player1HeroClass = hero.Class, Player2HeroCard = opponentHero, Player2HeroClass = opponentHero.Class,
            History = true, Logging = false, FormatType = FormatType.FT_WILD, SkipCoin = true,
            Player1Deck = Enumerable.Repeat(Cards.FromId("CS2_182"), 30).ToList(),
            Player2Deck = Enumerable.Repeat(Cards.FromId("CS2_182"), 30).ToList() });
        game.StartGame();
        foreach (var owner in new[] { game.Player1, game.Player2 })
        {
            foreach (var opening in owner.HandZone.ToArray()) { owner.HandZone.Remove(opening); owner.SetasideZone.Add(opening); }
            owner.BaseMana = 10;
        }
        return game;
    }

    private static bool Neutral(Card card) => card.Class == CardClass.NEUTRAL && card[GameTag.MULTIPLE_CLASSES] == 0 && card.MultiClassGroup == 0;
    private static bool ClassCardOf(Card card, CardClass cardClass) => !Neutral(card) && CardClassRules.IsAllowedInDeck(card, cardClass);
    private static bool FromAnotherClass(Card card, CardClass own) => !CardClassRules.IsAllowedInDeck(card, own);

    private static IPlayable[] NewInHand(Controller p, HashSet<int> before) => p.HandZone.Where(c => !before.Contains(c.Id)).ToArray();

    // Every boss of the run as the match sets it up: the hero card's class, read back from the hero in play.
    private static Dictionary<CardClass, int> BossClasses()
    {
        using var doc = JsonDocument.Parse(File.ReadAllText("data/runs/loot-v1.json"));
        var classes = new Dictionary<CardClass, int>();
        foreach (var hero in doc.RootElement.GetProperty("bosses").EnumerateArray().Select(b => b.GetProperty("hero").GetString()).Distinct())
        {
            var card = Cards.FromId(hero);
            Core2026Proof.Check(card != null && card.Type == CardType.HERO, hero + ": a boss hero card");
            var g = NewGame(card, 1);
            var cls = (CardClass)g.Player2.Hero[GameTag.CLASS];
            Core2026Proof.Check(cls == card.Class && g.Player2.HeroClass == cls && cls != CardClass.NEUTRAL && cls != CardClass.INVALID,
                hero + ": the boss hero's class is a class (" + cls + ")");
            classes[cls] = classes.TryGetValue(cls, out int n) ? n + 1 : 1;
        }
        Core2026Proof.Check(classes.Values.Sum() >= 40, "the run's bosses");
        return classes;
    }

    private static void AgainstBoss(string heroId)
    {
        var bossHero = Cards.FromId(heroId);
        var bossClass = bossHero.Class;
        for (int seed = 1; seed <= Rounds; seed++)
        {
            string at = heroId + " (" + bossClass + ") seed " + seed + ": ";
            var g = NewGame(bossHero, seed); var p = g.Player1;
            Core2026Proof.Check((CardClass)g.Player2.Hero[GameTag.CLASS] == bossClass && p.HeroClass == CardClass.ROGUE, at + "the boss's class in play");

            // Burgle: 3 random cards of the boss's class.
            var before = new HashSet<int>(p.HandZone.Select(c => c.Id));
            Play(g, p, "AT_033");
            var got = NewInHand(p, before);
            Core2026Proof.Check(got.Length == 3 && got.All(c => ClassCardOf(c.Card, bossClass)),
                at + "Burgle gets 3 cards of the boss's class: " + string.Join(",", got.Select(c => c.Card.Id + "/" + c.Card.Class)));

            // Undercity Huckster dies: a random card of the boss's class.
            var huckster = (Minion)Play(g, p, "OG_330");
            Core2026Proof.Check(huckster.AttackDamage == 2 && huckster.Health == 3 && huckster.IsRace(Race.UNDEAD), at + "Undercity Huckster is a 2/3 Undead");
            before = new HashSet<int>(p.HandZone.Select(c => c.Id));
            Kill(g, huckster);
            got = NewInHand(p, before);
            Core2026Proof.Check(got.Length == 1 && ClassCardOf(got[0].Card, bossClass),
                at + "Undercity Huckster's Deathrattle gets a card of the boss's class: " + string.Join(",", got.Select(c => c.Card.Id)));

            // Spore Hallucination: Discover a card of the boss's class.
            before = new HashSet<int>(p.HandZone.Select(c => c.Id));
            Play(g, p, "UNG_856");
            var offers = p.Choice?.Choices.Select(id => g.IdEntityDic[id].Card).ToArray() ?? Array.Empty<Card>();
            Core2026Proof.Check(offers.Length == 3 && offers.All(c => ClassCardOf(c, bossClass)),
                at + "Hallucination offers 3 cards of the boss's class: " + string.Join(",", offers.Select(c => c.Id)));
            Core2026Proof.Check(g.Process(ChooseTask.Pick(p, p.Choice.Choices[0])), at + "Hallucination choice accepted");
            got = NewInHand(p, before);
            Core2026Proof.Check(got.Length == 1 && got[0].Card == offers[0], at + "the chosen card reaches the hand");

            // Swashburglar: a card from another class than the player's (Rogue), whatever the boss is.
            before = new HashSet<int>(p.HandZone.Select(c => c.Id));
            var swash = (Minion)Play(g, p, "KAR_069");
            Core2026Proof.Check(swash.AttackDamage == 1 && swash.Health == 2, at + "Swashburglar is a 1/2");
            got = NewInHand(p, before);
            Core2026Proof.Check(got.Length == 1 && !Neutral(got[0].Card) && FromAnotherClass(got[0].Card, CardClass.ROGUE),
                at + "Swashburglar adds a card from another class: " + string.Join(",", got.Select(c => c.Card.Id + "/" + c.Card.Class)));

            // Shaku attacks: a card from another class than the player's.
            var shaku = Summon(p, "CFM_781");
            Core2026Proof.Check(shaku.AttackDamage == 2 && shaku.Health == 4 && shaku.HasStealth, at + "Shaku is a 2/4 with Stealth");
            before = new HashSet<int>(p.HandZone.Select(c => c.Id));
            Attack(g, shaku, g.Player2.Hero);
            got = NewInHand(p, before);
            Core2026Proof.Check(got.Length == 1 && !Neutral(got[0].Card) && FromAnotherClass(got[0].Card, CardClass.ROGUE),
                at + "Shaku adds a card from another class: " + string.Join(",", got.Select(c => c.Card.Id + "/" + c.Card.Class)));
            foreach (var owner in new[] { g.Player1, g.Player2 })
                foreach (var card in owner.HandZone.ToArray()) { owner.HandZone.Remove(card); owner.SetasideZone.Add(card); }
        }
    }

    // Costs (1) less for each non-Rogue Class card added to your hand this game.
    private static void ObsidianShard()
    {
        var g = NewGame(Cards.FromId("HERO_01"), 37); var p = g.Player1;
        var shard = Add(p, "UNG_061");
        void Cost(int expected, string step) { g.DeathProcessingAndAuraUpdate(); Core2026Proof.Check(shard.Cost == expected, "Obsidian Shard " + step + ": costs " + expected + " (costs " + shard.Cost + ")"); }
        Cost(4, "with no other-class card added");
        Add(p, "CS2_182"); Add(p, "CS2_072"); Add(p, "CFM_902"); // neutral, Rogue, Jade Lotus (a Rogue can hold it)
        Cost(4, "after a neutral, a Rogue and a Jade Lotus card");
        Add(p.Opponent, "CS2_108"); // the opponent's Warrior card
        Cost(4, "after a card added to the opponent's hand");
        var execute = Add(p, "CS2_108"); // Warrior
        Cost(3, "after a Warrior card");
        p.HandZone.Remove(execute); p.GraveyardZone.Add(execute);
        Cost(3, "after the Warrior card left the hand (added this game still counts)");
        Add(p, "CFM_649"); // Kabal Courier: Mage, Priest, Warlock
        Cost(2, "after a Kabal card");
        Play(g, p, "AT_033"); // three Warrior cards
        Cost(0, "after Burgle against a Warrior (three more, never below 0)");
        Core2026Proof.Check(g.Player2.HandZone.Count == 1, "the opponent's hand untouched");

        // The count is of the game, not of the Shard: one that enters the hand later sees the earlier cards too.
        var late = Add(p, "UNG_061"); g.DeathProcessingAndAuraUpdate();
        Core2026Proof.Check(late.Cost == 0, "a second Obsidian Shard counts the cards added before it");
        var g2 = NewGame(Cards.FromId("HERO_01"), 38); var p2 = g2.Player1;
        var played = Add(p2, "CS2_108");
        Core2026Proof.Check(p2.HandZone.Contains(played), "a Warrior card in hand");
        var fresh = Add(p2, "UNG_061"); g2.DeathProcessingAndAuraUpdate();
        Core2026Proof.Check(fresh.Cost == 3, "an Obsidian Shard added after one Warrior card costs 3 (costs " + fresh.Cost + ")");
        PlayEntity(g2, p2, fresh);
        Core2026Proof.Check(p2.Hero.Weapon?.Card.Id == "UNG_061" && p2.UsedMana == 3, "Obsidian Shard is played for its reduced cost");
    }
}
