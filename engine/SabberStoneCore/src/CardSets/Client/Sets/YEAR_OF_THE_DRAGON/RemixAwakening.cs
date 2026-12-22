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
using SabberStoneCore.Loader;
using static SabberStoneCore.CardSets.Client.Sets.RemixKit;

namespace SabberStoneCore.CardSets.Client.Sets
{
    // Remix: Galakrond's Awakening, without Invoke. Chaos Gazer (a curse on the opposing hand) is left out.
    internal static class RemixAwakening
    {
        private static bool IsMinion(Card c) => c.Type == CardType.MINION;

        internal static void Apply(Action<int, string, Action<Card>> register)
        {
            var R = new Remix2019Registrar(register);
            // Reno: every minion vanishes; the hero power casts a random spell each turn.
            R.Card(56076, "YOD_009", new Power { PowerTask = Run((game, controller, source, target, stack) =>
            {
                foreach (var minion in AllMinions(game))
                    minion.Controller.SetasideZone.Add(minion.Controller.BoardZone.Remove(minion));
            }) });
            R.Card(56075, "YOD_009h", new Power { Trigger = new Trigger(TriggerType.TURN_START)
            {
                TriggerSource = TriggerSource.FRIENDLY,
                SingleTask = new CastRandomSpellTask(c => c.Type == CardType.SPELL && !c.IsSecret)
            } });
            // Rising Winds and its Twinspell copy.
            R.Card(56057, "YOD_001", new Power(), Twinspell(56141));
            R.Card(56141, "YOD_001ts", new Power());
            R.Card(56060, "YOD_001b", new Power { PowerTask = new DrawTask() });
            R.Card(56084, "YOD_001c", new Power { PowerTask = new SummonTask("YOD_001t", SummonSide.SPELL) });
            R.Keep(56080, "YOD_001t");
            R.Keep(56063, "YOD_003");
            R.Card(56262, "YOD_040", new Power { PowerTask = Run((game, controller, source, target, stack) =>
            {
                if (RemixIf.HoldingBigSpell(source)) controller.Hero.GainArmor((IPlayable)source, 5);
            }) }, RemixKit.GlowsWhen(RemixIf.HoldingBigSpell));
            R.Card(56064, "YOD_004", new Power { Trigger = new Trigger(TriggerType.DEATH)
            {
                TriggerSource = TriggerSource.FRIENDLY,
                Condition = new SelfCondition(p => p is Minion m && m.IsRace(Race.MECHANICAL)),
                SingleTask = Run((game, controller, source, target, stack) =>
                    Remix2019.AddRandomToHand(game, controller, source, c => IsMinion(c) && c.IsRace(Race.MECHANICAL)))
            } });
            foreach (var (dbf, id) in new[] { (56067, "YOD_005"), (56142, "YOD_005ts") })
                R.Card(dbf, id, new Power { PowerTask = new AddEnchantmentTask("YOD_005e", EntityType.TARGET) },
                    card =>
                    {
                        Targets((PlayReq.REQ_TARGET_TO_PLAY, 0), (PlayReq.REQ_MINION_TARGET, 0), (PlayReq.REQ_TARGET_WITH_RACE, 20))(card);
                        if (id == "YOD_005") Twinspell(56142)(card);
                    });
            R.Token(56066, "YOD_005e", new Power { Enchant = new Enchant(Effects.AttackHealth_N(2)) });
            R.Card(56071, "YOD_007", new Power { PowerTask = Run((game, controller, source, target, stack) =>
            {
                if (RemixIf.ElementalLastTurn(source)) Summon(game, controller, source, ((IPlayable)source).Card);
            }) }, RemixKit.GlowsWhen(RemixIf.ElementalLastTurn));
            R.Card(56072, "YOD_008", new Power { Aura = new Aura(AuraType.HERO, new Effect(GameTag.HEROPOWER_DAMAGE, EffectOperator.ADD, 2)) });
            R.Card(56068, "YOD_006", new Power { Trigger = new Trigger(TriggerType.ATTACK)
            {
                TriggerSource = TriggerSource.SELF,
                SingleTask = new TempManaTask(1)
            } });
            R.Card(56116, "YOD_028", new Power { PowerTask = Run((game, controller, source, target, stack) =>
            {
                var found = controller.DeckZone.Where(c => c is Minion && c.Cost == 1).ToArray();
                if (found.Length == 0 || controller.BoardZone.IsFull) return;
                var one = (Minion)controller.DeckZone.Remove(Pick(game, found));
                Generic.SummonBlock.Invoke(game, one, -1, source);
            }) });
            R.Card(56118, "YOD_029", new Power { PowerTask = new SummonTask("YOD_029t", 2) });
            R.Keep(56117, "YOD_029t");
            R.Card(56120, "YOD_030", new Power { PowerTask = Run((game, controller, source, target, stack) =>
            {
                if (RemixIf.ControlQuest(source)) AddToHand(controller, source, Cards.FromId("GAME_005"));
            }) }, RemixKit.GlowsWhen(RemixIf.ControlQuest));
            R.Card(56122, "YOD_032", new Power { Aura = new AdaptiveCostEffect(p => p.Controller.Opponent.Hero.DamageTakenThisTurn) });
            R.Card(56131, "YOD_033", new Power { PowerTask = new AddEnchantmentTask("YOD_033e", EntityType.OP_CONTROLLER) });
            R.Token(56130, "YOD_033e", new Power { Aura = new Aura(AuraType.OP_HAND, Effects.AddCost(5))
            {
                Condition = new SelfCondition(p => p.Card[GameTag.BATTLECRY] > 0),
                RemoveTrigger = (TriggerType.TURN_END, SelfCondition.IsOpTurn)
            } });
            R.Card(56135, "YOD_035", new Power { Trigger = new Trigger(TriggerType.AFTER_PLAY_MINION)
            {
                TriggerSource = TriggerSource.FRIENDLY,
                Condition = new SelfCondition(p => p.Card[GameTag.MARK_OF_EVIL] == 1),
                SingleTask = new AddLackeyTask(1)
            } });
            R.Card(56307, "YOD_038", new Power { PowerTask = Run((game, controller, source, target, stack) =>
            {
                if (RemixIf.PlayedQuest(source)) Summon(game, controller, source, Cards.FromId("YOD_038t"));
            }) }, RemixKit.GlowsWhen(RemixIf.PlayedQuest));
            R.Keep(56349, "YOD_038t");
            foreach (var (dbf, id) in new[] { (56086, "YOD_012"), (56144, "YOD_012ts") })
                R.Card(dbf, id, new Power { PowerTask = Run((game, controller, source, target, stack) =>
                {
                    for (int i = 0; i < 2; i++)
                    {
                        Summon(game, controller, source, Cards.FromId("CS2_101t"),
                            with: born => born.HasTaunt = true);
                    }
                }) }, card => { if (id == "YOD_012") Twinspell(56144)(card); });
            R.Card(56088, "YOD_013", new Power { PowerTask = Run((game, controller, source, target, stack) =>
            {
                if (!RemixIf.HoldingDragon(source)) return;
                DiscoverFromDeck(game, controller, source, c => c is Spell);
            }) }, RemixKit.GlowsWhen(RemixIf.HoldingDragon));
            R.Card(56090, "YOD_015", new Power { PowerTask = Run((game, controller, source, target, stack) =>
                Discover(game, controller, source, Remix2019.Pool(game, source, c => IsMinion(c) && c.Cost == 2),
                    ChoiceAction.SUMMON, Run((g, c, s, chosen, st) => Enchant(g, s, "YOD_015e", chosen)))) });
            R.Token(56314, "YOD_015e", new Power { Enchant = new Enchant(Effects.Health_N(3)) });
            R.Card(56091, "YOD_016", new Power { DeathrattleTask = new DrawTask() });
            R.Card(56093, "YOD_017", new Power { ComboTask = Run((game, controller, source, target, stack) =>
            {
                for (int i = controller.NumCardsPlayedThisTurn; i > 0; i--) Generic.Draw(controller);
            }) });
            R.Card(56094, "YOD_018", new Power { PowerTask = Run((game, controller, source, target, stack) =>
                Discover(game, controller, source, Remix2019.Pool(game, source, c => IsMinion(c) && c[GameTag.BATTLECRY] > 0),
                    ChoiceAction.HAND, Run((g, c, s, chosen, st) => Enchant(g, s, "YOD_018e", chosen)))) });
            R.Token(56095, "YOD_018e", new Power { Enchant = new Enchant(Effects.ReduceCost(2)) });
            R.Card(56098, "YOD_020", new Power { PowerTask = new TransformMinionTask(EntityType.TARGET, 3) },
                Targets((PlayReq.REQ_TARGET_TO_PLAY, 0), (PlayReq.REQ_MINION_TARGET, 0)));
            R.Card(56292, "YOD_041", new Power { PowerTask = new SummonTask("YOD_041t", 3) }, card => card.Overload = 3);
            R.Keep(56291, "YOD_041t");
            R.Card(56294, "YOD_042", new Power { Trigger = new Trigger(TriggerType.AFTER_CAST)
            {
                TriggerSource = TriggerSource.FRIENDLY,
                SingleTask = Run((game, controller, source, target, stack) =>
                {
                    if (!(game.CurrentEventData?.EventSource is Spell spell) || controller.Hero.Weapon != source) return;
                    int cost = CostRules.PlayedCost(spell);
                    var legends = Remix2019.Pool(game, source,
                        c => IsMinion(c) && c.Rarity == Rarity.LEGENDARY && c.Cost == cost);
                    if (legends.Length == 0 || controller.BoardZone.IsFull) return;
                    Summon(game, controller, source, Pick(game, legends));
                    controller.Hero.Weapon.Damage += 1;
                })
            } });
            R.Card(56109, "YOD_025", new Power { PowerTask = Run((game, controller, source, target, stack) =>
            {
                var warlock = ClassPool(game, source, CardClass.WARLOCK, c => true);
                Discover(game, controller, source, warlock);
                Discover(game, controller, source, warlock);
            }) });
            R.Card(56100, "YOD_022", new Power { Trigger = new Trigger(TriggerType.AFTER_PLAY_MINION)
            {
                TriggerSource = TriggerSource.FRIENDLY,
                SingleTask = new DamageTask(1, EntityType.ALLMINIONS)
            } });
            R.Card(56101, "YOD_023", new Power { PowerTask = Run((game, controller, source, target, stack) =>
                Discover(game, controller, source, Remix2019.Pool(game, source,
                    c => IsMinion(c) && (c[GameTag.MARK_OF_EVIL] == 1 || c.IsRace(Race.MECHANICAL) || c.IsRace(Race.DRAGON))))) });
            R.Card(56107, "YOD_024", new Power { Trigger = new Trigger(TriggerType.TAKE_DAMAGE)
            {
                TriggerSource = TriggerSource.SELF,
                SingleTask = new SummonTask("GVG_110t", SummonSide.RIGHT)
            } });
        }
    }
}
