using System.Collections.Generic;
using UnityEngine;

// Recolours a cloned native button (#28 owner 2026-10-28: REMATCH red, DETAILS grey). The plates draw with the opaque
// Hero/Unlit/Unlit_Texture, which has no colour property. Live 2026-10-28: a multiply twin never showed, and Sprites/Default
// honours the atlas alpha (most of the plate vanished). So the plate texture is copied once per tint (GPU blit, read back,
// recoloured by luminance on the CPU) and the clone's plate renderers get a copy of their own material with that texture:
// same shader, queue and look. The native buttons keep their shared materials. Additive glows are tinted through a property
// block. Labels are left alone. Idempotent per button. Never throws (a failed tint leaves the native colours); copies whose
// source material or texture the client unloaded are destroyed on the next call.
internal static class NativeButtonTint
{
    internal enum Tint { Red, Grey }
    private sealed class Copy<T> where T : Object { internal Object Source; internal T Made; }
    private static readonly Dictionary<string, Copy<Material>> tinted = new Dictionary<string, Copy<Material>>();
    private static readonly Dictionary<string, Copy<Texture2D>> textures = new Dictionary<string, Copy<Texture2D>>();
    private static MaterialPropertyBlock block;
    internal static BepInEx.Logging.ManualLogSource Log;

    internal static void Apply(Component button, Tint tint)
    {
        if (button == null) return;
        // Red keeps the plate's shading (luminance) in a warm red; grey is the plate desaturated and slightly dimmed.
        Color colour = tint == Tint.Red ? new Color(1.25f, 0.4f, 0.33f) : new Color(0.95f, 0.95f, 0.95f);
        System.Func<Color, Color> glow = source => tint == Tint.Red ? new Color(source.r, source.g * 0.3f, source.b * 0.25f, source.a)
            : new Color(source.r * 0.5f, source.g * 0.5f, source.b * 0.5f, source.a);
        try { Recolour(button, tint.ToString(), colour, glow, anyShader: false); }
        catch (System.Exception error) { Log?.LogWarning("NATIVE_BUTTON_TINT " + button.name + " failed: " + error.Message); }
    }

    // Any cloned native part (the run offers' archetype ribbons): its plates, whatever their textured shader, become their
    // luminance times `colour` (components above 1 brighten); additive glows are multiplied by it. `name` keys the copies.
    internal static void Apply(Component part, string name, Color colour)
    {
        if (part == null || string.IsNullOrEmpty(name)) return;
        System.Func<Color, Color> glow = source => new Color(Mathf.Clamp01(source.r * colour.r), Mathf.Clamp01(source.g * colour.g),
            Mathf.Clamp01(source.b * colour.b), source.a);
        try { Recolour(part, name, colour, glow, anyShader: true); }
        catch (System.Exception error) { Log?.LogWarning("NATIVE_BUTTON_TINT " + part.name + " failed: " + error.Message); }
    }

    private static void Recolour(Component button, string tint, Color colour, System.Func<Color, Color> glowOf, bool anyShader)
    {
        Prune(tinted); Prune(textures);
        if (block == null) block = new MaterialPropertyBlock();
        int plates = 0, glows = 0;
        foreach (MeshRenderer renderer in button.GetComponentsInChildren<MeshRenderer>(true))
        {
            Material material = renderer.sharedMaterial;
            if (material == null || ProfileFormKit.InText(renderer.transform)) continue;
            string shader = material.shader.name;
            if (shader.Contains("Additive") && (material.HasProperty("_Color") || material.HasProperty("_TintColor")))
            {
                string property = material.HasProperty("_TintColor") ? "_TintColor" : "_Color";
                Color glow = glowOf(material.GetColor(property));
                renderer.GetPropertyBlock(block);
                block.SetColor(property, glow);
                renderer.SetPropertyBlock(block);
                glows++;
            }
            else if ((anyShader || shader.Contains("Unlit_Texture")) && material.mainTexture != null && !material.name.EndsWith(Suffix(tint)))
            {
                renderer.sharedMaterial = Tinted(material, tint, colour);
                plates++;
            }
        }
        Log?.LogInfo("NATIVE_BUTTON_TINT " + button.name + " tint=" + tint + ";plates=" + plates + ";glows=" + glows);
    }

    private static string Suffix(string tint) => " (SoloStone " + tint + ")";

    private static Material Tinted(Material source, string tint, Color colour)
    {
        string key = source.GetInstanceID() + "|" + tint;
        if (tinted.TryGetValue(key, out Copy<Material> cached) && cached.Made != null) return cached.Made;
        var material = new Material(source) { name = source.name + Suffix(tint), mainTexture = Recolored(source.mainTexture, tint, colour) };
        tinted[key] = new Copy<Material> { Source = source, Made = material };
        return material;
    }

    // A copy of a native material whose texture is painted over pixel by pixel (the hero picker's crowns): `paint` gets each pixel and
    // its u and v. `name` keys the copies, which are kept and reused.
    internal static Material Repainted(Material source, string name, System.Func<Color32, float, float, Color32> paint)
    {
        Prune(tinted); Prune(textures);
        string key = source.GetInstanceID() + "|" + name;
        if (tinted.TryGetValue(key, out Copy<Material> cached) && cached.Made != null) return cached.Made;
        var material = new Material(source) { name = source.name + Suffix(name), mainTexture = Repainted(source.mainTexture, name, paint, true) };
        tinted[key] = new Copy<Material> { Source = source, Made = material };
        return material;
    }

    // The texture's luminance times the colour, its alpha kept (also the run offers' auras, NativeRunOfferAuras).
    internal static Texture2D Recolored(Texture source, string tint, Color colour) => Repainted(source, tint, (p, u, v) =>
    {
        float lum = (0.3f * p.r + 0.59f * p.g + 0.11f * p.b) / 255f;
        return new Color32(Byte(lum * colour.r), Byte(lum * colour.g), Byte(lum * colour.b), p.a);
    }, false);

    private static Texture2D Repainted(Texture source, string tint, System.Func<Color32, float, float, Color32> paint, bool mipmaps)
    {
        string key = source.GetInstanceID() + "|" + tint;
        if (textures.TryGetValue(key, out Copy<Texture2D> cached) && cached.Made != null) return cached.Made;
        int width = source.width, height = source.height;
        RenderTexture target = RenderTexture.GetTemporary(width, height, 0, RenderTextureFormat.ARGB32);
        RenderTexture previous = RenderTexture.active;
        Texture2D copy = null;
        try
        {
            Graphics.Blit(source, target, Vector2.one, Vector2.zero);
            RenderTexture.active = target;
            copy = new Texture2D(width, height, TextureFormat.RGBA32, mipmaps) { name = source.name + Suffix(tint) };
            copy.ReadPixels(new Rect(0, 0, width, height), 0, 0, false);
        }
        catch
        {
            if (copy != null) Object.Destroy(copy);
            throw;
        }
        finally
        {
            RenderTexture.active = previous;
            RenderTexture.ReleaseTemporary(target);
        }
        Color32[] pixels = copy.GetPixels32();
        for (int i = 0; i < pixels.Length; i++)
        {
            pixels[i] = paint(pixels[i], (i % width + 0.5f) / width, (i / width + 0.5f) / height);
        }
        copy.SetPixels32(pixels);
        copy.wrapMode = source.wrapMode; copy.filterMode = source.filterMode;
        copy.Apply(mipmaps, true);
        textures[key] = new Copy<Texture2D> { Source = source, Made = copy };
        return copy;
    }

    private static void Prune<T>(Dictionary<string, Copy<T>> cache) where T : Object
    {
        List<string> gone = null;
        foreach (var entry in cache)
            if (entry.Value.Source == null || entry.Value.Made == null) (gone ?? (gone = new List<string>())).Add(entry.Key);
        if (gone == null) return;
        foreach (string key in gone)
        {
            if (cache[key].Made != null) Object.Destroy(cache[key].Made);
            cache.Remove(key);
        }
    }

    private static byte Byte(float value) => (byte)Mathf.Clamp(Mathf.RoundToInt(value * 255f), 0, 255);
}
