using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using BepInEx;
using BepInEx.Configuration;
using BepInEx.Logging;
using HarmonyLib;
using UnityEngine;

// Remix 9.9: the standalone game's bug button, a twin of the bottom bar's gear at its left (rules: BugButtonRules). It is a copy of the
// client's own button, so its frame, glow, sound and tooltip are the gear's; only the gear inside is painted over with the bug, whose
// picture (bug.tga) is in the "loading" folder next to the client. The gear and what it does are not touched. The bar's currency
// counters move left to make room. Pressing it, or Report Bug in the game menu, opens the Report Issue window (or the form the config names).
internal static class NativeRunBugButton
{
    private static readonly FieldInfo Face = AccessTools.Field(typeof(BnetBarMenuButton), "m_defaultBackground");
    private static ManualLogSource log;
    private static string form;
    private static BugButtonRules.Picture picture;
    private static BnetBarMenuButton button, gear;
    private static Texture2D drawn;
    private static bool on, failed;

    internal static bool Active => on;

    internal static void Install(Harmony harmony, ManualLogSource logger, ConfigFile config, bool standalone)
    {
        log = logger;
        if (!standalone) return;
        on = true;
        try
        {
            form = BugButtonRules.Form(config.Bind("Remix", "BugForm", "",
                "The web address (https) the bug button opens. Empty: the Report Issue window, which saves a zip for Discord.").Value);
            string file = RemixMedia.Loading("bug.tga");
            if (!File.Exists(file)) { log.LogInfo("BUG_BUTTON only in the game menu: no bug.tga in the loading folder"); return; }
            picture = BugButtonRules.ReadTga(File.ReadAllBytes(file));
            harmony.Patch(AccessTools.DeclaredMethod(typeof(BnetBar), "PositionBGGuideAndCurrencyFrame") ?? throw new MissingMethodException("BnetBar", "PositionBGGuideAndCurrencyFrame"),
                prefix: new HarmonyMethod(typeof(NativeRunBugButton), nameof(BesideTheGear)));
            harmony.Patch(AccessTools.DeclaredMethod(typeof(BnetBarMenuButton), "ShowGameMenuTooltip") ?? throw new MissingMethodException("BnetBarMenuButton", "ShowGameMenuTooltip"),
                prefix: new HarmonyMethod(typeof(NativeRunBugButton), nameof(Tooltip)) { priority = Priority.First });
            log.LogInfo("BUG_BUTTON on, form=" + (form != null));
        }
        catch (Exception error) { picture = null; log.LogWarning("BUG_BUTTON only in the game menu: " + error.Message); }
    }

    // BnetBar.UpdateLayout, once the gear is in its place: the bug goes to its left, and what stood by the gear stands by the bug.
    private static void BesideTheGear(BnetBar __instance, ref GameObject anchorObject)
    {
        if (picture == null || failed) return;
        try
        {
            BnetBarMenuButton now = __instance.m_menuButton;
            if (now == null || anchorObject != now.gameObject || !now.gameObject.activeInHierarchy) return;
            if (button == null || gear != now) Create(now);
            if (!button.gameObject.activeSelf) button.gameObject.SetActive(true);
            var face = Face.GetValue(now) as MeshRenderer;
            button.transform.localScale = now.transform.localScale;
            button.transform.localRotation = now.transform.localRotation;
            button.transform.position = now.transform.position + Vector3.left * (face.bounds.size.x * 1.08f);
            anchorObject = button.gameObject;
        }
        catch (Exception error) { Fail(error); }
    }

    private static void Create(BnetBarMenuButton source)
    {
        if (button != null) UnityEngine.Object.Destroy(button.gameObject);
        button = null;
        BnetBarMenuButton copy = UnityEngine.Object.Instantiate(source, source.transform.parent);
        try
        {
            copy.name = "SoloStoneBugButton";
            copy.ClearEventListeners();
            copy.LockHighlight(false);
            Paint(Face.GetValue(copy) as MeshRenderer ?? throw new MissingFieldException("the gear has no face"));
            copy.AddEventListener(UIEventType.RELEASE, _ => Press());
            copy.SetEnabled(true);
        }
        catch { UnityEngine.Object.Destroy(copy.gameObject); throw; }
        button = copy; gear = source;
        log.LogInfo("BUG_BUTTON made beside the gear");
    }

    // The client's picture of the button is read back from the sheet at run time; nothing of it is kept or shipped.
    private static void Paint(MeshRenderer face)
    {
        Material material = face.material;
        if (drawn == null)
        {
            Texture sheet = material.mainTexture;
            if (sheet == null || sheet.width != BugButtonRules.Sheet || sheet.height != BugButtonRules.Sheet)
                throw new InvalidOperationException("the button's sheet is " + (sheet == null ? "missing" : sheet.name + " " + sheet.width + "x" + sheet.height));
            const int wide = BugButtonRules.PixelsWide, high = BugButtonRules.PixelsHigh;
            RenderTexture target = RenderTexture.GetTemporary(wide, high, 0), previous = RenderTexture.active;
            var made = new Texture2D(wide, high, TextureFormat.RGBA32, true) { name = "SoloStoneBugButton", wrapMode = TextureWrapMode.Clamp };
            try
            {
                Graphics.Blit(sheet, target, Part, From);
                RenderTexture.active = target;
                made.ReadPixels(new Rect(0, 0, wide, high), 0, 0);
                Color32[] pixels = made.GetPixels32();
                var bytes = new byte[pixels.Length * 4];
                for (int i = 0; i < pixels.Length; i++) { bytes[i * 4] = pixels[i].r; bytes[i * 4 + 1] = pixels[i].g; bytes[i * 4 + 2] = pixels[i].b; bytes[i * 4 + 3] = pixels[i].a; }
                BugButtonRules.Compose(bytes, picture);
                for (int i = 0; i < pixels.Length; i++) pixels[i] = new Color32(bytes[i * 4], bytes[i * 4 + 1], bytes[i * 4 + 2], bytes[i * 4 + 3]);
                made.SetPixels32(pixels);
                made.Apply(true);
                drawn = made;
            }
            finally
            {
                RenderTexture.active = previous;
                RenderTexture.ReleaseTemporary(target);
                if (drawn != made) UnityEngine.Object.Destroy(made);
            }
        }
        // The mesh keeps the sheet's coordinates: the new picture is stretched to where the button was on the sheet.
        material.mainTexture = drawn;
        material.mainTextureScale = new Vector2(1f / Part.x, 1f / Part.y);
        material.mainTextureOffset = new Vector2(-From.x / Part.x, -From.y / Part.y);
    }
    private static Vector2 Part => new Vector2((float)BugButtonRules.Wide / BugButtonRules.Sheet, (float)BugButtonRules.High / BugButtonRules.Sheet);
    private static Vector2 From => new Vector2((float)BugButtonRules.Left / BugButtonRules.Sheet, (float)BugButtonRules.Bottom / BugButtonRules.Sheet);

    private static void Tooltip(BnetBarMenuButton __instance, ref string tooltipHeader, ref string tooltipDescription)
    {
        if (button == null || __instance != button) return;
        string locale = LocalNativeText.ClientLocale();
        tooltipHeader = PluginText.Get(locale, "bug.tip.header", BugButtonRules.TipHeader);
        tooltipDescription = PluginText.Get(locale, "bug.tip.text", BugButtonRules.TipText);
    }

    // NativeRunRoute.Update, every frame: shown and pressable when the gear is, and lit only under the mouse (the copy would also light
    // up with the game menu, as the gear does).
    internal static void Update()
    {
        if (button == null || failed) return;
        try
        {
            bool there = gear != null && gear.gameObject.activeInHierarchy;
            if (button.gameObject.activeSelf != there) button.gameObject.SetActive(there);
            if (!there) return;
            if (button.IsEnabled() != gear.IsEnabled()) button.SetEnabled(gear.IsEnabled());
            button.LockHighlight(button.GetInteractionState() == PegUIElement.InteractionState.Over);
        }
        catch (Exception error) { Fail(error); }
    }

    private static void Press()
    {
        try
        {
            if (button != null) button.GetComponent<TooltipZone>()?.HideTooltip();
            BnetBar.Get()?.HideGameMenu();
            NativeReportUI.Report();
        }
        catch (Exception error) { log?.LogWarning("BUG_BUTTON press: " + error.Message); }
    }

    // False without a form: the Report Issue window opens instead.
    internal static bool OpenForm(int lane)
    {
        if (!on || form == null) return false;
        if (!NativeHelpText.OpensBrowser(lane)) { log?.LogInfo("BUG_BUTTON dry-run OpenURL lane=" + lane); return true; }
        Application.OpenURL(Filled());
        log?.LogInfo("BUG_BUTTON form opened");
        return true;
    }

    // The form with the version, class, boss and relics of the run under way (or the last one); as it is if any of it cannot be read.
    private static string Filled() => Told((version, hero, boss, relics) => BugButtonRules.Filled(form, version, hero, boss, relics));

    // The same as a post for Discord (BugButtonRules.Report).
    internal static string Report() => Told((version, hero, boss, relics) =>
        BugButtonRules.Report(version, RemixMode.Balanced ? "Balance" : "Madness", hero, boss, relics));

    private static string Told(Func<string, string, string, List<string>, string> tell)
    {
        string version = null;
        try
        {
            version = NativeRunTelemetry.Version();
            RunDefinition definition = NativeRunModes.Current;
            RunState run = definition == null ? null : LocalLadder.Profile?.RunOf(definition);
            string at = run?.NextBoss ?? run?.LostTo ?? run?.BossesFought?.LastOrDefault();
            string boss = at == null ? null : NativeRunTelemetry.CardName(definition.Boss(at)?.Hero) ?? at;
            return tell(version, run?.Class,
                run == null ? null : (boss == null ? "" : boss + ", ") + "round " + run.Round + (run.Remix?.Ascension > 0 ? ", Ascension " + run.Remix.Ascension : ""),
                run?.Passives?.Select(id => NativeRunTelemetry.CardName(id) ?? id).ToList());
        }
        catch (Exception error)
        {
            log?.LogInfo("BUG_BUTTON the run is not told: " + error.Message);
            return tell(version, null, null, null);
        }
    }

    private static void Fail(Exception error)
    {
        failed = true;
        log?.LogError("BUG_BUTTON off until the next start, Report Bug stays in the game menu: " + error);
        try { if (button != null) UnityEngine.Object.Destroy(button.gameObject); } catch { }
        button = null;
    }
}
