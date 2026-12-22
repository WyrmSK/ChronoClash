using System.Text.Json;
using System.Text.Json.Serialization;

// What the run simulator writes: one RunRecord per line of runs.jsonl, each with its fights. Plain fields, so the report
// (and anyone reading the file) sees exactly what was played.
namespace RunSim
{
    internal sealed class RunRecord
    {
        public long Seed;
        public string Policy, PlayerSkill, Difficulty, Variant;
        public int Ascension;
        public string Class, Hero, HeroPower, Challenge;
        public bool ChallengeDone;
        // Won, Lost, or Aborted (a fatal failure ended the run before a result: an exception, a stuck fight, a hang, a crash).
        public string Status;
        public int RoundReached;
        public string LostTo;
        public int RerollsUsed, Skips;
        // On the map (--map): the visits the run made, by kind (Shop, Lab, Event).
        public List<string> Visits = new List<string>();
        // How many rows the bot met with an elite, and with an optional fight (it takes them by --map-elite and --map-optional).
        public int EliteOffered, OptionalOffered;
        public List<string> FinalDeck = new List<string>();
        public List<string> Passives = new List<string>();
        public Dictionary<string, List<string>> Affixes = new Dictionary<string, List<string>>();
        public Dictionary<string, int> Golden = new Dictionary<string, int>();
        // The run's money by currency (RunRemixState.Wallet): what the start and the won fights paid, what the visits paid
        // (a disenchant, a bet won), what was spent, by currency and by the tab it went to ("Cards gold"), and what was left.
        public Dictionary<string, int> EarnedFights = new Dictionary<string, int>(), EarnedOther = new Dictionary<string, int>(),
            Spent = new Dictionary<string, int>(), SpentOn = new Dictionary<string, int>(), Left = new Dictionary<string, int>();
        public List<ChoiceRecord> Choices = new List<ChoiceRecord>();
        public List<FightRecord> Fights = new List<FightRecord>();
        // Every failure of the run (fatal or not), in order. The fatal one, if any, is last.
        public List<FailureRecord> Failures = new List<FailureRecord>();
        public double Seconds;
    }

    internal sealed class ChoiceRecord
    {
        public int Round;
        public string Kind, Action;   // Action: chose / skip / reroll
        // A purchase ("bought"): the tab it was made on.
        public string Tab;
        public List<string> Picked;
        public List<string> Affixes;
    }

    internal sealed class FightRecord
    {
        public int Round, Attempt, MatchSeed;
        public string Boss, BossHero;
        // On the map (--map): the node's kind (Fight, Elite, Optional, FinalBoss); null off the map.
        public string Node;
        // Won, Lost, Tied (as MatchOutcome), or Aborted (a fatal failure).
        public string Result;
        public int Turns, Actions, FirstPlayer;
        public int PlayerHealthStart, PlayerHealthEnd, PlayerArmorEnd, BossHealthStart, BossHealthEnd, BossArmorEnd;
        // The player's Health and Armor when the first turn starts (after the mulligans and Start of Game), and once each side
        // has had 3 turns (game turn 7 begins) or at the end of a shorter fight: how much the boss's opening hurts (remix 8.19).
        public int PlayerHealthTurn1, PlayerHealthTurn3;
        public int DeckSize, Relics, AffixedCards, GoldenCards, BossAffixedCards, BossRelics;
        // remix 8.19: the boss's extra starting hand and the passive treasures it starts with on top of its relics.
        public int BossHand, BossTreasures;
        public List<string> BossHandCards = new List<string>(), BossTreasureCards = new List<string>();
        // The cards the boss fights with (its deck and extra hand) and their curve: average cost, cards of cost 2 or less,
        // minions of cost 3 or less, cards of cost 6 or more.
        public List<string> BossCards = new List<string>();
        public double BossAverageCost;
        public int BossCheap, BossEarlyMinions, BossDear;
        public string Anomaly, HeroPower;
        // The player's AI in this fight: its skill tier, or "ladder-search" against a boss the golden pilot cannot model.
        public string PlayerAi;
        public int PlayerFallbacks, BossFallbacks, SnapshotChecks;
        public List<string> FallbackReasons = new List<string>();
        public List<string> Warnings = new List<string>();
        public List<string> DeckAdditions = new List<string>();
        // The boss's cards in hand as each of its turns starts (after the draw), and what it played, in order.
        public List<int> BossHandByTurn = new List<int>();
        public List<string> BossPlayed = new List<string>();
        public double Seconds;
    }

    internal sealed class FailureRecord
    {
        // exception, start-exception, stuck-no-options, stuck-no-decision, task-refused, turn-cap, turn-stall,
        // snapshot-boundary, snapshot-load, snapshot-roundtrip, cleanup-cycle-limit, run-exception, hang, worker-crash
        public string Kind;
        public bool Fatal;
        public long Seed;
        public int Round, Turn, Actions;
        public string Boss, Actor, Message, ExceptionType, Stack, LastAction;
        public List<string> RecentActions = new List<string>();
        public List<string> Cards = new List<string>();
        public Dictionary<string, List<string>> CardAffixes = new Dictionary<string, List<string>>();
        public string Anomaly;
        public List<string> BossRelics = new List<string>();
        public List<string> PlayerRelics = new List<string>();
        // A short key that groups failures of one cause: kind, exception type and the first frame of engine or plugin code.
        public string Signature;
    }

    internal static class Json
    {
        internal static readonly JsonSerializerOptions Line = new JsonSerializerOptions {
            IncludeFields = true, WriteIndented = false, DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull };
        // The report's medians are NaN where a round has no sample: written as "NaN".
        internal static readonly JsonSerializerOptions Pretty = new JsonSerializerOptions {
            IncludeFields = true, WriteIndented = true, DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull,
            NumberHandling = JsonNumberHandling.AllowNamedFloatingPointLiterals };
    }
}
