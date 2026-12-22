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
    // Remix: Saviors of Uldum Rogue, Shaman, Warlock and Warrior cards, and the two Lackeys added in 2019.
    internal static class RemixUldumClassesB
    {
        private static readonly string[] Lackeys =
            { "DAL_613", "DAL_614", "DAL_615", "DAL_739", "DAL_741", "ULD_616", "DRG_052" };

        internal static void Apply(Action<int, string, Action<Card>> register)
        {
            var R = new Remix2019Registrar(register);
            Rogue(R);
            Shaman(R);
            Warlock(R);
            Warrior(R);

            // Titanic Lackey: +2 Health and Taunt.
            R.Card(53163, "ULD_616", new Power { PowerTask = new AddEnchantmentTask("ULD_616e", EntityType.TARGET) });
            R.Token(55642, "ULD_616e", new Power { Enchant = new Enchant(Effects.Health_N(2), Effects.TauntEff) });
            // Draconic Lackey: Discover a Dragon.
            R.Card(55378, "DRG_052", new Power { PowerTask = new DiscoverTask(DiscoverType.DRAGON) });
        }

        private static ISimpleTask Run(Action<Game, Controller, IEntity, IPlayable, TaskStack> run) => new CustomTask(run);

        private static bool IsLackey(IPlayable card) => card.Card[GameTag.MARK_OF_EVIL] == 1;

        private static bool ControlsLackey(Controller controller) => RemixIf.ControlLackey(controller.Hero);

        private static bool OtherClass(Controller controller, Card card) => card.Class != controller.BaseClass
            && card.Class != CardClass.NEUTRAL && card.Class != CardClass.INVALID;

        private static Minion[] Totems(Controller controller) => controller.BoardZone.Interactable.Where(m =>
            m.Card.IsRace(Race.TOTEM)).ToArray();

        private static void Rogue(Remix2019Registrar R)
        {
            // Pharaoh Cat: add a random Reborn minion to your hand. A match pool with no Reborn minion falls back to the
            // Uldum ones the engine plays.
            R.Card(54261, "ULD_186", new Power { PowerTask = Run((game, controller, source, target, stack) =>
            {
                if (Remix2019.AddRandomToHand(game, controller, source,
                        c => c.Type == CardType.MINION && c[GameTag.REBORN] == 1) != null || controller.HandZone.IsFull) return;
                var reborn = new[] { "ULD_174", "ULD_177", "ULD_208", "ULD_274", "ULD_275" }
                    .Select(Cards.FromId).Where(c => c[GameTag.REBORN] == 1 && c.Implemented).ToArray();
                if (reborn.Length == 0) return;
                game.OnRandomHappened(true);
                Generic.AddHandPhase.Invoke(controller, Entity.FromCard(controller, reborn[game.Random.Next(reborn.Length)],
                    new EntityData { { GameTag.DISPLAYED_CREATOR, source.Id } }));
            }) });

            // Whirlkick Master.
            R.Card(53627, "ULD_231", new Power { Trigger = new Trigger(TriggerType.PLAY_CARD)
            {
                TriggerSource = TriggerSource.FRIENDLY,
                Condition = new SelfCondition(p => p.Card[GameTag.COMBO] == 1),
                SingleTask = Run((game, controller, source, target, stack) =>
                    Remix2019.AddRandomToHand(game, controller, source, c => c[GameTag.COMBO] == 1))
            } });

            // Hooked Scimitar: Combo: +2 Attack.
            R.Card(54015, "ULD_285", new Power { ComboTask = new AddEnchantmentTask("ULD_285e", EntityType.SOURCE) });
            R.Token(54028, "ULD_285e", new Power { Enchant = new Enchant(Effects.Attack_N(2)) });

            // Shadow of Death: three Shadows that summon a copy of the chosen minion when drawn.
            R.Card(54016, "ULD_286", new Power { PowerTask = Run((game, controller, source, target, stack) =>
            {
                for (int i = 0; i < 3 && !controller.DeckZone.IsFull; i++)
                {
                    var shadow = Entity.FromCard(controller, Cards.FromId("ULD_286t"), new EntityData {
                        { GameTag.DISPLAYED_CREATOR, source.Id },
                        { GameTag.TAG_SCRIPT_DATA_NUM_1, target.Card.AssetId } });
                    Generic.ShuffleIntoDeck(controller, source, shadow);
                }
            }) });
            R.Token(54017, "ULD_286t", new Power
            {
                TopdeckTask = Run((game, controller, source, target, stack) =>
                {
                    int copied = ((IPlayable)source)[GameTag.TAG_SCRIPT_DATA_NUM_1];
                    if (copied > 0 && !controller.BoardZone.IsFull)
                        Generic.SummonBlock.Invoke(game, (Minion)Entity.FromCard(controller, Cards.FromAssetId(copied)), -1, source);
                    new DrawTask().Process(game, controller, source, null, new TaskStack());
                })
            });

            // Anka, the Buried.
            R.Card(54020, "ULD_288", new Power { PowerTask = Run((game, controller, source, target, stack) =>
            {
                foreach (var card in controller.HandZone.Where(c => c is Minion m && m.HasDeathrattle).ToArray())
                    Generic.AddEnchantmentBlock(game, Cards.FromId("ULD_288e"), (IPlayable)source, card);
            }) });
            R.Token(55631, "ULD_288e", new Power { Enchant = new Enchant(
                Effects.SetAttackHealth(1).Concat(new[] { Effects.SetCost(1) }).ToArray()) });

            // Bazaar Mugger: Rush; a random minion from another class.
            R.Card(54314, "ULD_327", new Power { PowerTask = Run((game, controller, source, target, stack) =>
                Remix2019.AddRandomToHand(game, controller, source,
                    c => c.Type == CardType.MINION && OtherClass(controller, c))) });

            // Clever Disguise: 2 random spells from another class.
            R.Card(54317, "ULD_328", new Power { PowerTask = Run((game, controller, source, target, stack) =>
            {
                for (int i = 0; i < 2; i++)
                    Remix2019.AddRandomToHand(game, controller, source,
                        c => c.Type == CardType.SPELL && OtherClass(controller, c));
            }) });

            // Plague of Madness: each player equips a Poisonous Knife.
            R.Card(54426, "ULD_715", new Power { PowerTask = ComplexTask.Create(
                new WeaponTask("ULD_715t"), new WeaponTask("ULD_715t", true)) });
            R.Keep(55244, "ULD_715t");
        }

        private static void Shaman(Remix2019Registrar R)
        {
            // Sandstorm Elemental (the Overload is the card's own tag).
            R.Card(53967, "ULD_158", new Power { PowerTask = new DamageTask(1, EntityType.OP_MINIONS) });

            // Mogu Fleshshaper.
            R.Card(53972, "ULD_169", new Power { Aura = new AdaptiveCostEffect(card =>
                card.Controller.BoardZone.CountInteractable() + card.Controller.Opponent.BoardZone.CountInteractable()) });

            // Weaponized Wasp: with a Lackey, 3 damage.
            R.Card(53973, "ULD_170", new Power { PowerTask = Run((game, controller, source, target, stack) =>
            {
                if (target is ICharacter victim && RemixIf.ControlLackey(source))
                    new DamageTask(3, EntityType.TARGET).Process(game, controller, source, target, new TaskStack());
            }) }, RemixKit.GlowsWhen(RemixIf.ControlLackey, card =>
            {
                card.SetPlayRequirements(new Dictionary<PlayReq, int> { { PlayReq.REQ_TARGET_IF_AVAILABLE, 0 } });
                card.TargetingAvailabilityPredicate = (controller, _) => ControlsLackey(controller);
            }));

            // Totemic Surge.
            R.Card(53978, "ULD_171", new Power { PowerTask = Run((game, controller, source, target, stack) =>
            {
                foreach (var totem in Totems(controller))
                    Generic.AddEnchantmentBlock(game, Cards.FromId("ULD_171e"), (IPlayable)source, totem);
            }) });
            R.Token(53980, "ULD_171e", new Power { Enchant = new Enchant(Effects.Attack_N(2)) });

            // Plague of Murlocs.
            R.Card(53985, "ULD_172", new Power { PowerTask = Run((game, controller, source, target, stack) =>
            {
                var murlocs = Remix2019.Pool(game, source, c => c.Type == CardType.MINION && c.IsRace(Race.MURLOC),
                    PoolDestination.Transform);
                if (murlocs.Length == 0) return;
                foreach (var minion in controller.BoardZone.Interactable
                             .Concat(controller.Opponent.BoardZone.Interactable).ToArray())
                {
                    game.OnRandomHappened(true);
                    Generic.TransformBlock.Invoke(minion.Controller, murlocs[game.Random.Next(murlocs.Length)], minion);
                }
            }) });

            // Vessina: while you're Overloaded, your other minions have +2 Attack.
            R.Card(53990, "ULD_173", new Power { Aura = new Aura(AuraType.BOARD_EXCEPT_SOURCE, "ULD_173e")
            {
                Condition = new SelfCondition(m => m.Controller.OverloadLocked > 0 || m.Controller.OverloadOwed > 0),
                Restless = true
            } });
            R.Token(55710, "ULD_173e", new Power { Enchant = new Enchant(Effects.Attack_N(2)) });

            // Earthquake.
            R.Card(54160, "ULD_181", new Power { PowerTask = ComplexTask.Create(
                new DamageTask(5, EntityType.ALLMINIONS, true),
                // remix 8.55: the client opens the ground with the first play effect and closes it with the second.
                // remix 9.21: a game without history (the spell damage audit, the bot's templates) has no PowerHistory.
                new CustomTask((game, controller, source, target, stack) => { if (game.History) game.PowerHistory.NextPlayEffect(); }),
                new DamageTask(2, EntityType.ALLMINIONS, true)) });

            // EVIL Totem.
            R.Card(54009, "ULD_276", new Power { Trigger = new Trigger(TriggerType.TURN_END)
            {
                TriggerSource = TriggerSource.FRIENDLY,
                SingleTask = new AddLackeyTask(1)
            } });

            // Splitting Axe: copies of your Totems.
            R.Card(53661, "ULD_413", new Power { PowerTask = ComplexTask.Create(
                new IncludeTask(EntityType.MINIONS),
                new FilterStackTask(SelfCondition.IsRace(Race.TOTEM)),
                new SummonCopyTask(EntityType.STACK, false, false)) });
        }

        private static void Warlock(Remix2019Registrar R)
        {
            // Sinister Deal: Discover a Lackey.
            R.Card(53882, "ULD_160", new Power { PowerTask = Run((game, controller, source, target, stack) =>
            {
                var left = Lackeys.Select(Cards.FromId).ToList();
                var offer = new List<Card>();
                game.OnRandomHappened(true);
                while (offer.Count < 3 && left.Count > 0)
                {
                    int pick = game.Random.Next(left.Count);
                    offer.Add(left[pick]);
                    left.RemoveAt(pick);
                }
                Generic.CreateChoiceCards.Invoke(controller, source, null, ChoiceType.GENERAL, ChoiceAction.HAND,
                    offer.ToArray(), null);
            }) });

            // Neferset Thrasher.
            R.Card(53883, "ULD_161", new Power { Trigger = new Trigger(TriggerType.ATTACK)
            {
                TriggerSource = TriggerSource.SELF,
                SingleTask = new DamageTask(3, EntityType.HERO)
            } });

            // EVIL Recruiter: destroy a friendly Lackey to summon a 5/5 Demon.
            R.Card(53884, "ULD_162", new Power { PowerTask = Run((game, controller, source, target, stack) =>
            {
                if (!(target is Minion lackey) || !IsLackey(lackey)) return;
                lackey.Destroy();
                new SummonTask("ULD_162t", SummonSide.RIGHT).Process(game, controller, source, null, new TaskStack());
            }) }, card => card.SourceTargetingPredicate = (_, victim) => IsLackey(victim));

            // Expired Merchant: discard your highest Cost card; its Deathrattle returns two copies.
            R.Card(53885, "ULD_163", new Power
            {
                PowerTask = Run((game, controller, source, target, stack) =>
                {
                    if (controller.HandZone.Count == 0) return;
                    int top = controller.HandZone.Max(c => c.Cost);
                    var highest = controller.HandZone.Where(c => c.Cost == top).ToArray();
                    game.OnRandomHappened(true);
                    var lost = highest[game.Random.Next(highest.Length)];
                    ((IPlayable)source)[GameTag.TAG_SCRIPT_DATA_NUM_1] = lost.Card.AssetId;
                    Generic.DiscardBlock.Invoke(controller, lost);
                }),
                DeathrattleTask = Run((game, controller, source, target, stack) =>
                {
                    int lost = ((IPlayable)source)[GameTag.TAG_SCRIPT_DATA_NUM_1];
                    if (lost <= 0) return;
                    for (int i = 0; i < 2 && !controller.HandZone.IsFull; i++)
                        Generic.AddHandPhase.Invoke(controller, Entity.FromCard(controller, Cards.FromAssetId(lost),
                            new EntityData { { GameTag.DISPLAYED_CREATOR, source.Id } }));
                })
            });

            // Dark Pharaoh Tekahn: your Lackeys are 4/4 for the rest of the game.
            R.Card(53890, "ULD_168", new Power { PowerTask = new AddEnchantmentTask("ULD_168e", EntityType.CONTROLLER) });
            R.Token(54075, "ULD_168e", new Power { Aura = new Aura(AuraType.HAND_AND_BOARD, "ULD_168e2")
            {
                Condition = new SelfCondition(IsLackey)
            } });
            R.Token(56997, "ULD_168e2", new Power { Enchant = new Enchant(Effects.SetAttackHealth(4)) });

            // Impbalming: destroy a minion, three Worthless Imps into your deck.
            R.Card(53938, "ULD_324", new Power { PowerTask = ComplexTask.Create(
                new DestroyTask(EntityType.TARGET), new AddCardTo("ULD_324t", EntityType.DECK, 3)) });

            // Plague of Flames: destroy your minions, then as many random enemy minions.
            R.Card(54429, "ULD_717", new Power { PowerTask = Run((game, controller, source, target, stack) =>
            {
                var mine = controller.BoardZone.Interactable;
                var theirs = controller.Opponent.BoardZone.Interactable.ToList();
                // The client names the fire over your board and the shot at each enemy minion as sub-spells of this card.
                if (game.History && mine.Length > 0)
                    using (game.PowerHistory.Cue("PlagueofFlames_AE_Fullboard:053752140a81d9049af1b07a018410ff", controller.Hero, mine)) { }
                foreach (var minion in mine) minion.Destroy();
                for (int i = 0; i < mine.Length && theirs.Count > 0; i++)
                {
                    game.OnRandomHappened(true);
                    int pick = game.Random.Next(theirs.Count);
                    using (game.History ? game.PowerHistory.Cue("PlagueofFlames_Missile_FX:037a68e94f0e06b41b6383e417347574", controller.Hero, theirs[pick]) : null)
                        theirs[pick].Destroy();
                    theirs.RemoveAt(pick);
                }
            }) });
        }

        private static void Warrior(Remix2019Registrar R)
        {
            // Frightened Flunky: Discover a Taunt minion.
            R.Card(54274, "ULD_195", new Power { PowerTask = new DiscoverTask(DiscoverType.TAUNT) });

            // Tomb Warden.
            R.Card(53791, "ULD_253", new Power { PowerTask =
                new SummonCopyTask(EntityType.SOURCE, randomFlag: false, addToStack: false) });

            // Into the Fray and Armagedillo: Taunt minions in your hand get +2/+2.
            var fortify = ComplexTask.Create(
                new IncludeTask(EntityType.HAND),
                new FilterStackTask(new SelfCondition(p => p is Minion m && m.HasTaunt)),
                new AddEnchantmentTask("ULD_256e", EntityType.STACK));
            R.Card(53796, "ULD_256", new Power { PowerTask = fortify });
            R.Card(53800, "ULD_258", new Power { Trigger = new Trigger(TriggerType.TURN_END)
            {
                TriggerSource = TriggerSource.FRIENDLY,
                SingleTask = fortify
            } });
            R.Token(54490, "ULD_256e", new Power { Enchant = new Enchant(Effects.AttackHealth_N(2)) });

            // Plague of Wrath: destroy all damaged minions.
            R.Card(54386, "ULD_707", new Power { PowerTask = ComplexTask.Create(
                new IncludeTask(EntityType.ALLMINIONS),
                new FilterStackTask(SelfCondition.IsDamaged),
                new DestroyTask(EntityType.STACK)) });

            // Armored Goon.
            R.Card(54390, "ULD_709", new Power { Trigger = new Trigger(TriggerType.ATTACK)
            {
                TriggerSource = TriggerSource.HERO,
                SingleTask = new ArmorTask(5)
            } });

            // Bloodsworn Mercenary: copy a damaged friendly minion.
            R.Card(54492, "ULD_720", new Power { PowerTask = new SummonCopyTask(EntityType.TARGET,
                randomFlag: false, addToStack: false) });
        }
    }
}
