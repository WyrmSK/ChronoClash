using System;
using System.Collections.Generic;
using System.Linq;
using BepInEx.Logging;
using UnityEngine;
using ScreenBox = RunVisitLayout.Box;

// remix 8.22: the run's relics in the empty strips beside the board of a run fight (RunRelicStrips holds the rules: which
// relics, where, how large). Not live-tested.
//
// - What: NativeRunModes.StartFight stages the fight's two loadouts (Stage): the player's (the run's passive treasures) and the
//   boss's (its relics and the run's treasures it holds, remix 8.19). Each relic is the client's own hand card actor of its
//   card (ActorNames.GetHandActor, loaded as the client loads a card: NativeRewardUI.LoadRaw, then the card's art with
//   DefLoader.LoadCardDefAsync, as the visit kit's portraits load theirs), so its name and text are the client's, in the game's
//   language, with the remix's own relic faces (NativeRunAffixDisplay keeps them on the card definitions through the fight).
//   Nothing is drawn or shipped by us.
// - When: in the fight's game scene once the mulligan is over, until the game is over (and never outside a run fight). The
//   heroes' places are measured then, the coins are laid out (RunRelicStrips.LayCoins, 9.19; before, 8.22's strips) and one
//   RUN_RELIC_STRIPS line says what went where; laid out again only when the screen size changes.
// - Where: on the board's camera, at the depth of the player's hand (above the table), each card turned to face the camera;
//   the mouse over one shows it large in its strip, a little nearer the camera (RunRelicStrips.Hover, Big).
// - The cards take no input: their colliders and click handlers are removed, so the board's own input never meets them.
// - remix 8.80 (the user): a visit (shop, library, lab, smithy) shows the run's relics in the left strip too (Beside, called once
//   its page is laid out; Away when it ends), in front of the box's frame.
// - remix 9.8 (the user): an offer (the draft, a card pick, a relic) shows them in the same place (BesideOffer), once its cards have landed.
// - remix 9.19 (the user's layout B): in a fight each relic is a round coin (NativeBoardCoin: the client's weapon circle with the relic's
//   art) in a cluster beside its hero (RunRelicStrips.LayCoins), at the hand's depth, lying as a weapon lies on the board. Only the
//   heroes' places are measured, so the coins stand still from one pass to the next and show with any number of relics on any screen
//   (8.22's strips measured the name plates too, LISTA-BUGS 9). The mouse over a coin shows the relic's card large beside the cluster.
//   A coin pulses, with a golden coin behind it as its halo, when a block of the game comes from its relic or from what its relic
//   made (RunRelicStrips.Fired). The visits and offers keep their strip of cards.
// - A fight's large card shows its damage as it stands now (RunRelicText): its owner's Spell Damage is read from the client's own
//   player, on each hover and while it lasts, and the client's own text builder writes the number.
// Anything that fails turns the strips off for the fight, with one warning; the match goes on.
internal static class NativeRunRelicStrips
{
    private static ManualLogSource log;
    private static RelicStripHost host;

    internal static void Install(ManualLogSource logger) => log = logger;

    // The fight about to start (NativeRunModes.StartFight): its two loadouts. Called again for the next fight; Clear on failure.
    internal static void Stage(string fight, IEnumerable<string> playerLoadout, IEnumerable<string> bossLoadout)
    {
        try
        {
            Clear();
            List<string> player = RunRelicStrips.Relics(playerLoadout), boss = RunRelicStrips.Relics(bossLoadout);
            log?.LogInfo(RunRelicStrips.Tag + " fight " + fight + " staged: player " + (player.Count == 0 ? "none" : string.Join(",", player))
                + ", boss " + (boss.Count == 0 ? "none" : string.Join(",", boss)));
            if (player.Count + boss.Count == 0) return;
            var root = new GameObject("SoloStoneRelicStrips");
            UnityEngine.Object.DontDestroyOnLoad(root);
            host = root.AddComponent<RelicStripHost>();
            host.Begin(fight, player, boss);
        }
        catch (Exception error) { log?.LogWarning(RunRelicStrips.Tag + " not staged: " + error.Message); }
    }

    internal static void Clear()
    {
        try { if (host != null) UnityEngine.Object.Destroy(host.gameObject); } catch (Exception) { }
        host = null;
    }

    // The run screen's visit, laid out on `panelLeft` and to its right: the run's relics beside it. Every page calls it again.
    private static RelicStripHost visit;

    internal static void Beside(AdventureDungeonCrawlDisplay display, RunState run, float panelLeft)
    {
        try
        {
            List<string> relics = RunRelicStrips.Relics(run?.Passives);
            if (visit != null && !visit.Holds(display, relics)) { UnityEngine.Object.Destroy(visit.gameObject); visit = null; }
            if (display == null || relics.Count == 0) return;
            if (visit == null)
            {
                var root = new GameObject("SoloStoneRelicStripVisit");
                UnityEngine.Object.DontDestroyOnLoad(root);
                visit = root.AddComponent<RelicStripHost>();
                visit.BeginVisit(display, relics);
            }
            visit.Rest(panelLeft);
        }
        catch (Exception error) { log?.LogWarning(RunRelicStrips.Tag + " not shown beside the visit: " + error.Message); }
    }

    // An offer with no page of ours around it: the panel is the one a visit has, measured on the offer's own cards. They stay
    // while one offer follows another, and go with the play mat's options (OfferGone).
    private static int offers;

    internal static void BesideOffer(AdventureDungeonCrawlDisplay display, RunState run)
    {
        int me = ++offers;
        if (display == null || RunRelicStrips.Relics(run?.Passives).Count == 0) { Away(); return; }
        try
        {
            display.StartCoroutine(NativeRunClassicKit.Settled(display, cards =>
            {
                if (me != offers || cards.Empty || display != AdventureDungeonCrawlDisplay.Get() || NativeRunShop.IsOpen) return;
                RunScreenLayout.Box back = display.m_BackButton == null ? default : NativeRunClassicKit.Measure(display.m_BackButton);
                Beside(display, run, RunRelicStrips.OfferLeft(cards, NativeRunClassicKit.Title(display), back.H > 0 ? back.H : cards.H * 0.1f));
            }));
        }
        catch (Exception error) { log?.LogWarning(RunRelicStrips.Tag + " not shown beside the offer: " + error.Message); }
    }

    internal static void OfferGone() { offers++; Away(); }

    internal static void Away() { if (visit != null) visit.Rest(null); }

    internal static void Info(string text) => log?.LogInfo(text);
    internal static void Warn(string text) => log?.LogWarning(text);
}

// One fight's relic cards: made once, laid out once the mulligan is over, shown large under the mouse.
internal sealed class RelicStripHost : MonoBehaviour
{
    private sealed class Relic
    {
        internal string Side, Card;
        internal int Index;
        internal GameObject Piece;
        internal Actor Actor;
        internal DefLoader.DisposableCardDef Def;
        internal bool Ready, Failed, Refreshed;
        // What its text's damage number was last raised by.
        internal RunRelicText.Raise Raised;
        // The scale it came with, so every placing starts from the same size.
        internal Vector3 Natural;
        // remix 9.19: its coin in a fight, the golden one behind it while it pulses, their sizes, and when its pulse began (-1: none).
        internal GameObject Coin, Halo;
        internal bool CoinFailed;
        internal Vector3 CoinNatural, CoinScale, HaloNatural;
        internal float PulseAt = -1;
        internal IDisposable Picture;
    }

    // How long the cards may take to load before the strips are laid out with the ones that came.
    private const float LoadWait = 10f;
    // The large card's depth against the small ones' (nearer the camera, so it draws over its neighbours).
    private const float Nearer = 0.94f;

    private string fight;
    private List<string> player, boss;
    private readonly List<Relic> relics = new List<Relic>();
    private bool made, broken, shown;
    private float madeAt;
    private RunRelicStrips.Layout layout;
    private int laidW, laidH, laidReady;
    private Camera view;
    private float depth;
    private Quaternion facing;
    private int layer;
    private int hoverPlayer = -1, hoverBoss = -1;

    internal void Begin(string id, List<string> playerRelics, List<string> bossRelics)
    {
        fight = id;
        player = playerRelics;
        boss = bossRelics;
    }

    // ---- The run screen's visit (remix 8.80): the same cards and the same strip, with no board to measure.

    private AdventureDungeonCrawlDisplay visitOn;
    private bool onVisit;
    private float? panelLeft;
    private string lastLine;

    internal void BeginVisit(AdventureDungeonCrawlDisplay display, List<string> relicsHeld)
    {
        Begin("visit", relicsHeld, new List<string>());
        visitOn = display;
        onVisit = true;
    }

    internal bool Holds(AdventureDungeonCrawlDisplay display, List<string> relicsHeld) => visitOn == display && player.SequenceEqual(relicsHeld);

    // A page at rest (null: no visit on screen): laid out again, for the camera may have moved since.
    internal void Rest(float? left) { panelLeft = left; if (left != null) layout = null; }

    private void Visit()
    {
        if (visitOn == null) { Destroy(gameObject); return; }
        if (panelLeft == null || !visitOn.gameObject.activeInHierarchy || !SceneMgr.IsInitialized() || SceneMgr.Get().IsTransitioning()) { Show(false); return; }
        if (!RunRelicStrips.LayVisit(Screen.width, Screen.height, player, panelLeft.Value).Player.Shown) { Show(false); return; }
        if (!made)
        {
            Actor model = NativeRunClassicKit.Options(visitOn).Where(o => o != null && o.gameObject.activeInHierarchy)
                .Select(o => o.GetComponentInChildren<Actor>()).FirstOrDefault(a => a != null);
            if (model != null) Make(model);
            return;
        }
        if (relics.Any(r => !r.Ready && !r.Failed) && Time.realtimeSinceStartup - madeAt < LoadWait) return;
        if (layout == null || laidW != Screen.width || laidH != Screen.height || relics.Count(r => r.Ready) != laidReady)
        {
            if (!LayVisit()) return;
        }
        Show(true);
        Hover();
    }

    private bool LayVisit()
    {
        view = CameraUtils.FindFirstByLayerMask(1 << layer);
        if (view == null || visitOn.m_BackButton == null) return false;
        float cards = view.WorldToScreenPoint(visitOn.m_BackButton.transform.position).z, frame = float.MaxValue;
        if (!(cards > 0)) return false;
        // The box's frame covers the sides of a wide screen: the relics stand in front of its nearest point.
        foreach (Renderer r in FindObjectsOfType<Renderer>())
        {
            if (!r.enabled || !r.name.StartsWith("TheBox_Frame", StringComparison.Ordinal) || (view.cullingMask & (1 << r.gameObject.layer)) == 0) continue;
            for (int i = 0; i < 8; i++)
            {
                Vector3 corner = r.bounds.center + Vector3.Scale(r.bounds.extents, new Vector3((i & 1) == 0 ? -1 : 1, (i & 2) == 0 ? -1 : 1, (i & 4) == 0 ? -1 : 1));
                frame = Mathf.Min(frame, view.WorldToScreenPoint(corner).z);
            }
        }
        depth = RunRelicStrips.InFront(cards, frame, view.nearClipPlane);
        float aspect = Aspect();
        layout = RunRelicStrips.LayVisit(Screen.width, Screen.height, player, panelLeft.Value, aspect);
        string line = PutAll() + " cards' depth " + cards.ToString("0.00") + " frame's " + (frame == float.MaxValue ? "none" : frame.ToString("0.00"));
        if (line != lastLine) { lastLine = line; NativeRunRelicStrips.Info(line); }
        return true;
    }

    private void Update()
    {
        if (broken) return;
        try
        {
            if (onVisit) { Visit(); return; }
            if (!NativeRunModes.OwnsMatch) { Destroy(gameObject); return; }
            GameState state = GameState.Get();
            bool gameplay = SceneMgr.IsInitialized() && SceneMgr.Get().GetMode() == SceneMgr.Mode.GAMEPLAY && !SceneMgr.Get().IsTransitioning();
            Actor hero = state?.GetFriendlySidePlayer()?.GetHeroCard()?.GetActor();
            // remix 9.20: the mulligan's manager too (the coins showed through the mulligan, went, and came back).
            if (!gameplay || state == null || state.IsGameOver() || state.IsMulliganPhase() || state.IsMulliganManagerActive() || hero == null) { Show(false); return; }
            if (!made) { Make(hero); return; }
            if (relics.Any(r => !r.Ready && !r.Failed) && Time.realtimeSinceStartup - madeAt < LoadWait) return;
            // Laid out once; again for a new screen size, or for a card that came after the wait.
            if (layout == null || laidW != Screen.width || laidH != Screen.height || relics.Count(r => r.Ready) != laidReady)
            {
                if (!Lay(state, hero)) return;
            }
            Show(true);
            Hover();
            Fire(state);
            Pulse();
        }
        catch (Exception error) { Break(error); }
    }

    // ---- The cards: the client's hand card actor of each relic.

    private void Make(Actor hero)
    {
        made = true;
        madeAt = Time.realtimeSinceStartup;
        // The hero's turn on the board (face up, never flipped or moving, unlike a card being drawn or an exhausted hero power):
        // where Pose starts from, so the card's face side is the one the camera sees.
        facing = hero.transform.rotation;
        layer = hero.gameObject.layer;
        Dictionary<string, EntityDef> defs = DefLoader.Get()?.GetAllEntityDefs();
        var sides = new[] { new KeyValuePair<string, List<string>>("player", player), new KeyValuePair<string, List<string>>("boss", boss) };
        foreach (var side in sides)
            for (int i = 0; i < side.Value.Count; i++)
            {
                var relic = new Relic { Side = side.Key, Card = side.Value[i], Index = i };
                relics.Add(relic);
                // The cache, not GetEntityDef: that raises a client fatal error for an unknown id.
                if (defs == null || !defs.TryGetValue(relic.Card, out EntityDef def) || def == null)
                {
                    relic.Failed = true;
                    NativeRunRelicStrips.Warn(RunRelicStrips.Tag + " " + relic.Card + ": the client has no such card");
                    continue;
                }
                try { Load(relic, def, hero.gameObject.layer); }
                catch (Exception error) { relic.Failed = true; NativeRunRelicStrips.Warn(RunRelicStrips.Tag + " " + relic.Card + " not loaded: " + error.Message); }
            }
    }

    private void Load(Relic relic, EntityDef def, int layer)
    {
        string path = ActorNames.GetHandActor(def, TAG_PREMIUM.NORMAL);
        if (string.IsNullOrEmpty(path)) throw new InvalidOperationException("no hand card actor for " + def.GetCardType());
        NativeRewardUI.LoadRaw(path, raw =>
        {
            try
            {
                if (this == null || raw == null) { relic.Failed = true; return; }
                GameObject piece = Instantiate(raw, transform);
                piece.name = "SoloStoneRelic " + relic.Side + " " + relic.Card;
                foreach (var behaviour in piece.GetComponentsInChildren<MonoBehaviour>(true))
                    if (behaviour != null && (behaviour is PegUIElement || behaviour.GetType().Name == "CardSelectionHandler")) DestroyImmediate(behaviour);
                foreach (var collider in piece.GetComponentsInChildren<Collider>(true)) DestroyImmediate(collider);
                ProfileFormKit.SetLayer(piece, layer);
                piece.SetActive(false);
                Actor actor = piece.GetComponent<Actor>() ?? throw new InvalidOperationException(path + " has no Actor");
                relic.Piece = piece;
                relic.Actor = actor;
                relic.Natural = piece.transform.localScale;
                actor.SetEntityDef(def);
                actor.SetPremium(TAG_PREMIUM.NORMAL);
                DefLoader.Get().LoadCardDefAsync(relic.Card, (id, cardDef, data) =>
                {
                    try
                    {
                        if (this == null || relic.Actor == null) { cardDef?.Dispose(); return; }
                        relic.Def = cardDef;
                        relic.Actor.SetCardDef(cardDef);
                        relic.Actor.UpdateAllComponents();
                        relic.Ready = true;
                    }
                    catch (Exception error) { relic.Failed = true; NativeRunRelicStrips.Warn(RunRelicStrips.Tag + " " + relic.Card + " not shown: " + error.Message); }
                }, null);
            }
            catch (Exception error) { relic.Failed = true; NativeRunRelicStrips.Warn(RunRelicStrips.Tag + " " + relic.Card + " not made: " + error.Message); }
        });
    }

    // ---- The layout: the heroes' places measured, the coins on their boxes, one line for the log.

    // How a coin lies: as the player's weapon lies on the board.
    private Quaternion lying = Quaternion.identity;

    private bool Lay(GameState state, Actor hero)
    {
        view = CameraUtils.FindFirstByLayerMask(1 << hero.gameObject.layer) ?? Camera.main;
        if (view == null) return false;
        Player friendly = state.GetFriendlySidePlayer(), opposing = state.GetOpposingSidePlayer();
        // The hand's depth (cards above the table); the hero's when there is no hand.
        Transform hand = friendly?.GetHandZone()?.transform;
        depth = view.WorldToScreenPoint(hand != null ? hand.position : hero.transform.position).z;
        if (!(depth > 0)) depth = view.WorldToScreenPoint(hero.transform.position).z;
        if (!(depth > 0)) return false;
        ZoneWeapon weapon = friendly?.GetWeaponZone();
        if (weapon != null) lying = Quaternion.Euler(weapon.transform.localEulerAngles);
        // A hero's place is its zone's, which never moves (its actor does, when it attacks).
        ScreenBox HeroAt(Player who)
        {
            Zone zone = who?.GetHeroCard()?.GetZone();
            if (zone == null) return default;
            Vector3 at = view.WorldToScreenPoint(zone.transform.position);
            return at.z > 0 ? ScreenBox.FromCenter(at.x, at.y, 1, 1) : default;
        }
        float aspect = Aspect();
        layout = RunRelicStrips.LayCoins(Screen.width, Screen.height, player, boss, HeroAt(friendly), HeroAt(opposing), aspect);
        NativeRunRelicStrips.Info(PutAll() + " card aspect " + aspect.ToString("0.00"));
        return true;
    }

    // Every loaded card on its box of `layout`; the log's line of what went where.
    private string PutAll()
    {
        laidW = Screen.width;
        laidH = Screen.height;
        laidReady = relics.Count(r => r.Ready);
        hoverPlayer = hoverBoss = -1;
        foreach (Relic relic in relics)
        {
            if (relic.Piece != null) relic.Piece.SetActive(false);
            if (relic.Coin != null) relic.Coin.SetActive(false);
            if (relic.Halo != null) relic.Halo.SetActive(false);
        }
        var landed = new Dictionary<string, ScreenBox>(StringComparer.Ordinal);
        foreach (Relic relic in relics)
        {
            RunRelicStrips.Side side = SideOf(relic);
            if (relic.Piece == null || !relic.Ready || !side.Shown) continue;
            if (!side.Coins) { landed[relic.Side + ":" + relic.Card] = Put(relic, side.Tiles[relic.Index], depth); continue; }
            if (MakeCoin(relic)) landed[relic.Side + ":" + relic.Card] = PutCoin(relic, side.Tiles[relic.Index]);
        }
        shown = true;
        var notReady = relics.Where(r => !r.Ready).Select(r => r.Card + (r.Failed ? " (failed)" : " (still loading)")).ToList();
        return RunRelicStrips.Line(fight, layout, landed) + (notReady.Count == 0 ? "" : " | not shown: " + string.Join(", ", notReady))
            + " | camera " + view.name + " depth " + depth.ToString("0.00");
    }

    private RunRelicStrips.Side SideOf(Relic relic) => relic.Side == "player" ? layout.Player : layout.Boss;

    // A loaded card's width over its height, facing the camera at its natural size.
    private float Aspect()
    {
        Relic sample = relics.FirstOrDefault(r => r.Ready && r.Piece != null);
        if (sample == null) return RunRelicStrips.CardAspect;
        sample.Piece.SetActive(true);
        sample.Piece.transform.localScale = sample.Natural;
        Pose(sample.Piece, view.pixelWidth / 2f, view.pixelHeight / 2f, depth);
        ScreenBox box = NativeRunVisitKit.Measure(view, sample.Piece);
        sample.Piece.SetActive(false);
        return box.Empty ? RunRelicStrips.CardAspect : box.W / box.H;
    }

    // The card on a screen box: faced to the camera, at the box's centre at `z`, scaled to its height, centred on what it draws.
    private ScreenBox Put(Relic relic, ScreenBox want, float z)
    {
        GameObject piece = relic.Piece;
        piece.SetActive(true);
        // Its parts built again once it is active (its art and text were set while it was put away).
        if (!relic.Refreshed) { relic.Refreshed = true; relic.Actor.UpdateAllComponents(); }
        Number(relic);
        piece.transform.localScale = relic.Natural;
        Pose(piece, want.CenterX, want.CenterY, z);
        ScreenBox got = NativeRunVisitKit.Measure(view, piece);
        if (got.Empty) return got;
        float k = RunVisitLayout.FitScale(got, want, "inside");
        if (k > 0 && !float.IsInfinity(k)) piece.transform.localScale = relic.Natural * k;
        got = NativeRunVisitKit.Measure(view, piece);
        Vector3 at = view.WorldToScreenPoint(piece.transform.position);
        piece.transform.position = view.ScreenToWorldPoint(new Vector3(at.x + want.CenterX - got.CenterX, at.y + want.CenterY - got.CenterY, at.z));
        relic.Actor.Show();
        return NativeRunVisitKit.Measure(view, piece);
    }

    // ---- remix 9.19: the coins.

    // The relic's coin, made once from its card's art (the hand card's portrait when the art is not to be had). False when it has none.
    private bool MakeCoin(Relic relic)
    {
        if (relic.Coin != null) return true;
        if (relic.CoinFailed) return false;
        try
        {
            relic.Coin = NativeBoardCoin.Make(Art(relic), "SoloStoneRelicCoin " + relic.Side + " " + relic.Card);
            if (relic.Coin == null) return false;
            relic.Coin.transform.SetParent(transform, true);
            ProfileFormKit.SetLayer(relic.Coin, layer);
            string framed = NativeBoardCoin.Frame(relic.Coin, RunRelicStrips.ArtLeft, RunRelicStrips.ArtBottom, RunRelicStrips.ArtSide);
            if (!framedLogged) { framedLogged = true; NativeRunRelicStrips.Info(RunRelicStrips.Tag + " coin art framed: " + framed); }
            relic.CoinNatural = relic.CoinScale = relic.Coin.transform.localScale;
            relic.Coin.SetActive(false);
            return true;
        }
        catch (Exception error)
        {
            relic.CoinFailed = true;
            NativeRunRelicStrips.Warn(RunRelicStrips.Tag + " " + relic.Card + " has no coin: " + error.Message);
            return false;
        }
    }

    private static bool framedLogged;

    private static Texture Art(Relic relic)
    {
        try
        {
            object handle = relic.Def?.CardDef?.PortraitTexture(TAG_PREMIUM.NORMAL);
            if (handle != null)
            {
                relic.Picture = handle as IDisposable;
                if (handle.GetType().GetProperty("Asset")?.GetValue(handle, null) is Texture art) return art;
            }
        }
        catch (Exception) { }
        return relic.Actor != null ? relic.Actor.GetPortraitTexture() : null;
    }

    // The coin lying on the board at the hand's depth, at the box's centre, as wide as the box.
    private ScreenBox PutCoin(Relic relic, ScreenBox want)
    {
        GameObject coin = relic.Coin;
        coin.SetActive(true);
        coin.transform.rotation = lying;
        coin.transform.localScale = relic.CoinNatural;
        coin.transform.position = view.ScreenToWorldPoint(new Vector3(want.CenterX, want.CenterY, depth));
        NativeBoardCoin.Face(coin, view);
        ScreenBox got = NativeRunVisitKit.Measure(view, coin);
        if (got.Empty) return got;
        float k = RunVisitLayout.FitScale(got, want, "inside");
        if (k > 0 && !float.IsInfinity(k)) coin.transform.localScale = relic.CoinNatural * k;
        got = NativeRunVisitKit.Measure(view, coin);
        Vector3 at = view.WorldToScreenPoint(coin.transform.position);
        coin.transform.position = view.ScreenToWorldPoint(new Vector3(at.x + want.CenterX - got.CenterX, at.y + want.CenterY - got.CenterY, at.z));
        relic.CoinScale = coin.transform.localScale;
        relic.PulseAt = -1;
        quietUntil = Time.realtimeSinceStartup + RunRelicStrips.PulseQuiet;
        return NativeRunVisitKit.Measure(view, coin);
    }

    // A block of the game that comes from a relic, or from what a relic made, starts its coin's pulse.
    private readonly HashSet<int> blocks = new HashSet<int>();
    private float quietUntil;

    private void Fire(GameState state)
    {
        PowerTaskList current = state.GetPowerProcessor()?.GetCurrentTaskList();
        if (current == null) return;
        if (blocks.Count > 4096) blocks.Clear();
        PowerTaskList start = current.GetSubSpellOrigin() ?? current;
        int steps = 0;
        for (PowerTaskList scope = start.GetOrigin() ?? start; scope != null && steps < 32; scope = scope.GetParent(), steps++)
        {
            var kind = scope.GetBlockType();
            if (kind != PegasusGame.HistoryBlock.Type.TRIGGER && kind != PegasusGame.HistoryBlock.Type.POWER) continue;
            if (!blocks.Add(scope.GetId())) continue;
            Entity source = scope.GetSourceEntity(false);
            if (source == null) continue;
            bool theirs = source.IsControlledByOpposingSidePlayer();
            int index = RunRelicStrips.Fired(theirs ? boss : player, source.GetCardId(), state.GetEntity(source.GetCreatorId())?.GetCardId());
            if (index < 0) continue;
            Relic relic = relics.FirstOrDefault(r => r.Side == (theirs ? "boss" : "player") && r.Index == index);
            if (relic?.Coin == null || !relic.Coin.activeSelf || Time.realtimeSinceStartup < quietUntil) continue;
            if (relic.PulseAt < 0 || Time.realtimeSinceStartup - relic.PulseAt >= RunRelicStrips.Pulse) relic.PulseAt = Time.realtimeSinceStartup;
            NativeRunRelicStrips.Info(RunRelicStrips.Tag + " " + relic.Side + " " + relic.Card + " fired (" + kind + " block of " + source.GetCardId() + ")");
        }
    }

    // A coin's pulse: it grows and comes back, a golden coin behind it a little larger.
    private void Pulse()
    {
        float now = Time.realtimeSinceStartup;
        foreach (Relic relic in relics)
        {
            if (relic.PulseAt < 0 || relic.Coin == null) continue;
            float t = now - relic.PulseAt, halo = RunRelicStrips.HaloSize(t);
            relic.Coin.transform.localScale = relic.CoinScale * RunRelicStrips.PulseSize(t);
            if (halo <= 0 || !relic.Coin.activeSelf)
            {
                if (relic.Halo != null) relic.Halo.SetActive(false);
                if (halo <= 0) { relic.Coin.transform.localScale = relic.CoinScale; relic.PulseAt = -1; }
                continue;
            }
            if (relic.Halo == null)
            {
                relic.Halo = NativeBoardCoin.Make(NativeBoardCoin.Gold(), "SoloStoneRelicHalo " + relic.Side + " " + relic.Card);
                if (relic.Halo == null) continue;
                relic.Halo.transform.SetParent(transform, true);
                ProfileFormKit.SetLayer(relic.Halo, layer);
                relic.HaloNatural = relic.Halo.transform.localScale;
            }
            Transform coin = relic.Coin.transform, glow = relic.Halo.transform;
            glow.gameObject.SetActive(true);
            glow.rotation = coin.rotation;
            // A hair behind the coin, on the same line from the camera.
            glow.position = coin.position + (coin.position - view.transform.position) * 0.01f;
            glow.localScale = Vector3.Scale(relic.HaloNatural, new Vector3(relic.CoinScale.x / relic.CoinNatural.x, relic.CoinScale.y / relic.CoinNatural.y, relic.CoinScale.z / relic.CoinNatural.z)) * halo;
        }
    }

    // Turned as a card on the board is, then so its face looks straight at the camera, its long edge up the screen; at (x, y, z).
    private void Pose(GameObject piece, float x, float y, float z)
    {
        piece.transform.rotation = facing;
        piece.transform.position = view.ScreenToWorldPoint(new Vector3(x, y, z));
        MeshRenderer mesh = piece.GetComponent<Actor>()?.GetMeshRenderer();
        MeshFilter filter = mesh == null ? null : mesh.GetComponent<MeshFilter>();
        if (filter == null || filter.sharedMesh == null) return;
        Bounds local = filter.sharedMesh.bounds;
        var edges = new Vector3[3];
        for (int a = 0; a < 3; a++)
        {
            Vector3 axis = Vector3.zero;
            axis[a] = local.size[a];
            edges[a] = filter.transform.TransformVector(axis);
        }
        edges = edges.OrderBy(e => e.sqrMagnitude).ToArray();
        if (edges[1].sqrMagnitude <= 0 || edges[0].magnitude >= 0.5f * edges[1].magnitude) return;
        Vector3 middle = filter.transform.TransformPoint(local.center);
        Vector3 toCamera = view.orthographic ? -view.transform.forward : view.transform.position - middle;
        if (toCamera.sqrMagnitude < 1e-8f) return;
        toCamera.Normalize();
        Vector3 face = edges[0].normalized, up = edges[2].normalized;
        if (Vector3.Dot(face, toCamera) < 0) face = -face;
        if (Vector3.Dot(up, view.transform.up) < 0) up = -up;
        Vector3 screenUp = view.transform.up - toCamera * Vector3.Dot(view.transform.up, toCamera);
        if (screenUp.sqrMagnitude < 1e-8f) return;
        Quaternion turn = Quaternion.LookRotation(toCamera, screenUp) * Quaternion.Inverse(Quaternion.LookRotation(face, up));
        piece.transform.position = middle + turn * (piece.transform.position - middle);
        piece.transform.rotation = turn * piece.transform.rotation;
        Vector3 at = view.WorldToScreenPoint(middle);
        piece.transform.position += view.ScreenToWorldPoint(new Vector3(x, y, z)) - view.ScreenToWorldPoint(new Vector3(at.x, at.y, z));
    }

    // ---- The mouse: the card under it large in its strip.

    private void Hover()
    {
        Vector3 mouse = Input.mousePosition;
        hoverPlayer = HoverSide(layout.Player, "player", hoverPlayer, mouse);
        hoverBoss = HoverSide(layout.Boss, "boss", hoverBoss, mouse);
    }

    private int HoverSide(RunRelicStrips.Side side, string who, int current, Vector3 mouse)
    {
        int next = RunRelicStrips.Hover(side, current, mouse.x, mouse.y, layout.ScreenH, layout.Aspect);
        if (next == current)
        {
            if (current >= 0) Number(relics.FirstOrDefault(r => r.Side == who && r.Index == current && r.Ready && r.Piece != null));
            return current;
        }
        Relic was = relics.FirstOrDefault(r => r.Side == who && r.Index == current && r.Ready && r.Piece != null);
        // A coin's card is out of sight but under the mouse; a strip's goes back to its place.
        if (was != null && side.Coins) was.Piece.SetActive(false);
        else if (was != null) Put(was, side.Tiles[current], depth);
        Relic now = relics.FirstOrDefault(r => r.Side == who && r.Index == next && r.Ready && r.Piece != null);
        if (now != null) Put(now, RunRelicStrips.Big(side, next, layout.ScreenH, layout.Aspect), depth * Nearer);
        return next;
    }

    // ---- The damage number on a fight's large card.

    private bool numbersOff;

    // Failing leaves every card with its printed number, with one warning; the strip goes on.
    private void Number(Relic relic)
    {
        if (relic == null || onVisit || numbersOff || !RunRelicText.AddsSpellDamage(relic.Card)) return;
        try { Raise(relic); }
        catch (Exception error)
        {
            numbersOff = true;
            NativeRunRelicStrips.Warn(RunRelicStrips.Tag + " damage numbers stay as printed for this fight: " + error);
            foreach (Relic each in relics)
                try { if (!each.Raised.None && each.Actor != null) { each.Actor.SetCardDefPowerTextOverride(null); each.Actor.UpdatePowersText(); } } catch (Exception) { }
        }
    }

    private static void Raise(Relic relic)
    {
        GameState state = GameState.Get();
        Player owner = relic.Side == "player" ? state?.GetFriendlySidePlayer() : state?.GetOpposingSidePlayer();
        if (owner == null) return;
        // As Player.TotalSpellpower sums it for a card with no spell school.
        int power = owner.GetTag(GAME_TAG.CURRENT_SPELLPOWER_BASE) - owner.GetTag(GAME_TAG.CURRENT_NEGATIVE_SPELLPOWER)
            + owner.GetTag(GAME_TAG.CURRENT_TEMP_SPELLPOWER_BASE);
        RunRelicText.Raise raise = RunRelicText.For(relic.Card, power, owner.GetTag(GAME_TAG.SPELLPOWER_DOUBLE),
            RunRelicText.IsSpell(relic.Card) && HasOwlonius(owner));
        if (raise.Bonus == relic.Raised.Bonus && raise.Doubles == relic.Raised.Doubles) return;
        relic.Raised = raise;
        // The raw text is the one the card reads anyway (the game's language, the remix's own faces); null puts that back.
        relic.Actor.SetCardDefPowerTextOverride(raise.None ? null : TextUtils.TransformCardText(CardTextBuilder.GetRawCardTextInHand(relic.Card),
            new TextUtils.TransformCardTextParams { DamageBonus = raise.Bonus, DamageBonusDouble = raise.Doubles }));
        relic.Actor.UpdatePowersText();
    }

    // Owlonius doubles its owner's spells' bonus in the engine, with no tag on the player for it.
    private static bool HasOwlonius(Player owner) => owner.GetBattlefieldZone()?.GetCards().Any(c => c?.GetEntity() is Entity minion
        && minion.GetCardId() == "TOY_807" && !minion.HasTag(GAME_TAG.SILENCED) && !minion.HasTag(GAME_TAG.UNTOUCHABLE)) == true;

    // ---- Helpers.

    private void Show(bool on)
    {
        if (shown == on) return;
        shown = on;
        foreach (Relic relic in relics)
        {
            if (relic.Piece == null) continue;
            bool want = on && relic.Ready && layout != null && SideOf(relic).Shown;
            if (relic.Coin != null && relic.Coin.activeSelf != want) relic.Coin.SetActive(want);
            if (relic.Halo != null && !want) relic.Halo.SetActive(false);
            // A coin's card shows only under the mouse.
            if (layout != null && layout.Coins) want = false;
            if (relic.Piece.activeSelf != want) relic.Piece.SetActive(want);
        }
        if (!on) layout = null;   // laid out again (and logged) when the strips come back
    }

    private void Break(Exception error)
    {
        broken = true;
        NativeRunRelicStrips.Warn(RunRelicStrips.Tag + " off for this fight: " + error);
        try
        {
            foreach (Relic relic in relics)
            {
                if (relic.Piece != null) relic.Piece.SetActive(false);
                if (relic.Coin != null) relic.Coin.SetActive(false);
                if (relic.Halo != null) relic.Halo.SetActive(false);
            }
        }
        catch (Exception) { }
    }

    private void OnDestroy()
    {
        foreach (Relic relic in relics)
        {
            try { relic.Def?.Dispose(); } catch (Exception) { }
            try { relic.Picture?.Dispose(); } catch (Exception) { }
            relic.Def = null;
            relic.Picture = null;
        }
    }
}
