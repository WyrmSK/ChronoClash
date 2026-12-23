using System;
using System.Collections.Generic;
using System.Linq;
using BepInEx.Logging;
using HarmonyLib;
using UnityEngine;
using ScreenBox = RunVisitLayout.Box;

// The run map's coins show their boss's Hero Power under the mouse: the client's own card of it (NativeCardHistory.Spawn, as the
// tracker's preview), so its art, cost and text are the client's, in the game's language. RunMapHover says which coins show it, which
// keep their text, and where it goes.
//  - The coin's own mouse event is answered first (CoinEvent): a plain fight's text is held back only once its card is made; a card
//    that cannot be made leaves the client's text, as before.
//  - Drawn on the client's tooltip layer with the map's camera, as near it as the gold counter; measured when it is placed, for the
//    map scrolls and slides in. A coin that moves loses its card until it is still again.
//  - It goes when the mouse leaves the coin, on any press, when a dialog or menu opens and when the map closes.
internal static class NativeRunMapPower
{
    private const string Tag = "RUNMAP_POWER";
    // Out of every camera's sight: a card just made, or put away while its coin moves.
    private static readonly Vector3 Away = new Vector3(1000f, -1000f, -1000f);

    private static ManualLogSource log;
    private static LettuceMapCoin coin;
    private static bool withText, shown;
    private static int nodeId, hoverFrame;
    private static GameObject card;
    private static Vector3 natural;
    private static Vector2? lastAt;
    private static float movedAt;
    private static string cardId;
    private static readonly HashSet<string> told = new HashSet<string>(StringComparer.Ordinal), failed = new HashSet<string>(StringComparer.Ordinal);

    internal static void Install(Harmony harmony, ManualLogSource logger)
    {
        log = logger;
        harmony.Patch(AccessTools.Method(typeof(LettuceMapCoin), "OnMapCoinEvent", new[] { typeof(string) }) ?? throw new MissingMethodException("LettuceMapCoin", "OnMapCoinEvent"),
            prefix: new HarmonyMethod(typeof(NativeRunMapPower), nameof(CoinEvent)));
    }

    // False holds back the client's own answer: only the text of a plain fight whose card is there in its place.
    private static bool CoinEvent(LettuceMapCoin __instance, string __0)
    {
        try
        {
            if (__0 == "ON_MOUSE_OUT") { if (coin == __instance) Clear(); return true; }
            if (__0 != "ON_MOUSE_OVER" || !NativeRunMapProbe.RunMapOpen) return true;
            Clear();
            var data = __instance.GetMapCoinDataModel();
            if (data == null || !RunMapScreen.KindOf(data.NodeTypeId, out RunMapKind kind) || !RunMapHover.ShowsPower(kind)) return true;
            string power = NativeRunMap.PowerOf(data.Id);
            if (power == null || !Make(power)) return true;
            coin = __instance;
            nodeId = data.Id;
            withText = RunMapHover.ShowsText(kind);
            hoverFrame = Time.frameCount;
            lastAt = null;
            movedAt = 0;
            return withText;
        }
        catch (Exception error) { Fail(error); return true; }
    }

    // The card of a power, out of sight until it is placed. False (told once) when the client cannot make it.
    private static bool Make(string power)
    {
        if (failed.Contains(power)) return false;
        try
        {
            string id = NativeMatch.TransportCardId(power);
            // The cache first: asking the loader for an id it lacks raises a client error.
            if (DefLoader.Get()?.GetAllEntityDefs()?.ContainsKey(id) != true) throw new InvalidOperationException("the client has no such card");
            card = NativeCardHistory.Spawn(power, Math.Max(0, LayerMask.NameToLayer("Tooltip"))) ?? throw new InvalidOperationException("the client made no card of it");
            card.name = "SoloStoneRunMapPower " + power;
            natural = card.transform.localScale;
            cardId = power;
            return true;
        }
        catch (Exception error)
        {
            failed.Add(power);
            log?.LogWarning(Tag + " " + power + " not loaded, the coin keeps its text: " + error.Message);
            Clear();
            return false;
        }
    }

    // Every frame while the run's map is up (NativeRunMapProbe.Tick).
    internal static void Tick()
    {
        if (card == null) return;
        try
        {
            if (coin == null || !coin.gameObject.activeInHierarchy || InputCollection.GetMouseButton(0) || Covered()) { Clear(); return; }
            Camera view = NativeRunMapCounters.View;
            if (view == null)
            {
                if (Time.frameCount - hoverFrame > 120) throw new InvalidOperationException("the map's camera is not known");
                return;
            }
            Vector3 at = view.WorldToScreenPoint(coin.transform.position);
            float now = Time.realtimeSinceStartup;
            if (lastAt.HasValue && RunMapHover.Moved(lastAt.Value.x, lastAt.Value.y, at.x, at.y, Screen.height))
            {
                movedAt = now;
                if (shown) { shown = false; card.transform.position = Away; }
            }
            lastAt = new Vector2(at.x, at.y);
            // A frame after the mouse came: the client's text has its size by then.
            if (shown || Time.frameCount - hoverFrame < 2 || now - movedAt < RunMapHover.Still) return;
            Place(view, at);
        }
        catch (Exception error) { Fail(error); }
    }

    private static bool Covered() =>
        SceneMgr.Get()?.IsTransitioning() != false
        || UniversalInputManager.Get()?.IsDialogActive() == true || DialogManager.Get()?.ShowingDialog() == true
        || GameMenu.Get()?.GameMenuIsShown() == true || OptionsMenu.Get()?.IsShown() == true;

    private static void Place(Camera view, Vector3 at)
    {
        ScreenBox room = NativeRunMapCounters.SeenMap;
        if (room.Empty) room = new ScreenBox(0, 0, Screen.width, Screen.height);
        room = room.Inset(room.H * RunMapHover.Gap);
        ScreenBox text = withText ? TextBox(view) : default;
        ScreenBox box = RunMapHover.Coin(at.x, at.y, Parts(view), room);

        // A map's camera that does not draw the tooltip layer draws its Play button's.
        int layer = LayerMask.NameToLayer("Tooltip");
        if (layer < 0 || (view.cullingMask & 1 << layer) == 0) layer = NativeRunMapCounters.Layer;
        ProfileFormKit.SetLayer(card, layer);
        Transform it = card.transform;
        it.localScale = natural;
        // A card lies face up with its top along +Z: turned to look straight at the camera, upright.
        it.rotation = Quaternion.LookRotation(view.transform.up, -view.transform.forward);
        it.position = view.ScreenToWorldPoint(new Vector3(room.CenterX, room.CenterY, NativeRunMapCounters.Near));
        ScreenBox got = Whole(view);
        if (got.Empty) throw new InvalidOperationException("the card draws nothing to measure");
        ScreenBox want = RunMapHover.Place(box, room, got.W / got.H, new[] { text, NativeMatchTracker.MapPanel });
        it.localScale = natural * RunVisitLayout.FitScale(got, want, "inside");
        got = Whole(view);
        Vector3 middle = view.WorldToScreenPoint(it.position);
        it.position = view.ScreenToWorldPoint(new Vector3(middle.x + want.CenterX - got.CenterX, middle.y + want.CenterY - got.CenterY, middle.z));
        shown = true;
        if (told.Add(cardId))
            log?.LogInfo(Tag + " " + cardId + " shown for node " + nodeId + " at " + Whole(view) + ", coin " + box
                + (withText ? ", text " + text : ", no text") + ", in " + room + ", " + view.name + " layer " + layer);
    }

    // The whole card on screen: a Hero Power's own mesh (NativeRunVisitKit.Measure) is only its round frame, and its banner and mana
    // gem are meshes of their own. Its texts lie on those, and their planes are larger than what they write.
    private static ScreenBox Whole(Camera view)
    {
        ScreenBox whole = default;
        foreach (MeshRenderer part in card.GetComponentsInChildren<MeshRenderer>(false))
        {
            if (!part.enabled || ProfileFormKit.TextType != null && part.GetComponentInParent(ProfileFormKit.TextType) != null) continue;
            ScreenBox box = NativeRunVisitKit.RendererBox(view, part);
            if (!box.Empty) whole = RunMapHover.Union(whole, box);
        }
        return whole;
    }

    // What takes the coin's click, on screen: its colliders, but for its lines' and its text's.
    private static IEnumerable<ScreenBox> Parts(Camera view)
    {
        foreach (Collider part in coin.GetComponentsInChildren<Collider>(false))
        {
            if (!part.enabled || part.GetComponentInParent<LettuceMapLine>() != null || part.GetComponentInParent<TooltipPanel>() != null) continue;
            Rect? on = ProfileFormKit.ScreenRect(part.bounds, view);
            if (on.HasValue) yield return NativeRunScreenKit.Of(on.Value);
        }
    }

    private static ScreenBox TextBox(Camera view)
    {
        GameObject tip = coin.m_tooltipZone == null ? null : coin.m_tooltipZone.GetTooltipObject();
        return tip == null ? default : NativeRunScreenKit.Of(NativeRunScreenKit.Drawn(view, tip));
    }

    // The card failed after its coin's text was held back: the text comes in its place.
    private static void Fail(Exception error)
    {
        log?.LogWarning(Tag + " " + (cardId ?? "?") + " not shown, the coin keeps its text: " + error.Message);
        LettuceMapCoin under = coin;
        bool textHeld = card != null && under != null && !withText;
        if (cardId != null) failed.Add(cardId);
        Clear();
        if (!textHeld) return;
        try
        {
            var data = under.GetMapCoinDataModel();
            if (data != null && under.m_tooltipZone != null) under.m_tooltipZone.ShowTooltip(data.HoverTooltipHeader, data.HoverTooltipBody, under.m_tooltipScale);
        }
        catch (Exception second) { log?.LogWarning(Tag + " text not shown either: " + second.Message); }
    }

    private static void Clear()
    {
        if (card != null) UnityEngine.Object.Destroy(card);
        card = null; coin = null; cardId = null; lastAt = null;
        shown = withText = false;
    }

    // The map is gone. A power that could not be loaded is tried again on the next one.
    internal static void Forget()
    {
        if (card != null) Clear();
        coin = null;
        if (failed.Count > 0) failed.Clear();
    }
}
