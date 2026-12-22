using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using BepInEx.Logging;
using HarmonyLib;
using UnityEngine;
using Mock = RunVisitLayout.Box;
using ScreenBox = RunVisitLayout.Box;

// remix UI v2: the kit the run's visit screens share (shop, lab, events), made once, every piece the client's own and made
// at run time (remix-ui-design.md, "Kit común"; nothing drawn or shipped by us):
//   - the stage: the mock-up's 1280 x 720 grid (RunVisitLayout) fitted to the screen, on the camera of the screen's Back;
//     every piece is put on its grid box by measuring what it draws (scaled to the box, then centred on it);
//   - the background: the play mat as the client draws it (8.15: never tinted); the run screen's Back, header and deck
//     panel put away while a visit is up (the deck panel comes back as the deck list);
//   - buttons and markers: clones of Back (NativeRunOfferButtons.Create) tinted with NativeButtonTint (green confirm, brown
//     leave, blue secondary, grey locked, gold or violet markers), sized to their box (NativeButtonKit.Fit);
//   - text: clones of the play mat's header (UberText) with a box of their own, centred in both axes, shrunk to fit;
//   - the help balloon: the client's TooltipPanel (the keyword panel), the portrait: a clone of the play mat's boss Actor
//     with a card's portrait (8.17: no talk balloon);
//   - the counters: the client's own counter (NativeCurrencyCounter, the bar's CurrencyFrame) with the run's amount;
//   - the confirmation: the client's AlertPopup with the card in small at its left (ConfirmCard).
// Each screen calls Begin, asks for the pieces it shows (by key) and End hides the ones it did not ask for; Clear puts the
// run screen back as it was. One log line per screen layout (RUN_VISIT_UI), with every box. Not live-tested.
internal static class NativeRunVisitKit
{
    internal static ManualLogSource Log;
    internal const string Tag = "RUN_VISIT_UI";

    // Tints (NativeButtonTint: the plate's luminance times these; above 1 brightens).
    internal static readonly Color Green = new Color(0.75f, 1.45f, 0.55f), Brown = Color.white, Blue = new Color(0.55f, 0.85f, 1.65f),
        Grey = new Color(0.62f, 0.62f, 0.64f), Gold = new Color(1.7f, 1.3f, 0.45f), Violet = new Color(1.1f, 0.7f, 1.65f),
        Red = new Color(1.55f, 0.45f, 0.38f), Cream = new Color(1.6f, 1.45f, 1.1f);
    // Text colours (the mock-up's).
    internal static readonly Color TextLight = new Color(1f, 0.96f, 0.86f), TextGold = new Color(1f, 0.88f, 0.54f), TextDark = new Color(0.14f, 0.09f, 0.04f),
        TextRed = new Color(1f, 0.6f, 0.5f), TextGreen = new Color(0.62f, 0.88f, 0.48f), TextViolet = new Color(0.94f, 0.86f, 1f), TextMuted = new Color(0.85f, 0.77f, 0.6f);

    private static readonly System.Reflection.FieldInfo HeaderField = AccessTools.Field(typeof(AdventureDungeonCrawlPlayMat), "m_headerText");
    private static readonly System.Reflection.FieldInfo BossActor = AccessTools.Field(typeof(AdventureDungeonCrawlDisplay), "m_bossActor");
    private static readonly System.Reflection.FieldInfo HeroActor = AccessTools.Field(typeof(AdventureDungeonCrawlDisplay), "m_heroActor");
    private static readonly System.Reflection.FieldInfo AlertText = AccessTools.Field(typeof(AlertPopup), "m_alertText");

    private static AdventureDungeonCrawlDisplay display;
    private static Camera camera;
    private static float depth;
    private static RunVisitLayout.Stage stage;
    private static GameObject root, holder;
    private static string screen, lastLayout;
    private static readonly HashSet<string> used = new HashSet<string>(StringComparer.Ordinal);
    private static readonly List<string> layout = new List<string>(), warnings = new List<string>(), problems = new List<string>();
    private static string lastProblems;
    private static readonly List<KeyValuePair<string, ScreenBox>> boxes = new List<KeyValuePair<string, ScreenBox>>();

    private static readonly Dictionary<string, UIBButton> buttons = new Dictionary<string, UIBButton>(StringComparer.Ordinal);
    private static readonly Dictionary<string, Action> presses = new Dictionary<string, Action>(StringComparer.Ordinal);
    private static readonly Dictionary<string, string> tints = new Dictionary<string, string>(StringComparer.Ordinal);
    private static readonly Dictionary<UIBButton, List<KeyValuePair<MeshRenderer, Material>>> natives = new Dictionary<UIBButton, List<KeyValuePair<MeshRenderer, Material>>>();
    private static readonly Dictionary<string, Component> texts = new Dictionary<string, Component>(StringComparer.Ordinal);
    private static readonly Dictionary<string, TooltipPanel> tips = new Dictionary<string, TooltipPanel>(StringComparer.Ordinal);
    private static readonly Dictionary<string, Actor> portraits = new Dictionary<string, Actor>(StringComparer.Ordinal);
    private static readonly Dictionary<string, string> portraitCards = new Dictionary<string, string>(StringComparer.Ordinal);
    private static readonly Dictionary<string, DefLoader.DisposableCardDef> portraitDefs = new Dictionary<string, DefLoader.DisposableCardDef>(StringComparer.Ordinal);
    private static readonly Dictionary<string, GameObject> counters = new Dictionary<string, GameObject>(StringComparer.Ordinal);
    private static readonly Dictionary<string, GameObject> copies = new Dictionary<string, GameObject>(StringComparer.Ordinal);

    // The run screen's own pieces put away while a visit is up, and how to put them back.
    private static GameObject hiddenBack, hiddenHeader;
    private static Transform tray;
    private static Vector3 trayHome, trayAt;
    private static bool trayAway;
    private static float headerLinePx;

    internal static string Locale => LocalNativeText.ClientLocale();
    internal static Camera Camera => camera;
    internal static RunVisitLayout.Stage Stage => stage;
    internal static bool Up => screen != null;
    internal static string ScreenName => screen;
    // A visit is on (from its first layout until Clear puts the run screen back), across its pages.
    internal static bool OnVisit => onVisit;
    private static bool onVisit;

    // ---- The stage.

    // Starts laying a screen out: the camera of the screen's Back, the stage fitted to the screen, the pieces of the last
    // layout unmarked (End hides what this one does not ask for again). False: no screen to lay out.
    internal static bool Begin(AdventureDungeonCrawlDisplay on, string name)
    {
        display = on;
        UIBButton back = on == null ? null : on.m_BackButton;
        camera = back == null ? null : NativeRunScreenKit.CameraOf(back);
        if (camera == null) { Log?.LogWarning(Tag + " " + name + ": no Back camera, nothing laid out"); return false; }
        depth = camera.WorldToScreenPoint(back.transform.position).z;
        Rect inside = Interior(camera, out string panels);
        stage = RunVisitLayout.Fit(inside.x, inside.y, inside.width, inside.height, Screen.width, Screen.height);
        if (root == null)
        {
            root = new GameObject("SoloStoneVisitStage");
            holder = new GameObject("SoloStoneVisitHolder");
            holder.SetActive(false);
            UnityEngine.Object.DontDestroyOnLoad(holder);
        }
        if (root.transform.parent != on.transform) root.transform.SetParent(on.transform, false);
        root.layer = back.gameObject.layer;
        root.SetActive(true);
        screen = name;
        onVisit = true;
        used.Clear(); layout.Clear(); warnings.Clear(); boxes.Clear(); problems.Clear();
        layout.Add(stage + " in the run screen's inside (" + (int)inside.x + "," + (int)inside.y + " " + (int)inside.width + "x" + (int)inside.height + "; " + panels + ")"
            + " camera=" + camera.name + " depth=" + depth.ToString("0.00", System.Globalization.CultureInfo.InvariantCulture));
        PutAwayClient(on);
        return true;
    }

    // Hides what this layout did not ask for, checks every box, and logs the layout once per change.
    internal static void End()
    {
        foreach (var pair in buttons) if (!used.Contains("b:" + pair.Key) && pair.Value != null) pair.Value.gameObject.SetActive(false);
        foreach (var pair in texts) if (!used.Contains("t:" + pair.Key) && pair.Value != null) pair.Value.gameObject.SetActive(false);
        foreach (var pair in tips) if (!used.Contains("g:" + pair.Key) && pair.Value != null) pair.Value.gameObject.SetActive(false);
        foreach (var pair in portraits) if (!used.Contains("p:" + pair.Key) && pair.Value != null) pair.Value.gameObject.SetActive(false);
        foreach (var pair in counters) if (!used.Contains("c:" + pair.Key) && pair.Value != null) pair.Value.SetActive(false);
        foreach (var pair in copies) if (!used.Contains("k:" + pair.Key) && pair.Value != null) pair.Value.SetActive(false);
        foreach (var pair in gems) if (!used.Contains("m:" + pair.Key) && pair.Value != null) pair.Value.SetActive(false);
        ScreenBox frame = RunVisitLayout.Screen(stage, RunVisitLayout.Screen1280);
        foreach (var box in boxes)
            if (!box.Value.Empty && !box.Value.Inside(frame, 2f))
            {
                warnings.Add(box.Key + " " + box.Value + " leaves the stage " + frame);
                // Past a slack (a portrait's frame, a label's shadow), the layout is broken: the guard falls back.
                if (!box.Value.Inside(frame, Math.Max(frame.W, frame.H) * 0.03f)) problems.Add(box.Key + " " + box.Value + " leaves the stage " + frame);
            }
        lastProblems = problems.Count == 0 ? null : string.Join("; ", problems.Take(4));
        string line = string.Join(" | ", layout);
        if (line != lastLayout) { Log?.LogInfo(Tag + " " + screen + " layout " + line); lastLayout = line; }
        foreach (string warning in warnings.Distinct()) Log?.LogWarning(Tag + " " + screen + " " + warning);
    }

    // Off the visit: nothing of ours stays, the run screen is as the client left it. Between two pages of one visit
    // (keepClient) only our pieces go: the run screen stays put away and tinted, so it does not flash in between.
    internal static void Clear(bool keepClient = false)
    {
        if (screen == null && root == null) return;
        try { if (hover != null && display != null) display.StopCoroutine(hover); } catch (Exception) { }
        hover = null;
        foreach (var b in buttons.Values) if (b != null) b.gameObject.SetActive(false);
        foreach (var t in texts.Values) if (t != null) t.gameObject.SetActive(false);
        foreach (var g in tips.Values) if (g != null) g.gameObject.SetActive(false);
        foreach (var p in portraits.Values) if (p != null) p.gameObject.SetActive(false);
        foreach (var c in counters.Values) if (c != null) c.SetActive(false);
        foreach (var k in copies.Values) if (k != null) k.SetActive(false);
        foreach (var m in gems.Values) if (m != null) m.SetActive(false);
        ResetDeckRows();
        if (keepClient) { screen = null; lastLayout = null; return; }
        RestoreClient();
        // Nothing of ours is left to catch a click (8.17: the screen after a fallback could not be clicked).
        try { if (root != null) root.SetActive(false); } catch (Exception) { }
        onVisit = false;
        screen = null;
        lastLayout = null;
    }

    internal static ScreenBox S(Mock mock) => RunVisitLayout.Screen(stage, mock);
    internal static float Px(float mockPx) => RunVisitLayout.Px(stage, mockPx);

    // A note for the layout line (the screen's own state).
    internal static void Note(string note) => layout.Add(note);
    internal static void Warn(string warning) => warnings.Add(warning);

    // ---- Placing: what a piece draws, scaled and moved onto a screen box.

    // fit: "height" scales to the box's height, "width" to its width, "inside" to fit both, "none" keeps the size.
    // 8.16: each layout put things elsewhere (a portrait from 127 px to 1746, a tab 942 px wide, then 1072). Placing is now the
    // same every time: the piece starts from its natural scale (as first placed), goes to the box's centre at its depth
    // first (the camera has perspective: the size it draws depends on the depth), is measured there by what it draws (an
    // actor by its own mesh, not its effects), scaled and centred. A measure far larger than the screen is refused.
    internal static ScreenBox Place(GameObject piece, ScreenBox want, string fit, float z, string name)
    {
        Camera view = NativeRunScreenKit.CameraOf(piece.transform);
        if (view == null || want.Empty) return default;
        if (naturals.TryGetValue(piece.GetInstanceID(), out Vector3 natural)) piece.transform.localScale = natural;
        else naturals[piece.GetInstanceID()] = piece.transform.localScale;
        Move(piece, view, want.CenterX, want.CenterY, z);
        ScreenBox got = Measure(view, piece);
        if (got.Empty) { warnings.Add(name + " draws nothing to measure"); return default; }
        if (Absurd(got)) { problems.Add(name + " measures " + got); return default; }
        float k = RunVisitLayout.FitScale(got, want, fit);
        if (k > 0 && !float.IsInfinity(k) && Math.Abs(k - 1f) > 0.001f)
        {
            piece.transform.localScale *= k;
            got = Measure(view, piece);
        }
        Vector3 at = view.WorldToScreenPoint(piece.transform.position);
        piece.transform.position = view.ScreenToWorldPoint(new Vector3(at.x + want.CenterX - got.CenterX, at.y + want.CenterY - got.CenterY, at.z));
        ScreenBox landed = Measure(view, piece);
        if (Absurd(landed)) problems.Add(name + " landed " + landed);
        boxes.Add(new KeyValuePair<string, ScreenBox>(name, landed));
        layout.Add(name + " " + landed);
        return landed;
    }

    private static readonly Dictionary<int, Vector3> naturals = new Dictionary<int, Vector3>();

    // What a piece draws on screen: an actor (a portrait, a card) by its own mesh, so its effects and hidden parts do not count.
    internal static ScreenBox Measure(Camera view, GameObject piece)
    {
        Actor actor = piece.GetComponent<Actor>();
        Renderer mesh = null;
        try { mesh = actor == null ? null : actor.GetMeshRenderer(); } catch (Exception) { }
        if (mesh != null && mesh.enabled && mesh.gameObject.activeInHierarchy)
        {
            ScreenBox own = RendererBox(view, mesh);
            if (!own.Empty) return own;
        }
        return NativeRunScreenKit.Of(NativeRunScreenKit.Drawn(view, piece));
    }

    // One renderer's bounds on screen (empty when any corner is behind the camera).
    internal static ScreenBox RendererBox(Camera view, Renderer renderer)
    {
        Bounds b = renderer.bounds;
        float left = float.MaxValue, right = float.MinValue, bottom = float.MaxValue, top = float.MinValue;
        for (int i = 0; i < 8; i++)
        {
            Vector3 corner = b.center + Vector3.Scale(b.extents, new Vector3((i & 1) == 0 ? -1 : 1, (i & 2) == 0 ? -1 : 1, (i & 4) == 0 ? -1 : 1));
            Vector3 p = view.WorldToScreenPoint(corner);
            if (p.z <= 0) return default;
            left = Math.Min(left, p.x); right = Math.Max(right, p.x); bottom = Math.Min(bottom, p.y); top = Math.Max(top, p.y);
        }
        return new ScreenBox(left, bottom, right - left, top - bottom);
    }

    // A box no piece of a visit can be: more than three screens wide or tall, or its centre three screens away.
    internal static bool Absurd(ScreenBox box) => RunVisitLayout.Absurd(box, Screen.width, Screen.height);

    private static void Move(GameObject piece, Camera view, float x, float y, float z)
    {
        Vector3 at = view.WorldToScreenPoint(piece.transform.position);
        piece.transform.position = view.ScreenToWorldPoint(new Vector3(x, y, z > 0 ? z : at.z));
    }

    // The depth just in front of (step < 0) or behind (step > 0) the stage's plane, in small steps.
    internal static float Z(float step = 0f) => depth * (1f + 0.004f * step);
    internal static float ZOf(Component part, float step = 0f)
    {
        if (part == null || camera == null) return Z(step);
        float z = camera.WorldToScreenPoint(part.transform.position).z;
        return z * (1f + 0.004f * step);
    }

    private static void Adopt(GameObject piece)
    {
        piece.transform.SetParent(root.transform, true);
        ProfileFormKit.SetLayer(piece, root.layer);
    }

    // ---- Buttons and markers: clones of Back.

    // A button on its box, its label, its tint (null: the native brown plate) and what it does; disabled when `press` is
    // null (a plate that only shows something: a price, a used reroll, a locked rarity).
    internal static UIBButton Button(string key, string label, Mock box, string tint, Color colour, Action press, float z = 0f)
    {
        UIBButton back = display == null ? null : display.m_BackButton;
        if (back == null) return null;
        buttons.TryGetValue(key, out UIBButton button);
        try
        {
            if (button == null)
            {
                button = NativeRunOfferButtons.Create(back, "SoloStoneVisit" + key, () => { if (presses.TryGetValue(key, out Action act)) act?.Invoke(); });
                Remember(button);
                Adopt(button.gameObject);
                buttons[key] = button;
            }
            presses[key] = press;
            button.gameObject.SetActive(true);
            button.transform.rotation = back.transform.rotation;
            ScreenBox want = S(box);
            ScreenBox backBox = NativeRunScreenKit.Measure(back);
            float backAspect = backBox.H > 0 ? backBox.W / backBox.H : 2.4f;
            button.SetText(label);
            NativeButtonKit.Fit(button, Math.Max(0.5f, want.W / want.H / backAspect));
            Tint(button, key, tint, colour);
            Place(button.gameObject, want, "height", z > 0 ? z : Z(), "button " + key + " '" + label + "'");
            button.SetEnabled(press != null);
            CheckLabel(button, key, label);
            used.Add("b:" + key);
            return button;
        }
        catch (Exception error) { warnings.Add("button " + key + " not made: " + error.Message); return null; }
    }

    internal static UIBButton ButtonOf(string key) => buttons.TryGetValue(key, out UIBButton b) && b != null && b.gameObject.activeSelf ? b : null;

    private static void Remember(UIBButton button)
    {
        if (natives.ContainsKey(button)) return;
        foreach (UIBButton gone in natives.Keys.Where(b => b == null).ToList()) natives.Remove(gone);
        natives[button] = button.GetComponentsInChildren<MeshRenderer>(true).Select(r => new KeyValuePair<MeshRenderer, Material>(r, r.sharedMaterial)).ToList();
    }

    // NativeButtonTint recolours whatever material it finds: the last tint is undone first.
    private static void Tint(UIBButton button, string key, string tint, Color colour)
    {
        tints.TryGetValue(key, out string had);
        if (had == tint) return;
        foreach (var pair in natives[button]) if (pair.Key != null) pair.Key.sharedMaterial = pair.Value;
        if (tint != null) NativeButtonTint.Apply(button, "Visit" + tint, colour);
        tints[key] = tint;
    }

    private static void CheckLabel(UIBButton button, string key, string label)
    {
        Component text = NativeButtonKit.LabelOf(button);
        Camera view = NativeRunScreenKit.CameraOf(button);
        if (text == null || view == null) return;
        ScreenBox drawn = NativeRunScreenKit.Of(NativeRunScreenKit.Drawn(view, text.gameObject)), plate = NativeRunScreenKit.Measure(button);
        if (!drawn.Empty && !plate.Empty && !drawn.Inside(plate, 2f)) warnings.Add("label of " + key + " '" + label + "' " + drawn + " overflows its plate " + plate);
    }

    // ---- Text: clones of the play mat's header, each with its own box.

    internal enum Align { Left, Center, Right }

    // `size` in mock-up pixels (RunVisitLayout.T1...T7); the text is centred in its box (or left/right-aligned), on one line
    // unless `wrap`, and shrunk by the client when it does not fit (ResizeToFit).
    internal static Component Text(string key, string text, Mock box, float size, Color colour, Align align = Align.Center, bool wrap = false, float z = 0f)
    {
        Component header = Header();
        if (header == null || ProfileFormKit.TextType == null) { warnings.Add("text " + key + ": no header to copy"); return null; }
        texts.TryGetValue(key, out Component label);
        try
        {
            if (label == null)
            {
                GameObject copy = UnityEngine.Object.Instantiate(header.gameObject, holder.transform);
                copy.name = "SoloStoneVisitText" + key;
                foreach (var collider in copy.GetComponentsInChildren<Collider>(true)) UnityEngine.Object.Destroy(collider);
                foreach (var node in copy.GetComponentsInChildren<Transform>(true))
                    if (node != null && node.gameObject != copy && node.name.StartsWith("UberText_RenderObject", StringComparison.Ordinal))
                        UnityEngine.Object.DestroyImmediate(node.gameObject);
                Adopt(copy);
                label = copy.GetComponent(ProfileFormKit.TextType);
                texts[key] = label;
            }
            GameObject piece = label.gameObject;
            piece.SetActive(true);
            piece.transform.rotation = header.transform.rotation;
            // The header's own glyph height sets the scale: `size` mock-up pixels on this screen.
            float line = HeaderLinePx(header);
            piece.transform.localScale = Vector3.one;
            Vector3 lossy = header.transform.lossyScale, parent = piece.transform.parent.lossyScale;
            float k = line > 0 ? Px(size) / line : 1f;
            piece.transform.localScale = new Vector3(Ratio(lossy.x, parent.x), Ratio(lossy.y, parent.y), Ratio(lossy.z, parent.z)) * k;
            ScreenBox want = S(box);
            Move(piece, camera, want.CenterX, want.CenterY, z > 0 ? z : Z(-2));
            SetBox(label, want);
            Set(label, "Alignment", align == Align.Left ? "Left" : align == Align.Right ? "Right" : "Center");
            Set(label, "Anchor", "Middle");
            Set(label, "WordWrap", wrap);
            Set(label, "ResizeToFit", true);
            Set(label, "RichText", true);
            ProfileFormKit.SetText(label, NativeRunScreenKit.Resolve(text));
            ProfileFormKit.SetColor(label, colour);
            ProfileFormKit.UpdateNow(label);
            used.Add("t:" + key);
            display?.StartCoroutine(CheckText(label, want, "text " + key));
            layout.Add("text " + key + " '" + Short(text) + "' box " + want);
            boxes.Add(new KeyValuePair<string, ScreenBox>("text " + key, want));
            return label;
        }
        catch (Exception error) { warnings.Add("text " + key + " not made: " + error.Message); return null; }
    }

    private static string Short(string text) => text == null ? "" : text.Length <= 40 ? text : text.Substring(0, 37) + "...";

    private static float Ratio(float a, float b) => Math.Abs(b) < 1e-6f ? a : a / b;

    // The header's line height on screen, measured once (its glyphs at the header's scale).
    private static float HeaderLinePx(Component header)
    {
        if (headerLinePx > 0) return headerLinePx;
        try
        {
            Bounds? glyphs = ProfileFormKit.GlyphBounds(header) ?? ProfileFormKit.RenderedBounds(header, true);
            Rect? r = glyphs.HasValue ? ProfileFormKit.ScreenRect(glyphs.Value, camera) : null;
            if (r.HasValue && r.Value.height > 4) headerLinePx = r.Value.height;
        }
        catch (Exception) { }
        return headerLinePx;
    }

    // The text's own box (UberText Width/Height, in its local units), set from a screen box.
    private static void SetBox(Component label, ScreenBox want)
    {
        Transform t = label.transform;
        Vector3 o = camera.WorldToScreenPoint(t.position);
        float ux = (camera.WorldToScreenPoint(t.TransformPoint(Vector3.right)) - o).magnitude;
        Vector3 ys = camera.WorldToScreenPoint(t.TransformPoint(Vector3.up)) - o, zs = camera.WorldToScreenPoint(t.TransformPoint(Vector3.forward)) - o;
        float uy = Math.Max(Math.Abs(ys.y), Math.Abs(zs.y));
        if (ux > 1e-3f) Set(label, "Width", want.W / ux);
        if (uy > 1e-3f) Set(label, "Height", want.H / uy);
    }

    private static void Set(Component label, string property, object value)
    {
        try
        {
            var p = AccessTools.Property(ProfileFormKit.TextType, property);
            if (p == null || !p.CanWrite) return;
            object v = value is string s && p.PropertyType.IsEnum ? Enum.Parse(p.PropertyType, s) : value;
            p.SetValue(label, v, null);
        }
        catch (Exception) { }
    }

    // Once the client has built the text: a warning when it is wider or taller than its box.
    private static IEnumerator CheckText(Component label, ScreenBox want, string name)
    {
        yield return null;
        yield return null;
        if (label == null || !label.gameObject.activeInHierarchy) yield break;
        ScreenBox drawn = NativeRunScreenKit.Of(NativeRunScreenKit.Drawn(camera, label.gameObject));
        if (!drawn.Empty && !drawn.Inside(want, 3f)) Log?.LogWarning(Tag + " " + name + " " + drawn + " leaves its box " + want);
    }

    internal static Component Header()
    {
        Component header = display?.m_playMat == null ? null : HeaderField?.GetValue(display.m_playMat) as Component;
        return header != null ? header : hiddenHeader == null ? null : hiddenHeader.GetComponent(ProfileFormKit.TextType);
    }

    // ---- Upright: our pieces lie on screen as the client's own header text does (8.15: «carteles dados vuelta»).

    private static readonly Dictionary<string, string> facings = new Dictionary<string, string>(StringComparer.Ordinal);

    // Turns `piece` so its text lies as the play mat's header lies (the client draws that one upright, facing the camera):
    // a mirrored text (a negative scale on the way) is turned back, then the text gets the header's rotation. Then checked:
    // the text's forward and up in the camera's space; logged for `logAlways` pieces (the balloons), a warning for any piece
    // that is still turned over or mirrored.
    internal static void Upright(GameObject piece, string name, bool logAlways)
    {
        try
        {
            Component header = Header();
            Component text = piece == null || ProfileFormKit.TextType == null ? null : piece.GetComponentsInChildren(ProfileFormKit.TextType, true).FirstOrDefault();
            if (header == null || text == null || camera == null) return;
            if (Mirrored(text.transform) != Mirrored(header.transform)) { Vector3 s = piece.transform.localScale; s.x = -s.x; piece.transform.localScale = s; }
            Quaternion within = Quaternion.Inverse(piece.transform.rotation) * text.transform.rotation;
            piece.transform.rotation = header.transform.rotation * Quaternion.Inverse(within);
            Vector3 f = camera.transform.InverseTransformDirection(text.transform.forward), u = camera.transform.InverseTransformDirection(text.transform.up);
            Vector3 hf = camera.transform.InverseTransformDirection(header.transform.forward), hu = camera.transform.InverseTransformDirection(header.transform.up);
            bool over = Vector3.Dot(f, hf) < 0.7f || Vector3.Dot(u, hu) < 0.7f || Mirrored(text.transform) != Mirrored(header.transform);
            string line = name + " faces forward " + V(f) + " up " + V(u) + " in the camera's space (the header: " + V(hf) + " " + V(hu) + ")";
            if (facings.TryGetValue(name, out string had) && had == line) return;
            facings[name] = line;
            if (over) Log?.LogWarning(Tag + " " + line + ": turned over or mirrored");
            else if (logAlways) Log?.LogInfo(Tag + " " + line);
        }
        catch (Exception error) { Log?.LogWarning(Tag + " " + name + " not turned upright: " + error.Message); }
    }

    private static bool Mirrored(Transform t) =>
        Vector3.Dot(Vector3.Cross(t.TransformVector(Vector3.right), t.TransformVector(Vector3.up)), t.TransformVector(Vector3.forward)) < 0f;
    private static string V(Vector3 v) => "(" + N2(v.x) + " " + N2(v.y) + " " + N2(v.z) + ")";
    private static string N2(float x) => x.ToString("0.00", System.Globalization.CultureInfo.InvariantCulture);

    // ---- The help balloon: the client's keyword panel.

    internal static void Tip(string key, string title, string body, Mock box)
    {
        try
        {
            tips.TryGetValue(key, out TooltipPanel tip);
            if (tip == null)
            {
                TooltipPanel prefab = TooltipPanelManager.Get()?.m_tooltipPanelPrefab;
                if (prefab == null) { warnings.Add("tip " + key + ": no tooltip panel"); return; }
                tip = UnityEngine.Object.Instantiate(prefab, holder.transform);
                tip.name = "SoloStoneVisitTip" + key;
                Adopt(tip.gameObject);
                tips[key] = tip;
            }
            tip.gameObject.SetActive(true);
            tip.Reset();
            tip.Initialize(NativeRunScreenKit.Resolve(title), NativeRunScreenKit.Resolve(body));
            // 8.15: Back's rotation turned the balloon over («carteles dados vuelta»); it lies as the header does.
            Upright(tip.gameObject, "tip " + key, true);
            Place(tip.gameObject, S(box), "inside", Z(-4), "tip " + key);
            used.Add("g:" + key);
        }
        catch (Exception error) { warnings.Add("tip " + key + " not made: " + error.Message); }
    }

    internal static void HideTip(string key)
    {
        if (tips.TryGetValue(key, out TooltipPanel tip) && tip != null) tip.gameObject.SetActive(false);
    }

    // ---- The portrait: a clone of the play mat's boss Actor with a card's portrait, and its speech bubble.

    internal static Actor Portrait(string key, string cardId, Mock box, string name, bool hero = false)
    {
        try
        {
            portraits.TryGetValue(key, out Actor actor);
            if (actor == null)
            {
                Actor boss = display == null ? null : (hero ? HeroActor : BossActor)?.GetValue(display) as Actor;
                if (boss == null) { warnings.Add("portrait " + key + ": the run screen has no " + (hero ? "hero" : "boss") + " actor to copy"); return null; }
                GameObject copy = UnityEngine.Object.Instantiate(boss.gameObject, holder.transform);
                copy.name = "SoloStoneVisitPortrait" + key;
                foreach (var peg in copy.GetComponentsInChildren<PegUIElement>(true)) UnityEngine.Object.DestroyImmediate(peg);
                Adopt(copy);
                actor = copy.GetComponent<Actor>();
                portraits[key] = actor;
                portraitCards.Remove(key);
            }
            actor.gameObject.SetActive(true);
            Actor model = display == null ? null : (hero ? HeroActor : BossActor)?.GetValue(display) as Actor;
            if (model != null) actor.transform.rotation = model.transform.rotation;
            if (!portraitCards.TryGetValue(key, out string had) || had != cardId) LoadPortrait(key, actor, cardId);
            actor.Show();
            Place(actor.gameObject, S(box), hero ? "inside" : "height", Z(1), "portrait " + key + " " + cardId);
            used.Add("p:" + key);
            if (!string.IsNullOrEmpty(name)) Text(key + "Name", name, NameplateOf(box), RunVisitLayout.T3, TextDark, Align.Center, false, Z(-3));
            return actor;
        }
        catch (Exception error) { warnings.Add("portrait " + key + " not made: " + error.Message); return null; }
    }

    // The client reads the hero's Health once (m_heroHealth, SetUpHeroPortrait) and never again, so a max-Health payment or gain
    // inside a visit left the old number on screen (bug 8). Writes the run's Health into the field and redraws the hero actor's
    // Health text, the real one and the visit's copy of it.
    private static readonly System.Reflection.FieldInfo HeroHealthField = AccessTools.Field(typeof(AdventureDungeonCrawlDisplay), "m_heroHealth");
    private static readonly System.Reflection.MethodInfo HeroHealthVisual = AccessTools.Method(typeof(AdventureDungeonCrawlDisplay), "SetHeroHealthVisual");

    internal static void HeroHealth(int health, Actor copy)
    {
        try
        {
            if (display == null || HeroHealthField == null || HeroHealthVisual == null || health <= 0) return;
            if (HeroHealthField.FieldType != typeof(int)) return;
            HeroHealthField.SetValue(display, health);
            foreach (Actor actor in new[] { HeroActor?.GetValue(display) as Actor, copy })
                if (actor != null) HeroHealthVisual.Invoke(display, new object[] { actor, true });
        }
        catch (Exception error) { warnings.Add("hero Health not refreshed: " + error.Message); }
    }

    // The name plate under a portrait, centred on its bottom edge (the plate is a cream Back clone, the name on it).
    private static Mock NameplateOf(Mock portrait)
    {
        Mock plate = RunVisitLayout.M(portrait.CenterX - 100, portrait.Y + portrait.H - 20, 200, 40);
        Button("Plate" + portrait.X, "", plate, "Cream", Cream, null, Z(-1));
        return plate.Inset(4);
    }

    private static void LoadPortrait(string key, Actor actor, string cardId)
    {
        portraitCards[key] = cardId;
        EntityDef entity = DefLoader.Get()?.GetEntityDef(cardId);
        if (entity == null) { warnings.Add("portrait " + key + ": no card " + cardId); return; }
        actor.SetEntityDef(entity);
        DefLoader.Get().LoadCardDefAsync(cardId, (id, def, data) =>
        {
            try
            {
                if (actor == null || !portraitCards.TryGetValue(key, out string want) || want != cardId) { def?.Dispose(); return; }
                if (portraitDefs.TryGetValue(key, out DefLoader.DisposableCardDef old)) old?.Dispose();
                portraitDefs[key] = def;
                actor.SetCardDef(def);
                actor.UpdateAllComponents();
                Log?.LogInfo(Tag + " portrait " + key + " shows " + cardId);
            }
            catch (Exception error) { Log?.LogWarning(Tag + " portrait " + key + " " + cardId + " not shown: " + error.Message); }
        }, null);
    }

    // 8.17: no talk balloons on a visit (the user asked for every talk balloon gone): the merchant and an event's character
    // show their portrait and name only.

    // ---- Counters: the client's own counter (NativeCurrencyCounter: the bar's CurrencyFrame, as in the Collection) with the
    // run's amount. While the client's frame is being copied the counter waits (the screen is laid out again when it comes).

    // The run's gold (its one currency since 12/12).
    internal static void Counter(string key, int amount, Mock box)
    {
        counters.TryGetValue(key, out GameObject frame);
        if (frame == null)
        {
            frame = NativeCurrencyCounter.Make(false, root.transform, root.layer, camera, "SoloStoneVisitCounter" + key);
            if (frame == null)
            {
                if (NativeCurrencyCounter.Failed(false)) warnings.Add("counter " + key + ": the client's frame could not be copied (see " + NativeCurrencyCounter.Tag + ")");
                else layout.Add("counter " + key + " waits for the client's frame");
                return;
            }
            counters[key] = frame;
        }
        try
        {
            frame.SetActive(true);
            NativeCurrencyCounter.SetAmount(frame, amount);
            ScreenBox want = S(box), landed = Place(frame, want, "inside", 0f, "counter " + key + " " + amount);
            NativeCurrencyCounter.Report("visit " + key, frame);
            // 8.15: a frame copied empty measured 4721 px wide; one far off its box does not show.
            if (landed.Empty || landed.W > want.W * 3f || landed.H > want.H * 3f) throw new InvalidOperationException("landed " + landed + " for " + want);
            used.Add("c:" + key);
        }
        catch (Exception error) { warnings.Add("counter " + key + " not shown: " + error.Message); frame.SetActive(false); }
    }

    // ---- Card copies: a card actor in small (the confirmation popup, Duplicate's copy).

    internal static GameObject CardCopy(string key, Actor source, Mock box, float z, bool faded)
    {
        try
        {
            if (source == null) return null;
            copies.TryGetValue(key, out GameObject copy);
            if (copy != null) UnityEngine.Object.Destroy(copy);
            copy = UnityEngine.Object.Instantiate(source.gameObject, holder.transform);
            copy.name = "SoloStoneVisitCard" + key;
            foreach (var peg in copy.GetComponentsInChildren<MonoBehaviour>(true))
                if (peg != null && (peg is PegUIElement || peg.GetType().Name == "CardSelectionHandler")) UnityEngine.Object.DestroyImmediate(peg);
            foreach (var collider in copy.GetComponentsInChildren<Collider>(true)) UnityEngine.Object.DestroyImmediate(collider);
            Adopt(copy);
            copy.SetActive(true);
            if (faded) NativeButtonTint.Apply(copy.transform, "VisitFaded", new Color(0.6f, 0.55f, 0.7f));
            copies[key] = copy;
            Place(copy, S(box), "inside", z, "card copy " + key);
            used.Add("k:" + key);
            return copy;
        }
        catch (Exception error) { warnings.Add("card copy " + key + " not made: " + error.Message); return null; }
    }

    // A faded copy of a card that is still loading (Duplicate's copy): made once the card shows.
    internal static void CardCopyWhenShown(string key, Func<Actor> source, Mock box)
    {
        used.Add("k:" + key);
        if (display != null) display.StartCoroutine(CopyWhenShown(key, source, box, screen));
    }

    private static IEnumerator CopyWhenShown(string key, Func<Actor> source, Mock box, string mine)
    {
        for (float waited = 0; waited < 5f && screen == mine; waited += Time.deltaTime)
        {
            Actor actor = null;
            try { actor = source(); } catch (Exception) { }
            if (actor != null && actor.IsShown())
            {
                yield return new WaitForSeconds(0.6f);
                if (screen != mine) yield break;
                GameObject copy = CardCopy(key, source(), box, Z(1), true);
                Log?.LogInfo(Tag + " card copy " + key + (copy == null ? " not made" : " " + NativeRunScreenKit.Of(NativeRunScreenKit.Drawn(camera, copy))));
                yield break;
            }
            yield return null;
        }
    }

    // The client's confirmation, with the card in small at its left: once the popup is up, a copy of the card's actor goes
    // on the popup's layer at the left of its body and the text moves right of it.
    internal static void ConfirmCard(MonoBehaviour host, Actor source)
    {
        if (host == null || source == null) return;
        host.StartCoroutine(ConfirmCardWhenUp(source));
    }

    private static IEnumerator ConfirmCardWhenUp(Actor source)
    {
        AlertPopup popup = null;
        for (int i = 0; i < 60 && popup == null; i++) { yield return null; popup = UnityEngine.Object.FindObjectOfType<AlertPopup>(); }
        if (popup == null || source == null) yield break;
        yield return new WaitForSeconds(0.25f);
        GameObject copy = null;
        try
        {
            Camera view = NativeRunScreenKit.CameraOf(popup);
            Component body = popup.m_body;
            Component text = AlertText?.GetValue(popup) as Component;
            if (view == null || body == null) yield break;
            ScreenBox panel = NativeRunScreenKit.Of(NativeRunScreenKit.Drawn(view, body.gameObject));
            copy = UnityEngine.Object.Instantiate(source.gameObject, popup.transform);
            copy.name = "SoloStoneVisitConfirmCard";
            foreach (var peg in copy.GetComponentsInChildren<MonoBehaviour>(true))
                if (peg != null && (peg is PegUIElement || peg.GetType().Name == "CardSelectionHandler")) UnityEngine.Object.DestroyImmediate(peg);
            foreach (var collider in copy.GetComponentsInChildren<Collider>(true)) UnityEngine.Object.DestroyImmediate(collider);
            ProfileFormKit.SetLayer(copy, popup.gameObject.layer);
            copy.transform.rotation = popup.transform.rotation;
            float h = panel.H * 0.62f, w = h * 0.71f;
            ScreenBox want = ScreenBox.FromCenter(panel.Left + w / 2f + panel.W * 0.06f, panel.CenterY + panel.H * 0.04f, w, h);
            float z = view.WorldToScreenPoint(body.transform.position).z * 0.995f;
            for (int pass = 0; pass < 2; pass++)
            {
                ScreenBox got = NativeRunScreenKit.Of(NativeRunScreenKit.Drawn(view, copy));
                if (got.Empty) break;
                if (pass == 0) copy.transform.localScale *= Math.Min(want.W / got.W, want.H / got.H);
                got = NativeRunScreenKit.Of(NativeRunScreenKit.Drawn(view, copy));
                Vector3 at = view.WorldToScreenPoint(copy.transform.position);
                copy.transform.position = view.ScreenToWorldPoint(new Vector3(at.x + want.CenterX - got.CenterX, at.y + want.CenterY - got.CenterY, z));
            }
            if (text != null)
            {
                Vector3 at = view.WorldToScreenPoint(text.transform.position);
                text.transform.position = view.ScreenToWorldPoint(new Vector3(at.x + w * 0.55f, at.y, at.z));
                ProfileFormKit.ScaleRect(text, "Width", Math.Max(0.4f, (panel.W - w * 1.2f) / Math.Max(1f, panel.W)));
            }
            Log?.LogInfo(Tag + " confirm card " + NativeRunScreenKit.Of(NativeRunScreenKit.Drawn(view, copy)) + " on the popup " + panel);
            CentreConfirmLabel(popup, view);
        }
        catch (Exception error)
        {
            Log?.LogWarning(Tag + " confirm card not shown: " + error.Message);
            if (copy != null) UnityEngine.Object.Destroy(copy);
        }
    }

    // remix 8.47 (the user: the confirm button's label sat off its plate's middle): the label, with the button's icon when one
    // shows, centred on the button's plate (its collider), as the other shop labels sit. One log line with the boxes.
    private static void CentreConfirmLabel(AlertPopup popup, Camera view)
    {
        UIBButton confirm = popup?.m_confirmButton;
        Component label = confirm == null ? null : NativeButtonKit.LabelOf(confirm);
        if (label == null || view == null || !confirm.gameObject.activeInHierarchy) return;
        var measured = NativeRunClassicKit.Measure(confirm);
        ScreenBox plate = new ScreenBox(measured.X, measured.Y, measured.W, measured.H);
        var pieces = new List<GameObject> { label.gameObject };
        foreach (GameObject icon in (popup.m_buttonIconsSet1 ?? new List<GameObject>()).Concat(popup.m_buttonIconsSet2 ?? new List<GameObject>()))
            if (icon != null && icon.activeInHierarchy && icon.transform.IsChildOf(confirm.transform) && icon.transform != confirm.transform) pieces.Add(icon);
        ScreenBox group = default;
        foreach (GameObject piece in pieces)
        {
            ScreenBox box = NativeRunScreenKit.Of(NativeRunScreenKit.Drawn(view, piece));
            if (box.Empty) continue;
            group = group.Empty ? box : new ScreenBox(Math.Min(group.Left, box.Left), Math.Min(group.Bottom, box.Bottom),
                Math.Max(group.Right, box.Right) - Math.Min(group.Left, box.Left), Math.Max(group.Top, box.Top) - Math.Min(group.Bottom, box.Bottom));
        }
        if (plate.Empty || group.Empty) { Log?.LogInfo(Tag + " confirm label not measured: plate " + plate + ", label " + group); return; }
        float dx = plate.CenterX - group.CenterX, dy = plate.CenterY - group.CenterY;
        if (Math.Abs(dx) > 2f || Math.Abs(dy) > 2f)
            foreach (GameObject piece in pieces)
            {
                Vector3 at = view.WorldToScreenPoint(piece.transform.position);
                piece.transform.position = view.ScreenToWorldPoint(new Vector3(at.x + dx, at.y + dy, at.z));
            }
        Log?.LogInfo(Tag + " confirm label '" + ProfileFormKit.TextOf(label) + "' " + group + " on its plate " + plate
            + (Math.Abs(dx) > 2f || Math.Abs(dy) > 2f ? " moved by (" + (int)dx + "," + (int)dy + ")" : " already centred"));
    }

    // ---- A rarity's gem: the client's own gem mesh of a card actor (Actor.m_gemMeshCommon...), with the texture offset and
    // tint the actor gives that rarity (GEM_TEXTURE_OFFSET_*, GEM_COLOR_*; Actor.UpdateRarityComponent), once a card shows.

    private static readonly Dictionary<string, GameObject> gems = new Dictionary<string, GameObject>(StringComparer.Ordinal);
    // Each rarity's gem mesh, texture offset and tint on a card actor (named one by one, so the startup check lists them).
    private static readonly Dictionary<string, System.Reflection.FieldInfo[]> GemFields = new Dictionary<string, System.Reflection.FieldInfo[]>(StringComparer.Ordinal) {
        { "COMMON", new[] { AccessTools.Field(typeof(Actor), "m_gemMeshCommon"), AccessTools.Field(typeof(Actor), "GEM_TEXTURE_OFFSET_COMMON"), AccessTools.Field(typeof(Actor), "GEM_COLOR_COMMON") } },
        { "RARE", new[] { AccessTools.Field(typeof(Actor), "m_gemMeshRare"), AccessTools.Field(typeof(Actor), "GEM_TEXTURE_OFFSET_RARE"), AccessTools.Field(typeof(Actor), "GEM_COLOR_RARE") } },
        { "EPIC", new[] { AccessTools.Field(typeof(Actor), "m_gemMeshEpic"), AccessTools.Field(typeof(Actor), "GEM_TEXTURE_OFFSET_EPIC"), AccessTools.Field(typeof(Actor), "GEM_COLOR_EPIC") } },
        { "LEGENDARY", new[] { AccessTools.Field(typeof(Actor), "m_gemMeshLegendary"), AccessTools.Field(typeof(Actor), "GEM_TEXTURE_OFFSET_LEGENDARY"), AccessTools.Field(typeof(Actor), "GEM_COLOR_LEGENDARY") } },
    };

    internal static void Gem(string key, Func<Actor> source, string rarity, Mock box)
    {
        used.Add("m:" + key);
        if (gems.TryGetValue(key, out GameObject had) && had != null && had.name.EndsWith(" " + rarity, StringComparison.Ordinal))
        {
            had.SetActive(true);
            Place(had, S(box), "inside", Z(-3), "gem " + key);
            return;
        }
        if (display != null) display.StartCoroutine(GemWhenShown(key, source, rarity, box, screen));
    }

    private static IEnumerator GemWhenShown(string key, Func<Actor> source, string rarity, Mock box, string mine)
    {
        for (float waited = 0; waited < 6f && screen == mine; waited += Time.deltaTime)
        {
            Actor actor = null;
            try { actor = source(); } catch (Exception) { }
            if (actor != null && actor.IsShown()) { MakeGem(key, actor, rarity, box); yield break; }
            yield return null;
        }
    }

    // remix 8.43: a copy of a card actor's gem for a rarity (its mesh, texture offset and tint), no collider, under `parent` on
    // `layer`, shown. Null when the actor has no such gem. The v2 screens' gems and the 8.14 lab's rarity buttons both come here.
    internal static GameObject CopyGem(Actor actor, string rarity, Transform parent, int layer, string name)
    {
        if (actor == null || !GemFields.TryGetValue(rarity == "FREE" ? "COMMON" : rarity, out var fields)) return null;
        GameObject mesh = fields[0]?.GetValue(actor) as GameObject;
        if (mesh == null) return null;
        GameObject copy = UnityEngine.Object.Instantiate(mesh, mesh.transform.position, mesh.transform.rotation);
        copy.name = name;
        foreach (var collider in copy.GetComponentsInChildren<Collider>(true)) UnityEngine.Object.DestroyImmediate(collider);
        copy.transform.SetParent(parent, true);
        ProfileFormKit.SetLayer(copy, layer);
        copy.SetActive(true);
        var offset = fields[1]?.GetValue(actor);
        var tint = fields[2]?.GetValue(actor);
        foreach (Renderer renderer in copy.GetComponentsInChildren<Renderer>(true))
        {
            renderer.enabled = true;
            if (renderer.sharedMaterial == null) continue;
            var material = new Material(renderer.sharedMaterial) { name = "SoloStone gem " + rarity };
            if (offset is Vector2 o) material.mainTextureOffset = o;
            if (tint is Color c && material.HasProperty("_tint")) material.SetColor("_tint", c);
            renderer.sharedMaterial = material;
        }
        return copy;
    }

    private static void MakeGem(string key, Actor actor, string rarity, Mock box)
    {
        GameObject copy = null;
        try
        {
            if (!GemFields.ContainsKey(rarity == "FREE" ? "COMMON" : rarity)) return;
            if (gems.TryGetValue(key, out GameObject old) && old != null) UnityEngine.Object.Destroy(old);
            copy = CopyGem(actor, rarity, root.transform, root.layer, "SoloStoneVisitGem" + key + " " + rarity);
            if (copy == null) { Log?.LogWarning(Tag + " gem " + key + ": the card has no " + rarity + " gem"); return; }
            gems[key] = copy;
            Place(copy, S(box), "inside", Z(-3), "gem " + key);
            Log?.LogInfo(Tag + " gem " + key + " " + rarity + " from " + actor.name);
        }
        catch (Exception error)
        {
            Log?.LogWarning(Tag + " gem " + key + " not made: " + error.Message);
            if (copy != null) UnityEngine.Object.Destroy(copy);
        }
    }

    // ---- The coin on a price ribbon: the icon of the bar's gold frame, at the ribbon's left end (every visit price is the
    // run's gold since 12/12). A sibling of the ribbon on its option (it moves and leaves with it), so measuring the ribbon is
    // not changed by it.

    private static readonly Dictionary<string, GameObject> coinSources = new Dictionary<string, GameObject>(StringComparer.Ordinal);
    private static readonly List<GameObject> coins = new List<GameObject>();

    // The coin: the icon of the client's counter for that currency (NativeCurrencyCounter), once it is made.
    private static GameObject CoinSource()
    {
        const string key = "gold";
        if (coinSources.TryGetValue(key, out GameObject had) && had != null) return had;
        GameObject icon = NativeCurrencyCounter.Icon(false);
        if (icon != null) { coinSources[key] = icon; Log?.LogInfo(Tag + " coin " + key + ": the client's counter's icon"); }
        return icon;
    }

    // `ribbon` is where the ribbon drew (screen pixels), `depth` its depth.
    internal static void CoinBeside(Transform option, GameObject ribbon, Rect drawn, Camera view, float depth)
    {
        try
        {
            if (option == null || ribbon == null || view == null || drawn.height <= 0) return;
            string name = "SoloStoneVisitCoin " + ribbon.GetInstanceID() + " gold";
            Transform had = option.Find(name);
            GameObject coin = had == null ? null : had.gameObject;
            if (coin == null)
            {
                GameObject source = CoinSource();
                if (source == null) return;
                coin = UnityEngine.Object.Instantiate(source, option);
                coin.name = name;
                ProfileFormKit.SetLayer(coin, ribbon.layer);
                coin.transform.rotation = NativeCurrencyCounter.Facing(false, view, true);
                coins.Add(coin);
            }
            coin.SetActive(true);
            float side = drawn.height * 1.25f;
            ScreenBox want = ScreenBox.FromCenter(drawn.xMin + side * 0.15f, drawn.center.y, side, side);
            ScreenBox got = NativeRunScreenKit.Of(NativeRunScreenKit.Drawn(view, coin));
            if (got.Empty) return;
            coin.transform.localScale *= Math.Min(want.W / got.W, want.H / got.H);
            got = NativeRunScreenKit.Of(NativeRunScreenKit.Drawn(view, coin));
            Vector3 at = view.WorldToScreenPoint(coin.transform.position);
            coin.transform.position = view.ScreenToWorldPoint(new Vector3(at.x + want.CenterX - got.CenterX, at.y + want.CenterY - got.CenterY, depth * 0.998f));
        }
        catch (Exception error) { Log?.LogWarning(Tag + " coin not placed: " + error.Message); }
    }

    internal static void HideCoins()
    {
        coins.RemoveAll(c => c == null);
        foreach (GameObject coin in coins) coin.SetActive(false);
    }

    // ---- The run screen's own pieces.

    // 8.15: tinting the play mat's materials turned its middle black (a live texture of the mat copied as a still), and
    // everything on it with it; the visit keeps the play mat as the client draws it. `key` and `colour` stay for the log.
    internal static void Backdrop(string key, Color colour) => layout.Add("backdrop " + key + " (the client's play mat, not tinted)");

    // The play mat's header goes while a visit is up (the visit has its own title); the deck panel goes away unless the
    // screen asks for the deck list (DeckPanel). Back goes only once the visit's own way out is checked (Guard).
    private static void PutAwayClient(AdventureDungeonCrawlDisplay on)
    {
        try
        {
            Component header = on.m_playMat == null ? null : HeaderField?.GetValue(on.m_playMat) as Component;
            if (header != null && header.gameObject.activeSelf)
            {
                if (headerLinePx <= 0) { camera = camera ?? NativeRunScreenKit.CameraOf(header); HeaderLinePx(header); }
                hiddenHeader = header.gameObject; hiddenHeader.SetActive(false);
            }
        }
        catch (Exception error) { warnings.Add("run screen pieces not put away: " + error.Message); }
    }

    // The deck panel (the client's deck list, on the right): shown where the screen wants the deck list, else moved away.
    internal static void DeckPanel(bool shown)
    {
        try
        {
            GameObject panel = display == null ? null : display.m_dungeonCrawlTray;
            if (panel == null) return;
            if (tray != panel.transform) { tray = panel.transform; trayHome = tray.localPosition; trayAway = false; }
            // The client may set its screen up again after a layout (a run resumed on a visit): the panel back where it
            // was is home again.
            if (trayAway && (tray.localPosition - trayAt).sqrMagnitude > 1e-4f) { trayHome = tray.localPosition; trayAway = false; }
            if (shown && trayAway) { tray.localPosition = trayHome; trayAway = false; }
            else if (!shown && !trayAway) { tray.position += camera.transform.up * 1000f; trayAt = tray.localPosition; trayAway = true; }
            if (shown)
            {
                Camera view = NativeRunScreenKit.CameraOf(panel.transform);
                ScreenBox drawn = view == null ? default : NativeRunScreenKit.Of(NativeRunScreenKit.Drawn(view, panel));
                layout.Add("deck panel " + drawn + " (the grid's deck column " + S(RunVisitLayout.Deck) + ")");
            }
        }
        catch (Exception error) { warnings.Add("deck panel not moved: " + error.Message); }
    }

    // The deck panel back where the client had it (a card bought flies into it).
    internal static void DeckPanelHome()
    {
        try { if (tray != null && trayAway) { tray.localPosition = trayHome; trayAway = false; } }
        catch (Exception) { }
    }

    private static void RestoreClient()
    {
        DeckPanelHome();
        try { if (hiddenBack != null) hiddenBack.SetActive(true); } catch (Exception) { }
        try { if (hiddenHeader != null) hiddenHeader.SetActive(true); } catch (Exception) { }
        hiddenBack = null; hiddenHeader = null;
    }

    // ---- The way out (8.15: a visit laid out before the client set its screen up showed nothing and had no way out).

    private static int guardRound;
    private static bool relaying;
    // How long the guard and the fallback wait for the client to finish what it is doing on the run screen.
    internal const float BusyCap = 8f;
    // The client stayed busy past BusyCap (its option intro never ended): the fallback does not wait for it again.
    internal static bool ClientStuck { get; private set; }

    // After a layout: once the client has drawn it, the visit's way out (Leave, or Continue on an event's result) must be
    // on screen and the first thing a click there hits. Then the client's Back goes (the visit has its own); else Back
    // stays, or comes back, so the screen always has a way out.
    // 8.17: the check waits while the client is busy on the run screen (ClientBusy: its option cards coming in behind its
    // own SelectedOptionClickBlocker, the screen still loading, a choice playing out); that is never a failure of ours.
    // `first`: the first layout of a visit is laid out once more (`relay`) when the client is done, then checked. A
    // layout that fails its check is laid out once more before deciding (8.17: Leave measured at x 12872 on the first
    // pass, the run screen still coming in); only a second failure calls `fail`.
    internal static void Guard(bool first, Action relay, Action<string> fail)
    {
        if (display == null) return;
        int me = ++guardRound;
        bool again = relaying;
        relaying = false;
        ClientStuck = false;
        try { display.StartCoroutine(Guarding(me, first, again, relay, fail)); }
        catch (Exception error) { Log?.LogWarning(Tag + " way out not checked (" + error.Message + "): the client's Back stays"); ShowBack(); fail?.Invoke("not checked: " + error.Message); }
    }

    private static IEnumerator Guarding(int me, bool first, bool again, Action relay, Action<string> fail)
    {
        float until = Time.realtimeSinceStartup + (first ? 1.0f : 0.6f);
        while (Time.realtimeSinceStartup < until) yield return null;
        string busy = null, said = null;
        float cap = Time.realtimeSinceStartup + BusyCap;
        while (me == guardRound && screen != null && (busy = ClientBusy()) != null && Time.realtimeSinceStartup < cap)
        {
            if (said != busy) { said = busy; Log?.LogInfo(Tag + " " + screen + " check waits: " + busy); }
            yield return null;
        }
        if (me != guardRound || screen == null) yield break;
        string broken = null;
        var step = RunVisitLayout.NextGuardStep(busy != null, true, first, relay != null, false, again);
        if (step == RunVisitLayout.GuardStep.FallBack)
        {
            // The client's own intro never ended (its blocker stays up, its cards hidden): nothing works on this screen.
            ClientStuck = true;
            broken = "the client stayed busy for " + BusyCap + " s (" + busy + ")";
        }
        else
        {
            if (step == RunVisitLayout.GuardStep.LayAgain && Relaid(me, relay)) yield break;   // the new layout checks itself
            string blocked;
            try { blocked = WayOutBlocked(); }
            catch (Exception error) { blocked = error.Message; }
            broken = blocked != null ? "no way out of ours (" + blocked + ")" : lastProblems;
            step = RunVisitLayout.NextGuardStep(false, false, false, relay != null, broken != null, again);
            if (step == RunVisitLayout.GuardStep.Pass)
            {
                HideBack();
                Log?.LogInfo(Tag + " " + screen + " way out checked: the visit's own");
                CoverReport();
                yield break;
            }
            if (step == RunVisitLayout.GuardStep.LayAgain)
            {
                Log?.LogWarning(Tag + " " + screen + " layout check failed (" + broken + "): laid out again before deciding");
                relaying = true;
                if (Relaid(me, relay)) yield break;
                relaying = false;
            }
        }
        ShowBack();
        Log?.LogWarning(Tag + " " + (screen ?? "visit") + " layout check failed: " + broken);
        fail?.Invoke(broken);
    }

    // True when `relay` laid the screen out again (a new guard took over).
    private static bool Relaid(int me, Action relay)
    {
        try { relay(); }
        catch (Exception error) { Log?.LogWarning(Tag + " " + screen + " not laid out again: " + error.Message); }
        return me != guardRound;
    }

    private static readonly System.Reflection.FieldInfo TransitionDone = AccessTools.Field(typeof(AdventureDungeonCrawlPlayMat), "m_subsceneTransitionComplete");

    // Null when the client is done with the run screen; else what it is still doing there. Its play mat raises its own
    // SelectedOptionClickBlocker when it enters SHOWING_OPTIONS and drops it once every option card has come in
    // (HandleOptionIntroAnimations); until then nothing on the screen can be clicked, by design.
    internal static string ClientBusy()
    {
        AdventureDungeonCrawlDisplay on = display != null ? display : AdventureDungeonCrawlDisplay.Get();
        AdventureDungeonCrawlPlayMat mat = on == null ? null : on.m_playMat;
        if (mat == null) return null;
        if (NativeRunRemixUI.Choosing) return "a choice is playing out";
        try { if (TransitionDone != null && TransitionDone.GetValue(mat) is bool done && !done) return "the run screen is still coming in"; }
        catch (Exception) { }
        try { if (mat.GetPlayMatState() == AdventureDungeonCrawlPlayMat.PlayMatState.TRANSITIONING_FROM_PREV_STATE) return "the play mat is between two offers"; }
        catch (Exception) { }
        GameObject blocker = mat.m_selectedOptionClickBlocker;
        if (blocker != null && blocker.activeInHierarchy) return "the option cards are still coming in (" + blocker.name + ")";
        return null;
    }

    // Null when the way out can be clicked; else why not.
    internal static string WayOutBlocked()
    {
        UIBButton exit = ButtonOf("Leave") ?? ButtonOf("Continue");
        if (exit == null) return "no Leave button";
        return Unclickable(exit, "Leave");
    }

    // Null when a click on the middle of `target` (a button) reaches it first; else why not.
    internal static string Unclickable(UIBButton target, string name)
    {
        Camera view = NativeRunScreenKit.CameraOf(target);
        if (view == null) return name + " has no camera";
        ScreenBox box = NativeRunScreenKit.Measure(target);
        return Unclickable(view, target.transform, box, name);
    }

    internal static string Unclickable(Camera view, Transform target, ScreenBox box, string name)
    {
        if (box.Empty) return name + " draws nothing";
        if (box.CenterX < 0 || box.CenterY < 0 || box.CenterX > Screen.width || box.CenterY > Screen.height) return name + " off the screen " + box;
        RaycastHit[] hits = Physics.RaycastAll(view.ScreenPointToRay(new Vector3(box.CenterX, box.CenterY, 0f)), view.farClipPlane, view.cullingMask);
        if (hits.Length == 0) return "nothing to click under " + name + " " + box;
        RaycastHit first = hits.OrderBy(h => h.distance).First();
        if (first.collider == null || !first.collider.transform.IsChildOf(target)) return name + " covered by " + (first.collider == null ? "?" : first.collider.name);
        return null;
    }

    // Live colliders left under our stage (none should be once Clear has run).
    internal static int StageColliders()
    {
        if (root == null || !root.activeInHierarchy) return 0;
        return root.GetComponentsInChildren<Collider>(false).Count(c => c != null && c.enabled);
    }

    // 8.16 and 8.17: the user saw the play mat black behind a visit. Once per visit (when its layout passes), the log names
    // what is drawn over the play mat's middle, nearest first, so the next log says what it is.
    private static string coverReported;

    private static void CoverReport()
    {
        try
        {
            AdventureDungeonCrawlPlayMat mat = display == null ? null : display.m_playMat;
            if (mat == null || camera == null) return;
            string visit = screen + "/" + Screen.width + "x" + Screen.height;
            if (coverReported == visit) return;
            coverReported = visit;
            Vector3 middle = camera.WorldToScreenPoint(mat.transform.position);
            var under = new List<KeyValuePair<float, string>>();
            foreach (Renderer r in UnityEngine.Object.FindObjectsOfType<Renderer>())
            {
                if (r == null || !r.enabled || !r.gameObject.activeInHierarchy || (camera.cullingMask & (1 << r.gameObject.layer)) == 0) continue;
                ScreenBox b = RendererBox(camera, r);
                if (b.Empty || middle.x < b.Left || middle.x > b.Right || middle.y < b.Bottom || middle.y > b.Top) continue;
                float z = camera.WorldToScreenPoint(r.bounds.center).z;
                string shader = r.sharedMaterial == null || r.sharedMaterial.shader == null ? "-" : r.sharedMaterial.shader.name;
                string ours = root != null && r.transform.IsChildOf(root.transform) ? " (ours)" : "";
                under.Add(new KeyValuePair<float, string>(z, r.name + ours + " z=" + z.ToString("0.0", System.Globalization.CultureInfo.InvariantCulture) + " " + b + " " + shader));
            }
            Log?.LogInfo(Tag + " " + screen + " drawn over the play mat's middle (" + (int)middle.x + "," + (int)middle.y + "), nearest first: "
                + string.Join(" | ", under.OrderBy(p => p.Key).Take(8).Select(p => p.Value)));
        }
        catch (Exception error) { Log?.LogInfo(Tag + " cover report failed: " + error.Message); }
    }

    private static void HideBack()
    {
        try
        {
            UIBButton back = display == null ? null : display.m_BackButton;
            if (back != null && back.gameObject.activeSelf) { hiddenBack = back.gameObject; hiddenBack.SetActive(false); }
        }
        catch (Exception) { }
    }

    private static void ShowBack()
    {
        try { if (hiddenBack != null) hiddenBack.SetActive(true); } catch (Exception) { }
        hiddenBack = null;
    }

    // ---- The run screen's inside: the box's frame panels (TheBox_Frame*) stand in front of the screen's sides; the visit is
    // laid out between them (8.16 at 21:9: Leave sat under TheBox_FrameOuterPanelR_mesh, the tabs left of the left panel).

    internal static Rect Interior(Camera view, out string from)
    {
        float w = Screen.width, h = Screen.height, left = 0, right = w, bottom = 0, top = h;
        var named = new List<string>();
        try
        {
            foreach (Renderer r in UnityEngine.Object.FindObjectsOfType<Renderer>())
            {
                if (r == null || !r.enabled || !r.gameObject.activeInHierarchy || !r.name.StartsWith("TheBox_Frame", StringComparison.Ordinal)
                    || (view.cullingMask & (1 << r.gameObject.layer)) == 0) continue;
                ScreenBox b = RendererBox(view, r);
                if (b.Empty) continue;
                bool tall = b.H > h * 0.5f, wide = b.W > w * 0.5f;
                if (tall && b.CenterX < w / 2 && b.Right > left && b.Right < w * 0.45f) { left = b.Right; named.Add(r.name + " " + b); }
                else if (tall && b.CenterX > w / 2 && b.Left < right && b.Left > w * 0.55f) { right = b.Left; named.Add(r.name + " " + b); }
                else if (wide && b.CenterY < h / 2 && b.Top > bottom && b.Top < h * 0.45f) { bottom = b.Top; named.Add(r.name + " " + b); }
                else if (wide && b.CenterY > h / 2 && b.Bottom < top && b.Bottom > h * 0.55f) { top = b.Bottom; named.Add(r.name + " " + b); }
            }
        }
        catch (Exception error) { named.Add("panels not read: " + error.Message); }
        from = named.Count == 0 ? "no frame panel: the whole screen" : string.Join(", ", named.Distinct());
        return new Rect(left, bottom, Math.Max(1f, right - left), Math.Max(1f, top - bottom));
    }

    // ---- The deck list's rows (the client's deck panel): clickable, lit or greyed by the screen.

    internal enum RowState { Plain, Lit, Grey }

    private static readonly Dictionary<DeckTrayDeckTileVisual, UIEvent.Handler> rowHandlers = new Dictionary<DeckTrayDeckTileVisual, UIEvent.Handler>();
    // Every row this visit lit, greyed or listened to (8.17: a lit row stayed lit after the visit; only rows with a click
    // of ours were put back).
    private static readonly HashSet<DeckTrayDeckTileVisual> rowsTouched = new HashSet<DeckTrayDeckTileVisual>();
    private static string rowsLogged;

    // Each row of the deck list: `state` says how it looks (Lit: it can be chosen; Grey: it cannot, the reason in the
    // balloon on mouse-over), `press` what a click does (null: nothing of ours).
    internal static int DeckRows(Func<string, RowState> state, Action<string> press, Func<string, string> why)
    {
        try { return DeckRowsOn(display, state, press, screen); }
        catch (Exception error) { warnings.Add("deck rows not set: " + error.Message); return 0; }
    }

    // remix 8.43: the same rows on any run screen (the 8.14 visits too, NativeRunDeckPick): `on` is the run screen, `what` names
    // the screen in the log. Throws what goes wrong (the caller says where).
    internal static int DeckRowsOn(AdventureDungeonCrawlDisplay on, Func<string, RowState> state, Action<string> press, string what)
    {
        int count = 0;
        var looks = new List<string>();
        {
            if (on?.m_dungeonCrawlDeckTray == null) return 0;
            foreach (var gone in rowHandlers.Keys.Where(k => k == null).ToList()) rowHandlers.Remove(gone);
            foreach (DeckTrayDeckTileVisual row in on.m_dungeonCrawlDeckTray.GetComponentsInChildren<DeckTrayDeckTileVisual>(true))
            {
                if (row == null) continue;
                string card = row.GetCardID();
                RowState look = state == null || string.IsNullOrEmpty(card) ? RowState.Plain : state(card);
                if (rowHandlers.TryGetValue(row, out UIEvent.Handler had)) { row.RemoveEventListener(UIEventType.RELEASE, had); rowHandlers.Remove(row); }
                if (press != null && look != RowState.Grey && !string.IsNullOrEmpty(card))
                {
                    UIEvent.Handler handler = e => { NativeRunOfferButtons.Click(); press(card); };
                    row.AddEventListener(UIEventType.RELEASE, handler);
                    rowHandlers[row] = handler;
                }
                CollectionDeckTileActor tile = row.GetActor();
                if (tile != null) tile.SetGhosted(look == RowState.Grey ? CollectionDeckTileActor.GhostedState.RED : CollectionDeckTileActor.GhostedState.NONE);
                row.SetHighlight(look == RowState.Lit);
                rowsTouched.Add(row);
                looks.Add((look == RowState.Lit ? "+" : look == RowState.Grey ? "-" : "") + card);
                count++;
            }
            string line = string.Join(" ", looks) + (press == null ? " (no click)" : "");
            if (line != rowsLogged) { rowsLogged = line; Log?.LogInfo(Tag + " " + what + " deck rows (+ lit, - grey): " + line); }
        }
        return count;
    }

    internal static void ResetDeckRows()
    {
        try
        {
            foreach (var pair in rowHandlers) if (pair.Key != null) pair.Key.RemoveEventListener(UIEventType.RELEASE, pair.Value);
            foreach (DeckTrayDeckTileVisual row in rowsTouched)
            {
                if (row == null) continue;
                row.GetActor()?.SetGhosted(CollectionDeckTileActor.GhostedState.NONE);
                row.SetHighlight(false);
            }
            if (rowsTouched.Count > 0) Log?.LogInfo(Tag + " deck rows put back (" + rowsTouched.Count + ")");
        }
        catch (Exception) { }
        rowHandlers.Clear();
        rowsTouched.Clear();
        rowsLogged = null;
    }

    // ---- Mouse-over: which of the given screen boxes the mouse is on (-1: none). The balloons follow it (Hover).

    internal static int Under(IList<ScreenBox> targets)
    {
        Vector3 mouse = Input.mousePosition;
        for (int i = 0; i < targets.Count; i++)
            if (!targets[i].Empty && mouse.x >= targets[i].Left && mouse.x <= targets[i].Right && mouse.y >= targets[i].Bottom && mouse.y <= targets[i].Top) return i;
        return -1;
    }

    private static Coroutine hover;

    // Every frame while the screen is up: `onHover` with the index of the box under the mouse (-1 none), when it changes.
    internal static void Hover(IList<ScreenBox> targets, Action<int> onHover)
    {
        if (display == null) return;
        try { if (hover != null) display.StopCoroutine(hover); } catch (Exception) { }
        string mine = screen;
        hover = display.StartCoroutine(Follow(targets.ToList(), onHover, mine));
    }

    private static IEnumerator Follow(List<ScreenBox> targets, Action<int> onHover, string mine)
    {
        int last = -2;
        while (screen == mine && display != null)
        {
            int now = Under(targets);
            if (now != last)
            {
                last = now;
                try { onHover(now); }
                catch (Exception error) { Log?.LogWarning(Tag + " balloon failed: " + error.Message); yield break; }
            }
            yield return null;
        }
    }
}
