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

// The Demon Hunter and Death Knight relics (RemixRelicsDhDk.cs), as the fight starts and after a snapshot.
internal static class RemixRelicsDhDkProof
{
    private static void Check(bool value, string message) => Core2026Proof.Check(value, "remix relics of Demon Hunter and Death Knight: " + message);

    private static Game Fight(CardClass hero, params string[] loadout)
    {
        var game = new Game(new GameConfig {
            StartPlayer = 1, Player1HeroClass = hero, Player2HeroCard = Cards.FromId("LOOTA_BOSS_42h"), Player2HeroClass = CardClass.SHAMAN,
            Player1Deck = Enumerable.Repeat("CS2_182", 20).Select(Cards.FromId).ToList(),
            Player2Deck = Enumerable.Repeat("CS2_120", 20).Select(Cards.FromId).ToList(), FormatType = FormatType.FT_WILD,
            Shuffle = false, SkipMulligan = true, History = true, RandomSeed = 1912, SkipCoin = true, EnableCorpses = true, Player1Loadout = loadout });
        game.StartGame();
        foreach (var p in new[] { game.Player1, game.Player2 })
            while (p.HandZone.Count > 0) p.SetasideZone.Add(p.HandZone.Remove(p.HandZone[0]));
        Mana(game.Player1);
        return game;
    }

    private static Game[] Both(CardClass hero, params string[] loadout) =>
        new[] { Fight(hero, loadout), Game.LoadSnapshot(Fight(hero, loadout).SaveSnapshot()) };

    private static void Mana(Controller p) { p.BaseMana = 10; p.UsedMana = 0; }

    private static void PlayHeld(Game game, IPlayable card, ICharacter target = null)
    {
        Mana(game.CurrentPlayer);
        game.DeathProcessingAndAuraUpdate();
        Check(game.Process(PlayCardTask.Any(game.CurrentPlayer, card, target)), card.Card.Id + " is played");
    }

    private static IPlayable Play(Game game, string id, ICharacter target = null)
    {
        var card = Add(game.CurrentPlayer, id);
        PlayHeld(game, card, target);
        return card;
    }

    private static Minion Put(Controller side, string id)
    {
        var made = (Minion)Entity.FromCard(side, Cards.FromId(id));
        Generic.SummonBlock(side.Game, made, -1, null);
        side.Game.DeathProcessingAndAuraUpdate();
        return made;
    }

    private static void Kill(params Minion[] minions)
    {
        foreach (var m in minions) m.Destroy();
        minions[0].Game.DeathProcessingAndAuraUpdate();
        minions[0].Game.ProcessTasks();
        minions[0].Game.DeathProcessingAndAuraUpdate();
    }

    private static void End(Game game) => Check(game.Process(EndTurnTask.Any(game.CurrentPlayer)), "the turn ends");

    [GroupProof("remix-relics-dh-dk")]
    internal static void Run()
    {
        foreach (string id in R.RelicIdsDhDk)
        {
            var card = Cards.FromId(id);
            Check(card != null && card.Type == CardType.SPELL && card.Implemented && StartOfGameRules.HasEffect(card), id + ": a passive treasure the loadout accepts");
        }
        Glaives(); Focus(); Gate(); Cage(); Banner(); Graves(); Vigor(); Whispers(); Colossus();
        Console.WriteLine("PASS remix relics of Demon Hunter and Death Knight: all nine, live and after a snapshot");
    }

    private static void Glaives()
    {
        foreach (var game in Both(CardClass.DEMONHUNTER, R.TwinGlaives))
        {
            var p = game.Player1;
            var row = Enumerable.Range(0, 4).Select(_ => Put(game.Player2, "CS2_182")).ToArray();
            Play(game, "CS2_106");   // Fiery War Axe, 3 Attack
            Check(game.Process(HeroAttackTask.Any(p, row[1])), "the hero attacks");
            Check(row.Select(m => m.Damage).SequenceEqual(new[] { 3, 3, 3, 0 }), "Twin Glaives: the target and the two beside it (" + string.Join(",", row.Select(m => m.Damage)) + ")");
            Check(p.Hero.Damage == 4, "Twin Glaives: only the target hits back (" + p.Hero.Damage + ")");
        }
        var plain = Fight(CardClass.DEMONHUNTER);
        var two = new[] { Put(plain.Player2, "CS2_182"), Put(plain.Player2, "CS2_182") };
        Play(plain, "CS2_106");
        plain.Process(HeroAttackTask.Any(plain.Player1, two[0]));
        Check(two[0].Damage == 3 && two[1].Damage == 0, "without the relic only the target is hit");
    }

    private static void Focus()
    {
        foreach (var game in Both(CardClass.DEMONHUNTER, R.ExilesFocus))
        {
            var p = game.Player1;
            var left = Add(p, "BT_480"); var middle = Add(p, "CS2_182"); var right = Add(p, "CS2_182");   // Crimson Sigil Runner, Outcast: draw a card
            PlayHeld(game, left);
            Check(p.HandZone.Count == 3 && p.HandZone[2].Cost == 3 && middle.Cost == 4 && right.Cost == 4,
                "Exile's Focus: played from the left, the right-most card, here the one drawn (" + string.Join(",", p.HandZone.Select(c => c.Cost)) + ")");
            var last = Add(p, "BT_480");
            PlayHeld(game, last);
            Check(middle.Cost == 3 && right.Cost == 4, "Exile's Focus: from the right, the left-most one");
            while (p.HandZone.Count > 1) p.SetasideZone.Add(p.HandZone.Remove(p.HandZone[1]));
            var inside = Add(p, "BT_480"); Add(p, "CS2_182");
            PlayHeld(game, inside);
            Check(p.HandZone[0].Cost == 3 && p.HandZone[1].Cost == 4, "Exile's Focus: nothing from the middle of the hand");
            var other = Add(p, "CS2_182");
            PlayHeld(game, other);
            Check(p.HandZone[0].Cost == 3, "Exile's Focus: nothing for a card without Outcast");
        }
    }

    private static void Gate()
    {
        foreach (var game in Both(CardClass.DEMONHUNTER, R.DemonGate))
        {
            var p = game.Player1;
            var first = Add(p, "CS2_064"); var second = Add(p, "CS2_064"); var small = Add(p, "CS2_065"); var ogre = Add(p, "CS2_200");   // Dread Infernal (6), Voidwalker (1), Boulderfist Ogre (6)
            game.DeathProcessingAndAuraUpdate();
            int full = first.Card.Cost;
            Check(full >= 5 && first.Cost == full - 2 && second.Cost == full - 2 && small.Cost == 1 && ogre.Cost == 6, "Demon Gate: the big Demons only");
            PlayHeld(game, small);
            Check(first.Cost == full - 2, "Demon Gate: a small Demon does not use it");
            PlayHeld(game, first);
            Check(second.Cost == full, "Demon Gate: the first of the turn only");
            End(game); End(game);
            Check(second.Cost == full - 2, "Demon Gate: again the next turn");
        }
    }

    private static void Cage()
    {
        foreach (var game in Both(CardClass.DEMONHUNTER, R.SoulCage))
        {
            var p = game.Player1; var foe = game.Player2.Hero;
            int before = foe.Health + foe.Armor;
            Kill(Put(p, "EX1_096"), Put(p, "EX1_096"));   // Loot Hoarder
            Check(before - foe.Health - foe.Armor == 2 * R.CageDamage, "Soul Cage: 2 damage for each (" + (before - foe.Health - foe.Armor) + ")");
            var shots = game.PowerHistory.Last.OfType<SabberStoneCore.Kettle.PowerHistorySubSpellStart>().Where(start => start.SpellPrefabGuid.Contains("Shadow_Missile")).ToList();
            Check(shots.Count == 2 && shots.All(start => start.Source == p.Hero.Id && start.Targets.SequenceEqual(new[] { foe.Id })), "Soul Cage: a shadow bolt from the portrait for each (" + shots.Count + ")");
            Kill(Put(p, "CS2_182")); Kill(Put(game.Player2, "EX1_096"));
            Check(before - foe.Health - foe.Armor == 2 * R.CageDamage, "Soul Cage: not a minion without a Deathrattle, nor the enemy's");
        }
    }

    private static void Banner()
    {
        foreach (var game in Both(CardClass.DEMONHUNTER, R.IllidariBanner))
        {
            var put = Put(game.Player1, "CS2_182"); var played = (Minion)Play(game, "CS2_182"); var theirs = Put(game.Player2, "CS2_182");
            Check(put.AttackDamage == 5 && put.Health == 6, "Illidari Banner: +1/+1 for one summoned (" + put.AttackDamage + "/" + put.Health + ")");
            Check(played.AttackDamage == 4 && played.Health == 5 && theirs.AttackDamage == 4, "Illidari Banner: not for one played, nor the enemy's");
        }
    }

    private static void Graves()
    {
        foreach (var game in Both(CardClass.DEATHKNIGHT, R.OpenGraves))
        {
            var p = game.Player1;
            int before = CorpseRules.Available(p);
            Kill(Put(p, "CS2_182"), Put(p, "CS2_182"));
            Check(CorpseRules.Available(p) - before == 4, "Open Graves: two for each minion (" + (CorpseRules.Available(p) - before) + ")");
            int theirs = CorpseRules.Available(game.Player2);
            Kill(Put(game.Player2, "CS2_182"));
            Check(CorpseRules.Available(game.Player2) - theirs == 1, "Open Graves: one for the enemy's");
        }
    }

    private static void Vigor()
    {
        foreach (var game in Both(CardClass.DEATHKNIGHT, R.CrimsonVigor))
        {
            var p = game.Player1;
            p.Hero.Damage = 20;
            Play(game, "CS2_089", p.Hero);   // Holy Light
            var one = Put(p, "CS2_182");
            Check(one.AttackDamage == 4, "Crimson Vigor: nothing without a heal");
            Play(game, "CS2_089", p.Hero);
            Check(one.AttackDamage == 6 && one.Health == 7, "Crimson Vigor: +2/+2, and a heal with no minion did not use it (" + one.AttackDamage + "/" + one.Health + ")");
            Play(game, "CS2_089", p.Hero);
            Check(one.AttackDamage == 6, "Crimson Vigor: once a turn");
            End(game); End(game);
            one.Damage = 3;
            p.Hero.Damage = 10;
            Play(game, "CS2_089", one);
            Check(one.AttackDamage == 6, "Crimson Vigor: not for a healed minion");
            Play(game, "CS2_089", p.Hero);
            Check(one.AttackDamage == 8, "Crimson Vigor: again the next turn");
        }
    }

    private static void Whispers()
    {
        foreach (var game in Both(CardClass.DEATHKNIGHT, R.GraveWhispers))
        {
            var p = game.Player1;
            Kill(Put(p, "CS2_182"));
            Check(p.HandZone.Count == 0, "Grave Whispers: not a minion without a Deathrattle");
            Kill(Put(p, "EX1_029"), Put(p, "EX1_029"));   // Leper Gnome
            Check(p.HandZone.Count == 1, "Grave Whispers: one card a turn (" + p.HandZone.Count + ")");
            End(game); End(game);
            int held = p.HandZone.Count;
            Kill(Put(p, "EX1_029"));
            Check(p.HandZone.Count == held + 1, "Grave Whispers: again the next turn");
        }
    }

    private static void Colossus()
    {
        foreach (var game in Both(CardClass.DEATHKNIGHT, R.ScourgeColossus))
        {
            var p = game.Player1;
            Play(game, "CS2_200");
            Check(p.BoardZone.Count == 1, "Scourge Colossus: not for an Ogre");
            Play(game, "TLC_401");   // Bonechill Stegodon, an expensive Undead
            var token = p.BoardZone.FirstOrDefault(m => m.Card.Id == R.ColossusToken);
            Check(p.BoardZone.Count == 3 && token != null && token.AttackDamage == 2 && token.Health == 2 && token.HasTaunt && token.Card.IsRace(Race.UNDEAD),
                "Scourge Colossus: a 2/2 Undead with Taunt (" + string.Join(",", p.BoardZone.Select(m => m.Card.Id)) + ")");
            Put(p, "TLC_401");
            Check(p.BoardZone.Count == 4, "Scourge Colossus: not for one summoned");
        }
    }
}
