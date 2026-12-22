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
    // Remix: Murder at Castle Nathria and Maw and Disorder without Demon Hunter cards.
    internal static partial class RemixNathria
    {
        private delegate void Act(Game game, Controller me, IEntity source, IPlayable target);

        private static ISimpleTask Do(Act act) => Run((game, controller, source, target, stack) =>
            act(game, controller, source, target));

        private static Power Cry(Act act) => new Power { PowerTask = Do(act) };
        private static Power Rattle(Act act) => new Power { DeathrattleTask = Do(act) };

        private static Power Place(LocationTargetKind kind, Act act, bool friendly = false) => new Power
        {
            LocationActivation = new LocationActivation
            {
                Target = kind,
                Task = Do(act),
                TargetCondition = friendly ? (Func<Controller, IPlayable, bool>)((c, t) => t?.Controller == c) : null
            }
        };

        private static Power EndOfTurn(Act act) => new Power { Trigger = AtTurnEnd(Do(act)) };

        private static Power After(TriggerType type, TriggerSource who, Act act) => new Power { Trigger = new Trigger(type)
        {
            TriggerSource = who,
            SingleTask = Do(act)
        } };

        private static Action<Card> Friendly => Targets((PlayReq.REQ_TARGET_TO_PLAY, 0), (PlayReq.REQ_MINION_TARGET, 0),
            (PlayReq.REQ_FRIENDLY_TARGET, 0));
        private static Action<Card> AnyMinion => Targets((PlayReq.REQ_TARGET_TO_PLAY, 0), (PlayReq.REQ_MINION_TARGET, 0));
        private static Action<Card> EnemyMinion => Targets((PlayReq.REQ_TARGET_TO_PLAY, 0), (PlayReq.REQ_MINION_TARGET, 0),
            (PlayReq.REQ_ENEMY_TARGET, 0));
        private static Action<Card> EnemyIfAny => Targets((PlayReq.REQ_TARGET_IF_AVAILABLE, 0), (PlayReq.REQ_MINION_TARGET, 0),
            (PlayReq.REQ_ENEMY_TARGET, 0));

        // Infuse: in hand, after enough friendly minions die, the card becomes its infused printing.
        // The infused printing of a card; most are named after it with a "t".
        private static string Soaked(string id) => id == "REV_336" ? "REV_336t4" : id == "REV_350" ? "REV_350t2" : id + "t";

        // "Infuse (@ Beasts)": the deaths that count for a card whose Infuse names a tribe (by its uninfused id).
        private static readonly System.Collections.Generic.Dictionary<string, Func<Minion, bool>> InfuseFilters =
            new System.Collections.Generic.Dictionary<string, Func<Minion, bool>>();

        /// <summary>Whether this friendly death Infuses `card` (Afterlife Attendant counts deck cards with it too).</summary>
        internal static bool InfuseCounts(Card card, Minion fallen) =>
            !InfuseFilters.TryGetValue(card.Id, out var counts) || counts(fallen);

        // The friendly deaths an Infuse card in hand still needs (the printing's TAG_SCRIPT_DATA_NUM_1 is the whole count).
        private static int SecondInfuseLeft(IPlayable card) =>
            Math.Max(0, card.Card[GameTag.TAG_SCRIPT_DATA_NUM_2] - card[GameTag.TAG_SCRIPT_DATA_ENT_1]);
        // An Infused form that Infuses again ("Infuse (@): Summon all 3!") counts on to the plain card's second count, its
        // TAG_SCRIPT_DATA_NUM_2 (the souls carry through the change).
        private static int InfuseAgainLeft(IPlayable card) =>
            Cards.FromId(card.Card.Id.Substring(0, card.Card.Id.Length - 1)) is Card plain
                ? Math.Max(0, plain[GameTag.TAG_SCRIPT_DATA_NUM_2] - card[GameTag.TAG_SCRIPT_DATA_ENT_1]) : 0;
        internal static int InfuseLeft(IPlayable card) =>
            Math.Max(0, card.Card[GameTag.TAG_SCRIPT_DATA_NUM_1] - card[GameTag.TAG_SCRIPT_DATA_ENT_1]);

        private static Trigger Infuses(string into) => new Trigger(TriggerType.DEATH)
        {
            TriggerActivation = TriggerActivation.HAND,
            TriggerSource = TriggerSource.FRIENDLY,
            SingleTask = Run((game, controller, source, target, stack) =>
            {
                var held = (IPlayable)source;
                // Friendly minions Infuse; a weapon's death also raises DEATH.
                if (held.Zone != controller.HandZone || !(target is Minion fallen) || !InfuseCounts(held.Card, fallen)) return;
                int souls = ++held[GameTag.TAG_SCRIPT_DATA_ENT_1];
                if (!held.Card.IsSameCardAs(Cards.FromId(into)) && souls >= Math.Max(1, held.Card[GameTag.TAG_SCRIPT_DATA_NUM_1]))
                    Generic.ChangeEntityBlock.Invoke(controller, held, Cards.FromId(into), false);
            })
        };

        /// <summary>An Infuse card and its Infused printing. The Infuse trigger (in hand) is added to the plain printing's own
        /// trigger, which keeps working on the board (it used to be overwritten: Party Favor Totem never summoned). `counts`
        /// limits the deaths that Infuse it ("Infuse (@ Beasts)").</summary>
        internal static void Infused(Remix2019Registrar R, int dbf, string id, Power plain, int infusedDbf, Power infused,
            Action<Card> more = null, Func<Minion, bool> counts = null)
        {
            plain.Trigger = plain.Trigger == null ? Infuses(Soaked(id)) : new MultiTrigger(plain.Trigger, Infuses(Soaked(id)));
            if (counts != null) InfuseFilters[id] = counts;
            // Afterlife Attendant (MAW_031) Infuses deck cards: one that reached its count turns Infused when drawn.
            R.Card(dbf, id, plain, card =>
            {
                more?.Invoke(card);
                // "Infuse (@)" counts down in hand: TAG_SCRIPT_DATA_NUM_1 is the deaths still needed.
                // "Infuse ({0})" (ScriptDataNum1Num2 text) prints the same count; "Infuse ({1})", a second Infuse, the deaths
                // left to the printing's TAG_SCRIPT_DATA_NUM_2 (Gargon Companions). "Manathirst ({1})" stays as printed.
                if (card.Text?.Contains("(@") == true || card.Text?.Contains("Infuse ({0})") == true) Shows(InfuseLeft)(card);
                if (card.Text?.Contains("Infuse ({1})") == true) ShowsSecond(SecondInfuseLeft)(card);
                HandHistoryRules.RegisterDrawn(card.AssetId, held =>
                {
                    if (held.Card.IsSameCardAs(card) && held[GameTag.TAG_SCRIPT_DATA_ENT_1] >= Math.Max(1, held.Card[GameTag.TAG_SCRIPT_DATA_NUM_1]))
                        Generic.ChangeEntityBlock.Invoke(held.Controller, held, Cards.FromId(Soaked(id)), false);
                });
            });
            R.Card(infusedDbf, Soaked(id), infused, card =>
            {
                more?.Invoke(card);
                if (card.Text?.Contains("(@") == true && card.Id == id + "t") Shows(InfuseAgainLeft)(card);
            });
        }

        private static Trigger Elusive(TriggerType when, bool hidden) => new Trigger(when)
        {
            TriggerSource = TriggerSource.FRIENDLY,
            SingleTask = Run((game, controller, source, target, stack) =>
            {
                if (!(source is Enchantment conscience) || !(conscience.Target is Minion cleared)) return;
                cleared[GameTag.CANT_BE_TARGETED_BY_SPELLS] = hidden ? 1 : 0;
                cleared[GameTag.CANT_BE_TARGETED_BY_HERO_POWERS] = hidden ? 1 : 0;
            })
        };

        private static ICharacter[] Enemies(Controller me) =>
            Foes(me).Cast<ICharacter>().Append(me.Opponent.Hero).ToArray();

        private static ICharacter[] Everyone(Game game) => AllMinions(game).Cast<ICharacter>()
            .Append(game.Player1.Hero).Append(game.Player2.Hero).ToArray();

        private static void Recruits(Game game, Controller me, IEntity source, int count, Action<Minion> then = null)
        {
            for (int i = 0; i < count; i++)
            {
                var recruit = Summon(game, me, source, Cards.FromId("CS2_101t"));
                if (recruit != null) then?.Invoke(recruit);
            }
        }

        private static void Treants(Game game, Controller me, IEntity source, string id)
        {
            for (int i = 0; i < 2; i++) Summon(game, me, source, Cards.FromId(id));
        }

        private static void Skeleton(Game game, Controller me, IEntity source) =>
            Summon(game, me, source, Cards.FromId("REV_845"));

        private static bool Imp(IPlayable card) => card is Minion && IsImp(card.Card);

        private static Card[] DeadImps(Game game, Controller me) => Remix2019.FriendlyDead(game, me).Where(IsImp).ToArray();

        private static void Mark(Game game, Controller me, IEntity source, string id) =>
            new AddEnchantmentTask(id, EntityType.CONTROLLER).Process(game, me, source, null);

        private static void Transform(Minion minion, Card into) =>
            Generic.TransformBlock.Invoke(minion.Controller, into, minion);

        private static void Shift(Game game, IEntity source, Minion minion, int delta)
        {
            int cost = minion.Card.Cost + delta;
            var pool = Remix2019.Pool(game, source, c => IsMinion(c) && c.Cost == cost);
            if (pool.Length > 0) Transform(minion, Pick(game, pool));
        }

        // "Destroy it after ...": the chosen minion is marked and watches for the event.
        private static void Accuse(Remix2019Registrar R, int dbf, string id, int markDbf, string mark, Func<Trigger> when) =>
            WhenAccused(R, dbf, id, markDbf, mark, when);

        private static void WhenAccused(Remix2019Registrar R, int dbf, string id, int markDbf, string mark, Func<Trigger> when)
        {
            R.Card(dbf, id, new Power { PowerTask = new AddEnchantmentTask(mark, EntityType.TARGET) }, AnyMinion);
            R.Token(markDbf, mark, new Power { Trigger = when() });
        }

        private static ISimpleTask Doom => Do((game, me, source, target) =>
        {
            if (((Enchantment)source).Target is Minion accused) accused.Destroy();
        });

        internal static void Apply(Action<int, string, Action<Card>> register)
        {
            var R = new Remix2019Registrar(register);
            DruidHunter(R);
            MagePaladinPriest(R);
            RogueShaman(R);
            WarlockWarrior(R);
            Neutrals(R);
        }

        private static void DruidHunter(Remix2019Registrar R)
        {
            R.Card(77490, "REV_307", Cry((game, me, source, target) =>
            {
                if (target is ICharacter victim) Damage(source, victim, 2, true);
                Summon(game, me, source, Cards.FromId("REV_336t2"));
            }), Targets((PlayReq.REQ_TARGET_TO_PLAY, 0)));
            R.Card(77654, "REV_313", Cry((game, me, source, target) => Discover(game, me, source,
                ClassPool(game, source, me.HeroClass, IsSpell), ChoiceAction.HAND, Do((g, c, s, found) =>
                {
                    for (int i = 0; i < 2; i++) Enchant(g, s, "AV_119e", found);
                }))));
            R.Card(77679, "REV_314", Cry((game, me, source, target) => Mark(game, me, source, "REV_314e")));
            R.Token(77680, "REV_314e", After(TriggerType.AFTER_CAST, TriggerSource.FRIENDLY, (game, me, source, target) =>
            {
                if (game.CurrentEventData?.EventSource is Spell spell && School(spell.Card, Nature))
                    Summon(game, me, source, Cards.FromId("REV_314t"));
            }));
            R.Keep(77703, "REV_314t");
            R.Card(77761, "REV_318", Cry((game, me, source, target) =>
            {
                Draw(game, me, c => c is Spell && School(c.Card, Nature));
                if (me.BaseMana < 10) { me.BaseMana++; me.UsedMana++; }
            }));
            R.Card(78383, "REV_319", Rattle((game, me, source, target) => Draw(game, me, c => c is Minion, card =>
            {
                for (int i = Math.Min(8, card.Cost); i > 0; i--) Enchant(game, source, "AV_114e", card);
            })));
            Infused(R, 78261, "REV_336", Cry((game, me, source, target) => Treants(game, me, source, "REV_336t2")),
                86776, Cry((game, me, source, target) => Treants(game, me, source, "REV_336t3")));
            R.Keep(86213, "REV_336t2"); R.Keep(86214, "REV_336t3");
            R.Card(78509, "REV_365", Cry((game, me, source, target) =>
            {
                var pool = ClassPool(game, source, CardClass.DRUID, c => IsSpell(c) && !c.ChooseOne && !c.IsSecret && !c.IsQuest);
                for (int i = 0; i < 8 && pool.Length > 0 && game.State == State.RUNNING && me.Choice == null; i++)
                    CastCopy(game, me, source, Pick(game, pool));
            }));
            R.Card(79748, "MAW_024", Cry((game, me, source, target) =>
            {
                Mark(game, me, source, "MAW_001e2");
                new AddEnchantmentTask("MAW_001e2", EntityType.OP_CONTROLLER).Process(game, me, source, null);
            }));
            // One on each player, both the caster's: each draws at the start of the turn of the player it is on.
            R.Token(79610, "MAW_001e2", new Power { Trigger = new Trigger(TriggerType.TURN_START)
            {
                TriggerSource = TriggerSource.ALL,
                EitherTurn = true,
                SingleTask = Do((game, me, source, target) =>
                {
                    var drawer = ((Enchantment)source).Target.Controller;
                    if (drawer == game.CurrentPlayer) Generic.Draw(drawer);
                })
            } });
            R.Card(79757, "MAW_025", new Power(), card => card.Tags[GameTag.CHOOSE_ONE] = 1);
            R.Card(79758, "MAW_025a", Cry((game, me, source, target) => (target as Minion)?.Silence()), AnyMinion);
            R.Card(79759, "MAW_025b", Cry((game, me, source, target) =>
            {
                if (target is Minion minion) Enchant(game, source, "MAW_025e", minion);
            }), AnyMinion);
            R.Token(79761, "MAW_025e", new Power { Enchant = new Enchant(new Effect(GameTag.IMMUNE, EffectOperator.SET, 1))
                { IsOneTurnEffect = true } });

            Infused(R, 78264, "REV_350", Cry((game, me, source, target) => Treants(game, me, source, "REV_350t")),
                79832, Cry((game, me, source, target) =>
                {
                    for (int i = 0; i < 2; i++)
                    {
                        Summon(game, me, source, Cards.FromId("REV_350t"),
                            with: born => Buff(game, source, born, 1, 2));
                    }
                }));
            R.Keep(78265, "REV_350t");
            R.Card(78273, "REV_356", Rattle((game, me, source, target) => Summon(game, me, source, Cards.FromId("REV_350t"))));
            // remix 9.12 (the user: the Dormant do not count): the client reads the turns left from this enchantment, each card's own.
            R.Token(78407, "REV_360te", new Power());
            R.Token(78409, "REV_360t1e", new Power());
            R.Token(78413, "REV_360t2e", new Power());
            R.Card(78406, "REV_360t", new Power(), card => card.Dormant = new DormantDefinition(1, "REV_360te"));
            R.Card(78408, "REV_360t1", new Power(), card => card.Dormant = new DormantDefinition(2, "REV_360t1e"));
            R.Card(78410, "REV_360t2", new Power(), card => card.Dormant = new DormantDefinition(3, "REV_360t2e",
                onAwaken: new WeaponTask("REV_360t4")));
            R.Keep(78502, "REV_360t4");
            string[] seeds = { "REV_360t", "REV_360t1", "REV_360t2" };
            R.Card(78412, "REV_360", Cry((game, me, source, target) =>
                Summon(game, me, source, Cards.FromId(Pick(game, seeds)))));
            R.Card(78419, "REV_363", Cry((game, me, source, target) =>
            {
                foreach (var seed in seeds) Summon(game, me, source, Cards.FromId(seed));
            }));
            R.Card(78420, "REV_364", Cry((game, me, source, target) =>
            {
                if (target is ICharacter victim) Damage(source, victim, 3, true);
                Summon(game, me, source, Cards.FromId(Pick(game, seeds)));
            }), Targets((PlayReq.REQ_TARGET_TO_PLAY, 0)));
            R.Card(78418, "REV_362", Place(LocationTargetKind.Minion, (game, me, source, target) =>
            {
                if (!(target is Minion pet)) return;
                Buff(game, source, pet, 2, 0);
                if (pet.IsRace(Race.BEAST)) RemixKit.GainRush(pet);
            }, friendly: true));
            R.Card(84345, "REV_369", Cry((game, me, source, target) =>
            {
                foreach (var foe in Some(game, Foes(me), 3))
                {
                    int amount = 6 + me.CurrentSpellPower;
                    int excess = Math.Max(0, amount - foe.Health);
                    Damage(source, foe, amount);
                    if (excess > 0) Damage(source, me.Opponent.Hero, excess);
                }
            }));
            // Shadehound: whenever it attacks, your other Beasts get +2/+2 (both printings); only Beast deaths Infuse it.
            Power Pack() => After(TriggerType.ATTACK, TriggerSource.SELF, (game, me, source, target) =>
            {
                foreach (var beast in Mine(me).Where(m => m != source && m.IsRace(Race.BEAST))) Buff(game, source, beast, 2, 2);
            });
            Infused(R, 79552, "MAW_009", Pack(), 79554, Pack(), counts: fallen => fallen.IsRace(Race.BEAST));
            R.Card(79555, "MAW_010", new Power { Trigger = new Trigger(TriggerType.AFTER_PLAY_CARD)
            {
                TriggerSource = TriggerSource.ENEMY,
                SingleTask = ComplexTask.Secret(Do((game, me, source, target) => Damage(source, me.Opponent.Hero, 6, true))),
                Condition = new SelfCondition(p => p.Controller.NumCardsPlayedThisTurn >= 3)
            } });
            // Defense Attorney Nathanos: gains the Deathrattle of the friendly minion it Discovers, then triggers it (as AV_317
            // copies one: from that minion's body in the graveyard, its gained Deathrattles too).
            R.Card(79556, "MAW_011", Cry((game, me, source, target) => Discover(game, me, source,
                Remix2019.FriendlyDead(game, me).Where(c => c[GameTag.DEATHRATTLE] == 1)
                    .Distinct(SabberStoneCore.Identity.CardIdentity.Comparer).ToArray(),
                ChoiceAction.STACK, Do((g, c, s, shown) =>
                {
                    if (shown == null || !(s is Minion nathanos)) return;
                    var donor = c.GraveyardZone.LastOrDefault(d => d is Minion && d != shown && d.Card.IsSameCardAs(shown.Card));
                    if (donor == null) return;
                    var had = nathanos.AppliedEnchantments?.ToArray() ?? Array.Empty<Enchantment>();
                    PayloadRules.GainDeathrattles(nathanos, donor, "MAW_011e");
                    foreach (var gained in nathanos.AppliedEnchantments?.Except(had).ToArray() ?? Array.Empty<Enchantment>())
                    {
                        var task = gained.Power?.DeathrattleTask;
                        if (task != null)
                            g.TaskQueue.Enqueue(in task, nathanos.Controller, nathanos, gained, triggerKeyword: (int)GameTag.DEATHRATTLE);
                    }
                }))));
        }

        private static void MagePaladinPriest(Remix2019Registrar R)
        {
            R.Card(77659, "REV_505", Cry((game, me, source, target) =>
            {
                for (int i = 0; i < 2; i++) Skeleton(game, me, source);
                me.Hero.GainArmor((IPlayable)source, 4);
            }));
            R.Card(84169, "REV_845", Rattle((game, me, source, target) =>
            {
                var foes = Enemies(me).Where(c => c.Health > 0).ToArray();
                if (foes.Length > 0) Damage(source, Pick(game, foes), 2);
            }));
            R.Card(78371, "REV_513", EndOfTurn((game, me, source, target) =>
            {
                if (!SecretRules.Controls(me)) return;
                foreach (var enemy in Enemies(me)) Damage(source, enemy, 2);
            }));
            R.Card(78508, "REV_516", new Power { Trigger = new Trigger(TriggerType.AFTER_ATTACK)
            {
                TriggerSource = TriggerSource.OP_MINIONS,
                Condition = new SelfCondition(p => p is Minion && !p.Controller.Opponent.BoardZone.IsFull),
                SingleTask = ComplexTask.Secret(Do((game, me, source, target) =>
                {
                    if (!(game.CurrentEventData?.EventSource is Minion attacker)) return;
                    var copy = Generic.Copy(me, source, attacker, Zone.PLAY) as Minion;
                    if (copy != null && copy.Health > 0)
                        Adventures.DungeonRun.BossHelpers.ForcedAttack(copy, me.Opponent.Hero);
                }))
            } });
            Infused(R, 84354, "REV_601", Cry((game, me, source, target) =>
                {
                    if (target is ICharacter victim) Damage(source, victim, 3, true);
                }), 84355, Cry((game, me, source, target) =>
                {
                    if (target is ICharacter victim) Damage(source, victim, 3, true);
                    AddToHand(me, source, Cards.FromId("REV_601"));
                }), Targets((PlayReq.REQ_TARGET_TO_PLAY, 0)));
            R.Card(84356, "REV_602", Place(LocationTargetKind.Minion, (game, me, source, target) =>
            {
                if (target is Minion minion) minion.IsFrozen = true;
                Skeleton(game, me, source);
            }));
            R.Card(79482, "REV_840", Cry((game, me, source, target) =>
            {
                var all = AllMinions(game);
                foreach (var minion in all) Damage(source, minion, 2, true);
                int killed = all.Count(m => m.Health <= 0);
                game.DeathProcessingAndAuraUpdate();
                for (int i = 0; i < killed; i++) Skeleton(game, me, source);
            }));
            R.Card(79596, "MAW_013", Cry((game, me, source, target) =>
            {
                if (target is Minion gone) gone.Controller.SetasideZone.Add(gone.Controller.BoardZone.Remove(gone));
            }), AnyMinion);
            R.Card(84351, "MAW_101", new Power { Aura = new AdaptiveCostEffect(p => p.Controller.SecretZone.Count * 3) });

            R.Card(79741, "REV_842", Cry((game, me, source, target) =>
            {
                if (!(target is Minion recruit)) return;
                Buff(game, source, recruit, 3, 3);
                recruit.HasTaunt = true;
            }), card =>
            {
                card.SetPlayRequirements(new System.Collections.Generic.Dictionary<PlayReq, int>
                    { { PlayReq.REQ_TARGET_TO_PLAY, 0 }, { PlayReq.REQ_MINION_TARGET, 0 } });
                card.SourceTargetingPredicate = (_, chosen) => chosen.Card.Name == "Silver Hand Recruit";
            });
            R.Card(78080, "REV_947", Cry((game, me, source, target) =>
                Discover(game, me, source, ClassPool(game, source, CardClass.PALADIN, c => true))));
            R.Card(78081, "REV_948", Cry((game, me, source, target) => Discover(game, me, source,
                me.DeckZone.Where(c => c.Card.Class == me.HeroClass).Select(c => c.Card)
                    .Distinct(SabberStoneCore.Identity.CardIdentity.Comparer).ToArray(),
                ChoiceAction.STACK, Do((g, c, s, chosen) =>
                {
                    foreach (var copy in c.DeckZone.Where(p => p.Card.IsSameCardAs(chosen.Card)).ToArray())
                        Generic.Draw(c, copy);
                }))));
            R.Card(78085, "REV_950", Cry((game, me, source, target) =>
            {
                for (int i = 0; i < 5; i++)
                {
                    var all = AllMinions(game).Where(m => m.Health > 0).ToArray();
                    if (all.Length == 0) return;
                    var one = Pick(game, all);
                    if (one.Controller == me) Buff(game, source, one, 2, 2);
                    else Damage(source, one, 2, true);
                }
            }));
            R.Card(78143, "REV_952", Rattle((game, me, source, target) =>
            {
                for (int i = 0; i < 2; i++) AddToHand(me, source, Cards.FromId("CS2_101t"));
            }));
            Infused(R, 78156, "REV_958", Cry((game, me, source, target) => Recruits(game, me, source, 2)),
                78390, Cry((game, me, source, target) => Recruits(game, me, source, 2, recruit =>
                {
                    Buff(game, source, recruit, 2, 0);
                    recruit.HasDivineShield = true;
                })));
            R.Card(78393, "REV_961", Cry((game, me, source, target) =>
            {
                if (!(source is Minion snob)) return;
                for (int i = me.HandZone.Count(c => c != source && c.Card.Class == CardClass.PALADIN); i > 0; i--)
                    switch (Pick(game, new[] { 0, 1, 2, 3 }))
                    {
                        case 0: snob.HasDivineShield = true; break;
                        case 1: snob.HasLifeSteal = true; break;
                        case 2: RemixKit.GainRush(snob); break;
                        default: snob.HasTaunt = true; break;
                    }
            }));
            R.Card(82316, "REV_983", Place(LocationTargetKind.Minion, (game, me, source, target) =>
            {
                if (target is Minion minion) Enchant(game, source, "AV_315e2", minion);
            }));
            R.Card(78145, "MAW_015", Cry((game, me, source, target) =>
            {
                Recruits(game, me, source, 2);
                foreach (var recruit in Mine(me).Where(m => m.Card.IsSameCardAs(Cards.FromId("CS2_101t"))))
                    Buff(game, source, recruit, 1, 1);
            }));
            R.Card(78144, "MAW_016", Cry((game, me, source, target) =>
            {
                var cards = me.DeckZone.OrderBy(c => c.Cost).ToArray();
                foreach (var card in cards) me.DeckZone.Remove(card);
                foreach (var card in cards) me.DeckZone.Add(card);
                Generic.Draw(me);
            }));
            R.Card(79602, "MAW_017", Cry((game, me, source, target) =>
            {
                if (target is Minion minion && RemixIf.NoNeutralsInDeck(source))
                    Enchant(game, source, "MAW_017e", minion);
            }), RemixKit.GlowsWhen(RemixIf.NoNeutralsInDeck, Targets((PlayReq.REQ_TARGET_IF_AVAILABLE, 0), (PlayReq.REQ_MINION_TARGET, 0), (PlayReq.REQ_NONSELF_TARGET, 0))));
            R.Token(79936, "MAW_017e", new Power { Enchant = new Enchant(Effects.SetAttack(1), Effects.SetMaxHealth(1)) });

            R.Card(77299, "REV_247", EndOfTurnOnce());
            R.Card(77300, "REV_248", Cry((game, me, source, target) =>
            {
                if (!(target is Minion blessed)) return;
                Buff(game, source, blessed, 0, 2);
                game.DeathProcessingAndAuraUpdate();
                var kyrian = Summon(game, me, source, Cards.FromId("REV_248t"));
                if (kyrian == null) return;
                Buff(game, source, kyrian, Math.Max(0, blessed.AttackDamage - 1), Math.Max(0, blessed.Health - 1));
                kyrian.HasTaunt = true;
            }), AnyMinion);
            R.Keep(77443, "REV_248t");
            R.Card(77305, "REV_249", Cry((game, me, source, target) =>
            {
                if (target is Minion minion) Damage(source, minion, minion.AttackDamage, true);
            }), AnyMinion);
            R.Card(77306, "REV_250", After(TriggerType.AFTER_CAST, TriggerSource.FRIENDLY, (game, me, source, target) =>
            {
                if (!(game.CurrentEventData?.EventTarget is Minion blessed) || blessed.Controller != me || blessed.Health <= 0) return;
                int attack = blessed.AttackDamage, health = blessed.Health;
                if (attack > health) Buff(game, source, blessed, 0, attack - health);
                else Buff(game, source, blessed, health - attack, 0);
            }));
            Infused(R, 77370, "REV_252", Cry((game, me, source, target) =>
                {
                    foreach (var minion in AllMinions(game).Where(m => m.AttackDamage <= 3)) minion.Destroy();
                }), 79977, Cry((game, me, source, target) =>
                {
                    foreach (var minion in AllMinions(game).Where(m => m.AttackDamage <= 6)) minion.Destroy();
                }));
            R.Card(77368, "REV_253", Cry((game, me, source, target) => Discover(game, me, source,
                me.Opponent.HandZone.Concat(me.Opponent.DeckZone).Select(c => c.Card)
                    .Distinct(SabberStoneCore.Identity.CardIdentity.Comparer).ToArray())));
            R.Card(82310, "REV_290", Place(LocationTargetKind.Minion, (game, me, source, target) =>
            {
                if (target is Minion minion) Buff(game, source, minion, 2, 1);
                Generic.Draw(me);
            }));
            R.Card(79739, "MAW_021", Cry((game, me, source, target) =>
            {
                if (!(target is Minion minion)) return;
                Buff(game, source, minion, 2, 3);
                Enchant(game, source, "MAW_021e", minion);
            }), Friendly);
            // Elusive on the opponent's turn: set as the owner's turn ends, lifted as it starts again.
            R.Token(79740, "MAW_021e", new Power { Trigger = new MultiTrigger(
                Elusive(TriggerType.TURN_END, true), Elusive(TriggerType.TURN_START, false)) });
            Infused(R, 77556, "REV_938", Cry((game, me, source, target) => Draw(game, me, c => c is Spell)),
                80814, Cry((game, me, source, target) => Draw(game, me, c => c is Spell, drawn =>
                {
                    if (me.HandZone.IsFull) return;
                    var copy = Entity.FromCard(me, drawn.Card);
                    Generic.AddHandPhase.Invoke(me, copy);
                    TemporaryRules.Make(copy);
                })));
            R.Card(79742, "MAW_022", Rattle((game, me, source, target) =>
            {
                foreach (var card in Some(game, me.Opponent.HandZone.Select(c => c.Card).ToArray(), 2))
                    AddToHand(me, source, card);
            }));
        }

        private static Power EndOfTurnOnce() => new Power
        {
            Trigger = AtTurnEnd(Do((game, me, source, target) =>
            {
                var held = (IPlayable)source;
                if (held[GameTag.TAG_SCRIPT_DATA_NUM_2] != 1) return;
                held[GameTag.TAG_SCRIPT_DATA_NUM_2] = 0;
                Summon(game, me, source, held.Card);
            })),
            PowerTask = Do((game, me, source, target) => ((IPlayable)source)[GameTag.TAG_SCRIPT_DATA_NUM_2] = 1)
        };
    }
}
