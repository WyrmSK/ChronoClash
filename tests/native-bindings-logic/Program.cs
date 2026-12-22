// Plugin logic checks that need no Hearthstone client: the hook classes extracted from plugin sources (extract_*.py), the
// home/strings/status helpers, and the plugin source-text pins. The metadata checks against client libraries stay in native-bindings.
bool craftingOnly = args.Contains("--crafting-only");
bool gameplayRankOnly = args.Contains("--gameplay-rank-only");
foreach (string arg in args)
    if (arg != "--crafting-only" && arg != "--gameplay-rank-only") throw new ArgumentException("unknown argument: " + arg);
if (craftingOnly) { NativeCrafting.RunBatchTests(); NativeCrafting.RunHookTests(); return; }
if (gameplayRankOnly) { NativeGameplayRankBoundary.GameplayRankBindingTests.Run(); return; }
string root = RepoRoot.Find("plugin/NativeFormatLock.cs") ?? throw new InvalidOperationException("repository root not found (plugin/NativeFormatLock.cs)");
NativeGameplayRankBoundary.GameplayRankBindingTests.Run();
NativeMatchmakingBoundary.MatchmakingTests.Run();
NativeCrafting.RunBatchTests();
NativeCrafting.RunHookTests();
NativeStringsTests.Run();
NativeHomeTests.Run();
NativeArenaBoundary.NativeArena.RunTests();
StatusRoutineTests.Run();
TurnBannerHoldTests.Run();
TriggerPresentationTests.Run(root);
ClientSync839Tests.Run(root);
Fx842Tests.Run(root);
Shop847Tests.Run(root);
Ui848Tests.Run(root);
AlternateCostVisualTests.Run(root);
HeroPowerInputTests.Run(root);
QuestRewardStallTests.Run(root);
TrackerSizingTests.Run();
BoardCornerListsTests.Run();
BoardSceneTests.Run();
CardDefOverrideRulesTests.Run();
RunAffixDisplayTests.Run(root);
RunAffixPlatesTests.Run();
RunArchetypePlatesTests.Run(root);
RunHeroSkinsTests.Run();
RunCosmeticsTests.Run(root);
RunRemixScreenTests.Run();
RunShopScreenTests.Run(root);
RunShopCounterTests.Run(root);
RunVisitLayoutTests.Run();
RunScreenLayoutTests.Run();
RunLabScreenTests.Run(root);
RunOfferRearmTests.Run(root);
RunEventScreenTests.Run(root);
RunMapScreenTests.Run(root);
RunPlaceScreenTests.Run(root);
RunMapCoinArtTests.Run(root);
RunQuoteRulesTests.Run(root);
RunTipRulesTests.Run(root);
LoadingScreenRulesTests.Run(root);
CardFxSpeedTests.Run(root);
RunOfferAuraTests.Run();
RunRelicStripsTests.Run(root);
BugMarkRulesTests.Run();
BugButtonRulesTests.Run();
NativeVisualOwnershipTests.Run();
ClientLinkBoundary.ClientLinkTests.Run();
LaunchMarkerTests.Run();
PluginSourcePins.Run(root);
Console.WriteLine("PASS native-bindings-logic");
