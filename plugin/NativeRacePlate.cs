using System;
using System.Collections.Generic;
using System.Linq;
using BepInEx.Logging;
using HarmonyLib;
using UnityEngine;

// A copy of the client's own minion-type plate (the banner a minion card names its type on, "Beast": the client's mesh,
// material, font and white outlined text), taken at run time from a minion card's actor (Actor.m_racePlateObject and
// m_raceTextMesh). Nothing is shipped. Shared by the run offers' archetype ribbons (NativeRunRemixUI) and the run affix
// plates (NativeRunAffixPlates, which keep its text and draw their own hexagon in place of the banner: NativeAffixHex);
// spells and weapons have no plate, so both use the template taken from a minion card.
//
// One template for the session: a better source replaces it (Rank) and bumps Version, so the copies made from the old
// one are made again. A plate the plugin cannot copy will not copy next time either: Broken for the session.
internal static class NativeRacePlate
{
    internal static ManualLogSource Log;
    private const int MinionType = 4;
    private static readonly System.Reflection.FieldInfo PlateField = AccessTools.Field(typeof(Actor), "m_racePlateObject");
    private static readonly System.Reflection.FieldInfo TextField = AccessTools.Field(typeof(Actor), "m_raceTextMesh");

    private static GameObject template, holder;
    private static string textPath;
    private static int rank = -1;
    internal static int Version { get; private set; }
    internal static bool Broken { get; private set; }
    internal static bool Ready => !Broken && template != null && ProfileFormKit.TextType != null;
    // The plate's scale and rotation against its actor's: a copy sits on any card as the plate sits on its own.
    internal static Vector3 Scale { get; private set; } = Vector3.one;
    internal static Quaternion Turn { get; private set; } = Quaternion.identity;

    // How good an actor is as the source: a plain (not golden, Diamond or Signature) minion with a type, whose plate shows as
    // the client draws it, first; then a minion with a type; a plain minion; any minion. -1: no plate.
    internal static int Rank(Actor actor, out string cardId)
    {
        cardId = null;
        if (PlateField == null || TextField == null || actor == null) return -1;
        EntityDef def = actor.GetEntityDef();
        if (def == null || def.GetTag(RunRemixScreen.CardTypeTag) != MinionType) return -1;
        if (!(PlateField.GetValue(actor) is GameObject) || !(TextField.GetValue(actor) is Component)) return -1;
        cardId = def.GetCardId();
        bool typed = (def.GetRaces() ?? new List<TAG_RACE>()).Any(r => (int)r > 0);
        return (typed ? 2 : 0) + (actor.GetPremium() == TAG_PREMIUM.NORMAL ? 1 : 0);
    }

    // Takes the template from this actor when it beats the one held. True when the template changed. Never throws.
    internal static bool Offer(Actor actor)
    {
        if (Broken || ProfileFormKit.TextType == null) return false;
        int r = Rank(actor, out string cardId);
        if (r <= rank) return false;
        try { Take(actor, r, cardId); return true; }
        catch (Exception error)
        {
            Broken = true;
            Log?.LogWarning("RACE_PLATE off for the session (ribbons and affix plates fall back to text): " + error.Message);
            return false;
        }
    }

    private static void Take(Actor actor, int newRank, string cardId)
    {
        var plate = (GameObject)PlateField.GetValue(actor);
        var text = (Component)TextField.GetValue(actor);
        // Made under the inactive holder: no Awake runs before the copied render objects are dropped.
        GameObject copy = UnityEngine.Object.Instantiate(plate, Holder());
        try
        {
            copy.name = "SoloStoneRacePlate";
            copy.transform.localPosition = Vector3.zero;
            copy.transform.localRotation = Quaternion.identity;
            copy.transform.localScale = Vector3.one;
            string path = PathUnder(plate.transform, text.transform);
            if (path == null)
            {
                // The type text sits beside the plate: a copy of its own, where it sits against the plate.
                GameObject words = UnityEngine.Object.Instantiate(text.gameObject, copy.transform);
                words.name = "SoloStoneRacePlateText";
                words.transform.localPosition = plate.transform.InverseTransformPoint(text.transform.position);
                words.transform.localRotation = Quaternion.Inverse(plate.transform.rotation) * text.transform.rotation;
                words.transform.localScale = Divide(text.transform.lossyScale, plate.transform.lossyScale);
                path = words.name;
            }
            Transform textNode = path.Length == 0 ? copy.transform : copy.transform.Find(path);
            if (textNode == null || textNode.GetComponent(ProfileFormKit.TextType) == null) throw new InvalidOperationException("the plate copy has no type text");
            foreach (var collider in copy.GetComponentsInChildren<Collider>(true)) UnityEngine.Object.DestroyImmediate(collider);
            foreach (var node in copy.GetComponentsInChildren<Transform>(true))
                if (node != null && node.gameObject != copy && node.name.StartsWith("UberText_RenderObject", StringComparison.Ordinal))
                    UnityEngine.Object.DestroyImmediate(node.gameObject);
            // A minion without a type has its plate and text hidden: shown on the copy.
            for (Transform at = textNode; at != null && at != holder.transform; at = at.parent) at.gameObject.SetActive(true);
            if (template != null) UnityEngine.Object.Destroy(template);
            template = copy;
            textPath = path;
            rank = newRank;
            Version++;
            Scale = Divide(plate.transform.lossyScale, actor.transform.lossyScale);
            Turn = Quaternion.Inverse(actor.transform.rotation) * plate.transform.rotation;
            var shaders = copy.GetComponentsInChildren<Renderer>(true).Where(r => r.sharedMaterial != null && !ProfileFormKit.InText(r.transform))
                .Select(r => r.name + "=" + r.sharedMaterial.shader.name);
            Log?.LogInfo("RACE_PLATE template from " + cardId + " (rank " + newRank + ", premium " + actor.GetPremium() + "): plate " + plate.name
                + " text " + (path.Length == 0 ? "(root)" : path) + "; " + string.Join(", ", shaders));
            copy = null;
        }
        finally { if (copy != null) UnityEngine.Object.Destroy(copy); }
    }

    // A copy of the template under `parent`, inactive, named `name`; recoloured (the plate's luminance times `tint`,
    // NativeButtonTint, keyed by `tintKey`) unless the tint is white. Throws when there is no template.
    internal static GameObject Make(Transform parent, string name, string tintKey, Color tint)
    {
        if (!Ready) throw new InvalidOperationException("no minion-type plate to copy");
        GameObject copy = UnityEngine.Object.Instantiate(template, Holder());
        copy.name = name;
        copy.SetActive(false);
        copy.transform.SetParent(parent, false);
        if (tint != Color.white) NativeButtonTint.Apply(copy.transform, tintKey, tint);
        return copy;
    }

    // The copy's type text (an UberText), or null.
    internal static Component Text(GameObject copy)
    {
        Transform node = copy == null || textPath == null ? null : textPath.Length == 0 ? copy.transform : copy.transform.Find(textPath);
        return node == null ? null : node.GetComponent(ProfileFormKit.TextType);
    }

    // What the copy covers on screen: its plate (the text inside it), or its text alone when the plate draws nothing.
    internal static Rect? ScreenRect(GameObject copy, Camera camera)
    {
        Rect? rect = null;
        foreach (Renderer renderer in copy.GetComponentsInChildren<Renderer>(false))
        {
            if (!renderer.enabled || ProfileFormKit.InText(renderer.transform) || renderer.bounds.size.sqrMagnitude <= 0) continue;
            Rect one = DeckLayout.Project(renderer.bounds, camera);
            rect = rect == null ? one : Rect.MinMaxRect(Mathf.Min(rect.Value.xMin, one.xMin), Mathf.Min(rect.Value.yMin, one.yMin),
                Mathf.Max(rect.Value.xMax, one.xMax), Mathf.Max(rect.Value.yMax, one.yMax));
        }
        if (rect != null) return rect;
        Bounds? text = ProfileFormKit.RenderedBounds(Text(copy), drawnOnly: true);
        return text == null ? null : ProfileFormKit.ScreenRect(text.Value, camera);
    }

    // remix 8.48 (the user: the first offer of a run showed plain purple lines, the plates only from the second on): an offer
    // with no minion card on screen (three spells) had no plate to copy. A stock minion's hand card (StockCard, loaded as the
    // client loads a card: NativeRewardUI.LoadRaw) gives the template before any offer needs it; never shown, dropped once
    // copied. Rank StockRank: a plain typed minion on screen (rank 3) still replaces it.
    internal const string StockCard = "EX1_506";
    private const int StockRank = 2;
    internal static bool Loading { get; private set; }
    internal static string StockFailed { get; private set; }

    // Starts the stock load when there is no template yet. Never throws.
    internal static void LoadStock()
    {
        if (Ready || Broken || Loading || StockFailed != null || ProfileFormKit.TextType == null) return;
        try
        {
            EntityDef def = DefLoader.Get()?.GetEntityDef(StockCard) ?? throw new InvalidOperationException("the client has no " + StockCard);
            string path = ActorNames.GetHandActor(def, TAG_PREMIUM.NORMAL);
            if (string.IsNullOrEmpty(path)) throw new InvalidOperationException("no hand card actor for " + StockCard);
            Loading = true;
            Log?.LogInfo("RACE_PLATE loading the stock template from " + StockCard + " (" + path + ")");
            NativeRewardUI.LoadRaw(path, raw =>
            {
                GameObject piece = null;
                try
                {
                    if (raw == null) throw new InvalidOperationException(path + " did not load");
                    if (Ready && rank >= StockRank) return;
                    piece = UnityEngine.Object.Instantiate(raw, Holder());
                    Actor actor = piece.GetComponent<Actor>() ?? throw new InvalidOperationException(path + " has no Actor");
                    if (!(PlateField?.GetValue(actor) is GameObject) || !(TextField?.GetValue(actor) is Component))
                        throw new InvalidOperationException(path + " has no minion-type plate");
                    Take(actor, StockRank, StockCard);
                }
                catch (Exception error) { StockFailed = error.Message; Log?.LogWarning("RACE_PLATE stock template not made: " + error.Message); }
                finally
                {
                    Loading = false;
                    if (piece != null) UnityEngine.Object.Destroy(piece);
                }
            });
        }
        catch (Exception error)
        {
            Loading = false;
            StockFailed = error.Message;
            Log?.LogWarning("RACE_PLATE stock template not loaded: " + error.Message);
        }
    }

    private static Transform Holder()
    {
        if (holder == null) { holder = new GameObject("SoloStoneRacePlateHolder"); holder.SetActive(false); UnityEngine.Object.DontDestroyOnLoad(holder); }
        return holder.transform;
    }

    // The path from root down to node ("" for root itself), or null when node is not under root.
    private static string PathUnder(Transform root, Transform node)
    {
        var names = new List<string>();
        for (Transform at = node; at != null; at = at.parent)
        {
            if (at == root) { names.Reverse(); return string.Join("/", names.ToArray()); }
            names.Add(at.name);
        }
        return null;
    }

    internal static Vector3 Divide(Vector3 a, Vector3 b) => new Vector3(Ratio(a.x, b.x), Ratio(a.y, b.y), Ratio(a.z, b.z));
    private static float Ratio(float want, float parent) => Mathf.Abs(parent) < 1e-6f ? want : want / parent;
}
