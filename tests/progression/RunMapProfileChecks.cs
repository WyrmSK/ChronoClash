using EngineCards = SabberStoneCore.Model.Cards;

// remix 8.9: the run map on the save (LocalProfileRuns.VisitRunNode, LocalRunRemix.Map and MapVisits): a run on the map, the
// visit it made and the open visit all come back after a reload, and a run without the map writes nothing new.
internal static class RunMapProfileChecks
{
    static void Check(bool condition, string message) { if (!condition) throw new Exception(message); Console.WriteLine("PASS " + message); }

    static bool Playable(string id) { try { return EngineCards.FromId(id).Implemented; } catch (KeyNotFoundException) { return false; } }
    static bool Labelled(string id) { try { return EngineCards.FromId(id) != null; } catch (KeyNotFoundException) { return false; } }

    const string Affixes = "\"affixes\": { \"chance\": 100, \"maxPerCard\": 3, \"tiers\": { \"common\": 70, \"rare\": 25, \"epic\": 5 }, \"pools\": { "
        + "\"MINION\": { \"common\": [\"taunt\", \"rush\"], \"rare\": [\"divine-shield\"], \"epic\": [\"cost-2\"] }, "
        + "\"WEAPON\": { \"common\": [\"sharpened\"], \"rare\": [\"lifesteal\"], \"epic\": [\"poisonous\"] }, "
        + "\"SPELL\": { \"common\": [\"potent\"], \"rare\": [\"twinspell\"], \"epic\": [\"cost-1\"] } } },";
    const string Events = "\"events\": { \"chance\": 100, \"list\": [\"innkeeper\", \"fountain\"] },";

    internal static void Run(string dir)
    {
        EventsRetired(dir);
        Places(dir, "market");
        Places(dir, "sanctuary");
        Revive(dir);
        Offers(dir);
        string text = File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "runs", "complete-run.json"));
        RunDefinition definition = RunDefinition.Parse(text.Replace("\"version\": 1,", "\"version\": 1, " + Affixes + " " + Events));
        RunEngine Engine(bool map) => new RunEngine(RunAdmission.Evaluate(definition, Playable, Labelled, null, RunAffixCards.Engine)) { MapRuns = map };
        RunEngine engine = Engine(true);
        string path = Path.Combine(dir, "run-map-profile.xml");
        int node;
        using (var profile = new LocalProfile(path))
        {
            profile.CommitChange(next => 0);
            RunState state = profile.StartRun(engine, "MAGE", "HERO_08", 5);
            Check(state.Remix.Map && engine.MapOn(state), "run map: a run started with the map is on it");
            while (state.Offer != null) state = profile.ChooseRunReward(engine, 0);
            state = profile.ResolveRunFight(engine, profile.BeginRunFight(engine).Id, RunFightResult.Won);
            while (state.Offer != null) state = profile.ChooseRunReward(engine, 0);
            Check(!engine.EventOpen(state) && !engine.MapFightOpen(state) && engine.MapLayout(state).Version == RunMapLayout.CurrentVersion && state.Remix.MapPath.Count == 1,
                "run map: a win brings the next row of the map, with nothing picked on it");
            // The boss of the second row whose way leads to the event of the choice row after it.
            RunMapLayout firstLayout = engine.MapLayout(state);
            state = profile.SelectRunFight(engine, firstLayout.Nodes.First(n => n.Row == 1 && n.Children.Any(c => firstLayout.ById(c).Kind == RunMapKind.Event)).Id);
            Check(engine.MapFightOpen(state) && state.Remix.MapFightNode != 0 && state.NextBoss == engine.MapFight(state).Boss, "run map: a boss picked on the row is the fight to play");
            node = state.Remix.MapFightNode;
        }
        using (var profile = new LocalProfile(path))
        {
            RunState state = profile.RunOf(definition);
            Check(state.Remix.Map && state.Remix.MapVisits.Count == 0 && state.Remix.MapFightNode == node && state.Remix.MapPath.SequenceEqual(new[] { 1, node }) && engine.MapStates(state)[node] == RunMapNodeState.Unlocked && engine.MapFightOpen(state),
                "run map: the map, its way and the boss picked survive a reload");
            state = profile.ResolveRunFight(engine, profile.BeginRunFight(engine).Id, RunFightResult.Won);
            while (state.Offer != null) state = profile.ChooseRunReward(engine, 0);
            Check(state.BossesDefeated == 2 && state.Remix.MapFightNode == 0 && engine.MapStates(state)[node] == RunMapNodeState.Complete, "run map: the fight of the picked node is won through the save");
            RunMapNode event3 = engine.MapLayout(state).Nodes.First(n => n.Row == 2 && n.Kind == RunMapKind.Event);
            node = event3.Id;
            state = profile.VisitRunNode(engine, node);
            Check(engine.EventOpen(state) && state.Remix.MapVisits.SequenceEqual(new[] { node }) && state.Remix.MapPath.Last() == node, "run map: a visit opens its event");
        }
        using (var profile = new LocalProfile(path))
        {
            RunState state = profile.RunOf(definition);
            Check(engine.EventOpen(state) && state.Remix.MapVisits.SequenceEqual(new[] { node }) && state.Remix.MapVersion == RunMapLayout.CurrentVersion && engine.MapStates(state)[node] == RunMapNodeState.Complete,
                "run map: the visit made, its open event and the layout version survive a reload");
            while (state.Offer != null) state = profile.SkipRunReward(engine);
            Check(!engine.MapFightOpen(state) && engine.MapLayout(state).ById(node).Children.All(c => engine.MapStates(state)[c] == RunMapNodeState.Unlocked), "run map: leaving the visit opens the nodes it leads to");
        }
        using (var profile = new LocalProfile(path))
        {
            RunState state = profile.RunOf(definition);
            Check(!engine.MapFightOpen(state) && state.Remix.MapVisits.SequenceEqual(new[] { node }) && state.Remix.MapPath.Count == 3, "run map: the next row is open after a reload");
            Throws(() => profile.VisitRunNode(engine, node), "run map: the visit cannot be made twice");
            // Play with no node picked takes the first boss of the row (the map unable to open).
            state = profile.RunOf(definition);
            LocalRunFight begun = profile.BeginRunFight(engine);
            state = profile.RunOf(definition);
            Check(state.Remix.MapFightNode != 0 && state.Remix.MapPath.Count == 4 && state.NextBoss == engine.MapFight(state).Boss && begun.Encounter.Boss.Id == state.NextBoss, "run map: a fight started with none picked is the first of its row");
            profile.CancelRunFight(definition, begun.Id);
            state = profile.RetireRun(engine);
            Check(state.Status == RunStatus.Retired, "run map: a run on the map can be retired");
        }

        // A run saved with the first layout (no MapVersion element) comes back with it and plays on.
        string oldPath = Path.Combine(dir, "run-map-first-layout.xml");
        using (var profile = new LocalProfile(oldPath))
        {
            profile.CommitChange(next => 0);
            RunState state = profile.StartRun(engine, "MAGE", "HERO_08", 6);
            while (state.Offer != null) state = profile.ChooseRunReward(engine, 0);
            state = profile.ResolveRunFight(engine, profile.BeginRunFight(engine).Id, RunFightResult.Won);
            Check(state.Remix.MapVersion == RunMapLayout.CurrentVersion, "run map: a new run saves the layout it was started with");
            Check(LocalRunRemix.MaxMapVersion == RunMapLayout.CurrentVersion, "run map: the save validation knows the newest layout");
        }
        string current = File.ReadAllText(oldPath);
        string versionTag = "<MapVersion>" + RunMapLayout.CurrentVersion + "</MapVersion>";
        Check(current.Contains(versionTag) && current.Contains("<MapPath>"), "run map: the layout version and the way taken are written for a new run");
        // An old save: the first layout, and none of the third's fields.
        File.WriteAllText(oldPath, System.Text.RegularExpressions.Regex.Replace(current.Replace(versionTag, ""), "<MapPath>.*?</MapPath>", "", System.Text.RegularExpressions.RegexOptions.Singleline));
        using (var profile = new LocalProfile(oldPath))
        {
            RunState state = profile.RunOf(definition);
            Check(state != null && state.Remix.Map && state.Remix.MapVersion == 0 && engine.MapLayout(state).Version == 1 && engine.MapLayout(state).Nodes[0].Kind == RunMapKind.Start,
                "run map: a run saved before the layout versions comes back with the first layout");
            while (state.Offer != null) state = profile.ChooseRunReward(engine, 0);
            Check(engine.MapFightOpen(state) && engine.MapLayout(state).VisitsAfter(1).Count == 1, "run map: and plays on with it (the visit beside the next fight)");
        }

        // A run without the map writes nothing about it.
        string plainPath = Path.Combine(dir, "run-map-plain.xml");
        RunEngine plain = Engine(false);
        using (var profile = new LocalProfile(plainPath))
        {
            profile.CommitChange(next => 0);
            RunState state = profile.StartRun(plain, "MAGE", "HERO_08", 5);
            while (state.Offer != null) state = profile.ChooseRunReward(plain, 0);
            state = profile.ResolveRunFight(plain, profile.BeginRunFight(plain).Id, RunFightResult.Won);
            Check(!state.Remix.Map && state.Remix.MapVisits.Count == 0, "run map: a run without the map is not on it");
        }
        string saved = File.ReadAllText(plainPath);
        Check(!saved.Contains("<Map>") && !saved.Contains("<MapVisits>") && !saved.Contains("<MapVersion>"), "run map: a run without the map saves no map element");
    }

    // remix 8.53 (RunOfferRules): the cards the offers showed and the player passed over, and the ones of other classes taken from an
    // offer, come back after a reload; a run with none, or saved before, has no such element and loads.
    static void Offers(string dir)
    {
        string text = File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "runs", "complete-run.json"));
        RunDefinition definition = RunDefinition.Parse(text.Replace("\"version\": 1,", "\"version\": 1, \"archetypes\": { \"minStrength\": 6, \"tagWeights\": { \"beast\": 3 }, "
            + "\"keys\": [], \"cards\": { \"CS2_172\": [\"beast\"] }, \"offers\": {} }, "));
        RunEngine engine = new RunEngine(RunAdmission.Evaluate(definition, Playable, Labelled, null, RunAffixCards.Engine)) { MapRuns = true, GoldenCardsOff = true };
        string path = Path.Combine(dir, "run-offers.xml");
        Dictionary<string, string> Memory(RunState state) => state.Remix.Ignored.ToDictionary(p => p.Key, p => p.Value.Times + " " + p.Value.Rest);
        Dictionary<string, string> noted;
        using (var profile = new LocalProfile(path))
        {
            profile.CommitChange(next => 0);
            RunState state = profile.StartRun(engine, "MAGE", "HERO_08", 5);
            Check(!File.ReadAllText(path).Contains("<Ignored>") && !File.ReadAllText(path).Contains("<OtherClass>") && !File.ReadAllText(path).Contains("<Echo"), "offers: a run that passed over nothing saves no element of it");
            while (state.Offer != null) state = profile.ChooseRunReward(engine, 0);
            for (int fight = 0; fight < 2 && state.Remix.Ignored.Count == 0; fight++)
            {
                state = profile.ResolveRunFight(engine, profile.BeginRunFight(engine).Id, RunFightResult.Won);
                while (state.Offer != null) state = profile.ChooseRunReward(engine, 0);
            }
            noted = Memory(state);
            Check(noted.Count > 0, "offers: the run remembers the cards passed over");
        }
        // A card of another class taken from an offer (this definition has none): written as the run writes it.
        string saved = File.ReadAllText(path);
        Check(saved.Contains("</Ignored>"), "offers: the save names them");
        File.WriteAllText(path, saved.Replace("</Ignored>", "</Ignored><OtherClass><string>CS2_106</string></OtherClass><EchoTag>beast</EchoTag><EchoPasses>1</EchoPasses><EchoShown>true</EchoShown><Opening><string>beast</string></Opening><KeyPasses><LocalRunIgnored><Card>galakrond</Card><Times>2</Times><Rest>0</Rest></LocalRunIgnored></KeyPasses><Duplicated><LocalRunIgnored><Card>CS2_182</Card><Times>3</Times><Rest>0</Rest></LocalRunIgnored></Duplicated>"));
        using (var profile = new LocalProfile(path))
        {
            RunState state = profile.RunOf(definition);
            Check(Memory(state).OrderBy(p => p.Key).SequenceEqual(noted.OrderBy(p => p.Key)) && state.Remix.OtherClass.SequenceEqual(new[] { "CS2_106" }), "offers: both come back after a reload");
            Check(state.Remix.EchoTag == "beast" && state.Remix.EchoPasses == 1 && state.Remix.EchoShown && state.Remix.Opening.SequenceEqual(new[] { "beast" }), "offers: the echo and the first offer's archetypes too");
            Check(state.Remix.KeyPasses.Count == 1 && state.Remix.KeyPasses["galakrond"] == 2, "offers: the key cards passed over too");
            Check(state.Remix.Duplicated.Count == 1 && state.Remix.Duplicated["CS2_182"] == 3, "lab: the copies paid for come back after a reload");
            profile.CommitChange(next => 0);
            Check(File.ReadAllText(path).Contains("<EchoTag>beast</EchoTag>"), "offers: and are written again");
            Check(File.ReadAllText(path).Contains("<Card>galakrond</Card>"), "offers: the key cards passed over are written again");
            Check(File.ReadAllText(path).Contains("<Card>CS2_182</Card>"), "lab: the copies paid for are written again");
        }
        // The save as 8.52 wrote it.
        File.WriteAllText(path, System.Text.RegularExpressions.Regex.Replace(saved, "<Ignored>.*</Ignored>", "", System.Text.RegularExpressions.RegexOptions.Singleline));
        using (var profile = new LocalProfile(path))
        {
            RunState state = profile.RunOf(definition);
            Check(state != null && state.Status == RunStatus.Active && state.Remix.Ignored.Count == 0 && state.Remix.OtherClass.Count == 0, "offers: a run saved before 8.53 loads with nothing passed over");
        }
    }

    // remix 8.17 ("eventos los vamos a rajar", RunEngine.EventsOn): a run saved on layout 4 with its event open loads under a
    // definition that takes events out of new runs ("newRuns": false): its map keeps its event nodes and the event closes as always.
    // A new run under it has none.
    static void EventsRetired(string dir)
    {
        string text = File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "runs", "complete-run.json"));
        RunDefinition Def(string events) => RunDefinition.Parse(text.Replace("\"version\": 1,", "\"version\": 1, " + Affixes + " " + events));
        RunDefinition withEvents = Def(Events), retiredDef = Def(Events.Replace("\"chance\": 100,", "\"chance\": 100, \"newRuns\": false,"));
        RunEngine engine = new RunEngine(RunAdmission.Evaluate(withEvents, Playable, Labelled, null, RunAffixCards.Engine)) { MapRuns = true };
        RunEngine retired = new RunEngine(RunAdmission.Evaluate(retiredDef, Playable, Labelled, null, RunAffixCards.Engine)) { MapRuns = true };
        string path = Path.Combine(dir, "run-map-old-event.xml");
        int node;
        using (var profile = new LocalProfile(path))
        {
            profile.CommitChange(next => 0);
            RunState state = profile.StartRun(engine, "MAGE", "HERO_08", 5);
            while (state.Offer != null) state = profile.ChooseRunReward(engine, 0);
            state = profile.ResolveRunFight(engine, profile.BeginRunFight(engine).Id, RunFightResult.Won);
            while (state.Offer != null) state = profile.ChooseRunReward(engine, 0);
            RunMapLayout layout = engine.MapLayout(state);
            state = profile.SelectRunFight(engine, layout.Nodes.First(n => n.Row == 1 && n.Children.Any(c => layout.ById(c).Kind == RunMapKind.Event)).Id);
            state = profile.ResolveRunFight(engine, profile.BeginRunFight(engine).Id, RunFightResult.Won);
            while (state.Offer != null) state = profile.ChooseRunReward(engine, 0);
            node = engine.MapLayout(state).Nodes.First(n => n.Row == 2 && n.Kind == RunMapKind.Event && engine.MapStates(state)[n.Id] == RunMapNodeState.Unlocked).Id;
            state = profile.VisitRunNode(engine, node);
            Check(engine.EventOpen(state), "events retired: the run to save has its event open");
        }
        // The save as 8.16 wrote it: layout 4 (the same map as 5 with events on).
        string saved = File.ReadAllText(path);
        string version = "<MapVersion>" + RunMapLayout.CurrentVersion + "</MapVersion>";
        Check(saved.Contains(version), "events retired: the save names its layout");
        File.WriteAllText(path, saved.Replace(version, "<MapVersion>4</MapVersion>"));
        using (var profile = new LocalProfile(path))
        {
            RunState state = profile.RunOf(retiredDef);
            RunMapLayout layout = retired.MapLayout(state);
            Check(state.Remix.MapVersion == 4 && retired.EventOpen(state) && state.Offer != null && retired.MapStates(state)[node] == RunMapNodeState.Complete
                && layout.ById(node).Kind == RunMapKind.Event && layout.Nodes.Count(n => n.Kind == RunMapKind.Event) > 1,
                "events retired: an old save loads with its event open and its map's event nodes");
            while (state.Offer != null) state = profile.SkipRunReward(retired);
            Check(!retired.EventOpen(state) && layout.ById(node).Children.All(c => retired.MapStates(state)[c] == RunMapNodeState.Unlocked),
                "events retired: the open event closes as always and the way goes on");
        }
        using (var profile = new LocalProfile(path))
        {
            RunState state = profile.RunOf(retiredDef);
            Check(!retired.EventOpen(state) && state.Remix.MapVersion == 4, "events retired: and stays closed after a reload");
            state = profile.RetireRun(retired);
            state = profile.StartRun(retired, "MAGE", "HERO_08", 5);
            Check(state.Remix.MapVersion == RunMapLayout.CurrentVersion && state.Remix.MapVersion >= RunMapLayout.NoEventsVersion && !retired.MapLayout(state).Nodes.Any(n => n.Kind == RunMapKind.Event),
                "events retired: a new run's map has no event node");
        }
    }

    // remix 8.19: a run with a place (LocalRunRemix.Places, Pacts, Blessing, BlessingFights; LocalRunShop.Place): the place open,
    // what was paid in it and the blessing come back after a reload. The definition has the shop and one place, so every choice row
    // of the map shows both.
    static void Places(string dir, string place)
    {
        string text = File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "runs", "complete-run.json"));
        const string shop = "\"shop\": { \"gold\": { \"start\": 50, \"win\": 12, \"perRound\": 2, \"challenge\": 5 }, \"stock\": { \"cards\": 6, \"affixes\": 3, \"relics\": 3, \"affixCounts\": [50, 35, 15], \"golden\": 10 } },";
        RunDefinition definition = RunDefinition.Parse(text.Replace("\"version\": 1,", "\"version\": 1, " + Affixes + " " + shop + " \"" + place + "\": {},"));
        RunEngine engine = new RunEngine(RunAdmission.Evaluate(definition, Playable, Labelled, null, RunAffixCards.Engine)) { MapRuns = true };
        RunMapKind kind = place == "market" ? RunMapKind.Market : RunMapKind.Sanctuary;
        string path = Path.Combine(dir, "run-place-" + place + ".xml");
        int node;
        using (var profile = new LocalProfile(path))
        {
            profile.CommitChange(next => 0);
            RunState state = profile.StartRun(engine, "MAGE", "HERO_08", 5);
            Check(state.Remix.Places, "places (" + place + "): a new run on the map has them");
            while (state.Offer != null) state = profile.ChooseRunReward(engine, 0);
            state = profile.ResolveRunFight(engine, profile.BeginRunFight(engine).Id, RunFightResult.Won);
            while (state.Offer != null) state = profile.ChooseRunReward(engine, 0);
            RunMapLayout layout = engine.MapLayout(state);
            state = profile.SelectRunFight(engine, layout.Nodes.First(n => n.Row == 1 && n.Children.Any(c => layout.ById(c).Kind == kind)).Id);
            state = profile.ResolveRunFight(engine, profile.BeginRunFight(engine).Id, RunFightResult.Won);
            while (state.Offer != null) state = profile.ChooseRunReward(engine, 0);
            node = layout.Nodes.First(n => n.Row == 2 && n.Kind == kind && engine.MapStates(state)[n.Id] == RunMapNodeState.Unlocked).Id;
            state = profile.VisitRunNode(engine, node);
            Check(engine.PlaceOpen(state) && state.Remix.Shop.Place == place, "places (" + place + "): its node opens it");
            if (place == "market")
            {
                state = profile.ShowRunShop(engine, RunShopTab.MarketPact);
                state = profile.BuyRunShopItem(engine, 0);
                Check(state.Remix.Pacts == 1 && engine.PlaceOpen(state), "places (market): a pact is made and the market stays open");
            }
            else
            {
                state = profile.ShowRunShop(engine, RunShopTab.Blessing);
                int index = engine.ShopEntries(state, RunShopTab.Blessing).FindIndex(e => e.Item.Target == RunBlessings.Mana);
                state = profile.BuyRunShopItem(engine, index);
                Check(state.Remix.Blessing == RunBlessings.Mana && state.Remix.BlessingFights == 3, "places (sanctuary): the mana blessing is taken");
            }
        }
        string saved = File.ReadAllText(path);
        Check(saved.Contains("<Places>true</Places>") && (place == "market" ? saved.Contains("<Pacts>1</Pacts>") && saved.Contains("<Place>market</Place>")
            : saved.Contains("<Blessing>mana</Blessing>") && saved.Contains("<BlessingFights>3</BlessingFights>")), "places (" + place + "): the save writes them");
        using (var profile = new LocalProfile(path))
        {
            RunState state = profile.RunOf(definition);
            Check(state.Remix.Places && engine.MapLayout(state).ById(node).Kind == kind && state.Remix.MapVisits.Contains(node), "places (" + place + "): the map and its place survive a reload");
            if (place == "market")
            {
                Check(state.Remix.Pacts == 1 && engine.PlaceOpen(state) && state.Remix.Shop.Place == "market" && engine.ShopEntries(state, RunShopTab.MarketCurse).All(e => e.Currency == "curse"),
                    "places (market): the pact and the open market survive a reload");
                while (state.Offer != null) state = profile.SkipRunReward(engine);
                Check(!engine.PlaceOpen(state) && state.Remix.Shop?.Place == null, "places (market): leaving it closes it");
                RunState unpacted = state.Clone();
                unpacted.Remix.Pacts = 0;
                Check(engine.NextEncounter(state).BossStartingMana == Math.Min(10, engine.NextEncounter(unpacted).BossStartingMana + 1), "places (market): the next boss starts with one more mana crystal");
            }
            else
            {
                while (state.Offer != null) state = profile.SkipRunReward(engine);
                Check(state.Remix.Blessing == RunBlessings.Mana && engine.NextEncounter(state).ToSpec(definition).PlayerHand.Contains(RunBlessings.Coin),
                    "places (sanctuary): the blessing survives a reload and reaches the fight");
            }
        }
        // A run without places writes none of their elements.
        string plain = Path.Combine(dir, "run-place-none-" + place + ".xml");
        using (var profile = new LocalProfile(plain))
        {
            profile.CommitChange(next => 0);
            RunDefinition none = RunDefinition.Parse(text.Replace("\"version\": 1,", "\"version\": 1, " + Affixes + " " + shop));
            profile.StartRun(new RunEngine(RunAdmission.Evaluate(none, Playable, Labelled, null, RunAffixCards.Engine)) { MapRuns = true }, "MAGE", "HERO_08", 5);
        }
        string written = File.ReadAllText(plain);
        Check(!written.Contains("<Places>") && !written.Contains("<Pacts>") && !written.Contains("<Blessing>") && !written.Contains("<Place>"), "places: a run without them saves no element of theirs");
    }

    // remix 8.25: the revive on the save. A run lost with its revive on offer stays Lost and pending after a reload (no end reward,
    // no RunEndSeen); reviving opens the row's other fight and locks the killer, and the used revive comes back after a reload; a run
    // saved before has none of the new elements and loads with its revive unused.
    static void Revive(string dir)
    {
        string text = File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "runs", "complete-run.json"));
        RunDefinition definition = RunDefinition.Parse(text);
        RunEngine engine = new RunEngine(RunAdmission.Evaluate(definition, Playable, Labelled, null, RunAffixCards.Engine)) { MapRuns = true, ReviveEnabled = true };
        string path = Path.Combine(dir, "run-revive.xml");
        int killer;
        using (var profile = new LocalProfile(path))
        {
            profile.CommitChange(next => 0);
            RunState state = profile.StartRun(engine, "MAGE", "HERO_08", 5);
            while (state.Offer != null) state = profile.ChooseRunReward(engine, 0);
            Check(!File.ReadAllText(path).Contains("<ReviveUsed>") && !File.ReadAllText(path).Contains("<RevivePending>") && !File.ReadAllText(path).Contains("<LockedNodes>"),
                "revive: a run before any defeat saves no element of it");
            RunMapLayout layout = engine.MapLayout(state);
            killer = layout.Nodes.First(n => n.Row == state.Remix.MapPath.Count && n.IsRoundFight && engine.MapStates(state)[n.Id] == RunMapNodeState.Unlocked).Id;
            state = profile.SelectRunFight(engine, killer);
            state = profile.ResolveRunFight(engine, profile.BeginRunFight(engine).Id, RunFightResult.Lost);
            Check(state.Status == RunStatus.Lost && state.Remix.RevivePending, "revive: the first defeat leaves the revive on offer");
        }
        using (var profile = new LocalProfile(path))
        {
            RunState state = profile.RunOf(definition);
            Check(state != null && state.Status == RunStatus.Lost && engine.CanRevive(state) && !state.RunEndSeen, "revive: a reload keeps the pending revive");
            state = profile.MarkRunEndSeen(engine);
            Check(!state.RunEndSeen && engine.CanRevive(state), "revive: leaving the DEFEAT screen does not end the run");
            state = profile.ReviveRun(engine);
            Check(state.Status == RunStatus.Active && state.Remix.ReviveUsed && !state.Remix.RevivePending, "revive: the run goes on");
        }
        using (var profile = new LocalProfile(path))
        {
            RunState state = profile.RunOf(definition);
            Check(state.Status == RunStatus.Active && state.Remix.ReviveUsed && !engine.CanRevive(state), "revive: the used revive survives a reload");
            // remix 8.37: the revive gives the row back, the killer included (it is open, or picked again on a row of one fight).
            Check(state.Remix.LockedNodes.Count == 0 && engine.MapStates(state)[killer] == RunMapNodeState.Unlocked, "revive: the killer is open again after a reload");
            // remix 8.39: a row given back (RunRemixState.MapRowOpen) is saved and loads with every round fight of it open.
            if (state.Remix.MapFightNode == 0) state = profile.SelectRunFight(engine, killer);
            Check(!state.Remix.MapRowOpen && !File.ReadAllText(path).Contains("<MapRowOpen>"), "row given back: a fight picked saves no open row");
            state = profile.ResolveRunFight(engine, profile.BeginRunFight(engine).Id, RunFightResult.Won);
            while (state.Offer != null) state = profile.ChooseRunReward(engine, 0);
            RunMapLayout layout = engine.MapLayout(state);
            var row = layout.Nodes.Where(n => n.Row == state.Remix.MapPath.Count && n.IsRoundFight).OrderBy(n => n.Id).ToList();
            Check(row.Count == 2, "row given back: the second row has two fights");
            state = profile.SelectRunFight(engine, row[1].Id);
            state = profile.ResolveRunFight(engine, profile.BeginRunFight(engine).Id, RunFightResult.Tied);
            Check(state.Remix.MapRowOpen && state.Remix.MapFightNode == 0 && File.ReadAllText(path).Contains("<MapRowOpen>true</MapRowOpen>"), "row given back: a tie saves the open row");
        }
        using (var profile = new LocalProfile(path))
        {
            RunState state = profile.RunOf(definition);
            RunMapLayout layout = engine.MapLayout(state);
            var row = layout.Nodes.Where(n => n.Row == state.Remix.MapPath.Count && n.IsRoundFight).ToList();
            Check(state.Remix.MapRowOpen && row.All(n => engine.MapStates(state)[n.Id] == RunMapNodeState.Unlocked), "row given back: it loads with each of its fights open");
            state = profile.SelectRunFight(engine, row[0].Id);
            Check(!state.Remix.MapRowOpen && !File.ReadAllText(path).Contains("<MapRowOpen>"), "row given back: picking a fight closes it");
        }
    }

    static void Throws(Action action, string message)
    {
        try { action(); }
        catch (InvalidOperationException) { Console.WriteLine("PASS " + message); return; }
        throw new Exception(message + " (no refusal)");
    }
}
