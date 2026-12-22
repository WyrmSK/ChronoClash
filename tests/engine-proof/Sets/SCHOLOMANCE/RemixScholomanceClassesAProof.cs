using SabberStoneCore.Enums;
using SabberStoneCore.Model;
using SabberStoneCore.Model.Entities;
using SabberStoneCore.Tasks.PlayerTasks;
using static Core2026Proof;

internal static partial class Remix2019Proof
{
    private static void SchoolClassesA()
    {
        var g = New(CardClass.DRUID); var p = g.Player1;
        Mine(g, "SCH_242");
        Coin(g);
        Check(Count(p, "SCH_242") == 2, "Gibberling");

        g = New(CardClass.DRUID); p = g.Player1;
        Play(g, p, "SCH_333");
        Answer(g);
        var next = p.HandZone.Single();
        g.DeathProcessingAndAuraUpdate();
        Check(next.Cost == Math.Max(0, next.Card.Cost - 1), "Nature Studies " + next.Cost + " " + next.Card.Cost);

        g = New(CardClass.DRUID); p = g.Player1;
        p.UsedMana = 5;
        var bloom = Add(p, "SCH_427");
        Check(g.Process(PlayCardTask.Any(p, bloom)) && p.UsedMana == 3 && p.OverloadOwed == 2, "Lightning Bloom " + p.OverloadOwed);

        g = New(CardClass.DRUID); p = g.Player1;
        Play(g, p, "SCH_606");
        Check(p.HandZone.Count == 2 && p.HandZone.All(c => c.Card.IsRace(Race.BEAST)), "Partner Assignment");

        g = New(CardClass.DRUID); p = g.Player1;
        Choose(g, Add(p, "SCH_612"), 2);
        Check(Count(p, "SCH_612t") == 4 && p.BoardZone[0].IsRush && p.OverloadOwed == 2, "Runic Carvings " + p.OverloadOwed);

        g = New(CardClass.DRUID); p = g.Player1;
        Add(p, "CS2_032");
        p.Hero.Damage = 9;
        Play(g, p, "SCH_613", p.Hero);
        Check(p.Hero.Damage == 4, "Groundskeeper");
        Mine(g, "SCH_614");
        var held = Add(p, "GAME_005");
        p.UsedMana = 6;
        Check(g.Process(PlayCardTask.Any(p, held)) && p.UsedMana == 0, "Forest Warden Omu " + p.UsedMana);

        g = New(CardClass.DRUID, deck: new[] { Yeti, Yeti }); p = g.Player1;
        var runner = Mine(g, "SCH_616");
        Check(Attack(g, runner, p.Opponent.Hero) && p.HandZone.Count == 2, "Twilight Runner");

        g = New(CardClass.HUNTER); p = g.Player1;
        Cast(g, "SCH_133");
        Check(Count(p, "SCH_133") == 2, "Wolpertinger");
        Theirs(g, Yeti);
        Mine(g, "SCH_239");
        Coin(g);
        Check(p.Opponent.BoardZone.Count == 0, "Krolusk Barkstripper");

        g = New(CardClass.HUNTER); p = g.Player1;
        Die(g, Mine(g, "SCH_244"));
        Check(p.BoardZone.Count == 1 && p.BoardZone[0].Card.Cost == 3 && p.BoardZone[0].Card.IsRace(Race.BEAST), "Teacher's Pet");
        Play(g, p, "SCH_300");
        Answer(g);
        Check(p.HandZone.Single().Card[GameTag.DEATHRATTLE] == 1, "Carrion Studies");

        g = New(CardClass.HUNTER); p = g.Player1;
        Die(g, Mine(g, "SCH_340"));
        Check(Count(p, "SCH_340t") == 1, "Bloated Python");

        g = New(CardClass.HUNTER); p = g.Player1;
        var yeti = Theirs(g, Yeti);
        Mine(g, "SCH_539");
        Play(g, p, "SCH_604", yeti);
        Check(p.Opponent.BoardZone.Count == 0, "Professor Slate poisons, Overwhelm");

        g = New(CardClass.HUNTER, deck: new[] { Raptor, Raptor }); p = g.Player1;
        var raptor = Mine(g, Raptor);
        Choose(g, Add(p, "SCH_607"), 1, raptor);
        Check(Count(p, Raptor) == 2, "Shan'do Wildclaw transforms");
        Choose(g, Add(p, "SCH_607"), 2);
        Check(((Minion)p.DeckZone[0]).AttackDamage == 4, "Rile the Herd");
        Play(g, p, "SCH_610");
        Check(p.BoardZone.Count == 5 && p.BoardZone[4].IsRush && p.DeckZone.Count == 0, "Guardian Animals " + p.BoardZone.Count);

        g = New(CardClass.HUNTER); p = g.Player1;
        yeti = Mine(g, Yeti);
        Play(g, p, "SCH_617", yeti);
        Check(yeti.AttackDamage == 5 && Count(p, "SCH_617t") == 1 && p.HandZone.Single().Card.Id == "SCH_617t", "Adorable Infestation");

        g = New(); p = g.Player1;
        var a = Theirs(g, Yeti); var b = Theirs(g, Yeti);
        Mine(g, "SCH_241"); Mine(g, "SCH_243"); var mozaki = Mine(g, "SCH_400"); Mine(g, "SCH_310");
        Coin(g);
        Check(a.Damage + b.Damage == 4, "Firebrand");
        Check(Count(p, "NEW1_012") == 2, "Wyrm Weaver");
        Check(p.CurrentSpellPower == 2, "Mozaki and Lab Partner " + p.CurrentSpellPower);

        g = New(deck: new[] { Yeti, Yeti, Yeti }); p = g.Player1;
        Theirs(g, Yeti); var middle = Theirs(g, Boar); Theirs(g, Yeti);
        Play(g, p, "SCH_348", middle);
        Check(p.Opponent.BoardZone.Count == 2 && p.Opponent.BoardZone.All(m => m.Damage == 3), "Combustion");
        Mine(g, "CS2_142");
        Play(g, p, "SCH_353");
        Check(p.HandZone.Count == 2, "Cram Session");

        g = New(CardClass.PALADIN); p = g.Player1;
        var turalyon = Mine(g, "SCH_135");
        var big = Theirs(g, "CS2_186");
        Check(Attack(g, turalyon, big) && big.Zone != p.Opponent.BoardZone, "Turalyon");

        g = New(CardClass.PALADIN); p = g.Player1;
        yeti = Mine(g, Yeti);
        Play(g, p, "SCH_138", yeti);
        Check(yeti.AttackDamage == 12 && yeti.CantAttackHeroes, "Blessing of Authority");
        var pupil = Add(p, "SCH_139");
        g.DeathProcessingAndAuraUpdate();
        Check(pupil.Cost == 5, "Devout Pupil " + pupil.Cost);

        g = New(CardClass.PALADIN, deck: new[] { "CS2_029" }); p = g.Player1;
        Mine(g, "SCH_141");
        Coin(g);
        Check(p.DeckZone.Count == 0, "High Abbess Alura");

        g = New(CardClass.PALADIN); p = g.Player1;
        Theirs(g, "CS2_186");
        var braggart = Cast(g, "SCH_149");
        Check(braggart.AttackDamage == 7 && braggart.Health == 7, "Argent Braggart");
        Play(g, p, "SCH_247");
        Check(p.HandZone.Count == 2 && p.HandZone.All(c => c.Card.Cost == 1), "First Day of School");

        g = New(CardClass.PALADIN); p = g.Player1;
        var giant = Theirs(g, "CS2_186");
        Play(g, p, "SCH_250");
        Check(giant.AttackDamage == 1, "Wave of Apathy");
        End(g);
        Check(giant.AttackDamage == 1, "through their turn");
        End(g);
        Check(giant.AttackDamage == 7, "until yours " + giant.AttackDamage);

        g = New(CardClass.PALADIN); p = g.Player1;
        yeti = Mine(g, Yeti);
        Play(g, p, "SCH_302", yeti);
        Check(yeti.HasDivineShield && p.BoardZone.Count == 2 && p.BoardZone[1].Health == 1, "Gift of Luminance");
        Play(g, p, "SCH_523");
        Coin(g);
        Check(p.BoardZone.Count == 2, "Ceremonial Maul waits for a paid spell");
        Play(g, p, "CS2_023");
        Check(Count(p, "SCH_523t") <= 1, "Ceremonial Maul once");

        g = New(CardClass.PALADIN); p = g.Player1;
        Play(g, p, "SCH_523");
        Play(g, p, "CS2_023");
        Check(Count(p, "SCH_523t") == 1 && p.BoardZone[0].AttackDamage == 3, "Ceremonial Maul");
        yeti = Mine(g, Yeti);
        yeti.Damage = 2;
        Play(g, p, "SCH_524", yeti);
        Check(yeti.AttackDamage == 7 && yeti.HasDivineShield, "Shield of Honor");

        g = New(CardClass.PALADIN, deck: new[] { Yeti }); p = g.Player1;
        yeti = Theirs(g, Yeti);
        var barov = Cast(g, "SCH_526");
        Check(yeti.Health == 1, "Lord Barov");
        Die(g, barov);
        Check(p.Opponent.BoardZone.Count == 0, "and his deathrattle");
        var goody = Mine(g, "SCH_532");
        goody.HasDivineShield = false;
        Coin(g);
        Check(goody.HasDivineShield, "Goody Two-Shields");
        Play(g, p, "SCH_533");
        Check(Count(p, Yeti) == 1 && p.BoardZone[1].HasTaunt && p.BoardZone[1].HasDivineShield, "Commencement");
        Check(Mine(g, "SCH_712").HasLifeSteal, "Judicious Junior");
    }
}
