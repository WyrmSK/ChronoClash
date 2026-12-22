using System;
using System.Linq;
using SabberStoneCore.Actions;
using SabberStoneCore.Conditions;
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
    // Wild cards that craft, replay or choose.
    internal static class RemixSeventhOdds
    {
        private delegate void Act(Game game, Controller me, IEntity source, IPlayable target);

        private static ISimpleTask Do(Act act) => Run((game, controller, source, target, stack) =>
            act(game, controller, source, target));

        private static Power Cry(Act act) => new Power { PowerTask = Do(act) };

        private static Trigger On(TriggerType type, Act act, TriggerSource who = TriggerSource.FRIENDLY) =>
            new Trigger(type) { TriggerSource = who, EitherTurn = who == TriggerSource.ALL, SingleTask = Do(act) };

        // Carress: the schools played while it waits in hand, of the two it needs (the first is kept in TAG_SCRIPT_DATA_NUM_2).
        private static int SchoolsPlayedHeld(IPlayable carress) => carress[GameTag.TAG_SCRIPT_DATA_NUM_2] != 0 ? 1 : 0;

        private static Trigger InHand(TriggerType type, Act act) => new Trigger(type)
            { TriggerSource = TriggerSource.FRIENDLY, TriggerActivation = TriggerActivation.HAND, SingleTask = Do(act) };

        private static IPlayable Hold(Controller owner, IEntity source, Card card)
        {
            if (owner.HandZone.IsFull) return null;
            var made = Entity.FromCard(owner, card, creator: source);
            owner.HandZone.Add(made);
            return made;
        }

        private static bool Spell(Card card) => card.Type == CardType.SPELL && !card.IsQuest && card[GameTag.QUEST] == 0;

        // The cards of a choice that were not picked go into the deck.
        private static void ShuffleOthers(Controller me, IEntity source, Card[] all, Card chosen)
        {
            foreach (var card in all)
                if (!card.IsSameCardAs(chosen) && !me.DeckZone.IsFull)
                    Generic.ShuffleIntoDeck(me, source, Entity.FromCard(me, card, creator: source));
        }

        // Pocket Dimension: one Discover after another until a spell is seen for the second time (or the hand is full).
        private static void Pocket(Game game, Controller me, IEntity source, Card[] pool, Card[] seen)
        {
            var offer = Some(game, pool, 3);
            if (offer.Length == 0) return;
            bool last = offer.Any(card => seen.Any(old => old.IsSameCardAs(card)));
            Choose(game, me, source, offer, (g, c, s, chosen) =>
            {
                Hold(c, s, chosen);
                if (!last && !c.HandZone.IsFull) Pocket(g, c, s, pool, seen.Concat(offer).ToArray());
            });
        }

        private static string Plain(Card card) =>
            System.Text.RegularExpressions.Regex.Replace(card.Text ?? "", "<[^>]*>|\\[x\\]|\\s+", m => m.Value[0] == '<' || m.Value[0] == '[' ? "" : " ");

        // A card that can deal with an enemy minion, or damage the enemy hero, by what its text says.
        private static bool HitsBoard(Card card) => System.Text.RegularExpressions.Regex.IsMatch(Plain(card),
            @"\b[Dd]eal \$?\d+ damage(\.| randomly split| to (?!the enemy hero|your ))|\b(Destroy|destroy|Freeze|Silence|Transform|Take control of) (an?|all|every|the|two|random) (random )?(enemy |damaged )?(minion|enem|character)");

        private static bool HitsHero(Card card) => System.Text.RegularExpressions.Regex.IsMatch(Plain(card),
            @"\b[Dd]eal \$?\d+ damage(\.| randomly split among (all )?enemies| to (the enemy hero|all enemies|an enemy\b(?! minion)|a random enemy\b(?! minion)|your opponent|any target|all characters))")
            || card[GameTag.CHARGE] == 1;

        private static ICharacter[] Enemies(Controller me) => new ICharacter[] { me.Opponent.Hero }
            .Concat(Foes(me).Where(m => !m.ToBeDestroyed)).ToArray();

        private static Minion[] Alive(Controller side) => side.BoardZone.Interactable.Where(m => !m.ToBeDestroyed).ToArray();

        private static Action<Card> AimMinion => Targets((PlayReq.REQ_TARGET_TO_PLAY, 0), (PlayReq.REQ_MINION_TARGET, 0));

        // Another card's Battlecry, run by the source at a random legal target.
        private static void Again(Game game, Controller me, IEntity source, Card card)
        {
            var task = card.Power?.PowerTask;
            if (task == null || game.State == State.COMPLETE) return;
            ICharacter aim = null;
            if (card.RequiresTarget || card.RequiresTargetIfAvailable)
            {
                var legal = ((IPlayable)Entity.FromCard(me, card, creator: source)).ValidPlayTargets
                    .Where(t => t != source && !t.ToBeDestroyed).ToArray();
                if (legal.Length > 0) aim = Pick(game, legal);
                else if (card.RequiresTarget) return;
            }
            task.Process(game, me, source, aim, new TaskStack());
        }

        private static bool Shouts(Card card) => card.Type == CardType.MINION && card.Power?.PowerTask != null
            && card[GameTag.BATTLECRY] == 1;

        internal static void Apply(Action<int, string, Action<Card>> register)
        {
            var R = new Remix2019Registrar(register);

            // Replays.
            R.Card(65619, "DED_509", Cry((game, me, source, target) =>
            {
                var last = me.PlayHistory.Where(e => e.SourceId != source.Id && Shouts(e.SourceCard))
                    .Select(e => e.SourceCard).LastOrDefault();
                if (last != null && !last.IsSameCardAs(((IPlayable)source).Card)) Again(game, me, source, last);
            }));
            R.Card(64774, "SW_115", new Power { Trigger = On(TriggerType.AFTER_PLAY_MINION, (game, me, source, target) =>
            {
                if (!(game.CurrentEventData?.EventSource is Minion played) || played == source || !Shouts(played.Card)) return;
                var first = me.CardsPlayedThisTurn.FirstOrDefault(c => Shouts(c) && !c.IsSameCardAs(((IPlayable)source).Card));
                if (first != null) Again(game, me, source, first);
            }) });
            R.Card(111306, "GDB_131", new Power { DeathrattleTask = Do((game, me, source, target) =>
            {
                var kin = me.PlayHistory.Select(e => e.SourceCard)
                    .Where(c => c.Type == CardType.MINION && c.IsRace(Race.DRAENEI) && !c.IsSameCardAs(((IPlayable)source).Card))
                    .ToArray();
                foreach (var card in kin)
                {
                    Again(game, me, source, card);
                    card.Power?.DeathrattleTask?.Process(game, me, source, null, new TaskStack());
                }
            }) }, card => card.Tags[GameTag.TAUNT] = 1);
            R.Card(67207, "AV_210", Cry((game, me, source, target) =>
            {
                for (int i = me.PlayHistory.Count - 1; i >= 0; i--)
                {
                    var entry = me.PlayHistory[i];
                    if (entry.SourceCard.Type != CardType.SPELL || !entry.SourceCard.ChooseOne || entry.SubOption < 1) continue;
                    var other = Cards.Find(entry.SourceCard.Id + (entry.SubOption == 1 ? "b" : "a"));
                    if (other != null) CastCopy(game, me, source, other);
                    return;
                }
            }));
            R.Card(71242, "ONY_019", Cry((game, me, source, target) =>
            {
                var pool = ClassPool(game, source, me.HeroClass, c => Spell(c) && c.ChooseOne
                    && Cards.Find(c.Id + "a") != null && Cards.Find(c.Id + "b") != null);
                Discover(game, me, source, pool, ChoiceAction.HAND, Do((g, c, s, found) =>
                {
                    var whole = c.HandZone.LastOrDefault();
                    if (whole == null || !whole.Card.ChooseOne) return;
                    var card = whole.Card;
                    c.SetasideZone.Add(c.HandZone.Remove(whole));
                    foreach (var half in new[] { "a", "b" })
                        if (Cards.Find(card.Id + half) is Card side) Hold(c, s, side);
                }));
            }));

            // Blademaster Okani: what is countered is picked in secret.
            R.Card(72007, "TSC_032", Cry((game, me, source, target) =>
            {
                Choose(game, me, source, new[] { Cards.FromId("TSC_032t"), Cards.FromId("TSC_032t2") }, (g, c, s, chosen) =>
                    Generic.AddEnchantmentBlock(g, Cards.FromId(chosen.Id == "TSC_032t" ? "ONY_019e" : "TSC_032e3"), (IPlayable)s, c));
            }));
            R.Token(85926, "TSC_032e3", new Power { Trigger = On(TriggerType.CAST_SPELL, (game, me, source, target) =>
            {
                if (!(game.CurrentEventData?.EventSource is Spell spell) || spell[GameTag.CANT_PLAY] == 1) return;
                spell[GameTag.CANT_PLAY] = 1;
                ((Enchantment)source).Remove();
            }, TriggerSource.ENEMY) });
            R.Token(71336, "ONY_019e", new Power { Trigger = On(TriggerType.AFTER_PLAY_MINION, (game, me, source, target) =>
            {
                if (game.CurrentEventData?.EventSource is Minion minion && minion.Controller != me)
                {
                    minion.Destroy();
                    ((Enchantment)source).Remove();
                }
            }, TriggerSource.ENEMY) });

            // Lorekeeper Polkelt's neighbour: one of their cards is locked for a turn.
            R.Card(85810, "TID_744", Cry((game, me, source, target) =>
            {
                DiscoverThen(game, me, source, me.Opponent.HandZone.Select(p => p.Card).ToArray(), (g, c, s, chosen) =>
                {
                    var held = c.Opponent.HandZone.FirstOrDefault(p => p.Card.IsSameCardAs(chosen));
                    if (held == null) return;
                    held.Cost += 20;
                    Generic.AddEnchantmentBlock(g, Cards.FromId("TID_744e"), (IPlayable)s, c);
                    var seal = c.AppliedEnchantments?.LastOrDefault();
                    if (seal != null) seal[GameTag.TAG_SCRIPT_DATA_ENT_1] = held.Id;
                });
            }));
            R.Token(85812, "TID_744e", new Power { Trigger = On(TriggerType.TURN_END, (game, me, source, target) =>
            {
                if (game.CurrentPlayer == me) return;
                var seal = (Enchantment)source;
                var held = me.Opponent.HandZone.FirstOrDefault(c => c.Id == seal[GameTag.TAG_SCRIPT_DATA_ENT_1]);
                if (held != null) held.Cost = Math.Max(0, held.Cost - 20);
                seal.Remove();
            }, TriggerSource.ALL) });

            R.Card(79935, "REV_022", Cry((game, me, source, target) =>
            {
                var theirs = me.Opponent.DeckZone.ToArray();
                foreach (var card in Some(game, theirs, 3)) Hold(me, source, card.Card);
            }));
            R.Card(76984, "REV_238", Cry((game, me, source, target) =>
            {
                if (me.Opponent.HandZone.Count == 0) return;
                DiscoverThen(game, me, source, me.HandZone.Where(p => p != source).Select(p => p.Card).ToArray(), (g, c, s, given) =>
                    DiscoverThen(g, c, s, c.Opponent.HandZone.Select(p => p.Card).ToArray(), (g2, c2, s2, taken) =>
                    {
                        var them = c2.Opponent;
                        var give = c2.HandZone.FirstOrDefault(p => p.Card.IsSameCardAs(given));
                        var take = them.HandZone.FirstOrDefault(p => p.Card.IsSameCardAs(taken));
                        if (give == null || take == null) return;
                        c2.SetasideZone.Add(c2.HandZone.Remove(give));
                        them.SetasideZone.Add(them.HandZone.Remove(take));
                        Hold(c2, s2, taken);
                        Hold(them, s2, given);
                    }));
            }));
            R.Card(77298, "REV_246", Cry((game, me, source, target) =>
            {
                foreach (var card in me.HandZone.Where(c => c.Card.Class == me.Opponent.HeroClass))
                    card.Cost = Math.Max(0, card.Cost - 3);
            }));

            // +2 Attack; what an attack overkills goes to their hero.
            R.Card(97049, "TTN_079", Cry((game, me, source, target) =>
            {
                if (target is Minion friend) Enchant(game, source, "TTN_079e", friend);
            }), AimMinion);
            R.Token(97050, "TTN_079e", new Power
            {
                Enchant = new Enchant(Effects.Attack_N(2)),
                Trigger = new Trigger(TriggerType.AFTER_ATTACK)
                {
                    TriggerSource = TriggerSource.ENCHANTMENT_TARGET,
                    SingleTask = Do((game, me, source, target) =>
                    {
                        if (game.CurrentEventData?.EventTarget is Minion hit && hit.Health < 0)
                            Damage(((Enchantment)source).Target is IPlayable striker ? striker : source,
                                hit.Controller.Hero, -hit.Health);
                    })
                }
            });

            // Takes what it attacks, and hands it back when it dies.
            R.Card(100929, "TTN_330", new Power
            {
                Trigger = On(TriggerType.AFTER_ATTACK, (game, me, source, target) =>
                {
                    if (!(game.CurrentEventData?.EventTarget is Minion prey) || prey.Zone != prey.Controller.BoardZone
                        || me.HandZone.IsFull) return;
                    var card = prey.Card;
                    prey.Controller.SetasideZone.Add(prey.Controller.BoardZone.Remove(prey));
                    var taken = Hold(me, source, card);
                    if (taken != null) taken[GameTag.TAG_SCRIPT_DATA_ENT_1] = source.Id;
                }, TriggerSource.SELF),
                DeathrattleTask = Do((game, me, source, target) =>
                {
                    foreach (var card in me.HandZone.Where(c => c[GameTag.TAG_SCRIPT_DATA_ENT_1] == source.Id).ToArray())
                    {
                        var back = card.Card;
                        me.SetasideZone.Add(me.HandZone.Remove(card));
                        Hold(me.Opponent, source, back);
                    }
                })
            }, card => card.Tags[GameTag.RUSH] = 1);

            R.Card(97617, "TTN_717", Cry((game, me, source, target) =>
                new ReplaceHeroPower(Cards.FromId("TTN_717t")).Process(game, me, (IPlayable)source, null)));
            R.Token(100045, "TTN_717t", new Power { PowerTask = Do((game, me, source, target) =>
            {
                var deck = me.Opponent.DeckZone;
                if (deck.Count < 2 || deck.TopCard.Card.Cost >= 4) return;
                // A cheap card is sent to the bottom; a dear one is left where it is.
                var top = deck.TopCard;
                deck.Remove(top);
                deck.Add(top, 0);
            }) });

            // Kazakus, Golem Shaper: a Golem of a random size with two random parts.
            var golems = new (int Dbf, string Id, string Parts)[]
                { (63666, "BAR_079_m1", ""), (63667, "BAR_079_m2", "b"), (63668, "BAR_079_m3", "c") };
            R.Card(62588, "BAR_079", Cry((game, me, source, target) =>
            {
                if (!RemixIf.NoFourCostInDeck(source)) return;
                var golem = Pick(game, golems);
                var made = Hold(me, source, Cards.FromId(golem.Id));
                if (made == null) return;
                var parts = Some(game, new[] { 4, 5, 6, 7, 8, 9, 10, 11, 12, 13, 14, 15 }, 2);
                made[GameTag.TAG_SCRIPT_DATA_NUM_1] = parts[0];
                made[GameTag.TAG_SCRIPT_DATA_NUM_2] = parts[1];
            }), RemixKit.GlowsWhen(RemixIf.NoFourCostInDeck));
            foreach (var golem in golems)
            {
                var (dbf, id, size) = golem;
                R.Card(dbf, id, Cry((game, me, source, target) =>
                {
                    if (!(source is Minion self)) return;
                    int strength = size == "" ? 1 : size == "b" ? 2 : 3;
                    foreach (int part in new[] { self[GameTag.TAG_SCRIPT_DATA_NUM_1], self[GameTag.TAG_SCRIPT_DATA_NUM_2] })
                        switch (part)
                        {
                            case 4: GainRush(self); break;
                            case 5: self.HasTaunt = true; break;
                            case 6: self.HasDivineShield = true; break;
                            case 7: self.HasLifeSteal = true; break;
                            case 8: self[GameTag.STEALTH] = 1; break;
                            case 9: self[GameTag.POISONOUS] = 1; break;
                            case 10:
                                foreach (var other in Mine(me).Where(m => m != self))
                                    Buff(game, source, other, strength > 1 ? 2 : 1, strength > 1 ? 2 : 1);
                                break;
                            case 11: if (!me.BoardZone.IsFull) Generic.Copy(me, source, self, Zone.PLAY); break;
                            case 12:
                                foreach (var foe in strength == 3 ? Alive(me.Opponent)
                                             : Some(game, Alive(me.Opponent), strength).ToArray()) foe.IsFrozen = true;
                                break;
                            case 13:
                                foreach (var foe in strength == 3 ? Alive(me.Opponent)
                                             : Some(game, Alive(me.Opponent), strength).ToArray()) Damage(source, foe, 3);
                                break;
                            case 14: self[GameTag.SPELLPOWER] = strength == 3 ? 4 : strength; break;
                            case 15:
                                for (int i = 0; i < (strength == 3 ? 4 : strength); i++) Generic.Draw(me);
                                break;
                        }
                }));
            }

            // The Queensguard: cast three spells while holding it, then an Ancient Relic is yours.
            R.Card(72923, "TSC_641", Holding(new Power
            {
                PowerTask = Do((game, me, source, target) =>
                {
                    if (!RemixIf.ThreeSpellsWhileHeld(source)) return;
                    // "Choose an Ancient Relic": the player picks; the weapon is equipped, the others go to the hand.
                    var relics = new[] { "TSC_641ta", "TSC_641tb", "TSC_641tc", "TSC_641td" }.Select(Cards.FromId).ToArray();
                    Discover(game, me, source, relics, ChoiceAction.STACK, Do((g, c, s, chosen) =>
                    {
                        if (chosen == null) return;
                        if (chosen.Card.Type == CardType.WEAPON) Equip(c, (Weapon)Entity.FromCard(c, chosen.Card, creator: s));
                        else Hold(c, s, chosen.Card);
                    }));
                })
            }), RemixKit.GlowsWhen(RemixIf.ThreeSpellsWhileHeld, Shows(SpellsWhileHeld)));
            R.Card(73732, "TSC_641ta", new Power { Trigger = InHand(TriggerType.AFTER_CAST, (game, me, source, target) =>
            {
                var held = (IPlayable)source;
                if (!(game.CurrentEventData?.EventSource is Spell spell) || held.Zone != me.HandZone) return;
                var copy = Generic.ChangeEntityBlock.Invoke(me, held, spell.Card, false) ?? held;
                copy.Cost = 1;
            }) });
            R.Card(73734, "TSC_641tb", Cry((game, me, source, target) =>
            {
                var pool = Remix2019.Pool(game, source, c => c.Type == CardType.MINION && c.ColossalAppendageIds?.Count > 0);
                if (pool.Length == 0) return;
                var colossal = Hold(me, source, Pick(game, pool));
                if (colossal != null) colossal.Cost = 1;
            }));
            R.Card(73735, "TSC_641tc", new Power { Trigger = On(TriggerType.AFTER_CAST, (game, me, source, target) =>
            {
                if (!(source is Weapon relic)) return;
                Damage(source, me.Opponent.Hero, 2);
                relic.Damage += 1;
                if (relic.Durability <= 0) relic.ToBeDestroyed = true;
            }) });
            R.Card(73736, "TSC_641td", Cry((game, me, source, target) =>
            {
                var pool = Remix2019.Pool(game, source, Spell);
                for (int i = 0; i < 5 && pool.Length > 0 && !me.DeckZone.IsFull; i++)
                {
                    var spell = Entity.FromCard(me, Pick(game, pool), creator: source);
                    Generic.ShuffleIntoDeck(me, source, spell);
                    spell.Cost = 1;
                }
                Generic.Draw(me);
                Generic.Draw(me);
            }));

            // Wild Spirits.
            R.Card(78416, "REV_361", Cry((game, me, source, target) =>
            {
                foreach (var id in Some(game, new[] { "REV_360t", "REV_360t1", "REV_360t2" }, 2))
                    if (!me.BoardZone.IsFull) Summon(game, me, source, Cards.FromId(id));
                foreach (var seed in me.BoardZone.Where(m => m.IsDormant).ToArray()) // untouchable-ok: only the sleeping seeds
                    DormantRules.Accelerate(seed, 1);
            }));

            // Yogg-Saron, Unleashed: its abilities are in the Titan catalog.
            R.Card(101033, "YOG_516", new Power());

            // Movements: one is played, the other six wait in the deck.
            var movements = new (int Dbf, string Id, Act Play)[]
            {
                (91963, "ETC_085t", (game, me, source, target) =>
                {
                    for (int i = 0; i < 6 && me.Opponent.DeckZone.Count > 0; i++)
                        me.Opponent.SetasideZone.Add(me.Opponent.DeckZone.Remove(me.Opponent.DeckZone.TopCard));
                }),
                (91964, "ETC_085t2", (game, me, source, target) =>
                {
                    var best = me.DeckZone.OfType<Minion>().OrderByDescending(m => m.Cost).FirstOrDefault();
                    if (best == null) return;
                    var drawn = Generic.Draw(me, best);
                    if (drawn != null) drawn.Cost = Math.Max(0, drawn.Cost - 6);
                }),
                (91965, "ETC_085t3", (game, me, source, target) =>
                {
                    foreach (var one in AllMinions(game).Cast<ICharacter>().Append(me.Hero).Append(me.Opponent.Hero).ToArray())
                        Damage(source, one, 6, spell: true);
                }),
                (94743, "ETC_085t4", (game, me, source, target) =>
                {
                    var hand = me.HandZone.OfType<Minion>().ToArray();
                    var deck = me.DeckZone.OfType<Minion>().ToArray();
                    var board = Alive(me);
                    foreach (var side in new[] { hand, deck, board })
                        if (side.Length > 0) Buff(game, source, Pick(game, side), 6, 6);
                }),
                (92042, "ETC_085t6", (game, me, source, target) =>
                {
                    Damage(source, me.Opponent.Hero, 6, spell: true);
                    me.Hero.TakeHeal((IPlayable)source, Math.Min(6, me.Hero.BaseHealth - me.Hero.Health));
                }),
                (94744, "ETC_085t7", (game, me, source, target) =>
                {
                    for (int i = 0; i < 6; i++) Generic.Draw(me);
                }),
                (94745, "ETC_085t8", (game, me, source, target) =>
                {
                    if (me.BoardZone.IsFull) return;
                    var pool = Remix2019.Pool(game, source, c => c.Type == CardType.MINION && c.IsRace(Race.DEMON)
                        && c.Cost == 6);
                    if (pool.Length == 0) return;
                    Summon(game, me, source, Pick(game, pool), born => { born.HasTaunt = true; born[GameTag.REBORN] = 1; });
                }),
            };
            foreach (var movement in movements)
                R.Card(movement.Dbf, movement.Id, Cry(movement.Play));
            R.Card(91001, "ETC_085", Cry((game, me, source, target) =>
            {
                var all = movements.Select(m => Cards.FromId(m.Id)).ToArray();
                DiscoverThen(game, me, source, all, (g, c, s, chosen) =>
                {
                    CastCopy(g, c, s, chosen);
                    ShuffleOthers(c, s, all, chosen);
                });
            }));

            // Dreamplanner Zephrys: the enemy board (Modest), a lot of Mana (Extravagant) or the enemy hero (Hectic).
            R.Card(110796, "WORK_027", Cry((game, me, source, target) =>
                Choose(game, me, source, new[] { "WORK_027t1", "WORK_027t2", "WORK_027t3" }.Select(Cards.FromId).ToArray(), (g, c, s, tour) =>
                {
                    var pool = Remix2019.Pool(g, s, card => card.Type != CardType.HERO && (tour.Id == "WORK_027t2" ? card.Cost >= 7
                        : tour.Id == "WORK_027t1" ? HitsBoard(card) : HitsHero(card)));
                    foreach (var card in Some(g, pool, 2)) Hold(c, s, card);
                })));

            // Guidance (remix 8.77; it offered three spells and always Overloaded): two spells and Spirit Path, which gives both and
            // Overloads for 1. The card itself Overloads for nothing.
            R.Card(61962, "YOP_024", Cry((game, me, source, target) =>
            {
                var two = Some(game, ClassPool(game, source, me.HeroClass, Spell).Distinct(CardIdentity.Comparer).ToArray(), 2);
                Choose(game, me, source, two.Length < 2 ? two : two.Append(Cards.FromId("YOP_024t")).ToArray(), (g, c, s, chosen) =>
                {
                    bool both = chosen.Id == "YOP_024t";
                    foreach (var card in both ? two : new[] { chosen }) Hold(c, s, card);
                    if (both) Generic.Overload(c, (IPlayable)s, 1);
                });
            }), card => card.Overload = 0);
            R.Token(63148, "YOP_024t", new Power());
            R.Card(107851, "VAC_432", Cry((game, me, source, target) =>
            {
                var newest = Cards.All.Where(c => c.Collectible).OrderByDescending(c => c.AssetId).First().Set;
                var pool = Cards.All.Where(c => c.Collectible && c.Implemented && c.Set == newest
                    && c.Type != CardType.HERO).ToArray();
                if (pool.Length == 0)
                    pool = Remix2019.Pool(game, source, c => c.Cost >= 3);
                Discover(game, me, source, pool, ChoiceAction.HAND, Do((g, c, s, t) => { }));
            }));
            R.Card(111344, "GDB_133", Cry((game, me, source, target) =>
            {
                Pocket(game, me, source, ClassPool(game, source, me.HeroClass, Spell), Array.Empty<Card>());
            }));

            // Zombeast: one Beast with another's stats stitched on.
            R.Card(84274, "RLK_821", Cry((game, me, source, target) =>
            {
                var beasts = Remix2019.Pool(game, source, c => c.Type == CardType.MINION && c.IsRace(Race.BEAST) && c.Cost <= 5);
                if (beasts.Length == 0) return;
                var head = Hold(me, source, Pick(game, beasts)) as Minion;
                if (head == null) return;
                var body = Pick(game, beasts);
                Buff(game, source, head, body.ATK, body.Health);
                head.Cost = Math.Min(10, head.Cost + body.Cost);
            }));

            // Career-minded treasures: one is taken, three go into the deck.
            var treasures = new (int Dbf, string Id, Act Play)[]
            {
                (114400, "VAC_702t", (game, me, source, target) =>
                {
                    var pool = Remix2019.Pool(game, source, c => c.Type == CardType.MINION && c.Rarity == Rarity.LEGENDARY);
                    if (pool.Length == 0) return;
                    DiscoverThen(game, me, source, pool, (g, c, s, legend) =>
                    {
                        for (int i = 0; i < 2 && !c.BoardZone.IsFull; i++) Summon(g, c, s, legend);
                    });
                }),
                (114402, "VAC_702t2", (game, me, source, target) =>
                {
                    var drawn = Generic.Draw(me);
                    if (drawn == null) return;
                    while (!me.HandZone.IsFull) Hold(me, source, drawn.Card);
                }),
                (114403, "VAC_702t3", (game, me, source, target) =>
                {
                    for (int i = 0; i < 3; i++)
                    {
                        var drawn = Generic.Draw(me);
                        if (drawn != null) drawn.Cost = 1;
                    }
                }),
            };
            foreach (var treasure in treasures)
                R.Card(treasure.Dbf, treasure.Id, Cry(treasure.Play));
            R.Card(114404, "VAC_702t4", Cry((game, me, source, target) =>
            {
                var pool = Remix2019.Pool(game, source, c => c.Type == CardType.MINION && c.Rarity == Rarity.LEGENDARY);
                var hand = me.HandZone.Where(c => c != source).ToArray();
                foreach (var card in hand) me.SetasideZone.Add(me.HandZone.Remove(card));
                for (int i = 0; i < hand.Length && pool.Length > 0; i++)
                {
                    var legend = Hold(me, source, Pick(game, pool));
                    if (legend != null) legend.Cost = Math.Max(0, legend.Cost - 1);
                }
            }), card => card.Tags[GameTag.TAUNT] = 1);
            R.Card(106682, "VAC_702", Cry((game, me, source, target) =>
            {
                var all = new[] { "VAC_702t", "VAC_702t2", "VAC_702t3", "VAC_702t4" }.Select(Cards.FromId).ToArray();
                Choose(game, me, source, all, (g, c, s, chosen) =>
                {
                    Hold(c, s, chosen);
                    ShuffleOthers(c, s, all, chosen);
                });
            }));

            // Amulets: you get a real one; the phony copy your opponent would get is left out.
            var amulets = new (int Dbf, string Id, Act Play, Action<Card> More)[]
            {
                (108978, "VAC_959t01t", (game, me, source, target) =>
                {
                    if (!(target is Minion chosen) || me.BoardZone.IsFull) return;
                    new ControlTask(EntityType.TARGET).Process(game, me, source, chosen, new TaskStack());
                    Generic.AddEnchantmentBlock(game, Cards.FromId("VAC_959t01e"), (IPlayable)source, chosen);
                }, Targets((PlayReq.REQ_TARGET_TO_PLAY, 0), (PlayReq.REQ_MINION_TARGET, 0), (PlayReq.REQ_ENEMY_TARGET, 0))),
                (109035, "VAC_959t05t", (game, me, source, target) =>
                {
                    var pool = Remix2019.Pool(game, source, c => c.Rarity == Rarity.LEGENDARY && c.Type != CardType.HERO);
                    for (int i = 0; i < 3 && pool.Length > 0; i++) Hold(me, source, Pick(game, pool));
                }, null),
                (109037, "VAC_959t06t", (game, me, source, target) =>
                {
                    var pool = Remix2019.Pool(game, source, c => c.Type == CardType.MINION && c.Cost == 4);
                    if (pool.Length == 0 || me.BoardZone.IsFull) return;
                    Summon(game, me, source, Pick(game, pool),
                        with: born => born.HasTaunt = true);
                }, null),
                (109039, "VAC_959t07t", (game, me, source, target) =>
                {
                    if (target is ICharacter hit) Damage(source, hit, 6, spell: true);
                }, Targets((PlayReq.REQ_TARGET_TO_PLAY, 0))),
                (109041, "VAC_959t08t", (game, me, source, target) =>
                    me.Hero.TakeHeal((IPlayable)source, Math.Min(12, me.Hero.BaseHealth - me.Hero.Health)), null),
                (109043, "VAC_959t09t", (game, me, source, target) =>
                {
                    for (int i = 0; i < 3; i++) Generic.Draw(me);
                }, null),
                (109045, "VAC_959t10t", (game, me, source, target) =>
                {
                    foreach (var card in me.HandZone) card.Cost = Math.Max(0, card.Cost - 1);
                }, null),
            };
            foreach (var amulet in amulets)
                R.Card(amulet.Dbf, amulet.Id, Cry(amulet.Play), amulet.More);
            R.Token(108977, "VAC_959t01e", new Power { Trigger = new Trigger(TriggerType.TURN_END)
            {
                TriggerSource = TriggerSource.ALL,
                SingleTask = Do((game, me, source, target) =>
                {
                    var charm = (Enchantment)source;
                    if (charm.Target is Minion borrowed && borrowed.Zone == borrowed.Controller.BoardZone
                        && !borrowed.Controller.Opponent.BoardZone.IsFull)
                    {
                        // remix 8.45: the borrowed minion goes back through ControlTask, which also sets CONTROLLER (the client
                        // never saw the return before) and names the minion as the trigger's target (PowerHistory.AimAt).
                        new ControlTask(EntityType.TARGET, opposite: true).Process(game, borrowed.Controller, source, borrowed, new TaskStack());
                    }
                    charm.Remove();
                })
            } });
            R.Card(108967, "VAC_959", Cry((game, me, source, target) =>
                DiscoverThen(game, me, source, amulets.Select(a => Cards.FromId(a.Id)).ToArray(), (g, c, s, amulet) => Hold(c, s, amulet))));

            // Two spell schools while in hand, and it turns into one of its twenty-one forms.
            var forms = new (int Dbf, string Id, string Pair)[]
            {
                (111622, "VAC_449t", "AB"), (111623, "VAC_449t1", "AG"), (111624, "VAC_449t2", "AC"),
                (111626, "VAC_449t3", "AD"), (111627, "VAC_449t4", "AE"), (111628, "VAC_449t5", "AF"),
                (111629, "VAC_449t6", "BG"), (111630, "VAC_449t7", "BC"), (111631, "VAC_449t8", "BD"),
                (111632, "VAC_449t9", "BE"), (111633, "VAC_449t10", "BF"), (111634, "VAC_449t11", "CG"),
                (111635, "VAC_449t12", "DG"), (111636, "VAC_449t13", "EG"), (111637, "VAC_449t14", "FG"),
                (111638, "VAC_449t15", "CD"), (111639, "VAC_449t16", "CE"), (111640, "VAC_449t17", "CF"),
                (111641, "VAC_449t18", "DE"), (111642, "VAC_449t19", "DF"), (111643, "VAC_449t20", "FE"),
            };
            void Apex(Game game, Controller me, IEntity source, char effect)
            {
                switch (effect)
                {
                    case 'A': Generic.Draw(me); Generic.Draw(me); break;
                    case 'B': Damage(source, me.Opponent.Hero, 6); break;
                    case 'C':
                        if (source is Minion self) { Buff(game, source, self, 2, 2); self.HasTaunt = true; }
                        break;
                    case 'D': me.Hero.TakeHeal((IPlayable)source, Math.Min(6, me.Hero.BaseHealth - me.Hero.Health)); break;
                    case 'E':
                        foreach (var foe in Some(game, Alive(me.Opponent), 2).ToArray()) foe.Destroy();
                        break;
                    case 'F':
                        foreach (var foe in Alive(me.Opponent)) Damage(source, foe, 2);
                        break;
                    default:
                        foreach (var foe in Some(game, Alive(me.Opponent), 3).ToArray()) foe.IsFrozen = true;
                        break;
                }
            }
            foreach (var form in forms)
            {
                var pair = form.Pair;
                R.Card(form.Dbf, form.Id, Cry((game, me, source, target) =>
                {
                    Apex(game, me, source, pair[0]);
                    Apex(game, me, source, pair[1]);
                }));
            }
            R.Card(108964, "VAC_449", new Power { Trigger = InHand(TriggerType.AFTER_CAST, (game, me, source, target) =>
            {
                var held = (IPlayable)source;
                if (!(game.CurrentEventData?.EventSource is Spell spell) || held.Zone != me.HandZone) return;
                int school = spell.Card[GameTag.SPELL_SCHOOL];
                if (school == 0) return;
                // The first school waits in TAG_SCRIPT_DATA_NUM_2: TAG_SCRIPT_DATA_NUM_1 is the printed "(N left!)" count
                // (ENTITY_TAG_THRESHOLD, goal 2), and a school number there printed nonsense.
                int first = held[GameTag.TAG_SCRIPT_DATA_NUM_2];
                if (first == 0) held[GameTag.TAG_SCRIPT_DATA_NUM_2] = school;
                else if (first != school && first <= 7 && school <= 7)
                {
                    // The form of the two schools played (it was a random one): each letter is a school's effect in Apex,
                    // SPELL_SCHOOL 1..7 = Arcane, Fire, Frost, Nature, Holy, Shadow, Fel.
                    const string letters = "?ABGCDEF";
                    char a = letters[first], b = letters[school];
                    var form = forms.First(f => f.Pair.IndexOf(a) >= 0 && f.Pair.IndexOf(b) >= 0);
                    Generic.ChangeEntityBlock.Invoke(me, held, Cards.FromId(form.Id), false);
                }
            }) }, Shows(SchoolsPlayedHeld));

            // Infuse, Combo and Manathirst on one body.
            Power Grows(bool infused) => Cry((game, me, source, target) =>
            {
                if (!(source is Minion self)) return;
                if (me.IsComboActive) Buff(game, source, self, 2, 2);
                if (infused) Buff(game, source, self, 3, 3);
                if (KeywordRules.Manathirst(me, 8)) Buff(game, source, self, 4, 4);
            });
            RemixNathria.Infused(R, 86483, "NX2_005", Grows(false), 86486, Grows(true));
        }
    }
}
