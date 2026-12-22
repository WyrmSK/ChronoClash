using System;
using System.Linq;
using SabberStoneCore.Enums;
using SabberStoneCore.Model;
using SabberStoneCore.Model.Entities;

namespace SabberStoneCore.Actions
{
    public static class CombatRules
    {
        public const GameTag BonusRace = (GameTag)31360;
        public const GameTag BonusAmount = (GameTag)31361;
        public const GameTag DoubleRace = (GameTag)31362;
        public const GameTag OwnerTurnOnly = (GameTag)31364;
        public const GameTag IgnoreTauntAura = (GameTag)31365;
        public const GameTag Cleave = (GameTag)31366;
        public const GameTag ReplaceHeroDamage = (GameTag)31367;
        internal const GameTag DeathPasses = (GameTag)31368;
        internal const GameTag PreparationDepth = (GameTag)31369;
        internal const GameTag PreventHeroDamage = (GameTag)31371;
        // 31370-31372 are upstream's (HalveHeroDamage, PreventHeroDamage); kept free here.
        internal const GameTag AttackEntryDepth = (GameTag)31373;
        // Unnamed client tag. The card data puts it on Fyrakk the Blazing, Captain Crowley, Tortolla, The Great Dracorex, Razidir and
        // some spells and locations; its meaning is unknown and it is not fire immunity, so no rule reads it. Silence still clears it.
        public const GameTag Tag4128 = (GameTag)4128;
        public static bool IsInternalTag(GameTag tag) => (int)tag >= 31360 && (int)tag <= 31373;

        private static bool Active(Minion minion) => !minion.IsSilenced && !minion.Untouchable;
        public static bool IgnoresTaunt(ICharacter source) => IgnoresTaunt(source.Controller);
        public static bool IgnoresTaunt(Controller controller) => controller.BoardZone
            .Any(m => Active(m) && m[IgnoreTauntAura] > 0);

        // The client draws an enemy Taunt minion translucent when the opposing player entity carries IGNORE_TAUNT, so the
        // player tag mirrors IgnoresTaunt. Every aura update, so it flips in the block where the source enters or leaves.
        internal static void RefreshIgnoreTaunt(Game game)
        {
            foreach (var controller in new[] { game.Player1, game.Player2 })
            {
                int wanted = IgnoresTaunt(controller) ? 1 : 0;
                if (controller[GameTag.IGNORE_TAUNT] != wanted) controller[GameTag.IGNORE_TAUNT] = wanted;
            }
        }

        // A hero's weapon with Mega-Windfury (Dungeon Run's Vorpal Dagger) counts like its Windfury does.
        public static int AttackLimit(ICharacter source) => source[GameTag.MEGA_WINDFURY] > 0
            || source is Hero { Weapon: not null } hero && hero.Weapon[GameTag.MEGA_WINDFURY] > 0 ? 4 : source.HasWindfury ? 2 : 1;

        // Fyrakk the Blazing: "Immune to Fire spells." It is his text, not a tag, so silence switches it off.
        public static bool PreventsFire(CardType sourceType, int school, ICharacter target) =>
            sourceType == CardType.SPELL && school == 2
            && target is Minion minion && minion.Card.AssetId == CardSets.Client.Sets.FyrakkTheBlazing.DbfId && !minion.IsSilenced;

        internal static int Outgoing(IPlayable source, int damage)
        {
            if (damage <= 0) return damage;
            long addition = source[GameTag.OUTGOING_DAMAGE_ADJUSTMENT];
            long multiplier = Math.Max(1, source[GameTag.OUTGOING_DAMAGE_MULTIPLIER]);
            foreach (var provider in source.Controller.BoardZone)
            {
                if (!Active(provider) || provider[OwnerTurnOnly] > 0 && source.Game.CurrentPlayer != source.Controller) continue;
                if (provider[BonusRace] > 0 && source.Card.IsRace((Race)provider[BonusRace])) addition += provider[BonusAmount];
                if (provider[DoubleRace] > 0 && source.Card.IsRace((Race)provider[DoubleRace])) multiplier = Math.Min(int.MaxValue, multiplier * 2);
            }
            return (int)Math.Min(int.MaxValue, Math.Min(int.MaxValue, Math.Max(0L, damage + addition)) * multiplier);
        }

        // Blur prevents the whole hit, including Armor, without granting Immune.
        internal static bool PreventsHeroDamage(Hero hero) =>
            hero?.AppliedEnchantments?.Any(e => e.Card[PreventHeroDamage] != 0) == true;

        // The prevention rides on the enchantment actor itself (no Enchant effects), so headless games must keep it.
        internal static bool RetainActor(Card card) => card[PreventHeroDamage] != 0;

        // Bolf redirects the remaining hit in PREDAMAGE. Leave its amount intact, regardless of the minions' play order.
        // Otherwise Animated Armor caps the whole hit, including the portion absorbed by Armor.
        internal static int CapHeroDamage(Hero target, int damage)
        {
            if (target == null || damage <= 1) return damage;
            if (RemixCardRules.HalvesHeroDamage(target)) damage = (damage + 1) / 2;
            var board = target.Controller.BoardZone;
            // The Steel Sentinel's Platemail Armor (LOEA14_2) caps its hero the same way.
            return (board.AnyInteractable(m => m.Card.Id == "LOE_119" && !m.IsSilenced && !m.IsDead)
                    || CardSets.Client.Adventures.Classic.ExplorersBosses.HasPlatemail(target))
                && !board.AnyInteractable(m => m.Card.Id == "AT_124" && m.ActivatedTrigger?.IsActive == true) ? 1 : damage;
        }

        // The Steel Sentinel as Rafaam's boss minion (LOEA16_27): it can only take 1 damage at a time.
        internal static int CapMinionDamage(Minion target, int damage)
        {
            if (target == null || damage <= 0) return damage;
            damage = Doubled(target, damage);
            if (damage <= 1) return damage;
            if (!target.IsSilenced && target.Card.IsSameCardAs(Cards.FromId(CardSets.Client.Adventures.Classic.ExplorersBosses.SteelSentinel))) return 1;
            if (!target.IsSilenced && target.Card.IsSameCardAs(Cards.FromAssetId(106381))) return 1; // VAC_527
            if (!target.IsSilenced && target.Card.IsSameCardAs(Cards.FromAssetId(61973))) return 1; // YOP_035
            // Amitus, the Peacekeeper (TTN_858): its controller's minions can't take more than 2 damage at a time.
            return damage > 2 && target.Controller.BoardZone.Any(m => !m.IsSilenced && m.Card.IsSameCardAs(Cards.FromAssetId(98061))) ? 2 : damage;
        }

        // Minions that take double damage because of the other side: any enemy minion during the turn of Sinister
        // Gusto's holder (RLK_952), an undamaged one while the Gravity-like GDB_472 is out.
        private static int Doubled(Minion target, int damage)
        {
            var enemy = target.Controller.Opponent;
            if (target.Game.CurrentPlayer == enemy && enemy.BoardZone.AnyInteractable(m => !m.IsSilenced
                    && m.Card.IsSameCardAs(Cards.FromAssetId(85621)))) damage *= 2;
            if (target.Damage == 0 && enemy.BoardZone.AnyInteractable(m => !m.IsSilenced
                    && m.Card.IsSameCardAs(Cards.FromAssetId(111925)))) damage *= 2;
            return damage;
        }

        // Terestian Illhoof's Dark Pact (KARA_09_04): only Icky Imps damage his hero. Fatigue (the hero as its own source)
        // still does, so a fight whose Imps are all gone still ends. Deathbringer Saurfang's Blood Rune (ICCA09_001p): only
        // weapons damage his hero (FrozenThroneBosses.BloodRuneBlocks).
        internal static bool PreventsHeroDamage(Hero target, IPlayable source) =>
            target != null && source != target && CardSets.Client.Adventures.Classic.KarazhanBosses.HasDarkPact(target)
            && !CardSets.Client.Adventures.Classic.KarazhanBosses.IsIckyImp(source)
            || CardSets.Client.Adventures.Classic.FrozenThroneBosses.BloodRuneBlocks(target, source);

        // YOP_012 on either board keeps the Deathrattles of dying minions from triggering.
        internal static bool DeathrattlesStopped(Game game) => new[] { game.Player1, game.Player2 }.Any(side =>
            side.BoardZone.AnyInteractable(m => !m.IsSilenced && !m.ToBeDestroyed
                && m.Card.IsSameCardAs(Cards.FromAssetId(61950))));

        // A hero with Taunt (the Curator's Gallery Protection, KARA_07_02) is an attack target like a Taunt minion.
        internal static bool HeroHasTaunt(Hero hero) => CardSets.Client.Adventures.Classic.KarazhanBosses.HasGalleryProtection(hero);

        internal static bool ReplaceDamage(Hero target, int damage)
        {
            var weapon = target?.Weapon;
            if (damage <= 0 || weapon == null || weapon.Durability <= 0 || weapon[GameTag.SILENCED] != 0
                || weapon[ReplaceHeroDamage] == 0) return false;
            weapon.Damage++;
            return true;
        }

        // remix 8.39: the damage an attack would deal its defender as the board shows it, for the skull the client draws on a
        // hovered attack target (the plugin's skull preview). It counts what the client cannot see: the board's damage modifiers
        // (Outgoing: Goldrinn's doubling, a race bonus), the damage caps and Dark Pact, and the engine's own Immune and Divine
        // Shield. A Secret or a trigger that could still change the attack stays hidden, as on retail.
        public static int PreviewAttackDamage(ICharacter attacker, ICharacter defender)
        {
            if (attacker == null || defender == null) return 0;
            int damage = Outgoing(attacker, attacker.AttackDamage);
            if (damage <= 0 || defender.IsImmune || defender is Character { HasDivineShield: true } || defender is Minion { Untouchable: true }
                || PreventsHeroDamage(defender as Hero, attacker)) return 0;
            damage = CapHeroDamage(defender as Hero, damage);
            return CapMinionDamage(defender as Minion, damage);
        }

        // The damage that kills the character: its Health, and a hero's Armor on top.
        public static int PreviewLethalDamage(ICharacter character) => character.Health + (character is Hero hero ? hero.Armor : 0);

        internal static Minion[] CleaveTargets(ICharacter source, ICharacter target)
        {
            bool cleaves = source[Cleave] != 0 || source is Hero hero && (hero.Weapon != null && hero.Weapon[Cleave] != 0
                || hero.Controller[Cleave] != 0);   // Twin Glaives (RemixRelicsDhDk)
            if (!(target is Minion defender) || !cleaves || source[GameTag.SILENCED] > 0)
                return Array.Empty<Minion>();
            return defender.GetAdjacentMinions();
        }
    }
}
