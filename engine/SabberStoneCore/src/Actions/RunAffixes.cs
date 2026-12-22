using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using System.Runtime.CompilerServices;
using SabberStoneCore.Auras;
using SabberStoneCore.Conditions;
using SabberStoneCore.Enchants;
using SabberStoneCore.Enums;
using SabberStoneCore.Model;
using SabberStoneCore.Model.Entities;
using SabberStoneCore.Tasks;
using SabberStoneCore.Tasks.SimpleTasks;
using SabberStoneCore.Triggers;

namespace SabberStoneCore.Actions
{
    /// <summary>
    /// Run affixes (SoloStone remix): keywords, stats and small effects a run grants a card id for the rest of the run. Every
    /// copy of the card in the run deck plays as one variant card (<see cref="Apply"/>): the card's own definition with the
    /// affixes' tags and powers added. The variant keeps the card's id and database id, so the client shows the card it knows
    /// and reads the new keywords from the entity's tags. Cards made during a fight from the plain id (a Twinspell copy, the
    /// copy a "Deathrattle: summon a copy" summons, a Replication copy, a Discover offer) are the plain card: affixes never
    /// chain into more affixed cards.
    /// <para>
    /// Numeric affixes stack (a card can hold "cost-1" twice); every other affix is held once. <see cref="CanTake"/> reads
    /// what the card already holds: the effective cost and attack decide whether an affix means something and is safe.
    /// </para>
    /// </summary>
    public static class RunAffixes
    {
        private sealed class Affix
        {
            public readonly string Id;
            public readonly bool Stacks;
            public readonly CardType[] Types;
            public Affix(string id, bool stacks, params CardType[] types) { Id = id; Stacks = stacks; Types = types; }
        }

        private const CardType M = CardType.MINION, W = CardType.WEAPON, S = CardType.SPELL;

        private static readonly Affix[] Catalog = {
            // Keywords: held once, never on a card that has them printed.
            new Affix("taunt", false, M),
            new Affix("rush", false, M),
            new Affix("lifesteal", false, M, W, S),
            new Affix("elusive", false, M),
            new Affix("divine-shield", false, M),
            new Affix("windfury", false, M, W),
            new Affix("poisonous", false, M, W),
            new Affix("stealth", false, M),
            new Affix("reborn", false, M),
            new Affix("mega-windfury", false, M),
            new Affix("deathrattle-copy", false, M),
            new Affix("battlecry-discover", false, M),
            new Affix("immune-attacking", false, W),
            new Affix("echo", false, S),
            new Affix("twinspell", false, S),
            // Numbers: they stack.
            new Affix("spell-damage", true, M),
            new Affix("empowered", true, M),
            new Affix("cost-1", true, M, S),
            new Affix("cost-2", true, M, S),
            new Affix("durability", true, W),
            new Affix("veteran", true, M),
            new Affix("reinforced", true, M),
            new Affix("sharpened", true, M, W),
            // Effects: held once.
            new Affix("fortified", false, M, W, S),
            new Affix("last-gift", false, M),
            new Affix("scholar", false, M),
            new Affix("apprentice", false, M),
            new Affix("recycling", false, M),
            new Affix("vengeance", false, M),
            new Affix("parasite", false, M),
            new Affix("spellforged", false, M),
            new Affix("bloodforged", false, M),
            new Affix("necromancer", false, M),
            new Affix("repairing", false, W),
            new Affix("executioner", false, W),
            new Affix("soulbound", false, W),
            new Affix("arcane-blade", false, W),
            new Affix("potent", false, S),
            new Affix("overcharged", false, S),
            new Affix("resourceful", false, S),
            new Affix("refund", false, S),
            new Affix("replication", false, S),
            // remix.8, legendary.
            new Affix("echo-infinite", false, M),
            new Affix("multiplier", false, M),
            new Affix("legacy", false, M),
            new Affix("evolution", false, M),
            new Affix("soul-collector", false, M),
            new Affix("domination", false, M),
            new Affix("immortal-soul", false, M),
            new Affix("eternal", false, W),
            new Affix("soul-steal", false, W),
            new Affix("devourer", false, W),
            new Affix("eternal-knowledge", false, S),
            new Affix("arcane-mastery", false, S),
            // remix.8, mythic.
            new Affix("cost-0", false, M, W, S),
            new Affix("swarm", false, M),
            new Affix("boomerang", false, M),
            new Affix("genesis", false, M),
            new Affix("reincarnation", false, M),
            // remix 8.19, the smithy's marks (never rolled: no pool lists them). "innate": the card starts in
            // the opening hand (Game.BeginShuffle, RaiseInnate). "lightened": costs (1) less, the "+" never doubles it;
            // remix 8.54: it stacks, one per time the smithy lightened the copy.
            // remix 9.23 (the user: "no me deja hacer lighten a cariel"): a hero card or a location takes them too, as neither
            // mark touches how the card plays.
            new Affix("innate", false, M, W, S, CardType.HERO, CardType.LOCATION),
            new Affix("lightened", true, M, W, S, CardType.HERO, CardType.LOCATION),
        };

        /// <summary>remix 8.19: whether the card is a run variant marked "innate" (it starts in its player's opening hand).</summary>
        public static bool IsInnate(Card card) => HeldBy(card).Contains("innate");

        /// <summary>Every affix id the engine can apply.</summary>
        public static IReadOnlyList<string> Known { get; } = Array.AsReadOnly(Catalog.Select(a => a.Id).ToArray());

        /// <summary>Whether a card can hold the affix more than once.</summary>
        public static bool Stacks(string affix) => Find(affix)?.Stacks ?? false;

        /// <summary>The affix ids the card already has as printed (a Battlecry or Deathrattle card already has that keyword, so
        /// "Battlecry: Discover" and "Deathrattle: summon a copy" count as present). A printed keyword is never given again; a
        /// printed number ("spell-damage") is listed for the deck bias but still stacks.</summary>
        public static IReadOnlyList<string> Native(Card card)
        {
            if (card == null) throw new ArgumentNullException(nameof(card));
            var native = new List<string>();
            void If(bool has, string id) { if (has) native.Add(id); }
            If(card[GameTag.TAUNT] > 0, "taunt");
            If(card[GameTag.RUSH] > 0 || card[GameTag.CHARGE] > 0, "rush");
            If(card[GameTag.LIFESTEAL] > 0, "lifesteal");
            If(card[GameTag.SPELLPOWER] > 0, "spell-damage");
            If(card[GameTag.CANT_BE_TARGETED_BY_SPELLS] > 0 || card[GameTag.CANT_BE_TARGETED_BY_HERO_POWERS] > 0, "elusive");
            If(card[GameTag.DIVINE_SHIELD] > 0, "divine-shield");
            If(card[GameTag.WINDFURY] > 0, "windfury");
            If(card[GameTag.POISONOUS] > 0, "poisonous");
            If(card[GameTag.STEALTH] > 0, "stealth");
            If(card[GameTag.REBORN] > 0, "reborn");
            If(card[GameTag.MEGA_WINDFURY] > 0, "mega-windfury");
            If(card[GameTag.DEATHRATTLE] > 0, "deathrattle-copy");
            If(card[GameTag.BATTLECRY] > 0, "battlecry-discover");
            If(card[GameTag.IMMUNE_WHILE_ATTACKING] > 0, "immune-attacking");
            If(card[GameTag.ECHO] > 0, "echo");
            If(card[GameTag.TWINSPELL] > 0, "twinspell");
            return native;
        }

        /// <summary>The card's cost after the cost affixes it holds (never below 0).</summary>
        public static int EffectiveCost(Card card, IEnumerable<string> held)
        {
            var list = held as ICollection<string> ?? (held ?? Enumerable.Empty<string>()).ToList();
            if (list.Contains("cost-0")) return 0;
            return Math.Max(0, card.Cost - list.Count(a => a == "cost-1" || a == "lightened") - 2 * list.Count(a => a == "cost-2"));
        }

        /// <summary>The card's attack after the attack affixes it holds.</summary>
        public static int EffectiveAttack(Card card, IEnumerable<string> held)
        {
            var list = held as ICollection<string> ?? (held ?? Enumerable.Empty<string>()).ToList();
            return card[GameTag.ATK] + list.Count(a => a == "sharpened" || a == "veteran");
        }

        /// <summary>Whether the affix can be given to the card on top of the affixes it already holds:
        /// <list type="bullet">
        /// <item>compatible: an affix of the card's type, not a keyword printed on the card or already held (numbers stack);</item>
        /// <item>effective: it means something for the card (attack for Windfury, Poisonous and minion Lifesteal, a damage spell
        /// for spell Lifesteal and the spell-damage boosts, enough cost left for a cost affix);</item>
        /// <item>safe: no Echo on a spell that costs 0, no cost affix that brings an Echo spell to 0, nothing that adds a
        /// trigger to a card whose own trigger works outside play, no aura on a weapon that has one.</item>
        /// </list></summary>
        public static bool CanTake(Card card, IReadOnlyCollection<string> held, string affix)
        {
            if (card == null) throw new ArgumentNullException(nameof(card));
            held = held ?? Array.Empty<string>();
            Affix entry = Find(affix);
            if (entry == null || !entry.Types.Contains(card.Type)) return false;
            if (!entry.Stacks && (held.Contains(affix) || Native(card).Contains(affix))) return false;

            bool special = card.IsSecret || card.IsQuest || card[GameTag.SIDEQUEST] > 0 || card.ChooseOne;
            bool castable = !special && card.Power?.PowerTask != null;
            bool damageSpell = castable && card.IsAffectedBySpellDamage;
            bool echo = card[GameTag.ECHO] > 0 || held.Contains("echo");
            int cost = EffectiveCost(card, held), attack = EffectiveAttack(card, held);
            switch (affix)
            {
                case "lifesteal": return card.Type == S ? damageSpell : attack > 0;
                case "windfury": return attack > 0 && card[GameTag.MEGA_WINDFURY] == 0 && !held.Contains("mega-windfury");
                case "mega-windfury":
                case "poisonous":
                case "parasite": return attack > 0 && TriggerFree(card, affix);
                case "cost-1":
                case "lightened": return cost >= 1 && (!echo || cost - 1 >= 1);
                case "cost-2": return cost >= 2 && (!echo || cost - 2 >= 1);
                case "battlecry-discover":
                case "scholar": return !card.ChooseOne;
                case "fortified": return card.Type == S ? castable : !card.ChooseOne;
                case "echo": return castable && cost >= 1 && !held.Contains("eternal-knowledge");
                // remix.8.
                case "cost-0": return cost >= 1 && !echo;
                case "multiplier":
                case "soul-collector":
                case "domination": return attack > 0 && TriggerFree(card, affix);
                case "echo-infinite":
                case "genesis": return !card.ChooseOne;
                case "eternal-knowledge": return castable && cost >= 1 && !echo;
                case "arcane-mastery": return castable;
                case "durability": return !held.Contains("eternal");
                case "soul-steal":
                case "devourer":
                case "swarm":
                case "boomerang": return TriggerFree(card, affix);
                case "twinspell":
                case "resourceful":
                case "refund":
                case "replication": return castable;
                case "potent":
                case "overcharged": return damageSpell;
                case "arcane-blade": return card.Power?.Aura == null;
                case "immune-attacking":
                case "vengeance":
                case "spellforged":
                case "bloodforged":
                case "necromancer":
                case "repairing": return TriggerFree(card, affix) && !held.Contains("eternal");
                case "executioner": return TriggerFree(card, affix);
                default: return true;
            }
        }

        /// <summary>The card with the affixes added (in order, a stacking affix as many times as listed), or the card itself
        /// when there are none. Throws for an affix the card cannot take on top of the ones before it (<see cref="CanTake"/>).</summary>
        public static Card Apply(Card original, IEnumerable<string> affixes) => Apply(original, affixes, null);

        /// <summary>The card with the affixes added and what its persistent affixes grew over the run (affix -> count; see
        /// <see cref="Growth"/>).</summary>
        public static Card Apply(Card original, IEnumerable<string> affixes, IReadOnlyDictionary<string, int> growth) =>
            Apply(original, affixes, growth, null, false);

        /// <summary>remix 8.15: with <paramref name="plus"/>, every affix in its "+" version (<see cref="PlusRules"/>), as a golden
        /// copy of a triple merge plays them (the run makes it golden after: <see cref="Golden"/>).</summary>
        public static Card Apply(Card original, IEnumerable<string> affixes, IReadOnlyDictionary<string, int> growth, bool plus) =>
            Apply(original, affixes, growth, null, plus);

        /// <summary>remix 8.29, the Echoes set's bonus: the on-play (Battlecry) and Deathrattle affixes of <see cref="EchoAffixes"/>
        /// play their "+" version (what a golden copy gives them) on a card that is not golden; every other affix stays as it is.
        /// With <paramref name="plus"/> as well, the plus wins (golden copies already play every affix so).</summary>
        public static Card Apply(Card original, IEnumerable<string> affixes, IReadOnlyDictionary<string, int> growth, bool plus, bool echoes) =>
            Apply(original, affixes, growth, null, plus, echoes);

        /// <summary>The affixes the Echoes set's bonus plays in their "+" version: the ones that add a Battlecry or a Deathrattle.</summary>
        public static readonly IReadOnlyCollection<string> EchoAffixes = new HashSet<string>(StringComparer.Ordinal) {
            "fortified", "scholar", "battlecry-discover", "resourceful", "refund", "replication", "arcane-mastery",
            "last-gift", "apprentice", "recycling", "soulbound", "deathrattle-copy" };

        /// <summary>The "+" version of every affix (remix 8.15; the golden copy of a triple merge plays its affixes so; the user
        /// approved the minion table in remix.8.3, the rest is ours and fits it). One place, by affix:
        /// <list type="bullet">
        /// <item>numbers double: Spell Damage, the cost affixes, Armor, the +Attack and +X/+X of the effects, a spell's own Spell
        /// Damage, the cards drawn or copied, the mana refunded, what a persistent affix grows;</item>
        /// <item>a minion's keyword steps up: Windfury to Mega-Windfury, Mega-Windfury also Immune while attacking, Rush to Charge,
        /// Taunt also Divine Shield, Divine Shield and Stealth come back at the end of your turn, Poisonous also Rush, Reborn twice,
        /// Lifesteal also Taunt, Elusive also Stealth;</item>
        /// <item>a weapon's or spell's keyword (and Eternal) with no step of its own: a weapon +1 Attack, a spell costs (1) less;</item>
        /// <item>what the golden copy already does twice stays as it is: a golden minion's Battlecry and Deathrattle go off twice
        /// (so do the affixes that live there: a golden minion with a Battlecry plays its on-play affixes twice), a golden
        /// minion's or weapon's Attack, Health and Durability are doubled (Veteran, Reinforced, Sharpened, Sturdy);</item>
        /// <item>the legendary and mythic: Infinite Echo's copy costs no more each time, Multiplier summons 2, Domination's minion
        /// also +1/+1, Boomerang costs (1) less each time it comes back, Swarm's copies +1/+1, Free also draws a card;
        /// Genesis and Reincarnation stay (to be decided with the user: Reincarnation already summons 4 from a golden copy).</item>
        /// </list></summary>
        public static string PlusRules => "remix 8.15";

        // runId: the run's card id a persistent affix records its growth under (a carried form records under the card the run
        // holds, CarryOver); null: the card's own id. plus: the affixes' "+" versions (PlusRules).
        private static Card Apply(Card original, IEnumerable<string> affixes, IReadOnlyDictionary<string, int> growth, string runId, bool plus, bool echoes = false)
        {
            if (original == null) throw new ArgumentNullException(nameof(original));
            string recordId = runId ?? original.Id;
            var list = (affixes ?? Enumerable.Empty<string>()).ToList();
            if (list.Count == 0) return original;
            for (int i = 0; i < list.Count; i++)
                if (!CanTake(original, list.Take(i).ToList(), list[i]))
                    throw new ArgumentException(original.Id + " cannot take the affix " + list[i]);

            var tags = new Dictionary<GameTag, int>(original.Tags);
            tags.Remove(GameTag.CARDNAME);
            tags.Remove(GameTag.CARDTEXT);
            int Get(GameTag tag) => tags.TryGetValue(tag, out int v) ? v : 0;
            void Add(GameTag tag, int amount) => tags[tag] = Math.Max(0, Get(tag) + amount);

            Power power = original.Power == null ? new Power() : (Power)MemberwiseCloneMethod.Invoke(original.Power, null);
            var triggers = new List<Trigger>();
            var onPlay = new List<ISimpleTask>();
            var deathrattle = new List<ISimpleTask>();
            int boost = 0;
            // "+": numbers twice (k); an on-play effect twice unless a golden minion's Battlecry already plays it twice (kp).
            int k = plus ? 2 : 1;
            bool battlecry = original.Type == M && (original[GameTag.BATTLECRY] > 0 || list.Contains("scholar") || list.Contains("battlecry-discover"));
            int kp = plus && !battlecry ? 2 : 1;
            // Echoes (remix 8.29): no golden copy to play the Battlecry or Deathrattle twice, so the affix's own effect does.
            bool echo = echoes && !plus && original.Type != W;
            if (echo && original.Type == M) kp = 2;
            int kd = echo ? 2 : 1;
            bool minion = original.Type == M;
            // A trigger the "+" adds joins the card's own only when that is safe (TriggerFree); else the affix stays as it is.
            bool PlusTrigger(string affix) => plus && TriggerFree(original, affix);
            // A keyword with no step of its own: a weapon +1 Attack, a spell costs (1) less.
            void Fallback()
            {
                if (!plus) return;
                if (original.Type == W) Add(GameTag.ATK, 1);
                else if (original.Type == S) Add(GameTag.COST, -1);
            }
            ISimpleTask Times(int n, Func<ISimpleTask> task) => n == 1 ? task() : StateTaskList.Chain(Enumerable.Range(0, n).Select(_ => task()).ToArray());
            foreach (string affix in list)
                switch (affix)
                {
                    case "taunt": tags[GameTag.TAUNT] = 1; if (plus) tags[GameTag.DIVINE_SHIELD] = 1; break;
                    case "rush": tags[GameTag.RUSH] = 1; if (plus) tags[GameTag.CHARGE] = 1; break;
                    case "lifesteal":
                        tags[GameTag.LIFESTEAL] = 1;
                        if (plus && minion) tags[GameTag.TAUNT] = 1; else Fallback();
                        break;
                    case "elusive":
                        tags[GameTag.CANT_BE_TARGETED_BY_SPELLS] = 1; tags[GameTag.CANT_BE_TARGETED_BY_HERO_POWERS] = 1;
                        if (plus) tags[GameTag.STEALTH] = 1;
                        break;
                    case "divine-shield":
                        tags[GameTag.DIVINE_SHIELD] = 1;
                        if (PlusTrigger(affix)) triggers.Add(new Trigger(TriggerType.TURN_END) { SingleTask = new SetGameTagTask(GameTag.DIVINE_SHIELD, 1, EntityType.SOURCE) });
                        break;
                    case "windfury":
                        tags[GameTag.WINDFURY] = 1;
                        if (plus && minion) tags[GameTag.MEGA_WINDFURY] = 1; else Fallback();
                        break;
                    case "poisonous":
                        tags[GameTag.POISONOUS] = 1;
                        if (plus && minion) { if (Get(GameTag.CHARGE) == 0) tags[GameTag.RUSH] = 1; } else Fallback();
                        break;
                    case "stealth":
                        tags[GameTag.STEALTH] = 1;
                        if (PlusTrigger(affix)) triggers.Add(new Trigger(TriggerType.TURN_END) { SingleTask = new SetGameTagTask(GameTag.STEALTH, 1, EntityType.SOURCE) });
                        break;
                    case "reborn":
                        tags[GameTag.REBORN] = 1;
                        // "+": the reborn copy comes back once more (RebornAgainTask, once per entity).
                        if (plus) { tags[GameTag.DEATHRATTLE] = 1; deathrattle.Add(new RebornAgainTask()); }
                        break;
                    case "mega-windfury":
                        tags[GameTag.MEGA_WINDFURY] = 1; tags[GameTag.WINDFURY] = 1;
                        if (plus) tags[GameTag.IMMUNE_WHILE_ATTACKING] = 1;
                        break;
                    case "immune-attacking":
                        // As Gladiator's Longbow (DS1_188): when the hero attacks, its enchantment DS1_188e makes it Immune.
                        tags[GameTag.IMMUNE_WHILE_ATTACKING] = 1;
                        triggers.Add(new Trigger(TriggerType.TARGET) {
                            TriggerSource = TriggerSource.HERO, SingleTask = new AddEnchantmentTask("DS1_188e", EntityType.HERO) });
                        Fallback();
                        break;
                    case "echo": tags[GameTag.ECHO] = 1; Fallback(); break;
                    case "twinspell":
                        // The engine's own Twinspell: casting it adds TWINSPELL_COPY to the hand, here the plain card.
                        tags[GameTag.TWINSPELL] = 1;
                        tags[GameTag.TWINSPELL_COPY] = original.AssetId;
                        Fallback();
                        break;
                    // A golden minion's Deathrattle and Battlecry already go off twice.
                    case "deathrattle-copy":
                        tags[GameTag.DEATHRATTLE] = 1;
                        deathrattle.Add(Times(kd, () => new SummonTask(original.Id, SummonSide.DEATHRATTLE)));
                        break;
                    case "battlecry-discover":
                        tags[GameTag.BATTLECRY] = 1;
                        onPlay.Add(Times(echo ? 2 : 1, () => new DiscoverTask()));
                        break;

                    case "spell-damage": Add(GameTag.SPELLPOWER, k); break;
                    case "empowered": Add(GameTag.SPELLPOWER, 2 * k); break;
                    case "cost-1": Add(GameTag.COST, -k); break;
                    case "cost-2": Add(GameTag.COST, -2 * k); break;
                    // A golden minion's or weapon's Attack, Health and Durability are doubled with these in them.
                    case "durability": Add(GameTag.DURABILITY, 1); break;
                    case "veteran": Add(GameTag.ATK, 1); Add(GameTag.HEALTH, 1); break;
                    case "reinforced": Add(GameTag.HEALTH, 2); break;
                    case "sharpened": Add(GameTag.ATK, 1); break;

                    case "fortified": onPlay.Add(new ArmorTask(2 * kp)); break;
                    case "scholar": tags[GameTag.BATTLECRY] = 1; onPlay.Add(new DrawTask(echo ? 2 : 1)); break;
                    case "last-gift": tags[GameTag.DEATHRATTLE] = 1; deathrattle.Add(new HealTask(2 * kd, EntityType.HERO)); break;
                    case "apprentice": tags[GameTag.DEATHRATTLE] = 1; deathrattle.Add(new AddCardTo("GAME_005", EntityType.HAND, kd)); break;
                    case "recycling": tags[GameTag.DEATHRATTLE] = 1; deathrattle.Add(new DrawTask(2 * kd)); break;
                    case "soulbound": tags[GameTag.DEATHRATTLE] = 1; deathrattle.Add(new DrawTask(kd)); break;
                    case "vengeance":
                        // As Gurubashi Berserker, but only while it survives the hit.
                        triggers.Add(new Trigger(TriggerType.TAKE_DAMAGE) { TriggerSource = TriggerSource.SELF,
                            Condition = SelfCondition.IsNotDead, SingleTask = Times(k, () => new AddEnchantmentTask("EX1_604o", EntityType.SOURCE)) });
                        break;
                    case "parasite":
                        triggers.Add(new Trigger(TriggerType.AFTER_ATTACK) { TriggerSource = TriggerSource.SELF,
                            Condition = SelfCondition.IsDefenderDead, SingleTask = Times(k, () => new AddEnchantmentTask("EX1_044e", EntityType.SOURCE)) });
                        break;
                    case "spellforged":
                        // As Mana Wyrm, with Questing Adventurer's +1/+1.
                        triggers.Add(new Trigger(TriggerType.CAST_SPELL) { TriggerSource = TriggerSource.FRIENDLY,
                            SingleTask = Times(k, () => new AddEnchantmentTask("EX1_044e", EntityType.SOURCE)) });
                        break;
                    case "bloodforged":
                        triggers.Add(new Trigger(TriggerType.TAKE_DAMAGE) { TriggerSource = TriggerSource.HERO,
                            SingleTask = Times(2 * k, () => new AddEnchantmentTask("EX1_604o", EntityType.SOURCE)) });
                        break;
                    case "necromancer":
                        // As Cult Master: another friendly minion dies.
                        triggers.Add(new Trigger(TriggerType.DEATH) { TriggerSource = TriggerSource.MINIONS,
                            SingleTask = Times(k, () => new AddEnchantmentTask("EX1_044e", EntityType.SOURCE)) });
                        break;
                    case "repairing":
                        // As Frostmourne: after the hero attacks and kills.
                        triggers.Add(new Trigger(TriggerType.AFTER_ATTACK) { TriggerSource = TriggerSource.HERO,
                            Condition = SelfCondition.IsDefenderDead, SingleTask = new AddTagTask(GameTag.DURABILITY, k, false) });
                        break;
                    case "executioner":
                        triggers.Add(new Trigger(TriggerType.AFTER_ATTACK) { TriggerSource = TriggerSource.HERO,
                            Condition = SelfCondition.IsDefenderDead, SingleTask = new AddTagTask(GameTag.ATK, k, false) });
                        break;
                    case "arcane-blade":
                        power.Aura = new Aura(AuraType.CONTROLLER, new Effect(GameTag.SPELLPOWER, EffectOperator.ADD, 2 * k));
                        break;
                    case "potent": boost += k; break;
                    case "overcharged": boost += 3 * k; break;
                    case "resourceful": onPlay.Add(new DrawTask(kp)); break;
                    case "refund": onPlay.Add(new TempManaTask(kp)); break;
                    // The copy is the plain card (Cards.FromId), so it shuffles no further copy.
                    case "replication": onPlay.Add(new AddCardTo(original.Id, EntityType.DECK, kp)); break;

                    // remix.8, legendary.
                    case "echo-infinite": onPlay.Add(new ReturnCopyTask(plus ? 0 : 1, false)); break;
                    case "multiplier":
                        triggers.Add(new Trigger(TriggerType.ATTACK) { TriggerSource = TriggerSource.SELF, SingleTask = new SummonTask(original.Id, k) });
                        break;
                    case "legacy": tags[GameTag.DEATHRATTLE] = 1; deathrattle.Add(new AddCardTo(PlainGolden(original), EntityType.DECK, 3)); break;
                    // Counted at the end of a won fight (Growth): no power of its own.
                    case "evolution": break;
                    case "soul-collector":
                        triggers.Add(new Trigger(TriggerType.AFTER_ATTACK) { TriggerSource = TriggerSource.SELF, Condition = SelfCondition.IsDefenderDead,
                            SingleTask = StateTaskList.Chain(Times(k, () => new AddEnchantmentTask("EX1_604o", EntityType.SOURCE)), new RecordTask(recordId, affix)) });
                        break;
                    case "domination":
                        triggers.Add(new Trigger(TriggerType.AFTER_ATTACK) { TriggerSource = TriggerSource.SELF, Condition = SelfCondition.IsDefenderDead,
                            SingleTask = new DominateTask(plus) });
                        break;
                    case "immortal-soul": tags[GameTag.DEATHRATTLE] = 1; deathrattle.Add(new ReturnCopyTask(0, true)); break;
                    // A weapon that is Immune loses no Durability when its hero attacks (Attack.cs).
                    case "eternal": tags[GameTag.IMMUNE] = 1; Fallback(); break;
                    case "soul-steal":
                        triggers.Add(new Trigger(TriggerType.AFTER_ATTACK) { TriggerSource = TriggerSource.HERO, Condition = SelfCondition.IsDefenderDead,
                            SingleTask = StateTaskList.Chain(new AddTagTask(GameTag.ATK, k, false), new AddTagTask(GameTag.DURABILITY, k, false),
                                new RecordTask(recordId, affix)) });
                        break;
                    case "devourer":
                        triggers.Add(new Trigger(TriggerType.AFTER_ATTACK) { TriggerSource = TriggerSource.HERO, Condition = SelfCondition.IsDefenderDead,
                            SingleTask = new DevourTask(k) });
                        break;
                    case "eternal-knowledge": onPlay.Add(new RecordTask(recordId, affix)); break;
                    case "arcane-mastery": onPlay.Add(Times(kp, () => new DeckSpellCopyTask())); break;

                    // remix.8, mythic.
                    case "cost-0": tags[GameTag.COST] = 0; if (plus) onPlay.Add(new DrawTask()); break;
                    case "swarm": triggers.Add(new Trigger(TriggerType.TURN_END) { SingleTask = new FillBoardTask(original.Id, plus) }); break;
                    case "boomerang":
                        triggers.Add(new Trigger(TriggerType.TURN_END) { SingleTask = plus
                            ? StateTaskList.Chain(new ReturnHandTask(EntityType.SOURCE), new BoomerangCostTask()) : (ISimpleTask)new ReturnHandTask(EntityType.SOURCE) });
                        break;
                    case "genesis": onPlay.Add(new GenesisTask()); break;
                    case "reincarnation": tags[GameTag.DEATHRATTLE] = 1; deathrattle.Add(new SummonTask(original.Id, 2, SummonSide.DEATHRATTLE)); break;

                    // remix 8.19, the smithy's marks: (1) less, never doubled; "innate" is read by the opening hand only (Game.InnateOpening; with the "+", Game.AddInnatePlusCopies adds one copy).
                    case "lightened": Add(GameTag.COST, -1); break;
                    case "innate": break;
                    default: throw new ArgumentException("Unknown affix " + affix);
                }
            // An Echo card never costs 0 (it would come back forever), whatever the "+" took off.
            if (plus && Get(GameTag.ECHO) > 0 && Get(GameTag.COST) < 1 && original.Cost >= 1) tags[GameTag.COST] = 1;

            string affixKey = (plus ? "plus/" : echo ? "echo/" : "") + string.Join("+", list);
            if (onPlay.Count > 0)
                power.PowerTask = Around(original, "play/" + affixKey, power.PowerTask, null, onPlay);
            if (boost > 0)
                // Spell Damage for this spell only: the controller's own Spell Damage rises while the spell resolves. The
                // affixes' own effects (a draw, the refund) come after it and deal no damage.
                power.PowerTask = Around(original, "boost/" + affixKey, power.PowerTask,
                    new List<ISimpleTask> { new AddTagTask(GameTag.SPELLPOWER, boost, true) },
                    new List<ISimpleTask> { new AddTagTask(GameTag.SPELLPOWER, -boost, true) });
            if (deathrattle.Count > 0)
            {
                bool own = power.DeathrattleTask != null;
                power.DeathrattleTask = Around(original, "deathrattle/" + affixKey, power.DeathrattleTask, null, deathrattle);
                // A Deathrattle the card has of its own keeps its own FX slot; one only the affixes give has none (TriggerEffectIndex).
                if (!own) MarkAffixEffect(power.DeathrattleTask);
            }
            foreach (var trigger in triggers) MarkAffixEffect(trigger.SingleTask);
            if (triggers.Count > 0)
            {
                var all = new List<Trigger>();
                if (power.Trigger is MultiTrigger multi) all.AddRange(multi);
                else if (power.Trigger != null) all.Add(power.Trigger);
                all.AddRange(triggers);
                power.Trigger = all.Count == 1 ? all[0] : new MultiTrigger(all.ToArray());
            }

            Grow(tags, list, growth, k);
            Card built = Build(original, tags, power, list.AsReadOnly());
            if (plus) VariantPlus.Add(built, built);
            if (growth != null && growth.Count > 0)
                VariantGrowth.Add(built, new Dictionary<string, int>(growth, StringComparer.Ordinal));
            return built;
        }

        /// <summary>The affixes a run variant holds, in order (empty for a plain card). For logs and checks.</summary>
        public static IReadOnlyList<string> HeldBy(Card card) =>
            card != null && VariantAffixes.TryGetValue(card, out var held) ? held : Array.Empty<string>();

        /// <summary>Whether <paramref name="to"/> is one of <paramref name="from"/>'s own forms, so a card that changes into it is still
        /// "the same card" for the run: the same card or a reprint (<see cref="Identity.CardIdentity"/>), the card its hand progress
        /// upgrades into, one of the forms it lists (an Unidentified item's Entourage), or a card of its own id family
        /// (LOOT_285 -> LOOT_285t2, LOOT_103t1 -> LOOT_103t2, DAL_366 -> DAL_366t1: a card's own forms carry its id and a "t"
        /// suffix). A Polymorph, a Hex or an opponent's effect changes a card into an unrelated card.</summary>
        public static bool SameFamily(Card from, Card to)
        {
            if (from == null || to == null) return false;
            if (Identity.CardIdentity.Same(from, to) || from.Id == to.Id) return true;
            if (from.HandProgress?.TargetId == to.Id) return true;
            if (from.Entourage != null && from.Entourage.Contains(to.Id)) return true;
            return FamilyRoot(from.Id) == FamilyRoot(to.Id);
        }

        private static readonly Dictionary<string, string[]> FormCache = new Dictionary<string, string[]>(StringComparer.Ordinal);

        /// <summary>The ids a card can change into and stay itself for the run (<see cref="SameFamily"/>), reprints left out: the
        /// non-collectible forms (an Unidentified item's revealed forms, a hand upgrade). The display names the card's affixes on
        /// them too, since <see cref="CarryOver"/> keeps the affixes there.</summary>
        public static IReadOnlyList<string> OwnForms(string id)
        {
            if (string.IsNullOrEmpty(id)) return Array.Empty<string>();
            lock (FormCache)
            {
                if (FormCache.TryGetValue(id, out var cached)) return cached;
                Card card;
                try { card = Cards.FromId(id); } catch (Exception) { card = null; }
                // Only forms the card itself becomes. A family also holds the tokens a card summons or makes (same id root,
                // Entourage), which keep no affix (remix.8.2 in game: two summoned Taunt guards showed their maker's affixes
                // on the side panel). So: a form of the same card type, and for a minion only its hand-upgrade chain.
                var upgrades = new HashSet<string>(StringComparer.Ordinal);
                for (Card step = card; step?.HandProgress?.TargetId is string next && upgrades.Add(next);)
                {
                    try { step = Cards.FromId(next); } catch (Exception) { step = null; }
                }
                string[] forms = card == null ? Array.Empty<string>() : Cards.All
                    .Where(c => !c.Collectible && c.Id != id && SameFamily(card, c) && c.Type == card.Type
                        && (card.Type != CardType.MINION || upgrades.Contains(c.Id)))
                    .Select(c => c.Id).Distinct().OrderBy(x => x, StringComparer.Ordinal).ToArray();
                FormCache[id] = forms;
                return forms;
            }
        }

        private static readonly System.Text.RegularExpressions.Regex FamilySuffix =
            new System.Text.RegularExpressions.Regex(@"^(.+?_\d+)t", System.Text.RegularExpressions.RegexOptions.CultureInvariant);

        // The id without its own-form suffix: LOOT_285t2 and LOOT_285t3t -> LOOT_285; an id without one is its own root.
        private static string FamilyRoot(string id)
        {
            var match = FamilySuffix.Match(id ?? "");
            return match.Success ? match.Groups[1].Value : id;
        }

        /// <summary>The card an entity in hand or deck becomes when it changes from <paramref name="from"/> into <paramref name="to"/>
        /// (Generic.ChangeEntity): when <paramref name="from"/> is a run variant and <paramref name="to"/> is of its family
        /// (<see cref="SameFamily"/>: an Unidentified item revealed, a hand upgrade), the new form with the affixes it can take (in
        /// order, as the run deck does) and what they grew; otherwise <paramref name="to"/> itself, so a transform into an unrelated
        /// card drops them. A card that already is a variant is kept (it carries its own). One variant per pair.</summary>
        public static Card CarryOver(Card from, Card to)
        {
            if (from == null || to == null || ReferenceEquals(from, to)) return to;
            if (!VariantAffixes.TryGetValue(from, out var held) || held.Count == 0) return to;
            if (VariantAffixes.TryGetValue(to, out _) || !SameFamily(from, to)) return to;
            lock (Carried)
            {
                var byTarget = Carried.GetOrCreateValue(from);
                if (byTarget.TryGetValue(to, out Card made)) return made;
                var kept = new List<string>();
                foreach (string affix in held)
                    if (CanTake(to, kept, affix)) kept.Add(affix);
                VariantGrowth.TryGetValue(from, out var growth);
                string runId = RunIdOf(from);
                made = kept.Count == 0 ? to : Apply(to, kept, growth, runId, IsPlus(from));
                if (!ReferenceEquals(made, to)) CarriedRunId.Add(made, runId);
                byTarget[to] = made;
                return made;
            }
        }

        // The run's card id of a variant: the card it was carried over from for a carried form, else its own id.
        private static string RunIdOf(Card card) => CarriedRunId.TryGetValue(card, out string id) ? id : card.Id;

        private static readonly ConditionalWeakTable<Card, Dictionary<Card, Card>> Carried = new ConditionalWeakTable<Card, Dictionary<Card, Card>>();
        private static readonly ConditionalWeakTable<Card, string> CarriedRunId = new ConditionalWeakTable<Card, string>();
        // What a variant's persistent affixes grew over the run, for its forms (CarryOver).
        private static readonly ConditionalWeakTable<Card, IReadOnlyDictionary<string, int>> VariantGrowth =
            new ConditionalWeakTable<Card, IReadOnlyDictionary<string, int>>();

        /// <summary>The golden copy a triple merge makes (remix.8; spells and weapons since remix 8.15): the card (a run variant or
        /// the plain card) with PREMIUM for the client's golden look. A minion: its Battlecry and Deathrattle go off twice
        /// (<see cref="IsGolden"/>, read by DarkGifts.DoublesBattlecry and DeathrattleRules.Repeats). A spell: it casts twice when
        /// played from hand (<see cref="GoldenSpellRules"/>). Every golden copy plays its affixes' "+" versions (<see cref="PlusRules"/>).
        /// Its stats stay the card's own (remix 8.28, the user's rule: no more doubled Attack, Health or Durability, for the player and
        /// the bosses alike). bonus: Attack and Health (a weapon's Attack and Durability) on top (a remix relic set's); none on a spell.</summary>
        public static Card Golden(Card card, int bonus = 0)
        {
            if (bonus < 0 || bonus > 10) throw new ArgumentOutOfRangeException(nameof(bonus));
            if (card == null) throw new ArgumentNullException(nameof(card));
            if (!CanBeGolden(card)) throw new ArgumentException(card.Id + " is not a minion, spell or weapon: it cannot merge into a golden copy.");
            var tags = new Dictionary<GameTag, int>(card.Tags);
            tags.Remove(GameTag.CARDNAME);
            tags.Remove(GameTag.CARDTEXT);
            if (card.Type == CardType.MINION)
            {
                tags[GameTag.ATK] = card[GameTag.ATK] + bonus;
                tags[GameTag.HEALTH] = card[GameTag.HEALTH] + bonus;
            }
            else if (card.Type == CardType.WEAPON)
            {
                tags[GameTag.ATK] = card[GameTag.ATK] + bonus;
                tags[GameTag.DURABILITY] = card[GameTag.DURABILITY] + bonus;
            }
            tags[GameTag.PREMIUM] = 1;
            VariantAffixes.TryGetValue(card, out var affixes);
            Card golden = Build(card, tags, card.Power, affixes ?? Array.Empty<string>());
            GoldenCards.Add(golden, golden);
            if (IsPlus(card)) VariantPlus.Add(golden, golden);
            if (VariantGrowth.TryGetValue(card, out var grown)) VariantGrowth.Add(golden, grown);
            if (CarriedRunId.TryGetValue(card, out string runId)) CarriedRunId.Add(golden, runId);
            return golden;
        }

        /// <summary>How a golden spell casts twice (remix 8.16; the user: "que se lance 2 veces"). One place: RepeatRules.Capture
        /// gives it one more repeat, the engine's own "casts twice" path (the one retail "your next spell casts twice" effects
        /// use), so it resolves as they do:
        /// - played from hand only, as a golden Battlecry: a golden spell cast by an effect (from the deck, a copy cast) casts once;
        /// - the repeat aims at the same target while that target is still a valid one (same entity, still on the board or the
        ///   hero); otherwise the repeat casts with no target, so its targeted part does nothing and the rest (a draw) still
        ///   happens. No new target is chosen;
        /// - Discover, Choose One and other choices: the repeat asks again (two Discovers); Choose One repeats the option chosen;
        /// - a Secret or a Quest installs once: the repeat finds it in play and fails, as any duplicate Secret;
        /// - Twinspell: each cast adds the Twinspell copy to hand (two copies), as with every repeat source of the engine; the
        ///   copies are not golden;
        /// - Echo: the Echo copy is the same golden card, so it casts twice too;
        /// - Overload is paid per cast, as with every repeat source of the engine;
        /// - with another repeat source (one more cast), it adds to it: three casts.</summary>
        public static readonly string GoldenSpellRules = "golden spell: casts twice from hand";

        /// <summary>Whether a card can merge into a golden copy (<see cref="Golden"/>): a minion, a spell or a weapon.</summary>
        public static bool CanBeGolden(Card card) =>
            card != null && (card.Type == CardType.MINION || card.Type == CardType.SPELL || card.Type == CardType.WEAPON);

        /// <summary>Whether a run variant plays its affixes' "+" versions (<see cref="PlusRules"/>): made by
        /// <see cref="Apply(Card, IEnumerable{string}, IReadOnlyDictionary{string, int}, bool)"/> with plus, or a golden copy or a
        /// carried form of one.</summary>
        public static bool IsPlus(Card card) => card != null && VariantPlus.TryGetValue(card, out _);

        private static readonly ConditionalWeakTable<Card, Card> VariantPlus = new ConditionalWeakTable<Card, Card>();

        /// <summary>The golden copy of the plain card (no affixes), made once per id: Legacy shuffles these.</summary>
        private static Card PlainGolden(Card card)
        {
            lock (PlainGoldens)
            {
                if (!PlainGoldens.TryGetValue(card.Id, out Card golden))
                    PlainGoldens[card.Id] = golden = Golden(Plain(card));
                return golden;
            }
        }

        private static readonly Dictionary<string, Card> PlainGoldens = new Dictionary<string, Card>();

        /// <summary>Whether the entity plays a golden copy made by <see cref="Golden"/>.</summary>
        public static bool IsGolden(IEntity entity) => entity is IPlayable p && p.Card != null &&
            (GoldenCards.TryGetValue(p.Card, out _) || RebuiltGolden(p.Card));

        // A snapshot (a Rewind baseline) rebuilds a run variant as a generated card and the registry above does not travel with it;
        // the variant still holds the PREMIUM tag Golden gave it, which no catalogue card holds, so that tag on a card that is not the
        // catalogue's own marks it golden again (its doubled stats and its Power came through as they were).
        private static bool RebuiltGolden(Card card) => card[GameTag.PREMIUM] == 1 && !ReferenceEquals(Cards.FromId(card.Id), card);

        private static readonly ConditionalWeakTable<Card, Card> GoldenCards = new ConditionalWeakTable<Card, Card>();

        private static Card Build(Card original, Dictionary<GameTag, int> tags, Power power, IReadOnlyList<string> affixes)
        {
            var raw = tags.Select(p => new Tag(p.Key, p.Value)).Concat(new[] {
                new Tag(GameTag.CARDNAME, original.Name), new Tag(GameTag.CARDTEXT, original.Text) }).ToArray();
            var variant = new Card(original.Id, original.AssetId, raw, new Dictionary<PlayReq, int>(original.PlayRequirements),
                original.Entourage.ToArray(), original.RefTags.Select(p => new Tag(p.Key, p.Value)).ToArray(), preserveText: true);
            variant.UseBehaviourFrom(original);
            variant.Power = power;
            variant.Implemented = original.Implemented;
            variant.ExcludeFromLegacyRandomPools = true;
            variant.IsAffectedBySpellDamage = original.IsAffectedBySpellDamage;
            variant.Shatter = original.Shatter;
            variant.HandProgress = original.HandProgress;
            variant.HealthCostCondition = original.HealthCostCondition;
            VariantAffixes.Add(variant, affixes);
            return variant;
        }

        private static Affix Find(string affix) => Catalog.FirstOrDefault(a => a.Id == affix);

        // A trigger affix joins the card's own trigger in one MultiTrigger, which only activates in play: a card whose own
        // trigger works from the hand or the deck keeps it alone.
        private static bool TriggerFree(Card card, string affix)
        {
            if (affix == "poisonous" || affix == "mega-windfury") return true;
            Trigger own = card.Power?.Trigger;
            if (own == null) return true;
            if (own is MultiTrigger multi) return multi.All(t => t == null || t.TriggerActivation == TriggerActivation.PLAY);
            return own.TriggerActivation == TriggerActivation.PLAY;
        }

        // The card's own task with the affixes' steps before and after it. A plain chain cannot hold a step that stops for a
        // decision (a Discover, a Choose One battlecry, a recipe): then the card's own recipe (nested) and the affixes' steps go
        // into one resumable recipe of the same kind, registered once per card, slot and affix list (recipe keys are unique).
        // A pending decision play or spell finds this recipe on the source's own card (Generic.DecisionDefinitionCard).
        private static readonly Dictionary<(Card, string), ISimpleTask> Recipes = new Dictionary<(Card, string), ISimpleTask>();
        private static int recipeCount;

        private static ISimpleTask Around(Card original, string slot, ISimpleTask own, List<ISimpleTask> before, List<ISimpleTask> after)
        {
            var tasks = new List<ISimpleTask>();
            if (before != null) tasks.AddRange(before);
            if (own != null) tasks.Add(own);
            if (after != null) tasks.AddRange(after);
            if (tasks.Count == 1) return tasks[0];
            if (own == null || !StateTaskList.ContinuationAware(own)) return StateTaskList.Chain(tasks.ToArray());
            lock (Recipes)
            {
                if (Recipes.TryGetValue((original, slot), out var built)) return built;
                string key = "remix/affix/" + original.Id + "/" + slot + "/" + (++recipeCount);
                SuspendableTask recipe = own is SuspendableTask s ? s
                    : own is DecisionBattlecryTask battlecry ? battlecry.Recipe
                    : own is DecisionSpellTask spell ? spell.Recipe : null;
                var steps = new List<ISimpleTask>();
                if (before != null) steps.AddRange(before);
                // The card's own recipe is one nested step (its own frame), not its steps copied in: a step of it that
                // stops (a condition not met: Zephrys with duplicates) ends that recipe only, and the affixes' steps still run.
                steps.Add((ISimpleTask)recipe ?? own);
                if (after != null) steps.AddRange(after);
                ISimpleTask result = own is DecisionBattlecryTask ? new DecisionBattlecryTask(key, steps.ToArray())
                    : own is DecisionSpellTask ? new DecisionSpellTask(key, steps.ToArray())
                    : (ISimpleTask)StateTaskList.Suspendable(key, steps.ToArray());
                Recipes[(original, slot)] = result;
                return result;
            }
        }

        // Adds to a tag of the source (a weapon's Durability or Attack) or of the controller (its Spell Damage), never below 0.
        private sealed class AddTagTask : SimpleTask
        {
            private readonly GameTag _tag;
            private readonly int _amount;
            private readonly bool _controller;

            public AddTagTask(GameTag tag, int amount, bool controller) { _tag = tag; _amount = amount; _controller = controller; }

            public override TaskState Process(in Game game, in Controller controller, in IEntity source, in IPlayable target,
                in TaskStack stack = null)
            {
                if (_controller)
                {
                    controller.NativeTags.TryGetValue(_tag, out int own);
                    controller[_tag] = Math.Max(0, own + _amount);
                }
                else if (source != null)
                    source[_tag] = Math.Max(0, source[_tag] + _amount);
                return TaskState.COMPLETE;
            }
        }

        // ---- Persistent affixes (remix.8): what a fight grew, by card id, for the run to keep.

        // Per game: (player, card id, affix) -> count. A clone of the game (the bot's search) counts apart and is dropped.
        private static readonly ConditionalWeakTable<Game, Dictionary<(int, string, string), int>> Counts =
            new ConditionalWeakTable<Game, Dictionary<(int, string, string), int>>();
        // Per game: once-per-game and once-per-turn marks (Immortal Soul, Devourer).
        private static readonly ConditionalWeakTable<Game, HashSet<string>> Marks = new ConditionalWeakTable<Game, HashSet<string>>();
        // The affixes of every variant Apply made, for Growth's board check (Evolution).
        private static readonly ConditionalWeakTable<Card, IReadOnlyList<string>> VariantAffixes = new ConditionalWeakTable<Card, IReadOnlyList<string>>();

        // ---- Presentation of the effects an affix adds.

        // The tasks only an affix gives a card: a trigger's task, or a Deathrattle the card has none of its own.
        private static readonly ConditionalWeakTable<ISimpleTask, object> AffixEffects = new ConditionalWeakTable<ISimpleTask, object>();
        private static readonly object Marked = new object();

        private static void MarkAffixEffect(ISimpleTask task)
        {
            if (task != null && !AffixEffects.TryGetValue(task, out _)) AffixEffects.Add(task, Marked);
        }

        /// <summary>The EffectIndex of the TRIGGER block a queued task resolves in: -1 for an effect only an affix gives the card,
        /// null (the block's default, slot 0) for anything else. The client plays a TRIGGER block's FX from slot EffectIndex of its
        /// source card's own trigger effects (CardDef.m_TriggerEffectDefs), and those belong to the card's own text: an affix's
        /// effect has none there. Slot 0 played whatever the card has, with the block's targets: High Priestess Jeklik's discard
        /// spell (DiscardedCardReturnToHandSpell) runs Entity.LoadCard on its targets, so a last-gift Deathrattle's heal turned the
        /// player's hero into a hidden Jeklik (the portrait vanished) and the next FATIGUE block, whose source is that hero, threw
        /// in FatigueSpellController.DoFinishFatigue and stalled the match (remix 8.22). -1 is what the engine's other effects
        /// with no FX of the card use (Lifesteal, Poisonous, attributed hits); the TRIGGER keyword still plays its own actor spell.</summary>
        public static int? TriggerEffectIndex(ISimpleTask task) =>
            task != null && AffixEffects.TryGetValue(task, out _) ? -1 : (int?)null;

        /// <summary>The affixes that carry over between fights: what each grants per count (see <see cref="Growth"/>).</summary>
        public static IReadOnlyList<string> Persistent { get; } = Array.AsReadOnly(new[] { "evolution", "soul-collector", "soul-steal", "eternal-knowledge" });

        private static void Record(Game game, Controller controller, string cardId, string affix)
        {
            var table = Counts.GetOrCreateValue(game);
            var key = (controller.PlayerId, cardId, affix);
            table[key] = (table.TryGetValue(key, out int n) ? n : 0) + 1;
        }

        private static bool Mark(Game game, string mark) => Marks.GetOrCreateValue(game).Add(mark);

        // Per game: running tallies (Echo infinite's copies so far).
        private static readonly ConditionalWeakTable<Game, Dictionary<string, int>> Tallies = new ConditionalWeakTable<Game, Dictionary<string, int>>();

        private static int Tally(Game game, string key)
        {
            var table = Tallies.GetOrCreateValue(game);
            table[key] = (table.TryGetValue(key, out int n) ? n : 0) + 1;
            return table[key];
        }

        /// <summary>What the player's persistent affixes grew this fight, card id -> affix -> count: a kill for Soul Collector and
        /// Soul Steal, a cast for Eternal Knowledge, and Evolution once per card id with a copy alive on the board at the end.
        /// The run adds it to the card (<see cref="Apply(Card, IEnumerable{string}, IReadOnlyDictionary{string, int})"/>).</summary>
        public static IReadOnlyDictionary<string, IReadOnlyDictionary<string, int>> Growth(Controller player)
        {
            if (player == null) throw new ArgumentNullException(nameof(player));
            var result = new Dictionary<string, Dictionary<string, int>>(StringComparer.Ordinal);
            void Add(string card, string affix, int count)
            {
                if (!result.TryGetValue(card, out var row)) result[card] = row = new Dictionary<string, int>(StringComparer.Ordinal);
                row[affix] = (row.TryGetValue(affix, out int n) ? n : 0) + count;
            }
            if (Counts.TryGetValue(player.Game, out var table))
                foreach (var entry in table.Where(e => e.Key.Item1 == player.PlayerId).OrderBy(e => e.Key.Item2, StringComparer.Ordinal).ThenBy(e => e.Key.Item3, StringComparer.Ordinal))
                    Add(entry.Key.Item2, entry.Key.Item3, entry.Value);
            foreach (string card in player.BoardZone.Where(m => !m.ToBeDestroyed && m.Zone?.Type == Zone.PLAY
                    && VariantAffixes.TryGetValue(m.Card, out var held) && held.Contains("evolution")).Select(m => RunIdOf(m.Card)).Distinct())
                Add(card, "evolution", 1);
            return result.ToDictionary(p => p.Key, p => (IReadOnlyDictionary<string, int>)p.Value, StringComparer.Ordinal);
        }

        // Adds the grown amounts of the held persistent affixes: Evolution +n/+n, Soul Collector +n Attack, Soul Steal +n Attack
        // and +n Durability, Eternal Knowledge n less Cost (never below 0).
        private static void Grow(Dictionary<GameTag, int> tags, IReadOnlyCollection<string> held, IReadOnlyDictionary<string, int> growth, int k = 1)
        {
            if (growth == null) return;
            // "+" (PlusRules): what it grew counts twice.
            int Of(string affix) => held.Contains(affix) && growth.TryGetValue(affix, out int n) && n > 0 ? k * n : 0;
            void Add(GameTag tag, int amount) => tags[tag] = Math.Max(0, (tags.TryGetValue(tag, out int v) ? v : 0) + amount);
            Add(GameTag.ATK, Of("evolution") + Of("soul-collector") + Of("soul-steal"));
            Add(GameTag.HEALTH, Of("evolution"));
            Add(GameTag.DURABILITY, Of("soul-steal"));
            Add(GameTag.COST, -Of("eternal-knowledge"));
        }

        private sealed class RecordTask : SimpleTask
        {
            private readonly string _card, _affix;
            public RecordTask(string card, string affix) { _card = card; _affix = affix; }
            public override TaskState Process(in Game game, in Controller controller, in IEntity source, in IPlayable target, in TaskStack stack = null)
            {
                Record(game, controller, _card, _affix);
                return TaskState.COMPLETE;
            }
        }

        // A copy of the source's own card (the variant) to the hand: Echo infinite (costing the played copy's cost plus 1) and
        // Immortal Soul (costing 0, once per game per card id).
        private sealed class ReturnCopyTask : SimpleTask
        {
            private readonly int _costDelta;
            private readonly bool _oncePerGameFree;
            public ReturnCopyTask(int costDelta, bool oncePerGameFree) { _costDelta = costDelta; _oncePerGameFree = oncePerGameFree; }
            public override TaskState Process(in Game game, in Controller controller, in IEntity source, in IPlayable target, in TaskStack stack = null)
            {
                if (!(source is IPlayable played) || controller.HandZone.IsFull) return TaskState.COMPLETE;
                if (_oncePerGameFree && !Mark(game, "immortal|" + controller.PlayerId + "|" + played.Card.Id)) return TaskState.COMPLETE;
                IPlayable copy = Entity.FromCard(controller, played.Card);
                copy[GameTag.DISPLAYED_CREATOR] = played.Id;
                Generic.AddHandPhase.Invoke(controller, copy);
                // Playing a card resets its cost, so the copies made this game count up: 1 more, 2 more, ...
                copy[GameTag.COST] = _oncePerGameFree ? 0 : played.Card.Cost + _costDelta * Tally(game, "echo|" + controller.PlayerId + "|" + played.Card.Id);
                return TaskState.COMPLETE;
            }
        }

        // Domination: the enemy minion it killed comes back on its side, the plain card, with 1 Health; "+" also +1/+1.
        private sealed class DominateTask : SimpleTask
        {
            private readonly bool _plus;
            public DominateTask(bool plus) { _plus = plus; }
            public override TaskState Process(in Game game, in Controller controller, in IEntity source, in IPlayable target, in TaskStack stack = null)
            {
                if (!(game.CurrentEventData?.EventTarget is Minion killed) || killed.Controller == controller || controller.BoardZone.IsFull)
                    return TaskState.COMPLETE;
                Minion back = Summon(game, controller, Plain(killed.Card), source);
                if (back != null && back.Health > 1) back.Damage = back.Health - 1;
                if (back != null && _plus) { back[GameTag.ATK] = back[GameTag.ATK] + 1; back[GameTag.HEALTH] = back[GameTag.HEALTH] + 1; }
                return TaskState.COMPLETE;
            }
        }

        // Devourer: the weapon gains the Attack of the first minion its hero kills each turn ("+": twice it).
        private sealed class DevourTask : SimpleTask
        {
            private readonly int _times;
            public DevourTask(int times) { _times = times; }
            public override TaskState Process(in Game game, in Controller controller, in IEntity source, in IPlayable target, in TaskStack stack = null)
            {
                if (!(game.CurrentEventData?.EventTarget is Minion killed) || !(source is Weapon weapon)) return TaskState.COMPLETE;
                if (!Mark(game, "devour|" + controller.PlayerId + "|" + weapon.Id + "|" + game.Turn)) return TaskState.COMPLETE;
                weapon[GameTag.ATK] = weapon[GameTag.ATK] + _times * Math.Max(0, killed.AttackDamage);
                return TaskState.COMPLETE;
            }
        }

        // Arcane Mastery: a copy (the plain card) of a random spell of the deck to the hand.
        private sealed class DeckSpellCopyTask : SimpleTask
        {
            public override TaskState Process(in Game game, in Controller controller, in IEntity source, in IPlayable target, in TaskStack stack = null)
            {
                var spells = controller.DeckZone.Where(p => p.Card.Type == CardType.SPELL).ToList();
                if (spells.Count == 0 || controller.HandZone.IsFull) return TaskState.COMPLETE;
                IPlayable copy = Entity.FromCard(controller, Plain(spells[game.Random.Next(spells.Count)].Card));
                copy[GameTag.DISPLAYED_CREATOR] = source.Id;
                Generic.AddHandPhase.Invoke(controller, copy);
                return TaskState.COMPLETE;
            }
        }

        // Swarm: fills the board with copies (the plain card); "+": each copy +1/+1.
        private sealed class FillBoardTask : SimpleTask
        {
            private readonly string _card;
            private readonly bool _plus;
            public FillBoardTask(string card, bool plus) { _card = card; _plus = plus; }
            public override TaskState Process(in Game game, in Controller controller, in IEntity source, in IPlayable target, in TaskStack stack = null)
            {
                Card card = Cards.FromId(_card);
                Minion made;
                while (!controller.BoardZone.IsFull && (made = Summon(game, controller, card, source)) != null)
                    if (_plus) { made[GameTag.ATK] = made[GameTag.ATK] + 1; made[GameTag.HEALTH] = made[GameTag.HEALTH] + 1; }
                return TaskState.COMPLETE;
            }
        }

        // Boomerang "+": back in the hand, it costs (1) less for each time it came back this game.
        private sealed class BoomerangCostTask : SimpleTask
        {
            public override TaskState Process(in Game game, in Controller controller, in IEntity source, in IPlayable target, in TaskStack stack = null)
            {
                if (!(source is IPlayable card) || card.Zone?.Type != Zone.HAND) return TaskState.COMPLETE;
                card[GameTag.COST] = Math.Max(0, card.Card.Cost - Tally(game, "boomerang|" + controller.PlayerId + "|" + card.Id));
                return TaskState.COMPLETE;
            }
        }

        // Reborn "+": the copy that already came back with Reborn comes back once more, with 1 Health, as Game.ResolveReborns
        // brings it back. Once per copy: not from the copy this made, nor twice from a golden minion's repeated Deathrattle.
        private sealed class RebornAgainTask : SimpleTask
        {
            public override TaskState Process(in Game game, in Controller controller, in IEntity source, in IPlayable target, in TaskStack stack = null)
            {
                if (!(source is Minion dead) || dead[GameTag.HAS_BEEN_REBORN] == 0 || controller.BoardZone.IsFull) return TaskState.COMPLETE;
                if (Marks.GetOrCreateValue(game).Contains("reborn-again-copy|" + dead.Id) || !Mark(game, "reborn-again|" + dead.Id))
                    return TaskState.COMPLETE;
                var back = (Minion)Entity.FromCard(controller, dead.Card, new EntityData
                {
                    [GameTag.DISPLAYED_CREATOR] = dead.Id,
                    [GameTag.REBORN] = 0,
                    [GameTag.HAS_BEEN_REBORN] = 1
                });
                back.Damage = Math.Max(0, back.BaseHealth - 1);
                Mark(game, "reborn-again-copy|" + back.Id);
                Generic.SummonBlock.Invoke(game, back, Math.Min(dead.LastBoardPosition, controller.BoardZone.SlotCount), source);
                return TaskState.COMPLETE;
            }
        }

        // Genesis: one copy (the plain card) of each different minion of the deck, in deck order, until the board is full.
        private sealed class GenesisTask : SimpleTask
        {
            public override TaskState Process(in Game game, in Controller controller, in IEntity source, in IPlayable target, in TaskStack stack = null)
            {
                // A card and its reprint are one minion (CardIdentity).
                foreach (Card card in controller.DeckZone.Where(p => p.Card.Type == CardType.MINION).Select(p => p.Card)
                    .Distinct(Identity.CardIdentity.Comparer).ToList())
                {
                    if (controller.BoardZone.IsFull) break;
                    Summon(game, controller, Plain(card), source);
                }
                return TaskState.COMPLETE;
            }
        }

        private static Card Plain(Card card)
        {
            try { return Cards.FromId(card.Id); }
            catch (KeyNotFoundException) { return card; }
        }

        private static Minion Summon(Game game, Controller controller, Card card, IEntity source)
        {
            if (controller.BoardZone.IsFull || card.Type != CardType.MINION) return null;
            var minion = (Minion)Entity.FromCard(controller, card);
            Generic.SummonBlock.Invoke(game, minion, controller.BoardZone.Count, source);
            return minion.Zone?.Type == Zone.PLAY ? minion : null;
        }

        private static readonly MethodInfo MemberwiseCloneMethod =
            typeof(object).GetMethod("MemberwiseClone", BindingFlags.Instance | BindingFlags.NonPublic);
    }
}
