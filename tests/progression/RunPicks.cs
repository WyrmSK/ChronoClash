// remix 8.5: a run with the shop ("shop" in a round's rewards, make_remix.py --shop) opens it after the fight's other rewards.
// In the shop a choice is a purchase and the shop stays open, so a loop that always takes option 0 would buy until the gold
// runs out. The checks that only walk a run take each reward with these: in the shop they leave it (Skip), elsewhere they
// choose. The shop's own checks are RunShopProfileChecks.
internal static class RunPicks
{
    internal static void Pick(RunEngine engine, RunState state, int index)
    {
        if (state.Offer?.Kind == RunRewardKind.Shop) engine.Skip(state);
        else engine.Choose(state, index);
    }

    internal static RunState Pick(LocalProfile profile, RunEngine engine, int index) =>
        profile.RunOf(engine.Definition)?.Offer?.Kind == RunRewardKind.Shop ? profile.SkipRunReward(engine) : profile.ChooseRunReward(engine, index);
}
