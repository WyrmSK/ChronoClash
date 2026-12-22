using System.Collections.Generic;
using System.Linq;
using SabberStoneCore.Actions;
using SabberStoneCore.CardSets.Client;
using SabberStoneCore.CardSets.Client.Sets;
using SabberStoneCore.Config;
using SabberStoneCore.Enums;
using SabberStoneCore.Model;
using SabberStoneCore.Model.Entities;
using SabberStoneCore.Tasks.PlayerTasks;
using SabberStoneCore.Tasks.SimpleTasks;
using static Core2026Proof;

// 8.52 gameplay fixes, each checked on every card that failed the same way.
internal static class Remix852Proof
{
    private const string Yeti = "CS2_182", Fireball = "CS2_029", Croc = "CS2_120";
    private static void Ok(bool value, string message) => Core2026Proof.Check(value, "852: " + message);

    private static Game Fight(CardClass mine = CardClass.MAGE, int discount = 0, string boss = null)
    {
        var config = new GameConfig {
            StartPlayer = 1, Player1HeroClass = mine, Player2HeroClass = CardClass.SHAMAN, Player1HeroPowerDiscount = discount,
            Player1Deck = Enumerable.Repeat(Cards.FromId(Yeti), 20).ToList(),
            Player2Deck = Enumerable.Repeat(Cards.FromId(Croc), 20).ToList(),
            Shuffle = false, SkipMulligan = true, History = true, RandomSeed = 11, SkipCoin = true };
        if (boss != null) config.Player2HeroCard = Cards.FromId(boss);
        var game = new Game(config);
        game.StartGame();
        foreach (var p in new[] { game.Player1, game.Player2 })
        {
            foreach (var card in p.HandZone.ToArray()) p.SetasideZone.Add(p.HandZone.Remove(card));
            p.BaseMana = 10;
        }
        return game;
    }

    // Cards put in the deck, under the fight's own.
    private static IPlayable Stored(Controller p, string id) => Entity.FromCard(p, Cards.FromId(id), zone: p.DeckZone);
    private static void OnlyDeck(Controller p, params string[] ids)
    {
        foreach (var card in p.DeckZone.ToArray()) p.SetasideZone.Add(p.DeckZone.Remove(card));
        foreach (string id in ids) Stored(p, id);
    }

    // The run's Hero Power discount is the player's: every power they get costs less, once, and never below (1).
    [GroupProof("remix-852-hero-power-discount")]
    internal static void HeroPowerDiscount()
    {
        Ok(Fight(discount: 5).Player1.Hero.HeroPower.Cost == 1, "a discount stops at (1)");
        var game = Fight(CardClass.WARLOCK, discount: 1); var p = game.Player1;
        Ok(p.Hero.HeroPower.Cost == 1 && game.Player2.Hero.HeroPower.Cost == 2, "the starting power costs (1), the boss's (2)");
        Play(game, p, "DRG_600");
        Ok(p.Hero.Card.Id == "DRG_600" && p.Hero.HeroPower.Card.Id == "DRG_238p3" && p.Hero.HeroPower.Cost == 1, "Galakrond's power costs (1), not "
            + p.Hero.HeroPower.Cost);
        game = Game.LoadSnapshot(game.SaveSnapshot()); p = game.Player1;
        Ok(p.Hero.HeroPower.Cost == 1, "and after a snapshot");
        p.BaseMana = 10; p.UsedMana = 0;
        Ok(game.Process(HeroPowerTask.Any(p)) && p.UsedMana == 1, "it is paid at (1)");

        new ReplaceHeroPower(Cards.FromId("CS2_034")).Process(game, p, p.Hero, null);
        Ok(p.Hero.HeroPower.Card.Id == "CS2_034" && p.Hero.HeroPower.Cost == 1, "a replaced power costs (1)");
        var kept = p.Hero.HeroPower;
        BasicHeroPowerRules.SwapForTwoUses(p, p.Hero);
        Ok(p.Hero.HeroPower != kept && p.Hero.HeroPower.Cost == System.Math.Max(1, p.Hero.HeroPower.Card.Cost - 1), "a borrowed power has the discount");
        p.SetasideZone.Remove(kept); p.Hero.HeroPower = kept;
        Ok(kept.Cost == 1, "a power that comes back keeps its one discount");
        new ReplaceHeroPower(Cards.FromId("CS2_017")).Process(game, game.Player2, game.Player2.Hero, null);
        Ok(game.Player2.Hero.HeroPower.Cost == 2, "the boss never has it");
        var second = BasicHeroPowerRules.InstallSecondary(p, p.Hero, "CS2_083b");
        Ok(second != null && second.Cost == 1, "a second power costs (1) too");
        foreach (var tag in new[] { (GameTag)34713, (GameTag)34714 }) Ok(BossRules.IsInternalTag(tag), tag + " is never sent");
    }

    // Invoke upgrades Galakrond wherever the player has it: in the hand and in the deck, for the five classes.
    [GroupProof("remix-852-galakrond-deck")]
    internal static void GalakrondInDeck()
    {
        foreach (var (cardClass, lord) in new[] { (CardClass.WARLOCK, "DRG_600"), (CardClass.ROGUE, "DRG_610"), (CardClass.SHAMAN, "DRG_620"),
            (CardClass.WARRIOR, "DRG_650"), (CardClass.PRIEST, "DRG_660") })
        {
            var game = Fight(cardClass); var p = game.Player1;
            OnlyDeck(p, lord);
            var held = Add(p, lord);
            void Invoke(int times)
            {
                for (int i = 0; i < times; i++)
                {
                    foreach (var minion in p.BoardZone.ToArray()) p.SetasideZone.Add(p.BoardZone.Remove(minion));
                    Play(game, p, "DRG_050");
                }
            }
            string InDeck() => p.DeckZone.Single(c => c.Card.Id.StartsWith(lord)).Card.Id;
            Invoke(1);
            Ok(InDeck() == lord, lord + ": one Invoke changes nothing");
            Invoke(1);
            Ok(InDeck() == lord + "t2" && p.HandZone.Any(c => c.Id == held.Id && c.Card.Id == lord + "t2"),
                lord + ": two Invokes upgrade the one in the deck and the one in hand (" + InDeck() + ")");
            game = Game.LoadSnapshot(game.SaveSnapshot()); p = game.Player1;
            Invoke(2);
            Ok(InDeck() == lord + "t3", lord + ": four Invokes, the last form (" + InDeck() + ")");
            var drawn = Generic.Draw(p);
            Ok(drawn?.Card.Id == lord + "t3" && drawn.Zone == p.HandZone, lord + ": drawn in its last form");
        }
    }

    // "Summon a random N-Cost minion" with a fixed N, and the number read from the dead minion (Hex Lord's Voodoo).
    [GroupProof("remix-852-summon-by-cost")]
    internal static void SummonByCost()
    {
        var game = Fight(CardClass.ROGUE); var p = game.Player1;
        for (int i = 0; i < 3; i++) Play(game, p, "DAL_613");
        var made = p.BoardZone.Where(m => m.Card.Id != "DAL_613").ToArray();
        Ok(made.Length == 3 && made.All(m => m.Card.Cost == 2), "Faceless Lackey summons a 2-Cost minion ("
            + string.Join(",", made.Select(m => m.Card.Id + ":" + m.Card.Cost)) + ")");

        game = Fight(CardClass.SHAMAN); p = game.Player1;
        var yeti = Summon(p, Yeti);
        Generic.AddEnchantmentBlock(game, Cards.FromId("TRL_082e"), p.Hero, yeti);
        Kill(game, yeti);
        Ok(p.BoardZone.Count == 1 && p.BoardZone[0].Card.Cost == 5, "Big Bad Voodoo: a minion that costs (1) more ("
            + string.Join(",", p.BoardZone.Select(m => m.Card.Id + ":" + m.Card.Cost)) + ")");
    }

    // A Titan uses one ability a turn, instead of attacking.
    [GroupProof("remix-852-titan-turn")]
    internal static void TitanTurn()
    {
        foreach (string id in new[] { "TTN_075", "TTN_092", "TTN_415", "TTN_429", "TTN_721", "TTN_800", "TTN_858", "TTN_903", "TTN_960", "YOG_516" })
        {
            var game = Fight(); var p = game.Player1;
            var titan = Summon(p, id);
            Summon(game.Player2, Yeti);
            Ok(game.Process(new ActivateOldGodTask(p, titan)), id + ": an ability on the turn it arrives");
            for (int guard = 0; guard < 10 && game.GetPendingDecisions().FirstOrDefault(d => d.Kind != SabberStoneCore.Model.Decisions.DecisionKind.Options) is { } pending; guard++)
                Ok(game.TryAnswer(new SabberStoneCore.Model.Decisions.DecisionAnswer(pending.Id, pending.ControllerId,
                    new[] { pending.Options[0].OptionId }), out var error), id + ": " + error);
            if (titan.Zone?.Type != Zone.PLAY || game.State != State.RUNNING) continue;
            Ok(!OldGodRules.CanActivate(p, titan) && !game.Process(new ActivateOldGodTask(p, titan)) && !titan.CanAttack,
                id + ": neither a second ability nor an attack this turn");
            End(game); End(game);
            Ok(game.State != State.RUNNING || titan.Zone?.Type != Zone.PLAY || OldGodRules.CanActivate(p, titan), id + ": the next one on the next turn");
        }
    }

    // "Draw a <type>": only that type, with cards of the other types that fit the numbers above it in the deck.
    [GroupProof("remix-852-draw-by-type")]
    internal static void DrawByType()
    {
        // Storm Chaser: a spell that costs (5) or more.
        var game = Fight(CardClass.SHAMAN); var p = game.Player1;
        OnlyDeck(p, "CS2_200", "CS2_200", "CS2_032", "CS2_200", "CS2_200");
        Play(game, p, "BOT_291");
        Ok(p.HandZone.Count == 1 && p.HandZone[0].Card.Id == "CS2_032", "Storm Chaser draws the spell (" + Hand(p) + ")");
        Play(game, p, "BOT_291");
        Ok(p.HandZone.Count == 1, "and nothing once no spell is left");

        // Crystology: two 1-Attack minions, never a 1-Attack weapon.
        game = Fight(CardClass.PALADIN); p = game.Player1;
        OnlyDeck(p, "CS2_091", "CS2_091", "CS2_189", "CS2_091", "CS2_189", "CS2_091");
        Play(game, p, "BOT_909");
        Ok(p.HandZone.Count == 2 && p.HandZone.All(c => c.Card.Id == "CS2_189"), "Crystology draws two minions (" + Hand(p) + ")");

        // Juicy Psychmelon: a 7, 8, 9 and 10-Cost minion.
        game = Fight(CardClass.DRUID); p = game.Player1;
        var big = new[] { 7, 8, 9, 10 }.ToDictionary(n => n, n => Cards.All.First(c => c.Type == CardType.MINION && c.Collectible && c.Implemented
            && c.Cost == n && c.Power?.TopdeckTask == null).Id);
        var loud = new[] { 7, 8, 9, 10 }.Select(n => Cards.All.First(c => c.Type == CardType.SPELL && c.Collectible && c.Implemented && c.Cost == n
            && c.Power?.TopdeckTask == null).Id);
        OnlyDeck(p, loud.Concat(big.Values).Concat(loud).ToArray());
        Play(game, p, "BOT_404");
        Ok(p.HandZone.Count == 4 && p.HandZone.All(c => c is Minion), "Juicy Psychmelon draws four minions, the 10-Cost one too (" + Hand(p) + ")");
    }
    private static string Hand(Controller p) => string.Join(",", p.HandZone.Select(c => c.Card.Id));

    // An enchantment put on the opponent belongs to who put it there: its effect reads the opponent's side and turns.
    [GroupProof("remix-852-opponent-enchantments")]
    internal static void OpponentEnchantments()
    {
        // Frostbite's Honorable Kill: the opponent's next spell costs (2) more, not the caster's.
        var game = Fight(); var p = game.Player1; var foe = game.Player2;
        var mine = Add(p, Fireball); var theirs = Add(foe, Fireball); var theirMinion = Add(foe, Yeti);
        var prey = Summon(foe, "CS2_120");   // 2/3: exactly lethal
        Play(game, p, "AV_259", prey);
        Ok(mine.Cost == 4 && theirs.Cost == 6 && theirMinion.Cost == 4, "Frostbite: the opponent's spell costs (6), the caster's (4) ("
            + mine.Cost + ", " + theirs.Cost + ")");
        Play(game, p, "CS2_023");
        Ok(theirs.Cost == 6, "Frostbite: the caster's own spell does not spend it");
        End(game);
        Ok(theirs.Cost == 6, "Frostbite: it waits for the opponent's turn");
        game = Game.LoadSnapshot(game.SaveSnapshot()); p = game.Player1; foe = game.Player2;
        var spell = foe.HandZone.First(c => c.Card.Id == Fireball);
        PlayEntity(game, foe, spell, p.Hero);
        var next = Add(foe, Fireball);
        Ok(next.Cost == 4 && foe.AppliedEnchantments?.Any(e => e.Card.Id == "AV_259e") != true, "Frostbite: gone with the spell it taxed (" + next.Cost + ")");

        // "Your opponent's spells / minions cost more next turn": that turn only.
        foreach (var (id, held, cost, more) in new[] { ("JAM_034", Fireball, 4, 2), ("REV_378", Yeti, 4, 1) })
        {
            game = Fight(); p = game.Player1; foe = game.Player2;
            mine = Add(p, held); theirs = Add(foe, held);
            Play(game, p, id);
            End(game);
            Ok(mine.Cost == cost && theirs.Cost == cost + more, id + ": the opponent's cards cost more in their turn (" + mine.Cost + ", " + theirs.Cost + ")");
            End(game);
            Ok(mine.Cost == cost && theirs.Cost == cost, id + ": over when that turn ends (" + theirs.Cost + ")");
        }

        // VAC_524: both players' spells cost (5) until the end of the caster's next turn, so the opponent's for one turn.
        game = Fight(CardClass.PRIEST); p = game.Player1; foe = game.Player2;
        mine = Add(p, Fireball); theirs = Add(foe, Fireball);
        Play(game, p, "VAC_524");
        End(game);
        Ok(mine.Cost == 5 && theirs.Cost == 5, "VAC_524: both hands cost (5) (" + mine.Cost + ", " + theirs.Cost + ")");
        End(game);
        Ok(mine.Cost == 5, "VAC_524: the caster's next turn too");
        End(game);
        Ok(mine.Cost == 4 && theirs.Cost == 4, "VAC_524: over after it (" + mine.Cost + ", " + theirs.Cost + ")");

        // Dew Process: each player draws one more card at the start of their own turn.
        game = Fight(CardClass.DRUID); p = game.Player1; foe = game.Player2;
        Play(game, p, "MAW_024");
        int a = p.HandZone.Count, b = foe.HandZone.Count;
        End(game);
        Ok(p.HandZone.Count == a && foe.HandZone.Count == b + 2, "Dew Process: the opponent draws two in their turn");
        End(game);
        Ok(p.HandZone.Count == a + 2 && foe.HandZone.Count == b + 2, "Dew Process: the caster draws two in theirs");

        // Copycat: a copy of the opponent's next card, for who played Copycat.
        game = Fight(CardClass.ROGUE); p = game.Player1; foe = game.Player2;
        Play(game, p, "DED_514");
        Play(game, p, "CS2_189", foe.Hero);
        Ok(p.HandZone.Count == 0 && foe.HandZone.Count == 0, "Copycat: not for the caster's own cards");
        End(game);
        foreach (var card in foe.HandZone.ToArray()) foe.SetasideZone.Add(foe.HandZone.Remove(card));
        Play(game, foe, Croc); Play(game, foe, Yeti);
        Ok(Hand(p) == Croc && foe.HandZone.Count == 0, "Copycat: one copy of the opponent's next card (" + Hand(p) + " / " + Hand(foe) + ")");
    }

    // Elemental of Madness with nothing else around: the discovered card costs (0) this turn, its own Cost after it.
    [GroupProof("remix-852-madness-alone")]
    internal static void MadnessAlone()
    {
        var game = Fight(CardClass.WARLOCK); var p = game.Player1;
        Play(game, p, "BE_870");
        var pending = game.GetPendingDecisions().Single();
        Ok(game.TryAnswer(new SabberStoneCore.Model.Decisions.DecisionAnswer(pending.Id, pending.ControllerId, new[] { pending.Options[0].OptionId }), out _),
            "Madness answers");
        var chosen = p.HandZone.Single();
        Ok(chosen.Cost == 0 && chosen.Card.Cost > 0, "Elemental of Madness: the discovered card costs (0) (" + chosen.Card.Id + ", " + chosen.Cost + ")");
        End(game);
        Ok(chosen.Cost == chosen.Card.Cost, "and its own Cost after this turn");
    }

    // Big Bad Wolf's Trembling: enemy minions are 1/1 in the hand too, and stay 1/1 when played; the card is itself again after.
    [GroupProof("remix-852-trembling-hand")]
    internal static void TremblingHand()
    {
        var game = Fight(boss: "KARA_05_01h"); var p = game.Player1; var wolf = game.Player2;
        var yeti = (Minion)Add(p, Yeti); var own = (Minion)Add(wolf, Yeti); var spell = Add(p, Fireball);
        game.AuraUpdate();
        Ok(yeti.Cost == 1 && yeti.AttackDamage == 1 && yeti.Health == 1, "Trembling: a 1/1 that costs (1) in hand (" + yeti.AttackDamage + "/" + yeti.Health + ")");
        Ok(own.AttackDamage == 4 && own.Health == 5 && own.Cost == 4 && spell.Cost == 4, "Trembling: not his cards, not spells");
        game = Game.LoadSnapshot(game.SaveSnapshot()); p = game.Player1; wolf = game.Player2;
        yeti = (Minion)p.HandZone.Single(c => c.Card.Id == Yeti);
        Ok(yeti.AttackDamage == 1 && yeti.Health == 1, "Trembling: after a snapshot");
        PlayEntity(game, p, yeti);
        Ok(yeti.Zone == p.BoardZone && yeti.AttackDamage == 1 && yeti.Health == 1, "Trembling: played, still a 1/1 (" + yeti.AttackDamage + "/" + yeti.Health + ")");
        new ReturnHandTask(EntityType.TARGET).Process(game, p, p.Hero, yeti);
        game.DeathProcessingAndAuraUpdate();
        var back = (Minion)p.HandZone.Single(c => c.Card.Id == Yeti);
        Ok(back.AttackDamage == 1 && back.Health == 1 && back.Cost == 1, "Trembling: back in hand, a 1/1 again");
        wolf.Hero.HeroPower.OngoingEffect.Remove();
        game.DeathProcessingAndAuraUpdate();
        Ok(back.AttackDamage == 4 && back.Health == 5 && back.Cost == 4, "Trembling gone: the card is itself again (" + back.AttackDamage + "/" + back.Health + ", " + back.Cost + ")");
    }
}
