using System;
using System.Linq;
using SabberStoneCore.Enums;
using SabberStoneCore.Model;
using SabberStoneCore.Model.Entities;
using static Core2026Proof;

internal static partial class Remix2019Proof
{
    private static void Festival()
    {
        var deck = Enumerable.Repeat(Raptor, 12).ToArray();
        var g = New(deck: deck); var p = g.Player1;
        var mine = Mine(g, Yeti);
        p.UsedMana = 0;
        Play(g, p, "ETC_305", mine);
        Check(mine.Zone?.Type == Zone.GRAVEYARD, "Shadow Chord destroys a minion with no Attack");

        // Every other card resolves without failing on an ordinary board.
        foreach (var id in ("ETC_376 ETC_384 ETC_028 ETC_208 ETC_831 ETC_833 ETC_836 ETC_838 ETC_840 ETC_029 ETC_205 ETC_206 " +
            "ETC_521 ETC_528 ETC_532 ETC_534 ETC_535 ETC_536 ETC_317 ETC_318 ETC_320 ETC_321 ETC_324 ETC_328 ETC_329 ETC_330 " +
            "ETC_337 ETC_506 ETC_305 ETC_312 ETC_314 ETC_316 ETC_332 ETC_335 ETC_338 ETC_449 ETC_072 ETC_073 ETC_074 ETC_075 " +
            "ETC_076 ETC_077 ETC_078 ETC_079 ETC_717 ETC_356 ETC_357 ETC_358 ETC_359 ETC_362 ETC_367 ETC_369 ETC_370 ETC_371 " +
            "ETC_034 ETC_068 ETC_069 ETC_070 ETC_071 ETC_081 ETC_082 ETC_083 ETC_084 ETC_035 ETC_121 ETC_355 ETC_363 ETC_364 " +
            "ETC_365 ETC_372 ETC_408 ETC_417 ETC_086 ETC_089 ETC_101 ETC_102 ETC_103 ETC_104 ETC_105 ETC_106 ETC_110 ETC_111 " +
            "ETC_325 ETC_326 ETC_336 ETC_350 ETC_418 ETC_419 ETC_420 ETC_425 ETC_540 ETC_541 ETC_542 ETC_543 ETC_742 JAM_026a JAM_026b JAM_003 " +
            "JAM_001 JAM_002 JAM_034 JAM_035 JAM_036 JAM_009 JAM_022 JAM_023 JAM_025 JAM_027a JAM_027b JAM_019 JAM_011 JAM_030 " +
            "JAM_031 JAM_032 JAM_013 JAM_014 JAM_017").Split(' '))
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
                if (!ally.ToBeDestroyed && ally.Zone?.Type == Zone.PLAY) Die(game, ally);
                if (card is Minion body && body.Zone?.Type == Zone.PLAY) Die(game, body);
                Pass(game);
            }
            catch (Exception e) { throw new Exception("card " + id + ": " + e.Message, e); }
        }
    }
}
