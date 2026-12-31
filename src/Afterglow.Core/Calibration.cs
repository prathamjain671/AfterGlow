using System.Text;
namespace Afterglow;

public static class Calibration
{
    public const int Rate = 48000;
    public static int[] Times => [.. Enumerable.Range(0, 12).Select(i => 250 + (int)Math.Round(i * 60000d / 90)), .. Enumerable.Range(0, 16).Select(i => 10000 + i * 500), .. Enumerable.Range(0, 20).Select(i => 20000 + i * 400)];
    public static float[] Audio()
    {
        var samples = new float[Rate * 29];
        foreach (int ms in Times)
        {
            int start = ms * 48;
            for (int i = 0; i < Rate / 6; i++)
            {
                double t = i / (double)Rate;
                samples[start + i] = (float)(.26 * Math.Sin(2 * Math.PI * 92 * t) * Math.Exp(-t * 28) + .25 * Math.Cos(2 * Math.PI * 1750 * t) * Math.Exp(-t * 320));
            }
            if (ms >= 10000 && ms < 18000) for (int i = 0; i < 500; i++) samples[start + 12000 + i] = (float)(.001 * Math.Cos(2 * Math.PI * 4000 * i / Rate) * Math.Exp(-i / 50d));
        }
        return samples;
    }
    public static void Write(string folder)
    {
        Directory.CreateDirectory(folder); var samples = Audio(); var times = Times;
        using var w = new BinaryWriter(File.Create(Path.Combine(folder, "calibration.wav")));
        w.Write("RIFF"u8); w.Write(36 + samples.Length * 2); w.Write("WAVEfmt "u8); w.Write(16); w.Write((short)1); w.Write((short)1); w.Write(Rate); w.Write(Rate * 2); w.Write((short)2); w.Write((short)16); w.Write("data"u8); w.Write(samples.Length * 2);
        foreach (float value in samples) w.Write((short)(value * 32767));
        File.WriteAllLines(Path.Combine(folder, "calibration.lrc"), times.Select((t, i) => $"[00:{t / 1000:00}.{t % 1000:000}]Pulse {i + 1}"));
        File.WriteAllLines(Path.Combine(folder, "ground-truth.csv"), new[] { "sample,ms,tempo" }.Concat(times.Select(t => $"{t * 48},{t},{(t < 10000 ? 90 : t < 20000 ? 120 : 150)}")));
    }
}
