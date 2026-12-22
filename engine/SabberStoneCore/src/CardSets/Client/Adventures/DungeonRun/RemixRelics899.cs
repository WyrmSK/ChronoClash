using System;
using System.Collections.Generic;
using SabberStoneCore.Actions;
using SabberStoneCore.Conditions;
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
    // remix 8.99 (the user: the Mage relics covered two archetypes only, Fire and Arcane): one for Secrets, one for Freeze and one for
    // big spells, beside one of Fire, one of Arcane and the Elementals' (shared with Shaman). The faces are Duels' passive treasures
    // Mysterious Tome, Freeze Solid and Manastorm, which no run plays. The first ones, Dalaran Heist's Mage buckets, have no art in the
    // client (remix 9.00); a saved run takes the new ones as it loads (LocalProfileRuns), and they still play.
    internal static partial class RemixTreasures
    {
        internal const string TradeSecrets = "PVPDR_SCH_Passive06", Coldsnap = "PVPDR_BAR_Passive20", GoBig = "PVPDR_SCH_Passive28";
        private const string SecretsEnchant = "DALA_BOSS_24e", ColdsnapEnchant = "DALA_BOSS_70e", BigEnchant = "DALA_BOSS_58e2";

        public static readonly IReadOnlyList<string> RelicIds899 = new[] { TradeSecrets, Coldsnap, GoBig };

        internal const int ColdsnapDamage = 2, BigSpellCost = 5, BigSpellMana = 3;

        private static void ApplyRelics899(Action<int, string, Action<Card>> register)
        {
            // #164 Trade Secrets: After you play a Secret, put another random Secret into play, of any class (remix 9.00, the user;
            // one that is not up; put, not cast, so it brings no other).
            Relic(register, RemixCodeCards.AssetId(TradeSecrets), TradeSecrets, 53758, SecretsEnchant, new Trigger(TriggerType.AFTER_PLAY_CARD) {
                TriggerSource = TriggerSource.FRIENDLY, Condition = new SelfCondition(p => p.Card.IsSecret),
                SingleTask = SpecificTask.PutRandomSecret() });

            // #165 Coldsnap: Whenever an enemy is Frozen, deal 2 damage to it.
            Relic(register, RemixCodeCards.AssetId(Coldsnap), Coldsnap, 54499, ColdsnapEnchant, new Trigger(TriggerType.FROZEN) {
                TriggerSource = TriggerSource.ENEMY, SingleTask = new CustomTask((game, controller, source, target, stack) => {
                    if (target is ICharacter frozen && frozen.Controller != controller && !frozen.ToBeDestroyed
                        && (frozen is Hero || frozen is Minion minion && minion.Zone == minion.Controller.BoardZone && !minion.Untouchable))
                        Generic.DamageCharFunc((IPlayable)source, frozen, ColdsnapDamage, false);
                }) });

            // #166 Go Big: The first spell you cast each turn that costs (5) or more refreshes 3 Mana Crystals (the Cost paid).
            Relic(register, RemixCodeCards.AssetId(GoBig), GoBig, 54500, BigEnchant, new Trigger(TriggerType.AFTER_CAST) {
                TriggerSource = TriggerSource.FRIENDLY,
                Condition = new SelfCondition(p => p is Spell && p[GameTag.TAG_LAST_KNOWN_COST_IN_HAND] >= BigSpellCost
                    && Actor(p.Controller, BigEnchant) is IPlayable actor && Left(actor, 1)),
                SingleTask = new CustomTask((game, controller, source, target, stack) => {
                    if (Spend((IPlayable)source, 1)) controller.UsedMana = Math.Max(0, controller.UsedMana - BigSpellMana);
                }) });

            register(55760, "DALA_Mage_10", card => Passive(card, s => AttachToPlayer(s, SecretsEnchant)));
            register(55752, "DALA_Mage_02", card => Passive(card, s => AttachToPlayer(s, ColdsnapEnchant)));
            register(55755, "DALA_Mage_05", card => Passive(card, s => AttachToPlayer(s, BigEnchant)));
        }
    }
}
