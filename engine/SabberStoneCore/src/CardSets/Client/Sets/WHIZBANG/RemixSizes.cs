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
using SabberStoneCore.Triggers;
using static SabberStoneCore.CardSets.Client.Sets.RemixKit;

namespace SabberStoneCore.CardSets.Client.Sets
{
    // Whizbang's Workshop: the Miniaturize and Gigantify cards. The copies they give are RemixSizeRules; a copy has
    // the same text as its original, so each pair or trio shares one power.
    internal static class RemixSizes
    {
        private delegate void Act(Game game, Controller me, IEntity source, IPlayable target);

        private static ISimpleTask Do(Act act) => Run((game, controller, source, target, stack) =>
            act(game, controller, source, target));

        private static Power Cry(Act act) => new Power { PowerTask = Do(act) };
        private static Power Rattle(Act act) => new Power { DeathrattleTask = Do(act) };

        private static Power Replicator() => new Power { Trigger = new Trigger(TriggerType.AFTER_PLAY_MINION)
        {
            TriggerSource = TriggerSource.FRIENDLY,
            SingleTask = Do((game, me, source, target) =>
            {
                if (source is Minion machine && game.CurrentEventData?.EventSource is Minion played && played != machine
                    && played.Zone == me.BoardZone && !me.BoardZone.IsFull && played.AttackDamage == machine.AttackDamage)
                    Generic.Copy(me, machine, played, Zone.PLAY);
            })
        } };

        // "The first time you cast a spell, gain +2/+2."
        private static Power Initiate() => new Power { Trigger = new Trigger(TriggerType.AFTER_CAST)
        {
            TriggerSource = TriggerSource.FRIENDLY,
            RemoveAfterTriggered = true,
            SingleTask = Do((game, me, source, target) => Enchant(game, source, "TOY_340t", (IPlayable)source))
        } };

        // "If you've played a higher Cost card while holding this" is remembered on the card while it is held.
        // Nostalgic Clown: "If you've played a higher Cost card while holding this" (its hand trigger marks it).
        private static bool PlayedHigherWhileHeld(IEntity source) => ((IPlayable)source)[GameTag.TAG_SCRIPT_DATA_NUM_1] == 1;
        private static Power Clown() => new Power
        {
            Trigger = new Trigger(TriggerType.PLAY_CARD)
            {
                TriggerSource = TriggerSource.FRIENDLY,
                TriggerActivation = TriggerActivation.HAND,
                SingleTask = Do((game, me, source, target) =>
                {
                    if (source is IPlayable held && game.CurrentEventData?.EventSource is IPlayable played
                        && played != held && CostRules.PlayedCost(played) > held.Cost)
                        held[GameTag.TAG_SCRIPT_DATA_NUM_1] = 1;
                })
            },
            PowerTask = Do((game, me, source, target) =>
            {
                if (PlayedHigherWhileHeld(source) && target is ICharacter victim)
                    Damage(source, victim, 4);
            })
        };

        private static Power Egg() => Rattle((game, me, source, target) =>
        {
            var beasts = me.DeckZone.Where(p => p is Minion m && m.IsRace(Race.BEAST)).ToArray();
            if (beasts.Length == 0 || me.HandZone.IsFull) return;
            var copy = Entity.FromCard(me, Pick(game, beasts).Card);
            Generic.AddHandPhase.Invoke(me, copy);
            Enchant(game, source, "TOY_351e1", copy);
        });

        private static Power Skater() => Cry((game, me, source, target) =>
        {
            if (!(target is Minion chosen)) return;
            chosen.IsFrozen = true;
            me.Hero.GainArmor((IPlayable)source, chosen.AttackDamage);
        });

        private static Power Matriarch() => Rattle((game, me, source, target) =>
            Summon(game, me, source, Cards.FromId("TOY_380t2")));

        private static Power Shudderblock() => Cry((game, me, source, target) =>
            Generic.AddEnchantmentBlock(game, Cards.FromId("TOY_501e"), (IPlayable)source, me));

        private static Power SandArt() => Cry((game, me, source, target) => Enchant(game, source, "TOY_513e", me.Hero));

        private static Power Scoundrel() => Cry((game, me, source, target) =>
            Generic.AddEnchantmentBlock(game, Cards.FromId("TOY_521e"), (IPlayable)source, me));

        private static Power Assemblybot() => new Power { Trigger = AtTurnEnd(Do((game, me, source, target) =>
        {
            var bot = Summon(game, me, source, Cards.FromId("TOY_601t2"));
            if (bot == null || bot.Zone != me.BoardZone) return;
            var foes = new ICharacter[] { me.Opponent.Hero }.Concat(Foes(me).Where(m => !m.ToBeDestroyed)).ToArray();
            ForceAttack(bot, Pick(game, foes));
        })) };

        private static Power Wrench() => Rattle((game, me, source, target) =>
        {
            var mechs = Mine(me).Where(m => m.IsRace(Race.MECHANICAL) && m.HasDeathrattle && !m.ToBeDestroyed).ToArray();
            if (mechs.Length > 0) Pick(game, mechs).ActivateTask(PowerActivation.DEATHRATTLE);
        });

        private static Power Tarim() => Cry((game, me, source, target) =>
        {
            if (!(target is Minion chosen) || !(source is Minion captain)) return;
            Generic.AddEnchantmentBlock(game, Cards.FromId("TOY_813e3"), captain, chosen,
                captain.AttackDamage, captain.Health);
        });

        private static Power Roleplayer() => Cry((game, me, source, target) =>
        {
            if (target is Minion demon) Enchant(game, source, "TOY_915e", demon);
        });

        internal static void Apply(Action<int, string, Action<Card>> register)
        {
            var R = new Remix2019Registrar(register);
            var aimEnemyMinion = Targets((PlayReq.REQ_TARGET_IF_AVAILABLE, 0), (PlayReq.REQ_MINION_TARGET, 0),
                (PlayReq.REQ_ENEMY_TARGET, 0));
            var aimMinion = Targets((PlayReq.REQ_TARGET_IF_AVAILABLE, 0), (PlayReq.REQ_MINION_TARGET, 0));

            void Pair(int dbf, string id, int smallDbf, string small, Func<Power> power, Action<Card> more = null)
            {
                R.Card(dbf, id, power(), more);
                R.Card(smallDbf, small, power(), more);
            }

            R.Card(106232, "MIS_025", Replicator());
            R.Card(108628, "MIS_025t", Replicator());
            R.Card(108629, "MIS_025t1", Replicator());
            R.Keep(108615, "MIS_300");
            R.Keep(108616, "MIS_300t");
            // The Tinyfin it summons has its stats.
            Power Growfin() => Cry((game, me, source, target) =>
            {
                if (!(source is Minion fin)) return;
                var small = Summon(game, me, source, Cards.FromId("MIS_307t"));
                if (small == null) return;
                small.AttackDamage = fin.AttackDamage;
                small.BaseHealth = Math.Max(1, fin.Health);
            });
            R.Card(108625, "MIS_307", Growfin());
            R.Card(108627, "MIS_307t1", Growfin());
            R.Keep(108626, "MIS_307t");
            Power Lightbot() => new Power { Aura = new AdaptiveCostEffect(p =>
                p.Controller.PlayHistory.Count(e => School(e.SourceCard, Holy))) };
            R.Card(105281, "MIS_918", Lightbot());
            R.Card(106663, "MIS_918t", Lightbot());

            Pair(102784, "TOY_307", 102785, "TOY_307t", () => Cry((game, me, source, target) =>
            {
                var frost = Remix2019.Pool(game, source, c => School(c, Frost));
                for (int i = 0; i < 2 && frost.Length > 0 && !me.HandZone.IsFull; i++)
                {
                    var spell = Entity.FromCard(me, Pick(game, frost));
                    Generic.AddHandPhase.Invoke(me, spell);
                    TemporaryRules.Make(spell);
                }
            }));
            // Exact lethal on your turn is the Honorable Kill.
            Pair(102799, "TOY_312", 102800, "TOY_312t",
                () => new Power { HonorableKillTask = Do((game, me, source, target) => Generic.Draw(me)) });
            R.Card(103327, "TOY_340", Initiate());
            R.Card(103329, "TOY_340t1", Initiate());
            R.Token(103328, "TOY_340t", new Power { Enchant = new Enchant(Effects.AttackHealth_N(2)) });
            Pair(103333, "TOY_341", 103334, "TOY_341t", Clown, RemixKit.GlowsWhen(PlayedHigherWhileHeld, Targets((PlayReq.REQ_TARGET_IF_AVAILABLE, 0))));
            Pair(103144, "TOY_351", 103163, "TOY_351t", Egg);
            R.Token(109160, "TOY_351e1", new Power { Enchant = new Enchant(Effects.ReduceCost(3)) });
            Pair(103348, "TOY_375", 103349, "TOY_375t", Skater, aimEnemyMinion);
            Pair(103491, "TOY_380", 104572, "TOY_380t", Matriarch);
            R.Keep(107774, "TOY_380t2");
            Pair(103080, "TOY_501", 108516, "TOY_501t", Shudderblock);
            // The next Battlecry minion's Battlecry happens twice more, without touching the enemy hero.
            R.Token(108517, "TOY_501e", new Power { Trigger = new Trigger(TriggerType.AFTER_PLAY_MINION)
            {
                TriggerSource = TriggerSource.FRIENDLY,
                SingleTask = Do((game, me, source, target) =>
                {
                    if (!(game.CurrentEventData?.EventSource is Minion crier) || !crier.HasBattleCry
                        || crier.Card.IsSameCardAs(Cards.FromAssetId(103080)) || crier.Card.IsSameCardAs(Cards.FromAssetId(108516))) return;
                    var foe = me.Opponent.Hero;
                    bool immune = foe.IsImmune;
                    foe.IsImmune = true;
                    for (int i = 0; i < 2; i++) BattlecryReplayRules.Replay(crier, (IPlayable)crier);
                    foe.IsImmune = immune;
                    (source as Enchantment)?.Remove();
                })
            } });
            Pair(103379, "TOY_513", 103380, "TOY_513t", SandArt);
            R.Token(105506, "TOY_513e", new Power { Enchant = new Enchant(Effects.Attack_N(1), new Effect(GameTag.WINDFURY, EffectOperator.SET, 1))
                { IsOneTurnEffect = true } });
            Pair(103603, "TOY_521", 104975, "TOY_521t1", Scoundrel);
            R.Token(106545, "TOY_521e", new Power
            {
                Aura = new Aura(AuraType.HAND, Effects.ReduceCost(2))
                {
                    RemoveTrigger = (TriggerType.PLAY_CARD, new SelfCondition(p => true))
                },
                Trigger = new Trigger(TriggerType.TURN_END)
                {
                    SingleTask = Do((game, me, source, target) => (source as Enchantment)?.Remove())
                }
            });
            Pair(103431, "TOY_601", 103432, "TOY_601t", Assemblybot);
            R.Keep(105497, "TOY_601t2");
            R.Card(103444, "TOY_604", Wrench());
            R.Card(105916, "TOY_604t", Wrench());
            R.Card(104583, "TOY_801", new Power());
            R.Card(104590, "TOY_801t", new Power());
            R.Card(104585, "TOY_801a", Cry((game, me, source, target) => Draw(game, me, p => p is Spell)));
            R.Card(104586, "TOY_801b", Cry((game, me, source, target) =>
            {
                if (((IPlayable)source).Zone == me.BoardZone) Enchant(game, source, "TOY_801e", (IPlayable)source);
                else if (game.IdEntityDic.TryGetValue(((IPlayable)source)[GameTag.PARENT_CARD], out var parent)
                    && parent is Minion drake) Enchant(game, source, "TOY_801e", drake);
            }));
            R.Token(105312, "TOY_801e", new Power { Enchant = new Enchant(new Effect(GameTag.SPELLPOWER, EffectOperator.ADD, 1)) });
            R.Keep(103633, "TOY_811");
            R.Keep(103637, "TOY_811t");
            Pair(103635, "TOY_813", 104642, "TOY_813t", Tarim, aimMinion);
            R.Token(104643, "TOY_813e3", new Power { Enchant = new Enchant(Effects.SetAttack(0), Effects.SetMaxHealth(0))
                { UseScriptTag = true } });
            Pair(104855, "TOY_915", 104857, "TOY_915t", Roleplayer, Targets((PlayReq.REQ_TARGET_IF_AVAILABLE, 0),
                (PlayReq.REQ_MINION_TARGET, 0), (PlayReq.REQ_FRIENDLY_TARGET, 0), (PlayReq.REQ_TARGET_WITH_RACE, (int)Race.DEMON)));
            R.Token(104856, "TOY_915e", new Power { Enchant = new Enchant(Effects.Attack_N(2), Effects.Immune)
                { IsOneTurnEffect = true } });
        }
    }
}
