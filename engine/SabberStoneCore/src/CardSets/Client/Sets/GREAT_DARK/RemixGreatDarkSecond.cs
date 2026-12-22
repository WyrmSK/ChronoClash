using System;
using System.Linq;
using SabberStoneCore.Actions;
using SabberStoneCore.Auras;
using SabberStoneCore.Enchants;
using SabberStoneCore.Enums;
using SabberStoneCore.Model;
using SabberStoneCore.Model.Entities;
using SabberStoneCore.Tasks.SimpleTasks;
using SabberStoneCore.Triggers;
using static SabberStoneCore.CardSets.Client.Sets.RemixKit;

namespace SabberStoneCore.CardSets.Client.Sets
{
    // Remix: a few more cards of The Great Dark Beyond.
    internal static partial class RemixGreatDark
    {
        private static void Second(Remix2019Registrar R)
        {
            R.Card(111345, "GDB_134", new Power
            {
                Trigger = new MultiTrigger(
                    AtTurnEnd(Do((game, me, source, target) =>
                    {
                        var enemies = Foes(me).Cast<ICharacter>().Append(me.Opponent.Hero).Where(c => c.Health > 0).ToArray();
                        if (enemies.Length > 0) Damage(source, Pick(game, enemies), 3);
                    })),
                    OnSpellburst((game, me, self, spell) => Summon(game, me, self, self.Card)))
            });
            R.Card(111982, "GDB_321", new Power { Trigger = new Trigger(TriggerType.TAKE_DAMAGE)
            {
                TriggerSource = TriggerSource.SELF,
                SingleTask = Do((game, me, source, target) =>
                {
                    if (source is Minion living && living.Health > 0) BonusEffects.GiveRandom(living, living, 1);
                })
            } });
            R.Card(110852, "GDB_443", Cry((game, me, source, target) => Discover(game, me, source, DeckSpells(me),
                ChoiceAction.HAND, Do((g, c, s, found) =>
                {
                    if (found == null) return;
                    Cheaper(g, s, found, 5);
                    var original = c.DeckZone.FirstOrDefault(card => card.Card.IsSameCardAs(found.Card));
                    if (original != null) c.SetasideZone.Add(c.DeckZone.Remove(original));
                }))));
            R.Card(110968, "GDB_451", Cry((game, me, source, target) => Discover(game, me, source, DeckSpells(me),
                ChoiceAction.HAND, Do((g, c, s, found) =>
                {
                    if (found == null) return;
                    for (int i = 0; i < 3 && !c.DeckZone.IsFull; i++)
                        Generic.ShuffleIntoDeck(c, s, Entity.FromCard(c, found.Card, creator: s));
                }))));
            R.Card(114348, "GDB_479", Cry((game, me, source, target) =>
            {
                for (int i = 0; i < 2; i++)
                    Discover(game, me, source, Remix2019.Pool(game, source, c => IsMinion(c) && c.Cost == 8), ChoiceAction.SUMMON,
                        Do((g, c, s, found) =>
                        {
                            if (!(found is Minion summoned)) return;
                            summoned.HasTaunt = true;
                            summoned[BonusEffects.Elusive] = 1;
                        }));
            }));
            R.Card(111301, "GDB_128", Cry((game, me, source, target) =>
            {
                foreach (var demon in game.HistoryFacts.Query.Plays()
                    .Where(f => f.ControllerId == me.Id && f.EntityId != source.Id
                        && !game.HistoryFacts.Query.StartedInDeck(f.EntityId, me.Id))
                    .Select(f => game.HistoryEntity(f.EntityId)).OfType<Minion>().Where(m => m.Card.IsRace(Race.DEMON))
                    .Select(m => m.Card).ToArray())
                {
                    if (me.BoardZone.IsFull) return;
                    Summon(game, me, source, demon);
                }
            }));
        }

        private static Card[] DeckSpells(Controller me) => me.DeckZone.Where(c => c is Spell).Select(c => c.Card)
            .Distinct(SabberStoneCore.Identity.CardIdentity.Comparer).ToArray();
    }
}
