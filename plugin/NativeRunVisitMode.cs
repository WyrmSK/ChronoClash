using System;
using BepInEx.Configuration;
using BepInEx.Logging;

// remix 8.18: which visit screens the run shows. The 8.14 screens (NativeRunClassicShop, NativeRunClassicLab,
// NativeRunScreenFrame: the client's offer screen with our tabs, ribbons and plates around its three cards) are the default,
// the user's choice after the remix UI v2 screens froze or broke in 8.15-8.17. [Remix] VisitScreensV2 = true shows the v2
// mock-ups instead (NativeRunVisitScreens, NativeRunVisitKit), to keep working on them through the test visit
// (NativeRunVisitTest). With v2 off nothing of NativeRunVisitKit is laid out, and the shop's pages hold three cards, as
// the client's three slots show them (RunShopPages.Wide).
internal static class NativeRunVisitMode
{
    internal static bool V2 { get; private set; }

    internal static void Bind(ConfigFile config, ManualLogSource logger)
    {
        try
        {
            V2 = config.Bind("Remix", "VisitScreensV2", false,
                "Remix 8.18: the run's shop and lab visits show the remix UI v2 screens (the approved mock-ups, still being fixed). Off by default: the visits show the 8.14 screens, the client's offer screen with the run's tabs and prices around its cards.").Value;
        }
        catch (Exception error) { logger.LogWarning("RUN_VISIT_UI config unavailable, the 8.14 screens stay: " + error.Message); V2 = false; }
        RunShopPages.Wide = V2;
        logger.LogInfo("RUN_VISIT_UI visit screens: " + (V2 ? "remix UI v2" : "8.14 (VisitScreensV2 = false)"));
    }
}
