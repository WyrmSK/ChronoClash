using System;
using System.Linq;
using SabberStoneCore.Actions;
using SabberStoneCore.Auras;
using SabberStoneCore.Conditions;
using SabberStoneCore.Enchants;
using SabberStoneCore.Enums;
using SabberStoneCore.Loader;
using SabberStoneCore.Model;
using SabberStoneCore.Model.Entities;
using SabberStoneCore.Tasks;
using SabberStoneCore.Tasks.SimpleTasks;
using SabberStoneCore.Triggers;
using static SabberStoneCore.CardSets.Client.Adventures.DungeonRun.DalaranHeistTreasures;
using static SabberStoneCore.CardSets.Client.Adventures.DungeonRun.DungeonRunTreasures;

namespace SabberStoneCore.CardSets.Client.Adventures.DungeonRun
{
    // Duels' passive treasures (PVPDR_*, https://hearthstone.wiki.gg/wiki/Duels), first batch (remix/treasures/
    // passives-inventory.md, "Duels"). The client has these cards but the facts file has no row for them: RemixCodeCards
    // defines each in code (the client's id, a synthetic AssetId, no client values), and the client draws its own art and
    // text. Each resolves like the other adventures' passives: Start of Game from the loadout, a player enchantment carrying
    // the effect. The texts followed are the 37.0 client's.
    internal static partial class DuelsPassives
    {
        private static void Register(Action<int, string, Action<Card>> register, string id, Action<Card> configure) =>
            register(RemixCodeCards.AssetId(id), id, configure);

        internal static void Apply(Action<int, string, Action<Card>> register)
        {
            // Rocket Backpacks: The first minion you play each turn has Rush.
            Register(register, "PVPDR_SCH_Passive11", card => Passive(card, s => PlayerEnchant(s, "PVPDR_SCH_Passive11e1")));
            Register(register, "PVPDR_SCH_Passive11e1", card => PlayerEnchantment(card, new Power {
                Trigger = FirstEachTurn(TriggerType.AFTER_PLAY_MINION, c => c.Type == CardType.MINION,
                    new AddEnchantmentTask("PVPDR_SCH_Passive11e2", EntityType.TARGET)) }));
            Register(register, "PVPDR_SCH_Passive11e2", card => Enchantment(card, new Effect(GameTag.RUSH, EffectOperator.SET, 1)));

            // The Floor is Lava: After you play your first minion each turn, deal 1 damage to it and give it +2 Attack.
            Register(register, "PVPDR_SCH_Passive39", card => Passive(card, s => PlayerEnchant(s, "PVPDR_SCH_Passive39e")));
            Register(register, "PVPDR_SCH_Passive39e", card => PlayerEnchantment(card, new Power {
                Trigger = FirstEachTurn(TriggerType.AFTER_PLAY_MINION, c => c.Type == CardType.MINION, ComplexTask.Create(
                    new DamageTask(1, EntityType.TARGET), new AddEnchantmentTask("PVPDR_SCH_Passive39e2", EntityType.TARGET))) }));
            Register(register, "PVPDR_SCH_Passive39e2", card => Enchantment(card, Effects.Attack_N(2)));

            // Fireshaper: After you cast a spell, deal 1 damage to a random enemy (Spell Damage counts, "$1"). The damage function
            // adds Spell Damage only for a Spell source, so the player's is added here (SpellDamageRules, as for any non-spell).
            Register(register, "PVPDR_SCH_Passive23", card => Passive(card, s => PlayerEnchant(s, "PVPDR_SCH_Passive23e")));
            Register(register, "PVPDR_SCH_Passive23e", card => PlayerEnchantment(card, new Power {
                Trigger = new Trigger(TriggerType.AFTER_CAST) { TriggerSource = TriggerSource.FRIENDLY, SingleTask = ComplexTask.Create(
                    new RandomTask(1, EntityType.ENEMIES), new CustomTask((game, controller, source, target, stack) => {
                        foreach (var enemy in stack?.Playables?.OfType<ICharacter>().ToList() ?? new System.Collections.Generic.List<ICharacter>())
                            Generic.DamageCharFunc((IPlayable)source, enemy, SpellDamageRules.Amount((IPlayable)source, 1), false);
                    })) } }));

            // Crystal Gem: On your first two turns, you have 1 extra Mana Crystal (a temporary one, as The Coin's). The player
            // enchantment counts the turns it has given one in its script data.
            Register(register, "PVPDR_SCH_Passive14", card => Passive(card, s => PlayerEnchant(s, "PVPDR_SCH_Passive14e1")));
            Register(register, "PVPDR_SCH_Passive14e1", card => PlayerEnchantment(card, new Power {
                Trigger = new Trigger(TriggerType.TURN_START) { TriggerSource = TriggerSource.FRIENDLY,
                    SingleTask = new CustomTask((game, controller, source, target, stack) => {
                        var gem = (Enchantment)source;
                        if (gem[GameTag.TAG_SCRIPT_DATA_NUM_1] >= 2) return;
                        gem[GameTag.TAG_SCRIPT_DATA_NUM_1] += 1;
                        controller.TemporaryMana += 1;
                    }) } }));

            // Shadowcasting 101: After you play your first minion each turn, add a 1/1 copy of it to your hand. It costs (1).
            Register(register, "PVPDR_AV_Passive04", card => Passive(card, s => PlayerEnchant(s, "PVPDR_AV_Passive04e1")));
            Register(register, "PVPDR_AV_Passive04e1", card => PlayerEnchantment(card, new Power {
                Trigger = FirstEachTurn(TriggerType.AFTER_PLAY_MINION, c => c.Type == CardType.MINION,
                    new CustomTask((game, controller, source, target, stack) => {
                        if (controller.HandZone.IsFull || target == null) return;
                        var copy = Entity.FromCard(controller, target.Card);
                        Generic.AddHandPhase.Invoke(controller, copy);
                        Generic.AddEnchantmentBlock(game, Cards.FromId("PVPDR_AV_Passive04e2"), (IPlayable)source, copy);
                    })) }));
            Register(register, "PVPDR_AV_Passive04e2", card => Enchantment(card, Effects.SetAttack(1), Effects.SetMaxHealth(1), Effects.SetCost(1)));

            // Bronze Signet: Whenever you draw a minion, add a copy of it to your hand.
            Register(register, "PVPDR_AV_Passive23", card => Passive(card, s => PlayerEnchant(s, "PVPDR_AV_Passive23e1")));
            Register(register, "PVPDR_AV_Passive23e1", card => PlayerEnchantment(card, new Power {
                Trigger = new Trigger(TriggerType.DRAW) { TriggerSource = TriggerSource.FRIENDLY, Condition = SelfCondition.IsMinion,
                    SingleTask = new CustomTask((game, controller, source, target, stack) => {
                        if (target == null || controller.HandZone.IsFull) return;
                        Generic.AddHandPhase.Invoke(controller, Entity.FromCard(controller, target.Card));
                    }) } }));

            // Ring of Refreshment: After you cast a spell, refresh your Hero Power.
            Register(register, "PVPDR_AV_Passive30", card => Passive(card, s => PlayerEnchant(s, "PVPDR_AV_Passive30e1")));
            Register(register, "PVPDR_AV_Passive30e1", card => PlayerEnchantment(card, new Power {
                Trigger = new Trigger(TriggerType.AFTER_CAST) { TriggerSource = TriggerSource.FRIENDLY,
                    SingleTask = new CustomTask((game, controller, source, target, stack) => {
                        var power = controller.Hero?.HeroPower;
                        if (power != null && !power.IsPassiveHeroPower) power.IsExhausted = false;
                    }) } }));

            // Greedy Gains: Your minions have +2/+2 but cost (2) more (up to 10). The stats aura is the player enchantment's; the
            // hand's cost aura stays on the set-aside treasure (as Battle Totem keeps its aura). A 9-cost minion keeps its cost:
            // one enchantment adds a fixed (2), and only minions costing (8) or less take it.
            Register(register, "PVPDR_SW_Passive_03", card => {
                Passive(card, s => { s.Card.Power.Aura.Activate(s); PlayerEnchant(s, "PVPDR_SW_Passive_03e1"); });
                card.Power.Aura = new Aura(AuraType.HAND, "PVPDR_SW_Passive_03e3") { Condition = new SelfCondition(p => p is Minion && p.Card.Cost <= 8) };
            });
            Register(register, "PVPDR_SW_Passive_03e1", card => PlayerEnchantment(card, new Power { Aura = MinionsAnywhere("PVPDR_SW_Passive_03e2") }));
            Register(register, "PVPDR_SW_Passive_03e2", card => Enchantment(card, Effects.AttackHealth_N(2)));
            Register(register, "PVPDR_SW_Passive_03e3", card => Enchantment(card, Effects.AddCost(2)));

            // Meek Mastery: Your Neutral minions have +1/+1 and cost (1) less, but not less than (2). Split as Greedy Gains.
            Register(register, "PVPDR_SW_Passive_04", card => {
                Passive(card, s => { s.Card.Power.Aura.Activate(s); PlayerEnchant(s, "PVPDR_SW_Passive_04e1"); });
                card.Power.Aura = FlooredDiscount.Hand(1, 2, p => p is Minion && p.Card.Class == CardClass.NEUTRAL, fullMark: "PVPDR_SW_Passive_04e3");
            });
            Register(register, "PVPDR_SW_Passive_04e1", card => PlayerEnchantment(card, new Power {
                Aura = MinionsAnywhere("PVPDR_SW_Passive_04e2", p => p.Card.Class == CardClass.NEUTRAL) }));
            Register(register, "PVPDR_SW_Passive_04e2", card => Enchantment(card, Effects.AttackHealth_N(1)));
            Register(register, "PVPDR_SW_Passive_04e3", card => Enchantment(card, Effects.ReduceCost(1)));

            // Special Delivery: After you play your first Rush minion in a turn, summon a copy with 1 Health.
            Register(register, "PVPDR_BAR_Passive11", card => Passive(card, s => PlayerEnchant(s, "PVPDR_BAR_Passive11e1")));
            Register(register, "PVPDR_BAR_Passive11e1", card => PlayerEnchantment(card, new Power {
                // Rush given in play counts too (Rocket Backpacks, General Husam's Hero Power): asked of the minion once it is in play,
                // so on the listener (a Condition is checked before the minion leaves the hand).
                Trigger = new Trigger(TriggerType.AFTER_PLAY_MINION) { TriggerSource = TriggerSource.FRIENDLY,
                    OwnerCondition = new SelfCondition(holder => holder[GameTag.TAG_SCRIPT_DATA_NUM_2] != holder.Game.Turn
                        && holder.Game.CurrentEventData?.EventSource is Minion m && (m.IsRush || m.Card[GameTag.RUSH] == 1)),
                    SingleTask = ComplexTask.Create(
                        new CustomTask((game, controller, source, target, stack) => ((IPlayable)source)[GameTag.TAG_SCRIPT_DATA_NUM_2] = game.Turn),
                        new SummonCopyTask(EntityType.TARGET, with: "PVPDR_BAR_Passive11e2")) } }));
            Register(register, "PVPDR_BAR_Passive11e2", card => Enchantment(card, Effects.SetMaxHealth(1)));

            // Hold the Line: Your Taunt minions have +3 Attack during your opponent's turn.
            Register(register, "PVPDR_BAR_Passive06", card => Passive(card, s => PlayerEnchant(s, "PVPDR_BAR_Passive06e1")));
            Register(register, "PVPDR_BAR_Passive06e1", card => PlayerEnchantment(card, new Power {
                Aura = new Aura(AuraType.BOARD, Effects.Attack_N(3)) { Restless = true,
                    Condition = new SelfCondition(p => p is Minion m && m.HasTaunt && p.Game.CurrentPlayer != p.Controller) } }));

            // Ring of Haste: Every third minion you play each turn costs (1).
            Register(register, "PVPDR_REV_Passive2", card => Passive(card, s => PlayerEnchant(s, "PVPDR_REV_Passive2e")));
            Register(register, "PVPDR_REV_Passive2e", card => PlayerEnchantment(card, new Power {
                Aura = new Aura(AuraType.HAND, Effects.SetCost(1)) { Restless = true,
                    Condition = new SelfCondition(p => p is Minion && p.Controller.CardsPlayedThisTurn.Count(c => c.Type == CardType.MINION) % 3 == 2) } }));

            // Cannibalism: Whenever a friendly minion dies, give adjacent minions +1 Attack (its neighbours when it died). The
            // engine keeps a dead minion's place only when asked (DeathContextRules.PositionAnchor, as Vaultkeeper's); the
            // treasure asks for every minion of its player's, on the player.
            Register(register, "PVPDR_SCH_Passive19", card => Passive(card, s => {
                s.Controller[DeathContextRules.PositionAnchor] = 1;
                PlayerEnchant(s, "PVPDR_SCH_Passive19e");
            }));
            Register(register, "PVPDR_SCH_Passive19e", card => PlayerEnchantment(card, new Power {
                Trigger = new Trigger(TriggerType.DEATH) { TriggerSource = TriggerSource.FRIENDLY, Condition = SelfCondition.IsMinion,
                    SingleTask = new CustomTask((game, controller, source, target, stack) => {
                        if (!(target is Minion dead)) return;
                        var neighbours = dead.Zone == dead.Controller.BoardZone
                            ? dead.GetAdjacentMinions().Where(n => !n.ToBeDestroyed)
                            : DeathContextRules.DeathNeighbours(dead);
                        var buff = Cards.FromId("PVPDR_SCH_Passive19e2");
                        foreach (var n in neighbours.ToList()) Generic.AddEnchantmentBlock(game, buff, (IPlayable)source, n);
                    }) } }));
            Register(register, "PVPDR_SCH_Passive19e2", card => Enchantment(card, Effects.Attack_N(1)));

            // Cookie's Ladle: After you play your first Murloc each turn, draw a Murloc.
            Register(register, "PVPDR_TSC_Passive5", card => Passive(card, s => PlayerEnchant(s, "PVPDR_TSC_Passive5e1")));
            Register(register, "PVPDR_TSC_Passive5e1", card => PlayerEnchantment(card, new Power {
                Trigger = FirstEachTurn(TriggerType.AFTER_PLAY_MINION, c => c.Type == CardType.MINION && c.IsRace(Race.MURLOC),
                    new CustomTask((game, controller, source, target, stack) => {
                        var murlocs = controller.DeckZone.Where(p => p.Card.Type == CardType.MINION && p.Card.IsRace(Race.MURLOC)).ToList();
                        if (murlocs.Count > 0) Generic.Draw(controller, murlocs[DungeonRunCards.Pick(game, murlocs.Count)]);
                    })) }));
            ApplySecondBatch(register);
        }

        // A friendly trigger for the first card of a kind played this turn (the played card is already counted).
        private static Trigger FirstEachTurn(TriggerType type, Func<Card, bool> kind, ISimpleTask task) => new Trigger(type) {
            TriggerSource = TriggerSource.FRIENDLY,
            Condition = new SelfCondition(p => kind(p.Card) && p.Controller.CardsPlayedThisTurn.Count(kind) == 1),
            SingleTask = task };
    }
}
