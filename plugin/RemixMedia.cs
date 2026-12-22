using System.IO;
using BepInEx;

// Where a ChronoClash picture or sound is. The setup puts them all in "loading" next to the client; an update can only change the app
// folder, so it brings the ones that are new or different in app\media\loading, and those come first.
internal static class RemixMedia
{
    internal static string Root => Path.GetDirectoryName(Paths.GameRootPath) ?? Paths.GameRootPath;

    internal static string Loading(params string[] name) => Pick(Root, Path.Combine(name));

    internal static string Pick(string root, string name)
    {
        string updated = Path.Combine(root, "app", "media", "loading", name);
        return File.Exists(updated) ? updated : Path.Combine(root, "loading", name);
    }
}
