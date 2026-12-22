using SabberStoneCore.Actions;
using SabberStoneCore.Enums;
using SabberStoneCore.Model;
using SabberStoneCore.Model.Entities;
using SabberStoneCore.Tasks.PlayerTasks;
using static Core2026Proof;

// remix.8.10, three in-match reports. Conjurer's Calling summoned nothing; Medivh's Valet (and other "if you control a
// Secret / hold a Dragon / ..." cards) never glowed in hand; Chef Nomi's glow read the wrong zone.
internal static class Remix810InMatchProof
{
    internal static void Run()
    {
        ConjurersCalling();
        ConditionalTargetGlow();
        GateGlow();
        Console.WriteLine("PASS remix 8.10 in-match: Conjurer's Calling replaces in the slot, conditional-target and gate glows");
    }

    private static Spell Hand(Controller p, string id) => (Spell)Add(p, id);

    // "Destroy a minion. Summon 2 minions of the same Cost to replace it." The generated chain queued the summons, and a queued
    // task starts with an empty stack: it looked for 0-Cost minions. The replacements are the destroyed minion's owner's, in its slot.
    private static void ConjurersCalling()
    {
        var g = HistoryFactsProof.Fixture(); var p = g.Player1; var o = p.Opponent;
        var left = Summon(o, "CS2_182"); var target = Summon(o, "CS2_200"); var right = Summon(o, "CS2_182");
        int cost = target.Cost, slot = target.ZonePosition;
        var spell = Hand(p, "DAL_177");
        Core2026Proof.Check(g.Process(PlayCardTask.SpellTarget(p, spell, target)), "Conjurer's Calling accepted");
        g.DeathProcessingAndAuraUpdate();
        Core2026Proof.Check(target.Zone.Type == Zone.GRAVEYARD, "Conjurer's Calling destroys its target");
        Core2026Proof.Check(o.BoardZone.Count == 4 && p.BoardZone.Count == 0, "two replacements for the target's owner, none for the caster");
        var replacements = o.BoardZone.Where(m => m.Id != left.Id && m.Id != right.Id).ToArray();
        Core2026Proof.Check(replacements.Length == 2 && replacements.All(m => m.Card.Cost == cost),
            "both replacements share the destroyed minion's Cost (" + cost + ")");
        Core2026Proof.Check(left.ZonePosition == slot - 1 && replacements.All(m => m.ZonePosition == slot || m.ZonePosition == slot + 1)
            && right.ZonePosition == slot + 2, "the replacements stand in the destroyed minion's slot");

        // Twinspell: the copy does the same, here on the caster's own minion.
        var copy = p.HandZone.SingleOrDefault(c => c.Card.Id == "DAL_177ts") as Spell;
        Core2026Proof.Check(copy != null, "Twinspell leaves Conjurer's Calling (DAL_177ts) in hand");
        var own = Summon(p, "CS2_182"); int ownCost = own.Cost;
        Core2026Proof.Check(g.Process(PlayCardTask.SpellTarget(p, copy, own)), "the Twinspell copy is accepted");
        g.DeathProcessingAndAuraUpdate();
        Core2026Proof.Check(own.Zone.Type == Zone.GRAVEYARD && p.BoardZone.Count == 2 && p.BoardZone.All(m => m.Card.Cost == ownCost)
            && o.BoardZone.Count == 4, "the Twinspell copy replaces the caster's own minion with two of its Cost");

        // A full board after the destroy still gets what fits; a Cost with no minion pool gives nothing and does not throw.
        var full = HistoryFactsProof.Fixture(); var fp = full.Player1; var fo = fp.Opponent;
        for (int i = 0; i < 7; i++) Summon(fo, "CS2_182");
        var victim = fo.BoardZone[3];
        Core2026Proof.Check(full.Process(PlayCardTask.SpellTarget(fp, Hand(fp, "DAL_177"), victim)), "Conjurer's Calling on a full board accepted");
        full.DeathProcessingAndAuraUpdate();
        Core2026Proof.Check(fo.BoardZone.Count == 7 && victim.Zone.Type == Zone.GRAVEYARD, "a full board gets the one replacement that fits");
    }

    // Cards whose Battlecry target exists only when a condition holds (REQ_TARGET_IF_AVAILABLE_AND_...): the condition is the glow.
    private static void ConditionalTargetGlow()
    {
        var g = HistoryFactsProof.Fixture(); var p = g.Player1;
        Summon(p.Opponent, "CS2_182");
        var valet = Add(p, "KAR_092");
        Core2026Proof.Check(PoweredUp.HasCondition(valet.Card), "Medivh's Valet has a glow condition");
        Core2026Proof.Check(!PoweredUp.IsMet(valet), "Medivh's Valet does not glow without a Secret");
        Generic.CastSpell(p, g, (Spell)Entity.FromCard(p, Cards.FromId("EX1_287")), null, 0);
        g.DeathProcessingAndAuraUpdate();
        Core2026Proof.Check(p.SecretZone.Count == 1 && PoweredUp.IsMet(valet), "Medivh's Valet glows with a Secret");

        // REQ_TARGET_IF_AVAILABLE_AND_HERO_HAS_ATTACK only narrows the targets (Savage Striker): it is not a glow.
        Core2026Proof.Check(!PoweredUp.HasCondition(Cards.FromId("TRL_240")), "Savage Striker has no glow condition");
    }

    // Cards whose whole Battlecry is gated by one self condition (ConditionTask on SOURCE + FlagTask): the condition is the glow.
    private static void GateGlow()
    {
        var g = HistoryFactsProof.Fixture(); var p = g.Player1;
        var watcher = Add(p, "KAR_037");
        Core2026Proof.Check(PoweredUp.HasCondition(watcher.Card) && !PoweredUp.IsMet(watcher), "Avian Watcher does not glow without a Secret");
        Generic.CastSpell(p, g, (Spell)Entity.FromCard(p, Cards.FromId("EX1_287")), null, 0);
        g.DeathProcessingAndAuraUpdate();
        Core2026Proof.Check(PoweredUp.IsMet(watcher), "Avian Watcher glows with a Secret");

        // Chef Nomi: "If your deck is empty". The definition read the hand.
        var nomi = Add(p, "DAL_554");
        Core2026Proof.Check(PoweredUp.HasCondition(nomi.Card) && !PoweredUp.IsMet(nomi), "Chef Nomi does not glow with cards in the deck");
        foreach (var card in p.DeckZone.ToArray()) p.SetasideZone.Add(p.DeckZone.Remove(card));
        Core2026Proof.Check(p.DeckZone.IsEmpty && PoweredUp.IsMet(nomi), "Chef Nomi glows with an empty deck, cards in hand or not");
    }
}
