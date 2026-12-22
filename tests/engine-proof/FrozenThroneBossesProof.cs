using System;
using System.Linq;
using SabberStoneCore.Enums;
using SabberStoneCore.Model;
using SabberStoneCore.Model.Entities;
using SabberStoneCore.Tasks.PlayerTasks;
using static Core2026Proof;

// Knights of the Frozen Throne mission bosses for the SoloStone remix run (remix/bosses/icc.md): one check per hero power and
// per boss card whose effect is not plain. The boss is player 2, the player a Mage with Chillwind Yetis; the boss deck is
// River Crocolisks.
internal static class FrozenThroneBossesProof
{
    private const string Yeti = "CS2_182", Wisp = "CS2_231", Fireball = "CS2_029", Axe = "CS2_106", Trap = "EX1_610";

    private static void Check(bool value, string message) => Core2026Proof.Check(value, "icc bosses: " + message);

    private static PlayerTask Power(Controller player, ICharacter target = null) =>
        player.Options().FirstOrDefault(t => t.PlayerTaskType == PlayerTaskType.HERO_POWER && t.Target?.Id == target?.Id);

    // A fight on the boss's turn, with 10 mana.
    private static Game Boss(string hero, string power, int seed = 11)
    {
        Game game = DungeonRunRound1Proof.Fight(hero, seed);
        Check(game.Player2.Hero.HeroPower.Card.Id == power, hero + ": its hero power " + power);
        End(game);
        Mana(game.Player2);
        return game;
    }

    private static void Mana(Controller player) { player.BaseMana = 10; player.UsedMana = 0; }

    private static void NextTurn(Game game) { End(game); Mana(game.CurrentPlayer); }

    private static void Use(Game game, ICharacter target = null)
    {
        var task = Power(game.Player2, target);
        Check(task != null && game.Process(task), "hero power accepted: " + game.Player2.Hero.HeroPower.Card.Id);
    }

    private static int Count(Controller player, string id) => player.BoardZone.Count(m => m.Card.Id == id);

    [GroupProof("icc-bosses")]
    internal static void Run()
    {
        Deathwhisper();
        LanaThel();
        Putricide();
        Sindragosa();
        LichKing();
        Marrowgar();
        Saurfang();
    }

    private static void Deathwhisper()
    {
        // Whisper of Death (0): every enemy minion drops to 1 Health; a 1-Health one is untouched, and with nothing to hit the
        // power cannot be used.
        Game game = Boss("ICCA10_009", "ICCA10_009p");
        Check(Power(game.Player2) == null, "Whisper of Death: no enemy minion above 1 Health, no option");
        var yeti = Summon(game.Player1, Yeti);
        var wisp = Summon(game.Player1, Wisp);
        Use(game);
        Check(yeti.Health == 1 && !yeti.ToBeDestroyed && wisp.Health == 1 && wisp.Damage == 0, "Whisper of Death: the Yeti at 1 Health, the Wisp untouched");
        Check(game.Player2.Hero.HeroPower.Cost == 0, "Whisper of Death costs 0");
    }

    private static void LanaThel()
    {
        // Vampiric Leech (2): Lifesteal, 3 damage. Sleeping Acolyte is a 0/10.
        Game game = Boss("ICCA05_001", "ICCA05_004p");
        game.Player2.Hero.Damage = 10;
        int before = game.Player1.Hero.Health;
        Use(game, game.Player1.Hero);
        Check(game.Player1.Hero.Health == before - 3 && game.Player2.Hero.Damage == 7, "Vampiric Leech: 3 damage, 3 Health back");
        Check(game.Player2.UsedMana == 2, "Vampiric Leech costs 2");
        var acolyte = Summon(game.Player2, "ICCA05_003");
        Check(acolyte.AttackDamage == 0 && acolyte.Health == 10, "Sleeping Acolyte: 0/10");
    }

    private static void Putricide()
    {
        // Mad Science (passive): Secrets cost (0) in both hands; other cards keep their cost. The power is not an option.
        Game game = Boss("ICCA07_001", "ICCA07_002p");
        var mine = Add(game.Player2, Trap);
        var theirs = Add(game.Player1, Trap);
        var other = Add(game.Player1, Fireball);
        game.DeathProcessingAndAuraUpdate();
        Check(mine.Cost == 0 && theirs.Cost == 0, "Mad Science: Secrets cost 0 for both players");
        Check(other.Cost == 4, "Mad Science: a non-Secret keeps its cost");
        Check(Power(game.Player2) == null, "Mad Science is passive");
    }

    private static void Sindragosa()
    {
        // Frost Breath: at 20 Health every enemy minion becomes a Block of Ice (0/7, Untouchable) and the power becomes the
        // 10 Health Frost Breath; at 10 Health the same, and then Ice Claw (2): 2 damage.
        Game game = DungeonRunRound1Proof.Fight("ICCA04_001");
        Check(game.Player2.Hero.HeroPower.Card.Id == "ICCA04_009p" && game.Player2.Hero.Health == 30, "Sindragosa: 30 Health, Frost Breath at 20");
        Summon(game.Player1, Yeti);
        Summon(game.Player1, Wisp);
        Play(game, game.Player1, Fireball, game.Player2.Hero);
        Check(game.Player1.BoardZone.Count == 2 && Count(game.Player1, Yeti) == 1, "Frost Breath: nothing at 24 Health");
        Play(game, game.Player1, Fireball, game.Player2.Hero);
        Check(game.Player2.Hero.Health == 18 && Count(game.Player1, "ICCA04_004") == 2, "Frost Breath at 20: both minions are Blocks of Ice");
        var block = game.Player1.BoardZone.First();
        Check(block.Untouchable && block.Health == 7 && block.AttackDamage == 0, "Block of Ice: 0/7, Untouchable");
        Check(game.Player2.Hero.HeroPower.Card.Id == "ICCA04_010p", "Frost Breath moves on to the 10 Health one");
        Summon(game.Player1, Yeti);
        Play(game, game.Player1, Fireball, game.Player2.Hero);
        Check(Count(game.Player1, Yeti) == 1, "Frost Breath at 10: nothing at 12 Health");
        Play(game, game.Player1, Fireball, game.Player2.Hero);
        Check(Count(game.Player1, Yeti) == 0 && Count(game.Player1, "ICCA04_004") == 3, "Frost Breath at 10: the new Yeti is a Block of Ice");
        Check(game.Player2.Hero.HeroPower.Card.Id == "ICCA04_011p", "then Ice Claw");
        End(game);
        Mana(game.Player2);
        int before = game.Player1.Hero.Health;
        Use(game, game.Player1.Hero);
        Check(game.Player1.Hero.Health == before - 2 && game.Player2.UsedMana == 2, "Ice Claw (2): 2 damage");

        // One hit across both marks goes straight to Ice Claw.
        Game jump = DungeonRunRound1Proof.Fight("ICCA04_001");
        jump.Player2.Hero.Damage = 15;
        Summon(jump.Player1, Yeti);
        Play(jump, jump.Player1, Fireball, jump.Player2.Hero);
        Check(jump.Player2.Hero.HeroPower.Card.Id == "ICCA04_011p" && Count(jump.Player1, "ICCA04_004") == 1, "a hit from 15 to 9: Blocks of Ice, then Ice Claw");

        // Unchained Magic (1): 3 damage to the enemy hero for each spell in their hand.
        Game magic = Boss("ICCA04_001", "ICCA04_009p");
        Add(magic.Player1, Fireball);
        Add(magic.Player1, Fireball);
        Add(magic.Player1, Yeti);
        before = magic.Player1.Hero.Health;
        Play(magic, magic.Player2, "ICCA04_002");
        Check(magic.Player1.Hero.Health == before - 6, "Unchained Magic: 3 damage per spell in the enemy hand");
    }

    private static void LichKing()
    {
        // The Scourge (2): a 2/2 Ghoul. Val'kyr Shadowguard: at the start of its owner's turn, destroys a random enemy minion
        // and itself.
        Game game = Boss("ICCA08_001", "ICCA08_002p");
        Use(game);
        Check(game.Player2.BoardZone.Any(m => m.Card.Id == "ICCA08_002t" && m.AttackDamage == 2 && m.Health == 2), "The Scourge: a 2/2 Ghoul");
        Play(game, game.Player2, "ICCA08_017");
        Summon(game.Player1, Yeti);
        NextTurn(game);
        Check(Count(game.Player1, Yeti) == 1 && Count(game.Player2, "ICCA08_017") == 1, "Val'kyr: nothing on the enemy's turn");
        NextTurn(game);
        Check(Count(game.Player1, Yeti) == 0 && Count(game.Player2, "ICCA08_017") == 0, "Val'kyr: the Yeti and the Val'kyr are destroyed");
    }

    private static void Marrowgar()
    {
        // Skeletal Reconstruction (0): full Health; not an option while undamaged. Bone Spike: 15 damage to the enemy hero at the
        // start of its owner's turn. Bone Storm (2): 1 damage to all enemies, draw a card.
        Game game = Boss("ICCA06_001", "ICCA06_002p");
        Check(Power(game.Player2) == null, "Skeletal Reconstruction: no option at full Health");
        game.Player2.Hero.Damage = 22;
        Use(game);
        Check(game.Player2.Hero.Health == 30 && game.Player2.UsedMana == 0, "Skeletal Reconstruction: back to 30, costs 0");
        Summon(game.Player2, "ICCA06_005");
        int before = game.Player1.Hero.Health;
        NextTurn(game);
        Check(game.Player1.Hero.Health == before, "Bone Spike: nothing on the enemy's turn");
        NextTurn(game);
        Check(game.Player1.Hero.Health == before - 15, "Bone Spike: 15 damage at the start of its owner's turn");
        var yeti = Summon(game.Player1, Yeti);
        int hand = game.Player2.HandZone.Count;
        before = game.Player1.Hero.Health;
        Play(game, game.Player2, "ICCA06_004");
        Check(yeti.Damage == 1 && game.Player1.Hero.Health == before - 1 && game.Player2.HandZone.Count == hand + 1, "Bone Storm: 1 to all enemies, draw");
    }

    private static void Saurfang()
    {
        // Blood Rune (passive): his hero takes damage only from weapons. Blood Beast: 3 Health back at the start of its owner's turn.
        Game game = DungeonRunRound1Proof.Fight("ICCA09_002");
        Check(game.Player2.Hero.HeroPower.Card.Id == "ICCA09_001p" && game.Player2.Hero.Health == 20, "Saurfang: 20 Health, Blood Rune");
        Play(game, game.Player1, Fireball, game.Player2.Hero);
        Check(game.Player2.Hero.Health == 20, "Blood Rune: a spell does nothing");
        var yeti = Summon(game.Player1, Yeti);
        yeti.IsExhausted = false;
        var hit = game.Player1.Options().FirstOrDefault(t => t.PlayerTaskType == PlayerTaskType.MINION_ATTACK && t.Source?.Id == yeti.Id && t.Target?.Id == game.Player2.Hero.Id);
        Check(hit != null && game.Process(hit) && game.Player2.Hero.Health == 20, "Blood Rune: a minion attack does nothing");
        Play(game, game.Player1, Axe);
        var swing = game.Player1.Options().FirstOrDefault(t => t.PlayerTaskType == PlayerTaskType.HERO_ATTACK && t.Target?.Id == game.Player2.Hero.Id);
        Check(swing != null && game.Process(swing) && game.Player2.Hero.Health == 17, "Blood Rune: the hero's weapon attack hits for 3");
        Check(Power(game.Player2) == null, "Blood Rune is passive");
        End(game);
        Mana(game.Player2);
        Summon(game.Player2, "ICCA09_001t1");
        NextTurn(game);
        NextTurn(game);
        Check(game.Player2.Hero.Health == 20, "Blood Beast: 3 Health back at the start of its owner's turn");
    }
}
