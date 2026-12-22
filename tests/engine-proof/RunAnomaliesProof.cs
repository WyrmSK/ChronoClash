using System;
using System.Collections.Generic;
using System.Linq;
using SabberStoneCore.CardSets.Client.Adventures;
using SabberStoneCore.Config;
using SabberStoneCore.Enums;
using SabberStoneCore.Model;
using SabberStoneCore.Model.Entities;
using static Core2026Proof;

// The remix's run anomalies (Dalaran Heist's and Tombs of Terror's, RunAnomalies): one rule for the whole match that
// applies to BOTH players. Each anomaly gets one match on the engine, played as it starts and after a snapshot round trip,
// and each check looks at Player 1 and at Player 2.
internal static class RunAnomaliesProof
{
    private static void Check(bool value, string message) => Core2026Proof.Check(value, "run anomalies: " + message);

    private static readonly string[] Yetis = Enumerable.Repeat("CS2_182", 30).ToArray();
    private static readonly string[] Crocs = Enumerable.Repeat("CS2_120", 30).ToArray();

    private static Game Fight(string anomaly, string[] p1 = null, string[] p2 = null, int seed = 11)
    {
        var config = new GameConfig {
            StartPlayer = 1, Player1HeroClass = CardClass.MAGE, Player2HeroClass = CardClass.WARRIOR,
            Player1Deck = (p1 ?? Yetis).Select(Cards.FromId).ToList(), Player2Deck = (p2 ?? Yetis).Select(Cards.FromId).ToList(),
            Shuffle = false, SkipMulligan = true, History = true, RandomSeed = seed, SkipCoin = true,
        };
        if (anomaly != null) RunAnomalies.Apply(config, anomaly);
        var game = new Game(config);
        game.StartGame();
        return game;
    }

    // The scenario on the match as started and on the same match after a snapshot round trip.
    private static void Both(string anomaly, Action<Game> scenario, string[] p1 = null, string[] p2 = null, int seed = 11)
    {
        scenario(Fight(anomaly, p1, p2, seed));
        scenario(Game.LoadSnapshot(Fight(anomaly, p1, p2, seed).SaveSnapshot()));
    }

    private static Controller[] Players(Game game) => new[] { game.Player1, game.Player2 };

    private static bool Has(IEntity entity, string enchantment) => entity.AppliedEnchantments?.Any(e => e.Card.Id == enchantment) == true;

    private static IPlayable Added(Controller player, string id)
    {
        var card = Add(player, id);
        player.Game.DeathProcessingAndAuraUpdate();
        return card;
    }

    // Runs the turn action for Player 1, ends the turn and runs it for Player 2.
    private static void EachTurn(Game game, Action<Controller> action)
    {
        Check(game.CurrentPlayer == game.Player1, "Player 1 starts");
        action(game.Player1);
        End(game);
        action(game.Player2);
    }

    [GroupProof("run-anomalies-setup")]
    internal static void Setup()
    {
        Check(RunAnomalies.All.Count == 34 && RunAnomalies.All.Distinct().Count() == 34, "34 anomalies: " + RunAnomalies.All.Count);
        Check(RunAnomalies.RunLevel.All(RunAnomalies.IsAnomaly), "the run-level anomalies are anomalies");
        Check(!RunAnomalies.IsAnomaly("DALA_731") && !RunAnomalies.IsAnomaly(null), "a treasure is not an anomaly");
        bool refused = false;
        try { RunAnomalies.Apply(new GameConfig(), "DALA_731"); } catch (ArgumentException) { refused = true; }
        Check(refused, "Apply refuses a card that is not an anomaly");

        var config = new GameConfig { Player1Loadout = new[] { "LOOTA_804" } };
        RunAnomalies.Apply(config, "DALA_850");
        Check(config.Player1Loadout.SequenceEqual(new[] { "LOOTA_804", "DALA_850" }) && config.Player2Loadout.SequenceEqual(new[] { "DALA_850" }),
            "Apply keeps the loadout and adds the anomaly to both players");

        // Every anomaly: a known, implemented card that starts a match for both players and leaves one set-aside copy each.
        foreach (string id in RunAnomalies.All)
        {
            var card = Cards.FromId(id);
            Check(card != null && card.Implemented && card.ExcludeFromLegacyRandomPools, id + ": implemented, out of the random pools");
            foreach (Game game in new[] { Fight(id), Game.LoadSnapshot(Fight(id).SaveSnapshot()) })
                foreach (var p in Players(game))
                {
                    Check(p.SetasideZone.Count(e => e.Card.Id == id) == 1, id + ": one set-aside copy for " + p.Name);
                    var enchantment = Cards.All.FirstOrDefault(c => c.Id == id + "e");
                    if (enchantment != null && enchantment.Implemented && !RunAnomalies.RunLevel.Contains(id))
                        Check(Has(p, id + "e"), id + ": the player enchantment on " + p.Name);
                }
        }
    }

    [GroupProof("run-anomalies-dalaran")]
    internal static void Dalaran()
    {
        // Arcane: spells cost (2) less in both hands; minions do not.
        Both("DALA_850", g => {
            foreach (var p in Players(g))
                Check(Added(p, "CS2_029").Cost == 2 && p.HandZone.Where(c => c.Card.Id == "CS2_182").All(c => c.Cost == 4), "Arcane: " + p.Name);
        });
        var plain = Fight(null);
        Check(Added(plain.Player1, "CS2_029").Cost == 4, "no anomaly: Fireball costs (4)");

        // Summons: after a spell, its caster gets a random minion of the spell's Cost.
        Both("DALA_851", g => EachTurn(g, p => {
            int before = p.BoardZone.Count;
            Play(g, p, "CS2_023");
            Check(p.BoardZone.Count == before + 1 && p.BoardZone.Last().Card.Cost == 3, "Summons: a (3)-Cost minion for " + p.Name);
        }));

        // Crying: Battlecries trigger twice (Elven Archer hits the enemy hero for 2).
        Both("DALA_852", g => EachTurn(g, p => {
            Play(g, p, "CS2_189", p.Opponent.Hero);
            Check(p.Opponent.Hero.Damage == 2, "Crying: two Battlecries for " + p.Name);
        }));

        // Rattling: Deathrattles trigger twice (Loot Hoarder draws two cards).
        Both("DALA_853", g => {
            foreach (var p in Players(g))
            {
                int hand = p.HandZone.Count;
                Kill(g, Summon(p, "EX1_096"));
                Check(p.HandZone.Count == hand + 2, "Rattling: two draws for " + p.Name);
            }
        });

        // Nesting: a played minion gets "Deathrattle: summon a 1/1 copy"; the copy does not nest again.
        Both("DALA_854", g => EachTurn(g, p => {
            var yeti = (Minion)Play(g, p, "CS2_182");
            Check(Has(yeti, "DALA_854e2"), "Nesting: the played minion nests for " + p.Name);
            Kill(g, yeti);
            var copy = p.BoardZone.SingleOrDefault(m => m.Card.Id == "CS2_182");
            Check(copy != null && copy.AttackDamage == 1 && copy.Health == 1 && !Has(copy, "DALA_854e2"), "Nesting: a 1/1 copy for " + p.Name);
        }));

        // Refreshing: at the end of each player's turn, that player draws up to 5 cards.
        Both("DALA_855", g => {
            Check(g.Player1.HandZone.Count == 4, "Refreshing: Player 1 holds 4");
            End(g);
            Check(g.Player1.HandZone.Count == 5, "Refreshing: Player 1 draws to 5");
            var p2 = g.Player2;
            PlayEntity(g, p2, p2.HandZone[0]); PlayEntity(g, p2, p2.HandZone[0]);
            int deck = p2.DeckZone.Count;
            End(g);
            Check(p2.HandZone.Count == 5 && p2.DeckZone.Count == deck - 2, "Refreshing: Player 2 draws to 5");
        });

        // Wild Magic: every spell is cast once more (Arcane Intellect draws 4), and the copy is not copied again.
        Both("DALA_856", g => EachTurn(g, p => {
            var spell = Add(p, "CS2_023");
            int hand = p.HandZone.Count;
            PlayEntity(g, p, spell);
            Check(p.HandZone.Count == hand - 1 + 4, "Wild Magic: two casts for " + p.Name + ": " + (p.HandZone.Count - hand + 1));
        }));

        // Glittering: playing a card that cost (8) or more adds a Treasure; a cheaper card adds nothing.
        Both("DALA_857", g => EachTurn(g, p => {
            Play(g, p, "GAME_005");
            Check(!p.HandZone.Any(c => DungeonRunCards.ActiveTreasures.Contains(c.Card.Id)), "Glittering: nothing for The Coin");
            Play(g, p, "EX1_298");
            Check(p.HandZone.Count(c => DungeonRunCards.ActiveTreasures.Contains(c.Card.Id)) == 1, "Glittering: a Treasure for " + p.Name);
        }));

        // Fishy: over some turns, random Murlocs join both sides (and nothing else does).
        Both("DALA_858", g => {
            for (int i = 0; i < 24; i++) End(g);
            foreach (var p in Players(g))
                Check(p.BoardZone.Count > 0 && p.BoardZone.All(m => m.Card.IsRace(Race.MURLOC)), "Fishy: Murlocs for " + p.Name + ": " + p.BoardZone.Count);
        });
        var quiet = Fight(null);
        for (int i = 0; i < 24; i++) End(quiet);
        Check(quiet.Player1.BoardZone.Count == 0 && quiet.Player2.BoardZone.Count == 0, "no anomaly: no Murlocs");

        // Gorged: both players start with two extra cards and two extra Mana Crystals.
        Both("DALA_859", g => {
            var normal = Fight(null);
            for (int i = 0; i < 2; i++)
                Check(Players(g)[i].HandZone.Count == Players(normal)[i].HandZone.Count + 2
                    && Players(g)[i].BaseMana == Players(normal)[i].BaseMana + 2, "Gorged: two cards and crystals for Player " + (i + 1));
        });

        // Dragon Soul: the third spell of a turn summons a 5/5 Dragon, for each player.
        Both("DALA_860", g => EachTurn(g, p => {
            Play(g, p, "GAME_005"); Play(g, p, "GAME_005");
            Check(p.BoardZone.Count == 0, "Dragon Soul: nothing after two spells");
            Play(g, p, "GAME_005");
            Check(p.BoardZone.Count == 1 && p.BoardZone[0].Card.Id == "LOOT_209t", "Dragon Soul: a Dragon for " + p.Name);
        }));

        // Ogreish: minions sometimes attack the wrong enemy, on both sides; without the anomaly, never.
        Both("DALA_861", g => EachTurn(g, p => Check(WrongAttacks(g, p) > 0, "Ogreish: a wrong attack by " + p.Name)));
        var steady = Fight(null);
        EachTurn(steady, p => Check(WrongAttacks(steady, p) == 0, "no anomaly: no wrong attack"));

        // Reductive: at the end of each player's turn, their hand costs (1) less.
        Both("DALA_862", g => {
            var p1 = g.Player1.HandZone.ToList();
            End(g);
            Check(p1.All(c => c.Cost == 3) && g.Player2.HandZone.All(c => c.Cost == 4), "Reductive: Player 1's hand only");
            var p2 = g.Player2.HandZone.ToList();
            End(g);
            Check(p2.All(c => c.Cost == 3), "Reductive: Player 2's hand at its end of turn");
        });

        // Hallucinating: 10 Hallucinations in each deck.
        Both("DALA_863", g => {
            foreach (var p in Players(g))
                Check(p.DeckZone.Count(c => c.Card.Id == "UNG_856") == 10, "Hallucinating: 10 for " + p.Name);
        });
        Check(Cards.FromId("UNG_856").Implemented, "Hallucination is implemented");

        // Growing: minions gain +1/+1 at the end of their owner's turn.
        Both("DALA_864", g => {
            var a = Summon(g.Player1, "CS2_182"); var b = Summon(g.Player2, "CS2_182");
            End(g);
            Check(a.AttackDamage == 5 && a.Health == 6 && b.AttackDamage == 4, "Growing: Player 1's minion at its end of turn");
            End(g);
            Check(b.AttackDamage == 5 && b.Health == 6 && a.AttackDamage == 5, "Growing: Player 2's minion at its end of turn");
        });

        // Explosive: every summoned minion, on both sides, deals 1 damage to all minions when it dies.
        Both("DALA_865", g => {
            var a = Summon(g.Player1, "CS2_120"); var b = Summon(g.Player2, "CS2_120"); var c = Summon(g.Player2, "CS2_120");
            Check(Has(a, "DALA_865e2") && Has(b, "DALA_865e2"), "Explosive: both sides");
            Kill(g, a);
            Check(b.Damage == 1 && c.Damage == 1, "Explosive: Player 1's minion explodes");
            Kill(g, b);
            Check(c.Damage == 2, "Explosive: Player 2's minion explodes");
        });

        // Rejuvenating: at the start of each player's turn, their hero restores 2 Health.
        Both("DALA_866", g => {
            g.Player1.Hero.Damage = 5; g.Player2.Hero.Damage = 5;
            End(g);
            Check(g.Player2.Hero.Damage == 3 && g.Player1.Hero.Damage == 5, "Rejuvenating: Player 2 at its turn start");
            End(g);
            Check(g.Player1.Hero.Damage == 3, "Rejuvenating: Player 1 at its turn start");
        });

        // Infused: each summoned minion gets one of Taunt, Divine Shield, Rush or Windfury.
        Both("DALA_867", g => {
            foreach (var p in Players(g))
            {
                var m = Summon(p, "CS2_182");
                int keywords = (m.HasTaunt ? 1 : 0) + (m.HasDivineShield ? 1 : 0) + (m.IsRush ? 1 : 0) + (m.HasWindfury ? 1 : 0);
                Check(keywords == 1, "Infused: one keyword for " + p.Name);
            }
        });
        var bare = Summon(Fight(null).Player2, "CS2_182");
        Check(!bare.HasTaunt && !bare.HasDivineShield && !bare.IsRush && !bare.HasWindfury, "no anomaly: no keyword");
    }

    // Six 2/1 attackers aimed at the enemy hero, with three enemy minions as the possible wrong targets.
    private static int WrongAttacks(Game game, Controller p)
    {
        foreach (var m in game.Player1.BoardZone.Concat(game.Player2.BoardZone).ToList()) m.ToBeDestroyed = true;
        game.DeathProcessingAndAuraUpdate();
        for (int i = 0; i < 3; i++) Summon(p.Opponent, "CS2_120");
        int wrong = 0;
        for (int i = 0; i < 6; i++)
        {
            var raider = Summon(p, "CS2_168");
            int health = p.Opponent.Hero.Health;
            Attack(game, raider, p.Opponent.Hero);
            if (p.Opponent.Hero.Health == health) wrong++;
        }
        return wrong;
    }

    [GroupProof("run-anomalies-tombs")]
    internal static void Tombs()
    {
        // Loot-Filled: a played minion gives its player's opponent a Coin.
        Both("ULDA_702", g => EachTurn(g, p => {
            int coins = p.Opponent.HandZone.Count(c => c.Card.Id == "GAME_005");
            Play(g, p, "CS2_120");
            Check(p.Opponent.HandZone.Count(c => c.Card.Id == "GAME_005") == coins + 1, "Loot-Filled: a Coin for " + p.Opponent.Name);
        }));

        // Booms Away: a dying minion shuffles a Bomb into its owner's deck.
        Both("ULDA_705", g => {
            foreach (var p in Players(g))
            {
                Kill(g, Summon(p, "CS2_120"));
                Check(p.DeckZone.Count(c => c.Card.Id == "BOT_511t") == 1 && p.Opponent.DeckZone.Count(c => c.Card.Id == "BOT_511t") <= 1,
                    "Booms Away: a Bomb for " + p.Name);
            }
        });
        Check(Cards.FromId("BOT_511t").Implemented, "the Bomb is implemented");

        // No-Face: a hero is Immune while its player controls a minion.
        Both("ULDA_706", g => {
            foreach (var p in Players(g))
            {
                Check(!p.Hero.IsImmune, "No-Face: not Immune with an empty board, " + p.Name);
                var m = Summon(p, "CS2_120");
                Check(p.Hero.IsImmune && !p.Opponent.Hero.IsImmune, "No-Face: Immune with a minion, " + p.Name);
                Kill(g, m);
                Check(!p.Hero.IsImmune, "No-Face: Immune ends with the last minion, " + p.Name);
            }
        });

        // Eternal Army: a dying minion's copy goes into its owner's deck.
        Both("ULDA_707", g => {
            foreach (var p in Players(g))
            {
                int crocs = p.DeckZone.Count(c => c.Card.Id == "CS2_120");
                Kill(g, Summon(p, "CS2_120"));
                Check(p.DeckZone.Count(c => c.Card.Id == "CS2_120") == crocs + 1, "Eternal Army: a copy for " + p.Name);
            }
        });

        // Dizzying Blows: when a hero is damaged, its player's hand gets random Costs; the other hand does not.
        Both("ULDA_708", g => EachTurn(g, p => {
            Play(g, p, "CS2_029", p.Opponent.Hero);
            Check(p.Opponent.HandZone.All(c => c.AppliedEnchantments?.Count(e => e.Card.Id == "ULDA_708e2") == 1 && c.Cost >= 0 && c.Cost <= 10),
                "Dizzying Blows: " + p.Opponent.Name + "'s hand rolled once");
        }));

        // CHARGE! and Relentless: every minion, on both sides.
        Both("ULDA_710", g => { foreach (var p in Players(g)) Check(Summon(p, "CS2_120").HasCharge, "CHARGE!: " + p.Name); });
        Both("ULDA_711", g => { foreach (var p in Players(g)) Check(Summon(p, "CS2_120").HasWindfury, "Relentless: " + p.Name); });

        // Holograms: a played minion's 1/1 copy appears on the other side.
        Both("ULDA_712", g => EachTurn(g, p => {
            Play(g, p, "CS2_182");
            var copy = p.Opponent.BoardZone.LastOrDefault();
            Check(copy != null && copy.Card.Id == "CS2_182" && copy.AttackDamage == 1 && copy.Health == 1, "Holograms: a 1/1 for " + p.Opponent.Name);
        }));

        // Whirling Winds: 1 damage to all minions at the start of every turn.
        Both("ULDA_713", g => {
            var a = Summon(g.Player1, "CS2_182"); var b = Summon(g.Player2, "CS2_182");
            End(g);
            Check(a.Damage == 1 && b.Damage == 1, "Whirling Winds: Player 2's turn start");
            End(g);
            Check(a.Damage == 2 && b.Damage == 2, "Whirling Winds: Player 1's turn start");
        });

        // In the Face: heroes take double damage (Fireball hits a hero for 12), minions do not.
        Both("ULDA_714", g => EachTurn(g, p => {
            Play(g, p, "CS2_029", p.Opponent.Hero);
            Check(p.Opponent.Hero.Damage == 12, "In the Face: double damage to " + p.Opponent.Name + ": " + p.Opponent.Hero.Damage);
            var target = Summon(p.Opponent, "CS2_200");
            Play(g, p, "CS2_029", target);
            Check(target.Damage == 6, "In the Face: a minion takes normal damage");
        }));

        // Bountiful: both players start with 9 cards (Player 1 then draws its turn's card).
        Both("ULDA_715", g => Check(g.Player2.HandZone.Count == 9 && g.Player1.HandZone.Count == 10,
            "Bountiful: " + g.Player1.HandZone.Count + "/" + g.Player2.HandZone.Count));

        // Marin's Return: a Master Chest on each side; breaking the enemy's pays its breaker.
        Both("ULDA_719", g => {
            foreach (var p in Players(g))
                Check(p.BoardZone.Count == 1 && p.BoardZone[0].Card.Id == "LOOT_357l", "Marin's Return: a chest for " + p.Name);
            int hand = g.Player1.HandZone.Count;
            Kill(g, g.Player2.BoardZone[0]);
            Check(g.Player1.HandZone.Count == hand + 1 && g.Player1.HandZone.Last().Card.Id.StartsWith("LOOT_998"), "Marin's Return: the breaker's treasure");
        });

        // Battle Scars and Multiclassing: run rules; the match starts as it would without them.
        foreach (string id in RunAnomalies.RunLevel)
            Both(id, g => {
                var normal = Fight(null);
                for (int i = 0; i < 2; i++)
                    Check(Players(g)[i].HandZone.Count == Players(normal)[i].HandZone.Count && Players(g)[i].Hero.Health == Players(normal)[i].Hero.Health
                        && Players(g)[i].BaseMana == Players(normal)[i].BaseMana, id + ": no match effect");
            });

        // Aleatory: both decks shuffled together and split in half; every card stays and belongs to its new deck's player.
        Both("ULDA_721", g => {
            var p1 = g.Player1; var p2 = g.Player2;
            int total = p1.DeckZone.Count + p2.DeckZone.Count;
            Check(total == 30 + 30 - 4 - 4, "Aleatory: every card stays: " + total);
            Check(Math.Abs(p1.DeckZone.Count + 1 - p2.DeckZone.Count) <= 1, "Aleatory: half each: " + p1.DeckZone.Count + "/" + p2.DeckZone.Count);
            foreach (var p in Players(g))
            {
                Check(p.DeckZone.All(c => c.Controller == p && c[GameTag.CONTROLLER] == p.PlayerId), "Aleatory: the deck's player owns its cards");
                Check(p.DeckZone.Any(c => c.Card.Id == "CS2_182") && p.DeckZone.Any(c => c.Card.Id == "CS2_120"), "Aleatory: both decks mixed for " + p.Name);
            }
            End(g);
            Check(g.Player2.HandZone.Count == 5, "Aleatory: Player 2 draws from its new deck");
        }, Yetis, Crocs);

        // Spellshields: a player who casts a spell gains 2 Armor.
        Both("ULDA_724", g => EachTurn(g, p => {
            Play(g, p, "GAME_005");
            Check(p.Hero.Armor == 2, "Spellshields: 2 Armor for " + p.Name);
            Check(g.Player2.Hero.Armor == (p == g.Player1 ? 0 : 2), "Spellshields: the caster only");
        }));
    }
}
