#if !HARNESS && !STANDARD_PROOF
using System;
using System.Reflection;
using BepInEx.Logging;
using HarmonyLib;
using UnityEngine;

// ChronoClash's collection (NativeRunRoute.HomeMenu) is only where a look is chosen: the client's own book on its hero skins, card backs
// and Coins pages, without cards, decks, crafting or search. A left click puts on what is clicked; a right click still shows it large.
internal static class NativeLooksScreen
{
    private const float Settling = 3f, Refresh = 0.2f;
    private static readonly FieldInfo TabsPlaced = AccessTools.Field(typeof(CollectionPageManager), "m_initializedTabPositions");
    private static readonly FieldInfo Back = AccessTools.Field(typeof(CollectionDeckTray), "m_doneButton");
    // Text parts by name: the plugin does not reference the client's text library.
    private static readonly FieldInfo Title = AccessTools.Field(typeof(CollectionDeckTray), "m_myDecksLabel"),
        Count = AccessTools.Field(typeof(CollectionDeckTray), "m_countText"), CountLabel = AccessTools.Field(typeof(CollectionDeckTray), "m_countLabelText");
    private static ManualLogSource log;
    private static CollectionManagerDisplay shown;
    private static float since, next;
    private static bool logged;

    internal static void Install(Harmony harmony, ManualLogSource logger)
    {
        log = logger;
        Hook(harmony, typeof(CollectionPageManager), "ShouldShowTab", nameof(TabAsked));
        Hook(harmony, typeof(CollectionCardVisual), "OnRelease", nameof(Clicked));
        Hook(harmony, typeof(Actor), "GhostCardEffect", nameof(Ghosted));
        Hook(harmony, typeof(Actor), "MissingCardEffect", nameof(Missing));
    }

    private static void Hook(Harmony harmony, Type type, string method, string prefix)
    {
        try
        {
            harmony.Patch(AccessTools.DeclaredMethod(type, method) ?? throw new MissingMethodException(type.Name, method),
                prefix: new HarmonyMethod(typeof(NativeLooksScreen), prefix));
        }
        catch (Exception error) { log?.LogWarning("LOOKS " + type.Name + "." + method + " not patched: " + error.Message); }
    }

    private static bool Look(CollectionUtils.ViewMode mode) => mode == CollectionUtils.ViewMode.HERO_SKINS
        || mode == CollectionUtils.ViewMode.CARD_BACKS || mode == CollectionUtils.ViewMode.COINS;

    // The client's own page of classes, each with the hero it wears and how many it has: a class opens its own skins.
    private static bool Page(CollectionUtils.ViewMode mode) => Look(mode) || mode == CollectionUtils.ViewMode.HERO_PICKER;

    // The blue wash of what is not owned redraws the hero into a flat picture, which breaks a hero with a frame of its own
    // (no frame, and a strip of it over the hero below): those are drawn as they are.
    private static bool Ghosted(Actor __instance, GhostCard.Type __0) => __0 == GhostCard.Type.NONE || !OwnFrame(__instance);

    private static bool Missing(Actor __instance, ref bool __result)
    {
        if (!OwnFrame(__instance)) return true;
        __result = false;
        return false;
    }

    private static bool OwnFrame(Actor actor)
    {
        try
        {
            if (!NativeRunRoute.HomeMenu || SceneMgr.Get()?.GetMode() != SceneMgr.Mode.COLLECTIONMANAGER) return false;
            EntityDef hero = actor.GetEntityDef();
            if (hero == null || !hero.IsHeroSkin()) return false;
            using (DefLoader.DisposableCardDef def = DefLoader.Get().GetCardDef(hero.GetCardId()))
                return !string.IsNullOrEmpty(def?.CardDef?.m_CustomHeroFramePrefab);
        }
        catch (Exception error) { log?.LogWarning("LOOKS frame: " + error.Message); return false; }
    }

    // While the book measures its tabs every one has to be there, as the client asks.
    private static bool TabAsked(CollectionPageManager __instance, BookTab __0, ref bool __result)
    {
        if (!(TabsPlaced?.GetValue(__instance) is bool placed) || !placed || __0 == null) return true;
        __result = Look(__0.m_tabViewMode);
        return false;
    }

    // Every frame (NativeRunRoute.Update).
    internal static void Update()
    {
        if (!NativeRunRoute.HomeMenu) return;
        if (SceneMgr.Get().GetMode() != SceneMgr.Mode.COLLECTIONMANAGER
            || !(CollectionManager.Get()?.GetCollectibleDisplay() is CollectionManagerDisplay display) || display == null) { shown = null; return; }
        float now = Time.realtimeSinceStartup;
        if (shown != display) { shown = display; since = now; next = 0; logged = false; }
        // The decks come in one by one: hidden as they do, and now and then afterwards.
        if (now - since > Settling && now < next) return;
        next = now + Refresh;
        CollectionDeckTray tray = CollectionDeckTray.Get();
        if (tray == null) return;
        var back = Back?.GetValue(tray) as Component;
        Hide(tray.m_decksContent, back);
        Hide(tray.m_scrollbar, back);
        Hide(Count?.GetValue(tray) as Component, back);
        Hide(CountLabel?.GetValue(tray) as Component, back);
        Hide(display.m_manaTabManager, back);
        Hide(display.m_craftingModeButton, back);
        Hide(display.m_search, back);
        if (Title?.GetValue(tray) is Component title && title != null && AccessTools.Property(title.GetType(), "Text") is PropertyInfo text
            && text.GetValue(title) as string != "ChronoClash") text.SetValue(title, "ChronoClash");
        // The client drops a change of page while its tray is being set up: asked again until it took.
        if (Page(display.GetViewMode()))
        {
            if (!logged) { logged = true; log?.LogInfo("LOOKS the collection shows " + display.GetViewMode()); }
        }
        else if (NativeUIProbe.SceneStill && !tray.IsUpdatingTrayMode()) display.SetViewMode(CollectionUtils.ViewMode.HERO_PICKER);
    }

    // Not drawn and not clickable, but there: the client's own enter and leave animations wait for these parts.
    private static void Hide(Component part, Component keep)
    {
        if (part == null) return;
        foreach (Renderer renderer in part.GetComponentsInChildren<Renderer>(true))
            if (!renderer.forceRenderingOff && !Under(renderer, keep)) renderer.forceRenderingOff = true;
        foreach (Collider collider in part.GetComponentsInChildren<Collider>(true))
            if (collider.enabled && !Under(collider, keep)) collider.enabled = false;
    }

    private static bool Under(Component part, Component keep) => keep != null && part.transform.IsChildOf(keep.transform);

    // Left click: put it on (what is not owned, and a touch, keep the client's own answer).
    private static bool Clicked(CollectionCardVisual __instance)
    {
        try
        {
            if (!NativeRunRoute.HomeMenu || !Look(__instance.GetVisualType()) || UniversalInputManager.Get().IsTouchMode()) return true;
            Actor actor = __instance.GetCollectionCardActors()?.GetPreferredActor();
            string id = null;
            bool done = false;
            switch (__instance.GetVisualType())
            {
                case CollectionUtils.ViewMode.HERO_SKINS:
                    EntityDef hero = actor?.GetEntityDef();
                    if (hero == null || !HeroSkinUtils.IsHeroSkinOwned(id = hero.GetCardId())) return true;
                    Network.Get().SetFavoriteHero(hero.GetClass(), new NetCache.CardDefinition { Name = id, Premium = actor.GetPremium() }, true);
                    done = true;
                    break;
                case CollectionUtils.ViewMode.CARD_BACKS:
                    var back = actor != null ? actor.GetComponent<CollectionCardBack>() : null;
                    if (back == null || !CardBackManager.Get().IsCardBackOwned(back.GetCardBackId())) return true;
                    id = back.GetCardBackId().ToString(System.Globalization.CultureInfo.InvariantCulture);
                    Network.Get().SetFavoriteCardBack(back.GetCardBackId(), true);
                    done = true;
                    break;
                case CollectionUtils.ViewMode.COINS:
                    id = __instance.CardId;
                    if (!CosmeticCoinManager.Get().IsOwnedCoinCard(id)) return true;
                    CosmeticCoinManager.Get().RequestSetFavoriteCosmeticCoin(CosmeticCoinManager.Get().GetCoinIdFromCoinCard(id), true);
                    done = true;
                    break;
            }
            if (!done) return true;
            NativeRunOfferButtons.Click();
            log?.LogInfo("LOOKS chosen " + __instance.GetVisualType() + " " + id);
            return false;
        }
        catch (Exception error) { log?.LogWarning("LOOKS click: " + error.Message); return true; }
    }
}
#endif
