using System;
using System.Runtime.InteropServices;
using System.Threading;

// 0.1.3: the ChronoClash music under the loading screen, on its own thread and straight to Windows, since the game's own sound is not ready
// for most of that time and its thread stands still. A background thread with a time limit: it can never hold the game back.
internal sealed class LoadingScreenMusic
{
    private const int Buffers = 4, Milliseconds = 50, Done = 1;
    private const double Limit = 180;
    private readonly LoadingScreenRules.Loop loop;
    private readonly Action<string> log;
    private volatile float wanted;
    private volatile bool leaving;

    internal LoadingScreenMusic(LoadingScreenRules.Loop loop, float level, Action<string> log)
    {
        this.loop = loop; this.log = log; Level = level;
        new Thread(Run) { IsBackground = true, Name = "ChronoClash loading music" }.Start();
    }

    // The player's music volume, 0 to 1.
    internal float Level { set => wanted = Math.Max(0, Math.Min(1, value)) * LoadingScreenRules.MusicGain; }

    // Fades out and ends.
    internal void Leave() => leaving = true;

    private void Run()
    {
        IntPtr device = IntPtr.Zero;
        var headers = new IntPtr[Buffers]; var data = new IntPtr[Buffers];
        int headerSize = Marshal.SizeOf(typeof(Header)), flags = (int)Marshal.OffsetOf(typeof(Header), "Flags");
        try
        {
            var format = new Format { Tag = 1, Channels = (short)loop.Channels, Rate = loop.Rate, Bits = 16, Block = (short)(loop.Channels * 2), Bytes = loop.Rate * loop.Channels * 2 };
            int refused = waveOutOpen(out device, -1, ref format, IntPtr.Zero, IntPtr.Zero, 0);
            if (refused != 0) { device = IntPtr.Zero; log("LOADING_MUSIC no sound device: " + refused); return; }
            var part = new short[loop.Rate * Milliseconds / 1000 * loop.Channels];
            for (int i = 0; i < Buffers; i++)
            {
                data[i] = Marshal.AllocHGlobal(part.Length * 2); headers[i] = Marshal.AllocHGlobal(headerSize);
                Marshal.StructureToPtr(new Header { Data = data[i], Length = part.Length * 2 }, headers[i], false);
                if (waveOutPrepareHeader(device, headers[i], headerSize) != 0) throw new InvalidOperationException("buffer refused");
                Marshal.WriteInt32(headers[i], flags, Marshal.ReadInt32(headers[i], flags) | Done);
            }
            int at = 0; float level = 0, step = (float)(LoadingScreenRules.MusicGain / (LoadingScreenRules.SoundRise * loop.Rate));
            var clock = System.Diagnostics.Stopwatch.StartNew();
            log("LOADING_MUSIC playing");
            while (!(leaving && level <= 0) && clock.Elapsed.TotalSeconds < Limit)
            {
                for (int i = 0; i < Buffers; i++)
                {
                    if ((Marshal.ReadInt32(headers[i], flags) & Done) == 0) continue;
                    LoadingScreenRules.Fill(loop, part, ref at, ref level, leaving ? 0 : wanted, step);
                    Marshal.Copy(part, 0, data[i], part.Length);
                    if (waveOutWrite(device, headers[i], headerSize) != 0) throw new InvalidOperationException("the device is gone");
                }
                Thread.Sleep(10);
            }
            Thread.Sleep(Buffers * Milliseconds);   // what is queued, already faded
            log("LOADING_MUSIC ended");
        }
        catch (Exception error) { log("LOADING_MUSIC stopped: " + error.Message); }
        finally
        {
            if (device != IntPtr.Zero)
            {
                waveOutReset(device);
                foreach (IntPtr header in headers) if (header != IntPtr.Zero) waveOutUnprepareHeader(device, header, headerSize);
                // Memory the device still holds is left to it.
                if (waveOutClose(device) == 0) for (int i = 0; i < Buffers; i++) { Marshal.FreeHGlobal(headers[i]); Marshal.FreeHGlobal(data[i]); }
            }
        }
    }

    [StructLayout(LayoutKind.Sequential, Pack = 2)]
    private struct Format { public short Tag, Channels; public int Rate, Bytes; public short Block, Bits, Extra; }

    [StructLayout(LayoutKind.Sequential)]
    private struct Header { public IntPtr Data; public int Length, Recorded; public IntPtr User; public int Flags, Loops; public IntPtr Next, Reserved; }

    [DllImport("winmm")] private static extern int waveOutOpen(out IntPtr device, int id, ref Format format, IntPtr callback, IntPtr instance, int flags);
    [DllImport("winmm")] private static extern int waveOutPrepareHeader(IntPtr device, IntPtr header, int size);
    [DllImport("winmm")] private static extern int waveOutUnprepareHeader(IntPtr device, IntPtr header, int size);
    [DllImport("winmm")] private static extern int waveOutWrite(IntPtr device, IntPtr header, int size);
    [DllImport("winmm")] private static extern int waveOutReset(IntPtr device);
    [DllImport("winmm")] private static extern int waveOutClose(IntPtr device);
}
