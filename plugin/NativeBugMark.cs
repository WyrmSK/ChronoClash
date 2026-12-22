using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using BepInEx.Configuration;
using BepInEx.Logging;
using UnityEngine;

// remix 8.11: the bug mark. The player presses a key (F10 by default; [Diagnostics] BugMarkKey in the plugin's config) when
// something looks wrong, and one BUG_MARK block (BugMarkRules.Block) goes to the BepInEx log, and to the match journal when
// one is open. remix/tools/log_triage.py lists every mark in its "Posibles bugs" section, with the log lines before it.
//
// - In a match: the time, the match id and turn; both players' hands, boards, mana, hero health and armour (the engine's);
//   the hero power with its EXHAUSTED tag and whether the client takes input on it; the options the engine offers the
//   player now; the client's input state (response mode, target / sub-option / choice modes, the held card, a battlecry
//   waiting for its target, the power processor and what blocks it, the play spells it waits on); the last match events.
// - Outside a match: the scene, the run screen, the shop, and the run's state (step, round, offer, map node).
// - The client's own message says "Bug marcado #n" (in a match its gameplay message, elsewhere its status line).
// Every part is read on its own: a part that fails says so in its field, and the mark is written anyway. Never throws.
//
// It also notes the times the turn-end line needs (BugMarkRules.TurnEnd, PLAYER_TURN_END): when each turn began (the match
// events) and the player's last input (ClientBridge's option and choice sends).
internal static class NativeBugMark
{
    private static ManualLogSource log;
    private static KeyCode key = KeyCode.F10;
    private static bool enabled;
    private static int marks;
    private static readonly BugMarkRules.Ring events = new BugMarkRules.Ring();
    private static string eventsMatch;
    private static float turnStartedAt = -1, lastInputAt = -1;

    internal static void Install(ConfigFile config, ManualLogSource logger)
    {
        log = logger;
        try
        {
            string name = config.Bind("Diagnostics", "BugMarkKey", "F10",
                "The key that marks a bug: it writes the match (hands, boards, mana, hero power, options, input state, last events) or the run screen's state to the log as a BUG_MARK block, for remix/tools/log_triage.py. Any Unity KeyCode name (F10, F11, Pause, ...); empty or None turns it off.").Value;
            if (string.IsNullOrWhiteSpace(name) || name.Trim().Equals("None", StringComparison.OrdinalIgnoreCase))
            {
                log.LogInfo("BUG_MARK key off");
                return;
            }
            if (!Enum.TryParse(name.Trim(), true, out KeyCode parsed) || parsed == KeyCode.None)
            {
                log.LogWarning("BUG_MARK key '" + name + "' is not a key name; F10 marks bugs");
                parsed = KeyCode.F10;
            }
            key = parsed;
            enabled = true;
            log.LogInfo("BUG_MARK key " + key);
        }
        catch (Exception error) { log?.LogWarning("BUG_MARK unavailable (no bug key): " + error.Message); }
    }

    // Every frame (OfflineProbe.Update).
    internal static void Tick()
    {
        if (!enabled) return;
        try
        {
            if (InputCollection.GetKeyDown(key)) Mark();
        }
        catch (Exception error) { Soft("tick", error); }
    }

    // ClientBridge's match event sink: the last events for the mark, and when each turn began.
    internal static void NoteEvent(string line)
    {
        try
        {
            string match = ClientBridge.DiagnosticMatchId;
            if (match != eventsMatch) { events.Clear(); eventsMatch = match; turnStartedAt = lastInputAt = -1; }
            events.Add(line);
            if (line != null && line.Contains(" TURN turn=")) turnStartedAt = Time.realtimeSinceStartup;
        }
        catch (Exception) { }
    }

    // ClientBridge.SendOption, before the engine takes it: an End Turn option writes the turn-end line. Never throws.
    internal static void BeforeOption(NativeMatch match, int id, int index)
    {
        try
        {
            float now = Time.realtimeSinceStartup;
            var options = match?.HumanOptions;
            if (options != null && options.Index == id && index >= 0 && index < options.PowerOptionList.Count
                && options.PowerOptionList[index].OptionType == SabberStoneCore.Enums.OptionType.END_TURN)
            {
                var player = match.Game?.Player1;
                int left = options.PowerOptionList.Count(o => o.OptionType != SabberStoneCore.Enums.OptionType.END_TURN);
                float since = Math.Max(turnStartedAt, lastInputAt);
                log?.LogInfo(BugMarkRules.TurnEnd(ClientBridge.DiagnosticMatchId, match.Game?.Turn ?? 0, player?.RemainingMana ?? 0,
                    player?.BaseMana ?? 0, left, since < 0 ? 0 : now - since, turnStartedAt < 0 ? 0 : now - turnStartedAt));
            }
            lastInputAt = now;
        }
        catch (Exception error) { Soft("turn end", error); }
    }

    // ClientBridge.SendChoices: a pick is input too.
    internal static void NoteInput()
    {
        try { lastInputAt = Time.realtimeSinceStartup; } catch (Exception) { }
    }

    private static void Mark()
    {
        int number = ++marks;
        var fields = new List<KeyValuePair<string, string>>();
        string summary;
        DateTime now = DateTime.Now;
        Add(fields, "time", () => now.ToString("yyyy-MM-dd HH:mm:ss", CultureInfo.InvariantCulture) + " (utc " + DateTime.UtcNow.ToString("HH:mm:ss", CultureInfo.InvariantCulture) + ")");
        NativeMatch match = ClientBridge.LiveMatch;
        if (match != null)
        {
            summary = "match " + (ClientBridge.DiagnosticMatchId ?? "-") + " turn " + Read(() => match.Game.Turn.ToString(CultureInfo.InvariantCulture));
            InMatch(fields, match);
        }
        else
        {
            summary = "outside a match (scene " + Read(() => SceneMgr.Get()?.GetMode().ToString()) + ")";
            OutsideMatch(fields);
        }
        try
        {
            log?.LogMessage(BugMarkRules.Block(number, summary, fields));
            if (ClientBridge.MatchJournalEnabled)
            {
                var row = new Dictionary<string, object> { { "event", BugMarkRules.Tag }, { "mark", number }, { "summary", summary } };
                foreach (var field in fields) row["mark." + field.Key] = field.Value;
                ClientBridge.RecordFx(row);
            }
        }
        catch (Exception error) { Soft("write", error); }
        Tell(number, match != null);
    }

    private static void InMatch(List<KeyValuePair<string, string>> fields, NativeMatch match)
    {
        Add(fields, "match", () => (ClientBridge.DiagnosticMatchId ?? "-") + ", engine turn " + match.Game.Turn + ", client turn " + GameState.Get()?.GetTurn()
            + ", " + (GameState.Get()?.IsFriendlySidePlayerTurn() == true ? "the player's turn" : "the opponent's turn"));
        Add(fields, "player", () => EnginePlayer(match.Game.Player1));
        Add(fields, "player hand", () => Hand(match.Game.Player1));
        Add(fields, "player board", () => Board(match.Game.Player1));
        Add(fields, "opponent", () => EnginePlayer(match.Game.Player2));
        Add(fields, "opponent hand", () => Hand(match.Game.Player2));
        Add(fields, "opponent board", () => Board(match.Game.Player2));
        Add(fields, "hero power", () => HeroPower(match.Game.Player1));
        Add(fields, "options", () => Options(match));
        Add(fields, "input", ClientInput);
        Add(fields, "processor", Processor);
        Add(fields, "last events", () => events.Lines.Count == 0 ? "none" : string.Join(" | ", events.Lines));
    }

    private static string EnginePlayer(SabberStoneCore.Model.Entities.Controller player)
    {
        var hero = player.Hero;
        string text = hero.Card.Name + " (" + hero.Card.Id + "): health " + hero.Health + ", armour " + hero.Armor + ", attack " + hero.AttackDamage
            + "; mana " + player.RemainingMana + "/" + player.BaseMana + (player.OverloadLocked > 0 ? " (" + player.OverloadLocked + " locked)" : "")
            + "; hand " + player.HandZone.Count + ", deck " + player.DeckZone.Count + ", secrets " + player.SecretZone.Count(c => c.IsSecret);
        if (hero.Weapon != null) text += "; weapon " + hero.Weapon.Card.Name + " " + hero.Weapon.AttackDamage + "/" + hero.Weapon.Durability;
        return text;
    }

    private static string Hand(SabberStoneCore.Model.Entities.Controller player) => player.HandZone.Count == 0 ? "empty"
        : string.Join(", ", player.HandZone.Select(card => card.Card.Id + "(" + card.Card.Name + ")#" + card.Id + " cost " + card.Cost));

    private static string Board(SabberStoneCore.Model.Entities.Controller player)
    {
#if ENGINE_SOURCE
        var cards = player.BoardZone.Slots.ToList();
#else
        var cards = player.BoardZone.ToList();
#endif
        if (cards.Count == 0) return "empty";
        return string.Join(", ", cards.Select(card =>
        {
            string text = card.Card.Id + "(" + card.Card.Name + ")#" + card.Id;
            if (card is SabberStoneCore.Model.Entities.Minion minion)
            {
                text += " " + minion.AttackDamage + "/" + minion.Health;
                var marks = new List<string>();
                if (minion.HasTaunt) marks.Add("taunt");
                if (minion.HasDivineShield) marks.Add("shield");
                if (minion.HasStealth) marks.Add("stealth");
                if (minion.IsFrozen) marks.Add("frozen");
                if (minion.CanAttack) marks.Add("can attack");
                if (marks.Count > 0) text += " [" + string.Join(" ", marks) + "]";
            }
            return text;
        }));
    }

    private static string HeroPower(SabberStoneCore.Model.Entities.Controller player)
    {
        var power = player.Hero.HeroPower;
        string text = "engine " + power.Card.Id + "(" + power.Card.Name + ")#" + power.Id + " cost " + power.Cost + (power.IsExhausted ? " EXHAUSTED" : " ready");
        try
        {
            var front = GameState.Get();
            var card = front?.GetFriendlySidePlayer()?.GetHeroPowerCard();
            var entity = card?.GetEntity();
            if (entity == null) return text + "; client: no hero power card";
            text += "; client " + entity.GetCardId() + "#" + entity.GetEntityId() + " EXHAUSTED=" + entity.GetTag(GAME_TAG.EXHAUSTED)
                + ", input " + (card.IsInputEnabled() ? "enabled" : "DISABLED") + ", valid option " + (front.IsValidOption(entity) ? "yes" : "no");
        }
        catch (Exception error) { text += "; client: " + error.GetType().Name + " " + error.Message; }
        return text;
    }

    private static string Options(NativeMatch match)
    {
        var options = match.HumanOptions;
        if (options == null) return "none offered (not the player's turn, or a choice is open)";
        var front = GameState.Get();
        string Name(int id)
        {
            if (id <= 0) return "-";
            var entity = front?.GetEntity(id);
            return entity == null ? "#" + id : entity.GetCardId() + "(" + entity.GetName() + ")#" + id;
        }
        return "id " + options.Index + ": " + string.Join(", ", options.PowerOptionList.Select((option, i) =>
            i + " " + option.OptionType + (option.MainOption == null ? "" : " " + Name(option.MainOption.EntityId))
            + (option.MainOption?.Targets?.Count > 0 ? " targets " + option.MainOption.Targets.Count : "")
            + (option.SubOptions.Count > 0 ? " sub-options " + option.SubOptions.Count : "")));
    }

    private static string ClientInput()
    {
        var front = GameState.Get();
        if (front == null) return "no game state";
        var input = InputManager.Get();
        var held = input?.GetHeldCard();
        var battlecry = input?.GetBattlecrySourceCard();
        return "response " + front.GetResponseMode() + ", target mode " + front.IsInTargetMode() + ", sub-option mode " + front.IsInSubOptionMode()
            + ", choice mode " + front.IsInChoiceMode() + ", choices open " + (front.GetFriendlyEntityChoices() != null || ChoiceCardMgr.Get()?.HasChoices() == true)
            + ", held card " + (held?.GetEntity()?.GetCardId() ?? "none") + ", battlecry waiting " + (battlecry?.GetEntity()?.GetCardId() ?? "none")
            + ", mulligan " + (front.IsMulliganManagerActive() ? "active" : "no") + ", busy " + BlockingDiagnostics.Get(front, "m_busy");
    }

    private static string Processor()
    {
        var front = GameState.Get();
        var processor = front?.GetPowerProcessor();
        if (processor == null) return "none";
        var task = processor.GetCurrentTaskList();
        string text = "task list " + (task == null ? "none" : task.GetId() + " (" + task.GetBlockType() + ")") + ", queue " + (processor.GetPowerQueue()?.Count ?? 0);
        var blocking = BlockingDiagnostics.Read(front);
        foreach (string name in new[] { "blockingCauses", "blockingSpells", "blockingSpellControllers" })
            if (blocking.TryGetValue(name, out object value) && value is string detail && detail.Length > 0) text += "; " + name + " " + detail;
        return text;
    }

    private static void OutsideMatch(List<KeyValuePair<string, string>> fields)
    {
        Add(fields, "scene", () => SceneMgr.Get()?.GetMode() + (SceneMgr.Get()?.IsTransitioning() == true ? " (changing)" : ""));
        Add(fields, "screen", () => "run screen " + (NativeRunRemixUI.OnRunScreen ? "up" : "not up") + ", shop " + (NativeRunShop.IsOpen ? "open" : "closed"));
        Add(fields, "run", () =>
        {
            RunDefinition definition = NativeRunModes.Current;
            RunState run = definition == null ? null : LocalLadder.Profile?.RunOf(definition);
            if (run == null) return "no run" + (definition == null ? "" : " (" + definition.Id + ")");
            string text = definition.Id + ": " + run.Status + ", step " + run.Step + ", round " + run.Round + ", " + run.Class + " " + run.Hero
                + ", deck " + run.Deck.Count + ", passives " + run.Passives.Count + ", next boss " + (run.NextBoss ?? "-");
            if (run.Remix != null)
            {
                text += ", health " + run.Remix.Health + ", wallet " + (run.Remix.Wallet.Count == 0 ? "-" : string.Join(" ", run.Remix.Wallet.Select(w => w.Key + "=" + w.Value)));
                if (run.Remix.Map) text += ", map node " + (run.Remix.MapVisits.Count == 0 ? "start" : run.Remix.MapVisits.Last().ToString(CultureInfo.InvariantCulture))
                    + " (" + run.Remix.MapVisits.Count + " visited)";
                if (run.Remix.Shop != null) text += ", shop visit " + run.Remix.Shop.Visit + " tab " + run.Remix.Shop.Tab + " page " + run.Remix.Shop.Page
                    + (run.Remix.Shop.Lab ? " (lab)" : "");
                if (!string.IsNullOrEmpty(run.Remix.Anomaly)) text += ", anomaly " + run.Remix.Anomaly;
            }
            if (run.PendingRewards.Count > 0) text += ", pending " + string.Join(" ", run.PendingRewards);
            if (run.Offer != null) text += ", offer " + run.Offer.Kind + ": " + string.Join(" | ", run.Offer.Options.Select(o => string.Join(" ", o.Cards)));
            return text;
        });
        Add(fields, "last match events", () => events.Lines.Count == 0 ? "none" : string.Join(" | ", events.Lines));
    }

    private static void Add(List<KeyValuePair<string, string>> fields, string name, Func<string> read) =>
        fields.Add(new KeyValuePair<string, string>(name, Read(read)));

    private static string Read(Func<string> read)
    {
        try { return read() ?? "-"; }
        catch (Exception error) { return "unreadable (" + error.GetType().Name + ": " + error.Message + ")"; }
    }

    // The client's own message: in a match its gameplay message, elsewhere its status line.
    private static void Tell(int number, bool inMatch)
    {
        try
        {
            bool spanish = (LocalNativeText.ClientLocale() ?? "").StartsWith("es", StringComparison.OrdinalIgnoreCase);
            string text = (spanish ? "Bug marcado #" : "Bug marked #") + number;
            var gameplay = inMatch ? GameplayErrorManager.Get() : null;
            if (gameplay != null) gameplay.DisplayMessage(text);
            else UIStatus.Get()?.AddInfo(text);
        }
        catch (Exception error) { Soft("message", error); }
    }

    private static void Soft(string what, Exception error)
    {
        try { log?.LogWarning("BUG_MARK " + what + " failed: " + error.GetType().Name + ": " + error.Message); } catch (Exception) { }
    }
}
