using System;
using System.Collections.Generic;
using System.Linq;

// remix 8.34 (the user, playing 8.33: "no me gusta el tag debajo como está"): the archetype under an offered card (draft,
// card pick, loot pick; RunRemixScreen.ShowsArchetypes) is one hexagon plate, the affix plate's shape (RunAffixPlates,
// NativeAffixHex), in that archetype's own colour, in place of the client's curled minion-type banner. Client-free, so
// native-bindings-logic tests it; NativeRunArchetypePlates draws it.
//
// - One plate per card: the archetype the offer came from (Plate). The run deck's archetypes lean the card offers
//   (RunEngineArchetypes, remix 8.31); the remix tag that leans the offer most toward the card (RunDeckProfile.LeaningTags,
//   the weighting's own sum) is the one shown, with how many deck cards carry it: "Curación (4)", "Healing (4)". A tag that is
//   a client archetype (Taunt, Beast, Spell...) shows the client's name. A card no tag leans: the client archetype it shares
//   with most deck cards (RunRemixScreen.OfferArchetypes' first), "Battlecry (5)", as before.
// - Colours: one table (Table), one row per archetype key the screen can show (the client's keys and "tag:<tag>" for a remix
//   tag with no client archetype; a remix tag that is one uses its row), in three families of hues: tribes warm (red, orange,
//   brown, olive, green; also the remix's build-around groups such as Jade, Quest, Armor, Tokens, Buffs), mechanics cool (teal,
//   cyan, blue, indigo: the keywords, Thief, and the remix's Healing, Draw, Tempo...), spells and weapons violet and rose (and
//   the remix's Secrets, Freeze, Burn, Overload, Discard...). Calm, mid-dark fills under white text, each with a lighter border
//   of its own hue, as the affix tiers.
// - Size and place (Fit, Under): the name at Text of the card's own minion-type text, the plate as tall as its name makes it
//   (RunAffixPlates.TextShare), as wide as its name (RunAffixPlates.Width), never wider than MaxWidth of the card; centred
//   under the card, Gap below it.
internal static class RunArchetypePlates
{
    internal const string Tribes = "tribes", Mechanics = "mechanics", Spells = "spells";

    internal sealed class Colour
    {
        internal string Key, Family, Name, Fill, Border;
        internal Colour(string key, string family, string name, string fill, string border)
        {
            Key = key; Family = family; Name = name; Fill = fill; Border = border;
        }
    }

    // Every archetype key RunRemixScreen.ArchetypeKeys makes for the pool's cards, and "tag:<tag>" for every remix tag with no
    // client archetype: its family, its name (English, for the log and the docs; the screen shows the client's own name or
    // TagLabels), its fill and border (sRGB). Fills: OKLCH lightness 0.37 to 0.57, chroma 0.04 to 0.17 (the remix's 54 rows
    // were picked farthest-first from what was already taken, so every two stay told apart); borders at lightness 0.77 with
    // the fill's hue.
    internal static readonly Colour[] Table =
    {
        // Tribes: warm hues (red, orange, brown, olive, green).
        new Colour("race:24", Tribes, "Dragon", "#7C1C20", "#FC918C"),
        new Colour("race:15", Tribes, "Demon", "#653437", "#DEA3A4"),
        new Colour("race:2", Tribes, "Draenei", "#9D3C3A", "#FC918B"),
        new Colour("race:23", Tribes, "Pirate", "#8B310F", "#FA9675"),
        new Colour("race:18", Tribes, "Elemental", "#A9531E", "#F79A68"),
        new Colour("race:20", Tribes, "Beast", "#865228", "#E0A67B"),
        new Colour("race:43", Tribes, "Quilboar", "#936052", "#DDA595"),
        new Colour("race:17", Tribes, "Mech", "#5B3F13", "#CFAE82"),
        new Colour("race:26", Tribes, "All", "#806C3D", "#C7B281"),
        new Colour("race:11", Tribes, "Undead", "#58560B", "#B9B974"),
        new Colour("race:21", Tribes, "Totem", "#5C7B13", "#A0C363"),
        new Colour("race:14", Tribes, "Murloc", "#3B6E41", "#8EC493"),
        new Colour("race:92", Tribes, "Naga", "#09541D", "#83C88A"),
        // The remix's own build-around groups.
        new Colour("tag:jade", Tribes, "Jade", "#C8443A", "#E5A096"),
        new Colour("tag:cthun", Tribes, "C'Thun", "#11680A", "#82C97B"),
        new Colour("tag:quest", Tribes, "Quest", "#667B6A", "#71CC88"),
        new Colour("tag:libram", Tribes, "Libram", "#0D874B", "#6ACC8E"),
        new Colour("tag:lackey", Tribes, "Lackeys", "#9B0E36", "#FB909B"),
        new Colour("tag:excavate", Tribes, "Excavate", "#49523E", "#9DC465"),
        new Colour("tag:corpse", Tribes, "Corpses", "#635B3C", "#D7BD51"),
        new Colour("tag:starship", Tribes, "Starship", "#3C4509", "#ADBF59"),
        new Colour("tag:token", Tribes, "Tokens", "#696713", "#BCBA4E"),
        new Colour("tag:recruit", Tribes, "Recruit", "#167C0C", "#82C97B"),
        new Colour("tag:big", Tribes, "Big", "#734534", "#FA9672"),
        new Colour("tag:ramp", Tribes, "Ramp", "#9F6913", "#C1B2A0"),
        new Colour("tag:armor", Tribes, "Armor", "#576B5A", "#74CB86"),
        new Colour("tag:hero", Tribes, "Heroes", "#B63517", "#FB947C"),
        new Colour("tag:legendary", Tribes, "Legendaries", "#B15A50", "#C4AFAB"),
        new Colour("tag:location", Tribes, "Locations", "#10623A", "#66CD91"),
        new Colour("tag:evolve", Tribes, "Evolve", "#80770B", "#C0B860"),
        new Colour("tag:resurrect", Tribes, "Resurrect", "#537D4E", "#83C97A"),
        new Colour("tag:sacrifice", Tribes, "Sacrifice", "#6F300C", "#F8986B"),
        new Colour("tag:buff", Tribes, "Buffs", "#853941", "#FC9098"),
        new Colour("tag:handbuff", Tribes, "Hand buff", "#B42D45", "#FC9098"),
        new Colour("tag:enrage", Tribes, "Enrage", "#A21C10", "#FC9382"),
        new Colour("tag:frenzy", Tribes, "Frenzy", "#714D0A", "#E3A849"),
        new Colour("tag:treant", Tribes, "Treants", "#436F0D", "#98C472"),
        new Colour("tag:imp", Tribes, "Imps", "#785F50", "#CAAE9D"),
        // Mechanics: cool hues (teal, cyan, blue, indigo).
        new Colour("kw:363", Mechanics, "Poisonous", "#0D5141", "#85C3AF"),
        new Colour("kw:1085", Mechanics, "Reborn", "#1B8072", "#6DC7B7"),
        new Colour("kw:685", Mechanics, "Lifesteal", "#145F59", "#7FC3BC"),
        new Colour("kw:189", Mechanics, "Windfury", "#246D6D", "#7DC3C2"),
        new Colour("kw:194", Mechanics, "Divine Shield", "#3F778F", "#84BED8"),
        new Colour("kw:791", Mechanics, "Rush", "#146989", "#74BFE3"),
        new Colour("kw:191", Mechanics, "Stealth", "#1D4967", "#8CBADE"),
        new Colour("kw:192", Mechanics, "Spell Damage", "#1B73B5", "#6FBBFF"),
        new Colour("kw:190", Mechanics, "Taunt", "#1E548D", "#81B8F8"),
        new Colour("kw:197", Mechanics, "Charge", "#4F5F89", "#A1B3E2"),
        new Colour("kw:415", Mechanics, "Discover", "#5B6BA3", "#9FB1EE"),
        new Colour("kw:217", Mechanics, "Deathrattle", "#323A89", "#9EAEFE"),
        new Colour("kw:218", Mechanics, "Battlecry", "#4B57A9", "#9DAEFF"),
        new Colour(RunRemixScreen.ThiefKey, Mechanics, "Thief", "#48498D", "#A7ACF9"),
        // The remix's own.
        new Colour("tag:heal", Mechanics, "Healing", "#4B6CD9", "#96B2FB"),
        new Colour("tag:draw", Mechanics, "Draw", "#1E47AD", "#8FB3FE"),
        new Colour("tag:generate", Mechanics, "Generate", "#1660C3", "#86B6FD"),
        new Colour("tag:tempo", Mechanics, "Tempo", "#4C3BAB", "#ABAAFE"),
        new Colour("tag:aggro", Mechanics, "Aggro", "#6C748A", "#A9B4D2"),
        new Colour("tag:control", Mechanics, "Control", "#5A56C7", "#A6ACFC"),
        new Colour("tag:cost-reduction", Mechanics, "Cost cuts", "#0D3297", "#8FB3FE"),
        new Colour("tag:scaling", Mechanics, "Scaling", "#0C5B74", "#3EC5F3"),
        new Colour("tag:end-of-turn", Mechanics, "End of turn", "#1F62A4", "#79B9FE"),
        new Colour("tag:start-of-turn", Mechanics, "Start of turn", "#294549", "#13CBDE"),
        new Colour("tag:trigger", Mechanics, "Triggers", "#434A70", "#9FAEFD"),
        new Colour("tag:hero-power", Mechanics, "Hero Power", "#343A6C", "#A0AEFD"),
        new Colour("tag:shuffle", Mechanics, "Shuffle", "#392694", "#A8AAFF"),
        new Colour("tag:temporary", Mechanics, "Temporary", "#546978", "#5BBFFE"),
        new Colour("tag:bounce", Mechanics, "Bounce", "#6D62D4", "#ABA9FE"),
        new Colour("tag:outcast", Mechanics, "Outcast", "#3A49CB", "#A8BBF8"),
        new Colour("tag:choose-one", Mechanics, "Choose One", "#365158", "#27C8E8"),
        new Colour("tag:silver-hand", Mechanics, "Silver Hand", "#455B6D", "#9FB8CC"),
        new Colour("tag:volatile-skeleton", Mechanics, "Volatile Skeletons", "#0D4682", "#80B8FC"),
        // Spells and weapons: violet and rose hues.
        new Colour("school:2", Spells, "Fire", "#AC495F", "#FB8FA3"),
        new Colour("type:7", Spells, "Weapon", "#834F56", "#DDA2A9"),
        new Colour("school:1", Spells, "Arcane", "#705EB4", "#B5A5FF"),
        new Colour("school:6", Spells, "Shadow", "#503A61", "#C1A9D6"),
        new Colour("school:3", Spells, "Frost", "#7C638C", "#C3A8D5"),
        new Colour("type:5", Spells, "Spell", "#6F3680", "#D799EA"),
        new Colour("school:5", Spells, "Holy", "#9A4E8F", "#E694D8"),
        new Colour("school:7", Spells, "Fel", "#6D225F", "#E893D4"),
        new Colour("school:4", Spells, "Nature", "#862C57", "#F590B9"),
        // The remix's own.
        new Colour("tag:secret", Spells, "Secrets", "#551686", "#C79FF7"),
        new Colour("tag:freeze", Spells, "Freeze", "#843FA9", "#D09BF0"),
        new Colour("tag:burn", Spells, "Burn", "#942B81", "#E893D4"),
        new Colour("tag:overload", Spells, "Overload", "#9556BF", "#C8A3E4"),
        new Colour("tag:discard", Spells, "Discard", "#BE4282", "#E69ABB"),
        new Colour("tag:self-damage", Spells, "Self-damage", "#A72761", "#F690B4"),
        new Colour("tag:invoke", Spells, "Invoke", "#7E4B7A", "#E295DC"),
        new Colour("tag:corrupt", Spells, "Corrupt", "#9C617B", "#CFA8B7"),
        new Colour("tag:chaos", Spells, "Chaos", "#750C3D", "#F78FB1"),
        new Colour("tag:removal", Spells, "Removal", "#694A99", "#C1A1FB"),
        new Colour("tag:aoe", Spells, "Area damage", "#6D177E", "#D998E7"),
        new Colour("tag:silence", Spells, "Silence", "#6B32A0", "#C69FF7"),
        new Colour("tag:transform", Spells, "Transform", "#6D3B58", "#EF91C7"),
        new Colour("tag:bomb", Spells, "Bombs", "#53347E", "#C1A0FA"),
        new Colour("tag:asteroid", Spells, "Asteroids", "#85136B", "#EB92CE"),
        new Colour("tag:hero-attack", Spells, "Hero attack", "#B23AAA", "#ED9EE5"),
        new Colour("tag:void-soul", Spells, "Void Souls", "#675167", "#C4ABC4"),
        new Colour("tag:soul-fragment", Spells, "Soul Fragments", "#5E2B4B", "#DC9FC2"),
        new Colour("tag:abyssal-curse", Spells, "Abyssal Curse", "#8B5FA5", "#CD9FE9"),
        new Colour("tag:combo", Spells, "Combo", "#944166", "#F490B9"),
    };

    // A key the table does not list (a minion type or spell school no pool card has yet): its family's grey of the family's
    // hue; a key of no family: a neutral grey.
    internal static readonly Colour[] Fallbacks =
    {
        new Colour("race:", Tribes, "another minion type", "#6E5A4C", "#CDB7A7"),
        new Colour("kw:", Mechanics, "another keyword", "#4A5A6A", "#AABBCC"),
        new Colour("school:", Spells, "another spell school", "#5E4F6A", "#C2B0D0"),
        new Colour("", null, "anything else", "#55555A", "#B8B8BE"),
    };

    private static readonly Dictionary<string, Colour> byKey = Table.ToDictionary(c => c.Key, StringComparer.Ordinal);

    // The key's colours: its row, or its family's fallback.
    internal static Colour For(string key)
    {
        if (key != null && byKey.TryGetValue(key, out Colour row)) return row;
        return Fallbacks.First(f => f.Key.Length == 0 || key != null && key.StartsWith(f.Key, StringComparison.Ordinal));
    }

    internal static string Fill(string key) => For(key).Fill;
    internal static string Border(string key) => For(key).Border;
    internal static string Family(string key) => For(key).Family;

    // The remix's archetype tags (remix/pool/archetypes.json, the picks' tags) that are a client archetype key: shown with the
    // client archetype's row (colour) and name. Every other tag is "tag:<tag>" (KeyOf), with a row and label of its own.
    internal static readonly IReadOnlyDictionary<string, string> RemixTagKeys = new Dictionary<string, string>(StringComparer.Ordinal)
    {
        { "beast", "race:20" }, { "dragon", "race:24" }, { "murloc", "race:14" }, { "pirate", "race:23" }, { "demon", "race:15" },
        { "elemental", "race:18" }, { "mech", "race:17" }, { "totem", "race:21" }, { "undead", "race:11" }, { "naga", "race:92" },
        { "draenei", "race:2" },
        { "taunt", "kw:190" }, { "deathrattle", "kw:217" }, { "battlecry", "kw:218" }, { "divine-shield", "kw:194" },
        { "lifesteal", "kw:685" }, { "fel", "school:7" }, { "rush", "kw:791" }, { "charge", "kw:197" }, { "windfury", "kw:189" }, { "poisonous", "kw:363" },
        { "stealth", "kw:191" }, { "spell-damage", "kw:192" }, { "discover", "kw:415" },
        { "spell", "type:5" }, { "weapon", "type:7" }, { "steal", RunRemixScreen.ThiefKey },
    };

    internal const string TagKey = "tag:";

    // A remix tag's archetype key: the client archetype's (RemixTagKeys), else "tag:<tag>".
    internal static string KeyOf(string tag) =>
        tag == null ? null : RemixTagKeys.TryGetValue(tag, out string key) ? key : TagKey + tag;

    // Every remix archetype tag's short name: Spanish, English. RunArchetypePlatesTests keeps it equal to archetypes.json's tags.
    internal static readonly IReadOnlyDictionary<string, string[]> TagLabels = new Dictionary<string, string[]>(StringComparer.Ordinal)
    {
        // The client's archetypes (RemixTagKeys; the screen shows the client's own name when it has one).
        { "beast", new[] { "Bestia", "Beast" } }, { "dragon", new[] { "Dragón", "Dragon" } }, { "murloc", new[] { "Múrloc", "Murloc" } },
        { "pirate", new[] { "Pirata", "Pirate" } }, { "demon", new[] { "Demonio", "Demon" } }, { "elemental", new[] { "Elemental", "Elemental" } },
        { "mech", new[] { "Mecánico", "Mech" } }, { "totem", new[] { "Tótem", "Totem" } }, { "undead", new[] { "No-muerto", "Undead" } },
        { "naga", new[] { "Naga", "Naga" } }, { "draenei", new[] { "Draenei", "Draenei" } },
        { "taunt", new[] { "Provocar", "Taunt" } }, { "deathrattle", new[] { "Último aliento", "Deathrattle" } },
        { "battlecry", new[] { "Grito de batalla", "Battlecry" } }, { "divine-shield", new[] { "Escudo divino", "Divine Shield" } },
        { "lifesteal", new[] { "Robo de vida", "Lifesteal" } }, { "rush", new[] { "Embestida", "Rush" } }, { "charge", new[] { "Carga", "Charge" } },
        { "windfury", new[] { "Viento furioso", "Windfury" } }, { "poisonous", new[] { "Venenoso", "Poisonous" } },
        { "stealth", new[] { "Sigilo", "Stealth" } }, { "spell-damage", new[] { "Daño con hechizos", "Spell Damage" } },
        { "discover", new[] { "Descubrir", "Discover" } }, { "spell", new[] { "Hechizo", "Spell" } }, { "weapon", new[] { "Arma", "Weapon" } },
        { "steal", new[] { "Ladrón", "Thief" } },
        // The remix's own.
        { "heal", new[] { "Curación", "Healing" } }, { "armor", new[] { "Armadura", "Armor" } }, { "secret", new[] { "Secretos", "Secrets" } },
        { "jade", new[] { "Jade", "Jade" } }, { "cthun", new[] { "C'Thun", "C'Thun" } }, { "quest", new[] { "Misión", "Quest" } },
        { "overload", new[] { "Sobrecarga", "Overload" } }, { "discard", new[] { "Descarte", "Discard" } }, { "freeze", new[] { "Congelar", "Freeze" } },
        { "choose-one", new[] { "Elige uno", "Choose One" } }, { "evolve", new[] { "Evolucionar", "Evolve" } },
        { "self-damage", new[] { "Autodaño", "Self-damage" } }, { "enrage", new[] { "Enfurecer", "Enrage" } },
        { "sacrifice", new[] { "Sacrificio", "Sacrifice" } }, { "resurrect", new[] { "Resucitar", "Resurrect" } },
        { "hero-power", new[] { "Poder de héroe", "Hero Power" } }, { "shuffle", new[] { "Barajar", "Shuffle" } },
        { "temporary", new[] { "Temporales", "Temporary" } }, { "bounce", new[] { "Devolver", "Bounce" } }, { "libram", new[] { "Libram", "Libram" } },
        { "lackey", new[] { "Lacayos", "Lackeys" } }, { "excavate", new[] { "Excavar", "Excavate" } }, { "starship", new[] { "Nave estelar", "Starship" } },
        { "invoke", new[] { "Invocar", "Invoke" } }, { "corrupt", new[] { "Corromper", "Corrupt" } }, { "frenzy", new[] { "Frenesí", "Frenzy" } },
        { "corpse", new[] { "Cadáveres", "Corpses" } }, { "outcast", new[] { "Outcast", "Outcast" } }, { "hero-attack", new[] { "Ataque del héroe", "Hero attack" } },
        { "fel", new[] { "Vil", "Fel" } },
        { "asteroid", new[] { "Asteroides", "Asteroids" } }, { "handbuff", new[] { "Mejora en mano", "Hand buff" } },
        // remix 9.12: the named things a class's cards hand each other.
        { "void-soul", new[] { "Almas del vacío", "Void Souls" } },
        { "treant", new[] { "Antárboles", "Treants" } },
        { "silver-hand", new[] { "Mano de Plata", "Silver Hand" } },
        { "imp", new[] { "Diablillos", "Imps" } },
        { "soul-fragment", new[] { "Fragmentos de alma", "Soul Fragments" } },
        { "abyssal-curse", new[] { "Maldición abisal", "Abyssal Curse" } },
        { "volatile-skeleton", new[] { "Esqueletos volátiles", "Volatile Skeletons" } },
        { "token", new[] { "Fichas", "Tokens" } }, { "combo", new[] { "Combo", "Combo" } }, { "buff", new[] { "Mejoras", "Buffs" } },
        { "cost-reduction", new[] { "Abaratar", "Cost cuts" } }, { "scaling", new[] { "Crecimiento", "Scaling" } },
        { "end-of-turn", new[] { "Fin de turno", "End of turn" } }, { "ramp", new[] { "Maná extra", "Ramp" } }, { "big", new[] { "Cartas grandes", "Big" } },
        { "start-of-turn", new[] { "Inicio de turno", "Start of turn" } }, { "recruit", new[] { "Reclutar", "Recruit" } },
        { "draw", new[] { "Robo", "Draw" } }, { "generate", new[] { "Generar", "Generate" } }, { "tempo", new[] { "Tempo", "Tempo" } },
        { "removal", new[] { "Eliminación", "Removal" } }, { "aoe", new[] { "Daño en área", "Area damage" } }, { "aggro", new[] { "Agresivo", "Aggro" } },
        { "burn", new[] { "Daño directo", "Burn" } }, { "bomb", new[] { "Bombas", "Bombs" } }, { "chaos", new[] { "Caos", "Chaos" } },
        { "control", new[] { "Control", "Control" } }, { "hero", new[] { "Héroes", "Heroes" } }, { "legendary", new[] { "Legendarias", "Legendaries" } },
        { "silence", new[] { "Silenciar", "Silence" } }, { "transform", new[] { "Transformar", "Transform" } },
        { "trigger", new[] { "Disparadores", "Triggers" } }, { "location", new[] { "Lugares", "Locations" } },
    };

    // A remix tag's name in the client's language (Spanish when the locale starts with "es", zhCN from PluginText);
    // null for a tag not listed.
    internal static string Label(string tag, string locale)
    {
        if (tag == null || !TagLabels.TryGetValue(tag, out string[] names)) return null;
        if (PluginText.IsChinese(locale)) return PluginText.Get(locale, "archetype." + tag, names[1]);
        return names[locale != null && locale.StartsWith("es", StringComparison.Ordinal) ? 0 : 1];
    }

    // The plate a card shows: its key (the colour) and label. leaning: the card's remix tags that lean the offers toward it, the
    // one that leans it most first (RunDeckProfile.LeaningTags, the weighting's own sum); count: deck cards of a tag
    // (RunDeckProfile.Count). The first leaning tag with a name: the client's name for a client archetype (clientName), else the
    // remix's (Label), "Curación (4)". No leaning tag: the client archetype the card shares with most deck cards (shared,
    // RunRemixScreen.OfferArchetypes, already named), "Battlecry (5)". Null when there is neither (no plate).
    internal static KeyValuePair<string, string>? Plate(IEnumerable<string> leaning, Func<string, int> count,
        IReadOnlyList<KeyValuePair<string, int>> shared, Func<string, string> clientName, string locale)
    {
        foreach (string tag in leaning ?? Enumerable.Empty<string>())
        {
            string key = KeyOf(tag);
            if (key == null) continue;
            string name = null;
            if (key != TagKey + tag && clientName != null)
            {
                try { name = clientName(key); }
                catch (Exception) { name = null; }
            }
            if (string.IsNullOrEmpty(name)) name = Label(tag, locale);
            if (string.IsNullOrEmpty(name)) continue;
            int n = count == null ? 0 : count(tag);
            return new KeyValuePair<string, string>(key, n > 0 ? name + " (" + n + ")" : name);
        }
        if (shared == null || shared.Count == 0) return null;
        var labels = RunRemixScreen.ArchetypeLabels(shared.Take(1), clientName);
        return labels.Count == 0 ? (KeyValuePair<string, string>?)null : labels[0];
    }

    // remix 8.48: the log's line of what the deck leans to; "nowhere" when it leans to nothing (8.47 printed "deck leans to ").
    internal static string LeansLine(IEnumerable<string> leans)
    {
        var list = (leans ?? Enumerable.Empty<string>()).Where(l => !string.IsNullOrEmpty(l)).ToList();
        return list.Count == 0 ? "the deck leans nowhere yet (a card shows its own archetype)" : "deck leans to " + string.Join(", ", list);
    }

    // remix 8.48: what an offered card's plate waits on. null: the template is there, make the plate; Wait: the stock template
    // is loading, try again next frame; else why there is no plate (logged; the archetype then shows nothing, never a line).
    internal const string Wait = "wait";
    internal static string PlateWait(bool ready, bool loading, bool broken, string stockFailed)
    {
        if (ready) return null;
        if (broken) return "the client's minion-type plate could not be copied this session";
        if (loading) return Wait;
        return "no minion-type plate to copy" + (stockFailed != null ? " (stock card: " + stockFailed + ")" : "");
    }

    // The name's size against the card's own minion-type text (a tag under the card reads a step below the card's own text).
    internal const float Text = 0.9f;
    // The widest the plate may be, in card widths; the gap between the card's bottom edge and the plate's top, in card heights.
    internal const float MaxWidth = 0.96f, Gap = 0.02f;

    internal struct PlateFit
    {
        // The plate's height against the client's plate, the name's size against the client's text, the widest the name may
        // be at the client's text size (cut past it: RunAffixPlates.Shorten; infinity when it fits), and the plate's scale
        // (below 1 only when even a cut name would not fit).
        internal float Size, Text, Cap, Scale;
        internal bool Shorten => !float.IsInfinity(Cap);
    }

    // One plate for a name `name` wide and `textH` tall at the client's own text size, at most `room` wide (all in client plate
    // heights): RunAffixPlates.FitRow on one name, the names at most Text, never below RunAffixPlates.MinText (cut instead).
    internal static PlateFit Fit(float name, float textH, float room)
    {
        if (textH <= 0 || room <= 0) return new PlateFit { Size = 1f, Text = 1f, Cap = float.PositiveInfinity, Scale = 1f };
        float tall = textH / RunAffixPlates.TextShare;
        RunAffixPlates.RowFit fit = RunAffixPlates.FitRow(new[] { name }, textH, room, Text * tall, RunAffixPlates.Gap, RunAffixPlates.MinText);
        float wide = Wide(fit.Shorten ? Math.Min(name, fit.Cap) : name, fit.Text, fit.Size);
        return new PlateFit { Size = fit.Size, Text = fit.Text, Cap = fit.Cap, Scale = wide > room ? room / wide : 1f };
    }

    // The plate's width in client plate heights: a name `name` wide at the client's text size, at `text` of it, on a plate
    // `size` tall.
    internal static float Wide(float name, float text, float size) => RunAffixPlates.Width(name * text / size) * size;

    // Where the plate's middle goes on screen (y up): centred under the card, its top Gap card heights below the card's bottom.
    internal static void Under(float cardXMin, float cardXMax, float cardYMin, float cardHeight, float plateHeight, out float x, out float y)
    {
        x = (cardXMin + cardXMax) / 2;
        y = cardYMin - Gap * cardHeight - plateHeight / 2;
    }
}
