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
    // Voyage to the Sunken City and Alterac Valley: cards the earlier passes left out.
    internal static class RemixSunkenDeeds
    {
        private delegate void Act(Game game, Controller me, IEntity source, IPlayable target);

        // Herald of Shadows: "If you've cast a Shadow spell while holding this": its hand trigger marks it.
        private static bool ShadowWhileHeld(IEntity source) => ((IPlayable)source)[GameTag.TAG_SCRIPT_DATA_NUM_2] != 0;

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

        private static bool Borrowed(Controller me, Card card) =>
            card.Class != me.HeroClass && card.Class != CardClass.NEUTRAL;

        internal static void Apply(Action<int, string, Action<Card>> register)
        {
            var R = new Remix2019Registrar(register);

            R.Card(70221, "AV_123", new Power { HonorableKillTask = Do((game, me, source, target) => Grant(game, me, source, "AV_123e")) });
            R.Token(70222, "AV_123e", new Power
            {
                Aura = new Aura(AuraType.HEROPOWER, Effects.SetCost(0)),
                Trigger = On(TriggerType.INSPIRE, (game, me, source, target) => ((Enchantment)source).Remove())
            });

            R.Card(67243, "AV_226", new Power { Trigger = On(TriggerType.CAST_SPELL, (game, me, source, target) =>
            {
                var secret = (Spell)source;
                if (!(game.CurrentEventData?.EventSource is Spell spell) || secret.IsCountered || spell.IsCountered) return;
                Reveal(secret, me);
                spell.IsCountered = true;
                var back = AddBack(spell.Controller, source, spell.Card);
                if (back != null) back.Cost = back.Cost + 1;
            }, TriggerSource.ENEMY) });
            R.Card(70011, "AV_283", Cry((game, me, source, target) =>
            {
                int left = 20;
                for (int i = 0; i < 12 && left > 0 && game.State == State.RUNNING && me.Choice == null; i++)
                {
                    var pool = Remix2019.Pool(game, source, c => c.Type == CardType.SPELL && c.Class == CardClass.MAGE
                        && c.Cost > 0 && c.Cost <= left);
                    if (pool.Length == 0) break;
                    var spell = Pick(game, pool);
                    left -= spell.Cost;
                    CastCopy(game, me, source, spell);
                }
            }));
            R.Card(67825, "AV_317", Cry((game, me, source, target) =>
            {
                var dead = me.GraveyardZone.Where(c => c is Minion m && m.HasDeathrattle && m.ToBeDestroyed).ToArray();
                if (dead.Length == 0) return;
                var choices = Some(game, dead.Select(c => c.Card).Distinct(SabberStoneCore.Identity.CardIdentity.Comparer).ToArray(), 3);
                Discover(game, me, source, choices, ChoiceAction.HAND, Do((g, c, s, shown) =>
                {
                    if (shown == null) return;
                    var donor = c.GraveyardZone.LastOrDefault(d => d != shown && d.Card == shown.Card);
                    if (shown.Zone == c.HandZone) c.GraveyardZone.Add(c.HandZone.Remove(shown));
                    if (donor == null) return;
                    foreach (var friend in Mine(c)) PayloadRules.GainDeathrattles(friend, donor, "DRG_031e");
                }));
            }));
            R.Card(70523, "AV_403", Cry((game, me, source, target) =>
            {
                Card Stranger()
                {
                    var pool = Remix2019.Pool(game, source, c => c.Type == CardType.MINION && Borrowed(me, c));
                    return pool.Length == 0 ? null : Pick(game, pool);
                }
                foreach (var held in me.HandZone.Where(c => c is Minion && c != source).ToArray())
                {
                    var card = Stranger();
                    if (card == null) break;
                    var changed = Generic.ChangeEntityBlock.Invoke(me, held, card, false);
                    changed.Cost = Math.Max(0, changed.Cost - 2);
                }
                foreach (var stored in me.DeckZone.Where(c => c is Minion).ToArray())
                {
                    var card = Stranger();
                    if (card == null) break;
                    var changed = Generic.ChangeEntityBlock.Invoke(me, stored, card, false);
                    changed.Cost = Math.Max(0, changed.Cost - 2);
                }
            }));
            R.Card(70636, "AV_405", Cry((game, me, source, target) =>
            {
                var strangers = me.PlayHistory.Where(e => e.SourceId != source.Id && Borrowed(me, e.SourceCard))
                    .Select(e => e.SourceCard).ToArray();
                foreach (var card in Some(game, strangers, 5))
                {
                    if (game.State != State.RUNNING || me.Choice != null) break;
                    if (card.Type == CardType.SPELL) CastCopy(game, me, source, card);
                    else if (card.Type == CardType.MINION) Summon(game, me, source, card);
                }
            }));
            R.Card(76041, "AV_601", new Power { Trigger = On(TriggerType.AFTER_PLAY_MINION, (game, me, source, target) =>
            {
                if (!(game.CurrentEventData?.EventSource is Minion played) || played == source || !played.HasDeathrattle
                    || !(source is Minion mimic) || mimic.Zone != me.BoardZone) return;
                var changed = (Minion)Generic.ChangeEntityBlock.Invoke(me, mimic, played.Card, false);
                changed[GameTag.ATK] = 2;
                changed.BaseHealth = 2;
                changed.Damage = 0;
                GainRush(changed);
            }) });

            R.Card(71705, "TSC_020", Cry((game, me, source, target) =>
            {
                var mine = me.HandZone.Where(c => c is Spell).ToArray();
                var theirs = me.Opponent.HandZone.Where(c => c is Spell).ToArray();
                if (mine.Length == 0 || theirs.Length == 0) return;
                var a = Pick(game, mine);
                var b = Pick(game, theirs);
                int first = a.Cost, second = b.Cost;
                a.Cost = second;
                b.Cost = first;
            }));
            register(73462, "TSC_650", CoreFlipperFriends.Configure);
            R.Card(72340, "TSC_929", new Power { Trigger = On(TriggerType.DEATH, (game, me, source, target) =>
            {
                var secret = (Spell)source;
                if (!(target is Minion dead) || secret.IsCountered
                    || game.CurrentPlayer == me || me.BoardZone.IsFull) return;
                Reveal(secret, me);
                var copy = Summon(game, me, source, dead.Card);
                if (copy != null) DormantRules.Make(copy, 1, null, source);
            }) });

            bool Rattler(IPlayable card) => card is Minion m && m.HasDeathrattle;
            R.Card(76259, "TID_078", Cry((game, me, source, target) => Grant(game, me, source, "TID_078e")));
            R.Token(89054, "TID_078e", new Power
            {
                Aura = new Aura(AuraType.HAND, Effects.ReduceCost(1)) { Condition = new SelfCondition(Rattler) },
                Trigger = On(TriggerType.AFTER_PLAY_MINION, (game, me, source, target) =>
                {
                    if (!(game.CurrentEventData?.EventSource is Minion played) || !played.HasDeathrattle) return;
                    ((Enchantment)source).Remove();
                    if (played.Zone == me.BoardZone) played.Destroy();
                })
            });
            R.Card(76261, "TID_080", new Power { Trigger = new MultiTrigger(
                On(TriggerType.ATTACK, (game, me, source, target) =>
                {
                    ((Minion)source)[GameTag.IMMUNE_WHILE_ATTACKING] = 1;
                    Enchant(game, source, "TID_080e2", (IPlayable)source);
                }, TriggerSource.SELF),
                On(TriggerType.AFTER_ATTACK, (game, me, source, target) =>
                {
                    foreach (var boost in ((Minion)source).AppliedEnchantments?
                        .Where(e => e.Card.IsSameCardAs(Cards.FromAssetId(79989))).ToArray()
                        ?? Array.Empty<Enchantment>()) boost.Remove();
                }, TriggerSource.SELF)) });
            R.Token(79989, "TID_080e2", new Power { Enchant = new Enchant(Effects.Attack_N(3)) });
            R.Card(75555, "TID_707", new Power { DeathrattleTask = Do((game, me, source, target) =>
            {
                var pool = Remix2019.Pool(game, source, c => c.Type == CardType.SPELL && c.Class == CardClass.MAGE
                    && School(c, 1));
                for (int i = 0; i < 2 && pool.Length > 0 && !me.HandZone.IsFull; i++)
                {
                    var spell = Entity.FromCard(me, Pick(game, pool), creator: source);
                    me.HandZone.Add(spell);
                    TemporaryRules.Make(spell);
                }
            }) });
            R.Card(75633, "TID_715", Cry((game, me, source, target) =>
            {
                var pool = Remix2019.Pool(game, source, c => c.Type == CardType.MINION && c.ColossalAppendageIds != null);
                if (pool.Length == 0) return;
                var mine = AddBack(me, source, Pick(game, pool));
                if (mine != null) mine.Cost = Math.Max(0, mine.Cost - 2);
                AddBack(me.Opponent, source, Pick(game, pool));
            }));
            R.Card(73445, "TID_717", new Power
            {
                PowerTask = Do((game, me, source, target) =>
                {
                    if (!(target is Minion victim) || !ShadowWhileHeld(source)) return;
                    Damage(source, victim, 2);
                    if (source is Minion drinker) Buff(game, source, drinker, 0, 2);
                }),
                // "While holding this": marked when a Shadow spell is cast with it in hand.
                Trigger = new Trigger(TriggerType.CAST_SPELL)
                {
                    TriggerActivation = TriggerActivation.HAND,
                    TriggerSource = TriggerSource.FRIENDLY,
                    SingleTask = Do((game, me, source, target) =>
                    {
                        if (PlayedEvent(game) is Spell spell && School(spell.Card, 6))
                            source[GameTag.TAG_SCRIPT_DATA_NUM_2] = 1;
                    })
                }
            }, RemixKit.GlowsWhen(ShadowWhileHeld, Targets((PlayReq.REQ_TARGET_IF_AVAILABLE, 0), (PlayReq.REQ_MINION_TARGET, 0))));
        }

        // A card put into a hand, returned so its cost can be changed; nothing when the hand is full.
        private static IPlayable AddBack(Controller owner, IEntity source, Card card)
        {
            if (owner.HandZone.IsFull) return null;
            var made = Entity.FromCard(owner, card, creator: source);
            owner.HandZone.Add(made);
            return made;
        }
    }
}
