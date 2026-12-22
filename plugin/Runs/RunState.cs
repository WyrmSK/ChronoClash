using System.Collections.Generic;
using System.Linq;

public enum RunStatus { Active, Won, Lost, Retired }

// How a boss fight ended, as the run sees it. Interrupted: the game closed mid-fight; the same boss is fought again.
public enum RunFightResult { Won, Lost, Tied, Interrupted }

public sealed class RunOption
{
    // Loot: the bucket's title card and its cards. Treasures: the treasure card alone, no title.
    public string BucketId;
    public string Title;
    public List<string> Cards = new List<string>();
    // The affix each card rolled (RunAffixRules), by position in Cards; null for a card without one. Null: none rolled.
    public List<string> Affixes;

    public RunOption Clone() => new RunOption { BucketId = BucketId, Title = Title, Cards = Cards.ToList(), Affixes = Affixes?.ToList() };
}

public sealed class RunOffer
{
    public RunRewardKind Kind;
    public List<RunOption> Options = new List<RunOption>();
    // Rerolls taken on this offer (RunEngine.Reroll carries it to the redrawn offer; a new offer starts at 0). The offer's
    // own rerolls (RunDefinition.RerollsPerOffer) are spent first.
    public int Rerolls;

    public RunOffer Clone() => new RunOffer { Kind = Kind, Options = Options.Select(o => o.Clone()).ToList(), Rerolls = Rerolls };
}

// One run in progress or finished. Mutated only by RunEngine; plain fields so the profile can store it.
public sealed class RunState
{
    public string Definition;
    public int DefinitionVersion;
    public string Class, Hero;
    public long Seed;
    // Random draws taken so far: each draw derives its own seed from (Seed, Step), so a run replays exactly.
    public int Step;
    public RunStatus Status;
    public List<string> Deck = new List<string>();
    public List<string> Passives = new List<string>();
    public List<string> ChosenBuckets = new List<string>();
    public List<string> UnlockedTreasures = new List<string>();
    public List<string> BossesFought = new List<string>();
    // The bosses beaten, in order (a tie is fought but not beaten).
    public List<string> Defeated = new List<string>();
    public int BossesDefeated;
    public string NextBoss, LostTo;
    // Rewards still to offer after the last win (the current offer is not in it).
    public List<RunRewardKind> PendingRewards = new List<RunRewardKind>();
    public RunOffer Offer;
    // Rerolls taken so far this run (RunEngine.Reroll), of every kind; OfferRerolls of them were an offer's own
    // (RunDefinition.RerollsPerOffer), the rest came from the run's pool.
    public int Rerolls, OfferRerolls;
    // remix 8.15: each deck copy with its own affixes and golden look (RunCopies): card id -> one RunCopy per occurrence of the
    // id in Deck. Change it only through RunCopies, which keeps it in step with Deck.
    public Dictionary<string, List<RunCopy>> Copies = new Dictionary<string, List<RunCopy>>(System.StringComparer.Ordinal);
    // The run's cosmetics (RunCosmeticOptions), drawn once when it starts: null / 0 = the player's own. Cosmetic only: Hero
    // still plays.
    public string HeroSkin;
    public int CardBack, Coin;
    public bool RunEndSeen;
    public bool DebugRun;
    // remix.8's state (Ascension, hero power, golden copies, grown affixes, the pity rule); empty when its options are off.
    public RunRemixState Remix = new RunRemixState();

    public int Round => BossesDefeated + 1;

    public RunState Clone() => new RunState {
        Definition = Definition, DefinitionVersion = DefinitionVersion, Class = Class, Hero = Hero, Seed = Seed, Step = Step,
        Status = Status, Deck = Deck.ToList(), Passives = Passives.ToList(), UnlockedTreasures = UnlockedTreasures.ToList(),
        BossesFought = BossesFought.ToList(), Defeated = Defeated.ToList(),
        ChosenBuckets = ChosenBuckets.ToList(),
        BossesDefeated = BossesDefeated, NextBoss = NextBoss, LostTo = LostTo, PendingRewards = PendingRewards.ToList(),
        Offer = Offer?.Clone(), Rerolls = Rerolls, OfferRerolls = OfferRerolls, HeroSkin = HeroSkin, CardBack = CardBack, Coin = Coin,
        Copies = Copies.ToDictionary(p => p.Key, p => p.Value.Select(c => c.Clone()).ToList(), System.StringComparer.Ordinal), RunEndSeen = RunEndSeen, DebugRun = DebugRun,
        Remix = Remix.Clone(),
    };
}
