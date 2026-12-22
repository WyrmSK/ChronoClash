using System.Text.RegularExpressions;
using EngineCards = SabberStoneCore.Model.Cards;

// remix 8.5: the run's gold and the run shop on the save (LocalProfileRuns: BuyRunShopItem, ShowRunShop, TurnRunShopPage).
// The run's gold is the run's: buying never touches the profile's gold, and the wallet, the stock, the page and the
// removal count survive a reload.
internal static class RunShopProfileChecks
{
    static void Check(bool condition, string message) { if (!condition) throw new Exception(message); Console.WriteLine("PASS " + message); }

    static void Reject(Action action, string message)
    {
        try { action(); }
        catch (Exception) { Console.WriteLine("PASS " + message); return; }
        throw new Exception(message + ": not refused");
    }

    static bool Playable(string id) { try { return EngineCards.FromId(id).Implemented; } catch (KeyNotFoundException) { return false; } }
    static bool Labelled(string id) { try { return EngineCards.FromId(id) != null; } catch (KeyNotFoundException) { return false; } }

    const string Affixes = "\"affixes\": { \"chance\": 100, \"maxPerCard\": 3, \"tiers\": { \"common\": 70, \"rare\": 25, \"epic\": 5 }, \"pools\": { "
        + "\"MINION\": { \"common\": [\"taunt\", \"rush\", \"lifesteal\", \"reinforced\"], \"rare\": [\"divine-shield\", \"windfury\", \"poisonous\"], \"epic\": [\"cost-2\"] }, "
        + "\"WEAPON\": { \"common\": [\"sharpened\", \"durability\"], \"rare\": [\"lifesteal\"], \"epic\": [\"poisonous\"] }, "
        + "\"SPELL\": { \"common\": [\"lifesteal\", \"potent\"], \"rare\": [\"twinspell\"], \"epic\": [\"cost-1\"] } } },";
    // win 12, perRound 2 (the defaults until 12/12; 18 and 2 until 8.53, 10 and 1 since): this check's numbers (3 + 12 + 2 = 17 gold) are its own.
    const string Shop = "\"shop\": { \"gold\": { \"start\": 3, \"win\": 12, \"perRound\": 2 } },";

    internal static void Run(string dir)
    {
        string text = File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "runs", "complete-run.json"));
        text = Regex.Replace(text, "(\"rewards\": \\[)([^\\]]+)\\]", m => m.Groups[1].Value + m.Groups[2].Value + ", \"shop\"]");
        RunDefinition definition = RunDefinition.Parse(text.Replace("\"version\": 1,", "\"version\": 1, \"tripleMerge\": true, " + Affixes + " " + Shop));
        var engine = new RunEngine(RunAdmission.Evaluate(definition, Playable, Labelled, null, RunAffixCards.Engine));
        Check(engine.Admission.IsReady, "run shop: the fixture with a shop is ready: " + string.Join("; ", engine.Admission.Problems()));
        string path = Path.Combine(dir, "run-shop-profile.xml");
        string targets = null;
        using (var profile = new LocalProfile(path))
        {
            profile.CommitChange(next => 0);
            int profileGold = profile.Gold;
            RunState state = profile.StartRun(engine, "MAGE", "HERO_08", 5);
            Check(state.Remix.Balance(RunCurrency.Gold) == 3 && File.ReadAllText(path).Contains("<Wallet>"), "run shop: the run's starting gold is written with the run");
            state = profile.ResolveRunFight(engine, profile.BeginRunFight(engine).Id, RunFightResult.Won);
            while (state.Offer != null && state.Offer.Kind != RunRewardKind.Shop) state = profile.ChooseRunReward(engine, 0);
            Check(engine.ShopOpen(state) && state.Remix.Balance(RunCurrency.Gold) == 3 + 12 + 2 && profile.Gold == profileGold,
                "run shop: a win pays the run's gold, never the profile's");
            Reject(() => profile.BeginRunFight(engine), "run shop: no fight starts while the shop is open");
            // remix UI v2: the cards tab shows its six cards on one page; the removal tab (one option per deck card) has pages.
            state = profile.ShowRunShop(engine, RunShopTab.Remove);
            state = profile.TurnRunShopPage(engine, 1);
            Check(state.Remix.Shop.Page == 1, "run shop: a page change is saved");
            state = profile.TurnRunShopPage(engine, -1);
            Check(state.Remix.Shop.Page == 0, "run shop: a page back is saved");
            state = profile.TurnRunShopPage(engine, 1);
            targets = string.Join(";", state.Remix.Shop.Items.Where(i => i.Tab == RunShopTab.Affixes).Select(i => i.Affix + "=" + string.Join(",", i.Targets)));
            Check(state.Remix.Shop.Items.Where(i => i.Tab == RunShopTab.Affixes).All(i => i.Targets.Count >= 1 && i.Targets.Count <= 3),
                "run shop: each affix has its one to three cards (remix 8.10)");
        }
        using (var profile = new LocalProfile(path))
        {
            RunState state = profile.RunOf(definition);
            Check(engine.ShopOpen(state) && state.Remix.Shop.Page == 1 && state.Remix.Shop.Items.Count >= 6 && state.Remix.Balance(RunCurrency.Gold) == 17,
                "run shop: the open shop, its page and the gold survive a reload");
            Check(string.Join(";", state.Remix.Shop.Items.Where(i => i.Tab == RunShopTab.Affixes).Select(i => i.Affix + "=" + string.Join(",", i.Targets))) == targets,
                "run shop: each affix's cards survive a reload");
            state = profile.ShowRunShop(engine, RunShopTab.Cards);
            var page = engine.ShopPage(state);
            int index = page.FindIndex(e => e.Price <= 17);
            if (index < 0)
            {
                // Nothing on this page fits 17 gold: a relic does (15).
                state = profile.ShowRunShop(engine, RunShopTab.Relics);
                page = engine.ShopPage(state);
                index = page.FindIndex(e => e.Price <= 17);
            }
            var entry = page[index];
            int profileGold = profile.Gold;
            state = profile.BuyRunShopItem(engine, index);
            Check(state.Remix.Balance(RunCurrency.Gold) == 17 - entry.Price && (entry.Tab == RunShopTab.Relics ? state.Passives : state.Deck).Contains(entry.Card) && profile.Gold == profileGold,
                "run shop: a purchase pays with the run's gold and the card joins the deck; the profile's gold stays");
            state = profile.ShowRunShop(engine, RunShopTab.Remove);
            Check(state.Remix.Shop.Tab == RunShopTab.Remove, "run shop: a tab change is saved");
        }
        using (var profile = new LocalProfile(path))
        {
            RunState state = profile.RunOf(definition);
            Check(state.Remix.Shop.Tab == RunShopTab.Remove && state.Remix.Shop.Items.Count(i => i.Sold) == 1, "run shop: the tab and what was sold survive a reload");
            state = profile.SkipRunReward(engine);
            Check(state.Offer == null && state.Remix.Shop == null && profile.BeginRunFight(engine) != null, "run shop: leaving the shop goes on to the fight");
        }
    }
}
