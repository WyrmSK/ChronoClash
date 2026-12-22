using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;

// remix 8.34: the archetype under an offered card (draft, card pick, loot pick) as one hexagon plate in that archetype's
// colour (RunArchetypePlates), in place of the client's curled minion-type banner the 8.3 ribbons used. The plate is the
// affix plate's (NativeAffixHex) on a copy of the client's minion-type plate (NativeRacePlate): the client's white outlined
// type text, our hexagon drawn with the banner's own material in the banner's place, so it draws as the banner did.
// Nothing is shipped.
//
// The plate hangs under the option (it moves, hides and leaves with it). Its ArchetypePlate measures it once per label: the
// name's size and the plate's width (RunArchetypePlates.Fit; a name too long for the card is cut with an ellipsis), then
// the name is centred on the plate; every frame after that the plate is kept centred under the card (RunArchetypePlates.Under),
// as the card's intro moves and scales it. A plate that cannot be measured in 120 frames gives way to the plain line.
internal static class NativeRunArchetypePlates
{
    private static readonly Dictionary<int, ArchetypePlate> plates = new Dictionary<int, ArchetypePlate>();

    // Shows `label` (the archetype `key`'s name) under the option's card. False when there is no minion-type plate to copy yet
    // or making it fails: the caller shows the plain line. `fallback` runs if the plate cannot be measured later.
    internal static bool Show(Component option, Actor actor, string key, string label, Action fallback)
    {
        if (!NativeRacePlate.Ready || option == null || actor == null || string.IsNullOrEmpty(label)) return false;
        int id = option.GetInstanceID();
        try
        {
            if (!plates.TryGetValue(id, out ArchetypePlate plate) || plate == null)
            {
                var node = new GameObject("SoloStoneRunArchetypePlate");
                node.transform.SetParent(option.transform, false);
                plate = node.AddComponent<ArchetypePlate>();
                plates[id] = plate;
            }
            plate.Show(actor, key, label, fallback);
            return true;
        }
        catch (Exception error)
        {
            NativeRacePlate.Log?.LogWarning("RUN_ARCHETYPE_PLATE not shown (the plain line shows): " + error.Message);
            if (plates.TryGetValue(id, out ArchetypePlate shown) && shown != null) shown.Hide();
            return false;
        }
    }

    internal static void HideAll()
    {
        foreach (ArchetypePlate plate in plates.Values) if (plate != null) plate.Hide();
    }

    internal static void Forget(ArchetypePlate plate)
    {
        foreach (int id in plates.Where(p => p.Value == plate || p.Value == null).Select(p => p.Key).ToList()) plates.Remove(id);
    }
}

internal sealed class ArchetypePlate : MonoBehaviour
{
    private const int MeasureTries = 120;
    private Actor actor;
    private string key, name, label, card;
    private Action fallback;
    private GameObject copy;
    private Component text;
    // The name's place and size on the plate as the client lays it out.
    private Vector3 textScale, textPosition;
    private int madeFrom = -1, tries;
    private bool shown, measured;
    // As measured: the plate's size against the client's plate on this card, the name's against the client's text, the
    // plate's own scale (below 1 only for a name too long even cut), and its height against the card's.
    private float size = 1f, textSize = 1f, scale = 1f, share;

    internal void Show(Actor on, string archetype, string words, Action instead)
    {
        bool again = actor != on || key != archetype || name != words || madeFrom != NativeRacePlate.Version || copy == null;
        if (copy == null || key != archetype || madeFrom != NativeRacePlate.Version)
        {
            Drop();
            RunArchetypePlates.Colour colour = RunArchetypePlates.For(archetype);
            copy = NativeRacePlate.Make(transform, "SoloStoneRunArchetypePlate " + archetype, null, Color.white);
            NativeAffixHex.Dress(copy, "archetype " + archetype, colour.Fill, colour.Border, RunAffixPlates.Width(3f));
            text = NativeRacePlate.Text(copy) ?? throw new InvalidOperationException("the plate copy has no text");
            // One line, at the size given here: no wrap, no shrink of its own.
            ProfileFormKit.SingleLine(text);
            textScale = text.transform.localScale;
            textPosition = text.transform.localPosition;
            madeFrom = NativeRacePlate.Version;
            label = null;
        }
        actor = on;
        card = on.GetEntityDef()?.GetCardId();
        key = archetype;
        name = words;
        fallback = instead;
        if (again) { measured = false; tries = 0; }
        shown = true;
        gameObject.SetActive(true);
        if (!measured) Visible(false);
    }

    internal void Hide()
    {
        shown = false;
        Visible(false);
    }

    private void Visible(bool on)
    {
        if (copy != null && copy.activeSelf != on) copy.SetActive(on);
    }

    private void LateUpdate()
    {
        if (!shown || copy == null) return;
        try
        {
            Camera camera;
            if (actor == null || !actor.IsShown() || actor.GetEntityDef()?.GetCardId() != card
                || (camera = CameraUtils.FindFirstByLayerMask(1 << actor.gameObject.layer)) == null)
            {
                Visible(false);
                return;
            }
            Collider collider = actor.GetCollider();
            Rect cardRect = collider == null ? default : DeckLayout.ColliderRect(collider, camera);
            if (collider == null || cardRect.height < 40) { Visible(false); return; }
            if (!measured && !Measure(camera, cardRect))
            {
                Visible(false);
                if (++tries > MeasureTries) GiveUp(card + " not measured in " + MeasureTries + " tries");
                return;
            }
            Place(camera, cardRect);
        }
        catch (Exception error)
        {
            GiveUp(error.Message);
        }
    }

    private void GiveUp(string why)
    {
        Hide();
        NativeRacePlate.Log?.LogWarning("RUN_ARCHETYPE_PLATE " + card + " back to the plain line: " + why);
        Action instead = fallback;
        fallback = null;
        try { instead?.Invoke(); }
        catch (Exception error) { NativeRacePlate.Log?.LogWarning("RUN_ARCHETYPE_PLATE plain line not shown either: " + error.Message); }
    }

    // Once per label: the name at the client's own size on a plate at the client plate's size, measured on screen; the fit
    // (RunArchetypePlates.Fit: the name cut when the card is too narrow for it); the plate stretched to its name and the name
    // centred on it.
    private bool Measure(Camera camera, Rect cardRect)
    {
        ProfileFormKit.SetLayer(copy, actor.gameObject.layer);
        if (label != name) { label = name; ProfileFormKit.SetText(text, label); }
        text.transform.localScale = textScale;
        text.transform.localPosition = textPosition;
        float depth = camera.WorldToScreenPoint(actor.transform.position).z;
        copy.SetActive(true);
        Pose(camera, cardRect.center.x, cardRect.center.y, depth, 1f);
        Rect? drawn = NativeRacePlate.ScreenRect(copy, camera);
        if (drawn == null || drawn.Value.height <= 0.5f) return false;
        float full = drawn.Value.height;
        Rect? words = Screen(ProfileFormKit.RenderedBounds(text, drawnOnly: true), camera);
        if (words == null || words.Value.width <= 0 || words.Value.height <= 0) return false;
        float nameW = words.Value.width, textH = words.Value.height;
        RunArchetypePlates.PlateFit fit = RunArchetypePlates.Fit(nameW / full, textH / full, cardRect.width * RunArchetypePlates.MaxWidth / full);
        // A name too long for the card at the least size: cut (measured again: a cut name is a little narrower than its share).
        for (int cut = 0; fit.Shorten && cut < 12 && nameW / full > fit.Cap + 1e-4f; cut++)
        {
            string shorter = RunAffixPlates.Shorten(label, fit.Cap * full / nameW);
            if (shorter == null) break;
            label = shorter;
            ProfileFormKit.SetText(text, label);
            words = Screen(ProfileFormKit.RenderedBounds(text, drawnOnly: true), camera);
            if (words == null) return false;
            nameW = words.Value.width;
        }
        size = fit.Size;
        textSize = fit.Text;
        float width = RunAffixPlates.Width(nameW / full * textSize / size);
        NativeAffixHex.Stretch(copy, width);
        float wide = width * size * full, room = cardRect.width * RunArchetypePlates.MaxWidth;
        scale = wide > room ? room / wide : 1f;
        share = full * size * scale / cardRect.height;
        // The plate is drawn at `size` of the client's plate, its text with it: the text's own scale brings it to textSize of
        // the client's text.
        text.transform.localScale = textScale * (textSize / size);
        Pose(camera, cardRect.center.x, cardRect.center.y, depth, size * scale);
        string overflow = Centre(camera);
        measured = true;
        tries = 0;
        RunArchetypePlates.Colour colour = RunArchetypePlates.For(key);
        NativeRacePlate.Log?.LogInfo("RUN_ARCHETYPE_PLATE " + card + ": '" + label + "' (" + key + ", " + colour.Family + " " + colour.Fill + "), "
            + (wide * scale).ToString("0") + "x" + (full * size * scale).ToString("0") + "px under a " + cardRect.width.ToString("0") + "x"
            + cardRect.height.ToString("0") + "px card, name " + (textSize * scale).ToString("0.00") + " of the client text (" + (textH * textSize * scale).ToString("0")
            + "px), client plate " + full.ToString("0") + "px" + (label != name ? ", shortened from '" + name + "'" : "")
            + (overflow != null ? "; overflow: " + overflow : ""));
        return true;
    }

    // The name centred on the plate, both ways: across by the drawn letters, up and down by the text's own line box. Null, or
    // what does not fit (logged).
    private string Centre(Camera camera)
    {
        Transform words = text.transform;
        Rect? frame = NativeRacePlate.ScreenRect(copy, camera);
        Rect? drawn = Screen(ProfileFormKit.RenderedBounds(text, drawnOnly: true), camera);
        if (frame == null || drawn == null) return "'" + label + "' not measured";
        Rect? line = Screen(ProfileFormKit.RectBounds(text), camera);
        float lineMiddle = line != null && line.Value.height < frame.Value.height * 2 ? line.Value.center.y : drawn.Value.center.y;
        Vector2 move = new Vector2(frame.Value.center.x - drawn.Value.center.x, frame.Value.center.y - lineMiddle);
        Vector3 at = camera.WorldToScreenPoint(words.position);
        Vector3 world = camera.ScreenToWorldPoint(at + (Vector3)move) - words.position;
        words.localPosition += words.parent == null ? world : words.parent.InverseTransformVector(world);
        drawn = Screen(ProfileFormKit.RenderedBounds(text, drawnOnly: true), camera) ?? drawn;
        Rect d = drawn.Value, f = frame.Value;
        if (d.xMin >= f.xMin - 1 && d.xMax <= f.xMax + 1 && d.yMin >= f.yMin - 1 && d.yMax <= f.yMax + 1) return null;
        return "'" + label + "' text " + d.width.ToString("0") + "x" + d.height.ToString("0") + "px on a " + f.width.ToString("0") + "x" + f.height.ToString("0") + "px plate";
    }

    // Every frame: centred under the card, its top RunArchetypePlates.Gap below it.
    private void Place(Camera camera, Rect cardRect)
    {
        RunArchetypePlates.Under(cardRect.xMin, cardRect.xMax, cardRect.yMin, cardRect.height, share * cardRect.height, out float x, out float y);
        copy.SetActive(true);
        Pose(camera, x, y, camera.WorldToScreenPoint(actor.transform.position).z, size * scale);
    }

    // The plate turned as the plate on the card is, `of` the card's plate's size, its drawn middle on (x, y) on screen.
    private void Pose(Camera camera, float x, float y, float depth, float of)
    {
        Transform node = copy.transform;
        Vector3 own = actor.transform.lossyScale, plate = NativeRacePlate.Scale;
        node.rotation = actor.transform.rotation * NativeRacePlate.Turn;
        node.localScale = NativeRacePlate.Divide(new Vector3(own.x * plate.x, own.y * plate.y, own.z * plate.z) * of, transform.lossyScale);
        node.position = camera.ScreenToWorldPoint(new Vector3(x, y, depth));
        Rect? drawn = NativeRacePlate.ScreenRect(copy, camera);
        if (drawn == null) return;
        Vector3 at = camera.WorldToScreenPoint(node.position) + new Vector3(x - drawn.Value.center.x, y - drawn.Value.center.y, 0);
        node.position = camera.ScreenToWorldPoint(at);
    }

    private static Rect? Screen(Bounds? bounds, Camera camera) => bounds == null ? null : ProfileFormKit.ScreenRect(bounds.Value, camera);

    private void Drop()
    {
        if (copy != null) Destroy(copy);
        copy = null;
        text = null;
    }

    private void OnDestroy()
    {
        Drop();
        NativeRunArchetypePlates.Forget(this);
    }
}
