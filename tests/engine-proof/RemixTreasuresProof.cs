using System.Linq;
using SabberStoneCore.CardSets.Client.Adventures.DungeonRun;
using SabberStoneCore.Config;
using SabberStoneCore.Enums;
using SabberStoneCore.Model;
using SabberStoneCore.Model.Entities;
using SabberStoneCore.Actions;
using static Core2026Proof;

// The SoloStone remix's own multiplier treasures (RemixTreasures, remix/treasures/remix-treasures.md): each resolves as Start
// of Game from the loadout, keeps working after a snapshot, changes only its owner's game, and two of them together end.
internal static class RemixTreasuresProof
{
    private static void Check(bool value, string message) => Core2026Proof.Check(value, "remix treasures: " + message);

    private static Game Fight(params string[] loadout)
    {
        var config = new GameConfig {
            StartPlayer = 1, Player1HeroClass = CardClass.MAGE, Player2HeroCard = Cards.FromId("LOOTA_BOSS_42h"), Player2HeroClass = CardClass.SHAMAN,
            Player1Deck = Enumerable.Repeat("CS2_182", 20).Select(Cards.FromId).ToList(),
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

    private static int Copies(Game game) =>
        game.Player1.BoardZone.Count(m => m[GameTag.DISPLAYED_CREATOR] == game.Player1.AppliedEnchantments.First(e => e.Card.Id == "TRLA_805e").Id);

    [GroupProof("remix-treasures")]
    internal static void Run()
    {
        foreach (string id in RemixTreasures.Ids)
            Check(Cards.FromId(id).Implemented && StartOfGameRules.HasEffect(Cards.FromId(id)), id + ": a passive treasure the loadout accepts");

        // Wondrous Wisdomball: the first spell of each of the player's turns is cast twice, on the same target; the second
        // spell of a turn is not; an unused charge does not pile up; the boss's spells are not doubled.
        foreach (Game ball in Both("DALA_740"))
        {
            var boss = ball.Player2.Hero;
            Play(ball, ball.Player1, "CS2_008", boss);
            Check(boss.Damage == 2, "Wisdomball: the first spell twice (" + boss.Damage + ")");
            Play(ball, ball.Player1, "CS2_008", boss);
            Check(boss.Damage == 3, "Wisdomball: the second spell once");
            End(ball);
            Play(ball, ball.Player2, "CS2_008", ball.Player1.Hero);
            Check(ball.Player1.Hero.Damage == 1, "Wisdomball: the boss's spell once");
            End(ball);
            Check(ball.Player1.AppliedEnchantments.Count(e => e.Card.Id == "DALA_740e3") == 1, "Wisdomball: one charge a turn");
            Pass(ball);
            Check(ball.Player1.AppliedEnchantments.Count(e => e.Card.Id == "DALA_740e3") == 1, "Wisdomball: an unused charge is replaced, not added");
            Play(ball, ball.Player1, "CS2_008", boss);
            Check(boss.Damage == 5, "Wisdomball: twice again on a later turn, not three times (" + boss.Damage + ")");
        }
        Game plainSpell = Fight();
        Play(plainSpell, plainSpell.Player1, "CS2_008", plainSpell.Player2.Hero);
        Check(plainSpell.Player2.Hero.Damage == 1, "no treasure, a spell once");

        // Rewind: the player's end-of-turn effects trigger twice; the boss's do not.
        foreach (Game rewind in Both("GILA_911"))
        {
            var master = Summon(rewind.Player1, "EX1_597");
            End(rewind);
            Check(rewind.Player1.BoardZone.Count(m => m.Card.Id == "EX1_598") == 2 && master.Damage == 2, "Rewind: Imp Master twice");
            Summon(rewind.Player2, "EX1_597");
            End(rewind);
            Check(rewind.Player2.BoardZone.Count(m => m.Card.Id == "EX1_598") == 1, "Rewind: the boss's once");
        }

        // Everlasting Devotion: each summon gets a copy next to it, two a turn; copies are not copied; the boss's are not.
        foreach (Game devotion in Both("TRLA_804"))
        {
            var board = devotion.Player1.BoardZone;
            var yeti = (Minion)Play(devotion, devotion.Player1, "CS2_182");
            Check(board.Count == 2 && board[1].Card.Id == "CS2_182" && board[1] != yeti && Copies(devotion) == 1, "Devotion: a copy beside it");
            Play(devotion, devotion.Player1, "CS2_182");
            Check(board.Count == 4 && Copies(devotion) == 2, "Devotion: a second copy");
            Play(devotion, devotion.Player1, "CS2_182");
            Check(board.Count == 5 && Copies(devotion) == 2, "Devotion: two a turn");
            End(devotion);
            Summon(devotion.Player2, "CS2_120");
            Check(devotion.Player2.BoardZone.Count == 1, "Devotion: the boss's summons are not copied");
            End(devotion);
            Play(devotion, devotion.Player1, "CS2_168");
            Check(board.Count == 7 && Copies(devotion) == 3, "Devotion: copies again the next turn");
        }

        // Favor of the Gods: a lasting buff to a friendly minion also buffs the player's other minions of its type, not other
        // types, not the boss's, and not a buff for this turn. At most 20 spreads a turn.
        foreach (Game favor in Both("TRLA_802"))
        {
            var p = favor.Player1;
            var a = Summon(p, "CS2_168"); var b = Summon(p, "EX1_506a"); var yeti = Summon(p, "CS2_182");
            var enemy = Summon(favor.Player2, "CS2_168");
            var cleric = (Minion)Play(favor, p, "EX1_019", a);
            Check(a.AttackDamage == 3 && a.Health == 2 && b.AttackDamage == 2 && b.Health == 2, "Favor: +1/+1 to the murloc and its kin");
            Check(yeti.AttackDamage == 4 && yeti.Health == 5 && cleric.AttackDamage == 3 && enemy.AttackDamage == 2 && enemy.Health == 1,
                "Favor: other types and the boss's untouched");
            Play(favor, p, "CS2_188", a);
            Check(a.AttackDamage == 5 && b.AttackDamage == 2, "Favor: a buff for this turn does not spread");
            Pass(favor);
            for (int i = 0; i < 22; i++) Play(favor, p, "CS2_092", a);
            Check(a.AttackDamage == 3 + 88 && b.AttackDamage == 2 + 80, "Favor: 20 spreads a turn (" + b.AttackDamage + ")");
            Pass(favor);
            Play(favor, p, "CS2_092", a);
            Check(b.AttackDamage == 2 + 84, "Favor: spreads again the next turn");
        }

        // Windfall Blessing: the player's 1-Cost minions have +2/+2; 2-Cost ones and the boss's do not.
        foreach (Game windfall in Both("TRLA_809"))
        {
            var raider = Summon(windfall.Player1, "CS2_168");
            var hunter = (Minion)Play(windfall, windfall.Player1, "EX1_506");
            var scout = windfall.Player1.BoardZone.First(m => m.Card.Id == "EX1_506a");
            var enemy = Summon(windfall.Player2, "CS2_168");
            Check(raider.AttackDamage == 4 && raider.Health == 3 && scout.AttackDamage == 3 && scout.Health == 3, "Windfall: +2/+2 to 1-Cost minions");
            Check(hunter.AttackDamage == 2 && hunter.Health == 1 && enemy.AttackDamage == 2, "Windfall: not 2-Cost minions, not the boss's");
        }

        // Sacred Ritual: the player's spells deal double damage, after Spell Damage; the boss's do not.
        foreach (Game ritual in Both("TRLA_801"))
        {
            Play(ritual, ritual.Player1, "CS2_008", ritual.Player2.Hero);
            Check(ritual.Player2.Hero.Damage == 2, "Sacred Ritual: Moonfire deals 2");
            End(ritual);
            Play(ritual, ritual.Player2, "CS2_008", ritual.Player1.Hero);
            Check(ritual.Player1.Hero.Damage == 1, "Sacred Ritual: the boss's Moonfire deals 1");
        }
        Game robe = Fight("TRLA_801", "LOOTA_825");
        Play(robe, robe.Player1, "CS2_008", robe.Player2.Hero);
        Check(robe.Player2.Hero.Damage == 8, "Sacred Ritual and Robe of the Magi: (1 + 3) x 2");

        Combos();
        System.Console.WriteLine("PASS remix treasures: " + RemixTreasures.Ids.Count + " treasures and their combinations");
    }

    // Two multipliers together end, and each keeps its own limit.
    private static void Combos()
    {
        // Battle Totem and Everlasting Devotion: the Tidehunter's Battlecry twice, two copies, then nothing more.
        foreach (Game game in Both("LOOTA_846", "TRLA_804"))
        {
            Play(game, game.Player1, "EX1_506");
            var board = game.Player1.BoardZone;
            Check(board.Count(m => m.Card.Id == "EX1_506a") + board.Count(m => m.Card.Id == "EX1_506") == 5 && Copies(game) == 2,
                "Battle Totem + Devotion: Tidehunter, two Scouts and two copies (" + board.Count + ")");
        }

        // Totem of the Dead and Everlasting Devotion: the Creeper is copied, its Deathrattle runs twice, one Spider is copied.
        foreach (Game game in Both("LOOTA_845", "TRLA_804"))
        {
            var creeper = Summon(game.Player1, "FP1_002");
            Kill(game, creeper);
            var board = game.Player1.BoardZone;
            Check(board.Count(m => m.Card.Id == "FP1_002") == 1 && board.Count(m => m.Card.Id == "FP1_002t") == 5 && Copies(game) == 2,
                "Totem of the Dead + Devotion: one Creeper copy and five Spiders (" + string.Join(",", board.Select(m => m.Card.Id)) + ")");
        }

        // Rewind and Everlasting Devotion: two Imp Masters each summon twice at the end of the turn; the board fills and stops.
        foreach (Game game in Both("GILA_911", "TRLA_804"))
        {
            Summon(game.Player1, "EX1_597");
            End(game);
            var board = game.Player1.BoardZone;
            Check(board.Count == 7 && board.Count(m => m.Card.Id == "EX1_597") == 2 && Copies(game) == 2,
                "Rewind + Devotion: a full board (" + string.Join(",", board.Select(m => m.Card.Id)) + ")");
        }

        // Wondrous Wisdomball and Sacred Ritual: Moonfire twice, each doubled.
        Game spells = Fight("DALA_740", "TRLA_801");
        Play(spells, spells.Player1, "CS2_008", spells.Player2.Hero);
        Check(spells.Player2.Hero.Damage == 4, "Wisdomball + Sacred Ritual: 2 x 2");

        // Favor of the Gods, Everlasting Devotion and Windfall Blessing: the copy shares the buff, and the copy's arrival
        // spreads nothing (a summon is not a buff).
        foreach (Game game in Both("TRLA_802", "TRLA_804", "TRLA_809"))
        {
            var p = game.Player1;
            var raider = Summon(p, "CS2_168");
            var copy = p.BoardZone.First(m => m != raider && m.Card.Id == "CS2_168");
            Check(raider.AttackDamage == 4 && copy.AttackDamage == 4, "Favor + Devotion + Windfall: both 4/3");
            Play(game, p, "EX1_019", raider);
            Check(raider.AttackDamage == 5 && raider.Health == 4 && copy.AttackDamage == 5 && copy.Health == 4,
                "Favor + Devotion + Windfall: the Cleric's +1/+1 spreads to the copy once");
        }
    }
}
