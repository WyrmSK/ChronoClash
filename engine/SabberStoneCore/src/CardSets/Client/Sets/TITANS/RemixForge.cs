using System;
using System.Collections.Generic;
using System.Linq;
using SabberStoneCore.Actions;
using SabberStoneCore.Enchants;
using SabberStoneCore.Enums;
using SabberStoneCore.Model;
using SabberStoneCore.Model.Entities;
using SabberStoneCore.Tasks;
using SabberStoneCore.Triggers;
using static SabberStoneCore.CardSets.Client.Sets.RemixKit;

namespace SabberStoneCore.CardSets.Client.Sets
{
    // TITANS and its mini-sets: the cards with Forge, printed and forged. The action itself is RemixForgeRules.
    internal static class RemixForge
    {
        private delegate void Act(Game game, Controller me, IEntity source, IPlayable target);

        private static ISimpleTask Do(Act act) => Run((game, controller, source, target, stack) =>
            act(game, controller, source, target));

        private static Power Cry(Act act) => new Power { PowerTask = Do(act) };

        private static ICharacter[] Enemies(Controller me) => Foes(me).Where(m => !m.ToBeDestroyed).ToArray<ICharacter>();

        // "Deal N damage split among all enemy minions", one point at a time.
        private static void Split(Game game, Controller me, IEntity source, int amount)
        {
            for (int i = 0; i < amount; i++)
            {
                var foes = Enemies(me);
                if (foes.Length == 0) return;
                Damage(source, Pick(game, foes), 1);
            }
        }

        private static void HolySpell(Game game, Controller me, IEntity source)
        {
            var pool = Remix2019.Pool(game, source, c => School(c, Holy));
            if (pool.Length > 0) AddToHand(me, source, Pick(game, pool));
        }

        private static void DiscoverSpell(Game game, Controller me, IEntity source, int discount) =>
            Discover(game, me, source, ClassPool(game, source, me.HeroClass, c => c.Type == CardType.SPELL),
                ChoiceAction.HAND, Do((g, c, s, found) =>
                {
                    if (found != null && discount > 0) Enchant(g, s, "TTN_076e", found);
                }));

        private static void DiscoverSecret(Game game, Controller me, IEntity source, int more)
        {
            var pool = ClassPool(game, source, CardClass.HUNTER, c => c.IsSecret)
                .Where(c => !me.SecretZone.Any(s => s.Card.IsSameCardAs(c))).ToArray();
            if (me.SecretZone.IsFull || pool.Length == 0) return;
            Discover(game, me, source, pool, ChoiceAction.CAST,
                more > 0 ? Do((g, c, s, found) => DiscoverSecret(g, c, s, more - 1)) : null);
        }

        private static void CopyFromDeck(Game game, Controller me, IEntity source, bool twice)
        {
            var pool = me.DeckZone.OfType<Minion>().Select(m => m.Card).Distinct(SabberStoneCore.Identity.CardIdentity.Comparer).ToArray();
            if (pool.Length == 0) return;
            Discover(game, me, source, pool, ChoiceAction.HAND, twice ? Do((g, c, s, found) =>
            {
                if (found != null) AddToHand(c, s, found.Card);
            }) : null);
        }

        private static void RandomSpell(Game game, Controller me, IEntity source)
        {
            var pool = Remix2019.Pool(game, source, c => c.Type == CardType.SPELL && !c.IsQuest);
            if (pool.Length > 0) AddToHand(me, source, Pick(game, pool));
        }

        private static void Imps(Game game, Controller me, IEntity source, bool forged)
        {
            var spells = me.HandZone.Where(p => p is Spell).ToArray();
            if (spells.Length == 0) return;
            Generic.DiscardBlock.Invoke(me, Pick(game, spells));
            for (int i = 0; i < 2; i++)
            {
                Summon(game, me, source, Cards.FromId("TTN_960t6"),
                    with: born => { if (forged) Enchant(game, source, "TTN_960t4e", born); });
            }
        }

        private static Trigger CopyItself() => AtTurnEnd(Do((game, me, source, target) =>
        {
            if (source is Minion self && self.Zone == me.BoardZone && !me.BoardZone.IsFull)
                Generic.Copy(me, self, self, Zone.PLAY);
        }));

        private static Power AfterNature(string elemental) => new Power { Trigger = new Trigger(TriggerType.AFTER_CAST)
        {
            TriggerSource = TriggerSource.FRIENDLY,
            SingleTask = Do((game, me, source, target) =>
            {
                if (game.CurrentEventData?.EventSource is Spell spell && School(spell.Card, Nature))
                    Summon(game, me, source, Cards.FromId(elemental));
            })
        } };

        // Tyr's Tears: the dead minions of your class, each once, back as 2/2s.
        private static void Tears(Game game, Controller me, IEntity source, int count)
        {
            var dead = game.HistoryFacts.Query.Deaths().Where(f => f.ControllerId == me.Id)
                .GroupBy(f => SabberStoneCore.Identity.CardIdentity.OfDbf(f.DbfId)).Select(group => group.First().Definition.Materialize())
                .Where(card => card.Type == CardType.MINION && card.Class == me.HeroClass)
                .OrderBy(card => card.AssetId).ToList();
            for (int i = 0; i < count && dead.Count > 0 && !me.BoardZone.IsFull; i++)
            {
                int at = game.Random.Next(dead.Count);
                Summon(game, me, source, dead[at], born => Enchant(game, source, "TTN_855e1", born));
                dead.RemoveAt(at);
            }
        }

        private static Power Gyreworm(bool quickdraw) => Cry((game, me, source, target) =>
        {
            if (target is ICharacter victim && (!quickdraw || RemixBadlands.Quickdraw(game, source)))
                Damage(source, victim, 5);
        });

        private static void Hammer(Game game, Controller me, IEntity source, string enchantment)
        {
            foreach (var minion in me.HandZone.OfType<Minion>().ToArray()) Enchant(game, source, enchantment, minion);
        }

        private static Power Sanitize(int armor) => Cry((game, me, source, target) =>
        {
            if (armor > 0) me.Hero.GainArmor((IPlayable)source, armor);
            foreach (var minion in AllMinions(game)) Damage(source, minion, me.Hero.Armor, true);
        });

        private static Power Tooth(bool forged) => Cry((game, me, source, target) =>
            Draw(game, me, p => p.Card.ChooseOne, forged
                ? card => card[GameTag.CHOOSE_BOTH] = 1
                : (Action<IPlayable>)null));

        internal static void Apply(Action<int, string, Action<Card>> register)
        {
            var R = new Remix2019Registrar(register);
            var aim = Targets((PlayReq.REQ_TARGET_TO_PLAY, 0));
            var aimMinion = Targets((PlayReq.REQ_TARGET_TO_PLAY, 0), (PlayReq.REQ_MINION_TARGET, 0));
            var aimIfAny = Targets((PlayReq.REQ_TARGET_IF_AVAILABLE, 0));

            // Watcher of the Sun
            R.Card(95917, "TTN_039", Cry((game, me, source, target) => HolySpell(game, me, source)));
            R.Card(95918, "TTN_039t", Cry((game, me, source, target) =>
            {
                HolySpell(game, me, source);
                me.Hero.TakeHeal((IPlayable)source, 6);
            }));
            R.Keep(95935, "TTN_042");
            R.Keep(95936, "TTN_042t");
            // Discover a spell
            R.Card(96941, "TTN_076", Cry((game, me, source, target) => DiscoverSpell(game, me, source, 0)));
            R.Card(96943, "TTN_076t", Cry((game, me, source, target) => DiscoverSpell(game, me, source, 3)));
            R.Token(104891, "TTN_076e", new Power { Enchant = new Enchant(Effects.ReduceCost(3)) });
            R.Card(95967, "TTN_302", Cry((game, me, source, target) => DiscoverSecret(game, me, source, 0)));
            R.Card(95968, "TTN_302t", Cry((game, me, source, target) => DiscoverSecret(game, me, source, 1)));
            R.Card(97261, "TTN_430", Cry((game, me, source, target) => CopyFromDeck(game, me, source, false)));
            R.Card(97264, "TTN_430t", Cry((game, me, source, target) => CopyFromDeck(game, me, source, true)));
            // Five damage split among enemy minions; forged, the minion's Lifesteal is in its data.
            R.Card(97462, "TTN_458", Cry((game, me, source, target) => Split(game, me, source, 5)));
            R.Card(97464, "TTN_458t", Cry((game, me, source, target) => Split(game, me, source, 5)));
            R.Card(98123, "TTN_477", Cry((game, me, source, target) =>
            {
                if (target is ICharacter victim) Damage(source, victim, 3, true);
                RandomSpell(game, me, source);
            }), aim);
            R.Card(98124, "TTN_477t1", Cry((game, me, source, target) =>
            {
                for (int i = 0; i < 2; i++)
                    if (target is ICharacter victim && !victim.ToBeDestroyed) Damage(source, victim, 3, true);
                for (int i = 0; i < 2; i++) RandomSpell(game, me, source);
            }), aim);
            R.Card(98394, "TTN_490", Cry((game, me, source, target) => Imps(game, me, source, false)));
            R.Card(98395, "TTN_490t", Cry((game, me, source, target) => Imps(game, me, source, true)));
            // Storm Giant: forged once it is TTN_724t, which each further Forge discounts.
            R.Keep(97726, "TTN_724");
            R.Keep(101596, "TTN_724t");
            R.Token(97727, "TTN_724e", new Power { Enchant = new Enchant(Effects.ReduceCost(2)) });
            R.Keep(97853, "TTN_729"); // RemixForgeRules copies what you Forge.
            R.Card(97915, "TTN_730", new Power { Trigger = CopyItself() });
            R.Card(97919, "TTN_730t", new Power
            {
                PowerTask = Do((game, me, source, target) => RemixTitans.Magnetize(game, source)),
                Trigger = CopyItself()
            });
            R.Card(98565, "TTN_753", Cry((game, me, source, target) =>
            {
                if (target is ICharacter victim) Damage(source, victim, 5, true);
            }), aimMinion);
            R.Card(98566, "TTN_753t", Cry((game, me, source, target) =>
            {
                if (target is ICharacter victim) Damage(source, victim, 5, true);
                game.DeathProcessingAndAuraUpdate();
                Split(game, me, source, 5 + me.CurrentSpellPower);
            }), aimMinion);
            R.Card(96933, "TTN_801", AfterNature("TTN_801t1"));
            R.Card(96934, "TTN_801t", AfterNature("TTN_801t2"));
            R.Keep(100098, "TTN_801t1");
            // Tyr's Tears: the printed card is TTN_855t; TTN_855 is its forged form.
            R.Card(98626, "TTN_855t", Cry((game, me, source, target) => Tears(game, me, source, 3)));
            R.Card(98057, "TTN_855", Cry((game, me, source, target) => Tears(game, me, source, 4)));
            R.Token(100922, "TTN_855e1", new Power { Enchant = new Enchant(Effects.SetAttack(2), Effects.SetMaxHealth(2)) });
            R.Card(97649, "TTN_951", Tooth(false));
            R.Card(98335, "TTN_951t", Tooth(true));

            R.Card(102424, "DEEP_024", Gyreworm(true), AimsPowered(aimIfAny));
            R.Card(102425, "DEEP_024t", Gyreworm(false), aimIfAny);
            R.Card(102427, "DEEP_027", new Power());
            R.Card(102428, "DEEP_027a", Cry((game, me, source, target) =>
            {
                for (int i = 0; i < 2 && me.HandZone.Count > 0; i++)
                    Generic.DiscardBlock.Invoke(me, Pick(game, me.HandZone.ToArray()));
            }));
            R.Card(102430, "DEEP_027b", Cry((game, me, source, target) =>
            {
                if (me.BaseMana == 0) return;
                me.BaseMana--;
                me.UsedMana = Math.Max(0, me.UsedMana - 1);
            }));
            R.Keep(102431, "DEEP_027t");
            R.Card(100875, "YOG_502", Sanitize(0));
            R.Card(100876, "YOG_502t", Sanitize(3));
            R.Card(101112, "YOG_525", Cry((game, me, source, target) => Hammer(game, me, source, "YOG_525e")));
            R.Card(101113, "YOG_525t", Cry((game, me, source, target) => Hammer(game, me, source, "YOG_525e1")));
            R.Token(101864, "YOG_525e", new Power { Enchant = new Enchant(Effects.AttackHealth_N(1)) });
            R.Token(108375, "YOG_525e1", new Power { Enchant = new Enchant(Effects.AttackHealth_N(2)) });
        }
    }
}
