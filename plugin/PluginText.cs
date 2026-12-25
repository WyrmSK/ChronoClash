using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Text;
using MiniJSON;

// ChronoClash's own player-facing copy in Simplified Chinese. The English and Spanish wording stays in the UI helpers that
// the game already shipped (so those languages are untouched); a zhCN lookup overrides it with a string from
// data/localization/zhCN.json. Missing entries fall back to the caller's English, never to a key or an exception.
// Pure (no Unity, no engine types), so the client-free test suites exercise it.
internal static class PluginText
{
    internal const string Chinese = "zhCN";
    internal const string ResourcePrefix = "SoloStone.Localization.";
    private static readonly object gate = new object();
    private static readonly Dictionary<string, Dictionary<string, string>> loaded = new Dictionary<string, Dictionary<string, string>>(StringComparer.Ordinal);
    private static readonly Dictionary<string, string> errors = new Dictionary<string, string>(StringComparer.Ordinal);

    // Opens a locale resource; tests point this at data/localization. Null means there is no such resource.
    internal static Func<string, Stream> Open = name => typeof(PluginText).Assembly.GetManifestResourceStream(name);
    // Set by the plugin at startup; tests leave it null.
    internal static Action<string> Warn;

    internal static string ResourceName(string locale) => ResourcePrefix + locale + ".json";

    internal static bool IsChinese(string locale) => locale == Chinese;

    internal static bool IsSpanish(string locale) => locale != null && locale.StartsWith("es", StringComparison.Ordinal);

    // The client's two English locales share the code's English fallback. There is deliberately no zhTW -> zhCN fallback:
    // Simplified wording is not automatically Traditional Chinese.
    internal static string Normalize(string locale)
    {
        if (string.IsNullOrEmpty(locale) || locale == "enGB" || locale == "enUS") return "enUS";
        return locale;
    }

    // English fallback, e.g. a label that had no Spanish variant.
    internal static string Get(string locale, string key, string english, params object[] args) =>
        Pick(locale, key, english, english, args);

    // English / Spanish fallback, with zhCN taking priority when the locale is Chinese. Arguments are substituted after
    // the language is chosen, so a placeholder cannot accidentally choose an overload.
    internal static string Pick(string locale, string key, string english, string spanish, params object[] args)
    {
        string text;
        if (IsChinese(locale) && TryGet(locale, key, out text)) return Format(text, args);
        return Format(IsSpanish(locale) ? spanish : english, args);
    }

    // Formats {0}, {1} ... using invariant text. Deliberately not string.Format: translations contain card markup and a bad
    // placeholder must never throw inside the game's UI loop.
    internal static string Format(string pattern, params object[] args)
    {
        if (pattern == null) return "";
        if (args == null || args.Length == 0) return pattern;
        string text = pattern;
        for (int i = 0; i < args.Length; i++)
        {
            object value = args[i];
            string written = value == null ? "" : value is IFormattable formattable
                ? formattable.ToString(null, CultureInfo.InvariantCulture) : value.ToString();
            text = text.Replace("{" + i.ToString(CultureInfo.InvariantCulture) + "}", written);
        }
        return text;
    }

    internal static bool TryGet(string locale, string key, out string text)
    {
        text = null;
        if (string.IsNullOrEmpty(key)) return false;
        Dictionary<string, string> entries = Load(locale);
        return entries != null && entries.TryGetValue(key, out text);
    }

    private static Dictionary<string, string> Load(string locale)
    {
        lock (gate)
        {
            if (loaded.TryGetValue(locale, out Dictionary<string, string> cached)) return cached;
            Dictionary<string, string> entries = null;
            string failure = null;
            try
            {
                using (Stream stream = Open(ResourceName(locale)))
                {
                    if (stream == null) failure = "resource not found";
                    else
                    {
                        using (var reader = new StreamReader(stream, new UTF8Encoding(false), false))
                            entries = Parse(reader.ReadToEnd(), locale);
                    }
                }
            }
            catch (Exception error)
            {
                entries = null;
                failure = error.Message;
            }
            loaded[locale] = entries;
            if (failure != null)
            {
                errors[locale] = failure;
                try { Warn?.Invoke("LOCALIZATION " + locale + " unavailable, using English: " + failure); } catch (Exception) { }
            }
            return entries;
        }
    }

    // Reads data/localization/<locale>.json. A closed, strict schema: malformed rows fail the whole resource instead of
    // half-loading it. Exposed for tests and the resource check.
    internal static Dictionary<string, string> Parse(string json, string locale)
    {
        if (string.IsNullOrEmpty(json)) throw new InvalidDataException("empty localization file");
        var root = MiniJSON.Json.Deserialize(json) as Dictionary<string, object>;
        if (root == null) throw new InvalidDataException("localization file must be an object");
        if (!root.TryGetValue("schemaVersion", out object versionObj) || !(versionObj is long version) || version != 1)
            throw new InvalidDataException("localization schemaVersion must be 1");
        if (!root.TryGetValue("locale", out object localeObj) || !(localeObj is string fileLocale) || fileLocale != locale)
            throw new InvalidDataException("localization locale must be " + locale);
        if (!root.TryGetValue("text", out object textObj) || !(textObj is Dictionary<string, object> rows))
            throw new InvalidDataException("localization text must be an object");
        var entries = new Dictionary<string, string>(StringComparer.Ordinal);
        foreach (KeyValuePair<string, object> row in rows)
        {
            if (string.IsNullOrEmpty(row.Key)) throw new InvalidDataException("localization key cannot be empty");
            if (!(row.Value is string text)) throw new InvalidDataException(row.Key + " must be text");
            entries.Add(row.Key, text);
        }
        return entries;
    }

    internal static string LastError(string locale) { lock (gate) return errors.TryGetValue(locale ?? "", out string value) ? value : null; }

    internal static bool IsLoaded(string locale) { lock (gate) return loaded.ContainsKey(locale); }

    internal static void Reset()
    {
        lock (gate)
        {
            loaded.Clear();
            errors.Clear();
        }
    }
}
