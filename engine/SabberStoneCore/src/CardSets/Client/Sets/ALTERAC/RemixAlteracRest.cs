using System;
using System.Linq;
using SabberStoneCore.Actions;
using SabberStoneCore.Auras;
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
    internal static partial class RemixRest
    {
        private static void Alterac(Remix2019Registrar R)
        {
            R.Card(70225, "AV_125", Cry((game, me, source, target) =>
            {
                if (source is Minion sergeant && RemixIf.ControlTwoOthers(source)) Buff(game, source, sergeant, 2, 2);
            }), RemixKit.GlowsWhen(RemixIf.ControlTwoOthers));
            R.Card(70244, "AV_139", EndOfTurn((game, me, source, target) =>
            {
                var foes = Foes(me);
                if (!(source is Minion eater) || foes.Length == 0) return;
                var meal = Pick(game, foes);
                int attack = meal.AttackDamage, health = meal.Health;
                meal.Destroy();
                Buff(game, source, eater, attack, health);
            }));
            R.Card(70245, "AV_337", Rattle((game, me, source, target) =>
            {
                Summon(game, me, source, Cards.FromId("AV_337t"));
                Summon(game, me, source, Cards.FromId("AV_337t"));
            }));
            R.Card(71226, "ONY_001", Cry((game, me, source, target) =>
            {
                if (!RemixIf.HoldingDragon(source)) return;
                Summon(game, me, source, Cards.FromId("ONY_001t"));
                Summon(game, me, source, Cards.FromId("ONY_001t"));
            }), RemixKit.GlowsWhen(RemixIf.HoldingDragon));
            R.Card(71230, "ONY_007", AfterSpell(c => true, (game, me, source, target) =>
            {
                for (int i = 0; i < 4; i++) HitRandom(game, source, Enemies(me), 1);
            }));
            R.Card(71248, "ONY_022", Cry((game, me, source, target) => Discover(game, me, source,
                Remix2019.Pool(game, source, c => School(c, Holy) && (c.Class == me.HeroClass || c.Class == CardClass.NEUTRAL
                    || c.Class == CardClass.PALADIN)))));
            R.Card(71252, "ONY_026", Cry((game, me, source, target) =>
            {
                if (!RemixIf.HoldingHolyAndShadowSpell(source)) return;
                foreach (var minion in AllMinions(game).Where(m => m != source)) Damage(source, minion, 3);
            }), RemixKit.GlowsWhen(RemixIf.HoldingHolyAndShadowSpell));
            R.Card(71295, "ONY_035", new Power { PowerTask = ComplexTask.Create(Do((game, me, source, target) =>
            {
                var foes = Foes(me);
                if (foes.Length > 0) Pick(game, foes).Destroy();
            }), new RandomTask(1, EntityType.HAND), new DiscardTask(EntityType.STACK)) });
        }
    }
}
