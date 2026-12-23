using ScreenBox = RunVisitLayout.Box;

// The run map's coins under the mouse (plugin/RunMapHover.cs): which show their boss's Hero Power card, which keep their text, and where
// the card goes. Client-free.
internal static class RunMapHoverTests
{
    private static void Check(bool ok, string name)
    {
        if (!ok) throw new Exception("run map hover: " + name);
        Console.WriteLine("PASS run map hover: " + name);
    }

    internal static void Run(string root)
    {
        var kinds = Enum.GetValues<RunMapKind>();
        var plain = new[] { RunMapKind.Fight, RunMapKind.FinalBoss };
        Check(plain.All(k => RunMapHover.ShowsPower(k) && !RunMapHover.ShowsText(k)), "a plain fight and the final boss show the Hero Power card and no text");
        Check(new[] { RunMapKind.Elite, RunMapKind.Enhanced, RunMapKind.Optional }.All(k => RunMapHover.ShowsPower(k) && RunMapHover.ShowsText(k)),
            "the elites and the optional fight show the card and their text");
        Check(kinds.Where(k => !RunMapKinds.IsFight(k)).All(k => !RunMapHover.ShowsPower(k) && RunMapHover.ShowsText(k)), "the start and the visits keep their text alone");

        // The user, 23/12: the deck list went away for every balloon. From his log (3440x1440), and the same places at 1920x1080: they don't touch.
        foreach (float k in new[] { 1f, .75f })
            Check(RunMapHover.Overlap(new ScreenBox((k == 1f ? 848 : 288 + 28 * k), 29 * k, 592 * k, 720 * k), new ScreenBox(17.28f * k, 129 * k, 391.68f * k, 1203 * k)) == 0,
                "the companion's balloon stands clear of the deck list at x" + k);
        // The user's screens: the seen map of a 3440x1440 one (LogOutput: 820,0 1791x1440), a 16:9 and a 4:3 one.
        const float aspect = .7f;
        foreach (ScreenBox screen in new[] { new ScreenBox(820, 0, 1791, 1440), new ScreenBox(0, 0, 1920, 1080), new ScreenBox(0, 0, 1024, 768) })
        {
            ScreenBox room = screen.Inset(screen.H * RunMapHover.Gap);
            float side = room.H * .13f;
            bool inside = true, clear = true, whole = true;
            for (float fx = .05f; fx <= .96f; fx += .05f)
                for (float fy = .05f; fy <= .96f; fy += .05f)
                {
                    ScreenBox coin = ScreenBox.FromCenter(room.X + room.W * fx, room.Y + room.H * fy, side, side);
                    ScreenBox alone = RunMapHover.Place(coin, room, aspect, null);
                    inside &= alone.Inside(room); clear &= RunMapHover.Overlap(alone, coin) == 0; whole &= Math.Abs(alone.H - room.H * RunMapHover.High) < 1f;
                    // An elite's text on either side of its coin, kept on the screen as the client keeps it, and the deck list.
                    foreach (bool right in new[] { true, false })
                    {
                        float w = room.H * .3f, h = room.H * .18f;
                        ScreenBox text = RunMapHover.Clamp(ScreenBox.FromCenter(coin.CenterX + (right ? 1 : -1) * (side + w) / 2f, coin.CenterY, w, h), room);
                        ScreenBox list = new ScreenBox(screen.X, screen.Y + screen.H * .2f, screen.H * .22f, screen.H * .6f);
                        ScreenBox beside = RunMapHover.Place(coin, room, aspect, new[] { text, default });
                        inside &= beside.Inside(room); clear &= RunMapHover.Overlap(beside, text) < 1f && RunMapHover.Overlap(beside, coin) < 1f;
                        // A coin is never under the deck list, which stands at the map's edge.
                        if (RunMapHover.Overlap(coin, list) > 0) continue;
                        beside = RunMapHover.Place(coin, room, aspect, new[] { text, list });
                        inside &= beside.Inside(room); clear &= RunMapHover.Overlap(beside, text) < 1f && RunMapHover.Overlap(beside, coin) < 1f && RunMapHover.Overlap(beside, list) < 1f;
                    }
                }
            Check(inside, "the card is always whole on the screen (" + screen + ")");
            Check(clear, "it never covers its coin, the coin's text or the deck list (" + screen + ")");
            Check(whole, "with no text it keeps its size anywhere (" + screen + ")");
        }

        ScreenBox map = new ScreenBox(0, 0, 1920, 1080);
        ScreenBox On(float x, float y) => RunMapHover.Place(ScreenBox.FromCenter(x, y, 140, 140), map, aspect, null);
        Check(On(1200, 540).Left > 1270 && On(700, 540).Right < 630 && On(1200, 540).CenterY == 540, "it goes away from the middle of the map, level with the coin");
        Check(On(1800, 540).Right < 1730 && On(100, 540).Left > 170, "at an edge it goes to the side with room");
        Check(On(1200, 1040).Top <= 1080 && On(1200, 40).Bottom >= 0 && On(1200, 40).Left > 1270, "at the top and bottom rows it slides to stay on the screen, still beside the coin");

        ScreenBox sized = RunMapHover.Coin(500, 500, new[] { new ScreenBox(440, 440, 120, 120), new ScreenBox(0, 0, 1920, 1080), new ScreenBox(480, 480, 60, 60), new ScreenBox(700, 440, 120, 120) }, map);
        Check(sized.X == 440 && sized.W == 120, "the coin is its largest part of a coin's size, not a line's or another's");
        ScreenBox guessed = RunMapHover.Coin(500, 500, new ScreenBox[0], map);
        Check(!guessed.Empty && guessed.CenterX == 500 && guessed.CenterY == 500, "a coin with nothing to measure still has a box");
        Check(!RunMapHover.Moved(10, 10, 10.4f, 10, 1080) && RunMapHover.Moved(10, 10, 10, 14, 1080), "a scrolling coin is told from a still one");

        // The plugin's side, pinned in the source.
        string power = File.ReadAllText(Path.Combine(root, "plugin", "NativeRunMapPower.cs"));
        string probe = File.ReadAllText(Path.Combine(root, "plugin", "NativeRunMapProbe.cs"));
        string build = File.ReadAllText(Path.Combine(root, "plugin", "NativeRunMap.cs"));
        Check(power.Contains("if (power == null || !Make(power)) return true;") && power.Contains("catch (Exception error) { Fail(error); return true; }"),
            "a card that cannot be made leaves the coin's text");
        // The user, 23/12: the card came out over twice its size, its mana gem off the screen: only its round frame was measured.
        ScreenBox joined = RunMapHover.Union(RunMapHover.Union(default, new ScreenBox(10, 40, 20, 20)), new ScreenBox(0, 0, 40, 50));
        Check(joined.X == 0 && joined.Y == 0 && joined.W == 40 && joined.H == 60 && !power.Contains("NativeRunVisitKit.Measure("),
            "the card is measured whole, with its banner and its mana gem");
        Check(probe.Contains("NativeRunMapPower.Tick()") && probe.Contains("NativeRunMapPower.Forget()"), "the card lives only while the run's map is up");
        Check(build.Contains("HeroPowerOf(boss.Hero) ?? boss.HeroPower"), "the card is the Hero Power the engine gives the boss");
    }
}
