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
using SabberStoneCore.Tasks.SimpleTasks;
using SabberStoneCore.Triggers;

namespace SabberStoneCore.CardSets.Client.Sets
{
    internal static partial class RemixAshes
    {
        private const string Warder = "BT_850t";

        private static void Neutrals(Remix2019Registrar R)
        {
            // Rustsworn Initiate.
            R.Card(56391, "BT_008", new Power { DeathrattleTask = new SummonTask("BT_008t", SummonSide.DEATHRATTLE) });
            R.Keep(57906, "BT_008t");

            // Felfin Navigator.
            R.Card(56393, "BT_010", new Power { PowerTask = Run((game, controller, source, target, stack) =>
            {
                foreach (var murloc in controller.BoardZone.Interactable.Where(m => m != source && m.Card.IsRace(Race.MURLOC)))
                    Enchant(game, source, "BT_010e", murloc);
            }) });
            R.Token(59713, "BT_010e", new Power { Enchant = new Enchant(Effects.AttackHealth_N(1)) });

            // Teron Gorefiend: eats the other friendly minions and brings them back bigger.
            R.Card(56660, "BT_126", new Power
            {
                PowerTask = Run((game, controller, source, target, stack) =>
                {
                    foreach (var minion in controller.BoardZone.Interactable.Where(m => m != source).ToArray())
                    {
                        PayloadRules.StoreCard(source, 1, minion.Card);
                        minion.Destroy();
                    }
                }),
                DeathrattleTask = Run((game, controller, source, target, stack) =>
                {
                    foreach (var eaten in PayloadRules.Entries((IPlayable)source, 1).ToArray())
                    {
                        Summon(game, controller, source, eaten.Card,
                            with: born => Enchant(game, source, "BT_126e2", born));
                    }
                })
            });
            R.Token(58532, "BT_126e2", new Power { Enchant = new Enchant(Effects.AttackHealth_N(1)) });

            // Scrapyard Colossus.
            R.Card(56819, "BT_155", new Power { DeathrattleTask = new SummonTask("BT_155t", SummonSide.DEATHRATTLE) });
            R.Keep(59820, "BT_155t");

            // Terrorguard Escapee.
            R.Card(56823, "BT_159", new Power { PowerTask = Run((game, controller, source, target, stack) =>
            {
                for (int i = 0; i < 3; i++) Summon(game, controller.Opponent, source, Cards.FromId("BT_159t"));
            }) });
            R.Keep(57960, "BT_159t");

            // Rustsworn Cultist.
            R.Card(56824, "BT_160", new Power { PowerTask = Run((game, controller, source, target, stack) =>
            {
                foreach (var minion in controller.BoardZone.Interactable.Where(m => m != source))
                    Enchant(game, source, "BT_160e", minion);
            }) });
            R.Token(59672, "BT_160e", new Power { DeathrattleTask = new SummonTask("BT_160t", SummonSide.DEATHRATTLE) });
            R.Keep(56851, "BT_160t");

            // Replicat-o-tron: a random neighbor becomes a copy of it.
            R.Card(57907, "BT_190", new Power { Trigger = AtTurnEnd(Run((game, controller, source, target, stack) =>
            {
                var replicator = (Minion)source;
                var line = controller.BoardZone.ToArray(); // untouchable-ok: adjacency is by position; skipped below
                int at = Array.IndexOf(line, replicator);
                var beside = new[] { at - 1, at + 1 }.Where(i => i >= 0 && i < line.Length && !line[i].Untouchable)
                    .Select(i => line[i]).ToArray();
                if (beside.Length > 0)
                    new TransformCopyTask().Process(game, controller, Pick(game, beside), replicator, new TaskStack());
            })) });

            // Kael'thas Sunstrider: every third spell of the turn costs (1).
            R.Card(56622, "BT_255", new Power { Aura = new Aura(AuraType.HAND, Effects.SetCost(1))
            {
                Condition = new SelfCondition(p => p is Spell
                    && p.Game.HistoryFacts.Query.Plays(p.Game.HistoryFacts.Query.ThisTurn).Count(play =>
                        play.ControllerId == p.Controller.Id && p.Game.HistoryEntity(play.EntityId) is Spell) % 3 == 2),
                Restless = true
            } });

            // Frozen Shadoweaver.
            R.Card(57174, "BT_714", new Power { PowerTask = new SetGameTagTask(GameTag.FROZEN, 1, EntityType.TARGET) },
                Needs(PlayReq.REQ_TARGET_IF_AVAILABLE, PlayReq.REQ_ENEMY_TARGET));

            // Bonechewer Brawler and Vanguard.
            R.Card(57175, "BT_715", new Power { Trigger = OnSelfDamaged(new AddEnchantmentTask("BT_715e", EntityType.SOURCE)) });
            R.Token(57198, "BT_715e", new Power { Enchant = new Enchant(Effects.Attack_N(2)) });
            R.Card(57176, "BT_716", new Power { Trigger = OnSelfDamaged(new AddEnchantmentTask("BT_716e", EntityType.SOURCE)) });
            R.Token(57199, "BT_716e", new Power { Enchant = new Enchant(Effects.Attack_N(2)) });

            // Burrowing Scorpid.
            R.Card(57177, "BT_717", new Power { PowerTask = Run((game, controller, source, target, stack) =>
            {
                if (target == null) return;
                var victim = (ICharacter)target;
                Damage(source, victim, 2);
                if (victim.Health <= 0) ((Minion)source).HasStealth = true;
            }) }, Needs(PlayReq.REQ_TARGET_IF_AVAILABLE));

            // Ruststeed Raider.
            R.Card(57180, "BT_720", new Power { PowerTask = new AddEnchantmentTask("BT_720e", EntityType.SOURCE) });
            R.Token(57202, "BT_720e", new Power { Enchant = new Enchant(Effects.Attack_N(4)) { IsOneTurnEffect = true } });

            // Blistering Rot.
            R.Card(57181, "BT_721", new Power { Trigger = AtTurnEnd(Run((game, controller, source, target, stack) =>
            {
                var rot = (Minion)source;
                if (rot.Health <= 0 || controller.BoardZone.IsFull) return;
                var copy = (Minion)Entity.FromCard(controller, Cards.FromId("BT_721t"));
                copy.AttackDamage = rot.AttackDamage;
                copy.Health = rot.Health;
                Generic.SummonBlock.Invoke(game, copy, -1, source);
            })) });
            R.Keep(59650, "BT_721t");

            // The Augmerchants: 1 damage to a minion, and a gift.
            ISimpleTask Sell(Action<Game, IEntity, Minion> gift) => Run((game, controller, source, target, stack) =>
            {
                if (!(target is Minion minion)) return;
                Damage(source, minion, 1);
                if (minion.Health > 0 && !minion.ToBeDestroyed) gift(game, source, minion);
            });
            var onAMinion = Needs(PlayReq.REQ_TARGET_IF_AVAILABLE, PlayReq.REQ_MINION_TARGET, PlayReq.REQ_NONSELF_TARGET);
            R.Card(57182, "BT_722", new Power { PowerTask = Sell((game, source, m) => m.HasDivineShield = true) }, onAMinion);
            R.Card(57183, "BT_723", new Power { PowerTask = Sell((game, source, m) => RemixKit.GainRush(m)) }, onAMinion);
            R.Card(57184, "BT_724", new Power { PowerTask = Sell((game, source, m) => Enchant(game, source, "BT_724e", m)) },
                onAMinion);
            R.Token(59718, "BT_724e", new Power
            {
                Enchant = new Enchant(new Effect(GameTag.SPELLPOWER, EffectOperator.ADD, 1))
            });

            // Dragonmaw Sky Stalker.
            R.Card(57186, "BT_726", new Power { DeathrattleTask = new SummonTask("BT_726t", SummonSide.DEATHRATTLE) });
            R.Keep(57200, "BT_726t");

            // Soulbound Ashtongue: its damage is your hero's too.
            R.Card(57187, "BT_727", new Power { Trigger = OnSelfDamaged(Run((game, controller, source, target, stack) =>
            {
                int amount = game.CurrentEventData.EventNumber;
                if (amount > 0) Damage(source, controller.Hero, amount);
            })) });

            // Disguised Wanderer.
            R.Card(57188, "BT_728", new Power { DeathrattleTask = new SummonTask("BT_728t", SummonSide.DEATHRATTLE) });
            R.Keep(57903, "BT_728t");

            // Waste Warden: the target and every other minion of its type.
            R.Card(57189, "BT_729", new Power { PowerTask = Run((game, controller, source, target, stack) =>
            {
                if (!(target is Minion chosen)) return;
                var races = chosen.Card.Races;
                var hit = controller.BoardZone.Interactable.Concat(controller.Opponent.BoardZone.Interactable)
                    .Where(m => m != source && (m == chosen || races.Any(r => r != Race.INVALID && m.Card.IsRace(r))))
                    .ToArray();
                foreach (var minion in hit) Damage(source, minion, 3);
            }) }, Needs(PlayReq.REQ_TARGET_IF_AVAILABLE, PlayReq.REQ_MINION_TARGET, PlayReq.REQ_NONSELF_TARGET));

            // Overconfident Orc.
            R.Card(57190, "BT_730", new Power { Aura = new AdaptiveEffect(GameTag.ATK, EffectOperator.ADD,
                p => ((Minion)p).Damage == 0 ? 2 : 0) });

            // Infectious Sporeling: what it damages becomes a Sporeling.
            R.Card(57191, "BT_731", new Power { Trigger = new Trigger(TriggerType.DEAL_DAMAGE)
            {
                TriggerSource = TriggerSource.SELF,
                SingleTask = Run((game, controller, source, target, stack) =>
                {
                    if (game.CurrentEventData.EventTarget is Minion bitten && bitten.Zone == bitten.Controller.BoardZone
                        && bitten.Health > 0 && !bitten.ToBeDestroyed)
                        Generic.TransformBlock.Invoke(bitten.Controller, Cards.FromId("BT_731"), bitten);
                })
            } });

            // Scavenging Shivarra.
            R.Card(57192, "BT_732", new Power { PowerTask = Run((game, controller, source, target, stack) =>
            {
                for (int i = 0; i < 6; i++)
                {
                    var others = controller.BoardZone.Interactable.Concat(controller.Opponent.BoardZone.Interactable)
                        .Where(m => m != source && m.Health > 0 && !m.ToBeDestroyed).ToArray();
                    if (others.Length == 0) return;
                    Damage(source, Pick(game, others), 1);
                }
            }) });

            // Mo'arg Artificer: the doubling is in AshesRules, at the damage step.
            R.Keep(57193, "BT_733");

            // Supreme Abyssal can't attack heroes (its own tag).
            R.Keep(57194, "BT_734");

            // Al'ar and its Ashes.
            R.Card(57195, "BT_735", new Power { DeathrattleTask = new SummonTask("BT_735t", SummonSide.DEATHRATTLE) });
            R.Token(57982, "BT_735t", new Power { Trigger = new Trigger(TriggerType.TURN_START)
            {
                TriggerSource = TriggerSource.FRIENDLY,
                SingleTask = new TransformTask("BT_735", EntityType.SOURCE)
            } });

            // Maiev Shadowsong: a minion goes Dormant for two turns.
            R.Card(57197, "BT_737", new Power { PowerTask = Run((game, controller, source, target, stack) =>
            {
                if (target is Minion chosen) DormantRules.Make(chosen, 2, "BT_737e", source);
            }) }, Needs(PlayReq.REQ_TARGET_IF_AVAILABLE, PlayReq.REQ_MINION_TARGET, PlayReq.REQ_NONSELF_TARGET));

            // Magtheridon: sleeps until the three enemy Warders die, then clears the board and wakes.
            R.Card(58549, "BT_850", new Power { PowerTask = Run((game, controller, source, target, stack) =>
            {
                for (int i = 0; i < 3; i++) Summon(game, controller.Opponent, source, Cards.FromId(Warder));
            }) }, card => card.Dormant = new DormantDefinition(null, "BT_850e"));
            R.Keep(58550, "BT_850t");
            R.Token(60947, "BT_850e", new Power { Trigger = new Trigger(TriggerType.DEATH)
            {
                TriggerSource = TriggerSource.OP_MINIONS,
                Condition = new SelfCondition(p => p.Card.IsSameCardAs(Cards.FromId(Warder))),
                SingleTask = Run((game, controller, source, target, stack) =>
                {
                    if (!(source is Enchantment seal) || !(seal.Target is Minion lord) || !lord.IsDormant) return; // untouchable-ok: the sleeper is the source itself
                    int fallen = ++seal[GameTag.TAG_SCRIPT_DATA_NUM_2];
                    DormantRules.Count(seal, fallen);
                    if (fallen < 3) return;
                    foreach (var minion in lord.Controller.BoardZone.Interactable
                                 .Concat(lord.Controller.Opponent.BoardZone.Interactable).ToArray())
                        minion.Destroy();
                    DormantRules.Awaken(lord);
                })
            } });
        }
    }
}
