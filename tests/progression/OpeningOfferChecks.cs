// A new run with an opening offer (draftStart's draft; remix.8's hero power pick before it) starts no fight when Play is
// pressed (RunFightGate, NativeRunModes.StartFight): the engine refuses a fight while a choice waits, so Play shows the run
// screen with the choice instead. Once the choices are made the fight starts, against the round 1 boss the "Choose" screen
// previewed for the run's seed. A run left mid-choice still waits after a reload. Once started, Play on the run screen goes
// straight to the fight (RunFightGate.PlaysDirectly, NativeRunModes.HeroSelectAsked): the client would open its hero picker
// for a run with no boss defeated, and the started run would ignore the hero picked there.
internal static class OpeningOfferChecks
{
    static void Check(bool condition, string message) { if (!condition) throw new Exception(message); Console.WriteLine("PASS " + message); }

    internal static void Run(string dir, Func<string, bool> playable, Func<string, bool> labelled)
    {
        string text = File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "runs", "complete-run.json"));
        var cases = new[] {
            ("draft", "\"draftStart\": 2,"),
            ("hero power and draft", "\"draftStart\": 2, \"heroPowers\": { \"pick\": \"choose\", \"byClass\": { \"MAGE\": [\"DALA_Mage_HP1\", \"DALA_Mage_HP2\"] }, "
                + "\"basic\": { \"MAGE\": \"CS2_034\" }, \"any\": [\"ICC_481p\"] },"),
        };
        foreach (var (name, block) in cases)
        {
            RunDefinition definition = RunDefinition.Parse(text.Replace("\"version\": 1,", "\"version\": 1, " + block));
            var engine = new RunEngine(RunAdmission.Evaluate(definition, playable, labelled), allowIncomplete: true);
            const long seed = 7;
            string previewed = engine.PreviewFirstBoss(seed);
            string path = Path.Combine(dir, "opening-offer-" + name.Replace(' ', '-') + ".xml");
            using (var profile = new LocalProfile(path))
            {
                profile.CommitChange(next => 0);
                Check(!RunFightGate.AwaitsChoice(profile.RunOf(definition)) && !RunFightGate.PlaysDirectly(profile.RunOf(definition)),
                    "opening offer (" + name + "): no run yet, Play starts a new one through the hero picker");
                RunState state = profile.StartRun(engine, "MAGE", "HERO_08", seed);
                Check(RunFightGate.AwaitsChoice(state) && !RunFightGate.PlaysDirectly(state),
                    "opening offer (" + name + "): the new run waits for its " + state.Offer?.Kind + " choice, so Play starts no fight");
                bool refused = false;
                try { profile.BeginRunFight(engine); }
                catch (InvalidOperationException) { refused = true; }
                Check(refused && profile.RunOf(definition).Offer != null, "opening offer (" + name + "): the engine refuses the fight the gate keeps Play from asking for");
            }
            using (var profile = new LocalProfile(path))
            {
                RunState state = profile.RunOf(definition);
                Check(RunFightGate.AwaitsChoice(state), "opening offer (" + name + "): a run left mid-choice still waits after a reload");
                while (RunFightGate.AwaitsChoice(state)) state = RunPicks.Pick(profile, engine, 0);
                Check(state.NextBoss == previewed, "opening offer (" + name + "): the choices keep the previewed round 1 boss (" + previewed + ")");
                Check(RunFightGate.PlaysDirectly(state) && state.BossesDefeated == 0,
                    "opening offer (" + name + "): with no boss defeated yet, Play on the run screen skips the hero picker");
                LocalRunFight fight = profile.BeginRunFight(engine);
                Check(fight.Encounter.Round == 1 && fight.Encounter.Boss.Id == previewed, "opening offer (" + name + "): then Play starts the round 1 fight");
                profile.CancelRunFight(definition, fight.Id);
                state = profile.RetireRun(engine);
                Check(!RunFightGate.PlaysDirectly(state) && !RunFightGate.AwaitsChoice(state),
                    "opening offer (" + name + "): a retired run goes back to the hero picker for the next one");
            }
        }
    }
}
