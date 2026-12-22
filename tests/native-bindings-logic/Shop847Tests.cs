using System;
using System.IO;
using R = TriggerPresentationRules;

// remix 8.47: the run shop's Remove tab (the popup's verb, the mark then remove of a deck row, the Reroll clear of the client's
// button, the hint line's copy without the header's words, the price tag labelled once drawn) and a Spellstone's upgrade in
// the hand that played an effect at the hero (Elder Jari's Mystic Barrier showed its armor twice).
internal static class Shop847Tests
{
    private static void Check(bool ok, string name)
    {
        if (!ok) throw new Exception("Shop 8.47: " + name);
        Console.WriteLine("PASS Shop 8.47: " + name);
    }

    internal static void Run(string root)
    {
        // remix 8.54: the Remove tab's popup names the card and its price and is answered Yes or No.
        Check(RunShopScreen.BuyLabel("enUS", "Remove") == "Yes" && RunShopScreen.BuyLabel("esES", "Remove") == "Sí" && RunShopScreen.CancelLabel("enUS", "Remove") == "No"
            && RunShopScreen.CancelLabel("esES", "Remove") == "No" && RunShopScreen.BuyLabel("enUS", "Cards") == "Buy" && RunShopScreen.CancelLabel("enUS", "Cards") == null,
            "the Remove tab's buttons say Yes and No (Sí, No)");
        Check(RunShopScreen.ConfirmText("Remove", "Siege Tank", null, 6, 42, "enUS") == "Remove Siege Tank from your deck for 6 gold?\n36 gold left.",
            "the popup names the card and its price");

        // A Spellstone's upgrade in the hand (its own CHANGE_ENTITY and tags) plays no effect; a block that touches the hero does.
        R.AimRow Start(int source, int target) => R.AimRow.BlockStart(R.TriggerBlock, source, target);
        R.AimRow Row(int entity) => new R.AimRow { Entity = entity, Tag = 44 };
        R.AimRow End() => R.AimRow.BlockEnd();
        Check(R.HandSelfChange(new[] { Start(42, 6), Row(42), Row(42), End() }, 0), "a Spellstone's upgrade block (Jasper after Armor) is the card's own change");
        Check(!R.HandSelfChange(new[] { Start(42, 6), Row(42), Row(6), End() }, 0), "a hand trigger that changes the hero keeps its effect");
        Check(!R.HandSelfChange(new[] { Start(42, 6), Row(42), new R.AimRow { MetaType = R.MetaTarget, Info = new[] { 6 } }, End() }, 0),
            "a hand trigger that aims at the hero keeps its effect");
        Check(!R.HandSelfChange(new[] { Start(42, 6), Row(42) }, 0), "a block still open is left alone");

        // Wiring pins.
        string plugin = Path.Combine(root, "plugin");
        string match = File.ReadAllText(Path.Combine(plugin, "NativeMatch.cs"));
        Check(match.Contains("TriggerPresentationRules.HandSelfChange(view, 0)") && match.Contains("TRIGGER_HAND_SELF"), "NativeMatch applies the hand rule and logs it");
        // remix 9.2: Corrupt, Infuse and the Spellstones: a spell's own effect lands on the card in the hand, not on the hero.
        Check(match.Contains("ShowOnHandCard(list, index, held, keyword);") && match.Contains("ShowOnHandCard(list, index, upgraded)) return;")
            && match.Contains("AuthoredSubSpells.HandUpgrade(card.Id, start.EffectIndex, keyword)") && match.Contains("SpellPrefabGuid = prefab, SourceEntityId = start.Source")
            && match.Contains("TargetEntityIds = new List<int> { start.Source }"),
            "a hand spell's own change shows its effect on the card");
        string slots = File.ReadAllText(Path.Combine(plugin, "NativePlayEffectSlots.cs")), rescue = File.ReadAllText(Path.Combine(plugin, "NativeSpellWatchdog.SubSpell.cs"));
        Check(slots.Contains("AuthoredSubSpells.Client = Effects;") && slots.Contains("card.m_SubSpellEffectDefs"), "the running client names each card's own effects");
        Check(rescue.Contains("typeof(Spell), \"OnSpellFinished\"") && rescue.Contains("c.GetType() == typeof(SubSpellController)")
            && File.ReadAllText(Path.Combine(plugin, "NativeSpellWatchdog.cs")).Contains("UpdateSubSpell(front, matchId, now, log)"), "an effect that never ends is finished, so it cannot hold the match");
        string kit = File.ReadAllText(Path.Combine(plugin, "NativeRunClassicKit.cs"));
        Check(kit.Contains("internal static ScreenBox FitTitle(") && !kit.Contains("TextLine("), "the visit has no line of text of its own: the title is fitted on the header line");
        string pick = File.ReadAllText(Path.Combine(plugin, "NativeRunDeckPick.cs"));
        string store = File.ReadAllText(Path.Combine(plugin, "NativeRunShop.cs"));
        int ask = store.IndexOf("internal static void AskToRemove(", StringComparison.Ordinal);
        Check(pick.Contains("NativeRunShop.AskToRemove(display, entry, gold, () =>") && pick.IndexOf("Actions?.RemoveCard?.Invoke(card)", StringComparison.Ordinal) > pick.IndexOf("NativeRunShop.AskToRemove(", StringComparison.Ordinal)
            && ask > 0 && store.IndexOf("if (pays && response == AlertPopup.Response.CONFIRM) yes();", ask, StringComparison.Ordinal) > ask, "a Remove row's one click asks in the client's popup, and only Yes removes");
        string tags = File.ReadAllText(Path.Combine(plugin, "NativeRunPriceTags.cs"));
        Check(tags.Contains("tag.Unlabelled") && tags.Contains("NUMBER NOT DRAWN"), "a price tag is labelled again once drawn");
        string frame = File.ReadAllText(Path.Combine(plugin, "NativeRunScreenFrame.cs"));
        string around = File.ReadAllText(Path.Combine(plugin, "NativeRunVisitClient.cs")), shop = File.ReadAllText(Path.Combine(plugin, "NativeRunClassicShop.cs"));
        Check(frame.Contains("NativeRunVisitClient.Show(display);") && shop.Contains("NativeRunVisitClient.Show(") && shop.Contains("NativeRunVisitClient.Hide();")
            && around.Contains("\"m_retireButton\"") && around.Contains("if (retireAway == null || NativeRunShop.IsOpen) return;"),
            "the client's Retire is away while a visit is on screen and back when none is");
        Check(around.Contains("bar.EnableIfNeeded();") && around.Contains("EndWithTrack(bar)"), "the deck list scrolls once its rows pass the track's end");
    }
}
