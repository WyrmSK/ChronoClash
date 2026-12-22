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
using static SabberStoneCore.CardSets.Client.Sets.RemixKit;

namespace SabberStoneCore.CardSets.Client.Sets
{
    // Murder at Castle Nathria: cards the earlier pass left out.
    internal static class RemixNathriaDeeds
    {
        private delegate void Act(Game game, Controller me, IEntity source, IPlayable target);

        private static ISimpleTask Do(Act act) => Run((game, controller, source, target, stack) =>
            act(game, controller, source, target));

        private static Power Cry(Act act) => new Power { PowerTask = Do(act) };

        private static Trigger On(TriggerType type, Act act, TriggerSource who = TriggerSource.FRIENDLY) =>
            new Trigger(type) { TriggerSource = who, SingleTask = Do(act) };

        // A card the player Discovers; the opponent guesses which one and, one time in three, gets a copy.
        private static void Guessed(Game game, Controller me, IEntity source, Card[] pool) =>
            Discover(game, me, source, pool, ChoiceAction.HAND, Do((g, c, s, found) =>
            {
                if (found != null && g.Random.Next(3) == 0) AddToHand(c.Opponent, s, found.Card);
            }));

        private static void Reveal(Spell secret, Controller me) => RevealSecret(secret);

        internal static void Apply(Action<int, string, Action<Card>> register)
        {
            var R = new Remix2019Registrar(register);
            var anyMinion = Targets((PlayReq.REQ_TARGET_TO_PLAY, 0), (PlayReq.REQ_MINION_TARGET, 0));

            R.Card(75866, "REV_000", Cry((game, me, source, target) => Guessed(game, me, source,
                ClassPool(game, source, me.HeroClass, c => c.Type == CardType.SPELL))));
            R.Card(75922, "REV_002", Cry((game, me, source, target) => Guessed(game, me, source,
                Remix2019.Pool(game, source, c => c.Type == CardType.MINION && c.Rarity == Rarity.LEGENDARY))));
            R.Card(75910, "REV_006", Cry((game, me, source, target) => Guessed(game, me, source,
                Remix2019.Pool(game, source, c => c.Type == CardType.WEAPON))));
            R.Card(79934, "REV_021", new Power
            {
                Aura = new Aura(AuraType.HAND, Effects.SetCost(0))
                {
                    Condition = new SelfCondition(p => p is Minion && p.Controller.NumMinionsPlayedThisTurn % 3 == 2)
                },
                Trigger = On(TriggerType.PLAY_CARD, (game, me, source, target) => game.AuraUpdate())
            });
            R.Card(79990, "REV_023", Cry((game, me, source, target) =>
            {
                var places = me.Opponent.BoardZone.GetLocations();
                if (places.Length > 0) Pick(game, places).Destroy();
            }));
            R.Card(77562, "REV_311", new Power());
            void FromDeck(Game game, Controller me, IEntity source, bool minion)
            {
                var held = me.DeckZone.Where(c => minion ? c is Minion : c is Spell).ToArray();
                if (held.Length == 0) return;
                var choices = Some(game, held, 3).Select(c => c.Card).ToArray();
                Discover(game, me, source, choices, ChoiceAction.HAND, Do((g, c, s, shown) =>
                {
                    if (shown == null) return;
                    var real = c.DeckZone.FirstOrDefault(d => d.Card == shown.Card);
                    if (shown.Zone == c.HandZone) c.GraveyardZone.Add(c.HandZone.Remove(shown));
                    if (real == null) return;
                    if (minion)
                    {
                        if (c.BoardZone.IsFull) return;
                        Generic.SummonBlock.Invoke(g, (Minion)c.DeckZone.Remove(real), -1, s);
                    }
                    else
                    {
                        CastCopy(g, c, s, real.Card);
                        c.SetasideZone.Add(c.DeckZone.Remove(real));
                    }
                }));
            }
            R.Card(84430, "REV_311t", Cry((game, me, source, target) => FromDeck(game, me, source, false)));
            R.Card(84432, "REV_311t2", Cry((game, me, source, target) => FromDeck(game, me, source, true)));
            R.Card(78262, "REV_337", Cry((game, me, source, target) =>
            {
                Generic.AddEnchantmentBlock(game, Cards.FromId("NEW1_036e2"), (IPlayable)source, me);
                foreach (var fighter in Mine(me))
                {
                    var foes = Foes(me).Where(m => !m.ToBeDestroyed).ToArray();
                    if (foes.Length == 0 || fighter.Zone != me.BoardZone) continue;
                    ForceAttack(fighter, Pick(game, foes));
                }
            }));

            // Gargon Companions.
            string[] gargons = { "REV_353t3", "REV_353t4", "REV_353t5" };
            void Gargons(Game game, Controller me, IEntity source, int count)
            {
                foreach (var gargon in Some(game, gargons, count)) Summon(game, me, source, Cards.FromId(gargon));
            }
            // Infuse twice: the first Infused form (REV_353t) keeps counting the souls (the count carries through the change)
            // up to the second Infuse (REV_353's NUM_2) and becomes REV_353t2, which summons all three.
            var twice = Cry((game, me, source, target) => Gargons(game, me, source, 2));
            twice.Trigger = new Trigger(TriggerType.DEATH)
            {
                TriggerActivation = TriggerActivation.HAND,
                TriggerSource = TriggerSource.FRIENDLY,
                SingleTask = Do((game, me, source, target) =>
                {
                    var held = (IPlayable)source;
                    if (held.Zone != me.HandZone || !(target is Minion)) return;
                    int need = Cards.FromId("REV_353")[GameTag.TAG_SCRIPT_DATA_NUM_2];
                    if (++held[GameTag.TAG_SCRIPT_DATA_ENT_1] >= (need > 0 ? need : 8))
                        Generic.ChangeEntityBlock.Invoke(me, held, Cards.FromId("REV_353t2"), false);
                })
            };
            RemixNathria.Infused(R, 78270, "REV_353", Cry((game, me, source, target) => Gargons(game, me, source, 1)), 78271, twice);
            R.Card(78272, "REV_353t2", Cry((game, me, source, target) => Gargons(game, me, source, 3)));
            R.Card(79799, "REV_353t3", new Power());
            R.Card(79800, "REV_353t4", new Power
            {
                Aura = new Aura(AuraType.BOARD_EXCEPT_SOURCE, "REV_353t4e")
            });
            R.Token(79802, "REV_353t4e", new Power { Enchant = new Enchant(Effects.Attack_N(1)) });
            R.Card(79801, "REV_353t5", new Power());

            R.Card(79111, "REV_373", Cry((game, me, source, target) =>
            {
                var shadow = me.PlayHistory.LastOrDefault(e => e.SourceCard.Type == CardType.SPELL
                    && School(e.SourceCard, 6));
                for (int i = 0; i < 2; i++)
                {
                    var shade = Summon(game, me, source, Cards.FromId("REV_373t"));
                    if (shade != null && shadow.SourceCard != null)
                        shade[GameTag.TAG_SCRIPT_DATA_NUM_1] = shadow.SourceCard.AssetId;
                }
            }));
            R.Card(79311, "REV_373t", new Power { DeathrattleTask = Do((game, me, source, target) =>
            {
                int spell = source[GameTag.TAG_SCRIPT_DATA_NUM_1];
                if (spell != 0) CastCopy(game, me, source, Cards.FromAssetId(spell));
            }) });
            R.Card(78397, "REV_515", new Power { Trigger = On(TriggerType.SECRET_REVEALED, (game, me, source, target) =>
            {
                if (!(source is Minion keeper) || keeper.ToBeDestroyed) return;
                // "Different": not one in play, nor the Secret just revealed.
                var secrets = Remix2019.Pool(game, source, c => c.IsSecret && c.Class == CardClass.MAGE
                    && !me.SecretZone.Any(s => s.Card.IsSameCardAs(c)) && !(target != null && c.IsSameCardAs(target.Card)));
                if (secrets.Length > 0 && !me.SecretZone.IsFull) CastCopy(game, me, source, Pick(game, secrets));
                Enchant(game, source, "REV_515e", keeper);
            }) });
            R.Token(95829, "REV_515e", new Power { Enchant = new Enchant(Effects.AttackHealth_N(2)) });
            R.Card(78079, "REV_946", Cry((game, me, source, target) =>
            {
                foreach (var player in new[] { me, me.Opponent })
                    foreach (var card in player.DeckZone.ToArray())
                        if (!game.HistoryFacts.StartedInDeck(card.Id, player.Id))
                            player.SetasideZone.Add(player.DeckZone.Remove(card));
            }));
            R.Card(78086, "REV_951", Cry((game, me, source, target) =>
            {
                if (!RemixIf.NoNeutralsInDeck(source)) return;
                for (int i = 0; i < 3; i++) AddToHand(me, source, Cards.FromId("REV_951t"));
            }), RemixKit.GlowsWhen(RemixIf.NoNeutralsInDeck));
            R.Card(79922, "REV_951t", Cry((game, me, source, target) =>
            {
                var pool = Remix2019.Pool(game, source, c => c.Type == CardType.MINION && c.Rarity == Rarity.LEGENDARY
                    && c.Class != me.HeroClass && c.Class != CardClass.NEUTRAL);
                Discover(game, me, source, pool, ChoiceAction.HAND, Do((g, c, s, found) =>
                {
                    if (found != null) Enchant(g, s, "REV_951e", found);
                }));
            }));
            R.Token(78500, "REV_951e", new Power { Enchant = new Enchant(Effects.SetCost(0)) });
            RemixNathria.Infused(R, 78155, "REV_957", new Power(), 79536,
                new Power { Aura = new AdaptiveCostEffect(p => p.Card.Cost) });
            // The same card as the Core set's printing.
            register(82313, "REV_990", SanguineDepths.Configure);

            R.Card(79548, "MAW_006", new Power { Trigger = On(TriggerType.PLAY_MINION, (game, me, source, target) =>
            {
                var secret = (Spell)source;
                if (!(game.CurrentEventData?.EventSource is Minion minion) || secret.IsCountered
                    || minion.Zone != minion.Controller.BoardZone) return;
                Reveal(secret, me);
                minion.Destroy();
            }, TriggerSource.ENEMY) });
            R.Card(79607, "MAW_018", new Power { Trigger = On(TriggerType.TURN_START, (game, me, source, target) =>
            {
                var secret = (Spell)source;
                var pool = Remix2019.Pool(game, source, c => c.IsSecret && c.Class != me.HeroClass);
                Reveal(secret, me);
                Discover(game, me, source, pool, ChoiceAction.HAND, Do((g, c, s, found) =>
                {
                    if (found == null) return;
                    var card = found.Card;
                    if (found.Zone == c.HandZone) c.GraveyardZone.Add(c.HandZone.Remove(found));
                    CastCopy(g, c, s, card);
                }));
            }) });
        }
    }
}
