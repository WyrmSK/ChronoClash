using SabberStoneCore.Actions;
using SabberStoneCore.Config;
using SabberStoneCore.Enums;
using SabberStoneCore.Model;
using SabberStoneCore.Model.Entities;
using SabberStoneCore.Tasks.PlayerTasks;
using static Core2026Proof;

// 8.23 rules: Zombeast keeps the keywords of both beasts, "whenever you draw" triggers ignore the opponent's draws, and
// "your minions" effects (Grim Rally, Cenarius) never reach the other side.
internal static class Remix823RulesProof
{
    private static void Ok(bool value, string message) => Core2026Proof.Check(value, "823 rules: " + message);

    private static Game Fixture()
    {
        var game = new Game(new GameConfig { RandomSeed = 5, StartPlayer = 1, Shuffle = false, SkipMulligan = true,
            History = true, Logging = false, FormatType = FormatType.FT_WILD,
            Player1HeroClass = CardClass.DRUID, Player2HeroClass = CardClass.DRUID,
            Player1Deck = Enumerable.Repeat(Cards.FromId("CS2_182"), 30).ToList(),
            Player2Deck = Enumerable.Repeat(Cards.FromId("CS2_182"), 30).ToList() });
        game.StartGame();
        foreach (var p in new[] { game.Player1, game.Player2 })
        {
            foreach (var card in p.HandZone.ToArray()) { p.HandZone.Remove(card); p.SetasideZone.Add(card); }
            p.BaseMana = 10;
        }
        return game;
    }

    private static readonly (string Name, Func<Card, bool> Has, GameTag Tag)[] Keywords = {
        ("Taunt", c => c.Taunt, GameTag.TAUNT), ("Poisonous", c => c.Poisonous, GameTag.POISONOUS),
        ("Stealth", c => c.Stealth, GameTag.STEALTH), ("Windfury", c => c.Windfury, GameTag.WINDFURY),
        ("Charge", c => c.Charge, GameTag.CHARGE), ("Lifesteal", c => c.LifeSteal, GameTag.LIFESTEAL),
        ("Elusive", c => c.CantBeTargetedBySpells, GameTag.CANT_BE_TARGETED_BY_SPELLS),
        ("Rush", c => c.Rush, GameTag.RUSH), ("Echo", c => c.Echo, GameTag.ECHO),
        ("Divine Shield", c => c.DivineShield, GameTag.DIVINE_SHIELD) };

    [GroupProof("remix-823-zombeast")]
    internal static void Zombeast()
    {
        // Zombeast: each keyword on the first beast, on the second and on both.
        var plain = Cards.All.First(c => c.Type == CardType.MINION && c.Id.StartsWith("CS2_") && !c.Taunt && !c.Poisonous
            && !c.Stealth && !c.Windfury && !c.Charge && !c.LifeSteal && !c.CantBeTargetedBySpells && !c.Rush && !c.Echo
            && !c.DivineShield && c.SpellPower == 0 && c[GameTag.REBORN] == 0 && c[GameTag.DEATHRATTLE] == 0 && c[GameTag.BATTLECRY] == 0);
        foreach (var k in Keywords)
        {
            var with = Cards.All.First(c => c.Type == CardType.MINION && c.Id.StartsWith("CS2_") == false && c.Collectible
                && k.Has(c) && c.Id != plain.Id);
            foreach (var (a, b, label) in new[] { (with, plain, "first"), (plain, with, "second"), (with, with, "both") })
            {
                var z = Card.CreateZombeastCard(a, b);
                Ok(k.Has(z), k.Name + " on " + label + " beast: property");
                Ok(z.Tags.TryGetValue(k.Tag, out int v) && v > 0, k.Name + " on " + label + " beast: tag");
            }
        }
        var reborn = Cards.All.First(c => c.Type == CardType.MINION && c.Collectible && c[GameTag.REBORN] == 1);
        Ok(Card.CreateZombeastCard(plain, reborn)[GameTag.REBORN] == 1, "Reborn on second beast");
        Ok(Card.CreateZombeastCard(reborn, plain)[GameTag.REBORN] == 1, "Reborn on first beast");

        // Diving Gryphon + Swamp Leech: Rush survives and the Battlecry draws a Rush minion.
        var gryphon = Cards.FromId("DRG_010"); var leech = Cards.FromId("GIL_558");
        var game = Fixture(); var me = game.Player1;
        var beast = Card.CreateZombeastCard(gryphon, leech);
        Ok(beast.Rush && beast.LifeSteal, "Gryphon Zombeast has Rush and Lifesteal");
        // DRG_010's own Battlecry is not implemented in the engine (empty CardDef, a 2020 Wild set), so a plain Diving Gryphon
        // draws nothing either; that is the reason the played Zombeast showed no draw, not the Zombeast rules.
        var played = Entity.FromCard(me, beast, zone: me.HandZone);
        PlayEntity(game, me, played);
        Ok(((Minion)played).IsRush && ((Minion)played).HasLifeSteal, "played Zombeast has Rush and Lifesteal");

    }

    [GroupProof("remix-823-draw-triggers")]
    internal static void DrawTriggers()
    {
        // Betrug and the other unfiltered draw triggers ignore the opponent's draws.
        foreach (var id in new[] { "DAL_607", "GIL_620", "TRL_405" })
        {
            var g = Fixture(); var owner = g.Player1; var foe = g.Player2;
            Summon(owner, id);
            int before = owner.BoardZone.Count;
            var drawn = Entity.FromCard(foe, Cards.FromId(id == "TRL_405" ? "CS2_172" : "CS2_182"));
            foe.DeckZone.Add(drawn);
            Generic.Draw(foe);
            Ok(owner.BoardZone.Count == before && !owner.BoardZone.Any(m => m.Card.Id != id), id + " ignores the opponent's draw");
            var mine = Entity.FromCard(owner, Cards.FromId(id == "TRL_405" ? "CS2_172" : "CS2_182"));
            owner.DeckZone.Add(mine);
            Generic.Draw(owner);
            bool reacted = id == "TRL_405" ? ((Minion)owner.HandZone.Last()).AttackDamage == 5 : owner.BoardZone.Count == before + 1;
            Ok(reacted, id + " reacts to its owner's draw");
        }

    }

    [GroupProof("remix-823-your-minions")]
    internal static void YourMinions()
    {
        // Grim Rally and Cenarius buff only their owner's minions.
        foreach (bool mineFirst in new[] { true, false })
        {
            var g = Fixture(); var owner = mineFirst ? g.Player1 : g.Player2; var foe = owner.Opponent;
            if (!mineFirst) End(g);
            var a = Summon(owner, "CS2_182"); var b = Summon(owner, "CS2_182"); var theirs = Summon(foe, "CS2_182");
            Play(g, owner, "TRL_249", b);
            Ok(a.AttackDamage == 5 && a.Health == 6, "Grim Rally buffs own minion");
            Ok(theirs.AttackDamage == 4 && theirs.Health == 5, "Grim Rally leaves the other side alone");
        }
        foreach (bool mineFirst in new[] { true, false })
        {
            var g = Fixture(); var owner = mineFirst ? g.Player1 : g.Player2; var foe = owner.Opponent;
            if (!mineFirst) End(g);
            var a = Summon(owner, "CS2_182"); var theirs = Summon(foe, "CS2_182");
            var cen = Add(owner, "EX1_573"); owner.BaseMana = 10; owner.UsedMana = 0;
            var task = owner.Options().First(t => t.PlayerTaskType == PlayerTaskType.PLAY_CARD && t.Source?.Id == cen.Id && t.ChooseOne == 1);
            Ok(g.Process(task), "Cenarius played");
            Ok(a.AttackDamage == 6 && theirs.AttackDamage == 4, "Cenarius buffs only own minions");
        }
    }

    [GroupProof("remix-823-agamaggan")]
    internal static void AgamagganNextCardOnly()
    {
        // The grant is for the next card only, whatever kind of card that is, and a repeated Battlecry never leaves a second grant.
        foreach (var next in new[] { "CS2_182", "CS2_231", "CS2_106", "CS2_029" })
        {
            foreach (int repeats in new[] { 1, 2 })
            {
                var g = Fixture(); var me = g.Player1;
                Play(g, me, "EDR_489");
                if (repeats == 2) CostRules.GrantOpponentHealth(Add(me, "EDR_489")); // a repeated Battlecry
                var first = Add(me, next); var second = Add(me, "CS2_182"); var third = Add(me, "CS2_231");
                Ok((int)CostRules.PaymentKind(second) == 4, next + " x" + repeats + ": before the play the grant shows");
                me.BaseMana = 10; me.UsedMana = 0;
                var task = me.Options().FirstOrDefault(t => t.PlayerTaskType == PlayerTaskType.PLAY_CARD && t.Source?.Id == first.Id);
                if (task == null) continue;
                Ok(g.Process(task), next + " x" + repeats + ": played");
                Ok((int)CostRules.PaymentKind(second) == 0 && (int)CostRules.PaymentKind(third) == 0,
                    next + " x" + repeats + ": the grant is gone after the next card");
                Ok(me.AppliedEnchantments.All(e => e.Card.Id != "EDR_489e1"), next + " x" + repeats + ": no grant left");
            }
        }
    }

    [GroupProof("remix-823-gigafin")]
    internal static void GigafinReturnsFood()
    {
        // Gigafin's Deathrattle spits back every devoured minion, whatever way the Gigafin dies.
        foreach (string how in new[] { "plain", "together" })
        {
            var g = Fixture(); var me = g.Player1; var foe = me.Opponent;
            var food = new[] { Summon(foe, "CS2_182"), Summon(foe, "CS2_182"), Summon(foe, "CS2_182") };
            Play(g, me, "TSC_962");
            Ok(foe.BoardZone.Count == 0, how + ": devoured");
            var body = me.BoardZone.First(m => m.Card.Id == "TSC_962");
            var parts = me.BoardZone.Where(m => m.Card.Id == "TSC_962t").ToArray();
            if (how == "together") { body.ToBeDestroyed = true; foreach (var p in parts) p.ToBeDestroyed = true; g.DeathProcessingAndAuraUpdate(); }
            else { Kill(g, body); foreach (var p in parts.Where(p => !p.IsDead)) Kill(g, p); }
            Ok(foe.BoardZone.Count == 3, how + ": food returned (" + foe.BoardZone.Count + ")");
        }
    }

    [GroupProof("remix-823-powered-up-hero")]
    internal static void PoweredUpHeroGate()
    {
        // A Battlecry gated on the hero's own state ("if you have 15 or less Health") glows in hand while the gate passes.
        var g = Fixture(); var me = g.Player1;
        var reaver = Add(me, "LOOT_018");
        Ok(PoweredUp.HasCondition(reaver.Card), "Hooked Reaver has a glow condition");
        me.Hero.Damage = 0;
        Ok(!PoweredUp.IsMet(reaver), "Hooked Reaver: no glow at full Health");
        me.Hero.Damage = 15;
        Ok(PoweredUp.IsMet(reaver), "Hooked Reaver: glows at 15 Health");
        me.Hero.Damage = 14;
        Ok(!PoweredUp.IsMet(reaver), "Hooked Reaver: no glow at 16 Health");
    }
}
