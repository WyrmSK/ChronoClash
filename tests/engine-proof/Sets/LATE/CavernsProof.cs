using SabberStoneCore.Enums;
using SabberStoneCore.Model;
using SabberStoneCore.Model.Entities;
using static Core2026Proof;

internal static partial class Remix2019Proof
{
    private static void Caverns()
    {
        var g = New(); var p = g.Player1;
        Play(g, p, "WC_034");
        Check(p.BoardZone.Count == 5 && p.BoardZone.All(m => m.Card.Id.StartsWith("WC_034t")), "Party Up");

        g = New(); p = g.Player1;
        var moccasin = Mine(g, "WC_015");
        g.DeathProcessingAndAuraUpdate();
        Check(moccasin.Poisonous, "Water Moccasin");
        Play(g, p, "WC_007", moccasin);
        var foe = Theirs(g, Yeti);
        Play(g, p, "WC_022", foe);
        Play(g, p, "WC_014");
        g.DeathProcessingAndAuraUpdate();
        Play(g, p, "WC_032");
        Play(g, p, "WC_024");
        g.DeathProcessingAndAuraUpdate();
        Check(p.BoardZone.Single(m => m.Card.Id == "WC_024").AttackDamage == 3, "Man-at-Arms");
        Play(g, p, "WC_025");
        var meeting = Mine(g, "WC_028");
        Pass(g);
        Check(p.HandZone.Any(c => c.Card.Id.StartsWith("WC_034t")), "Meeting Stone");

        g = New(); p = g.Player1;
        foe = Theirs(g, Yeti);
        Play(g, p, "WC_021", foe);
        Check(p.Hero.Damage == 1, "Unstable Shadow Blast");
        Theirs(g, Raptor); Theirs(g, Raptor);
        Play(g, p, "WC_020");
        g.DeathProcessingAndAuraUpdate();
        Check(g.Player2.BoardZone.Count == 0, "Perpetual Flame");
        var kresh = Mine(g, "WC_026");
        Power(g, kresh);
        Check(p.Hero.Armor == 8, "Kresh");
        Die(g, kresh);
        Check(p.Hero.Weapon.Card.Id == "WC_026t", "Turtle Spike");
        Add(g.Player2, Yeti);
        Play(g, p, "WC_030");
        g.DeathProcessingAndAuraUpdate();
        Check(p.BoardZone.Single(m => m.Card.Id == "WC_030").AttackDamage == 8 && g.Player2.HandZone.Count == 0, "Mutanus");

        g = New(); p = g.Player1;
        foe = Theirs(g, Yeti);
        Play(g, p, "WC_033");
        Play(g, p, "WC_806");
        Play(g, p, "WC_041");
        Play(g, p, "WC_036"); Play(g, p, "WC_006");
        Play(g, p, "WC_008"); Play(g, p, "WC_027"); Play(g, p, "WC_042");
    }
}
