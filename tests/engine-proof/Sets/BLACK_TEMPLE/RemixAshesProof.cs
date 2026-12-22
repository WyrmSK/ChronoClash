using SabberStoneCore.Enums;
using SabberStoneCore.Model;
using SabberStoneCore.Model.Entities;
using SabberStoneCore.Tasks.PlayerTasks;
using static Core2026Proof;

// Remix: Ashes of Outland proofs (--remix-ashes), on the shared remix fixture.
internal static partial class Remix2019Proof
{
    internal static void Ashes()
    {
        AshesNeutrals();
        AshesDruidHunter();
        AshesMagePaladinPriestRogue();
        AshesShamanWarlockWarrior();
        Console.WriteLine("PASS remix Ashes of Outland cards");
    }

    private static Minion Sleeper(Game g, string id) => (Minion)Play(g, g.Player1, id);

    private static void Hit(Game g, Minion target, int times = 1)
    {
        for (int i = 0; i < times; i++) Play(g, g.Player1, "EX1_277", null);
    }

    private static void AshesNeutrals()
    {
        var g = New(); var p = g.Player1;
        Die(g, Mine(g, "BT_008"));
        Check(Count(p, "BT_008t") == 1, "Rustsworn Initiate");

        g = New(); p = g.Player1;
        var murloc = Mine(g, "BT_008t");
        var friend = Mine(g, "EX1_506a");
        Cast(g, "BT_010");
        Check(friend.AttackDamage == 2 && murloc.AttackDamage == 1, "Felfin Navigator");

        g = New(); p = g.Player1;
        Mine(g, Raptor); Mine(g, Boar);
        var gore = Cast(g, "BT_126");
        Check(p.BoardZone.Count == 1, "Teron Gorefiend eats");
        Die(g, gore);
        Check(Count(p, Raptor) == 1 && Count(p, Boar) == 1 && p.BoardZone.All(m => m.AttackDamage > 1), "and resummons bigger");

        g = New(); p = g.Player1;
        Die(g, Mine(g, "BT_155"));
        Check(Count(p, "BT_155t") == 1, "Scrapyard Colossus");
        Cast(g, "BT_159");
        Check(Count(p.Opponent, "BT_159t") == 3, "Terrorguard Escapee");

        g = New(); p = g.Player1;
        var raptor = Mine(g, Raptor);
        Cast(g, "BT_160");
        Die(g, raptor);
        Check(Count(p, "BT_160t") == 1, "Rustsworn Cultist");

        g = New(); p = g.Player1;
        Mine(g, Raptor);
        Mine(g, "BT_190");
        End(g);
        Check(Count(p, "BT_190") == 2, "Replicat-o-tron");

        g = New(); p = g.Player1;
        Mine(g, "BT_255");
        var bolt = Add(p, "CS2_029"); Add(p, "CS2_025");
        Play(g, p, "GAME_005"); Play(g, p, "GAME_005");
        g.DeathProcessingAndAuraUpdate();
        Check(bolt.Cost == 1, "Kael'thas");
        Play(g, p, "GAME_005");
        g.DeathProcessingAndAuraUpdate();
        Check(bolt.Cost == 4, "Kael'thas only the third");

        g = New(); p = g.Player1;
        var yeti = Theirs(g, Yeti);
        Play(g, p, "BT_714", yeti);
        Check(yeti.IsFrozen, "Frozen Shadoweaver");

        g = New(); p = g.Player1;
        var brawler = Mine(g, "BT_715");
        var vanguard = Mine(g, "BT_716");
        Play(g, p, "EX1_400");
        Check(brawler.AttackDamage == 4 && vanguard.AttackDamage == 6, "Bonechewers");

        g = New(); p = g.Player1;
        var small = Theirs(g, Boar);
        var scorpid = Play(g, p, "BT_717", small);
        Check(p.Opponent.BoardZone.Count == 0 && ((Minion)scorpid).HasStealth, "Burrowing Scorpid");

        g = New(); p = g.Player1;
        var raider = Cast(g, "BT_720");
        Check(raider.AttackDamage == 5, "Ruststeed Raider");
        End(g);
        Check(raider.AttackDamage == 1, "for one turn");

        g = New(); p = g.Player1;
        Mine(g, "BT_721");
        End(g);
        Check(Count(p, "BT_721t") == 1 && p.BoardZone[1].Health == 2 && p.BoardZone[1].AttackDamage == 1, "Blistering Rot");

        g = New(); p = g.Player1;
        yeti = Mine(g, Yeti);
        Play(g, p, "BT_722", yeti);
        Check(yeti.HasDivineShield && yeti.Damage == 1, "Guardian Augmerchant");
        Play(g, p, "BT_723", p.BoardZone[1]);
        var other = Mine(g, Yeti);
        Play(g, p, "BT_723", other);
        Check(other[GameTag.RUSH] == 1, "Rocket Augmerchant");
        Play(g, p, "BT_724", other);
        Check(p.CurrentSpellPower == 1, "Ethereal Augmerchant");

        g = New(); p = g.Player1;
        Die(g, Mine(g, "BT_726"));
        Check(Count(p, "BT_726t") == 1, "Dragonmaw Sky Stalker");
        var soul = Mine(g, "BT_727");
        Play(g, p, "EX1_400");
        Check(p.Hero.Damage == 1 && soul.Damage == 1, "Soulbound Ashtongue");
        Die(g, Mine(g, "BT_728"));
        Check(Count(p, "BT_728t") == 1, "Disguised Wanderer");

        g = New(); p = g.Player1;
        var beast = Theirs(g, Raptor); var boar = Theirs(g, Boar); var tall = Theirs(g, Yeti);
        Play(g, p, "BT_729", beast);
        Check(p.Opponent.BoardZone.Count == 1 && tall.Damage == 0, "Waste Warden");

        g = New(); p = g.Player1;
        var orc = Cast(g, "BT_730");
        Check(orc.AttackDamage == 3, "Overconfident Orc");
        orc.Damage = 1;
        g.DeathProcessingAndAuraUpdate();
        Check(orc.AttackDamage == 1, "while unhurt");

        g = New(); p = g.Player1;
        var sporeling = Mine(g, "BT_731");
        yeti = Theirs(g, Yeti);
        sporeling.IsExhausted = false;
        Check(g.Process(MinionAttackTask.Any(p, sporeling, yeti)) && Count(p.Opponent, "BT_731") == 1, "Infectious Sporeling");

        g = New(); p = g.Player1;
        var a = Theirs(g, Yeti); var b = Theirs(g, Yeti);
        Cast(g, "BT_732");
        Check(a.Damage + b.Damage == 6 || p.Opponent.BoardZone.Count < 2, "Scavenging Shivarra");

        g = New(); p = g.Player1;
        Die(g, Mine(g, "BT_735"));
        Check(Count(p, "BT_735t") == 1, "Ashes of Al'ar");
        Pass(g);
        Check(Count(p, "BT_735") == 1, "Al'ar rises");

        g = New(); p = g.Player1;
        yeti = Theirs(g, Yeti);
        Play(g, p, "BT_737", yeti);
        Check(yeti.IsDormant, "Maiev");
        for (int i = 0; i < 4; i++) End(g);
        Check(!yeti.IsDormant, "and it wakes after two turns " + yeti[GameTag.TAG_SCRIPT_DATA_NUM_1]);

        g = New(); p = g.Player1;
        var lord = (Minion)Play(g, p, "BT_850");
        Check(lord.IsDormant && Count(p.Opponent, "BT_850t") == 3, "Magtheridon sleeps");
        Mine(g, Yeti);
        int sealId = SabberStoneCore.Actions.DormantRules.HelperIds(lord).Helper;
        foreach (var warder in p.Opponent.BoardZone.ToArray()) Die(g, warder);
        Check(g.PowerHistory.Full.OfType<SabberStoneCore.Kettle.PowerHistoryTagChange>().Where(t => t.EntityId == sealId && t.Tag == GameTag.SCORE_VALUE_2 && t.Value > 0)
            .Select(t => t.Value).SequenceEqual(new[] { 1, 2, 3 }), "his counter reads 1/3, 2/3, 3/3");
        Check(!lord.IsDormant && p.BoardZone.Count == 1, "and wakes on the third Warder");
    }

    private static void AshesDruidHunter()
    {
        var g = New(CardClass.DRUID); var p = g.Player1;
        var held = Add(p, Yeti);
        var satyr = Sleeper(g, "BT_127");
        Check(satyr.IsDormant, "Imprisoned Satyr sleeps");
        Pass(g); Pass(g);
        Check(!satyr.IsDormant && held.Cost == 0, "and discounts on waking");

        g = New(CardClass.DRUID, deck: new[] { Yeti, "CS2_025", "CS2_029" }); p = g.Player1;
        Play(g, p, "BT_128");
        Check(p.HandZone.Count == 2 && p.HandZone.All(c => c is Spell), "Fungal Fortunes");

        g = New(CardClass.DRUID); p = g.Player1;
        var yeti = Mine(g, Yeti);
        Play(g, p, "BT_129", yeti);
        Check(Count(p, Yeti) == 2 && p.BoardZone[1].HasTaunt, "Germination");

        g = New(CardClass.DRUID); p = g.Player1;
        var growth = Add(p, "BT_130");
        p.BaseMana = 5;
        Check(g.Process(PlayCardTask.Any(p, growth)) && p.BaseMana == 7 && p.UsedMana == 6, "Overgrowth " + p.BaseMana);

        g = New(CardClass.DRUID); p = g.Player1;
        var bolt = Add(p, "CS2_029");
        Cast(g, "BT_131");
        g.DeathProcessingAndAuraUpdate();
        Check(bolt.Cost == 1, "Ysiel");

        g = New(CardClass.DRUID); p = g.Player1;
        var bark = Add(p, "BT_132"); var beam = Add(p, "BT_134");
        g.DeathProcessingAndAuraUpdate();
        Check(bark.Cost == 0 && beam.Cost == 0, "free with seven crystals");
        yeti = Mine(g, Yeti);
        Play(g, p, "BT_132", yeti);
        Check(yeti.AttackDamage == 5 && yeti.Health == 8 && yeti.HasTaunt, "Ironbark");

        g = New(CardClass.DRUID); p = g.Player1;
        var hydra = Mine(g, "BT_133");
        var prey = Theirs(g, Boar);
        hydra.IsExhausted = false;
        Check(g.Process(MinionAttackTask.Any(p, hydra, prey)) && p.HandZone.Count == 1
            && p.HandZone[0].Card.Cost == 8, "Marsh Hydra");

        g = New(CardClass.DRUID); p = g.Player1;
        Add(p, "CS2_029"); Add(p, "CS2_025");
        Play(g, p, "BT_135");
        Check(Count(p, "BT_135t") == 2, "Glowfly Swarm");
        Die(g, Mine(g, "BT_136"));
        Check(p.DeckZone.Any(c => c.Card.Id == "BT_136t"), "Archspore");
        Choose(g, Add(p, "BT_136t"), 1);
        Check(Count(p, "BT_136tt") == 1, "Msshi'fn Prime");

        g = New(CardClass.HUNTER); p = g.Player1;
        Play(g, p, "BT_163");
        Check(p.Opponent.Hero.Damage == 12, "Nagrand Slam " + p.Opponent.Hero.Damage);

        g = New(CardClass.HUNTER); p = g.Player1;
        var pet = (Minion)Add(p, Raptor);
        Die(g, Mine(g, "BT_202"));
        Check(pet.AttackDamage == 4, "Helboar");

        g = New(CardClass.HUNTER); p = g.Player1;
        var guard = Mine(g, Yeti);
        Play(g, p, "BT_203");
        End(g);
        var foe = Theirs(g, Raptor);
        foe.IsExhausted = false;
        Check(g.Process(MinionAttackTask.Any(g.Player2, foe, guard)) && p.BoardZone.Count == 2
            && p.BoardZone[1].AttackDamage == 3 && p.BoardZone[1].Health == 3, "Pack Tactics");

        g = New(CardClass.HUNTER); p = g.Player1;
        pet = (Minion)Add(p, Raptor);
        Play(g, p, "BT_205", p.Opponent.Hero);
        Check(p.Opponent.Hero.Damage == 3 && pet.AttackDamage == 6, "Scrap Shot");

        g = New(CardClass.HUNTER); p = g.Player1;
        Die(g, Mine(g, "BT_210"));
        Check(p.DeckZone.Any(c => c.Card.Id == "BT_210t"), "Zixor");
        Cast(g, "BT_210t");
        Check(Count(p, "BT_210t") == 4, "Zixor Prime");

        g = New(CardClass.HUNTER); p = g.Player1;
        var felmaw = Sleeper(g, "BT_211");
        Pass(g); Pass(g);
        Check(!felmaw.IsDormant && p.Opponent.Hero.Damage == 5, "Imprisoned Felmaw");

        g = New(CardClass.HUNTER); p = g.Player1;
        var hoarder = Mine(g, "EX1_096");
        var lion = (Minion)Play(g, p, "BT_212", hoarder);
        var cards = p.HandZone.Count;
        Die(g, lion);
        Check(p.HandZone.Count == cards + 1, "Mok'Nathal Lion");

        g = New(CardClass.HUNTER, deck: new[] { Raptor, Yeti }); p = g.Player1;
        Play(g, p, "BT_213");
        Check(p.HandZone.Count == 1 && ((Minion)p.HandZone[0]).AttackDamage == 6, "Scavenger's Ingenuity");

        g = New(CardClass.HUNTER); p = g.Player1;
        Add(p, Raptor); Add(p, Boar); Add(p, Yeti);
        Cast(g, "BT_214");
        Check(p.BoardZone.Count == 3 && p.HandZone.Count == 1, "Beastmaster Leoroxx");
    }
}
