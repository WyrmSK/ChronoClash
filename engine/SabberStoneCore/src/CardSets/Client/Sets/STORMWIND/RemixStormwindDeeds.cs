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
    // The Barrens, Deadmines and Stormwind: cards the earlier passes left out.
    internal static class RemixStormwindDeeds
    {
        private delegate void Act(Game game, Controller me, IEntity source, IPlayable target);

        private static ISimpleTask Do(Act act) => Run((game, controller, source, target, stack) =>
            act(game, controller, source, target));

        private static Power Cry(Act act) => new Power { PowerTask = Do(act) };

        private static Trigger On(TriggerType type, Act act, TriggerSource who = TriggerSource.FRIENDLY) =>
            new Trigger(type) { TriggerSource = who, SingleTask = Do(act) };

        private static Enchantment Grant(Game game, Controller me, IEntity source, string id)
        {
            Generic.AddEnchantmentBlock(game, Cards.FromId(id), (IPlayable)source, me);
            return me.AppliedEnchantments?.LastOrDefault();
        }

        private static void Poison(Game game, Controller me, IEntity source)
        {
            var poisons = Remix2019.Pool(game, source, c => c.Type == CardType.SPELL && c.Class == CardClass.ROGUE
                && c.Name.IndexOf("Poison", StringComparison.Ordinal) >= 0);
            if (poisons.Length > 0) AddToHand(me, source, Pick(game, poisons));
        }

        private static IPlayable PlayedEvent(Game game) => game.CurrentEventData?.EventSource as IPlayable;

        internal static void Apply(Action<int, string, Action<Card>> register)
        {
            var R = new Remix2019Registrar(register);

            R.Card(62176, "BAR_080", Cry((game, me, source, target) =>
            {
                if (!(target is Minion chosen) || chosen.Zone != chosen.Controller.BoardZone) return;
                var owner = chosen.Controller;
                var held = owner.HandZone.Where(c => c is Minion && c != source).ToArray();
                if (held.Length == 0) return;
                var taken = (Minion)owner.HandZone.Remove(Pick(game, held));
                int position = chosen.ZonePosition;
                Generic.ReturnToHandBlock.Invoke(owner, chosen);
                Generic.SummonBlock.Invoke(game, taken, position, source);
            }), Targets((PlayReq.REQ_TARGET_IF_AVAILABLE, 0), (PlayReq.REQ_MINION_TARGET, 0)));
            R.Card(63380, "BAR_081", Cry((game, me, source, target) =>
            {
                var them = me.Opponent;
                if (them.DeckZone.Count == 0) return;
                var choices = Some(game, them.DeckZone.ToArray(), 3).Select(c => c.Card).ToArray();
                Discover(game, me, source, choices, ChoiceAction.HAND, Do((g, c, s, shown) =>
                {
                    if (shown == null) return;
                    var real = c.Opponent.DeckZone.FirstOrDefault(d => d.Card == shown.Card);
                    if (real != null && !c.Opponent.HandZone.IsFull)
                        c.Opponent.HandZone.Add(c.Opponent.DeckZone.Remove(real));
                }));
            }));
            R.Card(62892, "BAR_321", Cry((game, me, source, target) =>
            {
                if (me.Hero.Weapon == null) return;
                me.Hero.Weapon.AttackDamage += 1;
                me.Hero.Weapon[GameTag.IMMUNE_WHILE_ATTACKING] = 1;
                me.Hero[GameTag.IMMUNE_WHILE_ATTACKING] = 1;
                Grant(game, me, source, "BAR_321e");
            }));
            R.Token(62900, "BAR_321e", new Power { Trigger = On(TriggerType.TURN_END, (game, me, source, target) =>
            {
                if (me.Hero.Weapon != null) return;
                me.Hero[GameTag.IMMUNE_WHILE_ATTACKING] = 0;
                ((Enchantment)source).Remove();
            }) });
            R.Card(62893, "BAR_322", new Power { Trigger = On(TriggerType.AFTER_PLAY_CARD, (game, me, source, target) =>
            {
                var played = PlayedEvent(game);
                if (played != null && played.Card.Type == CardType.SPELL
                    && played.Card.Name.IndexOf("Poison", StringComparison.Ordinal) >= 0 && source is Weapon blade)
                    GainDurability(blade, 1);
            }) });
            R.Card(62895, "BAR_324", new Power
            {
                PowerTask = Do((game, me, source, target) => Poison(game, me, source)),
                DeathrattleTask = Do((game, me, source, target) => Poison(game, me, source))
            });
            // Arcane Luminary: cards that didn't start in your deck cost (2) less (but not less than 1). remix 8.37: a 2-Cost card
            // took nothing; it costs (1).
            R.Card(63060, "BAR_545", new Power
            {
                Aura = FlooredDiscount.Hand(2, 1, p => !p.Game.HistoryFacts.StartedInDeck(p.Id, p.Controller.Id))
            });
            R.Card(63517, "BAR_552", new Power { ComboTask = Do((game, me, source, target) =>
            {
                var haste = Grant(game, me, source, "BAR_552e");
                if (haste == null) return;
                haste[GameTag.TAG_SCRIPT_DATA_NUM_1] = 2;
                haste[GameTag.TAG_SCRIPT_DATA_ENT_1] = source.Id;
            }) });
            R.Token(63519, "BAR_552e", new Power
            {
                Aura = new Aura(AuraType.HAND, Effects.ReduceCost(2)),
                Trigger = new MultiTrigger(
                    On(TriggerType.AFTER_PLAY_CARD, (game, me, source, target) =>
                    {
                        var haste = (Enchantment)source;
                        var played = PlayedEvent(game);
                        if (played == null || played.Id == haste[GameTag.TAG_SCRIPT_DATA_ENT_1]) return;
                        if (--haste[GameTag.TAG_SCRIPT_DATA_NUM_1] <= 0) haste.Remove();
                    }),
                    On(TriggerType.TURN_END, (game, me, source, target) => ((Enchantment)source).Remove()))
            });
            R.Card(63218, "BAR_918", new Power { Trigger = On(TriggerType.AFTER_CAST, (game, me, source, target) =>
            {
                var spell = PlayedEvent(game);
                if (spell == null || CostRules.PlayedCost(spell) < 1 || !School(spell.Card, 6) || me.HandZone.IsFull) return;
                var copy = Entity.FromCard(me, spell.Card, creator: source);
                me.HandZone.Add(copy);
                copy.Cost = 0;
            }) });
            R.Card(63219, "BAR_919", Cry((game, me, source, target) =>
            {
                if (RemixIf.DeckEmpty(source)) Grant(game, me, source, "BAR_919t");
            }), RemixKit.GlowsWhen(RemixIf.DeckEmpty));
            R.Token(65578, "BAR_919t", new Power { Trigger = On(TriggerType.TURN_END, (game, me, source, target) =>
            {
                while (!me.BoardZone.IsFull && Summon(game, me, source, Cards.FromId("BAR_914t3")) != null) { }
            }) });
            R.Card(63358, "WC_016", Cry((game, me, source, target) =>
            {
                for (int i = 0; i < 2; i++)
                    Draw(game, me, c => c is Minion, drawn => drawn[GameTag.STEALTH] = 1);
            }));

            // The same card as the Core set's printing; its acorns are already registered.
            register(64388, "SW_439", VibrantSquirrel.Configure);
            R.Card(64631, "SW_321", Cry((game, me, source, target) =>
            {
                if (target is ICharacter hit) Damage(source, hit, 3, spell: true);
                me.Hero[GameTag.TAG_SCRIPT_DATA_NUM_2] = me.Hero[GameTag.TAG_SCRIPT_DATA_NUM_2] + 2;
                me[GameTag.HEROPOWER_DAMAGE] = me[GameTag.HEROPOWER_DAMAGE] + 2;
                Grant(game, me, source, "SW_321e");
            }), Targets((PlayReq.REQ_TARGET_TO_PLAY, 0)));
            R.Token(64632, "SW_321e", new Power { Trigger = On(TriggerType.INSPIRE, (game, me, source, target) =>
            {
                me[GameTag.HEROPOWER_DAMAGE] = Math.Max(0, me[GameTag.HEROPOWER_DAMAGE] - 2);
                ((Enchantment)source).Remove();
            }) });
            // "Your next Fire spell has Spell Damage +2": the marker gives the +2 to the next Fire spell as it is cast,
            // wherever that spell came from, and takes it back once the spell has resolved.
            R.Card(64436, "SW_112", Cry((game, me, source, target) => Grant(game, me, source, "SW_112e")));
            R.Token(64437, "SW_112e", new Power { Trigger = new MultiTrigger(
                On(TriggerType.CAST_SPELL, (game, me, source, target) =>
                {
                    if (!(target is Spell spell) || !School(spell.Card, 2) || source[GameTag.TAG_SCRIPT_DATA_ENT_2] != 0) return;
                    spell[GameTag.SPELLPOWER] = spell[GameTag.SPELLPOWER] + 2;
                    source[GameTag.TAG_SCRIPT_DATA_ENT_2] = spell.Id;
                }),
                On(TriggerType.AFTER_CAST, (game, me, source, target) =>
                {
                    int boosted = source[GameTag.TAG_SCRIPT_DATA_ENT_2];
                    if (boosted == 0 || PlayedEvent(game)?.Id != boosted) return;
                    if (game.IdEntityDic.TryGetValue(boosted, out var entity) && entity is Spell spell)
                        spell[GameTag.SPELLPOWER] = Math.Max(0, spell[GameTag.SPELLPOWER] - 2);
                    ((Enchantment)source).Remove();
                })) });

            // "If you play it this turn": the card that was promised is remembered on a marker on the player.
            void Watch(Game game, Controller me, IEntity source, string marker, IPlayable watched, int real)
            {
                var watch = Grant(game, me, source, marker);
                if (watch == null) return;
                watch[GameTag.TAG_SCRIPT_DATA_ENT_1] = watched.Id;
                watch[GameTag.TAG_SCRIPT_DATA_ENT_2] = real;
                watch[GameTag.TAG_SCRIPT_DATA_NUM_1] = source.Id;
            }
            Power Marker(Action<Game, Controller, Enchantment> kept) => new Power { Trigger = new MultiTrigger(
                On(TriggerType.AFTER_PLAY_CARD, (game, me, source, target) =>
                {
                    var watch = (Enchantment)source;
                    if (PlayedEvent(game)?.Id != watch[GameTag.TAG_SCRIPT_DATA_ENT_1]) return;
                    kept(game, me, watch);
                    watch.Remove();
                }),
                On(TriggerType.TURN_END, (game, me, source, target) => ((Enchantment)source).Remove())) };

            R.Card(65583, "DED_002", Cry((game, me, source, target) =>
            {
                if (me.DeckZone.Count == 0) return;
                var choices = Some(game, me.DeckZone.ToArray(), 3).Select(c => c.Card).ToArray();
                Discover(game, me, source, choices, ChoiceAction.HAND, Do((g, c, s, copy) =>
                {
                    var real = copy == null ? null : c.DeckZone.FirstOrDefault(d => d.Card == copy.Card);
                    if (real != null) Watch(g, c, s, "DED_002e", copy, real.Id);
                }));
            }));
            R.Token(66624, "DED_002e", Marker((game, me, watch) =>
            {
                var real = me.DeckZone.FirstOrDefault(d => d.Id == watch[GameTag.TAG_SCRIPT_DATA_ENT_2]);
                if (real != null && !me.HandZone.IsFull) me.HandZone.Add(me.DeckZone.Remove(real));
            }));
            void Again(Game game, Controller me, IEntity source) => Draw(game, me, c => true, drawn =>
            {
                Watch(game, me, source, "DED_510e", drawn, 0);
            });
            R.Card(65645, "DED_510", Cry((game, me, source, target) => Again(game, me, source)));
            R.Token(66684, "DED_510e", Marker((game, me, watch) =>
            {
                if (game.IdEntityDic.TryGetValue(watch[GameTag.TAG_SCRIPT_DATA_NUM_1], out var found)
                    && found is Minion ogre && ogre.Zone == me.BoardZone && !ogre.ToBeDestroyed)
                {
                    Buff(game, ogre, ogre, 2, 2);
                    Again(game, me, ogre);
                }
            }));
            R.Card(65678, "DED_514", Cry((game, me, source, target) =>
                Generic.AddEnchantmentBlock(game, Cards.FromId("DED_514e"), (IPlayable)source, me.Opponent)));
            // On the opponent, but the caster's (Generic.AddEnchantmentBlock): the opponent's play, a copy for the caster.
            R.Token(66341, "DED_514e", new Power { Trigger = On(TriggerType.PLAY_CARD, (game, me, source, target) =>
            {
                var played = PlayedEvent(game);
                if (played == null) return;
                AddToHand(me, source, played.Card);
                ((Enchantment)source).Remove();
            }, TriggerSource.ENEMY) });
            R.Card(65682, "DED_515", Cry((game, me, source, target) =>
            {
                var big = me.PlayHistory.LastOrDefault(e => e.SourceCard.Type == CardType.SPELL && e.SourceCard.Cost >= 6);
                if (big.SourceCard == null) return;
                int option = PlayedOption(me, big.SourceId, out bool both);
                CastCopy(game, me, source, big.SourceCard, option, both);
            }));
        }
    }
}
