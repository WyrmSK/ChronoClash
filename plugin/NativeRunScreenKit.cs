using System;
using BepInEx.Logging;
using UnityEngine;
using ScreenBox = RunVisitLayout.Box;

// remix UI: measuring what the client drew, for the run's visit screens (NativeRunVisitKit, NativeRunVisitSlots): screen
// pixels, y up. remix UI v2 kept only this of the 8.12 kit; its buttons, plates and lines are NativeRunVisitKit's now.
internal static class NativeRunScreenKit
{
    internal static ManualLogSource Log;

    internal static ScreenBox Of(Rect r) => new ScreenBox(r.x, r.y, r.width, r.height);

    internal static Camera CameraOf(Component part) => part == null ? null : CameraUtils.FindFirstByLayerMask(1 << part.gameObject.layer);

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

    // An affix keyword token ("{k:685}") as the client names it.
    internal static string Resolve(string text) => text == null ? null : System.Text.RegularExpressions.Regex.Replace(text, @"\{k:(\d+)\}",
        m => CardDefOverrideRules.KeywordName(int.Parse(m.Groups[1].Value), tag =>
        {
            try { return GameStrings.GetKeywordName((GAME_TAG)tag); } catch (Exception) { return null; }
        }) ?? "");
}
