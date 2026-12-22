using System;
using System.Collections.Generic;
using System.Linq;
using SabberStoneCore.Actions;
using SabberStoneCore.CardSets.Client.Adventures.DungeonRun;
using SabberStoneCore.Config;
using SabberStoneCore.Enums;
using SabberStoneCore.Kettle;
using SabberStoneCore.Model;
using SabberStoneCore.Model.Entities;
using SabberStoneCore.Tasks.PlayerTasks;
using static SabberStoneCore.CardSets.Client.Adventures.DungeonRun.ReinforcementKind;

// remix, the reinforcements (RunReinforcementRules, RemixReinforcements): a slot of their own, called once for mana, and what each does.
internal static class RunReinforcementProof
{
    private static Game Start(ReinforcementKind? mine = null, ReinforcementKind? theirs = null, int health = 0)
    {
        var deck = Enumerable.Repeat("CS2_182", 30).Select(Cards.FromId).ToList();
        var game = new Game(new GameConfig {
            StartPlayer = 1, Player1HeroClass = CardClass.MAGE, Player2HeroClass = CardClass.WARRIOR, Player1Deck = deck, Player2Deck = deck.ToList(),
            Shuffle = false, SkipMulligan = true, SkipCoin = true, History = true, RandomSeed = 7,
            Player1Reinforcement = mine?.ToString().ToLowerInvariant(), Player2Reinforcement = theirs?.ToString().ToLowerInvariant(),
        });
        game.StartGame();
        game.Player1.BaseMana = game.Player2.BaseMana = 10;
        if (health > 0) game.Player2.Hero.Damage = game.Player2.Hero.BaseHealth - health;
        return game;
    }

    private static void Check(bool ok, string what) => Core2026Proof.Check(ok, "reinforcements: " + what);
    private static void End(Game g) => Check(g.Process(EndTurnTask.Any(g.CurrentPlayer)), "the turn ends");
    private static Minion Put(Controller c, string id) => (Minion)Entity.FromCard(c, Cards.FromId(id), zone: c.BoardZone);
    private static List<PlayerTask> Options(Game g) => g.CurrentPlayer.Options().Where(t => t.Source != null && t.Source == RunReinforcementRules.Of(g.CurrentPlayer)).ToList();
    private static Minion Body(Controller c, ReinforcementKind kind) => c.BoardZone.SingleOrDefault(m => m.Card.Id == RemixReinforcements.Body(kind));
    private static IPlayable Hold(Controller c, string id) { var card = Entity.FromCard(c, Cards.FromId(id)); Generic.AddHandPhase(c, card); return card; }
    private static void Settle(Game g) => g.DeathProcessingAndAuraUpdate();
    private static void Empty(Controller c) { foreach (var card in c.HandZone.ToArray()) c.SetasideZone.Add(c.HandZone.Remove(card)); }

    // A fight of the player's where it is called at once, with these on each side's board first.
    private static Game Called(ReinforcementKind kind, string[] mine = null, string[] foes = null, Action<Game> before = null)
    {
        Game g = Start(kind);
        foreach (string id in mine ?? new string[0]) Put(g.Player1, id);
        foreach (string id in foes ?? new string[0]) Put(g.Player2, id);
        before?.Invoke(g);
        Check(g.Process(Options(g).First()), kind + " is called");
        Effects(g, kind);
        return g;
    }

    // The boss's: with a third of its Health it calls at its turn's start whenever it would do something.
    private static Game Comes(ReinforcementKind kind, string[] foes = null, Action<Game> before = null, string[] own = null)
    {
        Game g = Start(theirs: kind, health: 10);
        foreach (string id in foes ?? new string[0]) Put(g.Player1, id);
        foreach (string id in own ?? new string[0]) Put(g.Player2, id);
        before?.Invoke(g);
        End(g);
        Check(RunReinforcementRules.CalledIn(g.Player2) == g.Turn, kind + " comes");
        Effects(g, kind);
        return g;
    }

    private static void Effects(Game g, ReinforcementKind kind) =>
        Check(g.PowerHistory.Full.OfType<PowerHistorySubSpellStart>().Count() == g.PowerHistory.Full.OfType<PowerHistorySubSpellEnd>().Count(), kind + ": every effect ends");

    [GroupProof("run-reinforcements")]
    private static void Run()
    {
        Cards_();
        Slot();
        Heroes();
        Villains();
        Boss();
    }

    private static void Cards_()
    {
        var kinds = Enum.GetValues(typeof(ReinforcementKind)).Cast<ReinforcementKind>().ToList();
        var ids = kinds.SelectMany(k => new[] { RemixReinforcements.Call(k), RemixReinforcements.Body(k) }).Concat(new[] { RemixReinforcements.Karl, RemixReinforcements.Risen }).ToList();
        Check(kinds.Count == RemixReinforcements.Kinds && ids.Distinct().Count() == 44 && ids.All(id => Cards.FromId(id)?.Implemented == true && RemixReinforcements.IsOne(id)), "twenty-one, each with its cards");
        Check(kinds.All(k => Cards.FromId(RemixReinforcements.Call(k)) is var c && c[GameTag.HIDE_STATS] == 0 && c[GameTag.HIDE_COST] == 0), "every circle shows its Cost");
        Check(kinds.All(k => Cards.FromId(RemixReinforcements.Call(k)).Type == CardType.HERO_POWER && Cards.FromId(RemixReinforcements.Body(k)).Type == CardType.MINION), "a circle and a minion");
        Check(kinds.All(k => RemixReinforcements.Named(k.ToString().ToLowerInvariant()) == k) && new[] { null, "", "3", "reno" }.All(k => RemixReinforcements.Named(k) == null), "their names");
        Check(Enumerable.Range(34724, 2).All(t => BossRules.IsInternalTag((GameTag)t)), "its tags stay private");
        // A borrowed card's own keywords are gone, whatever the client printed on it.
        var keeps = new Dictionary<ReinforcementKind, string> { [Illidan] = "C", [Valeera] = "S", [Garrosh] = "T", [Uther] = "TD", [Lanathel] = "L" };
        foreach (ReinforcementKind k in kinds)
        {
            Card b = Cards.FromId(RemixReinforcements.Body(k));
            string has = (b.Charge ? "C" : "") + (b.Stealth ? "S" : "") + (b.Taunt ? "T" : "") + (b.DivineShield ? "D" : "") + (b.LifeSteal ? "L" : "")
                + (b.Rush ? "R" : "") + (b.Windfury ? "W" : "") + (b.Poisonous ? "P" : "") + (b.Overkill ? "O" : "") + (b.Combo ? "B" : "") + (b.CantBeTargetedBySpells ? "E" : "") + (b.CantAttack ? "A" : "") + (b.Modular ? "M" : "") + (b.Untouchable ? "U" : "");
            Check(has == (keeps.TryGetValue(k, out string own) ? own : "") && b.Deathrattle == (b.Power.DeathrattleTask != null), k + ": only its own keywords, " + has);
        }
        // The list the user approved: Cost, Attack, Health.
        var bodies = new Dictionary<ReinforcementKind, (int, int, int)> {
            [Illidan] = (6, 5, 3), [Valeera] = (4, 4, 3), [Jaina] = (6, 4, 4), [Malfurion] = (7, 3, 5), [Anduin] = (6, 4, 5), [Thrall] = (6, 3, 4), [Guldan] = (6, 5, 5),
            [Garrosh] = (7, 5, 7), [Rexxar] = (7, 4, 4), [Uther] = (7, 4, 5), [Arthas] = (8, 5, 5), [Sharky] = (5, 5, 4), [Sthara] = (5, 4, 4), [Lanathel] = (6, 4, 5),
            [Hagatha] = (6, 3, 4), [Rafaam] = (6, 4, 4), [Gnomenapper] = (6, 4, 4), [Bazhial] = (6, 4, 4), [Zaraam] = (6, 3, 5), [Cyanigosa] = (7, 5, 5), [Twins] = (8, 3, 4) };
        foreach (ReinforcementKind k in kinds)
        {
            Card body = Cards.FromId(RemixReinforcements.Body(k));
            Check((Cards.FromId(RemixReinforcements.Call(k)).Cost, body.ATK, body.Health) == bodies[k] && body.Cost == bodies[k].Item1, k + ": its Cost and body");
        }
    }

    private static void Slot()
    {
        Game none = Start();
        Check(RunReinforcementRules.Of(none.Player1) == null && none.Player1[(GameTag)34724] == 0, "none: no slot is written");
        Game g = Start(Thrall);
        Controller me = g.Player1;
        HeroPower call = RunReinforcementRules.Of(me);
        Check(me.HeroPowers.Count() == 1 && me.SecondaryHeroPower == null && call[BasicHeroPowerRules.SecondaryIndex] == 3, "not a Hero Power of the side");
        me.UsedMana = 5;
        Check(Options(g).Count == 0, "not offered without the mana");
        me.UsedMana = 0;
        while (!me.BoardZone.IsFull) Put(me, "CS2_231");
        Check(Options(g).Count == 0, "not offered with a full board");
        me.BoardZone.Last().Destroy(); Settle(g);
        Game copy = g.Clone();
        Check(Options(copy).Count == 1 && RunReinforcementRules.Of(copy.Player1) != call, "a copy has its own");
        Check(g.Process(Options(g).Single()) && Body(me, Thrall) != null && me.BoardZone.IsFull, "it comes with one place left, alone");
        Check(me.RemainingMana == 4 && call.IsExhausted && !me.Hero.HeroPower.IsExhausted && me.NumTimesHeroPowerUsedThisGame == 0, "its Cost is paid, and it is no use of the Hero Power");
        Check(Body(copy.Player1, Thrall) == null && copy.Player1.RemainingMana == 10, "the copy is untouched");
        Game saved = Game.LoadSnapshot(g.SaveSnapshot());
        Check(HsSim.Canonical.State(saved) == HsSim.Canonical.State(g), "a snapshot round-trips");
        foreach (Game x in new[] { g, saved })
        {
            foreach (Minion m in x.Player1.BoardZone.ToArray()) m.Destroy();
            Settle(x);
            for (int i = 0; i < 4; i++) End(x);
            Check(Options(x).Count == 0 && RunReinforcementRules.Of(x.Player1).IsExhausted, "once a fight, face down for good");
        }
    }

    private static void Heroes()
    {
        Game g = Called(Illidan);
        Check(g.Player1.Hero.AttackDamage == 4 && Body(g.Player1, Illidan).CanAttack && Body(g.Player1, Illidan).HasCharge, "Illidan: Charge, and 4 Attack for his hero");
        End(g);
        Check(g.Player1.Hero.AttackDamage == 0, "Illidan: this turn only");

        g = Called(Valeera, before: x => { Empty(x.Player2); Empty(x.Player1); Hold(x.Player2, "CS2_231"); Hold(x.Player2, "CS2_200"); });
        Check(g.Player1.HandZone.Select(p => p.Card.Id).OrderBy(i => i).SequenceEqual(new[] { "CS2_200", "CS2_231" }) && g.Player2.HandZone.Count == 2 && Body(g.Player1, Valeera).HasStealth, "Valeera: copies of two cards of theirs");
        g = Called(Valeera, before: x => { Empty(x.Player2); Empty(x.Player1); });
        Check(g.Player1.HandZone.Count == 0, "Valeera: nothing from an empty hand");

        g = Called(Jaina, new[] { "CS2_182" }, new[] { "CS2_182", "CS2_200" });
        Check(g.Player2.BoardZone.All(m => m.IsFrozen) && !g.Player1.BoardZone.Any(m => m.IsFrozen), "Jaina: every enemy minion, none of yours");

        g = Called(Malfurion, new[] { "CS2_182", "CS2_231" }, new[] { "CS2_182" });
        Check(g.Player1.BoardZone[0].AttackDamage == 6 && g.Player1.BoardZone[0].Health == 7 && g.Player1.BoardZone[1].Health == 3 && Body(g.Player1, Malfurion).AttackDamage == 3 && g.Player2.BoardZone[0].AttackDamage == 4, "Malfurion: +2/+2 to the others");

        g = Called(Anduin, new[] { "CS2_200" }, new[] { "CS2_200" }, x => { x.Player1.Hero.Damage = 10; foreach (var m in new[] { x.Player1.BoardZone[0], x.Player2.BoardZone[0] }) m.Damage = 5; });
        Check(g.Player1.Hero.Damage == 2 && g.Player1.BoardZone[0].Damage == 0 && g.Player2.BoardZone[0].Damage == 5, "Anduin: 8 to his hero and minions");

        g = Called(Thrall, new[] { "CS2_182" }, Enumerable.Repeat("CS2_182", 7).ToArray());
        Check(g.Player2.BoardZone.All(m => m.Damage == 2 || m.Damage == 3) && g.Player2.BoardZone.Select(m => m.Damage).Distinct().Count() == 2
            && g.Player1.BoardZone.Count == 2 && g.Player1.BoardZone[0].Damage == 0 && g.Player2.Hero.Damage == 0, "Thrall: 2 or 3 to each enemy minion, nothing else");
        g = Called(Thrall);
        Check(g.Player1.BoardZone.Count == 1, "Thrall: he comes with no enemy minion too");

        int held = 0;
        g = Called(Guldan, before: x => held = x.Player1.HandZone.Count);
        Check(g.Player1.HandZone.Count == held + 3 && g.Player1.Hero.Damage == 3, "Gul'dan: 3 cards for 3 Health");

        g = Called(Garrosh);
        Check(g.Player1.Hero.Armor == 6 && Body(g.Player1, Garrosh).HasTaunt, "Garrosh: 6 Armor, and Taunt");

        g = Called(Rexxar);
        var animals = g.Player1.BoardZone.Where(m => m.Card.Id.StartsWith("NEW1_03")).Select(m => m.Card.Id).ToList();
        Check(animals.Count == 2 && animals.Distinct().Count() == 2, "Rexxar: two different animal companions");
        foreach (ReinforcementKind kind in new[] { Rexxar })
        {
            g = Called(kind, new[] { "CS2_182", "CS2_182" });
            Controller side = g.Player1;
            int at = Body(side, kind).ZonePosition;
            Check(side.BoardZone.Count == 5 && at == 3 && side.BoardZone[0].Card.Id == "CS2_182" && side.BoardZone[1].Card.Id == "CS2_182"
                && side.BoardZone[2].Card.Id != "CS2_182" && side.BoardZone[4].Card.Id != "CS2_182", kind + ": one at each side of him");
            g = Called(kind, Enumerable.Repeat("CS2_182", 5).ToArray());
            Check(g.Player1.BoardZone.IsFull && Body(g.Player1, kind).ZonePosition == 6, kind + ": with room for one, it stands at his left");
        }

        g = Called(Uther, new[] { "CS2_182" });
        Check(!g.Player1.BoardZone[0].HasDivineShield && Body(g.Player1, Uther).HasDivineShield && Body(g.Player1, Uther).HasTaunt, "Uther: Taunt and his own shield");
        Body(g.Player1, Uther).Destroy(); Settle(g);
        Check(g.Player1.BoardZone.Count == 1 && g.Player1.BoardZone[0].HasDivineShield, "Uther: his Deathrattle shields the others");

        g = Start(Arthas);
        Check(Options(g).Count == 1 && Options(g)[0].Target == null, "Arthas: with no enemy minion he is called all the same");
        Minion one = Put(g.Player2, "CS2_182"), two = Put(g.Player2, "CS2_200");
        Check(Options(g).Count == 2, "Arthas: every enemy minion can be chosen");
        Check(g.Process(Options(g).Single(t => t.Target == two)) && two.Zone == g.Player2.GraveyardZone && one.Zone == g.Player2.BoardZone, "Arthas: the one chosen dies");
        Check(g.Player1.BoardZone.Count == 2 && g.Player1.BoardZone.Any(m => m.Card.Id == "ICC_900t" && m.AttackDamage == 2 && m.Health == 2), "Arthas: and a 2/2 Ghoul");

        // Played from the hand (bounced), the minion does the same for its Cost.
        g = Start();
        Put(g.Player2, "CS2_182");
        IPlayable jaina = Hold(g.Player1, RemixReinforcements.Body(Jaina));
        Check(g.Process(PlayCardTask.Any(g.Player1, jaina)) && g.Player2.BoardZone[0].IsFrozen && g.Player1.RemainingMana == 10 - jaina.Cost && jaina.Cost == 6, "from the hand it is a Battlecry");
    }

    private static void Villains()
    {
        Game g = Comes(Sharky, new[] { "CS2_182", "CS2_200", "CS2_182" }, x => { x.Player1.BoardZone[0].Damage = 1; x.Player1.BoardZone[1].Damage = 1; });
        Check(g.Player1.BoardZone.Count == 2 && g.Player1.BoardZone.All(m => m.Card.Id == "CS2_182"), "Sharky: the strongest of the damaged ones dies");

        g = Comes(Sthara);
        int hurt = g.Player1.Hero.Damage;
        Generic.Draw(g.Player1); g.ProcessTasks(); Settle(g);
        Check(g.Player1.Hero.Damage == hurt + 1, "S'thara: 1 for a card drawn");
        Generic.Draw(g.Player2); g.ProcessTasks();
        Check(g.Player2.Hero.Damage == 20 && g.Player1.Hero.Damage == hurt + 1, "S'thara: not for the boss's");

        g = Comes(Lanathel);
        Check(g.Player1.Hero.Damage == 3 && g.Player2.Hero.Health == 13 && Body(g.Player2, Lanathel).HasLifeSteal, "Lana'thel: 3 to your hero, and Lifesteal gives it back");

        g = Comes(Hagatha, new[] { "CS2_182", "CS2_200" });
        Check(g.Player1.BoardZone[0].Card.Id == "CS2_182" && g.Player1.BoardZone[1].Card.Id == "hexfrog" && g.Player1.BoardZone[1].HasTaunt, "Hagatha: the strongest is a frog");

        g = Comes(Rafaam);
        Check(g.Player2.BoardZone.Count(m => m.Card.Id == "GIL_191t" && m.AttackDamage == 2 && m.Health == 1 && m.IsRush) == 3 && g.Player2.BoardZone.Count == 4,
            "Rafaam: three 2/1 Imps with Rush");

        g = Comes(Gnomenapper, new[] { "CS2_200" });
        Check(g.Player1.BoardZone.Count == 0 && g.Player1.GraveyardZone.Count == 0, "Gnomenapper: yours is in the bag, not dead");
        Game kept = Game.LoadSnapshot(g.SaveSnapshot());
        foreach (Game x in new[] { g, kept, g.Clone() })
        {
            Body(x.Player2, Gnomenapper).Destroy(); Settle(x);
            Check(x.Player1.BoardZone.Count == 1 && x.Player1.BoardZone[0].Card.Id == "CS2_200" && x.Player1.BoardZone[0].Controller == x.Player1, "Gnomenapper: it is back when he dies");
        }

        g = Comes(Bazhial);
        Body(g.Player2, Bazhial).Destroy(); Settle(g);
        Minion risen = g.Player2.BoardZone.Single();
        Check(risen.Card.Id == RemixReinforcements.Risen && risen.AttackDamage == 4 && risen.Health == 4, "Baz'hial: back with all her Health");
        risen.Destroy(); Settle(g);
        Check(g.Player2.BoardZone.Count == 0, "Baz'hial: only the first time");

        g = Comes(Zaraam, new[] { "CS2_182" }, own: new[] { "CS2_231" });
        g.Player1.BoardZone[0].Destroy(); Settle(g);
        Check(Body(g.Player2, Zaraam).AttackDamage == 3, "Zaraam: not for yours");
        g.Player2.BoardZone.Single(m => m.Card.Id == "CS2_231").Destroy(); Settle(g);
        Check(Body(g.Player2, Zaraam).AttackDamage == 4 && Body(g.Player2, Zaraam).Health == 6, "Zaraam: +1/+1 for one of the boss's");

        g = Comes(Cyanigosa, new[] { "CS2_182", "CS2_231" }, own: new[] { "CS2_182" });
        Check(g.Player1.BoardZone.Count == 1 && g.Player1.BoardZone[0].Damage == 2 && g.Player2.BoardZone[0].Damage == 0 && g.Player1.Hero.Damage == 0, "Cyanigosa: 2 to every minion of yours");

        g = Comes(Twins, own: new[] { "CS2_182", "CS2_179" });
        Minion george = Body(g.Player2, Twins), karl = g.Player2.BoardZone.Single(m => m.Card.Id == RemixReinforcements.Karl), yeti = g.Player2.BoardZone[0], guard = g.Player2.BoardZone[1];
        Check(!george.HasDivineShield && karl.HasDivineShield && yeti.HasDivineShield && guard.HasDivineShield, "the twins: George shields the others, Karl too, not himself");
        Check(george.HasTaunt && karl.HasTaunt && yeti.HasTaunt, "the twins: with Karl all have Taunt");
        Game other = g.Clone();
        karl.HasDivineShield = false;
        karl.Destroy(); Settle(g);
        Check(!george.HasTaunt && !yeti.HasTaunt && guard.HasTaunt && yeti.HasDivineShield, "the twins: without Karl only its own Taunt is left");
        Body(other.Player2, Twins).Destroy(); Settle(other);
        Check(other.Player2.BoardZone.Count == 3 && !other.Player2.BoardZone.Any(m => m.HasDivineShield) && other.Player2.BoardZone.All(m => m.HasTaunt), "the twins: without George no shield is left");
        g = Comes(Twins, own: Enumerable.Repeat("CS2_231", 6).ToArray());
        Check(g.Player2.BoardZone.IsFull && Body(g.Player2, Twins) == null, "the twins: with one place only Karl comes");
    }

    private static void Boss()
    {
        Game g = Start(theirs: Lanathel);
        End(g);
        Check(RunReinforcementRules.CalledIn(g.Player2) == 0 && Options(g).Count == 0, "boss: not while nothing calls for it, and never an option of its own");
        End(g);
        Put(g.Player1, "CS2_200"); Put(g.Player1, "CS2_200"); Put(g.Player1, "CS2_182");
        End(g);
        Check(Body(g.Player2, Lanathel) != null && g.Player2.RemainingMana == 4, "boss: with all its Health, when your board threatens it, for its mana");
        Minion body = Body(g.Player2, Lanathel);
        body.Destroy(); Settle(g);
        End(g); End(g);
        Check(g.Player2.BoardZone.Count == 0, "boss: once a fight");

        g = Start(theirs: Lanathel, health: 10);
        g.Player2.BaseMana = 4;
        End(g);
        Check(RunReinforcementRules.CalledIn(g.Player2) == 0, "boss: not before it can pay");

        g = Start(theirs: Hagatha);
        Put(g.Player1, "CS2_182");
        End(g);
        Check(RunReinforcementRules.CalledIn(g.Player2) == 0, "boss: Hagatha does not spend herself on a Yeti");
        End(g);
        Put(g.Player1, "CS2_200");
        End(g);
        Check(Body(g.Player2, Hagatha) != null && g.Player1.BoardZone.Any(m => m.Card.Id == "CS2_182"), "boss: she waits for a minion worth it");

        g = Start(theirs: Hagatha, health: 10);
        End(g);
        Check(RunReinforcementRules.CalledIn(g.Player2) == 0, "boss: Hagatha waits for a minion of yours");
        End(g);
        g.Player2.Hero.Damage = 23;
        End(g);
        Check(Body(g.Player2, Hagatha) != null, "boss: about to die she waits no longer");
    }
}
