using System;
using System.Linq;
using SabberStoneCore.CardSets.Client.Adventures;
using SabberStoneCore.Enums;
using SabberStoneCore.Model;
using SabberStoneCore.Model.Entities;
using SabberStoneCore.Tasks.PlayerTasks;
using static Core2026Proof;

// Dalaran Heist bosses for the SoloStone remix run (remix/bosses/dalaran.md): one check per hero power, on the boss's turn
// (the boss is player 2, the player a Mage with Chillwind Yetis; the boss deck is River Crocolisks).
internal static class DalaranHeistBossesProof
{
    private static void Check(bool value, string message) => Core2026Proof.Check(value, "dalaran heist bosses: " + message);

    private static PlayerTask Power(Controller player, ICharacter target = null) =>
        player.Options().FirstOrDefault(t => t.PlayerTaskType == PlayerTaskType.HERO_POWER && t.Target?.Id == target?.Id);

    private static Game Boss(string hero, int seed = 11)
    {
        Game game = DungeonRunRound1Proof.Fight(hero, seed);
        Check(game.Player2.Hero.HeroPower.Card.Id == hero.Substring(0, hero.Length - 1) + "p", hero + ": its hero power");
        End(game);
        Mana(game);
        return game;
    }

    private static void Mana(Game game) { game.Player2.BaseMana = 10; game.Player2.UsedMana = 0; }

    // From the boss's turn to its next one.
    private static void NextBossTurn(Game game)
    {
        End(game);
        End(game);
        Mana(game);
    }

    private static void Use(Game game, ICharacter target = null)
    {
        var task = Power(game.Player2, target);
        Check(task != null && game.Process(task), "hero power accepted: " + game.Player2.Hero.HeroPower.Card.Id);
    }

    private static void PlayCoin(Game game) => Play(game, game.Player2, "GAME_005");

    [GroupProof("dalaran-heist-bosses")]
    internal static void Run()
    {
        // Chomper: Lifesteal, 1 damage to a minion.
        Game chomp = Boss("DALA_BOSS_01h");
        var yeti = Summon(chomp.Player1, "CS2_182");
        chomp.Player2.Hero.Damage = 5;
        Check(Power(chomp.Player2, chomp.Player1.Hero) == null, "Chomp: minions only");
        Use(chomp, yeti);
        Check(yeti.Damage == 1 && chomp.Player2.Hero.Damage == 4, "Chomp: 1 damage, Lifesteal heals the boss");

        // Awilo: after a spell, 3 Health to the hero.
        Game feast = Boss("DALA_BOSS_02h");
        feast.Player2.Hero.Damage = 5;
        PlayCoin(feast);
        Check(feast.Player2.Hero.Damage == 2, "The Feast: a spell restores 3");

        // Dazzik: 2 Armor.
        Game armor = Boss("DALA_BOSS_06h");
        Use(armor);
        Check(armor.Player2.Hero.Armor == 2, "Armor Up: 2 Armor");

        // Applebough: the lowest-Health enemy, again while it dies.
        Game apple = Boss("DALA_BOSS_08h");
        var raider1 = Summon(apple.Player1, "CS2_168");
        var raider2 = Summon(apple.Player1, "CS2_168");
        var big = Summon(apple.Player1, "CS2_182");
        Use(apple);
        Check(raider1.IsDead && raider2.IsDead && big.Damage == 1 && apple.Player1.Hero.Damage == 0,
            "Apple Toss: kills both 1-Health Raiders, then hits the Yeti once");

        // Mo Eniwhiskers: a Coin draws a card.
        Game mo = Boss("DALA_BOSS_10h");
        int moHand = mo.Player2.HandZone.Count, moDeck = mo.Player2.DeckZone.Count;
        PlayCoin(mo);
        // Play adds the Coin to the hand first: +1 Coin, -1 played, +1 drawn.
        Check(mo.Player2.HandZone.Count == moHand + 1 &&mo.Player2.DeckZone.Count == moDeck - 1, "Street Smarts: the Coin draws");

        // Noz Timbertail: a Stealthed minion (either side) gets +1 Attack when summoned.
        Game noz = Boss("DALA_BOSS_11h");
        var worgen = Summon(noz.Player1, "EX1_010");
        var croc = Summon(noz.Player2, "CS2_120");
        Check(worgen.AttackDamage == 3 && croc.AttackDamage == 2, "Backstabber: +1 Attack to the Stealthed one only");

        // Cravitz Lorent: one random minion destroyed per side.
        Game cravitz = Boss("DALA_BOSS_12h");
        Summon(cravitz.Player1, "CS2_182");
        Summon(cravitz.Player2, "CS2_120");
        Use(cravitz);
        Check(cravitz.Player1.BoardZone.Count == 0 && cravitz.Player2.BoardZone.Count == 0, "Forbidden Love: one minion per player");

        // Albin Eastoft: 1-3 damage to three different minions.
        Game albin = Boss("DALA_BOSS_13h");
        var yetis = Enumerable.Range(0, 4).Select(_ => Summon(albin.Player1, "CS2_182")).ToList();
        Use(albin);
        Check(yetis.Count(m => m.Damage > 0) == 3 && yetis.All(m => m.Damage <= 3), "Slice and Dice: three minions, 1-3 each");

        // Moon Priestess Nici: healing is doubled.
        Game nici = Boss("DALA_BOSS_15h");
        nici.Player2.Hero.Damage = 20;
        Play(nici, nici.Player2, "CS2_007", nici.Player2.Hero);
        Check(nici.Player2.Hero.Damage == 4, "Blessing of Elune: Healing Touch restores 16");

        // Tala Stonerage: Choose One has both effects.
        Game tala = Boss("DALA_BOSS_17h");
        var talaCroc = Summon(tala.Player2, "CS2_120");
        Play(tala, tala.Player2, "EX1_160");
        Check(tala.Player2.BoardZone.Count == 2 && talaCroc.AttackDamage == 3, "Twin Paths: Power of the Wild buffs and summons");

        // Disidra Stormglory: a random Totem.
        Game disidra = Boss("DALA_BOSS_18h");
        Use(disidra);
        Check(disidra.Player2.BoardZone.Count == 1 && disidra.Player2.BoardZone[0].Card.IsRace(Race.TOTEM), "Totemic Summons: a Totem");

        // Linzi Redgrin: 1 damage, 2 with Combo.
        Game linzi = Boss("DALA_BOSS_19h");
        Use(linzi, linzi.Player1.Hero);
        Check(linzi.Player1.Hero.Damage == 1, "Lil' Eviscerate: 1 damage");
        Game combo = Boss("DALA_BOSS_19h");
        PlayCoin(combo);
        Use(combo, combo.Player1.Hero);
        Check(combo.Player1.Hero.Damage == 2, "Lil' Eviscerate: Combo, 2 damage");

        // Bookmaster Bae Chao: Silence all minions.
        Game shh = Boss("DALA_BOSS_22h");
        var hidden = Summon(shh.Player1, "EX1_010");
        var own = Summon(shh.Player2, "CS2_120");
        Use(shh);
        Check(hidden.IsSilenced && !hidden.HasStealth && own.IsSilenced, "Shhh!: both sides Silenced");

        // Sharky McFin: a random damaged minion.
        Game sharky = Boss("DALA_BOSS_23h");
        var hurt = Summon(sharky.Player1, "CS2_182");
        var whole = Summon(sharky.Player2, "CS2_120");
        hurt.Damage = 1;
        Use(sharky);
        Check(hurt.IsDead && !whole.IsDead, "Sharkbite: only the damaged one");

        // Rasil Fireborne: all the Mana into one minion of that Cost.
        Game rasil = Boss("DALA_BOSS_27h");
        Use(rasil);
        Check(rasil.Player2.RemainingMana == 0 && rasil.Player2.BoardZone.Count == 1 && rasil.Player2.BoardZone[0].Card.Cost == 10,
            "Masterpiece!: a 10-Cost minion for 10 Mana");

        // Gold Elemental: taking damage adds a Coin.
        Game gold = Boss("DALA_BOSS_33h");
        Play(gold, gold.Player2, "CS2_029", gold.Player2.Hero);
        Check(gold.Player2.HandZone.Any(p => p.Card.Id == "GAME_005"), "Made of Coins: a Coin after damage");

        // Soothsayer Zoie: 2 Health to friendly minions at the start of the turn.
        Game zoie = Boss("DALA_BOSS_35h");
        var zoieCroc = Summon(zoie.Player2, "CS2_120");
        zoieCroc.Damage = 2;
        NextBossTurn(zoie);
        Check(zoieCroc.Damage == 0, "Healing Hands: 2 Health at the start of the turn");

        // Ol' Toomba: an old Treasure into the deck.
        Game toomba = Boss("DALA_BOSS_37h");
        int toombaDeck = toomba.Player2.DeckZone.Count;
        Use(toomba);
        Check(toomba.Player2.DeckZone.Count == toombaDeck + 1
            && toomba.Player2.DeckZone.Any(p => DungeonRunCards.ActiveTreasures.Contains(p.Card.Id)), "Tales of Fortune: a Treasure");

        // Tipsi Wobblerune: a Portal in hand.
        Game tipsi = Boss("DALA_BOSS_38h");
        Use(tipsi);
        string portal = tipsi.Player2.HandZone[tipsi.Player2.HandZone.Count - 1].Card.Id;
        Check(new[] { "KAR_073", "KAR_075", "KAR_076", "KAR_077", "KAR_091", "GVG_003" }.Contains(portal), "Portal Party: a Portal");

        // Aki the Brilliant: +1/+1 to the minions in hand.
        Game aki = Boss("DALA_BOSS_39h");
        Use(aki);
        Check(aki.Player2.HandZone.Where(p => p is Minion).All(p => ((Minion)p).AttackDamage == 3 && ((Minion)p).Health == 4),
            "For The Light!: hand minions +1/+1");

        // Ungan Oddkind: an Animal Companion.
        Game ungan = Boss("DALA_BOSS_41h");
        Use(ungan);
        Check(ungan.Player2.BoardZone.Count == 1 && new[] { "NEW1_032", "NEW1_033", "NEW1_034" }.Contains(ungan.Player2.BoardZone[0].Card.Id),
            "Summon Companion: Misha, Leokk or Huffer");

        // P.O.G.O.: three copies of a minion into the deck.
        Game pogo = Boss("DALA_BOSS_42h");
        var pogoYeti = Summon(pogo.Player1, "CS2_182");
        Use(pogo, pogoYeti);
        Check(pogo.Player2.DeckZone.Count(p => p.Card.Id == "CS2_182") == 3, "Pogoshuffle: 3 copies");

        // Erekem: a deck minion +2/+2 on top.
        Game erekem = Boss("DALA_BOSS_44h");
        int erekemDeck = erekem.Player2.DeckZone.Count;
        Use(erekem);
        var top = (Minion)erekem.Player2.DeckZone.TopCard;
        Check(erekem.Player2.DeckZone.Count == erekemDeck && top.AttackDamage == 4 && top.Health == 5, "Dark Tidings: +2/+2 on top");
        NextBossTurn(erekem);
        Check(erekem.Player2.HandZone.Any(p => p == top), "Dark Tidings: drawn next");

        // Moragg: 1 damage, then 1 more each use.
        Game moragg = Boss("DALA_BOSS_45h");
        Use(moragg);
        Check(moragg.Player1.Hero.Damage == 1, "Ray of Suffering: 1 damage");
        moragg = Game.LoadSnapshot(moragg.SaveSnapshot());
        NextBossTurn(moragg);
        Use(moragg);
        Check(moragg.Player1.Hero.Damage == 3, "Ray of Suffering: then 2 (kept in a snapshot)");

        // Ichoron: Divine Shield on a friendly minion.
        Game ichoron = Boss("DALA_BOSS_46h");
        var bubble = Summon(ichoron.Player2, "CS2_120");
        Check(Power(ichoron.Player2, Summon(ichoron.Player1, "CS2_182")) == null, "Protective Bubble: friendly only");
        Use(ichoron, bubble);
        Check(bubble.HasDivineShield, "Protective Bubble: Divine Shield");

        // Lavanthor: a Molten Rock that hits everything at the end of his turn.
        Game lava = Boss("DALA_BOSS_47h");
        Use(lava);
        var rock = lava.Player2.BoardZone[0];
        Check(rock.Card.Id == "DALA_BOSS_47t" && rock.AttackDamage == 0 && rock.Health == 3, "Lava Belch: a 0/3 Molten Rock");
        End(lava);
        Check(lava.Player1.Hero.Damage == 1 && lava.Player2.Hero.Damage == 1 && rock.Damage == 1, "Molten Rock: 1 to all characters");

        // Cyanigosa: after a spell, 1 damage to all enemies.
        Game cyan = Boss("DALA_BOSS_49h");
        var cyanYeti = Summon(cyan.Player1, "CS2_182");
        PlayCoin(cyan);
        Check(cyan.Player1.Hero.Damage == 1 && cyanYeti.Damage == 1 && cyan.Player2.Hero.Damage == 0, "Uncontrollable Energy: 1 to enemies");

        // Nozari: 2 damage to a random enemy.
        Game nozari = Boss("DALA_BOSS_50h");
        Use(nozari);
        Check(nozari.Player1.Hero.Damage == 2, "Sand Breath: 2 damage to the only enemy");

        // Millificent Manastorm: the Squirrel Bomb goes off at the start of her turn.
        Game milli = Boss("DALA_BOSS_51h");
        Use(milli);
        Check(milli.Player2.BoardZone.Count == 1 && milli.Player2.BoardZone[0].Health == 4, "Tinker: a 0/4 Squirrel Bomb");
        NextBossTurn(milli);
        Check(milli.Player2.BoardZone.Count == 0 && milli.Player1.Hero.Damage == 2, "Squirrel Bomb: destroyed, 2 to enemies");

        // Lieutenant Sinclari: +2 Health and Taunt.
        Game sinclari = Boss("DALA_BOSS_52h");
        var guard = Summon(sinclari.Player2, "CS2_120");
        Use(sinclari, guard);
        Check(guard.Health == 5 && guard.HasTaunt, "Hold the Gates!: +2 Health, Taunt");

        // Dancin' Deryl: the minion comes back with 1 Health when it dies (remix 9.2), also under an aura that gives Health.
        Game deryl = Boss("DALA_BOSS_53h");
        var dancer = Summon(deryl.Player2, "CS2_120");
        Use(deryl, dancer);
        Kill(deryl, dancer);
        Check(deryl.Player2.BoardZone.Count == 1 && deryl.Player2.BoardZone[0].Card.Id == "CS2_120" && deryl.Player2.BoardZone[0].Health == 1, "Boogie Woogie: resummoned with 1 Health");
        SabberStoneCore.Actions.Generic.AddEnchantmentBlock(deryl, Cards.FromId("PVPDR_SW_Passive_04e1"), deryl.Player2.Hero, deryl.Player2);
        var meek = Summon(deryl.Player2, "CS2_182");
        deryl.Player2.Hero.HeroPower.IsExhausted = false; deryl.Player2.UsedMana = 0;
        Use(deryl, meek);
        Kill(deryl, meek);
        var returned = deryl.Player2.BoardZone.Single(m => m.Card.Id == "CS2_182");
        Check(returned.Health == 1 && returned.AttackDamage == 5, "Boogie Woogie: 1 Health with Meek Mastery too (" + returned.AttackDamage + "/" + returned.Health + ")");

        // Captain Hannigan: Kirin Tor Guards, +1 Attack for each other one.
        Game hannigan = Boss("DALA_BOSS_55h");
        var first = Summon(hannigan.Player2, "DALA_503");
        Check(first.AttackDamage == 1 && first.Health == 4, "Kirin Tor Guard: 1/4");
        Use(hannigan);
        Check(hannigan.Player2.BoardZone.Count == 2 && hannigan.Player2.BoardZone.All(m => m.Card.Id == "DALA_503" && m.AttackDamage == 2),
            "Raise the Alarm: a second Guard, both 2/4");

        // Sael'orn: the player summons a minion from their hand.
        Game sael = Boss("DALA_BOSS_61h");
        int saelHand = sael.Player1.HandZone.Count;
        Use(sael);
        Check(sael.Player1.BoardZone.Count == 1 && sael.Player1.HandZone.Count == saelHand - 1, "Web Grab: from the player's hand");

        // Dagg Cruelmight: 2 damage to a damaged minion.
        Game dagg = Boss("DALA_BOSS_63h");
        var victim = Summon(dagg.Player1, "CS2_182");
        Check(Power(dagg.Player2, victim) == null, "Bully: not an undamaged minion");
        victim.Damage = 1;
        Use(dagg, victim);
        Check(victim.Damage == 3, "Bully: 2 damage");

        // Banker Biggs: back to hand with +4/+4.
        Game biggs = Boss("DALA_BOSS_64h");
        var invest = Summon(biggs.Player2, "CS2_120");
        Use(biggs, invest);
        Check(biggs.Player2.HandZone.Contains(invest) && invest.AttackDamage == 6 && invest.Health == 7, "Invest!: in hand, 6/7");

        // Lilayell Suntear: after a spell, a random 1-Cost minion.
        Game lilayell = Boss("DALA_BOSS_68h");
        PlayCoin(lilayell);
        Check(lilayell.Player2.BoardZone.Count == 1 && lilayell.Player2.BoardZone[0].Card.Cost == 1, "Mini Portal: a 1-Cost minion");

        // Archmage Kalec: +1 Spell Damage each use.
        Game kalec = Boss("DALA_BOSS_69h");
        Use(kalec);
        Check(kalec.Player2.CurrentSpellPower == 1, "Dragonwrath: Spell Damage +1");
        kalec = Game.LoadSnapshot(kalec.SaveSnapshot());
        NextBossTurn(kalec);
        Use(kalec);
        Check(kalec.Player2.CurrentSpellPower == 2, "Dragonwrath: +2 after two uses");

        // Sky Captain Smiggs: 2 to all minions, then two turns reloading.
        Game smiggs = Boss("DALA_BOSS_70h");
        var target = Summon(smiggs.Player1, "CS2_182");
        Use(smiggs);
        Check(target.Damage == 2, "Bombardment: 2 damage to all minions");
        NextBossTurn(smiggs);
        Check(Power(smiggs.Player2) == null, "Bombardment: reloading (1)");
        smiggs = Game.LoadSnapshot(smiggs.SaveSnapshot());
        NextBossTurn(smiggs);
        Check(Power(smiggs.Player2) == null, "Bombardment: reloading (2)");
        NextBossTurn(smiggs);
        Check(Power(smiggs.Player2) != null, "Bombardment: ready on the third turn");

        // Anarii Duskgrove: a 2/2 Taunt Treant.
        Game anarii = Boss("DALA_BOSS_71h");
        Use(anarii);
        Check(anarii.Player2.BoardZone.Count == 1 && anarii.Player2.BoardZone[0].Card.Id == "EX1_573t" && anarii.Player2.BoardZone[0].HasTaunt,
            "Summon Protectors: a Taunt Treant");

        // Hesutu Stonewind: Windfury on a friendly minion.
        Game hesutu = Boss("DALA_BOSS_73h");
        var fury = Summon(hesutu.Player2, "CS2_120");
        Use(hesutu, fury);
        Check(fury.HasWindfury, "Earthmother's Rage: Windfury");

        // Kara Stamper: discard a card, summon a minion of the same Cost.
        Game kara = Boss("DALA_BOSS_74h");
        int karaHand = kara.Player2.HandZone.Count;
        Use(kara);
        Check(kara.Player2.HandZone.Count == karaHand - 1 && kara.Player2.BoardZone.Count == 1 && kara.Player2.BoardZone[0].Card.Cost == 2,
            "Soul Weave: a 2-Cost minion for a discarded Crocolisk");
    }
}
