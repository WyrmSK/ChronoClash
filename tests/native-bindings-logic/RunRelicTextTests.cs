using System.Text.RegularExpressions;
using R = RunRelicText;

// The damage number on a relic's large card in a fight (plugin/RunRelicText.cs), and the plugin's side of it, pinned in the source.
// tests/engine-proof RelicSpellDamageTextProof compares the same numbers with the damage the engine deals.
internal static class RunRelicTextTests
{
    private const string Fireshaper = "PVPDR_SCH_Passive23", Bulwark = "ULDA_045", Energy = "ULDA_118";
    private const string FireEn = "After you cast a spell, deal $1 damage to a random enemy.", FireEs = "inflige $1 p. de daño a un enemigo aleatorio.";

    private static void Check(bool ok, string name)
    {
        if (!ok) throw new Exception("run relic text: " + name);
        Console.WriteLine("PASS run relic text: " + name);
    }

    // What the client's builder makes of a text given these two numbers: a raised "$N" between asterisks, else the plain number.
    private static string Shown(string raw, R.Raise raise) =>
        Regex.Replace(raw, @"\$(\d+)", m => raise.None ? m.Groups[1].Value : "*" + raise.Of(int.Parse(m.Groups[1].Value)) + "*");

    internal static void Run(string root)
    {
        // The report: Fireshaper with Robe of the Magi (Spell Damage +3).
        Check(Shown(FireEn, R.For(Fireshaper, 3, 0, false)) == "After you cast a spell, deal *4* damage to a random enemy."
            && Shown(FireEs, R.For(Fireshaper, 3, 0, false)) == "inflige *4* p. de daño a un enemigo aleatorio.", "Fireshaper with Spell Damage +3 says 4, marked, in English and Spanish");
        Check(R.For(Fireshaper, 0, 0, false).None && R.For(Fireshaper, 0, 0, true).None && Shown(FireEn, R.For(Fireshaper, 0, 0, false)).Contains("deal 1 damage"),
            "with no Spell Damage the text is the printed one, unmarked");
        Check(R.For(Fireshaper, 3, 1, false).Of(1) == 8 && R.For(Fireshaper, 0, 1, false).Of(1) == 2 && R.For(Fireshaper, 3, 2, false).Of(1) == 16,
            "doubled spell damage doubles the sum, once for each");
        // The user: the card must say Spell Damage counts. Its own text stays, with the client's words under it, in its language.
        string Noted(string locale, string raw) => CardDefOverrideRules.Text(new CardDefOverride { CardId = Fireshaper, Lines = { R.Note() } }, locale, raw, null);
        Check(Noted("enUS", FireEn) == FireEn + "\n<i>(Improved by <b>Spell Damage</b>)</i>" && Noted("esES", FireEs).EndsWith("(Mejora con el <b>daño con hechizos</b>)</i>")
            && Noted("frFR", "x") != Noted("enUS", "x") && !ReferenceEquals(R.Note(), R.Note()), "a relic that adds Spell Damage says so");
        Check(File.ReadAllText(Path.Combine(root, "plugin", "NativeRunAffixDisplay.cs")).Contains("RunRelicText.Cards.Select(SpellDamageNote)"), "the note is on the run's screens and in its fights");
        Check(R.For(Fireshaper, -3, 0, false).Of(1) == 0, "never below 0");

        // Primordial Bulwark deals its own damage as a spell, so Owlonius doubles its bonus; Fireshaper's enchantment gets it once.
        Check(R.For(Bulwark, 3, 0, false).Of(20) == 23 && R.For(Bulwark, 3, 1, false).Of(20) == 46 && R.For(Bulwark, 4, 0, true).Of(20) == 28
            && R.For(Fireshaper, 4, 0, true).Of(1) == 5, "Primordial Bulwark adds it too, and Owlonius counts for spells only");
        foreach (string locale in new[] { "", ".esES", ".esMX" })
        {
            string raw = File.ReadLines(Path.Combine(root, "facts", "violet-hold-2026-09" + locale + ".json")).First(l => l.Contains("\"" + Bulwark + "\""));
            Check(Shown(raw, R.For(Bulwark, 3, 0, false)).Contains("*23*") && !Shown(raw, default).Contains('*'), "Primordial Bulwark's own text says 23 (" + (locale == "" ? "enUS" : locale.Substring(1)) + ")");
        }

        // A relic whose damage does not add it keeps its number, even written with a "$".
        Check(R.For(Energy, 3, 1, true).None && Shown("deal $1 damage", R.For(Energy, 3, 1, true)) == "deal 1 damage" && R.For(null, 3, 0, false).None,
            "a relic that does not add Spell Damage keeps its number");
        Check(R.Cards.OrderBy(c => c, StringComparer.Ordinal).SequenceEqual(new[] { Fireshaper, Bulwark }), "the relics that add it");

        string native = File.ReadAllText(Path.Combine(root, "plugin", "NativeRunRelicStrips.cs"));
        Check(native.Contains("relic.Side == \"player\" ? state?.GetFriendlySidePlayer() : state?.GetOpposingSidePlayer()"),
            "the player's relics read the player's Spell Damage, the boss's the boss's");
        Check(native.Contains("TextUtils.TransformCardText(CardTextBuilder.GetRawCardTextInHand(relic.Card),") && native.Contains("DamageBonus = raise.Bonus, DamageBonusDouble = raise.Doubles")
            && native.Contains("SetCardDefPowerTextOverride(raise.None ? null :"), "the client writes and marks the number from the card's own text; with nothing to add its text is untouched");
        Check(native.Contains("if (relic == null || onVisit || numbersOff ||") && native.Contains("numbersOff = true;"),
            "only in a fight; a failure leaves the printed numbers, warned once");
    }
}
