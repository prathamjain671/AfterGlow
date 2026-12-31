using System.Numerics;
namespace Afterglow;

public record Features(double Level = 0, double Bass = 0, double Body = 0, double Detail = 0, double Beat = 0, double Bpm = 0, double At = 0)
{
    public Features Decay(double now)
    {
        if (now - At < 80) return this;
        double k = Math.Exp(-(now - At - 80) / 240);
        return this with { Level = Level * k, Bass = Bass * k, Body = Body * k, Detail = Detail * k, Beat = Beat * k, Bpm = k < .01 ? 0 : Bpm };
    }
}
public interface IAudioAnalyzer { Features Latest { get; } }
public sealed class Spectrum
{
    readonly int n, hop, rate;
    readonly double[][] ring;
    readonly Complex[] fft, roots;
    readonly double[] window, previous, power, history = new double[148], scratch = new double[148], beats = new double[5];
    readonly double[][] bands = [new double[148], new double[148], new double[148]];
    int cursor, count, hist, hits, frames;
    double prior, older, energy, onset = -5000, tempo;
    public Features Current { get; private set; } = new();
    public bool Onset { get; private set; }
    public Spectrum(int sampleRate)
    {
        rate = sampleRate; n = rate >= 80000 ? 4096 : rate < 32000 ? 1024 : 2048; hop = n / 4;
        ring = [new double[n], new double[n]]; fft = new Complex[n]; roots = new Complex[n / 2]; window = new double[n]; previous = new double[n / 2]; power = new double[n / 2];
        for (int i = 0; i < n; i++) { window[i] = .5 - .5 * Math.Cos(Math.Tau * i / n); if (i < n / 2) roots[i] = Complex.FromPolarCoordinates(1, -Math.Tau * i / n); }
    }
    void Transform(double[] a)
    {
        for (int i = 0, j = 0; i < n; i++)
        {
            fft[j] = a[(cursor + i) & (n - 1)] * window[i];
            int bit = n >> 1; while (bit > 0 && (j & bit) != 0) { j ^= bit; bit >>= 1; }
            j |= bit;
        }
        for (int len = 2; len <= n; len *= 2) for (int i = 0; i < n; i += len) for (int j = 0; j < len / 2; j++)
        {
            var x = fft[i + j]; var y = fft[i + j + len / 2] * roots[j * n / len]; fft[i + j] = x + y; fft[i + j + len / 2] = x - y;
        }
        for (int i = 1; i < power.Length; i++) power[i] += (fft[i].Real * fft[i].Real + fft[i].Imaginary * fft[i].Imaginary) / (n * n);
    }
    double Percentile(double[] values, int index) { values.CopyTo(scratch, 0); Array.Sort(scratch); return scratch[index]; }
    public bool Push(float left, float right)
    {
        if (!float.IsFinite(left + right)) left = right = 0;
        ring[0][cursor] = left; ring[1][cursor] = right; cursor = (cursor + 1) & (n - 1);
        energy += .5 * (left * left + right * right); frames++;
        if (++count < hop) return false;
        count = 0; double rms = Math.Sqrt(energy / hop); energy = 0;
        Array.Clear(power); Transform(ring[0]); Transform(ring[1]);
        Span<double> sums = stackalloc double[3]; sums.Clear(); double flux = 0;
        for (int i = 1; i < power.Length; i++)
        {
            double hz = (double)i * rate / n; if (hz < 35 || hz > 10000) continue;
            sums[hz < 150 ? 0 : hz < 2000 ? 1 : 2] += power[i];
            double log = Math.Log(1 + 5000 * power[i]); flux += Math.Max(0, log - previous[i]); previous[i] = log;
        }
        double median = Percentile(history, 74);
        for (int i = 0; i < 148; i++) scratch[i] = Math.Abs(history[i] - median);
        Array.Sort(scratch); double threshold = median + 1.5 * scratch[74] + .01;
        double now = frames * 1000d / rate, dt = hop * 1000d / rate;
        Onset = prior > threshold && prior > older && prior >= flux && now - onset >= 175;
        if (Onset)
        {
            double span = now - onset;
            if (span is >= 280 and <= 1000)
            {
                beats[hits++ % 5] = span;
                if (hits >= 4)
                {
                    var sample = beats.Take(Math.Min(hits, 5)).Order().ToArray(); double mid = sample[sample.Length / 2];
                    tempo = sample.Count(x => Math.Abs(x - mid) < mid * .08) >= 4 ? 60000 / mid : 0;
                }
            }
            else if (span > 1000) { hits = 0; tempo = 0; }
            onset = now;
        }
        if (now - onset > 2200) tempo = 0;
        older = prior; prior = flux; history[hist] = flux;
        double Smooth(double a, double b) => a + (b - a) * (1 - Math.Exp(-dt / (b > a ? 26 : 280)));
        for (int i = 0; i < 3; i++)
        {
            double value = bands[i][hist] = Math.Sqrt(sums[i]);
            sums[i] = value < .00025 ? 0 : Math.Min(1, value / Math.Max(.012, Percentile(bands[i], 136)));
        }
        hist = (hist + 1) % 148; var f = Current;
        Current = new(Smooth(f.Level, Math.Min(1, rms * 5)), Smooth(f.Bass, sums[0]), Smooth(f.Body, sums[1]), Smooth(f.Detail, sums[2]), Math.Exp(-(now - onset) / 135), tempo, now);
        return true;
    }
}
