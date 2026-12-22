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
    // United in Stormwind: the Questlines. Each is three Quests in a row (QuestRules.RegisterNextStage), a reward for
    // each stage and a minion for the last one.
    internal static class RemixQuestlines
    {
        private delegate void Act(Game game, Controller me, IEntity source, IPlayable target);

        // Scratch bits kept on the Quest itself while it is being worked on.
        private const GameTag Seen = GameTag.TAG_SCRIPT_DATA_NUM_2;

        private static ISimpleTask Do(Act act) => Run((game, controller, source, target, stack) =>
            act(game, controller, source, target));

        private static Power Cry(Act act) => new Power { PowerTask = Do(act) };

        private static Trigger On(TriggerType type, Act act, TriggerSource who = TriggerSource.FRIENDLY) =>
            new Trigger(type) { TriggerSource = who, SingleTask = Do(act) };

        private static IPlayable Played(Game game) => game.CurrentEventData?.EventSource as IPlayable;

        private static void Quest(IEntity source, int amount = 1)
        {
            if (source is Spell quest && amount > 0) QuestRules.Advance(quest, amount);
        }

        // Advance once for each distinct bit.
        private static void Mark(IEntity source, int bit)
        {
            if (!(source is Spell quest) || (quest[Seen] & bit) != 0) return;
            quest[Seen] |= bit;
            QuestRules.Advance(quest);
        }

        private static Trigger PlayCount(Func<IPlayable, bool> match) => On(TriggerType.PLAY_CARD, (game, me, source, target) =>
        {
            var card = Played(game);
            if (card != null && card != source && match(card)) Quest(source);
        });

        private static Trigger Costs(params int[] costs) => On(TriggerType.PLAY_CARD, (game, me, source, target) =>
        {
            var card = Played(game);
            if (card == null || card == source) return;
            int at = Array.IndexOf(costs, CostRules.PlayedCost(card));
            if (at >= 0) Mark(source, 1 << at);
        });

        private static Trigger Schools() => On(TriggerType.AFTER_CAST, (game, me, source, target) =>
        {
            if (!(game.CurrentEventData?.EventSource is Spell spell)) return;
            if (School(spell.Card, Fire)) Mark(source, 1);
            else if (School(spell.Card, Frost)) Mark(source, 2);
            else if (School(spell.Card, 1)) Mark(source, 4); // Arcane
        });

        // Play three different 1-Cost cards (the Cost each was played for).
        private static Trigger Pennies() => On(TriggerType.PLAY_CARD, (game, me, source, target) =>
        {
            var card = Played(game);
            if (card == null || card == source || CostRules.PlayedCost(card) != 1) return;
            if (me.PlayHistory.Count(e => e.SourceCard.IsSameCardAs(card.Card) && CostRules.PlayedCost(e) == 1) <= 1) Quest(source);
        });

        // "Gain N Attack with your hero": what the hero has gained since it was last looked at.
        private static Trigger HeroAttackGains()
        {
            var look = Do((game, me, source, target) =>
            {
                if (!(source is Spell quest)) return;
                int now = me.Hero.TotalAttackDamage, gained = now - quest[Seen];
                quest[Seen] = now;
                if (gained > 0) QuestRules.Advance(quest, gained);
            });
            return new MultiTrigger(
                new Trigger(TriggerType.AFTER_PLAY_CARD) { TriggerSource = TriggerSource.FRIENDLY, SingleTask = look },
                new Trigger(TriggerType.INSPIRE) { TriggerSource = TriggerSource.FRIENDLY, SingleTask = look },
                new Trigger(TriggerType.AFTER_ATTACK) { TriggerSource = TriggerSource.HERO, SingleTask = look },
                new Trigger(TriggerType.TURN_START) { TriggerSource = TriggerSource.FRIENDLY, SingleTask = look },
                new Trigger(TriggerType.TURN_END) { SingleTask = Do((game, me, source, target) =>
                {
                    if (source is Spell quest) quest[Seen] = 0;
                }) });
        }

        // "Deal damage with 3 spells": the damage listener notes the hit, the cast counts it once.
        private static Trigger SpellHits() => On(TriggerType.AFTER_CAST, (game, me, source, target) =>
        {
            if (!(source is Spell quest) || quest[Seen] == 0) return;
            quest[Seen] = 0;
            QuestRules.Advance(quest);
        });

        private static ICharacter[] Enemies(Controller me) => new ICharacter[] { me.Opponent.Hero }
            .Concat(Foes(me).Where(m => !m.ToBeDestroyed)).ToArray();

        private static Card[] Pirates(Game game, IEntity source) => Remix2019.Pool(game, source,
            c => c.Type == CardType.MINION && c.IsRace(Race.PIRATE), SabberStoneCore.Model.PoolDestination.Summon);

        private static readonly string[] Gizmos = { "SW_052t4", "SW_052t5", "SW_052t6", "SW_052t7" };

        internal static void Apply(Action<int, string, Action<Card>> register)
        {
            var R = new Remix2019Registrar(register);

            void Stage(int dbf, string id, int total, Trigger trigger, string next, Action<Spell, Game, Controller> reward)
            {
                R.Card(dbf, id, new Power { Trigger = trigger }, card =>
                {
                    QuestDefinition.Register(new QuestDefinition(card.AssetId, total, QuestRewardKind.Effect, id,
                        effect: quest => reward(quest, quest.Game, quest.Controller)));
                    if (next != null) QuestRules.RegisterNextStage(card.AssetId, next);
                });
            }

            // The last stage's reward is the card the Quest names (QUEST_REWARD_DATABASE_ID), so it goes through the quest
            // reward path: published in the hand on its FULL_ENTITY, and kept until a hand slot is free. The client's
            // quest-complete animation waits for that card's actor, which a card created with no zone never gets (remix 8.33).
            Action<Spell, Game, Controller> Reward(string id) => (quest, game, me) => QuestRules.GrantCardReward(me, id, quest.Id);

            // Warrior: Raid the Docks.
            bool Pirate(IPlayable card) => card is Minion m && m.IsRace(Race.PIRATE);
            Stage(64280, "SW_028", 3, PlayCount(Pirate), "SW_028t", (quest, game, me) => Draw(game, me, c => c is Weapon));
            Stage(64281, "SW_028t", 3, PlayCount(Pirate), "SW_028t2", (quest, game, me) =>
            {
                for (int i = 0; i < 2; i++)
                {
                    Damage(quest, Pick(game, Enemies(me)), 2);
                    game.DeathProcessingAndAuraUpdate();
                }
            });
            Stage(64282, "SW_028t2", 3, PlayCount(Pirate), null, Reward("SW_028t5"));
            R.Card(67551, "SW_028t5", Cry((game, me, source, target) =>
                Summon(game, me, source, Cards.FromId("SW_028t6"))));
            R.Card(71431, "SW_028t6", new Power { Trigger = On(TriggerType.TURN_START, (game, me, source, target) =>
            {
                var crew = Pirates(game, source);
                if (crew.Length > 0) Summon(game, me, source, Pick(game, crew));
                var arms = Remix2019.Pool(game, source, c => c.Type == CardType.WEAPON && c.Class == CardClass.WARRIOR);
                if (arms.Length > 0) new WeaponTask(Pick(game, arms).Id).Process(game, me, source, null);
                for (int i = 0; i < 2; i++)
                {
                    Damage(source, Pick(game, Enemies(me)), 2);
                    game.DeathProcessingAndAuraUpdate();
                }
            }) });

            // Shaman: Command the Elements.
            bool Overloads(IPlayable card) => card.Card[GameTag.OVERLOAD] > 0;
            Stage(64322, "SW_031", 3, PlayCount(Overloads), "SW_031t", (quest, game, me) => UnlockOverload(me));
            Stage(64323, "SW_031t", 3, PlayCount(Overloads), "SW_031t2",
                (quest, game, me) => Summon(game, me, quest, Cards.FromId("SW_031t8")));
            Stage(64324, "SW_031t2", 2, PlayCount(Overloads), null, Reward("SW_031t7"));
            R.Keep(68136, "SW_031t8");
            R.Card(67752, "SW_031t7", Cry((game, me, source, target) =>
                Generic.AddEnchantmentBlock(game, Cards.FromId("SW_031t7e"), (IPlayable)source, me)));
            R.Token(70170, "SW_031t7e", new Power { Trigger = On(TriggerType.AFTER_CAST, (game, me, source, target) =>
            {
                if (game.CurrentEventData?.EventSource is Spell spell && !spell.IsSecret && !spell.IsQuest)
                    CastCopy(game, me, source, spell.Card);
            }) });

            // Rogue: Find the Imposter.
            bool Spy(IPlayable card) => card.Card.Name.Contains("SI:7", StringComparison.Ordinal);
            void Gizmo(Spell quest, Game game, Controller me) => AddToHand(me, quest, Cards.FromId(Pick(game, Gizmos)));
            Stage(64678, "SW_052", 2, PlayCount(Spy), "SW_052t", Gizmo);
            Stage(64679, "SW_052t", 2, PlayCount(Spy), "SW_052t2", Gizmo);
            Stage(64680, "SW_052t2", 2, PlayCount(Spy), null, Reward("SW_052t3"));
            R.Card(65436, "SW_052t3", Cry((game, me, source, target) =>
            {
                foreach (var gizmo in Gizmos) AddToHand(me, source, Cards.FromId(gizmo));
            }));
            R.Card(66408, "SW_052t4", Cry((game, me, source, target) =>
            {
                if (target is Minion seen) Generic.ReturnToHandBlock.Invoke(seen.Controller, seen);
            }), Targets((PlayReq.REQ_TARGET_TO_PLAY, 0), (PlayReq.REQ_MINION_TARGET, 0), (PlayReq.REQ_ENEMY_TARGET, 0)));
            R.Card(66411, "SW_052t5", Cry((game, me, source, target) =>
            {
                // Three cards of their deck; the cheapest of them goes on top.
                var seen = Some(game, me.Opponent.DeckZone.ToArray(), 3);
                if (seen.Length == 0) return;
                var chosen = seen.OrderBy(c => c.Cost).First();
                me.Opponent.DeckZone.Add(me.Opponent.DeckZone.Remove(chosen));
            }));
            R.Card(66412, "SW_052t6", Cry((game, me, source, target) =>
            {
                if (target is Minion hidden) Enchant(game, source, "SW_052t6e", hidden);
            }), Targets((PlayReq.REQ_TARGET_TO_PLAY, 0), (PlayReq.REQ_MINION_TARGET, 0)));
            R.Token(75157, "SW_052t6e", new Power
            {
                Enchant = new Enchant(Effects.Attack_N(2), new Effect(GameTag.STEALTH, EffectOperator.SET, 1))
            });
            R.Card(67602, "SW_052t7", new Power { DeathrattleTask = Do((game, me, source, target) =>
            {
                var foes = Foes(me).Where(m => !m.ToBeDestroyed).ToArray();
                if (foes.Length > 0) Damage(source, Pick(game, foes), ((IPlayable)source).Card.ATK);
            }) });

            // Warlock: The Demon Seed.
            // Each stage has Lifesteal: its 3 damage already heals 3.
            void Seed(Spell quest, Game game, Controller me) => Damage(quest, me.Opponent.Hero, 3);
            void Bleed(int dbf, string id, string next, Action<Spell, Game, Controller> reward)
            {
                Stage(dbf, id, 12, null, next, reward);
                QuestRules.RegisterDamageListener(dbf, (quest, fact) =>
                    fact.TargetId == quest.Controller.HeroId && fact.TurnControllerId == quest.Controller.Id
                        ? Do((game, me, source, target) => Quest(source, fact.Amount))
                        : null);
            }
            Bleed(64900, "SW_091", "SW_091t", Seed);
            Bleed(64901, "SW_091t", "SW_091t3", Seed);
            Bleed(65160, "SW_091t3", null, Reward("SW_091t4"));
            R.Card(67547, "SW_091t4", Cry((game, me, source, target) =>
                Generic.AddEnchantmentBlock(game, Cards.FromId("SW_091t5"), (IPlayable)source, me)));
            R.Token(67548, "SW_091t5", new Power { Trigger = On(TriggerType.PREDAMAGE, (game, me, source, target) =>
            {
                var data = game.CurrentEventData;
                if (game.CurrentPlayer != me || data == null || data.EventNumber <= 0) return;
                int amount = data.EventNumber;
                data.EventNumber = 0;
                Damage(me.Hero, me.Opponent.Hero, amount);
            }, TriggerSource.HERO) });

            // Paladin: Rise to the Occasion.
            Stage(64308, "SW_313", 3, Pennies(), "SW_313t",
                (quest, game, me) => new WeaponTask("CS2_091").Process(game, me, quest, null));
            Stage(64309, "SW_313t", 3, Pennies(), "SW_313t2", (quest, game, me) =>
                new ReplaceHeroPower(Cards.FromId("AT_132_PALADIN")).Process(game, me, quest, null));
            Stage(64310, "SW_313t2", 3, Pennies(), null, Reward("SW_313t4"));
            R.Card(67610, "SW_313t4", Cry((game, me, source, target) =>
                Generic.AddEnchantmentBlock(game, Cards.FromId("SW_313t4e"), (IPlayable)source, me)));
            R.Token(67611, "SW_313t4e", new Power { Aura = new Aura(AuraType.BOARD, Effects.AttackHealth_N(2))
            {
                Condition = new SelfCondition(p => p.Card.Name == "Silver Hand Recruit")
            } });

            // Hunter: Defend the Dwarven District.
            void Marksman(int dbf, string id, int total, string next, Action<Spell, Game, Controller> reward)
            {
                Stage(dbf, id, total, SpellHits(), next, reward);
                QuestRules.RegisterDamageListener(dbf, (quest, fact) =>
                {
                    if (fact.SourceControllerId != quest.Controller.Id
                        || Cards.FromAssetId(fact.SourceDbfId).Type != CardType.SPELL) return null;
                    return Do((game, me, source, target) => ((IPlayable)source)[Seen] = 1);
                });
            }
            Marksman(64637, "SW_322", 3, "SW_322t", (quest, game, me) =>
                new ReplaceHeroPower(Cards.FromId("DS1h_292")).Process(game, me, quest, null));
            Marksman(64635, "SW_322t", 2, "SW_322t2",
                (quest, game, me) => Enchant(game, quest, "SW_322e", me.Hero.HeroPower));
            Marksman(64636, "SW_322t2", 2, null, Reward("SW_322t4"));
            R.Token(65471, "SW_322e", new Power { Enchant = new Enchant(Effects.SetCost(0)) });
            R.Card(67560, "SW_322t4", Cry((game, me, source, target) =>
                Generic.AddEnchantmentBlock(game, Cards.FromId("SW_322e2"), (IPlayable)source, me)));
            R.Token(67561, "SW_322e2", new Power { Trigger = On(TriggerType.AFTER_CAST, (game, me, source, target) =>
                me.Hero.HeroPower.IsExhausted = false) });

            // Druid: Lost in the Park.
            Stage(64291, "SW_428", 4, HeroAttackGains(), "SW_428t", (quest, game, me) => me.Hero.GainArmor(quest, 5));
            Stage(64333, "SW_428t", 5, HeroAttackGains(), "SW_428t2", (quest, game, me) =>
            {
                me.Hero.GainArmor(quest, 5);
                Generic.Draw(me);
            });
            Stage(64335, "SW_428t2", 6, HeroAttackGains(), null, Reward("SW_428t4"));
            R.Card(67884, "SW_428t4", Cry((game, me, source, target) =>
            {
                Enchant(game, source, "SW_428t4e", me.Hero);
                me.Hero.GainArmor((IPlayable)source, 8);
            }));
            R.Token(67889, "SW_428t4e", new Power { Enchant = new Enchant(Effects.Attack_N(8)) { IsOneTurnEffect = true } });

            // Priest: Seek Guidance. The card it offers from the deck moves to the hand.
            void Guidance(Spell quest, Game game, Controller me) => DiscoverFromDeck(game, me, quest, p => true);
            Stage(64349, "SW_433", 3, Costs(2, 3, 4), "SW_433t", Guidance);
            Stage(64350, "SW_433t", 2, Costs(5, 6), "SW_433t2", Guidance);
            Stage(64352, "SW_433t2", 2, Costs(7, 8), null, Reward("SW_433t3"));
            R.Card(65723, "SW_433t3", Cry((game, me, source, target) =>
            {
                if (me.DeckZone.IsFull) return;
                Generic.InsertIntoDeck(me, Entity.FromCard(me, Cards.FromId("SW_433t3a")), null);
            }));
            R.Card(70897, "SW_433t3a", Cry((game, me, source, target) => me.Opponent.Hero.Destroy()));

            // Mage: Sorcerer's Gambit.
            Stage(64488, "SW_450", 3, Schools(), "SW_450t", (quest, game, me) => Draw(game, me, c => c is Spell));
            Stage(64490, "SW_450t", 3, Schools(), "SW_450t2", (quest, game, me) => Discover(game, me, quest,
                ClassPool(game, quest, me.HeroClass, c => c.Type == CardType.SPELL)));
            Stage(64491, "SW_450t2", 3, Schools(), null, Reward("SW_450t4"));
            R.Card(67550, "SW_450t4", Cry((game, me, source, target) =>
                Generic.AddEnchantmentBlock(game, Cards.FromId("SW_450t4e"), (IPlayable)source, me)));
            R.Token(67552, "SW_450t4e", new Power
            {
                Enchant = new Enchant(new Effect(GameTag.SPELLPOWER, EffectOperator.ADD, 3))
            });
        }
    }
}
