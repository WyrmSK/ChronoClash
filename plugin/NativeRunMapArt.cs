using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using BepInEx.Logging;
using UnityEngine;

// remix 8.12: the art of the run map's coins (RunMapCoinArt has the maths). The client's stand-in coin material shows a disc of art on
// a transparent texture; a hero's portrait, put on it as it is, filled the whole mesh (huge, past the coin's circle, off its middle).
// Here the card's art is laid out again in the stand-in's own layout, once per card, and the log says what was measured and made.
// remix 8.17: the client's stand-in is a framed portrait, not a disc; the card's portrait then takes a frame of its own (Dress).
// remix 8.19 coins: a visit's portrait was first made a muted copy; remix 8.43: every coin shows its portrait in full colour; remix
// 8.47: only the start and the plain fights, the special nodes look as before 8.43 (RunMapCoinArt.LookOf).
internal static class NativeRunMapArt
{
    private static ManualLogSource log;
    private static readonly HashSet<Texture> made = new HashSet<Texture>();
    private static readonly HashSet<Material> dressed = new HashSet<Material>();

    // The largest texture made (a coin is a few hundred pixels across on the screen at most).
    private const int LargestSide = 512;
    private const int SmallestSide = 64;

    internal static void Bind(ManualLogSource logger) => log = logger;

    // Whether a texture is one of the coin art made here.
    internal static bool Made(Texture texture) => texture != null && made.Contains(texture);

    // Whether a material is one of the coins dressed here.
    internal static bool Dressed(Material material) => material != null && (dressed.Contains(material) || Made(material.mainTexture));

    // The coin's own material: a copy of the stand-in carrying the card's art. On a stand-in that is a disc on a transparent texture
    // the art is laid out in that disc (Fit); on one that is a framed portrait (the client's LOE_08CoinPortrait) the portrait goes on
    // as it is with a frame of its own (RunMapCoinArt.Frame), not the stand-in boss's. Never null: when neither can be made the
    // portrait goes on as it is.
    internal static Material Dress(int cardId, Material stand, Texture portrait)
    {
        var coin = new Material(stand);
        Texture2D fitted = Fit(cardId, stand, portrait, out bool framed);
        if (fitted != null) { coin.mainTexture = fitted; dressed.Add(coin); return coin; }
        coin.mainTexture = portrait;
        if (framed && portrait != null)
        {
            RunMapCoinArt.Frame(portrait.width, portrait.height, out float scaleX, out float scaleY, out float offsetX, out float offsetY);
            coin.mainTextureScale = new Vector2(scaleX, scaleY);
            coin.mainTextureOffset = new Vector2(offsetX, offsetY);
            dressed.Add(coin);
            log?.LogInfo("RUNMAP coin art of card " + cardId + ": the stand-in is a framed portrait, the card's " + portrait.width + "x" + portrait.height
                + " portrait goes on with its own frame, tiling " + scaleX.ToString("0.###") + "," + scaleY.ToString("0.###")
                + " offset " + offsetX.ToString("0.###") + "," + offsetY.ToString("0.###"));
        }
        return coin;
    }

    // The card's art on the stand-in's layout: a texture the size of the stand-in's, with the art in the disc the stand-in fills.
    // Null when it cannot be made, and when the stand-in is no disc (framed: the portrait then takes a frame of its own).
    private static Texture2D Fit(int cardId, Material stand, Texture portrait, out bool framed)
    {
        framed = false;
        try
        {
            var clock = Stopwatch.StartNew();
            Texture layout = stand == null ? null : stand.mainTexture;
            Vector2 scale = stand == null ? Vector2.one : stand.mainTextureScale, offset = stand == null ? Vector2.zero : stand.mainTextureOffset;
            if (layout == null || layout.width < 2 || layout.height < 2 || portrait == null || portrait.width < 2 || portrait.height < 2)
            {
                log?.LogWarning("RUNMAP coin art of card " + cardId + ": no texture to take the layout from (stand-in "
                    + (layout == null ? "none" : layout.width + "x" + layout.height) + ", portrait " + (portrait == null ? "none" : portrait.width + "x" + portrait.height) + ")");
                return null;
            }
            int width = Math.Max(SmallestSide, Math.Min(LargestSide, layout.width)), height = Math.Max(SmallestSide, Math.Min(LargestSide, layout.height));
            Texture2D mold = Read(layout, width, height);
            Color32[] moldPixels = mold.GetPixels32();
            UnityEngine.Object.Destroy(mold);
            var alpha = new byte[moldPixels.Length];
            for (int i = 0; i < moldPixels.Length; i++) alpha[i] = moldPixels[i].a;
            RunMapCoinArt.Disc disc = RunMapCoinArt.FindDisc(alpha, width, height);
            if (!disc.Masked)
            {
                framed = true;
                log?.LogInfo("RUNMAP coin art of card " + cardId + ": the stand-in's " + layout.width + "x" + layout.height + " texture has no transparent parts ("
                    + (disc.Transparent * 100f).ToString("0.0") + "%), stand-in tiling " + scale.x.ToString("0.###") + "," + scale.y.ToString("0.###")
                    + " offset " + offset.x.ToString("0.###") + "," + offset.y.ToString("0.###") + ", " + clock.ElapsedMilliseconds + " ms");
                return null;
            }

            int sourceWidth = Math.Min(portrait.width, LargestSide), sourceHeight = Math.Min(portrait.height, LargestSide);
            Texture2D art = Read(portrait, sourceWidth, sourceHeight);
            byte[] pixels = RunMapCoinArt.Compose(disc, sourceWidth, sourceHeight, (u, v) => { Color c = art.GetPixelBilinear(u, v); return ((byte)Mathf.RoundToInt(c.r * 255f), (byte)Mathf.RoundToInt(c.g * 255f), (byte)Mathf.RoundToInt(c.b * 255f)); });
            UnityEngine.Object.Destroy(art);

            var result = new Texture2D(width, height, TextureFormat.RGBA32, true) { name = "SoloStoneCoinArt" + cardId, wrapMode = TextureWrapMode.Clamp, filterMode = FilterMode.Bilinear };
            var colors = new Color32[pixels.Length / 4];
            for (int i = 0; i < colors.Length; i++) colors[i] = new Color32(pixels[i * 4], pixels[i * 4 + 1], pixels[i * 4 + 2], pixels[i * 4 + 3]);
            result.SetPixels32(colors);
            result.Apply(true);
            made.Add(result);
            log?.LogInfo("RUNMAP coin art of card " + cardId + ": portrait " + portrait.width + "x" + portrait.height + " into the stand-in's " + layout.width + "x" + layout.height
                + " layout " + width + "x" + height + "; disc at " + disc.CenterX.ToString("0.#") + "," + disc.CenterY.ToString("0.#") + " radius " + disc.Radius.ToString("0.#")
                    + " (" + (200f * disc.Radius / Math.Min(width, height)).ToString("0") + "% of the texture, " + (disc.Transparent * 100f).ToString("0") + "% of it transparent)"
                + "; stand-in tiling " + scale.x.ToString("0.###") + "," + scale.y.ToString("0.###") + " offset " + offset.x.ToString("0.###") + "," + offset.y.ToString("0.###")
                + ", " + clock.ElapsedMilliseconds + " ms");
            return result;
        }
        catch (Exception error)
        {
            log?.LogWarning("RUNMAP coin art of card " + cardId + " not laid out, the portrait goes on as it is: " + error.Message);
            return null;
        }
    }

    // remix 8.19 coins (back in 8.47): a copy of a visit's portrait in the visits' muted colour (RunMapCoinArt.Mute), its shape and alpha kept; the
    // coin is then dressed with it as with any portrait. Null when it cannot be made (the visit then shows its borrowed visual).
    internal static Texture2D Mute(int cardId, Texture portrait)
    {
        try
        {
            if (portrait == null || portrait.width < 2 || portrait.height < 2)
            {
                log?.LogWarning("RUNMAP muted portrait of card " + cardId + ": no portrait (" + (portrait == null ? "none" : portrait.width + "x" + portrait.height) + ")");
                return null;
            }
            var clock = Stopwatch.StartNew();
            RunMapCoinArt.CopySize(portrait.width, portrait.height, LargestSide, out int width, out int height);
            Texture2D copy = Read(portrait, width, height);
            Color32[] pixels = copy.GetPixels32();
            UnityEngine.Object.Destroy(copy);
            for (int i = 0; i < pixels.Length; i++)
            {
                var muted = RunMapCoinArt.Mute(pixels[i].r, pixels[i].g, pixels[i].b);
                pixels[i] = new Color32(muted.r, muted.g, muted.b, pixels[i].a);
            }
            var result = new Texture2D(width, height, TextureFormat.RGBA32, true) { name = "SoloStoneCoinMuted" + cardId, wrapMode = TextureWrapMode.Clamp, filterMode = FilterMode.Bilinear };
            result.SetPixels32(pixels);
            result.Apply(true);
            log?.LogInfo("RUNMAP muted portrait of card " + cardId + ": " + portrait.width + "x" + portrait.height + " into " + width + "x" + height + ", " + clock.ElapsedMilliseconds + " ms");
            return result;
        }
        catch (Exception error)
        {
            log?.LogWarning("RUNMAP muted portrait of card " + cardId + " not made: " + error.Message);
            return null;
        }
    }

    // remix 8.20: the client's coin shader (Hero/Unlit/Unlit_Texture_Desaturate in 37.0.0.254477) washes whatever it carries into the
    // coin's gold. A coin with a portrait turns that off: its desaturation 0 (a saturation 1), a neutral tint (grey of 1/_Intensity)
    // and, remix 8.43, its contrast 0 (RunMapCoinArt.FullColourFloat: the contrast is what left the art pale). remix 8.47: by the
    // node's look (RunMapCoinArt.LookOf): the start and plain fights 8.43's values, the elite, optional and enhanced fights 8.20's
    // (contrast kept); a muted visit is not passed here (the shader's gold over its muted copy). The log lists what was found and
    // changed, once per card and look ("RUNMAP coin colour").
    private static readonly Dictionary<Material, RunMapCoinArt.CoinLook> fullColour = new Dictionary<Material, RunMapCoinArt.CoinLook>();

    internal static void FullColour(int cardId, Material coin, RunMapCoinArt.CoinLook look)
    {
        if (coin == null || coin.shader == null || look == RunMapCoinArt.CoinLook.Muted) return;
        try
        {
            Shader shader = coin.shader;
            var found = new List<string>();
            // The shader multiplies the art by its tint and then by _Intensity (2.3 on the client's coin, its tint a dark gold that
            // the intensity brings back to about 1): the tint becomes a neutral grey of 1/_Intensity, so the art keeps its own
            // colours at their own brightness (a white tint burnt it out, 8.20 first try).
            float intensity = coin.HasProperty("_Intensity") ? coin.GetFloat("_Intensity") : 1f;
            float neutral = RunMapCoinArt.NeutralTint(intensity);
            for (int i = 0; i < shader.GetPropertyCount(); i++)
            {
                string name = shader.GetPropertyName(i);
                var type = shader.GetPropertyType(i);
                string lower = name.ToLowerInvariant();
                if (type == UnityEngine.Rendering.ShaderPropertyType.Float || type == UnityEngine.Rendering.ShaderPropertyType.Range)
                {
                    float before = coin.GetFloat(name);
                    float after = RunMapCoinArt.LookFloat(look, name, before);
                    if (after != before) coin.SetFloat(name, after);
                    found.Add(name + "=" + before.ToString("0.##") + (after != before ? "->" + after.ToString("0.##") : ""));
                }
                else if (type == UnityEngine.Rendering.ShaderPropertyType.Color)
                {
                    Color before = coin.GetColor(name);
                    bool tint = lower == "_color" || lower.Contains("tint");
                    if (tint) coin.SetColor(name, new Color(neutral, neutral, neutral, before.a));
                    found.Add(name + "=" + ColourText(before) + (tint ? "->grey " + neutral.ToString("0.###") : ""));
                }
            }
            fullColour[coin] = look;
            log?.LogInfo("RUNMAP coin colour (card " + cardId + ", " + look + "): shader " + shader.name + " " + string.Join(" ", found));
        }
        catch (Exception error) { log?.LogWarning("RUNMAP coin of card " + cardId + " keeps the shader's colour: " + error.Message); }
    }

    private static string ColourText(Color c) => "(" + c.r.ToString("0.##") + "," + c.g.ToString("0.##") + "," + c.b.ToString("0.##") + "," + c.a.ToString("0.##") + ")";

    // remix 8.20: on screen, a full-colour coin whose renderer carries a property block (which would win over the material) has the
    // desaturation set to 0 in that block too; remix 8.43: and the contrast and the tint the material has (FullColour), so a value
    // the client puts in the block for the node's state cannot wash it again. The block cannot be read back, so the log says what was set.
    private static void KeepFullColour(Renderer carrier, Material own, int nodeId)
    {
        if (!fullColour.TryGetValue(own, out RunMapCoinArt.CoinLook look) || !carrier.HasPropertyBlock()) return;
        var block = new MaterialPropertyBlock();
        carrier.GetPropertyBlock(block);
        var names = new List<string>();
        Shader shader = own.shader;
        for (int i = 0; i < shader.GetPropertyCount(); i++)
        {
            string name = shader.GetPropertyName(i);
            string lower = name.ToLowerInvariant();
            var type = shader.GetPropertyType(i);
            if ((type == UnityEngine.Rendering.ShaderPropertyType.Float || type == UnityEngine.Rendering.ShaderPropertyType.Range)
                && RunMapCoinArt.InBlock(look, name))
            {
                float value = RunMapCoinArt.LookFloat(look, name, own.GetFloat(name));
                block.SetFloat(name, value);
                names.Add(name + "=" + value.ToString("0.###"));
            }
            else if (type == UnityEngine.Rendering.ShaderPropertyType.Color && RunMapCoinArt.TintInBlock(look) && (lower == "_color" || lower.Contains("tint")))
            {
                Color tint = own.GetColor(name);
                block.SetColor(name, tint);
                names.Add(name + "=" + ColourText(tint));
            }
        }
        if (names.Count == 0) return;
        carrier.SetPropertyBlock(block);
        log?.LogInfo("RUNMAP coin " + nodeId + " (" + look + "): its renderer has a property block; set there too: " + string.Join(" ", names));
    }

    // A texture's pixels on the CPU at a size (through the GPU, so a texture not marked readable works too).
    private static Texture2D Read(Texture source, int width, int height)
    {
        RenderTexture target = RenderTexture.GetTemporary(width, height, 0, RenderTextureFormat.ARGB32, RenderTextureReadWrite.sRGB);
        RenderTexture previous = RenderTexture.active;
        try
        {
            Graphics.Blit(source, target, Vector2.one, Vector2.zero);
            RenderTexture.active = target;
            var copy = new Texture2D(width, height, TextureFormat.RGBA32, false);
            copy.ReadPixels(new Rect(0, 0, width, height), 0, 0);
            copy.Apply(false);
            return copy;
        }
        finally
        {
            RenderTexture.active = previous;
            RenderTexture.ReleaseTemporary(target);
        }
    }

    // The log of what a coin shows, for the first coin of each card seen on the screen: the renderer that carries the art, its size
    // next to the size of the coin (all its renderers together), so the log tells whether the art fits the circle.
    internal static bool Audit(LettuceMapCoin coin, int nodeId)
    {
        Renderer[] renderers = coin.GetComponentsInChildren<Renderer>(true);
        Renderer carrier = null;
        foreach (Renderer renderer in renderers)
        {
            Material[] materials = renderer.sharedMaterials;
            if (materials != null && materials.Any(Dressed)) { carrier = renderer; break; }
        }
        if (carrier == null) return false;
        Bounds all = renderers[0].bounds;
        foreach (Renderer renderer in renderers) all.Encapsulate(renderer.bounds);
        Bounds art = carrier.bounds;
        Material own = carrier.sharedMaterials.First(Dressed);
        KeepFullColour(carrier, own, nodeId);
        MeshFilter filter = carrier.GetComponent<MeshFilter>();
        string mesh = filter != null && filter.sharedMesh != null ? filter.sharedMesh.name + " " + filter.sharedMesh.vertexCount + " vertices" : "no mesh filter";
        log?.LogInfo("RUNMAP coin " + nodeId + " art: carrier '" + Path(carrier.transform, coin.transform) + "' (" + mesh + ", shader " + (own.shader != null ? own.shader.name : "?") + ", tiling "
            + own.mainTextureScale.x.ToString("0.###") + "," + own.mainTextureScale.y.ToString("0.###") + " offset " + own.mainTextureOffset.x.ToString("0.###") + "," + own.mainTextureOffset.y.ToString("0.###") + "), art "
            + Size(art.size) + " against the whole coin " + Size(all.size) + " (" + renderers.Length + " renderers), art centre off the coin's by "
            + Vector3.Distance(art.center, all.center).ToString("0.##") + ", art/coin width " + (all.size.x > 0.0001f ? (art.size.x / all.size.x).ToString("0.##") : "?"));
        return true;
    }

    private static string Size(Vector3 size) => size.x.ToString("0.##") + "x" + size.y.ToString("0.##") + "x" + size.z.ToString("0.##");

    private static string Path(Transform from, Transform root)
    {
        var names = new List<string>();
        for (Transform step = from; step != null && step != root; step = step.parent) names.Add(step.name);
        names.Reverse();
        return names.Count == 0 ? root.name : string.Join("/", names);
    }
}
