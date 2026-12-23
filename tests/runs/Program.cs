using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using SabberStoneCore.Actions;
using SabberStoneCore.Config;
using SabberStoneCore.Enums;
using SabberStoneCore.Model;
using SabberStoneCore.Model.Entities;
using SabberStoneCore.Tasks.PlayerTasks;
using SabberStoneCore.Triggers;
using EngineCard = SabberStoneCore.Model.Card;
using EngineCards = SabberStoneCore.Model.Cards;

// Run modes (plugin/Runs): the shipped definitions (every id real, boss Hero Powers match their heroes, start decks legal,
// coverage report of what blocks the rest), and the run rules on a fixture whose every entry is playable.
internal static class Program
{
    private static int checks;

    // remix 8.5: in the run shop a choice is a purchase and the shop stays open, so a walk through a run that takes option 0
    // of every offer leaves the shop instead (RunShop checks the shop itself).
    private static void TakeReward(RunEngine engine, RunState state, int index)
    {
        if (state.Offer?.Kind == RunRewardKind.Shop) engine.Skip(state);
        else engine.Choose(state, index);
    }

    // remix 8.15: affixes belong to each copy (RunCopies). Held: the affixes any copy of the card holds (null for none);
    // SetAll: every copy of the card holds `affixes` (how a test sets up a run as the old shared list did).
    private static List<string> Held(RunState s, string card) => RunCopies.Union(s).TryGetValue(card, out var l) ? l : null;

    private static void SetAll(RunState s, string card, IEnumerable<string> affixes)
    {
        foreach (RunCopy c in RunCopies.Of(s, card)) { c.Affixes.Clear(); c.Affixes.AddRange(affixes); }
    }

    // The affixes on the card's first copy only, the others plain (a state the no-repeat rule allows, RunCopies.Taken).
    private static void SetOne(RunState s, string card, IEnumerable<string> affixes)
    {
        SetAll(s, card, new string[0]);
        RunCopies.Of(s, card)[0].Affixes.AddRange(affixes);
    }

    private static void Check(bool condition, string message)
    {
        if (!condition) throw new InvalidOperationException("FAIL: " + message);
        checks++;
    }

    private static void Throws<T>(Action action, string message) where T : Exception
    {
        try { action(); }
        catch (T) { checks++; return; }
        throw new InvalidOperationException("FAIL (no " + typeof(T).Name + "): " + message);
    }

    private static string Read(params string[] parts) => File.ReadAllText(Path.Combine(new[] { AppContext.BaseDirectory }.Concat(parts).ToArray()));

    private static EngineCard Find(string id)
    {
        try { return EngineCards.FromId(id); }
        catch (KeyNotFoundException) { return null; }
    }

    private static bool Playable(string id) { EngineCard card = Find(id); return card != null && card.Implemented; }
    private static bool Labelled(string id) => Find(id) != null;

    // As the plugin's (RunClassCards, shared with NativeRunModes since upstream #408/#416).
    private static IEnumerable<string> ClassCards(string cardClass) => RunClassCards.ClassCards(cardClass);

    private static int Main(string[] args)
    {
        NpcWorldJson.Parser = text => MiniJSON.Json.Deserialize(text);
        var shipped = ShippedDefinitions();
        RewardTable(shipped);
        DungeonRunDraft(shipped.Single(d => d.Id == "loot"));
        FixtureRules();
        ClassPoolBundles();
        SaveDataProjection();
        BossWeights();
        BossHealth();
        CardPicks();
        CardRemoves();
        SkipAndReroll();
        RerollsPerOffer();
        RerollsPerWin();
        BossManaSchedule();
        BossGoldenCards();
        CopyMarks();
        DraftStart();
        LootPicks();
        AffixRolls();
        AffixOffers();
        AffixesEverywhere();
        AffixMatches();
        RemixOptions();
        RemixRuns();
        AnomalyChoice();
        RelicSetsGoneAndChallenges();
        RelicFaces();
        RunShop();
        RunLab();
        RunEvents();
        VisitSample();
        NoRepeatEverywhere();
        ClassShareOffers();
        ClassMixOffers();
        BossDeckMatch();
        checks += BossPowerTests.Run(Playable, Labelled, ClassCards);
        checks += Remix817RulesTests.Run();
        checks += RunMapTests.Run(Playable, Labelled, ClassCards);
        checks += RunMapForksTests.Run(Playable, Labelled, ClassCards);
        checks += RunMap819Tests.Run(Playable, Labelled, ClassCards);
        checks += RunRevive825Tests.Run(Playable, Labelled, ClassCards);
        checks += RunSmithyTests.Run(Playable, Labelled, ClassCards);
        checks += RunAffixesOffTests.Run(Playable, Labelled, ClassCards);
        checks += RunHeroPowerChoiceOffTests.Run(Playable, Labelled, ClassCards);
        checks += RunGoldenOffTests.Run(Playable, Labelled, ClassCards);
        checks += RunFabledTests.Run(Playable, Labelled, ClassCards);
        checks += RunArchetypeTests.Run(Playable, Labelled, ClassCards);
        checks += RunOtherClassesTests.Run(Playable, Labelled, ClassCards);
        checks += RunOffers853Tests.Run(Playable, Labelled, ClassCards);
        checks += RunVisits856Tests.Run(Playable, Labelled, ClassCards);
        checks += RunTrainingTests.Run(Playable, Labelled, ClassCards);
        checks += RunChronoTests.Run(Playable, Labelled, ClassCards);
        checks += RunCompanionTests.Run(Playable, Labelled, ClassCards);
        checks += RunReinforcementTests.Run(Playable, Labelled, ClassCards);
        checks += RunPlacesTests.Run(Playable, Labelled, ClassCards);
        checks += RunBossPower819Tests.Run(Playable, Labelled, ClassCards);
        checks += RunRelics844Tests.Run(Playable, Labelled, ClassCards);
        checks += RunBossPlanTests.Run(Playable, Labelled, ClassCards);
        MonsterHuntFrameworkRules();
        ParserRejects();
        Telemetry();
        Console.WriteLine("PASS runs (" + checks + " checks)");
        return 0;
    }

    private static List<RunDefinition> ShippedDefinitions()
    {
        string folder = Path.Combine(AppContext.BaseDirectory, "data", "runs");
        // data/runs also holds the run reward table (rewards-v1.json, checked by RewardTable below): it is not a definition.
        var files = Directory.GetFiles(folder, "*.json").Where(f => Path.GetFileName(f) != "rewards-v1.json")
            .OrderBy(f => f, StringComparer.Ordinal).ToList();
        Check(files.Count > 0, "data/runs has run definitions");
        // The Assemble cards stay out of every run offer until the engine asks the client's one choice of four halves
        // (remix/ROADMAP.md): the withheld list is the engine's Assemble cards, no more and no fewer.
        var assemble = AssembleRules.RecipeIds;
        Check(assemble.Count > 0 && assemble.OrderBy(id => id, StringComparer.Ordinal)
                .SequenceEqual(RunAdmission.WithheldCards.OrderBy(id => id, StringComparer.Ordinal)),
            "RunAdmission.WithheldCards lists the engine's Assemble cards: " + string.Join(" ", assemble));
        var definitions = new List<RunDefinition>();
        foreach (string file in files)
        {
            RunDefinition definition = RunDefinition.Parse(File.ReadAllText(file));
            definitions.Add(definition);
            Check(Path.GetFileName(file) == definition.Id + "-v" + definition.Version + ".json", file + ": file name is <id>-v<version>.json");
            if (definition.Id == "loot") Check(definition.Client.BossCardBack == 119, "loot: bosses use the Candle King card back (119)");

            var ids = definition.Classes.SelectMany(c => c.AllCards())
                .Concat(definition.Bosses.SelectMany(b => b.AllCards()))
                .Concat(definition.Buckets.SelectMany(b => b.Cards.Concat(new[] { b.Title })))
                .Concat(definition.BonusChallenge?.AllCards() ?? Enumerable.Empty<string>())
                .Concat(definition.ExtraCards ?? Enumerable.Empty<string>())
                .Concat(definition.PassiveTreasures).Concat(definition.ActiveTreasures).Distinct().ToList();
            var unknown = ids.Where(id => Find(id) == null).ToList();
            Check(unknown.Count == 0, definition.Id + ": unknown card ids " + string.Join(", ", unknown));

            foreach (RunClassStart start in definition.Classes)
            {
                if (start.Hero != null) Check(Find(start.Hero).Type == CardType.HERO, definition.Id + " " + start.Class + ": guest hero " + start.Hero + " is a hero card");
                else
                {
                    CardClass cls = (CardClass)Enum.Parse(typeof(CardClass), start.Class);
                    var illegal = start.Deck.Where(id => Find(id).Class != cls && Find(id).Class != CardClass.NEUTRAL).ToList();
                    Check(illegal.Count == 0, definition.Id + " " + start.Class + ": start deck has other-class cards " + string.Join(", ", illegal));
                }
                Check(start.Deck.Distinct().Count() == start.Deck.Count, definition.Id + " " + start.Class + ": start deck has one copy of each card");
            }
            foreach (RunBoss boss in definition.Bosses)
            {
                EngineCard hero = Find(boss.Hero);
                Check(hero.Type == CardType.HERO, boss.Id + ": " + boss.Hero + " is a hero card");
                EngineCard power = EngineCards.FromAssetId(hero[GameTag.HERO_POWER]);
                Check(power != null && power.Id == boss.HeroPower, boss.Id + ": heroPower " + boss.HeroPower + " is the hero's own (" + power?.Id + ")");
                Check(boss.Source.StartsWith("https://hearthstone.wiki.gg/wiki/", StringComparison.Ordinal), boss.Id + ": names its wiki source");
            }
            foreach (RunBucket bucket in definition.Buckets)
                Check(bucket.Source.StartsWith("https://hearthstone.wiki.gg/wiki/", StringComparison.Ordinal), bucket.Id + ": names its wiki source");

            RunAdmission admission = RunAdmission.Evaluate(definition, Playable, Labelled, RunClassCards.ClassCards, RunAffixCards.Engine);
            Check(admission.IsReady == (admission.Problems().Count == 0), definition.Id + ": readiness agrees with its problems");
            foreach (RunBucket bucket in definition.Buckets.Where(b => b.ClassPool))
            {
                IReadOnlyList<string> pool = admission.Pool(bucket);
                Check(pool.Count > bucket.Cards.Count && bucket.Cards.All(pool.Contains)
                    && pool.Except(bucket.Cards).All(id => Playable(id)), bucket.Id + ": a class pool adds the class's playable cards to its list");
                var portraits = pool.Where(id => id.StartsWith("HERO_", StringComparison.Ordinal) || Find(id).Set == CardSet.HERO_SKINS).ToList();
                Check(portraits.Count == 0, bucket.Id + ": a class pool excludes base heroes and hero skins (" + string.Join(", ", portraits) + ")");
                var classic = pool.Where(id => id.StartsWith("VAN_", StringComparison.Ordinal)).ToList();
                Check(classic.Count == 0, bucket.Id + ": a class pool excludes Classic VAN_ cards (" + string.Join(", ", classic) + ")");
            }
            var named = ids.Where(assemble.Contains).ToList();
            Check(named.Count == 0, definition.Id + ": no start deck, boss, bucket or treasure names an Assemble card: " + string.Join(", ", named));
            var offered = definition.Classes.Where(c => admission.Classes.Contains(c.Class)).SelectMany(c => c.Deck)
                .Concat(definition.Buckets.Where(b => admission.Buckets.Contains(b.Id)).SelectMany(admission.Pool))
                .Concat(definition.Classes.SelectMany(c => admission.PickPool(c.Class)))
                .Concat(admission.PassiveTreasures).Concat(admission.ActiveTreasures).Distinct(StringComparer.Ordinal).ToList();
            var leaked = offered.Where(assemble.Contains).ToList();
            Check(leaked.Count == 0 && !assemble.Any(admission.CanPlay),
                definition.Id + ": no offer (start deck, bundle, class pool, card pick, treasure) can hold an Assemble card: " + string.Join(", ", leaked));
            foreach (string line in admission.Report()) Console.WriteLine(line);
            if (!admission.IsReady)
                Throws<InvalidOperationException>(() => new RunEngine(admission).Start(definition.Classes[0].Class, "HERO_08", 1),
                    definition.Id + ": a run that is not ready cannot start");
        }

        RunDefinition loot = RunDefinition.Parse(Read("data", "runs", "loot-v1.json"));
        Check(loot.Client.Scenario == 2663 && loot.Client.ServerKey == 24 && loot.Client.ClientKey == 42, "loot: client ids");
        Check(loot.Classes.Count == 9 && loot.Classes.All(c => c.Deck.Count == 10), "loot: nine classes with ten-card start decks");
        // Round 8's own 2 mana; a "bossMana" schedule (the remix variant) can only raise it (BossManaSchedule()).
        int finalBossMana = Math.Max(2, loot.BossManaSchedule.Where(s => s.Key <= 8).Select(s => s.Value).DefaultIfEmpty(0).Last());
        Check(loot.Rounds.Count == 8 && loot.Round(8).BossStartingMana == finalBossMana,
            "loot: eight rounds, the final boss starts with " + finalBossMana + " mana (2, or more from the bossMana schedule)");
        // Potion of Vitality doubles the starting Health at the start of each fight; the run screen shows the doubled value.
        Check(loot.DoubleStartingHealth.SequenceEqual(new[] { "LOOTA_800" }), "loot: Potion of Vitality doubles the starting Health");
        // Treasure Coffers (Treasure Vault) add one of the active treasures; the engine keeps its own copy of the list.
        Check(SabberStoneCore.CardSets.Client.Adventures.DungeonRunCards.ActiveTreasures.SequenceEqual(loot.ActiveTreasures),
            "loot: the engine's Treasure Coffer list is the content's active treasures");
        Check(loot.Boss("treasure-vault").Deck.Count == 0 && loot.Boss("treasure-vault").Board.Count == 7, "loot: Treasure Vault has no deck and seven Coffers");
        // Retail's reward for a run won with all nine classes: the Candle King card back (client card back 119).
        Check(loot.CardBackRewards.Count == 1 && loot.CardBackRewards[0].CardBack == 119, "loot: the Candle King card back for every class");
        var eightClasses = loot.Classes.Skip(1).Select(c => c.Class).ToList();
        Check(!loot.EarnedCardBacks(cls => eightClasses.Contains(cls) ? 3 : 0).Any()
            && loot.EarnedCardBacks(cls => 1).SequenceEqual(new[] { 119 }), "loot: the card back needs a run won with each of the nine classes");
        // Retail's loot: 108 buckets, each titled by its own class's LOOTA_<Class>_ card. Anything else is a remix of it (the
        // SoloStone remix reuses title cards across classes and draws its Unique buckets from a curated list): it gets its own
        // shape checks, and the retail-fidelity checks below run only on retail's data.
        string TitlePrefix(string cls) => "LOOTA_" + cls.Substring(0, 1) + cls.Substring(1).ToLowerInvariant() + "_";
        bool retail = loot.Buckets.Count == 108 && loot.Buckets.All(b => b.Title.StartsWith(TitlePrefix(b.Class), StringComparison.Ordinal));
        RunAdmission lootAdmission = RunAdmission.Evaluate(loot, Playable, Labelled, ClassCards, RunAffixCards.Engine);
        Console.WriteLine("loot v1: " + (retail ? "retail" : "remix") + " buckets");
        foreach (RunClassStart start in loot.Classes)
        {
            var buckets = loot.Buckets.Where(b => b.Class == start.Class).ToList();
            if (retail)
            {
                Check(buckets.Count == 12 && buckets.Select(b => b.Title).Distinct().Count() == 12 && buckets.All(b => b.Title.StartsWith(TitlePrefix(start.Class), StringComparison.Ordinal)),
                    "loot " + start.Class + ": twelve buckets, each with its own title card");
                Check(buckets.All(b => b.Cards.Distinct().Count() == b.Cards.Count && b.Cards.Count >= 3), "loot " + start.Class + ": bucket lists name each card once");
                Check(buckets.Count(b => b.ClassPool) == (new[] { "MAGE", "PRIEST", "WARLOCK" }.Contains(start.Class) ? 1 : 0),
                    "loot " + start.Class + ": only the Mage, Priest and Warlock Unique buckets draw from the whole class");
                continue;
            }
            CardClass cls = (CardClass)Enum.Parse(typeof(CardClass), start.Class);
            Check(buckets.Count >= 6 && buckets.Select(b => b.Title).Distinct().Count() == buckets.Count,
                "loot remix " + start.Class + ": at least six buckets, a different title card for each (" + buckets.Count + ")");
            Check(buckets.All(b => b.Cards.Distinct().Count() == b.Cards.Count && b.Cards.Count >= 6), "loot remix " + start.Class + ": bucket lists name six or more cards once each");
            var foreign = buckets.SelectMany(b => b.Cards).Where(id => Find(id).Class != cls && Find(id).Class != CardClass.NEUTRAL).Distinct().ToList();
            Check(foreign.Count == 0, "loot remix " + start.Class + ": bucket cards are the class's or neutral: " + string.Join(", ", foreign));
            Check(buckets.Any(b => b.Id == start.Class.ToLowerInvariant() + "-unique"), "loot remix " + start.Class + ": has a Unique bucket");
        }
        if (!retail)
            Check(lootAdmission.IsReady && lootAdmission.Blocked.Count == 0,
                "loot remix: ready, nothing blocked: " + string.Join("; ", lootAdmission.Report()));

        // Developer builds play an incomplete run: each round without an admitted boss fights an admitted one, and offers
        // with nothing admitted are skipped. Public builds refuse (checked above for every definition that is not ready).
        if (retail)
        {
            var magePool = lootAdmission.Pool(loot.Bucket("mage-unique"));
            Check(!magePool.Contains("BE_257"), "Mage Unique excludes unreleased Thaw From Ice");
            Check(new[] { "KAR_009", "EDR_804", "BE_EVENT_101" }.All(magePool.Contains),
                "Mage Unique includes historical, active Standard and active extra cards");
            foreach (var extra in new[] { "BE_036", "BE_EVENT_100", "BE_EVENT_101", "BE_EVENT_102" }.Select(EngineCards.FromId))
                Check(RunClassCards.ClassCards(extra.Class.ToString()).Contains(extra.Id), extra.Id + " remains eligible for its class");
            var zephrysBuckets = loot.Buckets.Where(b => b.Cards.Contains("ULD_003")).OrderBy(b => b.Id, StringComparer.Ordinal).ToList();
            Check(zephrysBuckets.Select(b => b.Id).SequenceEqual(new[] { "mage-unique", "priest-unique", "warlock-unique" })
                && zephrysBuckets.All(b => b.ClassPool && lootAdmission.Buckets.Contains(b.Id) && lootAdmission.Pool(b).Contains("ULD_003")),
                "loot: Zephrys the Great can roll in the Mage, Priest and Warlock Unique bundles");
            // Playable Hero cards (Death Knights) remain eligible in Unique class pools while base hero portraits (HERO_07/08/09) stay out.
            Check(!lootAdmission.Pool(loot.Bucket("mage-unique")).Contains("HERO_08") && lootAdmission.Pool(loot.Bucket("mage-unique")).Contains("ICC_833")
                && !lootAdmission.Pool(loot.Bucket("priest-unique")).Contains("HERO_09") && lootAdmission.Pool(loot.Bucket("priest-unique")).Contains("ICC_830")
                && !lootAdmission.Pool(loot.Bucket("warlock-unique")).Contains("HERO_07") && lootAdmission.Pool(loot.Bucket("warlock-unique")).Contains("ICC_831"),
                "loot: Unique class pools exclude HERO_07/08/09 portraits and keep playable Death Knight Hero cards");
        }
        var vitality = new RunEngine(lootAdmission, allowIncomplete: true).Start("PRIEST", "HERO_09", 5);
        int plain = new RunEngine(lootAdmission, allowIncomplete: true).FightStartHealth(vitality);
        vitality.Passives.Add("LOOTA_800");
        Check(plain == 15 && new RunEngine(lootAdmission, allowIncomplete: true).FightStartHealth(vitality) == 30,
            "loot: with Potion of Vitality the run screen shows the doubled starting Health (30, not 15)");
        // A ready run plays to its end for every class: a boss each round, and the rewards its rounds schedule: a bundle of the
        // class's admitted buckets (three cards), a single pick of their cards (one), an active treasure (one card), a passive.
        if (lootAdmission.IsReady)
            foreach (RunClassStart start in loot.Classes)
            {
                var engine = new RunEngine(lootAdmission);
                RunState state = engine.Start(start.Class, "HERO_08", 7);
                int Scheduled(RunRewardKind kind) => loot.Rounds.Sum(r => r.Rewards.Count(k => k == kind));
                int bundles = 0, picks = 0, removes = 0, bosses = 0, lootPicks = 0, merged = 0, stolen = 0;
                while (state.Status == RunStatus.Active)
                {
                    if (state.Offer == null)
                    {
                        Check(lootAdmission.Bosses.Contains(state.NextBoss) && loot.Boss(state.NextBoss).Rounds.Contains(state.Round),
                            "loot " + start.Class + ": an admitted boss of round " + state.Round);
                        engine.ResolveFight(state, RunFightResult.Won);
                        bosses++;
                        continue;
                    }
                    if (state.Offer.Kind == RunRewardKind.Loot)
                    {
                        foreach (RunOption option in state.Offer.Options)
                        {
                            RunBucket bucket = loot.Buckets.Single(b => b.Class == start.Class && b.Title == option.Title);
                            Check(lootAdmission.Buckets.Contains(bucket.Id) && option.Cards.Count == 3
                                && option.Cards.All(lootAdmission.Pool(bucket).Contains), "loot " + start.Class + ": a bundle of an admitted class bucket");
                        }
                        bundles++;
                    }
                    else if (state.Offer.Kind == RunRewardKind.CardPick)
                    {
                        var pool = lootAdmission.PickPool(start.Class);
                        Check(state.Offer.Options.Count == RunAdmission.OfferSize && state.Offer.Options.All(o => o.Title == null && o.Cards.Count == 1
                            && pool.Contains(o.Cards[0]) && !state.Deck.Contains(o.Cards[0])), "loot " + start.Class + ": a single pick of the class's loot");
                        picks++;
                    }
                    else if (state.Offer.Kind == RunRewardKind.LootPick)
                    {
                        var classLoot = new HashSet<string>(loot.Buckets.Where(b => b.Class == start.Class && lootAdmission.Buckets.Contains(b.Id)).SelectMany(lootAdmission.Pool));
                        var shown = state.Offer.Options.Select(o => o.Cards.Single()).ToList();
                        Check(state.Offer.Options.Count == RunAdmission.OfferSize && state.Offer.Options.All(o => o.Title == null)
                            && shown.Distinct().Count() == shown.Count && shown.All(classLoot.Contains), "loot " + start.Class + ": a loot pick of the class's buckets");
                        lootPicks++;
                    }
                    else if (state.Offer.Kind == RunRewardKind.CardRemove)
                    {
                        var removable = lootAdmission.Removable(state.Deck);
                        Check(state.Offer.Options.Count == RunAdmission.OfferSize && state.Offer.Options.All(o => o.Title == null && o.Cards.Count == 1
                            && removable.Contains(o.Cards[0])) && state.Deck.Count > lootAdmission.MinimumDeck(start.Class),
                            "loot " + start.Class + ": a removal of a deck card above the minimum");
                        removes++;
                    }
                    // remix 8.5: a variant with the shop (--shop) opens it after the round's rewards; the walk leaves it.
                    // remix 8.7: an event is a visit of that store too, so the walk leaves it, and walking away from the thief
                    // loses the card he took (RunEngineEvents.LeaveEvent); nothing else leaving changes the deck.
                    if (state.Offer.Kind == RunRewardKind.Shop)
                    {
                        bool thief = state.Remix.Shop?.Event == RunEventIds.Thief && state.Remix.Shop.EventTarget != null;
                        int before = state.Deck.Count;
                        engine.Skip(state);
                        Check(state.Deck.Count == before - (thief ? 1 : 0),
                            "loot " + start.Class + ": leaving the shop or an event keeps the deck, but the thief keeps his card");
                        if (thief) stolen++;
                        continue;
                    }
                    int goldenBefore = state.Remix.Golden.Values.Sum();
                    engine.Choose(state, (bundles + picks + removes + lootPicks) % state.Offer.Options.Count);
                    merged += Math.Max(0, state.Remix.Golden.Values.Sum() - goldenBefore);
                }
                int deck = start.Deck.Count + Scheduled(RunRewardKind.Loot) * 3 + Scheduled(RunRewardKind.LootPick) + Scheduled(RunRewardKind.CardPick) + Scheduled(RunRewardKind.ActiveTreasure)
                    - Scheduled(RunRewardKind.CardRemove) - stolen;
                // A triple merge (remix.8) takes 2 cards out per golden copy, or 1 with a relic set's 2-copy merge. Counted as the
                // merges happen: a removal may later take the golden copy itself out (a CardRemove, counted above).
                bool deckSize = merged == 0 ? state.Deck.Count == deck : state.Deck.Count <= deck - merged && state.Deck.Count >= deck - 2 * merged;
                Check(state.Status == RunStatus.Won && bosses == loot.Rounds.Count && bundles == Scheduled(RunRewardKind.Loot)
                    && picks == Scheduled(RunRewardKind.CardPick) && lootPicks == Scheduled(RunRewardKind.LootPick) && removes == Scheduled(RunRewardKind.CardRemove) && deckSize && state.Passives.Count == Scheduled(RunRewardKind.PassiveTreasure),
                    "loot " + start.Class + ": a whole run (" + state.Status + ", " + bosses + " bosses, deck " + state.Deck.Count + " of " + deck + ")");
            }
        if (!lootAdmission.IsReady && lootAdmission.Bosses.Count > 0)
        {
            var dev = new RunEngine(lootAdmission, allowIncomplete: true);
            RunState devRun = dev.Start("MAGE", "HERO_08", 1);
            for (int round = 1; round <= 3; round++)
            {
                Check(lootAdmission.Bosses.Contains(devRun.NextBoss) && devRun.Round == round, "dev run round " + round + ": an admitted boss");
                dev.ResolveFight(devRun, RunFightResult.Won);
                while (devRun.Offer != null) dev.Choose(devRun, 0);
            }
            Check(devRun.Status == RunStatus.Active && devRun.BossesDefeated == 3, "an incomplete run keeps going in developer builds");
        }

        RunDefinition gil = RunDefinition.Parse(Read("data", "runs", "gil-v1.json"));
        Check(gil.Client.Adventure == 423 && gil.Client.Scenario == 2706 && gil.Client.ServerKey == 31 && gil.Client.ClientKey == 43
            && gil.Client.Board == 64 && gil.Client.BossCardBack == 131
            && gil.Client.AllWings().SequenceEqual(new[] { 1646, 1647, 1648, 1649, 1650 }), "gil: client ids and wings");
        Check(gil.BaseHealth == 10 && gil.HealthPerWin == 5 && gil.Rounds.Count == 8 && gil.Round(8).BossStartingMana == 2,
            "gil: Monster Hunt starts at 10 Health (+5/win) for 8 rounds");
        Check(gil.Classes.Count == 4 && gil.ClassStart("WARRIOR").Hero == "GILA_600h"
            && gil.ClassStart("WARRIOR").StartingBoard.SequenceEqual(new[] { "GILA_601" })
            && gil.Classes.All(c => c.Deck.Count == 10 && c.Hero != null), "gil: 4 Monster Hunt guest heroes");
        Check(gil.Bosses.Count == 46 && gil.Buckets.Count == 44 && gil.LockedTreasures.Count == 9,
            "gil: 46 bosses, 44 buckets, and 9 locked boss-drop treasures");
        Check(gil.Boss("face-collector").MirrorsPlayerDeck
            && gil.Boss("captain-shivers").StartingWeapon == "LOOT_542"
            && gil.Boss("the-scarecrow").StartingWeapon == "GILA_BOSS_33t",
            "gil: Face Collector mirror deck plus Shivers and Scarecrow starting weapons");
        Check(gil.BonusChallenge != null && gil.BonusChallenge.Scenario == 2821 && gil.BonusChallenge.Wing == 1650
            && gil.BonusChallenge.BossHero == "GILA_BOSS_61h" && gil.BonusChallenge.BossHealth == 100
            && gil.BonusChallenge.PlayerStartingHealth == 30 && gil.BonusChallenge.PlayerHand.Count == 3,
            "gil: Hagatha bonus challenge configured");
        Check(gil.CardBackRewards.Count == 1 && gil.CardBackRewards[0].When == "bonusChallenge" && gil.CardBackRewards[0].CardBack == 131
            && !gil.IsBonusUnlocked(cls => cls == "WARRIOR" ? 0 : 1) && gil.IsBonusUnlocked(cls => 1)
            && !gil.EarnedCardBacks(cls => 1).Any() && gil.EarnedBonusCardBacks(true).SequenceEqual(new[] { 131 }),
            "gil: card back 131 is granted by winning the Hagatha bonus challenge");
        RunAdmission gilAdmission = RunAdmission.Evaluate(gil, Playable, Labelled, RunClassCards.ClassCards);
        Check(gil.RequiresFullAdmission && gilAdmission.IsReady && gilAdmission.Blocked.Count == 0,
            "gil: the shipped cards and labels satisfy full admission");
        foreach (string missing in new[] { gil.Bosses[0].Hero, gil.Buckets[0].Title, gil.PassiveTreasures[0], gil.ActiveTreasures[0],
            "GILA_BOSS_52h2", "GILA_BOSS_52p2", "OG_047", "KAR_710" })
            Check(!RunAdmission.Evaluate(gil, id => id != missing, id => id != missing).IsReady,
                "gil: full admission requires " + missing);
        var noBosses = RunAdmission.Evaluate(gil, id => !gil.Bosses.Any(b => b.Hero == id), _ => true);
        var developer = new RunEngine(noBosses, allowIncomplete: true);
        Check(developer.PreviewFirstBoss(1) == null, "gil: the developer lobby can project a run without a preview boss");
        Throws<InvalidOperationException>(() => developer.Start("MAGE", null, 1), "gil: play still fails without an eligible boss");
        MonsterHuntRoundOne(gilAdmission);
        MonsterHuntRoundsTwoAndThree(gilAdmission);
        MonsterHuntCampaign(gilAdmission);
        return definitions;
    }

    private static void MonsterHuntRoundOne(RunAdmission admission)
    {
        var gil = admission.Definition;
        var engine = new RunEngine(admission);
        string[] bosses = { "a-mangy-wolf", "gobbles", "rottooth" };
        Check(bosses.All(admission.Bosses.Contains), "gil: all three shared Round 1 bosses are admitted");
        foreach (var hunter in gil.Classes)
        {
            foreach (string boss in bosses)
            {
                int seed = Enumerable.Range(0, 100).First(value => engine.PreviewFirstBoss(value, hunter.Class) == boss);
                var run = engine.Start(hunter.Class, null, seed);
                var encounter = engine.NextEncounter(run);
                var spec = encounter.ToSpec(gil);
                Check(encounter.Boss.Id == boss && spec.PlayerHero == hunter.Hero && spec.PlayerDeck.SequenceEqual(hunter.Deck)
                    && spec.PlayerStartingHealth == 10 && spec.MissionId == 2706 && spec.BoardId == 64 && spec.NpcCardBack == 131
                    && spec.NpcDeck.SequenceEqual(gil.Boss(boss).Deck) &&
                    (spec.PlayerBoard ?? Array.Empty<string>()).SequenceEqual(hunter.StartingBoard),
                    "gil: Round 1 preview matches the native encounter for " + hunter.Class + " vs " + boss);
                engine.ResolveFight(run, RunFightResult.Won);
                Check(run.BossesDefeated == 1 && run.Offer.Kind == RunRewardKind.PassiveTreasure &&
                    run.Offer.Options.Count == 3 && run.Offer.Options.All(option =>
                        gil.PassiveTreasuresFor(hunter.Class).Contains(option.Cards.Single())),
                    "gil: a Round 1 win offers three eligible passive treasures");
                engine.Choose(run, 0);
                Check(run.Passives.Count == 1 && run.Offer.Kind == RunRewardKind.Loot && run.Offer.Options.Count == 3,
                    "gil: the first passive is saved and followed by a loot offer");
                engine.Choose(run, 0);
                int expectedHealth = run.Passives.Any(gil.DoubleStartingHealth.Contains) ? 30 : 15;
                Check(run.Offer == null && run.Round == 2 && run.Deck.Count == 13 && engine.FightStartHealth(run) == expectedHealth,
                    "gil: choosing the first bundle completes the reward sequence");
            }
        }
    }

    private static void MonsterHuntRoundsTwoAndThree(RunAdmission admission)
    {
        var gil = admission.Definition;
        var engine = new RunEngine(admission, allowIncomplete: true);
        var band = gil.Bosses.Where(boss => boss.Rounds.Contains(2) || boss.Rounds.Contains(3)).ToArray();
        Check(band.Length == 12 && band.All(boss => admission.Bosses.Contains(boss.Id)),
            "gil: all twelve Rounds 2–3 bosses and their complete decks are admitted");
        var drops = band.Where(boss => boss.TreasureDrop != null).Select(boss => boss.TreasureDrop).ToHashSet();
        Check(drops.Count == 4 && drops.All(gil.LockedTreasures.Contains), "gil: four signature rewards start locked");

        foreach (var hunter in gil.Classes)
        {
            foreach (var boss in band)
            {
                foreach (int round in boss.Rounds.Where(round => round == 2 || round == 3))
                {
                    var run = Enumerable.Range(0, 256).Select(seed => Reach(hunter.Class, round, seed))
                        .First(state => state.NextBoss == boss.Id);
                    var encounter = engine.NextEncounter(run).ToSpec(gil);
                    int baseHealth = 10 + 5 * (round - 1);
                    Check(encounter.NpcHero == boss.Hero && encounter.NpcDeck.SequenceEqual(boss.Deck)
                        && encounter.PlayerStartingHealth == baseHealth
                        && engine.FightStartHealth(run) == (baseHealth << run.Passives.Count(gil.DoubleStartingHealth.Contains)),
                        $"gil: {hunter.Class} fights {boss.Id} with its authored deck in Round {round}");
                }
            }
        }

        var observed = new HashSet<string>();
        foreach (int seed in Enumerable.Range(0, 512))
        {
            var run = Reach("MAGE", 3, seed);
            var boss = gil.Boss(run.NextBoss);
            Check(!run.UnlockedTreasures.Any(drops.Contains), "gil: none of the four rewards can unlock before Round 3");
            engine.ResolveFight(run, RunFightResult.Won);
            Check(run.Round == 4 && gil.Boss(run.NextBoss).Rounds.Contains(4)
                && run.Offer.Kind == RunRewardKind.ActiveTreasure && run.Offer.Options.Count == 3,
                "gil: Round 3 victory transitions to the active reward and the admitted Round 4 boss");
            Check(run.UnlockedTreasures.Where(drops.Contains).SequenceEqual(
                boss.TreasureDrop == null ? Array.Empty<string>() : new[] { boss.TreasureDrop }),
                "gil: a signature reward unlocks only for defeating its owner");
            var signature = run.Offer.Options.Select(option => option.Cards.Single()).Where(drops.Contains).ToArray();
            Check(signature.All(run.UnlockedTreasures.Contains), "gil: other bosses' signature cards cannot appear in the offer");
            foreach (var reward in signature) observed.Add(reward);
            engine.Choose(run, 0);
            Check(run.Offer.Kind == RunRewardKind.Loot && run.Deck.Count == 17, "gil: Round 3 active pick precedes its loot");
            engine.Choose(run, 0);
            Check(run.Offer == null && run.Deck.Count == 20 && engine.NextEncounter(run).Boss.Rounds.Contains(4),
                "gil: both Round 3 offers settle before the Round 4 fight");
            if (observed.SetEquals(drops)) break;
        }
        Check(observed.SetEquals(drops), "gil: every unlocked signature reward can appear in the next active offer");

        RunState Reach(string hunter, int round, int seed)
        {
            var run = engine.Start(hunter, null, seed);
            while (run.Round < round)
            {
                engine.ResolveFight(run, RunFightResult.Won);
                while (run.Offer != null) engine.Choose(run, 0);
            }
            return run;
        }
    }

    private static void MonsterHuntCampaign(RunAdmission admission)
    {
        var gil = admission.Definition;
        var engine = new RunEngine(admission);
        var regular = gil.Bosses.Where(boss => boss.Rounds.Any(round => round <= 7)).ToArray();
        Check(regular.Length == 42 && regular.All(boss => admission.Bosses.Contains(boss.Id)),
            "gil: all 42 regular bosses have complete playable decks");
        Check(admission.Bosses.Count == 46 && admission.BonusChallengeAdmitted,
            "gil: all four Nemeses and the Hagatha challenge are admitted");
        var seen = new HashSet<string>();
        var drops = regular.Where(boss => boss.TreasureDrop != null).Select(boss => boss.TreasureDrop).ToHashSet();
        var offeredDrops = new HashSet<string>();
        var offeredBuckets = new HashSet<string>();
        var bucketByTitle = gil.Buckets.ToDictionary(bucket => bucket.Title);
        foreach (var hunter in gil.Classes)
        {
            foreach (int seed in Enumerable.Range(0, 512))
            {
                var run = engine.Start(hunter.Class, null, seed);
                for (int round = 1; round <= 7; round++)
                {
                    var fight = engine.NextEncounter(run);
                    var spec = fight.ToSpec(gil);
                    Check(fight.Boss.Rounds.Contains(round) && fight.Boss.MatchesClass(hunter.Class)
                        && spec.PlayerBossesDefeated == round - 1, "gil: the developer run respects regular boss eligibility");
                    if (fight.Boss.MirrorsPlayerDeck)
                        Check(spec.NpcDeck.SequenceEqual(run.Deck), "gil: Face Collector mirrors the current deck, including reward picks");
                    if (fight.Boss.Id == "the-scarecrow")
                        Check(spec.NpcStartingWeapon == "GILA_BOSS_33t", "gil: The Scarecrow begins with Scythe equipped");
                    seen.Add(fight.Boss.Id);
                    engine.ResolveFight(run, RunFightResult.Won);
                    if (fight.Boss.TreasureDrop != null)
                        Check(run.UnlockedTreasures.Contains(fight.Boss.TreasureDrop), "gil: beating a signature boss unlocks its treasure");
                    while (run.Offer != null)
                    {
                        Check(run.Offer.Options.Count == 3, "gil: every reward offers three options");
                        if (run.Offer.Kind == RunRewardKind.Loot)
                        {
                            Check(run.Offer.Options.Select(option => option.Title).Distinct().Count() == 3,
                                "gil: a loot offer shows three distinct buckets");
                            foreach (var option in run.Offer.Options)
                            {
                                var bucket = bucketByTitle[option.Title];
                                Check(bucket.Class == hunter.Class && admission.Buckets.Contains(bucket.Id) &&
                                    option.Cards.Count == 3 && option.Cards.All(bucket.Cards.Contains),
                                    "gil: loot contains three cards from the hunter's authored bucket");
                                offeredBuckets.Add(bucket.Id);
                            }
                        }
                        else if (run.Offer.Kind == RunRewardKind.PassiveTreasure)
                            Check(run.Offer.Options.All(o => gil.PassiveTreasuresFor(hunter.Class).Contains(o.Cards.Single()) &&
                                !run.Passives.Contains(o.Cards.Single())), "gil: passive offers are class eligible and unowned");
                        if (run.Offer.Kind == RunRewardKind.ActiveTreasure)
                            foreach (string id in run.Offer.Options.Select(option => option.Cards.Single()))
                            {
                                Check(gil.ActiveTreasuresFor(hunter.Class).Contains(id) && !run.Deck.Contains(id),
                                    "gil: active offers are class eligible and unowned");
                                if (drops.Contains(id))
                                {
                                    Check(run.UnlockedTreasures.Contains(id), "gil: a boss's signature treasure cannot be offered before unlock");
                                    offeredDrops.Add(id);
                                }
                            }
                        engine.Choose(run, 0);
                    }
                }
                var finale = gil.Boss(run.NextBoss);
                Check(run.Status == RunStatus.Active && run.Round == 8 && run.BossesDefeated == 7
                    && finale.Rounds.SequenceEqual(new[] { 8 }) && finale.MatchesClass(hunter.Class),
                    "gil: seven accounted wins reach the correct hunter-specific Round 8 preview");
                var finalFight = engine.NextEncounter(run);
                Check(finalFight.Boss == finale && (finale.Id != "captain-shivers"
                    || finalFight.ToSpec(gil).NpcStartingWeapon == "LOOT_542"),
                    "gil: the selected Nemesis starts with its authored loadout");
                engine.ResolveFight(run, RunFightResult.Won);
                Check(run.Status == RunStatus.Won && run.BossesDefeated == 8 && run.Offer == null,
                    "gil: defeating the Nemesis completes the eight-boss run");
            }
        }
        Check(seen.SetEquals(regular.Select(boss => boss.Id)), "gil: deterministic trajectories visit all 42 regular bosses");
        Check(offeredBuckets.SetEquals(gil.Buckets.Select(bucket => bucket.Id)), "gil: deterministic trajectories offer all 44 loot buckets");
        Check(offeredDrops.SetEquals(drops), "gil: unlocked signatures missing from offers: " + string.Join(", ", drops.Except(offeredDrops)));
    }

    private static string Describe(RunState s) =>
        string.Join("|", s.Status, s.Step, s.Round, s.NextBoss, s.LostTo, string.Join(",", s.Deck), string.Join(",", s.Passives),
            string.Join(",", s.BossesFought), string.Join(",", s.PendingRewards), string.Join(",", s.ChosenBuckets),
            s.Offer == null ? "-" : s.Offer.Kind + ":" + string.Join(";", s.Offer.Options.Select(o => o.BucketId + "/" + o.Title + "=" + string.Join(",", o.Cards))));

    private static void DungeonRunDraft(RunDefinition loot)
    {
        const string cthun = "OG_280", potion = "LOOTA_800";
        var engine = new RunEngine(RunAdmission.Evaluate(loot, Playable, Labelled, RunClassCards.ClassCards));
        var cults = loot.Buckets.Where(b => b.GuaranteedCard != null).ToList();
        Check(cults.Select(b => b.Class).SequenceEqual(new[] { "DRUID", "PRIEST", "ROGUE", "WARLOCK" })
            && cults.All(b => b.GuaranteedCard == cthun && b.ChosenWeight == 5 && engine.Admission.Buckets.Contains(b.Id)),
            "only the four Cult buckets guarantee C'Thun and get a post-pick weight");

        void WinToLoot(RunState state)
        {
            engine.ResolveFight(state, RunFightResult.Won);
            while (state.Offer.Kind != RunRewardKind.Loot) engine.Choose(state, 0);
            Check(state.Offer.Options.Select(o => o.BucketId).Distinct().Count() == 3, "three different bucket options");
        }

        foreach (RunBucket cult in cults)
        {
            bool sawAfterPassing = false, tookCult = false;
            for (long seed = 0; seed < 100; seed++)
            {
                var state = engine.Start(cult.Class, "HERO_08", seed);
                WinToLoot(state);
                int pick = state.Offer.Options.FindIndex(o => o.BucketId == cult.Id);
                if (pick < 0) continue;
                var cards = state.Offer.Options[pick].Cards;
                Check(cards.Count == 3 && cards.Count(id => id == cthun) == 1, cult.Id + " shows exactly one guaranteed C'Thun");
                var picked = state.Clone();
                engine.Choose(picked, pick);
                Check(picked.ChosenBuckets.Contains(cult.Id) && picked.Deck.Contains(cthun), "taking Cult commits the weight and cards");
                tookCult = true;
                engine.Choose(state, (pick + 1) % 3);
                Check(!state.ChosenBuckets.Contains(cult.Id) && !state.Deck.Contains(cthun), "passing Cult does not commit its weight or cards");
                WinToLoot(state);
                var offeredAgain = state.Offer.Options.Find(o => o.BucketId == cult.Id);
                if (offeredAgain == null) continue;
                Check(offeredAgain.Cards.Count(id => id == cthun) == 1, "passing Cult leaves the C'Thun guarantee in place");
                sawAfterPassing = true;
            }
            Check(tookCult && sawAfterPassing, "the seed sample exercises an initial and a declined Cult offer for " + cult.Class);
        }

        RunBucket druidCult = cults[0];
        RunState sample = engine.Start(druidCult.Class, "HERO_06", 42);
        sample.Deck.Add(cthun); // Own C'Thun, e.g. via a fight addition, without having taken Cult.
        int baseline = 0, boosted = 0;
        bool sawAnother = false, sawWithout = false;
        for (long seed = 0; seed < 2000; seed++)
        {
            var before = sample.Clone();
            before.Seed = seed;
            var after = before.Clone();
            after.ChosenBuckets.Add(druidCult.Id);
            WinToLoot(before);
            WinToLoot(after);
            if (before.Offer.Options.Any(o => o.BucketId == druidCult.Id)) baseline++;
            var weighted = after.Offer.Options.Find(o => o.BucketId == druidCult.Id);
            if (weighted == null) continue;
            boosted++;
            sawAnother |= weighted.Cards.Contains(cthun);
            sawWithout |= !weighted.Cards.Contains(cthun);
        }
        Check(baseline >= 440 && baseline <= 560 && boosted >= 540 && boosted <= 660 && boosted > baseline + 40,
            "Cult weight is modest and only choice-driven (" + baseline + " then " + boosted + " in 2000 seeds)");
        Check(sawAnother && sawWithout, "later Cult offers can naturally contain another C'Thun");

        RunState twoPotions = null;
        for (long seed = 0; seed < 200 && twoPotions == null; seed++)
        {
            var run = engine.Start("MAGE", "HERO_08", seed);
            while (run.Round < 8)
            {
                engine.ResolveFight(run, RunFightResult.Won);
                if (run.Offer.Kind == RunRewardKind.PassiveTreasure)
                {
                    var options = run.Offer.Options.Select(o => o.Cards.Single()).ToList();
                    Check(options.Count == 3 && options.Distinct().Count() == 3, "passive screens have three distinct treasures");
                    int pick = options.IndexOf(potion);
                    if (pick < 0) break;
                    engine.Choose(run, pick);
                }
                while (run.Offer != null) engine.Choose(run, 0);
            }
            if (run.Round == 8) twoPotions = run;
        }
        Check(twoPotions != null && twoPotions.Passives.SequenceEqual(new[] { potion, potion }), "Potion can be taken from both passive offers");
        RunEncounter encounter = engine.NextEncounter(twoPotions);
        var display = RunSaveData.Project(loot, twoPotions, null, engine.FightStartHealth(twoPotions),
            id => Find(id).AssetId, cls => (int)Enum.Parse(typeof(CardClass), cls), id => Find(id)[GameTag.HEALTH]);
        Check(encounter.PlayerHealth == 50 && encounter.Passives.SequenceEqual(new[] { potion, potion })
            && display[RunSaveData.HeroHealth].Single() == 200
            && display[RunSaveData.DeckCardList].Count(id => id == Find(potion).AssetId) == 2,
            "both Potions reach the final fight loadout and are projected with 200 Health");
    }

    // Plays a whole run, always winning and taking the given option; returns the state after each transition.
    private static List<string> PlayToWin(RunEngine engine, long seed, int pick)
    {
        var trace = new List<string>();
        RunState state = engine.Start("MAGE", "HERO_08", seed);
        trace.Add(Describe(state));
        while (state.Status == RunStatus.Active)
        {
            if (state.Offer != null) engine.Choose(state, Math.Min(pick, state.Offer.Options.Count - 1));
            else engine.ResolveFight(state, RunFightResult.Won);
            trace.Add(Describe(state));
        }
        return trace;
    }

    private static void FixtureRules()
    {
        RunDefinition definition = RunDefinition.Parse(Read("fixtures", "complete-run.json"));
        RunAdmission admission = RunAdmission.Evaluate(definition, Playable, Labelled);
        Check(admission.IsReady, "fixture is ready: " + string.Join("; ", admission.Report()));
        var engine = new RunEngine(admission);

        // "Add it to your Dungeon Deck": cards a won fight added join the run deck; a tie keeps the deck as it was.
        RunState added = engine.Start("MAGE", "HERO_08", 7);
        int deckBefore = added.Deck.Count;
        engine.ResolveFight(added, RunFightResult.Tied, new[] { "CS2_120" });
        Check(added.Deck.Count == deckBefore, "a tied fight adds nothing to the run deck");
        engine.ResolveFight(added, RunFightResult.Won, new[] { "CS2_120", "CS2_182", "unknown-run-deck-addition" });
        Check(!added.Deck.Contains("unknown-run-deck-addition"), "unadmitted fight-generated cards do not persist");
        Check(added.Deck.Count == deckBefore + 2 && added.Deck.Skip(deckBefore).SequenceEqual(new[] { "CS2_120", "CS2_182" }),
            "a won fight's Dungeon Deck additions join the run deck");

        // A whole won run: health, boss rounds, final-boss mana, hero power upgrade, the reward schedule, deck growth.
        RunState state = engine.Start("MAGE", "HERO_08", 42);
        Check(state.Deck.SequenceEqual(definition.ClassStart("MAGE").Deck), "a run starts with the class start deck");
        var offered = new List<string>();
        for (int round = 1; round <= 8; round++)
        {
            RunEncounter encounter = engine.NextEncounter(state);
            Check(encounter.Round == round && encounter.PlayerHealth == 15 + 5 * (round - 1), "round " + round + ": player health " + encounter.PlayerHealth);
            Check(encounter.Boss.Rounds.Contains(round), "round " + round + ": the boss belongs to the round");
            Check(encounter.BossStartingMana == (round == 8 ? 2 : 0), "round " + round + ": boss starting mana");
            EncounterSpec spec = encounter.ToSpec(definition);
            Check(spec.WithholdAssemble, "round " + round + ": a run fight generates no Assemble card");
            Check(spec.PlayerHero == "HERO_08" &&spec.PlayerDeck.SequenceEqual(state.Deck) && spec.PlayerStartingHealth == encounter.PlayerHealth
                && (spec.PlayerLoadout ?? new string[0]).SequenceEqual(state.Passives) && spec.NpcHero == encounter.Boss.Hero
                && spec.NpcDeck.SequenceEqual(encounter.Boss.Deck) && spec.NpcStartingMana == encounter.BossStartingMana
                && spec.NpcStartingHealth == 0
                && !spec.NpcCoin && spec.FirstPlayer == 1 && spec.MissionId == 2663 && spec.BoardId == 61,
                "round " + round + ": the fight is staged from the run (deck, Health, passives, boss, fight rules, mission, board)");
            Check((spec.NpcBoard ?? new string[0]).SequenceEqual(encounter.Boss.Board)
                && (spec.PlayerHand ?? new string[0]).SequenceEqual(encounter.Boss.PlayerHand)
                && (round != 8 || spec.PlayerHand?.SequenceEqual(new[] { "CS2_024" }) == true),
                "round " + round + ": the boss's starting board and the player's starting hand come from the boss");
            engine.ResolveFight(state, RunFightResult.Won);
            var kinds = new List<string>();
            while (state.Offer != null)
            {
                RunOffer offer = state.Offer;
                kinds.Add(offer.Kind.ToString());
                Check(offer.Options.Count == RunAdmission.OfferSize, "round " + round + ": an offer shows three options");
                if (offer.Kind == RunRewardKind.Loot)
                {
                    Check(offer.Options.Select(o => o.Title).Distinct().Count() == 3, "loot: three different buckets");
                    foreach (RunOption option in offer.Options)
                    {
                        RunBucket bucket = definition.Buckets.Single(b => b.Title == option.Title);
                        Check(bucket.Class == "MAGE" && option.Cards.Count == 3 && option.Cards.All(admission.Pool(bucket).Contains),
                            "loot: a bundle is three cards of one class bucket");
                    }
                }
                else
                {
                    Check(offer.Options.All(o => o.Title == null && o.Cards.Count == 1), "treasure: one card, no title");
                    Check(offer.Options.Select(o => o.Cards[0]).Distinct().Count() == 3, "treasure: three different treasures");
                    var owned = offer.Kind == RunRewardKind.PassiveTreasure ? state.Passives : state.Deck;
                    Check(offer.Options.All(o => !owned.Contains(o.Cards[0])), "treasure: never one the run already has");
                }
                Throws<InvalidOperationException>(() => engine.ResolveFight(state, RunFightResult.Won), "no fight while a reward is offered");
                Throws<InvalidOperationException>(() => engine.NextEncounter(state), "no encounter while a reward is offered");
                Throws<ArgumentOutOfRangeException>(() => engine.Choose(state, 3), "a choice outside the three options");
                engine.Choose(state, 0);
            }
            offered.Add(round + ":" + string.Join(",", kinds));
        }
        Check(string.Join(" ", offered) == "1:PassiveTreasure,Loot 2:Loot 3:ActiveTreasure,Loot 4:Loot 5:PassiveTreasure,Loot 6:Loot 7:ActiveTreasure,Loot 8:",
            "the reward schedule follows the rounds: " + string.Join(" ", offered));
        Check(state.Status == RunStatus.Won && state.NextBoss == null && state.BossesDefeated == 8, "eight wins win the run");
        Check(state.Deck.Count == 10 + 7 * 3 + 2 && state.Passives.Count == 2, "the deck grew by 7 bundles and 2 treasures: " + state.Deck.Count);
        Check(state.BossesFought.Distinct().Count() == 8, "no boss is fought twice in a won run");
        Throws<InvalidOperationException>(() => engine.ResolveFight(state, RunFightResult.Won), "a finished run takes no fight");
        Throws<InvalidOperationException>(() => engine.Choose(state, 0), "a finished run takes no choice");
        engine.MarkRunEndSeen(state);
        Check(state.RunEndSeen, "the run-end screen is remembered");

        // Same seed and choices: the same run; another seed: another run.
        Check(PlayToWin(engine, 7, 1).SequenceEqual(PlayToWin(engine, 7, 1)), "a run replays exactly from its seed");
        Check(!PlayToWin(engine, 7, 1).SequenceEqual(PlayToWin(engine, 8, 1)), "another seed gives another run");
        Check(PlayToWin(engine, 7, 0).Last() != PlayToWin(engine, 7, 2).Last(), "choices change the run");

        // Forms of one boss (a family) never meet in one run, and both forms do get fought across runs.
        var seenForms = new HashSet<string>();
        for (long seed = 1; seed <= 40; seed++)
        {
            RunState run = engine.Start("MAGE", "HERO_08", seed);
            while (run.Status == RunStatus.Active)
            {
                if (run.Offer != null) engine.Choose(run, 0); else engine.ResolveFight(run, RunFightResult.Won);
            }
            var families = run.BossesFought.Select(id => definition.Boss(id).Family).ToList();
            Check(families.Distinct().Count() == families.Count, "seed " + seed + ": one boss per family: " + string.Join(",", run.BossesFought));
            seenForms.UnionWith(run.BossesFought.Where(id => definition.Boss(id).Family == "priest"));
        }
        Check(seenForms.SetEquals(new[] { "priest-a", "priest-b" }), "both forms of the priest family appear across runs");

        // A loss ends the run on that boss.
        RunState lost = engine.Start("WARRIOR", "HERO_01", 3);
        string boss = lost.NextBoss;
        engine.ResolveFight(lost, RunFightResult.Lost);
        Check(lost.Status == RunStatus.Lost && lost.LostTo == boss && lost.NextBoss == null && lost.Offer == null, "a loss ends the run");
        Throws<InvalidOperationException>(() => engine.NextEncounter(lost), "a lost run has no next fight");
        Throws<InvalidOperationException>(() => engine.MarkRunEndSeen(engine.Start("MAGE", "HERO_08", 3)), "an active run has no run-end screen");

        // A tie faces another boss of the same round; an interrupted fight faces the same boss again, drawing nothing.
        RunState tied = engine.Start("MAGE", "HERO_08", 5);
        string first = tied.NextBoss;
        engine.ResolveFight(tied, RunFightResult.Tied);
        Check(tied.Round == 1 && tied.NextBoss != first && definition.Boss(tied.NextBoss).Rounds.Contains(1)
            && engine.NextEncounter(tied).PlayerHealth == 15, "a tie replays round 1 against its other boss");
        engine.ResolveFight(tied, RunFightResult.Tied);
        Check(tied.Round == 1 && tied.NextBoss == first, "a second tie, every round-1 boss fought: back to the first");
        string before = Describe(tied);
        engine.ResolveFight(tied, RunFightResult.Interrupted);
        Check(Describe(tied) == before, "an interrupted fight changes nothing: same boss, same health, same deck");

        RunState retired = engine.Start("MAGE", "HERO_08", 9);
        engine.Retire(retired);
        Check(retired.Status == RunStatus.Retired && retired.NextBoss == null, "a retired run is over");
        RunState copy = state.Clone();
        Check(Describe(copy) == Describe(state) && !ReferenceEquals(copy.Deck, state.Deck), "Clone copies every list");

        Throws<ArgumentException>(() => engine.Start("PRIEST", "HERO_09", 1), "a class the run does not offer");
        Throws<ArgumentNullException>(() => engine.ResolveFight(null, RunFightResult.Won), "no state");
        var otherVersion = engine.Start("MAGE", "HERO_08", 1);
        otherVersion.DefinitionVersion = 2;
        Throws<InvalidOperationException>(() => engine.ResolveFight(otherVersion, RunFightResult.Won), "a run saved by another definition version");
    }

    // The run as the client's Dungeon Crawl display reads it, and the client's writes as run operations.
    private static void SaveDataProjection()
    {
        RunDefinition definition = RunDefinition.Parse(Read("fixtures", "complete-run.json"));
        var engine = new RunEngine(RunAdmission.Evaluate(definition, Playable, Labelled));
        int Dbf(string id) => EngineCards.FromId(id).AssetId;
        int ClassId(string cls) => (int)Enum.Parse(typeof(CardClass), cls);
        int Health(string id) => EngineCards.FromId(id)[GameTag.HEALTH];
        IReadOnlyDictionary<int, long[]> Project(RunState state, params RunClassWinCount[] wins) =>
            RunSaveData.Project(definition, state, wins, state == null ? 0 : engine.PlayerHealth(state), Dbf, ClassId, Health);
        long One(IReadOnlyDictionary<int, long[]> values, int subkey) => values[subkey].Single();

        var none = Project(null, new RunClassWinCount { Class = "MAGE", Bosses = 8, Runs = 1 });
        Check(One(none, RunSaveData.IsRunActive) == 0 && One(none, RunSaveData.ChosenLoot) == 0 && none[RunSaveData.DeckCardList].Length == 0
            && One(none, 98) == 8 && One(none, 99) == 1 && none[84].Length == 0, "no run: inactive, empty deck, the class crowns");
        Check(RunSaveData.Owned().All(none.ContainsKey), "every owned subkey is sent, empty when unused (so stale values clear)");

        // Pre-run Round 1 boss preview: matches Start(cls, hero, seed).NextBoss and fills NextBossFight + NextBossHealth.
        for (long seed = 1; seed <= 12; seed++)
            Check(engine.PreviewFirstBoss(seed) == engine.Start("MAGE", "HERO_08", seed).NextBoss,
                "PreviewFirstBoss matches the Round 1 boss Start rolls for the same seed");
        string previewId = engine.PreviewFirstBoss(42);
        RunBoss previewBoss = definition.Boss(previewId);
        var knight = RunSaveData.Project(definition, null, new[] { new RunClassWinCount { Class = "DEATHKNIGHT", Bosses = 8, Runs = 1 } }, 0, Dbf, ClassId, Health);
        Check(knight[RunSaveData.DeathKnightWins[0]].Single() == 8 && knight[RunSaveData.DeathKnightWins[1]].Single() == 1
            && RunSaveData.ClassWinSubkeys.Count == 11 && RunSaveData.ClassWinSubkeys.Values.SelectMany(k => k).Distinct().Count() == 22,
            "a Death Knight's wins reach the client under subkeys of their own");
        Check(string.Join(" ", new[] { 0, 1, 4, 5, 9, 10, 24, 25, 49, 50, 999 }.Select(w => RunCrowns.Of(w)))
            == "None Wood Wood Bronze Bronze Silver Silver Gold Gold Diamond Diamond" && !RunCrowns.Repaints(RunCrown.Gold)
            && new[] { RunCrown.Wood, RunCrown.Bronze, RunCrown.Silver, RunCrown.Diamond }.All(c => RunCrowns.Repaints(c)
                && RunCrowns.Paint(c, 0.9, 184, 100).Sum() > RunCrowns.Paint(c, 0.1, 184, 100).Sum()),
            "the crown goes wood 1, bronze 5, silver 10, gold 25, diamond 50, and keeps the native light and shade");
        var preview = RunSaveData.Project(definition, null, null, 0, Dbf, ClassId, Health, previewId);
        Check(One(preview, RunSaveData.IsRunActive) == 0 && One(preview, RunSaveData.IsRunRetired) == 0
            && One(preview, RunSaveData.NextBossFight) == Dbf(previewBoss.Hero) && One(preview, RunSaveData.NextBossHealth) == Health(previewBoss.Hero),
            "no run with preview: inactive, shows the upcoming Round 1 boss and its Health");

        RunState retired = engine.Start("WARRIOR", "HERO_01", 44);
        engine.Retire(retired);
        var afterRetire = RunSaveData.Project(definition, retired, null, 0, Dbf, ClassId, Health, previewId);
        Check(One(afterRetire, RunSaveData.IsRunActive) == 0 && One(afterRetire, RunSaveData.IsRunRetired) == 0
            && One(afterRetire, RunSaveData.NextBossFight) == Dbf(previewBoss.Hero) && One(afterRetire, RunSaveData.NextBossHealth) == Health(previewBoss.Hero),
            "retired run: starts over immediately with the next run's Round 1 boss preview");

        RunState run = engine.Start("MAGE", "HERO_08", 42);
        var start = Project(run);
        RunBoss boss = definition.Boss(run.NextBoss);
        Check(One(start, RunSaveData.IsRunActive) == 1 && One(start, RunSaveData.DeckClass) == (int)CardClass.MAGE
            && One(start, RunSaveData.HeroCardDbId) == Dbf("HERO_08") && One(start, RunSaveData.ScenarioId) == 2663,
            "an active run: class, hero and mission");
        Check(start[RunSaveData.DeckCardList].SequenceEqual(run.Deck.Select(id => (long)Dbf(id))) && One(start, RunSaveData.HeroHealth) == 15,
            "the run deck and the player's Health");
        Check(One(start, RunSaveData.NextBossFight) == Dbf(boss.Hero) && One(start, RunSaveData.NextBossHealth) == Health(boss.Hero)
            && start[RunSaveData.LootOptionA].Length == 0 && start[RunSaveData.TreasureOption].Length == 0, "the next boss, no offer");

        engine.ResolveFight(run, RunFightResult.Won);
        var treasure = Project(run);
        Check(treasure[RunSaveData.TreasureOption].Length == 3 && One(treasure, RunSaveData.NextBossFight) == Dbf(definition.Boss(run.NextBoss).Hero)
            && treasure[RunSaveData.BossesDefeated].Single() == Dbf(boss.Hero) && One(treasure, RunSaveData.HeroHealth) == 20,
            "after a win: the treasure offer with the next boss already chosen, the defeated boss, more Health");
        engine.Choose(run, 0);
        var loot = Project(run);
        Check(run.Passives.Count == 1 && loot[RunSaveData.DeckCardList].SequenceEqual(run.Deck.Concat(run.Passives).Select(id => (long)Dbf(id))),
            "the deck list shows the chosen passive treasure with the cards");
        RunOption first = run.Offer.Options[0];
        Check(loot[RunSaveData.LootOptionA].SequenceEqual(new long[] { Dbf(first.Title) }.Concat(first.Cards.Select(id => (long)Dbf(id))))
            && loot[RunSaveData.LootOptionC].Length == 4 && loot[RunSaveData.TreasureOption].Length == 0, "loot bundles: [title card, cards]");
        engine.Choose(run, 2);
        engine.ResolveFight(run, RunFightResult.Lost);
        var lost = Project(run);
        Check(One(lost, RunSaveData.IsRunActive) == 0 && One(lost, RunSaveData.BossLostTo) == Dbf(definition.Boss(run.LostTo).Hero)
            && One(lost, RunSaveData.SeenRunComplete) == 0 && One(lost, RunSaveData.HeroHealth) == 20,
            "a lost run: the boss it lost to, end screen unseen, the Health of the fight it lost");
        engine.MarkRunEndSeen(run);
        var after = Project(run);
        Check(One(after, RunSaveData.IsRunActive) == 0 && after[RunSaveData.DeckCardList].Length == 0 && after[RunSaveData.BossLostTo].Length == 0,
            "once its end screen was seen, an ended run shows as no run (the display starts over)");

        RunState won = engine.Start("WARRIOR", "HERO_01", 43);
        while (won.Status == RunStatus.Active)
        {
            if (won.Offer != null) engine.Choose(won, 0);
            else engine.ResolveFight(won, RunFightResult.Won);
        }
        Check(One(Project(won), RunSaveData.HeroHealth) == 15 + 5 * 7, "a won run's end screen shows the Health of its final fight");

        RunWrite Write(int subkey, params long[] values) => RunSaveData.Interpret(subkey, values);
        Check(Write(101, 2).Kind == RunWriteKind.ChooseLoot && Write(101, 2).Index == 1, "the client's loot choice is 1-based");
        Check(Write(102, 1).Kind == RunWriteKind.ChooseTreasure && Write(102, 1).Index == 0, "the client's treasure choice");
        Check(Write(168, 1).Kind == RunWriteKind.RunEndSeen && Write(662, 1).Kind == RunWriteKind.Retire, "run-end seen and retire");
        foreach (long badIndex in new[] { -1L, (long)int.MaxValue + 1, (long)uint.MaxValue + 2, long.MaxValue })
            Check(Write(101, badIndex).Kind == RunWriteKind.Ignore && Write(102, badIndex).Kind == RunWriteKind.Ignore,
                "loot and treasure indices outside int range are ignored");
        Check(Write(101, 0).Kind == RunWriteKind.Ignore && Write(236, 5).Kind == RunWriteKind.Ignore, "anything else is not a run operation");
    }

    // The end-of-run reward table (data/runs/rewards-v1.json, issue #27): the shipped curve itself, and the parser's
    // rejection of a table that could farm a boss-less run or drift out of order. The payout contract runs too (RunCatalog
    // checks it at load in the plugin): every shipped round has a row, and no row â€” scaled by any pace a save can carry â€”
    // pays over what a receipt can hold.
    private static void RewardTable(IReadOnlyList<RunDefinition> shipped)
    {
        RunRewardTable table = RunRewardTable.Parse(Read("data", "runs", "rewards-v1.json"));
        RunRewardTable embedded = RunRewardTable.Rewards(1);
        Check(embedded.Version == 1, "rewards: the embedded table loads as version 1");
        Check(table.MaxBosses == 8, "rewards: a row per boss 0..8");
        table.Pay(0, out int zeroGold, out int zeroDust, out int zeroPacks);
        Check(zeroGold == 0 && zeroDust == 0 && zeroPacks == 0, "rewards: a run that defeated no boss pays nothing");
        // The shipped curve: gold/dust strictly rise per boss and packs never fall.
        int gold = 0, dust = 0, packs = 0;
        (int Hero, int Pet) previousXp = (0, 0);
        int[] heroWins = { 30, 45, 60, 80, 100, 125, 150, 200 };
        int[] petWins = { 15, 25, 35, 50, 65, 80, 100, 140 };
        for (int bosses = 1; bosses <= 8; bosses++)
        {
            table.Pay(bosses, out int rowGold, out int rowDust, out int rowPacks);
            Check(rowGold > gold && rowDust > dust && rowPacks >= packs, "rewards: row " + bosses + " rises over row " + (bosses - 1));
            gold = rowGold; dust = rowDust; packs = rowPacks;
            var win = table.FightXp(bosses, RunFightResult.Won);
            var half = ((win.Hero + 1) / 2, (win.Pet + 1) / 2);
            Check(win == (heroWins[bosses - 1], petWins[bosses - 1]) && win == embedded.FightXp(bosses, RunFightResult.Won)
                && win.Hero > previousXp.Hero && win.Pet > previousXp.Pet, "fight XP: shipped and embedded win curve at round " + bosses);
            Check(table.FightXp(bosses, RunFightResult.Lost) == half && table.FightXp(bosses, RunFightResult.Tied) == half
                && table.FightXp(bosses, RunFightResult.Lost, conceded: true) == (0, 0)
                && table.FightXp(bosses, RunFightResult.Interrupted) == (0, 0), "fight XP: outcome multipliers at round " + bosses);
            previousXp = win;
        }
        Check(gold == 280 && dust == 128 && packs == 3, "rewards: a full clear pays 280 gold, 128 dust, 3 packs");
        table.Pay(7, out int sevenGold, out int sevenDust, out int sevenPacks);
        Check(GrindTiers.Relaxed6x.Gold(sevenGold) == 1248 && GrindTiers.Relaxed6x.Dust(sevenDust) == 576 && sevenPacks == 2,
            "rewards: seven bosses pay 1248 gold, 576 dust, 2 packs on Dad-gamer");
        Throws<InvalidOperationException>(() => RunRewardTable.Rewards(2), "rewards: an unknown table version");
        Throws<InvalidOperationException>(() => table.Pay(9, out _, out _, out _), "rewards: no row past the last boss");
        Throws<InvalidOperationException>(() => table.FightXp(0, RunFightResult.Won), "fight XP: no round zero");
        Throws<InvalidOperationException>(() => table.FightXp(9, RunFightResult.Won), "fight XP: no round after eight");
        string json = Read("data", "runs", "rewards-v1.json");
        void Rejects(string from, string to, string why)
        {
            Check(json.Contains(from), "rewards case applies: " + why);
            Throws<InvalidDataException>(() => RunRewardTable.Parse(json.Replace(from, to)), why);
        }
        Rejects("\"version\": 1", "\"version\": 2", "an unknown version");
        Rejects("{\"bosses\": 0, \"gold\": 0, \"dust\": 0, \"packs\": 0}", "{\"bosses\": 0, \"gold\": 5, \"dust\": 0, \"packs\": 0}", "a paying zero row");
        Rejects("{\"bosses\": 2, \"gold\": 36", "{\"bosses\": 3, \"gold\": 36", "rows out of order");
        Rejects("{\"bosses\": 1, \"gold\": 16", "{\"bosses\": 1, \"gold\": -16", "a negative amount");
        Rejects("{\"bosses\": 1, \"gold\": 16, \"dust\": 8, \"packs\": 0}", "{\"bosses\": 1, \"gold\": 16, \"dust\": 8}", "a missing field");
        Rejects("\"rewards\": [", "\"rewards\": [1, ", "a row that is not an object");
        Rejects("\"round\": 2", "\"round\": 1", "duplicate XP round");
        Rejects("\"round\": 2", "\"round\": 3", "skipped XP round");
        Rejects("\"heroXp\": 45", "\"heroXp\": 30", "Hero XP must increase");
        Rejects("\"petXp\": 25", "\"petXp\": 14", "Pet XP must increase");
        Rejects("\"petXp\": 15", "\"petXp\": -15", "negative Pet XP");
        Rejects("\"heroXp\": 200", "\"heroXp\": 10000001", "Hero XP over the table bound");
        Rejects(", \"petXp\": 15", "", "missing Pet XP");
        Throws<InvalidDataException>(() => RunRewardTable.Parse(json.Replace(",\n    {\"round\": 8, \"heroXp\": 200, \"petXp\": 140}", ""))
            .CheckCoverage(8), "fight XP: missing round eight fails coverage");
        Throws<InvalidDataException>(() => RunRewardTable.Parse("{\"version\": 1, \"rewards\": []}"), "rewards: a table with no paying row");
        table.CheckPayoutBounds(GrindTiers.All, RunRewardTable.MaximumRowAmount);
        foreach (RunDefinition definition in shipped) table.CheckCoverage(definition.Rounds.Count);
        Throws<InvalidDataException>(() => table.CheckCoverage(table.MaxBosses + 1), "rewards: a shipped round past the table's rows");
        Throws<InvalidDataException>(() => RunRewardTable.Parse(json.Replace($"\"gold\": {gold}", "\"gold\": 10000000"))
            .CheckPayoutBounds(GrindTiers.All, RunRewardTable.MaximumRowAmount), "rewards: a row no receipt could hold at the fastest pace");
    }

    // A class-pool bucket (Dungeon Run's Unique bundles): three different cards from its list and the class's cards, none of
    // them already in the run deck; without a class source it draws from its list alone.
    private static void ClassPoolBundles()
    {
        string fixture = Read("fixtures", "complete-run.json").Replace(
            "\"title\": \"LOOTA_Mage_22\", \"source\": \"fixture\",", "\"title\": \"LOOTA_Mage_22\", \"source\": \"fixture\", \"pool\": \"class\",");
        RunDefinition definition = RunDefinition.Parse(fixture);
        RunBucket unique = definition.Bucket("mage-friends");
        Check(unique.ClassPool && definition.Buckets.Count(b => b.ClassPool) == 1, "fixture: one class-pool bucket");
        var mage = new[] { "CS2_023", "CS2_026", "CS2_027", "CS2_022", "EX1_279", "NOT_A_CARD" };
        RunAdmission admission = RunAdmission.Evaluate(definition, Playable, Labelled, cls => cls == "MAGE" ? mage : new string[0]);
        Check(admission.Buckets.Contains(unique.Id) && admission.Pool(unique).Count == unique.Cards.Count + 5
            && !admission.Pool(unique).Contains("NOT_A_CARD"), "class pool: the list plus the class's playable cards");
        Check(RunAdmission.Evaluate(definition, Playable, Labelled).Pool(unique).SequenceEqual(unique.Cards), "class pool: no class source, the list alone");
        int seen = 0;
        bool freshSeen = false;
        for (long seed = 1; seed <= 40; seed++)
        {
            var engine = new RunEngine(admission);
            RunState state = engine.Start("MAGE", "HERO_08", seed);
            while (state.Status == RunStatus.Active)
            {
                if (state.Offer == null) { engine.ResolveFight(state, RunFightResult.Won); continue; }
                foreach (RunOption option in state.Offer.Options.Where(o => o.Title == unique.Title))
                {
                    seen++;
                    bool fresh = admission.Pool(unique).Count(id => !state.Deck.Contains(id)) >= 3;
                    Check(option.Cards.All(admission.Pool(unique).Contains), "class pool: cards from the pool");
                    // Once the deck holds all but two of the pool, the bundle draws from the whole pool with replacement.
                    Check(!fresh || option.Cards.Distinct().Count() == 3 && option.Cards.All(id => !state.Deck.Contains(id)),
                        "class pool: three different cards the deck lacks");
                    freshSeen |= fresh;
                }
                int pick = state.Offer.Options.FindIndex(o => o.Title == unique.Title);
                engine.Choose(state, Math.Max(0, pick));
            }
        }
        Check(seen > 0 && freshSeen, "class pool: the bucket was offered");
    }

    // A boss's weight sets how often it comes up against the others of its round; equal weights draw uniformly.
    private static void BossWeights()
    {
        string fixture = Read("fixtures", "complete-run.json");
        const string anchor = "\"id\": \"rogue-a\"";
        Check(fixture.Contains(anchor), "weights: the fixture has rogue-a");
        RunDefinition rare = RunDefinition.Parse(fixture.Replace(anchor, anchor + ", \"weight\": 1"));
        Check(rare.Boss("rogue-a").Weight == 1 && rare.Boss("shaman-a").Weight == RunDefinition.DefaultWeight, "weights: parsed, default 4");
        int Count(RunDefinition definition)
        {
            var engine = new RunEngine(RunAdmission.Evaluate(definition, Playable, Labelled));
            return Enumerable.Range(0, 2000).Count(seed => engine.Start("MAGE", "HERO_08", seed).NextBoss == "rogue-a");
        }
        int uniform = Count(RunDefinition.Parse(fixture)), weighted = Count(rare);
        // Round 1 has two bosses: 1/2 uniformly, 1/5 with weights 1 and 4.
        Check(uniform > 850 && uniform < 1150, "weights: equal weights pick about half each (" + uniform + "/2000)");
        Check(weighted > 300 && weighted < 500, "weights: weight 1 against 4 comes up about a fifth of the time (" + weighted + "/2000)");
        var loot = RunDefinition.Parse(File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "data", "runs", "loot-v1.json")));
        Check(loot.Boss("treasure-vault").Weight == 1 && loot.Bosses.Where(b => b.Id != "treasure-vault").All(b => b.Weight == RunDefinition.DefaultWeight),
            "loot: the Treasure Vault is rare (weight 1), every other boss weight 4");
    }

    private static void MonsterHuntFrameworkRules()
    {
        const string json = @"{
  ""schema"": ""solostone.run/1"",
  ""id"": ""mh-fixture"",
  ""version"": 1,
  ""name"": ""Monster Hunt Fixture"",
  ""source"": ""https://hearthstone.wiki.gg/wiki/Monster_Hunt"",
  ""client"": { ""adventure"": 9901, ""mode"": 5, ""scenario"": 9902, ""wing"": 9910, ""extraWings"": [9911, 9912], ""serverKey"": 9920, ""clientKey"": 9921, ""board"": 64, ""bossCardBack"": 131 },
  ""playerHealth"": { ""base"": 10, ""perWin"": 5 },
  ""fight"": { ""playerFirst"": true, ""bossCoin"": false },
  ""rounds"": [
    { ""round"": 1, ""rewards"": [""passiveTreasure"", ""activeTreasure""] },
    { ""round"": 2, ""rewards"": [], ""bossStartingMana"": 2 }
  ],
  ""classes"": [
    { ""class"": ""WARRIOR"", ""hero"": ""BOT_238"", ""startingBoard"": [""CS2_182""], ""deck"": [""CS2_106"", ""CS2_108"", ""CS2_120""] },
    { ""class"": ""MAGE"", ""deck"": [""CS2_024"", ""CS2_029"", ""CS2_182""] }
  ],
  ""bosses"": [
    { ""id"": ""mirror-w"", ""classes"": [""WARRIOR""], ""mirrorsPlayerDeck"": true, ""startingWeapon"": ""CS2_106"", ""treasureDrop"": ""CS2_023"", ""hero"": ""HERO_02"", ""heroPower"": ""CS2_049"", ""rounds"": [1], ""source"": ""fixture"", ""deck"": [] },
    { ""id"": ""w-r1-plain"", ""classes"": [""WARRIOR""], ""hero"": ""HERO_02"", ""heroPower"": ""CS2_049"", ""rounds"": [1], ""source"": ""fixture"", ""deck"": [{ ""id"": ""CS2_120"", ""count"": 2 }] },
    { ""id"": ""mage-r1"", ""classes"": [""MAGE""], ""hero"": ""HERO_04"", ""heroPower"": ""CS2_101"", ""rounds"": [1], ""source"": ""fixture"", ""deck"": [{ ""id"": ""CS2_182"", ""count"": 2 }] },
    { ""id"": ""w-r2"", ""classes"": [""WARRIOR""], ""hero"": ""HERO_01"", ""heroPower"": ""CS2_102"", ""rounds"": [2], ""source"": ""fixture"", ""deck"": [{ ""id"": ""CS2_120"", ""count"": 2 }] },
    { ""id"": ""m-r2"", ""classes"": [""MAGE""], ""hero"": ""HERO_08"", ""heroPower"": ""CS2_034"", ""rounds"": [2], ""source"": ""fixture"", ""deck"": [{ ""id"": ""CS2_182"", ""count"": 2 }] }
  ],
  ""buckets"": [],
  ""treasures"": {
    ""passive"": [""CS2_120"", ""CS2_121"", ""CS2_122"", ""CS2_168""],
    ""passiveByClass"": { ""WARRIOR"": [""CS2_120"", ""CS2_121"", ""CS2_122""], ""MAGE"": [""CS2_168"", ""CS2_121"", ""CS2_122""] },
    ""active"": [""CS2_023"", ""CS2_024"", ""CS2_025"", ""CS2_029""],
    ""activeByClass"": { ""WARRIOR"": [""CS2_023"", ""CS2_024"", ""CS2_025"", ""CS2_029""], ""MAGE"": [""CS2_024"", ""CS2_025"", ""CS2_029""] },
    ""doubleStartingHealth"": [],
    ""locked"": [""CS2_023""]
  },
  ""bonusChallenge"": {
    ""scenario"": 9903, ""wing"": 9912, ""heroClass"": ""WARRIOR"", ""hero"": ""HERO_01"", ""heroPower"": ""CS2_102"", ""playerHealth"": 30,
    ""playerDeck"": [{ ""id"": ""CS2_106"", ""count"": 2 }], ""playerHand"": [""CS2_108""], ""playerBoard"": [""CS2_182""],
    ""bossHero"": ""HERO_07"", ""bossHeroPower"": ""CS2_056"", ""bossHealth"": 100, ""bossStartingMana"": 2,
    ""bossDeck"": [{ ""id"": ""CS2_120"", ""count"": 2 }], ""bossWeapon"": ""CS2_106"", ""source"": ""fixture""
  },
  ""extraCards"": [""CS2_182""],
  ""cardBackRewards"": [
    { ""when"": ""bonusChallenge"", ""cardBack"": 131, ""source"": ""fixture"" }
  ]
}";
        RunDefinition def = RunDefinition.Parse(json);
        Check(def.Client.AllWings().SequenceEqual(new[] { 9910, 9911, 9912 }), "mh fixture: ExtraWings included in AllWings()");
        RunAdmission admission = RunAdmission.Evaluate(def, Playable, Labelled, RunClassCards.ClassCards);
        Check(admission.IsReady && admission.BonusChallengeAdmitted, "mh fixture: ready with bonus challenge");
        var engine = new RunEngine(admission);

        // Class boss filtering + Guest hero override + starting board + mirror deck + starting weapon.
        RunState run = Enumerable.Range(1, 30).Select(s => engine.Start("WARRIOR", "HERO_01", s)).First(r => r.NextBoss == "mirror-w");
        Check(run.Hero == "BOT_238" && run.NextBoss == "mirror-w", "mh fixture: Guest hero override and Warrior R1 boss");
        RunEncounter enc = engine.NextEncounter(run);
        Check(enc.PlayerBoard.SequenceEqual(new[] { "CS2_182" }) && enc.Boss.Deck.SequenceEqual(run.Deck),
            "mh fixture: StartingBoard and MirrorsPlayerDeck populate encounter");
        EncounterSpec spec = enc.ToSpec(def);
        Check(spec.PlayerBoard.SequenceEqual(new[] { "CS2_182" }) && spec.NpcStartingWeapon == "CS2_106" && spec.NpcDeck.SequenceEqual(run.Deck),
            "mh fixture: ToSpec forwards PlayerBoard and NpcStartingWeapon");

        // Before mirror-w is defeated, locked CS2_023 never appears in ActiveTreasure offers.
        bool seenBeforeUnlock = false;
        for (int s = 1; s <= 20; s++)
        {
            RunState plainRun = engine.Start("WARRIOR", "HERO_01", s);
            if (plainRun.NextBoss != "w-r1-plain") continue;
            engine.ResolveFight(plainRun, RunFightResult.Won);
            engine.Choose(plainRun, 0);
            if (plainRun.Offer.Options.Any(o => o.Cards[0] == "CS2_023")) seenBeforeUnlock = true;
        }
        Check(!seenBeforeUnlock, "mh fixture: locked CS2_023 stays excluded until unlocked");

        // Winning mirror-w unlocks boss TreasureDrop so locked treasure becomes offerable.
        engine.ResolveFight(run, RunFightResult.Won);
        Check(run.UnlockedTreasures.Contains("CS2_023"), "mh fixture: winning mirror-w unlocks CS2_023");
        Check(run.Offer != null && run.Offer.Kind == RunRewardKind.PassiveTreasure
            && run.Offer.Options.Select(o => o.Cards[0]).All(def.PassiveTreasuresFor("WARRIOR").Contains),
            "mh fixture: PassiveTreasuresFor filters by class");
        engine.Choose(run, 0);
        Check(run.Offer != null && run.Offer.Kind == RunRewardKind.ActiveTreasure, "mh fixture: active treasure offer shown");
        bool seenAfterUnlock = false;
        for (int s = 1; s <= 30; s++)
        {
            RunState unlockedRun = engine.Start("WARRIOR", "HERO_01", s);
            if (unlockedRun.NextBoss != "mirror-w") continue;
            engine.ResolveFight(unlockedRun, RunFightResult.Won);
            engine.Choose(unlockedRun, 0);
            if (unlockedRun.Offer.Options.Any(o => o.Cards[0] == "CS2_023")) { seenAfterUnlock = true; break; }
        }
        Check(seenAfterUnlock, "mh fixture: unlocked treasure CS2_023 enters ActiveTreasure offer pool");
        engine.Choose(run, 0);
        Check(run.NextBoss == "w-r2", "mh fixture: Warrior R2 boss picked");
        string passive = run.Passives[0];
        engine.ResolveFight(run, RunFightResult.Tied, null, passiveRemovals: new[] { passive });
        Check(run.Passives.Contains(passive), "mh fixture: tie does not apply passiveRemovals");
        engine.ResolveFight(run, RunFightResult.Won, null, passiveRemovals: new[] { passive });
        Check(!run.Passives.Contains(passive) && run.Status == RunStatus.Won, "mh fixture: win applies passiveRemovals");

        // BonusChallenge ToBonusSpec + EarnedBonusCardBacks
        EncounterSpec bonusSpec = def.BonusChallenge.ToBonusSpec(def);
        Check(bonusSpec.MissionId == 9903 && bonusSpec.NpcStartingHealth == 100 && bonusSpec.PlayerStartingHealth == 30
            && bonusSpec.NpcStartingWeapon == "CS2_106" && bonusSpec.PlayerBoard.SequenceEqual(new[] { "CS2_182" }),
            "mh fixture: ToBonusSpec carries hero/boss HP, board, and weapon");
    }

    // A boss's own Health ("health") replaces its hero card's: the fight starts the boss with it and the run screen shows it.
    private static void BossHealth()
    {
        string fixture = Read("fixtures", "complete-run.json");
        const string anchor = "\"id\": \"rogue-a\"";
        Check(fixture.Contains(anchor), "health: the fixture has rogue-a");
        RunDefinition definition = RunDefinition.Parse(fixture.Replace(anchor, anchor + ", \"health\": 12"));
        RunBoss rogue = definition.Boss("rogue-a");
        Check(rogue.Health == 12 && definition.Bosses.Where(b => b.Id != "rogue-a").All(b => b.Health == 0),
            "health: parsed where given, 0 (the hero's own) elsewhere");

        var engine = new RunEngine(RunAdmission.Evaluate(definition, Playable, Labelled));
        long seed = Enumerable.Range(0, 200).First(s => engine.Start("MAGE", "HERO_08", s).NextBoss == "rogue-a");
        RunState run = engine.Start("MAGE", "HERO_08", seed);
        EncounterSpec spec = engine.NextEncounter(run).ToSpec(definition);
        Check(spec.NpcHero == rogue.Hero && spec.NpcStartingHealth == 12, "health: the boss starts its fight with its own Health");

        int Dbf(string id) => EngineCards.FromId(id).AssetId;
        int ClassId(string cls) => (int)Enum.Parse(typeof(CardClass), cls);
        int HeroHealth(string id) => EngineCards.FromId(id)[GameTag.HEALTH];
        Check(HeroHealth(rogue.Hero) != 12, "health: the fixture hero's own Health differs from the override");
        var active = RunSaveData.Project(definition, run, null, engine.PlayerHealth(run), Dbf, ClassId, HeroHealth);
        var preview = RunSaveData.Project(definition, null, null, 0, Dbf, ClassId, HeroHealth, "rogue-a");
        Check(active[RunSaveData.NextBossHealth].Single() == 12 && preview[RunSaveData.NextBossHealth].Single() == 12,
            "health: the run screen and the pre-run preview show the boss's own Health");
    }

    // A single-card pick ("cardPick") offers three different cards of the class's admitted loot that the deck does not hold,
    // one card per option and no title, on the client's treasure screen; the chosen card joins the deck.
    private static void CardPicks()
    {
        string fixture = Read("fixtures", "complete-run.json");
        const string round2 = "{ \"round\": 2, \"rewards\": [\"loot\"] }";
        Check(fixture.Contains(round2), "pick: the fixture's round 2 offers loot");
        RunDefinition definition = RunDefinition.Parse(fixture.Replace(round2, "{ \"round\": 2, \"rewards\": [\"cardPick\", \"loot\"] }"));
        Check(definition.Round(2).Rewards.SequenceEqual(new[] { RunRewardKind.CardPick, RunRewardKind.Loot }), "pick: parsed as a reward kind");

        RunAdmission admission = RunAdmission.Evaluate(definition, Playable, Labelled, ClassCards);
        // The fixture's buckets are small: readiness asks for a pick pool past everything a run's deck can hold.
        Check(admission.PickPool("MAGE").Count > 0, "pick: the class has admitted loot to pick from");
        Check(!admission.IsReady && admission.Problems().All(p => p.Contains("cards for single picks")),
            "pick: a pick pool shorter than a run's deck can grow is a readiness problem, and the only one here");
        var engine = new RunEngine(admission, allowIncomplete: true);
        int Dbf(string id) => EngineCards.FromId(id).AssetId;
        int ClassId(string cls) => (int)Enum.Parse(typeof(CardClass), cls);
        int HeroHealth(string id) => EngineCards.FromId(id)[GameTag.HEALTH];

        int offered = 0;
        for (long seed = 0; seed < 40; seed++)
        {
            RunState run = engine.Start("MAGE", "HERO_08", seed);
            engine.ResolveFight(run, RunFightResult.Won);
            while (run.Offer != null && run.Offer.Kind != RunRewardKind.CardPick) TakeReward(engine, run, 0);
            engine.ResolveFight(run, RunFightResult.Won);
            if (run.Offer == null || run.Offer.Kind != RunRewardKind.CardPick) continue;
            offered++;
            RunOffer offer = run.Offer;
            var pool = admission.PickPool("MAGE");
            Check(offer.Options.Count == Math.Min(RunAdmission.OfferSize, pool.Count(id => !run.Deck.Contains(id))),
                "pick: three options when the pool allows");
            Check(offer.Options.All(o => o.Title == null && o.Cards.Count == 1), "pick: one card per option, no title");
            Check(offer.Options.Select(o => o.Cards[0]).Distinct().Count() == offer.Options.Count, "pick: three different cards");
            Check(offer.Options.All(o => pool.Contains(o.Cards[0]) && !run.Deck.Contains(o.Cards[0])), "pick: from the class's loot, not already in the deck");
            var shown = RunSaveData.Project(definition, run, null, engine.PlayerHealth(run), Dbf, ClassId, HeroHealth);
            Check(shown[RunSaveData.TreasureOption].SequenceEqual(offer.Options.Select(o => (long)Dbf(o.Cards[0])))
                && shown[RunSaveData.LootOptionA].Length == 0, "pick: shown on the treasure screen");
            if (offer.Options.Count == 0) continue;
            int index = offer.Options.Count - 1;
            string picked = offer.Options[index].Cards[0];
            int before = run.Deck.Count;
            engine.Choose(run, index);
            Check(run.Deck.Count == before + 1 && run.Deck.Last() == picked && !run.Passives.Contains(picked), "pick: the chosen card joins the deck");
            Check(run.Offer != null && run.Offer.Kind == RunRewardKind.Loot, "pick: the round's loot follows");
        }
        Check(offered > 0, "pick: some seed reaches the round-2 pick");
    }

    // A card removal ("cardRemove") offers three different cards of the run deck, one per option and no title, on the client's
    // treasure screen; never a treasure (the fixture's Mage deck lists the passive CS2_182). The chosen card loses one copy.
    // It is never offered when the deck would drop below its start size, and admission says so for the schedule.
    private static void CardRemoves()
    {
        string fixture = Read("fixtures", "complete-run.json");
        const string round1 = "{ \"round\": 1, \"rewards\": [\"passiveTreasure\", \"loot\"] }";
        const string round2 = "{ \"round\": 2, \"rewards\": [\"loot\"] }";
        Check(fixture.Contains(round1) && fixture.Contains(round2), "remove: the fixture's rounds 1 and 2");
        RunDefinition definition = RunDefinition.Parse(fixture.Replace(round2, "{ \"round\": 2, \"rewards\": [\"cardRemove\", \"loot\"] }"));
        Check(definition.Round(2).Rewards.SequenceEqual(new[] { RunRewardKind.CardRemove, RunRewardKind.Loot }), "remove: parsed as a reward kind");

        RunAdmission admission = RunAdmission.Evaluate(definition, Playable, Labelled);
        Check(admission.IsReady, "remove: a removal once the deck has grown is ready: " + string.Join("; ", admission.Problems()));
        RunClassStart mage = definition.ClassStart("MAGE");
        Check(admission.MinimumDeck("MAGE") == mage.Deck.Count, "remove: the deck keeps at least its start size");
        Check(mage.Deck.Contains("CS2_182") && definition.PassiveTreasures.Contains("CS2_182") && !admission.Removable(mage.Deck).Contains("CS2_182"),
            "remove: a treasure in the deck is not removable");

        var engine = new RunEngine(admission);
        int Dbf(string id) => EngineCards.FromId(id).AssetId;
        int ClassId(string cls) => (int)Enum.Parse(typeof(CardClass), cls);
        int HeroHealth(string id) => EngineCards.FromId(id)[GameTag.HEALTH];
        bool Treasure(string id) => definition.PassiveTreasures.Contains(id) || definition.ActiveTreasures.Contains(id);

        int offered = 0, duplicates = 0;
        for (long seed = 0; seed < 40; seed++)
        {
            RunState run = engine.Start("MAGE", "HERO_08", seed);
            engine.ResolveFight(run, RunFightResult.Won);
            while (run.Offer != null) engine.Choose(run, 0);
            engine.ResolveFight(run, RunFightResult.Won);
            Check(run.Offer != null && run.Offer.Kind == RunRewardKind.CardRemove, "remove: round 2 starts with the removal");
            offered++;
            RunOffer offer = run.Offer;
            Check(offer.Options.Count == RunAdmission.OfferSize, "remove: three options");
            Check(offer.Options.All(o => o.Title == null && o.Cards.Count == 1), "remove: one card per option, no title");
            Check(offer.Options.Select(o => o.Cards[0]).Distinct().Count() == offer.Options.Count, "remove: three different cards");
            Check(offer.Options.All(o => run.Deck.Contains(o.Cards[0]) && !Treasure(o.Cards[0]) && !run.Passives.Contains(o.Cards[0])),
                "remove: from the deck, never a treasure");
            var shown = RunSaveData.Project(definition, run, null, engine.PlayerHealth(run), Dbf, ClassId, HeroHealth);
            Check(shown[RunSaveData.TreasureOption].SequenceEqual(offer.Options.Select(o => (long)Dbf(o.Cards[0])))
                && shown[RunSaveData.LootOptionA].Length == 0, "remove: shown on the treasure screen");
            // Prefer a card the deck holds twice, so removing exactly one copy is seen.
            int index = offer.Options.FindIndex(o => run.Deck.Count(id => id == o.Cards[0]) > 1);
            if (index < 0) index = (int)(seed % offer.Options.Count);
            else duplicates++;
            string removed = offer.Options[index].Cards[0];
            int before = run.Deck.Count, copies = run.Deck.Count(id => id == removed);
            var others = run.Deck.Where(id => id != removed).ToList();
            engine.Choose(run, index);
            Check(run.Deck.Count == before - 1 && run.Deck.Count(id => id == removed) == copies - 1
                && run.Deck.Where(id => id != removed).SequenceEqual(others), "remove: exactly one copy of the chosen card leaves the deck");
            Check(run.Offer != null && run.Offer.Kind == RunRewardKind.Loot, "remove: the round's loot follows");
        }
        Check(offered > 0 && duplicates > 0, "remove: removals reached, some of a card held twice (" + duplicates + ")");

        // Before any card was added the deck is at its minimum: admission refuses the schedule and the engine skips the offer.
        RunDefinition early = RunDefinition.Parse(fixture.Replace(round1, "{ \"round\": 1, \"rewards\": [\"cardRemove\", \"passiveTreasure\", \"loot\"] }"));
        RunAdmission earlyAdmission = RunAdmission.Evaluate(early, Playable, Labelled);
        Check(!earlyAdmission.IsReady && earlyAdmission.Problems().All(p => p.Contains("round 1 removes a card from a deck of 10")),
            "remove: a removal that could take the deck below its start size is a readiness problem");
        var earlyEngine = new RunEngine(earlyAdmission, allowIncomplete: true);
        RunState earlyRun = earlyEngine.Start("MAGE", "HERO_08", 3);
        earlyEngine.ResolveFight(earlyRun, RunFightResult.Won);
        Check(earlyRun.Offer != null && earlyRun.Offer.Kind == RunRewardKind.PassiveTreasure && earlyRun.Deck.Count == 10,
            "remove: no removal is offered at the minimum deck; the next reward follows");

        // A deck of copies has too few different cards for a full offer.
        string mageDeck = "\"deck\": [\"EX1_277\", \"NEW1_012\", \"NEW1_021\", \"CS2_024\", \"EX1_608\", \"CS2_117\", \"EX1_289\", \"CS2_182\", \"CS2_029\", \"CS2_028\"]";
        Check(fixture.Contains(mageDeck), "remove: the fixture's Mage deck");
        string copies9 = "\"deck\": [" + string.Join(", ", Enumerable.Repeat("\"CS2_024\"", 9)) + ", \"CS2_182\"]";
        RunDefinition narrow = RunDefinition.Parse(fixture.Replace(mageDeck, copies9).Replace(round2, "{ \"round\": 2, \"rewards\": [\"cardRemove\", \"loot\"] }"));
        Check(RunAdmission.Evaluate(narrow, Playable, Labelled).Problems().Any(p => p.Contains("MAGE: round 2 removes a card with only 1 different")),
            "remove: too few different removable cards is a readiness problem");
    }

    // Skip declines the current offer of any kind: nothing joins or leaves the run, and the run moves on exactly as Choose does.
    // Reroll draws the current offer again, up to the definition's "rerolls" per run.
    // A drafted start ("draftStart"): no deck, then N picks of one out of three from the class's pick pool before the first
    // fight, which keeps the boss the preview showed. No skip, rerolls allowed, no affixes on draft picks.
    private static void DraftStart()
    {
        // The shipped definition without a draft or rerolls of its own (the remix variant has both).
        string json = System.Text.RegularExpressions.Regex.Replace(Read("data", "runs", "loot-v1.json"), "\"(draftStart|rerolls)\": *[0-9]+, *", "");
        Check(json.Contains("\"version\": 1,"), "draft: the definition has its version line");
        RunDefinition plain = RunDefinition.Parse(json);
        RunDefinition drafted = RunDefinition.Parse(json.Replace("\"version\": 1,", "\"version\": 1, \"draftStart\": 10, \"rerolls\": 2,"));
        Check(plain.DraftPicks == 0 && drafted.DraftPicks == 10, "draft: parsed, off unless the definition asks");
        // A remix.8 variant's hero power pick, anomaly choice (remix.8.3) and challenge offer come before the draft (RemixRuns,
        // AnomalyChoice and RelicSetsGoneAndChallenges check them): here the draft alone.
        plain.Remix.HeroPowers = null;
        drafted.Remix.HeroPowers = null;
        plain.Remix.Challenges = null;
        drafted.Remix.Challenges = null;
        if (plain.Remix.Anomalies != null) plain.Remix.Anomalies.Choose = false;
        if (drafted.Remix.Anomalies != null) drafted.Remix.Anomalies.Choose = false;
        RunAdmission admission = RunAdmission.Evaluate(drafted, Playable, Labelled, ClassCards, RunAffixCards.Engine);
        RunAdmission plainAdmission = RunAdmission.Evaluate(plain, Playable, Labelled, ClassCards, RunAffixCards.Engine);
        Check(admission.IsReady == plainAdmission.IsReady, "draft: a drafted run is as ready as the fixed one: " + string.Join("; ", admission.Problems()));
        Check(admission.MinimumDeck("MAGE") == 10, "draft: the deck's minimum is the draft's size");
        var engine = new RunEngine(admission, allowIncomplete: true);
        var fixedEngine = new RunEngine(plainAdmission, allowIncomplete: true);
        int runs = 0;
        foreach (RunClassStart start in drafted.Classes)
            for (long seed = 0; seed < 4; seed++)
            {
                string cls = start.Class;
                RunState run = engine.Start(cls, "HERO_08", seed);
                Check(run.Deck.Count == 0 && run.Offer?.Kind == RunRewardKind.Draft && run.PendingRewards.Count == 9,
                    "draft " + cls + ": starts with no deck and the first of ten picks");
                Check(run.NextBoss == fixedEngine.Start(cls, "HERO_08", seed).NextBoss && run.NextBoss == engine.PreviewFirstBoss(seed),
                    "draft " + cls + ": the first boss is the one the preview shows");
                Throws<InvalidOperationException>(() => engine.NextEncounter(run), "draft: no fight before the draft ends");
                Check(!engine.CanSkip(run), "draft: a pick cannot be skipped");
                Throws<InvalidOperationException>(() => engine.Skip(run), "draft: Skip refuses a pick");
                var pool = admission.PickPool(cls);
                int k = 0;
                while (run.Offer?.Kind == RunRewardKind.Draft)
                {
                    RunOffer offer = run.Offer;
                    var cards = offer.Options.SelectMany(o => o.Cards).ToList();
                    // A variant with "draft" in its affixes (remix.7.2) rolls one per card; otherwise none (AffixesEverywhere checks the rolls).
                    bool rolls = drafted.Affixes?.Draft == true;
                    Check(offer.Options.Count == RunAdmission.OfferSize && offer.Options.All(o => o.Cards.Count == 1 && (rolls ? o.Affixes?.Count == 1 : o.Affixes == null))
                        && cards.Distinct().Count() == cards.Count && cards.All(pool.Contains) && !cards.Any(run.Deck.Contains),
                        "draft " + cls + ": three different pool cards the deck lacks, affixes only if the variant asks");
                    if (k == 2 && seed == 0)
                    {
                        engine.Reroll(run);
                        Check(run.Offer.Kind == RunRewardKind.Draft && run.Deck.Count == k && run.Rerolls == 1, "draft: a pick can be rerolled");
                    }
                    engine.Choose(run, k % RunAdmission.OfferSize);
                    k++;
                }
                // A Fabled pick brings its companions on top of the ten (RunFabledTests).
                int brought = run.Deck.Count(FabledRules.IsCompanion);
                Check(k == 10 && run.Deck.Count == 10 + brought && run.Deck.Distinct().Count() == 10 + brought && run.Offer == null && run.BossesDefeated == 0,
                    "draft " + cls + ": ten picks make a ten-card deck before the first fight");
                RunState again = engine.Start(cls, "HERO_08", seed);
                for (int i = 0; again.Offer?.Kind == RunRewardKind.Draft; i++)
                {
                    if (i == 2 && seed == 0) engine.Reroll(again);
                    engine.Choose(again, i % RunAdmission.OfferSize);
                }
                Check(again.Deck.SequenceEqual(run.Deck), "draft: the same seed and choices draft the same deck");
                Check(engine.NextEncounter(run).Deck.Count == 10 + brought, "draft: the first fight plays the drafted deck");
                while (run.Status == RunStatus.Active)
                {
                    if (run.Offer != null) TakeReward(engine, run, 0);
                    else engine.ResolveFight(run, RunFightResult.Won);
                }
                Check(run.Status == RunStatus.Won && run.Deck.Count >= 10, "draft " + cls + ": a drafted run plays to the end");
                runs++;
            }
        Check(runs == drafted.Classes.Count * 4, "draft: every class drafted");
    }

    private static void SkipAndReroll()
    {
        string fixture = Read("fixtures", "complete-run.json");
        const string round2 = "{ \"round\": 2, \"rewards\": [\"loot\"] }";
        const string friends = "\"title\": \"LOOTA_Mage_22\", \"source\": \"fixture\",";
        Check(fixture.Contains(round2) && fixture.Contains(friends), "skip: the fixture's round 2 and Mage class-pool candidate");
        // Every kind in one round (after round 1's loot the deck is above its minimum); a class-pool bucket so picks have cards.
        string every = fixture.Replace(round2, "{ \"round\": 2, \"rewards\": [\"passiveTreasure\", \"activeTreasure\", \"cardPick\", \"cardRemove\", \"loot\"] }")
            .Replace(friends, friends + " \"pool\": \"class\",");
        RunDefinition definition = RunDefinition.Parse(every);
        Check(definition.RerollsPerRun == 0, "reroll: none unless the definition gives some");
        RunAdmission admission = RunAdmission.Evaluate(definition, Playable, Labelled, ClassCards);
        var engine = new RunEngine(admission, allowIncomplete: true);
        var allKinds = new[] { RunRewardKind.PassiveTreasure, RunRewardKind.ActiveTreasure, RunRewardKind.CardPick, RunRewardKind.CardRemove, RunRewardKind.Loot };

        RunState AtRound2(RunEngine e, long seed)
        {
            RunState run = e.Start("MAGE", "HERO_08", seed);
            e.ResolveFight(run, RunFightResult.Won);
            while (run.Offer != null) e.Choose(run, 0);
            e.ResolveFight(run, RunFightResult.Won);
            return run;
        }

        var skipped = new HashSet<RunRewardKind>();
        for (long seed = 0; seed < 20; seed++)
        {
            RunState run = AtRound2(engine, seed);
            Throws<InvalidOperationException>(() => engine.Reroll(run), "reroll: refused with no reroll in the definition");
            while (run.Offer != null)
            {
                RunRewardKind kind = run.Offer.Kind;
                RunState chosen = run.Clone();
                engine.Choose(chosen, 0);
                var deck = run.Deck.ToList();
                var passives = run.Passives.ToList();
                engine.Skip(run);
                Check(run.Deck.SequenceEqual(deck) && run.Passives.SequenceEqual(passives), "skip " + kind + ": nothing joins or leaves the run");
                Check(run.Step == chosen.Step && run.PendingRewards.SequenceEqual(chosen.PendingRewards) && run.NextBoss == chosen.NextBoss
                    && (run.Offer == null) == (chosen.Offer == null) && (run.Offer == null || run.Offer.Kind == chosen.Offer.Kind),
                    "skip " + kind + ": the run moves on as a choice would");
                skipped.Add(kind);
            }
            Check(run.Status == RunStatus.Active && run.Offer == null && run.NextBoss != null && run.Round == 3, "skip: every offer skipped, the next fight is set");
            Throws<InvalidOperationException>(() => engine.Skip(run), "skip: refused with no offer");
        }
        Check(allKinds.All(skipped.Contains), "skip: every reward kind was skipped (" + string.Join(", ", skipped) + ")");

        // Two rerolls per run.
        RunDefinition limited = RunDefinition.Parse(every.Replace("\"version\": 1,", "\"version\": 1, \"rerolls\": 2,"));
        Check(limited.RerollsPerRun == 2, "reroll: parsed");
        var rerolling = new RunEngine(RunAdmission.Evaluate(limited, Playable, Labelled, ClassCards), allowIncomplete: true);
        var rerolled = new HashSet<RunRewardKind>();
        int changed = 0;
        for (long seed = 0; seed < 20; seed++)
            foreach (RunRewardKind target in allKinds)
            {
                RunState run = AtRound2(rerolling, seed);
                while (run.Offer != null && run.Offer.Kind != target) rerolling.Choose(run, 0);
                if (run.Offer == null) continue;
                var deck = run.Deck.ToList();
                var pending = run.PendingRewards.ToList();
                string before = string.Join("|", run.Offer.Options.Select(o => o.Title + ":" + string.Join(",", o.Cards)));
                int count = run.Offer.Options.Count;
                RunState twin = run.Clone();
                rerolling.Reroll(run);
                rerolling.Reroll(twin);
                string after = string.Join("|", run.Offer.Options.Select(o => o.Title + ":" + string.Join(",", o.Cards)));
                Check(run.Offer.Kind == target && run.Offer.Options.Count == count && run.Deck.SequenceEqual(deck) && run.PendingRewards.SequenceEqual(pending),
                    "reroll " + target + ": the same kind of offer, as many options, nothing else changes");
                Check(after == string.Join("|", twin.Offer.Options.Select(o => o.Title + ":" + string.Join(",", o.Cards))), "reroll " + target + ": the same seed draws the same");
                Check(run.Rerolls == 1 && rerolling.RerollsLeft(run) == 1, "reroll " + target + ": one of two used");
                if (after != before) changed++;
                rerolled.Add(target);
                rerolling.Reroll(run);
                Check(rerolling.RerollsLeft(run) == 0, "reroll: both used");
                Throws<InvalidOperationException>(() => rerolling.Reroll(run), "reroll " + target + ": refused past the limit");
                // The limit is per run: the next offer has none left either.
                rerolling.Choose(run, 0);
                if (run.Offer != null) Throws<InvalidOperationException>(() => rerolling.Reroll(run), "reroll: the limit holds for the rest of the run");
            }
        Check(allKinds.All(rerolled.Contains) && changed > 0, "reroll: every reward kind rerolled, some to other options (" + changed + ")");
    }

    // remix 8.8 ("rerollsPerWin", make_remix.py --rerolls-per-win): each boss beaten adds rerolls to the run's pool.
    private static void RerollsPerWin()
    {
        string fixture = Read("fixtures", "complete-run.json");
        Check(RunDefinition.Parse(fixture).RerollsPerWin == 0, "per win: none unless the definition asks");
        RunDefinition definition = RunDefinition.Parse(fixture.Replace("\"version\": 1,", "\"version\": 1, \"rerolls\": 3, \"rerollsPerWin\": 1,"));
        Check(definition.RerollsPerWin == 1 && definition.RerollsPerRun == 3 && definition.RerollsPerOffer == 0, "per win: parsed");
        Throws<InvalidDataException>(() => RunDefinition.Parse(fixture.Replace("\"version\": 1,", "\"version\": 1, \"rerollsPerWin\": 11,")), "per win: at most 10");
        var engine = new RunEngine(RunAdmission.Evaluate(definition, Playable, Labelled, ClassCards), allowIncomplete: true);
        RunState run = engine.Start("MAGE", "HERO_08", 3);
        engine.ResolveFight(run, RunFightResult.Won);
        Check(run.BossesDefeated == 1 && run.Offer != null && engine.RerollsLeft(run) == 4, "per win: 3 to start + 1 after the first boss (" + engine.RerollsLeft(run) + ")");
        engine.Reroll(run);
        engine.Reroll(run);
        Check(engine.RerollsLeft(run) == 2 && run.OfferRerolls == 0, "per win: rerolls come from the run's pool");
        while (run.Offer != null) engine.Choose(run, 0);
        engine.ResolveFight(run, RunFightResult.Won);
        Check(run.BossesDefeated == 2 && engine.RerollsLeft(run) == 3, "per win: the second boss adds one more, the spent ones stay spent (" + engine.RerollsLeft(run) + ")");
    }

    // remix 8.6 ("rerollsPerOffer", make_remix.py --rerolls-per-offer): every offer has rerolls of its own, spent before the run's
    // pool ("rerolls"), and a new offer has them again; rerolling is not a new offer, nor is a shop tab or page.
    private static void RerollsPerOffer()
    {
        string fixture = Read("fixtures", "complete-run.json");
        const string round2 = "{ \"round\": 2, \"rewards\": [\"loot\"] }";
        const string friends = "\"title\": \"LOOTA_Mage_22\", \"source\": \"fixture\",";
        Check(fixture.Contains(round2) && fixture.Contains(friends), "per offer: the fixture's round 2 and Mage class-pool candidate");
        string every = fixture.Replace(round2, "{ \"round\": 2, \"rewards\": [\"passiveTreasure\", \"activeTreasure\", \"cardPick\", \"cardRemove\", \"loot\"] }")
            .Replace(friends, friends + " \"pool\": \"class\",");
        string With(string fields) => every.Replace("\"version\": 1,", "\"version\": 1, " + fields);
        Check(RunDefinition.Parse(every).RerollsPerOffer == 0, "per offer: none unless the definition asks");
        RunDefinition one = RunDefinition.Parse(With("\"rerollsPerOffer\": 1,"));
        Check(one.RerollsPerOffer == 1 && one.RerollsPerRun == 0, "per offer: parsed");

        RunState AtRound2(RunEngine e, long seed)
        {
            RunState run = e.Start("MAGE", "HERO_08", seed);
            e.ResolveFight(run, RunFightResult.Won);
            while (run.Offer != null) e.Choose(run, 0);
            e.ResolveFight(run, RunFightResult.Won);
            return run;
        }

        // One per offer, no pool: each offer of the round rerolls once, and only once.
        var engine = new RunEngine(RunAdmission.Evaluate(one, Playable, Labelled, ClassCards), allowIncomplete: true);
        for (long seed = 0; seed < 6; seed++)
        {
            RunState run = AtRound2(engine, seed);
            int offers = 0;
            while (run.Offer != null)
            {
                RunRewardKind kind = run.Offer.Kind;
                Check(run.Offer.Rerolls == 0 && engine.RerollsLeft(run) == 1, "per offer " + kind + ": a new offer has its reroll");
                RunState twin = run.Clone();
                engine.Reroll(run);
                Check(run.Offer.Kind == kind && run.Offer.Rerolls == 1 && engine.RerollsLeft(run) == 0, "per offer " + kind + ": the reroll is spent on this offer");
                Check(twin.Offer.Rerolls == 0 && engine.RerollsLeft(twin) == 1, "per offer: a clone made before keeps its reroll");
                RunState copy = run.Clone();
                Check(copy.Offer.Rerolls == 1 && copy.OfferRerolls == run.OfferRerolls && copy.Rerolls == run.Rerolls, "per offer: a clone carries the counts");
                Throws<InvalidOperationException>(() => engine.Reroll(run), "per offer " + kind + ": one per offer");
                engine.Choose(run, 0);
                offers++;
            }
            Check(offers >= 3 && run.Rerolls == offers && run.OfferRerolls == offers, "per offer: every offer of the round rerolled once (" + offers + ")");
        }

        // One per offer plus a pool of two: the offer's own goes first, then the pool's, which does not come back.
        var both = new RunEngine(RunAdmission.Evaluate(RunDefinition.Parse(With("\"rerollsPerOffer\": 1, \"rerolls\": 2,")), Playable, Labelled, ClassCards), allowIncomplete: true);
        {
            RunState run = AtRound2(both, 1);
            Check(both.RerollsLeft(run) == 3, "per offer + pool: 1 + 2");
            both.Reroll(run);
            Check(run.OfferRerolls == 1 && run.Rerolls == 1 && both.RerollsLeft(run) == 2, "per offer + pool: the offer's own first");
            both.Reroll(run);
            Check(run.OfferRerolls == 1 && run.Rerolls == 2 && run.Offer.Rerolls == 2 && both.RerollsLeft(run) == 1, "per offer + pool: then the pool");
            both.Choose(run, 0);
            Check(run.Offer != null && run.Offer.Rerolls == 0 && both.RerollsLeft(run) == 2, "per offer + pool: the next offer has its own again, the pool one left");
            both.Reroll(run);
            both.Reroll(run);
            Check(run.OfferRerolls == 2 && run.Rerolls == 4 && both.RerollsLeft(run) == 0, "per offer + pool: all spent");
            Throws<InvalidOperationException>(() => both.Reroll(run), "per offer + pool: refused once all are spent");
            both.Choose(run, 0);
            if (run.Offer != null) Check(both.RerollsLeft(run) == 1, "per offer + pool: the pool spent, each offer still has its own");
        }

        // The shop: rerolling restocks it and spends the visit's reroll; a tab or a page is the same visit.
        string shopJson = WithShopRounds(fixture).Replace("\"version\": 1,", "\"version\": 1, \"rerollsPerOffer\": 1, \"tripleMerge\": true, " + LegendaryBlock + " " + ShopBlock);
        var shopEngine = new RunEngine(RunAdmission.Evaluate(RunDefinition.Parse(shopJson), Playable, Labelled, ClassCards, RunAffixCards.Engine), allowIncomplete: true);
        for (long seed = 0; seed < 3; seed++)
        {
            RunState run = shopEngine.Start("MAGE", "HERO_08", seed);
            while (run.Offer != null) shopEngine.Choose(run, 0);
            shopEngine.ResolveFight(run, RunFightResult.Won);
            while (run.Offer != null && run.Offer.Kind != RunRewardKind.Shop) shopEngine.Choose(run, 0);
            Check(shopEngine.ShopOpen(run) && shopEngine.RerollsLeft(run) == 1, "per offer shop: the visit has its reroll");
            int visit = run.Remix.Shop.Visit;
            shopEngine.Reroll(run);
            Check(shopEngine.ShopOpen(run) && run.Offer.Rerolls == 1 && shopEngine.RerollsLeft(run) == 0, "per offer shop: the reroll restocks and is spent");
            foreach (RunShopTab tab in shopEngine.ShopTabs(run)) shopEngine.ShopShow(run, tab);
            if (shopEngine.ShopPages(run) > 1) shopEngine.ShopTurnPage(run, 1);
            Check(run.Offer.Kind == RunRewardKind.Shop && run.Offer.Rerolls == 1 && shopEngine.RerollsLeft(run) == 0,
                "per offer shop: a tab or a page does not give the reroll back (visit " + visit + ")");
            Throws<InvalidOperationException>(() => shopEngine.Reroll(run), "per offer shop: one per visit");
        }
        // remix 8.54 (the user): exactly one free reroll per shop visit, whatever the run's pool holds, and it does not take from it.
        foreach (string rerolls in new[] { "", "\"rerolls\": 3, \"rerollsPerWin\": 1, " })
        {
            var visits = new RunEngine(RunAdmission.Evaluate(RunDefinition.Parse(WithShopRounds(fixture).Replace("\"version\": 1,", "\"version\": 1, " + rerolls + ShopBlock)),
                Playable, Labelled, ClassCards, RunAffixCards.Engine), allowIncomplete: true);
            RunState run = visits.Start("MAGE", "HERO_08", 1);
            int pool = rerolls == "" ? 0 : 3;
            for (int visit = 1; visit <= 2; visit++)
            {
                while (run.Offer != null) visits.Choose(run, 0);
                visits.ResolveFight(run, RunFightResult.Won);
                if (pool > 0) pool++;
                while (run.Offer != null && run.Offer.Kind != RunRewardKind.Shop) { Check(visits.RerollsLeft(run) == pool, "visit reroll: the other offers keep the run's pool (" + pool + ")"); visits.Choose(run, 0); }
                Check(visits.ShopOpen(run) && visits.VisitRerolls(run) && visits.RerollsLeft(run) == 1, "visit reroll: visit " + visit + " opens with one");
                visits.Reroll(run);
                Check(visits.ShopOpen(run) && visits.VisitRerolls(run) && visits.RerollsLeft(run) == 0, "visit reroll: spent after one (pool " + pool + ")");
                Throws<InvalidOperationException>(() => visits.Reroll(run), "visit reroll: a second one is refused");
                visits.Skip(run);
            }
        }
    }

    // remix 8.6 ("bossMana", make_remix.py --boss-mana 3:1,6:2): from each step's round on the boss starts with that many mana
    // crystals, the higher of the step and the round's own "bossStartingMana" (round 8's 2 stays 2); the player is unchanged.
    // remix 8.16 ("bossGolden", make_remix.py --boss-golden): from each round on, N cards of the boss's deck are golden, with
    // the player's golden rules (RunAffixes.Golden), which ones by RunEngine.BossGolden; the match builds them golden.
    // remix 8.16: an offered card that would be the deck's 2nd or 3rd copy of its id, or the copy that makes a triple merge,
    // is marked (RunCopyMarks; NativeRunCopyMarks draws a glow on it).
    private static void CopyMarks()
    {
        Check(RunCopyMarks.Of(0, 0, false, true, 3) == null && RunCopyMarks.Of(1, 1, false, false, 3) == RunCopyMarks.Second
            && RunCopyMarks.Of(2, 2, false, false, 3) == RunCopyMarks.Third && RunCopyMarks.Of(5, 5, false, false, 3) == RunCopyMarks.Third,
            "copy marks: none for a new card, the 2nd copy Second, the 3rd and later Third");
        Check(RunCopyMarks.Of(2, 2, false, true, 3) == RunCopyMarks.Triple && RunCopyMarks.Of(2, 2, true, true, 3) == RunCopyMarks.Third
            && RunCopyMarks.Of(2, 1, false, true, 3) == RunCopyMarks.Third && RunCopyMarks.Of(1, 1, false, true, 2) == RunCopyMarks.Triple
            && RunCopyMarks.Of(1, 1, false, true, 3) == RunCopyMarks.Second,
            "copy marks: the plain copy that makes a merge is Triple (a golden one, or a golden copy held, is not; a set of 2 merges at the 2nd)");
        RunShopEntry Entry(RunShopTab tab, string choice = null) => new RunShopEntry { Tab = tab, Card = "CS2_120", Choice = choice };
        Check(RunCopyMarks.AddsCopy(RunRewardKind.CardPick, null) && RunCopyMarks.AddsCopy(RunRewardKind.Draft, null) && RunCopyMarks.AddsCopy(RunRewardKind.LootPick, null)
            && !RunCopyMarks.AddsCopy(RunRewardKind.CardRemove, null) && !RunCopyMarks.AddsCopy(RunRewardKind.LegendaryGift, null)
            && !RunCopyMarks.AddsCopy(RunRewardKind.Loot, null) && !RunCopyMarks.AddsCopy(RunRewardKind.PassiveTreasure, null),
            "copy marks: a card pick, draft or loot pick brings a copy; a removal, a gift, a crate or a treasure does not");
        Check(new[] { RunShopTab.Cards, RunShopTab.Affixes, RunShopTab.Craft, RunShopTab.Duplicate }.All(t => RunCopyMarks.AddsCopy(RunRewardKind.Shop, Entry(t)))
            && new[] { RunShopTab.Remove, RunShopTab.Relics, RunShopTab.Disenchant }.All(t => !RunCopyMarks.AddsCopy(RunRewardKind.Lab, Entry(t)))
            && new[] { RunEventChoices.Card, RunEventChoices.Swap, RunEventChoices.Duplicate }.All(c => RunCopyMarks.AddsCopy(RunRewardKind.Event, Entry(RunShopTab.Event, c)))
            && new[] { RunEventChoices.Cleanse, RunEventChoices.Affix, RunEventChoices.Upgrade, RunEventChoices.Health }.All(c => !RunCopyMarks.AddsCopy(RunRewardKind.Event, Entry(RunShopTab.Event, c)))
            && !RunCopyMarks.AddsCopy(RunRewardKind.Shop, null),
            "copy marks: shop, lab and event pages bring a copy for a card sold, an affix's new copy, a craft, a duplicate, an event's card or swap");

        string fixture = Read("fixtures", "complete-run.json");
        RunEngine Engine(RunDefinition d) => new RunEngine(RunAdmission.Evaluate(d, Playable, Labelled, ClassCards, RunAffixCards.Engine), allowIncomplete: true);
        RunEngine merging = Engine(RunDefinition.Parse(fixture.Replace("\"version\": 1,", "\"version\": 1, \"tripleMerge\": true,")));
        RunEngine plain = Engine(RunDefinition.Parse(fixture));
        RunState run = merging.Start("MAGE", "HERO_08", 42);
        const string card = "CS2_120";
        while (run.Deck.Contains(card)) RunCopies.Remove(run, card);
        string other = run.Deck.First(id => id != card);
        run.Offer = new RunOffer { Kind = RunRewardKind.CardPick, Options = { new RunOption { Cards = { card } }, new RunOption { Cards = { other } } } };
        Check(merging.CopyMark(run, 0) == null && merging.CopyMark(run, 1) != null && merging.CopyMark(run, 5) == null, "copy marks: a card the deck does not hold has none, one it holds has one; an option out of range has none");
        RunCopies.Add(run, card);
        Check(merging.CopyMark(run, 0) == RunCopyMarks.Second, "copy marks: one copy held, the offer is its 2nd");
        RunCopies.Add(run, card);
        Check(merging.CopyMark(run, 0) == RunCopyMarks.Triple && plain.CopyMark(run, 0) == RunCopyMarks.Third,
            "copy marks: two held, the 3rd makes the triple merge with tripleMerge on, a plain 3rd without it");
        RunEngine noGolden = Engine(RunDefinition.Parse(fixture.Replace("\"version\": 1,", "\"version\": 1, \"tripleMerge\": true,")));
        noGolden.GoldenCardsOff = true;
        Check(noGolden.CopyMark(run, 0) == null && noGolden.CopyMark(run, 1) == null, "copy marks: none with golden cards off (remix 8.35)");
        run.Offer.Kind = RunRewardKind.CardRemove;
        Check(merging.CopyMark(run, 0) == null, "copy marks: a removal offer of a held card is not marked");
        run.Offer.Kind = RunRewardKind.LegendaryGift;
        Check(merging.CopyMark(run, 0) == null, "copy marks: a legendary gift is not marked");
        run.Offer = null;
        Check(merging.CopyMark(run, 0) == null, "copy marks: no offer, no mark");
    }

    private static void BossGoldenCards()
    {
        string fixture = Read("fixtures", "complete-run.json");
        const string schedule = "\"bossGolden\": [{ \"fromRound\": 3, \"cards\": 1 }, { \"fromRound\": 5, \"cards\": 2 }, { \"fromRound\": 7, \"cards\": 3 }, { \"fromRound\": 8, \"cards\": 4 }],";
        RunDefinition plain = RunDefinition.Parse(fixture);
        RunDefinition stepped = RunDefinition.Parse(fixture.Replace("\"version\": 1,", "\"version\": 1, " + schedule));
        int Expected(int round) => round >= 8 ? 4 : round >= 7 ? 3 : round >= 5 ? 2 : round >= 3 ? 1 : 0;
        Check(plain.Remix.BossGolden.Count == 0 && !plain.Remix.Any && stepped.Remix.Any
            && Enumerable.Range(1, 8).All(r => stepped.Remix.BossGoldenAt(r) == Expected(r) && plain.Remix.BossGoldenAt(r) == 0),
            "boss golden: none unless the definition asks; then 0, 0, 1, 1, 2, 2, 3, 4");
        RunEngine Engine(RunDefinition d) => new RunEngine(RunAdmission.Evaluate(d, Playable, Labelled, ClassCards, RunAffixCards.Engine), allowIncomplete: true);
        RunEngine engine = Engine(stepped), plainEngine = Engine(plain);
        int goldenSeen = 0;
        foreach (long seed in new long[] { 42, 43, 44 })
        {
            RunState run = engine.Start("MAGE", "HERO_08", seed), twin = plainEngine.Start("MAGE", "HERO_08", seed);
            for (int round = 1; round <= 8 && run.Status == RunStatus.Active; round++)
            {
                RunEncounter encounter = engine.NextEncounter(run), plainEncounter = plainEngine.NextEncounter(twin);
                EncounterSpec spec = encounter.ToSpec(stepped);
                var deck = spec.NpcDeck;
                int golden = encounter.BossGolden?.Values.Sum() ?? 0;
                int canGold = deck.Distinct().Count(id => RunAffixRules.Types.Contains(RunAffixCards.Engine.TypeOf(id)));
                Check(plainEncounter.BossGolden == null && encounter.Boss.Id == plainEncounter.Boss.Id && deck.SequenceEqual(plainEncounter.ToSpec(plain).NpcDeck),
                    "boss golden round " + round + ": the same boss and deck as without the option");
                Check(golden == Math.Min(Expected(round), deck.Count) && (golden == 0) == (encounter.BossGolden == null) && spec.NpcGolden == encounter.BossGolden,
                    "boss golden round " + round + ": " + Expected(round) + " golden cards (" + golden + "), on the spec");
                Check(encounter.BossGolden == null || encounter.BossGolden.All(p => deck.Count(c => c == p.Key) >= p.Value
                        && RunAffixRules.Types.Contains(RunAffixCards.Engine.TypeOf(p.Key)) && (p.Value == 1 || encounter.BossGolden.Count == canGold)),
                    "boss golden round " + round + ": minions, spells or weapons of its deck, one copy per card first");
                Check(engine.NextEncounter(run).BossGolden?.OrderBy(p => p.Key).Select(p => p.Key + p.Value).SequenceEqual(
                        encounter.BossGolden?.OrderBy(p => p.Key).Select(p => p.Key + p.Value) ?? new string[0]) ?? encounter.BossGolden == null,
                    "boss golden round " + round + ": the same seed picks the same cards");
                // The match builds them golden: PREMIUM, a minion's stats x2.
                var built = RunAffixCards.Deck(deck.Select(EngineCards.FromId), spec.NpcAffixes, golden: spec.NpcGolden);
                Check(built.Count(c => c[GameTag.PREMIUM] == 1) == golden
                    && built.Where(c => c[GameTag.PREMIUM] == 1 && c.Type == CardType.MINION).All(c => c[GameTag.ATK] >= EngineCards.FromId(c.Id)[GameTag.ATK]),
                    "boss golden round " + round + ": the boss's deck has " + golden + " golden copies, minions at their own stats (8.28)");
                goldenSeen += golden;
                engine.ResolveFight(run, RunFightResult.Won);
                plainEngine.ResolveFight(twin, RunFightResult.Won);
                while (run.Offer != null) engine.Choose(run, 0);
                while (twin.Offer != null) plainEngine.Choose(twin, 0);
            }
        }
        Check(goldenSeen > 0, "boss golden: the runs met golden boss cards (" + goldenSeen + ")");
        // remix 8.34: with golden cards off ([Remix] GoldenCards = false) the bosses have none either, and the same boss and deck.
        RunEngine offEngine = Engine(stepped);
        offEngine.GoldenCardsOff = true;
        RunState offRun = offEngine.Start("MAGE", "HERO_08", 42), onRun = engine.Start("MAGE", "HERO_08", 42);
        for (int round = 1; round <= 8 && offRun.Status == RunStatus.Active; round++)
        {
            RunEncounter offEncounter = offEngine.NextEncounter(offRun), onEncounter = engine.NextEncounter(onRun);
            Check(offEncounter.BossGolden == null && offEncounter.ToSpec(stepped).NpcGolden == null && offEncounter.Boss.Id == onEncounter.Boss.Id,
                "boss golden off, round " + round + ": no golden boss cards, the same boss");
            offEngine.ResolveFight(offRun, RunFightResult.Won);
            engine.ResolveFight(onRun, RunFightResult.Won);
            while (offRun.Offer != null) offEngine.Choose(offRun, 0);
            while (onRun.Offer != null) engine.Choose(onRun, 0);
        }

        // Which: the boss's core cards first, then its affixed ones, then the rest drawn.
        RunState order = engine.Start("MAGE", "HERO_08", 7);
        var boss = new RunBoss { Id = "golden-test", Deck = new[] { "CS2_120", "CS2_120", "CS2_029", "CS2_106", "CS2_182", "CS2_200", "HERO_08" } };
        var ids = boss.Deck.Distinct().Where(id => RunAffixRules.Types.Contains(RunAffixCards.Engine.TypeOf(id))).ToList();
        var core = new[] { ids[ids.Count - 1] };
        var affixed = new Dictionary<string, List<string>> { { ids[ids.Count - 2], new List<string> { "taunt" } } };
        var two = engine.BossGolden(order, boss, core, boss.Deck, affixed, 2);
        Check(two != null && two.ContainsKey(core[0]) && two.ContainsKey(ids[ids.Count - 2]) && two.Values.Sum() == 2,
            "boss golden: its core card first, then its affixed one");
        var all = engine.BossGolden(order, boss, null, boss.Deck, null, 99);
        Check(all.Values.Sum() == boss.Deck.Count(id => ids.Contains(id)), "boss golden: never more golden copies than the deck has");

        void Rejects(string steps, string why) =>
            Throws<InvalidDataException>(() => RunDefinition.Parse(fixture.Replace("\"version\": 1,", "\"version\": 1, \"bossGolden\": [" + steps + "],")), why);
        Rejects("{ \"fromRound\": 9, \"cards\": 1 }", "boss golden: a round past the run's last is refused");
        Rejects("{ \"fromRound\": 5, \"cards\": 2 }, { \"fromRound\": 3, \"cards\": 1 }", "boss golden: steps out of order are refused");
        Rejects("{ \"fromRound\": 3, \"cards\": 31 }", "boss golden: more than 30 cards is refused");
    }

    private static void BossManaSchedule()
    {
        string fixture = Read("fixtures", "complete-run.json");
        const string schedule = "\"bossMana\": [{ \"fromRound\": 3, \"mana\": 1 }, { \"fromRound\": 6, \"mana\": 2 }],";
        RunDefinition plain = RunDefinition.Parse(fixture);
        RunDefinition stepped = RunDefinition.Parse(fixture.Replace("\"version\": 1,", "\"version\": 1, " + schedule));
        int Expected(int round) => round >= 6 ? 2 : round >= 3 ? 1 : 0;
        Check(plain.BossManaSchedule.Count == 0 && plain.Rounds.All(r => r.BossStartingMana == (r.Number == 8 ? 2 : 0)), "boss mana: none unless the definition asks");
        Check(stepped.BossManaSchedule.Select(s => s.Key + ":" + s.Value).SequenceEqual(new[] { "3:1", "6:2" })
            && stepped.Rounds.All(r => r.BossStartingMana == Expected(r.Number)), "boss mana: 0, 0, then 1 in rounds 3-5 and 2 in rounds 6-8");
        Check(RunDefinition.Parse(fixture.Replace("\"version\": 1,", "\"version\": 1, \"bossMana\": [{ \"fromRound\": 2, \"mana\": 1 }],")).Round(8).BossStartingMana == 2,
            "boss mana: a round's own higher mana stays");
        var engine = new RunEngine(RunAdmission.Evaluate(stepped, Playable, Labelled), allowIncomplete: true);
        var plainEngine = new RunEngine(RunAdmission.Evaluate(plain, Playable, Labelled), allowIncomplete: true);
        RunState run = engine.Start("MAGE", "HERO_08", 42), twin = plainEngine.Start("MAGE", "HERO_08", 42);
        for (int round = 1; round <= 8; round++)
        {
            RunEncounter encounter = engine.NextEncounter(run), plainEncounter = plainEngine.NextEncounter(twin);
            EncounterSpec spec = encounter.ToSpec(stepped);
            Check(encounter.Round == round && encounter.BossStartingMana == Expected(round) && spec.NpcStartingMana == Expected(round),
                "boss mana round " + round + ": the boss's fight starts with " + Expected(round) + " crystals");
            Check(encounter.PlayerHealth == plainEncounter.PlayerHealth && spec.PlayerStartingHealth == plainEncounter.ToSpec(plain).PlayerStartingHealth,
                "boss mana round " + round + ": the player is unchanged");
            engine.ResolveFight(run, RunFightResult.Won);
            plainEngine.ResolveFight(twin, RunFightResult.Won);
            while (run.Offer != null) engine.Choose(run, 0);
            while (twin.Offer != null) plainEngine.Choose(twin, 0);
            if (run.Status != RunStatus.Active) break;
        }
        void Rejects(string steps, string why) =>
            Throws<InvalidDataException>(() => RunDefinition.Parse(fixture.Replace("\"version\": 1,", "\"version\": 1, \"bossMana\": [" + steps + "],")), why);
        Rejects("{ \"fromRound\": 9, \"mana\": 1 }", "boss mana: a round past the run's last is refused");
        Rejects("{ \"fromRound\": 6, \"mana\": 2 }, { \"fromRound\": 3, \"mana\": 1 }", "boss mana: steps out of order are refused");
        Rejects("{ \"fromRound\": 3, \"mana\": 10 }", "boss mana: more than 9 crystals is refused (the first turn adds one, up to 10)");
    }

    // Loot as single picks ("lootPick", make_remix.py --loot-picks 3): each pick is one card out of three, from three different
    // admitted buckets of the class, on the treasure screen; picks follow each other like the draft, and each one can be skipped
    // (only that pick) or rerolled. A card the deck holds can come back.
    private static void LootPicks()
    {
        string fixture = Read("fixtures", "complete-run.json");
        const string round2 = "{ \"round\": 2, \"rewards\": [\"loot\"] }";
        Check(fixture.Contains(round2), "loot pick: the fixture's round 2 offers loot");
        string json = fixture.Replace(round2, "{ \"round\": 2, \"rewards\": [\"lootPick\", \"lootPick\", \"lootPick\", \"cardPick\"] }")
            .Replace("\"version\": 1,", "\"version\": 1, \"rerolls\": 1,");
        RunDefinition definition = RunDefinition.Parse(json);
        Check(definition.Round(2).Rewards.SequenceEqual(new[] { RunRewardKind.LootPick, RunRewardKind.LootPick, RunRewardKind.LootPick, RunRewardKind.CardPick }),
            "loot pick: parsed as a reward kind, once per pick");
        RunAdmission admission = RunAdmission.Evaluate(definition, Playable, Labelled, ClassCards);
        Check(admission.Problems().All(p => p.Contains("cards for single picks")), "loot pick: no readiness problem of its own: " + string.Join("; ", admission.Problems()));
        var engine = new RunEngine(admission, allowIncomplete: true);
        int Dbf(string id) => EngineCards.FromId(id).AssetId;
        int ClassId(string cls) => (int)Enum.Parse(typeof(CardClass), cls);
        int HeroHealth(string id) => EngineCards.FromId(id)[GameTag.HEALTH];
        var buckets = definition.Buckets.Where(b => b.Class == "MAGE" && admission.Buckets.Contains(b.Id)).ToList();
        Check(buckets.Count >= RunAdmission.OfferSize, "loot pick: the fixture's Mage has three admitted buckets");
        var loot = new HashSet<string>(buckets.SelectMany(admission.Pool));
        string Describe(RunState s) => s.Offer == null ? "" : s.Offer.Kind + ":" + string.Join(",", s.Offer.Options.SelectMany(o => o.Cards));
        int picks = 0, skips = 0, again = 0, rerolls = 0, single = 0;
        for (long seed = 0; seed < 40; seed++)
        {
            RunState run = engine.Start("MAGE", "HERO_08", seed), twin = engine.Start("MAGE", "HERO_08", seed);
            foreach (RunState r in new[] { run, twin })
            {
                engine.ResolveFight(r, RunFightResult.Won);
                while (r.Offer != null) engine.Choose(r, 0);
                engine.ResolveFight(r, RunFightResult.Won);
            }
            for (int pick = 0; pick < 3; pick++)
            {
                RunOffer offer = run.Offer;
                Check(offer != null && offer.Kind == RunRewardKind.LootPick && run.PendingRewards.Count(k => k == RunRewardKind.LootPick) == 2 - pick,
                    "loot pick " + pick + ": the picks follow each other");
                Check(Describe(run) == Describe(twin), "loot pick: the same seed offers the same cards");
                var cards = offer.Options.SelectMany(o => o.Cards).ToList();
                Check(offer.Options.Count == RunAdmission.OfferSize && offer.Options.All(o => o.Cards.Count == 1 && o.Title == null)
                    && cards.Distinct().Count() == cards.Count && cards.All(loot.Contains),
                    "loot pick: three different cards of the class's buckets, one per option, no title");
                var shown = RunSaveData.Project(definition, run, null, engine.PlayerHealth(run), Dbf, ClassId, HeroHealth);
                Check(shown[RunSaveData.TreasureOption].SequenceEqual(cards.Select(id => (long)Dbf(id))) && shown[RunSaveData.LootOptionA].Length == 0,
                    "loot pick: shown on the treasure screen");
                Check(engine.CanSkip(run), "loot pick: can be skipped");
                if (cards.Any(run.Deck.Contains)) again++;
                if (pick == 1 && seed % 4 == 0)
                {
                    var deck = run.Deck.ToList();
                    engine.Skip(run);
                    engine.Skip(twin);
                    Check(run.Deck.SequenceEqual(deck) && run.Offer?.Kind == RunRewardKind.LootPick && run.PendingRewards.Count == 1,
                        "loot pick: a skip skips that pick only");
                    skips++;
                    continue;
                }
                if (pick == 0 && seed % 4 == 1)
                {
                    engine.Reroll(run);
                    engine.Reroll(twin);
                    Check(run.Offer.Kind == RunRewardKind.LootPick && run.PendingRewards.Count == 3 && run.Rerolls == 1 && Describe(run) == Describe(twin),
                        "loot pick: a reroll draws that pick again");
                    rerolls++;
                }
                int index = (int)((seed + pick) % run.Offer.Options.Count);
                string chosen = run.Offer.Options[index].Cards[0];
                int before = run.Deck.Count;
                engine.Choose(run, index);
                engine.Choose(twin, index);
                Check(run.Deck.Count == before + 1 && run.Deck.Last() == chosen, "loot pick: the chosen card joins the deck");
                picks++;
            }
            // The fixture's pick pool is small: a single pick with nothing left to show is passed over.
            Check(run.PendingRewards.Count == 0 && (run.Offer?.Kind == RunRewardKind.CardPick || run.Offer == null && run.NextBoss != null),
                "loot pick: the round's single pick follows the three loot picks");
            if (run.Offer != null) single++;
        }
        Check(picks > 0 && skips > 0 && rerolls > 0 && again > 0 && single > 0,
            "loot pick: picks, skips, rerolls, a card the deck holds offered again, the single pick after (" + picks + "/" + skips + "/" + rerolls + "/" + again + "/" + single + ")");
    }

    // remix.7.2 (make_remix.py --affix-chance 100 --draft-affixes): every card of a loot pick, a loot bundle, a single pick,
    // an active treasure and a starting draft pick shows an affix while it can take one; passive treasures and removals never
    // do. The draft rolls at round 1: mostly common.
    private static void AffixesEverywhere()
    {
        string fixture = Read("fixtures", "complete-run.json");
        const string round2 = "{ \"round\": 2, \"rewards\": [\"loot\"] }";
        const string friends = "\"title\": \"LOOTA_Mage_22\", \"source\": \"fixture\",";
        string json = fixture.Replace(round2, "{ \"round\": 2, \"rewards\": [\"passiveTreasure\", \"activeTreasure\", \"lootPick\", \"lootPick\", \"lootPick\", \"cardPick\", \"cardRemove\", \"loot\"] }")
            .Replace(friends, friends + " \"pool\": \"class\",");
        string block = AffixBlock.Replace("\"chance\": [10, 15, 25, 35, 45, 55, 65, 75]", "\"chance\": 100");
        RunDefinition plain = RunDefinition.Parse(json.Replace("\"version\": 1,", "\"version\": 1, \"draftStart\": 3, " + block));
        RunDefinition drafted = RunDefinition.Parse(json.Replace("\"version\": 1,", "\"version\": 1, \"draftStart\": 3, " + block.Replace("\"deckBias\": true,", "\"deckBias\": true, \"draft\": true,")));
        Check(!plain.Affixes.Draft && drafted.Affixes.Draft, "affix everywhere: \"draft\" parsed, off unless asked");
        var plainEngine = new RunEngine(RunAdmission.Evaluate(plain, Playable, Labelled, ClassCards, RunAffixCards.Engine), allowIncomplete: true);
        var engine = new RunEngine(RunAdmission.Evaluate(drafted, Playable, Labelled, ClassCards, RunAffixCards.Engine), allowIncomplete: true);
        RunState noDraft = plainEngine.Start("MAGE", "HERO_08", 1);
        Check(noDraft.Offer?.Kind == RunRewardKind.Draft && noDraft.Offer.Options.All(o => o.Affixes == null), "affix everywhere: without \"draft\", a draft pick rolls none");
        var rolling = new[] { RunRewardKind.Draft, RunRewardKind.LootPick, RunRewardKind.Loot, RunRewardKind.CardPick, RunRewardKind.ActiveTreasure };
        var seen = new HashSet<RunRewardKind>();
        var draftTiers = new Dictionary<string, int>();
        int shown = 0, none = 0;
        for (long seed = 0; seed < 150; seed++)
        {
            RunState run = engine.Start("MAGE", "HERO_08", seed);
            while (run.Status == RunStatus.Active && (run.Round <= 2 || run.Offer != null))
            {
                if (run.Offer == null) { engine.ResolveFight(run, RunFightResult.Won); continue; }
                RunOffer offer = run.Offer;
                seen.Add(offer.Kind);
                if (rolling.Contains(offer.Kind))
                {
                    Check(offer.Options.All(o => o.Affixes != null && o.Affixes.Count == o.Cards.Count), "affix everywhere " + offer.Kind + ": every card rolls");
                    foreach (RunOption option in offer.Options)
                        for (int i = 0; i < option.Cards.Count; i++)
                        {
                            List<string> held = null; // remix 8.15: an offered card is a new copy
                            if (option.Affixes[i] != null) shown++;
                            else
                            {
                                none++;
                                // At 100%, a card shows none only when it can take none (at the cap, or nothing of its type left
                                // that no copy holds and no other slot of the option brings: remix 8.15, RunCopies.Taken).
                                var taken = RunCopies.Taken(run, option.Cards[i]);
                                for (int j = 0; j < option.Cards.Count; j++)
                                    if (j != i && option.Cards[j] == option.Cards[i] && option.Affixes[j] != null) taken.Add(option.Affixes[j]);
                                Check(drafted.Affixes.Roll(RunAffixCards.Engine, option.Cards[i], held, run.Deck, new Random(7), 1, force: true, taken: taken) == null,
                                    "affix everywhere: a card without an affix could take none");
                            }
                            if (offer.Kind == RunRewardKind.Draft && option.Affixes[i] != null)
                            {
                                string tier = drafted.Affixes.TierOf(RunAffixCards.Engine.TypeOf(option.Cards[i]), option.Affixes[i]);
                                draftTiers[tier] = draftTiers.TryGetValue(tier, out int n) ? n + 1 : 1;
                            }
                        }
                }
                else Check(offer.Options.All(o => o.Affixes == null), "affix everywhere " + offer.Kind + ": never rolls");
                engine.Choose(run, (int)(seed % offer.Options.Count));
            }
        }
        Check(rolling.All(seen.Contains) && seen.Contains(RunRewardKind.PassiveTreasure) && seen.Contains(RunRewardKind.CardRemove),
            "affix everywhere: every kind offered (" + string.Join(", ", seen) + ")");
        Check(shown > 0 && none * 20 < shown, "affix everywhere: nearly every offered card shows an affix (" + shown + " / " + none + ")");
        int draftCount = draftTiers.Values.Sum();
        double common = draftCount == 0 ? 0 : (double)(draftTiers.TryGetValue("common", out int c) ? c : 0) / draftCount;
        // Round 1 weighs 80/18/2 (late rounds 30/30/40), shifted by cards that cannot take a common affix (the fixture's spells).
        Check(draftCount > 600 && common > 0.65 && !draftTiers.ContainsKey("legendary") && !draftTiers.ContainsKey("mythic"),
            "affix everywhere: the draft rolls round 1's tiers (" + string.Join(", ", draftTiers.Select(p => p.Key + " " + p.Value)) + ")");
    }

    // The remix's affix rules (make_remix.py --affixes writes the same block): "start mega-vanilla, end cosmic", the chance
    // from 10% (round 1) to 75% (round 8), tiers from 80/18/2 (rounds 1-2) to 30/30/25/12/3 (rounds 7-8) with legendary and
    // mythic folded into epic until their pools exist; three per card, deck bias on.
    internal const string AffixBlock = "\"affixes\": { \"chance\": [10, 15, 25, 35, 45, 55, 65, 75], \"maxPerCard\": 3, \"deckBias\": true, "
        + "\"tiers\": { \"common\": 80, \"rare\": 18, \"epic\": 2, \"legendary\": 0, \"mythic\": 0 }, "
        + "\"lateTiers\": { \"common\": 30, \"rare\": 30, \"epic\": 25, \"legendary\": 12, \"mythic\": 3 }, \"curve\": { \"early\": 2, \"late\": 7 }, "
        + "\"foldInto\": { \"legendary\": \"epic\", \"mythic\": \"epic\" }, \"pity\": { \"tier\": \"legendary\", \"round\": 6 }, "
        + "\"pools\": { "
        + "\"MINION\": { \"common\": [\"taunt\", \"rush\", \"lifesteal\", \"spell-damage\", \"veteran\", \"reinforced\", \"sharpened\", \"fortified\", \"last-gift\"], "
        + "\"rare\": [\"divine-shield\", \"windfury\", \"poisonous\", \"stealth\", \"reborn\", \"elusive\", \"cost-1\", \"scholar\", \"apprentice\", \"empowered\", \"vengeance\", \"parasite\"], "
        + "\"epic\": [\"mega-windfury\", \"cost-2\", \"deathrattle-copy\", \"battlecry-discover\", \"spellforged\", \"bloodforged\", \"necromancer\", \"recycling\"] }, "
        + "\"WEAPON\": { \"common\": [\"sharpened\", \"durability\", \"fortified\"], \"rare\": [\"lifesteal\", \"windfury\", \"repairing\", \"soulbound\"], "
        + "\"epic\": [\"poisonous\", \"executioner\", \"arcane-blade\", \"immune-attacking\"] }, "
        + "\"SPELL\": { \"common\": [\"lifesteal\", \"fortified\", \"potent\"], \"rare\": [\"twinspell\", \"resourceful\", \"refund\"], "
        + "\"epic\": [\"cost-1\", \"cost-2\", \"echo\", \"replication\", \"overcharged\"] } } },";

    // remix.8's block (make_remix.py --legendary-affixes): legendary and mythic pools, no folding, a mythic outside the cap.
    internal static readonly string LegendaryBlock = AffixBlock
        .Replace("\"foldInto\": { \"legendary\": \"epic\", \"mythic\": \"epic\" }, ", "\"uncapped\": [\"mythic\"], ")
        .Replace("\"recycling\"] }, ", "\"recycling\"], \"legendary\": [\"echo-infinite\", \"multiplier\", \"legacy\", \"evolution\", \"soul-collector\", \"domination\", \"immortal-soul\"], "
            + "\"mythic\": [\"cost-0\", \"swarm\", \"boomerang\", \"genesis\", \"reincarnation\"] }, ")
        .Replace("\"arcane-blade\", \"immune-attacking\"] }, ", "\"arcane-blade\"], \"legendary\": [\"eternal\", \"soul-steal\", \"devourer\", \"immune-attacking\"], \"mythic\": [\"cost-0\"] }, ")
        .Replace("\"overcharged\"] } } },", "\"overcharged\"], \"legendary\": [\"eternal-knowledge\", \"arcane-mastery\"], \"mythic\": [\"cost-0\"] } } },");

    // The same pools, every offered card rolling and no deck bias: for tier shares and per-card checks.
    internal static readonly string EveryCardBlock = AffixBlock.Replace("\"chance\": [10, 15, 25, 35, 45, 55, 65, 75]", "\"chance\": 100").Replace("\"deckBias\": true", "\"deckBias\": false");

    private static RunDefinition AffixDefinition(string fixture, string block = AffixBlock) =>
        RunDefinition.Parse(fixture.Replace("\"version\": 1,", "\"version\": 1, " + block));

    // A collectible card of the type with the printed keyword (or none), for native checks.
    private static string SampleCard(CardType type, GameTag tag, bool has) =>
        EngineCards.All.Where(c => c.Collectible && c.Implemented && c.Type == type && (c[tag] > 0) == has
            && (has || RunAffixes.Native(c).Count == 0) && c.Cost >= 1 && !c.ChooseOne && !c.IsSecret && !c.IsQuest)
            .OrderBy(c => c.Id, StringComparer.Ordinal).First().Id;

    // The roll: deterministic per seed, the chance and the tier weights hold, never a printed or held keyword (numbers
    // stack), at most three per card.
    private static void AffixRolls()
    {
        RunAffixRules shipped = AffixDefinition(Read("fixtures", "complete-run.json")).Affixes;
        Check(shipped.MaxPerCard == 3 && shipped.Chances.SequenceEqual(new[] { 10.0, 15, 25, 35, 45, 55, 65, 75 }) && shipped.DeckBias
            && shipped.Tiers.Select(t => t.Value).SequenceEqual(new[] { 80.0, 18, 2, 0, 0 }) && shipped.CurveEarly == 2 && shipped.CurveLate == 7
            && shipped.FoldInto["mythic"] == "epic" && shipped.PityTier == "legendary" && shipped.PityRound == 6, "affix: rules parsed");
        RunAffixRules rules = AffixDefinition(Read("fixtures", "complete-run.json"), EveryCardBlock).Affixes;
        Check(RunDefinition.Parse(Read("fixtures", "complete-run.json")).Affixes == null, "affix: none unless the definition has some");
        IRunAffixCards cards = RunAffixCards.Engine;
        Check(rules.AllAffixes().All(cards.Knows), "affix: every pooled affix is one the engine applies");

        string vanilla = "CS2_120";
        Check(cards.Native(vanilla).Count == 0 && cards.TypeOf(vanilla) == "MINION", "affix: River Crocolisk has no keyword");
        string Roll(long seed, string card, IReadOnlyCollection<string> held = null) => rules.Roll(cards, card, held, null, new Random((int)seed));
        Check(Enumerable.Range(0, 50).All(i => Roll(i, vanilla) == Roll(i, vanilla)), "affix: the same seed rolls the same affix");
        Check(Enumerable.Range(0, 50).Select(i => Roll(i, vanilla)).Distinct().Count() > 5, "affix: seeds roll different affixes");

        // Tiers by round over many seeds on a card every affix fits: 80/18/2 early, 30/30/40 late (legendary 12 and mythic 3
        // folded into epic), linear in between (round 4: 60 / 22.8 / 11.2 + 4.8 + 1.2).
        var tierOf = rules.Pools["MINION"].SelectMany(t => t.Value.Select(a => new { a, t.Key })).ToDictionary(x => x.a, x => x.Key);
        const int rolls = 20000;
        foreach (var expect in new[] { new[] { 1, 80, 18, 2.0 }, new[] { 2, 80, 18, 2.0 }, new[] { 4, 60, 22.8, 17.2 }, new[] { 7, 30, 30, 40.0 }, new[] { 8, 30, 30, 40.0 } })
        {
            int round = (int)expect[0];
            var counts = Enumerable.Range(0, rolls).Select(i => tierOf[rules.Roll(cards, vanilla, null, null, new Random(i), round)])
                .GroupBy(t => t).ToDictionary(g => g.Key, g => g.Count());
            double Share(string tier) => counts.TryGetValue(tier, out int n) ? (double)n / rolls : 0;
            Check(Math.Abs(Share("common") - expect[1] / 100) < 0.015 && Math.Abs(Share("rare") - expect[2] / 100) < 0.015 && Math.Abs(Share("epic") - expect[3] / 100) < 0.015,
                "affix: round " + round + " tiers roll about " + expect[1] + "/" + expect[2] + "/" + expect[3] + " (" + Share("common") + " / " + Share("rare") + " / " + Share("epic") + ")");
        }
        Check(Math.Abs(rules.TypeWeightsAt("MINION", 8).Single(p => p.Key == "epic").Value - 40) < 1e-9 && rules.TypeWeightsAt("MINION", 8).All(p => p.Key != "legendary"),
            "affix: legendary and mythic fold into epic while they have no pool");
        // The shipped chance per round, over many seeds.
        var chances = new[] { 10, 15, 25, 35, 45, 55, 65, 75 };
        for (int round = 1; round <= 8; round++)
        {
            double rolled = Enumerable.Range(0, rolls).Count(i => shipped.Roll(cards, vanilla, null, null, new Random(i), round) != null) / (double)rolls;
            Check(Math.Abs(rolled - chances[round - 1] / 100.0) < 0.015, "affix: round " + round + " rolls on about " + chances[round - 1] + "% of cards (" + rolled + ")");
        }
        Check(shipped.ChanceAt(9) == 75 && shipped.ChanceAt(0) == 10, "affix: rounds past the list keep its ends");

        // Cards with printed keywords and of each type, rolled and merged again and again.
        var sample = new[] {
            vanilla, SampleCard(CardType.MINION, GameTag.TAUNT, true), SampleCard(CardType.MINION, GameTag.WINDFURY, true),
            SampleCard(CardType.MINION, GameTag.DEATHRATTLE, true), SampleCard(CardType.MINION, GameTag.BATTLECRY, true),
            SampleCard(CardType.MINION, GameTag.STEALTH, true), SampleCard(CardType.MINION, GameTag.DIVINE_SHIELD, true),
            "CS2_106", "CS2_024", "CS2_008",
        };
        int merged = 0;
        for (int seed = 0; seed < 400; seed++)
        {
            var map = new Dictionary<string, List<string>>(StringComparer.Ordinal);
            var random = new Random(seed);
            for (int round = 0; round < 8; round++)
                foreach (string card in sample)
                {
                    map.TryGetValue(card, out var held);
                    string affix = rules.Roll(cards, card, held, null, random, round + 1);
                    if (held != null && held.Count >= rules.MaxPerCard) Check(affix == null, "affix: a card at the cap rolls none");
                    if (affix == null) continue;
                    var native = cards.Native(card);
                    Check(RunAffixes.Stacks(affix) || !native.Contains(affix) && (held == null || !held.Contains(affix)),
                        "affix: never a printed or held keyword (" + card + " " + affix + ")");
                    Check(rules.Merge(cards, map, card, affix), "affix: a rolled affix merges");
                    merged++;
                }
            foreach (var entry in map)
            {
                var once = entry.Value.Where(a => !RunAffixes.Stacks(a)).ToList();
                Check(entry.Value.Count <= 3 && once.Distinct().Count() == once.Count, "affix: at most three, no keyword twice");
                EngineCard card = EngineCards.FromId(entry.Key);
                Check(RunAffixes.EffectiveCost(card, entry.Value) >= 0 && RunAffixes.Apply(card, entry.Value) != null, "affix: the held list applies");
            }
        }
        Check(merged > 1000, "affix: many rolls merged");
        Check(Enumerable.Range(0, 3000).Any(i => {
            var map = new Dictionary<string, List<string>>(StringComparer.Ordinal);
            var random = new Random(i);
            for (int k = 0; k < 6; k++) { map.TryGetValue("CS2_029", out var held); string a = rules.Roll(cards, "CS2_029", held, null, random, 8); if (a != null) rules.Merge(cards, map, "CS2_029", a); }
            return map.TryGetValue("CS2_029", out var list) && list.Count(a => a.StartsWith("cost-")) >= 2;
        }), "affix: cost affixes stack on one card in play");

        AffixEligibility(cards);

        // remix.8 (make_remix.py --legendary-affixes): legendary and mythic pools of their own, no folding, a mythic outside the cap.
        RunAffixRules legendary = AffixDefinition(Read("fixtures", "complete-run.json"), LegendaryBlock).Affixes;
        Check(legendary.AllAffixes().All(cards.Knows) && legendary.FoldInto.Count == 0 && legendary.Uncapped.SequenceEqual(new[] { "mythic" })
            && legendary.TierOf("WEAPON", "immune-attacking") == "legendary", "affix remix.8: rules parsed, every affix known");
        RunAffixRules everyLegendary = AffixDefinition(Read("fixtures", "complete-run.json"),
            LegendaryBlock.Replace("\"chance\": [10, 15, 25, 35, 45, 55, 65, 75]", "\"chance\": 100").Replace("\"deckBias\": true", "\"deckBias\": false")).Affixes;
        var lateTiers = Enumerable.Range(0, rolls).Select(i => everyLegendary.TierOf("MINION", everyLegendary.Roll(cards, vanilla, null, null, new Random(i), 8)))
            .GroupBy(t => t).ToDictionary(g => g.Key, g => g.Count() / (double)rolls);
        Check(Math.Abs(lateTiers["epic"] - 0.25) < 0.015 && Math.Abs(lateTiers["legendary"] - 0.12) < 0.012 && Math.Abs(lateTiers["mythic"] - 0.03) < 0.006,
            "affix remix.8: round 8 rolls epic 25, legendary 12, mythic 3 (" + lateTiers["epic"] + ", " + lateTiers["legendary"] + ", " + lateTiers["mythic"] + ")");
        Check(!lateTiers.ContainsKey("legendary") || Enumerable.Range(0, 2000).All(i => everyLegendary.TierOf("MINION", everyLegendary.Roll(cards, vanilla, null, null, new Random(i), 1)) != "legendary"),
            "affix remix.8: no legendary in round 1");
        var full = new[] { "taunt", "rush", "lifesteal" };
        Check(legendary.Allowed(cards, vanilla, full, "cost-0") && legendary.Allowed(cards, vanilla, full, "swarm") && !legendary.Allowed(cards, vanilla, full, "veteran")
            && legendary.Allowed(cards, vanilla, new[] { "taunt", "rush", "cost-0" }, "lifesteal"), "affix remix.8: a mythic neither counts toward the cap nor waits for it");
        Check(Enumerable.Range(0, 200).All(i => legendary.TierOf("MINION", legendary.Roll(cards, vanilla, null, null, new Random(i), 1, "legendary", force: true)) == "legendary"),
            "affix remix.8: a forced roll of one tier always gives it (the pity rule)");

        // Every card takes every affix it may: a card whose own power stops for a decision (a Discover, a Choose One, a recipe)
        // must still build (remix.8 crash: a run deck that could not start its fight).
        var everyAffix = rules.AllAffixes().Concat(legendary.AllAffixes()).Distinct().ToList();
        var broken = new List<string>();
        int applied = 0, resumable = 0;
        foreach (EngineCard card in EngineCards.All.Where(c => c.Collectible && c.Implemented))
            foreach (string affix in everyAffix)
                if (cards.CanTake(card.Id, new string[0], affix))
                    try
                    {
                        EngineCard variant = RunAffixes.Apply(card, new[] { affix });
                        applied++;
                        if (variant.Power?.PowerTask is SabberStoneCore.Tasks.SuspendableTask || variant.Power?.DeathrattleTask is SabberStoneCore.Tasks.SuspendableTask) resumable++;
                    }
                    catch (Exception error) { broken.Add(card.Id + " " + affix + ": " + error.Message); }
        Check(broken.Count == 0 && applied > 10000, "affix: every card takes every affix it may (" + applied + " applied, " + resumable
            + " resumable; " + broken.Count + " broken: " + string.Join("; ", broken.Take(5)) + ")");

        // Deck bias: an affix printed on three deck cards rolls more often.
        RunAffixRules biased = AffixDefinition(Read("fixtures", "complete-run.json"), EveryCardBlock.Replace("\"deckBias\": false", "\"deckBias\": true")).Affixes;
        string taunter = SampleCard(CardType.MINION, GameTag.TAUNT, true);
        var tauntDeck = Enumerable.Repeat(taunter, 3).ToList();
        int plain = Enumerable.Range(0, rolls).Count(i => biased.Roll(cards, vanilla, null, null, new Random(i)) == "taunt");
        int bias = Enumerable.Range(0, rolls).Count(i => biased.Roll(cards, vanilla, null, tauntDeck, new Random(i)) == "taunt");
        Check(bias > plain * 1.3, "affix: deck bias favors the deck's keywords (taunt " + plain + " -> " + bias + ")");
    }

    // Compatible, effective and safe (DISENO.md "Elegibilidad"), on what the card already holds.
    private static void AffixEligibility(IRunAffixCards cards)
    {
        bool Can(string id, string affix, params string[] held) => cards.CanTake(id, held, affix);
        const string croc = "CS2_120", moonfire = "CS2_008", frostbolt = "CS2_024", fireball = "CS2_029", intellect = "CS2_023", axe = "CS2_106";
        string oneCost = EngineCards.All.Where(c => c.Collectible && c.Implemented && c.Type == CardType.MINION && c.Cost == 1 && !c.ChooseOne)
            .OrderBy(c => c.Id, StringComparer.Ordinal).First().Id;
        string noAttack = EngineCards.All.Where(c => c.Collectible && c.Implemented && c.Type == CardType.MINION && c[GameTag.ATK] == 0
            && c[GameTag.WINDFURY] == 0 && c[GameTag.POISONOUS] == 0 && c[GameTag.LIFESTEAL] == 0 && c.Power?.Trigger == null)
            .OrderBy(c => c.Id, StringComparer.Ordinal).First().Id;
        // Cost: never below 0, an Echo spell never at 0.
        Check(!Can(moonfire, "cost-1") && !Can(moonfire, "echo"), "affix: a 0-cost spell takes no cost affix and no Echo");
        Check(Can(oneCost, "cost-1") && !Can(oneCost, "cost-2") && !Can(oneCost, "cost-1", "cost-1"), "affix: no cost-2 on a 1-cost card (" + oneCost + ")");
        Check(Can(fireball, "cost-2", "cost-1", "cost-1") && Can(fireball, "cost-1", "cost-1", "cost-2") && !Can(fireball, "cost-2", "cost-1", "cost-2"),
            "affix: cost affixes stack down to 0");
        Check(Can(croc, "cost-1", "cost-1") && !Can(croc, "cost-1", "cost-1", "cost-1") && RunAffixes.Apply(EngineCards.FromId(croc), new[] { "cost-1", "cost-1" }).Cost == 0,
            "affix: a 2-cost minion goes to 0, no further");
        Check(!Can(frostbolt, "echo", "cost-2") && Can(frostbolt, "cost-1", "echo") && !Can(frostbolt, "cost-2", "echo"),
            "affix: Echo never on a spell that ends at 0");
        // Attack: Windfury, Poisonous and minion Lifesteal need some.
        Check(!Can(noAttack, "windfury") && !Can(noAttack, "poisonous") && !Can(noAttack, "lifesteal") && Can(noAttack, "windfury", "sharpened"),
            "affix: no Windfury, Poisonous or Lifesteal on a 0-attack minion (" + noAttack + ")");
        // Keywords never twice, numbers stack; Mega-Windfury upgrades Windfury, not the other way.
        Check(!Can(croc, "taunt", "taunt") && Can(croc, "spell-damage", "spell-damage") && Can(croc, "veteran", "veteran"), "affix: keywords once, numbers stack");
        Check(Can(croc, "mega-windfury", "windfury") && !Can(croc, "windfury", "mega-windfury"), "affix: Mega-Windfury over Windfury, not under");
        // Spells: the spell-damage affixes only on damage spells; card types.
        Check(!Can(intellect, "lifesteal") && !Can(intellect, "potent") && Can(frostbolt, "potent") && Can(frostbolt, "overcharged") && Can(intellect, "resourceful"),
            "affix: Lifesteal and spell-damage boosts only on damage spells");
        Check(!Can(croc, "durability") && !Can(axe, "taunt") && !Can(frostbolt, "rush") && Can(axe, "arcane-blade") && Can(axe, "durability", "durability"),
            "affix: affixes only on their card types");
        // A card whose own trigger works from the hand keeps it alone.
        string handTrigger = EngineCards.All.Where(c => c.Collectible && c.Implemented && c.Type == CardType.MINION && c[GameTag.ATK] > 0
            // Without Taunt of its own, so the Taunt affix can show it is still allowed (BE_171 has Taunt).
            && c[GameTag.TAUNT] == 0 && c.Power?.Trigger != null && !(c.Power.Trigger is MultiTrigger) && c.Power.Trigger.TriggerActivation != TriggerActivation.PLAY)
            .OrderBy(c => c.Id, StringComparer.Ordinal).Select(c => c.Id).FirstOrDefault();
        Check(handTrigger == null || !Can(handTrigger, "vengeance") && Can(handTrigger, "taunt"), "affix: no trigger affix on a card with a hand trigger (" + handTrigger + ")");
    }

    // Offers carry one affix per card; choosing adds them to the card's list (every copy), up to the cap.
    private static void AffixOffers()
    {
        string fixture = Read("fixtures", "complete-run.json");
        RunDefinition definition = AffixDefinition(fixture.Replace("{ \"round\": 2, \"rewards\": [\"loot\"] }",
            "{ \"round\": 2, \"rewards\": [\"cardPick\", \"activeTreasure\", \"passiveTreasure\", \"cardRemove\", \"loot\"] }")
            .Replace("\"title\": \"LOOTA_Mage_22\", \"source\": \"fixture\",", "\"title\": \"LOOTA_Mage_22\", \"source\": \"fixture\", \"pool\": \"class\","));
        RunAdmission admission = RunAdmission.Evaluate(definition, Playable, Labelled, ClassCards, RunAffixCards.Engine);
        Check(!RunAdmission.Evaluate(definition, Playable, Labelled, ClassCards).Problems().All(p => !p.StartsWith("affixes")),
            "affix: a definition with affixes needs the card answers");
        Check(RunAdmission.Evaluate(AffixDefinition(fixture, AffixBlock.Replace("\"potent\"]", "\"potent-9\"]")), Playable, Labelled, null, RunAffixCards.Engine)
            .Problems().Any(p => p == "affixes: unknown affix potent-9"), "affix: an unknown affix is a readiness problem");
        var engine = new RunEngine(admission, allowIncomplete: true);
        string Describe(RunState s) => string.Join("|", s.Offer?.Options.Select(o => string.Join(",", o.Cards) + "/" + string.Join(",", o.Affixes ?? new List<string>()))
            ?? new string[0]) + "#" + string.Join(";", s.Deck.Distinct().OrderBy(id => id, StringComparer.Ordinal)
                .Select(id => id + "=" + string.Join("/", RunCopies.Of(s, id).Select(c => string.Join(",", c.Affixes)))));
        var kinds = new HashSet<RunRewardKind>();
        int offered = 0, none = 0;
        for (long seed = 0; seed < 20; seed++)
        {
            RunState a = engine.Start("MAGE", "HERO_08", seed), b = engine.Start("MAGE", "HERO_08", seed);
            while (a.Status == RunStatus.Active && (a.Round <= 3 || a.Offer != null))
            {
                Check(Describe(a) == Describe(b), "affix: the same seed offers the same affixes");
                if (a.Offer == null) { engine.ResolveFight(a, RunFightResult.Won); engine.ResolveFight(b, RunFightResult.Won); continue; }
                RunOffer offer = a.Offer;
                bool rolls = offer.Kind == RunRewardKind.Loot || offer.Kind == RunRewardKind.CardPick || offer.Kind == RunRewardKind.ActiveTreasure;
                Check(rolls ? offer.Options.All(o => o.Affixes != null && o.Affixes.Count == o.Cards.Count) : offer.Options.All(o => o.Affixes == null),
                    "affix " + offer.Kind + ": one affix per offered card, only for loot, picks and active treasures");
                foreach (RunOption option in offer.Options.Where(o => o.Affixes != null))
                    for (int i = 0; i < option.Cards.Count; i++)
                        if (option.Affixes[i] == null) none++;
                        else
                        {
                            offered++;
                            List<string> held = null; // remix 8.15: an offered card is a new copy
                            Check(definition.Affixes.Allowed(RunAffixCards.Engine, option.Cards[i], held, option.Affixes[i]), "affix: an offered affix fits its card");
                        }
                if (rolls) kinds.Add(offer.Kind);
                int index = (int)(seed % offer.Options.Count);
                RunOption chosen = offer.Options[index];
                var before = a.Deck.Distinct().ToDictionary(id => id, id => RunCopies.Of(a, id).Select(c => c.Key).ToList());
                engine.Choose(a, index);
                engine.Choose(b, index);
                if (chosen.Affixes != null)
                    foreach (string card in chosen.Cards.Distinct())
                    {
                        // remix 8.15: each chosen card joins as a new copy holding its own affix; the copies held before keep theirs.
                        var won = chosen.Cards.Select((c, i) => c == card ? chosen.Affixes[i] : null).Where(x => x != null).Distinct().ToList();
                        before.TryGetValue(card, out var had);
                        var now = RunCopies.Of(a, card).Select(c => c.Key).ToList();
                        Check((had ?? new List<string>()).All(x => now.Contains(x)) && won.All(x => now.Contains(x)
                            || !definition.Affixes.Allowed(RunAffixCards.Engine, card, null, x)), "affix: a chosen card is a new copy with its affix");
                    }
            }
            RunEncounter fight = engine.NextEncounter(a);
            var spec = fight.ToSpec(definition);
            Check(fight.DeckAffixes.Count == a.Deck.Count && fight.DeckAffixes.Count(x => x.Count > 0) == RunCopies.Affixed(a)
                && (spec.PlayerCopyAffixes == null) == (RunCopies.Affixed(a) == 0) && (spec.PlayerCopyAffixes == null || spec.PlayerCopyAffixes.Count == spec.PlayerDeck.Count),
                "affix: the fight carries each copy's affixes, per deck position");
        }
        Check(kinds.SetEquals(new[] { RunRewardKind.Loot, RunRewardKind.CardPick, RunRewardKind.ActiveTreasure }), "affix: loot, picks and active treasures rolled");
        Check(offered > 0 && none > 0, "affix: some offered cards roll an affix, some none (" + offered + " / " + none + ")");
        // The engine rolls each offer with its round's chance (the boss just beaten): round 1 near 10%, round 3 near 25%.
        var perRound = new Dictionary<int, int[]>();
        for (long seed = 100; seed < 700; seed++)
        {
            RunState r = engine.Start("MAGE", "HERO_08", seed);
            while (r.Status == RunStatus.Active && r.BossesDefeated < 4)
            {
                if (r.Offer == null) { engine.ResolveFight(r, RunFightResult.Won); continue; }
                if (r.Offer.Options.Any(o => o.Affixes != null))
                {
                    if (!perRound.TryGetValue(r.BossesDefeated, out var tally)) perRound[r.BossesDefeated] = tally = new int[2];
                    foreach (var affix in r.Offer.Options.Where(o => o.Affixes != null).SelectMany(o => o.Affixes)) { tally[1]++; if (affix != null) tally[0]++; }
                }
                engine.Choose(r, 0);
            }
        }
        double RateAt(int round) => perRound.TryGetValue(round, out var t) && t[1] > 0 ? (double)t[0] / t[1] : -1;
        Check(Math.Abs(RateAt(1) - 0.10) < 0.035 && Math.Abs(RateAt(3) - 0.25) < 0.05,
            "affix: the engine rolls each round's chance (round 1 " + RateAt(1) + ", round 3 " + RateAt(3) + ")");

        // remix 8.15: per copy. Each card won is a new copy with its own affix; an affix given to a copy (a gift, an event)
        // joins that copy only, up to the cap, and never one a copy of the card holds (RunCopies.Taken).
        RunState run = engine.Start("MAGE", "HERO_08", 1);
        engine.ResolveFight(run, RunFightResult.Won);
        void Win(string card, string affix)
        {
            run.Offer = new RunOffer { Kind = RunRewardKind.CardPick, Options = { new RunOption { Cards = { card }, Affixes = new List<string> { affix } } } };
            engine.Choose(run, 0);
        }
        List<string> CopyAt(int i) => RunCopies.Of(run, "CS2_120")[i].Affixes;
        Win("CS2_120", "lifesteal");
        Win("CS2_120", "taunt");
        Check(run.Deck.Count(id => id == "CS2_120") == 2 && CopyAt(0).SequenceEqual(new[] { "lifesteal" }) && CopyAt(1).SequenceEqual(new[] { "taunt" })
            && RunCopies.AffixesOf(run, "CS2_120", 1).SequenceEqual(new[] { "taunt" }),
            "affix per copy: two copies with different affixes hold them apart");
        var positions = RunCopies.DeckAffixes(run).Where((x, i) => run.Deck[i] == "CS2_120").Select(x => string.Join(",", x)).ToList();
        Check(positions.SequenceEqual(new[] { "lifesteal", "taunt" }), "affix per copy: the match gets each copy's own affixes (" + string.Join(" | ", positions) + ")");
        Check(engine.GiveAffix(run, "CS2_120", 0, "windfury") && engine.GiveAffix(run, "CS2_120", 0, "rush") && !engine.GiveAffix(run, "CS2_120", 0, "divine-shield")
            && CopyAt(0).SequenceEqual(new[] { "lifesteal", "windfury", "rush" }) && CopyAt(1).SequenceEqual(new[] { "taunt" }),
            "affix per copy: a given affix joins that copy only; the fourth is refused (cap 3)");
        Check(definition.Affixes.Roll(RunAffixCards.Engine, "CS2_120", CopyAt(0), null, new Random(1)) == null, "affix: a copy at the cap rolls none");
        Check(engine.GiveAffix(run, "CS2_120", -1, "divine-shield") && CopyAt(1).SequenceEqual(new[] { "taunt", "divine-shield" }),
            "affix per copy: with no copy named, the affix goes to a copy that can take it, the fewest affixes first");
        RunCopies.Remove(run, "CS2_120", 1);
        Check(CopyAt(0).Count == 3 && run.Deck.Count(id => id == "CS2_120") == 1, "affix per copy: removing a copy leaves the other as it was");
        CopyAt(0).Clear();
        Check(engine.GiveAffix(run, "CS2_120", 0, "mega-windfury") && !engine.GiveAffix(run, "CS2_120", 0, "windfury") && !engine.GiveAffix(run, "CS2_120", 0, "mega-windfury")
            && CopyAt(0).SequenceEqual(new[] { "mega-windfury" }), "affix: a held keyword or a weaker one is refused");
        CopyAt(0).Clear();
        Check(engine.GiveAffix(run, "CS2_120", 0, "cost-1") && !engine.GiveAffix(run, "CS2_120", 0, "cost-1") && CopyAt(0).SequenceEqual(new[] { "cost-1" }),
            "affix no-repeat: a number a copy holds is out of the card's pool, so it never stacks (remix 8.15)");
        NoRepeat(engine, definition);
        RunState copy = run.Clone();
        RunCopies.Of(copy, "CS2_120")[0].Affixes.Add("taunt");
        Check(CopyAt(0).Count == 1, "affix: a cloned run has its own lists");
    }

    // Each affix in an engine match: the run deck's copies play as the variant, and the keyword works.
    private static void AffixMatches()
    {
        Game Match(string id, string affix, CardClass cls, params string[] more)
        {
            var deck = RunAffixCards.Deck(Enumerable.Repeat(EngineCards.FromId(id), 10),
                new Dictionary<string, IReadOnlyList<string>> { { id, new[] { affix }.Concat(more).ToList() } });
            var game = new Game(new GameConfig {
                Player1HeroClass = cls, Player2HeroClass = CardClass.WARRIOR, Player1Deck = deck,
                Player2Deck = Enumerable.Repeat(EngineCards.FromId("CS2_120"), 10).ToList(),
                StartPlayer = 1, Shuffle = false, SkipMulligan = true, RandomSeed = 3, History = false, Logging = false,
            });
            game.StartGame();
            game.Player1.BaseMana = 10; game.Player1.UsedMana = 0;
            IPlayable card = game.Player1.HandZone.First(p => p.Card.Id == id);
            Check(card.Card != EngineCards.FromId(id) && game.Player1.DeckZone.All(p => p.Card == card.Card), "affix " + affix + ": every copy is the one variant");
            return game;
        }
        IPlayable Hand(Game g, string id) => g.Player1.HandZone.First(p => p.Card.Id == id);
        IPlayable Give(Game g, Controller c, string id, Zone zone)
        {
            var entity = Entity.FromCard(c, EngineCards.FromId(id), zone: zone == Zone.HAND ? (SabberStoneCore.Model.Zones.IZone)c.HandZone : c.BoardZone);
            if (entity is Minion m) m.IsExhausted = false;
            return entity;
        }
        void Do(Game g, PlayerTask task, string what) => Check(task != null && g.Process(task), "affix: " + what);
        Minion PlayMinion(Game g, string id)
        {
            IPlayable card = Hand(g, id);
            Do(g, g.Player1.Options().FirstOrDefault(t => t is PlayCardTask && t.Source == card), "play " + id);
            return (Minion)card;
        }
        void Cast(Game g, IPlayable spell, ICharacter target) =>
            Do(g, g.CurrentPlayer.Options().FirstOrDefault(t => t is PlayCardTask && t.Source == spell && t.Target == target), "cast " + spell.Card.Id);
        void Turn(Game g) { Do(g, EndTurnTask.Any(g.CurrentPlayer), "end turn"); g.CurrentPlayer.BaseMana = 10; g.CurrentPlayer.UsedMana = 0; }
        void Attack(Game g, ICharacter source, ICharacter target) =>
            Do(g, g.CurrentPlayer.Options().FirstOrDefault(t => (t is MinionAttackTask && t.Source == source || t is HeroAttackTask && t.Controller.Hero == source) && t.Target == target),
                "attack with " + source.Card.Id);
        bool CanAttack(Game g, ICharacter source, ICharacter target) =>
            g.CurrentPlayer.Options().Any(t => (t is MinionAttackTask && t.Source == source || t is HeroAttackTask && t.Controller.Hero == source) && t.Target == target);
        const string croc = "CS2_120", golem = "CS2_186", moonfire = "CS2_008", fireball = "CS2_029", frostbolt = "CS2_024", axe = "CS2_106";

        { // Taunt: the enemy cannot attack past it.
            Game g = Match(croc, "taunt", CardClass.MAGE); var enemy = (Minion)Give(g, g.Player2, croc, Zone.PLAY);
            Minion m = PlayMinion(g, croc); Turn(g); enemy.IsExhausted = false;
            Check(m.HasTaunt && !CanAttack(g, enemy, g.Player1.Hero) && CanAttack(g, enemy, m), "affix taunt: the enemy must attack it");
        }
        { // Rush: attacks a minion the turn it is played, not the hero.
            Game g = Match(croc, "rush", CardClass.MAGE); var enemy = (Minion)Give(g, g.Player2, croc, Zone.PLAY);
            Minion m = PlayMinion(g, croc);
            Check(CanAttack(g, m, enemy) && !CanAttack(g, m, g.Player2.Hero), "affix rush: attacks a minion the turn it is played");
        }
        { // Lifesteal (minion): its damage heals the hero.
            Game g = Match(croc, "lifesteal", CardClass.MAGE); var enemy = (Minion)Give(g, g.Player2, golem, Zone.PLAY);
            Minion m = PlayMinion(g, croc); Turn(g); Turn(g); g.Player1.Hero.Damage = 10;
            Attack(g, m, enemy);
            Check(g.Player1.Hero.Damage == 8, "affix lifesteal: the hero heals the damage dealt (" + g.Player1.Hero.Damage + ")");
        }
        { // Spell Damage +1.
            Game g = Match(croc, "spell-damage", CardClass.MAGE); var enemy = (Minion)Give(g, g.Player2, golem, Zone.PLAY);
            PlayMinion(g, croc); Cast(g, Give(g, g.Player1, moonfire, Zone.HAND), enemy);
            Check(enemy.Damage == 2, "affix spell-damage: Moonfire deals 2 (" + enemy.Damage + ")");
        }
        { // Elusive: spells cannot target it.
            Game g = Match(croc, "elusive", CardClass.MAGE); Minion m = PlayMinion(g, croc);
            IPlayable spell = Give(g, g.Player1, moonfire, Zone.HAND);
            Check(!g.Player1.Options().Any(t => t.Source == spell && t.Target == m) && g.Player1.Options().Any(t => t.Source == spell), "affix elusive: no spell target");
        }
        { // Divine Shield.
            Game g = Match(croc, "divine-shield", CardClass.MAGE); Minion m = PlayMinion(g, croc);
            Cast(g, Give(g, g.Player1, moonfire, Zone.HAND), m);
            Check(m.Damage == 0 && !m.HasDivineShield, "affix divine-shield: the shield takes the hit");
        }
        { // Windfury: two attacks.
            Game g = Match(croc, "windfury", CardClass.MAGE); Minion m = PlayMinion(g, croc); Turn(g); Turn(g);
            Attack(g, m, g.Player2.Hero); Attack(g, m, g.Player2.Hero);
            Check(g.Player2.Hero.Damage == 4, "affix windfury: attacks twice");
        }
        { // Mega-Windfury: four attacks.
            Game g = Match(croc, "mega-windfury", CardClass.MAGE); Minion m = PlayMinion(g, croc); Turn(g); Turn(g);
            for (int i = 0; i < 4; i++) Attack(g, m, g.Player2.Hero);
            Check(g.Player2.Hero.Damage == 8 && !CanAttack(g, m, g.Player2.Hero), "affix mega-windfury: attacks four times");
        }
        { // Poisonous.
            Game g = Match(croc, "poisonous", CardClass.MAGE); var enemy = (Minion)Give(g, g.Player2, golem, Zone.PLAY);
            Minion m = PlayMinion(g, croc); Turn(g); Turn(g); Attack(g, m, enemy);
            Check(enemy.Zone?.Type != Zone.PLAY, "affix poisonous: the 7/7 dies");
        }
        { // Stealth: the enemy cannot attack it.
            Game g = Match(croc, "stealth", CardClass.MAGE); var enemy = (Minion)Give(g, g.Player2, croc, Zone.PLAY);
            Minion m = PlayMinion(g, croc); Turn(g); enemy.IsExhausted = false;
            Check(!CanAttack(g, enemy, m) && CanAttack(g, enemy, g.Player1.Hero), "affix stealth: cannot be attacked");
        }
        { // Reborn: comes back with 1 Health.
            Game g = Match(croc, "reborn", CardClass.MAGE); Minion m = PlayMinion(g, croc);
            Cast(g, Give(g, g.Player1, fireball, Zone.HAND), m);
            var back = g.Player1.BoardZone.FirstOrDefault(p => p.Card.Id == croc);
            Check(back is Minion reborn && reborn != m && reborn.Health == 1, "affix reborn: back with 1 Health");
        }
        { // Deathrattle: summon a copy (the plain card).
            Game g = Match(croc, "deathrattle-copy", CardClass.MAGE); Minion m = PlayMinion(g, croc);
            Cast(g, Give(g, g.Player1, fireball, Zone.HAND), m);
            var copy = g.Player1.BoardZone.FirstOrDefault(p => p.Card.Id == croc);
            Check(copy != null && copy != m && copy.Card == EngineCards.FromId(croc), "affix deathrattle-copy: a plain copy is summoned");
        }
        { // Battlecry: Discover a card.
            Game g = Match(croc, "battlecry-discover", CardClass.MAGE); PlayMinion(g, croc);
            Check(g.Player1.Choice != null && g.Player1.Choice.Choices.Count == 3, "affix battlecry-discover: a Discover of three");
        }
        { // Costs 1 less (minion).
            Game g = Match(croc, "cost-1", CardClass.MAGE);
            Check(Hand(g, croc).Cost == 1, "affix cost-1: the minion costs 1");
        }
        { // Weapon: +1 Durability.
            Game g = Match(axe, "durability", CardClass.WARRIOR); Do(g, g.Player1.Options().First(t => t is PlayCardTask && t.Source == Hand(g, axe)), "equip");
            Check(g.Player1.Hero.Weapon.Durability == 3, "affix durability: 3 Durability");
        }
        { // Weapon: Lifesteal.
            Game g = Match(axe, "lifesteal", CardClass.WARRIOR); Do(g, g.Player1.Options().First(t => t is PlayCardTask && t.Source == Hand(g, axe)), "equip");
            g.Player1.Hero.Damage = 10; Attack(g, g.Player1.Hero, g.Player2.Hero);
            Check(g.Player1.Hero.Damage == 7, "affix weapon lifesteal: the hero heals 3");
        }
        { // Weapon: Windfury.
            Game g = Match(axe, "windfury", CardClass.WARRIOR); Do(g, g.Player1.Options().First(t => t is PlayCardTask && t.Source == Hand(g, axe)), "equip");
            Attack(g, g.Player1.Hero, g.Player2.Hero); Attack(g, g.Player1.Hero, g.Player2.Hero);
            Check(g.Player2.Hero.Damage == 6, "affix weapon windfury: the hero attacks twice");
        }
        { // Weapon: Poisonous.
            Game g = Match(axe, "poisonous", CardClass.WARRIOR); var enemy = (Minion)Give(g, g.Player2, golem, Zone.PLAY);
            Do(g, g.Player1.Options().First(t => t is PlayCardTask && t.Source == Hand(g, axe)), "equip"); Attack(g, g.Player1.Hero, enemy);
            Check(enemy.Zone?.Type != Zone.PLAY, "affix weapon poisonous: the 7/7 dies");
        }
        { // Weapon: Immune while attacking.
            Game g = Match(axe, "immune-attacking", CardClass.WARRIOR); var enemy = (Minion)Give(g, g.Player2, golem, Zone.PLAY);
            Do(g, g.Player1.Options().First(t => t is PlayCardTask && t.Source == Hand(g, axe)), "equip"); Attack(g, g.Player1.Hero, enemy);
            Check(g.Player1.Hero.Damage == 0 && enemy.Damage == 3, "affix immune-attacking: the hero takes no damage");
        }
        { // Spell: Lifesteal.
            Game g = Match(frostbolt, "lifesteal", CardClass.MAGE); g.Player1.Hero.Damage = 10;
            Cast(g, Hand(g, frostbolt), g.Player2.Hero);
            Check(g.Player1.Hero.Damage == 7, "affix spell lifesteal: the hero heals 3");
        }
        { // Spell: Echo.
            Game g = Match(frostbolt, "echo", CardClass.MAGE); int before = g.Player1.HandZone.Count(p => p.Card.Id == frostbolt);
            Cast(g, Hand(g, frostbolt), g.Player2.Hero);
            Check(g.Player1.HandZone.Count(p => p.Card.Id == frostbolt) == before, "affix echo: a copy returns to the hand");
        }
        { // Spell: Twinspell (the copy is the plain card).
            Game g = Match(frostbolt, "twinspell", CardClass.MAGE); var before = g.Player1.HandZone.ToList();
            Cast(g, before.First(p => p.Card.Id == frostbolt), g.Player2.Hero);
            var added = g.Player1.HandZone.Where(p => !before.Contains(p)).ToList();
            Check(added.Count == 1 && added[0].Card == EngineCards.FromId(frostbolt), "affix twinspell: a plain copy joins the hand");
        }
        { // Spell: Costs 1 less.
            Game g = Match(frostbolt, "cost-1", CardClass.MAGE);
            Check(Hand(g, frostbolt).Cost == 1, "affix spell cost-1: Frostbolt costs 1");
        }
        // ---- v2: stats, numbers that stack, effects.
        const string archer = "CS2_189", wyrm = "NEW1_012", intellect = "CS2_023";
        void Equip(Game g) => Do(g, g.Player1.Options().First(t => t is PlayCardTask && t.Source == Hand(g, axe)), "equip");
        { // Veteran, Reinforced, Sharpened (minion); two numbers stack.
            Game g = Match(croc, "veteran", CardClass.MAGE, "reinforced", "sharpened"); IPlayable c = Hand(g, croc);
            Check(c[GameTag.ATK] == 4 && c[GameTag.HEALTH] == 6, "affix veteran+reinforced+sharpened: a 4/6 Crocolisk (" + c[GameTag.ATK] + "/" + c[GameTag.HEALTH] + ")");
        }
        { // Sharpened (weapon).
            Game g = Match(axe, "sharpened", CardClass.WARRIOR); Equip(g);
            Check(g.Player1.Hero.Weapon.AttackDamage == 4, "affix weapon sharpened: a 4-attack axe");
        }
        { // Spell Damage twice, and Empowered.
            Game g = Match(croc, "spell-damage", CardClass.MAGE, "spell-damage"); var enemy = (Minion)Give(g, g.Player2, golem, Zone.PLAY);
            PlayMinion(g, croc); Cast(g, Give(g, g.Player1, moonfire, Zone.HAND), enemy);
            Check(enemy.Damage == 3, "affix spell-damage x2: Moonfire deals 3 (" + enemy.Damage + ")");
            Game e = Match(croc, "empowered", CardClass.MAGE); var target = (Minion)Give(e, e.Player2, golem, Zone.PLAY);
            PlayMinion(e, croc); Cast(e, Give(e, e.Player1, moonfire, Zone.HAND), target);
            Check(target.Damage == 3, "affix empowered: Moonfire deals 3 (" + target.Damage + ")");
        }
        { // Costs 2 less, stacked with 1 less.
            Game g = Match(fireball, "cost-2", CardClass.MAGE, "cost-1");
            Check(Hand(g, fireball).Cost == 1, "affix cost-2+cost-1: Fireball costs 1");
            Game m = Match(croc, "cost-2", CardClass.MAGE);
            Check(Hand(m, croc).Cost == 0, "affix cost-2: the Crocolisk costs 0");
        }
        { // Fortified on each type: 2 Armor on play.
            Game g = Match(croc, "fortified", CardClass.MAGE); PlayMinion(g, croc);
            Check(g.Player1.Hero.Armor == 2, "affix fortified (minion): 2 Armor (" + g.Player1.Hero.Armor + ")");
            Game w = Match(axe, "fortified", CardClass.WARRIOR); Equip(w);
            Check(w.Player1.Hero.Armor == 2, "affix fortified (weapon): 2 Armor");
            Game s = Match(frostbolt, "fortified", CardClass.MAGE); Cast(s, Hand(s, frostbolt), s.Player2.Hero);
            Check(s.Player1.Hero.Armor == 2 && s.Player2.Hero.Damage == 3, "affix fortified (spell): 2 Armor and the spell");
        }
        { // Last Gift: Deathrattle restores 2 Health to the hero.
            Game g = Match(croc, "last-gift", CardClass.MAGE); Minion m = PlayMinion(g, croc); g.Player1.Hero.Damage = 10;
            Cast(g, Give(g, g.Player1, fireball, Zone.HAND), m);
            Check(g.Player1.Hero.Damage == 8, "affix last-gift: the hero heals 2 (" + g.Player1.Hero.Damage + ")");
        }
        { // Scholar: Battlecry draws a card.
            Game g = Match(croc, "scholar", CardClass.MAGE); int deck = g.Player1.DeckZone.Count;
            PlayMinion(g, croc);
            Check(g.Player1.DeckZone.Count == deck - 1, "affix scholar: draws a card");
        }
        { // Apprentice: Deathrattle adds a Coin. Recycling: Deathrattle draws 2.
            Game g = Match(croc, "apprentice", CardClass.MAGE, "recycling"); Minion m = PlayMinion(g, croc); int deck = g.Player1.DeckZone.Count;
            Cast(g, Give(g, g.Player1, fireball, Zone.HAND), m);
            Check(g.Player1.HandZone.Any(p => p.Card.Id == "GAME_005") && g.Player1.DeckZone.Count == deck - 2, "affix apprentice+recycling: a Coin and two cards");
        }
        { // Vengeance: +1 Attack when damaged and it survives.
            Game g = Match(croc, "vengeance", CardClass.MAGE); Minion m = PlayMinion(g, croc);
            Cast(g, Give(g, g.Player1, moonfire, Zone.HAND), m);
            Check(m.AttackDamage == 3, "affix vengeance: 3 Attack after a hit (" + m.AttackDamage + ")");
        }
        { // Parasite: +1/+1 after killing in an attack.
            Game g = Match(croc, "parasite", CardClass.MAGE); var enemy = (Minion)Give(g, g.Player2, archer, Zone.PLAY);
            Minion m = PlayMinion(g, croc); Turn(g); Turn(g); Attack(g, m, enemy);
            Check(enemy.Zone?.Type != Zone.PLAY && m.AttackDamage == 3 && m.BaseHealth == 4, "affix parasite: 3/4 after the kill (" + m.AttackDamage + "/" + m.BaseHealth + ")");
        }
        { // Spellforged: +1/+1 per spell, also on a card with its own trigger (Mana Wyrm).
            Game g = Match(croc, "spellforged", CardClass.MAGE); Minion m = PlayMinion(g, croc);
            Cast(g, Give(g, g.Player1, moonfire, Zone.HAND), g.Player2.Hero);
            Check(m.AttackDamage == 3 && m.BaseHealth == 4, "affix spellforged: 3/4 after a spell");
            Game w = Match(wyrm, "spellforged", CardClass.MAGE); Minion wy = PlayMinion(w, wyrm);
            Cast(w, Give(w, w.Player1, moonfire, Zone.HAND), w.Player2.Hero);
            Check(wy.AttackDamage == 3, "affix spellforged on Mana Wyrm: both triggers (" + wy.AttackDamage + ")");
        }
        { // Bloodforged: +2 Attack when the hero takes damage.
            Game g = Match(croc, "bloodforged", CardClass.MAGE); Minion m = PlayMinion(g, croc);
            Cast(g, Give(g, g.Player1, moonfire, Zone.HAND), g.Player1.Hero);
            Check(m.AttackDamage == 4, "affix bloodforged: 4 Attack (" + m.AttackDamage + ")");
        }
        { // Necromancer: +1/+1 when another friendly minion dies.
            Game g = Match(croc, "necromancer", CardClass.MAGE); Minion m = PlayMinion(g, croc); var friend = Give(g, g.Player1, archer, Zone.PLAY);
            Cast(g, Give(g, g.Player1, moonfire, Zone.HAND), (ICharacter)friend);
            Check(m.AttackDamage == 3 && m.BaseHealth == 4, "affix necromancer: 3/4 (" + m.AttackDamage + "/" + m.BaseHealth + ")");
        }
        { // Repairing and Executioner: after the hero kills with the weapon.
            Game g = Match(axe, "repairing", CardClass.WARRIOR, "executioner"); var enemy = (Minion)Give(g, g.Player2, archer, Zone.PLAY);
            Equip(g); Attack(g, g.Player1.Hero, enemy);
            Weapon w = g.Player1.Hero.Weapon;
            Check(enemy.Zone?.Type != Zone.PLAY && w.Durability == 2 && w.AttackDamage == 4, "affix repairing+executioner: 2 Durability left, 4 Attack ("
                + w.Durability + ", " + w.AttackDamage + ")");
        }
        { // Soulbound: draws a card when the weapon breaks.
            Game g = Match(axe, "soulbound", CardClass.WARRIOR); Equip(g); Attack(g, g.Player1.Hero, g.Player2.Hero); Turn(g); Turn(g);
            int deck = g.Player1.DeckZone.Count; Attack(g, g.Player1.Hero, g.Player2.Hero);
            Check(g.Player1.Hero.Weapon == null && g.Player1.DeckZone.Count == deck - 1, "affix soulbound: the broken weapon draws");
        }
        { // Arcane Blade: Spell Damage +2 while equipped.
            Game g = Match(axe, "arcane-blade", CardClass.WARRIOR); Equip(g);
            Cast(g, Give(g, g.Player1, moonfire, Zone.HAND), g.Player2.Hero);
            Check(g.Player2.Hero.Damage == 3, "affix arcane-blade: Moonfire deals 3 (" + g.Player2.Hero.Damage + ")");
        }
        { // Potent and Overcharged: +1 and +3 damage for this spell only.
            Game g = Match(frostbolt, "potent", CardClass.MAGE); Cast(g, Hand(g, frostbolt), g.Player2.Hero);
            Cast(g, Give(g, g.Player1, moonfire, Zone.HAND), g.Player2.Hero);
            Check(g.Player2.Hero.Damage == 5 && g.Player1.CurrentSpellPower == 0, "affix potent: Frostbolt 4, then Moonfire 1 (" + g.Player2.Hero.Damage + ")");
            Game o = Match(frostbolt, "overcharged", CardClass.MAGE); Cast(o, Hand(o, frostbolt), o.Player2.Hero);
            Check(o.Player2.Hero.Damage == 6 && o.Player1.CurrentSpellPower == 0, "affix overcharged: Frostbolt deals 6 (" + o.Player2.Hero.Damage + ")");
        }
        { // Resourceful (draw), Refund (1 mana back), Replication (a plain copy shuffled in).
            Game g = Match(frostbolt, "resourceful", CardClass.MAGE, "refund", "replication"); int deck = g.Player1.DeckZone.Count;
            var before = g.Player1.DeckZone.ToList();
            Cast(g, Hand(g, frostbolt), g.Player2.Hero);
            var added = g.Player1.DeckZone.Where(p => !before.Contains(p)).ToList();
            Check(g.Player1.DeckZone.Count == deck && added.Count == 1 && added[0].Card == EngineCards.FromId(frostbolt),
                "affix resourceful+replication: one drawn, one plain copy shuffled in");
            Check(g.Player1.RemainingMana == 9, "affix refund: 1 mana back (" + g.Player1.RemainingMana + ")");
        }
        // ---- remix.8: legendary, mythic and persistent affixes.
        const string raptor = "CS2_172";
        { // Echo infinite: playing it returns a copy costing 1 more; the copy does it again.
            Game g = Match(croc, "echo-infinite", CardClass.MAGE); int before = g.Player1.HandZone.Count;
            PlayMinion(g, croc);
            var back = g.Player1.HandZone.Last();
            Check(g.Player1.HandZone.Count == before && back.Card.Id == croc && back.Cost == 3, "affix echo-infinite: a copy costing 3 returns (" + back.Cost + ")");
            Do(g, g.Player1.Options().First(t => t is PlayCardTask && t.Source == back), "play the copy");
            Check(g.Player1.HandZone.Last().Cost == 4, "affix echo-infinite: then one costing 4");
        }
        { // remix 8.30, innate on a golden copy: the opening hand also holds one identical copy; a plain innate card gets none.
            foreach (bool plus in new[] { true, false })
            {
                Card marked = RunAffixes.Apply(EngineCards.FromId(croc), new[] { "innate" }, null, plus);
                var cards = new List<Card> { marked };
                cards.AddRange(Enumerable.Repeat(EngineCards.FromId(archer), 9));
                var game = new Game(new GameConfig {
                    Player1HeroClass = CardClass.MAGE, Player2HeroClass = CardClass.WARRIOR, Player1Deck = cards,
                    Player2Deck = Enumerable.Repeat(EngineCards.FromId("CS2_120"), 10).ToList(),
                    StartPlayer = 1, Shuffle = false, SkipMulligan = true, RandomSeed = 3, History = false, Logging = false,
                });
                game.StartGame();
                var held = game.Player1.HandZone.Where(p => p.Card == marked).ToList();
                Check(RunAffixes.IsPlus(marked) == plus && held.Count == (plus ? 2 : 1),
                    "affix innate" + (plus ? "+" : "") + ": " + held.Count + " in the opening hand (" + (plus ? "the card and one identical copy" : "no copy") + ")");
            }
        }
        { // Multiplier: attacking summons a plain copy.
            Game g = Match(croc, "multiplier", CardClass.MAGE); Minion m = PlayMinion(g, croc); Turn(g); Turn(g);
            Attack(g, m, g.Player2.Hero);
            var copies = g.Player1.BoardZone.Where(p => p != m && p.Card.Id == croc).ToList();
            Check(copies.Count == 1 && copies[0].Card == EngineCards.FromId(croc), "affix multiplier: one plain copy");
        }
        { // Legacy: dying shuffles three golden copies (without the affixes) into the deck.
            Game g = Match(croc, "legacy", CardClass.MAGE); Minion m = PlayMinion(g, croc); int deck = g.Player1.DeckZone.Count;
            Cast(g, Give(g, g.Player1, fireball, Zone.HAND), m);
            Check(g.Player1.DeckZone.Count == deck + 3 && g.Player1.DeckZone.Count(p => p.Card.Id == croc && RunAffixes.IsGolden(p) && p.Card[GameTag.ATK] == 2 && p.Card[GameTag.DEATHRATTLE] == 0) == 3,
                "affix legacy: three golden copies shuffled in");
        }
        { // Soul Collector: +1 Attack now and one kill grown for the run; Evolution: alive on the board at the end.
            Game g = Match(croc, "soul-collector", CardClass.MAGE, "evolution"); var enemy = (Minion)Give(g, g.Player2, archer, Zone.PLAY);
            Minion m = PlayMinion(g, croc); Turn(g); Turn(g); Attack(g, m, enemy);
            var grown = RunAffixes.Growth(g.Player1);
            Check(m.AttackDamage == 3 && grown[croc]["soul-collector"] == 1 && grown[croc]["evolution"] == 1, "affix soul-collector+evolution: grown 1 kill and 1 survival");
            var next = RunAffixes.Apply(EngineCards.FromId(croc), new[] { "soul-collector", "evolution" }, grown[croc]);
            Check(next[GameTag.ATK] == 4 && next[GameTag.HEALTH] == 4, "affix growth: the next fight's Crocolisk is 4/4 (" + next[GameTag.ATK] + "/" + next[GameTag.HEALTH] + ")");
            Check(RunAffixes.Growth(g.Player2).Count == 0, "affix growth: only the player's own");
        }
        { // Domination: the killed enemy minion comes back on its side with 1 Health.
            Game g = Match(croc, "domination", CardClass.MAGE, "veteran"); var enemy = (Minion)Give(g, g.Player2, raptor, Zone.PLAY);
            Minion m = PlayMinion(g, croc); Turn(g); Turn(g); Attack(g, m, enemy);
            var taken = g.Player1.BoardZone.FirstOrDefault(p => p.Card.Id == raptor);
            Check(enemy.Zone?.Type != Zone.PLAY && taken != null && taken.Health == 1, "affix domination: the Raptor serves with 1 Health");
        }
        { // Immortal Soul: the first death returns it costing 0; the second does not.
            Game g = Match(croc, "immortal-soul", CardClass.MAGE); Minion m = PlayMinion(g, croc);
            Cast(g, Give(g, g.Player1, fireball, Zone.HAND), m);
            var back = g.Player1.HandZone.LastOrDefault(p => p.Card.Id == croc);
            Check(back != null && back.Cost == 0, "affix immortal-soul: back in hand costing 0");
            Do(g, g.Player1.Options().First(t => t is PlayCardTask && t.Source == back), "replay");
            int hand = g.Player1.HandZone.Count;
            Cast(g, Give(g, g.Player1, fireball, Zone.HAND), (ICharacter)back);
            Check(g.Player1.HandZone.Count == hand, "affix immortal-soul: once per game");
        }
        { // Eternal: the weapon loses no Durability.
            Game g = Match(axe, "eternal", CardClass.WARRIOR); Equip(g); Attack(g, g.Player1.Hero, g.Player2.Hero);
            Check(g.Player1.Hero.Weapon?.Durability == 2, "affix eternal: still 2 Durability");
        }
        { // Soul Steal: +1/+1 per minion killed, grown for the run.
            Game g = Match(axe, "soul-steal", CardClass.WARRIOR); var enemy = (Minion)Give(g, g.Player2, archer, Zone.PLAY);
            Equip(g); Attack(g, g.Player1.Hero, enemy);
            Weapon w = g.Player1.Hero.Weapon;
            Check(w.AttackDamage == 4 && w.Durability == 2 && RunAffixes.Growth(g.Player1)[axe]["soul-steal"] == 1, "affix soul-steal: 4 Attack, 2 Durability left, grown 1");
        }
        { // Devourer: the weapon takes the Attack of the first minion it kills each turn.
            Game g = Match(axe, "devourer", CardClass.WARRIOR); var enemy = (Minion)Give(g, g.Player2, raptor, Zone.PLAY);
            Equip(g); Attack(g, g.Player1.Hero, enemy);
            Check(g.Player1.Hero.Weapon.AttackDamage == 6, "affix devourer: 3 + the Raptor's 3 (" + g.Player1.Hero.Weapon.AttackDamage + ")");
        }
        { // Eternal Knowledge: each cast grows; the grown spell costs less next fight.
            Game g = Match(fireball, "eternal-knowledge", CardClass.MAGE); Cast(g, Hand(g, fireball), g.Player2.Hero);
            var grown = RunAffixes.Growth(g.Player1);
            Check(grown[fireball]["eternal-knowledge"] == 1, "affix eternal-knowledge: one cast grown");
            Check(RunAffixes.Apply(EngineCards.FromId(fireball), new[] { "eternal-knowledge" }, new Dictionary<string, int> { { "eternal-knowledge", 5 } }).Cost == 0,
                "affix eternal-knowledge: the cost never goes below 0");
        }
        { // Arcane Mastery: a plain copy of a deck spell joins the hand.
            Game g = Match(frostbolt, "arcane-mastery", CardClass.MAGE); var before = g.Player1.HandZone.ToList(); int deck = g.Player1.DeckZone.Count;
            Cast(g, Hand(g, frostbolt), g.Player2.Hero);
            var added = g.Player1.HandZone.Where(p => !before.Contains(p)).ToList();
            Check(added.Count == 1 && added[0].Card == EngineCards.FromId(frostbolt) && g.Player1.DeckZone.Count == deck, "affix arcane-mastery: a plain deck spell copy");
        }
        { // Costs 0 (mythic), on each type.
            Check(Hand(Match(croc, "cost-0", CardClass.MAGE), croc).Cost == 0 && Hand(Match(fireball, "cost-0", CardClass.MAGE), fireball).Cost == 0
                && Hand(Match(axe, "cost-0", CardClass.WARRIOR), axe).Cost == 0, "affix cost-0: minion, spell and weapon cost 0");
        }
        { // Swarm: the end of your turn fills the board with plain copies.
            Game g = Match(croc, "swarm", CardClass.MAGE); PlayMinion(g, croc); Do(g, EndTurnTask.Any(g.CurrentPlayer), "end turn");
            Check(g.Player1.BoardZone.Count == 7 && g.Player1.BoardZone.Count(p => p.Card == EngineCards.FromId(croc)) == 6, "affix swarm: a full board");
        }
        { // Boomerang: back to the hand at the end of your turn.
            Game g = Match(croc, "boomerang", CardClass.MAGE); Minion m = PlayMinion(g, croc); Do(g, EndTurnTask.Any(g.CurrentPlayer), "end turn");
            Check(g.Player1.BoardZone.Count == 0 && g.Player1.HandZone.Contains(m), "affix boomerang: back in hand");
        }
        { // Genesis: one plain copy of each different deck minion.
            Game g = Match(croc, "genesis", CardClass.MAGE); PlayMinion(g, croc);
            Check(g.Player1.BoardZone.Count == 2, "affix genesis: one copy of the deck's one minion");
        }
        { // Reincarnation: dying summons two plain copies.
            Game g = Match(croc, "reincarnation", CardClass.MAGE); Minion m = PlayMinion(g, croc);
            Cast(g, Give(g, g.Player1, fireball, Zone.HAND), m);
            Check(g.Player1.BoardZone.Count(p => p.Card == EngineCards.FromId(croc)) == 2, "affix reincarnation: two plain copies");
        }
        { // Eligibility and safety of the remix.8 affixes.
            bool Can(string id, string affix, params string[] held) => RunAffixes.CanTake(EngineCards.FromId(id), held, affix);
            Check(!Can(moonfire, "cost-0") && !Can(frostbolt, "cost-0", "echo") && !Can(frostbolt, "echo", "cost-0"), "affix cost-0: never on a 0-cost card or with Echo");
            Check(!Can(frostbolt, "echo", "eternal-knowledge") && !Can(frostbolt, "eternal-knowledge", "echo"), "affix eternal-knowledge: never with Echo");
            Check(!Can(axe, "durability", "eternal") && !Can(axe, "repairing", "eternal") && Can(axe, "eternal", "durability"), "affix eternal: no Durability affix after it");
            Check(Can(croc, "swarm", "deathrattle-copy") && Can(croc, "reincarnation", "multiplier"), "affix: copy affixes combine, their copies are plain");
        }

        { // Golden copy (triple merge): its own stats (8.28), PREMIUM, Battlecry and Deathrattle twice; the other copies stay plain.
            var deck = RunAffixCards.Deck(Enumerable.Repeat(EngineCards.FromId(croc), 10),
                new Dictionary<string, IReadOnlyList<string>> { { croc, new[] { "scholar", "last-gift" } } }, null, new Dictionary<string, int> { { croc, 1 } });
            var gold = deck.First(c => c[GameTag.PREMIUM] == 1);
            Check(gold[GameTag.ATK] == 2 && gold[GameTag.HEALTH] == 3 && deck.Count(c => c[GameTag.PREMIUM] == 1) == 1, "golden: a 2/3 Crocolisk (no doubled stats since 8.28), the only golden one");
            var game = new Game(new GameConfig {
                Player1HeroClass = CardClass.MAGE, Player2HeroClass = CardClass.WARRIOR, Player1Deck = deck.OrderBy(c => c[GameTag.PREMIUM] == 1 ? 0 : 1).ToList(),
                Player2Deck = Enumerable.Repeat(EngineCards.FromId(croc), 10).ToList(),
                StartPlayer = 1, Shuffle = false, SkipMulligan = true, RandomSeed = 3, History = false, Logging = false,
            });
            game.StartGame();
            game.Player1.BaseMana = 10; game.Player1.UsedMana = 0;
            IPlayable goldCard = game.Player1.HandZone.First(p => p.Card == gold);
            int deckBefore = game.Player1.DeckZone.Count;
            Do(game, game.Player1.Options().First(t => t is PlayCardTask && t.Source == goldCard), "play the golden copy");
            Check(game.Player1.DeckZone.Count == deckBefore - 2, "golden: its Battlecry (Scholar) draws twice");
            game.Player1.Hero.Damage = 10;
            Cast(game, Give(game, game.Player1, fireball, Zone.HAND), (ICharacter)goldCard);
            Check(goldCard.Zone?.Type != Zone.PLAY && game.Player1.Hero.Damage == 6, "golden: its Deathrattle (Last Gift) heals twice (" + game.Player1.Hero.Damage + ")");
        }

        { // Relic sets (remix.8): golden copies with +1/+1; after the mulligans, the opening hand's most expensive card costs less.
            var deck = RunAffixCards.Deck(Enumerable.Repeat(EngineCards.FromId(croc), 3), null, null, new Dictionary<string, int> { { croc, 1 } }, 1);
            Check(deck.Count(c => c[GameTag.PREMIUM] == 1 && c[GameTag.ATK] == 3 && c[GameTag.HEALTH] == 4) == 1, "relic sets: a golden Crocolisk with +1/+1 is 3/4 (8.28: no doubled stats)");
            // Alternating, so any opening hand holds a Fireball and a Crocolisk.
            var cards = Enumerable.Range(0, 10).Select(i => EngineCards.FromId(i % 2 == 0 ? croc : fireball)).ToList();
            foreach (int discount in new[] { 0, 3 })
            {
                var game = new Game(new GameConfig {
                    Player1HeroClass = CardClass.MAGE, Player2HeroClass = CardClass.WARRIOR, Player1Deck = cards.ToList(),
                    Player2Deck = Enumerable.Repeat(EngineCards.FromId(croc), 10).ToList(), Player1OpeningHandDiscount = discount,
                    StartPlayer = 1, Shuffle = false, SkipMulligan = true, RandomSeed = 3, History = false, Logging = false,
                });
                game.StartGame();
                var hand = game.Player1.HandZone.ToList();
                var cheaper = hand.Where(p => p.Cost < p.Card.Cost).ToList();
                Check(discount == 0 ? cheaper.Count == 0
                    : cheaper.Count == 1 && cheaper[0] == hand.First(p => p.Card.Id == fireball) && cheaper[0].Cost == 1
                        && game.Player1.DeckZone.All(p => p.Cost == p.Card.Cost),
                    "relic sets: an opening discount of " + discount + " (the left-most Fireball costs 1 with 3)");
            }
        }

        { // Relic sets (remix 8.29), the bonuses of 3 that reach the match: the Hero Power discount, one more mana crystal, the guard, Echoes.
            var cards = Enumerable.Range(0, 10).Select(i => EngineCards.FromId(croc)).ToList();
            Game Start(Action<GameConfig> configure = null, List<EngineCard> deck = null)
            {
                var config = new GameConfig {
                    Player1HeroClass = CardClass.MAGE, Player2HeroClass = CardClass.WARRIOR, Player1Deck = deck ?? cards.ToList(),
                    Player2Deck = Enumerable.Repeat(EngineCards.FromId(croc), 10).ToList(),
                    StartPlayer = 1, Shuffle = false, SkipMulligan = true, RandomSeed = 3, History = false, Logging = false,
                };
                configure?.Invoke(config);
                var started = new Game(config);
                started.StartGame();
                return started;
            }
            Game plainGame = Start();
            int power = plainGame.Player1.Hero.HeroPower.Cost, mana = plainGame.Player1.BaseMana;
            Check(Start(c => c.Player1HeroPowerDiscount = 1).Player1.Hero.HeroPower.Cost == power - 1
                && Start(c => c.Player1HeroPowerDiscount = 5).Player1.Hero.HeroPower.Cost == 1,
                "relic sets: the Hero Power costs 1 less (never below 1)");
            Check(Start(c => c.Player1ExtraStartingMana = 1).Player1.BaseMana == mana + 1
                && Start(c => { c.Player1ExtraStartingMana = 1; c.Player1StartingMana = 2; }).Player1.BaseMana == Start(c => c.Player1StartingMana = 2).Player1.BaseMana + 1,
                "relic sets: one more mana crystal on top of the starting mana (" + mana + ")");
            {
                Game guard = Start(c => c.Player1DeathGuard = true);
                guard.Player1.BaseMana = 10; guard.Player1.UsedMana = 0;
                guard.Player1.Hero.Damage = 28;
                Cast(guard, Give(guard, guard.Player1, fireball, Zone.HAND), guard.Player1.Hero);
                Check(guard.Player1.Hero.Health == 1 && guard.Player1.PlayState == PlayState.PLAYING && !guard.Player1.Hero.ToBeDestroyed,
                    "relic sets: the first lethal hit leaves the hero at 1 Health (" + guard.Player1.Hero.Health + ")");
                Cast(guard, Give(guard, guard.Player1, fireball, Zone.HAND), guard.Player1.Hero);
                Check(guard.Player1.PlayState != PlayState.PLAYING, "relic sets: the guard works once per fight");
                Game open = Start();
                open.Player1.BaseMana = 10; open.Player1.UsedMana = 0;
                open.Player1.Hero.Damage = 28;
                Cast(open, Give(open, open.Player1, fireball, Zone.HAND), open.Player1.Hero);
                Check(open.Player1.PlayState != PlayState.PLAYING, "relic sets: without the guard the lethal hit kills");
            }
            {
                var deck = RunAffixCards.Deck(cards, new List<IReadOnlyList<string>> { new[] { "scholar", "last-gift" } }, null, null, 0, echoes: true);
                var echoed = deck[0];
                Check(echoed[GameTag.PREMIUM] == 0 && deck.Skip(1).All(c => c == cards[0]), "relic sets: Echoes keeps the card not golden, the other copies plain");
                Game game = Start(null, deck.OrderBy(c => c == echoed ? 0 : 1).ToList());
                game.Player1.BaseMana = 10; game.Player1.UsedMana = 0;
                IPlayable card = game.Player1.HandZone.First(p => p.Card == echoed);
                int deckBefore = game.Player1.DeckZone.Count;
                Do(game, game.Player1.Options().First(t => t is PlayCardTask && t.Source == card), "play the Echoes copy");
                Check(game.Player1.DeckZone.Count == deckBefore - 2, "relic sets: Echoes plays Scholar's draw twice without being golden");
                game.Player1.Hero.Damage = 10;
                Cast(game, Give(game, game.Player1, fireball, Zone.HAND), (ICharacter)card);
                Check(card.Zone?.Type != Zone.PLAY && game.Player1.Hero.Damage == 6, "relic sets: Echoes plays Last Gift's heal twice (" + game.Player1.Hero.Damage + ")");
                var off = RunAffixCards.Deck(cards, new List<IReadOnlyList<string>> { new[] { "scholar" } }, null, null, 0, echoes: false);
                Check(off[0][GameTag.PREMIUM] == 0 && off[0] != echoed, "relic sets: without the bonus the card plays its plain affixes");
            }
        }

        { // Resourceful on a spell that is not a damage spell.
            Game g = Match(intellect, "resourceful", CardClass.MAGE); int deck = g.Player1.DeckZone.Count;
            Cast(g, Hand(g, intellect), null);
            Check(g.Player1.DeckZone.Count == deck - 3, "affix resourceful on Arcane Intellect: three drawn");
        }

        // A bounced affixed minion keeps its affixes (the variant is its card).
        {
            Game g = Match(croc, "taunt", CardClass.MAGE); Minion m = PlayMinion(g, croc);
            Cast(g, Give(g, g.Player1, "EX1_144", Zone.HAND), m);
            Check(g.Player1.HandZone.Contains(m) && m[GameTag.TAUNT] == 1, "affix: a bounced card keeps its affix");
        }

        SelfTransforms();
        FailSoftDeck();
        PerCopyAndPlus();
        GoldenSpellTwice();
        AssembleGeneration();
        AffixedDecisions();
        AffixedSnapshots();
        AffixEffectSlots();
    }

    // remix 8.22: the client plays a TRIGGER block's FX from slot EffectIndex of the source card's own trigger effects. An
    // effect only an affix gives (a Deathrattle the card has none of, any affix trigger) has none there, so its block is -1:
    // with slot 0, a last-gift High Priestess Jeklik played her discard spell on the healed hero, which became a hidden
    // Jeklik, and the next Fatigue stalled the match. A card's own Deathrattle keeps slot 0, last-gift or not.
    private static void AffixEffectSlots()
    {
        // A match whose deck is the card (with the affix, if any), the card played from hand with the hero at 20 damage.
        (Game, Minion) Play(string id, string affix)
        {
            var cards = Enumerable.Repeat(EngineCards.FromId(id), 10);
            var deck = affix == null ? cards.ToList() : RunAffixCards.Deck(cards, new Dictionary<string, IReadOnlyList<string>> { { id, new[] { affix } } });
            var g = new Game(new GameConfig {
                Player1HeroClass = CardClass.MAGE, Player2HeroClass = CardClass.WARRIOR, Player1Deck = deck,
                Player2Deck = Enumerable.Repeat(EngineCards.FromId("CS2_120"), 10).ToList(),
                StartPlayer = 1, Shuffle = false, SkipMulligan = true, RandomSeed = 3, History = true, Logging = false,
            });
            g.StartGame();
            g.Player1.BaseMana = 10; g.Player1.UsedMana = 0;
            IPlayable card = g.Player1.HandZone.First(p => p.Card.Id == id);
            Check(g.Process(g.Player1.Options().First(t => t is PlayCardTask && t.Source == card)), "affix FX slot: play " + id);
            g.Player1.Hero.Damage = 10;
            return (g, (Minion)card);
        }
        // Casts a spell of Player1's on the minion; returns where the history stood before it.
        int Cast(Game g, string spell, Minion m)
        {
            int cursor = g.PowerHistory.Full.Count;
            var s = Entity.FromCard(g.Player1, EngineCards.FromId(spell), zone: g.Player1.HandZone);
            Check(g.Process(g.Player1.Options().First(t => t is PlayCardTask && t.Source == s && t.Target == m)), "affix FX slot: cast " + spell);
            return cursor;
        }
        // The TRIGGER blocks after the cursor with the minion as their source: its Deathrattle (keyword DEATHRATTLE) or the rest.
        List<SabberStoneCore.Kettle.PowerHistoryBlockStart> Blocks(Game g, int cursor, Minion m, bool deathrattle) => g.PowerHistory.Full.Skip(cursor)
            .OfType<SabberStoneCore.Kettle.PowerHistoryBlockStart>()
            .Where(b => b.BlockType == BlockType.TRIGGER && b.Source == m.Id && (b.TriggerKeyword == (int)GameTag.DEATHRATTLE) == deathrattle).ToList();
        string Slots(List<SabberStoneCore.Kettle.PowerHistoryBlockStart> blocks) => string.Join(",", blocks.Select(b => b.EffectIndex?.ToString() ?? "default"));

        // High Priestess Jeklik (her own trigger effect is the discard spell) with last-gift: the Deathrattle block names no slot of hers.
        {
            var (g, m) = Play("TRL_252", "last-gift");
            var blocks = Blocks(g, Cast(g, "CS2_029", m), m, true);
            Check(m.Zone?.Type == Zone.GRAVEYARD && g.Player1.Hero.Damage == 8 && blocks.Count == 1 && blocks[0].EffectIndex == -1,
                "affix FX slot: last-gift Jeklik's Deathrattle block is EffectIndex -1 (" + Slots(blocks) + ")");
        }
        // Loot Hoarder has a Deathrattle of its own: with last-gift its block still plays its own effect.
        {
            var (g, m) = Play("EX1_096", "last-gift");
            var blocks = Blocks(g, Cast(g, "CS2_029", m), m, true);
            Check(g.Player1.Hero.Damage == 8 && blocks.Count == 1 && blocks[0].EffectIndex != -1,
                "affix FX slot: Loot Hoarder's own Deathrattle keeps its effect with last-gift (" + Slots(blocks) + ")");
        }
        // An affix trigger (Vengeance: +1 Attack when it survives a hit) is the affix's too.
        {
            var (g, m) = Play("CS2_120", "vengeance");
            var blocks = Blocks(g, Cast(g, "CS2_008", m), m, false);
            Check(m.AttackDamage == 3 && blocks.Count == 1 && blocks[0].EffectIndex == -1,
                "affix FX slot: the Vengeance trigger's block is EffectIndex -1 (" + Slots(blocks) + ")");
        }
        // A card's own trigger keeps its effect (Gurubashi Berserker: +3 Attack when damaged).
        {
            var (g, m) = Play("EX1_399", null);
            var blocks = Blocks(g, Cast(g, "CS2_008", m), m, false);
            Check(m.AttackDamage == 5 && blocks.Count == 1 && blocks[0].EffectIndex != -1,
                "affix FX slot: a card's own trigger keeps its effect (" + Slots(blocks) + ")");
        }
        Console.WriteLine("PASS affix FX slots: an affix's Deathrattle and trigger name no slot of the card's own effects; the card's own keep theirs");
    }
    // remix 8.15: affixes per copy in the match, and the golden copy of a triple merge with its affixes in their "+" version
    // (RunAffixes.PlusRules), for a minion, a spell and a weapon.
    // remix 8.16: a golden spell casts twice when played from hand (RunAffixes.GoldenSpellRules: the engine's own "casts
    // twice" path, RepeatRules.Capture), as a golden Battlecry goes off twice.
    private static void GoldenSpellTwice()
    {
        const string croc = "CS2_120", fireball = "CS2_029";
        EngineCard Card(string id) => EngineCards.FromId(id);
        EngineCard Gold(string id) => RunAffixCards.Deck(new[] { Card(id) }, null, new[] { true }).Single();
        Game Start(EngineCard gold)
        {
            var game = new Game(new GameConfig {
                Player1HeroClass = CardClass.MAGE, Player2HeroClass = CardClass.WARRIOR,
                Player1Deck = new[] { gold }.Concat(Enumerable.Repeat(Card(croc), 20)).ToList(),
                Player2Deck = Enumerable.Repeat(Card(croc), 20).ToList(),
                StartPlayer = 1, Shuffle = false, SkipMulligan = true, RandomSeed = 3, History = false, Logging = false,
            });
            game.StartGame();
            game.Player1.BaseMana = 10; game.Player1.UsedMana = 0;
            return game;
        }
        void Do(Game g, PlayerTask task, string what) => Check(task != null && g.Process(task), "golden spell: " + what);
        IPlayable InHand(Game g, EngineCard card) => g.Player1.HandZone.First(p => p.Card == card);

        EngineCard fire = Gold(fireball);
        Check(fire[GameTag.PREMIUM] == 1 && RunAffixes.IsGolden(Entity.FromCard(Start(fire).Player1, fire)), "golden spell: the golden Fireball is golden");
        { // The same target twice.
            Game g = Start(fire);
            Do(g, g.Player1.Options().First(t => t is PlayCardTask && t.Source == InHand(g, fire) && t.Target == g.Player2.Hero), "cast the golden Fireball at the hero");
            Check(g.Player2.Hero.Damage == 12, "golden spell: Fireball hits the hero twice, 6 + 6 (" + g.Player2.Hero.Damage + ")");
        }
        { // A target gone after the first cast: the second does nothing (no new target).
            Game g = Start(fire);
            var enemy = (Minion)Entity.FromCard(g.Player2, Card(croc), zone: g.Player2.BoardZone);
            Do(g, g.Player1.Options().First(t => t is PlayCardTask && t.Source == InHand(g, fire) && t.Target == enemy), "Fireball the enemy Crocolisk");
            Check(enemy.IsDead || enemy.Zone != g.Player2.BoardZone, "golden spell: the first cast kills the Crocolisk");
            Check(g.Player2.Hero.Damage == 0 && g.Player1.Hero.Damage == 0 && g.Player2.BoardZone.Count == 0,
                "golden spell: with its target gone, the second cast hits nothing else (" + g.Player2.Hero.Damage + ")");
        }
        { // A plain (not golden) Fireball casts once.
            Game g = Start(Card(fireball));
            Do(g, g.Player1.Options().First(t => t is PlayCardTask && t.Source.Card.Id == fireball && t.Target == g.Player2.Hero), "cast a plain Fireball");
            Check(g.Player2.Hero.Damage == 6, "golden spell: a plain Fireball still casts once (" + g.Player2.Hero.Damage + ")");
        }
        { // A spell with no target: Arcane Intellect draws 2, twice.
            EngineCard intellect = Gold("CS2_023");
            Game g = Start(intellect);
            int hand = g.Player1.HandZone.Count;
            Do(g, g.Player1.Options().First(t => t is PlayCardTask && t.Source == InHand(g, intellect)), "cast the golden Arcane Intellect");
            Check(g.Player1.HandZone.Count == hand - 1 + 4, "golden spell: Arcane Intellect draws 2 twice (" + (g.Player1.HandZone.Count - hand + 1) + ")");
        }
        { // A Secret installs once: the second cast finds it in play.
            EngineCard mirror = Gold("EX1_294");
            Game g = Start(mirror);
            Do(g, g.Player1.Options().First(t => t is PlayCardTask && t.Source == InHand(g, mirror)), "cast the golden Mirror Entity");
            Check(g.Player1.SecretZone.Count == 1, "golden spell: a Secret installs once (" + g.Player1.SecretZone.Count + ")");
        }
        { // Discover twice: two choices, two cards.
            EngineCard glyph = Gold("UNG_941");
            Game g = Start(glyph);
            int hand = g.Player1.HandZone.Count;
            Do(g, g.Player1.Options().First(t => t is PlayCardTask && t.Source == InHand(g, glyph)), "cast the golden Primordial Glyph");
            int picks = 0;
            while (g.Player1.Choice != null && picks < 3) { Do(g, ChooseTask.Pick(g.Player1, g.Player1.Choice.Choices[0]), "pick a Discover (" + ++picks + ")"); }
            Check(picks == 2 && g.Player1.HandZone.Count == hand - 1 + 2, "golden spell: it Discovers twice (" + picks + " picks)");
        }
        { // Twinspell: each cast adds the Twinspell copy (two copies, not golden).
            EngineCard ray = Gold("DAL_577");
            if (ray[GameTag.TWINSPELL] != 0)
            {
                Game g = Start(ray);
                var enemy = Entity.FromCard(g.Player2, Card(croc), zone: g.Player2.BoardZone);
                Do(g, g.Player1.Options().First(t => t is PlayCardTask && t.Source == InHand(g, ray) && t.Target == enemy), "cast the golden Ray of Frost");
                Check(((Minion)enemy).Damage == 2, "golden spell: Ray of Frost freezes, then the second cast deals 2 to the Frozen minion");
                var copies = g.Player1.HandZone.Where(p => p.Card.AssetId == ray[GameTag.TWINSPELL_COPY]).ToList();
                Check(copies.Count == 2 && copies.All(p => !RunAffixes.IsGolden(p)), "golden spell: Twinspell adds its copy per cast, two plain copies (" + copies.Count + ")");
            }
        }
    }

    private static void PerCopyAndPlus()
    {
        const string croc = "CS2_120", fireball = "CS2_029", axe = "CS2_106";
        EngineCard Card(string id) => EngineCards.FromId(id);
        Game Start(List<EngineCard> deck, CardClass cls = CardClass.MAGE)
        {
            var game = new Game(new GameConfig {
                Player1HeroClass = cls, Player2HeroClass = CardClass.WARRIOR, Player1Deck = deck,
                Player2Deck = Enumerable.Repeat(Card(croc), 10).ToList(),
                StartPlayer = 1, Shuffle = false, SkipMulligan = true, RandomSeed = 3, History = false, Logging = false,
            });
            game.StartGame();
            game.Player1.BaseMana = 10; game.Player1.UsedMana = 0;
            return game;
        }
        void Do(Game g, PlayerTask task, string what) => Check(task != null && g.Process(task), "per copy: " + what);
        void Turn(Game g) { Do(g, EndTurnTask.Any(g.CurrentPlayer), "end turn"); g.CurrentPlayer.BaseMana = 10; g.CurrentPlayer.UsedMana = 0; }
        IPlayable Spell(Game g, string id) => Entity.FromCard(g.Player1, Card(id), zone: g.Player1.HandZone);

        // Copies with different affixes play apart; a plain copy is the plain card.
        var mixed = RunAffixCards.Deck(new[] { Card(croc), Card(croc), Card(croc) },
            new IReadOnlyList<string>[] { new[] { "taunt" }, new[] { "rush" }, null }, null);
        Check(RunAffixes.HeldBy(mixed[0]).SequenceEqual(new[] { "taunt" }) && RunAffixes.HeldBy(mixed[1]).SequenceEqual(new[] { "rush" })
            && mixed[2] == Card(croc) && mixed[0][GameTag.TAUNT] == 1 && mixed[0][GameTag.RUSH] == 0 && mixed[1][GameTag.RUSH] == 1 && mixed[1][GameTag.TAUNT] == 0,
            "per copy: three Crocolisks, one with Taunt, one with Rush, one plain");
        var same = RunAffixCards.Deck(new[] { Card(croc), Card(croc) }, new IReadOnlyList<string>[] { new[] { "taunt" }, new[] { "taunt" } }, null);
        Check(same[0] == same[1], "per copy: copies with the same affixes share one variant");
        {
            Game g = Start(mixed.Concat(Enumerable.Repeat(Card(fireball), 7)).ToList());
            var hand = g.Player1.HandZone.Where(p => p.Card.Id == croc).ToList();
            Check(hand.Count == 3 && hand.Count(p => p[GameTag.TAUNT] == 1) == 1 && hand.Count(p => p[GameTag.RUSH] == 1) == 1
                && hand.Count(p => RunAffixes.HeldBy(p.Card).Count == 0) == 1, "per copy: in the match each copy holds its own");
        }

        // Golden minion: its own stats (8.28), and its affixes in "+": Taunt also Divine Shield, Cheap twice (2 less).
        var golden = RunAffixCards.Deck(new[] { Card(croc) }, new IReadOnlyList<string>[] { new[] { "taunt", "cost-1" } }, new[] { true }).Single();
        Check(golden[GameTag.PREMIUM] == 1 && golden[GameTag.ATK] == 2 && golden[GameTag.HEALTH] == 3 && golden[GameTag.TAUNT] == 1
            && golden[GameTag.DIVINE_SHIELD] == 1 && golden.Cost == 0 && RunAffixes.IsPlus(golden) && RunAffixes.HeldBy(golden).SequenceEqual(new[] { "taunt", "cost-1" }),
            "golden +: a 2/3 Crocolisk with Taunt+ (Divine Shield too) and Cheap+ (2 less: costs 0)");
        var rushPlus = RunAffixCards.Deck(new[] { Card(croc) }, new IReadOnlyList<string>[] { new[] { "rush" } }, new[] { true }).Single();
        Check(rushPlus[GameTag.RUSH] == 1 && rushPlus[GameTag.CHARGE] == 1, "golden +: Rush+ is Charge");
        { // Divine Shield+: back at the end of your turn.
            var shielded = RunAffixCards.Deck(new[] { Card(croc) }, new IReadOnlyList<string>[] { new[] { "divine-shield" } }, new[] { true }).Single();
            Game g = Start(new[] { shielded }.Concat(Enumerable.Repeat(Card(fireball), 9)).ToList());
            IPlayable gold = g.Player1.HandZone.First(p => p.Card == shielded);
            Do(g, g.Player1.Options().First(t => t is PlayCardTask && t.Source == gold), "play the golden copy");
            var m = (Minion)gold;
            IPlayable moon = Spell(g, "CS2_008");
            Do(g, g.Player1.Options().First(t => t is PlayCardTask && t.Source == moon && t.Target == m), "Moonfire the golden copy");
            Check(!m.HasDivineShield && m.Damage == 0, "golden +: the Moonfire takes the shield");
            Turn(g);
            Check(m.HasDivineShield, "golden +: Divine Shield+ comes back at the end of your turn");
        }
        { // Reborn+: the copy that came back comes back once more; then no more.
            var undying = RunAffixCards.Deck(new[] { Card(croc) }, new IReadOnlyList<string>[] { new[] { "reborn" } }, new[] { true }).Single();
            Game g = Start(new[] { undying }.Concat(Enumerable.Repeat(Card(fireball), 9)).ToList());
            IPlayable gold = g.Player1.HandZone.First(p => p.Card == undying);
            Do(g, g.Player1.Options().First(t => t is PlayCardTask && t.Source == gold), "play the golden copy");
            int Alive() => g.Player1.BoardZone.Count(p => p.Card == undying);
            for (int death = 1; death <= 3; death++)
            {
                Minion target = g.Player1.BoardZone.First(p => p.Card == undying);
                IPlayable fire = Spell(g, fireball);
                g.Player1.UsedMana = 0;
                Do(g, g.Player1.Options().First(t => t is PlayCardTask && t.Source == fire && t.Target == target), "Fireball the Crocolisk (" + death + ")");
                if (death < 3) Check(Alive() == 1 && g.Player1.BoardZone.First(p => p.Card == undying).Health == 1, "golden +: Reborn+ brings it back (" + death + ")");
            }
            Check(Alive() == 0, "golden +: Reborn+ comes back twice, not a third time");
        }

        // Golden spell: the golden look, and its affixes in "+": Potent+ is Spell Damage +2 for this spell, Cheap+ 2 less.
        var spell = RunAffixCards.Deck(new[] { Card(fireball) }, new IReadOnlyList<string>[] { new[] { "potent", "cost-1" } }, new[] { true }).Single();
        Check(spell[GameTag.PREMIUM] == 1 && RunAffixes.IsPlus(spell) && spell.Cost == 2 && spell.Type == CardType.SPELL,
            "golden spell: golden, and Cheap+ makes Fireball cost 2 (" + spell.Cost + ")");
        {
            Game g = Start(new[] { spell }.Concat(Enumerable.Repeat(Card(croc), 9)).ToList());
            IPlayable fire = g.Player1.HandZone.First(p => p.Card == spell);
            Do(g, g.Player1.Options().First(t => t is PlayCardTask && t.Source == fire && t.Target == g.Player2.Hero), "cast the golden Fireball");
            Check(g.Player2.Hero.Damage == 16 && g.Player1[GameTag.SPELLPOWER] == 0, "golden spell: Potent+ deals 6 + 2 = 8, cast twice (16), and the Spell Damage goes away (" + g.Player2.Hero.Damage + ")");
        }

        // Golden weapon: its own Attack and Durability (8.28), and its affixes in "+".
        var weapon = RunAffixCards.Deck(new[] { Card(axe) }, new IReadOnlyList<string>[] { new[] { "sharpened", "lifesteal" } }, new[] { true }, null, 1).Single();
        Check(weapon[GameTag.PREMIUM] == 1 && weapon[GameTag.ATK] == 3 + 1 + 1 + 1 && weapon[GameTag.DURABILITY] == 2 + 1 && weapon[GameTag.LIFESTEAL] == 1
            && RunAffixes.IsPlus(weapon), "golden weapon: 3 +1 Sharpened +1 Lifesteal+ +1 of the relic set Attack, 2+1 Durability ("
            + weapon[GameTag.ATK] + "/" + weapon[GameTag.DURABILITY] + ")");
        var plainGold = RunAffixCards.Deck(new[] { Card(axe), Card(axe) }, null, new[] { true, false }).ToList();
        Check(plainGold[0][GameTag.PREMIUM] == 1 && plainGold[0][GameTag.ATK] == 3 && plainGold[0][GameTag.DURABILITY] == 2 && plainGold[1] == Card(axe),
            "golden weapon: a plain golden axe is 3/2 (8.28: no doubled stats), the other copy stays plain");
    }

    // A Rewind card saves the whole game before it resolves (Game.SaveSnapshot), the run's variant cards with it: every
    // affix's steps and triggers need a snapshot key. In game: Mister Clocksworth's play threw "Unregistered snapshot task
    // recipe: RunAffixes+RecordTask" (a deck card with Soul Collector), and the fight ignored every action after it.
    private static void AffixedSnapshots()
    {
        EngineCard clocksworth = EngineCards.FromId("TIME_038");
        Check(clocksworth[GameTag.REWIND] == 1, "affixed snapshot: Mister Clocksworth is a Rewind card");
        var hosts = EngineCards.All.Where(c => c.Collectible && c.Implemented).OrderBy(c => c.Id, StringComparer.Ordinal).ToList();
        var failures = new List<string>();
        int covered = 0;
        foreach (string affix in RunAffixes.Known)
            // One card of each type that can take the affix.
            foreach (EngineCard host in hosts.Where(c => RunAffixes.CanTake(c, new string[0], affix)).GroupBy(c => c.Type).Select(t => t.First()))
            {
                string what = host.Id + " " + affix;
                try
                {
                    var g = new Game(new GameConfig {
                        Player1HeroClass = CardClass.WARRIOR, Player2HeroClass = CardClass.WARRIOR,
                        Player1Deck = Enumerable.Repeat(EngineCards.FromId("CS2_120"), 10).ToList(),
                        Player2Deck = Enumerable.Repeat(EngineCards.FromId("CS2_120"), 10).ToList(),
                        StartPlayer = 1, Shuffle = false, SkipMulligan = true, RandomSeed = 3, History = true, Logging = false,
                    });
                    g.StartGame();
                    g.Player1.BaseMana = 10; g.Player1.UsedMana = 0;
                    EngineCard variant = RunAffixes.Apply(host, new[] { affix });
                    IPlayable held = Entity.FromCard(g.Player1, variant, zone: g.Player1.HandZone);
                    Game loaded = Game.LoadSnapshot(g.SaveSnapshot());
                    EngineCard back = loaded.IdEntityDic[held.Id].Card;
                    if (back.Id != host.Id || back.Power?.PowerTask?.GetType() != variant.Power?.PowerTask?.GetType()
                        || back.Power?.DeathrattleTask?.GetType() != variant.Power?.DeathrattleTask?.GetType())
                    { failures.Add(what + ": the saved card loads differently"); continue; }
                    IPlayable clock = Entity.FromCard(g.Player1, clocksworth, zone: g.Player1.HandZone);
                    PlayerTask play = g.Player1.Options().FirstOrDefault(t => t is PlayCardTask && t.Source == clock);
                    if (play == null || !g.Process(play) || g.Rewind == null) { failures.Add(what + ": Mister Clocksworth did not play with its Rewind"); continue; }
                    covered++;
                }
                catch (Exception e) { failures.Add(what + ": " + e.GetType().Name + " " + e.Message.Split('\n')[0]); }
            }
        Check(failures.Count == 0 && covered > RunAffixes.Known.Count, "affixed snapshot: every affix saves, loads and lets a Rewind card play ("
            + covered + " cases; " + failures.Count + " failed: " + string.Join("; ", failures.Take(8)) + ")");
    }


    // A card whose own power stops for a decision (a Discover, a Choose One, a recipe) and an affix that adds play steps: the
    // affixed power is a new recipe (RunAffixes.Around), and the decision must still resolve, the affix's steps after it.
    // In game: I Know a Guy with Fortified opened its Discover and refused every pick (the engine checked the pending play
    // against the printed card's recipe), so the fight was stuck.
    private static void AffixedDecisions()
    {
        IPlayable Give(Game g, Controller c, EngineCard card, Zone zone)
        {
            var entity = Entity.FromCard(c, card, zone: zone == Zone.HAND ? (SabberStoneCore.Model.Zones.IZone)c.HandZone : c.BoardZone);
            if (entity is Minion m) m.IsExhausted = false;
            return entity;
        }
        Game Start(CardClass cls)
        {
            var game = new Game(new GameConfig {
                Player1HeroClass = cls, Player2HeroClass = CardClass.WARRIOR,
                Player1Deck = Enumerable.Repeat(EngineCards.FromId("CS2_120"), 10).ToList(),
                Player2Deck = Enumerable.Repeat(EngineCards.FromId("CS2_120"), 10).ToList(),
                StartPlayer = 1, Shuffle = false, SkipMulligan = true, RandomSeed = 3, History = true, Logging = false,
            });
            game.StartGame();
            game.Player1.BaseMana = 10; game.Player1.UsedMana = 0;
            return game;
        }
        bool Pending(Game g) => g.State == State.RUNNING && (g.Resolution.HasSuspendedEffect || g.Player1.Choice != null || g.Player2.Choice != null);
        // Answers every open decision with its first offer; null when none is left, else why it stopped.
        string AnswerAll(Game g)
        {
            for (int i = 0; i < 25 && Pending(g); i++)
            {
                Controller owner = g.Player1.Choice != null ? g.Player1 : g.Player2.Choice != null ? g.Player2 : null;
                if (owner == null) return "a suspended effect without a choice";
                var decision = g.GetPendingDecisions().FirstOrDefault(d => d.ControllerId == owner.Id);
                if (decision == null) return "a choice with no pending decision";
                string error;
                if (!g.TryAnswer(new SabberStoneCore.Model.Decisions.DecisionAnswer(decision.Id, owner.Id, new[] { decision.Options[0].OptionId }), out error))
                    return "the pick was refused: " + error;
            }
            return Pending(g) ? "still pending after 25 picks" : null;
        }

        { // I Know a Guy with Fortified: Discover a Taunt minion, give it +2/+2, then 2 Armor.
            EngineCard guy = RunAffixes.Apply(EngineCards.FromId("CORE_WON_350"), new[] { "fortified" });
            Game g = Start(CardClass.WARRIOR);
            IPlayable card = Give(g, g.Player1, guy, Zone.HAND);
            Check(g.Process(g.Player1.Options().First(t => t is PlayCardTask && t.Source == card)), "affixed decision: cast I Know a Guy");
            Check(g.Resolution.HasSuspendedEffect && g.Player1.Choice != null && g.Player1.Choice.Choices.Count == 3 && g.Player1.Hero.Armor == 0,
                "affixed decision: I Know a Guy opens its Discover, no Armor yet");
            int pick = g.Player1.Choice.Choices[0];
            var decision = g.GetPendingDecisions().Single();
            string error = null;
            bool answered;
            try { answered = g.TryAnswer(new SabberStoneCore.Model.Decisions.DecisionAnswer(decision.Id, g.Player1.Id, new[] { pick }), out error); }
            catch (Exception e) { answered = false; error = e.GetType().Name + ": " + e.Message; }
            Check(answered, "affixed decision: I Know a Guy's pick is taken (" + error + ")");
            IPlayable chosen = (IPlayable)g.IdEntityDic[pick];
            Check(!Pending(g) && chosen.Zone == g.Player1.HandZone && g.Player1.Hero.Armor == 2,
                "affixed decision: the Taunt minion is in hand and Fortified gives 2 Armor (" + chosen.Zone + ", armor " + g.Player1.Hero.Armor + ")");
        }

        // Every card whose power or Deathrattle stops for a decision, with an affix that adds steps to it: played (and its
        // Deathrattle made to go off), each decision answered with its first offer, nothing left pending.
        string[] playAffixes = { "fortified", "scholar", "resourceful", "refund", "replication", "potent" };
        string[] deathAffixes = { "last-gift", "soulbound", "recycling", "apprentice" };
        string KindOf(SabberStoneCore.Tasks.ISimpleTask task) =>
            task is SabberStoneCore.Tasks.SimpleTasks.DecisionSpellTask ? "DecisionSpellTask"
            : task is SabberStoneCore.Tasks.SimpleTasks.DecisionBattlecryTask ? "DecisionBattlecryTask"
            : task is SabberStoneCore.Tasks.SuspendableTask ? "Suspendable" : null;
        var kinds = new Dictionary<string, int>(StringComparer.Ordinal);
        var failures = new List<string>();
        int played = 0, unplayable = 0, noAffix = 0;
        EngineCard nether = EngineCards.FromId("CORE_EX1_312");
        foreach (EngineCard card in EngineCards.All.Where(c => c.Collectible && c.Implemented).OrderBy(c => c.Id, StringComparer.Ordinal))
        {
            string kind = KindOf(card.Power?.PowerTask);
            bool deathrattle = kind == null;
            if (deathrattle) kind = KindOf(card.Power?.DeathrattleTask);
            if (kind == null) continue;
            string affix = (deathrattle ? deathAffixes : playAffixes).FirstOrDefault(a => RunAffixes.CanTake(card, new string[0], a));
            if (affix == null) { noAffix++; continue; }
            string what = card.Id + " " + affix + " (" + kind + (deathrattle ? " deathrattle" : "") + ")";
            try
            {
                EngineCard variant = RunAffixes.Apply(card, new[] { affix });
                CardClass cls = card.Class > CardClass.INVALID && card.Class < CardClass.NEUTRAL && card.Class != CardClass.DREAM ? card.Class : CardClass.MAGE;
                Game g = Start(cls);
                Give(g, g.Player1, EngineCards.FromId("CS2_120"), Zone.PLAY);
                Give(g, g.Player2, EngineCards.FromId("CS2_120"), Zone.PLAY);
                IPlayable entity = Give(g, g.Player1, variant, Zone.HAND);
                PlayerTask play = g.Player1.Options().FirstOrDefault(t => t is PlayCardTask && t.Source == entity);
                if (play == null) { unplayable++; continue; }
                int armor = g.Player1.Hero.Armor;
                if (!g.Process(play)) { failures.Add(what + ": the play was refused"); continue; }
                string stuck = AnswerAll(g);
                // A Rewind card's first offer rewinds the play (TIME_EVENT_999): no Armor then.
                if (stuck == null && affix == "fortified" && card[GameTag.REWIND] == 0 && g.State == State.RUNNING && g.Player1.Hero.Armor < armor + 2)
                    stuck = "Fortified's 2 Armor is missing (" + armor + " -> " + g.Player1.Hero.Armor + ")";
                if (stuck == null && deathrattle && g.State == State.RUNNING && entity is Minion && entity.Zone == g.Player1.BoardZone)
                {
                    g.Player1.BaseMana = 10; g.Player1.UsedMana = 0;
                    IPlayable kill = Give(g, g.Player1, nether, Zone.HAND);
                    PlayerTask cast = g.Player1.Options().FirstOrDefault(t => t is PlayCardTask && t.Source == kill);
                    if (cast == null || !g.Process(cast)) stuck = "Twisting Nether could not be cast";
                    else stuck = AnswerAll(g);
                }
                if (stuck != null) { failures.Add(what + ": " + stuck); continue; }
                played++;
                kinds.TryGetValue(kind, out int n);
                kinds[kind] = n + 1;
            }
            catch (Exception e) { failures.Add(what + ": " + e.GetType().Name + " " + e.Message); }
        }
        Check(failures.Count == 0, "affixed decision: every resumable card plays through its decisions with an affix (" + failures.Count + " failed: "
            + string.Join("; ", failures.Take(8)) + ")");
        Check(kinds.ContainsKey("DecisionSpellTask") && kinds.ContainsKey("DecisionBattlecryTask") && kinds.ContainsKey("Suspendable"),
            "affixed decision: spells, Battlecries and recipes all covered (" + string.Join(", ", kinds.Select(p => p.Key + "=" + p.Value))
            + "; " + unplayable + " unplayable here, " + noAffix + " take no step affix)");
        Console.WriteLine("affixed decisions: " + played + " played (" + string.Join(", ", kinds.Select(p => p.Key + "=" + p.Value)) + "), "
            + unplayable + " unplayable here, " + noAffix + " take no step affix");
    }

    // A run withholds the Assemble cards (RunAdmission.WithheldCards); its fights must not generate one either, or a Discover
    // could hand the player a card whose decision the client cannot show. Ordinary matches keep their pools (goldens unchanged).
    private static void AssembleGeneration()
    {
        Check(new HashSet<string>(SabberStoneCore.Actions.AssembleRules.RecipeIds).SetEquals(RunAdmission.WithheldCards),
            "assemble: the run's withheld cards are the engine's Assemble cards");
        Game Start(bool withhold)
        {
            var deck = Enumerable.Repeat(EngineCards.FromId("CS2_120"), 10).ToList();
            var game = new Game(new GameConfig {
                Player1HeroClass = CardClass.PRIEST, Player2HeroClass = CardClass.WARRIOR, Player1Deck = deck, Player2Deck = deck,
                StartPlayer = 1, Shuffle = false, SkipMulligan = true, RandomSeed = 5, History = true, Logging = false,
                PoolFormat = SabberStoneCore.Config.GenerationFormat.Wild, WithholdAssembleGeneration = withhold,
            });
            game.StartGame();
            return game;
        }
        bool Recipe(EngineCard c) => SabberStoneCore.Actions.AssembleRules.IsRecipe(c.Id);
        var any = new OfflinePoolFilter(PoolScope.Wild);
        foreach (bool withhold in new[] { false, true })
        {
            Game g = Start(withhold);
            Check(g.WithholdsAssemble == withhold, "assemble: the game reads the setting");
            var legacy = SabberStoneCore.Model.RandomPools.MatchRandomPool.For(g);
            var classes = new[] { CardClass.DRUID, CardClass.HUNTER, CardClass.MAGE, CardClass.PALADIN, CardClass.PRIEST, CardClass.ROGUE,
                CardClass.SHAMAN, CardClass.WARLOCK, CardClass.WARRIOR };
            int inLegacy = legacy.All.Count(Recipe) + classes.Sum(c => legacy.ClassAndNeutral(c).Count(Recipe));
            int inOffline = classes.Sum(c => OfflineCardPools.Candidates(g, c, any, 0).Count(Recipe));
            // The installed meta lists them Inactive, so today neither pool holds one; a meta with them in Standard would, and
            // engine-proof (MatchRandomPoolProof) checks the setting on such a catalog.
            bool listed = g.OfflinePools.Standard.Concat(g.OfflinePools.Past).Any(m => SabberStoneCore.Actions.AssembleRules.IsRecipe(m.CardId));
            if (withhold || !listed)
                Check(inLegacy == 0 && inOffline == 0, "assemble: the pools hold no Assemble card (" + inLegacy + ", " + inOffline + ", withhold " + withhold + ")");
            else
                Check(inLegacy + inOffline > 0, "assemble: an ordinary match's pools still hold the Assemble cards");
            // A clone (an NPC's search copy) keeps the setting.
            Check(g.Clone().WithholdsAssemble == withhold, "assemble: a clone keeps the setting");
        }
    }

    // A variant the engine fails to build never refuses the fight: its affixes are dropped from the last until it builds (or the
    // plain card plays), with one RUN_AFFIX_FALLBACK line; the other cards keep theirs, and the run's own list is not touched.
    private static void FailSoftDeck()
    {
        const string croc = "CS2_120", axe = "CS2_106";
        var saved = RunAffixCards.Apply;
        var lines = new List<string>();
        try
        {
            // Forced failure: any list holding "rush" throws, as an engine bug would.
            RunAffixCards.Apply = (card, affixes, grown, plus) =>
                affixes.Contains("rush") ? throw new ArgumentException("forced failure for " + card.Id) : RunAffixes.Apply(card, affixes, grown, plus);
            var run = new Dictionary<string, IReadOnlyList<string>> {
                { croc, new List<string> { "taunt", "rush", "veteran" } }, { axe, new List<string> { "sharpened" } } };
            var deck = RunAffixCards.Deck(Enumerable.Repeat(EngineCards.FromId(croc), 3).Concat(new[] { EngineCards.FromId(axe) }), run,
                warn: lines.Add);
            var crocs = deck.Where(c => c.Id == croc).ToList();
            Check(crocs.Count == 3 && crocs.All(c => c == crocs[0]) && RunAffixes.HeldBy(crocs[0]).SequenceEqual(new[] { "taunt" }),
                "fail soft: the Crocolisk drops veteran, then rush, and plays with taunt (" + string.Join("+", RunAffixes.HeldBy(crocs[0])) + ")");
            Check(RunAffixes.HeldBy(deck.Single(c => c.Id == axe)).SequenceEqual(new[] { "sharpened" }), "fail soft: the other card keeps its affix");
            Check(lines.Count == 1 && lines[0].StartsWith("RUN_AFFIX_FALLBACK card=CS2_120 affixes=taunt+rush+veteran dropped=rush+veteran error=ArgumentException: forced failure", StringComparison.Ordinal),
                "fail soft: one warning line (" + string.Join(" | ", lines) + ")");
            Check(run[croc].SequenceEqual(new[] { "taunt", "rush", "veteran" }), "fail soft: the run's affix list is unchanged");

            // Nothing builds: the plain card.
            lines.Clear();
            RunAffixCards.Apply = (card, affixes, grown, plus) => throw new InvalidOperationException("always");
            var plain = RunAffixCards.Deck(new[] { EngineCards.FromId(croc) }, new Dictionary<string, IReadOnlyList<string>> { { croc, new[] { "taunt" } } }, warn: lines.Add);
            Check(plain.Single() == EngineCards.FromId(croc) && lines.Count == 1 && lines[0].Contains("dropped=taunt"), "fail soft: the plain card when no affix builds");
        }
        finally { RunAffixCards.Apply = saved; }
    }

    // A run card that changes into one of its own forms in hand or deck (an Unidentified item revealed, a hand upgrade) keeps
    // its affixes (RunAffixes.CarryOver, from Generic.ChangeEntity); a transform into an unrelated card drops them.
    private static void SelfTransforms()
    {
        // The display names a card's affixes on its own forms too: an Unidentified item's revealed forms, never a reprint.
        var shieldForms = RunAffixes.OwnForms("LOOT_285");
        Check(shieldForms.Count > 0 && shieldForms.All(f => f.StartsWith("LOOT_285t", StringComparison.Ordinal)) && RunAffixes.OwnForms("CS2_029").All(f => !EngineCards.FromId(f).Collectible),
            "affix forms: LOOT_285's revealed forms, no collectible card (" + string.Join(",", shieldForms) + ")");
        // remix.8.2 in game: tokens a card summons are not its forms (they keep no affix). A sample of collectible cards:
        // every form has the card's own type, and a minion's forms are only its hand-upgrade targets.
        var tokenLeaks = EngineCards.All.Where(c => c.Collectible && (c.Type == CardType.SPELL || c.Type == CardType.MINION))
            .OrderBy(c => c.Id, StringComparer.Ordinal).Take(400)
            .SelectMany(c => RunAffixes.OwnForms(c.Id).Select(f => (c, form: EngineCards.FromId(f))))
            .Where(p => p.form.Type != p.c.Type || (p.c.Type == CardType.MINION && p.c.HandProgress == null))
            .Select(p => p.c.Id + "->" + p.form.Id).ToList();
        Check(tokenLeaks.Count == 0, "affix forms: no summoned token counts as a form (" + string.Join(",", tokenLeaks.Take(5)) + ")");
        Game Start(string id, CardClass cls, params string[] affixes)
        {
            var deck = RunAffixCards.Deck(Enumerable.Repeat(EngineCards.FromId(id), 10),
                new Dictionary<string, IReadOnlyList<string>> { { id, affixes.ToList() } });
            var game = new Game(new GameConfig {
                Player1HeroClass = cls, Player2HeroClass = CardClass.WARRIOR, Player1Deck = deck,
                Player2Deck = Enumerable.Repeat(EngineCards.FromId("CS2_120"), 10).ToList(),
                StartPlayer = 1, Shuffle = false, SkipMulligan = true, RandomSeed = 3, History = true, Logging = false,
            });
            game.StartGame();
            game.Player1.BaseMana = 10; game.Player1.UsedMana = 0;
            return game;
        }
        EngineCard Plain(string id) => EngineCards.FromId(id);

        // The family rule itself.
        Check(RunAffixes.SameFamily(Plain("LOOT_285"), Plain("LOOT_285t2")) && RunAffixes.SameFamily(Plain("EDR_843"), Plain("EDR_843t1"))
            && RunAffixes.SameFamily(Plain("CS2_029"), Plain("CS2_029")), "self-transform: Unidentified forms, a hand upgrade and the card itself are one family");
        Check(!RunAffixes.SameFamily(Plain("LOOT_285"), Plain("CS2_tk1")) && !RunAffixes.SameFamily(Plain("CS2_120"), Plain("CS2_tk1"))
            && !RunAffixes.SameFamily(Plain("CS2_029"), Plain("LOOT_285t")), "self-transform: a Sheep or another card's form is not of the family");
        Check(RunAffixes.CarryOver(Plain("LOOT_285"), Plain("LOOT_285t2")) == Plain("LOOT_285t2"), "self-transform: a plain card carries nothing");

        { // Unidentified Shield with Fortified: revealed in hand, every form keeps Fortified; cast, it gives its 2 Armor too.
            Game g = Start("LOOT_285", CardClass.WARRIOR, "fortified", "cost-1");
            var shields = g.Player1.HandZone.Where(p => p.Card.Id.StartsWith("LOOT_285t", StringComparison.Ordinal)).ToList();
            Check(shields.Count > 0 && g.Player1.HandZone.All(p => p.Card.Id != "LOOT_285"), "self-transform: the drawn shields are revealed");
            Check(shields.All(p => RunAffixes.HeldBy(p.Card).SequenceEqual(new[] { "fortified", "cost-1" }) && p.Cost == 5),
                "self-transform: every revealed shield keeps fortified and cost-1 (" + string.Join(", ", shields.Select(p => p.Card.Id + "=" + string.Join("+", RunAffixes.HeldBy(p.Card)) + "@" + p.Cost)) + ")");
            Check(g.Player1.DeckZone.All(p => RunAffixes.HeldBy(p.Card).Count == 2), "self-transform: the shields in the deck still hold theirs");
            IPlayable shield = shields[0];
            int armor = shield.Card.Id == "LOOT_285t" ? 15 : 5;
            Check(g.Process(g.Player1.Options().First(t => t is PlayCardTask && t.Source == shield
                && (!shield.Card.MustHaveTargetToPlay || t.Target == g.Player2.Hero))), "self-transform: cast " + shield.Card.Id);
            Check(g.Player1.Hero.Armor == armor + 2, "self-transform: " + shield.Card.Id + " gives " + armor + " + 2 Armor (" + g.Player1.Hero.Armor + ")");
            // The client is told the form with the affix's tags: the CHANGE_ENTITY names the revealed id.
            Check(g.PowerHistory.Full.OfType<SabberStoneCore.Kettle.PowerHistoryChangeEntity>().Any(e => e.CardId.StartsWith("LOOT_285t", StringComparison.Ordinal)),
                "self-transform: the reveal is a CHANGE_ENTITY to the form");
        }
        { // A transform into an unrelated card (Polymorph's Sheep, an opponent's effect) drops the affixes.
            Game g = Start("CS2_120", CardClass.MAGE, "taunt", "veteran");
            IPlayable croc = g.Player1.HandZone.First();
            IPlayable sheep = Generic.ChangeEntityBlock(g.Player1, croc, Plain("CS2_tk1"), true);
            Check(sheep.Card == Plain("CS2_tk1") && RunAffixes.HeldBy(sheep.Card).Count == 0 && sheep[GameTag.TAUNT] == 0,
                "self-transform: a Sheep made from an affixed card is the plain Sheep");
            IPlayable inDeck = g.Player1.DeckZone.First();
            IPlayable frog = Generic.ChangeEntityBlock(g.Player1, inDeck, Plain("hexfrog"), true);
            Check(frog.Card == Plain("hexfrog") && RunAffixes.HeldBy(frog.Card).Count == 0, "self-transform: a frog in the deck is the plain frog");
        }
        { // A hand upgrade (Reforestation after three of its owner's turns) keeps cost-1 on the upgraded form.
            Game g = Start("EDR_843", CardClass.DRUID, "cost-1");
            IPlayable card = g.Player1.HandZone.First(p => p.Card.Id == "EDR_843");
            for (int i = 0; i < 3; i++)
            {
                Check(g.Process(EndTurnTask.Any(g.CurrentPlayer)), "self-transform: end turn");
                Check(g.Process(EndTurnTask.Any(g.CurrentPlayer)), "self-transform: end turn");
            }
            IPlayable upgraded = g.IdEntityDic[card.Id] as IPlayable;
            Check(upgraded != null && upgraded.Card.Id == "EDR_843t1" && RunAffixes.HeldBy(upgraded.Card).SequenceEqual(new[] { "cost-1" })
                && upgraded.Cost == Plain("EDR_843t1").Cost - 1,
                "self-transform: Reforestation upgrades and keeps cost-1 (" + upgraded?.Card.Id + " " + string.Join("+", RunAffixes.HeldBy(upgraded?.Card)) + " @" + upgraded?.Cost + ")");
        }
        { // One carried variant per form; a variant target is kept as it is (no affix twice).
            var variant = RunAffixes.Apply(Plain("LOOT_285"), new[] { "fortified" });
            var carried = RunAffixes.CarryOver(variant, Plain("LOOT_285t3"));
            Check(carried == RunAffixes.CarryOver(variant, Plain("LOOT_285t3")) && RunAffixes.CarryOver(variant, carried) == carried,
                "self-transform: one variant per form, never carried twice");
        }
    }

    // remix.8's options (RunRemixOptions): off unless the definition asks; Ascension's modifiers combine by level; anomalies,
    // hero powers and boss affixes are drawn from the seed; the triple merge keeps golden counts within the deck.
    internal const string AscensionBlock = "\"ascension\": [ { \"level\": 1, \"bossAffixes\": { \"fromRound\": 4, \"points\": 2 } }, "
        + "{ \"level\": 2, \"playerHealthBase\": -5 }, { \"level\": 3, \"bossRelicRounds\": [6, 7] }, { \"level\": 4, \"lootOptions\": 2 }, "
        + "{ \"level\": 5, \"dropRewards\": [{ \"round\": 3, \"reward\": \"activeTreasure\" }] }, { \"level\": 6, \"bossHealthPercent\": 25 }, "
        + "{ \"level\": 7, \"bossStartingManaBonus\": { \"fromRound\": 4, \"mana\": 1 } }, { \"level\": 8, \"bossRelicRounds\": [5], \"finalBossRelics\": 2 }, "
        + "{ \"level\": 9, \"treasureOptions\": 2 }, "
        + "{ \"level\": 10, \"hostileAnomaly\": true, \"untilAnomalies\": { \"bossAffixes\": { \"fromRound\": 6, \"points\": 4 } } } ], "
        + "\"bossRelics\": { \"rounds\": [8], \"count\": 1 }, ";
    // remix/bosses/boss-affixes.json as make_bosses.py writes it.
    internal const string BossAffixBlock = "\"bossAffixes\": { \"points\": { \"common\": 1, \"rare\": 2, \"epic\": 4, \"legendary\": 8 }, "
        + "\"budget\": { \"1\": 2, \"2\": 4, \"3\": 6, \"4\": 9, \"5\": 12, \"6\": 16, \"7\": 20, \"8\": 25 }, "
        + "\"weights\": { \"1\": { \"common\": 4, \"rare\": 1 }, \"3\": { \"common\": 3, \"rare\": 3, \"epic\": 1 }, "
        + "\"5\": { \"common\": 2, \"rare\": 3, \"epic\": 2, \"legendary\": 1 }, \"7\": { \"common\": 1, \"rare\": 2, \"epic\": 3, \"legendary\": 2 } }, "
        + "\"legendary\": { \"tiers\": [\"epic\", \"rare\", \"rare\"] }, "
        + "\"targets\": { \"legendary\": \"core\", \"epic\": \"core\", \"rare\": \"deck\", \"common\": \"deck\" } }, ";
    internal const string AnomalyBlock = "\"anomalies\": { \"pool\": [\"DALA_850\", \"DALA_851\", \"DALA_852\"], \"hostile\": [\"DALA_852\"], \"every\": 2 }, ";
    internal const string HeroPowerBlock = "\"heroPowers\": { \"pick\": \"random\", \"byClass\": { \"MAGE\": [\"DALA_Mage_HP1\", \"DALA_Mage_HP2\"] }, "
        + "\"basic\": { \"MAGE\": \"CS2_034\" }, \"any\": [\"ICC_481p\"] }, ";

    private static void RemixOptions()
    {
        string fixture = Read("fixtures", "complete-run.json");
        RunDefinition plain = RunDefinition.Parse(fixture);
        Check(!plain.Remix.Any && plain.Remix.MaxAscension == 0 && plain.Remix.Modifiers(0).BossRelicRounds.Count == 0,
            "remix.8: every option is off unless the definition asks");
        string full = fixture.Replace("\"version\": 1,", "\"version\": 1, \"tripleMerge\": true, " + AffixBlock + " " + AscensionBlock + BossAffixBlock + HeroPowerBlock)
            .Replace("\"id\": \"mage-final\",", "\"id\": \"mage-final\", \"relics\": [\"LOOTA_803\", \"DALA_728\"],");
        Check(full.Contains("\"relics\""), "remix.8: the fixture has the final boss to give relics");
        RunDefinition def = RunDefinition.Parse(full);
        RunRemixOptions remix = def.Remix;
        Check(remix.Any && remix.TripleMerge && remix.MaxAscension == 10 && remix.BossRelics["mage-final"].SequenceEqual(new[] { "LOOTA_803", "DALA_728" })
            && remix.BossRelicRounds.SequenceEqual(new[] { 8 }) && remix.BossRelicCount == 1 && remix.HeroPowers != null && remix.BossAffixes != null
            && remix.Anomalies == null, "remix.8: options parsed");

        // Ascension: each level adds its modifier to the ones below it.
        var a0 = remix.Modifiers(0);
        Check(a0.BossRelicRounds.SequenceEqual(new[] { 8 }) && a0.FinalBossRelics == 1 && a0.BossHealthPercent == 0 && a0.LootOptions == 3
            && a0.TreasureOptions == 3 && a0.PlayerHealthBase == 0 && a0.BossAffixPointsAt(8) == 0, "ascension 0: the remix as it is, the final boss with its relic");
        Check(remix.Modifiers(1).BossAffixPointsAt(4) == 2 && remix.Modifiers(1).BossAffixPointsAt(8) == 2 && remix.Modifiers(1).BossAffixPointsAt(3) == 0,
            "ascension 1: 2 more boss-affix points from round 4");
        Check(remix.Modifiers(2).PlayerHealthBase == -5 && remix.Modifiers(9).PlayerHealthBase == -5, "ascension 2: 5 less Health, kept above");
        Check(remix.Modifiers(3).BossRelicRounds.SequenceEqual(new[] { 6, 7, 8 }) && remix.Modifiers(8).BossRelicRounds.SequenceEqual(new[] { 5, 6, 7, 8 }),
            "ascension 3 and 8: relic rounds add up");
        Check(remix.Modifiers(4).LootOptions == 2 && remix.Modifiers(4).TreasureOptions == 3 && remix.Modifiers(9).TreasureOptions == 2,
            "ascension 4 and 9: fewer loot and treasure options");
        Check(remix.Modifiers(4).Rewards(def.Round(3)).Contains(RunRewardKind.ActiveTreasure)
            && remix.Modifiers(5).Rewards(def.Round(3)).SequenceEqual(new[] { RunRewardKind.Loot })
            && remix.Modifiers(5).Rewards(def.Round(7)).Contains(RunRewardKind.ActiveTreasure), "ascension 5: round 3 drops its active treasure, round 7 keeps it");
        var a6 = remix.Modifiers(6);
        Check(a6.BossHealth(100, 5) == 125 && a6.BossHealth(100, 1) == 100 && a6.BossHealth(33, 3) == 40 && a6.BossHealth(0, 4) == 0
            && a6.BossHealth(900, 8) == 1000, "ascension 6: +25 % boss Health from round 2, rounded to 5, at most 1000");
        var a7 = remix.Modifiers(7);
        Check(a7.BossMana(2, 8) == 3 && a7.BossMana(0, 3) == 0 && a7.BossMana(0, 4) == 1 && a6.BossMana(2, 8) == 2, "ascension 7: one more boss mana crystal from round 4");
        var relics = remix.BossRelics["mage-final"];
        Check(a0.BossRelics(relics, 8, 8, remix.BossRelicCount).SequenceEqual(new[] { "LOOTA_803" }) && a0.BossRelics(relics, 7, 8, 1).Count == 0
            && remix.Modifiers(3).BossRelics(relics, 7, 8, 1).SequenceEqual(new[] { "LOOTA_803" })
            && remix.Modifiers(8).BossRelics(relics, 8, 8, 1).SequenceEqual(new[] { "LOOTA_803", "DALA_728" }), "ascension: the boss's relics by round and level");
        var a10 = remix.Modifiers(10);
        Check(a10.BossAffixPointsAt(6) == 6 && a10.BossAffixPointsAt(5) == 2 && !a10.HostileAnomaly,
            "ascension 10 without anomalies: 4 more boss-affix points from round 6, on top of level 1's 2");
        RunDefinition withAnomalies = RunDefinition.Parse(full.Replace("\"tripleMerge\": true,", "\"tripleMerge\": true, " + AnomalyBlock));
        var h10 = withAnomalies.Remix.Modifiers(10);
        Check(h10.HostileAnomaly && h10.BossAffixPointsAt(6) == 2, "ascension 10 with anomalies: a hostile anomaly instead");
        Throws<ArgumentOutOfRangeException>(() => remix.Modifiers(11), "ascension: no level past the last");

        // Anomalies: one per window of rounds, drawn from the seed; the hostile ones at Ascension 10.
        RunAnomalyOptions anomalies = withAnomalies.Remix.Anomalies;
        Check(anomalies.Every == 2 && anomalies.Pool.Count == 3, "anomalies: parsed");
        var seen = new HashSet<string>();
        for (long seed = 0; seed < 40; seed++)
        {
            Check(anomalies.At(seed, 1, false, null) == anomalies.At(seed, 2, false, null) && anomalies.At(seed, 3, false, null) == anomalies.At(seed, 4, false, null)
                && anomalies.At(seed, 5, false, null) == anomalies.At(seed, 5, false, null), "anomalies: the same one through a window, the same for a seed");
            Check(anomalies.At(seed, 7, true, null) == "DALA_852", "anomalies: hostile ones only when asked");
            Check(anomalies.At(seed, 1, false, id => id == "DALA_851") == "DALA_851", "anomalies: admitted ones only");
            seen.Add(anomalies.At(seed, 1, false, null));
        }
        Check(seen.Count == 3, "anomalies: every one of the pool comes up");

        // Hero powers: the class's pool without its basic power (8.25); "random" always draws one of them.
        RunHeroPowerOptions powers = remix.HeroPowers;
        Check(!powers.Choose && powers.Pool("MAGE", null).SequenceEqual(new[] { "DALA_Mage_HP1", "DALA_Mage_HP2", "ICC_481p" })
            && powers.Pool("WARRIOR", null).SequenceEqual(new[] { "ICC_481p" }) && powers.IsBasic("MAGE", "CS2_034"), "hero powers: the class's pool, never its basic power");
        var drawn = Enumerable.Range(0, 60).Select(s => powers.Random("MAGE", s, null)).ToList();
        Check(!drawn.Contains(null) && drawn.Contains("DALA_Mage_HP2") && !drawn.Contains("CS2_034") && powers.Random("MAGE", 7, null) == drawn[7],
            "hero powers: random from the seed, never the basic power");

        // Boss affixes: each boss spends the round's budget of points on the shipped bosses' decks (the tiers by the round's
        // weight band, the epic and legendary entries on the core), seeded by run and boss.
        RunDefinition shipped = RunDefinition.Parse(Read("data", "runs", "loot-v1.json"));
        RunBossAffixRules bossRules = remix.BossAffixes;
        RunAffixRules affixRules = def.Affixes;
        IRunAffixCards cards = RunAffixCards.Engine;
        Check(bossRules.BudgetAt(1) == 2 && bossRules.BudgetAt(5) == 12 && bossRules.BudgetAt(8) == 25 && bossRules.Points["legendary"] == 8
            && bossRules.BandAt(2).FromRound == 1 && bossRules.BandAt(4).FromRound == 3 && bossRules.BandAt(16).FromRound == 7
            && bossRules.BandAt(8).Weights.First().Key == "legendary", "boss affixes: points, budget and weight bands parsed (the dearest tier first)");
        int draws = 0, whole = 0, legendaries = 0;
        var shapes = new Dictionary<int, HashSet<string>>();
        bool ToCore(string tier) => bossRules.CoreTargets.TryGetValue(tier, out bool isCore) && isCore;
        string Shape(RunBossAffixDraw d) => string.Join("+", d.Tiers.Values.OrderByDescending(t => bossRules.Points[t]).ThenBy(t => t, StringComparer.Ordinal));
        void CheckDraw(RunBossAffixDraw draw, RunBoss boss, int round, IReadOnlyList<string> coreIds, string what)
        {
            Check(draw.Spent <= draw.Budget && draw.Spent == draw.Tiers.Values.Sum(t => bossRules.Points[t]) && draw.Tiers.Count == draw.Affixes.Count,
                what + ": spends " + draw.Spent + " of " + draw.Budget + " points");
            var band = bossRules.BandAt(round).Weights.Where(p => p.Value > 0).Select(p => p.Key).ToList();
            Check(draw.Tiers.Values.All(band.Contains), what + ": only tiers the round's band weighs (" + Shape(draw) + ")");
            foreach (var pair in draw.Affixes)
            {
                string tier = draw.Tiers[pair.Key], type = cards.TypeOf(pair.Key);
                var tiers = tier == "legendary" ? bossRules.LegendaryTiers : new[] { tier };
                // One entry a card (the legendary one with its three affixes), every affix of its tier and valid on top of the ones before.
                bool valid = boss.Deck.Contains(pair.Key) && pair.Value.Count == tiers.Count;
                var held = new List<string>();
                for (int i = 0; valid && i < pair.Value.Count; i++)
                {
                    valid = affixRules.Pools[type].TryGetValue(tiers[i], out var pool) && pool.Contains(pair.Value[i]) && cards.CanTake(pair.Key, held, pair.Value[i]);
                    held.Add(pair.Value[i]);
                }
                Check(valid, what + ": " + pair.Key + " " + string.Join("+", pair.Value) + " is a valid " + tier + " entry");
                if (ToCore(tier))
                    Check(coreIds.Contains(pair.Key), what + ": the " + tier + " entry " + pair.Key + " is on the core");
            }
            // It stops short of the budget by the cheapest tier or more only when no card left can take that tier.
            string cheapest = band.OrderBy(t => bossRules.Points[t]).First();
            if (draw.Budget - draw.Spent >= bossRules.Points[cheapest] && !ToCore(cheapest))
            {
                var open = boss.Deck.Distinct().Where(id => !draw.Affixes.ContainsKey(id) && cards.TypeOf(id) != null && affixRules.Pools.ContainsKey(cards.TypeOf(id))
                    && affixRules.Pools[cards.TypeOf(id)].TryGetValue(cheapest, out var pool) && pool.Any(a => affixRules.Allowed(cards, id, new string[0], a))).ToList();
                Check(open.Count == 0, what + ": " + (draw.Budget - draw.Spent) + " points left while " + string.Join(", ", open) + " could take a " + cheapest);
            }
        }
        foreach (RunBoss boss in shipped.Bosses.Where(b => b.Deck.Count > 0))
        {
            var minions = boss.Deck.Distinct().Where(id => cards.TypeOf(id) == "MINION").ToList();
            foreach (int round in boss.Rounds)
            {
                string what = "boss affixes " + boss.Id + " r" + round;
                var draw = bossRules.Draw(affixRules, cards, boss, null, round, 11);
                Check(draw.Budget == bossRules.BudgetAt(round), what + ": the round's budget");
                CheckDraw(draw, boss, round, minions, what);
                var again = bossRules.Draw(affixRules, cards, boss, null, round, 11);
                Check(again.Spent == draw.Spent && again.Affixes.Count == draw.Affixes.Count
                    && again.Affixes.All(p => draw.Affixes.TryGetValue(p.Key, out var l) && l.SequenceEqual(p.Value) && draw.Tiers[p.Key] == again.Tiers[p.Key]),
                    what + ": the same for the seed");
                Check(bossRules.Roll(affixRules, cards, boss, null, round, 11).Count == draw.Affixes.Count, what + ": Roll is the draw's affixes");
                draws++;
                if (draw.Spent > draw.Budget - bossRules.Points.Values.Min()) whole++;
                if (draw.Tiers.ContainsValue("legendary")) legendaries++;
                if (!shapes.TryGetValue(round, out var roundShapes)) shapes[round] = roundShapes = new HashSet<string>();
                roundShapes.Add(Shape(draw));
                // Ascension adds points to the budget, never takes any.
                int extra = remix.Modifiers(10).BossAffixPointsAt(round);
                var plus = bossRules.Draw(affixRules, cards, boss, null, round, 11, extra);
                Check(plus.Budget == draw.Budget + extra && (round < 4 || extra >= 2), what + ": Ascension 10 adds " + extra + " points");
                CheckDraw(plus, boss, round, minions, what + " (Ascension 10)");
            }
        }
        Console.WriteLine("boss affixes: " + whole + " of " + draws + " draws spend their whole budget, " + legendaries + " with a legendary card; shapes by round: "
            + string.Join(", ", shapes.OrderBy(p => p.Key).Select(p => "r" + p.Key + " " + p.Value.Count)));
        Check(draws > 0 && whole >= draws * 0.9, "boss affixes: most draws spend their whole budget");
        Check(legendaries > 0, "boss affixes: late bosses get their legendary card");
        Check(shapes.Where(p => p.Key >= 3).All(p => p.Value.Count > 1), "boss affixes: different bosses spend the same budget differently");
        RunBoss final = shipped.Bosses.First(b => b.Rounds.Contains(8) && b.Deck.Any(id => cards.TypeOf(id) == "MINION"));
        var bySeed = new HashSet<string>();
        for (long seed = 0; seed < 20; seed++) bySeed.Add(Shape(bossRules.Draw(affixRules, cards, final, null, 8, seed)));
        Check(bySeed.Count > 1, "boss affixes: different seeds spend the final boss's budget differently (" + string.Join(" | ", bySeed.Take(4)) + ")");
        string strongest = final.Deck.Distinct().Where(id => cards.TypeOf(id) == "MINION").OrderByDescending(cards.CostOf).First();
        var finalDraw = bossRules.Draw(affixRules, cards, final, new[] { strongest }, 8, 5);
        CheckDraw(finalDraw, final, 8, new[] { strongest }, "boss affixes " + final.Id + " with a core of 1");
        Check(finalDraw.Tiers.Count(p => ToCore(p.Value)) <= 1,"boss affixes: one core card takes one core entry at most");

        // Triple merge: three plain copies become one golden one; removals take plain copies first; treasures never merge.
        var mergeState = new RunState { Deck = new List<string> { "a", "a", "a", "b", "b", "t", "t", "t" } };
        var deck = mergeState.Deck;
        var golden = mergeState.Remix.Golden;
        bool Any(string id, IReadOnlyCollection<string> held, string affix) => true;
        var merged = RunCopies.Merge(mergeState, id => id != "t", Any);
        Check(merged.SequenceEqual(new[] { "a" }) && deck.Count(c => c == "a") == 1 && golden["a"] == 1 && deck.Count(c => c == "t") == 3,
            "triple merge: three copies of a become one golden copy, treasures stay");
        deck.AddRange(new[] { "a", "a", "a", "b" });
        merged = RunCopies.Merge(mergeState, id => id != "t", Any);
        Check(merged.SequenceEqual(new[] { "a", "b" }) && deck.Count(c => c == "a") == 2 && golden["a"] == 2 && golden["b"] == 1 && deck.Count(c => c == "b") == 1,
            "triple merge: golden copies never merge again; the next three plain copies do");
        deck.Remove("a"); deck.Remove("a");
        RunCopies.Merge(mergeState, id => id != "t", Any);
        Check(!golden.ContainsKey("a") && golden["b"] == 1, "triple merge: golden counts follow the deck");

        // remix 8.15: the golden copy holds the sum of its copies' affixes (GoldenAffixes, the one merge rule), with no cap
        // (the user: the golden copy may hold more than 3), and what the card cannot take on top of the others is dropped.
        var summed = new RunState { Deck = new List<string> { "c", "c", "c" } };
        RunCopies.Of(summed, "c")[0].Affixes.AddRange(new[] { "taunt", "cost-1", "lifesteal" });
        RunCopies.Of(summed, "c")[1].Affixes.AddRange(new[] { "rush", "divine-shield" });
        RunCopies.Of(summed, "c")[2].Affixes.AddRange(new[] { "windfury", "mega-windfury", "poisonous" });
        RunCopies.Merge(summed, id => true, (id, held, affix) => !(affix == "mega-windfury" && held.Contains("windfury")));
        var goldCopy = RunCopies.Of(summed, "c").Single();
        Check(goldCopy.Golden && goldCopy.Affixes.SequenceEqual(new[] { "taunt", "cost-1", "lifesteal", "rush", "divine-shield", "windfury", "poisonous" }) && summed.Deck.Count == 1,
            "triple merge: the golden copy sums its copies' affixes, 7 of them, no cap of 3 (" + string.Join(",", goldCopy.Affixes) + ")");
        Check(RunCopies.DeckGolden(summed).SequenceEqual(new[] { true }) && RunCopies.DeckAffixes(summed).Single().Count == 7,
            "triple merge: the match plays the golden copy with its summed affixes");
        // remix 8.25: a golden made of 2 copies is completed up to 3 affixes; of 3 copies it is not topped up.
        var two = new RunState { Deck = new List<string> { "e", "e" } };
        RunCopies.Of(two, "e")[0].Affixes.Add("taunt");
        RunCopies.Of(two, "e")[1].Affixes.Add("rush");
        var extras = new Queue<string>(new[] { "lifesteal", "poisonous", "charge" });
        RunCopies.Merge(two, id => true, Any, 2, (id, held, taken) => { string a = extras.Dequeue(); return taken.Contains(a) ? null : a; });
        var twoGold = RunCopies.Of(two, "e").Single();
        Check(twoGold.Golden && twoGold.Affixes.SequenceEqual(new[] { "taunt", "rush", "lifesteal" }) && two.Deck.Count == 1,
            "2-copy merge: the golden is completed up to 3 affixes (" + string.Join(",", twoGold.Affixes) + ")");
        var two3 = new RunState { Deck = new List<string> { "f", "f" } };
        foreach (var c in RunCopies.Of(two3, "f")) c.Affixes.AddRange(c == RunCopies.Of(two3, "f")[0] ? new[] { "taunt", "rush" } : new[] { "charge", "lifesteal" });
        RunCopies.Merge(two3, id => true, Any, 2, (id, held, taken) => "never");
        Check(RunCopies.Of(two3, "f").Single().Affixes.Count == 4, "2-copy merge: a golden that already has 3 or more is not topped up");
        var three = new RunState { Deck = new List<string> { "g", "g", "g" } };
        RunCopies.Merge(three, id => true, Any, 3, (id, held, taken) => "never");
        Check(RunCopies.Of(three, "g").Single().Affixes.Count == 0, "3-copy merge: no top-up");
        // A save from before the no-repeat rule may hold an affix on two copies: the sum holds it once.
        var legacy = new RunState { Deck = new List<string> { "d", "d", "d" } };
        RunCopies.Of(legacy, "d")[0].Affixes.AddRange(new[] { "taunt", "cost-1" });
        RunCopies.Of(legacy, "d")[1].Affixes.AddRange(new[] { "taunt", "cost-1" });
        RunCopies.Merge(legacy, id => true, Any);
        var legacyGold = RunCopies.Of(legacy, "d").Single().Affixes;
        Check(legacyGold.SequenceEqual(new[] { "taunt", "cost-1" }) && legacyGold.Distinct().Count() == legacyGold.Count,
            "triple merge no-repeat: an affix two old copies share is held once (" + string.Join(",", legacyGold) + ")");
    }

    // remix.8.3's anomaly choice ("anomalies" with "choose"): after the hero power, 3 different anomalies of the pool (the
    // hostile ones at Ascension 10) or none; the choice holds for the whole run, takes no step of the run's sequence, survives
    // a clone and a reroll; a run without a choice (an older save) keeps the seed's draw.
    private static void AnomalyChoice()
    {
        string fixture = Read("fixtures", "complete-run.json");
        const string friends = "\"title\": \"LOOTA_Mage_22\", \"source\": \"fixture\",";
        string baseJson = fixture.Replace(friends, friends + " \"pool\": \"class\",");
        string block = "\"anomalies\": { \"pool\": [\"DALA_850\", \"DALA_851\", \"DALA_852\", \"DALA_853\", \"DALA_854\"], "
            + "\"hostile\": [\"DALA_852\", \"DALA_853\", \"DALA_854\"], \"choose\": true }, ";
        string head = "\"version\": 1, \"rerolls\": 3, " + AscensionBlock + HeroPowerBlock.Replace("\"random\"", "\"choose\"");
        RunDefinition seededDef = RunDefinition.Parse(baseJson.Replace("\"version\": 1,", head + block.Replace("\"choose\": true", "\"every\": 0")));
        RunDefinition chooseDef = RunDefinition.Parse(baseJson.Replace("\"version\": 1,", head + block));
        Check(chooseDef.Remix.Anomalies.Choose && !seededDef.Remix.Anomalies.Choose, "anomaly choice: \"choose\" parsed, off by default");
        Throws<InvalidDataException>(() => RunDefinition.Parse(baseJson.Replace("\"version\": 1,", head + block.Replace("\"choose\": true", "\"choose\": true, \"every\": 2"))),
            "anomaly choice: \"choose\" with \"every\" is refused");
        var seeded = new RunEngine(RunAdmission.Evaluate(seededDef, Playable, Labelled, ClassCards, RunAffixCards.Engine), allowIncomplete: true);
        var choose = new RunEngine(RunAdmission.Evaluate(chooseDef, Playable, Labelled, ClassCards, RunAffixCards.Engine), allowIncomplete: true);
        var pool = chooseDef.Remix.Anomalies.Pool;
        var hostile = chooseDef.Remix.Anomalies.Hostile;

        // Wins every fight to the round, choosing the first option of every other offer; returns the run there.
        RunState Play(RunEngine engine, RunState run, int round)
        {
            while (run.Status == RunStatus.Active)
            {
                if (run.Offer != null) { engine.Choose(run, 0); continue; }
                if (run.Round >= round) break;
                engine.ResolveFight(run, RunFightResult.Won);
            }
            return run;
        }

        bool rerolled = false, rerollChanged = false;
        for (long seed = 0; seed < 8; seed++)
        {
            RunState run = choose.Start("MAGE", "HERO_08", seed);
            Check(run.Offer?.Kind == RunRewardKind.HeroPower && run.PendingRewards.SequenceEqual(new[] { RunRewardKind.Anomaly }),
                "anomaly choice: offered after the hero power");
            choose.Choose(run, 0);
            Check(run.Offer?.Kind == RunRewardKind.Anomaly && run.Offer.Options.Count == 3 && choose.CanSkip(run)
                && run.Offer.Options.Select(o => o.Cards.Single()).Distinct().Count() == 3
                && run.Offer.Options.All(o => pool.Contains(o.Cards[0]) && o.Affixes == null), "anomaly choice: three different anomalies of the pool");
            Check(choose.Anomaly(run) == null, "anomaly choice: none while the offer is up");
            // The offer takes no step: the run's draws are the seeded definition's.
            RunState plain = seeded.Start("MAGE", "HERO_08", seed);
            seeded.Choose(plain, 0);
            Check(run.Step == plain.Step && run.NextBoss == plain.NextBoss, "anomaly choice: no step of the run's sequence");

            // A reroll draws again (no step either) and the choice holds through every round and a clone.
            if (choose.RerollsLeft(run) > 0)
            {
                int step = run.Step;
                var before = run.Offer.Options.Select(o => o.Cards[0]).ToList();
                RunState again = run.Clone();
                choose.Reroll(again);
                Check(again.Offer.Kind == RunRewardKind.Anomaly && again.Offer.Options.Count == 3 && again.Step == step
                    && again.Offer.Options.Select(o => o.Cards[0]).Distinct().Count() == 3, "anomaly choice: a reroll offers three anomalies again");
                if (!again.Offer.Options.Select(o => o.Cards[0]).SequenceEqual(before)) rerollChanged = true;
                rerolled = true;
            }
            string picked = run.Offer.Options[2].Cards[0];
            choose.Choose(run, 2);
            Check(run.Remix.AnomalyChosen && run.Remix.Anomaly == picked && !run.Deck.Contains(picked) && choose.Anomaly(run) == picked,
                "anomaly choice: the chosen anomaly is the run's");
            RunState mid = Play(choose, run, 3);
            Check(choose.NextEncounter(mid).Anomaly == picked && mid.Clone().Remix.Anomaly == picked && mid.Clone().Remix.AnomalyChosen,
                "anomaly choice: the same at round 3 and after a clone");
            RunState late = Play(choose, mid, 8);
            Check(choose.NextEncounter(late).Anomaly == picked, "anomaly choice: the same at round 8");

            // Skip: none, for the whole run.
            RunState none = choose.Start("MAGE", "HERO_08", seed);
            choose.Choose(none, 0);
            choose.Skip(none);
            Check(none.Remix.AnomalyChosen && none.Remix.Anomaly == null && !none.Remix.IsEmpty && choose.Anomaly(none) == null,
                "anomaly choice: skipping plays with none");
            Check(choose.NextEncounter(Play(choose, none, 5)).Anomaly == null, "anomaly choice: none at round 5 too");

            // An older save (no choice recorded, no offer pending) keeps the seed's draw.
            RunState old = Play(choose, choose.Start("MAGE", "HERO_08", seed), 2);
            old.Remix.AnomalyChosen = false;
            old.Remix.Anomaly = null;
            Check(choose.Anomaly(old) == chooseDef.Remix.Anomalies.At(old.Seed, old.Round, false, null) && choose.Anomaly(old) != null,
                "anomaly choice: a run without a choice draws from the seed");
            // A chosen anomaly the engine no longer plays falls back to none.
            RunState stale = old.Clone();
            stale.Remix.AnomalyChosen = true;
            stale.Remix.Anomaly = "DALA_799";
            Check(choose.Anomaly(stale) == null, "anomaly choice: an unknown chosen anomaly plays as none");

            // Ascension 10: the three come from the hostile pool.
            RunState a10 = choose.Start("MAGE", "HERO_08", seed, ascension: 10);
            choose.Choose(a10, 0);
            Check(a10.Offer?.Kind == RunRewardKind.Anomaly && a10.Offer.Options.Count == 3 && a10.Offer.Options.All(o => hostile.Contains(o.Cards[0])),
                "anomaly choice: Ascension 10 offers hostile anomalies only");
        }
        Check(!rerolled || rerollChanged, "anomaly choice: a reroll can change the options");
    }

    // remix.8 on the run engine: off, a run is as before; on, the hero power pick comes first, Ascension changes Health,
    // offers and the boss, the triple merge and the pity rule work on offers, growth is kept with a win.
    private static void RemixRuns()
    {
        string fixture = Read("fixtures", "complete-run.json");
        const string friends = "\"title\": \"LOOTA_Mage_22\", \"source\": \"fixture\",";
        string baseJson = fixture.Replace(friends, friends + " \"pool\": \"class\",");
        string remixJson = baseJson.Replace("\"version\": 1,", "\"version\": 1, \"tripleMerge\": true, " + LegendaryBlock + " " + AscensionBlock
                + HeroPowerBlock.Replace("\"random\"", "\"choose\"") + AnomalyBlock)
            .Replace("\"id\": \"mage-final\",", "\"id\": \"mage-final\", \"relics\": [\"LOOTA_803\", \"DALA_728\"],");
        RunDefinition plainDef = RunDefinition.Parse(baseJson), remixDef = RunDefinition.Parse(remixJson);
        var plain = new RunEngine(RunAdmission.Evaluate(plainDef, Playable, Labelled, ClassCards, RunAffixCards.Engine), allowIncomplete: true);
        var remix = new RunEngine(RunAdmission.Evaluate(remixDef, Playable, Labelled, ClassCards, RunAffixCards.Engine), allowIncomplete: true);

        // Plays the run to the round (choosing the first option, a hero power pick included), and returns it there.
        RunState To(RunEngine engine, long seed, int round, int ascension = 0)
        {
            RunState run = engine.Start("MAGE", "HERO_08", seed, ascension: ascension);
            while (run.Status == RunStatus.Active)
            {
                if (run.Offer != null) { engine.Choose(run, 0); continue; }
                if (run.Round >= round) break;
                engine.ResolveFight(run, RunFightResult.Won);
            }
            return run;
        }

        for (long seed = 0; seed < 12; seed++)
        {
            RunState off = To(plain, seed, 9);
            Check(off.Remix.IsEmpty && off.Status == RunStatus.Won, "remix.8 off: a whole run keeps no remix state");
            Throws<ArgumentOutOfRangeException>(() => plain.Start("MAGE", "HERO_08", seed, ascension: 1), "ascension: none in a definition without it");

            // The hero power pick: first, three different powers of the class's pool; the boss stays the preview's.
            RunState run = remix.Start("MAGE", "HERO_08", seed);
            Check(run.Offer?.Kind == RunRewardKind.HeroPower && run.Offer.Options.Count == 3 && run.PendingRewards.Count == 0
                && run.Offer.Options.Select(o => o.Cards.Single()).Distinct().Count() == 3
                && run.Offer.Options.All(o => remixDef.Remix.HeroPowers.Pool("MAGE", null).Contains(o.Cards[0])) && run.Offer.Options.All(o => o.Affixes == null),
                "hero power pick: three of the class's pool, no affixes");
            Check(run.NextBoss == plain.Start("MAGE", "HERO_08", seed).NextBoss && run.NextBoss == remix.PreviewFirstBoss(seed), "hero power pick: the first boss is the preview's");
            string power = run.Offer.Options[1].Cards[0];
            remix.Choose(run, 1);
            Check(run.Remix.HeroPower == (power == "CS2_034" ? null : power) && remix.NextEncounter(run).HeroPower == run.Remix.HeroPower
                && !run.Deck.Contains(power), "hero power pick: the chosen power plays, the basic one keeps the hero's");
            RunState stale = run.Clone();
            stale.Remix.HeroPower = "DALA_Rogue_HP1";
            Check(remix.NextEncounter(stale).HeroPower == null, "hero power pick: a power outside the class's pool (an old save) falls back to the hero's");
            RunState skipped = remix.Start("MAGE", "HERO_08", seed);
            remix.Skip(skipped);
            Check(skipped.Remix.HeroPower == null && skipped.Offer == null, "hero power pick: skipping keeps the hero's");

            // Ascension: Health, offers, rewards and the boss.
            Check(remix.PlayerHealth(remix.Start("MAGE", "HERO_08", seed, ascension: 2)) == plain.PlayerHealth(off) - 5 - 5 * 7
                || remix.PlayerHealth(remix.Start("MAGE", "HERO_08", seed, ascension: 2)) == remixDef.BaseHealth - 5, "ascension 2: 5 less Health");
            Throws<ArgumentOutOfRangeException>(() => remix.Start("MAGE", "HERO_08", seed, ascension: 11), "ascension: no level past the last");
            RunState a4 = remix.Start("MAGE", "HERO_08", seed, ascension: 4);
            remix.Skip(a4);
            remix.ResolveFight(a4, RunFightResult.Won);
            int lootShown = 0;
            while (a4.Offer != null)
            {
                if (a4.Offer.Kind == RunRewardKind.Loot) { Check(a4.Offer.Options.Count == 2, "ascension 4: two loot bundles"); lootShown++; }
                if (a4.Offer.Kind == RunRewardKind.PassiveTreasure) Check(a4.Offer.Options.Count == 3, "ascension 4: three treasures still");
                remix.Choose(a4, 0);
            }
            Check(lootShown == 1, "ascension 4: round 1's loot offered");
            RunState a5 = To(remix, seed, 3, 5);
            remix.ResolveFight(a5, RunFightResult.Won);
            var round3 = new List<RunRewardKind>();
            while (a5.Offer != null) { round3.Add(a5.Offer.Kind); remix.Choose(a5, 0); }
            Check(!round3.Contains(RunRewardKind.ActiveTreasure) && round3.Contains(RunRewardKind.Loot), "ascension 5: round 3 offers no active treasure");
            RunState a8 = To(remix, seed, 8, 8), a0 = To(remix, seed, 8, 0), a7 = To(remix, seed, 8, 7);
            RunEncounter final8 = remix.NextEncounter(a8), final0 = remix.NextEncounter(a0);
            Check(final8.Boss.Id == final0.Boss.Id, "ascension: the same seed meets the same bosses at every level");
            if (final8.Boss.Id == "mage-final")
                Check(final0.BossRelics.SequenceEqual(new[] { "LOOTA_803" }) && final8.BossRelics.SequenceEqual(new[] { "LOOTA_803", "DALA_728" }),
                    "ascension 8: the final boss starts with both its relics");
            else Check(final8.BossRelics.Count == 0, "ascension: a boss without relics has none");
            Check(remix.NextEncounter(a7).BossStartingMana == 3 && final0.BossStartingMana == 2, "ascension 7: the final boss starts with 3 mana crystals");
            Check(final0.Anomaly != null && remixDef.Remix.Anomalies.Pool.Contains(final0.Anomaly) && final0.ToSpec(remixDef).Anomaly == final0.Anomaly,
                "anomalies: the run's anomaly reaches the match");
            Check(remix.NextEncounter(To(remix, seed, 8, 10)).Anomaly == "DALA_852", "ascension 10: the hostile anomaly");
            RunState a6 = To(remix, seed, 4, 6);
            var spec6 = remix.NextEncounter(a6).ToSpec(remixDef, id => 30);
            Check(spec6.NpcStartingHealth == 40 && remix.NextEncounter(To(remix, seed, 4, 5)).ToSpec(remixDef, id => 30).NpcStartingHealth == 0,
                "ascension 6: a boss with its hero's 30 Health starts with 40");
            Check(final0.ToSpec(remixDef).NpcLoadout == null || final0.ToSpec(remixDef).NpcLoadout.SequenceEqual(final0.BossRelics), "ascension: the relics are the boss's loadout");

            // The pity rule: by round 6 an offer has shown a legendary affix.
            Check(To(remix, seed, 7).Remix.PityMet, "affix pity: a legendary affix offered by round 6");
        }

        // Triple merge: a third copy chosen merges the three into one golden copy; a removal follows; off, nothing merges.
        RunState merging = remix.Start("MAGE", "HERO_08", 3);
        remix.Skip(merging);
        merging.Deck.RemoveAll(c => c == "CS2_120" || c == "CS2_029");
        merging.Deck.AddRange(new[] { "CS2_120", "CS2_120" });
        int size = merging.Deck.Count;
        merging.Offer = new RunOffer { Kind = RunRewardKind.CardPick, Options = { new RunOption { Cards = { "CS2_120" } } } };
        remix.Choose(merging, 0);
        Check(merging.Deck.Count(c => c == "CS2_120") == 1 && merging.Remix.Golden["CS2_120"] == 1 && merging.Deck.Count == size - 1,
            "triple merge: three Crocolisks become one golden one");
        Check(remix.NextEncounter(merging).Golden["CS2_120"] == 1 && remix.NextEncounter(merging).ToSpec(remixDef).PlayerCopyGolden.Count(g => g) == 1,
            "triple merge: the golden copy reaches the match");
        merging.Offer = new RunOffer { Kind = RunRewardKind.CardRemove, Options = { new RunOption { Cards = { "CS2_120" } } } };
        remix.Choose(merging, 0);
        Check(!merging.Remix.Golden.ContainsKey("CS2_120"), "triple merge: removing the golden copy's card removes its golden count");
        merging.Deck.AddRange(new[] { "CS2_029", "CS2_029" });
        merging.Offer = new RunOffer { Kind = RunRewardKind.CardPick, Options = { new RunOption { Cards = { "CS2_029" } } } };
        remix.Choose(merging, 0);
        Check(merging.Deck.Count(c => c == "CS2_029") == 1 && merging.Remix.Golden["CS2_029"] == 1 && RunCopies.Of(merging, "CS2_029").Single().Golden,
            "triple merge: spells merge too (remix 8.15), into one golden copy");
        RunState flat = plain.Start("MAGE", "HERO_08", 3);
        flat.Deck.RemoveAll(c => c == "CS2_120");
        flat.Deck.AddRange(new[] { "CS2_120", "CS2_120", "CS2_120" });
        flat.Offer = new RunOffer { Kind = RunRewardKind.CardPick, Options = { new RunOption { Cards = { "CS2_120" } } } };
        plain.Choose(flat, 0);
        Check(flat.Deck.Count(c => c == "CS2_120") >= 4 && flat.Remix.Golden.Count == 0, "triple merge: off unless the definition asks");

        // Growth: what persistent affixes grew joins the run with a win, never with a loss; the next fight plays it.
        RunState growing = remix.Start("MAGE", "HERO_08", 5);
        remix.Skip(growing);
        var grown = new Dictionary<string, IReadOnlyDictionary<string, int>> { { "CS2_120", new Dictionary<string, int> { { "evolution", 1 } } } };
        RunState lost = growing.Clone();
        remix.ResolveFight(growing, RunFightResult.Won, null, grown);
        while (growing.Offer != null) remix.Choose(growing, 0);
        remix.ResolveFight(growing, RunFightResult.Won, null, grown);
        Check(growing.Remix.Growth["CS2_120"]["evolution"] == 2, "growth: two wins grew twice");
        while (growing.Offer != null) remix.Choose(growing, 0);
        Check(remix.NextEncounter(growing).Growth["CS2_120"]["evolution"] == 2, "growth: the next fight plays it");
        remix.ResolveFight(lost, RunFightResult.Lost, null, grown);
        Check(lost.Remix.Growth.Count == 0, "growth: a loss keeps nothing");
        Check(growing.Clone().Remix.Growth["CS2_120"]["evolution"] == 2 && !ReferenceEquals(growing.Clone().Remix.Growth, growing.Remix.Growth), "growth: a cloned run has its own");
    }

    // remix 8.4: the faces of the remix's own treasures ("relicFaces", RunRelicFaces.cs), and the player-only relic no boss
    // may hold (War Echoes).
    private static void RelicFaces()
    {
        string fixture = Read("fixtures", "complete-run.json");
        RunDefinition With(string block, string bossRelics = null)
        {
            string text = fixture.Replace("\"version\": 1,", "\"version\": 1, " + block);
            if (bossRelics != null) text = text.Replace("\"id\": \"rogue-a\",", "\"id\": \"rogue-a\", \"relics\": " + bossRelics + ",");
            return RunDefinition.Parse(text);
        }
        const string faces = "\"relicFaces\": [ { \"id\": \"CS2_171\", \"name\": { \"enUS\": \"War Echoes\", \"esES\": \"Ecos de guerra\" }, "
            + "\"text\": { \"enUS\": \"<b>Passive</b> echo\", \"esMX\": \"<b>Pasivo</b> eco\" }, \"playerOnly\": true }, "
            + "{ \"id\": \"CS2_172\", \"text\": { \"enUS\": \"Doubled\" } } ], ";
        Check(RunDefinition.Parse(fixture).Remix.RelicFaces.Count == 0, "relic faces: none unless the definition lists them");
        RunDefinition def = With(faces, "[\"CS2_172\"]");
        var echo = def.Remix.RelicFaces.First(f => f.Card == "CS2_171");
        var doubled = def.Remix.RelicFaces.First(f => f.Card == "CS2_172");
        Check(def.Remix.RelicFaces.Count == 2 && echo.PlayerOnly && echo.Name["esES"] == "Ecos de guerra" && echo.Text["esMX"] == "<b>Pasivo</b> eco"
            && !doubled.PlayerOnly && doubled.Name.Count == 0 && doubled.Text["enUS"] == "Doubled",
            "relic faces: name, text per locale and playerOnly read; no name keeps the client's");
        Check(def.Remix.BossRelics["rogue-a"].SequenceEqual(new[] { "CS2_172" }), "relic faces: a boss may hold a relic that is not player-only");
        Throws<InvalidDataException>(() => With(faces, "[\"CS2_172\", \"CS2_171\"]"), "relic faces: a boss row that lists a player-only relic fails");
        Throws<InvalidDataException>(() => With("\"relicFaces\": [ { \"id\": \"CS2_179\", \"text\": { \"enUS\": \"x\" } } ], "),
            "relic faces: a face of a card that is not a passive treasure fails");
        Throws<InvalidDataException>(() => With("\"relicFaces\": [ { \"id\": \"CS2_171\", \"text\": { \"esES\": \"x\" } } ], "),
            "relic faces: a text with no enUS fallback fails");
        Throws<InvalidDataException>(() => With("\"relicFaces\": [ { \"id\": \"CS2_171\" } ], "), "relic faces: a face with no text fails");
        Throws<InvalidDataException>(() => With("\"relicFaces\": [ { \"id\": \"CS2_171\", \"text\": { \"enUS\": \"x\" }, \"cost\": 0 } ], "),
            "relic faces: an unknown key fails");
        Throws<InvalidDataException>(() => With("\"relicFaces\": [ { \"id\": \"CS2_171\", \"text\": { \"enUS\": \"x\" } }, { \"id\": \"CS2_171\", \"text\": { \"enUS\": \"y\" } } ], "),
            "relic faces: a treasure listed twice fails");
        // remix 8.86: the remix's own text of a boss's card; any card, with the same rules for the text.
        Check(RunDefinition.Parse(fixture).Remix.BossFaces.Count == 0, "boss faces: none unless the definition lists them");
        var drum = With("\"bossFaces\": [ { \"id\": \"TRLA_170\", \"text\": { \"enUS\": \"first Dragon\" } } ], ").Remix;
        Check(drum.BossFaces.Single().Card == "TRLA_170" && drum.BossFaces[0].Text["enUS"] == "first Dragon" && drum.RelicFaces.Count == 0,
            "boss faces: a boss's card needs no place in the treasures");
        Throws<InvalidDataException>(() => With("\"bossFaces\": [ { \"id\": \"TRLA_170\" } ], "), "boss faces: a face with no text fails");
    }

    // remix.8's challenges (remix/desafios-y-sets.md): off unless the definition asks; a challenge met gives the affix gift first
    // in the next rewards. remix 8.37 (the user: "vamos a sacar los sets también de las reliquias"): the relic sets are gone; a
    // definition that still has a "relicSets" block plays exactly as one without it.
    private static void RelicSetsGoneAndChallenges()
    {
        string fixture = Read("fixtures", "complete-run.json").Replace("\"passive\": [\"CS2_182\", \"CS2_120\", \"CS2_171\", \"CS2_172\", \"CS2_119\"]",
            "\"passive\": [\"CS2_182\", \"CS2_120\", \"CS2_171\", \"CS2_172\", \"CS2_179\", \"CS2_119\", \"CS2_118\"]");
        const string sets = "\"relicSets\": [ { \"id\": \"a\", \"members\": [\"CS2_171\", \"CS2_172\", \"CS2_179\"], \"at2\": { \"rerolls\": 1, \"health\": 5, \"openingDiscount\": 2 }, "
            + "\"at3\": { \"affixChance\": 15, \"legendaryOffer\": true, \"goldenBonus\": 1, \"heroPowerDiscount\": 1, \"startMana\": 1, \"deathGuard\": true, \"echoAffixes\": true } }, "
            + "{ \"id\": \"b\", \"members\": [\"CS2_119\", \"CS2_118\"], \"at2\": { \"mergeCopies\": 2, \"favor\": \"spells\" } } ], ";
        const string challenges = "\"challenges\": { \"list\": [ { \"id\": \"lean-deck\", \"card\": \"DAL_366t1\", \"atWin\": 5, \"deckAtMost\": 15 }, "
            + "{ \"id\": \"no-treasure\", \"card\": \"DAL_366t2\", \"atWin\": 1, \"passivesAtMost\": 0 }, "
            + "{ \"id\": \"golden-pair\", \"card\": \"DAL_366t3\", \"byWin\": 6, \"goldenAtLeast\": 2 }, "
            + "{ \"id\": \"affix-hoarder\", \"card\": \"DAL_366t4\", \"byWin\": 5, \"affixedAtLeast\": 6 } ] }, ";
        string head = "\"version\": 1, \"tripleMerge\": true, \"rerolls\": 1, " + LegendaryBlock + " ";
        RunDefinition plainDef = RunDefinition.Parse(fixture.Replace("\"version\": 1,", head));
        RunDefinition setDef = RunDefinition.Parse(fixture.Replace("\"version\": 1,", head + sets));
        RunDefinition def = RunDefinition.Parse(fixture.Replace("\"version\": 1,", head + challenges));
        RunEngine Engine(RunDefinition d) => new RunEngine(RunAdmission.Evaluate(d, Playable, Labelled, ClassCards, RunAffixCards.Engine), allowIncomplete: true);
        RunEngine plain = Engine(plainDef), withSets = Engine(setDef), engine = Engine(def);
        Check(plainDef.Remix.Challenges == null && setDef.Remix.Challenges == null && def.Remix.Any, "challenges: off unless the definition asks");
        RunAffixRules rules = def.Affixes;

        // Relic sets (gone in remix 8.37): every treasure of an old set held, nothing changes, in the run or in the match.
        {
            RunState run = withSets.Start("MAGE", "HERO_08", 4), same = plain.Start("MAGE", "HERO_08", 4);
            foreach (RunState r in new[] { run, same }) r.Passives.AddRange(new[] { "CS2_171", "CS2_172", "CS2_179", "CS2_119", "CS2_118" });
            EncounterSpec spec = withSets.NextEncounter(run).ToSpec(setDef), plainSpec = plain.NextEncounter(same).ToSpec(plainDef);
            Check(withSets.RerollsLeft(run) == plain.RerollsLeft(same) && withSets.PlayerHealth(run) == plain.PlayerHealth(same)
                && spec.PlayerStartingHealth == plainSpec.PlayerStartingHealth && spec.PlayerOpeningDiscount == 0 && spec.PlayerGoldenBonus == 0
                && spec.PlayerHeroPowerDiscount == 0 && spec.PlayerExtraMana == 0 && !spec.PlayerDeathGuard && !spec.PlayerEchoAffixes,
                "relic sets (gone): a full set gives no reroll, Health or match bonus");
            withSets.ResolveFight(run, RunFightResult.Won);
            plain.ResolveFight(same, RunFightResult.Won);
            string Shown(RunState r) => r.Offer == null ? "" : r.Offer.Kind + ":" + string.Join("|", r.Offer.Options.Select(x => string.Join(",", x.Cards) + "/" + string.Join(",", x.Affixes ?? new List<string>())));
            bool sameOffers = true;
            while (run.Offer != null || same.Offer != null)
            {
                sameOffers &= Shown(run) == Shown(same);
                if (run.Offer == null || same.Offer == null) break;
                withSets.Skip(run);
                plain.Skip(same);
            }
            Check(sameOffers, "relic sets (gone): the offers after a win are the plain ones (no favor, no legendary offer)");
            RunState merging = withSets.Start("MAGE", "HERO_08", 3);
            merging.Passives.AddRange(new[] { "CS2_119", "CS2_118" });
            merging.Deck.RemoveAll(c => c == "CS2_120");
            merging.Deck.Add("CS2_120");
            merging.Offer = new RunOffer { Kind = RunRewardKind.CardPick, Options = { new RunOption { Cards = { "CS2_120" } } } };
            withSets.Choose(merging, 0);
            Check(merging.Deck.Count(c => c == "CS2_120") == 2 && !merging.Remix.Golden.ContainsKey("CS2_120"),
                "relic sets (gone): two copies stay two copies (no 2-copy merge)");
        }

        // The affix chance bonus adds to the roll's chance.
        RunDefinition low = AffixDefinition(Read("fixtures", "complete-run.json"), EveryCardBlock.Replace("\"chance\": 100", "\"chance\": 1"));
        var random = new Random(1);
        int plainRolls = Enumerable.Range(0, 50).Count(_ => low.Affixes.Roll(RunAffixCards.Engine, "CS2_120", null, new string[0], random) != null);
        int boosted = Enumerable.Range(0, 50).Count(_ => low.Affixes.Roll(RunAffixCards.Engine, "CS2_120", null, new string[0], random, chanceBonus: 99) != null);
        Check(plainRolls < 5 && boosted == 50, "affixes: a 1% chance with 99 points more always rolls (" + plainRolls + ", " + boosted + ")");

        // Challenges: offered first, three different ones, skippable; the first boss stays the preview's.
        Check(engine.Admission.CanShow("DAL_366t1") && !engine.Admission.CanShow("NOT_A_CARD"), "challenges: their cards are client cards");
        for (long seed = 0; seed < 6; seed++)
        {
            RunState start = engine.Start("MAGE", "HERO_08", seed);
            Check(start.Offer?.Kind == RunRewardKind.Challenge && start.Offer.Options.Count == 3 && engine.CanSkip(start)
                && start.Offer.Options.Select(o => o.Cards.Single()).Distinct().Count() == 3
                && start.Offer.Options.All(o => def.Remix.Challenges.ByCard(o.Cards[0]) != null && o.Affixes == null),
                "challenges: three different ones to pick from, skippable");
            Check(start.NextBoss == engine.PreviewFirstBoss(seed) && start.NextBoss == plain.Start("MAGE", "HERO_08", seed).NextBoss,
                "challenges: the first boss is the preview's");
            string card = start.Offer.Options[2].Cards[0];
            RunState skipped = start.Clone();
            engine.Choose(start, 2);
            Check(start.Remix.Challenge == def.Remix.Challenges.ByCard(card).Id && !start.Deck.Contains(card) && start.Offer == null, "challenges: the chosen one is kept");
            engine.Skip(skipped);
            Check(skipped.Remix.Challenge == null && skipped.Remix.IsEmpty, "challenges: skipping keeps none");
        }

        // Met: the next rewards start with the gift, three deck cards each with a legendary affix; the chosen one keeps it.
        RunState met = engine.Start("MAGE", "HERO_08", 2);
        engine.Skip(met);
        met.Remix.Challenge = "no-treasure";
        RunState failed = met.Clone();
        failed.Passives.Add("CS2_182");
        engine.ResolveFight(met, RunFightResult.Won);
        Check(met.Remix.ChallengeDone && met.Offer?.Kind == RunRewardKind.LegendaryGift && met.Offer.Options.Count == 3 && engine.CanSkip(met)
            && met.Offer.Options.Select(o => o.Cards.Single()).Distinct().Count() == 3
            && met.Offer.Options.All(o => met.Deck.Contains(o.Cards[0]) && !def.PassiveTreasures.Contains(o.Cards[0]) && o.Affixes.Count == 1
                && rules.TierOf(RunAffixCards.Engine.TypeOf(o.Cards[0]), o.Affixes[0]) == "legendary")
            && met.PendingRewards.SequenceEqual(def.Round(1).Rewards), "challenges: met, the gift comes first (" + met.Offer?.Kind + ")");
        string gifted = met.Offer.Options[1].Cards[0], affix = met.Offer.Options[1].Affixes[0];
        int deckSize = met.Deck.Count;
        engine.Choose(met, 1);
        Check(RunCopies.Of(met, gifted).Count(c => c.Affixes.Contains(affix)) == 1 && met.Deck.Count == deckSize && met.Offer?.Kind == def.Round(1).Rewards[0],
            "challenges: the gift's card takes its affix and the round's rewards follow");
        engine.ResolveFight(failed, RunFightResult.Won);
        Check(!failed.Remix.ChallengeDone && failed.Offer?.Kind != RunRewardKind.LegendaryGift, "challenges: not met, no gift and no penalty");
        while (met.Offer != null) engine.Choose(met, 0);
        engine.ResolveFight(met, RunFightResult.Won);
        Check(met.Offer?.Kind != RunRewardKind.LegendaryGift, "challenges: the gift comes once");

        // remix 8.5: "relic" without the shop: a relic offer (a passive treasure) follows the gift, then the round's rewards.
        // With the shop the run's gold is the extra instead, and no relic offer comes.
        {
            RunDefinition relicDef = RunDefinition.Parse(fixture.Replace("\"version\": 1,", head + challenges.Replace("\"list\"", "\"relic\": true, \"list\"")));
            RunEngine relicEngine = Engine(relicDef);
            RunState r = relicEngine.Start("MAGE", "HERO_08", 2);
            relicEngine.Skip(r);
            r.Remix.Challenge = "no-treasure";
            relicEngine.ResolveFight(r, RunFightResult.Won);
            Check(r.Offer?.Kind == RunRewardKind.LegendaryGift && r.PendingRewards.First() == RunRewardKind.PassiveTreasure
                && r.PendingRewards.Skip(1).SequenceEqual(relicDef.Round(1).Rewards), "challenges: with relic and no shop, a relic offer follows the gift");
            relicEngine.Choose(r, 0);
            Check(r.Offer?.Kind == RunRewardKind.PassiveTreasure, "challenges: the relic offer comes after the gift (" + r.Offer?.Kind + ")");
            string relic = r.Offer.Options[0].Cards[0];
            relicEngine.Choose(r, 0);
            Check(r.Passives.Contains(relic) && r.Offer?.Kind == relicDef.Round(1).Rewards[0], "challenges: the relic joins the run and the round's rewards follow");
            RunChallengeExtra extra = relicDef.Remix.Challenges.Extra(relicDef.Remix);
            var relicTexts = relicDef.Remix.Challenges.ById("lean-deck").Texts("legendary", extra);
            Check(extra.Relic && extra.Gold == 0 && relicTexts["enUS"].EndsWith("deck, then a relic.") && relicTexts["esES"].EndsWith("mazo, y después una reliquia."),
                "challenges: the card text names the relic");
            Check(!def.Remix.Challenges.Extra(def.Remix).Relic && def.Remix.Challenges.Extra(def.Remix).Gold == 0
                && def.Remix.Challenges.ById("lean-deck").Texts("legendary", def.Remix.Challenges.Extra(def.Remix))["enUS"].EndsWith("of your deck."),
                "challenges: without relic and shop, the gift alone");

            RunDefinition shopDef = RunDefinition.Parse(fixture.Replace("\"version\": 1,", head + challenges.Replace("\"list\"", "\"relic\": true, \"list\"")
                + "\"shop\": { }, "));
            RunEngine shopEngine = Engine(shopDef);
            RunState g = shopEngine.Start("MAGE", "HERO_08", 2);
            shopEngine.Skip(g);
            g.Remix.Challenge = "no-treasure";
            shopEngine.ResolveFight(g, RunFightResult.Won);
            RunChallengeExtra gold = shopDef.Remix.Challenges.Extra(shopDef.Remix);
            var goldTexts = shopDef.Remix.Challenges.ById("lean-deck").Texts("legendary", gold);
            Check(shopDef.Remix.Shop.Challenge == 30 && g.Offer?.Kind == RunRewardKind.LegendaryGift && g.PendingRewards.SequenceEqual(shopDef.Round(1).Rewards)
                && g.Remix.Balance(RunCurrency.Gold) == shopDef.Remix.Shop.GoldFor(1) + 30,
                "challenges: with the shop, a met challenge pays 30 of the run's gold and brings no relic offer (" + g.Remix.Balance(RunCurrency.Gold) + ")");
            Check(gold.Gold == 30 && !gold.Relic && goldTexts["enUS"].EndsWith("deck and 30 gold.") && goldTexts["esES"].EndsWith("mazo y 30 de oro."),
                "challenges: the card text names the gold");
        }

        // byWin: checked at every win up to its round; atWin: only at its own.
        RunState hoard = engine.Start("MAGE", "HERO_08", 5);
        engine.Skip(hoard);
        hoard.Remix.Challenge = "affix-hoarder";
        engine.ResolveFight(hoard, RunFightResult.Won);
        Check(!hoard.Remix.ChallengeDone, "challenges: affix-hoarder not met at the first win");
        while (hoard.Offer != null) engine.Choose(hoard, 0);
        foreach (string id in hoard.Deck.Distinct().Take(6)) SetAll(hoard, id, new[] { "taunt" });
        engine.ResolveFight(hoard, RunFightResult.Won);
        Check(hoard.Remix.ChallengeDone && hoard.Offer?.Kind == RunRewardKind.LegendaryGift, "challenges: affix-hoarder met at the second win");

        // affixTier: only cards holding an affix of that tier or higher count (with every offered card affixed, "cards with an
        // affix" is met by the draft alone).
        {
            RunDefinition tiered = RunDefinition.Parse(fixture.Replace("\"version\": 1,", head + challenges.Replace(
                "\"affixedAtLeast\": 6 }", "\"affixedAtLeast\": 3, \"affixTier\": \"rare\" }")));
            RunChallenge goal = tiered.Remix.Challenges.ById("affix-hoarder");
            RunEngine tieredEngine = Engine(tiered);
            RunState s = tieredEngine.Start("MAGE", "HERO_08", 5);
            tieredEngine.Skip(s);
            s.Remix.Challenge = "affix-hoarder";
            var minions = s.Deck.Distinct().Where(id => RunAffixCards.Engine.TypeOf(id) == "MINION").Take(6).ToList();
            Check(minions.Count >= 4, "challenges: the fixture deck has minions for affixTier");
            string common = tiered.Affixes.Pools["MINION"]["common"][0], rare = tiered.Affixes.Pools["MINION"]["rare"][0];
            foreach (string id in minions) SetAll(s, id, new[] { common });
            Check(!goal.Met(s, tiered.Affixes, RunAffixCards.Engine), "challenges: affixTier rare ignores common affixes");
            for (int i = 0; i < 3; i++) SetAll(s, minions[i], new[] { common, rare });
            Check(goal.Met(s, tiered.Affixes, RunAffixCards.Engine) && !goal.Met(s), "challenges: three cards with a rare affix meet it (and need the tiers)");
            Check(goal.Texts("legendary")["enUS"].Contains("3 cards with a rare or better affix") && goal.Texts("legendary")["esES"].Contains("afijo raro o mejor"),
                "challenges: the card text names the tier");
            Throws<System.IO.InvalidDataException>(() => RunDefinition.Parse(fixture.Replace("\"version\": 1,", head + challenges.Replace(
                "\"affixedAtLeast\": 6 }", "\"affixedAtLeast\": 3, \"affixTier\": \"shiny\" }"))), "challenges: an unknown affixTier is refused");
        }
        RunState late = engine.Start("MAGE", "HERO_08", 5);
        engine.Skip(late);
        late.Remix.Challenge = "lean-deck";
        for (int win = 1; win <= 4; win++) { engine.ResolveFight(late, RunFightResult.Won); while (late.Offer != null) engine.Skip(late); }
        Check(!late.Remix.ChallengeDone, "challenges: lean-deck is checked at its own win only");
        engine.ResolveFight(late, RunFightResult.Won);
        Check(late.Remix.ChallengeDone == (late.Deck.Count <= 15), "challenges: lean-deck at the fifth win");
        var texts = def.Remix.Challenges.ById("lean-deck").Texts("legendary");
        Check(texts["enUS"].Contains("round 5") && texts["enUS"].Contains("15 or fewer") && texts["esES"].Contains("afijo legendario") && texts["esMX"] == texts["esES"],
            "challenges: the card text names the round, the goal and the gift");

        // The parser.
        void Rejects(string extra, string why) =>
            Throws<InvalidDataException>(() => RunDefinition.Parse(fixture.Replace("\"version\": 1,", extra)), why);
        Rejects("\"version\": 1, \"tripleMerge\": true, " + challenges, "challenges: without affixes");
        Rejects(head + challenges.Replace("\"atWin\": 5,", "\"atWin\": 8,"), "challenges: checked at the last win");
        Rejects(head + challenges.Replace("\"atWin\": 5,", "\"atWin\": 5, \"byWin\": 5,"), "challenges: atWin and byWin");
        Rejects(head + challenges.Replace("\"deckAtMost\": 15", "\"deckAtMost\": 15, \"passivesAtMost\": 1"), "challenges: two goals");
        Rejects(head + challenges.Replace("\"DAL_366t2\"", "\"DAL_366t1\""), "challenges: one card for two challenges");
        Rejects(head.Replace("\"tripleMerge\": true, ", "") + challenges, "challenges: golden-pair without tripleMerge");
        Rejects(head + challenges.Replace("\"list\"", "\"gift\": \"divine\", \"list\""), "challenges: a gift tier no pool has");
        Rejects(head + challenges.Replace("\"list\"", "\"offer\": 4, \"list\""), "challenges: more than three offered");
    }

    // remix.8.3's "bossDeckMatch" (RunEngine.BossDeck): the boss fights with as many cards as the player's run deck, never more
    // than its own; its core first, the rest from the run's seed, the same every time. Off: its whole deck.
    private static void BossDeckMatch()
    {
        string fixture = Read("fixtures", "complete-run.json");
        RunDefinition plainDef = RunDefinition.Parse(fixture);
        RunDefinition matchDef = RunDefinition.Parse(fixture.Replace("\"version\": 1,", "\"version\": 1, \"bossDeckMatch\": true,"));
        Check(!plainDef.Remix.BossDeckMatch && matchDef.Remix.BossDeckMatch && matchDef.Remix.Any, "boss deck match: parsed, and off without the key");
        RunEngine Engine(RunDefinition d) => new RunEngine(RunAdmission.Evaluate(d, Playable, Labelled, ClassCards, RunAffixCards.Engine), allowIncomplete: true);
        RunEngine plain = Engine(plainDef), match = Engine(matchDef);
        bool SubsetOf(IReadOnlyList<string> part, IReadOnlyList<string> whole) =>
            part.GroupBy(id => id).All(g => whole.Count(id => id == g.Key) >= g.Count());
        int trimmed = 0;
        for (long seed = 0; seed < 30; seed++)
        {
            RunState a = plain.Start("MAGE", "HERO_08", seed), b = match.Start("MAGE", "HERO_08", seed);
            // A small run deck, as a drafted start has in its first rounds (the fixture's start deck is a full one).
            // The fixture's bosses have small decks: two cards leave something to trim.
            if (b.Deck.Count > 2) b.Deck.RemoveRange(2, b.Deck.Count - 2);
            RunEncounter off = plain.NextEncounter(a), on = match.NextEncounter(b), again = match.NextEncounter(b);
            Check(off.BossDeck == null && off.ToSpec(plainDef).NpcDeck.SequenceEqual(off.Boss.Deck), "boss deck match: off, the boss plays its whole deck (seed " + seed + ")");
            if (on.Boss.Deck.Count <= b.Deck.Count) { Check(on.BossDeck == null, "boss deck match: a deck that fits is whole (seed " + seed + ")"); continue; }
            trimmed++;
            Check(on.BossDeck.Count == b.Deck.Count && SubsetOf(on.BossDeck, on.Boss.Deck) && on.BossDeck.SequenceEqual(again.BossDeck)
                && on.ToSpec(matchDef).NpcDeck.SequenceEqual(on.BossDeck),
                "boss deck match: " + on.BossDeck.Count + " of the boss's " + on.Boss.Deck.Count + " cards, its own, the same each time (seed " + seed + ")");
            // Late rounds match too (remix 8.74): with no floor, no round goes back to the whole deck.
            int won = b.BossesDefeated;
            b.BossesDefeated = 7;
            Check(match.BossDeck(b, on.Boss, null, null)?.Count == b.Deck.Count, "boss deck match: the last round matches the run deck (seed " + seed + ")");
            b.BossesDefeated = won;
            // Its core comes first: every copy of a core card stays.
            string coreCard = on.Boss.Deck.Last();
            var withCore = match.BossDeck(b, on.Boss, new[] { coreCard }, null);
            Check(withCore.Count(id => id == coreCard) == Math.Min(b.Deck.Count, on.Boss.Deck.Count(id => id == coreCard)),
                "boss deck match: the core card " + coreCard + " keeps every copy (seed " + seed + ")");
        }
        Check(trimmed > 0, "boss deck match: the fixture has bosses with more cards than the start deck (" + trimmed + " of 30)");

        // "bossDeckSize" (remix 8.90): at least the round's number, the player's when their deck holds more (remix 8.92); a round past
        // the list, the whole deck.
        RunDefinition floorDef = RunDefinition.Parse(fixture.Replace("\"version\": 1,", "\"version\": 1, \"bossDeckSize\": [3],"));
        RunEngine floored = Engine(floorDef);
        int checkedFloor = 0;
        for (long seed = 0; seed < 30; seed++)
        {
            RunState s = floored.Start("MAGE", "HERO_08", seed);
            if (s.Deck.Count > 2) s.Deck.RemoveRange(2, s.Deck.Count - 2);
            RunEncounter e = floored.NextEncounter(s);
            if (e.Boss.Deck.Count <= 3) continue;
            checkedFloor++;
            Check(e.BossDeck.Count == 3, "boss deck size: round 1 fights with 3 cards, not the player's 2 (seed " + seed + ")");
            var curve = floored.BossDeckCurve(e.Boss.Deck, 3);
            Check(Enumerable.Range(0, 3).All(t => e.BossDeck.Count(card => floored.BossCostTier(card) == t) == curve[t]), "boss deck size: the 3 cards keep the deck's curve (seed " + seed + ")");
            foreach (int held in new[] { 3, 4, 5, e.Boss.Deck.Count - 1, e.Boss.Deck.Count, e.Boss.Deck.Count + 5 })
            {
                s.Deck.Clear();
                s.Deck.AddRange(Enumerable.Repeat(e.Boss.Deck[0], held));
                int fights = (floored.BossDeck(s, e.Boss, null, null) ?? e.Boss.Deck).Count;
                Check(fights == Math.Min(e.Boss.Deck.Count, Math.Max(3, held)), "boss deck size: " + fights + " cards against a deck of " + held + " (seed " + seed + ")");
            }
            s.BossesDefeated = 1;
            Check(floored.BossDeck(s, e.Boss, null, null) == null, "boss deck size: a round past the list keeps the whole deck (seed " + seed + ")");
        }
        Check(checkedFloor > 0, "boss deck size: some boss has more than 3 cards (" + checkedFloor + ")");
    }

    // remix.8.3's "classShare" (RunRemixOptions.ClassShare): each card slot of a card offer is a class card with that chance and
    // a neutral one otherwise, decided from the offer's seeded Random, then drawn with the usual weights; a side with no card
    // left gives its turn to the other. Without the key every draw is the plain one.
    private static void ClassShareOffers()
    {
        IRunAffixCards cards = RunAffixCards.Engine;
        bool Mage(string id) => Find(id)?.Class == CardClass.MAGE;
        // Round 1 offers a card pick, and the frost bundle holds 12 Mage cards and 20 neutral ones (9 + 2 Mage cards the start
        // deck lacks, for the picks).
        const string round1 = "{ \"round\": 1, \"rewards\": [\"passiveTreasure\", \"loot\"] }", frost = "\"cards\": [\"CS2_024\", \"CS2_028\", \"EX1_289\"]";
        var mage = new[] { "CS2_024", "CS2_028", "EX1_289", "CS2_031", "CS2_033", "EX1_275", "EX1_287", "EX1_294", "EX1_295", "EX1_612", "EX1_594", "EX1_559" };
        var neutral = new[] { "CS2_168", "CS2_121", "CS2_189", "CS2_187", "CS2_200", "CS2_162", "CS2_213", "CS2_179", "EX1_015", "CS2_142",
            "EX1_582", "EX1_506", "CS2_186", "CS2_141", "CS2_122", "CS2_131", "CS2_150", "CS2_155", "CS2_196", "CS2_222" };
        Check(mage.All(Mage) && neutral.All(id => Find(id)?.Class == CardClass.NEUTRAL), "class share: the fixture's cards are Mage and neutral ones");
        string fixture = Read("fixtures", "complete-run.json");
        Check(fixture.Contains(round1) && fixture.Contains(frost), "class share: the fixture cases apply");
        fixture = fixture.Replace(round1, "{ \"round\": 1, \"rewards\": [\"passiveTreasure\", \"cardPick\", \"loot\"] }")
            .Replace(frost, "\"cards\": [" + string.Join(", ", mage.Concat(neutral).Select(id => "\"" + id + "\"")) + "]");
        RunDefinition Def(string value) => RunDefinition.Parse(value == null ? fixture : fixture.Replace("\"version\": 1,", "\"version\": 1, \"classShare\": " + value + ","));
        RunEngine Engine(RunDefinition d) => new RunEngine(RunAdmission.Evaluate(d, Playable, Labelled, ClassCards, cards), allowIncomplete: true);
        List<RunOffer> Offers(RunEngine engine, long seed)
        {
            RunState run = engine.Start("MAGE", "HERO_08", seed);
            engine.ResolveFight(run, RunFightResult.Won);
            var offers = new List<RunOffer>();
            while (run.Offer != null)
            {
                if (run.Offer.Kind != RunRewardKind.PassiveTreasure) offers.Add(run.Offer);
                engine.Skip(run);
            }
            return offers;
        }
        string Shown(List<RunOffer> offers) => string.Join(" / ", offers.Select(o => o.Kind + ":" + string.Join("|", o.Options.Select(x => string.Join(",", x.Cards)))));
        IEnumerable<string> Picked(List<RunOffer> offers) => offers.Where(o => o.Kind == RunRewardKind.CardPick).SelectMany(o => o.Options).SelectMany(o => o.Cards);
        // The frost bundle's cards (the only bundle with both sides).
        IEnumerable<string> Frost(List<RunOffer> offers) => offers.Where(o => o.Kind == RunRewardKind.Loot).SelectMany(o => o.Options)
            .Where(o => o.Title == "LOOTA_Mage_23").SelectMany(o => o.Cards);

        RunDefinition plainDef = Def(null), sharedDef = Def("0.66");
        Check(plainDef.Remix.ClassShare == null && !plainDef.Remix.Any && sharedDef.Remix.ClassShare == 0.66 && sharedDef.Remix.Any,
            "class share: parsed, and off without the key");
        RunEngine plain = Engine(plainDef), shared = Engine(sharedDef);

        // Without the key, the draws are the ones the run made before the share existed: the offers of 100 seeds, hashed with
        // the engine before the change (remix.8.2) and pinned here.
        var plainShown = new System.Text.StringBuilder();
        for (long seed = 0; seed < 100; seed++) plainShown.Append(Shown(Offers(plain, seed))).Append('\n');
        long fingerprint = RunRemixOptions.Hash(plainShown.ToString());
        Check(fingerprint == -4929479517031581384L, "class share: without the key, 100 seeds offer exactly what remix.8.2 offered (" + fingerprint + ")");
        string F(double value) => value.ToString("0.000", System.Globalization.CultureInfo.InvariantCulture);

        int plainPicks = 0, plainClass = 0, picks = 0, classPicks = 0, frostSlots = 0, frostClass = 0, plainFrost = 0, plainFrostClass = 0;
        for (long seed = 0; seed < 400; seed++)
        {
            var before = Offers(plain, seed);
            var after = Offers(shared, seed);
            plainPicks += Picked(before).Count(); plainClass += Picked(before).Count(Mage);
            picks += Picked(after).Count(); classPicks += Picked(after).Count(Mage);
            plainFrost += Frost(before).Count(); plainFrostClass += Frost(before).Count(Mage);
            frostSlots += Frost(after).Count(); frostClass += Frost(after).Count(Mage);
            Check(Picked(after).Distinct().Count() == 3 && !Picked(after).Any(id => plainDef.Classes[0].Deck.Contains(id)),
                "class share: a card pick still shows three different cards the deck lacks (seed " + seed + ")");
        }
        double plainShare = (double)plainClass / plainPicks, share = (double)classPicks / picks, frostShare = (double)frostClass / frostSlots;
        Console.WriteLine("class share: card picks " + F(plainShare) + " plain -> " + F(share) + " with 0.66 (" + classPicks + "/" + picks
            + "); frost bundle " + F((double)plainFrostClass / plainFrost) + " -> " + F(frostShare) + " (" + frostClass + "/" + frostSlots + ")");
        Check(picks == 1200 && Math.Abs(share - 0.66) < 0.05, "class share: about 0.66 of the card picks are class cards (" + F(share) + ")");
        Check(frostSlots > 300 && Math.Abs(frostShare - 0.66) < 0.07, "class share: about 0.66 of a mixed bundle's cards are class cards (" + F(frostShare) + ")");
        Check(plainShare < 0.5, "class share: the plain picks lean neutral in this fixture (" + F(plainShare) + "), so the share is what moves them");
        Check(Shown(Offers(shared, 7)) == Shown(Offers(shared, 7)), "class share: the same seed gives the same offers");

        // A side with nothing gives its turn to the other: all neutral still fills the Mage-only bundles, all class the picks.
        RunEngine neutralOnly = Engine(Def("0")), classOnly = Engine(Def("1"));
        bool neutralPicks = true, mageBundles = true, classOnlyPicks = true;
        for (long seed = 0; seed < 50; seed++)
        {
            var none = Offers(neutralOnly, seed);
            neutralPicks &= Picked(none).Count() == 3 && !Picked(none).Any(Mage);
            mageBundles &= none.Where(o => o.Kind == RunRewardKind.Loot).SelectMany(o => o.Options).All(o => o.Cards.Count == 3
                && (o.Title == "LOOTA_Mage_23" ? !o.Cards.Any(Mage) : o.Cards.All(Mage)));
            var all = Offers(classOnly, seed);
            classOnlyPicks &= Picked(all).Count() == 3 && Picked(all).All(Mage);
        }
        Check(neutralPicks, "class share 0: every card pick is neutral");
        Check(mageBundles, "class share 0: a bundle with no neutral card still shows its three class cards (the fallback)");
        Check(classOnlyPicks, "class share 1: every card pick is a class card");

        // The parser.
        foreach (string bad in new[] { "-0.1", "1.01", "\"0.66\"", "true", "[0.66]" })
            Throws<InvalidDataException>(() => Def(bad), "class share: " + bad + " is refused");
    }

    // remix 8.17's "classMix" (RunClassMix.cs; user: "siempre 2 cartas de tu clase y 1 neutral"): every three-card offer (card
    // pick, draft, loot pick, loot bundle) shows exactly 2 class cards and 1 neutral one, whatever classShare says; buckets,
    // pools and favor still choose the cards. A side with nothing left gives its slot to the other, and the run reports it.
    private static void ClassMixOffers()
    {
        bool Mage(string id) => Find(id)?.Class == CardClass.MAGE;
        // remix 8.19 (user: "1ª de clase, 2ª de clase, 3ª neutral"): the offer shows its class cards first, its neutral one third.
        bool InOrder(IReadOnlyList<string> offered) => offered.Count == 3 && Mage(offered[0]) && Mage(offered[1]) && !Mage(offered[2]);
        const string round1 = "{ \"round\": 1, \"rewards\": [\"passiveTreasure\", \"loot\"] }", round2 = "{ \"round\": 2, \"rewards\": [\"loot\"] }";
        const string frost = "\"cards\": [\"CS2_024\", \"CS2_028\", \"EX1_289\"]", fire = "\"cards\": [\"CS2_029\", \"CS2_032\"]";
        // The frost bundle: 12 Mage cards and 20 neutral ones; the fire bundle: its two Mage cards and two neutral ones. The
        // arcane and friends bundles stay Mage only.
        var mage = new[] { "CS2_024", "CS2_028", "EX1_289", "CS2_031", "CS2_033", "EX1_275", "EX1_287", "EX1_294", "EX1_295", "EX1_612", "EX1_594", "EX1_559" };
        var neutral = new[] { "CS2_168", "CS2_121", "CS2_189", "CS2_187", "CS2_200", "CS2_162", "CS2_213", "CS2_179", "EX1_015", "CS2_142",
            "EX1_582", "EX1_506", "CS2_186", "CS2_141", "CS2_122", "CS2_131", "CS2_150", "CS2_155", "CS2_196", "CS2_222" };
        string fixture = Read("fixtures", "complete-run.json");
        Check(fixture.Contains(round1) && fixture.Contains(round2) && fixture.Contains(frost) && fixture.Contains(fire), "class mix: the fixture cases apply");
        fixture = fixture.Replace(round1, "{ \"round\": 1, \"rewards\": [\"passiveTreasure\", \"cardPick\", \"loot\"] }")
            .Replace(round2, "{ \"round\": 2, \"rewards\": [\"lootPick\", \"lootPick\", \"lootPick\"] }")
            .Replace(frost, "\"cards\": [" + string.Join(", ", mage.Concat(neutral).Select(id => "\"" + id + "\"")) + "]")
            .Replace(fire, "\"cards\": [\"CS2_029\", \"CS2_032\", \"CS2_179\", \"EX1_015\"]");
        RunDefinition Def(string mix, string share = null) => RunDefinition.Parse(fixture.Replace("\"version\": 1,", "\"version\": 1, "
            + (share == null ? "" : "\"classShare\": " + share + ", ") + (mix == null ? "" : "\"classMix\": " + mix + ",")));
        var reports = new List<string>();
        RunEngine Engine(RunDefinition d) => new RunEngine(RunAdmission.Evaluate(d, Playable, Labelled, ClassCards, RunAffixCards.Engine),
            allowIncomplete: true, report: reports.Add);
        List<RunOffer> Offers(RunEngine engine, long seed)
        {
            RunState run = engine.Start("MAGE", "HERO_08", seed);
            var offers = new List<RunOffer>();
            for (int fight = 0; fight < 2; fight++)
            {
                engine.ResolveFight(run, RunFightResult.Won);
                while (run.Offer != null)
                {
                    if (run.Offer.Kind != RunRewardKind.PassiveTreasure) offers.Add(run.Offer);
                    engine.Skip(run);
                }
            }
            return offers;
        }

        const string twoOne = "{ \"class\": 2, \"neutral\": 1 }";
        RunDefinition mixed = Def(twoOne, "0.66");
        Check(mixed.Remix.ClassMix != null && mixed.Remix.ClassMix.Class == 2 && mixed.Remix.ClassMix.Neutral == 1 && mixed.Remix.Any
            && Def(null).Remix.ClassMix == null, "class mix: parsed, and off without the key");
        foreach (string bad in new[] { "{ \"class\": 3, \"neutral\": 1 }", "{ \"class\": -1, \"neutral\": 4 }", "{ \"class\": 2, \"neutrals\": 1 }", "2" })
            Throws<InvalidDataException>(() => Def(bad), "class mix: " + bad + " is refused");

        RunEngine mixEngine = Engine(mixed);
        int picks = 0, lootPicks = 0, frostBundles = 0, mageOnly = 0;
        for (long seed = 0; seed < 200; seed++)
        {
            reports.Clear();
            var offers = Offers(mixEngine, seed);
            foreach (RunOffer offer in offers.Where(o => o.Kind == RunRewardKind.CardPick))
            {
                var cards = offer.Options.SelectMany(o => o.Cards).ToList();
                Check(InOrder(cards) && cards.Distinct().Count() == 3 && !cards.Any(id => mixed.Classes[0].Deck.Contains(id)),
                    "class mix: a card pick is 2 Mage cards then 1 neutral, in that order, that the deck lacks (seed " + seed + ": " + string.Join(",", cards) + ")");
                picks++;
            }
            foreach (RunOffer offer in offers.Where(o => o.Kind == RunRewardKind.LootPick))
            {
                var cards = offer.Options.SelectMany(o => o.Cards).ToList();
                Check(InOrder(cards) && cards.Distinct().Count() == 3,
                    "class mix: a loot pick is 2 Mage cards then 1 neutral, in that order (seed " + seed + ": " + string.Join(",", cards) + ")");
                lootPicks++;
            }
            foreach (RunOption bundle in offers.Where(o => o.Kind == RunRewardKind.Loot).SelectMany(o => o.Options))
            {
                if (bundle.Title == "LOOTA_Mage_23" || bundle.Title == "LOOTA_Mage_24")
                {
                    Check(InOrder(bundle.Cards), "class mix: a mixed bundle is 2 Mage cards then 1 neutral, in that order (seed "
                        + seed + ": " + string.Join(",", bundle.Cards) + ")");
                    frostBundles++;
                }
                else
                {
                    // A Mage-only bundle has no neutral card: its slot takes a class card, reported.
                    Check(bundle.Cards.Count == 3 && bundle.Cards.All(Mage), "class mix: a Mage-only bundle still shows three cards");
                    Check(reports.Any(r => r.StartsWith("RUN_CLASS_MIX Loot mage-", StringComparison.Ordinal) && r.Contains("no neutral card left")),
                        "class mix: the Mage-only bundle's missing neutral is reported (seed " + seed + ")");
                    mageOnly++;
                }
            }
        }
        Check(picks >= 200 && lootPicks >= 600 && frostBundles > 50 && mageOnly > 50,
            "class mix: the cases were seen (" + picks + " picks, " + lootPicks + " loot picks, " + frostBundles + " mixed bundles, " + mageOnly + " Mage-only)");
        Check(string.Join("/", Offers(mixEngine, 7).Select(o => string.Join(",", o.Options.SelectMany(x => x.Cards))))
            == string.Join("/", Offers(mixEngine, 7).Select(o => string.Join(",", o.Options.SelectMany(x => x.Cards)))), "class mix: the same seed gives the same offers");

        // A pool with too few class cards: the class slots fall back to neutral ones, reported. The card pick pool is the
        // class's cards and the neutral ones the deck lacks; a deck holding every Mage card but one leaves one class card.
        RunDefinition few = Def(twoOne);
        var pickPool = RunAdmission.Evaluate(few, Playable, Labelled, ClassCards, RunAffixCards.Engine).PickPool("MAGE");
        var fewMage = pickPool.Where(Mage).ToList();
        Check(fewMage.Count > 1, "class mix: the Mage pick pool has class cards (" + fewMage.Count + ")");
        RunEngine fewEngine = Engine(few);
        reports.Clear();
        RunState state = fewEngine.Start("MAGE", "HERO_08", 3);
        state.Deck.AddRange(fewMage.Where(id => !state.Deck.Contains(id)).Skip(1).ToList());
        fewEngine.ResolveFight(state, RunFightResult.Won);
        while (state.Offer != null && state.Offer.Kind != RunRewardKind.CardPick) fewEngine.Skip(state);
        var shown = state.Offer?.Options.SelectMany(o => o.Cards).ToList() ?? new List<string>();
        Check(shown.Count == 3 && Mage(shown[0]) && !Mage(shown[1]) && !Mage(shown[2]), "class mix: one class card left, the pick shows it first and two neutral ones (" + string.Join(",", shown) + ")");
        Check(reports.Any(r => r.StartsWith("RUN_CLASS_MIX CardPick", StringComparison.Ordinal) && r.Contains("no class card left")),
            "class mix: the missing class card is reported (" + string.Join(" | ", reports) + ")");
    }

    // remix 8.7: random events between fights (plugin/Runs/RunEvents.cs, RunEngineEvents.cs), on the store.
    // remix 8.15, the user's rule: two copies of a card never hold the same affix (nor one copy twice). The card and what it
    // holds twice, or null.
    private static string Shared(RunState s, ICollection<string> copied = null)
    {
        foreach (string card in s.Deck.Distinct())
        {
            if (copied != null && copied.Contains(card)) continue;
            var copies = RunCopies.Of(s, card);
            var twice = copies.SelectMany(c => c.Affixes).GroupBy(a => a).FirstOrDefault(g => g.Count() > 1);
            if (twice != null) return card + " holds " + twice.Key + " twice (" + string.Join(" / ", copies.Select(c => string.Join(",", c.Affixes))) + ")";
        }
        return null;
    }

    // The no-repeat rule (RunCopies.Taken) where an affix joins a copy: an offer's new copy, a bundle with the card twice, a
    // gift, RunCopies.Add and RunAffixRules.Roll.
    private static void NoRepeat(RunEngine engine, RunDefinition definition)
    {
        const string croc = "CS2_120";
        RunState run = engine.Start("MAGE", "HERO_08", 2);
        engine.ResolveFight(run, RunFightResult.Won);
        void Win(RunOption option)
        {
            run.Offer = new RunOffer { Kind = RunRewardKind.CardPick, Options = { option } };
            engine.Choose(run, 0);
        }
        List<string> Copy(int i) => RunCopies.Of(run, croc)[i].Affixes;
        Win(new RunOption { Cards = { croc }, Affixes = new List<string> { "taunt" } });
        Win(new RunOption { Cards = { croc, croc }, Affixes = new List<string> { "rush", "rush" } });
        Check(RunCopies.Of(run, croc).Count == 3 && Copy(0).SequenceEqual(new[] { "taunt" }) && Copy(1).SequenceEqual(new[] { "rush" }) && Copy(2).Count == 0,
            "affix no-repeat: a bundle with the card twice gives the affix to one new copy only");
        Win(new RunOption { Cards = { croc }, Affixes = new List<string> { "taunt" } });
        Check(RunCopies.Of(run, croc).Count == 4 && Copy(3).Count == 0, "affix no-repeat: a card won with an affix a copy holds joins plain");
        Check(!engine.GiveAffix(run, croc, -1, "taunt") && !engine.GiveAffix(run, croc, 2, "rush") && engine.GiveAffix(run, croc, 2, "lifesteal"),
            "affix no-repeat: a gift never gives an affix a copy holds");
        int added = RunCopies.Add(run, croc, new[] { "windfury", "windfury", "taunt" });
        Check(Copy(added).SequenceEqual(new[] { "windfury" }), "affix no-repeat: RunCopies.Add keeps an affix once and drops one a copy holds");
        Check(Shared(run) == null, "affix no-repeat: no copy shares an affix (" + Shared(run) + ")");

        // Roll: an affix a copy holds is out of the card's pool.
        RunAffixRules rules = definition.Affixes;
        string tier = rules.TierOf("MINION", "divine-shield");
        var pool = rules.Pools["MINION"][tier];
        var taken = RunCopies.Taken(run, croc);
        taken.UnionWith(pool.Where(a => a != "divine-shield"));
        Check(Enumerable.Range(0, 20).All(i => rules.Roll(RunAffixCards.Engine, croc, null, null, new Random(i), 1, tier, force: true, taken: taken) == "divine-shield"),
            "affix no-repeat: a roll draws only what no copy holds");
        taken.Add("divine-shield");
        Check(rules.Roll(RunAffixCards.Engine, croc, null, null, new Random(1), 1, tier, force: true, taken: taken) == null,
            "affix no-repeat: with the tier's affixes all held, the roll gives none");
    }

    // The no-repeat rule over random runs through every source of affixes: draft, loot, card picks, the shop (cards, the
    // affix that buys a copy), events, the lab, and the triple merge. Checked after every step. remix 8.43: a duplicate (the lab's,
    // the mirror's) copies its copy's affixes on purpose, so a card once duplicated is left out of the check.
    private static void NoRepeatEverywhere()
    {
        string fixture = Read("fixtures", "complete-run.json");
        string head = "\"version\": 1, \"rerollsPerOffer\": 1, \"tripleMerge\": true, " + LegendaryBlock + " " + ShopBlock + " " + LabBlock + " "
            + "\"events\": { \"chance\": 50 }, ";
        RunDefinition definition = RunDefinition.Parse(WithLabRounds(WithShopRounds(fixture)).Replace("\"version\": 1,", head));
        var engine = new RunEngine(RunAdmission.Evaluate(definition, Playable, Labelled, ClassCards, RunAffixCards.Engine), allowIncomplete: true);
        var bought = new HashSet<string>();
        var copied = new HashSet<string>();
        int merged = 0, rolled = 0;
        string problem = null;
        for (long seed = 0; seed < 40 && problem == null; seed++)
        {
            var random = new Random((int)seed);
            RunState run = engine.Start("MAGE", "HERO_08", seed);
            copied.Clear();
            for (int step = 0; step < 400 && run.Status == RunStatus.Active && problem == null; step++)
            {
                if (run.Offer == null) engine.ResolveFight(run, RunFightResult.Won);
                else if (engine.ShopOpen(run))
                {
                    run.Remix.Earn(RunCurrency.Gold, 40);
                    run.Remix.Earn(RunCurrency.Gold, 30);
                    for (int buy = 0; buy < 8 && engine.ShopOpen(run) && problem == null; buy++)
                    {
                        var tabs = engine.ShopTabs(run);
                        if (tabs.Count == 0) break;
                        engine.ShopShow(run, tabs[random.Next(tabs.Count)]);
                        var page = engine.ShopPage(run);
                        if (page.Count == 0) continue;
                        int at = random.Next(page.Count);
                        if (!engine.CanAfford(run, at)) continue;
                        string what = page[at].Tab + (page[at].Choice != null ? ":" + page[at].Choice : "");
                        if (page[at].Tab == RunShopTab.Duplicate || page[at].Choice == RunEventChoices.Duplicate) copied.Add(page[at].Card);
                        try { engine.Buy(run, at); bought.Add(what); }
                        catch (InvalidOperationException) { }
                        if (Shared(run, copied) is string shared) problem = "after " + what + ": " + shared;
                    }
                    if (engine.ShopOpen(run)) engine.Skip(run);
                }
                else if (run.Offer.Options.Count == 0) { if (engine.CanSkip(run)) engine.Skip(run); else break; }
                else
                {
                    foreach (RunOption option in run.Offer.Options.Where(o => o.Affixes != null))
                        for (int i = 0; i < option.Cards.Count && i < option.Affixes.Count; i++)
                        {
                            string affix = option.Affixes[i], card = option.Cards[i];
                            if (affix == null) continue;
                            rolled++;
                            bool held = RunCopies.Taken(run, card).Contains(affix);
                            bool twice = option.Cards.Where((c, j) => j != i && c == card && j < option.Affixes.Count && option.Affixes[j] == affix).Any();
                            if (held || twice) problem = run.Offer.Kind + " offers " + affix + " for " + card + (held ? ", which a copy holds" : " twice");
                        }
                    engine.Choose(run, random.Next(run.Offer.Options.Count));
                    if (problem == null && Shared(run, copied) is string shared) problem = "after a choice: " + shared;
                }
                if (run.Remix.Golden.Count > 0) merged++;
            }
        }
        Check(problem == null, "affix no-repeat: no source puts an affix on two copies of a card (" + problem + ")");
        Check(rolled > 0 && merged > 0 && bought.Contains("Affixes") && bought.Contains("Cards") && bought.Contains("Duplicate") && bought.Any(b => b.StartsWith("Event")),
            "affix no-repeat: the random runs went through offers (" + rolled + "), merges (" + merged + ") and " + string.Join(", ", bought.OrderBy(b => b)));
    }

    private static void RunEvents()
    {
        string fixture = Read("fixtures", "complete-run.json");
        string head = "\"version\": 1, \"rerollsPerOffer\": 1, \"tripleMerge\": true, " + LegendaryBlock + " " + ShopBlock + " ";
        RunDefinition Def(string events) => RunDefinition.Parse(WithShopRounds(fixture).Replace("\"version\": 1,", head + events));
        RunEngine Engine(RunDefinition d) => new RunEngine(RunAdmission.Evaluate(d, Playable, Labelled, ClassCards, RunAffixCards.Engine), allowIncomplete: true);
        Throws<InvalidDataException>(() => Def("\"events\": { \"list\": [\"sage\"] }, "), "events: an unknown event is refused");
        Throws<InvalidDataException>(() => Def("\"events\": { \"chance\": 101 }, "), "events: a chance over 100 is refused");
        RunDefinition all = Def("\"events\": { }, ");
        Check(all.Remix.Events.Chance == 33 && all.Remix.Events.List.Count == 9 && all.Remix.Events.InnHealth == 5 && all.Remix.Events.Curse == "LOE_007t",
            "events: the block parses with its defaults (1 in 3, nine events)");

        // To the round's event: the fight won, the rewards before it taken (first option).
        RunState ToEvent(RunEngine e, long seed, Action<RunState> before = null)
        {
            RunState state = e.Start("MAGE", "HERO_08", seed);
            while (state.Offer != null) e.Choose(state, 0);
            before?.Invoke(state);
            e.ResolveFight(state, RunFightResult.Won);
            while (state.Offer != null && state.Offer.Kind != RunRewardKind.Shop) e.Choose(state, 0);
            return state;
        }
        RunEngine Only(string id, string extra = "") => Engine(Def("\"events\": { \"chance\": 100, \"list\": [\"" + id + "\"]" + extra + " }, "));

        // The chance: never at 0, always at 100 (before the shop), and a run without one draws the same bosses.
        var none = Engine(Def("\"events\": { \"chance\": 0 }, "));
        var plain = Engine(RunDefinition.Parse(WithShopRounds(fixture).Replace("\"version\": 1,", head)));
        for (long seed = 0; seed < 4; seed++)
        {
            RunState a = ToEvent(none, seed), b = ToEvent(plain, seed);
            Check(!none.EventOpen(a) && none.ShopOpen(a) && a.NextBoss == b.NextBoss && a.Step == b.Step, "events: at chance 0 no event, and the run draws as without events");
        }
        int seen = 0;
        var common = Engine(all);
        for (long seed = 0; seed < 30; seed++) if (common.EventOpen(ToEvent(common, seed))) seen++;
        Check(seen > 3 && seen < 20, "events: about 1 in 3 wins brings an event (" + seen + " of 30)");

        // The innkeeper: a free affix on a deck card, or max Health.
        RunEngine inn = Only("innkeeper");
        RunState run = ToEvent(inn, 1);
        RunShopState shop = run.Remix.Shop;
        Check(inn.EventOpen(run) && shop.Event == "innkeeper" && shop.EventCard == "CS2_117" && shop.Tab == RunShopTab.Event && inn.ShopTabs(run).SequenceEqual(new[] { RunShopTab.Event })
            && run.PendingRewards.First() == RunRewardKind.Shop && inn.RerollsLeft(run) == 0 && run.Remix.Events.SequenceEqual(new[] { "innkeeper" }),
            "events: the innkeeper comes before the shop, as a visit with its own tab and no reroll");
        var page = inn.ShopPage(run);
        Check(page.Count == 3 && page.Take(2).All(e => e.Choice == RunEventChoices.Affix && run.Deck.Contains(e.Card) && e.Item.Affix != null)
            && page[2].Choice == RunEventChoices.Health && page[2].Amount == 5 && page[2].Card == "CS2_117" && run.Offer.Options[0].Affixes.Single() == page[0].Item.Affix,
            "events: two deck cards each with a free affix (shown on the card), and +5 max Health on the innkeeper's card");
        int health = inn.PlayerHealth(run);
        inn.Buy(run, 2);
        Check(run.Remix.Health == 5 && inn.PlayerHealth(run) == health + 5 && inn.ShopOpen(run) && !inn.EventOpen(run) && run.Remix.Shop.Event == null,
            "events: max Health joins the run and the event gives way to the shop");
        Check(run.Clone().Remix.Health == 5 && run.Clone().Remix.Events.Count == 1, "events: the run's Health and the events seen are cloned");
        run = ToEvent(inn, 1);
        string card = inn.ShopPage(run)[0].Card, affix = inn.ShopPage(run)[0].Item.Affix;
        inn.Buy(run, 0);
        Check(RunCopies.Of(run, card).Count(c => c.Affixes.Contains(affix)) == 1, "events: the free affix joins one copy of its card");

        // A beaten boss: two of its cards with an affix, or a relic; its own hero shows.
        // (The fixture's boss decks hold only CS2_172, one of its passive treasures, which no event offers as a card.)
        RunEngine boss = Engine(RunDefinition.Parse(WithShopRounds(fixture).Replace("\"version\": 1,", head + "\"events\": { \"chance\": 100, \"list\": [\"boss\"] }, ")
            .Replace("\"deck\": [{ \"id\": \"CS2_172\", \"count\": ", "\"deck\": [{ \"id\": \"CS2_189\", \"count\": 1 }, { \"id\": \"CS2_168\", \"count\": 1 }, { \"id\": \"CS2_172\", \"count\": ")));
        run = ToEvent(boss, 2);
        page = boss.ShopPage(run);
        RunBoss beaten = boss.Definition.Boss(run.Defeated.Single());
        Check(run.Remix.Shop.EventCard == beaten.Hero && page.Count(e => e.Choice == RunEventChoices.Card && beaten.Deck.Contains(e.Card)) >= 1
            && page.Count(e => e.Choice == RunEventChoices.Relic && !run.Passives.Contains(e.Card)) == 1, "events: a beaten boss offers its cards and a relic");
        int at = page.FindIndex(e => e.Choice == RunEventChoices.Card);
        RunShopEntry bossCard = page[at];
        boss.Buy(run, at);
        Check(run.Deck.Contains(bossCard.Card) && RunCopies.Of(run, bossCard.Card).Any(c => bossCard.Item.Affixes.All(c.Affixes.Contains)), "events: the boss's card joins the deck as a new copy with its affix");

        // The devil: a relic for max Health, or the relic and a cursed card.
        RunEngine devil = Only("devil");
        run = ToEvent(devil, 3);
        page = devil.ShopPage(run);
        Check(page.Count == 2 && page[0].Card == page[1].Card && page[0].Amount == -8 && page[1].Item.Target == "LOE_007t", "events: the devil's relic for 8 max Health or a curse");
        devil.Buy(run, 1);
        Check(run.Passives.Contains(page[1].Card) && run.Deck.Contains("LOE_007t") && run.Remix.Health == 0, "events: the cursed bargain adds the relic and the curse");
        run = ToEvent(devil, 3);
        devil.Buy(run, 0);
        Check(run.Remix.Health == -8, "events: the other bargain costs max Health");

        // The gambler: a bet of the run's gold, its outcome drawn when he shows up.
        RunEngine gambler = Only("gambler");
        var outcomes = new HashSet<string>();
        for (long seed = 0; seed < 12; seed++)
        {
            run = ToEvent(gambler, seed);
            if (!gambler.EventOpen(run)) continue;
            RunShopEntry bet = gambler.ShopPage(run)[0];
            int gold = gambler.Balance(run), golden = run.Remix.Golden.Values.Sum();
            gambler.Buy(run, 0);
            outcomes.Add(bet.Item.Target);
            Check(bet.Price == 10 && gambler.Balance(run) == gold - 10 + (bet.Item.Target == RunEventChoices.Double ? 20 : 0)
                && (bet.Item.Target != RunEventChoices.Golden || run.Remix.Golden.Values.Sum() == golden + 1), "events: a bet pays as its outcome says (" + bet.Item.Target + ")");
        }
        Check(outcomes.Count >= 2, "events: bets come out different ways (" + string.Join(", ", outcomes) + ")");

        // The alchemist needs a higher rarity of the same cost: the fixture's pool is all commons, so he never comes.
        RunEngine alchemist = Only("alchemist");
        run = ToEvent(alchemist, 1);
        Check(!alchemist.EventOpen(run) && alchemist.ShopOpen(run), "events: an event that cannot happen gives way to the shop");

        // The smith: an affix one tier up, or one more of a number.
        RunEngine smith = Only("smith");
        string minion = null;
        run = ToEvent(smith, 4, r =>
        {
            var minions = smith.Admission.Removable(r.Deck).Where(c => Find(c).Type == CardType.MINION).Distinct().ToList();
            minion = minions[0];
            SetOne(r, minion, new[] { "taunt" });
            SetOne(r, minions[1], new[] { "rush" });
        });
        page = smith.ShopPage(run);
        at = page.FindIndex(e => e.Card == minion);
        Check(smith.EventOpen(run) && at >= 0 && page[at].Choice == RunEventChoices.Upgrade && page[at].Item.Affix == "taunt"
            && smith.Definition.Affixes.TierOf("MINION", page[at].Item.Target) == "rare", "events: the smith offers a rare affix for a common one");
        string better = page[at].Item.Target;
        smith.Buy(run, at);
        Check(RunCopies.Of(run, minion).Count(c => c.Affixes.SequenceEqual(new[] { better })) == 1, "events: the upgrade replaces the affix on one copy");

        // The thief: walking away loses the card; the ransom keeps it.
        RunEngine thief = Only("thief");
        run = ToEvent(thief, 5);
        string stolen = run.Remix.Shop.EventTarget;
        int copies = run.Deck.Count(c => c == stolen);
        Check(thief.EventOpen(run) && stolen != null && thief.ShopPage(run).Any(e => e.Choice == RunEventChoices.Ransom && e.Price == 10 && e.Card == stolen)
            && thief.ShopPage(run).Any(e => e.Choice == RunEventChoices.Swap && e.Item.Target == stolen), "events: the thief's ransom and his loot");
        thief.Skip(run);
        Check(run.Deck.Count(c => c == stolen) == copies - 1 && thief.ShopOpen(run) && !thief.EventOpen(run), "events: letting him go loses one copy, then the shop");
        run = ToEvent(thief, 5);
        int purse = thief.Balance(run);
        thief.Buy(run, thief.ShopPage(run).FindIndex(e => e.Choice == RunEventChoices.Ransom));
        Check(run.Deck.Count(c => c == stolen) == copies && thief.Balance(run) == purse - 10, "events: the ransom keeps the card");

        // The mirror: any deck card copied, once. remix 8.43: the copy carries its copy's affixes, one option per different copy.
        RunEngine mirror = Only("mirror");
        run = ToEvent(mirror, 6, r => SetOne(r, mirror.Admission.Removable(r.Deck)[0], new[] { "taunt" }));
        string copied = mirror.Admission.Removable(run.Deck)[0];
        var mirrored = mirror.ShopEntries(run, RunShopTab.Event).Where(e => e.Card == copied).ToList();
        Check(mirrored.Count == RunCopies.Kinds(run, new[] { copied }).Count && mirrored.Any(e => RunEngine.EntryAffixes(run, e).SequenceEqual(new[] { "taunt" })),
            "events: the mirror shows each different copy once, with what its copy will carry");
        at = mirror.ShopEntries(run, RunShopTab.Event).FindIndex(e => e.Card == copied && RunEngine.EntryAffixes(run, e).Count > 0);
        mirror.ShopShow(run, RunShopTab.Event, at / RunShopPages.Size(RunShopTab.Event));
        copies = run.Deck.Count(c => c == copied);
        mirror.Buy(run, at % RunShopPages.Size(RunShopTab.Event));
        Check((run.Deck.Count(c => c == copied) == copies + 1 && RunCopies.Of(run, copied).Count(c => c.Affixes.Contains("taunt")) == 2 || run.Remix.Golden.ContainsKey(copied)) && !mirror.EventOpen(run),
            "events: the mirror copies a card with its copy's affix, once");

        // The fountain: any cards, each for 3 max Health, until you leave or reach the floor.
        RunEngine fountain = Only("fountain");
        run = ToEvent(fountain, 7);
        int deck = run.Deck.Count;
        fountain.Buy(run, 0);
        fountain.Buy(run, 0);
        Check(run.Deck.Count == deck - 2 && run.Remix.Health == -6 && fountain.EventOpen(run), "events: the fountain takes cards for max Health and stays open");
        fountain.Skip(run);
        Check(!fountain.EventOpen(run) && fountain.ShopOpen(run) && run.Deck.Count == deck - 2, "events: leaving the fountain keeps what it took, then the shop");
        Check(fountain.ShopEntries(ToEvent(Only("fountain", ", \"minHealth\": 100"), 7), RunShopTab.Event).Count == 0, "events: no choice takes max Health below the floor");
    }

    // remix 8.6: the lab (plugin/Runs/RunLab.cs, RunEngineLab.cs), on the shop's store, paid in the run's gold (12/12: the run
    // has no dust, so the lab needs the shop's block).
    internal const string LabBlock = "\"lab\": {},";

    internal static string WithLabRounds(string json) => System.Text.RegularExpressions.Regex.Replace(json,
        "(\"rewards\": \\[)([^\\]]+)\\]", m => m.Groups[1].Value + m.Groups[2].Value + ", \"lab\"]");

    private static void RunLab()
    {
        string fixture = Read("fixtures", "complete-run.json");
        Throws<InvalidDataException>(() => RunDefinition.Parse(WithLabRounds(fixture)), "lab: a round that opens the lab needs the \"lab\" block");
        string head = "\"version\": 1, \"rerollsPerOffer\": 1, \"tripleMerge\": true, " + LegendaryBlock + " ";
        Throws<InvalidDataException>(() => RunDefinition.Parse(WithLabRounds(fixture).Replace("\"version\": 1,", head + LabBlock)),
            "lab: the block needs the shop's (the lab is paid in the run's gold)");
        string json = WithLabRounds(fixture).Replace("\"version\": 1,", head + ShopBlock + " " + LabBlock);
        Throws<InvalidDataException>(() => RunDefinition.Parse(json.Replace(LabBlock, "\"lab\": { \"dust\": { \"start\": 7, \"win\": 30, \"every\": 2 } },")),
            "lab: an older variant's dust block is refused (the run has no dust)");
        Throws<InvalidDataException>(() => RunDefinition.Parse(json.Replace(LabBlock, "\"lab\": { \"powder\": {} },")), "lab: an unknown key is refused");
        RunDefinition definition = RunDefinition.Parse(json);
        RunLabOptions lab = definition.Remix.Lab;
        Check(lab != null && lab.PerRarity == 3 && lab.Crafts == RunLabOptions.Unlimited && !lab.CraftsCapped && lab.Disenchants == 1
            && lab.CraftPrice("LEGENDARY") == 40 && lab.CraftPrice("FREE") == 5 && lab.DisenchantValue("EPIC", 2) == 8 && definition.Remix.Shop != null
            && definition.Rounds.Take(7).All(r => r.Rewards.Last() == RunRewardKind.Lab), "lab: the block parses with its gold defaults, and rounds 1-7 end with the lab");
        // remix 8.43: the tabs whose options are deck copies (a deck row picks them on the 8.14 screens).
        Check(new[] { RunShopTab.Remove, RunShopTab.Disenchant, RunShopTab.Duplicate, RunShopTab.Golden, RunShopTab.Innate, RunShopTab.Lighten, RunShopTab.CampRemove, RunShopTab.Purify }
                .All(t => RunShopTabs.PicksDeckCard(t, null)) && RunShopTabs.PicksDeckCard(RunShopTab.Event, "mirror") && RunShopTabs.PicksDeckCard(RunShopTab.Event, "fountain")
            && !RunShopTabs.PicksDeckCard(RunShopTab.Event, "thief") && !RunShopTabs.PicksDeckCard(RunShopTab.Cards, null) && !RunShopTabs.PicksDeckCard(RunShopTab.Craft, null)
            && !RunShopTabs.PicksDeckCard(RunShopTab.CampPower, null) && !RunShopTabs.PicksDeckCard(RunShopTab.Relics, null),
            "lab UI: the tabs that pick a deck copy: removals, disenchant, duplicate, the smithy's jobs, purification, the mirror and the fountain");
        // remix 8.43: crafts have no cap by default; a definition may still set one, and -1 says none.
        Check(RunDefinition.Parse(json.Replace(LabBlock, "\"lab\": { \"stock\": { \"crafts\": 1 } },")).Remix.Lab.Crafts == 1
            && RunDefinition.Parse(json.Replace(LabBlock, "\"lab\": { \"stock\": { \"crafts\": -1 } },")).Remix.Lab.Crafts == RunLabOptions.Unlimited,
            "lab: crafts per visit read from the block, -1 for no cap");
        Throws<InvalidDataException>(() => RunDefinition.Parse(json.Replace(LabBlock, "\"lab\": { \"stock\": { \"crafts\": -2 } },")), "lab: a craft cap below -1 is refused");
        Check(RunLabOptions.GoldForDust(25) == 13 && RunLabOptions.GoldForDust(80) == 40 && RunLabOptions.GoldForDust(1) == 1 && RunLabOptions.GoldForDust(0) == 0
            && RunLabOptions.Rarities.All(r => lab.CraftPrice(r) == RunLabOptions.GoldForDust(new Dictionary<string, int> { { "COMMON", 10 }, { "RARE", 20 }, { "EPIC", 40 }, { "LEGENDARY", 80 } }[r])),
            "lab: the gold prices are the old dust prices at 2 dust to 1 gold");
        var engine = new RunEngine(RunAdmission.Evaluate(definition, Playable, Labelled, ClassCards, RunAffixCards.Engine), allowIncomplete: true);
        RunState ToLab(RunEngine e, long seed)
        {
            RunState run = e.Start("MAGE", "HERO_08", seed);
            while (run.Offer != null) e.Choose(run, 0);
            e.ResolveFight(run, RunFightResult.Won);
            while (run.Offer != null && run.Offer.Kind != RunRewardKind.Shop) e.Choose(run, 0);
            return run;
        }
        string RarityOf(string id) => RunLabOptions.RarityKey(Find(id).Rarity.ToString());

        // remix 8.54 (the user): one free reroll per lab visit; remix 8.79 (the user): of every rarity, not the one on screen alone.
        int redrawn = 0;
        for (long seed = 0; seed < 4; seed++)
        {
            RunState run = ToLab(engine, seed);
            run.Remix.Earn(RunCurrency.Gold, 200);
            RunLabRarity rarity = engine.LabRarities(run).Last();
            engine.ShopShow(run, RunShopTab.Duplicate);
            Check(!engine.VisitRerolls(run) && engine.RerollsLeft(run) == 0, "lab reroll: nothing to draw again on a tab that lists the deck");
            engine.ShopShow(run, RunShopTab.Craft, rarity.Page);
            List<string> Cards(Func<string, bool> of) => run.Remix.Shop.Items.Where(i => of(RarityOf(i.Card))).Select(i => i.Card + ":" + string.Join(",", i.Affixes) + ":" + i.Price).ToList();
            string shown = RarityOf(engine.ShopPage(run)[0].Card);
            int gold = engine.Balance(run);
            var others = Cards(r => r != shown);
            var before = Cards(r => r == shown);
            Check(engine.VisitRerolls(run) && engine.RerollsLeft(run) == 1, "lab reroll: the visit has one");
            engine.Reroll(run);
            if (!Cards(r => r == shown).SequenceEqual(before)) redrawn++;
            Check(engine.ShopOpen(run) && run.Remix.Shop.Tab == RunShopTab.Craft && RarityOf(engine.ShopPage(run)[0].Card) == shown && engine.Balance(run) == gold
                && Cards(r => r != shown).Count == others.Count && Cards(r => r == shown).Count == before.Count
                && run.Remix.Shop.Items.Select(i => Array.IndexOf(RunLabOptions.Rarities, RarityOf(i.Card))).SequenceEqual(run.Remix.Shop.Items.Select(i => Array.IndexOf(RunLabOptions.Rarities, RarityOf(i.Card))).OrderBy(i => i)),
                "lab reroll: free, as many cards of every rarity, the " + shown + " ones still on screen");
            Check(engine.VisitRerolls(run) && engine.RerollsLeft(run) == 0, "lab reroll: spent");
            engine.ShopShow(run, RunShopTab.Craft, 0);
            Throws<InvalidOperationException>(() => engine.Reroll(run), "lab reroll: one per visit, on every rarity");
        }
        Check(redrawn > 0, "lab reroll: it shows other cards (" + redrawn + " of 4)");

        for (long seed = 0; seed < 6; seed++)
        {
            RunState started = engine.Start("MAGE", "HERO_08", seed);
            Check(started.Remix.Wallet.Keys.SequenceEqual(new[] { RunCurrency.Gold }) && started.Remix.Balance(RunCurrency.Gold) == 5,
                "lab: a run starts with the shop's gold and no other money");
            RunState run = ToLab(engine, seed);
            RunShopState shop = run.Remix.Shop;
            Check(engine.ShopOpen(run) && shop.Lab && shop.NoShop && run.PendingRewards.Count == 0 && engine.Balance(run) == 5 + 14
                && run.Remix.Wallet.Count == 1, "lab: it opens after the round's other rewards, as the store with the lab alone; the win paid gold only");
            Check(engine.ShopTabs(run).All(RunShopTabs.IsLab) && engine.ShopTabs(run).SequenceEqual(new[] { RunShopTab.Craft, RunShopTab.Disenchant, RunShopTab.Duplicate })
                && shop.Tab == RunShopTab.Craft, "lab: its three tabs, and none of the shop's");
            var crafts = shop.Items.Where(i => i.Tab == RunShopTab.Craft).ToList();
            var pool = engine.Admission.PickPool("MAGE");
            Check(crafts.Count == shop.Items.Count && crafts.All(c => pool.Contains(c.Card) && !run.Deck.Contains(c.Card) && c.Currency == RunCurrency.Gold
                    && c.Price == lab.CraftPrice(RarityOf(c.Card)) && c.Affixes.Count <= lab.CraftAffixes)
                && RunLabOptions.Rarities.All(r => crafts.Count(c => RarityOf(c.Card) == r) == Math.Min(3, pool.Count(id => RarityOf(id) == r && !run.Deck.Contains(id))))
                && crafts.Select(c => c.Card).Distinct().Count() == crafts.Count
                && crafts.Select(c => Array.IndexOf(RunLabOptions.Rarities, RarityOf(c.Card))).SequenceEqual(crafts.Select(c => Array.IndexOf(RunLabOptions.Rarities, RarityOf(c.Card))).OrderBy(i => i)),
                "lab: up to three cards of each rarity of the class's pool, each with up to CraftAffixes affixes, in rarity order, priced in gold by rarity");
            // remix lab UI: the rarity buttons read the craft tab by rarity; each jumps to the first page of its rarity.
            var rarities = engine.LabRarities(run);
            var craftEntries = engine.ShopEntries(run, RunShopTab.Craft);
            Check(rarities.Select(r => r.Rarity).SequenceEqual(RunLabOptions.Rarities.Where(r => craftEntries.Any(e => RarityOf(e.Card) == r)))
                && rarities.All(r => r.Price == lab.CraftPrice(r.Rarity) && r.Cards == craftEntries.Count(e => RarityOf(e.Card) == r.Rarity)
                    && r.Page == craftEntries.FindIndex(e => RarityOf(e.Card) == r.Rarity) / RunShopPages.Size(RunShopTab.Craft))
                && engine.LabLeft(run, RunShopTab.Craft) == -1 && engine.LabLeft(run, RunShopTab.Disenchant) == 1 && engine.LabLeft(run, RunShopTab.Duplicate) == -1
                && engine.LabBlocked(run, RunShopTab.Craft) == null, "lab UI: the craft tab by rarity, with prices, counts and first pages; no cap on crafts, one disenchant");
            if (rarities.Count > 1)
            {
                RunLabRarity second = rarities[1];
                engine.ShopShow(run, RunShopTab.Craft, second.Page);
                Check(engine.ShopPage(run).Any(e => RarityOf(e.Card) == second.Rarity) && run.Remix.Shop.Page == second.Page, "lab UI: a rarity button shows its rarity's page");
                engine.ShopShow(run, RunShopTab.Craft);
            }

            // Craft: paid in gold, the card joins the deck. remix 8.43 (the user: every visit action is unlimited while the gold lasts):
            // as many crafts as the gold pays for, each card of the stock once.
            int poor = engine.ShopPage(run)[0].Price;
            if (poor > engine.Balance(run)) Throws<InvalidOperationException>(() => engine.Buy(run, 0), "lab: a craft the gold does not cover is refused");
            run.Remix.Earn(RunCurrency.Gold, 200);
            int gold = engine.Balance(run), deck = run.Deck.Count;
            int stock = engine.ShopEntries(run, RunShopTab.Craft).Count;
            RunShopEntry craft = engine.ShopPage(run)[0];
            engine.Buy(run, 0);
            Check(run.Deck.Count == deck + 1 && run.Deck.Contains(craft.Card) && engine.Balance(run) == gold - craft.Price && run.Remix.Wallet.Count == 1
                && run.Remix.Shop.Crafted == 0 && engine.ShopOpen(run) && engine.ShopEntries(run, RunShopTab.Craft).Count == stock - 1
                && engine.ShopEntries(run, RunShopTab.Craft).All(e => e.Item != craft.Item),
                "lab: a craft pays gold, the card joins the deck, and the card leaves the stock");
            if (stock > 1)
            {
                engine.ShopShow(run, RunShopTab.Craft);
                RunShopEntry second = engine.ShopPage(run)[0];
                gold = engine.Balance(run);
                engine.Buy(run, 0);
                Check(run.Deck.Count == deck + 2 && run.Deck.Contains(second.Card) && engine.Balance(run) == gold - second.Price
                    && engine.LabLeft(run, RunShopTab.Craft) == -1 && engine.LabBlocked(run, RunShopTab.Craft) == (stock > 2 ? null : "empty")
                    && engine.ShopTabs(run).Contains(RunShopTab.Craft) == (stock > 2),
                    "lab: a second craft in the same visit, paid again; the craft tab has no cap, only its stock (remix 8.43)");
            }

            // Disenchant: one per visit, pays gold; the card leaves the deck.
            engine.ShopShow(run, RunShopTab.Disenchant);
            RunShopEntry gone = engine.ShopPage(run)[0];
            SetAll(run, gone.Card, new[] { "taunt" });
            gone = engine.ShopPage(run)[0];
            gold = engine.Balance(run);
            deck = run.Deck.Count;
            int copies = run.Deck.Count(c => c == gone.Card);
            Check(gone.Earn && gone.Currency == RunCurrency.Gold && gone.Price == lab.DisenchantValue(RarityOf(gone.Card), 1) && engine.CanAfford(run, 0),
                "lab: a disenchant pays gold by rarity and affixes");
            engine.Buy(run, 0);
            Check(run.Deck.Count == deck - 1 && run.Deck.Count(c => c == gone.Card) == copies - 1 && engine.Balance(run) == gold + gone.Price
                && run.Remix.Shop.Disenchanted == 1 && !engine.ShopTabs(run).Contains(RunShopTab.Disenchant), "lab: a disenchant takes one copy out, pays, and comes once a visit");
            Check(engine.LabBlocked(run, RunShopTab.Disenchant) == "done" && engine.LabBlocked(run, RunShopTab.Duplicate) == null,
                "lab UI: after the visit's disenchant, its marker says it is done");

            // Duplicate: any deck card, priced by rarity; as often as the gold allows. remix 8.43 (the user: "si tiene innate,
            // lightened las debería duplicar con ella"): the copy carries the affixes and marks of the copy it copies.
            string card = engine.Admission.Removable(run.Deck).First(c => Held(run, c) == null && Find(c).Type == CardType.MINION && run.Deck.Count(d => d == c) == 1);
            string affix = definition.Affixes.Pools["MINION"]["rare"][0];
            SetOne(run, card, new[] { affix, RunPlaces.Innate });
            // A card with two different copies shows two options.
            string pair = engine.Admission.Removable(run.Deck).FirstOrDefault(c => c != card && Held(run, c) == null && run.Deck.Count(d => d == c) == 2 && engine.CanDuplicate(run, c));
            if (pair != null)
            {
                SetOne(run, pair, new[] { RunPlaces.Lightened });
                var kinds = engine.ShopEntries(run, RunShopTab.Duplicate).Where(e => e.Card == pair).ToList();
                Check(kinds.Count == 2 && kinds.Any(e => RunEngine.EntryAffixes(run, e).SequenceEqual(new[] { RunPlaces.Lightened })) && kinds.Any(e => RunEngine.EntryAffixes(run, e).Count == 0),
                    "lab: duplicate shows each different copy of a card once, with what its copy will carry");
                SetAll(run, pair, new string[0]);
            }
            int price = engine.DuplicatePrice(run, card);
            Check(price == lab.CraftPrice(RarityOf(card)) && engine.CanDuplicate(run, card)
                && !engine.CanDuplicate(run, "NOT_IN_DECK") && definition.PassiveTreasures.All(t => !engine.CanDuplicate(run, t)),
                "lab: a copy costs the card's craft price; only deck cards that are no treasure");
            var dupes = engine.ShopEntries(run, RunShopTab.Duplicate).Where(e => e.Card == card).ToList();
            Check(dupes.Count == 1 && RunEngine.EntryAffixes(run, dupes[0]).SequenceEqual(new[] { affix, RunPlaces.Innate }) && dupes[0].Price == price && !RunEngine.EntryGolden(run, dupes[0]),
                "lab: the duplicate option shows the affixes and marks its copy will carry, at the card's craft price (the gold is not touched)");
            engine.ShopShow(run, RunShopTab.Duplicate);
            int at = engine.ShopEntries(run, RunShopTab.Duplicate).FindIndex(e => e.Card == card && RunEngine.EntryAffixes(run, e).Count > 0);
            engine.ShopShow(run, RunShopTab.Duplicate, at / RunShopPages.Size(RunShopTab.Duplicate));
            copies = run.Deck.Count(c => c == card);
            gold = engine.Balance(run);
            engine.Buy(run, at % RunShopPages.Size(RunShopTab.Duplicate));
            Check(run.Deck.Count(c => c == card) == copies + 1 || run.Remix.Golden.ContainsKey(card), "lab: the copy joins the deck (or merges)");
            Check(run.Deck.Count(c => c == card) == 2 && RunCopies.Of(run, card).Count(c => c.Affixes.SequenceEqual(new[] { affix, RunPlaces.Innate }) && !c.Golden) == 2
                    && RunCopies.DeckAffixes(run).Count(a => a.Contains(RunPlaces.Innate)) == 2,
                "lab: the copy carries the copied copy's affix and mark (the match plays both copies with them), never golden");
            Check(engine.Balance(run) == gold - price && engine.ShopTabs(run).Contains(RunShopTab.Duplicate), "lab: the copy costs its price, and the tab stays");
            // remix 8.94: the same card costs its price once more for each copy paid for; another card keeps its own, and a copy that is
            // not bought (the mirror event's) does not count.
            string paidFor = card;
            Check(engine.DuplicatePrice(run, card) == 2 * price && engine.ShopEntries(run, RunShopTab.Duplicate).All(e => e.Price == lab.CraftPrice(RarityOf(e.Card)) * (e.Card == card ? 2 : 1)),
                "lab: a second copy of the same card costs twice, every other card its own price");
            RunState mirrored = run.Clone();
            engine.Duplicate(mirrored, card);
            Check(engine.DuplicatePrice(mirrored, card) == 2 * price, "lab: a copy that is not bought does not raise the price");
            mirrored.Remix.Duplicated[card] = 4;
            Check(engine.DuplicatePrice(mirrored, card) == 5 * price && engine.DuplicatePrice(run, card) == 2 * price, "lab: the fifth copy costs five times, and a copy of the run counts its own");

            // remix 8.34 (the user: "Duplicate es una sola carta y después no te deja más"): the visit shows its offer again after
            // a purchase and takes another one, as the client sends it (CHOSEN_TREASURE, 1-based, on the re-shown page), as long
            // as the gold lasts: the same card again, then another card of the tab.
            // (A copy that made a triple merges golden, and the deck's order, so the tab's, changes: then the page offers the next card.)
            int page = run.Remix.Shop.Page, slot = engine.ShopPage(run).FindIndex(e => e.Card == card);
            if (slot < 0) { slot = 0; card = engine.ShopPage(run)[0].Card; }
            price = engine.ShopPage(run)[slot].Price;
            int Dbf(string id) => EngineCards.FromId(id).AssetId;
            var shown = RunSaveData.Project(definition, run, null, engine.PlayerHealth(run), Dbf, cls => (int)Enum.Parse(typeof(CardClass), cls),
                id => EngineCards.FromId(id)[GameTag.HEALTH])[RunSaveData.TreasureOption];
            Check(run.Offer?.Kind == RunRewardKind.Shop && run.Remix.Shop.Tab == RunShopTab.Duplicate && run.Remix.Shop.Page == Math.Min(page, engine.ShopPages(run) - 1)
                && engine.ShopPage(run).Select(e => (long)Dbf(e.Card)).SequenceEqual(shown) && slot < shown.Length && shown[slot] == Dbf(card) && engine.CanAfford(run, slot),
                "lab: after a duplicate the same page is offered again, as the client is sent it, and it can be bought again");
            run.Remix.Earn(RunCurrency.Gold, 100);
            gold = engine.Balance(run);
            copies = run.Deck.Count(c => c == card);
            RunWrite again = RunSaveData.Interpret(RunSaveData.ChosenTreasure, new long[] { slot + 1 });
            Check(again.Kind == RunWriteKind.ChooseTreasure && again.Index == slot, "lab: the client's second pick on the re-shown page reads as that slot");
            engine.Choose(run, again.Index);
            Check((run.Deck.Count(c => c == card) == copies + 1 || run.Remix.Golden.ContainsKey(card)) && engine.Balance(run) == gold - price
                && engine.ShopOpen(run) && run.Remix.Shop.Tab == RunShopTab.Duplicate && run.Remix.Shop.Page == Math.Min(page, engine.ShopPages(run) - 1),
                "lab: a second duplicate of the same card pays again, and the tab and page stay");
            Check(engine.DuplicatePrice(run, card) == lab.CraftPrice(RarityOf(card)) * (card == paidFor ? 3 : 2), "lab: and raises its price again");
            int size = RunShopPages.Size(RunShopTab.Duplicate), next = engine.ShopEntries(run, RunShopTab.Duplicate).FindIndex(e => e.Card != card);
            engine.ShopShow(run, RunShopTab.Duplicate, next / size);
            int other = next % size;
            RunShopEntry third = engine.ShopPage(run)[other];
            gold = engine.Balance(run);
            int thirdCopies = run.Deck.Count(c => c == third.Card);
            engine.Choose(run, RunSaveData.Interpret(RunSaveData.ChosenTreasure, new long[] { other + 1 }).Index);
            Check((run.Deck.Count(c => c == third.Card) == thirdCopies + 1 || run.Remix.Golden.ContainsKey(third.Card)) && engine.Balance(run) == gold - third.Price
                && engine.ShopOpen(run) && engine.ShopTabs(run).Contains(RunShopTab.Duplicate),
                "lab: a third duplicate, another card, in the same visit");
            // Only the gold stops it: with less than a copy's price the page is still offered, and that card cannot be bought.
            engine.ShopShow(run, RunShopTab.Duplicate, 0);
            run.Remix.Spend(RunCurrency.Gold, engine.Balance(run) - (engine.ShopPage(run)[0].Price - 1));
            Check(!engine.CanAfford(run, 0) && engine.ShopTabs(run).Contains(RunShopTab.Duplicate), "lab: without the gold a duplicate is refused, and the tab stays");

            // Leaving goes on to the fight; the second win pays its gold (no dust, 12/12); the next visit has its craft and disenchant again.
            engine.Skip(run);
            Check(run.Offer == null && run.Remix.Shop == null && run.NextBoss != null, "lab: leaving goes on to the fight");
            gold = engine.Balance(run);
            engine.ResolveFight(run, RunFightResult.Won);
            Check(engine.Balance(run) == gold + definition.Remix.Shop.GoldFor(2) && run.Remix.Wallet.Count == 1, "lab: the second win pays the round's gold and nothing else");
            while (run.Offer != null && run.Offer.Kind != RunRewardKind.Shop) engine.Choose(run, 0);
            // (The fixture's pool is small: the next visit may have no card left to craft.)
            Check(engine.ShopOpen(run) && run.Remix.Shop.Crafted == 0 && run.Remix.Shop.Disenchanted == 0
                && engine.ShopTabs(run).Contains(RunShopTab.Craft) == run.Remix.Shop.Items.Any(i => i.Tab == RunShopTab.Craft)
                && engine.LabLeft(run, RunShopTab.Disenchant) == 1,
                "lab: the next visit crafts and disenchants again");
            Check(engine.DuplicatePrice(run, paidFor) > lab.CraftPrice(RarityOf(paidFor)), "lab: a copied card stays dearer on the next visit");
            run.Remix.Shop.Crafted = 1;
            // remix 8.54: with no card left to craft the visit opens on a deck tab, which has nothing to draw again.
            if (engine.VisitRerolls(run)) engine.Reroll(run);
            else Throws<InvalidOperationException>(() => engine.Reroll(run), "lab: no reroll on a tab that lists the deck");
            Check(engine.ShopOpen(run) && run.Remix.Shop.Lab && run.Remix.Shop.NoShop && run.Remix.Shop.Crafted == 1,
                "lab: a reroll draws the lab's stock again, keeps it the lab and keeps the visit's craft");
            Check(run.Clone().Remix.Shop.Lab && run.Clone().Remix.Shop.NoShop, "lab: the visit's parts are cloned");
        }

        // With the shop in the same rounds: one store, both groups of tabs; leaving it leaves both.
        string both = WithLabRounds(WithShopRounds(fixture)).Replace("\"version\": 1,", head + ShopBlock + " " + LabBlock);
        var store = new RunEngine(RunAdmission.Evaluate(RunDefinition.Parse(both), Playable, Labelled, ClassCards, RunAffixCards.Engine), allowIncomplete: true);
        RunState mixed = ToLab(store, 2);
        Check(store.ShopOpen(mixed) && mixed.Remix.Shop.Lab && !mixed.Remix.Shop.NoShop && mixed.PendingRewards.Count == 0
            && store.ShopTabs(mixed).Contains(RunShopTab.Cards) && store.ShopTabs(mixed).Contains(RunShopTab.Craft) && mixed.Remix.Shop.Tab == RunShopTab.Cards
            && store.Balance(mixed) == 5 + 14 && mixed.Remix.Wallet.Count == 1, "lab: with the shop, one visit holds both, paid from the run's one purse");
        store.ShopShow(mixed, RunShopTab.Craft);
        Check(store.ShopPage(mixed).All(e => e.Currency == RunCurrency.Gold) && mixed.Remix.Shop.Tab == RunShopTab.Craft, "lab: the craft tab of a mixed visit is priced in gold");
        store.Skip(mixed);
        Check(mixed.Offer == null && mixed.Remix.Shop == null, "lab: leaving the store leaves both");
    }

    // remix 8.5: the run's gold and the run shop (plugin/Runs/RunShop.cs, RunEngineShop.cs).
    internal const string ShopBlock = "\"shop\": { \"gold\": { \"start\": 5, \"win\": 12, \"perRound\": 2, \"challenge\": 5 }, "
        + "\"stock\": { \"cards\": 6, \"affixes\": 3, \"relics\": 3, \"affixCounts\": [50, 35, 15], \"golden\": 10 } },";

    // Every round but the last opens the shop after its other rewards ("shop" last in its rewards).
    internal static string WithShopRounds(string json) => System.Text.RegularExpressions.Regex.Replace(json,
        "(\"rewards\": \\[)([^\\]]+)\\]", m => m.Groups[1].Value + m.Groups[2].Value + ", \"shop\"]");

    // remix 8.18: the visit test's run (RunVisitSample): built in memory on the shipped run, a shop or lab visit open, with
    // what the screens show: fifteen cards, copies with affixes of their own, a golden copy, gold and relics. The
    // engine's own operations work on it (a tab, a page, a purchase, leaving), as the test's buttons call them.
    private static void VisitSample()
    {
        // The remix run (the shop, the lab and the affixes on the complete fixture, as the remix variant has them).
        string head = "\"version\": 1, \"rerollsPerOffer\": 1, \"tripleMerge\": true, " + LegendaryBlock + " " + ShopBlock + " " + LabBlock + " ";
        RunDefinition definition = RunDefinition.Parse(WithLabRounds(WithShopRounds(Read("fixtures", "complete-run.json"))).Replace("\"version\": 1,", head));
        var engine = new RunEngine(RunAdmission.Evaluate(definition, Playable, Labelled, ClassCards, RunAffixCards.Engine), allowIncomplete: true);
        string cls = definition.Classes[0].Class;
        var pool = definition.ClassStart(cls).Deck.Concat(ClassCards(cls)).ToList();
        foreach (bool lab in new[] { false, true })
        {
            string what = lab ? "visit test (lab)" : "visit test (shop)";
            RunState run = RunVisitSample.Build(engine, cls, "HERO_08", pool, lab);
            Check(run != null && run.Status == RunStatus.Active && engine.ShopOpen(run) && run.Remix.Shop.Visit == RunVisitSample.Bosses
                && RunShopTabs.IsLab(run.Remix.Shop.Tab) == lab && !run.Remix.Map && run.PendingRewards.Count == 0,
                what + ": the visit is open, off the map, nothing else pending");
            Check(run.Deck.Count == RunVisitSample.Kinds + RunVisitSample.Pairs && run.Deck.Distinct().Count() == RunVisitSample.Kinds,
                what + ": fifteen cards, five of them twice");
            var affixed = RunCopies.DeckAffixes(run);
            string pair = run.Deck.First();
            var copies = RunCopies.Of(run, pair);
            Check(affixed.Count(a => a.Count > 0) >= 4 && copies.Count == 2 && copies[0].Affixes.Count > 0 && copies[1].Affixes.Count > 0
                && !copies[0].Affixes.SequenceEqual(copies[1].Affixes) && RunCopies.DeckGolden(run).Count(g => g) == 1,
                what + ": copies hold affixes of their own, one copy is golden");
            Check(engine.Balance(run) >= RunVisitSample.Gold && run.Remix.Wallet.Count == 1
                && run.Passives.Count == Math.Min(RunVisitSample.Relics, definition.PassiveTreasures.Count), what + ": gold (the run's one currency) and relics");
            var tabs = engine.ShopTabs(run);
            Check(tabs.Count >= 2, what + ": the visit has more than one tab");
            RunShopTab other = tabs.First(t => t != run.Remix.Shop.Tab);
            engine.ShopShow(run, other);
            Check(run.Remix.Shop.Tab == other && run.Offer?.Kind == RunRewardKind.Shop, what + ": a tab shows");
            engine.ShopShow(run, tabs[0]);
            int gold = engine.Balance(run);
            var page = engine.ShopPage(run);
            int buy = page.FindIndex(e => !e.Earn && e.Price <= gold);
            if (buy >= 0)
            {
                engine.Choose(run, buy);
                Check(engine.Balance(run) < gold, what + ": a purchase pays");
            }
            if (engine.ShopOpen(run)) engine.Skip(run);
            Check(!engine.ShopOpen(run) && run.Status == RunStatus.Active, what + ": leaving closes the visit, the run stays");
        }
        Check(RunVisitSample.Build(engine, cls, "HERO_08", new[] { "A", "B" }, false) == null, "visit test: too few cards build no run");
    }

    private static void RunShop()
    {
        string fixture = Read("fixtures", "complete-run.json");
        Throws<InvalidDataException>(() => RunDefinition.Parse(WithShopRounds(fixture)), "shop: a round that opens the shop needs the \"shop\" block");
        string json = WithShopRounds(fixture).Replace("\"version\": 1,", "\"version\": 1, \"tripleMerge\": true, " + LegendaryBlock + " " + ShopBlock);
        RunDefinition definition = RunDefinition.Parse(json);
        RunShopOptions options = definition.Remix.Shop;
        Check(options != null && options.StartGold == 5 && options.Win == 12 && options.Cards == 6 && options.Rarity["LEGENDARY"] == 12
            && options.Tier["mythic"] == 16 && options.Remove == 6 && definition.Rounds.Take(7).All(r => r.Rewards.Last() == RunRewardKind.Shop)
            && definition.Rounds[7].Rewards.Count == 0, "shop: the block parses with its defaults, and rounds 1-7 end with the shop");
        Throws<InvalidDataException>(() => RunDefinition.Parse(json.Replace("\"golden\": 10", "\"golden\": 101")), "shop: a golden chance over 100 is refused");
        Throws<InvalidDataException>(() => RunDefinition.Parse(json.Replace("[50, 35, 15]", "[50, 35]")), "shop: affixCounts needs three weights");
        var engine = new RunEngine(RunAdmission.Evaluate(definition, Playable, Labelled, ClassCards, RunAffixCards.Engine), allowIncomplete: true);
        var plain = new RunEngine(RunAdmission.Evaluate(RunDefinition.Parse(fixture.Replace("\"version\": 1,", "\"version\": 1, " + LegendaryBlock)),
            Playable, Labelled, ClassCards, RunAffixCards.Engine), allowIncomplete: true);
        Check(plain.Start("MAGE", "HERO_08", 3).Remix.IsEmpty, "shop: a run without the block keeps no wallet");

        // To the round's shop: the fight won, the other rewards taken (first option).
        RunState ToShop(long seed)
        {
            RunState run = engine.Start("MAGE", "HERO_08", seed);
            while (run.Offer != null) engine.Choose(run, 0);
            engine.ResolveFight(run, RunFightResult.Won);
            while (run.Offer != null && run.Offer.Kind != RunRewardKind.Shop) engine.Choose(run, 0);
            return run;
        }

        for (long seed = 0; seed < 8; seed++)
        {
            RunState started = engine.Start("MAGE", "HERO_08", seed);
            Check(engine.Balance(started) == 5 && started.Remix.Wallet.Count == 1, "shop: a run starts with the block's gold, and no other money");
            RunState run = ToShop(seed);
            Check(engine.ShopOpen(run) && run.PendingRewards.Count == 0 && run.NextBoss != null, "shop: it opens after the round's other rewards");
            Check(engine.Balance(run) == 5 + 12 + 2 * 1, "shop: a won fight pays win + perRound x round");
            RunShopState shop = run.Remix.Shop;
            var cards = shop.Items.Where(i => i.Tab == RunShopTab.Cards).ToList();
            var affixes = shop.Items.Where(i => i.Tab == RunShopTab.Affixes).ToList();
            var relics = shop.Items.Where(i => i.Tab == RunShopTab.Relics).ToList();
            Check(shop.Visit == 1 && cards.Count == 6 && cards.All(c => c.Affixes.Count >= 1 && c.Affixes.Count <= 3 && c.Affixes.Distinct().Count() == c.Affixes.Count
                    || c.Affixes.Count >= 1 && c.Affixes.Count <= 3)
                && cards.All(c => engine.Admission.PickPool("MAGE").Contains(c.Card)) && cards.Select(c => c.Card).Distinct().Count() == 6,
                "shop: six different cards of the class's pool, each with 1 to 3 affixes");
            Check(cards.All(c => c.Price == options.RarityPrice(Find(c.Card).Rarity == Rarity.FREE ? "COMMON" : Find(c.Card).Rarity.ToString())
                    + c.Affixes.Sum(a => options.TierPrice(definition.Affixes.TierOf(RunAffixCards.Engine.TypeOf(c.Card), a))) + (c.Golden ? options.Golden : 0))
                && cards.All(c => !c.Golden || Find(c.Card).Type == CardType.MINION),
                "shop: a card costs its rarity plus each affix's tier plus golden; only minions are golden");
            Check(affixes.Count == 3 && affixes.Select(a => a.Affix).Distinct().Count() == 3 && relics.Count == 3
                && relics.All(r => !run.Passives.Contains(r.Card) && definition.PassiveTreasures.Contains(r.Card) && r.Price == options.Relic),
                "shop: three different affixes and three relics the run does not hold");
            // remix UI v2 (the approved mock-up): the six cards at once, 2 x 3 on the counter.
            Check(run.Offer.Options.Count == 6 && run.Offer.Options.Select(o => o.Cards[0]).SequenceEqual(cards.Select(c => c.Card))
                && run.Offer.Options[0].Affixes.Single() == string.Join("|", cards[0].Affixes) && engine.ShopPages(run) == 1,
                "shop: the cards tab shows its six cards on one page, their affixes packed in one slot");
            RunState again = ToShop(seed);
            Check(again.Remix.Shop.Items.Select(i => i.Tab + i.Card + i.Affix + string.Join(",", i.Affixes) + i.Golden + i.Price)
                .SequenceEqual(shop.Items.Select(i => i.Tab + i.Card + i.Affix + string.Join(",", i.Affixes) + i.Golden + i.Price)), "shop: the same seed draws the same stock");

            // remix 8.10: each affix goes to at most three deck cards, fixed when the stock is drawn: the card it was rolled for
            // first, then others that can take it. A deck change does not redraw them; a save without them offers every card.
            List<string> Offered(RunState s, RunShopItem item) =>
                engine.ShopEntries(s, RunShopTab.Affixes).Where(e => e.Item.Affix == item.Affix).Select(e => e.Card).ToList();
            foreach (RunShopItem item in affixes)
            {
                var offered = Offered(run, item);
                Check(item.Targets.Count >= 1 && item.Targets.Count <= RunShopItem.MaxAffixTargets && item.Targets.Distinct().Count() == item.Targets.Count
                    && item.Targets.All(run.Deck.Contains) && offered.Count >= 1 && offered.Count <= 3 && offered.All(item.Targets.Contains)
                    && offered[0] == item.Targets[0], "shop affix " + item.Affix + ": at most three cards, the one it was rolled for first");
                Check(again.Remix.Shop.Items.Single(i => i.Affix == item.Affix).Targets.SequenceEqual(item.Targets), "shop affix: the same seed fixes the same cards");
                RunState everyCard = run.Clone();
                everyCard.Remix.Shop.Items.Single(i => i.Affix == item.Affix).Targets.Clear();
                Check(Offered(everyCard, item).Count >= offered.Count && offered.All(Offered(everyCard, item).Contains),
                    "shop affix: an item without targets (a save from before) offers every deck card that can take it");
            }
            // Buying cards grows the deck: the fixed cards stay (one may drop out once its new affixes leave no room for this one).
            RunState grown = run.Clone();
            grown.Remix.Wallet[RunCurrency.Gold] = 1000;
            engine.Choose(grown, 0);
            engine.Choose(grown, 0);
            // remix 8.15: spells merge too, so two cards bought may leave the deck no bigger (a third copy merges): count the sales.
            Check(grown.Remix.Shop.Items.Count(i => i.Tab == RunShopTab.Cards && i.Sold) == 2 && affixes.All(i => grown.Remix.Shop.Items.Single(g => g.Affix == i.Affix).Targets.SequenceEqual(i.Targets)
                    && Offered(grown, i).All(i.Targets.Contains)),
                "shop affix: buying cards leaves each affix's cards as they were (deck " + run.Deck.Count + " -> " + grown.Deck.Count + ", golden "
                + string.Join(",", grown.Remix.Golden.Keys) + ")");
            // A new card in the deck, with no affix of its own, does not join any affix's cards.
            RunState added = run.Clone();
            string newcomer = engine.Admission.PickPool("MAGE").FirstOrDefault(c => !added.Deck.Contains(c) && Held(added, c) == null);
            Check(newcomer != null, "shop affix: a pool card the deck lacks");
            var offeredBefore = affixes.Select(i => Offered(added, i)).ToList();
            added.Deck.Add(newcomer);
            added.Deck.Add(newcomer);
            Check(affixes.Select(i => Offered(added, i)).Zip(offeredBefore, (a, b) => a.SequenceEqual(b)).All(same => same),
                "shop affix: a card added to the deck does not change the cards an affix is offered for");
            int step = run.Step;
            engine.ShopTurnPage(run, 1);
            Check(run.Remix.Shop.Page == 0 && run.Offer.Options.Select(o => o.Cards[0]).SequenceEqual(cards.Select(c => c.Card)) && run.Step == step,
                "shop: the cards tab has one page (remix UI v2): a page change keeps the six cards and draws nothing");
            // The removal tab has pages of three: the page arrows go one page each way and go round past either end (remix
            // 8.37, the user: at 8/8 ">" goes to 1/8, and "<" at the first goes to the last).
            RunState paged = run.Clone();
            engine.ShopShow(paged, RunShopTab.Remove);
            int removePages = engine.ShopPages(paged);
            engine.ShopTurnPage(paged, -1);
            Check(removePages > 1 && paged.Remix.Shop.Page == removePages - 1, "shop: the page before the first is the last");
            engine.ShopTurnPage(paged, 1);
            Check(paged.Remix.Shop.Page == 0, "shop: the page after the last is the first");
            engine.ShopTurnPage(paged, 1);
            var second = paged.Offer.Options.Select(o => o.Cards[0]).ToList();
            Check(paged.Remix.Shop.Page == 1 && second.SequenceEqual(engine.ShopEntries(paged, RunShopTab.Remove).Skip(RunShopPages.Size(RunShopTab.Remove)).Take(RunShopPages.Size(RunShopTab.Remove)).Select(e => e.Card)),
                "shop: the next page shows the tab's next entries");
            engine.ShopTurnPage(paged, -1);
            Check(paged.Remix.Shop.Page == 0 && paged.Offer.Options.Select(o => o.Cards[0]).SequenceEqual(engine.ShopEntries(paged, RunShopTab.Remove).Take(RunShopPages.Size(RunShopTab.Remove)).Select(e => e.Card)),
                "shop: the page before goes back to the first page's entries");
            for (int p = 0; p < removePages + 2; p++) engine.ShopTurnPage(paged, 1);
            Check(paged.Remix.Shop.Page == 2 % removePages, "shop: the next page goes round (" + removePages + " pages, " + (removePages + 2) + " presses)");
            engine.ShopShow(paged, RunShopTab.Remove, removePages - 1);
            engine.ShopTurnPage(paged, -1);
            Check(paged.Remix.Shop.Page == removePages - 2, "shop: from the last page, the page before");
            Check(RunShopPages.Turn(0, 0, 1) == 0 && RunShopPages.Turn(0, 1, 1) == 0 && RunShopPages.Turn(7, 8, 1) == 0 && RunShopPages.Turn(0, 8, -1) == 7
                && RunShopPages.Turn(2, 4, -1) == 1 && RunShopPages.Turn(2, 4, 1) == 3 && RunShopPages.Turn(9, 4, -1) == 2 && RunShopPages.Turn(9, 4, 1) == 0,
                "shop: a turned page goes round past either end (8/8 then 1/8)");

            // remix 8.47 (the user): a deck row's second click removes its card where it is listed, and the page on screen stays.
            RunState removing = run.Clone();
            removing.Remix.Wallet[RunCurrency.Gold] = 1000;
            engine.ShopShow(removing, RunShopTab.Remove, 0);
            var removable = engine.ShopEntries(removing, RunShopTab.Remove);
            RunShopEntry far = removable[RunShopPages.Size(RunShopTab.Remove)];
            int deckBefore = removing.Deck.Count, goldBefore = removing.Remix.Wallet[RunCurrency.Gold], removalsBefore = removing.Remix.Shop.Removals;
            engine.ShopRemoveCard(removing, far.Card);
            Check(removing.Deck.Count == deckBefore - 1 && removing.Remix.Wallet[RunCurrency.Gold] == goldBefore - far.Price
                && removing.Remix.Shop.Removals == removalsBefore + 1
                // A visit that allows one removal closes the tab (the shop shows its next tab); else page 1 stays on screen.
                && (engine.ShopEntries(removing, RunShopTab.Remove).Count == 0 ? removing.Remix.Shop.Tab != RunShopTab.Remove
                    : removing.Remix.Shop.Tab == RunShopTab.Remove && removing.Remix.Shop.Page == 0
                && removing.Offer.Options.Select(o => o.Cards[0]).SequenceEqual(engine.ShopEntries(removing, RunShopTab.Remove).Take(RunShopPages.Size(RunShopTab.Remove)).Select(e => e.Card))),
                "shop: a card of page 2 removed from its deck row leaves the deck, pays " + far.Price + " and the page on screen stays (deck " + deckBefore + "->" + removing.Deck.Count
                + ", gold " + goldBefore + "->" + removing.Remix.Wallet[RunCurrency.Gold] + ", removals " + removalsBefore + "->" + removing.Remix.Shop.Removals
                + ", tab " + removing.Remix.Shop.Tab + " page " + removing.Remix.Shop.Page + ")");
            // remix 8.54: the popup's Yes is the only removal; one the gold does not cover changes nothing.
            if (engine.ShopEntries(removing, RunShopTab.Remove).Count > 0)
            {
                removing.Remix.Wallet[RunCurrency.Gold] = 0;
                deckBefore = removing.Deck.Count;
                string dear = engine.ShopEntries(removing, RunShopTab.Remove)[0].Card;
                Throws<InvalidOperationException>(() => engine.ShopRemoveCard(removing, dear), "shop: a removal the gold does not cover is refused");
                Check(removing.Deck.Count == deckBefore && removing.Remix.Wallet[RunCurrency.Gold] == 0, "shop: and the deck stays as it was");
            }
            bool refused = false;
            try { engine.ShopRemoveCard(removing, "NOT_A_CARD"); } catch (InvalidOperationException) { refused = true; }
            Check(refused, "shop: a card the Remove tab does not list is refused");

            // A card: deck, affixes and gold.
            RunState rich = run.Clone();
            rich.Remix.Wallet[RunCurrency.Gold] = 1000;
            int deckSize = rich.Deck.Count;
            RunShopItem first = rich.Remix.Shop.Items.First(i => i.Tab == RunShopTab.Cards);
            engine.Choose(rich, 0);
            Check(rich.Deck.Count(c => c == first.Card) >= 1 && rich.Deck.Count >= deckSize - 1 && first.Sold && engine.Balance(rich) == 1000 - first.Price
                && (RunCopies.Of(rich, first.Card).Any(c => c.Affixes.SequenceEqual(first.Affixes) && c.Golden == first.Golden) || rich.Remix.Golden.ContainsKey(first.Card))
                && engine.ShopOpen(rich) && !rich.Offer.Options.Any(o => o.Cards[0] == first.Card && o.Affixes?.Single() == string.Join("|", first.Affixes)),
                "shop: a bought card joins the deck as a new copy with its affixes, the gold pays, the shop stays open without it");
            Check(!first.Golden || rich.Remix.Golden[first.Card] >= 1, "shop: a golden card joins as a golden copy");

            // Not enough gold: refused, nothing changes.
            RunState poor = run.Clone();
            poor.Remix.Wallet[RunCurrency.Gold] = 0;
            Check(!engine.CanAfford(poor, 0), "shop: no gold, no purchase");
            Throws<InvalidOperationException>(() => engine.Buy(poor, 0), "shop: a purchase over the balance is refused");
            Check(poor.Deck.SequenceEqual(run.Deck) && poor.Remix.Shop.Items.All(i => !i.Sold), "shop: a refused purchase changes nothing");

            // An affix: buy it on a deck card that can take it.
            engine.ShopShow(rich, RunShopTab.Affixes);
            RunShopEntry entry = engine.ShopPage(rich)[0];
            int gold = engine.Balance(rich), affixCopies = rich.Deck.Count(c => c == entry.Card), affixDeck = rich.Deck.Count;
            // The fixture merges triples: with two copies already, the bought one would merge, so the check needs at most one.
            bool merges = engine.Definition.Remix.TripleMerge && affixCopies >= 2;
            engine.Buy(rich, 0);
            // remix 8.15: the affix comes on a new copy of the card (the copies held before keep theirs).
            Check((RunCopies.Of(rich, entry.Card).Any(c => !c.Golden && c.Affixes.SequenceEqual(new[] { entry.Item.Affix })) || merges && rich.Remix.Golden.ContainsKey(entry.Card)) && entry.Item.Sold
                && engine.Balance(rich) == gold - entry.Price && rich.Deck.Contains(entry.Card)
                && engine.ShopEntries(rich, RunShopTab.Affixes).All(e => e.Item != entry.Item), "shop: a bought affix comes on a new copy of the chosen deck card");
            Check(rich.Deck.Count(c => c == entry.Card) == affixCopies + 1 && rich.Deck.Count == affixDeck + 1
                || merges && rich.Remix.Golden.ContainsKey(entry.Card),
                "shop: a bought affix also brings one more copy of the card");
            Check(rich.Offer.Options.All(o => o.Affixes.Single() != null), "shop: the affixes tab shows each card with the affix it would take");

            // A removal: one copy leaves, the next costs more.
            engine.ShopShow(rich, RunShopTab.Remove);
            string removed = engine.ShopPage(rich)[0].Card;
            int copies = rich.Deck.Count(c => c == removed), size = rich.Deck.Count;
            Check(engine.ShopPage(rich)[0].Price == options.Remove, "shop: the first removal costs the base price");
            engine.Buy(rich, 0);
            Check(rich.Deck.Count == size - 1 && rich.Deck.Count(c => c == removed) == copies - 1 && rich.Remix.Shop.Removals == 1
                && engine.ShopEntries(rich, RunShopTab.Remove).All(e => e.Price == options.Remove + options.RemoveStep), "shop: a removal takes one copy and raises the next");

            // A relic.
            engine.ShopShow(rich, RunShopTab.Relics);
            string relic = engine.ShopPage(rich)[0].Card;
            engine.Buy(rich, 0);
            Check(rich.Passives.Contains(relic), "shop: a bought relic joins the passives");

            // Leaving: the run moves on to its fight; the stock goes, the removal count stays.
            engine.Skip(rich);
            Check(rich.Offer == null && rich.NextBoss != null && rich.Remix.Shop != null && rich.Remix.Shop.Items.Count == 0 && rich.Remix.Shop.Removals == 1,
                "shop: leaving drops the stock, keeps the removal count");
            engine.ResolveFight(rich, RunFightResult.Won);
            while (rich.Offer != null && rich.Offer.Kind != RunRewardKind.Shop) engine.Choose(rich, 0);
            Check(engine.ShopOpen(rich) && rich.Remix.Shop.Visit == 2 && engine.Balance(rich) >= 12 + 2 * 2, "shop: the next win opens a new visit and pays round 2's gold");

            // A lost fight pays nothing.
            RunState lost = engine.Start("MAGE", "HERO_08", seed);
            while (lost.Offer != null) engine.Choose(lost, 0);
            engine.ResolveFight(lost, RunFightResult.Lost);
            Check(engine.Balance(lost) == 5, "shop: a lost fight pays no gold");
        }

        // The whole run, every shop left at once, wins with its gold still the run's.
        RunState full = engine.Start("MAGE", "HERO_08", 21);
        while (full.Status == RunStatus.Active)
        {
            if (full.Offer?.Kind == RunRewardKind.Shop) { engine.Skip(full); continue; }
            if (full.Offer != null) { engine.Choose(full, 0); continue; }
            engine.ResolveFight(full, RunFightResult.Won);
        }
        Check(full.Status == RunStatus.Won && engine.Balance(full) == 5 + Enumerable.Range(1, 7).Sum(r => 12 + 2 * r), "shop: a full run earns every non-final win's gold");
    }

    private static void ParserRejects()
    {
        string fixture = Read("fixtures", "complete-run.json");
        void Rejects(string from, string to, string why)
        {
            Check(fixture.Contains(from), "parser case applies: " + why);
            Throws<InvalidDataException>(() => RunDefinition.Parse(fixture.Replace(from, to)), why);
        }
        Rejects("\"solostone.run/1\"", "\"solostone.run/2\"", "an unknown schema");
        Rejects("\"version\": 1,", "\"version\": 1, \"rerollsPerOffer\": 11,", "more than 10 rerolls per offer");
        Rejects("\"version\": 1,", "\"version\": 1, \"rerollsPerOffer\": -1,", "negative rerolls per offer");
        Rejects("{ \"round\": 2,", "{ \"round\": 3,", "rounds out of order");
        Rejects("{ \"round\": 8, \"rewards\": []", "{ \"round\": 8, \"rewards\": [\"loot\"]", "the last round offers rewards");
        Rejects("\"rewards\": [\"loot\"] }", "\"rewards\": [\"gold\"] }", "an unknown reward kind");
        Rejects("\"id\": \"rogue-a\"", "\"id\": \"shaman-a\"", "a duplicate boss id");
        Rejects("\"rounds\": [7], \"source\": \"fixture\"", "\"rounds\": [9], \"source\": \"fixture\"", "a boss round past the last round");
        Rejects("\"class\": \"WARRIOR\", \"title\": \"LOOTA_Warrior_07\"", "\"class\": \"PRIEST\", \"title\": \"LOOTA_Warrior_07\"", "a bucket of a class the run lacks");
        Rejects("\"CS2_182\", \"CS2_120\", \"CS2_171\"", "\"CS2_182\", \"CS2_182\", \"CS2_171\"", "a treasure listed twice");
        Rejects("[{ \"id\": \"CS2_171\", \"count\": 2 }, { \"id\": \"CS2_120\", \"count\": 2 }]",
            "[{ \"id\": \"CS2_171\", \"count\": 2 }, { \"id\": \"CS2_171\", \"count\": 2 }]", "a deck card listed twice");
        Rejects("\"hero\": \"HERO_05\"", "\"hero\": \"HERO 05\"", "an invalid card id");
        Rejects("\"id\": \"druid-a\"", "\"id\": \"Druid_A\"", "an invalid entry id");
        Rejects("\"family\": \"priest\", \"hero\": \"HERO_09\"", "\"family\": \"Priest Family\", \"hero\": \"HERO_09\"", "an invalid family");
        Rejects("{ \"class\": \"WARRIOR\", \"deck\"", "{ \"class\": \"WIZARD\", \"deck\"", "an unknown class");
        Rejects("\"title\": \"LOOTA_Mage_22\", \"source\": \"fixture\",", "\"title\": \"LOOTA_Mage_22\", \"source\": \"fixture\", \"pool\": \"all\",",
            "an unknown bucket pool");
        Rejects("\"id\": \"rogue-a\"", "\"id\": \"rogue-a\", \"weight\": 0", "a boss weight below 1");
        Rejects("\"version\": 1,", "\"version\": 1, \"rerolls\": -1,", "a negative reroll limit");
        Rejects("\"version\": 1,", "\"version\": 1, \"rerolls\": 101,", "a reroll limit above 100");
        Rejects("\"version\": 1,", "\"version\": 1, \"draftStart\": -1,", "a negative draft");
        Rejects("\"version\": 1,", "\"version\": 1, \"draftStart\": 31,", "a draft above 30");
        string ascended = "\"version\": 1, " + AffixBlock + " " + AscensionBlock;
        Rejects("\"version\": 1,", ascended.Replace("\"playerHealthBase\"", "\"playerHealth\""), "an unknown Ascension key");
        Rejects("\"version\": 1,", ascended.Replace("{ \"level\": 2,", "{ \"level\": 3,"), "Ascension levels out of order");
        Rejects("\"version\": 1,", ascended.Replace("\"bossHealthPercent\": 25", "\"bossHealthPercent\": 501"), "a boss Health percent above 500");
        Rejects("\"version\": 1,", ascended.Replace("\"lootOptions\": 2", "\"lootOptions\": 0"), "no loot options");
        Rejects("\"version\": 1,", ascended.Replace("\"round\": 3, \"reward\": \"activeTreasure\"", "\"round\": 2, \"reward\": \"activeTreasure\""),
            "dropping a reward the round does not offer");
        Rejects("\"version\": 1,", ascended.Replace("\"bossRelicRounds\": [6, 7]", "\"bossRelicRounds\": [9]"), "a relic round past the last");
        Rejects("\"version\": 1,", "\"version\": 1, " + BossAffixBlock, "boss affixes without the affixes block");
        string bossAffixed = "\"version\": 1, " + AffixBlock + " " + BossAffixBlock;
        Rejects("\"version\": 1,", bossAffixed.Replace("\"points\": { \"common\": 1,", "\"points\": { \"cosmic\": 1,"), "a boss affix tier that is not a tier");
        Rejects("\"version\": 1,", bossAffixed.Replace("\"7\": { \"common\": 1,", "\"7\": { \"mythic\": 1,"), "a boss affix weight for a tier with no points");
        Rejects("\"version\": 1,", bossAffixed.Replace("\"1\": 2, \"2\": 4,", "\"1\": -2, \"2\": 4,"), "a negative boss affix budget");
        Rejects("\"version\": 1,", bossAffixed.Replace(", \"8\": 25 }", " }"), "a boss affix budget missing a round of the run");
        Rejects("\"version\": 1,", bossAffixed.Replace(", \"8\": 25 }", ", \"8\": 25, \"10\": 30 }"), "a boss affix budget with a gap");
        Rejects("\"version\": 1,", bossAffixed.Replace("\"points\": { \"common\": 1,", "\"points\": { \"common\": 0,"), "a boss affix tier that costs nothing");
        Rejects("\"version\": 1,", bossAffixed.Replace("\"weights\": { \"1\":", "\"weights\": { \"2\":"), "boss affix weights that do not start at round 1");
        Rejects("\"version\": 1,", bossAffixed.Replace("\"budget\":", "\"perRound\": {}, \"budget\":"), "the old per-round boss affix entries");
        Rejects("\"version\": 1,", ascended.Replace("{ \"fromRound\": 4, \"points\": 2 }", "{ \"fromRound\": 4, \"add\": { \"rare\": 1 } }"), "Ascension boss affixes as entries, not points");
        Rejects("\"version\": 1,", ascended.Replace("{ \"fromRound\": 4, \"points\": 2 }", "{ \"fromRound\": 4, \"points\": 0 }"), "Ascension adding no boss affix points");
        Rejects("\"version\": 1,", "\"version\": 1, " + AnomalyBlock.Replace("\"hostile\": [\"DALA_852\"]", "\"hostile\": [\"DALA_799\"]"), "a hostile anomaly outside the pool");
        Rejects("\"version\": 1,", "\"version\": 1, " + HeroPowerBlock.Replace("\"random\"", "\"maybe\""), "an unknown hero power pick");
        Rejects("\"version\": 1,", "\"version\": 1, " + HeroPowerBlock.Replace("\"MAGE\": [", "\"WIZARD\": ["), "hero powers of an unknown class");
        Rejects("\"id\": \"mage-final\",", "\"id\": \"mage-final\", \"core\": [\"EX1_572\"],", "a boss core card outside its deck");
        string affixed = "\"version\": 1, " + AffixBlock;
        const string curve = "\"chance\": [10, 15, 25, 35, 45, 55, 65, 75]";
        Rejects("\"version\": 1,", affixed.Replace(curve, "\"chance\": 0"), "an affix chance of 0");
        Rejects("\"version\": 1,", affixed.Replace(curve, "\"chance\": [0, 0]"), "an affix chance of 0 every round");
        Rejects("\"version\": 1,", affixed.Replace(curve, "\"chance\": [10, 101]"), "an affix chance above 100");
        Rejects("\"version\": 1,", affixed.Replace("\"mythic\": 3 }", "\"mythic\": 3, \"other\": 1 }"), "late tiers that are not the tiers");
        Rejects("\"version\": 1,", affixed.Replace("\"early\": 2, \"late\": 7", "\"early\": 7, \"late\": 7"), "a curve that does not move");
        Rejects("\"version\": 1,", affixed.Replace("\"mythic\": \"epic\"", "\"mythic\": \"cosmic\""), "folding into an unknown tier");
        Rejects("\"version\": 1,", affixed.Replace("\"tier\": \"legendary\"", "\"tier\": \"cosmic\""), "pity for an unknown tier");
        Rejects("\"version\": 1,", affixed.Replace("\"maxPerCard\": 3", "\"maxPerCard\": 3, \"exclusive\": [[\"taunt\", \"rush\"]]"), "affix families");
        Rejects("\"version\": 1,", affixed.Replace("\"common\": 80", "\"common\": -1"), "a negative tier weight");
        Rejects("\"id\": \"rogue-a\"", "\"id\": \"rogue-a\", \"health\": 0", "a boss Health below 1");
        Rejects("\"id\": \"rogue-a\"", "\"id\": \"rogue-a\", \"health\": 1001", "a boss Health above the engine's 1000");
        Rejects("\"title\": \"LOOTA_Mage_22\", \"source\": \"fixture\",", "\"title\": \"LOOTA_Mage_22\", \"source\": \"fixture\", \"excluded\": [\"ULD_003\"],",
            "an excluded card that is not in the bundle's list");
        Rejects("\"title\": \"LOOTA_Mage_22\",", "\"title\": \"LOOTA_Mage_22\", \"guaranteedCard\": \"ULD_003\",",
            "a guaranteed card outside its bucket");
        Rejects("\"title\": \"LOOTA_Mage_22\",", "\"title\": \"LOOTA_Mage_22\", \"chosenWeight\": 0,",
            "a chosen bucket weight below 1");
        Rejects("\"passive\": [", "\"repeatablePassives\": [\"CS2_022\"], \"passive\": [",
            "a repeatable passive outside the passive pool");
        Rejects("\"when\": \"allClasses\"", "\"when\": \"anyClass\"", "an unknown card back condition");
        Rejects("\"cardBack\": 119,", "\"cardBack\": 0,", "a card back id that is not positive");
        Rejects("{ \"when\": \"allClasses\", \"cardBack\": 119, \"source\": \"fixture\" }",
            "{ \"when\": \"allClasses\", \"cardBack\": 119, \"source\": \"fixture\" }, { \"when\": \"allClasses\", \"cardBack\": 119, \"source\": \"fixture\" }",
            "a card back listed twice");
        int rewardsAt = fixture.IndexOf("\"cardBackRewards\"", StringComparison.Ordinal);
        int cut = rewardsAt < 0 ? -1 : fixture.LastIndexOf(',', rewardsAt);
        Check(cut > 0 && RunDefinition.Parse(fixture.Substring(0, cut) + "}").CardBackRewards.Count == 0, "parser: cardBackRewards is optional");
        Rejects("\"when\": \"allClasses\"", "\"when\": \"bonusChallenge\"", "bonusChallenge card back requires bonusChallenge block");
        Rejects("\"wing\": 1644,", "\"wing\": 1644, \"extraWings\": [1644],", "extraWings duplicating main wing");
        Rejects("\"passive\": [\"CS2_182\"", "\"locked\": [\"NOT_IN_POOL\"], \"passive\": [\"CS2_182\"", "locked treasure missing from pools");
        Rejects("\"passive\": [\"CS2_182\"", "\"passiveByClass\": { \"UNKNOWN\": [] }, \"passive\": [\"CS2_182\"", "passiveByClass unknown class");
    }

    // remix.8.3 balance lines (RunTelemetry): one JSON object on one line after its tag, as remix/tools/log_triage.py reads it.
    private static void Telemetry()
    {
        var fight = new RunFightRecord {
            Mode = "loot", Seed = 1001, Class = "MAGE", Round = 2, Boss = "test-boss", BossName = "Name \"with\" quotes\\\nand a break",
            Ascension = 2, Result = RunTelemetry.FightResult(RunFightResult.Won, false), Turns = 9, GameTurns = 17,
            HpStart = 20, ArmorStart = 0, HpEnd = 4, ArmorEnd = 3, BossHpStart = 30, BossHpEnd = 0, Deck = 14, Relics = 1, Affixed = 3,
            DamageTaken = 31, Healed = 12, ArmorGained = 6, HpLow = 2,
            Golden = 1, Anomaly = null, Seconds = 123.456,
        };
        string line = RunTelemetry.FightLine(fight);
        Check(line == "RUN_FIGHT_SUMMARY {\"mode\":\"loot\",\"seed\":1001,\"class\":\"MAGE\",\"round\":2,\"boss\":\"test-boss\","
            + "\"bossName\":\"Name \\\"with\\\" quotes\\\\\\u000aand a break\",\"asc\":2,\"result\":\"win\",\"turns\":9,\"gameTurns\":17,"
            + "\"hpStart\":20,\"armorStart\":0,\"hpEnd\":4,\"armorEnd\":3,\"bossHpStart\":30,\"bossHpEnd\":0,"
            + "\"damageTaken\":31,\"healed\":12,\"armorGained\":6,\"hpLow\":2,\"deck\":14,\"relics\":1,"
            + "\"affixed\":3,\"golden\":1,\"anomaly\":null,\"seconds\":123.5}", "telemetry: the fight line, field by field: " + line);
        Check(!line.Contains("\n") && !line.Contains("\r"), "telemetry: a fight line stays on one line");
        var parsed = MiniJSON.Json.Deserialize(line.Substring(RunTelemetry.FightTag.Length + 1)) as Dictionary<string, object>;
        Check(parsed != null && (string)parsed["bossName"] == fight.BossName && Convert.ToInt64(parsed["seed"]) == 1001,
            "telemetry: the fight line parses back as JSON");
        // remix 8.23: the playlog file's line keeps the log line's fields and adds the file-only ones.
        fight.NodeKind = "Elite"; fight.Version = "8.23"; fight.Time = "2026-12-11T10:00:00.0000000Z"; fight.BossMana = 3;
        fight.BossRelics = new List<string> { "relic-b" }; fight.PlayerRelics = new List<string> { "relic-p1", "relic-p2" };
        fight.TurnLog = new List<RunTurnRecord> { new RunTurnRecord { Turn = 1, Side = 1, Mana1 = 1, Mana2 = 3, Hand1 = 4, Hand2 = 5, Played = 1, DamageTo1 = 0, DamageTo2 = 2 } };
        string playlog = RunTelemetry.FightJson(fight);
        var file = MiniJSON.Json.Deserialize(playlog) as Dictionary<string, object>;
        Check(!playlog.Contains("\n") && file != null && (string)file["nodeKind"] == "Elite" && Convert.ToInt64(file["seed"]) == 1001
            && Convert.ToInt64(file["bossMana"]) == 3 && ((List<object>)file["playerRelics"]).Count == 2 && (string)((List<object>)file["bossRelics"])[0] == "relic-b"
            && Convert.ToInt64(((Dictionary<string, object>)((List<object>)file["turnLog"])[0])["dmgTo2"]) == 2,
            "telemetry: the playlog fight line is one JSON line with the log fields and the file-only ones: " + playlog);
        Check(RunTelemetry.FightJson(new RunFightRecord()).Contains("\"turnLog\":[]") && RunTelemetry.RunJson(new RunSummaryRecord { RelicIds = new List<string> { "r" } }).Contains("\"relicIds\":[\"r\"]"),
            "telemetry: empty and filled lists in the playlog lines");
        string run = RunTelemetry.RunLine(new RunSummaryRecord {
            Mode = "loot", Seed = 1001, Class = "MAGE", Result = RunTelemetry.RunResult(RunStatus.Retired), Rounds = 3, BossesDefeated = 2,
            Ascension = 2, Fights = 2, Turns = 30, Seconds = 1500, Deck = 17, Relics = 1,
        });
        Check(run == "RUN_SUMMARY {\"mode\":\"loot\",\"seed\":1001,\"class\":\"MAGE\",\"result\":\"abandoned\",\"rounds\":3,\"bossesDefeated\":2,"
            + "\"asc\":2,\"fights\":2,\"turns\":30,\"seconds\":1500.0,\"deck\":17,\"relics\":1}", "telemetry: the run line: " + run);

        Check(RunTelemetry.FightResult(RunFightResult.Lost, false) == "loss" && RunTelemetry.FightResult(RunFightResult.Lost, true) == "concede"
            && RunTelemetry.FightResult(RunFightResult.Tied, false) == "tie" && RunTelemetry.FightResult(RunFightResult.Won, true) == "win",
            "telemetry: fight results");
        Check(RunTelemetry.RunResult(RunStatus.Won) == "won" && RunTelemetry.RunResult(RunStatus.Lost) == "lost"
            && RunTelemetry.RunResult(RunStatus.Active) == "active", "telemetry: run results");
        Check(RunTelemetry.PlayerTurns(17, true) == 9 && RunTelemetry.PlayerTurns(17, false) == 8 && RunTelemetry.PlayerTurns(16, true) == 8
            && RunTelemetry.PlayerTurns(0, false) == 0, "telemetry: the player's own turns");
        var state = new RunState { Status = RunStatus.Active, BossesDefeated = 2, Deck = new List<string> { "A", "A", "A", "B", "C" } };
        // remix 8.15: per copy; the golden count follows the copies (RunCopies).
        RunCopies.Of(state, "A")[0].Affixes.Add("taunt");
        RunCopies.Of(state, "A")[1].Affixes.Add("rush");
        RunCopies.Of(state, "A")[0].Golden = RunCopies.Of(state, "A")[1].Golden = true;
        Check(RunTelemetry.AffixedCards(state) == 2, "telemetry: affixed copies count only copies with an affix");
        Check(RunTelemetry.GoldenCards(state) == 2, "telemetry: golden copies count only cards in the deck");
        Check(RunTelemetry.RoundsReached(state) == 3, "telemetry: an active or lost run reached the round after its wins");
        state.Status = RunStatus.Won;
        state.BossesDefeated = 8;
        Check(RunTelemetry.RoundsReached(state) == 8, "telemetry: a won run reached its last round");
        Check(RunTelemetry.AffixedCards(null) == 0 && RunTelemetry.GoldenCards(null) == 0 && RunTelemetry.RoundsReached(null) == 0,
            "telemetry: no run, no counts");
    }
}
