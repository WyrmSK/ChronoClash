using SabberStoneCore.Enums;
using SabberStoneCore.Model;
using SabberStoneCore.Model.Entities;
using SabberStoneCore.Tasks.PlayerTasks;
using static Core2026Proof;

internal static partial class Remix2019Proof
{
    private static void Awakening()
    {
        var g = New(); var p = g.Player1;
        Play(g, p, "YOD_012");
        Check(p.BoardZone.Count == 2 && p.BoardZone[0].HasTaunt && p.HandZone.Any(c => c.Card.Id == "YOD_012ts"), "Air Raid");
        var beast = Mine(g, Raptor);
        Play(g, p, "YOD_005", beast);
        Check(beast.AttackDamage == 5 && p.HandZone.Any(c => c.Card.Id == "YOD_005ts"), "Fresh Scent");

        g = New(); p = g.Player1;
        Mine(g, "YOD_004");
        var mech = Mine(g, "GVG_110t");
        Die(g, mech);
        Check(p.HandZone.Count == 1 && p.HandZone[0].Card.IsRace(Race.MECHANICAL), "Chopshop Copter");
        Play(g, p, "YOD_009");
        Check(p.BoardZone.Count == 0 && p.Hero.HeroPower.Card.Id == "YOD_009h", "The Amazing Reno");
        int before = p.BoardZone.Count + p.HandZone.Count + p.Hero.Damage;
        Pass(g);
        Check(!g.State.HasFlag(State.COMPLETE), "What Does This Do");

        g = New(deck: new[] { Raptor, "CS2_023" }); p = g.Player1;
        Mine(g, "YOD_006");
        var bully = Mine(g, "YOD_024");
        g.DeathProcessingAndAuraUpdate();
        Power(g, bully);
        Check(p.BoardZone.Any(m => m.Card.Id == "GVG_110t"), "Bomb Wrangler");

        g = New(); p = g.Player1;
        Play(g, p, "YOD_018");
        Answer(g);
        Check(p.HandZone.Count == 1 && p.HandZone[0].Cost == Math.Max(0, p.HandZone[0].Card.Cost - 2), "Waxmancy");

        g = New(); p = g.Player1;
        Play(g, p, "YOD_015");
        Answer(g);
        g.DeathProcessingAndAuraUpdate();
        Check(p.BoardZone.Count == 1 && p.BoardZone[0].Health == p.BoardZone[0].Card.Health + 3, "Dark Prophecy");

        g = New(); p = g.Player1;
        Play(g, p, "YOD_025");
        Answer(g); Answer(g);
        Check(p.HandZone.Count == 2, "Twisted Knowledge");

        g = New(); p = g.Player1;
        Choose(g, Add(p, "YOD_001"), 2);
        Check(p.BoardZone.Count == 1 && p.HandZone.Any(c => c.Card.Id == "YOD_001ts"), "Rising Winds");

        g = New(); p = g.Player1;
        Play(g, p, "YOD_041");
        Check(p.BoardZone.Count == 3 && p.OverloadOwed == 3, "Eye of the Storm");

        g = New(); p = g.Player1;
        Play(g, p, "YOD_042");
        Play(g, p, "CS2_023");
        Check(p.BoardZone.Count == 1 && p.BoardZone[0].Card.Cost == 3 && p.Hero.Weapon.Damage == 1, "The Fist of Ra-den");

        g = New(); p = g.Player1;
        var yeti = Theirs(g, Yeti);
        Play(g, p, "YOD_033");
        End(g);
        var chaser = Add(g.Player2, "CS2_189");
        g.DeathProcessingAndAuraUpdate();
        Check(chaser.Cost == 6, "Boompistol Bully " + chaser.Cost + " auras=" + g.Auras.Count);
        End(g);
        g.DeathProcessingAndAuraUpdate();
        Check(chaser.Cost == 1, "Boompistol Bully expires");

        g = New(); p = g.Player1;
        yeti = Theirs(g, Yeti);
        Play(g, p, "YOD_020", yeti);
        Check(g.Player2.BoardZone[0].Card.Cost == 7, "Explosive Evolution");
        Mine(g, "YOD_035"); Mine(g, "YOD_022");
        Play(g, p, "DAL_741");
        Answer(g);
        g.DeathProcessingAndAuraUpdate();
        Check(p.HandZone.Any(c => c.Card[GameTag.MARK_OF_EVIL] == 1) && g.Player2.BoardZone[0].Damage == 1, "Erkh and Skipper");
    }
}
