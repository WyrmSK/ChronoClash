using System;
using System.Collections.Generic;
using System.Linq;
using SabberStoneCore.Actions;
using SabberStoneCore.Enums;
using SabberStoneCore.Kettle;
using SabberStoneCore.Model;
using SabberStoneCore.Model.Entities;
using SabberStoneCore.Tasks.PlayerTasks;

// remix 8.33. Completing the Priest questline (SW_433t2, Illuminate the Void) froze the match: the client's
// QuestCompleteSpell stayed in its Death state for good. The spell takes the first FULL_ENTITY of the quest's completion
// block (TRIGGER, keyword QUEST or QUESTLINE) as the reward, and plays only when that card is the one the quest names
// (QUEST_REWARD_DATABASE_ID). It then runs the block's tasks up to that FULL_ENTITY and waits until the card has an actor,
// unless the reward is in SETASIDE. A card only gets an actor in a zone, so a named reward published with no ZONE and moved
// to the hand by a later TAG_CHANGE (the questline's last reward came that way) never gets one, and the spell waits for ever.
// Retail and QuestRules.GrantCardReward publish the reward in the hand on its FULL_ENTITY.
// This sweeps every quest the engine defines, each questline stage included: complete it, and whenever the first
// FULL_ENTITY of the completion block is the named reward, that FULL_ENTITY carries the zone the reward ends in.
internal static class QuestlineRewardHistoryProof
{
    private static readonly (string First, string Reward)[] Questlines = {
        ("SW_028", "SW_028t5"), ("SW_031", "SW_031t7"), ("SW_052", "SW_052t3"), ("SW_091", "SW_091t4"), ("SW_313", "SW_313t4"),
        ("SW_322", "SW_322t4"), ("SW_428", "SW_428t4"), ("SW_433", "SW_433t3"), ("SW_450", "SW_450t4") };

    internal static void Run()
    {
        var failures = new List<string>();
        int stages = 0, sweep = 0;
        // Every questline, stage by stage, through the real stage hand-over; its last reward must be named in the hand.
        foreach (var (first, reward) in Questlines)
        {
            try { stages += Questline(first, reward); }
            catch (Exception error) { failures.Add(first + ": " + error.Message); }
        }
        // Every other quest the engine defines: whatever the first FULL_ENTITY of its completion is, a named reward has its zone.
        foreach (var card in Cards.All.Where(c => (c[GameTag.QUEST] != 0 || c[QuestRules.QuestlineTag] != 0)
            && QuestDefinition.TryGet(c.AssetId, out _) && !Questlines.Any(q => c.Id.StartsWith(q.First, StringComparison.Ordinal))))
        {
            try { Complete(card.Id, out _, out _); sweep++; }
            catch (Exception error) { failures.Add(card.Id + ": " + (error is InvalidOperationException ? error.Message : error.ToString())); }
        }
        Check(failures.Count == 0, string.Join("\n", failures));
        Console.WriteLine($"PASS questline rewards: {Questlines.Length} questlines ({stages} stages) and {sweep} other quests publish a named reward in its zone");
    }

    private static int Questline(string first, string reward)
    {
        string id = first;
        int stage = 0;
        while (id != null)
        {
            stage++;
            var game = Complete(id, out var quest, out var named);
            var next = quest.Controller.SecretZone.ModernQuests.FirstOrDefault();
            if (next == null)
            {
                Check(named?.Card.Id == reward, first + ": the last stage " + id + " opens its completion with " + reward
                    + ", got " + (named?.Card.Id ?? "no named reward"));
                Check(named.Zone == quest.Controller.HandZone, first + ": " + reward + " is in the hand");
            }
            id = next?.Card.Id;
            Check(stage <= 3, first + ": more than three stages");
        }
        Check(stage == 3, first + ": three stages, got " + stage);
        return stage;
    }

    // Installs the quest for Player 1 with one step left, completes it, and checks the completion block. Returns the named
    // reward if the block opens with it.
    private static Game Complete(string id, out Spell quest, out IPlayable named)
    {
        var game = TransformFxHistoryProof.Fixture();
        var me = game.Player1;
        while (me.HandZone.Count > 3) me.SetasideZone.Add(me.HandZone.Remove(me.HandZone[0]));
        quest = (Spell)Entity.FromCard(me, Cards.FromId(id), zone: me.HandZone);
        me.UsedMana = 0;
        Check(game.Process(PlayCardTask.Any(me, quest)), id + " plays");
        // A quest group (TLC_817) sets its parts instead: complete the first.
        if (quest.Zone != me.SecretZone && me.SecretZone.ModernQuests.Count != 0) quest = me.SecretZone.ModernQuests[0];
        Check(quest.Zone == me.SecretZone, id + " is set");
        Check(QuestDefinition.TryGet(quest.Card.AssetId, out var definition), id + " has a quest definition");
        int from = game.PowerHistory.Full.Count;
        QuestRules.Advance(quest, quest.QuestTotalProgress - quest.QuestProgress);
        game.DeathProcessingAndAuraUpdate();
        for (int picks = 0; me.Choice != null && picks < 4; picks++) game.Process(ChooseTask.Pick(me, me.Choice.Choices[0]));
        Check(definition.Repeatable || quest.Zone != me.SecretZone, id + " leaves the Secret zone once complete");
        var block = CompletionBlock(game, quest.Id, from, id);
        named = null;
        var full = block.OfType<PowerHistoryFullEntity>().FirstOrDefault();
        int rewardDbf = quest.Card[GameTag.QUEST_REWARD_DATABASE_ID];
        if (full == null || rewardDbf == 0 || !game.IdEntityDic.TryGetValue(full.Entity.Id, out var created)
            || created.Card.AssetId != rewardDbf) return game;
        named = (IPlayable)created;
        full.Entity.Tags.TryGetValue(GameTag.ZONE, out int zone);
        Check(zone != (int)Zone.INVALID, id + ": the named reward " + created.Card.Id + " #" + created.Id
            + " is published with no zone, so the client's quest-complete animation waits for ever for its actor");
        Check(zone == (int)Zone.SETASIDE || zone == created[GameTag.ZONE], id + ": the named reward " + created.Card.Id
            + " is published in " + (Zone)zone + " but ends in " + (Zone)created[GameTag.ZONE]);
        return game;
    }

    // The entries of the completion block (TRIGGER, effect index 0, keyword QUEST or QUESTLINE), nested blocks left out:
    // the task list the client hands to QuestCompleteSpell.
    private static List<IPowerHistoryEntry> CompletionBlock(Game game, int source, int from, string id)
    {
        var result = new List<IPowerHistoryEntry>();
        int depth = 0;
        foreach (var entry in game.PowerHistory.Full.Skip(from))
        {
            if (depth == 0)
            {
                if (entry is PowerHistoryBlockStart start && start.BlockType == BlockType.TRIGGER && start.Source == source
                    && start.EffectIndex == 0 && (start.TriggerKeyword == (int)GameTag.QUEST || start.TriggerKeyword == (int)QuestRules.QuestlineTag))
                    depth = 1;
                continue;
            }
            if (entry is PowerHistoryBlockStart) { depth++; continue; }
            if (entry is PowerHistoryBlockEnd && --depth == 0) return result;
            if (depth == 1) result.Add(entry);
        }
        throw new Exception(id + ": no complete completion block (TRIGGER, keyword QUEST or QUESTLINE)");
    }

    private static void Check(bool condition, string message)
    {
        if (!condition) throw new InvalidOperationException(message);
    }
}
