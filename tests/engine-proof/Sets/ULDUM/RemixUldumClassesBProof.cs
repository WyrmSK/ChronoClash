using SabberStoneCore.Enums;
using SabberStoneCore.Model;
using SabberStoneCore.Model.Entities;
using SabberStoneCore.Tasks.PlayerTasks;
using static Core2026Proof;

internal static partial class Remix2019Proof
{
    private static void Pick(Game game) =>
        Check(game.Process(ChooseTask.Pick(game.Player1, game.Player1.Choice.Choices[0])), "a choice resolves");

    private static void UldumRogueShaman()
    {
        var g = New(CardClass.ROGUE); var p = g.Player1;
        Cast(g, "ULD_186");
        Check(p.HandZone.Count == 1 && p.HandZone[0].Card[GameTag.REBORN] == 1, "Pharaoh Cat adds a Reborn minion");

        g = New(CardClass.ROGUE); p = g.Player1;
        Cast(g, "ULD_231");
        Play(g, p, "EX1_134", p.Opponent.Hero);
        Check(p.HandZone.Count == 1 && p.HandZone[0].Card[GameTag.COMBO] == 1, "Whirlkick Master");

        g = New(CardClass.ROGUE); p = g.Player1;
        Play(g, p, "ULD_285");
        Check(p.Hero.Weapon.AttackDamage == 2, "Hooked Scimitar without Combo");
        g = New(CardClass.ROGUE); p = g.Player1;
        Play(g, p, "CS2_072", Theirs(g, Yeti));
        Play(g, p, "ULD_285");
        Check(p.Hero.Weapon.AttackDamage == 4, "Hooked Scimitar with Combo");

        g = New(CardClass.ROGUE); p = g.Player1;
        Play(g, p, "ULD_286", Theirs(g, Yeti));
        Check(p.DeckZone.Count(c => c.Card.Id == "ULD_286t") == 3, "Shadow of Death shuffles three Shadows");
        Deck(p, "CS2_182");
        var shadow = Entity.FromCard(p, Cards.FromId("ULD_286t"), new EntityData {
            { GameTag.TAG_SCRIPT_DATA_NUM_1, Cards.FromId(Raptor).AssetId } }, p.DeckZone);
        Check(p.DeckZone.TopCard == shadow, "the Shadow is on top");
        Pass(g);
        Check(Count(p, Raptor) == 1 && p.HandZone.Count == 1, "a drawn Shadow summons the copy and draws again");

        g = New(CardClass.ROGUE); p = g.Player1;
        var egg = (Minion)Add(p, "ULD_174");
        var plain = (Minion)Add(p, Yeti);
        Cast(g, "ULD_288");
        Check(egg.Cost == 1 && egg.AttackDamage == 1 && egg.Health == 1 && plain.AttackDamage == 4, "Anka");

        g = New(CardClass.ROGUE); p = g.Player1;
        Cast(g, "ULD_327");
        Check(p.HandZone.Count == 1 && p.HandZone[0].Card.Class != CardClass.ROGUE
            && p.HandZone[0].Card.Class != CardClass.NEUTRAL, "Bazaar Mugger");
        g = New(CardClass.ROGUE); p = g.Player1;
        Play(g, p, "ULD_328");
        Check(p.HandZone.Count == 2 && p.HandZone.All(c => c is Spell && c.Card.Class != CardClass.ROGUE), "Clever Disguise");

        g = New(CardClass.ROGUE); p = g.Player1;
        Play(g, p, "ULD_715");
        Check(p.Hero.Weapon?.Poisonous == true && p.Opponent.Hero.Weapon?.Poisonous == true, "Plague of Madness");

        g = New(CardClass.SHAMAN); p = g.Player1;
        var foe = Theirs(g, Yeti);
        Cast(g, "ULD_158");
        Check(foe.Damage == 1 && p.OverloadOwed == 1, "Sandstorm Elemental");

        g = New(CardClass.SHAMAN); p = g.Player1;
        var mogu = Add(p, "ULD_169");
        Mine(g, Yeti); Theirs(g, Yeti);
        g.DeathProcessingAndAuraUpdate();
        Check(mogu.Cost == 7, "Mogu Fleshshaper costs less per minion");

        g = New(CardClass.SHAMAN); p = g.Player1;
        Play(g, p, "ULD_170");
        Check(p.Opponent.Hero.Health == 30, "Weaponized Wasp needs a Lackey");
        Mine(g, "DAL_614");
        Play(g, p, "ULD_170", p.Opponent.Hero);
        Check(p.Opponent.Hero.Health == 27, "Weaponized Wasp deals 3 with a Lackey");

        g = New(CardClass.SHAMAN); p = g.Player1;
        var totem = Mine(g, "CS2_050");
        Play(g, p, "ULD_171");
        Check(totem.AttackDamage == 3, "Totemic Surge");
        Play(g, p, "ULD_413");
        Check(Count(p, "CS2_050") == 2, "Splitting Axe copies the Totems");

        g = New(CardClass.SHAMAN); p = g.Player1;
        Mine(g, Yeti); Theirs(g, Yeti);
        Play(g, p, "ULD_172");
        Check(p.BoardZone.Concat(p.Opponent.BoardZone).All(m => m.Card.IsRace(Race.MURLOC))
            && p.BoardZone.Count == 1 && p.Opponent.BoardZone.Count == 1, "Plague of Murlocs");

        g = New(CardClass.SHAMAN); p = g.Player1;
        var friend = Mine(g, Yeti);
        var vessina = Cast(g, "ULD_173");
        Check(friend.AttackDamage == 4, "Vessina waits for Overload");
        Cast(g, "ULD_158");
        Check(friend.AttackDamage == 6 && vessina.AttackDamage == 2, "Vessina buffs the others while Overloaded");

        g = New(CardClass.SHAMAN); p = g.Player1;
        Mine(g, Yeti); Theirs(g, "CS2_186");
        Play(g, p, "ULD_181");
        Check(p.BoardZone.Count == 0 && p.Opponent.BoardZone.Count == 0, "Earthquake deals 5 and then 2");
        // remix 9.21: it threw in a game without history (the spell damage audit's fixture).
        var bare = HistoryFactsProof.Fixture(history: false); var bp = bare.CurrentPlayer;
        Summon(bp, "CS2_182"); Summon(bp.Opponent, "CS2_186");
        Play(bare, bp, "ULD_181");
        Check(bp.BoardZone.Count == 0 && bp.Opponent.BoardZone.Count == 0, "Earthquake resolves in a game without history");

        g = New(CardClass.SHAMAN); p = g.Player1;
        Mine(g, "ULD_276");
        End(g);
        Check(p.HandZone.Count == 1 && p.HandZone[0].Card[GameTag.MARK_OF_EVIL] == 1, "EVIL Totem adds a Lackey");
    }

    private static void UldumWarlockWarrior()
    {
        var g = New(CardClass.WARLOCK); var p = g.Player1;
        Play(g, p, "ULD_160");
        Check(p.Choice != null && p.Choice.Choices.All(i => g.IdEntityDic[i].Card[GameTag.MARK_OF_EVIL] == 1),
            "Sinister Deal offers Lackeys");
        Pick(g);
        Check(p.HandZone.Count == 1, "Sinister Deal adds the Lackey");

        g = New(CardClass.WARLOCK); p = g.Player1;
        var thrasher = Mine(g, "ULD_161");
        Pass(g);
        Check(g.Process(MinionAttackTask.Any(p, thrasher, p.Opponent.Hero)), "Thrasher attacks");
        Check(p.Hero.Health == 27, "Neferset Thrasher hurts its own hero");

        g = New(CardClass.WARLOCK); p = g.Player1;
        var lackey = Mine(g, "DAL_614");
        Play(g, p, "ULD_162", lackey);
        Check(Count(p, "ULD_162t") == 1 && Count(p, "DAL_614") == 0, "EVIL Recruiter");

        g = New(CardClass.WARLOCK); p = g.Player1;
        Add(p, Raptor); Add(p, "CS2_186");
        var merchant = Cast(g, "ULD_163");
        Check(p.HandZone.Count == 1 && p.HandZone[0].Card.Id == Raptor, "Expired Merchant discards the highest");
        Die(g, merchant);
        Check(p.HandZone.Count(c => c.Card.Id == "CS2_186") == 2, "and returns two copies");

        g = New(CardClass.WARLOCK); p = g.Player1;
        var held = (Minion)Add(p, "DAL_614");
        Cast(g, "ULD_168");
        g.DeathProcessingAndAuraUpdate();
        var later = Mine(g, "DAL_613");
        g.DeathProcessingAndAuraUpdate();
        Check(held.AttackDamage == 4 && held.Health == 4 && later.AttackDamage == 4 && later.Health == 4,
            "Tekahn makes Lackeys 4/4");

        g = New(CardClass.WARLOCK); p = g.Player1;
        Play(g, p, "ULD_324", Theirs(g, Yeti));
        Check(p.Opponent.BoardZone.Count == 0 && p.DeckZone.Count(c => c.Card.Id == "ULD_324t") == 3, "Impbalming");

        g = New(CardClass.WARLOCK); p = g.Player1;
        Mine(g, Raptor); Mine(g, Raptor);
        Theirs(g, Yeti); Theirs(g, Yeti); Theirs(g, Yeti);
        Play(g, p, "ULD_717");
        Check(p.BoardZone.Count == 0 && p.Opponent.BoardZone.Count == 1, "Plague of Flames");

        g = New(CardClass.WARRIOR); p = g.Player1;
        Cast(g, "ULD_195");
        Check(p.Choice != null && p.Choice.Choices.All(i => g.IdEntityDic[i].Card[GameTag.TAUNT] == 1), "Frightened Flunky");

        g = New(CardClass.WARRIOR); p = g.Player1;
        Cast(g, "ULD_253");
        Check(Count(p, "ULD_253") == 2, "Tomb Warden");

        g = New(CardClass.WARRIOR); p = g.Player1;
        var guard = (Minion)Add(p, "CS2_187");
        var other = (Minion)Add(p, Yeti);
        Play(g, p, "ULD_256");
        Check(guard.AttackDamage == 7 && other.AttackDamage == 4, "Into the Fray");
        Mine(g, "ULD_258");
        End(g);
        Check(guard.AttackDamage == 9 && guard.Health == 8, "Armagedillo");

        g = New(CardClass.WARRIOR); p = g.Player1;
        var hurt = Mine(g, Yeti); hurt.Damage = 2;
        Theirs(g, Yeti);
        Play(g, p, "ULD_707");
        Check(p.BoardZone.Count == 0 && p.Opponent.BoardZone.Count == 1, "Plague of Wrath");

        g = New(CardClass.WARRIOR); p = g.Player1;
        Mine(g, "ULD_709");
        Play(g, p, "CS2_106");
        Check(g.Process(HeroAttackTask.Any(p, p.Opponent.Hero)), "hero attacks");
        Check(p.Hero.Armor == 5, "Armored Goon");

        g = New(CardClass.WARRIOR); p = g.Player1;
        var wounded = Mine(g, Yeti); wounded.Damage = 2;
        Play(g, p, "ULD_720", wounded);
        Check(Count(p, Yeti) == 2 && p.BoardZone.Count(m => m.Card.Id == Yeti && m.Damage == 2) == 2, "Bloodsworn Mercenary");

        g = New(); p = g.Player1;
        var ally = Mine(g, Yeti);
        Play(g, p, "ULD_616", ally);
        Check(ally.Health == 7 && ally.HasTaunt, "Titanic Lackey");
        Play(g, p, "DRG_052");
        Check(p.Choice != null && p.Choice.Choices.All(i => g.IdEntityDic[i].Card.IsRace(Race.DRAGON)), "Draconic Lackey");
    }
}
