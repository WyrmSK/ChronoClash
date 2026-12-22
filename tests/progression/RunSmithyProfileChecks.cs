using EngineCards = SabberStoneCore.Model.Cards;

// remix 8.19: the smithy and the camp on the save (LocalRunRemix.Smithy and Camp, LocalRunShop.Place and Jobs). A run started with
// them keeps its flags, an open smithy, the jobs done on it and their marks survive a reload, and a run without them writes nothing new.
internal static class RunSmithyProfileChecks
{
    static void Check(bool condition, string message) { if (!condition) throw new Exception(message); Console.WriteLine("PASS " + message); }

    static bool Playable(string id) { try { return EngineCards.FromId(id).Implemented; } catch (KeyNotFoundException) { return false; } }
    static bool Labelled(string id) { try { return EngineCards.FromId(id) != null; } catch (KeyNotFoundException) { return false; } }

    const string Affixes = "\"affixes\": { \"chance\": 100, \"maxPerCard\": 3, \"tiers\": { \"common\": 70, \"rare\": 25, \"epic\": 5 }, \"pools\": { "
        + "\"MINION\": { \"common\": [\"taunt\", \"rush\"], \"rare\": [\"divine-shield\"], \"epic\": [\"cost-2\"] }, "
        + "\"WEAPON\": { \"common\": [\"sharpened\"], \"rare\": [\"lifesteal\"], \"epic\": [\"poisonous\"] }, "
        + "\"SPELL\": { \"common\": [\"potent\"], \"rare\": [\"twinspell\"], \"epic\": [\"cost-1\"] } } },";
    const string Stores = "\"shop\": { \"gold\": { \"start\": 40 } }, \"lab\": {},";

    internal static void Run(string dir)
    {
        string text = File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "runs", "complete-run.json"));
        RunDefinition definition = RunDefinition.Parse(text.Replace("\"version\": 1,", "\"version\": 1, " + Affixes + " " + Stores + " \"smithy\": {}, \"camp\": {},"));
        RunDefinition plainDef = RunDefinition.Parse(text.Replace("\"version\": 1,", "\"version\": 1, " + Affixes + " " + Stores));
        var engine = new RunEngine(RunAdmission.Evaluate(definition, Playable, Labelled, null, RunAffixCards.Engine)) { MapRuns = true };
        var plain = new RunEngine(RunAdmission.Evaluate(plainDef, Playable, Labelled, null, RunAffixCards.Engine)) { MapRuns = true };
        string path = Path.Combine(dir, "run-smithy-profile.xml");
        string marked = null;
        int copy = -1;
        using (var profile = new LocalProfile(path))
        {
            profile.CommitChange(next => 0);
            // The first seed whose map has a smithy right after a boss of its second row.
            RunState state = null;
            RunMapNode way = null;
            for (int seed = 1; seed <= 40 && way == null; seed++)
            {
                if (state != null) profile.RetireRun(engine);
                state = profile.StartRun(engine, "MAGE", "HERO_08", seed);
                while (state.Offer != null) state = profile.ChooseRunReward(engine, 0);
                state = profile.ResolveRunFight(engine, profile.BeginRunFight(engine).Id, RunFightResult.Won);
                while (state.Offer != null) state = profile.ChooseRunReward(engine, 0);
                RunMapLayout layout = engine.MapLayout(state);
                way = layout.Nodes.FirstOrDefault(n => n.Row == 1 && n.IsFight && n.Children.Any(c => layout.ById(c).Kind == RunMapKind.Smithy));
            }
            Check(way != null && state.Remix.Smithy && state.Remix.Camp, "run smithy: a run started with the smithy and the camp has them on its map");
            state = profile.SelectRunFight(engine, way.Id);
            state = profile.ResolveRunFight(engine, profile.BeginRunFight(engine).Id, RunFightResult.Won);
            while (state.Offer != null) state = profile.ChooseRunReward(engine, 0);
            RunMapLayout map = engine.MapLayout(state);
            int node = way.Children.First(c => map.ById(c).Kind == RunMapKind.Smithy);
            state = profile.VisitRunNode(engine, node);
            Check(engine.PlaceOpen(state) && state.Remix.Shop.Place == RunPlaces.Smithy, "run smithy: the node opens the smithy");
            state = profile.ShowRunShop(engine, RunShopTab.Innate);
            RunShopEntry entry = engine.ShopPage(state)[0];
            marked = entry.Card;
            copy = entry.Copy;
            int gold = state.Remix.Balance(RunCurrency.Gold);
            state = profile.BuyRunShopItem(engine, 0);
            Check(RunCopies.AffixesOf(state, marked, copy).Contains(RunPlaces.Innate) && state.Remix.Balance(RunCurrency.Gold) == gold - entry.Price
                && engine.PlaceOpen(state) && RunPlaces.Done(state.Remix.Shop, RunShopTab.Innate)
                && engine.ShopEntries(state, RunShopTab.Innate).All(e => !(e.Card == marked && e.Copy == copy)),
                "run smithy: the innate job marks the copy and the smithy stays open, the job on offer for other copies (remix 8.43)");
        }
        string saved = File.ReadAllText(path);
        Check(saved.Contains("<Smithy>true</Smithy>") && saved.Contains("<Camp>true</Camp>") && saved.Contains("<Place>smithy</Place>") && saved.Contains("<Jobs>"),
            "run smithy: the flags, the open smithy and its jobs are written");
        using (var profile = new LocalProfile(path))
        {
            RunState state = profile.RunOf(definition);
            Check(state.Remix.Smithy && state.Remix.Camp && engine.PlaceOpen(state) && state.Remix.Shop.Place == RunPlaces.Smithy
                && RunPlaces.Done(state.Remix.Shop, RunShopTab.Innate) && RunCopies.AffixesOf(state, marked, copy).Contains(RunPlaces.Innate),
                "run smithy: the open smithy, the job done and the mark survive a reload");
            state = profile.SkipRunReward(engine);
            Check(state.Offer == null && (state.Remix.Shop == null || state.Remix.Shop.Place == null), "run smithy: leaving closes the smithy");
            profile.RetireRun(engine);
        }

        // A run without the blocks writes neither flag nor place.
        string plainPath = Path.Combine(dir, "run-smithy-plain.xml");
        using (var profile = new LocalProfile(plainPath))
        {
            profile.CommitChange(next => 0);
            RunState state = profile.StartRun(plain, "MAGE", "HERO_08", 5);
            while (state.Offer != null) state = profile.ChooseRunReward(plain, 0);
            Check(!state.Remix.Smithy && !state.Remix.Camp, "run smithy: a run without the blocks has neither");
        }
        string plainSaved = File.ReadAllText(plainPath);
        Check(!plainSaved.Contains("<Smithy>") && !plainSaved.Contains("<Camp>") && !plainSaved.Contains("<Place>") && !plainSaved.Contains("<Jobs>"),
            "run smithy: a run without them saves nothing new");
    }
}
