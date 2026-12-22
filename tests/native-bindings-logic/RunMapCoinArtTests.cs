// Remix 8.12: the art on a run map coin (plugin/RunMapCoinArt.cs): the disc the stand-in coin's texture fills, and the card's art laid
// out in it. Client-free; the pixels are made here.
internal static class RunMapCoinArtTests
{
    private static void Check(bool ok, string name)
    {
        if (!ok) throw new Exception("run map coin art: " + name);
        Console.WriteLine("PASS run map coin art: " + name);
    }

    // A texture of art on a transparent background: an opaque disc of the radius at the middle (cx, cy), alpha by pixel.
    private static byte[] DiscAlpha(int size, float cx, float cy, float radius)
    {
        var alpha = new byte[size * size];
        for (int y = 0; y < size; y++)
            for (int x = 0; x < size; x++)
                alpha[y * size + x] = (x + 0.5f - cx) * (x + 0.5f - cx) + (y + 0.5f - cy) * (y + 0.5f - cy) <= radius * radius ? (byte)255 : (byte)0;
        return alpha;
    }

    internal static void Run(string root)
    {
        // The disc a stand-in texture holds: found from its alpha, wherever it sits and however big it is.
        byte[] centred = DiscAlpha(128, 64, 64, 50);
        var disc = RunMapCoinArt.FindDisc(centred, 128, 128);
        Check(disc.Masked && Math.Abs(disc.CenterX - 64) <= 1 && Math.Abs(disc.CenterY - 64) <= 1 && Math.Abs(disc.Radius - 50) <= 1.5f, "a disc in the middle of the texture is found, with its middle and radius");
        var shifted = RunMapCoinArt.FindDisc(DiscAlpha(128, 50, 80, 30), 128, 128);
        Check(shifted.Masked && Math.Abs(shifted.CenterX - 50) <= 1 && Math.Abs(shifted.CenterY - 80) <= 1 && Math.Abs(shifted.Radius - 30) <= 1.5f, "a disc off the middle is found where it is");
        var full = RunMapCoinArt.FindDisc(Enumerable.Repeat((byte)255, 64 * 64).ToArray(), 64, 64);
        Check(!full.Masked && full.CenterX == 32 && full.CenterY == 32 && full.Radius == 32 && full.Transparent == 0f, "a texture with no transparent part is all art: the disc that fits in it");
        var blank = RunMapCoinArt.FindDisc(new byte[64 * 64], 64, 64);
        Check(!blank.Masked && blank.Transparent == 1f, "a texture with no opaque pixel falls back to the whole texture, not to a disc of nothing");
        var speck = new byte[64 * 64];
        speck[10 * 64 + 10] = 255; speck[10 * 64 + 11] = 255;
        Check(!RunMapCoinArt.FindDisc(speck, 64, 64).Masked, "a speck of opaque pixels is not taken for the coin's disc");
        Check(Math.Abs(RunMapCoinArt.FindDisc(DiscAlpha(128, 64, 64, 50), 128, 128).Radius - 50) <= 1.5f, "the radius follows the disc (the smaller side of its box)");
        bool refused = false;
        try { RunMapCoinArt.FindDisc(new byte[3], 128, 128); } catch (ArgumentException) { refused = true; }
        Check(refused, "an alpha that does not fit the texture is refused");

        // The square of the card's art: its middle, the long side cropped.
        RunMapCoinArt.CropSquare(256, 256, out float u, out float v, out float us, out float vs);
        Check(u == 0 && v == 0 && us == 1 && vs == 1, "a square portrait is used whole");
        RunMapCoinArt.CropSquare(512, 256, out u, out v, out us, out vs);
        Check(Math.Abs(u - 0.25f) < 1e-6 && v == 0 && Math.Abs(us - 0.5f) < 1e-6 && vs == 1, "a wide portrait is cropped from its middle");
        RunMapCoinArt.CropSquare(256, 512, out u, out v, out us, out vs);
        Check(u == 0 && Math.Abs(v - 0.25f) < 1e-6 && us == 1 && Math.Abs(vs - 0.5f) < 1e-6, "a tall portrait is cropped from its middle");

        // The edge: inside covered, outside clear, one soft pixel between.
        Check(RunMapCoinArt.Coverage(disc, 64, 64) == 1f && RunMapCoinArt.Coverage(disc, 0, 0) == 0f && RunMapCoinArt.Coverage(disc, 64 + 35, 64 + 35) is > 0f and < 1f, "the disc covers its inside, not its outside, and softens its rim");

        // The art laid out: the portrait's middle is at the disc's middle, its left edge at the disc's left edge, and nothing is outside the disc.
        Func<float, float, (byte, byte, byte)> gradient = (a, b) => ((byte)Math.Round(a * 255), (byte)Math.Round(b * 255), 77);
        byte[] pixels = RunMapCoinArt.Compose(disc, 256, 256, gradient);
        (byte r, byte g, byte b, byte a) At(int x, int y) { int i = (y * 128 + x) * 4; return (pixels[i], pixels[i + 1], pixels[i + 2], pixels[i + 3]); }
        var middle = At(64, 64);
        Check(pixels.Length == 128 * 128 * 4 && Math.Abs(middle.r - 128) <= 3 && Math.Abs(middle.g - 128) <= 3 && middle.b == 77 && middle.a == 255, "the middle of the art lands at the middle of the disc");
        var left = At(64 - 49, 64);
        var top = At(64, 64 + 49);
        Check(left.a == 255 && left.r <= 8 && Math.Abs(left.g - 128) <= 6 && top.a >= 250 && top.g >= 247 && Math.Abs(top.r - 128) <= 6, "the art spans the disc edge to edge, not more and not less");
        Check(At(0, 0).a == 0 && At(127, 127).a == 0 && At(64 + 52, 64).a == 0, "outside the disc the texture is clear");
        // A wide portrait is read from its middle square: the left edge of the disc is the quarter of the wide art.
        byte[] wide = RunMapCoinArt.Compose(disc, 512, 256, gradient);
        int atLeft = (64 * 128 + (64 - 49)) * 4;
        Check(wide[atLeft] >= 62 && wide[atLeft] <= 70, "a wide portrait is cropped to its middle square before it is scaled to the disc");
        // Unmasked: the whole texture is art.
        byte[] solid = RunMapCoinArt.Compose(full, 64, 64, gradient);
        Check(solid[3] == 255 && solid[solid.Length - 1] == 255, "a stand-in with no transparent part gets art on all of the texture");

        // Remix 8.17: a framed stand-in (the client's LOE_08CoinPortrait: a whole portrait, its tiling 0.4 at 0.38,0.49 on its own boss's
        // face) gives every hero the same frame of its own: a FaceShare window of the middle square, centred across, a little above
        // the middle, inside the texture, and far wider than the stand-in's 0.4 (the art no longer zoomed 2.5 times past the circle).
        RunMapCoinArt.Frame(512, 512, out float sx, out float sy, out float ox, out float oy);
        Check(Math.Abs(sx - RunMapCoinArt.FaceShare) < 1e-6 && Math.Abs(sy - RunMapCoinArt.FaceShare) < 1e-6 && sx > 0.4f * 1.5f && sx < 1f,
            "a square portrait shows FaceShare of itself in the circle, much more than the stand-in boss's 0.4");
        Check(Math.Abs(ox + sx / 2f - 0.5f) < 1e-6 && Math.Abs(oy + sy / 2f - RunMapCoinArt.FaceCentreV) < 1e-6 && RunMapCoinArt.FaceCentreV >= 0.5f,
            "the frame is centred across the portrait and a little above its middle");
        Check(ox >= 0f && oy >= 0f && ox + sx <= 1f && oy + sy <= 1f, "the frame stays inside the portrait");
        RunMapCoinArt.Frame(1024, 512, out float wx, out float wy, out float wox, out float woy);
        Check(Math.Abs(wx - 0.5f * RunMapCoinArt.FaceShare) < 1e-6 && Math.Abs(wy - RunMapCoinArt.FaceShare) < 1e-6 && Math.Abs(wox + wx / 2f - 0.5f) < 1e-6,
            "a wide portrait is framed in its middle square, the circle not stretched");
        RunMapCoinArt.Frame(256, 256, out float qx, out float qy, out float qox, out float qoy);
        Check(qx == sx && qy == sy && qox == ox && qoy == oy, "every portrait size gets the same frame: drawn in the same place on every coin");

        // Remix 8.43 coins: every coin with a portrait in full colour (the user: the circles looked whitish). The shader's contrast
        // washed the art (0.01 pale, 1 white in the game), so it goes to 0; the desaturation 0, a saturation 1, the rest kept.
        Check(RunMapCoinArt.FullColourFloat("_Desaturate", 1f) == 0f && RunMapCoinArt.FullColourFloat("_Saturation", 0.2f) == 1f
            && RunMapCoinArt.FullColourFloat("_Contrast", 0.01f) == 0f && RunMapCoinArt.FullColourContrast == 0f
            && RunMapCoinArt.FullColourFloat("_Intensity", 2.3f) == 2.3f && RunMapCoinArt.FullColourFloat("_AvgLum", 29.23f) == 29.23f
            && RunMapCoinArt.FullColourFloat("_LightingBlend", 0f) == 0f,
            "a full-colour coin: no desaturation, no contrast wash, its intensity and other values kept");
        Check(Math.Abs(RunMapCoinArt.NeutralTint(2.3f) * 2.3f - 1f) < 1e-6 && RunMapCoinArt.NeutralTint(1f) == 1f && RunMapCoinArt.NeutralTint(0.5f) == 1f,
            "the tint times the intensity is 1: the art at its own brightness");

        // Remix 8.47 (the user, live on 8.46: the bosses in full colour are right, the special nodes lost their old look): 8.43's
        // full colour only for the start and the plain fights; the elite, optional and enhanced fights keep 8.20's values (the
        // contrast the shader has, only the desaturation in the property block, no tint there), the visits 8.19's muted copy under
        // the shader's own gold.
        Check(RunMapCoinArt.LookOf(RunMapKind.Fight) == RunMapCoinArt.CoinLook.FullColour && RunMapCoinArt.LookOf(RunMapKind.FinalBoss) == RunMapCoinArt.CoinLook.FullColour
            && RunMapCoinArt.LookOf(RunMapKind.Start) == RunMapCoinArt.CoinLook.FullColour,
            "the start and the plain fights (the whitish coins of 8.42) are in full colour");
        Check(new[] { RunMapKind.Elite, RunMapKind.Enhanced }.All(k => RunMapCoinArt.LookOf(k) == RunMapCoinArt.CoinLook.FullColour),
            "remix 8.68: the elites' portraits too (8.20's look left them burnt)");
        Check(RunMapCoinArt.LookOf(RunMapKind.Optional) == RunMapCoinArt.CoinLook.Fight820
            && ((RunMapKind[])Enum.GetValues(typeof(RunMapKind))).Where(RunMapKinds.IsVisit).All(k => RunMapCoinArt.LookOf(k) == RunMapCoinArt.CoinLook.Muted),
            "the optional fight keeps 8.20's look, every visit 8.19's muted one");
        var fight820 = RunMapCoinArt.CoinLook.Fight820;
        Check(RunMapCoinArt.LookFloat(fight820, "_Desaturate", 1f) == 0f && RunMapCoinArt.LookFloat(fight820, "_Contrast", 0.01f) == 0.01f
            && RunMapCoinArt.LookFloat(fight820, "_Intensity", 2.3f) == 2.3f && RunMapCoinArt.NeutralTinted(fight820)
            && RunMapCoinArt.InBlock(fight820, "_Desaturate") && !RunMapCoinArt.InBlock(fight820, "_Contrast") && !RunMapCoinArt.TintInBlock(fight820),
            "a special fight: 8.20's values exactly (desaturation 0 and the neutral tint, the contrast 0.01 kept; only the desaturation in the block)");
        var muted = RunMapCoinArt.CoinLook.Muted;
        Check(RunMapCoinArt.LookFloat(muted, "_Desaturate", 1f) == 1f && RunMapCoinArt.LookFloat(muted, "_Contrast", 0.01f) == 0.01f
            && !RunMapCoinArt.NeutralTinted(muted) && !RunMapCoinArt.InBlock(muted, "_Desaturate") && !RunMapCoinArt.TintInBlock(muted),
            "a visit's coin changes none of the shader's values (its gold over the muted copy)");
        var fullLook = RunMapCoinArt.CoinLook.FullColour;
        Check(RunMapCoinArt.LookFloat(fullLook, "_Contrast", 0.01f) == 0f && RunMapCoinArt.InBlock(fullLook, "_Contrast") && RunMapCoinArt.TintInBlock(fullLook),
            "a plain fight: 8.43's values, in the block too");
        var red = RunMapCoinArt.Mute(220, 30, 30);
        var white = RunMapCoinArt.Mute(255, 255, 255);
        Check(red.r - red.b < 220 - 30 && white.b < white.r && RunMapCoinArt.MutedColour is > 0f and < 0.5f,
            "the muted copy keeps under half of the colour and warms toward the parchment");
        RunMapCoinArt.CopySize(1024, 512, 512, out int cw, out int ch);
        Check(cw == 512 && ch == 256, "the muted copy keeps the shape at no side past the largest");

        // The plugin's side: pinned in the source.
        string art = File.ReadAllText(Path.Combine(root, "plugin", "NativeRunMapArt.cs"));
        string probe = File.ReadAllText(Path.Combine(root, "plugin", "NativeRunMapProbe.cs"));
        string build = File.ReadAllText(Path.Combine(root, "plugin", "NativeRunMap.cs"));
        Check(probe.Contains("NativeRunMapArt.FullColour(cardId, coin, look);") && probe.Contains("NativeRunMapArt.Mute(cardId, portrait)")
            && art.Contains("RunMapCoinArt.LookFloat(look, name, before)") && art.Contains("RunMapCoinArt.LookFloat(look, name, own.GetFloat(name))")
            && art.Contains("RunMapCoinArt.InBlock(look, name)") && art.Contains("RunMapCoinArt.TintInBlock(look)")
            && build.Contains("NativeRunMapProbe.NoteCoin(asset, node.Id, kind)") && build.Contains("NativeRunMapProbe.NoteCoin(visit, node.Id, kind)")
            && art.Contains("RUNMAP coin colour (card ") && probe.Contains("RUNMAP coin look: node "),
            "each coin takes its node's look, in its material and its property block, and the log says which node gets which");
        Check(probe.Contains("NativeRunMapArt.Dress(cardId, stand, portrait)") && art.Contains("RunMapCoinArt.FindDisc(") && art.Contains("RunMapCoinArt.Compose("),
            "a card's coin art is laid out in the stand-in's layout, and falls back to the portrait as it is when that fails");
        Check(art.Contains("RunMapCoinArt.Frame(portrait.width, portrait.height") && art.Contains("coin.mainTextureScale = new Vector2(scaleX, scaleY)")
            && art.Contains("coin.mainTextureOffset = new Vector2(offsetX, offsetY)") && art.Contains("if (!disc.Masked)"),
            "on a framed stand-in the coin's copy takes the card's own frame, not the stand-in boss's");
        Check(probe.Contains("\"DrawCoinConnectionLines\"") && probe.Contains("nameof(StraightLines)") && probe.Contains("ConnectionType.SAME_ROW") && probe.Contains("line.RefreshLine();"),
            "the run map's lines become one straight line for each edge, with the screen's own line code");
        Check(probe.Contains("expected.Contains(key)") && probe.Contains("drawn.Add(key)") && probe.Contains("belongs to no coin") && probe.Contains("RUNMAP lines: "),
            "a line without an edge, a doubled one and an orphan are switched off, and the log counts them");
        Check(probe.Contains("RUNMAP edges row ") && art.Contains("art/coin width") && art.Contains("RUNMAP coin art of card "), "the log says each edge, the art's layout and how big the art is next to the coin");
    }
}
