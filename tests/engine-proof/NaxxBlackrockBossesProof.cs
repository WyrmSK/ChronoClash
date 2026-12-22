using System;
using System.Linq;
using SabberStoneCore.Enums;
using SabberStoneCore.Model;
using SabberStoneCore.Model.Entities;
using SabberStoneCore.Tasks.PlayerTasks;
using static Core2026Proof;

// Curse of Naxxramas and Blackrock Mountain bosses for the SoloStone remix run (remix/bosses/naxx-brm.md): one check per
// hero power, on the boss's turn (the boss is player 2, the player a Mage with Chillwind Yetis; the boss deck is River
// Crocolisks), and the boss cards whose timing is not plain (Living Bomb, Firesworn, the Brood Afflictions).
internal static class NaxxBlackrockBossesProof
{
    private const string Yeti = "CS2_182", Wisp = "CS2_231", Fireball = "CS2_029";

    private static void Check(bool value, string message) => Core2026Proof.Check(value, "naxx/blackrock bosses: " + message);

    private static PlayerTask Power(Controller player, ICharacter target = null) =>
        player.Options().FirstOrDefault(t => t.PlayerTaskType == PlayerTaskType.HERO_POWER && t.Target?.Id == target?.Id);

    private static Game Boss(string hero, string power, int seed = 11)
    {
        Game game = DungeonRunRound1Proof.Fight(hero, seed);
        Check(game.Player2.Hero.HeroPower.Card.Id == power, hero + ": its hero power " + power);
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

    private static int Count(Controller player, string id) => player.BoardZone.Count(m => m.Card.Id == id);

    [GroupProof("naxx-blackrock-bosses")]
    internal static void Run()
    {
        Naxxramas();
        Blackrock();
    }

    private static void Naxxramas()
    {
        // Anub'Rekhan: Skitter summons a 3/1 Nerubian.
        Game anub = Boss("NAX1_01", "NAX1_04");
        Use(anub);
        Check(anub.Player2.BoardZone.Any(m => m.Card.Id == "NAX1_03" && m.AttackDamage == 3 && m.Health == 1), "Skitter: a 3/1 Nerubian");

        // Faerlina: Rain of Fire fires one 1-damage missile per card in the opponent's hand.
        Game faerlina = Boss("NAX2_01", "NAX2_03");
        var yeti = Summon(faerlina.Player1, Yeti);
        int cards = faerlina.Player1.HandZone.Count, before = faerlina.Player1.Hero.Health;
        Use(faerlina);
        Check(cards > 0 && before - faerlina.Player1.Hero.Health + yeti.Damage == cards, "Rain of Fire: one missile per card in hand");

        // Maexxna: Web Wrap returns a random enemy minion to its owner's hand.
        Game maexxna = Boss("NAX3_01", "NAX3_02");
        Check(Power(maexxna.Player2) == null, "Web Wrap: needs an enemy minion");
        Summon(maexxna.Player1, Yeti);
        int hand = maexxna.Player1.HandZone.Count;
        Use(maexxna);
        Check(maexxna.Player1.BoardZone.Count == 0 && maexxna.Player1.HandZone.Count == hand + 1, "Web Wrap: back to hand");

        // Noth: Raise Dead raises a 1/1 Skeleton for each enemy minion that dies, not for his own.
        Game noth = Boss("NAX4_01", "NAX4_04");
        Kill(noth, Summon(noth.Player2, Yeti));
        Check(Count(noth.Player2, "NAX4_03") == 0, "Raise Dead: not for his own minions");
        Kill(noth, Summon(noth.Player1, Yeti));
        Check(Count(noth.Player2, "NAX4_03") == 1, "Raise Dead: a Skeleton for an enemy minion");

        // Heigan: Eruption deals 2 damage to the left-most enemy minion.
        Game heigan = Boss("NAX5_01", "NAX5_02");
        var left = Summon(heigan.Player1, Yeti);
        var right = Summon(heigan.Player1, Yeti);
        Use(heigan);
        Check(left.Damage == 2 && right.Damage == 0, "Eruption: the left-most enemy minion");

        // Loatheb: Necrotic Aura deals 3 damage to the enemy hero.
        Game loatheb = Boss("NAX6_01", "NAX6_02");
        before = loatheb.Player1.Hero.Health;
        Use(loatheb);
        Check(loatheb.Player1.Hero.Health == before - 3, "Necrotic Aura: 3 damage to the enemy hero");

        // Razuvious: Unbalancing Strike deals 3 damage to a target.
        Game razuvious = Boss("NAX7_01", "NAX7_03");
        before = razuvious.Player1.Hero.Health;
        Use(razuvious, razuvious.Player1.Hero);
        Check(razuvious.Player1.Hero.Health == before - 3, "Unbalancing Strike: 3 damage");

        // Gothik: Harvest draws a card; an Unrelenting Trainee's Deathrattle gives the opponent a Spectral Trainee, which
        // hurts its own hero at the start of its turn.
        Game gothik = Boss("NAX8_01", "NAX8_02");
        hand = gothik.Player2.HandZone.Count;
        Use(gothik);
        Check(gothik.Player2.HandZone.Count == hand + 1, "Harvest: draws a card");
        Kill(gothik, Summon(gothik.Player2, "NAX8_03"));
        Check(Count(gothik.Player1, "NAX8_03t") == 1, "Unrelenting Trainee: a Spectral Trainee for the opponent");
        before = gothik.Player1.Hero.Health;
        End(gothik);
        Check(gothik.Player1.Hero.Health == before - 1, "Spectral Trainee: 1 damage to its own hero at turn start");

        // Four Horsemen: Unholy Shadow draws 2; a Horseman makes Rivendare Immune while it stands.
        Game rivendare = Boss("NAX9_01", "NAX9_06");
        hand = rivendare.Player2.HandZone.Count;
        Use(rivendare);
        Check(rivendare.Player2.HandZone.Count == hand + 2, "Unholy Shadow: draws 2");
        var horseman = Summon(rivendare.Player2, "NAX9_02");
        Check(rivendare.Player2.Hero.IsImmune, "a Horseman: the hero is Immune");
        Kill(rivendare, horseman);
        Check(!rivendare.Player2.Hero.IsImmune, "the Horseman dead: no longer Immune");

        // Patchwerk: Hateful Strike destroys a minion.
        Game patchwerk = Boss("NAX10_01", "NAX10_03");
        yeti = Summon(patchwerk.Player1, Yeti);
        Use(patchwerk, yeti);
        patchwerk.DeathProcessingAndAuraUpdate();
        Check(patchwerk.Player1.BoardZone.Count == 0, "Hateful Strike: destroys a minion");

        // Grobbulus: Poison Cloud deals 1 to all minions and summons one slime if any died.
        Game grobbulus = Boss("NAX11_01", "NAX11_02");
        Summon(grobbulus.Player1, Yeti);
        Use(grobbulus);
        Check(Count(grobbulus.Player2, "NAX11_03") == 0, "Poison Cloud: no death, no slime");
        NextBossTurn(grobbulus);
        Summon(grobbulus.Player1, Wisp);
        Summon(grobbulus.Player1, Wisp);
        Use(grobbulus);
        Check(Count(grobbulus.Player2, "NAX11_03") == 1, "Poison Cloud: one slime when minions die");

        // Gluth: Decimate changes the Health of all minions to 1.
        Game gluth = Boss("NAX12_01", "NAX12_02");
        yeti = Summon(gluth.Player1, Yeti);
        var croc = Summon(gluth.Player2, "CS2_120");
        Use(gluth);
        Check(yeti.Health == 1 && croc.Health == 1 && yeti.AttackDamage == 4, "Decimate: Health 1 on every minion");

        // Thaddius: Polarity Shift swaps Attack and Health.
        Game thaddius = Boss("NAX13_01", "NAX13_02");
        yeti = Summon(thaddius.Player1, Yeti);
        Use(thaddius);
        Check(yeti.AttackDamage == 5 && yeti.Health == 4, "Polarity Shift: 4/5 to 5/4");

        // Kel'Thuzad: Frost Blast deals 2 damage to the enemy hero and Freezes it.
        Game kt = Boss("NAX15_01", "NAX15_02");
        before = kt.Player1.Hero.Health;
        Use(kt);
        Check(kt.Player1.Hero.Health == before - 2 && kt.Player1.Hero.IsFrozen, "Frost Blast: 2 damage and Freeze");
    }

    private static void Blackrock()
    {
        // Coren Direbrew: Pile On! puts a minion from each deck into the battlefield.
        Game coren = Boss("BRMA01_1", "BRMA01_2");
        int deck1 = coren.Player1.DeckZone.Count, deck2 = coren.Player2.DeckZone.Count;
        Use(coren);
        Check(coren.Player1.BoardZone.Count == 1 && coren.Player2.BoardZone.Count == 1
            && coren.Player1.DeckZone.Count == deck1 - 1 && coren.Player2.DeckZone.Count == deck2 - 1, "Pile On!: one minion from each deck");

        // Grimstone: Jeering Crowd summons a 1/1 Taunt Spectator.
        Game grimstone = Boss("BRMA02_1", "BRMA02_2");
        Use(grimstone);
        Check(grimstone.Player2.BoardZone.Any(m => m.Card.Id == "BRMA02_2t" && m.HasTaunt && m.Health == 1), "Jeering Crowd: a Taunt Spectator");

        // Garr: Magma Pulse deals 1 damage to all minions. Firesworn: 1 damage to the enemy hero per Firesworn dead this turn.
        Game garr = Boss("BRMA04_1", "BRMA04_2");
        var yeti = Summon(garr.Player1, Yeti);
        var croc = Summon(garr.Player2, "CS2_120");
        Use(garr);
        Check(yeti.Damage == 1 && croc.Damage == 1, "Magma Pulse: 1 damage to all minions");
        int before = garr.Player1.Hero.Health;
        Kill(garr, Summon(garr.Player2, "BRMA04_3"));
        Check(garr.Player1.Hero.Health == before - 1, "Firesworn alone: 1 damage");
        NextBossTurn(garr);
        var fs = Enumerable.Range(0, 3).Select(_ => Summon(garr.Player2, "BRMA04_3")).ToList();
        before = garr.Player1.Hero.Health;
        foreach (var f in fs) f.ToBeDestroyed = true;
        garr.DeathProcessingAndAuraUpdate();
        Check(garr.Player1.Hero.Health == before - 9, "three Firesworn together: 3 damage each");

        // Baron Geddon: Ignite Mana deals 5 damage only if the opponent left Mana unspent. Living Bomb goes off at the start of
        // his next turn if its minion still lives.
        Game geddon = Boss("BRMA05_1", "BRMA05_2");
        geddon.Player1.BaseMana = 3; geddon.Player1.UsedMana = 3; geddon.Player1.TemporaryMana = 0;
        Check(Power(geddon.Player2) == null, "Ignite Mana: not when all Mana was spent");
        geddon.Player1.UsedMana = 1;
        before = geddon.Player1.Hero.Health;
        Use(geddon);
        Check(geddon.Player1.Hero.Health == before - 5, "Ignite Mana: 5 damage");
        yeti = Summon(geddon.Player1, Yeti);
        croc = Summon(geddon.Player2, "CS2_120");
        Play(geddon, geddon.Player2, "BRMA05_3", yeti);
        before = geddon.Player1.Hero.Health;
        End(geddon);
        Check(geddon.Player1.Hero.Health == before && yeti.Damage == 0, "Living Bomb: nothing on the opponent's turn");
        End(geddon);
        Check(geddon.Player1.Hero.Health == before - 5 && (yeti.ToBeDestroyed || yeti.Zone?.Type == Zone.GRAVEYARD),
            "Living Bomb: 5 damage to all enemies at the start of Geddon's turn");
        Check(croc.Damage == 0, "Living Bomb: Geddon's own minions are spared");

        // Majordomo: summons a 1/3 Flamewaker Acolyte. Ragnaros (his own boss): DIE, INSECT! deals 8 to a random enemy.
        Game domo = Boss("BRMA06_1", "BRMA06_2");
        Use(domo);
        Check(domo.Player2.BoardZone.Any(m => m.Card.Id == "BRMA06_4" && m.AttackDamage == 1 && m.Health == 3), "The Majordomo: a 1/3 Acolyte");
        Game rag = Boss("BRMA06_3", "BRM_027p");
        before = rag.Player1.Hero.Health;
        Use(rag);
        Check(rag.Player1.Hero.Health == before - 8, "DIE, INSECT!: 8 damage to the only enemy");

        // Omokk: ME SMASH destroys a random damaged enemy minion.
        Game omokk = Boss("BRMA07_1", "BRMA07_2");
        yeti = Summon(omokk.Player1, Yeti);
        Check(Power(omokk.Player2) == null, "ME SMASH: needs a damaged enemy minion");
        yeti.Damage = 1;
        Use(omokk);
        omokk.DeathProcessingAndAuraUpdate();
        Check(omokk.Player1.BoardZone.Count == 0, "ME SMASH: destroys it");

        // Drakkisath: Intense Gaze makes every card cost (1) and caps both players at 1 Mana Crystal.
        Game drakk = Boss("BRMA08_1", "BRMA08_2");
        var big = Add(drakk.Player1, Fireball);
        var mine = Add(drakk.Player2, Fireball);
        drakk.DeathProcessingAndAuraUpdate();
        Check(big.Cost == 1 && mine.Cost == 1, "Intense Gaze: every card costs (1)");
        End(drakk);
        Check(drakk.Player1.BaseMana == 1, "Intense Gaze: the opponent is capped at 1 Mana Crystal");
        End(drakk);
        Check(drakk.Player2.BaseMana == 1, "Intense Gaze: the boss is capped too");

        // Rend: each power summons and passes to the next, back to Open the Gates after Dismount.
        Game rend = Boss("BRMA09_1", "BRMA09_2");
        (string power, string token, int count, string next)[] chain = {
            ("BRMA09_2", "BRMA09_2t", 3, "BRMA09_3"), ("BRMA09_3", "BRMA09_3t", 2, "BRMA09_4"),
            ("BRMA09_4", "BRMA09_4t", 1, "BRMA09_5"), ("BRMA09_5", "BRMA09_5t", 1, "BRMA09_2") };
        foreach (var step in chain)
        {
            Check(rend.Player2.Hero.HeroPower.Card.Id == step.power, "Rend: " + step.power + " in turn");
            Use(rend);
            Check(Count(rend.Player2, step.token) == step.count && rend.Player2.Hero.HeroPower.Card.Id == step.next,
                "Rend: " + step.power + " summons and gives " + step.next);
            NextBossTurn(rend);
        }

        // Razorgore: The Rookery grows the Eggs and lays one; an Egg at 4 Health hatches into a Chromatic Drake.
        Game razor = Boss("BRMA10_1", "BRMA10_3");
        for (int i = 0; i < 4; i++)
        {
            Use(razor);
            if (i < 3) NextBossTurn(razor);
        }
        Check(Count(razor.Player2, "BRMA10_5") == 1 && Count(razor.Player2, "BRMA10_4") == 3, "The Rookery: the first Egg hatches on the fourth use");

        // Vaelastrasz: Essence of the Red, each player draws 2.
        Game vael = Boss("BRMA11_1", "BRMA11_2");
        int hand1 = vael.Player1.HandZone.Count, hand2 = vael.Player2.HandZone.Count;
        Use(vael);
        Check(vael.Player1.HandZone.Count == Math.Min(10, hand1 + 2) && vael.Player2.HandZone.Count == Math.Min(10, hand2 + 2), "Essence of the Red: both draw 2");

        // Chromaggus: an Affliction for the opponent at the end of his turn; Red hurts its holder, Blue makes his spells
        // cheaper, Black copies his draws.
        Game chroma = Boss("BRMA12_1", "BRMA12_2");
        hand1 = chroma.Player1.HandZone.Count;
        End(chroma);
        Check(chroma.Player1.HandZone.Count == hand1 + 2 && chroma.Player1.HandZone.Any(p => p.Card.Id.StartsWith("BRMA12_")),
            "Brood Affliction: an Affliction (and the turn's draw) for the opponent");
        foreach (var p in chroma.Player1.HandZone.Where(p => p.Card.Id.StartsWith("BRMA12_")).ToList()) chroma.Player1.HandZone.Remove(p);
        Add(chroma.Player1, "BRMA12_3");
        before = chroma.Player1.Hero.Health;
        End(chroma); End(chroma);
        // His end-of-turn Affliction is random, and a second Red would also go off.
        int reds = chroma.Player1.HandZone.Count(p => p.Card.Id == "BRMA12_3");
        Check(chroma.Player1.Hero.Health == before - reds, "Red: 1 damage to its holder at the start of their turn");
        Add(chroma.Player1, "BRMA12_5");
        var spell = Add(chroma.Player2, Fireball);
        chroma.DeathProcessingAndAuraUpdate();
        Check(spell.Cost == 3, "Blue: Chromaggus' spells cost (1) less");
        Add(chroma.Player1, "BRMA12_6");
        int blacks = chroma.Player1.HandZone.Count(p => p.Card.Id == "BRMA12_6");
        hand2 = chroma.Player2.HandZone.Count;
        SabberStoneCore.Actions.Generic.Draw(chroma.Player2);
        Check(chroma.Player2.HandZone.Count == hand2 + 1 + blacks, "Black: Chromaggus gets a copy of his draw");

        // Nefarian (Victor's true form): Wild Magic adds a spell of the opponent's class.
        Game nef = Boss("BRMA13_3", "BRMA13_4");
        hand2 = nef.Player2.HandZone.Count;
        Use(nef);
        var magic = nef.Player2.HandZone[nef.Player2.HandZone.Count - 1];
        Check(nef.Player2.HandZone.Count == hand2 + 1 && magic is Spell && magic.Card.Class == CardClass.MAGE, "Wild Magic: a Mage spell");

        // Omnotron: Arcanotron -> Toxitron -> Electron -> Magmatron -> Activate!.
        Game omno = Boss("BRMA14_1", "BRMA14_2");
        Use(omno);
        Check(Count(omno.Player2, "BRMA14_3") == 1 && omno.Player1.CurrentSpellPower == 2 && omno.Player2.CurrentSpellPower == 2,
            "Arcanotron: Spell Damage +2 for both players");
        NextBossTurn(omno);
        Use(omno);
        yeti = Summon(omno.Player1, Yeti);
        NextBossTurn(omno);
        Check(Count(omno.Player2, "BRMA14_5") == 1 && yeti.Damage == 1, "Toxitron: 1 damage to the other minions at its turn start");
        Use(omno);
        var cheap = Add(omno.Player1, Fireball);
        omno.DeathProcessingAndAuraUpdate();
        Check(Count(omno.Player2, "BRMA14_7") == 1 && cheap.Cost == 1, "Electron: spells cost (3) less");
        NextBossTurn(omno);
        Use(omno);
        Check(Count(omno.Player2, "BRMA14_9") == 1 && omno.Player2.Hero.HeroPower.Card.Id == "BRMA14_10", "Magmatron, then Activate!");
        before = omno.Player2.Hero.Health;
        Play(omno, omno.Player2, Wisp);
        Check(omno.Player2.Hero.Health == before - 2, "Magmatron: 2 damage to the player who plays a card");
        NextBossTurn(omno);
        int minions = omno.Player2.BoardZone.Count;
        Use(omno);
        Check(omno.Player2.BoardZone.Count == minions + 1, "Activate!: a random Tron");

        // Maloriak: The Alchemist swaps a summoned minion's Attack and Health.
        Game maloriak = Boss("BRMA15_1", "BRMA15_2");
        yeti = Summon(maloriak.Player1, Yeti);
        Check(yeti.AttackDamage == 5 && yeti.Health == 4, "The Alchemist: a summoned 4/5 becomes 5/4");

        // Atramedes: Echolocate equips Dragonteeth, which grows when the opponent plays a card.
        Game atramedes = Boss("BRMA16_1", "BRMA16_2");
        Use(atramedes);
        Check(atramedes.Player2.Hero.Weapon?.Card.Id == "BRMA16_5", "Echolocate: Dragonteeth");
        End(atramedes);
        int attack = atramedes.Player2.Hero.Weapon.AttackDamage;
        Play(atramedes, atramedes.Player1, Wisp);
        Check(atramedes.Player2.Hero.Weapon.AttackDamage == attack + 1, "Dragonteeth: +1 Attack when the opponent plays a card");

        // Nefarian (final): Bone Minions summons two 2/1 Bone Constructs.
        Game nefarian = Boss("BRMA17_2", "BRMA17_5");
        Use(nefarian);
        Check(nefarian.Player2.BoardZone.Count(m => m.Card.Id == "BRMA17_6" && m.AttackDamage == 2 && m.Health == 1) == 2, "Bone Minions: two 2/1s");

        // Snapshots keep a boss game with a passive power and an Affliction in hand.
        Game loaded = Game.LoadSnapshot(chroma.SaveSnapshot());
        Check(HsSim.Canonical.State(loaded) == HsSim.Canonical.State(chroma), "a boss game survives its snapshot");
    }
}
