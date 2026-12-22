using SabberStoneCore.Enums;
using SabberStoneCore.Model;
using SabberStoneCore.Model.Entities;
using static Core2026Proof;

internal static partial class Remix2019Proof
{
    private static void UldumNeutrals()
    {
        foreach (string id in new[] { "ULD_193", "ULD_194", "ULD_205", "ULD_274", "ULD_275", "ULD_450", "ULD_721" })
        {
            var g0 = New(); var m = Cast(g0, id);
            Check(Cards.FromId(id).Implemented && m.Zone == g0.Player1.BoardZone, id + " is played");
        }
        var g = New(); var p = g.Player1;
        Cast(g, "ULD_157");
        Check(p.HandZone.Count == 0, "Questing Explorer draws nothing without a Quest");

        g = New(); p = g.Player1;
        Die(g, Mine(g, "ULD_174"));
        Check(Count(p, "ULD_174t") == 1, "Serpent Egg hatches");

        g = New(); p = g.Player1;
        Die(g, Mine(g, "ULD_177"));
        Check(p.HandZone.Count == 8, "Octosari draws 8");

        g = New(); p = g.Player1;
        var taunt = Mine(g, "CS2_179"); var plain = Mine(g, Yeti);
        var commander = Mine(g, "ULD_179");
        Check(taunt.AttackDamage == 5 && plain.AttackDamage == 4 && commander.AttackDamage == 4, "Phalanx Commander buffs Taunts");
        var later = Mine(g, "CS2_179");
        Check(later.AttackDamage == 5, "a Taunt summoned later gets the aura");
        Die(g, commander);
        Check(taunt.AttackDamage == 3, "the aura leaves with the Commander");

        bool slept = false, woke = false;
        for (int seed = 1; seed <= 12; seed++)
        {
            g = New(seed: seed);
            var henchman = Mine(g, "ULD_180");
            Pass(g);
            if (henchman.IsExhausted) slept = true; else woke = true;
        }
        Check(slept && woke, "Sunstruck Henchman sleeps half the time");

        g = New(); p = g.Player1;
        var camel = Mine(g, "ULD_182"); var friend = Mine(g, Yeti);
        End(g);
        Check(friend.Damage == 1 && camel.Damage == 0, "Spitting Camel hits another friendly minion");

        g = New(); p = g.Player1;
        var held = (Minion)Add(p, Yeti);
        Die(g, Mine(g, "ULD_183"));
        Check(held.AttackDamage == 7 && held.Health == 8, "Warbringer buffs hand minions");

        g = New(); p = g.Player1;
        int before = g.Player2.Hero.Health;
        Die(g, Mine(g, "ULD_184"));
        Check(g.Player2.Hero.Health == before - 3, "Kobold Sandtrooper");

        g = New(); p = g.Player1;
        var berserker = Mine(g, "ULD_185");
        berserker.Damage = 1;
        g.DeathProcessingAndAuraUpdate();
        Check(berserker.AttackDamage == 3, "Temple Berserker is enraged while damaged");

        g = New(); p = g.Player1;
        Cast(g, "ULD_188");
        Check(p.Choice != null && p.Choice.Choices.All(i => g.IdEntityDic[i].Card.Cost == 4), "Golden Scarab discovers 4-Costs");

        g = New(); p = g.Player1;
        var lurker = Cast(g, "ULD_189");
        Check(lurker.Health == 6 && lurker.AttackDamage == 3, "Faceless Lurker doubles Health");

        g = New(); p = g.Player1;
        var yeti = Theirs(g, Yeti);
        Cast(g, "ULD_190", yeti);
        Check(yeti.Zone != g.Player2.BoardZone, "Pit Crocolisk deals 5");

        g = New(); p = g.Player1;
        var left = Mine(g, Yeti); left.Damage = 3;
        Cast(g, "ULD_196");
        Check(left.Damage == 0, "Neferset Ritualist heals its neighbour");

        g = New(); p = g.Player1;
        var foe = Theirs(g, Yeti);
        Cast(g, "ULD_197");
        Check(foe.AttackDamage == 2, "Quicksand Elemental weakens");
        End(g);
        Check(foe.AttackDamage == 4, "only this turn");

        g = New(); p = g.Player1;
        var mirage = Mine(g, "ULD_198");
        int deck = p.DeckZone.Count;
        Pass(g);
        Check(mirage.Zone != p.BoardZone && p.DeckZone.Count + p.HandZone.Count == deck + 1, "Conjured Mirage returns to the deck");

        g = New(); p = g.Player1;
        p.Hero.Damage = 10;
        var khartut = Mine(g, "ULD_208");
        Die(g, khartut);
        Check(p.Hero.Damage == 7, "Khartut Defender heals");
        Check(Count(p, "ULD_208") == 1, "and is Reborn");

        g = New(); p = g.Player1;
        var foeCard = Add(g.Player2, Yeti);
        var mummy = Mine(g, "ULD_214");
        g.DeathProcessingAndAuraUpdate();
        Check(foeCard.Cost == 3, "Generous Mummy discounts the opponent");

        g = New(); p = g.Player1;
        Mine(g, "ULD_215");
        End(g);
        Check(Count(p, "ULD_215t") == 1, "Wrapped Golem summons a Scarab");

        g = New(); p = g.Player1;
        Die(g, Mine(g, "ULD_250"));
        Check(p.HandZone.Count(c => c.Card.Id == "ULD_215t") == 2, "Infested Goblin gives two Scarabs");

        g = New(); p = g.Player1;
        Die(g, Mine(g, "ULD_282"));
        Check(p.HandZone.Count == 1 && p.HandZone[0].Card.Cost == 1, "Jar Dealer gives a 1-Cost minion");

        g = New(); p = g.Player1;
        Cast(g, "ULD_289");
        Check(p.HandZone.Count == 1 && g.Player2.HandZone.Count == 1 && p.HandZone[0].Card.IsRace(Race.MURLOC)
            && g.Player2.HandZone[0].Card.IsRace(Race.MURLOC), "Fishflinger");

        g = New(); p = g.Player1;
        Mine(g, "ULD_290");
        var inHand = (Minion)Add(p, Raptor);
        Cast(g, Boar);
        Check(inHand.AttackDamage == 4 && inHand.Health == 3, "History Buff");

        g = New(); p = g.Player1;
        Mine(g, "ULD_702");
        End(g);
        var played = (Minion)Play(g, g.Player2, Yeti);
        Check(played[GameTag.REBORN] == 1, "Mortuary Machine grants Reborn");

        g = New(); p = g.Player1;
        Mine(g, "ULD_703"); Mine(g, "ULD_703");
        End(g);
        Check(g.Player2.Hero.Damage == 0, "two Obelisks do nothing");
        End(g);
        Mine(g, "ULD_703");
        End(g);
        Check(g.Player2.Hero.Damage == 15, "three Obelisks each deal 5");

        g = New(); p = g.Player1;
        Cast(g, "ULD_712");
        Check(Count(p, "ULD_430t") == 1, "Bug Collector");

        g = New(); p = g.Player1;
        Cast(g, "ULD_719");
        Check(Count(p, "ULD_719") == 3, "Desert Hare");
    }
}
