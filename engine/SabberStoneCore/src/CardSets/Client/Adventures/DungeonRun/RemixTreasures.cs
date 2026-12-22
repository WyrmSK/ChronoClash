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
using SabberStoneCore.Model.Events;
using SabberStoneCore.Tasks;
using SabberStoneCore.Tasks.SimpleTasks;
using SabberStoneCore.Triggers;
using static SabberStoneCore.CardSets.Client.Adventures.DungeonRun.DalaranHeistTreasures;
using static SabberStoneCore.CardSets.Client.Adventures.DungeonRun.DungeonRunTreasures;
using EnchantmentEntity = SabberStoneCore.Model.Entities.Enchantment;

namespace SabberStoneCore.CardSets.Client.Adventures.DungeonRun
{
    // The SoloStone remix's own passive treasures: multipliers ("multiply, don't add", remix/DISENO.md). No adventure has them,
    // so each borrows the face of a client card that never plays in a Dungeon Run (Rastakhan's Rumble's Shrine treasures, and
    // two Dalaran Heist and Monster Hunt treasures no run offers) and the engine gives that id the remix's effect. The remix's
    // name and text for each are in remix/treasures/remix-treasures.md. They resolve like the other passives
    // (DungeonRunTreasures): set aside in the loadout, a Start of Game effect after the mulligans. "Your Battlecries /
    // Deathrattles trigger twice" are Kobolds & Catacombs' own Battle Totem and Totem of the Dead.
    internal static partial class RemixTreasures
    {
        // The remix's multiplier treasures (remix/treasures/remix-treasures.json lists them with the relics, RelicIds).
        public static readonly IReadOnlyList<string> Ids = new[] { "DALA_740", "GILA_911", "TRLA_804", "TRLA_802", "TRLA_809", "TRLA_801" };

        // Everlasting Devotion copies at most this many minions a turn; Favor of the Gods spreads at most this many buffs a turn.
        internal const int CopiesPerTurn = 2, SpreadsPerTurn = 20;

        private const string WisdomballEnchant = "DALA_740e", Spellcast = "DALA_740e3";
        private const string DevotionEnchant = "TRLA_805e";
        private const string FavorEnchant = "TRLA_802e2", Favored = "TRLA_802e";
        private const string WindfallEnchant = "TRLA_809e", Windfall = "TRLA_809e3";

        internal static void Apply(Action<int, string, Action<Card>> register)
        {
            // Wondrous Wisdomball: The first spell you cast each turn is cast twice (same target: the engine's "cast twice", as
            // Tyrande's). At the start of each of your turns the player enchantment replaces an unused charge with a new one.
            register(55500, "DALA_740", card => Passive(card, s => {
                var enchant = AttachToPlayer(s, WisdomballEnchant);
                if (s.Game.CurrentPlayer == s.Controller) RefreshSpellcast(s.Controller, enchant);
            }));
            register(55501, WisdomballEnchant, card => PlayerEnchantment(card, new Power {
                Trigger = new Trigger(TriggerType.TURN_START) { TriggerSource = TriggerSource.FRIENDLY,
                    SingleTask = new CustomTask((game, controller, source, target, stack) => RefreshSpellcast(controller, (IPlayable)source)) } }));
            register(55553, Spellcast, card => PlayerEnchantment(card, new Power()));

            // Overtime (Rewind's face; remix 9.2, the user): Your minions' end of turn effects trigger twice. Minions only (Drakkari
            // Enchanter's rule also doubled the other relics'): AuraSpellRules.DoublesMinionEnd reads the enchantment.
            register(49320, "GILA_911", card => Passive(card, s => AttachToPlayer(s, Actions.AuraSpellRules.Overtime)));

            // Everlasting Devotion: After you summon a minion, summon a copy of it (its stats, enchantments and damage, as
            // Khadgar's copies), at most CopiesPerTurn a turn. The copies do not trigger it.
            register(53038, "TRLA_804", card => Passive(card, s => AttachToPlayer(s, DevotionEnchant)));
            register(53042, DevotionEnchant, card => PlayerEnchantment(card, new Power {
                Trigger = new Trigger(TriggerType.AFTER_SUMMON) { TriggerSource = TriggerSource.MINIONS,
                    Condition = new SelfCondition(Devotable), SingleTask = new CustomTask(Devotion) } }));

            // Favor of the Gods: After you give a friendly minion stats, give the same stats to your other minions that share a
            // minion type with it. Stats only, and only lasting buffs (a buff for this turn does not spread). Its own buff does
            // not spread again, and it spreads at most SpreadsPerTurn times a turn, so minions that buff themselves when they are
            // buffed cannot loop.
            register(50961, "TRLA_802", card => Passive(card, s => AttachToPlayer(s, FavorEnchant)));
            register(50962, FavorEnchant, card => {
                PlayerEnchantment(card, new Power());
                StatGainRules.DeclarePlayerListener(card, Favor);
            });
            register(50960, Favored, card => PlayerEnchantment(card, new Power {
                Enchant = new Enchant(Effects.AttackHealth_N(0)) { UseScriptTag = true } }));

            // Windfall Blessing: Your 1-Cost minions have +2/+2 (minions in play whose card costs (1), an affix's discount
            // included: the run's variant of the card has the lower cost).
            register(53056, "TRLA_809", card => Passive(card, s => AttachToPlayer(s, WindfallEnchant)));
            register(53057, WindfallEnchant, card => PlayerEnchantment(card, new Power {
                Aura = new Aura(AuraType.BOARD, Windfall) { Condition = new SelfCondition(p => p.Card.Cost == 1) } }));
            register(54201, Windfall, card => Enchantment(card, Effects.AttackHealth_N(2)));

            // Sacred Ritual: Your spells deal double damage (Prophet Velen's multiplier for spells, applied after Spell
            // Damage; two of them would quadruple it).
            register(50957, "TRLA_801", card => OwnAura(card, new Effect(GameTag.SPELLPOWER_DOUBLE, EffectOperator.ADD, 1)));

            // The remix 8.4 relics (RemixRelics.cs).
            ApplyRelics(register);

            // The remix 8.44 relics and active treasure (RemixRelics844.cs).
            ApplyRelics844(register);

            // The remix 8.57 relics (RemixRelics857.cs).
            ApplyRelics857(register);
            ApplyRelics888(register);
            ApplyRelics899(register);
            ApplyRelics902(register);
            ApplyRelicsDhDk(register);
        }

        // A treasure whose effect is a controller aura of its own, kept on the set-aside treasure (Battle Totem's form).
        private static void OwnAura(Card card, Effect effect)
        {
            Passive(card, s => s.Card.Power.Aura.Activate(s));
            card.Power.Aura = new Aura(AuraType.CONTROLLER, effect);
        }

        // The treasure's player enchantment, always as an entity (a listener has no aura or trigger that would make one).
        private static EnchantmentEntity AttachToPlayer(IPlayable source, string id)
        {
            Card card = Cards.FromId(id);
            if (card.Power?.Aura != null || card.Power?.Trigger != null)
            {
                PlayerEnchant(source, id);
                return source.Controller.AppliedEnchantments.Last(e => e.Card == card);
            }
            return EnchantmentEntity.GetInstance(source.Controller, source, source.Controller, card);
        }

        private static void RefreshSpellcast(Controller controller, IPlayable source)
        {
            foreach (var old in controller.AppliedEnchantments?.Where(e => e.Card == Cards.FromId(Spellcast) && e.Creator?.Id == source.Id).ToList()
                     ?? new List<EnchantmentEntity>())
                old.Remove();
            RepeatRules.Grant(controller, source, Spellcast);
        }

        // The per-turn count is kept on the player enchantment: TAG_SCRIPT_DATA_NUM_1 (this turn's uses) and _NUM_2 (the turn).
        private static bool Spend(IPlayable actor, int limit)
        {
            int turn = actor.Game.Turn;
            if (actor[GameTag.TAG_SCRIPT_DATA_NUM_2] != turn)
            {
                actor[GameTag.TAG_SCRIPT_DATA_NUM_1] = 0;
                actor[GameTag.TAG_SCRIPT_DATA_NUM_2] = turn;
            }
            if (actor[GameTag.TAG_SCRIPT_DATA_NUM_1] >= limit) return false;
            actor[GameTag.TAG_SCRIPT_DATA_NUM_1] = actor[GameTag.TAG_SCRIPT_DATA_NUM_1] + 1;
            return true;
        }

        private static bool Left(IPlayable actor, int limit) =>
            actor[GameTag.TAG_SCRIPT_DATA_NUM_2] != actor.Game.Turn || actor[GameTag.TAG_SCRIPT_DATA_NUM_1] < limit;

        // Devotion's trigger condition, on the summoned minion: not one of its own copies, and copies left this turn. Checked
        // before the trigger runs, so a summon it will not copy shows no trigger at all.
        private static bool Devotable(IPlayable summoned)
        {
            var actor = summoned.Controller.AppliedEnchantments?.FirstOrDefault(e => e.Card == Cards.FromId(DevotionEnchant));
            return actor != null && summoned[GameTag.DISPLAYED_CREATOR] != actor.Id && Left(actor, CopiesPerTurn);
        }

        private static void Devotion(Game game, Controller controller, IEntity source, IPlayable target, TaskStack stack)
        {
            if (!(target is Minion minion) || minion.Controller != controller || minion.Zone != controller.BoardZone
                || controller.BoardZone.IsFull || minion.IsDead) return;
            // A copy this treasure made names it as its creator.
            if (minion[GameTag.DISPLAYED_CREATOR] == source.Id) return;
            var actor = (IPlayable)source;
            if (!Spend(actor, CopiesPerTurn)) return;
            Generic.Copy(controller, actor, minion, Zone.PLAY,
                zonePosition: Math.Min(minion.ZonePosition + 1, controller.BoardZone.SlotCount), preserveBoardMinionState: true);
        }

        private static void Favor(EnchantmentEntity actor, StatGainedEvent gain)
        {
            var owner = (Controller)actor.Target;
            if (gain.EffectId == Favored || gain.SourceControllerId != owner.Id || OneTurn(gain.EffectId)) return;
            if (!(gain.Sender is Minion target) || target.Controller != owner || target.Zone != owner.BoardZone) return;
            var mates = owner.BoardZone.Interactable.Where(m => m != target && !m.IsDead && m.Card.SharesRaceWith(target.Card)).ToArray();
            if (mates.Length == 0 || !Spend(actor, SpreadsPerTurn)) return;
            Card favored = Cards.FromId(Favored);
            foreach (var mate in mates)
                Generic.AddEnchantmentBlock(owner.Game, favored, actor, mate, gain.Attack, gain.Health);
        }

        private static bool OneTurn(string effectId)
        {
            if (string.IsNullOrEmpty(effectId)) return false;
            Card effect;
            try { effect = Cards.FromId(effectId); }
            catch (KeyNotFoundException) { return false; }
            return effect[GameTag.TAG_ONE_TURN_EFFECT] == 1 || effect.Power?.Enchant?.IsOneTurnEffect == true;
        }
    }
}
