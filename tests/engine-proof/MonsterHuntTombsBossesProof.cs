using System;
using System.Linq;
using SabberStoneCore.CardSets.Client.Adventures.DungeonRun;
using SabberStoneCore.Enums;
using SabberStoneCore.Model;
using SabberStoneCore.Model.Entities;
using SabberStoneCore.Tasks.PlayerTasks;
using static Core2026Proof;

// Monster Hunt and Tombs of Terror bosses for the SoloStone remix run (remix/bosses/monster-hunt.md and
// tombs-of-terror.md): one check per hero power, on the boss's turn (the boss is player 2, the player a Mage with
// Chillwind Yetis; the boss deck is River Crocolisks).
internal static class MonsterHuntTombsBossesProof
{
    private static string _group = "";
    private static readonly System.Collections.Generic.List<string> Failed = new System.Collections.Generic.List<string>();

    // Every failed check is listed, then the group fails once with all of them (one boss's bug does not hide the next).
    private static void Check(bool value, string message)
    {
        if (!value) Failed.Add(message);
    }

    private static void Done()
    {
        var failed = Failed.ToList();
        Failed.Clear();
        Core2026Proof.Check(failed.Count == 0, _group + ": " + string.Join("; ", failed));
    }

    private static PlayerTask Power(Controller player, ICharacter target = null) =>
        player.Options().FirstOrDefault(t => t.PlayerTaskType == PlayerTaskType.HERO_POWER && t.Target?.Id == target?.Id);

    private static Game Boss(string hero, string[] playerHand = null, int seed = 11)
    {
        Game game = DungeonRunRound1Proof.Fight(hero, seed, hand: playerHand);
        Check(game.Player2.Hero.HeroPower.Card.Id.StartsWith(hero.Substring(0, hero.Length - 1) + "p"), hero + ": its hero power");
        End(game);
        Mana(game);
        return game;
    }

    private static void Mana(Game game) { game.Player2.BaseMana = 10; game.Player2.UsedMana = 0; }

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

    private static IPlayable ToDeck(Controller player, string id) =>
        Entity.FromCard(player, Cards.FromId(id), zone: player.DeckZone);

    private static IPlayable LastInHand(Controller player) => player.HandZone[player.HandZone.Count - 1];

    [GroupProof("monster-hunt-bosses")]
    internal static void MonsterHunt()
    {
        _group = "monster hunt bosses";
        Failed.Clear();

        // A Mangy Wolf: a random minion in hand gets +1/+1.
        Game wolf = Boss("GILA_BOSS_20h");
        Use(wolf);
        var howled = wolf.Player2.HandZone.Where(p => p is Minion m && m.AttackDamage == 3).ToList();
        Check(howled.Count == 1, "Guttural Howl: one Crocolisk in hand at 3 Attack");

        // Rottooth: +2 Attack this turn.
        Game rot = Boss("GILA_BOSS_21h");
        Use(rot);
        Check(rot.Player2.Hero.AttackDamage == 2, "Fading Bite: +2 Attack");
        NextBossTurn(rot);
        Check(rot.Player2.Hero.AttackDamage == 0, "Fading Bite: gone the next turn");

        // Cutthroat Willie: 1 damage to a minion and draw.
        Game willie = Boss("GILA_BOSS_22h");
        var wYeti = Summon(willie.Player1, "CS2_182");
        int wHand = willie.Player2.HandZone.Count;
        Check(Power(willie.Player2, willie.Player1.Hero) == null, "Shank: minions only");
        Use(willie, wYeti);
        Check(wYeti.Damage == 1 && willie.Player2.HandZone.Count == wHand + 1, "Shank: 1 damage and a card");

        // Grubb: destroy a friendly minion, its Attack to the enemy hero.
        Game grubb = Boss("GILA_BOSS_23h");
        var gCroc = Summon(grubb.Player2, "CS2_120");
        Check(Power(grubb.Player2, Summon(grubb.Player1, "CS2_182")) == null, "Chuck: friendly minions only");
        Use(grubb, gCroc);
        Check(gCroc.IsDead && grubb.Player1.Hero.Damage == 2, "Chuck: the Crocolisk dies, 2 to the enemy hero");

        // Groddo: an enemy minion's death raises a Bloated Zombie; its Deathrattle hits every character.
        Game groddo = Boss("GILA_BOSS_24h");
        Kill(groddo, Summon(groddo.Player1, "CS2_231"));
        var zombie = groddo.Player2.BoardZone.FirstOrDefault(m => m.Card.Id == "GILA_BOSS_24t");
        Check(zombie != null && zombie.AttackDamage == 1 && zombie.Health == 3, "From the Swamp: a 1/3 zombie");
        Kill(groddo, zombie);
        Check(groddo.Player1.Hero.Damage == 1 && groddo.Player2.Hero.Damage == 1, "Bloated Zombie: 1 to all");
        Check(groddo.Player2.BoardZone.Count == 0, "From the Swamp: only enemy deaths count");

        // Manhunter Ivan: a Secret from the deck goes into play.
        Game ivan = Boss("GILA_BOSS_25h");
        Check(Power(ivan.Player2) == null, "Trap Preparation: needs a Secret in the deck");
        ToDeck(ivan.Player2, "EX1_554");
        Use(ivan);
        Check(ivan.Player2.SecretZone.Count == 1 && ivan.Player2.DeckZone.All(p => !p.Card.IsSecret), "Trap Preparation: Snake Trap in play");

        // Experiment 3C: destroy a friendly minion, draw 3.
        Game exp = Boss("GILA_BOSS_27h");
        var eCroc = Summon(exp.Player2, "CS2_120");
        int eHand = exp.Player2.HandZone.Count;
        Use(exp, eCroc);
        Check(eCroc.IsDead && exp.Player2.HandZone.Count == Math.Min(10, eHand + 3), "Consume: dies, 3 cards");

        // Sazzmi: take enemy minions with 1 or less Attack.
        Game sazzmi = Boss("GILA_BOSS_29h");
        var sWisp = Summon(sazzmi.Player1, "CS2_231");
        var sYeti = Summon(sazzmi.Player1, "CS2_182");
        Use(sazzmi);
        Check(sWisp.Controller == sazzmi.Player2 && sYeti.Controller == sazzmi.Player1, "Infatuation: the Wisp only");

        // Blood Witch Gretta: spells cost Health.
        Game gretta = Boss("GILA_BOSS_30h");
        var fireball = Add(gretta.Player2, "CS2_029");
        var cast = gretta.Player2.Options().FirstOrDefault(t => t.PlayerTaskType == PlayerTaskType.PLAY_CARD && t.Source?.Id == fireball.Id && t.Target?.Id == gretta.Player1.Hero.Id);
        Check(cast != null && gretta.Process(cast), "Blood Red Apple: Fireball cast");
        Check(gretta.Player2.UsedMana == 0 && gretta.Player2.Hero.Damage == 4 && gretta.Player1.Hero.Damage == 6, "Blood Red Apple: paid in Health");

        // Gnarlroot: 2 damage to the hero and a Treant.
        Game gnarl = Boss("GILA_BOSS_31h");
        Use(gnarl);
        Check(gnarl.Player2.Hero.Damage == 2 && gnarl.Player2.BoardZone.Any(m => m.Card.Id == "EX1_158t"), "Splinter: 2 damage, a Treant");

        // Niira: all minions +1/+1.
        Game niira = Boss("GILA_BOSS_32h");
        var nYeti = Summon(niira.Player1, "CS2_182");
        var nCroc = Summon(niira.Player2, "CS2_120");
        Use(niira);
        Check(nYeti.AttackDamage == 5 && nCroc.AttackDamage == 3 && nCroc.Health == 4, "Unstable Growth: both sides");

        // The Scarecrow: destroy a friendly minion, heal 8.
        Game crow = Boss("GILA_BOSS_33h");
        crow.Player2.Hero.Damage = 10;
        var cCroc = Summon(crow.Player2, "CS2_120");
        Use(crow, cCroc);
        Check(cCroc.IsDead && crow.Player2.Hero.Damage == 2, "Harvest: dies, 8 Health");

        // Inquisitor Hav'nixx: halve the enemy hero's Health.
        Game hav = Boss("GILA_BOSS_34h");
        Use(hav);
        Check(hav.Player1.Hero.Health == 15, "Devour Soul: 30 to 15");

        // Chupacabran: Lifesteal on a friendly minion.
        Game chupa = Boss("GILA_BOSS_35h");
        var chCroc = Summon(chupa.Player2, "CS2_120");
        Use(chupa, chCroc);
        Check(chCroc.HasLifeSteal, "Bloodthirst: Lifesteal");

        // Griselda: a random minion becomes a Frog.
        Game gris = Boss("GILA_BOSS_36h");
        Summon(gris.Player1, "CS2_182");
        Use(gris);
        Check(gris.Player1.BoardZone[0].Card.Id == "hexfrog", "Witch's Kiss: a Frog");

        // Wharrgarbl: draw 3 Murlocs.
        Game wharr = Boss("GILA_BOSS_37h");
        Check(Power(wharr.Player2) == null, "It's Raining Fin: needs a Murloc in the deck");
        for (int i = 0; i < 3; i++) ToDeck(wharr.Player2, "CS2_168");
        int whHand = wharr.Player2.HandZone.Count;
        Use(wharr);
        Check(wharr.Player2.HandZone.Count(p => p.Card.Id == "CS2_168") == Math.Min(3, 10 - whHand), "It's Raining Fin: the Murlocs drawn");

        // Ravencaller Cozzlewurt: a random 1-Cost minion.
        Game cozz = Boss("GILA_BOSS_38h");
        Use(cozz);
        Check(LastInHand(cozz.Player2).Card.Type == CardType.MINION && LastInHand(cozz.Player2).Card.Cost == 1, "Call of the Raven: a 1-Cost minion");

        // Forlorn Lovers: a friendly minion's death shuffles a copy into the deck.
        Game lovers = Boss("GILA_BOSS_39h");
        int lDeck = lovers.Player2.DeckZone.Count;
        Kill(lovers, Summon(lovers.Player2, "CS2_182"));
        Check(lovers.Player2.DeckZone.Count == lDeck + 1 && lovers.Player2.DeckZone.Any(p => p.Card.Id == "CS2_182"), "Together Forever: a copy in the deck");

        // Splintergraft: a 2/2 copy that costs (2).
        Game splinter = Boss("GILA_BOSS_40h");
        var spYeti = Summon(splinter.Player1, "CS2_182");
        Use(splinter, spYeti);
        var graft = LastInHand(splinter.Player2) as Minion;
        Check(graft != null && graft.Card.Id == "CS2_182" && graft.AttackDamage == 2 && graft.Health == 2 && graft.Cost == 2, "Grafted Bark: a 2/2 Yeti for (2)");

        // Baran the Blind: Armor into damage.
        Game baran = Boss("GILA_BOSS_42h");
        var bYeti = Summon(baran.Player1, "CS2_182");
        Check(Power(baran.Player2) == null, "Bulldoze: needs Armor");
        baran.Player2.Hero.Armor = 3;
        Use(baran);
        Check(bYeti.Damage == 3 && baran.Player2.Hero.Armor == 0, "Bulldoze: 3 Armor, 3 damage");

        // Doctor Sezavo: 1 damage; a kill heals 3.
        Game sezavo = Boss("GILA_BOSS_44h");
        sezavo.Player2.Hero.Damage = 5;
        var szYeti = Summon(sezavo.Player1, "CS2_182");
        Use(sezavo, szYeti);
        Check(szYeti.Damage == 1 && sezavo.Player2.Hero.Damage == 5, "Hollow Needle: no kill, no heal");
        NextBossTurn(sezavo);
        var szWisp = Summon(sezavo.Player1, "CS2_231");
        Use(sezavo, szWisp);
        Check(szWisp.IsDead && sezavo.Player2.Hero.Damage == 2, "Hollow Needle: a kill heals 3");

        // Cultist S'thara: drawing hurts the drawer.
        Game sthara = Boss("GILA_BOSS_45h");
        int st1 = sthara.Player1.Hero.Damage, st2 = sthara.Player2.Hero.Damage;
        Check(st1 >= 1 && st2 >= 1, "Poisoned Drink: both turn draws so far");
        End(sthara);
        Check(sthara.Player1.Hero.Damage == st1 + 1 && sthara.Player2.Hero.Damage == st2, "Poisoned Drink: the player's draw hurts the player");

        // Vitus: friendly minions +1/+1.
        Game vitus = Boss("GILA_BOSS_46h");
        var vCroc = Summon(vitus.Player2, "CS2_120");
        var vYeti = Summon(vitus.Player1, "CS2_182");
        Check(vCroc.AttackDamage == 3 && vCroc.Health == 4 && vYeti.AttackDamage == 4, "Monstrous Aura: friendly only");

        // Shudderwock: Battlecries trigger twice.
        Game shud = Boss("GILA_BOSS_47h");
        Play(shud, shud.Player2, "CS2_189", shud.Player1.Hero);
        Check(shud.Player1.Hero.Damage == 2, "Frumiousity: Elven Archer twice");

        // Infinite Toki: Mega-Windfury, then it dies.
        Game toki = Boss("GILA_BOSS_48h");
        var tCroc = Summon(toki.Player2, "CS2_120");
        Use(toki, tCroc);
        Check(tCroc[GameTag.MEGA_WINDFURY] == 1 && tCroc.HasWindfury, "Chronoacceleration: Mega-Windfury");
        End(toki);
        Check(tCroc.IsDead, "Chronoacceleration: dies at the end of the turn");

        // Garrow: 1 damage per enemy minion.
        Game garrow = Boss("GILA_BOSS_51h");
        Check(Power(garrow.Player2) == null, "Death and Taxes: needs an enemy minion");
        Summon(garrow.Player1, "CS2_182");
        Summon(garrow.Player1, "CS2_182");
        Use(garrow);
        Check(garrow.Player1.Hero.Damage == 2, "Death and Taxes: 2 minions, 2 damage");

        // Crooked Pete: Stealth until the boss's next turn.
        Game pete = Boss("GILA_BOSS_52h");
        var pCroc = Summon(pete.Player2, "CS2_120");
        Use(pete, pCroc);
        End(pete);
        Check(pCroc.HasStealth, "Soot Up: Stealth through the player's turn");
        End(pete);
        Check(!pCroc.HasStealth, "Soot Up: gone on the boss's turn");

        // Cragtorr: minions in hand cost (1) less.
        Game crag = Boss("GILA_BOSS_54h");
        Use(crag);
        Check(crag.Player2.HandZone.Where(p => p is Minion).All(p => p.Cost == 1), "One with the Trees: Crocolisks at (1)");

        // Azalina: three Wisps.
        Game aza = Boss("GILA_BOSS_55h");
        Use(aza);
        Check(aza.Player2.BoardZone.Count(m => m.Card.Id == "GILA_BOSS_55t") == 3, "Unfinished Business: three Wisps");

        // Face Collector: a minion costing (2) more.
        Game face = Boss("GILA_BOSS_56h");
        Use(face, Summon(face.Player1, "CS2_231"));
        Check(face.Player1.BoardZone.Count == 1 && face.Player1.BoardZone[0].Card.Cost == 2, "A New Face: a 2-Cost minion");

        // Raeth Ghostsong: 1 to all minions, refreshed by a kill.
        Game raeth = Boss("GILA_BOSS_57h");
        var rWisp = Summon(raeth.Player1, "CS2_231");
        var rYeti = Summon(raeth.Player1, "CS2_182");
        Use(raeth);
        Check(rWisp.IsDead && rYeti.Damage == 1 && !raeth.Player2.Hero.HeroPower.IsExhausted, "Desecrate: a kill refreshes it");
        Use(raeth);
        Check(rYeti.Damage == 2 && raeth.Player2.Hero.HeroPower.IsExhausted, "Desecrate: no kill, spent");

        // Lord Godfrey: 2 damage to a minion and its neighbours.
        Game godfrey = Boss("GILA_BOSS_59h");
        var g1 = Summon(godfrey.Player1, "CS2_182");
        var g2 = Summon(godfrey.Player1, "CS2_182");
        var g3 = Summon(godfrey.Player1, "CS2_182");
        var g4 = Summon(godfrey.Player1, "CS2_182");
        Use(godfrey, g2);
        Check(g1.Damage == 2 && g2.Damage == 2 && g3.Damage == 2 && g4.Damage == 0, "Pistol Barrage: target and neighbours");

        // Captain Shivers: draw a weapon.
        Game shivers = Boss("GILA_BOSS_60h");
        Check(Power(shivers.Player2) == null, "Plunder: needs a weapon in the deck");
        ToDeck(shivers.Player2, "CS2_106");
        Use(shivers);
        Check(shivers.Player2.HandZone.Any(p => p.Card.Id == "CS2_106"), "Plunder: Fiery War Axe drawn");

        // Hagatha: Witchwood's Bewitch.
        Game hagatha = DungeonRunRound1Proof.Fight("GILA_BOSS_61h");
        Check(hagatha.Player2.Hero.HeroPower.Card.Id == "GIL_504h", "Hagatha: Bewitch");

        // Gustave: the lowest-Attack minion dies.
        Game gustave = Boss("GILA_BOSS_62h");
        var guWisp = Summon(gustave.Player1, "CS2_231");
        var guYeti = Summon(gustave.Player1, "CS2_182");
        var guCroc = Summon(gustave.Player2, "CS2_120");
        Use(gustave);
        Check(guWisp.IsDead && !guYeti.IsDead && !guCroc.IsDead, "Cull the Meek: the Wisp");

        // Sephira: the player's spell draws a spell for the boss.
        Game sephira = Boss("GILA_BOSS_63h");
        ToDeck(sephira.Player2, "CS2_029");
        End(sephira);
        Play(sephira, sephira.Player1, "GAME_005");
        Check(sephira.Player2.HandZone.Any(p => p.Card.Id == "CS2_029"), "Tangled Wrath: Fireball drawn");

        // Winslow: both hands go back and are drawn again.
        Game winslow = Boss("GILA_BOSS_64h");
        int h1 = winslow.Player1.HandZone.Count, h2 = winslow.Player2.HandZone.Count;
        int d1 = winslow.Player1.DeckZone.Count, d2 = winslow.Player2.DeckZone.Count;
        Use(winslow);
        Check(winslow.Player1.HandZone.Count == h1 && winslow.Player2.HandZone.Count == h2
            && winslow.Player1.DeckZone.Count == d1 && winslow.Player2.DeckZone.Count == d2, "Hypnotize: same counts");
        // A hand buff does not survive the trip through the deck (MoveToDeck resets the card, as Plot Twist does).
        Game buffed = Boss("GILA_BOSS_64h");
        var yeti = (Minion)Entity.FromCard(buffed.Player1, Cards.FromId("CS2_182"), zone: buffed.Player1.HandZone);
        new SabberStoneCore.Tasks.SimpleTasks.AddEnchantmentTask("GILA_BOSS_20e", SabberStoneCore.Tasks.SimpleTasks.EntityType.TARGET)
            .Process(buffed, buffed.Player1, buffed.Player1.Hero, yeti);
        Check(yeti.AttackDamage == 5, "Hypnotize fixture: the Yeti is buffed in hand");
        Use(buffed);
        Check(yeti.AttackDamage == 4 && yeti.Health == 5, "Hypnotize: the hand buff is gone after the shuffle");

        // Gobbles: a friendly Beast's death draws.
        Game gobbles = Boss("GILA_BOSS_65h");
        int gbHand = gobbles.Player2.HandZone.Count;
        Kill(gobbles, Summon(gobbles.Player2, "CS2_182"));
        Check(gobbles.Player2.HandZone.Count == gbHand, "Starving: not for a non-Beast");
        Kill(gobbles, Summon(gobbles.Player2, "CS2_120"));
        Check(gobbles.Player2.HandZone.Count == gbHand + 1, "Starving: a Beast draws");

        // The Mute: Silence.
        Game mute = Boss("GILA_BOSS_66h");
        var senjin = Summon(mute.Player1, "CS2_179");
        Use(mute, senjin);
        Check(!senjin.HasTaunt, "...: Silenced");

        // Plaguemaster Rancel: 2 damage; a survivor gets Poisonous.
        Game rancel = Boss("GILA_BOSS_68h");
        var raYeti = Summon(rancel.Player1, "CS2_182");
        Use(rancel, raYeti);
        Check(raYeti.Damage == 2 && raYeti.Poisonous, "Poison Flask: 2 damage and Poisonous");

        // Second pass.
        // Gnomenapper: an enemy minion turns into a Stuffed Sack; the sack's death gives it back.
        Game gnome = Boss("GILA_BOSS_26h");
        var gnYeti = Summon(gnome.Player1, "CS2_182");
        Check(Power(gnome.Player2, Summon(gnome.Player2, "CS2_120")) == null, "Nab: enemy minions only");
        Use(gnome, gnYeti);
        var sack = gnome.Player1.BoardZone.FirstOrDefault(m => m.Card.Id == "GILA_BOSS_26t");
        Check(sack != null && sack.AttackDamage == 1 && sack.Health == 3 && !gnome.Player1.BoardZone.Any(m => m.Card.Id == "CS2_182"), "Nab: the Yeti is in a 1/3 sack");
        if (sack != null) Kill(gnome, sack);
        Check(gnome.Player1.BoardZone.Any(m => m.Card.Id == "CS2_182" && m.Damage == 0), "Stuffed Sack: the Yeti comes back");

        // Brushwood Centurion: each minion attacks an enemy minion (the Yeti hits the Crocolisk once, then the Crocolisk is dead).
        Game brush = Boss("GILA_BOSS_41h");
        var brYeti = Summon(brush.Player1, "CS2_182");
        var brCroc = Summon(brush.Player2, "CS2_120");
        Use(brush);
        Check(brCroc.IsDead && brYeti.Damage == 2, "Survival of the Fittest: one fight, the Crocolisk dies");

        // Gravekeeper Damph: every Deathrattle twice, both sides (Loot Hoarder: draw a card).
        Game damph = Boss("GILA_BOSS_43h");
        Summon(damph.Player2, "EX1_096");
        Summon(damph.Player1, "EX1_096");
        int dBoss = damph.Player2.HandZone.Count, dPlayer = damph.Player1.HandZone.Count;
        Use(damph);
        Check(damph.Player2.HandZone.Count == dBoss + 2 && damph.Player1.HandZone.Count == dPlayer + 2, "Grave Mistake: two cards each");

        // Glinda Crowskin: Immune while she has a minion.
        Game glinda = Boss("GILA_BOSS_49h");
        Check(!glinda.Player2.Hero.IsImmune, "False Heart: not Immune with no minion");
        var glCroc = Summon(glinda.Player2, "CS2_120");
        Check(glinda.Player2.Hero.IsImmune, "False Heart: Immune with a minion");
        Kill(glinda, glCroc);
        Check(!glinda.Player2.Hero.IsImmune, "False Heart: not Immune once it dies");

        // The Whisperer: spells in both hands have Echo; a cast spell comes back.
        Game whisper = Boss("GILA_BOSS_50h");
        var wFire = Add(whisper.Player2, "CS2_029");
        var wPlayerFire = Add(whisper.Player1, "CS2_029");
        whisper.DeathProcessingAndAuraUpdate();
        Check(wFire.IsEcho && wPlayerFire.IsEcho && !whisper.Player2.HandZone.Where(p => p is Minion).Any(p => p.IsEcho), "Echoes of the Witchwood: spells only, both hands");
        PlayEntity(whisper, whisper.Player2, wFire, whisper.Player1.Hero);
        Check(whisper.Player2.HandZone.Any(p => p.Card.Id == "CS2_029"), "Echoes of the Witchwood: the Fireball echoes");

        // Grum: a minion goes back to its owner's deck, 4 cheaper.
        Game grum = Boss("GILA_BOSS_58h");
        var grYeti = Summon(grum.Player1, "CS2_182");
        int grDeck = grum.Player1.DeckZone.Count;
        Use(grum, grYeti);
        var terrified = grum.Player1.DeckZone.Where(p => p.AppliedEnchantments?.Any(e => e.Card.Id == "GILA_BOSS_58e") == true).ToList();
        Check(grum.Player1.BoardZone.Count == 0 && grum.Player1.DeckZone.Count == grDeck + 1 && terrified.Count == 1
            && terrified[0] == grYeti && terrified[0].Cost == 0, "Terrify: the Yeti itself is in the deck at (0)");

        // Ratcatcher Hannigul: a death feeds the minions beside it.
        Game rat = Boss("GILA_BOSS_67h");
        var ratLeft = Summon(rat.Player1, "CS2_182");
        var ratWisp = Summon(rat.Player1, "CS2_231");
        var ratRight = Summon(rat.Player1, "CS2_182");
        var ratFar = Summon(rat.Player1, "CS2_120");
        Kill(rat, ratWisp);
        Check(ratLeft.AttackDamage == 5 && ratRight.AttackDamage == 5 && ratFar.AttackDamage == 2, "Cannibalism: +1 Attack to the two neighbours only");
        Done();
    }

    [GroupProof("tombs-of-terror-bosses")]
    internal static void Tombs()
    {
        _group = "tombs of terror bosses";
        Failed.Clear();

        // Cardish: a Goblin Bomb; the others +1 Attack.
        Game cardish = Boss("ULDA_BOSS_01h");
        Use(cardish);
        var bomb1 = cardish.Player2.BoardZone.Single(m => m.Card.Id == "BOT_031");
        Check(bomb1.AttackDamage == 0, "Boom Bullets: a 0/2 bomb");
        NextBossTurn(cardish);
        Use(cardish);
        Check(bomb1.AttackDamage == 1 && cardish.Player2.BoardZone.Count(m => m.Card.Id == "BOT_031" && m.AttackDamage == 0) == 1, "Boom Bullets: the old bomb +1");

        // Nash: a minion that died this game.
        Game nash = Boss("ULDA_BOSS_04h");
        Check(Power(nash.Player2) == null, "Belch: needs a dead minion");
        Kill(nash, Summon(nash.Player1, "CS2_231"));
        Use(nash);
        Check(nash.Player2.BoardZone.Any(m => m.Card.Id == "CS2_231"), "Belch: the Wisp");

        // Squeamlish: your minions +1/+1.
        Game squeam = Boss("ULDA_BOSS_07h");
        var sqCroc = Summon(squeam.Player2, "CS2_120");
        var sqYeti = Summon(squeam.Player1, "CS2_182");
        Use(squeam);
        Check(sqCroc.AttackDamage == 3 && sqCroc.Health == 4 && sqYeti.AttackDamage == 4, "Druid of the Rat: friendly only");

        // Demolisher: 4 Armor under 10, else 2.
        Game demo = Boss("ULDA_BOSS_09h");
        Use(demo);
        Check(demo.Player2.Hero.Armor == 4, "Armor Repairs: 4 under 10");
        demo.Player2.Hero.Armor = 12;
        NextBossTurn(demo);
        Use(demo);
        Check(demo.Player2.Hero.Armor == 14, "Armor Repairs: 2 at 10 or more");

        // Terraviss: a Rogue spell or weapon.
        Game terra = Boss("ULDA_BOSS_10h");
        Use(terra);
        var loot = LastInHand(terra.Player2).Card;
        Check(loot.Class == CardClass.ROGUE && (loot.Type == CardType.SPELL || loot.Type == CardType.WEAPON), "Well Equipped: " + loot.Id);

        // R.O.B.O.L.D.: summoning a Mech deals 2 to a random enemy.
        Game robold = Boss("ULDA_BOSS_11h");
        Play(robold, robold.Player2, "CS2_120");
        Check(robold.Player1.Hero.Damage == 0, "Unstable Weaponry: not for a Beast");
        Play(robold, robold.Player2, "GVG_085");
        Check(robold.Player1.Hero.Damage == 2, "Unstable Weaponry: Annoy-o-Tron, 2 to the enemy hero");

        // Scalesnout: a Poisonous Snake.
        Game scales = Boss("ULDA_BOSS_13h");
        Use(scales);
        Check(scales.Player2.BoardZone.Any(m => m.Card.Id == "EX1_554t" && m.Poisonous), "Snakeshot: a Poisonous Snake");

        // Lt. Herring: Murlocs get Rush.
        Game herring = Boss("ULDA_BOSS_15h");
        Check(Power(herring.Player2) == null, "Puffertrooper: needs a Murloc");
        var raider = Summon(herring.Player2, "CS2_168");
        var hCroc = Summon(herring.Player2, "CS2_120");
        Use(herring);
        Check(raider.IsRush && !hCroc.IsRush, "Puffertrooper: the Murloc only");

        // Battrund: played minions get Reborn.
        Game batt = Boss("ULDA_BOSS_16h");
        var played = (Minion)Play(batt, batt.Player2, "CS2_120");
        Check(played[GameTag.REBORN] == 1, "Under Wraps: Reborn");

        // Ichabod: a Leper Gnome with Rush.
        Game icha = Boss("ULDA_BOSS_17h");
        Use(icha);
        Check(icha.Player2.BoardZone.Any(m => m.Card.Id == "EX1_029" && m.IsRush), "Spreading the Curse: a Rush Leper Gnome");

        // Twizzleflux: "Deathrattle: 2 to the enemy hero".
        Game twizz = Boss("ULDA_BOSS_18h");
        var twCroc = Summon(twizz.Player2, "CS2_120");
        Use(twizz, twCroc);
        Kill(twizz, twCroc);
        Check(twizz.Player1.Hero.Damage == 2, "Plagued Horde: 2 to the enemy hero");

        // Sothis: two Mogu Cultists.
        Game sothis = Boss("ULDA_BOSS_19h");
        Use(sothis);
        Check(sothis.Player2.BoardZone.Count(m => m.Card.Id == "ULD_705") == 2, "Titan Ritual: two Cultists");

        // Colossus: 1 to damaged minions.
        Game colo = Boss("ULDA_BOSS_22h");
        var hurt = Summon(colo.Player1, "CS2_182");
        var whole = Summon(colo.Player1, "CS2_182");
        Check(Power(colo.Player2) == null, "Power of Wrath: needs a damaged minion");
        hurt.Damage = 1;
        Use(colo);
        Check(hurt.Damage == 2 && whole.Damage == 0, "Power of Wrath: the damaged one");

        // Skarik: Beasts in hand cost (1) less.
        Game skarik = Boss("ULDA_BOSS_23h");
        Use(skarik);
        Check(skarik.Player2.HandZone.Where(p => p.Card.IsRace(Race.BEAST)).All(p => p.Cost == 1), "Hatching Time: Crocolisks at (1)");

        // Suspicious Palm Tree: two Treants to hand.
        Game palm = Boss("ULDA_BOSS_24h");
        int pHand = palm.Player2.HandZone.Count;
        Use(palm);
        Check(palm.Player2.HandZone.Count(p => p.Card.Id == "EX1_158t") == Math.Min(2, 10 - pHand), "Corrupted Oasis: two Treants");

        // Zenda: a Plated Beetle.
        Game zenda = Boss("ULDA_BOSS_25h");
        Use(zenda);
        Check(zenda.Player2.BoardZone.Any(m => m.Card.Id == "LOOT_413"), "Beetle Stampede: a Plated Beetle");

        // Thudd: 2 split among enemy minions.
        Game thudd = Boss("ULDA_BOSS_26h");
        var t1 = Summon(thudd.Player1, "CS2_182");
        var t2 = Summon(thudd.Player1, "CS2_182");
        Use(thudd);
        Check(t1.Damage + t2.Damage == 2 && thudd.Player1.Hero.Damage == 0, "Gatling Wand: 2 among minions");

        // Ol' Toomba: a copy of a card in the player's hand.
        Game toomba = Boss("ULDA_BOSS_27h");
        int toP1 = toomba.Player1.HandZone.Count;
        Use(toomba);
        Check(LastInHand(toomba.Player2).Card.Id == "CS2_182" && toomba.Player1.HandZone.Count == toP1, "Treasure Hunter: a copied Yeti");

        // Ozara: Overload summons a Dust Devil.
        Game ozara = Boss("ULDA_BOSS_29h");
        Play(ozara, ozara.Player2, "EX1_238", ozara.Player1.Hero);
        Check(ozara.Player2.BoardZone.Any(m => m.Card.Id == "EX1_243"), "Mother of Sand: a Dust Devil");

        // Ermavar: a spell deals 2 split among enemies.
        Game erma = Boss("ULDA_BOSS_30h");
        Play(erma, erma.Player2, "GAME_005");
        Check(erma.Player1.Hero.Damage == 2, "Fireshaper: 2 to the only enemy");

        // Pillager Drasar: +1/+1, Divine Shield or Taunt.
        Game drasar = Boss("ULDA_BOSS_31h");
        var dCroc = Summon(drasar.Player2, "CS2_120");
        Use(drasar, dCroc);
        Check((dCroc.AttackDamage == 3 && dCroc.Health == 4) ^ dCroc.HasDivineShield ^ dCroc.HasTaunt, "Pillaged Relics: one of the three");

        // Edra: a Lifesteal Wisp.
        Game edra = Boss("ULDA_BOSS_32h");
        Use(edra);
        Check(edra.Player2.BoardZone.Any(m => m.Card.Id == "CS2_231" && m.HasLifeSteal), "Whispering Sentinel: a Lifesteal Wisp");

        // Dovo Fastfuse: 4 split among all characters.
        Game dovo = Boss("ULDA_BOSS_34h");
        Use(dovo);
        Check(dovo.Player1.Hero.Damage + dovo.Player2.Hero.Damage == 4, "Tomb Boomin': 4 among the heroes");

        // Alda Petrik: draw a minion; a Beast comes twice.
        Game alda = Boss("ULDA_BOSS_41h");
        int aHand = alda.Player2.HandZone.Count, aDeck = alda.Player2.DeckZone.Count;
        Use(alda);
        Check(alda.Player2.HandZone.Count == aHand + 2 && alda.Player2.DeckZone.Count == aDeck - 1, "Running Wild: a Crocolisk and a copy");

        // Jolene: a copy of a spell in the player's hand, (2) less.
        Game jolene = Boss("ULDA_BOSS_43h", new[] { "CS2_029" });
        Use(jolene);
        var spoiled = LastInHand(jolene.Player2);
        Check(spoiled.Card.Id == "CS2_029" && spoiled.Cost == 2, "Spoil the Ending: Fireball at (2)");

        // Belloc: the player's spell is copied to the boss's hand.
        Game belloc = Boss("ULDA_BOSS_45h");
        End(belloc);
        Play(belloc, belloc.Player1, "GAME_005");
        Check(LastInHand(belloc.Player2).Card.Id == "GAME_005", "Reliquary's Relics: a Coin");

        // Wildtooth: the lowest-Health minion dies.
        Game wild = Boss("ULDA_BOSS_46h");
        var wWisp = Summon(wild.Player1, "CS2_231");
        var wYeti2 = Summon(wild.Player1, "CS2_182");
        Use(wild);
        Check(wWisp.IsDead && !wYeti2.IsDead, "Maw of the Desert: the Wisp");

        // Totally Normal Jar: a 1/1 copy.
        Game jar = Boss("ULDA_BOSS_47h");
        Use(jar, Summon(jar.Player1, "CS2_182"));
        Check(jar.Player2.BoardZone.Any(m => m.Card.Id == "CS2_182" && m.AttackDamage == 1 && m.Health == 1), "What's in the Jar?: a 1/1 Yeti");

        // Craz: a Demon costing (3) or less.
        Game craz = Boss("ULDA_BOSS_49h");
        Use(craz);
        Check(craz.Player2.BoardZone.Count == 1 && craz.Player2.BoardZone[0].Card.IsRace(Race.DEMON) && craz.Player2.BoardZone[0].Card.Cost <= 3, "Demon Emissary: a small Demon");

        // Taskmaster Maru: a Lackey.
        Game maru = Boss("ULDA_BOSS_53h");
        Use(maru);
        Check(TombsOfTerrorBosses.Lackeys.Contains(LastInHand(maru.Player2).Card.Id), "E.V.I.L. Conscription: a Lackey");

        // Janak: 1 damage and Charge.
        Game janak = Boss("ULDA_BOSS_54h");
        var jCroc = Summon(janak.Player2, "CS2_120");
        Use(janak, jCroc);
        Check(jCroc.Damage == 1 && jCroc.HasCharge, "Cavalry of E.V.I.L.: 1 damage, Charge");

        // Water-Toting Murlocs: 2 Health to all Murlocs.
        Game water = Boss("ULDA_BOSS_55h");
        var murk = Summon(water.Player2, "EX1_062");
        var wCroc = Summon(water.Player2, "CS2_120");
        murk.Damage = 3; wCroc.Damage = 2;
        Use(water);
        Check(murk.Damage == 1 && wCroc.Damage == 2, "Fish Food: Murlocs only");

        // Sand Puffer Frog: a played 1-Cost minion gets Stealth.
        Game frog = Boss("ULDA_BOSS_56h");
        var raider1 = (Minion)Play(frog, frog.Player2, "CS2_168");
        var croc1 = (Minion)Play(frog, frog.Player2, "CS2_120");
        Check(raider1.HasStealth && !croc1.HasStealth, "Sandy Surprise: the 1-Cost one");

        // Winged Guardian: set to 3/3.
        Game guard = Boss("ULDA_BOSS_57h");
        var guYeti = Summon(guard.Player1, "CS2_182");
        Use(guard, guYeti);
        Check(guYeti.AttackDamage == 3 && guYeti.Health == 3, "Titan's Beast: 3/3");

        // Dire Bat: 2 damage; a kill heals 5.
        Game bat = Boss("ULDA_BOSS_59h");
        bat.Player2.Hero.Damage = 6;
        var bRaider = Summon(bat.Player1, "CS2_168");
        Use(bat, bRaider);
        Check(bRaider.IsDead && bat.Player2.Hero.Damage == 1, "Food Chain: a kill heals 5");

        // Zaraam: 1 damage, +1 per friendly death since its last use (remix 8.95).
        Game zaraam = Boss("ULDA_BOSS_60h");
        Use(zaraam);
        Check(zaraam.Player1.Hero.Damage == 1, "Forbidden Power: 1 at first");
        Kill(zaraam, Summon(zaraam.Player2, "CS2_120"));
        Kill(zaraam, Summon(zaraam.Player1, "CS2_120"));
        NextBossTurn(zaraam);
        int zDamage = zaraam.Player1.Hero.Damage;
        Use(zaraam);
        Check(zaraam.Player1.Hero.Damage == zDamage + 2, "Forbidden Power: 2 after one friendly death");
        NextBossTurn(zaraam);
        zDamage = zaraam.Player1.Hero.Damage;
        Use(zaraam);
        Check(zaraam.Player1.Hero.Damage == zDamage + 1, "Forbidden Power: back to 1 after a use");

        // Thrud: a copy of a card from the player's deck, which stays whole (remix 9.2).
        Game thrud = Boss("ULDA_BOSS_65h");
        int thDeck = thrud.Player1.DeckZone.Count, thHand = thrud.Player2.HandZone.Count;
        Use(thrud);
        Check(thrud.Player1.DeckZone.Count == thDeck && thrud.Player2.HandZone.Count == thHand + 1
            && LastInHand(thrud.Player2).Card.Id == "CS2_182" && LastInHand(thrud.Player2).Controller == thrud.Player2, "Ogre-Sized Thief: a copy of a Yeti");

        // Weaponized Wasp: 1 damage per friendly Beast.
        Game wasp = Boss("ULDA_BOSS_68h");
        var waYeti = Summon(wasp.Player1, "CS2_182");
        Check(Power(wasp.Player2, waYeti) == null, "\"Upgraded\" Fauna: needs a Beast");
        Summon(wasp.Player2, "CS2_120");
        Summon(wasp.Player2, "CS2_120");
        Use(wasp, waYeti);
        Check(waYeti.Damage == 2, "\"Upgraded\" Fauna: 2 Beasts, 2 damage");

        // Rajh: Spell Damage +3 this turn.
        Game rajh = Boss("ULDA_BOSS_70h");
        Use(rajh);
        Check(rajh.Player2.CurrentSpellPower == 3, "Lord of the Sun: Spell Damage +3");
        Play(rajh, rajh.Player2, "CS2_029", rajh.Player1.Hero);
        Check(rajh.Player1.Hero.Damage == 9, "Lord of the Sun: Fireball for 9");
        End(rajh);
        Check(rajh.Player2.CurrentSpellPower == 0, "Lord of the Sun: this turn only");

        // Ammunae: a minion back to full.
        Game ammu = Boss("ULDA_BOSS_71h");
        var amYeti = Summon(ammu.Player1, "CS2_182");
        amYeti.Damage = 3;
        Use(ammu, amYeti);
        Check(amYeti.Damage == 0, "Lord of Life: full Health");

        // General Husam: your minions have Rush.
        Game husam = Boss("ULDA_BOSS_73h");
        var huCroc = Summon(husam.Player2, "CS2_120");
        var huYeti = Summon(husam.Player1, "CS2_182");
        Check(huCroc.IsRush && !huYeti.IsRush, "Shockwave: friendly Rush");

        // High Prophet Barim: 1 to enemy minions, Lifesteal.
        Game barim = Boss("ULDA_BOSS_74h");
        barim.Player2.Hero.Damage = 5;
        var ba1 = Summon(barim.Player1, "CS2_182");
        var ba2 = Summon(barim.Player1, "CS2_182");
        Use(barim);
        Check(ba1.Damage == 1 && ba2.Damage == 1 && barim.Player2.Hero.Damage == 3, "Burst of Light: 1 each, healed 2");

        // Tarkus: an enemy minion hit by its own Attack.
        Game tarkus = Boss("ULDA_BOSS_76h");
        var taYeti = Summon(tarkus.Player1, "CS2_182");
        Use(tarkus);
        Check(taYeti.Damage == 4, "Noble Champion: 4 to the Yeti");

        // Octosari: 8 or more minions, all destroyed.
        Game octo = Boss("ULDA_BOSS_78h");
        for (int i = 0; i < 4; i++) Summon(octo.Player1, "CS2_182");
        for (int i = 0; i < 3; i++) Summon(octo.Player2, "CS2_120");
        Check(Power(octo.Player2) == null, "Massive Tentacles: not at 7");
        Summon(octo.Player2, "CS2_120");
        Use(octo);
        Check(octo.Player1.BoardZone.Count == 0 && octo.Player2.BoardZone.Count == 0, "Massive Tentacles: all 8 die");

        // Second pass.
        // Dark Ritualist Zafarr: a dead Reborn minion back with 1 Health.
        Game zafarr = Boss("ULDA_BOSS_02h");
        Check(Power(zafarr.Player2) == null, "Mummy Ritual: needs a dead Reborn minion");
        var murmy = Summon(zafarr.Player2, "ULD_217");
        Kill(zafarr, murmy);
        foreach (var m in zafarr.Player2.BoardZone.ToList()) Kill(zafarr, m);
        Use(zafarr);
        var risen = zafarr.Player2.BoardZone.FirstOrDefault(m => m.Card.Id == "ULD_217");
        Check(risen != null && risen.Health == 1, "Mummy Ritual: Micro Mummy back at 1 Health");

        // Vera Ridley: a Lackey gets +1/+1, the next +2/+2.
        Game vera = Boss("ULDA_BOSS_03h");
        var lackey1 = (Minion)Play(vera, vera.Player2, "DAL_613");
        Check(lackey1.AttackDamage == 2 && lackey1.Health == 2, "E.V.I.L. Promotion: +1/+1 first");
        var lackey2 = (Minion)Play(vera, vera.Player2, "DAL_613");
        Check(lackey2.AttackDamage == 3 && lackey2.Health == 3, "E.V.I.L. Promotion: +2/+2 next");
        var notLackey = (Minion)Play(vera, vera.Player2, "CS2_120");
        Check(notLackey.AttackDamage == 2, "E.V.I.L. Promotion: Lackeys only");

        // Glack the Scorpid: a stung minion dies to any damage.
        Game glack = Boss("ULDA_BOSS_05h");
        var glYeti = Summon(glack.Player1, "CS2_182");
        Use(glack, glYeti);
        Check(!glYeti.IsDead, "Venomous Stinger: no damage yet");
        Play(glack, glack.Player2, "CS2_008", glYeti);
        Check(glYeti.IsDead, "Venomous Stinger: Moonfire kills the Yeti");

        // Mister Chu: a hero attack that kills a minion equips a random weapon.
        Game chu = Boss("ULDA_BOSS_06h");
        Play(chu, chu.Player2, "CS2_106");
        var axe = chu.Player2.Hero.Weapon;
        var chWisp = Summon(chu.Player1, "CS2_231");
        var swing = chu.Player2.Options().FirstOrDefault(t => t.PlayerTaskType == PlayerTaskType.HERO_ATTACK && t.Target?.Id == chWisp.Id);
        Check(swing != null && chu.Process(swing), "\"Confiscated\" Goods: the hero attacks the Wisp");
        Check(chWisp.IsDead && chu.Player2.Hero.Weapon != null && chu.Player2.Hero.Weapon != axe, "\"Confiscated\" Goods: a new weapon");

        // Sinkhole: a Sand Trap in the player's deck; drawn, it removes the next two cards.
        Game sink = Boss("ULDA_BOSS_08h");
        int sDeck = sink.Player1.DeckZone.Count;
        Use(sink);
        var trap = sink.Player1.DeckZone.FirstOrDefault(p => p.Card.Id == "ULDA_030");
        Check(trap != null && sink.Player1.DeckZone.Count == sDeck + 1, "Sand Surge: a Sand Trap shuffled in");
        if (trap != null)
        {
            SabberStoneCore.Actions.Generic.Draw(sink.Player1, trap);
            sink.DeathProcessingAndAuraUpdate();
        }
        Check(sink.Player1.DeckZone.Count == sDeck - 3 && !sink.Player1.HandZone.Any(p => p.Card.Id == "ULDA_030"), "Sand Trap: cast when drawn, two cards gone and one drawn");

        // Kham: Stealthed while he has a weapon.
        Game kham = Boss("ULDA_BOSS_20h");
        Check(!kham.Player2.Hero.HasStealth, "Spectral Swordsman: no weapon, no Stealth");
        Play(kham, kham.Player2, "CS2_106");
        Check(kham.Player2.Hero.HasStealth, "Spectral Swordsman: Stealthed with a weapon");
        var khYeti = Summon(kham.Player1, "CS2_182");
        End(kham);
        Check(!kham.Player1.Options().Any(t => t.PlayerTaskType == PlayerTaskType.MINION_ATTACK && t.Target == kham.Player2.Hero), "Spectral Swordsman: the hero cannot be attacked");

        // Illidara Sunsdawn: a Discover card gives every minion +1/+1.
        Game illi = Boss("ULDA_BOSS_21h");
        var ilCroc = Summon(illi.Player2, "CS2_120");
        var ilYeti = Summon(illi.Player1, "CS2_182");
        Play(illi, illi.Player2, "UNG_941");
        Check(ilCroc.AttackDamage == 3 && ilYeti.AttackDamage == 5 && ilYeti.Health == 6, "Staking A Claim: +1/+1 to all");

        // Runaway Ruby: the middle minion of each board (two when even).
        Game ruby = Boss("ULDA_BOSS_33h");
        var ru = new[] { Summon(ruby.Player1, "CS2_182"), Summon(ruby.Player1, "CS2_182"), Summon(ruby.Player1, "CS2_182") };
        var rc = new[] { Summon(ruby.Player2, "CS2_120"), Summon(ruby.Player2, "CS2_120") };
        Use(ruby);
        Check(ru[0].Damage == 0 && ru[1].Damage == 1 && ru[2].Damage == 0 && rc[0].Damage == 1 && rc[1].Damage == 1, "Out of Control: the centre of each board");

        // Earthrager Ptah: a minion with 2 or less Health and its neighbours die.
        Game ptah = Boss("ULDA_BOSS_35h");
        var pt = new[] { Summon(ptah.Player1, "CS2_182"), Summon(ptah.Player1, "CS2_231"), Summon(ptah.Player1, "CS2_182"), Summon(ptah.Player1, "CS2_120") };
        Check(Power(ptah.Player2, pt[0]) == null, "Vengeful Construct: not a 5-Health Yeti");
        Use(ptah, pt[1]);
        Check(pt[0].IsDead && pt[1].IsDead && pt[2].IsDead && !pt[3].IsDead, "Vengeful Construct: the Wisp and both neighbours");

        // Kasa Softspeaker: +1 Attack, three different enemy minions.
        Game kasa = Boss("ULDA_BOSS_36h");
        var ka = new[] { Summon(kasa.Player1, "CS2_182"), Summon(kasa.Player1, "CS2_182"), Summon(kasa.Player1, "CS2_231"), Summon(kasa.Player1, "CS2_120") };
        Use(kasa);
        Check(ka.Count(m => m.Damage > 0 || m.IsDead) == 3 && kasa.Player2.Hero.Damage > 0, "Madness Incarnate: three different minions");
        NextBossTurn(kasa);
        Check(kasa.Player2.Hero.AttackDamage == 0, "Madness Incarnate: +1 Attack this turn only");

        // Sandshaper Rhogi: a copy of an enemy minion in the boss's deck, summoned when drawn.
        Game rhogi = Boss("ULDA_BOSS_42h");
        Use(rhogi, Summon(rhogi.Player1, "CS2_182"));
        var sandYeti = rhogi.Player2.DeckZone.FirstOrDefault(p => p.Card.Id == "CS2_182");
        Check(sandYeti != null, "Sand Shapin': a Yeti in the boss's deck");
        if (sandYeti != null)
        {
            SabberStoneCore.Actions.Generic.Draw(rhogi.Player2, sandYeti);
            rhogi.DeathProcessingAndAuraUpdate();
        }
        Check(rhogi.Player2.BoardZone.Any(m => m.Card.Id == "CS2_182") && !rhogi.Player2.HandZone.Any(p => p.Card.Id == "CS2_182"), "Sand Shapin': summoned when drawn");

        // Trap Room: a Secret from the hand goes up.
        Game room = Boss("ULDA_BOSS_44h");
        Check(Power(room.Player2) == null, "Tricks and Traps: needs a Secret");
        Add(room.Player2, "EX1_554");
        Use(room);
        Check(room.Player2.SecretZone.Count == 1 && !room.Player2.HandZone.Any(p => p.Card.Id == "EX1_554"), "Tricks and Traps: Snake Trap from the hand");

        // Ilza Grimdrum: a minion from each deck, hers attacks.
        Game ilza = Boss("ULDA_BOSS_48h");
        Use(ilza);
        var ilzaCroc = ilza.Player2.GraveyardZone.Concat(ilza.Player2.BoardZone).FirstOrDefault(p => p.Card.Id == "CS2_120") as Minion;
        var ilzaYeti = ilza.Player1.BoardZone.FirstOrDefault(m => m.Card.Id == "CS2_182");
        Check(ilzaCroc != null && ilzaCroc.IsDead && ilzaYeti != null && ilzaYeti.Damage == 2, "Arena Expert: the Crocolisk fights the Yeti");

        // Kasmut: a Reborn minion comes back at full Health.
        Game kasmut = Boss("ULDA_BOSS_51h");
        Kill(kasmut, Summon(kasmut.Player1, "ULD_275"));
        var wraith = kasmut.Player1.BoardZone.FirstOrDefault(m => m.Card.Id == "ULD_275");
        Check(wraith != null && wraith.Damage == 0 && wraith.Health == wraith.BaseHealth, "Tol'vir Necromancy: Bone Wraith back at full Health");

        // Lich Baz'hial: 20 Health at first, 1 less per friendly death.
        Game lich = Boss("ULDA_BOSS_52h");
        lich.Player2.Hero.BaseHealth = 60;
        lich.Player2.Hero.Damage = 50;
        Use(lich);
        Check(lich.Player2.Hero.Damage == 30, "Lich's Phylactery: 20 Health");
        Kill(lich, Summon(lich.Player2, "CS2_120"));
        Kill(lich, Summon(lich.Player1, "CS2_120"));
        NextBossTurn(lich);
        int lDamage = lich.Player2.Hero.Damage;
        Use(lich);
        Check(lich.Player2.Hero.Damage == lDamage - 19, "Lich's Phylactery: 19 after one friendly death");

        // Kyriss: 1 damage that jumps along until something dies.
        Game kyriss = Boss("ULDA_BOSS_61h");
        var kyYeti = Summon(kyriss.Player1, "CS2_182");
        var kyWisp = Summon(kyriss.Player1, "CS2_231");
        Use(kyriss, kyYeti);
        Check(kyYeti.Damage == 1 && kyWisp.IsDead, "Chain Lightning: Yeti, then the Wisp dies");

        // Vessina: spells cost (2) less and Overload (1).
        Game vess = Boss("ULDA_BOSS_63h");
        var vFire = Add(vess.Player2, "CS2_029");
        vess.DeathProcessingAndAuraUpdate();
        Check(vFire.Cost == 2, "Plaguebringer: Fireball at (2)");
        PlayEntity(vess, vess.Player2, vFire, vess.Player1.Hero);
        Check(vess.Player2.OverloadOwed == 1, "Plaguebringer: Overload (1)");

        // Siamat: a 1/4 servant with one keyword.
        Game siamat = Boss("ULDA_BOSS_66h");
        Use(siamat);
        var servant = siamat.Player2.BoardZone.FirstOrDefault(m => m.Card.Id == "ULDA_026");
        Check(servant != null && servant.AttackDamage == 1 && servant.Health == 4
            && (servant.HasTaunt ? 1 : 0) + (servant.IsRush ? 1 : 0) + (servant.HasWindfury ? 1 : 0) + (servant.HasDivineShield ? 1 : 0) == 1, "Masterful Djinn: a 1/4 with one keyword");

        // Isiset: the first spell each turn comes back to the hand.
        Game isiset = Boss("ULDA_BOSS_69h");
        Play(isiset, isiset.Player2, "CS2_025");
        Check(isiset.Player2.HandZone.Count(p => p.Card.Id == "CS2_025") == 1, "Mistress of Magic: a copy of the first spell");
        Play(isiset, isiset.Player2, "CS2_025");
        Check(isiset.Player2.HandZone.Count(p => p.Card.Id == "CS2_025") == 1, "Mistress of Magic: not the second");

        // Setesh: a cursed minion hurts its owner at the end of the owner's turn.
        Game setesh = Boss("ULDA_BOSS_72h");
        Summon(setesh.Player1, "CS2_182");
        int seDamage = setesh.Player1.Hero.Damage;
        Use(setesh);
        End(setesh);
        Check(setesh.Player1.Hero.Damage == seDamage, "Lord of Destruction: not at the boss's turn end");
        End(setesh);
        Check(setesh.Player1.Hero.Damage == seDamage + 2, "Lord of Destruction: 2 at the owner's turn end");

        // Avozu: 1, then 2 if it survives; a kill resets it.
        Game avozu = Boss("ULDA_BOSS_75h");
        var avYeti = Summon(avozu.Player1, "CS2_182");
        Use(avozu, avYeti);
        Check(avYeti.Damage == 1, "Hunt the Weak: 1 at first");
        NextBossTurn(avozu);
        Use(avozu, avYeti);
        Check(avYeti.Damage == 3, "Hunt the Weak: 2 the next time");
        NextBossTurn(avozu);
        Use(avozu, Summon(avozu.Player1, "CS2_231"));
        NextBossTurn(avozu);
        Use(avozu, avYeti);
        Check(avYeti.Damage == 4, "Hunt the Weak: back to 1 after a kill");

        // Gorebite: double the hero's Attack this turn.
        Game gore = Boss("ULDA_BOSS_77h");
        Check(Power(gore.Player2) == null, "Snapping Jaw: needs Attack");
        Play(gore, gore.Player2, "CS2_106");
        Use(gore);
        Check(gore.Player2.Hero.AttackDamage == 6, "Snapping Jaw: 3 to 6");
        NextBossTurn(gore);
        Check(gore.Player2.Hero.AttackDamage == 3, "Snapping Jaw: this turn only");

        // Armadillobot: a friendly Mech gets +2 Attack and attacks an enemy minion.
        Game armadillo = Boss("ULDA_BOSS_79h");
        var arYeti = Summon(armadillo.Player1, "CS2_182");
        var tron = Summon(armadillo.Player2, "GVG_085");
        Check(Power(armadillo.Player2, Summon(armadillo.Player2, "CS2_120")) == null, "Mech \"Pilot\": Mechs only");
        Use(armadillo, tron);
        Check(arYeti.Damage == 3 && !tron.HasDivineShield, "Mech \"Pilot\": Annoy-o-Tron hits the Yeti for 3");
        Done();
    }
}
