using System;
using System.Collections.Generic;
using System.Linq;
using SabberStoneCore.Config;
using SabberStoneCore.Enums;
using SabberStoneCore.Model;
using SabberStoneCore.Model.Entities;
using SabberStoneCore.Tasks.PlayerTasks;
using static Core2026Proof;

// The relics Balance's bosses may add from fight 6 on (remix/bosses/balance.json, "treasureFit": "extra"), on the boss's side: player 2 holds
// the relic and acts on its own turn, as the fight starts and after a snapshot, and player 1 gets nothing from it.
internal static class LateBossRelicsProof
{
    private const string Yeti = "CS2_182", Water = "CS2_033", Ragnaros = "EX1_298", Spider = "FP1_002", Hoarder = "EX1_096";

    private static void Check(bool value, string message) => Core2026Proof.Check(value, "late boss relics: " + message);

    private static Game Fight(string relic, string hero = "LOOTA_BOSS_42h", string deck = Yeti)
    {
        var game = new Game(new GameConfig {
            StartPlayer = 1, Player1HeroClass = CardClass.MAGE, Player2HeroCard = Cards.FromId(hero), Player2HeroClass = CardClass.NEUTRAL,
            Player1Deck = Enumerable.Repeat(Yeti, 20).Select(Cards.FromId).ToList(), Player2Deck = Enumerable.Repeat(deck, 20).Select(Cards.FromId).ToList(),
            Shuffle = false, SkipMulligan = true, History = true, RandomSeed = 13, SkipCoin = true, Player2Loadout = relic.Split(' ') });
        game.StartGame();
        return game;
    }

    // The boss's turn, its hand empty.
    private static IEnumerable<Game> Both(string relic, string hero = "LOOTA_BOSS_42h", string deck = Yeti)
    {
        foreach (bool saved in new[] { false, true })
        {
            var game = Fight(relic, hero, deck);
            End(game);
            foreach (var p in new[] { game.Player1, game.Player2 })
                while (p.HandZone.Count > 0) p.SetasideZone.Add(p.HandZone.Remove(p.HandZone[0]));
            yield return saved ? Game.LoadSnapshot(game.SaveSnapshot()) : game;
        }
    }

    private static IPlayable Draw(Controller p, string id)
    {
        var card = Add(p, id);
        p.Game.DeathProcessingAndAuraUpdate();
        return card;
    }

    private static int On(Controller p, string id) => p.BoardZone.Count(m => m.Card.Id == id);

    [GroupProof("late-boss-relics")]
    internal static void Run()
    {
        foreach (var game in Both("DALA_731"))
        {
            Controller boss = game.Player2, player = game.Player1;
            var theirs = Summon(player, Yeti);
            var mine = (Minion)Play(game, boss, Yeti);
            Check(mine.IsRush && !theirs.IsRush, "Rocket Backpacks: Rush for the boss's minions only");
            Check(boss.Options().Any(t => t.PlayerTaskType == PlayerTaskType.MINION_ATTACK && t.Source?.Id == mine.Id && t.Target?.Id == theirs.Id)
                && !boss.Options().Any(t => t.PlayerTaskType == PlayerTaskType.MINION_ATTACK && t.Source?.Id == mine.Id && t.Target?.Id == player.Hero.Id), "Rocket Backpacks: it attacks a minion at once, not the hero");
        }
        foreach (var game in Both("DALA_731", "KARA_13_06"))
        {
            Controller boss = game.Player2;
            var target = Summon(game.Player1, Yeti);
            boss.BaseMana = 10; boss.UsedMana = 0;
            var power = boss.Options().FirstOrDefault(t => t.PlayerTaskType == PlayerTaskType.HERO_POWER);
            Check(power != null && game.Process(power) && boss.BoardZone.Any(m => m.IsRush)
                && boss.Options().Any(t => t.PlayerTaskType == PlayerTaskType.MINION_ATTACK && t.Target?.Id == target.Id), "Rocket Backpacks: a Hero Power's minion too");
        }
        foreach (var game in Both("ULDA_014"))
        {
            Play(game, game.Player2, Yeti);
            Check(On(game.Player2, Yeti) == 1, "Disks of Legend: no copy of a common minion");
            Play(game, game.Player2, Ragnaros);
            Check(On(game.Player2, Ragnaros) == 2 && On(game.Player1, Ragnaros) == 0, "Disks of Legend: a copy of a Legendary one, on the boss's side");
        }
        foreach (var game in Both("RLK_214t"))
        {
            Controller boss = game.Player2, player = game.Player1;
            int before = player.Hero.Health, own = boss.Hero.Health;
            Kill(game, Summon(boss, Yeti));
            Kill(game, Summon(player, Hoarder));
            Check(player.Hero.Health == before, "Soul Cage: only the boss's Deathrattle minions");
            Kill(game, Summon(boss, Hoarder));
            Check(player.Hero.Health == before - 2 && boss.Hero.Health == own, "Soul Cage: 2 damage to the player's side");
        }
        foreach (var game in Both("PVPDR_AV_Neutralt8"))
        {
            var boss = game.Player2;
            Play(game, boss, Water);
            End(game);
            Check(Draw(game.Player1, Water).Cost == 4, "Elemental Momentum: not the player's");
            End(game);
            IPlayable first = Draw(boss, Water), second = Draw(boss, Water);
            Check(first.Cost == 2 && second.Cost == 2, "Elemental Momentum: (2) less on the boss's next turn: " + first.Cost);
            PlayEntity(game, boss, first);
            Check(second.Cost == 4, "Elemental Momentum: the first one only");
        }
        foreach (var game in Both("KARA_07_06heroic"))
        {
            IPlayable big = Draw(game.Player2, "EX1_185"), other = Draw(game.Player2, "EX1_185"), small = Draw(game.Player2, "BRM_006");
            Check(big.Cost == big.Card.Cost - 2 && small.Cost == small.Card.Cost && Draw(game.Player1, "EX1_185").Cost == big.Card.Cost, "Demon Gate: a big Demon of the boss costs (2) less");
            PlayEntity(game, game.Player2, big);
            Check(other.Cost == other.Card.Cost, "Demon Gate: the first of the turn only");
        }
        foreach (var game in Both("PVPDR_BAR_Passive11"))
        {
            Play(game, game.Player2, Yeti);
            Check(On(game.Player2, Yeti) == 1, "Special Delivery: no copy without Rush");
            Play(game, game.Player2, "GIL_113");
            Check(On(game.Player2, "GIL_113") == 2, "Special Delivery: a copy of a Rush minion");
        }
        // General Husam: all his minions have Rush from his Hero Power, and the relic counts it.
        foreach (var game in Both("PVPDR_BAR_Passive11", "ULDA_BOSS_73h"))
        {
            Controller boss = game.Player2;
            Play(game, boss, Yeti);
            Check(On(boss, Yeti) == 2 && boss.BoardZone.Count(m => m.Health == 1) == 1, "Special Delivery: Rush given by Husam's Hero Power counts: " + On(boss, Yeti));
            Play(game, boss, Yeti);
            Check(On(boss, Yeti) == 3, "Special Delivery: once a turn");
            End(game);
            Play(game, game.Player1, Yeti);
            Check(On(game.Player1, Yeti) == 1, "Special Delivery: not the player's");
            End(game);
            Play(game, boss, Yeti);
            Check(On(boss, Yeti) == 5, "Special Delivery: again on his next turn");
        }
        foreach (var game in Both("DALA_907", "ULDA_BOSS_73h"))
        {
            Controller boss = game.Player2;
            Minion theirs = Summon(game.Player1, Yeti), mine = Summon(boss, Yeti);
            Check(mine.AttackDamage == 4, "Scarred Veterans: nothing undamaged");
            Attack(game, mine, theirs);
            Check(mine.Health == 1 && mine.AttackDamage == 6 && theirs.AttackDamage == 4, "Scarred Veterans: +2 Attack for the boss's damaged minion only: " + mine.AttackDamage);
        }
        foreach (var game in Both("ULDA_118"))
        {
            Controller boss = game.Player2, player = game.Player1;
            Minion theirs = Summon(player, Yeti), mine = Summon(boss, Yeti);
            int before = player.Hero.Health, own = boss.Hero.Health;
            Play(game, boss, "GAME_005");
            Check(theirs.Health == 4 && player.Hero.Health == before - 1 && mine.Health == 5 && boss.Hero.Health == own, "Uncontrollable Energy: 1 damage to the player's side after the boss's spell");
            End(game);
            Play(game, player, "GAME_005");
            Check(theirs.Health == 4 && mine.Health == 5, "Uncontrollable Energy: not after the player's");
        }
        foreach (var game in Both("ULDA_503"))
        {
            Controller boss = game.Player2;
            Minion theirs = Summon(game.Player1, Yeti), mine = Summon(boss, Yeti);
            End(game);
            Check(theirs.Health == 3 && mine.Health == 5, "Finishing Blow: 2 damage at the end of the boss's turn");
            End(game);
            Check(theirs.Health == 3, "Finishing Blow: not at the end of the player's");
        }
        foreach (var game in Both("LOOTA_845"))
        {
            Kill(game, Summon(game.Player2, Spider));
            Kill(game, Summon(game.Player1, Spider));
            Check(game.Player2.BoardZone.Count == 4 && game.Player1.BoardZone.Count == 2, "Totem of the Dead: the boss's Deathrattles twice");
        }
        foreach (var game in Both("LOOTA_846"))
        {
            int before = game.Player1.Hero.Health;
            Play(game, game.Player2, "CS2_189", game.Player1.Hero);
            Check(game.Player1.Hero.Health == before - 2, "Battle Totem: the boss's Battlecry twice");
        }
        foreach (var game in Both("LOOTA_803"))
            Check(Draw(game.Player2, Ragnaros).Cost == 5 && Draw(game.Player1, Ragnaros).Cost == 8, "Scepter of Summoning: (5) for the boss");
        foreach (var game in Both("PVPDR_SCH_Passive20"))
        {
            IPlayable first = Draw(game.Player2, "EX1_284"), second = Draw(game.Player2, "EX1_284");
            PlayEntity(game, game.Player2, first);
            Check(first.Card.Cost - 1 == game.Player2.UsedMana && second.Cost == second.Card.Cost, "Dragon Affinity: the boss's first Dragon costs (1) less");
        }
        foreach (var game in Both("PVPDR_BAR_Passive02"))
            Check(Draw(game.Player2, "EX1_284").Cost == 4 && Draw(game.Player1, "EX1_284").Cost == 5, "All Together Now: the boss's Battlecry cards cost (1) less");
        foreach (var game in Both("PVPDR_BAR_Passive05"))
            Check(Draw(game.Player2, "CS2_179").Cost == 2 && Draw(game.Player1, "CS2_179").Cost == 4, "Endurance Training: the boss's Taunt minions cost (2) less");
        foreach (var game in Both("PVPDR_SCH_Passive18"))
        {
            Kill(game, Summon(game.Player2, "EX1_319"));
            Check(game.Player2.HandZone.Count == 1 && game.Player2.HandZone[0] is Minion drawn && drawn.AttackDamage == 5 && game.Player1.HandZone.Count == 0, "All Shall Serve: the boss draws a minion with +1 Attack");
        }
        foreach (var game in Both("PVPDR_SW_Passive_04"))
        {
            var yeti = (Minion)Draw(game.Player2, Yeti);
            Check(yeti.Cost == 3 && yeti.AttackDamage == 5 && yeti.Health == 6, "Meek Mastery: the boss's neutral minions");
        }
        foreach (var game in Both("LOOTA_825"))
        {
            int before = game.Player1.Hero.Health;
            Play(game, game.Player2, "CS2_029", game.Player1.Hero);
            Check(game.Player1.Hero.Health == before - 9, "Robe of the Magi: the boss's Fireball deals 9");
        }
        foreach (var game in Both("LOOTA_818"))
        {
            Check(Draw(game.Player2, "CS2_106").Cost == 1 && Draw(game.Player1, "CS2_106").Cost == 3, "Grommash's Armguards: the boss's weapons cost (1)");
        }
        // A final boss holds five at once: each list, as the fight starts and after a snapshot, resolves whole and lets it play.
        foreach (string list in new[] {
            "LOOTA_845 LOOTA_828 GILA_805 PVPDR_SW_Passive_04 RLK_214t", "PVPDR_SW_Passive_04 LOOTA_846 LOOTA_828 GILA_805 PVPDR_AV_Neutralt8",
            "PVPDR_SW_Passive_04 LOOTA_846 LOOTA_828 PVPDR_SCH_Passive20 DALA_731", "PVPDR_SCH_Passive18 LOOTA_828 LOOTA_804 GILA_805 KARA_07_06heroic",
            "PVPDR_SW_Passive_04 LOOTA_828 GILA_805 LOOTA_804 PVPDR_BAR_Passive11", "LOOTA_828 LOOTA_846 PVPDR_BAR_Passive02 DALA_731 ULDA_014",
            "LOOTA_803 PVPDR_SCH_Passive18 LOOTA_828 GILA_805 DALA_731" })
            foreach (var game in Both(list))
            {
                bool cheap = list.Contains("PVPDR_SW_Passive_04");
                Minion mine = (Minion)Play(game, game.Player2, Yeti);
                Check(mine.AttackDamage == 5 + (cheap ? 1 : 0) && mine.IsRush == list.Contains("DALA_731"), "five at once (" + list + "): " + mine.AttackDamage + "/" + mine.Health);
                End(game);
                Check(Summon(game.Player1, Yeti).AttackDamage == 4, "five at once: nothing for the player");
            }
        Check(Fight("LOOTA_804").Player2.HandZone.Count == Fight("DALA_731").Player2.HandZone.Count + 2, "Small Backpacks: the boss starts with 2 more cards");
        Console.WriteLine("PASS late boss relics");
    }
}
