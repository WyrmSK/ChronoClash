using System;
using System.Collections.Generic;
using System.Linq;
using HarmonyLib;
using UnityEngine;
using ScreenBox = RunScreenLayout.Box;

// remix 8.54: the client's own pieces around an 8.14 visit screen (shop, lab, smithy, camp, places, events):
// - its Retire button (AdventureDungeonCrawlDisplay.m_retireButton), on the line of the visit's own buttons, is put away while
//   a visit is on screen and back as soon as none is (the user: it stays on the run's main screen);
// - its deck list scrolls. The list's UIBScrollable turns its wheel and its thumb on only when the rows are taller than its
//   view, and that view reaches below the track the frame shows, so a list whose last rows were already cut off counted as
//   one that fits. The view now ends where the track does, and the client's own wheel, thumb and track do the rest.
// One log line per state (RUN_VISIT_CLIENT). Not live-tested.
internal static class NativeRunVisitClient
{
    private const string Tag = "RUN_VISIT_CLIENT";
    private static readonly System.Reflection.FieldInfo Retire = AccessTools.Field(typeof(AdventureDungeonCrawlDisplay), "m_retireButton");
    private static GameObject retireAway;
    private static string lastLog;

    // Every time a visit's page is shown, and again once its cards have landed: the client shows Retire at the end of its own
    // setup, after the play mat's state was set.
    internal static void Show(AdventureDungeonCrawlDisplay display)
    {
        if (display == null) return;
        try
        {
            GameObject retire = RetireOf(display);
            if (retire != null && retire.activeSelf)
            {
                retireAway = retire;
                retire.SetActive(false);
                NativeRunClassicKit.Log?.LogInfo(Tag + " Retire put away while the visit is on screen");
            }
        }
        catch (Exception error) { NativeRunClassicKit.Log?.LogWarning(Tag + " Retire not put away: " + error.Message); }
        try { Scrolls(display); }
        catch (Exception error) { NativeRunClassicKit.Log?.LogWarning(Tag + " deck list not set to scroll: " + error.Message); }
    }

    // The visit's pieces are hidden: between two pages of one visit too, when Retire stays away.
    internal static void Hide()
    {
        if (retireAway == null || NativeRunShop.IsOpen) return;
        try { retireAway.SetActive(true); NativeRunClassicKit.Log?.LogInfo(Tag + " Retire back: no visit on screen"); }
        catch (Exception) { }
        retireAway = null;
    }

    private static GameObject RetireOf(AdventureDungeonCrawlDisplay display)
    {
        object value = Retire?.GetValue(display);
        return value as GameObject ?? (value as Component)?.gameObject;
    }

    private static UIBScrollable ScrollOf(AdventureDungeonCrawlDisplay display) =>
        display.m_dungeonCrawlDeckTray == null ? null : display.m_dungeonCrawlDeckTray.m_scrollbar;

    private static void Scrolls(AdventureDungeonCrawlDisplay display)
    {
        UIBScrollable bar = ScrollOf(display);
        if (bar == null || bar.m_ScrollBounds == null) return;
        float cut = EndWithTrack(bar);
        bar.SetHideThumb(false);
        bar.UpdateScroll();
        bar.EnableIfNeeded();
        string line = Describe(display) + (cut > 0 ? " (its view ended " + cut.ToString("0.00", System.Globalization.CultureInfo.InvariantCulture) + " below the track)" : "");
        if (line == lastLog) return;
        lastLog = line;
        NativeRunClassicKit.Log?.LogInfo(Tag + " " + line);
    }

    // The view's lower end up to the track's lower end (the track's box, in the world; the view's own axes may be turned).
    // Returns how much was taken off, 0 when it already ends there. The view's upper end stays.
    private static float EndWithTrack(UIBScrollable bar)
    {
        Collider track = bar.m_ScrollTrack;
        int axis = (int)bar.m_ScrollPlane;
        if (track == null || track.bounds.size[axis] <= 0f) return 0f;
        BoxCollider view = bar.m_ScrollBounds;
        Camera camera = NativeRunClassicKit.CameraOf(view);
        if (camera == null) return 0f;
        Vector3 up = Vector3.zero;
        up[axis] = 1f;
        // Which end of the axis is the lower one on screen.
        float way = camera.WorldToScreenPoint(view.bounds.center + up).y >= camera.WorldToScreenPoint(view.bounds.center).y ? 1f : -1f;
        float viewEnd = way > 0 ? view.bounds.min[axis] : -view.bounds.max[axis], trackEnd = way > 0 ? track.bounds.min[axis] : -track.bounds.max[axis];
        float cut = trackEnd - viewEnd;
        if (cut <= 0.01f || cut >= view.bounds.size[axis] * 0.5f) return 0f;
        int own = 0;
        float most = 0f;
        for (int i = 0; i < 3; i++)
        {
            Vector3 unit = Vector3.zero;
            unit[i] = 1f;
            float along = view.transform.TransformVector(unit)[axis];
            if (Math.Abs(along) > Math.Abs(most)) { most = along; own = i; }
        }
        if (Math.Abs(most) < 1e-5f) return 0f;
        Vector3 size = view.size, center = view.center;
        size[own] -= cut / Math.Abs(most);
        center[own] += cut / 2f * way / most;
        view.size = size;
        view.center = center;
        return cut;
    }

    // Retire and the deck list as they stand, for the layout's log line: the view and the thumb on screen, and the last row.
    internal static string Describe(AdventureDungeonCrawlDisplay display)
    {
        try
        {
            string retire = RetireOf(display) is GameObject button ? button.activeSelf ? "Retire SHOWN" : "Retire away" : "no Retire";
            UIBScrollable bar = ScrollOf(display);
            if (bar == null || bar.m_ScrollBounds == null) return retire + ", no deck scroll";
            Camera camera = NativeRunClassicKit.CameraOf(bar.m_ScrollBounds);
            ScreenBox view = BoxOf(bar.m_ScrollBounds.bounds, camera);
            GameObject thumb = bar.m_ScrollThumb == null ? null : bar.m_ScrollThumb.gameObject;
            var rows = display.m_dungeonCrawlDeckTray.GetComponentsInChildren<DeckTrayDeckTileVisual>(false)
                .Select(r => NativeRunClassicKit.Of(NativeRematchUI.ScreenRect(camera, r.gameObject))).Where(b => !b.Empty).ToList();
            float last = rows.Count == 0 ? 0f : rows.Min(b => b.Bottom);
            bool needed = bar.IsScrollNeeded();
            return retire + ", deck list: " + rows.Count + " rows down to y " + (int)last + ", view " + view + ", scroll " + (needed ? "needed" : "not needed")
                + (bar.IsEnabled() ? " on" : " off") + " at " + bar.GetScroll().ToString("0.00", System.Globalization.CultureInfo.InvariantCulture)
                + ", thumb " + (thumb == null ? "none" : thumb.activeInHierarchy ? NativeRunClassicKit.Of(NativeRunClassicKit.Drawn(camera, thumb)).ToString() : "hidden")
                + (!needed && rows.Count > 0 && last < view.Bottom - 4f ? " ROWS CUT OFF" : "");
        }
        catch (Exception error) { return "client pieces not read: " + error.Message; }
    }

    private static ScreenBox BoxOf(Bounds bounds, Camera camera) =>
        camera != null && ProfileFormKit.ScreenRect(bounds, camera) is Rect r ? NativeRunClassicKit.Of(r) : default;
}
