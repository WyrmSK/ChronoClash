using System;
using System.Linq;
using SabberStoneCore.Enums;
using SabberStoneCore.Model;
using SabberStoneCore.Tasks.PlayerTasks;
using EngineEntity = SabberStoneCore.Model.Entities.Entity;

// 12/12: two numbers the client printed stale. A remix card's live count (Commander Sivara's "(N left!)") reaches the client
// as TAG_SCRIPT_DATA_NUM_1 on the held card, and a PLAYER_TAG_THRESHOLD card's count as the player tag it names. A Hero Power
// bonus held as an aura on the hero (Wildfire) reaches it as the player's CURRENT_HEROPOWER_DAMAGE_BONUS (395), which the
// client's Entity.GetDamageBonus reads for the Hero Power's "$" amounts.
internal static partial class Program
{
    [GroupProof("remix-counters", ProofKind.Native)]
    private static void RemixCountersNativeProof()
    {
        var (match, capture) = AnimationMatch(); var p = match.Game.Player1;
        void PlayNew(string id)
        {
            p.UsedMana = 0;
            var source = EngineEntity.FromCard(p, Cards.FromId(id), zone: p.HandZone);
            FlushFieldHistory(match);
            InvokeProcess(match, p.Options().First(t => t.PlayerTaskType == PlayerTaskType.PLAY_CARD && t.Source?.Id == source.Id
                && (t.Target == null || t.Target == p.Opponent.Hero)));
            FlushFieldHistory(match);
        }

        // Commander Sivara in hand: each spell cast sends its count.
        var sivara = EngineEntity.FromCard(p, Cards.FromId("TSC_087"), zone: p.HandZone);
        var yogg = EngineEntity.FromCard(p, Cards.FromId("DMF_004"), zone: p.HandZone);
        FlushFieldHistory(match);
        int cursor = capture.Packets.Count;
        PlayNew("CS2_025");
        PlayNew("CS2_025");
        var data = History(capture, cursor);
        foreach (int count in new[] { 1, 2 })
            Check(data.Any(e => e.HasTagChange && e.TagChange.Entity == sivara.Id && e.TagChange.Tag == (int)GameTag.TAG_SCRIPT_DATA_NUM_1
                && e.TagChange.Value == count), "Commander Sivara's count reaches the client: " + count);
        // Yogg-Saron, Master of Fate: the player tag its threshold names (1780), and a nudge on the card that re-reads the text.
        int yoggTag = yogg.Card[GameTag.PLAYER_TAG_THRESHOLD_TAG_ID];
        Check(yoggTag > 0 && NativeManaTags(capture, p.Id).TryGetValue(yoggTag, out int spells) && spells == 2,
            "Yogg-Saron's player tag reaches the client");
        Check(data.Any(e => e.HasTagChange && e.TagChange.Entity == yogg.Id && e.TagChange.Tag == (int)GameTag.TAG_SCRIPT_DATA_NUM_1
            && e.TagChange.Value == 2), "Yogg-Saron's text is re-read");

        // Wildfire: the player's Hero Power bonus (395) goes 0 -> 1, a reset carries it, and Fireblast deals 2.
        Check(!NativeManaTags(capture, p.Id).TryGetValue((int)GameTag.CURRENT_HEROPOWER_DAMAGE_BONUS, out int before) || before == 0,
            "no Hero Power bonus before Wildfire");
        PlayNew("BAR_546");
        Check(NativeManaTags(capture, p.Id).TryGetValue((int)GameTag.CURRENT_HEROPOWER_DAMAGE_BONUS, out int bonus) && bonus == 1,
            "Wildfire: the client's Hero Power bonus tag (395) is 1");
        var reset = SabberStoneCore.Kettle.PowerHistoryBuilder.ResetGame(match.Game);
        Check(reset.CreateGame.Players.Single(v => v.PowerEntity.Id == p.Id).PowerEntity.Tags
            .TryGetValue(GameTag.CURRENT_HEROPOWER_DAMAGE_BONUS, out int saved) && saved == 1, "a reset carries the Hero Power bonus");
        int health = p.Opponent.Hero.Health;
        p.UsedMana = 0;
        InvokeProcess(match, p.Options().First(t => t.PlayerTaskType == PlayerTaskType.HERO_POWER && t.Target == p.Opponent.Hero));
        FlushFieldHistory(match);
        Check(p.Opponent.Hero.Health == health - 2, "Wildfire: Fireblast deals 2");
        capture.SerializeAll();
        Console.WriteLine("PASS native remix counters: held counts, player threshold, Hero Power bonus");
    }
}
