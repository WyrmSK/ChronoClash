using System;
using System.Collections.Generic;
using System.Linq;
using BepInEx.Logging;

// remix 8.18: «un botón para probar la tienda y eso directamente, así no tengo que correr runs». Two rows on the Modes screen,
// «Probar tienda» and «Probar laboratorio», open the run screen on a shop or lab visit of an in-memory run (RunVisitSample:
// fifteen cards with affixes on some copies, a golden copy, gold, relics). The visit shows on the screens the option
// picks ([Remix] VisitScreensV2: the 8.14 screens or the v2 ones), so they can be tried without playing a run.
// The test never touches the save: while it is open, the run mode reads this run instead of the profile's
// (NativeRunModes.RunOf), and every change (a tab, a page, a purchase, a reroll, leaving) is the engine's on this run alone
// (NativeRunModes.Change, Write); no fight starts, no reward or flag is written. Leaving the visit (Skip, Back, Retire)
// or the run screen ends the test and goes back to the Modes screen; the client is served the profile's run again.
// Log lines start RUN_VISIT_TEST.
internal static class NativeRunVisitTest
{
    internal const string Tag = "RUN_VISIT_TEST";
    private static ManualLogSource log;
    private static RunState run;
    private static bool arrived;
    private static float started;

    // The test's run while the test is open, else null.
    internal static RunState Run => run;
    internal static bool Active => run != null;

    internal static void Install(ManualLogSource logger)
    {
        log = logger;
        bool es = (LocalNativeText.ClientLocale() ?? "").StartsWith("es", StringComparison.OrdinalIgnoreCase);
        // The Modes screen shows a row per client mode row (NativeModesMenu): Duels' and Tavern Brawl's rows carry the two tests.
        NativeModesMenu.Add(new NativeModesMenu.Entry("PVPDR", es ? "Probar tienda" : "Try the shop",
            es ? "Abre la tienda de la run con una run de prueba, sin jugar ni guardar nada." : "Opens the run's shop on a test run: nothing is played or saved.",
            () => NativeRunModes.Enabled, () => Start(false)));
        NativeModesMenu.Add(new NativeModesMenu.Entry("TAVERNBRAWL", es ? "Probar laboratorio" : "Try the lab",
            es ? "Abre el laboratorio de la run con una run de prueba, sin jugar ni guardar nada." : "Opens the run's lab on a test run: nothing is played or saved.",
            () => NativeRunModes.Enabled, () => Start(true)));
    }

    internal static void Start(bool lab)
    {
        string what = lab ? "lab" : "shop";
        try
        {
            RunDefinition definition = NativeRunModes.Current;
            if (definition == null) { log?.LogWarning(Tag + " " + what + ": no run mode"); return; }
            RunEngine engine = NativeRunModes.RunEngineOf(definition);
            RunClassStart start = definition.Classes.FirstOrDefault(c => c.Class == "MAGE") ?? definition.Classes.First();
            var cls = (SabberStoneCore.Enums.CardClass)Enum.Parse(typeof(SabberStoneCore.Enums.CardClass), start.Class);
            string hero = SabberStoneCore.Model.Cards.HeroCard(cls).Id;
            IEnumerable<string> pool = start.Deck.Concat(SabberStoneCore.Model.Cards.All
                .Where(c => c.Collectible && c.Class == cls && engine.Admission.CanPlay(c.Id)).Select(c => c.Id).OrderBy(id => id, StringComparer.Ordinal));
            RunState built = RunVisitSample.Build(engine, start.Class, hero, pool, lab);
            if (built == null || !engine.ShopOpen(built)) { log?.LogWarning(Tag + " " + what + ": no visit could be opened on the test run"); return; }
            run = built;
            arrived = false;
            started = UnityEngine.Time.realtimeSinceStartup;
            RunShopState shop = run.Remix.Shop;
            log?.LogInfo(Tag + " " + what + " opens on a test run (never saved): " + start.Class + ", " + run.Deck.Count + " cards ("
                + RunCopies.DeckAffixes(run).Count(a => a.Count > 0) + " copies with affixes), gold " + engine.Balance(run) + ", relics " + run.Passives.Count + ", tabs " + string.Join(",", engine.ShopTabs(run))
                + ", screens " + (NativeRunVisitMode.V2 ? "v2" : "8.14"));
            NativeRunModes.Open();
        }
        catch (Exception error) { log?.LogError(Tag + " " + what + " not opened: " + error); run = null; }
    }

    // Ends the test (the run screen was left, or the visit). The client is served the profile's run again, so nothing of
    // the test stays on its screens.
    internal static void End(string why)
    {
        if (run == null) return;
        run = null;
        log?.LogInfo(Tag + " ends: " + why);
        try
        {
            RunDefinition definition = NativeRunModes.Current;
            if (definition != null && GameSaveDataManager.Get() != null)
                NativeRunModes.Serve((GameSaveKeyId)definition.Client.ServerKey, GameSaveDataManager.Get().ApplyGameSaveDataUpdate);
        }
        catch (Exception error) { log?.LogWarning(Tag + " the profile's run not served again: " + error.Message); }
    }

    // Leaving the visit: the test ends and the Modes screen opens.
    internal static bool Leave(string why)
    {
        if (run == null) return false;
        End(why);
        NativeModesMenu.Open();
        return true;
    }

    // Every frame (NativeRunModes.Update): the test ends once the run screen is left, or when it never came up.
    internal static void Tick()
    {
        if (run == null || !SceneMgr.IsInitialized()) return;
        SceneMgr scene = SceneMgr.Get();
        if (scene.IsTransitioning()) return;
        bool adventure = scene.GetMode() == SceneMgr.Mode.ADVENTURE;
        if (adventure) arrived = true;
        else if (arrived) End("the run screen was left for " + scene.GetMode());
        else if (UnityEngine.Time.realtimeSinceStartup - started > 30f) End("the run screen did not open");
    }
}
