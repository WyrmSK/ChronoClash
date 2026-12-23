using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using BepInEx.Logging;
using HarmonyLib;
using Hearthstone.UI;
using UnityEngine;
using ScreenBox = RunVisitLayout.Box;

// remix UI v2: the run's gold on the client's own counter, the bottom bar's CurrencyFrame (its icon, its plate and its number,
// as in the Collection), never a plate of ours; the dust frame only dresses a black market's price (NativeRunPriceTags). One
// helper for the run's visits (NativeRunVisitKit.Counter) and the run map (NativeRunMapCounters).
//
// Offline the bar only shows in the hub and the Collection (NativeCollectionStatus), and a frame is drawn for a currency only once
// the client binds it (CurrencyFrame.Bind: the frame's widget gets the event GOLD or DUST and shows that currency). So each
// currency's counter is made once from a copy of a bar frame: its CurrencyFrame taken off (it would join the bar's list), the copy
// switched by the client's own widget event (as Bind does), shown (its alpha back to 1, as CurrencyFrame.Show's fade), and once
// the widget has settled, frozen (its widget, data bindings and clicks taken off, so the number stays the run's). The made
// template waits, inactive, for the screens that copy it; Ready tells them it came.
internal static class NativeCurrencyCounter
{
    internal static ManualLogSource Log;
    internal const string Tag = "RUN_COUNTER";
    private static readonly System.Reflection.FieldInfo Frames = AccessTools.Field(typeof(BnetBar), "m_currencyFrames");
    private static readonly System.Reflection.FieldInfo IconField = AccessTools.Field(typeof(CurrencyFrame), "m_currencyIconContainer");

    private sealed class Made
    {
        internal GameObject Template, Icon;
        internal string IconPath;
        internal Quaternion CameraRotation, Rotation, IconRotation;
        internal bool Failed;
    }

    private static readonly Dictionary<CurrencyType, Made> made = new Dictionary<CurrencyType, Made>();
    private static GameObject holder, stage;
    private static Runner runner;
    // The screens that wait for a currency's counter.
    internal static event Action Ready;

    private sealed class Runner : MonoBehaviour { }

    // A counter for gold or dust under `parent`, on `layer`, facing `view` as the bar's frame faces the bar's camera, showing
    // `amount`. Null while its template is being made (Ready fires when it is) or when it cannot be (the log says why).
    internal static GameObject Make(bool dust, Transform parent, int layer, Camera view, string name)
    {
        CurrencyType type = dust ? CurrencyType.DUST : CurrencyType.GOLD;
        Made one = Template(type);
        if (one?.Template == null) return null;
        GameObject copy = UnityEngine.Object.Instantiate(one.Template, holder.transform);
        copy.name = name;
        copy.transform.SetParent(parent, true);
        ProfileFormKit.SetLayer(copy, layer);
        if (view != null) copy.transform.rotation = Facing(dust, view, false);
        copy.SetActive(true);
        return copy;
    }

    // The counter's icon (the coin, the dust), made with the counter: null until then. A copy of it shows on its own.
    internal static GameObject Icon(bool dust)
    {
        Made one = Template(dust ? CurrencyType.DUST : CurrencyType.GOLD);
        return one?.Icon;
    }

    // How the counter (or its icon) turns to face `view` as the bar's frame faces the bar's camera.
    internal static Quaternion Facing(bool dust, Camera view, bool icon)
    {
        if (!made.TryGetValue(dust ? CurrencyType.DUST : CurrencyType.GOLD, out Made one) || view == null) return Quaternion.identity;
        return view.transform.rotation * Quaternion.Inverse(one.CameraRotation) * (icon ? one.IconRotation : one.Rotation);
    }

    // remix 8.48: a counter copy's own icon (null when the template has none).
    internal static GameObject IconIn(GameObject counter)
    {
        if (counter == null) return null;
        foreach (Made one in made.Values)
            if (one.IconPath != null && counter.transform.Find(one.IconPath) is Transform found) return found.gameObject;
        return null;
    }

    internal static bool Failed(bool dust) => made.TryGetValue(dust ? CurrencyType.DUST : CurrencyType.GOLD, out Made one) && one.Failed;

    // The counter's number: the run's amount in each of the frame's number texts.
    internal static void SetAmount(GameObject counter, int amount) => SetLabel(counter, RunVisitTexts.Count(amount));

    // The counter's number texts (those empty or with a digit) say `want` (remix 8.19: a price tag's «+5»).
    internal static void SetLabel(GameObject counter, string want, bool force = false)
    {
        foreach (Component text in Numbers(counter))
        {
            string had = ProfileFormKit.TextOf(text) ?? "";
            if (had == want && !force) continue;
            // remix 8.47: forced, the same words are built again (a text set while not drawn kept no mesh).
            if (had == want) ProfileFormKit.SetText(text, "");
            ProfileFormKit.SetText(text, want);
            ProfileFormKit.UpdateNow(text);
        }
    }

    // The counter's number texts: empty, or holding a digit (its other texts are left alone).
    internal static List<Component> Numbers(GameObject counter)
    {
        var found = new List<Component>();
        if (counter == null || ProfileFormKit.TextType == null) return found;
        foreach (Component text in counter.GetComponentsInChildren(ProfileFormKit.TextType, true))
        {
            string had = ProfileFormKit.TextOf(text) ?? "";
            if (had.Length == 0 || had.Any(char.IsDigit)) found.Add(text);
        }
        return found;
    }

    // A counter fitted inside a screen box (its height or its width, whichever is tighter), at depth `z` (0: where it is). The
    // same every time (8.16: the map's counters swapped between two sizes): from its natural scale, at its depth first.
    internal static ScreenBox Fit(GameObject piece, Camera view, ScreenBox want, float z)
    {
        if (piece == null || view == null || want.Empty) return default;
        if (naturals.TryGetValue(piece.GetInstanceID(), out Vector3 natural)) piece.transform.localScale = natural;
        else naturals[piece.GetInstanceID()] = piece.transform.localScale;
        Vector3 was = view.WorldToScreenPoint(piece.transform.position);
        piece.transform.position = view.ScreenToWorldPoint(new Vector3(want.CenterX, want.CenterY, z > 0 ? z : was.z));
        ScreenBox got = NativeRunScreenKit.Of(NativeRunScreenKit.Drawn(view, piece));
        if (got.Empty || RunVisitLayout.Absurd(got, Screen.width, Screen.height)) return default;
        float k = RunVisitLayout.FitScale(got, want, "inside");
        if (k > 0 && !float.IsInfinity(k) && Math.Abs(k - 1f) > 0.001f)
        {
            piece.transform.localScale *= k;
            got = NativeRunScreenKit.Of(NativeRunScreenKit.Drawn(view, piece));
        }
        Vector3 at = view.WorldToScreenPoint(piece.transform.position);
        piece.transform.position = view.ScreenToWorldPoint(new Vector3(at.x + want.CenterX - got.CenterX, at.y + want.CenterY - got.CenterY, at.z));
        return NativeRunScreenKit.Of(NativeRunScreenKit.Drawn(view, piece));
    }

    private static readonly Dictionary<int, Vector3> naturals = new Dictionary<int, Vector3>();

    // ---- remix 8.54: a counter's coin and number on its bar, above everything.

    private static readonly Dictionary<int, KeyValuePair<Vector3, Vector3>> homes = new Dictionary<int, KeyValuePair<Vector3, Vector3>>();
    private static readonly HashSet<int> dressed = new HashSet<int>();
    private static readonly System.Reflection.FieldInfo TextQueue = ProfileFormKit.TextType == null ? null : AccessTools.Field(ProfileFormKit.TextType, "m_RenderQueue");
    private static readonly Dictionary<int, int> orders = new Dictionary<int, int>();
    private static bool barLogged;

    // Fit for a counter: its bar on `want`, then its number and its coin centred on the bar (RunVisitLayout.CounterGroup) and nearer
    // to the camera than it. The client's own places put the coin at the bar's end, where it was cut off, and at the bar's depth,
    // where the bar could cover it. The same every time: every piece starts from its own place and size.
    internal static ScreenBox FitCounter(GameObject counter, Camera view, ScreenBox want, float z)
    {
        ScreenBox got = Fit(counter, view, want, z);
        if (got.Empty)
        {
            // remix 8.68 (the user, after buying Lighten: giant coins over the screen): a card that came in almost flat had its coin and
            // number grown to the tag's size, and on the card's own size they were giants, so no later fit could measure the counter.
            // They go back to the client's size first.
            foreach (GameObject part in Numbers(counter).Select(t => t.gameObject).Concat(new[] { IconIn(counter) }))
                if (part != null && homes.ContainsKey(part.GetInstanceID())) Home(part);
            got = Fit(counter, view, want, z);
            if (got.Empty) return got;
            dressed.Remove(counter.GetInstanceID());
        }
        Dress(counter, view);
        // The first fit measured the coin where the client had it, past the bar's end: once it is in, the bar takes the whole box.
        if (!dressed.Add(counter.GetInstanceID())) return got;
        got = Fit(counter, view, want, z);
        Dress(counter, view);
        return got;
    }

    internal static void Dress(GameObject counter, Camera view)
    {
        GameObject icon = IconIn(counter);
        // A text built since Raise keeps the counter's order.
        if (orders.TryGetValue(counter.GetInstanceID(), out int order))
            foreach (Renderer r in counter.GetComponentsInChildren<Renderer>(true)) if (r.sortingOrder != order) r.sortingOrder = order;
        Component number = Numbers(counter).FirstOrDefault(t => t.gameObject.activeInHierarchy && !NativeRunScreenKit.Of(NativeRunScreenKit.Drawn(view, t.gameObject)).Empty);
        if (icon != null) Home(icon);
        if (number != null) Home(number.gameObject);
        ScreenBox bar = Bar(counter, icon, view);
        if (bar.Empty) return;
        ScreenBox said = number == null ? default : NativeRunScreenKit.Of(NativeRunScreenKit.Drawn(view, number.gameObject));
        ScreenBox[] group = RunVisitLayout.CounterGroup(bar, said.W, said.H);
        float z = view.WorldToScreenPoint(counter.transform.position).z;
        if (number != null) PutPart(number.gameObject, view, group[0], z * 0.985f);
        if (icon != null) PutPart(icon, view, group[1], z * 0.98f);
    }

    // The counter's own art without its coin and its texts.
    private static ScreenBox Bar(GameObject counter, GameObject icon, Camera view)
    {
        ScreenBox bar = default;
        var names = new List<string>();
        foreach (Renderer r in counter.GetComponentsInChildren<Renderer>(false))
        {
            if (!r.enabled || icon != null && r.transform.IsChildOf(icon.transform) || ProfileFormKit.InText(r.transform)) continue;
            ScreenBox box = NativeRunVisitKit.RendererBox(view, r);
            if (box.Empty) continue;
            names.Add(r.name + " " + box);
            bar = bar.Empty ? box : new ScreenBox(Math.Min(bar.Left, box.Left), Math.Min(bar.Bottom, box.Bottom),
                Math.Max(bar.Right, box.Right) - Math.Min(bar.Left, box.Left), Math.Max(bar.Top, box.Top) - Math.Min(bar.Bottom, box.Bottom));
        }
        if (!barLogged && names.Count > 0) { barLogged = true; Log?.LogInfo(Tag + " a counter's bar " + bar + " is " + string.Join(", ", names)); }
        return bar;
    }

    private static void Home(GameObject part)
    {
        if (homes.TryGetValue(part.GetInstanceID(), out var home)) { part.transform.localPosition = home.Key; part.transform.localScale = home.Value; }
        else homes[part.GetInstanceID()] = new KeyValuePair<Vector3, Vector3>(part.transform.localPosition, part.transform.localScale);
    }

    // A part's drawn box on `want` (as tall or as wide, whichever is tighter), at depth z.
    private static void PutPart(GameObject part, Camera view, ScreenBox want, float z)
    {
        if (want.Empty) return;
        Vector3 at = view.WorldToScreenPoint(part.transform.position);
        part.transform.position = view.ScreenToWorldPoint(new Vector3(at.x, at.y, z));
        ScreenBox got = NativeRunScreenKit.Of(NativeRunScreenKit.Drawn(view, part));
        if (got.Empty) return;
        part.transform.localScale *= RunVisitLayout.FitScale(got, want, "inside");
        got = NativeRunScreenKit.Of(NativeRunScreenKit.Drawn(view, part));
        at = view.WorldToScreenPoint(part.transform.position);
        part.transform.position = view.ScreenToWorldPoint(new Vector3(at.x + want.CenterX - got.CenterX, at.y + want.CenterY - got.CenterY, at.z));
    }

    // Draws a counter after everything under `over` (the card it is on, whatever its type): its bar, then the coin, then the number, in
    // that order. Transparent draws of one queue have no fixed order (NativeShopTilePrices), so a tall minion's frame could be
    // drawn over its own price. Set the label after it: the number takes its queue when its text is built.
    internal static void Raise(GameObject counter, GameObject over)
    {
        if (counter == null) return;
        try
        {
            GameObject icon = IconIn(counter);
            int top = 3000, order = 0;
            if (over != null)
                foreach (Renderer r in over.GetComponentsInChildren<Renderer>(true))
                {
                    if (r.transform.IsChildOf(counter.transform)) continue;
                    order = Math.Max(order, r.sortingOrder);
                    foreach (Material m in r.sharedMaterials) if (m != null) top = Math.Max(top, m.renderQueue);
                }
            top = Math.Min(top, 4900);
            var own = counter.GetComponentsInChildren<Renderer>(true).Where(r => r.sharedMaterial != null && !ProfileFormKit.InText(r.transform))
                .Select(r => new { Renderer = r, Coin = icon != null && r.transform.IsChildOf(icon.transform) ? 1 : 0, Queue = r.sharedMaterial.renderQueue }).ToList();
            var ranks = own.Select(o => new KeyValuePair<int, int>(o.Coin, o.Queue)).Distinct().OrderBy(k => k.Key).ThenBy(k => k.Value).ToList();
            foreach (var one in own)
            {
                int queue = top + 1 + ranks.IndexOf(new KeyValuePair<int, int>(one.Coin, one.Queue));
                foreach (Material m in one.Renderer.materials) if (m != null && m.renderQueue != queue) m.renderQueue = queue;
            }
            orders[counter.GetInstanceID()] = order;
            foreach (Renderer r in counter.GetComponentsInChildren<Renderer>(true)) r.sortingOrder = order;
            foreach (Component text in Numbers(counter)) TextQueue?.SetValue(text, top + 1 + ranks.Count - 3000);
        }
        catch (Exception error) { Log?.LogWarning(Tag + " counter not raised: " + error.Message); }
    }

    private static readonly Dictionary<string, string> reported = new Dictionary<string, string>(StringComparer.Ordinal);

    // Where a counter landed on screen, logged when it changes; a warning when it leaves the screen.
    internal static ScreenBox Report(string what, GameObject counter, Camera camera = null)
    {
        Camera view = camera != null ? camera : counter == null ? null : NativeRunScreenKit.CameraOf(counter.transform);
        ScreenBox landed = view == null ? default : NativeRunScreenKit.Of(NativeRunScreenKit.Drawn(view, counter));
        ScreenBox screen = new ScreenBox(0, 0, Screen.width, Screen.height);
        string line = landed.Empty ? "draws nothing" : !landed.Inside(screen, 2f) ? landed + " leaves the screen " + screen : landed.ToString();
        if (reported.TryGetValue(what, out string had) && had == line) return landed;
        reported[what] = line;
        if (landed.Empty || !landed.Inside(screen, 2f)) Log?.LogWarning(Tag + " " + what + " " + line);
        else Log?.LogInfo(Tag + " " + what + " " + line);
        return landed;
    }

    // What draws over a box's middle, nearest first: on `view`, what is nearer than `mine`; on a camera drawn after it, all
    // that covers the point. Renderers of `mine` are left out. For the log (remix 8.19: the map's counters were not seen).
    internal static string Over(Camera view, ScreenBox box, GameObject mine)
    {
        if (view == null || box.Empty) return "nothing to check";
        try
        {
            float x = box.CenterX, y = box.CenterY, z = mine == null ? float.MaxValue : view.WorldToScreenPoint(mine.transform.position).z;
            var over = new List<KeyValuePair<float, string>>();
            foreach (Renderer r in UnityEngine.Object.FindObjectsOfType<Renderer>())
            {
                if (r == null || !r.enabled || !r.gameObject.activeInHierarchy || mine != null && r.transform.IsChildOf(mine.transform)) continue;
                foreach (Camera camera in Camera.allCameras)
                {
                    if (camera == null || (camera.cullingMask & (1 << r.gameObject.layer)) == 0 || camera.depth < view.depth) continue;
                    ScreenBox b = NativeRunVisitKit.RendererBox(camera, r);
                    if (b.Empty || x < b.Left || x > b.Right || y < b.Bottom || y > b.Top) continue;
                    float depth = camera.WorldToScreenPoint(r.bounds.center).z;
                    if (camera == view && depth >= z) continue;
                    over.Add(new KeyValuePair<float, string>(camera == view ? depth : -1000f - camera.depth, r.name + " (" + camera.name
                        + (camera == view ? " z=" + depth.ToString("0.0", System.Globalization.CultureInfo.InvariantCulture) : ", drawn after") + ")"));
                    break;
                }
            }
            return over.Count == 0 ? "nothing" : string.Join(" | ", over.OrderBy(p => p.Key).Take(6).Select(p => p.Value));
        }
        catch (Exception error) { return "not checked: " + error.Message; }
    }

    // ---- The templates.

    private static Made Template(CurrencyType type)
    {
        if (made.TryGetValue(type, out Made one)) return one.Template != null || one.Failed ? one : null;
        one = new Made();
        made[type] = one;
        try
        {
            if (holder == null)
            {
                holder = new GameObject("SoloStoneCounterHolder");
                holder.SetActive(false);
                UnityEngine.Object.DontDestroyOnLoad(holder);
                stage = new GameObject("SoloStoneCounterStage");
                UnityEngine.Object.DontDestroyOnLoad(stage);
                stage.transform.position = new Vector3(0f, -20000f, 0f);
                runner = stage.AddComponent<Runner>();
            }
            BnetBar bar = BnetBar.Get();
            var frames = (Frames?.GetValue(bar) as System.Collections.IEnumerable)?.OfType<CurrencyFrame>().Where(f => f != null).ToList();
            if (frames == null || frames.Count == 0) throw new InvalidOperationException("the bar has no currency frame yet");
            CurrencyFrame source = frames.FirstOrDefault(f => f.CurrentCurrencyType == type) ?? frames[0];
            Camera barCamera = BarCamera(source.gameObject.layer);
            one.CameraRotation = barCamera != null ? barCamera.transform.rotation : Quaternion.identity;
            one.Rotation = source.transform.rotation;
            GameObject icon = IconField?.GetValue(source) as GameObject;
            if (icon != null) { one.IconPath = PathFrom(source.transform, icon.transform); one.IconRotation = icon.transform.rotation; }
            GameObject copy = UnityEngine.Object.Instantiate(source.gameObject, holder.transform);
            copy.name = "SoloStoneCounter" + type;
            // Not one of the bar's frames: no CurrencyFrame (its Start joins the bar's list), no clicks.
            foreach (var frame in copy.GetComponentsInChildren<CurrencyFrame>(true)) UnityEngine.Object.DestroyImmediate(frame);
            foreach (var collider in copy.GetComponentsInChildren<Collider>(true)) UnityEngine.Object.DestroyImmediate(collider);
            copy.transform.SetParent(stage.transform, false);
            copy.SetActive(true);
            runner.StartCoroutine(Settle(type, one, copy, source.CurrentCurrencyType == type, source.CurrentCurrencyType + (barCamera == null ? ", no bar camera" : "")));
            return null;
        }
        catch (Exception error)
        {
            one.Failed = true;
            Log?.LogWarning(Tag + " " + type + " counter not made: " + error.Message);
            return one;
        }
    }

    // The copy switched to its currency by the client's widget (Bind's event), then frozen once the widget has settled.
    private static IEnumerator Settle(CurrencyType type, Made one, GameObject copy, bool bound, string from)
    {
        Widget widget = copy.GetComponent<Widget>();
        float until = Time.realtimeSinceStartup + 4f;
        bool sent = bound;
        int quiet = 0;
        while (Time.realtimeSinceStartup < until && copy != null)
        {
            if (widget == null) break;
            if (!sent && widget.IsReady)
            {
                sent = widget.TriggerEvent(type.ToString(), new TriggerEventParameters(null, null, true, false));
                if (!sent) Log?.LogInfo(Tag + " " + type + ": the frame's widget refused the event, trying again");
            }
            quiet = sent && widget.IsReady && !widget.IsChangingStates ? quiet + 1 : 0;
            if (quiet >= 5) break;
            yield return null;
        }
        if (copy == null) { one.Failed = true; yield break; }
        if (widget != null && !sent) Log?.LogWarning(Tag + " " + type + ": the frame's widget never took the event; the copy shows as the bar left it");
        try
        {
            Freeze(copy);
            copy.SetActive(false);
            copy.transform.SetParent(holder.transform, false);
            one.Template = copy;
            if (one.IconPath != null) one.Icon = copy.transform.Find(one.IconPath)?.gameObject;
            if (one.Icon == null) Log?.LogInfo(Tag + " " + type + ": the frame's icon not found (" + (one.IconPath ?? "no icon field") + "): no coins");
            else
            {
                // remix 8.43 (the user: the prices and the map's gold show no coin): the icon on, and what it draws in the log, for a
                // live check (a frame copied from a bar that bound no currency may carry an empty icon).
                one.Icon.SetActive(true);
                // remix 8.48: it did carry every currency's art turned off (the 8.43 log: "GoldCoinFlat off GoldCoin (Instance),
                // DustJar off ..."): the frame came from the bar's NONE frame, and the widget's GOLD event never turned the coin on.
                // Its own currency's parts on (RunAlignment.IsCurrencyPart: the coin; the jar for dust), every other part off.
                var shown = ShowCurrency(one.Icon, type == CurrencyType.DUST);
                var drawn = one.Icon.GetComponentsInChildren<Renderer>(true);
                string all = string.Join(", ", drawn.Select(r => r.name + (r.enabled && r.gameObject.activeInHierarchy ? " on" : " off")
                    + (r.sharedMaterial == null ? " no material" : " " + r.sharedMaterial.name + (r.sharedMaterial.mainTexture == null ? " no texture" : ""))));
                if (shown.Count == 0) Log?.LogWarning(Tag + " " + type + " icon '" + one.IconPath + "': no part draws " + type + ", the icon stays as copied: " + all);
                else Log?.LogInfo(Tag + " " + type + " icon '" + one.IconPath + "': " + type + " shown on " + string.Join(", ", shown) + "; " + drawn.Length + " renderers (" + all + ")");
            }
            Log?.LogInfo(Tag + " " + type + " counter made from the bar's " + from + " frame");
        }
        catch (Exception error)
        {
            one.Failed = true;
            Log?.LogWarning(Tag + " " + type + " counter not frozen: " + error.Message);
            yield break;
        }
        try { Ready?.Invoke(); } catch (Exception error) { Log?.LogWarning(Tag + " a screen waiting for the counter failed: " + error.Message); }
    }

    // remix 8.48: the icon's parts that draw `dust`'s currency (or gold's) on, with their parents up to the icon; the other
    // currencies' parts off. Returns the names turned on (none: nothing changed).
    private static List<string> ShowCurrency(GameObject icon, bool dust)
    {
        var mine = new List<Renderer>();
        var others = new List<Renderer>();
        foreach (Renderer r in icon.GetComponentsInChildren<Renderer>(true))
            (RunAlignment.IsCurrencyPart(r.name, r.sharedMaterial == null ? null : r.sharedMaterial.name, dust) ? mine : others).Add(r);
        if (mine.Count == 0) return new List<string>();
        foreach (Renderer r in others) r.enabled = false;
        foreach (Renderer r in mine)
        {
            r.enabled = true;
            for (Transform t = r.transform; t != null && t != icon.transform.parent; t = t.parent) if (!t.gameObject.activeSelf) t.gameObject.SetActive(true);
        }
        return mine.Select(r => r.name).ToList();
    }

    // Only shows: the widget, its data bindings and its clicks off (the number stays the run's); shown as CurrencyFrame.Show
    // leaves it (alpha 1).
    private static void Freeze(GameObject copy)
    {
        foreach (var part in copy.GetComponentsInChildren<MonoBehaviour>(true))
        {
            if (part == null || ProfileFormKit.TextType.IsInstanceOfType(part)) continue;
            string type = part.GetType().Name;
            if (part is PegUIElement || part is Widget || type == "WidgetTemplate" || type == "WidgetInstance" || type == "Clickable" || type == "VisualController"
                || type.EndsWith("DataModel", StringComparison.Ordinal) || type.Contains("Binding") || type == "PlayMakerFSM")
                UnityEngine.Object.DestroyImmediate(part);
        }
        foreach (Renderer renderer in copy.GetComponentsInChildren<Renderer>(true))
        {
            if (renderer == null || ProfileFormKit.InText(renderer.transform)) continue;
            foreach (Material material in renderer.materials)
            {
                if (material == null) continue;
                foreach (string colour in new[] { "_Color", "_TintColor" })
                    if (material.HasProperty(colour)) { Color c = material.GetColor(colour); if (c.a < 0.99f) { c.a = 1f; material.SetColor(colour, c); } }
            }
        }
    }

    private static string PathFrom(Transform root, Transform node)
    {
        var names = new List<string>();
        for (Transform t = node; t != null && t != root; t = t.parent) names.Insert(0, t.name);
        return string.Join("/", names);
    }

    // The camera that draws the bar (even while the bar is off offline).
    private static Camera BarCamera(int layer) =>
        CameraUtils.FindFirstByLayerMask(1 << layer)
        ?? Resources.FindObjectsOfTypeAll<Camera>().FirstOrDefault(c => c != null && (c.cullingMask & (1 << layer)) != 0 && c.gameObject.scene.IsValid());
}

// remix UI v2: the run map (LETTUCE_MAP, NativeRunMapProbe's run mode) shows the run's gold in its bottom-left corner (its one
// currency since 12/12: the dust counter beside it is gone),
// on the client's own counter (NativeCurrencyCounter). Placed by the map's Play button's camera and depth; checked twice a
// second (the map's intro, a resize).
// remix 8.43: the map's VIEW PARTY button (the client's team preview, LettuceMapDisplay.m_teamPreviewVisualController, its own
// widget beside Play and Back) is put away, nothing clickable left in its place, and the gold counter stands there instead
// (RunVisitLayout.MapGoldOnParty).
internal static class NativeRunMapCounters
{
    private static readonly System.Reflection.FieldInfo PlayField = AccessTools.Field(typeof(LettuceMapDisplay), "m_playButton");
    private static ScreenBox partyBox;
    // Two opposite corners of VIEW PARTY's box, on the button itself: the map may still be sliding in when it is first seen.
    private static Vector3 partyLow, partyHigh;
    private static bool partyMeasured;
    private static GameObject partyButton;
    private static Transform partyParent;
    private static bool partyMissLogged;
    private static float nextPartyFindAt, mapSince = -1f;
    private static LettuceMapDisplay display;
    private static GameObject gold;
    private static float nextAt, nextFindAt;
    // What is seen of the map, as last measured (empty off the map).
    private static ScreenBox seen;
    internal static ScreenBox SeenMap => seen;
    // The map's camera, its Play button's layer and how near the counter stands, for what else is shown over the map (NativeRunMapPower).
    internal static Camera View { get; private set; }
    internal static int Layer { get; private set; }
    internal static float Near { get; private set; }

    // Every frame while the run's map is up (NativeRunMapProbe.Tick).
    internal static void Tick()
    {
        if (Time.realtimeSinceStartup < nextAt) return;
        nextAt = Time.realtimeSinceStartup + 0.5f;
        try
        {
            SceneMgr scenes = SceneMgr.Get();
            if (scenes == null || scenes.GetMode() != SceneMgr.Mode.LETTUCE_MAP || scenes.IsTransitioning()) { Forget(); return; }
            if (display == null)
            {
                if (Time.realtimeSinceStartup < nextFindAt) return;
                nextFindAt = Time.realtimeSinceStartup + 2f;
                display = UnityEngine.Object.FindObjectOfType<LettuceMapDisplay>();
                if (display == null) return;
                mapSince = Time.realtimeSinceStartup;
            }
            Component play = PlayField?.GetValue(display) as Component;
            if (play == null || !play.gameObject.activeInHierarchy) return;
            Camera view = ViewOf(play, out string cameras);
            if (view == null) return;
            RunDefinition definition = NativeRunModes.Current;
            RunState run = definition == null ? null : LocalLadder.Profile?.RunOf(definition);
            RunEngine engine = definition == null ? null : NativeRunModes.RunEngineOf(definition);
            if (run == null || engine == null) return;
            float z = view.WorldToScreenPoint(play.transform.position).z;
            // remix 8.19: bottom-left of what is seen of the map: the Play button camera's own rect, inside the box's frame
            // panels when they stand in front (8.18 at 3440x1440: placed at x=69 by the screen's edge, they were not seen).
            ScreenBox visible = Visible(view, out string from);
            seen = visible;
            View = view;
            Layer = play.gameObject.layer;
            // Nearer than the Play button (half its distance, never nearer than twice the near plane): in front of the map.
            Near = Math.Max(view.nearClipPlane * 2f, z * 0.5f);
            from += "; cameras of its layer: " + cameras;
            ScreenBox[] boxes = RunVisitLayout.MapCounters(visible, Screen.height);
            if (boxes.Length < 1) return;
            // remix 8.43: where VIEW PARTY was, once it is put away; bottom-left until then (or when it cannot be measured).
            ScreenBox party = PutAwayParty(view, play);
            ScreenBox want = party.Empty ? boxes[0] : RunVisitLayout.MapGoldOnParty(party);
            if (!party.Empty) from += "; in VIEW PARTY's place " + party;
            float near = Near;
            Show(ref gold, engine.Balance(run), play, view, want, near, visible, from, party);
        }
        catch (Exception error) { NativeCurrencyCounter.Log?.LogWarning(NativeCurrencyCounter.Tag + " map counters: " + error.Message); nextAt = Time.realtimeSinceStartup + 5f; }
    }

    private static readonly Dictionary<string, string> checkedAt = new Dictionary<string, string>(StringComparer.Ordinal);

    // VIEW PARTY off the map (again, if the client shows it again): its box measured the first time it is seen, then the
    // button put away. Returns where that box is now (empty while it has not been seen): the button put away still moves with
    // its bar, and a box kept from the middle of the map's slide left the gold over the first boss (the user, 23/12).
    // remix 8.48: 8.43 put away LettuceMapDisplay.m_teamPreviewVisualController ('MercenaryTeam'), which is the party panel
    // the button opens (it drew nothing: "box not usable none"), not the button; the button stayed and the gold stayed
    // bottom-left. The button has no field of its own: it is the clickable part around the label that reads the client's
    // GLUE_VIEW_TEAM ("View Party"; the UberText may hold the key itself), found once the map's widgets have loaded.
    private static ScreenBox PutAwayParty(Camera view, Component play)
    {
        try
        {
            if (partyButton == null)
            {
                if (Time.realtimeSinceStartup < nextPartyFindAt) return partyBox;
                nextPartyFindAt = Time.realtimeSinceStartup + 1f;
                partyButton = FindPartyButton(play, out string how);
                if (partyButton == null)
                {
                    if (!partyMissLogged && Time.realtimeSinceStartup - mapSince > 6f)
                    {
                        partyMissLogged = true;
                        NativeCurrencyCounter.Log?.LogWarning(NativeCurrencyCounter.Tag + " map: VIEW PARTY not found (" + how + "): the gold stays bottom-left");
                    }
                    return partyBox;
                }
                partyParent = partyButton.transform.parent;
                Camera own = NativeRunScreenKit.CameraOf(partyButton.transform) ?? view;
                Rect hit = NativeRematchUI.ScreenRect(own, partyButton);
                ScreenBox box = NativeRunScreenKit.Of(hit.width > 0 ? hit : NativeRunScreenKit.Drawn(own, partyButton));
                bool sane = SaneParty(box);
                if (sane) partyBox = box;
                if (!box.Empty)
                {
                    Transform button = partyButton.transform;
                    float depth = own.WorldToScreenPoint(button.position).z;
                    partyLow = button.InverseTransformPoint(own.ScreenToWorldPoint(new Vector3(box.X, box.Y, depth)));
                    partyHigh = button.InverseTransformPoint(own.ScreenToWorldPoint(new Vector3(box.X + box.W, box.Y + box.H, depth)));
                    partyMeasured = true;
                }
                ScreenBox parentBox = partyParent == null ? default : NativeRunScreenKit.Of(NativeRunScreenKit.Drawn(own, partyParent.gameObject));
                NativeCurrencyCounter.Log?.LogInfo(NativeCurrencyCounter.Tag + " map: VIEW PARTY found: '" + Path(partyButton.transform) + "' (" + how + "), "
                    + (sane ? "box " + box : "box not usable " + box) + ", its parent '" + (partyParent == null ? "none" : partyParent.name) + "' " + parentBox);
            }
            if (partyButton.activeSelf)
            {
                partyButton.SetActive(false);
                NativeCurrencyCounter.Log?.LogInfo(NativeCurrencyCounter.Tag + " map: VIEW PARTY put away ('" + partyButton.name + "', box " + partyBox + ")");
            }
        }
        catch (Exception error) { NativeCurrencyCounter.Log?.LogWarning(NativeCurrencyCounter.Tag + " map: VIEW PARTY not put away: " + error.Message); }
        if (partyMeasured && partyButton != null)
        {
            Camera own = NativeRunScreenKit.CameraOf(partyButton.transform) ?? view;
            Vector3 low = own.WorldToScreenPoint(partyButton.transform.TransformPoint(partyLow)), high = own.WorldToScreenPoint(partyButton.transform.TransformPoint(partyHigh));
            var now = new ScreenBox(Math.Min(low.x, high.x), Math.Min(low.y, high.y), Math.Abs(high.x - low.x), Math.Abs(high.y - low.y));
            if (SaneParty(now)) partyBox = now;
        }
        return partyBox;
    }

    private static bool SaneParty(ScreenBox box) => !box.Empty && !RunVisitLayout.Absurd(box, Screen.width, Screen.height)
        && box.W < Screen.width * 0.4f && box.H < Screen.height * 0.25f;

    // The label that reads VIEW PARTY under the map display (else anywhere loaded), and its button: the nearest parent with a
    // click (a PegUIElement, the widgets' Clickable, or a collider), never one that holds Play or the map display.
    private static GameObject FindPartyButton(Component play, out string how)
    {
        how = "no text type";
        if (ProfileFormKit.TextType == null) return null;
        string localized = null;
        try { localized = GameStrings.Get(RunAlignment.ViewPartyKey); } catch (Exception) { }
        var texts = display.GetComponentsInChildren(ProfileFormKit.TextType, true).ToList();
        Component label = texts.FirstOrDefault(t => t != null && RunAlignment.IsViewParty(ProfileFormKit.TextOf(t), localized));
        if (label == null)
        {
            label = UnityEngine.Object.FindObjectsOfType(ProfileFormKit.TextType).OfType<Component>()
                .FirstOrDefault(t => t != null && t.gameObject.scene.IsValid() && RunAlignment.IsViewParty(ProfileFormKit.TextOf(t), localized));
            if (label == null)
            {
                how = "no label reads '" + (localized ?? RunAlignment.ViewPartyKey) + "' among " + texts.Count + " texts of the map: "
                    + string.Join(", ", texts.Where(t => t != null).Take(24).Select(t => t.name + "='" + ProfileFormKit.TextOf(t) + "'"));
                return null;
            }
        }
        // Never a part that holds other words too (a bar with Retire or Play on it): only the button goes.
        bool Foreign(Transform t) => t.GetComponentsInChildren(ProfileFormKit.TextType, true)
            .Any(x => x != null && !string.IsNullOrWhiteSpace(ProfileFormKit.TextOf(x)) && !RunAlignment.IsViewParty(ProfileFormKit.TextOf(x), localized));
        for (Transform t = label.transform; t != null && t != display.transform; t = t.parent)
        {
            if (play.transform.IsChildOf(t) || display.transform.IsChildOf(t)) break;
            if (Foreign(t))
            {
                how = "label '" + label.name + "' reads '" + ProfileFormKit.TextOf(label) + "'; '" + t.name + "' holds other words before any click: left as it is";
                return null;
            }
            bool clicks = t.GetComponent<PegUIElement>() != null || t.GetComponent<Collider>() != null
                || t.GetComponents<MonoBehaviour>().Any(m => m != null && m.GetType().Name == "Clickable");
            if (clicks)
            {
                how = "label '" + label.name + "' reads '" + ProfileFormKit.TextOf(label) + "', click on '" + t.name + "'";
                return t.gameObject;
            }
        }
        how = "label '" + label.name + "' reads '" + ProfileFormKit.TextOf(label) + "' but no part around it takes a click: its parent goes";
        Transform up = label.transform.parent;
        return up == null || play.transform.IsChildOf(up) || display.transform.IsChildOf(up) || Foreign(up) ? null : up.gameObject;
    }

    private static string Path(Transform t)
    {
        var names = new List<string>();
        for (int i = 0; t != null && i < 6; t = t.parent, i++) names.Insert(0, t.name);
        return string.Join("/", names);
    }

    private static void Show(ref GameObject counter, int amount, Component play, Camera view, ScreenBox want, float z, ScreenBox visible, string from, ScreenBox party)
    {
        const string what = "map gold";
        if (counter == null)
        {
            counter = NativeCurrencyCounter.Make(false, display.transform, play.gameObject.layer, view, "SoloStoneMapCounter gold");
            if (counter == null) return;
        }
        // remix 8.48: in VIEW PARTY's place, under its parent (it moves with the bar the button was on).
        if (partyParent != null && !party.Empty && counter.transform.parent != partyParent && partyParent.gameObject.layer == play.gameObject.layer)
            counter.transform.SetParent(partyParent, true);
        NativeCurrencyCounter.SetAmount(counter, amount);
        NativeCurrencyCounter.Fit(counter, view, want, z);
        ScreenBox landed = NativeCurrencyCounter.Report(what + " " + amount, counter, view);
        // Once per place: where it landed against what is seen of the map, and what draws over its middle.
        string at = landed + " in " + visible;
        if (checkedAt.TryGetValue(what, out string had) && had == at) return;
        checkedAt[what] = at;
        bool inside = !landed.Empty && landed.Inside(visible, 2f);
        string line = NativeCurrencyCounter.Tag + " " + what + " " + landed + (inside ? " inside" : " NOT inside") + " the seen map " + visible + " (" + from
            + "), camera " + view.name + " depth " + view.depth.ToString("0.##", System.Globalization.CultureInfo.InvariantCulture)
            + (view.targetTexture != null ? " into a texture " + view.targetTexture.width + "x" + view.targetTexture.height : "")
            + "; drawn over it: " + NativeCurrencyCounter.Over(view, landed, counter);
        if (inside) NativeCurrencyCounter.Log?.LogInfo(line); else NativeCurrencyCounter.Log?.LogWarning(line);
        // remix 8.48: against VIEW PARTY's box (its parent on the map), with its coin and number.
        var screen = new RunScreenLayout.Box(landed.X, landed.Y, landed.W, landed.H);
        string align = RunAlignment.Line("map", "gold " + amount + (party.Empty ? " (bottom-left, VIEW PARTY not measured)" : " in VIEW PARTY's place"), screen, default,
            party.Empty ? new RunScreenLayout.Box(visible.X, visible.Y, visible.W, visible.H) : new RunScreenLayout.Box(party.X, party.Y, party.W, party.H))
            + NativeRunClassicKit.GoldParts(counter, screen, view)
            + (party.Empty ? "" : " centre off by (" + (int)Math.Round(landed.CenterX - party.CenterX) + "," + (int)Math.Round(landed.CenterY - party.CenterY) + ")");
        if (align.Contains(" ok") && !align.Contains("NOT DRAWN") && !align.Contains("OUTSIDE")) NativeCurrencyCounter.Log?.LogInfo(align);
        else NativeCurrencyCounter.Log?.LogWarning(align);
    }

    // The camera that draws the Play button on the screen: of the enabled cameras that draw its layer into no texture, the
    // last drawn (remix 8.19: the first camera of the layer can be a masking camera of the map's, drawn into a texture).
    private static Camera ViewOf(Component play, out string cameras)
    {
        int bit = 1 << play.gameObject.layer;
        var all = Camera.allCameras.Where(c => c != null && (c.cullingMask & bit) != 0).ToList();
        cameras = all.Count == 0 ? "none" : string.Join(", ", all.Select(c => c.name + " depth " + c.depth.ToString("0.##", System.Globalization.CultureInfo.InvariantCulture)
            + (c.targetTexture != null ? " (into a texture)" : "") + (c.orthographic ? " ortho" : "")));
        return all.Where(c => c.targetTexture == null).OrderByDescending(c => c.depth).FirstOrDefault() ?? NativeRunScreenKit.CameraOf(play.transform);
    }

    // What is seen of the map: the camera's rect on the screen, inside the box's frame panels (NativeRunVisitKit.Interior).
    private static ScreenBox Visible(Camera view, out string from)
    {
        Rect pixels = view.pixelRect;
        ScreenBox screen = new ScreenBox(0, 0, Screen.width, Screen.height);
        ScreenBox seen = RunVisitLayout.Intersect(screen, NativeRunScreenKit.Of(pixels));
        Rect panels = NativeRunVisitKit.Interior(view, out string named);
        ScreenBox inside = RunVisitLayout.Intersect(seen, NativeRunScreenKit.Of(panels));
        from = "camera rect " + NativeRunScreenKit.Of(pixels) + "; " + named;
        return inside.Empty ? seen.Empty ? screen : seen : inside;
    }

    // remix 9.23: a balloon of the overlay, readable and inside what is seen of the map (off it, of the screen), before it is drawn once.
    // It is measured at the size it grows to (`full`: the client's 1 for a big character quote, .163 for the innkeeper's), then it hangs
    // from a holder that carries the size and the place (RunVisitLayout.FitBalloon), so the client's own growing plays as it is. A part on
    // a layer the overlay's camera does not draw goes to the balloon's own. The holder goes with the balloon.
    internal static string Place(Component quote, float full)
    {
        Balloon = default;
        if (quote == null) return "none to place";
        Transform it = quote.transform;
        Vector3 small = it.localScale;
        try
        {
            bool onMap = NativeRunMapProbe.RunMapOpen && SceneMgr.Get()?.GetMode() == SceneMgr.Mode.LETTUCE_MAP;
            ScreenBox room = onMap && !seen.Empty ? seen : new ScreenBox(0, 0, Screen.width, Screen.height);
            Camera view = OverlayUI.Get()?.m_UICamera;
            if (view == null || !view.enabled || view.targetTexture != null) view = DrawingCamera(quote, out _);
            if (view == null) return "left where it is (no camera)";
            int moved = 0;
            if ((view.cullingMask & 1 << quote.gameObject.layer) != 0)
                foreach (Renderer part in quote.GetComponentsInChildren<Renderer>(true))
                    if ((view.cullingMask & 1 << part.gameObject.layer) == 0) { part.gameObject.layer = quote.gameObject.layer; moved++; }
            it.localScale = Vector3.one * full;
            ScreenBox got = NativeRunScreenKit.Of(NativeRunScreenKit.Drawn(view, quote.gameObject));
            Vector3 at = view.WorldToScreenPoint(it.position);
            if (got.Empty) return "left where it is (nothing of it drawn yet)";
            var fit = RunVisitLayout.FitBalloon(got, at.x, at.y, room);
            var holder = new GameObject("SoloStoneBalloon") { layer = quote.gameObject.layer };
            holder.transform.SetParent(it.parent, false);
            holder.transform.position = view.ScreenToWorldPoint(new Vector3(at.x + fit.Dx, at.y + fit.Dy, at.z));
            holder.transform.localScale = Vector3.one * fit.Scale;
            it.SetParent(holder.transform, false);
            it.localPosition = Vector3.zero;
            quote.gameObject.AddComponent<BalloonHolder>().Holder = holder;
            Balloon = NativeRunScreenKit.Of(NativeRunScreenKit.Drawn(view, quote.gameObject));
            return "of " + got + " x" + fit.Scale.ToString("0.##", System.Globalization.CultureInfo.InvariantCulture) + " placed at "
                + Balloon + " in " + (onMap ? "the seen map " : "the screen ") + room + ", " + view.name + ", " + moved + " parts to its layer";
        }
        catch (Exception error) { return "not placed: " + error.Message; }
        finally { if (it != null) it.localScale = small; }
    }

    // Where the last balloon was put, in screen pixels; empty when it could not be measured.
    internal static ScreenBox Balloon { get; private set; }

    private sealed class BalloonHolder : MonoBehaviour
    {
        internal GameObject Holder;
        private void OnDestroy() { if (Holder != null) Destroy(Holder); }
    }

    // remix 9.22 (the user, 9.22: the companion's balloon still does not show on the map). The balloon was measured and moved with
    // the first camera of its root's layer (BnetCamera), which saw it 8x10 pixels at its full scale: another camera draws it, so the
    // move, worked out on the wrong camera, sent it off what is seen. Of the enabled cameras that draw any of its renderers' layers
    // into no texture, the one that sees it largest is the one it is drawn by; every candidate goes to the log.
    internal static Camera DrawingCamera(Component quote, out string cameras)
    {
        int mask = 1 << quote.gameObject.layer;
        foreach (Renderer part in quote.GetComponentsInChildren<Renderer>(false)) mask |= 1 << part.gameObject.layer;
        Camera best = null; float area = -1f; var seenBy = new List<string>();
        foreach (Camera camera in Camera.allCameras)
        {
            if (camera == null || !camera.enabled || camera.targetTexture != null || (camera.cullingMask & mask) == 0) continue;
            Rect box = NativeRunScreenKit.Drawn(camera, quote.gameObject);
            seenBy.Add(camera.name + " depth " + camera.depth.ToString("0.##", System.Globalization.CultureInfo.InvariantCulture)
                + (camera.orthographic ? " ortho" : "") + " " + (int)box.width + "x" + (int)box.height);
            if (box.width * box.height > area) { area = box.width * box.height; best = camera; }
        }
        cameras = (seenBy.Count == 0 ? "none" : string.Join(", ", seenBy)) + "; scale " + quote.transform.lossyScale.x.ToString("0.###", System.Globalization.CultureInfo.InvariantCulture);
        return best ?? NativeRunScreenKit.CameraOf(quote);
    }

    // Where a balloon is drawn and what covers its middle, for the log.
    internal static string Seen(Component quote)
    {
        try
        {
            string cameras = "";
            Camera view = quote == null ? null : DrawingCamera(quote, out cameras);
            if (view == null) return "not drawn (no camera)";
            ScreenBox box = NativeRunScreenKit.Of(NativeRunScreenKit.Drawn(view, quote.gameObject));
            return box + (seen.Empty ? "" : (box.Inside(seen, 2f) ? " inside" : " NOT inside") + " the seen map " + seen)
                + ", camera " + view.name + " depth " + view.depth.ToString("0.##", System.Globalization.CultureInfo.InvariantCulture)
                + "; drawn over it: " + NativeCurrencyCounter.Over(view, box, quote.gameObject) + "; cameras: " + cameras;
        }
        catch (Exception error) { return "not measured: " + error.Message; }
    }

    // The map scene is gone (its objects with it, ours too).
    internal static void Forget()
    {
        display = null; gold = null; View = null;
        partyBox = default; seen = default;
        partyMeasured = false;
        partyButton = null; partyParent = null; partyMissLogged = false; mapSince = -1f;
        checkedAt.Clear();
    }
}
