using SabberStoneCore.Enums;
using SabberStoneCore.Model;
using SabberStoneCore.Model.Entities;
using SabberStoneCore.Tasks.PlayerTasks;
using static Core2026Proof;

internal static partial class Remix2019Proof
{
    private static void Darkmoon()
    {
        var g = New(); var p = g.Player1;
        var statue = Add(p, "DMF_082");
        var dirigible = Add(p, "DMF_073");
        Play(g, p, Yeti);
        g.DeathProcessingAndAuraUpdate();
        Check(p.HandZone.Any(c => c.Card.Id == "DMF_082t") && p.HandZone.Any(c => c.Card.Id == "DMF_073t"), "Corrupt");

        g = New(); p = g.Player1;
        var beast = (Minion)Add(p, "DMF_080");
        Play(g, p, "CS2_186");
        Check(beast.AttackDamage == 8 && beast.Health == 8, "Fleethoof corrupted " + beast.AttackDamage);

        g = New(); p = g.Player1;
        Mine(g, "DMF_082");
        var yeti = Mine(g, Yeti);
        g.DeathProcessingAndAuraUpdate();
        Check(yeti.AttackDamage == 5, "Darkmoon Statue");

        g = New(); p = g.Player1;
        Add(p, "DMF_117");
        Play(g, p, "CS2_186");
        Check(p.HandZone[0].Card.Id == "DMF_117t", "Cascading once");
        Play(g, p, "DMF_059");
        Check(p.HandZone[0].Card.Id == "DMF_117t2", "Cascading twice");
        Theirs(g, Yeti); Theirs(g, Yeti); Theirs(g, Yeti);
        p.UsedMana = 0;
        g.Process(PlayCardTask.Any(p, p.HandZone[0]));
        g.DeathProcessingAndAuraUpdate();
        Check(g.Player2.BoardZone.Count == 0, "Cascading Disaster");

        g = New(deck: new[] { Yeti, Yeti, Yeti, Yeti, Yeti }); p = g.Player1;
        Add(p, "DMF_124");
        Play(g, p, Yeti);
        var growth = (Minion)p.HandZone.Single(c => c.Card.Id == "DMF_124t");
        Play(g, p, "DMF_059");
        g.DeathProcessingAndAuraUpdate();
        Check(growth.AttackDamage == 4 && growth.Health == 4, "Horrendous Growth " + growth.AttackDamage);
        Play(g, p, "DMF_118");
        Check(p.DeckZone.Count == 0, "Tickatus");
        Play(g, p, "DMF_002");

        g = New(); p = g.Player1;
        Play(g, p, "DMF_061");
        Check(p.BoardZone.Count == 1, "Faire Arborist");
        var foe = Theirs(g, Yeti);
        Play(g, p, "DMF_057", foe);
        var next = Add(p, "CS2_029");
        g.DeathProcessingAndAuraUpdate();
        Check(foe.Damage == 3 && next.Cost == 2, "Lunar Eclipse " + next.Cost);

        g = New(deck: new[] { Raptor, Raptor, Raptor }); p = g.Player1;
        var raptor = (Minion)Add(p, Raptor);
        Play(g, p, "DMF_090");
        Check(raptor.AttackDamage == 4, "Don't Feed the Animals " + raptor.AttackDamage);
        Play(g, p, "DMF_089");
        g.DeathProcessingAndAuraUpdate();
        Check(g.Player2.Hero.Damage == 3 && p.BoardZone.Count == 1, "Maxima " + g.Player2.Hero.Damage);
        Play(g, p, "DMF_123");
        Mine(g, Yeti);
        Pass(g);
        Check(p.BoardZone.Count == 3 && p.SecretZone.Count == 0, "Open the Cages " + p.BoardZone.Count);

        g = New(); p = g.Player1;
        Play(g, p, "DMF_105");
        Answer(g);
        Check(p.SecretZone.Count == 1, "Ring Toss " + p.SecretZone.Count);
        Play(g, p, "DMF_106");
        Check(p.BoardZone.Count == 2, "Occult Conjurer");

        g = New(); p = g.Player1;
        var recruit = Mine(g, "CS2_101t");
        Play(g, p, "DMF_235");
        g.DeathProcessingAndAuraUpdate();
        Check(recruit.AttackDamage == 2 && recruit.HasDivineShield, "Balloon Merchant");
        Play(g, p, "DMF_240");
        Play(g, p, "DMF_244");
        Check(p.BoardZone.Count(m => m.Card.Id == "CS2_101t" && m.HasDivineShield) >= 4, "Lothraxion");
        Play(g, p, "DMF_237");

        g = New(deck: new[] { Yeti, Yeti, Yeti, Yeti }); p = g.Player1;
        Play(g, p, "DMF_055");
        g.DeathProcessingAndAuraUpdate();
        Check(p.BoardZone.Single().AttackDamage == 10 && p.BoardZone[0].Health == 10, "Idol of Y'Shaarj");
        foe = Theirs(g, "CS2_182");
        Play(g, p, "DMF_116", foe);
        g.DeathProcessingAndAuraUpdate();
        Check(p.BoardZone.Any(m => m.AttackDamage == 4 && m.Health == 4 && m.Card.Id == "CS2_182"), "Nameless One");
        Play(g, p, "DMF_056");
        g.DeathProcessingAndAuraUpdate();
        Check(p.HandZone.Count == 2, "G'huun draws");

        g = New(deck: new string[0]); p = g.Player1;
        Play(g, p, "DMF_514");
        Die(g, p.BoardZone[0]);
        Play(g, p, "CS2_023");
        Check(p.BoardZone.Count >= 1 && p.BoardZone.All(m => m.Card.Id == "DMF_514t2"), "Ticket Master " + p.BoardZone.Count);
        foe = Theirs(g, Yeti);
        Play(g, p, "DMF_511");
        var combo = Add(p, "DMF_519");
        g.DeathProcessingAndAuraUpdate();
        Check(combo.Cost == 0, "Foxy Fraud");

        g = New(); p = g.Player1;
        Play(g, p, "DMF_708");
        g.DeathProcessingAndAuraUpdate();
        Check(p.Hero.AttackDamage == 2, "Inara");
        Play(g, p, "DMF_706");
        Play(g, p, "DMF_709");
        var duelist = p.BoardZone[1];
        Play(g, p, "DMF_700");
        g.DeathProcessingAndAuraUpdate();
        Check(p.BoardZone.Count == 3, "Revolve");
        Play(g, p, "DMF_521");
        Check(p.Hero.Weapon.Card.Id == "DMF_521t" || p.BoardZone.Count == 4, "Sword Eater");
        Play(g, p, "DMF_111", p.BoardZone.FirstOrDefault(m => m.IsRace(Race.DEMON)));
        Play(g, p, "DMF_115");
        Check(g.Player1.BaseMana == 9, "Revenant Rascal " + g.Player1.BaseMana);
        Play(g, p, "DMF_110");
        Play(g, p, "DMF_522");
    
        g = New(); p = g.Player1;
        Play(g, p, "YOP_026");
        g.DeathProcessingAndAuraUpdate();
        Check(p.BoardZone.Count == 2 && p.BoardZone[0].AttackDamage == 4, "Arbor Up");
        var middle = Theirs(g, Yeti); var side = Theirs(g, Yeti);
        Play(g, p, "YOP_027", middle);
        Check(middle.Damage == 1 && side.Damage == 2, "Bola Shot");
        Play(g, p, "YOP_023");
        Check(middle.Damage == 2, "Landslide");

        g = New(); p = g.Player1;
        Play(g, p, "YOP_005");
        Check(p.BoardZone.Count == 2, "Barricade");
        Play(g, p, "YOP_032");
        Check(p.Hero.Armor == 4 && g.Player2.Hero.Armor == 4, "Armor Vendor");
        Play(g, p, "YOP_014");
        g.DeathProcessingAndAuraUpdate();
        Check(p.BoardZone.Single(m => m.Card.Id == "YOP_014").AttackDamage == 4, "Ironclad");
        Play(g, p, "YOP_013");
        g.DeathProcessingAndAuraUpdate();
        Check(p.Hero.Weapon.AttackDamage == 3, "Spiked Wheel");
        var moon = Mine(g, "YOP_035");
        Power(g, moon);
        Check(moon.Health == 2 || moon.Damage <= 1, "Moonfang " + moon.Damage);

        g = New(); p = g.Player1;
        var sleeper = Mine(g, "YOP_021");
        g.DeathProcessingAndAuraUpdate();
        Check(sleeper.IsDormant, "Imprisoned Phoenix");
        Play(g, p, "YOP_010");
        Play(g, p, "YOP_021");
        Play(g, p, "YOP_020");
        var mad = Theirs(g, Yeti);
        Play(g, p, "YOP_006", mad);
        Play(g, p, "YOP_019");
        Play(g, p, "YOP_029");
        Answer(g);
        Play(g, p, "YOP_028");
        Play(g, p, "YOP_030");
    }
}
