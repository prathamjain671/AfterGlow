namespace Afterglow;

interface IScene { void Draw(DrawingContext d, double w, double h, Frame f, Look v, Output o, bool desktop, double unit, string style); }
sealed partial class Scenes(Types types) : IScene
{
    public static readonly string[] Names = ["Star Chart", "Conversation", "Icon Lens", "Lens", "Emblem", "Terminal", "Glyph Terminal", "Stem", "Weave", "Drift Wall"];
    DrawingContext d = null!; Frame f = null!; Look v = null!;
    Brush accent = null!, ink = null!, other = null!;
    double w, h, cx, cy, em, unit; string font = "", style = ""; bool desktop;
    public Rect Focus;
    public SolidColorBrush? VocalInk;
    public readonly List<Rect> Bounds = [];
    double Step(double start, double end, double duration = 170) => f.Reduced ? 1 : Time.Ease((f.Ms - start) / Math.Clamp(.84 * (end - start), 60, duration));
    public void Draw(DrawingContext dc, double width, double height, Frame frame, Look look, Output o, bool desk, double scale, string name)
    {
        Bounds.Clear(); Focus = Rect.Empty; VocalInk = null; d = dc; f = frame; v = look; w = width; h = height; desktop = desk && (!look.Roam || look.Quiet); unit = scale; cx = w * .5; cy = desk ? h * .5 : h * (o.Clock ? .54 : .50);
        style = name; font = v.Font; em = Math.Min(h * (desktop ? .09 : .036), w * .063) * v.Scale * o.Scale;
        if (w < 10 || h < 10 || !v.Lyrics || !o.Words) return;
        var show = f.Doc.Presentation(f.Ms, f.Reduced);
        if (show.Index < 0) return;
        var lines = f.Doc.Lines;
        var active = f.Doc.Active(f.Ms).Where(i => Lyrics.Entry(lines[i]) <= f.Ms).Take(3).Reverse().ToArray();
        int n = active.Length == 0 ? show.Index : active[0];
        var line = lines[n];
        int prior = f.Doc.Previous(n);
        double start = Lyrics.Entry(line);
        bool continuous = prior >= 0 && start - lines[prior].End <= 1120;
        double entry = Step(start, line.End, 355);
        bool contrast = v.Contrast || SystemParameters.HighContrast;
        seed = Seed(f.Key + style) ^ f.Seed;
        harmony = Harmony.From(f.Palette);
        autoInk = v.AutoAccent && !contrast;
        artBehind = !desk && o.Background == "Cover" ? f.Art : null;
        accent = autoInk ? Tint(n, 0, cx, cy) : Paint.B(v.Accent);
        ink = autoInk ? Tint(n, 29, cx, cy) : Paint.B(v.Base);
        other = autoInk ? Tint(n, 17) : Paint.B(v.Secondary);
        if (contrast) { accent = Brushes.Gold; ink = other = Brushes.White; d.DrawRoundedRectangle(Brushes.Black, null, new(w * .02, h * .02, w * .96, h * .96), em, em); }
        if (v.Quiet) { Center(line.Text, cx, cy - em * .6, em, ink, w * .85); if (n + 1 < lines.Length) Center(lines[n + 1].Text, cx, cy + em, em * .75, other, w * .8); return; }
        double alpha = show.Opacity * (continuous ? 1 : .18 + .82 * entry);
        if (alpha < 1) d.PushOpacity(alpha);
        double Drift(int axis) => f.Reduced ? 0 : (Noise(n, axis) - .5) * entry + (Noise(prior, axis) - .5) * (1 - entry);
        dx = Drift(5); dy = Drift(6);
        keepTop = !desk && o.Clock ? .245 : .055;
        VocalInk = accent as SolidColorBrush;
        if (style == "Conversation") Chat(active.Length == 0 ? n : active[^1]);
        else if (style is "Terminal" or "Glyph Terminal" or "Drift Wall") Rows(n);
        else
        {
            int i = line.Words.Length > 0 ? Math.Max(0, Array.FindLastIndex(line.Words, a => a.Start <= f.Ms)) : 0;
            if (style is "Star Chart" or "Stem" or "Weave")
            {
                int page = i / 12 * 12;
                double mix = page == 0 ? entry : Step(line.Words[page].Start, line.Words[page].End, 230);
                if (mix < 1 && (page > 0 || continuous))
                {
                    int before = page > 0 ? n : prior;
                    d.PushOpacity(1 - mix);
                    Graph(before, page > 0 ? page - 1 : Math.Max(0, lines[before].Words.Length - 1)); d.Pop();
                    d.PushOpacity(.12 + .88 * mix);
                    Graph(n, i); d.Pop();
                }
                else Graph(n, i);
            }
            else Lens(n, i);
        }
        for (int j = 1; j < active.Length; j++) Center(lines[active[j]].Text, cx, h * .84 + em * (j - 1), em * .7, other, w * .8);
        Flourish(n, line);
        if (alpha < 1) d.Pop();
    }
    int seed;
    Harmony harmony;
    bool autoInk;
    double dx, dy, keepTop;
    // A new salt for each play, shared by every display. Sampling by cue instead of
    // by frame keeps random choices stable during a seek, pause or resize.
    double Noise(int cue, int channel)
    {
        uint x = unchecked((uint)seed + (uint)cue * 0x9E3779B9u + (uint)channel * 0x85EBCA6Bu);
        x ^= x >> 16; x *= 0x7feb352d; x ^= x >> 15; x *= 0x846ca68b; x ^= x >> 16;
        return x / 4294967296d;
    }
    Art? artBehind;
    bool Bright(double x, double y)
    {
        if (artBehind == null || x < 0) return false;
        double aspect = artBehind.Cover.PixelWidth / (double)artBehind.Cover.PixelHeight;
        double width = v.Fit ? Math.Min(w, h * aspect) * .91 : Math.Max(w, h * aspect) * 1.035;
        if (v.Fit && unit == 1) width = Math.Min(width, Math.Max(width * .57, artBehind.Cover.PixelWidth * 1.52 / types.Dpi));
        double u = .5 + (x - w * .5) / width, t = .5 + (y - h * .5) * aspect / width;
        return Math.Max(artBehind.Brightness(u, t), Math.Max(artBehind.Brightness(u-.075,t), artBehind.Brightness(u+.075,t))) > .48;
    }
    Brush Tint(int cue, int channel = 0, double x = -1, double y = -1) =>
        Paint.Ink(harmony.Lyric(Noise(cue, channel), Bright(x, y)));
    Rect Center(string text, double x, double y, double size, Brush brush, double max, bool shadow = true)
    {
        // Shape moving graph labels once at the maximum font size. Scale the drawing
        // as each word settles, leaving the text cache available for the next line.
        double shaped = style is "Star Chart" or "Weave" or "Stem" ? em * 1.95 : size;
        var s = types.Get(text, font, shaped, brush);
        double k = Math.Min(size / Math.Max(.001, shaped), max / Math.Max(1, s.Width));
        var rect = new Rect(x - s.Width * k / 2, y - s.Height * k / 2, s.Width * k, s.Height * k);
        d.PushTransform(new TranslateTransform(rect.X, rect.Y)); d.PushTransform(new ScaleTransform(k, k));
        if (shadow) types.Get(text, font, shaped, Paint.B("#9C05050B")).Draw(d, 0, shaped * .045);
        s.Draw(d, 0, 0); d.Pop(); d.Pop(); Bounds.Add(rect); return rect;
    }
    static int Seed(string text) { int hash = 17; foreach (char c in text) hash = unchecked(hash * 31 + c); return hash & 0x7fffffff; }
    readonly Point[][] layouts = [new Point[12], new Point[12]];
    readonly (int seed, int n, int page, int count, double w, double h, double top)[] layoutKeys =
        new (int, int, int, int, double, double, double)[2];
    Point[] Scatter(int n, int page, int count)
    {
        int slot = (n + page / 12) & 1;
        var key = (seed, n, page, count, w, h, keepTop);
        var pts = layouts[slot];
        if (key == layoutKeys[slot]) return pts;
        layoutKeys[slot] = key;
        bool stem = style == "Stem", web = style == "Weave";
        double top = keepTop + .055, bottom = .845;
        var rng = new Random(unchecked(seed ^ n * 7247 ^ page * 5911));
        for (int j = 0; j < count; j++)
        {
            double best = double.NegativeInfinity;
            for (int sample = 0; sample < 84; sample++)
            {
                var p = new Point(w * (.135 + .73 * rng.NextDouble()), h * (top + (bottom - top) * rng.NextDouble()));
                double nearest = 5;
                for (int i = 0; i < j; i++)
                {
                    double x = Math.Abs(p.X - pts[i].X) / (.212 * w);
                    double y = Math.Abs(p.Y - pts[i].Y) / (.15 * h);
                    nearest = Math.Min(nearest, Math.Max(x, y));
                }
                double score = Math.Min(1.45, nearest) + rng.NextDouble() * .26;
                if (j > 0)
                {
                    double distance = (p - pts[j - 1]).Length / Math.Min(w, h);
                    score -= Math.Abs(distance - (stem ? .32 : web ? .52 : .63)) * .38;
                }
                if (score > best) { best = score; pts[j] = p; }
            }
        }
        return pts;
    }
    void Graph(int n, int index)
    {
        var line = f.Doc.Lines[n];
        var a = line.Words.Length > 0 ? line.Words : [new Word(line.Text, 0, line.Start, line.End)];
        int start = index / 12 * 12, count = Math.Min(12, a.Length - start), head = index - start;
        double factor = Step(a[index].Start, a[index].End, 220);
        bool web = style == "Weave", stem = style == "Stem";
        var points = Scatter(n, start, count);
        var hue = autoInk ? Tint(n, start + 12) : accent;
        double stroke = Math.Max(.65, unit * (stem ? 1.85 : 1.1));
        var pen = new Pen(hue, stroke) { StartLineCap = PenLineCap.Round, EndLineCap = PenLineCap.Round };
        double size = Math.Min(em, h * .046);
        for (int j = 1; j <= head; j++)
        {
            Point p = points[j - 1], q = points[j];
            double u = j == head ? factor : 1;
            var end = p + (q - p) * u;
            d.PushOpacity((j == head ? .56 : .31) * (web ? .72 : 1));
            if (stem)
            {
                var branch = new StreamGeometry();
                var mid = p + (q - p) * .5;
                var normal = new Vector(p.Y - q.Y, q.X - p.X);
                var control = mid + normal * (.46 * (Noise(n, 30 + start + j) - .5));
                end = p + (control - p) * (2 * u * (1 - u)) + (q - p) * (u * u);
                using (var g = branch.Open())
                {
                    g.BeginFigure(p, false, false);
                    g.QuadraticBezierTo(p + (control - p) * u, end, true, true);
                }
                d.DrawGeometry(null, pen, branch);
            }
            else d.DrawLine(pen, p, end);
            if (web && j >= 2)
            {
                var root = points[(int)(Noise(n, 74 + start + j) * (j - 1))];
                d.DrawLine(pen, root, root + (q - root) * u);
            }
            d.Pop();
            if (j == head && u < 1) d.DrawEllipse(hue, null, end, size * .112, size * .112);
        }
        for (int j = 0; j <= head; j++)
        {
            Point p = points[j]; int age = head - j;
            double k = age switch { 0 => .75 + .25 * factor, 1 => 1 - .46 * factor, 2 => .54 - .19 * factor, _ => .35 };
            double opacity = age switch { 0 => .5 + .5 * factor, 1 => 1 - .18 * factor, 2 => .82 - .22 * factor, _ => .60 };
            double limit = Math.Min(Math.Min(p.X, w - p.X) * 1.73, w * (count == 1 ? .82 : .29));
            for (int i = 0; i < count; i++)
                if (i != j && Math.Abs(points[i].Y - p.Y) < h * .137)
                    limit = Math.Min(limit, Math.Max(w * .105, Math.Abs(points[i].X - p.X) * .91));
            if (count == 1)
            {
                p.X = w * (.42 + .16 * Noise(n, 21));
                limit = .74 * w;
            }
            d.PushOpacity(opacity);
            if (stem || web)
            {
                double r = size * (.12 + .13 * k);
                if (age == 0) d.DrawEllipse(null, pen, p, r * (1 + factor), r * (1 + factor));
                d.DrawEllipse(hue, null, p, r, r);
            }
            else Glint(p, size * (.12 + .25 * k), age == 0 ? factor : -1);
            Brush wordInk = autoInk ? Tint(n, start + j + 1, p.X, p.Y + size) : accent;
            var rText = Center(a[start + j].Text.Trim(), p.X, p.Y + size * (.26 + k * 1.24),
                size * (count == 1 ? 1.48 : 1.95) * k, age == 0 || autoInk ? wordInk : ink, limit);
            if (age == 0) { Focus = rText; VocalInk = wordInk as SolidColorBrush; }
            d.Pop();
        }
    }
    void Glint(Point p, double r, double amount)
    {
        if (amount >= 0)
        {
            var glow = new RadialGradientBrush(((SolidColorBrush)accent).Color, Colors.Transparent);
            d.PushOpacity(.35); d.DrawEllipse(glow, null, p, r * 2.8, r * 2.8); d.Pop();
            d.PushOpacity(.65); d.DrawEllipse(null, new Pen(accent, Math.Max(.6, unit)), p, r * (1.15 + amount * .45), r * (1.15 + amount * .45)); d.Pop();
        }
        d.PushTransform(new TranslateTransform(p.X, p.Y)); d.PushTransform(new ScaleTransform(r, r)); d.DrawGeometry(accent, null, star); d.Pop(); d.Pop();
    }
    static readonly Geometry star = Geometry.Parse("M0,-1.2 Q0.18,-0.23 1,0 Q0.18,0.23 0,1.2 Q-0.18,0.23 -1,0 Q-0.18,-0.23 0,-1.2Z");
    void Lens(int n, int index)
    {
        var lines = f.Doc.Lines;
        Word? Get(int j)
        {
            int l = n; int z = index + j;
            while (z < 0 && l > 0)
            {
                int prev = f.Doc.Previous(l);
                if (prev < 0 || Lyrics.Entry(lines[l]) - lines[prev].End > 1120) return null;
                l = prev; z += Math.Max(1, lines[l].Words.Length);
            }
            while (l < lines.Length && z >= Math.Max(1, lines[l].Words.Length))
            {
                z -= Math.Max(1, lines[l].Words.Length);
                int prev = l++;
                while (l < lines.Length && lines[l].Text.Length == 0) l++;
                if (l < lines.Length && Lyrics.Entry(lines[l]) - lines[prev].End > 1120) return null;
            }
            if (z < 0 || l >= lines.Length || lines[l].Text.Length == 0) return null;
            var a = lines[l]; return a.Words.Length == 0 ? new(a.Text, 0, a.Start, a.End) : a.Words[z];
        }
        var focal = Get(0)!;
        bool emblem = style == "Emblem"; double p = Get(-1) == null ? 1 : Step(focal.Start, focal.End);
        double center = Math.Min(h * (desktop ? .205 : .141), em * 4.1) * (emblem ? .72 : 1);
        double swing = f.Reduced ? 0 : Noise(focal.Start, 101) * p + Noise(Get(-1)?.Start ?? focal.Start, 101) * (1 - p) - .5;
        double pivot = w * (.5 + .27 * dx + .105 * swing);
        double mid = h * ((keepTop + .94) * .5 + .19 * dy);
        for (int j = -2; j <= 1; j++)
        {
            var token = Get(j); if (token == null) continue;
            double r = j + 1 - p, dist = Math.Abs(r); if (dist >= 1.5) continue;
            double angle = Math.Clamp(r, -1.5, 1.5) * .78;
            double y = mid + (emblem ? r * 1.3 : 1.5 * Math.Sin(angle)) * center;
            double k = 1 / (1 + .58 * r * r);
            string word = token.Text.Trim(); bool tile = style != "Lens" && v.Tiles && Match.Normalize(word) is "midnight" or "gold" or "stay" or "heart" or "you" or "red";
            Geometry? icon = style != "Lens" && v.Symbols ? Symbol(word) : null;
            Brush color = tile ? (autoInk ? Paint.Ink(harmony.Text(Noise(token.Start, 84))) : Brushes.White) :
                autoInk ? Tint(token.Start, 117, pivot, y) : accent;
            var text = types.Get(word, font, center, color);
            double extra = icon == null ? 0 : center * .87;
            double wrap = 0;
            if (text.Width > w * 1.72 && word.Length > 8)
            {
                wrap = Math.Max(center * 3.5, Math.Min(text.Width * .56, center * 15));
                text = types.Get(word, font, center, color, wrap);
            }
            k *= Math.Min(1, Math.Min(center * 1.3 / Math.Max(1, text.Height), w * .78 / (text.Width + extra + center * .12)));
            double sy = k * (emblem ? 1 : Math.Max(.55, Math.Cos(angle)));
            double margin = Math.Min(w * .5, (text.Width + extra + center * .32) * k * .5 + w * .04);
            double x = Math.Clamp(pivot + r * w * (.13 * dx + .09 * swing), margin, w - margin);
            d.PushOpacity(Math.Clamp((1.5 - dist) * 2, 0, 1) * (1 - .48 * Math.Min(1, dist)));
            d.PushTransform(new TranslateTransform(x, y));
            d.PushTransform(new MatrixTransform(k, 0, emblem ? 0 : -.17 * r * sy, sy, 0, 0));
            double left = -(text.Width + extra) / 2;
            if (icon != null) Glyph(icon, left, -center * .34, center * .68, other);
            left += extra;
            if (tile) d.DrawRoundedRectangle(autoInk ? Paint.Ink(harmony.At(Noise(n, 14)) with { L = .43 }) : Paint.B("#B42D36"), null, new(left - center * .09, -text.Height * .49, text.Width + center * .18, text.Height * 1.02), center * .16, center * .16);
            else types.Get(word, font, center, Paint.B("#980B0718"), wrap).Draw(d, left, -text.Height / 2 + center * .04);
            text.Draw(d, left, -text.Height / 2);
            var box = new Rect(x + left * k, y - text.Height * sy / 2, text.Width * k, text.Height * sy); Bounds.Add(box);
            if (j == 0) { Focus = box; VocalInk = color as SolidColorBrush; }
            d.Pop(); d.Pop(); d.Pop();
        }
    }
    void Rows(int n)
    {
        bool wall = style == "Drift Wall", glyph = style == "Glyph Terminal"; if (!wall) font = "Consolas";
        Line now = f.Doc.Lines[n]; double move = Step(Lyrics.Entry(now), now.End, 320);
        for (int i = Math.Max(0, n - 3); i <= Math.Min(f.Doc.Lines.Length - 1, n + 1); i++)
        {
            Line l = f.Doc.Lines[i]; if (l.Text.Length == 0) continue;
            int j = i - n; double r = j + 1 - move;
            double y = cy + h * .24 * dy + em * (r * 1.58 + .94);
            double x = wall ? cx + w * (.14 * dx + (f.Reduced ? 0 : (Noise(i, 13) - .5) * .09))
                : w * (.18 + .15 * dx + (f.Reduced ? 0 : (Noise(i, 24) - .5) * .055));
            d.PushOpacity(Math.Max(.12, 1 - Math.Abs(r) * (r > 0 ? .62 : .32)));
            if (wall)
            {
                d.PushTransform(new TranslateTransform(f.Reduced ? 0 : Math.Sin(f.Ms / 1800) * em, 0));
                d.PushTransform(new RotateTransform(f.Reduced ? 0 : 13 * dy + (Noise(i, 45) - .5) * 3, cx, cy));
                double size = em * 1.42 / (1 + .17 * Math.Abs(r));
                var shape = types.Get(l.Text, font, size, j == 0 ? accent : ink);
                double k = Math.Min(1, w * .70 / Math.Max(1, shape.Width));
                var rect = new Rect(x - shape.Width * k / 2, y - shape.Height * k / 2, shape.Width * k, shape.Height * k);
                d.PushTransform(new TranslateTransform(rect.X, rect.Y));
                d.PushTransform(new ScaleTransform(k, k));
                bool timed = l.Words.Length > 0 && j == 0;
                d.PushOpacity(timed ? .30 : 1);
                shape.Draw(d, 0, 0); d.Pop();
                if (timed)
                {
                    int wi = Array.FindLastIndex(l.Words, z => z.Start <= f.Ms);
                    if (wi >= 0)
                    {
                        var word = l.Words[wi];
                        Reveal(shape, 0, 0, word, true);
                    }
                }
                d.Pop(); d.Pop(); Bounds.Add(rect); if (j == 0) Focus = rect;
                d.Pop(); d.Pop();
            }
            else
            {
                int wi = Array.FindLastIndex(l.Words, z => z.Start <= f.Ms); var shape = types.Get(l.Text, font, em, ink);
                double k = Math.Min(1, w * .65 / Math.Max(shape.Width, 1));
                d.PushTransform(new TranslateTransform(x, y)); d.PushTransform(new ScaleTransform(k, k));
                if (glyph && Symbol(wi < 0 ? l.Text.Split(' ')[0] : l.Words[wi].Text) is { } icon) Glyph(icon, -em * 1.5, em * .15, em * .9, other);
                shape.Draw(d, 0, 0); if (j == 0)
                {
                    var word = wi < 0 ? new Word(l.Text, 0, 0, 0) : l.Words[wi];
                    Focus = new(x, y, shape.Width * k, shape.Height * k);
                    foreach (var b in shape.Bounds(word.Offset, word.Text.Length))
                    {
                        double reveal = wi < 0 ? 1 : Step(word.Start, word.End);
                        d.PushOpacity(.32 + .68 * reveal);
                        d.PushClip(new RectangleGeometry(b)); types.Get(l.Text, font, em, accent).Draw(d, 0, 0); d.Pop(); d.Pop();
                        d.DrawRectangle(autoInk ? other : Paint.B("#FF686F"), null, new(b.Right, 0, Math.Max(1, em * .075), em * 1.15));
                    }
                }
                d.Pop(); d.Pop();
            }
            d.Pop();
        }
    }
}
