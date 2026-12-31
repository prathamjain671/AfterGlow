namespace Afterglow;

public readonly record struct Harmony(Lab Key, Lab Light, Lab Accent, Lab Shade)
{
    // A saturated blue reaches full display output at a much lower OKLab
    // lightness than yellow. A common high lightness turns both into pastels.
    static readonly (double Hue, double L)[] ridge = [
        (0,.64), (29,.615), (55,.72), (85,.82), (110,.90), (142,.80),
        (165,.80), (195,.82), (232,.71), (264,.52), (291,.565), (328,.67), (360,.64)];

    public static Lab Glow(Lab pigment)
    {
        double c = pigment.Chroma;
        if (c < .0001) return new(.68, 0, 0);
        double hue = Math.Atan2(pigment.B, pigment.A) * (180 / Math.PI);
        if (hue < 0) hue += 360;
        int i = 1;
        while (hue > ridge[i].Hue) i++;
        var a = ridge[i-1]; var b = ridge[i];
        double light = a.L + (b.L - a.L) * ((hue - a.Hue) / (b.Hue - a.Hue));
        double amount = Math.Min(1, c / .06);
        double gain = Math.Clamp(c * 1.16 + .045, .13, .29) * amount / c;
        return new(.68 + (light - .68) * amount, pigment.A * gain, pigment.B * gain);
    }
    static Lab Scale(Lab p, double factor) => new(p.L * factor, p.A * factor, p.B * factor);
    public static Harmony From(Pair pair)
    {
        Lab key = Glow(pair.First), accent = Glow(pair.Second);
        Lab light = pair.Highlight.HasValue ? Glow(pair.Highlight.Value) : key;
        // Use depth for contrast on one-color artwork. Even the brightest
        // travelling highlight keeps the original hue.
        return new(key, light, Scale(accent, .82 + .18 * Math.Min(1, key.Distance(accent) * 3)),
            Scale(key, .69));
    }
    public Lab Flash(Lab ink)
    {
        // Recover the source hue after bright text has been gamut-mapped for
        // readability. Respect a manually chosen hue outside this palette.
        if (ink.Chroma < .018) return Light;
        double Match(Lab p) => (ink.A * p.A + ink.B * p.B) / Math.Max(.00001, ink.Chroma * p.Chroma);
        var pigment = Key;
        if (Match(Accent) > Match(pigment)) pigment = Accent;
        if (Match(Light) > Match(pigment)) pigment = Light;
        return Match(pigment) > .94 ? pigment : Glow(ink);
    }
    public Lab At(double t)
    {
        double x = 4 * (t - Math.Floor(t));
        double u = x % 1;
        u = u * u * (3 - 2 * u);
        return (int)x switch { 0 => Lab.Mix(Key, Light, u), 1 => Lab.Mix(Light, Accent, u),
            2 => Lab.Mix(Accent, Shade, u), _ => Lab.Mix(Shade, Key, u) };
    }
    public Lab Text(double t) => At(t) with { L = .90 + .028 * Math.Sin(Math.Tau * t) };
    public Lab Lyric(double choice, bool bright)
    {
        var ink = choice < .42 ? Key : choice < .72 ? Accent : choice < .92 ? Light : Shade;
        // Keep the selected hue. The brighter text values stay on the page,
        // while physical lights use the saturated version of the same pigment.
        double l = choice < .42 ? .725 : choice < .72 ? .775 : choice < .92 ? .82 : .865;
        return ink with { L = Math.Max(ink.L, bright ? .89 : l) };
    }
}
