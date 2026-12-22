using System;
using System.Collections.Generic;
using System.Linq;
using SabberStoneCore.Enums;
using SabberStoneCore.Kettle;
using SabberStoneCore.Model;
using SabberStoneCore.Model.Entities;
using SabberStoneCore.Tasks.PlayerTasks;
using SabberStoneCore.Tasks.SimpleTasks;

// Splintergraft's Grafted Bark (GILA_BOSS_40p) and her card (GIL_658) play Splintergraft_SpawnToHand, a SpawnToHandSpell
// (37.0.0.254477). That spell takes its block's META_DATA TARGET rows before the new HAND card, sets each target to 0.1
// scale and leaves the scale to the target's own zone move. The chosen minion never moves, so a TARGET naming it left it
// tiny on the board (remix 8.3.1). The chosen minion stays the block-start Target; the TARGET row is not published.
internal static class ChosenCopyHandSpawnProof
{
    internal static void Run()
    {
        var failures = new List<string>();
        foreach (var proof in new (string Name, Action Run)[] {
            ("Grafted Bark publishes no TARGET for the chosen minion", GraftedBark),
            ("Splintergraft's Battlecry publishes no TARGET for the chosen minion", SplintergraftBattlecry),
            ("A damage hero power still publishes its TARGET", Fireblast) })
        {
            try { proof.Run(); Console.WriteLine("PASS " + proof.Name); }
            catch (Exception error) { failures.Add(proof.Name + ": " + error.Message); Console.WriteLine("FAIL " + failures[^1]); }
        }
        Check(failures.Count == 0, string.Join("; ", failures));
        Console.WriteLine("PASS chosen-copy hand spawns: the chosen minion is never a spawn-to-hand spell target");
    }

    private static Minion Summon(Controller owner, string id) => (Minion)Entity.FromCard(owner, Cards.FromId(id), zone: owner.BoardZone);

    private static bool Targets(List<IPowerHistoryEntry> block, int id) =>
        block.OfType<PowerHistoryMetaData>().Any(meta => meta.Type == MetaDataType.TARGET && meta.Info.Contains(id));

    private static PowerHistoryBlockStart Start(Game game, BlockType type, int source, int from) =>
        game.PowerHistory.Full.Skip(from).OfType<PowerHistoryBlockStart>().First(start => start.BlockType == type && start.Source == source);

    private static void GraftedBark()
    {
        var game = TransformFxHistoryProof.Fixture();
        var chosen = Summon(game.Player1, "EX1_506");
        new ReplaceHeroPower(Cards.FromId("GILA_BOSS_40p")).Process(game, game.Player1, game.Player1.Hero, null);
        var power = game.Player1.Hero.HeroPower;
        int hand = game.Player1.HandZone.Count, from = game.PowerHistory.Full.Count;
        Check(game.Process(HeroPowerTask.Any(game.Player1, chosen)), "use Grafted Bark");
        var block = TransformFxHistoryProof.Own(game, BlockType.POWER, power.Id, from);
        Check(!Targets(block, chosen.Id), "the POWER block names the chosen minion in a TARGET row");
        Check(Start(game, BlockType.POWER, power.Id, from).Target == chosen.Id, "the block start keeps the chosen minion");
        Pulse(game, chosen.Id, power.Id, from);
        Check(game.Player1.HandZone.Count == hand + 1, "no copy was added to hand");
        var copy = game.Player1.HandZone.Last();
        Check(copy.Card.Id == chosen.Card.Id && copy[GameTag.ATK] == 2 && copy[GameTag.HEALTH] == 2 && copy.Cost == 2,
            "the copy is not a 2/2 for (2)");
        Check(block.OfType<PowerHistoryFullEntity>().Any(full => full.Entity.Id == copy.Id), "the copy is not created in the block");
    }

    private static void SplintergraftBattlecry()
    {
        var game = TransformFxHistoryProof.Fixture();
        var chosen = Summon(game.Player1, "EX1_506");
        var splintergraft = Entity.FromCard(game.Player1, Cards.FromId("GIL_658"), zone: game.Player1.HandZone);
        int from = game.PowerHistory.Full.Count;
        Check(game.Process(PlayCardTask.Any(game.Player1, splintergraft, chosen)), "play Splintergraft");
        var block = TransformFxHistoryProof.Own(game, BlockType.POWER, splintergraft.Id, from);
        Check(!Targets(block, chosen.Id), "the POWER block names the chosen minion in a TARGET row");
        Pulse(game, chosen.Id, splintergraft.Id, from);
        var copy = game.Player1.HandZone.Last();
        Check(copy.Card.Id == chosen.Card.Id && copy[GameTag.ATK] == 10 && copy[GameTag.HEALTH] == 10, "the copy is not a 10/10");
    }

    // remix 8.74 (in game: Grafted Bark showed nothing on the minion): one pulse on the chosen minion, before the POWER block and
    // not inside it, where it would start the hand spell a second time.
    private static void Pulse(Game game, int chosen, int source, int from)
    {
        var entries = game.PowerHistory.Full.Skip(from).ToList();
        int power = entries.FindIndex(entry => entry is PowerHistoryBlockStart start && start.BlockType == BlockType.POWER && start.Source == source);
        var cues = entries.OfType<PowerHistorySubSpellStart>().Where(cue => cue.Targets.Contains(chosen)).ToList();
        Check(cues.Count == 1 && cues[0].Targets.Count == 1, "one pulse lands on the chosen minion: " + cues.Count);
        Check(entries.IndexOf(cues[0]) < power, "the pulse comes before the POWER block");
    }

    // Control: the exception is by card. Other targeted powers keep the TARGET their spells aim with.
    private static void Fireblast()
    {
        var game = TransformFxHistoryProof.Fixture();
        var victim = Summon(game.Player2, "CS2_182");
        new ReplaceHeroPower(Cards.FromId("CS2_034")).Process(game, game.Player1, game.Player1.Hero, null);
        var power = game.Player1.Hero.HeroPower;
        int from = game.PowerHistory.Full.Count;
        Check(game.Process(HeroPowerTask.Any(game.Player1, victim)), "use Fireblast");
        Check(Targets(TransformFxHistoryProof.Own(game, BlockType.POWER, power.Id, from), victim.Id), "Fireblast lost its TARGET");
    }

    private static void Check(bool value, string message) { if (!value) throw new Exception(message); }
}
