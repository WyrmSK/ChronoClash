using SabberStoneCore.Actions;
using System.Linq;
using SabberStoneCore.Model;
using SabberStoneCore.Enums;
using SabberStoneCore.Model.Entities;
using SabberStoneCore.Tasks.PlayerTasks;
using SabberStoneCore.Tasks.SimpleTasks;
using static Core2026Proof;

internal static partial class Remix2019Proof
{
    // remix 12/12, second bug hunt (reviewed non-reacting cards, part B).
    private static void BugHunt2B()
    {
        // "Restored Health this turn" counts healing of minions, and Xyrella deals the amount restored.
        {
            var game = New(CardClass.PRIEST); var me = game.Player1;
            var plain = (Minion)Play(game, me, "BAR_313");
            Check(plain.AttackDamage == plain.Card.ATK, "Priest of An'she without a heal gains nothing");
            var hurt = Mine(game, Yeti); hurt.Damage = 3;
            Play(game, me, "EX1_621");
            Check(hurt.Damage == 0, "Circle of Healing heals the Yeti");
            var priest = (Minion)Play(game, me, "BAR_313");
            Check(priest.AttackDamage == priest.Card.ATK + 3, "Priest of An'she counts healing a minion: " + priest.AttackDamage);
        }
        {
            var game = New(CardClass.PRIEST); var me = game.Player1;
            var foe = Theirs(game, Yeti);
            var hurt = Mine(game, Yeti); hurt.Damage = 3;
            Play(game, me, "EX1_621");
            Play(game, me, "BAR_735");
            Check(foe.Damage == 3, "Xyrella deals the 3 Health restored to a minion: " + foe.Damage);
        }
        {
            var game = New(CardClass.PRIEST, deck: new[] { "CS2_029", "CS2_029" }); var me = game.Player1;
            var hurt = Mine(game, Yeti); hurt.Damage = 3;
            Play(game, me, "EX1_621");
            Play(game, me, "WC_803");
            Check(me.Choice != null, "Cleric of An'she counts healing a minion");
        }

        // Commander Ulthok and Curse of Flesh: the opponent's cards cost Health on their next turn, not the caster's.
        {
            var game = New(); var me = game.Player1; var them = me.Opponent;
            var bolt = Add(me, "CS2_029"); var yeti = Add(them, Yeti);
            Play(game, me, "TID_719");
            int health = me.Hero.Health;
            PlayEntity(game, me, bolt, them.Hero);
            Check(me.Hero.Health == health, "Ulthok's own Fireball costs Mana");
            End(game);
            them.UsedMana = 0; int theirs = them.Hero.Health;
            Check(game.Process(PlayCardTask.Any(them, yeti)), "the opponent plays a Yeti");
            Check(them.Hero.Health == theirs - 4 && them.UsedMana == 0, "the opponent's Yeti costs Health: " + them.Hero.Health + "/" + theirs);
            var later = Add(them, Yeti);
            End(game);
            End(game);
            them.UsedMana = 0; theirs = them.Hero.Health;
            Check(game.Process(PlayCardTask.Any(them, later)), "the opponent plays another Yeti");
            Check(them.Hero.Health == theirs && them.UsedMana == 4, "the Health cost lasts one turn");
        }
        {
            var game = New(); var me = game.Player1; var them = me.Opponent;
            var yeti = Add(them, Yeti); var bolt = Add(them, "CS2_029");
            Play(game, me, "YOG_503");
            End(game);
            Check(yeti[GameTag.CARD_COSTS_HEALTH] == 1 && bolt[GameTag.CARD_COSTS_HEALTH] == 0,
                "Curse of Flesh: the opponent's minions cost Health, their spells do not");
        }

        // Unlocking Overloaded Mana Crystals hands them back once.
        {
            var game = New(CardClass.SHAMAN); var me = game.Player1; var them = me.Opponent;
            var draft = Add(me, "SW_114");
            me.OverloadLocked = 2; me.OverloadOwed = 1;
            int health = them.Hero.Health;
            PlayEntity(game, me, draft, them.Hero);
            Check(them.Hero.Health == health - 3, "Overdraft deals the unlocked 3: " + (health - them.Hero.Health));
            Check(me.OverloadLocked == 0 && me.OverloadOwed == 0 && me.RemainingMana == 10 - draft.Cost,
                "Overdraft hands back the locked crystals once: " + me.RemainingMana);
        }
        {
            var game = New(CardClass.SHAMAN); var me = game.Player1;
            var thorim = Add(me, "TTN_835");
            me.OverloadLocked = 2;
            int hand = me.HandZone.Count;
            PlayEntity(game, me, thorim);
            Check(me.HandZone.Count == hand - 1 + 2, "Thorim draws the 2 unlocked");
            Check(me.OverloadLocked == 0 && me.RemainingMana == 10 - thorim.Cost, "Thorim hands back the crystals once: " + me.RemainingMana);
        }
        {
            var game = New(CardClass.SHAMAN); var me = game.Player1; var them = me.Opponent;
            Play(game, me, "SW_031");
            Play(game, me, "EX1_238", them.Hero);
            Play(game, me, "EX1_238", them.Hero);
            var third = Add(me, "EX1_238");
            me.OverloadLocked = 2;
            PlayEntity(game, me, third, them.Hero);
            Check(me.OverloadLocked == 0 && me.RemainingMana == 10 - third.Cost,
                "Command the Elements hands back the locked crystals once: " + me.RemainingMana);
        }

        // Shadowtouched Kvaldir: only the next healing effect, whenever it comes; an Auchenai Soulpriest keeps working.
        {
            var game = New(CardClass.PRIEST); var me = game.Player1;
            var yeti = Mine(game, Yeti);
            Play(game, me, "YOG_300");
            Pass(game);
            yeti.Damage = 1;
            yeti.TakeHeal(me.Hero, 2);
            Check(yeti.Damage == 3, "Kvaldir's next heal, a turn later, deals damage: " + yeti.Damage);
            yeti.TakeHeal(me.Hero, 2);
            Check(yeti.Damage == 1, "the heal after it heals: " + yeti.Damage);
        }
        {
            var game = New(CardClass.PRIEST); var me = game.Player1;
            Mine(game, "EX1_591");
            Play(game, me, "YOG_300");
            Pass(game);
            Check(me.RestoreToDamage, "Kvaldir does not switch off Auchenai Soulpriest");
        }

        // Conductivity: the target's neighbours are taken before the spell resolves; any next spell uses it up.
        {
            var game = New(); var me = game.Player1;
            var a = Theirs(game, Raptor); var b = Theirs(game, Raptor); var c = Theirs(game, Yeti); var d = Theirs(game, Yeti);
            Play(game, me, "YOG_522");
            Play(game, me, "CS2_029", b);
            Check(a.IsDead && b.IsDead && c.IsDead, "Conductivity hits both neighbours of a killed target");
            Check(!d.IsDead && d.Damage == 0, "Conductivity does not hit the minion two to the right: " + d.Damage);
        }
        {
            var game = New(); var me = game.Player1;
            var a = Theirs(game, Yeti); var b = Theirs(game, Yeti);
            Play(game, me, "YOG_522");
            Play(game, me, "CS2_023");
            Play(game, me, "CS2_029", a);
            Check(b.Damage == 0, "a spell without a minion target uses Conductivity up");
        }

        // Disciple of Eonar: the next Choose One card, drawn later too, or Hero Power has both effects.
        {
            var game = New(CardClass.DRUID); var me = game.Player1;
            var yeti = Mine(game, Yeti);
            Play(game, me, "TTN_503");
            var wild = Add(me, "EX1_160");
            Check(game.Process(PlayCardTask.Any(me, wild, null, -1, 1)), "Power of the Wild is played");
            Check(me.BoardZone.Any(m => m.Card.Id == "EX1_160t") && yeti.AttackDamage == yeti.Card.ATK + 1,
                "a Choose One card drawn after Disciple of Eonar has both effects");
            var again = Add(me, "EX1_160");
            me.UsedMana = 0;
            Check(game.Process(PlayCardTask.Any(me, again, null, -1, 1)), "a second Power of the Wild is played");
            Check(me.BoardZone.Count(m => m.Card.Id == "EX1_160t") == 2 && yeti.AttackDamage == yeti.Card.ATK + 1 && !me.ChooseBoth,
                "only the next Choose One card has both effects: " + yeti.AttackDamage);
        }
        {
            var game = New(CardClass.DRUID); var me = game.Player1;
            Play(game, me, "TTN_503");
            new ReplaceHeroPower(Cards.FromId("ICC_832p")).Process(game, me, me.Hero, null);
            int armor = me.Hero.Armor;
            Check(game.Process(HeroPowerTask.Any(me, null, 1)), "Plague Lord is used");
            Check(me.Hero.Armor == armor + 3 && me.Hero.AttackDamage == 3, "a Choose One Hero Power after Disciple of Eonar has both effects");
            Check(!me.ChooseBoth, "the Hero Power uses Disciple of Eonar up");
        }

        // Repackaged Box: the minions go to the hand of whoever plays it.
        {
            var game = New(); var me = game.Player1; var them = me.Opponent;
            Mine(game, Yeti); Theirs(game, Raptor);
            Play(game, me, "TOY_879");
            End(game);
            var box = them.DeckZone.First(c => c.Card.Id == "TOY_879t");
            Generic.Draw(them, box);
            int hand = them.HandZone.Count;
            PlayEntity(game, them, box);
            Check(them.HandZone.Count(c => c.Card.Id == Raptor) == 1 && them.HandZone.Count == hand - 1 + 2 && them.BoardZone.Count == 0, "Repackaged Box adds the minions to the hand");
        }

        // A "your next" discount is spent by its owner's card, not by the opponent's.
        {
            var game = New(CardClass.DEATHKNIGHT); var me = game.Player1; var them = me.Opponent;
            var mine = Add(me, "RLK_570t1");
            Play(game, me, "RLK_570");
            Check(mine.Cost == 0, "Ghoulish Alchemist: the next Concoction is free");
            End(game);
            Play(game, them, "RLK_570t1");
            Check(mine.Cost == 0, "the opponent's Concoction does not spend the discount");
        }

        // Construct Pylons lasts the turn; Photon Cannon's discount lasts the game; Shield Battery's is for a spell.
        {
            var game = New(CardClass.PRIEST); var me = game.Player1;
            var sentry = Add(me, "SC_764"); int cost = sentry.Card.Cost;
            Play(game, me, "SC_755");
            Check(sentry.Cost == cost - 2, "Construct Pylons: the next Protoss card costs 2 less: " + sentry.Cost);
            Pass(game);
            Check(sentry.Cost == cost, "Construct Pylons lasts only the turn: " + sentry.Cost);
            var foe = Theirs(game, Raptor);
            Play(game, me, "SC_753", foe);
            var archon = Add(me, "SC_671t1");
            game.DeathProcessingAndAuraUpdate();
            Check(sentry.Cost == cost - 1 && archon.Cost == archon.Card.Cost - 1, "Photon Cannon: Protoss minions, the Archon too, cost 1 less: "
                + sentry.Cost + " " + archon.Cost + "/" + archon.Card.Cost + " " + foe.IsDead);
            Pass(game);
            Check(sentry.Cost == cost - 1, "Photon Cannon's discount lasts the game: " + sentry.Cost);
        }
        {
            var game = New(CardClass.PRIEST); var me = game.Player1;
            var sentry = Add(me, "SC_764"); var coil = Add(me, "SC_760");
            Play(game, me, "SC_759");
            Check(sentry.Cost == sentry.Card.Cost && coil.Cost == coil.Card.Cost - 2, "Shield Battery discounts the next Protoss spell only");
        }

        // Starstrung Bow counts Secrets that triggered, not ones discarded.
        {
            var game = New(CardClass.HUNTER); var me = game.Player1; var them = me.Opponent;
            var bow = Add(me, "TTN_088"); int cost = bow.Cost;
            var lost = Add(me, "EX1_610");
            me.GraveyardZone.Add(me.HandZone.Remove(lost));
            Check(bow.Cost == cost, "a discarded Secret does not count for Starstrung Bow");
            Play(game, me, "MAW_006");
            End(game);
            Play(game, them, Yeti);
            Check(bow.Cost == cost - 1, "a triggered Secret counts for Starstrung Bow: " + bow.Cost);
        }

        // Anka, the Buried: a minion that gained a Deathrattle in hand changes too.
        {
            var game = New(CardClass.PRIEST); var me = game.Player1;
            var held = (Minion)Add(me, Yeti);
            held.HasDeathrattle = true;
            Play(game, me, "ULD_288");
            Check(held.AttackDamage == 1 && held.Health == 1 && held.Cost == 1, "Anka changes a minion that gained a Deathrattle");
        }
    }
}
