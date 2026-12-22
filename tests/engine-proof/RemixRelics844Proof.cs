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
using static Core2026Proof;
using R = SabberStoneCore.CardSets.Client.Adventures.DungeonRun.RemixTreasures;

// The remix 8.44 relics and Mirror Legion (RemixRelics844.cs; remix/treasures/remix-treasures.md), run with the 8.4 relics
// (group remix-relics): each loads, acts once in its situation (as the fight starts and after a snapshot), and does nothing
// on the other side. Player 1 holds the relic; player 2 is a boss.
internal static class RemixRelics844Proof
{
    private static void Check(bool value, string message) => Core2026Proof.Check(value, "remix relics 8.44: " + message);

    private static Game Fight(CardClass hero, string[] loadout, string[] bossLoadout = null)
    {
        var config = new GameConfig {
            StartPlayer = 1, Player1HeroClass = hero, Player2HeroCard = Cards.FromId("LOOTA_BOSS_42h"), Player2HeroClass = CardClass.SHAMAN,
            Player1Deck = Enumerable.Repeat("CS2_182", 20).Select(Cards.FromId).ToList(),
            Player2Deck = Enumerable.Repeat("CS2_120", 20).Select(Cards.FromId).ToList(),
            Shuffle = false, SkipMulligan = true, History = true, RandomSeed = 13, SkipCoin = true,
            Player1Loadout = loadout, Player2Loadout = bossLoadout,
        };
        var game = new Game(config);
        game.StartGame();
        return game;
    }

    private static Game Reload(Game game) => Game.LoadSnapshot(game.SaveSnapshot());

    // The fight as started, and the same fight after a snapshot round trip.
    private static IEnumerable<Game> Both(string relic, CardClass hero = CardClass.MAGE)
    {
        yield return Fight(hero, new[] { relic });
        yield return Reload(Fight(hero, new[] { relic }));
    }

    private static int Count(Controller p, string id) => p.HandZone.Count(c => c.Card.Id == id);

    internal static void Run()
    {
        var all = R.RelicIds844;
        Check(all.Count == 30 && all.Distinct().Count() == 30, "thirty relics");
        Check(!all.Intersect(R.RelicIds).Any() && !all.Intersect(R.Ids).Any() && !all.Intersect(R.ActiveIds844).Any(), "new faces only");
        foreach (string id in all)
        {
            var card = Cards.FromId(id);
            Check(card != null && card.Implemented && card.Power != null && StartOfGameRules.HasEffect(card), id + ": a passive treasure the loadout accepts");
        }
        var mirror = Cards.FromId(R.MirrorLegion);
        Check(mirror.Type == CardType.SPELL && mirror.Implemented && mirror.Power?.PowerTask != null && mirror.Cost == 4, "Mirror Legion: a 4-Cost spell");

        EvilPromotion(); TwinPaths(); PartyPortal(); BlessingOfElune(); MotherOfSand(); FinishingBlow(); ConfiscatedGoods();
        TogetherForever(); FromTheSwamp(); UncontrollableEnergy(); MadeOfCoins(); Plaguebringer(); ScarredVeterans();
        OverflowingChalice(); QuickHands(); DesperateHour(); ExplorersSatchel(); MirrorLegion(); SharpshootersScope();
        HiddenSnares(); ScentOfBlood(); SearingGrace(); StolenThoughts(); UmbralPact(); ShieldmastersRebuke(); GatekeepersPlate();
        PracticedMoves(); LuckyPouch(); ScavengedGrimoire(); SharedAgony(); HeartOfTheGrove(); FirekeepersIdol(); BossHolder();
        RandomGames();
        Console.WriteLine("PASS remix relics 8.44: " + all.Count + " relics, Mirror Legion and Firekeeper's Idol");
    }

    private static void EvilPromotion()
    {
        foreach (var game in Both(R.EvilPromotion))
        {
            var lackey = Summon(game.Player1, "DAL_613");
            var yeti = Summon(game.Player1, "CS2_182");
            var theirs = Summon(game.Player2, "DAL_613");
            Check(lackey.AttackDamage == 2 && lackey.Health == 2 && yeti.AttackDamage == 4 && theirs.AttackDamage == 1,
                "E.V.I.L. Promotion: the owner's Lackeys only");
        }
    }

    private static void TwinPaths()
    {
        foreach (var game in Both(R.TwinPaths))
        {
            var p = game.Player1;
            var yeti = Summon(p, "CS2_182");
            Play(game, p, "EX1_160");
            Check(p.BoardZone.Count == 2 && yeti.AttackDamage == 5 && p.BoardZone.Any(m => m.Card.Id == "EX1_160t"), "Twin Paths: Power of the Wild does both");
            Check(p.ChooseBoth && !game.Player2.ChooseBoth, "Twin Paths: the owner's only");
        }
    }

    private static void PartyPortal()
    {
        foreach (var game in Both(R.PartyPortal))
        {
            var p = game.Player1;
            Play(game, p, "CS2_029", game.Player2.Hero);
            Check(p.BoardZone.Count == 1 && p.BoardZone[0].Card.Cost == 4, "Party Portal: a 4-Cost minion after a 4-Cost spell");
            End(game);
            Play(game, game.Player2, "CS2_029", p.Hero);
            Check(game.Player2.BoardZone.Count == 0 && p.BoardZone.Count == 1, "Party Portal: not after the boss's spell");
        }
    }

    private static void BlessingOfElune()
    {
        foreach (var game in Both(R.BlessingOfElune))
        {
            var p = game.Player1;
            p.Hero.Damage = 20;
            Play(game, p, "CS2_007", p.Hero);
            Check(p.Hero.Damage == 4, "Blessing of Elune: Healing Touch restores 16 (" + p.Hero.Damage + ")");
            End(game);
            game.Player2.Hero.Damage = 20;
            Play(game, game.Player2, "CS2_007", game.Player2.Hero);
            Check(game.Player2.Hero.Damage == 12, "Blessing of Elune: the boss's healing is not doubled");
        }
    }

    private static void MotherOfSand()
    {
        foreach (var game in Both(R.MotherOfSand))
        {
            var p = game.Player1;
            Play(game, p, "EX1_238", game.Player2.Hero);
            Check(p.BoardZone.Count(m => m.Card.Id == "EX1_243") == 1, "Mother of Sand: a Dust Devil after an Overload");
            Play(game, p, "CS2_029", game.Player2.Hero);
            Check(p.BoardZone.Count == 1, "Mother of Sand: not after a spell with no Overload");
            End(game);
            Play(game, game.Player2, "EX1_238", p.Hero);
            Check(game.Player2.BoardZone.Count == 0 && p.BoardZone.Count == 1, "Mother of Sand: not the boss's Overload");
        }
    }

    private static void FinishingBlow()
    {
        foreach (var game in Both(R.FinishingBlow))
        {
            var p = game.Player1;
            var croc = Summon(game.Player2, "CS2_120");
            var mine = Summon(p, "CS2_120");
            End(game);
            Check(croc.Damage == 2 && game.Player2.Hero.Damage == 0, "Finishing Blow: 2 damage to the lowest-Health enemy");
            End(game);
            Check(mine.Damage == 0 && croc.Damage == 2, "Finishing Blow: nothing at the end of the boss's turn");
        }
    }

    private static void ConfiscatedGoods()
    {
        foreach (var game in Both(R.ConfiscatedGoods))
        {
            var p = game.Player1;
            for (int i = 0; i < 3; i++) Play(game, p, "CS2_168");
            Check(p.Hero.Weapon == null, "Confiscated Goods: no weapon after 3 minions");
            End(game);
            for (int i = 0; i < 4; i++) Play(game, game.Player2, "CS2_168");
            Check(game.Player2.Hero.Weapon == null, "Confiscated Goods: not for the boss's minions");
            End(game);
            Play(game, p, "CS2_168");
            Check(p.Hero.Weapon != null, "Confiscated Goods: the 4th minion (a turn later) equips a weapon");
            var weapon = p.Hero.Weapon;
            for (int i = 0; i < 3; i++) Play(game, p, "CS2_168");
            Check(p.Hero.Weapon == weapon, "Confiscated Goods: the count starts over");
        }
    }

    private static void TogetherForever()
    {
        foreach (var game in Both(R.TogetherForever))
        {
            var p = game.Player1;
            int deck = p.DeckZone.Count;
            Kill(game, Summon(p, "CS2_120"));
            var copy = p.DeckZone.SingleOrDefault(c => c.Card.Id == "CS2_120");
            Check(p.DeckZone.Count == deck + 1 && copy != null, "Together Forever: a copy of the dead minion in the deck");
            Kill(game, Summon(game.Player2, "CS2_182"));
            Check(game.Player2.DeckZone.All(c => c.Card.Id == "CS2_120") && p.DeckZone.Count == deck + 1, "Together Forever: not for the boss's minion");
            int hand = p.HandZone.Count;
            Generic.Draw(p, copy);
            game.ProcessTasks();
            Check(p.HandZone.Count == hand + 2 && p.DeckZone.Count == deck - 1, "Together Forever: drawing the copy draws another card");
            Generic.Draw(p);
            game.ProcessTasks();
            Check(p.HandZone.Count == hand + 3, "Together Forever: any other draw draws one");
        }
    }

    private static void FromTheSwamp()
    {
        foreach (var game in Both(R.FromTheSwamp))
        {
            var p = game.Player1;
            Kill(game, Summon(game.Player2, "CS2_120"));
            Check(p.BoardZone.Count(m => m.Card.Id == "GILA_BOSS_24t") == 1, "From the Swamp: a Bloated Zombie when an enemy minion dies");
            Kill(game, Summon(p, "CS2_168"));
            Check(p.BoardZone.Count == 1 && game.Player2.BoardZone.Count == 0, "From the Swamp: not when the owner's minion dies");
        }
    }

    private static void UncontrollableEnergy()
    {
        foreach (var game in Both(R.UncontrollableEnergy))
        {
            var p = game.Player1;
            var croc = Summon(game.Player2, "CS2_120");
            var mine = Summon(p, "CS2_120");
            Play(game, p, "CS2_023");
            Check(croc.Damage == 1 && game.Player2.Hero.Damage == 1 && mine.Damage == 0 && p.Hero.Damage == 0,
                "Uncontrollable Energy: 1 damage to all enemies after a spell");
            End(game);
            Play(game, game.Player2, "CS2_023");
            Check(mine.Damage == 0 && p.Hero.Damage == 0, "Uncontrollable Energy: not after the boss's spell");
        }
    }

    private static void MadeOfCoins()
    {
        foreach (var game in Both(R.MadeOfCoins))
        {
            var p = game.Player1;
            Play(game, p, "CS2_029", p.Hero);
            Check(Count(p, "GAME_005") == 1, "Made of Coins: a Coin when the owner's hero takes damage");
            int bossCoins = Count(game.Player2, "GAME_005");
            Play(game, p, "CS2_029", game.Player2.Hero);
            Check(Count(p, "GAME_005") == 1 && Count(game.Player2, "GAME_005") == bossCoins, "Made of Coins: not for the boss's hero");
        }
    }

    private static void Plaguebringer()
    {
        foreach (var game in Both(R.Plaguebringer))
        {
            var p = game.Player1;
            var fireball = Add(p, "CS2_029");
            game.AuraUpdate();
            Check(fireball.Cost == 2, "Plaguebringer: spells cost (2) less");
            PlayEntity(game, p, fireball, game.Player2.Hero);
            Check(p.OverloadOwed == 1, "Plaguebringer: and Overload (1)");
            End(game);
            var theirs = Add(game.Player2, "CS2_029");
            game.AuraUpdate();
            Check(theirs.Cost == 4, "Plaguebringer: not the boss's spells");
        }
    }

    private static void ScarredVeterans()
    {
        foreach (var game in Both(R.ScarredVeterans))
        {
            var yeti = Summon(game.Player1, "CS2_182");
            var theirs = Summon(game.Player2, "CS2_182");
            Check(yeti.AttackDamage == 4, "Scarred Veterans: an undamaged minion has no bonus");
            yeti.Damage = 1; theirs.Damage = 1;
            game.DeathProcessingAndAuraUpdate();
            Check(yeti.AttackDamage == 6 && theirs.AttackDamage == 4, "Scarred Veterans: the owner's damaged minion has +2 Attack");
            yeti.Damage = 0;
            game.DeathProcessingAndAuraUpdate();
            Check(yeti.AttackDamage == 4, "Scarred Veterans: healed, it loses it");
        }
    }

    private static void OverflowingChalice()
    {
        foreach (var game in Both(R.OverflowingChalice))
        {
            var p = game.Player1;
            var yeti = Summon(p, "CS2_182");
            var theirs = Summon(game.Player2, "CS2_182");
            p.BaseMana = 3; p.UsedMana = 1; p.TemporaryMana = 0;
            End(game);
            Check(yeti.AttackDamage == 6 && yeti.Health == 7 && theirs.AttackDamage == 4, "Overflowing Chalice: +1/+1 per unspent Mana Crystal");
            End(game);
            Check(yeti.AttackDamage == 6 && theirs.AttackDamage == 4, "Overflowing Chalice: not at the end of the boss's turn");
        }
    }

    private static void QuickHands()
    {
        foreach (var game in Both(R.QuickHands))
        {
            var p = game.Player1;
            int deck = p.DeckZone.Count;
            Play(game, p, "GAME_005"); Play(game, p, "GAME_005");
            Check(p.DeckZone.Count == deck, "Quick Hands: nothing after 2 cards");
            Play(game, p, "GAME_005");
            Check(p.DeckZone.Count == deck - 1, "Quick Hands: a card after the 3rd");
            for (int i = 0; i < 3; i++) Play(game, p, "GAME_005");
            Check(p.DeckZone.Count == deck - 2, "Quick Hands: and after the 6th");
            End(game);
            int bossDeck = game.Player2.DeckZone.Count;
            for (int i = 0; i < 3; i++) Play(game, game.Player2, "GAME_005");
            Check(game.Player2.DeckZone.Count == bossDeck, "Quick Hands: not for the boss's cards");
        }
    }

    private static void DesperateHour()
    {
        foreach (var game in Both(R.DesperateHour))
        {
            var p = game.Player1;
            var mine = Summon(p, "CS2_182");
            game.Player2.Hero.Damage = game.Player2.Hero.Health - 12;
            Play(game, p, "CS2_029", game.Player2.Hero);
            Check(mine.Zone == p.BoardZone && !mine.IsDead, "Desperate Hour: not when the boss drops below 10");
            Summon(game.Player2, "CS2_120"); Summon(game.Player2, "CS2_120");
            p.Hero.Damage = p.Hero.Health - 12;
            Play(game, p, "CS2_029", p.Hero);
            Check(game.Player2.BoardZone.Count == 0 && p.BoardZone.Count == 1, "Desperate Hour: below 10 Health, all enemy minions are destroyed");
            Summon(game.Player2, "CS2_120");
            Play(game, p, "EX1_238", p.Hero);
            Check(game.Player2.BoardZone.Count == 1, "Desperate Hour: once per game");
        }
    }

    private static void ExplorersSatchel()
    {
        foreach (var game in Both(R.ExplorersSatchel))
        {
            var p = game.Player1;
            int hand = p.HandZone.Count;
            Play(game, p, "LOE_003");
            Check(p.Choice != null, "Explorer's Satchel: Ethereal Conjurer discovers");
            var offers = p.Choice.Choices.Select(id => game.IdEntityDic[id].Card.Id).ToList();
            Check(game.Process(ChooseTask.Pick(p, p.Choice.Choices[0])), "Explorer's Satchel: the pick is accepted");
            var added = p.HandZone.Skip(hand).ToList();
            Check(added.Count == 2 && added.All(c => offers.Contains(c.Card.Id)) && added[0].Card.Id == offers[0],
                "Explorer's Satchel: the pick and another offer (" + string.Join(",", added.Select(c => c.Card.Id)) + ")");
            End(game);
            int bossHand = game.Player2.HandZone.Count;
            Play(game, game.Player2, "LOE_003");
            game.Process(ChooseTask.Pick(game.Player2, game.Player2.Choice.Choices[0]));
            Check(game.Player2.HandZone.Count == bossHand + 1, "Explorer's Satchel: the boss keeps one");
        }
    }

    private static void MirrorLegion()
    {
        var game = Fight(CardClass.MAGE, null);
        var p = game.Player1;
        var yeti = Summon(p, "CS2_182");
        yeti.Damage = 2;
        Summon(p, "CS2_120");
        Summon(game.Player2, "CS2_168");
        var mirror = Add(p, R.MirrorLegion);
        Check(mirror.Cost == 4, "Mirror Legion: costs (4)");
        PlayEntity(game, p, mirror);
        Check(p.BoardZone.Count == 4 && p.BoardZone.Count(m => m.Card.Id == "CS2_182" && m.Damage == 2) == 2
            && p.BoardZone.Count(m => m.Card.Id == "CS2_120") == 2 && game.Player2.BoardZone.Count == 1,
            "Mirror Legion: a copy of each friendly minion, the enemy's untouched");
        for (int i = 0; i < 2; i++) Summon(p, "CS2_168");
        PlayEntity(game, p, Add(p, R.MirrorLegion));
        Check(p.BoardZone.Count == 7, "Mirror Legion: as many as fit");
    }

    private static void SharpshootersScope()
    {
        // Without it, Steady Shot stays untargeted.
        var plain = Fight(CardClass.HUNTER, null);
        var croc0 = Summon(plain.Player2, "CS2_120");
        plain.Player1.BaseMana = 10;
        Check(plain.Player1.Hero.HeroPower.Card.Id == "DS1h_292", "Sharpshooter's Scope: a Hunter has Steady Shot (" + plain.Player1.Hero.HeroPower.Card.Id + ")");
        var options = plain.Player1.Options().Where(t => t.PlayerTaskType == PlayerTaskType.HERO_POWER).ToList();
        Check(options.Count == 1 && options[0].Target == null, "Sharpshooter's Scope: without it, Steady Shot has no target");
        Check(plain.Process(options[0]) && plain.Player2.Hero.Damage == 2 && croc0.Damage == 0, "Sharpshooter's Scope: without it, the enemy hero");

        foreach (var game in Both(R.SharpshootersScope, CardClass.HUNTER))
        {
            var p = game.Player1;
            Check(p[GameTag.STEADY_SHOT_CAN_TARGET] == 1 && game.Player2[GameTag.STEADY_SHOT_CAN_TARGET] == 0, "Sharpshooter's Scope: the owner's tag");
            var croc = Summon(game.Player2, "CS2_120");
            var mine = Summon(p, "CS2_120");
            p.BaseMana = 10;
            var targets = p.Options().Where(t => t.PlayerTaskType == PlayerTaskType.HERO_POWER).Select(t => t.Target).ToList();
            Check(targets.Contains(croc) && targets.Contains(mine) && targets.Contains(game.Player2.Hero) && !targets.Contains(p.Hero) && !targets.Contains(null),
                "Sharpshooter's Scope: Steady Shot targets a minion or the enemy hero");
            Check(game.Process(HeroPowerTask.Any(p, croc)) && croc.Damage == 2 && game.Player2.Hero.Damage == 0, "Sharpshooter's Scope: 2 damage to the minion");
        }
    }

    private static void HiddenSnares()
    {
        foreach (var game in Both(R.HiddenSnares))
        {
            var p = game.Player1;
            var snake = Add(p, "EX1_554");
            var flare = Add(p, "EX1_544");
            var arcane = Add(p, "CS2_023");
            var theirs = Add(game.Player2, "EX1_554");
            game.AuraUpdate();
            Check(snake.Cost == 1 && flare.Cost == 1 && arcane.Cost == 3 && theirs.Cost == 2, "Hidden Snares: the owner's Secrets cost (1)");
        }
    }

    private static void ScentOfBlood()
    {
        foreach (var game in Both(R.ScentOfBlood))
        {
            Kill(game, Summon(game.Player2, "CS2_120"));
            Check(game.Player2.Hero.Damage == 1, "Scent of Blood: 1 damage to the enemy hero when an enemy minion dies");
            Kill(game, Summon(game.Player1, "CS2_120"));
            Check(game.Player2.Hero.Damage == 1 && game.Player1.Hero.Damage == 0, "Scent of Blood: not when the owner's minion dies");
        }
    }

    private static void SearingGrace()
    {
        foreach (var game in Both(R.SearingGrace))
        {
            var p = game.Player1;
            p.Hero.Damage = 8;
            Play(game, p, "CS2_007", p.Hero);
            Check(game.Player2.Hero.Damage == 2, "Searing Grace: 2 damage to a random enemy (the hero, alone)");
            Play(game, p, "CS2_007", p.Hero);
            Check(game.Player2.Hero.Damage == 2, "Searing Grace: no Health restored, nothing");
            End(game);
            game.Player2.Hero.Damage = 10;
            Play(game, game.Player2, "CS2_007", game.Player2.Hero);
            Check(p.Hero.Damage == 0 && p.BoardZone.Count == 0, "Searing Grace: not the boss's healing");
        }
    }

    private static void StolenThoughts()
    {
        foreach (var game in Both(R.StolenThoughts))
        {
            var p = game.Player1;
            int crocs = Count(p, "CS2_120");
            End(game);
            Check(Count(game.Player2, "CS2_182") == 0, "Stolen Thoughts: not at the start of the boss's turn");
            End(game);
            Check(Count(p, "CS2_120") == crocs + 1, "Stolen Thoughts: a copy of a card in the boss's deck");
        }
    }

    private static void UmbralPact()
    {
        foreach (var game in Both(R.UmbralPact))
        {
            var p = game.Player1;
            p.Hero.Damage = 5;
            Play(game, p, "CS2_023");
            Check(game.Player2.Hero.Damage == 0 && p.Hero.Damage == 5, "Umbral Pact: not after an Arcane spell");
            Play(game, p, "CS2_234", Summon(game.Player2, "CS2_120"));
            Check(game.Player2.Hero.Damage == 2 && p.Hero.Damage == 3, "Umbral Pact: the first Shadow spell drains 2");
            Play(game, p, "CS2_234", Summon(game.Player2, "CS2_120"));
            Check(game.Player2.Hero.Damage == 2 && p.Hero.Damage == 3, "Umbral Pact: once a turn");
            End(game);
            Play(game, game.Player2, "CS2_234", Summon(p, "CS2_120"));
            Check(game.Player2.Hero.Damage == 2 && p.Hero.Damage == 3, "Umbral Pact: not the boss's Shadow spell");
            End(game);
            Play(game, p, "CS2_234", Summon(game.Player2, "CS2_120"));
            Check(game.Player2.Hero.Damage == 4 && p.Hero.Damage == 1, "Umbral Pact: again the next turn (" + game.Player2.Hero.Damage + "/" + p.Hero.Damage + ")");
        }
    }

    private static void ShieldmastersRebuke()
    {
        foreach (var game in Both(R.ShieldmastersRebuke))
        {
            var p = game.Player1;
            var croc = Summon(game.Player2, "CS2_120");
            Play(game, p, "EX1_606");
            Check(p.Hero.Armor == 5 && croc.Damage == 1 && game.Player2.Hero.Damage == 0, "Shieldmaster's Rebuke: 1 damage to the lowest-Health enemy (" + p.Hero.Armor + "/" + croc.Damage + "/" + game.Player2.Hero.Damage + ")");
            End(game);
            var mine = Summon(p, "CS2_120");
            Play(game, game.Player2, "EX1_606");
            Check(mine.Damage == 0 && p.Hero.Damage == 0 && croc.Damage == 1, "Shieldmaster's Rebuke: not the boss's Armor");
        }
    }

    private static void GatekeepersPlate()
    {
        foreach (var game in Both(R.GatekeepersPlate))
        {
            var p = game.Player1;
            Play(game, p, "CS2_179");
            Check(p.Hero.Armor == 3, "Gatekeeper's Plate: 3 Armor after a Taunt minion");
            Play(game, p, "CS2_182");
            Check(p.Hero.Armor == 3, "Gatekeeper's Plate: not after a minion with no Taunt");
            Summon(p, "CS2_179");
            Check(p.Hero.Armor == 3, "Gatekeeper's Plate: not for a summoned Taunt");
            End(game);
            Play(game, game.Player2, "CS2_179");
            Check(game.Player2.Hero.Armor == 0 && p.Hero.Armor == 3, "Gatekeeper's Plate: not the boss's Taunt");
        }
    }

    private static void PracticedMoves()
    {
        foreach (var game in Both(R.PracticedMoves))
        {
            var p = game.Player1;
            Check(p.IsComboActive, "Practiced Moves: Combo is active from the first card");
            var yeti = Summon(p, "CS2_182");
            Play(game, p, "CS2_073", yeti);
            Check(yeti.AttackDamage == 8, "Practiced Moves: Cold Blood as the first card gives its Combo +4");
            End(game);
            Check(!game.Player2.IsComboActive, "Practiced Moves: not the boss's");
            End(game);
            Check(p.IsComboActive, "Practiced Moves: again on the next turn");
        }
    }

    private static void LuckyPouch()
    {
        foreach (var game in Both(R.LuckyPouch))
        {
            var p = game.Player1;
            int coins = Count(p, "GAME_005");
            End(game);
            int bossCoins = Count(game.Player2, "GAME_005");
            End(game);
            Check(Count(p, "GAME_005") == coins + 1 && Count(game.Player2, "GAME_005") == bossCoins, "Lucky Pouch: a Coin at the start of the owner's turn");
        }
    }

    private static void ScavengedGrimoire()
    {
        foreach (var game in Both(R.ScavengedGrimoire))
        {
            var p = game.Player1;
            while (p.HandZone.Count > 1) p.SetasideZone.Add(p.HandZone.Remove(p.HandZone[p.HandZone.Count - 1]));
            int deck = p.DeckZone.Count;
            Play(game, p, "EX1_308", game.Player2.Hero);
            Check(p.DeckZone.Count == deck - 1 && p.HandZone.Count == 1, "Scavenged Grimoire: a card for the discarded one");
            End(game);
            int bossDeck = game.Player2.DeckZone.Count;
            Play(game, game.Player2, "EX1_308", p.Hero);
            Check(game.Player2.DeckZone.Count == bossDeck && p.DeckZone.Count == deck - 1, "Scavenged Grimoire: not the boss's discard");
        }
    }

    private static void SharedAgony()
    {
        foreach (var game in Both(R.SharedAgony))
        {
            var p = game.Player1;
            Play(game, p, "CS2_029", p.Hero);
            Check(game.Player2.Hero.Damage == 0 && p.Hero.Damage == 3, "Shared Agony: half of it restored in the owner's turn (remix 9.2)");
            End(game);
            Play(game, game.Player2, "CS2_029", p.Hero);
            Check(game.Player2.Hero.Damage == 0 && p.Hero.Damage == 9, "Shared Agony: not in the boss's turn");
        }
    }

    private static void HeartOfTheGrove()
    {
        foreach (var game in Both(R.HeartOfTheGrove))
        {
            var p = game.Player1;
            var three = Enumerable.Range(0, 3).Select(_ => Summon(p, "CS2_182")).ToList();
            var theirs = Enumerable.Range(0, 4).Select(_ => Summon(game.Player2, "CS2_182")).ToList();
            End(game);
            End(game);
            Check(three.All(m => m.AttackDamage == 4) && theirs.All(m => m.AttackDamage == 4), "Heart of the Grove: nothing with 3 minions, nothing for the boss");
            var fourth = Summon(p, "CS2_182");
            End(game);
            Check(three.Append(fourth).All(m => m.AttackDamage == 5 && m.Health == 6), "Heart of the Grove: 4 minions get +1/+1");
        }
    }

    private static void FirekeepersIdol()
    {
        foreach (var game in Both("PVPDR_BAR_Passive22"))
        {
            var p = game.Player1;
            var croc = Summon(game.Player2, "CS2_120");
            int hand = p.HandZone.Count;
            Play(game, p, "CS2_023");
            Check(p.BoardZone.Count == 0, "Firekeeper's Idol: not after an Arcane spell");
            Play(game, p, "CS2_029", game.Player2.Hero);
            var fire = p.BoardZone.SingleOrDefault(m => m.Card.Id == "UNG_809t1");
            Check(fire != null && fire.AttackDamage == 2 && fire.Health == 2 && fire.IsRush, "Firekeeper's Idol: a 2/2 Flame Elemental with Rush");
            Check(p.HandZone.Count == hand + 2 && p.HandZone.All(c => c.Card.Id != "UNG_809t1"), "Firekeeper's Idol: none added to the hand");
            var attacks = p.Options().Where(t => t.PlayerTaskType == PlayerTaskType.MINION_ATTACK && t.Source == fire).Select(t => t.Target).ToList();
            Check(attacks.Contains(croc) && !attacks.Contains(game.Player2.Hero), "Firekeeper's Idol: it can attack a minion at once, not the hero");
            End(game);
            Play(game, game.Player2, "CS2_029", p.Hero);
            Check(game.Player2.BoardZone.Count == 1, "Firekeeper's Idol: not after the boss's Fire spell");
        }
    }

    // A boss holding the relics: they act for it, not for the player.
    private static void BossHolder()
    {
        var game = Fight(CardClass.MAGE, null, new[] { R.LuckyPouch, R.FromTheSwamp, R.ScentOfBlood });
        var p = game.Player1;
        Kill(game, Summon(p, "CS2_120"));
        Check(game.Player2.BoardZone.Count(m => m.Card.Id == "GILA_BOSS_24t") == 1 && p.Hero.Damage == 1, "a boss holder: From the Swamp and Scent of Blood act for it");
        int coins = Count(game.Player2, "GAME_005"), mine = Count(p, "GAME_005");
        End(game);
        Check(Count(game.Player2, "GAME_005") == coins + 1 && Count(p, "GAME_005") == mine, "a boss holder: Lucky Pouch gives it a Coin");
    }

    private static readonly string[] Deck = {
        "EX1_019", "CS2_189", "EX1_506", "CS2_182", "CS2_168", "CS2_120", "CS2_008", "CS2_029", "EX1_015", "CS2_188",
        "EX1_597", "CS2_024", "FP1_002", "EX1_562", "CS2_231", "EX1_160", "EX1_238", "CS2_234", "EX1_606", "CS2_179",
        "EX1_308", "CS2_073", "EX1_554", "CS2_007", "LOE_003", "DAL_613", "CS2_023", "EX1_134", "UNG_941", R.MirrorLegion };

    // Random games with all 8.44 relics on one side (and half of them on the boss), a snapshot every other turn: they end.
    private static void RandomGames()
    {
        var all = R.RelicIds844.ToArray();
        var loadouts = new[] { (all, (string[])null), (all.Take(15).ToArray(), all.Skip(15).ToArray()), (all.Skip(15).ToArray(), all.Take(15).ToArray()) };
        for (int l = 0; l < loadouts.Length; l++)
            for (int seed = 1; seed <= 2; seed++)
            {
                var config = new GameConfig {
                    StartPlayer = 1 + seed % 2, Player1HeroClass = l == 1 ? CardClass.HUNTER : CardClass.ROGUE, Player2HeroClass = CardClass.WARLOCK,
                    Player1Deck = Deck.Select(Cards.FromId).ToList(), Player2Deck = Deck.Select(Cards.FromId).ToList(),
                    Shuffle = true, SkipMulligan = true, History = true, RandomSeed = seed * 307 + l, SkipCoin = false,
                    Player1Loadout = loadouts[l].Item1, Player2Loadout = loadouts[l].Item2, FormatType = FormatType.FT_WILD,
                };
                var game = new Game(config);
                game.StartGame();
                var rng = new Random(seed * 17 + l);
                int steps = 0, lastTurn = 0;
                string label = "loadout " + l + " seed " + seed;
                try
                {
                    while (game.State == State.RUNNING)
                    {
                        Check(++steps < 4000 && game.Turn < 120, label + ": no result after " + game.Turn + " turns");
                        if (game.Turn != lastTurn && game.Turn % 2 == 0 && game.GetPendingDecisions().All(d => d.Kind == SabberStoneCore.Model.Decisions.DecisionKind.Options))
                        { lastTurn = game.Turn; game = Reload(game); }
                        var decisions = game.GetPendingDecisions();
                        Check(decisions.Count > 0, label + ": no pending decision");
                        var pending = decisions.FirstOrDefault(d => d.Kind != SabberStoneCore.Model.Decisions.DecisionKind.Options) ?? decisions[0];
                        var picks = pending.Options.ToList();
                        Check(picks.Count > 0, label + ": a decision without options");
                        List<int> selected;
                        if (pending.Kind == SabberStoneCore.Model.Decisions.DecisionKind.Options)
                        {
                            var moves = picks.Where(o => o.TaskType != PlayerTaskType.END_TURN).ToList();
                            var end = picks.FirstOrDefault(o => o.TaskType == PlayerTaskType.END_TURN);
                            var move = moves.Count == 0 || (end != null && rng.Next(6) == 0) ? end ?? picks[0] : moves[rng.Next(moves.Count)];
                            selected = new List<int> { move.OptionId };
                        }
                        else
                            selected = picks.OrderBy(_ => rng.Next()).Take(Math.Max(1, pending.MinSelections)).Select(o => o.OptionId).ToList();
                        bool done = game.TryAnswer(new SabberStoneCore.Model.Decisions.DecisionAnswer(pending.Id, pending.ControllerId, selected), out string refusal);
                        Check(done, label + ": turn " + game.Turn + " refused: " + refusal);
                    }
                }
                catch (Exception e) when (!e.Message.StartsWith("remix relics 8.44:", StringComparison.Ordinal))
                {
                    throw new Exception("remix relics 8.44: " + label + ": turn " + game.Turn + " threw " + e, e);
                }
            }
    }
}
