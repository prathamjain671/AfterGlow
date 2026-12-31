namespace Afterglow;

sealed partial class Scenes
{
    static readonly Dictionary<string, Geometry> symbols = new()
    {
        ["spark"] = Geometry.Parse("M10 1 Q10 10 19 10 Q10 10 10 19 Q10 10 1 10 Q10 10 10 1Z"),
        ["orbit"] = Geometry.Parse("M10 3 A7 7 0 1 0 10.1 3 M4 9 C-7 20 17 11 19 6 Q20 3 16 5"),
        ["wave"] = Geometry.Parse("M2 9V11 M6 5V15 M10 2V18 M14 6V14 M18 9V11"),
        ["flower"] = Geometry.Parse("M10 6 C12 -4 22 6 14 10 C23 13 12 23 10 14 C7 23 -3 13 6 10 C-3 6 7 -4 10 6Z"),
        ["diamond"] = Geometry.Parse("M10 1L17 10L10 19L3 10Z M10 6L13 10L10 14L7 10Z"),
        ["cloud"] = Geometry.Parse("M6 16C0 16 0 8 5 8C5 0 17 2 16 9C21 9 20 16 15 16Z"),
        ["bird"] = Geometry.Parse("M1 5Q8 4 10 13Q12 4 19 5"),
        ["moon"] = Geometry.Parse("M15 1 A9 9 0 1 0 19 16 A10 10 0 0 1 15 1Z"),
        ["sun"] = Geometry.Parse("M10 4 A6 6 0 1 0 10.1 4 M10 0V3 M10 17V20 M0 10H3 M17 10H20"),
        ["rain"] = Geometry.Parse("M10 1 Q-4 19 10 19 Q24 19 10 1Z"),
        ["light"] = Geometry.Parse("M12 1 L3 12 H9 L7 19 L18 7 H11Z"),
        ["heart"] = Geometry.Parse("M10 18 C-9 6 6 -3 10 5 C14 -3 29 6 10 18Z"),
        ["river"] = Geometry.Parse("M0 5 Q5 0 10 5 T20 5 M0 11 Q5 6 10 11 T20 11 M0 17 Q5 12 10 17 T20 17"),
        ["stars"] = Geometry.Parse("M10 0L13 7L20 8L15 13L16 20L10 16L4 20L5 13L0 8L7 7Z"),
        ["beat"] = Geometry.Parse("M0 10H5L8 2L12 18L15 10H20"),
        ["run"] = Geometry.Parse("M12 3 A2 2 0 1 0 12.1 3 M4 9L9 6L15 9H19 M11 7L8 12L3 17 M8 12L14 13L16 19"),
        ["city"] = Geometry.Parse("M1 19V7H6V19 M7 19V1H12V19 M14 19V10H19V19Z"),
        ["turn"] = Geometry.Parse("M18 7 A8 8 0 1 0 18 14 M18 1 V7H12"),
        ["time"] = Geometry.Parse("M10 1 A9 9 0 1 0 10.01 1 M10 4V10L14 13"),
        ["window"] = Geometry.Parse("M2 2H18V18H2Z M10 2V18 M2 10H18"),
        ["home"] = Geometry.Parse("M1 10L10 1L19 10V19H1Z"),
        ["fire"] = Geometry.Parse("M10 19Q-3 18 6 7L7 11L12 1Q24 19 10 19Z"),
        ["eyes"] = Geometry.Parse("M1 10Q10 -2 19 10Q10 22 1 10Z M10 7A3 3 0 1 0 10.01 7"),
        ["music"] = Geometry.Parse("M6 15V4L17 1V13 M6 15A3 3 0 1 0 6 15.1 M17 13A3 3 0 1 0 17 13.1"),
        ["night"] = Geometry.Parse("M10 1L12 8L19 10L12 12L10 19L8 12L1 10L8 8Z"),
        ["hold"] = Geometry.Parse("M4 3H8V17H4Z M12 3H16V17H12Z"),
        ["down"] = Geometry.Parse("M10 0V19 M3 12L10 19L17 12"),
        ["up"] = Geometry.Parse("M10 20V1 M3 8L10 1L17 8"),
        ["road"] = Geometry.Parse("M1 20L7 0 M19 20L13 0 M10 20V14 M10 10V6"),
        ["bottle"] = Geometry.Parse("M8 1H12V5L16 8V19H4V8L8 5Z M4 11H16"),
        ["gold"] = Geometry.Parse("M1 7L6 2H14L19 7L10 19Z M1 7H19 M6 2L10 19L14 2"),
        ["me"] = Geometry.Parse("M10 2A3 3 0 1 0 10.01 2 M2 18Q10 2 18 18Z")
    };
    static Geometry? Symbol(string text)
    {
        string key = Match.Normalize(text);
        return symbols.GetValueOrDefault(key switch
        {
            "love" or "baby" or "kiss" or "darling" or "hearts" => "heart",
            "dream" or "midnight" or "sleep" => "moon",
            "song" or "sing" or "sound" => "music",
            "star" or "shine" => "stars",
            "ocean" or "water" or "sea" or "waves" => "river",
            "sky" or "clouds" => "cloud",
            "rose" or "flowers" or "bloom" => "flower",
            "fly" or "wings" => "bird",
            "dance" or "rhythm" => "wave",
            "diamonds" => "diamond",
            "flame" or "burn" => "fire",
            _ => key
        });
    }
    void Glyph(Geometry geo, double x, double y, double size, Brush brush)
    {
        d.PushTransform(new TranslateTransform(x, y)); d.PushTransform(new ScaleTransform(size / 20, size / 20));
        d.DrawGeometry(null, new Pen(brush, 1.7) { LineJoin = PenLineJoin.Round, StartLineCap = PenLineCap.Round, EndLineCap = PenLineCap.Round }, geo); d.Pop(); d.Pop();
    }
    static readonly Geometry tail = Geometry.Parse("M0 0 Q1 9 -5 12 Q8 13 13 5 Z");
    void Chat(int n)
    {
        double thread = Math.Min(w * (desktop ? .86 : .64), 860 * unit), pad = em * .63, gap = em * .31;
        double bottom = h * (desktop ? .89 + dy * .09 : .72 + dy * .28);
        var lines = f.Doc.Lines;
        double floor = h * (desktop ? .02 : keepTop);
        d.PushClip(new RectangleGeometry(new Rect(0, floor, w, h - floor)));
        for (int i = n; i >= Math.Max(0, n - 3); i--)
        {
            var l = lines[i]; if (l.Text.Length == 0) continue; if (i < n && lines[i + 1].Start - l.End > 2500) break;
            bool right = v.Side == "Right" || v.Side == "Grouped" && (l.Voice != "" ? l.Voice != lines[0].Voice : Noise(i, 31) > .5);
            string? label = f.Demo && l.Start == 5300 ? "Riverside" : f.Pins?.GetValueOrDefault(f.Key + "|" + l.Mark);
            bool card = v.Cards && label != null;
            double max = thread * .79 - 2 * pad, size = Math.Min(em, thread * .09);
            var messageInk = autoInk ? Paint.Ink(harmony.Lyric(Noise(i, 87), right)) : ink;
            var shape = types.Get(l.Text, font, size, messageInk, max);
            while (shape.Height > h * .23 && size > em * .38) { size *= .88; shape = types.Get(l.Text, font, size, messageInk, max); }
            double strip = card ? em * 2.05 : 0, extra = card ? em : 0;
            double bh = shape.Height + em * .64 + strip + extra;
            double p = i == n ? Step(Lyrics.Entry(l), l.End, 310) : 1;
            if (i == n) bottom += (1 - p) * (bh + gap);
            double y = bottom - bh;
            if (bottom < floor) break;
            int wi = i == n ? Array.FindLastIndex(l.Words, a => a.Start <= f.Ms) : l.Words.Length - 1;
            bool reveal = i == n && !v.Highlight && l.Words.Length > 0;
            Rect[] fragments = reveal && wi >= 0 ? shape.Bounds(0, l.Words[wi].Offset + l.Words[wi].Text.Length) : [];
            double full = shape.Width;
            double extent = reveal ? fragments.Select(q => q.Right).DefaultIfEmpty(0).Max() : full;
            if (reveal && wi >= 0 && !f.Reduced && !card)
            {
                double old = wi == 0 ? 0 : shape.Bounds(0, l.Words[wi].Offset).Select(q => q.Right).DefaultIfEmpty(0).Max();
                extent -= Math.Min(pad * .48, extent - old) * (1 - Step(l.Words[wi].Start, l.Words[wi].End, 135));
            }
            double bw = Math.Max(card ? thread * .61 : em * 1.8, (card ? full : extent) + 2 * pad);
            double offset = f.Reduced ? 0 : .06 * (Noise(i, 43) - .5) + .8 * dx;
            double x = cx + offset * (w - thread) + (right ? thread / 2 - bw : -thread / 2);
            Brush fill = autoInk && !card ? Paint.Ink(harmony.At(Noise(i, 84)) with { L = right ? .31 : .205 })
                : Paint.B(card ? "#191921" : right ? "#155CCB" : "#25252C");
            d.PushOpacity(Math.Clamp((bottom - floor) / (em * 2), 0, 1) * (.45 + .55 * p));
            var rect = new Rect(x, y, bw, bh); Bounds.Add(rect);
            if (i == n) { Focus = rect; VocalInk = (v.Highlight && wi >= 0 ? accent : messageInk) as SolidColorBrush; }
            double radius = Math.Min(bh * .48, em * .79);
            var clip = new RectangleGeometry(rect, radius, radius);
            bool nextSame = i < n && (v.Side != "Grouped" || (l.Voice != "" ? lines[i + 1].Voice == l.Voice : (Noise(i + 1, 31) > .5) == right));
            if (!card && !nextSame)
            {
                d.PushTransform(new TranslateTransform(x + (right ? bw - 2 * unit : 2 * unit), bottom - em * .48));
                d.PushTransform(new ScaleTransform((right ? -1 : 1) * em / 21, em / 21)); d.DrawGeometry(fill, null, tail); d.Pop(); d.Pop();
            }
            d.DrawGeometry(fill, null, clip);
            d.PushClip(clip);
            if (card)
            {
                Map(x, y, bw, strip);
                if (!string.IsNullOrWhiteSpace(label)) types.Get(label, font, size * .61, Paint.B("#BEC1D2"), max).Draw(d, x + pad, bottom - em * .93);
            }
            double tx = x + pad, ty = y + strip + em * .32;
            if (!reveal) shape.Draw(d, tx, ty);
            if (i == n && wi >= 0 && (reveal || v.Highlight))
            {
                var word = l.Words[wi];
                Reveal(reveal ? shape : types.Get(l.Text, font, size, accent, max), tx, ty, word, reveal);
            }
            d.Pop(); d.Pop(); bottom = y - gap;
        }
        d.Pop();
    }
    void Reveal(Shape shape, double x, double y, Word word, bool keep)
    {
        void Part(int start, int length)
        {
            foreach (var b in shape.Bounds(start, length))
            {
                d.PushClip(new RectangleGeometry(new Rect(b.X + x - .15, b.Y + y, b.Width + .3, b.Height)));
                shape.Draw(d, x, y); d.Pop();
            }
        }
        if (keep && word.Offset > 0) Part(0, word.Offset);
        d.PushOpacity(.26 + .74 * Step(word.Start, word.End, 175));
        Part(word.Offset, word.Text.Length);
        d.Pop();
    }
    void Map(double x, double y, double width, double height)
    {
        d.PushClip(new RectangleGeometry(new(x, y, width, height)));
        d.DrawRectangle(Paint.B("#303949"), null, new(x, y, width, height));
        var road = new Pen(Paint.B("#586075"), unit * 1.4);
        for (int i = -2; i <= 12; i++)
        {
            double a = x + width * i / 10;
            d.DrawLine(road, new(a, y), new(a + height * .6, y + height));
            d.DrawLine(road, new(x, y + i * height * .29), new(x + width, y + i * height * .29 - height * 1.6));
        }
        Point pin = new(x + width * .64, y + height * .6), mid = new(x + width * .4, y + height * .34);
        var line = new Pen(Paint.B("#75CCFD"), unit * 3); d.DrawLine(line, new(x, y + height * .94), mid); d.DrawLine(line, mid, pin);
        d.DrawEllipse(Paint.B("#FA6450"), new Pen(Brushes.White, unit), new(pin.X, pin.Y - em * .18), em * .28, em * .28); d.Pop();
    }
}
