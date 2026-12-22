using System.Linq;
using SabberStoneCore.Enums;
using SabberStoneCore.Identity;
using SabberStoneCore.Model;
using SabberStoneCore.Model.Entities;
namespace SabberStoneCore.Actions
{
    public static class SpellDamageRules
    {
        public static bool PreventsHealing(ICharacter target) => target is Hero
            && (target.Controller.Opponent.AppliedEnchantments?.Any(e => e.Card.Id == "TLC_250e") ?? false);

        // Extra damage a minion adds to its controller's Fire spells (given by GDB_304).
        public const GameTag FireSpellPower = (GameTag)33337;

        public static int Bonus(IPlayable source)
        {
            if (!(source is Spell spell)) return source.Controller.CurrentSpellPower;
            var board = source.Controller.BoardZone;
            int power = DamageArithmetic.Add(source.Controller.CurrentSpellPower, source[GameTag.SPELLPOWER]);
            if (source.Card[GameTag.SPELL_SCHOOL] == 2)
                foreach (var minion in board.Interactable)
                {
                    if (minion.IsSilenced) continue;
                    power = DamageArithmetic.Add(power, minion[FireSpellPower]);
                    if (minion.Card.IsSameCardAs(Cards.FromAssetId(72423))) power = DamageArithmetic.Add(power, 2); // TSC_635
                }
            // BAR_048: Nature Spell Damage +3.
            if (source.Card[GameTag.SPELL_SCHOOL] == 4)
                foreach (var minion in board.Interactable)
                    if (!minion.IsSilenced && minion.Card.IsSameCardAs(Cards.FromAssetId(63074)))
                        power = DamageArithmetic.Add(power, 3);
            // TOY_807: spells get twice the bonus.
            if (board.AnyInteractable(m => !m.IsSilenced && m.Card.IsSameCardAs(Cards.FromAssetId(104619))))
                power = DamageArithmetic.Double(power, 1);
            return DamageArithmetic.Double(power, spell.ReceveivesDoubleSpellDamage ? 1 : 0);
        }
        public static int Amount(IPlayable source, int amount) => DamageArithmetic.Double(DamageArithmetic.Add(amount, Bonus(source)),
            source.Controller.ControllerAuraEffects[GameTag.SPELLPOWER_DOUBLE]);
    }
}
