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
    // More one-off cards, each with a behavior check.
    internal static class RemixFourthOdds
    {
        // Boxed marks the minions a box holds.
        private const GameTag Boxed = (GameTag)33338;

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

        private static IPlayable Hold(Controller owner, IEntity source, Card card)
        {
            if (owner.HandZone.IsFull) return null;
            var made = Entity.FromCard(owner, card, creator: source);
            owner.HandZone.Add(made);
            return made;
        }

        private static void Rattle(IPlayable card)
        {
            if (card?.Power?.DeathrattleTask != null) card.ActivateTask(PowerActivation.DEATHRATTLE);
        }

        private static Action<Card> AnyMinion => Targets((PlayReq.REQ_TARGET_TO_PLAY, 0), (PlayReq.REQ_MINION_TARGET, 0));

        internal static void Apply(Action<int, string, Action<Card>> register)
        {
            var R = new Remix2019Registrar(register);

            // Comes back once five friendly minions have died after it.
            R.Card(64970, "SW_323", new Power { DeathrattleTask = Do((game, me, source, target) =>
                Grant(game, me, source, "SW_323e")) });
            R.Token(64982, "SW_323e", new Power { Trigger = On(TriggerType.DEATH, (game, me, source, target) =>
            {
                var wait = (Enchantment)source;
                if (!(target is Minion)) return; // friendly minions; a weapon's death also raises DEATH
                int fallen = ++wait[GameTag.TAG_SCRIPT_DATA_NUM_1]; // granted after its own death was announced
                DormantRules.Count(wait, fallen);
                if (fallen < 5) return;
                if (me.BoardZone.IsFull) return;
                Summon(game, me, wait, Cards.FromAssetId(64970));
                wait.Remove();
            }) });

            R.Card(71293, "ONY_031", Cry((game, me, source, target) =>
            {
                for (int i = 0; i < 5; i++) Draw(game, me, c => true, Rattle);
            }));
            R.Card(64390, "SW_440", Cry((game, me, source, target) =>
            {
                var pool = DiscoverPool(game, source, me.HeroClass,
                    c => c.Type == CardType.MINION && c[GameTag.DEATHRATTLE] == 1);
                Discover(game, me, source, pool, ChoiceAction.HAND, Do((g, c, s, found) =>
                {
                    if (found != null && c.RemainingMana >= found.Cost) Rattle(found);
                }));
            }));

            R.Card(104852, "TOY_524", new Power
            {
                PowerTask = Do((game, me, source, target) =>
                    Draw(game, me, c => c is Minion m && m.IsRace(Race.DEMON),
                        demon => source[GameTag.TAG_SCRIPT_DATA_ENT_1] = demon.Id)),
                DeathrattleTask = Do((game, me, source, target) =>
                {
                    var demon = me.HandZone.FirstOrDefault(c => c.Id == source[GameTag.TAG_SCRIPT_DATA_ENT_1]);
                    if (!(demon is Minion swapped) || me.BoardZone.IsFull) return;
                    var keeper = ((IPlayable)source).Card;
                    me.HandZone.Remove(swapped);
                    Generic.SummonBlock.Invoke(game, swapped, -1, source);
                    Hold(me, source, keeper);
                })
            });

            // One turn to play the cursed card.
            R.Card(56114, "YOD_027", Cry((game, me, source, target) =>
            {
                var theirs = me.Opponent.HandZone.Where(c => c.Cost <= me.Opponent.BaseMana + 1).ToArray();
                if (theirs.Length == 0) return;
                var curse = Grant(game, me, source, "YOD_027e");
                if (curse != null) curse[GameTag.TAG_SCRIPT_DATA_ENT_1] = Pick(game, theirs).Id;
            }));
            R.Token(56115, "YOD_027e", new Power { Trigger = On(TriggerType.TURN_START, (game, me, source, target) =>
            {
                var curse = (Enchantment)source;
                var owner = me.Opponent;
                var held = owner.HandZone.FirstOrDefault(c => c.Id == curse[GameTag.TAG_SCRIPT_DATA_ENT_1]);
                if (held != null) owner.SetasideZone.Add(owner.HandZone.Remove(held));
                curse.Remove();
            }) });

            // Every minion goes into a box in the opponent's deck; whoever plays the box gets them.
            R.Card(105472, "TOY_879", Cry((game, me, source, target) =>
            {
                var owner = me.Opponent;
                if (owner.DeckZone.IsFull) return;
                var box = Entity.FromCard(owner, Cards.FromId("TOY_879t"), creator: source);
                foreach (var minion in AllMinions(game).Where(m => !m.ToBeDestroyed).ToArray())
                {
                    var side = minion.Controller;
                    int stored = minion.Card.AssetId;
                    side.SetasideZone.Add(side.BoardZone.Remove(minion));
                    var copy = Entity.FromCard(owner, Cards.FromAssetId(stored), creator: source);
                    owner.SetasideZone.Add(copy);
                    copy[Boxed] = box.Id;
                }
                Generic.ShuffleIntoDeck(owner, source, box);
            }));
            R.Card(108611, "TOY_879t", Cry((game, me, source, target) =>
            {
                foreach (var card in me.SetasideZone.Where(c => c[Boxed] == source.Id).ToArray())
                {
                    card[Boxed] = 0;
                    if (!me.HandZone.IsFull) me.HandZone.Add(me.SetasideZone.Remove(card));
                }
            }));

            // Mimiron's Gadgets.
            R.Card(97078, "TTN_920", new Power { Trigger = On(TriggerType.AFTER_PLAY_CARD, (game, me, source, target) =>
            {
                if (target is Minion mech && mech != source && mech.IsRace(Race.MECHANICAL))
                    Hold(me, source, Cards.FromId(Pick(game, new[]
                        { "TTN_920t5", "TTN_920t6", "TTN_920t7", "TTN_920t8", "TTN_920t9", "TTN_920t10" })));
            }) });
            R.Card(97690, "TTN_920t5", Cry((game, me, source, target) => Grant(game, me, source, "TTN_920e3")));
            R.Token(97716, "TTN_920e3", new Power
            {
                Aura = new Aura(AuraType.HAND, Effects.ReduceCost(2)),
                Trigger = new MultiTrigger(
                    On(TriggerType.AFTER_PLAY_CARD, (game, me, source, target) => ((Enchantment)source).Remove()),
                    On(TriggerType.TURN_END, (game, me, source, target) => ((Enchantment)source).Remove()))
            });
            R.Card(97691, "TTN_920t6", new Power
            {
                PowerTask = Do((game, me, source, target) =>
                {
                    if (!(target is Minion friend)) return;
                    Enchant(game, source, "TTN_920e1", friend);
                    Enchant(game, source, "TTN_920t6e1", friend);
                    friend[GameTag.STEALTH] = 1;
                })
            }, Targets((PlayReq.REQ_TARGET_TO_PLAY, 0), (PlayReq.REQ_MINION_TARGET, 0),
                (PlayReq.REQ_FRIENDLY_TARGET, 0)));
            R.Token(97714, "TTN_920e1", new Power { Enchant = new Enchant(Effects.Attack_N(3)) });
            R.Token(105053, "TTN_920t6e1", new Power { Trigger = On(TriggerType.TURN_START, (game, me, source, target) =>
            {
                var cloak = (Enchantment)source;
                if (cloak.Target is Minion shown) shown[GameTag.STEALTH] = 0;
                cloak.Remove();
            }) });
            R.Card(97692, "TTN_920t7", new Power
            {
                // The second minion is a random other one.
                PowerTask = Do((game, me, source, target) =>
                {
                    if (!(target is Minion first)) return;
                    var others = AllMinions(game).Where(m => m != first && !m.ToBeDestroyed).ToArray();
                    if (others.Length == 0) return;
                    var second = Pick(game, others);
                    int attack = first.AttackDamage, health = first.Health;
                    first.AttackDamage = second.AttackDamage;
                    first.BaseHealth = second.Health;
                    first.Damage = 0;
                    second.AttackDamage = attack;
                    second.BaseHealth = health;
                    second.Damage = 0;
                })
            }, AnyMinion);
            R.Card(97693, "TTN_920t8", new Power
            {
                PowerTask = Do((game, me, source, target) =>
                {
                    if (!(target is Minion kept)) return;
                    kept[GameTag.TAUNT] = 1;
                    kept[GameTag.DIVINE_SHIELD] = 1;
                })
            }, AnyMinion);
            R.Card(97694, "TTN_920t9", new Power
            {
                PowerTask = Do((game, me, source, target) =>
                {
                    if (!(target is Minion gone) || gone.Zone != gone.Controller.BoardZone) return;
                    Generic.ReturnToHandBlock.Invoke(gone.Controller, gone);
                })
            }, AnyMinion);
            R.Card(97695, "TTN_920t10", new Power
            {
                PowerTask = Do((game, me, source, target) =>
                {
                    if (target is ICharacter hit) Damage(source, hit, 3, spell: true);
                })
            }, Targets((PlayReq.REQ_TARGET_TO_PLAY, 0)));

            // A Pirate or a Stealth minion replaces a minion in each hand.
            R.Card(63359, "WC_017", Cry((game, me, source, target) =>
            {
                var pool = Remix2019.Pool(game, source, c => c.Type == CardType.MINION
                    && (c.IsRace(Race.PIRATE) || c[GameTag.STEALTH] == 1));
                if (pool.Length == 0) return;
                foreach (var side in new[] { me, me.Opponent })
                {
                    var held = side.HandZone.Where(c => c is Minion).ToArray();
                    if (held.Length > 0) Generic.ChangeEntityBlock.Invoke(side, Pick(game, held), Pick(game, pool), false);
                }
            }));

            // What the Spellburst's spell destroys comes back on this side.
            R.Card(58931, "SCH_224", new Power { Trigger = new MultiTrigger(
                On(TriggerType.CAST_SPELL, (game, me, source, target) =>
                    source[GameTag.TAG_SCRIPT_DATA_NUM_1] = me.GraveyardZone.Count(c => c is Minion) + 1
                        + me.Opponent.GraveyardZone.Count(c => c is Minion) * 1000),
                On(TriggerType.AFTER_CAST, (game, me, source, target) =>
                {
                    int mark = source[GameTag.TAG_SCRIPT_DATA_NUM_1];
                    if (mark == 0 || source[GameTag.TAG_SCRIPT_DATA_NUM_2] != 0) return;
                    source[GameTag.TAG_SCRIPT_DATA_NUM_2] = 1;
                    source[Presentation.ClientTags.Spellburst] = 0; // its icon flashes and goes out (OnSpellburst)
                    var dead = me.GraveyardZone.Where(c => c is Minion).Skip(mark % 1000 - 1)
                        .Concat(me.Opponent.GraveyardZone.Where(c => c is Minion).Skip(mark / 1000))
                        .Select(c => c.Card).ToArray();
                    foreach (var card in dead)
                        if (!me.BoardZone.IsFull) Summon(game, me, source, card);
                })) });

            // Secrets become Soldiers, and Secrets again when the Soldiers die.
            R.Card(62976, "BAR_879", Cry((game, me, source, target) =>
            {
                foreach (var secret in me.SecretZone.Where(s => !s.IsQuest).ToArray())
                {
                    if (me.BoardZone.IsFull) return;
                    int held = secret.Card.AssetId;
                    me.SetasideZone.Add(me.SecretZone.Remove(secret));
                    var soldier = Summon(game, me, source, Cards.FromId("BAR_879t"));
                    if (soldier == null) return;
                    soldier[GameTag.TAG_SCRIPT_DATA_NUM_1] = held;
                    soldier[GameTag.DEATHRATTLE] = 1;
                }
            }));
            R.Token(63327, "BAR_879t", new Power { DeathrattleTask = Do((game, me, source, target) =>
            {
                int held = source[GameTag.TAG_SCRIPT_DATA_NUM_1];
                if (held == 0 || me.SecretZone.IsFull) return;
                var card = Cards.FromAssetId(held);
                // PlaceSecret arms its trigger: a Secret added to the zone as it is never goes off.
                if (!me.SecretZone.Any(s => s.Card.IsSameCardAs(card)))
                    ComplexTask.PlaceSecret((Spell)Entity.FromCard(me, card, creator: source));
            }) });
        }
    }
}
