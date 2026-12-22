using SabberStoneCore.Enums;
using SabberStoneCore.Model;
using SabberStoneCore.Model.Entities;
using SabberStoneCore.Tasks.PlayerTasks;
using static Core2026Proof;

internal static partial class Remix2019Proof
{
    private static void Answer(Game g) => PlayerDecisionProof.Answer(g, g.Player1.Choice.Choices[0]);

    private static bool Attack(Game g, Minion attacker, ICharacter defender)
    {
        attacker.IsExhausted = false;
        return g.Process(MinionAttackTask.Any(attacker.Controller, attacker, defender));
    }

    private static void EmptyHand(Controller p)
    {
        foreach (var card in p.HandZone.ToArray()) p.SetasideZone.Add(p.HandZone.Remove(card));
    }

    private static void AshesMagePaladinPriestRogue()
    {
        var g = New(deck: new[] { "CS2_029", Yeti }); var p = g.Player1;
        Play(g, p, "BT_002");
        Check(p.DeckZone.Single(c => c is Spell).Cost == 3, "Incanter's Flow");

        g = New(); p = g.Player1;
        Play(g, p, "BT_003");
        End(g);
        Play(g, g.Player2, "GAME_005");
        Check(p.BoardZone.Count == 1 && p.BoardZone[0].Card.Cost == 4 && p.SecretZone.Count == 0, "Netherwind Portal");

        g = New(); p = g.Player1;
        var foe = Theirs(g, Yeti);
        var observer = Sleeper(g, "BT_004");
        Pass(g); Pass(g);
        Check(!observer.IsDormant && foe.Damage == 2, "Imprisoned Observer");

        g = New(); p = g.Player1;
        Play(g, p, "BT_006");
        Check(p.HandZone.Count == 10 && p.HandZone.All(c => c.Card.Class == CardClass.MAGE), "Evocation");
        End(g);
        Check(p.HandZone.Count == 0, "Evocation's spells are Temporary " + p.HandZone.Count);

        g = New(deck: new[] { "CS2_029", Yeti }); p = g.Player1;
        Die(g, Mine(g, "BT_014"));
        Check(p.HandZone.Single().Card.Id == "CS2_029", "Starscryer");

        g = New(); p = g.Player1;
        Play(g, p, "BT_021");
        Check(p.Choice != null, "Font of Power discovers");
        g = New(deck: new[] { "CS2_025" }); p = g.Player1;
        Play(g, p, "BT_021");
        Check(p.HandZone.Count == 3 && p.HandZone.All(c => c is Minion), "Font of Power keeps all three");

        g = New(); p = g.Player1;
        Mine(g, "BT_022");
        Play(g, p, "EX1_287");
        Check(p.Choice != null, "Apexis Smuggler");

        g = New(); p = g.Player1;
        Die(g, Mine(g, "BT_028"));
        Check(p.DeckZone.Any(c => c.Card.Id == "BT_028t"), "Solarian");
        Cast(g, "BT_028t");
        Check(p.Game.HistoryFacts.Query.Plays().Count() >= 1, "Solarian Prime casts");

        g = New(deck: new[] { "CS2_025" }); p = g.Player1;
        Play(g, p, "BT_291", p.Opponent.Hero);
        Check(p.Opponent.Hero.Damage == 5 && p.BoardZone.Count == 1 && p.BoardZone[0].Card.Cost == 5, "Apexis Blast");

        g = New(CardClass.PALADIN); p = g.Player1;
        var sungill = Sleeper(g, "BT_009");
        Pass(g); Pass(g);
        Check(!sungill.IsDormant && Count(p, "BT_009t") == 2, "Imprisoned Sungill");

        g = New(CardClass.PALADIN); p = g.Player1;
        foe = Theirs(g, Yeti);
        Play(g, p, "BT_011");
        Check(foe.Health == 1 && p.Hero.Weapon.Card.Id == "BT_011t", "Libram of Justice");
        Play(g, p, "BT_018");
        Check(g.Process(HeroAttackTask.Any(p, p.Opponent.Hero)) && p.HandZone.Single().Card.IsRace(Race.MURLOC), "Angling Rod");

        g = New(CardClass.PALADIN); p = g.Player1;
        Die(g, Mine(g, "BT_019"));
        Check(p.DeckZone.Any(c => c.Card.Id == "BT_019t"), "Murgur");
        Cast(g, "BT_019t");
        Check(p.BoardZone.Count == 5 && p.BoardZone.Count(m => m.HasDivineShield) == 5, "Murgurgle Prime");

        g = New(CardClass.PALADIN); p = g.Player1;
        var hope = Add(p, "BT_024");
        Cast(g, "BT_020");
        g.DeathProcessingAndAuraUpdate();
        Check(hope.Cost == 8, "Aldor Attendant " + hope.Cost);
        Cast(g, "BT_026");
        g.DeathProcessingAndAuraUpdate();
        Check(hope.Cost == 6, "Aldor Truthseeker " + hope.Cost);

        g = New(CardClass.PALADIN); p = g.Player1;
        p.Hero.Damage = 10;
        Play(g, p, "BT_024", p.Hero);
        Check(p.Hero.Damage == 2 && Count(p, "BT_024t") == 1, "Libram of Hope");
        var yeti = Mine(g, Yeti);
        Play(g, p, "BT_025", yeti);
        EmptyHand(p);
        Die(g, yeti);
        Check(p.HandZone.Single().Card.Id == "BT_025", "Libram of Wisdom");

        g = New(CardClass.PALADIN); p = g.Player1;
        yeti = Mine(g, Yeti);
        Play(g, p, "BT_025", yeti);
        EmptyHand(p);
        Cast(g, "BT_334");
        Check(p.HandZone.Single().Card.Id == "BT_025", "Lady Liadrin");

        g = New(CardClass.PRIEST); p = g.Player1;
        Die(g, Mine(g, "BT_197"));
        Check(p.DeckZone.Any(c => c.Card.Id == "BT_197t"), "Reliquary of Souls");
        var prime = Cast(g, "BT_197t");
        End(g);
        Check(prime.CantBeTargetedBySpells, "Reliquary Prime hides on their turn");
        End(g);
        Check(!prime.CantBeTargetedBySpells, "and not on yours");

        g = New(CardClass.PRIEST); p = g.Player1;
        Theirs(g, Boar); foe = Theirs(g, Yeti);
        Play(g, p, "BT_198");
        Check(foe.Damage == 4 && p.BoardZone.Count == 1 && p.BoardZone[0].Damage == 4, "Soul Mirror " + p.BoardZone.Count);

        g = New(CardClass.PRIEST); p = g.Player1;
        p.Hero.Damage = 5;
        Play(g, p, "BT_252", p.Hero);
        Check(p.Hero.Damage == 2 && p.Choice != null, "Renew");

        g = New(CardClass.PRIEST); p = g.Player1;
        var weaver = Mine(g, "BT_254");
        Play(g, p, "BT_253", weaver);
        Check(Count(p, "BT_254") == 2 && p.BoardZone[1].Health == 5, "Psyche Split");
        Check(p.HandZone.Any(c => c.Card.Class == CardClass.PRIEST), "Sethekk Veilweaver");

        g = New(CardClass.PRIEST); p = g.Player1;
        yeti = Mine(g, Yeti);
        Mine(g, "BT_256");
        End(g);
        Check(yeti.AttackDamage == 6 && yeti.Health == 7, "Dragonmaw Overseer");

        g = New(CardClass.PRIEST); p = g.Player1;
        yeti = Mine(g, Yeti);
        Play(g, p, "BT_257", yeti);
        Check(yeti.AttackDamage == 6 && yeti.Health == 8 && yeti.HasLifeSteal, "Apotheosis");
        var homunculus = Sleeper(g, "BT_258");
        Check(homunculus.IsDormant, "Imprisoned Homunculus");
        Add(p, Drake);
        var sentinel = Cast(g, "BT_262");
        Check(sentinel.AttackDamage == 2 && sentinel.HasLifeSteal, "Dragonmaw Sentinel");

        g = New(CardClass.PRIEST); p = g.Player1;
        Mine(g, "BT_341");
        End(g);
        Check(p.HandZone.Single().Card.IsRace(Race.DRAGON), "Skeletal Dragon");

        g = New(CardClass.ROGUE); p = g.Player1;
        yeti = Mine(g, Yeti);
        Play(g, p, "BT_042");
        End(g);
        foe = Theirs(g, Boar);
        Check(Attack(g, foe, yeti) && p.BoardZone[0].Card.Cost == 7 && p.SecretZone.Count == 0, "Bamboozle");

        g = New(CardClass.ROGUE); p = g.Player1;
        Mine(g, "BT_188");
        Play(g, p, "BT_709");
        Check(p.Choice != null && p.Choice.Choices.All(i => g.IdEntityDic[i].Card.IsSecret
            && g.IdEntityDic[i].Card.Class != CardClass.ROGUE), "Shadowjeweler Hanar");

        g = New(CardClass.ROGUE); p = g.Player1;
        var stealthy = Mine(g, "BT_703t");
        Play(g, p, "BT_702", stealthy);
        Check(stealthy.AttackDamage == 10 && stealthy.IsImmune, "Ashtongue Slayer");
        Cast(g, "BT_710");
        Check(p.HandZone.Count == 2, "Greyheart Sage");
        Die(g, Mine(g, "BT_703"));
        Check(Count(p, "BT_703t") == 2, "Cursed Vagrant");

        g = New(CardClass.ROGUE); p = g.Player1;
        Play(g, p, "BT_707");
        End(g);
        Play(g, g.Player2, Boar);
        Check(Count(p, "BT_707t") == 1, "Ambush");

        g = New(CardClass.ROGUE); p = g.Player1;
        Play(g, p, "BT_709");
        End(g);
        var held = p.HandZone.Count;
        Play(g, g.Player2, "GAME_005");
        Check(p.HandZone.Count == held + 2, "Dirty Tricks");

        g = New(CardClass.ROGUE); p = g.Player1;
        Play(g, p, "BT_707");
        foe = Theirs(g, Yeti);
        Play(g, p, "BT_711", foe);
        Check(p.Opponent.BoardZone.Count == 0 && p.Opponent.HandZone.Single().Cost == 6, "Blackjack Stunner");

        g = New(CardClass.ROGUE); p = g.Player1;
        Die(g, Mine(g, "BT_713"));
        Check(p.DeckZone.Any(c => c.Card.Id == "BT_713t"), "Akama");
        var akama = Mine(g, "BT_713t");
        Check(Attack(g, akama, p.Opponent.Hero) && akama.HasStealth, "Akama Prime stays hidden");
    }
}
