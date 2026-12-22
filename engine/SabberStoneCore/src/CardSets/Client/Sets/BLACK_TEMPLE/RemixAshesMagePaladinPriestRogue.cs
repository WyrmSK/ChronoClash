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
    internal static partial class RemixAshes
    {
        private static bool IsLibram(IPlayable card) => card.Card.Name?.StartsWith("Libram", StringComparison.Ordinal) == true;

        private static Trigger Secret(TriggerType type, TriggerSource source, ISimpleTask task, SelfCondition condition = null) =>
            new Trigger(type) { TriggerSource = source, Condition = condition, SingleTask = ComplexTask.Secret(task) };

        private static Card[] Some(Game game, IEnumerable<Card> from, int count)
        {
            var left = from.ToList();
            var chosen = new List<Card>();
            while (chosen.Count < count && left.Count > 0)
            {
                var one = Pick(game, left);
                chosen.Add(one);
                left.Remove(one);
            }
            return chosen.ToArray();
        }

        private static void Mage(Remix2019Registrar R)
        {
            // Incanter's Flow.
            R.Card(56385, "BT_002", new Power { PowerTask = Run((game, controller, source, target, stack) =>
            {
                foreach (var spell in controller.DeckZone.Where(c => c is Spell).ToArray())
                    Enchant(game, source, "BT_002e", spell);
            }) });
            R.Token(58547, "BT_002e", new Power { Enchant = new Enchant(Effects.ReduceCost(1)) });

            // Netherwind Portal.
            R.Card(56386, "BT_003", new Power { Trigger = Secret(TriggerType.AFTER_CAST, TriggerSource.ENEMY,
                Run((game, controller, source, target, stack) =>
                {
                    var minions = Remix2019.Pool(game, source, c => c.Type == CardType.MINION && c.Cost == 4,
                        PoolDestination.Summon);
                    if (minions.Length > 0) Summon(game, controller, source, Pick(game, minions));
                })) });

            // Imprisoned Observer.
            R.Card(56387, "BT_004", new Power(), Imprisoned(new DamageTask(2, EntityType.OP_MINIONS)));

            // Evocation: a hand of Temporary Mage spells.
            R.Card(56389, "BT_006", new Power { PowerTask = Run((game, controller, source, target, stack) =>
            {
                var spells = Remix2019.Pool(game, source, c => c.Type == CardType.SPELL && c.Class == CardClass.MAGE);
                while (spells.Length > 0 && !controller.HandZone.IsFull)
                {
                    var spell = Entity.FromCard(controller, Pick(game, spells),
                        new EntityData { { GameTag.DISPLAYED_CREATOR, source.Id } });
                    TemporaryRules.Make(spell);
                    Generic.AddHandPhase.Invoke(controller, spell);
                }
            }) });

            // Starscryer.
            R.Card(56439, "BT_014", new Power { DeathrattleTask = Run((game, controller, source, target, stack) =>
            {
                var spells = controller.DeckZone.Where(c => c is Spell).ToArray();
                if (spells.Length > 0) Generic.Draw(controller, Pick(game, spells));
            }) });

            // Font of Power.
            R.Card(56460, "BT_021", new Power { PowerTask = Run((game, controller, source, target, stack) =>
            {
                Card[] Minions() => Remix2019.Pool(game, source,
                    c => c.Type == CardType.MINION && c.Class == CardClass.MAGE);
                if (!RemixIf.NoMinionsInDeck(source))
                    new DiscoverTask(CardType.MINION, CardClass.MAGE).Process(game, controller, source, null, stack);
                else
                    foreach (var minion in Some(game, Minions(), 3)) AddToHand(controller, source, minion);
            }) }, RemixKit.GlowsWhen(RemixIf.NoMinionsInDeck));

            // Apexis Smuggler.
            R.Card(56461, "BT_022", new Power { Trigger = new Trigger(TriggerType.AFTER_PLAY_CARD)
            {
                TriggerSource = TriggerSource.FRIENDLY,
                Condition = SelfCondition.IsSecret,
                SingleTask = new DiscoverTask(CardType.SPELL)
            } });

            // Astromancer Solarian and Solarian Prime.
            R.Card(56717, "BT_028", new Power { DeathrattleTask = new AddCardTo("BT_028t", EntityType.DECK) });
            R.Card(56718, "BT_028t", new Power { PowerTask = ComplexTask.Repeat(new CastRandomSpellTask(
                c => c.Type == CardType.SPELL && c.Class == CardClass.MAGE && !c.IsQuest), 5) });

            // Apexis Blast.
            R.Card(57217, "BT_291", new Power { PowerTask = Run((game, controller, source, target, stack) =>
            {
                Damage(source, (ICharacter)target, 5, true);
                if (!RemixIf.NoMinionsInDeck(source)) return;
                var minions = Remix2019.Pool(game, source, c => c.Type == CardType.MINION && c.Cost == 5,
                    PoolDestination.Summon);
                if (minions.Length > 0) Summon(game, controller, source, Pick(game, minions));
            }) }, RemixKit.GlowsWhen(RemixIf.NoMinionsInDeck, Needs(PlayReq.REQ_TARGET_TO_PLAY)));
        }

        private static void Paladin(Remix2019Registrar R)
        {
            // Imprisoned Sungill.
            R.Card(56392, "BT_009", new Power(), Imprisoned(new SummonTask("BT_009t", 2)));
            R.Keep(57920, "BT_009t");

            // Libram of Justice.
            R.Card(56394, "BT_011", new Power { PowerTask = Run((game, controller, source, target, stack) =>
            {
                new WeaponTask("BT_011t").Process(game, controller, source, null, new TaskStack());
                foreach (var minion in controller.Opponent.BoardZone.Interactable)
                    Enchant(game, source, "BT_011e", minion);
            }) });
            R.Keep(57738, "BT_011t");
            R.Token(56405, "BT_011e", new Power { Enchant = new Enchant(Effects.SetMaxHealth(1)) });

            // Underlight Angling Rod.
            R.Card(56443, "BT_018", new Power { Trigger = new Trigger(TriggerType.AFTER_ATTACK)
            {
                TriggerSource = TriggerSource.HERO,
                SingleTask = Run((game, controller, source, target, stack) => Remix2019.AddRandomToHand(game, controller,
                    source, c => c.Type == CardType.MINION && c.IsRace(Race.MURLOC)))
            } });

            // Murgur Murgurgle and Murgurgle Prime.
            R.Card(56444, "BT_019", new Power { DeathrattleTask = new AddCardTo("BT_019t", EntityType.DECK) });
            R.Card(57478, "BT_019t", new Power { PowerTask = Run((game, controller, source, target, stack) =>
            {
                var murlocs = Remix2019.Pool(game, source, c => c.Type == CardType.MINION && c.IsRace(Race.MURLOC),
                    PoolDestination.Summon);
                for (int i = 0; i < 4 && murlocs.Length > 0; i++)
                {
                    Summon(game, controller, source, Pick(game, murlocs),
                        with: born => born.HasDivineShield = true);
                }
            }) });

            // The Aldors make Librams cheaper for the rest of the game.
            R.Card(56445, "BT_020", new Power { PowerTask = new AddEnchantmentTask("BT_020e", EntityType.CONTROLLER) });
            R.Token(57473, "BT_020e", new Power { Aura = new Aura(AuraType.HAND, Effects.ReduceCost(1))
            {
                Condition = new SelfCondition(IsLibram)
            } });
            R.Card(56556, "BT_026", new Power { PowerTask = new AddEnchantmentTask("BT_026e", EntityType.CONTROLLER) });
            R.Token(57737, "BT_026e", new Power { Aura = new Aura(AuraType.HAND, Effects.ReduceCost(2))
            {
                Condition = new SelfCondition(IsLibram)
            } });

            // Libram of Hope.
            R.Card(56554, "BT_024", new Power { PowerTask = Run((game, controller, source, target, stack) =>
            {
                new HealTask(8, EntityType.TARGET).Process(game, controller, source, target, new TaskStack());
                Summon(game, controller, source, Cards.FromId("BT_024t"));
            }) }, Needs(PlayReq.REQ_TARGET_TO_PLAY));
            R.Keep(57471, "BT_024t");

            // Libram of Wisdom.
            R.Card(56555, "BT_025", new Power { PowerTask = new AddEnchantmentTask("BT_025e", EntityType.TARGET) },
                Needs(PlayReq.REQ_TARGET_TO_PLAY, PlayReq.REQ_MINION_TARGET));
            R.Token(57472, "BT_025e", new Power
            {
                Enchant = new Enchant(Effects.AttackHealth_N(1)),
                DeathrattleTask = new AddCardTo("BT_025", EntityType.HAND)
            });

            // Lady Liadrin: a copy of each spell you cast on friendly characters.
            R.Card(57476, "BT_334", new Power { PowerTask = Run((game, controller, source, target, stack) =>
            {
                var cast = game.HistoryFacts.Query.PlayerActions()
                    .Where(a => a.Kind == HistoryPlayerActionKind.PlayCard && a.TargetId > 0
                        && game.IdEntityDic.TryGetValue(a.SourceId, out var spell) && spell is Spell
                        && spell.Controller == controller
                        && game.IdEntityDic.TryGetValue(a.TargetId, out var on) && on.Controller == controller)
                    .Select(a => game.IdEntityDic[a.SourceId].Card).ToArray();
                foreach (var card in cast) AddToHand(controller, source, card);
            }) });
        }

        private static void Priest(Remix2019Registrar R)
        {
            // Reliquary of Souls and Reliquary Prime.
            R.Card(57166, "BT_197", new Power { DeathrattleTask = new AddCardTo("BT_197t", EntityType.DECK) });
            ISimpleTask Hide(int value) => Run((game, controller, source, target, stack) =>
            {
                var prime = (IPlayable)source;
                prime[GameTag.CANT_BE_TARGETED_BY_SPELLS] = value;
                prime[GameTag.CANT_BE_TARGETED_BY_HERO_POWERS] = value;
            });
            R.Card(57172, "BT_197t", new Power { Trigger = new MultiTrigger(
                new Trigger(TriggerType.TURN_END) { TriggerSource = TriggerSource.FRIENDLY, SingleTask = Hide(1) },
                new Trigger(TriggerType.TURN_START) { TriggerSource = TriggerSource.FRIENDLY, SingleTask = Hide(0) }) });

            // Soul Mirror: the enemy minions attack copies of themselves.
            R.Card(57160, "BT_198", new Power { PowerTask = Run((game, controller, source, target, stack) =>
            {
                foreach (var enemy in controller.Opponent.BoardZone.Interactable)
                {
                    if (controller.BoardZone.IsFull) return;
                    if (enemy.Zone != controller.Opponent.BoardZone || enemy.ToBeDestroyed) continue;
                    if (Generic.Copy(controller, source, enemy, Zone.PLAY) is Minion mirror)
                        BossHelpers.ForcedAttack(enemy, mirror);
                }
            }) });

            // Renew.
            R.Card(56595, "BT_252", new Power { PowerTask = ComplexTask.Create(
                new HealTask(3, EntityType.TARGET), new DiscoverTask(CardType.SPELL)) },
                Needs(PlayReq.REQ_TARGET_TO_PLAY));

            // Psyche Split.
            R.Card(56598, "BT_253", new Power { PowerTask = Run((game, controller, source, target, stack) =>
            {
                Enchant(game, source, "BT_253e", target);
                if (!controller.BoardZone.IsFull) Generic.Copy(controller, source, target, Zone.PLAY);
            }) }, Needs(PlayReq.REQ_TARGET_TO_PLAY, PlayReq.REQ_MINION_TARGET));
            R.Token(57687, "BT_253e", new Power { Enchant = new Enchant(Effects.Attack_N(1), Effects.Health_N(2)) });

            // Sethekk Veilweaver.
            R.Card(56603, "BT_254", new Power { Trigger = new Trigger(TriggerType.AFTER_CAST)
            {
                TriggerSource = TriggerSource.FRIENDLY,
                Condition = new SelfCondition(p => p is Spell spell && spell.CardTarget > 0
                    && p.Game.IdEntityDic.TryGetValue(spell.CardTarget, out var on) && on is Minion),
                SingleTask = Run((game, controller, source, target, stack) => Remix2019.AddRandomToHand(game, controller,
                    source, c => c.Type == CardType.SPELL && c.Class == CardClass.PRIEST))
            } });

            // Dragonmaw Overseer.
            R.Card(56681, "BT_256", new Power { Trigger = AtTurnEnd(Run((game, controller, source, target, stack) =>
            {
                var others = controller.BoardZone.Interactable.Where(m => m != source).ToArray();
                if (others.Length > 0) Enchant(game, source, "BT_256e", Pick(game, others));
            })) });
            R.Token(56690, "BT_256e", new Power { Enchant = new Enchant(Effects.AttackHealth_N(2)) });

            // Apotheosis.
            R.Card(56623, "BT_257", new Power { PowerTask = new AddEnchantmentTask("BT_257e", EntityType.TARGET) },
                Needs(PlayReq.REQ_TARGET_TO_PLAY, PlayReq.REQ_MINION_TARGET));
            R.Token(56670, "BT_257e", new Power { Enchant = new Enchant(Effects.Attack_N(2), Effects.Health_N(3),
                new Effect(GameTag.LIFESTEAL, EffectOperator.SET, 1)) });

            // Imprisoned Homunculus (Taunt is its own tag).
            R.Card(56624, "BT_258", new Power(), Imprisoned());

            // Dragonmaw Sentinel.
            R.Card(56632, "BT_262", new Power { PowerTask = Run((game, controller, source, target, stack) =>
            {
                if (RemixIf.HoldingDragon(source)) Enchant(game, source, "BT_262e", (IPlayable)source);
            }) }, RemixKit.GlowsWhen(RemixIf.HoldingDragon));
            R.Token(60178, "BT_262e", new Power { Enchant = new Enchant(Effects.Attack_N(1),
                new Effect(GameTag.LIFESTEAL, EffectOperator.SET, 1)) });

            // Skeletal Dragon.
            R.Card(57688, "BT_341", new Power { Trigger = AtTurnEnd(Run((game, controller, source, target, stack) =>
                Remix2019.AddRandomToHand(game, controller, source,
                    c => c.Type == CardType.MINION && c.IsRace(Race.DRAGON)))) });
        }

        private static void Rogue(Remix2019Registrar R)
        {
            // Bamboozle: the attacked minion becomes one that costs (3) more.
            R.Card(57145, "BT_042", new Power { Trigger = new Trigger(TriggerType.ATTACK)
            {
                Condition = SelfCondition.IsProposedDefender(CardType.MINION),
                SingleTask = ComplexTask.Secret(Run((game, controller, source, target, stack) =>
                {
                    if (!(game.CurrentEventData.EventTarget is Minion attacked)) return;
                    new TransformMinionTask(EntityType.TARGET, 3)
                        .Process(game, controller, source, attacked, new TaskStack());
                }))
            } });

            // Shadowjeweler Hanar.
            R.Card(57979, "BT_188", new Power { Trigger = new Trigger(TriggerType.AFTER_PLAY_CARD)
            {
                TriggerSource = TriggerSource.FRIENDLY,
                Condition = SelfCondition.IsSecret,
                SingleTask = Run((game, controller, source, target, stack) =>
                {
                    var played = (game.CurrentEventData?.EventSource as IPlayable)?.Card.Class ?? controller.BaseClass;
                    var secrets = Some(game, Remix2019.Pool(game, source, c => c.IsSecret && c.Class != played), 3);
                    if (secrets.Length > 0)
                        Generic.CreateChoiceCards.Invoke(controller, source, null, ChoiceType.GENERAL,
                            ChoiceAction.HAND, secrets, null);
                })
            } });

            // Ashtongue Slayer.
            R.Card(56378, "BT_702", new Power { PowerTask = Run((game, controller, source, target, stack) =>
            {
                if (target != null) Enchant(game, source, "BT_702e", target);
            }) }, card =>
            {
                Needs(PlayReq.REQ_TARGET_IF_AVAILABLE, PlayReq.REQ_MINION_TARGET, PlayReq.REQ_FRIENDLY_TARGET)(card);
                card.SourceTargetingPredicate = (source, chosen) => chosen is Minion m && m.HasStealth;
            });
            R.Token(56396, "BT_702e", new Power { Enchant = new Enchant(Effects.Attack_N(3),
                new Effect(GameTag.IMMUNE, EffectOperator.SET, 1)) { IsOneTurnEffect = true } });

            // Cursed Vagrant.
            R.Card(56379, "BT_703", new Power { DeathrattleTask = new SummonTask("BT_703t", SummonSide.DEATHRATTLE) });
            R.Keep(57498, "BT_703t");

            // Ambush and Dirty Tricks.
            R.Card(56524, "BT_707", new Power { Trigger = Secret(TriggerType.AFTER_PLAY_MINION, TriggerSource.ENEMY,
                new SummonTask("BT_707t", SummonSide.SPELL)) });
            R.Keep(57218, "BT_707t");
            R.Card(56526, "BT_709", new Power { Trigger = Secret(TriggerType.AFTER_CAST, TriggerSource.ENEMY,
                new DrawTask(2)) });

            // Greyheart Sage.
            R.Card(56527, "BT_710", new Power { PowerTask = Run((game, controller, source, target, stack) =>
            {
                if (RemixIf.ControlStealthed(source))
                    new DrawTask(2).Process(game, controller, source, null, new TaskStack());
            }) }, RemixKit.GlowsWhen(RemixIf.ControlStealthed));

            // Blackjack Stunner: with a Secret, send a minion back and make it dearer.
            R.Card(56528, "BT_711", new Power { PowerTask = Run((game, controller, source, target, stack) =>
            {
                if (!(target is Minion minion) || !SecretRules.Controls(controller)) return;
                var owner = minion.Controller;
                new ReturnHandTask(EntityType.TARGET).Process(game, controller, source, minion, new TaskStack());
                var back = owner.HandZone.LastOrDefault(c => c.Card.IsSameCardAs(minion.Card));
                if (back != null) Enchant(game, source, "BT_711e", back);
            }) }, card =>
            {
                Needs(PlayReq.REQ_TARGET_IF_AVAILABLE, PlayReq.REQ_MINION_TARGET, PlayReq.REQ_NONSELF_TARGET)(card);
                card.TargetingAvailabilityPredicate = (controller, _) => SecretRules.Controls(controller);
                SecretRules.GlowsWithSecret(card);
            });
            R.Token(56543, "BT_711e", new Power { Enchant = new Enchant(Effects.AddCost(2)) { RemoveWhenPlayed = true } });

            // Akama and Akama Prime (which never stays out of Stealth).
            R.Card(56530, "BT_713", new Power { DeathrattleTask = new AddCardTo("BT_713t", EntityType.DECK) });
            R.Card(57156, "BT_713t", new Power { Trigger = new Trigger(TriggerType.AFTER_ATTACK)
            {
                TriggerSource = TriggerSource.SELF,
                SingleTask = Run((game, controller, source, target, stack) => ((Minion)source).HasStealth = true)
            } });
        }
    }
}
