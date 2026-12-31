namespace Afterglow;

static class PaletteReview
{
    // Offscreen comparison of Cinema and the exact COLORREF samples for both
    // light banks. The optional local cover is only analyzed, never exported.
    public static void Run(string dir, string? cover)
    {
        Directory.CreateDirectory(dir);
        using var types = new Types();
        using var log = new StreamWriter(Path.Combine(dir, "colors.txt"));
        void Record(string label, Pair p)
        {
            var h = Harmony.From(p);
            log.WriteLine($"{label}   {p.First.HexCode()} {p.Second.HexCode()} {p.Highlight?.HexCode()}   →   {h.Key.HexCode()} {h.Accent.HexCode()} {h.Light.HexCode()}");
        }
        if (cover != null)
        {
            var palette = Art.Decode(File.ReadAllBytes(cover)).Palette;
            for (int i = 0; i < 5; i++) Record($"Local {i}", palette.ForTrack(i));
        }
        (string name, string outer, string inner, string sun, int seed)[] prints = [
            ("Vermilion", "160405", "740608", "F20A0C", 8),
            ("Tidal", "000C27", "073CEF", "00E6F5", 29),
            ("Fern", "021608", "045D28", "1DE169", 14),
            ("Iris", "1B0455", "7C20FF", "1AE3BC", 6),
            ("Solar", "141303", "7C6E08", "FFDB00", 9),
            ("Lagoon", "10113F", "00BE82", "FFCC11", 12),
            ("Silver print   /   I", "131313", "787878", "DDDDDD", 123),
            ("Silver print   /   II", "131313", "787878", "DDDDDD", 52),
            ("Silver print   /   III", "131313", "787878", "DDDDDD", 31)];
        var history = new PaletteHistory();
        var page = new DrawingVisual();
        using (var d = page.RenderOpen())
        {
            d.DrawRectangle(Paint.B("#0B0C10"), null, new(0, 0, 1500, 1140));
            void Label(string text, int size, string color, int x, int y) =>
                types.Get(text, "Segoe UI Variable", size, Paint.B(color)).Draw(d, x, y);
            Label("AfterGlow    /    Cover studies", 29, "#F3F2F6", 36, 22);
            Label("Cinema    ·    4 keyboard zones    ·    7 bar channels", 18, "#B5B6C9", 1025, 31);
            for (int i = 0; i < prints.Length; i++)
            {
                var (name, outer, inner, sun, seed) = prints[i];
                var print = new DrawingVisual();
                using (var dc = print.RenderOpen())
                {
                    dc.DrawRectangle(new LinearGradientBrush(Paint.C("#"+outer), Paint.C("#"+inner), 85), null, new(0,0,320,320));
                    var disc = Paint.B("#"+sun);
                    dc.DrawEllipse(disc, null, new(169,145), 97,97);
                    for (int j = 0; j < 18; j++)
                    {
                        double wave = Math.Sin(j * .55) * 5;
                        dc.DrawEllipse(Paint.B("#"+outer), null, new(148 + 4 * wave,180 + j*9), 220,j*.41+1);
                    }
                }
                var bmp = new RenderTargetBitmap(320,320,96,96,PixelFormats.Pbgra32);
                bmp.Render(print); bmp.Freeze();
                var art = Art.From(bmp);
                history.Begin(seed);
                var palette = history.Choose(art.Palette);
                Record(name, palette);
                var stage = new Surface(types);
                var f = Demo.At(11510, art, palette) with { Seed = seed, Phase = .605 - (seed & 255) / 256d };
                var look = new Look { Style = "Star Chart", Radius = 24, Halo = 39, Core = 2.6, Scale = 1.18 };
                stage.Set(f, look, new Output { Background = "Cover", Clock = false });
                int x = 36 + (i % 3) * 484, y = 85 + (i / 3) * 350;
                d.DrawImage(Review.Render(stage, 920, 518, 2), new(x, y, 460, 259));
                var hardware = Shell.NotebookFrame(f, look, stage, 1);
                for (int j = 0; j < 11; j++)
                {
                    uint rgb = hardware.Channel(j, 11);
                    var paint = new SolidColorBrush(Color.FromRgb((byte)rgb, (byte)(rgb>>8), (byte)(rgb>>16)));
                    int count = j < 4 ? 4 : 7, col = j < 4 ? j : j-4;
                    double step = 464d/count;
                    d.DrawRoundedRectangle(paint, null, new(x + col*step, y + (j < 4 ? 269 : 283), step-4, j < 4 ? 10 : 6), 3, 3);
                }
                Label(name, 17, "#DAD9E6", x, y+299);
            }
        }
        var board = new RenderTargetBitmap(1500,1140,96,96,PixelFormats.Pbgra32);
        board.Render(page);
        Review.Save(board,Path.Combine(dir, "Afterglow-palettes.png"));
    }
}
