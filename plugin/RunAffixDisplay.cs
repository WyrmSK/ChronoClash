using System;
using System.Collections.Generic;
using System.Linq;

// How the client shows a run's affixes on the card itself, in and out of a match: each affix id
// (SabberStoneCore.Actions.RunAffixes.Known) as client tags and text in the client's own style, merged per card id into
// one CardDefOverride. Client-free and engine-free, so native-bindings-logic tests it; NativeRunAffixDisplay feeds it the
// run state and hands the result to CardDefOverrides.
//
// Affixes read like the client's keywords:
// - On the card, the first line of its text names the affixes in bold, each in its tier's color, as the client names
//   keywords ("Aprendiz. Fortificado.": CardDefOverride.Lead). Nothing else is added to the text. On the run screens each
//   name shows on a plate of its tier instead (CardDefOverride.Plates, RunAffixPlates) and the text leaves that line out.
// - Beside the card, one panel per affix explains it, next to the client's keyword panels (CardDefOverride.Panels,
//   which CardDefOverrides shows through the client's own TooltipPanelManager): title the affix's name, text what it
//   does. English, with Spanish for esES/esMX; a keyword inside a panel ("Deathrattle:") is the client's word.
// - Keywords and Deathrattle/Battlecry set their tags, so the client's own panel for that keyword shows too.
// - Numbers change the card's numbers (cost, attack, health, a weapon's durability); the panel says by how much.
// Numbers stack (a card can hold "cost-1" twice: "Barato x2.", "Cuesta (2) menos."); every other affix shows once, as
// the engine applies it once.
internal static class RunAffixDisplay
{
    private const int Taunt = 190, DivineShield = 194, Windfury = 189, Stealth = 191, SpellPower = 192, Elusive = 311,
        ElusiveHeroPowers = 332, Poisonous = 363, Lifesteal = 685, Rush = 791, Echo = 846, Reborn = 1085, Twinspell = 1193,
        MegaWindfury = 1207, Deathrattle = 217, Battlecry = 218, ImmuneWhileAttacking = 373, Immune = 240, Discover = 415;

    private static readonly HashSet<string> Stacking = new HashSet<string>(StringComparer.Ordinal) {
        "spell-damage", "empowered", "cost-1", "cost-2", "durability", "veteran", "reinforced", "sharpened", "lightened" };

    private static Dictionary<string, string> Spanish(string en, string es) =>
        new Dictionary<string, string> { { "enUS", en }, { "esES", es }, { "esMX", es } };

    private static string K(int tag) => "{k:" + tag + "}";

    private static Action<CardDefOverride> Say(string en, string es) => e => e.Lines.Add(Spanish(en, es));

    private static Action<CardDefOverride> Deathrattle_(string en, string es) => e =>
    {
        e.SetTags[Deathrattle] = 1;
        e.Lines.Add(Spanish("<b>" + K(Deathrattle) + ":</b> " + en, "<b>" + K(Deathrattle) + ":</b> " + es));
    };

    private static Action<CardDefOverride> Battlecry_(string en, string es) => e =>
    {
        e.SetTags[Battlecry] = 1;
        e.Lines.Add(Spanish("<b>" + K(Battlecry) + ":</b> " + en, "<b>" + K(Battlecry) + ":</b> " + es));
    };

    // What one affix adds. Kept in step with RunAffixes.Apply (what the engine plays); RunAffixDisplayTests fails when the
    // engine's catalog has an id this table does not.
    private static readonly Dictionary<string, Action<CardDefOverride>> Affixes = new Dictionary<string, Action<CardDefOverride>>(StringComparer.Ordinal)
    {
        // Keywords.
        { "taunt", e => Keyword(e, Taunt) },
        { "rush", e => Keyword(e, Rush) },
        { "lifesteal", e => Keyword(e, Lifesteal) },
        { "elusive", e => { Keyword(e, Elusive); e.SetTags[ElusiveHeroPowers] = 1; } },
        { "divine-shield", e => Keyword(e, DivineShield) },
        { "windfury", e => Keyword(e, Windfury) },
        { "poisonous", e => Keyword(e, Poisonous) },
        { "stealth", e => Keyword(e, Stealth) },
        { "reborn", e => Keyword(e, Reborn) },
        { "mega-windfury", e => { Keyword(e, MegaWindfury); e.SetTags[Windfury] = 1; } },
        { "echo", e => Keyword(e, Echo) },
        { "twinspell", e => Keyword(e, Twinspell) },
        { "deathrattle-copy", Deathrattle_("Summon a plain copy of this minion (no affixes).", "Invoca una copia normal de este esbirro (sin afijos).") },
        { "battlecry-discover", Battlecry_("<b>" + K(Discover) + "</b> a card.", "<b>Descubre</b> una carta.") },
        { "immune-attacking", e => { e.SetTags[ImmuneWhileAttacking] = 1; e.Lines.Add(Spanish(
            "Your hero is <b>" + K(Immune) + "</b> while attacking.", "Tu héroe es <b>Inmune</b> mientras ataca.")); } },

        // Numbers (they stack).
        { "spell-damage", e => Shift(e, SpellPower, 1) },
        { "empowered", e => Shift(e, SpellPower, 2) },
        { "cost-1", e => Shift(e, CardDefOverrideRules.Cost, -1) },
        { "cost-2", e => Shift(e, CardDefOverrideRules.Cost, -2) },
        // A weapon's Durability is the HEALTH tag on the client's definition (Actor.UpdateHealthTextMesh(EntityDef)).
        { "durability", e => Shift(e, CardDefOverrideRules.Health, 1) },
        { "veteran", e => { Shift(e, CardDefOverrideRules.Attack, 1); Shift(e, CardDefOverrideRules.Health, 1); } },
        { "reinforced", e => Shift(e, CardDefOverrideRules.Health, 2) },
        { "sharpened", e => Shift(e, CardDefOverrideRules.Attack, 1) },

        // Effects.
        { "fortified", Say("When played, gain 2 Armor.", "Al jugarla, obtienes 2 de Armadura.") },
        { "scholar", Battlecry_("Draw a card.", "Roba una carta.") },
        { "last-gift", Deathrattle_("Restore 2 Health to your hero.", "Restaura 2 de Salud a tu héroe.") },
        { "apprentice", Deathrattle_("Add a Coin to your hand.", "Añade una Moneda a tu mano.") },
        { "recycling", Deathrattle_("Draw 2 cards.", "Roba 2 cartas.") },
        { "soulbound", Deathrattle_("Draw a card.", "Roba una carta.") },
        { "vengeance", Say("Whenever this survives damage, gain +1 Attack.", "Cada vez que sobrevive al daño, obtiene +1 de ataque.") },
        { "parasite", Say("After this attacks and kills a minion, gain +1/+1.", "Después de atacar y matar a un esbirro, obtiene +1/+1.") },
        { "spellforged", Say("Whenever you cast a spell, gain +1/+1.", "Cada vez que lanzas un hechizo, obtiene +1/+1.") },
        { "bloodforged", Say("Whenever your hero takes damage, gain +2 Attack.", "Cada vez que tu héroe recibe daño, obtiene +2 de ataque.") },
        { "necromancer", Say("Whenever another friendly minion dies, gain +1/+1.", "Cada vez que muere otro esbirro aliado, obtiene +1/+1.") },
        { "repairing", Say("After your hero attacks and kills a minion, gain +1 Durability.",
            "Después de que tu héroe ataque y mate a un esbirro, obtiene +1 de Durabilidad.") },
        { "executioner", Say("After your hero attacks and kills a minion, gain +1 Attack.",
            "Después de que tu héroe ataque y mate a un esbirro, obtiene +1 de ataque.") },
        { "arcane-blade", Say("<b>" + K(SpellPower) + " +2</b> while equipped.", "<b>" + K(SpellPower) + " +2</b> mientras está equipada.") },
        // Spell Damage for this spell only: one line with the total, written after every affix (Finish).
        { "potent", e => { } },
        { "overcharged", e => { } },
        { "resourceful", Say("Draw a card.", "Roba una carta.") },
        { "refund", Say("Gain 1 Mana Crystal this turn only.", "Obtienes 1 cristal de maná solo este turno.") },
        { "replication", Say("Shuffle a plain copy of this card (no affixes) into your deck.", "Baraja una copia normal de esta carta (sin afijos) en tu mazo.") },

        // remix.8, legendary.
        { "echo-infinite", Say("When played, add a copy of this to your hand that costs (1) more.",
            "Al jugarla, añade a tu mano una copia de esta carta que cuesta (1) más.") },
        { "multiplier", Say("Whenever this attacks, summon a plain copy of it (no affixes).", "Cada vez que ataca, invoca una copia normal de sí mismo (sin afijos).") },
        { "legacy", Deathrattle_("Shuffle 3 golden copies of this (no affixes) into your deck.", "Baraja 3 copias doradas de esta carta (sin afijos) en tu mazo.") },
        { "evolution", Say("If this is on the board when you win a fight, it gains +1/+1 for the rest of the run.",
            "Si está en la mesa cuando ganas una pelea, obtiene +1/+1 por el resto de la run.") },
        { "soul-collector", Say("After this attacks and kills a minion, gain +1 Attack for the rest of the run.",
            "Después de atacar y matar a un esbirro, obtiene +1 de ataque por el resto de la run.") },
        { "domination", Say("After this attacks and kills a minion, that minion comes back on your side with 1 Health.",
            "Después de atacar y matar a un esbirro, ese esbirro vuelve de tu lado con 1 de Salud.") },
        { "immortal-soul", Deathrattle_("The first time a copy of this dies each fight, return it to your hand. It costs (0).",
            "La primera vez que muere una copia en cada pelea, vuelve a tu mano. Cuesta (0).") },
        { "eternal", Say("Loses no Durability when your hero attacks.", "No pierde Durabilidad cuando tu héroe ataca.") },
        { "soul-steal", Say("After your hero attacks and kills a minion, gain +1/+1 for the rest of the run.",
            "Después de que tu héroe ataque y mate a un esbirro, obtiene +1/+1 por el resto de la run.") },
        { "devourer", Say("Once per turn, after your hero attacks and kills a minion, gain its Attack.",
            "Una vez por turno, después de que tu héroe ataque y mate a un esbirro, obtiene su ataque.") },
        { "eternal-knowledge", Say("Each time you cast this, it costs (1) less in every later fight of the run.",
            "Cada vez que la lanzas, cuesta (1) menos en cada pelea siguiente de la run.") },
        { "arcane-mastery", Say("Add a copy of a random spell from your deck to your hand.",
            "Añade a tu mano una copia de un hechizo al azar de tu mazo.") },

        // remix.8, mythic.
        { "cost-0", e => e.Cost = 0 },
        { "swarm", Say("At the end of your turn, fill your board with plain copies of this minion (no affixes).",
            "Al final de tu turno, llena tu tablero con copias normales de este esbirro (sin afijos).") },
        { "boomerang", Say("At the end of your turn, return this to your hand.", "Al final de tu turno, vuelve a tu mano.") },
        { "genesis", Say("When played, summon a copy of each different minion in your deck until your board is full.",
            "Al jugarla, invoca una copia de cada esbirro distinto de tu mazo hasta llenar tu tablero.") },
        { "reincarnation", Deathrattle_("Summon 2 plain copies of this minion (no affixes).", "Invoca 2 copias normales de este esbirro (sin afijos).") },

        // remix 8.19, the smithy's marks: (1) less, as the cost affixes show it; innate says where the card starts.
        { "lightened", e => Shift(e, CardDefOverrideRules.Cost, -1) },
        { "innate", Say("Starts in your opening hand.", "Empieza en tu mano inicial.") },
    };

    // Each affix's name: English, Spanish (esES/esMX).
    private static readonly Dictionary<string, string[]> Names = new Dictionary<string, string[]>(StringComparer.Ordinal)
    {
        { "taunt", new[] { "Guardian", "Guardián" } },
        { "rush", new[] { "Swift", "Veloz" } },
        { "lifesteal", new[] { "Leeching", "Vampírico" } },
        { "elusive", new[] { "Evasive", "Escurridizo" } },
        { "divine-shield", new[] { "Blessed", "Bendito" } },
        { "windfury", new[] { "Tempest", "Tempestuoso" } },
        { "poisonous", new[] { "Toxic", "Tóxico" } },
        { "stealth", new[] { "Shadowed", "Sombrío" } },
        { "reborn", new[] { "Undying", "Imperecedero" } },
        { "mega-windfury", new[] { "Hurricane", "Huracanado" } },
        { "echo", new[] { "Echoing", "Resonante" } },
        { "twinspell", new[] { "Twin", "Gemelo" } },
        { "deathrattle-copy", new[] { "Mirrored", "Reflejado" } },
        { "battlecry-discover", new[] { "Curious", "Curioso" } },
        { "immune-attacking", new[] { "Untouchable", "Intocable" } },
        { "spell-damage", new[] { "Arcane", "Arcano" } },
        { "empowered", new[] { "Empowered", "Potenciado" } },
        { "cost-1", new[] { "Cheap", "Barato" } },
        { "cost-2", new[] { "Bargain", "Ganga" } },
        { "durability", new[] { "Sturdy", "Resistente" } },
        { "veteran", new[] { "Veteran", "Veterano" } },
        { "reinforced", new[] { "Reinforced", "Reforzado" } },
        { "sharpened", new[] { "Sharpened", "Afilado" } },
        { "fortified", new[] { "Fortified", "Fortificado" } },
        { "scholar", new[] { "Scholar", "Erudito" } },
        { "last-gift", new[] { "Last Gift", "Último regalo" } },
        { "apprentice", new[] { "Apprentice", "Aprendiz" } },
        { "recycling", new[] { "Recycling", "Reciclaje" } },
        { "soulbound", new[] { "Soulbound", "Vinculado" } },
        { "vengeance", new[] { "Vengeful", "Vengativo" } },
        { "parasite", new[] { "Parasite", "Parásito" } },
        { "spellforged", new[] { "Spellforged", "Forjado en hechizos" } },
        { "bloodforged", new[] { "Bloodforged", "Forjado en sangre" } },
        { "necromancer", new[] { "Necromancer", "Nigromante" } },
        { "repairing", new[] { "Self-Repairing", "Autorreparable" } },
        { "executioner", new[] { "Executioner", "Verdugo" } },
        { "arcane-blade", new[] { "Arcane Blade", "Hoja arcana" } },
        { "potent", new[] { "Potent", "Potente" } },
        { "overcharged", new[] { "Overcharged", "Sobrecargado" } },
        { "resourceful", new[] { "Resourceful", "Ingenioso" } },
        { "refund", new[] { "Refund", "Reembolso" } },
        { "replication", new[] { "Replication", "Replicación" } },
        { "echo-infinite", new[] { "Infinite Echo", "Eco infinito" } },
        { "multiplier", new[] { "Multiplier", "Multiplicador" } },
        { "legacy", new[] { "Legacy", "Herencia" } },
        { "evolution", new[] { "Evolution", "Evolución" } },
        { "soul-collector", new[] { "Soul Collector", "Coleccionista de almas" } },
        { "domination", new[] { "Domination", "Dominación" } },
        { "immortal-soul", new[] { "Immortal Soul", "Alma inmortal" } },
        { "eternal", new[] { "Eternal", "Eterno" } },
        { "soul-steal", new[] { "Soul Steal", "Robo de alma" } },
        { "devourer", new[] { "Devourer", "Devorador" } },
        { "eternal-knowledge", new[] { "Eternal Knowledge", "Saber eterno" } },
        { "arcane-mastery", new[] { "Arcane Mastery", "Maestría arcana" } },
        { "cost-0", new[] { "Free", "Gratis" } },
        { "swarm", new[] { "Swarm", "Enjambre" } },
        { "boomerang", new[] { "Boomerang", "Bumerán" } },
        { "genesis", new[] { "Genesis", "Génesis" } },
        { "reincarnation", new[] { "Reincarnation", "Reencarnación" } },
        { "lightened", new[] { "Lightened", "Aligerado" } },
        { "innate", new[] { "Innate", "Innato" } },
    };

    // What a number affix says on its line, held `times` times: English, Spanish. Null for an affix that is not a number.
    private static string[] Numbers(string affix, int times)
    {
        switch (affix)
        {
            case "spell-damage": return new[] { "<b>" + K(SpellPower) + " +" + times + "</b>", "<b>" + K(SpellPower) + " +" + times + "</b>" };
            case "empowered": return new[] { "<b>" + K(SpellPower) + " +" + 2 * times + "</b>", "<b>" + K(SpellPower) + " +" + 2 * times + "</b>" };
            case "potent": return new[] { "<b>" + K(SpellPower) + " +" + times + "</b> for this spell only.", "<b>" + K(SpellPower) + " +" + times + "</b> solo para este hechizo." };
            case "overcharged": return new[] { "<b>" + K(SpellPower) + " +" + 3 * times + "</b> for this spell only.", "<b>" + K(SpellPower) + " +" + 3 * times + "</b> solo para este hechizo." };
            case "cost-1": return new[] { "Costs (" + times + ") less.", "Cuesta (" + times + ") menos." };
            case "cost-2": return new[] { "Costs (" + 2 * times + ") less.", "Cuesta (" + 2 * times + ") menos." };
            case "cost-0": return new[] { "Costs (0).", "Cuesta (0)." };
            // remix 8.19: the smithy's mark (remix 8.54: as many times as the copy was lightened), never doubled by a golden copy's "+" (innate's "+" says its own line, in PlusText).
            case "lightened": return new[] { "Costs (" + times + ") less.", "Cuesta (" + times + ") menos." };
            case "durability": return new[] { "+" + times + " Durability.", "+" + times + " de Durabilidad." };
            case "veteran": return new[] { "+" + times + "/+" + times + ".", "+" + times + "/+" + times + "." };
            case "reinforced": return new[] { "+" + 2 * times + " Health.", "+" + 2 * times + " de Salud." };
            case "sharpened": return new[] { "+" + times + " Attack.", "+" + times + " de ataque." };
            default: return null;
        }
    }

    // ---- remix 8.15: the "+" version of each affix (a triple merge's golden copy; RunAffixes.PlusRules says what it does).
    // Its name gets a "+" and its panel says what the "+" does in full. Kept in step with RunAffixes.Apply's plus.

    private const int Charge = 197;

    // What an affix's "+" says, by the card's type ("MINION", "WEAPON", "SPELL"; null when unknown): English, Spanish. Null:
    // the panel says what the plain affix says (what a golden copy already does twice: its Battlecry, Deathrattle and stats).
    internal static string[] PlusText(string affix, string type)
    {
        string Has(params int[] tags) => string.Join(", ", tags.Select(t => "<b>" + K(t) + "</b>"));
        string[] KeywordStep(int tag)
        {
            if (type == "WEAPON") return new[] { "Has " + Has(tag) + ". +1 Attack.", "Tiene " + Has(tag) + ". +1 de ataque." };
            if (type == "SPELL") return new[] { "Has " + Has(tag) + ". Costs (1) less.", "Tiene " + Has(tag) + ". Cuesta (1) menos." };
            return null;
        }
        switch (affix)
        {
            case "taunt": return new[] { "Has " + Has(Taunt, DivineShield) + ".", "Tiene " + Has(Taunt, DivineShield) + "." };
            case "rush": return new[] { "Has " + Has(Rush, Charge) + ".", "Tiene " + Has(Rush, Charge) + "." };
            case "lifesteal": return type == "MINION" ? new[] { "Has " + Has(Lifesteal, Taunt) + ".", "Tiene " + Has(Lifesteal, Taunt) + "." } : KeywordStep(Lifesteal);
            case "elusive": return new[] { "Has " + Has(Elusive, Stealth) + ".", "Tiene " + Has(Elusive, Stealth) + "." };
            case "divine-shield": return new[] { "Has " + Has(DivineShield) + ". At the end of your turn, it gets it back.",
                "Tiene " + Has(DivineShield) + ". Al final de tu turno, lo recupera." };
            case "windfury": return type == "MINION" ? new[] { "Has " + Has(MegaWindfury) + ".", "Tiene " + Has(MegaWindfury) + "." } : KeywordStep(Windfury);
            case "poisonous": return type == "MINION" ? new[] { "Has " + Has(Poisonous, Rush) + ".", "Tiene " + Has(Poisonous, Rush) + "." } : KeywordStep(Poisonous);
            case "stealth": return new[] { "Has " + Has(Stealth) + ". At the end of your turn, it gets it back.",
                "Tiene " + Has(Stealth) + ". Al final de tu turno, lo recupera." };
            case "reborn": return new[] { "Has " + Has(Reborn) + ". After it comes back, it comes back once more with 1 Health.",
                "Tiene " + Has(Reborn) + ". Después de volver, vuelve una vez más con 1 de Salud." };
            case "mega-windfury": return new[] { "Has " + Has(MegaWindfury) + ". Your minion is <b>" + K(Immune) + "</b> while attacking.",
                "Tiene " + Has(MegaWindfury) + ". Es <b>Inmune</b> mientras ataca." };
            case "echo": return KeywordStep(Echo);
            case "twinspell": return KeywordStep(Twinspell);
            case "immune-attacking":
            case "eternal":
                if (type != "WEAPON" && type != "SPELL") return null;
                return type == "WEAPON" ? new[] { "+1 Attack.", "+1 de ataque." } : new[] { "Costs (1) less.", "Cuesta (1) menos." };
            case "innate": return new[] { "Starts in your opening hand, and you get a copy of it.", "Empieza en tu mano inicial y obtienes una copia." };
            case "fortified": return new[] { "When played, gain 4 Armor.", "Al jugarla, obtienes 4 de Armadura." };
            case "vengeance": return new[] { "Whenever this survives damage, gain +2 Attack.", "Cada vez que sobrevive al daño, obtiene +2 de ataque." };
            case "parasite": return new[] { "After this attacks and kills a minion, gain +2/+2.", "Después de atacar y matar a un esbirro, obtiene +2/+2." };
            case "spellforged": return new[] { "Whenever you cast a spell, gain +2/+2.", "Cada vez que lanzas un hechizo, obtiene +2/+2." };
            case "bloodforged": return new[] { "Whenever your hero takes damage, gain +4 Attack.", "Cada vez que tu héroe recibe daño, obtiene +4 de ataque." };
            case "necromancer": return new[] { "Whenever another friendly minion dies, gain +2/+2.", "Cada vez que muere otro esbirro aliado, obtiene +2/+2." };
            case "repairing": return new[] { "After your hero attacks and kills a minion, gain +2 Durability.",
                "Después de que tu héroe ataque y mate a un esbirro, obtiene +2 de Durabilidad." };
            case "executioner": return new[] { "After your hero attacks and kills a minion, gain +2 Attack.",
                "Después de que tu héroe ataque y mate a un esbirro, obtiene +2 de ataque." };
            case "arcane-blade": return new[] { "<b>" + K(SpellPower) + " +4</b> while equipped.", "<b>" + K(SpellPower) + " +4</b> mientras está equipada." };
            case "resourceful": return new[] { "Draw 2 cards.", "Roba 2 cartas." };
            case "refund": return new[] { "Gain 2 Mana Crystals this turn only.", "Obtienes 2 cristales de maná solo este turno." };
            case "replication": return new[] { "Shuffle 2 plain copies of this card (no affixes) into your deck.", "Baraja 2 copias normales de esta carta (sin afijos) en tu mazo." };
            case "echo-infinite": return new[] { "When played, add a copy of this to your hand. The copies cost no more.",
                "Al jugarla, añade a tu mano una copia de esta carta. Las copias no cuestan más." };
            case "multiplier": return new[] { "Whenever this attacks, summon 2 plain copies of it (no affixes).", "Cada vez que ataca, invoca 2 copias normales de sí mismo (sin afijos)." };
            case "evolution": return new[] { "If this is on the board when you win a fight, it gains +2/+2 for the rest of the run.",
                "Si está en la mesa cuando ganas una pelea, obtiene +2/+2 por el resto de la run." };
            case "soul-collector": return new[] { "After this attacks and kills a minion, gain +2 Attack for the rest of the run.",
                "Después de atacar y matar a un esbirro, obtiene +2 de ataque por el resto de la run." };
            case "domination": return new[] { "After this attacks and kills a minion, that minion comes back on your side with 1 Health and +1/+1.",
                "Después de atacar y matar a un esbirro, ese esbirro vuelve de tu lado con 1 de Salud y +1/+1." };
            case "soul-steal": return new[] { "After your hero attacks and kills a minion, gain +2/+2 for the rest of the run.",
                "Después de que tu héroe ataque y mate a un esbirro, obtiene +2/+2 por el resto de la run." };
            case "devourer": return new[] { "Once per turn, after your hero attacks and kills a minion, gain twice its Attack.",
                "Una vez por turno, después de que tu héroe ataque y mate a un esbirro, obtiene el doble de su ataque." };
            case "eternal-knowledge": return new[] { "Each time you cast this, it costs (2) less in every later fight of the run.",
                "Cada vez que la lanzas, cuesta (2) menos en cada pelea siguiente de la run." };
            case "arcane-mastery": return new[] { "Add copies of 2 random spells from your deck to your hand.", "Añade a tu mano copias de 2 hechizos al azar de tu mazo." };
            case "cost-0": return new[] { "Costs (0). When played, draw a card.", "Cuesta (0). Al jugarla, roba una carta." };
            case "swarm": return new[] { "At the end of your turn, fill your board with plain copies of this minion (no affixes) with +1/+1.",
                "Al final de tu turno, llena tu tablero con copias normales de este esbirro (sin afijos) con +1/+1." };
            case "boomerang": return new[] { "At the end of your turn, return this to your hand. It costs (1) less each time it comes back.",
                "Al final de tu turno, vuelve a tu mano. Cuesta (1) menos cada vez que vuelve." };
            default: return null;
        }
    }

    // The number affixes whose "+" doubles the number (a golden copy keeps its own stats since 8.28).
    private static readonly HashSet<string> PlusDoubles = new HashSet<string>(StringComparer.Ordinal) {
        "spell-damage", "empowered", "cost-1", "cost-2", "potent", "overcharged" };

    // The name of an affix's "+" version: "Guardián+".
    internal static string PlusTitle(string affix, int times, string locale) => PlateName(affix, times, locale, false) + "+";

    // The color of an affix's name by its tier, in hex. The card text box shows it only through CardDefOverrides'
    // Actor.UpdateText hook (its TextColor is black and multiplies every tag color). No gold: Golden means a triple merge.
    // Dark shades, so they read on the parchment of the card's text box (remix.8.3 showed the bright ones washed out).
    internal static string TierColor(string tier)
    {
        switch (tier)
        {
            case "rare": return "#0A4FB4";
            case "epic": return "#7B1FA2";
            case RunRemixScreen.Legendary: return "#B04A00";
            case RunRemixScreen.Mythic: return "#B00000";
            default: return "#0F6E0F";
        }
    }

    // An affix's name, with "x2" when held twice. The title of its panel. No tier name: its color is the tier
    // (the user, 2026-12-05: drop "(Legendary)" and "(Mythic)").
    internal static string Title(string affix, int times, string tier, string locale)
    {
        if (PluginText.IsChinese(locale))
        {
            string chinese = PluginText.Get(locale, "affix.name." + affix, EnglishName(affix));
            return times > 1 ? chinese + " x" + times : chinese;
        }
        bool es = locale == "esES" || locale == "esMX";
        string name = Names.TryGetValue(affix, out string[] names) ? names[es ? 1 : 0] : affix;
        if (times > 1) name += " x" + times;
        return name;
    }

    // Affixes that only give a keyword the client already has (user, 2026-12-05: "si es lifesteal, es doble de lo mismo"):
    // the card names them with the client's own keyword ("Robo de vida."), in the tier's color, and the client's own
    // keyword panel explains them, so they get no panel of their own. The engine gives the card the real tag, so the
    // cards that look for a keyword (Town Crier's Rush minion) find them.
    private static readonly Dictionary<string, int> KeywordOnly = new Dictionary<string, int>(StringComparer.Ordinal)
    {
        { "taunt", Taunt }, { "rush", Rush }, { "lifesteal", Lifesteal }, { "elusive", Elusive }, { "divine-shield", DivineShield },
        { "windfury", Windfury }, { "poisonous", Poisonous }, { "stealth", Stealth }, { "reborn", Reborn },
        { "mega-windfury", MegaWindfury }, { "echo", Echo }, { "twinspell", Twinspell }, { "spell-damage", SpellPower }, { "empowered", SpellPower },
    };

    internal static bool IsKeywordOnly(string affix) => affix != null && KeywordOnly.ContainsKey(affix);

    // The name as the card's text shows it, keyword style: bold, with a period, in its tier's color. A keyword-only affix
    // shows the client's keyword ("{k:TAG}", named by CardDefOverrideRules.Line), Spell Damage with its amount.
    internal static string Header(string affix, int times, string tier, string locale)
    {
        string name;
        if (KeywordOnly.TryGetValue(affix, out int tag))
        {
            name = K(tag) + (tag == SpellPower ? " +" + times * (affix == "empowered" ? 2 : 1) : "");
        }
        else name = Title(affix, times, tier, locale);
        return "<color=" + TierColor(tier) + "><b>" + name + ".</b></color>";
    }

    // The name on the affix's plate on the run screens (RunAffixPlates): the name as the card's text shows it, with no
    // markup and no tier name (the plate's colour is the tier). A keyword-only affix is the client's keyword, Spell Damage
    // with its amount.
    internal static string PlateName(string affix, int times, string locale) => PlateName(affix, times, locale, true);

    // keyword: a keyword-only affix shows the client's keyword; false: the affix's own name (a "+" version, PlusTitle).
    private static string PlateName(string affix, int times, string locale, bool keyword)
    {
        if (keyword && KeywordOnly.TryGetValue(affix, out int tag))
            return K(tag) + (tag == SpellPower ? " +" + times * (affix == "empowered" ? 2 : 1) : "");
        if (PluginText.IsChinese(locale))
        {
            string chinese = PluginText.Get(locale, "affix.name." + affix, EnglishName(affix));
            return times > 1 ? chinese + " x" + times : chinese;
        }
        bool es = locale == "esES" || locale == "esMX";
        string name = Names.TryGetValue(affix, out string[] names) ? names[es ? 1 : 0] : affix;
        return times > 1 ? name + " x" + times : name;
    }

    internal static bool HasName(string affix) => Names.ContainsKey(affix);

    private static void Keyword(CardDefOverride entry, int tag)
    {
        if (!entry.AddKeywords.Contains(tag)) entry.AddKeywords = entry.AddKeywords.Concat(new[] { tag }).ToArray();
    }

    private static void Shift(CardDefOverride entry, int tag, int by)
    {
        entry.TagDeltas.TryGetValue(tag, out int had);
        entry.TagDeltas[tag] = had + by;
    }

    // Spell Damage from the affixes is a keyword tag too (the client counts it as the card's Spell Damage).
    private static void Finish(CardDefOverride entry)
    {
        if (entry.TagDeltas.TryGetValue(SpellPower, out int power) && power > 0)
        {
            Keyword(entry, SpellPower);
            entry.KeywordSuffix[SpellPower] = " +" + power;
        }
    }

    private static readonly string[] Locales = { "enUS", "esES", "esMX", "zhCN" };

    // The English name above is also the fallback if a zhCN resource is missing. Each localized name is a semantic
    // affix.name.<id> catalog entry, including keyword-only affixes whose golden/partial plate uses their own title.
    private static string EnglishName(string affix) => Names.TryGetValue(affix, out string[] names) ? names[0] : affix;

    private static string BodyZh(string affix)
    {
        return PluginText.TryGet("zhCN", "affix.body." + affix, out string text) ? text : null;
    }

    private static string NumbersZh(string affix, int times)
    {
        switch (affix)
        {
            case "spell-damage": return "<b>" + K(SpellPower) + " +" + times + "</b>";
            case "empowered": return "<b>" + K(SpellPower) + " +" + 2 * times + "</b>";
            case "potent": return "<b>" + K(SpellPower) + " +" + times + "</b>" + PluginText.Get("zhCN", "affix.number.potent.suffix", " for this spell only.");
            case "overcharged": return "<b>" + K(SpellPower) + " +" + 3 * times + "</b>" + PluginText.Get("zhCN", "affix.number.overcharged.suffix", " for this spell only.");
            case "cost-1": case "lightened": return PluginText.Get("zhCN", "affix.number.cost", "Costs ({0}) less.", times);
            case "cost-2": return PluginText.Get("zhCN", "affix.number.cost", "Costs ({0}) less.", 2 * times);
            case "cost-0": return PluginText.Get("zhCN", "affix.number.cost-zero", "Costs (0).");
            case "durability": return PluginText.Get("zhCN", "affix.number.durability", "+{0} Durability.", times);
            case "veteran": return PluginText.Get("zhCN", "affix.number.veteran", "+{0}/+{1}.", times, times);
            case "reinforced": return PluginText.Get("zhCN", "affix.number.health", "+{0} Health.", 2 * times);
            case "sharpened": return PluginText.Get("zhCN", "affix.number.attack", "+{0} Attack.", times);
            default: return null;
        }
    }

    // The zhCN "+" body. The English/Spanish PlusText stays the source for those languages. A missing type-specific entry
    // falls back to affix.plus.<id>, then to the English body; the completeness test insists every shipped affix is present.
    internal static string PlusZh(string affix, string type)
    {
        string key = "affix.plus." + affix;
        string suffix = type == "WEAPON" ? ".weapon" : type == "SPELL" ? ".spell" : type == "MINION" ? ".minion" : "";
        if (suffix.Length > 0 && PluginText.TryGet("zhCN", key + suffix, out string typed)) return typed;
        if (PluginText.TryGet("zhCN", key, out string text)) return text;
        return null;
    }

    // One affix's panel (held `times` times): its name, then what it does: the keywords it gives, its numbers, its own
    // lines, in English and Spanish. plus: its "+" version (PlusText, by the card's type); share: "2/3" for an affix only
    // some copies of the card hold (null: every copy).
    private static CardDefPanel Panel(string affix, int times, string tier, int[] keywords, List<Dictionary<string, string>> lines,
        bool plus = false, string type = null, string share = null)
    {
        var panel = new CardDefPanel();
        string[] numbers = Numbers(affix, plus && PlusDoubles.Contains(affix) ? 2 * times : times);
        string[] plusText = plus ? PlusText(affix, type) : null;
        foreach (string locale in Locales)
        {
            if (PluginText.IsChinese(locale))
            {
                string chineseName = plus ? PlusTitle(affix, times, locale) : Title(affix, times, tier, locale);
                panel.Title[locale] = chineseName + Share(share);
                var chineseParts = new List<string>();
                string chinesePlusText = plus ? PlusZh(affix, type) : null;
                if (chinesePlusText != null) chineseParts.Add(chinesePlusText);
                else
                {
                    if (keywords.Length > 0)
                        chineseParts.Add(PluginText.Get(locale, "affix.panel.has", "Has {0}.", string.Join("、", keywords.Select(k => "<b>" + K(k) + "</b>"))));
                    string chineseNumbers = NumbersZh(affix, plus && PlusDoubles.Contains(affix) ? 2 * times : times);
                    if (chineseNumbers != null) chineseParts.Add(chineseNumbers);
                    string body = BodyZh(affix);
                    if (!string.IsNullOrEmpty(body)) chineseParts.Add(body);
                }
                panel.Body[locale] = string.Join("", chineseParts);
                continue;
            }
            bool es = locale != "enUS";
            var parts = new List<string>();
            if (plusText != null) parts.Add(plusText[es ? 1 : 0]);
            else
            {
                if (keywords.Length > 0)
                    parts.Add((es ? "Tiene " : "Has ") + string.Join(", ", keywords.Select(k => "<b>" + K(k) + "</b>")) + ".");
                if (numbers != null) parts.Add(numbers[es ? 1 : 0]);
                foreach (var said in lines)
                    if (said.TryGetValue(locale, out string text) || said.TryGetValue("enUS", out text)) parts.Add(text);
            }
            panel.Title[locale] = (plus ? PlusTitle(affix, times, locale) : Title(affix, times, tier, locale)) + Share(share);
            panel.Body[locale] = string.Join(" ", parts);
        }
        return panel;
    }

    private static string Share(string share) => share == null ? "" : " (" + share + ")";

    internal static IReadOnlyCollection<string> KnownAffixes => Affixes.Keys;

    internal static bool Stacks(string affix) => Stacking.Contains(affix);

    internal sealed class Result
    {
        internal List<CardDefOverride> Entries = new List<CardDefOverride>();
        // Affix ids this table does not know (an engine affix added later): left out of the display.
        internal List<string> Unknown = new List<string>();
        // Offered cards shown without their offered affix: the offer shows the id with two different new affixes.
        internal List<string> Ambiguous = new List<string>();
        // Card id -> shown affixes, as stable text: a refresh with the same signature leaves the client's definitions alone.
        internal string Signature = "";
        // remix 8.16: the same, per card id (DeckEntries compares two tables by it).
        internal Dictionary<string, string> Shown = new Dictionary<string, string>(StringComparer.Ordinal);
    }

    // The affixes a card holds as the engine applies them: a stacking affix as many times as listed, any other once.
    private static List<string> Held(IEnumerable<string> affixes)
    {
        var list = new List<string>();
        foreach (string affix in affixes.Where(a => !string.IsNullOrEmpty(a)))
            if (Stacks(affix) || !list.Contains(affix)) list.Add(affix);
        return list;
    }

    /// <summary>remix 8.15: what one card id shows when its copies hold different affixes (the client knows one definition per
    /// id): <see cref="Full"/> every copy holds, so the card's keywords and numbers show them; <see cref="Partial"/> only some
    /// copies hold, by name with "k/n" and a panel, and no keyword or number on the card. A card with one copy, or whose copies
    /// hold the same, has no partial ones. A match shows each copy's own (NativeRunAffixDisplay.EntityEntry).</summary>
    internal sealed class Summary
    {
        internal Dictionary<string, List<string>> Full = new Dictionary<string, List<string>>(StringComparer.Ordinal);
        internal Dictionary<string, Dictionary<string, string>> Partial = new Dictionary<string, Dictionary<string, string>>(StringComparer.Ordinal);
        // Card ids whose only copy is a golden copy: their affixes show in their "+" version.
        internal HashSet<string> Plus = new HashSet<string>(StringComparer.Ordinal);
    }

    // copies: card id -> each copy's affixes and whether it is golden (RunCopies).
    internal static Summary Summarize(IReadOnlyDictionary<string, List<KeyValuePair<List<string>, bool>>> copies)
    {
        var summary = new Summary();
        if (copies == null) return summary;
        foreach (var card in copies.Where(p => !string.IsNullOrEmpty(p.Key) && p.Value != null && p.Value.Count > 0))
        {
            var lists = card.Value.Select(c => Held(c.Key ?? new List<string>())).ToList();
            if (card.Value.Count == 1 && card.Value[0].Value && lists[0].Count > 0) summary.Plus.Add(card.Key);
            // Every copy holds it (a stacking affix: as many times as the copy that holds it fewest times).
            var full = new List<string>();
            foreach (string affix in lists.SelectMany(l => l).Distinct())
            {
                int least = lists.Min(l => l.Count(a => a == affix));
                for (int i = 0; i < least; i++) full.Add(affix);
                int holding = lists.Count(l => l.Contains(affix));
                if (least == 0 && holding > 0)
                {
                    if (!summary.Partial.TryGetValue(card.Key, out var partial)) summary.Partial[card.Key] = partial = new Dictionary<string, string>(StringComparer.Ordinal);
                    partial[affix] = holding + "/" + lists.Count;
                }
            }
            if (full.Count > 0) summary.Full[card.Key] = full;
        }
        return summary;
    }

    // The overrides for a run: `held` is the run's affix map (card id -> affixes, in the order won); `offered` the cards
    // of the offer on screen with the affix each rolled (null or "" for none). An offered affix shows while the offer is
    // on screen, on top of what the id holds, so the card looks as it would once chosen; every copy of the id shows it,
    // the deck's included, since the client knows one definition per id. When the offer gives one id two different new
    // affixes (two bundles with the same card), the id shows only what it holds.
    // tierOf (card id, affix -> tier, or null): the color of the affix's name (TierColor), and a legendary or mythic
    // affix's tier name after it on the card and on its panel (RunRemixScreen.TierLabel). Without it every name is in
    // the common color.
    // remix 8.15: plus, the card ids that show their affixes' "+" versions (a golden copy; typeOf: the card's type for
    // PlusText); partial, card id -> affix -> "k/n" for an affix only some copies hold (Summarize): its name and panel show,
    // its keywords and numbers do not.
    /// <summary>A remix relic's face over the client card it plays on (RunRelicFace): the remix's name and text, and no cost,
    /// as every relic shows none, in the deck list, the hover and the big card. Cost 0 is what the engine plays; HIDE_COST
    /// hides the gem, which the client cards some relics use (Gnomish Army Knife, the Mutation relic) still showed as "0"
    /// (remix 8.40). remix 8.44: keepCost (an active treasure's face, Mirror Legion) keeps the client card's cost and gem.</summary>
    internal static CardDefOverride RelicFace(string card, IReadOnlyDictionary<string, string> names, IReadOnlyDictionary<string, string> texts,
        bool keepCost = false)
    {
        // A face says what the card does here: a language it has no text for reads the English one, not the client's own rule.
        var entry = new CardDefOverride { CardId = card, Cost = keepCost ? (int?)null : 0, EnglishElsewhere = true };
        if (!keepCost) entry.SetTags[CardDefOverrideRules.HideCost] = 1;
        foreach (var name in names ?? new Dictionary<string, string>()) entry.Name[name.Key] = name.Value;
        foreach (var text in texts ?? new Dictionary<string, string>()) entry.Text[text.Key] = text.Value;
        return entry;
    }

    // The client's TAG_CLASS numbers of the classes a relic may belong to (RunRelicRules), for its frame.
    internal static readonly IReadOnlyDictionary<string, int> ClassTags = new Dictionary<string, int>(StringComparer.Ordinal) {
        { "DEATHKNIGHT", 1 }, { "DRUID", 2 }, { "HUNTER", 3 }, { "MAGE", 4 }, { "PALADIN", 5 }, { "PRIEST", 6 }, { "ROGUE", 7 },
        { "SHAMAN", 8 }, { "WARLOCK", 9 }, { "WARRIOR", 10 }, { "DEMONHUNTER", 14 } };

    /// <summary>remix 8.44 (the user): a class relic's frame, from the frames the client already draws. One class: that class's
    /// frame. Two: the client's own split frame of a dual-class card (Scholomance), from MULTIPLE_CLASSES (bit class - 1, as the
    /// engine's CardClassRules reads it), with CLASS the player's class when it is one of the two. Three or more: the frame of the
    /// class the player plays (the relic is only offered to those classes). Null for a neutral relic (it keeps its frame).</summary>
    internal static CardDefOverride RelicFrame(string card, IReadOnlyList<string> classes, string playerClass)
    {
        var known = (classes ?? new string[0]).Where(ClassTags.ContainsKey).Distinct().ToList();
        if (string.IsNullOrEmpty(card) || known.Count == 0) return null;
        string own = known.Contains(playerClass) ? playerClass : known[0];
        var entry = new CardDefOverride { CardId = card };
        entry.SetTags[CardDefOverrideRules.Class] = ClassTags[own];
        entry.SetTags[CardDefOverrideRules.MultipleClasses] = known.Count == 2 ? known.Sum(c => 1 << (ClassTags[c] - 1)) : 0;
        return entry;
    }

    internal static Result Build(IReadOnlyDictionary<string, List<string>> held, IEnumerable<KeyValuePair<string, string>> offered,
        Func<string, string, string> tierOf = null, ISet<string> plus = null,
        IReadOnlyDictionary<string, Dictionary<string, string>> partial = null, Func<string, string> typeOf = null)
    {
        var result = new Result();
        var map = new Dictionary<string, List<string>>(StringComparer.Ordinal);
        if (held != null)
            foreach (var pair in held.Where(p => !string.IsNullOrEmpty(p.Key) && p.Value != null))
            {
                var list = Held(pair.Value);
                if (list.Count > 0) map[pair.Key] = list;
            }
        if (offered != null)
            foreach (var card in offered.Where(p => !string.IsNullOrEmpty(p.Key) && !string.IsNullOrEmpty(p.Value)).GroupBy(p => p.Key, StringComparer.Ordinal))
            {
                map.TryGetValue(card.Key, out var has);
                // A run shop card carries up to three affixes in one slot (RunShopPages.Pack, "a|b|c"): one set, shown together.
                var fresh = card.Select(p => p.Value).Distinct()
                    .Select(set => set.Split('|').Where(a => a.Length > 0).Where(a => Stacks(a) || has == null || !has.Contains(a)).ToList())
                    .Where(set => set.Count > 0).ToList();
                if (fresh.Count > 1) { result.Ambiguous.Add(card.Key); continue; }
                if (fresh.Count == 0) continue;
                if (has == null) map[card.Key] = has = new List<string>();
                has.AddRange(fresh[0]);
            }
        var partials = new Dictionary<string, Dictionary<string, string>>(StringComparer.Ordinal);
        if (partial != null)
            foreach (var pair in partial.Where(p => !string.IsNullOrEmpty(p.Key) && p.Value != null && p.Value.Count > 0))
            {
                partials[pair.Key] = pair.Value;
                if (!map.ContainsKey(pair.Key)) map[pair.Key] = new List<string>();
            }
        bool IsPlus(string card) => plus != null && plus.Contains(card);
        foreach (var p in map)
            result.Shown[p.Key] = (IsPlus(p.Key) ? "+" : "") + ":" + string.Join(",", p.Value)
                + (partials.TryGetValue(p.Key, out var some) ? "/" + string.Join(",", some.OrderBy(s => s.Key, StringComparer.Ordinal).Select(s => s.Key + "=" + s.Value)) : "");
        result.Signature = string.Join(";", result.Shown.OrderBy(p => p.Key, StringComparer.Ordinal).Select(p => p.Key + p.Value));
        foreach (var pair in map.OrderBy(p => p.Key, StringComparer.Ordinal))
        {
            var entry = new CardDefOverride { CardId = pair.Key, NameKeywords = false };
            bool isPlus = IsPlus(pair.Key);
            string type = isPlus ? typeOf?.Invoke(pair.Key) : null;
            int shown = 0;
            var names = Locales.ToDictionary(locale => locale, locale => new List<string>());
            partials.TryGetValue(pair.Key, out var shares);
            var all = pair.Value.Distinct().Select(a => new KeyValuePair<string, string>(a, null))
                .Concat((shares ?? new Dictionary<string, string>()).Where(s => !pair.Value.Contains(s.Key)).OrderBy(s => s.Key, StringComparer.Ordinal));
            foreach (var shownAffix in all)
            {
                string affix = shownAffix.Key, share = shownAffix.Value;
                if (!Affixes.TryGetValue(affix, out var add)) { if (!result.Unknown.Contains(affix)) result.Unknown.Add(affix); continue; }
                int times = share != null ? 1 : pair.Value.Count(a => a == affix);
                // A partial affix's keywords and lines come from a scratch entry: the card shows its name, not its effect.
                CardDefOverride target = share != null ? new CardDefOverride { CardId = pair.Key } : entry;
                int[] keywordsBefore = target.AddKeywords;
                int linesBefore = target.Lines.Count;
                int adds = isPlus && share == null && PlusDoubles.Contains(affix) ? 2 * times : times;
                for (int i = 0; i < adds; i++) add(target);
                int[] keywords = target.AddKeywords.Except(keywordsBefore).ToArray();
                var lines = target.Lines.Skip(linesBefore).ToList();
                target.Lines.RemoveRange(linesBefore, lines.Count);
                string tier = tierOf?.Invoke(pair.Key, affix);
                bool plusShown = isPlus && share == null;
                if (!IsKeywordOnly(affix) || plusShown || share != null) entry.Panels.Add(Panel(affix, times, tier, keywords, lines, plusShown, type, share));
                foreach (string locale in Locales)
                    names[locale].Add(plusShown || share != null
                        ? "<color=" + TierColor(tier) + "><b>" + (plusShown ? PlusTitle(affix, times, locale) : PlateName(affix, times, locale)) + Share(share) + ".</b></color>"
                        : Header(affix, times, tier, locale));
                entry.Plates.Add(new CardDefPlate { Tier = tier ?? "common", Name = Locales.ToDictionary(locale => locale,
                    locale => (plusShown ? PlusTitle(affix, times, locale) : PlateName(affix, times, locale)) + Share(share)) });
                shown++;
            }
            if (shown == 0) continue;
            entry.Lead.Add(Locales.ToDictionary(locale => locale, locale => string.Join(" ", names[locale])));
            Finish(entry);
            result.Entries.Add(entry);
        }
        return result;
    }

    /// <summary>remix 8.16: the run's deck list beside an offer. The client knows one definition per card id, and while an offer
    /// is on screen that definition shows the offered copy (Build with the offer); the deck list's copies of the same id must
    /// show what they hold. For each card of the deck (deckIds) whose display with the offer (shown) differs from the deck's
    /// own display (deck: Summarize of the run's copies, no offer), the deck's own entry: null when the deck's copies show
    /// none (plain). Ids the offer leaves as they are get nothing; so does every id while no offer is up. Any offer counts:
    /// loot, a legendary gift (it shows on top of the copies), shop, lab and event pages. signature: those ids and what
    /// the deck shows for them, as stable text ("" for none).</summary>
    internal static Dictionary<string, CardDefOverride> DeckEntries(Result shown, Summary deck, IEnumerable<string> deckIds,
        out string signature, Func<string, string, string> tierOf = null, Func<string, string> typeOf = null)
    {
        var entries = new Dictionary<string, CardDefOverride>(StringComparer.Ordinal);
        var shows = new List<string>();
        signature = "";
        if (shown == null || deckIds == null) return entries;
        deck = deck ?? new Summary();
        Result own = Build(deck.Full, null, tierOf, deck.Plus, deck.Partial, typeOf);
        foreach (string card in deckIds.Where(c => !string.IsNullOrEmpty(c)).Distinct(StringComparer.Ordinal))
        {
            shown.Shown.TryGetValue(card, out string offerShows);
            own.Shown.TryGetValue(card, out string deckShows);
            if (offerShows == deckShows) continue;
            entries[card] = own.Entries.FirstOrDefault(e => e.CardId == card);
            shows.Add(card + (deckShows ?? ":"));
        }
        signature = string.Join(";", shows.OrderBy(s => s, StringComparer.Ordinal));
        return entries;
    }
}
