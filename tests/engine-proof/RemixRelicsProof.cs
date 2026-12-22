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

// The remix 8.4 relics (RemixTreasures, RemixRelics.cs; remix/treasures/remix-treasures.md): each resolves as Start of Game
// from the loadout, works the same after a snapshot, changes only its owner's game, keeps its limits, and all of them
// together finish random games.
internal static class RemixRelicsProof
{
    private static void Check(bool value, string message) => Core2026Proof.Check(value, "remix relics: " + message);

    private static Game Fight(params string[] loadout) => Fight(Enumerable.Repeat("CS2_182", 20).ToArray(), loadout);

    private static Game Fight(string[] deck, params string[] loadout)
    {
        var config = new GameConfig {
            StartPlayer = 1, Player1HeroClass = CardClass.MAGE, Player2HeroCard = Cards.FromId("LOOTA_BOSS_42h"), Player2HeroClass = CardClass.SHAMAN,
            Player1Deck = deck.Select(Cards.FromId).ToList(),
            Player2Deck = Enumerable.Repeat("CS2_120", 20).Select(Cards.FromId).ToList(),
            Shuffle = false, SkipMulligan = true, History = true, RandomSeed = 11, SkipCoin = true,
            Player1Loadout = loadout.Length == 0 ? null : loadout,
        };
        var game = new Game(config);
        game.StartGame();
        return game;
    }

    private static Game Reload(Game game) => Game.LoadSnapshot(game.SaveSnapshot());

    // The fight as started, and the same fight after a snapshot round trip.
    private static Game[] Both(params string[] loadout) => new[] { Fight(loadout), Reload(Fight(loadout)) };

    private static void Pass(Game game) { End(game); End(game); }

    private static readonly GameTag[] Keywords = RemixTreasures.MutationKeywords;
    private static int KeywordCount(Minion m) => Keywords.Count(tag => m[tag] != 0);

    [GroupProof("remix-relics")]
    internal static void Run()
    {
        Check(RemixTreasures.RelicIds.Count == 13 && RemixTreasures.RelicIds.Distinct().Count() == 13, "thirteen relics (remix 9.21: Grave Echoes)");
        Check(!RemixTreasures.RelicIds.Intersect(RemixTreasures.Ids).Any(), "no relic is a multiplier too");
        foreach (string id in RemixTreasures.RelicIds)
            Check(Cards.FromId(id).Implemented && StartOfGameRules.HasEffect(Cards.FromId(id)), id + ": a passive treasure the loadout accepts");
        Check(RemixTreasures.PlayerOnly.SequenceEqual(new[] { RemixTreasures.WarEchoes, RemixTreasures.GraveEchoes }), "War Echoes and Grave Echoes are the player-only relics");

        Rebirth();
        Legends();
        BattleEcho();
        Vanguard();
        Spoils();
        FieldHospital();
        Mutation();
        Evolution();
        Roulette();
        ChaosPower();
        ArcaneRain();
        ArcaneRainNearestLower();
        ArcaneRainTargets();
        WarEchoes();
        GraveEchoes();
        Combos();
        RandomGames();
        RemixRelics844Proof.Run();
        RemixRelics857Proof.Run();
        Console.WriteLine("PASS remix relics: " + RemixTreasures.RelicIds.Count + " relics, their combinations and random games");
    }

    // Rebirth: the first minion the player plays each turn has Reborn; the second does not; a summon is not a play; the boss's
    // minions never get it; the Reborn works.
    private static void Rebirth()
    {
        foreach (Game game in Both(RemixTreasures.Rebirth))
        {
            var p = game.Player1;
            var summoned = Summon(p, "CS2_120");
            var first = (Minion)Play(game, p, "CS2_182");
            var second = (Minion)Play(game, p, "CS2_182");
            Check(first[GameTag.REBORN] == 1 && second[GameTag.REBORN] == 0 && summoned[GameTag.REBORN] == 0, "Rebirth: the first play of the turn only");
            End(game);
            var boss = (Minion)Play(game, game.Player2, "CS2_120");
            Check(boss[GameTag.REBORN] == 0, "Rebirth: not the boss's");
            End(game);
            var next = (Minion)Play(game, p, "CS2_168");
            Check(next[GameTag.REBORN] == 1, "Rebirth: again on the next turn");
            Kill(game, next);
            Check(p.BoardZone.Count(m => m.Card.Id == "CS2_168") == 1, "Rebirth: the minion comes back");
        }
    }

    // Call of Legends (remix 8.52): a summoned minion becomes a random Legendary of any Cost; a played one, one the Hero Power
    // summons and the boss's do not.
    private static void Legends()
    {
        foreach (Game game in Both(RemixTreasures.Legends))
        {
            var p = game.Player1;
            Summon(p, "CS2_168");
            var legend = p.BoardZone.Last();
            Check(legend.Card.Rarity == Rarity.LEGENDARY, "Legends: a summoned Raider becomes a Legendary (" + legend.Card.Id + ")");
            var played = (Minion)Play(game, p, "CS2_182");
            Check(played.Card.Id == "CS2_182", "Legends: a played minion stays");
            Play(game, p, "EX1_506");
            var scout = p.BoardZone.Last();
            Check(p.BoardZone.Any(m => m.Card.Id == "EX1_506") && scout.Card.Rarity == Rarity.LEGENDARY,
                "Legends: the Tidehunter's Scout is summoned, so it becomes one (" + scout.Card.Id + ")");
            End(game);
            var enemy = Summon(game.Player2, "CS2_168");
            Check(enemy.Card.Id == "CS2_168", "Legends: the boss's summons stay");
        }
        // Any Cost: six (1)-Cost Raiders never all land on the same Cost.
        var any = Fight(RemixTreasures.Legends);
        for (int i = 0; i < 6; i++) Summon(any.Player1, "CS2_168");
        Check(any.Player1.BoardZone.Select(m => m.Card.Cost).Distinct().Count() > 1 && any.Player1.BoardZone.Any(m => m.Card.Cost > 4),
            "Legends: of any Cost (" + string.Join(",", any.Player1.BoardZone.Select(m => m.Card.Cost)) + ")");
        // The Hero Power's own summons stay: Reinforce's Recruit and Totemic Call's totem.
        foreach (string power in new[] { "CS2_101", "CS2_049" })
        {
            var game = Fight(RemixTreasures.Legends); var p = game.Player1;
            new SabberStoneCore.Tasks.SimpleTasks.ReplaceHeroPower(Cards.FromId(power)).Process(game, p, p.Hero, null);
            p.BaseMana = 10; p.UsedMana = 0;
            Check(game.Process(HeroPowerTask.Any(p)) && p.BoardZone.Count == 1 && p.BoardZone[0].Card.Rarity != Rarity.LEGENDARY,
                "Legends: " + power + "'s minion stays (" + p.BoardZone.FirstOrDefault()?.Card.Id + ")");
            Summon(p, "CS2_168");
            Check(p.BoardZone.Last().Card.Rarity == Rarity.LEGENDARY, "Legends: a summon after the Hero Power still changes");
        }
    }

    // Battle Echo: after a played Battlecry minion, another friendly Battlecry minion's Battlecry triggers (random legal target,
    // not itself); a minion with no Battlecry triggers nothing; the boss's plays trigger nothing.
    private static void BattleEcho()
    {
        foreach (Game game in Both(RemixTreasures.BattleEcho))
        {
            var p = game.Player1;
            var cleric = Summon(p, "EX1_019");
            int from = game.PowerHistory.Full.Count;
            var archer = (Minion)Play(game, p, "CS2_189", game.Player2.Hero);
            Check(game.PowerHistory.Full.Skip(from).OfType<SabberStoneCore.Kettle.PowerHistorySubSpellStart>().Any(cue => cue.Targets.SequenceEqual(new[] { cleric.Id })),
                "Battle Echo: the minion that repeats its Battlecry is shown");
            Check(game.Player2.Hero.Damage == 1 && archer.AttackDamage == 2 && archer.Health == 2 && cleric.AttackDamage == 3,
                "Battle Echo: the Archer's Battlecry, then the Cleric's on the Archer");
            var yeti = (Minion)Play(game, p, "CS2_182");
            Check(yeti.AttackDamage == 4 && archer.AttackDamage == 2 && game.Player2.Hero.Damage == 1, "Battle Echo: no Battlecry, no echo");
            End(game);
            var bossCleric = Summon(game.Player2, "EX1_019");
            Play(game, game.Player2, "CS2_189", p.Hero);
            Check(bossCleric.AttackDamage == 3 && game.Player2.BoardZone.All(m => m.AttackDamage == m.Card.ATK), "Battle Echo: not the boss's");
        }
        Game alone = Fight(RemixTreasures.BattleEcho);
        Play(alone, alone.Player1, "CS2_189", alone.Player2.Hero);
        Check(alone.Player2.Hero.Damage == 1, "Battle Echo: the played minion does not echo itself");
    }

    // Vanguard: every friendly minion has +1/+1 and Rush, played or summoned; the boss's do not.
    private static void Vanguard()
    {
        foreach (Game game in Both(RemixTreasures.Vanguard))
        {
            var p = game.Player1;
            var yeti = (Minion)Play(game, p, "CS2_182");
            var raider = Summon(p, "CS2_168");
            Check(yeti.AttackDamage == 5 && yeti.Health == 6 && yeti.IsRush && raider.AttackDamage == 3 && raider.Health == 2 && raider.IsRush,
                "Vanguard: +1/+1 and Rush");
            var enemy = Summon(game.Player2, "CS2_120");
            Check(enemy.AttackDamage == 2 && enemy.Health == 3 && !enemy.IsRush, "Vanguard: not the boss's");
            var attack = p.Options().FirstOrDefault(t => t.PlayerTaskType == PlayerTaskType.MINION_ATTACK && t.Source?.Id == yeti.Id && t.Target?.Id == enemy.Id);
            Check(attack != null && p.Options().All(t => !(t.PlayerTaskType == PlayerTaskType.MINION_ATTACK && t.Source?.Id == yeti.Id && t.Target == game.Player2.Hero)),
                "Vanguard: the played Yeti may attack a minion now, not the hero");
        }
    }

    // Spoils of War: a friendly minion's killing blow on an enemy minion adds a 1/1 copy of it to the hand; damage that does not
    // kill, a spell's kill and the boss's kills add nothing.
    private static void Spoils()
    {
        foreach (Game game in Both(RemixTreasures.Spoils))
        {
            var p = game.Player1;
            int hand = p.HandZone.Count;
            var yeti = Summon(p, "CS2_182");
            var croc = Summon(game.Player2, "CS2_120");
            var tough = Summon(game.Player2, "CS2_182");
            Attack(game, yeti, croc);
            var copy = p.HandZone.LastOrDefault();
            Check(p.HandZone.Count == hand + 1 && copy?.Card.Id == "CS2_120" && copy.AppliedEnchantments?.Any(e => e.Card.Id == "LOOT_187e") == true,
                "Spoils: a 1/1 River Crocolisk in hand");
            Attack(game, yeti, tough);
            Check(p.HandZone.Count == hand + 1, "Spoils: damage that does not kill gives nothing");
            var raider = Summon(game.Player2, "CS2_168");
            Play(game, p, "CS2_008", raider);
            Check(p.HandZone.Count == hand + 1, "Spoils: a spell's kill gives nothing");
            PlayEntity(game, p, copy);
            var played = p.BoardZone.Last();
            Check(played.Card.Id == "CS2_120" && played.AttackDamage == 1 && played.Health == 1, "Spoils: the copy plays as a 1/1");
            End(game);
            var bossYeti = Summon(game.Player2, "CS2_182");
            int bossHand = game.Player2.HandZone.Count;
            Attack(game, bossYeti, played);
            Check(game.Player2.HandZone.Count == bossHand, "Spoils: not the boss's kills");
        }
    }

    // Field Hospital: at the end of each turn (the boss's too) the player's minions are restored to full Health; the boss's are not.
    private static void FieldHospital()
    {
        foreach (Game game in Both(RemixTreasures.FieldHospital))
        {
            var p = game.Player1;
            var yeti = Summon(p, "CS2_182");
            var enemy = Summon(game.Player2, "CS2_182");
            Play(game, p, "CS2_008", yeti);
            Play(game, p, "CS2_008", enemy);
            Check(yeti.Damage == 1, "Field Hospital: damaged");
            End(game);
            Check(yeti.Damage == 0 && enemy.Damage == 1, "Field Hospital: healed at the end of the player's turn, the boss's minion not");
            Play(game, game.Player2, "CS2_008", yeti);
            End(game);
            Check(yeti.Damage == 0, "Field Hospital: healed at the end of the boss's turn too");
        }
    }

    // Mutation: each minion entering the player's side, played or summoned, gains exactly one keyword it lacks; the boss's do not.
    private static void Mutation()
    {
        foreach (Game game in Both(RemixTreasures.Mutation))
        {
            var p = game.Player1;
            var raider = Summon(p, "CS2_168");
            var yeti = (Minion)Play(game, p, "CS2_182");
            Check(KeywordCount(raider) == 1 && KeywordCount(yeti) == 1, "Mutation: one keyword each");
            var enemy = Summon(game.Player2, "CS2_168");
            Check(KeywordCount(enemy) == 0, "Mutation: not the boss's");
            var seen = new HashSet<GameTag>();
            for (int i = 0; i < 4; i++)
            {
                var m = Summon(p, "CS2_168");
                seen.Add(Keywords.First(tag => m[tag] != 0));
                Check(KeywordCount(m) == 1, "Mutation: one keyword");
            }
            Check(seen.Count > 1, "Mutation: the keyword is drawn at random");
        }
    }

    // Evolution: a minion the player plays becomes a random minion that costs (1) more; a summon does not; the boss's do not.
    private static void Evolution()
    {
        foreach (Game game in Both(RemixTreasures.Evolution))
        {
            var p = game.Player1;
            Play(game, p, "CS2_168");
            var evolved = p.BoardZone.Last();
            Check(evolved.Card.Id != "CS2_168" && evolved.Card.Cost == 2 && evolved.Card.Type == CardType.MINION, "Evolution: a 2-Cost minion (" + evolved.Card.Id + ")");
            var summoned = Summon(p, "CS2_168");
            Check(summoned.Card.Id == "CS2_168", "Evolution: a summon stays");
            End(game);
            Play(game, game.Player2, "CS2_168");
            Check(game.Player2.BoardZone.Last().Card.Id == "CS2_168", "Evolution: not the boss's");
        }
    }

    // Hand Roulette: at the start of the player's turn one card in hand becomes a card costing (1) to (3) more that keeps the old
    // Cost; at the start of the boss's turn nothing happens.
    private static void Roulette()
    {
        foreach (Game game in Both(RemixTreasures.Roulette))
        {
            var p = game.Player1;
            End(game);
            Check(game.Player2.HandZone.All(c => c.Card.Id == "CS2_120"), "Roulette: not the boss's hand");
            for (int turn = 0; turn < 3; turn++)
            {
                var before = p.HandZone.ToDictionary(c => c.Id, c => (c.Card.Id, c.Card.Cost, c.Cost));
                End(game);
                var changed = p.HandZone.Where(c => before.ContainsKey(c.Id) && before[c.Id].Item1 != c.Card.Id).ToList();
                Check(changed.Count == 1, "Roulette: one card changed (" + string.Join(",", p.HandZone.Select(c => c.Card.Id)) + ")");
                var card = changed[0]; var was = before[card.Id];
                Check(card.Card.Cost > was.Item2 && card.Card.Cost <= was.Item2 + RemixTreasures.RouletteSpread && card.Cost == 4,
                    "Roulette: (1) to (3) dearer than " + was.Item1 + ", and it still costs (4) (" + card.Card.Id + " " + card.Cost + ")");
                Check(Cards.RandomPool(game, PoolDestination.Hand).ClassAndNeutral(CardClass.MAGE).Contains(card.Card), "Roulette: the player's class or neutral");
                End(game);
            }
        }
    }

    // Chaotic Power: at the start of each of the player's turns the Hero Power becomes another class's basic power; the boss's
    // stays.
    private static void ChaosPower()
    {
        var basics = RemixTreasures.PowerClasses.Select(BasicHeroPowerRules.PowerId).ToHashSet();
        foreach (Game game in Both(RemixTreasures.ChaosPower))
        {
            var p = game.Player1;
            string bossPower = game.Player2.Hero.HeroPower.Card.Id;
            var seen = new List<string>();
            for (int turn = 0; turn < 4; turn++)
            {
                Pass(game);
                string power = p.Hero.HeroPower.Card.Id;
                Check(basics.Contains(power) && (seen.Count == 0 || seen.Last() != power), "Chaotic Power: another class's basic power (" + power + ")");
                seen.Add(power);
                Check(game.Player2.Hero.HeroPower.Card.Id == bossPower, "Chaotic Power: not the boss's");
            }
            p.BaseMana = 10; p.UsedMana = 0;
            var use = p.Options().FirstOrDefault(t => t.PlayerTaskType == PlayerTaskType.HERO_POWER);
            Check(use != null && game.Process(use), "Chaotic Power: the new power is usable (" + p.Hero.HeroPower.Card.Id + ")");
        }
    }

    // Arcane Rain (remix 8.52): at the end of the player's turn one random spell that costs as much as their Mana Crystals is cast
    // (the nearest lower Cost there is, when none costs that); at the end of the boss's turn nothing is.
    private static void ArcaneRain()
    {
        foreach (Game game in Both(RemixTreasures.ArcaneRain))
        {
            var p = game.Player1;
            // remix 8.30: its enchantment is its own, never Rewind's (GILA_911e restarts the fight when its holder dies).
            Check(p.AppliedEnchantments.Any(e => e.Card.Id == "TRLA_128e") && p.AppliedEnchantments.All(e => e.Card.Id != "GILA_911e"),
                "Arcane Rain: its own enchantment, not Rewind's");
            for (int round = 0; round < 3; round++)
            {
                p.BaseMana = 3 + round;
                var before = p.GraveyardZone.Where(c => c is Spell).Concat(p.SecretZone).Select(c => c.Id).ToList();
                End(game);
                var cast = p.GraveyardZone.Where(c => c is Spell).Concat(p.SecretZone).ToList();
                Check(cast.Count == before.Count + 1, "Arcane Rain: one spell cast (" + string.Join(",", cast.Select(c => c.Card.Id)) + ")");
                Check(cast.Single(c => !before.Contains(c.Id)).Card.Cost == 3 + round, "Arcane Rain: exactly the player's Mana Crystals");
                int bossSpells = game.Player2.GraveyardZone.Count(c => c is Spell);
                if (game.State != State.RUNNING) break;
                End(game);
                Check(game.Player2.GraveyardZone.Count(c => c is Spell) == bossSpells, "Arcane Rain: not on the boss's turn");
                if (game.State != State.RUNNING) break;
            }
        }
    }

    // No spell in the pool costs (20): the dearest one below is cast.
    private static void ArcaneRainNearestLower()
    {
        var game = Fight(RemixTreasures.ArcaneRain); var p = game.Player1;
        int dearest = Cards.RandomPool(game, PoolDestination.Other).All.Where(c => c.Type == CardType.SPELL && !c.IsQuest && c.Cost <= 20).Max(c => c.Cost);
        p.BaseMana = 20;
        End(game);
        var cast = p.GraveyardZone.Where(c => c is Spell).Concat(p.SecretZone).ToList();
        Check(dearest < 20 && cast.Any(c => c.Card.Cost == dearest), "Arcane Rain: the nearest lower Cost (" + dearest + ", "
            + string.Join(",", cast.Select(c => c.Card.Id)) + ")");
    }

    // remix 8.44 (the user): Arcane Rain's cast aims by intent (AutoCastIntent, AutoPlayRules.Play targetByIntent): a harmful
    // spell (damage, destroy, silence, freeze, transform, steal) at an enemy, a helpful one (buff, keyword, heal) at a friend,
    // the plain random target only when that side has none. Every other automatic cast stays fully random.
    private static void ArcaneRainTargets()
    {
        Check(AutoCastIntent.Of(Cards.FromId("CS2_029")) == AutoCastIntent.Enemy && AutoCastIntent.Of(Cards.FromId("CS2_024")) == AutoCastIntent.Enemy
            && AutoCastIntent.Of(Cards.FromId("CS2_022")) == AutoCastIntent.Enemy && AutoCastIntent.Of(Cards.FromId("EX1_332")) == AutoCastIntent.Enemy
            && AutoCastIntent.Of(Cards.FromId("CS2_076")) == AutoCastIntent.Enemy,
            "Arcane Rain targets: Fireball, Frostbolt, Polymorph, Silence and Assassinate are harmful");
        Check(AutoCastIntent.Of(Cards.FromId("CS2_004")) == AutoCastIntent.Friendly && AutoCastIntent.Of(Cards.FromId("CS2_089")) == AutoCastIntent.Friendly
            && AutoCastIntent.Of(Cards.FromId("CS2_087")) == AutoCastIntent.Friendly,
            "Arcane Rain targets: Power Word: Shield, Holy Light and Blessing of Might are helpful");
        Check(AutoCastIntent.Of(Cards.FromId("CS2_023")) == AutoCastIntent.None, "Arcane Rain targets: Arcane Intellect has no side");

        // Who the cast hit, over 24 seeds: a board of two friendly and two enemy War Golems (7/7: nothing dies).
        List<int> Sides(string spell, bool intent, bool enemies = true)
        {
            var sides = new List<int>();
            for (int seed = 1; seed <= 24; seed++)
            {
                var game = new Game(new GameConfig {
                    StartPlayer = 1, Player1HeroClass = CardClass.MAGE, Player2HeroClass = CardClass.SHAMAN,
                    Player1Deck = Enumerable.Repeat("CS2_182", 20).Select(Cards.FromId).ToList(),
                    Player2Deck = Enumerable.Repeat("CS2_120", 20).Select(Cards.FromId).ToList(),
                    Shuffle = false, SkipMulligan = true, History = false, RandomSeed = seed, SkipCoin = true });
                game.StartGame();
                var p = game.Player1;
                Summon(p, "CS2_186"); Summon(p, "CS2_186");
                if (enemies) { Summon(game.Player2, "CS2_186"); Summon(game.Player2, "CS2_186"); }
                var cast = Entity.FromCard(p, Cards.FromId(spell));
                AutoPlayRules.Play(cast, p.Hero, targetByIntent: intent);
                var target = cast.CardTarget > 0 && game.IdEntityDic.TryGetValue(cast.CardTarget, out var t) ? t as ICharacter : null;
                sides.Add(target == null ? 0 : target.Controller == p ? AutoCastIntent.Friendly : AutoCastIntent.Enemy);
            }
            return sides;
        }
        Check(Sides("CS2_029", true).All(s => s == AutoCastIntent.Enemy), "Arcane Rain targets: Fireball always hits an enemy");
        Check(Sides("CS2_022", true).All(s => s == AutoCastIntent.Enemy), "Arcane Rain targets: Polymorph always hits an enemy minion");
        Check(Sides("CS2_004", true).All(s => s == AutoCastIntent.Friendly), "Arcane Rain targets: Power Word: Shield always goes on a friend");
        Check(Sides("CS2_089", true).All(s => s == AutoCastIntent.Friendly), "Arcane Rain targets: Holy Light always heals a friend");
        Check(Sides("CS2_072", true, enemies: false).All(s => s == AutoCastIntent.Friendly),
            "Arcane Rain targets: Backstab with no enemy minion falls back to the random legal target (a friend)");
        var plain = Sides("CS2_004", false);
        Check(plain.Contains(AutoCastIntent.Enemy) && plain.Contains(AutoCastIntent.Friendly),
            "Arcane Rain targets: another random cast (no intent) stays fully random");
    }

    // remix 9.21, Grave Echoes: a summoned Deathrattle minion's Deathrattle triggers; a played one's does not; five a turn;
    // the boss's never.
    private static void GraveEchoes()
    {
        foreach (Game game in Both(RemixTreasures.GraveEchoes))
        {
            var p = game.Player1;
            int hand = p.HandZone.Count;
            Summon(p, "EX1_096");
            Check(p.HandZone.Count == hand + 1, "Grave Echoes: a summoned Loot Hoarder draws a card");
            hand = p.HandZone.Count;
            int deck = p.DeckZone.Count;
            Play(game, p, "EX1_096");
            Check(p.DeckZone.Count == deck, "Grave Echoes: a played Loot Hoarder draws nothing");
            for (int i = 0; i < 4; i++) Summon(p, "EX1_096");
            deck = p.DeckZone.Count;
            Summon(p, "EX1_096");
            Check(p.DeckZone.Count == deck, "Grave Echoes: five a turn, the sixth summon draws nothing");
            End(game);
            var boss = game.Player2;
            int bossDeck = boss.DeckZone.Count;
            Summon(boss, "EX1_096");
            Check(boss.DeckZone.Count == bossDeck, "Grave Echoes: not the boss's");
        }
    }

    // War Echoes: a summoned Battlecry minion's Battlecry triggers (random legal target, never itself; none to target, nothing
    // happens); a played one's does not trigger again; at most five a turn, so Doubling Imps stop; the boss's never.
    private static void WarEchoes()
    {
        foreach (Game game in Both(RemixTreasures.WarEchoes))
        {
            var p = game.Player1;
            var first = Summon(p, "EX1_019");
            Check(first.AttackDamage == 3 && first.Health == 2, "War Echoes: nothing else to buff, nothing happens");
            var second = Summon(p, "EX1_019");
            Check(first.AttackDamage == 4 && first.Health == 3 && second.AttackDamage == 3, "War Echoes: the second Cleric's echo buffs the first");
            Play(game, p, "EX1_019", first);
            Check(first.AttackDamage == 5, "War Echoes: a played Battlecry once");
            End(game);
            var bossFirst = Summon(game.Player2, "EX1_019");
            Summon(game.Player2, "EX1_019");
            Check(bossFirst.AttackDamage == 3, "War Echoes: not the boss's");
        }

        // Doubling Imps: each summoned Imp summons a copy, five echoes a turn, then they stop.
        foreach (Game game in Both(RemixTreasures.WarEchoes))
        {
            var p = game.Player1;
            Summon(p, "BOT_224");
            Check(p.BoardZone.Count == 6, "War Echoes: one Imp and five echoed copies (" + p.BoardZone.Count + ")");
            Pass(game);
            Summon(p, "BOT_224");
            Check(p.BoardZone.Count == 7, "War Echoes: echoes again the next turn, the board fills and stops");
        }

        // A Reborn Battlecry minion echoes as it comes back.
        foreach (Game game in Both(RemixTreasures.WarEchoes, RemixTreasures.Rebirth))
        {
            var p = game.Player1;
            var yeti = Summon(p, "CS2_182");
            var cleric = (Minion)Play(game, p, "EX1_019", yeti);
            Check(cleric[GameTag.REBORN] == 1 && yeti.AttackDamage == 5, "War Echoes + Rebirth: a Reborn Cleric");
            Kill(game, cleric);
            Check(p.BoardZone.Count(m => m.Card.Id == "EX1_019") == 1 && yeti.AttackDamage == 6, "War Echoes: the Reborn Cleric's Battlecry triggers");
        }
    }

    // Relics together end, each keeping its limits.
    private static void Combos()
    {
        // War Echoes and Everlasting Devotion: the copies are summons, so they echo; Doubling Imps still stop at five echoes.
        foreach (Game game in Both(RemixTreasures.WarEchoes, "TRLA_804"))
        {
            var p = game.Player1;
            Summon(p, "BOT_224");
            Check(p.BoardZone.Count == 7 && p.BoardZone.All(m => m.Card.Id == "BOT_224"), "War Echoes + Devotion: a full board of Imps");
        }

        // remix 8.95: Call of Legends and War Echoes, in both orders: the Legendary's Battlecry triggers, once, and the summoned minion's
        // own does not.
        int cries = 0, plain = 0;
        foreach (string[] pair in new[] { new[] { RemixTreasures.Legends, RemixTreasures.WarEchoes }, new[] { RemixTreasures.WarEchoes, RemixTreasures.Legends } })
            foreach (string token in new[] { "CS2_101t", "EX1_019" })
                for (int n = 0; n < 3; n++)
                    foreach (Game game in Both(pair))
                    {
                        var p = game.Player1;
                        for (int i = 0; i < 4; i++)
                        {
                            int echo = p.AppliedEnchantments.Single(e => e.Card.Id == "TRLA_801e2").Id, from = game.PowerHistory.Full.Count;
                            for (int skip = 0; skip < n; skip++) game.Random.Next(100);
                            var m = Summon(p, token);
                            string was = m.Card.Id;
                            var blocks = game.PowerHistory.Full.Skip(from).OfType<SabberStoneCore.Kettle.PowerHistoryBlockStart>().ToList();
                            var change = game.PowerHistory.Full.Skip(from).OfType<SabberStoneCore.Kettle.PowerHistoryChangeEntity>().FirstOrDefault();
                            Check(change != null && change.CardId != token, "Legends + War Echoes: the summoned minion changes first");
                            bool cry = Cards.FromId(change.CardId).Tags.TryGetValue(GameTag.BATTLECRY, out int printed) && printed == 1;
                            int fired = blocks.Count(b => b.BlockType == BlockType.TRIGGER && b.Source == echo);
                            Check(cry ? fired >= 1 : fired == 0, "Legends + War Echoes: " + was + " echoes " + fired + " times, Battlecry " + cry);
                            if (cry) cries++; else plain++;
                            while (p.BoardZone.Count > 0) { p.BoardZone[0].Destroy(); game.DeathProcessingAndAuraUpdate(); if (game.State == State.COMPLETE || p.Choice != null) break; }
                            if (game.State == State.COMPLETE || p.Choice != null) break;
                            Pass(game);
                            if (game.State == State.COMPLETE || p.Choice != null) break;
                        }
                    }
        Check(cries >= 10 && plain >= 5, "Legends + War Echoes: both kinds of Legendary came (" + cries + ", " + plain + ")");

        // Call of Legends and War Echoes: the summoned minion is a Legendary first; nothing loops.
        foreach (Game game in Both(RemixTreasures.Legends, RemixTreasures.WarEchoes, "TRLA_804"))
        {
            var p = game.Player1;
            Summon(p, "BOT_224");
            Check(p.BoardZone.Count >= 1 && p.BoardZone.Count <= 7, "Legends + War Echoes + Devotion: the board stays legal");
        }

        // Battle Echo, War Echoes and Battle Totem: a played Tidehunter's Battlecry twice (totem), and the Cleric's echo.
        foreach (Game game in Both(RemixTreasures.BattleEcho, RemixTreasures.WarEchoes, "LOOTA_846"))
        {
            var p = game.Player1;
            var cleric = Summon(p, "EX1_019");
            Play(game, p, "EX1_506");
            Check(p.BoardZone.Count(m => m.Card.Id == "EX1_506a") == 2, "Battle Echo + Totem: two Scouts");
            Check(p.BoardZone.Sum(m => m.AttackDamage) == 3 + 2 + 1 + 1 + 1, "Battle Echo: one Cleric echo (+1)");
        }

        // Mutation, Vanguard and Evolution: an evolved minion keeps the aura and gains a keyword on entering.
        foreach (Game game in Both(RemixTreasures.Mutation, RemixTreasures.Vanguard, RemixTreasures.Evolution))
        {
            var p = game.Player1;
            Play(game, p, "CS2_168");
            var m = p.BoardZone.Last();
            Check(m.Card.Cost == 2 && m.IsRush && m.AttackDamage == m.Card.ATK + 1, "Mutation + Vanguard + Evolution: an evolved 2-Cost with the aura");
        }

        // Field Hospital, Overtime and Arcane Rain: Overtime doubles the minions' end of turn only (remix 9.2).
        foreach (Game game in Both(RemixTreasures.FieldHospital, RemixTreasures.ArcaneRain, "GILA_911"))
        {
            var p = game.Player1;
            p.BaseMana = 2;
            int before = p.GraveyardZone.Count(c => c is Spell) + p.SecretZone.Count;
            End(game);
            if (game.State == State.RUNNING)
                Check(p.GraveyardZone.Count(c => c is Spell) + p.SecretZone.Count == before + 1, "Arcane Rain + Overtime: one spell");
        }
    }

    private static readonly string[] BattlecryDeck = {
        "EX1_019", "EX1_019", "CS2_189", "CS2_189", "EX1_506", "EX1_506", "BOT_224", "BOT_224", "CS2_182", "CS2_182",
        "CS2_168", "CS2_168", "CS2_120", "CS2_120", "CS2_008", "CS2_008", "CS2_029", "CS2_029", "EX1_015", "EX1_015",
        "CS2_188", "CS2_188", "EX1_597", "EX1_597", "CS2_024", "CS2_024", "FP1_002", "FP1_002", "EX1_562", "CS2_231" };

    // Random games with the twelve relics at once (and with each half), a snapshot round trip every other turn, every move a legal
    // answer to the game's pending decision: they end, and nothing throws.
    private static void RandomGames()
    {
        var all = RemixTreasures.RelicIds.ToArray();
        var loadouts = new[] { all, all.Take(6).ToArray(), all.Skip(6).ToArray(), all.Concat(RemixTreasures.Ids).ToArray() };
        for (int l = 0; l < loadouts.Length; l++)
            for (int seed = 1; seed <= 3; seed++)
            {
                var config = new GameConfig {
                    StartPlayer = 1 + seed % 2, Player1HeroClass = (CardClass)(2 + (seed + l) % 9), Player2HeroClass = CardClass.SHAMAN,
                    Player1Deck = BattlecryDeck.Select(Cards.FromId).ToList(), Player2Deck = BattlecryDeck.Select(Cards.FromId).ToList(),
                    Shuffle = true, SkipMulligan = true, History = true, RandomSeed = seed * 211 + l, SkipCoin = false,
                    Player1Loadout = loadouts[l], FormatType = FormatType.FT_WILD,
                };
                if (config.Player1HeroClass == CardClass.DEATHKNIGHT || (int)config.Player1HeroClass > 10) config.Player1HeroClass = CardClass.MAGE;
                var game = new Game(config);
                game.StartGame();
                var rng = new Random(seed * 31 + l);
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
                catch (Exception e) when (!e.Message.StartsWith("remix relics:", StringComparison.Ordinal))
                {
                    throw new Exception("remix relics: " + label + ": turn " + game.Turn + " threw " + e, e);
                }
            }
    }
}
