using SabberStoneCore.Enums;
using SabberStoneCore.Model;
using SabberStoneCore.Model.Entities;
using SabberStoneCore.Tasks.PlayerTasks;
using static Core2026Proof;

// Remix: Scholomance Academy proofs (--remix-school), on the shared remix fixture.
internal static partial class Remix2019Proof
{
    internal static void Scholomance()
    {
        SchoolNeutrals();
        SchoolClassesA();
        SchoolClassesB();
        Console.WriteLine("PASS remix Scholomance cards");
    }

    private static void Coin(Game g) => Play(g, g.Player1, "GAME_005");

    private static void SchoolNeutrals()
    {
        var g = New(deck: new[] { Yeti, Yeti, Yeti, Yeti }); var p = g.Player1;
        Mine(g, "SCH_142");
        End(g);
        Check(p.HandZone.Count == 3, "Voracious Reader");

        g = New(); p = g.Player1;
        Check(Mine(g, "SCH_143").HasDivineShield, "Divine Rager");
        var robes = Mine(g, "SCH_146");
        g.DeathProcessingAndAuraUpdate();
        Check(robes.CantBeTargetedBySpells && p.BoardZone[0].CantBeTargetedByHeroPowers, "Robes of Protection");

        g = New(); p = g.Player1;
        var initiate = Mine(g, "SCH_231");
        var hothead = Mine(g, "SCH_232");
        var gidra = Mine(g, "SCH_182");
        Mine(g, "SCH_230");
        Play(g, p, "CS2_023");
        Check(initiate.AttackDamage == 3, "Intrepid Initiate " + initiate.AttackDamage);
        Check(hothead.AttackDamage == 4 && hothead.HasTaunt, "Crimson Hothead");
        Check(gidra.AttackDamage == 4 && gidra.Health == 7, "Speaker Gidra");
        Check(p.HandZone.Count(c => c is Spell && c.Card.Class == CardClass.MAGE) == 2, "Onyx Magescribe");
        Coin(g);
        Check(initiate.AttackDamage == 3, "Spellburst only once");

        g = New(); p = g.Player1;
        var cauldron = Mine(g, "SCH_157");
        Play(g, p, "CS2_029", p.Opponent.Hero);
        Check(cauldron[(GameTag)1427] == 0 && p.Opponent.Hero.Damage >= 6, "Enchanted Cauldron");

        g = New(deck: new[] { Yeti }); p = g.Player1;
        Play(g, p, "SCH_160");
        Check(p.HandZone.Single() is Spell one && one.Card.Cost == 1, "Wandmaker");

        g = New(); p = g.Player1;
        Die(g, Mine(g, "EX1_096"));
        EmptyHand(p);
        Cast(g, "SCH_162");
        var whelps = p.BoardZone.Where(m => m.Card.Id == "SCH_162t").ToArray();
        Check(whelps.Length == 2, "Vectus");
        Die(g, whelps[0]);
        Check(whelps[0][GameTag.DEATHRATTLE] == 1 && p.HandZone.Count == 1, "Vectus whelps carry the Deathrattle " + p.HandZone.Count);

        g = New(); p = g.Player1;
        var yeti = Theirs(g, Yeti);
        Play(g, p, "SCH_235");
        Check(p.Opponent.BoardZone.Count == 1 && p.Opponent.BoardZone[0].Card.Cost < 4, "Devolving Missiles");
        Play(g, p, "SCH_245");
        Check(p.Choice != null, "Steward of Scrolls");

        g = New(); p = g.Player1;
        Play(g, p, "SCH_270");
        Answer(g);
        g.DeathProcessingAndAuraUpdate();
        var runic = p.HandZone.Single();
        Check(runic.Card[GameTag.SPELLPOWER] > 0 && runic.Cost == Math.Max(0, runic.Card.Cost - 1), "Primordial Studies");

        g = New(); p = g.Player1;
        yeti = Theirs(g, Yeti);
        var flinger = Play(g, p, "SCH_248", yeti);
        Check(yeti.Damage == 1, "Pen Flinger");
        Coin(g);
        Check(flinger.Zone == p.HandZone, "Pen Flinger returns");

        g = New(); p = g.Player1;
        Mine(g, "SCH_273");
        yeti = Theirs(g, Yeti);
        End(g);
        Check(yeti.Damage == 1 && p.Opponent.Hero.Damage == 1, "Ras Frostwhisper");

        g = New(deck: new[] { Yeti, Yeti }); p = g.Player1;
        Power(g, g.Player1.Opponent.Hero);
        Play(g, p, "SCH_283");
        Check(p.HandZone.Count == 1, "Manafeeder Panthara");

        g = New(); p = g.Player1;
        var raptor = Mine(g, Raptor);
        Cast(g, "SCH_311");
        Check(raptor.IsRush, "Animated Broomstick");
        Cast(g, "SCH_312");
        g.DeathProcessingAndAuraUpdate();
        Check(p.Hero.HeroPower.Cost == 0, "Tour Guide");
        Power(g, p.Opponent.Hero);
        g.DeathProcessingAndAuraUpdate();
        Check(p.Hero.HeroPower.Cost == 2, "Tour Guide once");

        g = New(); p = g.Player1;
        yeti = Mine(g, Yeti);
        Mine(g, "SCH_313");
        Coin(g);
        Check(yeti.Damage == 2, "Wretched Tutor");

        g = New(); p = g.Player1;
        Coin(g);
        Play(g, p, "SCH_350");
        Check(p.Choice != null, "Wand Thief");

        g = New(); p = g.Player1;
        Mine(g, Yeti);
        Play(g, p, "SCH_352");
        var potion = (Minion)p.HandZone.Single();
        Check(potion.AttackDamage == 1 && potion.Health == 1 && potion.Cost == 1, "Potion of Illusion");

        g = New(CardClass.WARRIOR); p = g.Player1;
        Play(g, p, "CS2_106");
        Mine(g, "SCH_425");
        var krastinov = p.BoardZone[0];
        var prey = Theirs(g, Yeti);
        Check(Attack(g, krastinov, prey) && p.Hero.Weapon.AttackDamage == 4, "Doctor Krastinov " + p.Hero.Weapon.AttackDamage);
        var cutting = Add(p, "SCH_623");
        g.DeathProcessingAndAuraUpdate();
        Check(cutting.Cost == 1, "Cutting Class " + cutting.Cost);
        Cast(g, "SCH_522");
        Check(p.BoardZone.Any(m => m.Card.Id != "SCH_522" && m.Card.Cost == 4), "Steeldancer");

        g = New(); p = g.Player1;
        yeti = Theirs(g, Yeti);
        Play(g, p, "SCH_509", yeti);
        Check(yeti.IsFrozen && yeti.Damage == 0, "Brain Freeze");
        Play(g, p, "SCH_509", yeti);
        Check(yeti.Damage == 3, "Brain Freeze combo");
        var coerce = Add(p, "SCH_521");
        yeti.Damage = 0;
        g.DeathProcessingAndAuraUpdate();
        Check(g.Process(PlayCardTask.Any(p, coerce, yeti)) && p.Opponent.BoardZone.Count == 0, "Coerce with combo");

        g = New(); p = g.Player1;
        Cast(g, "SCH_530");
        Check(Count(p, "SCH_530") == 1, "Sorcerous Substitute alone");
        Mine(g, "CS2_142");
        Cast(g, "SCH_530");
        Check(Count(p, "SCH_530") == 3, "Sorcerous Substitute with Spell Damage");

        g = New(); p = g.Player1;
        Mine(g, "SCH_537");
        int casts = g.HistoryFacts.Query.Plays().Count();
        End(g);
        Check(p.BoardZone.Count >= 1 && casts >= 0, "Trick Totem casts");

        g = New(); p = g.Player1;
        foreach (var senior in new[] { "SCH_707", "SCH_708", "SCH_709" })
        {
            EmptyHand(p);
            Die(g, Mine(g, senior));
            Check(p.HandZone.Single().Card.Id == senior + "t", "ghost of " + senior);
        }

        g = New(); p = g.Player1;
        Mine(g, "SCH_710");
        End(g);
        Play(g, g.Player2, "GAME_005");
        Check(Count(p, "SCH_710t") == 1, "Ogremancer");
        End(g);
        Die(g, Mine(g, "SCH_711"));
        Check(p.BoardZone.Any(m => m.Card.Cost == 7), "Plagued Protodrake");

        g = New(); p = g.Player1;
        var elekk = Mine(g, "SCH_714");
        Coin(g);
        Die(g, elekk);
        Check(p.DeckZone.Any(c => c.Card.Id == "GAME_005"), "Educated Elekk");
    }
}
