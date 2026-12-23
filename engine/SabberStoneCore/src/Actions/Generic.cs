#region copyright
// SabberStone, Hearthstone Simulator in C# .NET Core
// Copyright (C) 2017-2019 SabberStone Team, darkfriend77 & rnilva
//
// SabberStone is free software: you can redistribute it and/or modify
// it under the terms of the GNU Affero General Public License as
// published by the Free Software Foundation, either version 3 of the
// License.
// SabberStone is distributed in the hope that it will be useful,
// but WITHOUT ANY WARRANTY; without even the implied warranty of
// MERCHANTABILITY or FITNESS FOR A PARTICULAR PURPOSE.  See the
// GNU Affero General Public License for more details.
#endregion
using System;
using System.Collections.Generic;
using System.Linq;
using SabberStoneCore.Auras;
using SabberStoneCore.Enchants;
using SabberStoneCore.Model;
using SabberStoneCore.Enums;
using SabberStoneCore.Kettle;
using SabberStoneCore.Loader;
using SabberStoneCore.Model.Entities;
using SabberStoneCore.Model.Zones;
using SabberStoneCore.Tasks.PlayerTasks;

namespace SabberStoneCore.Actions
{
	/// <summary>
	/// Container of game logic functionality, which is invoked by processing a selected option
	/// through <see cref="Game.Process(PlayerTask)"/>.
	/// </summary>
	public static partial class Generic
#pragma warning disable CS1591 // Missing XML comment for publicly visible type or member
	{
		public static Func<IPlayable, ICharacter, int, bool, int> DamageCharFunc
			=> (source, target, amount, applySpellDmg) =>
			{
				// Legacy hero powers can request spell scaling; their bonuses still belong to the hero-power branch.
				if (applySpellDmg && source is Spell spell)
				{
                    amount = SpellDamageRules.Amount(source, amount);
				}
				else if (source is HeroPower)
				{
					// TODO: Consider this part only when TGT or Rumble is loaded
					amount = DamageArithmetic.Add(amount, source.Controller.Hero.HeroPowerDamage);
					if (source.Controller.ControllerAuraEffects[GameTag.HERO_POWER_DOUBLE] > 0)
						amount = DamageArithmetic.Double(amount, source.Controller.ControllerAuraEffects[GameTag.HERO_POWER_DOUBLE]);
				}
				return target.TakeDamage(source, amount);
			};

		public static Func<Controller, int, bool> AddTempMana
			=> delegate (Controller c, int amount)
			{
				// Patch 29.0: temporary Mana may go above maximum Mana (The Coin at 10/10 gives 11/10).
				c.TemporaryMana += amount;
				return true;
			};

		public static Func<Controller, int, bool, bool> ChangeManaCrystal
			=> delegate (Controller c, int amount, bool fill)
			{
				int baseMana = c.BaseMana;
				int total = baseMana + amount;
				if (fill && amount > 0)
				{
					// A filled gain of N raises Mana by N in total: max rises up to the cap, and the part over the cap
					// refills spent crystals (never Overloaded ones, never temporary Mana above max).
					int rise = Math.Min(amount, Math.Max(0, c[GameTag.MAXRESOURCES] - baseMana));
					c.BaseMana = baseMana + rise;
					if (rise < amount)
					{
						c.Game.Log(LogLevel.INFO, BlockType.PLAY, "ChangeManaCrystal", !c.Game.Logging ? "" : $"{c.Name} is capped in {c[GameTag.MAXRESOURCES]} mana crystals; the overflow refills spent crystals.");
						c.UsedMana = Math.Max(0, c.UsedMana - (amount - rise));
					}
				}
				else if (total > c[GameTag.MAXRESOURCES])
				{
					c.Game.Log(LogLevel.INFO, BlockType.PLAY, "ChangeManaCrystal", !c.Game.Logging ? "" : $"{c.Name} is already capped in {c[GameTag.MAXRESOURCES]} mana crystals.");
					if (!fill)
						c.UsedMana += c[GameTag.MAXRESOURCES] - c.BaseMana;
					c.BaseMana = c[GameTag.MAXRESOURCES];

				}
				else if (total < 0)
				{
					c.Game.Log(LogLevel.INFO, BlockType.PLAY, "ChangeManaCrystal", !c.Game.Logging ? "" : $"{c.Name} is back to minimum of 0 mana crystals.");
					c.BaseMana = 0;
				}
				else
				{
					c.BaseMana = total;
					if (!fill)
						c.UsedMana += amount;
				}
				c.Game.Facts.BaseManaChanged(c,baseMana);

				return true;
			};

		// A repeated spell can still hit its dead target, but cannot move it back into hand.
		internal static bool ReturnToHandFromEffect(IEntity source, Minion minion)
		{
			if (source != null && RepeatRules.IsRepeating(source) && minion.Zone == minion.Controller.GraveyardZone)
				return false;
			return ReturnToHandBlock(minion.Controller, minion);
		}

		public static Func<Controller, Minion, bool> ReturnToHandBlock
			=> delegate (Controller c, Minion minion)
			{
                var fromZone = minion.Zone?.Type ?? Zone.INVALID;
                // A minion returned to a full hand is destroyed instead, in play: it dies as any minion does (Deathrattles, death
                // counters, the DEATHS block the client takes it off the board with). It used to go straight to the graveyard
                // outside any death (8.22 bug 2: Freezing Trap on an attacker, full hand: a hole in the client's row).
                if (fromZone == Zone.PLAY && c.HandZone.IsFull)
                {
                    minion.Destroy();
                    return false;
                }
                DarkGifts.RemoveForBackwardMove(minion, fromZone, Zone.HAND);
				if (!RemoveFromZone.Invoke(c, minion))
					return false;

				// reset minion
				minion.Reset();

				c.Game.Log(LogLevel.INFO, BlockType.PLAY, "ReturnToHandBlock", !c.Game.Logging ? "" : $"{c.Name} gets {minion} returned.");

				using var historyReturn = c.Game.Facts.HandEntry(minion, HistoryHandEntryKind.Other, fromZone);
				if (!AddHandPhase.Invoke(c, minion))
					return false;

				return true;
			};

		public static Func<Controller, IPlayable, bool> RemoveFromZone
			=> delegate (Controller c, IPlayable playable)
			{
				playable.Zone.Remove(playable);
				return true;
			};

		public static Func<Controller, IPlayable, bool> AddHandPhase => (c, playable) => AddToHand(c, playable);

		/// <summary>AddHandPhase at a hand slot (from 0); -1 is the right end.</summary>
		internal static bool AddToHand(Controller c, IPlayable playable, int position = -1)
			{
				var entryKind = playable == null ? HistoryHandEntryKind.Other : c.Game.Facts.HandEntryKind(playable);
				if (c.HandZone.IsFull)
				{
					c.Game.Log(LogLevel.INFO, BlockType.PLAY, "AddHandPhase", !c.Game.Logging ? "" : $"Hand ist full. Card {playable} drawn is burnt to graveyard.");
					c.Game.Facts.CardBurned(playable);
					c.GraveyardZone.Add(playable);
					HandHistoryRules.OnBurn(c, playable);
					if (c.Game.History && (entryKind == HistoryHandEntryKind.Draw || entryKind == HistoryHandEntryKind.TurnStartDraw))
						c.Game.PowerHistory.BurnedCard(playable.Id);
					return false;
				}

				using var visual = c.Game.History && entryKind != HistoryHandEntryKind.Other
					? c.Game.PowerHistory.Visual(c.Game, entryKind == HistoryHandEntryKind.Draw
						? Presentation.VisualPhase.Draw : Presentation.VisualPhase.Create, target: playable) : null;
				// Retail ordinary draws SHOW HAND; automatic draws SHOW DECK before HAND and the TOPDECK trigger. A when-drawn
				// card that then leaves the hand gets REVEALED on this SHOW from CompleteDraw (PowerHistory.RevealDrawShow).
				if (c.Game.History && playable != null)
				{
					var show = PowerHistoryBuilder.ShowEntity(playable);
					if (show.Entity.Tags[GameTag.ZONE] == (int)Zone.DECK && playable.Power?.TopdeckTask == null)
						show.Entity.Tags[GameTag.ZONE] = (int)Zone.HAND;
					c.Game.PowerHistory.Add(show);
				}

				c.Game.Log(LogLevel.INFO, BlockType.PLAY, "AddHandPhase", !c.Game.Logging ? "" : $"adding to hand {playable}.");
				c.HandZone.Add(playable, position);

				return true;
			}

		public static Func<Controller, IPlayable, bool> DiscardBlock
			=> delegate (Controller c, IPlayable playable)
			{
				c.Game.TaskQueue.StartEvent();
				bool temporaryDiscard = TemporaryRules.IsTemporary(playable);
                c.Game.TriggerManager.OnDiscardTrigger(playable);
				IPlayable discard = c.HandZone.Remove(playable);
                if (temporaryDiscard) TemporaryRules.PublishDiscard(discard);
				c.Game.Log(LogLevel.INFO, BlockType.PLAY, "DiscardBlock", !c.Game.Logging ? "" : $"{discard} is beeing discarded.");
				c.GraveyardZone.Add(discard);
				HandHistoryRules.OnDiscard(c, discard);
				DrawReplacementRules.OffboardDeathrattle(discard);

				c.DiscardedEntities.Add(discard.Id);
				c.LastCardDiscarded = discard.Id;
                // The ordinary tag setter omits 1005; retain each resolved discard for presentation, including repeats.
                if (c.Game.History) c.Game.PowerHistory.Add(PowerHistoryBuilder.TagChange(c.Id, GameTag.LAST_CARD_DISCARDED, discard.Id));
                c.Game.Facts.Discarded(discard);
				c.Game.ProcessTasks();
				c.Game.TaskQueue.EndEvent();
				return true;
			};

		public static Func<Controller, CardType, IPlayable> JoustBlock
			=> delegate (Controller c, CardType type)
			{
				IPlayable card, cardOp;
				{
					var rnd = c.Game.Random;
					var span = c.DeckZone.GetSpan();
					Span<int> buffer = stackalloc int[Math.Max(c.DeckZone.Count, c.Opponent.DeckZone.Count)];
					int k = 0;
					for (int i = 0; i < span.Length; i++)
					{
						if (span[i].Card.Type != type) continue;
						buffer[k++] = i;
					}
					card = k == 0 ? null : span[buffer[rnd.Next(k)]];

					span = c.Opponent.DeckZone.GetSpan();
					k = 0;
					for (int i = 0; i < span.Length; i++)
					{
						if (span[i].Card.Type != type) continue;
						buffer[k++] = i;
					}
					cardOp = k == 0 ? null : span[buffer[rnd.Next(k)]];
				}

				bool success = (card?.Cost ?? -1) > (cardOp?.Cost ?? -1);
				// #360: the client's GameUtils.GetJoustWinner resolves the outcome from MetaData.Data (the winning entity),
				// never from the Info pair; without it the joust reveal cannot name a winner. A side with no card of the
				// joust type loses, so the other side's card is the winner.
				IPlayable winner = success ? card : cardOp;

				JoustRevealRows(c.Game, card, cardOp, winner);

				c.Game.Log(LogLevel.INFO, BlockType.JOUST, "JoustBlock", !c.Game.Logging ? "" : $"{c.Name} initiatets joust with {card} {card?.Cost} vs. {cardOp?.Cost} {cardOp}, {(success ? "Won" : "Loose")} the joust.");

				// TODO shuffle deck .... or ... just let it be?
				return success ? card : null;
			};

		/// <summary>
		/// The reveal rows of a joust inside its JOUST block: each jouster's SHOW with REVEALED=1, the JOUST META_DATA naming the
		/// pair and the winner (the client's GameUtils.GetJoustWinner reads Data, #360), then each HIDE back to its deck.
		/// JoustSpellController plays this for any card, so every "reveal a card from each deck" effect uses it.
		/// </summary>
		public static void JoustRevealRows(Game game, IPlayable card, IPlayable cardOp, IPlayable winner)
		{
			if (!game.History) return;
			var info = new List<int>();
			foreach (var jouster in new[] { card, cardOp })
			{
				if (jouster == null) continue;
				info.Add(jouster.Id);
				jouster[GameTag.REVEALED] = 1;
			}
			// The jousters already exist in their decks. SHOW reveals the registered entities in task order.
			if (card != null) game.PowerHistory.Add(PowerHistoryBuilder.ShowEntity(card));
			if (cardOp != null) game.PowerHistory.Add(PowerHistoryBuilder.ShowEntity(cardOp));
			game.PowerHistory.Add(new PowerHistoryMetaData { Type = MetaDataType.JOUST, Data = winner?.Id ?? 0, Info = info });
			foreach (var jouster in new[] { card, cardOp })
			{
				if (jouster == null) continue;
				game.PowerHistory.Add(PowerHistoryBuilder.HideEntity(jouster));
				jouster[GameTag.REVEALED] = 0;
			}
		}

		/// <summary>
		/// A whole joust reveal of two chosen deck cards, in its own JOUST block from <paramref name="source"/> (Conqueror's
		/// Banner, REV_931). The caller decides the winner and what follows.
		/// </summary>
		public static void JoustRevealBlock(IPlayable source, IPlayable card, IPlayable cardOp, IPlayable winner)
		{
			Game game = source.Game;
			if (!game.History) return;
			game.PowerHistory.Add(PowerHistoryBuilder.BlockStart(BlockType.JOUST, source.Id, "", 0, 0));
			JoustRevealRows(game, card, cardOp, winner);
			game.PowerHistory.Add(PowerHistoryBuilder.BlockEnd());
		}

		/// <summary>
		/// Shuffles a minion that was just taken out of play (removed from its board, Reset, controller already set) into
		/// <paramref name="c"/>'s deck, with retail's rows: ZONE_POSITION=0, HIDE_ENTITY zone=DECK, then ZONE=DECK, all in the
		/// block of the effect that does it (Psychic Scream, Entomb, Recycle traces). The client hides the card before it
		/// flies it into the deck; ZONE first lets the flight start on a revealed entity (King Llane jerked and vanished).
		/// Returns false, sending nothing, when the deck is full.
		/// </summary>
		public static bool ShuffleFromBoardIntoDeck(Controller c, IEntity sender, IPlayable minion)
		{
			if (c.DeckZone.IsFull) return false;
			if (c.Game.History)
			{
				// Reset() has already zeroed the engine's tag without a row; the client still holds the board slot.
				minion[GameTag.ZONE_POSITION] = 0;
				c.Game.PowerHistory.Add(PowerHistoryBuilder.TagChange(minion.Id, GameTag.ZONE_POSITION, 0));
				c.Game.PowerHistory.Add(PowerHistoryBuilder.HideEntity(minion.Id, Zone.DECK));
			}
			return ShuffleIntoDeck(c, sender, minion, alreadyHidden: true);
		}

		/// <summary>Shuffles a minion in play into its owner's deck (Terrify, King Plush): the same card flies there, clean, instead of
		/// vanishing while another is made. False, and the minion in the graveyard without dying, when the deck is full (as Typhoon).</summary>
		public static bool ReturnToDeckFromBoard(IEntity sender, Minion minion)
		{
			var owner = minion.Controller;
			TakeOffBoard(owner, minion);
			if (ShuffleFromBoardIntoDeck(owner, sender, minion)) return true;
			owner.GraveyardZone.Add(minion);
			return false;
		}

		/// <summary>A minion in play goes to <paramref name="to"/>'s hand, which has room (Shadow Word: Steal): the same card, clean.</summary>
		public static void TakeToHandFromBoard(Controller to, Minion minion)
		{
			TakeOffBoard(to, minion);
			using var entry = to.Game.Facts.HandEntry(minion, HistoryHandEntryKind.Other, Zone.PLAY);
			AddHandPhase.Invoke(to, minion);
		}

		/// <summary>Puts a minion in play on the bottom of <paramref name="to"/>'s deck (Drown, Gone Fishin'): the same card flies there,
		/// as a shuffled one does, instead of vanishing while another is made.</summary>
		public static void PutOnBottomFromBoard(Controller to, Minion minion)
		{
			TakeOffBoard(to, minion);
			if (to.DeckZone.IsFull) { to.GraveyardZone.Add(minion); return; }
			if (to.Game.History)
			{
				minion[GameTag.ZONE_POSITION] = 0;
				to.Game.PowerHistory.Add(PowerHistoryBuilder.TagChange(minion.Id, GameTag.ZONE_POSITION, 0));
				to.Game.PowerHistory.Add(PowerHistoryBuilder.HideEntity(minion.Id, Zone.DECK));
			}
			to.DeckZone.Add(minion, 0);
		}

		// Out of play as the card it was, under the player it goes to.
		private static void TakeOffBoard(Controller to, Minion minion)
		{
			minion.Zone.Remove(minion);
			if (minion.AppliedEnchantments != null)
				foreach (var enchantment in minion.AppliedEnchantments.ToArray()) enchantment.Remove();
			minion.Reset();
			minion.CantBeTargetedBySpells = minion.Card.CantBeTargetedBySpells;
			if (minion.Controller != to)
			{
				minion.Controller = to;
				minion[GameTag.CONTROLLER] = to.PlayerId;
			}
		}

		/// <summary>
		/// Takes a minion out of the game for good (Escape Artist): off its board, Reset, ZONE_POSITION=0, HIDE_ENTITY, then
		/// ZONE=REMOVEDFROMGAME, in the block of the effect that does it. The client has no zone for it and hides it at
		/// once. The engine keeps it in its setaside zone, where nothing can return it.
		/// </summary>
		public static void RemoveMinionFromGame(Minion minion)
		{
			var owner = minion.Controller;
			owner.BoardZone.Remove(minion);
			minion.Reset();
			if (owner.Game.History)
			{
				// Reset() has already zeroed the engine's tag without a row; the client still holds the board slot.
				minion[GameTag.ZONE_POSITION] = 0;
				owner.Game.PowerHistory.Add(PowerHistoryBuilder.TagChange(minion.Id, GameTag.ZONE_POSITION, 0));
				owner.Game.PowerHistory.Add(PowerHistoryBuilder.HideEntity(minion.Id, Zone.REMOVEDFROMGAME));
			}
			owner.SetasideZone.AddWithoutZoneTag(minion);
			minion[GameTag.ZONE] = (int)Zone.REMOVEDFROMGAME;
		}

		/// <summary>
		/// Whether the client may show the face of a card made for a deck while it flies in, when the effect does not say: a token
		/// (a Bomb, an Asteroid, a Soul Fragment) or another of the card that makes it is named by that card's own text. Anything
		/// else may be a random or a hidden pick, and flies in face down.
		/// </summary>
		private static bool NamedByText(IEntity sender, IPlayable made) =>
			!made.Card.Collectible || sender != null && made.Card.IsSameCardAs(sender.Card);

		/// <summary>replaces: the card takes the place of one that left the deck (a whole new deck at once): the client gets it with no
		/// card flying in. Dozens flying together left card backs on the board (Alternate Reality).</summary>
		public static bool ShuffleIntoDeck(Controller c, IEntity sender, IPlayable playable, bool? revealGenerated = null, bool alreadyHidden = false, bool replaces = false)
			{
				using var operation = c.Game.Facts.EnsureShuffle(sender?.Controller.Id ?? 0);
				if (c.DeckZone.IsFull)
				{
					c.Game.Log(LogLevel.INFO, BlockType.PLAY, "ShuffleIntoDeck",
						!c.Game.Logging ? "" : "Can't add a card to full deck.");
					return false;
				}

				c.Game.Log(LogLevel.INFO, BlockType.PLAY, "ShuffleIntoDeck", !c.Game.Logging ? "" : $"adding to deck {playable}.");

				// don't activate powers when shuffling cards back into the deck
				//c.DeckZone.Add(playable, c.DeckZone.Count == 0 ? -1 : Util.Random.Next(c.DeckZone.Count + 1));
				c.DeckZone.AddAtRandomPosition(playable);
				bool presented = c.Game.History && c.Game.PowerHistory.GeneratedShuffle(playable, revealGenerated ?? NamedByText(sender, playable), replaces);

				if (sender is IPlayable p && c.Game.TriggerManager.HasShuffleIntoDeckTrigger)
				{
					using var nestedShuffle = c.Game.Facts.SuspendShuffle();
					EventMetaData temp = c.Game.CurrentEventData;

					c.Game.CurrentEventData = new EventMetaData(p, playable);

					c.Game.TriggerManager.OnShuffleIntoDeckTrigger(playable);

					c.Game.CurrentEventData = temp;
				}

				// add hide entity 
				if (c.Game.History && !presented && !alreadyHidden)
					c.Game.PowerHistory.Add(PowerHistoryBuilder.HideEntity(playable));

				return true;
			}

		/// <summary>
		/// Puts a freshly created card at a fixed deck position (0 is the bottom, null a random one) with the same spawn-to-deck
		/// presentation a shuffle gets. Not a shuffle: no shuffle-into-deck listeners.
		/// </summary>
		public static bool InsertIntoDeck(Controller c, IPlayable playable, int? position, bool? reveal = null, bool replaces = false)
		{
			if (c.DeckZone.IsFull) return false;
			if (position is int slot) c.DeckZone.Add(playable, slot);
			else c.DeckZone.AddAtRandomPosition(playable);
			if (c.Game.History) c.Game.PowerHistory.GeneratedShuffle(playable, reveal ?? NamedByText(null, playable), replaces);
			return true;
		}

		public static Func<Controller, Card, Minion, bool> TransformBlock
			=> (c, card, oldMinion) => Transform(c, card, oldMinion) != null;

		/// <summary>
		/// <see cref="TransformBlock"/> that hands back the new minion (null when nothing was transformed), for an effect that
		/// goes on with it (KeptCostTransform).
		/// </summary>
		public static Minion Transform(Controller c, Card card, Minion oldMinion)
			{
				if (oldMinion?.Zone?.Type != Zone.PLAY || card.Type == CardType.LOCATION)
					return null;

				TransformRules.Intercept(oldMinion, card, out card);
                if (card == null) return null;

				if (!(Entity.FromCard(c, card) is Minion newMinion))
				{
					c.Game.Log(LogLevel.WARNING, BlockType.PLAY, "TransformBlock", !c.Game.Logging ? "" : $"missing final tranformation.");
					return null;
				}

				//oldMinion[GameTag.LINKED_ENTITY] = newMinion.Id;
				//newMinion[GameTag.LINKED_ENTITY] = oldMinion.Id;
				if (c.Game.CurrentEventData?.EventSource == oldMinion)
					c.Game.CurrentEventData.EventSource = newMinion;

				c.BoardZone.Replace(oldMinion, newMinion);

				c.Game.Log(LogLevel.INFO, BlockType.PLAY, "TransformBlock", !c.Game.Logging ? "" : $"{oldMinion} got transformed into {newMinion}.");
				return newMinion;
			}

		/// <summary>
		/// Creates a new <see cref="Enchantment"/> and attaches it to the given target.
		/// </summary>
		/// <param name="g">The game context.</param>
		/// <param name="enchantmentCard">The base Card for the enchantment.</param>
		/// <param name="creator">The creator entity.</param>
		/// <param name="target">The target entity.</param>
		/// <param name="num1">ScriptTag1</param>
		/// <param name="num2">ScriptTag2</param>
		/// <param name="entityId">The entity ID to be stored in the enchantment. (e.g. carnivorous Cube)</param>
		public static void AddEnchantmentBlock(in Game g, in Card definition, in IPlayable creator, IEntity target, int num1 = -1, int num2 = -1, int entityId = 0, Card capturedCard = null)
            => AddEnchantment(g, definition, creator, target, showHandBuff: true, num1, num2, entityId, capturedCard);

        internal static void AddEnchantment(in Game g, in Card definition, in IPlayable creator, IEntity target, bool showHandBuff,
            int num1 = -1, int num2 = -1, int entityId = 0, Card capturedCard = null)
		{
			var enchantmentCard = Loader.ClassicMatchCatalog.Resolve(g, definition);
			Power power = enchantmentCard.Power;
            using var statGain = StatGainRules.Begin(target, creator, enchantmentCard);
            // A fair-view simulation cannot see a hidden card, so its buff is unknowable (e.g. draw-then-buff).
            if (target is Unknown && g.HistoryFacts.IsProjected) return;
            // Location combat/stat auras are unsupported; trigger and Deathrattle attachments are valid.
            if (target is BoardObject location && (power.Aura != null || power.Enchant != null &&
                !(location.Zone == location.Controller.HandZone && Array.TrueForAll(power.Enchant.Effects,
                    effect => effect.Tag == GameTag.SHIFTING || effect.Tag == GameTag.COST)))) return;

			if (power.Enchant is OngoingEnchant &&
			    target is IPlayable entity &&
			    entity.OngoingEffect is OngoingEnchant ongoingEnchant)
			{	// Increment the count of existing OngoingEnchant
				ongoingEnchant.Count++;
				return;
			}

            bool spellPower = target is Spell && power.Enchant != null && Array.Exists(power.Enchant.Effects, effect => effect.Tag == GameTag.SPELLPOWER);
            int previousSpellPower = target[GameTag.SPELLPOWER];
            if (spellPower) CardStateBoundary.EnrollAttachments(target);
            using var handBuff = g.History && showHandBuff ? g.PowerHistory.HandBuff(target) : null;
            using var boardBuff = g.History && (target.Zone?.Type == Zone.PLAY
                || target is Hero hero && hero == hero.Controller.Hero)
                ? g.PowerHistory.Visual(g, Presentation.VisualPhase.BoardBuff, creator, target) : null;
            int costEnchantmentId = 0;
            // Jailbird's retained discount needs its actor even without presentation history.
			if (g.History || spellPower || StatGainRules.RetainActor(enchantmentCard) || LifecycleRules.RetainActor(enchantmentCard) || BonusEffects.RetainActor(enchantmentCard) || CombatRules.RetainActor(enchantmentCard) || target.Card.Shatter != null || target.Card.HandProgress != null || target.Card.Id == "CATA_615" || target.Card.Id == "CATA_615t" || power.Aura != null || power.Trigger != null || power.DeathrattleTask != null || enchantmentCard.Modular || enchantmentCard[GameTag.IS_NIGHTMARE_BONUS] == 1 || enchantmentCard.Id == "JAIL_453e" || enchantmentCard.Id == "DINO_407e2")
			{	// Create Enchantment instance Only when it is needed.
				// As an owner entity for Auras, Triggers or Deathrattle tasks.
				// We also maintain Modular (Magnetic) Enchantments for Kangor's Endless Army.
				Enchantment enchantment = Enchantment.GetInstance(creator.Controller, in creator, in target, in enchantmentCard, num1, num2,
					entityId > 0 && PayloadRules.UsesReferenceTag(enchantmentCard) ? entityId : 0);
                costEnchantmentId = enchantment.Id;

				power.Aura?.Activate(enchantment);
				power.Trigger?.Activate(enchantment);

				if (power.Enchant?.RemoveWhenPlayed ?? false)
					Enchant.RemoveWhenPlayedTrigger.Activate(enchantment);

                if (capturedCard != null) enchantment.CapturedCard = capturedCard;
				if (entityId > 0)
				{
					enchantment.CapturedCard = g.IdEntityDic[entityId].Card;
					if (g.Logging)
						g.Log(LogLevel.DEBUG, BlockType.POWER,
							"AddEnchantmentBlock", $"{g.IdEntityDic[entityId]} is captured in {enchantment}.");
				}
			}

			DarkGifts.TrackKeywordGrants(target, enchantmentCard);
			//	no indicator enchantment entities when History option is off
			power.Enchant?.ActivateBoundTo(target, num1, num2, costEnchantmentId, enchantmentCard[GameTag.TAG_ONE_TURN_EFFECT] == 1);
            if (spellPower && g.History && previousSpellPower != target[GameTag.SPELLPOWER])
                g.PowerHistory.Add(PowerHistoryBuilder.TagChange(target.Id, GameTag.SPELLPOWER, target[GameTag.SPELLPOWER]));
		}

		/// <summary>
		/// Another object is about to take this card's id in its zone (a transform, or the AI's fair view putting a sampled
		/// card in place of a hidden one): every aura of the zone lets go of the old object first, its effects and enchantment
		/// included. An aura that still listed the id would later remove from the new object an effect and an enchantment it
		/// never had (remix 8.33: Emerald Goggles' Aura.DeApply threw in the AI's search, run:8c60).
		/// </summary>
		public static void ReleaseZoneAuras(IPlayable p)
		{
			switch (p.Zone)
			{
				case HandZone hand: hand.Auras.ForEach(a => a.DeApply(p)); break;
				case DeckZone deck: deck.Auras.ForEach(a => a.DeApply(p)); break;
				case BoardZone board when p is Minion: board.Auras.ForEach(a => a.DeApply(p)); break;
			}
		}

		/// <summary>The new object of <see cref="ReleaseZoneAuras"/> enters its zone's auras as an entering card does.</summary>
		public static void OfferZoneAuras(IPlayable p)
		{
			switch (p.Zone)
			{
				case HandZone hand: hand.Auras.ForEach(a => a.EntityAdded(p)); break;
				case DeckZone deck: deck.Auras.ForEach(a => a.EntityAdded(p)); break;
				case BoardZone board when p is Minion: board.Auras.ForEach(a => a.EntityAdded(p)); break;
			}
		}

		public static Func<Controller, IPlayable, Card, bool, IPlayable> ChangeEntityBlock
			=> (c, p, newCard, removeEnchantments) => ChangeEntity(c, p, newCard, removeEnchantments);

        internal static IPlayable ChangeEntity(Controller c, IPlayable p, Card newCard, bool removeEnchantments,
            Minion dormantCopy = null, bool resetHeldState = false, bool intercept = true)
			{
                newCard = Loader.ClassicMatchCatalog.Resolve(c.Game, newCard);
                if (intercept) TransformRules.Intercept(p as Minion, newCard, out newCard);
                if (newCard == null) return p;
                // Aya also replaces Coins made in place; resolve before publishing CHANGE_ENTITY.
                if (p.Zone is HandZone) newCard = PayloadRules.CoinDefinition(p.Controller, newCard);
                // A run card (SoloStone remix) that changes into one of its own forms in hand or deck keeps its affixes.
                if (p.Zone is HandZone || p.Zone is DeckZone) newCard = RunAffixes.CarryOver(p.Card, newCard);
                if ((p is BoardObject || newCard.Type == CardType.LOCATION) &&
                    !(p.Zone is HandZone || p.Zone is DeckZone || p.Zone is BoardZone)) return p;
                // Cross-type board transforms need replacement rules; refuse before changing either entity.
                if (p.Zone is BoardZone && p.Card.Type != newCard.Type &&
                    (p is BoardObject || newCard.Type == CardType.LOCATION)) return p;
                // A side's Hero, Weapon and Hero Power belong to no zone that could swap them: as another type, the id would name
                // an entity in no zone while the side kept the old one, and every later attack or effect at that id would throw.
                if (p.Card.Type != newCard.Type && (p is HeroPower || p == p.Controller.Hero || p == p.Controller.Hero?.Weapon)) return p;
                // The old definition's Choose One branches leave with it: the new one gets its own below, or none. The
                // client lists a card's options by PARENT_CARD, so the history names the retired ones for the projection.
                var previousOptions = p.ChooseOnePlayables;
                p.ChooseOnePlayables = null;
                int[] retiredOptions = c.Game.History && previousOptions != null
                    ? System.Linq.Enumerable.ToArray(System.Linq.Enumerable.Select(
                        System.Linq.Enumerable.Where(previousOptions, option => option != null), option => option.Id)) : null;
                Card oldCard=p.Card;
                DiscoverRealRules.ChangingDefinition(p);
                // Captured printing metadata belongs to the old identity, even when enchantments are retained.
                p.NativeTags.Remove(GameTag.CARDRACE);
                foreach (var tag in Card.AdditionalRaceTags.Keys) p.NativeTags.Remove(tag);
                // A transformation replaces a retained repeat target even when the definition and ID stay equal.
                if (p[RepeatRules.TargetWitness] != 0) p[RepeatRules.TargetWitness] = 0;
				c.Game.Log(LogLevel.VERBOSE, BlockType.TRIGGER, "ChangeEntityBlock",
					!c.Game.Logging ? "" : $"{p} is changed into {newCard}.");

				//if (!(p.Zone is HandZone hand))
				//	throw new InvalidOperationException($"{p} is not in Hand. ({p.Zone})");

                OldGodRules.Reset(p);
                PayloadRules.Clear(p);
                SwapRules.ChangingDefinition(p);
                if (p.Card.Shatter != null || newCard.Shatter != null) ShatterRules.ChangingDefinition(p, newCard);
                if (p.Card.Shatter != null || p.Card.HandProgress != null) CardStateBoundary.ChangingDefinition(p, newCard);

                if (p is Minion modern && DormantRules.HasState(modern) && p.Zone is BoardZone) DormantRules.LeavePlay(modern);
                bool rebasePrepare = removeEnchantments && (p[GameTag.PREPARE] != 0 || p[GameTag.PREPARED] != 0 || newCard[GameTag.PREPARE] != 0);
				if (removeEnchantments)
				{
                    CostRules.ResetManaNumbersForTransform(p, newCard);
                    PrepareRules.Reset(p);
					// 12.0 Game Mechanics Update: Clear all applied enchantments when shifting
					if (p.AppliedEnchantments != null)
						for (int i = p.AppliedEnchantments.Count - 1; i >= 0; i--)
							if (p.Zone is HandZone && (p.AppliedEnchantments[i].Card.Id == "GBL_999e" || p.AppliedEnchantments[i].Card.Id == "CATA_EVENT_001e")) continue;
                            else
                            {
                                // A transform consumes a control lease; the new body stays with its current controller (#520).
                                TemporaryRules.Dissolve(p.AppliedEnchantments[i]);
                                p.AppliedEnchantments[i].Remove();
                            }

					if (p is Minion m)
					{
						// Same-type transform of a mortally wounded minion: unchanged from main, it still dies (retail rule unsettled).
						m.NativeTags.Remove(HealingRules.DamageWound);
						m.ResetAttributes();
					}
					else
						((Playable) p).ResetCost();
				}

                if (resetHeldState) CardStateBoundary.ResetHeldModifiers(p, newCard);
				p.ActivatedTrigger?.Remove();
				p.OngoingEffect?.Remove();

				HandZone hand = p.Zone as HandZone;
				DeckZone deck = p.Zone as DeckZone;
				BoardZone board = p.Zone as BoardZone;
				int id = p.Id;

				// Detach the target from Auras
				ReleaseZoneAuras(p);
				if (board != null && p is Minion && p.Card.Untouchable)
					board.DecrementUntouchablesCount();


                if (HeraldRules.IsSoldier(p.Card))
                {
                    p[GameTag.TAG_SCRIPT_DATA_NUM_1] = newCard[GameTag.TAG_SCRIPT_DATA_NUM_1];
                    p[HeraldRules.RealizedFactor] = 0;
                }

                if (p is Minion sleeping && sleeping.IsDormant)
                    sleeping.LeaveDormant();

                // The client's spell finds its targets in META_DATA TARGET or TAG_CHANGE rows, never in a CHANGE_ENTITY
                // (Spell.AddMultiplePowerTargets): without a TARGET, Evolve's EvolveGooey_FX had nothing to play on and the
                // minion just swapped its art. A board transform is a hit, published like damage (PowerHistory.HitTarget:
                // any POWER block, a TRIGGER block only for a selected minion; an existing TARGET for it is kept).
                if (board != null && c.Game.History) c.Game.PowerHistory.HitTarget(p.Id);
                // remix 8.69: a minion an effect has just put into play (Ohn'ahra, from the deck) lands before it changes. The client
                // counts its arrival done when the board is laid out, about a second before the minion itself has come down.
                if (board != null && c.Game.History && c.Game.PowerHistory.HasEffectPlay(p.Id))
                    c.Game.PowerHistory.Add(new PowerHistoryMetaData { Type = MetaDataType.ARTIFICIAL_PAUSE, Data = 1200, Info = new List<int>() });
                // A source with no spell of its own gets its stand-in FX around the CHANGE_ENTITY (SubSpellRecipes, Transform phase).
                IDisposable transformFx = c.Game.History && (board != null || p.Zone?.Type == Zone.HAND)
                    ? c.Game.PowerHistory.Visual(c.Game, board != null ? Presentation.VisualPhase.Transform : Presentation.VisualPhase.HandTransform, target: p) : null;

				if (p.Card.Type == newCard.Type)
				{
					if (c.Game.History)
					{
						EntityData differTags = new EntityData();
						Dictionary<GameTag, int> newTags = newCard.Tags;
						foreach (KeyValuePair<GameTag, int> item in p.Card.Tags)
							differTags.Add(item.Key,
								newTags.TryGetValue(item.Key, out int value)
									? value
									: 0);
						foreach (KeyValuePair<GameTag, int> item in newTags)
							if (!differTags.ContainsKey(item.Key))
								differTags.Add(item);

                        // Explicit grants survive retained-enchantment transforms; snapshot them before later mutations.
                        if (p is Minion retained && retained._modifiedTaunt.HasValue)
                            differTags[GameTag.TAUNT] = retained._modifiedTaunt.Value ? 1 : 0;

						c.Game.PowerHistory.Add(new PowerHistoryChangeEntity()
						{
							CardId = newCard.Id,
							RetiredChooseOneIds = retiredOptions,
							Entity = new PowerHistoryEntity()
							{
								Id = p.Id,
								Name = "",
								Tags = differTags
							}
						});
					}


					c.Game.Facts.AdmitDefinition(newCard);
					p.Card = newCard;
					// Detaching the old auras above read Attack and Health, which cached the old card's printed values.
					if (removeEnchantments && p is Minion fresh) fresh.DropCachedStats();
					((Playable)p).RebaseTransformedCost(newCard.Cost);
				}
				else
				{
					Playable entity;
					p.NativeTags.Remove(HealingRules.DamageWound); // a changed-type entity is a fresh one, never mortally wounded
					switch (newCard.Type)
					{
                        case CardType.LOCATION:
                            entity = new BoardObject(c, newCard, p.NativeTags, id);
                            break;
						case CardType.MINION:
							entity = new Minion(c, newCard, p.NativeTags, id);
							break;
						case CardType.SPELL:
							entity = new Spell(c, newCard, p.NativeTags, id);
							break;
						case CardType.HERO:
							entity = new Hero(c, newCard, p.NativeTags, id);
							break;
						case CardType.WEAPON:
							entity = new Weapon(c, newCard, p.NativeTags, id);
							break;
						default:
							throw new ArgumentNullException();
					}

					if (c.Game.History)
					{
						EntityData differTags = new EntityData();
						Dictionary<GameTag, int> newTags = newCard.Tags;
						foreach (KeyValuePair<GameTag, int> item in p.Card.Tags)
							differTags.Add(item.Key,
								newTags.TryGetValue(item.Key, out int value)
									? value
									: 0);
						foreach (KeyValuePair<GameTag, int> item in newTags)
							if (!differTags.ContainsKey(item.Key))
								differTags.Add(item);

						c.Game.PowerHistory.Add(new PowerHistoryChangeEntity()
						{
							CardId = newCard.Id,
							RetiredChooseOneIds = retiredOptions,
							Entity = new PowerHistoryEntity()
							{
								Id = p.Id,
								Name = "",
								Tags = differTags
							}
						});
					}

					if (hand != null)
                    {
                        if (TemporaryRules.IsTemporary(p)) TemporaryRules.TransferTransform(p, entity);
                        if (HandTimelineRules.IsBurning(p)) HandTimelineRules.TransferTransform(p, entity);
						hand.ChangeEntity(p, entity);
                    }
					else if
						(board != null && p is Minion oldMinion && entity is Minion newMinion)
						board.ChangeEntity(oldMinion, newMinion);
					else if (deck != null)
						deck.ChangeEntity(p, entity);
					// Any other zone (SETASIDE, GRAVEYARD) swaps too: the id registry below and the zone must name the same
					// entity, or the next clone casts one for the other (run-sim seeds 75 and 106).
					else if (p.Zone is UnlimitedZone other && System.Linq.Enumerable.Contains(other, p))
						other.ChangeEntity(p, entity);

					c.Game.IdEntityDic[id] = entity;

					Playable pp = (Playable)p;
					entity._explicitCost = pp._explicitCost;
					entity._costManager = pp._costManager;
                    entity._costOverlay = pp._costOverlay;
					entity.RebaseTransformedCost(newCard.Cost);
					p = entity;
				}
                transformFx?.Dispose();
                if (rebasePrepare)
                {
                    p[GameTag.PREPARE] = newCard[GameTag.PREPARE];
                    p[GameTag.DECK_ACTION_COST] = newCard[GameTag.DECK_ACTION_COST];
                }


				if (newCard.ChooseOne || EitherSideRules.Supports(newCard))
				{
                    p.ChooseOnePlayables = ChooseOneOptions.Create(c, p, true);
				}

				//switch (p.Zone.Type)
				//{
				//	case Zone.HAND:
				//		p.Power?.Trigger?.Activate(p, TriggerActivation.HAND);
				//		if (p.Power?.Aura is AdaptiveCostEffect e)
				//			e.Activate((Playable)p);
				//		break;
				//	case Zone.DECK:
				//		p.Power?.Trigger?.Activate(p, TriggerActivation.DECK);
				//		break;
				//	case Zone.PLAY:
				//		BoardZone.ActivateAura((Minion) p);
				//		break;
				//}


				// Reapply auras
				if (hand != null)
				{
                    // Held transforms initialize after rebinding retained actors; ordinary changes initialize here.
                    if (!resetHeldState && p.Power?.HandEntryTask != null)
                    {
                        p[GameTag.TAG_SCRIPT_DATA_NUM_1] = newCard[GameTag.TAG_SCRIPT_DATA_NUM_1];
                        p[GameTag.TAG_SCRIPT_DATA_NUM_2] = newCard[GameTag.TAG_SCRIPT_DATA_NUM_2];
                        p.Power.HandEntryTask.Process(p.Game, p.Controller, p, null);
                    }
					p.Power?.Trigger?.Activate(p, TriggerActivation.HAND);
					if (p.Power?.Aura is AdaptiveCostEffect e)
						e.Activate((Playable) p);
					else if (p.Power?.Aura is HandAdjacencyCostAura adjacency)
						adjacency.Activate(p);
					OfferZoneAuras(p);
                    CostRules.RefreshHandAuras(c.Game);
                    if (TemporaryRules.IsTemporary(p)) TemporaryRules.OnHandEntry(p);
				}
				else if (deck != null)
				{
					OfferZoneAuras(p);
					p.Power?.Trigger?.Activate(p, TriggerActivation.DECK);
				}
				else if (board != null && p is Minion m)
				{
                    m.BoardEntryTurn = c.Game.Turn;
                    if (removeEnchantments && dormantCopy == null)
                    {
                        // Readiness must use the new form, not a granted Charge/Rush on the old body.
                        m.ClearNativeKeywords();
                        // Schema 2 replays preserve the original in-place transform state.
                        if (!c.Game.LegacyPoolReplay)
                        {
                            if (m.IsFrozen) m.IsFrozen = false;
                            if (m.IsSilenced) m.IsSilenced = false;
                        }
                        m.AttackableByRush = false;
                        c.Game.RushMinions.Remove(m.Id);
                    }
                    if (dormantCopy != null) m.IsSilenced = dormantCopy.IsSilenced;
                    if (dormantCopy != null && DormantRules.HasState(dormantCopy))
                    {
                        m.IsSilenced = dormantCopy.IsSilenced;
                        DormantRules.CopyState(dormantCopy, m);
                    }
                    if (m.Card.Dormant != null || DormantRules.HasState(m)) DormantRules.Initialize(m);
					if (m.Controller == c.Game.CurrentPlayer && !(m.IsDormant && DormantRules.HasState(m)))
					{
						if (!m.HasCharge)
						{
							if (m.IsRush)
							{
								m.IsExhausted = false;
								m.AttackableByRush = true;
								c.Game.RushMinions.Add(m.Id);
							}
							else
								m.IsExhausted = true;
						}
						else
							m.IsExhausted = false;
					}
					else
						m.IsExhausted = true;
					BoardZone.ActivateAura(m);
					OfferZoneAuras(p);
					board.AdjacentAuras.ForEach(a => a.BoardChanged = true);
				}
                else if (p is Weapon weapon && weapon.Controller.Hero.Weapon == weapon)
                {
                    weapon.Power?.Trigger?.Activate(weapon);
                    weapon.Power?.Aura?.Activate(weapon);
                }
				else if (p.Zone?.Type == Zone.DECK)
				{
					p.Power?.Trigger?.Activate(p, TriggerActivation.DECK);
				}

				// Not sure C'Thun from Shifter Zerus will have Proxy's buffs

				if (board != null && board.Controller.SecretZone.ModernQuests.Count != 0)
					QuestRules.FriendlyBoardChanged(board.Controller);

                if (hand != null)
                {
                    if (p.Card.HandProgress != null) HandProgressRules.OnHandEntry(p, p[HandProgressRules.Residence] == 0);
                    if (p.Card.Shatter != null) { p[ShatterRules.Residence]++; ShatterRules.AfterHandEntry(p); }
                    ShatterRules.StabilizeHand(c);
                    QuestRules.CombineHeldRewards(hand.Controller);
                }
                if (dormantCopy != null) LifecycleRules.CopyState(dormantCopy, p);
                else LifecycleRules.AdmitRecruit(p);
                c.Game.Facts.FormChanged(p,oldCard);
				return p;
			}

		// remix 8.77: the one way to Overload, for a card's own number and for an effect that Overloads by itself (Guidance, Framed):
		// next turn's crystals, the crystals of this game (Snowfury Giant) and "whenever you Overload".
		public static void Overload(Controller controller, IPlayable source, int amount)
		{
			if (amount <= 0)
				return;
			controller.OverloadOwed += amount;
			controller.OverloadThisGame += amount;
			controller.Game.TriggerManager.OnOverloadTrigger(source, amount);
		}

		public static void OverloadBlock(Controller controller, IPlayable source, bool history)
		{
			// A card that Overloads only in some cases has the keyword with 0: its effect does it (remix 8.77).
			if (!source.Card.HasOverload || source.Card.Overload <= 0)
				return;

			if (source is Spell s && s.IsCountered)
				return;

			if (history)
				controller.Game.PowerHistory.Add(
					PowerHistoryBuilder.BlockStart(BlockType.POWER, source.Id, "", 1, 0));

			Overload(controller, source, source.Card.Overload);

			if (history)
				controller.Game.PowerHistory.Add(
					PowerHistoryBuilder.BlockEnd());
		}

		// Work in progress
		public static void RevealCardBlock(IPlayable source, IPlayable target)
		{
			Game game = source.Game;
			if (!game.History) return;

			game.PowerHistory.Add(PowerHistoryBuilder.BlockStart(BlockType.REVEAL_CARD, source.Id, "", 0, target.Id));
			target.NativeTags[GameTag.REVEALED] = 1;
			game.PowerHistory.Add(PowerHistoryBuilder.ShowEntity(target));
			game.PowerHistory.Add(PowerHistoryBuilder.HideEntity(target));
			target[GameTag.REVEALED] = 0;
			game.PowerHistory.Add(PowerHistoryBuilder.BlockEnd());
		}


	}
#pragma warning restore CS1591 // Missing XML comment for publicly visible type or member
}
