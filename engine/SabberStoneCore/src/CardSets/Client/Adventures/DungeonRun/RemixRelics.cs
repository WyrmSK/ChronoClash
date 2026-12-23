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
using static SabberStoneCore.CardSets.Client.Adventures.DungeonRun.DalaranHeistTreasures;
using static SabberStoneCore.CardSets.Client.Adventures.DungeonRun.DungeonRunTreasures;
using EnchantmentEntity = SabberStoneCore.Model.Entities.Enchantment;

namespace SabberStoneCore.CardSets.Client.Adventures.DungeonRun
{
    // The remix 8.4 relics (remix/ROADMAP.md, "Reliquias propias"; remix/treasures/remix-treasures.md): passive treasures that
    // change the board. Like the multipliers (RemixTreasures), each borrows the face of a client card no run plays (an active
    // treasure of Dalaran Heist or Monster Hunt, or a Rastakhan's Rumble Shrine passive) and keeps its effect on a client player
    // enchantment no run uses; the plugin gives each face the remix's name and text (CardDefOverride). They resolve as Start of
    // Game from the loadout and only ever act for their owner.
    internal static partial class RemixTreasures
    {
        // Face ids, in remix-treasures.json's order.
        internal const string Rebirth = "TRLA_805", Legends = "DALA_720", BattleEcho = "DALA_722", Vanguard = "GILA_602",
            Spoils = "GILA_812", FieldHospital = "TRLA_803", Mutation = "DALA_702", Evolution = "GILA_910", Roulette = "DALA_701",
            ChaosPower = "GILA_901", ArcaneRain = "DALA_712", WarEchoes = "GILA_852b", GraveEchoes = "TRLA_807";

        public static readonly IReadOnlyList<string> RelicIds = new[] {
            Rebirth, Legends, BattleEcho, Vanguard, Spoils, FieldHospital, Mutation, Evolution, Roulette, ChaosPower, ArcaneRain, WarEchoes,
            GraveEchoes };

        // Relics a boss never gets (the run refuses them in a boss's relics, RunRemixOptions).
        public static readonly IReadOnlyList<string> PlayerOnly = new[] { WarEchoes, GraveEchoes };

        // War Echoes triggers at most this many Battlecries a turn: a Battlecry that summons a Battlecry minion (or Reborn that
        // brings one back) cannot chain forever.
        internal const int EchoesPerTurn = 5;

        // The keywords Mutation draws from (each a tag the engine's own cards set on a minion).
        internal static readonly GameTag[] MutationKeywords = {
            GameTag.TAUNT, GameTag.DIVINE_SHIELD, GameTag.RUSH, GameTag.WINDFURY, GameTag.LIFESTEAL, GameTag.POISONOUS, GameTag.REBORN };

        // The classes whose basic Hero Power Chaotic Power draws from.
        internal static readonly CardClass[] PowerClasses = {
            CardClass.DEATHKNIGHT, CardClass.DEMONHUNTER, CardClass.DRUID, CardClass.HUNTER, CardClass.MAGE, CardClass.PALADIN,
            CardClass.PRIEST, CardClass.ROGUE, CardClass.SHAMAN, CardClass.WARLOCK, CardClass.WARRIOR };

        // Hand Roulette: the new card costs this much more than the old one at most (at least 1 more).
        internal const int RouletteSpread = 3;

        // Each relic's player enchantment (a client "Player Enchant" card no run uses), and Hand Roulette's cost keeper.
        // remix 8.30: never one a Monster Hunt treasure or hero uses. Arcane Rain had Rewind's (GILA_911e): a boss holding it
        // restarted the fight when it died (TimeResetRules reads GILA_911e). Spoils, Roulette and Chaos shared others the same way.
        private const string RebirthEnchant = "TRLA_806e", LegendsEnchant = "DALA_735e", BattleEchoEnchant = "DALA_724e",
            VanguardEnchant = "GILA_602e2", SpoilsEnchant = "DALA_831e", HospitalEnchant = "TRLA_803e2", MutationEnchant = "TRLA_807e",
            EvolutionEnchant = "TRLA_808e", RouletteEnchant = "TRLA_113e", RouletteCost = "DALA_701e", SpoilsShadow = "LOOT_187e", ChaosEnchant = "TRLA_114e",
            RainEnchant = "TRLA_128e", EchoesEnchant = "TRLA_801e2", GraveEchoesEnchant = "TRLA_807e2";

        private static void ApplyRelics(Action<int, string, Action<Card>> register)
        {
            // Rebirth (Pact with the Loa): The first minion you play each turn has Reborn.
            Relic(register, 53041, Rebirth, 53046, RebirthEnchant, new Trigger(TriggerType.AFTER_PLAY_MINION) {
                TriggerSource = TriggerSource.FRIENDLY, SingleTask = new CustomTask(FirstReborn) });

            // Call of Legends (Swampqueen's Call): Each minion you summon (not played from your hand or by your Hero Power) becomes
            // a random Legendary minion, of any Cost (remix 8.52; until then one of the same Cost).
            Relic(register, 54400, Legends, 54465, LegendsEnchant, new Trigger(TriggerType.AFTER_SUMMON) {
                TriggerSource = TriggerSource.MINIONS, Condition = new SelfCondition(p => Summoned(p) && !ByHeroPower(p)), SingleTask = new CustomTask(BecomeLegend) });

            // Battle Echo (Annoy-o Horn): After you play a Battlecry minion, the Battlecry of another random friendly Battlecry
            // minion triggers too (BattlecryReplayRules: random legal target).
            Relic(register, 54401, BattleEcho, 55350, BattleEchoEnchant, new Trigger(TriggerType.AFTER_PLAY_MINION) {
                TriggerSource = TriggerSource.FRIENDLY, Condition = new SelfCondition(p => p is Minion m && m.HasBattleCry),
                SingleTask = new CustomTask(EchoAnother) });

            // Vanguard (Victorious Rally): Your minions have +1/+1 and Rush (the ones you play included). The aura's effects sit
            // on the minions with no enchantment card of their own.
            register(47952, Vanguard, card => Passive(card, s => AttachToPlayer(s, VanguardEnchant)));
            register(47954, VanguardEnchant, card => PlayerEnchantment(card, new Power {
                Aura = new Aura(AuraType.BOARD, Effects.AttackHealth_N(1).Append(Effects.Rush).ToArray()) }));

            // Spoils of War (Bestiary): When one of your minions kills an enemy minion, add a 1/1 copy of it to your hand.
            Relic(register, 48370, Spoils, 54563, SpoilsEnchant, new Trigger(TriggerType.TAKE_DAMAGE) {
                TriggerSource = TriggerSource.OP_MINIONS, SingleTask = new CustomTask(TakeSpoils) });

            // Field Hospital (Fortified Spirit): At the end of each turn, restore your minions to full Health.
            Relic(register, 50963, FieldHospital, 50965, HospitalEnchant, new Trigger(TriggerType.TURN_END) {
                TriggerSource = TriggerSource.ALL, EitherTurn = true, SingleTask = new CustomTask(Hospital) });

            // Mutation (Gnomish Army Knife): Each minion that enters your side gains a random keyword it lacks (Taunt, Divine
            // Shield, Rush, Windfury, Lifesteal, Poisonous or Reborn).
            Relic(register, 53952, Mutation, 53051, MutationEnchant, new Trigger(TriggerType.AFTER_SUMMON) {
                TriggerSource = TriggerSource.MINIONS, SingleTask = new CustomTask(Mutate) });

            // Evolution (Puzzle Box): After you play a minion, transform it into a random minion that costs (1) more (the
            // engine's Ever-Changing Elixir transform).
            Relic(register, 49318, Evolution, 53054, EvolutionEnchant, new Trigger(TriggerType.AFTER_PLAY_MINION) {
                TriggerSource = TriggerSource.FRIENDLY, SingleTask = new CustomTask(Evolve) });

            // Hand Roulette (The Box): At the start of your turn, a random card in your hand becomes a random card of your class
            // or neutral that costs (1) to (3) more, and keeps the Cost the old card had (its printed Cost; a card spun again keeps
            // the Cost it already kept).
            Relic(register, 53950, Roulette, 52785, RouletteEnchant, new Trigger(TriggerType.TURN_START) {
                TriggerSource = TriggerSource.FRIENDLY, SingleTask = new CustomTask(SpinRoulette) });
            register(53951, RouletteCost, card => {
                card.Power = new Power { Enchant = new Enchant(Effects.SetCost(0)) { UseScriptTag = true } };
                DungeonRunCards.Plain(card);
            });

            // Chaotic Power (Chaos Theory): At the start of your turn, your Hero Power becomes the basic Hero Power of another
            // random class.
            Relic(register, 48613, ChaosPower, 53956, ChaosEnchant, new Trigger(TriggerType.TURN_START) {
                TriggerSource = TriggerSource.FRIENDLY, SingleTask = new CustomTask(ShufflePower) });

            // Arcane Rain (Orb of the Untold): At the end of your turn, cast a random spell that costs as much as your Mana Crystals
            // (remix 8.52; the nearest lower Cost there is when no spell costs that). An automatic cast; remix 8.44: a harmful
            // spell aims at an enemy, a helpful one at a friend, else at random.
            Relic(register, 54004, ArcaneRain, 54112, RainEnchant, new Trigger(TriggerType.TURN_END) {
                TriggerSource = TriggerSource.FRIENDLY, SingleTask = new CustomTask(Rain) });

            // War Echoes (Militia Horn): When a Battlecry minion is summoned on your side (not played from your hand: a token, a
            // minion put into play, a copy, one back from Reborn), its Battlecry triggers too. At most EchoesPerTurn a turn.
            // Player only: a boss never has it. remix 8.95: a minion Call of Legends is about to change waits for its new Battlecry
            // (BecomeLegend).
            Relic(register, 48383, WarEchoes, 50958, EchoesEnchant, new Trigger(TriggerType.AFTER_SUMMON) {
                TriggerSource = TriggerSource.MINIONS,
                Condition = new SelfCondition(p => p is Minion m && m.HasBattleCry && Summoned(m) && EchoesLeft(m) && !Becoming(m)),
                SingleTask = new CustomTask(Echo) });

            // remix 9.21 (the user: "lo mismo pero con deathrattle"), Grave Echoes (Boon Reaper, a Shrine passive no run plays):
            // War Echoes' twin. When a Deathrattle minion is summoned on your side (not played from your hand), its Deathrattle
            // triggers. At most EchoesPerTurn a turn, its own count: a Deathrattle that summons a Deathrattle minion stops there.
            // Player only, as War Echoes.
            Relic(register, 53050, GraveEchoes, 53052, GraveEchoesEnchant, new Trigger(TriggerType.AFTER_SUMMON) {
                TriggerSource = TriggerSource.MINIONS,
                Condition = new SelfCondition(p => p is Minion m && m.HasDeathrattle && Summoned(m) && GraveEchoesLeft(m) && !Becoming(m)),
                SingleTask = new CustomTask(GraveEcho) });
        }

        // A relic whose effect is one trigger on its player enchantment.
        private static void Relic(Action<int, string, Action<Card>> register, int dbf, string id, int enchantDbf, string enchant, Trigger trigger)
        {
            register(dbf, id, card => Passive(card, s => AttachToPlayer(s, enchant)));
            register(enchantDbf, enchant, card => PlayerEnchantment(card, new Power { Trigger = trigger }));
        }

        private static EnchantmentEntity Actor(Controller owner, string enchant) =>
            owner.AppliedEnchantments?.FirstOrDefault(e => e.Card == Cards.FromId(enchant));

        // A minion summoned by an effect, not played from the hand: no play of this entity is in its controller's history.
        // (A summon reuses no entity id, Reborn included; a minion that is played gets a play entry before it is summoned.)
        internal static bool Summoned(IPlayable minion) =>
            minion is Minion && !minion.Controller.PlayHistory.Any(e => e.SourceId == minion.Id);

        // A summon the owner's Hero Power makes: while its effect resolves, or from a passive power's trigger (its summoner).
        private static bool ByHeroPower(IPlayable minion) => RepeatRules.IsResolvingHeroPower(minion.Controller)
            || minion.Game.CurrentEventData?.EventSource is HeroPower;

        private static void FirstReborn(Game game, Controller controller, IEntity source, IPlayable target, TaskStack stack)
        {
            if (!(target is Minion minion) || minion.Controller != controller || minion.Zone != controller.BoardZone || minion.ToBeDestroyed) return;
            if (!Spend((IPlayable)source, 1)) return;
            if (minion[GameTag.REBORN] == 0) new SetGameTagTask(GameTag.REBORN, 1, EntityType.TARGET).Process(game, controller, source, minion, stack);
        }

        private static void BecomeLegend(Game game, Controller controller, IEntity source, IPlayable target, TaskStack stack)
        {
            if (!(target is Minion minion) || minion.Controller != controller || minion.Zone != controller.BoardZone || minion.ToBeDestroyed) return;
            // Already a Legendary: nothing to become.
            if (minion.Card.Rarity == Rarity.LEGENDARY) return;
            var legends = Cards.RandomPool(game, PoolDestination.Transform, source).All
                .Where(c => c.Type == CardType.MINION && c.Rarity == Rarity.LEGENDARY).OrderBy(c => c.Id, StringComparer.Ordinal).ToList();
            if (legends.Count == 0) return;
            var changed = Generic.ChangeEntityBlock(controller, minion, legends[DungeonRunCards.Pick(game, legends.Count)], true);
            // remix 8.95 (the user: War Echoes did nothing with this relic): the relics' conditions are asked of the minion as summoned,
            // before it changes, so War Echoes takes the Legendary's Battlecry from here, whichever relic came first.
            if (changed is Minion legend && legend.HasBattleCry && EchoesLeft(legend))
                game.TaskQueue.Enqueue(new CustomTask(Echo), controller, Actor(controller, EchoesEnchant), legend, historyTrigger: true);
            if (changed is Minion dead && dead.HasDeathrattle && GraveEchoesLeft(dead))
                game.TaskQueue.Enqueue(new CustomTask(GraveEcho), controller, Actor(controller, GraveEchoesEnchant), dead, historyTrigger: true);
        }

        /// <summary>This minion's summon is about to turn it into another one, so its own "when summoned" goes first (Generic.AfterSummonTrigger).</summary>
        internal static bool BecomesOnSummon(Minion minion) => Becoming(minion) && Summoned(minion);

        // Whether Call of Legends changes this summoned minion (its own condition and BecomeLegend's).
        private static bool Becoming(Minion minion) => minion.Card.Rarity != Rarity.LEGENDARY && !ByHeroPower(minion) && Actor(minion.Controller, LegendsEnchant) != null;

        private static void Evolve(Game game, Controller controller, IEntity source, IPlayable target, TaskStack stack)
        {
            if (!(target is Minion minion) || minion.Controller != controller || minion.Zone != controller.BoardZone || minion.ToBeDestroyed) return;
            new TransformMinionTask(EntityType.TARGET, 1).Process(game, controller, source, minion, stack);
        }

        private static void EchoAnother(Game game, Controller controller, IEntity source, IPlayable target, TaskStack stack)
        {
            var others = controller.BoardZone.Interactable.Where(m => m != target && BattlecryReplayRules.CanReplay(m)).ToList();
            if (others.Count == 0) return;
            BattlecryReplayRules.Replay(others[DungeonRunCards.Pick(game, others.Count)], source);
        }

        private static void TakeSpoils(Game game, Controller controller, IEntity source, IPlayable target, TaskStack stack)
        {
            if (!(target is Minion victim) || victim.Controller == controller || !victim.ToBeDestroyed) return;
            var hit = game.CurrentEventData;
            // The killing blow only: from one of the owner's minions, to a minion that was alive before this damage.
            if (hit?.EventTarget != victim || !(hit.EventSource is Minion killer) || killer.Controller != controller) return;
            if (!WasAliveBefore(victim, hit.EventNumber)) return;
            var copy = Entity.FromCard(controller, victim.Card, new EntityData {
                [GameTag.CREATOR] = source.Id, [GameTag.DISPLAYED_CREATOR] = source.Id });
            if (!Generic.AddHandPhase(controller, copy)) return;
            // 1/1 as Twilight's Call's copies are ("Shadowy": the engine's 1/1 enchantment).
            Generic.AddEnchantmentBlock(game, Cards.FromId(SpoilsShadow), (IPlayable)source, copy);
            // And it costs half the original's Cost, rounded up (6 -> 3, 1 -> 1, 0 -> 0), through the same Cost keeper Hand Roulette uses.
            Generic.AddEnchantmentBlock(game, Cards.FromId(RouletteCost), (IPlayable)source, copy, (victim.Card.Cost + 1) / 2);
        }

        // Whether the damage just dealt (amount) is what took the minion from alive to dead (not a hit on a minion already dying).
        private static bool WasAliveBefore(Minion minion, int amount) => minion.Health + amount > 0;

        private static void Hospital(Game game, Controller controller, IEntity source, IPlayable target, TaskStack stack)
        {
            var hurt = controller.BoardZone.Interactable.Where(m => m.Damage > 0 && !m.ToBeDestroyed).Cast<ICharacter>().ToList();
            if (hurt.Count > 0) HealingRules.Heal((IPlayable)source, hurt, 0, full: true);
        }

        private static void Mutate(Game game, Controller controller, IEntity source, IPlayable target, TaskStack stack)
        {
            if (!(target is Minion minion) || minion.Controller != controller || minion.Zone != controller.BoardZone || minion.ToBeDestroyed) return;
            var missing = MutationKeywords.Where(tag => minion[tag] == 0).ToList();
            if (missing.Count == 0) return;
            new SetGameTagTask(missing[DungeonRunCards.Pick(game, missing.Count)], 1, EntityType.TARGET).Process(game, controller, source, minion, stack);
        }

        private static void SpinRoulette(Game game, Controller controller, IEntity source, IPlayable target, TaskStack stack)
        {
            var pool = Cards.RandomPool(game, PoolDestination.Hand, source).ClassAndNeutral(controller.HeroClass);
            // Only cards that can become something dearer.
            var hand = controller.HandZone.Where(p => Dearer(pool, p.Card.Cost).Count > 0).ToList();
            if (hand.Count == 0) return;
            var old = hand[DungeonRunCards.Pick(game, hand.Count)];
            // The Cost to keep: the printed one, or the one an earlier spin kept (a card spun again climbs and still costs that).
            var kept = old.AppliedEnchantments?.LastOrDefault(e => e.Card == Cards.FromId(RouletteCost));
            int cost = kept != null ? kept[GameTag.TAG_SCRIPT_DATA_NUM_1] : old.Card.Cost;
            var options = Dearer(pool, old.Card.Cost);
            var card = options[DungeonRunCards.Pick(game, options.Count)];
            var changed = Generic.ChangeEntityBlock(controller, old, card, true);
            Generic.AddEnchantmentBlock(game, Cards.FromId(RouletteCost), (IPlayable)source, changed, cost);
        }

        private static List<Card> Dearer(IReadOnlyList<Card> pool, int cost) =>
            pool.Where(c => c.Cost > cost && c.Cost <= cost + RouletteSpread).OrderBy(c => c.Id, StringComparer.Ordinal).ToList();

        private static void ShufflePower(Game game, Controller controller, IEntity source, IPlayable target, TaskStack stack)
        {
            string current = controller.Hero.HeroPower?.Card.Id;
            var powers = PowerClasses.Select(BasicHeroPowerRules.PowerId).Where(id => id != current).Distinct().ToList();
            if (powers.Count == 0) return;
            new ReplaceHeroPower(Cards.FromId(powers[DungeonRunCards.Pick(game, powers.Count)])).Process(game, controller, source, null);
            BasicHeroPowerRules.ActivateGiven(controller, controller.Hero.HeroPower);
        }

        private static void Rain(Game game, Controller controller, IEntity source, IPlayable target, TaskStack stack)
        {
            if (game.Resolution.HasSuspendedEffect) return;
            int mana = controller.BaseMana;
            var spells = Cards.RandomPool(game, PoolDestination.Other, source).All
                .Where(c => c.Type == CardType.SPELL && c.Cost <= mana && !c.IsQuest)
                .OrderBy(c => c.Id, StringComparer.Ordinal).ToList();
            if (spells.Count == 0) return;
            int cost = spells.Max(c => c.Cost);
            spells.RemoveAll(c => c.Cost != cost);
            var spell = spells[DungeonRunCards.Pick(game, spells.Count)];
            // remix 8.44: a harmful spell at an enemy, a helpful one at a friend (AutoCastIntent); random when that side has none.
            AutoPlayRules.Play(Entity.FromCard(controller, spell), (IPlayable)source, targetByIntent: true);
        }

        private static bool EchoesLeft(Minion minion)
        {
            var actor = Actor(minion.Controller, EchoesEnchant);
            return actor != null && Left(actor, EchoesPerTurn);
        }

        private static bool GraveEchoesLeft(Minion minion)
        {
            var actor = Actor(minion.Controller, GraveEchoesEnchant);
            return actor != null && Left(actor, EchoesPerTurn);
        }

        private static void GraveEcho(Game game, Controller controller, IEntity source, IPlayable target, TaskStack stack)
        {
            if (!(target is Minion minion) || minion.Controller != controller || minion.Zone != controller.BoardZone || minion.ToBeDestroyed
                || !minion.HasDeathrattle) return;
            if (!Spend((IPlayable)source, EchoesPerTurn)) return;
            new ActivateDeathrattleTask(EntityType.TARGET).Process(game, controller, source, minion, stack);
        }

        private static void Echo(Game game, Controller controller, IEntity source, IPlayable target, TaskStack stack)
        {
            if (!(target is Minion minion) || minion.Controller != controller || !BattlecryReplayRules.CanReplay(minion)) return;
            if (!Spend((IPlayable)source, EchoesPerTurn)) return;
            BattlecryReplayRules.Replay(minion, source);
        }
    }
}
