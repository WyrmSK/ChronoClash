using System.Collections.Generic;
using SabberStoneCore.Enums;
using SabberStoneCore.Kettle;

namespace SabberStoneCore.Presentation
{
    internal enum VisualPhase { Damage, DamageGroup, Heal, BoardBuff, Draw, Create, Summon, Armor, Transform,
        // A Titan's or Old God's ability (PowerHistory.AbilityCue): its opening effect, and a second one over other cards.
        Ability, AbilityImpact,
        // A minion marked to die by the block's card (Minion.Destroy): a group recipe plays once, any other on each minion.
        Destroy,
        // A card that becomes another one while it is in a hand.
        HandTransform }
    // Dying: the Deathrattle's own minion while its card is still on the board (in play, or in the graveyard because of this death),
    // else the owner's public hero. The default of every Deathrattle recipe: retail sources the cue at the dying minion.
    // Rival: the enemy hero, so a one-side wave (the client aims it at its source's opponent) crosses the card's own side.
    internal enum VisualSource { Hero, Effect, Inherit, Dying, Rival }
    internal enum VisualTargets { Resolved, None }

    // Pinned 37.0.0.254477. Admission/provenance: data/fx/subspell-recipes.tsv.
    // shortcut: these substitutes have packet tests, coordinator must accept native completion before rollout.
    internal sealed class SubSpellRecipe
    {
        internal readonly string Prefab;
        internal readonly VisualSource Source;
        internal readonly VisualTargets Targets;
        internal readonly bool Pulse, Group;
        // Joined: the cards one effect changes one after another share one cue (PowerHistory.VisualScope), as a hand buff's do.
        internal readonly bool Joined;
        // The effect a joined cue changes to when it takes a second card, or null for the same one.
        internal readonly string Several;
        // The effect in its place when the change left the target with less Attack and Health, or null.
        internal readonly string Lower;
        internal SubSpellRecipe(string prefab, VisualSource source, VisualTargets targets, bool pulse = false, bool group = false, bool joined = false, string several = null, string lower = null)
        { Prefab = prefab; Source = source; Targets = targets; Pulse = pulse; Group = group; Joined = joined; Several = several; Lower = lower; }
    }

    internal static class SubSpellRecipes
    {
        private static readonly Dictionary<(string, BlockType, int, int, int, VisualPhase), SubSpellRecipe> Recipes = Build();
        private static Dictionary<(string, BlockType, int, int, int, VisualPhase), SubSpellRecipe> Build()
        {
            var result = new Dictionary<(string, BlockType, int, int, int, VisualPhase), SubSpellRecipe>();
            void Add(string cards, VisualPhase phase, string prefab, VisualTargets targets = VisualTargets.Resolved,
                bool pulse = false, BlockType block = BlockType.POWER, int keyword = 0, int subOption = -1, VisualSource source = VisualSource.Hero, bool group = false, int effectIndex = 0, bool joined = false)
            {
                if (block == BlockType.TRIGGER && keyword == (int)GameTag.DEATHRATTLE && source == VisualSource.Hero) source = VisualSource.Dying;
                foreach (string card in cards.Split(' '))
                    result.Add((card, block, effectIndex, subOption, keyword, phase), new SubSpellRecipe(prefab, source, targets, pulse, group, joined));
            }
            Add("TIME_001 JAIL_470 JAIL_225 MEND_302 TIME_614 JAIL_881", VisualPhase.Damage,
                "ReuseFX_Generic_Missile_Cannon_Super_Quickest:ed9fdef57cbdcbb44bbfd9f06c1c8d24");
            Add("END_000", VisualPhase.Damage, "ShadowBolt_FX:e6ce5b6e7e1250e4a92dac52a3508671");
            // FIR_909 repeated-cast live cleanup accepted 2026-11-02; same per-hit missile, including spell fan-out.
            // CATA_582 and JAIL_307 also appear here but their per-hit missile is unreachable since 2026-11-18: DamageTask tries the area (DamageGroup)
            // recipe first for every count, and a matching area recipe suppresses the per-hit cue (a one-target hit plays the pulse).
            // Grouped full-board waves keep their existing pulses; the remaining quarantined routes are listed in docs/design/damage-fx-coverage-20261027.md.
            Add("FIR_909 DINO_406 END_025 EDR_255 JAIL_801 CATA_585 CATA_582 CATA_303 ONY_018t2 BE_554 BE_153 BE_153t CAP_101 FIR_916 FIR_939 JAIL_307 TLC_227", VisualPhase.Damage, "ReuseFX_Fire_Missile_Fireball_Medium_Super_Simultaneous:161d5760bd9de1e41baf4c5611e61eed");
            // Delayed damage, one missile per hit. Neither CardDef authors a play or trigger spell (census: empty, no trigger
            // paths), so the substitute follows the spell school: Sigil of Cinder is Fel (Demon Hunter), so Demonic Assault's
            // authored fel fire missile; Flames of Infinity is Fire, so the admitted medium Fireball. Sigil of Cinder fires in its
            // SIGIL-keyed TRIGGER block at its owner's next turn start, Flames of Infinity in its Secret TRIGGER block. Shot
            // from the public hero: the waiting actor leaves SECRET inside the block, and an opponent's Secret is no public
            // origin. PowerHistory.Visual marks both RequirePublicOrigin, so the plugin shows the missile only once the
            // block's source is public or was named-revealed before its trigger.
            Add("FIR_902", VisualPhase.Damage, "ReuseFX_Fel_Fire_Missile_Small_Super_Quick:c09acf66646f50c4f9396a863c1e8b90",
                block: BlockType.TRIGGER, keyword: (int)Actions.SigilRules.Sigil);
            Add("END_024", VisualPhase.Damage, "ReuseFX_Fire_Missile_Fireball_Medium_Super_Simultaneous:161d5760bd9de1e41baf4c5611e61eed",
                block: BlockType.TRIGGER);
            // Erupting Volcano: native CardDef has no authored play spell (empty census), so the activation's resolved hits
            // had splats but no missile. Board location is the visual origin, as for Past Silvermoon; same missile as the spell routes.
            Add("CATA_584", VisualPhase.Damage, "ReuseFX_Fire_Missile_Fireball_Medium_Super_Simultaneous:161d5760bd9de1e41baf4c5611e61eed", source: VisualSource.Effect);
            // Location-granted Deathrattle damage, same census-empty gap: composite Elise locations (all enemies, sourced at the
            // dying location like the other Deathrattle routes: the client draws a cue from the source's Card, which stays at its slot after death) and Past/Present/Future Gnomeregan's TIME_044t1e (2 to enemy hero).
            Add("TLC_100t1 TLC_100t2 TLC_100t3", VisualPhase.Damage, "ReuseFX_Physical_Missile_Generic_Super_Simultaneous:6ff0a03c3b353254d887e154c0f94e33", block: BlockType.TRIGGER, keyword: (int)GameTag.DEATHRATTLE);
            Add("TIME_044t1e", VisualPhase.Damage, "ReuseFX_Holy_Missile_Smite_Medium_Super_Quick_FastActorTriggers:30caf938696e3224bb610c73b35469e6", block: BlockType.TRIGGER, keyword: (int)GameTag.DEATHRATTLE);
            Add("CORE_ONY_018", VisualPhase.Damage, "ReuseFX_Fire_Missile_Fireball_Medium_Super_Simultaneous:161d5760bd9de1e41baf4c5611e61eed", subOption: 1);
            Add("CATA_485 BE_284 CATA_464t", VisualPhase.Damage, "ReuseFX_Frost_Missile_Snowball_Medium_Fast_Super_Simultaneous:4fecda861d7d78b4186c3a3c3091c1e5");
            Add("TIME_218 EDR_262 JAIL_805 EDR_263a", VisualPhase.Damage, "ReuseFX_Lightning_Missile_Bolt_Small_Super_Simultaneous:4e176ec954bdc6f4bb7494e521d35c8a");
            Add("CATA_475 CATA_999", VisualPhase.Damage, "ReuseFX_Lightning_Missile_Bolt_Small_Super_Simultaneous:4e176ec954bdc6f4bb7494e521d35c8a", block: BlockType.TRIGGER, source: VisualSource.Effect);
            Add("TIME_750 TIME_600", VisualPhase.Damage, "ReuseFX_Generic_Missile_Arrow_Super_Simultaneous:bbd7f9a5ebabd8e45b0a22cb4446f1d9");
            Add("EDR_941 CATA_978 TIME_441 CATA_489 EDR_476 MEND_500 BE_854 EDR_460t EDR_460 CATA_489t CATA_489t2", VisualPhase.Damage, "ReuseFX_Arcane_Missile_PurpleLightning_Super_Simultaneous:a40e6c32f4253314db432d7808a092de");
            Add("TIME_810 TIME_810t1 TIME_810t2", VisualPhase.Damage, "ReuseFX_Arcane_Missile_PurpleLightning_Super_Simultaneous:a40e6c32f4253314db432d7808a092de", source: VisualSource.Effect);
            Add("EDR_814 EDR_813b", VisualPhase.Damage, "ReuseFX_Decay_Missile_AcidGlob_Super_Simultaneous:1e8b03e89cf4f7a4d8dc823cf8132ad1");
            Add("BE_559 WW_001t CAP_006 TLC_620", VisualPhase.Damage, "ReuseFX_Physical_Missile_Generic_Super_Simultaneous:6ff0a03c3b353254d887e154c0f94e33");
            Add("JAIL_445", VisualPhase.Damage, "ReuseFX_Necrotic_Missile_Bone_Small_Super:d25c28f8f4b12964d8ab765bac643495");
            // Collapsing Star (Soul Immolation's hero power): its CardDef, and Soul Immolation's, author no play spell, so the
            // random hit had a splat but no missile. Shot from the hero, as for the other hero-power damage routes.
            Add("JAIL_EVENT_101hp", VisualPhase.Damage, "ReuseFX_Shadow_Missile_Blast_Small_Super_Simultaneous:e39b07044149c034d9b1d70182afe5b0");
            Add("EDR_263", VisualPhase.Damage, "ReuseFX_Lightning_Missile_Bolt_Small_Super_Simultaneous:4e176ec954bdc6f4bb7494e521d35c8a", subOption: 0);
            Add("EDR_813", VisualPhase.Damage, "ReuseFX_Decay_Missile_AcidGlob_Super_Simultaneous:1e8b03e89cf4f7a4d8dc823cf8132ad1", subOption: 1);
            // EDR_570 sub-option 0, EDR_820 sub-option 1 and the area-only cards below (CATA_581, EDR_820b, EDR_570A): the per-hit missile is unreachable
            // since 2026-11-18 (the DamageGroup recipe is chosen first and suppresses it); the rows stay because the Damage-phase lookup and DelegatedPowerFx still read them.
            Add("EDR_570", VisualPhase.Damage, "ReuseFX_Shadow_Missile_Blast_Small_Super_Simultaneous:e39b07044149c034d9b1d70182afe5b0", subOption: 0);
            Add("EDR_820", VisualPhase.Damage, "ReuseFX_Shadow_Missile_Blast_Small_Super_Simultaneous:e39b07044149c034d9b1d70182afe5b0", subOption: 1);
            Add("EDR_570", VisualPhase.DamageGroup, "ReuseFX_Shadow_Fire_AE_Shockwave_Small_BothSides_Super:1f77cfbb2d94e3f4982cf07e849fa699", VisualTargets.None, subOption: 0, source: VisualSource.Effect, group: true);
            Add("EDR_820", VisualPhase.DamageGroup, "ReuseFX_Shadow_Fire_AE_Shockwave_Small_BothSides_Super:1f77cfbb2d94e3f4982cf07e849fa699", VisualTargets.None, subOption: 1, source: VisualSource.Effect, group: true);
            Add("CATA_304", VisualPhase.Damage, "ReuseFX_Physical_Impact_Slam_Super:4d1b99bee3bc05d489e03086bf27e295", source: VisualSource.Effect);
            Add("EDR_482e", VisualPhase.Damage, "ReuseFX_Physical_Impact_Slam_Super:4d1b99bee3bc05d489e03086bf27e295", block: BlockType.TRIGGER);
            Add("CATA_552 EDR_468 TLC_600 TLC_606", VisualPhase.Damage, "ReuseFX_Physical_Missile_Generic_Super_Simultaneous:6ff0a03c3b353254d887e154c0f94e33", source: VisualSource.Effect);
            Add("DINO_413", VisualPhase.Damage, "ReuseFX_Frost_Missile_Snowball_Medium_Fast_Super_Simultaneous:4fecda861d7d78b4186c3a3c3091c1e5", source: VisualSource.Effect);
            Add("TIME_004 TIME_858", VisualPhase.Damage, "ReuseFX_Arcane_Missile_PurpleLightning_Super_Simultaneous:a40e6c32f4253314db432d7808a092de", source: VisualSource.Effect);
            Add("CORE_RLK_505", VisualPhase.Damage, "ReuseFX_Necrotic_Missile_Bone_Small_Super:d25c28f8f4b12964d8ab765bac643495", source: VisualSource.Effect);
            Add("CS3_022 JAIL_379 JAIL_455 JAIL_501 TLC_633 TLC_825", VisualPhase.Damage, "ReuseFX_Physical_Missile_Generic_Super_Simultaneous:6ff0a03c3b353254d887e154c0f94e33", source: VisualSource.Effect);
            Add("DINO_138", VisualPhase.Damage, "ReuseFX_Decay_Missile_AcidGlob_Super_Simultaneous:1e8b03e89cf4f7a4d8dc823cf8132ad1", source: VisualSource.Effect);
            Add("JAIL_432", VisualPhase.Damage, "ReuseFX_Shadow_Missile_Blast_Small_Super_Simultaneous:e39b07044149c034d9b1d70182afe5b0", source: VisualSource.Effect);
            Add("EDR_472 TIME_019 TLC_987", VisualPhase.Damage, "ReuseFX_Arcane_Missile_PurpleLightning_Super_Simultaneous:a40e6c32f4253314db432d7808a092de", source: VisualSource.Effect);
            Add("TIME_427 EDR_860", VisualPhase.Damage, "ReuseFX_Holy_Missile_Smite_Medium_Super_Quick_FastActorTriggers:30caf938696e3224bb610c73b35469e6", source: VisualSource.Effect);
            Add("CAP_803", VisualPhase.Damage, "ReuseFX_Holy_Missile_Smite_Medium_Super_Quick_FastActorTriggers:30caf938696e3224bb610c73b35469e6", block: BlockType.TRIGGER, keyword: (int)GameTag.DEATHRATTLE);
            Add("EDR_110", VisualPhase.Damage, "ReuseFX_Decay_Missile_AcidGlob_Super_Simultaneous:1e8b03e89cf4f7a4d8dc823cf8132ad1", block: BlockType.TRIGGER, keyword: (int)GameTag.DEATHRATTLE);
            Add("EDR_421", VisualPhase.Damage, "ReuseFX_Shadow_Missile_Blast_Small_Super_Simultaneous:e39b07044149c034d9b1d70182afe5b0", block: BlockType.TRIGGER, keyword: (int)GameTag.DEATHRATTLE);
            Add("TLC_401", VisualPhase.Damage, "ReuseFX_Frost_Missile_Snowball_Medium_Fast_Super_Simultaneous:4fecda861d7d78b4186c3a3c3091c1e5", block: BlockType.TRIGGER, keyword: (int)GameTag.DEATHRATTLE);
            // Quarantined Deathrattle damage, re-admitted (owner 2026-11-16): the client authors no effect for any of these (census: empty),
            // so each shows a substitute like the other Deathrattle routes above. One small Fireblast missile per hit from the dying minion
            // (Sizzling Cinder, Destructive Blaze); one enemy-side pulse (the Flamestrike/Explosive Trap OpponentSide flood) for Avatar of
            // Destruction, Sewer Imp and Felrattler. Like every Deathrattle recipe they start at the dying minion (VisualSource.Dying).
            Add("TLC_249 CATA_586", VisualPhase.Damage, "ReuseFX_Missile_Fire_Fireball_Small_Super:b8e7bb6e0944d204297efdc937967085", block: BlockType.TRIGGER, keyword: (int)GameTag.DEATHRATTLE);
            Add("FIR_778 JAIL_007", VisualPhase.Damage, "ReuseFX_Fire_AE_Flood_OpponentSide_Super:0b9b3e4ef9b62a240b4cbf362c0511b4", VisualTargets.None, block: BlockType.TRIGGER, keyword: (int)GameTag.DEATHRATTLE, group: true);
            // Felrattler (Fel, "all enemy minions"): the client authors no fel one-side area prefab that works as a sub-spell (Fel_AE_OpponentArea_FX,
            // the Exploding Bloatbat trigger effect, washed the whole board in the live check), so it shares the proven enemy-side flood (owner call: fel colour). Area cues play every time the effect runs (owner ruling 2026-11-18), so an empty enemy side still shows the flood.
            Add("CORE_WC_701", VisualPhase.Damage, "ReuseFX_Fire_AE_Flood_OpponentSide_Super:0b9b3e4ef9b62a240b4cbf362c0511b4", VisualTargets.None, block: BlockType.TRIGGER, keyword: (int)GameTag.DEATHRATTLE, group: true);
            Add("JAIL_398", VisualPhase.Damage, "ReuseFX_Fire_AE_Flood_BothSides_Super:1d77444aaeef20d4494e2ad82c551341", VisualTargets.None, block: BlockType.TRIGGER, keyword: (int)GameTag.DEATHRATTLE, group: true);
            Add("EDR_842", VisualPhase.Damage, "ReuseFX_Decay_Missile_AcidGlob_Super_Simultaneous:1e8b03e89cf4f7a4d8dc823cf8132ad1", block: BlockType.TRIGGER);
            Add("TLC_478", VisualPhase.Damage, "ReuseFX_Physical_DemonHunter_AE_Whirlwind_BothSides_Small_Super_Quick:bc23f3d70f7ba4a4aa4ec2f8b4163e46", VisualTargets.None, block: BlockType.TRIGGER, group: true);
            Add("TLC_452t13 TLC_452t22 TLC_452t26", VisualPhase.Damage, "ReuseFX_Physical_Missile_Generic_Super_Simultaneous:6ff0a03c3b353254d887e154c0f94e33", source: VisualSource.Effect);
            Add("TLC_452t27", VisualPhase.Damage, "ReuseFX_Arcane_Missile_PurpleLightning_Super_Simultaneous:a40e6c32f4253314db432d7808a092de", source: VisualSource.Effect);
            Add("EDR_815", VisualPhase.Damage, "ReuseFX_Decay_Missile_AcidGlob_Super_Simultaneous:1e8b03e89cf4f7a4d8dc823cf8132ad1", block: BlockType.TRIGGER, source: VisualSource.Effect);
            Add("TLC_107 TLC_840", VisualPhase.Damage, "ReuseFX_Physical_Missile_Generic_Super_Simultaneous:6ff0a03c3b353254d887e154c0f94e33", block: BlockType.TRIGGER, source: VisualSource.Effect);
            Add("TIME_101", VisualPhase.Damage, "ReuseFX_Arcane_Missile_PurpleLightning_Super_Simultaneous:a40e6c32f4253314db432d7808a092de", block: BlockType.TRIGGER, source: VisualSource.Effect);
            // Cast when drawn: the TRIGGER block carries TriggerKeyword TOPDECK, as retail sends it (Draw.cs).
            Add("JAIL_881t", VisualPhase.Damage, "ReuseFX_Arcane_Missile_PurpleLightning_Super_Simultaneous:a40e6c32f4253314db432d7808a092de", block: BlockType.TRIGGER, subOption: 0, keyword: (int)GameTag.TOPDECK);
            // Blight and Shred of Time: PowerHistory.DrawnCue.
            Add("JAIL_319", VisualPhase.Damage, "ReuseFX_Physical_Impact_Slam_Super:4d1b99bee3bc05d489e03086bf27e295");
            Add("JAIL_441 JAIL_891 JAIL_892 CAP_001 CATA_156 CATA_581 CORE_CATA_007 BE_086 BE_071 JAIL_941t CATA_498 JAIL_515 CATA_785 EDR_820b EDR_570A", VisualPhase.Damage, "ReuseFX_Shadow_Missile_Blast_Small_Super_Simultaneous:e39b07044149c034d9b1d70182afe5b0");
            Add("DINO_132", VisualPhase.Damage, "ReuseFX_Shadow_Missile_Blast_Small_Super_Simultaneous:e39b07044149c034d9b1d70182afe5b0", block: BlockType.TRIGGER, source: VisualSource.Effect);
            Add("CAP_107t", VisualPhase.Damage, "ReuseFX_Generic_Missile_Cannon_Super_Quickest:ed9fdef57cbdcbb44bbfd9f06c1c8d24",
                block: BlockType.TRIGGER, source: VisualSource.Effect);
            Add("CAP_107t", VisualPhase.Damage, "ReuseFX_Generic_Missile_Cannon_Super_Quickest:ed9fdef57cbdcbb44bbfd9f06c1c8d24",
                block: BlockType.TRIGGER, source: VisualSource.Effect, effectIndex: -1);
            Add("CATA_488", VisualPhase.Damage, "ReuseFX_Fire_AE_Flood_BothSides_Super:1d77444aaeef20d4494e2ad82c551341",
                VisualTargets.None, block: BlockType.TRIGGER, source: VisualSource.Effect, group: true);
            Add("TLC_601 CATA_526", VisualPhase.Damage, "ReuseFX_Physical_DemonHunter_AE_Whirlwind_BothSides_Small_Super_Quick:bc23f3d70f7ba4a4aa4ec2f8b4163e46",
                VisualTargets.None, source: VisualSource.Effect, group: true);
            Add("CATA_491", VisualPhase.Damage, "ReuseFX_Shadow_Fire_AE_Shockwave_Small_BothSides_Super:1f77cfbb2d94e3f4982cf07e849fa699",
                VisualTargets.None, source: VisualSource.Effect, group: true);
            Add("CATA_582", VisualPhase.DamageGroup, "ReuseFX_Fire_AE_Flood_BothSides_Super:1d77444aaeef20d4494e2ad82c551341",
                VisualTargets.None, source: VisualSource.Effect, group: true);
            Add("CATA_581", VisualPhase.DamageGroup, "ReuseFX_Shadow_Fire_AE_Shockwave_Small_BothSides_Super:1f77cfbb2d94e3f4982cf07e849fa699",
                VisualTargets.None, source: VisualSource.Effect, group: true);
            Add("EDR_820b EDR_570A", VisualPhase.DamageGroup, "ReuseFX_Shadow_Fire_AE_Shockwave_Small_BothSides_Super:1f77cfbb2d94e3f4982cf07e849fa699",
                VisualTargets.None, source: VisualSource.Effect, group: true);
            Add("JAIL_307", VisualPhase.DamageGroup, "ReuseFX_Fire_AE_Flood_BothSides_Super:1d77444aaeef20d4494e2ad82c551341",
                VisualTargets.None, source: VisualSource.Effect, group: true);
            Add("TIME_015 TIME_018 TIME_431", VisualPhase.Heal, "ReuseFX_Holy_BuffImpact_Heal_Small_Super:98a6ddb5b34da2a419a16dcab9a2ef2c");
            Add("DINO_417", VisualPhase.BoardBuff, "ReuseFX_Rage_BuffImpact_Small_Super:70ca51dd0af761f4d8793bfb07004f38");
            Add("JAIL_201", VisualPhase.BoardBuff, "ReuseFX_Beast_Impact_FangBite_Gold_Super:f25e8e68c2da89040b1477b8c4d989c6", VisualTargets.None, subOption: 0);
            Add("END_010", VisualPhase.BoardBuff, "ReuseFX_Holy_AE_HealingWave_Centered_BothSides_Super:c468a26646b575b45ae00505fea3c00f",
                subOption: 0, source: VisualSource.Effect, group: true);
            Add("END_010", VisualPhase.BoardBuff, "ReuseFX_Holy_AE_HealingWave_Centered_BothSides_Super:c468a26646b575b45ae00505fea3c00f",
                subOption: 1, source: VisualSource.Effect, group: true);
            Add("TIME_601", VisualPhase.Draw, "ReuseFX_DrawBoosh_DemonHunter_Small_Super:425f23a1c2069a9419bc4bff0c753427",
                VisualTargets.None, pulse: true);
            Add("CATA_556", VisualPhase.Create, "ReuseFX_SpawnToHand_Arcane_Runes_Super:da3a6dbbfa826a14da891041cfa32a3b", VisualTargets.None);
            Add("TIME_018", VisualPhase.Create, "ReuseFX_Holy_SpawnToHand_Hero_Super:d469ef317c9243b49bbccdc5eeb0ac81", VisualTargets.None);
            // Issue #26. Where the card's CardDef authors sub-spells (m_SubSpellEffectDefs), the recipe uses them: those are the
            // prefabs retail names in its SUB_SPELL_START rows. Demonic Assault's fel missile and rune-circle summon replace the
            // shadow-missile substitute; Nerubian Swarmguard's copies rise from the ground; Anti-Magic Shell's shell lands on each
            // minion; Raze is Deathwing's half-board AE.
            Add("CORE_SW_088", VisualPhase.Damage, "ReuseFX_Fel_Fire_Missile_Small_Super_Quick:c09acf66646f50c4f9396a863c1e8b90");
            Add("CORE_SW_088", VisualPhase.Summon, "ReuseFX_Fel_Fire_OverrideSpawn_RuneCircle_Hop_Super_Random:b6770809cbf2a2b4a8a9e1bcbba84460", VisualTargets.None);
            Add("CORE_RLK_062", VisualPhase.Summon, "ReuseFX_Necrotic_DeathKnight_OverrideSpawn_FromGround_Super_Random:42069975192ed4a4fb2d84d4925509b7", VisualTargets.None);
            Add("RLK_048", VisualPhase.BoardBuff, "ReuseFX_Necrotic_DeathKnight_BuffImpact_AntiMagicShell_Super_WithIdle:c08f3d01cb170ce4d900696be4d8f13c");
            Add("CATA_190h", VisualPhase.DamageGroup, "CATAFX_Deathwing_AE_HalfBoard_Super:6f6e7e32f2a0f2a4d906ef4aa79b185e",
                VisualTargets.None, source: VisualSource.Effect, group: true);
            // The Portals to Argus author no spell; Broxigar's CardDef authors the portal they summon through.
            Add("TIME_020t2 TIME_020t3 TIME_020t4 TIME_020t5", VisualPhase.Summon, "TIME_020_Broxigar_Fab_OverrideSpawn_Super:3274770da35581d46b774f32fa26880d", VisualTargets.None);
            // Flame Imp's CardDef keeps its Fireblast only as a deprecated trigger slot, which a Battlecry's POWER block never
            // plays; the Fireblast hero power's own missile goes from the Imp to its hero.
            Add("EX1_319 CORE_EX1_319", VisualPhase.Damage, "ReuseFX_Missile_Fire_Fireball_Small_Super:b8e7bb6e0944d204297efdc937967085", source: VisualSource.Effect);
            // Gorishi Stinger is a Demon Hunter spell: a glaive throw, not the acid glob.
            Add("TLC_630t", VisualPhase.Damage, "ReuseFX_Physical_DemonHunter_Missile_Glaive_Small_Super:636507efb4db26a4a9437ed0561e110e");
            // No authored effect in the client for these; the closest shared prefab for what the card does.
            Add("CATA_302", VisualPhase.Heal, "ReuseFX_Holy_BuffImpact_Heal_Small_Super:98a6ddb5b34da2a419a16dcab9a2ef2c");
            Add("CATA_308", VisualPhase.Damage, "ReuseFX_Arcane_AE_Shockwave_Small_BothSides_Super:8e1bfdd78bbd7b3499685e8d9fd21417",
                VisualTargets.None, source: VisualSource.Effect, group: true);
            Add("TIME_005t6", VisualPhase.DamageGroup, "ReuseFX_Fire_AE_Flood_BothSides_Super:1d77444aaeef20d4494e2ad82c551341",
                VisualTargets.None, source: VisualSource.Effect, group: true);
            Add("TIME_005t4", VisualPhase.Armor, "ReuseFX_Physical_BuffImpact_Armor_Super_SourceHero:bf7e3e26888c9d94894b6d54a3ac6ba6");
            // Issue #26, second report. The CardDef authors these, so they replace the substitutes: Ranger General Sylvanas's
            // arrow volley over the enemy side (was a cannon missile per hit), Fumigate's own cloud (was an acid glob) and
            // Lightshower Elemental's large holy heal on each character its Deathrattle heals (was nothing).
            Add("TIME_609", VisualPhase.DamageGroup, "TIME_609_Sylvanas_CIP_Impact_AE_Super:00cbd2d08101507488b1eebc89d6bf92",
                VisualTargets.None, source: VisualSource.Effect, group: true);
            Add("TIME_609", VisualPhase.Damage, "TIME_609_Sylvanas_CIP_Impact_AE_Super:00cbd2d08101507488b1eebc89d6bf92",
                VisualTargets.None, source: VisualSource.Effect, group: true);
            Add("TLC_901", VisualPhase.Damage, "TLCFX_901_Fumigate_Super:2781e5badd1556b49bf824643c973f3d");
            Add("CORE_BAR_310", VisualPhase.Heal, "ReuseFX_BuffImpact_HolyLight_Heal_Large_Super_WithIdle:5cf69a120464ec246bc7e14056fc11bc",
                block: BlockType.TRIGGER, keyword: (int)GameTag.DEATHRATTLE);
            // Retail 37.2 replay evidence (#746): the Mage Imbue power sends one no-target Crystal_Quick volley from the
            // power itself per activation, plus one OverrideSpawn_Hop per Wisp. The Damage row remains the delegated-power
            // fallback for Wisprider (#109); in its normal POWER block the DamageGroup volley suppresses the per-hit cue.
            Add("EDR_851p", VisualPhase.DamageGroup, "ReuseFX_Arcane_Missile_Crystal_Small_Super_Quick:bf8ee57eaa36e41478b9af9d50741670",
                VisualTargets.None, source: VisualSource.Effect, group: true);
            Add("EDR_851p", VisualPhase.Damage, "ReuseFX_Arcane_Missile_Crystal_Small_Super_Quick:bf8ee57eaa36e41478b9af9d50741670",
                VisualTargets.None, source: VisualSource.Effect);
            Add("EDR_851p", VisualPhase.Summon, "ReuseFX_Arcane_OverrideSpawn_Hop_Super:344d741e42819844da4ea3e8f5087814",
                VisualTargets.None, source: VisualSource.Effect);
            // No authored effect for these; the closest shared prefab for what the card does. Flash Flood is a Demon Hunter
            // eye beam, not a snowball; Sylvanas's Triumph shoots arrows, not shadow bolts; Raptor-Nest Nurse's cards come with
            // a paw, not arcane runes. Caged Cranium, Amphibian's Spirit and Underbelly Network's Rat played nothing.
            Add("CATA_533", VisualPhase.Damage, "ReuseFX_Fel_DemonHunter_Missile_EyeBeam_Small_Super:19f497e56d4024342a2879a13a492eb8");
            Add("CATA_557", VisualPhase.Damage, "ReuseFX_Generic_Missile_Arrow_Super_Simultaneous:bbd7f9a5ebabd8e45b0a22cb4446f1d9");
            Add("DINO_434", VisualPhase.Create, "ReuseFX_Beast_SpawnToHand_Paw_Super:83964ef739d02394ea256915fe551907", VisualTargets.None);
            Add("DINO_434", VisualPhase.Create, "ReuseFX_Beast_SpawnToHand_Paw_Super:83964ef739d02394ea256915fe551907",
                VisualTargets.None, block: BlockType.TRIGGER, keyword: (int)GameTag.DEATHRATTLE);
            Add("JAIL_513", VisualPhase.BoardBuff, "ReuseFX_Fel_Fire_BuffImpact_RuneRing_Small_Super:4084b548cbcd5f441bc760dbb5137435", source: VisualSource.Effect);
            Add("EDR_261", VisualPhase.BoardBuff, "ReuseFX_Beast_BuffImpact_Paw_NatureGlow_Super:3dcd14b24f512c84fb7ac2a5ee3a7041");
            Add("EDR_261e", VisualPhase.BoardBuff, "ReuseFX_Beast_BuffImpact_Paw_NatureGlow_Super:3dcd14b24f512c84fb7ac2a5ee3a7041",
                block: BlockType.TRIGGER, keyword: (int)GameTag.DEATHRATTLE);
            // Owner's retail video shows Underbelly Network's Rat just appearing; use the standard spawn.
            Add("JAIL_454", VisualPhase.Summon,
                "ReuseFX_Necrotic_DeathKnight_OverrideSpawn_FromGround_Super:18936aca8a333214ba05320a8816a173", VisualTargets.None);
            // Ever-Changing Elixir (Dungeon Run treasure): its end-of-turn player enchantment ULDA_116e has no CardDef spell, so the
            // transformed minion only swapped its art. Same census-empty gap as above; the stand-in is the transform swirl the
            // client's own transform treasures and boss powers author (Evolve_FX_Fast: LOOTA_BOSS_06p, LOOTA_BOSS_29p,
            // PVPDR_SCH_Active02, GILA_910), on the minion, from the owner's hero. Generic.ChangeEntity opens the Transform phase.
            Add("ULDA_116e", VisualPhase.Transform, "Evolve_FX_Fast:c06316dde15ea734585e53c772a32e01", block: BlockType.TRIGGER);
            // remix 8.55: the powers of Galakrond and his last form author these as sub-spells, which the client never starts alone.
            Add("DRG_238p2", VisualPhase.Create, "Galakrond_Rogue_SpawnToHand_HeroPower:44cc12ab231d19c429148d50db6c128c", VisualTargets.None);
            Add("DRG_238p3", VisualPhase.Summon, "Galakrond_Warlock_HeroPower_OverrideSpawn:f8d4dc75c73442145945ed694f849a9a", VisualTargets.None);
            Add("DRG_238p5", VisualPhase.Create, "Galakrond_Priest_SpawnToHand_HeroPower:5e40fa4ab4134334ebdb362dcc0ff87d", VisualTargets.None);
            Add("DRG_620t3", VisualPhase.Summon, "Galakrond_Shaman_OverrideSpawn_Lightning_Storm:635a94df0322a0244a5d5657e1b3f8c1", VisualTargets.None);
            Add("DRG_202", VisualPhase.BoardBuff, "ReuseFX_BuffImpact_Void_Small_Super:9267a3b2b8b76654e85107553d70a58d");
            // remix 8.55: the other cards that transform minions and author no effect (a run of every implemented card against the
            // client's CardDefs): the same swirl, or the arcane transform for the sheep of Archmage Rafaam.
            Add("BE_093 VAC_324", VisualPhase.Transform, "Evolve_FX_Fast:c06316dde15ea734585e53c772a32e01");
            Add("TIME_005t9", VisualPhase.Transform, "ReuseFX_TransformImpact_Minion_Arcane_Super:440eed6d453960b49bad9e13d81151f4", source: VisualSource.Effect);
            // remix 8.49 (the user: Missile Pod's "1 damage to all enemies" showed nothing): its Battlecry hits each enemy with
            // RemixKit.Damage (one Character.Damage Visual per hit), and its CardDef authors no play effect a census could name here.
            // The stand-in is the admitted quick cannon missile (TIME_001 and the rest above), one per enemy, from the Pod.
            Add("SC_409", VisualPhase.Damage, "ReuseFX_Generic_Missile_Cannon_Super_Quickest:ed9fdef57cbdcbb44bbfd9f06c1c8d24", source: VisualSource.Effect);
            // remix 8.49 (the user: a Rumble Run Shrine woke with no animation): a sleeping Shrine (TRLA_xxxt) wakes up as its Shrine
            // with a CHANGE_ENTITY in its own wake TRIGGER block (DormantRules.Awaken, DormantDefinition.AwakenAs; sub-option 0).
            // The wake gets the same transform swirl the client's own transform treasures author, on the Shrine itself. remix 8.51:
            // the wake block plays the sleeping form's own wake effect (RumbleRunBosses.WakeEffectIndex), so the key carries it.
            Add(string.Join(" ", System.Linq.Enumerable.Select(CardSets.Client.Adventures.DungeonRun.RumbleRunBosses.Shrines, shrine => shrine.Id + "t")),
                VisualPhase.Transform, "Evolve_FX_Fast:c06316dde15ea734585e53c772a32e01", block: BlockType.TRIGGER, subOption: 0, source: VisualSource.Effect,
                effectIndex: CardSets.Client.Adventures.DungeonRun.RumbleRunBosses.WakeEffectIndex);
            AddAbilities(Add);
            AddSilentDamage(Add);
            return result;
        }

        private delegate void AddRecipe(string cards, VisualPhase phase, string prefab, VisualTargets targets = VisualTargets.Resolved,
            bool pulse = false, BlockType block = BlockType.POWER, int keyword = 0, int subOption = -1, VisualSource source = VisualSource.Hero,
            bool group = false, int effectIndex = 0, bool joined = false);

        // remix 8.55: the abilities of the Titans and the Old Gods. The client never plays these by itself: it authors them as
        // m_SubSpellEffectDefs or m_SubOptionEffectDefs of the body or of the ability card (client 37.0.0.254477 CardDefs, read-only)
        // and waits for a SUB_SPELL_START naming them. The ability names the recipe and the body is the origin (PowerHistory.AbilityBody).
        // An Old God ability whose own CardDef has a play effect needs no row: its POWER block plays it.
        private static void AddAbilities(AddRecipe add)
        {
            void One(string ability, VisualPhase phase, string prefab, VisualTargets targets = VisualTargets.Resolved) => add(ability, phase, prefab, targets);
            const VisualTargets board = VisualTargets.None;
            // Norgannon.
            One("TTN_075t", VisualPhase.Damage, "TTNFX_Norgannon_Missile_Super:a6a130fbcedc58b4e9daa2ae8a0b3259");
            One("TTN_075t2", VisualPhase.Ability, "TTNFX_Norgannon_AE_Debuff_Super:0d73c0a728565084895fd6f63799ed2b", board);
            One("TTN_075t3", VisualPhase.AbilityImpact, "TTNFX_Norgannon_Impact_Secret_Super:5e489e2a270390a46815eeee350781ce");
            // Aggramar, on the weapon he arms.
            One("TTN_092t1 TTN_092t2 TTN_092t3", VisualPhase.AbilityImpact, "TTNFX_AggramarTheAvenger_CommandingBuff_Super:e379405d764335b46bdc331a00872fa2");
            // Khaz'goroth.
            One("TTN_415t", VisualPhase.Ability, "TTNFX_TitanForge_BuffImpact_DeckAE_Super:25d2012fe7c9f5a46811f83846dcc0bd", board);
            One("TTN_415t2", VisualPhase.AbilityImpact, "TTNFX_HeartofFlame_BuffImpact_Super 1:e57d3193b2d231741808a95492120cf9");
            One("TTN_415t3", VisualPhase.AbilityImpact, "TTNFX_HeartofFlame_BuffImpact_Super:fb25f82ca3813da488782205e905245d");
            // Aman'Thul.
            One("TTN_429t", VisualPhase.Summon, "TTNFX_Amanthul_ShapeTheStars_OverrideSpawn:377390918d2774340a09fc5b5376fbd7", board);
            One("TTN_429t2", VisualPhase.AbilityImpact, "TTNFX_Amanthul_StrikeFromHistory_MinionRemove_Super:d8ec8f2e0aa874648a08df950a6e2576");
            One("TTN_429t3", VisualPhase.Summon, "TTNFX_Amanthul_VisionOfHeroes_OverrideSpawn:f37819c9f8fa369488c4bec4228ec055", board);
            // Yogg-Saron, Unleashed.
            One("YOG_516t", VisualPhase.Ability, "TTNFX_YoggSaronUnleashed_ReignOfChaos_Super:113cf40ef2d0e894ea62b262e44f6a48");
            One("YOG_516t2", VisualPhase.Ability, "TTNFX_YoggSaronUnleashed_InduceInsanity_AE_Super:7b95350f74c8f0d439e09075796844f4", board);
            One("YOG_516t3", VisualPhase.Create, "TTNFX_YoggSaronUnleashed_TentacleSwarm_SpawnToHand_Super:a793edeff7d38ca418f298e4f833f02f", board);
            // Golganneth.
            One("TTN_800t", VisualPhase.Ability, "TTNFX_RoaringOceans_BoardAE_Super:5fea45f59033ec341a49ffa69cd092b4", board);
            One("TTN_800t", VisualPhase.AbilityImpact, "TTNFX_RoaringOceans_Heal_Impact_Super:3785c5a9ba3902e4fab6ae5a52882933");
            One("TTN_800t2", VisualPhase.Damage, "TTNFX_LordOfSkies_Missile_Idle_Super:be88052d37d93894394203458eed9316");
            One("TTN_800t3", VisualPhase.Draw, "TTNFX_ShargahnsWrath_SpawnFromDeck_Super:04b1fa61d1456c04993429cd57772b0a", board);
            // Amitus. Her first ability only draws: its effect moves the drawn card itself and has not been seen in the game.
            One("TTN_858t2", VisualPhase.AbilityImpact, "TTNFX_Amitus_Empowered_SuperSpell:9b572f34b821c104fa68559482c59473");
            One("TTN_858t3", VisualPhase.AbilityImpact, "TTNFX_Amitus_Pacified_SuperSpell:8601c113f7f5f2e4e81bc5cc7ffefee7");
            // Eonar, and the Ancient each ability brings.
            One("TTN_903t", VisualPhase.Ability, "TTNFX_EonarTheLifebinder_SpontaneousGrowth_Super:7d9d8129f8cc6784ca65ec9de00975bf", board);
            One("TTN_903t2", VisualPhase.AbilityImpact, "TTNFX_EonarTheLifebinder_BountifulHarvest_Super:f5d69c9104a8dcb4b9ca2598a63c98d9");
            One("TTN_903t3", VisualPhase.Ability, "TTNFX_EonarTheLifebinder_Flourish_Super:29ffc1310dc3ce6449438f22078a9813", board);
            One("TTN_903t TTN_903t2 TTN_903t3", VisualPhase.Summon, "TTNFX_EonarTheLifebinder_OverrideSpawn_Super:17007b7145998a24197f3de88ce9938d", board);
            // Sargeras: nothing is authored for the banish, so the admitted shadow wave; his Demons use their portal's own spawn.
            One("TTN_960t2", VisualPhase.Ability, "ReuseFX_Shadow_Fire_AE_Shockwave_Small_BothSides_Super:1f77cfbb2d94e3f4982cf07e849fa699", board);
            One("TTN_960t3", VisualPhase.Summon, "TTNFX_TwistingNether_Demon_OverrideSpawn:e553a867f3f00b44a8d7afe3d38e7ba8", board);
            // V-07-TR-0N Prime.
            One("TTN_721t", VisualPhase.Damage, "TTNFX_AttachCannons_Rocket_Missile_Super:b91a3a1786e0fdf43896613d322a0669");
            One("TTN_721t1", VisualPhase.AbilityImpact, "TTNFX_FullPower_Impact_Super:66113fd5515562a45b698143879dc5e3");
            One("TTN_721t2", VisualPhase.AbilityImpact, "TTNFX_MaximizeDefences_Impact_Super:ec069206949fa3b4fb57bbc0cd57577f");
            // The Old Gods.
            One("BE_009t2", VisualPhase.Damage, "ReuseFX_Shadow_Missile_Blast_Small_Super_Simultaneous:e39b07044149c034d9b1d70182afe5b0");
            One("BE_013t1", VisualPhase.Damage, "BEFX_WrathofCthun_Missile_FX:f2eed388054fe004381907ee015214a5");
            One("BE_013t2", VisualPhase.BoardBuff, "BEFX_TentaclesofCthun_BuffImpact_Super:a1b79829659635845885ed897bfa975b");
            One("BE_013t6", VisualPhase.Damage, "BEFX_GlareofCthun_Missile_Super:dcd2dbe76460640428440d12a6c71dc9");
            One("BE_017t6", VisualPhase.Ability, "BEFX_DomainofNzoth_Missile_Super:bf767ce8fd847514382939257c77803f");
            One("BE_017t4", VisualPhase.Ability, "BEFX_MasteryofNzoth_BuffImpact_Super:3bc9f6ac4bd322041bd4fd3f03ba7551");
            One("BE_784t3", VisualPhase.BoardBuff, "BEFX_BlessingofYShaarj_BuffImpact_Super:3a249be53ef98174486196a899d49cd3");
            One("BE_784t2", VisualPhase.Summon, "BEFX_GiftofYShaarj_OverrideSpawn_Super:bdd1937e0440f5544ac81369c26b50ae", board);
            One("BE_784t2", VisualPhase.Create, "BEFX_GiftofYShaarj_SpawntoHand:2318643f52501f342a770066550b24e8", board);
        }

        // remix 8.17: the Elixir was one case of a class. Every board transform an enchantment fires from its own TRIGGER block (a
        // relic, a treasure, a passive: Evolution TRLA_808e, Call of Legends DALA_735e, Ever-Changing Elixir ULDA_116e) has no client
        // spell to play: the client reads a TRIGGER block's FX from the source card's m_TriggerEffectDefs, and these enchantments
        // have none (client 37.0.0.254477 CardDefs, read-only). They get the same stand-in swirl unless a recipe of their own exists.
        internal static readonly SubSpellRecipe EnchantmentTransform =
            new SubSpellRecipe("Evolve_FX_Fast:c06316dde15ea734585e53c772a32e01", VisualSource.Hero, VisualTargets.Resolved);

        // remix 8.55: every card implemented here whose damage or destruction the client has nothing to show for (each one played against
        // the client's CardDefs, 37.0.0.254477: no play, trigger or sub-option effect). Where its CardDef names a sub-spell, that one;
        // otherwise a shared prefab by what the card is: a wave over the board for the whole board, one missile per hit for the rest.
        private static void AddSilentDamage(AddRecipe add)
        {
            const string cannon = "ReuseFX_Generic_Missile_Cannon_Super_Quickest:ed9fdef57cbdcbb44bbfd9f06c1c8d24",
                arrow = "ReuseFX_Generic_Missile_Arrow_Super_Simultaneous:bbd7f9a5ebabd8e45b0a22cb4446f1d9",
                blow = "ReuseFX_Physical_Missile_Generic_Super_Simultaneous:6ff0a03c3b353254d887e154c0f94e33",
                fireball = "ReuseFX_Fire_Missile_Fireball_Medium_Super_Simultaneous:161d5760bd9de1e41baf4c5611e61eed",
                frost = "ReuseFX_Frost_Missile_Snowball_Medium_Fast_Super_Simultaneous:4fecda861d7d78b4186c3a3c3091c1e5",
                lightning = "ReuseFX_Lightning_Missile_Bolt_Small_Super_Simultaneous:4e176ec954bdc6f4bb7494e521d35c8a",
                arcane = "ReuseFX_Arcane_Missile_PurpleLightning_Super_Simultaneous:a40e6c32f4253314db432d7808a092de",
                holy = "ReuseFX_Holy_Missile_Smite_Medium_Super_Quick_FastActorTriggers:30caf938696e3224bb610c73b35469e6",
                shadow = "ReuseFX_Shadow_Missile_Blast_Small_Super_Simultaneous:e39b07044149c034d9b1d70182afe5b0",
                fel = "ReuseFX_Fel_Fire_Missile_Small_Super_Quick:c09acf66646f50c4f9396a863c1e8b90",
                whirlwind = "ReuseFX_Physical_DemonHunter_AE_Whirlwind_BothSides_Small_Super_Quick:bc23f3d70f7ba4a4aa4ec2f8b4163e46",
                fireBoard = "ReuseFX_Fire_AE_Flood_BothSides_Super:1d77444aaeef20d4494e2ad82c551341",
                fireSide = "ReuseFX_Fire_AE_Flood_OpponentSide_Super:0b9b3e4ef9b62a240b4cbf362c0511b4",
                shadowBoard = "ReuseFX_Shadow_Fire_AE_Shockwave_Small_BothSides_Super:1f77cfbb2d94e3f4982cf07e849fa699",
                shadowSide = "ReuseFX_AE_Void_FireFlood_OpponentSide_Super:f013b5629e7092b4883fefce2846a58e",
                frostBoard = "ReuseFX_Frost_DeathKnight_AE_Shockwave_Small_BothSides_Super:3bf56497742e7584cbcf43e1f7ab276c",
                landslide = "ReuseFX_Landslide_AE_Super:531b37e3c41a12f478d248fd76011e92";
            void Wave(string cards, string prefab) =>
                add(cards, VisualPhase.DamageGroup, prefab, VisualTargets.None, source: VisualSource.Effect, group: true);
            void LastWave(string cards, string prefab) =>
                add(cards, VisualPhase.DamageGroup, prefab, VisualTargets.None, block: BlockType.TRIGGER, keyword: (int)GameTag.DEATHRATTLE, group: true);
            // A card that hits several at once fires one volley, as a stand-in does (PowerHistory.StandIn). The ones that split or repeat
            // their damage keep one missile after another, and Bola Shot its own slam on each minion.
            var inTurn = new HashSet<string>(("RLK_818 WW_006 WW_348 TTN_753t WW_427 VAC_520 VAC_520t VAC_520t2 TID_075 BE_258 JAM_002 BE_183 DMF_254t3 RLK_534 "
                + "TTN_460 VAC_416 TOY_370 BE_327t2 TTN_458 TTN_458t TOY_606 WC_020 BE_223 TSC_211 RLK_570t3t YOP_027 TRL_127 AV_285 DMF_085 GDB_100b DED_525 TOY_101").Split(' '));
            void Shots(string cards, string prefab, VisualSource source, BlockType block = BlockType.POWER, int keyword = 0)
            {
                foreach (string id in cards.Split(' '))
                    add(id, VisualPhase.Damage, prefab, block: block, keyword: keyword, source: source, joined: !inTurn.Contains(id));
            }
            void LastShots(string cards, string prefab) => Shots(cards, prefab, VisualSource.Hero, BlockType.TRIGGER, (int)GameTag.DEATHRATTLE);
            // A spell shoots from its caster's hero, a minion from itself.
            void Spell(string cards, string prefab) => Shots(cards, prefab, VisualSource.Hero);
            void Body(string cards, string prefab) => Shots(cards, prefab, VisualSource.Effect);

            Wave("AV_108 BAR_840 BAR_845 RLK_104 SW_089 GDB_226 YOG_502t TTN_463", whirlwind);
            Wave("BT_117 DRG_249", "ReuseFX_AE_Physical_Whirlwind_Small_Super_BothSides_Quick:c8b6e1df48a46a14bbe4d3f75e66f10d");
            Wave("SW_107 UNG_848 CORE_UNG_848", fireBoard);
            Wave("VAC_414 GDB_305 TOY_714 VAC_449t5 VAC_449t10 VAC_449t14 VAC_449t17 VAC_449t19 VAC_449t20", fireSide);
            Wave("BAR_911 NX2_017 REV_840 DMF_254t4 WORK_008", shadowBoard);
            Wave("AV_313 EDR_846t4 RLK_815", shadowSide);
            Wave("VAC_953", frostBoard);
            Wave("DEEP_010 YOP_023", landslide);
            Wave("DRG_099t4", "Annihilation_AE_FX:805d3d771e0f834479d640f41c4290ae");
            Wave("DRG_307", "BreathOfTheInfinite_FullBoard_FX:ecd4a56ce161ed14ab8b4fafad59284e");
            Wave("TSC_924", "TSCFX_AbyssalWave_AE_BothSides_Super:a974b9eda6be00d4391f06a534b17c85");
            LastWave("WW_397", fireBoard);
            LastWave("AV_325 EDR_459", shadowSide);
            // Afflicted Devastator's Battlecry hits its own side, its Deathrattle the other one.
            add("EDR_459", VisualPhase.DamageGroup, shadowSide, VisualTargets.None, source: VisualSource.Rival, group: true);

            // The user (23/12: "no se nota que hace nada"): Azari's Devour, the one damaging boss power the client keeps nothing for; the general
            // stand-in leaves Hero Powers out (PowerHistory.BlankHere). A Shadow Bolt from the hero at each enemy it hits.
            Spell("LOOTA_BOSS_34p", "ShadowBolt_FX:e6ce5b6e7e1250e4a92dac52a3508671");
            Spell("DED_518", cannon);
            Spell("BAR_032 RLK_818 WW_006 WW_348", arrow);
            Spell("REV_369", "ReuseFX_Generic_Missile_Arrow_Super:c831c89ee757a5f4cb01d1efa538d05d");
            Spell("SW_046 TOY_883 WW_001t12 WW_001t5 VAC_419", blow);
            Spell("ONY_006 TTN_753t WW_377 WW_427", fireball);
            Spell("VAC_520 VAC_520t VAC_520t2", frost);
            Spell("TTN_831 TID_075", lightning);
            Spell("BE_258 GDB_851a JAM_002 WW_336", arcane);
            Spell("BE_183", holy);
            Spell("BE_EVENT_102 DMF_254t3 RLK_534 TTN_460 VAC_416", shadow);
            Spell("AV_281 AV_285 ETC_069", fel);
            Body("AV_126 SC_413t", cannon);
            Body("DED_525", "DEDFX_GoliathSneedsMasterpiece_Battlecry_Missile_Rocket_Super:9139dbd119f82ba44afae8ddb949f802");
            Body("TOY_101", arrow);
            Body("BAR_750 TOY_509 WW_346 WW_900", blow);
            Body("TOY_370", fireball);
            Body("DRG_213", "ReuseFX_Missile_Ice_Snowball_Medium_Super:d5fad6e8b721b1c4981a52b26f546955");
            Body("JAIL_805t", lightning);
            Body("BE_327t2 SC_765 TTN_458 TTN_458t", arcane);
            // remix 8.58: what a Starship Piece does, on its own or aboard (PowerHistory.ShipPiece). The client authors nothing for these
            // but the Displacer's copy and the Exodar's protocols, which name their own.
            Body("SC_403b", "TSCFX_GaiaTheTechtonic_Rocket_Missile_Small_Super_Fast:188ddd7f176137f4cb7adb23f86b7b17");
            Body("GDB_104", fel);
            Body("GDB_111", "ReuseFX_Decay_Missile_AcidGlob_Super_Simultaneous:1e8b03e89cf4f7a4d8dc823cf8132ad1");
            add("GDB_466", VisualPhase.Summon, "GDBFX_GravitationalDisplacer_OverrideSpawn_Super:6edcf8b828c39c342b66136ee18c83f2", VisualTargets.None, source: VisualSource.Effect);
            Spell("GDB_100b", "GDBFX_TheExodar_OffensiveFormation_Missile_FX:261e9f8c8f246d043922421e1846f579");
            add("GDB_100c", VisualPhase.Create, "GDBFX_The Exodar_CrewTransport_SpawnToHand:1157db0d4517f1247b0dfb2008f3a0e8", VisualTargets.None);
            LastShots("DMF_085", "Rocket_Missile_Small_FX:96d4aecc2f71cb248a9990d762a09f11");
            LastShots("ETC_086 TOY_606 TOY_646", blow);
            // remix 8.68 (the user: Humongous Owl shows nothing): every other Deathrattle of the remix's cards that hits or destroys and has
            // no trigger effect of its own in the client (its CardDef's list is empty, 37.0.0.254477).
            LastShots("AV_704 TOY_356 RLK_029 BE_550", blow);
            LastShots("RLK_551 RLK_910e", shadow);
            LastShots("TSC_001", cannon);
            LastWave("ETC_520", whirlwind);
            add("TIME_603", VisualPhase.Destroy, cannon, block: BlockType.TRIGGER, keyword: (int)GameTag.DEATHRATTLE);
            add("REV_251 GIL_614", VisualPhase.Destroy, shadow, block: BlockType.TRIGGER, keyword: (int)GameTag.DEATHRATTLE);

            // remix 8.58: the locations whose activation the client has no play effect for. First the ones whose CardDef names a sub-spell of
            // their own for it, which only a SUB_SPELL_START plays.
            const VisualTargets board = VisualTargets.None;
            void Place(string cards, VisualPhase phase, string prefab, VisualTargets targets = VisualTargets.Resolved) =>
                add(cards, phase, prefab, targets, source: VisualSource.Effect);
            Place("FIR_907", VisualPhase.Summon, "FIRFX_Amirdrassil_OverrideSpawn_Super:bd401c6b2028ca54c908541b3329dbe1", board);
            Place("JAIL_887", VisualPhase.Summon, "JAILFX_ZuramatsPrison_OverrideSpawn_Super:2fee95117e26bb94a81058f459eefde2", board);
            Place("TIME_211t2 TIME_211t2t", VisualPhase.Summon, "TIMEFX_LadyAzshara_Override_Super:533f9d210320cd544954435b58f77c74", board);
            Place("TIME_446", VisualPhase.Create, "TIME_EternalHold_SpawntoHand:bc5a2cbf73303374eb1053e943aa45fb", board);
            Place("TIME_890t2", VisualPhase.Summon, "TIMEFX_KarazhantheSanctum_OverrideSpawn_Super:13f3c302aad682c4b99f08d3ee04c8e9", board);
            Place("VAC_425", VisualPhase.Damage, "ReuseFX_Generic_Missile_Cannon_Super:7d4cfbe4ab71a544e923802df252a1e1");
            // Then the ones with nothing authored, by what they do: a made card flies from the place, a buff lands on its minion, and a
            // change nobody could see (the next card cheaper, Spell Damage for a turn) marks the hero it is for. One that only draws or
            // summons shows that by itself, as Underbelly Network does above.
            Place("JAIL_987", VisualPhase.Create, "ReuseFX_Lightning_SpawnToHand_Super:422bf053f1480c942b54ff2e696c8027", board);
            Place("SC_000", VisualPhase.Create, "ReuseFX_SpawnToHand_Beast_Paw_Super:c4687968cd151814586301bcf1709fdc", board);
            Place("SC_019", VisualPhase.Damage, "ReuseFX_Decay_Missile_AcidGlob_Super_Simultaneous:1e8b03e89cf4f7a4d8dc823cf8132ad1");
            Place("JAM_009", VisualPhase.BoardBuff, "ReuseFX_Generic_BuffImpact_Musical_Super:b7310b6694c808d4387ea674579bdf81");
            Place("MEND_044", VisualPhase.BoardBuff, "ReuseFX_BuffImpact_Nature_Small_Super:1d0b96db4bddf0545b248f78b419d290");
            Place("TIME_044 TIME_044t1 TIME_044t2", VisualPhase.BoardBuff, "ReuseFX_BuffImpact_Mech_Gears_ImpactOnly_Super:d1b9562bdb2e2dc429b4eece6c0d95a1");
            Place("WW_001t11", VisualPhase.BoardBuff, "ReuseFX_BuffImpact_Rage_Small_Super:0f56092efcbd8e74bb69ecd951b50906");
            Place("CATA_301", VisualPhase.Ability, "ReuseFX_BuffImpact_Shadow_Small_Super:1c29682013448ab4984625a466f3fa54");
            Place("SC_751 TOY_512 TOY_850", VisualPhase.Ability, "ReuseFX_Arcane_BuffImpact_Super:3e2bf9a55255bf54c926f9e6b26f3055");

            // remix 8.58: the cards the run of 8.55 had left. Bola Shot and Gigafin name these themselves; a devoured minion is swallowed like
            // Gigafin's, From De Other Side's copies climb out of the ground, and Primordial Bulwark (no Card of its own) answers from the hero.
            Spell("YOP_027", "ReuseFX_Physical_Impact_Slam_Super:4d1b99bee3bc05d489e03086bf27e295");
            add("ULDA_045", VisualPhase.Damage, holy, block: BlockType.TRIGGER);
            add("REV_017 REV_017t", VisualPhase.Destroy, "TSCFX_Gigafin_Swallow_Impact_Super:3dde71c3254a90a48a942dfd171b7727", source: VisualSource.Effect);
            add("RLK_911", VisualPhase.Summon, "ReuseFX_Necrotic_DeathKnight_OverrideSpawn_FromGround_Super:18936aca8a333214ba05320a8816a173", board);
            add("TSC_962", VisualPhase.Summon, "TSCFX_Gigafin_Deathrattle_OverrideSpawn:23f4f97b5c0389442bad6f9dc846d58e", board,
                block: BlockType.TRIGGER, keyword: (int)GameTag.DEATHRATTLE);

            // remix 8.62 (the user: Deadly Shot shows nothing): the plugin keeps these three off their own spell, whose old missile can
            // hang the match after it removes a minion (ClientBridge.BeforeLocalPowerAnimation). They shoot the shared arrow instead.
            add("EX1_617", VisualPhase.Destroy, arrow);
            add("OG_061 LOOT_077", VisualPhase.Damage, arrow);

            // remix 8.75 (in game: Perpetual Flame killed six minions and showed nothing): the spells 8.55 took for having an effect, because
            // the client gives them a voice line as they are played, and the ones with nothing at all that it missed. Authored names first.
            Spell("TRL_127", "CannonBarrage_Missile_FX:e26b4681614e0964aa8ef7afebc560d1");
            Spell("JAM_013", "JAMFX_Fire_Arcane_Missile_Super:58f0ac14238370c44a736bb83b7ff9c9");
            Spell("VAC_952", "ReuseFX_Fel_Fire_Impact_Small_Green_Super:705ae9a848a070a48b86a5278c747bc4");
            Spell("WC_020 DEEP_011 TTN_753 VAC_526 BE_302", fireball);
            Spell("AV_224 ONY_010 SW_321 RLK_804 DEEP_003", arrow);
            Spell("RLK_843 DED_517", arcane);
            Spell("VAC_915", lightning);
            Spell("SC_411", cannon);
            Spell("SCH_514 BE_223 BE_877 VAC_951 MIS_707 TSC_211 RLK_570t3t", shadow);
            Spell("SW_311 SW_412 TSC_932 TSC_651 DEEP_009 VAC_460 REV_939 REV_307 TIME_619t2", blow);
            Spell("TOY_602 WW_044t", fel);
            add("WC_014 REV_252", VisualPhase.Destroy, shadowBoard, VisualTargets.None, source: VisualSource.Effect, group: true);
            add("JAIL_433 BE_325 CAP_403 CATA_EVENT_402 TLC_235 RLK_537 TTN_932 EDR_531 RLK_570t2", VisualPhase.Destroy, shadow);
            // The Death Knight cards that change a board and have nothing of their own in the client: the shared effects of their runes.
            const string necrotic = "ReuseFX_Necrotic_DeathKnight_BuffImpact_Small_Super:826a514f97c88fd47bc3fb4b526660d2";
            add("RLK_707", VisualPhase.BoardBuff, necrotic);
            add("CATA_467", VisualPhase.BoardBuff, necrotic, block: BlockType.TRIGGER);
            add("EDR_816", VisualPhase.BoardBuff, necrotic, block: BlockType.TRIGGER, source: VisualSource.Effect);
            add("CATA_699", VisualPhase.BoardBuff, "ReuseFX_Blood_DeathKnight_BuffImpact_Super:6d32487e30365734491f8cc05671762f", source: VisualSource.Effect);
            add("JAM_008", VisualPhase.Summon, "ReuseFX_Necrotic_DeathKnight_OverrideSpawn_FromCorpse_Super:5f189b59ddd96234ba95040813a40274", board);
            add("VAC_939", VisualPhase.Destroy, "ReuseFX_Warlock_Impact_Chomp_Super_WithIdle:ab6c89f8865a0cc488472874476bf2a9");

            // Destroy: the board at once, or each of a few.
            add("CAP_805 END_028 JAIL_118 JAIL_510 REV_252t", VisualPhase.Destroy, shadowBoard, VisualTargets.None, source: VisualSource.Effect, group: true);
            add("RLK_570t2t2 VAC_700", VisualPhase.Destroy, shadow);
            add("SC_406", VisualPhase.Destroy, cannon, source: VisualSource.Effect);
            add("JAIL_444 VAC_449t4 VAC_449t9 VAC_449t13 VAC_449t16 VAC_449t18 VAC_449t20", VisualPhase.Destroy, shadow, source: VisualSource.Effect);
        }

        /// <summary>A play's stand-in reused by the same card's Deathrattle (PowerHistory.Visual): cued at the dying minion.</summary>
        internal static SubSpellRecipe AsDeathrattle(SubSpellRecipe play) => play.Source == VisualSource.Inherit ? play
            : new SubSpellRecipe(play.Prefab, VisualSource.Dying, play.Targets, play.Pulse, play.Group);

        /// <summary>The recipe a power has when it resolves in its own POWER block.</summary>
        internal static SubSpellRecipe FindOwnPower(string sourceCard, VisualPhase phase) =>
            Recipes.TryGetValue((sourceCard, BlockType.POWER, 0, -1, 0, phase), out var recipe) ? recipe : null;

        internal static SubSpellRecipe Find(PowerHistoryBlockStart block, string sourceCard, VisualPhase phase)
        {
            if (block == null) return null;
            string identity = string.IsNullOrEmpty(block.EffectCardId) ? sourceCard : block.EffectCardId;
            return Recipes.TryGetValue((identity, block.BlockType, block.EffectIndex.GetValueOrDefault(),
                block.Index, block.TriggerKeyword.GetValueOrDefault(), phase), out var recipe) ? recipe : null;
        }
    }
}
