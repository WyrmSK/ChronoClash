using System;
using System.Linq;
using SabberStoneCore.Enums;
using SabberStoneCore.Kettle;
using SabberStoneCore.Model;
using SabberStoneCore.Model.Entities;
using SabberStoneCore.Presentation;
using SabberStoneCore.Tasks.PlayerTasks;
using static Core2026Proof;

internal static partial class Remix2019Proof
{
    // Which side of the wrapper a deck-spawn falls on is read from the effect the running client plays for the block.
    [GroupProof("deck-spawn-effect-name")]
    private static void DeckSpawnEffectName()
    {
        try
        {
            foreach (var (id, effect) in new[] {
                ("DALA_Warrior_HP2", "SpawnToDeck_Generic_CardFromScript_FX"), ("AV_316hp", "AVFX_ChainsOfDread_Fel_SpawnToDeck_HeroPower_Super"),
                ("DALA_BOSS_37p", "SpawnToDeck_Generic_CardFromScript_FX"), ("DALA_BOSS_42p", "SpawnToDeck_Gears_HeroPower_FX"),
                ("ULDA_BOSS_08p", "SpawnToDeck_SandSurge_FX"), ("RLK_039", "RLKFX_PlaguedGrain_SpawnToDeck_Super"),
                ("WW_372", "ReuseFX_Generic_SpawnToDeck_NoFX_CardFromScript_Super") })
                foreach (bool spawns in new[] { true, false })
                {
                    // The same card with another play effect needs the wrapper: the name decides, not the card.
                    var t = Table923(id, spawns ? effect : "Own_Missile_FX");
                    t.Me.BaseMana = 10;
                    if (Cards.FromId(id).Type == CardType.HERO_POWER)
                    {
                        t.Me.Hero.HeroPower = (HeroPower)Entity.FromCard(t.Me, Cards.FromId(id));
                        t.Me.Hero.HeroPower.IsExhausted = false;
                        Check(t.Game.Process(HeroPowerTask.Any(t.Me, id == "DALA_BOSS_42p" ? Put902(t.Me, "CS2_182") : null)), id + " is used");
                    }
                    else Cast923(t, id);
                    var rows = t.Game.PowerHistory.Last;
                    int wraps = Shown923(t.Game).Count(start => start.SpellPrefabGuid == PowerHistory.GeneratedShufflePrefab), scope = 0, direct = 0, made = 0;
                    foreach (var row in rows)
                    {
                        scope += row is PowerHistorySubSpellStart ? 1 : row is PowerHistorySubSpellEnd ? -1 : 0;
                        if (row is PowerHistoryFullEntity full && Fx855Zone(full) == (int)Zone.DECK) { made++; direct += scope == 0 ? 1 : 0; }
                    }
                    Console.WriteLine("  " + id + " " + (spawns ? "deck-spawn" : "other") + " wraps=" + wraps + " made=" + made + " direct=" + direct);
                    Check(made > 0 && wraps == (spawns ? 0 : 1) && direct == (spawns ? made : 0), id + (spawns ? " leaves its cards to its own effect" : " keeps the wrapper")
                        + ": wraps=" + wraps + " made=" + made + " direct=" + direct);
                    Balanced923(t.Game);
                }
        }
        finally { AuthoredSubSpells.Client = null; }
        Check(PowerHistory.IsDeckSpawnPlaySpell("LOE_002") && !PowerHistory.IsDeckSpawnPlaySpell("GIL_828"), "with no client to ask the pinned list answers");
    }

    private static int Fx855Zone(PowerHistoryFullEntity full) => full.Entity.Tags.TryGetValue(GameTag.ZONE, out int zone) ? zone : 0;

    // A countdown on a player shows the effects of the card that left it, from that player's hero.
    [GroupProof("player-countdown-effects")]
    private static void PlayerCountdownEffects()
    {
        try
        {
            string[] aviana = { "Own_StartOfTurn", "Own_StartOfTurnComplete", "Own_Buffs_Super", "Own_DeckBuff_Super" };
            foreach (bool cards in new[] { true, false })
            {
                var t = Table923("EDR_895", "", aviana);
                t.Me.BaseMana = 10; Cast923(t, "EDR_895");
                Check(!Seen923(t.Game).Contains("Own_"), "nothing of the countdown shows on play: " + Seen923(t.Game));
                foreach (string wanted in new[] { "Own_StartOfTurn/1", "Own_StartOfTurn/1", cards ? "Own_StartOfTurnComplete/1 Own_Buffs_Super/1 Own_DeckBuff_Super/1" : "Own_StartOfTurnComplete/1 Own_Buffs_Super/1" })
                {
                    Check(t.Game.Process(EndTurnTask.Any(t.Game.CurrentPlayer)), "the turn ends");
                    Check(!Seen923(t.Game).Contains("Own_"), "the other player's turn does not count: " + Seen923(t.Game));
                    if (wanted.Contains("Complete") && !cards) foreach (var card in t.Me.DeckZone.ToArray()) t.Me.SetasideZone.Add(t.Me.DeckZone.Remove(card));
                    if (t.Me.HandZone.Count == 0) Hold902(t.Me, Cards.FromId("CS2_182"));
                    Check(t.Game.Process(EndTurnTask.Any(t.Game.CurrentPlayer)), "the turn ends");
                    var shown = Shown923(t.Game).Where(start => start.SpellPrefabGuid.StartsWith("Own_", StringComparison.Ordinal)).ToList();
                    string seen = string.Join(" ", shown.Select(start => AuthoredSubSpells.Name(start.SpellPrefabGuid) + "/" + start.Targets.Count));
                    Check(seen == wanted && shown.All(start => start.Source == t.Me.Hero.Id), wanted + " expected: " + seen);
                    // The one effect for every turn left reads the number from its source, and it has to be there first.
                    var rows = t.Game.PowerHistory.Last;
                    int opens = rows.IndexOf(shown[0]);
                    int left = t.Me.AppliedEnchantments.FirstOrDefault(e => e.Card.Id == "EDR_895t")?[GameTag.TAG_SCRIPT_DATA_NUM_1] ?? 0;
                    Check(rows.Take(opens).OfType<PowerHistoryTagChange>().Any(tag => tag.EntityId == t.Me.Hero.Id && tag.Tag == GameTag.FX_DATANUM_1 && tag.Value == left),
                        "the hero says " + left + " left before it starts");
                    Balanced923(t.Game);
                }
            }
            // Bonelord Frostwhisper names one for each turn left, and none for the end.
            var lich = Table923("RLK_591", "", "Own_DeathImpact_Super", "Own_3TurnsLeft_Super", "Own_2TurnsLeft_Super", "Own_1TurnsLeft_Super",
                "Own_3TurnsLeft_StartOfTurn_Super", "Own_2TurnsLeft_StartOfTurn_Super", "Own_1TurnsLeft_StartOfTurn_Super");
            var bone = Put902(lich.Me, "RLK_591");
            bone.Destroy(); lich.Game.DeathProcessingAndAuraUpdate();
            Controller cursed = new[] { lich.Me, lich.Foe }.Single(side => side.AppliedEnchantments?.Any(e => e.Card.Id == "RLK_591e") == true);
            foreach (string wanted in new[] { "Own_2TurnsLeft_StartOfTurn_Super/1", "Own_1TurnsLeft_StartOfTurn_Super/1" })
            {
                do Check(lich.Game.Process(EndTurnTask.Any(lich.Game.CurrentPlayer)), "the turn ends"); while (lich.Game.CurrentPlayer != cursed);
                Check(Seen923(lich.Game).Split(' ').Where(name => name.StartsWith("Own_", StringComparison.Ordinal)).SequenceEqual(new[] { wanted }), wanted + " expected: " + Seen923(lich.Game));
                Balanced923(lich.Game);
            }
        }
        finally { AuthoredSubSpells.Client = null; }
        Console.WriteLine("a countdown on a player shows the effects of the card that left it");
    }
}
