using System;
using System.Linq;
using SabberStoneCore.Enums;
using SabberStoneCore.Model;
using SabberStoneCore.Model.Entities;
using static Core2026Proof;

internal static partial class Remix2019Proof
{
    private static void Badlands()
    {
        var deck = Enumerable.Repeat(Raptor, 12).ToArray();
        var g = New(deck: deck); var p = g.Player1;
        int before = p.HandZone.Count;
        for (int i = 0; i < 4; i++) { p.UsedMana = 0; Play(g, p, "WW_001"); while (p.Choice != null) Answer(g); }
        Check(p.HandZone.Count == before + 4, "Kobold Miner excavates a treasure each time");

        // Every other card resolves without failing on an ordinary board.
        foreach (var id in ("WW_001t2 WW_001t18 WW_001t3 WW_001t5 WW_001t7 WW_001t8 WW_001t9 WW_001t11 WW_001t12 WW_001t14 " +
            "WW_001t16 WW_001t23 WW_001t25 WW_001t27 DEEP_999t4 DEEP_999t5 WW_816 WW_818 WW_821t1 WW_821t2 WW_822 WW_823 " +
            "WW_825 WW_806 WW_807 WW_808 WW_809 WW_811 WW_812 WW_813 WW_814 WW_815 WW_009 WW_377 WW_422 WW_424 WW_426 WW_427 " +
            "WW_430 WW_432 WW_051 WW_335 WW_336 WW_341 WW_342 WW_345 WW_365 WW_366 WW_052 WW_052t2 WW_393 WW_393t WW_395 " +
            "WW_395t WW_053 WW_381 WW_384 WW_387 WW_392 WW_394 WW_600 WW_006 WW_363 WW_410 WW_412 WW_413 WW_415 WW_416 WW_417 " +
            "WW_024 WW_026 WW_027 WW_080 WW_090 WW_325 WW_326 WW_382 WW_042 WW_092 WW_378 WW_436 WW_437 WW_442 WW_334 WW_346 " +
            "WW_347 WW_349 WW_380 WW_002 WW_025 WW_300 WW_331 WW_331t WW_332 WW_333 WW_351 WW_360 WW_383 WW_391 WW_397 WW_398 " +
            "WW_399 WW_423 WW_428 WW_431 WW_433 WW_901 WW_906 WW_435 WW_440 WW_827 WW_900 DEEP_029 DEEP_003 DEEP_005 DEEP_000 " +
            "DEEP_004 DEEP_034 DEEP_035 DEEP_036 DEEP_037 DEEP_007 DEEP_018 DEEP_033 DEEP_021 DEEP_023 DEEP_025 DEEP_026 " +
            "DEEP_014 DEEP_022 DEEP_008 DEEP_009 DEEP_030 DEEP_031 DEEP_032 DEEP_010 DEEP_011").Split(' '))
        {
            try
            {
                var game = New(deck: deck); var me = game.Player1;
                var ally = Mine(game, Raptor);
                var theirs = Theirs(game, Yeti);
                Theirs(game, Raptor);
                var card = Add(me, id);
                ICharacter aim = null;
                if (card.Card.RequiresTarget || card.Card.RequiresTargetIfAvailable)
                    aim = card.ValidPlayTargets.FirstOrDefault(t => t == theirs) ?? card.ValidPlayTargets.FirstOrDefault();
                me.UsedMana = 0;
                game.Process(SabberStoneCore.Tasks.PlayerTasks.PlayCardTask.Any(me, card, aim));
                while (me.Choice != null) Answer(game);
                game.DeathProcessingAndAuraUpdate();
                if (!ally.ToBeDestroyed && ally.Zone?.Type == Zone.PLAY) Die(game, ally);
                if (card is Minion body && body.Zone?.Type == Zone.PLAY) Die(game, body);
                Pass(game);
                Pass(game);
            }
            catch (Exception e) { throw new Exception("card " + id + ": " + e.Message, e); }
        }
    }
}
