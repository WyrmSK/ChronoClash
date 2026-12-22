using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using SabberStoneCore.Actions;
using SabberStoneCore.CardSets.Client.Sets;
using SabberStoneCore.Config;
using SabberStoneCore.Enums;
using SabberStoneCore.Model;
using SabberStoneCore.Model.Entities;
using SabberStoneCore.Tasks;
using SabberStoneCore.Tasks.SimpleTasks;
using static Core2026Proof;

// 8.41: the remix's conditional cards glow in hand when their condition holds. A remix card script that checks an "If you ..."
// condition itself (if (...) return;) registered no hand glow (PoweredUpWhen), and LegacyPoweredUpRules.GateGlow only reads
// engine-built gates (user 14/12: Bonechewer Raider with a damaged minion). Now each such card reads one RemixIf method for
// its effect and registers the same method as its glow (RemixKit.GlowsWhen, or AimsWhen, which glows too), as 8.40 did for RemixKit.StartedUnique.
internal static class Remix841GlowProof
{
    private static void Ok(bool value, string message) => Core2026Proof.Check(value, "841 glow: " + message);

    private const string Yeti = "CS2_182";

    private static Game Fight()
    {
        var game = new Game(new GameConfig {
            StartPlayer = 1, Player1HeroClass = CardClass.MAGE, Player2HeroCard = Cards.FromId("LOOTA_BOSS_42h"), Player2HeroClass = CardClass.SHAMAN,
            Player1Deck = Enumerable.Repeat(Yeti, 20).Select(Cards.FromId).ToList(),
            Player2Deck = Enumerable.Repeat(Cards.FromId("CS2_120"), 20).ToList(),
            Shuffle = false, SkipMulligan = true, History = true, RandomSeed = 11, SkipCoin = true });
        game.StartGame();
        return game;
    }

    private static void Empty(Controller me)
    {
        foreach (var card in me.DeckZone.ToArray()) me.SetasideZone.Add(me.DeckZone.Remove(card));
    }

    private static bool Buffed(IPlayable card) => card is Minion m && m.AttackDamage > m.Card.ATK;
    private static int Others(Controller me, IPlayable card) => me.BoardZone.Count(m => m != card);

    // One condition family: the card, what makes its condition false (off) and true (on) before it is played, and whether its
    // conditional effect happened once it is played (null: glow only).
    private sealed record Family(string Name, string Id, System.Action<Game, Controller> Off, System.Action<Game, Controller> On,
        System.Func<Game, Controller, IPlayable, bool> Fired, bool HeldFirst = false);

    private static readonly System.Action<Game, Controller> Nothing = (g, me) => { };

    private static readonly Family[] Families = {
        // The user's report: Bonechewer Raider with a damaged minion.
        new("damaged minion", "BT_140", Nothing, (g, me) => Summon(g.Player2, "CS2_120").Damage = 1, (g, me, c) => Buffed(c)),
        new("holding a Dragon", "ONY_001", Nothing, (g, me) => Add(me, "EX1_284"), (g, me, c) => Others(me, c) == 2),
        new("no other minions", "ETC_029", (g, me) => Summon(me, Yeti), Nothing, (g, me, c) => Others(me, c) >= 2),
        new("Elemental last turn", "WW_024", Nothing, (g, me) => me[GameTag.NUM_ELEMENTAL_PLAYED_LAST_TURN] = 1, (g, me, c) => Others(me, c) == 2),
        new("control a Mech", "DRG_059", Nothing, (g, me) => Summon(me, "GVG_085"), (g, me, c) => Buffed(c)),
        new("hero damaged this turn", "WORK_032", Nothing,
            (g, me) => new DamageTask(2, EntityType.HERO).Process(g, me, me.Hero, null), (g, me, c) => Others(me, c) == 1),
        new("20 or less Health", "REV_334", Nothing, (g, me) => me.Hero.Damage = 10, (g, me, c) => me.BoardZone.Any(Buffed)),
        new("4 or more Armor", "MAW_028", Nothing, (g, me) => me.Hero.Armor = 4, (g, me, c) => Buffed(c)),
        new("weapon equipped", "WC_024", Nothing, (g, me) => Play(g, me, "CS2_106"), (g, me, c) => Buffed(c)),
        new("no duplicates in deck", "ULD_156", Nothing,
            (g, me) => { foreach (var card in me.DeckZone.Skip(1).ToArray()) me.SetasideZone.Add(me.DeckZone.Remove(card)); },
            (g, me, c) => Others(me, c) == 1),
        new("no Neutral cards in deck", "DMF_241", Nothing, (g, me) => Empty(me), (g, me, c) => ((Minion)c).HasDivineShield),
        new("spell while holding this", "TSC_017", Nothing, (g, me) => Play(g, me, "GAME_005"),
            (g, me, c) => g.Player2.Hero.Health < 30, HeldFirst: true),
        // 8.45: the effect checks it now (it always granted the echo).
        new("spell while holding this, next spell twice", "TSC_071", Nothing, (g, me) => Play(g, me, "GAME_005"),
            (g, me, c) => me.AppliedEnchantments?.Any(e => e.Card.Id == "TSC_071e") == true, HeldFirst: true),
        new("three spells while holding this", "TID_074", (g, me) => Play(g, me, "GAME_005"),
            (g, me) => { for (int i = 0; i < 3; i++) Play(g, me, "GAME_005"); }, (g, me, c) => g.Player2.Hero.Health < 30, HeldFirst: true),
        new("Excavated twice", "WW_437", Nothing, (g, me) => me[RemixIf.Excavated] = 2, (g, me, c) => Others(me, c) == 6),
        new("Invoked twice", "DRG_027", Nothing, (g, me) => me[GameTag.INVOKE_COUNTER] = 2,
            (g, me, c) => me.HandZone.Count(h => h.Card.Id == "GAME_005") == 3),
        new("Overloaded", "YOP_023", (g, me) => Summon(g.Player2, Yeti),
            (g, me) => { Summon(g.Player2, Yeti); me.OverloadOwed = 1; }, (g, me, c) => g.Player2.BoardZone[0].Damage == 2),
        new("holding another 2-Cost card", "WW_901", Nothing, (g, me) => Add(me, "CS2_172"),
            (g, me, c) => me.HandZone.Any(h => h.Card.Id == "GAME_005")),
        new("holding a spell that costs (5) or more", "VAC_521", Nothing, (g, me) => Add(me, "CS2_032"), (g, me, c) => Others(me, c) == 1),
        new("holding a Secret", "YOP_016", Nothing, (g, me) => Add(me, "EX1_289"), (g, me, c) => me.SecretZone.Count == 1),
        new("this costs (0)", "SC_783", Nothing, Nothing, (g, me, c) => Buffed(c), HeldFirst: true),
        new("last card cost (1)", "ETC_742", (g, me) => Play(g, me, "CS2_172"), (g, me) => Play(g, me, "CS2_168"), (g, me, c) => Buffed(c)),
        new("a minion died this turn", "REV_372", Nothing, (g, me) => Kill(g, Summon(g.Player2, Yeti)), (g, me, c) => me.BoardZone.Count == 2),
        new("ten Mana Crystals", "MIS_712", (g, me) => me.BaseMana = 5, (g, me) => me.BaseMana = 10, null),
        new("hero attacked this turn", "DMF_706", Nothing, (g, me) => me.Hero.NumAttacksThisTurn = 1, (g, me, c) => me.BoardZone.Count == 2),
    };

    [GroupProof("remix-841-glow")]
    internal static void Glow()
    {
        foreach (var family in Families)
        {
            // Off: no glow, and the effect does not happen.
            var game = Fight(); var me = game.Player1;
            var card = family.HeldFirst ? Add(me, family.Id) : null;
            family.Off(game, me);
            card ??= Add(me, family.Id);
            Ok(!PoweredUp.IsMet(card), family.Name + ": " + family.Id + " does not glow while the condition is false");
            if (family.Fired != null)
            {
                PlayEntity(game, me, card);
                Ok(!family.Fired(game, me, card), family.Name + ": " + family.Id + " without its glow does not do its conditional effect");
            }

            // On: it glows, and the effect happens.
            game = Fight(); me = game.Player1;
            card = family.HeldFirst ? Add(me, family.Id) : null;
            family.On(game, me);
            card ??= Add(me, family.Id);
            if (family.Id == "SC_783") card.Cost = 0;
            Ok(PoweredUp.IsMet(card), family.Name + ": " + family.Id + " glows while the condition holds");
            if (family.Fired != null)
            {
                PlayEntity(game, me, card);
                Ok(family.Fired(game, me, card), family.Name + ": " + family.Id + " with its glow does its conditional effect");
            }
        }

        // "Drawn this turn" / "entered your hand this turn": the glow lasts the turn the card came to the hand.
        {
            var game = Fight(); var me = game.Player1;
            var card = Add(me, "BAR_316");
            Ok(PoweredUp.IsMet(card), "BAR_316 glows the turn it entered the hand");
            End(game); End(game);
            Ok(!PoweredUp.IsMet(card), "BAR_316 does not glow a turn later");
        }

        // "If your board is full of Mogu Cultists": six on the board and this one makes seven.
        {
            var game = Fight(); var me = game.Player1;
            var card = Add(me, "ULD_705");
            for (int i = 0; i < 5; i++) Summon(me, "ULD_705");
            Ok(!PoweredUp.IsMet(card), "Mogu Cultist does not glow with five others");
            Summon(me, "ULD_705");
            Ok(PoweredUp.IsMet(card), "Mogu Cultist glows with six others");
        }
    }

    // Every card the sweep moved onto RemixIf (or a per-file rule beside its counter), by family.
    internal static readonly Dictionary<string, string[]> Fixed = new()
    {
        ["holding"] = new[] { "AV_711", "AV_112", "ONY_001", "ONY_026", "WW_433", "WW_901", "WW_906", "WW_819", "WW_826", "BT_262",
            "YOP_016", "DRG_006", "DRG_106", "DRG_270", "DRG_322", "DRG_233", "DRG_307", "DRG_201", "DRG_205", "DRG_500", "DRG_072",
            "YOD_036", "RLK_814", "RLK_916", "VAC_521", "SCH_613", "DED_513", "TSC_060", "BAR_743", "ULD_137", "TOY_386", "YOD_040",
            "YOD_013" },
        ["control"] = new[] { "AV_126", "AV_125", "BT_710", "BT_140", "DRG_059", "DRG_063", "ETC_028", "ETC_029", "ETC_358", "ETC_034",
            "ETC_035", "ETC_101", "SC_012", "REV_901", "VAC_924", "SW_400", "SW_027", "TSC_646", "BAR_062", "BAR_040", "TTN_080",
            "YOG_527", "ULD_170", "ULD_157", "ULD_705", "TOY_891", "YOD_030" },
        ["hero"] = new[] { "AV_342", "AV_145", "BT_307", "DMF_706", "YOP_023", "YOP_014", "DRG_223", "ETC_359", "NX2_027", "REV_334",
            "MAW_028", "MAW_029", "VAC_414", "VAC_945", "WORK_032", "VAC_417", "WW_359", "BOT_299", "BOT_543", "BAR_313", "BAR_547",
            "SCH_513", "SCH_283", "SCH_530", "SW_444", "SW_071", "DED_503", "BAR_735", "BAR_846", "WC_803", "WC_024", "TTN_469",
            "MIS_712", "TOY_851", "TSC_917", "GDB_440", "DRG_099" },
        ["deck"] = new[] { "AV_100", "AV_223", "BT_021", "BT_291", "DMF_241", "DRG_231", "DRG_232", "DRG_034", "DRG_089", "NX2_023",
            "MAW_017", "REV_951", "BAR_079", "BAR_919", "BAR_916", "TTN_712", "ULD_139", "ULD_156", "ULD_238", "ULD_500", "TOY_371",
            "MIS_107", "TOY_372", "TOY_374" },
        ["turn and game"] = new[] { "WW_432", "WW_413", "WW_437", "WW_349", "DEEP_007", "WW_024", "WW_326", "WW_428", "DEEP_034",
            "BT_114", "BT_115", "DRG_019", "DRG_027", "DRG_203", "DRG_300", "DRG_217", "ETC_742", "GDB_120", "GDB_124", "GDB_130",
            "GDB_474", "GDB_476", "GDB_845", "GDB_856", "SC_408", "RLK_956", "RLK_815", "RLK_529", "RLK_552", "RLK_123", "RLK_834",
            "NX2_004", "NX2_007", "REV_372", "NX2_017", "GDB_462", "ONY_005", "TSC_934", "TTN_751", "DMF_004", "NX2_003", "TOY_385",
            "SW_113", "BAR_045", "YOG_528", "YOG_518", "YOG_411", "YOG_519", "YOD_007", "YOD_038" },
        ["this card"] = new[] { "GDB_137", "GDB_139", "GDB_138", "SC_783", "SW_305", "BT_196", "BAR_316", "TOY_054", "VAC_304",
            "TSC_641", "TSC_651", "TSC_023", "TSC_947", "TSC_948", "TSC_215", "TID_002", "TID_074", "TSC_087", "TSC_212", "TSC_064",
            "TSC_643", "TSC_017", "TSC_826", "TID_085", "TID_717", "TOY_341", "TOY_341t" },
    };

    // Remix cards with an "If ..." condition the remix decided not to glow, and why. A new remix card that prints one of the
    // conditions below must glow (RemixKit.GlowsWhen) or be added here with its reason.
    internal static readonly Dictionary<string, string> NoGlow = new()
    {
    };

    // "If ..." conditions known before the card is played (a hand glow), as card text prints them.
    private static readonly Regex Conditional = new(@"(^|[.:!]\s+|\bBattlecry:\s*|\bCombo:\s*)If (you|you're|you've|your|there|a friendly|a minion died|any hero|this costs|this has|the last card|the combined|drawn this turn|this entered)\b",
        RegexOptions.IgnoreCase);
    // Not a hand condition: checked when it dies, at a turn's end, after it is played or for what it found.
    private static readonly Regex Later = new(@"^(Deathrattle|At the (end|start)|Whenever|After|Spellburst|Secret|Start of Game|Frenzy)|Deathrattle:\s*If|If you (play|cast|don't play) it\b|If you discard this|If you target|If your opponent guesses|If both hit|If you have enough Mana to play|If you end your turn|If you have the Mana|If you control 3 of these at the end|Costs \(\d+\)|Can only attack|Has \+\d|Has Charge|If this would transform|If your board is full, give",
        RegexOptions.IgnoreCase);

    private static string Clean(string text) => Regex.Replace(text ?? "", "<[^>]+>|\\[x\\]|[$#@]|_", " ").Replace("\n", " ");

    private static readonly Regex Id = new(@"\b\d{4,6}\s*,\s*""([A-Za-z0-9_]+)""");

    // The remix's card scripts: the files that register through Remix2019Registrar.
    private static (string File, string Text)[] RemixScripts() => Directory
        .EnumerateFiles("engine/SabberStoneCore/src/CardSets/Client", "*.cs", SearchOption.AllDirectories)
        .Select(f => (f, File.ReadAllText(f))).Where(x => x.Item2.Contains("Remix2019Registrar")).ToArray();

    [GroupProof("remix-841-glow-scan")]
    internal static void Scan()
    {
        // 1. Every card the sweep fixed glows.
        var dark = Fixed.Values.SelectMany(ids => ids).Where(id => !PoweredUp.HasCondition(Cards.FromId(id))).ToArray();
        Ok(dark.Length == 0, "every fixed card has a hand glow; missing: " + string.Join(", ", dark));

        // 2. Text: a remix card that prints an "If ..." condition known in hand glows, has Combo (the client's glow) or is listed
        // in NoGlow with its reason.
        var ids = RemixScripts().SelectMany(x => Id.Matches(x.Text).Select(m => m.Groups[1].Value)).Distinct().ToArray();
        var missing = new List<string>();
        foreach (string id in ids)
        {
            Card card;
            try { card = Cards.FromId(id); } catch { continue; }
            if (card == null || card.Type == CardType.ENCHANTMENT) continue;
            string text = Clean(card.Text);
            if (!Conditional.IsMatch(text) || Later.IsMatch(text.Trim())) continue;
            if (PoweredUp.HasCondition(card) || card[GameTag.COMBO] == 1 || NoGlow.ContainsKey(id)) continue;
            missing.Add(id + " (" + card.Name + ")");
        }
        Ok(missing.Count == 0, "remix cards with a condition and no hand glow: " + string.Join(", ", missing));

        // 3. Source: a remix registration that reads a RemixIf condition registers the same method as its glow, so the
        // effect and the glow cannot drift.
        var call = new Regex(@"RemixIf\.(\w+)\(");
        var drift = new List<string>();
        foreach (var (file, text) in RemixScripts())
            foreach (var span in Registrations(text))
                foreach (string name in call.Matches(span).Select(m => m.Groups[1].Value).Distinct())
                    if (!Regex.IsMatch(span, @"(Glows|Aims)When\(RemixIf\." + name + @"\b"))
                        drift.Add(Path.GetFileName(file) + ": " + Id.Match(span).Groups[1].Value + " reads RemixIf." + name + " without its glow");
        Ok(drift.Count == 0, "self-written condition gates without their glow: " + string.Join("; ", drift));
    }

    // The text of each card registration call (R.Card(...) and the per-file wrappers that take a dbf id and a card id).
    private static IEnumerable<string> Registrations(string text)
    {
        foreach (Match m in new Regex(@"\b(R\.Card|\w+)\(\s*(R\s*,\s*)?\d{4,6}\s*,\s*""").Matches(text))
        {
            int open = text.IndexOf('(', m.Index);
            int end = Close(text, open);
            if (end > open) yield return text.Substring(m.Index, end - m.Index + 1);
        }
    }

    private static int Close(string t, int open)
    {
        int depth = 0;
        for (int i = open; i < t.Length; i++)
        {
            char c = t[i];
            if (c == '"') { for (i++; i < t.Length && t[i] != '"'; i++) if (t[i] == '\\') i++; }
            else if (c == '\'') { for (i++; i < t.Length && t[i] != '\''; i++) if (t[i] == '\\') i++; }
            else if (c == '/' && i + 1 < t.Length && t[i + 1] == '/') { while (i < t.Length && t[i] != '\n') i++; }
            else if (c == '(' || c == '[' || c == '{') depth++;
            else if (c == ')' || c == ']' || c == '}') { if (--depth == 0) return i; }
        }
        return -1;
    }
}
