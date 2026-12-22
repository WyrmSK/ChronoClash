using System;
using System.IO;
using System.Linq;
using SabberStoneCore.Enums;
using SabberStoneCore.Model;
using SabberStoneCore.Model.Entities;
using static Core2026Proof;

internal static partial class Remix2019Proof
{
    // The cards the first passes left out: each one is played, killed and carried through a turn cycle.
    private static void Rest()
    {
        var deck = Enumerable.Repeat(Raptor, 12).ToArray();
        foreach (var id in ("YOD_014 YOD_026 YOD_036 YOD_043 YOP_034 AV_125 AV_139 AV_337 ONY_001 ONY_007 ONY_022 ONY_026 ONY_035 " +
            "BAR_310 BAR_551 BAR_744 BAR_878 DMF_067 DMF_520 DMF_528 DMF_532 ETC_088 ETC_099 ETC_349 JAM_021 " +
            "NX2_002 NX2_014 NX2_027 NX2_028 NX2_050 NX2_051 RLK_029 RLK_113 RLK_117 RLK_119 RLK_216 RLK_219 RLK_535 RLK_551 RLK_651 RLK_657 " +
            "RLK_658 RLK_814 RLK_824 RLK_831 RLK_833 RLK_845 RLK_900 RLK_914 RLK_915 RLK_916 RLK_957 REV_251 REV_308 REV_901 SW_047 SW_072 " +
            "TSC_069 TSC_085 TTN_907 TOY_386 TOY_896 WORK_032 WW_329 WW_344 WW_367 WW_434 WW_819 WW_820 WW_826 DEEP_006 YOP_025 SC_010 SC_008 SC_015 SC_783 SC_760 SC_762 SC_763 SC_023 GDB_134 GDB_321 GDB_443 GDB_451 GDB_479 GDB_128 " +
            "VAC_408 VAC_960 VAC_438 VAC_446 VAC_447 VAC_521 VAC_417 VAC_423 VAC_512 VAC_305 VAC_954 VAC_943 VAC_341 VAC_701 TOY_804 TOY_806 TOY_355 TOY_377 TOY_101 TOY_531 TOY_506 TOY_508 TOY_914 TOY_916 TOY_908 MIS_301 MIS_712 MIS_104 MIS_708 MIS_705 MIS_107 MIS_302 MIS_314 MIS_709 MIS_714 MIS_903 MIS_703 MIS_701 MIS_306 " +
            "GDB_852 GDB_857 GDB_883 GDB_844 GDB_301 GDB_305 GDB_137 GDB_139 GDB_721 GDB_726 GDB_728 GDB_442 GDB_454 GDB_457 GDB_460 GDB_464 GDB_467 GDB_881 GDB_864 GDB_125 GDB_126 GDB_227 GDB_228 GDB_231 GDB_233 GDB_132 GDB_310 GDB_311 GDB_320 GDB_322 GDB_330 GDB_331 GDB_463 GDB_722 GDB_723 GDB_862").Split(' ')) Smoke(id, deck);
    }

    private static void Smoke(string id, string[] deck)
    {
        try
        {
            var game = New(deck: deck); var me = game.Player1;
            var ally = Mine(game, Raptor);
            var theirs = Theirs(game, Yeti);
            var card = Add(me, id);
            ICharacter aim = null;
            if (card.Card.RequiresTarget || card.Card.RequiresTargetIfAvailable)
                aim = card.ValidPlayTargets.FirstOrDefault(t => t == theirs) ?? card.ValidPlayTargets.FirstOrDefault();
            me.UsedMana = 0;
            game.Process(SabberStoneCore.Tasks.PlayerTasks.PlayCardTask.Any(me, card, aim));
            while (me.Choice != null) Answer(game);
            game.DeathProcessingAndAuraUpdate();
            var spell = Add(me, "CS2_029");
            me.UsedMana = 0;
            game.Process(SabberStoneCore.Tasks.PlayerTasks.PlayCardTask.Any(me, spell, me.Opponent.Hero));
            game.DeathProcessingAndAuraUpdate();
            if (!ally.ToBeDestroyed && ally.Zone?.Type == Zone.PLAY) Die(game, ally);
            if (card is Minion body && body.Zone?.Type == Zone.PLAY) Die(game, body);
            Pass(game);
            Pass(game);
        }
        catch (Exception e) { throw new Exception("card " + id + ": " + e.Message, e); }
    }
}
