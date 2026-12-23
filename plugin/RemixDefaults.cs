// What a fresh installation starts with. ChronoClash is the Dungeon Run on its own map from the first start; in a SoloStone build both stay
// off until the configuration file turns them on.
internal static class RemixDefaults
{
#if CHRONOCLASH
    internal const bool On = true;
#else
    internal const bool On = false;
#endif
    // The home screen with the shop, the collection and the gold for playing is still being tried (the user, 22/12): players do not have it.
    internal const bool HomeMenu = false;
}
