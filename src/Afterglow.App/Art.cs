global using System.Windows.Media.Imaging;
global using System.Globalization;
namespace Afterglow;

public record Art(BitmapSource Cover, BitmapSource Blur, Pair Palette)
{
    public int Resolution => Math.Min(Cover.PixelWidth, Cover.PixelHeight);
    public byte[] Sample { get; init; } = [];
    public double Brightness(double x, double y)
    {
        if (Sample.Length == 0) return 0;
        int j = 4 * (Math.Clamp((int)(y * 96), 0, 95) * 96 + Math.Clamp((int)(x * 96), 0, 95));
        return (Sample[j] * .0722 + Sample[j+1] * .7152 + Sample[j+2] * .2126) / 255;
    }
    public bool Matches(Art other)
    {
        if (Sample.Length == 0 || Sample.Length != other.Sample.Length) return false;
        double error = 0;
        for (int i = 0; i < Sample.Length; i += 4)
            for (int c = i; c < i + 3; c++) error += Math.Abs(Sample[c] - other.Sample[c]);
        return error / (96 * 96 * 3) < 23;
    }
    public static Art Decode(byte[] bytes)
    {
        using var input = new MemoryStream(bytes);
        var header = BitmapFrame.Create(input, BitmapCreateOptions.DelayCreation, BitmapCacheOption.None);
        int w = header.PixelWidth, h = header.PixelHeight;
        if (w < 1 || h < 1 || w > 16000 || h > 16000 || w > h * 6 || h > w * 6) throw new InvalidDataException();
        using var stream = new MemoryStream(bytes); var bmp = new BitmapImage(); bmp.BeginInit(); bmp.CacheOption = BitmapCacheOption.OnLoad; bmp.StreamSource = stream;
        if (w >= h) bmp.DecodePixelWidth = Math.Min(w, 2560); else bmp.DecodePixelHeight = Math.Min(h, 2560);
        bmp.EndInit(); bmp.Freeze();
        return From(bmp);
    }
    public static Art From(BitmapSource bmp)
    {
        var small = new TransformedBitmap(bmp, new ScaleTransform(96d / bmp.PixelWidth, 96d / bmp.PixelHeight));
        var rgb = new FormatConvertedBitmap(small, PixelFormats.Bgra32, null, 0); byte[] pixels = new byte[96 * 96 * 4]; rgb.CopyPixels(pixels, 384, 0);
        var colors = new Extractor().Analyze(pixels, 96);
        for (int pass = 0; pass < 6; pass++)
        {
            var dest = new byte[pixels.Length];
            for (int i = 0; i < 96 * 96; i++) for (int c = 0; c < 4; c++)
            {
                int sum = 0; for (int j = -5; j <= 5; j++)
                {
                    int index = pass % 2 == 0 ? i / 96 * 96 + Math.Clamp(i % 96 + j, 0, 95) : i % 96 + 96 * Math.Clamp(i / 96 + j, 0, 95);
                    sum += pixels[index * 4 + c];
                }
                dest[i * 4 + c] = (byte)(sum / 11);
            }
            pixels = dest;
        }
        var blur = BitmapSource.Create(96, 96, 96, 96, PixelFormats.Bgra32, null, pixels, 384); blur.Freeze(); return new(bmp, blur, colors) { Sample = pixels };
    }
    public static Art Demo(bool winter = false)
    {
        var v = new DrawingVisual(); using (var d = v.RenderOpen())
        {
            var sky = new LinearGradientBrush { StartPoint = new(.25, 0), EndPoint = new(.66, 1) };
            var colors = winter ? new[] { "#050B30", "#2843CA", "#0FC3F1", "#9AFDD5", "#163684" }
                : new[] { "#1D1345", "#704192", "#F0667A", "#FFB771", "#321A54" };
            double[] stops = [0, .25, .48, .63, 1];
            for (int i = 0; i < colors.Length; i++) sky.GradientStops.Add(new(Paint.C(colors[i]), stops[i]));
            d.DrawRectangle(sky, null, new(0, 0, 1000, 1000));
            var sun = new LinearGradientBrush(Paint.C("#FFF8D2"), Paint.C(winter ? "#AAF1FE" : "#FF986F"), 90);
            d.DrawEllipse(sun, null, new(625, 442), 172, 172);
            var rng = new Random(78);
            for (int i = 0; i < 190; i++) { double r = rng.NextDouble() * 1.6; d.DrawEllipse(Brushes.Lavender, null, new(rng.Next(1000), rng.Next(380)), r, r); }
            for (int j = 0; j < 6; j++)
            {
                var geo = new StreamGeometry(); using (var g = geo.Open())
                {
                    g.BeginFigure(new(0, 1000), true, true);
                    for (int i = 0; i <= 200; i++)
                    {
                        double x = i * 5;
                        g.LineTo(new(x, 510 + j * 65 + 65 * Math.Sin(x * .006 + j * 1.9) + 23 * Math.Sin(x * .015 + j) + 8 * Math.Sin(x * .06 + j * 3) + rng.Next(7)), true, false);
                    }
                    g.LineTo(new(1000, 1000), true, false);
                }
                var mountains = winter ? new[] { "#2590B7", "#215EA1", "#154C70", "#153762", "#102840", "#080D28" }
                    : new[] { "#AA4D74", "#82396A", "#50245B", "#301B4D", "#22163B", "#130F28" };
                d.DrawGeometry(Paint.B(mountains[j]), null, geo);
            }
            for (int i = 0; i < 10; i++) d.DrawEllipse(null, new Pen(Paint.B("#58FFF1B0"), 1.25), new(625, 442), 190 + i * 18, 190 + i * 18);
        }
        var b = new RenderTargetBitmap(1000, 1000, 96, 96, PixelFormats.Pbgra32); b.Render(v); b.Freeze(); return From(b);
    }
}
static class Paint
{
    static readonly Dictionary<string, SolidColorBrush> brushes = [];
    public static Color C(string hex) => (Color)ColorConverter.ConvertFromString(hex);
    public static SolidColorBrush B(string hex)
    {
        if (brushes.TryGetValue(hex, out var x)) return x;
        var b = new SolidColorBrush(C(hex)); b.Freeze(); if (brushes.Count > 512) brushes.Clear(); return brushes[hex] = b;
    }
    public static Color ColorOf(Lab p, double alpha = 1) { var (r, g, b) = p.Color(); return Color.FromArgb((byte)Math.Clamp(255 * alpha, 0, 255), r, g, b); }
    static readonly Dictionary<Color, SolidColorBrush> tints = [];
    public static SolidColorBrush Ink(Lab p)
    {
        var c = ColorOf(p);
        if (tints.TryGetValue(c, out var ink)) return ink;
        if (tints.Count >= 384) tints.Clear();
        ink = new(c); ink.Freeze(); return tints[c] = ink;
    }
}
public record Frame(double Now, double Ms, Lyrics Doc, Pair Palette, double Phase, Features Audio, Art? Art, bool Reduced = false, bool Jump = false, string Key = "", Dictionary<string, string>? Pins = null, bool Demo = false, int Seed = 0, Art? PreviousArt = null, double ArtMix = 1);
public static class Demo
{
    public static Lyrics Song = Parse.Read("""
[00:00.00]<00:00.00>Leave <00:00.49>the <00:00.81>light <00:01.21>on
[00:01.40]<00:01.40>Is <00:01.70>the <00:01.98>moon <00:02.41>out?
[00:02.80]<00:02.80>Meet <00:03.20>me <00:03.70>after <00:04.20>midnight
[00:05.30]<00:05.30>Down <00:05.92>by <00:06.32>the <00:06.65>river
[00:07.60]<00:07.60>We <00:08.00>run <00:08.40>through <00:08.80>rain <00:09.20>and <00:09.60>turn <00:10.00>the <00:10.40>city <00:10.80>into <00:11.20>stars <00:11.60>of <00:12.00>gold
[00:12.40]<00:12.40>Stay <00:12.80>close
[00:14.30]
[00:15.10]<00:15.10>रात <00:15.65>में <00:16.10>रंग
[00:17.80]<00:17.80>Every <00:18.16>little <00:18.46>beat <00:18.80>in <00:19.02>the <00:19.21>heart <00:19.63>of <00:19.91>night<00:21.80>
[00:20.13]<00:20.13>Hold <00:20.50>on<00:21.60>
[00:21.80]One last window
[00:23.90]
""", ".lrc");
    public static Frame At(double ms, Art art, Pair? palette = null) => new(ms, ms, Song, palette ?? art.Palette, ms / 2000 % 1, new(.5, .6, .5, .2, Math.Exp(-(ms % 500) / 150), 120), art, Demo: true);
}
