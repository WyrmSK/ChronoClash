using System;

// The hero picker's crown by how many runs that class has won: wood, bronze, silver, gold and diamond. The colours are ramps
// over the native gold crown's own light and shade (no art of ours); gold is the client's crown as it is.
public enum RunCrown { None, Wood, Bronze, Silver, Gold, Diamond }

public static class RunCrowns
{
    public static RunCrown Of(int wins) => wins >= 50 ? RunCrown.Diamond : wins >= 25 ? RunCrown.Gold : wins >= 10 ? RunCrown.Silver
        : wins >= 5 ? RunCrown.Bronze : wins >= 1 ? RunCrown.Wood : RunCrown.None;

    // Five stops from shadow to highlight (r, g, b); null = the client's own colours.
    private static int[][] Ramp(RunCrown crown)
    {
        switch (crown)
        {
            case RunCrown.Wood: return new[] { new[] { 28, 15, 8 }, new[] { 84, 48, 24 }, new[] { 134, 84, 44 }, new[] { 176, 120, 70 }, new[] { 214, 164, 108 } };
            case RunCrown.Bronze: return new[] { new[] { 34, 12, 6 }, new[] { 112, 52, 24 }, new[] { 186, 98, 48 }, new[] { 236, 156, 94 }, new[] { 255, 220, 176 } };
            case RunCrown.Silver: return new[] { new[] { 20, 24, 32 }, new[] { 84, 92, 106 }, new[] { 152, 162, 176 }, new[] { 212, 220, 230 }, new[] { 255, 255, 255 } };
            case RunCrown.Diamond: return new[] { new[] { 24, 52, 104 }, new[] { 62, 128, 190 }, new[] { 126, 198, 232 }, new[] { 200, 238, 250 }, new[] { 255, 255, 255 } };
            default: return null;
        }
    }
    public static bool Repaints(RunCrown crown) => Ramp(crown) != null;

    // The crown's colour where the native one has the luminance `light` (0-1), at (x, y): pixels across and down the crown's
    // part of the texture, of a 379-pixel-wide crown. Wood gets a grain that follows the band's curve, diamond flat facets.
    public static int[] Paint(RunCrown crown, double light, double x, double y)
    {
        int[][] ramp = Ramp(crown);
        if (ramp == null) throw new ArgumentOutOfRangeException(nameof(crown));
        if (crown == RunCrown.Wood)
        {
            double across = x - 184, ring = Math.Sqrt(across * across + (y - 344) * (y - 344));
            light = (light - 0.45) * 0.8 + 0.45 + 0.07 * Math.Sin(ring * 1.5 + 2.2 * Math.Sin(across * 0.045) + 1.2 * Math.Sin(x * 0.13 + ring * 0.2));
        }
        else if (crown == RunCrown.Diamond)
        {
            double down = y / (14 * 0.866), row = Math.Floor(down), along = x / 14 + (row % 2 == 0 ? 0 : 0.5), cell = Math.Floor(along);
            bool up = Math.Abs(along - cell - 0.5) * 2 < down - row;
            double seed = Math.Sin((up || along - cell < 0.5 ? cell : cell + 1) * 12.9898 + row * 78.233 + (up ? 37.719 : 0)) * 43758.5453;
            light = 0.5 + (light - 0.5) * 0.85 + 0.34 * (seed - Math.Floor(seed) - 0.5);
        }
        double at = Math.Max(0, Math.Min(1, light)) * 4;
        int stop = Math.Min(3, (int)at);
        var colour = new int[3];
        for (int i = 0; i < 3; i++) colour[i] = (int)Math.Round(ramp[stop][i] + (ramp[stop + 1][i] - ramp[stop][i]) * (at - stop));
        return colour;
    }
}
