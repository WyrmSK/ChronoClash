// What a fresh installation starts with. ChronoClash is the Dungeon Run on its own map from the first start; in a SoloStone build both stay
// off until the configuration file turns them on.
internal static class RemixDefaults
{
#if CHRONOCLASH
    internal const bool On = true;
#else
    internal const bool On = false;
#endif
}
