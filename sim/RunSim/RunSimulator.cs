using SabberStoneCore.Model;

// One whole run, from its seed: the class, every run choice (ChoicePolicy), every fight (FightRunner), and each fight's
// result applied to the run as the game does (RunEngine.ResolveFight with the fight's deck additions and grown affixes,
// as NativeRunModes.TrySettleFight passes them). A tie is fought again against another boss of the round, as the run rules
// say; a fatal failure ends the run as Aborted.
namespace RunSim
{
    internal sealed class SimSettings
    {
        public string VariantPath, VariantId, Policy = "greedy";
        public int Ascension;
        public int MaxRounds;   // 0: the whole run; else stop after this many rounds (the run is "Stopped")
        // Play on the run map (layout 3): the bot picks a node of each row (MapBot). EliteRate / OptionalRate: how often it takes an elite
        // or an optional fight when the row has one.
        public bool Map;
        // The run gives no affixes, as the plugin's [Remix] Affixes = false (RunEngine.AffixesOff).
        public bool AffixesOff;
        // The run plays the class's own hero power, as the plugin's [Remix] HeroPowerChoice = false (RunEngine.HeroPowerChoiceOff).
        public bool HeroPowerChoiceOff;
        // The run makes no golden cards and keeps legendaries unique, as the plugin's [Remix] GoldenCards = false (RunEngine.GoldenCardsOff).
        public bool GoldenOff;
        public double EliteRate = 0.5, OptionalRate = 0.5;
        public FightOptions Fight = new FightOptions();
    }

    internal sealed class RunSimulator
    {
        private static readonly Dictionary<string, string> ClassHero = new Dictionary<string, string>(StringComparer.Ordinal) {
            { "WARRIOR", "HERO_01" }, { "SHAMAN", "HERO_02" }, { "ROGUE", "HERO_03" }, { "PALADIN", "HERO_04" }, { "HUNTER", "HERO_05" },
            { "DRUID", "HERO_06" }, { "WARLOCK", "HERO_07" }, { "MAGE", "HERO_08" }, { "PRIEST", "HERO_09" },
            { "DEMONHUNTER", "HERO_10" }, { "DEATHKNIGHT", "HERO_11" } };

        private readonly SimSettings settings;
        internal readonly RunEngine Engine;
        internal RunDefinition Definition => Engine.Definition;

        internal RunSimulator(SimSettings settings)
        {
            this.settings = settings;
            if (NpcWorldJson.Parser == null) NpcWorldJson.Parser = text => MiniJSON.Json.Deserialize(text);
            RunDefinition definition = RunDefinition.Parse(File.ReadAllText(settings.VariantPath));
            // Admission as the plugin's (NativeRunModes.EngineFor), with the engine standing in for the client: a card is
            // labelled when the engine knows it, playable when it is also implemented.
            Engine = new RunEngine(RunAdmission.Evaluate(definition, Playable, Labelled, ClassCards, RunAffixCards.Engine), allowIncomplete: false) { MapRuns = settings.Map, AffixesOff = settings.AffixesOff,
                HeroPowerChoiceOff = settings.HeroPowerChoiceOff, GoldenCardsOff = settings.GoldenOff };
        }

        private static Card Find(string id)
        {
            try { return Cards.FromId(id); }
            catch (KeyNotFoundException) { return null; }
        }
        private static bool Labelled(string id) => Find(id) != null;
        private static bool Playable(string id) => Find(id)?.Implemented == true;
        private static IEnumerable<string> ClassCards(string cardClass) =>
            Cards.All.Where(c => c.Collectible && c.Class.ToString() == cardClass)
                .GroupBy(c => c.Name).Select(g => g.Select(c => c.Id).OrderBy(id => id, StringComparer.Ordinal).First())
                .OrderBy(id => id, StringComparer.Ordinal).ToList();

        private string ClassOf(long seed)
        {
            var classes = Definition.Classes.Select(c => c.Class).Where(Engine.Admission.Classes.Contains).Where(ClassHero.ContainsKey).ToList();
            return classes[new Random(StableSeed.Derive(seed, 0x434C4153 /* CLAS */)).Next(classes.Count)];
        }

        // The run of the seed as it starts, for its map (BossBench).
        internal RunState Begin(long seed) { string cls = ClassOf(seed); return Engine.Start(cls, ClassHero[cls], seed, ascension: settings.Ascension); }

        // One fight against the named boss in its round, every earlier fight counted as won (BossBench).
        internal FightOutcome Bench(long seed, string boss)
        {
            RunBoss rival = Definition.Boss(boss) ?? throw new ArgumentException("unknown boss " + boss);
            RunState state = Begin(seed);
            var policy = new ChoicePolicy(Engine, settings.Policy, seed);
            for (int guard = 0; guard < 500; guard++)
            {
                if (state.Offer != null) policy.Decide(state);
                else if (state.Round < rival.Rounds[0]) Engine.ResolveFight(state, RunFightResult.Won);
                else break;
            }
            state.NextBoss = boss;
            return FightRunner.Play(Definition, Engine.NextEncounter(state), seed, 0, settings.Fight, null);
        }

        internal RunRecord Run(long seed, Action<string> heartbeat)
        {
            var clock = System.Diagnostics.Stopwatch.StartNew();
            var record = new RunRecord {
                Seed = seed, Policy = settings.Policy, PlayerSkill = settings.Fight.PlayerSkill, Difficulty = settings.Fight.Difficulty,
                Variant = settings.VariantId, Ascension = settings.Ascension,
            };
            RunState state = null;
            bool cut = false;
            try
            {
                record.Class = ClassOf(seed);
                record.Hero = ClassHero[record.Class];
                state = Engine.Start(record.Class, record.Hero, seed, ascension: settings.Ascension);
                Count(record.EarnedFights, null, new Dictionary<string, int>(), state);
                var policy = new ChoicePolicy(Engine, settings.Policy, seed);
                int attempt = 0, guard = 0;
                while (state.Status == RunStatus.Active)
                {
                    if (++guard > 500) throw new InvalidOperationException("the run made 500 steps without ending");
                    if (state.Offer != null)
                    {
                        var before = Wallet(state);
                        ChoiceRecord choice = policy.Decide(state);
                        Count(record.EarnedOther, record, before, state, choice.Tab ?? choice.Kind);
                        if (choice.Action == "reroll") record.RerollsUsed++;
                        if (choice.Action == "skip") record.Skips++;
                        record.Choices.Add(choice);
                        continue;
                    }
                    if (settings.MaxRounds > 0 && state.Round > settings.MaxRounds) { cut = true; break; }
                    string node = null;
                    if (Engine.MapOn(state) && state.Remix.MapVersion >= 3 && state.Remix.MapFightNode == 0)
                    {
                        // On the map: pick the row's node. A visit opens its offer (the choices above settle it); a fight is played below.
                        var rowNodes = Engine.MapLayout(state).Nodes.Where(n => n.Row == state.Remix.MapPath.Count).ToList();
                        if (rowNodes.Any(n => n.Kind == RunMapKind.Elite)) record.EliteOffered++;
                        if (rowNodes.Any(n => n.Kind == RunMapKind.Optional)) record.OptionalOffered++;
                        RunMapNode picked = MapBot.Pick(Engine, state, settings, seed);
                        if (picked.IsVisit)
                        {
                            var visit = Wallet(state);
                            Engine.VisitMapNode(state, picked.Id);
                            Count(record.EarnedOther, record, visit, state, picked.Kind.ToString());
                            record.Visits.Add(picked.Kind.ToString());
                            continue;
                        }
                        Engine.SelectMapFight(state, picked.Id);
                    }
                    if (Engine.MapOn(state) && state.Remix.MapFightNode != 0) node = Engine.MapFoughtNode(state).Kind.ToString();
                    RunEncounter encounter = Engine.NextEncounter(state);
                    heartbeat?.Invoke("round " + encounter.Round + " boss " + encounter.Boss.Id);
                    FightOutcome fight = FightRunner.Play(Definition, encounter, seed, attempt++, settings.Fight,
                        line => heartbeat?.Invoke(line));
                    fight.Record.Node = node;
                    record.Fights.Add(fight.Record);
                    record.Failures.AddRange(fight.Failures);
                    if (fight.Result == null) break;
                    var held = Wallet(state);
                    Engine.ResolveFight(state, fight.Result.Value, fight.Additions, fight.Growth);
                    Count(record.EarnedFights, record, held, state, "Fight");
                }
            }
            catch (Exception error)
            {
                var failure = new FailureRecord {
                    Kind = "run-exception", Fatal = true, Seed = seed, Round = state?.Round ?? 0, Message = error.Message,
                    ExceptionType = error.GetType().FullName, Stack = Signatures.Stack(error),
                };
                failure.Signature = Signatures.Of(failure);
                record.Failures.Add(failure);
            }
            record.Status = state == null ? "Aborted" : state.Status == RunStatus.Won ? "Won" : state.Status == RunStatus.Lost ? "Lost"
                : cut && record.Failures.Count(f => f.Fatal) == 0 ? "Stopped" : "Aborted";
            if (state != null)
            {
                record.RoundReached = state.Status == RunStatus.Won ? state.BossesDefeated : state.Round;
                record.LostTo = state.LostTo;
                record.HeroPower = state.Remix.HeroPower;
                record.Challenge = state.Remix.Challenge;
                record.ChallengeDone = state.Remix.ChallengeDone;
                record.FinalDeck = state.Deck.ToList();
                record.Passives = state.Passives.ToList();
                record.Affixes = RunCopies.Union(state);
                record.Golden = new Dictionary<string, int>(state.Remix.Golden);
                record.Left = Wallet(state);
            }
            record.Seconds = Math.Round(clock.Elapsed.TotalSeconds, 1);
            return record;
        }

        private static Dictionary<string, int> Wallet(RunState state) => new Dictionary<string, int>(state.Remix.Wallet, StringComparer.Ordinal);

        // What one step changed in the wallet: a rise goes to `earned`, a fall to the record's spending (by currency, and by
        // currency and `on`, the tab or the step).
        private static void Count(Dictionary<string, int> earned, RunRecord record, Dictionary<string, int> before, RunState state, string on = null)
        {
            foreach (string currency in before.Keys.Union(state.Remix.Wallet.Keys).ToList())
            {
                int delta = state.Remix.Balance(currency) - (before.TryGetValue(currency, out int was) ? was : 0);
                if (delta > 0) earned[currency] = (earned.TryGetValue(currency, out int e) ? e : 0) + delta;
                else if (delta < 0 && record != null)
                {
                    record.Spent[currency] = (record.Spent.TryGetValue(currency, out int s) ? s : 0) - delta;
                    string key = (on ?? "?") + " " + currency;
                    record.SpentOn[key] = (record.SpentOn.TryGetValue(key, out int t) ? t : 0) - delta;
                }
            }
        }
    }
}
