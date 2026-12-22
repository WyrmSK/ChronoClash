using System;

// remix: the run's own sounds are WAV files beside the client ("loading/companions", not in the repository): the client's own loader
// only reads its packages. 16-bit PCM, as samples from -1 to 1.
internal static class RunWave
{
    internal static float[] Read(byte[] file, out int channels, out int rate)
    {
        channels = rate = 0;
        if (file == null || file.Length < 12 || Name(file, 0) != "RIFF" || Name(file, 8) != "WAVE") throw new FormatException("not a WAV file");
        for (int at = 12; at + 8 <= file.Length;)
        {
            string name = Name(file, at);
            int size = BitConverter.ToInt32(file, at + 4), body = at + 8;
            if (size < 0 || size > file.Length - body) throw new FormatException("a WAV file cut short");
            if (name == "fmt ")
            {
                if (size < 16 || BitConverter.ToInt16(file, body) != 1 || BitConverter.ToInt16(file, body + 14) != 16) throw new FormatException("not 16-bit PCM");
                channels = BitConverter.ToInt16(file, body + 2);
                rate = BitConverter.ToInt32(file, body + 4);
            }
            else if (name == "data")
            {
                if (channels < 1 || rate < 1) throw new FormatException("a WAV file with no format");
                var samples = new float[size / 2 / channels * channels];
                for (int i = 0; i < samples.Length; i++) samples[i] = BitConverter.ToInt16(file, body + i * 2) / 32768f;
                return samples;
            }
            at = body + size + (size & 1);
        }
        throw new FormatException("a WAV file with no sound");
    }

    private static string Name(byte[] file, int at) => new string(new[] { (char)file[at], (char)file[at + 1], (char)file[at + 2], (char)file[at + 3] });
}
