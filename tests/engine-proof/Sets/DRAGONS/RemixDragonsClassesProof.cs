using SabberStoneCore.Enums;
using SabberStoneCore.Model;
using SabberStoneCore.Model.Entities;
using SabberStoneCore.Tasks.PlayerTasks;
using static Core2026Proof;

internal static partial class Remix2019Proof
{
    // The top card of the deck is added last.
    private static IPlayable OnDeck(Controller p, string id) => Entity.FromCard(p, Cards.FromId(id), null, p.DeckZone);

    private static void DragonsDruidHunterMagePaladin()
    {
        var g = New(CardClass.DRUID); var p = g.Player1;
        Choose(g, Add(p, "DRG_311"), 1);
        Check(Count(p, "DRG_311t") == 1, "Treenforcements summons a Treant");
        var tree = p.BoardZone[0];
        Choose(g, Add(p, "DRG_311"), 2, tree);
        Check(tree.Health == 4 && tree.HasTaunt, "Treenforcements buffs a minion");
        var aero = Add(p, "DRG_314");
        g.DeathProcessingAndAuraUpdate();
        Check(aero.Cost == 3, "Aeroponics per Treant");
        Cast(g, "DRG_319");
        g.DeathProcessingAndAuraUpdate();
        Check(tree.AttackDamage == 3, "Goru buffs Treants");

        g = New(CardClass.DRUID, deck: new[] { Raptor }); p = g.Player1;
        Play(g, p, "DRG_315");
        var big = (Minion)p.DeckZone.TopCard;
        Check(big.AttackDamage == 5 && big.Cost == 3, "Embiggen");

        g = New(CardClass.DRUID, deck: new[] { Yeti }); p = g.Player1;
        Cast(g, "DRG_320");
        Check(p.DeckZone.Count(c => c.Card.Id == "DRG_320t") == 7, "Ysera shuffles seven Portals");
        Deck(p, Yeti);
        OnDeck(p, "DRG_320t");
        Pass(g);
        Check(p.BoardZone.Count(m => m.Card.IsRace(Race.DRAGON)) == 2 && p.HandZone.Count == 1, "a Portal summons a Dragon");

        g = New(CardClass.HUNTER); p = g.Player1;
        var yeti = Theirs(g, Yeti);
        Add(p, Drake);
        Play(g, p, "DRG_006", yeti);
        Check(yeti.Damage == 3 && p.Opponent.Hero.Health == 27, "Corrosive Breath with a Dragon");

        g = New(CardClass.HUNTER); p = g.Player1;
        Mine(g, Drake);
        Play(g, p, "DRG_007");
        Check(g.Process(HeroAttackTask.Any(p, p.Opponent.Hero)), "hero attacks");
        Check(p.Hero.Weapon.Damage == 0, "Stormhammer keeps Durability with a Dragon");

        g = New(CardClass.HUNTER); p = g.Player1;
        yeti = Theirs(g, Yeti); yeti.Damage = 2;
        Cast(g, "DRG_095");
        Check(yeti.Health == 1, "Veranus");

        g = New(CardClass.HUNTER, deck: new[] { "EX1_610" }); p = g.Player1;
        Mine(g, "DRG_252");
        Check(g.Process(HeroPowerTask.Any(p)), "hero power");
        Check(p.SecretZone.Count == 1, "Phase Stalker casts a Secret");

        g = New(); p = g.Player1;
        Cast(g, "DRG_102");
        Check(p.Choice != null && p.Choice.Choices.All(i => g.IdEntityDic[i].Card.IsRace(Race.DRAGON)), "Azure Explorer");

        g = New(); p = g.Player1;
        Mine(g, "DRG_104");
        for (int i = 0; i < 3; i++) Play(g, p, "CS2_025");
        Check(Count(p, "DRG_104t2") == 1, "Chenvaala");

        g = New(); p = g.Player1;
        yeti = Theirs(g, Yeti);
        Add(p, Drake);
        Play(g, p, "DRG_106", yeti);
        Check(yeti.Damage == 2 && p.Choice != null, "Arcane Breath discovers with a Dragon");

        g = New(); p = g.Player1;
        var giant = Add(p, "DRG_109");
        Play(g, p, "CS2_025");
        g.DeathProcessingAndAuraUpdate();
        Check(giant.Cost == 7, "Mana Giant");

        g = New(); p = g.Player1;
        Add(p, Drake);
        Cast(g, "DRG_270");
        Check(p.Choice != null && p.Choice.Choices.All(i => g.IdEntityDic[i].Card.Id.StartsWith("DRG_270t")), "Malygos");
        foreach (var spell in new[] { "DRG_270t1", "DRG_270t2", "DRG_270t4", "DRG_270t5", "DRG_270t7", "DRG_270t11" })
        {
            var m = New(); Theirs(m, Yeti);
            Play(m, m.Player1, spell);
        }
        g = New(); p = g.Player1;
        yeti = Theirs(g, Yeti);
        Play(g, p, "DRG_270t6", yeti);
        Check(p.Opponent.BoardZone[0].Card.Id == "DRG_270t6t", "Malygos's Polymorph");
        Play(g, p, "DRG_270t8", p.Opponent.Hero);
        Play(g, p, "DRG_270t9", p.Opponent.Hero);
        Check(p.Opponent.Hero.Health == 19 && p.Opponent.Hero.IsFrozen, "Malygos's Frostbolt and Fireball");

        g = New(); p = g.Player1;
        var left = Theirs(g, Raptor); var middle = Theirs(g, Raptor); var right = Theirs(g, Yeti);
        Play(g, p, "DRG_321", middle);
        Check(p.Opponent.BoardZone.Count < 3, "Rolling Fireball rolls on");

        g = New(); p = g.Player1;
        Add(p, Drake);
        var costly = Add(p, "CS2_032");
        Cast(g, "DRG_322");
        g.DeathProcessingAndAuraUpdate();
        Check(costly.Cost == 0, "Dragoncaster");

        g = New(CardClass.PALADIN); p = g.Player1;
        p.Hero.Damage = 10;
        Play(g, p, "DRG_226", p.Hero);
        Check(p.Hero.Damage == 2, "Amber Watcher");
        Cast(g, "DRG_229");
        Check(p.Choice != null, "Bronze Explorer");

        g = New(CardClass.PALADIN, deck: new[] { "CS2_087" }); p = g.Player1;
        Cast(g, "DRG_231");
        Check(p.HandZone.Count == 5 && p.HandZone.All(c => c.Card.Class == CardClass.PALADIN), "Lightforged Crusader");
        p.HandZone.ToList().ForEach(c => p.SetasideZone.Add(p.HandZone.Remove(c)));
        p.Hero.Damage = 5;
        Cast(g, "DRG_232");
        Check(p.Hero.Weapon?.Card.Id == "DRG_232t", "Lightforged Zealot");
        Check(g.Process(HeroAttackTask.Any(p, p.Opponent.Hero)), "hero attacks");
        Check(p.Hero.Damage == 3, "its Truesilver heals");

        g = New(CardClass.PALADIN); p = g.Player1;
        var friend = Mine(g, Yeti);
        Add(p, Drake);
        Play(g, p, "DRG_233", friend);
        Check(friend.AttackDamage == 5 && friend.Health == 7 && friend.HasDivineShield, "Sand Breath");

        g = New(CardClass.PALADIN); p = g.Player1;
        var held = (Minion)Add(p, Drake);
        var rider = Mine(g, "DRG_235");
        Die(g, rider);
        Check(held.AttackDamage == 7 && held.Health == 8, "Talritha passes her buff on");

        g = New(CardClass.PALADIN); p = g.Player1;
        p.BaseMana = 4; p.Opponent.BaseMana = 3;
        p.BaseMana = 10;
        Cast(g, "DRG_309");
        Check(p.BaseMana == 10 && p.Opponent.BaseMana == 10, "Nozdormu");
    }

    private static void DragonsPriestRogueShamanWarlockWarrior()
    {
        var g = New(CardClass.PRIEST); var p = g.Player1;
        Play(g, p, "DRG_301");
        Check(p.HandZone.Count == 1 && p.HandZone[0].Card[GameTag.MARK_OF_EVIL] == 1, "Whispers of EVIL");

        g = New(CardClass.PRIEST); p = g.Player1;
        var yeti = Mine(g, Yeti);
        Play(g, p, "DRG_302", yeti);
        Die(g, yeti);
        Check(Count(p, Yeti) == 2, "Grave Rune");

        g = New(CardClass.PRIEST); p = g.Player1;
        var foe = Theirs(g, Yeti);
        Add(p, Drake);
        var breaker = Mine(g, "DRG_304");
        Die(g, breaker);
        Check(foe.Damage == 3, "Chronobreaker");

        g = New(CardClass.PRIEST); p = g.Player1;
        Add(p.Opponent, Raptor);
        Cast(g, "DRG_306");
        var real = p.Choice.Choices.First(i => g.IdEntityDic[i].Card.Id == Raptor);
        PlayerDecisionProof.Answer(g, real);
        Check(p.HandZone.Count == 1 && p.HandZone[0].Card.Id == Raptor, "Envoy of Lazul");

        g = New(CardClass.PRIEST); p = g.Player1;
        var mine = Mine(g, Yeti); foe = Theirs(g, Yeti);
        Add(p, Drake);
        Play(g, p, "DRG_307");
        Check(mine.Damage == 0 && foe.Damage == 2, "Breath of the Infinite");

        g = New(CardClass.PRIEST); p = g.Player1;
        foe = Theirs(g, Raptor);
        var mind = Play(g, p, "DRG_308", foe);
        Die(g, (Minion)mind);
        Check(Count(p, Raptor) == 1, "Mindflayer Kaahrj");

        g = New(CardClass.ROGUE); p = g.Player1;
        Play(g, p, "DRG_028");
        Check(p.Choice != null && p.Choice.Choices.All(i => g.IdEntityDic[i].Card.Rarity == Rarity.LEGENDARY), "Dragon's Hoard");

        g = New(CardClass.ROGUE); p = g.Player1;
        var breath = Add(p, "DRG_033");
        Add(p, Drake);
        g.DeathProcessingAndAuraUpdate();
        Check(breath.Cost == 3, "Candle Breath");

        g = New(CardClass.ROGUE, deck: new[] { "EX1_096", Yeti }); p = g.Player1;
        Play(g, p, Raptor);
        var apothecary = Cast(g, "DRG_031");
        Check(p.HandZone.Any(c => c.Card.Id == "EX1_096") && apothecary[GameTag.DEATHRATTLE] == 1, "Necrium Apothecary draws");
        var cards = p.HandZone.Count;
        Die(g, apothecary);
        Check(p.HandZone.Count == cards + 1, "and has the Loot Hoarder's Deathrattle");

        g = New(CardClass.ROGUE); p = g.Player1;
        OnDeck(p, Raptor); OnDeck(p, Raptor);
        Cast(g, "DRG_034");
        Check(p.HandZone.Count(c => c.Card.Id == Raptor) == 2, "Stowaway draws the added cards");

        g = New(CardClass.ROGUE); p = g.Player1;
        Cast(g, "DRG_035");
        Check(p.HandZone.Count(c => c.Card.Id == "DRG_035t") == 2, "Bloodsail Flybooter");

        g = New(CardClass.ROGUE); p = g.Player1;
        var wax = Mine(g, "DRG_036");
        Die(g, wax);
        Check(p.DeckZone.Count(c => c.Card.Id == "DRG_036t") == 1, "Waxadred shuffles a Candle");
        Deck(p, Yeti);
        OnDeck(p, "DRG_036t");
        Pass(g);
        Check(Count(p, "DRG_036") == 1, "the Candle brings him back");

        g = New(CardClass.ROGUE); p = g.Player1;
        foe = Theirs(g, Yeti); Add(p.Opponent, Yeti);
        Play(g, p, "DRG_037", foe);
        Check(p.Opponent.BoardZone.Count == 0 && p.Opponent.HandZone.All(c => c.Card.Id != Yeti)
            && p.DeckZone.All(c => c.Card.Id != Yeti), "Flik Skyshiv");

        g = New(CardClass.SHAMAN); p = g.Player1;
        var mosh = Add(p, "DRG_096");
        Pass(g);
        Check(mosh.Card.Id != "DRG_096" && mosh.Card.Rarity == Rarity.LEGENDARY
            && ((Minion)mosh).AttackDamage == 5 && ((Minion)mosh).Health == 5, "Bandersmosh shifts");
        var was = mosh.Card.Id;
        Pass(g);
        Check(mosh.Card.Rarity == Rarity.LEGENDARY && ((Minion)mosh).Health == 5, "and shifts again from " + was);

        g = New(CardClass.SHAMAN); p = g.Player1;
        yeti = Mine(g, Yeti);
        var tempest = Cast(g, "DRG_216");
        Play(g, p, "DRG_215");
        Check(yeti.AttackDamage == 5 && tempest.AttackDamage == 3 && p.OverloadOwed == 1, "Storm's Wrath and Surging Tempest");

        g = New(CardClass.SHAMAN); p = g.Player1;
        var a = Theirs(g, Yeti); var b = Theirs(g, Yeti); var c = Theirs(g, Yeti);
        Add(p, Drake);
        Play(g, p, "DRG_219", b);
        Check(a.Damage == 4 && b.Damage == 4 && c.Damage == 4, "Lightning Breath");

        g = New(CardClass.SHAMAN); p = g.Player1;
        Play(g, p, "DRG_223");
        Check(p.Opponent.Hero.Health == 30, "Cumulo-Maximus needs Overload");
        Play(g, p, "DRG_215");
        Play(g, p, "DRG_223", p.Opponent.Hero);
        Check(p.Opponent.Hero.Health == 25, "Cumulo-Maximus");

        g = New(CardClass.SHAMAN); p = g.Player1;
        Cast(g, "DRG_224");
        Check(Count(p, "DRG_224t") == 2, "Nithogg's Eggs");
        Pass(g);
        Check(Count(p, "DRG_224t2") == 2, "the Eggs hatch");

        g = New(CardClass.WARLOCK); p = g.Player1;
        yeti = Theirs(g, Yeti);
        Add(p, Drake);
        var wing = Cast(g, "DRG_201");
        Check(yeti.Damage == 3 && p.Hero.Health == 27 && wing.Damage == 0, "Crazed Netherwing");

        g = New(CardClass.WARLOCK); p = g.Player1;
        yeti = Theirs(g, Yeti);
        Add(p, Raptor); Add(p, Raptor);
        Play(g, p, "DRG_204");
        Check(yeti.Damage == 3, "Dark Skies");

        g = New(CardClass.WARLOCK); p = g.Player1;
        p.Hero.Damage = 10; yeti = Theirs(g, Yeti);
        Add(p, Drake);
        Play(g, p, "DRG_205", yeti);
        Check(yeti.Damage == 4 && p.Hero.Damage == 6, "Nether Breath");

        g = New(CardClass.WARLOCK); p = g.Player1;
        yeti = Theirs(g, Yeti);
        Play(g, p, "DRG_206");
        Check(yeti.Damage == 1 && p.Hero.Damage == 1 && p.Opponent.Hero.Damage == 1, "Rain of Fire");

        g = New(CardClass.WARLOCK); p = g.Player1;
        Add(p, Raptor); Add(p, Raptor); Add(p, Raptor);
        Cast(g, "DRG_207");
        var demon = p.BoardZone.Single(m => m.Card.Id == "DRG_207t");
        Check(demon.AttackDamage == 3 && demon.Health == 3 && demon.HasTaunt, "Abyssal Summoner");

        g = New(CardClass.WARLOCK); p = g.Player1;
        Cast(g, "DRG_208");
        Check(p.HandZone.Capacity == 12 && p.HandZone.Count == 4, "Valdris");
        for (int i = 0; i < 8; i++) Add(p, Yeti);
        Check(p.HandZone.Count == 12, "Valdris holds twelve cards");

        g = New(CardClass.WARLOCK); p = g.Player1;
        Mine(g, "DRG_209");
        Play(g, p, "DRG_206");
        Check(Count(p, "DRG_209t") == 1, "Zzeraku");

        g = New(CardClass.WARRIOR); p = g.Player1;
        Cast(g, "DRG_020");
        Check(p.HandZone.Count == 1 && p.Hero.Armor == 3, "EVIL Quartermaster");

        g = New(CardClass.WARRIOR); p = g.Player1;
        var first = Theirs(g, Yeti); var second = Theirs(g, Raptor);
        Play(g, p, "DRG_022", first);
        Check(first.Damage == 3 && second.Zone.Type != Zone.PLAY, "Ramming Speed");

        g = New(CardClass.WARRIOR); p = g.Player1;
        Mine(g, "DRG_023");
        Cast(g, Deckhand);
        Check(p.Opponent.Hero.Health == 28, "Skybarge");

        g = New(CardClass.WARRIOR, deck: new[] { Deckhand, Yeti }); p = g.Player1;
        Play(g, p, "DRG_025");
        Check(g.Process(HeroAttackTask.Any(p, p.Opponent.Hero)), "hero attacks");
        Check(p.HandZone.Any(x => x.Card.Id == Deckhand), "Ancharrr");

        g = New(CardClass.WARRIOR); p = g.Player1;
        Mine(g, Raptor); Theirs(g, Raptor);
        var wingDeath = Cast(g, "DRG_026");
        Check(p.BoardZone.Count == 1 && p.Opponent.BoardZone.Count == 0 && wingDeath.Damage == 6, "Deathwing");

        g = New(CardClass.WARRIOR); p = g.Player1;
        yeti = Theirs(g, Yeti);
        Add(p, Drake);
        Play(g, p, "DRG_500", yeti);
        Check(yeti.Zone.Type != Zone.PLAY && p.Hero.Armor == 5, "Molten Breath");
    }
}
