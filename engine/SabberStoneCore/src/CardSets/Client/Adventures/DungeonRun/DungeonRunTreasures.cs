using System;
using System.Collections.Generic;
using System.Linq;
using SabberStoneCore.Actions;
using SabberStoneCore.Auras;
using SabberStoneCore.Conditions;
using SabberStoneCore.Enchants;
using SabberStoneCore.Enums;
using SabberStoneCore.Identity;
using SabberStoneCore.Model;
using SabberStoneCore.Model.Entities;
using SabberStoneCore.Tasks.SimpleTasks;
using SabberStoneCore.Triggers;

namespace SabberStoneCore.CardSets.Client.Adventures.DungeonRun
{
    // Dungeon Run's passive treasures (https://hearthstone.wiki.gg/wiki/Dungeon_Run): a run's loadout, set aside at the start
    // of each fight and resolved as Start of Game after the mulligans (GameConfig.PlayerNLoadout). "These are applied at the
    // start of the match, meaning some buffs that affect cards will not affect cards added to your hand or deck later". The
    // remix's cost treasures go further (remix 8.17, TreasureCostRules): they enchant the cards present then and every matching
    // card that reaches the hand later. The board-wide ones (Captured Flag, Cloak of Invisibility) are the
    // client's player enchantments (an aura, a summon trigger); Battle Totem and Totem of the Dead, which have no enchantment card, keep
    // their aura on the set-aside treasure itself.
    internal static class DungeonRunTreasures
    {
        private const string PlayerEnchantFlag = "LOOTA_828e2", PlayerEnchantCloak = "LOOTA_832e2";

        internal static void Apply(Action<int, string, Action<Card>> register)
        {
            // Battle Totem: Your Battlecries trigger twice. Totem of the Dead: Your Deathrattles trigger twice.
            register(47300, "LOOTA_846", card => OwnAura(card, GameTag.EXTRA_BATTLECRIES_BASE));
            register(47299, "LOOTA_845", card => OwnAura(card, GameTag.EXTRA_DEATHRATTLES_BASE));

            // Captured Flag: Your minions have +1/+1 (the player enchantment's aura, in the hand too: MinionsAnywhere).
            register(46439, "LOOTA_828", card => Passive(card, s => PlayerEnchant(s, PlayerEnchantFlag)));
            register(47622, PlayerEnchantFlag, card => {
                card.Power = new Power { Aura = MinionsAnywhere("LOOTA_828e") };
                DungeonRunCards.Plain(card);
            });
            register(46438, "LOOTA_828e", card => Enchantment(card, Effects.AttackHealth_N(1)));

            // Cloak of Invisibility: Your minions have permanent Stealth (minions only: its spells were fixed in patch 11.0).
            register(47020, "LOOTA_832", card => Passive(card, s => PlayerEnchant(s, PlayerEnchantCloak)));
            // The player enchantment is a continuous friendly-board Stealth aura, like Captured Flag's shape: minions that
            // arrive later (a transform's result) are covered too, and a minion stolen to the other board loses the Stealth
            // with the board it left (#552).
            register(47623, PlayerEnchantCloak, card => {
                card.Power = new Power { Aura = new Aura(AuraType.BOARD, Effects.StealthAuraEff) };
                PermanentStealthRules.Mark(card);
                DungeonRunCards.Plain(card);
            });
            register(47019, "LOOTA_832e", card => Enchantment(card, Effects.StealthEff));

            // Crystal Gem: Start with an extra Mana Crystal (an empty one; the first turn fills it with the turn's own).
            register(46407, "LOOTA_801", card => Passive(card, s => Generic.ChangeManaCrystal(s.Controller, 1, true)));

            // Glyph of Warding: Enemy minions cost (1) more (the opponent's minions in hand and deck at the start).
            register(46925, "LOOTA_831", card => Passive(card, s => TreasureCostRules.Start(s, s.Controller.Opponent)));
            register(46926, "LOOTA_831e", card => Enchantment(card, Effects.AddCost(1)));

            // Grommash's Armguards: Your weapons cost (1).
            register(46923, "LOOTA_818", card => Passive(card, s => TreasureCostRules.Start(s, s.Controller)));
            register(46924, "LOOTA_818e", card => Enchantment(card, Effects.SetCost(1)));

            // Justicar's Ring: Your Hero Power is upgraded and costs (1) less (Genn's Worgen shape: the class power upgrades, then
            // the current power costs (1) less). remix 9.22 (the user: "debería ser cost 1 less y listo"): it was set to (1), or to
            // (0) for a power with no upgrade (most of the run's alternative powers), which made a (1)-cost power free.
            register(46408, "LOOTA_802", card => Passive(card, JusticarsRing));
            register(47443, "LOOTA_802e", card => {
                card.Power = new Power { Enchant = new Enchant(Effects.ReduceCost(1)) };
                DungeonRunCards.Plain(card);
            });

            // Khadgar's Scrying Orb: Your spells cost (1) less.
            register(46428, "LOOTA_824", card => Passive(card, s => TreasureCostRules.Start(s, s.Controller)));
            register(46427, "LOOTA_824e", card => Enchantment(card, Effects.AddCost(-1)));

            // Mysterious Tome: At the start of the game, play 3 random Secrets (distinct ones, of any class).
            register(47021, "LOOTA_833", card => Passive(card, MysteriousTome));

            // Potion of Vitality: Double your starting Health (maximum Health too).
            register(46405, "LOOTA_800", card => Passive(card, s => s.Controller.Hero.BaseHealth *= 2));

            // Robe of the Magi: Spell Damage +3 (the player's own Spell Damage).
            register(46430, "LOOTA_825", card => Passive(card, s => PlayerEnchant(s, "LOOTA_825e")));
            register(46429, "LOOTA_825e", card => Enchantment(card, new Effect(GameTag.SPELLPOWER, EffectOperator.ADD, 3)));

            // Scepter of Summoning: Your minions that cost (5) or more cost (5).
            register(46410, "LOOTA_803", card => Passive(card, s => TreasureCostRules.Start(s, s.Controller)));
            register(46409, "LOOTA_803e", card => Enchantment(card, Effects.SetCost(5)));

            // Small Backpacks: At the start of the game, draw 2 cards.
            register(46411, "LOOTA_804", card => Passive(card, s => { Generic.Draw(s.Controller); Generic.Draw(s.Controller); }));
        }

        // A passive treasure: no card effect of its own, a Start of Game effect from the loadout.
        /// <summary>remix 9.2 (the user: "it should give my minions in hand the Health, it is confusing otherwise"): the aura of a relic
        /// that gives your minions a fixed bonus, in the hand and in play. A minion that moves from one to the other leaves the aura
        /// and takes it again, so it has the bonus once. Not for a bonus that depends on the moment (Hold the Line).</summary>
        internal static Aura MinionsAnywhere(string enchantment, Func<IPlayable, bool> which = null) =>
            new Aura(AuraType.HAND_AND_BOARD, enchantment) { Condition = new SelfCondition(p => p is Minion && (which == null || which(p))) };

        internal static void Passive(Card card, Action<IPlayable> effect)
        {
            card.Power = new Power();
            StartOfGameRules.Declare(card, effect);
            DungeonRunCards.Plain(card);
        }

        private static void OwnAura(Card card, GameTag tag)
        {
            Passive(card, s => s.Card.Power.Aura.Activate(s));
            card.Power.Aura = new Aura(AuraType.CONTROLLER, new Effect(tag, EffectOperator.SET, 1));
        }

        internal static void PlayerEnchant(IPlayable source, string id) =>
            Generic.AddEnchantmentBlock(source.Game, Cards.FromId(id), source, source.Controller);

        // The powers the client's data gives no upgrade for (tag 1086) but that have an upgraded printing in the facts file
        // map like Justicar Trueheart's. HERO_01bp carries tag 1086 in today's facts; its entry stays for older data.
        // No adventure, Death Knight or Monster Hunt power in the run's pool (remix/heropowers/heropowers.json) has an
        // upgraded printing, and the AT_132 powers are already the upgrade: those cost (0) instead.
        internal static readonly IReadOnlyDictionary<string, string> Upgrades = new Dictionary<string, string> {
            { "HERO_01bp", "AT_132_WARRIOR" }, { "HERO_08bp", "AT_132_MAGE" }
        };

        // The power the ring turns this one into, or null when there is none.
        internal static Card RingUpgrade(Card power)
        {
            int upgradeDbf = power[(GameTag)1086];
            if (upgradeDbf != 0 && Cards.FromAssetId(upgradeDbf) is Card byTag) return byTag;
            return Upgrades.TryGetValue(power.Id, out string id) ? Cards.FromId(id) : null;
        }

        private static void JusticarsRing(IPlayable source)
        {
            var c = source.Controller;
            Card upgraded = RingUpgrade(c.Hero.HeroPower.Card);
            if (upgraded != null)
            {
                new ReplaceHeroPower(upgraded).Process(c.Game, c, source, null);
                BasicHeroPowerRules.ActivateGiven(c, c.Hero.HeroPower);
            }
            Generic.AddEnchantmentBlock(c.Game, Cards.FromId("LOOTA_802e"), source, c.Hero.HeroPower);
        }

        internal static bool IsTomeSecret(Card card) =>
            card.IsSecret && card.Collectible && card.Implemented && !card.ExcludeFromLegacyRandomPools
            && OfflinePoolPolicy.Load().AllowsCard(card);

        private static void MysteriousTome(IPlayable source)
        {
            var c = source.Controller; var game = c.Game;
            // One entry per card: a Secret and its reprint are one card (the first printing by id stands for both).
            var pool = Cards.All.Where(IsTomeSecret)
                .GroupBy(card => card, CardIdentity.Comparer).Select(group => group.Select(card => card.Id).OrderBy(id => id, StringComparer.Ordinal).First())
                .OrderBy(id => id, StringComparer.Ordinal).ToList();
            for (int i = 0; i < 3 && pool.Count > 0 && !c.SecretZone.IsFull; i++)
            {
                var candidates = pool.Where(id => c.SecretZone.All(s => !s.Card.IsSameCardAs(Cards.FromId(id)))).ToList();
                if (candidates.Count == 0) break;
                string pick = candidates[DungeonRunCards.Pick(game, candidates.Count)];
                var secret = (Spell)Entity.FromCard(c, Cards.FromId(pick));
                secret.Power.Trigger?.Activate(secret);
                c.SecretZone.Add(secret);
            }
        }

        internal static void Enchantment(Card card, params IEffect[] effects)
        {
            card.Power = new Power { Enchant = new Enchant(effects) };
            DungeonRunCards.Plain(card);
        }
    }
}
