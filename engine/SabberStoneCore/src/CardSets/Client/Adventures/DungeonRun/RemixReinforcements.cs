using System;
using System.Collections.Generic;
using System.Linq;
using SabberStoneCore.Actions;
using SabberStoneCore.Auras;
using SabberStoneCore.CardSets.Client.Sets;
using SabberStoneCore.Enchants;
using SabberStoneCore.Enums;
using SabberStoneCore.Model;
using SabberStoneCore.Model.Entities;
using SabberStoneCore.Tasks.SimpleTasks;
using SabberStoneCore.Triggers;

namespace SabberStoneCore.CardSets.Client.Adventures.DungeonRun
{
    /// <summary>The player's eleven heroes, then the bosses' ten villains.</summary>
    public enum ReinforcementKind
    {
        Illidan, Valeera, Jaina, Malfurion, Anduin, Thrall, Guldan, Garrosh, Rexxar, Uther, Arthas,
        Sharky, Sthara, Lanathel, Hagatha, Rafaam, Gnomenapper, Bazhial, Zaraam, Cyanigosa, Twins
    }

    // remix, the reinforcements (RunReinforcementRules says when they come): a hero of another class, or a villain, a side calls once a
    // fight. Each is worth a card of its Cost: a body and one thing it does as it enters, as it dies or while it stands. Like the chronos
    // (RemixChronos), each borrows the ids of client cards no run uses: a Hero Power for its circle beside the weapon and a minion for
    // itself. The plugin gives them their names, texts and art (NativeReinforcements).
    public static class RemixReinforcements
    {
        public const int Heroes = 11, Kinds = 21;
        // Corrupted Karl beside Corrupted George (the Evil Twins), and Lich Baz'hial once she has come back.
        public const string Karl = "TRLA_174", Risen = "TRLA_180";
        internal const int HeroAttack = 4, Copied = 2, Grown = 2, Healed = 8, Drawn = 3, Paid = 3, Armor = 6, Struck = 3, Burnt = 2;
        private const string ThisTurn = "EX1_570e", Ghoul = "ICC_900t", Imp = "GIL_191t", Frog = "hexfrog";
        private static readonly string[] Animals = { "NEW1_032", "NEW1_033", "NEW1_034" };

        private sealed class Row
        {
            internal int CallDbf, BodyDbf, Cost, Attack, Health;
            internal string Call, Body;
            internal bool Enters, Dies, Watches;
            internal GameTag[] Has;
            internal Race Race;
        }

        private static Row Of(int callDbf, string call, int bodyDbf, string body, int cost, int attack, int health, bool enters = false, bool dies = false,
            bool watches = false, Race race = Race.INVALID, params GameTag[] has) => new Row {
                CallDbf = callDbf, Call = call, BodyDbf = bodyDbf, Body = body, Cost = cost, Attack = attack, Health = health, Enters = enters, Dies = dies,
                Watches = watches, Race = race, Has = has };

        // By kind.
        private static readonly Row[] Rows = {
            Of(56005, "DALA_BOSS_26px", 51223, "TRLA_121", 6, 5, 3, enters: true, has: GameTag.CHARGE),
            Of(56007, "DALA_BOSS_31px", 51225, "TRLA_122", 4, 4, 3, enters: true, has: GameTag.STEALTH),
            Of(56010, "DALA_BOSS_35px", 51228, "TRLA_125", 6, 4, 4, enters: true),
            Of(56013, "DALA_BOSS_36px", 51230, "TRLA_127", 7, 3, 5, enters: true),
            Of(56014, "DALA_BOSS_37px", 51812, "TRLA_130", 6, 4, 5, enters: true),
            Of(56015, "DALA_BOSS_38px", 51823, "TRLA_134", 6, 3, 4, enters: true),
            Of(56018, "DALA_BOSS_40px", 51922, "TRLA_139", 6, 5, 5, enters: true),
            Of(56020, "DALA_BOSS_41px", 51927, "TRLA_144", 7, 5, 7, enters: true, has: GameTag.TAUNT),
            Of(56021, "DALA_BOSS_42px", 52040, "TRLA_148", 7, 4, 4, enters: true),
            Of(56023, "DALA_BOSS_44px", 52041, "TRLA_149", 7, 4, 5, dies: true, has: new[] { GameTag.TAUNT, GameTag.DIVINE_SHIELD }),
            Of(56025, "DALA_BOSS_45px", 52042, "TRLA_150", 8, 5, 5, enters: true),
            Of(56026, "DALA_BOSS_46px", 52044, "TRLA_152", 5, 5, 4, enters: true),
            Of(56028, "DALA_BOSS_49px", 52861, "TRLA_157", 5, 4, 4, watches: true),
            Of(56029, "DALA_BOSS_50px", 52843, "TRLA_156", 6, 4, 5, enters: true, has: GameTag.LIFESTEAL),
            Of(56030, "DALA_BOSS_52px", 52844, "TRLA_164", 6, 3, 4, enters: true),
            Of(56033, "DALA_BOSS_55px", 52885, "TRLA_159", 6, 4, 4, enters: true),
            Of(56034, "DALA_BOSS_59px", 52886, "TRLA_160", 6, 4, 4, enters: true, dies: true),
            Of(56035, "DALA_BOSS_60px", 52890, "TRLA_161", 6, 4, 4, dies: true),
            Of(56036, "DALA_BOSS_62px", 52904, "TRLA_165", 6, 3, 5, watches: true),
            Of(56037, "DALA_BOSS_63px", 52906, "TRLA_167", 7, 5, 5, enters: true, race: Race.DRAGON),
            Of(56256, "DALA_BOSS_64px", 52907, "TRLA_168", 8, 3, 4, enters: true, dies: true),
        };
        private static readonly Row KarlRow = Of(0, null, 52927, Karl, 4, 3, 5, has: GameTag.TAUNT), RisenRow = Of(0, null, 52971, Risen, 6, 4, 4);
        private static readonly Dictionary<string, ReinforcementKind> Calls = Enumerable.Range(0, Kinds).ToDictionary(k => Rows[k].Call, k => (ReinforcementKind)k, StringComparer.Ordinal);
        private static readonly HashSet<string> Borrowed = new HashSet<string>(Rows.SelectMany(r => new[] { r.Call, r.Body }).Concat(new[] { Karl, Risen }), StringComparer.Ordinal);

        /// <summary>The card of a reinforcement's circle, and the one of the minion that comes.</summary>
        public static string Call(ReinforcementKind kind) => Rows[(int)kind].Call;
        public static string Body(ReinforcementKind kind) => Rows[(int)kind].Body;

        public static bool IsHero(ReinforcementKind kind) => (int)kind < Heroes;

        /// <summary>The one "jaina" names, as a run and the fight's settings do; null: no such one.</summary>
        public static ReinforcementKind? Named(string key)
        {
            for (int k = 0; k < Kinds; k++)
                if (string.Equals(((ReinforcementKind)k).ToString(), key, StringComparison.OrdinalIgnoreCase)) return (ReinforcementKind)k;
            return null;
        }

        /// <summary>Any card a reinforcement borrows.</summary>
        public static bool IsOne(string cardId) => cardId != null && Borrowed.Contains(cardId);

        internal static bool IsCall(Card card, out ReinforcementKind kind) => Calls.TryGetValue(card.Id, out kind);

        internal static void Apply(Action<int, string, Action<Card>> register)
        {
            for (int k = 0; k < Kinds; k++)
            {
                var kind = (ReinforcementKind)k;
                Row row = Rows[k];
                register(row.CallDbf, row.Call, card => {
                    card.SetPrintedCost(row.Cost);
                    card.Tags.Remove(GameTag.TRIGGER_VISUAL);
                    // A borrowed passive Hero Power hides its numbers (HIDE_STATS): this one shows its Cost.
                    card.Tags.Remove(GameTag.HIDE_STATS);
                    card.Tags.Remove(GameTag.HIDE_COST);
                    card.Power = new Power { PowerTask = RemixKit.Run((game, me, source, target, stack) => Come(kind, game, me, source, target)) };
                    DungeonRunCards.Plain(card);
                });
                register(row.BodyDbf, row.Body, card => Dress(card, row, kind));
            }
            register(KarlRow.BodyDbf, Karl, card => {
                Dress(card, KarlRow, null);
                // Your other minions have Taunt.
                card.Power = new Power { Aura = new Aura(AuraType.BOARD_EXCEPT_SOURCE, Effects.TauntEff) };
                card.Tags[GameTag.AURA] = 1;
            });
            register(RisenRow.BodyDbf, Risen, card => Dress(card, RisenRow, null));
        }

        // The borrowed card's own keywords, minion type and targets go; the reinforcement has only its own.
        private static void Dress(Card card, Row row, ReinforcementKind? kind)
        {
            card.SetPrintedClass(CardClass.NEUTRAL);
            card.SetPrintedCost(row.Cost);
            card.SetPrintedStats(row.Attack, row.Health);
            card.SetPrintedRaces(row.Race);
            var keywords = new List<GameTag>(row.Has);
            if (kind != null && row.Enters) keywords.Add(GameTag.BATTLECRY);
            if (kind != null && row.Dies) keywords.Add(GameTag.DEATHRATTLE);
            if (kind != null && row.Watches) keywords.Add(GameTag.TRIGGER_VISUAL);
            card.SetPrintedKeywords(keywords.ToArray());
            card.Tags[GameTag.RARITY] = (int)Rarity.LEGENDARY;
            card.Tags[GameTag.ELITE] = 1;
            card.SetPlayRequirements(kind == ReinforcementKind.Arthas
                ? new Dictionary<PlayReq, int> { { PlayReq.REQ_TARGET_IF_AVAILABLE, 0 }, { PlayReq.REQ_MINION_TARGET, 0 }, { PlayReq.REQ_ENEMY_TARGET, 0 } }
                : new Dictionary<PlayReq, int>());
            var power = new Power();
            if (kind is ReinforcementKind one)
            {
                if (row.Enters) power.PowerTask = RemixKit.Run((game, me, source, target, stack) => Enter(one, game, me, source, target));
                if (row.Dies) power.DeathrattleTask = RemixKit.Run((game, me, source, target, stack) => Die(one, game, me, source));
                if (row.Watches) power.Trigger = Watch(one);
            }
            card.Power = power;
            DungeonRunCards.Plain(card);
        }

        // S'thara: whenever your opponent draws a card, 1 damage to them. Zaraam: +1/+1 whenever another friendly minion dies.
        private static Trigger Watch(ReinforcementKind kind) => kind == ReinforcementKind.Sthara
            ? new Trigger(TriggerType.DRAW) { TriggerSource = TriggerSource.ENEMY,
                SingleTask = RemixKit.Run((game, me, source, target, stack) => RemixKit.Damage(source, me.Opponent.Hero, 1)) }
            : new Trigger(TriggerType.DEATH) { TriggerSource = TriggerSource.FRIENDLY, SingleTask = RemixKit.Run((game, me, source, target, stack) => {
                if (target is Minion fallen && fallen != source && source is Minion lives && lives.Health > 0) RemixKit.Buff(game, source, lives, 1, 1);
            }) };

        /// <summary>What the call is aimed at (Arthas, and only with an enemy minion to aim at); null: nothing.</summary>
        internal static ICharacter[] Targets(ReinforcementKind kind, Controller me)
        {
            if (kind != ReinforcementKind.Arthas) return null;
            Minion[] foes = RemixKit.Foes(me).Where(m => !m.HasStealth && !m.IsImmune).ToArray();
            return foes.Length == 0 ? null : foes;
        }

        /// <summary>Whether what it does as it enters would do something now: the boss waits for that.</summary>
        internal static bool Worth(ReinforcementKind kind, Controller me)
        {
            switch (kind)
            {
                case ReinforcementKind.Sharky: return Hurt(me).Length > 0;
                case ReinforcementKind.Hagatha: case ReinforcementKind.Gnomenapper: case ReinforcementKind.Cyanigosa: case ReinforcementKind.Thrall: return RemixKit.Foes(me).Length > 0;
                default: return true;
            }
        }

        /// <summary>Whether the boss needs it now: what it does as it enters pays off, or the player's board threatens it or has
        /// outgrown its own. It is called once a fight, so the boss keeps it for that.</summary>
        internal static bool Needed(ReinforcementKind kind, Controller me)
        {
            if (!Worth(kind, me)) return false;
            Minion[] foes = RemixKit.Foes(me), mine = RemixKit.Mine(me);
            int threat = foes.Sum(m => m.AttackDamage) + me.Opponent.Hero.AttackDamage;
            if (threat * 2 >= me.Hero.Health + me.Hero.Armor) return true;
            if (foes.Length >= 2 && foes.Sum(Stats) >= mine.Sum(Stats) + 12) return true;
            switch (kind)
            {
                case ReinforcementKind.Sharky: return Strongest(Hurt(me)) is Minion hurt && (Stats(hurt) >= 8 || hurt.AttackDamage >= 5);
                case ReinforcementKind.Hagatha: return Strongest(foes) is Minion big && (Stats(big) >= 10 || big.AttackDamage >= 6);
                case ReinforcementKind.Gnomenapper: return foes.Average(Stats) >= 7;
                case ReinforcementKind.Cyanigosa: case ReinforcementKind.Thrall: return foes.Count(m => m.Health <= 2 && !m.HasDivineShield) >= 2 || foes.Length >= 4;
                case ReinforcementKind.Lanathel: return me.Hero.Damage >= 10 || me.Opponent.Hero.Health + me.Opponent.Hero.Armor <= 10;
                case ReinforcementKind.Sthara: return me.Opponent.DeckZone.Count >= 10;
                case ReinforcementKind.Zaraam: return mine.Length >= 3;
                case ReinforcementKind.Twins: return mine.Length >= 2;
                default: return false;
            }
        }

        private static int Stats(Minion m) => m.AttackDamage + m.Health;
        private static Minion[] Hurt(Controller me) => RemixKit.Foes(me).Where(m => m.Damage > 0).ToArray();
        private static Minion Strongest(IEnumerable<Minion> of) => of.OrderByDescending(m => m.AttackDamage + m.Health).ThenBy(m => m.OrderOfPlay).FirstOrDefault();
        private static Minion[] Others(Controller me, IEntity source) => RemixKit.Mine(me).Where(m => m != source && m.Health > 0 && !m.ToBeDestroyed).ToArray();

        // It comes in and does what it does, as if played. The twins come together: George after Karl, so his shields find him.
        private static void Come(ReinforcementKind kind, Game game, Controller me, IEntity source, IPlayable target)
        {
            if (kind == ReinforcementKind.Twins) RemixKit.Summon(game, me, source, Cards.FromId(Karl));
            Minion body = RemixKit.Summon(game, me, source, Cards.FromId(Body(kind)));
            if (body != null && Rows[(int)kind].Enters) Enter(kind, game, me, body, target);
        }

        private static void Enter(ReinforcementKind kind, Game game, Controller me, IEntity source, IPlayable target)
        {
            Minion[] foes = RemixKit.Foes(me), others = Others(me, source);
            switch (kind)
            {
                case ReinforcementKind.Illidan:
                    using (Fx("ReuseFX_BuffImpact_Shadow_Small_Super:1c29682013448ab4984625a466f3fa54", source, me.Hero))
                        RemixKit.Enchant(game, source, ThisTurn, me.Hero);
                    break;
                case ReinforcementKind.Valeera:
                    // remix 9.22 (the user: "hay que meter efectos para todos los héroes"): Galakrond the Nightmare's cards-to-hand.
                    using (Fx("Galakrond_Rogue_SpawnToHand_HeroPower:44cc12ab231d19c429148d50db6c128c", source))
                        foreach (Card seen in RemixKit.Some(game, me.Opponent.HandZone.Select(p => p.Card), Copied)) RemixKit.AddToHand(me, source, seen);
                    break;
                case ReinforcementKind.Jaina:
                    using (Fx("ReuseFX_Frost_Missile_Snowball_Medium_Fast_Super_Simultaneous:4fecda861d7d78b4186c3a3c3091c1e5", source, foes))
                        foreach (Minion foe in foes) game.Facts.Freeze(foe, source);
                    break;
                case ReinforcementKind.Malfurion:
                    using (Fx("ReuseFX_BuffImpact_Nature_Small_Super:1d0b96db4bddf0545b248f78b419d290", source, others))
                        foreach (Minion friend in others) RemixKit.Buff(game, source, friend, Grown, Grown);
                    break;
                case ReinforcementKind.Anduin:
                    var hurt = others.Cast<ICharacter>().Prepend(me.Hero).ToArray();
                    using (Fx("ReuseFX_Holy_BuffImpact_Heal_Small_Super:98a6ddb5b34da2a419a16dcab9a2ef2c", source, hurt)) HealingRules.Heal((IPlayable)source, hurt, Healed);
                    break;
                case ReinforcementKind.Thrall:
                    // remix 9.24 (the user: with his wolves he was too much like Rexxar): a Lightning Storm, 2 or 3 to each.
                    using (Fx("ReuseFX_Lightning_Missile_Bolt_Small_Super_Simultaneous:4e176ec954bdc6f4bb7494e521d35c8a", source, foes))
                        foreach (Minion foe in foes) RemixKit.Damage(source, foe, 2 + DungeonRunCards.Pick(game, 2));
                    break;
                case ReinforcementKind.Guldan:
                    for (int i = 0; i < Drawn; i++) Generic.Draw(me);
                    using (Fx("ReuseFX_BuffImpact_Shadow_Small_Super:1c29682013448ab4984625a466f3fa54", source, me.Hero)) RemixKit.Damage(source, me.Hero, Paid);
                    break;
                case ReinforcementKind.Garrosh:
                    using (Fx("ReuseFX_Physical_BuffImpact_Armor_Super_SourceHero:bf7e3e26888c9d94894b6d54a3ac6ba6", source, me.Hero)) me.Hero.GainArmor((IPlayable)source, Armor);
                    break;
                case ReinforcementKind.Rexxar:
                    // remix 9.23 (the user): one at each side of him.
                    RemixKit.SummonBeside(game, me, source, RemixKit.Some(game, Animals, 2).Select(Cards.FromId).ToArray());
                    break;
                case ReinforcementKind.Arthas:
                    if (target is Minion doomed) Slay(source, doomed);
                    RemixKit.Summon(game, me, source, Cards.FromId(Ghoul));
                    break;
                case ReinforcementKind.Sharky:
                    if (Strongest(Hurt(me)) is Minion bitten) Slay(source, bitten);
                    break;
                case ReinforcementKind.Lanathel:
                    using (Fx("ReuseFX_Shadow_Missile_Blast_Small_Super_Simultaneous:e39b07044149c034d9b1d70182afe5b0", source, me.Opponent.Hero)) RemixKit.Damage(source, me.Opponent.Hero, Struck);
                    break;
                case ReinforcementKind.Hagatha:
                    if (Strongest(foes) is Minion cursed)
                        using (Fx("ReuseFX_TransformImpact_Minion_Arcane_Super:440eed6d453960b49bad9e13d81151f4", source, cursed))
                            Generic.TransformBlock(cursed.Controller, Cards.FromId(Frog), cursed);
                    break;
                case ReinforcementKind.Rafaam:
                    // remix 9.20 (the user: he did nothing for his mana): three 2/1 Imps with Rush, so the call acts the turn it comes.
                    for (int i = 0; i < 3; i++)
                        RemixKit.Summon(game, me, source, Cards.FromId(Imp), imp => { RemixKit.Buff(game, source, imp, 1, 0); RemixKit.GainRush(imp); });
                    break;
                case ReinforcementKind.Gnomenapper:
                    if (foes.Length > 0) Bag(source, RemixKit.Pick(game, foes));
                    break;
                case ReinforcementKind.Cyanigosa:
                    using (Fx("ReuseFX_Arcane_Missile_PurpleLightning_Super_Simultaneous:a40e6c32f4253314db432d7808a092de", source, foes))
                        foreach (Minion foe in foes) RemixKit.Damage(source, foe, Burnt);
                    break;
                case ReinforcementKind.Twins:
                    using (Fx(Holy, source, others)) foreach (Minion friend in others) friend.HasDivineShield = true;
                    break;
            }
        }

        private const string Holy = "ReuseFX_BuffImpact_HolyLight_Heal_Large_Super_WithIdle:5cf69a120464ec246bc7e14056fc11bc";

        private static void Slay(IEntity source, Minion target)
        {
            using (Fx("ReuseFX_Shadow_Missile_Blast_Small_Super_Simultaneous:e39b07044149c034d9b1d70182afe5b0", source, target)) target.Destroy();
        }

        // The minion leaves the board, and the Gnomenapper keeps which one it was (its dbf id): a fresh one comes back when he dies.
        private static void Bag(IEntity source, Minion stolen)
        {
            Controller owner = stolen.Controller;
            ((IPlayable)source)[GameTag.TAG_SCRIPT_DATA_NUM_1] = stolen.Card.AssetId;
            // remix 9.22 (the user: he bags it with no effect): Gigafin's swallow on it as it goes.
            using (Fx("TSCFX_Gigafin_Swallow_Impact_Super:3dde71c3254a90a48a942dfd171b7727", source, stolen))
                owner.SetasideZone.Add(owner.BoardZone.Remove(stolen));
        }

        private static void Die(ReinforcementKind kind, Game game, Controller me, IEntity source)
        {
            switch (kind)
            {
                case ReinforcementKind.Uther:
                    Minion[] left = Others(me, source);
                    using (Fx(Holy, source, left)) foreach (Minion friend in left) friend.HasDivineShield = true;
                    break;
                case ReinforcementKind.Gnomenapper:
                    int stolen = ((IPlayable)source)[GameTag.TAG_SCRIPT_DATA_NUM_1];
                    if (stolen > 0) RemixKit.Summon(game, me.Opponent, source, Cards.FromAssetId(stolen));
                    break;
                case ReinforcementKind.Bazhial:
                    RemixKit.Summon(game, me, source, Cards.FromId(Risen));
                    break;
                case ReinforcementKind.Twins:
                    foreach (Minion friend in Others(me, source)) friend.HasDivineShield = false;
                    break;
            }
        }

        private static IDisposable Fx(string prefab, IEntity source, params IEntity[] targets) => CompanionFx.Open(prefab, source, targets);
    }
}
