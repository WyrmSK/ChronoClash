using SabberStoneCore.Enums;
using SabberStoneCore.Model;
using SabberStoneCore.Model.Entities;
using SabberStoneCore.Tasks.PlayerTasks;
using static Core2026Proof;

internal static partial class Remix2019Proof
{
    private static void AshesShamanWarlockWarrior()
    {
        var g = New(CardClass.SHAMAN); var p = g.Player1;
        var yeti = Theirs(g, Yeti);
        Mine(g, "BT_733");
        Play(g, p, "BT_100", yeti);
        Check(yeti.ToBeDestroyed || yeti.Zone != p.Opponent.BoardZone, "Mo'arg doubles spells on minions");
        Check(p.BoardZone.Count == 2 && p.BoardZone[1].Card.Cost == 3, "Serpentshrine Portal");

        g = New(CardClass.SHAMAN); p = g.Player1;
        yeti = Mine(g, Yeti);
        Play(g, p, "BT_101");
        Die(g, yeti);
        Check(Count(p, Yeti) == 1, "Vivid Spores");

        g = New(CardClass.SHAMAN); p = g.Player1;
        Mine(g, Raptor);
        Play(g, p, "BT_102");
        Check(g.Process(HeroAttackTask.Any(p, p.Opponent.Hero)) && p.BoardZone[0].Card.Cost == 3, "Boggspine Knuckles");

        g = New(CardClass.SHAMAN); p = g.Player1;
        Mine(g, Raptor); 
        Cast(g, "BT_106");
        Check(p.BoardZone[0].Card.Cost == 3, "Bogstrok Clacker");

        g = New(CardClass.SHAMAN, deck: new[] { "CS2_029", Yeti }); p = g.Player1;
        Die(g, Mine(g, "BT_109"));
        Check(p.DeckZone.Any(c => c.Card.Id == "BT_109t"), "Lady Vashj");
        Cast(g, "BT_109t");
        Check(p.HandZone.Single().Card.Id == "CS2_029" && p.HandZone[0].Cost == 1, "Vashj Prime");

        g = New(CardClass.SHAMAN); p = g.Player1;
        var torrent = Add(p, "BT_110"); var rumbler = "BT_114";
        yeti = Mine(g, Yeti);
        Play(g, p, "GAME_005");
        Pass(g);
        g.DeathProcessingAndAuraUpdate();
        Check(torrent.Cost == 1, "Torrent " + torrent.Cost);
        Cast(g, rumbler);
        Check(yeti.Damage == 2, "Shattered Rumbler");
        Cast(g, "BT_115");
        Check(p.Choice != null, "Marshspawn");

        g = New(CardClass.SHAMAN); p = g.Player1;
        var totem = Mine(g, "NEW1_009");
        Play(g, p, "BT_113", totem);
        Check(Count(p, "NEW1_009") == 2 && totem.AttackDamage == 2, "Totemic Reflection");

        g = New(CardClass.SHAMAN); p = g.Player1;
        Theirs(g, Boar); var middle = Theirs(g, Boar); Theirs(g, Boar);
        Play(g, p, "BT_230", middle);
        Check(p.Opponent.BoardZone.Count <= 1, "The Lurker Below " + p.Opponent.BoardZone.Count);

        g = New(CardClass.WARLOCK); p = g.Player1;
        var a = Theirs(g, Yeti); Theirs(g, Yeti);
        Play(g, p, "BT_196", a);
        Check(p.Opponent.BoardZone.Count == 1, "Keli'dan");
        g = New(CardClass.WARLOCK, deck: new[] { "BT_196" }); p = g.Player1;
        Theirs(g, Yeti); Theirs(g, Yeti);
        Play(g, p, "CS2_023");
        var keli = p.HandZone.Single(c => c.Card.Id == "BT_196");
        Check(g.Process(PlayCardTask.Any(p, keli, p.Opponent.BoardZone[0])) && p.Opponent.BoardZone.Count == 0 && p.BoardZone.Any(m => m.Card.Id == "BT_196"),
            "Keli'dan just drawn");

        g = New(CardClass.WARLOCK); p = g.Player1;
        yeti = Theirs(g, Yeti); var mine = Mine(g, Yeti);
        Play(g, p, "BT_199", yeti);
        Check(yeti.Damage == 3 && mine.Damage == 3, "Unstable Felbolt");

        g = New(CardClass.WARLOCK, deck: new[] { Yeti, Yeti, Yeti, Yeti, Yeti, Yeti }); p = g.Player1;
        Play(g, p, "BT_300");
        Check(p.HandZone.Count == 3, "Hand of Gul'dan");
        EmptyHand(p);
        var hand = Add(p, "BT_300");
        Play(g, p, "BT_301");
        Check(hand.Zone != p.HandZone && p.HandZone.Count == 3, "Nightshade Matron discards it, and it draws");

        g = New(CardClass.WARLOCK, deck: new[] { Yeti }); p = g.Player1;
        for (int i = 0; i < 7; i++) Add(p, "CS2_029");
        Play(g, p, "BT_302");
        Check(p.HandZone.Single(c => c.Card.Id == Yeti).Cost == 0, "The Dark Portal");

        g = New(CardClass.WARLOCK); p = g.Player1;
        Die(g, Mine(g, "BT_304"));
        Check(Count(p, "BT_304t") == 1, "Enhanced Dreadlord");

        g = New(CardClass.WARLOCK); p = g.Player1;
        var held = (Minion)Add(p, Yeti);
        var imp = Sleeper(g, "BT_305");
        Pass(g); Pass(g);
        Check(!imp.IsDormant && held.AttackDamage == 6, "Imprisoned Scrap Imp");

        g = New(CardClass.WARLOCK); p = g.Player1;
        Add(p, "CS2_029"); Add(p, Yeti);
        Play(g, p, "BT_306");
        Check(p.HandZone.Count == 2 && p.HandZone.All(c => c is Minion && c.Card.IsRace(Race.DEMON)
            && ((Minion)c).AttackDamage == c.Card.ATK + 2), "Shadow Council");

        g = New(CardClass.WARLOCK); p = g.Player1;
        Play(g, p, "EX1_308", p.Hero);
        var glare = Add(p, "BT_307");
        int used = p.UsedMana;
        Check(g.Process(PlayCardTask.Any(p, glare)) && p.UsedMana == used + 3 - 3, "Darkglare " + used + " " + p.UsedMana);

        g = New(CardClass.WARLOCK); p = g.Player1;
        var demon = Add(p, "CS2_065");
        Mine(g, "BT_309");
        g.DeathProcessingAndAuraUpdate();
        Check(demon.Cost == 0, "Kanrethad");
        Die(g, p.BoardZone[0]);
        Check(p.DeckZone.Any(c => c.Card.Id == "BT_309t"), "Kanrethad shuffles");
        Die(g, Mine(g, "CS2_065"));
        Cast(g, "BT_309t");
        Check(Count(p, "CS2_065") == 1, "Kanrethad Prime");

        g = New(CardClass.WARRIOR); p = g.Player1;
        yeti = Mine(g, Yeti); var boar = Theirs(g, Boar);
        Play(g, p, "BT_117");
        Check(yeti.Damage == 1 && p.Opponent.BoardZone.Count == 0, "Bladestorm");

        g = New(CardClass.WARRIOR); p = g.Player1;
        var ganarg = Sleeper(g, "BT_121");
        Pass(g); Pass(g);
        Check(!ganarg.IsDormant && p.Hero.Weapon?.AttackDamage == 3, "Imprisoned Gan'arg");

        g = New(CardClass.WARRIOR); p = g.Player1;
        Die(g, Mine(g, "BT_123"));
        Check(p.DeckZone.Any(c => c.Card.Id == "BT_123t"), "Kargath");
        var prime = Mine(g, "BT_123t");
        var prey = Theirs(g, Yeti);
        Check(Attack(g, prime, prey) && p.Hero.Armor == 10, "Kargath Prime");

        g = New(CardClass.WARRIOR, deck: new[] { "CS2_106", Yeti }); p = g.Player1;
        Play(g, p, "BT_124");
        Check(p.HandZone.Single() is Weapon axe && axe.AttackDamage == 4 && axe.Durability == 3, "Corsair Cache");

        g = New(CardClass.WARRIOR); p = g.Player1;
        var brute = Add(p, "BT_138");
        yeti = Mine(g, Yeti);
        var raider = Cast(g, "BT_140");
        Check(raider.AttackDamage == 3 && !raider.IsRush, "Bonechewer Raider with nothing hurt");
        yeti.Damage = 1;
        g.DeathProcessingAndAuraUpdate();
        Check(brute.Cost == 6, "Bloodboil Brute");
        raider = Cast(g, "BT_140");
        Check(raider.AttackDamage == 4 && raider.IsRush, "Bonechewer Raider");
        Play(g, p, "BT_233", yeti);
        Check(yeti.Damage == 3 && p.Hero.Armor == 2, "Sword and Board");
        Die(g, Mine(g, "BT_249"));
        Check(p.Hero.Armor == 6, "Scrap Golem");
    }
}
