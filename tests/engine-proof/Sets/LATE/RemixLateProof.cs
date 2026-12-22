using SabberStoneCore.Enums;
using SabberStoneCore.Model;
using SabberStoneCore.Model.Entities;
using SabberStoneCore.Tasks.PlayerTasks;
using static Core2026Proof;

// Remix: proofs of the expansions after Scholomance (--remix-late), on the shared remix fixture.
internal static partial class Remix2019Proof
{
    internal static void Late()
    {
        SweepCheck();
        CounterDisplays();
        HeroPowerBonusShown();
        Awakening();
        Darkmoon();
        Barrens();
        Caverns();
        Stormwind();
        Alterac();
        Sunken();
        Nathria();
        LichKing();
        Festival();
        Titans();
        Badlands();
        Whizbang();
        Rest();
        Behavior();
        Perils();
        Console.WriteLine("PASS remix late expansion cards");
    }
}
