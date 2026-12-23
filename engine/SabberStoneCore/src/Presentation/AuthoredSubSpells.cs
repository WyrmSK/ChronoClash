using System;
using System.Linq;
using System.Text.RegularExpressions;
using SabberStoneCore.Enums;
using SabberStoneCore.Kettle;

namespace SabberStoneCore.Presentation
{
    /// <summary>remix 9.2 (the user: E.T.C., The Demon Seed, Winslow and many more show nothing). A card's CardDef can keep an effect the
    /// client never starts by itself: the server has to name it in a SUB_SPELL_START (m_SubSpellEffectDefs). One rule for all of them
    /// instead of a recipe for each card: when the resolving block has no effect of its own and no recipe covers it, the card's own
    /// sub-spell is named, chosen by what its prefab's name says it is (a missile for a hit, a spawn for a summon...). The names are not
    /// in this repository: the plugin answers <see cref="Client"/> from the running client (NativePlayEffectSlots), and anywhere else
    /// nothing changes.</summary>
    public static class AuthoredSubSpells
    {
        // What Client answers for a card, by index: the prefabs of its play effect, its additional play effects, its Choose One
        // effects, its trigger effects and its sub-spells ("Name.prefab:guid"; "" for an empty slot). Null: unknown.
        public const int Play = 0, Additional = 1, SubOption = 2, Trigger = 3, SubSpell = 4;
        public static Func<string, string[][]> Client;

        private static string[][] Slots(string cardId)
        {
            if (Client == null || string.IsNullOrEmpty(cardId)) return null;
            try
            {
                var slots = Client(cardId);
                if (slots?.Length != 5) return null;
                // A remix companion or reinforcement wears another card's picture; that card's sub-spells are not its own. George's is the
                // boss of Descent of Dragons, whose one swaps the boss's portrait for Karl's (a player, 22/12: an empty hero frame).
                return PlayEffectSlots.Borrowed(cardId) ? new[] { slots[Play], slots[Additional], slots[SubOption], slots[Trigger], Array.Empty<string>() } : slots;
            }
            catch (Exception) { return null; }
        }

        /// <summary>The prefab's name, without its path, extension and guid.</summary>
        public static string Name(string prefab)
        {
            if (string.IsNullOrEmpty(prefab)) return "";
            string name = prefab.Substring(0, prefab.IndexOf(':') is int colon && colon >= 0 ? colon : prefab.Length);
            name = name.Substring(name.LastIndexOf('/') + 1);
            return name.EndsWith(".prefab", StringComparison.Ordinal) ? name.Substring(0, name.Length - 7) : name;
        }

        /// <summary>Whether this trigger effect of the card is a counter ("2/3"), which the client fills only from a change of the source's
        /// SCORE_VALUE_2 in the same block and otherwise shows with its placeholder, "3/7".</summary>
        public static bool IsCounter(string cardId, int index) =>
            index >= 0 && Slots(cardId)?[Trigger] is string[] effects && index < effects.Length && Name(effects[index]).Contains("ProgressCounter");

        /// <summary>The card an enchantment's id belongs to: SC_003t for SC_003te, RLK_706 for RLK_706e3.</summary>
        internal static string GiverOf(string enchantmentId) => Regex.Replace(enchantmentId, "e[0-9]*$", "");

        private static Regex R(string pattern) => new Regex(pattern, RegexOptions.CultureInvariant);

        // Effects that wait for something this rule does not send (a card held, a hand split, a wake-up, a wheel turn), or that only open
        // or tick another one. Never started here.
        private static readonly Regex Waits = R("Hold|IdleOnly|Idle_Only|Idle_Super|Reticle|Conceal|Reveal|Separate|Combine|[Ss]tart[Oo]f|Dormant|Awaken"
            + "|Counter|Intro|Link|Choice|Discover|CastOnDrawn|Rewind|Transition|SetAside|Wheel|Absorb|Override_?Death|Death_?Override|CustomDeath|Custom_?Discard"
            + "|CustomS|CustomO|[Ww]arp|Swap|Devour|Stream|Broadcaster|Resolve|(?<!Missile)_Idle_|TEMP");
        // The play effects that only charge up in the caster's hand: the blow itself is a sub-spell.
        private static readonly Regex ChargeOnly = R("IdleOnly|Idle_Only|Idle_Base");

        private static readonly Regex ToDeck = R("ToDeck|DeckSpawn"), ToHand = R("Spawn(?:[Tt]o|[Ii]n)Hand"), Spawn = R("Override_?[Ss]pawn"),
            HandSpawn = R("Cards?InHand_Override_?[Ss]pawn"),
            Cards = R("CardsInHand|CardInHand|Deck|_Hand_|Hand_AE|HandAE|HandBuff|Handbuff|Hand_Buff|Hand_Card|Weapon|ManaDestroy"),
            Buff = R("Buff"), Heal = R("Heal"), Area = R("(?:^|_|[Bb]oard|Full)AE(?:_|$)|Full[Bb]oard|Half[Bb]oard|Landslide"), Missile = R("Missile|Missle|Bullet|Laser|Beam|Bolt|Fireball_|Lightning_Single_Target_NoIdle"),
            Destroy = R("Destroy|Chomp|Swallow|Slam"), Transform = R("Transform|Evolve"), Hit = R("Impact|Slash|Slam|Blow"),
            Hero = R("OnHero|SourceHero(?:$|_)|Hero_?Impact|Impact_?Hero|HeroPower_?Impact|HeroRevive"),
            Opening = R("DeckAE|Deck_AE|DeckImpact|Deck_Impact|Hand_AE|HandAE|HandBoosh|DeckBoosh|MinionBoosh|Deathrattle|Death_?Impact|Battlecry|Battelcry|BattleCry|StormcallerBrukan|HobartHammer|DeckofChaos|BreathOfDreams|HandToDeck");

        // The two sizes of one blow, by how many it hits (Lightning Breath, Corrosive Breath).
        private static readonly Regex OneTarget = R("Single_?Target"), ManyTargets = R("Multi(?:ple)?_?Target");

        // What lands on the cards of the hand themselves, not on the one that changes them; and those that raise their stats or cost.
        private static readonly Regex OnHand = R("CardsInHand|CardInHand|Hand_?[Bb]uff|Handbuff|CardBoop|CardHandBoosh|Impact_Hand|Hand_Card"),
            HandBuff = R("Hand_?[Bb]uff|Handbuff|CardBoop|CardHandBoosh");

        private enum Kind { None, ToDeck, ToHand, HandSpawn, Spawn, Cards, Heal, Buff, Transform, Area, Missile, Destroy, Hit, Other }

        private static Kind KindOf(string name) =>
            name.Length == 0 || Waits.IsMatch(name) ? Kind.None
            : ToDeck.IsMatch(name) ? Kind.ToDeck : ToHand.IsMatch(name) ? Kind.ToHand : HandSpawn.IsMatch(name) ? Kind.HandSpawn : Spawn.IsMatch(name) ? Kind.Spawn
            : Cards.IsMatch(name) ? Kind.Cards : Heal.IsMatch(name) ? Kind.Heal : Buff.IsMatch(name) ? Kind.Buff
            : Transform.IsMatch(name) ? Kind.Transform : Area.IsMatch(name) ? Kind.Area : Missile.IsMatch(name) ? Kind.Missile
            : Destroy.IsMatch(name) ? Kind.Destroy : Hit.IsMatch(name) ? Kind.Hit : Kind.Other;

        // What each thing a block does may be shown with, best first.
        private static Kind[] Shows(VisualPhase phase)
        {
            switch (phase)
            {
                case VisualPhase.DamageGroup: return new[] { Kind.Area };
                case VisualPhase.Damage: return new[] { Kind.Missile, Kind.Hit, Kind.Other };
                case VisualPhase.Destroy: return new[] { Kind.Destroy, Kind.Missile, Kind.Area, Kind.Hit };
                case VisualPhase.Heal: return new[] { Kind.Heal };
                case VisualPhase.BoardBuff: return new[] { Kind.Buff, Kind.Hit, Kind.Missile, Kind.Other };
                case VisualPhase.Transform: return new[] { Kind.Transform };
                case VisualPhase.HandTransform: return new[] { Kind.Cards };
                case VisualPhase.Create: return new[] { Kind.ToHand, Kind.HandSpawn };
                case VisualPhase.Summon: return new[] { Kind.Spawn, Kind.HandSpawn };
                default: return Array.Empty<Kind>();
            }
        }

        // Whether the client starts an effect of its own for this block: nothing is added to it.
        private static bool ShowsItself(string[][] slots, PowerHistoryBlockStart block)
        {
            string own = StartedBy(slots, block.BlockType, block.Index, block.EffectIndex.GetValueOrDefault());
            // A Questline's stage plays its completion beside whatever its reward does.
            return own.Length > 0 && !ChargeOnly.IsMatch(own) && !own.Contains("QuestlineComplete");
        }

        // The name of the effect the client starts by itself for a block of the card, or "".
        private static string StartedBy(string[][] slots, BlockType type, int option, int effect)
        {
            string At(int slot, int index) => index >= 0 && slots[slot] != null && index < slots[slot].Length ? Name(slots[slot][index]) : "";
            return type == BlockType.TRIGGER ? At(Trigger, effect)
                : option >= 0 ? At(SubOption, option)
                : effect == 0 ? (At(Play, 0).Length > 0 ? At(Play, 0) : At(Additional, 0)) : At(Additional, effect - 1);
        }

        /// <summary>Whether the effect sends new cards to a hand. The client's finds those cards by itself, and shrinks and moves anything
        /// else it is given as a target, which stays like that (a player, 22/12: Abyssal Curse and the boss's portrait).</summary>
        public static bool IsHandSpawn(string prefab) => ToHand.IsMatch(Name(prefab));

        /// <summary>The same for the effect the client starts by itself for a POWER or TRIGGER block of the card.</summary>
        public static bool StartsHandSpawn(string cardId, BlockType type, int option, int effect) =>
            (type == BlockType.POWER || type == BlockType.TRIGGER) && Slots(cardId) is string[][] slots && ToHand.IsMatch(StartedBy(slots, type, option, effect));

        // The play effects that fly the cards their own block makes into a deck. The older ones are named after what they put there.
        private static readonly Regex DeckSpawn = R("(?i:SpawnToDeck)|_Spawn(?:Ambushes|Mines|Monkey|Map|Curses|ForOpponent|CThun|CardPack)_|^GangUp_|^ForgottenTorch_"
            + "|DeadMan_CopyHandToDeck|^(?:AcademicEspionage|ArchbishopBenedictus)_DeckAE|^JAILFX_RatCatcher_SpawnfromDeck");

        /// <summary>Whether the effect the client starts by itself for a POWER block of the card is one of those; null with no client to ask.</summary>
        public static bool? StartsDeckSpawn(string cardId, int option, int effect) =>
            Slots(cardId) is string[][] slots ? DeckSpawn.IsMatch(StartedBy(slots, BlockType.POWER, option, effect)) : null;

        /// <summary>What the card that left a countdown on a player shows as it ticks, with this many turns left: the effect named after that
        /// number, or the one for every turn; with none left, the one that completes it and then its buffs, over the hand and the deck.
        /// Empty when the card keeps none.</summary>
        internal static string[] FindCountdown(string clockId, string giverId, int left, bool hand, bool deck)
        {
            var own = (Slots(giverId) ?? Slots(Regex.Replace(clockId, "[et][0-9]*$", "")))?[SubSpell]?.Where(prefab => !string.IsNullOrEmpty(prefab)).ToArray();
            if (own == null) return Array.Empty<string>();
            string[] First(Func<string, bool> named) => own.Where(prefab => named(Name(prefab))).Take(1).ToArray();
            if (left > 0)
            {
                var numbered = First(name => name.Contains(left + "TurnsLeft_StartOfTurn"));
                // The one for every turn knows only the last two (its TurnSelector): another number would leave it open for good.
                return numbered.Length > 0 || left > 2 ? numbered : First(name => name.EndsWith("_StartOfTurn", StringComparison.Ordinal) && !name.Contains("TurnsLeft"));
            }
            var done = First(name => name.Contains("StartOfTurnComplete"));
            return done.Length == 0 ? done : done.Concat(own.Where(prefab => Name(prefab) is string name && name.Contains("Buff")
                && (name.Contains("Deck") ? deck : hand))).ToArray();
        }

        // The client's shared effect for a drawn card that strikes at once (Shred of Time's own): shadow on the card held up from the draw.
        internal const string DrawnBlow = "ReuseFX_Shadow_DrawAndHold_Cast_Damage_Super:e6596bf1b5430d44ab78f3e608b081bd";

        /// <summary>Whether the client knows the card and has nothing to show for it in this block: no effect it starts by itself and none
        /// that could be named. `held`: the one that is named for a drawn card does not count.</summary>
        internal static bool Blank(PowerHistoryBlockStart block, string cardId, bool lent = false, bool held = false)
        {
            string identity = lent || string.IsNullOrEmpty(block.EffectCardId) ? cardId : block.EffectCardId;
            var slots = Slots(identity);
            return slots != null && (lent || !ShowsItself(slots, block))
                && (slots[SubSpell] == null || slots[SubSpell].All(prefab => string.IsNullOrEmpty(prefab) || held && Name(prefab).Contains("DrawAndHold")));
        }

        // A name that says when it plays only plays then.
        private static bool Fits(string name, PowerHistoryBlockStart block, string cardId)
        {
            bool trigger = block.BlockType == BlockType.TRIGGER, last = trigger && block.TriggerKeyword == (int)GameTag.DEATHRATTLE;
            if (name.Contains("Deathrattle")) return last;
            if (name.Contains("Battlecry") || name.Contains("BattleCry") || name.Contains("Battelcry"))
                // Grand Totem Eys'or calls its end of turn one; a card with no Battlecry can mean nothing else.
                return !trigger || !last && Model.Cards.FromId(cardId) is Model.Card card && card[GameTag.BATTLECRY] == 0;
            if (name.Contains("Trigger") && !name.Contains("ActorTriggers") || name.Contains("EndOfTurn")) return trigger && !last;
            return true;
        }

        // lent: the block is an enchantment's and the card is the one that gave it.
        private static string[] Own(PowerHistoryBlockStart block, string cardId, bool lent = false)
        {
            if (block == null || block.BlockType != BlockType.POWER && block.BlockType != BlockType.TRIGGER) return Array.Empty<string>();
            string identity = lent || string.IsNullOrEmpty(block.EffectCardId) ? cardId : block.EffectCardId;
            var slots = Slots(identity);
            if (slots == null || slots[SubSpell] == null || !lent && ShowsItself(slots, block)) return Array.Empty<string>();
            return slots[SubSpell].Where(prefab => !string.IsNullOrEmpty(prefab) && Fits(Name(prefab), block, identity)).ToArray();
        }

        // Whether this is the one effect of the card that could be named: a name that says little is only trusted then.
        private static bool Only(string[] own) => own.Where(prefab => KindOf(Name(prefab)) != Kind.None).Distinct().Count() == 1;

        /// <summary>The card's own sub-spell for what this block is about to do, or null.</summary>
        internal static SubSpellRecipe Find(PowerHistoryBlockStart block, string cardId, CardType type, VisualPhase phase, bool lent = false, string made = null)
        {
            var kinds = Shows(phase);
            if (kinds.Length == 0) return null;
            var own = Own(block, cardId, lent);
            if (own.Length == 0) return null;
            // remix 9.23 (the user: Lightning Breath shows nothing): a blow kept in two sizes is one cue for everything it hits, in the
            // small size until it takes a second target (PowerHistory.VisualScope.Join). Its play effect only charges it.
            if (phase == VisualPhase.Damage)
            {
                var one = own.Where(prefab => OneTarget.IsMatch(Name(prefab)) && KindOf(Name(prefab)) != Kind.None).ToArray();
                var many = own.Where(prefab => ManyTargets.IsMatch(Name(prefab)) && KindOf(Name(prefab)) != Kind.None).ToArray();
                if (one.Length == 1 && many.Length == 1)
                    return new SubSpellRecipe(one[0], SourceOf(block, type), VisualTargets.Resolved, joined: true, several: many[0]);
            }
            foreach (var kind in kinds)
            {
                var found = own.Where(prefab => KindOf(Name(prefab)) == kind).ToArray();
                if (phase == VisualPhase.HandTransform)
                {
                    found = found.Where(prefab => OnHand.IsMatch(Name(prefab)) && Name(prefab).Contains("Transform")).Distinct().ToArray();
                    // One for each thing it could become (Stonetalon Striker): not guessed.
                    if (found.Length != 1) return null;
                }
                // An unknown name is only trusted when it is the card's one effect; so are a missile that buffs and a hand's spawn on the board.
                if (found.Length == 0 || (kind == Kind.Other || kind == Kind.Missile && phase == VisualPhase.BoardBuff
                    || kind == Kind.HandSpawn && phase == VisualPhase.Summon) && !Only(own)) continue;
                // A side of the board or the whole of it, two sizes of a missile: the first the card names.
                // Two spawns, one for each thing it summons (Tyrax and his grave): the one named after what arrives.
                string arriving = kind == Kind.Spawn && found.Length > 1 && made != null ? new string(made.Where(char.IsLetter).ToArray()) : "";
                string prefab = arriving.Length > 0 && found.FirstOrDefault(one => Name(one).IndexOf(arriving, StringComparison.OrdinalIgnoreCase) >= 0) is string named
                    ? named : found[0];
                if (kind == Kind.Area)
                    return new SubSpellRecipe(prefab, VisualSource.Effect, VisualTargets.None, group: true);
                var source = SourceOf(block, type);
                bool board = kind == Kind.Spawn || kind == Kind.ToHand || kind == Kind.HandSpawn;
                return new SubSpellRecipe(prefab, source, board ? VisualTargets.None : VisualTargets.Resolved, joined: phase == VisualPhase.BoardBuff);
            }
            return null;
        }

        private static VisualSource SourceOf(PowerHistoryBlockStart block, CardType type) =>
            block.BlockType == BlockType.TRIGGER && block.TriggerKeyword == (int)GameTag.DEATHRATTLE ? VisualSource.Dying
                : type == CardType.SPELL || type == CardType.ENCHANTMENT || type == CardType.HERO_POWER ? VisualSource.Hero : VisualSource.Effect;

        /// <summary>How the card itself takes cards out of a hand, or gives those same cards back, or null. Not guessed between two.</summary>
        internal static string FindHandTrip(PowerHistoryBlockStart block, string cardId, bool back, bool lent)
        {
            var own = Own(block, cardId, lent).Where(prefab => Name(prefab) is string name && name.Contains("CardsInHand")
                && (back ? Spawn.IsMatch(name) : name.Contains("Conceal"))).Distinct().ToArray();
            return own.Length == 1 ? own[0] : null;
        }

        /// <summary>The effect that opens a play which shows nothing else: what a Battlecry does to a hand, a deck or its hero, or the one
        /// effect the card has.</summary>
        internal static (string Prefab, bool OnHero, bool OnHand)? FindOpening(PowerHistoryBlockStart block, string cardId, bool handShown, bool handChanged, bool spentCorpses = false)
        {
            var own = Own(block, cardId);
            // A play told in two parts (Deathwing, Mad Aspect's fury and its end) is not told by the first one alone.
            if (own.Any(prefab => Name(prefab).Contains("Resolve"))) return null;
            // The one named after spending Corpses is for when they were spent, in place of the plain one (Vampiric Blood).
            bool Spends(string prefab) => Name(prefab).Contains("ConsumeCorpse");
            bool paid = spentCorpses && own.Any(Spends);
            foreach (string prefab in own)
            {
                string name = Name(prefab);
                if (name.Length == 0 || Waits.IsMatch(name) || Spends(prefab) != paid) continue;
                var kind = KindOf(name);
                bool onHand = OnHand.IsMatch(name);
                // What lands on the hand's cards goes first to the ones that changed; with none to see, only the card's one effect is left.
                if (onHand && !handChanged && !Only(own)) continue;
                if (kind == Kind.ToDeck && !name.Contains("HandToDeck") || kind == Kind.ToHand && !name.Contains("inHand") || kind == Kind.HandSpawn || kind == Kind.Spawn) continue;
                if (kind == Kind.Missile)
                {
                    // A missile with nothing on the board to hit flies to the cards it changes in a hand (Renferal, the Malignant).
                    if (handChanged && !handShown && Only(own)) return (prefab, false, true);
                    continue;
                }
                // A hand that already shows its buff leaves the deck's part to tell.
                if (handShown && !name.Contains("Deck")) continue;
                bool hero = Hero.IsMatch(name);
                if (hero || Only(own) || kind == Kind.Area || onHand || Opening.IsMatch(name)) return (prefab, hero, onHand && handChanged);
            }
            return null;
        }

        /// <summary>What the card draws out of those it steals Health from, or null.</summary>
        internal static string FindAbsorb(PowerHistoryBlockStart block, string cardId) =>
            Own(block, cardId).FirstOrDefault(prefab => Name(prefab) is string name && name.Contains("Absorb") && !name.Contains("Buff") && !name.Contains("Idle"));

        /// <summary>How the card itself raises a card in a hand, or null for the plain golden one. Not guessed between two.</summary>
        internal static string FindHandBuff(PowerHistoryBlockStart block, string cardId)
        {
            var own = Own(block, cardId).Where(prefab => HandBuff.IsMatch(Name(prefab)) && KindOf(Name(prefab)) != Kind.None).Distinct().ToArray();
            return own.Length == 1 ? own[0] : null;
        }

        internal static bool IsHandBuff(string prefab) => HandBuff.IsMatch(Name(prefab));

        /// <summary>How the card itself sends a made card into a deck, or null: its own flight in place of the plain one.</summary>
        internal static string FindDeckSpawn(PowerHistoryBlockStart block, string cardId) =>
            Own(block, cardId).FirstOrDefault(prefab => Name(prefab) is string name && name.Contains("SpawnToDeck") && !name.Contains("DeckAE")
                && !name.Contains("CardOverDeck") && !Waits.IsMatch(name));

        /// <summary>The slot of the chosen option's effect (0 or 1) in its card's Choose One effects. Some cards keep the two in the other
        /// order than their options (the user: Treenforcements shows nothing with either one); the option's own card says which is which.
        /// The order stays unless the two are plainly crossed.</summary>
        public static int ChosenSlot(string cardId, int option)
        {
            var effects = Slots(cardId)?[SubOption];
            if (effects == null || effects.Length != 2 || option < 0 || option > 1 || effects[0] == effects[1]) return option;
            string plain = cardId.StartsWith("CORE_", StringComparison.Ordinal) ? cardId.Substring(5) : cardId;
            string Of(string letter) => (Slots(cardId + letter) ?? Slots(plain + letter))?[Play]?.FirstOrDefault();
            string first = Of("a"), second = Of("b");
            return !string.IsNullOrEmpty(first) && !string.IsNullOrEmpty(second) && first == effects[1] && second == effects[0] ? 1 - option : option;
        }

        /// <summary>The trigger effect of a card in the hand whose block changes only itself (an upgraded Spellstone, a Corrupt or Infuse
        /// spell). The client places a trigger's effect by its card's type, and a spell's on its hero: named as a sub-spell it lands on
        /// the card (SubSpellController puts it at its source).</summary>
        public static string HandUpgrade(string cardId, int effectIndex)
        {
            var slots = Slots(cardId);
            return slots?[Trigger] != null && effectIndex >= 0 && effectIndex < slots[Trigger].Length && slots[Trigger][effectIndex] is string own
                && own.Length > 0 ? own : null;
        }

        // The effect nearly every Corrupt card and every Infuse card names as its own.
        internal const string SharedCorrupt = "Corrupt_Upgrade_Impact.prefab:c53c79d778305e34882d938ef11b46d2",
            SharedInfuse = "REVFX_Infuse_Upgrade_Impact.prefab:54254e969f3ac8043bad0e236596c2ff";

        /// <summary>The same for a card that changes by its Corrupt (1524) or Infuse (2456): the later cards name no effect (Dreaming Drake; the user, 22/12:
        /// "la animacion de corrupcion sigue sin andar"), so the keyword's shared one is shown.</summary>
        public static string HandUpgrade(string cardId, int effectIndex, int keyword) =>
            HandUpgrade(cardId, effectIndex) ?? (Slots(cardId) == null || effectIndex < 0 ? null
                : keyword == 1524 ? SharedCorrupt : keyword == 2456 ? SharedInfuse : null);
    }
}
