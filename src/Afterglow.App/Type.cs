using System.Windows.Media.TextFormatting;
namespace Afterglow;

sealed class Runs(string text, Typeface face, double size, double dpi, Brush ink) : TextSource
{
    sealed class Props(Typeface face, double size, Brush ink) : TextRunProperties
    {
        public override Typeface Typeface => face;
        public override double FontRenderingEmSize => size;
        public override double FontHintingEmSize => size;
        public override TextDecorationCollection TextDecorations => null!;
        public override Brush ForegroundBrush => ink;
        public override Brush BackgroundBrush => null!;
        public override CultureInfo CultureInfo => CultureInfo.CurrentUICulture;
        public override TextEffectCollection TextEffects => null!;
    }
    public TextRunProperties PropsValue = new Props(face, size, ink) { PixelsPerDip = dpi };
    public override TextRun GetTextRun(int i) => i >= text.Length ? new TextEndOfParagraph(1) : new TextCharacters(text, i, text.Length - i, PropsValue);
    public override TextSpan<CultureSpecificCharacterBufferRange> GetPrecedingText(int i) => new(i, new(CultureInfo.CurrentUICulture, new(text, 0, Math.Min(text.Length, i))));
    public override int GetTextEffectCharacterIndexFromTextSourceCharacterIndex(int i) => i;
}
sealed class Paragraph(TextRunProperties props, bool rtl, bool wrap) : TextParagraphProperties
{
    public override FlowDirection FlowDirection => rtl ? FlowDirection.RightToLeft : FlowDirection.LeftToRight;
    public override TextAlignment TextAlignment => TextAlignment.Left;
    public override double LineHeight => 0;
    public override bool FirstLineInParagraph => true;
    public override TextRunProperties DefaultTextRunProperties => props;
    public override TextWrapping TextWrapping => wrap ? TextWrapping.Wrap : TextWrapping.NoWrap;
    public override TextMarkerProperties TextMarkerProperties => null!;
    public override double Indent => 0;
}
sealed class Shape : IDisposable
{
    readonly List<(TextLine line, int index, double y)> lines = [];
    public readonly double Width, Height;
    public Shape(TextFormatter formatter, string text, string font, double size, Brush ink, double width, double dpi)
    {
        var face = new Typeface(new FontFamily(font + ", Segoe UI, Nirmala UI, Segoe UI Emoji"), FontStyles.Normal, FontWeights.SemiBold, FontStretches.Normal);
        var runs = new Runs(text, face, size, dpi, ink) { PixelsPerDip = dpi };
        var p = new Paragraph(runs.PropsValue, text.FirstOrDefault(char.IsLetter) is >= '\u0590' and <= '\u08FF', width > 0);
        for (int i = 0; i < text.Length;)
        {
            var line = formatter.FormatLine(runs, i, width > 0 ? width : 100000, p, null);
            lines.Add((line, i, Height)); Height += line.Height; Width = Math.Max(Width, line.WidthIncludingTrailingWhitespace); i += Math.Max(1, line.Length);
        }
    }
    public void Draw(DrawingContext d, double x, double y) { foreach (var l in lines) l.line.Draw(d, new(x, y + l.y), InvertAxes.None); }
    readonly Dictionary<(int, int), Rect[]> runs = [];
    public Rect[] Bounds(int offset, int length)
    {
        if (runs.TryGetValue((offset, length), out var hit)) return hit;
        var result = new List<Rect>();
        foreach (var (l, i, y) in lines)
        {
            int a = Math.Max(offset, i), b = Math.Min(offset + length, i + l.Length); if (b <= a) continue;
            foreach (var r in l.GetTextBounds(a, b - a)) { var rect = r.Rectangle; rect.Offset(0, y); result.Add(rect); }
        }
        if (runs.Count >= 64) runs.Clear();
        return runs[(offset, length)] = result.ToArray();
    }
    public void Dispose() { foreach (var l in lines) l.line.Dispose(); }
}
sealed class Types : IDisposable
{
    readonly TextFormatter formatter = TextFormatter.Create();
    readonly Dictionary<(string, string, double, Brush, double, double), Shape> cache = [];
    public double Dpi = 1;
    public Shape Get(string text, string font, double size, Brush ink, double width = 0)
    {
        var key = (text, font, Math.Max(1, Math.Round(size, 2)), ink, Math.Round(width, 1), Dpi);
        if (cache.TryGetValue(key, out var v)) return v;
        if (cache.Count > 320) { foreach (var old in cache.Keys.Take(90).ToArray()) { cache[old].Dispose(); cache.Remove(old); } }
        return cache[key] = new(formatter, text, font, key.Item3, ink, key.Item5, Dpi);
    }
    public void Dispose() { foreach (var l in cache.Values) l.Dispose(); cache.Clear(); formatter.Dispose(); }
}
