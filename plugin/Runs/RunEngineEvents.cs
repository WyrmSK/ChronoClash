using System;
using System.Collections.Generic;
using System.Linq;

// remix 8.7: the random events' rules (RunEvents.cs), on the run's store (RunEngineShop.cs). Whether a won fight brings an
// event is drawn from its own seed (the run's seed and the round), so a run with events and no event this round draws its
// bosses and offers as one without; the event itself is one draw of the run's sequence when it opens.
public sealed partial class RunEngine
{
    private const long EventChanceDraw = 0x45564E54, EventDraw = 0x45564E44;

    public bool EventOpen(RunState state) => ShopOpen(state) && state.Remix.Shop?.Event != null;

    // The run's max Health from events (RunRemixState.Health) is part of PlayerHealth.
    private int EventHealth(RunState state) => state.Remix.Health;

    // At a won fight that is not the last: whether this round brings an event (pending before the shop and the lab).
    private void RollEvent(RunState state)
    {
        if (!EventRolled(state, state.BossesDefeated)) return;
        int at = state.PendingRewards.FindIndex(k => k == RunRewardKind.Shop || k == RunRewardKind.Lab);
        state.PendingRewards.Insert(at < 0 ? state.PendingRewards.Count : at, RunRewardKind.Event);
    }

    // Whether the win of round `round` brings an event: its own draw of the seed and the round, so the run map (RunMapLayout) knows
    // every round's event before the run gets there.
    public bool EventRolled(RunState state, int round) =>
        EventsOn(state) && new Random(StableSeed.Derive(state.Seed, round, EventChanceDraw)).Next(100) < Definition.Remix.Events.Chance;

    // remix 8.17 ("eventos los vamos a rajar"): the one point that says whether a run gets events, for the map and for the run off
    // it. With "newRuns": false in the definition's events, a run started from now on gets none: its map (layout 5) has no event
    // node, and the shop and the lab take their place as they take an event's place where none comes up. A run saved on a map of
    // layout 1 to 4 keeps the events its map shows (the map is built again from the definition on each load, so they must stay
    // the same). An event already pending or open is served either way (OpenEvent); the events' code stays, to bring them back.
    public bool EventsOn(RunState state)
    {
        RunEventOptions events = Definition.Remix.Events;
        if (events == null || events.Chance <= 0) return false;
        return events.NewRuns || (state.Remix.Map && state.Remix.MapVersion < RunMapLayout.NoEventsVersion);
    }

    // Opens an event: one the run has not seen if any is possible now, else any possible one; none possible, no event.
    private RunOffer OpenEvent(RunState state)
    {
        var offer = new RunOffer { Kind = RunRewardKind.Shop };
        RunEventOptions events = Definition.Remix.Events;
        if (events == null) return offer;
        Random random = Draw(state, EventDraw);
        var order = events.List.OrderBy(id => state.Remix.Events.Contains(id) ? 1 : 0).ThenBy(_ => random.Next()).ToList();
        foreach (string id in order)
        {
            var visit = BuildEvent(state, events, id, random);
            if (visit == null) continue;
            state.Remix.Shop = state.Remix.Shop ?? new RunShopState();
            RunShopState shop = state.Remix.Shop;
            shop.Visit = Math.Max(1, state.BossesDefeated);
            shop.Event = id;
            shop.EventCard = visit.Character;
            shop.EventTarget = visit.Target;
            shop.Lab = false;
            shop.NoShop = true;
            shop.Crafted = 0;
            shop.Items = visit.Items;
            shop.Tab = RunShopTab.Event;
            shop.Page = 0;
            if (!state.Remix.Events.Contains(id)) state.Remix.Events.Add(id);
            offer.Options = Options(state, ShopPage(state));
            return offer;
        }
        return offer;
    }

    private sealed class EventVisit
    {
        public string Character, Target;
        public List<RunShopItem> Items = new List<RunShopItem>();
    }

    // The deck cards a choice may name: never a treasure.
    private List<string> DeckCards(RunState state) => Admission.Removable(state.Deck);

    private bool CanLoseHealth(RunState state, int amount) => PlayerHealth(state) - amount >= Definition.Remix.Events.MinHealth;

    // One event's visit, or null when it cannot happen now (nothing to offer, no gold to stake, ...).
    private EventVisit BuildEvent(RunState state, RunEventOptions events, string id, Random random)
    {
        RunAffixRules rules = AffixRules;
        IRunAffixCards cards = Admission.AffixCards;
        int round = Math.Max(1, state.BossesDefeated);
        var visit = new EventVisit { Character = events.CharacterOf(id) };
        if (id != RunEventIds.Boss && (visit.Character == null || !Admission.CanShow(visit.Character))) return null;
        RunShopItem Item(string choice, string card) => new RunShopItem { Tab = RunShopTab.Event, Choice = choice, Card = card };
        // remix 8.15: never an affix a copy of the card holds (RunCopies.Taken).
        string RollFor(string card, IReadOnlyCollection<string> held, string onlyTier = null) =>
            rules == null || cards == null ? null : rules.Roll(cards, card, held, state.Deck, random, round, onlyTier, force: true, taken: RunCopies.Taken(state, card));
        // remix 8.44 ("fightsOnly"): relics come only from fights, so no event gives one.
        bool relics = !Definition.Relics.FightsOnly;
        string Relic() => !relics ? null : Take(Definition.PassiveTreasures.Where(t => Admission.PassiveTreasures.Contains(t) && !state.Passives.Contains(t)).ToList(), 1, random).FirstOrDefault();

        switch (id)
        {
            case RunEventIds.Innkeeper:
                // "On the house": a free affix for one copy of one of two deck cards (remix 8.15: the copy RunCopies.Pick gives), or
                // max Health.
                foreach (string card in Take(DeckCards(state), 2, random))
                {
                    string affix = RollFor(card, CopyHeld(state, card));
                    if (affix != null) visit.Items.Add(new RunShopItem { Tab = RunShopTab.Event, Choice = RunEventChoices.Affix, Card = card, Affix = affix });
                }
                if (events.InnHealth > 0) { var heal = Item(RunEventChoices.Health, visit.Character); heal.Amount = events.InnHealth; visit.Items.Add(heal); }
                break;
            case RunEventIds.Boss:
                // A boss already beaten: two cards of its deck, each with an affix, or a relic (its own boss relic first).
                var beaten = state.Defeated.Select(Definition.Boss).Where(b => b != null && Admission.CanShow(b.Hero)).ToList();
                if (beaten.Count == 0) return null;
                RunBoss boss = beaten[random.Next(beaten.Count)];
                visit.Character = boss.Hero;
                var bossCards = Addable(state, (boss.Deck ?? new string[0]).Distinct().Where(c => Admission.CanPlay(c) && Admission.Removable(new[] { c }).Count == 1).ToList());
                foreach (string card in Take(bossCards, 2, random))
                {
                    var item = Item(RunEventChoices.Card, card);
                    // remix 8.15: the card comes as a new copy, so it rolls on top of nothing.
                    string affix = RollFor(card, null);
                    if (affix != null) item.Affixes.Add(affix);
                    visit.Items.Add(item);
                }
                string own = relics && Definition.Remix.BossRelics.TryGetValue(boss.Id, out var bossRelics)
                    ? bossRelics.FirstOrDefault(r => Admission.PassiveTreasures.Contains(r) && !state.Passives.Contains(r)) : null;
                string relic = own ?? Relic();
                if (relic != null) visit.Items.Add(Item(RunEventChoices.Relic, relic));
                break;
            case RunEventIds.Devil:
                // A relic for max Health, or the same relic with a cursed card in the deck.
                string pact = Relic();
                if (pact == null) return null;
                if (events.DevilHealth > 0 && CanLoseHealth(state, events.DevilHealth))
                { var paid = Item(RunEventChoices.Relic, pact); paid.Amount = -events.DevilHealth; visit.Items.Add(paid); }
                if (!string.IsNullOrEmpty(events.Curse) && Admission.CanPlay(events.Curse))
                { var cursed = Item(RunEventChoices.Relic, pact); cursed.Target = events.Curse; visit.Items.Add(cursed); }
                break;
            case RunEventIds.Gambler:
                // Stake the run's gold, then twice it: each bet's outcome is drawn now (double, nothing, a golden minion).
                if (Definition.Remix.Shop == null || Balance(state) < events.Stake) return null;
                // remix 8.32: no golden outcome while the run makes no golden cards (its weight is 0 without minions).
                var minions = Definition.Remix.TripleMerge && !GoldenCardsOff && cards != null
                    ? DeckCards(state).Where(c => cards.TypeOf(c) == "MINION" && state.Deck.Count(d => d == c) > (state.Remix.Golden.TryGetValue(c, out int g) ? g : 0)).ToList()
                    : new List<string>();
                foreach (int stake in new[] { events.Stake, events.Stake * 2 })
                {
                    if (stake > Balance(state)) break;
                    var weights = new List<int> { events.DoubleWeight, events.NothingWeight, minions.Count > 0 ? events.GoldenWeight : 0 };
                    int outcome = Weighted(weights, random);
                    var bet = Item(RunEventChoices.Gamble, visit.Character);
                    bet.Price = stake;
                    bet.Target = outcome == 0 ? RunEventChoices.Double : outcome == 1 ? RunEventChoices.Nothing : RunEventChoices.Golden;
                    if (outcome == 2) bet.Affix = minions[random.Next(minions.Count)];
                    visit.Items.Add(bet);
                }
                break;
            case RunEventIds.Alchemist:
                // Three deck cards, each to become a card of its cost and a higher rarity from the class's pool.
                if (cards == null) return null;
                var pool = Addable(state, Admission.PickPool(state.Class).Where(Admission.CanPlay).ToList());
                int Rank(string card) => Array.IndexOf(RunLabOptions.Rarities, RunLabOptions.RarityKey(RarityOf(card)));
                foreach (string card in DeckCards(state).OrderBy(_ => random.Next()))
                {
                    if (visit.Items.Count == 3) break;
                    var higher = pool.Where(c => c != card && cards.CostOf(c) == cards.CostOf(card) && Rank(c) > Rank(card)).ToList();
                    if (higher.Count == 0) continue;
                    var item = Item(RunEventChoices.Transform, card);
                    item.Target = higher[random.Next(higher.Count)];
                    visit.Items.Add(item);
                }
                break;
            case RunEventIds.Smith:
                // Up to three affixed deck cards: an affix one tier up, or one more of a number the card holds.
                if (rules == null || cards == null) return null;
                var tiers = rules.Tiers.Select(t => t.Key).ToList();
                // remix 8.15: each card's affixed copy with the most affixes (the choice names an affix that copy holds; BuyEvent finds it).
                foreach (string card in DeckCards(state).Where(c => RunCopies.Of(state, c).Any(k => k.Affixes.Count > 0)).OrderBy(_ => random.Next()))
                {
                    if (visit.Items.Count == 3) break;
                    var held = SmithCopy(state, card).Affixes;
                    // remix 8.15: a number the copy holds is out of the card's pool (RunCopies.Taken), so no temper is offered.
                    string number = held.FirstOrDefault(a => Array.IndexOf(RunEventOptions.Numbers, a) >= 0 && rules.Allowed(cards, card, held, a, RunCopies.Taken(state, card)));
                    if (number != null && random.Next(2) == 0)
                    { var temper = Item(RunEventChoices.Temper, card); temper.Affix = number; visit.Items.Add(temper); continue; }
                    string low = held.OrderBy(a => tiers.IndexOf(rules.TierOf(cards.TypeOf(card), a) ?? "")).First();
                    int next = tiers.IndexOf(rules.TierOf(cards.TypeOf(card), low) ?? "") + 1;
                    if (next <= 0 || next >= tiers.Count) continue;
                    var rest = held.ToList();
                    rest.Remove(low);
                    string better = RollFor(card, rest, tiers[next]);
                    if (better == null) continue;
                    var upgrade = Item(RunEventChoices.Upgrade, card);
                    upgrade.Affix = low;
                    upgrade.Target = better;
                    visit.Items.Add(upgrade);
                }
                break;
            case RunEventIds.Thief:
                // He has one of your cards: pay to get it back, or take his loot (a card of the class's pool) for it. Walking
                // away loses it. (The chase, a mini fight, is not built: see remix/ROADMAP.md.)
                var deck = DeckCards(state);
                if (deck.Count == 0 || state.Deck.Count <= Admission.MinimumDeck(state.Class)) return null;
                string stolen = deck[random.Next(deck.Count)];
                visit.Target = stolen;
                if (Definition.Remix.Shop != null && events.Ransom > 0)
                { var ransom = Item(RunEventChoices.Ransom, stolen); ransom.Price = events.Ransom; visit.Items.Add(ransom); }
                string loot = Take(Addable(state, Admission.PickPool(state.Class).Where(c => Admission.CanPlay(c) && c != stolen).ToList()), 1, random).FirstOrDefault();
                if (loot != null) { var swap = Item(RunEventChoices.Swap, loot); swap.Target = stolen; visit.Items.Add(swap); }
                break;
            case RunEventIds.Mirror:
                // Any deck card, copied (RunEngineLab: Duplicate; remix 8.43: with the copy's affixes), once.
                if (!DeckCards(state).Any(c => CanDuplicate(state, c))) return null;
                return visit;
            case RunEventIds.Fountain:
                // Any deck cards, each for max Health, until you leave.
                if (state.Deck.Count <= Admission.MinimumDeck(state.Class) || !CanLoseHealth(state, events.FountainHealth)) return null;
                return visit;
        }
        return visit.Items.Count >= (id == RunEventIds.Gambler || id == RunEventIds.Thief ? 1 : 2) ? visit : null;
    }

    // The event's choices on screen: its stock, or (the mirror, the fountain) the deck.
    private List<RunShopEntry> EventEntries(RunState state)
    {
        var entries = new List<RunShopEntry>();
        RunShopState shop = state.Remix.Shop;
        RunEventOptions events = Definition.Remix.Events;
        if (shop?.Event == null || events == null) return entries;
        switch (shop.Event)
        {
            case RunEventIds.Mirror:
                if (shop.Crafted > 0) break;
                // remix 8.43: the copy carries the copied copy's affixes (Duplicate), so one option per different copy.
                foreach (var copy in DuplicateKinds(state, DeckCards(state)))
                    entries.Add(new RunShopEntry { Tab = RunShopTab.Event, Card = copy.Key, Copy = copy.Value, Choice = RunEventChoices.Duplicate });
                break;
            case RunEventIds.Fountain:
                if (state.Deck.Count <= Admission.MinimumDeck(state.Class) || !CanLoseHealth(state, events.FountainHealth)) break;
                foreach (var copy in RunCopies.Kinds(state, DeckCards(state)))
                    entries.Add(new RunShopEntry { Tab = RunShopTab.Event, Card = copy.Key, Copy = copy.Value, Choice = RunEventChoices.Cleanse, Amount = -events.FountainHealth });
                break;
            default:
                foreach (RunShopItem item in shop.Items.Where(i => i.Tab == RunShopTab.Event && !i.Sold))
                    entries.Add(new RunShopEntry { Tab = RunShopTab.Event, Item = item, Card = item.Card, Price = item.Price, Currency = item.Currency,
                        Choice = item.Choice, Amount = item.Amount });
                break;
        }
        return entries;
    }

    // An event's choice (the gold, when it costs any, is paid by Buy). Every event but the fountain ends with it.
    private void BuyEvent(RunState state, RunShopEntry entry)
    {
        RunShopState shop = state.Remix.Shop;
        RunAffixRules rules = AffixRules;
        IRunAffixCards cards = Admission.AffixCards;
        RunShopItem item = entry.Item;
        switch (entry.Choice)
        {
            case RunEventChoices.Affix:
                // remix 8.15: one copy of the card takes it (RunCopies.Pick).
                if (!GiveAffix(state, item.Card, -1, item.Affix))
                    throw new InvalidOperationException("Affix " + item.Affix + " cannot join " + item.Card + ".");
                break;
            case RunEventChoices.Health:
                state.Remix.Health += item.Amount;
                break;
            case RunEventChoices.Card:
                // A new copy with its affixes.
                if (!Admission.CanPlay(item.Card)) throw new InvalidOperationException("Event card refused: " + item.Card);
                RunCopies.Add(state, item.Card, NewCopyAffixes(state, item.Card, RunShopPages.Pack(item.Affixes)));
                break;
            case RunEventChoices.Relic:
                state.Passives.Add(item.Card);
                state.Remix.Health += item.Amount;
                if (item.Target != null) RunCopies.Add(state, item.Target);
                break;
            case RunEventChoices.Gamble:
                if (item.Target == RunEventChoices.Double) state.Remix.Earn(RunCurrency.Gold, item.Price * 2);
                else if (item.Target == RunEventChoices.Golden && !GoldenCardsOff && item.Affix != null && state.Deck.Contains(item.Affix))
                    RunCopies.Gild(state, item.Affix);
                break;
            case RunEventChoices.Transform:
                // One copy (RunCopies.Remove's: a plain one first) becomes the other card; the new copy takes the old copy's
                // affixes it can hold.
                RunCopy old = RunCopies.Remove(state, item.Card) ?? throw new InvalidOperationException("No " + item.Card + " in the deck.");
                RunCopies.Add(state, item.Target, NewCopyAffixes(state, item.Target, RunShopPages.Pack(old.Affixes)));
                break;
            case RunEventChoices.Upgrade:
            {
                // remix 8.15: the copy that holds the affix (SmithCopy): it loses it for the better one.
                RunCopy smithed = SmithCopy(state, item.Card, item.Affix);
                if (smithed == null || !smithed.Affixes.Remove(item.Affix)) throw new InvalidOperationException("No " + item.Affix + " on " + item.Card + ".");
                if (rules == null || cards == null || !rules.Allowed(cards, item.Card, smithed.Affixes, item.Target, RunCopies.Taken(state, item.Card))) smithed.Affixes.Add(item.Affix);
                else smithed.Affixes.Add(item.Target);
                break;
            }
            case RunEventChoices.Temper:
            {
                RunCopy smithed = SmithCopy(state, item.Card, item.Affix);
                if (smithed == null || rules == null || cards == null || !rules.Allowed(cards, item.Card, smithed.Affixes, item.Affix, RunCopies.Taken(state, item.Card)))
                    throw new InvalidOperationException("Affix " + item.Affix + " cannot join " + item.Card + " again.");
                smithed.Affixes.Add(item.Affix);
                break;
            }
            case RunEventChoices.Ransom:
                break;
            case RunEventChoices.Swap:
                RunCopies.Remove(state, item.Target);
                if (Admission.CanPlay(item.Card)) RunCopies.Add(state, item.Card);
                break;
            case RunEventChoices.Duplicate:
                Duplicate(state, entry.Card, entry.Copy);
                shop.Crafted++;
                break;
            case RunEventChoices.Cleanse:
                RunCopies.Remove(state, entry.Card, entry.Copy);
                state.Remix.Health += entry.Amount;
                break;
        }
        if (item != null) item.Sold = true;
        // One choice ends the event (its other choices go); the fountain stays until you leave.
        if (shop.Event != RunEventIds.Fountain) foreach (RunShopItem other in shop.Items) other.Sold = true;
        if (shop.Event == RunEventIds.Mirror) shop.Crafted = Math.Max(1, shop.Crafted);
        shop.EventTarget = shop.Event == RunEventIds.Thief ? null : shop.EventTarget;
    }

    // remix 8.15: the smith's copy of a card: the one holding `affix` (any affix when null) with the most affixes.
    private static RunCopy SmithCopy(RunState state, string card, string affix = null) =>
        RunCopies.Of(state, card).Where(c => affix == null ? c.Affixes.Count > 0 : c.Affixes.Contains(affix))
            .OrderByDescending(c => c.Affixes.Count).FirstOrDefault();

    // Walking away from an event: the thief keeps the card he took.
    private void LeaveEvent(RunState state)
    {
        RunShopState shop = state.Remix.Shop;
        if (shop?.Event == RunEventIds.Thief && shop.EventTarget != null) RunCopies.Remove(state, shop.EventTarget);
    }
}
