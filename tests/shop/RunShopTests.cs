// ChronoClash's shop (LocalShop.RunShop): only what a run or its home screen shows, at 0 gold while CosmeticsFree is on, put on when bought;
// a save with those receipts still opens once the prices are back.
internal static class RunShopTests
{
    internal static void Run(Action<bool, string> check, Action<Action, string> reject, Func<string, int, string> fresh)
    {
        var shop = LocalShop.Default;
        LocalShopProduct[] Of(string kind) => shop.Products.Where(p => p.Kind == kind && !p.verify && p.Price > 0).ToArray();
        var skins = Of("HeroSkin").GroupBy(p => p.Class).First(rows => rows.Count() > 1).Take(2).ToArray();
        var back = Of("CardBack").First(); var coin = Of("Coin").First(); var theme = Of("HubTheme").First();
        check(shop.Products.All(LocalShop.Sells), "SoloStone's shop sells everything");
        string path = fresh("run-shop", 0);
        try
        {
            LocalShop.RunShop = LocalShop.CosmeticsFree = LocalShop.FreeReceipts = true;
            check(shop.Products.Where(LocalShop.Sells).Select(p => p.Kind).ToHashSet().SetEquals(new[] { "HeroSkin", "CardBack", "Coin", "HubTheme" }),
                "the run's shop sells only the four looks");
            using var p = new LocalProfile(path);
            foreach (var product in new[] { skins[0], skins[1], back, coin, theme })
            {
                check(p.PurchasePrice(product.Id) == 0, product.Id + " is free");
                var receipt = p.Purchase(product.Id, 1, 0, "free-" + product.Id);
                check(receipt.GoldPaid == 0 && receipt.PriceBeforeKit == 0 && p.Gold == 0, product.Id + " costs nothing");
                reject(() => p.Purchase(product.Id, 1, 0, "again-" + product.Id), product.Id + " is not sold twice");
                if (product.Kind == "HeroSkin") check(p.FavoriteHero(product.Class) == product.HeroSkin, "a bought skin is put on, over the one before");
            }
            check(p.FavoriteCardBacks.SequenceEqual(new[] { back.CardBack!.Value }) && p.FavoriteCoins.SequenceEqual(new[] { coin.Coin!.Value }), "so are the card back and the Coin");
            p.SetFavoriteHeroSkin(skins[0].Class, skins[0].HeroSkin);
            check(p.FavoriteHero(skins[0].Class) == skins[0].HeroSkin, "another owned skin can be chosen");
            p.SelectCoin(1); p.SelectCoin(coin.Coin!.Value);
            check(p.FavoriteCoins.SequenceEqual(new[] { coin.Coin!.Value }), "one Coin is worn at a time");
            reject(() => p.SelectCoin(Of("Coin").Last().Coin!.Value), "a Coin not owned is not worn");
            check(p.PurchasePrice(shop.Products.First(x => x.Kind == "Pack").Id) > 0, "nothing else becomes free");
        }
        finally { LocalShop.RunShop = LocalShop.CosmeticsFree = false; }
        // Only the settings are off here: the product still knows its free receipts.
        try
        {
            using var p = new LocalProfile(path);
            check(p.OwnsHeroSkin(skins[0].HeroSkin) && p.OwnsHeroSkin(skins[1].HeroSkin) && p.OwnsCardBack(back.CardBack!.Value) && p.OwnsCoin(coin.Coin!.Value)
                && p.OwnsHubTheme(theme.HubTheme) && p.FavoriteHero(skins[0].Class) == skins[0].HeroSkin, "what was free stays owned and chosen with the prices back");
            var next = Of("HeroSkin").First(x => !p.OwnsHeroSkin(x.HeroSkin));
            check(p.PurchasePrice(next.Id) == next.Price, "and the next one has its price");
            reject(() => p.Purchase(next.Id, 1, 0, "stale-free"), "a stale free price is refused");
        }
        finally { LocalShop.FreeReceipts = false; }
        reject(() => { using var p = new LocalProfile(path); }, "SoloStone refuses receipts of 0 gold");
        Console.WriteLine("PASS ChronoClash shop: four looks, free, put on when bought, receipts valid once prices are back");
    }
}
