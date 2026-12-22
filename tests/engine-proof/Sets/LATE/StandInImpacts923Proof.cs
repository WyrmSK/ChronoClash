using System;
using System.Collections.Generic;
using System.Linq;
using SabberStoneCore.Enums;
using SabberStoneCore.Kettle;
using SabberStoneCore.Model;
using SabberStoneCore.Model.Entities;
using SabberStoneCore.Presentation;
using SabberStoneCore.Tasks.PlayerTasks;
using static Core2026Proof;

// remix 9.23: stats and healing from a card the client has nothing to show for.
internal static partial class Remix2019Proof
{
    [GroupProof("remix-923-stand-in-buffs")]
    private static void StandInBuffs923()
    {
        try
        {
            // Mark of Ursol: the client has nothing at all for it.
            var t = Table923("EDR_252", "");
            var one = Put902(t.Foe, "CS2_186"); Cast923(t, "EDR_252", one);
            Check(one.AttackDamage == 1 && one.Health == 1 && Seen923(t.Game) == "ReuseFX_DebuffImpact_Generic_Small_Super/1" && Shown923(t.Game)[0].Targets[0] == one.Id,
                "stats set by a card with nothing to show land on the minion as a weakening when it is left with less: " + Seen923(t.Game));
            Balanced923(t.Game);
            t = Table923("EDR_252", "");
            Cast923(t, "EDR_252", Put902(t.Me, "CS2_231"));
            Check(Seen923(t.Game) == "ReuseFX_Generic_BuffImpact_LevelUp_Gold_Super/1", "and as a gain when it is left with more: " + Seen923(t.Game));
            t = Table923("CS2_009", "");
            Cast923(t, "CS2_009", Put902(t.Me, "CS2_231"));
            Check(Seen923(t.Game) == "ReuseFX_BuffImpact_Nature_Small_Super/1", "by its school when it has one: " + Seen923(t.Game));
            t = Table923("EDR_252", "Own_Cast_FX");
            Cast923(t, "EDR_252", Put902(t.Foe, "CS2_186"));
            Check(Seen923(t.Game) == "", "a card whose effect the client starts by itself gets nothing more: " + Seen923(t.Game));
            t = Table923("CS2_122", "");
            Cast923(t, "EDR_252", Put902(t.Foe, "CS2_186"));
            Check(Seen923(t.Game) == "", "nor one the client does not answer for: " + Seen923(t.Game));
            t = Table923("CS2_222", "");
            Put902(t.Me, "CS2_182"); Cast923(t, "CS2_222");
            Check(Seen923(t.Game) == "", "an aura is not a change to show: " + Seen923(t.Game));
            t = Table923("BAR_309", "");
            t.Me.Hero.Damage = 10; Cast923(t, "BAR_309");
            Check(Seen923(t.Game) == "ReuseFX_Holy_BuffImpact_Heal_Small_Super/1", "its healing shows too: " + Seen923(t.Game));
            Balanced923(t.Game);
            t = Table923("BT_175", "");
            Cast923(t, "BT_175");
            Check(Seen923(t.Game) == "ReuseFX_Generic_BuffImpact_LevelUp_Gold_Super/1" && Shown923(t.Game)[0].Targets[0] == t.Me.Hero.Id,
                "and the Attack it gives its hero: " + Seen923(t.Game));
            // Every minion an effect raises takes it at once.
            t = Table923("CS2_046", "");
            var mine = new[] { Put902(t.Me, "CS2_182"), Put902(t.Me, "CS2_182"), Put902(t.Me, "CS2_182") }; Cast923(t, "CS2_046");
            Check(Shown923(t.Game).Count == 1 && Shown923(t.Game)[0].Targets.OrderBy(id => id).SequenceEqual(mine.Select(minion => minion.Id).OrderBy(id => id)),
                "a whole side is raised at once: " + Seen923(t.Game));
            Balanced923(t.Game);
        }
        finally { AuthoredSubSpells.Client = null; }
        Console.WriteLine("remix 9.23: stats from a card with nothing to show land with an impact");
    }
}
