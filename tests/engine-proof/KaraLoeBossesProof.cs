using System;
using System.Linq;
using SabberStoneCore.Enums;
using SabberStoneCore.Model;
using SabberStoneCore.Model.Entities;
using SabberStoneCore.Tasks.PlayerTasks;
using static Core2026Proof;

// One Night in Karazhan and League of Explorers bosses for the SoloStone remix run (remix/bosses/kara-loe.md): one check per
// hero power, on the boss's turn (the boss is player 2, the player a Mage with Chillwind Yetis; the boss deck is River
// Crocolisks), and the boss cards whose effect is not plain (Romulo, the Rod of the Sun, Tol'vir Hoplite).
internal static class KaraLoeBossesProof
{
    private const string Yeti = "CS2_182", Wisp = "CS2_231", Fireball = "CS2_029", Croc = "CS2_120";

    private static void Check(bool value, string message) => Core2026Proof.Check(value, "kara/loe bosses: " + message);

    private static PlayerTask Power(Controller player, ICharacter target = null) =>
        player.Options().FirstOrDefault(t => t.PlayerTaskType == PlayerTaskType.HERO_POWER && t.Target?.Id == target?.Id);

    private static Game Boss(string hero, string power, int seed = 11, string[] board = null)
    {
        Game game = DungeonRunRound1Proof.Fight(hero, seed, board);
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

    [GroupProof("kara-loe-bosses")]
    internal static void Run()
    {
        Karazhan();
        Explorers();
        Unleashed();
    }

    private static void Karazhan()
    {
        // Prince Malchezaar: Legion summons a 6/6 Abyssal; Shadow Bolt Volley hits three random enemies for 4; Demonic
        // Presence draws 2 and gives 10 Armor.
        Game malchezaar = Boss("KARA_13_06", "KARA_13_13");
        Use(malchezaar);
        Check(malchezaar.Player2.BoardZone.Any(m => m.Card.Id == "KARA_00_02a" && m.AttackDamage == 6 && m.Health == 6), "Legion: a 6/6 Abyssal");
        NextBossTurn(malchezaar);
        foreach (var _ in Enumerable.Range(0, 3)) Summon(malchezaar.Player1, Yeti);
        int before = malchezaar.Player1.Hero.Health;
        Play(malchezaar, malchezaar.Player2, "KARA_13_11");
        int hit = malchezaar.Player1.BoardZone.Sum(m => m.Damage) + before - malchezaar.Player1.Hero.Health;
        Check(hit == 12, "Shadow Bolt Volley: 4 damage to three random enemies");
        int hand = malchezaar.Player2.HandZone.Count;
        Play(malchezaar, malchezaar.Player2, "KARA_13_12");
        Check(malchezaar.Player2.HandZone.Count == Math.Min(10, hand + 2) && malchezaar.Player2.Hero.Armor == 10, "Demonic Presence: draw 2, 10 Armor");

        // Medivh: Brilliance draws 3; Mage Armor gives 10 Armor; Evocation gives 5 Mana Crystals this turn.
        Game medivh = Boss("KARA_00_03", "KARA_00_04H");
        hand = medivh.Player2.HandZone.Count;
        Use(medivh);
        Check(medivh.Player2.HandZone.Count == Math.Min(10, hand + 3), "Brilliance: draw 3");
        Play(medivh, medivh.Player2, "KARA_00_09");
        Check(medivh.Player2.Hero.Armor == 10, "Mage Armor: 10 Armor");
        Play(medivh, medivh.Player2, "KARA_00_11");
        Check(medivh.Player2.TemporaryMana == 5, "Evocation: 5 more Mana this turn");

        // Big Bad Wolf: Trembling makes enemy minions 1/1 and their minion cards cost (1), not their spells nor his own.
        Game wolf = Boss("KARA_05_01h", "KARA_05_01hp");
        var yeti = Summon(wolf.Player1, Yeti);
        var croc = Summon(wolf.Player2, Croc);
        var card = Add(wolf.Player1, Yeti);
        var spell = Add(wolf.Player1, Fireball);
        var own = Add(wolf.Player2, Yeti);
        wolf.DeathProcessingAndAuraUpdate();
        Check(yeti.AttackDamage == 1 && yeti.Health == 1 && croc.AttackDamage == 2 && croc.Health == 3, "Trembling: enemy minions are 1/1");
        Check(card.Cost == 1 && spell.Cost == 4 && own.Cost == 4, "Trembling: enemy minion cards cost (1)");
        Check(Power(wolf.Player2) == null, "Trembling: passive");

        // Julianne: True Love summons Romulo, who makes her Immune; not again while he stands.
        Game julianne = Boss("KARA_06_02", "KARA_06_03hp");
        Use(julianne);
        var romulo = julianne.Player2.BoardZone.FirstOrDefault(m => m.Card.Id == "KARA_06_01");
        Check(romulo != null && julianne.Player2.Hero.IsImmune, "True Love: Romulo, and Julianne is Immune");
        NextBossTurn(julianne);
        Check(Power(julianne.Player2) == null, "True Love: not while Romulo stands");
        Kill(julianne, romulo);
        Check(!julianne.Player2.Hero.IsImmune && Power(julianne.Player2) != null, "Romulo dead: no longer Immune, True Love again");

        // The Curator: Gallery Protection gives his hero Taunt; Murloc Escaping! summons a random Murloc.
        Game curator = Boss("KARA_07_01", "KARA_07_02");
        Check(Power(curator.Player2) == null, "Gallery Protection: passive");
        var guard = Summon(curator.Player2, Croc);
        var attacker = Summon(curator.Player1, Yeti);
        attacker.IsExhausted = false;
        Check(attacker.ValidAttackTargets.Count() == 1 && attacker.ValidAttackTargets.Single() == curator.Player2.Hero,
            "Gallery Protection: his hero has Taunt, his minions can't be attacked");
        End(curator);
        var attacks = curator.Player1.Options().Where(t => t.PlayerTaskType == PlayerTaskType.MINION_ATTACK && t.Source?.Id == attacker.Id).ToList();
        Check(attacks.Count == 1 && attacks[0].Target?.Id == curator.Player2.Hero.Id, "Gallery Protection: the options agree");
        // A player's report: a minion with Rush can't attack his hero, so it goes past him to his minions, but not past a Taunt minion.
        var rusher = (Minion)Entity.FromCard(curator.Player1, Cards.All.First(c => c.Type == CardType.MINION && c.Rush && !c.Taunt && c.Cost <= 3 && c.Implemented), zone: curator.Player1.HandZone);
        Mana(curator);
        Check(curator.Process(PlayCardTask.Any(curator.Player1, rusher)) && rusher.AttackableByRush, "a Rush minion is played: " + rusher.Card.Id);
        int[] Rushes() => curator.Player1.Options().Where(t => t.PlayerTaskType == PlayerTaskType.MINION_ATTACK && t.Source?.Id == rusher.Id).Select(t => t.Target.Id).OrderBy(id => id).ToArray();
        Check(Rushes().SequenceEqual(new[] { guard.Id }) && Rushes().SequenceEqual(rusher.ValidAttackTargets.Select(t => t.Id)), "Rush goes past a hero with Taunt to his minion");
        guard.HasTaunt = false; var plain = guard; var wall = Summon(curator.Player2, Croc); wall.HasTaunt = true;
        Check(Rushes().SequenceEqual(new[] { wall.Id }) && plain.Zone == curator.Player2.BoardZone, "but not past a Taunt minion");
        Kill(curator, wall);
        Check(curator.Process(MinionAttackTask.Any(curator.Player1, rusher, guard)), "and the attack goes through");
        if (guard.Zone == curator.Player2.BoardZone) Kill(curator, guard);
        // A player's report: with Kayn Sunfury his Taunt is ignored; once Kayn is gone it is back.
        foreach (string kaynId in new[] { "BT_187", "CORE_BT_187" })
        {
            var prey = Summon(curator.Player2, Croc); var plainOne = Summon(curator.Player1, Yeti); plainOne.IsExhausted = false;
            int[] Attacks() => curator.Player1.Options().Where(t => t.PlayerTaskType == PlayerTaskType.MINION_ATTACK && t.Source?.Id == plainOne.Id).Select(t => t.Target.Id).OrderBy(id => id).ToArray();
            int[] hero = { curator.Player2.Hero.Id }, both = new[] { curator.Player2.Hero.Id, prey.Id }.OrderBy(id => id).ToArray();
            Check(Attacks().SequenceEqual(hero), "without Kayn only his hero, " + kaynId);
            Mana(curator); curator.Player1.BaseMana = 10; curator.Player1.UsedMana = 0;
            var kayn = (Minion)Entity.FromCard(curator.Player1, Cards.FromId(kaynId), zone: curator.Player1.HandZone);
            Check(curator.Process(PlayCardTask.Any(curator.Player1, kayn)) && Attacks().SequenceEqual(both), "with Kayn, anyone");
            Check(curator.Process(MinionAttackTask.Any(curator.Player1, kayn, prey)), "Kayn attacks past his hero");
            if (kayn.Zone == curator.Player1.BoardZone) Kill(curator, kayn);
            if (prey.Zone != curator.Player2.BoardZone) prey = Summon(curator.Player2, Croc);
            Check(Attacks().SequenceEqual(hero) && plainOne.ValidAttackTargets.Single() == curator.Player2.Hero, "Kayn dead: only his hero again");
            Kill(curator, prey); Kill(curator, plainOne);
        }
        End(curator);
        Mana(curator);
        Play(curator, curator.Player2, "KARA_07_03");
        var escaped = curator.Player2.BoardZone.FirstOrDefault();
        Check(escaped != null && escaped.Card.IsRace(Race.MURLOC), "Murloc Escaping!: a random Murloc");

        // The Crone: Dorothee starts on the player's side. Twister can't be used while she is alive; then it deals 20 damage to
        // the enemy hero. Dorothee gives the minions to her left Charge, to her right Taunt.
        Game crone = Boss("KARA_04_01h", "KARA_04_02hp");
        var dorothee = crone.Player1.BoardZone.FirstOrDefault(m => m.Card.Id == "KARA_04_01");
        Check(dorothee != null && Count(crone.Player2, "KARA_04_01") == 0, "Dorothee starts on the player's side");
        Check(Power(crone.Player2) == null, "Twister: not while Dorothee is alive");
        End(crone);
        var right = Summon(crone.Player1, Yeti);
        var left = (Minion)Entity.FromCard(crone.Player1, Cards.FromId(Yeti));
        SabberStoneCore.Actions.Generic.SummonBlock(crone, left, 0, null);
        crone.DeathProcessingAndAuraUpdate();
        Check(left.ZonePosition < dorothee.ZonePosition && dorothee.ZonePosition < right.ZonePosition, "Dorothee: one minion on each side");
        Check(left.HasCharge && !left.HasTaunt && right.HasTaunt && !right.HasCharge && !dorothee.HasTaunt && !dorothee.HasCharge,
            "Dorothee: Charge to her left, Taunt to her right");
        Check(!left.IsExhausted && right.IsExhausted, "Dorothee: Charge lets the minion just put to her left attack");
        Kill(crone, left);
        Check(!right.HasCharge && right.HasTaunt, "Dorothee: the right side keeps Taunt");
        Kill(crone, dorothee);
        crone.DeathProcessingAndAuraUpdate();
        Check(!right.HasTaunt, "Dorothee dead: no more Taunt");
        End(crone);
        Mana(crone);
        int untouched = crone.Player1.Hero.Health;
        Use(crone);
        Check(crone.Player1.Hero.Health == untouched - 20, "Twister: 20 damage once Dorothee is dead");

        // Terestian Illhoof: Dark Pact lets only Icky Imps damage him (fatigue still does). An Icky Imp resummons itself when it
        // dies and Illhoof loses 2 Health. Many Imps!, Summon Kil'rek, Shadow Volley (3 to non-Demons), Steal Life.
        Game illhoof = Boss("KARA_09_01", "KARA_09_04");
        var ill = illhoof.Player2.Hero;
        Check(Power(illhoof.Player2) == null, "Dark Pact: passive");
        int hp = ill.Health;
        Play(illhoof, illhoof.Player2, Fireball, ill);
        Check(ill.Health == hp, "Dark Pact: a Fireball does nothing to him");
        var imp = Summon(illhoof.Player2, "KARA_09_03a");
        Kill(illhoof, imp);
        Check(Count(illhoof.Player2, "KARA_09_03a") == 1 && ill.Health == hp - 2, "Icky Imp: resummoned, and Illhoof loses 2 Health");
        SabberStoneCore.Actions.Generic.DamageCharFunc(ill, ill, 3, false);
        Check(ill.Health == hp - 5, "Dark Pact: fatigue (the hero as its own source) still hurts him");
        Play(illhoof, illhoof.Player2, "KARA_09_03");
        Check(Count(illhoof.Player2, "KARA_09_03a") == 3, "Many Imps!: 2 Icky Imps");
        Play(illhoof, illhoof.Player2, "KARA_09_05");
        Check(illhoof.Player2.BoardZone.Any(m => m.Card.Id == "KARA_09_08" && m.HasTaunt && m.AttackDamage == 2 && m.Health == 6), "Summon Kil'rek: a 2/6 Taunt");
        yeti = Summon(illhoof.Player1, Yeti);
        Play(illhoof, illhoof.Player2, "KARA_09_06");
        Check(yeti.Damage == 3 && illhoof.Player2.BoardZone.All(m => m.Damage == 0), "Shadow Volley: 3 damage to non-Demon minions only");
        int foe = illhoof.Player1.Hero.Health;
        Play(illhoof, illhoof.Player2, "KARA_09_07", illhoof.Player1.Hero);
        Check(illhoof.Player1.Hero.Health == foe - 5 && ill.Health == hp, "Steal Life: 5 damage, 5 Health back");

        // Netherspite: Nether Rage +3 Attack this turn; Nether Breath sets enemy minions' Health to 1; Empowerment +8 Attack
        // this turn; Terrifying Roar returns an enemy minion to hand.
        Game nether = Boss("KARA_08_01", "KARA_08_02");
        Use(nether);
        Check(nether.Player2.Hero.AttackDamage == 3, "Nether Rage: +3 Attack");
        NextBossTurn(nether);
        Check(nether.Player2.Hero.AttackDamage == 0, "Nether Rage: this turn only");
        yeti = Summon(nether.Player1, Yeti);
        croc = Summon(nether.Player2, Croc);
        Play(nether, nether.Player2, "KARA_08_03");
        Check(yeti.Health == 1 && croc.Health == 3, "Nether Breath: enemy minions' Health to 1");
        Play(nether, nether.Player2, "KARA_08_04");
        Check(nether.Player2.Hero.AttackDamage == 8, "Empowerment: +8 Attack");
        NextBossTurn(nether);
        Play(nether, nether.Player2, "KARA_08_05", yeti);
        Check(nether.Player1.BoardZone.Count == 0 && nether.Player1.HandZone.Any(p => p.Card.Id == Yeti), "Terrifying Roar: back to hand");

        // Nightbane: Manastorm fills both players to 10 Mana Crystals at the start of each turn.
        Game nightbane = Boss("KARA_11_01", "KARA_11_02");
        End(nightbane);
        Check(nightbane.Player1.BaseMana == 10, "Manastorm: the opponent has 10 Mana Crystals");
        End(nightbane);
        Check(nightbane.Player2.BaseMana == 10, "Manastorm: so does Nightbane");

        // Shade of Aran: Ley Lines gives both players Spell Damage +3.
        Game aran = Boss("KARA_12_01", "KARA_12_02");
        Check(aran.Player1.CurrentSpellPower == 3 && aran.Player2.CurrentSpellPower == 3, "Ley Lines: Spell Damage +3 for both");
        // Flame Wreath: when an enemy attacks, 5 damage (8 with Ley Lines) to all other enemies.
        Play(aran, aran.Player2, "KARA_12_03");
        var striker = Summon(aran.Player1, Yeti);
        var bystander = Summon(aran.Player1, Yeti);
        End(aran);
        before = aran.Player1.Hero.Health;
        Attack(aran, striker, aran.Player2.Hero);
        Check(aran.Player2.SecretZone.Count == 0 && bystander.IsDead && striker.Damage == 0 && aran.Player1.Hero.Health == before - 8,
            "Flame Wreath: the other enemies take 8, not the attacker");

        // Nazra Wildaxe: The Horde summons a 3/2 Orc.
        Game nazra = Boss("KARA_13_01", "KARA_13_02");
        Use(nazra);
        Check(nazra.Player2.BoardZone.Any(m => m.Card.Id == "KARA_13_03" && m.AttackDamage == 3 && m.Health == 2), "The Horde: a 3/2 Orc");
    }

    private static void Explorers()
    {
        // Sun Raider Phaerix: he starts with the Rod of the Sun, which makes its controller Immune; when it dies, the opponent
        // gets it. Tol'vir Hoplite hits both heroes for 5 when it dies.
        Game phaerix = Boss("LOEA01_01", "LOEA01_02", board: new[] { "LOEA01_11" });
        var rod = phaerix.Player2.BoardZone.FirstOrDefault(m => m.Card.Id == "LOEA01_11");
        Check(rod != null && phaerix.Player2.Hero.IsImmune && !phaerix.Player1.Hero.IsImmune, "Rod of the Sun: Phaerix is Immune");
        Check(Power(phaerix.Player2) == null, "Blessings of the Sun: passive");
        Kill(phaerix, rod);
        Check(Count(phaerix.Player1, "LOEA01_11") == 1 && phaerix.Player1.Hero.IsImmune && !phaerix.Player2.Hero.IsImmune,
            "Rod of the Sun: surrendered to the opponent, who is now Immune");
        int before1 = phaerix.Player1.Hero.Health, before2 = phaerix.Player2.Hero.Health;
        Kill(phaerix, Summon(phaerix.Player2, "LOEA01_12"));
        Check(phaerix.Player1.Hero.Health == before1 && phaerix.Player2.Hero.Health == before2 - 5, "Tol'vir Hoplite: 5 to both heroes (the Immune one spared)");

        int hand1, hand2;
        // Zinaar: Djinn's Intuition draws a card and gives the opponent a Wish. The Wishes: Power (Discover a spell), Valor
        // (a (4)-Cost card), Glory (a minion), More Wishes (2 Wishes), Companionship (Huffer, Leokk or Misha).
        string[] wishes = { "LOEA02_03", "LOEA02_04", "LOEA02_05", "LOEA02_06", "LOEA02_10" };
        Game zinaar = Boss("LOEA02_01", "LOEA02_02");
        hand1 = zinaar.Player1.HandZone.Count; hand2 = zinaar.Player2.HandZone.Count;
        Use(zinaar);
        Check(zinaar.Player2.HandZone.Count == hand2 + 1 && zinaar.Player1.HandZone.Count == hand1 + 1
            && wishes.Contains(zinaar.Player1.HandZone.Last().Card.Id), "Djinn's Intuition: draw, and a Wish for the opponent");
        End(zinaar);
        foreach (var (wish, kind) in new[] { ("LOEA02_03", "spell"), ("LOEA02_04", "cost 4"), ("LOEA02_05", "minion"), ("LOEA02_10", "companion") })
        {
            Play(zinaar, zinaar.Player1, wish);
            var choice = zinaar.Player1.Choice;
            Check(choice != null && choice.Choices.Count > 0, wish + ": a Discover");
            var offered = choice.Choices.Select(id => zinaar.IdEntityDic[id].Card).ToList();
            Check(kind == "spell" ? offered.All(c => c.Type == CardType.SPELL)
                : kind == "cost 4" ? offered.All(c => c.Cost == 4)
                : kind == "minion" ? offered.All(c => c.Type == CardType.MINION)
                : offered.Count == 3 && offered.Select(c => c.Id).OrderBy(i => i).SequenceEqual(new[] { "NEW1_032", "NEW1_033", "NEW1_034" }),
                wish + ": the offer is a " + kind);
            int held = zinaar.Player1.HandZone.Count;
            Check(zinaar.Process(ChooseTask.Pick(zinaar.Player1, choice.Choices[0])) && zinaar.Player1.HandZone.Count == held + 1, wish + ": the pick goes to the hand");
        }
        zinaar = Boss("LOEA02_01", "LOEA02_02");
        End(zinaar);
        hand1 = zinaar.Player1.HandZone.Count + 1;
        Play(zinaar, zinaar.Player1, "LOEA02_06");
        Check(zinaar.Player1.HandZone.Count == hand1 + 1 && zinaar.Player1.HandZone.Skip(hand1 - 1).All(p => wishes.Contains(p.Card.Id)), "Wish for More Wishes: 2 Wishes");

        // Chieftain Scarvash starts with Trogg Hate Minions! and swaps at the start of each of his turns, so his first turn
        // already has Trogg Hate Spells! (enemy spells cost (2) more), the next Trogg Hate Minions! again.
        Game scarvash = Boss("LOEA05_01", "LOEA05_02");
        var minion = Add(scarvash.Player1, Yeti);
        var spell = Add(scarvash.Player1, Fireball);
        scarvash.DeathProcessingAndAuraUpdate();
        Check(scarvash.Player2.Hero.HeroPower.Card.Id == "LOEA05_03" && minion.Cost == 4 && spell.Cost == 6, "Trogg Hate Spells!: enemy spells cost (2) more");
        NextBossTurn(scarvash);
        scarvash.DeathProcessingAndAuraUpdate();
        Check(scarvash.Player2.Hero.HeroPower.Card.Id == "LOEA05_02" && minion.Cost == 6 && spell.Cost == 4, "Trogg Hate Minions!: then enemy minions");
        NextBossTurn(scarvash);
        Check(scarvash.Player2.Hero.HeroPower.Card.Id == "LOEA05_03", "Trogg Hate: one swap per turn");

        // Archaedas: Stonesculpting summons a 0/2 Statue for both players. Animate Earthen gives his minions +1/+1 and Taunt.
        Game archaedas = Boss("LOEA08_01", "LOEA06_02");
        Use(archaedas);
        Check(Count(archaedas.Player1, "LOEA06_02t") == 1 && Count(archaedas.Player2, "LOEA06_02t") == 1, "Stonesculpting: a Statue for both");
        Play(archaedas, archaedas.Player2, "LOEA06_03");
        var statue = archaedas.Player2.BoardZone.First(m => m.Card.Id == "LOEA06_02t");
        var theirs = archaedas.Player1.BoardZone.First(m => m.Card.Id == "LOEA06_02t");
        Check(statue.AttackDamage == 1 && statue.Health == 3 && statue.HasTaunt && theirs.Health == 2, "Animate Earthen: his minions +1/+1 and Taunt");

        // Lord Slitherspear: Getting Hungry summons a 1/1 Hungry Naga. Slithering Archer pings.
        Game slither = Boss("LOEA09_1", "LOEA09_3");
        Use(slither);
        Check(Count(slither.Player2, "LOEA09_5") == 1, "Getting Hungry: a Hungry Naga");
        int before = slither.Player1.Hero.Health;
        Play(slither, slither.Player2, "LOEA09_6", slither.Player1.Hero);
        Check(slither.Player1.Hero.Health == before - 1, "Slithering Archer: 1 damage");

        // Giantfin: Mrglmrgl MRGL! draws until his hand matches the opponent's.
        Game giantfin = Boss("LOEA10_1", "LOEA10_2");
        foreach (var _ in Enumerable.Range(0, 4)) Add(giantfin.Player1, Wisp);
        Check(giantfin.Player1.HandZone.Count > giantfin.Player2.HandZone.Count, "Giantfin: the opponent holds more cards");
        Use(giantfin);
        Check(giantfin.Player2.HandZone.Count == giantfin.Player1.HandZone.Count, "Mrglmrgl MRGL!: as many cards as the opponent");
        Check(Power(giantfin.Player2) == null, "Mrglmrgl MRGL!: not when the hands are even");

        // Lady Naz'jar: Pearl of the Tides turns every minion into one costing (1) more at the end of her turn.
        Game nazjar = Boss("LOEA12_1", "LOEA12_2");
        Summon(nazjar.Player1, Yeti);
        Summon(nazjar.Player2, Croc);
        End(nazjar);
        Check(nazjar.Player1.BoardZone.Count == 1 && nazjar.Player1.BoardZone[0].Cost == 5 && nazjar.Player2.BoardZone[0].Cost == 3,
            "Pearl of the Tides: each minion becomes one costing (1) more");

        // Skelesaurus Hex: Ancient Power gives each player a random card that costs (0).
        Game hex = Boss("LOEA13_1", "LOEA13_2");
        hand1 = hex.Player1.HandZone.Count; hand2 = hex.Player2.HandZone.Count;
        Use(hex);
        Check(hex.Player1.HandZone.Count == hand1 + 1 && hex.Player2.HandZone.Count == hand2 + 1
            && hex.Player1.HandZone.Last().Cost == 0 && hex.Player2.HandZone.Last().Cost == 0, "Ancient Power: a (0)-cost card for each player");

        // The Steel Sentinel: Platemail Armor lets his hero take only 1 damage at a time; the opponent is not capped.
        Game sentinel = Boss("LOEA14_1", "LOEA14_2");
        before = sentinel.Player2.Hero.Health;
        Play(sentinel, sentinel.Player2, Fireball, sentinel.Player2.Hero);
        Check(sentinel.Player2.Hero.Health == before - 1, "Platemail Armor: a Fireball deals 1");
        before = sentinel.Player1.Hero.Health;
        Play(sentinel, sentinel.Player2, Fireball, sentinel.Player1.Hero);
        Check(sentinel.Player1.Hero.Health == before - 6, "Platemail Armor: only his own hero");

        // Rafaam: Unstable Portal adds a random minion that costs (3) less.
        Game rafaam = Boss("LOEA15_1", "LOEA15_2");
        hand2 = rafaam.Player2.HandZone.Count;
        Use(rafaam);
        var portal = rafaam.Player2.HandZone.Last();
        Check(rafaam.Player2.HandZone.Count == hand2 + 1 && portal is Minion && portal.Cost == Math.Max(0, portal.Card.Cost - 3), "Unstable Portal: a minion, (3) less");

        // Snapshots keep a boss game with a passive aura and the Rod in play.
        Game loaded = Game.LoadSnapshot(phaerix.SaveSnapshot());
        Check(HsSim.Canonical.State(loaded) == HsSim.Canonical.State(phaerix), "a boss game survives its snapshot");
    }

    // Rafaam Unleashed: the Staff's charge cycle and Rummage, then each artifact and each boss minion on a plain board (the
    // other Rafaam's fight, so no Staff is in the way).
    private static void Unleashed()
    {
        string[] artifacts = { "LOEA16_6", "LOEA16_7", "LOEA16_8", "LOEA16_9", "LOEA16_10", "LOEA16_11", "LOEA16_12", "LOEA16_13", "LOEA16_14", "LOEA16_15" };
        string[] bosses = { "LOEA16_18", "LOEA16_19", "LOEA16_21", "LOEA16_22", "LOEA16_23", "LOEA16_24", "LOEA16_25", "LOEA16_26", "LOEA16_27" };

        // Staff of Origination: Immune for three of his turns; the fourth summons a boss minion and he can be hit until his next.
        Game game = Boss("LOEA16_1", "LOEA16_2");
        var rafaam = game.Player2.Hero;
        Check(game.Player1.Hero.HeroPower.Card.Id == "LOEA16_16", "Staff of Origination: the opponent's Hero Power is Rummage");
        Check(Power(game.Player2) == null && rafaam.IsImmune, "Staff of Origination: passive, and Immune while it charges");
        NextBossTurn(game);
        NextBossTurn(game);
        Check(rafaam.IsImmune && game.Player2.BoardZone.Count == 0, "Staff of Origination: still charging on his third turn");
        NextBossTurn(game);
        Check(!rafaam.IsImmune && game.Player2.BoardZone.Count == 1 && bosses.Contains(game.Player2.BoardZone[0].Card.Id),
            "Staff of Origination: charged, a boss minion and no Immune");
        End(game);
        Check(!rafaam.IsImmune && game.Player1.Hero.HeroPower.Card.Id == "LOEA16_16", "Staff of Origination: open to the opponent's turn too");
        game.Player1.BaseMana = 10; game.Player1.UsedMana = 0;
        int hand = game.Player1.HandZone.Count;
        Check(game.Process(Power(game.Player1)), "Rummage accepted");
        var choice = game.Player1.Choice;
        Check(choice != null && choice.Choices.Count == 3 && choice.Choices.All(id => artifacts.Contains(game.IdEntityDic[id].Card.Id)), "Rummage: three artifacts");
        Check(game.Process(ChooseTask.Pick(game.Player1, choice.Choices[0])) && game.Player1.HandZone.Count == hand + 1, "Rummage: the pick goes to the hand");
        End(game);
        Check(rafaam.IsImmune && game.Player2.BoardZone.Count == 1, "Staff of Origination: Immune again, the cycle starts over");
        // Rummage after all ten: a Boom Bot.
        foreach (var id in artifacts) Add(game.Player1, id);
        End(game);
        game.Player1.BaseMana = 10; game.Player1.UsedMana = 0;
        foreach (var p in game.Player1.HandZone.Where(p => !artifacts.Contains(p.Card.Id)).ToList()) game.Player1.HandZone.Remove(p);
        Check(game.Process(Power(game.Player1)) && game.Player1.Choice == null && game.Player1.HandZone.Last().Card.Id == "GVG_110t",
            "Rummage: a Boom Bot once all ten artifacts were had");

        // The artifacts.
        game = Plain();
        var yeti = Summon(game.Player1, Yeti);
        int h1 = game.Player1.Hero.Health, h2 = game.Player2.Hero.Health;
        Play(game, game.Player2, "LOEA16_6");
        Check(yeti.IsDead && game.Player1.Hero.Health == h1 - 5 && game.Player2.Hero.Health == h2 - 5, "Shard of Sulfuras: 5 to ALL characters");
        Play(game, game.Player2, "LOEA16_7");
        Check(game.Player1.Hero.Damage == 0 && game.Player2.Hero.Damage == 0, "Benediction Splinter: restores ALL characters");
        yeti = Summon(game.Player1, Yeti);
        Play(game, game.Player2, "LOEA16_8");
        Check(yeti.IsDead, "Putress' Vial: a random enemy minion destroyed");
        yeti = Summon(game.Player1, Yeti);
        h1 = game.Player1.Hero.Health; h2 = game.Player2.Hero.Health;
        Play(game, game.Player2, "LOEA16_9");
        Check(yeti.Damage == 3 && game.Player1.Hero.Health == h1 - 3 && game.Player2.Hero.Health == h2, "Lothar's Left Greave: 3 to all enemies");
        Play(game, game.Player2, "LOEA16_10", yeti);
        Check(game.Player1.BoardZone.Count == 1 && game.Player1.BoardZone[0].Card.Id == "LOE_010", "Hakkari Blood Goblet: a 2/1 Pit Snake");
        Kill(game, game.Player1.BoardZone[0]);
        h1 = game.Player1.Hero.Health; h2 = game.Player2.Hero.Health;
        Play(game, game.Player2, "LOEA16_11");
        Check(h1 - game.Player1.Hero.Health + h2 - game.Player2.Hero.Health == 10, "Crown of Kael'thas: 10 split among ALL characters");
        while (game.Player2.HandZone.Count > 3) game.Player2.HandZone.Remove(game.Player2.HandZone[0]);
        Play(game, game.Player2, "LOEA16_12");
        Check(game.Player2.HandZone.Count == 3 && game.Player2.HandZone.All(p => p.Card.Id == "GVG_003"), "Medivh's Locket: the hand becomes Unstable Portals");
        hand = game.Player2.HandZone.Count;
        Play(game, game.Player2, "LOEA16_13");
        choice = game.Player2.Choice;
        Check(choice != null && choice.Choices.All(id => game.IdEntityDic[id].Card.Type == CardType.MINION), "Eye of Orsis: Discover a minion");
        string eye = game.IdEntityDic[choice.Choices[0]].Card.Id;
        Check(game.Process(ChooseTask.Pick(game.Player2, choice.Choices[0])) && game.Player2.HandZone.Count == hand + 3
            && game.Player2.HandZone.Count(p => p.Card.Id == eye) >= 3, "Eye of Orsis: 3 copies of it");
        while (game.Player2.HandZone.Count > 3) game.Player2.HandZone.Remove(game.Player2.HandZone[0]);
        int hand1 = game.Player1.HandZone.Count;
        Play(game, game.Player2, "LOEA16_14");
        Check(game.Player2.HandZone.Count == 4 && game.Player2.HandZone.Last().Card.Type == CardType.SPELL && game.Player2.HandZone.Last().Cost == 0
            && game.Player1.HandZone.Count == hand1 + 1 && game.Player1.HandZone.Last().Card.Type == CardType.SPELL, "Khadgar's Pipe: a spell each, his costs (0)");
        Play(game, game.Player2, "LOEA16_15");
        Check(game.Player2.TemporaryMana == 4, "Ysera's Tear: 4 more Mana this turn");

        // The boss minions, each at the end of its owner's turn.
        game = Plain();
        Summon(game.Player2, "LOEA16_18");
        hand = game.Player2.HandZone.Count;
        End(game);
        Check(game.Player2.HandZone.Count == hand + 1 && Wishes(game.Player2.HandZone.Last().Card.Id), "Zinaar: a Wish at the end of his turn");

        game = Plain();
        Summon(game.Player2, "LOEA16_19");
        End(game);
        Check(game.Player2.HandZone.Last().Card.Id == "LOEA16_20", "Sun Raider Phaerix: a Blessing of the Sun");
        End(game);
        var croc = Summon(game.Player2, Croc);
        PlayEntity(game, game.Player2, game.Player2.HandZone.First(p => p.Card.Id == "LOEA16_20"), croc);
        Check(croc.IsImmune, "Blessing of the Sun: Immune");
        End(game);
        Check(!croc.IsImmune, "Blessing of the Sun: this turn only");

        game = Plain();
        var card = Add(game.Player1, Yeti);
        Summon(game.Player2, "LOEA16_21");
        Check(card.Cost == 5, "Chieftain Scarvash: enemy cards cost (1) more");

        game = Plain();
        Summon(game.Player1, Yeti);
        Summon(game.Player2, "LOEA16_22");
        End(game);
        Check(game.Player1.BoardZone.Single().Card.Id == "LOEA06_02t", "Archaedas: an enemy minion becomes a Statue");

        game = Plain();
        Summon(game.Player1, Yeti);
        Summon(game.Player1, Yeti);
        Summon(game.Player2, "LOEA16_23");
        End(game);
        Check(Count(game.Player2, "LOEA09_5") == 2, "Lord Slitherspear: a Hungry Naga per enemy minion");

        game = Plain();
        foreach (var _ in Enumerable.Range(0, 4)) Add(game.Player1, Wisp);
        Summon(game.Player2, "LOEA16_24");
        End(game);
        Check(game.Player2.HandZone.Count == game.Player1.HandZone.Count - 1, "Giantfin: as many cards as the opponent (who then draws)");

        game = Plain();
        Summon(game.Player1, Yeti);
        var nazjar = Summon(game.Player2, "LOEA16_25");
        End(game);
        Check(game.Player1.BoardZone.Single().Card.Id != Yeti && game.Player1.BoardZone.Single().Card.Cost == 4 && nazjar.Zone.Type == Zone.PLAY,
            "Lady Naz'jar: the other minions become ones of the same Cost");

        game = Plain();
        hand = game.Player2.HandZone.Count; hand1 = game.Player1.HandZone.Count;
        Summon(game.Player2, "LOEA16_26");
        End(game);
        Check(game.Player2.HandZone.Count == hand + 1 && game.Player2.HandZone.Last().Cost == 0 && game.Player1.HandZone.Count == hand1 + 2,
            "Skelesaurus Hex: a (0)-cost card for each (the opponent then draws)");

        game = Plain();
        var sentinel = Summon(game.Player2, "LOEA16_27");
        Play(game, game.Player2, Fireball, sentinel);
        Check(sentinel.Damage == 1, "The Steel Sentinel: only 1 damage at a time");
        foreach (var id in bosses) Check(Cards.FromId(id).Cost == 5 && Cards.FromId(id).ATK == 5 && Cards.FromId(id).Health == 5, id + ": a 5/5 for (5)");
    }

    private static Game Plain() => Boss("LOEA15_1", "LOEA15_2");

    private static bool Wishes(string id) => new[] { "LOEA02_03", "LOEA02_04", "LOEA02_05", "LOEA02_06", "LOEA02_10" }.Contains(id);
}
