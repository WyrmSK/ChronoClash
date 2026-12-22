using System;
using System.Collections.Generic;
using System.Linq;
using SabberStoneCore.Actions;
using SabberStoneCore.Auras;
using SabberStoneCore.CardSets.Client.Adventures.DungeonRun;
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
    // Remix: Descent of Dragons class cards.
    internal static class RemixDragonsClasses
    {
        // The upgraded Mage spells Malygos offers.
        private static readonly string[] MalygosSpells =
        {
            "DRG_270t1", "DRG_270t2", "DRG_270t4", "DRG_270t5", "DRG_270t6",
            "DRG_270t7", "DRG_270t8", "DRG_270t9", "DRG_270t11"
        };

        internal static void Apply(Action<int, string, Action<Card>> register)
        {
            var R = new Remix2019Registrar(register);
            Druid(R);
            Hunter(R);
            Mage(R);
            Paladin(R);
            Priest(R);
            Rogue(R);
            Shaman(R);
            Warlock(R);
            Warrior(R);
        }

        private static ISimpleTask Run(Action<Game, Controller, IEntity, IPlayable, TaskStack> run) => new CustomTask(run);

        private static void Enchant(Game game, IEntity source, string enchantment, IPlayable target) =>
            Generic.AddEnchantmentBlock(game, Cards.FromId(enchantment), (IPlayable)source, target);

        private static Minion[] Minions(Controller controller) =>
            controller.BoardZone.Interactable;

        private static bool Overloaded(Controller controller) => RemixIf.Overloaded(controller.Hero);

        private static void Summon(Game game, Controller owner, IEntity source, Card card)
        {
            if (owner.BoardZone.IsFull) return;
            Generic.SummonBlock.Invoke(game, (Minion)Entity.FromCard(owner, card), -1, source);
        }

        private static T Pick<T>(Game game, IReadOnlyList<T> from) => RemixKit.Pick(game, from);

        // Three different cards of the list, offered to the hand.
        private static void Offer(Game game, Controller controller, IEntity source, IEnumerable<Card> from)
        {
            var left = from.ToList();
            var offer = new List<Card>();
            while (offer.Count < 3 && left.Count > 0)
            {
                var card = Pick(game, left);
                offer.Add(card);
                left.Remove(card);
            }
            if (offer.Count > 0)
                Generic.CreateChoiceCards.Invoke(controller, source, null, ChoiceType.GENERAL, ChoiceAction.HAND,
                    offer.ToArray(), null);
        }

        private static void Damage(Game game, Controller controller, IEntity source, ICharacter target, int amount,
            bool spell = true) => Generic.DamageCharFunc.Invoke((IPlayable)source, target, amount, spell);

        private static Action<Card> Needs(params PlayReq[] requirements) => card =>
            card.SetPlayRequirements(requirements.ToDictionary(r => r, _ => 0));

        private static void Druid(Remix2019Registrar R)
        {
            // Treenforcements: Choose One - a Treant; or +2 Health and Taunt.
            R.Card(55039, "DRG_311", new Power());
            R.Token(55040, "DRG_311a", new Power { PowerTask = new SummonTask("DRG_311t", SummonSide.SPELL) });
            R.Card(55041, "DRG_311b", new Power { PowerTask = new AddEnchantmentTask("DRG_311e", EntityType.TARGET) },
                Needs(PlayReq.REQ_TARGET_TO_PLAY, PlayReq.REQ_MINION_TARGET));
            R.Token(55820, "DRG_311e", new Power { Enchant = new Enchant(Effects.Health_N(2), Effects.TauntEff) });
            R.Keep(56371, "DRG_311t");

            // Shrubadier.
            R.Card(55038, "DRG_312", new Power { PowerTask = new SummonTask("DRG_311t", SummonSide.RIGHT) });

            // Emerald Explorer.
            R.Card(55037, "DRG_313", new Power { PowerTask = new DiscoverTask(DiscoverType.DRAGON) });

            // Aeroponics.
            R.Card(55036, "DRG_314", new Power
            {
                Aura = new AdaptiveCostEffect(p => 2 * p.Controller.BoardZone.CountInteractable(m => m.Card.Name == "Treant")),
                PowerTask = new DrawTask(2)
            });

            // Embiggen: minions in your deck get +2/+2 and cost (1) more, up to 10.
            R.Card(55035, "DRG_315", new Power { PowerTask = Run((game, controller, source, target, stack) =>
            {
                foreach (var card in controller.DeckZone.Where(c => c is Minion).ToArray())
                {
                    Enchant(game, source, "DRG_315e", card);
                    if (card.Cost < 10) Enchant(game, source, "DRG_315e2", card);
                }
            }) });
            R.Token(55043, "DRG_315e", new Power { Enchant = new Enchant(Effects.AttackHealth_N(2)) });
            R.Token(55044, "DRG_315e2", new Power { Enchant = new Enchant(Effects.AddCost(1)) });

            // Goru the Mightree: your Treants have +1/+1 for the rest of the game.
            R.Card(55031, "DRG_319", new Power { PowerTask = new AddEnchantmentTask("DRG_319e4", EntityType.CONTROLLER) });
            R.Token(55343, "DRG_319e4", new Power { Aura = new Aura(AuraType.HAND_AND_BOARD, "DRG_319e5")
            {
                Condition = SelfCondition.IsTreant
            } });
            R.Token(55345, "DRG_319e5", new Power { Enchant = new Enchant(Effects.AttackHealth_N(1)) });

            // Ysera, Unleashed: seven Dream Portals that summon a random Dragon when drawn.
            R.Card(55030, "DRG_320", new Power { PowerTask = Run((game, controller, source, target, stack) =>
            {
                for (int i = 0; i < 7 && !controller.DeckZone.IsFull; i++)
                    Generic.ShuffleIntoDeck(controller, source, Entity.FromCard(controller, Cards.FromId("DRG_320t"),
                        new EntityData { { GameTag.DISPLAYED_CREATOR, source.Id } }));
            }) });
            R.Token(55778, "DRG_320t", new Power { TopdeckTask = Run((game, controller, source, target, stack) =>
            {
                var dragons = Remix2019.Pool(game, source, c => c.Type == CardType.MINION && c.IsRace(Race.DRAGON),
                    PoolDestination.Summon);
                if (dragons.Length > 0) Summon(game, controller, source, Pick(game, dragons));
                new DrawTask().Process(game, controller, source, null, new TaskStack());
            }) });
        }

        private static void Hunter(Remix2019Registrar R)
        {
            // Corrosive Breath.
            R.Card(54922, "DRG_006", new Power { PowerTask = Run((game, controller, source, target, stack) =>
            {
                bool dragon = RemixIf.HoldingDragon(source);
                Damage(game, controller, source, (ICharacter)target, 3);
                if (dragon) Damage(game, controller, source, controller.Opponent.Hero, 3);
            }) }, RemixKit.GlowsWhen(RemixIf.HoldingDragon, Needs(PlayReq.REQ_TARGET_TO_PLAY, PlayReq.REQ_MINION_TARGET)));

            // Stormhammer (the durability rule is in the attack step, Actions/Attack.cs).
            R.Keep(54923, "DRG_007");

            // Veranus: enemy minions' Health becomes 1.
            R.Card(55640, "DRG_095", new Power { PowerTask = Run((game, controller, source, target, stack) =>
            {
                foreach (var minion in Minions(controller.Opponent)) Enchant(game, source, "DRG_095e", minion);
            }) });
            R.Token(55641, "DRG_095e", new Power { Enchant = new Enchant(Effects.SetMaxHealth(1)) });

            // Phase Stalker: after you use your Hero Power, cast a Secret from your deck.
            R.Card(55291, "DRG_252", new Power { Trigger = new Trigger(TriggerType.INSPIRE)
            {
                TriggerSource = TriggerSource.FRIENDLY,
                SingleTask = ComplexTask.PutSecretFromDeck
            } });
        }

        private static void Mage(Remix2019Registrar R)
        {
            // Azure Explorer (Spell Damage is the card's own tag).
            R.Card(54901, "DRG_102", new Power { PowerTask = new DiscoverTask(DiscoverType.DRAGON) });

            // Chenvaala: after three spells in a turn, a 5/5 Elemental. The count is its own, by turn.
            R.Card(54904, "DRG_104", new Power { Trigger = new Trigger(TriggerType.AFTER_CAST)
            {
                TriggerSource = TriggerSource.FRIENDLY,
                SingleTask = Run((game, controller, source, target, stack) =>
                {
                    var chenvaala = (IPlayable)source;
                    if (chenvaala[GameTag.TAG_SCRIPT_DATA_NUM_2] != game.Turn)
                    {
                        chenvaala[GameTag.TAG_SCRIPT_DATA_NUM_2] = game.Turn;
                        chenvaala[GameTag.TAG_SCRIPT_DATA_NUM_1] = 0;
                    }
                    int cast = chenvaala[GameTag.TAG_SCRIPT_DATA_NUM_1] + 1;
                    chenvaala[GameTag.TAG_SCRIPT_DATA_NUM_1] = cast % 3;
                    if (cast % 3 == 0) Summon(game, controller, source, Cards.FromId("DRG_104t2"));
                })
            } });
            R.Keep(55314, "DRG_104t2");

            // Arcane Breath.
            R.Card(54906, "DRG_106", new Power { PowerTask = Run((game, controller, source, target, stack) =>
            {
                bool dragon = RemixIf.HoldingDragon(source);
                Damage(game, controller, source, (ICharacter)target, 2);
                if (dragon) new DiscoverTask(CardType.SPELL).Process(game, controller, source, null, stack);
            }) }, RemixKit.GlowsWhen(RemixIf.HoldingDragon, Needs(PlayReq.REQ_TARGET_TO_PLAY, PlayReq.REQ_MINION_TARGET)));

            // Mana Giant: (1) less per card played this game that didn't start in your deck.
            R.Card(54909, "DRG_109", new Power { Aura = new AdaptiveCostEffect(p =>
                p.Game.HistoryFacts.Query.Plays().Count(play => play.ControllerId == p.Controller.Id
                    && !p.Game.HistoryFacts.StartedInDeck(play.EntityId, p.Controller.Id))) });

            // Malygos, Aspect of Magic.
            R.Card(56161, "DRG_270", new Power { PowerTask = Run((game, controller, source, target, stack) =>
            {
                if (RemixIf.HoldingDragon(source)) Offer(game, controller, source, MalygosSpells.Select(Cards.FromId));
            }) }, RemixKit.GlowsWhen(RemixIf.HoldingDragon));
            R.Token(56164, "DRG_270t1", new Power { PowerTask = new DrawTask(4) });
            R.Token(56165, "DRG_270t2", new Power { PowerTask = Run((game, controller, source, target, stack) =>
            {
                for (int i = 0; i < 3; i++)
                    Remix2019.AddRandomToHand(game, controller, source,
                        c => c.Type == CardType.SPELL && c.Class == CardClass.MAGE);
            }) });
            R.Token(56167, "DRG_270t4", new Power { PowerTask = new DamageTask(2, EntityType.OP_MINIONS, true) });
            R.Token(56168, "DRG_270t5", new Power { PowerTask = new SetGameTagTask(GameTag.FROZEN, 1, EntityType.OP_MINIONS) });
            R.Card(56169, "DRG_270t6", new Power { PowerTask = new TransformTask("DRG_270t6t", EntityType.TARGET) },
                Needs(PlayReq.REQ_TARGET_TO_PLAY, PlayReq.REQ_MINION_TARGET));
            R.Keep(56373, "DRG_270t6t");
            R.Token(56170, "DRG_270t7", new Power { PowerTask = new DamageTask(8, EntityType.OP_MINIONS, true) });
            R.Card(56171, "DRG_270t8", new Power { PowerTask = Run((game, controller, source, target, stack) =>
            {
                var victim = (ICharacter)target;
                Damage(game, controller, source, victim, 3);
                victim.IsFrozen = true;
            }) }, Needs(PlayReq.REQ_TARGET_TO_PLAY));
            R.Card(56173, "DRG_270t9", new Power { PowerTask = new DamageTask(8, EntityType.TARGET, true) },
                Needs(PlayReq.REQ_TARGET_TO_PLAY));
            R.Token(56175, "DRG_270t11", new Power { PowerTask = Run((game, controller, source, target, stack) =>
            {
                for (int left = 6 + controller.CurrentSpellPower; left > 0; left--)
                {
                    var enemies = Minions(controller.Opponent).Where(m => m.Health > 0 && !m.ToBeDestroyed)
                        .Cast<ICharacter>().Append(controller.Opponent.Hero).ToArray();
                    Damage(game, controller, source, Pick(game, enemies), 1, false);
                }
            }) });

            // Rolling Fireball: 8 damage; the excess rolls to the left or the right.
            R.Card(55276, "DRG_321", new Power { PowerTask = Run((game, controller, source, target, stack) =>
            {
                var first = (Minion)target;
                var line = first.Controller.BoardZone.ToArray(); // untouchable-ok: adjacency is by position; skipped below
                int at = Array.IndexOf(line, first);
                game.OnRandomHappened(true);
                int step = game.Random.Next(2) == 0 ? -1 : 1;
                for (int left = 8 + controller.CurrentSpellPower; left > 0 && at >= 0 && at < line.Length; at += step)
                {
                    var minion = line[at];
                    if (minion.Untouchable || minion.Health <= 0) continue;
                    int taken = minion.HasDivineShield ? left : Math.Min(left, minion.Health);
                    Damage(game, controller, source, minion, taken, false);
                    left -= taken;
                }
            }) }, Needs(PlayReq.REQ_TARGET_TO_PLAY, PlayReq.REQ_MINION_TARGET));

            // Dragoncaster: holding a Dragon, your next spell this turn costs (0).
            R.Card(55280, "DRG_322", new Power { PowerTask = Run((game, controller, source, target, stack) =>
            {
                if (RemixIf.HoldingDragon(source))
                    new AddEnchantmentTask("DRG_322e", EntityType.CONTROLLER)
                        .Process(game, controller, source, null, new TaskStack());
            }) }, RemixKit.GlowsWhen(RemixIf.HoldingDragon));
            R.Token(55278, "DRG_322e", NextSpellDiscount.Mark(Effects.SetCost(0), thisTurn: true));
        }

        private static void Paladin(Remix2019Registrar R)
        {
            // Amber Watcher.
            R.Card(55048, "DRG_226", new Power { PowerTask = new HealTask(8, EntityType.TARGET) },
                Needs(PlayReq.REQ_TARGET_IF_AVAILABLE));

            // Bronze Explorer (Lifesteal is the card's own tag).
            R.Card(55056, "DRG_229", new Power { PowerTask = new DiscoverTask(DiscoverType.DRAGON) });

            // Lightforged Crusader and Zealot: a deck with no Neutral cards.
            R.Card(55067, "DRG_231", new Power { PowerTask = Run((game, controller, source, target, stack) =>
            {
                if (!RemixIf.NoNeutralsInDeck(source)) return;
                for (int i = 0; i < 5; i++)
                    Remix2019.AddRandomToHand(game, controller, source, c => c.Class == CardClass.PALADIN);
            }) }, RemixKit.GlowsWhen(RemixIf.NoNeutralsInDeck));
            R.Card(55068, "DRG_232", new Power { PowerTask = Run((game, controller, source, target, stack) =>
            {
                if (RemixIf.NoNeutralsInDeck(source))
                    new WeaponTask("DRG_232t").Process(game, controller, source, null, new TaskStack());
            }) }, RemixKit.GlowsWhen(RemixIf.NoNeutralsInDeck));
            R.Token(57936, "DRG_232t", new Power { Trigger = new Trigger(TriggerType.ATTACK)
            {
                TriggerSource = TriggerSource.HERO,
                SingleTask = new HealTask(2, EntityType.HERO)
            } });

            // Sand Breath.
            R.Card(55069, "DRG_233", new Power { PowerTask = Run((game, controller, source, target, stack) =>
            {
                Enchant(game, source, "DRG_233e", target);
                if (RemixIf.HoldingDragon(source)) ((Minion)target).HasDivineShield = true;
            }) }, RemixKit.GlowsWhen(RemixIf.HoldingDragon, Needs(PlayReq.REQ_TARGET_TO_PLAY, PlayReq.REQ_MINION_TARGET)));
            R.Token(55070, "DRG_233e", new Power { Enchant = new Enchant(Effects.Attack_N(1), Effects.Health_N(2)) });

            // Dragonrider Talritha: +3/+3 and this Deathrattle to a Dragon in your hand.
            ISimpleTask ride = Run((game, controller, source, target, stack) =>
            {
                var dragons = controller.HandZone.Where(c => c is Minion && c.Card.IsRace(Race.DRAGON)).ToArray();
                if (dragons.Length > 0) Enchant(game, source, "DRG_235e", Pick(game, dragons));
            });
            R.Card(55072, "DRG_235", new Power { DeathrattleTask = ride });
            R.Token(55073, "DRG_235e", new Power
            {
                Enchant = new Enchant(Effects.AttackHealth_N(3)),
                DeathrattleTask = ride
            });

            // Nozdormu the Timeless.
            R.Card(54919, "DRG_309", new Power { PowerTask = Run((game, controller, source, target, stack) =>
            {
                controller.BaseMana = 10;
                controller.Opponent.BaseMana = 10;
            }) });
        }

        private static void Priest(Remix2019Registrar R)
        {
            // Whispers of EVIL.
            R.Card(54872, "DRG_301", new Power { PowerTask = new AddLackeyTask(1) });

            // Grave Rune: the minion's Deathrattle summons two of it.
            R.Card(54873, "DRG_302", new Power { PowerTask = new AddEnchantmentTask("DRG_302e", EntityType.TARGET) },
                Needs(PlayReq.REQ_TARGET_TO_PLAY, PlayReq.REQ_MINION_TARGET));
            R.Token(55938, "DRG_302e", new Power { DeathrattleTask = Run((game, controller, source, target, stack) =>
            {
                var card = ((IPlayable)source).Card;
                Summon(game, controller, source, card);
                Summon(game, controller, source, card);
            }) });

            // Chronobreaker.
            R.Card(54876, "DRG_304", new Power { DeathrattleTask = Run((game, controller, source, target, stack) =>
            {
                if (controller.DragonInHand)
                    new DamageTask(3, EntityType.OP_MINIONS).Process(game, controller, source, null, new TaskStack());
            }) });

            // Envoy of Lazul: three cards, one of them in your opponent's hand; guess it to get a copy.
            R.Card(54887, "DRG_306", new Power { PowerTask = StateTaskList.Suspendable("remix/DRG_306/v1",
                new DiscoverThenContinueTask((game, controller, source, stack) =>
                {
                    var theirs = controller.Opponent.HandZone.ToArray();
                    if (theirs.Length == 0) return Array.Empty<Card>();
                    var real = Pick(game, theirs).Card;
                    var others = Remix2019.Pool(game, source, c => c.Class == controller.Opponent.BaseClass
                        || c.Class == CardClass.NEUTRAL).Where(c => theirs.All(h => !h.Card.IsSameCardAs(c))).ToList();
                    var offer = new List<Card> { real };
                    while (offer.Count < 3 && others.Count > 0)
                    {
                        var card = Pick(game, others);
                        offer.Insert(game.Random.Next(offer.Count + 1), card);
                        others.Remove(card);
                    }
                    return offer.ToArray();
                }),
                Run((game, controller, source, target, stack) =>
                {
                    if (stack.Playables.Count == 0 || controller.HandZone.IsFull) return;
                    var guess = stack.Playables[0].Card;
                    if (controller.Opponent.HandZone.Any(c => c.Card.IsSameCardAs(guess)))
                        Generic.AddHandPhase.Invoke(controller, Entity.FromCard(controller, guess,
                            new EntityData { { GameTag.DISPLAYED_CREATOR, source.Id } }));
                })) });

            // Breath of the Infinite.
            R.Card(54898, "DRG_307", new Power { PowerTask = Run((game, controller, source, target, stack) =>
            {
                new DamageTask(2, RemixIf.HoldingDragon(source) ? EntityType.OP_MINIONS : EntityType.ALLMINIONS, true)
                    .Process(game, controller, source, null, new TaskStack());
            }) }, RemixKit.GlowsWhen(RemixIf.HoldingDragon));

            // Mindflayer Kaahrj: the chosen enemy minion comes back for you.
            R.Card(54917, "DRG_308", new Power
            {
                PowerTask = Run((game, controller, source, target, stack) =>
                {
                    if (target != null) ((IPlayable)source)[GameTag.TAG_SCRIPT_DATA_NUM_1] = target.Card.AssetId;
                }),
                DeathrattleTask = Run((game, controller, source, target, stack) =>
                {
                    int chosen = ((IPlayable)source)[GameTag.TAG_SCRIPT_DATA_NUM_1];
                    if (chosen > 0) Summon(game, controller, source, Cards.FromAssetId(chosen));
                })
            }, Needs(PlayReq.REQ_TARGET_IF_AVAILABLE, PlayReq.REQ_MINION_TARGET, PlayReq.REQ_ENEMY_TARGET));
        }

        private static void Rogue(Remix2019Registrar R)
        {
            // Dragon's Hoard.
            R.Card(55095, "DRG_028", new Power { PowerTask = Run((game, controller, source, target, stack) =>
                Offer(game, controller, source, Remix2019.Pool(game, source, c => c.Type == CardType.MINION
                    && c.Rarity == Rarity.LEGENDARY && c.Class != controller.BaseClass && c.Class != CardClass.NEUTRAL))) });

            // Candle Breath.
            R.Card(55101, "DRG_033", new Power
            {
                Aura = new AdaptiveCostEffect(p => p.Controller.DragonInHand ? 3 : 0),
                PowerTask = new DrawTask(3)
            });

            // Necrium Apothecary: Combo - draw a Deathrattle minion and gain its Deathrattle.
            R.Card(55099, "DRG_031", new Power { ComboTask = Run((game, controller, source, target, stack) =>
            {
                var found = controller.DeckZone
                    .Where(c => c is Minion && c.Card[GameTag.DEATHRATTLE] == 1).ToArray();
                if (found.Length == 0) return;
                var drawn = Generic.Draw(controller, Pick(game, found));
                if (drawn != null) PayloadRules.GainDeathrattles((IPlayable)source, drawn, "DRG_031e");
            }) });
            R.Token(55107, "DRG_031e", new Power());

            // Stowaway: draw two cards that didn't start in your deck.
            R.Card(55102, "DRG_034", new Power { PowerTask = Run((game, controller, source, target, stack) =>
            {
                if (!RemixIf.DeckHasAddedCards(source)) return;
                for (int i = 0; i < 2; i++)
                {
                    var added = controller.DeckZone
                        .Where(c => !game.HistoryFacts.StartedInDeck(c.Id, controller.Id)).ToArray();
                    if (added.Length == 0) return;
                    Generic.Draw(controller, Pick(game, added));
                }
            }) }, RemixKit.GlowsWhen(RemixIf.DeckHasAddedCards));

            // Bloodsail Flybooter.
            R.Card(55103, "DRG_035", new Power { PowerTask = new AddCardTo("DRG_035t", EntityType.HAND, 2) });
            R.Keep(56044, "DRG_035t");

            // Waxadred: a Candle that brings it back.
            R.Card(55104, "DRG_036", new Power { DeathrattleTask = new AddCardTo("DRG_036t", EntityType.DECK) });
            R.Token(55111, "DRG_036t", new Power { TopdeckTask = Run((game, controller, source, target, stack) =>
            {
                Summon(game, controller, source, Cards.FromId("DRG_036"));
                new DrawTask().Process(game, controller, source, null, new TaskStack());
            }) });

            // Flik Skyshiv: destroy a minion and every copy of it.
            R.Card(55105, "DRG_037", new Power { PowerTask = Run((game, controller, source, target, stack) =>
            {
                if (target == null) return;
                var named = target.Card;
                // The client names one sub-spell for the minion chosen, first, and one for each copy of it on the board.
                if (game.History) using (game.PowerHistory.Cue("FlikSkyshiv_Battlecry_Primary_FX:de2d29bd758679f40ad4e4fdab58f9eb", source, target)) { }
                foreach (var player in new[] { controller, controller.Opponent })
                {
                    foreach (var minion in Minions(player).Where(m => m != source && m.Card.IsSameCardAs(named)))
                        using (game.History && minion != target
                            ? game.PowerHistory.Cue("FlikSkyshiv_Battlecry_Secondary_FX:5a7a446b3bd89494cae17a13e21630fe", source, minion) : null)
                            minion.Destroy();
                    foreach (var card in player.HandZone.Where(c => c.Card.IsSameCardAs(named)).ToArray())
                        player.GraveyardZone.Add(player.HandZone.Remove(card));
                    foreach (var card in player.DeckZone.Where(c => c.Card.IsSameCardAs(named)).ToArray())
                        player.GraveyardZone.Add(player.DeckZone.Remove(card));
                }
            }) }, Needs(PlayReq.REQ_TARGET_IF_AVAILABLE, PlayReq.REQ_MINION_TARGET, PlayReq.REQ_NONSELF_TARGET));
        }

        private static void Shaman(Remix2019Registrar R)
        {
            // Bandersmosh: each turn in your hand, a 5/5 copy of a random Legendary minion.
            void Shift(Game game, Controller controller, IEntity source, IPlayable card)
            {
                if (card.Zone != controller.HandZone) return;
                var legends = Remix2019.Pool(game, card,
                    c => c.Type == CardType.MINION && c.Rarity == Rarity.LEGENDARY, PoolDestination.Transform);
                if (legends.Length == 0) return;
                Generic.ChangeEntityBlock.Invoke(controller, card, Pick(game, legends), true);
                Enchant(game, card, "DRG_096e2", card);
                Enchant(game, card, "DRG_096e", card);
            }
            R.Card(55643, "DRG_096", new Power { Trigger = new Trigger(TriggerType.TURN_START)
            {
                TriggerActivation = TriggerActivation.HAND,
                SingleTask = Run((game, controller, source, target, stack) =>
                    Shift(game, controller, source, (IPlayable)source))
            } });
            R.Token(56019, "DRG_096e", new Power
            {
                Enchant = new Enchant(GameTag.SHIFTING_MINION, EffectOperator.SET, 1) { RemoveWhenPlayed = true },
                Trigger = new Trigger(TriggerType.TURN_START)
                {
                    SingleTask = Run((game, controller, source, target, stack) =>
                    {
                        var held = ((Enchantment)source).Target as IPlayable;
                        if (held != null) Shift(game, held.Controller, source, held);
                    })
                }
            });
            R.Token(57460, "DRG_096e2", new Power { Enchant = new Enchant(Effects.SetAttackHealth(5))
            {
                RemoveWhenPlayed = false
            } });

            // Squallhunter (Spell Damage and Overload are the card's own tags).
            R.Keep(54956, "DRG_211");

            // Storm's Wrath.
            R.Card(54965, "DRG_215", new Power { PowerTask = new AddEnchantmentTask("DRG_215e", EntityType.MINIONS) });
            R.Token(55985, "DRG_215e", new Power { Enchant = new Enchant(Effects.AttackHealth_N(1)) });

            // Surging Tempest.
            R.Card(54966, "DRG_216", new Power { Aura = new Aura(AuraType.SELF, "DRG_216e")
            {
                Condition = new SelfCondition(m => Overloaded(m.Controller)),
                Restless = true
            } });
            R.Token(55601, "DRG_216e", new Power { Enchant = new Enchant(Effects.Attack_N(1)) });

            // Lightning Breath: holding a Dragon, its neighbors too.
            R.Card(54971, "DRG_219", new Power { PowerTask = Run((game, controller, source, target, stack) =>
            {
                var main = (Minion)target;
                var hit = new List<Minion> { main };
                if (controller.DragonInHand)
                {
                    var line = main.Controller.BoardZone.ToArray(); // untouchable-ok: adjacency is by position; skipped below
                    int at = Array.IndexOf(line, main);
                    if (at > 0) hit.Add(line[at - 1]);
                    if (at + 1 < line.Length) hit.Add(line[at + 1]);
                }
                foreach (var minion in hit.Where(m => !m.Untouchable))
                    Damage(game, controller, source, minion, 4);
            }) }, Needs(PlayReq.REQ_TARGET_TO_PLAY, PlayReq.REQ_MINION_TARGET));

            // Cumulo-Maximus: while Overloaded, 5 damage.
            R.Card(55021, "DRG_223", new Power { PowerTask = Run((game, controller, source, target, stack) =>
            {
                if (target != null && RemixIf.Overloaded(source))
                    Damage(game, controller, source, (ICharacter)target, 5, false);
            }) }, RemixKit.GlowsWhen(RemixIf.Overloaded, card =>
            {
                card.SetPlayRequirements(new Dictionary<PlayReq, int> { { PlayReq.REQ_TARGET_IF_AVAILABLE, 0 } });
                card.TargetingAvailabilityPredicate = (controller, _) => Overloaded(controller);
            }));

            // Nithogg: two Eggs that hatch next turn.
            R.Card(55024, "DRG_224", new Power { PowerTask = Run((game, controller, source, target, stack) =>
            {
                Summon(game, controller, source, Cards.FromId("DRG_224t"));
                Summon(game, controller, source, Cards.FromId("DRG_224t"));
            }) });
            R.Token(55025, "DRG_224t", new Power { Trigger = new Trigger(TriggerType.TURN_START)
            {
                TriggerSource = TriggerSource.FRIENDLY,
                SingleTask = new TransformTask("DRG_224t2", EntityType.SOURCE)
            } });
            R.Keep(55026, "DRG_224t2");
        }

        private static void Warlock(Remix2019Registrar R)
        {
            // Crazed Netherwing.
            R.Card(54885, "DRG_201", new Power { PowerTask = Run((game, controller, source, target, stack) =>
            {
                if (RemixIf.HoldingDragon(source))
                    new DamageTask(3, EntityType.ALL_NOSOURCE).Process(game, controller, source, null, new TaskStack());
            }) }, RemixKit.GlowsWhen(RemixIf.HoldingDragon));

            // Dark Skies: 1 damage to a random minion, once more per card in your hand.
            R.Card(54891, "DRG_204", new Power { PowerTask = Run((game, controller, source, target, stack) =>
            {
                for (int left = 1 + controller.HandZone.Count; left > 0; left--)
                {
                    var alive = Minions(controller).Concat(Minions(controller.Opponent))
                        .Where(m => m.Health > 0 && !m.ToBeDestroyed).ToArray();
                    if (alive.Length == 0) return;
                    Damage(game, controller, source, Pick(game, alive), 1);
                }
            }) });

            // Nether Breath: holding a Dragon, 4 damage with Lifesteal.
            R.Card(54892, "DRG_205", new Power { PowerTask = Run((game, controller, source, target, stack) =>
            {
                var victim = (ICharacter)target;
                if (!RemixIf.HoldingDragon(source))
                {
                    Damage(game, controller, source, victim, 2);
                    return;
                }
                int before = victim.Health;
                Damage(game, controller, source, victim, 4);
                int dealt = before - Math.Max(0, victim.Health);
                if (dealt > 0)
                    new HealTask(dealt, EntityType.HERO).Process(game, controller, source, null, new TaskStack());
            }) }, RemixKit.GlowsWhen(RemixIf.HoldingDragon, Needs(PlayReq.REQ_TARGET_TO_PLAY)));

            // Rain of Fire.
            R.Card(54893, "DRG_206", new Power { PowerTask = new DamageTask(1, EntityType.ALL, true) });

            // Abyssal Summoner: a Taunt Demon as big as your hand.
            R.Card(54894, "DRG_207", new Power { PowerTask = Run((game, controller, source, target, stack) =>
            {
                int size = controller.HandZone.Count;
                if (size == 0 || controller.BoardZone.IsFull) return;
                var demon = (Minion)Entity.FromCard(controller, Cards.FromId("DRG_207t"));
                demon.AttackDamage = size;
                demon.Health = size;
                Generic.SummonBlock.Invoke(game, demon, -1, source);
            }) });
            R.Keep(54895, "DRG_207t");

            // Valdris Felgorge.
            R.Card(54896, "DRG_208", new Power { PowerTask = Run((game, controller, source, target, stack) =>
            {
                controller[GameTag.MAXHANDSIZE] = 12;
                new DrawTask(4).Process(game, controller, source, null, new TaskStack());
            }) });

            // Zzeraku the Warped.
            R.Card(54897, "DRG_209", new Power { Trigger = new Trigger(TriggerType.TAKE_DAMAGE)
            {
                TriggerSource = TriggerSource.HERO,
                SingleTask = new SummonTask("DRG_209t", SummonSide.RIGHT)
            } });
            R.Keep(56228, "DRG_209t");
        }

        private static void Warrior(Remix2019Registrar R)
        {
            // EVIL Quartermaster.
            R.Card(55001, "DRG_020", new Power { PowerTask = ComplexTask.Create(new AddLackeyTask(1), new ArmorTask(3)) });

            // Ramming Speed: a minion attacks one of its neighbors.
            R.Card(55003, "DRG_022", new Power { PowerTask = Run((game, controller, source, target, stack) =>
            {
                var rammer = (Minion)target;
                var line = rammer.Controller.BoardZone.ToArray(); // untouchable-ok: adjacency is by position; skipped below
                int at = Array.IndexOf(line, rammer);
                var beside = new[] { at - 1, at + 1 }.Where(i => i >= 0 && i < line.Length && !line[i].Untouchable)
                    .Select(i => line[i]).ToArray();
                if (beside.Length > 0) BossHelpers.ForcedAttack(rammer, Pick(game, beside));
            }) }, Needs(PlayReq.REQ_TARGET_TO_PLAY, PlayReq.REQ_MINION_TARGET));

            // Skybarge.
            R.Card(55004, "DRG_023", new Power { Trigger = new Trigger(TriggerType.AFTER_SUMMON)
            {
                TriggerSource = TriggerSource.FRIENDLY,
                Condition = SelfCondition.IsRace(Race.PIRATE),
                SingleTask = ComplexTask.DamageRandomTargets(1, EntityType.ENEMIES, 2)
            } });

            // Ancharrr: after your hero attacks, draw a Pirate.
            R.Card(55006, "DRG_025", new Power { Trigger = new Trigger(TriggerType.AFTER_ATTACK)
            {
                TriggerSource = TriggerSource.HERO,
                SingleTask = Run((game, controller, source, target, stack) =>
                {
                    var pirates = controller.DeckZone.Where(c => c.Card.IsRace(Race.PIRATE)).ToArray();
                    if (pirates.Length > 0) Generic.Draw(controller, Pick(game, pirates));
                })
            } });

            // Deathwing, Mad Aspect: it attacks every other minion, while it lives.
            R.Card(55007, "DRG_026", new Power { PowerTask = Run((game, controller, source, target, stack) =>
            {
                var deathwing = (Minion)source;
                foreach (var other in Minions(controller).Concat(Minions(controller.Opponent)).Where(m => m != deathwing).ToArray())
                {
                    if (deathwing.Zone != controller.BoardZone || deathwing.ToBeDestroyed || deathwing.Health <= 0) return;
                    if (other.Zone == other.Controller.BoardZone && !other.ToBeDestroyed && other.Health > 0)
                        BossHelpers.ForcedAttack(deathwing, other);
                }
            }) });

            // Molten Breath.
            R.Card(55935, "DRG_500", new Power { PowerTask = Run((game, controller, source, target, stack) =>
            {
                bool dragon = RemixIf.HoldingDragon(source);
                Damage(game, controller, source, (ICharacter)target, 5);
                if (dragon) new ArmorTask(5).Process(game, controller, source, null, new TaskStack());
            }) }, RemixKit.GlowsWhen(RemixIf.HoldingDragon, Needs(PlayReq.REQ_TARGET_TO_PLAY, PlayReq.REQ_MINION_TARGET)));
        }
    }
}
