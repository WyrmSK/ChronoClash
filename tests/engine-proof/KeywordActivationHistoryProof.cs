using SabberStoneCore.Actions;
using SabberStoneCore.Enums;
using SabberStoneCore.Kettle;
using SabberStoneCore.Model;
using SabberStoneCore.Model.Entities;
using SabberStoneCore.Tasks.PlayerTasks;

// remix 8.33: keyword activations are headed with their keyword, which the client needs to play the keyword's burst
// (TriggerSpellController.GetActorTriggerSpellType; PowerProcessor also folds OVERKILL and HONORABLE_KILL TRIGGER blocks into
// the attack's history entry). Overkill and Honorable Kill run as TRIGGER blocks headed OVERKILL / HONORABLE_KILL
// (Character.TakeDamage); the transport heads Spellburst, Frenzy, Corrupt and Infuse (plugin/TriggerPresentationRules.cs).
internal static class KeywordActivationHistoryProof
{
    private static void Check(bool condition, string message)
    {
        if (!condition) throw new Exception("keyword activation history: " + message);
    }

    internal static void Run()
    {
        foreach (bool history in new[] { false, true })
        {
            var game = HeroDivineShieldProof.NewGame(history);
            var direhorn = HeroDivineShieldProof.Summon(game, "TRL_232"); // Ironhide Direhorn: Overkill, summon a 5/5
            direhorn.IsExhausted = false;
            var victim = (Minion)Entity.FromCard(game.Player2, Cards.FromId("CS2_231"));
            Generic.SummonBlock(game, victim, -1, null);
            game.DeathProcessingAndAuraUpdate();
            int before = history ? game.PowerHistory.Full.Count : 0;
            Check(game.Process(MinionAttackTask.Any(game.Player1, direhorn, victim)), "Direhorn attack accepted");
            Check(game.Player1.BoardZone.Count(m => m.Card.Id == "TRL_232t") == 1, "Overkill summons one Runt (gameplay unchanged)");
            if (!history) continue;
            var blocks = game.PowerHistory.Full.Skip(before).OfType<PowerHistoryBlockStart>().Where(b => b.Source == direhorn.Id).ToArray();
            var overkill = blocks.Where(b => b.TriggerKeyword == (int)GameTag.OVERKILL).ToArray();
            Check(overkill.Length == 1 && overkill[0].BlockType == BlockType.TRIGGER, "the Overkill runs as one TRIGGER headed OVERKILL");
            Check(blocks.All(b => b.BlockType != BlockType.POWER), "no keywordless POWER block stands in for the Overkill");
        }
        Console.WriteLine("PASS keyword activation history: Overkill is a TRIGGER headed OVERKILL, gameplay unchanged, history on/off");
    }
}
