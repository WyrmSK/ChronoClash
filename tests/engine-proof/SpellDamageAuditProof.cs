using System.Text.RegularExpressions;
using SabberStoneCore.Actions;
using SabberStoneCore.Enums;
using SabberStoneCore.Model;
using SabberStoneCore.Model.Entities;
using SabberStoneCore.Model.Events;
using SabberStoneCore.Tasks.PlayerTasks;
using SabberStoneCore.Tasks.SimpleTasks;

// Spell Damage, card by card (remix 8.11, from a report on Moonglade Portal, a heal that rightly does not scale). Every card is
// played twice from one exact clone, once as printed and once with its controller at +1 Spell Damage, and the damage and the
// healing it causes are compared:
//  - a spell whose text deals $N damage deals more with Spell Damage;
//  - a hero power, minion or weapon whose text deals damage (no $) deals the same;
//  - a fixed # heal heals the same.
// Cards whose effect did not happen in the arranged board (a condition not met, a Secret, a hand trigger) are counted as not
// observed. A card that cannot follow the rule for a reason of its own is listed in Exceptions with that reason.
internal static class SpellDamageAuditProof
{
    private static readonly Regex SpellDamageText = new(@"\$\d+\s*(?:</?b>\s*)*damage", RegexOptions.IgnoreCase);
    private static readonly Regex PlainDamageText = new(@"(?<![$#\w])\d+\s*(?:</?b>\s*)*damage", RegexOptions.IgnoreCase);
    private static readonly Regex FixedHealText = new(@"#\d+", RegexOptions.IgnoreCase);

    // id -> why the card does not follow the rule.
    private static readonly Dictionary<string, string> Exceptions = new(StringComparer.Ordinal)
    {
    };

    internal sealed class Outcome
    {
        public string Id, Kind, Detail;
        public int Base, Boosted;
    }

    [GroupProof("spell-damage-audit")]
    internal static void Run()
    {
        var report = Audit(out var counts);
        Console.WriteLine("spell damage audit: " + counts);
        var unexplained = report.Where(o => !Exceptions.ContainsKey(o.Id)).ToList();
        foreach (var o in report.OrderBy(o => o.Kind).ThenBy(o => o.Id, StringComparer.Ordinal))
            Console.WriteLine($"  {(Exceptions.ContainsKey(o.Id) ? "allowed" : "FAIL")} {o.Kind} {o.Id} {o.Base}->{o.Boosted} {o.Detail}"
                + (Exceptions.TryGetValue(o.Id, out var why) ? " (" + why + ")" : ""));
        var stale = Exceptions.Keys.Where(id => report.All(o => o.Id != id)).ToList();
        Core2026Proof.Check(stale.Count == 0, "spell damage audit: exceptions that no longer fail: " + string.Join(",", stale));
        Core2026Proof.Check(unexplained.Count == 0, $"spell damage audit: {unexplained.Count} cards break the Spell Damage rules");
        Console.WriteLine($"PASS spell damage audit: {counts}");
        AffixesAddLikePrintedSpellDamage();
    }

    // The remix's Spell Damage affixes are printed Spell Damage on another card: a minion's "spell-damage" (+1) and "empowered"
    // (+2), on a run card or a boss's card, add to its controller's Spell Damage, stack with a printed one, raise a $ spell, leave
    // a # heal alone and go with a Silence; a weapon's "arcane-blade" gives +2 while it is equipped. (The spell boosts "potent"
    // and "overcharged" are checked in the runs suite.)
    private static void AffixesAddLikePrintedSpellDamage()
    {
        var bossCard = Cards.All.Where(c => c.Id.StartsWith("KARA_", StringComparison.Ordinal) && c.Implemented && c.Type == CardType.MINION
                && c.Collectible == false && RunAffixes.CanTake(c, Array.Empty<string>(), "spell-damage") && RunAffixes.CanTake(c, new[] { "spell-damage" }, "empowered"))
            .OrderBy(c => c.Id, StringComparer.Ordinal).FirstOrDefault();
        Core2026Proof.Check(bossCard != null, "affix spell damage: a Karazhan boss minion that takes the Spell Damage affixes");
        var cases = new (string[] Affixes, int Bonus)[] { (new[] { "spell-damage" }, 1), (new[] { "empowered" }, 2),
            (new[] { "spell-damage", "spell-damage" }, 2), (new[] { "spell-damage", "empowered" }, 3) };
        foreach (var (host, boss) in new[] { (Cards.FromId("CS2_182"), false), (bossCard, true) })
            foreach (var (affixes, bonus) in cases)
            {
                string what = $"affix {string.Join("+", affixes)} on {host.Id}{(boss ? " (boss side)" : "")}";
                var g = HistoryFactsProof.Fixture(history: false);
                if (boss) Core2026Proof.End(g);
                var owner = g.CurrentPlayer;
                var minion = (Minion)Entity.FromCard(owner, RunAffixes.Apply(host, affixes));
                Generic.SummonBlock(g, minion, -1, null);
                g.DeathProcessingAndAuraUpdate();
                Core2026Proof.Check(owner.CurrentSpellPower == bonus, $"{what}: Spell Damage +{bonus}, got {owner.CurrentSpellPower}");
                var kobold = Core2026Proof.Summon(owner, "CS2_142");
                Core2026Proof.Check(owner.CurrentSpellPower == bonus + 1, $"{what}: stacks with a printed Spell Damage +1, got {owner.CurrentSpellPower}");
                var target = Core2026Proof.Summon(owner.Opponent, "CS2_182");
                target[GameTag.HEALTH] = 60;
                Core2026Proof.Play(g, owner, "CS2_008", target);
                Core2026Proof.Check(target.Damage == 1 + bonus + 1, $"{what}: Moonfire ($1) deals {2 + bonus}, dealt {target.Damage}");
                owner.Hero.Damage = 20;
                Core2026Proof.Play(g, owner, "CS2_007", owner.Hero);
                Core2026Proof.Check(owner.Hero.Damage == 12, $"{what}: Healing Touch (#8) heals 8, the hero is missing {owner.Hero.Damage}");
                new SilenceTask(EntityType.TARGET).Process(g, owner, owner.Hero, minion);
                g.DeathProcessingAndAuraUpdate();
                Core2026Proof.Check(owner.CurrentSpellPower == 1, $"{what}: a Silence takes it away as from a printed one, got {owner.CurrentSpellPower}");
                new SilenceTask(EntityType.TARGET).Process(g, owner, owner.Hero, kobold);
                g.DeathProcessingAndAuraUpdate();
                Core2026Proof.Check(owner.CurrentSpellPower == 0, $"{what}: nothing is left after both Silences, got {owner.CurrentSpellPower}");
            }
        {
            var g = HistoryFactsProof.Fixture(history: false); var owner = g.CurrentPlayer;
            var axe = Generic.DrawCard(owner, RunAffixes.Apply(Cards.FromId("CS2_106"), new[] { "arcane-blade" }));
            Core2026Proof.PlayEntity(g, owner, axe);
            Core2026Proof.Check(owner.CurrentSpellPower == 2, "affix arcane-blade: Spell Damage +2 while the weapon is equipped, got " + owner.CurrentSpellPower);
            var target = Core2026Proof.Summon(owner.Opponent, "CS2_182");
            target[GameTag.HEALTH] = 60;
            Core2026Proof.Play(g, owner, "CS2_008", target);
            Core2026Proof.Check(target.Damage == 3, "affix arcane-blade: Moonfire ($1) deals 3, dealt " + target.Damage);
            owner.Hero.Weapon.ToBeDestroyed = true;
            g.DeathProcessingAndAuraUpdate();
            Core2026Proof.Check(owner.CurrentSpellPower == 0, "affix arcane-blade: gone with the weapon, got " + owner.CurrentSpellPower);
        }
        Console.WriteLine("PASS affix spell damage: spell-damage and empowered on a run card and a boss card (" + bossCard.Id + ") count as printed "
            + "Spell Damage (stack, raise $, not #, silenced); arcane-blade gives +2 while equipped");
    }

    internal static List<Outcome> Audit(out string counts)
    {
        var report = new List<Outcome>();
        int spells = 0, spellsSeen = 0, others = 0, othersSeen = 0, heals = 0, healsSeen = 0, errors = 0;
        foreach (var card in Cards.All.Where(c => c.Implemented && c.Text != null).OrderBy(c => c.Id, StringComparer.Ordinal))
        {
            string text = card.Text.Replace(" @spelldmg", "");
            bool mentionsSpellDamage = text.Contains("Spell Damage", StringComparison.OrdinalIgnoreCase);
            bool spellRule = card.Type == CardType.SPELL && SpellDamageText.IsMatch(text);
            bool fixedRule = !mentionsSpellDamage && (card.Type == CardType.HERO_POWER
                ? SpellDamageText.IsMatch(text) || PlainDamageText.IsMatch(text)
                : (card.Type == CardType.MINION || card.Type == CardType.WEAPON) && PlainDamageText.IsMatch(text) && !text.Contains('$'));
            bool healRule = FixedHealText.IsMatch(text) && card[GameTag.LIFESTEAL] == 0 && !text.Contains("Lifesteal", StringComparison.OrdinalIgnoreCase)
                && !text.Contains("equal to", StringComparison.OrdinalIgnoreCase) && !mentionsSpellDamage
                && (card.Type == CardType.SPELL || card.Type == CardType.HERO_POWER || card.Type == CardType.MINION || card.Type == CardType.WEAPON);
            if (!spellRule && !fixedRule && !healRule) continue;
            if (spellRule) spells++; if (fixedRule) others++; if (healRule) heals++;

            List<(int Damage, int Heal)[]> runs;
            try { runs = Play(card); }
            catch (Exception e) { errors++; if (spellRule) report.Add(new Outcome { Id = card.Id, Kind = "error", Detail = Short(e) }); continue; }
            if (runs.Count == 0) continue;
            var baseRun = runs[0]; var boosted = runs[1];
            int bestBase = 0, bestBoost = 0, healBase = 0, healBoost = 0;
            bool scaled = false, changed = false, healChanged = false;
            for (int i = 0; i < baseRun.Length; i++)
            {
                if (baseRun[i].Damage > 0 && boosted[i].Damage > baseRun[i].Damage) scaled = true;
                if (baseRun[i].Damage != boosted[i].Damage) changed = true;
                if (baseRun[i].Heal != boosted[i].Heal) healChanged = true;
                bestBase = Math.Max(bestBase, baseRun[i].Damage); bestBoost = Math.Max(bestBoost, boosted[i].Damage);
                healBase = Math.Max(healBase, baseRun[i].Heal); healBoost = Math.Max(healBoost, boosted[i].Heal);
            }
            if (spellRule && bestBase > 0)
            {
                spellsSeen++;
                if (!scaled) report.Add(new Outcome { Id = card.Id, Kind = "spell-not-scaled", Base = bestBase, Boosted = bestBoost, Detail = Plain(text) });
            }
            if (fixedRule && bestBase > 0)
            {
                othersSeen++;
                if (changed) report.Add(new Outcome { Id = card.Id, Kind = card.Type == CardType.HERO_POWER ? "hero-power-scaled" : "non-spell-scaled",
                    Base = bestBase, Boosted = bestBoost, Detail = Plain(text) });
            }
            if (healRule && healBase > 0)
            {
                healsSeen++;
                if (healChanged && !spellRule) report.Add(new Outcome { Id = card.Id, Kind = "heal-scaled", Base = healBase, Boosted = healBoost, Detail = Plain(text) });
            }
        }
        counts = $"{spells} $-damage spells ({spellsSeen} dealt damage here), {others} hero powers/minions/weapons with fixed damage ({othersSeen} dealt it), "
            + $"{heals} fixed heals ({healsSeen} healed), {errors} could not be played";
        return report;
    }

    private static string Plain(string text) => Regex.Replace(text, "<[^>]+>|\\[x\\]", "").Replace("\n", " ");
    private static string Short(Exception e) => e.GetType().Name + ": " + (e.Message.Length > 80 ? e.Message.Substring(0, 80) : e.Message);

    // The board: each side has a 60-Health minion, both heroes are missing 10 Health, ten mana. Returns, per option tried
    // (up to four: targets first enemy hero, enemy minion, friendly minion, own hero; every Choose One), the damage and the
    // healing done as printed (runs[0]) and at +1 Spell Damage (runs[1]).
    private static List<(int Damage, int Heal)[]> Play(Card card)
    {
        var g = HistoryFactsProof.Fixture(history: false); var p = g.CurrentPlayer; var o = p.Opponent;
        foreach (var side in new[] { p, o })
        {
            var big = Core2026Proof.Summon(side, "CS2_182");
            big[GameTag.HEALTH] = 60;
            side.Hero.Damage = 10;
            side.BaseMana = 10; side.UsedMana = 0;
        }
        IPlayable source;
        PlayerTaskType kind;
        if (card.Type == CardType.HERO_POWER)
        {
            new ReplaceHeroPower(card).Process(g, p, p.Hero, null);
            source = p.Hero.HeroPower; kind = PlayerTaskType.HERO_POWER;
        }
        else { source = Entity.FromCard(p, card, zone: p.HandZone); kind = PlayerTaskType.PLAY_CARD; }
        var options = p.Options().Where(t => t.PlayerTaskType == kind && t.Source?.Id == source.Id).ToList();
        int Rank(PlayerTask t) => t.Target == null ? 4 : t.Target == o.Hero ? 0 : t.Target.Controller == o ? 1 : t.Target == p.Hero ? 3 : 2;
        var picked = options.GroupBy(t => (t.ChooseOne, Rank(t))).Select(group => group.First()).OrderBy(Rank).Take(4).ToList();
        var result = new List<(int, int)[]> { new (int, int)[picked.Count], new (int, int)[picked.Count] };
        for (int i = 0; i < picked.Count; i++)
            for (int boost = 0; boost < 2; boost++)
            {
                // A card whose random step snapshots the game (Chrono Daggers, Aeon Rend) refuses a test's event listener as a
                // continuation; it is measured from the characters' Health instead.
                try { result[boost][i] = Once(g, p.Id, source.Id, kind, picked[i], boost == 1, events: true); }
                catch (NotSupportedException e) when (e.Message.StartsWith("Unsupported snapshot continuation", StringComparison.Ordinal))
                { result[boost][i] = Once(g, p.Id, source.Id, kind, picked[i], boost == 1, events: false); }
            }
        return result;
    }

    private static (int Damage, int Heal) Once(Game g, int playerId, int sourceId, PlayerTaskType kind, PlayerTask task, bool boosted, bool events)
    {
        var copy = g.CloneExact(history: false);
        var player = copy.ControllerById(playerId);
        if (boosted) player[GameTag.SPELLPOWER] = 1;
        int damage = 0, heal = 0;
        if (events)
        {
            copy.TriggerManager.Events.Subscribe<DamageEvent>(_ => damage += copy.CurrentEventData?.EventNumber ?? 0);
            copy.TriggerManager.Events.Subscribe<HealEvent>(_ => heal += copy.CurrentEventData?.EventNumber ?? 0);
        }
        var before = Characters(copy).ToDictionary(c => c.Id, c => (c.Damage, Armor: c is Hero h ? h.Armor : 0));
        var mapped = player.Options().FirstOrDefault(t => t.PlayerTaskType == kind && t.Source?.Id == sourceId
            && t.Target?.Id == task.Target?.Id && t.ChooseOne == task.ChooseOne);
        if (mapped == null || !copy.Process(mapped)) return (0, 0);
        for (int n = 0; n < 6 && player.Choice != null && player.Choice.Choices?.Count > 0; n++)
        {
            var choice = player.Choice;
            bool answered = copy.Resolution.HasSuspendedEffect
                ? copy.TryAnswer(new SabberStoneCore.Model.Decisions.DecisionAnswer(choice.DecisionId, player.Id, new[] { choice.Choices[0] }), out _)
                : copy.Process(ChooseTask.Pick(player, choice.Choices[0]));
            if (!answered) break;
        }
        if (!events)
            foreach (var c in Characters(copy).Where(c => before.ContainsKey(c.Id)))
            {
                var (was, armor) = before[c.Id];
                int lost = c.Damage - was + armor - (c is Hero h ? h.Armor : 0);
                if (c.Damage > was) damage += lost; else if (c.Damage < was) heal += was - c.Damage;
            }
        return (damage, heal);
    }

    // The heroes and the minions in play; the arranged minions have 60 Health, so a test's damage leaves them there.
    private static IEnumerable<ICharacter> Characters(Game g) => new[] { g.Player1, g.Player2 }
        .SelectMany(p => p.BoardZone.GetAll().Cast<ICharacter>().Prepend(p.Hero));
}
