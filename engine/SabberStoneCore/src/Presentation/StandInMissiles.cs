using System.Collections.Generic;
using System.Text.RegularExpressions;
using SabberStoneCore.Enums;
using SabberStoneCore.Model;

namespace SabberStoneCore.Presentation
{
    /// <summary>remix 9.8 (the user: Rime Elemental's Deathrattle shows nothing): the client keeps no effect at all for some cards that deal
    /// damage, so the number appears with nothing carrying it. One rule for all of them: a missile that fits what the card is. Its spell
    /// school first, then what its name says, then its tribe, else the plain one. Only for a card the client answers for
    /// (AuthoredSubSpells.Client) and has nothing to show for; a card with a recipe or an effect of its own never gets here.</summary>
    internal static class StandInMissiles
    {
        private const string Fire = "ReuseFX_Fire_Missile_Fireball_Medium_Super_Simultaneous:161d5760bd9de1e41baf4c5611e61eed",
            Frost = "ReuseFX_Frost_Missile_Snowball_Medium_Fast_Super_Simultaneous:4fecda861d7d78b4186c3a3c3091c1e5",
            Lightning = "ReuseFX_Lightning_Missile_Bolt_Small_Super_Simultaneous:4e176ec954bdc6f4bb7494e521d35c8a",
            Arcane = "ReuseFX_Arcane_Missile_PurpleLightning_Super_Simultaneous:a40e6c32f4253314db432d7808a092de",
            Holy = "ReuseFX_Holy_Missile_Smite_Medium_Super_Quick_FastActorTriggers:30caf938696e3224bb610c73b35469e6",
            Shadow = "ReuseFX_Shadow_Missile_Blast_Small_Super_Simultaneous:e39b07044149c034d9b1d70182afe5b0",
            Fel = "ReuseFX_Fel_Fire_Missile_Small_Super_Quick:c09acf66646f50c4f9396a863c1e8b90",
            Acid = "ReuseFX_Decay_Missile_AcidGlob_Super_Simultaneous:1e8b03e89cf4f7a4d8dc823cf8132ad1",
            Bone = "ReuseFX_Necrotic_Missile_Bone_Small_Super:d25c28f8f4b12964d8ab765bac643495",
            Cannon = "ReuseFX_Generic_Missile_Cannon_Super_Quickest:ed9fdef57cbdcbb44bbfd9f06c1c8d24",
            Arrow = "ReuseFX_Generic_Missile_Arrow_Super_Simultaneous:bbd7f9a5ebabd8e45b0a22cb4446f1d9",
            Blow = "ReuseFX_Physical_Missile_Generic_Super_Simultaneous:6ff0a03c3b353254d887e154c0f94e33";

        // Armor: the client's shared shield on the hero, the one Master Scheme and Mountainfire Armor use.
        internal const string Shield = "ReuseFX_Physical_BuffImpact_Armor_Super_SourceHero:bf7e3e26888c9d94894b6d54a3ac6ba6";

        // Stats on a minion: the client's shared impacts, which land on the minions themselves.
        private static readonly Dictionary<string, string> Buffs = new Dictionary<string, string> {
            [Fire] = "ReuseFX_Fire_BuffImpact_Small_Super:7f60852994db52249a8f462397b2c72a",
            [Frost] = "ReuseFX_Frost_BuffImpact_Small_Super:fed14226cbc388a4596acc2551eceaa4",
            [Lightning] = "ReuseFX_Lightning_BuffImpact_Sparks_Small_Super:49ac4ae80b0713c40ab2a3b5c03a6308",
            [Arcane] = "ReuseFX_Arcane_BuffImpact_Super:3e2bf9a55255bf54c926f9e6b26f3055",
            [Holy] = "ReuseFX_Holy_BuffImpact_Glow_Minion_Super:6f8e2bacf6addfe4bb59a9c5bdf260b9",
            [Shadow] = "ReuseFX_BuffImpact_Void_Small_Super:9267a3b2b8b76654e85107553d70a58d",
            [Fel] = "ReuseFX_Fel_Fire_BuffImpact_RuneRing_Small_Super:4084b548cbcd5f441bc760dbb5137435",
            [Bone] = "ReuseFX_Necrotic_DeathKnight_BuffImpact_Small_Super:826a514f97c88fd47bc3fb4b526660d2",
        };
        // What healing looks like, and stats that went down.
        internal const string Mend = "ReuseFX_Holy_BuffImpact_Heal_Small_Super:98a6ddb5b34da2a419a16dcab9a2ef2c",
            Weaker = "ReuseFX_DebuffImpact_Generic_Small_Super:c515565e350c5194681e802ad2de9267";
        private const string Nature = "ReuseFX_BuffImpact_Nature_Small_Super:1d0b96db4bddf0545b248f78b419d290",
            Gears = "ReuseFX_BuffImpact_Mech_Gears_ImpactOnly_Super:d1b9562bdb2e2dc429b4eece6c0d95a1",
            Paw = "ReuseFX_Beast_BuffImpact_Paw_NatureGlow_Super:3dcd14b24f512c84fb7ac2a5ee3a7041",
            Scales = "ReuseFX_Dragon_BuffImpact_Small_Gold_Super:17c56d9e854fe3243879f31fa478b4e6",
            Gold = "ReuseFX_Generic_BuffImpact_LevelUp_Gold_Super:3de1c5e7c0102bf4b96565ec743ad2c6";

        private static Regex R(string pattern) => new Regex(pattern, RegexOptions.CultureInvariant);

        // A name's words, most telling first.
        private static readonly (Regex Words, string Prefab)[] Named = {
            (R("Felfire|\\bFel"), Fel),
            (R("\\b(?:Rime|Frost|Ice|Icy|Snow|Cold|Chill|Frozen|Glaci)"), Frost),
            (R("\\b(?:Fire|Flame|Ragnaros|Magma|Lava|Molten|Ember|Cinder|Burn|Blaz|Scorch|Sulfur|Pyro|Infern|Soulburner)"), Fire),
            (R("\\b(?:Storm|Lightning|Thunder|Tempest|Spark|Shock|Volt|Electr)"), Lightning),
            (R("Cannon|\\b(?:Bomb|Rocket|Gunn|Tank|Siege|Shell|Missile|Torpedo|Grenad|Explo)"), Cannon),
            (R("\\b(?:Arrow|Archer|Ranger|Sniper|Hunter|Bow)"), Arrow),
            (R("\\b(?:Plague|Venom|Poison|Toxi|Acid|Spit|Slime|Ooze|Blight)|spitter"), Acid),
            (R("\\b(?:Arcane|Mana|Astral|Cosmic|Star)"), Arcane),
            (R("\\b(?:Holy|Light|Sun|Purif|Sacred)"), Holy),
            (R("\\b(?:Shadow|Void|Dark|Soul|Curse)"), Shadow),
            (R("\\b(?:Bone|Skelet|Grave|Death)"), Bone),
        };

        /// <summary>What Attack and Health from the card look like: by its school, its name and its tribe, as its damage does.</summary>
        internal static string Buff(Card card)
        {
            // Nature is lightning only when it strikes.
            if (card[GameTag.SPELL_SCHOOL] == 4) return Nature;
            string flies = For(card);
            return Buffs.TryGetValue(flies, out string lands) && !card.IsRace(Race.DRAGON) ? lands
                : card.IsRace(Race.MECHANICAL) ? Gears : card.IsRace(Race.BEAST) ? Paw : card.IsRace(Race.DRAGON) ? Scales : Gold;
        }

        internal static string For(Card card)
        {
            switch (card[GameTag.SPELL_SCHOOL])
            {
                case 1: return Arcane;
                case 2: return Fire;
                case 3: return Frost;
                case 4: return Lightning;
                case 5: return Holy;
                case 6: return Shadow;
                case 7: return Fel;
            }
            foreach (var (words, prefab) in Named)
                if (card.Name != null && words.IsMatch(card.Name)) return prefab;
            return card.IsRace(Race.MECHANICAL) ? Cannon : card.IsRace(Race.UNDEAD) ? Bone : card.IsRace(Race.DEMON) ? Shadow
                : card.IsRace(Race.DRAGON) ? Fire : Blow;
        }
    }
}
