using System;
using System.Collections.Generic;
using System.Reflection;
using BepInEx.Logging;
using HarmonyLib;
using UnityEngine;

// remix 8.15: the Game Menu (Esc) has a red "Retire run" row while a run is open outside a fight: on the run's map and on the run
// screen (its play mat and the shop, lab and event visits). A screen that fails to draw its own buttons can then always be left.
// Confirmed, it gives the run up the way that screen's own Retire does: on the map as the map's Retire (NativeRunMapProbe), on the
// run screen through the client's own Retire answer (AdventureDungeonCrawlDisplay.OnRetirePopupResponse, which NativeRunModes
// saves first and then leaves for the hero picker). The row is the client's own menu button, made red by the client's own call.
internal static class NativeRunPauseRetire
{
    internal const string RowName = "SoloStoneRetireRun";
    private static ManualLogSource log;
    private static UIBButton row;
    private static readonly FieldInfo RedMaterial = AccessTools.Field(typeof(GameMenu), "m_redButtonMaterial");
    private static readonly MethodInfo MakeRed = AccessTools.Method(typeof(ButtonListMenu), "MakeButtonRed");
    private static readonly MethodInfo RetireAnswer = AccessTools.Method(typeof(AdventureDungeonCrawlDisplay), "OnRetirePopupResponse");

    internal static void Initialize(Harmony harmony, ManualLogSource logger)
    {
        log = logger;
        harmony.Patch(AccessTools.Method(typeof(GameMenu), "Awake"), postfix: new HarmonyMethod(typeof(NativeRunPauseRetire), nameof(AddRow)));
        harmony.Patch(AccessTools.Method(typeof(GameMenu), "GetButtons"), postfix: new HarmonyMethod(typeof(NativeRunPauseRetire), nameof(ListRow)));
    }

    private static string Locale => LocalNativeText.ClientLocale();
    internal static string Label(bool spanish) => Label(spanish ? "esES" : "enUS");
    internal static string Label(string locale) => PluginText.Pick(locale, "run.retire.button", "Retire run", "Retirar la run");

    // Where the row shows: a run is on and its map or its run screen is up (never in a fight: the menu has Concede there).
    private static bool Shown()
    {
        if (!NativeRunModes.Enabled || !SceneMgr.IsInitialized()) return false;
        SceneMgr.Mode mode = SceneMgr.Get().GetMode();
        if (mode == SceneMgr.Mode.LETTUCE_MAP) return NativeRunMapProbe.RunMapOpen && NativeRunModes.RunActive;
        return mode == SceneMgr.Mode.ADVENTURE && NativeRunModes.OnRunScreen && NativeRunModes.RunActive;
    }

    private static void AddRow(GameMenu __instance)
    {
        try
        {
            row = null;
            row = __instance.CreateMenuButton(RowName, Label(Locale), _ => Pressed(__instance));
            Material red = RedMaterial?.GetValue(__instance) as Material;
            if (MakeRed != null && red != null) MakeRed.Invoke(__instance, new object[] { row, red });
            row.gameObject.SetActive(false);
        }
        catch (Exception error) { log?.LogWarning("RUN_RETIRE_MENU row not added: " + error.Message); }
    }

    private static void ListRow(GameMenu __instance, ref List<UIBButton> __result)
    {
        try
        {
            if (row == null || __result == null || !row.transform.IsChildOf(__instance.transform.root)) return;
            __result.Remove(row);
            if (!Shown()) { row.gameObject.SetActive(false); return; }
            row.SetText(Label(Locale));
            __result.Insert(0, row);
        }
        catch (Exception error) { log?.LogWarning("RUN_RETIRE_MENU menu: " + error.Message); }
    }

    private static void Pressed(GameMenu menu)
    {
        try
        {
            var bar = BnetBar.Get();
            if (bar != null) bar.HideGameMenu(); else menu.GameMenuHide();
            string locale = Locale;
            DialogManager.Get()?.ShowPopup(new AlertPopup.PopupInfo {
                m_headerText = PluginText.Pick(locale, "run.retire.confirm.header", "Retire the run?", "¿Retirar la run?"),
                m_text = PluginText.Pick(locale, "run.retire.confirm.body", "The run ends now and pays what it has earned so far. This cannot be undone.",
                    "La run termina ahora y se cobra lo ganado hasta acá. No se puede deshacer."),
                m_showAlertIcon = true,
                m_responseDisplay = AlertPopup.ResponseDisplay.CONFIRM_CANCEL,
                m_confirmText = Label(locale),
                m_keyboardEscIsCancel = true,
                m_responseCallback = (response, data) => { if (response == AlertPopup.Response.CONFIRM) Retire(); },
            });
        }
        catch (Exception error) { log?.LogError("RUN_RETIRE_MENU press failed: " + error); }
    }

    private static void Retire()
    {
        try
        {
            if (!Shown()) { log?.LogWarning("RUN_RETIRE_MENU retire refused: no open run screen or map"); return; }
            if (SceneMgr.Get().GetMode() == SceneMgr.Mode.LETTUCE_MAP)
            {
                log?.LogInfo("RUN_RETIRE_MENU retire from the map");
                NativeRunMapProbe.RetireFromMenu();
                return;
            }
            AdventureDungeonCrawlDisplay display = AdventureDungeonCrawlDisplay.Get();
            if (display != null && RetireAnswer != null)
            {
                log?.LogInfo("RUN_RETIRE_MENU retire from the run screen (the client's Retire answer)");
                RetireAnswer.Invoke(display, new object[] { AlertPopup.Response.CONFIRM, null });
                return;
            }
            log?.LogInfo("RUN_RETIRE_MENU retire from the run screen (no display: the run is retired and the run mode opens again)");
            NativeRunModes.RetireFromMap();
            NativeRunModes.ToHeroPicker("retire (Game Menu)");
        }
        catch (Exception error) { log?.LogError("RUN_RETIRE_MENU retire failed: " + error); }
    }
}
