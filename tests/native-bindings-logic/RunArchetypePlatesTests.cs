// Remix 8.34: the archetype plate under an offered card (plugin/RunArchetypePlates.cs): a colour for every archetype the
// screen can show, colours that tell the archetypes apart in their hue families, the one archetype a card's plate shows, and
// the plate's fit (the name centred and inside the plate, the plate centred under the card). Client-free.
internal static class RunArchetypePlatesTests
{
    private static void Check(bool ok, string name)
    {
        if (!ok) throw new Exception("run archetype plates: " + name);
        Console.WriteLine("PASS run archetype plates: " + name);
    }

    private static bool Near(float a, float b, float within = 1e-4f) => Math.Abs(a - b) <= within;

    // The minion types of the pool's candidate cards (remix/pool/candidates/*.tsv, column "race") as the client numbers them.
    private static readonly Dictionary<string, int> Races = new Dictionary<string, int>(StringComparer.Ordinal) {
        { "Draenei", 2 }, { "Undead", 11 }, { "Murloc", 14 }, { "Demon", 15 }, { "Mech", 17 }, { "Elemental", 18 }, { "Beast", 20 },
        { "Totem", 21 }, { "Pirate", 23 }, { "Dragon", 24 }, { "All", 26 }, { "Quilboar", 43 }, { "Naga", 92 } };

    internal static void Run(string root)
    {
        Coverage(root);
        Colours();
        Choice();
        Fit();
    }

    // Every archetype key the offer screen can show has its own row: each keyword, Thief, Spell, Weapon, the spell schools,
    // and every minion type of the pool.
    private static void Coverage(string root)
    {
        var keys = RunArchetypePlates.Table.Select(c => c.Key).ToList();
        Check(keys.Distinct().Count() == keys.Count, "one row per archetype (" + keys.Count + " rows)");
        var listed = new HashSet<string>(keys, StringComparer.Ordinal);
        var missing = RunRemixScreen.ArchetypeKeywords.Select(k => RunRemixScreen.KeywordKey + k).Where(k => !listed.Contains(k)).ToList();
        Check(missing.Count == 0, "every keyword archetype has a colour" + (missing.Count > 0 ? ": missing " + string.Join(", ", missing) : ""));
        Check(listed.Contains(RunRemixScreen.ThiefKey) && listed.Contains("type:5") && listed.Contains("type:7"), "Thief, Spell and Weapon have a colour");
        Check(Enumerable.Range(1, 7).All(s => listed.Contains("school:" + s)), "the seven spell schools (Arcane to Fel) have a colour");

        var pool = new SortedSet<string>(StringComparer.Ordinal);
        foreach (string file in Directory.GetFiles(Path.Combine(root, "remix", "pool", "candidates"), "*.tsv"))
        {
            string[] lines = File.ReadAllLines(file);
            int race = Array.IndexOf(lines[0].Split('\t'), "race");
            if (race < 0) continue;
            foreach (string line in lines.Skip(1))
            {
                string[] cells = line.Split('\t');
                if (cells.Length > race)
                    foreach (string type in cells[race].Split(new[] { ' ', ',' }, StringSplitOptions.RemoveEmptyEntries)) pool.Add(type);
            }
        }
        var unknown = pool.Where(t => !Races.ContainsKey(t)).ToList();
        Check(pool.Count >= 10 && unknown.Count == 0, "the pool's " + pool.Count + " minion types are known here" + (unknown.Count > 0 ? ": add " + string.Join(", ", unknown) : ""));
        var uncoloured = pool.Where(t => !listed.Contains(RunRemixScreen.RaceKey + Races[t])).ToList();
        Check(uncoloured.Count == 0, "every minion type of the pool has its own colour" + (uncoloured.Count > 0 ? ": missing " + string.Join(", ", uncoloured) : ""));

        // Each family's rows, and the keys no row lists: their family's fallback. A remix tag's row picks its family (Table).
        foreach (var row in RunArchetypePlates.Table)
        {
            string family = row.Key.StartsWith(RunArchetypePlates.TagKey, StringComparison.Ordinal) ? row.Family
                : row.Key.StartsWith(RunRemixScreen.RaceKey, StringComparison.Ordinal) ? RunArchetypePlates.Tribes
                : row.Key.StartsWith(RunRemixScreen.KeywordKey, StringComparison.Ordinal) || row.Key == RunRemixScreen.ThiefKey ? RunArchetypePlates.Mechanics
                : RunArchetypePlates.Spells;
            Check(family != null && row.Family == family && RunArchetypePlates.For(row.Key) == row, row.Name + " is in the " + family + " family");
        }
        Check(RunArchetypePlates.Family("race:22") == RunArchetypePlates.Tribes && RunArchetypePlates.Family("kw:9999") == RunArchetypePlates.Mechanics
            && RunArchetypePlates.Family("school:8") == RunArchetypePlates.Spells && RunArchetypePlates.Family("anything") == null
            && RunArchetypePlates.Fill(null) == RunArchetypePlates.Fill("anything"),
            "a key no row lists takes its family's fallback (a neutral grey for no family)");

        // The remix tags that name a client archetype (RemixTagKeys) are real tags of remix/pool/archetypes.json, onto keys with colours.
        string json = File.ReadAllText(Path.Combine(root, "remix", "pool", "archetypes.json"));
        var tags = RunArchetypePlates.RemixTagKeys.Keys.Where(t => !json.Contains("\"" + t + "\":")).ToList();
        Check(tags.Count == 0, "every remix tag mapped to a client archetype is a tag of archetypes.json" + (tags.Count > 0 ? ": " + string.Join(", ", tags) : ""));
        Check(RunArchetypePlates.RemixTagKeys.Values.All(listed.Contains), "every key a remix tag maps to has its own colour");

        // remix 8.34 (8.33: the offers leaned to healing, the plate never said so): every archetype tag of archetypes.json
        // (tagWeights: the picks' tags and the key cards' rules are all among them) has a short name in Spanish and English and
        // a colour of its own row: a client archetype's row for a tag that is one (never a second row), "tag:<tag>" else.
        using var doc = System.Text.Json.JsonDocument.Parse(json);
        var all = doc.RootElement.GetProperty("tagWeights").EnumerateObject().Select(p => p.Name).ToList();
        Check(all.Count >= 70, "archetypes.json lists its tags (" + all.Count + ")");
        var unnamed = all.Where(t => string.IsNullOrWhiteSpace(RunArchetypePlates.Label(t, "esES")) || string.IsNullOrWhiteSpace(RunArchetypePlates.Label(t, "enUS"))).ToList();
        Check(unnamed.Count == 0, "every archetype tag has a Spanish and an English name" + (unnamed.Count > 0 ? ": missing " + string.Join(", ", unnamed) : ""));
        var stale = RunArchetypePlates.TagLabels.Keys.Where(t => !all.Contains(t)).ToList();
        Check(stale.Count == 0, "every named tag is a tag of archetypes.json" + (stale.Count > 0 ? ": " + string.Join(", ", stale) : ""));
        Check(RunArchetypePlates.Label("heal", "esES") == "Curación" && RunArchetypePlates.Label("heal", "esMX") == "Curación"
            && RunArchetypePlates.Label("heal", "enUS") == "Healing" && RunArchetypePlates.Label("heal", null) == "Healing"
            && RunArchetypePlates.Label("lifesteal", "esES") == "Robo de vida" && RunArchetypePlates.Label("armor", "esES") == "Armadura",
            "the names: Spanish for a client locale that starts with \"es\", English else");
        var uncoloured2 = all.Where(t => !listed.Contains(RunArchetypePlates.KeyOf(t))).ToList();
        Check(uncoloured2.Count == 0, "every archetype tag has a colour of its own row" + (uncoloured2.Count > 0 ? ": missing " + string.Join(", ", uncoloured2) : ""));
        var doubled = RunArchetypePlates.RemixTagKeys.Keys.Where(t => listed.Contains(RunArchetypePlates.TagKey + t)).ToList();
        Check(doubled.Count == 0 && RunArchetypePlates.KeyOf("deathrattle") == "kw:217" && RunArchetypePlates.KeyOf("heal") == "tag:heal",
            "a tag that is a client archetype uses that archetype's row, not a second one" + (doubled.Count > 0 ? ": " + string.Join(", ", doubled) : ""));
        var orphans = keys.Where(k => k.StartsWith(RunArchetypePlates.TagKey, StringComparison.Ordinal) && !all.Contains(k.Substring(RunArchetypePlates.TagKey.Length))).ToList();
        Check(orphans.Count == 0, "every remix row is a tag of archetypes.json" + (orphans.Count > 0 ? ": " + string.Join(", ", orphans) : ""));
    }

    private static void Colours()
    {
        var rows = RunArchetypePlates.Table.Concat(RunArchetypePlates.Fallbacks).ToList();
        foreach (var row in rows)
        {
            float[] fill = RunAffixPlates.Rgb(row.Fill), border = RunAffixPlates.Rgb(row.Border);
            double white = 1.05 / (Luminance(fill) + 0.05);
            Check(white >= 4.5 && Luminance(fill) >= 0.02, row.Name + ": a mid-dark fill, white text reads on it (" + white.ToString("0.0") + ":1)");
            float max = fill.Max(), min = fill.Min();
            Check((max - min) / max <= 0.92f, row.Name + ": the fill is calm, not a pure colour");
            double edge = (Luminance(border) + 0.05) / (Luminance(fill) + 0.05);
            Check(edge >= 2.2, row.Name + ": the border is clearly lighter than the fill (" + edge.ToString("0.0") + ":1)");
            double[] f = OkLab(fill), b = OkLab(border);
            Check(Chroma(f) < 0.03 || Apart(HueOf(f), HueOf(b)) <= 8, row.Name + ": the border has the fill's hue");
        }
        // Told apart: no two archetypes share a fill, and every two fills are at least this far apart in OKLab (a step
        // anyone sees side by side; the closest pair is listed).
        const double distinct = 0.045;
        var table = RunArchetypePlates.Table;
        Check(table.Select(c => c.Fill).Distinct(StringComparer.OrdinalIgnoreCase).Count() == table.Length, "no two archetypes share a fill");
        double closest = double.MaxValue;
        string pair = "";
        for (int i = 0; i < table.Length; i++)
            for (int j = i + 1; j < table.Length; j++)
            {
                double d = Distance(OkLab(RunAffixPlates.Rgb(table[i].Fill)), OkLab(RunAffixPlates.Rgb(table[j].Fill)));
                if (d < closest) { closest = d; pair = table[i].Name + " and " + table[j].Name; }
            }
        Check(closest >= distinct, "every two archetypes' fills are told apart (closest: " + pair + ", " + closest.ToString("0.000") + ")");
        // Families of hues: tribes warm, mechanics cool, spells and weapons violet and rose.
        foreach (var row in table)
        {
            double hue = HueOf(OkLab(RunAffixPlates.Rgb(row.Fill)));
            bool inFamily = row.Family == RunArchetypePlates.Tribes ? hue >= 10 && hue <= 160
                : row.Family == RunArchetypePlates.Mechanics ? hue > 160 && hue <= 285
                : hue > 285 || hue < 15;
            Check(inFamily, row.Name + " has its family's hue (" + hue.ToString("0") + " degrees, " + row.Family + ")");
        }
        // Alike in weight: no archetype shouts over the others.
        var light = table.Select(c => OkLab(RunAffixPlates.Rgb(c.Fill))[0]).ToList();
        Check(light.Min() >= 0.36 && light.Max() <= 0.58, "the fills are alike in lightness (OKLCH " + light.Min().ToString("0.00") + " to " + light.Max().ToString("0.00") + ")");
    }

    // The one archetype a plate shows (Plate): the remix tag that leans the offer most toward the card, with how many deck
    // cards carry it; else the client archetype most deck cards share.
    private static void Choice()
    {
        string Client(string key) => key switch
        {
            "kw:218" => "Battlecry", "kw:217" => "Deathrattle", "kw:190" => "Taunt", "race:20" => "Beast", "type:5" => "Spell",
            RunRemixScreen.ThiefKey => "Thief", _ => null,
        };
        string Cliente(string key) => key switch { "kw:217" => "Último aliento", "kw:190" => "Provocar", _ => null };
        var shared = new List<KeyValuePair<string, int>> {
            new KeyValuePair<string, int>("kw:218", 6), new KeyValuePair<string, int>("race:20", 4), new KeyValuePair<string, int>("type:5", 1) };
        var counts = new Dictionary<string, int> { { "heal", 4 }, { "beast", 3 }, { "battlecry", 6 }, { "token", 5 }, { "deathrattle", 1 } };
        int Count(string tag) => counts.TryGetValue(tag, out int n) ? n : 0;
        KeyValuePair<string, string>? Plate(IEnumerable<string> leaning, IReadOnlyList<KeyValuePair<string, int>> on, string locale = "enUS",
            Func<string, string> name = null) => RunArchetypePlates.Plate(leaning, Count, on, name ?? Client, locale);

        // The user's 8.33 Priest: four healing cards in the deck (and a quest that asks for healing), the offer leaned to healing
        // cards. Soothsayer (Taunt, Deathrattle, healing) showed "Deathrattle (1)"; now the healing that leaned it.
        var soothsayer = new List<KeyValuePair<string, int>> { new KeyValuePair<string, int>("kw:217", 1) };
        var heal = Plate(new[] { "heal" }, soothsayer, "esES", Cliente);
        Check(heal?.Key == "tag:heal" && heal?.Value == "Curación (4)", "a deck of four healing cards: a healing card offered shows the healing plate ("
            + heal?.Value + ")");
        Check(Plate(new[] { "heal" }, soothsayer)?.Value == "Healing (4)" && RunArchetypePlates.For("tag:heal").Family == RunArchetypePlates.Mechanics,
            "in English: \"Healing (4)\", in its own colour");
        Check(Plate(new[] { "heal" }, null)?.Value == "Healing (4)", "a remix archetype shows even when the card shares no client archetype with the deck");
        // remix 8.47 (the user, live on 8.46: eight Starship pieces in the deck, no plate at all): the Starship lean names its plate,
        // with the deck cards behind it (RunDeckProfile.CountOf), and no filler is needed for it.
        var ship = RunArchetypePlates.Plate(new[] { "starship" }, tag => tag == "starship" ? 8 : 0, null, Client, "enUS");
        var nave = RunArchetypePlates.Plate(new[] { "starship" }, tag => tag == "starship" ? 8 : 0, null, Cliente, "esES");
        Check(ship?.Value == "Starship (8)" && nave?.Value == "Nave estelar (8)" && ship?.Key == "tag:starship",
            "a Starship deck: an offered piece shows \"Starship (8)\" (" + ship?.Value + ", " + nave?.Value + ")");

        Check(Plate(null, shared)?.Key == "kw:218" && Plate(null, shared)?.Value == "Battlecry (6)" && Plate(new string[0], shared)?.Key == "kw:218",
            "nothing leans the offers: the client archetype most deck cards share, as before");
        Check(Plate(new[] { "beast", "battlecry" }, shared)?.Value == "Beast (3)",
            "the tag that leans the offer most: its client archetype's name and row, with the deck's cards of the tag");
        Check(Plate(new[] { "token", "battlecry" }, shared)?.Key == "tag:token" && Plate(new[] { "token" }, shared)?.Value == "Tokens (5)",
            "a remix tag with no client name shows its own name");
        Check(Plate(new[] { "deathrattle" }, shared, "esES", Cliente)?.Value == "Último aliento (1)"
            && Plate(new[] { "taunt" }, shared, "esES", k => null)?.Value == "Provocar",
            "a client archetype shows the client's name; the remix's when the client has none; no count when no deck card carries it");
        Check(Plate(new[] { "nothing-known" }, shared)?.Key == "kw:218", "a tag with no name is passed over");
        Check(Plate(new[] { "steal" }, null)?.Key == RunRemixScreen.ThiefKey && Plate(new[] { "steal" }, null)?.Value == "Thief",
            "the remix's Thief (steal) is the Thief archetype");
        Check(Plate(null, new List<KeyValuePair<string, int>>()) == null && RunArchetypePlates.Plate(null, null, null, null, null) == null,
            "a card that nothing leans and that shares nothing with the deck has no plate");
    }

    // The plate's fit, in client plate heights: the name about 0.87 tall at the client's own size (the 8.10 log: client text
    // 33px on a 38px plate), a letter about 0.34 wide; a card about 10.6 plate heights wide (400px under a 38px plate).
    private static void Fit()
    {
        const float textH = 0.87f, letter = 0.34f, card = 10.6f;
        float room = card * RunArchetypePlates.MaxWidth;
        float W(string label) => label.Length * letter;
        float tall = textH / RunAffixPlates.TextShare;

        foreach (string label in new[] { "Rush (2)", "Battlecry (5)", "Grito de batalla (12)", "Último aliento (3)" })
        {
            var fit = RunArchetypePlates.Fit(W(label), textH, room);
            Check(!fit.Shorten && Near(fit.Scale, 1f) && Near(fit.Text, RunArchetypePlates.Text) && Near(fit.Size, RunArchetypePlates.Text * tall),
                "'" + label + "': the name at " + RunArchetypePlates.Text + " of the card's type text, the plate as tall as its name makes it");
            Inside(label, W(label), textH, room, fit);
        }
        var shortFit = RunArchetypePlates.Fit(W("Rush (2)"), textH, room);
        var longFit = RunArchetypePlates.Fit(W("Grito de batalla (12)"), textH, room);
        Check(Near(shortFit.Size, longFit.Size) && Near(shortFit.Text, longFit.Text)
            && RunArchetypePlates.Wide(W("Rush (2)"), shortFit.Text, shortFit.Size) < RunArchetypePlates.Wide(W("Grito de batalla (12)"), longFit.Text, longFit.Size),
            "every plate as tall and its name as large: a long name only makes its plate wider");

        // A narrow card: smaller names first, never below MinText; then the name cut with an ellipsis.
        string longName = "Daño de hechizos de los elementales (14)";
        var narrow = RunArchetypePlates.Fit(W(longName), textH, 7f);
        Check(narrow.Shorten && Near(narrow.Text, RunAffixPlates.MinText) && narrow.Cap >= RunAffixPlates.MinLabel * textH && narrow.Cap < W(longName),
            "a name too long for the card: at the least size, cut to what fits (" + narrow.Cap.ToString("0.00") + " of " + W(longName).ToString("0.00") + ")");
        Inside(longName, W(longName), textH, 7f, narrow);
        string cut = RunAffixPlates.Shorten(longName, narrow.Cap / W(longName));
        Check(cut != null && cut.Contains(RunAffixPlates.Ellipsis) && cut.Length < longName.Length, "the cut name ends in an ellipsis: '" + cut + "'");
        var squeezed = RunArchetypePlates.Fit(W("Battlecry (5)"), textH, 5.2f);
        Check(!squeezed.Shorten && squeezed.Text < RunArchetypePlates.Text && squeezed.Text >= RunAffixPlates.MinText,
            "a tighter card: the name smaller before it is cut (" + squeezed.Text.ToString("0.00") + ")");
        Inside("Battlecry (5)", W("Battlecry (5)"), textH, 5.2f, squeezed);
        // So narrow that even a cut would leave too little: the whole plate scaled down to the card.
        var tiny = RunArchetypePlates.Fit(W(longName), textH, 2.5f);
        Check(!tiny.Shorten && tiny.Scale < 1f && Near(RunArchetypePlates.Wide(W(longName), tiny.Text, tiny.Size) * tiny.Scale, 2.5f, 1e-3f),
            "a card too narrow for any cut: the plate scaled to the card's width");
        var none = RunArchetypePlates.Fit(1f, 0f, room);
        Check(Near(none.Scale, 1f) && !none.Shorten, "nothing to measure: the client's own size");

        // Centred under the card: its middle under the card's middle, its top Gap card heights below the card.
        RunArchetypePlates.Under(100f, 500f, 200f, 560f, 40f, out float x, out float y);
        Check(Near(x, 300f) && Near(y + 20f, 200f - RunArchetypePlates.Gap * 560f) && y + 20f < 200f, "the plate centred under the card, a gap below it");
        float plateW = RunArchetypePlates.Wide(W("Grito de batalla (12)"), longFit.Text, longFit.Size) * 38f;
        Check(x - plateW / 2 >= 100f && x + plateW / 2 <= 500f, "the plate stays within the card's width");
    }

    // The name (cut to the fit's cap) sits inside the plate: across within the flat top, clear of both points by the padding;
    // up and down within the border; and the plate within the room.
    private static void Inside(string label, float name, float textH, float room, RunArchetypePlates.PlateFit fit)
    {
        float shown = (fit.Shorten ? Math.Min(name, fit.Cap) : name) * fit.Text;
        float width = RunArchetypePlates.Wide(fit.Shorten ? Math.Min(name, fit.Cap) : name, fit.Text, fit.Size);
        float flat = width - 2 * RunAffixPlates.Point * fit.Size;
        Check(shown + 2 * RunAffixPlates.Padding * fit.Size <= flat + 1e-4f, "'" + label + "': the name inside the plate's flat part, padded from both points");
        Check(textH * fit.Text <= fit.Size * (1 - 2 * RunAffixPlates.BorderShare) && Near(textH * fit.Text, fit.Size * RunAffixPlates.TextShare),
            "'" + label + "': the name's height inside the border (" + RunAffixPlates.TextShare + " of the plate)");
        Check(width * fit.Scale <= room + 1e-3f, "'" + label + "': the plate within the card (" + (width * fit.Scale).ToString("0.00") + " of " + room.ToString("0.00") + ")");
        // Centred: the same space left and right of the name, above and below it.
        float sideLeft = (width - shown) / 2, sideRight = width - shown - sideLeft;
        Check(Near(sideLeft, sideRight) && sideLeft >= (RunAffixPlates.Point + RunAffixPlates.Padding) * fit.Size - 1e-4f,
            "'" + label + "': centred across, the same room each side");
    }

    private static double Luminance(float[] c) => 0.2126 * Linear(c[0]) + 0.7152 * Linear(c[1]) + 0.0722 * Linear(c[2]);
    private static double Linear(float v) => v <= 0.04045 ? v / 12.92 : Math.Pow((v + 0.055) / 1.055, 2.4);

    // sRGB to OKLab (Björn Ottosson's matrices): lightness, a, b.
    private static double[] OkLab(float[] c)
    {
        double r = Linear(c[0]), g = Linear(c[1]), b = Linear(c[2]);
        double l = Math.Cbrt(0.4122214708 * r + 0.5363325363 * g + 0.0514459929 * b);
        double m = Math.Cbrt(0.2119034982 * r + 0.6806995451 * g + 0.1073969566 * b);
        double s = Math.Cbrt(0.0883024619 * r + 0.2817188376 * g + 0.6299787005 * b);
        return new[] { 0.2104542553 * l + 0.7936177850 * m - 0.0040720468 * s, 1.9779984951 * l - 2.4285922050 * m + 0.4505937099 * s,
            0.0259040371 * l + 0.7827717662 * m - 0.8086757660 * s };
    }

    private static double Chroma(double[] lab) => Math.Sqrt(lab[1] * lab[1] + lab[2] * lab[2]);
    private static double HueOf(double[] lab) => (Math.Atan2(lab[2], lab[1]) * 180 / Math.PI + 360) % 360;
    private static double Distance(double[] a, double[] b) => Math.Sqrt(a.Zip(b, (x, y) => (x - y) * (x - y)).Sum());
    private static double Apart(double a, double b) { double d = Math.Abs(a - b) % 360; return Math.Min(d, 360 - d); }
}
