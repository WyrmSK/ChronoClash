using System;
using System.Collections.Generic;
using System.Linq;
using BepInEx.Logging;
using HarmonyLib;
using UnityEngine;

// remix 8.5: the run shop on the client's own Dungeon Run screen (remix/ROADMAP.md, "Oro y tienda de la run"). The shop is
// a run offer (RunRewardKind.Shop, RunEngineShop.cs) shown on the play mat's treasure slots, one page of one tab at a time:
// - the header says the run's gold and what the tab asks (RunShopScreen.Header; NativeRunRemixUI.HeaderSet sets it);
// - each option's price is on a ribbon under its card (the archetype ribbon, gold; NativeRunRemixUI.TryPlaceArchetype);
// - a click asks first with the client's own popup (buy / cancel), then buys through the client's own save request, as
//   every run choice the plugin owns (NativeRunRemixUI.Choose): the card flies into the deck, a removed card dissipates, and
//   the page shows again without what was sold;
// - the tabs (Cards, Affixes, Remove card, Relics) and "More" are clones of the screen's Back, stacked above Skip and
//   Reroll (NativeRunOfferButtons); the tab on screen is the disabled one. Skip reads "Leave the shop".
// The gold shown is the run's (RunRemixState.Wallet), never the profile's. Not live-tested.
//
// remix 8.6: the lab (RunLab.cs) is the same offer with its own tabs (Craft, Disenchant, Duplicate), priced in the run's gold
// (its dust until 12/12).
// A visit with both shows one group of tabs at a time plus a button to the other group ("Laboratorio" / "Tienda"), so the
// stack above Back stays as tall as the shop's. A disenchant dissipates its card like a removal and its ribbon shows what it
// pays ("+3 de oro"). The ribbon is the gold price ribbon (RunRemixScreen.PriceKey).
//
// remix 8.7: a random event (RunEvents.cs) is the same offer with one tab (Event) and no tab buttons. The header names the
// character and says its line (RunEventScreen, our words); the character's own voice line plays once when the event shows,
// loaded at run time from the client's card (a hero's announcer line, else the card's first play sound), nothing extracted.
// Each choice is a card with a ribbon saying what it does ("+5 vida máx.", "Apostar 10 de oro"); a choice with no card of its
// own (max Health, a bet) shows the character's card, its portrait. A bet shows what it brought after it.
//
// remix 8.11: the shop's tabs say how many offers each has left, and a price the run cannot pay is a red ribbon with what is
// missing. remix 8.12: the shop's screen is laid out by NativeRunShopScreen (the approved "merchant's counter", one column
// centred on the cards: title and counters, cards, the tabs in a row, the hint, the actions row on Back's line); it replaced
// 8.11's NativeRunShopCounter. The lab and the events are laid out the same way (NativeRunLab, NativeRunEventScreen,
// NativeRunScreenFrame): an event's header names the character, its line and what to do go under the cards.
//
// remix UI v2: the three visits are the approved mock-ups, on their 1280 x 720 grid (NativeRunVisitScreens, NativeRunVisitKit,
// RunVisitLayout): a frame (run info, title plaque, counters, Reroll and Leave of their own), markers in the left column,
// the shop's six cards (the play mat's slots cloned to six, NativeRunVisitSlots), the merchant, the deck list, the lab's
// rarities and big cards, the event's portrait and option plates. The 8.5-8.12 buttons stacked above Back and 8.12's
// frame (NativeRunScreenFrame, RunScreenLayout) are gone. Buying, the popup and the run's changes are as before.
//
// Why not the native Shop over the run screen (the route remix85-shop-design.md recommended): the plugin's shop is one
// catalogue, one wallet and one purchase ledger bound to the profile (NativeShop.cs: SeedCatalog, RefreshGold, Buy) and
// opened through the home Box; run items are no native product kind. Proving it needs live iterations an agent cannot
// run, while the play mat already shows offers, cards with affixes, ribbons and the client's popups offline.
internal static class NativeRunShop
{
    internal sealed class ShopActions
    {
        // The run on screen and its engine, when the run screen shows a run of a run mode; else false.
        internal Func<Tuple<RunEngine, RunState>> Current;
        internal Func<RunShopTab, bool> Show;
        // The page before (-1) or after (+1) on the tab on screen (the page arrows, NativeRunPageArrows).
        internal Func<int, bool> Turn;
        // remix UI v2: a tab's page (a deck card picked from the deck list shows its page).
        internal Func<RunShopTab, int, bool> ShowPage;
        // remix 8.47: removes a card of the Remove tab where it is listed, the page on screen kept (NativeRunDeckPick).
        internal Func<string, bool> RemoveCard;
    }

    internal static ShopActions Actions;

    private static ManualLogSource log;
    private static bool busy;
    private static readonly System.Reflection.FieldInfo ServerKey = AccessTools.Field(typeof(AdventureDungeonCrawlDisplay), "m_gameSaveDataServerKey");
    private static readonly System.Reflection.MethodInfo Refresh = AccessTools.Method(typeof(AdventureDungeonCrawlDisplay), "SetPlayMatStateFromGameSaveData");
    private static readonly System.Reflection.MethodInfo EnableOption = AccessTools.Method(typeof(AdventureDungeonCrawlRewardOption), "EnableInteraction");
    private static readonly System.Reflection.FieldInfo RewardOptions = AccessTools.Field(typeof(AdventureDungeonCrawlPlayMat), "m_rewardOptions");
    private const string PopupId = "LOCAL_SOLOSTONE_RUN_SHOP";

    private static string Locale => LocalNativeText.ClientLocale();

    internal static void Install(Harmony harmony, ManualLogSource logger)
    {
        log = logger;
        try
        {
            if (ServerKey == null || Refresh == null) throw new MissingMemberException("AdventureDungeonCrawlDisplay", "m_gameSaveDataServerKey/SetPlayMatStateFromGameSaveData");
            harmony.Patch(AccessTools.Method(typeof(AdventureDungeonCrawlPlayMat), "SetPlayMatState")
                ?? throw new MissingMethodException("AdventureDungeonCrawlPlayMat", "SetPlayMatState"),
                postfix: new HarmonyMethod(typeof(NativeRunShop), nameof(StateSet)));
            harmony.Patch(AccessTools.Method(typeof(AdventureDungeonCrawlDisplay), "OnRewardOptionSelected")
                ?? throw new MissingMethodException("AdventureDungeonCrawlDisplay", "OnRewardOptionSelected"),
                postfix: new HarmonyMethod(typeof(NativeRunShop), nameof(OptionChosen)));
            NativeRunVisitScreens.Init(logger);
            NativeRunClassicShop.Init(logger);
            NativeRunClassicLab.Init(logger);
            NativeRunVisitSlots.Install(harmony, logger);
            log.LogInfo("RUN_SHOP hooks installed" + (EnableOption == null ? " (no EnableInteraction: a cancelled purchase shows the page again)" : ""));
        }
        catch (Exception error) { log.LogWarning("RUN_SHOP unavailable: " + error.Message); }
    }

    // The shop on screen: its engine and run, when the current offer is the shop.
    internal static bool Open(out RunEngine engine, out RunState run)
    {
        engine = null; run = null;
        try
        {
            var current = Actions?.Current?.Invoke();
            if (current == null || current.Item1 == null || current.Item2 == null || !current.Item1.ShopOpen(current.Item2)) return false;
            engine = current.Item1; run = current.Item2;
            return true;
        }
        catch (Exception) { return false; }
    }

    internal static bool IsOpen => Open(out _, out _);

    // The tab on screen takes the card out of the deck (Remove card, the lab's Disenchant, the fountain): it dissipates.
    internal static bool Removing => Open(out _, out RunState run) && (run.Remix.Shop.Tab == RunShopTab.Remove || run.Remix.Shop.Tab == RunShopTab.Disenchant
        || run.Remix.Shop.Tab == RunShopTab.CampRemove || run.Remix.Shop.Event == RunEventIds.Fountain || run.Remix.Shop.Tab == RunShopTab.Purify);

    // Skip's label: "Leave the shop", "Leave the lab" on a visit with the lab alone, or the event's own.
    internal static string LeaveLabel()
    {
        if (!Open(out _, out RunState run)) return RunShopScreen.LeaveLabel(Locale);
        if (run.Remix.Shop.Event != null) return RunEventScreen.LeaveLabel(run.Remix.Shop.Event, Locale);
        // remix 8.19: the smithy's and the camp's own.
        if (run.Remix.Shop.Place != null) return RunShopScreen.PlaceLeaveLabel(run.Remix.Shop.Place, Locale);
        return RunShopScreen.LeaveLabel(Locale, run.Remix.Shop.NoShop);
    }

    // remix 8.12: the header names the character; its line and what to do are the event screen's lines (NativeRunEventScreen).
    private static string EventHeader(RunState run)
    {
        RunShopState shop = run.Remix.Shop;
        return RunEventScreen.Title(shop.Event, Locale, shop.Event == RunEventIds.Boss ? Name(shop.EventCard) : null);
    }

    internal static string EventChoiceLabel(RunShopEntry entry) => EventLabel(entry);

    private static string EventLabel(RunShopEntry entry)
    {
        RunShopItem item = entry.Item;
        string affix = item?.Affix == null ? null : RunAffixDisplay.PlateName(item.Affix, 1, Locale);
        string other = item == null ? null
            : entry.Choice == RunEventChoices.Upgrade ? RunAffixDisplay.PlateName(item.Target, 1, Locale)
            : entry.Choice == RunEventChoices.Transform || entry.Choice == RunEventChoices.Swap ? Name(item.Target) : null;
        if (entry.Choice == RunEventChoices.Affix || entry.Choice == RunEventChoices.Temper) affix = RunAffixDisplay.PlateName(item.Affix, 1, Locale);
        return RunEventScreen.ChoiceLabel(entry.Choice, entry.Amount, entry.Price, affix, other, item?.Target != null && entry.Choice == RunEventChoices.Relic, Locale);
    }

    // ---- The header and the prices.

    internal static string Header()
    {
        if (!Open(out RunEngine engine, out RunState run)) return null;
        if (run.Remix.Shop.Event != null) return EventHeader(run);
        RunShopTab tab = run.Remix.Shop.Tab;
        // remix 8.54: on the 8.14 screens the title, then what the tab asks (as the lab's since 8.43); v2 has a line of its own for it.
        string place = run.Remix.Shop.Place, title = place != null ? RunShopScreen.PlaceTitle(place, Locale) : RunShopCounter.Title(Locale);
        if (place != null || !RunShopTabs.IsLab(tab)) return NativeRunVisitMode.V2 ? title : RunShopCounter.Header(title, tab.ToString(), Locale);
        // remix lab UI: the lab's header says the craft page's rarity (NativeRunLab).
        string labHeader = RunShopTabs.IsLab(tab) ? NativeRunLab.Header(engine, run) : null;
        if (labHeader != null) return labHeader;
        string affix = null;
        int price = 0;
        if (tab == RunShopTab.Affixes)
        {
            RunShopEntry first = engine.ShopPage(run).FirstOrDefault();
            if (first != null) { affix = RunAffixDisplay.PlateName(first.Item.Affix, 1, Locale); price = first.Price; }
        }
        return RunShopScreen.Header(tab.ToString(), engine.Balance(run), Locale, affix, price);
    }

    // The ribbon under option `index`: its price ("12 de oro"), key "price" (gold, RunRemixScreen.ArchetypeKind).
    internal static List<KeyValuePair<string, string>> PriceLabels(int index)
    {
        var labels = new List<KeyValuePair<string, string>>();
        if (!Open(out RunEngine engine, out RunState run)) return labels;
        var page = engine.ShopPage(run);
        // remix UI v2: an event's choice says its cost on its plate (NativeRunEventScreen): no ribbon under its small card.
        if (index >= 0 && index < page.Count && page[index].Tab == RunShopTab.Event) return labels;
        // remix 8.19: the camp's choices cost nothing.
        if (index >= 0 && index < page.Count && run.Remix.Shop.Place == RunPlaces.Camp)
        {
            labels.Add(new KeyValuePair<string, string>(RunRemixScreen.PriceKey, RunShopScreen.FreeLabel(Locale)));
            return labels;
        }
        if (index >= 0 && index < page.Count && page[index].Tab == RunShopTab.Event)
        {
            // remix 8.12: red when the choice costs max Health or the gold does not cover it (with what is missing).
            RunShopEntry entry = page[index];
            int balance = engine.Balance(run, entry.Currency), price = entry.Earn ? 0 : entry.Price;
            string label = EventLabel(entry);
            if (price > balance) label = RunEventScreen.ShortLabel(label, price - balance, Locale);
            labels.Add(new KeyValuePair<string, string>(RunEventScreen.CostsSomething(entry.Amount, price, balance) ? RunRemixScreen.PriceShortKey : RunRemixScreen.PriceKey, label));
        }
        else if (index >= 0 && index < page.Count)
        {
            RunShopEntry entry = page[index];
            int balance = engine.Balance(run, entry.Currency);
            // remix 8.11: a price the run cannot pay is red and says what is missing.
            if (!RunShopCounter.CanPay(entry.Price, balance, entry.Earn))
                labels.Add(new KeyValuePair<string, string>(RunRemixScreen.PriceShortKey, RunShopCounter.ShortPrice(entry.Price, balance, Locale, entry.Currency)));
            else labels.Add(new KeyValuePair<string, string>(RunRemixScreen.PriceKey, RunShopScreen.Price(entry.Price, Locale, entry.Currency, entry.Earn)));
        }
        return labels;
    }

    // ---- Buying: the client's popup asks first; `buy` makes the choice (NativeRunRemixUI.Choose).

    // ---- remix 8.48: the client's popup that asks (Buy / Remove / Cancel): once it is up, each of its buttons gets its words
    // centred on its plate (NativeButtonKit.CentreLabel) and one RUN_ALIGN line against the popup's body.

    private static readonly System.Reflection.FieldInfo PopupInfoField = AccessTools.Field(typeof(AlertPopup), "m_popupInfo");
    private static readonly System.Reflection.FieldInfo PopupBodyField = AccessTools.Field(typeof(AlertPopup), "m_body");

    private static void AuditPopupSoon(MonoBehaviour host)
    {
        try { if (host != null) host.StartCoroutine(AuditPopup()); }
        catch (Exception error) { log?.LogWarning(RunAlignment.Tag + " popup not checked: " + error.Message); }
    }

    private static System.Collections.IEnumerator AuditPopup()
    {
        float until = Time.realtimeSinceStartup + 3f;
        AlertPopup popup = null;
        while (Time.realtimeSinceStartup < until)
        {
            yield return new WaitForSeconds(0.25f);
            popup = UnityEngine.Object.FindObjectsOfType<AlertPopup>().FirstOrDefault(p => p != null && p.gameObject.activeInHierarchy
                && (PopupInfoField?.GetValue(p) as AlertPopup.PopupInfo)?.m_id == PopupId);
            if (popup != null) break;
        }
        if (popup == null) yield break;
        // Its show animation settles first.
        yield return new WaitForSeconds(0.6f);
        if (popup == null || !popup.gameObject.activeInHierarchy) yield break;
        try
        {
            Component body = PopupBodyField?.GetValue(popup) as Component;
            foreach (var pair in new[] { new KeyValuePair<string, UIBButton>("confirm", popup.m_confirmButton), new KeyValuePair<string, UIBButton>("cancel", popup.m_cancelButton),
                new KeyValuePair<string, UIBButton>("okay", popup.m_okayButton) })
            {
                UIBButton button = pair.Value;
                if (button == null || !button.gameObject.activeInHierarchy) continue;
                Camera camera = NativeRunClassicKit.CameraOf(button);
                RunScreenLayout.Box plate = NativeRunClassicKit.Measure(button);
                RunScreenLayout.Box parent = body == null || camera == null ? default : NativeRunClassicKit.Of(NativeRunClassicKit.Drawn(camera, body.gameObject));
                string before = RunAlignment.Line("popup", pair.Key + " '" + NativeRunClassicKit.TextOf(button) + "'", plate,
                    NativeRunClassicKit.Of(NativeButtonKit.LabelRect(button, camera)), parent);
                float moved = NativeButtonKit.CentreLabel(button, camera, new Rect(plate.X, plate.Y, plate.W, plate.H));
                string after = Math.Abs(moved) < 0.5f ? "" : "; words moved " + (int)Math.Round(moved) + "px, now " + NativeRunClassicKit.Of(NativeButtonKit.LabelRect(button, camera));
                if (before.EndsWith(" ok", StringComparison.Ordinal)) log?.LogInfo(before + after); else log?.LogWarning(before + after);
            }
        }
        catch (Exception error) { log?.LogWarning(RunAlignment.Tag + " popup not checked: " + error.Message); }
    }

    internal static void AskToBuy(AdventureDungeonCrawlDisplay display, int index, Action buy)
    {
        try
        {
            if (!Open(out RunEngine engine, out RunState run)) { buy(); return; }
            var page = engine.ShopPage(run);
            if (index < 0 || index >= page.Count) { log?.LogWarning("RUN_SHOP option " + (index + 1) + " is not on the page"); Reopen(display); return; }
            RunShopEntry entry = page[index];
            int gold = engine.Balance(run, entry.Currency);
            DialogManager dialogs = DialogManager.Get();
            if (dialogs == null) { buy(); return; }
            // remix 8.48 (the user: the BUY button was not centred): the popup's buttons checked, and their words centred, once shown.
            AuditPopupSoon(display);
            bool lab = RunShopTabs.IsLab(entry.Tab);
            // remix 8.19: the smithy's and the camp's popups say the place.
            string place = run.Remix.Shop.Place;
            string header = place != null ? RunShopScreen.PlaceTitle(place, Locale) : RunShopScreen.ConfirmHeader(Locale, lab);
            // remix UI v2: the popup shows the card in small at its left; the deck panel is back home for the card's flight.
            if (!NativeRunVisitScreens.FellBack)
            {
                NativeRunVisitKit.HideTip("Card");
                NativeRunVisitKit.HideTip("Option");
                NativeRunVisitKit.DeckPanelHome();
                NativeRunVisitKit.ConfirmCard(display, NativeRunVisitSlots.CardOf(NativeRunVisitSlots.Slot(display?.m_playMat, index)));
            }
            if (!entry.Earn && gold < entry.Price)
            {
                log?.LogInfo("RUN_SHOP " + entry.Card + " costs " + entry.Price + " " + entry.Currency + ", the run has " + gold);
                dialogs.ShowUniquePopup(new AlertPopup.PopupInfo {
                    m_id = PopupId, m_headerText = header,
                    m_text = place != null && RunPlaceIds.All.Contains(place) ? RunPlaceScreen.ShortText(entry.Price, gold, entry.Currency, Locale)
                        : RunShopScreen.ShortText(entry.Price, gold, Locale),
                    m_showAlertIcon = false, m_iconSet = AlertPopup.PopupInfo.IconSet.None,
                    m_responseDisplay = AlertPopup.ResponseDisplay.OK, m_keyboardEscIsCancel = true,
                    m_responseCallback = (response, data) => Reopen(display),
                });
                return;
            }
            string name = Name(entry.Card);
            if (entry.Tab == RunShopTab.Event) { AskEvent(display, run, entry, index, name, buy); return; }
            // remix 8.56: the smithy and the camp ask with their own words (RunShopScreen.ConfirmText), not as a place.
            if (place != null && RunPlaceIds.All.Contains(place)) { AskPlace(display, engine, run, entry, name, gold, buy); return; }
            string affix = entry.Tab == RunShopTab.Affixes ? RunAffixDisplay.PlateName(entry.Item.Affix, 1, Locale) : null;
            dialogs.ShowUniquePopup(new AlertPopup.PopupInfo {
                m_id = PopupId, m_headerText = header,
                m_text = RunShopScreen.ConfirmText(entry.Tab.ToString(), name, affix, entry.Price, gold, Locale, entry.Currency),
                m_showAlertIcon = false, m_iconSet = AlertPopup.PopupInfo.IconSet.None,
                m_responseDisplay = AlertPopup.ResponseDisplay.CONFIRM_CANCEL, m_confirmText = RunShopScreen.BuyLabel(Locale, entry.Tab.ToString()),
                m_cancelText = RunShopScreen.CancelLabel(Locale, entry.Tab.ToString()) ?? NativeStrings.Get("GLOBAL_CANCEL", "Cancel"), m_keyboardEscIsCancel = true,
                m_responseCallback = (response, data) =>
                {
                    if (response == AlertPopup.Response.CONFIRM)
                    {
                        log?.LogInfo("RUN_SHOP " + (entry.Earn ? "selling " : "buying ") + entry.Tab + " " + entry.Card + (affix == null ? "" : " + " + entry.Item.Affix)
                            + " for " + entry.Price + " " + entry.Currency);
                        buy();
                    }
                    else Reopen(display);
                },
            });
        }
        catch (Exception error) { log?.LogWarning("RUN_SHOP purchase not asked: " + error.Message); Reopen(display); }
    }

    // remix 8.54: a deck row of the Remove tab (NativeRunDeckPick): the same popup as its card's, with no option chosen behind it, so No
    // (or a price the gold does not cover) leaves the screen as it is.
    internal static void AskToRemove(AdventureDungeonCrawlDisplay display, RunShopEntry entry, int gold, Action yes)
    {
        DialogManager dialogs = DialogManager.Get();
        if (dialogs == null) { log?.LogWarning("RUN_SHOP no dialogs: " + entry.Card + " not removed"); return; }
        bool pays = RunShopCounter.CanPay(entry.Price, gold, entry.Earn);
        string tab = entry.Tab.ToString();
        AuditPopupSoon(display);
        dialogs.ShowUniquePopup(new AlertPopup.PopupInfo {
            m_id = PopupId, m_headerText = RunShopScreen.ConfirmHeader(Locale, false),
            m_text = pays ? RunShopScreen.ConfirmText(tab, Name(entry.Card), null, entry.Price, gold, Locale, entry.Currency) : RunShopScreen.ShortText(entry.Price, gold, Locale),
            m_showAlertIcon = false, m_iconSet = AlertPopup.PopupInfo.IconSet.None,
            m_responseDisplay = pays ? AlertPopup.ResponseDisplay.CONFIRM_CANCEL : AlertPopup.ResponseDisplay.OK,
            m_confirmText = RunShopScreen.BuyLabel(Locale, tab), m_cancelText = RunShopScreen.CancelLabel(Locale, tab), m_keyboardEscIsCancel = true,
            m_responseCallback = (response, data) => { if (pays && response == AlertPopup.Response.CONFIRM) yes(); },
        });
    }

    // remix 8.19: a place's option: the client's popup asks (what it costs and what paying does); a bet then shows what it
    // brought (the 8.14 screens show no result of their own), and only then is it taken.
    private static void AskPlace(AdventureDungeonCrawlDisplay display, RunEngine engine, RunState run, RunShopEntry entry, string name, int balance, Action buy)
    {
        DialogManager dialogs = DialogManager.Get();
        RunShopItem item = entry.Item;
        string place = run.Remix.Shop.Place;
        string affix = item?.Affix == null || entry.Choice == RunPlaceChoices.Gamble ? null : RunAffixDisplay.PlateName(item.Affix, 1, Locale);
        string other = item?.Target == null || entry.Choice == RunPlaceChoices.Gamble || entry.Choice == RunPlaceChoices.Blessing ? null : Name(item.Target);
        RunSanctuaryOptions sanctuary = engine.Definition.Remix.Places.Sanctuary;
        string blessing = entry.Choice == RunPlaceChoices.Blessing ? RunPlaceScreen.BlessingLabel(item?.Target, sanctuary?.Health ?? 0, Locale) : null;
        dialogs.ShowUniquePopup(new AlertPopup.PopupInfo {
            m_id = PopupId, m_headerText = RunPlaceScreen.Title(place, Locale),
            m_text = RunPlaceScreen.ConfirmText(entry.Choice, name, affix, other, entry.Price, entry.Currency, balance, entry.Amount, blessing, sanctuary?.Fights ?? 3, Locale),
            m_showAlertIcon = false, m_iconSet = AlertPopup.PopupInfo.IconSet.None,
            m_responseDisplay = AlertPopup.ResponseDisplay.CONFIRM_CANCEL, m_confirmText = RunPlaceScreen.BuyLabel(entry.Tab.ToString(), Locale),
            m_cancelText = NativeStrings.Get("GLOBAL_CANCEL", "Cancel"), m_keyboardEscIsCancel = true,
            m_responseCallback = (response, data) =>
            {
                if (response != AlertPopup.Response.CONFIRM) { Reopen(display); return; }
                log?.LogInfo("RUN_PLACE " + place + " " + entry.Tab + " " + entry.Choice + " " + entry.Card + " for " + entry.Price + " " + entry.Currency);
                if (entry.Choice != RunPlaceChoices.Gamble || item == null) { buy(); return; }
                dialogs.ShowUniquePopup(new AlertPopup.PopupInfo {
                    m_id = PopupId, m_headerText = RunPlaceScreen.Title(place, Locale),
                    m_text = RunEventScreen.GambleResult(item.Target, item.Price, item.Affix == null ? null : Name(item.Affix), Locale),
                    m_showAlertIcon = false, m_iconSet = AlertPopup.PopupInfo.IconSet.None,
                    m_responseDisplay = AlertPopup.ResponseDisplay.OK, m_keyboardEscIsCancel = false,
                    m_responseCallback = (ok, okData) => buy(),
                });
            },
        });
    }

    // An event's choice: the character asks; a bet shows what it brought once taken.
    private static void AskEvent(AdventureDungeonCrawlDisplay display, RunState run, RunShopEntry entry, int index, string name, Action buy)
    {
        DialogManager dialogs = DialogManager.Get();
        string title = RunEventScreen.Title(run.Remix.Shop.Event, Locale, run.Remix.Shop.Event == RunEventIds.Boss ? Name(run.Remix.Shop.EventCard) : null);
        dialogs.ShowUniquePopup(new AlertPopup.PopupInfo {
            m_id = PopupId, m_headerText = title, m_text = RunEventScreen.ConfirmText(name, EventLabel(entry), Locale),
            m_showAlertIcon = false, m_iconSet = AlertPopup.PopupInfo.IconSet.None,
            m_responseDisplay = AlertPopup.ResponseDisplay.CONFIRM_CANCEL, m_confirmText = RunEventScreen.AcceptLabel(Locale),
            m_cancelText = NativeStrings.Get("GLOBAL_CANCEL", "Cancel"), m_keyboardEscIsCancel = true,
            m_responseCallback = (response, data) =>
            {
                if (response != AlertPopup.Response.CONFIRM) { Reopen(display); return; }
                log?.LogInfo("RUN_EVENT " + run.Remix.Shop.Event + " " + entry.Choice + " " + entry.Card);
                RunShopItem item = entry.Item;
                // remix UI v2: the result first (what was received, and a bet's outcome), then Continuar takes it.
                string result = entry.Choice == RunEventChoices.Gamble && item != null
                    ? RunEventScreen.GambleResult(item.Target, item.Price, item.Affix == null ? null : Name(item.Affix), Locale)
                    : EventLabel(entry);
                NativeRunEventScreen.ShowResult(display, index, result, buy);
            },
        });
    }

    // ---- The character's voice: once per event shown, from the client's own card (loaded at run time, nothing kept).
    private static string voiced;
    private static readonly System.Reflection.FieldInfo AnnouncerLine = AccessTools.Field(typeof(CardDef), "m_AnnouncerLinePath");
    private static readonly System.Reflection.FieldInfo PlayEffect = AccessTools.Field(typeof(CardDef), "m_PlayEffectDef");
    private static readonly System.Reflection.MethodInfo LoadAndPlay = typeof(SoundManager).GetMethods()
        .FirstOrDefault(m => m.Name == "LoadAndPlay" && m.GetParameters().Length == 1 && m.GetParameters()[0].ParameterType.Name == "AssetReference");
    private static readonly System.Reflection.MethodInfo ToAsset = LoadAndPlay?.GetParameters()[0].ParameterType.GetMethods()
        .FirstOrDefault(m => m.Name == "op_Implicit" && m.GetParameters().Length == 1 && m.GetParameters()[0].ParameterType == typeof(string));

    private static void Voice(RunState run)
    {
        RunShopState shop = run.Remix.Shop;
        string key = run.Seed + "/" + shop.Visit + "/" + shop.Event;
        if (shop.Event == null || shop.EventCard == null || voiced == key) return;
        voiced = key;
        try
        {
            DefLoader.Get()?.LoadCardDefAsync(shop.EventCard, (id, def, user) =>
            {
                try
                {
                    CardDef card = def?.CardDef;
                    string path = AnnouncerLine?.GetValue(card) as string;
                    if (string.IsNullOrEmpty(path))
                    {
                        object effect = PlayEffect?.GetValue(card);
                        var sounds = effect == null ? null : AccessTools.Field(effect.GetType(), "m_SoundSpellPaths")?.GetValue(effect) as IEnumerable<string>;
                        path = sounds?.FirstOrDefault(s => !string.IsNullOrEmpty(s));
                    }
                    SoundManager manager = SoundManager.Get();
                    if (!string.IsNullOrEmpty(path) && manager != null && LoadAndPlay != null && ToAsset != null)
                        LoadAndPlay.Invoke(manager, new[] { ToAsset.Invoke(null, new object[] { path }) });
                    log?.LogInfo("RUN_EVENT voice " + shop.EventCard + ": " + (string.IsNullOrEmpty(path) ? "none" : "played"));
                    def?.Dispose();
                }
                catch (Exception error) { log?.LogInfo("RUN_EVENT no voice for " + shop.EventCard + ": " + error.Message); }
            }, null);
        }
        catch (Exception error) { log?.LogInfo("RUN_EVENT no voice for " + shop.EventCard + ": " + error.Message); }
    }

    internal static string CardName(string cardId) => Name(cardId);

    internal static string Name(string cardId)
    {
        try { return DefLoader.Get()?.GetEntityDef(cardId)?.GetName() ?? cardId; }
        catch (Exception) { return cardId; }
    }

    // A purchase not made leaves the options clickable again (or, without the client's EnableInteraction, the page shows again).
    private static void Reopen(AdventureDungeonCrawlDisplay display)
    {
        try
        {
            AdventureDungeonCrawlPlayMat mat = display == null ? null : display.m_playMat;
            var options = mat == null || RewardOptions == null ? null : RewardOptions.GetValue(mat) as IEnumerable<AdventureDungeonCrawlRewardOption>;
            if (options != null && EnableOption != null)
            {
                foreach (var option in options) if (option != null) EnableOption.Invoke(option, null);
                return;
            }
            if (display != null) Refresh.Invoke(display, null);
        }
        catch (Exception error) { log?.LogWarning("RUN_SHOP options not enabled again: " + error.Message); }
    }

    // ---- The tab buttons.

    private static void StateSet(AdventureDungeonCrawlPlayMat.PlayMatState state)
    {
        try
        {
            RunState shown = null;
            bool showing = state == AdventureDungeonCrawlPlayMat.PlayMatState.SHOWING_OPTIONS && RunScreen() && Open(out _, out shown);
            if (!showing) { HideAll(); return; }
            // remix 8.17: the event character's line is off with the bosses' (RunQuoteRules).
            if (shown?.Remix.Shop.Event != null && !RunQuoteRules.QuotesOff) Voice(shown);
            ShowButtons();
        }
        catch (Exception error) { log?.LogWarning("RUN_SHOP buttons not shown: " + error.Message); HideAll(); }
    }

    // remix UI v2: the visit on screen is the approved mock-up (NativeRunVisitScreens: shop, lab or event); the 8.5 tab
    // stack above Back is gone.
    private static void ShowButtons()
    {
        AdventureDungeonCrawlDisplay display = AdventureDungeonCrawlDisplay.Get();
        if (display == null || !Open(out RunEngine engine, out RunState run)) { HideAll(); return; }
        // remix 8.18: the 8.14 screens unless [Remix] VisitScreensV2 is on (NativeRunVisitMode).
        if (!NativeRunVisitMode.V2) { NativeRunVisitKit.Clear(); NativeRunClassicShop.ShowButtons(display.m_BackButton, engine, run); return; }
        NativeRunClassicShop.HideAll();
        NativeRunVisitScreens.Show(display, engine, run);
    }

    private static void OptionChosen(AdventureDungeonCrawlDisplay __instance)
    {
        try
        {
            AdventureDungeonCrawlPlayMat mat = __instance == null ? null : __instance.m_playMat;
            if (!NativeRunRemixUI.Choosing && mat != null && mat.GetPlayMatState() == AdventureDungeonCrawlPlayMat.PlayMatState.SHOWING_OPTIONS) return;
        }
        catch (Exception) { }
        HideAll();
    }

    // Off the visit: the run screen as the client left it. Between two pages of one visit (Press, ReplaceOffer) only our
    // pieces go (HidePieces).
    internal static void HideAll()
    {
        NativeRunVisitSlots.Where = null;
        NativeRunVisitKit.Clear();
        NativeRunLab.HideAll();
        NativeRunClassicShop.HideAll();
    }

    internal static void HidePieces() => NativeRunVisitKit.Clear(true);

    private static bool RunScreen() => Actions != null && AdventureDungeonCrawlDisplay.Get() != null
        && NativeRunModes.OwnsKey((GameSaveKeyId)ServerKey.GetValue(null));

    // A tab or a page: the run changes and is saved, the plugin serves it again and the display re-reads it (as Reroll):
    // the options on screen play out, then the new page comes in (NativeRunRemixUI.ReplaceOffer).
    internal static void Press(string what, Func<bool> change)
    {
        if (busy || NativeRunRemixUI.Choosing) return;
        busy = true;
        bool replaced = false;
        try
        {
            AdventureDungeonCrawlDisplay display = AdventureDungeonCrawlDisplay.Get();
            var key = (GameSaveKeyId)ServerKey.GetValue(null);
            if (display == null || !NativeRunModes.OwnsKey(key)) return;
            if (!change()) { log?.LogInfo("RUN_SHOP " + what + " refused by the run"); return; }
            NativeRunOfferAuras.PageTurned();   // remix 8.43: the page it brings shows its cards at once
            NativeRunModes.Serve(key, GameSaveDataManager.Get().ApplyGameSaveDataUpdate);
            busy = false;
            replaced = NativeRunRemixUI.ReplaceOffer(display, "shop " + what);
            if (!replaced) Refresh.Invoke(display, null);
            log?.LogInfo("RUN_SHOP " + what + " shown");
        }
        catch (Exception error) { log?.LogError("RUN_SHOP " + what + " failed: " + error); }
        finally
        {
            busy = false;
            // After a replace the next page's StateSet shows them again.
            try { if (IsOpen && !replaced) ShowButtons(); } catch (Exception) { }
        }
    }
}
