using SabberStoneCore.Actions;
using SabberStoneCore.Enums;
using SabberStoneCore.Kettle;
using SabberStoneCore.Loader;
using SabberStoneCore.Model;
using SabberStoneCore.Model.Entities;
using SabberStoneCore.Tasks.PlayerTasks;
using SabberStoneCore.Tasks.SimpleTasks;

// Choose One, card by card (remix 8.11, from a report on Wardruid Loti: "two forms I can't pick, and Loti didn't transform").
// Loti has four forms; the engine offered two (Controller.Options and the client's sub-options stopped at two), and neither the
// card nor its forms had a power, so a pick did nothing. Every implemented Choose One card and hero power is walked:
//  - its options (ChooseOneOptions.Resolve) are implemented cards, at least two, and each one has an effect to run;
//  - on an arranged board, the play options offer every branch, and the client's sub-options name each branch's entity;
//  - each branch played from one exact clone ends in its own state: two branches that end the same mean a pick does nothing;
//  - every way the card comes to be (made in hand, copied, transformed into, cloned, shuffled and drawn) gives it one fresh
//    option per branch, and a transformation retires the old ones (the client lists a card's options by PARENT_CARD).
// Also Elusive against Choose One (#361 upstream): a Choose One minion's branch is its Battlecry and may target an Elusive minion;
// a Choose One spell may not.
internal static class ChooseOneAuditProof
{
    // id -> why the card does not follow the rule. Keep empty unless a card has a reason of its own.
    private static readonly Dictionary<string, string> Exceptions = new(StringComparer.Ordinal)
    {
        ["TIME_211"] = "Lady Azshara's branches act on the Fabled wells she comes with (FabledRules); the arranged board has none",
        ["AV_295"] = "Capture Coldtooth Mine draws the lowest or the highest Cost card; every card in the arranged deck costs the same (RemixLateProof compares both)",
        ["SCH_607"] = "Shan'do Wildclaw's branches act on friendly Beasts (in play or in the deck); the arranged board has none",
    };

    [GroupProof("choose-one-audit")]
    internal static void Run()
    {
        var failures = new List<(string Id, string Why)>();
        int cards = 0, branches = 0, played = 0, distinct = 0;
        foreach (var card in Cards.All.Where(c => c.Implemented && c.ChooseOne && c.Type != CardType.ENCHANTMENT)
                     .OrderBy(c => c.Id, StringComparer.Ordinal))
        {
            cards++;
            void Fail(string why) => failures.Add((card.Id, why));
            Card[] options;
            try { options = ChooseOneOptions.Resolve(card); }
            catch (Exception e) { Fail("its options do not resolve: " + e.Message); continue; }
            bool both = card[GameTag.CHOOSE_BOTH] > 0;
            if (options.Length < 2) Fail($"{options.Length} options");
            foreach (var option in options)
            {
                if (option == null) { Fail("an option is not a card"); continue; }
                if (!option.Implemented) Fail(option.Id + " is not implemented");
                else if (!HasEffect(option) && !(both && HasEffect(card))) Fail(option.Id + " has nothing to do when picked");
            }
            if (failures.Any(f => f.Id == card.Id)) continue;
            branches += options.Length;
            try { CreationPaths(card, options, Fail); }
            catch (Exception e) { Fail("creation paths threw " + Short(e)); }
            if (both) continue;
            try
            {
                var outcome = Branches(card, options, Fail);
                if (outcome == null) continue;
                played++;
                var same = outcome.Select((state, i) => (state, i)).GroupBy(x => x.state).Where(g => g.Count() > 1).ToList();
                foreach (var group in same)
                    Fail("branches " + string.Join(" and ", group.Select(x => options[x.i].Id)) + " end in the same state: a pick does nothing");
                if (same.Count == 0) distinct++;
            }
            catch (Exception e) { Fail("playing its branches threw " + Short(e)); }
        }
        foreach (var (id, why) in failures.OrderBy(f => f.Id, StringComparer.Ordinal))
            Console.WriteLine($"  {(Exceptions.ContainsKey(id) ? "allowed" : "FAIL")} {id}: {why}"
                + (Exceptions.TryGetValue(id, out var reason) ? " (" + reason + ")" : ""));
        var stale = Exceptions.Keys.Where(id => failures.All(f => f.Id != id)).ToList();
        Core2026Proof.Check(stale.Count == 0, "choose one audit: exceptions that no longer fail: " + string.Join(",", stale));
        var unexplained = failures.Where(f => !Exceptions.ContainsKey(f.Id)).Select(f => f.Id).Distinct().ToList();
        Core2026Proof.Check(unexplained.Count == 0, $"choose one audit: {unexplained.Count} cards break Choose One: " + string.Join(",", unexplained));
        Console.WriteLine($"PASS choose one audit: {cards} Choose One cards and hero powers, {branches} branches, every creation path; "
            + $"{played} played on the arranged board, {distinct} with every branch ending in its own state");
        WardruidLoti();
        ElusiveAgainstChooseOne();
    }

    private static bool HasEffect(Card card) => card.Power != null && (card.Power.PowerTask != null || card.Power.Aura != null
        || card.Power.Trigger != null || card.Power.Enchant != null || card.Power.DeathrattleTask != null || card.Power.ComboTask != null);

    // The board: each side has a damaged 60-Health minion and a 1-Health one, both heroes are missing 10 Health, ten mana, cards in the
    // deck. Returns the end state of each branch played from one exact clone, or null when the card is not playable here.
    private static string[] Branches(Card card, Card[] options, Action<string> fail)
    {
        var g = Board(out var p);
        IPlayable source;
        PlayerTaskType kind;
        if (card.Type == CardType.HERO_POWER)
        {
            new ReplaceHeroPower(card).Process(g, p, p.Hero, null);
            source = p.Hero.HeroPower; kind = PlayerTaskType.HERO_POWER;
        }
        else { source = Entity.FromCard(p, card, zone: p.HandZone); kind = PlayerTaskType.PLAY_CARD; }
        var tasks = p.Options().Where(t => t.PlayerTaskType == kind && (t.Source?.Id ?? p.Hero.HeroPower.Id) == source.Id).ToList();
        if (tasks.Count == 0) return null;
        var offered = tasks.Select(t => t.ChooseOne).Where(n => n > 0).Distinct().OrderBy(n => n).ToArray();
        if (offered.Length == 0) { fail("played with no branch"); return null; }
        // A branch may be missing only when its option cannot be played on this board (Corpses, no legal target).
        for (int n = 1; n <= options.Length; n++)
            if (!offered.Contains(n) && Playable(source.ChooseOnePlayables[n - 1], p))
                fail($"offers branches {string.Join(",", offered)} of {options.Length}; {options[n - 1].Id} is playable here");
        // The client's picker: one sub-option per offered branch, each naming that branch's entity.
        var all = PowerOptionsBuilder.AllOptions(g, p.Options());
        var main = all.PowerOptionList.FirstOrDefault(o => o.MainOption?.EntityId == source.Id);
        var subs = main?.SubOptions.Select(s => s.EntityId).ToArray() ?? Array.Empty<int>();
        var expected = offered.Select(n => source.ChooseOnePlayables[n - 1].Id).ToArray();
        if (!subs.SequenceEqual(expected))
            fail($"client sub-options {string.Join(",", subs)}, branches {string.Join(",", expected)}");
        var states = new string[options.Length];
        for (int branch = 1; branch <= options.Length; branch++)
        {
            var task = tasks.Where(t => t.ChooseOne == branch).OrderBy(t => Rank(t, p)).FirstOrDefault();
            states[branch - 1] = task == null ? "unplayable " + branch : Once(g, p.Id, kind, source.Id, task);
        }
        return states;
    }

    private static bool Playable(IPlayable option, Controller p) => option.Card.IsPlayableByCardReq(p)
        && (!option.Card.MustHaveTargetToPlay || option.ValidPlayTargets.Any(option.IsValidPlayTarget));

    private static int Rank(PlayerTask t, Controller p) =>
        t.Target == null ? 0 : t.Target.Controller != p && t.Target is Minion m && m.Health > 10 ? 1 : t.Target.Controller != p ? 2 : 3;

    private static Game Board(out Controller p)
    {
        var g = HistoryFactsProof.Fixture(history: true); p = g.CurrentPlayer;
        foreach (var side in new[] { p, p.Opponent })
        {
            var big = Core2026Proof.Summon(side, "CS2_182");
            big[GameTag.HEALTH] = 60;
            big.Damage = 1;
            Core2026Proof.Summon(side, "CS2_168");
            side.Hero.Damage = 10;
            side.BaseMana = 10; side.UsedMana = 0;
        }
        return g;
    }

    private static string Once(Game g, int playerId, PlayerTaskType kind, int sourceId, PlayerTask task)
    {
        var copy = g.CloneExact(history: false);
        var player = copy.ControllerById(playerId);
        var mapped = player.Options().FirstOrDefault(t => t.PlayerTaskType == kind
            && (t.Source?.Id ?? player.Hero.HeroPower.Id) == sourceId && t.Target?.Id == task.Target?.Id
            && t.ChooseOne == task.ChooseOne && (t as PlayCardTask)?.ZonePosition == (task as PlayCardTask)?.ZonePosition);
        if (mapped == null || !copy.Process(mapped)) return "refused " + task.ChooseOne;
        for (int n = 0; n < 6 && player.Choice != null && player.Choice.Choices?.Count > 0; n++)
        {
            var choice = player.Choice;
            bool answered = copy.Resolution.HasSuspendedEffect
                ? copy.TryAnswer(new SabberStoneCore.Model.Decisions.DecisionAnswer(choice.DecisionId, player.Id, new[] { choice.Choices[0] }), out _)
                : copy.Process(ChooseTask.Pick(player, choice.Choices[0]));
            if (!answered) break;
        }
        return State(copy);
    }

    private static readonly GameTag[] Shown = { GameTag.ATK, GameTag.HEALTH, GameTag.DAMAGE, GameTag.COST, GameTag.TAUNT,
        GameTag.DIVINE_SHIELD, GameTag.STEALTH, GameTag.WINDFURY, GameTag.LIFESTEAL, GameTag.RUSH, GameTag.CHARGE, GameTag.POISONOUS,
        GameTag.FROZEN, GameTag.SILENCED, GameTag.SPELLPOWER, GameTag.DORMANT, GameTag.EXHAUSTED, GameTag.DURABILITY, GameTag.ARMOR,
        GameTag.CANT_BE_TARGETED_BY_SPELLS, GameTag.REBORN, GameTag.IMMUNE };

    // What a player sees: each side's hero, board, hand, weapon, secrets, deck size, mana and the enchantments on them.
    private static string State(Game g)
    {
        string One(IPlayable e) => e == null ? "-" : e.Card.Id + "(" + string.Join(",", Shown.Select(t => e[t]))
            + (e.AppliedEnchantments?.Count > 0 ? "|" + string.Join("+", e.AppliedEnchantments.Select(x => x.Card.Id + ":" + x[GameTag.TAG_SCRIPT_DATA_NUM_1])) : "") + ")";
        return string.Join(" // ", new[] { g.Player1, g.Player2 }.Select(p => string.Join(" ",
            One(p.Hero), One(p.Hero.Weapon), One(p.Hero.HeroPower),
            "B[" + string.Join(" ", p.BoardZone.Select(One)) + "]",
            "H[" + string.Join(" ", p.HandZone.Select(One)) + "]",
            "S[" + string.Join(" ", p.SecretZone.Select(One)) + "]",
            "D" + p.DeckZone.Count, "G" + p.GraveyardZone.Count,
            $"M{p.BaseMana}/{p.UsedMana}/{p.TemporaryMana}/{p.OverloadOwed}/{p.OverloadLocked}",
            "E[" + string.Join("+", p.AppliedEnchantments?.Select(x => x.Card.Id) ?? Enumerable.Empty<string>()) + "]",
            "P" + string.Join(",", p[GameTag.SPELLPOWER], p[GameTag.CHOOSE_BOTH]))));
    }

    // Every way the card comes to be gives it one fresh option per branch, in SETASIDE, each the registry's own entity.
    private static void CreationPaths(Card card, Card[] options, Action<string> fail)
    {
        if (card.Type == CardType.HERO_POWER)
        {
            var g0 = HistoryFactsProof.Fixture(); var p0 = g0.CurrentPlayer;
            new ReplaceHeroPower(card).Process(g0, p0, p0.Hero, null);
            Fresh("as a hero power", p0.Hero.HeroPower, options, fail);
            var clone0 = g0.CloneExact();
            Fresh("as a hero power, cloned", clone0.ControllerById(p0.Id).Hero.HeroPower, options, fail);
            return;
        }
        var g = HistoryFactsProof.Fixture(); var p = g.CurrentPlayer;
        var made = Entity.FromCard(p, card, zone: p.HandZone);
        Fresh("made in hand", made, options, fail);
        var copy = Generic.Copy(p, p.Hero, made, Zone.HAND);
        Fresh("copied into hand", copy, options, fail);
        if (copy.ChooseOnePlayables?.Intersect(made.ChooseOnePlayables ?? Array.Empty<IPlayable>()).Any() == true)
            fail("a copy shares its original's options");
        var plain = Core2026Proof.Add(p, "CS2_182");
        var changed = Generic.ChangeEntityBlock(p, plain, card, false);
        Fresh("transformed into", changed, options, fail);
        var clone = g.CloneExact();
        Fresh("cloned", clone.IdEntityDic[made.Id], options, fail);
        var shuffled = Entity.FromCard(p, card, zone: p.DeckZone, zonePos: p.DeckZone.Count);
        var drawn = Generic.Draw(p, shuffled);
        if (drawn != null) Fresh("shuffled and drawn", drawn, options, fail);
        if (card.Type != CardType.MINION || p.BoardZone.IsFull) return;
        // Summoned (Disks of Legend summons a copy of a Legendary minion): a minion in play keeps its own options.
        var summoned = Core2026Proof.Summon(p, card.Id);
        Fresh("summoned", summoned, options, fail);
    }

    private static void Fresh(string how, IPlayable entity, Card[] options, Action<string> fail)
    {
        var branches = entity?.ChooseOnePlayables;
        if (branches == null || branches.Length != options.Length) { fail($"{how}: {branches?.Length ?? 0} options, {options.Length} expected"); return; }
        for (int i = 0; i < options.Length; i++)
        {
            var b = branches[i];
            if (b == null || b.Card.Id != options[i].Id) { fail($"{how}: option {i + 1} is {b?.Card.Id ?? "missing"}, {options[i].Id} expected"); continue; }
            if (!ReferenceEquals(entity.Game.IdEntityDic.TryGetValue(b.Id, out var named) ? named : null, b) || b.Zone?.Type != Zone.SETASIDE)
                fail($"{how}: option {b.Card.Id}#{b.Id} is not the registry's entity in SETASIDE");
        }
        if (branches.Distinct().Count() != branches.Length) fail($"{how}: options shared between branches");
    }

    // Wardruid Loti, the report: four forms offered, each pick turns her into that dinosaur, Choose Both into all four in one,
    // a transformed Loti's old options are retired in the history, and a Legendary copy (Disks of Legend) copies the form.
    private static void WardruidLoti()
    {
        string[] forms = { "TRL_343at2", "TRL_343ct2", "TRL_343dt2", "TRL_343bt2" };
        for (int branch = 1; branch <= 4; branch++)
        {
            var g = HistoryFactsProof.Fixture(); var p = g.CurrentPlayer;
            var loti = Core2026Proof.Add(p, "TRL_343");
            var all = PowerOptionsBuilder.AllOptions(g, p.Options());
            var main = all.PowerOptionList.First(o => o.MainOption?.EntityId == loti.Id);
            Core2026Proof.Check(main.SubOptions.Count == 4, $"Loti offers the client four forms, got {main.SubOptions.Count}");
            var task = p.Options().First(t => t.PlayerTaskType == PlayerTaskType.PLAY_CARD && t.Source == loti && t.ChooseOne == branch);
            Core2026Proof.Check(g.Process(task), $"Loti's branch {branch} is played");
            var played = g.IdEntityDic[loti.Id];
            Core2026Proof.Check(played.Card.Id == forms[branch - 1] && played.Zone == p.BoardZone,
                $"Loti picked as {forms[branch - 1]} becomes it, got {played.Card.Id} in {played.Zone?.Type}");
            var change = g.PowerHistory.Full.OfType<PowerHistoryChangeEntity>().LastOrDefault(c => c.Entity.Id == loti.Id);
            Core2026Proof.Check(change != null && change.RetiredChooseOneOptions().Count == 4,
                $"Loti's transformation retires her four options for the client, got {change?.RetiredChooseOneOptions().Count}");
        }
        {
            var g = HistoryFactsProof.Fixture(); var p = g.CurrentPlayer;
            Core2026Proof.Summon(p, "OG_044");
            var loti = Core2026Proof.Add(p, "TRL_343");
            var task = p.Options().Where(t => t.PlayerTaskType == PlayerTaskType.PLAY_CARD && t.Source == loti).ToList();
            Core2026Proof.Check(task.All(t => t.ChooseOne <= 0), "with Fandral Staghelm Loti is played with no branch");
            Core2026Proof.Check(g.Process(task[0]), "Loti is played with Fandral Staghelm");
            Core2026Proof.Check(g.IdEntityDic[loti.Id].Card.Id == "TRL_343et1", "with Fandral Staghelm Loti becomes all four forms, got " + g.IdEntityDic[loti.Id].Card.Id);
        }
        {
            var g = AdventureTreasuresProof.Both("ULDA_014")[0]; var p = g.Player1;
            p.BaseMana = 10; p.UsedMana = 0;
            foreach (var m in p.BoardZone.ToArray()) { m.ToBeDestroyed = true; }
            g.DeathProcessingAndAuraUpdate();
            var loti = Core2026Proof.Add(p, "TRL_343");
            var task = p.Options().First(t => t.PlayerTaskType == PlayerTaskType.PLAY_CARD && t.Source == loti && t.ChooseOne == 2);
            Core2026Proof.Check(g.Process(task), "Loti is played under Disks of Legend");
            var board = p.BoardZone.Select(m => m.Card.Id).ToArray();
            Core2026Proof.Check(board.Length == 2 && board.All(id => id == "TRL_343ct2"),
                "Disks of Legend copies Loti in the form she took: " + string.Join(",", board));
        }
        {
            // A transformation in hand into another Choose One card: the new card's options only, the old ones retired.
            var g = HistoryFactsProof.Fixture(); var p = g.CurrentPlayer;
            var loti = Core2026Proof.Add(p, "TRL_343");
            var old = loti.ChooseOnePlayables.Select(o => o.Id).ToArray();
            var claw = Generic.ChangeEntityBlock(p, loti, Cards.FromId("EX1_165"), false);
            var change = g.PowerHistory.Full.OfType<PowerHistoryChangeEntity>().Last(c => c.Entity.Id == loti.Id);
            Core2026Proof.Check(claw.ChooseOnePlayables.Length == 2 && change.RetiredChooseOneOptions().OrderBy(i => i).SequenceEqual(old.OrderBy(i => i)),
                "Loti transformed in hand into Druid of the Claw has its two options and retires her four");
            var main = PowerOptionsBuilder.AllOptions(g, p.Options()).PowerOptionList.First(o => o.MainOption?.EntityId == claw.Id);
            Core2026Proof.Check(main.SubOptions.Select(s => s.EntityId).SequenceEqual(claw.ChooseOnePlayables.Select(o => o.Id)),
                "the client is offered Druid of the Claw's options, not Loti's");
        }
        Console.WriteLine("PASS Wardruid Loti: four forms offered to the client, each pick becomes that dinosaur, Fandral makes all four, "
            + "Disks of Legend copies the form, a transformation retires the old options");
    }

    private static void ElusiveAgainstChooseOne()
    {
        var g = HistoryFactsProof.Fixture(); var p = g.CurrentPlayer;
        var elusive = Core2026Proof.Summon(p.Opponent, "NEW1_023");
        var keeper = Core2026Proof.Add(p, "EX1_166");
        var wrath = Core2026Proof.Add(p, "EX1_154");
        var options = p.Options();
        Core2026Proof.Check(options.Any(t => t.Source == keeper && t.ChooseOne == 1 && t.Target == elusive),
            "Keeper of the Grove's Battlecry branch may target an Elusive minion");
        Core2026Proof.Check(!options.Any(t => t.Source == wrath && t.Target == elusive), "Wrath, a Choose One spell, may not target an Elusive minion");
        var keeperPlay = options.First(t => t.Source == keeper && t.ChooseOne == 1 && t.Target == elusive);
        Core2026Proof.Check(g.Process(keeperPlay) && elusive.Damage == 2, "Keeper of the Grove deals 2 to the Elusive minion, dealt " + elusive.Damage);
        Console.WriteLine("PASS Elusive against Choose One: a minion's branch is a Battlecry and may target it, a spell's may not");
    }

    private static string Short(Exception e) => e.GetType().Name + ": " + (e.Message.Length > 100 ? e.Message.Substring(0, 100) : e.Message)
        + " at " + e.StackTrace?.Split('\n').FirstOrDefault()?.Trim();
}
