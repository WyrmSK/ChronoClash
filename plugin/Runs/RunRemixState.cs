using System;
using System.Collections.Generic;
using System.Linq;

// What a run keeps for remix.8's options (RunRemixOptions). Empty for a definition without them: the save then writes nothing
// (LocalRunRecord.Remix stays absent), so older saves and remix.7 runs load and save as before.
public sealed class RunRemixState
{
    // The Ascension level the run is played at, fixed when it starts.
    public int Ascension;
    // The hero power the run chose (RunHeroPowerOptions); null: the hero's own.
    public string HeroPower;
    // Triple merge: card id -> how many of the deck's copies are golden. remix 8.15: read only, kept by RunCopies from the copies'
    // own golden flag (RunCopy.Golden).
    public Dictionary<string, int> Golden = new Dictionary<string, int>(StringComparer.Ordinal);
    // Persistent affixes (Evolution, Soul Collector, Soul Steal, Eternal Knowledge): card id -> affix -> what the won fights
    // grew. Every copy of the card starts the next fight with it.
    public Dictionary<string, Dictionary<string, int>> Growth = new Dictionary<string, Dictionary<string, int>>(StringComparer.Ordinal);
    // The affix pity rule ("pity" in the affixes block) was met: an offer showed an affix of its tier.
    public bool PityMet;
    // The optional challenge the run accepted (RunChallengeOptions; null: none) and whether it was met.
    public string Challenge;
    public bool ChallengeDone;
    // The anomaly the run chose at its start (RunAnomalyOptions.Choose, remix.8.3): AnomalyChosen once chosen or declined;
    // Anomaly null: none. Without a choice (older saves, no "choose"), RunEngine.Anomaly draws from the seed as before.
    public bool AnomalyChosen;
    public string Anomaly;
    // remix 8.5: the run's own money by currency (RunCurrency.Gold, and the black market's, RunPlaceCurrency), lost with the
    // run; and the run shop's visit (its stock while open) and removal count (RunShop.cs). Null: no shop yet. remix 8.6's dust
    // is gone since 12/12: DropDust turns an older save's into gold.
    public Dictionary<string, int> Wallet = new Dictionary<string, int>(StringComparer.Ordinal);
    public RunShopState Shop;
    // remix 8.7: the run's max Health from events (+ the innkeeper, - the devil and the fountain), on top of the definition's;
    // the events the run has seen (RunEventIds), so each comes once while others are left.
    public int Health;
    public List<string> Events = new List<string>();
    // remix 8.9: the run is played on the map (RunMapLayout; "Remix.RunMap" in the plugin's config when it started): the shop, the
    // lab and the events are visits chosen on the map, not offered after each win. MapVisits: the map nodes visited, in order
    // (the fights are counted by the rounds won).
    public bool Map;
    public List<int> MapVisits = new List<int>();
    // remix 8.12: which layout the map was built with (RunMapLayout.Build): 0 for a run saved before it was written, which has the
    // first one (visits beside the next fight), and the layout of the run's start for a new one. MapVisits are ids of that layout.
    public int MapVersion;
    // remix 8.12, layout version 3: the nodes taken, one for each row passed, in order (MapVisits keeps the visits among them); the
    // fight node picked and not yet played (0: none; its boss is RunState.NextBoss); the optional fights and elites won.
    public List<int> MapPath = new List<int>();
    public int MapFightNode, OptionalWins, EliteWins;
    // remix 8.19: the run's map has the smithy's and the camp's nodes (RunEngineSmithy.cs), set when it starts on the map with the
    // definition's "smithy" and "camp" blocks: the map is built again on each load, so a run saved before keeps its own.
    public bool Smithy, Camp;
    // remix 8.37: how much less the run's Hero Power costs, one (1) for each camp that chose it (RunShopTab.CampDiscount). The
    // fights apply it, never below (1) (RunEngine.CampHeroPowerDiscount).
    public int HeroPowerDiscount;

    // remix 8.19 (RunPlaces.cs): the run was started with the definition's places on its map (a run saved before keeps its map
    // without them); the black market's pacts (each boss starts with one more mana crystal); the sanctuary's blessing
    // (RunBlessings; null: none) and the won fights it still lasts.
    public bool Places;
    public int Pacts;
    public string Blessing;
    public int BlessingFights;

    // remix 8.25 (revive once per run, RunEngine.CanRevive / Revive / Decline): ReviveUsed: the run's one revive was taken;
    // RevivePending: the run is Lost and its revive is still on offer (the DEFEAT screen; a reload keeps it); LockedNodes: map
    // nodes closed for good (until 8.37 the fight that killed the player, while the other fight of its row was open; a run no
    // longer adds one, remix 8.37 gives the whole row back: RunEngine.ReopenMapRow).
    public bool ReviveUsed, RevivePending;
    public List<int> LockedNodes = new List<int>();
    // remix 8.39: the row to play was given back after a round fight not won (RunEngine.ReopenMapRow): every round fight of it is open,
    // whatever the way taken reaches, until one is picked.
    public bool MapRowOpen;

    // remix 8.53 (RunOfferRules): what the run's offers showed and the player did not take, by card id; and the cards of other
    // classes that joined the deck from an offer, one entry per copy (RunEngine.OtherClassHeld).
    public Dictionary<string, RunIgnoredCard> Ignored = new Dictionary<string, RunIgnoredCard>(StringComparer.Ordinal);
    public List<string> OtherClass = new List<string>();
    // remix 8.53, the archetype echo (RunEngineEcho.cs): the archetype last taken, how many times its option was passed over since,
    // and whether the offer on screen has one. Opening: the archetypes the draft's first offer showed, until a card is taken.
    public string EchoTag;
    public int EchoPasses;
    public bool EchoShown;
    public List<string> Opening = new List<string>();
    // remix 8.65: what the offers' bag still holds (RunEngineBag.cs); the first three are the offer on screen's.
    public List<string> Bag = new List<string>();
    // remix 8.59: by key card (RunKeyCard.Id), how many card offers in a row showed an option of it that was passed over.
    public Dictionary<string, int> KeyPasses = new Dictionary<string, int>(StringComparer.Ordinal);
    // remix 8.94: by card id, how many times the run paid the lab for a copy of it (RunEngine.DuplicatePrice).
    public Dictionary<string, int> Duplicated = new Dictionary<string, int>(StringComparer.Ordinal);

    // remix 9.13: the fights of the run each side used its chrono in (RunChronoOptions.PerRun is the most).
    public int PlayerChronos, BossChronos;

    public bool IsEmpty => PlayerChronos == 0 && BossChronos == 0 && Ascension == 0 && HeroPower == null && Golden.Count == 0 && Growth.Count == 0 && !PityMet
        && Challenge == null && !ChallengeDone && !AnomalyChosen && Anomaly == null && Wallet.Count == 0 && Shop == null && Health == 0 && Events.Count == 0 && !Map && MapVisits.Count == 0 && MapVersion == 0
        && MapPath.Count == 0 && MapFightNode == 0 && OptionalWins == 0 && EliteWins == 0 && !Smithy && !Camp && HeroPowerDiscount == 0 && !Places && Pacts == 0 && Blessing == null && BlessingFights == 0
        && !ReviveUsed && !RevivePending && LockedNodes.Count == 0 && !MapRowOpen && Ignored.Count == 0 && OtherClass.Count == 0 && EchoTag == null && Opening.Count == 0 && Bag.Count == 0 && KeyPasses.Count == 0 && Duplicated.Count == 0;

    public RunRemixState Clone() => new RunRemixState {
        PlayerChronos = PlayerChronos, BossChronos = BossChronos,
        Ascension = Ascension, HeroPower = HeroPower, PityMet = PityMet, Challenge = Challenge,
        ChallengeDone = ChallengeDone, AnomalyChosen = AnomalyChosen, Anomaly = Anomaly, Smithy = Smithy, Camp = Camp, HeroPowerDiscount = HeroPowerDiscount,
        Golden = new Dictionary<string, int>(Golden, StringComparer.Ordinal),
        Wallet = new Dictionary<string, int>(Wallet, StringComparer.Ordinal), Shop = Shop?.Clone(), Health = Health, Events = Events.ToList(), Map = Map, MapVisits = MapVisits.ToList(), MapVersion = MapVersion,
        MapPath = MapPath.ToList(), MapFightNode = MapFightNode, OptionalWins = OptionalWins, EliteWins = EliteWins,
        Places = Places, Pacts = Pacts, Blessing = Blessing, BlessingFights = BlessingFights,
        ReviveUsed = ReviveUsed, RevivePending = RevivePending, LockedNodes = LockedNodes.ToList(), MapRowOpen = MapRowOpen,
        Ignored = Ignored.ToDictionary(p => p.Key, p => new RunIgnoredCard { Times = p.Value.Times, Rest = p.Value.Rest }, StringComparer.Ordinal),
        OtherClass = OtherClass.ToList(), EchoTag = EchoTag, EchoPasses = EchoPasses, EchoShown = EchoShown, Opening = Opening.ToList(), Bag = Bag.ToList(),
        KeyPasses = new Dictionary<string, int>(KeyPasses, StringComparer.Ordinal), Duplicated = new Dictionary<string, int>(Duplicated, StringComparer.Ordinal),
        Growth = Growth.ToDictionary(p => p.Key, p => new Dictionary<string, int>(p.Value, StringComparer.Ordinal), StringComparer.Ordinal),
    };

    public int Balance(string currency) => currency != null && Wallet.TryGetValue(currency, out int amount) ? amount : 0;

    public void Earn(string currency, int amount)
    {
        if (amount < 0) throw new ArgumentOutOfRangeException(nameof(amount));
        if (amount == 0) return;
        Wallet[currency] = Balance(currency) + amount;
    }

    public void Spend(string currency, int amount)
    {
        if (amount < 0) throw new ArgumentOutOfRangeException(nameof(amount));
        int left = Balance(currency) - amount;
        if (left < 0) throw new InvalidOperationException("Not enough " + currency + ".");
        Wallet[currency] = left;
    }

    // remix 12/12: a run saved with the run's dust (remix 8.6) loads with it in gold (RunLabOptions.GoldForDust), and an open
    // visit's lab cards priced in dust are priced in gold the same way. Nothing to do on a save without dust.
    public void DropDust()
    {
        if (Wallet.TryGetValue(RunCurrency.LegacyDust, out int dust))
        {
            Wallet.Remove(RunCurrency.LegacyDust);
            Earn(RunCurrency.Gold, RunLabOptions.GoldForDust(dust));
        }
        if (Shop == null) return;
        foreach (RunShopItem item in Shop.Items.Where(i => i.Currency == RunCurrency.LegacyDust))
        {
            item.Currency = RunCurrency.Gold;
            item.Price = RunLabOptions.GoldForDust(item.Price);
        }
    }

    // Adds what a won fight grew (RunAffixes.Growth of the player).
    public void Grow(IReadOnlyDictionary<string, IReadOnlyDictionary<string, int>> grown)
    {
        if (grown == null) return;
        foreach (var card in grown)
            foreach (var affix in card.Value)
            {
                if (affix.Value <= 0) continue;
                if (!Growth.TryGetValue(card.Key, out var row)) Growth[card.Key] = row = new Dictionary<string, int>(StringComparer.Ordinal);
                row[affix.Key] = (row.TryGetValue(affix.Key, out int n) ? n : 0) + affix.Value;
            }
    }

    public IReadOnlyDictionary<string, IReadOnlyDictionary<string, int>> GrowthView() =>
        Growth.Count == 0 ? null : Growth.ToDictionary(p => p.Key, p => (IReadOnlyDictionary<string, int>)new Dictionary<string, int>(p.Value, StringComparer.Ordinal), StringComparer.Ordinal);
}
