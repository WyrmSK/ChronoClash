using System;
using System.Collections.Generic;
using System.Linq;
using SabberStoneCore.Actions;
using SabberStoneCore.Auras;
using SabberStoneCore.Conditions;
using SabberStoneCore.Enchants;
using SabberStoneCore.Enums;
using SabberStoneCore.Kettle;
using SabberStoneCore.Model;
using SabberStoneCore.Model.Entities;
using SabberStoneCore.Tasks;
using SabberStoneCore.Tasks.SimpleTasks;
using SabberStoneCore.Triggers;
using static SabberStoneCore.CardSets.Client.Sets.RemixKit;

namespace SabberStoneCore.CardSets.Client.Sets
{
    // The Great Dark Beyond and Heroes of StarCraft: Starships, their pieces and the cards that look for one
    // (the rules are in Actions/StarshipRules).
    internal static class RemixStarships
    {
        private delegate void Act(Game game, Controller me, IEntity source, IPlayable target);

        private const GameTag Countdown = GameTag.TAG_SCRIPT_DATA_NUM_1;

        private static readonly string[] OwnPieces =
        {
            "GDB_100", "GDB_101", "GDB_103", "GDB_104", "GDB_107", "GDB_108", "GDB_109", "GDB_111", "GDB_466"
        };
        private static readonly string[] TerranPieces = { "SC_403a", "SC_403b", "SC_403c", "SC_403d", "SC_403f" };

        private static ISimpleTask Do(Act act) => Run((game, controller, source, target, stack) =>
            act(game, controller, source, target));

        private static Power Cry(Act act) => new Power { PowerTask = Do(act) };

        private static Trigger On(TriggerType type, Act act, TriggerSource who = TriggerSource.FRIENDLY) =>
            new Trigger(type) { TriggerSource = who, SingleTask = Do(act) };

        private static void Settle(Game game) => game.DeathProcessingAndAuraUpdate();

        private static bool Building(Controller me) => StarshipRules.Building(me);

        private static ICharacter[] Enemies(Controller me) => new ICharacter[] { me.Opponent.Hero }
            .Concat(Foes(me).Where(m => !m.ToBeDestroyed)).ToArray();

        // Damage split one point at a time among the enemies.
        private static void Split(Game game, Controller me, IEntity source, int amount)
        {
            for (int i = 0; i < amount; i++)
            {
                Damage(source, Pick(game, Enemies(me)), 1);
                Settle(game);
            }
        }

        private static void RandomPiece(Game game, Controller me, IEntity source)
        {
            var pool = OwnPieces.Select(Cards.FromId).Where(c => c.Class != me.HeroClass).ToArray();
            AddToHand(me, source, Pick(game, pool));
        }

        private static void Marines(Game game, Controller me, IEntity source)
        {
            for (int i = 0; i < 2; i++) Summon(game, me, source, Cards.FromId("SC_403t"));
        }

        private static readonly (string From, string Into)[] Upgrades =
        {
            ("SC_412", "SC_412t"), ("SC_413", "SC_413t"), ("SC_414", "SC_414t")
        };

        // Launching a ship turns the Hellions, Siege Tanks and Thors into their second forms. On the board and in hand the client
        // shows each change, in a block with the launch keyword (it waits for the ship to land).
        private const string BoardUpgrade = "ReuseFX_TransformImpact_Minion_Mech_Super:9015d23ca41dd7949973b41e685e13e3",
            HandUpgrade = "ReuseFX_Arcane_Impact_Transform_CardInHand_Super_NoOpponent:8399bd28cd03e1a4c9791d34590eec65";

        private static void Upgrade(Minion ship)
        {
            var me = ship.Controller;
            var game = me.Game;
            var changing = (from u in Upgrades
                from card in me.HandZone.Concat(me.DeckZone).Concat(me.BoardZone.Interactable)
                where card.Card.IsSameCardAs(Cards.FromId(u.From))
                select (Card: card, u.Into)).ToArray();
            if (changing.Length == 0) return;
            bool shown = game.History && changing.Any(c => c.Card.Zone != me.DeckZone);
            if (shown) game.PowerHistory.Add(PowerHistoryBuilder.BlockStart(BlockType.TRIGGER, ship.Id, "", -1, 0,
                effectIndex: -1, triggerKeyword: (int)StarshipRules.LaunchTrigger));
            foreach (var (card, into) in changing)
                using (!shown || card.Zone == me.DeckZone ? null
                    : game.PowerHistory.Cue(card.Zone == me.HandZone ? HandUpgrade : BoardUpgrade, ship, card))
                    Generic.ChangeEntityBlock.Invoke(me, card, Cards.FromId(into), false);
            if (shown) game.PowerHistory.Add(PowerHistoryBuilder.BlockEnd());
        }

        // Thor, Explosive Payload's "(@)": the Starships its owner has launched this game (RemixKit.Shows).
        private static int ShipsLaunched(IPlayable card) => StarshipRules.Launched(card.Controller).Length;

        internal static void Apply(Action<int, string, Action<Card>> register)
        {
            var R = new Remix2019Registrar(register);

            // The Terran pieces build the Battlecruiser, the others the ship of the owner's class.
            StarshipRules.ShipFor = (owner, piece) => Cards.FromId(piece.Id.StartsWith("SC_", StringComparison.Ordinal)
                ? "SC_999t"
                : owner.HeroClass switch
                {
                    CardClass.DRUID => "GDB_100t6",
                    CardClass.HUNTER => "GDB_100t7",
                    CardClass.ROGUE => "GDB_100t8",
                    CardClass.WARLOCK => "GDB_100t9",
                    _ => "GDB_100t2"
                });

            // Sha'tari Cloakfield, alone or this many aboard one ship.
            Aura Cloak(int count) => new Aura(AuraType.HAND, Effects.ReduceCost(count))
            {
                Restless = true,
                Condition = new SelfCondition(p => p is Spell
                    && !p.Controller.CardsPlayedThisTurn.Any(c => c.Type == CardType.SPELL))
            };

            foreach (var (dbf, id) in new[] { (110094, "GDB_100t2"), (113708, "GDB_100t6"), (113709, "GDB_100t7"),
                (113710, "GDB_100t8"), (113711, "GDB_100t9"), (114363, "SC_999t") })
                R.Token(dbf, id, new Power
                {
                    Trigger = new MultiTrigger(
                        On(TriggerType.AFTER_CAST, (game, me, source, target) =>
                        {
                            if (game.CurrentEventData?.EventSource is Spell spell)
                                StarshipRules.ShipSawCast(game, me, (Minion)source, spell);
                        }),
                        On(TriggerType.AFTER_PLAY_MINION, (game, me, source, target) =>
                        {
                            if (game.CurrentEventData?.EventSource is Minion played)
                                StarshipRules.ShipSawEnemy(game, me, (Minion)source, played);
                        }, TriggerSource.ENEMY)),
                    DeathrattleTask = Do((game, me, source, target) => StarshipRules.ShipDied(game, me, (Minion)source))
                });

            // A piece does the same on its own as it does aboard.
            void Part(int dbf, string id, StarshipRules.Piece piece, bool cries = false)
            {
                var power = new Power { Aura = piece.Ongoing?.Invoke(1) };
                if (piece.Death != null)
                    power.DeathrattleTask = Do((game, me, source, target) => piece.Death(game, me, (Minion)source));
                if (cries)
                    power.PowerTask = Do((game, me, source, target) => piece.Launch(game, me, (Minion)source));
                if (piece.Spellburst != null)
                    power.Trigger = OnSpellburst((game, me, holder, spell) => piece.Spellburst(game, me, (Minion)holder));
                if (piece.Cast != null)
                    power.Trigger = On(TriggerType.AFTER_CAST, (game, me, source, target) =>
                    {
                        if (game.CurrentEventData?.EventSource is Spell spell) piece.Cast(game, me, (Minion)source, spell);
                    });
                if (piece.EnemyPlayed != null)
                    power.Trigger = On(TriggerType.AFTER_PLAY_MINION, (game, me, source, target) =>
                    {
                        if (game.CurrentEventData?.EventSource is Minion played)
                            piece.EnemyPlayed(game, me, (Minion)source, played);
                    }, TriggerSource.ENEMY);
                R.Card(dbf, id, power, card => StarshipRules.Register(card, piece));
            }

            Part(110091, "GDB_100", new StarshipRules.Piece
            {
                Death = (game, me, holder) => me.Hero.GainArmor(holder, 4)
            });
            Part(110108, "GDB_101", new StarshipRules.Piece());
            Part(110111, "GDB_103", new StarshipRules.Piece { Ongoing = Cloak });
            Part(110113, "GDB_104", new StarshipRules.Piece
            {
                Spellburst = (game, me, holder) =>
                {
                    foreach (var foe in Some(game, Foes(me), 2)) Damage(holder, foe, holder.AttackDamage);
                }
            });
            Part(110119, "GDB_107", new StarshipRules.Piece
            {
                EnemyPlayed = (game, me, holder, played) =>
                {
                    if (!holder.ToBeDestroyed && !played.ToBeDestroyed && played.Zone == played.Controller.BoardZone)
                        ForceAttack(holder, played);
                }
            });
            Part(110233, "GDB_108", new StarshipRules.Piece
            {
                Cast = (game, me, holder, spell) =>
                {
                    if (School(spell.Card, 1) && !spell.IsSecret && !spell.IsQuest) CastCopy(game, me, holder, spell.Card);
                }
            });
            Part(110235, "GDB_109", new StarshipRules.Piece());
            Part(110239, "GDB_111", new StarshipRules.Piece
            {
                Death = (game, me, holder) => Damage(holder, Pick(game, Enemies(me)), holder.AttackDamage)
            });
            Part(111597, "GDB_466", new StarshipRules.Piece
            {
                Launch = (game, me, ship) => StarshipRules.Copy(ship, ship)
            });

            // Starport's Terran pieces.
            Part(113237, "SC_403a", new StarshipRules.Piece
            {
                Launch = (game, me, ship) => me.Hero.GainArmor(ship, 5)
            });
            Part(113240, "SC_403b", new StarshipRules.Piece
            {
                Launch = (game, me, ship) => { foreach (var foe in Foes(me)) Damage(ship, foe, 2); }
            });
            Part(113242, "SC_403c", new StarshipRules.Piece
            {
                Launch = (game, me, ship) => BonusEffects.GiveRandom(ship, ship, 2)
            });
            Part(113244, "SC_403d", new StarshipRules.Piece
            {
                Launch = (game, me, ship) => Damage(ship, Pick(game, Enemies(me)), 3)
            });
            Part(113247, "SC_403f", new StarshipRules.Piece
            {
                Launch = (game, me, ship) => Marines(game, me, ship)
            });
            R.Keep(112861, "SC_403t");
            // These three also do it when played.
            Part(112866, "SC_405", new StarshipRules.Piece
            {
                Launch = (game, me, holder) =>
                {
                    int others = Mine(me).Count(m => m != holder);
                    Buff(game, holder, holder, others, others);
                }
            }, cries: true);
            Part(112873, "SC_406", new StarshipRules.Piece
            {
                Launch = (game, me, holder) =>
                {
                    var foes = Foes(me).Where(m => !m.ToBeDestroyed).ToArray();
                    if (foes.Length > 0) Pick(game, foes).Destroy();
                }
            }, cries: true);
            Part(113209, "SC_409", new StarshipRules.Piece
            {
                Launch = (game, me, holder) => { foreach (var foe in Enemies(me)) Damage(holder, foe, 1); }
            }, cries: true);

            // Starship Schematic: a piece of another class, cheaper.
            R.Card(110110, "GDB_102", Cry((game, me, source, target) => Discover(game, me, source,
                OwnPieces.Select(Cards.FromId).Where(c => c.Class != me.HeroClass).ToArray(), ChoiceAction.HAND,
                Do((g, c, s, found) => { if (found != null) Enchant(g, s, "SW_039te", found); }))));
            R.Token(65244, "SW_039te", new Power { Enchant = new Enchant(Effects.ReduceCost(1)) { RemoveWhenPlayed = true } });

            // The Exodar: launch the ship at once and pick what else it does.
            R.Card(110326, "GDB_120", Cry((game, me, source, target) =>
            {
                if (!RemixIf.BuildingStarship(source)) return;
                var ship = StarshipRules.Unlaunched(me);
                StarshipRules.Launch(ship);
                Settle(game);
                Discover(game, me, source, new[] { "GDB_100a", "GDB_100b", "GDB_100c" }.Select(Cards.FromId).ToArray(),
                    ChoiceAction.CAST);
            }), RemixKit.GlowsWhen(RemixIf.BuildingStarship));
            void Protocol(int dbf, string id, Action<Game, Controller, IEntity, Minion> run) =>
                R.Token(dbf, id, Cry((game, me, source, target) =>
                {
                    var ship = StarshipRules.Launched(me).LastOrDefault();
                    if (ship != null) run(game, me, source, ship);
                }));
            Protocol(110105, "GDB_100a", (game, me, source, ship) =>
                me.Hero.GainArmor((IPlayable)source, 2 * ship.Health));
            Protocol(110106, "GDB_100b", (game, me, source, ship) => Split(game, me, source, ship.AttackDamage));
            Protocol(110107, "GDB_100c", (game, me, source, ship) =>
            {
                foreach (var piece in StarshipRules.Aboard(ship).ToArray())
                {
                    if (me.HandZone.IsFull) break;
                    AddToHand(me, source, piece);
                    Enchant(game, source, "AV_139e", me.HandZone.Last());
                }
            });

            // Bad Omen: two Demons in two turns, or now.
            void Omens(Game game, Controller me, IEntity source)
            {
                for (int i = 0; i < 2; i++) Summon(game, me, source, Cards.FromId("GDB_124t2"));
            }
            R.Card(111176, "GDB_124", Cry((game, me, source, target) =>
            {
                if (RemixIf.BuildingStarship(source)) { Omens(game, me, source); return; }
                Generic.AddEnchantmentBlock(game, Cards.FromId("GDB_100e3"), (IPlayable)source, me);
                me.AppliedEnchantments.Last()[Countdown] = 2;
            }), RemixKit.GlowsWhen(RemixIf.BuildingStarship));
            R.Keep(111928, "GDB_124t2");
            R.Token(111194, "GDB_100e3", new Power { Trigger = On(TriggerType.TURN_START, (game, me, source, target) =>
            {
                var omen = (Enchantment)source;
                if (--omen[Countdown] > 0) return;
                Omens(game, me, omen);
                omen.Remove();
            }) });

            R.Card(111304, "GDB_130", Cry((game, me, source, target) =>
            {
                if (RemixIf.BuildingStarship(source)) Buff(game, source, (IPlayable)source, 2, 2);
            }), RemixKit.GlowsWhen(RemixIf.BuildingStarship));
            R.Card(112060, "GDB_340", Cry((game, me, source, target) =>
            {
                var found = me.Opponent.BoardZone.Where(m => StarshipRules.IsShip(m) || StarshipRules.IsPiece(m)).ToArray(); // untouchable-ok: a sleeping ship is a target
                if (found.Length > 0) Pick(game, found).Destroy();
            }));

            R.Card(111596, "GDB_465", new Power
            {
                Aura = new AdaptiveCostEffect(p => Building(p.Controller) ? 1 : 0),
                PowerTask = Do((game, me, source, target) =>
                {
                    if (target is ICharacter hit) Damage(source, hit, 5, spell: true);
                })
            }, Targets((PlayReq.REQ_TARGET_TO_PLAY, 0), (PlayReq.REQ_UNDAMAGED_TARGET, 0)));

            R.Token(64796, "SW_039t2e", new Power { Enchant = new Enchant(Effects.ReduceCost(2)) { RemoveWhenPlayed = true } });
            R.Card(111937, "GDB_474", Cry((game, me, source, target) =>
            {
                bool building = RemixIf.BuildingStarship(source);
                for (int i = 0; i < 2; i++)
                {
                    var drawn = Generic.Draw(me);
                    if (building && drawn != null && drawn.Zone == me.HandZone) Enchant(game, source, "SW_039t2e", drawn);
                }
            }), RemixKit.GlowsWhen(RemixIf.BuildingStarship));

            R.Card(111979, "GDB_476", Cry((game, me, source, target) =>
            {
                if (!(target is Minion hit)) return;
                var near = RemixIf.BuildingStarship(source) ? hit.GetAdjacentMinions() : Array.Empty<Minion>();
                hit.Destroy();
                if (near.Length > 0) Pick(game, near).Destroy();
            }), RemixKit.GlowsWhen(RemixIf.BuildingStarship, Targets((PlayReq.REQ_TARGET_TO_PLAY, 0), (PlayReq.REQ_MINION_TARGET, 0))));

            R.Card(111073, "GDB_845", Cry((game, me, source, target) =>
            {
                if (!(target is Minion hit)) return;
                var near = RemixIf.BuildingStarship(source) ? hit.GetAdjacentMinions() : Array.Empty<Minion>();
                Damage(source, hit, 3, spell: true);
                foreach (var other in near) Damage(source, other, 3, spell: true);
            }), RemixKit.GlowsWhen(RemixIf.BuildingStarship, Targets((PlayReq.REQ_TARGET_TO_PLAY, 0), (PlayReq.REQ_MINION_TARGET, 0))));

            R.Card(111009, "GDB_856", Cry((game, me, source, target) =>
            {
                if (!RemixIf.BuildingStarship(source)) return;
                var arcane = Remix2019.Pool(game, source, c => c.Type == CardType.SPELL && School(c, 1));
                foreach (var spell in Some(game, arcane, 3))
                {
                    if (me.HandZone.IsFull) break;
                    AddToHand(me, source, spell);
                    Enchant(game, source, "SW_039t2e", me.HandZone.Last());
                }
            }), RemixKit.GlowsWhen(RemixIf.BuildingStarship));

            R.Card(111386, "GDB_876", Cry((game, me, source, target) => RandomPiece(game, me, source)));
            R.Card(119511, "SC_500", new Power
            {
                PowerTask = Do((game, me, source, target) => RandomPiece(game, me, source)),
                DeathrattleTask = Do((game, me, source, target) => RandomPiece(game, me, source))
            });

            R.Card(112815, "SC_400", Cry((game, me, source, target) =>
            {
                foreach (var ship in StarshipRules.Launched(me)) StarshipRules.Relaunch(ship, source);
            }));
            R.Card(112820, "SC_401", Cry((game, me, source, target) => StarshipRules.CheaperLaunch(me, 2)));
            R.Card(112858, "SC_404", Cry((game, me, source, target) =>
            {
                Marines(game, me, source);
                StarshipRules.CheaperLaunch(me, 2);
            }));
            R.Card(112876, "SC_407", Cry((game, me, source, target) =>
            {
                if (target is Minion locked) Enchant(game, source, "SC_407e", locked);
                StarshipRules.CheaperLaunch(me, 2);
            }), Targets((PlayReq.REQ_TARGET_TO_PLAY, 0), (PlayReq.REQ_MINION_TARGET, 0)));
            R.Token(112877, "SC_407e", new Power { Enchant = new Enchant(Effects.SetMaxHealth(1)) });
            R.Card(113212, "SC_411", Cry((game, me, source, target) =>
            {
                if (target is ICharacter hit) Damage(source, hit, 2, spell: true);
                me.Hero.GainArmor((IPlayable)source, 2);
                StarshipRules.CheaperLaunch(me, 2);
            }), Targets((PlayReq.REQ_TARGET_TO_PLAY, 0)));

            R.Card(112912, "SC_408", Cry((game, me, source, target) =>
            {
                if (!RemixIf.BuildingStarship(source) || me.Opponent.HandZone.Count == 0) return;
                var cheapest = me.Opponent.HandZone.OrderBy(c => c.Cost).First();
                me.Opponent.GraveyardZone.Add(me.Opponent.HandZone.Remove(cheapest));
            }), RemixKit.GlowsWhen(RemixIf.BuildingStarship));

            // Starport and Lift Off build with a random Terran piece.
            void Build(Game game, Controller me, IEntity source) =>
                Summon(game, me, source, Cards.FromId(Pick(game, TerranPieces)));
            R.Card(112856, "SC_403", new Power
            {
                LocationActivation = new LocationActivation
                {
                    Target = LocationTargetKind.None,
                    RequiresFreeSlot = true,
                    Task = Do((game, me, source, target) =>
                    {
                        Build(game, me, source);
                        source[GameTag.LOCATION_ACTION_COOLDOWN] = 1;
                    })
                }
            });
            R.Card(113211, "SC_410", Cry((game, me, source, target) =>
            {
                for (int i = 0; i < 2; i++) Draw(game, me, c => c.Card.Id.StartsWith("SC_", StringComparison.Ordinal));
                Build(game, me, source);
            }));

            // Hellion, Siege Tank and Thor, and what a launch turns them into.
            R.Card(113855, "SC_412", new Power { Aura = new Aura(AuraType.BOARD_EXCEPT_SOURCE, "SC_412e1") });
            R.Token(113856, "SC_412e1", new Power { Enchant = new Enchant(Effects.Attack_N(1)) });
            R.Token(113858, "SC_412t", new Power { Aura = new Aura(AuraType.BOARD_EXCEPT_SOURCE, "SC_412e2") });
            R.Token(113857, "SC_412e2", new Power
            {
                Enchant = new Enchant(Effects.Attack_N(2), new Effect(GameTag.RUSH, EffectOperator.SET, 1))
            });
            void Tank(int dbf, string id, bool deployed)
            {
                R.Card(dbf, id, Cry((game, me, source, target) =>
                {
                    var foes = Foes(me);
                    if (foes.Length == 0) return;
                    var hit = Pick(game, foes);
                    int excess = 10 - hit.Health;
                    Damage(source, hit, 10);
                    if (deployed && excess > 0) Damage(source, me.Opponent.Hero, excess);
                }));
            }
            Tank(113864, "SC_413", false);
            Tank(113865, "SC_413t", true);
            var any = Targets((PlayReq.REQ_TARGET_IF_AVAILABLE, 0));
            R.Card(113869, "SC_414", Cry((game, me, source, target) =>
            {
                if (target is ICharacter hit) Damage(source, hit, 5);
            }), any);
            R.Card(113871, "SC_414t", Cry((game, me, source, target) =>
            {
                if (target is ICharacter hit) Damage(source, hit, 5);
                int repeats = ShipsLaunched((IPlayable)source);
                for (int i = 0; i < repeats; i++)
                {
                    Settle(game);
                    Damage(source, Pick(game, Enemies(me)), 5);
                }
            }), Both(any, Shows(ShipsLaunched)));
            StarshipRules.Launching = Upgrade;
        }
    }
}
