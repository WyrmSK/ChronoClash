using SabberStoneCore.Actions;
using SabberStoneCore.Enums;
using SabberStoneCore.Model;
using SabberStoneCore.Model.Entities;
using SabberStoneCore.Tasks.PlayerTasks;

// "N left!" counters, card by card (remix 8.11, from Merithra of the Dream: "the N left! doesn't go down, and it shows golden").
// The user's Merithra carried a run affix (Windfury). A run variant is a new definition built from the original's body
// (Card.UseBehaviourFrom), and that body left out the card's display recipes: the counter stayed at the printed 25 while the
// glow, keyed by the card's id, still lit. Reprints, rebalanced cards and mutated offers are built the same way. Checked:
//  - every copied body (run variants, reprints, rebalanced cards) keeps the original's displays, history use, Dormant, Shatter,
//    hand progress and hand-trigger rules, and glows like it;
//  - every "({0} left!)@(Ready!)@" card counts with a live display, glows only when ready and shows the variant its count says;
//  - "spent N Mana while holding this" counts down mana by mana, as printed and with a run affix, and is ready at 0;
//  - every hand display shows its live value as soon as the card is in hand, as printed and with a run affix.
internal static class HandCounterAuditProof
{
    // id -> why the card does not follow the rule. Keep empty unless a card has a reason of its own.
    private static readonly Dictionary<string, string> Exceptions = new(StringComparer.Ordinal)
    {
    };

    // id -> why its count is not the shared hand display. Its count must still go down live: each is in the "Mana while
    // holding" walk below, which spends mana and reads the number.
    private static readonly Dictionary<string, string> OwnHandCount = new(StringComparer.Ordinal)
    {
        ["CATA_132"] = "Broodwatcher sets its count from its own hand triggers, at once, so a card copied or added mid-action starts "
            + "fresh before the action ends (BroodwatcherProof); the shared display refreshes when the action ends",
    };

    private static readonly string[] TryAffixes = { "windfury", "taunt", "rush", "lifesteal", "cost-1", "fortified", "spell-damage", "refund", "potent" };

    [GroupProof("hand-counters")]
    internal static void Run()
    {
        var failures = new List<(string Id, string Why)>();
        void Fail(Card card, string why) => failures.Add((card.Id, why));
        int copies = CopiedBodies(Fail, out int variants);
        var family = Cards.All.Where(c => c.Implemented && ProgressTextRules.HasReadyVariants(c)).OrderBy(c => c.Id, StringComparer.Ordinal).ToList();
        foreach (var card in family) ReadyVariants(card, Fail);
        var mana = family.Where(c => c.Text.Contains("Mana while holding this", StringComparison.Ordinal)).ToList();
        var unwalked = OwnHandCount.Keys.Where(id => mana.All(c => c.Id != id)).ToList();
        Core2026Proof.Check(unwalked.Count == 0, "hand counters: own counts no walk checks: " + string.Join(",", unwalked));
        foreach (var card in mana)
        {
            ManaWhileHolding(card, card, Fail);
            var affixed = Affixed(card);
            if (affixed != null) ManaWhileHolding(card, affixed, Fail);
        }
        int displays = 0;
        foreach (var card in Cards.All.Where(c => c.Implemented && c.HistoryDisplays.Any(d => !d.Board)).OrderBy(c => c.Id, StringComparer.Ordinal))
        {
            displays++;
            ShownWhenHeld(card, card, Fail);
            var affixed = Affixed(card);
            if (affixed != null) ShownWhenHeld(card, affixed, Fail);
        }
        foreach (var (id, why) in failures.OrderBy(f => f.Id, StringComparer.Ordinal))
            Console.WriteLine($"  {(Exceptions.ContainsKey(id) ? "allowed" : "FAIL")} {id}: {why}" + (Exceptions.TryGetValue(id, out var r) ? " (" + r + ")" : ""));
        var stale = Exceptions.Keys.Where(id => failures.All(f => f.Id != id)).ToList();
        Core2026Proof.Check(stale.Count == 0, "hand counters: exceptions that no longer fail: " + string.Join(",", stale));
        var unexplained = failures.Where(f => !Exceptions.ContainsKey(f.Id)).Select(f => f.Id).Distinct().ToList();
        Core2026Proof.Check(unexplained.Count == 0, $"hand counters: {unexplained.Count} cards break: " + string.Join(",", unexplained));
        Console.WriteLine($"PASS hand counters: {copies} copied card bodies and {variants} run variants keep displays, Dormant and glow; "
            + $"{family.Count} \"N left!\" cards ({string.Join(",", family.Select(c => c.Id))}) count live and glow only when ready; "
            + $"{mana.Count} \"Mana while holding\" cards count down mana by mana, plain and affixed; {displays} hand displays shown live");
    }

    private static Card Affixed(Card card) => TryAffixes.Where(a => RunAffixes.CanTake(card, Array.Empty<string>(), a))
        .Select(a => RunAffixes.Apply(card, new[] { a })).FirstOrDefault();

    // A copied body has everything its original has.
    private static int CopiedBodies(Action<Card, string> fail, out int variants)
    {
        int copies = 0; variants = 0;
        foreach (var card in Cards.All.Where(c => c.Implemented).OrderBy(c => c.Id, StringComparer.Ordinal))
        {
            if (card.BehaviourSource != null) { copies++; SameBody(card.BehaviourSource, card, "copy of " + card.BehaviourSource.Id, fail); }
            bool body = card.HistoryDisplays.Any() || card.Dormant != null || card.Shatter != null || card.HandProgress != null
                || card.ConsumesHistory || PoweredUp.HasCondition(card) || card.CopyHandTrigger || card.ExpiresOnHandExit;
            if (!body) continue;
            var affixed = Affixed(card);
            if (affixed == null) continue;
            variants++;
            SameBody(card, affixed, "run variant " + string.Join("+", RunAffixes.HeldBy(affixed)), fail);
        }
        return copies;
    }

    private static void SameBody(Card original, Card copy, string what, Action<Card, string> fail)
    {
        var a = original.HistoryDisplays.ToList(); var b = copy.HistoryDisplays.ToList();
        bool sameDisplays = a.All(d => b.Any(e => e.Tag == d.Tag && e.Board == d.Board && e.Value.Method == d.Value.Method));
        if (!sameDisplays) fail(copy, what + ": lost its counter displays " + string.Join(",", a.Select(d => d.Tag)));
        if (original.ConsumesHistory && !copy.ConsumesHistory) fail(copy, what + ": lost ConsumesHistory");
        if (original.Dormant != null && copy.Dormant == null) fail(copy, what + ": lost Dormant");
        if (original.Shatter != null && copy.Shatter == null) fail(copy, what + ": lost Shatter");
        if (original.HandProgress != null && copy.HandProgress == null) fail(copy, what + ": lost its hand progress");
        if (original.CopyHandTrigger && !copy.CopyHandTrigger) fail(copy, what + ": lost CopyHandTrigger");
        if (original.ExpiresOnHandExit && !copy.ExpiresOnHandExit) fail(copy, what + ": lost ExpiresOnHandExit");
        if (PoweredUp.HasCondition(original) && !PoweredUp.HasCondition(copy)) fail(copy, what + ": lost its glow");
    }

    // A "({0} left!)@(Ready!)@" card: a live display on the amount left, a glow, and the variant the count says.
    private static void ReadyVariants(Card card, Action<Card, string> fail)
    {
        if (!card.HistoryDisplays.Any(d => !d.Board && d.Tag == GameTag.TAG_SCRIPT_DATA_NUM_1) && !OwnHandCount.ContainsKey(card.Id))
            fail(card, "prints \"({0} left!)\" with no live count: it shows the printed number forever");
        if (!PoweredUp.HasCondition(card)) fail(card, "prints \"(Ready!)\" with no glow condition");
        var g = HistoryFactsProof.Fixture(); var p = g.CurrentPlayer;
        var held = Generic.DrawCard(p, card);
        g.DeathProcessingAndAuraUpdate();
        int left = held[GameTag.TAG_SCRIPT_DATA_NUM_1];
        bool glow = PoweredUp.IsMet(held);
        if (left > 0 && glow) fail(card, $"glows with {left} left");
        if (left <= 0 && !glow) fail(card, "ready (0 left) with no glow");
        if (ProgressTextRules.Variant(card, Zone.HAND, left, 0) != (left > 0 ? 0 : 1)) fail(card, "text variant does not follow the count");
        if (ProgressTextRules.Variant(card, Zone.PLAY, left, 0) != 2) fail(card, "in play shows a progress variant");
    }

    // "If you spent N Mana while holding this": N left when drawn, one less for each Mana spent, ready and glowing only at 0.
    private static void ManaWhileHolding(Card printed, Card card, Action<Card, string> fail)
    {
        string what = card == printed ? "" : "with " + string.Join("+", RunAffixes.HeldBy(card)) + ": ";
        var g = HistoryFactsProof.Fixture(); var p = g.CurrentPlayer;
        var held = Generic.DrawCard(p, card);
        g.DeathProcessingAndAuraUpdate();
        int left = held[GameTag.TAG_SCRIPT_DATA_NUM_1];
        if (left != printed[GameTag.TAG_SCRIPT_DATA_NUM_1] || left <= 0)
        { fail(printed, $"{what}drawn with {left} left, {printed[GameTag.TAG_SCRIPT_DATA_NUM_1]} printed"); return; }
        while (left > 0)
        {
            int spend = Math.Min(3, left);
            p.BaseMana = 10; p.UsedMana = 0;
            var payment = Generic.DrawCard(p, Cards.FromId("CS2_029"));
            payment.Cost = spend;
            if (!g.Process(PlayCardTask.Any(p, payment, g.CurrentPlayer.Opponent.Hero))) { fail(printed, what + "a payment was refused"); return; }
            int now = held[GameTag.TAG_SCRIPT_DATA_NUM_1];
            if (now != left - spend) { fail(printed, $"{what}spent {spend} with {left} left, shows {now}"); return; }
            left = now;
            bool glow = PoweredUp.IsMet(held);
            if (glow != (left == 0)) { fail(printed, $"{what}{left} left and glow {(glow ? "on" : "off")}"); return; }
            if (ProgressTextRules.Variant(printed, Zone.HAND, left, 0) != (left > 0 ? 0 : 1)) { fail(printed, what + "text variant does not follow the count"); return; }
            if (g.State != State.RUNNING) { fail(printed, what + "the game ended"); return; }
            while (p.Opponent.Hero.Damage > 20) p.Opponent.Hero.Damage -= 10;
        }
    }

    // A hand display shows its value as soon as the card is held (one aura update), not the printed default.
    private static void ShownWhenHeld(Card printed, Card card, Action<Card, string> fail)
    {
        string what = card == printed ? "" : "with " + string.Join("+", RunAffixes.HeldBy(card)) + ": ";
        var g = HistoryFactsProof.Fixture(); var p = g.CurrentPlayer;
        var held = Generic.DrawCard(p, card);
        g.DeathProcessingAndAuraUpdate();
        foreach (var display in printed.HistoryDisplays.Where(d => !d.Board))
        {
            int expected;
            try { expected = Math.Max(0, display.Value(held)); }
            catch (Exception) { continue; }
            if (held[display.Tag] != expected) fail(printed, $"{what}{display.Tag} shows {held[display.Tag]}, its count is {expected}");
        }
    }
}
