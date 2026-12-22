using System;
using System.Linq;
using SabberStoneCore.Actions;
using SabberStoneCore.Config;
using SabberStoneCore.Enums;
using SabberStoneCore.Kettle;
using SabberStoneCore.Model;
using SabberStoneCore.Model.Entities;
using SabberStoneCore.Presentation;
using SabberStoneCore.Tasks.PlayerTasks;

// What the Demon Hunter and Death Knight cards of a run show: the situations the silent-card pass over both classes found.
// The prefab names given to a card here are invented, as in OwnEffects902Proof; the others are the engine's own rows.
internal static class DhDkEffectsProof
{
    private static void Check(bool value, string message) => Core2026Proof.Check(value, "effects of Demon Hunter and Death Knight: " + message);

    private static Game Fight(int corpses = 0)
    {
        var game = new Game(new GameConfig {
            StartPlayer = 1, Player1HeroClass = CardClass.DEATHKNIGHT, Player2HeroClass = CardClass.MAGE,
            Player1Deck = Enumerable.Repeat("CS2_182", 20).Select(Cards.FromId).ToList(),
            Player2Deck = Enumerable.Repeat("CS2_120", 20).Select(Cards.FromId).ToList(), FormatType = FormatType.FT_WILD, FillDecks = false,
            Shuffle = false, SkipMulligan = true, History = true, RandomSeed = 1912, SkipCoin = true, EnableCorpses = true });
        game.StartGame();
        foreach (var p in new[] { game.Player1, game.Player2 })
        {
            while (p.HandZone.Count > 0) p.SetasideZone.Add(p.HandZone.Remove(p.HandZone[0]));
            p.BaseMana = 10; p.UsedMana = 0;
        }
        CorpseRules.Gain(game.Player1, corpses);
        return game;
    }

    private static void Cast(Game game, string id, ICharacter target = null)
    {
        var card = Entity.FromCard(game.CurrentPlayer, Cards.FromId(id), zone: game.CurrentPlayer.HandZone);
        Check(game.Process(PlayCardTask.Any(game.CurrentPlayer, card, target)), id + " is played");
    }

    private static PowerHistorySubSpellStart[] Shown(Game game, string part) => game.PowerHistory.Last.OfType<PowerHistorySubSpellStart>()
        .Where(start => AuthoredSubSpells.Name(start.SpellPrefabGuid).Contains(part)).ToArray();

    private static void Balanced(Game game)
    {
        int open = 0;
        foreach (var row in game.PowerHistory.Last)
        { open += row is PowerHistorySubSpellStart ? 1 : row is PowerHistorySubSpellEnd ? -1 : 0; Check(open >= 0, "a scope ends after it begins"); }
        Check(open == 0, "every scope ends");
    }

    [GroupProof("remix-effects-dh-dk")]
    internal static void Run()
    {
        // Two effects for one spell, the second named after the Corpses it spends: each is for its own case, on the hero.
        try
        {
            AuthoredSubSpells.Client = id => id != "RLK_051" ? null : new[] { new[] { "" }, new string[0], new string[0], new string[0],
                new[] { "Own_GainHealth_Small_Super_SourceHero.prefab:0123", "Own_GainHealth_Medium_ConsumeCorpse_Super_SourceHero.prefab:0124" } };
            foreach (bool spends in new[] { false, true })
            {
                var blood = Fight(spends ? 5 : 0);
                Cast(blood, "RLK_051");
                var own = Shown(blood, "Own_");
                Check(own.Length == 1 && own[0].SpellPrefabGuid.Contains("ConsumeCorpse") == spends && own[0].Targets.SequenceEqual(new[] { blood.Player1.Hero.Id }),
                    "Vampiric Blood " + (spends ? "with" : "without") + " Corpses: " + string.Join(" ", own.Select(start => start.SpellPrefabGuid)));
                Balanced(blood);
            }
        }
        finally { AuthoredSubSpells.Client = null; }

        // The hero's revival, which the client keeps for Husk: on the hero, and only when it happens.
        foreach (int corpses in new[] { 0, 12 })
        {
            var husk = Fight(corpses);
            var me = husk.Player1;
            Cast(husk, "TIME_618");
            me.Hero.Damage = me.Hero.BaseHealth - 1;
            Check(husk.Process(EndTurnTask.Any(me)), "the turn ends");
            husk.Player2.BaseMana = 10; husk.Player2.UsedMana = 0;
            Cast(husk, "CS2_029", me.Hero);
            var revival = Shown(husk, "Husk_Impact_HeroRevive");
            Check(corpses == 0 ? revival.Length == 0 && husk.State == State.COMPLETE
                : revival.Length == 1 && revival[0].Targets.SequenceEqual(new[] { me.Hero.Id }) && me.Hero.Health == corpses && husk.State == State.RUNNING,
                "Husk with " + corpses + " Corpses: " + revival.Length + " shown, " + me.Hero.Health + " Health, " + husk.State);
            Balanced(husk);
        }

        // Cards with nothing of their own in the client: a stand-in of their runes, on what they changed.
        var grave = Fight();
        Cast(grave, "CS2_182"); Cast(grave, "CS2_231");
        Cast(grave, "RLK_707");
        Check(Shown(grave, "Necrotic_DeathKnight_BuffImpact").SelectMany(start => start.Targets).OrderBy(id => id)
            .SequenceEqual(grave.Player1.BoardZone.Select(minion => minion.Id).OrderBy(id => id)), "Grave Strength lands on each minion");
        Balanced(grave);
        Console.WriteLine("remix effects of Demon Hunter and Death Knight: Vampiric Blood, Husk and Grave Strength show what they do");
    }
}
