using System.Text.RegularExpressions;

// remix 8.33: a Spellburst went off with no burst; its icon just vanished. The client animates a keyword activation only from
// the TRIGGER block's TriggerKeyword (TriggerSpellController.GetActorTriggerSpellType), and draws the keyword's board bauble from
// the entity tag. Client-free: the keyword rules (TriggerPresentationRules), and source pins that every board keyword's tag is sent
// and that each keyword activation is headed where its activation is made.
// remix 8.34: Chill-o-matic's frost burst played on itself; a trigger that answers its own event named itself as the target.
internal static class TriggerPresentationTests
{
    private static void Check(bool ok, string name)
    {
        if (!ok) throw new Exception("trigger keyword: " + name);
        Console.WriteLine("PASS trigger keyword: " + name);
    }

    internal static void Run(string root)
    {
        // One-shot keywords: the activation that clears the tag on its own source is that keyword's activation.
        Check(TriggerPresentationRules.SpentBy(TriggerPresentationRules.Spellburst, 0) == TriggerPresentationRules.Spellburst,
            "clearing SPELLBURST heads the block SPELLBURST");
        Check(TriggerPresentationRules.SpentBy(TriggerPresentationRules.Frenzy, 0) == TriggerPresentationRules.Frenzy, "clearing FRENZY heads the block FRENZY");
        Check(TriggerPresentationRules.SpentBy(TriggerPresentationRules.Spellburst, 1) == 0, "re-arming a Spellburst (Pen Flinger) is not a spend");
        Check(TriggerPresentationRules.SpentBy(TriggerPresentationRules.TriggerVisual, 0) == 0 && TriggerPresentationRules.SpentBy(TriggerPresentationRules.HonorableKill, 0) == 0,
            "a cleared repeatable keyword is not a spend");

        // Printed baubles: TRIGGER_VISUAL first, then END_OF_TURN_TRIGGER, then OVERHEAL; none, no keyword.
        Func<int[], Func<int, int>> prints = tags => tag => tags.Contains(tag) ? 1 : 0;
        Check(TriggerPresentationRules.PrintedBy(prints(new[] { 32, 3744 })) == 32, "TRIGGER_VISUAL wins over END_OF_TURN_TRIGGER");
        Check(TriggerPresentationRules.PrintedBy(prints(new[] { 3744 })) == 3744, "an END_OF_TURN_TRIGGER card heads its triggers 3744");
        Check(TriggerPresentationRules.PrintedBy(prints(new[] { 2821 })) == 2821, "an OVERHEAL card heads its triggers 2821");
        Check(TriggerPresentationRules.PrintedBy(prints(new[] { 1427, 1637, 1920 })) == 0, "keywords that are not trigger baubles print none");

        // In-hand transforms (remix 8.34: a Corrupt card was just swapped): the card's printed Corrupt or Infuse heads the
        // block that changes it. The client plays these from its auxiliary trigger spells, not an actor spell.
        Check(TriggerPresentationRules.HandTransformBy(prints(new[] { 1524 })) == TriggerPresentationRules.Corrupt, "a Corrupt card changing in hand is headed CORRUPT");
        Check(TriggerPresentationRules.HandTransformBy(tag => tag == TriggerPresentationRules.Infuse ? 3 : 0) == TriggerPresentationRules.Infuse,
            "an Infuse card (it prints its count) changing in hand is headed INFUSE");
        Check(TriggerPresentationRules.HandTransformBy(prints(new[] { 32, 1427 })) == 0, "a card with no in-hand transform keyword gets none");
        Check(TriggerPresentationRules.HandTransform.All(k => !TriggerPresentationRules.ClientAnimated.Contains(k)),
            "in-hand transform keywords are auxiliary trigger spells, not actor spells");

        // A trigger block never names its own source as its target; another target stays.
        Check(TriggerPresentationRules.TriggerTarget(15, 15) == 0, "a trigger answering its own damage names no target (Chill-o-matic)");
        Check(TriggerPresentationRules.TriggerTarget(15, 22) == 22, "a trigger aimed at another card keeps it");
        Check(TriggerPresentationRules.TriggerTarget(15, 0) == 0, "no target stays none");

        // remix 8.37: a Rumble Run Shrine vanished whenever its trigger fired; slot 0 of a Shrine's trigger effects is its fall
        // into sleep (TRLA_106, which prints DEATHRATTLE, keeps it in slot 1).
        Func<int, int> shrine = prints(new[] { 32, 1057 }), shrineRattle = prints(new[] { 217, 1057 }), plain = prints(new[] { 32 });
        Check(TriggerPresentationRules.ShrineEffectIndex(shrine, TriggerPresentationRules.TriggerVisual, 0) == 1,
            "a Shrine's own trigger skips its sleep FX (Halazzi's Guise)");
        Check(TriggerPresentationRules.ShrineEffectIndex(prints(new[] { 1057 }), 0, 0) == 1, "an unheaded Shrine trigger skips its sleep FX (Blood Pact)");
        Check(TriggerPresentationRules.ShrineEffectIndex(shrine, TriggerPresentationRules.Poisonous, 0) == 1, "a keyword-headed Shrine trigger skips it too");
        Check(TriggerPresentationRules.ShrineEffectIndex(shrine, TriggerPresentationRules.Deathrattle, 0) == 0, "a Shrine's fall (its Deathrattle) keeps its sleep FX");
        Check(TriggerPresentationRules.ShrineEffectIndex(shrineRattle, 0, 0) == 2, "TRLA_106: its sleep FX is slot 1, after its printed Deathrattle");
        Check(TriggerPresentationRules.ShrineEffectIndex(plain, TriggerPresentationRules.TriggerVisual, 0) == 0, "a card that is not a Shrine keeps slot 0");
        Check(TriggerPresentationRules.ShrineEffectIndex(shrine, TriggerPresentationRules.TriggerVisual, -1) == -1, "an empty boundary stays -1");

        // Every keyword the remix puts on an activation is one the pinned client animates (Deathrattle's skull is a death effect).
        var headed = TriggerPresentationRules.Spent.Concat(TriggerPresentationRules.Printed)
            .Concat(TriggerPresentationRules.EngineHeaded.Where(k => k != TriggerPresentationRules.Deathrattle)).Distinct().ToArray();
        Check(headed.All(k => TriggerPresentationRules.ClientAnimated.Contains(k)),
            "every keyword put on an activation selects an actor spell in the client");
        foreach (int keyword in new[] { TriggerPresentationRules.Spellburst, TriggerPresentationRules.Frenzy, TriggerPresentationRules.HonorableKill,
            TriggerPresentationRules.Overkill, TriggerPresentationRules.Overheal, TriggerPresentationRules.Inspire, TriggerPresentationRules.Lifesteal,
            TriggerPresentationRules.Poisonous, TriggerPresentationRules.TriggerVisual, TriggerPresentationRules.EndOfTurnTrigger })
            Check(headed.Contains(keyword), "keyword " + keyword + " is headed on its activation");

        // A minion with each keyword in play carries the tag its board visual is drawn from: each is a printed definition tag.
        string match = File.ReadAllText(Path.Combine(root, "plugin", "NativeMatch.cs"));
        int open = match.IndexOf("PrintedDefinitionTags = {", StringComparison.Ordinal);
        string printed = match.Substring(open, match.IndexOf("};", open, StringComparison.Ordinal) - open);
        var board = new (string Name, string Text)[] {
            ("TRIGGER_VISUAL", "GameTag.TRIGGER_VISUAL,"), ("DEATHRATTLE", "GameTag.DEATHRATTLE,"), ("INSPIRE", "GameTag.INSPIRE,"),
            ("LIFESTEAL", "GameTag.LIFESTEAL,"), ("OVERKILL", "GameTag.OVERKILL,"), ("REBORN", "GameTag.REBORN,"),
            ("SPELLBURST", "(GameTag)1427,"), ("FRENZY", "(GameTag)1637,"), ("HONORABLE_KILL", "(GameTag)1920,"),
            ("NON_KEYWORD_POISONOUS", "(GameTag)1944,"), ("OVERHEAL", "(GameTag)2821,"), ("VENOMOUS", "(GameTag)2853,"),
            ("END_OF_TURN_TRIGGER", "(GameTag)3744,") };
        foreach (var (name, text) in board) Check(printed.Contains(text), name + " is sent with the minion (its board visual)");
        Check(Regex.IsMatch(match, @"KeyValuePair<GameTag, int>\(GameTag\.POISONOUS,"), "POISONOUS is sent as live minion state");

        // Where each activation is headed.
        Check(Regex.IsMatch(match, @"MarkTriggerKeyword\(list, index\);") && match.Contains("TriggerPresentationRules.SpentBy(")
            && match.Contains("TriggerPresentationRules.PrintedBy(") && match.Contains("TriggerPresentationRules.HandTransformBy("),
            "the transport heads keywordless TRIGGER blocks through the shared rules");
        Check(match.Contains("Target = start.BlockType == BlockType.TRIGGER ? TriggerPresentationRules.TriggerTarget(start.Source, start.Target)"),
            "the transport names TRIGGER block targets through the shared rule");
        int mark = match.IndexOf("private void MarkTriggerKeyword(", StringComparison.Ordinal);
        string marker = match.Substring(mark, match.IndexOf("int keyword;", mark, StringComparison.Ordinal) - mark);
        Check(marker.Contains("TriggerPresentationRules.ShrineEffectIndex(")
            && marker.IndexOf("ShrineEffectIndex(", StringComparison.Ordinal) < marker.IndexOf("TriggerKeyword != 0) return;", StringComparison.Ordinal),
            "the transport sets a Shrine's FX slot through the shared rule, also on keyword-headed blocks");
        // remix 8.37: Prince Malchezaar's Start of Game (a legacy GAME_START trigger, EffectIndex 0) was never presented.
        Check(match.Contains("internal static bool PresentsStartOfGame(") && match.Contains("card[GameTag.START_OF_GAME] != 0")
            && Regex.Matches(match, @"IsStartOfGameBlock\(").Count >= 3 && Regex.Matches(match, @"PresentsStartOfGame\(LookupCard").Count >= 2,
            "printed START_OF_GAME deck cards (legacy GAME_START triggers too) go through the Start of Game presentation");
        foreach (var card in new[] { "KAR_096", "GIL_692", "GIL_826" })
            Check(Regex.IsMatch(match, @"\[""" + card + @"""\] = \(2, 0\)"), card + " has its StartOfGame FX slot");
        foreach (var (name, text) in new[] { ("CORRUPT", "(GameTag)1524,"), ("CORRUPTED_CARD", "(GameTag)1551,"), ("INFUSE", "(GameTag)2456,"),
            ("INFUSED", "(GameTag)2457,") })
            Check(printed.Contains(text), name + " is sent with the card in hand");
        string engine = Path.Combine(root, "engine", "SabberStoneCore", "src");
        string character = File.ReadAllText(Path.Combine(engine, "Model", "Entities", "Character.cs"));
        Check(character.Contains("triggerKeyword: (int)GameTag.OVERKILL"), "Overkill activations are headed OVERKILL");
        Check(character.Contains("triggerKeyword: (int)HonorableKillTag") && character.Contains("HonorableKillTag = (GameTag)1920"),
            "Honorable Kill activations are headed HONORABLE_KILL");
        string overheal = File.ReadAllText(Path.Combine(engine, "Actions", "HandHistoryRules.cs"));
        Check(Regex.Matches(overheal, @"Activation\(\w+, \(\) => .*, OverhealTag\)").Count == 2 && overheal.Contains("triggerKeyword: (int)keyword"),
            "both Overheal registries run inside an OVERHEAL activation");
        string kit = File.ReadAllText(Path.Combine(engine, "CardSets", "Client", "Sets", "REMIX_KIT", "RemixKit.cs"));
        int frenzy = kit.IndexOf("internal static Trigger Frenzy(", StringComparison.Ordinal);
        Check(frenzy >= 0 && kit.IndexOf("me[FrenzyTag] = 0;", frenzy, StringComparison.Ordinal) > frenzy,
            "the shared Frenzy helper spends FRENZY in its activation (the bauble goes, the burst plays)");
        int spellburst = kit.IndexOf("internal static Trigger OnSpellburst(", StringComparison.Ordinal);
        Check(spellburst >= 0 && kit.IndexOf("holder[Spellburst] = 0;", spellburst, StringComparison.Ordinal) > spellburst,
            "the shared OnSpellburst helper spends SPELLBURST in its activation");
        Check(File.ReadAllText(Path.Combine(engine, "CardSets", "Client", "Sets", "SCHOLOMANCE", "RemixScholomance.cs"))
            .Contains("=> RemixKit.OnSpellburst(run);"), "Scholomance Spellbursts use the shared helper");
    }
}
