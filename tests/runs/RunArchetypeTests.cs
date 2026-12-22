using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using SabberStoneCore.Enums;
using EngineCard = SabberStoneCore.Model.Card;
using EngineCards = SabberStoneCore.Model.Cards;

// remix 8.31: the card offers follow the archetype the run deck builds ("archetypes", plugin/Runs/RunArchetypes.cs and
// RunEngineArchetypes.cs), on the shipped Dungeon Run with the remix's key-card table (remix/pool/archetypes.json) and tags
// read from the engine (a minion's tribe, spells, Battlecry, Deathrattle). A deck of a tribe sees more of it, a key card brings
// its support into every offer, one option always stays off the deck's archetype, a deck that builds nothing draws as before.
// Program.Main calls Run and adds the checks to its count.
internal static class RunArchetypeTests
{
    private static int checks;

    private static void Check(bool condition, string message)
    {
        if (!condition) throw new InvalidOperationException("FAIL: archetypes: " + message);
        checks++;
    }

    private static void Throws<T>(Action action, string message) where T : Exception
    {
        try { action(); }
        catch (T) { checks++; return; }
        throw new InvalidOperationException("FAIL: archetypes: " + message + " (no " + typeof(T).Name + ")");
    }

    private static string Read(params string[] parts) => File.ReadAllText(Path.Combine(new[] { AppContext.BaseDirectory }.Concat(parts).ToArray()));

    private static EngineCard Find(string id)
    {
        try { return EngineCards.FromId(id); }
        catch (KeyNotFoundException) { return null; }
    }

    private static readonly Dictionary<Race, string> Tribes = new Dictionary<Race, string> {
        { Race.BEAST, "beast" }, { Race.DRAGON, "dragon" }, { Race.MURLOC, "murloc" }, { Race.PIRATE, "pirate" }, { Race.DEMON, "demon" },
        { Race.ELEMENTAL, "elemental" }, { Race.MECHANICAL, "mech" }, { Race.TOTEM, "totem" } };

    // The tags the test gives a card, from what the engine knows of it (the remix's come from its curation).
    internal static List<string> TagsOf(EngineCard card)
    {
        var tags = Tribes.Where(t => card.Type == CardType.MINION && card.IsRace(t.Key)).Select(t => t.Value).ToList();
        if (card.Type == CardType.SPELL) tags.Add("spell");
        if (card[GameTag.BATTLECRY] > 0) tags.Add("battlecry");
        if (card[GameTag.DEATHRATTLE] > 0) tags.Add("deathrattle");
        return tags;
    }

    // The shipped Dungeon Run, with rerolls to draw an offer again and the remix's archetypes (or none: the run as before).
    // offerRules: with the 8.53 rules of the remix's file ("offers", the exact typeMix; RunOffers853Tests), else the archetypes alone,
    // as a definition without those fields has them.
    internal static RunDefinition Definition(bool archetypes, Action<Dictionary<string, object>> change = null, bool offerRules = false)
    {
        var root = (Dictionary<string, object>)MiniJSON.Json.Deserialize(Read("data", "runs", "loot-v1.json"));
        root["rerollsPerOffer"] = 1L;
        if (archetypes)
        {
            var block = (Dictionary<string, object>)MiniJSON.Json.Deserialize(Read("remix", "archetypes.json"));
            var cards = new MiniJSON.JsonNode();
            foreach (object bucket in (List<object>)root["buckets"])
                foreach (object id in (List<object>)((Dictionary<string, object>)bucket)["cards"])
                {
                    EngineCard card = Find((string)id);
                    if (card != null && !cards.ContainsKey(card.Id)) { var tags = new MiniJSON.JsonList(); tags.AddRange(TagsOf(card)); cards[card.Id] = tags; }
                }
            // A quest is tagged with its requirement by its curation (remix/pool/picks): Unite the Murlocs, Murlocs.
            cards["UNG_942"] = new MiniJSON.JsonList { "quest", "murloc", "spell" };
            block["cards"] = cards;
            if (!offerRules)
            {
                block.Remove("offers");
                block.Remove("needs");
                block["typeMix"] = new MiniJSON.JsonNode { { "minDeck", 8L }, { "share", 25L }, { "chance", 50L } };
            }
            root["archetypes"] = block;
        }
        change?.Invoke(root);
        return RunDefinition.Parse(MiniJSON.Json.Serialize(root));
    }

    // The offer of `kind` a run of the class with this deck draws at this seed (drawn as a reroll draws it: the offer's own rules).
    internal static RunOffer Offer(RunEngine engine, string cls, IEnumerable<string> deck, RunRewardKind kind, long seed, int beaten = 0)
    {
        RunState state = engine.Start(cls, Hero(engine, cls), seed);
        state.Deck = deck.ToList();
        state.BossesDefeated = beaten;
        state.Copies.Clear();
        RunCopies.Sync(state);
        state.PendingRewards.Clear();
        state.Offer = new RunOffer { Kind = kind };
        state.Rerolls = state.OfferRerolls = 0;
        engine.Reroll(state);
        return state.Offer;
    }

    private static string Hero(RunEngine engine, string cls) => "HERO_08";

    private static RunState Holding(RunEngine engine, string cls, IEnumerable<string> deck)
    {
        RunState state = engine.Start(cls, Hero(engine, cls), 1);
        state.Deck = deck.ToList();
        return state;
    }

    internal static int Run(Func<string, bool> playable, Func<string, bool> labelled, Func<string, IEnumerable<string>> classCards)
    {
        checks = 0;
        RunDefinition plainDefinition = Definition(false), definition = Definition(true);
        RunEngine Engine(RunDefinition d) => new RunEngine(RunAdmission.Evaluate(d, playable, labelled, classCards, RunAffixCards.Engine), allowIncomplete: true);
        RunEngine plain = Engine(plainDefinition), leaning = Engine(definition);
        RunArchetypes archetypes = definition.Remix.Archetypes;

        // ---- The block ----
        Check(plainDefinition.Remix.Archetypes == null && archetypes != null && definition.Remix.Any && archetypes.Keys.Count >= 30
            && archetypes.WeightOf("dragon") == 3 && archetypes.WeightOf("battlecry") == 0 && archetypes.WeightOf("spell") == 0
            && archetypes.WeightOf("token") == 2 && archetypes.WeightOf("nothing") == 0 && archetypes.MinStrength == 6,
            "the definition's block: the key cards, the tags' weights (a tribe 3; remix 8.46: Spell and the broad ones such as Battlecry 0) "
            + "and the strength an archetype needs (8.46: 6, two cards of a tribe)");
        Throws<InvalidDataException>(() => Definition(true, r => ((Dictionary<string, object>)r["archetypes"])["minStrenght"] = 3L), "a misspelt key is refused");
        Throws<InvalidDataException>(() => Definition(true, r => ((Dictionary<string, object>)((List<object>)((Dictionary<string, object>)r["archetypes"])["keys"])[0])["support"]
            = new MiniJSON.JsonNode { { "keyword", "taunt" } }), "a keyword other than battlecry or deathrattle is refused");
        Throws<InvalidDataException>(() => Definition(true, r => ((Dictionary<string, object>)((List<object>)((Dictionary<string, object>)r["archetypes"])["keys"])[0])["key"]
            = new MiniJSON.JsonNode { { "text", "(" } }), "a broken pattern is refused");
        Throws<InvalidDataException>(() => Definition(true, r => ((Dictionary<string, object>)((List<object>)((Dictionary<string, object>)r["archetypes"])["keys"])[0])["key"]
            = new MiniJSON.JsonNode { { "fresh", true } }), "\"fresh\" is no key rule");

        // ---- A deck that builds nothing draws as before ----
        int same = 0;
        for (long seed = 1; seed <= 40; seed++)
        {
            foreach (RunRewardKind kind in new[] { RunRewardKind.Loot, RunRewardKind.CardPick, RunRewardKind.LootPick })
            {
                string a = string.Join(",", Offer(plain, "MAGE", new string[0], kind, seed).Options.SelectMany(o => o.Cards));
                string b = string.Join(",", Offer(leaning, "MAGE", new string[0], kind, seed).Options.SelectMany(o => o.Cards));
                Check(a == b, "an empty deck draws as before (" + kind + ", seed " + seed + ")");
                same++;
            }
        }
        var mixed = leaning.Admission.PickPool("MAGE").Where(id => Find(id) != null).GroupBy(id => TagsOf(Find(id)).FirstOrDefault() ?? "").SelectMany(g => g.Take(1)).Take(8).ToList();
        Check(leaning.ArchetypeProfile(Holding(leaning, "MAGE", mixed)) == null || leaning.ArchetypeProfile(Holding(leaning, "MAGE", mixed)).Active.Count == 0,
            "a deck of one card of each tag builds no archetype");

        // ---- A deck of a tribe sees more of it ----
        string Tribe(string cls, string tag) => tag;
        var classes = plainDefinition.Classes.Select(c => c.Class).ToList();
        string dragonClass = classes.OrderByDescending(c => leaning.Admission.PickPool(c).Count(id => Find(id)?.IsRace(Race.DRAGON) == true)).First();
        var dragons = leaning.Admission.PickPool(dragonClass).Where(id => Find(id)?.Type == CardType.MINION && Find(id).IsRace(Race.DRAGON)).ToList();
        var others = leaning.Admission.PickPool(dragonClass).Where(id => Find(id) != null && TagsOf(Find(id)).Count == 0).ToList();
        Check(dragons.Count >= 8 && others.Count >= 6, dragonClass + " has dragons to offer (" + dragons.Count + ") and untagged cards (" + others.Count + ")");
        var summary = new List<string>();
        var dragonDeck = dragons.Take(4).Concat(others.Take(6)).ToList();
        RunDeckProfile profile = leaning.ArchetypeProfile(Holding(leaning, dragonClass, dragonDeck));
        Check(profile != null && profile.Dominant == "dragon" && profile.Strength["dragon"] == 12 && profile.Weight(dragons[5]) > profile.Weight(others[7]),
            "four dragons make Dragon the deck's archetype, and a dragon weighs more than a card of no tag");
        // remix 8.34: what the plate under an offered card shows is what leaned it (RunDeckProfile.LeaningTags), with the deck's
        // cards of the tag (Count).
        Check(profile.Count["dragon"] == 4 && profile.LeaningTags(dragons[5]).FirstOrDefault() == "dragon" && profile.LeaningTags(others[7]).Count == 0,
            "a dragon offered to four dragons is leaned by Dragon (4 deck cards); a card of no tag by nothing");
        foreach (RunRewardKind kind in new[] { RunRewardKind.CardPick, RunRewardKind.LootPick, RunRewardKind.Loot })
        {
            int plainDragons = 0, leaningDragons = 0, plainCards = 0, leaningCards = 0;
            for (long seed = 1; seed <= 300; seed++)
            {
                var p = Offer(plain, dragonClass, dragonDeck, kind, seed).Options.SelectMany(o => o.Cards).ToList();
                var l = Offer(leaning, dragonClass, dragonDeck, kind, seed).Options.SelectMany(o => o.Cards).ToList();
                plainDragons += p.Count(dragons.Contains); plainCards += p.Count;
                leaningDragons += l.Count(dragons.Contains); leaningCards += l.Count;
            }
            double before = plainDragons / (double)plainCards, after = leaningDragons / (double)leaningCards;
            summary.Add(kind + " " + (before * 100).ToString("0") + "->" + (after * 100).ToString("0") + "%");
            Check(after >= before * 1.5 && after > before + 0.05, kind + ": a deck of dragons is offered clearly more dragons ("
                + (before * 100).ToString("0") + " % -> " + (after * 100).ToString("0") + " %)");
        }

        // ---- A key card brings its support into every offer ----
        const string cthun = "OG_280";
        bool CthunCard(string id) => id != cthun && ((Find(id)?.Text ?? "").Contains("C'Thun") || archetypes.TagsOf(id).Contains("cthun"));
        var druid = leaning.Admission.PickPool("DRUID").Where(id => Find(id) != null && id != cthun && !CthunCard(id)).ToList();
        Check(leaning.Admission.PickPool("DRUID").Count(CthunCard) >= 4, "the Druid's loot holds C'Thun's cultists");
        var cthunDeck = druid.Take(9).Concat(new[] { cthun }).ToList();
        RunDeckProfile held = leaning.ArchetypeProfile(Holding(leaning, "DRUID", cthunDeck));
        Check(held != null && held.Held.Any(h => h.Key.Id == "cthun") && held.Supports("OG_162") && !held.Supports(druid[0]) && held.Weight("OG_162") > held.Weight(druid[0]),
            "a deck with C'Thun holds its key card, and a cultist supports it and weighs more");
        int plainShown = 0;
        for (long seed = 1; seed <= 120; seed++)
            foreach (RunRewardKind kind in new[] { RunRewardKind.CardPick, RunRewardKind.LootPick, RunRewardKind.Loot, RunRewardKind.Draft })
            {
                RunOffer offer = Offer(leaning, "DRUID", cthunDeck, kind, seed);
                Check(offer.Options.Any(o => o.Cards.Any(CthunCard)), "with C'Thun every offer shows a cultist (" + kind + ", seed " + seed + ": "
                    + string.Join(" / ", offer.Options.Select(o => string.Join(",", o.Cards))) + ")");
                Check(offer.Options.Count < 2 || offer.Options.Any(o => o.Cards.Count(held.OnArchetype) * 2 <= o.Cards.Count),
                    "one option stays off the deck's archetype (" + kind + ", seed " + seed + ")");
                Check(kind != RunRewardKind.CardPick && kind != RunRewardKind.Draft || offer.Options.All(o => !cthunDeck.Contains(o.Cards[0]))
                    && offer.Options.Select(o => o.Cards[0]).Distinct().Count() == offer.Options.Count, "a single pick still shows different cards the deck does not hold");
                if (Offer(plain, "DRUID", cthunDeck, kind, seed).Options.Any(o => o.Cards.Any(CthunCard))) plainShown++;
            }
        Check(plainShown < 4 * 120, "without the archetypes a cultist is not always there (" + plainShown + " of " + 4 * 120 + ")");

        // A deck all of one archetype still gets an option off it.
        var cultists = leaning.Admission.PickPool("DRUID").Where(CthunCard).ToList();
        var allIn = cultists.Concat(new[] { cthun }).ToList();
        RunDeckProfile deep = leaning.ArchetypeProfile(Holding(leaning, "DRUID", allIn));
        for (long seed = 1; seed <= 60; seed++)
            foreach (RunRewardKind kind in new[] { RunRewardKind.LootPick, RunRewardKind.Loot })
            {
                RunOffer offer = Offer(leaning, "DRUID", allIn, kind, seed);
                Check(offer.Options.Any(o => o.Cards.Count(deep.OnArchetype) * 2 <= o.Cards.Count), "a deck all in on C'Thun still sees an option off it ("
                    + kind + ", seed " + seed + ")");
            }

        // The reverse: cultists without C'Thun call for C'Thun.
        var calling = druid.Take(6).Concat(cultists.Take(4)).ToList();
        RunDeckProfile wanting = leaning.ArchetypeProfile(Holding(leaning, "DRUID", calling));
        Check(wanting != null && wanting.Wanted.Any(w => w.Key.Id == "cthun") && wanting.Weight(cthun) > wanting.Weight(druid[7]),
            "four cultists make C'Thun weigh more");
        int plainCthun = 0, leaningCthun = 0;
        for (long seed = 1; seed <= 300; seed++)
        {
            if (Offer(plain, "DRUID", calling, RunRewardKind.CardPick, seed).Options.Any(o => o.Cards[0] == cthun)) plainCthun++;
            if (Offer(leaning, "DRUID", calling, RunRewardKind.CardPick, seed).Options.Any(o => o.Cards[0] == cthun)) leaningCthun++;
        }
        Check(leaningCthun >= plainCthun * 2 && leaningCthun > plainCthun + 5, "C'Thun is offered more to a deck of cultists (" + plainCthun + " -> " + leaningCthun + " of 300)");

        // ---- remix 8.37: a card the deck already holds comes back less (five Burrow Busters in an Excavate deck) ----
        // Its weight falls over 1 + its copies, so the deck still leans to its archetype, with other cards of it.
        string again = cultists[0];
        var noCopy = druid.Take(9).Concat(new[] { cthun }).ToList();
        var threeCopies = druid.Take(6).Concat(new[] { cthun, again, again, again }).ToList();
        RunDeckProfile none = leaning.ArchetypeProfile(Holding(leaning, "DRUID", noCopy));
        RunDeckProfile three = leaning.ArchetypeProfile(Holding(leaning, "DRUID", threeCopies));
        Check(none.Copies(again) == 0 && three.Copies(again) == 3 && three.Supports(again) && three.Weight(again) * 3 < none.Weight(again)
            && three.Weight(cultists[1]) == none.Weight(cultists[1]),
            "three copies of a cultist weigh it a quarter (" + none.Weight(again) + " -> " + three.Weight(again) + "); another cultist keeps its weight");
        int offeredNone = 0, offeredThree = 0, cultNone = 0, cultThree = 0, cardsNone = 0, cardsThree = 0, cultPlain = 0, cardsPlain = 0;
        for (long seed = 1; seed <= 300; seed++)
            foreach (RunRewardKind kind in new[] { RunRewardKind.LootPick, RunRewardKind.Loot })
            {
                var a = Offer(leaning, "DRUID", noCopy, kind, seed).Options.SelectMany(o => o.Cards).ToList();
                var b = Offer(leaning, "DRUID", threeCopies, kind, seed).Options.SelectMany(o => o.Cards).ToList();
                var p = Offer(plain, "DRUID", threeCopies, kind, seed).Options.SelectMany(o => o.Cards).ToList();
                offeredNone += a.Count(c => c == again); offeredThree += b.Count(c => c == again);
                cultNone += a.Count(CthunCard); cardsNone += a.Count;
                cultThree += b.Count(CthunCard); cardsThree += b.Count;
                cultPlain += p.Count(CthunCard); cardsPlain += p.Count;
            }
        double shareNone = cultNone / (double)cardsNone, shareThree = cultThree / (double)cardsThree, sharePlain = cultPlain / (double)cardsPlain;
        string repeat = again + " offered " + offeredNone + " -> " + offeredThree + " of 600 offers; cultists " + (shareNone * 100).ToString("0") + " % -> "
            + (shareThree * 100).ToString("0") + " % (no archetypes " + (sharePlain * 100).ToString("0") + " %)";
        Check(offeredNone >= 30 && offeredThree * 2 <= offeredNone, "a cultist the deck holds three of is offered far less: " + repeat);
        Check(shareThree >= shareNone * 0.8 && shareThree >= sharePlain * 1.5, "the offers still lean to C'Thun with other cultists: " + repeat);

        // ---- Key-card rules ----
        RunKeyCard Key(string id) => archetypes.Keys.Single(k => k.Id == id);
        IRunAffixCards cards = RunAffixCards.Engine;
        bool IsKey(string id, string card) => Key(id).Key.Matches(archetypes, cards, card, new string[0], null);
        Check(IsKey("cthun", "OG_280") && IsKey("cthun", "BE_013") && !IsKey("cthun", "OG_283") && IsKey("highlander", "LOE_011") && !IsKey("highlander", "OG_118")
            && IsKey("shudderwock", "GIL_820") && IsKey("nzoth", "OG_133") && IsKey("yogg", "BE_009") && IsKey("genn", "GIL_692") && IsKey("lackey", "DAL_417"),
            "the key cards by id and by name (C'Thun's Chosen is a cultist, Renounce Darkness no Reno)");
        bool ByName(string id, string card) => Key(id).Key.Rules.Where(r => r.Name != null).Any(r => r.Matches(archetypes, cards, card, new string[0], null));
        Check(((IRunCardNames)cards).NameOf("OG_280") == "C'Thun" && ByName("cthun", "OG_280") && ByName("cthun", "BE_013") && !ByName("cthun", "OG_283")
            && ByName("shudderwock", "GIL_820") && ByName("galakrond", "DRG_600") && ByName("highlander", "CFM_621") && ByName("nzoth", "OG_133"),
            "the key cards by their English name too (a card added on another branch counts once merged)");
        RunDeckProfile reno = leaning.ArchetypeProfile(Holding(leaning, "MAGE", mixed.Concat(new[] { "LOE_011" })));
        string inDeck = mixed[0], outOfDeck = leaning.Admission.PickPool("MAGE").First(id => !mixed.Contains(id) && Find(id) != null);
        Check(reno != null && reno.Weight(inDeck) == 1 && reno.Weight(outOfDeck) > RunArchetypes.Base - 1 && reno.Held.Single(h => h.Key.Id == "highlander").Key.Support.Broad,
            "Reno: a card the deck holds weighs least, a new one more (no duplicates)");
        RunDeckProfile genn = leaning.ArchetypeProfile(Holding(leaning, "MAGE", mixed.Concat(new[] { "GIL_692" })));
        string even = leaning.Admission.PickPool("MAGE").First(id => Find(id) != null && Find(id).Type != CardType.HERO && Find(id).Cost % 2 == 0);
        string odd = leaning.Admission.PickPool("MAGE").First(id => Find(id) != null && Find(id).Type != CardType.HERO && Find(id).Cost % 2 == 1);
        Check(genn != null && genn.Supports(even) && !genn.Supports(odd), "Genn Greymane: even-cost cards support it");
        RunDeckProfile quest = leaning.ArchetypeProfile(Holding(leaning, "SHAMAN", new[] { "UNG_942" }));
        Check(quest != null && quest.Held.Any(h => h.Key.Id == "quest-ung-942" && h.Key.Course == "quest") && quest.Supports("EX1_506"),
            "a quest asks for what its text says: Unite the Murlocs for Murlocs");
        // remix 8.34 (8.33: a Priest quest that asks for healing leaned the offers to healing cards, the plate said
        // "Deathrattle (1)"): a tag a held key card's support asks for leans the card, below the deck's archetypes' strength.
        Check(quest.LeaningTags("EX1_506").SequenceEqual(new[] { "murloc", "quest" }) && quest.Count["murloc"] == 1 && quest.Strength["murloc"] < archetypes.MinStrength,
            "the quest's own tag (Murloc) is what leans a murloc, though one card is no archetype of the deck");
        Check(same == 120, "checked the plain draws");
        string shape = Shape(leaning, archetypes, dragonClass, dragons, others) + "; " + Base(leaning, archetypes);
        Check(Keys846(leaning, archetypes) > 0, "the 8.46 key cards");
        Check(Starship847(leaning) > 0, "the 8.47 Starship plate");
        Console.WriteLine("archetypes 8.31: " + dragonClass + " dragons offered to 4 dragons " + string.Join(", ", summary) + "; a cultist without C'Thun's leaning in "
            + plainShown + " of 480 offers; C'Thun offered to 4 cultists " + plainCthun + "->" + leaningCthun + " of 300; 8.37 copies: " + repeat
            + "; 8.46 " + shape);
        return checks;
    }

    // remix 8.46: the new key cards (the user: Erkh and Tekahn for Lackeys, Thrall, Deathseer and Master of Evolution for Evolve,
    // Grommash and Frothing Berserker for Ira) and what they push.
    private static int Keys846(RunEngine leaning, RunArchetypes archetypes)
    {
        IRunAffixCards cards = RunAffixCards.Engine;
        RunKeyCard Key(string id) => archetypes.Keys.Single(k => k.Id == id);
        bool IsKey(string id, string card) => Key(id).Key.Matches(archetypes, cards, card, new string[0], null);
        bool Supports(string id, string card) => Key(id).Support.Matches(archetypes, cards, card, new string[0], null);
        Check(IsKey("lackey", "DAL_417") && IsKey("lackey", "YOD_035") && IsKey("lackey", "ULD_168") && !IsKey("lackey", "EX1_506"),
            "Lackeys: Togwaggle, Grand Lackey Erkh and Dark Pharaoh Tekahn are its key cards");
        string lackeyGiver = EngineCards.All.First(c => c.Collectible && c.Type == CardType.MINION && c.Id != "YOD_035" && (c.Text ?? "").Contains("Lackey")).Id;
        Check(Supports("lackey", lackeyGiver) && !Supports("lackey", "EX1_506"), "a card that gives Lackeys (" + lackeyGiver + ") supports them; a murloc does not");
        Check(IsKey("evolve", "OG_328") && IsKey("evolve", "ICC_481") && !IsKey("evolve", "OG_027"),
            "Evolve: Master of Evolution and Thrall, Deathseer are its key cards (Evolve itself supports them)");
        Check(Supports("evolve", "OG_027") && Supports("evolve", "CFM_668") && Supports("evolve", "EX1_554") && !Supports("evolve", "CS2_032"),
            "Evolve pushes Evolve, Doppelgangster and a minion that leaves several bodies (Snake Trap), not Flamestrike");
        Check(IsKey("rage", "CORE_EX1_414") && IsKey("rage", "EX1_604") && Supports("rage", "EX1_400") && !Supports("rage", "EX1_506"),
            "Ira: Grommash and Frothing Berserker are its key cards; Whirlwind (damage to ALL minions) supports them");
        RunDeckProfile erkh = leaning.ArchetypeProfile(Holding(leaning, "ROGUE", new[] { "YOD_035" }));
        Check(erkh != null && erkh.Held.Any(h => h.Key.Id == "lackey") && erkh.Supports(lackeyGiver), "a deck with Erkh holds the Lackey key card");
        return checks;
    }

    // remix 8.47 (the user, live on 8.46: a deck of eight Starship pieces and no plate under any offered card): a card the Starship
    // key card's support takes by its text leans on "starship" even when its curation gave it no such tag (here the engine's tags
    // only: Battlecry, which weighs 0), and the plate counts the deck cards behind it. The user's own deck from that run.
    private static int Starship847(RunEngine leaning)
    {
        var deck = new[] { "SW_115", "VAC_301", "SC_413", "GDB_466", "SC_407", "GDB_104", "SC_406", "GDB_845", "SC_409", "GDB_107" };
        RunDeckProfile ships = leaning.ArchetypeProfile(Holding(leaning, "SHAMAN", deck));
        Check(ships != null && ships.Held.Any(h => h.Key.Id == "starship"), "a deck of Starship pieces holds the Starship key card");
        Check(ships.LeaningTags("GDB_101").FirstOrDefault() == "starship" && ships.LeaningTags("SC_405").FirstOrDefault() == "starship",
            "an offered Starship piece leans on Starship (" + string.Join(",", ships.LeaningTags("GDB_101")) + ")");
        Check(ships.CountOf("starship") >= 8, "the plate counts the deck's Starship cards (" + ships.CountOf("starship") + ")");
        Check(!ships.LeaningTags("CS2_032").Contains("starship"), "a card with nothing of a Starship does not lean on it");
        return checks;
    }

    // remix 8.89 (archetypes "classBase"): a Druid's offers show ramp more and more up to the third boss, then less, until the deck
    // holds two; no other class has a base.
    private static string Base(RunEngine leaning, RunArchetypes archetypes)
    {
        IRunAffixCards cards = RunAffixCards.Engine;
        Check(archetypes.ClassBase.Keys.SequenceEqual(new[] { "DRUID" }), "only the Druid has a class base");
        RunClassBase druid = archetypes.ClassBase["DRUID"];
        Check(new[] { "CS2_013", "EX1_169", "EX1_164" }.All(id => druid.IsBase(archetypes, cards, id)) && !druid.IsBase(archetypes, cards, "AT_043")
            && !druid.IsBase(archetypes, cards, "CS2_012"), "the Druid's base: Wild Growth, Innervate and Nourish; not Astral Communion nor Swipe");
        var deck = leaning.Admission.PickPool("DRUID").Where(id => !druid.IsBase(archetypes, cards, id)).Take(10).ToList();
        Check(druid.ChanceFor(archetypes, cards, deck, 0) == 15 && druid.ChanceFor(archetypes, cards, deck, 2) == 45 && druid.ChanceFor(archetypes, cards, deck, 7) == 15
            && druid.ChanceFor(archetypes, cards, deck.Concat(new[] { "CS2_013" }).ToList(), 2) == 45
            && druid.ChanceFor(archetypes, cards, deck.Concat(new[] { "CS2_013", "CS2_013" }).ToList(), 2) == 0, "the chance by bosses beaten, until the deck holds two");
        int Shown(int beaten, List<string> held) => Enumerable.Range(1, 400).Count(seed => Offer(leaning, "DRUID", held, RunRewardKind.LootPick, seed, beaten)
            .Options.Any(o => o.Cards.Any(card => druid.IsBase(archetypes, cards, card))));
        int draft = Shown(0, deck), second = Shown(2, deck), later = Shown(3, deck), has = Shown(2, deck.Concat(new[] { "CS2_013", "CS2_013" }).ToList());
        Check(second > draft + 40 && second > later + 40 && second < 320, "ramp comes more often up to the third boss, and is no promise: of 400 offers "
            + draft + " at the start, " + second + " after two bosses, " + later + " after three");
        return "Druid ramp in 400 offers: " + draft + " / " + second + " / " + later + ", with two held " + has;
    }

    // remix 8.46, the offers' shape (archetypes "boardClear" and "typeMix", RunEngineArchetypes.SteerShape): a deck with no board
    // clear after three bosses sees one in every card offer; a deck of minions offered only minions gets a spell now and then;
    // the plate under a card shows no broad filler (Spell, Battlecry) once those weigh nothing.
    private static string Shape(RunEngine leaning, RunArchetypes archetypes, string cls, List<string> dragons, List<string> others)
    {
        IRunAffixCards cards = RunAffixCards.Engine;
        Check(archetypes.BoardClear != null && archetypes.BoardClearAfter == 3 && archetypes.IsBoardClear(cards, "CS2_032") && archetypes.IsBoardClear(cards, "EX1_400")
            && archetypes.IsBoardClear(cards, "NEW1_021") && !archetypes.IsBoardClear(cards, "EX1_506") && !archetypes.IsBoardClear(cards, "CS2_029"),
            "a board clear: Flamestrike, Whirlwind, Doomsayer; not a murloc nor Fireball");
        var minions = leaning.Admission.PickPool(cls).Where(id => cards.TypeOf(id) == "MINION" && !archetypes.IsBoardClear(cards, id)).Take(12).ToList();
        Check(archetypes.WantsBoardClear(minions, cards, 3) && !archetypes.WantsBoardClear(minions, cards, 2)
            && !archetypes.WantsBoardClear(minions.Concat(new[] { "CS2_032" }).ToList(), cards, 5), "a deck wants a board clear from three bosses beaten, until it holds one");
        int clears = 0, offers = 0;
        for (long seed = 1; seed <= 60; seed++)
            foreach (RunRewardKind kind in new[] { RunRewardKind.CardPick, RunRewardKind.LootPick, RunRewardKind.Loot })
            {
                RunOffer early = Offer(leaning, cls, minions, kind, seed, beaten: 2), late = Offer(leaning, cls, minions, kind, seed, beaten: 3);
                bool lateClear = late.Options.Any(o => o.Cards.Any(card => archetypes.IsBoardClear(cards, card)));
                Check(lateClear, "after three bosses a deck with no board clear is offered one (" + kind + ", seed " + seed + ": "
                    + string.Join(" / ", late.Options.Select(o => string.Join(",", o.Cards))) + ")");
                if (early.Options.Any(o => o.Cards.Any(card => archetypes.IsBoardClear(cards, card)))) clears++;
                offers++;
            }
        Check(clears < offers, "before that, offers are drawn as they come (" + clears + " of " + offers + " showed one)");
        // A deck of minions: an offer of only minions gets a spell about MixChance percent of the time.
        Check(archetypes.LackingType(minions, cards) == "SPELL" && archetypes.LackingType(minions.Take(5).ToList(), cards) == null
            && archetypes.LackingType(minions.Take(6).Concat(Enumerable.Repeat("CS2_029", 6)).ToList(), cards) == null,
            "a deck of 8 cards or more with under a quarter spells lacks spells");
        int allMinions = 0, withSpell = 0;
        for (long seed = 1; seed <= 300; seed++)
        {
            RunOffer offer = Offer(leaning, cls, minions, RunRewardKind.CardPick, seed);
            if (offer.Options.All(o => cards.TypeOf(o.Cards[0]) == "MINION")) allMinions++;
            if (offer.Options.Count(o => cards.TypeOf(o.Cards[0]) == "SPELL") == 1) withSpell++;
        }
        // 8.53: the twelve minions hold a card that rewards spells, which leans the draw to them (the "-payoff" keys): fewer than before.
        Check(allMinions >= 5 && withSpell > 30, "a deck of minions still sees offers of only minions (" + allMinions + " of 300), and one with a spell ("
            + withSpell + ")");
        // The plate: a spell offered to a deck of spells is leaned by nothing now (no "Spell (N)").
        var spells = leaning.Admission.PickPool(cls).Where(id => cards.TypeOf(id) == "SPELL").Take(9).ToList();
        RunDeckProfile spellDeck = leaning.ArchetypeProfile(Holding(leaning, cls, spells.Take(8)));
        Check(spellDeck == null || spellDeck.LeaningTags(spells[8]).All(t => t != "spell" && t != "battlecry"),
            "eight spells make no Spell archetype: the plate under a spell says no \"Spell (8)\"");
        return "board clear after 3 bosses in " + offers + " of " + offers + " offers (" + clears + " before); minion deck: " + allMinions
            + " offers all minions, " + withSpell + " with a spell of 300";
    }
}
