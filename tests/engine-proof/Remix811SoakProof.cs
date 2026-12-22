using SabberStoneCore.Actions;
using SabberStoneCore.Enums;
using SabberStoneCore.Model;
using SabberStoneCore.Model.Entities;
using SabberStoneCore.Tasks.SimpleTasks;
using static Core2026Proof;

// remix.8.11, the run-sim soak of 2026-12-06 (134 runs): what it found, each at its shared cause.
//  - A hidden card of a fair view (Entities.Unknown) has no definition the viewer may know. The history recorder looked it up
//    by its empty card id (KeyNotFoundException '', seeds 26, 37, 54, 78, 124: Treasure from Below stealing an unseen card)
//    and automatic play cast it as card type INVALID (seed 119: Ohn'ahra playing the boss's own unseen deck). Both now refuse
//    it as private, which the search treats as a branch it cannot score (FairHistory.IsPrivate), not as a pilot failure.
//  - No-Face against Terestian Illhoof (seed 3) had no way to end: the run never draws a boss its anomaly makes unbeatable.
//  - Shadow Reflection turned a held card into a Shatter card, which split, and enchanted the parent left in SETASIDE; the next
//    play transformed that card where a transform did not swap the zone's entry, so the id registry and the zone named two
//    entities and the next clone threw InvalidCastException (seeds 75 and 106). A transform now swaps the entry in any zone.
//  - A trigger queued while no event was open (a Divine Shield lost to combat damage, Bolvar and Highlord Fordragon, seeds 49,
//    77, 95; Tak Nozwhisker after a when-drawn shuffle at turn start, seed 60) waited in a base queue nothing drained, and every
//    later snapshot refused the game. Combat damage is now an event, and an action drains what is left as its last step.
internal static class Remix811SoakProof
{
    internal static void Run()
    {
        HiddenCardsArePrivate();
        AnomalyBossPairs();
        ShadowReflectionStaysInHand();
        TransformOutsideHandKeepsTheRegistry();
        ShieldLostInCombatResolves();
        StrandedTaskResolvesWithTheAction();
        Console.WriteLine("PASS remix 8.11 soak: hidden cards refused as private (history definition, automatic play), No-Face never meets Terestian Illhoof, " +
            "Shadow Reflection copies only cards in hand, a transform in SETASIDE keeps registry and zone together, no trigger is left in the base queue");
    }

    private static void HiddenCardsArePrivate()
    {
        var g = HistoryFactsProof.Fixture(); var p = g.Player1;
        Core2026Proof.Check(Throws(() => g.HistoryFacts.Definition(Unknown.UnknownCard)), "a hidden card's history definition is refused as private");
        var hidden = new Unknown(p, new Dictionary<GameTag, int> { [GameTag.CONTROLLER] = p.PlayerId, [GameTag.ZONE] = (int)Zone.DECK }, g.NextId);
        Core2026Proof.Check(Throws(() => AutoPlayRules.Play(hidden, p.Hero)), "a hidden card is not played automatically: refused as private");
        Core2026Proof.Check(g.HistoryFacts.Definition(Cards.FromId("CS2_182")) != null, "a known card still has its definition");
    }

    private static bool Throws(Action action)
    {
        try { action(); return false; }
        catch (NotSupportedException e) when (HistoryFacts.IsPrivateRefusal(e)) { return true; }
    }

    private static void AnomalyBossPairs()
    {
        Core2026Proof.Check(AnomalyBossRules.Unbeatable("ULDA_706", "KARA_09_01"), "No-Face makes Terestian Illhoof (Dark Pact) unbeatable");
        Core2026Proof.Check(!AnomalyBossRules.Unbeatable("ULDA_711", "KARA_09_01"), "another anomaly leaves Illhoof beatable");
        Core2026Proof.Check(!AnomalyBossRules.Unbeatable("ULDA_706", "KARA_04_01h"), "No-Face leaves a boss without Dark Pact beatable");
        Core2026Proof.Check(!AnomalyBossRules.Unbeatable("ULDA_706", "KARA_09_01", "CS2_034"), "a run-set Hero Power replaces Dark Pact");
        Core2026Proof.Check(!AnomalyBossRules.Unbeatable(null, "KARA_09_01"), "no anomaly, no conflict");
    }

    private static void ShadowReflectionStaysInHand()
    {
        // Hand: Supply Run's left half, a card under Shadow Reflection, its right half. Playing the right half turns the held
        // card into a right half, which recombines with the left one and leaves the hand for SETASIDE.
        var g = HistoryFactsProof.Fixture(); var p = g.CurrentPlayer;
        Entity.FromCard(p, Cards.FromId("CATA_820t"), zone: p.HandZone);
        var held = Entity.FromCard(p, Cards.FromId("CS2_182"), zone: p.HandZone);
        var right = Entity.FromCard(p, Cards.FromId("CATA_820t2"), zone: p.HandZone);
        Generic.AddEnchantmentBlock(g, Cards.FromId("ICC_827e"), p.Hero, held, 0, 0);
        PlayEntity(g, p, right);
        Core2026Proof.Check(p.HandZone.Any(c => c.Card.Id == "CATA_820") && p.SetasideZone.Contains(held.Game.IdEntityDic[held.Id]),
            "the held card became a right half, recombined and left the hand");
        var outside = g.IdEntityDic.Values.Where(c => c.Zone != c.Controller.HandZone
            && c.AppliedEnchantments?.Any(e => e.Card.Id == "ICC_827e") == true).Select(c => c.Card.Id + "/" + c.Zone?.Type).ToArray();
        Core2026Proof.Check(outside.Length == 0, "no card outside the hand keeps Shadow Reflection, got " + string.Join(",", outside));
        Play(g, p, "CS2_182");
        Consistent(g, "after the next play");
        Consistent(g.CloneExact(), "in a clone");
    }

    private static void TransformOutsideHandKeepsTheRegistry()
    {
        var g = HistoryFactsProof.Fixture(); var p = g.CurrentPlayer;
        var spell = Add(p, "CS2_029");
        p.SetasideZone.Add(p.HandZone.Remove(spell));
        var minion = Generic.ChangeEntityBlock(p, spell, Cards.FromId("CS2_182"), false);
        Core2026Proof.Check(minion is Minion && p.SetasideZone.Contains(minion) && !p.SetasideZone.Contains(spell),
            "a spell transformed into a minion in SETASIDE is replaced there");
        Consistent(g, "after a transform in SETASIDE");
        Consistent(g.CloneExact(), "in a clone");
    }

    // Every entity a zone holds is the one the id registry names.
    private static void Consistent(Game g, string when)
    {
        foreach (var player in new[] { g.Player1, g.Player2 })
            foreach (var zone in new IEnumerable<IPlayable>[] { player.HandZone, player.DeckZone, player.BoardZone, player.GraveyardZone,
                player.SetasideZone, player.SecretZone })
                foreach (var entity in zone)
                    Core2026Proof.Check(g.IdEntityDic.TryGetValue(entity.Id, out var named) && ReferenceEquals(named, entity),
                        $"{when}: {entity.Card.Id}#{entity.Id} in {entity.Zone?.Type} is not the registry's entity");
    }

    private static void ShieldLostInCombatResolves()
    {
        var g = HistoryFactsProof.Fixture(); var p = g.CurrentPlayer;
        var bolvar = Summon(p, "ICC_858");
        var squire = Summon(p, "EX1_008");
        var enemy = Summon(p.Opponent, "CS2_182");
        int attack = bolvar.AttackDamage;
        Attack(g, squire, enemy);
        Core2026Proof.Check(!squire.HasDivineShield && bolvar.AttackDamage == attack + 2,
            $"Bolvar gains +2 Attack when a Divine Shield is lost in combat, got {bolvar.AttackDamage} from {attack}");
        Core2026Proof.Check(g.TaskQueue.IsQuiescent, "combat leaves nothing in the queue: " + g.TaskQueue.QuiescenceDetail);
        g.SaveSnapshot();
    }

    private static void StrandedTaskResolvesWithTheAction()
    {
        var g = HistoryFactsProof.Fixture(); var p = g.CurrentPlayer;
        bool ran = false;
        g.TaskQueue.Enqueue(new CustomTask((_, _, _, _, _) => ran = true), p, p.Hero, null);
        Core2026Proof.Check(g.TaskQueue.HasStrandedTasks, "a task queued with no event open waits in the base queue");
        Play(g, p, "CS2_182");
        Core2026Proof.Check(ran && g.TaskQueue.IsQuiescent, "the next action resolves it: " + g.TaskQueue.QuiescenceDetail);
        g.SaveSnapshot();
    }
}
