using SabberStoneCore.Enums;
using SabberStoneCore.Model;
using SabberStoneCore.Model.Entities;
using SabberStoneCore.Tasks.PlayerTasks;
using static Core2026Proof;

internal static partial class Remix2019Proof
{
    private static void Power(Game g, ICharacter target = null)
    {
        g.Player1.Hero.HeroPower.IsExhausted = false;
        g.Player1.UsedMana = 0;
        Check(g.Process(HeroPowerTask.Any(g.Player1, target)), "hero power " + g.Player1.Hero.HeroPower.Card.Id);
    }

    private static string PowerId(Controller p) => p.Hero.HeroPower.Card.Id;

    private static void UldumQuestsSpecials()
    {
        var g = New(CardClass.DRUID); var p = g.Player1;
        Play(g, p, "ULD_131");
        Check(p.SecretZone.ModernQuests.Count() == 1, "the Quest is installed");
        for (int i = 0; i < 4; i++) Pass(g);
        Check(PowerId(p) == "ULD_131p" && p.ChooseBoth && !p.SecretZone.ModernQuests.Any(), "Untapped Potential");

        g = New(CardClass.WARLOCK); p = g.Player1;
        Play(g, p, "ULD_140");
        for (int i = 0; i < 20; i++)
        {
            foreach (var card in p.HandZone.ToArray()) p.SetasideZone.Add(p.HandZone.Remove(card));
            OnDeck(p, Raptor);
            SabberStoneCore.Actions.Generic.Draw(p);
            g.ProcessTasks();
        }
        Check(PowerId(p) == "ULD_140p", "Supreme Archaeology " + p.SecretZone.ModernQuests.FirstOrDefault()?.QuestProgress);
        OnDeck(p, Yeti);
        Power(g);
        Check(p.HandZone.Any(c => c.Card.Id == Yeti && c.Cost == 0), "Tome of Origination");

        g = New(CardClass.SHAMAN); p = g.Player1;
        Play(g, p, "ULD_291");
        for (int i = 0; i < 6; i++) { p.UsedMana = 0; Play(g, p, "CS2_189", p.Opponent.Hero); }
        Check(PowerId(p) == "ULD_291p", "Corrupt the Waters");
        p.BoardZone.ToArray().ToList().ForEach(m => Die(g, m));
        Power(g);
        var before = p.Opponent.Hero.Health;
        p.UsedMana = 0;
        Play(g, p, "CS2_189", p.Opponent.Hero);
        Check(p.Opponent.Hero.Health == before - 2, "Heart of Vir'naal doubles the Battlecry");
        Pass(g);
        before = p.Opponent.Hero.Health;
        Play(g, p, "CS2_189", p.Opponent.Hero);
        Check(p.Opponent.Hero.Health == before - 1, "for that turn only");

        g = New(CardClass.ROGUE); p = g.Player1;
        Play(g, p, "ULD_326");
        for (int i = 0; i < 4; i++)
        {
            var other = Entity.FromCard(p, Cards.FromId("CS2_029"));
            SabberStoneCore.Actions.Generic.AddHandPhase.Invoke(p, other);
            g.ProcessTasks();
        }
        Check(PowerId(p) == "ULD_326p", "Bazaar Burglary " + p.SecretZone.ModernQuests.FirstOrDefault()?.QuestProgress);
        Power(g);
        Check(p.Hero.Weapon?.Card.Id == "ULD_326t", "Ancient Blades");
        var wall = Theirs(g, Yeti);
        Check(g.Process(HeroAttackTask.Any(p, wall)) && p.Hero.Damage == 0, "the Mirage Blade");

        g = New(CardClass.PALADIN); p = g.Player1;
        Play(g, p, "ULD_431");
        for (int i = 0; i < 5; i++) { p.UsedMana = 0; Die(g, (Minion)Play(g, p, "ULD_206")); }
        Check(PowerId(p) == "ULD_431p", "Making Mummies " + p.SecretZone.ModernQuests.FirstOrDefault()?.QuestProgress);
        p.BoardZone.ToArray().ToList().ForEach(m => Die(g, m));
        var yeti = Mine(g, Yeti);
        Power(g, yeti);
        Check(p.BoardZone.Count == 2 && p.BoardZone[1].AttackDamage == 2 && p.BoardZone[1].Health == 2, "Emperor Wraps");

        g = New(); p = g.Player1;
        Play(g, p, "ULD_433");
        for (int i = 0; i < 10; i++) { p.UsedMana = 0; Play(g, p, "CS2_025"); }
        Check(PowerId(p) == "ULD_433p", "Raid the Sky Temple");
        foreach (var card in p.HandZone.ToArray()) p.SetasideZone.Add(p.HandZone.Remove(card));
        Power(g);
        var learned = p.HandZone.Single();
        Check(learned.Card.Class == CardClass.MAGE && learned.Cost == System.Math.Max(0, learned.Card.Cost - 2), "Ascendant Scroll");

        g = New(CardClass.WARRIOR); p = g.Player1;
        Play(g, p, "ULD_711");
        for (int i = 0; i < 5; i++)
        {
            p.UsedMana = 0;
            p.Hero.IsExhausted = false; p.Hero.NumAttacksThisTurn = 0;
            Play(g, p, "CS2_106");
            Check(g.Process(HeroAttackTask.Any(p, p.Opponent.Hero)), "hero attacks " + i);
        }
        Check(PowerId(p) == "ULD_711p3", "Hack the System " + p.SecretZone.ModernQuests.FirstOrDefault()?.QuestProgress);
        Power(g);
        Check(Count(p, "ULD_711t") == 1 && p.Hero.HeroPower.IsExhausted, "Anraphet's Core");
        p.Hero.IsExhausted = false; p.Hero.NumAttacksThisTurn = 0;
        Check(g.Process(HeroAttackTask.Any(p, p.Opponent.Hero)) && !p.Hero.HeroPower.IsExhausted, "and it refreshes");

        g = New(CardClass.PRIEST); p = g.Player1;
        Play(g, p, "ULD_724");
        p.Hero.Damage = 20;
        for (int i = 0; i < 2; i++) { p.UsedMana = 0; Play(g, p, "DRG_226", p.Hero); Die(g, p.BoardZone[0]); }
        Check(PowerId(p) == "ULD_724p", "Activate the Obelisk " + p.SecretZone.ModernQuests.FirstOrDefault()?.QuestProgress);
        yeti = Mine(g, Yeti);
        yeti.Damage = 3;
        Power(g, yeti);
        Check(yeti.Damage == 0 && yeti.AttackDamage == 7 && yeti.Health == 8, "Obelisk's Eye");

        g = New(); p = g.Player1;
        Cast(g, "ULD_206");
        Check(p.BoardZone[0][GameTag.RUSH] == 1 && p.BoardZone[0][GameTag.REBORN] == 1, "Restless Mummy");

        g = New(); p = g.Player1;
        Play(g, p, "ULD_209");
        var mystery = p.Choice.Choices.First(i => g.IdEntityDic[i].Card.Id == "ULD_209t");
        PlayerDecisionProof.Answer(g, mystery);
        Check(p.HandZone.Count == 1 && p.HandZone[0].Card.Type == CardType.SPELL && p.HandZone[0].Card.Id != "ULD_209t",
            "Vulpera Scoundrel's mystery");

        g = New(); p = g.Player1;
        OnDeck(p, Raptor); OnDeck(p.Opponent, Boar);
        Play(g, p, "ULD_229");
        Check(p.DeckZone.TopCard.Card.Id == Boar && p.Opponent.DeckZone.TopCard.Card.Id == Raptor, "Mischief Maker");

        g = New(); p = g.Player1;
        Add(p, "CS2_029"); Add(p, "CS2_025");
        Cast(g, "ULD_304");
        Check(p.BoardZone.Count == 3 && p.BoardZone.Where(m => m.Card.Id != "ULD_304").All(m => m.Card.Cost == 4 || m.Card.Cost == 2),
            "King Phaoris");

        g = New(CardClass.PALADIN); p = g.Player1;
        Deck(p, Yeti, Raptor);
        Play(g, p, "ULD_500");
        Check(p.Choice != null && p.Choice.Choices.All(i => g.IdEntityDic[i].Card.Id.StartsWith("AT_132")), "Sir Finley");
        Pick(g);
        Check(PowerId(p).StartsWith("AT_132"), "takes the upgraded Hero Power");

        g = New(); p = g.Player1;
        for (int i = 0; i < 6; i++) Mine(g, "ULD_705");
        Cast(g, "ULD_705");
        Check(p.BoardZone.Count == 1 && p.BoardZone[0].Card.Id == "ULD_705t", "Mogu Cultist calls Ra");
        End(g);
        Check(p.Opponent.Hero.Health <= 10, "Highkeeper Ra");

        g = New(); p = g.Player1;
        Add(p, Yeti); Add(p, Raptor); Add(p.Opponent, Boar);
        var decoy = Mine(g, "ULD_706");
        Die(g, decoy);
        Check(Count(p, Raptor) == 1 && Count(p.Opponent, Boar) == 1, "Blatant Decoy");

        g = New(); p = g.Player1;
        Die(g, Mine(g, Raptor));
        var deck = p.DeckZone.Count;
        Play(g, p, "ULD_727");
        PlayerDecisionProof.Answer(g, p.Choice.Choices[0]);
        Check(p.DeckZone.Count == deck + 1 && p.DeckZone.Any(c => c.Card.Id == Raptor), "Body Wrapper");
    }
}
