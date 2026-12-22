using System;
using System.Linq;
using SabberStoneCore.Actions;
using SabberStoneCore.CardSets.Client.Adventures.DungeonRun;
using SabberStoneCore.Config;
using SabberStoneCore.Enums;
using SabberStoneCore.Kettle;
using SabberStoneCore.Model;
using SabberStoneCore.Model.Entities;
using SabberStoneCore.Tasks.PlayerTasks;

// remix, the companions (RunCompanionRules, RemixCompanions): a slot of their own, what they do, and what must not touch them.
internal static class RunCompanionProof
{
    private static Game Start(string mine = null, string theirs = null)
    {
        var deck = Enumerable.Repeat("CS2_182", 30).Select(Cards.FromId).ToList();
        var game = new Game(new GameConfig {
            StartPlayer = 1, Player1HeroClass = CardClass.MAGE, Player2HeroClass = CardClass.WARRIOR, Player1Deck = deck, Player2Deck = deck.ToList(),
            Shuffle = false, SkipMulligan = true, SkipCoin = true, History = true, RandomSeed = 7,
            Player1Companion = mine, Player2Companion = theirs,
        });
        game.StartGame();
        return game;
    }

    private static void Check(bool ok, string what) => Core2026Proof.Check(ok, "companions: " + what);
    private static void End(Game g) => Check(g.Process(EndTurnTask.Any(g.CurrentPlayer)), "the turn ends");
    private static Minion Put(Controller c, string id) => (Minion)Entity.FromCard(c, Cards.FromId(id), zone: c.BoardZone);
    private static PlayerTask Option(Game g) => g.CurrentPlayer.Options().SingleOrDefault(t => t.Source != null && t.Source == RunCompanionRules.Of(g.CurrentPlayer));
    private static int Hit(Game g, int damage) => g.Player1.Hero.TakeDamage(g.Player2.Hero, damage);

    private static bool Same(Game a, Game b) => HsSim.Canonical.State(a) == HsSim.Canonical.State(b);
    private static HeroPower Mine(Game g) => RunCompanionRules.Of(g.Player1);
    private static int Deeds(Game g) => RunCompanionRules.Deeds(g.Player1);
    // The effect the client is sent for the last thing a companion did (CompanionFx), from its circle, and no other from its card.
    private static void Shows(Game g, string effect, params IEntity[] on)
    {
        int id = Mine(g).Id;
        var sent = g.PowerHistory.Full.OfType<PowerHistorySubSpellStart>().ToList();
        Check(sent.Count > 0 && sent.Last().Source == id && sent.Last().SpellPrefabGuid.Contains(effect) && sent.Last().Targets.OrderBy(t => t).SequenceEqual(on.Select(t => t.Id).OrderBy(t => t)),
            "it shows " + effect + " on " + string.Join(", ", on.Select(t => t.Id)) + ": " + (sent.Count == 0 ? "nothing" : sent.Last().Print()));
        Check(sent.Count == g.PowerHistory.Full.OfType<PowerHistorySubSpellEnd>().Count() && sent.All(s => s.Source == id), "every effect ends, and none is the borrowed card's");
        Check(g.PowerHistory.Full.OfType<PowerHistoryBlockStart>().Where(b => b.Source == id && b.BlockType == BlockType.TRIGGER).All(b => b.EffectIndex == -1), "a trigger of its own names no effect of the card");
    }
    private static void Turns(Game g, int n) { for (int i = 0; i < n * 2; i++) End(g); }
    private static IPlayable Hold(Controller c, string id) { var card = Entity.FromCard(c, Cards.FromId(id)); Generic.AddHandPhase(c, card); return card; }
    private static void Play(Game g, IPlayable card, ICharacter target = null) => Check(g.Process(PlayCardTask.Any(g.CurrentPlayer, card, target)), card.Card.Id + " is played");
    private static void Attack(Game g, ICharacter source, ICharacter target)
    {
        source.IsExhausted = false;
        Check(Generic.AttackBlock.Invoke(source.Controller, source, target, false, false), "the attack happens");
    }

    [GroupProof("run-companions")]
    private static void Run()
    {
        Game none = Start();
        Check(RunCompanionRules.Of(none.Player1) == null && none.Player1[(GameTag)34720] == 0 && none.Player2[(GameTag)34720] == 0, "none: no slot is written");
        Check(Enumerable.Range(34720, 4).All(t => BossRules.IsInternalTag((GameTag)t)), "its tags stay private");
        Check(Enumerable.Range(0, 10).All(k => Enumerable.Range(1, 3).All(f => (Cards.FromId(RemixCompanions.Id((CompanionKind)k, f))[GameTag.TRIGGER_VISUAL] == 1) != RemixCompanions.IsActive((CompanionKind)k))),
            "only the ones that act by themselves have the client's bolt");
        Keys();
        Dragon();
        Beast();
        BeastInAFight();
        Elemental();
        Mech();
        Murloc();
        Undead();
        Demon();
        Naga();
        Totem();
        Quilboar();
        Boss();
    }

    private static void Keys()
    {
        var ids = Enum.GetValues(typeof(CompanionKind)).Cast<CompanionKind>().SelectMany(k => Enumerable.Range(1, 3).Select(f => RemixCompanions.Id(k.ToString().ToLowerInvariant() + "-" + f))).ToList();
        Check(ids.Count == 30 && ids.Distinct().Count() == 30 && ids.All(id => Cards.FromId(id)?.Type == CardType.HERO_POWER && Cards.FromId(id).Implemented), "thirty forms, each with its card");
        Check(new[] { null, "", "dragon", "dragon-0", "dragon-4", "3-1", "penguin-1" }.All(k => RemixCompanions.Id(k) == null), "a wrong name is no companion");
        foreach (CompanionKind kind in Enum.GetValues(typeof(CompanionKind)))
            for (int f = 2; f <= 3; f++)
                Check(RemixCompanions.Amount(kind, f) > RemixCompanions.Amount(kind, f - 1) || RemixCompanions.Rest(kind, f) < RemixCompanions.Rest(kind, f - 1), kind + " " + f + " is better than the one before");
    }

    private static void Dragon()
    {
        for (int form = 1; form <= 3; form++)
        {
            Game g = Start("dragon-" + form);
            HeroPower dragon = Mine(g);
            Check(g.Player1.HeroPowers.Count() == 1 && g.Player1.SecondaryHeroPower == null && dragon[BasicHeroPowerRules.SecondaryIndex] == 2, "dragon: not a Hero Power of the side");
            Check(Option(g) == null, "dragon: not offered with no minion to hit");
            Minion foe = Put(g.Player2, "CS2_182");
            Game copy = g.Clone();
            Check(Option(copy) != null && Mine(copy) != dragon, "dragon: a copy has its own");
            int mana = g.Player1.RemainingMana;
            Check(g.Process(Option(g)) && foe.Damage == form && g.Player2.Hero.Damage == 0 && Deeds(g) == form, "dragon: " + form + " to the minion");
            Check(g.Player1.RemainingMana == mana && !g.Player1.Hero.HeroPower.IsExhausted && g.Player1.HeroPowerActivationsThisTurn == 0
                && g.Player1.NumTimesHeroPowerUsedThisGame == 0, "dragon: free, and no use of the Hero Power");
            Check(Option(g) == null && RunCompanionRules.Waits(dragon) == 2 && dragon.IsExhausted, "dragon: it rests 2 turns, face down");
            Shows(g, "Fireball", g.Player2.BoardZone.Single(m => m.Damage > 0));
            Check(Option(copy) != null && Deeds(copy) == 0, "dragon: the copy is untouched");
            Game saved = Game.LoadSnapshot(g.SaveSnapshot());
            Check(Same(saved, g) && Deeds(saved) == form, "a snapshot round-trips");
            foreach (Game x in new[] { g, saved })
            {
                Turns(x, 1);
                Check(Option(x) == null && RunCompanionRules.Waits(Mine(x)) == 1 && Mine(x).IsExhausted, "dragon: not the next turn");
                Turns(x, 1);
                Check(Option(x) != null && !Mine(x).IsExhausted, "dragon: ready on the second, face up");
            }
        }
    }

    private static void Beast()
    {
        for (int form = 1; form <= 3; form++)
        {
            Game g = Start("beast-" + form);
            Controller me = g.Player1;
            IPlayable given = Hold(me, "EX1_277");
            int hand = me.HandZone.Count, deck = me.DeckZone.Count;
            IPlayable next = me.DeckZone.TopCard;
            Check(g.Process(Option(g)) && me.Choice != null && me.Choice.Choices.Count == Math.Min(6, hand), "beast: it shows the hand");
            Shows(g, "Imbue", Mine(g));
            Check(RunCompanionRules.Waits(Mine(g)) == 4 - form, "beast: it rests " + (4 - form));
            int pick = me.Choice.Choices.Single(id => g.IdEntityDic[id].Card.Id == "EX1_277");
            Check(g.Process(ChooseTask.Pick(me, pick)) && me.Choice == null, "beast: one is chosen");
            Check(given.Zone == me.DeckZone && next.Zone == me.HandZone && me.HandZone.Count == hand && me.DeckZone.Count == deck && Deeds(g) == 1, "beast: that card for the deck's next");
            Turns(g, 3 - form);
            if (form < 3) Check(Option(g) == null, "beast: still resting");
            Turns(g, 1);
            Check(Option(g) != null, "beast: ready again");
        }
        Game full = Start("beast-1");
        while (!full.Player1.HandZone.IsFull) Hold(full.Player1, "CS2_182");
        Check(full.Process(Option(full)) && full.Player1.Choice.Choices.Count == 6, "beast: six cards of a full hand");
        Check(full.Process(ChooseTask.Pick(full.Player1, full.Player1.Choice.Choices[0])) && full.Player1.HandZone.Count == 10, "beast: a full hand keeps its ten");
        Game bare = Start("beast-3");
        foreach (var card in bare.Player1.DeckZone.ToArray()) bare.Player1.SetasideZone.Add(bare.Player1.DeckZone.Remove(card));
        Check(Option(bare) == null, "beast: nothing to swap for with no deck");
    }

    // remix 9.22, run:4632 (the user: "lo uso y no lo puedo usar más después"): a Warrior with Invigorating Brew and Stargazing used
    // Pilfertail on turn 3 and saw it neither glow nor show its card again. The engine was not the cause: it offers it again on
    // turn 9 and after, through the same spells, Hero Power uses and boss turns; the client's lock is NativeSpellWatchdog's.
    private static void BeastInAFight()
    {
        var game = new Game(new GameConfig {
            StartPlayer = 1, Player1HeroClass = CardClass.WARRIOR, Player2HeroClass = CardClass.SHAMAN, FormatType = FormatType.FT_WILD,
            Player1HeroPowerCard = Cards.FromId("DALA_Warrior_HP1"), Player1Loadout = new[] { "DALA_736" },
            Player1Deck = Enumerable.Repeat("CS2_182", 20).Select(Cards.FromId).ToList(), Player2Deck = Enumerable.Repeat("CS2_182", 20).Select(Cards.FromId).ToList(),
            Shuffle = false, SkipMulligan = true, SkipCoin = true, History = true, RandomSeed = 4632, Player1Companion = "beast-1",
        });
        game.StartGame();
        Controller me = game.Player1, boss = game.Player2;
        End(game); End(game);
        IPlayable rotface = Hold(me, "ICC_405");
        Check(game.Process(Option(game)) && game.Process(ChooseTask.Pick(me, me.Choice.Choices.Single(id => game.IdEntityDic[id].Card.Id == "ICC_405")))
            && rotface.Zone == me.DeckZone && me.Choice == null, "beast in a fight: Rotface for the deck's next on turn 3");
        // What each side can do with that card or power: its first option (any target the engine allows).
        bool Use(Controller c, IEntity source)
        {
            c.BaseMana = 10; c.UsedMana = 0; c.OverloadLocked = 0;
            PlayerTask task = c.Options().FirstOrDefault(t => (t.Source ?? (t is HeroPowerTask ? c.Hero.HeroPower : null)) == source);
            return task != null && game.Process(task);
        }
        string[] mine = { "TLC_622", "BT_117", "ULD_707" }, theirs = { "BOT_093", "GVG_038", "OG_206", "GIL_600", "EX1_251" };
        // Each side's turn as in that fight: minions to aim at, a hand of a few cards, the spells and the Hero Power.
        void Board(Controller c)
        {
            foreach (var card in c.HandZone.Skip(3).ToArray()) c.SetasideZone.Add(c.HandZone.Remove(card));
            while (c.BoardZone.Count < 3) Put(c, "CS2_182");
            while (c.Opponent.BoardZone.Count < 3) Put(c.Opponent, "CS2_182");
        }
        int cast = 0;
        while (game.Turn < 13)
        {
            End(game);
            Board(boss);
            foreach (string id in theirs) if (Use(boss, Hold(boss, id))) cast++;
            if (Use(boss, boss.Hero.HeroPower)) cast++;
            me.Hero.Damage = boss.Hero.Damage = 0;
            End(game);
            if (game.Turn == 9) Check(Option(game) != null, "beast in a fight: ready again on turn 9");
            Board(me);
            for (int twice = 0; twice < 2; twice++) if (Use(me, me.Hero.HeroPower)) cast++;
            foreach (string id in mine) if (Use(me, Hold(me, id))) cast++;
        }
        Check(cast > 20, "beast in a fight: the spells and powers were used (" + cast + ")");
        Check(game.Turn == 13 && game.State == State.RUNNING && Option(game) != null && RunCompanionRules.Waits(Mine(game)) == 0 && !Mine(game).IsExhausted,
            "beast in a fight: still offered on turn 13, face up");
    }

    private static void Elemental()
    {
        for (int form = 1; form <= 3; form++)
        {
            Game g = Start("elemental-" + form);
            var foes = new[] { Put(g.Player2, "CS2_182"), Put(g.Player2, "CS2_182"), Put(g.Player2, "CS2_182") };
            int cold = form == 3 ? 2 : 1;
            Check(g.Process(Option(g)) && foes.Count(m => m.IsFrozen) == cold && Deeds(g) == cold, "elemental: it freezes " + cold);
            Shows(g, "Frost_Missile", foes.Where(m => m.IsFrozen).ToArray());
            Check(RunCompanionRules.Waits(Mine(g)) == (form == 1 ? 3 : 2), "elemental: its rest");
            foreach (Minion foe in foes) foe.IsFrozen = true;
            Mine(g)[GameTag.TAG_SCRIPT_DATA_NUM_1] = 0;
            Check(Option(g) == null, "elemental: no use with every one frozen");
        }
    }

    private static void Mech()
    {
        for (int form = 1; form <= 3; form++)
        {
            Game g = Start("mech-" + form);
            Hero hero = g.Player1.Hero;
            Check(Option(g) == null, "mech: nothing to press");
            Hit(g, 5);
            Check(!g.PowerHistory.Full.OfType<PowerHistorySubSpellStart>().Any(), "mech: nothing in the middle of the blow");
            g.DeathProcessingAndAuraUpdate();
            Shows(g, "Mech_Gears", hero);
            Check(hero.Damage == 5 - form && RunCompanionRules.Waits(Mine(g)) == 2 && Deeds(g) == form, "mech: " + form + " of the damage stopped, then it rests");
            Hit(g, 5);
            Turns(g, 1);
            Hit(g, 5);
            Check(hero.Damage == 15 - form, "mech: nothing while it rests");
            End(g); End(g);
            hero.Armor = 5;
            Hit(g, 3);
            Check(hero.Armor == 2 + form && hero.Damage == 15 - form, "mech: again two turns later, before armor");
            g.Player2.Hero.TakeDamage(hero, 3);
            Check(g.Player2.Hero.Damage == 3, "mech: only its own hero");
        }
        Game small = Start("mech-3");
        Check(Hit(small, 2) == 0 && small.Player1.Hero.Damage == 0 && Deeds(small) == 2, "mech: a small hit is stopped whole");
        // remix 9.21 (the user): a blow stopped whole still shows, as a "0" on the hero.
        Check(small.PowerHistory.Full.OfType<PowerHistoryMetaData>().LastOrDefault(m => m.Type == MetaDataType.DAMAGE) is { Data: 0 } zero
            && zero.Info.SequenceEqual(new[] { small.Player1.Hero.Id }), "mech: a blow stopped whole shows a 0 on the hero");
    }

    private static void Murloc()
    {
        for (int form = 1; form <= 3; form++)
        {
            Game g = Start("murloc-" + form);
            Controller me = g.Player1;
            me.BaseMana = 10;
            var first = (Minion)Hold(me, "CS2_231");
            var second = (Minion)Hold(me, "CS2_231");
            Play(g, first);
            Play(g, second);
            Check(first.Health == 1 + form && second.Health == 1 && Deeds(g) == form, "murloc: the first minion gets +" + form + " Health, the second none");
            Check(Mine(g).IsExhausted, "murloc: face down until the next turn");
            Shows(g, "Nature", first);
            Turns(g, 1);
            Check(!Mine(g).IsExhausted, "murloc: face up again");
            var third = (Minion)Hold(me, "CS2_231");
            Play(g, third);
            Check(third.Health == 1 + form, "murloc: and the first of the next turn");
        }
    }

    private static void Undead()
    {
        for (int form = 1; form <= 3; form++)
        {
            Game g = Start("undead-" + form);
            Minion one = Put(g.Player1, "CS2_182"), two = Put(g.Player1, "CS2_182"), three = Put(g.Player1, "CS2_182");
            one.Destroy();
            g.DeathProcessingAndAuraUpdate();
            Check(two.AttackDamage + three.AttackDamage == 8 + form && two.Health + three.Health == 10 + form && Deeds(g) == 1, "undead: another gets +" + form + "/+" + form);
            Check(RunCompanionRules.Waits(Mine(g)) == 2, "undead: then it rests");
            Shows(g, "Necrotic", two.AttackDamage > 4 ? two : three);
            two.Destroy();
            g.DeathProcessingAndAuraUpdate();
            Check(Deeds(g) == 1, "undead: nothing while it rests");
        }
        Game alone = Start("undead-1");
        Put(alone.Player1, "CS2_182").Destroy();
        Put(alone.Player2, "CS2_182");
        alone.DeathProcessingAndAuraUpdate();
        Check(RunCompanionRules.Waits(Mine(alone)) == 0 && Deeds(alone) == 0 && alone.Player1[(GameTag)34723] == 0, "undead: not spent with no other minion");
        Minion mine = Put(alone.Player1, "CS2_182");
        alone.Player2.BoardZone[0].Destroy();
        alone.DeathProcessingAndAuraUpdate();
        Check(mine.AttackDamage == 4 && Deeds(alone) == 0, "undead: an enemy's death is not its own");
    }

    private static void Demon()
    {
        for (int form = 1; form <= 3; form++)
        {
            Game g = Start("demon-" + form);
            Minion foe = Put(g.Player2, "CS2_182"), other = Put(g.Player2, "CS2_200"), tame = Put(g.Player2, "CS2_231");
            tame.AttackDamage = 0;
            var aims = g.Player1.Options().Where(t => t.Source == Mine(g)).ToList();
            Check(aims.Count == 2 && aims.All(t => t.Target == foe || t.Target == other), "demon: every enemy minion with Attack");
            Check(g.Process(aims.Single(t => t.Target == foe)) && foe.AttackDamage == 4 - form && other.AttackDamage == 6 && Deeds(g) == form, "demon: -" + form + " Attack to the one chosen");
            Shows(g, "Fel_Fire_Missile", foe);
            Check(RunCompanionRules.Waits(Mine(g)) == 2 && Option(g) == null, "demon: it rests");
            Turns(g, 1);
            Check(foe.AttackDamage == 4 - form, "demon: for good");
        }
        Game weak = Start("demon-3");
        Minion small = Put(weak.Player2, "CS2_231");
        Check(weak.Process(Option(weak)) && small.AttackDamage == 0 && Deeds(weak) == 1, "demon: never below 0");
    }

    private static void Naga()
    {
        for (int form = 1; form <= 3; form++)
        {
            Game g = Start("naga-" + form);
            Controller me = g.Player1;
            me.BaseMana = 10;
            Minion mine = Put(me, "CS2_182");
            Play(g, Hold(me, "CS2_023"));
            Play(g, Hold(me, "CS2_023"));
            Check(mine.AttackDamage == 4 + form && mine.Health == 5 && Deeds(g) == form, "naga: +" + form + " Attack with the first spell only");
            Shows(g, "Arcane_BuffImpact", mine);
            Turns(g, 1);
            Play(g, Hold(me, "CS2_023"));
            Check(mine.AttackDamage == 4 + 2 * form, "naga: and with the first of the next turn");
        }
    }

    private static void Totem()
    {
        for (int form = 1; form <= 3; form++)
            foreach (int option in Enumerable.Range(0, form == 1 ? 2 : form))
            {
                Game g = Start("totem-" + form);
                Controller me = g.Player1;
                int deck = me.DeckZone.Count;
                var top = Enumerable.Range(1, 3).Select(i => me.DeckZone[deck - i]).ToArray();
                Check(g.Process(Option(g)) && me.Choice.Choices.Count == (form == 1 ? 2 : form), "totem: it shows the top " + form);
                Shows(g, "Imbue", Mine(g));
                Check(form > 1 || g.IdEntityDic[me.Choice.Choices[1]].Card.Id == RemixCompanions.Bottom, "totem: or to the bottom");
                Check(g.Process(ChooseTask.Pick(me, me.Choice.Choices[option])) && me.Choice == null && me.DeckZone.Count == deck && Deeds(g) == 1, "totem: one is chosen");
                Check(form == 1 && option == 1 ? me.DeckZone[0] == top[0] && me.DeckZone.TopCard == top[1] : me.DeckZone.TopCard == top[option], "totem: the next draw is the one chosen");
                Check(RunCompanionRules.Waits(Mine(g)) == 2, "totem: it rests");
            }
    }

    private static void Quilboar()
    {
        for (int form = 1; form <= 3; form++)
        {
            Game g = Start("quilboar-" + form);
            End(g);
            Minion foe = Put(g.Player2, "CS2_182"), next = Put(g.Player2, "CS2_182");
            Attack(g, foe, g.Player1.Hero);
            Check(foe.Damage == form && g.Player1.Hero.Damage == 4 && Deeds(g) == form, "quilboar: " + form + " back to the first attacker");
            Shows(g, "Physical_Missile", foe);
            Attack(g, next, g.Player1.Hero);
            Check(next.Damage == 0, "quilboar: not to the second");
            End(g); End(g);
            Minion wall = Put(g.Player1, "CS2_182");
            Attack(g, next, wall);
            Check(next.Damage == 4 && Deeds(g) == form, "quilboar: not for an attack on a minion");
            Minion frail = Put(g.Player2, "CS2_231");
            Attack(g, frail, g.Player1.Hero);
            Check(frail.Zone == g.Player2.GraveyardZone, "quilboar: a frail attacker dies, the next turn again");
        }
    }

    private static void Boss()
    {
        Game g = Start(theirs: "dragon-2");
        Minion mine = Put(g.Player1, "CS2_200");
        End(g);
        Check(mine.Damage == 2, "boss: it is used by itself at its turn's start");
        Check(Option(g) == null, "boss: never an option of the boss's");
        End(g); End(g);
        Check(mine.Damage == 2, "boss: not its next turn");
        End(g); End(g);
        Check(mine.Damage == 4, "boss: again two turns later");
        Game waits = Start(theirs: "dragon-2");
        End(waits);
        Check(RunCompanionRules.Waits(RunCompanionRules.Of(waits.Player2)) == 0, "boss: it is kept while there is no minion");

        Game demon = Start(theirs: "demon-2");
        Minion strong = Put(demon.Player1, "CS2_200"), weak = Put(demon.Player1, "CS2_182");
        End(demon);
        Check(strong.AttackDamage == 4 && weak.AttackDamage == 4, "boss: its Demon weakens the strongest");

        // Its second turn (2 mana): the next one plays 3.
        Game totem = Start(theirs: "totem-3");
        Controller boss = totem.Player2;
        var deck = new[] { "CS2_200", "CS2_231", "CS2_182" }.Select(id => Entity.FromCard(boss, Cards.FromId(id), zone: boss.SetasideZone)).ToArray();
        foreach (var card in deck) boss.DeckZone.PutOnTop(card);
        boss.DeckZone.PutOnTop(boss.DeckZone[0]);
        End(totem);
        Check(boss.Choice == null && boss.DeckZone.TopCard.Card.Id == "CS2_231" && RunCompanionRules.Deeds(boss) == 1, "boss: its Totem leaves the card it can play on top");
        Game bottom = Start(theirs: "totem-1");
        IPlayable dear = bottom.Player2.DeckZone[bottom.Player2.DeckZone.Count - 2];
        End(bottom);
        Check(bottom.Player2.DeckZone[0] == dear, "boss: its small Totem sends a card too dear to the bottom");

        Game beast = Start(theirs: "beast-1");
        IPlayable heavy = Hold(beast.Player2, "CS2_200");
        End(beast);
        Check(beast.Player2.Choice == null && heavy.Zone == beast.Player2.DeckZone && RunCompanionRules.Deeds(beast.Player2) == 1, "boss: its Beast swaps the dearest card");
        Game content = Start(theirs: "beast-1");
        foreach (var card in content.Player2.HandZone.ToArray()) content.Player2.SetasideZone.Add(content.Player2.HandZone.Remove(card));
        Hold(content.Player2, "CS2_231");
        content.Player2.DeckZone.PutOnTop(Entity.FromCard(content.Player2, Cards.FromId("CS2_231"), zone: content.Player2.SetasideZone));
        End(content);
        Check(RunCompanionRules.Waits(RunCompanionRules.Of(content.Player2)) == 0, "boss: its Beast waits while the hand is fine");
    }
}
