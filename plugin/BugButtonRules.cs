using System;

// Remix 9.9: the bug button beside the gear (NativeRunBugButton). Client-free: the form's address, the button's words, the picture's
// file and how the bug takes the gear's place on the client's own button.
internal static class BugButtonRules
{
    // The button opens SoloStone's own Report Issue window (a zip for the bug section on Discord), as its players are used to. A form in
    // the config is opened instead; each word in capitals of an address like this one is a field the game fills in (Filled).
    internal const string ReportForm = "https://docs.google.com/forms/d/e/1FAIpQLSfC6vVT8oKWZkPZeaHC0Rl6uQp76Xn1hDTIRXFpbvtvKbfehg/viewform?usp=pp_url"
        + "&entry.1872577047=VERSION&entry.886385218=CLASS&entry.1678101168=BOSS&entry.544583690=RELICS";
    // Windows hands an address to the browser only up to about this long.
    internal const int LongestForm = 2000;
    internal const string Row = "Report Bug", TipHeader = "Report Bug", TipText = "Something went wrong? Tell me what happened.";

    // Only a web address over https ever reaches the browser.
    internal static string Form(string configured, string builtIn = null)
    {
        foreach (string one in new[] { configured, builtIn })
            if (!string.IsNullOrWhiteSpace(one) && Uri.TryCreate(one.Trim(), UriKind.Absolute, out Uri address)
                && address.Scheme == Uri.UriSchemeHttps && address.Host.Length > 0) return address.AbsoluteUri;
        return null;
    }

    // The form with what is known of the run: the player sees it and may change it, and nothing is sent until they press Submit. A field
    // with nothing to say is left empty, and relics that would make the address too long are counted instead.
    internal static string Filled(string form, string version, string hero, string boss, System.Collections.Generic.IReadOnlyList<string> relics)
    {
        if (form == null) return null;
        int all = relics?.Count ?? 0;
        for (int told = all; ; told--)
        {
            string list = told == 0 ? "" : string.Join(", ", System.Linq.Enumerable.Take(relics, told));
            if (told < all) list += (told == 0 ? "" : ", ") + "+" + (all - told) + " more";
            string filled = form;
            foreach (var (mark, value) in new[] { ("=VERSION", version), ("=CLASS", hero), ("=BOSS", boss), ("=RELICS", list) })
                filled = filled.Replace(mark, "=" + Uri.EscapeDataString(value ?? ""));
            if (filled.Length <= LongestForm || told == 0) return filled;
        }
    }

    // The post for the bug section on Discord, in the form SoloStone's players fill in, with what the game knows already in it. Open Discord
    // copies it; the player pastes it and writes the first three. Discord takes 2000 characters, and the player needs room to write.
    internal const int LongestReport = 1200;
    internal static string Report(string version, string mode, string hero, string boss, System.Collections.Generic.IReadOnlyList<string> relics)
    {
        int all = relics?.Count ?? 0;
        string Or(string value) => string.IsNullOrWhiteSpace(value) ? "-" : value;
        for (int told = all; ; told--)
        {
            string list = told == 0 ? "" : string.Join(", ", System.Linq.Enumerable.Take(relics, told));
            if (told < all) list += (told == 0 ? "" : ", ") + "+" + (all - told) + " more";
            string post = "**What happened:**\n\n**What you expected:**\n\n**Steps to reproduce:**\n\n"
                + "**ChronoClash version:** " + Or(version) + "\n**Mode:** " + Or(mode) + "\n**Class:** " + Or(hero) + "\n**Boss:** " + Or(boss)
                + "\n**Relics:** " + Or(list) + "\n**Screenshot, clip or zip:** ";
            if (post.Length <= LongestReport || told == 0) return post;
        }
    }

    // ---- The client's button: a piece of the 1024 x 1024 Chat_v2 sheet (pixels from its bottom left), drawn here at 4 times its size.

    internal const int Sheet = 1024, Left = 134, Bottom = 7, Wide = 78, High = 54, Scale = 4;
    internal const int PixelsWide = Wide * Scale, PixelsHigh = High * Scale;
    // The gear: its middle, and the dark hole it sits in (its rows end before the frame's inner edge).
    private const float GearX = 174.5f - Left, GearY = 34.5f - Bottom, GearRadius = 22f;
    private const float HoleBottom = 16.5f - Bottom, HoleTop = 52.5f - Bottom;
    private static readonly byte[] Hole = { 25, 23, 25 };

    // The gear is painted over with the hole's own dark and the bug is put in its place. Rows run from the bottom, 4 bytes a pixel (RGBA).
    internal static void Compose(byte[] button, Picture bug)
    {
        if (button == null || button.Length != PixelsWide * PixelsHigh * 4) throw new ArgumentException("button picture size");
        int left = (int)Math.Round(GearX * Scale - bug.Width / 2.0), bottom = (int)Math.Round(GearY * Scale - bug.Height / 2.0);
        if (left < 0 || bottom < 0 || left + bug.Width > PixelsWide || bottom + bug.Height > PixelsHigh) throw new ArgumentException("bug picture too large");
        for (int y = 0; y < PixelsHigh; y++)
            for (int x = 0; x < PixelsWide; x++)
            {
                int at = (y * PixelsWide + x) * 4;
                float px = (x + .5f) / Scale, py = (y + .5f) / Scale;
                float far = (float)Math.Sqrt((px - GearX) * (px - GearX) + (py - GearY) * (py - GearY));
                // A pixel's width of fade at every edge, so the fill leaves no line.
                float dark = Math.Min(Fade(GearRadius - far), Math.Min(Fade(py - HoleBottom), Fade(HoleTop - py)));
                int bx = x - left, by = y - bottom;
                float ink = 0; int from = 0;
                if (bx >= 0 && by >= 0 && bx < bug.Width && by < bug.Height) { from = (by * bug.Width + bx) * 4; ink = bug.Rgba[from + 3] / 255f; }
                for (int channel = 0; channel < 3; channel++)
                {
                    float value = button[at + channel] * (1 - dark) + Hole[channel] * dark;
                    button[at + channel] = (byte)Math.Round(value * (1 - ink) + (ink > 0 ? bug.Rgba[from + channel] * ink : 0));
                }
            }
    }

    private static float Fade(float inside) => Math.Max(0f, Math.Min(1f, inside + .5f));

    // ---- The bug's picture: an uncompressed 32-bit TGA, its rows from the bottom as they are stored.

    internal sealed class Picture { internal int Width, Height; internal byte[] Rgba; }

    internal static Picture ReadTga(byte[] file) => ReadTga(file, PixelsWide, PixelsHigh);

    internal static Picture ReadTga(byte[] file, int widest, int highest)
    {
        if (file == null || file.Length < 18 || file[1] != 0 || file[2] != 2 || file[16] != 32 || (file[17] & 0x30) != 0)
            throw new FormatException("not an uncompressed 32-bit TGA with its rows from the bottom");
        int width = file[12] | file[13] << 8, height = file[14] | file[15] << 8, start = 18 + file[0], size = width * height * 4;
        if (width == 0 || height == 0 || width > widest || height > highest || file.Length < start + size) throw new FormatException("TGA size " + width + "x" + height);
        var rgba = new byte[size];
        for (int i = 0; i < size; i += 4)
        {
            rgba[i] = file[start + i + 2]; rgba[i + 1] = file[start + i + 1]; rgba[i + 2] = file[start + i]; rgba[i + 3] = file[start + i + 3];
        }
        return new Picture { Width = width, Height = height, Rgba = rgba };
    }
}
