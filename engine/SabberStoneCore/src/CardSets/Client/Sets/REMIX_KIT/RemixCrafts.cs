using System;
using System.Linq;
using SabberStoneCore.Actions;
using SabberStoneCore.EffectSystem;
using SabberStoneCore.Enchants;
using SabberStoneCore.Enums;
using SabberStoneCore.Model;
using SabberStoneCore.Model.Effects;
using SabberStoneCore.Model.Entities;
using SabberStoneCore.Tasks;
using SabberStoneCore.Tasks.SimpleTasks;
using SabberStoneCore.Triggers;
using static SabberStoneCore.CardSets.Client.Sets.RemixKit;

namespace SabberStoneCore.CardSets.Client.Sets
{
    internal static partial class RemixKit
    {
        /// <summary>The cards one step of a craft offers, given what was picked in the steps before it.</summary>
        internal delegate Card[] CraftOffers(Game game, Controller me, IEntity source, Card[] picks);

        private static int SavedPick(TaskStack stack, int step) => step switch
        { 0 => stack.Number, 1 => stack.Number1, 2 => stack.Number2, 3 => stack.Number3, _ => stack.Number4 };

        private static void SavePick(TaskStack stack, int step, int card)
        {
            switch (step)
            {
                case 0: stack.Number = card; break;
                case 1: stack.Number1 = card; break;
                case 2: stack.Number2 = card; break;
                case 3: stack.Number3 = card; break;
                default: stack.Number4 = card; break;
            }
        }

        // Several choices in a row (up to five): each step waits for the player, its pick is kept in the saved frame, and `finish` gets
        // them all. A step with nothing to offer (a condition not met) ends the craft without `finish`. A doubled Battlecry asks for
        // the whole row again, after the first one is finished.
        internal static DecisionBattlecryTask Craft(string key, Action<Game, Controller, IEntity, Card[]> finish, params CraftOffers[] steps)
        {
            if (steps.Length == 0 || steps.Length > 5) throw new ArgumentException("A saved frame holds one to five picks.", nameof(steps));
            Card[] Picks(TaskStack stack, int count) => Enumerable.Range(0, count).Select(i => SavedPick(stack, i))
                .Where(id => id != 0).Select(Cards.FromAssetId).ToArray();
            return new DecisionBattlecryTask(key, steps.SelectMany((offers, step) => new ISimpleTask[]
            {
                new DiscoverThenContinueTask((game, me, source, stack) =>
                {
                    if (step == 0) for (int i = 0; i < 5; i++) SavePick(stack, i, 0);
                    var picks = Picks(stack, step);
                    return picks.Length < step ? Array.Empty<Card>() : offers(game, me, source, picks);
                }),
                new CustomTask((game, me, source, target, stack) => SavePick(stack, step, stack.Playables.LastOrDefault()?.Card.AssetId ?? 0))
            }).Append(new CustomTask((game, me, source, target, stack) =>
            {
                var picks = Picks(stack, steps.Length);
                if (picks.Length == steps.Length) finish(game, me, source, picks);
            })).ToArray());
        }

        // Three of these cards, never one that was already picked.
        internal static Card[] ThreeOf(Game game, System.Collections.Generic.IEnumerable<string> ids, Card[] picks) =>
            Some(game, ids.Select(Cards.FromId).Where(card => !picks.Any(card.IsSameCardAs)), 3);

        // The crafted card comes to the hand (a full hand burns it, as any generated card).
        internal static void Deliver(Controller me, IEntity source, Card crafted) => Generic.AddHandPhase(me,
            Entity.FromCard(me, crafted, new EntityData { [GameTag.CREATOR] = source.Id, [GameTag.DISPLAYED_CREATOR] = source.Id }));

        // "You pick the targets!": the player aims each hit in turn at an enemy in play.
        internal static SuspendableTask AimedHits(string key, int hits, int damage, bool heroes, bool different) =>
            StateTaskList.SelectRepeated(key, new SelectorSpec(SelectorSource.Board, SelectorSide.Enemy, includeHeroes: heroes,
                cardType: heroes ? (CardType?)null : CardType.MINION, groupKey: key, excludeEarlierPicks: different,
                ifEmpty: EmptySelectorAction.StopRecipe), hits, AtChosen((game, me, source, chosen) => Damage(source, (ICharacter)chosen, damage)));

        // What happens to the character picked by the SelectEntityThenContinueTask before it.
        internal static ISimpleTask AtChosen(Action<Game, Controller, IEntity, IPlayable> run) => EffectContext.Task(ctx =>
        {
            if (ctx.LastChosenEntityId != 0)
                ctx.RunLegacy(Run((game, me, source, target, stack) => run(game, me, source, target)), ctx.LastChosenEntityId);
            return TaskState.COMPLETE;
        });
    }

    // Cards the player builds piece by piece.
    internal static class RemixCrafts
    {
        private static Minion[] Alive(Controller side) => side.BoardZone.Interactable.Where(m => !m.ToBeDestroyed).ToArray();

        private static ISimpleTask Do(Action<Game, Controller, IEntity> act) => Run((game, me, source, target, stack) => act(game, me, source));

        // Kazakus, Golem Shaper: the size, then two of the flowers, each in the version that size has.
        internal static void Golems(Remix2019Registrar R)
        {
            string[] sizes = { "BAR_079_m1", "BAR_079_m2", "BAR_079_m3" };
            string[][] flowers = new[] { "", "b", "c" }.Select(size => Enumerable.Range(4, 12).Select(part =>
                part < 10 || part == 11 || size == "" ? "BAR_079t" + part
                : part == 10 && size == "c" ? "bar_079t10c" : "BAR_079t" + part + size).ToArray()).ToArray();
            CraftOffers flower = (game, me, source, picks) =>
                ThreeOf(game, flowers[Array.IndexOf(sizes, picks[0].Id)], picks);
            R.Card(62588, "BAR_079", new Power { PowerTask = Craft("client/BAR_079/v1",
                (game, me, source, picks) => Deliver(me, source, GeneratedDefinitionRules.Crafted(picks[0], picks[1], picks[2])),
                (game, me, source, picks) => RemixIf.NoFourCostInDeck(source) ? sizes.Select(Cards.FromId).ToArray() : Array.Empty<Card>(),
                flower, flower) }, GlowsWhen(RemixIf.NoFourCostInDeck));
            R.Keep(63666, "BAR_079_m1");
            R.Keep(63667, "BAR_079_m2");
            R.Keep(63668, "BAR_079_m3");

            // Rush, Taunt, Divine Shield, Lifesteal, Stealth, Poisonous: the keyword is the whole part.
            for (int part = 4; part < 10; part++) R.Keep(63640 + part, "BAR_079t" + part);
            void Part(int dbf, string id, Action<Game, Controller, IEntity> act) => R.Card(dbf, id, new Power { PowerTask = Do(act) });
            void Vine(int dbf, string id, int size) => Part(dbf, id, (game, me, source) =>
            {
                foreach (var other in Mine(me).Where(m => m != source)) Buff(game, source, other, size, size);
            });
            Vine(63650, "BAR_079t10", 1);
            Vine(68234, "BAR_079t10b", 2);
            Vine(68235, "bar_079t10c", 4);
            Part(63651, "BAR_079t11", (game, me, source) =>
            {
                if (source is Minion self && !me.BoardZone.IsFull) Generic.Copy(me, source, self, Zone.PLAY);
            });
            // 0: every enemy minion.
            Minion[] Foes(Game game, Controller me, int count) =>
                count == 0 ? Alive(me.Opponent) : Some(game, Alive(me.Opponent), count);
            void Ice(int dbf, string id, int count) => Part(dbf, id, (game, me, source) =>
            {
                foreach (var foe in Foes(game, me, count)) foe.IsFrozen = true;
            });
            Ice(63652, "BAR_079t12", 1);
            Ice(71655, "BAR_079t12b", 2);
            Ice(71659, "BAR_079t12c", 0);
            void Fire(int dbf, string id, int count) => Part(dbf, id, (game, me, source) =>
            {
                foreach (var foe in Foes(game, me, count)) Damage(source, foe, 3);
            });
            Fire(63653, "BAR_079t13", 1);
            Fire(63654, "BAR_079t13b", 2);
            Fire(63656, "BAR_079t13c", 0);
            // The facts carry the keyword; its amount is in the text.
            void Royal(int dbf, string id, int amount) => R.Card(dbf, id, null, card => card.Tags[GameTag.SPELLPOWER] = amount);
            Royal(63657, "BAR_079t14", 1);
            Royal(63658, "BAR_079t14b", 2);
            Royal(63659, "BAR_079t14c", 4);
            void Lotus(int dbf, string id, int cards) => Part(dbf, id, (game, me, source) =>
            {
                for (int i = 0; i < cards; i++) Generic.Draw(me);
            });
            Lotus(63660, "BAR_079t15", 1);
            Lotus(63661, "BAR_079t15b", 2);
            Lotus(63662, "BAR_079t15c", 4);
        }

        // Mixologist: Kazakus' 1-Cost potion, brewed from two of its nine ingredients.
        internal static void Mixologist(Remix2019Registrar R)
        {
            CraftOffers ingredient = (game, me, source, picks) => ThreeOf(game, AyaLotusKingpin.Ingredients, picks);
            R.Card(106374, "VAC_523", new Power { PowerTask = Craft("client/VAC_523/v1",
                (game, me, source, picks) => Deliver(me, source, GeneratedDefinitionRules.Potion(picks[0], picks[1], "VAC_523t")),
                ingredient, ingredient) });
            R.Keep(109439, "VAC_523t");
        }

        // Ignis, the Eternal Flame: the weapon, then two of the Titans' gifts, each in the version that weapon has.
        internal static void Ignis(Remix2019Registrar R, Func<IPlayable, bool> forged)
        {
            string[] weapons = { "TTN_060t", "TTN_060t1", "TTN_060t2" };
            string[] sized = { "7", "8", "10", "12", "13" };
            string[][] gifts = new[] { "", "t", "t1" }.Select(size => new[] { "3", "4", "5", "6", "7", "8", "9", "10", "12", "13" }
                .Select(gift => "TTN_060t" + gift + (sized.Contains(gift) ? size : "")).ToArray()).ToArray();
            CraftOffers gift = (game, me, source, picks) => ThreeOf(game, gifts[Array.IndexOf(weapons, picks[0].Id)], picks);
            R.Card(98520, "TTN_751", new Power { PowerTask = Craft("client/TTN_751/v1",
                (game, me, source, picks) => Deliver(me, source, GeneratedDefinitionRules.Crafted(picks[0], picks[1], picks[2])),
                (game, me, source, picks) => forged((IPlayable)source) ? weapons.Select(Cards.FromId).ToArray() : Array.Empty<Card>(),
                gift, gift) }, GlowsWhen(forged));
            R.Keep(96479, "TTN_060t");
            R.Keep(96480, "TTN_060t1");
            R.Keep(96481, "TTN_060t2");

            R.Keep(96486, "TTN_060t3");  // Poisonous
            R.Keep(96488, "TTN_060t4");  // Lifesteal
            R.Keep(96489, "TTN_060t5");  // Windfury
            R.Card(96490, "TTN_060t6", null, card => card.Tags[CombatRules.Cleave] = 1);
            // Gladiator's Longbow says the same.
            R.Card(100075, "TTN_060t9", new Power { Trigger = Cards.FromId("DS1_188").Power.Trigger });
            void Swing(int dbf, string id, Action<Game, Controller, IEntity> act) => R.Card(dbf, id, new Power
            {
                Trigger = new Trigger(TriggerType.AFTER_ATTACK) { TriggerSource = TriggerSource.HERO, SingleTask = Do(act) }
            });
            var sizes = new[]
            {
                (Chill: (96491, "TTN_060t7"), Light: (96492, "TTN_060t8"), Genius: (100079, "TTN_060t10"), Pain: (100085, "TTN_060t12"), Wisdom: (100090, "TTN_060t13")),
                (Chill: (100088, "TTN_060t7t"), Light: (100077, "TTN_060t8t"), Genius: (100080, "TTN_060t10t"), Pain: (100086, "TTN_060t12t"), Wisdom: (100091, "TTN_060t13t")),
                (Chill: (100089, "TTN_060t7t1"), Light: (100078, "TTN_060t8t1"), Genius: (100081, "TTN_060t10t1"), Pain: (100087, "TTN_060t12t1"), Wisdom: (100092, "TTN_060t13t1"))
            };
            for (int size = 0; size < sizes.Length; size++)
            {
                int cards = size + 1, amount = 1 << size, wounds = 2 * cards, armor = 2 << size, cost = 2 << size;
                var (chill, light, genius, pain, wisdom) = sizes[size];
                R.Card(chill.Item1, chill.Item2, new Power { DeathrattleTask = Do((game, me, source) =>
                {
                    foreach (var foe in Alive(me.Opponent).Cast<ICharacter>().Append(me.Opponent.Hero)) Damage(source, foe, amount);
                }) });
                Swing(light.Item1, light.Item2, (game, me, source) => me.Hero.GainArmor((IPlayable)source, armor));
                Swing(genius.Item1, genius.Item2, (game, me, source) =>
                {
                    var pool = Remix2019.Pool(game, source, c => IsMinion(c) && c.Cost == cost);
                    if (pool.Length > 0) Summon(game, me, source, Pick(game, pool));
                });
                R.Card(pain.Item1, pain.Item2, new Power { PowerTask = Run((game, me, source, target, stack) =>
                {
                    if (target is ICharacter struck) Damage(source, struck, wounds);
                }) }, Needs(PlayReq.REQ_TARGET_IF_AVAILABLE));
                Swing(wisdom.Item1, wisdom.Item2, (game, me, source) => { for (int i = 0; i < cards; i++) Generic.Draw(me); });
            }
        }

        // Kazakusan's Treasures. Each is another printing of one the engine already plays as a Treasure of an adventure, so it borrows
        // that one's behaviour. The rest of the official list has no such twin here (or its twin is a relic of the remix): not offered.
        private static readonly (int Dbf, string Id, string Twin)[] Treasures =
        {
            (75790, "ONY_005ta1", "NAX3_03"), (75791, "ONY_005ta2", "NAX11_04"), (75794, "ONY_005ta3", "GILA_508"),
            (75796, "ONY_005ta5", "GILA_410"), (75797, "ONY_005ta6", "GILA_804"), (75799, "ONY_005ta8", "LOEA_01"),
            (75854, "ONY_005ta9", "GILA_854"), (75801, "ONY_005ta10", "GILA_811"), (75802, "ONY_005ta11", "GILA_907"),
            (75821, "ONY_005tb4", "LOOTA_806"), (75829, "ONY_005tb12", "LOOTA_838"), (75830, "ONY_005tb13", "LOOTA_840"),
            (81895, "ONY_005tb14", "GILA_BOSS_35t"), (75831, "ONY_005tc1", "LOOTA_827"), (82089, "ONY_005tc5", "LOOTA_842a"),
            (82090, "ONY_005tc6", "LOOTA_842b")
        };

        // Five Treasures, one of three each time; two copies of each are the new deck.
        internal static void Kazakusan(Remix2019Registrar R, Func<IPlayable, bool> ready, Action<Card> more)
        {
            CraftOffers treasure = (game, me, source, picks) =>
                ready((IPlayable)source) ? ThreeOf(game, Treasures.Select(t => t.Id), picks) : Array.Empty<Card>();
            R.Card(71684, "ONY_005", new Power { PowerTask = Craft("client/ONY_005/v1", (game, me, source, picks) =>
            {
                foreach (var card in me.DeckZone.ToArray()) me.SetasideZone.Add(me.DeckZone.Remove(card));
                foreach (var pick in picks.Concat(picks))
                    if (!me.DeckZone.IsFull)
                        Generic.ShuffleIntoDeck(me, source, Entity.FromCard(me, pick, creator: source), replaces: true);
            }, Enumerable.Repeat(treasure, 5).ToArray()) }, more);
            foreach (var (dbf, id, twinId) in Treasures)
            {
                var twin = Cards.FromId(twinId);
                R.Card(dbf, id, id == "ONY_005tb13" // it resummons its own printing
                    ? new Power { DeathrattleTask = new SummonTask(id, SummonSide.DEATHRATTLE) } : twin.Power, card =>
                {
                    card.SetPlayRequirements(new System.Collections.Generic.Dictionary<PlayReq, int>(twin.PlayRequirements));
                    card.ConsumesHistory = twin.ConsumesHistory;
                });
            }
        }
    }
}
