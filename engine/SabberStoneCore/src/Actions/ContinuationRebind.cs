using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using System.Runtime.CompilerServices;
using SabberStoneCore.Model;
using SabberStoneCore.Model.Entities;
using SabberStoneCore.Tasks;

namespace SabberStoneCore.Actions
{
    // A card script may hand a choice a continuation that captured the game, a controller or entities when it was built
    // (Dredge's "if it's a minion, give it ...", "Discover, then ..."). A copy of the game shares that delegate, so a choice
    // resolved in the copy (the AI's search, a fair view) would act on the game the continuation was built in: run-sim seed
    // 1133 had the search's Seafloor Savior buff the search's card with an enchantment of the real game, whose next snapshot
    // then failed. For uses it resolves the continuation on the game it runs in: closures and tasks that reach another game's
    // objects are copied with those objects replaced by this game's ones of the same id. A continuation built in this game
    // is returned unchanged, and nothing is copied for it.
    // In Actions, not Model: every type of the Model namespaces gets a snapshot schema ID ordered by name (SnapshotSchema), so
    // a new one there renumbers the types after it and old saves and recorded state fingerprints stop matching.
    internal static class ContinuationRebind
    {
        internal static ISimpleTask For(ISimpleTask task, Game game)
        {
            if (task == null) return null;
            var walk = new Walk(game);
            if (!walk.Reaches(task)) return task;
            return (ISimpleTask)walk.Copy(task);
        }

        private sealed class Walk
        {
            private readonly Game _game;
            // Nodes: closures, tasks, delegates and collections a continuation holds; each node's children in the graph.
            private readonly Dictionary<object, List<object>> _children = new(SabberStoneCore.Model.Snapshots.ReferenceEquality.Instance);
            private readonly HashSet<object> _foreign = new(SabberStoneCore.Model.Snapshots.ReferenceEquality.Instance);
            private readonly Dictionary<object, object> _copies = new(SabberStoneCore.Model.Snapshots.ReferenceEquality.Instance);

            internal Walk(Game game) => _game = game;

            // Whether the continuation reaches an object of another game (through any cycle of closures).
            internal bool Reaches(object root)
            {
                Collect(root);
                for (bool changed = true; changed;)
                {
                    changed = false;
                    foreach (var (node, children) in _children)
                        if (!_foreign.Contains(node) && children.Any(child => _foreign.Contains(child)))
                            changed = _foreign.Add(node);
                }
                return _foreign.Contains(root);
            }

            private void Collect(object value)
            {
                if (value == null) return;
                if (Foreign(value)) { _foreign.Add(value); return; }
                if (!Node(value.GetType()) || _children.ContainsKey(value)) return;
                var children = new List<object>();
                _children[value] = children;
                foreach (object child in Children(value))
                {
                    if (child == null) continue;
                    children.Add(child);
                    Collect(child);
                }
            }

            internal object Copy(object value)
            {
                if (value == null || !_foreign.Contains(value)) return value;
                if (_copies.TryGetValue(value, out object done)) return done;
                switch (value)
                {
                    case Game: return _copies[value] = _game;
                    case Controller controller: return _copies[value] = Mapped(controller);
                    case IEntity entity when !Node(value.GetType()): return _copies[value] = Mapped(entity);
                    case Delegate callback:
                    {
                        Delegate result = null;
                        foreach (Delegate one in callback.GetInvocationList())
                            result = Delegate.Combine(result, one.Target == null ? one
                                : Delegate.CreateDelegate(one.GetType(), Copy(one.Target), one.Method));
                        return _copies[value] = result;
                    }
                    case Array array:
                    {
                        var copy = (Array)array.Clone();
                        _copies[value] = copy;
                        for (int i = 0; i < copy.Length; i++) copy.SetValue(Copy(array.GetValue(i)), i);
                        return copy;
                    }
                    case IList list when value.GetType().IsGenericType && value.GetType().GetGenericTypeDefinition() == typeof(List<>):
                    {
                        var copy = (IList)Activator.CreateInstance(value.GetType(), list.Count);
                        _copies[value] = copy;
                        foreach (object item in list) copy.Add(Copy(item));
                        return copy;
                    }
                    default:
                    {
                        object copy = MemberwiseCopy(value);
                        _copies[value] = copy;
                        foreach (FieldInfo field in Fields(value.GetType()))
                            field.SetValue(copy, Copy(field.GetValue(value)));
                        return copy;
                    }
                }
            }

            private bool Foreign(object value) => value switch
            {
                Game other => !ReferenceEquals(other, _game),
                IEntity entity when !Node(value.GetType()) => entity.Game != null && !ReferenceEquals(entity.Game, _game),
                _ => false,
            };

            private Controller Mapped(Controller controller) =>
                controller.Id == _game.Player1.Id ? _game.Player1 : controller.Id == _game.Player2.Id ? _game.Player2 : throw Missing(controller);

            // The entity of the same id here. A fair view hides or renumbers private actors: one that is not the same card
            // here is private to this game: the search treats that branch as one it cannot follow.
            private IEntity Mapped(IEntity entity)
            {
                if (_game.IdEntityDic.TryGetValue(entity.Id, out IPlayable mapped) && mapped != null
                    && mapped.GetType() == entity.GetType() && ReferenceEquals(mapped.Card, entity.Card))
                    return mapped;
                throw Missing(entity);
            }

            // Worded as the fair view's private-history refusal (Unknown.HiddenDefinition), which the search recognizes and drops.
            private static NotSupportedException Missing(IEntity entity) =>
                new("Private historical continuation entity " + entity.Id + " is unavailable in this copy of the game.");

            private static IEnumerable<object> Children(object value)
            {
                switch (value)
                {
                    case Delegate callback:
                        foreach (Delegate one in callback.GetInvocationList()) yield return one.Target;
                        break;
                    case Array array:
                        foreach (object item in array) yield return item;
                        break;
                    case IList list:
                        foreach (object item in list) yield return item;
                        break;
                    default:
                        foreach (FieldInfo field in Fields(value.GetType())) yield return field.GetValue(value);
                        break;
                }
            }

            // What a continuation is made of: delegates, the compiler's closures and the tasks of this engine, and arrays and
            // lists of objects. Entities, cards and the game are leaves.
            private static bool Node(Type type)
            {
                if (typeof(Delegate).IsAssignableFrom(type)) return true;
                if (type.IsArray) return !type.GetElementType().IsValueType;
                if (type.IsGenericType && type.GetGenericTypeDefinition() == typeof(List<>)) return !type.GetGenericArguments()[0].IsValueType;
                if (type.Assembly != typeof(Game).Assembly || type.IsValueType) return false;
                if (typeof(IEntity).IsAssignableFrom(type) || type == typeof(Card) || type.Name == "Remix2019Registrar") return false;
                return typeof(ISimpleTask).IsAssignableFrom(type) || type.IsDefined(typeof(CompilerGeneratedAttribute), false);
            }

            private static IEnumerable<FieldInfo> Fields(Type type)
            {
                for (Type at = type; at != null && at != typeof(object); at = at.BaseType)
                    foreach (FieldInfo field in at.GetFields(BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.DeclaredOnly))
                        if (!field.FieldType.IsValueType || field.FieldType.IsGenericType) yield return field;
            }

            private static readonly MethodInfo Clone = typeof(object).GetMethod("MemberwiseClone", BindingFlags.Instance | BindingFlags.NonPublic);
            private static object MemberwiseCopy(object value) => Clone.Invoke(value, null);
        }
    }
}
