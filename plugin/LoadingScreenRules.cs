using System;
using System.Collections.Generic;
using System.Linq;

// Remix 9.4: the ChronoClash loading screen (plugin/NativeLoadingScreen.cs): where its parts go, how its bar moves and which line it
// shows. Client-free.
internal static class LoadingScreenRules
{
    internal readonly struct Box
    {
        internal readonly int X, Y, Width, Height;
        internal Box(int x, int y, int width, int height) { X = x; Y = y; Width = width; Height = height; }
        internal int Right => X + Width;
        internal int Bottom => Y + Height;
        public override string ToString() => X + "," + Y + " " + Width + "x" + Height;
    }

    // The design is a 16:9 picture; `Unit` is a hundredth of its width in this window.
    internal static double Unit(int width, int height) => Math.Min(width, height * 16.0 / 9) / 100;

    // The background fills the window, cut at the sides or at the top and bottom, never stretched.
    internal static Box Cover(int width, int height, int imageWidth, int imageHeight)
    {
        double scale = Math.Max((double)width / imageWidth, (double)height / imageHeight);
        int w = (int)Math.Ceiling(imageWidth * scale), h = (int)Math.Ceiling(imageHeight * scale);
        return new Box((width - w) / 2, (height - h) / 2, w, h);
    }

    // The game's sound as the screen goes: from nothing to the player's own volume, in step with the picture's fade.
    internal const double SoundRise = 0.8;
    internal static float SoundLevel(double seconds) => (float)Math.Max(0, Math.Min(1, seconds / SoundRise));

    internal static Box Logo(int width, int height, int imageWidth, int imageHeight)
    {
        int w = (int)Math.Round(Unit(width, height) * 42), h = (int)Math.Round((double)w * imageHeight / imageWidth);
        return new Box((width - w) / 2, (int)Math.Round(height * 0.45) - h / 2, w, h);
    }

    internal static Box Bar(int width, int height)
    {
        double unit = Unit(width, height);
        int w = (int)Math.Round(unit * 60), h = Math.Max(4, (int)Math.Round(unit * 0.5));
        return new Box((width - w) / 2, height - (int)Math.Round(height * 0.046) - h, w, h);
    }

    internal static double TextSize(int width, int height) => Math.Max(12, Unit(width, height) * 1.7);

    // The line of text stands over the bar, the whole width of the window, its middle on the bar's.
    internal static Box Text(int width, int height)
    {
        Box bar = Bar(width, height);
        int h = (int)Math.Ceiling(TextSize(width, height) * 1.5), gap = (int)Math.Round(Unit(width, height) * 0.7);
        return new Box(0, bar.Y - gap - h, width, h);
    }

    // The bar is an estimate: it follows the time the last start took, slows down towards the end, and is full only once the game is
    // ready. It never goes back and never stands full while the player still waits.
    internal const double FirstEstimate = 22;
    internal static double Progress(double seconds, double expected)
    {
        double x = Math.Max(0, seconds) / Math.Max(1, expected);
        return x <= 1 ? 0.92 * (1 - Math.Pow(1 - x, 1.35)) : 0.92 + 0.07 * (1 - Math.Exp(-2 * (x - 1)));
    }

    internal static double Estimate(string saved) => double.TryParse(saved?.Trim(), System.Globalization.NumberStyles.Float,
        System.Globalization.CultureInfo.InvariantCulture, out double seconds) && seconds >= 3 && seconds <= 120 ? seconds : FirstEstimate;

    internal const double LineSeconds = 3.2, LineFade = 0.25;
    internal static int LineAt(double seconds) => (int)(Math.Max(0, seconds) / LineSeconds);

    // How much of the line shows: it fades in and out at its ends (the first one is there at once).
    internal static double LineAlpha(double seconds)
    {
        seconds = Math.Max(0, seconds);
        double into = seconds - LineAt(seconds) * LineSeconds;
        double fadeIn = LineAt(seconds) == 0 ? 1 : into / LineFade;
        return Math.Max(0, Math.Min(1, Math.Min(fadeIn, (LineSeconds - into) / LineFade)));
    }

    internal static readonly string[] DefaultLines =
    {
        "Stealing the kobolds' gold...", "Shuffling your bad draws to the top...", "Teaching the boss to topdeck lethal...",
        "Blaming the RNG...", "Waking up the innkeeper...", "Counting lethal wrong...", "Hiding the good relics...", "Feeding the dragon...",
        "Roping the final boss...", "Saying \"Well Played\" before we win...", "Looking for the missing candle...", "Nerfing your favorite card...",
    };

    // The player's own file, one line each ("#" starts a note); none or an empty one keeps the built-in lines. Shuffled per start.
    internal static string[] Lines(IEnumerable<string> file, int seed)
    {
        string[] own = (file ?? Enumerable.Empty<string>()).Select(line => line.Trim()).Where(line => line.Length > 0 && line[0] != '#').ToArray();
        var lines = (own.Length == 0 ? DefaultLines : own).ToArray();
        var random = new Random(seed);
        for (int i = lines.Length - 1; i > 0; i--)
        {
            int j = random.Next(i + 1);
            (lines[i], lines[j]) = (lines[j], lines[i]);
        }
        return lines;
    }
}
