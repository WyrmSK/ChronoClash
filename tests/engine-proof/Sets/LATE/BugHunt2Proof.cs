using SabberStoneCore.Actions;
using System.Linq;
using SabberStoneCore.Model;
using SabberStoneCore.Enums;
using SabberStoneCore.Model.Entities;
using SabberStoneCore.Tasks.PlayerTasks;
using static Core2026Proof;

internal static partial class Remix2019Proof
{
    // remix 12/12, second bug hunt: cards whose trigger never acted in the pool stress, read against their text.
    private static void BugHunt2()
    {
        BugHunt2A(); BugHunt2B(); BugHunt2C();
        {
            // A forced attack never reaches a minion that is dead (0 Health) but not yet removed: the history facts a
            // snapshot is checked against require a living target (RunSim seed 1212169, Flark's Boom-Zooka).
            var game = New(); var me = game.Player1;
            var mine = Mine(game, Yeti); var foe = Theirs(game, Yeti);
            foe.Damage = foe.Health;
            SabberStoneCore.CardSets.Client.Sets.RemixKit.ForceAttack(mine, foe);
            Check(mine.Damage == 0, "no forced attack on a dead minion");
            game.DeathProcessingAndAuraUpdate();
            Check(Game.LoadSnapshot(game.SaveSnapshot()) != null, "the game still saves and loads");
        }
        static void Settle(Game game, Controller me)
        {
            for (int i = 0; i < 5 && me.Choice != null; i++) game.Process(ChooseTask.Pick(me, me.Choice.Choices[0]));
        }
        {
            var game = New(); var me = game.Player1;
            var ace = Mine(game, "VAC_920"); var other = Mine(game, Yeti);
            var dear = Add(me, "CS2_029"); int cost = dear.Cost;
            Buff(game, other, other, 2, 0);
            Check(dear.Cost == cost, "Service Ace does not answer another minion's Attack gain");
            Buff(game, other, ace, 1, 0);
            Check(dear.Cost == cost - 1, "Service Ace answers its own Attack gain");
        }
        {
            var game = New(); var me = game.Player1;
            var held = Add(me, "AV_345"); int attack = held.Card.ATK;
            Buff(game, me.Hero, held, 1, 0);
            Check(((Minion)held).AttackDamage == attack + 2, "Saidan doubles a gain in hand: " + ((Minion)held).AttackDamage);
            var summoned = Mine(game, "AV_345");
            End(game);
            Check(summoned.AttackDamage == summoned.Card.ATK, "a summoned Saidan does not double its own stats at the turn's end");
        }
        {
            var game = New(); var me = game.Player1;
            var golem = (Minion)Play(game, me, "REV_843");
            Check(golem.AttackDamage == golem.Card.ATK, "an un-Infused Sinfueled Golem gains nothing");
        }
        {
            var game = New(deck: new[] { "REV_353" }); var me = game.Player1;
            Mine(game, "MAW_031");
            for (int i = 0; i < 4; i++) Die(game, Mine(game, Raptor));
            var drawn = Generic.Draw(me);
            Check(drawn.Card.Id == "REV_353t", "a deck card Infused by Afterlife Attendant is drawn Infused: " + drawn.Card.Id);
        }
        {
            var game = New(); var me = game.Player1;
            var held = Add(me, "REV_353");
            Play(game, me, "CS2_106");
            me.Hero.Weapon.Destroy(); game.DeathProcessingAndAuraUpdate();
            Check(held[GameTag.TAG_SCRIPT_DATA_ENT_1] == 0, "a weapon's death does not Infuse");
            for (int i = 0; i < 8; i++) Die(game, Mine(game, Raptor));
            var now = me.HandZone.First(c => c.Card.Name == "Huntsman Altimor");
            Check(now.Card.Id == "REV_353t2", "Huntsman Altimor Infuses twice: " + now.Card.Id);
            PlayEntity(game, me, now);
            Check(me.BoardZone.Select(m => m.Card.Id).Where(id => id is "REV_353t3" or "REV_353t4" or "REV_353t5").Distinct().Count() == 3, "the twice-Infused Altimor summons all 3");
        }
        {
            var game = New(); var me = game.Player1;
            Play(game, me, "JAM_000t");
            Check(me.HandZone.Count == 2 && me.HandZone.All(c => c.Card[GameTag.SPELL_SCHOOL] == RemixFrost),
                "Chilling Dispense-o-bot gets Frost spells");
            var fork = (Weapon)Play(game, me, "JAM_015t");
            fork.Destroy(); game.DeathProcessingAndAuraUpdate();
            Check(me.Hero.AttackDamage == 0, "Sharpened Tuning Fork's +2 Attack is the weapon's, not the hero's: " + me.Hero.AttackDamage);
        }
        {
            var game = New(CardClass.DRUID); var me = game.Player1;
            Play(game, me, "ETC_385");
            game.Process(HeroPowerTask.Any(me));
            int now = me.Hero.AttackDamage;
            Check(now == 2, "Groovy Cat: the Hero Power gives 1 more Attack: " + now);
            Pass(game);
            Check(me.Hero.AttackDamage == 0, "the extra Attack lasts the turn: " + me.Hero.AttackDamage);
        }
        {
            var game = New(); var me = game.Player1; var them = me.Opponent;
            Play(game, me, "EX1_287");
            Play(game, me, "BAR_879");
            var soldier = me.BoardZone.First(m => m.Card.Id == "BAR_879t");
            Die(game, soldier);
            Check(me.SecretZone.Any(s => s.Card.Id == "EX1_287"), "the Soldier turns back into Counterspell");
            End(game);
            int health = me.Hero.Health;
            Play(game, them, "CS2_029", me.Hero);
            Check(me.Hero.Health == health && me.SecretZone.Count == 0, "the restored Counterspell goes off");
        }
        {
            var game = New(); var me = game.Player1; var them = me.Opponent;
            var orion = Mine(game, "REV_515");
            Play(game, me, "MAW_006");
            End(game);
            Play(game, them, Yeti);
            Check(orion.AttackDamage == orion.Card.ATK + 2, "Orion answers a remix Secret's reveal");
            var used = me.GraveyardZone.FirstOrDefault(c => c.Card.Id == "MAW_006");
            Check(used != null && used[GameTag.REVEALED] == 1, "Objection! is revealed");
        }
        {
            var game = New(); var me = game.Player1;
            var ice = (Minion)Play(game, me, "VAC_328");
            for (int i = 0; i < 3; i++) Pass(game);
            Check(ice.IsFrozen && !me.Options().Any(o => o.PlayerTaskType == PlayerTaskType.MINION_ATTACK && o.Source == ice),
                "Meltemental stays Frozen on its own turns");
        }
        {
            var game = New(CardClass.DRUID); var me = game.Player1;
            var trail = Play(game, me, "VAC_517");
            Check(game.Process(new ActivateLocationTask(me, trail, null)), "Hiking Trail activates");
            Settle(game, me);
            Check(!LocationRules.CanActivate(me, trail, null), "a used Hiking Trail is closed");
            Check(game.Process(HeroPowerTask.Any(me)), "Shapeshift gains Armor");
            Check(LocationRules.CanActivate(me, trail, null), "gaining Armor reopens Hiking Trail: armor " + me.Hero.Armor + " ex " + trail.IsExhausted + " cd " + trail[GameTag.LOCATION_ACTION_COOLDOWN] + " exTag " + trail[GameTag.EXHAUSTED] + " choice " + (me.Choice != null) + " trig " + (trail.ActivatedTrigger != null) + " zone " + trail.Zone?.Type);
        }
        {
            var game = New(CardClass.ROGUE); var me = game.Player1;
            Play(game, me, "BAR_322");
            var blade = me.Hero.Weapon; blade.Damage = 1;
            int left = blade.Durability;
            Play(game, me, "CS2_074");
            Check(blade.Durability == left + 1, "Swinetusk Shank's +1 Durability keeps the damage taken: " + left + " -> " + blade.Durability);
        }
        {
            var game = New(CardClass.PRIEST); var me = game.Player1; var them = me.Opponent;
            Mine(game, "BOT_566");
            var hoarder = Add(me, "EX1_096");
            game.AuraUpdate();
            Check(hoarder.Cost == 1, "Reckless Experimenter cannot take a Deathrattle minion below 1: " + hoarder.Cost);
            End(game);
            var theirs = (Minion)Play(game, them, "EX1_096");
            Check(theirs.AppliedEnchantments?.Any(e => e.Card.Id == "BOT_566e") != true, "the opponent's Deathrattle minions are not doomed");
        }
        {
            var game = New(); var me = game.Player1; var them = me.Opponent;
            var foe = Theirs(game, Yeti);
            var lieutenant = (Minion)Play(game, me, "AV_601");
            Play(game, me, "EX1_096");
            var copy = me.BoardZone.First(m => m.Card.Id == "EX1_096" && m.IsRush);
            Check(copy.IsRush && me.Options().Any(o => o.PlayerTaskType == PlayerTaskType.MINION_ATTACK && o.Source?.Id == copy.Id && o.Target == foe)
                && !me.Options().Any(o => o.PlayerTaskType == PlayerTaskType.MINION_ATTACK && o.Source?.Id == copy.Id && o.Target == them.Hero),
                "Forsaken Lieutenant's Rush copy attacks minions this turn, not the hero");
        }
        {
            // A played Pirate and Patches, summoned from the deck by it: two copies attack, then die.
            var game = New(deck: new[] { Yeti, "CFM_637", Yeti }); var me = game.Player1; var them = me.Opponent;
            Mine(game, "TOY_511");
            var foe = Theirs(game, Yeti);
            Play(game, me, "CS2_146");
            Check(me.BoardZone.Any(m => m.Card.Id == "CFM_637"), "Patches comes from the deck");
            Check(foe.Damage + them.Hero.Damage == 2 + 1 && me.BoardZone.Count(m => m.Card.Id is "CS2_146" or "CFM_637") == 2,
                "Shoplifter Goldbeard copies a played and a summoned Pirate, once each: damage " + foe.Damage + "+" + them.Hero.Damage);
        }
        {
            var game = New(CardClass.WARRIOR); var me = game.Player1;
            Mine(game, "TSC_635"); Mine(game, "ETC_355");
            int armor = me.Hero.Armor;
            Play(game, me, "CS2_026");
            Check(me.Hero.Armor == armor + 5, "Radiance of Azshara's Armor is gained (Razorfen Rockstar adds 2): " + (me.Hero.Armor - armor));
        }
        {
            var game = New(); var me = game.Player1;
            var carress = Add(me, "VAC_449");
            Play(game, me, "CS2_029", me.Opponent.Hero);
            Play(game, me, "CS2_026");
            Check(carress.Zone == null || me.HandZone.Any(c => c.Card.Id == "VAC_449t6"), "Carress takes the Fire and Frost form: "
                + string.Join(",", me.HandZone.Select(c => c.Card.Id)));
        }
        {
            var game = New(deck: new[] { Yeti, Yeti, "WW_372t" }); var me = game.Player1;
            var other = Add(me, "WW_372t"); var mark = Add(me, Yeti);
            Generic.Draw(me);
            Check(other.Zone == me.HandZone && mark.Zone != me.HandZone, "T.N.T. spares another T.N.T.");
        }
        {
            var game = New(); var me = game.Player1;
            Mine(game, "TTN_732");
            var host = Mine(game, "BOT_445");
            var part = Add(me, "BOT_312");
            me.UsedMana = 0;
            game.Process(PlayCardTask.Any(me, part, null, host.ZonePosition));
            Check(part.Zone != me.BoardZone && host.AttackDamage == host.Card.ATK + part.Card.ATK + 1,
                "Invent-o-matic cheers a Boomsday Magnetize: " + host.AttackDamage);
        }
    }

    private const int RemixFrost = 3;

    private static void Buff(Game game, IEntity source, IPlayable target, int attack, int health) =>
        SabberStoneCore.CardSets.Client.Sets.RemixKit.Buff(game, source, target, attack, health);
}
