using System;
using System.Linq;
using SabberStoneCore.Actions;
using SabberStoneCore.Enchants;
using SabberStoneCore.Enums;
using SabberStoneCore.Identity;
using SabberStoneCore.Model;
using SabberStoneCore.Model.Entities;
using SabberStoneCore.Tasks;
using SabberStoneCore.Tasks.SimpleTasks;
using SabberStoneCore.Triggers;
using static SabberStoneCore.CardSets.Client.Sets.RemixKit;

namespace SabberStoneCore.CardSets.Client.Sets
{
    // Uldum and Dragons cards whose set definitions were still empty.
    internal static class RemixNinthOdds
    {
        private delegate void Act(Game game, Controller me, IEntity source, IPlayable target);

        private static ISimpleTask Do(Act act) => Run((game, controller, source, target, stack) =>
            act(game, controller, source, target));

        private static Power Cry(Act act) => new Power { PowerTask = Do(act) };

        private static Trigger On(TriggerType type, Act act, TriggerSource who = TriggerSource.FRIENDLY) =>
            new Trigger(type) { TriggerSource = who, EitherTurn = who == TriggerSource.ALL, SingleTask = Do(act) };

        private static IPlayable Hold(Controller owner, IEntity source, Card card)
        {
            if (owner.HandZone.IsFull) return null;
            var made = Entity.FromCard(owner, card, creator: source);
            owner.HandZone.Add(made);
            return made;
        }

        // Steady Shot that can pick a minion is, in effect, a 2-damage Hero Power with a target.
        private static void Sights(Game game, Controller me)
        {
            var sharpshooter = Cards.FromId("DRG_253");
            bool aiming = me.BoardZone.Interactable.Any(m => m.Card.IsSameCardAs(sharpshooter)
                && !m.IsSilenced && !m.ToBeDestroyed);
            var power = me.Hero.HeroPower?.Card;
            if (power == null) return;
            var steady = Cards.FromId("DS1h_292");
            var targeted = Cards.FromId("AT_132_MAGE");
            if (aiming && power.IsSameCardAs(steady))
                new ReplaceHeroPower(targeted).Process(game, me, me.Hero, null);
            else if (!aiming && power.IsSameCardAs(targeted))
                new ReplaceHeroPower(steady).Process(game, me, me.Hero, null);
        }

        internal static void Apply(Action<int, string, Action<Card>> register)
        {
            var R = new Remix2019Registrar(register);

            // Omega Assembly: with ten crystals, all three are kept.
            R.Card(48515, "BOT_299", Cry((game, me, source, target) =>
            {
                var mechs = Remix2019.Pool(game, source, c => c.Type == CardType.MINION && c.IsRace(Race.MECHANICAL));
                if (!RemixIf.TenManaCrystals(source))
                {
                    Discover(game, me, source, mechs, ChoiceAction.HAND, Do((g, c, s, t) => { }));
                    return;
                }
                foreach (var mech in Some(game, mechs, 3)) Hold(me, source, mech);
            }), RemixKit.GlowsWhen(RemixIf.TenManaCrystals));

            // Prismatic Lens: draw one of each and swap what they cost.
            R.Card(48764, "BOT_436", Cry((game, me, source, target) =>
            {
                var minion = me.DeckZone.FirstOrDefault(c => c is Minion);
                var spell = me.DeckZone.FirstOrDefault(c => c is Spell);
                if (minion != null) Generic.Draw(me, minion);
                if (spell != null) Generic.Draw(me, spell);
                if (minion?.Zone != me.HandZone || spell?.Zone != me.HandZone) return;
                int first = minion.Cost;
                minion.Cost = spell.Cost;
                spell.Cost = first;
            }));

            // Omega Mind: the Lifesteal is marked on each spell as it is cast, until the turn ends.
            R.Card(49175, "BOT_543", Cry((game, me, source, target) =>
            {
                if (RemixIf.TenManaCrystals(source))
                    Generic.AddEnchantmentBlock(game, Cards.FromId("BOT_543e"), (IPlayable)source, me);
            }), RemixKit.GlowsWhen(RemixIf.TenManaCrystals));
            R.Token(50538, "BOT_543e", new Power { Trigger = new MultiTrigger(
                On(TriggerType.CAST_SPELL, (game, me, source, target) =>
                {
                    if (game.CurrentEventData?.EventSource is Spell spell) spell[GameTag.LIFESTEAL] = 1;
                }),
                On(TriggerType.TURN_END, (game, me, source, target) => ((Enchantment)source).Remove())) });

            // Elusive bodies: their tags are the whole card.
            R.Keep(55416, "DRG_066");
            R.Keep(55423, "DRG_073");
            R.Keep(54935, "DRG_310");

            R.Card(55292, "DRG_253", Cry((game, me, source, target) =>
            {
                Sights(game, me);
                Generic.AddEnchantmentBlock(game, Cards.FromId("SCH_199t3e"), (IPlayable)source, me);
            }));
            R.Token(58949, "SCH_199t3e", new Power { Trigger = new MultiTrigger(
                On(TriggerType.DEATH, (game, me, source, target) => Sights(game, me), TriggerSource.ALL),
                On(TriggerType.TURN_START, (game, me, source, target) => Sights(game, me), TriggerSource.ALL),
                On(TriggerType.AFTER_PLAY_CARD, (game, me, source, target) => Sights(game, me), TriggerSource.ALL)) });

            R.Card(55294, "DRG_254", Cry((game, me, source, target) =>
                Discover(game, me, source, Remix2019.Pool(game, source, c => c.Type == CardType.MINION && c.IsRace(Race.DRAGON)),
                    ChoiceAction.HAND, Do((g, c, s, t) => { }))), card => card.Tags[GameTag.POISONOUS] = 1);

            // Unseal the Vault.
            R.Card(53924, "ULD_155", new Power { Trigger = On(TriggerType.SUMMON, (game, me, source, target) =>
                    QuestRules.Advance((Spell)source)) },
                card => QuestDefinition.Register(new QuestDefinition(card.AssetId, 20, QuestRewardKind.HeroPower, "ULD_155p")));
            R.Card(53925, "ULD_155p", new Power { PowerTask = Do((game, me, source, target) =>
            {
                foreach (var minion in me.BoardZone.Interactable.ToArray()) Enchant(game, source, "ULD_155e", minion);
            }) });
            R.Token(54622, "ULD_155e", new Power { Enchant = new Enchant(Effects.Attack_N(2)) });

            R.Card(53889, "ULD_167", new Power { Trigger = On(TriggerType.TAKE_DAMAGE, (game, me, source, target) =>
            {
                if (game.CurrentPlayer != me || me.BoardZone.IsFull) return;
                var pool = Remix2019.Pool(game, source, c => c.Type == CardType.MINION && c.Cost == 3);
                if (pool.Length > 0) Summon(game, me, source, Pick(game, pool));
            }, TriggerSource.HERO) });

            R.Card(53771, "ULD_236", Cry((game, me, source, target) =>
            {
                var spells = me.DeckZone.Where(c => c is Spell spell && !spell.Card.IsQuest).Select(c => c.Card).ToArray();
                DiscoverThen(game, me, source, spells, (g, c, s, chosen) => CastCopy(g, c, s, chosen));
            }));

            // There is no Discover event: a card made by a Discovering source is the discovered one.
            R.Card(53343, "ULD_309", new Power { Trigger = On(TriggerType.ZONE, (game, me, source, target) =>
            {
                var added = target;
                if (added == null || added.Zone != me.HandZone) return;
                int creator = added[GameTag.CREATOR];
                if (creator <= 0 || !game.IdEntityDic.TryGetValue(creator, out var maker)
                    || maker.Card.Text?.Contains("Discover") != true) return;
                added.Cost = Math.Max(0, added.Cost - 1);
            }) });

            R.Card(54389, "ULD_708", new Power { Trigger = On(TriggerType.AFTER_ATTACK, (game, me, source, target) =>
                    Hold(me, source, Cards.FromId(Pick(game, new[] { "DAL_613", "DAL_614", "DAL_615", "DAL_739",
                        "DAL_741", "ULD_616", "DRG_052" }))),
                TriggerSource.HERO) });

            // Baroness Vashj: what she would become joins her instead.
            R.Card(76985, "REV_925", new Power(), card => TransformRules.Register(card.Id, (self, intended) =>
            {
                var owner = self.Controller;
                if (!owner.BoardZone.IsFull) HandHistoryRules.Activation(self, () => Summon(owner.Game, owner, self, intended));
                return null;
            }));
        }
    }
}
