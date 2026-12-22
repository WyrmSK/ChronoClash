using System.Text.RegularExpressions;
using EngineCards = SabberStoneCore.Model.Cards;

// remix 8.6: the lab on the save (LocalProfileRuns: BuyRunShopItem, ShowRunShop), paid in the run's gold since 12/12 (the run
// has no dust): crafting and disenchanting never touch the profile's gold or dust, and the visit's lab, its crafts and
// disenchants and the run's gold survive a reload. A save from before, with the run's dust, loads with it in gold.
internal static class RunLabProfileChecks
{
    static void Check(bool condition, string message) { if (!condition) throw new Exception(message); Console.WriteLine("PASS " + message); }

    static bool Playable(string id) { try { return EngineCards.FromId(id).Implemented; } catch (KeyNotFoundException) { return false; } }
    static bool Labelled(string id) { try { return EngineCards.FromId(id) != null; } catch (KeyNotFoundException) { return false; } }

    const string Affixes = "\"affixes\": { \"chance\": 100, \"maxPerCard\": 3, \"tiers\": { \"common\": 70, \"rare\": 25, \"epic\": 5 }, \"pools\": { "
        + "\"MINION\": { \"common\": [\"taunt\", \"rush\"], \"rare\": [\"divine-shield\"], \"epic\": [\"cost-2\"] }, "
        + "\"WEAPON\": { \"common\": [\"sharpened\"], \"rare\": [\"lifesteal\"], \"epic\": [\"poisonous\"] }, "
        + "\"SPELL\": { \"common\": [\"potent\"], \"rare\": [\"twinspell\"], \"epic\": [\"cost-1\"] } } },";
    const string Lab = "\"shop\": { \"gold\": { \"start\": 40 } }, \"lab\": {},";

    internal static void Run(string dir)
    {
        string text = File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "runs", "complete-run.json"));
        text = Regex.Replace(text, "(\"rewards\": \\[)([^\\]]+)\\]", m => m.Groups[1].Value + m.Groups[2].Value + ", \"lab\"]");
        RunDefinition definition = RunDefinition.Parse(text.Replace("\"version\": 1,", "\"version\": 1, " + Affixes + " " + Lab));
        var engine = new RunEngine(RunAdmission.Evaluate(definition, Playable, Labelled, null, RunAffixCards.Engine));
        Check(engine.Admission.IsReady, "run lab: the fixture with a lab is ready: " + string.Join("; ", engine.Admission.Problems()));
        string path = Path.Combine(dir, "run-lab-profile.xml");
        using (var profile = new LocalProfile(path))
        {
            profile.CommitChange(next => 0);
            long profileDust = profile.DustBalance, profileGold = profile.Gold;
            RunState state = profile.StartRun(engine, "MAGE", "HERO_08", 5);
            state = profile.ResolveRunFight(engine, profile.BeginRunFight(engine).Id, RunFightResult.Won);
            while (state.Offer != null && !engine.ShopOpen(state)) state = profile.ChooseRunReward(engine, 0);
            int won = 40 + definition.Remix.Shop.GoldFor(1);
            Check(engine.ShopOpen(state) && state.Remix.Shop.Lab && state.Remix.Shop.NoShop && state.Remix.Balance(RunCurrency.Gold) == won
                && state.Remix.Wallet.Keys.SequenceEqual(new[] { RunCurrency.Gold }) && profile.DustBalance == profileDust && profile.Gold == profileGold,
                "run lab: a win pays the run's gold and nothing else, never the profile's");
            state = profile.ShowRunShop(engine, RunShopTab.Disenchant);
            RunShopEntry gone = engine.ShopPage(state)[0];
            int deck = state.Deck.Count;
            state = profile.BuyRunShopItem(engine, 0);
            Check(gone.Currency == RunCurrency.Gold && state.Deck.Count == deck - 1 && state.Remix.Balance(RunCurrency.Gold) == won + gone.Price && state.Remix.Shop.Disenchanted == 1
                && profile.DustBalance == profileDust && profile.Gold == profileGold && File.ReadAllText(path).Contains("<Disenchanted>1</Disenchanted>"),
                "run lab: a disenchant pays the run's gold and is saved; the profile's gold and dust stay");
        }
        // A save from remix 8.6 to 12/12: the run held dust, and the open lab's cards were priced in it. It loads with the dust in
        // gold (2 dust are 1 gold, rounded up) and the cards priced in gold.
        string saved = File.ReadAllText(path);
        int goldSaved = int.Parse(Regex.Match(saved, "<Currency>gold</Currency>\\s*<Amount>(\\d+)</Amount>").Groups[1].Value);
        var crafts = new List<int>();
        string old = Regex.Replace(saved, "<Currency>gold</Currency>(\\s*)<Amount>\\d+</Amount>", m => "<Currency>dust</Currency>" + m.Groups[1].Value + "<Amount>" + (goldSaved * 2 + 1) + "</Amount>");
        old = Regex.Replace(old, "<LocalRunShopItem>.*?</LocalRunShopItem>", m => !m.Value.Contains("<Tab>Craft</Tab>") ? m.Value
            : Regex.Replace(Regex.Replace(m.Value, "<Currency>gold</Currency>", "<Currency>dust</Currency>"), "<Price>(\\d+)</Price>",
                p => { crafts.Add(int.Parse(p.Groups[1].Value)); return "<Price>" + int.Parse(p.Groups[1].Value) * 2 + "</Price>"; }), RegexOptions.Singleline);
        Check(old != saved && old.Contains("<Currency>dust</Currency>") && !Regex.IsMatch(old, "<Currency>gold</Currency>\\s*<Amount>") && crafts.Count > 0,
            "run lab: the older save holds the run's dust and lab cards priced in dust");
        File.WriteAllText(path, old);
        using (var profile = new LocalProfile(path))
        {
            RunState state = profile.RunOf(definition);
            Check(engine.ShopOpen(state) && state.Remix.Shop.Lab && state.Remix.Shop.NoShop && state.Remix.Shop.Disenchanted == 1
                && state.Remix.Shop.Tab != RunShopTab.Disenchant && !engine.ShopTabs(state).Contains(RunShopTab.Disenchant),
                "run lab: the visit and its disenchant survive a reload");
            Check(state.Remix.Wallet.Keys.SequenceEqual(new[] { RunCurrency.Gold }) && state.Remix.Balance(RunCurrency.Gold) == goldSaved + 1
                && state.Remix.Shop.Items.Where(i => i.Tab == RunShopTab.Craft).Select(i => i.Price).SequenceEqual(crafts)
                && state.Remix.Shop.Items.All(i => i.Currency == RunCurrency.Gold),
                "run lab: an older save's run dust loads as gold (2 dust are 1 gold, rounded up), and its lab cards priced in dust as gold");
            int gold = state.Remix.Balance(RunCurrency.Gold);
            state = profile.ShowRunShop(engine, RunShopTab.Craft);
            RunShopEntry craft = engine.ShopPage(state)[0];
            state = profile.BuyRunShopItem(engine, 0);
            Check(craft.Currency == RunCurrency.Gold && state.Deck.Contains(craft.Card) && state.Remix.Balance(RunCurrency.Gold) == gold - craft.Price
                && state.Remix.Shop.Crafted == 0 && state.Remix.Shop.Items.Any(i => i.Tab == RunShopTab.Craft && i.Card == craft.Card && i.Sold)
                && !File.ReadAllText(path).Contains("<Currency>dust</Currency>"),
                "run lab: a craft pays the run's gold, the card joins the deck, and the save keeps no dust (remix 8.43: no cap, the card sold)");
        }
        using (var profile = new LocalProfile(path))
        {
            RunState state = profile.RunOf(definition);
            Check(state.Remix.Shop.Items.Any(i => i.Tab == RunShopTab.Craft && i.Sold) && engine.ShopEntries(state, RunShopTab.Craft).All(e => !e.Item.Sold)
                && engine.ShopTabs(state).Contains(RunShopTab.Craft) == engine.ShopEntries(state, RunShopTab.Craft).Count > 0,
                "run lab: the craft survives a reload (its card sold, the others still on offer: remix 8.43, no cap)");
            state = profile.SkipRunReward(engine);
            Check(state.Offer == null && state.Remix.Shop == null && state.Remix.Balance(RunCurrency.Gold) > 0, "run lab: leaving keeps the gold for the run");
        }
    }
}
