using System;
using System.Linq;
using SabberStoneCore.Actions;
using SabberStoneCore.Auras;
using SabberStoneCore.Conditions;
using SabberStoneCore.Enchants;
using SabberStoneCore.Enums;
using SabberStoneCore.Model;
using SabberStoneCore.Model.Entities;
using SabberStoneCore.Tasks;
using SabberStoneCore.Tasks.SimpleTasks;
using SabberStoneCore.Triggers;
using static SabberStoneCore.CardSets.Client.Sets.RemixKit;

namespace SabberStoneCore.CardSets.Client.Sets
{
    // Outland, Scholomance, Darkmoon and the mini-sets around them: cards the earlier passes left out.
    internal static class RemixElderDeeds
    {
        private delegate void Act(Game game, Controller me, IEntity source, IPlayable target);

        private static ISimpleTask Do(Act act) => Run((game, controller, source, target, stack) =>
            act(game, controller, source, target));

        private static Power Cry(Act act) => new Power { PowerTask = Do(act) };

        private static Trigger On(TriggerType type, Act act, TriggerSource who = TriggerSource.FRIENDLY) =>
            new Trigger(type) { TriggerSource = who, SingleTask = Do(act) };

        private static Enchantment Grant(Game game, Controller me, IEntity source, string id)
        {
            Generic.AddEnchantmentBlock(game, Cards.FromId(id), (IPlayable)source, me);
            return me.AppliedEnchantments?.LastOrDefault();
        }

        private static IPlayable PlayedEvent(Game game) => game.CurrentEventData?.EventSource as IPlayable;

        private static void Reveal(Spell secret, Controller me) => RevealSecret(secret);

        internal static void Apply(Action<int, string, Action<Card>> register)
        {
            var R = new Remix2019Registrar(register);
            var anyMinion = Targets((PlayReq.REQ_TARGET_TO_PLAY, 0), (PlayReq.REQ_MINION_TARGET, 0));

            // Outland.
            register(57546, "BT_292", HandOfAdal.Configure);
            R.Card(56377, "BT_701", new Power());
            R.Card(56820, "BT_156", new Power(), card => card.Dormant = new DormantDefinition(2, "BT_737e"));
            R.Card(57950, "BT_072", Cry((game, me, source, target) =>
            {
                if (target is ICharacter chilled) chilled.IsFrozen = true;
                for (int i = 0; i < 2; i++) Summon(game, me, source, Cards.FromId("CS2_033"));
            }), Targets((PlayReq.REQ_TARGET_TO_PLAY, 0), (PlayReq.REQ_ENEMY_TARGET, 0)));
            R.Card(56507, "BT_120", Cry((game, me, source, target) =>
            {
                if (!(source is Minion fighter) || !(target is Minion rival)) return;
                for (int round = 0; round < 30 && fighter.Zone == me.BoardZone && !fighter.ToBeDestroyed
                    && rival.Zone == rival.Controller.BoardZone && !rival.ToBeDestroyed
                    && (fighter.AttackDamage > 0 || rival.AttackDamage > 0); round++)
                {
                    ForceAttack(fighter, rival);
                    game.DeathProcessingAndAuraUpdate();
                }
            }), Targets((PlayReq.REQ_TARGET_IF_AVAILABLE, 0), (PlayReq.REQ_MINION_TARGET, 0),
                (PlayReq.REQ_ENEMY_TARGET, 0)));
            R.Card(56398, "BT_201", new Power { DeathrattleTask = Do((game, me, source, target) =>
            {
                int hits = source is Minion m ? m.AttackDamage : 0;
                for (int i = 0; i < hits; i++)
                {
                    var foes = new ICharacter[] { me.Opponent.Hero }
                        .Concat(Foes(me).Where(f => !f.ToBeDestroyed && f.Health > 0)).ToArray();
                    Damage(source, Pick(game, foes), 1);
                }
            }) });

            // Scholomance.
            R.Card(59164, "SCH_507", Cry((game, me, source, target) => Lesson(game, me, source)));
            R.Token(63599, "SCH_507e", new Power { Trigger = new MultiTrigger(
                On(TriggerType.AFTER_PLAY_CARD, (game, me, source, target) =>
                {
                    var watch = (Enchantment)source;
                    if (PlayedEvent(game)?.Id != watch[GameTag.TAG_SCRIPT_DATA_ENT_1]) return;
                    var teacher = (IEntity)watch;
                    watch.Remove();
                    Lesson(game, me, teacher);
                }),
                On(TriggerType.TURN_END, (game, me, source, target) => ((Enchantment)source).Remove())) });
            R.Card(59726, "SCH_702", Cry((game, me, source, target) =>
            {
                bool edge = OutcastRules.PlayedFromEdge((IPlayable)source);
                var pair = Twin(game, me, source);
                if (pair == null || !edge) return;
                foreach (var demon in pair) Enchant(game, source, "SCH_702e", demon);
            }));
            R.Token(60209, "SCH_702e", new Power { Enchant = new Enchant(Effects.AttackHealth_N(1)) });
            // The same card as the Core set's printing; its tax is already registered.
            register(60043, "SCH_713", CultNeophyte.Configure);

            // Darkmoon.
            R.Card(61672, "DMF_079", Cry((game, me, source, target) =>
            {
                if (me.SecretZone.IsFull) return;
                var held = me.DeckZone.Where(c => c is Spell s && s.Card.IsSecret
                    && !me.SecretZone.Any(t => t.Card.IsSameCardAs(s.Card))).ToArray();
                if (held.Length == 0) return;
                var secret = Pick(game, held);
                me.SetasideZone.Add(me.DeckZone.Remove(secret));
                CastCopy(game, me, source, secret.Card);
            }));
            R.Card(61585, "DMF_107", new Power { Trigger = On(TriggerType.TURN_START, (game, me, source, target) =>
            {
                var secret = (Spell)source;
                // Still the Health and Armor the owner had when the opponent's turn began.
                if (me.Hero.DamageTakenThisTurn != 0 || game.CurrentPlayer != me) return;
                Reveal(secret, me);
                for (int i = 0; i < 3; i++) Generic.Draw(me);
            }) });
            R.Card(61154, "DMF_512", Cry((game, me, source, target) =>
            {
                me.Hero[GameTag.STEALTH] = 1;
                Grant(game, me, source, "DMF_512e");
            }));
            R.Token(61155, "DMF_512e", new Power { Trigger = On(TriggerType.TURN_START, (game, me, source, target) =>
            {
                me.Hero[GameTag.STEALTH] = 0;
                ((Enchantment)source).Remove();
            }) });
            R.Card(61169, "DMF_518", Cry((game, me, source, target) => (target as Minion)?.Destroy()), card =>
            {
                anyMinion(card);
                card.Power.Aura = new AdaptiveCostEffect(p => p.Controller.DeckZone
                    .Count(c => !p.Game.HistoryFacts.StartedInDeck(c.Id, p.Controller.Id)));
            });

            // Scrolls of Wonder and the Nathria mini-set.
            R.Card(86438, "NX2_001", Cry((game, me, source, target) =>
            {
                var pool = Remix2019.Pool(game, source, c => c.Type == CardType.SPELL && c.Class == CardClass.MAGE);
                for (int i = 0; i < 2 && pool.Length > 0 && !me.HandZone.IsFull; i++)
                {
                    var spell = Entity.FromCard(me, Pick(game, pool), creator: source);
                    me.HandZone.Add(spell);
                    Enchant(game, source, "NX2_001e", spell);
                }
            }));
            R.Token(92175, "NX2_001e", new Power { Enchant = new Enchant(Effects.ReduceCost(2)) });
            void DrawThree(Game game, Controller me, IEntity source)
            {
                for (int i = 0; i < 3; i++) Generic.Draw(me);
            }
            RemixNathria.Infused(R, 86508, "NX2_011", Cry((game, me, source, target) => DrawThree(game, me, source)),
                86509, new Power
                {
                    PowerTask = Do((game, me, source, target) => DrawThree(game, me, source)),
                    Aura = new AdaptiveCostEffect(p => p.Card.Cost - 1)
                });
            R.Card(90325, "NX2_032", new Power { DeathrattleTask = Do((game, me, source, target) =>
            {
                int mana = me.RemainingMana;
                me.UsedMana += mana;
                for (int i = 0; i < mana && !me.BoardZone.IsFull; i++)
                    Summon(game, me, source, Cards.FromId("NX2_032t"));
            }) });
            R.Keep(90326, "NX2_032t");

            // The Four Horsemen: each shuffles the other three back.
            var riders = new[] { (86725, "NX2_034"), (86727, "NX2_034t"), (86728, "NX2_034t1"), (86729, "NX2_034t2") };
            foreach (var (dbf, id) in riders)
                R.Card(dbf, id, new Power { DeathrattleTask = Do((game, me, source, target) =>
                {
                    var own = (IPlayable)source;
                    var died = me.GraveyardZone.Where(c => c is Minion).Select(c => c.Card).ToArray();
                    if (riders.Select(r => Cards.FromAssetId(r.Item1))
                        .All(rider => own.Card.IsSameCardAs(rider) || died.Any(card => card.IsSameCardAs(rider))))
                    {
                        me.Opponent.Hero.Destroy();
                        return;
                    }
                    // Only the first Horseman brings the rest; the later ones are already in the deck.
                    if (!own.Card.IsSameCardAs(Cards.FromAssetId(riders[0].Item1))) return;
                    foreach (var other in riders.Skip(1))
                        if (!me.DeckZone.IsFull)
                            Generic.InsertIntoDeck(me, Entity.FromCard(me, Cards.FromId(other.Item2), creator: source), null);
                }) });

            // Deadly healing: what is healed by this side also grows.
            R.Card(61946, "YOP_008", new Power { Trigger = On(TriggerType.HEAL, (game, me, source, target) =>
            {
                if (game.CurrentEventData?.EventSource?.Controller == me
                    && game.CurrentEventData.EventTarget is Minion healed && healed.Zone == healed.Controller.BoardZone)
                    Enchant(game, source, "YOP_008e", healed);
            }, TriggerSource.ALL) });
            R.Token(62794, "YOP_008e", new Power { Enchant = new Enchant(Effects.Health_N(2)) });
            R.Card(61945, "YOP_007", Cry((game, me, source, target) =>
            {
                foreach (var card in me.HandZone.Concat(me.DeckZone).Where(c => c != source
                    && (c.Card[(GameTag)1524] == 1 || c.Card[(GameTag)1551] == 1)).ToArray()) // Corrupt, Corrupted
                    Enchant(game, source, "YOP_007e", card);
            }));
            R.Token(67372, "YOP_007e", new Power { Enchant = new Enchant(Effects.ReduceCost(2)) });
        }

        private static void Lesson(Game game, Controller me, IEntity source)
        {
            var pool = ClassPool(game, source, me.HeroClass, c => c.Type == CardType.SPELL && c.Cost >= 1);
            Discover(game, me, source, pool, ChoiceAction.HAND, Do((g, c, s, found) =>
            {
                if (found == null) return;
                var watch = Grant(g, c, s, "SCH_507e");
                if (watch != null) watch[GameTag.TAG_SCRIPT_DATA_ENT_1] = found.Id;
            }));
        }

        private static IPlayable[] Twin(Game game, Controller me, IEntity source)
        {
            var demon = me.HandZone.Where(c => c is Minion m && m.IsRace(Race.DEMON)).OrderBy(c => c.Cost).FirstOrDefault();
            if (demon == null || me.HandZone.IsFull) return null;
            var copy = Entity.FromCard(me, demon.Card, creator: source);
            me.HandZone.Add(copy);
            return new[] { demon, copy };
        }
    }
}
