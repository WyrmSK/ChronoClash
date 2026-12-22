using System.Collections.Concurrent;
using System.Collections.Generic;
using SabberStoneCore.Presentation;

namespace SabberStoneCore.CardSets.Client.Adventures.DungeonRun
{
    /// <summary>remix 8.55: what the client shows when a run's relic or passive (a player enchantment) damages or heals a character: one
    /// missile from its player's portrait per hit, by the theme of the relic, or the holy impact on whoever is healed. One rule for all
    /// of them, not an animation for each.</summary>
    internal static class RelicFx
    {
        private static readonly ConcurrentDictionary<string, bool> Registered = new ConcurrentDictionary<string, bool>();

        private static SubSpellRecipe Missile(string prefab) => new SubSpellRecipe(prefab, VisualSource.Hero, VisualTargets.Resolved);
        private static readonly SubSpellRecipe
            Blow = Missile("ReuseFX_Physical_Missile_Generic_Super_Simultaneous:6ff0a03c3b353254d887e154c0f94e33"),
            Fire = Missile("ReuseFX_Fire_Missile_Fireball_Medium_Super_Simultaneous:161d5760bd9de1e41baf4c5611e61eed"),
            Arcane = Missile("ReuseFX_Arcane_Missile_PurpleLightning_Super_Simultaneous:a40e6c32f4253314db432d7808a092de"),
            Holy = Missile("ReuseFX_Holy_Missile_Smite_Medium_Super_Quick_FastActorTriggers:30caf938696e3224bb610c73b35469e6"),
            Shadow = Missile("ReuseFX_Shadow_Missile_Blast_Small_Super_Simultaneous:e39b07044149c034d9b1d70182afe5b0"),
            Fel = Missile("ReuseFX_Fel_Fire_Missile_Small_Super_Quick:c09acf66646f50c4f9396a863c1e8b90"),
            Heal = Missile("ReuseFX_Holy_BuffImpact_Heal_Small_Super:98a6ddb5b34da2a419a16dcab9a2ef2c");

        // The relics with a school; the rest (Finishing Blow, Caltrops, Scent of Blood, Shieldmaster's Rebuke) strike a plain blow.
        private static readonly Dictionary<string, SubSpellRecipe> Themes = new Dictionary<string, SubSpellRecipe> {
            // remix 9.2 (the user: Fireshaper's damage comes out of nowhere): these keep a trigger effect of their own, but the client never
            // starts it for an enchantment on a player, who has no card on the board; so it leaves from the portrait like the rest.
            { "PVPDR_SCH_Passive23e", Missile("Fireshaper_FX:58f2efecfe7390044963ef70cff2648d") }, // Fireshaper
            { "PVPDR_SCH_Passive39e", Missile("Fireblast_FX:eabb56c674d4248be83c5c6bc82e9ddc") },  // The Floor is Lava
            { "DALA_BOSS_70e", Missile("ReuseFX_Frost_Missile_Snowball_Medium_Fast_Super_Simultaneous:4fecda861d7d78b4186c3a3c3091c1e5") }, // Coldsnap
            { "ULDA_044e", Arcane },            // Uncontrollable Energy
            { "TRLA_124e", Holy },              // Searing Grace: the Health it restores turned on an enemy
            { "ULDA_403e", Shadow },            // Umbral Pact
            { "DALA_725e", Shadow },            // Shared Agony
            { "DALA_BOSS_62ex", Shadow },       // Soul Cage
            { "PVPDR_BAR_Passive27e1", Shadow }, // Staff of Pain
            { "PVPDR_BAR_Passive19e1", Fel },   // Wither the Weak
            { "PVPDR_BAR_Passive23e1", Fire }   // Flame Waves
        };

        internal static void Register(string enchantment) => Registered.TryAdd(enchantment, true);

        internal static SubSpellRecipe Find(string enchantment, VisualPhase phase)
        {
            if (phase != VisualPhase.Damage && phase != VisualPhase.Heal || !Registered.ContainsKey(enchantment)) return null;
            if (phase == VisualPhase.Heal) return Heal;
            return Themes.TryGetValue(enchantment, out var theme) ? theme : Blow;
        }
    }
}
