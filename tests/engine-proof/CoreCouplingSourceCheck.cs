using System.Text.RegularExpressions;
using SabberStoneCore.Model;

internal static class CoreCouplingSourceCheck
{
    // Re-baselined on main after Classic mode, #396, #391, #395 (+3), and C'Thun ritual display OG_280 (+1) = 1392.
    // The Monster Hunt branch adds 48 existing run and Wild-card literals.
    // The remix merge (upstream ee54101c) adds the remix's existing run code outside CardSets (cost treasures, boss rules,
    // run helpers): 1603.
    // +30: literals matched by Cards.All once #468 pre-seeded the post-2019 Wild facts.
    // +3: remix literals also matched by those facts; +4: the rules Uldum and Dragons need outside CardSets
    // (DRG_007, DRG_068, ULD_131p, ULD_711p3).
    // +1 (remix 8.49): Missile Pod's damage stand-in in SubSpellRecipes (SC_409), the registry every stand-in lives in.
    // +56 (remix 8.55): stand-in rows in that same registry: the Titans' abilities, Galakrond, and the single-card rows for every
    // implemented card whose damage, destroy or transform the client authors nothing for. The relics' own table lives in CardSets.
    // Client set references +1: PlayCard shows an Invoke its Galakrond before the PLAY block (RemixInvokeFx).
    // +9 (remix 8.58): the Starship's Launch card and Banshee trigger slot (StarshipRules), and the pieces' stand-in rows.
    // +21 (remix 8.58): the later Wild cards whose own play effect is a deck spawn, in PowerHistory's list of those.
    // +12 (remix 8.58): the stand-ins of the locations whose activation showed nothing, in the recipe table.
    // +4 (remix 8.58): Bola Shot, Primordial Bulwark, From De Other Side and Gigafin in the same table.
    // The remix 8.60 union: 8.58 counted 1743 without the 8.52 and 8.57 branches beside it; together, and after 8.61: 1748.
    // +2 (remix 8.62): the rows of the Hunter shots the plugin keeps off their own missile.
    // remix 8.68: the stand-in rows of TSC_001, ETC_520 and TIME_603 in the recipe table (1752), and Choose.cs telling
    // RemixAlteracHeroes that a chosen hero starts turning (+1 reference).
    // +6 (remix 8.75): the rows of that table for a single silent spell.
    // +1 (remix 8.80): OldGodRules.CanWithdraw tells C'Thun's activation apart. +2 (remix 8.88): Radiant Aegis and its enchantment in
    // the remix's own card list (RemixCodeCards).
    // +7 (remix 8.99 and 9.2): the faces and enchantments of the Mage and Druid relics and Overtime, in that same card list.
    // +5 (Demon Hunter and Death Knight): the stand-in rows of five silent Death Knight cards in the recipe table.
    // +1 (0.1.4): Azari's Devour, a silent boss power, in the same table.
    // +7 (0.1.4): the Golem, the potion and the weapon a player crafts, among the cards composed of two parts (GeneratedDefinitionRules).
    // Client set references +1 (remix 9.14): the companions' rules use RemixKit's board helpers (RunCompanionRules).
    private const int CardIdLimit = 1781;
    private const int ClientSetReferenceLimit = 41;
    private static readonly Regex ClientSetReference = new(@"\bCardSets\s*\.\s*Client\s*\.\s*Sets\s*[.;]");

    [GroupProof("core-coupling")]
    internal static void Run()
    {
        string src = UntouchableBoardSourceCheck.EngineSrc();
        string cardSets = Path.Combine(src, "CardSets") + Path.DirectorySeparatorChar;
        var catalog = Cards.All.Select(card => card.Id).ToHashSet(StringComparer.Ordinal);
        SelfTest(catalog);
        int ids = 0, references = 0;
        foreach (string file in Directory.EnumerateFiles(src, "*.cs", SearchOption.AllDirectories))
        {
            if (file.StartsWith(cardSets, StringComparison.Ordinal)) continue;
            var count = Count(File.ReadAllText(file), catalog);
            ids += count.Ids;
            references += count.References;
        }
        string counts = $"{ids}/{CardIdLimit} card-ID literals, {references}/{ClientSetReferenceLimit} client set references";
        Core2026Proof.Check(ids <= CardIdLimit && references <= ClientSetReferenceLimit, "Core coupling grew: " + counts);
        Console.WriteLine("PASS core coupling: " + counts);
    }

    private static (int Ids, int References) Count(string source, HashSet<string> catalog)
    {
        int ids = 0;
        string code = UntouchableBoardSourceCheck.Strip(source, literal =>
        {
            int start = literal[0] == '@' ? 2 : 1;
            if (catalog.Contains(literal[start..^1])) ids++;
        });
        return (ids, ClientSetReference.Matches(code).Count);
    }

    private static void SelfTest(HashSet<string> catalog)
    {
        Core2026Proof.Check(Count("""
            var first = "Core_LOE_115";
            var second = @"Core_LOE_115";
            var unknown = "NOTACARD_999";
            // "Core_LOE_115"
            """, catalog) == (2, 0), "Core coupling counts repeated mixed-case catalog IDs and skips unknown IDs");
        Core2026Proof.Check(Count("""
            using SabberStoneCore.CardSets.Client.Sets;
            var value = SabberStoneCore.CardSets.Client.Sets.SomeCard.Value;
            // using SabberStoneCore.CardSets.Client.Sets;
            var text = "CardSets.Client.Sets.Fake";
            """, catalog) == (0, 2), "Core coupling counts client-set imports and qualified references");
    }
}
