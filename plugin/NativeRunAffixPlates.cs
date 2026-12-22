using System;
using System.Collections.Generic;
using System.Linq;
using BepInEx.Logging;
using HarmonyLib;
using UnityEngine;

// remix.8.4: the run affixes' names on plates of their own on the client's run screens (offer cards, the deck list's big
// card, rewards). Each plate is a flat elongated hexagon drawn in code in the affix tier's colours (NativeAffixHex), with
// the white outlined text of the client's own minion-type plate (NativeRacePlate, the same copy the run offers' archetype
// ribbons use; its curled banner is replaced by the hexagon). RunAffixPlates holds the client-free rules (shape, rows,
// tier colours). Nothing is shipped. Not live-tested.
//
// - Which cards: any card actor whose text is built while the run screen is up (NativeRunRemixUI.OnRunScreen), and from
//   remix 8.12 any card actor of a match (its entity's: the hand, the big card on hover, the history's, the boss's too),
//   whose card holds affixes (CardDefOverrides.PlatesFor(actor, card): the boss's table for the opponent's cards, none
//   for a copy that plays the plain card). Such an actor's text leaves the names out (CardDefOverrides.Plating). Board
//   minions have no text box, so nothing there. Anywhere this fails (no template yet, a card that could not be measured,
//   an error) the names stay coloured text at the start of the card text.
// - The template: the plate text is taken from a minion card (spells and weapons have no plate), the first minion card
//   whose text is built on the run screen or the best offered one (NativeRunRemixUI). Until a minion card has shown, the
//   names stay text.
// - Where: the row's top under the rarity gem, at the top of the card's text box; all the plates side by side in one row,
//   centred, each as wide as its own name, all as tall, as large as the box's width allows (RunAffixPlates.FitRow, on the
//   names' measured widths); the client's text box gives up the row's height at its top, so the card text sits below.
//   Names never below MinText of the client's plate text: the longest are shortened with an ellipsis when the row is too
//   tight; a second row only when that would leave too little of a name (logged as a wrap).
// - How: the plates hang under the card's actor (they hide, move and leave with it), turned as the plate on the card is.
//   On the run screens they are placed every frame (AffixPlateSet). In a match the card is fanned, tilted, dragged and
//   zoomed, so it is measured once turned to face the camera for that moment (in the same frame, before it is drawn, then
//   turned back), and the plates then stay where they were put on it, however it moves. The hexagon is drawn with a copy
//   of the client plate's own material (its shader and render queue) and its text keeps its own, so they draw as the
//   card's own plate does, over any frame (8.6's plates, drawn at a fixed order outside the card, did not show on
//   Signature cards).
// - A long card text: the client shrinks it to fit the box the plates leave. When it would keep less than
//   RunAffixPlates.Keep of its size, the plates get smaller first (RunAffixPlates.Squeeze), down to names at SqueezedText.
// Tweak here.
internal static class NativeRunAffixPlates
{
    // Gap above the first row and below the last, in card heights; how far toward the camera the plates sit, in plate
    // heights. Their size: RunAffixPlates.FitRow.
    internal const float TopGap = 0.004f, BottomGap = 0.008f, Lift = 0.1f;
    // The most of the text box the plates may take from it (the card text gets smaller to fit what is left).
    internal const float MaxTake = 0.65f;

    private static ManualLogSource log;
    private static bool broken, rebuilding;
    private static readonly Dictionary<int, AffixPlateSet> sets = new Dictionary<int, AffixPlateSet>();
    // (actor, card) pairs whose plates could not be placed: that card's names stay text on that actor.
    private static readonly HashSet<string> textOnly = new HashSet<string>(StringComparer.Ordinal);

    internal static readonly System.Reflection.FieldInfo PowersText = AccessTools.Field(typeof(Actor), "m_powersTextMesh");
    internal static readonly System.Reflection.FieldInfo RarityGem = AccessTools.Field(typeof(Actor), "m_rarityGemMesh");

    internal static void Install(Harmony harmony, ManualLogSource logger)
    {
        log = logger;
        NativeRacePlate.Log = logger;
        try
        {
            if (PowersText == null) throw new MissingFieldException("Actor", "m_powersTextMesh");
            if (ProfileFormKit.TextType == null) throw new TypeLoadException("UberText");
            harmony.Patch(AccessTools.Method(typeof(Actor), "UpdatePowersText", Type.EmptyTypes) ?? throw new MissingMethodException("Actor", "UpdatePowersText"),
                postfix: new HarmonyMethod(typeof(NativeRunAffixPlates), nameof(AfterPowersText)));
            CardDefOverrides.Plating = CanPlate;
            log.LogInfo("RUN_AFFIX_PLATES hooks installed");
        }
        catch (Exception error)
        {
            CardDefOverrides.Plating = null;
            log.LogWarning("RUN_AFFIX_PLATES unavailable (affix names stay text): " + error.Message);
        }
    }

    // Whether this actor shows the card's affixes on plates: it shows this card on the run screen (no entity) or in a match
    // (an entity's), it has a text box, the card holds affixes for it, a minion-type plate is at hand to copy, and its
    // plates have not failed on this actor. Must never throw into the client's text build.
    internal static bool CanPlate(Actor actor, string cardId)
    {
        try
        {
            if (broken || actor == null || string.IsNullOrEmpty(cardId) || actor.GetEntityDef()?.GetCardId() != cardId) return false;
            if (actor.GetEntity() == null ? !NativeRunRemixUI.OnRunScreen : !InMatch) return false;
            if (textOnly.Contains(Key(actor, cardId))) return false;
            if (!(PowersText.GetValue(actor) is Component)) return false;
            if (CardDefOverrides.PlatesFor(actor, cardId).Count == 0) return false;
            return NativeRacePlate.Ready;
        }
        catch (Exception) { return false; }
    }

    internal static bool InMatch
    {
        get
        {
            try { return GameState.Get() != null; }
            catch (Exception) { return false; }
        }
    }

    private static string Key(Actor actor, string cardId) => actor.GetInstanceID() + "/" + cardId;

    // Actor.UpdatePowersText, postfix: the actor's plates as its card now stands (shown, changed or put away).
    private static void AfterPowersText(Actor __instance)
    {
        if (__instance == null || (sets.Count == 0 && CardDefOverrides.Plating == null)) return;
        try
        {
            // No plate to copy yet: a minion card on the run screen, or in a match, gives one. If this card wants plates, its
            // text was just built with the names in it; built again without them.
            if (!rebuilding && !broken && !NativeRacePlate.Ready && (NativeRunRemixUI.OnRunScreen || __instance.GetEntity() != null && InMatch)
                && NativeRacePlate.Offer(__instance)
                && CanPlate(__instance, __instance.GetEntityDef()?.GetCardId()))
            {
                rebuilding = true;
                try { __instance.UpdatePowersText(); }
                finally { rebuilding = false; }
                return;
            }
            Sync(__instance);
        }
        catch (Exception error) { Fail(error); }
    }

    private static void Sync(Actor actor)
    {
        int id = actor.GetInstanceID();
        sets.TryGetValue(id, out AffixPlateSet set);
        string card = actor.GetEntityDef()?.GetCardId();
        if (!CanPlate(actor, card))
        {
            if (set != null) set.Hide();
            return;
        }
        if (set == null)
        {
            var root = new GameObject("SoloStoneAffixPlates");
            root.transform.SetParent(actor.transform, false);
            set = root.AddComponent<AffixPlateSet>();
            sets[id] = set;
        }
        set.Show(actor, card, CardDefOverrides.PlatesFor(actor, card));
    }

    // Plates that broke stay off for the session: every card gets its names back as text.
    internal static void Fail(Exception error)
    {
        if (broken) return;
        broken = true;
        log?.LogWarning("RUN_AFFIX_PLATES off for the session (affix names stay text): " + error);
        var actors = new List<Actor>();
        foreach (var set in sets.Values.ToList())
        {
            if (set == null) continue;
            Actor actor = set.Actor;
            try { set.Hide(); UnityEngine.Object.Destroy(set.gameObject); } catch (Exception) { }
            if (actor != null) actors.Add(actor);
        }
        sets.Clear();
        foreach (Actor actor in actors)
            try { actor.UpdatePowersText(); } catch (Exception) { }
    }

    // A card whose plates could not be placed on this actor: hidden, and its text built again with the names in it.
    internal static void TextOnly(AffixPlateSet set, string cardId, string why)
    {
        Actor actor = set.Actor;
        set.Hide();
        if (actor == null || string.IsNullOrEmpty(cardId)) return;
        textOnly.Add(Key(actor, cardId));
        log?.LogWarning("RUN_AFFIX_PLATES " + cardId + " back to text on this card: " + why);
        try { actor.UpdatePowersText(); } catch (Exception) { }
    }

    internal static void Forget(AffixPlateSet set)
    {
        foreach (var pair in sets.Where(p => p.Value == set || p.Value == null).ToList()) sets.Remove(pair.Key);
    }

    internal static void Info(string text) => log?.LogInfo(text);
    internal static void Warn(string text) => log?.LogWarning(text);
}

// One card actor's plates: hexagons with the client's plate text (NativeAffixHex), placed every frame under its rarity gem.
internal sealed class AffixPlateSet : MonoBehaviour
{
    private sealed class Plate
    {
        internal string Name, Tier;
        // What the plate shows: the name, or the name shortened to fit (RunAffixPlates.Shorten).
        internal string Label;
        // The name's size against the client's own plate text, and its height on screen.
        internal float TextSize, TextPixels;
        internal GameObject Copy;
        internal Component Text;
        // The name's place and size on the plate as the client lays it out; the fit and the move that centre it there.
        internal Vector3 TextScale, TextPosition;
    }

    internal Actor Actor { get; private set; }
    private Component powers;
    private string card;
    private readonly List<Plate> plates = new List<Plate>();
    private bool measured, shown;
    // A match's card (an entity's): measured once facing the camera, then left where it was put (LateUpdate).
    private bool match;
    private int measureTries, madeFrom = -1;
    // Measured against the card (fractions of its rect on screen), so they hold however the card moves or scales.
    private float boxLeft, boxRight, top, plateShare, size = 1f, textSize = 1f;
    private List<RunAffixPlates.Place> places = new List<RunAffixPlates.Place>();
    // The client's text box as it was before the plates took its top.
    private bool boxTaken;
    private float boxHeight, takenHeight;
    private Vector3 boxPosition, takenPosition;
    // The card text's line height as the client laid it out with the whole box and with the plates' share taken (for the
    // log; 0 unknown).
    private float lineFull, lineTaken;
    private string squeezed;

    private static readonly System.Reflection.PropertyInfo TextHeight = ProfileFormKit.TextType == null ? null : AccessTools.Property(ProfileFormKit.TextType, "Height");
    private static readonly System.Reflection.FieldInfo LineCount = ProfileFormKit.TextType == null ? null : AccessTools.Field(ProfileFormKit.TextType, "m_LineCount");
    private static readonly System.Reflection.FieldInfo CardMesh = AccessTools.Field(typeof(Actor), "m_cardMesh");

    internal void Show(Actor actor, string cardId, List<KeyValuePair<string, string>> names)
    {
        var text = NativeRunAffixPlates.PowersText.GetValue(actor) as Component;
        if (text == null || names.Count == 0) { Hide(); return; }
        // The client builds a card's text again and again (in a match at every change of its numbers): the plates stay as
        // measured unless something they depend on changed.
        bool changed = !measured || !shown || card != cardId || madeFrom != NativeRacePlate.Version || !BoxAsTaken();
        if (Actor != actor || powers != text) { GiveBoxBack(); Actor = actor; powers = text; changed = true; }
        match = actor.GetEntity() != null;
        card = cardId;
        // A new template (a better source): every copy is made again from it.
        if (madeFrom != NativeRacePlate.Version)
        {
            foreach (Plate plate in plates) Drop(plate);
            plates.Clear();
            madeFrom = NativeRacePlate.Version;
        }
        for (int i = 0; i < names.Count; i++)
        {
            if (i >= plates.Count) plates.Add(new Plate());
            Plate plate = plates[i];
            string tier = names[i].Value ?? "common";
            if (plate.Copy == null || plate.Tier != tier)
            {
                Drop(plate);
                plate.Copy = NativeRacePlate.Make(transform, "SoloStoneAffixPlate " + tier, null, Color.white);
                NativeAffixHex.Dress(plate.Copy, tier, RunAffixPlates.Width(3f));
                plate.Text = NativeRacePlate.Text(plate.Copy) ?? throw new InvalidOperationException("the plate copy has no text");
                // One line, at the size given here (FitNames): no wrap, no shrink of its own.
                ProfileFormKit.SingleLine(plate.Text);
                plate.TextScale = plate.Text.transform.localScale;
                plate.TextPosition = plate.Text.transform.localPosition;
                plate.Tier = tier;
                plate.Name = null;
            }
            if (plate.Name != names[i].Key) { plate.Name = plate.Label = names[i].Key; ProfileFormKit.SetText(plate.Text, plate.Label); changed = true; }
        }
        for (int i = plates.Count - 1; i >= names.Count; i--) { Drop(plates[i]); plates.RemoveAt(i); changed = true; }
        if (!changed) return;
        measured = false;
        measureTries = 0;
        shown = true;
        gameObject.SetActive(true);
        Visible(false);
    }

    internal void Hide()
    {
        shown = false;
        GiveBoxBack();
        Visible(false);
    }

    private void Visible(bool on)
    {
        foreach (Plate plate in plates)
            if (plate.Copy != null && plate.Copy.activeSelf != on) plate.Copy.SetActive(on);
    }

    private void LateUpdate()
    {
        try
        {
            if (Actor == null) { Destroy(gameObject); return; }
            if (!shown) return;
            Camera camera;
            if (powers == null || !Actor.IsShown() || !powers.gameObject.activeInHierarchy || !(match ? NativeRunAffixPlates.InMatch : NativeRunRemixUI.OnRunScreen)
                || Actor.GetEntityDef()?.GetCardId() != card || (camera = CameraUtils.FindFirstByLayerMask(1 << Actor.gameObject.layer)) == null)
            {
                Visible(false);
                return;
            }
            if (madeFrom != NativeRacePlate.Version)
            {
                GiveBoxBack();
                Show(Actor, card, CardDefOverrides.PlatesFor(Actor, card));
                if (!shown) return;
            }
            if (match)
            {
                // Measured once, facing the camera; then the plates hang on the card as they were put, wherever it goes.
                if (!measured && !Tried(MeasureUpright(camera))) { Visible(false); return; }
                Visible(true);
                return;
            }
            Collider collider = Actor.GetCollider();
            if (collider == null) { Visible(false); return; }
            Rect cardRect = DeckLayout.ColliderRect(collider, camera);
            if (cardRect.height < 40) { Visible(false); return; }
            if (!measured && !Tried(Measure(camera, cardRect))) { Visible(false); return; }
            Place(camera, cardRect);
        }
        catch (Exception error)
        {
            Visible(false);
            NativeRunAffixPlates.Fail(error);
        }
    }

    // A card that could not be measured for two seconds of tries gets its names back as text (on this actor).
    private bool Tried(bool measuredNow)
    {
        if (measuredNow) return true;
        if (++measureTries > 120) NativeRunAffixPlates.TextOnly(this, card, (match ? "a match's card" : "a run screen's card") + " not measured in 120 tries");
        return false;
    }

    // A match's card, measured facing the camera: turned (about its middle) so its face looks straight at the camera, the
    // right way up, measured and placed like a run screen's card, then turned back, all in this frame before it is drawn.
    // The plates hang under the card, so they turn back with it. False while there is no card box to measure by.
    private bool MeasureUpright(Camera camera)
    {
        if (!CardBox(out Bounds local, out Transform at)) return false;
        Transform node = Actor.transform;
        Vector3 position = node.localPosition;
        Quaternion rotation = node.localRotation;
        try
        {
            if (!FaceCamera(camera, local, at)) return false;
            Rect cardRect = DeckLayout.Project(local, camera, at);
            if (cardRect.height < 40) return false;
            return Measure(camera, cardRect);
        }
        finally
        {
            node.localPosition = position;
            node.localRotation = rotation;
        }
    }

    // The card's own flat box: its card mesh, or else its box collider; its local bounds and the transform they are in.
    private bool CardBox(out Bounds local, out Transform at)
    {
        local = default;
        at = null;
        object mesh = CardMesh?.GetValue(Actor);
        GameObject node = mesh as GameObject ?? (mesh as Component)?.gameObject;
        MeshFilter filter = node == null ? null : node.GetComponent<MeshFilter>();
        if (filter != null && filter.sharedMesh != null && Flat(filter.sharedMesh.bounds, filter.transform))
        {
            local = filter.sharedMesh.bounds;
            at = filter.transform;
            return true;
        }
        if (Actor.GetCollider() is BoxCollider box && Flat(new Bounds(box.center, box.size), box.transform))
        {
            local = new Bounds(box.center, box.size);
            at = box.transform;
            return true;
        }
        return false;
    }

    // A box's three edges as drawn (world vectors), shortest first.
    private static Vector3[] Edges(Bounds local, Transform at)
    {
        var edges = new Vector3[3];
        for (int a = 0; a < 3; a++)
        {
            Vector3 axis = Vector3.zero;
            axis[a] = local.size[a];
            edges[a] = at.TransformVector(axis);
        }
        return edges.OrderBy(e => e.sqrMagnitude).ToArray();
    }

    // A card's box: thin against its face, taller than wide.
    private static bool Flat(Bounds local, Transform at)
    {
        Vector3[] edges = Edges(local, at);
        return edges[1].sqrMagnitude > 0 && edges[0].magnitude < 0.5f * edges[1].magnitude;
    }

    // Turns the actor about the box's middle so the box's face looks at the camera, its long edge up on the screen. The
    // side that faced the camera keeps facing it.
    private bool FaceCamera(Camera camera, Bounds local, Transform at)
    {
        Vector3[] edges = Edges(local, at);
        Vector3 middle = at.TransformPoint(local.center);
        Vector3 toCamera = camera.orthographic ? -camera.transform.forward : camera.transform.position - middle;
        if (toCamera.sqrMagnitude < 1e-8f) return false;
        toCamera.Normalize();
        Vector3 face = edges[0].normalized, up = edges[2].normalized;
        if (Vector3.Dot(face, toCamera) < 0) face = -face;
        if (Vector3.Dot(up, camera.transform.up) < 0) up = -up;
        Vector3 screenUp = camera.transform.up - toCamera * Vector3.Dot(camera.transform.up, toCamera);
        if (screenUp.sqrMagnitude < 1e-8f) return false;
        Quaternion turn = Quaternion.LookRotation(toCamera, screenUp) * Quaternion.Inverse(Quaternion.LookRotation(face, up));
        Transform node = Actor.transform;
        node.position = middle + turn * (node.position - middle);
        node.rotation = turn * node.rotation;
        return true;
    }

    // Sizes against the card on screen, once per card shown: the text box and the gem, the plate's size, the rows; then the
    // text box gives up the rows' height (the plates smaller first when that would shrink a long card text too much).
    private bool Measure(Camera camera, Rect cardRect)
    {
        if (plates.Count == 0) return false;
        GiveBoxBack();
        float ch = cardRect.height;
        Bounds? boxBounds = ProfileFormKit.RectBounds(powers);
        Rect? box = boxBounds == null ? null : ProfileFormKit.ScreenRect(boxBounds.Value, camera);
        if (box == null || box.Value.width <= 1 || box.Value.height <= 1) return false;
        float boxTop = box.Value.yMax;
        Rect? gem = GemRect(camera);
        if (gem != null && gem.Value.yMin < boxTop && gem.Value.yMin > box.Value.yMin) boxTop = gem.Value.yMin;
        boxLeft = (box.Value.xMin - cardRect.xMin) / cardRect.width;
        boxRight = (box.Value.xMax - cardRect.xMin) / cardRect.width;
        top = (boxTop - cardRect.yMin) / ch - NativeRunAffixPlates.TopGap;

        // Each name at the client's own text size, on a plate at the client plate's size: the plate's height on screen, and
        // each name's width and height, for the row's fit.
        float depth = camera.WorldToScreenPoint(powers.transform.position).z;
        ProfileFormKit.SetLayer(gameObject, Actor.gameObject.layer);
        float full = 0, textH = 0;
        var nameW = new float[plates.Count];
        for (int i = 0; i < plates.Count; i++)
        {
            Plate plate = plates[i];
            if (plate.Label != plate.Name) { plate.Label = plate.Name; ProfileFormKit.SetText(plate.Text, plate.Label); }
            plate.Text.transform.localScale = plate.TextScale;
            plate.Text.transform.localPosition = plate.TextPosition;
            plate.Copy.SetActive(true);
            Pose(plate, camera, box.Value.center.x, box.Value.center.y, depth, 1f, Vector3.zero);
            if (full <= 0)
            {
                Rect? drawn = NativeRacePlate.ScreenRect(plate.Copy, camera);
                if (drawn == null || drawn.Value.height <= 0.5f) return false;
                full = drawn.Value.height;
            }
            Rect? name = Screen(ProfileFormKit.RenderedBounds(plate.Text, drawnOnly: true), camera);
            if (name == null) return false;
            nameW[i] = name.Value.width;
            textH = Mathf.Max(textH, name.Value.height);
        }
        float rowPixels = (boxRight - boxLeft) * cardRect.width;
        var fullW = (float[])nameW.Clone();
        // The card text's line height with the whole box: what the plates' take may cost it (Squeeze).
        lineFull = LinePixels(camera);
        lineTaken = 0;
        squeezed = null;
        float max = RunAffixPlates.MaxSize, floor = RunAffixPlates.MinText, firstSize = 0, firstKept = 1;
        RunAffixPlates.RowFit fit = default;
        var widths = new List<float>();
        float plateH = 0;
        for (int squeeze = 0; ; squeeze++)
        {
            for (int i = 0; i < plates.Count; i++)
            {
                if (plates[i].Label != plates[i].Name) { plates[i].Label = plates[i].Name; ProfileFormKit.SetText(plates[i].Text, plates[i].Label); }
                nameW[i] = fullW[i];
            }
            // One row on the names' real widths (RunAffixPlates.FitRow). When the names would go below their least size,
            // the longest are cut to the cap (measured again: a cut name is a little narrower than its share) and the row
            // fitted again.
            for (int pass = 0; pass < 4; pass++)
            {
                fit = RunAffixPlates.FitRow(nameW.Select(w => w / full).ToList(), textH / full, rowPixels / full, max, floor: floor);
                if (!fit.Shorten) break;
                bool cut = false;
                for (int i = 0; i < plates.Count; i++)
                {
                    Plate plate = plates[i];
                    for (int tries = 0; tries < 12 && nameW[i] / full > fit.Cap + 1e-4f; tries++)
                    {
                        string shorter = RunAffixPlates.Shorten(plate.Label, fit.Cap * full / nameW[i]);
                        if (shorter == null) break;
                        plate.Label = shorter;
                        ProfileFormKit.SetText(plate.Text, plate.Label);
                        Rect? name = Screen(ProfileFormKit.RenderedBounds(plate.Text, drawnOnly: true), camera);
                        if (name == null) return false;
                        nameW[i] = name.Value.width;
                        cut = true;
                    }
                }
                if (!cut) break;
            }
            size = fit.Size;
            textSize = fit.Text;
            plateH = full * size;
            plateShare = plateH / ch;
            // Each plate as wide as its name at the row's text size, the padding and the points.
            widths.Clear();
            for (int i = 0; i < plates.Count; i++)
            {
                float width = RunAffixPlates.Width(nameW[i] / full * fit.Text / size);
                NativeAffixHex.Stretch(plates[i].Copy, width);
                widths.Add(width);
            }
            places = RunAffixPlates.Layout(widths, rowPixels / plateH * 1.0005f);
            TakeBox(camera, box.Value, cardRect, plateH);
            // What the take left the card text (the client shrinks a text that no longer fits): too little, and the plates
            // get smaller first.
            lineTaken = lineFull > 0 ? LinePixels(camera) : 0;
            float kept = lineFull > 0 && lineTaken > 0 ? lineTaken / lineFull : 1f;
            if (squeeze == 0) { firstSize = size; firstKept = kept; }
            float next = squeeze < 6 ? RunAffixPlates.Squeeze(kept, size, textH / full) : float.NaN;
            if (float.IsNaN(next))
            {
                if (squeeze > 0 || kept < RunAffixPlates.Keep)
                    squeezed = "card text " + firstKept.ToString("0.00") + " -> " + kept.ToString("0.00") + " of its size, plates " + firstSize.ToString("0.00")
                        + " -> " + size.ToString("0.00") + " of the client plate, names " + textSize.ToString("0.00") + " (" + squeeze + " step(s))";
                break;
            }
            GiveBoxBack();
            max = next;
            floor = RunAffixPlates.SqueezedText;
        }
        var shortened = new List<string>();
        for (int i = 0; i < plates.Count; i++)
            if (plates[i].Label != plates[i].Name) shortened.Add("'" + plates[i].Name + "' as '" + plates[i].Label + "'");
        int rows = places.Max(p => p.Row) + 1;
        if (rows > 1)
            NativeRunAffixPlates.Warn("RUN_AFFIX_PLATES wrap " + card + ": " + plates.Count + " plates in " + rows + " rows; in one row the names would be cut "
                + "below " + RunAffixPlates.MinLabel + " text heights at " + floor.ToString("0.00") + " of the client's text");
        if (shortened.Count > 0) NativeRunAffixPlates.Info("RUN_AFFIX_PLATES shortened " + card + ": " + string.Join(", ", shortened));
        if (squeezed != null) NativeRunAffixPlates.Info("RUN_AFFIX_PLATES squeeze " + card + ": " + squeezed);
        Place(camera, cardRect);
        FitNames(camera, box.Value);
        measured = true;
        NativeRunAffixPlates.Info("RUN_AFFIX_PLATES " + card + ": " + string.Join(", ", plates.Select((p, i) => "'" + p.Label + "' (" + p.Tier + ", row "
            + places[i].Row + ", " + (widths[i] * plateH * places[i].Scale).ToString("0") + "px wide)")) + "; " + rows + " row(s), "
            + (plateH).ToString("0") + "px tall (size " + size.ToString("0.00") + " of the client plate), names " + textSize.ToString("0.00")
            + " of the client text (" + (textH * textSize).ToString("0") + "px) on a " + ch.ToString("0") + "px card; text box " + rowPixels.ToString("0")
            + "px, row " + places.Where(p => p.Row == 0).Sum(p => p.Width * plateH).ToString("0") + "px + gaps; client plate " + full.ToString("0")
            + "px, client text " + textH.ToString("0") + "px; card text line " + lineFull.ToString("0.0") + "px, " + lineTaken.ToString("0.0")
            + "px under the plates; " + (match ? "match card (measured facing the camera)" : "run screen card") + "; queues plate " + Queues(plates[0].Copy, text: false) + " name "
            + Queues(plates[0].Copy, text: true) + " card text " + Queues(powers.gameObject, text: true) + "; premium " + Actor.GetPremium());
        return true;
    }

    // Each name at the row's text size (RunAffixPlates.FitRow: the same for every plate on the card, so the row reads as
    // one) and centred on its plate, both ways: across by the drawn letters, up and down by the text's own line box. A name
    // past its plate and a plate past the card's text box are logged.
    private void FitNames(Camera camera, Rect box)
    {
        var overflows = new List<string>();
        for (int i = 0; i < plates.Count; i++)
        {
            Plate plate = plates[i];
            Transform text = plate.Text.transform;
            // The plate is drawn at `size` of the client's plate (times its place's scale), its text with it: the text's own
            // scale brings it to textSize of the client's text.
            text.localScale = plate.TextScale * (textSize / size);
            text.localPosition = plate.TextPosition;
            Rect? frame = NativeRacePlate.ScreenRect(plate.Copy, camera);
            Rect? drawn = Screen(ProfileFormKit.RenderedBounds(plate.Text, drawnOnly: true), camera);
            if (frame == null || drawn == null) { overflows.Add("'" + plate.Label + "' not measured"); continue; }
            plate.TextSize = textSize * (i < places.Count ? places[i].Scale : 1f);
            plate.TextPixels = drawn.Value.height;
            Rect? line = Screen(ProfileFormKit.RectBounds(plate.Text), camera);
            float lineMiddle = line != null && line.Value.height < frame.Value.height * 2 ? line.Value.center.y : drawn.Value.center.y;
            Vector2 move = new Vector2(frame.Value.center.x - drawn.Value.center.x, frame.Value.center.y - lineMiddle);
            Vector3 at = camera.WorldToScreenPoint(text.position);
            Vector3 world = camera.ScreenToWorldPoint(at + (Vector3)move) - text.position;
            text.localPosition = plate.TextPosition + (text.parent == null ? world : text.parent.InverseTransformVector(world));
            drawn = Screen(ProfileFormKit.RenderedBounds(plate.Text, drawnOnly: true), camera) ?? drawn;
            if (!Inside(drawn.Value, frame.Value, 1f))
                overflows.Add("'" + plate.Label + "' text " + Size(drawn.Value) + " on a " + Size(frame.Value) + " plate (text " + plate.TextSize.ToString("0.00") + ")");
            if (!Inside(frame.Value, box, Mathf.Max(2f, box.height * 0.03f)))
                overflows.Add("'" + plate.Label + "' plate x " + frame.Value.xMin.ToString("0") + "-" + frame.Value.xMax.ToString("0") + ", y "
                    + frame.Value.yMin.ToString("0") + "-" + frame.Value.yMax.ToString("0") + " past the text box x " + box.xMin.ToString("0") + "-"
                    + box.xMax.ToString("0") + ", y " + box.yMin.ToString("0") + "-" + box.yMax.ToString("0"));
        }
        if (overflows.Count > 0) NativeRunAffixPlates.Warn("RUN_AFFIX_PLATES overflow " + card + ": " + string.Join("; ", overflows));
    }

    private static Rect? Screen(Bounds? bounds, Camera camera) => bounds == null ? null : ProfileFormKit.ScreenRect(bounds.Value, camera);
    private static bool Inside(Rect inner, Rect outer, float slack) => inner.xMin >= outer.xMin - slack && inner.xMax <= outer.xMax + slack
        && inner.yMin >= outer.yMin - slack && inner.yMax <= outer.yMax + slack;
    private static string Size(Rect rect) => rect.width.ToString("0") + "x" + rect.height.ToString("0") + "px";

    // The text box gives up the plates' rows (and the gaps) at its top: shorter by that much, its bottom where it was
    // (wherever the client anchors the box: it is moved by what its rect really did).
    private void TakeBox(Camera camera, Rect box, Rect cardRect, float plateH)
    {
        if (TextHeight == null || !TextHeight.CanWrite || TextHeight.PropertyType != typeof(float)) return;
        float rowsBottom = cardRect.yMin + top * cardRect.height - RunAffixPlates.Height(places) * plateH - NativeRunAffixPlates.BottomGap * cardRect.height;
        float want = box.yMax - rowsBottom, take = Mathf.Min(want, box.height * NativeRunAffixPlates.MaxTake);
        if (want > take + 1)
            NativeRunAffixPlates.Warn("RUN_AFFIX_PLATES overflow " + card + ": the rows want " + (want / box.height).ToString("0%") + " of the text box, "
                + NativeRunAffixPlates.MaxTake.ToString("0%") + " given; the last row covers the card text");
        if (take <= 1) return;
        float height = (float)TextHeight.GetValue(powers, null);
        boxHeight = height;
        boxPosition = powers.transform.localPosition;
        boxTaken = true;
        TextHeight.SetValue(powers, height * (box.height - take) / box.height, null);
        Bounds? after = ProfileFormKit.RectBounds(powers);
        Rect? now = after == null ? null : ProfileFormKit.ScreenRect(after.Value, camera);
        float shift = now == null ? -take / 2 : box.yMin - now.Value.yMin;
        Vector3 at = camera.WorldToScreenPoint(powers.transform.position);
        powers.transform.position = camera.ScreenToWorldPoint(at + new Vector3(0, shift, 0));
        takenHeight = (float)TextHeight.GetValue(powers, null);
        takenPosition = powers.transform.localPosition;
    }

    // Whether the text box is still as the plates left it (the client did not set it again).
    private bool BoxAsTaken()
    {
        if (!boxTaken) return true;
        try
        {
            return powers != null && Mathf.Abs((float)TextHeight.GetValue(powers, null) - takenHeight) <= 1e-4f * Mathf.Max(1f, Mathf.Abs(takenHeight))
                && (powers.transform.localPosition - takenPosition).sqrMagnitude <= 1e-10f;
        }
        catch (Exception) { return false; }
    }

    // The card text's line height on screen as the client lays it out now: its drawn letters' height over its lines. 0 when
    // that cannot be told (no line count, or a text drawn as one picture of its whole box).
    private float LinePixels(Camera camera)
    {
        if (LineCount == null || LineCount.FieldType != typeof(int) || powers == null) return 0;
        Rect? drawn = Screen(ProfileFormKit.RenderedBounds(powers, drawnOnly: true), camera);
        Rect? box = Screen(ProfileFormKit.RectBounds(powers), camera);
        int lines = (int)LineCount.GetValue(powers);
        if (drawn == null || box == null || lines <= 0 || drawn.Value.height <= 0 || drawn.Value.height >= box.Value.height * 0.98f) return 0;
        return drawn.Value.height / lines;
    }

    private void GiveBoxBack()
    {
        if (!boxTaken) return;
        boxTaken = false;
        try
        {
            if (powers == null) return;
            powers.transform.localPosition = boxPosition;
            TextHeight?.SetValue(powers, boxHeight, null);
        }
        catch (Exception) { }
    }

    private Rect? GemRect(Camera camera)
    {
        object gem = NativeRunAffixPlates.RarityGem?.GetValue(Actor);
        GameObject node = gem as GameObject ?? (gem as Component)?.gameObject;
        if (node == null || !node.activeInHierarchy) return null;
        Rect? rect = null;
        foreach (var renderer in node.GetComponentsInChildren<Renderer>(false))
        {
            if (!renderer.enabled || renderer.bounds.size.sqrMagnitude <= 0) continue;
            Rect one = DeckLayout.Project(renderer.bounds, camera);
            rect = rect == null ? one : Rect.MinMaxRect(Mathf.Min(rect.Value.xMin, one.xMin), Mathf.Min(rect.Value.yMin, one.yMin),
                Mathf.Max(rect.Value.xMax, one.xMax), Mathf.Max(rect.Value.yMax, one.yMax));
        }
        return rect;
    }

    // A plate turned as the plate on the card is, `scale` of its size, its drawn centre on (x, y) on screen, moved by `lift`
    // in the world.
    private void Pose(Plate plate, Camera camera, float x, float y, float depth, float scale, Vector3 lift)
    {
        Transform node = plate.Copy.transform;
        Vector3 own = Actor.transform.lossyScale, size = NativeRacePlate.Scale;
        node.rotation = Actor.transform.rotation * NativeRacePlate.Turn;
        node.localScale = NativeRacePlate.Divide(new Vector3(own.x * size.x, own.y * size.y, own.z * size.z) * scale,
            transform.lossyScale);
        node.position = camera.ScreenToWorldPoint(new Vector3(x, y, depth)) + lift;
        Rect? drawn = NativeRacePlate.ScreenRect(plate.Copy, camera);
        if (drawn == null) return;
        Vector3 at = camera.WorldToScreenPoint(node.position) + new Vector3(x - drawn.Value.center.x, y - drawn.Value.center.y, 0);
        node.position = camera.ScreenToWorldPoint(at);
    }

    // Every frame: the rows under the gem, a little toward the camera.
    private void Place(Camera camera, Rect cardRect)
    {
        float ch = cardRect.height, plateH = plateShare * ch;
        float middle = cardRect.xMin + (boxLeft + boxRight) / 2 * cardRect.width, rowTop = cardRect.yMin + top * ch;
        float depth = camera.WorldToScreenPoint(powers.transform.position).z;
        Vector3 probe = camera.ScreenToWorldPoint(new Vector3(middle, rowTop, depth));
        float worldPerPixel = (camera.ScreenToWorldPoint(new Vector3(middle, rowTop + 1, depth)) - probe).magnitude;
        Vector3 lift = -camera.transform.forward * plateH * worldPerPixel * NativeRunAffixPlates.Lift;
        Visible(true);
        for (int i = 0; i < plates.Count && i < places.Count; i++)
        {
            RunAffixPlates.Place place = places[i];
            Pose(plates[i], camera, middle + place.X * plateH, rowTop - place.Y * plateH, depth, size * place.Scale, lift);
        }
    }

    // The render queues under `root` (its text's, or all but its text's), for the log: "2999" or "2999-3001".
    private static string Queues(GameObject root, bool text)
    {
        var queues = root.GetComponentsInChildren<Renderer>(true).Where(r => ProfileFormKit.InText(r.transform) == text)
            .SelectMany(r => r.sharedMaterials).Where(m => m != null).Select(m => m.renderQueue).ToList();
        if (queues.Count == 0) return "-";
        return queues.Min() == queues.Max() ? queues.Min().ToString() : queues.Min() + "-" + queues.Max();
    }

    private static void Drop(Plate plate)
    {
        if (plate.Copy != null) Destroy(plate.Copy);
        plate.Copy = null;
        plate.Text = null;
    }

    private void OnDestroy()
    {
        GiveBoxBack();
        NativeRunAffixPlates.Forget(this);
    }
}
