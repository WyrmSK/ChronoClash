using System.Diagnostics;
using System.Text.Json;
using SabberStoneCore.Actions;
using SabberStoneCore.Enums;
using SabberStoneCore.Model;
using SabberStoneCore.Model.Entities;
using SabberStoneCore.Tasks.PlayerTasks;

// remix 12/12: every card of the remix pool (remix/pool/picks), played every way the engine offers (each target, each Choose One
// half, a trade or forge) on two boards: a full one (weapons equipped, held and in the deck, minions on both sides, one of them
// damaged) and an empty one. After each play the first choice is taken until none is left, the ready minions attack, both
// players end a turn, and the game is cloned and saved and loaded. Any exception, a legal option the engine refuses, a minion
// left on the board with no Health, or a snapshot that does not load is a failure, printed with the card and the option.
// `--remix-pool-stress [ID,ID...]` runs it (all picks, or the listed ids); it is not part of --full: it takes minutes and its
// job is to find new failures, not to pin known ones.
// Crash checks miss a trigger that silently does nothing (a death, summon or draw handler reading an event that is not set).
// Each play is therefore followed by a draw, a summon on each side, a minion and a spell played, 1 damage to each friendly minion
// and a death on each side, the card under test attacks first, and
// the history's TRIGGER blocks with an effect are credited to the card (or the card that created the enchantment). A card
// whose text says "after", "whenever" or "when" and whose trigger never acted in any of its plays is listed as a NOTE: many
// are conditions the scenario does not meet (a Fire spell, a Murloc), so the list is for reading, not a failure.
internal static class RemixPoolStressProof
{
    internal static int Run(string[] only = null)
    {
        var clock = Stopwatch.StartNew();
        var ids = only != null && only.Length > 0 ? only.ToList() : Picks();
        var failures = new List<string>();
        int cards = 0, plays = 0;
        var bases = new Dictionary<(CardClass, bool), Game>();
        var acted = new Dictionary<string, int>(StringComparer.Ordinal);
        var watched = new List<string>();
        foreach (string id in ids)
        {
            Card card;
            try { card = Cards.FromId(id); } catch (KeyNotFoundException) { failures.Add(id + ": not in the engine"); continue; }
            if (card == null || !card.Implemented) { failures.Add(id + ": not implemented"); continue; }
            cards++;
            if (Triggered(card)) { watched.Add(id); acted.TryAdd(id, 0); }
            var cls = card.Class is CardClass.DRUID or CardClass.HUNTER or CardClass.MAGE or CardClass.PALADIN or CardClass.PRIEST
                or CardClass.ROGUE or CardClass.SHAMAN or CardClass.WARLOCK or CardClass.WARRIOR ? card.Class : CardClass.MAGE;
            foreach (bool rich in new[] { true, false })
            {
                if (!bases.TryGetValue((cls, rich), out var start)) bases[(cls, rich)] = start = Board(cls, rich);
                List<(int Index, string Label)> options;
                try
                {
                    var probe = start.CloneExact(history: true);
                    var held = Generic.DrawCard(probe.Player1, card);
                    options = Of(probe, held).Select((o, i) => (i, Label(o))).Take(8).ToList();
                }
                catch (Exception e) { failures.Add(id + (rich ? " full" : " empty") + ": options: " + Short(e)); continue; }
                foreach (var (index, label) in options)
                {
                    plays++;
                    string where = id + (rich ? " full" : " empty") + " [" + label + "]";
                    string step = "play";
                    try
                    {
                        var game = start.CloneExact(history: true);
                        var me = game.Player1;
                        var held = Generic.DrawCard(me, card);
                        var option = Of(game, held)[index];
                        if (!game.Process(option)) { failures.Add(where + ": the legal option was refused"); continue; }
                        step = "choices"; Settle(game);
                        step = "check"; Invariants(game, where, failures);
                        step = "events"; Events(game, me); Settle(game);
                        step = "attacks";
                        // The newest minion (the card under test) is readied and attacks first.
                        foreach (var ready in me.BoardZone.Where(m => m.Card.Id == card.Id)) ready.IsExhausted = false;
                        for (int i = 0; i < 3 && game.State == State.RUNNING && game.CurrentPlayer == me; i++)
                        {
                            var attack = me.Options().Where(t => t.PlayerTaskType == PlayerTaskType.MINION_ATTACK || t.PlayerTaskType == PlayerTaskType.HERO_ATTACK)
                                .OrderByDescending(t => t.Source?.Card.Id == card.Id).ThenByDescending(t => t.Source?.Id ?? 0).FirstOrDefault();
                            if (attack == null || !game.Process(attack)) break;
                            Settle(game);
                        }
                        for (int turn = 0; turn < 2 && game.State == State.RUNNING; turn++)
                        {
                            step = "end turn " + turn; Settle(game);
                            if (game.CurrentPlayer.Choice == null && !game.Process(EndTurnTask.Any(game.CurrentPlayer))) { failures.Add(where + ": end turn refused"); break; }
                            Settle(game);
                        }
                        step = "check after turns"; Invariants(game, where, failures);
                        Credit(game, card, acted);
                        if (game.State != State.RUNNING) continue;
                        step = "clone"; game.CloneExact(history: true);
                        step = "snapshot"; var loaded = Game.LoadSnapshot(game.SaveSnapshot());
                        if (loaded.Player1.BoardZone.Count != game.Player1.BoardZone.Count || loaded.Player2.BoardZone.Count != game.Player2.BoardZone.Count)
                            failures.Add(where + ": the loaded snapshot has other boards");
                    }
                    catch (Exception e) { failures.Add(where + ": " + step + ": " + Short(e)); }
                }
            }
        }
        foreach (string failure in failures) Console.WriteLine("FAIL " + failure);
        var silent = watched.Where(id => acted[id] == 0).ToList();
        foreach (string id in silent) Console.WriteLine("NOTE trigger never acted: " + id + " " + Cards.FromId(id).Name);
        Console.WriteLine("NOTE " + silent.Count + " of " + watched.Count + " cards with a trigger in their text never acted");
        Console.WriteLine((failures.Count == 0 ? "PASS" : "FAIL") + " remix pool stress: " + cards + " cards, " + plays + " plays, "
            + failures.Count + " failures, " + (int)clock.Elapsed.TotalSeconds + " s");
        return failures.Count == 0 ? 0 : 1;
    }

    private static List<string> Picks()
    {
        // engine/SabberStoneCore/src is three folders below the repository root.
        string root = Path.GetFullPath(Path.Combine(UntouchableBoardSourceCheck.EngineSrc(), "..", "..", ".."));
        var ids = new List<string>();
        foreach (string path in Directory.GetFiles(Path.Combine(root, "remix", "pool", "picks"), "*.json").OrderBy(p => p, StringComparer.Ordinal))
            using (var doc = JsonDocument.Parse(File.ReadAllText(path)))
                foreach (var pick in doc.RootElement.GetProperty("picks").EnumerateArray())
                    ids.Add(pick.GetProperty("id").GetString());
        return ids.Distinct().ToList();
    }

    private static List<PlayerTask> Of(Game game, IPlayable held)
    {
        var me = game.Player1;
        me.BaseMana = 10; me.UsedMana = 0; me.TemporaryMana = 0;
        return me.Options().Where(t => t.Source?.Id == held.Id
            && t.PlayerTaskType is PlayerTaskType.PLAY_CARD or PlayerTaskType.TRADE_CARD or PlayerTaskType.PREPARE_CARD).ToList();
    }

    private static string Label(PlayerTask task) => task.PlayerTaskType + (task.Target != null ? " at " + task.Target.Card.Id
        + (task.Target.Controller == task.Controller ? " (own)" : " (enemy)") : "") + (task is PlayCardTask play && play.ChooseOne > 0 ? " choose " + play.ChooseOne : "");

    private static void Settle(Game game)
    {
        for (int i = 0; i < 12 && game.State == State.RUNNING; i++)
        {
            var chooser = game.Player1.Choice != null ? game.Player1 : game.Player2.Choice != null ? game.Player2 : null;
            if (chooser == null) return;
            var choice = chooser.Choice;
            // A suspended effect's choice is answered as a pending decision (as the simulator and the client do).
            bool accepted = game.Resolution.HasSuspendedEffect
                ? game.TryAnswer(new SabberStoneCore.Model.Decisions.DecisionAnswer(game.GetPendingDecisions().Single().Id, chooser.Id, new List<int> { choice.Choices[0] }), out _)
                : game.Process(ChooseTask.Pick(chooser, choice.Choices[0]));
            if (!accepted)
                throw new Exception("the first choice was refused (" + choice.ChoiceType + " " + choice.ChoiceAction + ", " + choice.Choices.Count
                    + " choices: " + string.Join(" ", choice.Choices.Select(id => game.IdEntityDic.TryGetValue(id, out var e) && e != null ? e.Card.Id : "#" + id))
                    + ", chooser " + (chooser == game.CurrentPlayer ? "current" : "other") + ", suspended " + game.Resolution.HasSuspendedEffect
                    + ", completion " + (game.SpellCompletion != null) + ", rewind " + game.Rewind?.Stage + ", autonomous " + SabberStoneCore.Actions.AutonomousTurnRules.IsActive(game) + ")");
        }
    }

    private static bool Triggered(Card card)
    {
        string text = (card.Text ?? "").Replace("<b>", "").Replace("</b>", "");
        return card.Power?.Trigger != null
            || System.Text.RegularExpressions.Regex.IsMatch(text, @"\b(After|Whenever|When)\b", System.Text.RegularExpressions.RegexOptions.IgnoreCase);
    }

    // Common events after the play: a draw, a summon on each side, a minion and a spell played, a death on each side.
    private static void Events(Game game, Controller me)
    {
        if (game.State != State.RUNNING || game.CurrentPlayer != me || me.Choice != null) return;
        if (me.DeckZone.Count > 0 && !me.HandZone.IsFull) Generic.Draw(me);
        if (!me.BoardZone.IsFull) Core2026Proof.Summon(me, "CS2_231");
        if (!me.Opponent.BoardZone.IsFull) Core2026Proof.Summon(me.Opponent, "CS2_231");
        Settle(game);
        if (game.State != State.RUNNING || me.Choice != null || me.HandZone.Count > 8) return;
        if (!me.BoardZone.IsFull) { Cast(game, me, "CS2_182", null); Settle(game); }
        if (game.State != State.RUNNING || me.Choice != null || me.HandZone.IsFull) return;
        Cast(game, me, "CS2_029", me.Opponent.Hero); Settle(game);
        if (game.State != State.RUNNING || me.Choice != null) return;
        // Every friendly minion takes 1 damage (Whenever this takes damage).
        foreach (var hit in me.BoardZone.Where(m => !m.ToBeDestroyed && !m.Untouchable).ToArray()) hit.TakeDamage(me.Opponent.Hero, 1);
        game.DeathProcessingAndAuraUpdate(); Settle(game);
        if (game.State != State.RUNNING || me.Choice != null) return;
        var mine = me.BoardZone.FirstOrDefault(m => m.Card.Id == "CS2_231" && !m.ToBeDestroyed);
        if (mine != null) { Core2026Proof.Kill(game, mine); Settle(game); }
        var theirs = me.Opponent.BoardZone.FirstOrDefault(m => !m.ToBeDestroyed && !m.Untouchable);
        if (theirs != null && game.State == State.RUNNING) { Core2026Proof.Kill(game, theirs); Settle(game); }
    }

    // Plays a card if the card under test leaves it playable (a card may make spells cost Health or forbid minions).
    private static void Cast(Game game, Controller me, string id, ICharacter target)
    {
        var held = Generic.DrawCard(me, Cards.FromId(id));
        me.BaseMana = 10; me.UsedMana = 0; me.TemporaryMana = 0;
        var task = me.Options().FirstOrDefault(t => t.PlayerTaskType == PlayerTaskType.PLAY_CARD && t.Source?.Id == held.Id
            && (target == null || t.Target?.Id == target.Id));
        if (task != null) game.Process(task);
    }

    // A TRIGGER block that changed anything counts for its source's card, or the card that created the source (an enchantment).
    private static void Credit(Game game, Card card, Dictionary<string, int> acted)
    {
        if (!acted.ContainsKey(card.Id)) return;
        var open = new List<(int Source, bool Trigger, bool Content)>();
        foreach (var entry in game.PowerHistory.Full)
        {
            if (entry is SabberStoneCore.Kettle.PowerHistoryBlockStart start) { open.Add((start.Source, start.BlockType == BlockType.TRIGGER, false)); continue; }
            if (entry is SabberStoneCore.Kettle.PowerHistoryBlockEnd)
            {
                if (open.Count == 0) continue;
                var block = open[^1]; open.RemoveAt(open.Count - 1);
                if (block.Trigger && block.Content && Owns(game, block.Source, card)) acted[card.Id]++;
                continue;
            }
            for (int i = 0; i < open.Count; i++) open[i] = (open[i].Source, open[i].Trigger, true);
        }
    }

    private static bool Owns(Game game, int id, Card card)
    {
        for (int hops = 0; hops < 4 && game.IdEntityDic.TryGetValue(id, out var entity) && entity != null; hops++)
        {
            if (entity.Card.IsSameCardAs(card) || entity.Card.Id == card.Id) return true;
            id = entity is Enchantment { Creator: not null } enchantment ? enchantment.Creator.Id : entity[GameTag.CREATOR];
            if (id == 0) return false;
        }
        return false;
    }

    private static void Invariants(Game game, string where, List<string> failures)
    {
        foreach (var p in new[] { game.Player1, game.Player2 })
        {
            if (p.BoardZone.Count > Game.MAX_MINIONS_ON_BOARD) failures.Add(where + ": " + p.BoardZone.Count + " minions on a board");
            foreach (var m in p.BoardZone)
                if (m.Health <= 0 && !m.ToBeDestroyed && !m.IsDormant) failures.Add(where + ": " + m.Card.Id + " stays on the board with " + m.Health + " Health");
        }
    }

    private static Game Board(CardClass cls, bool rich)
    {
        var game = ImbueProof.Make(cls);
        if (!rich) return game;
        var me = game.Player1;
        var foe = me.Opponent;
        foreach (string id in new[] { "CS2_120", "GVG_085", "CS2_172" }) Core2026Proof.Summon(me, id);
        var hurt = Core2026Proof.Summon(me, "CS2_182");
        hurt.Damage = 2;
        foreach (string id in new[] { "CS2_120", "CS2_179", "EX1_506" }) Core2026Proof.Summon(foe, id);
        Generic.DrawCard(me, Cards.FromId("CS2_106"));
        Generic.DrawCard(me, Cards.FromId("CS2_182"));
        Generic.DrawCard(me, Cards.FromId("CS2_029"));
        Entity.FromCard(me, Cards.FromId("CS2_106"), zone: me.DeckZone);
        Core2026Proof.Play(game, me, "CS2_106");
        Generic.DrawCard(foe, Cards.FromId("CS2_182"));
        game.DeathProcessingAndAuraUpdate();
        return game;
    }

    private static string Short(Exception e)
    {
        var frame = (e.StackTrace ?? "").Split('\n').Select(l => l.Trim()).FirstOrDefault(l => l.Contains("SabberStoneCore") && !l.Contains("TaskQueue") && !l.Contains("SimpleTasks.CustomTask"));
        return e.GetType().Name + ": " + e.Message.Split('\n')[0] + (frame != null ? " | " + frame.Replace("at ", "").Split(" in ")[0] : "");
    }
}
