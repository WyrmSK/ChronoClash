using System;
using System.Collections.Generic;
using System.Linq;
using SabberStoneCore.Actions;
using SabberStoneCore.Config;
using SabberStoneCore.Enums;
using SabberStoneCore.Kettle;
using SabberStoneCore.Model;
using SabberStoneCore.Model.Entities;
using SabberStoneCore.Tasks.PlayerTasks;
using SabberStoneCore.Tasks.SimpleTasks;

// run-sim, boss Nozari, seed 1003: Reckless Apprentice fired Transmute Spirit at the enemy hero too. The hero's id then named a
// minion in no zone, and the next attack at the hero threw.
internal static class HeroTransformProof
{
    private static void Check(bool ok, string what) => Core2026Proof.Check(ok, "hero transform: " + what);

    private static Game Start(string power)
    {
        var deck = Enumerable.Repeat("CS2_182", 20).Select(Cards.FromId).ToList();
        var game = new Game(new GameConfig {
            StartPlayer = 1, Player1HeroClass = CardClass.MAGE, Player2HeroClass = CardClass.WARRIOR, FormatType = FormatType.FT_WILD,
            Player1Deck = deck, Player2Deck = deck.ToList(),
            Shuffle = false, SkipMulligan = true, SkipCoin = true, History = true, RandomSeed = 7,
        });
        game.StartGame();
        new ReplaceHeroPower(Cards.FromId(power)).Process(game, game.Player1, game.Player1.Hero, null);
        return game;
    }

    private static IPlayable Hold(Controller c, string id) { var card = Entity.FromCard(c, Cards.FromId(id)); Generic.AddHandPhase(c, card); return card; }

    // The hero is still the entity his id names, on the engine's side and in what the client is told.
    private static void Whole(Game g, string when)
    {
        foreach (var side in new[] { g.Player1, g.Player2 })
        {
            Check(ReferenceEquals(g.IdEntityDic[side.Hero.Id], side.Hero), when + ": the hero's id names " + g.IdEntityDic[side.Hero.Id]);
            Check(!g.PowerHistory.Full.OfType<PowerHistoryChangeEntity>().Any(e => e.Entity.Id == side.Hero.Id), when + ": the client is told the hero changed");
        }
    }

    [GroupProof("hero-transform")]
    private static void Run()
    {
        // Every minion-only Hero Power the engine plays, through the card of the report.
        var powers = Cards.All.Where(c => c.Type == CardType.HERO_POWER && c.Implemented && c.RequiresTarget && c.Power?.PowerTask != null
            && c.TargetingType is TargetingType.AllMinions or TargetingType.FriendlyMinions or TargetingType.EnemyMinions)
            .Select(c => c.Id).OrderBy(id => id == "ICC_481p" ? "" : id, StringComparer.Ordinal).ToArray();
        Check(powers.Contains("ICC_481p") && powers.Contains("DALA_Shaman_HP1"), "the powers that transform are among them (" + powers.Length + ")");
        foreach (string power in powers) Apprentice(power);
        UntargetedApprentice();
        Refused();
        Console.WriteLine("hero transform: PASS (" + powers.Length + " Hero Powers for minions leave the enemy hero alone; a hero, weapon or Hero Power never becomes a minion)");
    }

    private static void Apprentice(string power)
    {
        var g = Start(power);
        Controller me = g.Player1, foe = g.Player2;
        var victim = (Minion)Entity.FromCard(foe, Cards.FromId("CS2_182"));
        Generic.SummonBlock(g, victim, -1, null);
        me.BaseMana = 10; me.UsedMana = 0;
        int health = foe.Hero.Health;
        Check(g.Process(PlayCardTask.Any(me, Hold(me, "BAR_544"))), power + ": Reckless Apprentice is played");
        Whole(g, power);
        if (power == "ICC_481p")
        {
            Check(foe.BoardZone.Count == 1 && foe.BoardZone[0].Card.Cost == 5, "the enemy minion does change");
            Generic.PlayCard(me, Hold(me, "CS2_106"), null);
            Check(foe.Hero.Health == health && g.Process(HeroAttackTask.Any(me, g.IdEntityDic[foe.Hero.Id] as ICharacter)), "the hero is attacked");
            Check(foe.Hero.Health == health - 3, "the hero takes the hit (" + foe.Hero.Health + " of " + health + ")");
        }
    }

    private static void UntargetedApprentice()
    {
        // BAR_544's text is "Fire your Hero Power at all enemies": an untargeted power still runs once for each
        // enemy in play, with a boosted Hero Power adding to every one of those runs.
        var g = Start("CS2_034");
        Controller me = g.Player1, foe = g.Player2;
        ImbueRules.Imbue(me, me.Hero);
        me.Hero.HeroPowerDamage = 1;
        var first = (Minion)Entity.FromCard(foe, Cards.FromId("CS2_186"));
        var second = (Minion)Entity.FromCard(foe, Cards.FromId("CS2_186"));
        Generic.SummonBlock(g, first, -1, null);
        Generic.SummonBlock(g, second, -1, null);
        me.BaseMana = 10; me.UsedMana = 0;
        int before = foe.Hero.Damage + first.Damage + second.Damage;
        Check(g.Process(PlayCardTask.Any(me, Hold(me, "BAR_544"))), "Reckless Apprentice is played with an untargeted power");
        int damage = foe.Hero.Damage + first.Damage + second.Damage - before;
        int wisps = me.BoardZone.Count(m => m.Card.Id == "EDR_851t");
        Check(wisps == 3 && damage == 6,
            "Reckless Apprentice fires an untargeted boosted Hero Power once per enemy: " + wisps + " Wisps, " + damage + " damage (want 3, 6)");
    }

    // Whatever effect asks for it.
    private static void Refused()
    {
        var g = Start("CS2_034");
        Controller me = g.Player1;
        me.BaseMana = 10; me.UsedMana = 0;
        Check(Generic.PlayCard(me, Hold(me, "CS2_106"), null), "a weapon is equipped");
        foreach (IPlayable held in new IPlayable[] { me.Hero, me.Hero.Weapon, me.Hero.HeroPower })
        {
            Card before = held.Card;
            var result = Generic.ChangeEntityBlock(me, held, Cards.FromId("CS2_182"), true);
            Check(ReferenceEquals(result, held) && held.Card.IsSameCardAs(before) && ReferenceEquals(g.IdEntityDic[held.Id], held), before.Name + " becomes a minion");
        }
        Check(Generic.ChangeEntityBlock(me, me.Hero.Weapon, Cards.FromId("CS2_112"), true) == me.Hero.Weapon && me.Hero.Weapon.Card.Id == "CS2_112", "a weapon still becomes another weapon");
        Whole(g, "refused");
    }
}
