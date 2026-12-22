using SabberStoneCore.Enums;
using SabberStoneCore.Model;
using SabberStoneCore.Model.Entities;
using SabberStoneCore.Tasks.PlayerTasks;
using static Core2026Proof;

internal static partial class Remix2019Proof
{
    private static void SchoolClassesB()
    {
        var g = New(CardClass.PRIEST); var p = g.Player1;
        Theirs(g, Boar);
        Mine(g, "SCH_120");
        Coin(g);
        Check(Count(p, Boar) == 1 && p.Opponent.BoardZone.Count == 0, "Cabal Acolyte");

        g = New(CardClass.PRIEST); p = g.Player1;
        Mine(g, "SCH_126");
        Play(g, p, Yeti);
        Check(Count(p, Yeti) == 0 && Count(p, "SCH_126t") == 1, "Disciplinarian Gandling");

        g = New(CardClass.PRIEST); p = g.Player1;
        var yeti = Mine(g, Yeti);
        Play(g, p, "SCH_136", yeti);
        yeti.Damage = 4;
        End(g);
        Check(yeti.AttackDamage == 6 && yeti.Damage == 0 && yeti.Health == 7, "Power Word: Feast " + yeti.Damage);

        g = New(CardClass.PRIEST); p = g.Player1;
        var giant = Add(p, "SCH_140");
        Play(g, p, "CS2_029", p.Hero);
        Play(g, p, "CS2_029", p.Hero);
        g.DeathProcessingAndAuraUpdate();
        Check(giant.Cost == 8, "Flesh Giant " + giant.Cost);
        var bone = Theirs(g, Yeti);
        Play(g, p, "SCH_513", bone);
        Check(p.Opponent.BoardZone.Count == 0, "Brittlebone Destroyer");
        Play(g, p, "SCH_233");
        Answer(g);
        g.DeathProcessingAndAuraUpdate();
        var dragon = p.HandZone.Last();
        Check(dragon.Card.IsRace(Race.DRAGON) && dragon.Cost == Math.Max(0, dragon.Card.Cost - 1), "Draconic Studies");

        g = New(CardClass.PRIEST); p = g.Player1;
        Die(g, Mine(g, Yeti)); Die(g, Mine(g, Raptor));
        EmptyHand(p);
        Play(g, p, "SCH_514");
        Check(p.HandZone.Count == 2 && p.Hero.Damage == 3, "Raise Dead");
        Check(Mine(g, "SCH_137").Health == 4, "Frazzled Freshman");

        g = New(CardClass.ROGUE); p = g.Player1;
        Mine(g, "SCH_234");
        Coin(g);
        Check(p.HandZone.Single().Card.Combo, "Shifty Sophomore");
        Die(g, Mine(g, "SCH_426"));
        Check(Count(p, "SCH_426t") == 0 ? p.Opponent.Hero.Damage == 4 : p.Opponent.Hero.Damage == 4, "Infiltrator Lilian");
        Mine(g, "SCH_519");
        Play(g, p, "SCH_622");
        g.DeathProcessingAndAuraUpdate();
        Check(p.Hero.Weapon.AttackDamage == 3, "Vulpera Toxinblade");
        Check(g.Process(HeroAttackTask.Any(p, p.Opponent.Hero)) && p.Hero.Weapon.AttackDamage == 4, "Self-Sharpening Sword");

        g = New(CardClass.ROGUE); p = g.Player1;
        Play(g, p, "SCH_706");
        End(g);
        Play(g, g.Player2, "GAME_005");
        EmptyHand(p);
        End(g);
        Check(p.HandZone.Any(c => c.Card.Id == "GAME_005") && p.SecretZone.Count == 0, "Plagiarize " + p.SecretZone.Count + " " + string.Join(",", p.HandZone.Select(c => c.Card.Id)));

        g = New(CardClass.SHAMAN); p = g.Player1;
        Mine(g, "SCH_236");
        Coin(g);
        Check(p.HandZone.Single().Card.Id == "GAME_005", "Diligent Notetaker");
        Play(g, p, "SCH_271", p.Opponent.Hero);
        Check(p.Opponent.Hero.Damage == 2 && Count(p, "SCH_271t") == 2, "Molten Blast");

        g = New(CardClass.SHAMAN); p = g.Player1;
        Play(g, p, "SCH_301");
        Check(g.Process(HeroAttackTask.Any(p, p.Opponent.Hero)) && p.CurrentSpellPower == 1, "Rune Dagger");
        End(g);
        Check(p.CurrentSpellPower == 0, "for this turn");
        End(g);
        var a = Theirs(g, Yeti);
        p.Hero.Damage = 10;
        Play(g, p, "SCH_535");
        Check(a.Damage == 3 && p.Hero.Damage == 7, "Tidal Wave " + p.Hero.Damage);
        Die(g, Mine(g, "SCH_615"));
        Check(p.BoardZone.Count == 4, "Totem Goliath");

        g = New(CardClass.WARLOCK); p = g.Player1;
        Die(g, Mine(g, "SCH_147"));
        Check(Count(p, "SCH_147t") == 2, "Boneweb Egg");
        EmptyHand(p);
        Add(p, "SCH_147");
        Play(g, p, "EX1_308", p.Opponent.Hero);
        Check(Count(p, "SCH_147t") == 4, "Boneweb Egg discarded " + Count(p, "SCH_147t"));
        Play(g, p, "SCH_158");
        Answer(g);
        g.DeathProcessingAndAuraUpdate();
        var demon = p.HandZone.Last();
        Check(demon.Card.IsRace(Race.DEMON) && demon.Cost == Math.Max(0, demon.Card.Cost - 1), "Demonic Studies");

        g = New(CardClass.WARLOCK, deck: new[] { Yeti }); p = g.Player1;
        yeti = Theirs(g, Yeti);
        Play(g, p, "SCH_307");
        Check(yeti.Damage == 2 && p.DeckZone.Count(c => c.Card.Id == "SCH_307t") == 2, "School Spirits");
        var drinker = Cast(g, "SCH_343");
        Check(drinker.AttackDamage == 7 && p.DeckZone.Count(c => c.Card.Id == "SCH_307t") == 1, "Void Drinker");
        p.Hero.Damage = 5;
        foreach (var other in p.DeckZone.Where(c => c.Card.Id != "SCH_307t").ToArray())
            p.SetasideZone.Add(p.DeckZone.Remove(other));
        Entity.FromCard(p, Cards.FromId(Yeti), null, p.DeckZone);
        Play(g, p, "CS2_023");
        Check(p.Hero.Damage <= 4 && p.HandZone.All(c => c.Card.Id != "SCH_307t") && p.HandZone.Any(c => c.Card.Id == Yeti),
            "Soul Fragment casts when drawn " + p.Hero.Damage);
        Play(g, p, "SCH_307");
        Play(g, p, "SCH_517", p.Opponent.Hero);
        Check(p.Opponent.Hero.Damage == 3, "Shadowlight Scholar");

        g = New(CardClass.WARRIOR); p = g.Player1;
        Play(g, p, "SCH_237");
        Answer(g);
        g.DeathProcessingAndAuraUpdate();
        var rush = p.HandZone.Last();
        Check(rush.Card[GameTag.RUSH] == 1 && rush.Cost == Math.Max(0, rush.Card.Cost - 1), "Athletic Studies");

        g = New(CardClass.WARRIOR); p = g.Player1;
        var left = Theirs(g, Yeti); var mid = Theirs(g, Yeti); var right = Theirs(g, Yeti);
        Play(g, p, "SCH_238");
        Coin(g);
        Check(g.Process(HeroAttackTask.Any(p, mid)) && left.Damage == 4 && right.Damage == 4 && mid.Damage == 4, "Reaper's Scythe");

        g = New(CardClass.WARRIOR); p = g.Player1;
        Mine(g, "SCH_317");
        Play(g, p, "BT_701" == "" ? Yeti : "SCH_142");
        Check(p.BoardZone.Count == 2, "Playmaker ignores minions without Rush");
        Play(g, p, "SCH_143" == "" ? Yeti : "BT_138");
        Check(Count(p, "BT_138") == 2 && p.BoardZone.Last().Health == 1, "Playmaker");

        g = New(CardClass.WARRIOR); p = g.Player1;
        Mine(g, "SCH_337");
        End(g);
        Check(p.Opponent.Hero.Damage == 6 && Count(p, "SCH_337t") == 2, "Troublemaker");

        g = New(CardClass.WARRIOR); p = g.Player1;
        Play(g, p, "SCH_525");
        Check(p.HandZone.Count == 2 && p.HandZone.All(c => c.Card[GameTag.TAUNT] == 1), "In Formation!");
        Die(g, Mine(g, "SCH_621"));
        var smaller = p.BoardZone.Single();
        Check(smaller.AttackDamage == 8 && smaller.Health == 8, "Rattlegore");
        Die(g, smaller);
        Check(p.BoardZone.Single().Health == 7, "Rattlegore again");
    }
}
