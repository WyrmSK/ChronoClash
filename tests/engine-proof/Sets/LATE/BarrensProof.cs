using SabberStoneCore.Enums;
using SabberStoneCore.Model;
using SabberStoneCore.Model.Entities;
using SabberStoneCore.Tasks.PlayerTasks;
using static Core2026Proof;

internal static partial class Remix2019Proof
{
    private static void Barrens()
    {
        var g = New(); var p = g.Player1;
        var initiate = Mine(g, "BAR_025");
        Power(g, initiate);
        Check(initiate.HasDivineShield, "Frenzy");
        var patron = Mine(g, "BAR_070");
        Power(g, patron);
        Check(p.BoardZone.Count(m => m.Card.Id == "BAR_070") == 2, "Gruntled Patron");
        foreach (var id in new[] { "BAR_020", "BAR_021", "BAR_022", "BAR_024" }) Power(g, Mine(g, id));
        Check(g.Player2.Hero.Damage >= 3 && p.Hero.Armor == 1 && p.HandZone.Count == 1, "Frenzy effects");

        g = New(); p = g.Player1;
        var turtle = Theirs(g, Yeti);
        Play(g, p, "BAR_319", turtle);
        Check(turtle.Damage == 6, "Wicked Stab rank 3 " + turtle.Damage);
        Play(g, p, "BAR_914");
        Check(p.BoardZone.Count == 3, "Imp Swarm rank 3");
        Play(g, p, "BAR_534");
        g.DeathProcessingAndAuraUpdate();
        Check(p.BoardZone[0].AttackDamage == 4 && p.BoardZone[0].Health == 5, "Pride's Fury");
        Play(g, p, "BAR_533");
        Check(p.BoardZone.Count == 5, "Thorngrowth Sentries");

        g = New(deck: new[] { Raptor, "BAR_034", Yeti, Yeti, Yeti }); p = g.Player1;
        var seed = Add(p, "BAR_034");
        Pass(g);
        Check(p.HandZone.Any(c => c.Card.Id == "BAR_034t2"), "Rank upgrades in hand");

        g = New(deck: new[] { Raptor }); p = g.Player1;
        Play(g, p, "BAR_536");
        Check(p.HandZone.Single().Cost == 0, "Living Seed");
        Play(g, p, "BAR_035");
        Play(g, p, "BAR_801", g.Player2.Hero);
        Check(p.BoardZone.Count(m => m.Card.Id == "BAR_035t") == 2, "Pack Runner and Wound Prey");
        var foe = Theirs(g, Raptor);
        Play(g, p, "BAR_032", foe);
        Check(g.Player2.Hero.Damage > 1, "Piercing Shot");
        Play(g, p, "BAR_538");
        var plains = p.BoardZone.Single(m => m.Card.Id == "BAR_538");
        Power(g, plains);
        Check(p.BoardZone.Any(m => m.Card.Id == "BAR_538t" && m.HasTaunt), "Druid of the Plains");

        g = New(); p = g.Player1;
        foe = Theirs(g, Yeti);
        var other = Theirs(g, Yeti);
        Play(g, p, "BAR_305");
        Check(foe.IsFrozen && other.IsFrozen, "Flurry");
        Play(g, p, "BAR_748");
        g.DeathProcessingAndAuraUpdate();
        Check(foe.Damage == 4, "Varden " + foe.Damage);
        Play(g, p, "BAR_888"); Play(g, p, "CS2_024", g.Player2.Hero);
        Check(p.BoardZone.Any(m => m.Card.Id == "BAR_888t"), "Rimetongue");
        Play(g, p, "BAR_546");
        g.DeathProcessingAndAuraUpdate();
        Check(p.Hero.HeroPowerDamage == 1, "Wildfire");

        g = New(); p = g.Player1;
        Play(g, p, "BAR_550");
        Pass(g);
        Play(g, p, "BAR_871");
        Pass(g);
        Check(Count(p, "CS2_101t") == 2, "Soldier's Caravan " + Count(p, "CS2_101t"));
        Play(g, p, "BAR_881");
        Play(g, p, "BAR_880");
        g.DeathProcessingAndAuraUpdate();
        Check(p.BoardZone.Sum(m => m.AttackDamage) >= 12, "Sermon and Conviction");

        g = New(); p = g.Player1;
        foe = Theirs(g, Yeti);
        Play(g, p, "BAR_315", foe);
        g.DeathProcessingAndAuraUpdate();
        var serena = p.BoardZone.Single();
        Check(serena.AttackDamage > foe.AttackDamage && serena.Health > foe.Health,
            "Serena " + serena.AttackDamage + "/" + serena.Health + " " + foe.AttackDamage + "/" + foe.Health);
        Play(g, p, "BAR_314");
        Play(g, p, "BAR_309");
        Play(g, p, "BAR_735");

        g = New(); p = g.Player1;
        foe = Theirs(g, Yeti);
        Play(g, p, "BAR_044", foe);
        Check(foe.Damage == 4, "Chain Lightning");
        Play(g, p, "BAR_751");
        Play(g, p, "BAR_041");
        g.DeathProcessingAndAuraUpdate();
        Check(p.BoardZone.Single().AttackDamage == 3, "Nofin Can Stop Us");
        Play(g, p, "BAR_860"); Play(g, p, "BAR_751");
        Check(g.Player2.Hero.Damage == 1, "Flurgl");

        g = New(); p = g.Player1;
        Mine(g, Raptor);
        var envoy = Mine(g, "BAR_843");
        Play(g, p, "BAR_840");
        g.DeathProcessingAndAuraUpdate();
        Check(envoy.Damage == 1 && envoy.AttackDamage > 1, "Whirling Combatant and Envoy " + envoy.AttackDamage);
        Play(g, p, "BAR_845");
        Play(g, p, "BAR_334");
        g.DeathProcessingAndAuraUpdate();
        Check(p.BoardZone.Count >= 2, "Saurfang " + p.BoardZone.Count);
        foe = Theirs(g, Yeti);
        Play(g, p, "BAR_911");
        g.DeathProcessingAndAuraUpdate();
        Play(g, p, "BAR_917");
        Play(g, p, "BAR_913");
    }
}
