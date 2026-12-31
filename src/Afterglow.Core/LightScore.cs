namespace Afterglow;

// All positions are measured as a fraction of one lap. The same samples drive
// the four desktop strips, the small preview and the Cinema canvas.
public readonly record struct LightScore(double Lead, double Echo, double Voice, double Word,
    double Bass, double Beat, double Air, double Movement, Harmony Colors)
{
    public static double Wrap(double x) => x - Math.Floor(x);
    public static double Peak(double x, double center, double width)
    {
        double d = (Wrap(x - center + .5) - .5) / width;
        double a = Math.Max(0, 1 - d * d);
        return a * a * a;
    }
    public static LightScore At(Pair palette, double phase, Features sound, Lyrics lyrics, double ms,
        double reaction, int seed, double? focus, bool still)
    {
        double word = 0, voice = 0;
        int n = lyrics.Index(ms);
        if (!still && reaction > 0 && n >= 0)
        {
            var line = lyrics.Lines[n];
            if (ms < line.End && line.Text.Length > 0)
            {
                int i = line.WordIndex(ms);
                if (i >= 0 || line.Words.Length == 0)
                {
                    double age = ms - (i < 0 ? line.Start : line.Words[i].Start);
                    double duration = i < 0 ? 520 : Math.Clamp(line.Words[i].End - line.Words[i].Start, 160, 570);
                    word = reaction * (1 - Math.Exp(-age / 34)) * Math.Exp(-age / (duration * .67));
                    voice = focus ?? Wrap(n * .618033989 + i * .158 + seed * .000001);
                }
            }
        }
        if (still) reaction = 0;
        double p = phase + (seed & 255) / 256d;
        double ripple = Math.Sin(p * Math.Tau + (seed & 7));
        double lead = Wrap(p + .047 * ripple);
        double echo = Wrap((seed % 3 == 0 ? -p : p) + .48 + .12 * Math.Cos(p * Math.Tau));
        return new(lead, echo, voice, word, sound.Bass * reaction, sound.Beat * reaction,
            sound.Detail * reaction, p, Harmony.From(palette));
    }

    public (Lab Color, double Power, double Width) Sample(double x)
    {
        double a = Peak(x, Lead, .225 + Bass * .07);
        double b = Peak(x, Echo, .174 + Air * .07);
        double flare = Peak(x, Voice, .095) * Word;
        double comet = Peak(x, Lead + .052, .056 + Beat * .027);
        double tail = Peak(x, Lead - .18, .135);
        double satellite = Peak(x, -.5 * Math.Sin(Math.Tau * Movement) + .25, .106);
        double power = .075 + (.80 + Bass * .20) * a + (.72 + .22 * Air) * b +
            .24 * tail + .28 * satellite + .34 * comet + 1.45 * flare;
        double width = .12 + .72 * a + .52 * b + .24 * tail + .45 * satellite +
            (1.5 + 2.7 * Beat) * comet + 1.65 * flare + Bass * (.6 * a + .15 * b);
        var tint = Lab.Mix(Colors.Key, Colors.Shade, .7 * tail);
        tint = Lab.Pigments(tint, Colors.Accent, Math.Clamp(b + satellite * .58, 0, 1));
        tint = Lab.Pigments(tint, Colors.Light, Math.Min(.86, .93 * comet + 1.18 * flare));
        return (tint, Math.Min(1, power), width);
    }
}
