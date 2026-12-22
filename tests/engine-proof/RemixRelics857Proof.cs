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
using static Core2026Proof;
using R = SabberStoneCore.CardSets.Client.Adventures.DungeonRun.RemixTreasures;

// The remix 8.57 relics (RemixRelics857.cs; remix/treasures/remix-treasures.md), run with the 8.4 relics (group remix-relics):
// each in its situation, a second time in the same turn, on the next turn, with dual-type and "All" minions, as the fight
// starts and after a snapshot, and not for the other side. Player 1 holds the relic.
internal static class RemixRelics857Proof
{
    private static void Check(bool value, string message) => Core2026Proof.Check(value, "remix relics 8.57: " + message);

    private static Game Fight(string[] loadout, string[] bossLoadout = null, int seed = 13)
    {
        var game = new Game(new GameConfig {
            StartPlayer = 1, Player1HeroClass = CardClass.SHAMAN, Player2HeroCard = Cards.FromId("LOOTA_BOSS_42h"), Player2HeroClass = CardClass.SHAMAN,
            Player1Deck = Enumerable.Repeat("CS2_182", 20).Select(Cards.FromId).ToList(),
            Player2Deck = Enumerable.Repeat("CS2_120", 20).Select(Cards.FromId).ToList(),
            Shuffle = false, SkipMulligan = true, History = true, RandomSeed = seed, SkipCoin = true,
            Player1Loadout = loadout, Player2Loadout = bossLoadout });
        game.StartGame();
        foreach (var p in new[] { game.Player1, game.Player2 }) Empty(p);
        return game;
    }

    private static void Empty(Controller p)
    {
        while (p.HandZone.Count > 0) p.SetasideZone.Add(p.HandZone.Remove(p.HandZone[0]));
    }

    private static Game Reload(Game game) => Game.LoadSnapshot(game.SaveSnapshot());

    private static IEnumerable<Game> Both(string relic)
    {
        yield return Fight(new[] { relic });
        yield return Reload(Fight(new[] { relic }));
    }

    // A card reaches the hand as a draw does: the auras update after it.
    private static IPlayable Draw(Controller p, string id)
    {
        var card = Add(p, id);
        p.Game.DeathProcessingAndAuraUpdate();
        return card;
    }

    // The last launch discount the history sent for this player.
    private static int LaunchShown(Game game, Controller p) => game.PowerHistory.Full.OfType<PowerHistoryTagChange>()
        .Last(t => t.EntityId == p.Id && t.Tag == StarshipRules.ShownDiscount).Value;

    // The last Cost the history sent for this card.
    private static int CostShown(Game game, IPlayable card) => game.PowerHistory.Full.OfType<PowerHistoryTagChange>()
        .Last(t => t.EntityId == card.Id && t.Tag == GameTag.COST).Value;

    private const string Amalgam = "GIL_681"; // Nightmare Amalgam, every minion type

    // A minion of this type and another one, with no Deathrattle of its own.
    private static string Dual(Race race) => Cards.All.Where(c => c.Type == CardType.MINION && c.Collectible && c.Implemented && c.Races.Count > 1
        && !c.Races.Contains(Race.ALL) && c.IsRace(race) && c[GameTag.DEATHRATTLE] == 0 && c[GameTag.REBORN] == 0)
        .OrderBy(c => c.Id, StringComparer.Ordinal).First().Id;

    internal static void Run()
    {
        var all = R.RelicIds857;
        Check(all.Count == 5 && all.Distinct().Count() == 5, "five relics");
        Check(!all.Intersect(R.RelicIds844).Any() && !all.Intersect(R.RelicIds).Any() && !all.Intersect(R.Ids).Any(), "new faces only");
        foreach (string id in all)
        {
            var card = Cards.FromId(id);
            Check(card != null && card.Type == CardType.SPELL && card.Implemented && card.Power != null && StartOfGameRules.HasEffect(card), id + ": a passive treasure the loadout accepts");
        }
        ElementalMomentum(); CircleOfTotems(); RestlessBones(); SalvageKit(); StarshipHangar(); RadiantAegis(); BossHolder(); RemovedRelics(); Together();
        Console.WriteLine("PASS remix relics 8.57: " + all.Count + " relics");
    }

    private static void ElementalMomentum()
    {
        const string water = "CS2_033"; // Water Elemental (4)
        foreach (var started in Both(R.ElementalMomentum))
        {
            var game = started; var p = game.Player1;
            var first = Draw(p, water);
            Check(first.Cost == 4, "Elemental Momentum: no discount with no Elemental last turn");
            Play(game, p, water);
            Check(first.Cost == 4, "Elemental Momentum: nor in the turn the first one is played");
            End(game); End(game);
            game = Reload(game); p = game.Player1;
            first = p.HandZone.Single(c => c.Card.Id == water);
            var second = Draw(p, water);
            var amalgam = Draw(p, Amalgam);
            var dual = Draw(p, Dual(Race.ELEMENTAL));
            var yeti = Draw(p, "CS2_182");
            Check(first.Cost == 2 && second.Cost == 2 && amalgam.Cost == 1 && dual.Cost == Math.Max(0, dual.Card.Cost - 2), "Elemental Momentum: (2) less on the next turn, dual types and All included: " + first.Cost + "/" + second.Cost + "/" + amalgam.Cost + "/" + dual.Card.Id + " " + dual.Cost + " of " + dual.Card.Cost);
            Check(CostShown(game, first) == 2, "Elemental Momentum: the client is told the new cost");
            Check(yeti.Cost == 4, "Elemental Momentum: only Elementals");
            int used = p.UsedMana = 0;
            Check(game.Process(PlayCardTask.Any(p, first)) && p.UsedMana == used + 2, "Elemental Momentum: the first one is paid (2)");
            Check(second.Cost == 4 && amalgam.Cost == 3, "Elemental Momentum: the second one of the turn is full price");
            End(game);
            Check(Draw(game.Player2, water).Cost == 4, "Elemental Momentum: not the boss's");
            End(game);
            Check(second.Cost == 2, "Elemental Momentum: again on the turn after");
            Empty(p);
            End(game); End(game);
            Check(Draw(p, water).Cost == 4, "Elemental Momentum: a turn with no Elemental breaks it");
        }
    }

    private static void CircleOfTotems()
    {
        foreach (var started in Both(R.CircleOfTotems))
        {
            var game = started; var p = game.Player1;
            var lone = Summon(p, "CS2_050");
            var yeti = Summon(p, "CS2_182");
            var theirs = new[] { Summon(game.Player2, "CS2_050"), Summon(game.Player2, "CS2_050") };
            End(game);
            Check(lone.AttackDamage == 1 && lone.Health == 1, "Circle of Totems: nothing with one Totem");
            End(game);
            Check(theirs.All(m => m.AttackDamage == 1), "Circle of Totems: nothing for the boss's Totems");
            var amalgam = Summon(p, Amalgam);
            End(game);
            Check(lone.AttackDamage == 2 && lone.Health == 2 && amalgam.AttackDamage == 4 && amalgam.Health == 5, "Circle of Totems: +1/+1 with two, an All minion is one");
            Check(yeti.AttackDamage == 4 && yeti.Health == 5, "Circle of Totems: only the Totems");
            End(game);
            Check(lone.AttackDamage == 2, "Circle of Totems: not at the end of the boss's turn");
            game = Reload(game);
            End(game);
            Check(game.Player1.BoardZone.First(m => m.Card.Id == "CS2_050").AttackDamage == 3, "Circle of Totems: again the next turn");
        }
    }

    private static List<Minion> Skeletons(Controller p) => p.BoardZone.Where(m => m.Card.Id == "ICC_026t").ToList();

    private static void RestlessBones()
    {
        const string undead = "ICC_904"; // Wicked Skeleton, Undead with no Deathrattle
        foreach (var started in Both(R.RestlessBones))
        {
            var game = started; var p = game.Player1; var boss = game.Player2;
            Check(Cards.FromId("ICC_026t").IsRace(Race.UNDEAD) && Cards.FromId(undead).IsRace(Race.UNDEAD), "Restless Bones: the Skeleton is Undead");
            Kill(game, Summon(p, "CS2_182"));
            Kill(game, Summon(boss, undead));
            Check(Skeletons(p).Count == 0 && Skeletons(boss).Count == 0, "Restless Bones: not for a minion of another type nor for the boss's Undead");
            Kill(game, Summon(p, undead));
            var bones = Skeletons(p);
            Check(bones.Count == 1 && bones[0].AttackDamage == 1 && bones[0].Health == 1 && bones[0].HasTaunt, "Restless Bones: a 1/1 Skeleton with Taunt: " + string.Join(" ", p.BoardZone.Select(m => m.Card.Id + " " + m.AttackDamage + "/" + m.Health + " " + m.HasTaunt)));
            Check(game.PowerHistory.Full.OfType<PowerHistoryFullEntity>().Any(e => e.Entity.Id == bones[0].Id && e.Entity.Tags.TryGetValue(GameTag.TAUNT, out int taunt) && taunt == 1),
                "Restless Bones: the client is told of the Skeleton and its Taunt");
            Kill(game, bones[0]);
            Kill(game, Summon(p, undead));
            Check(Skeletons(p).Count == 0, "Restless Bones: one a turn, its own Skeleton included");
            game = Reload(game); p = game.Player1;
            End(game);
            Kill(game, Summon(p, undead));
            Check(Skeletons(p).Count == 0, "Restless Bones: the boss's turn is still the same one");
            End(game);
            Kill(game, Summon(p, Amalgam));
            Check(Skeletons(p).Count == 1, "Restless Bones: again on the owner's next turn, with an All minion");
            End(game); End(game); End(game);
            Kill(game, Skeletons(p)[0]);
            Check(Skeletons(p).Count == 1, "Restless Bones: a first death in the boss's turn counts");
            Kill(game, Skeletons(p)[0]);
            Check(Skeletons(p).Count == 0, "Restless Bones: and only the first");
            End(game);
            var pair = new[] { Summon(p, Dual(Race.UNDEAD)), Summon(p, undead) };
            foreach (var m in pair) m.Destroy();
            game.DeathProcessingAndAuraUpdate();
            Check(Skeletons(p).Count == 1, "Restless Bones: two that die together (one of two types) make one Skeleton");
        }
    }

    private static void SalvageKit()
    {
        const string mech = "GVG_085"; // Annoy-o-Tron
        int Parts(Controller c) => c.HandZone.Count(h => h.Card.Id.StartsWith("PART_", StringComparison.Ordinal));
        foreach (var started in Both(R.SalvageKit))
        {
            var game = started; var p = game.Player1;
            Kill(game, Summon(p, "CS2_182"));
            Kill(game, Summon(game.Player2, mech));
            Check(Parts(p) == 0 && Parts(game.Player2) == 0, "Salvage Kit: not for another type nor for the boss's Mech");
            Kill(game, Summon(p, mech));
            Check(Parts(p) == 1, "Salvage Kit: a Spare Part");
            Kill(game, Summon(p, mech));
            Check(Parts(p) == 1, "Salvage Kit: one a turn");
            End(game);
            Kill(game, Summon(p, mech));
            Check(Parts(p) == 1, "Salvage Kit: the boss's turn is still the same one");
            End(game);
            game = Reload(game); p = game.Player1;
            Kill(game, Summon(p, Dual(Race.MECHANICAL)));
            Check(Parts(p) == 2, "Salvage Kit: again on the owner's next turn, with a dual type");
            End(game); End(game);
            while (!p.HandZone.IsFull) Add(p, "CS2_182");
            int parts = Parts(p);
            Kill(game, Summon(p, Amalgam));
            Check(Parts(p) == parts && p.HandZone.IsFull, "Salvage Kit: nothing with a full hand");
        }
        var seen = new HashSet<string>();
        for (int seed = 1; seed <= 60 && seen.Count < 7; seed++)
        {
            var game = Fight(new[] { R.SalvageKit }, seed: seed);
            Kill(game, Summon(game.Player1, mech));
            seen.Add(game.Player1.HandZone.Single().Card.Id);
        }
        Check(seen.Count == 7 && seen.All(id => Cards.FromId(id).Implemented), "Salvage Kit: any of the seven Spare Parts");
    }

    private static void StarshipHangar()
    {
        ActivateLocationTask Launch(Controller c) => c.Options().OfType<ActivateLocationTask>().FirstOrDefault(t => t.Source is Minion m && StarshipRules.IsShip(m));
        var piece = Cards.FromId("GDB_101");
        foreach (var started in Both(R.StarshipHangar))
        {
            var game = started; var p = game.Player1; var boss = game.Player2;
            Check(StarshipRules.Cost(p) == 5, "Starship Hangar: (5) with no ship");
            for (int i = 1; i <= 2; i++)
            {
                StarshipRules.Add(p, piece, 2, 2);
                StarshipRules.Add(boss, piece, 2, 2);
                Check(StarshipRules.Cost(p) == 5 - i && StarshipRules.Cost(boss) == 5, "Starship Hangar: (1) less for each piece, the owner's only: " + i);
                Check(LaunchShown(game, p) == i && boss[StarshipRules.ShownDiscount] == 0, "Starship Hangar: the client is told the discount: " + i);
            }
            game = Reload(game); p = game.Player1;
            StarshipRules.CheaperLaunch(p, 1);
            Check(StarshipRules.Cost(p) == 2, "Starship Hangar: with another discount");
            p.BaseMana = 10; p.UsedMana = 9;
            Check(Launch(p) == null, "Starship Hangar: no launch with 1 Mana");
            p.UsedMana = 8;
            Check(Launch(p) != null && game.Process(Launch(p)) && p.RemainingMana == 0, "Starship Hangar: the launch is paid (2)");
            Check(StarshipRules.Launched(p).Length == 1 && StarshipRules.Cost(p) == 5, "Starship Hangar: the next ship starts at (5) again");
            Check(LaunchShown(game, p) == 0, "Starship Hangar: and the client is told so");
            for (int i = 0; i < 7; i++) StarshipRules.Add(p, piece, 1, 1);
            Check(StarshipRules.Cost(p) == 0, "Starship Hangar: never below (0)");
            Check(Launch(p) != null && game.Process(Launch(p)) && p.RemainingMana == 0 && StarshipRules.Launched(p).Length == 2, "Starship Hangar: a launch for (0)");
        }
        var plain = Fight(null);
        StarshipRules.Add(plain.Player1, piece, 2, 2);
        Check(StarshipRules.Cost(plain.Player1) == 5, "Starship Hangar: (5) without the relic");
    }

    // The relics act for the side that holds them.
    private static void BossHolder()
    {
        var game = Fight(null, new[] { R.RestlessBones, R.CircleOfTotems });
        var boss = game.Player2;
        Kill(game, Summon(game.Player1, "ICC_904"));
        Kill(game, Summon(boss, "ICC_904"));
        Check(Skeletons(boss).Count == 1 && Skeletons(game.Player1).Count == 0, "a boss holder: Restless Bones acts for it");
        Kill(game, Summon(boss, "ICC_904"));
        Check(Skeletons(boss).Count == 1, "a boss holder: once in the player's turn");
        End(game);
        Kill(game, Summon(boss, "ICC_904"));
        Check(Skeletons(boss).Count == 2, "a boss holder: again in its own turn");
    }

    // The relics that left the pool still play: a saved run may hold them.
    private static void RemovedRelics()
    {
        foreach (string id in new[] { "PVPDR_SCH_Passive21", "PVPDR_BAR_Passive19" })
        {
            var game = Reload(Fight(new[] { id }));
            Check(Cards.FromId(id).Implemented && game.State == State.RUNNING, id + ": still loads in a fight");
        }
    }

    // remix 8.88: each minion its holder summons gets a Divine Shield, the opponent's none, and a lost shield does not come back.
    private static void RadiantAegis()
    {
        var card = Cards.FromId(R.RadiantAegis);
        Check(card != null && card.Type == CardType.SPELL && card.Implemented && StartOfGameRules.HasEffect(card), "Radiant Aegis: a passive treasure the loadout accepts");
        foreach (var game in Both(R.RadiantAegis))
        {
            var p = game.Player1;
            var first = Summon(p, "CS2_182");
            var theirs = Summon(game.Player2, "CS2_182");
            Check(first.HasDivineShield && !theirs.HasDivineShield, "Radiant Aegis: its holder's minions only");
            first.HasDivineShield = false;
            var second = Summon(p, "CS2_120");
            Check(second.HasDivineShield && !first.HasDivineShield, "Radiant Aegis: once for each minion");
            Check(Reload(game).Player1.BoardZone.Select(m => m.HasDivineShield).SequenceEqual(new[] { false, true }), "Radiant Aegis: after a snapshot");
        }
    }

    // All five at once, both sides, through many deaths and turns.
    private static void Together()
    {
        var game = Fight(R.RelicIds857.ToArray(), R.RelicIds857.ToArray());
        for (int turn = 0; turn < 12 && game.State == State.RUNNING; turn++)
        {
            var me = game.CurrentPlayer;
            foreach (string id in new[] { Amalgam, Amalgam, "CS2_050" })
                if (!me.BoardZone.IsFull) Summon(me, id);
            foreach (var m in me.BoardZone.Where(m => m.Card.Id == Amalgam).ToList()) Kill(game, m);
            Empty(me);
            game = Reload(game);
            End(game);
        }
        Check(Skeletons(game.Player1).Count > 0, "the five together: the fight goes on");
    }
}
