// remix lab UI (NativeRunLab): a rarity button shows the craft tab's page where its rarity starts. The same change as a tab
// or a page (ShowRunShop, TurnRunShopPage): the run is saved and served again; nothing is bought.
public sealed partial class LocalProfile
{
    // remix UI v2: a tab's page picked on the visit screen (a deck card picked from the deck list shows its page).
    internal RunState ShowRunShopPage(RunEngine engine, RunShopTab tab, int page) => ChangeRun(engine, state => engine.ShopShow(state, tab, page));
    internal RunState ShowRunLabPage(RunEngine engine, int page) => ChangeRun(engine, state => engine.ShopShow(state, RunShopTab.Craft, page));
}
