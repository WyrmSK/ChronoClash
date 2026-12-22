using EngineCards = SabberStoneCore.Model.Cards;

// remix 8.7: a random event between fights on the save (LocalProfileRuns: the event's visit, the run's max Health and the
// events the run has seen). An event open when the game closes is still there after a reload, its choices unchanged, and what
// it gave stays with the run.
internal static class RunEventProfileChecks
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
        string text = File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "runs", "complete-run.json"));
        RunDefinition definition = RunDefinition.Parse(text.Replace("\"version\": 1,", "\"version\": 1, " + Affixes + " " + Events));
        var engine = new RunEngine(RunAdmission.Evaluate(definition, Playable, Labelled, null, RunAffixCards.Engine));
        Check(engine.Admission.IsReady, "run event: the fixture with events is ready: " + string.Join("; ", engine.Admission.Problems()));
        string path = Path.Combine(dir, "run-event-profile.xml");
        string seen;
        List<string> choices;
        using (var profile = new LocalProfile(path))
        {
            profile.CommitChange(next => 0);
            RunState state = profile.StartRun(engine, "MAGE", "HERO_08", 5);
            state = profile.ResolveRunFight(engine, profile.BeginRunFight(engine).Id, RunFightResult.Won);
            while (state.Offer != null && !engine.EventOpen(state)) state = profile.ChooseRunReward(engine, 0);
            Check(engine.EventOpen(state) && state.Remix.Events.Count == 1, "run event: a won fight brings an event");
            seen = state.Remix.Shop.Event;
            choices = engine.ShopPage(state).Select(e => e.Choice + ":" + e.Card + ":" + e.Amount + ":" + e.Item?.Affix).ToList();
        }
        using (var profile = new LocalProfile(path))
        {
            RunState state = profile.RunOf(definition);
            Check(engine.EventOpen(state) && state.Remix.Shop.Event == seen && state.Remix.Shop.EventCard == definition.Remix.Events.CharacterOf(seen)
                && state.Remix.Shop.Tab == RunShopTab.Event && state.Remix.Events.SequenceEqual(new[] { seen })
                && engine.ShopPage(state).Select(e => e.Choice + ":" + e.Card + ":" + e.Amount + ":" + e.Item?.Affix).SequenceEqual(choices),
                "run event: the event and its choices survive a reload (" + seen + ")");
            int health = engine.PlayerHealth(state), deck = state.Deck.Count;
            int at = engine.ShopPage(state).FindIndex(e => e.Choice == RunEventChoices.Health || e.Choice == RunEventChoices.Cleanse);
            int amount = engine.ShopPage(state)[at].Amount;
            state = profile.BuyRunShopItem(engine, at);
            Check(state.Remix.Health == amount && engine.PlayerHealth(state) == health + amount
                && (seen != RunEventIds.Fountain || state.Deck.Count == deck - 1), "run event: the choice changes the run's max Health by " + amount);
        }
        using (var profile = new LocalProfile(path))
        {
            RunState state = profile.RunOf(definition);
            Check(state.Remix.Health != 0 && state.Remix.Events.SequenceEqual(new[] { seen }), "run event: the run's max Health and the events seen survive a reload");
            while (state.Offer != null) state = engine.EventOpen(state) ? profile.SkipRunReward(engine) : profile.ChooseRunReward(engine, 0);
            Check(state.Remix.Shop == null && state.Remix.Health != 0, "run event: leaving the event keeps what it gave");
        }
    }
}
