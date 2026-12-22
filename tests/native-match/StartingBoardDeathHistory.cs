using System;
using System.Collections.Generic;
using System.Linq;
using PegasusGame;
using SabberStoneCore.Actions;
using SabberStoneCore.Enums;
using SabberStoneCore.Model;
using SabberStoneCore.Model.Entities;
using EngineZone = SabberStoneCore.Enums.Zone;

internal static partial class Program
{
    // 8.22 bug 2 (Zul'jin's Rumble Run fight, a Shrine on the boss's starting board): a minion left the board and the client
    // kept its slot open, the rest of the row shifted aside. The log's last removal was Freezing Trap on an attacker with a full
    // hand: ReturnToHandBlock moved it straight to the graveyard, outside any death. Retail destroys such a minion in play, so
    // it dies as any minion does; the engine now does that in ReturnToHandBlock for every return.
    //
    // These checks follow what the client is sent: a starting board minion that dies (any slot), a starting Shrine that falls
    // (8.23 bug 21: the board keeps its place, held by the sleeping form, which the client must be told to draw as Dormant
    // until the Shrine wakes up three of its owner's turns later) and an attacker Freezing Trap sends into a full hand. Each time the dead minion leaves
    // the client's PLAY zone, the client's row is the engine's at 1..n, and the full-hand case leaves in a DEATHS block.
    private static void StartingBoardDeathHistory(bool dump = false)
    {
        foreach (int victimSlot in new[] { 0, 1, 2 })
        {
            string name = "starting-board-death-slot" + victimSlot;
            var (match, capture) = StartingBoardMatch(new[] { "CS2_120", "CS2_171", "CS2_182" }, new[] { "CS2_029" });
            var game = match.Game;
            var boss = game.Player2;
            CheckClientRow(capture, boss, name + " (opening)");
            var victim = (Minion)boss.BoardZone[victimSlot];
            PlayFromHand(match, capture, game.Player1.HandZone.First(c => c.Card.Id == "CS2_029"), victim.Id, name);
            Check(victim.Zone == boss.GraveyardZone, name + ": the starting minion died in the engine");
            Check(ClientTag(ClientTags(capture), victim.Id, GameTag.ZONE) == (int)EngineZone.GRAVEYARD,
                name + ": the dead starting minion leaves the client's PLAY zone");
            CheckClientRow(capture, boss, name);
            CheckPlayAdmission(capture, name);
        }
        StartingShrineFalls();
        FullHandReturnHistory(dump);
        Console.WriteLine("PASS a minion that leaves the board (a starting one, a return into a full hand) leaves the client's row and the row "
            + "closes up; a fallen Shrine's place is held by its Dormant form until it wakes up");
    }

    // A Rumble Run champion's starting Shrine that dies leaves its sleeping form in its slot (RumbleRunBosses.Fall), as retail
    // does: the Shrine's printed InvisibleDeathrattle summons its TRLA_xxxt form. 8.33 (the same report as 8.23 bug 21): the
    // sleeping form vanished from the screen and the Shrine came back from nowhere. The form printed DORMANT_VISUAL and
    // UNTOUCHABLE but was never DORMANT, so it reached the client as no other Dormant minion does. It is now Dormant through
    // DormantRules, and these checks follow every Shrine, with and without the client's Dormant FULL_ENTITY hook: the client
    // holds the sleeping form in the Shrine's slot, Dormant, with its countdown, for exactly as long as the engine does; the
    // form is never killed, hidden or moved out of PLAY; and it wakes up in its place as its Shrine (CHANGE_ENTITY).
    private static void StartingShrineFalls()
    {
        var shrines = Cards.All.Where(card => card[GameTag.SHRINE] == 1 && card.Type == CardType.MINION
            && Cards.FromId(card.Id + "t") is { } form && form[GameTag.ALTERNATE_MOUSE_OVER_CARD] == card.AssetId)
            .Select(card => card.Id).OrderBy(id => id, StringComparer.Ordinal).ToList();
        Check(shrines.Count == 28, "fixture: the 28 Rumble Run Shrines with a sleeping form, not " + shrines.Count);
        int index = 0;
        foreach (string id in shrines)
        foreach (bool hook in new[] { false, true })
        {
            int shrineSlot = index++ % 2;
            string name = "shrine-falls " + id + " slot" + shrineSlot + (hook ? " with" : " without") + " the Dormant FULL hook";
            var board = shrineSlot == 0 ? new[] { id, "CS2_120" } : new[] { "CS2_120", id };
            var (match, capture) = StartingBoardMatch(board, new[] { "EX1_279" });
            match.NativeDormantFullInitialization = hook;
            var game = match.Game;
            var boss = game.Player2;
            var shrine = (Minion)boss.BoardZone[shrineSlot];
            PlayFromHand(match, capture, game.Player1.HandZone.First(c => c.Card.Id == "EX1_279"), shrine.Id, name);
            Check(shrine.Zone == boss.GraveyardZone && boss.BoardZone[shrineSlot].Card.Id == id + "t",
                name + ": the Shrine died and its sleeping form took its slot: " + ShowEngineBoard(boss));
            Check(ClientTag(ClientTags(capture), shrine.Id, GameTag.ZONE) == (int)EngineZone.GRAVEYARD,
                name + ": the dead Shrine leaves the client's PLAY zone");
            CheckClientRow(capture, boss, name);

            // The fallen Shrine's place is never empty or ambiguous: Dormant on the client exactly while it sleeps in the engine.
            var sleeper = boss.BoardZone[shrineSlot];
            for (int turn = 0; turn < 3; turn++)
            {
                CheckShrineForm(capture, sleeper, id, asleep: true, name + " after " + turn + " of its owner's turns");
                Check(ClientTag(ClientTags(capture), sleeper.Id, GameTag.TAG_SCRIPT_DATA_NUM_1) == turn,
                    name + ": its text counts " + turn + " turns slept (\"Turns until this revives: " + (3 - turn) + "\")");
                for (int half = 0; half < 2; half++)
                {
                    InvokeProcess(match, SabberStoneCore.Tasks.PlayerTasks.EndTurnTask.Any(game.CurrentPlayer));
                    FlushFieldHistory(match);
                }
                CheckClientRow(capture, boss, name + " turn " + turn);
            }
            Check(boss.BoardZone[shrineSlot] == sleeper && sleeper.Card.Id == id, name + ": the Shrine woke up in its own place");
            CheckShrineForm(capture, sleeper, id, asleep: false, name + " awake");
            CheckSleeperNeverLeaves(capture, sleeper.Id, name);
            CheckPlayAdmission(capture, name);
        }
    }

    private static void CheckShrineForm(Capture capture, Minion shrine, string shrineId, bool asleep, string name)
    {
        var tags = ClientTags(capture);
        int on = asleep ? 1 : 0;
        Check(shrine.Untouchable == asleep && shrine.IsDormant == asleep, name + ": the engine's Shrine is " + (asleep ? "asleep" : "awake"));
        Check(ClientTag(tags, shrine.Id, GameTag.ZONE) == (int)EngineZone.PLAY, name + ": the client keeps it in PLAY");
        Check(ClientCardId(capture, shrine.Id) == (asleep ? shrineId + "t" : shrineId), name + ": the client draws "
            + (asleep ? "the sleeping form" : "the Shrine") + ", not " + ClientCardId(capture, shrine.Id));
        foreach (var tag in new[] { GameTag.DORMANT, GameTag.DORMANT_VISUAL, GameTag.UNTOUCHABLE, GameTag.HIDE_STATS })
            Check(ClientTag(tags, shrine.Id, tag) == on, name + ": the client has " + tag + "=" + on);
        if (!asleep) Check(ClientTag(tags, shrine.Id, GameTag.HEALTH) == shrine.Health && ClientTag(tags, shrine.Id, GameTag.DAMAGE) == 0,
            name + ": the client has its full Health");
    }

    // The card a client entity shows: the name of its last FULL_ENTITY, SHOW_ENTITY or CHANGE_ENTITY.
    private static string ClientCardId(Capture capture, int id)
    {
        string card = null;
        foreach (var e in capture.HistorySnapshots().SelectMany(h => h.List))
        {
            if (e.HasFullEntity && e.FullEntity.Entity == id) card = e.FullEntity.Name;
            if (e.HasShowEntity && e.ShowEntity.Entity == id) card = e.ShowEntity.Name;
            if (e.HasChangeEntity && e.ChangeEntity.Entity == id) card = e.ChangeEntity.Name;
        }
        return card;
    }

    // From its FULL_ENTITY on, the sleeping form is never sent a death, a removal or a hide: no ZONE other than PLAY, no
    // HIDE_ENTITY, no TO_BE_DESTROYED, nothing about it inside a DEATHS block.
    private static void CheckSleeperNeverLeaves(Capture capture, int id, string name)
    {
        var open = new Stack<HistoryBlock.Type>();
        bool created = false;
        foreach (var e in capture.HistorySnapshots().SelectMany(h => h.List))
        {
            if (e.HasPowerStart) { open.Push(e.PowerStart.Type); continue; }
            if (e.HasPowerEnd) { if (open.Count > 0) open.Pop(); continue; }
            if (e.HasFullEntity && e.FullEntity.Entity == id) { created = true; continue; }
            if (!created) continue;
            Check(!(e.HasHideEntity && e.HideEntity.Entity == id), name + ": the sleeping form is never hidden");
            if (!e.HasTagChange || e.TagChange.Entity != id) continue;
            var tag = (GameTag)e.TagChange.Tag;
            Check(!(tag == GameTag.ZONE && e.TagChange.Value != (int)EngineZone.PLAY), name + ": the sleeping form never leaves PLAY");
            Check(!(tag == GameTag.TO_BE_DESTROYED && e.TagChange.Value != 0), name + ": the sleeping form is never destroyed");
            Check(!open.Contains(HistoryBlock.Type.DEATHS), name + ": nothing about the sleeping form is in a DEATHS block (" + tag + ")");
        }
        Check(created, name + ": the client was given the sleeping form");
    }

    // Freezing Trap sends an attacker back to a full hand: it is destroyed in play, in a DEATHS block, and its Deathrattle runs
    // (Loot Hoarder draws, and the full hand burns the card).
    private static void FullHandReturnHistory(bool dump)
    {
        foreach (int attackerSlot in new[] { 0, 1, 2 })
        {
            string name = "full-hand-return-slot" + attackerSlot;
            var (match, capture) = StartingBoardMatch(new[] { "CS2_120" }, null);
            var game = match.Game;
            var human = game.Player1;
            var boss = game.Player2;
            var row = new List<Minion>();
            foreach (string id in new[] { "EX1_096", "CS2_120", "CS2_182" })
            {
                var m = (Minion)SabberStoneCore.Model.Entities.Entity.FromCard(human, Cards.FromId(id));
                Generic.SummonBlock(game, m, -1, null);
                row.Add(m);
            }
            var trap = (SabberStoneCore.Model.Entities.Spell)SabberStoneCore.Model.Entities.Entity.FromCard(boss, Cards.FromId("EX1_611"));
            trap.Power.Trigger?.Activate(trap);
            boss.SecretZone.Add(trap);
            while (!human.HandZone.IsFull) Generic.DrawCard(human, Cards.FromId("CS2_231"));
            game.DeathProcessingAndAuraUpdate();
            foreach (var m in row) { m.IsExhausted = false; m.NumAttacksThisTurn = 0; }
            FlushFieldHistory(match);
            var attacker = row[attackerSlot];
            int deck = human.DeckZone.Count, bossHealth = boss.Hero.Health, cursor = capture.WirePackets.Count;
            InvokeProcess(match, SabberStoneCore.Tasks.PlayerTasks.MinionAttackTask.Any(human, attacker, boss.Hero));
            FlushFieldHistory(match);
            if (dump) DumpRows(capture, cursor);
            Check(attacker.Zone == human.GraveyardZone && boss.Hero.Health == bossHealth && trap.Zone == boss.GraveyardZone,
                name + ": Freezing Trap stopped the attack and the full hand destroyed the attacker");
            Check(human.HandZone.IsFull && human.HandZone.All(c => c.Id != attacker.Id), name + ": the attacker never joined the hand");
            if (attacker.Card.Id == "EX1_096")
                Check(human.DeckZone.Count == deck - 1, name + ": Loot Hoarder's Deathrattle drew (and burned) a card");
            Check(ZoneRowBlock(capture, cursor, attacker.Id, EngineZone.GRAVEYARD) == HistoryBlock.Type.DEATHS,
                name + ": the attacker leaves the board in a DEATHS block, not " + ZoneRowBlock(capture, cursor, attacker.Id, EngineZone.GRAVEYARD));
            Check(ClientTag(ClientTags(capture), attacker.Id, GameTag.ZONE) == (int)EngineZone.GRAVEYARD,
                name + ": the destroyed attacker leaves the client's PLAY zone");
            CheckClientRow(capture, human, name);
            CheckPlayAdmission(capture, name);
        }
    }

    private static (NativeMatch Match, Capture Capture) StartingBoardMatch(string[] npcBoard, string[] playerHand)
    {
        var encounter = new EncounterSpec {
            PlayerHero = "HERO_08", PlayerDeck = MageRunDeck.Split(','), PlayerStartingHealth = 30, PlayerHand = playerHand,
            NpcHero = "LOOTA_BOSS_18h", NpcDeck = GiantRatDeck.Split(','), NpcBoard = npcBoard,
            NpcCoin = false, FirstPlayer = 1, MissionId = 2663,
        };
        var capture = new Capture();
        var match = new NativeMatch(capture.Send, "mage", "warrior", 4242) {
            Encounter = encounter, DebugScenario = DebugScenario.Parse("humanMana=10\nhumanSeat=first"), BotTrace = _ => { },
        };
        match.Start();
        match.SendChoices(capture.Last<EntityChoices>(17).Id, new List<int>());
        return (match, capture);
    }

    private static void PlayFromHand(NativeMatch match, Capture capture, IPlayable card, int target, string name)
    {
        var options = capture.Last<AllOptions>(14);
        int play = options.Options.FindIndex(option => option.MainOption?.Id == card.Id);
        Check(play >= 0, name + ": " + card.Card.Id + " is offered");
        match.SendOption(options.Id, play, target, -1, 0);
    }

    // The client's view of the history: every entity's last tags, as FULL_ENTITY, SHOW_ENTITY, CHANGE_ENTITY and TAG_CHANGE
    // rows leave them.
    private static Dictionary<int, Dictionary<int, int>> ClientTags(Capture capture)
    {
        var tags = new Dictionary<int, Dictionary<int, int>>();
        Dictionary<int, int> Of(int id) => tags.TryGetValue(id, out var t) ? t : tags[id] = new Dictionary<int, int>();
        foreach (var e in capture.HistorySnapshots().SelectMany(h => h.List))
        {
            if (e.HasFullEntity) foreach (var t in e.FullEntity.Tags) Of(e.FullEntity.Entity)[t.Name] = t.Value;
            if (e.HasShowEntity) foreach (var t in e.ShowEntity.Tags) Of(e.ShowEntity.Entity)[t.Name] = t.Value;
            if (e.HasChangeEntity) foreach (var t in e.ChangeEntity.Tags) Of(e.ChangeEntity.Entity)[t.Name] = t.Value;
            if (e.HasTagChange) Of(e.TagChange.Entity)[e.TagChange.Tag] = e.TagChange.Value;
        }
        return tags;
    }

    private static int ClientTag(Dictionary<int, Dictionary<int, int>> tags, int id, GameTag tag) =>
        tags.TryGetValue(id, out var t) && t.TryGetValue((int)tag, out int v) ? v : 0;

    // The innermost block around the row that moves the entity into the zone (null: no such row, or outside any block).
    private static HistoryBlock.Type? ZoneRowBlock(Capture capture, int cursor, int id, EngineZone zone)
    {
        var open = new Stack<HistoryBlock.Type>();
        foreach (var e in capture.HistorySnapshots(cursor).SelectMany(h => h.List))
        {
            if (e.HasPowerStart) open.Push(e.PowerStart.Type);
            else if (e.HasPowerEnd && open.Count > 0) open.Pop();
            else if (e.HasTagChange && e.TagChange.Entity == id && e.TagChange.Tag == (int)GameTag.ZONE && e.TagChange.Value == (int)zone)
                return open.Count > 0 ? open.Peek() : (HistoryBlock.Type?)null;
        }
        return null;
    }

    // The client's row of the player equals the engine's: the same minions, in the same order, at 1..n.
    private static void CheckClientRow(Capture capture, Controller owner, string name)
    {
        var tags = ClientTags(capture);
        var row = tags.Where(t => ClientTag(tags, t.Key, GameTag.ZONE) == (int)EngineZone.PLAY
                && ClientTag(tags, t.Key, GameTag.CONTROLLER) == owner.PlayerId
                && owner.Game.IdEntityDic.TryGetValue(t.Key, out var e) && e is Minion)
            .Select(t => (Id: t.Key, Position: ClientTag(tags, t.Key, GameTag.ZONE_POSITION))).OrderBy(p => p.Position).ToList();
        string shown = "client=" + string.Join(",", row.Select(p => owner.Game.IdEntityDic[p.Id].Card.Id + "#" + p.Id + "@" + p.Position))
            + " engine=" + ShowEngineBoard(owner);
        Check(row.Select(p => p.Id).SequenceEqual(owner.BoardZone.Select(m => m.Id)), name + ": the client holds the engine's minions in PLAY: " + shown);
        Check(row.Select(p => p.Position).SequenceEqual(Enumerable.Range(1, owner.BoardZone.Count)), name + ": the client's row is 1..n: " + shown);
    }

    private static string ShowEngineBoard(Controller owner) =>
        string.Join(",", owner.BoardZone.Select(m => m.Card.Id + "#" + m.Id + "@" + (m.ZonePosition + 1)));

    private static void DumpRows(Capture capture, int cursor)
    {
        foreach (var e in capture.HistorySnapshots(cursor).SelectMany(h => h.List))
        {
            if (e.HasPowerStart) Console.WriteLine("  BLOCK " + e.PowerStart.Type + " src=" + e.PowerStart.Source + " tgt=" + e.PowerStart.Target);
            else if (e.HasPowerEnd) Console.WriteLine("  END");
            else if (e.HasTagChange) Console.WriteLine("  TAG " + e.TagChange.Entity + " " + (GameTag)e.TagChange.Tag + "=" + e.TagChange.Value);
            else if (e.HasFullEntity) Console.WriteLine("  FULL " + e.FullEntity.Entity);
            else if (e.HasShowEntity) Console.WriteLine("  SHOW " + e.ShowEntity.Entity);
            else if (e.HasHideEntity) Console.WriteLine("  HIDE " + e.HideEntity.Entity);
            else if (e.HasChangeEntity) Console.WriteLine("  CHANGE " + e.ChangeEntity.Entity);
            else if (e.HasMetaData) Console.WriteLine("  META " + e.MetaData.Type + " [" + string.Join(",", e.MetaData.Info) + "]");
        }
    }
}
