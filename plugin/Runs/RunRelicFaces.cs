using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;

// remix 8.4: the faces of the remix's own passive treasures (remix/treasures/remix-treasures.json, the engine's
// RemixTreasures). Each treasure plays on an existing client card's art; its face gives it the remix's name and text per
// client locale, which NativeRunAffixDisplay puts on the client's card definition (CardDefOverride) while a run is on
// screen. make_remix.py writes them as "relicFaces" for the treasures the variant holds. Pure model, no client or engine
// types: the CI suite `runs` builds it.
public sealed class RunRelicFace
{
    public string Card;
    // Locale ("enUS" the fallback, "esES", "esMX", ...) -> text. An empty Name keeps the client card's name.
    public IReadOnlyDictionary<string, string> Name = new Dictionary<string, string>();
    public IReadOnlyDictionary<string, string> Text = new Dictionary<string, string>();
    // A relic a boss never gets (War Echoes): a boss row that lists it fails the definition's load.
    public bool PlayerOnly;
    // remix 8.44: an active treasure's face (Mirror Legion) keeps its client cost; a passive one shows none.
    public bool KeepCost;

    private static readonly string[] Keys = { "id", "name", "text", "playerOnly", "keepCost" };

    // "bossFaces" (remix 8.86): the same rows for cards only a boss has, such as a Shrine whose rule the remix changed; any card.
    internal static IReadOnlyList<RunRelicFace> ParseBoss(IList rows) =>
        ParseAll(rows, rows.Cast<object>().Select(r => NpcWorldJson.Text(NpcWorldJson.Object(r), "id")));

    internal static IReadOnlyList<RunRelicFace> ParseAll(IList rows, IEnumerable<string> passives)
    {
        var faces = new List<RunRelicFace>();
        var pool = new HashSet<string>(passives ?? Enumerable.Empty<string>(), StringComparer.Ordinal);
        foreach (object item in rows)
        {
            var row = NpcWorldJson.Object(item);
            string id = NpcWorldJson.Text(row, "id");
            string unknown = row.Keys.FirstOrDefault(k => !Keys.Contains(k));
            if (unknown != null) throw new InvalidDataException("relicFaces." + id + ": unknown key \"" + unknown + "\"");
            if (faces.Any(f => f.Card == id)) throw new InvalidDataException("relicFaces: " + id + " is listed twice.");
            if (!pool.Contains(id)) throw new InvalidDataException("relicFaces: " + id + " is not a treasure of the run.");
            var face = new RunRelicFace { Card = id, PlayerOnly = NpcWorldJson.Boolean(row, "playerOnly", false),
                KeepCost = NpcWorldJson.Boolean(row, "keepCost", false),
                Name = Locales(row, "name", id, false), Text = Locales(row, "text", id, true) };
            faces.Add(face);
        }
        return faces;
    }

    // A relic listed for a boss that only the player may hold.
    internal static string PlayerOnlyOf(IReadOnlyList<RunRelicFace> faces, IEnumerable<string> relics) =>
        (relics ?? Enumerable.Empty<string>()).FirstOrDefault(r => faces.Any(f => f.PlayerOnly && f.Card == r));

    private static IReadOnlyDictionary<string, string> Locales(IDictionary<string, object> row, string key, string id, bool required)
    {
        var texts = new Dictionary<string, string>(StringComparer.Ordinal);
        if (!row.TryGetValue(key, out object value) || value == null)
        {
            if (required) throw new InvalidDataException("relicFaces." + id + " needs \"" + key + "\".");
            return texts;
        }
        var locales = NpcWorldJson.Object(value);
        foreach (var pair in locales)
        {
            if (!(pair.Value is string text) || text.Length == 0) throw new InvalidDataException("relicFaces." + id + "." + key + "." + pair.Key + " must be text.");
            texts[pair.Key] = text;
        }
        if (!texts.ContainsKey("enUS")) throw new InvalidDataException("relicFaces." + id + "." + key + " needs \"enUS\" (the fallback).");
        return texts;
    }
}
