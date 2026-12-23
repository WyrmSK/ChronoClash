using System;

// ChronoClash's two modes (the user, 22/12), one build: the normal one and Balance (remix/bosses/balance.json). The launcher's
// selector picks one and starts the game with it; without the argument it is the normal one. Each is a run definition of its own ("loot"
// and "balance"), so each keeps its own saved run; the profile's gold and skins are shared. RunCatalog loads only the one being played.
internal static class RemixMode
{
    internal const string Argument = "-chronoclash-mode", Balance = "balance", Normal = "loot";

    // Settable for the tests, and for a build that ships no Balance (RunCatalog).
    internal static bool Balanced = Asked(Environment.GetCommandLineArgs());

    internal static bool Asked(string[] args)
    {
        int at = args == null ? -1 : Array.IndexOf(args, Argument);
        return at >= 0 && at + 1 < args.Length && args[at + 1] == Balance;
    }

    // The run definition the Dungeon Run plays.
    internal static string Definition => Balanced ? Balance : Normal;
    // The other mode's, which stays unloaded: both use the client's Dungeon Run (its scenario and save keys).
    internal static string Unused => Balanced ? Normal : Balance;
}
