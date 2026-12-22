using System;
using System.Collections.Generic;
using System.Linq;
using SabberStoneCore.Config;
using SabberStoneCore.Enums;
using SabberStoneCore.Model;
using SabberStoneCore.Model.Entities;
using SabberStoneCore.Tasks.PlayerTasks;
using static Core2026Proof;

// The remix's passive treasures from the other adventures (Dalaran Heist, Monster Hunt, Tombs of Terror), offered by the
// Dungeon Run like Kobolds & Catacombs' (DungeonRunTreasuresProof): each resolves as Start of Game from the loadout, keeps
// working after a snapshot, and changes only what the treasure says.
internal static class AdventureTreasuresProof
{
    internal static void Check(bool value, string message) => Core2026Proof.Check(value, "adventure treasures: " + message);

    internal static Game Fight(string treasure, string[] deck = null, CardClass hero = CardClass.MAGE, string[] bossDeck = null, int seed = 11)
    {
        var config = new GameConfig {
            StartPlayer = 1, Player1HeroClass = hero, Player2HeroCard = Cards.FromId("LOOTA_BOSS_42h"), Player2HeroClass = CardClass.SHAMAN,
            Player1Deck = (deck ?? Enumerable.Repeat("CS2_182", 10).ToArray()).Select(Cards.FromId).ToList(),
            Player2Deck = (bossDeck ?? Enumerable.Repeat("CS2_120", 10).ToArray()).Select(Cards.FromId).ToList(),
            Shuffle = false, SkipMulligan = true, History = true, RandomSeed = seed, SkipCoin = true,
            Player1Loadout = treasure == null ? null : new[] { treasure },
        };
        var game = new Game(config);
        game.StartGame();
        return game;
    }

    internal static Game Reload(Game game) => Game.LoadSnapshot(game.SaveSnapshot());

    // The fight as started, and the same fight after a snapshot round trip.
    internal static Game[] Both(string treasure, string[] deck = null, CardClass hero = CardClass.MAGE) =>
        new[] { Fight(treasure, deck, hero), Reload(Fight(treasure, deck, hero)) };

    internal static bool HeroPower(Game game, ICharacter target = null)
    {
        var c = game.CurrentPlayer;
        c.BaseMana = 10; c.UsedMana = 0;
        var task = c.Options().FirstOrDefault(t => t.PlayerTaskType == PlayerTaskType.HERO_POWER && t.Target?.Id == target?.Id);
        return task != null && game.Process(task);
    }

    // A card added to the hand, with the hand's auras updated as after any action.
    internal static IPlayable Added(Controller player, string id)
    {
        var card = Add(player, id);
        player.Game.DeathProcessingAndAuraUpdate();
        return card;
    }

    internal static bool Has(IPlayable playable, string enchantment) => playable.AppliedEnchantments?.Any(e => e.Card.Id == enchantment) == true;

    [GroupProof("dalaran-heist-treasures")]
    internal static void DalaranHeist()
    {
        Game plain = Fight(null);

        // Recycling: 2 Armor after a friendly minion dies; not after an enemy's.
        foreach (Game recycling in Both("DALA_728"))
        {
            Kill(recycling, Summon(recycling.Player2, "CS2_120"));
            Check(recycling.Player1.Hero.Armor == 0, "Recycling: an enemy death gives nothing");
            Kill(recycling, Summon(recycling.Player1, "CS2_182"));
            Check(recycling.Player1.Hero.Armor == 2, "Recycling: 2 Armor");
        }

        // Rocket Backpacks: the player's minions have Rush and can attack a minion the turn they are played.
        foreach (Game rocket in Both("DALA_731"))
        {
            var croc = Summon(rocket.Player2, "CS2_120");
            var yeti = (Minion)Play(rocket, rocket.Player1, "CS2_182");
            Check(yeti.IsRush && !croc.IsRush, "Rocket Backpacks: Rush, the player's only");
            Check(rocket.Player1.Options().Any(t => t.PlayerTaskType == PlayerTaskType.MINION_ATTACK && t.Source?.Id == yeti.Id && t.Target?.Id == croc.Id)
                && !rocket.Player1.Options().Any(t => t.PlayerTaskType == PlayerTaskType.MINION_ATTACK && t.Source?.Id == yeti.Id && t.Target is Hero),
                "Rocket Backpacks: attacks a minion, not the hero, on its first turn");
        }

        // Emerald Goggles: only the left-most card in hand costs (2) less, and the discount moves when that card leaves.
        foreach (Game goggles in Both("DALA_733"))
        {
            var hand = goggles.Player1.HandZone;
            Check(hand[0].Cost == 2 && hand.Skip(1).All(p => p.Cost == 4), "Emerald Goggles: left-most (2) less");
            PlayEntity(goggles, goggles.Player1, hand[0]);
            Check(goggles.Player1.HandZone[0].Cost == 2 && goggles.Player1.HandZone.Skip(1).All(p => p.Cost == 4), "Emerald Goggles: the next left-most");
        }

        // Stargazing: the Hero Power costs (1) less and can be used twice a turn, not three times.
        foreach (Game stars in Both("DALA_736"))
        {
            Check(stars.Player1.Hero.HeroPower.Cost == 1, "Stargazing: (1) less");
            Check(HeroPower(stars, stars.Player2.Hero) && HeroPower(stars, stars.Player2.Hero), "Stargazing: twice");
            Check(!HeroPower(stars, stars.Player2.Hero) && stars.Player2.Hero.Damage == 2, "Stargazing: not three times");
            End(stars); End(stars);
            Check(HeroPower(stars, stars.Player2.Hero) && HeroPower(stars, stars.Player2.Hero), "Stargazing: twice again next turn");
        }
        Game once = Fight(null);
        Check(HeroPower(once, once.Player2.Hero) && !HeroPower(once, once.Player2.Hero), "no treasure, one use");

        // Resourcefulness: a random weapon with +1/+1.
        foreach (Game resource in Both("DALA_737"))
        {
            var weapon = resource.Player1.Hero.Weapon;
            Check(weapon != null && weapon.AttackDamage == weapon.Card.ATK + 1 && weapon.Durability == weapon.Card[GameTag.DURABILITY] + 1,
                "Resourcefulness: a weapon with +1/+1");
        }

        // A Prince's Ring: a Death Knight Hero Power in place of the class one.
        string[] knights = { "ICC_481p", "ICC_827p", "ICC_828p", "ICC_829p", "ICC_830p", "ICC_831p", "ICC_832p", "ICC_833h", "ICC_834h" };
        foreach (Game ring in Both("DALA_738"))
            Check(knights.Contains(ring.Player1.Hero.HeroPower.Card.Id), "A Prince's Ring: " + ring.Player1.Hero.HeroPower.Card.Id);

        // A Prince's Ring giving Death's Shadow: the passive power works as Valeera's does, a Shadow Reflection each turn
        // (remix 8.40: the replaced power's trigger was never activated, so none came).
        Game shadow = Enumerable.Range(1, 200).Select(seed => Fight("DALA_738", seed: seed))
            .FirstOrDefault(g => g.Player1.Hero.HeroPower.Card.Id == "ICC_827p");
        Check(shadow != null, "A Prince's Ring: some seed gives Death's Shadow");
        foreach (Game ring in new[] { shadow, Reload(shadow) })
        {
            int Reflections() => ring.Player1.HandZone.Count(p => p.Card.Id == "ICC_827t");
            Check(Reflections() == 1, "A Prince's Ring: Death's Shadow gives a Shadow Reflection on the first turn, once");
            End(ring); End(ring);
            Check(Reflections() >= 1, "A Prince's Ring: Death's Shadow gives a Shadow Reflection next turn");
        }

        // Book of Wonders: 10 Scrolls of Wonder shuffled in (the first turn's draw may already have cast some: they cast when
        // drawn, and their random spells may draw too).
        Game book = Fight("DALA_739");
        int made = book.IdEntityDic.Values.Count(e => e.Card.Id == "LOOT_106t" && e.Controller == book.Player1);
        Check(made == 10 && book.Player1.DeckZone.Count(p => p.Card.Id == "LOOT_106t") >= 7, "Book of Wonders: 10 Scrolls");

        // Togwaggle's Dice: at the end of the player's turn every card in hand has one roll (0 to 10); the boss's do not.
        foreach (Game dice in Both("DALA_741"))
        {
            End(dice);
            Check(dice.Player1.HandZone.All(p => p.AppliedEnchantments.Count(e => e.Card.Id == "DALA_741e2") == 1 && p.Cost >= 0 && p.Cost <= 10),
                "Togwaggle's Dice: one roll each");
            Check(dice.Player2.HandZone.All(p => !Has(p, "DALA_741e2")), "Togwaggle's Dice: the player's hand only");
            End(dice); End(dice);
            Check(dice.Player1.HandZone.All(p => p.AppliedEnchantments.Count(e => e.Card.Id == "DALA_741e2") == 1), "Togwaggle's Dice: a new roll replaces the old");
        }

        // Dr. Boom's Remote: three Boom Bots.
        foreach (Game remote in Both("DALA_743"))
            Check(remote.Player1.BoardZone.Count == 3 && remote.Player1.BoardZone.All(m => m.Card.Id == "GVG_110t"), "Dr. Boom's Remote: 3 Boom Bots");

        // Hagatha's Embrace: at the start of the player's turn one minion in hand gets +1/+1.
        foreach (Game hagatha in Both("DALA_744"))
        {
            int before = hagatha.Player1.HandZone.Count(p => Has(p, "DALA_744e2"));
            End(hagatha); End(hagatha);
            Check(hagatha.Player1.HandZone.Count(p => Has(p, "DALA_744e2")) == before + 1, "Hagatha's Embrace: one more minion buffed");
            Check(hagatha.Player2.HandZone.All(p => !Has(p, "DALA_744e2")), "Hagatha's Embrace: the player's hand only");
        }

        // The Hand of Rafaam: the boss holds two Cursed!
        Game rafaam = Fight("DALA_745");
        Check(rafaam.Player2.HandZone.Count(p => p.Card.Id == "LOE_007t") == 2, "The Hand of Rafaam: two Cursed!");

        // Elixir of Vigor: playing a minion shuffles two copies costing (1).
        foreach (Game vigor in Both("DALA_746"))
        {
            int deck = vigor.Player1.DeckZone.Count;
            Play(vigor, vigor.Player1, "CS2_120");
            var copies = vigor.Player1.DeckZone.Where(p => p.Card.Id == "CS2_120").ToList();
            Check(vigor.Player1.DeckZone.Count == deck + 2 && copies.Count == 2 && copies.All(p => p.Cost == 1), $"Elixir of Vigor: two (1)-cost copies ({deck} -> {vigor.Player1.DeckZone.Count}, copies {string.Join(",", copies.Select(p => p.Cost))})");
            Play(vigor, vigor.Player1, "CS2_029", vigor.Player2.Hero);
            Check(vigor.Player1.DeckZone.Count == deck + 2, "Elixir of Vigor: minions only");
        }

        // Elixir of Vim: two more cards each turn, and no Fatigue.
        foreach (Game vim in Both("DALA_747", Enumerable.Repeat("CS2_182", 12).ToArray()))
        {
            Check(vim.Player1.HandZone.Count == plain.Player1.HandZone.Count + 2, "Elixir of Vim: two more on the first turn");
            int hand = vim.Player1.HandZone.Count;
            End(vim); End(vim);
            Check(vim.Player1.HandZone.Count == Math.Min(10, hand + 3), "Elixir of Vim: three cards a turn");
            while (vim.Player1.DeckZone.Count > 0) SabberStoneCore.Actions.Generic.Draw(vim.Player1);
            End(vim); End(vim);
            Check(vim.Player1.Hero.Damage == 0 && vim.Player1.Hero.Fatigue == 0, "Elixir of Vim: Immune to Fatigue");
        }
        Game tired = Fight(null);
        while (tired.Player1.DeckZone.Count > 0) SabberStoneCore.Actions.Generic.Draw(tired.Player1);
        End(tired); End(tired);
        Check(tired.Player1.Hero.Damage == 1, "no treasure, Fatigue");

        // Elixir of Vile: spells cost Health, not Mana; minions still cost Mana.
        foreach (Game vile in Both("DALA_748"))
        {
            var p1 = vile.Player1;
            var fireball = Add(p1, "CS2_029");
            p1.BaseMana = 10; p1.UsedMana = 0;
            var task = p1.Options().First(t => t.PlayerTaskType == PlayerTaskType.PLAY_CARD && t.Source?.Id == fireball.Id && t.Target?.Id == vile.Player2.Hero.Id);
            Check(vile.Process(task) && p1.UsedMana == 0 && p1.Hero.Damage == 4 && vile.Player2.Hero.Damage == 6, "Elixir of Vile: Fireball costs 4 Health");
            Play(vile, p1, "CS2_182");
            Check(p1.UsedMana == 4, "Elixir of Vile: minions cost Mana");
        }
    }

    [GroupProof("monster-hunt-treasures")]
    internal static void MonsterHunt()
    {
        // Lunar Signet: a played minion's Deathrattle triggers at once.
        foreach (Game signet in Both("GILA_415"))
        {
            int hand = signet.Player1.HandZone.Count;
            Play(signet, signet.Player1, "EX1_096");
            Check(signet.Player1.HandZone.Count == hand + 1, "Lunar Signet: Loot Hoarder draws when played");
            hand = signet.Player1.HandZone.Count;
            Play(signet, signet.Player1, "CS2_182");
            Check(signet.Player1.HandZone.Count == hand, "Lunar Signet: no Deathrattle, nothing");
        }

        // First Aid Kit: 2 Health to all friendly characters at the end of the player's turn.
        foreach (Game kit in Both("GILA_506"))
        {
            var yeti = Summon(kit.Player1, "CS2_182");
            yeti.Damage = 3; kit.Player1.Hero.Damage = 5; kit.Player2.Hero.Damage = 5;
            End(kit);
            Check(yeti.Damage == 1 && kit.Player1.Hero.Damage == 3 && kit.Player2.Hero.Damage == 5, "First Aid Kit: 2 Health, friendly only");
        }

        // Sticky Fingers: a card that did not start in the deck costs (1) less; the deck's own cards do not.
        foreach (Game sticky in Both("GILA_511"))
        {
            Check(sticky.Player1.HandZone.All(p => p.Cost == 4), "Sticky Fingers: starting cards keep their cost");
            Check(Added(sticky.Player1, "CS2_029").Cost == 3, "Sticky Fingers: a generated Fireball costs (3)");
        }

        // Cult of the Wolf: like Stargazing.
        foreach (Game wolf in Both("GILA_513"))
        {
            Check(wolf.Player1.Hero.HeroPower.Cost == 1, "Cult of the Wolf: (1) less");
            Check(HeroPower(wolf, wolf.Player2.Hero) && HeroPower(wolf, wolf.Player2.Hero) && !HeroPower(wolf, wolf.Player2.Hero), "Cult of the Wolf: twice");
        }

        // Pillage the Fallen: a destroyed weapon is replaced by a random one.
        foreach (Game pillage in Both("GILA_607", hero: CardClass.WARRIOR))
        {
            Play(pillage, pillage.Player1, "CS2_106");
            var axe = pillage.Player1.Hero.Weapon;
            Check(axe != null, "Pillage the Fallen: the axe equipped");
            axe.ToBeDestroyed = true;
            pillage.DeathProcessingAndAuraUpdate();
            var spoil = pillage.Player1.Hero.Weapon;
            Check(spoil != null && spoil != axe, "Pillage the Fallen: a new weapon");
            Play(pillage, pillage.Player1, "CS2_106");
            Check(pillage.Player1.Hero.Weapon?.Card.Id == "CS2_106" && spoil.Zone?.Type == Zone.GRAVEYARD,
                "Pillage the Fallen: a weapon replaced by the player's own stays replaced");
        }

        // Entrenchment: the player's minions have +2 Health.
        foreach (Game trench in Both("GILA_805"))
        {
            var yeti = Summon(trench.Player1, "CS2_182"); var croc = Summon(trench.Player2, "CS2_120");
            Check(yeti.Health == 7 && croc.Health == 3, "Entrenchment: +2 Health, the player's only");
        }

        // Expedite: the player's minions cost (1) less, a minion added later too; spells do not.
        foreach (Game expedite in Both("GILA_813"))
        {
            Check(expedite.Player1.HandZone.All(p => p.Cost == 3), "Expedite: Yetis cost (3)");
            Check(Added(expedite.Player1, "CS2_200").Cost == 5 && Added(expedite.Player1, "CS2_029").Cost == 4, "Expedite: minions only");
            Check(expedite.Player2.HandZone.All(p => p.Cost == 2), "Expedite: the boss's minions keep their cost");
        }

        // Caltrops: a minion the opponent plays takes 1 damage.
        foreach (Game caltrops in Both("GILA_814"))
        {
            var yeti = (Minion)Play(caltrops, caltrops.Player1, "CS2_182");
            Check(yeti.Damage == 0, "Caltrops: not the player's minions");
            End(caltrops);
            var croc = (Minion)Play(caltrops, caltrops.Player2, "CS2_120");
            Check(croc.Damage == 1, "Caltrops: 1 damage");
        }

        // Double Time: the first spell of the turn is cast again; the second spell is not.
        foreach (Game twice in Both("GILA_913"))
        {
            Play(twice, twice.Player1, "CS2_008", twice.Player2.Hero);
            int afterFirst = twice.Player2.Hero.Damage;
            Check(afterFirst == 2 || afterFirst == 1, "Double Time: Moonfire twice (the copy may hit any character)");
            Play(twice, twice.Player1, "CS2_008", twice.Player2.Hero);
            Check(twice.Player2.Hero.Damage == afterFirst + 1, "Double Time: once a turn");
            End(twice); End(twice);
            var yeti = Summon(twice.Player1, "CS2_182");
            int total = twice.Player2.Hero.Damage + twice.Player1.Hero.Damage + yeti.Damage;
            Play(twice, twice.Player1, "CS2_008", twice.Player2.Hero);
            Check(twice.Player2.Hero.Damage + twice.Player1.Hero.Damage + yeti.Damage == total + 2, "Double Time: again next turn");
        }
    }

    [GroupProof("tombs-of-terror-treasures")]
    internal static void TombsOfTerror()
    {
        // Mummy Magic: every Deathrattle minion played gets Reborn, the second and third of a turn too (remix 8.40); a minion
        // without Deathrattle does not.
        foreach (Game mummy in Both("ULDA_005"))
        {
            var first = Play(mummy, mummy.Player1, "EX1_096");
            var second = Play(mummy, mummy.Player1, "EX1_096");
            var third = Play(mummy, mummy.Player1, "EX1_096");
            var plain = Play(mummy, mummy.Player1, "CS2_182");
            Check(first[GameTag.REBORN] == 1 && second[GameTag.REBORN] == 1 && third[GameTag.REBORN] == 1, "Mummy Magic: every Deathrattle minion");
            Check(plain[GameTag.REBORN] == 0, "Mummy Magic: Deathrattle minions only");
            End(mummy); End(mummy);
            Check(Play(mummy, mummy.Player1, "EX1_096")[GameTag.REBORN] == 1, "Mummy Magic: again next turn");
        }

        // Crook and Flail: casting a spell puts a minion from the deck into play.
        foreach (Game crook in Both("ULDA_007"))
        {
            int deck = crook.Player1.DeckZone.Count;
            Play(crook, crook.Player1, "CS2_008", crook.Player2.Hero);
            Check(crook.Player1.BoardZone.Count == 1 && crook.Player1.DeckZone.Count == deck - 1, "Crook and Flail: a Yeti from the deck");
        }

        // Unlocked Potential: minions in hand and deck have Attack equal to their Health.
        foreach (Game potential in Both("ULDA_009"))
            Check(potential.Player1.HandZone.Concat(potential.Player1.DeckZone).OfType<Minion>().All(m => m.AttackDamage == 5),
                "Unlocked Potential: Yetis are 5/5");

        // Disks of Legend: a played Legendary minion is summoned again.
        foreach (Game disks in Both("ULDA_014"))
        {
            Play(disks, disks.Player1, "EX1_016");
            Check(disks.Player1.BoardZone.Count(m => m.Card.Id == "EX1_016") == 2, "Disks of Legend: two Sylvanas");
            Play(disks, disks.Player1, "CS2_182");
            Check(disks.Player1.BoardZone.Count == 3, "Disks of Legend: Legendary only");
        }

        // Darklight Torch: an even-Cost card refreshes the Hero Power, which costs (0) this turn; an odd one does not.
        foreach (Game torch in Both("ULDA_042"))
        {
            Check(HeroPower(torch, torch.Player2.Hero), "Darklight Torch: first use");
            Play(torch, torch.Player1, "CS2_168");
            Check(torch.Player1.Hero.HeroPower.IsExhausted, "Darklight Torch: not after a (1)-cost card");
            Play(torch, torch.Player1, "CS2_120");
            Check(!torch.Player1.Hero.HeroPower.IsExhausted && torch.Player1.Hero.HeroPower.Cost == 0, "Darklight Torch: refreshed for (0)");
            End(torch);
            Check(torch.Player1.Hero.HeroPower.Cost == 2, "Darklight Torch: (0) this turn only");
        }

        // Primordial Bulwark: the first lethal hit is blocked and the boss takes 20; the second one is not.
        foreach (Game bulwark in Both("ULDA_045"))
        {
            var p1 = bulwark.Player1.Hero; var p2 = bulwark.Player2.Hero;
            SabberStoneCore.Actions.Generic.DamageCharFunc(p2, p1, 40, false);
            Check(p1.Damage == 0 && p2.Damage == 20 && !p1.IsDead, "Primordial Bulwark: lethal blocked, 20 to the boss");
            SabberStoneCore.Actions.Generic.DamageCharFunc(p2, p1, 5, false);
            Check(p1.Damage == 5, "Primordial Bulwark: other damage still hurts");
            SabberStoneCore.Actions.Generic.DamageCharFunc(p2, p1, 40, false);
            Check(p1.Health <= 0 && p2.Damage == 20, "Primordial Bulwark: once per game");
        }

        // Band of Bees: the player's minions that cost (2) or less have Poisonous.
        foreach (Game bees in Both("ULDA_046"))
        {
            var wisp = Summon(bees.Player1, "CS2_231"); var yeti = Summon(bees.Player1, "CS2_182"); var croc = Summon(bees.Player2, "CS2_120");
            Check(wisp[GameTag.POISONOUS] == 1 && yeti[GameTag.POISONOUS] == 0 && croc[GameTag.POISONOUS] == 0, "Band of Bees: cheap friendly minions");
        }

        // Band of Scarabs: enemy minions have -1 Attack.
        foreach (Game scarabs in Both("ULDA_101"))
        {
            var yeti = Summon(scarabs.Player1, "CS2_182"); var croc = Summon(scarabs.Player2, "CS2_120");
            Check(yeti.AttackDamage == 4 && croc.AttackDamage == 1, "Band of Scarabs: -1 Attack to the boss's minions");
        }

        // Alchemist's Stone: an odd-Cost card makes the cards in hand cost (1) less; an even one does not.
        foreach (Game stone in Both("ULDA_103"))
        {
            Play(stone, stone.Player1, "CS2_120");
            Check(stone.Player1.HandZone.All(p => p.Cost == 4), "Alchemist's Stone: not after a (2)-cost card");
            Play(stone, stone.Player1, "CS2_168");
            Check(stone.Player1.HandZone.All(p => p.Cost == 3), "Alchemist's Stone: (1) less after a (1)-cost card");
        }

        // Ever-Changing Elixir: at the end of the player's turn a friendly minion becomes one that costs (1) more.
        foreach (Game elixir in Both("ULDA_116"))
        {
            Summon(elixir.Player1, "CS2_231");
            End(elixir);
            Check(elixir.Player1.BoardZone.Count == 1 && elixir.Player1.BoardZone[0].Card.Cost == 1, "Ever-Changing Elixir: a (1)-cost minion");
        }

        // Scroll of Nonsense: Spell Damage +10, one less after each of the player's turns, down to none.
        foreach (Game scroll in Both("ULDA_117"))
        {
            Play(scroll, scroll.Player1, "CS2_008", scroll.Player2.Hero);
            Check(scroll.Player2.Hero.Damage == 11, "Scroll of Nonsense: Moonfire deals 11");
            End(scroll); End(scroll);
            Play(scroll, scroll.Player1, "CS2_008", scroll.Player2.Hero);
            Check(scroll.Player2.Hero.Damage == 21, "Scroll of Nonsense: then 10");
            for (int i = 0; i < 12; i++) { End(scroll); End(scroll); }
            Check(scroll.Player1.CurrentSpellPower == 0 && scroll.Player1.AppliedEnchantments?.Any(e => e.Card.Id == "ULDA_117e") != true,
                "Scroll of Nonsense: none left after ten turns");
        }

        // Titanic Ring: the player's minions have +1 Health and Taunt.
        foreach (Game ring in Both("ULDA_208"))
        {
            var yeti = Summon(ring.Player1, "CS2_182"); var croc = Summon(ring.Player2, "CS2_120");
            Check(yeti.Health == 6 && yeti.HasTaunt && croc.Health == 3 && !croc.HasTaunt, "Titanic Ring: +1 Health and Taunt");
        }

        // Robes of Diminishing: a spell drawn costs (0) that turn.
        foreach (Game robes in Both("ULDA_508", Enumerable.Repeat("CS2_029", 10).ToArray()))
        {
            var drawn = robes.Player1.HandZone.Last();
            Check(drawn.Cost == 0 && robes.Player1.HandZone.Take(robes.Player1.HandZone.Count - 1).All(p => p.Cost == 4), "Robes of Diminishing: the turn's draw costs (0)");
            End(robes);
            Check(drawn.Cost == 4, "Robes of Diminishing: this turn only");
        }
    }

    // Every adventure treasure in a whole game of random legal moves, both players, a snapshot round trip each turn: no
    // exception, no stall, and the game ends.
    private static readonly string[] Treasures = {
        "DALA_728", "DALA_731", "DALA_733", "DALA_736", "DALA_737", "DALA_738", "DALA_739", "DALA_741", "DALA_743", "DALA_744",
        "DALA_745", "DALA_746", "DALA_747", "DALA_748",
        "GILA_415", "GILA_506", "GILA_511", "GILA_513", "GILA_607", "GILA_805", "GILA_813", "GILA_814", "GILA_913",
        "ULDA_005", "ULDA_007", "ULDA_009", "ULDA_014", "ULDA_042", "ULDA_045", "ULDA_046", "ULDA_101", "ULDA_103", "ULDA_116",
        "ULDA_117", "ULDA_208", "ULDA_508" };

    private static readonly string[] MixedDeck = {
        "EX1_096", "EX1_096", "CS2_182", "CS2_182", "CS2_120", "CS2_120", "CS2_029", "CS2_029", "CS2_024", "CS2_024",
        "EX1_016", "CS2_106", "CS2_106", "CS2_231", "CS2_231", "EX1_015", "EX1_015", "CS2_168", "CS2_168", "EX1_562",
        "CS2_200", "CS2_200", "EX1_277", "EX1_277", "CS2_025", "CS2_025", "CS2_008", "CS2_008", "EX1_005", "CS2_189" };

    [GroupProof("adventure-treasures-random-games")]
    internal static void RandomGames()
    {
        // Book of Wonders stays out: a drawn Scroll of Wonder's random spell can leave a suspended effect that neither a
        // snapshot nor the next answer accepts. Deck of Wonders (LOOT_106) does the same without any treasure, so it is the
        // engine's Scroll of Wonder, not the treasure (its own scenario is in DalaranHeist).
        foreach (string treasure in Treasures.Where(t => t != "DALA_739"))
            for (int seed = 1; seed <= 2; seed++)
            {
                var config = new GameConfig {
                    StartPlayer = 1 + seed % 2, Player1HeroClass = (CardClass)(2 + seed % 9), Player2HeroClass = CardClass.SHAMAN,
                    Player1Deck = MixedDeck.Select(Cards.FromId).ToList(), Player2Deck = MixedDeck.Select(Cards.FromId).ToList(),
                    Shuffle = true, SkipMulligan = true, History = true, RandomSeed = seed * 101 + treasure.Length, SkipCoin = false,
                    Player1Loadout = new[] { treasure }, FormatType = FormatType.FT_WILD,
                };
                if (config.Player1HeroClass == CardClass.DEATHKNIGHT || (int)config.Player1HeroClass > 10) config.Player1HeroClass = CardClass.MAGE;
                var game = new Game(config);
                game.StartGame();
                var rng = new Random(seed * 31 + treasure.GetHashCode() % 1000);
                int steps = 0, lastTurn = 0;
                string label = treasure + " seed " + seed;
                if (Environment.GetEnvironmentVariable("TREASURE_TRACE") == "1") Console.Error.WriteLine("game " + label);
                try
                {
                    while (game.State == State.RUNNING)
                    {
                        Check(++steps < 4000 && game.Turn < 120, label + ": no result after " + game.Turn + " turns");
                        // A snapshot round trip at the first open move of every other turn.
                        if (game.Turn != lastTurn && game.Turn % 2 == 0 && game.GetPendingDecisions().All(p => p.Kind == SabberStoneCore.Model.Decisions.DecisionKind.Options))
                        { lastTurn = game.Turn; game = Reload(game); }
                        // As NativeMatch: every move is the answer to the game's pending decision (turn options, a choice, a
                        // target, a suspended effect). End the turn now and then, so turns stay short; otherwise any legal answer.
                        var decisions = game.GetPendingDecisions();
                        Check(decisions.Count > 0, label + ": no pending decision");
                        var d = decisions.FirstOrDefault(p => p.Kind != SabberStoneCore.Model.Decisions.DecisionKind.Options) ?? decisions[0];
                        var picks = d.Options.ToList();
                        Check(picks.Count > 0, label + ": a decision without options");
                        List<int> selected;
                        if (d.Kind == SabberStoneCore.Model.Decisions.DecisionKind.Options)
                        {
                            var moves = picks.Where(o => o.TaskType != PlayerTaskType.END_TURN).ToList();
                            var end = picks.FirstOrDefault(o => o.TaskType == PlayerTaskType.END_TURN);
                            var move = moves.Count == 0 || (end != null && rng.Next(6) == 0) ? end ?? picks[0] : moves[rng.Next(moves.Count)];
                            selected = new List<int> { move.OptionId };
                        }
                        else
                            selected = picks.OrderBy(_ => rng.Next()).Take(Math.Max(1, d.MinSelections)).Select(o => o.OptionId).ToList();
                        string what = d.Kind + " " + string.Join(",", selected);
                        if (Environment.GetEnvironmentVariable("TREASURE_TRACE") == "2") Console.Error.WriteLine(label + " t" + game.Turn + " " + what);
                        bool done = game.TryAnswer(new SabberStoneCore.Model.Decisions.DecisionAnswer(d.Id, d.ControllerId, selected), out string refusal);
                        Check(done, label + ": turn " + game.Turn + " refused " + what + ": " + refusal);
                    }
                }
                catch (Exception e) when (!(e.Message.StartsWith("adventure treasures:", StringComparison.Ordinal)))
                {
                    throw new Exception("adventure treasures: " + label + ": turn " + game.Turn + " threw " + e, e);
                }
            }
    }
}
