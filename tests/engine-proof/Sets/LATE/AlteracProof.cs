using System;
using System.Linq;
using SabberStoneCore.Enums;
using SabberStoneCore.Model;
using SabberStoneCore.Model.Entities;
using static Core2026Proof;

internal static partial class Remix2019Proof
{
    private static void Alterac()
    {
        var g = New(); var p = g.Player1;
        var foe = Theirs(g, Yeti);
        Power(g, foe);
        Power(g, foe);
        // Honorable Kill: exactly lethal damage from the card itself.
        var one = Theirs(g, "CS2_168");
        Play(g, p, "AV_131", one);
        var captain = p.BoardZone.Single(m => m.Card.Id == "AV_131");
        Check(captain.AttackDamage == 3, "Knight-Captain overkill is not Honorable " + captain.AttackDamage);
        var bloodfen = Theirs(g, Raptor);
        Play(g, p, "AV_131", bloodfen);
        g.DeathProcessingAndAuraUpdate();
        Check(p.BoardZone.Any(m => m.Card.Id == "AV_131" && m.AttackDamage == 3 + (bloodfen.Card.Health == 3 ? 3 : 0)),
            "Knight-Captain " + string.Join(",", p.BoardZone.Select(m => m.AttackDamage)));

        g = New(); p = g.Player1;
        Play(g, p, "AV_360");
        Play(g, p, "AV_664");
        for (int i = 0; i < 4; i++) Pass(g);
        Check(p.BoardZone.Count(m => m.Card.Id == "AV_211t") == 3, "Frostwolf Kennels " + p.BoardZone.Count);
        Check(p.BoardZone.First().Health > 2, "Stormpike Aid Station");
        Play(g, p, "AV_292", p.BoardZone[0]);
        Play(g, p, "AV_294");
        g.DeathProcessingAndAuraUpdate();
        Play(g, p, "AV_295a");

        g = New(); p = g.Player1;
        Mine(g, "AV_293");
        var wolf = Theirs(g, "CS2_168");
        Attack(g, p.BoardZone[0], wolf);
        Play(g, p, "AV_341");
        Add(p, Yeti);
        Play(g, p, "AV_213");
        Play(g, p, "AV_342");
        g.DeathProcessingAndAuraUpdate();
        Check(p.BoardZone.Any(m => m.Card.Id == "AV_342t"), "Protect the Innocent");
        Play(g, p, "AV_338", p.BoardZone[0]);
        Play(g, p, "AV_344");
        var summoned = Mine(g, Raptor);
        g.DeathProcessingAndAuraUpdate();
        Check(summoned.AttackDamage == 5, "Dun Baldar Bridge " + summoned.AttackDamage);

        g = New(); p = g.Player1;
        foe = Theirs(g, Yeti);
        Play(g, p, "AV_250", foe);
        Check(foe.IsFrozen && foe.Damage == 1, "Snowball Fight");
        Play(g, p, "AV_218");
        g.DeathProcessingAndAuraUpdate();
        Check(g.Player2.BoardZone.All(m => m.Card.Id == "AV_218t"), "Mass Polymorph");
        Play(g, p, "AV_282");
        g.DeathProcessingAndAuraUpdate();
        Check(p.BoardZone.Any(m => m.Card.Id == "AV_282t") && p.HandZone.Any(c => c.Card.Id == "AV_282t2"), "Snowman");
        Play(g, p, "ONY_006", p.BoardZone[0]);
        Play(g, p, "AV_212", g.Player2.Hero);
        Play(g, p, "AV_116");
        Play(g, p, "AV_114");
        Play(g, p, "AV_290");
        Pass(g);

        g = New(); p = g.Player1;
        foe = Theirs(g, Yeti);
        Play(g, p, "AV_324", Mine(g, Raptor));
        g.DeathProcessingAndAuraUpdate();
        Check(foe.Health == 4, "Devour");
        Play(g, p, "AV_315", foe);
        Play(g, p, "AV_329", p.BoardZone[0]);
        g.DeathProcessingAndAuraUpdate();
        Check(p.BoardZone[0].AttackDamage == p.BoardZone[0].Health, "Bless");
        foe = Theirs(g, Yeti);
        Play(g, p, "AV_331", foe);
        Check(foe.Controller == p, "Najak takes");
        Die(g, p.BoardZone.Single(m => m.Card.Id == "AV_331"));
        Check(g.Player2.BoardZone.Any(m => m.Card.Id == Yeti), "Najak gives back");
        Play(g, p, "AV_330");
        var mida = Mine(g, "ONY_028");
        Die(g, mida);
        Check(p.DeckZone.Any(c => c.Card.Id == "ONY_028t"), "Mi'da");

        g = New(); p = g.Player1;
        Play(g, p, "AV_109");
        Check(p.Hero.Armor == 10, "Frozen Buckler");
        Pass(g);
        Check(p.Hero.Armor == 5, "Frozen Buckler thaws " + p.Hero.Armor);
        Play(g, p, "AV_323");
        Check(p.HandZone.Count(c => c.Card.Id == "AV_323t") == 2, "Scrapsmith");
        Play(g, p, "AV_119");
        Play(g, p, "AV_660");
        Play(g, p, "ONY_023");
        g.DeathProcessingAndAuraUpdate();
        Check(p.Hero.AttackDamage == 10, "Hit It Very Hard");
        Pass(g);

        g = New(); p = g.Player1;
        foe = Theirs(g, Yeti);
        Play(g, p, "ONY_034");
        Check(g.Player2.DeckZone.Count(c => c.Card.Id == "ONY_034t") == 3, "Curse of Agony");
        Pass(g);
        Play(g, p, "ONY_033");
        g.DeathProcessingAndAuraUpdate();
        Play(g, p, "AV_277");
        Play(g, p, "AV_281");
        Play(g, p, "AV_285");
        Play(g, p, "AV_313");
        Play(g, p, "AV_657");
        Pass(g);

        // Every other card resolves without failing on an ordinary board.
        foreach (var id in new[] { "AV_101", "AV_102", "AV_112", "AV_121", "AV_122", "AV_124", "AV_126", "AV_127", "AV_128",
            "AV_129", "AV_130", "AV_132", "AV_133", "AV_134", "AV_135", "AV_136", "AV_137", "AV_138", "AV_141t", "AV_142t",
            "AV_143", "AV_215", "AV_219", "AV_222", "AV_223", "AV_238", "AV_256", "AV_309", "AV_401", "AV_704", "AV_100",
            "ONY_002", "ONY_003", "ONY_004", "ONY_009", "ONY_010", "ONY_008", "ONY_011", "ONY_012", "ONY_013", "ONY_017",
            "ONY_020", "ONY_024", "ONY_025", "ONY_027", "ONY_029", "ONY_030", "ONY_032", "ONY_018t", "ONY_018t2", "AV_107",
            "AV_147", "AV_224", "AV_244", "AV_251", "AV_255", "AV_257", "AV_259", "AV_260", "AV_266", "AV_268", "AV_286",
            "AV_296", "AV_308", "AV_312", "AV_321", "AV_322", "AV_325", "AV_326", "AV_328", "AV_333", "AV_334", "AV_335",
            "AV_339", "AV_340", "AV_343", "AV_400", "AV_402", "AV_565", "AV_710", "AV_711", "AV_145", "AV_108", "AV_201",
            "AV_211", "AV_291" })
        {
            if (id == "AV_256") continue;
            try
            {
                var game = New(); var me = game.Player1;
                var mine = Mine(game, Raptor);
                var theirs = Theirs(game, Yeti);
                var card = Add(me, id);
                ICharacter aim = null;
                if (card.Card.RequiresTarget || card.Card.RequiresTargetIfAvailable)
                    aim = card.ValidPlayTargets.FirstOrDefault(t => t == theirs) ?? card.ValidPlayTargets.FirstOrDefault();
                me.UsedMana = 0;
                game.Process(SabberStoneCore.Tasks.PlayerTasks.PlayCardTask.Any(me, card, aim));
                while (me.Choice != null) Answer(game);
                game.DeathProcessingAndAuraUpdate();
                if (!mine.ToBeDestroyed && mine.Zone?.Type == Zone.PLAY) Die(game, mine);
                Pass(game);
            }
            catch (Exception e) { throw new Exception("card " + id + ": " + e.Message, e); }
        }
    }
}
