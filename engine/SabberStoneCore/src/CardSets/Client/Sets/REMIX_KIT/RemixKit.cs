using System;
using System.Collections.Generic;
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

namespace SabberStoneCore.CardSets.Client.Sets
{
    // Helpers shared by the remix's 2020+ expansion modules.
    internal static partial class RemixKit
    {
        private const GameTag Spellburst = (GameTag)1427;

        internal static bool IsMinion(Card c) => c.Type == CardType.MINION;
        internal static bool IsSpell(Card c) => c.Type == CardType.SPELL;
        internal static bool School(Card c, int school) => IsSpell(c) && c[GameTag.SPELL_SCHOOL] == school;
        internal const int Fire = 2, Frost = 3, Nature = 4, Holy = 5, Shadow = 6;
        // Heroes of StarCraft factions, read from the card's faction tag. The id prefix ("SC_0", "SC_7") also took in
        // enchantments and faction-less cards (SC_013) and missed the Archon.
        internal static bool Zerg(Card c) => c[(GameTag)3457] == 1;
        internal static bool Protoss(Card c) => c[(GameTag)3469] == 1;

        /// <summary>An Imp: a Demon with the word "Imp" in its name (Flame Imp, Imp-oster, Imprisoned Scrap Imp; not Imprisoned
        /// Felmaw or Impcaster). The one test for every "Imp" card.</summary>
        internal static bool IsImp(Card c) => c.Type == CardType.MINION && c.IsRace(Race.DEMON) && c.Name != null
            && System.Text.RegularExpressions.Regex.IsMatch(c.Name, @"\bImp\b");

        /// <summary>"If your deck started with no duplicates": the deck the player began the match with (Controller.DeckCards,
        /// the definition list kept from setup), so cards shuffled in or drawn during the match do not change it. Reprints are
        /// the same card. "If your deck has no duplicates" (Reno Jackson, Zephrys) is SelfCondition.IsNoDupeInDeck, the deck
        /// as it is now. These cards' effects and their hand glow (GlowsWhenStartedUnique) read this one rule.</summary>
        internal static bool StartedUnique(Controller me) =>
            me.DeckCards.Distinct(SabberStoneCore.Identity.CardIdentity.Comparer).Count() == me.DeckCards.Count;

        internal static bool StartedUniqueGlow(IPlayable source) => StartedUnique(source.Controller);

        /// <summary>Registers the hand glow of a "deck started with no duplicates" card.</summary>
        internal static void GlowsWhenStartedUnique(Card card) => card.PoweredUpWhen(StartedUniqueGlow);

        internal static Minion[] Mine(Controller c) => c.BoardZone.Interactable.ToArray();
        internal static Minion[] Foes(Controller c) => c.Opponent.BoardZone.Interactable.Where(m => m.Health > 0).ToArray();

        // Draws a random card of the deck that matches, if there is one.
        // Equips a weapon from an effect. Hero.AddWeapon alone leaves its trigger and aura off.
        internal static void Equip(Controller owner, Weapon weapon)
        {
            weapon.Card.Power?.Aura?.Activate(weapon);
            weapon.Card.Power?.Trigger?.Activate(weapon);
            owner.Hero.AddWeapon(weapon);
        }

        // "It attacks": a forced attack, which a minion summoned this turn makes too.
        internal static void ForceAttack(ICharacter attacker, ICharacter defender)
        {
            if (attacker.IsDead || defender.IsDead) return; // dead (0 Health) but not yet removed
            Adventures.DungeonRun.BossHelpers.ForcedAttack(attacker, defender);
        }

        internal static void Draw(Game game, Controller controller, Func<IPlayable, bool> match, Action<IPlayable> drawn = null)
        {
            var found = controller.DeckZone.Where(match).ToArray();
            if (found.Length == 0) return;
            var card = Generic.Draw(controller, Pick(game, found));
            if (card != null) drawn?.Invoke(card);
        }

        // "At the start of your turn".
        internal static void AtStart(Remix2019Registrar R, int dbf, string id, Action<Game, Controller, IEntity> run) =>
            R.Card(dbf, id, new Power { Trigger = new Trigger(TriggerType.TURN_START)
            {
                TriggerSource = TriggerSource.FRIENDLY,
                SingleTask = Run((game, controller, source, target, stack) => run(game, controller, source))
            } });

        // Frenzy: the first time this minion survives damage. Spending it clears FRENZY inside its own activation, as retail
        // does: the client's Frenzy bauble follows the tag, and the transport keys the activation burst on that clear
        // (NativeMatch.MarkTriggerKeyword).
        internal static Trigger Frenzy(Action<Game, Controller, Minion> run) => new Trigger(TriggerType.TAKE_DAMAGE)
        {
            TriggerSource = TriggerSource.SELF,
            RemoveAfterTriggered = true,
            SingleTask = Run((game, controller, source, target, stack) =>
            {
                if (!(source is Minion me) || me.Health <= 0 || me.ToBeDestroyed) return;
                me[FrenzyTag] = 0;
                run(game, controller, me);
            })
        };
        private const GameTag FrenzyTag = (GameTag)1637;

        /// <summary>A remix Secret that goes off: it is revealed (REVEALED, the SECRET_REVEALED event that "after a friendly
        /// Secret is revealed" cards and revealed-Secret counters read) and goes to the graveyard, like ComplexTask.Secret.</summary>
        internal static void RevealSecret(Spell secret)
        {
            var me = secret.Controller;
            secret.IsExhausted = true;
            secret[GameTag.REVEALED] = 1;
            me.GraveyardZone.Add(me.SecretZone.Remove(secret));
            me.Game.TriggerManager.OnSecretRevealedTrigger(secret);
        }

        /// <summary>The player's Secrets that have triggered this game: revealed ones in the graveyard (RevealSecret and the
        /// engine's Secret trigger set REVEALED). A Secret destroyed or discarded unrevealed does not count.</summary>
        internal static IPlayable[] RevealedSecrets(Controller me) =>
            me.GraveyardZone.Where(c => c.Card.IsSecret && c[GameTag.REVEALED] == 1).ToArray();

        /// <summary>"+N Durability" for a weapon, damaged or not. Weapon.Durability reads DURABILITY - DAMAGE but its setter
        /// writes DURABILITY, so `Durability += n` on a damaged weapon lost the gain (or broke the weapon).</summary>
        internal static void GainDurability(IPlayable weapon, int amount)
        {
            if (weapon != null) weapon[GameTag.DURABILITY] += amount;
        }

        /// <summary>"Unlock your Overloaded Mana Crystals", as Lava Shock does: clears the locked and the owed Overload and
        /// returns how many crystals that was. RemainingMana already subtracts OverloadLocked, so taking the locked crystals
        /// off UsedMana as well handed them back twice.</summary>
        internal static int UnlockOverload(Controller me)
        {
            int crystals = me.OverloadLocked + me.OverloadOwed;
            me.OverloadLocked = 0;
            me.OverloadOwed = 0;
            return crystals;
        }

        /// <summary>Rush or Charge given to a minion: the keyword and the readiness it brings (a minion that entered this turn can
        /// attack minions, or anything with Charge), as an enchantment's keyword does. A bare RUSH/CHARGE tag left a minion
        /// played this turn exhausted, and clearing IsExhausted by hand let a Rush minion hit the hero or attack twice.</summary>
        internal static void GainRush(Minion minion)
        {
            using var cue = minion.Game.History ? minion.Game.PowerHistory.Visual(minion.Game, Presentation.VisualPhase.BoardBuff, target: minion) : null;
            minion.IsRush = true;
            minion.UpdateAttackReadinessAfterKeywordGain();
        }

        internal static void GainCharge(Minion minion)
        {
            minion.HasCharge = true;
            minion.UpdateAttackReadinessAfterKeywordGain();
        }

        /// <summary>A keyword given by tag (random bonus keywords, Magnetize): Rush and Charge go through GainRush and
        /// GainCharge so they bring their attack readiness; any other keyword is set.</summary>
        internal static void GainKeyword(Minion minion, GameTag keyword)
        {
            if (keyword == GameTag.RUSH) GainRush(minion);
            else if (keyword == GameTag.CHARGE) GainCharge(minion);
            else minion[keyword] = 1;
        }

        /// <summary>The enchantment every remix "+X/+Y" without a card of its own lands as: one client enchantment ("Blessed",
        /// "Increased stats.") that carries the totals in TAG_SCRIPT_DATA_NUM_1/2 (Enchants.AddAttackHealthScriptTag).</summary>
        internal const string Increased = "BGS_009e";
        private const string IncreasedAttack = "BRM_012e";

        /// <summary>remix 8.45: +attack/+health as ONE enchantment with the totals. It used to be one borrowed +1 enchantment
        /// per point (BAR_061e "Privateering" and BAR_315e4 "Dazed"), so Zok's Quilboar showed thirteen "Dazed" in its tooltip.
        /// A buff that grows with a count is one call with the count, never a loop of +1/+1.</summary>
        internal static void Buff(Game game, IEntity source, IPlayable target, int attack, int health)
        {
            attack = Math.Max(0, attack); health = Math.Max(0, health);
            if (attack == 0 && health == 0 || target == null) return;
            // A weapon has Durability in place of Health, and its own "Increased Attack.": the Health effect throws on one, 0 included.
            if (target is Weapon weapon)
            {
                if (attack > 0) Generic.AddEnchantmentBlock(game, Cards.FromId(IncreasedAttack), (IPlayable)source, weapon, attack);
                if (health > 0) GainDurability(weapon, health);
                return;
            }
            Generic.AddEnchantmentBlock(game, Cards.FromId(Increased), (IPlayable)source, target, attack, health);
        }

        // remix 8.55: a buff on a minion its own spell just summoned, when the spell's effect is the buff's. Without a TARGET the client
        // takes the targets from the stat changes before the minion is on the board, and the effect starts where its card was made.
        // Not for a spell whose effect is the spawn itself: that one has to find the minion before it appears.
        internal static void BuffSummoned(Game game, IEntity source, IPlayable target, int attack, int health)
        {
            if (game.History) game.PowerHistory.HitTarget(target.Id);
            Buff(game, source, target, attack, health);
        }

        /// <summary>Casts a copy of a spell. A Choose One spell is cast with `chooseOne` (the option it was played with, see
        /// PlayedOption), a random option when there is none, or both options under Choose Both (see SettleChoice); cast with
        /// option 0, a Choose One spell fell back to its parent's empty power and did nothing. The target is chosen for the
        /// option that is cast: `prefer` when it is legal, else a random legal one.</summary>
        internal static void CastCopy(Game game, Controller controller, IEntity source, Card card, int chooseOne = 0,
            bool chooseBoth = false, ICharacter prefer = null)
        {
            var spell = (Spell)Entity.FromCard(controller, card, creator: source);
            var aimBy = SettleChoice(game, spell, ref chooseOne, chooseBoth);
            ICharacter aim = null;
            if (aimBy.Card.RequiresTarget || aimBy.Card.RequiresTargetIfAvailable)
            {
                var targets = aimBy.ValidPlayTargets.ToArray();
                if (targets.Length == 0 && aimBy.Card.RequiresTarget && !(spell.ChooseOne && Generic.UsesChooseBoth(spell))) return;
                if (targets.Length > 0) aim = prefer != null && targets.Contains(prefer) ? prefer : Pick(game, targets);
            }
            Generic.CastSpell.Invoke(controller, game, spell, aim, chooseOne);
        }

        /// <summary>Settles the Choose One option a copy (spell or minion) is played with and returns the playable whose
        /// targets that play uses. `chooseOne` keeps a valid option (1..n) and becomes a random one otherwise; `chooseBoth`
        /// gives the copy Choose Both. Under Choose Both the targets are those of the option that needs one. A card without
        /// Choose One gets option 0 and aims for itself.</summary>
        internal static IPlayable SettleChoice(Game game, IPlayable copy, ref int chooseOne, bool chooseBoth)
        {
            if (!copy.ChooseOne || copy.ChooseOnePlayables == null || copy.ChooseOnePlayables.Length == 0)
            {
                chooseOne = 0;
                return copy;
            }
            if (chooseBoth) copy[GameTag.CHOOSE_BOTH] = 1;
            if (chooseOne < 1 || chooseOne > copy.ChooseOnePlayables.Length)
                chooseOne = game.Random.Next(1, copy.ChooseOnePlayables.Length + 1);
            if (!Generic.UsesChooseBoth(copy)) return copy.ChooseOnePlayables[chooseOne - 1];
            return copy.ChooseOnePlayables.FirstOrDefault(o => o.Card.RequiresTarget || o.Card.RequiresTargetIfAvailable) ?? copy;
        }

        /// <summary>The Choose One option `owner` played the card `entityId` with (1 or 2), or 0 when it was not played
        /// from hand or had no option; `both` when that card resolves both options (its own or its owner's Choose Both).</summary>
        internal static int PlayedOption(Controller owner, int entityId, out bool both)
        {
            both = owner.Game.IdEntityDic.TryGetValue(entityId, out var played) && played is IPlayable p && p.ChooseOne
                && Generic.UsesChooseBoth(p, owner);
            for (int i = owner.PlayHistory.Count - 1; i >= 0; i--)
                if (owner.PlayHistory[i].SourceId == entityId) return Math.Max(0, owner.PlayHistory[i].SubOption);
            return 0;
        }

        internal static ISimpleTask Run(Action<Game, Controller, IEntity, IPlayable, TaskStack> run) => new CustomTask(run);

        /// <summary>"Your opponent's [cards] cost (N) more": an enchantment a card puts on its opponent belongs to the player who
        /// put it there (Generic.AddEnchantmentBlock), so its aura reads the opponent's hand (OP_HAND) and it ends at the end of
        /// the opponent's turn, or with the opponent's next such card (nextOnly: the trigger that spends it).</summary>
        internal static Power OpponentCostsMore(int amount, SelfCondition which, TriggerType? nextOnly = null) => new Power
        {
            Aura = new Aura(AuraType.OP_HAND, Effects.AddCost(amount))
            {
                Condition = which,
                RemoveTrigger = nextOnly is TriggerType spent ? (spent, which) : (TriggerType.TURN_END, SelfCondition.IsOpTurn)
            }
        };

        /// <summary>"Costs (1)." for good. ETC_079e and DMF_071e say "this turn" and leave at its end: never borrow those for a card
        /// whose text sets no time (Wishing Well's legendaries went back to their Cost the turn after).</summary>
        internal const string CostsOne = "GBL_001e";

        internal static void Enchant(Game game, IEntity source, string enchantment, IPlayable target) =>
            Generic.AddEnchantmentBlock(game, Cards.FromId(enchantment), (IPlayable)source, target);

        // remix 8.42: a character picked at random is the effect's selected target, so a hit on it publishes its TARGET in a
        // TRIGGER block too (PowerHistory.HitTarget only names selected characters there). Without it, the remix's random hits
        // from triggers (Haleh after a spell, the split missiles of a Deathrattle or an aura) reached the client with no card
        // to fly to. Every remix random pick goes through here (the set files' own Pick copies call it).
        internal static T Pick<T>(Game game, IReadOnlyList<T> from)
        {
            game.OnRandomHappened(true);
            var one = from[game.Random.Next(from.Count)];
            if (one is ICharacter picked && game.History) game.PowerHistory.SelectResolvedTarget(picked);
            return one;
        }

        // remix 8.42: "deal N damage randomly split among ...": one 1-damage hit at a time on a living character of the pool,
        // each pick the block's selected target (Pick), so every hit carries its own TARGET. Shared by every set's split damage.
        internal static void Missiles(Game game, IEntity source, Func<ICharacter[]> pool, int amount)
        {
            for (int i = 0; i < amount; i++)
            {
                var live = pool().Where(c => c.Health > 0).ToArray();
                if (live.Length == 0) return;
                Damage(source, Pick(game, live), 1);
            }
        }

        internal static T[] Some<T>(Game game, IEnumerable<T> from, int count)
        {
            var left = from.ToList();
            var chosen = new List<T>();
            while (chosen.Count < count && left.Count > 0)
            {
                var one = Pick(game, left);
                chosen.Add(one);
                left.Remove(one);
            }
            return chosen.ToArray();
        }

        internal static Minion Summon(Game game, Controller owner, IEntity source, Card card, Action<Minion> with = null, int at = -1)
        {
            if (owner.BoardZone.IsFull) return null;
            var minion = (Minion)Entity.FromCard(owner, card);
            minion.SummonedWith = with;
            Generic.SummonBlock.Invoke(game, minion, at, source);
            return minion;
        }

        // The minions come beside the one that brings them: one at its left, the next at its right, and so on.
        internal static void SummonBeside(Game game, Controller owner, IEntity source, IEnumerable<Card> cards)
        {
            int side = 0;
            foreach (Card card in cards) Summon(game, owner, source, card, at: SummonTask.GetPosition(in source, SummonSide.ALTERNATE, 0, ref side));
        }

        // remix 8.42: a minion brought back from the dead (a friendly dead card summoned again) is where the card's FX lands, as
        // in the engine's own resurrect paths (ComplexTask.AimAtRevived). Every remix "summon a friendly minion that died" uses it.
        internal static Minion Revive(Game game, Controller owner, IEntity source, Card card)
        {
            var minion = Summon(game, owner, source, card);
            ComplexTask.AimAtRevived(game, minion);
            return minion;
        }

        internal static void Damage(IEntity source, ICharacter target, int amount, bool spell = false) =>
            Generic.DamageCharFunc.Invoke((IPlayable)source, target, amount, spell);

        internal static void AddToHand(Controller controller, IEntity source, Card card)
        {
            if (controller.HandZone.IsFull) return;
            Generic.AddHandPhase.Invoke(controller, Entity.FromCard(controller, card,
                new EntityData { { GameTag.DISPLAYED_CREATOR, source.Id } }));
        }

        internal static Minion[] AllMinions(Game game) => game.CurrentPlayer.BoardZone.Interactable
            .Concat(game.CurrentPlayer.Opponent.BoardZone.Interactable).ToArray();

        internal static Action<Card> Needs(params PlayReq[] requirements) => card =>
            card.SetPlayRequirements(requirements.ToDictionary(r => r, _ => 0));

        // What a copy of a board minion is made "with" (Generic.Copy's initialize): see Minion.SummonedWith.
        internal static Action<IPlayable> Born(Action<Minion> with) => copy => { if (copy is Minion made) made.SummonedWith = with; };

        // Spellburst: the first spell you cast while this is in play, once. A spell that `keeps` it leaves the tag alone, so its icon
        // never goes out ("Shadow spells don't remove this Spellburst").
        internal static Trigger OnSpellburst(Action<Game, Controller, IPlayable, Spell> run, Func<Spell, bool> keeps = null) => new Trigger(TriggerType.AFTER_CAST)
        {
            TriggerSource = TriggerSource.FRIENDLY,
            SingleTask = Run((game, controller, source, target, stack) =>
            {
                var holder = (IPlayable)source;
                if (holder[Spellburst] != 1 || !(game.CurrentEventData?.EventSource is Spell spell)) return;
                if (keeps == null || !keeps(spell)) holder[Spellburst] = 0;
                run(game, controller, holder, spell);
            })
        };

        internal static Card[] ClassPool(Game game, IEntity source, CardClass cardClass, Func<Card, bool> match)
        {
            var found = Remix2019.Pool(game, source, c => match(c) && c.Class == cardClass);
            return found.Length > 0 ? found : Remix2019.Pool(game, source, match);
        }

        // "Discover a X" with no class named offers your class's cards and the neutral ones, as the game does.
        internal static Card[] DiscoverPool(Game game, IEntity source, CardClass cardClass, Func<Card, bool> match)
        {
            var found = Remix2019.Pool(game, source, c => match(c) && (c.Class == cardClass || c.Class == CardClass.NEUTRAL));
            return found.Length > 0 ? found : Remix2019.Pool(game, source, match);
        }

        internal static Trigger AtTurnEnd(ISimpleTask task) => new Trigger(TriggerType.TURN_END)
        {
            TriggerSource = TriggerSource.FRIENDLY,
            SingleTask = task
        };

        internal static void Discover(Game game, Controller controller, IEntity source, Card[] pool,
            ChoiceAction action = ChoiceAction.HAND, ISimpleTask after = null)
        {
            var offer = Some(game, pool, 3);
            if (offer.Length > 0)
                Generic.CreateChoiceCards.Invoke(controller, source, null, ChoiceType.GENERAL, action, offer, after);
        }

        // remix 8.63 (the user: Dreamplanner Zephrys picked the tour by itself): "Choose a ..." between these exact cards, all of them
        // shown in this order. The card picked does nothing by itself; `then` gets it.
        internal static void Choose(Game game, Controller controller, IEntity source, Card[] offer,
            Action<Game, Controller, IEntity, Card> then)
        {
            if (offer.Length > 0)
                Generic.CreateChoiceCards.Invoke(controller, source, null, ChoiceType.GENERAL, ChoiceAction.STACK, offer,
                    new CustomTask((g, c, s, chosen, stack) => { if (chosen != null) then(g, c, s, chosen.Card); }));
        }

        // "Discover a card, then ...": three of the pool, different cards, and the one picked goes to `then` instead of the hand.
        internal static void DiscoverThen(Game game, Controller controller, IEntity source, Card[] pool,
            Action<Game, Controller, IEntity, Card> then) =>
            Choose(game, controller, source, Some(game, pool.Distinct(SabberStoneCore.Identity.CardIdentity.Comparer), 3), then);

        // "Discover a card from your deck": the card picked is drawn out of the deck, not copied, and `then` gets it
        // (in the hand, or burned when the hand is full).
        internal static void DiscoverFromDeck(Game game, Controller controller, IEntity source, Func<IPlayable, bool> match,
            Action<Game, Controller, IEntity, IPlayable> then = null)
        {
            var pool = controller.DeckZone.Where(match).Select(p => p.Card)
                .Distinct(SabberStoneCore.Identity.CardIdentity.Comparer).ToArray();
            if (pool.Length == 0) return;
            Discover(game, controller, source, pool, ChoiceAction.STACK, new CustomTask((g, c, s, chosen, stack) =>
            {
                var card = chosen == null ? null : c.DeckZone.FirstOrDefault(p => match(p) && p.Card.IsSameCardAs(chosen.Card));
                if (card == null) return;
                Generic.Draw(c, card);
                then?.Invoke(g, c, s, card);
            }));
        }

        // Twinspell: the facts carry no link to the copy, so the module names it.
        internal static Action<Card> Twinspell(int copyDbf) => card => card.Tags[GameTag.TWINSPELL_COPY] = copyDbf;

        internal static Action<Card> Targets(params (PlayReq, int)[] requirements) => card =>
            card.SetPlayRequirements(requirements.ToDictionary(r => r.Item1, r => r.Item2));
    }
}
