using SabberStoneCore.Config;
using SabberStoneCore.Enums;
using SabberStoneCore.Model;
using SabberStoneCore.Model.Entities;
using SabberStoneCore.Tasks.PlayerTasks;
using EngineCards = SabberStoneCore.Model.Cards;

// One run fight, built as the game builds it and played by the NPC AI on both sides, with the failure checks.
//
// The match: RunEncounter.ToSpec (as NativeRunModes stages it), then the GameConfig of NativeMatch.Configure for an
// encounter (run deck with its affix variants, golden copies and growth through RunAffixCards.Deck; the boss deck with its
// affixes; Health, boss mana, Coin rule, loadouts, starting hand and board, hero power, opening discount, Wild pool, the
// Assemble cards withheld, the anomaly through RunAnomalies.Apply), then StartGame.
// The boss: RunBossPilot.Create, as NativeMatch.ResolveNpcProfile does for a run fight, with the shipped skill tiers.
// The player: the same pilot factory (AutoDeckPlan, SkilledPilot) on the player's deck at a fixed skill tier (SimPilots).
// Both decide through BotDriver.Decide (forced paths first, then the pilot), as the live boss does.
namespace RunSim
{
    internal sealed class FightOptions
    {
        public int TurnCap = 60, ActionsPerTurnCap = 200, SnapshotEvery = 20;
        public string Difficulty = NpcDifficultyIds.Hard, PlayerSkill = "master";
        public bool Verbose;
    }

    internal sealed class FightOutcome
    {
        public FightRecord Record;
        public RunFightResult? Result;   // null: the fight ended in a fatal failure
        public List<FailureRecord> Failures = new List<FailureRecord>();
        public IReadOnlyList<string> Additions;
        public IReadOnlyDictionary<string, IReadOnlyDictionary<string, int>> Growth;
    }

    internal static class FightRunner
    {
        private static int HeroHealth(string id) => EngineCards.FromId(id)[GameTag.HEALTH];
        private static readonly BotBudget LegacyBudget = BotBudget.ForStars(150).WithoutClock();

        internal static GameConfig Configure(EncounterSpec setup, int seed, List<string> warnings)
        {
            Card hero = EngineCards.FromId(setup.PlayerHero);
            Card botHero = EngineCards.FromId(setup.NpcHero);
            var humanCards = setup.PlayerDeck.Select(EngineCards.FromId).ToList();
            if (setup.PlayerCopyAffixes != null || setup.PlayerCopyGolden != null)
                humanCards = RunAffixCards.Deck(humanCards, setup.PlayerCopyAffixes, setup.PlayerCopyGolden, setup.PlayerGrowth, setup.PlayerGoldenBonus,
                    warn: line => warnings.Add(line + " side=player"), echoes: setup.PlayerEchoAffixes);
            var botCards = RunAffixCards.NpcCards(setup, out var botHand, line => warnings.Add(line + " side=boss"));
            int firstPlayer = setup.FirstPlayer ?? StableSeed.MatchFirstPlayer(seed);
            firstPlayer = StableSeed.ApplyFirstPlayerRules(firstPlayer, humanCards.Select(c => c.Id), botCards.Select(c => c.Id));
            var config = new GameConfig {
                Player1Name = "Player",
                Player2Name = setup.NpcName ?? botHero.Name,
                Player1HeroClass = hero.Class, Player1HeroCard = hero, Player1Deck = humanCards,
                Player2HeroClass = botHero.Class, Player2HeroCard = botHero, Player2Deck = botCards,
                FormatType = FormatType.FT_WILD, StartPlayer = firstPlayer, Shuffle = true, RandomSeed = seed,
                SkipMulligan = false, History = true,
                EnableCorpses = true,
                PoolFormat = GenerationFormat.Wild,
                Player1Sideboards = null, Player2Sideboards = null,
                Player1StartingHealth = setup.PlayerStartingHealth,
                Player2StartingHealth = setup.NpcStartingHealth,
                Player2StartingMana = setup.NpcStartingMana,
                Player2ManaLater = setup.NpcManaLater, Player2ManaBehind = setup.NpcManaBehind, Player2RefillHand = setup.NpcRefillHand, Player2RefillCards = setup.NpcRefillCards,
                SkipCoin = !setup.NpcCoin,
                Player1Chronos = setup.PlayerChronos, Player2Chronos = setup.NpcChronos,
                Player1Loadout = setup.PlayerLoadout,
                Player2StartingBoard = setup.NpcBoard,
                Player1StartingHand = setup.PlayerHand,
                Player2StartingHandCards = botHand.Count > 0 ? botHand : null,
                Player1RunBossesDefeated = setup.PlayerBossesDefeated,
                Player1OpeningHandDiscount = setup.PlayerOpeningDiscount,
                Player1HeroPowerDiscount = setup.PlayerHeroPowerDiscount,
                Player1ExtraStartingMana = setup.PlayerExtraMana,
                Player1DeathGuard = setup.PlayerDeathGuard,
                Player1FirstMinionShield = setup.PlayerFirstMinionShield,
                WithholdAssembleGeneration = setup.WithholdAssemble,
                Player1HeroPowerCard = setup.PlayerHeroPower == null ? null : EngineCards.FromId(setup.PlayerHeroPower),
                Player2Loadout = setup.NpcLoadout,
                Logging = false,
            };
            if (setup.Anomaly != null) SabberStoneCore.CardSets.Client.Adventures.RunAnomalies.Apply(config, setup.Anomaly);
            return config;
        }

        internal static FightOutcome Play(RunDefinition definition, RunEncounter encounter, long runSeed, int attempt, FightOptions options,
            Action<string> heartbeat)
        {
            var clock = System.Diagnostics.Stopwatch.StartNew();
            EncounterSpec spec = encounter.ToSpec(definition, HeroHealth);
            int matchSeed = StableSeed.Derive(runSeed, encounter.Round, attempt, 0x4D415443 /* MATC */) & 0x7fffffff;
            var record = new FightRecord {
                Round = encounter.Round, Attempt = attempt, MatchSeed = matchSeed, Boss = encounter.Boss.Id, BossHero = encounter.Boss.Hero,
                DeckSize = encounter.Deck.Count, Relics = encounter.Passives.Count,
                AffixedCards = encounter.DeckAffixes?.Count(a => a != null && a.Count > 0) ?? 0,
                GoldenCards = encounter.Golden?.Values.Sum() ?? 0,
                BossAffixedCards = encounter.BossAffixes == null ? 0 : encounter.Boss.Deck.Count(c => encounter.BossAffixes.ContainsKey(c)),
                BossRelics = encounter.BossRelics?.Count ?? 0,
                BossHand = encounter.BossHand?.Count ?? 0, BossTreasures = encounter.BossTreasures?.Count ?? 0,
                BossHandCards = (encounter.BossHand ?? new string[0]).ToList(),
                BossTreasureCards = (encounter.BossTreasures ?? new string[0]).ToList(),
                Anomaly = encounter.Anomaly, HeroPower = encounter.HeroPower,
            };
            record.BossCards = spec.NpcDeck.Concat(spec.NpcHand ?? new string[0]).ToList();
            if (record.BossCards.Count > 0)
            {
                var bossCards = record.BossCards.Select(EngineCards.FromId).ToList();
                record.BossAverageCost = Math.Round(bossCards.Average(c => c.Cost), 2);
                record.BossCheap = bossCards.Count(c => c.Cost <= 2);
                record.BossEarlyMinions = bossCards.Count(c => c.Type == CardType.MINION && c.Cost <= 3);
                record.BossDear = bossCards.Count(c => c.Cost >= 6);
            }
            var outcome = new FightOutcome { Record = record };
            var recent = new Queue<string>();
            Game game = null;
            int actions = 0;
            string lastAction = null;

            FailureRecord Fail(string kind, bool fatal, string message, Exception error = null, PlayerTask task = null)
            {
                var failure = new FailureRecord {
                    Kind = kind, Fatal = fatal, Seed = runSeed, Round = encounter.Round, Turn = game?.Turn ?? 0, Actions = actions,
                    Boss = encounter.Boss.Id, Message = message, LastAction = lastAction, RecentActions = recent.ToList(),
                    Anomaly = encounter.Anomaly,
                    BossRelics = (encounter.BossRelics ?? new string[0]).Concat(encounter.BossTreasures ?? new string[0]).ToList(),
                    PlayerRelics = encounter.Passives.ToList(),
                };
                if (error != null)
                {
                    var inner = error is SimulationFailureException wrapped && wrapped.InnerException != null ? wrapped.InnerException : error;
                    failure.ExceptionType = inner.GetType().FullName;
                    failure.Message = (message == null ? "" : message + ": ") + inner.Message
                        + (inner.InnerException != null ? " (" + inner.InnerException.GetBaseException().Message + ")" : "");
                    failure.Stack = Signatures.Stack(inner);
                }
                if (task != null)
                {
                    failure.Actor = task.Controller?.PlayerId == 1 ? "player" : "boss";
                    if (task.Source != null) failure.Cards.Add(task.Source.Card.Id);
                    if (task.Target != null) failure.Cards.Add(task.Target.Card.Id);
                }
                foreach (string card in failure.Cards.Distinct().ToList())
                {
                    // The affixes any copy of the card holds (remix 8.15: per copy).
                    var mine = encounter.DeckAffixes == null ? new List<string>() : encounter.Deck.Select((c, i) => c == card && i < encounter.DeckAffixes.Count ? encounter.DeckAffixes[i] : null)
                        .Where(a => a != null).SelectMany(a => a).Distinct().ToList();
                    if (mine.Count > 0) failure.CardAffixes["player:" + card] = mine;
                    if (encounter.BossAffixes != null && encounter.BossAffixes.TryGetValue(card, out var theirs)) failure.CardAffixes["boss:" + card] = theirs.ToList();
                }
                failure.Signature = Signatures.Of(failure);
                outcome.Failures.Add(failure);
                return failure;
            }

            try
            {
                var config = Configure(spec, matchSeed, record.Warnings);
                game = new Game(config);
                game.CycleBudgetExhaustedDiagnostic = message => Fail("cleanup-cycle-limit", false, message);
                game.StartGame();
            }
            catch (Exception error)
            {
                Fail("start-exception", true, "the fight could not start", error);
                record.Result = "Aborted";
                record.Seconds = clock.Elapsed.TotalSeconds;
                return outcome;
            }
            record.FirstPlayer = game.FirstPlayer == game.Player1 ? 1 : 2;
            record.PlayerHealthStart = game.Player1.Hero.Health;
            record.BossHealthStart = game.Player2.Hero.Health;

            IFrameSlicedGoldenPilot bossPilot, playerPilot;
            NpcProfile bossProfile, playerProfile;
            try
            {
                bossPilot = RunBossPilot.Create(spec, matchSeed, options.Difficulty, null, out bossProfile);
                playerPilot = SimPilots.Player(spec, matchSeed, options.PlayerSkill, out playerProfile);
            }
            catch (Exception error)
            {
                Fail("start-exception", true, "the pilots could not be built", error);
                record.Result = "Aborted";
                record.Seconds = clock.Elapsed.TotalSeconds;
                return outcome;
            }
            var bossHost = (IGoldenPilotHost)bossPilot;
            var playerHost = (IGoldenPilotHost)playerPilot;
            bool legacyPlayer = SimPilots.LegacyAgainst(spec.NpcHero);
            var legacyOptions = BotDriver.ForBoss();
            record.PlayerAi = legacyPlayer ? "ladder-search" : options.PlayerSkill;
            int bossDecision = 0, playerDecision = 0, actionsThisTurn = 0, lastTurn = -1;
            bool snapshotFailed = false, stalled = false;
            bool fatal = false;

            void Snapshot()
            {
                if (snapshotFailed || game.State != State.RUNNING) return;
                if (game.Step != Step.MAIN_ACTION && game.Player1.Choice == null && game.Player2.Choice == null) return;
                byte[] saved;
                try { saved = game.SaveSnapshot(); }
                catch (Exception error)
                {
                    snapshotFailed = true;
                    Fail("snapshot-boundary", false, "SaveSnapshot refused a settled decision point", error);
                    return;
                }
                Game loaded;
                try { loaded = Game.LoadSnapshot(saved); }
                catch (Exception error)
                {
                    snapshotFailed = true;
                    Fail("snapshot-load", false, "LoadSnapshot refused bytes SaveSnapshot wrote", error);
                    return;
                }
                try
                {
                    byte[] again = loaded.SaveSnapshot();
                    if (!again.AsSpan().SequenceEqual(saved))
                    {
                        snapshotFailed = true;
                        Fail("snapshot-roundtrip", false, "save, load, save gives different bytes (" + saved.Length + " vs " + again.Length + ")");
                        return;
                    }
                }
                catch (Exception error)
                {
                    snapshotFailed = true;
                    Fail("snapshot-roundtrip", false, "the loaded game cannot be saved again", error);
                    return;
                }
                record.SnapshotChecks++;
            }

            var heartbeatClock = System.Diagnostics.Stopwatch.StartNew();
            try
            {
                while (game.State == State.RUNNING)
                {
                    if (heartbeatClock.ElapsedMilliseconds > 2000)
                    {
                        heartbeat?.Invoke("round " + encounter.Round + " turn " + game.Turn + " actions " + actions);
                        heartbeatClock.Restart();
                    }
                    if (game.Turn > options.TurnCap)
                    {
                        Fail("turn-cap", true, "no result after " + options.TurnCap + " turns (" + actions + " actions)");
                        fatal = true;
                        break;
                    }
                    if (game.Step == Step.BEGIN_MULLIGAN)
                    {
                        DoMulligan(game);
                        continue;
                    }
                    Controller actor = game.Player1.Choice != null ? game.Player1 : game.Player2.Choice != null ? game.Player2 : game.CurrentPlayer;
                    if (game.Turn != lastTurn)
                    {
                        if (lastTurn < 0) record.PlayerHealthTurn1 = game.Player1.Hero.Health + game.Player1.Hero.Armor;
                        if (game.Turn == 7 && lastTurn < 7) record.PlayerHealthTurn3 = game.Player1.Hero.Health + game.Player1.Hero.Armor;
                        lastTurn = game.Turn;
                        actionsThisTurn = 0;
                        if (game.CurrentPlayer == game.Player2) record.BossHandByTurn.Add(game.Player2.HandZone.Count);
                        Snapshot();
                    }
                    if (++actionsThisTurn > options.ActionsPerTurnCap)
                    {
                        // An AI that keeps acting (a free card that returns to hand) is stopped as the live turn timer stops
                        // it (BotDriver.Timeout): its turn ends. Noted once per fight; fatal only when the turn cannot end.
                        var end = actor.Choice == null && actor == game.CurrentPlayer ? EndTurnTask.Any(actor) : null;
                        if (!stalled) Fail("turn-stall", end == null, "turn " + game.Turn + ": the " + (actor == game.Player1 ? "player" : "boss")
                            + " AI acts past " + options.ActionsPerTurnCap + " actions in one turn (last: " + lastAction + ")"
                            + (end == null ? "; the turn cannot be ended" : "; the turn was ended as by the turn timer"));
                        stalled = true;
                        if (end == null || !game.Process(end)) { fatal = true; break; }
                        actions++;
                        continue;
                    }
                    // Not stuck: the side to act has a legal option, and an open choice has a pending decision to answer.
                    List<PlayerTask> legal;
                    {
                        var copy = game.CloneExact();
                        legal = (copy.Player1.PlayerId == actor.PlayerId ? copy.Player1 : copy.Player2).Options();
                    }
                    if (legal.Count == 0)
                    {
                        Fail("stuck-no-options", true, (actor == game.Player1 ? "player" : "boss") + " has no legal option"
                            + (actor.Choice != null ? " with an open " + actor.Choice.ChoiceType + " choice" : ""));
                        fatal = true;
                        break;
                    }
                    if (actor.Choice != null && !game.GetPendingDecisions().Any(d => d.ControllerId == actor.Id))
                    {
                        Fail("stuck-no-decision", true, "an open " + actor.Choice.ChoiceType + " choice has no pending decision");
                        fatal = true;
                        break;
                    }

                    bool isBoss = actor == game.Player2;
                    PlayerTask task;
                    DriverTrace trace;
                    if (isBoss)
                    {
                        int next = bossDecision + 1;
                        (task, trace) = BotDriver.Decide(game, actor.PlayerId, DeckStyle.Value, view =>
                            bossPilot.Decide(view, new GoldenContext(game.Turn, next, unchecked(997 * game.Turn + next * 31), bossProfile, bossHost.PublicInputs))
                                .ToPilotDecision(), ref bossDecision, bossHost.Options);
                    }
                    else if (legacyPlayer)
                        // The plain ladder search at its strongest budget, as DungeonRunBossAiProof plays the player.
                        (task, trace) = BotDriver.Decide(game, actor.PlayerId, DeckStyle.Value,
                            state => PilotDecision.From(BotSearch.Choose(state, LegacyBudget)), ref playerDecision, legacyOptions);
                    else
                    {
                        int next = playerDecision + 1;
                        (task, trace) = BotDriver.Decide(game, actor.PlayerId, DeckStyle.Value, view =>
                            playerPilot.Decide(view, new GoldenContext(game.Turn, next, unchecked(997 * game.Turn + next * 31), playerProfile, playerHost.PublicInputs))
                                .ToPilotDecision(), ref playerDecision, playerHost.Options);
                    }
                    if (trace.Kind == "fallback")
                    {
                        if (isBoss) record.BossFallbacks++; else record.PlayerFallbacks++;
                        string reason = (isBoss ? "boss: " : "player: ") + Signatures.Clean((trace.FallbackReason ?? "").Split('\n')[0]);
                        if (record.FallbackReasons.Count < 20) record.FallbackReasons.Add(reason);
                        if (options.Verbose) Console.Error.WriteLine("fallback " + reason + Environment.NewLine + trace.FallbackError);
                    }
                    lastAction = "turn " + game.Turn + " " + (isBoss ? "boss" : "player") + ": " + task.FullPrint();
                    recent.Enqueue(lastAction);
                    while (recent.Count > 12) recent.Dequeue();
                    if (options.Verbose) Console.Error.WriteLine(lastAction);

                    if (isBoss && task is PlayCardTask && task.Source != null) record.BossPlayed.Add(task.Source.Card.Id);
                    bool done;
                    string refusal = null;
                    if (task is ChooseTask choose)
                    {
                        var decision = game.GetPendingDecisions().Single(d => d.ControllerId == task.Controller.Id);
                        done = game.TryAnswer(new SabberStoneCore.Model.Decisions.DecisionAnswer(decision.Id, decision.ControllerId, choose.Choices.ToArray()), out refusal);
                    }
                    else done = game.Process(task);
                    actions++;
                    if (!done)
                    {
                        Fail("task-refused", true, "the game refused the AI's task" + (refusal != null ? " (" + refusal + ")" : "")
                            + (actor.Choice != null ? " with an open " + actor.Choice.ChoiceType + " choice" : ""), task: task);
                        fatal = true;
                        break;
                    }
                    if (options.SnapshotEvery > 0 && actions % options.SnapshotEvery == 0) Snapshot();
                }
            }
            catch (Exception error)
            {
                Fail("exception", true, null, error);
                fatal = true;
            }

            record.Turns = game.Turn;
            record.Actions = actions;
            record.PlayerHealthEnd = game.Player1.Hero.Health;
            record.PlayerArmorEnd = game.Player1.Hero.Armor;
            record.BossHealthEnd = game.Player2.Hero.Health;
            record.BossArmorEnd = game.Player2.Hero.Armor;
            if (lastTurn < 7) record.PlayerHealthTurn3 = record.PlayerHealthEnd + record.PlayerArmorEnd;
            record.Seconds = clock.Elapsed.TotalSeconds;
            if (fatal || game.State != State.COMPLETE)
            {
                record.Result = "Aborted";
                return outcome;
            }
            var result = MatchOutcome.From(game, false);
            outcome.Result = result.Result == "Won" ? RunFightResult.Won : result.Result == "Lost" ? RunFightResult.Lost : RunFightResult.Tied;
            record.Result = outcome.Result.ToString();
            try
            {
                outcome.Additions = SabberStoneCore.Actions.RunDeckRules.Of(game.Player1);
                outcome.Growth = SabberStoneCore.Actions.RunAffixes.Growth(game.Player1);
                if (outcome.Additions != null) record.DeckAdditions.AddRange(outcome.Additions);
            }
            catch (Exception error)
            {
                Fail("exception", true, "reading the fight's deck additions and growth", error);
                record.Result = "Aborted";
                outcome.Result = null;
            }
            return outcome;
        }

        // The boss keeps its hand (NativeMatch.SendOpening: "A boss keeps its hand"); the player keeps cards that cost 3 or
        // less. Once both are done, the game begins its first turn, as NativeMatch does.
        private static void DoMulligan(Game game)
        {
            foreach (var p in new[] { game.Player1, game.Player2 })
                if (p.Choice != null && p.Choice.ChoiceType == ChoiceType.MULLIGAN)
                {
                    var keep = p == game.Player2 ? p.Choice.Choices.ToList()
                        : p.Choice.Choices.Where(id => game.IdEntityDic[id].Card.Id != "GAME_005" && game.IdEntityDic[id].Card.Cost <= 3).ToList();
                    var decision = game.GetPendingDecisions().Single(d => d.ControllerId == p.Id);
                    if (!game.TryAnswer(new SabberStoneCore.Model.Decisions.DecisionAnswer(decision.Id, decision.ControllerId, keep.ToArray()), out string refusal))
                        throw new InvalidOperationException("mulligan refused: " + refusal);
                }
            if (game.Player1.MulliganState == Mulligan.DONE && game.Player2.MulliganState == Mulligan.DONE) game.MainBegin();
        }
    }

    // A short, stable key per failure cause: kind, exception type, and the first stack frame in engine or plugin code
    // (numbers and entity ids stripped from messages).
    internal static class Signatures
    {
        private static readonly System.Text.RegularExpressions.Regex Digits = new System.Text.RegularExpressions.Regex("\\d+");

        internal static string Clean(string text) => Digits.Replace(text ?? "", "#");

        // A stack trace with source paths cut to the file name (no local folders in the output).
        private static readonly System.Text.RegularExpressions.Regex SourcePath = new System.Text.RegularExpressions.Regex(@" in [^\r\n]*[\\/]([^\\/\r\n]+):line ");
        internal static string Stack(Exception error) => SourcePath.Replace(error.ToString(), " in $1:line ");

        internal static string Of(FailureRecord failure)
        {
            string frame = null;
            if (failure.Stack != null)
                foreach (string line in failure.Stack.Split('\n'))
                {
                    string t = line.Trim();
                    if (!t.StartsWith("at ", StringComparison.Ordinal)) continue;
                    if (t.Contains(" System.") && !t.Contains("SabberStone")) continue;
                    if (t.Contains("RunSim.")) continue;
                    int paren = t.IndexOf('(');
                    frame = (paren > 0 ? t.Substring(3, paren - 3) : t.Substring(3));
                    break;
                }
            string message = failure.ExceptionType != null ? failure.ExceptionType : Clean(failure.Message);
            if (message != null && message.Length > 120) message = message.Substring(0, 120);
            return failure.Kind + " | " + message + (frame != null ? " | " + frame : "");
        }
    }
}
