using System;
using System.Linq;
using System.Reflection;
using System.Runtime.CompilerServices;
using System.Runtime.Serialization;
using SabberStoneCore.Model;

namespace SabberStoneCore.Model.Snapshots
{
    // A card script may hand a choice a continuation it builds while resolving (Dredge, "Discover, then ..."). No card
    // definition holds that delegate, so ContinuationRegistry has no key for it. These are written by method name and
    // captured locals instead. Only methods and closures of the card sets themselves are accepted.
    internal static class SnapshotClosures
    {
        private const string Prefix = "closure:";
        private const string Sets = "SabberStoneCore.CardSets.Client";

        private static bool Owned(Type type) => type != null && type.Assembly == typeof(Game).Assembly
            && type.Namespace != null && type.Namespace.StartsWith(Sets, StringComparison.Ordinal);

        internal static bool IsClosure(Type type) => Owned(type) && type.IsDefined(typeof(CompilerGeneratedAttribute), false);

        internal static bool Is(Delegate callback, ContinuationRegistry registry)
            => !registry.IsDefinition(callback) && Owned(callback.Method.DeclaringType);

        internal static bool Handles(string key) => key.StartsWith(Prefix, StringComparison.Ordinal);

        internal static string Key(Delegate callback) => Prefix + callback.GetType().AssemblyQualifiedName + "|"
            + callback.Method.DeclaringType.FullName + "|" + callback.Method.Name;

        internal static FieldInfo[] Fields(Type type) => type
            .GetFields(BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic)
            .OrderBy(f => f.Name, StringComparer.Ordinal).ToArray();

        // The card registrar a closure may have captured while the definitions were built is not game state.
        internal static bool Kept(FieldInfo field) => field.FieldType.Name != "Remix2019Registrar"
            && field.FieldType != typeof(Action<int, string, Action<Card>>);

        internal static Type Type(string name)
        {
            Type type = typeof(Game).Assembly.GetType(name);
            if (!Owned(type)) throw new SerializationException("Unknown snapshot closure: " + name);
            return type;
        }

        internal static Delegate Resolve(string key, object owner)
        {
            string[] parts = key.Substring(Prefix.Length).Split('|');
            Type shape = parts.Length == 3 ? System.Type.GetType(parts[0]) : null;
            if (shape == null || !typeof(Delegate).IsAssignableFrom(shape))
                throw new SerializationException("Invalid snapshot closure: " + key);
            MethodInfo method = Type(parts[1]).GetMethod(parts[2], BindingFlags.Instance | BindingFlags.Static
                | BindingFlags.Public | BindingFlags.NonPublic)
                ?? throw new SerializationException("Unknown snapshot closure method: " + key);
            return method.IsStatic ? Delegate.CreateDelegate(shape, method) : Delegate.CreateDelegate(shape, owner, method);
        }
    }
}
