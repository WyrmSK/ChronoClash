using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using SabberStoneCore.Enums;
using EngineCards = SabberStoneCore.Model.Cards;

// remix 8.32 (the user: "los poderes de héroe le sacan la gracia a las cartas de héroe; vamos a sacar la elección de poder de
// héroe y dejar el poder de héroe estándar nomás"): the option that turns the run's hero power choice off
// (RunEngine.HeroPowerChoiceOff, the plugin's [Remix] HeroPowerChoice). Off: no pick of 3 and no power drawn from the seed, no
// camp upgrade (the camp offers its removal only), every fight plays the class's own hero power, a saved run's chosen or
// upgraded power included. On: the run as before. Played on the shipped 9-class definition with remix/heropowers/heropowers.json
// and the camp. Program.Main calls Run and adds the checks to its count.
internal static class RunHeroPowerChoiceOffTests
{
    private static int checks;

    private static void Check(bool condition, string message)
    {
        if (!condition) throw new InvalidOperationException("FAIL: hero power choice off: " + message);
        checks++;
    }

    private static string Read(params string[] parts) => File.ReadAllText(Path.Combine(new[] { AppContext.BaseDirectory }.Concat(parts).ToArray()));

    private static readonly Dictionary<string, string> ClassHero = new Dictionary<string, string>(StringComparer.Ordinal) {
        { "WARRIOR", "HERO_01" }, { "SHAMAN", "HERO_02" }, { "ROGUE", "HERO_03" }, { "PALADIN", "HERO_04" }, { "HUNTER", "HERO_05" },
        { "DRUID", "HERO_06" }, { "WARLOCK", "HERO_07" }, { "MAGE", "HERO_08" }, { "PRIEST", "HERO_09" } };

    internal static int Run(Func<string, bool> playable, Func<string, bool> labelled, Func<string, IEnumerable<string>> classCards)
    {
        checks = 0;
        // remix/tools/remix8.py's hero_powers(): heropowers.json's byClass, basic and any under "pick" (its other keys are ignored).
        string powersJson = Read("remix", "heropowers.json").Trim();
        string Block(string pick) => "\"heroPowers\": { \"pick\": \"" + pick + "\", " + powersJson.Substring(1).TrimEnd('}').Trim() + " }, ";
        var powersRow = NpcWorldJson.Object(NpcWorldJson.Parser(powersJson));
        var basic = NpcWorldJson.Object(powersRow["basic"]);
        string shipped = Read("data", "runs", "loot-v1.json");
        RunDefinition Def(string pick) => RunDefinition.Parse(shipped.Replace("\"version\": 1,", "\"version\": 1, " + Block(pick) + "\"camp\": {}, "));
        RunDefinition choose = Def("choose"), random = Def("random");
        RunEngine Engine(RunDefinition definition, bool choiceOff) => new RunEngine(RunAdmission.Evaluate(definition, playable, labelled, classCards, RunAffixCards.Engine),
            allowIncomplete: true) { HeroPowerChoiceOff = choiceOff, MapRuns = true };
        RunEngine on = Engine(choose, false), off = Engine(choose, true), randomOn = Engine(random, false), randomOff = Engine(random, true);
        var classes = choose.Classes.Select(c => c.Class).ToList();
        Check(classes.Count == 9 && ClassHero.Keys.All(classes.Contains) && choose.Remix.HeroPowers.Choose && choose.Remix.Camp != null && !random.Remix.HeroPowers.Choose,
            "the shipped definition has the 9 classes, the hero power choice and the camp");
        Check(!new RunEngine(on.Admission, allowIncomplete: true).HeroPowerChoiceOff && on.HeroPowerChoice == choose.Remix.HeroPowers && off.HeroPowerChoice == null,
            "the engine keeps the choice unless it is told to turn it off");

        // ---- The class's own hero power: the basic one of heropowers.json ----
        foreach (string cls in classes)
        {
            string own = EngineCards.FromAssetId(EngineCards.FromId(ClassHero[cls])[GameTag.HERO_POWER]).Id;
            Check(own == NpcWorldJson.Text(basic, cls), cls + "'s hero plays its basic power (" + own + ")");
        }

        // ---- Whole runs on the map, every class: no pick, no upgrade, the hero's own power in every fight ----
        int fights = 0, camps = 0, campVisits = 0, removals = 0, onPicks = 0, onUpgrades = 0, onServed = 0;
        foreach (string cls in classes)
            for (long seed = 1; seed <= 6; seed++)
                foreach (bool isOff in new[] { false, true })
                {
                    RunEngine engine = isOff ? off : on;
                    RunState run = engine.Start(cls, ClassHero[cls], seed * 7919 + cls.Length);
                    Check(run.Remix.Camp && run.Remix.Map, "the run is played on the map with the camp (" + cls + ")");
                    if (!isOff && run.Offer?.Kind == RunRewardKind.HeroPower) onPicks++;
                    for (int guard = 0; guard < 400 && run.Status == RunStatus.Active; guard++)
                    {
                        if (run.Offer != null)
                        {
                            if (isOff) Check(run.Offer.Kind != RunRewardKind.HeroPower && run.PendingRewards.All(k => k != RunRewardKind.HeroPower),
                                "no hero power pick (" + cls + ", seed " + seed + ")");
                            if (run.Offer.Kind == RunRewardKind.Shop)
                            {
                                List<RunShopTab> tabs = engine.ShopTabs(run);
                                if (isOff)
                                {
                                    Check(run.Remix.Shop?.Place == RunPlaces.Camp && !tabs.Contains(RunShopTab.CampPower) && engine.CampUpgrade(run) == null
                                        && tabs.Where(t => t != RunShopTab.CampDiscount).SequenceEqual(new[] { RunShopTab.CampRemove }) && engine.ShopEntries(run, RunShopTab.CampRemove).Count > 0
                                        && tabs.Contains(RunShopTab.CampDiscount) == engine.CampDiscountOffered(run),
                                        "the camp offers its removal and (remix 8.37) the discount of the hero's own power, no upgrade (" + cls + ", seed " + seed + ")");
                                    camps++;
                                    int size = run.Deck.Count;
                                    engine.ShopShow(run, RunShopTab.CampRemove);
                                    engine.Buy(run, 0);
                                    Check(run.Deck.Count == size - 1 && !engine.ShopOpen(run) && run.Remix.HeroPower == null, "the removal is the camp's one choice");
                                    removals++;
                                }
                                else
                                {
                                    if (tabs.Contains(RunShopTab.CampPower))
                                    {
                                        onUpgrades++;
                                        engine.ShopShow(run, RunShopTab.CampPower);
                                        engine.Buy(run, 0);
                                    }
                                    else engine.Skip(run);
                                }
                                continue;
                            }
                            // On: an even seed takes a power, an odd one keeps the hero's own (so the camp can upgrade it).
                            if (!isOff && run.Offer.Kind == RunRewardKind.HeroPower && seed % 2 == 1) engine.Skip(run);
                            else engine.Choose(run, 0);
                            continue;
                        }
                        RunMapLayout layout = engine.MapLayout(run);
                        var open = engine.MapStates(run).Where(p => p.Value == RunMapNodeState.Unlocked).Select(p => layout.ById(p.Key)).OrderBy(n => n.Id).ToList();
                        RunMapNode camp = open.FirstOrDefault(n => n.Kind == RunMapKind.Camp);
                        RunMapNode fight = open.FirstOrDefault(n => n.IsRoundFight) ?? open.FirstOrDefault(n => n.IsFight);
                        if (camp != null) { if (isOff) campVisits++; engine.VisitMapNode(run, camp.Id); continue; }
                        if (fight == null) { engine.VisitMapNode(run, open.First().Id); continue; }
                        engine.SelectMapFight(run, fight.Id);
                        RunEncounter encounter = engine.NextEncounter(run);
                        if (isOff)
                        {
                            Check(encounter.HeroPower == null && encounter.ToSpec(choose).PlayerHeroPower == null && run.Remix.HeroPower == null && encounter.Boss.HeroPower == choose.Boss(encounter.Boss.Id).HeroPower,
                                "the fight plays the hero's own power and the boss keeps its own (" + cls + ", seed " + seed + ", round " + encounter.Round + ")");
                            fights++;
                        }
                        else if (encounter.HeroPower != null) onServed++;
                        engine.ResolveFight(run, RunFightResult.Won);
                    }
                    Check(run.Status == RunStatus.Won, "the run is won through every round (" + cls + ", seed " + seed + ", " + (isOff ? "off" : "on") + ")");
                }
        Check(fights >= 9 * 6 * 8 && camps > 50 && removals == camps && campVisits == camps && onPicks == 9 * 6 && onUpgrades > 0 && onServed > 100,
            "with the choice on the same runs pick and upgrade (" + onPicks + " picks, " + onUpgrades + " upgrades, " + onServed + " fights with another power); off, "
            + fights + " fights and " + camps + " camps with none, each camp visit with its removal (" + campVisits + ")");

        // ---- "random": no power drawn while off ----
        foreach (string cls in classes)
            for (long seed = 1; seed <= 20; seed++)
            {
                RunState a = randomOn.Start(cls, ClassHero[cls], seed), b = randomOff.Start(cls, ClassHero[cls], seed);
                Check(a.Remix.HeroPower != null && randomOn.NextEncounter(a).HeroPower == a.Remix.HeroPower, "with the choice on a power is drawn (" + cls + ")");
                Check(b.Remix.HeroPower == null && randomOff.NextEncounter(b).HeroPower == null && b.Offer?.Kind != RunRewardKind.HeroPower,
                    "without it the hero's own power plays (" + cls + ")");
            }

        // ---- A saved run: a power chosen or upgraded before turning the option off plays the hero's own ----
        RunState saved = on.Start("MAGE", "HERO_08", 77);
        Check(saved.Offer?.Kind == RunRewardKind.HeroPower, "with the choice on the run opens on the pick");
        RunState atPick = saved.Clone();
        on.Choose(saved, 0);
        Check(saved.Remix.HeroPower != null && on.ServedHeroPower(saved) == saved.Remix.HeroPower, "the pick serves the chosen power");
        Check(off.ServedHeroPower(saved) == null && off.NextEncounter(saved).HeroPower == null, "turned off, a saved run's chosen power is the hero's own");
        off.Choose(atPick, 0);
        Check(atPick.Remix.HeroPower == null && off.NextEncounter(atPick).HeroPower == null, "turned off, a run saved on its pick keeps the hero's own power");
        RunState upgraded = on.Start("MAGE", "HERO_08", 78);
        while (upgraded.Offer != null) on.Skip(upgraded);
        upgraded.Remix.HeroPower = "AT_132_MAGE";
        Check(on.ServedHeroPower(upgraded) == "AT_132_MAGE" && off.ServedHeroPower(upgraded) == null, "turned off, a camp's upgrade is the hero's own power");

        Console.WriteLine("hero power choice off 8.32: " + fights + " fights and " + camps + " camps over 9 classes with the class's own power; on, "
            + onPicks + " picks, " + onUpgrades + " camp upgrades");
        return checks;
    }
}
