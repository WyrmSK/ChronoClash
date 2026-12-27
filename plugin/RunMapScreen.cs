using System;
using System.Collections.Generic;

// remix 8.9: the run map's node types and their texts (NativeRunMap draws them on the client's own map screen). Client-free, so
// native-bindings-logic tests it. Each kind of node (RunMapKind) is a node type this plugin adds to the client's table of map node
// types, with its icon (a visual the client's map screen already has), its tooltip and its button text, in Spanish or English.
// remix 8.19: every kind's coin is one entry of Coins; a new kind of node is one entry there (a visit: RunMapCoin.Visit).
// remix 8.19 coins: a visit can name a card whose portrait its coin shows, muted (RunMapCoin.WithPortrait); fights show their boss in
// full colour. NativeRunMap and NativeRunMapProbe load the portraits from the user's client and fall back to the borrowed visual.
internal sealed class RunMapCoin
{
    // The map screen's icon (its NodeVisualId) and the client's boss type (LettuceMapBossType; "NONE" for a node that is no fight).
    internal string Visual, BossType = "NONE";
    internal string HeaderEs, HeaderEn, BodyEs, BodyEn, PlayEs = "", PlayEn = "";
    // Layout 2's way through a visit to the fight of its row (a "route"), with texts of its own; null: the kind has none.
    internal RunMapCoin Route;
    // remix 8.19 coins: the card whose portrait a visit's coin shows (its card id), loaded from the user's own client at run time
    // as the game loads a card's art; nothing is extracted. Null: the coin shows Visual. A fight shows its own boss instead.
    internal string Portrait;

    // A fight's coin: the client's own Play button.
    internal static RunMapCoin Fight(string visual, string bossType, string headerEs, string headerEn, string bodyEs, string bodyEn) =>
        new RunMapCoin { Visual = visual, BossType = bossType, HeaderEs = headerEs, HeaderEn = headerEn, BodyEs = bodyEs, BodyEn = bodyEn };

    // A visit's coin: its button enters it.
    internal static RunMapCoin Visit(string visual, string headerEs, string headerEn, string bodyEs, string bodyEn, string playEs = "Entrar", string playEn = "Enter") =>
        new RunMapCoin { Visual = visual, HeaderEs = headerEs, HeaderEn = headerEn, BodyEs = bodyEs, BodyEn = bodyEn, PlayEs = playEs, PlayEn = playEn };

    internal RunMapCoin WithRoute(string headerEs, string headerEn, string bodyEs, string bodyEn)
    {
        Route = new RunMapCoin { Visual = Visual, BossType = BossType, HeaderEs = headerEs, HeaderEn = headerEn, BodyEs = bodyEs, BodyEn = bodyEn, PlayEs = PlayEs, PlayEn = PlayEn };
        return this;
    }

    internal RunMapCoin WithPortrait(string cardId)
    {
        Portrait = cardId;
        return this;
    }
}

internal static class RunMapScreen
{
    // The ids of the node types added to the client's table (its own go up to the 80s).
    internal const int FirstTypeId = 9101;

    // remix 8.12: the visits on the row of a fight (layout version 2) are the way to it through the visit ("route"): they have
    // node types of their own, with their own texts, past the plain ones (far enough that new kinds never reach them).
    internal const int RouteTypeOffset = 100;

    internal static int TypeId(RunMapKind kind, bool route = false) => FirstTypeId + (int)kind + (route ? RouteTypeOffset : 0);

    // The client only draws the visuals its own node types use (its DBF lists BOSS, FINAL_BOSS, ELITE_BOSS, MYSTERY, CAMPFIRE,
    // HEALER, BOSS_RUSH and the three OPPORTUNITY_* boons, which are Mercenaries role arrows), so these are borrowed: a fight is the
    // client's boss coin (the last one its final boss, an elite and an enhanced boss its elite coin), the shop the campfire (the camp
    // where the visitors are), the lab the spirit healer (potions), the event the question mark; the start, already done, is a plain
    // boss coin with its check mark. The optional fight is a plain boss coin, told apart by its tooltip.
    internal static readonly IReadOnlyDictionary<RunMapKind, RunMapCoin> Coins = new Dictionary<RunMapKind, RunMapCoin> {
        { RunMapKind.Start, RunMapCoin.Fight("BOSS", "NONE", "Inicio", "Start", "Tu camino empieza acá.", "Your path starts here.") },
        { RunMapKind.Fight, RunMapCoin.Fight("BOSS", "NORMAL_BOSS", "Combate", "Fight", "Vencé al jefe de la ronda para seguir.", "Beat the round's boss to go on.") },
        { RunMapKind.FinalBoss, RunMapCoin.Fight("FINAL_BOSS", "FINAL_BOSS", "Jefe final", "Final boss", "Vencelo para ganar la run.", "Beat it to win the run.") },
        { RunMapKind.Elite, RunMapCoin.Fight("ELITE_BOSS", "ELITE_BOSS", "Élite", "Elite",
            "Más duro que un jefe común. Paga más oro y una reliquia.", "Tougher than a boss. Pays more gold and a relic pick.") },
        { RunMapKind.Optional, RunMapCoin.Fight("BOSS", "NORMAL_BOSS", "Pelea opcional", "Optional fight", "Oro y botín. No avanza la ronda.", "Gold and loot. It does not advance the round.") },
        // remix 8.19: the enhanced boss (RunMapRules: more Health, mana, affixes and a better deck; pays a legendary relic, remix 8.53).
        { RunMapKind.Enhanced, RunMapCoin.Fight("ELITE_BOSS", "ELITE_BOSS", "Élite", "Elite",
            "Más fuerte en todo. Paga reliquia legendaria y una activa.", "Stronger all around. Pays a Legendary and an active relic.") },
        { RunMapKind.Shop, RunMapCoin.Visit("CAMPFIRE", "Tienda", "Shop", "Comprá cartas o sacá una de tu mazo.", "Buy cards or take one out of your deck.")
            .WithRoute("Tienda y combate", "Shop, then fight", "Pasá por la tienda y después enfrentá al jefe.", "Visit the shop, then face the boss.")
            .WithPortrait("EX1_095") },   // Gadgetzan Auctioneer, the shop's merchant (remix 8.20: the campfire is the camp's)
        // remix 8.20: the lab shows a lab (its route keeps the borrowed visual).
        { RunMapKind.Lab, RunMapCoin.Visit("HEALER", "Laboratorio", "Lab", "Fabricá, desencantá y duplicá cartas con tu oro.", "Craft, disenchant and duplicate cards with your gold.")
            .WithRoute("Laboratorio y combate", "Lab, then fight", "Pasá por el laboratorio y después enfrentá al jefe.", "Visit the lab, then face the boss.")
            .WithPortrait("BOT_288") },   // Lab Recruiter
        { RunMapKind.Event, RunMapCoin.Visit("MYSTERY", "Evento", "Event", "Algo pasa en el camino.", "Something happens on the road.", "Ver", "See")
            .WithRoute("Evento y combate", "Event, then fight", "Vivís un evento y después enfrentás al jefe.", "Go through an event, then face the boss.") },
        // remix 8.19: the smithy the boss-rush coin (the visual no other node uses); the camp the campfire, the shop's own, told apart
        // by its tooltip (the client draws no other visual: the rest are fights' or role boons).
        // remix 8.19 coins: these visits show a card's portrait (Portrait) in the visits' muted colour; the borrowed visual is the
        // fallback when the portrait cannot be loaded. remix 8.20: the camp and the event keep their borrowed visual.
        { RunMapKind.Smithy, RunMapCoin.Visit("BOSS_RUSH", "Herrería", "Smithy", "Hacé innata una carta, abaratala o abaratá tu poder.", "Make a card innate or cheaper, or your Hero Power cheaper.")
            .WithPortrait("EX1_402") },   // Armorsmith
        // remix 8.20: the camp shows the client's own campfire coin (a real campfire), no card.
        { RunMapKind.Camp, RunMapCoin.Visit("CAMPFIRE", "Campamento", "Camp", "Sacá una carta del mazo o abaratá tu poder de héroe.", "Remove a card or make your Hero Power cheaper.") },
        // remix 8.19: the places (RunPlaces.cs). The tavern is a camp too, the sanctuary a spirit healer, the black market and the library
        // the question mark (the events' visual, which new runs no longer show).
        { RunMapKind.Market, RunMapCoin.Visit("MYSTERY", "Mercado negro", "Black market", "Cartas de otras clases y tesoros por maldiciones o vida.", "Other classes' cards and treasures, for curses or Health.")
            .WithPortrait("TRL_096") },   // Griftah (remix 8.20; was Underbelly Fence)
        { RunMapKind.Library, RunMapCoin.Visit("MYSTERY", "Biblioteca prohibida", "Forbidden library", "Cartas de otras clases, de común a legendaria.", "Cards of other classes, common to legendary.")
            .WithPortrait("DAL_735") },   // Dalaran Librarian
        { RunMapKind.Tavern, RunMapCoin.Visit("CAMPFIRE", "Taberna", "Tavern", "Apuestas, trueques y un forastero con ofertas.", "Bets, trades and a stranger with offers.")
            .WithPortrait("EX1_049") },   // Youthful Brewmaster
        { RunMapKind.Sanctuary, RunMapCoin.Visit("HEALER", "Santuario", "Sanctuary", "Una bendición o una purificación.", "A blessing or a purification.")
            .WithPortrait("DRG_258") },   // Sanctuary
        // remix 9.3: the training, between the first two fights.
        { RunMapKind.Training, RunMapCoin.Visit("MYSTERY", "Entrenamiento", "Training", "Elegí un poder de héroe especial o seguí con el tuyo.", "Pick a special Hero Power, or keep your own.")
            .WithPortrait("SCH_507") },   // Instructor Fireheart
    };

    // A kind with no entry (none should be: the tests check every kind has one) shows as a question mark with its name.
    private static RunMapCoin Coin(RunMapKind kind, bool route = false)
    {
        RunMapCoin coin = Coins.TryGetValue(kind, out RunMapCoin found) ? found
            : RunMapCoin.Visit("MYSTERY", kind.ToString(), kind.ToString(), kind.ToString(), kind.ToString());
        return route && coin.Route != null ? coin.Route : coin;
    }

    // Whether a node of this kind has a "route" type besides its plain one: the visits of layout 2.
    internal static bool HasRoute(RunMapKind kind) => Coins.TryGetValue(kind, out RunMapCoin coin) && coin.Route != null;

    internal static bool IsSpanish(string locale) => locale != null && locale.StartsWith("es", StringComparison.Ordinal);

    // The map screen's icon of a node (its NodeVisualId): the borrowed visual, which a coin with no portrait shows.
    internal static string Visual(RunMapKind kind) => Coin(kind).Visual;

    // remix 8.19 coins: a coin showing a card's portrait is the client's plain boss coin, the visual that draws the coin's portrait
    // material (the start's coin shows the player's hero the same way, as a node that is no fight).
    internal const string PortraitVisual = "BOSS";

    // The card id of a visit's portrait; null for a kind that shows its borrowed visual (or, a fight, its boss).
    internal static string PortraitCard(RunMapKind kind) => Coins.TryGetValue(kind, out RunMapCoin coin) ? coin.Portrait : null;

    // The icon of a node whose portrait is (portraitShown) or is not loaded: a visit with its portrait is the plain boss coin
    // carrying it; anything else, and a visit whose portrait could not be loaded, its borrowed visual.
    internal static string Visual(RunMapKind kind, bool portraitShown) => portraitShown && PortraitCard(kind) != null ? PortraitVisual : Visual(kind);

    // A coin with a portrait (every fight's boss, a visit's card) shows it face up while its node is still locked: the client turns
    // a locked coin face down unless its node type always shows its boss (AlwaysShowBossPreview, only for boss types).
    internal static bool FaceUp(RunMapKind kind) => RunMapKinds.IsFight(kind) || PortraitCard(kind) != null;

    // The kind of one of the run map's node types (TypeId, plain or route); false for the client's own types.
    internal static bool KindOf(int typeId, out RunMapKind kind)
    {
        int index = typeId - FirstTypeId;
        if (index >= RouteTypeOffset) index -= RouteTypeOffset;
        kind = (RunMapKind)index;
        return index >= 0 && Enum.IsDefined(typeof(RunMapKind), kind) && (typeId - FirstTypeId < RouteTypeOffset || HasRoute(kind));
    }

    // The client's boss type of a fight node (LettuceMapBossType); "NONE" for the nodes that are not fights.
    internal static string BossType(RunMapKind kind) => RunMapKinds.IsFight(kind) ? Coin(kind).BossType : "NONE";

    internal static bool UsesGameplayScene(RunMapKind kind) => RunMapKinds.IsFight(kind);

    internal static string Header(RunMapKind kind, string locale, bool route = false)
    {
        if (PluginText.IsChinese(locale))
            return PluginText.Get(locale, "run.map." + kind + (route ? ".route" : "") + ".header", Coin(kind, route).HeaderEn);
        return IsSpanish(locale) ? Coin(kind, route).HeaderEs : Coin(kind, route).HeaderEn;
    }

    internal static string Body(RunMapKind kind, string locale, bool route = false)
    {
        if (PluginText.IsChinese(locale))
        {
            // What Balance tells otherwise (RunTipRules.Balanced).
            if (RemixMode.Balanced && kind == RunMapKind.Enhanced)
                return PluginText.Get(locale, "run.map.enhanced.balanced", "Tougher. Pays an active relic; its relics are Legendary.");
            if (RemixMode.Balanced && kind == RunMapKind.Lab && !route)
                return PluginText.Get(locale, "run.map.lab.balanced", "Duplicate cards with your gold, or disenchant one.");
            return PluginText.Get(locale, "run.map." + kind + (route ? ".route" : "") + ".body", Coin(kind, route).BodyEn);
        }
        // What Balance tells otherwise (RunTipRules.Balanced).
        if (RemixMode.Balanced && kind == RunMapKind.Enhanced)
            return IsSpanish(locale) ? "Más duro. Paga una activa; sus reliquias son legendarias." : "Tougher. Pays an active relic; its relics are Legendary.";
        if (RemixMode.Balanced && kind == RunMapKind.Lab && !route)
            return IsSpanish(locale) ? "Duplicá cartas con tu oro o desencantá una." : "Duplicate cards with your gold, or disenchant one.";
        return IsSpanish(locale) ? Coin(kind, route).BodyEs : Coin(kind, route).BodyEn;
    }

    // The button of a visit node (a fight's button is the client's own Play).
    internal static string Play(RunMapKind kind, string locale) => RunMapKinds.IsFight(kind) || kind == RunMapKind.Start ? ""
        : PluginText.IsChinese(locale) ? PluginText.Get(locale, "run.map." + kind + ".play", Coin(kind).PlayEn)
        : IsSpanish(locale) ? Coin(kind).PlayEs : Coin(kind).PlayEn;
}
