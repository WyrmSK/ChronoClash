using System;
using System.Collections.Generic;
using System.Linq;
using SabberStoneCore.Config;
using SabberStoneCore.Enums;
using SabberStoneCore.Model;
using SabberStoneCore.Tasks.PlayerTasks;

// remix 8.23, a run boss's tempo rules (GameConfig.Player2ManaLater, Player2RefillHand/Cards, and since 8.37 Player2ManaBehind;
// Actions/RunBossTempoRules.cs):
// off unless asked (no tag is written); mana later arrives one crystal at each own turn from the 3rd and gives the same total as
// the same mana up front; the refill draws an ordinary extra card when the hand is small, never from an empty deck (no extra
// fatigue); both survive a snapshot.
internal static class RunBossTempoProof
{
    private static Game Start(Action<GameConfig> setup, int bossDeck = 10)
    {
        var config = new GameConfig {
            StartPlayer = 1, Player1HeroClass = CardClass.MAGE, Player2HeroClass = CardClass.WARRIOR,
            Player1Deck = Enumerable.Repeat("CS2_182", 10).Select(Cards.FromId).ToList(),
            Player2Deck = Enumerable.Repeat("CS2_120", bossDeck).Select(Cards.FromId).ToList(),
            Shuffle = false, SkipMulligan = true, SkipCoin = true, History = true, RandomSeed = 7,
        };
        setup(config);
        var game = new Game(config);
        game.StartGame();
        return game;
    }

    // The boss's base mana on each of its own turns 1..turns (the player ends its turns, the boss ends its own).
    private static List<int> BossMana(Game game, int turns)
    {
        var mana = new List<int>();
        for (int i = 0; i < turns; i++)
        {
            Core2026Proof.Check(game.Process(EndTurnTask.Any(game.Player1)), "tempo: the player ends its turn");
            mana.Add(game.Player2.BaseMana);
            Core2026Proof.Check(game.Process(EndTurnTask.Any(game.Player2)), "tempo: the boss ends its turn");
        }
        return mana;
    }

    [GroupProof("run-boss-tempo")]
    internal static void Run()
    {
        // Off: the ordinary ramp, and no private tag is written.
        Game plain = Start(c => c.Player2StartingMana = 2);
        Core2026Proof.Check(BossMana(plain, 5).SequenceEqual(new[] { 3, 4, 5, 6, 7 }), "tempo off: 3, 4, 5, 6, 7");
        Core2026Proof.Check(plain.Player2[RunBossTempoTags.ManaLater] == 0 && plain.Player2[RunBossTempoTags.OwnTurns] == 0
            && plain.Player2[RunBossTempoTags.RefillHandPlusOne] == 0, "tempo off: no tag written");

        // Mana later: 2 up front and 2 later = the ramp of 4 up front from the 3rd turn on; the 1st and 2nd turns have none of it.
        Game later = Start(c => { c.Player2StartingMana = 2; c.Player2ManaLater = 2; });
        Core2026Proof.Check(BossMana(later, 6).SequenceEqual(new[] { 3, 4, 6, 8, 9, 10 }), "mana later: 3, 4, then +1 extra on its 3rd and 4th turns");
        Game upFront = Start(c => c.Player2StartingMana = 4);
        Core2026Proof.Check(BossMana(upFront, 6).SequenceEqual(new[] { 5, 6, 7, 8, 9, 10 }), "the same mana up front has the same total by the 5th turn");
        Game capped = Start(c => { c.Player2StartingMana = 8; c.Player2ManaLater = 3; });
        Core2026Proof.Check(BossMana(capped, 4).SequenceEqual(new[] { 9, 10, 10, 10 }), "mana later never goes past 10 crystals");

        // A snapshot carries it: the restored game ramps the same as the one that went on.
        Game saved = Start(c => { c.Player2StartingMana = 2; c.Player2ManaLater = 2; });
        BossMana(saved, 1);
        Game restored = Game.LoadSnapshot(saved.SaveSnapshot());
        Core2026Proof.Check(HsSim.Canonical.State(restored) == HsSim.Canonical.State(saved), "mana later: a snapshot round-trips");
        Core2026Proof.Check(BossMana(restored, 5).SequenceEqual(BossMana(saved, 5)) && restored.Player2.BaseMana == 10,
            "mana later: the restored game ramps as the original (3rd and 4th turns get the extra crystal)");

        // Mana behind (remix 8.37, a round-1 boss): 1 crystal behind the player all fight, from 0 on its first turn; a snapshot
        // carries it, and the tag is private (never sent to the client).
        Game behind = Start(c => c.Player2ManaBehind = 1);
        Core2026Proof.Check(BossMana(behind, 5).SequenceEqual(new[] { 0, 1, 2, 3, 4 }), "mana behind: 0, 1, 2, 3, 4");
        Game twoBehind = Start(c => { c.Player2StartingMana = 2; c.Player2ManaBehind = 2; });
        Core2026Proof.Check(BossMana(twoBehind, 4).SequenceEqual(new[] { 2, 2, 3, 4 }), "mana behind 2 over 2 starting crystals: 2, 2, 3, 4");
        Game early = Start(c => c.Player2ManaBehind = 1);
        Game copy = Game.LoadSnapshot(early.SaveSnapshot());
        Core2026Proof.Check(BossMana(copy, 3).SequenceEqual(new[] { 0, 1, 2 }), "mana behind: the restored game is behind too");
        Core2026Proof.Check(SabberStoneCore.Actions.BossRules.IsInternalTag(RunBossTempoTags.ManaBehind), "mana behind: its tag stays private");

        // Refill: a hand of 6 or fewer after the normal draw draws one more; with the threshold below the hand it does not.
        Game none = Start(c => { });
        Core2026Proof.Check(none.Process(EndTurnTask.Any(none.Player1)) && none.Player2.HandZone.Count == 5 && none.Player2[RunBossTempoTags.RefillHandPlusOne] == 0,
            "refill off: the boss holds 4 opening cards and its normal draw");
        Game refill = Start(c => { c.Player2RefillHand = 6; c.Player2RefillCards = 1; });
        Core2026Proof.Check(refill.Process(EndTurnTask.Any(refill.Player1)) && refill.Player2.HandZone.Count == 6 && refill.Player2.DeckZone.Count == 4,
            "refill: 4 cards, the normal draw (5) and the refill (6)");
        Game below = Start(c => { c.Player2RefillHand = 3; c.Player2RefillCards = 1; });
        Core2026Proof.Check(below.Process(EndTurnTask.Any(below.Player1)) && below.Player2.HandZone.Count == 5, "refill: a hand above the threshold draws only its normal card");
        Game twice = Start(c => { c.Player2RefillHand = 6; c.Player2RefillCards = 2; });
        Core2026Proof.Check(twice.Process(EndTurnTask.Any(twice.Player1)) && twice.Player2.HandZone.Count == 7, "refill: two cards when asked");

        // Never fatigue: a 6-card deck is empty after the first refill; the next normal draw is the only fatigue, the refill adds none.
        Game dry = Start(c => { c.Player2RefillHand = 9; c.Player2RefillCards = 1; }, bossDeck: 6);
        Core2026Proof.Check(dry.Process(EndTurnTask.Any(dry.Player1)) && dry.Player2.DeckZone.Count == 0 && dry.Player2.HandZone.Count == 6, "refill: the deck runs dry on its first turn");
        int health = dry.Player2.Hero.Health;
        Core2026Proof.Check(dry.Process(EndTurnTask.Any(dry.Player2)) && dry.Process(EndTurnTask.Any(dry.Player1)), "refill: the next turn is played");
        Core2026Proof.Check(health - dry.Player2.Hero.Health == 1, "refill: an empty deck costs one fatigue (the normal draw's), never a second from the refill");

        // A snapshot carries it.
        Game fresh = Start(c => { c.Player2RefillHand = 6; c.Player2RefillCards = 1; });
        Game thawed = Game.LoadSnapshot(fresh.SaveSnapshot());
        Core2026Proof.Check(thawed.Process(EndTurnTask.Any(thawed.Player1)) && thawed.Player2.HandZone.Count == 6, "refill: the restored game refills too");
    }
}

// The private tags of RunBossTempoRules (internal to the engine; the proof reads them by number).
internal static class RunBossTempoTags
{
    internal const GameTag ManaLater = (GameTag)34705, OwnTurns = (GameTag)34706, RefillHandPlusOne = (GameTag)34707, ManaBehind = (GameTag)34712;
}
