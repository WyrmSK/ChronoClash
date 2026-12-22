// remix 8.18: the 8.14 visit screens again, the default (the user's choice after 8.15-8.17), restored from 55e4273b.
// The remix UI v2 screens (NativeRunVisitScreens) show instead with [Remix] VisitScreensV2 = true (NativeRunVisitMode).
using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using BepInEx.Logging;
using HarmonyLib;
using UnityEngine;
using ScreenBox = RunScreenLayout.Box;

// remix UI kit: the pieces the run's store screens share (shop, lab, events), all the client's own, made at run time:
// - measuring what the client drew: the three option cards, the play mat's header (the title), Back, and every clickable
//   part of the run screen that is not ours (to keep clear of it);
// - buttons: clones of the screen's Back (NativeRunOfferButtons.Create), placed by their measured box, tinted with
//   NativeButtonTint from their native plate every time (so a tab can be lit, then plain again);
// - plates that only show a value (the gold counter, "Reroll · used"): disabled Back clones;
// - the title: the play mat's header, made smaller when the header line's counters leave it less room;
// - waiting until the cards' intro has settled before laying out, and one layout line per screen in the log, with a
//   warning for whatever would leave the screen, cover the cards, a client part or another piece.
// RunScreenLayout has the rules; NativeRunScreenFrame lays a screen out; each screen (NativeRunClassicShop, NativeRunLab,
// NativeRunEventScreen) says what goes in its rows. Not live-tested.
internal static class NativeRunClassicKit
{
    internal static ManualLogSource Log;
    private static readonly System.Reflection.FieldInfo HeaderText = AccessTools.Field(typeof(AdventureDungeonCrawlPlayMat), "m_headerText");
    private static readonly System.Reflection.FieldInfo RewardOptions = AccessTools.Field(typeof(AdventureDungeonCrawlPlayMat), "m_rewardOptions");
    private static readonly Dictionary<UIBButton, List<KeyValuePair<MeshRenderer, Material>>> natives = new Dictionary<UIBButton, List<KeyValuePair<MeshRenderer, Material>>>();
    private static readonly Dictionary<UIBButton, string> tints = new Dictionary<UIBButton, string>();
    private static readonly Dictionary<string, UIBButton> plates = new Dictionary<string, UIBButton>(StringComparer.Ordinal);

    internal static string Locale => LocalNativeText.ClientLocale();

    // ---- Measuring (screen pixels, y up).

    internal static ScreenBox Of(Rect r) => new ScreenBox(r.x, r.y, r.width, r.height);

    internal static Camera CameraOf(Component part) => part == null ? null : CameraUtils.FindFirstByLayerMask(1 << part.gameObject.layer);

    // The option cards on screen, together. A slot wholly off the screen is the empty one of an offer of 1 or 2 and is left
    // out, however far its place lands (8.23: on re-entering the run it landed less than two screens away, was counted, and
    // pulled the tabs and counters to the side). Only when no card is on the screen do the others count, so the caller sees
    // that the whole offer is off it.
    internal static ScreenBox Cards(AdventureDungeonCrawlDisplay display)
    {
        var shown = new List<Rect>();
        var off = new List<Rect>();
        foreach (AdventureDungeonCrawlRewardOption option in Options(display))
        {
            if (option == null || !option.gameObject.activeInHierarchy) continue;
            Camera camera = CameraOf(option);
            Rect r = camera == null ? Rect.zero : NativeRematchUI.ScreenRect(camera, option.gameObject);
            if (r.width <= 0 || r.height <= 0) continue;
            (r.xMax > 0 && r.xMin < Screen.width && r.yMax > 0 && r.yMin < Screen.height ? shown : off).Add(r);
        }
        List<Rect> counted = shown.Count > 0 ? shown : off;
        return counted.Count == 0 ? default : Of(Rect.MinMaxRect(counted.Min(r => r.xMin), counted.Min(r => r.yMin), counted.Max(r => r.xMax), counted.Max(r => r.yMax)));
    }

    internal static IEnumerable<AdventureDungeonCrawlRewardOption> Options(AdventureDungeonCrawlDisplay display) =>
        (display?.m_playMat == null ? null : RewardOptions?.GetValue(display.m_playMat) as IEnumerable<AdventureDungeonCrawlRewardOption>)
        ?? Enumerable.Empty<AdventureDungeonCrawlRewardOption>();

    internal static Component Header(AdventureDungeonCrawlDisplay display) =>
        display?.m_playMat == null ? null : HeaderText?.GetValue(display.m_playMat) as Component;

    // The play mat's header as drawn: the screen's title.
    internal static ScreenBox Title(AdventureDungeonCrawlDisplay display)
    {
        Component header = Header(display);
        Camera camera = CameraOf(header);
        return header == null || camera == null || !header.gameObject.activeInHierarchy ? default : Of(Drawn(camera, header.gameObject));
    }

    // A button's hit body on screen (its drawn parts when it has no live collider, e.g. a disabled plate).
    internal static ScreenBox Measure(UIBButton button)
    {
        Camera camera = CameraOf(button);
        if (camera == null) return default;
        Rect r = NativeRematchUI.ScreenRect(camera, button.gameObject);
        return Of(r.width > 0 ? r : Drawn(camera, button.gameObject));
    }

    // What a renderer tree draws, on screen.
    internal static Rect Drawn(Camera camera, GameObject root)
    {
        bool any = false; float left = 0, right = 0, bottom = 0, top = 0;
        foreach (Renderer renderer in root.GetComponentsInChildren<Renderer>(false))
        {
            if (!renderer.enabled) continue;
            Bounds b = renderer.bounds;
            for (int corner = 0; corner < 8; corner++)
            {
                Vector3 p = camera.WorldToScreenPoint(new Vector3((corner & 1) == 0 ? b.min.x : b.max.x, (corner & 2) == 0 ? b.min.y : b.max.y, (corner & 4) == 0 ? b.min.z : b.max.z));
                if (!any) { left = right = p.x; bottom = top = p.y; any = true; }
                left = Mathf.Min(left, p.x); right = Mathf.Max(right, p.x); bottom = Mathf.Min(bottom, p.y); top = Mathf.Max(top, p.y);
            }
        }
        return any ? Rect.MinMaxRect(left, bottom, right, top) : Rect.zero;
    }

    // Every clickable part of the run screen that is not ours and not an option card (Back, the deck, the right panel's
    // buttons...): what our pieces must keep clear of. Named by their object names for the log.
    internal static List<KeyValuePair<string, ScreenBox>> ClientParts(AdventureDungeonCrawlDisplay display)
    {
        var parts = new List<KeyValuePair<string, ScreenBox>>();
        if (display == null) return parts;
        var options = new HashSet<Transform>(Options(display).Where(o => o != null).Select(o => o.transform));
        foreach (PegUIElement element in display.GetComponentsInChildren<PegUIElement>(false))
        {
            if (element == null || !element.gameObject.activeInHierarchy || element.name.StartsWith("SoloStone", StringComparison.Ordinal)) continue;
            if (options.Any(o => element.transform.IsChildOf(o))) continue;
            Collider collider = element.GetComponent<Collider>();
            if (collider == null || !collider.enabled) continue;
            Camera camera = CameraOf(element);
            Rect r = camera == null ? Rect.zero : NativeRematchUI.ScreenRect(camera, element.gameObject);
            if (r.width <= 0 || r.height <= 0 || r.xMax < 0 || r.yMax < 0 || r.xMin > Screen.width || r.yMin > Screen.height) continue;
            parts.Add(new KeyValuePair<string, ScreenBox>(element.name, Of(r)));
        }
        return parts;
    }

    // ---- Buttons.

    // Puts a button's measured box on `want`: centred on it, scaled down when `want` is narrower (a row that had to shrink).
    internal static void PlaceAt(UIBButton button, ScreenBox want)
    {
        Camera camera = CameraOf(button);
        if (camera == null || want.Empty) return;
        ScreenBox got = Measure(button);
        if (!got.Empty && want.W < got.W * 0.98f)
        {
            button.transform.localScale *= want.W / got.W;
            got = Measure(button);
        }
        Vector3 at = camera.WorldToScreenPoint(button.transform.position);
        Vector2 offset = got.Empty ? Vector2.zero : new Vector2(got.CenterX - at.x, got.CenterY - at.y);
        button.transform.position = camera.ScreenToWorldPoint(new Vector3(want.CenterX - offset.x, want.CenterY - offset.y, at.z));
    }

    // Remembers a clone's native materials (call it before its first tint).
    internal static void Remember(UIBButton button)
    {
        if (button == null || natives.ContainsKey(button)) return;
        foreach (UIBButton gone in natives.Keys.Where(b => b == null).ToList()) { natives.Remove(gone); tints.Remove(gone); }
        natives[button] = button.GetComponentsInChildren<MeshRenderer>(true).Select(r => new KeyValuePair<MeshRenderer, Material>(r, r.sharedMaterial)).ToList();
    }

    // A tint from the native plate (NativeButtonTint tints whatever material it finds, so the last tint is undone first).
    // name null: the native plate.
    internal static void Tint(UIBButton button, string name, Color colour)
    {
        if (button == null) return;
        Remember(button);
        tints.TryGetValue(button, out string had);
        if (had == name) return;
        foreach (var pair in natives[button]) if (pair.Key != null) pair.Key.sharedMaterial = pair.Value;
        if (name != null) NativeButtonTint.Apply(button, name, colour);
        tints[button] = name;
    }

    // A plate that shows a value (a counter, a used action): a disabled Back clone, tinted, by key.
    internal static UIBButton Plate(UIBButton back, string key, string text, string tint, Color colour, float width = 1f)
    {
        plates.TryGetValue(key, out UIBButton plate);
        if (plate == null || plate.transform.parent != back.transform.parent)
        {
            if (plate != null) UnityEngine.Object.Destroy(plate.gameObject);
            plate = NativeRunOfferButtons.Create(back, "SoloStoneRunPlate" + key, () => { });
            plates[key] = plate;
        }
        plate.SetText(text);
        NativeButtonKit.Fit(plate, width);
        NativeRunOfferButtons.Place(plate, back, 0);
        Tint(plate, tint, colour);
        plate.gameObject.SetActive(true);
        plate.SetEnabled(false);
        return plate;
    }

    internal static void HidePlate(string key)
    {
        if (plates.TryGetValue(key, out UIBButton plate) && plate != null) plate.gameObject.SetActive(false);
    }

    internal static void HideAllPlates()
    {
        foreach (UIBButton plate in plates.Values) if (plate != null) plate.gameObject.SetActive(false);
        HideGoldCounter();
    }

    // ---- remix 8.48 (the user: "42 gold" showed no coin): the run's gold on the client's own counter (NativeCurrencyCounter:
    // the bottom bar's frame, its coin and its number), beside Back's parent like the plates. Null while that counter is
    // being made (the frame shows the gold plate meanwhile).

    private static GameObject goldCounter;

    internal static GameObject GoldCounter(UIBButton back, int amount)
    {
        if (back == null) return null;
        Camera camera = CameraOf(back);
        if (goldCounter == null || goldCounter.transform.parent != back.transform.parent)
        {
            if (goldCounter != null) UnityEngine.Object.Destroy(goldCounter);
            goldCounter = NativeCurrencyCounter.Make(false, back.transform.parent, back.gameObject.layer, camera, "SoloStoneRunGoldCounter");
            if (goldCounter == null) return null;
        }
        goldCounter.SetActive(true);
        NativeCurrencyCounter.Raise(goldCounter, back.gameObject);
        NativeCurrencyCounter.SetLabel(goldCounter, RunVisitTexts.Count(amount), force: true);
        return goldCounter;
    }

    internal static void HideGoldCounter()
    {
        if (goldCounter != null) goldCounter.SetActive(false);
    }

    // Fitted inside `want`, nearer than Back, its coin and its number in the middle of its bar; where it landed.
    internal static ScreenBox PlaceGoldCounter(GameObject counter, UIBButton back, ScreenBox want)
    {
        Camera camera = CameraOf(back);
        if (counter == null || camera == null) return default;
        float z = camera.WorldToScreenPoint(back.transform.position).z * 0.97f;
        RunVisitLayout.Box got = NativeCurrencyCounter.FitCounter(counter, camera, new RunVisitLayout.Box(want.X, want.Y, want.W, want.H), z);
        return new ScreenBox(got.X, got.Y, got.W, got.H);
    }

    // The counter's coin and number on screen, for the log: " coin=(…) number=(…)", with a warning word for one not drawn or
    // outside the counter.
    internal static string GoldParts(GameObject counter, ScreenBox box, Camera view = null)
    {
        Camera camera = view != null ? view : counter == null ? null : CameraOf(counter.transform);
        if (camera == null) return " coin=none number=none";
        GameObject icon = NativeCurrencyCounter.IconIn(counter);
        ScreenBox coin = icon == null ? default : Of(Drawn(camera, icon));
        ScreenBox number = default;
        foreach (Component text in NativeCurrencyCounter.Numbers(counter))
            if (ProfileFormKit.RenderedBounds(text, drawnOnly: true) is Bounds b && ProfileFormKit.ScreenRect(b, camera) is Rect r && r.width > 0) { number = Of(r); break; }
        return " coin=" + coin + (coin.Empty ? " COIN NOT DRAWN" : coin.Inside(box, 3f) ? "" : " COIN OUTSIDE")
            + " number=" + number + (number.Empty ? " NUMBER NOT DRAWN" : number.Inside(box, 3f) ? "" : " NUMBER OUTSIDE")
            + (!coin.Empty && !number.Empty && RunScreenLayout.Overlap(coin, number) ? " COIN MEETS NUMBER" : "");
    }

    // A button sized and labelled for a row: one width for every button of the row (a multiple of Back's).
    internal static void Label(UIBButton button, string text, float width = 1f)
    {
        button.SetText(text);
        NativeButtonKit.Fit(button, width);
    }

    internal static string TextOf(UIBButton button)
    {
        try { Component label = NativeButtonKit.LabelOf(button); return label?.GetType().GetProperty("Text")?.GetValue(label, null) as string ?? ""; }
        catch (Exception) { return ""; }
    }

    // A label that does not fit its plate (the client's text box grows past it): a warning.
    internal static void CheckLabel(UIBButton button, string name, List<string> warnings)
    {
        Component label = NativeButtonKit.LabelOf(button);
        Camera camera = CameraOf(button);
        if (label == null || camera == null) return;
        ScreenBox text = Of(Drawn(camera, label.gameObject)), plate = Measure(button);
        if (!text.Empty && !plate.Empty && !text.Inside(plate, 2f)) warnings.Add("text of " + name + " '" + TextOf(button) + "' " + text + " overflows its plate " + plate);
    }

    // ---- The title (remix 8.54: what the tab asks is beside it, no line of its own under the rows).

    private static Component titled;
    private static Vector3 titleScale;

    // The play mat's header no wider than maxWidth (0: at its own size), and where it is then.
    internal static ScreenBox FitTitle(AdventureDungeonCrawlDisplay display, float maxWidth)
    {
        Component header = Header(display);
        if (header == null) return default;
        if (titled != header) { TitleBack(); titled = header; titleScale = header.transform.localScale; }
        header.transform.localScale = titleScale;
        ScreenBox own = Title(display);
        if (maxWidth <= 0 || own.Empty || own.W <= maxWidth) return own;
        header.transform.localScale = titleScale * (maxWidth / own.W * 0.98f);
        return Title(display);
    }

    // The header at its own size again (the other run screens use it too).
    internal static void TitleBack()
    {
        if (titled != null) titled.transform.localScale = titleScale;
        titled = null;
    }

    // An affix keyword token ("{k:685}") as the client names it.
    internal static string Resolve(string text) => text == null ? null : System.Text.RegularExpressions.Regex.Replace(text, @"\{k:(\d+)\}",
        m => CardDefOverrideRules.KeywordName(int.Parse(m.Groups[1].Value), tag =>
        {
            try { return GameStrings.GetKeywordName((GAME_TAG)tag); } catch (Exception) { return null; }
        }) ?? "");

    // ---- Waiting for the cards: they drop in with the client's intro; the screen is laid out where they come to rest.

    internal static IEnumerator Settled(AdventureDungeonCrawlDisplay display, Action<ScreenBox> then)
    {
        ScreenBox last = default;
        int still = 0;
        float since = Time.realtimeSinceStartup;
        while (Time.realtimeSinceStartup - since < 3f)
        {
            yield return new WaitForSeconds(0.1f);
            ScreenBox now = Cards(display);
            if (!now.Empty && Math.Abs(now.X - last.X) < 1 && Math.Abs(now.Y - last.Y) < 1 && Math.Abs(now.W - last.W) < 1) still++;
            else still = 0;
            last = now;
            if (still >= 3) break;
        }
        then(last);
    }

    // ---- The log: one layout line per distinct layout, then one warning per problem.

    internal static void Report(string tag, ref string last, List<string> parts, List<string> warnings)
    {
        string line = string.Join(" | ", parts);
        if (line != last) { Log?.LogInfo(tag + " layout " + line); last = line; }
        foreach (string warning in warnings) Log?.LogWarning(tag + " " + warning);
    }
}
