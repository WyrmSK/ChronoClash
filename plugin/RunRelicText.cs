using System;
using System.Collections.Generic;

// The damage number on a relic's large card in a fight (a player's report: Fireshaper with Robe of the Magi dealt 4 and its card
// said 1). The client raises a text's "$N" only for a match entity it knows (Entity.GetDamageBonus), and a relic's card is built
// from its definition. So this says what the client's own text builder (TextUtils.TransformCardText) must add to the number; it
// writes and marks it as it does a spell's. Client-free: native-bindings-logic tests it, and engine-proof compares it with the
// damage the engine deals. The same sum as the engine's SpellDamageRules.
internal static class RunRelicText
{
    // What deals a relic's damage in the engine: Owlonius doubles the bonus of spells only.
    internal enum Source { Enchantment, Spell }

    // The relics whose damage adds its owner's Spell Damage in the engine. Any other keeps its printed number, "$" or not.
    private static readonly Dictionary<string, Source> Adds = new Dictionary<string, Source>(StringComparer.Ordinal) {
        { "PVPDR_SCH_Passive23", Source.Enchantment }, // Fireshaper
        { "ULDA_045", Source.Spell },                  // Primordial Bulwark: the treasure itself, a spell, deals it
    };

    internal static IEnumerable<string> Cards => Adds.Keys;

    // The user, 23/12: its text says so wherever the relic is read, in the words the client uses for it. One line under the card's own text
    // (CardDefOverride.Lines) in the client's language; a new one each time, for the table adds to it.
    internal static Dictionary<string, string> Note() => new Dictionary<string, string>(StringComparer.Ordinal) {
        { "enUS", "<i>(Improved by <b>Spell Damage</b>)</i>" }, { "esES", "<i>(Mejora con el <b>daño con hechizos</b>)</i>" },
        { "esMX", "<i>(Mejora con <b>Daño de hechizo</b>)</i>" }, { "deDE", "<i>(Wird durch <b>Zauberschaden</b> verbessert)</i>" },
        { "frFR", "<i>(Amélioré par les <b>dégâts des sorts</b>)</i>" }, { "itIT", "<i>(Migliora con i <b>Danni Magici</b>)</i>" },
        { "ptBR", "<i>(Aprimorado por <b>Dano Mágico</b>)</i>" }, { "ruRU", "<i>(Улучшается <b>уроном от заклинаний</b>)</i>" },
        { "plPL", "<i>(Ulepszają to <b>obrażenia zaklęć</b>)</i>" }, { "jaJP", "<i>（<b>呪文ダメージ</b>で強化される）</i>" },
        { "koKR", "<i>(<b>주문 공격력</b>에 따라 증가)</i>" }, { "zhCN", "<i>（受<b>法术伤害</b>加成影响）</i>" },
        { "zhTW", "<i>(隨<b>法術傷害</b>提升)</i>" }, { "thTH", "<i>(เพิ่มขึ้นตาม <b>ความเสียหายเวท</b>)</i>" } };

    // Added to every "$N", then the sum doubled `Doubles` times (TransformCardTextParams' DamageBonus and DamageBonusDouble).
    internal struct Raise
    {
        internal int Bonus, Doubles;
        internal bool None => Bonus == 0 && Doubles == 0;
        internal int Of(int printed) => Math.Max(0, (printed + Bonus) << Doubles);
    }

    internal static bool AddsSpellDamage(string card) => card != null && Adds.ContainsKey(card);

    internal static bool IsSpell(string card) => card != null && Adds.TryGetValue(card, out Source source) && source == Source.Spell;

    // `spellDamage`, `doubles`: its owner's Spell Damage and SPELLPOWER_DOUBLE now; `spellsTwice`: its owner has Owlonius.
    internal static Raise For(string card, int spellDamage, int doubles, bool spellsTwice)
    {
        if (!AddsSpellDamage(card)) return default;
        return new Raise { Bonus = spellsTwice && IsSpell(card) ? spellDamage * 2 : spellDamage, Doubles = Math.Max(0, doubles) };
    }
}
