using System;
using System.Linq;
using SabberStoneCore.Actions;
using SabberStoneCore.Auras;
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
    // The last Wild cards. Several are stand-ins for crafted decks.
    internal static class RemixEighthOdds
    {
        private delegate void Act(Game game, Controller me, IEntity source, IPlayable target);

        private static ISimpleTask Do(Act act) => Run((game, controller, source, target, stack) =>
            act(game, controller, source, target));

        private static Power Cry(Act act) => new Power { PowerTask = Do(act) };

        private static Trigger On(TriggerType type, Act act, TriggerSource who = TriggerSource.FRIENDLY) =>
            new Trigger(type) { TriggerSource = who, EitherTurn = who == TriggerSource.ALL, SingleTask = Do(act) };

        // Hooktusk: the other Pirates this player has summoned (on the board or dead).
        // untouchable-ok: counts Pirates summoned
        private static int PiratesSummoned(IPlayable admiral) => admiral.Controller.BoardZone
            .Concat(admiral.Controller.GraveyardZone.OfType<Minion>())
            .Count(m => m != admiral && m.IsRace(Race.PIRATE));
        // The card's effect and its hand glow (RemixKit.GlowsWhen) read this one rule.
        // "If you've Forged a card this game": a forged form is somewhere among your cards.
        private static bool Forged(IEntity source)
        {
            var me = source.Controller;
            var forms = Cards.All.Where(c => c[RemixForgeRules.Forge] == 1).Select(c => Cards.FromAssetId(c[(GameTag)3074])).ToHashSet(CardIdentity.Comparer);
            return me.HandZone.Concat<IPlayable>(me.GraveyardZone).Concat(me.SetasideZone)
                .Concat(me.BoardZone).Any(c => forms.Contains(c.Card)); // untouchable-ok: looks for any forged card
        }
        private static bool SevenPirates(IEntity source) => PiratesSummoned((IPlayable)source) >= 7;

        private static Trigger InHand(TriggerType type, Act act) => new Trigger(type)
            { TriggerSource = TriggerSource.FRIENDLY, TriggerActivation = TriggerActivation.HAND, SingleTask = Do(act) };

        private static IPlayable Hold(Controller owner, IEntity source, Card card)
        {
            if (card == null || owner.HandZone.IsFull) return null;
            var made = Entity.FromCard(owner, card, creator: source);
            owner.HandZone.Add(made);
            return made;
        }

        private static bool Spell(Card card) => card.Type == CardType.SPELL && !card.IsQuest && card[GameTag.QUEST] == 0;

        private static Minion[] Alive(Controller side) => side.BoardZone.Interactable.Where(m => !m.ToBeDestroyed).ToArray();

        // A marker on the player; it must carry a Trigger so that it exists without presentation history too.
        private static Enchantment Mark(Controller owner, IEntity source, string id)
        {
            Generic.AddEnchantmentBlock(owner.Game, Cards.FromId(id), (IPlayable)source, owner);
            var marker = Cards.FromId(id);
            return owner.AppliedEnchantments?.LastOrDefault(e => e.Card.IsSameCardAs(marker));
        }

        private static readonly string[] BasicPowers = { "CS2_034", "CS2_056", "DS1h_292", "CS2_017", "CS2_101",
            "CS1h_001", "CS2_083b", "CS2_049", "CS2_102" };

        private static void Power(Game game, Controller me, IEntity source, Card power) =>
            new ReplaceHeroPower(power).Process(game, me, (IPlayable)source, null);

        private static Card[] OtherPowers(Controller me) => BasicPowers.Select(Cards.FromId)
            .Where(power => me.Hero.HeroPower == null || !me.Hero.HeroPower.Card.IsSameCardAs(power)).ToArray();

        private static Card OtherPower(Game game, Controller me) => Pick(game, OtherPowers(me));

        // "Copied from the opponent": not in your own list, but in theirs.
        private static bool Borrowed(Controller me, Card card) => !me.DeckCards.Any(c => c.IsSameCardAs(card))
            && me.Opponent.DeckCards.Any(c => c.IsSameCardAs(card));

        private static void Replace(Game game, Controller me, IEntity source, IPlayable old, Card card, int discount = 0)
        {
            IPlayable made;
            if (old.Zone == me.HandZone)
                made = Generic.ChangeEntityBlock.Invoke(me, old, card, false) ?? old;
            else
            {
                me.SetasideZone.Add(me.DeckZone.Remove(old));
                made = Entity.FromCard(me, card, creator: source);
                me.DeckZone.Add(made, game.Random.Next(me.DeckZone.Count + 1));
            }
            if (discount > 0) made.Cost = Math.Max(0, made.Cost - discount);
        }

        private static void Redeck(Game game, Controller me, IEntity source, Card[] pool, int count, int discount = 0)
        {
            foreach (var card in me.DeckZone.ToArray())
                if (card != source) me.SetasideZone.Add(me.DeckZone.Remove(card));
            for (int i = 0; i < count && pool.Length > 0 && !me.DeckZone.IsFull; i++)
            {
                var made = Entity.FromCard(me, Pick(game, pool), creator: source);
                Generic.ShuffleIntoDeck(me, source, made, replaces: true);
                if (discount > 0) made.Cost = Math.Max(0, made.Cost - discount);
            }
        }

        private static readonly string[] TitanAuras = { "TTN_854e", "TTN_908e" };
        private static readonly string[] AlteracAuras = { "AV_147e", "AV_261e", "AV_262e2", "AV_127e", "AV_284e",
            "AV_344e", "AV_657e", "AV_664e2" };

        private static void Opening(Card card, Action<IPlayable> effect) => StartOfGameRules.Declare(card, effect);

        internal static void Apply(Action<int, string, Action<Card>> register)
        {
            var R = new Remix2019Registrar(register);

            // Hero powers, borrowed or swapped.
            R.Card(62894, "BAR_323", Cry((game, me, source, target) =>
            {
                DiscoverThen(game, me, source, OtherPowers(me), (g, c, s, chosen) =>
                {
                    var old = c.Hero.HeroPower?.Card;
                    Power(g, c, s, chosen);
                    c.Hero.HeroPower.Cost = 0;
                    var marker = Mark(c, s, "BAR_323e");
                    if (marker != null && old != null) marker[GameTag.TAG_SCRIPT_DATA_NUM_1] = old.AssetId;
                });
            }));
            R.Token(65738, "BAR_323e", new Power { Trigger = On(TriggerType.INSPIRE, (game, me, source, target) =>
            {
                var marker = (Enchantment)source;
                if (++marker[GameTag.TAG_SCRIPT_DATA_NUM_2] < 2)
                {
                    me.Hero.HeroPower.Cost = 0;
                    return;
                }
                if (marker[GameTag.TAG_SCRIPT_DATA_NUM_1] > 0)
                    Power(game, me, me.Hero, Cards.FromAssetId(marker[GameTag.TAG_SCRIPT_DATA_NUM_1]));
                marker.Remove();
            }) });
            R.Card(64673, "SW_050", new Power(), card => Opening(card, source =>
            {
                var me = source.Controller;
                Power(me.Game, me, source, OtherPower(me.Game, me));
                Mark(me, source, "SW_050e");
            }));
            R.Token(64674, "SW_050e", new Power { Trigger = On(TriggerType.AFTER_PLAY_CARD, (game, me, source, target) =>
            {
                if (!(game.CurrentEventData?.EventSource is IPlayable played) || played.Card.Class != CardClass.ROGUE) return;
                Power(game, me, me.Hero, Cards.FromId("CS2_083b"));
                ((Enchantment)source).Remove();
            }) });
            R.Card(64443, "SW_448", new Power(), card => Opening(card, source =>
            {
                var me = source.Controller;
                var spells = me.DeckCards.Where(c => c.Type == CardType.SPELL).ToArray();
                if (spells.Length > 0 && spells.All(c => c[GameTag.SPELL_SCHOOL] == 6))
                    Power(me.Game, me, source, Cards.FromId("EX1_625t"));
            }));
            R.Card(104594, "TOY_802", new Power
            {
                Traded = RemixKit.TradeUpgrades(),
                PowerTask = Do((game, me, source, target) =>
                {
                    int crystals = source[GameTag.TAG_SCRIPT_DATA_NUM_1];
                    me.UsedMana = Math.Max(0, me.UsedMana - crystals);
                })
            });

            // Trading lets you see more of the deck.
            R.Card(64487, "SW_045", new Power());

            // Flightmaster Dungar: the longer the path, the bigger its landing.
            R.Card(64727, "SW_079", Cry((game, me, source, target) =>
            {
                if (!(source is Minion)) return;
                var paths = new[] { "SW_079t", "SW_079t2", "SW_079t3" };
                Choose(game, me, source, paths.Select(Cards.FromId).ToArray(), (g, c, s, chosen) =>
                {
                    int path = Array.IndexOf(paths, chosen.Id);
                    if (!(s is Minion flyer) || flyer.Zone != c.BoardZone || !DormantRules.Make(flyer, 1 + 2 * path, null, s)) return;
                    var marker = Mark(c, s, "SW_079e" + (4 + path));
                    if (marker != null) marker[GameTag.TAG_SCRIPT_DATA_ENT_1] = s.Id;
                });
            }));
            var landings = new (int Dbf, string Id, Act Land)[]
            {
                (70194, "SW_079e4", (game, me, source, target) =>
                {
                    Summon(game, me, source, Cards.FromId("CS2_231"),
                        with: born => Buff(game, source, born, 1, 1));
                }),
                (70195, "SW_079e5", (game, me, source, target) =>
                    me.Hero.TakeHeal((IPlayable)me.Hero, Math.Min(10, me.Hero.BaseHealth - me.Hero.Health))),
                (70196, "SW_079e6", (game, me, source, target) =>
                {
                    for (int i = 0; i < 12 && game.State != State.COMPLETE; i++)
                    {
                        var foes = new ICharacter[] { me.Opponent.Hero }.Concat(Alive(me.Opponent)).ToArray();
                        Damage(source, Pick(game, foes), 1);
                    }
                }),
            };
            foreach (var landing in landings)
            {
                var land = landing.Land;
                R.Token(landing.Dbf, landing.Id, new Power { Trigger = On(TriggerType.TURN_START, (game, me, source, target) =>
                {
                    var marker = (Enchantment)source;
                    var flyer = me.BoardZone.FirstOrDefault( // untouchable-ok: looks for the sleeping flyer itself
                        m => m.Id == marker[GameTag.TAG_SCRIPT_DATA_ENT_1]);
                    if (flyer != null) DormantRules.Count(marker, marker.Card[GameTag.SCORE_VALUE_1] - (flyer.IsDormant ? DormantRules.TurnsRemaining(flyer) : 0)); // untouchable-ok: the same flyer
                    // untouchable-ok: the flyer is Dormant until it lands
                    if (flyer != null && flyer.IsDormant) return;
                    if (flyer != null) land(game, me, source, null);
                    marker.Remove();
                }) });
            }

            // Stats that answer to other stats.
            R.Card(64384, "SW_436", new Power { Trigger = new MultiTrigger(
                On(TriggerType.AFTER_PLAY_CARD, Riled),
                On(TriggerType.AFTER_CAST, Riled),
                On(TriggerType.EQUIP_WEAPON, Riled),
                On(TriggerType.INSPIRE, Riled),
                On(TriggerType.TURN_END, (game, me, source, target) =>
                    ((IPlayable)source)[GameTag.TAG_SCRIPT_DATA_NUM_2] = 0)) });
            // "Wherever this is": the stat-gain listener hears this minion's gains in hand, deck and board. The doubling is
            // created by this minion, so it does not double again. (A board-only poll missed held gains and, without the
            // Battlecry's baseline, doubled a summoned or copied Saidan's own base stats.)
            R.Card(72810, "AV_345", new Power(), card => StatGainRules.DeclareListener(card, (self, gain) =>
            {
                if (gain.TargetId != self.Id || gain.SourceId == self.Id) return;
                HandHistoryRules.Activation(self, () => Buff(self.Game, self, self, gain.Attack, gain.Health));
            }));

            R.Card(70395, "AV_298", new Power { Aura = new AdaptiveCostEffect(p =>
                p.Controller.PlayHistory.Count(e => e.SourceCard.Class != CardClass.ROGUE && e.SourceCard.Class != CardClass.NEUTRAL)
                + p.Controller.HandZone.Count(c => c.Card.Class != CardClass.ROGUE && c.Card.Class != CardClass.NEUTRAL)) });
            R.Card(97404, "TTN_088", new Power { Aura = new AdaptiveCostEffect(p => RevealedSecrets(p.Controller).Length) });

            // Kazakusan: a deck of Treasures, played here by random Legendaries.
            R.Card(71684, "ONY_005", Cry((game, me, source, target) =>
            {
                if (!RemixIf.FourOtherDragons(source)) return;
                Redeck(game, me, source, Remix2019.Pool(game, source, c => c.Rarity == Rarity.LEGENDARY
                    && c.Type != CardType.HERO), 10, 2);
            }), RemixKit.GlowsWhen(RemixIf.FourOtherDragons, Shows(OtherDragonsPlayed)));
            R.Card(72495, "TSC_934", Cry((game, me, source, target) =>
            {
                if (!SevenPirates(source)) return;
                var them = me.Opponent;
                foreach (int plunder in Some(game, new[] { 0, 1, 2 }, 2).ToArray())
                {
                    if (plunder == 0)
                        foreach (var card in Some(game, them.HandZone.ToArray(), 3).ToArray())
                        {
                            var held = card.Card;
                            them.SetasideZone.Add(them.HandZone.Remove(card));
                            Hold(me, source, held);
                        }
                    else if (plunder == 1)
                        foreach (var card in Some(game, them.DeckZone.ToArray(), 3).ToArray())
                        {
                            var held = card.Card;
                            them.SetasideZone.Add(them.DeckZone.Remove(card));
                            Hold(me, source, held);
                        }
                    else
                        foreach (var minion in Some(game, Alive(them), 2).ToArray())
                            if (!me.BoardZone.IsFull)
                                new ControlTask(EntityType.TARGET).Process(game, me, source, minion, new TaskStack());
                }
            }), RemixKit.GlowsWhen(SevenPirates, Shows(PiratesSummoned)));

            // Cards copied from the opponent.
            R.Card(78405, "REV_011", new Power { Trigger = On(TriggerType.AFTER_PLAY_CARD, (game, me, source, target) =>
            {
                if (!(game.CurrentEventData?.EventSource is IPlayable played) || played == source
                    || !Borrowed(me, played.Card)) return;
                var them = me.Opponent;
                var original = them.HandZone.FirstOrDefault(c => c.Card.IsSameCardAs(played.Card));
                if (original != null) them.SetasideZone.Add(them.HandZone.Remove(original));
                else
                {
                    original = them.DeckZone.FirstOrDefault(c => c.Card.IsSameCardAs(played.Card));
                    if (original == null) return;
                    them.SetasideZone.Add(them.DeckZone.Remove(original));
                }
                Hold(me, source, played.Card);
            }) });
            R.Card(79745, "MAW_023", Cry((game, me, source, target) =>
            {
                if (!(target is Minion chosen)) return;
                var marker = Mark(me, source, "MAW_023e");
                if (marker != null) marker[GameTag.TAG_SCRIPT_DATA_ENT_1] = chosen.Id;
            }), Targets((PlayReq.REQ_TARGET_TO_PLAY, 0), (PlayReq.REQ_MINION_TARGET, 0)));
            R.Token(79746, "MAW_023e", new Power { Trigger = On(TriggerType.AFTER_PLAY_CARD, (game, me, source, target) =>
            {
                if (!(game.CurrentEventData?.EventSource is IPlayable played) || !Borrowed(me, played.Card)) return;
                var marker = (Enchantment)source;
                AllMinions(game).FirstOrDefault(m => m.Id == marker[GameTag.TAG_SCRIPT_DATA_ENT_1])?.Destroy();
                marker.Remove();
            }) });

            R.Card(79767, "REV_018", new Power(), card => Opening(card, source => source.Controller.Hero.BaseHealth = 40));

            R.Card(79535, "REV_377", new Power { Trigger = On(TriggerType.ZONE, (game, me, source, target) =>
            {
                var added = target;
                if (added == null || added.Zone != me.HandZone || added == source
                    || added[GameTag.TAG_SCRIPT_DATA_ENT_2] == source.Id
                    || added.Card.Class == me.HeroClass || added.Card.Class == CardClass.NEUTRAL || me.HandZone.IsFull) return;
                added[GameTag.TAG_SCRIPT_DATA_ENT_2] = source.Id;
                var copy = Entity.FromCard(me, added.Card, creator: source);
                copy[GameTag.TAG_SCRIPT_DATA_ENT_2] = source.Id;
                me.HandZone.Add(copy);
            }) });

            // Halkias hides in a Secret.
            R.Card(77152, "REV_829", new Power { DeathrattleTask = Do((game, me, source, target) =>
            {
                var secrets = me.SecretZone.Where(s => s.Card.IsSecret).ToArray();
                if (secrets.Length == 0) return;
                var marker = Mark(me, source, "REV_829e");
                if (marker != null) marker[GameTag.TAG_SCRIPT_DATA_ENT_1] = Pick(game, secrets).Id;
            }) }, card => card.Tags[GameTag.STEALTH] = 1);
            R.Token(79614, "REV_829e", new Power { Trigger = On(TriggerType.SECRET_REVEALED, (game, me, source, target) =>
            {
                var marker = (Enchantment)source;
                if ((target ?? game.CurrentEventData?.EventSource)?.Id != marker[GameTag.TAG_SCRIPT_DATA_ENT_1]) return;
                if (!me.BoardZone.IsFull) Summon(game, me, me.Hero, Cards.FromId("REV_829"));
                marker.Remove();
            }) });

            // Infusing, the other two ways.
            R.Card(79928, "REV_843", new Power
            {
                Trigger = InHand(TriggerType.DEATH, (game, me, source, target) =>
                {
                    var held = (IPlayable)source;
                    if (held.Zone != me.HandZone || !((target ?? game.CurrentEventData?.EventSource) is Minion fallen)) return;
                    if (held[GameTag.TAG_SCRIPT_DATA_ENT_1] >= Math.Max(3, held.Card[GameTag.TAG_SCRIPT_DATA_NUM_1])) return;
                    held[GameTag.TAG_SCRIPT_DATA_ENT_1]++;
                    held[GameTag.TAG_SCRIPT_DATA_ENT_2] += fallen.AttackDamage;
                }),
                PowerTask = Do((game, me, source, target) =>
                {
                    // Infuse: only an Infused golem (3 friendly deaths while held) gains the stored Attack.
                    var golem = (IPlayable)source;
                    if (golem[GameTag.TAG_SCRIPT_DATA_ENT_1] < Math.Max(3, golem.Card[GameTag.TAG_SCRIPT_DATA_NUM_1])) return;
                    int power = golem[GameTag.TAG_SCRIPT_DATA_ENT_2];
                    if (power > 0 && source is Minion self) Buff(game, source, self, power, power);
                })
            }, Shows(RemixNathria.InfuseLeft));
            // The deck cards count the death; an Infuse card that reached its count turns Infused when drawn
            // (RemixNathria.Infused). Only minions Infuse (a weapon's death also raises DEATH).
            R.Card(79778, "MAW_031", new Power { Trigger = On(TriggerType.DEATH, (game, me, source, target) =>
            {
                if (!(target is Minion fallen)) return;
                foreach (var card in me.DeckZone)
                    if (card.Card.Text?.Contains("Infuse") == true && RemixNathria.InfuseCounts(card.Card, fallen))
                    {
                        card[GameTag.TAG_SCRIPT_DATA_ENT_1]++;
                        if (card.Card.Id == "REV_843") card[GameTag.TAG_SCRIPT_DATA_ENT_2] += fallen.AttackDamage;
                    }
            }) });

            R.Card(79779, "MAW_032", new Power());
            R.Card(86557, "RLK_218", Cry((game, me, source, target) =>
            {
                me.Hero[GameTag.CANT_BE_TARGETED_BY_SPELLS] = 1;
                me.Opponent.Hero[GameTag.CANT_BE_TARGETED_BY_SPELLS] = 1;
                Mark(me, source, "RLK_218e");
            }));
            R.Token(90904, "RLK_218e", new Power { Trigger = On(TriggerType.TURN_END, (game, me, source, target) =>
            {
                game.Player1.Hero[GameTag.CANT_BE_TARGETED_BY_SPELLS] = 0;
                game.Player2.Hero[GameTag.CANT_BE_TARGETED_BY_SPELLS] = 0;
                ((Enchantment)source).Remove();
            }, TriggerSource.ALL) });

            // Minions paid with Armor: free now, the Armor goes when they land.
            R.Card(85054, "RLK_659", Cry((game, me, source, target) =>
            {
                me.Hero.GainArmor((IPlayable)source, 5);
                var marker = Mark(me, source, "RLK_659e");
                if (marker == null) return;
                foreach (var minion in me.HandZone.OfType<Minion>().Where(m => m != source && m.Cost > 0))
                {
                    minion[GameTag.TAG_SCRIPT_DATA_ENT_2] = minion.Cost;
                    minion.Cost = 0;
                }
            }));
            void Settle(Controller me, Enchantment marker)
            {
                foreach (var held in me.HandZone.Where(c => c is Minion && c[GameTag.TAG_SCRIPT_DATA_ENT_2] > 0))
                {
                    held.Cost = held[GameTag.TAG_SCRIPT_DATA_ENT_2];
                    held[GameTag.TAG_SCRIPT_DATA_ENT_2] = 0;
                }
                marker.Remove();
            }
            R.Token(86185, "RLK_659e", new Power { Trigger = new MultiTrigger(
                On(TriggerType.AFTER_PLAY_MINION, (game, me, source, target) =>
                {
                    if (!(game.CurrentEventData?.EventSource is Minion landed)) return;
                    int price = landed[GameTag.TAG_SCRIPT_DATA_ENT_2];
                    if (price == 0) return;
                    landed[GameTag.TAG_SCRIPT_DATA_ENT_2] = 0;
                    me.Hero.Armor = Math.Max(0, me.Hero.Armor - price);
                    var marker = (Enchantment)source;
                    if (++marker[GameTag.TAG_SCRIPT_DATA_NUM_1] >= 3) Settle(me, marker);
                }),
                On(TriggerType.TURN_END, (game, me, source, target) => Settle(me, (Enchantment)source))) });

            R.Card(93434, "RLK_677", new Power { Trigger = new Trigger(TriggerType.TARGET)
            {
                TriggerSource = TriggerSource.ENEMY,
                SingleTask = Do((game, me, source, target) =>
                {
                    if (!(game.CurrentEventData?.EventSource is Spell spell)
                        || !(game.CurrentEventData.EventTarget is Minion aimed) || aimed == source
                        || !(source is Minion self) || self.ToBeDestroyed) return;
                    spell.CardTarget = self.Id;
                    game.CurrentEventData.EventTarget = self;
                })
            } });
            R.Card(84229, "RLK_912", new Power());

            // Polarity: its discount moves between odd and even cards each turn.
            R.Card(86722, "NX2_033", new Power { Aura = new Aura(AuraType.HAND, SabberStoneCore.Enchants.Effects.ReduceCost(2))
            {
                Condition = new SelfCondition(p => p.Card.Cost % 2 == p.Game.Turn % 2),
                Restless = true
            } }, card => card.Tags[GameTag.TAUNT] = 1);

            // Festival and its neighbours.
            R.Card(90749, "ETC_080", Cry((game, me, source, target) =>
                Discover(game, me, source, ClassPool(game, source, me.HeroClass, c => c.Type != CardType.HERO),
                    ChoiceAction.HAND, Do((g, c, s, t) => { }))));
            R.Card(91078, "ETC_087", Cry((game, me, source, target) =>
            {
                me[GameTag.MAXRESOURCES] = 11;
                me[GameTag.MAXHANDSIZE] = 11;
            }));
            R.Card(92332, "ETC_113", Cry((game, me, source, target) =>
            {
                foreach (var card in me.HandZone.Where(c => c != source).ToArray())
                    if (!me.DeckZone.IsFull)
                        Generic.ShuffleIntoDeck(me, source, Entity.FromCard(me, card.Card, creator: source));
            }));
            var monkeys = new (int Dbf, string Id, string Next)[]
                { (97362, "ETC_207", "ETC_207t"), (97440, "ETC_207t", "ETC_207t2"), (97441, "ETC_207t2", null) };
            foreach (var monkey in monkeys)
            {
                var next = monkey.Next;
                R.Card(monkey.Dbf, monkey.Id, Cry((game, me, source, target) =>
                {
                    var friend = Summon(game, me, source, Cards.FromId("CS2_231"));
                    if (friend != null)
                    {
                        Buff(game, source, friend, 0, 3);
                        friend.HasTaunt = true;
                    }
                    if (next != null) Hold(me, source, Cards.FromId(next));
                }));
            }

            // Rock Duel: whoever leaves Mana unspent takes 8.
            R.Card(96621, "JAM_037", Cry((game, me, source, target) =>
            {
                if (KeywordRules.Finale(me)) Mark(me, source, "SCH_199t17e");
            }));
            R.Token(60586, "SCH_199t17e", new Power { Trigger = On(TriggerType.TURN_END, (game, me, source, target) =>
            {
                var current = game.CurrentPlayer;
                if (current.RemainingMana > 0) Damage(source, current.Hero, 8);
            }, TriggerSource.ALL) });

            // Magnetism.
            R.Card(97380, "TTN_087", new Power
            {
                PowerTask = Do((game, me, source, target) => RemixTitans.Magnetize(game, source))
            }, card => card.Tags[GameTag.RUSH] = 1);
            R.Card(98023, "TTN_732", new Power());
            R.Card(96910, "TTN_906", new Power());
            // Each kept part is a given Deathrattle on the host; it arrives here as the trigger's target.
            R.Token(103036, "TOY_330e", new Power { DeathrattleTask = Do((game, me, source, target) =>
            {
                if (target != null) Hold(me, source, Cards.FromAssetId(target[GameTag.TAG_SCRIPT_DATA_NUM_1]));
            }) });

            R.Card(97626, "TTN_718", Cry((game, me, source, target) =>
            {
                if (me.DeckCards.Count > 0) Hold(me, source, Pick(game, me.DeckCards));
            }));
            R.Card(98520, "TTN_751", Cry((game, me, source, target) =>
            {
                if (!Forged(source)) return;
                var pool = Remix2019.Pool(game, source, c => c.Type == CardType.WEAPON);
                if (pool.Length == 0) return;
                var weapon = (Weapon)Entity.FromCard(me, Pick(game, pool), creator: source);
                weapon.AttackDamage += 2;
                Equip(me, weapon);
            }), RemixKit.GlowsWhen(Forged));

            // Your next healing effect turns into damage, whenever it comes: HealingRules.Heal spends the marker on the first
            // heal, as it does Ruby Sanctum's. Writing RestoreToDamage switched off an Auchenai Soulpriest's aura too.
            R.Card(101493, "YOG_300", Cry((game, me, source, target) =>
                Enchantment.GetInstance(me, (IPlayable)source, me, Cards.FromId("YOG_300e"))),
                card => HealingRules.DeclareNextHealConverter(101496)); // YOG_300e
            R.Token(101496, "YOG_300e", new Power());
            R.Card(101097, "YOG_522", Cry((game, me, source, target) => Mark(me, source, "YOG_522e")));
            // The next spell cast is the one whose cast this marker sees (not Conductivity itself). Its target's neighbours are
            // taken when it is cast, before it resolves: a target it kills leaves the board and shifts the minions to its
            // right. A spell without a minion target uses the marker up too.
            R.Token(101098, "YOG_522e", new Power { Trigger = new MultiTrigger(
                On(TriggerType.CAST_SPELL, (game, me, source, target) =>
                {
                    var marker = (Enchantment)source;
                    if (marker[GameTag.TAG_SCRIPT_DATA_NUM_1] != 0 || !(target is Spell spell)) return;
                    marker[GameTag.TAG_SCRIPT_DATA_NUM_1] = spell.Id;
                    if (game.CurrentEventData?.EventSource != spell || !(game.CurrentEventData.EventTarget is Minion aimed)
                        || aimed.Zone?.Type != Zone.PLAY) return;
                    var next = aimed.Controller.BoardZone.Interactable
                        .Where(m => Math.Abs(m.ZonePosition - aimed.ZonePosition) == 1).ToArray();
                    if (next.Length > 0) marker[GameTag.TAG_SCRIPT_DATA_ENT_1] = next[0].Id;
                    if (next.Length > 1) marker[GameTag.TAG_SCRIPT_DATA_ENT_2] = next[1].Id;
                }),
                On(TriggerType.AFTER_CAST, (game, me, source, target) =>
                {
                    var marker = (Enchantment)source;
                    if (!(game.CurrentEventData?.EventSource is Spell spell) || marker[GameTag.TAG_SCRIPT_DATA_NUM_1] != spell.Id) return;
                    var next = new[] { marker[GameTag.TAG_SCRIPT_DATA_ENT_1], marker[GameTag.TAG_SCRIPT_DATA_ENT_2] }
                        .Where(id => id != 0 && game.IdEntityDic.ContainsKey(id)).Select(id => game.IdEntityDic[id]).OfType<Minion>()
                        .Where(m => m.Zone?.Type == Zone.PLAY && !m.Untouchable).ToArray();
                    marker.Remove();
                    if (spell.IsCountered) return;
                    foreach (var neighbour in next)
                        if (game.State != State.COMPLETE && !neighbour.ToBeDestroyed)
                            spell.Card.Power?.PowerTask?.Process(game, me, spell, neighbour, new TaskStack());
                }),
                On(TriggerType.TURN_END, (game, me, source, target) => ((Enchantment)source).Remove())) });

            // A small stand-in for the anomalies.
            R.Card(101841, "YOG_530", new Power(), card =>
            {
                card.Tags[GameTag.TAUNT] = 1;
                card.Tags[GameTag.LIFESTEAL] = 1;
                Opening(card, source =>
                {
                    var me = source.Controller;
                    var game = me.Game;
                    if (!Pick(game, new[] { true, false })) return;
                    int anomaly = Pick(game, new[] { 0, 1, 2 });
                    foreach (var side in new[] { game.Player1, game.Player2 })
                    {
                        if (anomaly == 0) side.Hero.BaseHealth += 10;
                        else if (anomaly == 1) { Generic.Draw(side); Generic.Draw(side); }
                        else
                            foreach (var minion in side.DeckZone.OfType<Minion>().ToArray())
                                Buff(game, source, minion, 1, 1);
                    }
                });
            });

            // Theldurin's Mirage.
            void Shimmer(Game game, Controller me, IEntity source, IPlayable held)
            {
                var pool = me.DeckZone.OfType<Minion>().Select(m => m.Card).ToArray();
                if (pool.Length == 0 || held.Zone != me.HandZone) return;
                var next = Generic.ChangeEntityBlock.Invoke(me, held, Pick(game, pool), true) ?? held;
                Enchant(game, next, "WW_337e", next);
            }
            R.Card(100124, "WW_337", Cry((game, me, source, target) =>
            {
                if (RemixKit.StartedUnique(me))
                    Hold(me, source, Cards.FromId("WW_337t"));
            }), RemixKit.GlowsWhenStartedUnique);
            R.Card(101422, "WW_337t", new Power { Trigger = InHand(TriggerType.TURN_START, (game, me, source, target) =>
                Shimmer(game, me, source, (IPlayable)source)) });
            R.Token(101444, "WW_337e", new Power { Trigger = On(TriggerType.TURN_START, (game, me, source, target) =>
            {
                if (((Enchantment)source).Target is IPlayable held) Shimmer(game, me, source, held);
            }) });

            // The Badlands Jail.
            R.Card(100641, "WW_359", Cry((game, me, source, target) =>
            {
                if (!RemixIf.Health20OrLess(source) || me.BoardZone.IsFull) return;
                var jail = (BoardObject)Entity.FromCard(me, Cards.FromId("WW_359t"), creator: source);
                Generic.PlayLocation(me, game, jail, -1, true);
            }), RemixKit.GlowsWhen(RemixIf.Health20OrLess));
            R.Card(103339, "WW_359t", new Power
            {
                LocationActivation = new LocationActivation
                {
                    Target = LocationTargetKind.Minion,
                    Task = Do((game, me, source, target) =>
                    {
                        if (target is Minion prisoner) DormantRules.Make(prisoner, 3, null, source);
                    })
                }
            });

            // Zilliax: two random modules.
            R.Card(102983, "TOY_330", Cry((game, me, source, target) =>
            {
                if (!(source is Minion self)) return;
                foreach (var module in Some(game, new[] { 0, 1, 2, 3, 4, 5 }, 2).ToArray())
                    switch (module)
                    {
                        case 0: GainRush(self); break;
                        case 1: self.HasTaunt = true; break;
                        case 2: self.HasDivineShield = true; break;
                        case 3: self.HasLifeSteal = true; break;
                        case 4: self[GameTag.REBORN] = 1; break;
                        default: self[GameTag.POISONOUS] = 1; break;
                    }
            }));

            // Splendiferous Whizbang: an experimental deck of one class.
            R.Card(104819, "TOY_700", new Power(), card => Opening(card, source =>
            {
                var me = source.Controller;
                var game = me.Game;
                var cls = Pick(game, new[] { CardClass.DRUID, CardClass.HUNTER, CardClass.MAGE, CardClass.PALADIN,
                    CardClass.PRIEST, CardClass.ROGUE, CardClass.SHAMAN, CardClass.WARLOCK, CardClass.WARRIOR });
                Redeck(game, me, source, ClassPool(game, source, cls, c => c.Type != CardType.HERO), me.DeckZone.Count);
            }));

            // The first Whizbang deals in the same way.
            R.Card(50477, "BOT_914", new Power(), card => Opening(card, source =>
            {
                var me = source.Controller;
                var game = me.Game;
                Redeck(game, me, source, ClassPool(game, source, me.HeroClass, c => c.Type != CardType.HERO), me.DeckZone.Count);
            }));

            R.Card(103630, "TOY_809", Cry((game, me, source, target) =>
            {
                foreach (var card in me.SecretZone.Auras.Cast<IPlayable>().Concat(me.HandZone).Concat(me.DeckZone).ToArray())
                    AuraSpellRules.Extend(card);
                // Older Auras in play are enchantments with their own turn counters: take one turn back from each.
                foreach (var timer in me.AppliedEnchantments?.ToArray() ?? Array.Empty<Enchantment>())
                {
                    var counter = Array.IndexOf(TitanAuras, timer.Card.Id) >= 0 ? GameTag.TAG_SCRIPT_DATA_ENT_1
                        : Array.IndexOf(AlteracAuras, timer.Card.Id) >= 0 ? GameTag.TAG_SCRIPT_DATA_NUM_2 : default(GameTag);
                    if (counter != default(GameTag)) timer[counter]--;
                }
            }));

            // A sidequest for loot.
            R.Card(109463, "VAC_464", Cry((game, me, source, target) => Mark(me, source, "SCH_199t7e")));
            R.Token(62092, "SCH_199t7e", new Power { Trigger = On(TriggerType.AFTER_PLAY_CARD, (game, me, source, target) =>
            {
                if (!(game.CurrentEventData?.EventSource is IPlayable played)
                    || played.Card.Class == me.HeroClass || played.Card.Class == CardClass.NEUTRAL) return;
                var marker = (Enchantment)source;
                if (++marker[GameTag.TAG_SCRIPT_DATA_NUM_1] < 3) return;
                var pool = Remix2019.Pool(game, source, c => c.Rarity == Rarity.LEGENDARY && c.Type != CardType.HERO);
                DiscoverThen(game, me, me.Hero, pool, (g, c, s, first) =>
                {
                    Hold(c, s, first);
                    DiscoverThen(g, c, s, pool, (g2, c2, s2, second) => Hold(c2, s2, second));
                });
                marker.Remove();
            }) });

            // A custom 1-Cost Potion with two random effects.
            R.Card(106374, "VAC_523", Cry((game, me, source, target) =>
            {
                var potion = Hold(me, source, Cards.FromId("VAC_523t"));
                if (potion == null) return;
                var parts = Some(game, new[] { 1, 2, 3, 4, 5, 6 }, 2).ToArray();
                potion[GameTag.TAG_SCRIPT_DATA_NUM_1] = parts[0];
                potion[GameTag.TAG_SCRIPT_DATA_NUM_2] = parts[1];
            }));
            R.Card(109439, "VAC_523t", Cry((game, me, source, target) =>
            {
                var potion = (IPlayable)source;
                foreach (int part in new[] { potion[GameTag.TAG_SCRIPT_DATA_NUM_1], potion[GameTag.TAG_SCRIPT_DATA_NUM_2] })
                    switch (part)
                    {
                        case 1:
                            foreach (var foe in Alive(me.Opponent)) Damage(source, foe, 1, spell: true);
                            break;
                        case 2: Damage(source, me.Opponent.Hero, 3, spell: true); break;
                        case 3: me.Hero.TakeHeal(potion, Math.Min(4, me.Hero.BaseHealth - me.Hero.Health)); break;
                        case 4: Generic.Draw(me); break;
                        case 5:
                            foreach (var friend in Alive(me)) Buff(game, source, friend, 1, 1);
                            break;
                        case 6:
                            foreach (var foe in Some(game, Alive(me.Opponent), 2).ToArray()) foe.IsFrozen = true;
                            break;
                    }
            }));

            // Two slices of bread make a sandwich of every minion in play.
            var tags = new[] { GameTag.TAG_SCRIPT_DATA_NUM_1, GameTag.TAG_SCRIPT_DATA_NUM_2,
                GameTag.TAG_SCRIPT_DATA_ENT_1, GameTag.TAG_SCRIPT_DATA_ENT_2 };
            R.Card(106377, "VAC_525", new Power
            {
                PowerTask = Do((game, me, source, target) => Hold(me, source, Cards.FromId("VAC_525t1"))),
                DeathrattleTask = Do((game, me, source, target) => Hold(me, source, Cards.FromId("VAC_525t1")))
            });
            R.Card(109194, "VAC_525t1", Cry((game, me, source, target) =>
            {
                var other = me.HandZone.FirstOrDefault(c => c != source && c.Card.IsSameCardAs(((IPlayable)source).Card));
                if (other == null) return;
                me.SetasideZone.Add(me.HandZone.Remove(other));
                var sandwich = Hold(me, source, Cards.FromId("VAC_525t2"));
                if (sandwich == null) return;
                int slot = 0;
                foreach (var minion in Alive(me.Opponent).Concat(Alive(me)).Take(tags.Length))
                {
                    sandwich[tags[slot++]] = minion.Card.AssetId;
                    minion.Controller.SetasideZone.Add(minion.Controller.BoardZone.Remove(minion));
                }
            }), card => card.HideStat = false);
            R.Card(109195, "VAC_525t2", Cry((game, me, source, target) =>
            {
                foreach (var tag in tags)
                    if (((IPlayable)source)[tag] > 0 && !me.BoardZone.IsFull)
                        Summon(game, me, source, Cards.FromAssetId(((IPlayable)source)[tag]));
            }));

            R.Card(107807, "VAC_941", Cry((game, me, source, target) =>
            {
                Power(game, me, source, Cards.FromId("CS2_056"));
                var pool = ClassPool(game, source, CardClass.WARLOCK, c => c.Type != CardType.HERO);
                foreach (var card in me.HandZone.Concat<IPlayable>(me.DeckZone)
                    .Where(c => c != source && c.Card.Class != CardClass.WARLOCK).ToArray())
                    if (pool.Length > 0) Replace(game, me, source, card, Pick(game, pool), 1);
            }));
            R.Card(107891, "VAC_949", Cry((game, me, source, target) =>
            {
                me[GameTag.MAXRESOURCES] += 3;
                if (me.BaseMana < me[GameTag.MAXRESOURCES])
                {
                    me.BaseMana++;
                    me.UsedMana++;
                }
            }));

            // An endless portal of Demons.
            void Demons(Game game, Controller me, IEntity source, int grown)
            {
                var pool = Remix2019.Pool(game, source, c => c.Type == CardType.MINION && c.IsRace(Race.DEMON));
                while (me.DeckZone.Count < 10 && pool.Length > 0)
                {
                    var demon = (Minion)Entity.FromCard(me, Pick(game, pool), creator: me.Hero);
                    Generic.ShuffleIntoDeck(me, source, demon, replaces: grown == 0);
                    if (grown > 0) Buff(game, me.Hero, demon, grown, grown);
                }
            }
            R.Card(112361, "GDB_145", Cry((game, me, source, target) =>
            {
                foreach (var card in me.DeckZone.ToArray()) me.SetasideZone.Add(me.DeckZone.Remove(card));
                Demons(game, me, source, 0);
                Mark(me, source, "GDB_145e");
            }));
            R.Token(112362, "GDB_145e", new Power { Trigger = On(TriggerType.TURN_START, (game, me, source, target) =>
            {
                var marker = (Enchantment)source;
                marker[GameTag.TAG_SCRIPT_DATA_NUM_1] += 2;
                foreach (var demon in me.DeckZone.OfType<Minion>().ToArray()) Buff(game, me.Hero, demon, 2, 2);
                Demons(game, me, me.Hero, marker[GameTag.TAG_SCRIPT_DATA_NUM_1]);
            }) });

            // Replicating Spores.
            R.Card(110921, "GDB_234", Cry((game, me, source, target) => CastCopy(game, me, source, Cards.FromId("GDB_234t"))),
                card => Opening(card, source =>
                {
                    var me = source.Controller;
                    for (int i = 0; i < 7 && !me.DeckZone.IsFull; i++)
                        Generic.ShuffleIntoDeck(me, source, Entity.FromCard(me, Cards.FromId("GDB_234t"), creator: source));
                }));
            // Replicating Spore: "Summon a random 5-Cost minion. Your future Replicating Spores summon it as well." Each Spore keeps
            // the minion it rolled (its dbf id in TAG_SCRIPT_DATA_NUM_1) and its place among this player's Spores (NUM_2), so a
            // snapshot keeps the list: the third Spore summons C, then A and B. remix 8.40: each one summoned only its own.
            R.Card(111919, "GDB_234t", Cry((game, me, source, target) =>
            {
                var earlier = game.IdEntityDic.Values.Where(e => e != null && e != source && e.Card.Id == "GDB_234t"
                        && e.Controller == me && e[GameTag.TAG_SCRIPT_DATA_NUM_1] != 0)
                    .OrderBy(e => e[GameTag.TAG_SCRIPT_DATA_NUM_2]).ToArray();
                var spore = (IPlayable)source;
                var pool = Remix2019.Pool(game, source, c => c.Type == CardType.MINION && c.Cost == 5);
                if (pool.Length > 0)
                {
                    var rolled = Pick(game, pool);
                    spore[GameTag.TAG_SCRIPT_DATA_NUM_1] = rolled.AssetId;
                    spore[GameTag.TAG_SCRIPT_DATA_NUM_2] = earlier.Length == 0 ? 1 : earlier[^1][GameTag.TAG_SCRIPT_DATA_NUM_2] + 1;
                    if (!me.BoardZone.IsFull) Summon(game, me, source, rolled);
                }
                foreach (var before in earlier)
                {
                    if (me.BoardZone.IsFull) break;
                    var card = Cards.FromAssetId(before[GameTag.TAG_SCRIPT_DATA_NUM_1]);
                    if (card != null) Summon(game, me, source, card);
                }
            }));

            // The Galaxy's Lens: the next spell happens a second time.
            R.Card(110876, "GDB_447", new Power { DeathrattleTask = Do((game, me, source, target) =>
                Mark(me, source, "SCH_199t29e")) });
            R.Token(80441, "SCH_199t29e", new Power { Trigger = On(TriggerType.AFTER_CAST, (game, me, source, target) =>
            {
                if (!(game.CurrentEventData?.EventSource is Spell spell)) return;
                ((Enchantment)source).Remove();
                CastCopy(game, me, me.Hero, spell.Card);
            }) });

            R.Card(110940, "GDB_854", Cry((game, me, source, target) =>
            {
                var choices = Remix2019.Pool(game, source, c => Spell(c) && c.ChooseOne
                    && Cards.Find(c.Id + "a") != null && Cards.Find(c.Id + "b") != null);
                for (int i = 0; i < 2 && choices.Length > 0 && game.State != State.COMPLETE; i++)
                {
                    var half = Pick(game, choices).Id + Pick(game, new[] { "a", "b" });
                    CastCopy(game, me, source, Cards.FromId(half));
                }
            }));

            R.Card(111292, "GDB_873", Cry((game, me, source, target) =>
            {
                Discover(game, me, source, DiscoverPool(game, source, me.HeroClass, c => c.Type == CardType.MINION
                    && c.Power?.ComboTask != null), ChoiceAction.HAND, Do((g, c, s, t) => { }));
                Mark(me, source, "GDB_873e");
            }));
            R.Token(111335, "GDB_873e", new Power { Trigger = On(TriggerType.AFTER_PLAY_MINION, (game, me, source, target) =>
            {
                if (!(game.CurrentEventData?.EventSource is Minion played) || played.Card.Power?.ComboTask == null
                    || !me.IsComboActive) return;
                ((Enchantment)source).Remove();
                played.Card.Power.ComboTask.Process(game, me, played, game.CurrentEventData.EventTarget as IPlayable, new TaskStack());
            }) });

            // Transfer Student: one of the boards' effects, picked at random.
            R.Card(58947, "SCH_199", Cry((game, me, source, target) =>
            {
                if (!(source is Minion self)) return;
                switch (Pick(game, new[] { 0, 1, 2, 3 }))
                {
                    case 0: self.HasDivineShield = true; break;
                    case 1:
                        var foes = new ICharacter[] { me.Opponent.Hero }.Concat(Alive(me.Opponent)).ToArray();
                        Damage(source, Pick(game, foes), 2);
                        break;
                    case 2:
                        var held = me.HandZone.OfType<Minion>().Where(m => m != source).ToArray();
                        if (held.Length > 0) Buff(game, source, Pick(game, held), 2, 2);
                        break;
                    default: Generic.Draw(me); break;
                }
            }));
        }

        // Lothraxion's kin: +2 Attack each time your hero's Attack goes up.
        private static void Riled(Game game, Controller me, IEntity source, IPlayable target)
        {
            if (!(source is Minion self) || self.ToBeDestroyed) return;
            int now = me.Hero.TotalAttackDamage;
            if (now > self[GameTag.TAG_SCRIPT_DATA_NUM_2]) Buff(game, source, self, 2, 0);
            self[GameTag.TAG_SCRIPT_DATA_NUM_2] = now;
        }
    }
}
