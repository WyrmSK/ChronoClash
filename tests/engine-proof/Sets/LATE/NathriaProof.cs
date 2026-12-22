using System;
using System.Linq;
using SabberStoneCore.Enums;
using SabberStoneCore.Model;
using SabberStoneCore.Model.Entities;
using static Core2026Proof;

internal static partial class Remix2019Proof
{
    private static void Nathria()
    {
        var deck = Enumerable.Repeat(Raptor, 12).ToArray();
        var g = New(deck: deck); var p = g.Player1;
        var held = Add(p, "REV_013");
        for (int i = 0; i < 5; i++) Die(g, Mine(g, Raptor));
        Check(held.Card.Id == "REV_013t", "Infuse changes the card " + held.Card.Id);

        g = New(deck: deck); p = g.Player1;
        var sire = Add(p, "REV_906");
        for (int i = 0; i < 4; i++) Die(g, Mine(g, Raptor));
        Check(sire.Card.Id == "REV_906t" && sire[GameTag.TAG_SCRIPT_DATA_ENT_1] == 4,
            "Endless Infuse " + sire.Card.Id + " " + sire[GameTag.TAG_SCRIPT_DATA_ENT_1]);
        int health = g.Player2.Hero.Health;
        p.UsedMana = 0;
        g.Process(SabberStoneCore.Tasks.PlayerTasks.PlayCardTask.Any(p, sire));
        Check(health - g.Player2.Hero.Health == 7, "Denathrius deals " + (health - g.Player2.Hero.Health));

        g = New(deck: deck); p = g.Player1;
        Play(g, p, "REV_360");
        Check(p.BoardZone.Any(m => m.IsDormant), "Wildseed sleeps");

        // Every other card resolves without failing on an ordinary board.
        foreach (var id in ("REV_307 REV_313 REV_314 REV_318 REV_319 REV_336 REV_336t4 REV_365 MAW_024 MAW_025a MAW_025b REV_350 " +
            "REV_350t2 REV_356 REV_362 REV_363 REV_364 REV_369 MAW_009 MAW_010 MAW_011 REV_505 REV_513 REV_516 REV_601 REV_601t " +
            "REV_602 REV_840 MAW_013 MAW_101 REV_842 REV_947 REV_948 REV_950 REV_952 REV_958 REV_958t REV_961 REV_983 MAW_015 " +
            "MAW_016 MAW_017 REV_247 REV_248 REV_249 REV_250 REV_252 REV_252t REV_253 REV_290 MAW_021 MAW_022 REV_750 REV_825 " +
            "REV_826 REV_827 REV_938 REV_939 REV_940 REV_959 MAW_019 MAW_020 REV_517 REV_838 REV_917 REV_920 REV_920t REV_921 " +
            "REV_923 REV_924 REV_935 REV_935t REV_936 MAW_003 MAW_003t MAW_005 MAW_030 REV_239 REV_244 REV_244t REV_245 REV_371 " +
            "REV_372 REV_374 REV_835 REV_835t MAW_000 MAW_001 MAW_002 REV_332 REV_334 REV_930 REV_933 REV_933t REV_934 MAW_027 " +
            "MAW_028 MAW_029 REV_012 REV_013 REV_013t REV_014 REV_015 REV_016 REV_017 REV_017t REV_019 REV_019t REV_020 REV_338 " +
            "REV_351 REV_370 REV_375 REV_378 REV_837 REV_839 REV_841 REV_900 REV_906 REV_916 REV_945 REV_956 MAW_033 MAW_033t " +
            "MAW_004 MAW_034").Split(' '))
        {
            try
            {
                var game = New(deck: deck); var me = game.Player1;
                var mine = Mine(game, Raptor);
                var theirs = Theirs(game, Yeti);
                var card = Add(me, id);
                ICharacter aim = null;
                if (card.Card.RequiresTarget || card.Card.RequiresTargetIfAvailable)
                    aim = card.ValidPlayTargets.FirstOrDefault(t => t == theirs) ?? card.ValidPlayTargets.FirstOrDefault();
                me.UsedMana = 0;
                game.Process(SabberStoneCore.Tasks.PlayerTasks.PlayCardTask.Any(me, card, aim));
                while (me.Choice != null) Answer(game);
                game.DeathProcessingAndAuraUpdate();
                if (card.Card.Type == CardType.LOCATION && card.Zone?.Type == Zone.PLAY)
                {
                    var place = (BoardObject)card;
                    place.IsExhausted = false;
                    place[GameTag.EXHAUSTED] = 0;
                    place[GameTag.LOCATION_ACTION_COOLDOWN] = 0;
                    var used = SabberStoneCore.Actions.LocationRules.Activate(me, card, mine.Zone?.Type == Zone.PLAY ? mine : null)
                        || SabberStoneCore.Actions.LocationRules.Activate(me, card);
                    Check(used, "location does not activate");
                    while (me.Choice != null) Answer(game);
                    game.DeathProcessingAndAuraUpdate();
                }
                if (!mine.ToBeDestroyed && mine.Zone?.Type == Zone.PLAY) Die(game, mine);
                if (card is Minion body && body.Zone?.Type == Zone.PLAY && !body.IsDormant) Die(game, body);
                Pass(game);
            }
            catch (Exception e) { throw new Exception("card " + id + ": " + e.Message, e); }
        }
    }
}
