using System;

// remix 8.12: the art on a run map coin, client-free (native-bindings-logic tests it). The client's boss coin takes its art from a
// material made for it: a texture where the portrait is a disc (with the rest of the texture transparent) that the coin's own mesh
// shows. A card with no such material gets the stand-in's, and a Hearthstone hero's portrait is a plain rectangle of art: put on
// that material as it is, it fills the whole mesh, past the coin's circle, and is not centred in it. The art is laid out again in the
// stand-in's own layout instead: the disc the stand-in's texture fills (found from its alpha) gets the card's art, cropped to a
// square from its middle and scaled to the disc, with the same soft edge a disc has; NativeRunMapArt does the texture work. A stand-in
// with no transparent part is a framed portrait instead, and the card's portrait gets a frame of its own (Frame, remix 8.17).
internal static class RunMapCoinArt
{
    // The disc of a texture that holds art: its middle and radius in pixels. Masked: the texture has transparent parts and the
    // disc is the box of the opaque ones; otherwise the art fills the whole texture and the disc is the one that fits in it.
    internal readonly struct Disc
    {
        internal Disc(bool masked, float centerX, float centerY, float radius, int width, int height, float transparent)
        {
            Masked = masked; CenterX = centerX; CenterY = centerY; Radius = radius; Width = width; Height = height; Transparent = transparent;
        }
        internal bool Masked { get; }
        internal float CenterX { get; }
        internal float CenterY { get; }
        internal float Radius { get; }
        internal int Width { get; }
        internal int Height { get; }
        // The share of the texture's pixels that are transparent (0 to 1).
        internal float Transparent { get; }
    }

    // A pixel with at least this much alpha (of 255) is art.
    internal const int OpaqueFrom = 128;

    // Below this share of transparent pixels a texture counts as filled (rounding noise at the corners of a compressed texture).
    internal const float FilledBelow = 0.02f;

    // A disc smaller than this share of the texture (a speck of opaque pixels) is not the coin's art.
    internal const float SmallestDisc = 0.2f;

    // The disc a texture's alpha channel (one byte per pixel, rows from the bottom) holds.
    internal static Disc FindDisc(byte[] alpha, int width, int height)
    {
        if (alpha == null || width <= 0 || height <= 0 || alpha.Length < width * height) throw new ArgumentException("alpha does not fit the texture");
        int minX = width, maxX = -1, minY = height, maxY = -1, clear = 0;
        for (int y = 0; y < height; y++)
            for (int x = 0; x < width; x++)
            {
                if (alpha[y * width + x] >= OpaqueFrom)
                {
                    if (x < minX) minX = x;
                    if (x > maxX) maxX = x;
                    if (y < minY) minY = y;
                    if (y > maxY) maxY = y;
                }
                else clear++;
            }
        float transparent = clear / (float)(width * height);
        Disc whole = new Disc(false, width / 2f, height / 2f, Math.Min(width, height) / 2f, width, height, transparent);
        if (maxX < 0 || transparent < FilledBelow) return whole;
        float boxWidth = maxX - minX + 1, boxHeight = maxY - minY + 1;
        float radius = Math.Min(boxWidth, boxHeight) / 2f;
        if (radius < Math.Min(width, height) * SmallestDisc / 2f) return whole;
        return new Disc(true, minX + boxWidth / 2f, minY + boxHeight / 2f, radius, width, height, transparent);
    }

    // The square of a source texture the art is cut from, as a corner and a size in 0..1 (its middle, the long side cropped).
    internal static void CropSquare(int width, int height, out float u, out float v, out float uSize, out float vSize)
    {
        if (width <= 0 || height <= 0) throw new ArgumentException("empty texture");
        uSize = width > height ? height / (float)width : 1f;
        vSize = height > width ? width / (float)height : 1f;
        u = (1f - uSize) / 2f;
        v = (1f - vSize) / 2f;
    }

    // remix 8.17: the client's stand-in (LOE_08CoinPortrait.mat in 37.0.0.254477) is not a disc on a transparent texture but a whole
    // portrait the material frames: the coin's mesh shows the window its tiling and offset name (0.4 of the texture at 0.38,0.49, the
    // stand-in boss's own face). A hero's art laid over the whole texture (8.12) showed through that window: zoomed in 2.5 times and
    // off to the upper right, too big for the circle and not centred. On such a stand-in the coin's copy takes the portrait as it is
    // and a frame of its own instead, the same for every hero: the middle square of the portrait (Frame's crop), FaceShare of it
    // across the circle, centred across and a little above the middle, where a Hearthstone hero portrait has its face.
    internal const float FaceShare = 0.72f;
    internal const float FaceCentreV = 0.56f;

    // The window of a `width` by `height` portrait that a coin shows, as the material's tiling (scale) and offset, in 0..1.
    internal static void Frame(int width, int height, out float scaleX, out float scaleY, out float offsetX, out float offsetY)
    {
        CropSquare(width, height, out float u, out float v, out float uSize, out float vSize);
        scaleX = uSize * FaceShare;
        scaleY = vSize * FaceShare;
        offsetX = u + uSize * (0.5f - FaceShare / 2f);
        offsetY = v + vSize * (FaceCentreV - FaceShare / 2f);
    }

    // remix 8.43 (the user: the map's circles look whitish, he wants them in proper colour): every coin with a portrait, fights and
    // visits alike, shows it in its own colours (8.19's muted visit copy is gone). The client's coin shader
    // (Hero/Unlit/Unlit_Texture_Desaturate) carries _Color, _Desaturate, _Contrast, _Intensity and _AvgLum (live log: _Color a dark
    // gold, _Desaturate 1, _Contrast 0.01, _Intensity 2.3, _AvgLum 29.23). What the game showed: _Contrast 0.01 left the art pale,
    // _Contrast 1 (8.25) turned it white, so the wash grows with _Contrast (about _Contrast x _AvgLum: 0.29 of it at 0.01, all of it at
    // 1). A full-colour coin takes _Contrast 0 (none of the wash), _Desaturate 0 (a saturation 1) and a neutral grey tint of
    // 1/_Intensity (the art at its own brightness, 8.21). Other properties are kept.
    internal const float FullColourContrast = 0f;

    // The value a full-colour coin gives a float property of the shader, from its name and the value it had.
    internal static float FullColourFloat(string property, float value)
    {
        string lower = (property ?? "").ToLowerInvariant();
        if (lower.Contains("desat")) return 0f;
        if (lower.Contains("saturat")) return 1f;
        if (lower.Contains("contrast")) return FullColourContrast;
        return value;
    }

    // The grey a full-colour coin's tint takes: 1/_Intensity, so tint times intensity is 1 (the art's own brightness).
    internal static float NeutralTint(float intensity) => intensity > 1f ? 1f / intensity : 1f;

    // remix 8.47 (the user, live on 8.46: the bosses in full colour are right, but the special nodes lost their old look): 8.43's
    // full colour is only for the coins that were whitish, the start and the plain fights (Fight, FinalBoss). The special nodes keep
    // the material values they had before 8.43: the elite, optional and enhanced fights 8.20's fight values (_Desaturate 0, the
    // neutral tint, the shader's own _Contrast 0.01; only _Desaturate in the property block), every visit 8.19's muted copy of its
    // portrait under the shader's own gold (no value changed). remix 8.68 (the user: the elites' portraits are burnt, the others are
    // right): the elites take the plain fights' look; 8.20's is kept for the optional fight alone.
    internal enum CoinLook { FullColour, Fight820, Muted }

    internal static CoinLook LookOf(RunMapKind kind)
    {
        switch (kind)
        {
            case RunMapKind.Start: case RunMapKind.Fight: case RunMapKind.FinalBoss: case RunMapKind.Elite: case RunMapKind.Enhanced: return CoinLook.FullColour;
            case RunMapKind.Optional: return CoinLook.Fight820;
            default: return CoinLook.Muted;
        }
    }

    // The value a coin of `look` gives a float property of the shader (Muted: the shader's own, unchanged).
    internal static float LookFloat(CoinLook look, string property, float value)
    {
        if (look == CoinLook.FullColour) return FullColourFloat(property, value);
        if (look == CoinLook.Muted) return value;
        string lower = (property ?? "").ToLowerInvariant();
        if (lower.Contains("desat")) return 0f;
        if (lower.Contains("saturat")) return 1f;
        return value;
    }

    // Whether a coin of `look` takes the neutral tint (8.20 and 8.43; a muted visit keeps the shader's gold).
    internal static bool NeutralTinted(CoinLook look) => look != CoinLook.Muted;

    // Whether a coin of `look` puts the float property in its renderer's property block too (8.20: _Desaturate only; 8.43 also the
    // saturation and the contrast) and its tint (8.43 only).
    internal static bool InBlock(CoinLook look, string property)
    {
        if (look == CoinLook.Muted) return false;
        string lower = (property ?? "").ToLowerInvariant();
        return lower.Contains("desat") || look == CoinLook.FullColour && (lower.Contains("saturat") || lower.Contains("contrast"));
    }

    internal static bool TintInBlock(CoinLook look) => look == CoinLook.FullColour;

    // remix 8.19 coins (back in 8.47 for the visits): a visit's portrait in the visits' muted colour: MutedColour of its colour kept
    // around its grey, warmed toward the parchment of the map's visit icons and a little darker.
    internal const float MutedColour = 0.3f;
    internal const float MutedRed = 0.95f, MutedGreen = 0.86f, MutedBlue = 0.7f;

    internal static (byte r, byte g, byte b) Mute(byte r, byte g, byte b)
    {
        float grey = 0.299f * r + 0.587f * g + 0.114f * b;
        byte Channel(byte value, float tint)
        {
            float kept = (grey + (value - grey) * MutedColour) * tint;
            return (byte)Math.Max(0, Math.Min(255, (int)Math.Round(kept)));
        }
        return (Channel(r, MutedRed), Channel(g, MutedGreen), Channel(b, MutedBlue));
    }

    // The size a copy of a `width` by `height` texture is made at: no side past `largest`, the shape kept.
    internal static void CopySize(int width, int height, int largest, out int copyWidth, out int copyHeight)
    {
        if (width <= 0 || height <= 0 || largest <= 0) throw new ArgumentException("empty texture");
        float scale = Math.Min(1f, largest / (float)Math.Max(width, height));
        copyWidth = Math.Max(1, (int)Math.Round(width * scale));
        copyHeight = Math.Max(1, (int)Math.Round(height * scale));
    }

    // How much of the pixel (x, y) the disc covers: 1 inside, 0 outside, a one pixel soft edge.
    internal static float Coverage(Disc disc, int x, int y)
    {
        float dx = x + 0.5f - disc.CenterX, dy = y + 0.5f - disc.CenterY;
        float distance = (float)Math.Sqrt(dx * dx + dy * dy);
        float cover = disc.Radius - distance + 0.5f;
        return cover <= 0f ? 0f : cover >= 1f ? 1f : cover;
    }

    // Where the art's source is read for the pixel (x, y): the disc's own square (its middle to its edge) is the cropped source.
    internal static void SourcePoint(Disc disc, int x, int y, float cropU, float cropV, float cropUSize, float cropVSize, out float u, out float v)
    {
        float nx = (x + 0.5f - disc.CenterX) / (2f * disc.Radius) + 0.5f;
        float ny = (y + 0.5f - disc.CenterY) / (2f * disc.Radius) + 0.5f;
        u = cropU + Math.Min(1f, Math.Max(0f, nx)) * cropUSize;
        v = cropV + Math.Min(1f, Math.Max(0f, ny)) * cropVSize;
    }

    // The coin's texture: RGBA bytes, rows from the bottom, `width` by `height`. `sample` gives the card's art at (u, v) of its
    // cropped square as r, g, b (0..255); a pixel outside the disc is clear, and the whole texture is art when it was not masked.
    internal static byte[] Compose(Disc disc, int sourceWidth, int sourceHeight, Func<float, float, (byte r, byte g, byte b)> sample)
    {
        CropSquare(sourceWidth, sourceHeight, out float cropU, out float cropV, out float cropUSize, out float cropVSize);
        var pixels = new byte[disc.Width * disc.Height * 4];
        for (int y = 0; y < disc.Height; y++)
            for (int x = 0; x < disc.Width; x++)
            {
                float cover = disc.Masked ? Coverage(disc, x, y) : 1f;
                if (cover <= 0f) continue;
                SourcePoint(disc, x, y, cropU, cropV, cropUSize, cropVSize, out float u, out float v);
                var color = sample(u, v);
                int at = (y * disc.Width + x) * 4;
                pixels[at] = color.r; pixels[at + 1] = color.g; pixels[at + 2] = color.b; pixels[at + 3] = (byte)Math.Round(cover * 255f);
            }
        return pixels;
    }
}
