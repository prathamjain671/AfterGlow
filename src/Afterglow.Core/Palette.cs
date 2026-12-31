namespace Afterglow;

public readonly record struct Lab(double L, double A, double B)
{
    public static Lab Polar(double light, double chroma, double radians) => new(light, chroma * Math.Cos(radians), chroma * Math.Sin(radians));
    public double Chroma => Math.Sqrt(A * A + B * B);
    public double Distance(Lab x) => Math.Sqrt((L - x.L) * (L - x.L) + (A - x.A) * (A - x.A) + (B - x.B) * (B - x.B));
    public static Lab Mix(Lab x, Lab y, double f) => new(x.L + (y.L - x.L) * f, x.A + (y.A - x.A) * f, x.B + (y.B - x.B) * f);
    // Soften the transition between opposed pigments without losing all the
    // chroma in the overlap. Keep the blend continuous at either endpoint.
    public static Lab Pigments(Lab a, Lab b, double u)
    {
        if (u <= 0) return a;
        if (u >= 1) return b;
        if (a.A * b.A + a.B * b.B >= 0) return Mix(a,b,u);
        double t = u * u * (3 - 2 * u);
        var p = Mix(a,b,t);
        double c = a.Chroma + (b.Chroma - a.Chroma) * t;
        double gain = Math.Clamp(.84 * c / Math.Max(.001,p.Chroma), 1, 2.2);
        return new(p.L, p.A * gain, p.B * gain);
    }
    public static Lab Hex(string s) => int.TryParse(s.TrimStart('#'), System.Globalization.NumberStyles.HexNumber, null, out int v) ? Rgb((byte)(v >> 16), (byte)(v >> 8), (byte)v) : Rgb(255, 255, 255);
    public static Lab Rgb(byte red, byte green, byte blue)
    {
        static double Linear(double x) => x <= .04045 ? x / 12.92 : Math.Pow((x + .055) / 1.055, 2.4);
        double r = Linear(red / 255d), g = Linear(green / 255d), b = Linear(blue / 255d);
        double l = Math.Cbrt(.4122214708 * r + .5363325363 * g + .0514459929 * b), m = Math.Cbrt(.2119034982 * r + .6806995451 * g + .1073969566 * b), s = Math.Cbrt(.0883024619 * r + .2817188376 * g + .6299787005 * b);
        return new(.2104542553 * l + .793617785 * m - .0040720468 * s, 1.9779984951 * l - 2.428592205 * m + .4505937099 * s, .0259040371 * l + .7827717662 * m - .808675766 * s);
    }
    public (byte r, byte g, byte b) Color()
    {
        static double Cube(double x) => x * x * x;
        static byte ToByte(double x) => (byte)Math.Clamp(Math.Round(255 * (x <= .0031308 ? 12.92 * x : 1.055 * Math.Pow(x, 1 / 2.4) - .055)), 0, 255);
        for (double k = 1; ; k *= .91)
        {
            double a = A * k, b = B * k, l = Cube(L + .3963377774 * a + .2158037573 * b), m = Cube(L - .1055613458 * a - .0638541728 * b), s = Cube(L - .0894841775 * a - 1.291485548 * b);
            double r = 4.0767416621 * l - 3.3077115913 * m + .2309699292 * s, g = -1.2684380046 * l + 2.6097574011 * m - .3413193965 * s, z = -.0041960863 * l - .7034186147 * m + 1.707614701 * s;
            if (k < .002 || Math.Min(r, Math.Min(g, z)) >= -.00001 && Math.Max(r, Math.Max(g, z)) <= 1.00001) return (ToByte(r), ToByte(g), ToByte(z));
        }
    }
    public string HexCode() { var c = Color(); return $"#{c.r:X2}{c.g:X2}{c.b:X2}"; }
}
public record Pair(Lab First, Lab Second, Lab? Highlight = null)
{
    public static Pair Default = new(Lab.Hex("67D7EF"), Lab.Hex("9575FF"));
    public Pair Near(Pair old) => old.First.Distance(First) + old.Second.Distance(Second) <= old.First.Distance(Second) + old.Second.Distance(First) ? this : new(Second, First, Highlight);
    public Pair Blend(Pair b, double f)
    {
        if (f <= 0) return this;
        if (f >= 1) return b;
        return new(Lab.Mix(First, b.First, f), Lab.Mix(Second, b.Second, f),
            Lab.Mix(Highlight ?? First, b.Highlight ?? b.First, f));
    }

    // Run once per track. Re-reading a thumbnail or seeking must not roll new colors.
    public Pair ForTrack(int seed)
    {
        var rng = new Random(seed);
        double roll = rng.NextDouble();
        if (First.Chroma < .032 && Second.Chroma < .032)
        {
            // With no pigment, use the tonal balance of the photo and a track-specific
            // hue. Dark prints get deeper tones, high-key prints get lighter tints.
            double h = Math.Tau * rng.NextDouble() + First.L * 2;
            double c = .158 - .055 * First.L;
            var tone = Lab.Polar(.6 + .15 * First.L, c, h);
            var echo = roll < .36 ? tone : Lab.Polar(.68, c * .88,
                h + (roll < .68 ? 1 : -1) * (.74 + 1.36 * rng.NextDouble()));
            return new(tone, echo);
        }
        if (First == Second)
        {
            // Muted and sepia photographs benefit from a contrasting reflection.
            // A saturated single pigment always keeps the full stage to itself.
            if (First.Chroma < .105 && roll > .25)
            {
                double turn = (rng.Next(2) == 0 ? -1 : 1) * (1.15 + 1.76 * rng.NextDouble());
                var echo = Lab.Polar(.66, .135, Math.Atan2(First.B, First.A) + turn);
                return roll < .64 ? new(First, echo) : new(echo, First);
            }
            return this;
        }
        if (Highlight is { } third)
        {
            if (roll < .33) return new(First, third, Second);
            if (roll < .56) return new(Second, First, third);
            if (roll < .72) return new(First, Second);
        }
        else if (roll < .3) return new(Second, First);
        return this;
    }
}
// Keep just the last few lead hues in memory. Repeated art notifications
// within a track see the same history and the same seeded candidates.
public sealed class PaletteHistory
{
    readonly Queue<Lab> previous = new();
    Lab? current;
    int seed;
    public void Begin(int playSeed)
    {
        if (current is { } ink)
        {
            if (previous.Count == 3) previous.Dequeue();
            previous.Enqueue(ink);
        }
        current = null;
        seed = playSeed;
    }
    public Pair Choose(Pair source)
    {
        Pair best = source.ForTrack(seed);
        if (previous.Count > 0 && (source.First != source.Second || source.First.Chroma < .105))
        {
            double Separation(Lab ink)
            {
                double worst = 1;
                foreach (Lab prior in previous)
                    worst = Math.Min(worst, 1 - (ink.A * prior.A + ink.B * prior.B) /
                        Math.Max(.00001, ink.Chroma * prior.Chroma));
                return worst;
            }
            double bestScore = Separation(best.First);
            for (int i = 1; i <= 12 && bestScore < .56; i++)
            {
                var alt = source.ForTrack(unchecked(seed + i * 104729));
                double score = Separation(alt.First);
                if (score > bestScore) { best = alt; bestScore = score; }
            }
        }
        current = best.First;
        return best;
    }
}

public interface IPaletteExtractor { Pair Analyze(byte[] bgra, int width); }
public sealed class Extractor : IPaletteExtractor
{
    public Pair Analyze(byte[] bgra, int width)
    {
        var pts = new List<(Lab p, double w)>(); int h = bgra.Length / (4 * width);
        for (int i = 0; i < bgra.Length / 4; i++)
        {
            if (bgra[i * 4 + 3] < 100) continue;
            var p = Lab.Rgb(bgra[i * 4 + 2], bgra[i * 4 + 1], bgra[i * 4]);
            pts.Add((p, (i % width < 3 || i % width >= width - 3 || i / width < 3 || i / width >= h - 3 ? .25 : 1) * (p.L is < .14 or > .96 ? .04 : 1)));
        }
        if (pts.Count == 0) return Pair.Default;
        var c = new List<Lab> { pts.MaxBy(x => x.p.Chroma).p };
        while (c.Count < 6) c.Add(pts.MaxBy(x => c.Min(y => y.Distance(x.p))).p);
        var w = new double[6];
        for (int step = 0; step < 9; step++)
        {
            Array.Clear(w); var next = new Lab[6];
            foreach (var item in pts)
            {
                int j = 0; double best = 10;
                for (int i = 0; i < 6; i++) { double d = item.p.Distance(c[i]); if (d < best) { best = d; j = i; } }
                w[j] += item.w; next[j] = Lab.Mix(next[j], item.p, item.w / w[j]);
            }
            for (int i = 0; i < 6; i++) if (w[i] > 0) c[i] = next[i];
        }
        // Rank pigments, not differences in exposure. Keep bold lettering against
        // dark photos, but ignore tiny JPEG specks and low-chroma skin/shadows when
        // a strong ink dominates. Sum the support of neighbouring tones.
        double total = w.Sum();
        static double Similarity(Lab a, Lab b) => (a.A * b.A + a.B * b.B) / Math.Max(1e-8, a.Chroma * b.Chroma);
        var candidates = Enumerable.Range(0, c.Count)
            .Where(i => w[i] >= .0018 * pts.Count && c[i].Chroma >= .032).ToArray();
        if (candidates.Length == 0)
        {
            var grey = new Lab(pts.Average(p => p.p.L), 0, 0);
            return new(grey, grey);
        }
        double Score(int i)
        {
            double area = candidates.Where(j => Similarity(c[i], c[j]) > .90).Sum(j => w[j]);
            return Math.Pow((area + w[i]) / total, .38) * Math.Pow(c[i].Chroma, 1.55);
        }
        var order = candidates.OrderByDescending(Score).ToArray();
        Lab a = c[order[0]];
        var inks = new List<Lab> { a };
        foreach (int i in order.Skip(1))
        {
            if (Score(i) < Score(order[0]) * .19 || w[i] < total * .012 ||
                c[i].Chroma < Math.Max(.043, a.Chroma * .43) ||
                inks.Any(p => Similarity(p, c[i]) > .78)) continue;
            inks.Add(c[i]);
            if (inks.Count == 3) break;
        }
        return new(a, inks.Count > 1 ? inks[1] : a, inks.Count == 3 ? inks[2] : null);
    }
}
public class Orbit
{
    double speed;
    public double Phase { get; private set; }
    public void Tick(double dt, Features f, string mode, double factor, int beats, bool reverse, bool reduced, double reaction, double pace = 0)
    {
        if (reduced || mode is "Still" or "Off") return;
        double target = mode switch { "Reel pace" => .5, "Idle" => .02, _ => 1d / 14 };
        if (mode == "Music")
        {
            double energy = .35 * f.Level + .4 * f.Body + .25 * f.Detail;
            double drive = pace > 0 ? Math.Clamp((pace - 1) / 4.5, 0, 1) : energy;
            if (pace > 0 && energy > .025) drive = .68 * drive + .32 * energy;
            // Keep motion legible across tempo detection dropouts and half-time beats.
            double bpm = f.Bpm > 0 ? f.Bpm * .72 + (60 + 112 * drive) * .28 : 54 + 104 * drive;
            target = Math.Clamp(bpm / (60 * beats * 3) * (1 + reaction * (.35 * energy + .18 * f.Beat)), .045, .46);
        }
        speed = mode == "Reel pace" ? target : speed + (target - speed) * (1 - Math.Exp(-dt / .8));
        Phase = (Phase + dt * speed * factor * (reverse ? -1 : 1)) % 1;
    }
    public static double Alpha(double c) { double v = Math.Clamp((c + .55) / 1.25, 0, 1); return v * v * (3 - 2 * v); }
}
