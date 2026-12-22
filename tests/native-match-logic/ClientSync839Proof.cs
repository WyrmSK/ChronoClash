using System;
using System.Collections.Generic;
using System.Linq;
using SabberStoneCore.Actions;
using SabberStoneCore.Enums;
using SabberStoneCore.Kettle;
using SabberStoneCore.Model;
using SabberStoneCore.Model.Entities;
using SabberStoneCore.Tasks.PlayerTasks;

// remix 8.39 client sync, engine side. Conqueror's Banner (REV_931) compared and drew deck cards with nothing revealed; each
// round is now a joust (Generic.JoustRevealBlock: a JOUST block with both cards shown, the winner in META_DATA JOUST, both
// hidden back to DECK), the block the client's JoustSpellController plays. The skull the plugin draws on a hovered attack
// comes from CombatRules.PreviewAttackDamage, which counts the board's damage modifiers the client cannot see.
internal static class ClientSync839Proof
{
    internal static void Run()
    {
        var failures = new List<string>();
        foreach (var proof in new (string Name, Action Run)[] {
            ("Conqueror's Banner shows each round as a joust and draws the winners", BannerWins),
            ("Conqueror's Banner's lost rounds are shown too and draw nothing", BannerLoses),
            ("the skull preview counts Goldrinn's doubling, Divine Shield, Immune and Armor", SkullPreview) })
        {
            try { proof.Run(); Console.WriteLine("PASS " + proof.Name); }
            catch (Exception error) { failures.Add(proof.Name + ": " + error.Message); Console.WriteLine("FAIL " + failures[^1]); }
        }
        Check(failures.Count == 0, string.Join("; ", failures));
        Console.WriteLine("PASS client sync 8.39: Banner jousts and the engine's skull preview");
    }

    private static void Deck(Controller owner, string id, int count)
    {
        foreach (var card in owner.DeckZone.ToArray()) owner.SetasideZone.Add(owner.DeckZone.Remove(card));
        for (int i = 0; i < count; i++) Entity.FromCard(owner, Cards.FromId(id), zone: owner.DeckZone);
    }

    private static void Banner(string mine, string theirs, bool wins)
    {
        var game = TransformFxHistoryProof.Fixture();
        var owner = game.Player1;
        Deck(owner, mine, 3);
        Deck(owner.Opponent, theirs, 3);
        var banner = (IPlayable)Entity.FromCard(owner, Cards.FromId("REV_931"), zone: owner.HandZone);
        int hand = owner.HandZone.Count - 1, from = game.PowerHistory.Full.Count;
        Check(game.Process(PlayCardTask.Any(owner, banner)), "the Banner was not played");
        var history = game.PowerHistory.Full.Skip(from).ToList();
        var jousts = history.Select((entry, at) => (entry, at))
            .Where(row => row.entry is PowerHistoryBlockStart { BlockType: BlockType.JOUST } start && start.Source == banner.Id).ToList();
        Check(jousts.Count == 3, jousts.Count + " JOUST blocks, not three");
        foreach (var (entry, at) in jousts)
        {
            int end = at + 1, depth = 0;
            for (; end < history.Count; end++)
            {
                if (history[end] is PowerHistoryBlockStart) depth++;
                else if (history[end] is PowerHistoryBlockEnd && depth-- == 0) break;
            }
            var rows = history.Skip(at + 1).Take(end - at - 1).ToList();
            var shown = rows.OfType<PowerHistoryShowEntity>().ToList();
            Check(shown.Count == 2 && shown.All(show => show.Entity.Tags.TryGetValue(GameTag.REVEALED, out int revealed) && revealed == 1),
                "a round shows both cards revealed");
            Check(shown[0].Entity.Name == mine && shown[1].Entity.Name == theirs, "the round shows " + shown[0].Entity.Name + " and " + shown[1].Entity.Name);
            var meta = rows.OfType<PowerHistoryMetaData>().SingleOrDefault(m => m.Type == MetaDataType.JOUST);
            Check(meta != null && meta.Info.SequenceEqual(shown.Select(show => show.Entity.Id)), "META_DATA JOUST names both cards");
            Check(meta.Data == (wins ? shown[0].Entity.Id : shown[1].Entity.Id), "META_DATA JOUST names the winner");
            var hidden = rows.OfType<PowerHistoryHideEntity>().ToList();
            Check(hidden.Count == 2 && hidden.All(hide => hide.Zone == Zone.DECK)
                && hidden.Select(hide => hide.EntityID).SequenceEqual(shown.Select(show => show.Entity.Id)), "both cards are hidden back to DECK");
        }
        Check(owner.HandZone.Count == hand + (wins ? 3 : 0), "the Banner drew " + (owner.HandZone.Count - hand) + " cards");
        Check(owner.Opponent.DeckZone.Count == 3, "the opponent's deck lost cards");
    }

    private static void BannerWins() => Banner("CS2_186", "CS2_182", true);
    private static void BannerLoses() => Banner("CS2_182", "CS2_186", false);

    private static void SkullPreview()
    {
        var game = TransformFxHistoryProof.Fixture();
        var owner = game.Player1;
        var enemy = owner.Opponent;
        var crocolisk = (Minion)Entity.FromCard(owner, Cards.FromId("CS2_120"), zone: owner.BoardZone);   // 2/3 Beast
        var yeti = (Minion)Entity.FromCard(enemy, Cards.FromId("CS2_182"), zone: enemy.BoardZone);        // 4/5
        Check(CombatRules.PreviewAttackDamage(crocolisk, yeti) == 2, "a plain attack deals its ATK");
        Check(CombatRules.PreviewLethalDamage(yeti) == 5, "a minion dies to its Health");
        Check(CombatRules.PreviewAttackDamage(yeti, crocolisk) == 4, "the counterattack is previewed the same way");

        Entity.FromCard(owner, Cards.FromId("EDR_480"), zone: owner.BoardZone);
        Check(CombatRules.PreviewAttackDamage(crocolisk, yeti) == 2 * crocolisk.AttackDamage,
            "Goldrinn doubles the Beast's hit, the client's ATK alone missed it");

        yeti.HasDivineShield = true;
        Check(CombatRules.PreviewAttackDamage(crocolisk, yeti) == 0, "a Divine Shield takes no damage");
        yeti.HasDivineShield = false;
        yeti.IsImmune = true;
        Check(CombatRules.PreviewAttackDamage(crocolisk, yeti) == 0, "an Immune minion takes no damage");
        yeti.IsImmune = false;

        enemy.Hero.Armor = 3;
        Check(CombatRules.PreviewLethalDamage(enemy.Hero) == enemy.Hero.Health + 3, "a hero dies to Health and Armor");
    }

    private static void Check(bool value, string message) { if (!value) throw new Exception(message); }
}
