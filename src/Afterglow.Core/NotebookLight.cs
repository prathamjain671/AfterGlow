namespace Afterglow;

// Values are the current screen frame, never an independently ticking RGB effect.
public readonly record struct NotebookLight(LightScore Music, double Phase, Lab? Lyric, double Brightness,
    bool Adaptive = true, Lab A = default, Lab B = default, bool Arc = false,
    double BrightA = 1, double BrightB = 1, double AlphaA = 1, double AlphaB = 1)
{
    public uint Channel(int index, int count)
    {
        // Some notebooks expose 11 lights as one unlabeled array. Repeat the same
        // horizontal sweep on the first four channels and the remaining bank.
        int split = count == 11 ? 4 : count;
        double t = index < split ? (index + .5) / split : (index - split + .5) / (count - split);
        double x = .81 - .31 * t;
        Lab color;
        double intensity;
        if (Adaptive)
        {
            var edge = Music.Sample(x);
            var across = Music.Sample(.31 * t);
            double lift = Math.Max(edge.Power, across.Power * .8);
            color = Lab.Pigments(edge.Color, across.Color, .62 * Math.Max(0, across.Power - edge.Power));
            double voice = Music.Word * (.46 + .54 * LightScore.Peak(Music.Voice, x, .21));
            if (voice > 0 && Lyric is { } ink)
            {
                var flash = Music.Colors.Flash(ink);
                color = Lab.Pigments(color, flash, Math.Min(.8, voice * 1.25));
            }
            intensity = .35 + .42 * lift + .11 * Music.Bass + .13 * Music.Beat + .25 * voice;
        }
        else
        {
            double c = Math.Cos(Math.Tau * (x - Phase));
            double u = .5 - .5 * c;
            color = Lab.Mix(A, B, u);
            double light = (BrightA + (BrightB - BrightA) * u) * (1 + (1 - u) * (.11 * Music.Beat + .04 * Music.Air));
            color = color with { L = Math.Clamp(color.L * light, 0, 1) };
            intensity = (Arc ? Orbit.Alpha(c) : 1) * (AlphaA + (AlphaB - AlphaA) * u);
            if (Lyric.HasValue) color = Lab.Mix(color, Lyric.Value, .68 * Music.Word);
        }
        var (r,g,b) = color.Color();
        double k = Math.Clamp(Brightness, 0, 1) * Math.Clamp(intensity, 0, 1);
        // Aura's Color property is COLORREF (0x00BBGGRR), verified against the
        // individual Red, Green and Blue properties on the target notebook.
        uint Scale(byte c) => (uint)Math.Round(c * k);
        return Scale(r) | Scale(g) << 8 | Scale(b) << 16;
    }
}
