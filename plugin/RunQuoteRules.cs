using System.Collections.Generic;

// Client-free rules for NativeRunQuotes (remix 8.17). The user, of the bosses' and characters' talk balloons in a run (an
// adventure's scripted lines, a boss's emotes, the run screen's lines): "eso lo removemos todo". One switch, here.
internal static class RunQuoteRules
{
    // The single switch: true silences every boss and character line (balloon and voice) in run fights and on the run screen.
    internal const bool QuotesOff = true;

    // A mission line, a character quote or a run-screen line: silenced in a run fight and on the run screen, nowhere else (the
    // ladder's NPC emotes, the hub and Tavern Brawl keep theirs).
    internal static bool Silences(bool off, bool runFight, bool runScreen) => off && (runFight || runScreen);

    // A hero emote: only the opposing hero's, and only in a run fight. The player's own emotes stay, and the client dereferences
    // the spell it gets back for the player's side, so that side must never be cut.
    internal static bool SilencesEmote(bool off, bool runFight, bool opposingSide) => off && runFight && opposingSide;

    // remix 8.19: a mission's scripted intro, skipped in a run fight with its lines. The mulligan runs the game entity's
    // DoCustomIntro before the versus screen and DoActionsAfterIntroBeforeMulligan after it. Client 37.0.0.254477: only
    // KAR12_Portals (Nazra Wildaxe, mission 1767) redefines the first (Medivh summons Nazra through a portal, 1.5 s, two big
    // quotes, 4 s, a line, then the summon spell to its end, and the hero power shown 6 s later), only LOE15_Boss1 (Rafaam,
    // mission 1146) the second (he takes the player's deck and hands a replacement over, which no run fight does). Every
    // mission that redefines either step loses it, whatever the client version.
    internal static readonly string[] IntroSteps = { "DoCustomIntro", "DoActionsAfterIntroBeforeMulligan" };

    // The step that prepares DoActionsAfterIntroBeforeMulligan: LOE15_Boss1 hides both hands and decks in
    // DoAlternateMulliganIntro and shows them again only at the end of that after-intro step. Skipped only on a mission that
    // redefines that after-intro step too (elsewhere it is how a dungeon mission skips the mulligan), so nothing stays hidden.
    internal const string IntroHide = "DoAlternateMulliganIntro";

    // A mission's intro step is skipped in a run fight while the lines are off, nowhere else.
    internal static bool SkipsIntro(bool off, bool runFight) => off && runFight;

    // The intro methods of a mission type to skip, from the ones it declares itself.
    internal static string[] IntroSkips(ICollection<string> declared)
    {
        var skips = new List<string>();
        if (declared == null) return skips.ToArray();
        foreach (string step in IntroSteps) if (declared.Contains(step)) skips.Add(step);
        if (declared.Contains("DoActionsAfterIntroBeforeMulligan") && declared.Contains(IntroHide)) skips.Add(IntroHide);
        return skips.ToArray();
    }

    // RUN_QUOTES_OFF is logged once per match: true the first time a match key is seen, false for an empty key or a repeat.
    internal sealed class Once
    {
        private string last;
        internal bool First(string key)
        {
            if (string.IsNullOrEmpty(key) || key == last) return false;
            last = key;
            return true;
        }
    }
}
