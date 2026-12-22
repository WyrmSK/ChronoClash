// Whether the chosen card of a GENERAL choice would stay on screen after the answer, and must be retired (ZONE=
// REMOVEDFROMGAME, which destroys the client Card). ChoiceCardMgr keeps the chosen card where it dealt it (HideChosen=false)
// until a zone change moves it; that card has no client Zone while it is an offer (SETASIDE).
//  - Still SETASIDE in the engine (Raptor's fixed options, refresh tokens): nothing will ever move it.
//  - Moved to GRAVEYARD (Adapt: Choose.cs sends the chosen adaptation there) while the client holds it nameless and without
//    CARDTYPE, as it holds every opposing offer (IsPublicHiddenTag): ZoneGraveyard.CanAcceptTags takes only typed cards
//    (minion, spell, weapon, hero, location...), so ZoneMgr finds no zone, the move is a no-op and the card back stays.
//    remix.8.3, Big Bad Wolf: Vicious Fledgling (UNG_075) adapted twice on turn 10 after Crackling Razormaw adapted it on
//    turn 8; the chosen backs stayed at the middle and right of the opposing fan for the rest of the match.
// A named or typed pick moves on its own (the human's Adapt spells, Discover to HAND, picks summoned to PLAY).
internal static class SpentChoiceActor
{
    // TAG_ZONE values, as the engine and the client share them.
    internal const int Graveyard = 4, SetAside = 6;

    internal static bool Lingers(int engineZone, int clientCardType, bool clientNamed)
    {
        if (engineZone == SetAside) return true;
        return engineZone == Graveyard && clientCardType == 0 && !clientNamed;
    }
}
