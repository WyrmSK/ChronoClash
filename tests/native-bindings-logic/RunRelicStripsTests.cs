// remix 8.22: the run's relics in the strips beside a run fight's board (plugin/RunRelicStrips.cs): which relics, where, how
// large, the large card under the mouse, the log line; and the plugin's side of it, pinned in the source. Client-free.
using S = RunRelicStrips;
using ScreenBox = RunVisitLayout.Box;

internal static class RunRelicStripsTests
{
    private static void Check(bool ok, string name)
    {
        if (!ok) throw new Exception("run relic strips: " + name);
        Console.WriteLine("PASS run relic strips: " + name);
    }

    private static readonly List<string> Three = new List<string> { "LOOT_998", "GILA_825", "DALA_701" }, Two = new List<string> { "TRL_565", "DRGA_BOSS_08p" };

    private static bool Overlap(ScreenBox a, ScreenBox b) => a.Left < b.Right - 0.01f && b.Left < a.Right - 0.01f && a.Bottom < b.Top - 0.01f && b.Bottom < a.Top - 0.01f;

    // Every card of a side in its strip, on the screen, clear of the board (by the gap) and of each other.
    private static bool Clear(S.Layout layout, S.Side side)
    {
        float gap = S.Gap * layout.ScreenH - 0.5f;
        var screen = new ScreenBox(0, 0, layout.ScreenW, layout.ScreenH);
        for (int i = 0; i < side.Tiles.Count; i++)
        {
            ScreenBox tile = side.Tiles[i];
            if (!tile.Inside(side.Strip, 0.5f) || !tile.Inside(screen, 0f)) return false;
            if (side.Left ? tile.Right > layout.Board.Left - gap : tile.Left < layout.Board.Right + gap) return false;
            for (int j = i + 1; j < side.Tiles.Count; j++) if (Overlap(tile, side.Tiles[j])) return false;
        }
        return true;
    }

    internal static void Run(string root)
    {
        // The user's screen: 3440 x 1440, three relics of the player's, two of the boss's.
        S.Layout wide = S.Lay(3440, 1440, Three, Two, null);
        Check(Math.Abs(wide.Board.Left - 440) < 0.5f && Math.Abs(wide.Board.W - 2560) < 0.5f && wide.Widened.Count == 0,
            "at 3440x1440 the board is the middle 16:9 (440 to 3000) when nothing measured is wider");
        Check(wide.Player.Shown && wide.Boss.Shown && wide.Player.Left && !wide.Boss.Left && wide.Player.Tiles.Count == 3 && wide.Boss.Tiles.Count == 2
            && wide.Player.Cards.SequenceEqual(Three) && wide.Boss.Cards.SequenceEqual(Two), "the player's relics go left, the boss's right, in order");
        Check(Clear(wide, wide.Player) && Clear(wide, wide.Boss), "every card is in its strip, on the screen, clear of the board and of the others");
        Check(wide.Player.Tiles.All(t => Math.Abs(t.H - S.MaxTile * 1440) < 0.5f) && wide.Player.Columns == 1 && wide.Player.Rows == 3,
            "few relics show at the largest size, in one column");
        Check(wide.Player.Tiles.All(t => t.Bottom >= S.BottomMargin * 1440 - 0.5f && t.Top <= 1440 * (1 - S.TopMargin) + 0.5f),
            "the cards keep off the screen's top and bottom corners (the name plates, the brand label)");
        Check(Math.Abs(wide.Player.Tiles.Average(t => t.CenterY) - 720) < 1f && Math.Abs(wide.Player.Tiles[0].CenterX - wide.Player.Strip.CenterX) < 0.5f,
            "the column is centred in its strip");
        Check(Math.Abs(wide.Player.Strip.CenterX - (3440 - wide.Boss.Strip.CenterX)) < 0.5f && Math.Abs(wide.Player.Strip.W - wide.Boss.Strip.W) < 0.5f,
            "the two strips mirror each other");

        // A 16:9 or 16:10 screen has no strip: nothing shows. A 21:9 at 1080 lines shows the same as 3440 x 1440, smaller.
        foreach (var (w, h) in new[] { (1920f, 1080f), (1280f, 720f), (1280f, 800f), (2560f, 1600f) })
        {
            S.Layout narrow = S.Lay(w, h, Three, Two, null);
            Check(!narrow.Player.Shown && !narrow.Boss.Shown && narrow.Player.Why == "no room beside the board" && narrow.Boss.Strip.Empty,
                "at " + w + "x" + h + " there is no room beside the board: nothing shows");
        }
        S.Layout ultra = S.Lay(2560, 1080, Three, Two, null);
        Check(ultra.Player.Shown && ultra.Boss.Shown && Clear(ultra, ultra.Player) && Clear(ultra, ultra.Boss)
            && Math.Abs(ultra.Player.Tiles[0].H / 1080 - wide.Player.Tiles[0].H / 1440) < 0.001f, "2560x1080 shows the same layout as 3440x1440, scaled to its height");
        // A screen barely wider than 16:9: the strip is too thin for a card at its least size, so nothing shows rather than a sliver.
        S.Layout thin = S.Lay(2100, 1080, Three, Two, null);
        Check(!thin.Player.Shown && thin.Player.Why.StartsWith("no room: 3 card(s) would be"), "a strip too thin for a readable card shows nothing, and says why");

        // No relics on a side: nothing there; the other side still shows.
        S.Layout bossOnly = S.Lay(3440, 1440, new List<string>(), Two, null);
        Check(!bossOnly.Player.Shown && bossOnly.Player.Why == "no relics" && bossOnly.Boss.Shown, "a side with no relics shows nothing, the other side still shows");
        Check(S.Relics(new[] { "A", null, " ", "B", "A" }).SequenceEqual(new[] { "A", "B" }) && S.Relics(null).Count == 0, "a loadout shows each relic once, in order");

        // Measured parts: a part of the board wider than 16:9 narrows the strip; an absurd box is left out; an obstacle in a strip
        // (a name plate at the screen's corner) is kept clear of.
        var endTurn = new S.Part("end turn button", new ScreenBox(2900, 650, 260, 110), true);
        S.Layout widened = S.Lay(3440, 1440, Three, Two, new[] { endTurn, new S.Part("deck", new ScreenBox(-5000, 0, 20000, 2000), true) });
        Check(Math.Abs(widened.Board.Right - 3160) < 0.5f && widened.Widened.SequenceEqual(new[] { "end turn button" }) && widened.Ignored.Count == 1
            && widened.Boss.Tiles.All(t => t.Left >= 3160 + S.Gap * 1440 - 0.5f) && Clear(widened, widened.Boss),
            "a board part measured past the middle 16:9 widens the board and the boss's cards keep clear of it; an absurd box is ignored");
        var plate = new S.Part("name plate 1", new ScreenBox(30, 1000, 300, 120), false);
        S.Layout plated = S.Lay(3440, 1440, Three, Two, new[] { plate });
        Check(plated.Player.Shown && plated.Player.Tiles.All(t => !Overlap(t, plate.Box) && (t.Top <= plate.Box.Bottom - S.Gap * 1440 + 0.5f || t.Bottom >= plate.Box.Top))
            && plated.Board.Left == wide.Board.Left && plated.Boss.Strip.H == wide.Boss.Strip.H,
            "an obstacle in the left strip is kept clear of, without moving the board or the other strip");

        // Many relics: more columns, still clear; too many for the strip: nothing, and why.
        var twelve = Enumerable.Range(1, 12).Select(i => "R" + i).ToList();
        S.Layout many = S.Lay(3440, 1440, twelve, twelve.Take(7).ToList(), null);
        Check(many.Player.Shown && many.Player.Columns == 2 && many.Player.Tiles.Count == 12 && many.Player.Tiles.All(t => t.H >= S.MinTile * 1440)
            && Clear(many, many.Player) && Clear(many, many.Boss), "twelve relics take two columns of readable cards, still clear of the board");
        Check(many.Boss.Rows == 4 && Math.Abs(many.Boss.Tiles[6].CenterX - many.Boss.Strip.CenterX) < 0.5f, "a last row that is not full is centred");
        S.Layout crowded = S.Lay(2560, 1080, Enumerable.Range(1, 40).Select(i => "R" + i).ToList(), Two, null);
        Check(!crowded.Player.Shown && crowded.Player.Why.StartsWith("no room: 40 card(s)") && crowded.Boss.Shown, "too many relics for the strip show nothing rather than covering the board");

        // The mouse: the card under it shows large in its strip, level with it, on the screen; it stays while the mouse is on it.
        S.Side left = wide.Player;
        ScreenBox first = left.Tiles[0], big = S.Big(left, 0, 1440);
        Check(S.Hover(left, -1, first.CenterX, first.CenterY, 1440) == 0 && S.Hover(left, -1, 1700, 720, 1440) == -1 && S.Hover(wide.Boss, -1, first.CenterX, first.CenterY, 1440) == -1,
            "the mouse over a small card picks it; over the board, nothing");
        Check(big.H >= 0.3f * 1440 && big.H <= S.MaxBig * 1440 + 0.5f && big.Left >= left.Strip.Left - 0.5f && big.Right <= left.Strip.Right + 0.5f
            && big.Bottom >= S.Edge * 1440 - 0.5f && big.Top <= 1440 - S.Edge * 1440 + 0.5f && big.Right <= wide.Board.Left,
            "the large card is readable (a third of the screen's height or more), inside its strip's width and the screen, never over the board");
        ScreenBox second = left.Tiles[1];
        float onBoth = Math.Min(big.Top - 1, second.Top - 1);
        Check(big.Bottom < second.Top && S.Hover(left, 0, second.CenterX, onBoth, 1440) == 0 && S.Hover(left, 0, second.CenterX, second.Bottom + 1, 1440) == 1,
            "while the mouse stays on the large card it stays, though a small card lies under it; off it, the small card under the mouse");
        Check(S.Big(ultra.Player, 2, 1080).H >= 0.3f * 1080 && S.Big(ultra.Player, 2, 1080).Right <= ultra.Board.Left, "at 2560x1080 the large card is readable too");

        // remix 8.80: a visit's column: where the fight has it on a wide screen, beside the run screen's panel on a 16:9 one.
        S.Layout shopWide = S.LayVisit(3440, 1440, Three, 852), shop169 = S.LayVisit(1920, 1080, Enumerable.Range(1, 9).Select(i => "R" + i).ToList(), 309);
        Check(!shopWide.Panel && shopWide.Player.Tiles.SequenceEqual(S.Lay(3440, 1440, Three, null, null).Player.Tiles) && !shopWide.Boss.Shown, "a visit on a wide screen shows the relics where a fight does");
        Check(shop169.Panel && shop169.Player.Tiles.Count == 9 && Clear(shop169, shop169.Player) && shop169.Player.Tiles.All(t => t.Right < 309 && t.H >= 0.1f * 1080)
            && S.Big(shop169.Player, 0, 1080).Right < 309 && S.Big(shop169.Player, 0, 1080).H >= 0.25f * 1080, "a visit on a 16:9 screen shows them beside the panel, clear of it, large ones too");
        Check(!S.LayVisit(1920, 1080, Three, 20).Player.Shown && !S.LayVisit(1920, 1080, null, 309).Player.Shown && S.Line("visit", shop169).Contains("beside the run screen's panel"), "no room or no relics: nothing shows");
        Check(Math.Abs(S.InFront(180, 100, 1) - 97) < 0.01f && Math.Abs(S.InFront(180, 5, 1) - 54) < 0.01f && S.InFront(180, float.MaxValue, 1) == 180, "the relics stand in front of the box's frame, never behind the cards nor against the camera");

        // remix 9.8: an offer (the user's shop log: cards 852-2135, title's middle 1493) has the panel a visit's page has.
        Check(Math.Abs(S.OfferLeft(new RunScreenLayout.Box(852, 628, 1283, 578), new RunScreenLayout.Box(1248, 1225, 490, 28), 56) - 852) < 2f
            && S.OfferLeft(new RunScreenLayout.Box(1300, 628, 380, 578), new RunScreenLayout.Box(1248, 1225, 490, 28), 56) < 900f, "an offer, of three cards or of one, shows the relics where a visit does");

        // The log line: the screen, the board, every card with its box, and why a side shows nothing.
        string line = S.Line("F7", wide, new Dictionary<string, ScreenBox> { { "player:GILA_825", new ScreenBox(50, 600, 170, 245) } });
        Check(line.StartsWith("RUN_RELIC_STRIPS fight F7 screen 3440x1440 board (440,0 2560x1440) (its middle 16:9)") && line.Contains("left (player): 3 relic(s) in 1 column(s) x 3 row(s)")
            && line.Contains("LOOT_998 " + wide.Player.Tiles[0]) && line.Contains("GILA_825 " + wide.Player.Tiles[1] + " landed (50,600 170x245)")
            && line.Contains("right (boss): 2 relic(s)") && line.Contains("DRGA_BOSS_08p " + wide.Boss.Tiles[1]) && line.Contains("; strip " + wide.Player.Strip)
            && line.Contains("large on hover"), "one line says where every card went, and where one landed elsewhere");
        string none = S.Line("F8", S.Lay(1920, 1080, Three, new List<string>(), new[] { new S.Part("end turn button", new ScreenBox(1500, 500, 200, 80), true), endTurn }));
        Check(none.Contains("left (player): 3 relic(s) LOOT_998,GILA_825,DALA_701 not shown, no room beside the board") && none.Contains("right (boss): none, no relics")
            && none.Contains("parts end turn button (1500,500 200x80)") && none.Contains("ignored end turn button (2900,650 260x110)"),
            "a side that shows nothing says why, and the measured parts (and those left out) are listed");

        // The plugin's side, pinned in the source.
        string native = File.ReadAllText(Path.Combine(root, "plugin", "NativeRunRelicStrips.cs"));
        string modes = File.ReadAllText(Path.Combine(root, "plugin", "NativeRunModes.cs"));
        string probe = File.ReadAllText(Path.Combine(root, "plugin", "OfflineProbe.cs"));
        Check(modes.Contains("NativeRunRelicStrips.Stage(fight.Id, encounter.PlayerLoadout, encounter.NpcLoadout);") && modes.Contains("NativeRunRelicStrips.Clear();")
            && probe.Contains("NativeRunRelicStrips.Install(Logger);"), "each run fight stages its two loadouts (the player's, the boss's with its treasures); a fight that fails to start clears them");
        Check(native.Contains("if (!NativeRunModes.OwnsMatch) { Destroy(gameObject); return; }") && native.Contains("state.IsGameOver() || state.IsMulliganPhase()"),
            "the strips show only in a run fight's game, after the mulligan and until the game is over");
        Check(native.Contains("RunRelicStrips.LayCoins(Screen.width, Screen.height, player, boss, HeroAt(friendly), HeroAt(opposing), aspect)") && native.Contains("RunRelicStrips.Hover(side, current")
            && native.Contains("RunRelicStrips.Big(side, next") && native.Contains("return RunRelicStrips.Line(fight, layout, landed)"),
            "the plugin places what RunRelicStrips decides, and logs its line once per layout");
        string frame = File.ReadAllText(Path.Combine(root, "plugin", "NativeRunScreenFrame.cs"));
        Check(frame.Contains("NativeRunRelicStrips.Beside(display, held, span.Left);") && frame.Contains("NativeRunRelicStrips.Away();")
            && native.Contains("panelLeft == null || !visitOn.gameObject.activeInHierarchy"), "every page of a visit shows the run's relics beside it; they go when the visit does");
        string screen = File.ReadAllText(Path.Combine(root, "plugin", "NativeRunRemixUI.cs"));
        Check(screen.Contains("NativeRunRelicStrips.BesideOffer(AdventureDungeonCrawlDisplay.Get(), run);") && screen.Contains("if (!NativeRunShop.IsOpen) NativeRunRelicStrips.OfferGone();"),
            "the draft and every card pick show the run's relics beside them; they go when the offer does");
        Check(native.Contains("ActorNames.GetHandActor(def, TAG_PREMIUM.NORMAL)") && native.Contains("NativeRewardUI.LoadRaw(path,") && native.Contains("DefLoader.Get().LoadCardDefAsync(relic.Card,")
            && native.Contains("foreach (var collider in piece.GetComponentsInChildren<Collider>(true)) DestroyImmediate(collider);"),
            "each relic is the client's own hand card, loaded at run time, and takes no input");
        Check(native.Contains("defs.TryGetValue(relic.Card, out EntityDef def)") && !native.Contains("GetEntityDef(relic.Card)"),
            "an unknown card id is looked up in the cache, never through GetEntityDef (a client fatal error)");

        Coins(root, native);
    }

    // remix 9.19: a fight's relics as coins beside the heroes (the user's layout B).
    private static void Coins(string root, string native)
    {
        var seven = new List<string> { "LOOTA_800", "LOOTA_109", "LOOTA_107", "LOOTA_831", "LOOTA_828", "LOOTA_825", "LOOTA_823" };
        var three = new List<string> { "LOOTA_BOSS_52t", "LOOTA_BOSS_20t", "LOOTA_BOSS_49t2" };
        List<string> Many(int n) => Enumerable.Range(0, n).Select(i => "R" + i).ToList();
        bool Apart(S.Side side) => side.Tiles.Select((t, i) => side.Tiles.Skip(i + 1).All(u => !Overlap(t, u))).All(x => x);
        bool OnScreen(S.Side side, float w, float h) => side.Tiles.All(t => t.Inside(new ScreenBox(0, 0, w, h), 0f));

        // The user's screen, the heroes unmeasured: in the middle, at their shares of the height.
        S.Layout b = S.LayCoins(3440, 1440, seven, three, default, default);
        S.Side me = b.Player, boss = b.Boss;
        Check(b.Coins && me.Coins && boss.Coins && me.Shown && boss.Shown && me.Columns == 2 && me.Rows == 4 && boss.Columns == 2 && boss.Rows == 2,
            "seven relics are two columns of four rows; the boss's three are two columns of two");
        Check(me.Tiles.All(t => Math.Abs(t.W - S.Coin * 1440) < 0.5f && Math.Abs(t.W - t.H) < 0.01f) && Apart(me) && Apart(boss) && OnScreen(me, 3440, 1440) && OnScreen(boss, 3440, 1440),
            "every coin is round, full size, on the screen and apart from the others");
        Check(me.Tiles.All(t => t.Right < 1720 - 0.6f * 1440) && boss.Tiles.All(t => t.Left > 1720 + 0.6f * 1440),
            "the player's coins are left of the player's hero, the boss's right of the boss's, clear of the board");
        Check(Math.Abs(me.Tiles[0].CenterY - S.PlayerHeroY * 1440) < 0.5f && me.Tiles[6].CenterY > me.Tiles[0].CenterY
            && Math.Abs(boss.Tiles[0].CenterY - S.BossHeroY * 1440) < 0.5f && boss.Tiles[2].CenterY < boss.Tiles[0].CenterY,
            "the first row is level with its hero; the player's grow up, the boss's down");
        Check(me.Tiles[0].CenterX < me.Tiles[1].CenterX && Math.Abs(me.Tiles[1].CenterX - (1720 - S.CoinReach * 1440)) < 0.5f
            && Math.Abs(boss.Tiles[0].CenterX - (1720 + S.CoinReach * 1440)) < 0.5f && boss.Tiles[1].CenterX > boss.Tiles[0].CenterX,
            "rows go from the left; the inner column is CoinReach from the hero");

        // One relic, nine, twelve: the same place and size, a column added past five rows.
        S.Side one = S.LayCoins(3440, 1440, seven.Take(1).ToList(), null, default, default).Player;
        S.Side nine = S.LayCoins(3440, 1440, Many(9), null, default, default).Player;
        S.Side twelve = S.LayCoins(3440, 1440, Many(12), null, default, default).Player;
        Check(one.Shown && one.Columns == 1 && Math.Abs(one.Tiles[0].CenterX - me.Tiles[1].CenterX) < 0.5f && Math.Abs(one.Tiles[0].CenterY - me.Tiles[0].CenterY) < 0.5f,
            "one relic is one coin where the inner column starts");
        Check(nine.Shown && nine.Columns == 2 && nine.Rows == 5 && nine.Tiles.All(t => Math.Abs(t.W - S.Coin * 1440) < 0.5f) && OnScreen(nine, 3440, 1440) && Apart(nine),
            "nine relics are five rows at full size");
        Check(twelve.Shown && twelve.Columns == 3 && twelve.Rows == 4 && OnScreen(twelve, 3440, 1440) && Apart(twelve), "past five rows a column is added outward");

        // 16:9 and 2560 x 1080: smaller when the edge is near, still shown; nothing measured can take them away.
        // remix 9.21: eleven (three columns), since nine sit at full size there now that the coins are closer.
        S.Layout narrow = S.LayCoins(1920, 1080, Many(11), three, default, default);
        Check(narrow.Player.Shown && narrow.Boss.Shown && OnScreen(narrow.Player, 1920, 1080) && OnScreen(narrow.Boss, 1920, 1080) && Apart(narrow.Player)
            && narrow.Player.Tiles[0].W < S.Coin * 1080 && narrow.Player.Tiles[0].W >= S.MinCoin * 1080 && narrow.Player.Tiles.All(t => t.Left >= S.CoinEdge * 1080 - 0.5f),
            "at 1920x1080 the coins shrink to keep off the edge, and still show");
        S.Layout ultra = S.LayCoins(2560, 1080, seven, three, default, default);
        Check(ultra.Player.Shown && ultra.Boss.Shown && ultra.Player.Tiles.All(t => Math.Abs(t.W - S.Coin * 1080) < 0.5f), "at 2560x1080 they are full size");
        S.Layout moved = S.LayCoins(3440, 1440, seven, three, ScreenBox.FromCenter(1700, 300, 1, 1), ScreenBox.FromCenter(1700, 1200, 1, 1));
        Check(Math.Abs(moved.Player.Tiles[0].CenterY - 300) < 0.5f && Math.Abs(moved.Boss.Tiles[0].CenterX - (1700 + S.CoinReach * 1440)) < 0.5f,
            "measured heroes carry their coins with them");
        Check(S.LayCoins(3440, 1440, seven, three, default, default).Player.Tiles.SequenceEqual(me.Tiles), "the same screen gives the same places on every pass");
        Check(!S.LayCoins(3440, 1440, null, three, default, default).Player.Shown && S.LayCoins(3440, 1440, null, three, default, default).Player.Why == "no relics",
            "a side with no relics shows no coin");

        // The card under the mouse: beside the cluster, toward the board.
        ScreenBox big = S.Big(me, 3, 1440), bigBoss = S.Big(boss, 0, 1440);
        Check(S.Hover(me, -1, me.Tiles[3].CenterX, me.Tiles[3].CenterY, 1440) == 3 && big.Left > me.Strip.Right && big.H >= 0.4f * 1440 && big.Bottom >= 0 && big.Top <= 1440
            && bigBoss.Right < boss.Strip.Left && bigBoss.Top <= 1440, "the mouse over a coin shows its card large beside the cluster, toward the board");
        Check(S.Line("F1", b).Contains("(coins beside the heroes)") && S.Line("F1", b).Contains("left (player): 7 relic(s) in 2 column(s) x 4 row(s), coins 130px wide"),
            "the log says the coins' layout");

        // What makes a coin pulse.
        Check(S.Fired(seven, "LOOTA_828", null) == 4 && S.Fired(seven, "LOOTA_828e", "LOOTA_828") == 4 && S.Fired(seven, "CS2_029", "HERO_08") == -1 && S.Fired(null, "LOOTA_828", null) == -1,
            "a block from a relic, or from what it made, is that relic's");
        Check(S.PulseSize(0) == 1f && Math.Abs(S.PulseSize(S.Pulse / 2) - (1 + S.PulseGrow)) < 0.001f && S.PulseSize(S.Pulse) == 1f
            && S.HaloSize(0.1f) > 1f && S.HaloSize(S.Pulse) == 0f, "a pulse grows the coin and back, a halo behind it while it lasts");

        // The plugin's side.
        string coin = File.ReadAllText(Path.Combine(root, "plugin", "NativeBoardCoin.cs"));
        string calls = File.ReadAllText(Path.Combine(root, "plugin", "NativeReinforcements.cs"));
        Check(coin.Contains("NativeCardHistory.Load(WeaponCircle)") && native.Contains("NativeBoardCoin.Make(Art(relic)") && calls.Contains("NativeBoardCoin.Make(Grey(), \"SoloStoneEmptyWeapon\")"),
            "the relics' coins and the reinforcements' empty weapon place are the one client weapon circle");
        Check(native.Contains("RunRelicStrips.Fired(theirs ? boss : player, source.GetCardId(), state.GetEntity(source.GetCreatorId())?.GetCardId())")
            && native.Contains("Zone zone = who?.GetHeroCard()?.GetZone();") && !native.Contains("new RunRelicStrips.Part("),
            "a coin pulses for its relic's blocks; only the heroes' zones are measured");
        // remix 9.20 (the user: white bands above and below, an odd effect as they come).
        Check(S.ArtLeft >= 0 && S.ArtLeft + S.ArtSide <= 1 && S.ArtBottom >= 50f / 512 && S.ArtBottom + S.ArtSide <= 465f / 512
            && native.Contains("NativeBoardCoin.Frame(relic.Coin, RunRelicStrips.ArtLeft, RunRelicStrips.ArtBottom, RunRelicStrips.ArtSide)") && native.Contains("NativeBoardCoin.Face(coin, view)"),
            "a coin shows a square of its art inside the painting (a spell's white bands are rows 0-45 and 465-512 of 512), facing the camera");
        Check(native.Contains("state.IsMulliganManagerActive()") && native.Contains("Time.realtimeSinceStartup < quietUntil") && S.PulseQuiet >= 2f,
            "no coin through the mulligan, and none pulses as they come");
        // remix 9.21 (the user: the coins too far apart): a coin and a sliver from one to the next.
        Check(S.CoinStep > S.Coin && S.CoinStep - S.Coin <= 0.01f, "coins sit close, a sliver apart");
        // remix 9.21 (the user: Rafaam's line played twice): a body wearing a card with its own entrance is not voiced again on the board.
        Check(calls.Contains("Speak(kind, true);") && calls.Contains("def.m_CustomSummonSpellPath") && calls.Contains("def.m_CustomSpawnSpellPath"),
            "a reinforcement whose borrowed card has its own entrance says its line once");
    }
}
