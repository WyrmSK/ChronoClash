using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using SabberStoneCore.Actions;
using EngineCard = SabberStoneCore.Model.Card;
using EngineCards = SabberStoneCore.Model.Cards;

// remix 8.31 (the user: "por ahora vamos a empezar sacando los afijos y de ahí vemos"; "creo que innata es bueno igual"): the
// option that turns the run's affixes off (RunEngine.AffixesOff, the plugin's [Remix] Affixes). Off: no offer, shop, place,
// smithy gild or boss rolls an affix, no challenge is offered; the smithy's
// Innate (and Innate+ on a golden copy) and Lighten still work and golden copies stay golden. On: the run as before.
// Program.Main calls Run and adds the checks to its count.
internal static class RunAffixesOffTests
{
    private static int checks;

    private static void Check(bool condition, string message)
    {
        if (!condition) throw new InvalidOperationException("FAIL: affixes off: " + message);
        checks++;
    }

    private static string Read(params string[] parts) => File.ReadAllText(Path.Combine(new[] { AppContext.BaseDirectory }.Concat(parts).ToArray()));

    private static bool NoAffix(RunOffer offer) => offer.Options.All(o => o.Affixes == null || o.Affixes.All(a => a == null));

    internal static int Run(Func<string, bool> playable, Func<string, bool> labelled, Func<string, IEnumerable<string>> classCards)
    {
        checks = 0;
        string fixture = Program.WithLabRounds(Program.WithShopRounds(Read("fixtures", "complete-run.json"))).Replace(
            "\"passive\": [\"CS2_182\", \"CS2_120\", \"CS2_171\", \"CS2_172\", \"CS2_119\"]",
            "\"passive\": [\"CS2_182\", \"CS2_120\", \"CS2_171\", \"CS2_172\", \"CS2_179\", \"CS2_119\", \"CS2_118\"]");
        const string challenges = "\"challenges\": { \"list\": [ { \"id\": \"lean-deck\", \"card\": \"DAL_366t1\", \"atWin\": 5, \"deckAtMost\": 15 }, "
            + "{ \"id\": \"no-treasure\", \"card\": \"DAL_366t2\", \"atWin\": 1, \"passivesAtMost\": 0 } ] }, ";
        string head = "\"version\": 1, \"rerollsPerOffer\": 1, \"tripleMerge\": true, "
            + Program.LegendaryBlock.Replace("\"chance\": [10, 15, 25, 35, 45, 55, 65, 75]", "\"chance\": 100") + " " + Program.ShopBlock + " " + Program.LabBlock + " "
            + Program.BossAffixBlock + challenges + "\"smithy\": {}, ";
        RunDefinition definition = RunDefinition.Parse(fixture.Replace("\"version\": 1,", head));
        RunEngine Engine(bool affixesOff, bool map = false) => new RunEngine(RunAdmission.Evaluate(definition, playable, labelled, classCards, RunAffixCards.Engine),
            allowIncomplete: true) { AffixesOff = affixesOff, MapRuns = map };
        RunEngine on = Engine(false), off = Engine(true);
        Check(!new RunEngine(on.Admission, allowIncomplete: true).AffixesOff && on.AffixRules == definition.Affixes && off.AffixRules == null && definition.Affixes != null,
            "the engine keeps the affixes unless it is told to turn them off");

        // ---- Whole runs: nothing rolls an affix ----
        int onAffixed = 0, onBoss = 0, offers = 0, shops = 0, fights = 0;
        for (long seed = 1; seed <= 12; seed++)
        {
            RunState a = on.Start("MAGE", "HERO_08", seed), b = off.Start("MAGE", "HERO_08", seed);
            Check(a.Offer != null && a.Offer.Kind == RunRewardKind.Challenge, "with affixes a run opens on the challenges (seed " + seed + ")");
            Check(b.Offer == null || b.Offer.Kind != RunRewardKind.Challenge, "without affixes no challenge is offered (seed " + seed + ")");
            foreach (var pair in new[] { new { Engine = on, Run = a, Off = false }, new { Engine = off, Run = b, Off = true } })
            {
                RunEngine engine = pair.Engine;
                RunState run = pair.Run;
                for (int guard = 0; guard < 200 && run.Status == RunStatus.Active; guard++)
                {
                    if (run.Offer == null)
                    {
                        RunEncounter encounter = engine.NextEncounter(run);
                        bool bossAffixed = encounter.BossAffixes != null && encounter.BossAffixes.Count > 0
                            || encounter.BossHandAffixes != null && encounter.BossHandAffixes.Count > 0;
                        if (pair.Off)
                        {
                            Check(!bossAffixed, "a boss rolls no affix (seed " + seed + ", round " + encounter.Round + ")");
                            Check(encounter.DeckAffixes.All(c => c.All(RunPlaces.IsMark)),
                                "the deck plays with no affix (seed " + seed + ")");
                            fights++;
                        }
                        else if (bossAffixed) onBoss++;
                        engine.ResolveFight(run, RunFightResult.Won);
                        continue;
                    }
                    if (run.Offer.Kind == RunRewardKind.Shop || run.Offer.Kind == RunRewardKind.Lab)
                    {
                        var tabs = engine.ShopTabs(run);
                        var entries = tabs.SelectMany(t => engine.ShopEntries(run, t)).ToList();
                        if (pair.Off)
                        {
                            Check(!tabs.Contains(RunShopTab.Affixes) && entries.All(e => RunEngine.EntryAffixes(run, e).All(RunPlaces.IsMark)),
                                "the " + run.Offer.Kind + " sells no affix (seed " + seed + ")");
                            shops++;
                        }
                        else if (tabs.Contains(RunShopTab.Affixes) || entries.Any(e => RunEngine.EntryAffixes(run, e).Count > 0)) onAffixed++;
                        engine.Skip(run);
                        continue;
                    }
                    if (pair.Off)
                    {
                        Check(NoAffix(run.Offer), run.Offer.Kind + " offers no affix (seed " + seed + ")");
                        offers++;
                    }
                    else if (!NoAffix(run.Offer)) onAffixed++;
                    engine.Choose(run, 0);
                    if (pair.Off) Check(RunCopies.DeckAffixes(run).All(c => c.All(RunPlaces.IsMark)), "the deck holds no affix (seed " + seed + ")");
                }
            }
        }
        Check(onAffixed > 20 && onBoss > 5 && offers > 50 && shops > 10 && fights > 50,
            "with affixes the same runs roll them (" + onAffixed + " offers and visits, " + onBoss + " bosses); without, " + offers + " offers, " + shops + " visits, " + fights + " fights");

        // ---- The same seed: on is the run as before ----
        RunEngine before = new RunEngine(RunAdmission.Evaluate(definition, playable, labelled, classCards, RunAffixCards.Engine), allowIncomplete: true);
        for (long seed = 1; seed <= 6; seed++)
        {
            RunState x = before.Start("MAGE", "HERO_08", seed), y = on.Start("MAGE", "HERO_08", seed);
            for (int step = 0; step < 6 && x.Offer != null; step++)
            {
                string Signature(RunOffer o) => o.Kind + ":" + string.Join(";", o.Options.Select(p => string.Join(",", p.Cards) + "/" + string.Join(",", p.Affixes ?? new List<string>())));
                Check(Signature(x.Offer) == Signature(y.Offer), "the option on draws as before (seed " + seed + ")");
                before.Choose(x, 0);
                on.Choose(y, 0);
            }
        }

        // ---- The smithy without affixes: Gild makes golden, Innate and Lighten work, Innate+ on the golden copy ----
        RunEngine smithy = Engine(true, map: true);
        RunState shop = smithy.Start("MAGE", "HERO_08", 350);
        while (shop.Offer != null) smithy.Choose(shop, 0);
        shop.Remix.Earn(RunCurrency.Gold, 1000);
        smithy.OpenVisitForTest(shop, RunRewardKind.Smithy);
        Check(smithy.ShopTabs(shop).SequenceEqual(new[] { RunShopTab.Golden, RunShopTab.Innate, RunShopTab.Lighten, RunShopTab.CampDiscount }), "the smithy shows its four jobs");
        List<RunShopEntry> golden = smithy.ShopEntries(shop, RunShopTab.Golden);
        RunShopEntry gild = golden.First(e => smithy.Admission.AffixCards.TypeOf(e.Card) == "MINION" && smithy.Admission.AffixCards.CostOf(e.Card) >= 1);
        Check(golden.Count > 0 && RunEngine.EntryGolden(shop, gild) && RunEngine.EntryAffixes(shop, gild).Count == 0, "the gild shows the copy golden, with no rolled affix");
        smithy.ShopShow(shop, RunShopTab.Golden, golden.IndexOf(gild) / RunShopPages.Size(RunShopTab.Golden));
        smithy.Buy(shop, golden.IndexOf(gild) % RunShopPages.Size(RunShopTab.Golden));
        Check(RunCopies.IsGolden(shop, gild.Card, gild.Copy) && RunCopies.AffixesOf(shop, gild.Card, gild.Copy).Count == 0, "gilding makes the copy golden and adds no affix");
        List<RunShopEntry> innate = smithy.ShopEntries(shop, RunShopTab.Innate);
        RunShopEntry mark = innate.First(e => e.Card == gild.Card && e.Copy == gild.Copy);
        smithy.ShopShow(shop, RunShopTab.Innate, innate.IndexOf(mark) / RunShopPages.Size(RunShopTab.Innate));
        smithy.Buy(shop, innate.IndexOf(mark) % RunShopPages.Size(RunShopTab.Innate));
        var deckAffixes = RunCopies.DeckAffixes(shop);
        var deckGolden = RunCopies.DeckGolden(shop);
        int position = Enumerable.Range(0, deckAffixes.Count).Single(i => deckAffixes[i].Contains(RunPlaces.Innate));
        Check(deckGolden[position] && shop.Deck[position] == gild.Card && deckAffixes[position].SequenceEqual(new[] { RunPlaces.Innate }),
            "the golden copy plays innate, and nothing else");
        EngineCard played = RunAffixes.Golden(RunAffixes.Apply(EngineCards.FromId(gild.Card), deckAffixes[position], null, true));
        Check(RunAffixes.IsInnate(played) && RunAffixes.IsPlus(played), "a golden innate copy is Innate+ (one more copy in the opening hand)");
        List<RunShopEntry> lighten = smithy.ShopEntries(shop, RunShopTab.Lighten);
        Check(lighten.Count > 0, "the lighten job has cards");
        RunShopEntry light = lighten.First();
        smithy.ShopShow(shop, RunShopTab.Lighten, lighten.IndexOf(light) / RunShopPages.Size(RunShopTab.Lighten));
        smithy.Buy(shop, lighten.IndexOf(light) % RunShopPages.Size(RunShopTab.Lighten));
        Check(RunCopies.AffixesOf(shop, light.Card, light.Copy).Contains(RunPlaces.Lightened), "the lighten job marks the copy");
        Console.WriteLine("affixes off 8.31: " + offers + " offers, " + shops + " visits and " + fights + " fights with no affix; on, " + onAffixed
            + " affixed offers and visits and " + onBoss + " affixed bosses");
        return checks;
    }
}
