using SabberStoneCore.Actions;
using SabberStoneCore.Enums;
using SabberStoneCore.Model;
using SabberStoneCore.Model.Entities;
using SabberStoneCore.Tasks.PlayerTasks;
using static Core2026Proof;

// Remix 8.61: rules bugs found by reading cards against their text.
internal static partial class Remix2019Proof
{
    [GroupProof("remix-861-ship-triggers")]
    private static void ShipTriggersProof() => Proof861(ShipTriggers, "a launched ship runs its pieces' triggers and auras");
    [GroupProof("remix-861-ship-silenced")]
    private static void ShipSilencedProof() => Proof861(ShipSilenced, "a silenced ship keeps its stats and nothing else");
    [GroupProof("remix-861-ship-returns")]
    private static void ShipReturnsProof() => Proof861(ShipReturns, "a ship that leaves play keeps its pieces");

    [GroupProof("remix-861-silenced-keywords")]
    private static void SilencedKeywordsProof() => Proof861(SilencedKeywords, "a silenced minion's keywords do nothing and lose their icon");
    [GroupProof("remix-861-weapon-buff")]
    private static void WeaponBuffProof() => Proof861(WeaponBuff, "a stat buff lands on a weapon");
    [GroupProof("remix-861-armor-damage")]
    private static void ArmorDamageProof() => Proof861(ArmorDamage, "damage that Armor took is damage this turn");
    [GroupProof("remix-861-replaced-power")]
    private static void ReplacedPowerProof() => Proof861(ReplacedPower, "a replaced Hero Power stops");
    [GroupProof("remix-861-icons")]
    private static void IconsProof() => Proof861(Icons, "five more cards act in their own activation");

    private static void Proof861(Action run, string what)
    {
        run();
        Console.WriteLine("PASS remix 8.61: " + what);
    }

    // A launched ship carrying these pieces, each from a minion that died.
    private static (Game Game, Minion Ship) Launched(params string[] pieces)
    {
        var game = New();
        foreach (string id in pieces) Kill(game, Mine(game, id));
        var ship = StarshipRules.Unlaunched(game.Player1);
        Check(ship != null && ship.IsDormant, "861: a ship is being built");
        game.Player1.UsedMana = 0;
        Check(game.Process(game.Player1.Options().OfType<ActivateLocationTask>().First(t => t.Source == ship)), "861: it launches");
        Check(StarshipRules.Unlaunched(game.Player1) == null, "861: no ship is being built any more");
        return (game, ship);
    }

    private static void Spell(Game game, string id, ICharacter target = null)
    {
        game.CurrentPlayer.UsedMana = 0;
        Play(game, game.CurrentPlayer, id, target);
    }

    private static int SpellCost(Game game)
    {
        var card = Add(game.Player1, "CS2_029"); // Fireball (4)
        game.AuraUpdate();
        int cost = card.Cost;
        game.Player1.SetasideZone.Add(game.Player1.HandZone.Remove(card));
        return cost;
    }

    private static Game Saved(Game game) => Game.LoadSnapshot(game.SaveSnapshot());

    private static void ShipTriggers()
    {
        // Felfire Thrusters: once, with the ship's Attack.
        var (game, ship) = Launched("GDB_104", "GDB_100");
        var foes = new[] { Theirs(game, Yeti), Theirs(game, Yeti) };
        Spell(game, "GAME_005");
        Check(ship.AttackDamage == 5 && foes.All(f => f.IsDead || f.Zone != game.Player2.BoardZone), "861: Felfire Thrusters deals the ship's 5 to two enemies");
        var third = Theirs(game, Yeti);
        Spell(game, "GAME_005");
        Check(third.Damage == 0, "861: a Spellburst only once");

        // Starlight Reactor: an Arcane spell is cast again, after every one of them.
        (game, _) = Launched("GDB_108");
        int hand = game.Player1.HandZone.Count;
        Spell(game, "CS2_023");
        Check(game.Player1.HandZone.Count == hand + 4, "861: Starlight Reactor recasts Arcane Intellect");
        game = Saved(game);
        Spell(game, "CS2_023");
        Check(game.Player1.HandZone.Count == hand + 8, "861: and again in a loaded game: " + game.Player1.HandZone.Count);

        // Specimen Claw: attacks what the opponent plays.
        (game, ship) = Launched("GDB_107");
        End(game);
        game.Player2.UsedMana = 0;
        var played = (Minion)Play(game, game.Player2, Yeti);
        Check(played.Damage == 2 && ship.Damage == 4, "861: Specimen Claw attacks the played minion: " + played.Damage + "/" + ship.Damage);

        // Sha'tari Cloakfield: (1) less for each one, aboard or on its own, and only the first spell of the turn.
        (game, ship) = Launched("GDB_103");
        Check(SpellCost(game) == 3, "861: Cloakfield aboard: the first spell costs (1) less: " + SpellCost(game));
        Check(SpellCost(Saved(game)) == 3, "861: in a loaded game too");
        Spell(game, "GAME_005");
        Check(SpellCost(game) == 4, "861: only the first spell");
        Pass(game);
        Check(SpellCost(game) == 3, "861: again next turn");
        var alone = Mine(game, "GDB_103");
        Check(SpellCost(game) == 2, "861: with another on the board, (2) less");
        Kill(game, ship);
        Check(SpellCost(game) == 3, "861: the ship's part goes with it");
        alone.Silence(); game.AuraUpdate();
        Check(SpellCost(game) == 4, "861: and the other's with a Silence");
        (game, _) = Launched("GDB_103", "GDB_103");
        Check(SpellCost(game) == 2, "861: two aboard, (2) less");
        (game, _) = Launched("GDB_101");
        Mine(game, "GDB_103");
        Check(SpellCost(game) == 3, "861: a ship without one adds nothing to a Cloakfield beside it");

        // It wakes into the auras of its board, and a copy of it does the same things.
        var raid = New();
        Kill(raid, Mine(raid, "GDB_101"));
        Mine(raid, "CS2_122"); // Raid Leader
        ship = StarshipRules.Unlaunched(raid.Player1);
        raid.Player1.UsedMana = 0;
        raid.Process(raid.Player1.Options().OfType<ActivateLocationTask>().First(t => t.Source == ship));
        Check(ship.AttackDamage == 3, "861: a launched ship takes its board's auras: " + ship.AttackDamage);
        (game, _) = Launched("GDB_466", "GDB_103");
        Check(game.Player1.BoardZone.Count(StarshipRules.IsShip) == 2 && SpellCost(game) == 2, "861: the Displacer's copy has the Cloakfield too");
    }

    private static void ShipSilenced()
    {
        var (game, ship) = Launched("GDB_104", "GDB_103", "GDB_100", "GDB_108", "GDB_107");
        Check(ship.HasTaunt && ship.AttackDamage == 11 && ship.Health == 21, "861: the ship is the sum of its pieces: " + ship.AttackDamage + "/" + ship.Health);
        ship.Silence(); game.DeathProcessingAndAuraUpdate();
        Check(ship.Zone == game.Player1.BoardZone && ship.AttackDamage == 11 && ship.Health == 21, "861: a silenced ship keeps its stats: " + ship.AttackDamage + "/" + ship.Health);
        Check(!ship.HasTaunt && !ship.CantBeTargetedBySpells, "861: and loses its keywords");
        Check(SpellCost(game) == 4, "861: its Cloakfield");
        var foe = Theirs(game, Yeti);
        int hand = game.Player1.HandZone.Count;
        Spell(game, "CS2_023");
        Check(foe.Damage == 0 && game.Player1.HandZone.Count == hand + 2, "861: its Spellburst and its Reactor");
        End(game);
        game.Player2.UsedMana = 0;
        Play(game, game.Player2, Yeti);
        Check(ship.Damage == 0, "861: its Claw");
        int armor = game.Player1.Hero.Armor;
        Kill(game, ship);
        Check(game.Player1.Hero.Armor == armor, "861: and its Deathrattles");
    }

    private static void ShipReturns()
    {
        var (game, ship) = Launched("GDB_104", "GDB_103", "GDB_100", "SC_403a");
        var me = game.Player1;
        int attack = ship.AttackDamage, health = ship.Health, armor = me.Hero.Armor;
        Spell(game, "GAME_005"); // the Spellburst is spent
        Generic.ReturnToHandBlock(me, ship);
        game.DeathProcessingAndAuraUpdate();
        Check(ship.Zone == me.HandZone && ship.AttackDamage == attack && ship.Health == health && ship.HasTaunt, "861: a returned ship keeps its pieces: " + ship.AttackDamage + "/" + ship.Health);
        Check(StarshipRules.Launched(me).Length == 1, "861: it was still launched this game");
        Pass(game);
        Check(SpellCost(game) == 4, "861: its Cloakfield does nothing in hand");
        game = Saved(game); me = game.Player1; ship = me.HandZone.OfType<Minion>().Single(StarshipRules.IsShip);
        me.UsedMana = 0;
        Check(game.Process(PlayCardTask.Any(me, ship)) && ship.Zone == me.BoardZone && !ship.IsDormant, "861: it is played again, awake");
        Check(ship.AttackDamage == attack && ship.Health == health && ship.HasTaunt && ship.CantBeTargetedBySpells, "861: as it was");
        Check(me.Hero.Armor == armor, "861: and is not launched again");
        Check(StarshipRules.Unlaunched(me) == null && !me.Options().OfType<ActivateLocationTask>().Any(), "861: nor can be");
        Check(SpellCost(game) == 3, "861: its Cloakfield works");
        var foe = Theirs(game, "CS2_200"); // 6/7
        Spell(game, "GAME_005");
        Check(foe.Damage == attack || foe.Zone != game.Player2.BoardZone, "861: its Spellburst is a new one");
        Kill(game, Mine(game, "GDB_101"));
        Check(StarshipRules.Unlaunched(me) is Minion next && next != ship, "861: the next piece starts another ship");
        Kill(game, ship);
        Check(me.Hero.Armor == armor + 4, "861: its Deathrattle runs");

        // The ship's card summoned by something else is an empty ship, not one being built.
        var stray = Mine(New(), "GDB_100t2");
        Check(StarshipRules.Unlaunched(stray.Controller) == null, "861: a ship summoned awake is not being built");
        // Stolen: it works for its new owner, with its Spellburst still spent.
        (game, ship) = Launched("GDB_104", "GDB_103");
        Spell(game, "GAME_005");
        var theirs = Theirs(game, Yeti);
        new SabberStoneCore.Tasks.SimpleTasks.ControlTask(SabberStoneCore.Tasks.SimpleTasks.EntityType.TARGET).Process(game, game.Player2, theirs, ship);
        game.DeathProcessingAndAuraUpdate();
        Check(ship.Controller == game.Player2 && SpellCost(game) == 4, "861: a stolen ship leaves its old owner's spells alone");
        End(game);
        var card = Add(game.Player2, "CS2_029"); game.AuraUpdate();
        Check(card.Cost == 3, "861: and helps the new owner's");
        var mine = Mine(game, Yeti);
        Spell(game, "GAME_005");
        Check(mine.Damage == 0, "861: a spent Spellburst stays spent");
    }

    private static void SilencedKeywords()
    {
        const GameTag Spellburst = (GameTag)1427, Frenzy = (GameTag)1637, HonorableKill = (GameTag)1920, Overheal = (GameTag)2821;
        foreach (bool silenced in new[] { false, true })
        {
            string how = silenced ? " silenced" : "";
            // Overkill, Ironhide Direhorn (7/7): a 5/5 Runt.
            var game = New(); var me = game.Player1;
            var horn = Mine(game, "TRL_232"); horn.IsExhausted = false;
            if (silenced) horn.Silence();
            Check(horn[GameTag.OVERKILL] == (silenced ? 0 : 1), "861: the Overkill icon" + how);
            var prey = Theirs(game, Boar);
            Check(game.Process(MinionAttackTask.Any(me, horn, prey)), "861: the Direhorn attacks" + how);
            Check(Count(me, "TRL_232t") == (silenced ? 0 : 1), "861: Overkill" + how);

            // Honorable Kill, Sneaky Scout (3/2) on a 2/3.
            game = New(); me = game.Player1;
            var scout = Mine(game, "AV_123"); scout.IsExhausted = false;
            if (silenced) scout.Silence();
            Check(scout[HonorableKill] == (silenced ? 0 : 1), "861: the Honorable Kill icon" + how);
            var brute = Theirs(game, "CS2_120"); // River Crocolisk
            Check(game.Process(MinionAttackTask.Any(me, scout, brute)), "861: the Scout attacks" + how);
            game.AuraUpdate();
            Check(me.Hero.HeroPower.Cost == (silenced ? 2 : 0), "861: Honorable Kill" + how + ": " + me.Hero.HeroPower.Cost);

            // Frenzy, Spellburst, Overheal and Inspire were right: their trigger goes, or the rule asks.
            game = New(); me = game.Player1;
            Theirs(game, Yeti).BaseHealth += 30;
            foreach (var (id, icon) in new[] { ("BAR_020", Frenzy), ("SCH_231", Spellburst), ("ETC_339", Overheal), ("AT_099", GameTag.INSPIRE) })
            {
                var body = Mine(game, id);
                Check(body[icon] == 1, "861: " + id + " prints its keyword");
                if (silenced) body.Silence();
                Check(body[icon] == (silenced ? 0 : 1), "861: the icon of " + id + how);
                body.BaseHealth += 20;
                string before = Shape(game);
                if (icon == Frenzy) { Generic.DamageCharFunc(game.Player2.Hero, body, 1, false); game.DeathProcessingAndAuraUpdate(); body.Damage = 0; }
                else if (icon == Spellburst) Spell(game, "GAME_005");
                else if (icon == Overheal) { HealingRules.Heal(me.Hero, new ICharacter[] { body }.ToList(), 3); game.DeathProcessingAndAuraUpdate(); }
                else
                {
                    int ping = game.Player2.Hero.Damage; me.UsedMana = 0;
                    Check(game.Process(HeroPowerTask.Any(me, game.Player2.Hero)), "861: the Hero Power is used");
                    game.Player2.Hero.Damage = ping;
                }
                Check((Shape(game) != before) == !silenced, "861: " + id + how + ": " + before + " -> " + Shape(game));
                me.SetasideZone.Add(me.BoardZone.Remove(body));
            }
        }
    }

    // What Frenzy, Spellburst, Overheal and Inspire change here: the boards, the hand and the armor.
    private static string Shape(Game game) => string.Join(",", new[] { game.Player1, game.Player2 }.SelectMany(p =>
        p.BoardZone.Select(m => m.Card.Id + m.AttackDamage + "/" + m.BaseHealth))) + " " + game.Player1.HandZone.Count + " " + game.Player1.Hero.Armor
        + " " + (game.Player2.BoardZone.Sum(m => m.Damage) + game.Player2.Hero.Damage);

    private static void WeaponBuff()
    {
        foreach (var (id, harm, edge) in new[] { ("ETC_717", 1, 3), ("ETC_717t", 3, 1) })
        {
            var game = New(); var me = game.Player1;
            Play(game, me, "CS2_106"); // Fiery War Axe (3/2)
            me.UsedMana = 0;
            Play(game, me, id, game.Player2.Hero);
            Check(game.Player2.Hero.Damage == harm && me.Hero.Weapon.AttackDamage == 3 + edge && me.Hero.Weapon.Durability == 2,
                "861: " + id + " gives the weapon +" + edge + " Attack: " + me.Hero.Weapon.AttackDamage + "/" + me.Hero.Weapon.Durability);
            game = Saved(game);
            Check(game.Player1.Hero.Weapon.AttackDamage == 3 + edge, "861: and it is saved");
            var bare = New();
            Play(bare, bare.Player1, id, bare.Player2.Hero);
            Check(bare.Player2.Hero.Damage == harm, "861: " + id + " with no weapon");
        }
        var both = New();
        Play(both, both.Player1, "CS2_106");
        SabberStoneCore.CardSets.Client.Sets.RemixKit.Buff(both, both.Player1.Hero, both.Player1.Hero.Weapon, 1, 2);
        Check(both.Player1.Hero.Weapon.AttackDamage == 4 && both.Player1.Hero.Weapon.Durability == 4, "861: a weapon's +1/+2 is Attack and Durability");
        // Twinbow Terrorcoil, which the sweep's battery never plays after a spell: the next spell casts twice, once.
        var naga = New(); var hand = naga.Player1.HandZone;
        var coil = Add(naga.Player1, "TSC_071");
        Spell(naga, "GAME_005");
        naga.Player1.UsedMana = 0;
        Check(naga.Process(PlayCardTask.Any(naga.Player1, coil)), "861: the Terrorcoil is played");
        int held = hand.Count;
        Spell(naga, "CS2_023");
        Check(hand.Count == held + 4, "861: the next spell casts twice");
        Spell(naga, "CS2_023");
        Check(hand.Count == held + 6, "861: and only that one");
    }

    private static void ArmorDamage()
    {
        var game = New(); var me = game.Player1;
        me.Hero.Armor = 10;
        var prey = Theirs(game, Yeti); prey.BaseHealth += 20;
        Spell(game, "CS2_029", me.Hero); // Fireball, all of it on Armor
        Check(me.Hero.Damage == 0 && me.Hero.Armor == 4, "861: Armor took the Fireball");
        me.UsedMana = 0;
        Play(game, me, "DED_503", prey);
        Check(prey.Damage == 6, "861: Shadowblade Slinger deals the 6 damage taken: " + prey.Damage);
    }

    private static Game Boss(Card power, int turns = 0)
    {
        var game = new Game(new SabberStoneCore.Config.GameConfig { RandomSeed = 5, StartPlayer = 1, Shuffle = false, SkipMulligan = true,
            History = true, Logging = false, FormatType = FormatType.FT_WILD, Player1HeroClass = CardClass.MAGE,
            Player2HeroClass = CardClass.WARRIOR, Player2HeroPowerCard = power,
            Player1Deck = Enumerable.Repeat(Cards.FromId(Yeti), 20).ToList(), Player2Deck = Enumerable.Repeat(Cards.FromId(Yeti), 20).ToList() });
        game.StartGame();
        foreach (var p in new[] { game.Player1, game.Player2 }) p.BaseMana = 10;
        return game;
    }

    private static void ReplacedPower()
    {
        // Every Hero Power with an effect of its own that a fight can start with.
        int stopped = 0;
        foreach (var card in Cards.All.Where(c => c.Type == CardType.HERO_POWER && c.Implemented && (c.Power?.Aura != null || c.Power?.Trigger != null)))
            foreach (bool hero in new[] { false, true })
            {
                var game = Boss(card);
                var boss = game.Player2; var old = boss.Hero.HeroPower;
                if (old.ActivatedTrigger == null && old.OngoingEffect == null) continue; // one its boss switches on later
                if (hero) { End(game); boss.UsedMana = 0; Play(game, boss, "EX1_323"); } // Lord Jaraxxus
                else new SabberStoneCore.Tasks.SimpleTasks.ReplaceHeroPower(Cards.FromId("CS2_102")).Process(game, boss, boss.Hero, null);
                game.AuraUpdate();
                Check(boss.Hero.HeroPower != old && old.ActivatedTrigger == null && old.OngoingEffect == null && !game.Auras.Any(a => a.Owner == old),
                    "861: " + card.Id + " stops when it is replaced" + (hero ? " by a hero's" : ""));
                stopped++;
            }
        Check(stopped > 50, "861: the sweep sees the passives: " + stopped);

        // The effect itself: Battlecries trigger twice for both players, until the power goes.
        var doubled = Boss(Cards.FromId("GILA_BOSS_47p"));
        int Battlecry(Game game) { int before = game.Player2.Hero.Damage; game.Player1.UsedMana = 0; Play(game, game.Player1, "CS2_189", game.Player2.Hero); return game.Player2.Hero.Damage - before; }
        Check(Battlecry(doubled) == 2, "861: the boss's passive doubles a Battlecry");
        new SabberStoneCore.Tasks.SimpleTasks.ReplaceHeroPower(Cards.FromId("CS2_102")).Process(doubled, doubled.Player2, doubled.Player2.Hero, null);
        doubled.AuraUpdate();
        Check(Battlecry(doubled) == 1 && Battlecry(Saved(doubled)) == 1, "861: and no more once it is replaced");

        // Set aside for two uses of another power, it comes back working.
        doubled = Boss(Cards.FromId("GILA_BOSS_47p"));
        var sulfuras = doubled.Player2;
        BasicHeroPowerRules.SwapForTwoUses(sulfuras, sulfuras.Hero);
        doubled.AuraUpdate();
        Check(Battlecry(doubled) == 1, "861: a power set aside does nothing");
        for (int i = 0; i < 2; i++) BasicHeroPowerRules.AfterUse(sulfuras.Hero.HeroPower);
        Check(sulfuras.Hero.HeroPower.Card.Id == "GILA_BOSS_47p" && Battlecry(doubled) == 2, "861: and works again when it returns");
    }
    private static bool Answered(Game game, Controller me) { CoreCostProof.Answer(game, me.Choice.Choices[0]); return me.Choice == null; }

    private static void Icons()
    {
        const int Trigger = (int)GameTag.TRIGGER_VISUAL, HonorableKill = 1920;
        void Acts(Game game, int source, int keyword, string name, Action act)
        {
            int from = game.PowerHistory.Full.Count;
            act();
            var blocks = game.PowerHistory.Full.Skip(from).OfType<SabberStoneCore.Kettle.PowerHistoryBlockStart>()
                .Where(b => b.BlockType == BlockType.TRIGGER && b.Source == source && b.TriggerKeyword == keyword);
            Check(blocks.Count() == 1, "861: " + name + " acts in its own activation, once: " + blocks.Count());
        }
        var game = New(); var me = game.Player1;
        var scout = Mine(game, "AV_123"); scout.IsExhausted = false;
        var prey = Theirs(game, "CS2_120");
        Acts(game, scout.Id, HonorableKill, "Sneaky Scout", () => Check(game.Process(MinionAttackTask.Any(me, scout, prey)), "861: the Scout attacks"));
        Check(me.Hero.HeroPower.Cost == 0, "861: the next Hero Power costs (0)");
        me.UsedMana = 0;
        Check(game.Process(HeroPowerTask.Any(me, game.Player2.Hero)), "861: the Hero Power is used");
        game.AuraUpdate();
        Check(me.Hero.HeroPower.Cost == 2, "861: and only that one");

        game = New();
        var champion = Mine(game, "JAIL_330");
        Acts(game, champion.Id, Trigger, "Dalaran Champion", () => Spell(game, "CS2_092", champion)); // Blessing of Kings
        Check(champion.AttackDamage == 8 && champion.Health == 8, "861: +4/+4 and +1/+1");
        var held = (Minion)Add(game.Player1, "JAIL_330");
        int at = game.PowerHistory.Full.Count;
        SabberStoneCore.CardSets.Client.Sets.RemixKit.Buff(game, game.Player1.Hero, held, 1, 1);
        Check(held.AttackDamage == 5 && !game.PowerHistory.Full.Skip(at).OfType<SabberStoneCore.Kettle.PowerHistoryBlockStart>().Any(b => b.Source == held.Id),
            "861: in hand it grows with no activation");

        game = New(); me = game.Player1;
        var jaxon = Mine(game, "SW_045");
        var tradeable = Add(me, "CORE_SW_072");
        me.UsedMana = 0;
        Acts(game, jaxon.Id, Trigger, "Auctioneer Jaxon", () => Check(game.Process(me.Options().First(o => o.PlayerTaskType == PlayerTaskType.TRADE_CARD && o.Source == tradeable)), "861: the trade"));

        game = New();
        var vashj = Mine(game, "REV_925");
        Acts(game, vashj.Id, Trigger, "Baroness Vashj", () => Spell(game, "EX1_246", vashj)); // Hex
        Check(vashj.Card.Id == "REV_925" && game.Player1.BoardZone.Count == 2, "861: the Frog is summoned instead");

        game = New();
        var vault = Mine(game, "TLC_483");
        me = game.Player1; me.UsedMana = 0;
        Acts(game, vault.Id, Trigger, "Vault Breaker", () =>
        {
            Spell(game, "CORE_BAR_541", game.Player2.Hero); // Runed Orb
            Check(me.Choice != null && Answered(game, me), "861: a spell is discovered: " + me.Choice?.Choices.Count + " " + game.Player2.Hero.Damage);
        });
        var found = me.HandZone.Last();
        Check(found.Cost == Math.Max(0, found.Card.Cost - 1), "861: it costs (1) less");
    }
}
