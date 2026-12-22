using System.Text;
using SabberStoneCore.Actions;
using SabberStoneCore.CardSets.Client;
using SabberStoneCore.Enchants;
using SabberStoneCore.Enums;
using SabberStoneCore.Model;
using SabberStoneCore.Model.Entities;
using SabberStoneCore.Tasks.PlayerTasks;
using static Core2026Proof;

// Every card a remix module registers with an effect must change something: it is played through a fixed battery of
// events twice, with its Power and with an empty one, and the two games must differ.
internal static partial class Remix2019Proof
{
    private static readonly string[] SweepDeck =
    {
        "CS2_182", "CS2_172", "EX1_506", "CS2_065", "NEW1_023", "GVG_085", "EX1_096", "CS2_146", "CS2_029", "CS2_024",
        "CS2_023", "CS1_130", "CS2_234", "EX1_238", "CS2_106", "EX1_295", "CS2_171", "CS2_051", "EX1_011", "CS2_008",
    };

    private sealed class SweepRun
    {
        internal Game Game;
        internal readonly StringBuilder Trace = new();
        internal string Error;
        internal bool Played;
    }

    private static bool HasEffect(Power p) => p != null && (p.PowerTask != null || p.DeathrattleTask != null
        || p.Trigger != null || p.Aura != null || p.ComboTask != null || p.TopdeckTask != null
        || p.OverkillTask != null);

    // Choose One options, only ever cast by their parent card.
    private static readonly string[] SweepChoices = { "ULD_292a", "ULD_292b" };

    // Fails on a card that throws, looks into an empty pool, or newly changes nothing.
    internal static void SweepCheck()
    {
        var report = Path.GetTempFileName();
        try
        {
            Sweep(Array.Empty<string>(), report);
            var expected = SweepSilent.Split((char[])null, StringSplitOptions.RemoveEmptyEntries).ToHashSet();
            var found = File.ReadAllLines(report).Select(l => l.Split(' '))
                .Where(f => f[0] != "swept" && !SweepChoices.Contains(f[1])
                    && !(f[0] == "SILENT" && expected.Contains(f[1])))
                .Select(f => string.Join(" ", f)).ToArray();
            Check(found.Length == 0, "sweep: " + string.Join("; ", found) + " (" + found.Length + ")");
        }
        finally { File.Delete(report); }
    }

    internal static void Sweep(string[] only, string report)
    {
        _ = Cards.FromId("CS2_182"); // the modules register when the card pool loads
        var ids = WildModules.Registered.ToArray();
        var lines = new List<string>();
        int checkedCards = 0;
        foreach (var id in only.Length > 0 ? only : ids)
        {
            var card = Cards.FromId(id);
            if (card == null || !HasEffect(card.Power)) continue;
            if (card.Type is not (CardType.MINION or CardType.WEAPON or CardType.SPELL or CardType.HERO
                or CardType.LOCATION)) continue;
            checkedCards++;
            int lookups = 0, hits = 0;
            SabberStoneCore.CardSets.Client.Sets.Remix2019.Probe = found => { lookups++; if (found > 0) hits++; };
            var with = Scenario(card);
            SabberStoneCore.CardSets.Client.Sets.Remix2019.Probe = null;
            if (lookups > 0 && hits == 0) lines.Add("EMPTYPOOL " + id);
            var power = card.Power;
            string without;
            try { card.Power = new Power(); without = Scenario(card).Trace.ToString(); }
            finally { card.Power = power; }
            if (only.Length == 1) { File.WriteAllText(report + ".with", with.Trace.ToString()); File.WriteAllText(report + ".without", without); }
            if (with.Error != null) lines.Add("THROWS " + id + " " + with.Error);
            else if (with.Trace.ToString() == without) lines.Add("SILENT " + id + " " + card.Type + " " + (power.PowerTask != null ? "P" : "")
                + (power.DeathrattleTask != null ? "D" : "") + (power.Aura != null ? "A" : "")
                + (power.TopdeckTask != null ? "T" : "") + (power.Trigger != null ? "t:" + power.Trigger.Type : "") + " "
                + run_note(with));
        }
        lines.Add("swept " + checkedCards + " of " + ids.Length);
        File.WriteAllLines(report, lines);
    }

    private static string run_note(SweepRun run) => run.Played ? "played" : "unplayed";

    private static SweepRun Scenario(Card card)
    {
        var run = new SweepRun();
        try { Battery(run, card); }
        catch (Exception e)
        {
            var at = e.StackTrace?.Split('\n').FirstOrDefault(l => l.Contains("CardSets"))?.Trim();
            run.Error = e.GetType().Name + ": " + e.Message.Split('\n')[0] + " " + at;
        }
        return run;
    }

    private static void Battery(SweepRun run, Card card)
    {
        var mine = card.Class is CardClass.NEUTRAL or CardClass.INVALID or CardClass.DREAM ? CardClass.MAGE : card.Class;
        var game = run.Game = New(mine: mine, deck: SweepDeck, foeDeck: SweepDeck);
        var me = game.Player1; var them = game.Player2;
        Mine(game, "CS2_182");
        var hurt = Mine(game, "CS2_182"); hurt.Damage = 2;
        Mine(game, "EX1_506");
        Theirs(game, "CS2_182"); Theirs(game, "CS2_172");
        foreach (var id in new[] { "CS2_182", "CS2_029", "NEW1_023", "GVG_085", "CS2_032" }) Add(me, id);
        foreach (var id in new[] { "CS2_182", "CS2_029", "CS2_172", "CS2_008" }) Add(them, id);
        // Only for the cards that ask: "a card copied from the opponent" reads the starting deck too.
        if (card.Text != null && System.Text.RegularExpressions.Regex.IsMatch(card.Text, @"no\s+duplicates")) Started(me);
        me.Hero.Damage = 8; them.Hero.Damage = 2;
        var inHand = Entity.FromCard(me, card);
        me.HandZone.Add(inHand);
        me[SweepKept] = inHand.Id;
        me[SweepSubject] = card.AssetId;

        // Some history before the card comes down.
        foreach (var id in new[] { "UNG_809", "CS2_146" }) PlayNew(run, me, id, null);
        PlayNew(run, me, "CS2_007", me.Hero);
        PlayNew(run, me, "CS2_024", them.Hero);
        Turns(run);
        MakeRoom(me); Note(run);

        Tidy(run);
        var held = Entity.FromCard(me, card);
        me.HandZone.Add(held);
        PlayHeld(run, me, held, them.BoardZone.FirstOrDefault() as ICharacter);
        run.Played = held.Zone != me.HandZone;
        SummonedPlay(run, card);
        var body = held as Minion;
        if (body != null && body.Zone == me.BoardZone) body.BaseHealth += 30; // it lives through the battery

        Turns(run);
        // Locations only: use one until it breaks, waiting out its cooldown.
        UseLocations(run);
        Tidy(run);
        foreach (var id in new[] { "CS2_023", "CS2_029", "CS2_024", "EX1_238" })
            PlayNew(run, me, id, them.Hero);
        PlayNew(run, me, "CS2_234", them.BoardZone.FirstOrDefault(m => m.AttackDamage <= 3));
        PlayNew(run, me, "CS1_130", them.BoardZone.FirstOrDefault());
        PlayNew(run, me, "CS2_008", me.BoardZone.FirstOrDefault(m => m != held));
        PlayNew(run, me, "CS2_032", null); // a card dearer than most
        me.Hero.Damage += 6;
        PlayNew(run, me, "CS2_007", me.Hero);
        PlayNew(run, me, "CS2_007", me.BoardZone.FirstOrDefault(m => m.Damage > 0 && m != held));
        PlayNew(run, me, "GAME_005", null);
        foreach (var id in new[] { "CS2_172", "EX1_506", "CS2_065", "NEW1_023", "GVG_085", "EX1_096", "CS2_146",
                     "CS2_051", "EX1_011", "CS2_171", "UNG_809", "GIL_547" })
        {
            MakeRoom(me);
            PlayNew(run, me, id, me.Hero);
        }
        Act(run, () => me.Options().FirstOrDefault(t => t.PlayerTaskType == PlayerTaskType.HERO_POWER));
        PlayNew(run, me, "EX1_295", null);
        Tidy(run);
        if (me.Hero.Weapon != null) Act(run, () => Option(me, PlayerTaskType.HERO_ATTACK, null, them.Hero));
        else
        {
            PlayNew(run, me, "CS2_106", null);
            Act(run, () => Option(me, PlayerTaskType.HERO_ATTACK, null, them.Hero));
        }
        if (body != null)
        {
            Tidy(run); Replenish(run);
            Strike(run, body, them.BoardZone.FirstOrDefault() as ICharacter);
            Strike(run, body, them.Hero);
            PlayNew(run, me, "CS2_008", body);
        }
        Tidy(run);
        Act(run, () => EndTurnTask.Any(game.CurrentPlayer));
        Tidy(run); Replenish(run);
        PlayNew(run, them, "CS2_029", me.Hero);
        PlayNew(run, them, "CS2_172", null);
        var raider = them.BoardZone.FirstOrDefault();
        if (raider != null) Strike(run, raider, body != null && body.Zone == me.BoardZone ? body : me.Hero);
        PlayNew(run, them, "CS2_024", me.Hero);
        Act(run, () => EndTurnTask.Any(game.CurrentPlayer));
        Replenish(run);
        if (body != null) Strike(run, body, them.Hero);
        if (me.Hero.Weapon != null)
        {
            me.Hero.NumAttacksThisTurn = 0; me.Hero.IsExhausted = false;
            Act(run, () => Option(me, PlayerTaskType.HERO_ATTACK, null, them.BoardZone.FirstOrDefault()));
        }

        // A friend attacks, is attacked and dies next to it.
        Tidy(run); Replenish(run);
        var friend = me.BoardZone.FirstOrDefault(m => m != held);
        if (friend != null) Strike(run, friend, them.Hero);
        Destroy(run, me.BoardZone.FirstOrDefault(m => m != held));
        Tidy(run);
        foreach (var id in new[] { "CS2_172", "GIL_547" }) PlayNew(run, me, id, null);
        Act(run, () => EndTurnTask.Any(game.CurrentPlayer));
        Replenish(run);
        var hunter = them.BoardZone.FirstOrDefault();
        var prey = me.BoardZone.FirstOrDefault(m => m != held);
        if (hunter != null && prey != null) Strike(run, hunter, prey);
        Act(run, () => EndTurnTask.Any(game.CurrentPlayer));
        foreach (var dying in me.BoardZone.Where(m => m != held).ToArray()) Destroy(run, dying);

        // A second copy, with all that history behind it.
        Tidy(run);
        var second = Entity.FromCard(me, card);
        if (me.HandZone.Count > 8) me.SetasideZone.Add(me.HandZone.Remove(me.HandZone[0]));
        me.HandZone.Add(second);
        PlayHeld(run, me, second, me.BoardZone.FirstOrDefault(m => m != held) as ICharacter);

        Destroy(run, me.BoardZone.FirstOrDefault(x => x != held));
        Destroy(run, them.BoardZone.FirstOrDefault());
        Tidy(run);
        Destroy(run, body);
        if (me.Hero.Weapon != null) { me.Hero.Weapon.ToBeDestroyed = true; game.DeathProcessingAndAuraUpdate(); Note(run); }
        for (int i = 0; i < 3; i++) Turns(run);
    }

    private static void UseLocations(SweepRun run)
    {
        for (int i = 0; i < 3 && run.Game.Player1.BoardZone.HasLocations; i++)
        {
            Act(run, () => run.Game.Player1.Options()
                .FirstOrDefault(t => t.PlayerTaskType == PlayerTaskType.ACTIVATE_LOCATION));
            Turns(run);
        }
    }

    private static void Turns(SweepRun run)
    {
        Act(run, () => EndTurnTask.Any(run.Game.CurrentPlayer));
        Act(run, () => EndTurnTask.Any(run.Game.CurrentPlayer));
    }

    private static void Replenish(SweepRun run)
    {
        var them = run.Game.Player2;
        if (run.Game.State == State.COMPLETE) return;
        for (int i = 0; i < 2 && them.BoardZone.Count < 2; i++) Theirs(run.Game, i == 0 ? "CS2_182" : "CS2_172");
    }

    // Cards that are not minions are done once played; a minion that could not be played is put into play.
    private static void SummonedPlay(SweepRun run, Card card)
    {
        var me = run.Game.Player1;
        var held = me.HandZone.FirstOrDefault(c => c.Card == card);
        if (held is not Minion still || me.BoardZone.IsFull) return;
        me.HandZone.Remove(still);
        Generic.SummonBlock(run.Game, still, -1, null);
        run.Game.DeathProcessingAndAuraUpdate();
        Note(run);
    }

    private static PlayerTask Option(Controller p, PlayerTaskType type, IEntity source, ICharacter target) =>
        p.Options().FirstOrDefault(t => t.PlayerTaskType == type && (source == null || t.Source?.Id == source.Id)
            && (target == null || t.Target?.Id == target.Id));

    private static void Act(SweepRun run, Func<PlayerTask> pick)
    {
        var game = run.Game;
        if (game.State == State.COMPLETE) return;
        var task = pick();
        if (task == null) return;
        game.Process(task);
        for (int i = 0; i < 12 && game.State != State.COMPLETE; i++)
        {
            var chooser = game.Player1.Choice != null ? game.Player1 : game.Player2.Choice != null ? game.Player2 : null;
            if (chooser == null || chooser.Choice.Choices.Count == 0) break;
            game.Process(ChooseTask.Pick(chooser, chooser.Choice.Choices[0]));
        }
        Note(run);
    }

    private static void PlayHeld(SweepRun run, Controller p, IPlayable card, ICharacter target)
    {
        p.BaseMana = 10; p.UsedMana = 0;
        Act(run, () => Option(p, PlayerTaskType.PLAY_CARD, card, target) ?? Option(p, PlayerTaskType.PLAY_CARD, card, null));
    }

    private static void PlayNew(SweepRun run, Controller p, string id, ICharacter target)
    {
        if (run.Game.State == State.COMPLETE || run.Game.CurrentPlayer != p) return;
        if (p.HandZone.Count > 8) p.SetasideZone.Add(p.HandZone.Remove(p.HandZone.First(c => c.Id != run.Game.Player1[SweepKept])));
        var card = Add(p, id);
        p.BaseMana = 10; p.UsedMana = 0;
        Act(run, () => p.Options().FirstOrDefault(t => t.PlayerTaskType == PlayerTaskType.PLAY_CARD
            && t.Source?.Id == card.Id && (t.Target?.Id == target?.Id || t.Target == null)));
    }

    private static void MakeRoom(Controller p)
    {
        while (p.BoardZone.Count > 3)
        {
            var spare = p.BoardZone.FirstOrDefault(m => m.Card.AssetId != p.Game.Player1[SweepSubject]);
            if (spare == null) return;
            p.SetasideZone.Add(p.BoardZone.Remove(spare));
        }
    }

    private const GameTag SweepSubject = (GameTag)33399;
    private const GameTag SweepKept = (GameTag)33398;

    private static void Tidy(SweepRun run)
    {
        foreach (var p in new[] { run.Game.Player1, run.Game.Player2 })
        {
            MakeRoom(p);
            var kept = p.Game.Player1[SweepKept];
            while (p.HandZone.Count > 6)
                p.SetasideZone.Add(p.HandZone.Remove(p.HandZone.First(c => c.Id != kept)));
        }
    }

    private static void Strike(SweepRun run, Minion attacker, ICharacter target)
    {
        if (target == null || attacker.Zone != attacker.Controller.BoardZone
            || run.Game.CurrentPlayer != attacker.Controller) return;
        attacker.IsExhausted = false;
        attacker.NumAttacksThisTurn = 0;
        Act(run, () => Option(attacker.Controller, PlayerTaskType.MINION_ATTACK, attacker, target));
    }

    private static void Destroy(SweepRun run, Minion minion)
    {
        if (minion == null || run.Game.State == State.COMPLETE || minion.Zone != minion.Controller.BoardZone) return;
        minion.ToBeDestroyed = true;
        run.Game.DeathProcessingAndAuraUpdate();
        Note(run);
    }

    private static void Note(SweepRun run)
    {
        var s = run.Trace;
        foreach (var p in new[] { run.Game.Player1, run.Game.Player2 })
        {
            var h = p.Hero;
            s.Append(h.Card.Id).Append(' ').Append(p.CurrentSpellPower).Append(' ').Append(h.Health).Append('/').Append(h.Armor).Append('/').Append(h.AttackDamage)
                .Append(h.IsFrozen ? "f" : "").Append(h[GameTag.IMMUNE] == 1 ? "i" : "")
                .Append(" m").Append(p.BaseMana).Append('.').Append(p.UsedMana).Append('.').Append(p.TemporaryMana)
                .Append('.').Append(p.OverloadOwed).Append(" p").Append(h.HeroPower?.Card.Id).Append(h.HeroPower?.Cost);
            if (h.Weapon != null) s.Append(" w").Append(h.Weapon.Card.Id).Append(h.Weapon.AttackDamage).Append('.').Append(h.Weapon.Durability);
            s.Append(" [");
            foreach (var c in p.HandZone)
            {
                s.Append(c.Card.Id).Append(':').Append(c.Cost);
                if (c is Minion hm) s.Append(':').Append(hm.AttackDamage).Append('.').Append(hm.Health);
                s.Append(' ');
            }
            s.Append("] [");
            foreach (var m in p.BoardZone)
            {
                s.Append(m.Card.Id).Append(':').Append(m.AttackDamage).Append('.').Append(m.Health).Append('.').Append(m.Damage);
                foreach (var tag in SweepFlags) s.Append(m[tag] != 0 ? '1' : '0');
                s.Append(' ');
            }
            s.Append("] d");
            foreach (var key in p.DeckZone.Select(c => c.Card.Id + ":" + c.Cost).OrderBy(x => x, StringComparer.Ordinal))
                s.Append(key).Append(' ');
            s.Append(" s");
            foreach (var secret in p.SecretZone) s.Append(secret.Card.Id).Append(secret[GameTag.QUEST_PROGRESS]).Append(' ');
            s.Append('\n');
        }
    }

    private static readonly GameTag[] SweepFlags =
    {
        GameTag.TAUNT, GameTag.DIVINE_SHIELD, GameTag.STEALTH, GameTag.FROZEN, GameTag.IMMUNE, GameTag.WINDFURY,
        GameTag.LIFESTEAL, GameTag.POISONOUS, GameTag.RUSH, GameTag.CHARGE, GameTag.REBORN, GameTag.SILENCED,
        GameTag.UNTOUCHABLE, GameTag.CANT_ATTACK, GameTag.SPELLPOWER, GameTag.EXHAUSTED,
    };
}
