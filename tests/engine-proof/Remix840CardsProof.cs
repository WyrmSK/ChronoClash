using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using SabberStoneCore.Actions;
using SabberStoneCore.CardSets.Client.Sets;
using SabberStoneCore.Config;
using SabberStoneCore.Enums;
using SabberStoneCore.Model;
using SabberStoneCore.Model.Entities;
using SabberStoneCore.Tasks.PlayerTasks;
using SabberStoneCore.Tasks.SimpleTasks;
using static Core2026Proof;

// 8.40 card fixes (engine side), from the cards the user reported in play: a Rush or Charge given by a card brings its attack
// readiness (RemixKit.GainRush / GainCharge, SetGameTagTask); "If your deck started with no duplicates" reads the starting
// deck, and those cards glow on the same rule (RemixKit.StartedUnique); Replicating Spores accumulate; "They are Temporary"
// cards are discarded at the end of the turn (TemporaryRules.Make). Mummy Magic and A Prince's Ring are in
// AdventureTreasuresProof.
internal static class Remix840CardsProof
{
    private static void Ok(bool value, string message) => Core2026Proof.Check(value, "840 cards: " + message);

    private const string Yeti = "CS2_182";

    // Ten different minions: a deck that starts with no duplicates.
    private static readonly string[] Singles = {
        "CS2_182", "CS2_172", "CS2_120", "CS2_171", "CS2_119", "CS2_200", "CS2_213", "CS2_179", "CS2_168", "CS2_186" };

    private static Game Fight(string[] deck = null)
    {
        var game = new Game(new GameConfig {
            StartPlayer = 1, Player1HeroClass = CardClass.MAGE, Player2HeroCard = Cards.FromId("LOOTA_BOSS_42h"), Player2HeroClass = CardClass.SHAMAN,
            Player1Deck = (deck ?? Enumerable.Repeat(Yeti, 20).ToArray()).Select(Cards.FromId).ToList(),
            Player2Deck = Enumerable.Repeat(Cards.FromId("CS2_120"), 20).ToList(),
            Shuffle = false, SkipMulligan = true, History = true, RandomSeed = 11, SkipCoin = true });
        game.StartGame();
        return game;
    }

    private static bool CanAttack(Controller me, Minion attacker, ICharacter target) => me.Options().Any(t =>
        t.PlayerTaskType == PlayerTaskType.MINION_ATTACK && t.Source?.Id == attacker.Id && t.Target?.Id == target.Id);

    // The engine's card scripts, for the "no copy of the rule" checks.
    private static string[] Scripts() => Directory.EnumerateFiles("engine/SabberStoneCore/src/CardSets/Client", "*.cs", SearchOption.AllDirectories)
        .Where(f => !f.Replace('\\', '/').EndsWith("REMIX_KIT/RemixKit.cs")).ToArray();

    [GroupProof("remix-840-given-rush")]
    internal static void GivenRush()
    {
        // Bonechewer Raider: "If there's a damaged minion, gain +1/+1 and Rush". It attacks a minion the turn it is played,
        // not the hero (remix 8.40: it got RUSH and stayed exhausted).
        var game = Fight(); var me = game.Player1;
        var croc = Summon(game.Player2, "CS2_120");
        croc.Damage = 1;
        var raider = (Minion)Play(game, me, "BT_140");
        Ok(raider.IsRush && raider.AttackDamage == 4, "Bonechewer Raider gains Rush");
        Ok(CanAttack(me, raider, croc) && !CanAttack(me, raider, game.Player2.Hero), "Bonechewer Raider attacks a minion the turn it is played");

        // A Rush or Charge set by tag (the Mutation relic, SetGameTagTask) brings the same readiness.
        game = Fight(); me = game.Player1;
        croc = Summon(game.Player2, "CS2_120");
        var yeti = (Minion)Play(game, me, Yeti);
        Ok(!CanAttack(me, yeti, croc), "a Yeti played this turn cannot attack");
        new SetGameTagTask(GameTag.RUSH, 1, EntityType.TARGET).Process(game, me, me.Hero, yeti);
        Ok(CanAttack(me, yeti, croc) && !CanAttack(me, yeti, game.Player2.Hero), "a Rush set by tag attacks a minion now");
        var boulder = (Minion)Play(game, me, "CS2_200");
        new SetGameTagTask(GameTag.CHARGE, 1, EntityType.TARGET).Process(game, me, me.Hero, boulder);
        Ok(CanAttack(me, boulder, game.Player2.Hero), "a Charge set by tag attacks the hero now");

        // A keyword given by tag in a card (Magnetize, random bonus keywords) goes through the same helper.
        var golem = (Minion)Play(game, me, "CS2_186");
        RemixKit.GainKeyword(golem, GameTag.RUSH);
        Ok(CanAttack(me, golem, croc), "GainKeyword's Rush attacks a minion now");

        // One helper: no card script sets IsRush or HasCharge itself.
        var bare = new Regex(@"\.(IsRush|HasCharge) = true");
        var copies = Scripts().Where(f => bare.IsMatch(File.ReadAllText(f))).Select(Path.GetFileName).ToArray();
        Ok(copies.Length == 0, "card scripts give Rush and Charge through RemixKit.GainRush/GainCharge: " + string.Join(", ", copies));
    }

    // Every "If your deck started with no duplicates" card.
    private static readonly string[] StartedCards = { "WW_392", "WW_815", "DEEP_037", "DEEP_020", "WW_010", "WW_824", "WW_0700", "WW_337" };

    [GroupProof("remix-840-started-unique")]
    internal static void StartedUnique()
    {
        var dark = StartedCards.Where(id => !PoweredUp.HasCondition(Cards.FromId(id))).ToArray();
        Ok(dark.Length == 0, "every started-with-no-duplicates card has a hand glow; missing: " + string.Join(", ", dark));

        // A deck that started with no duplicates still counts after a duplicate is shuffled in (Reliquary of Souls' Primes in
        // the user's run): Elise, Badlands Savior summons from the deck, and the cards glow.
        var game = Fight(Singles); var me = game.Player1;
        Generic.ShuffleIntoDeck(me, me.Hero, Entity.FromCard(me, Cards.FromId(me.DeckZone[0].Card.Id)));
        Ok(me.DeckZone.GroupBy(c => c.Card.Id).Any(g => g.Count() > 1), "the deck has a duplicate now");
        Ok(RemixKit.StartedUnique(me), "the deck started with no duplicates");
        foreach (string id in StartedCards)
            Ok(Glows(me, id), id + " glows: the deck started with no duplicates");
        int board = me.BoardZone.Count;
        Play(game, me, "WW_392");
        Ok(me.BoardZone.Count > board + 1, "Elise, Badlands Savior summons from the deck");

        // A deck that started with duplicates does not count, even once the duplicates are gone.
        game = Fight(); me = game.Player1;
        foreach (var card in me.DeckZone.Skip(1).ToArray()) me.SetasideZone.Add(me.DeckZone.Remove(card));
        Ok(!RemixKit.StartedUnique(me) && SelfConditionNow(me), "the deck has no duplicates now but started with them");
        foreach (string id in StartedCards)
            Ok(!Glows(me, id), id + " does not glow: the deck started with duplicates");
        board = me.BoardZone.Count;
        Play(game, me, "WW_392");
        Ok(me.BoardZone.Count == board + 1, "Elise, Badlands Savior does nothing");
    }

    // Whether the card glows in hand; it leaves the hand again, so the hand never fills.
    private static bool Glows(Controller me, string id)
    {
        var card = Add(me, id);
        bool met = PoweredUp.IsMet(card);
        me.SetasideZone.Add(me.HandZone.Remove(card));
        return met;
    }

    private static bool SelfConditionNow(Controller me) => me.DeckZone.GroupBy(c => c.Card.Id).All(g => g.Count() == 1);

    [GroupProof("remix-840-replicating-spore")]
    internal static void ReplicatingSpore()
    {
        // "Summon a random 5-Cost minion. Your future Replicating Spores summon it as well": the first summons A, the second B
        // and A, the third C, A and B, after a snapshot too (remix 8.40: each summoned only its own).
        var game = Fight(); var me = game.Player1;
        void Spore(Game g)
        {
            var spore = Entity.FromCard(g.Player1, Cards.FromId("GDB_234t"), null, g.Player1.HandZone);
            PlayEntity(g, g.Player1, spore);
        }
        Spore(game);
        Ok(me.BoardZone.Count == 1 && me.BoardZone[0].Card.Cost == 5, "the first Spore summons a 5-Cost minion");
        var a = me.BoardZone[0].Card;
        Spore(game);
        Ok(me.BoardZone.Count == 3 && me.BoardZone[2].Card == a, "the second Spore summons a new one and the first one's");
        var b = me.BoardZone[1].Card;
        game = Game.LoadSnapshot(game.SaveSnapshot()); me = game.Player1;
        Spore(game);
        Ok(me.BoardZone.Count == 6 && me.BoardZone[3].Card.Cost == 5 && me.BoardZone[4].Card == a && me.BoardZone[5].Card == b,
            "the third Spore summons a new one, then the first's and the second's, after a snapshot");
        // Each Spore keeps the minion it rolled.
        Ok(game.IdEntityDic.Values.Count(e => e != null && e.Card.Id == "GDB_234t" && e[GameTag.TAG_SCRIPT_DATA_NUM_1] != 0) == 3,
            "three Spores recorded");
    }

    [GroupProof("remix-840-temporary")]
    internal static void Temporary()
    {
        // Standardized Pack: 5 random Taunt minions, Temporary: discarded at the end of the turn (remix 8.40: they stayed).
        var game = Fight(); var me = game.Player1;
        var before = me.HandZone.Select(c => c.Id).ToHashSet();
        Play(game, me, "MIS_705");
        var made = me.HandZone.Where(c => !before.Contains(c.Id)).ToArray();
        Ok(made.Length == 5 && made.All(c => c.Card[GameTag.TAUNT] == 1 && TemporaryRules.IsTemporary(c)), "Standardized Pack: 5 Temporary Taunt minions");
        End(game);
        Ok(made.All(c => c.Zone != me.HandZone), "Standardized Pack: the Temporary cards are discarded at the end of the turn");
        Ok(me.HandZone.Count(c => before.Contains(c.Id)) == before.Count, "the other cards stay");

        // One rule: no card script marks a card Temporary by its tag alone.
        var bare = new Regex(@"\[TemporaryRules\.Temporary\] = 1");
        var copies = Scripts().Where(f => bare.IsMatch(File.ReadAllText(f))).Select(Path.GetFileName).ToArray();
        Ok(copies.Length == 0, "card scripts make Temporary cards through TemporaryRules.Make: " + string.Join(", ", copies));
    }
}
