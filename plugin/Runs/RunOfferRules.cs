using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;

// remix 8.53 (the user: the normal offers protect the class's identity and still let the player build any archetype): the rules
// of the run's free card offers (the draft, a loot bundle, a loot pick, a card pick), "offers" in the "archetypes" block
// (remix/pool/archetypes.json). RunEngineOfferRules.cs plays them. Absent: the offers as before. A field left out keeps the
// value below.
//   "copies": n                 no offer, nor the shop, shows a card the deck holds n copies of (a legendary: 1, MayAddCopy);
//   "ignoredRest", "ignoredOut" a card shown and not taken stays away for that many offers; ignored that many times, for good;
//   "openNeutrals": bool        with an active archetype, every neutral card of it in the definition, not only the class's;
//   "ownClassMin": n            with fewer own-class cards of the archetype than n, one class slot of the mix becomes free;
//   "classFirst": bool          an offer to a deck that builds an archetype has one of the class's own cards of it, while the pool has
//                               one (RunEngine.SteerClass);
//   "tools": [ tags ]           a spell or weapon with one of these tags, or any board clear, is taken for what it does: it neither
//                               starts nor moves the echo, nor counts as passing it or a key card over (RunEngine.IsTool);
//   "tech": rules               (RunCardMatch) minions that are tools too;
//   "bag": { "archetype", "need", "alone", "any" }  how many tokens of each the offers' bag has (RunEngineBag.cs), a multiple of three
//                               in all. Absent: no bag; "aloneNot": rules, the cards that are not good alone (they ask for something);
//   "otherClass": [ { "pool", "chance", "max" } ]  another class's card only when it is of the active archetype: the first row
//                               whose "pool" the hero's cards of it reach (its class's and the neutral ones) gives the percent
//                               of offers with one and how many such cards from offers the deck may hold. [] : never one;
//   "opening": n                the first draft offer's cards are of three archetypes that n of the class's own cards have. 0: as any;
//   "keyPasses": n              a held key card whose option is passed over n offers in a row no longer steers the offers, until a
//                               card of it is taken (RunEngineEcho.cs). 0: it always does;
//   "echo": { "chance", "passes" }  from the first card of an archetype taken, chance percent of the offers have an option of it
//                               until the deck has its strength; passed over, half; `passes` times, none (RunEngineEcho.cs). 0: off.
//   "follow": { "min", "also" }  the run leans only to the archetypes its class plays: those with "min" of the class's own cards, and
//                               those "also" gives it ({ tag: [classes] }, [] every class). A card of any other may come and be
//                               taken; nothing is pushed for it (RunEngine.Follows). Absent: to every archetype.
//                               "only": { tribe: [classes] }, computed by make_remix.py from "tribes": n, the classes with n cards of
//                               their own that reward the tribe: having its minions does not make it the class's (remix 8.64); and
//                               from "packages", those with a few cards of an expansion's closed set (Starship, Excavate), and
//                               from "own": { tag: n }, those with n cards of it ("big": mostly a cost; the Rogue has nine).
public sealed class RunOfferRules
{
    public int FollowMin;
    public IReadOnlyList<string> Tools = new string[0], Bag = new string[0];
    public RunCardMatch Tech, AloneNot;
    // remix 8.67, "asks", computed by make_remix.py: what a card may ask of the deck (the next Draenei, your weapon).
    public IReadOnlyList<RunAsk> Asks = new RunAsk[0];
    public IReadOnlyDictionary<string, IReadOnlyList<string>> FollowAlso = new Dictionary<string, IReadOnlyList<string>>(), FollowOnly = new Dictionary<string, IReadOnlyList<string>>();
    public int Copies = 2, IgnoredRest = 3, IgnoredOut = 2, OwnClassMin = 10, OpeningCards = 3, EchoChance = 100, EchoPasses = 2, KeyPasses = 2;
    public bool OpenNeutrals = true, ClassFirst;
    public IReadOnlyList<RunOtherClassStep> OtherClass = new[] {
        new RunOtherClassStep { Pool = 20, Chance = 10, Max = 2 }, new RunOtherClassStep { Pool = 10, Chance = 25, Max = 4 },
        new RunOtherClassStep { Pool = 0, Chance = 50, Max = 8 } };

    // What a hero with `pool` cards of the archetype to be offered gets of other classes; null: nothing.
    public RunOtherClassStep StepFor(int pool) => OtherClass.FirstOrDefault(s => pool >= s.Pool);

    private static readonly string[] Keys = { "about", "copies", "ignoredRest", "ignoredOut", "openNeutrals", "ownClassMin", "otherClass", "opening", "echo", "keyPasses", "follow", "classFirst", "tools", "tech", "bag", "aloneNot", "asks" };
    private static readonly string[] StepKeys = { "pool", "chance", "max" };

    internal static RunOfferRules Parse(IDictionary<string, object> row)
    {
        const string what = "archetypes.offers";
        string unknown = row.Keys.FirstOrDefault(k => !Keys.Contains(k));
        if (unknown != null) throw new InvalidDataException(what + ": unknown key \"" + unknown + "\"");
        var rules = new RunOfferRules();
        int Read(string key, int fallback, int min, int max) => row.ContainsKey(key) ? RunRemixOptions.Int(row, key, min, max, what) : fallback;
        rules.Copies = Read("copies", rules.Copies, 1, 30);
        rules.IgnoredRest = Read("ignoredRest", rules.IgnoredRest, 0, 100);
        rules.IgnoredOut = Read("ignoredOut", rules.IgnoredOut, 1, 100);
        rules.OwnClassMin = Read("ownClassMin", rules.OwnClassMin, 0, 1000);
        rules.OpenNeutrals = NpcWorldJson.Boolean(row, "openNeutrals", rules.OpenNeutrals);
        if (row.ContainsKey("tools")) rules.Tools = NpcWorldJson.Strings(row, "tools").ToList();
        if (row.TryGetValue("tech", out object tech) && tech != null) rules.Tech = RunCardMatch.Parse(tech, what + ".tech");
        if (row.TryGetValue("aloneNot", out object aloneNot) && aloneNot != null) rules.AloneNot = RunCardMatch.Parse(aloneNot, what + ".aloneNot");
        if (row.TryGetValue("asks", out object asksRow) && asksRow != null)
        {
            var asks = NpcWorldJson.Object(asksRow);
            rules.Asks = asks.Keys.Select(id =>
            {
                var ask = NpcWorldJson.Object(asks[id]);
                string bad = ask.Keys.FirstOrDefault(k => k != "cards" && k != "gives" && k != "classes" && k != "always");
                if (bad != null) throw new InvalidDataException(what + ".asks." + id + ": unknown key \"" + bad + "\"");
                HashSet<string> Ids(string key) => new HashSet<string>(ask.ContainsKey(key) ? NpcWorldJson.Strings(ask, key).ToList() : new List<string>(), StringComparer.Ordinal);
                return new RunAsk { Id = id, Cards = Ids("cards"), Gives = Ids("gives"), Classes = Ids("classes"), Always = Ids("always") };
            }).ToList();
        }
        if (row.TryGetValue("bag", out object bagRow) && bagRow != null)
        {
            var bag = NpcWorldJson.Object(bagRow);
            var kinds = new[] { RunEngine.BagArchetype, RunEngine.BagNeed, RunEngine.BagAlone, RunEngine.BagAny };
            string bad = bag.Keys.FirstOrDefault(k => !kinds.Contains(k));
            if (bad != null) throw new InvalidDataException(what + ".bag: unknown key \"" + bad + "\"");
            rules.Bag = kinds.SelectMany(k => Enumerable.Repeat(k, bag.ContainsKey(k) ? RunRemixOptions.Int(bag, k, 0, 30, what + ".bag") : 0)).ToList();
            if (rules.Bag.Count == 0 || rules.Bag.Count % RunAdmission.OfferSize != 0) throw new InvalidDataException(what + ".bag: its tokens must make whole offers of three.");
        }
        rules.ClassFirst = NpcWorldJson.Boolean(row, "classFirst", rules.ClassFirst);
        rules.OpeningCards = Read("opening", rules.OpeningCards, 0, 1000);
        rules.KeyPasses = Read("keyPasses", rules.KeyPasses, 0, 100);
        if (row.TryGetValue("echo", out object echoRow) && echoRow != null)
        {
            var echo = NpcWorldJson.Object(echoRow);
            string bad = echo.Keys.FirstOrDefault(k => k != "chance" && k != "passes");
            if (bad != null) throw new InvalidDataException(what + ".echo: unknown key \"" + bad + "\"");
            rules.EchoChance = RunRemixOptions.Int(echo, "chance", 0, 100, what + ".echo");
            rules.EchoPasses = RunRemixOptions.Int(echo, "passes", 1, 10, what + ".echo");
        }
        if (row.TryGetValue("follow", out object followRow) && followRow != null)
        {
            var follow = NpcWorldJson.Object(followRow);
            string bad = follow.Keys.FirstOrDefault(k => k != "min" && k != "also" && k != "only" && k != "tribes" && k != "own" && k != "packages");
            if (bad != null) throw new InvalidDataException(what + ".follow: unknown key \"" + bad + "\"");
            rules.FollowMin = RunRemixOptions.Int(follow, "min", 0, 1000, what + ".follow");
            IReadOnlyDictionary<string, IReadOnlyList<string>> Classes(string key)
            {
                if (!follow.TryGetValue(key, out object value) || value == null) return new Dictionary<string, IReadOnlyList<string>>();
                var map = NpcWorldJson.Object(value);
                return map.Keys.ToDictionary(tag => tag, tag => (IReadOnlyList<string>)NpcWorldJson.Strings(map, tag).ToList(), StringComparer.Ordinal);
            }
            rules.FollowAlso = Classes("also");
            rules.FollowOnly = Classes("only");
        }
        if (row.ContainsKey("otherClass"))
        {
            var steps = new List<RunOtherClassStep>();
            foreach (object item in NpcWorldJson.List(row, "otherClass"))
            {
                var step = NpcWorldJson.Object(item);
                string bad = step.Keys.FirstOrDefault(k => !StepKeys.Contains(k));
                if (bad != null) throw new InvalidDataException(what + ".otherClass: unknown key \"" + bad + "\"");
                steps.Add(new RunOtherClassStep {
                    Pool = RunRemixOptions.Int(step, "pool", 0, 10000, what + ".otherClass"),
                    Chance = RunRemixOptions.Int(step, "chance", 0, 100, what + ".otherClass"),
                    Max = RunRemixOptions.Int(step, "max", 0, 100, what + ".otherClass") });
            }
            if (steps.Select(s => s.Pool).Distinct().Count() != steps.Count) throw new InvalidDataException(what + ".otherClass: two rows have the same \"pool\".");
            rules.OtherClass = steps.OrderByDescending(s => s.Pool).ToList();
        }
        return rules;
    }
}

// A row of "asks" (RunOfferRules): the cards that ask for it, those that answer, the classes that play it and the ones that always have it.
public sealed class RunAsk
{
    public string Id;
    public HashSet<string> Cards, Gives, Classes, Always;
}

// A row of "otherClass" (RunOfferRules).
public sealed class RunOtherClassStep
{
    public int Pool, Chance, Max;
}

// What the run remembers of a card its offers showed and the player did not take (RunRemixState.Ignored): how many times, and
// the offers it still stays away from.
public sealed class RunIgnoredCard
{
    public int Times, Rest;
}
