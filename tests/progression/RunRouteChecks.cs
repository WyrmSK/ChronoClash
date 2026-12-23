// Remix 9.4: what the run mode opens on, the way out of its screens (plugin/RunRouteRules.cs), and the standalone Dungeon Run that
// pays the profile nothing (LocalProfile.RunRewardsOff).
internal static class RunRouteChecks
{
    private static void Check(bool condition, string message)
    {
        if (!condition) throw new Exception("run route: " + message);
    }

    internal static void Run(string root)
    {
        RunState On(RunStatus status, bool seen = false) => new RunState { Status = status, RunEndSeen = seen };
        Check(RunRouteRules.First(null, false, true) == RunFirstScreen.HeroPicker, "no run: the hero picker");
        Check(RunRouteRules.First(On(RunStatus.Active), true, true) == RunFirstScreen.Map, "a run with nothing to choose: its map");
        Check(RunRouteRules.First(On(RunStatus.Active), false, true) == RunFirstScreen.RunScreen, "a run with a choice or a visit open: the run screen");
        foreach (RunStatus over in new[] { RunStatus.Won, RunStatus.Lost })
            Check(RunRouteRules.First(On(over), false, true) == RunFirstScreen.RunScreen
                && RunRouteRules.First(On(over, seen: true), false, true) == RunFirstScreen.HeroPicker, over + ": its end once, then the hero picker");
        Check(RunRouteRules.First(On(RunStatus.Retired), false, true) == RunFirstScreen.HeroPicker, "a retired run has no end screen");
        Check(RunRouteRules.First(null, false, false) == RunFirstScreen.RunScreen, "a guest-hero mode keeps the client's own way");
        Check(RunRouteRules.OpensMapFrom("HUB") && RunRouteRules.OpensMapFrom("GAME_MODE") && !RunRouteRules.OpensMapFrom("GAMEPLAY")
            && !RunRouteRules.OpensMapFrom("LETTUCE_MAP") && !RunRouteRules.OpensMapFrom("ADVENTURE"), "the map opens straight only from the home and Modes screens");
        Check(RunRouteRules.Back(false, false) == "picker" && RunRouteRules.Back(false, true) == "picker" && RunRouteRules.Back(true, false) == "modes"
            && RunRouteRules.Back(true, true) == "stay", "Back: the run's end goes on to the picker, a run goes to Modes, and the standalone game has no way out");
        Check(RunRouteRules.OfferButtonSlots(false, true, true) == (1, 2) && RunRouteRules.OfferButtonSlots(false, false, true).Reroll == 1
            && RunRouteRules.OfferButtonSlots(true, true, true) == (1, 0) && RunRouteRules.OfferButtonSlots(true, false, true).Reroll == 0
            && RunRouteRules.OfferButtonSlots(true, true, false).Skip == 0 && RunRouteRules.SlotStep(56f, 9f) == 74f,
            "Reroll has Back's place where Back is not drawn, Skip sits on its frame, and alone has the place");
        Check(RunRouteRules.LeavesHome(true, true, 0) && !RunRouteRules.LeavesHome(false, true, 0) && !RunRouteRules.LeavesHome(true, false, 0)
            && !RunRouteRules.LeavesHome(true, true, RunRouteRules.HomeTries), "only the standalone game leaves the home screen, and not for ever");
        Check(!RunRouteRules.Uncovers(false, false, false, 10f) && RunRouteRules.Uncovers(true, false, false, 1f) && RunRouteRules.Uncovers(false, true, false, 1f)
            && RunRouteRules.Uncovers(false, false, true, 1f) && RunRouteRules.Uncovers(false, false, false, RunRouteRules.CoverSeconds + 1), "the loading screen never stays for good");
        // Remix 9.23: the curtain over the way from the run screen to the map.
        Check(RunRouteRules.CurtainAfterFight(true, true, false, false) && !RunRouteRules.CurtainAfterFight(true, true, true, false)
            && !RunRouteRules.CurtainAfterFight(true, true, false, true) && !RunRouteRules.CurtainAfterFight(true, false, false, false)
            && !RunRouteRules.CurtainAfterFight(false, true, false, false), "after a fight the curtain is kept only when the map follows with nothing to choose");
        string Lifts(string scene, float onScene = 0f, bool box = false, bool choice = false, bool dialog = false, float down = 1f) =>
            RunRouteRules.CurtainLifts(scene, onScene, box, choice, dialog, down);
        Check(Lifts(null) == null && Lifts(null, down: 11f) == null && Lifts("ADVENTURE", 1f) == null && Lifts("LETTUCE_MAP", 0.5f, box: true) == null,
            "the curtain stays down while the scene changes, on the run screen until the map is asked for, and while the box opens on the map");
        Check(Lifts("LETTUCE_MAP") != null && Lifts("LETTUCE_MAP", RunRouteRules.CurtainBoxSeconds, box: true) != null, "the curtain goes up on the map, at the latest when the box is slow");
        Check(Lifts("ADVENTURE", 0f, choice: true) != null && Lifts("ADVENTURE", RunRouteRules.CurtainRunScreenSeconds) != null,
            "a choice, or a run screen that stays without the map, shows the run screen");
        Check(new[] { "GAMEPLAY", "HUB", "GAME_MODE", "TOURNAMENT" }.All(scene => Lifts(scene) != null) && Lifts(null, dialog: true) != null
            && Lifts(null, down: RunRouteRules.CurtainSeconds + 0.1f) != null && Lifts("LETTUCE_MAP", box: true, down: RunRouteRules.CurtainSeconds + 0.1f) != null,
            "the curtain never stays down for good: another scene, a dialog or the time limit lifts it");
        Check(RunRouteRules.CurtainSeconds > 8f + RunRouteRules.CurtainDownSeconds, "the curtain outlasts the map's own fallback (NativeRunRoute.MapWait)");

        const string relative = "data/runs/loot-v1.json";
        var definition = RunDefinition.Parse(File.ReadAllText(Path.Combine(RepoRoot.Find(relative), relative)));
        var engine = new RunEngine(RunAdmission.Evaluate(definition, _ => true, _ => true, null, RunAffixCards.Engine));
        (long Gold, long Dust, int Packs, int Receipts, int Xp) Paid(bool off, bool gold = false)
        {
            LocalProfile.RunRewardsOff = off; LocalProfile.RunGoldOnly = gold;
            try
            {
                using var profile = new LocalProfile(Path.Combine(root, "run-route-" + off + gold + ".xml"));
                long before = profile.Gold, dust = profile.DustBalance; int packs = profile.UnopenedPacks;
                var state = profile.StartRun(engine, "MAGE", "HERO_08", 5);
                while (state.Offer != null) state = RunPicks.Pick(profile, engine, 0);
                state = profile.ResolveRunFight(engine, profile.BeginRunFight(engine).Id, RunFightResult.Won, out RunFightXp xp);
                while (state.Offer != null) state = RunPicks.Pick(profile, engine, 0);
                int gained = xp.ClassXpAfter - xp.ClassXpBefore;
                profile.RetireRun(engine);
                return (profile.Gold - before, profile.DustBalance - dust, profile.UnopenedPacks - packs, profile.UnshownRunRewards(definition).Count, gained);
            }
            finally { LocalProfile.RunRewardsOff = LocalProfile.RunGoldOnly = false; }
        }
        var full = Paid(false);
        Check(full.Receipts == 1 && full.Xp > 0 && full.Gold + full.Dust + full.Packs > 0, "the full game pays a run: " + full);
        Check(Paid(true) == (0L, 0L, 0, 0, 0), "the standalone game pays nothing");
        Check(Paid(true, gold: true) == ((long)LocalProfile.RunFightGold, 0L, 0, 1, 0), "with a home screen and its shop it pays gold for each fight won, and nothing else");
        Console.WriteLine("PASS run route: first screen, ways out, standalone without rewards");
    }
}
