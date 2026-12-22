using System;
using System.Collections.Generic;
using System.Linq;
using PegasusGame;
using SabberStoneCore.Actions;
using SabberStoneCore.Enums;
using SabberStoneCore.Model;
using SabberStoneCore.Model.Entities;
using SabberStoneCore.Tasks.PlayerTasks;
using EngineEntity = SabberStoneCore.Model.Entities.Entity;

internal static partial class Program
{
    // remix 8.22: a run's High Priestess Jeklik with last-gift drew from an empty deck, died, and the next Fatigue stalled the
    // match on a client NullReferenceException (FatigueSpellController.DoFinishFatigue, current "FATIGUE:TRL_252"). The Fatigue
    // block always named the hero; what broke it was the Deathrattle before. Its TRIGGER block selected effect slot 0, Jeklik's
    // own discard spell, which loads the discarded card onto its targets: the healed hero became a hidden Jeklik in the
    // client, and the Fatigue spell then had no actor. An effect only an affix gives selects no slot of the card's (-1).
    // The fight is the live one: the deck, affixes, hero and opponent of the report.
    [GroupProof("fatigue-source", ProofKind.Native)]
    private static void FatigueSourceHistory()
    {
        string[] deck = { "AT_022", "AT_025", "BE_085", "CORE_EX1_310", "DAL_185", "EDR_491", "EX1_181", "TIME_008", "TRL_252", "TSC_962" };
        string[][] affixes = { new[] { "fortified" }, new[] { "fortified" }, new[] { "fortified" }, new[] { "last-gift" }, new[] { "rush" },
            new[] { "reinforced" }, new[] { "refund" }, new[] { "last-gift" }, new[] { "last-gift" }, new[] { "reinforced" } };
        var encounter = new EncounterSpec {
            PlayerHero = "HERO_07", PlayerDeck = deck, PlayerStartingHealth = 20,
            PlayerCopyAffixes = affixes, PlayerCopyTiers = deck.Select(_ => "common").ToArray(),
            NpcHero = "LOOTA_BOSS_18h", NpcDeck = GiantRatDeck.Split(','), NpcName = "Giant Rat", NpcCoin = false,
            FirstPlayer = 1, MissionId = 2663, PlayerLoadout = new[] { "PVPDR_SCH_Passive17" },
        };
        var capture = new Capture();
        double now = 0;
        var match = new NativeMatch(capture.Send, "mage", "warrior", 4242) {
            Encounter = encounter, NpcClock = () => now += 0.1, NativeNpcIdle = () => true,
            NativeNpcUserUI = _ => true, BotTrace = _ => { },
        };
        match.Start();
        match.SendChoices(capture.Last<EntityChoices>(17).Id, new List<int>());
        var game = match.Game;
        var owner = game.Player1;
        var hero = owner.Hero;
        string heroCard = hero.Card.Id;
        var jeklik = owner.DeckZone.Concat(owner.HandZone).First(c => c.Card.Id == "TRL_252");
        Check(RunAffixes.HeldBy(jeklik.Card).Contains("last-gift"), "fatigue source: Jeklik carries last-gift");
        // Jeklik is the last card of the deck: drawn, played, killed with the hero damaged; the next draw is Fatigue.
        foreach (var old in owner.DeckZone.ToArray()) if (old != jeklik) owner.SetasideZone.Add(owner.DeckZone.Remove(old));
        if (jeklik.Zone == owner.HandZone) owner.DeckZone.Add(owner.HandZone.Remove(jeklik));
        owner.BaseMana = 10; owner.UsedMana = 0; hero.Damage = 8;
        FlushFieldHistory(match);
        int cursor = capture.Packets.Count;
        Generic.Draw(owner);
        FlushFieldHistory(match);
        InvokeProcess(match, owner.Options().First(t => t.PlayerTaskType == PlayerTaskType.PLAY_CARD && t.Source?.Id == jeklik.Id));
        FlushFieldHistory(match);
        var rat = EngineEntity.FromCard(game.Player2, Cards.FromId("CS2_120"), zone: game.Player2.BoardZone);
        var fireball = EngineEntity.FromCard(game.Player2, Cards.FromId("CS2_029"), zone: game.Player2.HandZone);
        FlushFieldHistory(match);
        InvokeProcess(match, EndTurnTask.Any(owner));
        FlushFieldHistory(match);
        game.Player2.BaseMana = 10; game.Player2.UsedMana = 0;
        InvokeProcess(match, MinionAttackTask.Any(game.Player2, rat, (ICharacter)jeklik));
        FlushFieldHistory(match);
        InvokeProcess(match, PlayCardTask.SpellTarget(game.Player2, fireball, (ICharacter)jeklik));
        FlushFieldHistory(match);
        Check(jeklik.Zone == owner.GraveyardZone, "fatigue source: Jeklik died");
        InvokeProcess(match, EndTurnTask.Any(game.Player2));
        FlushFieldHistory(match);
        var rows = History(capture, cursor);
        string dump = Environment.NewLine + string.Join(Environment.NewLine, rows.Select((e, i) => i + " " + DescribeFatigueRow(e)));

        Check(hero[GameTag.FATIGUE] == 1, "fatigue source: the hero took Fatigue 1" + dump);
        // Jeklik's blocks: Lifesteal and the last-gift Deathrattle, neither of them an effect of her card's own.
        var triggers = rows.Where(e => e.HasPowerStart && e.PowerStart.Type == HistoryBlock.Type.TRIGGER && e.PowerStart.Source == jeklik.Id).ToArray();
        Check(triggers.Any(e => e.PowerStart.TriggerKeyword == (int)GameTag.DEATHRATTLE), "fatigue source: Jeklik's Deathrattle block is sent" + dump);
        Check(triggers.All(e => e.PowerStart.EffectIndex == -1 && string.IsNullOrEmpty(e.PowerStart.EffectCardId)),
            "fatigue source: Jeklik's affix blocks select no effect of her card (her discard spell rewrites its targets)" + dump);
        // The hero keeps its card in everything sent, and the Fatigue block names it.
        Check(!rows.Any(e => SnapshotEntity(e) == hero.Id && SnapshotName(e) != heroCard), "fatigue source: the hero is never sent as another card" + dump);
        var fatigue = rows.Where(e => e.HasPowerStart && e.PowerStart.Type == HistoryBlock.Type.FATIGUE).ToArray();
        Check(fatigue.Length == 1 && fatigue[0].PowerStart.Source == hero.Id, "fatigue source: one Fatigue block, from the hero" + dump);
        Check(rows.Any(e => e.HasTagChange && e.TagChange.Entity == hero.Id && e.TagChange.Tag == (int)GameTag.FATIGUE && e.TagChange.Value == 1),
            "fatigue source: the hero's FATIGUE tag is sent" + dump);
        var faults = NativeAdmission.ValidatePackets(capture.HistorySnapshots().Select(p => (IReadOnlyList<PowerHistoryData>)p.List));
        Check(faults.Count == 0, "fatigue source: native admission: " + string.Join("; ", faults));
        Console.WriteLine("PASS fatigue source: last-gift Jeklik dies selecting no effect of hers, the hero stays the hero and the Fatigue block is its own");
    }

    private static string DescribeFatigueRow(PowerHistoryData e) =>
        e.HasPowerStart ? $"BLOCK_START {e.PowerStart.Type} source={e.PowerStart.Source} target={e.PowerStart.Target} effect={e.PowerStart.EffectCardId}/{e.PowerStart.EffectIndex} keyword={e.PowerStart.TriggerKeyword}"
        : e.HasPowerEnd ? "BLOCK_END"
        : e.HasSubSpellStart ? $"SUB_SPELL_START source={e.SubSpellStart.SourceEntityId} targets={string.Join(",", e.SubSpellStart.TargetEntityIds)}"
        : e.HasSubSpellEnd ? "SUB_SPELL_END"
        : e.HasMetaData ? $"META_DATA {e.MetaData.Type} data={e.MetaData.Data} info={string.Join(",", e.MetaData.Info)}"
        : e.HasTagChange ? $"TAG_CHANGE {e.TagChange.Entity} {(GameTag)e.TagChange.Tag}={e.TagChange.Value}"
        : e.HasFullEntity || e.HasShowEntity || e.HasChangeEntity
            ? $"{(e.HasShowEntity ? "SHOW_ENTITY" : e.HasFullEntity ? "FULL_ENTITY" : "CHANGE_ENTITY")} {SnapshotEntity(e)} {SnapshotName(e)}"
        : e.HasHideEntity ? $"HIDE_ENTITY {e.HideEntity.Entity}" : "OTHER";
}
