namespace Afterglow;

sealed class Surface : FrameworkElement
{
    static readonly Brush shade = Vignette("#86050710", "#B804040D");
    static readonly Brush videoShade = Vignette("#4D050710", "#9904040D");
    static readonly Brush softShade = Vignette("#14050710", "#9404040D");
    static Brush Vignette(string center, string edge)
    {
        var brush = new RadialGradientBrush(Paint.C(center), Paint.C(edge)) { RadiusX = .705, RadiusY = .705 };
        brush.Freeze(); return brush;
    }
    public readonly Scenes Scenes;
    TranslateTransform? translate;
    readonly Types types;
    readonly Rim rim = new();
    Frame? frame; Look visual = new(); Output output = new(); string style = "", old = ""; double change;
    public int Side = -1;
    public Surface? TextLayer;
    public double? VocalPosition => rim.VocalPosition;
    public Lab? VocalColor
    {
        get
        {
            var layer = TextLayer ?? this;
            if ((!layer.OnlyText || layer.IsVisible) && layer.Scenes.VocalInk is { } brush)
            {
                var col = brush.Color;
                return Lab.Rgb(col.R, col.G, col.B);
            }
            return null;
        }
    }
    Point? Hotspot(double x, double y)
    {
        Rect r = Scenes.Focus;
        return r.IsEmpty || !IsVisible && OnlyText ? null : new Point(r.X + r.Width * .5 + x, r.Y + r.Height * .5 + y);
    }
    public bool Preview, OnlyText, Mini;
    public Geometry? OutsideVideo;
    public double FullW, FullH, OffsetX, OffsetY;
    public double Unit = 1;
    public Output? Edit;
    public Surface(Types types) { this.types = types; Scenes = new(types); ClipToBounds = true; IsHitTestVisible = false; RenderOptions.SetBitmapScalingMode(this, BitmapScalingMode.HighQuality); }
    public void Set(Frame f, Look v, Output o, string? scene = null)
    {
        var next = scene ?? v.Style;
        if (style != next) { old = style; style = next; change = f.Now; }
        frame = f; visual = v; output = o; InvalidateVisual();
    }
    protected override void OnRender(DrawingContext d)
    {
        if (frame == null || ActualWidth < 2 || ActualHeight < 2) return;
        types.Dpi = VisualTreeHelper.GetDpi(this).PixelsPerDip;
        double w = ActualWidth, h = ActualHeight; var v = visual; var o = output; var f = frame;
        Unit = Preview ? Math.Min(h / 900, w / 1440) : 1;
        if (Side >= 0)
        {
            if (translate == null || translate.X != -OffsetX || translate.Y != -OffsetY)
            {
                translate = new(-OffsetX, -OffsetY); translate.Freeze();
            }
            d.PushTransform(translate); var layer = TextLayer;
            rim.Draw(d, FullW, FullH, f, v, o, Side, focus: layer?.Hotspot(layer.OffsetX, layer.OffsetY)); d.Pop(); return;
        }
        if (!OnlyText)
        {
            if (OutsideVideo != null) d.PushClip(OutsideVideo);
            if (o.Background == "Desktop" && Preview) d.DrawRectangle(new LinearGradientBrush(Paint.C("#30323D"), Paint.C("#13141B"), 45), null, new(0, 0, w, h));
            else d.DrawRectangle(Brushes.Black, null, new(0, 0, w, h));
            if (o.Background == "Cover" || OutsideVideo != null)
            {
                var rect = new Rect(0, 0, w, h);
                var palette = Harmony.From(f.Palette);
                if (f.Art == null || f.ArtMix < 1)
                    d.DrawRectangle(new LinearGradientBrush(Paint.ColorOf(palette.Shade, .48), Paint.ColorOf(palette.Accent, .35), 42), null, rect);
                double t = f.Reduced ? 0 : f.Now * Math.Tau / 34000;
                void Photo(Art art)
                {
                    double aspect = (double)art.Cover.PixelWidth / art.Cover.PixelHeight;
                    double bw = Math.Max(w, h * aspect) * (1.035 + .012 * Math.Sin(t)), bh = bw / aspect;
                    var area = new Rect((w - bw) / 2 + w * .009 * Math.Sin(t), (h - bh) / 2 + h * .01 * Math.Cos(t), bw, bh);
                    d.DrawImage(v.Fit || OutsideVideo != null ? art.Blur : art.Cover, area);
                    if (v.Fit && OutsideVideo == null)
                    {
                        double s = Math.Min(w, h * aspect) * .91;
                        if (!Preview) s = Math.Min(s, Math.Max(s * .57, art.Cover.PixelWidth * 1.52 / types.Dpi));
                        var cover = new Rect((w - s) * .5, (h - s / aspect) * .5, s, s / aspect);
                        double radius = s * .036;
                        d.DrawRoundedRectangle(Paint.B("#28040810"), null, new(cover.X - 1, cover.Y + 2, cover.Width + 2, cover.Height), radius, radius);
                        d.PushClip(new RectangleGeometry(cover, radius, radius)); d.DrawImage(art.Cover, cover); d.Pop();
                    }
                }
                if (f.PreviousArt is { } prior)
                {
                    d.PushOpacity(f.Art == null ? 1 - f.ArtMix : 1); Photo(prior); d.Pop();
                }
                if (f.Art is { } art) { d.PushOpacity(f.ArtMix); Photo(art); d.Pop(); }
                if (OutsideVideo != null) d.Pop();
                var shading = OutsideVideo == null ? shade : videoShade;
                d.DrawRectangle(v.Lyrics && o.Words ? shading : softShade, null, rect);
            }
            if (o.Clock && !Mini && o.Background != "Desktop")
            {
                var date = DateTime.Now;
                void Label(string text, double size, double y)
                {
                    var shape = types.Get(text, "Segoe UI Variable", size, Paint.B("#E7FFFFFF")); shape.Draw(d, (w - shape.Width) / 2, y - shape.Height / 2);
                }
                if (v.Date) Label(date.ToString("ddd, MMM d"), h * .023, h * .088);
                Label(date.ToString("HH:mm"), Math.Min(w * .14, h * .094), h * .156);
            }
        }
        double mix = f.Reduced ? 1 : Math.Clamp((f.Now - change) / 185, 0, 1);
        if (old != "" && mix < 1)
        {
            d.PushOpacity(1 - mix); Scenes.Draw(d, w, h, f, v, o, OnlyText, Unit, old); d.Pop(); d.PushOpacity(mix);
        }
        if (Edit != null)
        {
            double width = w * Edit.Width, height = h * Edit.Height;
            double x = Math.Clamp(w * Edit.X - width / 2, 0, w - width), y = Math.Clamp(h * Edit.Y - height / 2, 0, h - height);
            d.DrawRoundedRectangle(Paint.B("#39131223"), new Pen(Paint.B("#FFBA98"), 1), new(x, y, width, height), 5, 5);
            d.PushTransform(new TranslateTransform(x, y)); d.PushClip(new RectangleGeometry(new Rect(0, 0, width, height)));
            Scenes.Draw(d, width, height, f, v, Edit, true, Unit, style); d.Pop(); d.Pop();
        }
        else Scenes.Draw(d, w, h, f, v, o, OnlyText, Unit, style);
        if (old != "" && mix < 1) d.Pop();
        if (!OnlyText) rim.Draw(d, w, h, f, v, o, -1, Math.Max(.38, Unit), Hotspot(0, 0));
    }
}
static class Review
{
    public static void Lighting(string path)
    {
        Directory.CreateDirectory(path);
        using var types = new Types();
        var stage = new Surface(types);
        var warm = Art.Demo(); var cold = Art.Demo(true);
        var v = new Look { Style = "Star Chart", Halo = 70, Radius = 44, Core = 2.2 };
        var o = new Output { Background = "Cover", Clock = false };
        var orbit = new Orbit();
        for (int i = 0; i < 270; i++)
        {
            double ms = i * 1000d / 30;
            bool fast = i >= 126;
            double elapsed = fast ? ms - 4200 : ms, bpm = fast ? 160 : 78;
            double beat = Math.Exp(-(elapsed % (60000 / bpm)) / 137);
            var audio = new Features(.56, .25 + beat * .7, .49, .36 + beat * .48, beat, bpm);
            double time = fast ? 7600 + elapsed : elapsed + 700;
            orbit.Tick(1d / 30, audio, "Music", 1, 4, false, false, v.Reaction, Demo.Song.Pace(time));
            double mix = fast ? Time.Ease(elapsed / 1250) : 0;
            var f = Demo.At(time, fast ? cold : warm) with
            {
                Audio = audio, Now = ms, Phase = orbit.Phase, Palette = warm.Palette.Blend(cold.Palette, mix),
                PreviousArt = fast && mix < 1 ? warm : null, ArtMix = fast ? mix : 1, Seed = 27
            };
            stage.Set(f, v, o);
            Save(Render(stage, 960, 600), Path.Combine(path, $"{i:D3}.png"));
        }
    }
    public static void Save(BitmapSource b, string path)
    {
        using var file = File.Create(path); var png = new PngBitmapEncoder(); png.Frames.Add(BitmapFrame.Create(b)); png.Save(file);
    }
    public static RenderTargetBitmap Render(FrameworkElement e, int w, int h, double dpi = 1)
    {
        e.Measure(new(w / dpi, h / dpi)); e.Arrange(new(0, 0, w / dpi, h / dpi)); e.UpdateLayout();
        var b = new RenderTargetBitmap(w, h, 96 * dpi, 96 * dpi, PixelFormats.Pbgra32); b.Render(e); return b;
    }
    static void CheckCorners(Types types, Art demo, string path)
    {
        var look = new Look { Mode = "Single", A = "#FFFFFF", Core = 3, Radius = 46, Halo = 72, Lyrics = false };
        var output = new Output { Background = "Black", Clock = false };
        var stage = new Surface(types);
        stage.Set(Demo.At(1200, demo), look, output);
        var bmp = Render(stage, 1440, 900);
        int Bright(int x, int y)
        {
            var pixels = new byte[4]; bmp.CopyPixels(new Int32Rect(x, y, 1, 1), pixels, 4, 0);
            return pixels[2];
        }
        var values = new List<int>();
        for (int i = 0; i <= 90; i++)
        {
            double angle = i * Math.PI / 180;
            values.Add(Bright((int)(46 - 44.5 * Math.Cos(angle)), (int)(46 - 44.5 * Math.Sin(angle))));
        }
        File.WriteAllText(Path.Combine(path, "corners.txt"), $"corner {Bright(0, 0)}, core {values.Min()} to {values.Max()}, spill {Bright(700, 10)} to {Bright(700, 50)}, center {Bright(720, 450)}");
        if (Bright(0, 0) > 1 || values.Min() < 180 || Bright(700, 10) <= Bright(700, 50) || Bright(720, 450) > 1)
            throw new InvalidDataException("Rounded glow coverage");
    }
    static void CheckMotion(Types types, Art demo, string path)
    {
        var doc = new Lyrics([new("stay", 0, 480, [new("stay", 0, 0, 440)]),
            new("", 480, 760, []), new("love", 760, 1480, [new("love", 0, 850, 1400)])]);
        int checks = 0;
        foreach (string name in Scenes.Names)
        {
            var s = new Surface(types) { OnlyText = true };
            var v = new Look { Style = name, Glow = false };
            var o = new Output { Clock = false };
            foreach (int ms in new[] { 479, 480, 680, 760, 849, 850, 875, 1050, 1600, 2220, 2650 })
            {
                s.Set(Demo.At(ms, demo) with { Doc = doc }, v, o);
                var b = Render(s, 480, 300);
                var pixels = new byte[480 * 300 * 4];
                b.CopyPixels(pixels, 480 * 4, 0);
                bool lit = pixels.Any(x => x > 3);
                if (lit != (ms < 2600)) throw new InvalidDataException($"Unexpected lyric visibility {name} at {ms}");
                checks++;
            }
            Rect At(int seed)
            {
                s.Set(Demo.At(9750, demo) with { Seed = seed }, v, o);
                Render(s, 800, 500);
                return s.Scenes.Focus;
            }
            var a = At(100); var b2 = At(200);
            if (a.IsEmpty || a != At(100) || a == b2) throw new InvalidDataException($"Unstable arrangement {name}");
        }
        File.WriteAllText(Path.Combine(path, "motion.txt"), $"{checks} visibility checks across gaps, late words and fades. Stable and distinct layouts in ten scenes.");
    }
    public static void Run(string path, bool quick = false)
    {
        Directory.CreateDirectory(path);
        Calibration.Write(Path.Combine(path, "calibration"));
        using var types = new Types();
        var demo = Art.Demo();
        using var csv = new StreamWriter(Path.Combine(path, "frames.csv"));
        csv.WriteLine("name,width,height,dpi,ms,cue,word,phase,focus,bounds,primary,secondary");
        var orbit = Look.Factory()["Orbit"];
        var chat = new Look { AutoAccent = false };
        var o = new Output { Background = "Black" };
        void Image(string name, Look v, Output screen, int ms, int w = 1440, int h = 900, double dpi = 1, Lyrics? lyrics = null)
        {
            var s = new Surface(types); var frame = Demo.At(ms, demo) with { Doc = lyrics ?? Demo.Song };
            s.Set(frame, v, screen); var b = Render(s, w, h, dpi);
            Save(b, Path.Combine(path, name + ".png"));
            int n = frame.Doc.Index(ms); int word = n < 0 ? -1 : frame.Doc.Lines[n].WordIndex(ms);
            csv.WriteLine(FormattableString.Invariant($"{name},{w},{h},{dpi},{ms},{n},{word},{frame.Phase},") +
              "\"" + s.Scenes.Focus + "\",\"" + string.Join(" / ", s.Scenes.Bounds) + "\"," + frame.Palette.First.HexCode() + "," + frame.Palette.Second.HexCode());
        }
        foreach (var style in Scenes.Names) Image(style, style == "Star Chart" ? orbit : chat with { Style = style }, o with { Background = style is "Conversation" or "Drift Wall" ? "Cover" : "Black" }, style == "Conversation" ? 5650 : style == "Icon Lens" ? 3850 : 11950);
        if (quick) return;
        foreach (string theme in Scenes.Names)
            Image("Live-" + theme, new Look { Style = theme, Halo = 68 }, new() { Background = "Cover", Clock = false }, theme == "Conversation" ? 5650 : 11950, 1152, 720);
        Image("Rounded-Orbit", orbit with { Core = 3, Halo = 72 }, o with { Clock = false }, 11950, 2560, 1600, 1.5);
        Image("Rounded-Sunset", Look.Factory()["Sunset"] with { Core = 3, Halo = 72 }, o with { Background = "Cover" }, 4250);
        CheckCorners(types, demo, path);
        CheckMotion(types, demo, path);
        Image("Starlight", new Look { Style = "Star Chart", Halo = 68 }, new() { Background = "Cover", Clock = false }, 11380);
        Image("Cinema", new Look { Style = "Icon Lens", Halo = 68, Fit = true }, new() { Background = "Cover", Clock = false }, 4430);
        foreach (int ms in new[] { 2790, 2810, 3250, 4250, 5650, 3250 }) Image("Chat-" + ms, chat, o, ms);
        var stars = Parse.Read("[00:00]<00:00>We <00:00.4>run <00:00.8>through <00:01.2>rain <00:01.6>and <00:02>turn <00:02.4>the <00:02.8>city <00:03.2>into <00:03.6>stars <00:04>of <00:04.4>gold\n[00:04.8]<00:04.8>Stay <00:05.2>close\n[00:06]", ".lrc");
        foreach (int ms in new[] { 4790, 4800, 5100, 6300 }) Image("Stars-" + ms, orbit, o, ms, lyrics: stars);
        foreach (int ms in new[] { 3199, 3200, 3390, 3699, 3700, 3900, 4199, 4200, 4400, 15700 }) Image("Lens-" + ms, chat with { Style = "Icon Lens" }, o, ms);
        foreach (var layout in new[] { "Paired", "Stage", "Reverse", "Work", "Custom" }) foreach (var (w, h, k) in new[] { (2560, 1600, 1.5), (1920, 1080, 1d), (2560, 1440, 1.25), (1080, 1920, 1d) })
            Image(layout + "-" + h, chat, Output.Layout(layout, h == 1600), 5650, w, h, k);
        var mixed = Parse.Read("[00:00]<00:00>सितारों <00:01>and <00:02>வானம் <00:03>مساء <00:04>🌙\n[00:06]An extraordinarily long phrase in a narrow window · रात में रंग", ".lrc");
        foreach (int ms in new[] { 2000, 3000, 6200 }) Image("Mixed-" + ms, chat with { Style = "Icon Lens", Symbols = false }, o, ms, 900, 1250, 1.25, mixed);
        foreach (string hex in new[] { "#999999", "#FFFF00", "#FFFFFF", "#2761FF", "#F02040", "#000000" })
        {
            var pix = Enumerable.Repeat(Paint.C(hex), 96 * 96).SelectMany(c => new[] { c.B, c.G, c.R, c.A }).ToArray();
            var bmp = BitmapSource.Create(96, 96, 96, 96, PixelFormats.Bgra32, null, pix, 96 * 4); bmp.Freeze();
            var art = Art.From(bmp); var screen = new Surface(types);
            screen.Set(Demo.At(4300, art), new Look(), new() { Background = "Cover", Clock = true });
            Save(Render(screen, 1280, 720), Path.Combine(path, "Cover-" + hex[1..] + ".png"));
        }
        var strip = new Surface(types); var top = new List<double>(); var bottom = new List<double>();
        for (int i = 0; i < 300; i++)
        {
            strip.Set(Demo.At(i * 1000d / 60, demo), orbit with { Lyrics = false }, o with { Clock = false });
            var b = Render(strip, 720, 450);
            double Row(int y)
            {
                byte[] pixels = new byte[576 * 4]; b.CopyPixels(new Int32Rect(72, y, 576, 1), pixels, pixels.Length, 0);
                return Enumerable.Range(0, 576).Average(j => (double)pixels[j * 4 + 2]);
            }
            top.Add(Row(0)); bottom.Add(Row(449));
        }
        var x = top.Select(x => x - top.Average()).ToArray(); var y = bottom.Select(y => y - bottom.Average()).ToArray();
        double corr = x.Zip(y, (a, b) => a * b).Sum() / Math.Sqrt(x.Sum(z => z * z) * y.Sum(z => z * z));
        File.WriteAllText(Path.Combine(path, "arc.txt"), $"r {corr:F4}, top {top.Min():F1}–{top.Max():F1}, bottom {bottom.Min():F1}–{bottom.Max():F1}");
        if (!(corr < -.8 && top.Min() < top.Max() * .15 && bottom.Min() < bottom.Max() * .15)) throw new InvalidDataException("Arc contrast");
    }
}
