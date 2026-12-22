using System;
using System.Linq;
using SabberStoneCore.Config;
using SabberStoneCore.Enums;
using SabberStoneCore.Model;
using SabberStoneCore.Model.Entities;
using SabberStoneCore.Tasks.PlayerTasks;
using static Core2026Proof;

// The remix's alternative hero powers for the run's player (remix/heropowers/inventory.md): GameConfig.Player1HeroPowerCard
// gives the hero one in place of its own, it survives a snapshot, and each does what its 37.0 client text says.
internal static class AdventureHeroPowersProof
{
    private static void Check(bool value, string message) => Core2026Proof.Check(value, "adventure hero powers: " + message);

    private static Game Fight(string power, CardClass hero = CardClass.MAGE, string[] deck = null, string[] opponentDeck = null)
    {
        var config = new GameConfig {
            StartPlayer = 1, Player1HeroClass = hero, Player2HeroClass = CardClass.WARRIOR,
            Player1Deck = (deck ?? Enumerable.Repeat("CS2_182", 10).ToArray()).Select(Cards.FromId).ToList(),
            Player2Deck = (opponentDeck ?? Enumerable.Repeat("CS2_120", 10).ToArray()).Select(Cards.FromId).ToList(),
            Shuffle = false, SkipMulligan = true, History = true, RandomSeed = 7, SkipCoin = true,
            Player1HeroPowerCard = power == null ? null : Cards.FromId(power),
        };
        var game = new Game(config);
        game.StartGame();
        return game;
    }

    private static bool Use(Game game, ICharacter target = null, int chooseOne = 0)
    {
        var c = game.CurrentPlayer;
        c.BaseMana = 10; c.UsedMana = 0;
        var task = c.Options().FirstOrDefault(t => t.PlayerTaskType == PlayerTaskType.HERO_POWER && t.Target?.Id == target?.Id
            && (chooseOne == 0 || ((HeroPowerTask)t).ChooseOne == chooseOne));
        return task != null && game.Process(task);
    }

    private static bool CanTarget(Game game, ICharacter target) =>
        game.CurrentPlayer.Options().Any(t => t.PlayerTaskType == PlayerTaskType.HERO_POWER && t.Target?.Id == target.Id);

    private static bool Usable(Game game)
    {
        var c = game.CurrentPlayer;
        c.BaseMana = 10; c.UsedMana = 0;
        return c.Options().Any(t => t.PlayerTaskType == PlayerTaskType.HERO_POWER);
    }

    private static void NextOwnTurn(Game game) { End(game); End(game); }

    private static bool Has(IPlayable playable, string enchantment) => playable.AppliedEnchantments?.Any(e => e.Card.Id == enchantment) == true;

    private static Game Reload(Game game) => Game.LoadSnapshot(game.SaveSnapshot());

    [GroupProof("adventure-hero-powers")]
    internal static void HeroPowers()
    {
        // The config field: the hero keeps its own power without it, takes the given one with it, also after a snapshot.
        Check(Fight(null).Player1.Hero.HeroPower.Card.Id == "CS2_034", "no hero power card keeps the hero's own");
        Check(Fight(null).Player2.Hero.HeroPower.Card.Id == "CS2_102", "the opponent keeps its own");
        var given = Fight("DALA_Mage_HP2");
        Check(given.Player1.Hero.HeroPower.Card.Id == "DALA_Mage_HP2", "the given hero power replaces the hero's");
        Check(Reload(given).Player1.Hero.HeroPower.Card.Id == "DALA_Mage_HP2", "the given hero power survives a snapshot");

        Dalaran();
        MonsterHuntAndRumble();
        Tombs();
        AlreadyInTheEngine();
        ChooseOneOptions();
        Training();
    }

    // remix 9.3, the map's training (remix/heropowers/training.json): the three powers whose cost the remix sets, and the five of
    // bosses in the player's hands, each also after a snapshot: the options the client gets aim the ones that aim.
    private static void Training()
    {
        Check(Fight("DALA_Mage_HP1").Player1.Hero.HeroPower.Cost == 2 && Fight("ULDA_Reno_HP2").Player1.Hero.HeroPower.Cost == 1, "Burning Wit costs (2) and Relicologist (1)");
        Game[] Both(string power, CardClass cls) { Game g = Fight(power, cls); return new[] { g, Reload(Fight(power, cls)) }; }
        System.Collections.Generic.List<int> Targets(Game g)
        {
            var c = g.Player1; c.BaseMana = 10; c.UsedMana = 0;
            var option = SabberStoneCore.Kettle.PowerOptionsBuilder.AllOptions(g, c.Options()).PowerOptionList.Single(o => o.MainOption?.EntityId == c.Hero.HeroPower.Id);
            return option.MainOption.Targets?.ToList() ?? new System.Collections.Generic.List<int>();
        }

        foreach (Game g in Both("DALA_BOSS_01px", CardClass.DEATHKNIGHT))
        {
            var mine = Summon(g.Player1, "CS2_182"); var theirs = Summon(g.Player2, "CS2_182");
            g.Player1.Hero.Damage = 10;
            Check(g.Player1.Hero.HeroPower.Cost == 2 && Targets(g).OrderBy(id => id).SequenceEqual(new[] { mine.Id, theirs.Id }.OrderBy(id => id)),
                "Chomp costs (2) and aims at any minion and at no hero");
            Check(Use(g, theirs) && theirs.Damage == 2 && g.Player1.Hero.Damage == 8 && g.Player1.UsedMana == 2, "Chomp: 2 damage, 2 Health back");
        }
        foreach (Game g in Both("JAIL_EVENT_101hp", CardClass.DEMONHUNTER))
        {
            var c = g.Player1;
            Check(c.Hero.HeroPower.Cost == 1 && c.Hero.HeroPower[(GameTag)2] == 2 && Targets(g).Count == 0 && Use(g) && g.Player2.Hero.Health == 28
                && c.Hero.HeroPower.IsExhausted, "Collapsing Star costs (1), says 2 and deals it to the only enemy");
            Summon(c, "CS2_182");
            Check(c.Hero.HeroPower.IsExhausted, "a Yeti does not refresh it");
            Summon(c, "CS2_065");
            Check(!c.Hero.HeroPower.IsExhausted && Use(g) && g.Player2.Hero.Health == 26, "a Demon does");
        }
        // Not a hero power, but as short: the client reads a sleeper's turns left from an enchantment, so each one has its own, and it counts.
        foreach (Card card in Cards.All.Where(card => card.Dormant?.Turns > 0 && card[GameTag.ENCHANTMENT_BANNER_TEXT] == 0))
        {
            Check(card.Dormant.ConditionId != null, card.Id + " (" + card.Name + ") sleeps with nothing that shows its turns");
            Game g = Fight("JAIL_EVENT_101hp", CardClass.DEMONHUNTER);
            var sleeper = Summon(g.Player1, card.Id);
            int Shown() => sleeper.AppliedEnchantments.Single(e => e.Card.Id == card.Dormant.ConditionId)[GameTag.TAG_SCRIPT_DATA_NUM_1];
            Check(sleeper.IsDormant && Shown() == card.Dormant.Turns && SabberStoneCore.Actions.DormantRules.Accelerate(sleeper, 1), card.Id + " sleeps");
            Check(card.Dormant.Turns == 1 ? !sleeper.IsDormant : Shown() == card.Dormant.Turns - 1, card.Id + " counts down");
        }
        foreach (Game g in Both("DALA_BOSS_53px", CardClass.DEMONHUNTER))
        {
            var mine = Summon(g.Player1, "CS2_182"); Summon(g.Player2, "CS2_182");
            Check(g.Player1.Hero.HeroPower.Cost == 3 && Targets(g).SequenceEqual(new[] { mine.Id }) && Use(g, mine), "Illidari Rebirth costs (3) and aims at the player's minions");
            mine.Destroy(); g.DeathProcessingAndAuraUpdate();
            Check(g.Player1.BoardZone.Single().Card.Id == "CS2_182" && g.Player1.BoardZone.Single().Health == 1, "the minion comes back with 1 Health");
        }
        foreach (Game g in Both("ULDA_BOSS_66p", CardClass.SHAMAN))
        {
            Check(g.Player1.Hero.HeroPower.Cost == 2 && Targets(g).Count == 0 && Use(g), "Masterful Djinn is used with no target, for (2)");
            var servant = g.Player1.BoardZone.Single();
            Check(servant.Card.Id == "ULDA_026" && new[] { GameTag.TAUNT, GameTag.RUSH, GameTag.WINDFURY, GameTag.DIVINE_SHIELD }.Count(k => servant[k] > 0) == 1
                && g.Player2.BoardZone.Count == 0, "Masterful Djinn summons its Servant on the player's side, with one keyword");
        }
        foreach (Game g in Both("ULDA_BOSS_27p", CardClass.PRIEST))
        {
            int own = g.Player1.HandZone.Count, theirs = g.Player2.HandZone.Count;
            Check(Targets(g).Count == 0 && Use(g) && g.Player1.HandZone.Count == own + 1 && g.Player2.HandZone.Count == theirs && g.Player1.HandZone.Last().Card.Id == "CS2_120",
                "Retired Treasure Hunter copies a card of the opponent's hand, which keeps it");
        }
        foreach (Game g in Both("GILA_BOSS_40p", CardClass.PRIEST))
        {
            var mine = Summon(g.Player1, "CS2_182"); var theirs = Summon(g.Player2, "CS2_120");
            Check(Targets(g).OrderBy(id => id).SequenceEqual(new[] { mine.Id, theirs.Id }.OrderBy(id => id)), "Grafted Bark aims at any minion and at no hero");
            int hand = g.Player1.HandZone.Count;
            Check(Use(g, mine) && g.Player1.HandZone.Count == hand + 1, "Grafted Bark adds a copy to the player's hand");
            var copy = (Minion)g.Player1.HandZone.Last();
            Check(copy.Card.Id == "CS2_182" && copy.AttackDamage == 2 && copy.Health == 2 && copy.Cost == 2 && mine.AttackDamage == 4, "the copy is a 2/2 that costs (2); the minion stays");
        }
        foreach (Game g in Both("ULDA_BOSS_18p", CardClass.WARLOCK))
        {
            var mine = Summon(g.Player1, "CS2_120"); var theirs = Summon(g.Player2, "CS2_120");
            Check(Targets(g).OrderBy(id => id).SequenceEqual(new[] { mine.Id, theirs.Id }.OrderBy(id => id)), "Plagued Horde aims at any minion and at no hero");
            Check(Use(g, mine), "Plagued Horde used");
            mine.Destroy(); g.DeathProcessingAndAuraUpdate();
            Check(g.Player2.Hero.Health == 28 && g.Player1.Hero.Health == 30, "Plagued Horde: the player's minion dies and the opponent takes 2");
        }
    }

    // A Choose One power given as the hero's own (Malfurion's Plague Lord, Elise's Might): the options the client gets
    // carry its two branches as sub-options, or the client never opens its picker, sends the power with no branch, and the
    // plugin refuses it (remix.8.3 live: LOCAL_OPTION_REFUSED matches=0). The hero's own power is offered with no task
    // Source, so this goes through Controller.Options, not hand-built tasks. The branches reach the history as full
    // entities whose PARENT_CARD is the power, which is how the client links them as the power's sub-cards.
    private static void ChooseOneOptions()
    {
        foreach (string id in new[] { "ICC_832p", "ULDA_Elise_HP1" })
        {
            Game first = Fight(id, CardClass.DRUID);
            foreach (Game g in new[] { first, Reload(first) })
            {
                var c = g.Player1; c.BaseMana = 10; c.UsedMana = 0;
                var power = c.Hero.HeroPower;
                var tasks = c.Options();
                var options = SabberStoneCore.Kettle.PowerOptionsBuilder.AllOptions(g, tasks);
                var option = options.PowerOptionList.SingleOrDefault(o => o.MainOption?.EntityId == power.Id);
                Check(option != null, id + ": the power is offered");
                Check(option.SubOptions.Select(o => o.EntityId).SequenceEqual(power.ChooseOnePlayables.Select(p => p.Id)),
                    id + ": its two branches are the option's sub-options, got [" + string.Join(",", option.SubOptions.Select(o => o.EntityId)) + "]");
                Check(power.ChooseOnePlayables.All(p => p[GameTag.PARENT_CARD] == power.Id), id + ": each branch's PARENT_CARD is the power");
            }
            Check(first.PowerHistory.Full.OfType<SabberStoneCore.Kettle.PowerHistoryFullEntity>()
                .Count(e => first.Player1.Hero.HeroPower.ChooseOnePlayables.Any(p => p.Id == e.Entity.Id)
                    && e.Entity.Tags.TryGetValue(GameTag.PARENT_CARD, out int parent) && parent == first.Player1.Hero.HeroPower.Id) == 2,
                id + ": both branches reach the history as full entities linked to the power");
        }
    }

    // Death Knight and upgraded basic powers the engine already had: given from the start, not by a hero card.
    private static void AlreadyInTheEngine()
    {
        foreach (string id in new[] { "ICC_481p", "ICC_828p", "ICC_829p", "ICC_830p", "ICC_831p", "ICC_832p", "ICC_833h", "ICC_834h",
                     "AT_132_DRUID", "AT_132_HUNTER", "AT_132_MAGE", "AT_132_PALADIN", "AT_132_PRIEST", "AT_132_ROGUE", "AT_132_SHAMAN",
                     "AT_132_WARLOCK", "AT_132_WARRIOR" })
        {
            var g = Fight(id);
            Summon(g.Player1, "CS2_120");
            Check(g.Player1.Hero.HeroPower.Card.Id == id && Usable(g), id + " is given and usable");
        }

        // Voidform refreshes after you play a card.
        var v = Reload(Fight("ICC_830p", CardClass.PRIEST));
        Check(Use(v, v.Player2.Hero) && !Usable(v), "Voidform used");
        Play(v, v.Player1, "CS2_120");
        Check(Use(v, v.Player2.Hero) && v.Player2.Hero.Health == 26, "Voidform refreshes after a card is played");

        // Death's Shadow (passive): a Shadow Reflection in hand during your turn.
        var d = Fight("ICC_827p", CardClass.ROGUE);
        Check(!Usable(d), "Death's Shadow is passive");
        NextOwnTurn(d);
        Check(d.Player1.HandZone.Any(p => p.Card.Id == "ICC_827t"), "Death's Shadow adds a Shadow Reflection");
    }

    private static void Dalaran()
    {
        // Lifebloom.
        var g = Fight("DALA_Druid_HP1", CardClass.DRUID);
        var yeti = Summon(g.Player1, "CS2_182"); yeti[GameTag.DAMAGE] = 3;
        Check(Use(g, yeti) && yeti.Damage == 0, "Lifebloom restores a minion to full Health");

        // Touch of Bark.
        g = Fight("DALA_Druid_HP2", CardClass.DRUID);
        var croc = Summon(g.Player1, "CS2_120");
        Check(Use(g, croc) && croc.AttackDamage == 3 && croc.Health == 4, "Touch of Bark gives +1/+1");

        // Opportunist: +2 Attack this turn only.
        g = Fight("DALA_Hunter_HP1", CardClass.HUNTER);
        croc = Summon(g.Player1, "CS2_120");
        Check(Use(g, croc) && croc.AttackDamage == 4, "Opportunist gives +2 Attack");
        End(g);
        Check(croc.AttackDamage == 2, "Opportunist's Attack lasts this turn only");

        // Pet Training: the Chameleon shifts into a random 1-cost minion at the start of each of your turns in hand.
        g = Fight("DALA_Hunter_HP2", CardClass.HUNTER);
        Check(Use(g) && g.Player1.HandZone.Any(p => p.Card.Id == "DALA_Hunter_HP2t"), "Pet Training adds a Shifting Chameleon");
        g = Reload(g);
        NextOwnTurn(g);
        var shifted = g.Player1.HandZone.Where(p => Has(p, "DALA_Hunter_HP2e")).ToList();
        Check(shifted.Count == 1 && shifted[0].Card.Type == CardType.MINION && shifted[0].Card.Cost == 1 && shifted[0].Card.Id != "DALA_Hunter_HP2t",
            "the Chameleon became a 1-cost minion that keeps shifting");
        NextOwnTurn(g);
        Check(g.Player1.HandZone.Count(p => Has(p, "DALA_Hunter_HP2e")) == 1, "it keeps shifting the next turn");

        // Burning Wit.
        g = Fight("DALA_Mage_HP1");
        int cheap = g.Player1.HandZone.Count(p => p.Cost == 2);
        Check(Use(g) && g.Player1.HandZone.Count(p => p.Cost == 2) == cheap + 1, "Burning Wit makes a 4-cost card cost 2");

        // Frostburn: Freeze; an already Frozen target takes 2 damage instead (and stays Frozen).
        g = Fight("DALA_Mage_HP2");
        var thawed = Summon(g.Player2, "CS2_120");
        Check(Use(g, thawed) && thawed.IsFrozen && thawed.Damage == 0, "Frostburn freezes an unfrozen character");
        g = Fight("DALA_Mage_HP2");
        var frozen = Summon(g.Player2, "CS2_120"); frozen.IsFrozen = true;
        Check(Use(g, frozen) && frozen.Damage == 2 && frozen.IsFrozen, "Frostburn deals 2 to a Frozen character");

        // Backup.
        g = Fight("DALA_Paladin_HP1", CardClass.PALADIN);
        Check(Use(g) && g.Player1.HandZone.Count(p => p.Card.Id == "CS2_101t") == 3, "Backup adds three Silver Hand Recruits");

        // Boon of Light: friendly minions only.
        g = Fight("DALA_Paladin_HP2", CardClass.PALADIN);
        croc = Summon(g.Player1, "CS2_120");
        var enemy = Summon(g.Player2, "CS2_120");
        Check(!CanTarget(g, enemy), "Boon of Light cannot target an enemy minion");
        Check(Use(g, croc) && croc.HasDivineShield, "Boon of Light gives Divine Shield");

        // Distort.
        g = Fight("DALA_Priest_HP1", CardClass.PRIEST);
        croc = Summon(g.Player1, "CS2_120");
        Check(Use(g, croc) && croc.AttackDamage == 3 && croc.Health == 2, "Distort swaps Attack and Health");

        // Soothe: -2 Attack until the caster's next turn, through the opponent's turn and a snapshot.
        g = Fight("DALA_Priest_HP2", CardClass.PRIEST);
        enemy = Summon(g.Player2, "CS2_120");
        Check(Use(g, enemy) && enemy.AttackDamage == 0, "Soothe gives -2 Attack");
        End(g);
        g = Reload(g);
        enemy = g.Player2.BoardZone.First(m => m.Card.Id == "CS2_120");
        Check(enemy.AttackDamage == 0, "Soothe lasts through the opponent's turn");
        End(g);
        Check(enemy.AttackDamage == 2 && !Has(enemy, "DALA_Priest_HP2e"), "Soothe ends at the start of the caster's next turn");

        // Yoink!: a card of another class.
        g = Fight("DALA_Rogue_HP1", CardClass.ROGUE);
        int hand = g.Player1.HandZone.Count;
        Check(Use(g) && g.Player1.HandZone.Count == hand + 1, "Yoink! adds a card");
        var yoinked = g.Player1.HandZone.Last().Card;
        Check(yoinked.Class != CardClass.ROGUE && yoinked.Class != CardClass.NEUTRAL, "Yoink!'s card is from another class: " + yoinked.Id);

        // Cut-less: undamaged minions only.
        g = Fight("DALA_Rogue_HP2", CardClass.ROGUE);
        var hurt = Summon(g.Player2, "CS2_120"); hurt[GameTag.DAMAGE] = 1;
        enemy = Summon(g.Player2, "CS2_120");
        Check(!CanTarget(g, hurt) && !CanTarget(g, g.Player2.Hero), "Cut-less cannot target a damaged minion or a hero");
        Check(Use(g, enemy) && enemy.Damage == 2, "Cut-less deals 2 to an undamaged minion");

        // Evolution.
        g = Fight("DALA_Shaman_HP1", CardClass.SHAMAN);
        croc = Summon(g.Player1, "CS2_120");
        Check(Use(g, croc) && g.Player1.BoardZone.Count == 1 && g.Player1.BoardZone[0].Card.Cost == 3, "Evolution transforms into a 3-cost minion");

        // Refresh.
        g = Fight("DALA_Shaman_HP2", CardClass.SHAMAN);
        hand = g.Player1.HandZone.Count;
        Check(Use(g) && g.Player1.HandZone.Count == hand + 1 && g.Player1.OverloadOwed == 1, "Refresh draws a card and Overloads (1)");
        End(g); End(g);
        Check(g.Player1.OverloadLocked == 1, "the Overload locks a crystal the next turn");

        // Pain Split.
        g = Fight("DALA_Warlock_HP1", CardClass.WARLOCK);
        Check(Use(g, g.Player2.Hero) && g.Player1.Hero.Health == 28 && g.Player2.Hero.Health == 28, "Pain Split: take 2, deal 2");

        // The Pact.
        g = Fight("DALA_Warlock_HP2", CardClass.WARLOCK);
        Check(Use(g) && g.Player1.Hero.Health == 28 && g.Player1.BoardZone.Any(m => m.Card.Id == "DALA_Warlock_HP2t" && m.AttackDamage == 2 && m.Health == 2),
            "The Pact: take 2, summon a 2/2 Imp");

        // Invigorating Brew.
        g = Fight("DALA_Warrior_HP1", CardClass.WARRIOR);
        croc = Summon(g.Player1, "CS2_120");
        Check(Use(g, croc) && croc.AttackDamage == 4 && croc.Health == 2, "Invigorating Brew: 1 damage and +2 Attack");

        // Undermine: the opponent draws an Explosive and takes 3 (its deck is otherwise empty after the opening hand).
        g = Fight("DALA_Warrior_HP2", CardClass.WARRIOR, opponentDeck: Enumerable.Repeat("CS2_120", 4).ToArray());
        Check(g.Player2.DeckZone.Count == 0, "the opponent's deck is drawn out");
        Check(Use(g) && g.Player2.DeckZone.Count(p => p.Card.Id == "DALA_Warrior_HP2t") == 2, "Undermine shuffles two Explosives");
        var explosive = g.Player2.DeckZone.First(p => p.Card.Id == "DALA_Warrior_HP2t");
        SabberStoneCore.Actions.Generic.Draw(g.Player2, explosive);
        Check(g.Player2.Hero.Health == 23 && g.Player2.DeckZone.Count == 0 && !g.Player2.HandZone.Any(p => p.Card.Id == "DALA_Warrior_HP2t"),
            "a drawn Explosive casts itself: its drawer takes 3 and draws again (the other Explosive: 3 more, then 1 Fatigue)");
    }

    private static void MonsterHuntAndRumble()
    {
        // Dog Whistle.
        var g = Fight("GILA_400p", CardClass.HUNTER);
        Check(Use(g) && g.Player1.BoardZone.Any(m => m.Card.Id == "GILA_400t" && m[GameTag.RUSH] == 1), "Dog Whistle summons a Rush Bloodhound");

        // Scavenge: nothing to offer before a class spell is played; then Discover from the played ones.
        g = Fight("GILA_500p2");
        Check(!Usable(g), "Scavenge needs a played class spell");
        Play(g, g.Player1, "CS2_029", g.Player2.Hero);
        Check(Use(g) && g.Player1.Choice != null, "Scavenge offers a Discover");
        var offered = g.Player1.Choice.Choices.Select(id => g.IdEntityDic[id].Card.Id).ToList();
        Check(offered.SequenceEqual(new[] { "CS2_029" }), "Scavenge offers the played class spell: " + string.Join(",", offered));
        Check(g.Process(ChooseTask.Pick(g.Player1, g.Player1.Choice.Choices[0])) && g.Player1.HandZone.Any(p => p.Card.Id == "CS2_029"),
            "the chosen spell goes to the hand");

        // Steady Throw.
        g = Fight("TRLA_065p", CardClass.HUNTER);
        Check(Use(g) && g.Player2.Hero.Health == 28, "Steady Throw deals 2 to the enemy hero");
    }

    private static void Tombs()
    {
        // Spread Shot.
        var g = Fight("ULDA_Brann_HP1", CardClass.HUNTER);
        var enemy = Summon(g.Player2, "CS2_120");
        Check(Use(g, enemy) && enemy.Damage == 1 && g.Player2.Hero.Health == 29, "Spread Shot: 1 damage, then 1 to the enemy hero");

        // Well Equipped.
        g = Fight("ULDA_Brann_HP2", CardClass.WARRIOR);
        Check(Use(g) && g.Player1.Hero.Weapon != null && g.Player1.Hero.Weapon.Durability == 1, "Well Equipped equips a weapon with 1 Durability");

        // Elise's Might: either choice.
        g = Fight("ULDA_Elise_HP1", CardClass.DRUID);
        Check(Use(g, chooseOne: 1) && g.Player1.Hero.Armor == 2, "Elise's Might: 2 Armor");
        NextOwnTurn(g);
        Check(Use(g, chooseOne: 2) && g.Player1.Hero.AttackDamage == 2, "Elise's Might: +2 Attack");
        End(g);
        Check(g.Player1.Hero.AttackDamage == 0, "the Attack lasts this turn only");

        // Druidic Teaching: draws only if the target ends at full Health.
        g = Fight("ULDA_Elise_HP2", CardClass.DRUID);
        int hand = g.Player1.HandZone.Count;
        Check(Use(g, g.Player1.Hero) && g.Player1.HandZone.Count == hand + 1, "Druidic Teaching on a full-Health hero draws");
        g = Fight("ULDA_Elise_HP2", CardClass.DRUID);
        g.Player1.Hero[GameTag.DAMAGE] = 5;
        hand = g.Player1.HandZone.Count;
        Check(Use(g, g.Player1.Hero) && g.Player1.Hero.Damage == 3 && g.Player1.HandZone.Count == hand, "Druidic Teaching heals 2, no draw if still hurt");

        // Starseeker (passive): the second spell of a turn adds a Moonfire, after a snapshot too.
        g = Reload(Fight("ULDA_Elise_HP3", CardClass.DRUID));
        Check(!Usable(g), "Starseeker is passive");
        Play(g, g.Player1, "CS2_029", g.Player2.Hero);
        Check(!g.Player1.HandZone.Any(p => p.Card.Id == "CS2_008"), "one spell adds nothing");
        Play(g, g.Player1, "CS2_029", g.Player2.Hero);
        Check(g.Player1.HandZone.Count(p => p.Card.Id == "CS2_008") == 1, "the second spell adds a Moonfire");
        Play(g, g.Player1, "CS2_029", g.Player2.Hero);
        Check(g.Player1.HandZone.Count(p => p.Card.Id == "CS2_008") == 1, "the third adds nothing");

        // New "Recruits".
        g = Fight("ULDA_Finley_HP1", CardClass.PALADIN);
        Check(Use(g) && g.Player1.BoardZone.Any(m => m.Card.Id == "ULDA_Finley_HP1t"), "New \"Recruits\" summons an Amalgam");

        // Bubble Blower: three Shaman or Paladin Battlecry minions, and Overload (1).
        g = Fight("ULDA_Finley_HP2", CardClass.SHAMAN);
        Check(Use(g) && g.Player1.Choice != null && g.Player1.OverloadOwed == 1, "Bubble Blower offers a Discover and Overloads");
        var offer = g.Player1.Choice.Choices.Select(id => g.IdEntityDic[id].Card).ToList();
        Check(offer.Count == 3 && offer.Select(c => c.Id).Distinct().Count() == 3, "three different offers");
        Check(offer.All(c => c.Type == CardType.MINION && c[GameTag.BATTLECRY] == 1 && (c.Class == CardClass.SHAMAN || c.Class == CardClass.PALADIN
            || c[GameTag.MULTIPLE_CLASSES] != 0)), "each a Shaman or Paladin Battlecry minion: " + string.Join(",", offer.Select(c => c.Id)));
        hand = g.Player1.HandZone.Count;
        Check(g.Process(ChooseTask.Pick(g.Player1, g.Player1.Choice.Choices[0])) && g.Player1.HandZone.Count == hand + 1, "the chosen minion goes to the hand");

        // Power Up!
        g = Fight("ULDA_Finley_HP3", CardClass.PALADIN);
        var croc = Summon(g.Player1, "CS2_120");
        Check(Use(g, croc) && croc.HasDivineShield && croc.HasWindfury, "Power Up! gives Divine Shield and Windfury");

        // Amateur Mage: 1 damage, 2 with Combo.
        g = Fight("ULDA_Reno_HP1", CardClass.ROGUE);
        Check(Use(g, g.Player2.Hero) && g.Player2.Hero.Health == 29, "Amateur Mage deals 1");
        g = Fight("ULDA_Reno_HP1", CardClass.ROGUE);
        Play(g, g.Player1, "CS2_120");
        Check(Use(g, g.Player2.Hero) && g.Player2.Hero.Health == 28, "Amateur Mage's Combo deals 2");

        // "Relicologist": Spell Damage +2 for the next spell this turn only.
        g = Fight("ULDA_Reno_HP2");
        Check(Use(g) && g.Player1.CurrentSpellPower == 2, "Relicologist gives Spell Damage +2");
        Play(g, g.Player1, "CS2_029", g.Player2.Hero);
        Check(g.Player2.Hero.Health == 22 && g.Player1.CurrentSpellPower == 0, "the next spell has +2, then it is gone");
        Play(g, g.Player1, "CS2_029", g.Player2.Hero);
        Check(g.Player2.Hero.Health == 16, "the spell after has none");
        g = Fight("ULDA_Reno_HP2");
        Check(Use(g), "Relicologist used");
        End(g);
        Check(g.Player1.CurrentSpellPower == 0, "an unused Relicologist ends with the turn");

        // Arcane Craftiness: volleys of two 1-damage missiles at random enemies, again after any minion dies.
        for (int seed = 0; seed < 6; seed++)
        {
            g = Fight("ULDA_Reno_HP3");
            for (int i = 0; i < seed % 4; i++) Summon(g.Player2, "CS2_168");
            int minions = g.Player2.BoardZone.Count;
            Check(Use(g), "Arcane Craftiness used");
            int dead = minions - g.Player2.BoardZone.Count;
            int missiles = 30 - g.Player2.Hero.Health + dead;
            Check(missiles % 2 == 0 && missiles >= 2 && (dead == 0 ? missiles == 2 : missiles >= 4),
                $"Arcane Craftiness repeats only after a death ({minions} minions, {dead} dead, {missiles} missiles)");
            Check(g.Player1.BoardZone.Count == 0 && g.Player1.Hero.Health == 30, "missiles hit only enemies");
            if (seed == 0) Check(missiles == 2 && g.Player2.Hero.Health == 28, "with no minions: two missiles at the hero");
            End(g);
        }
    }
}
