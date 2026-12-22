using SabberStoneCore.Actions;
using SabberStoneCore.Enums;
using SabberStoneCore.Kettle;
using SabberStoneCore.Model;
using SabberStoneCore.Model.Entities;
using SabberStoneCore.Tasks.PlayerTasks;
using SabberStoneCore.Tasks.SimpleTasks;
using static Core2026Proof;

// A Choose One hero card (report, 9.21: Malfurion the Pestilent under Ossirian Tear swapped the hero and summoned nothing).
// Ossirian Tear is a hero power: the swap retires it, so Choose Both was gone by the time the hero's options ran, and a play
// with no branch then ran nothing. Choose Both is decided when the card is played, as the client decided it. Also Plague Lord,
// the hero power it brings: both its branches are untargeted and usable on an empty board, picked or with Choose Both.
internal static class HeroChooseOneProof
{
    private const string Spider = "ICC_832t3", Scarab = "ICC_832t4";

    [GroupProof("hero-choose-one")]
    internal static void Run()
    {
        // One branch: Scarab Plague (1) summons two Scarabs, Spider Plague (2) two Spiders.
        Core2026Proof.Check(Board(Play(null, 1)) == "ICC_832t4,ICC_832t4", "Malfurion branch 1 summons two Taunt Scarabs, got " + Board(Play(null, 1)));
        Core2026Proof.Check(Board(Play(null, 2)) == "ICC_832t3,ICC_832t3", "Malfurion branch 2 summons two Poisonous Spiders, got " + Board(Play(null, 2)));
        // Choose Both from a hero power the swap retires (Ossirian Tear), and from a minion that stays (Fandral Staghelm).
        var tear = Play("ULD_131p", 0);
        Core2026Proof.Check(Board(tear) == "ICC_832t4,ICC_832t4,ICC_832t3,ICC_832t3",
            "Malfurion under Ossirian Tear summons both pairs, got " + Board(tear));
        Core2026Proof.Check(tear.Hero.HeroPower.Card.Id == "ICC_832p" && !tear.ChooseBoth,
            "the swap gives Plague Lord and retires Ossirian Tear, got " + tear.Hero.HeroPower.Card.Id);
        var fandral = Play("OG_044", 0);
        Core2026Proof.Check(Board(fandral) == "OG_044,ICC_832t4,ICC_832t4,ICC_832t3,ICC_832t3",
            "Malfurion with Fandral Staghelm summons both pairs, got " + Board(fandral));
        Console.WriteLine("PASS Malfurion the Pestilent: each branch summons its pair; Choose Both (Ossirian Tear, Fandral) summons both");

        // Every Choose One hero card: under Ossirian Tear, the play does what each branch does (its minions, its Armor and Attack).
        int heroes = 0;
        foreach (var card in Cards.All.Where(c => c.Implemented && c.ChooseOne && c.Type == CardType.HERO).OrderBy(c => c.Id, StringComparer.Ordinal))
        {
            heroes++;
            var both = Play("ULD_131p", 0, card.Id);
            int options = both.Hero.ChooseOnePlayables.Length;
            for (int branch = 1; branch <= options; branch++)
            {
                var one = Play(null, branch, card.Id);
                var missing = one.BoardZone.Select(m => m.Card.Id).GroupBy(x => x)
                    .Where(g => both.BoardZone.Count(m => m.Card.Id == g.Key) < g.Count()).Select(g => g.Key).ToList();
                Core2026Proof.Check(missing.Count == 0 && both.Hero.Armor >= one.Hero.Armor && both.Hero.AttackDamage >= one.Hero.AttackDamage,
                    $"{card.Id} under Ossirian Tear does what branch {branch} does: missing [{string.Join(",", missing)}], "
                    + $"Armor {both.Hero.Armor}/{one.Hero.Armor}, Attack {both.Hero.AttackDamage}/{one.Hero.AttackDamage}");
            }
        }
        Core2026Proof.Check(heroes > 0, "there are Choose One hero cards to check");
        Console.WriteLine($"PASS {heroes} Choose One hero cards: under Ossirian Tear each does every branch");

        // Plague Lord on an empty board: two untargeted branches, then Choose Both as one untargeted use.
        for (int branch = 1; branch <= 2; branch++)
        {
            var p = PlagueLord(false);
            Core2026Proof.Check(p.BoardZone.Count == 0 && p.Opponent.BoardZone.Count == 0, "Plague Lord fixture: empty boards");
            var uses = HeroPowers(p);
            Core2026Proof.Check(uses.Select(t => t.ChooseOne).OrderBy(n => n).SequenceEqual(new[] { 1, 2 }) && uses.All(t => t.Target == null),
                "Plague Lord offers two untargeted branches on an empty board, got " + string.Join(",", uses.Select(t => t.ChooseOne + "/" + t.Target?.Id)));
            Offered(p);
            int attack = p.Hero.AttackDamage, armor = p.Hero.Armor;
            Core2026Proof.Check(p.Game.Process(uses.First(t => t.ChooseOne == branch)), "Plague Lord branch " + branch + " is used");
            bool ok = branch == 1 ? p.Hero.Armor == armor + 3 && p.Hero.AttackDamage == attack
                                  : p.Hero.AttackDamage == attack + 3 && p.Hero.Armor == armor;
            Core2026Proof.Check(ok, $"Plague Lord branch {branch}: Attack {attack}->{p.Hero.AttackDamage}, Armor {armor}->{p.Hero.Armor}");
        }
        {
            var p = PlagueLord(true);
            Core2026Proof.Check(p.BoardZone.Count == 0, "Plague Lord with Choose Both: empty board");
            var uses = HeroPowers(p);
            Core2026Proof.Check(uses.Count == 1 && uses[0].ChooseOne <= 0 && uses[0].Target == null,
                "Plague Lord with Choose Both is one untargeted use, got " + string.Join(",", uses.Select(t => t.ChooseOne + "/" + t.Target?.Id)));
            Offered(p);
            int attack = p.Hero.AttackDamage, armor = p.Hero.Armor;
            Core2026Proof.Check(p.Game.Process(uses[0]) && p.Hero.AttackDamage == attack + 3 && p.Hero.Armor == armor + 3,
                $"Plague Lord with Choose Both gives both: Attack {attack}->{p.Hero.AttackDamage}, Armor {armor}->{p.Hero.Armor}");
        }
        Console.WriteLine("PASS Plague Lord: usable on an empty board with no target, either branch or both");
    }

    // Malfurion the Pestilent played from hand with the given branch (0: Choose Both), after a Choose Both source if any.
    private static Controller Play(string chooseBoth, int branch, string id = "ICC_832")
    {
        var g = HistoryFactsProof.Fixture(); var p = g.CurrentPlayer;
        if (chooseBoth == "OG_044") Summon(p, "OG_044");
        else if (chooseBoth != null)
        {
            // As the quest reward installs it (QuestRules, QuestRewardKind.HeroPower).
            new ReplaceHeroPower(Cards.FromId(chooseBoth)).Process(g, p, p.Hero, null);
            p.Hero.HeroPower.Power?.Aura?.Activate(p.Hero.HeroPower);
            g.DeathProcessingAndAuraUpdate();
        }
        Core2026Proof.Check(p.ChooseBoth == (chooseBoth != null), "Choose Both is " + (chooseBoth != null) + " before the play");
        p.BaseMana = 10; p.UsedMana = 0;
        var malfurion = Add(p, id);
        var plays = p.Options().Where(t => t.PlayerTaskType == PlayerTaskType.PLAY_CARD && t.Source?.Id == malfurion.Id).ToList();
        Core2026Proof.Check(branch == 0 ? plays.Count > 0 && plays.All(t => t.ChooseOne <= 0) : plays.Any(t => t.ChooseOne == branch),
            $"Malfurion is offered as branch {branch}, got " + string.Join(",", plays.Select(t => t.ChooseOne)));
        Core2026Proof.Check(g.Process(plays.First(t => branch == 0 || t.ChooseOne == branch)), "Malfurion is played, branch " + branch);
        Core2026Proof.Check(p.Hero.Card.Id == id && p.Hero.HeroPower.Card.Id == Cards.GetHeroPower(Cards.FromId(id)[GameTag.HERO_POWER]).Id,
            id + " becomes the hero with its hero power");
        return p;
    }

    private static string Board(Controller p) => string.Join(",", p.BoardZone.Select(m => m.Card.Id));

    private static Controller PlagueLord(bool chooseBoth)
    {
        var g = HistoryFactsProof.Fixture(); var p = g.CurrentPlayer;
        new ReplaceHeroPower(Cards.FromId("ICC_832p")).Process(g, p, p.Hero, null);
        if (chooseBoth) p.ChooseBoth = true;
        g.DeathProcessingAndAuraUpdate();
        p.BaseMana = 10; p.UsedMana = 0;
        Core2026Proof.Check(p.Hero.HeroPower.IsPlayable, "Plague Lord is playable on an empty board" + (chooseBoth ? " with Choose Both" : ""));
        return p;
    }

    private static List<PlayerTask> HeroPowers(Controller p) => p.Options().Where(t => t.PlayerTaskType == PlayerTaskType.HERO_POWER).ToList();

    // The client is offered the hero power: with a sub-option per branch, or none under Choose Both.
    private static void Offered(Controller p)
    {
        var all = PowerOptionsBuilder.AllOptions(p.Game, p.Options());
        var main = all.PowerOptionList.FirstOrDefault(o => o.MainOption?.EntityId == p.Hero.HeroPower.Id);
        Core2026Proof.Check(main != null, "the client is offered Plague Lord");
        var expected = p.ChooseBoth ? Array.Empty<int>() : p.Hero.HeroPower.ChooseOnePlayables.Select(o => o.Id).ToArray();
        Core2026Proof.Check(main.SubOptions.Select(s => s.EntityId).SequenceEqual(expected),
            "Plague Lord's client sub-options, got " + string.Join(",", main.SubOptions.Select(s => s.EntityId)));
    }
}
