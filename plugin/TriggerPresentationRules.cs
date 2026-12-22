using System;
using System.Linq;

// How a TRIGGER block is headed on the wire, so the pinned client animates it where it happens: the TriggerKeyword a keyword
// activation carries and the target the block names. Client-free; NativeMatch applies it to each TRIGGER block it sends
// (MarkTriggerKeyword, and the target where it converts a block start) and native-bindings-logic tests it.
//
// TriggerSpellController.GetActorTriggerSpellType maps a block's TriggerKeyword to the source actor's keyword spell and plays
// its ACTION state (the burst on the minion) while it holds the bauble, then runs the CardDef trigger effect and the block's
// rows. Keyword 0 plays only the CardDef slot: a spent Spellburst's icon was just torn down by its own TAG_CHANGE, with no burst.
internal static class TriggerPresentationRules
{
    internal const int TriggerVisual = 32, Deathrattle = 217, Poisonous = 363, Inspire = 403, Lifesteal = 685, Overkill = 923,
        Spellburst = 1427, Frenzy = 1637, HonorableKill = 1920, Overheal = 2821, Venomous = 2853, EndOfTurnTrigger = 3744,
        Corrupt = 1524, Infuse = 2456, Shrine = 1057;

    // Every keyword GetActorTriggerSpellType turns into an actor spell in the pinned client (37.0): POISONOUS and
    // NON_KEYWORD_POISONOUS, VENOMOUS, INSPIRE, BACON_RALLY, LOCK, LIFESTEAL and LIFESTEAL_DAMAGES_OPPOSING_HERO, OVERKILL,
    // SPELLBURST, NON_KEYWORD_SPELLBURST and COUNTER, FRENZY, HONORABLE_KILL, AVENGE, and TRIGGER_VISUAL, OVERHEAL and
    // END_OF_TURN_TRIGGER (the entity's own trigger bauble, Entity.GetTriggerSpellType).
    internal static readonly int[] ClientAnimated = { 363, 1944, 2853, 403, 4204, 4414, 685, 1675, 923, 1427, 2672, 340, 1637, 1920,
        2129, 32, 2821, 3744 };

    // One-shot keywords that their own activation spends: it clears the tag on its source, which also retires the bauble.
    internal static readonly int[] Spent = { Spellburst, Frenzy };

    // Printed trigger baubles, in the order a card that prints several is headed: the client plays the same entity trigger
    // spell for each. Every non-keyword TRIGGER of such a card in play is its printed trigger's activation (retail).
    internal static readonly int[] Printed = { TriggerVisual, EndOfTurnTrigger, Overheal };

    // In-hand transforms with a keyword effect of their own: a TRIGGER from a card in hand that changes that card itself
    // (CHANGE_ENTITY) is its Corrupt or Infuse, headed with the keyword the card prints. No actor spell is keyed on these;
    // TriggerSpellController plays the auxiliary trigger spell its prefab lists for the block's keyword
    // (m_AuxiliaryTriggerSpells, GetAuxiliaryTriggerSpell), and keyword 0 matches none, so the card was just swapped.
    internal static readonly int[] HandTransform = { Corrupt, Infuse };

    // The keywords the engine itself puts on its activations (TaskQueue/PowerHistory): left as they are.
    internal static readonly int[] EngineHeaded = { Deathrattle, Poisonous, Inspire, Lifesteal, Overkill, HonorableKill, Overheal };

    // A TAG_CHANGE among the block's own rows, on the block's source, that spends a one-shot keyword: the keyword, or 0.
    internal static int SpentBy(int tag, int value) => value == 0 && Array.IndexOf(Spent, tag) >= 0 ? tag : 0;

    // The printed bauble keyword of a card (printed(tag) is the card's value of that tag), or 0.
    internal static int PrintedBy(Func<int, int> printed) => Printed.FirstOrDefault(tag => printed(tag) == 1);

    // The in-hand transform keyword of a card that changes itself in hand (printed(tag) is the card's value; Infuse prints
    // its count), or 0.
    internal static int HandTransformBy(Func<int, int> printed) => HandTransform.FirstOrDefault(tag => printed(tag) != 0);

    // The target a TRIGGER block names. The client aims a trigger's single-target effect at the block's target first
    // (Spell.AddSinglePowerTarget_FromBlockStart), then at a META_DATA TARGET, then at the first other card the block's rows
    // touch. A trigger answering its own event (it dealt or took damage, it attacked) was queued with itself as the target,
    // so Chill-o-matic's frost burst landed on Chill-o-matic while the enemy it hit froze. A block never names its own
    // source: 0, and the effect finds the character the block acts on.
    internal static int TriggerTarget(int source, int target) => target == source ? 0 : target;

    // remix 8.39: whether a TRIGGER block keeps the card it names as Target once its rows are known. The pinned client's moving
    // FX (SpellMoveToTarget) flies to the block's Target before any META_DATA TARGET, so a block whose rows never touch its
    // Target (the event's card: Knife Juggler's summoned minion, the enemy minion a Secret answers) sends its FX there while
    // the effect lands elsewhere. `touched` holds every entity the block's rows change, reveal, create, attach to or name.
    internal static bool KeepsTarget(int target, System.Collections.Generic.ICollection<int> touched) => target == 0 || touched.Contains(target);

    // One row of a sent packet as AimedTarget reads it (NativeMatch builds them from its wire rows, tests from stand-ins).
    internal sealed class AimRow
    {
        internal bool Start, End;
        internal int BlockType, Source, Target;           // a block start
        internal int Entity, Tag;                         // the row's own entity; a TAG_CHANGE's tag
        internal int MetaType = -1, MetaData;             // a META_DATA row (-1: not one)
        internal int[] Info = Array.Empty<int>();         // META_DATA Info, or a SUB_SPELL_START's targets
        internal int Attached;                            // ATTACHED of an entity the row creates or shows (an enchantment)
        internal bool Created;                            // a FULL_ENTITY
        internal static AimRow BlockStart(int type, int source, int target) => new AimRow { Start = true, BlockType = type, Source = source, Target = target };
        internal static AimRow BlockEnd() => new AimRow { End = true };
    }

    internal const int TriggerBlock = 5, MetaTarget = 0, MetaDamage = 1, MetaHealing = 2, ControllerTag = 50;

    // remix 8.42: the header Target of the TRIGGER block that starts at rows[at], once its rows are known. 8.39 sent Target 0
    // whenever the rows never touch the Target (the event's card: Knife Juggler's summoned minion, the enemy a Secret answers),
    // since the client's moving FX flies to the header Target before any META_DATA TARGET. A block with no TARGET row and
    // nothing in its header left the client to guess from its rows (Spell.AddSinglePowerTarget_FromAnyPower), and spells that
    // aim only at the header had nothing at all: Sylvanas's stolen minion, the hits of a trigger fired by a spell (Haleh after
    // Deathborne). So an untouched header names the card the block's own rows (not its nested blocks') aim at: its first
    // META_DATA TARGET (Data 0 or the source), else the minion it takes control of, else the character an enchantment it
    // creates is attached to (a buff), else the first character it hits. Only a block that aims at no character is sent with
    // Target 0. A touched Target, a block still open at the packet's end and a header of 0 are left as they are.
    // `character` says whether an entity is a minion or a hero.
    internal static int AimedTarget(System.Collections.Generic.IReadOnlyList<AimRow> rows, int at, Func<int, bool> character)
    {
        var start = rows[at];
        if (!start.Start || start.BlockType != TriggerBlock || start.Target == 0) return start.Target;
        var touched = new System.Collections.Generic.HashSet<int>();
        int explicitAim = 0, controlAim = 0, attachAim = 0, hitAim = 0;
        bool closed = false;
        bool Aimable(int id) => id != 0 && id != start.Source && character(id);
        for (int next = at + 1, depth = 0; next < rows.Count; next++)
        {
            var row = rows[next];
            if (row.Start) { depth++; touched.Add(row.Source); touched.Add(row.Target); continue; }
            if (row.End) { if (depth-- == 0) { closed = true; break; } continue; }
            touched.Add(row.Entity);
            touched.UnionWith(row.Info);
            if (row.Attached != 0) touched.Add(row.Attached);
            if (depth != 0) continue;
            if (row.MetaType == MetaTarget && row.Info.Length > 0 && (row.MetaData == 0 || row.MetaData == start.Source))
            {
                if (explicitAim == 0) explicitAim = row.Info.FirstOrDefault(Aimable);
            }
            else if (row.MetaType is MetaDamage or MetaHealing && row.Info.Length > 0)
            {
                if (hitAim == 0) hitAim = row.Info.FirstOrDefault(Aimable);
            }
            else if (row.Tag == ControllerTag && controlAim == 0 && Aimable(row.Entity)) controlAim = row.Entity;
            if (row.Created && attachAim == 0 && Aimable(row.Attached)) attachAim = row.Attached;
        }
        if (!closed || KeepsTarget(start.Target, touched)) return start.Target;
        return explicitAim != 0 ? explicitAim : controlAim != 0 ? controlAim : attachAim != 0 ? attachAim : hitAim;
    }

    // remix 8.47 (the user: Elder Jari's Mystic Barrier played its armor twice): a TRIGGER block of a card in the hand whose rows
    // change nothing but that card (a Spellstone's upgrade when its event happens: Jasper on Armor, Ruby, Emerald, Pearl...) is
    // shown as retail shows it, by the card changing in the hand alone: no effect of its own (EffectIndex -1) and no Target.
    // The block that starts at rows[at] must be closed in `rows`; a row of any other entity (a nested block's too) says no.
    internal static bool HandSelfChange(System.Collections.Generic.IReadOnlyList<AimRow> rows, int at)
    {
        var start = rows[at];
        if (!start.Start || start.BlockType != TriggerBlock || start.Source == 0) return false;
        bool Own(int id) => id == 0 || id == start.Source;
        for (int next = at + 1, depth = 0; next < rows.Count; next++)
        {
            var row = rows[next];
            if (row.Start) { if (!Own(row.Source) || !Own(row.Target)) return false; depth++; continue; }
            if (row.End) { if (depth-- == 0) return true; continue; }
            if (!Own(row.Entity) || !Own(row.Attached) || row.Info.Any(id => !Own(id))) return false;
        }
        return false;
    }

    // The CardDef trigger effect a TRIGGER block plays is its EffectIndex slot (TriggerSpellController.InitEffect,
    // Card.GetTriggerEffect), whatever keyword heads it. Every Rumble Run Shrine (SHRINE) keeps the FX of its fall into its
    // sleeping form there (Dormant_Trigger_SleepsyBeeps_FX, which puts its actor to sleep): slot 0, or slot 1 after the
    // printed Deathrattle's FX of a Shrine that prints DEATHRATTLE (TRLA_106). Its own text's FX, if any, is the next slot
    // (37.0: 11 Shrines hold an impact FX there; for the rest the index is out of range and plays nothing). The engine heads
    // every TRIGGER with EffectIndex 0, so each activation of a living Shrine played its fall: the Shrine vanished, leaving
    // its stats, and could not be targeted until a later refresh brought it back (remix 8.36, Halazzi's Guise).
    internal static int ShrineSleepSlot(Func<int, int> printed) => printed(Deathrattle) != 0 ? 1 : 0;

    // The FX slot of a TRIGGER from a card in play: a Shrine's triggers other than its Deathrattle (its fall) skip its sleep FX.
    // An empty boundary (-1) stays as it is.
    internal static int ShrineEffectIndex(Func<int, int> printed, int keyword, int effectIndex) =>
        effectIndex < 0 || keyword == Deathrattle || printed(Shrine) != 1 ? effectIndex : ShrineSleepSlot(printed) + 1;
}
