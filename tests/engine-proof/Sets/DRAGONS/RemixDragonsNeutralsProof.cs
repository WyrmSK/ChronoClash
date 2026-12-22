using SabberStoneCore.Enums;
using SabberStoneCore.Model;
using SabberStoneCore.Model.Entities;
using SabberStoneCore.Tasks.PlayerTasks;
using static Core2026Proof;

internal static partial class Remix2019Proof
{
    private const string Drake = "EX1_284";    // Azure Drake, a 4/5 Dragon
    private const string Mech = "GVG_096";     // Piloted Shredder
    private const string Deckhand = "CS2_146"; // Pirate

    private static void DragonsNeutrals()
    {
        var g = New(); var p = g.Player1;
        var held = (Minion)Add(p, Drake);
        var fish = Mine(g, "DRG_049");
        Die(g, fish);
        Check(held.AttackDamage == 6 && held.Health == 7, "Tasty Flyfish");

        g = New(); p = g.Player1;
        Add(p, "DRG_056");
        Play(g, p, Deckhand);
        Check(Count(p, "DRG_056") == 1 && p.HandZone.Count == 0, "Parachute Brigand jumps in after a Pirate");

        g = New(); p = g.Player1;
        var balloon = Mine(g, "DRG_057");
        Pass(g);
        Check(balloon.Health == 3, "Hot Air Balloon");

        g = New(); p = g.Player1;
        var commander = Cast(g, "DRG_058");
        Add(p, Drake); Add(p, Drake);
        g.DeathProcessingAndAuraUpdate();
        Check(commander.AttackDamage == 6, "Wing Commander");

        g = New(); p = g.Player1;
        var tech = Cast(g, "DRG_059");
        Check(tech.AttackDamage == 3 && !tech.IsRush, "Goboglide Tech alone");
        Mine(g, Mech);
        var second = Cast(g, "DRG_059");
        Check(second.AttackDamage == 4 && second.Health == 4 && second.IsRush, "Goboglide Tech with a Mech");

        g = New(); p = g.Player1;
        Add(p.Opponent, Yeti); Add(p.Opponent, Yeti);
        Check(Cast(g, "DRG_060").AttackDamage == 3, "Fire Hawk");

        g = New(deck: new[] { Yeti, Raptor }); p = g.Player1;
        Cast(g, "DRG_062");
        Check(p.DeckZone.Count == 2 && p.DeckZone.All(c => c.Card.Class == CardClass.MAGE), "Wyrmrest Purifier");

        g = New(); p = g.Player1;
        Theirs(g, Drake);
        var poacher = Cast(g, "DRG_063");
        Check(poacher.AttackDamage == 8 && poacher.IsRush, "Dragonmaw Poacher");

        g = New(); p = g.Player1;
        Cast(g, "DRG_064");
        Check(p.Opponent.BoardZone.Count == 3 && p.Opponent.BoardZone.All(m => m.Card.Cost == 1), "Zul'Drak Ritualist");

        g = New(); p = g.Player1;
        var yeti = Theirs(g, Yeti);
        Cast(g, "DRG_067");
        Check(yeti.Damage == 3, "Troll Batrider");

        g = New(); p = g.Player1;
        var cold = Mine(g, Yeti);
        cold.IsFrozen = true;
        Cast(g, "DRG_068");
        Check(!cold.IsFrozen, "Living Dragonbreath thaws");
        cold.IsFrozen = true;
        Check(!cold.IsFrozen, "and keeps your minions unfrozen");

        g = New(); p = g.Player1;
        var drake = Mine(g, Drake);
        Play(g, p, "DRG_070", drake);
        Check(p.HandZone.Count == 1 && p.HandZone[0].Card.Id == Drake, "Dragon Breeder");

        g = New(); p = g.Player1;
        var bird = Mine(g, "DRG_071");
        Die(g, bird);
        Check(p.Opponent.DeckZone.Count(c => c.Card.Id == "DRG_071t") == 2, "Bad Luck Albatross");

        g = New(); p = g.Player1;
        Add(p, Drake);
        Cast(g, "DRG_072");
        Check(p.BoardZone.Count == 3 && p.BoardZone.Count(m => m.Card.IsRace(Race.MURLOC)) == 3, "Skyfin");

        g = New(); p = g.Player1;
        var shredder = Mine(g, Mech);
        Cast(g, "DRG_074");
        Check(shredder.HasStealth, "Camouflaged Dirigible");
        Pass(g);
        Check(!shredder.HasStealth, "until your next turn");

        g = New(); p = g.Player1;
        Cast(g, "DRG_075");
        Check(p.HandZone.Count == 2 && p.HandZone.All(c => c is Spell && c.Cost == 1
            && c.Card.Class == CardClass.MAGE), "Cobalt Spellkin");

        g = New(); p = g.Player1;
        var doomed = Mine(g, Raptor);
        Play(g, p, "DRG_076", doomed);
        Check(Count(p, "DRG_076") == 2 && Count(p, Raptor) == 0, "Faceless Corruptor");

        g = New(deck: new[] { Drake }); p = g.Player1;
        Deck(p.Opponent, Yeti);
        Cast(g, "DRG_077");
        Check(Count(p, Drake) == 1 && p.Opponent.BoardZone.Count == 0 && p.Opponent.HandZone.Any(c => c.Card.Id == Yeti),
            "Utgarde Grapplesniper");

        g = New(); p = g.Player1;
        Mine(g, "DRG_078"); Theirs(g, Yeti);
        Pass(g);
        Check(p.Opponent.BoardZone.Count == 0 && p.BoardZone.Count == 0, "Depth Charge");

        g = New(); p = g.Player1;
        Play(g, p, "DRG_081");
        Check(p.Opponent.Hero.Health == 30, "Scalerider needs a Dragon");
        Add(p, Drake);
        Play(g, p, "DRG_081", p.Opponent.Hero);
        Check(p.Opponent.Hero.Health == 28, "Scalerider");

        g = New(); p = g.Player1;
        Play(g, p, "CS2_106");
        p.Hero.RemoveWeapon();
        Cast(g, "DRG_055");
        Check(p.Hero.Weapon?.Card.Id == "CS2_106", "Hoard Pillager");

        g = New(deck: new[] { Raptor }); p = g.Player1;
        Deck(p.Opponent, "CS2_186");
        Cast(g, "DRG_084");
        Check(p.HandZone[0].Cost == 7 && p.Opponent.HandZone.Single(c => c.Card.Id == "CS2_186").Cost == 2,
            "Tentacled Menace swaps Costs " + string.Join(",", p.HandZone.Select(c => c.Card.Id + ":" + c.Cost)) + " | " + string.Join(",", p.Opponent.HandZone.Select(c => c.Card.Id + ":" + c.Cost)));

        g = New(); p = g.Player1;
        var egg = Cast(g, "DRG_086");
        Check(p.Choice != null && p.Choice.Choices.All(i => g.IdEntityDic[i].Card.IsRace(Race.DRAGON)), "Chromatic Egg");
        var hatch = g.IdEntityDic[p.Choice.Choices[0]].Card.Id;
        PlayerDecisionProof.Answer(g, p.Choice.Choices[0]);
        Die(g, egg);
        Check(Count(p, hatch) == 1, "the Egg hatches the chosen Dragon");

        g = New(); p = g.Player1;
        var raven = Mine(g, "DRG_088");
        Mine(g, "DRG_088");
        g.DeathProcessingAndAuraUpdate();
        Check(raven.AttackDamage == 6, "Dread Raven");

        g = New(); p = g.Player1;
        Cast(g, "DRG_091");
        End(g);
        Check(Count(p, "DRG_091t") == 6, "Shu'ma");

        g = New(deck: new[] { Yeti }); p = g.Player1;
        Mine(g, "DRG_092");
        Pass(g);
        Check(p.HandZone.Count == 1 && p.HandZone[0].Card.Rarity == Rarity.LEGENDARY, "Transmogrifier");

        g = New(); p = g.Player1;
        var first = Theirs(g, Yeti); var other = Theirs(g, Yeti);
        Cast(g, "DRG_213");
        Check(first.Damage == 4 && other.Damage == 4, "Twin Tyrant");

        g = New(deck: new[] { Drake, Yeti }); p = g.Player1;
        Cast(g, "DRG_257");
        Check(p.DeckZone.Single(c => c.Card.Id == Drake).Cost == 3, "Frizz Kindleroost");

        g = New(); p = g.Player1;
        var copied = Mine(g, Raptor);
        Deck(p);
        Play(g, p, "DRG_402", copied);
        Check(Count(p, Raptor) == 2 && p.HandZone.Count(c => c.Card.Id == Raptor) == 1
            && p.DeckZone.Count(c => c.Card.Id == Raptor) == 1, "Sathrovarr");

        g = New(deck: new[] { Yeti, Raptor }); p = g.Player1;
        Cast(g, "DRG_089");
        Check(p.HandZone.Count == 2 && p.HandZone.All(c => c.Card.IsRace(Race.DRAGON) && c.Cost == 0), "Alexstrasza");
    }
}
