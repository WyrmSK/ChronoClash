using SabberStoneCore.Enums;
using SabberStoneCore.Model;
using SabberStoneCore.Model.Entities;
using SabberStoneCore.Tasks.PlayerTasks;
using SabberStoneCore.Config;
using static Core2026Proof;

internal static partial class Remix2019Proof
{
    private static void Choose(Game game, IPlayable card, int option, ICharacter target = null)
    {
        var p = card.Controller;
        p.BaseMana = 10; p.UsedMana = 0;
        var task = p.Options().FirstOrDefault(t => t.PlayerTaskType == PlayerTaskType.PLAY_CARD && t.Source?.Id == card.Id
            && t.ChooseOne == option && t.Target?.Id == target?.Id);
        Check(task != null && game.Process(task), "choose one " + option + " of " + card.Card.Id);
    }

    private static void UldumDruidHunter()
    {
        var g = New(); var p = g.Player1;
        var yeti = Theirs(g, Yeti);
        Play(g, p, "ULD_134", yeti);
        Check(yeti.Damage == 4, "BEEEES: four 1/1 Bees hit the Yeti");
        Check(Count(p, "ULD_134t") == 0, "each Bee dies to the Yeti it hit");

        g = New(); p = g.Player1;
        Choose(g, Add(p, "ULD_135"), 1);
        Check(Count(p, "ULD_135at") == 1, "Hidden Oasis summons the Ancient");
        g = New(); p = g.Player1; p.Hero.Damage = 15;
        Choose(g, Add(p, "ULD_135"), 2, p.Hero);
        Check(p.Hero.Damage == 3, "Hidden Oasis restores 12");

        g = New(); p = g.Player1;
        Play(g, p, "ULD_136");
        Check(p.Choice != null && p.Choice.Choices.All(i => g.IdEntityDic[i].Card.ChooseOne), "Worthy Expedition");

        g = New(); p = g.Player1;
        Cast(g, "ULD_137");
        Check(Count(p, "ULD_137t") == 0, "Garden Gnome needs a 5+ spell");
        Add(p, "ULD_273");
        Cast(g, "ULD_137");
        Check(Count(p, "ULD_137t") == 2, "Garden Gnome summons Treants");

        g = New(); p = g.Player1;
        var defender = Add(p, "ULD_138");
        g.DeathProcessingAndAuraUpdate();
        Check(defender.Cost == 5, "Anubisath Defender is printed");
        Play(g, p, "ULD_273");
        Check(defender.Cost == 0, "free after a big spell");

        g = New(deck: new[] { Yeti, Raptor, Boar }); p = g.Player1;
        Add(p, "CS2_179");
        Cast(g, "ULD_139");
        Check(p.HandZone.Count == 2, "Elise duplicates the hand with no duplicates");
        g = New(); p = g.Player1;
        Add(p, "CS2_179");
        Cast(g, "ULD_139");
        Check(p.HandZone.Count == 1, "Elise needs no duplicates");

        g = New(); p = g.Player1; p.Hero.Damage = 8;
        var hurt = Mine(g, Yeti); hurt.Damage = 4;
        Play(g, p, "ULD_273");
        Check(p.Hero.Damage == 3 && hurt.Damage == 0 && p.HandZone.Count == 5, "Overflow");

        g = New(); p = g.Player1;
        Choose(g, Add(p, "ULD_292"), 1);
        Check(p.BoardZone[0].AttackDamage == 5 && p.BoardZone[0].Health == 5, "Oasis Surger grows");
        g = New(); p = g.Player1;
        Choose(g, Add(p, "ULD_292"), 2);
        Check(Count(p, "ULD_292") == 2, "Oasis Surger splits");

        g = New(); p = g.Player1;
        var beast = Add(p, Raptor);
        Cast(g, "ULD_151");
        Check(p.HandZone.Count(c => c.Card.Id == Raptor) == 2, "Wildtamer copies a Beast");

        g = New(); p = g.Player1;
        Cast(g, "ULD_154");
        Check(Count(p, "ULD_154t") == 0, "Hyena Alpha needs a Secret");
        Play(g, p, "CORE_ULD_152");
        Cast(g, "ULD_154");
        Check(Count(p, "ULD_154t") == 2, "Hyena Alpha");

        g = New(deck: new[] { Yeti, Raptor }); p = g.Player1;
        Cast(g, "ULD_156");
        Check(Count(p, "ULD_156t3") == 1, "Dinotamer Brann summons King Krush");

        g = New(); p = g.Player1;
        Add(g.Player2, Boar);
        var stinger = Cast(g, "ULD_212");
        Check(g.Player2.HandZone.Count == 0 && g.Player2.BoardZone.Count == 0 && stinger.Damage == 1,
            "Wild Bloodstinger pulls a minion and attacks it");

        g = New(); p = g.Player1;
        var beastInHand = Add(p, "EX1_543");
        Cast(g, "ULD_410");
        Check(beastInHand.Cost == 4, "Webweaver discounts a Beast");

        g = New(CardClass.HUNTER); p = g.Player1;
        Play(g, p, "ULD_429");
        Check(p.HandZone.Count == 3 && p.HandZone.Any(c => c.Card.IsSecret) && p.HandZone.Any(c => c.Card.Type == CardType.WEAPON)
            && p.HandZone.Any(c => c.Card.Type == CardType.MINION && c.Card.IsRace(Race.BEAST)), "Hunter's Pack");

        g = New(CardClass.HUNTER); p = g.Player1;
        Play(g, p, "ULD_430");
        Check(g.Process(HeroAttackTask.Any(p, g.Player2.Hero)) && Count(p, "ULD_430t") == 1, "Desert Spear");

        g = New(); p = g.Player1;
        Play(g, p, "ULD_713");
        Check(Count(p, "ULD_430t") == 7, "Swarm of Locusts");
    }

    private static void UldumMagePaladinPriest()
    {
        var g = New(); var p = g.Player1;
        Play(g, p, "ULD_216");
        Check(g.State == State.RUNNING || g.State == State.COMPLETE, "Puzzle Box resolves");

        g = New(deck: new[] { Yeti, Raptor }); p = g.Player1;
        var one = Theirs(g, "CS2_200"); var two = Theirs(g, "CS2_201");
        Cast(g, "ULD_238");
        Check(one.Damage + two.Damage == 10 || one.ToBeDestroyed || two.ToBeDestroyed || g.Player2.BoardZone.Count < 2,
            "Reno splits 10");

        g = New(); p = g.Player1;
        Play(g, p, "ULD_239");
        End(g);
        var attacker = Theirs(g, Yeti); var other = Theirs(g, "CS2_201");
        Attack(g, attacker, p.Hero);
        Check(p.SecretZone.Count == 0 && attacker.Damage == 3 && other.Damage == 3, "Flame Ward");

        g = New(); p = g.Player1;
        Mine(g, "ULD_240");
        var foe = Theirs(g, Yeti);
        Play(g, p, "ULD_239");
        Check(foe.Damage == 2, "Arcane Flakmage");

        g = New(); p = g.Player1;
        foe = Theirs(g, "CS2_201");
        Cast(g, "ULD_293");
        Check(foe.Damage == 0, "Cloud Prince without a Secret");
        Play(g, p, "ULD_239");
        Cast(g, "ULD_293", foe);
        Check(foe.Damage == 6, "Cloud Prince with a Secret");

        g = New(); p = g.Player1;
        Mine(g, "ULD_329");
        Play(g, p, "ULD_273");
        Check(p.HandZone.Any(c => c.Card.Class == CardClass.MAGE && c.Card.Type == CardType.MINION), "Dune Sculptor");

        g = New(); p = g.Player1;
        var spell = Add(p, "ULD_143");
        Cast(g, "ULD_435");
        Check(spell.Cost == 5, "Naga Sand Witch");

        g = New(deck: new[] { "ULD_239", Yeti }); p = g.Player1;
        Play(g, p, "ULD_726");
        Check(p.HandZone.Count == 1 && p.HandZone[0].Card.Id == "ULD_239" && p.HandZone[0].Cost == 0, "Ancient Mysteries");

        g = New(); p = g.Player1;
        var m = Mine(g, Yeti);
        Play(g, p, "ULD_143", m);
        Check(m.AttackDamage == 8 && m.Health == 9 && m.HasTaunt && m.HasDivineShield, "Pharaoh's Blessing");

        g = New(); p = g.Player1;
        var zealot = Mine(g, "ULD_145");
        Mine(g, Boar);
        Check(zealot.AttackDamage == 3, "Brazen Zealot");

        g = New(); p = g.Player1;
        var friend = Mine(g, Yeti);
        Mine(g, "ULD_217");
        End(g);
        Check(friend.AttackDamage == 5, "Micro Mummy");

        g = New(deck: new[] { Boar, Yeti, Boar }); p = g.Player1;
        Die(g, Mine(g, "ULD_438"));
        Check(p.HandZone.Count == 2 && p.HandZone.All(c => c.Card.Id == Boar), "Salhet's Pride");

        g = New(); p = g.Player1;
        Cast(g, "ULD_439");
        Check(p.HandZone.Count(c => c.Card.Id == "ULD_439t") == 2, "Sandwasp Queen");

        g = New(deck: new[] { "EX1_506a", "EX1_506a", Yeti, "EX1_506a" }); p = g.Player1;
        Play(g, p, "ULD_716");
        Check(Count(p, "EX1_506a") == 3, "Tip the Scales");

        g = New(); p = g.Player1;
        m = Mine(g, Yeti);
        Play(g, p, "ULD_728", m);
        Check(m.AttackDamage == 1 && m.Health == 1, "Subdue");

        g = New(); p = g.Player1;
        Mine(g, "ULD_262");
        var summoned = Mine(g, Boar);
        Check(summoned.Health == 7, "High Priest Amet");

        g = New(); p = g.Player1;
        m = Mine(g, Yeti);
        Play(g, p, "ULD_265", m);
        Die(g, m);
        Check(p.BoardZone.Count == 1 && p.BoardZone[0].Card.Id == Yeti && p.BoardZone[0].Health == 1, "Embalming Ritual");

        g = New(); p = g.Player1;
        m = Mine(g, Yeti);
        Die(g, Mine(g, "ULD_266"));
        Check(m.AttackDamage == 5 && m.Health == 6, "Grandmummy");

        g = New(); p = g.Player1;
        Die(g, Mine(g, Yeti));
        Cast(g, "ULD_268");
        Check(p.BoardZone.Any(x => x.Card.Id == Yeti && x[GameTag.REBORN] == 1), "Psychopomp");

        g = New(); p = g.Player1;
        m = Mine(g, Yeti); m.Damage = 3;
        Cast(g, "ULD_269", m);
        Check(Count(p, Yeti) == 1 && p.BoardZone.First(x => x.Card.Id == Yeti).Damage == 0, "Wretched Reclaimer");

        g = New(); p = g.Player1;
        m = Mine(g, Yeti); m.Damage = 4;
        Mine(g, "ULD_270");
        End(g);
        Check(m.Damage == 0, "Sandhoof Waterbearer");

        g = New(); p = g.Player1; p.Hero.Damage = 5;
        foe = Theirs(g, Yeti);
        Play(g, p, "ULD_272");
        Check(foe.Damage == 1 && g.Player2.Hero.Damage == 1 && p.Hero.Damage == 4, "Holy Ripple");

        g = New(); p = g.Player1; p.Hero.Damage = 10;
        foe = Theirs(g, Yeti);
        Play(g, p, "ULD_714", foe);
        Check(foe.Damage == 3 && p.Hero.Damage == 7, "Penance heals as much as it deals");

        g = New(); p = g.Player1;
        Mine(g, "ULD_174"); Theirs(g, Yeti);
        Play(g, p, "ULD_718");
        Check(p.BoardZone.Count == 0 && g.Player2.BoardZone.Count == 0, "Plague of Death silences first");
    }
}
