namespace Afterglow;

sealed partial class Rim
{
    public double? VocalPosition;
    readonly LinearGradientBrush[] filaments = new LinearGradientBrush[8];
    readonly double[] widthSamples = new double[81];

    // A positive inset follows the same circular corner at a smaller radius.
    Point Along(int part, double t, double inset)
    {
        var (w, h, _, _, r) = cached;
        int edge = part / 2;
        double size = edge % 2 == 0 ? w : h;
        double x = r + (size - 2 * r) * t, y = inset;
        if (part % 2 == 1)
        {
            double a = Math.PI * .5 * t;
            x = size - r + (r - inset) * Math.Sin(a);
            y = r - (r - inset) * Math.Cos(a);
        }
        return edge switch { 0 => new(x, y), 1 => new(w - y, x), 2 => new(w - x, h - y), _ => new(y, h - x) };
    }
    double Nearest(Point pt)
    {
        var (w, h, _, _, r) = cached;
        double min = Math.Min(Math.Min(pt.X, w - pt.X), Math.Min(pt.Y, h - pt.Y));
        int edge = min == pt.Y ? 0 : min == w - pt.X ? 1 : min == h - pt.Y ? 2 : 3;
        double x = edge switch { 0 => pt.X, 1 => pt.Y, 2 => w - pt.X, _ => h - pt.Y };
        return start[2 * edge] + length[2 * edge] * Math.Clamp((x-r)/((edge%2 == 0 ? w : h)-2*r), 0, 1);
    }
    void DrawMusic(DrawingContext d, double w, double h, Frame f, int side, double spread, double core,
        double intensity, double response, bool still, Point? focus)
    {
        VocalPosition = focus.HasValue ? Nearest(focus.Value) : null;
        var score = LightScore.At(f.Palette, f.Phase, f.Audio, f.Doc, f.Ms, response, f.Seed,
            VocalPosition, still || f.Reduced);
        double radius = cached.Radius;
        // A broad layer behind the ribbon. Each pool travels continuously through
        // corners. Use the same screen coordinates in every overlapping strip.
        void Pool(int id, double pos, Lab tint, double power, double extent)
        {
            if (power < .005 || spread <= 0) return;
            pos = LightScore.Wrap(pos);
            int part = 0;
            while (part < 7 && pos >= start[part] + length[part]) part++;
            double u = Math.Clamp((pos - start[part]) / Math.Max(.00001, length[part]), 0, 1);
            Point p = Along(part, u, 0);
            double a = (part / 2 + (part % 2 == 1 ? u : 0)) * Math.PI * .5;
            double reach = spread * 1.7;
            double rx = reach * (1 + extent * Math.Abs(Math.Cos(a)));
            double ry = reach * (1 + extent * Math.Abs(Math.Sin(a)));
            double depth = Math.Max(radius + 2, spread * 1.76 + core + 5);
            if (side == 0 && p.Y - ry > depth || side == 2 && p.Y + ry < h-depth ||
                side == 1 && p.X + rx < w-depth || side == 3 && p.X - rx > depth) return;
            var pool = pools[id];
            var c = Paint.ColorOf(tint);
            pool.GradientStops[0].Color = c;
            pool.GradientStops[1].Color = Color.FromArgb(94, c.R, c.G, c.B);
            pool.GradientStops[2].Color = Color.FromArgb(0, c.R, c.G, c.B);
            d.PushOpacity(Math.Clamp(power * intensity, 0, 1));
            d.DrawEllipse(pool, null, p, rx, ry);
            d.Pop();
        }
        Pool(0, score.Lead, score.Colors.Key, .45 + .22 * score.Bass, 2.35);
        Pool(1, score.Echo, score.Colors.Accent, .41 + .20 * score.Air, 1.5);
        Pool(2, score.Lead + .052, score.Colors.Light, .22 + .31 * score.Beat, .62);
        Pool(3, score.Voice, score.Colors.Light, score.Word * .84, 1.35);
        for (int part = 0; part < 8; part++)
        {
            if (part % 2 == 1 && radius == 0) continue;
            if (side >= 0 && side switch { 0 => part is 3 or 4 or 5, 2 => part is 7 or 0 or 1, _ => part != 2 * side }) continue;
            var wash = ramps[part];
            var hot = filaments[part];
            if (hot == null)
            {
                hot = filaments[part] = new LinearGradientBrush { MappingMode = BrushMappingMode.Absolute };
                for (int j = 0; j < wash.GradientStops.Count; j++) hot.GradientStops.Add(new(Colors.White, wash.GradientStops[j].Offset));
            }
            hot.StartPoint = wash.StartPoint; hot.EndPoint = wash.EndPoint;
            int steps = wash.GradientStops.Count - 1;
            int slices = steps * 2;
            // Light varies across the length as well as the depth of the rim.
            for (int k = 0; k <= slices; k++)
            {
                double pos = start[part] + length[part] * k / slices;
                var sample = score.Sample(pos);
                double size = core * sample.Width;
                double taper = Math.Min(k, slices - k) / (double)slices;
                double cap = radius > 0 ? radius * .84 + (part % 2 == 0 ? taper * 90 : 0) : 100;
                widthSamples[k] = Math.Min(Math.Min(size, cap), Math.Min(w,h) * .13);
                if (k % 2 != 0) continue;
                double alpha = sample.Power * intensity;
                wash.GradientStops[k/2].Color = Paint.ColorOf(sample.Color, alpha);
                var filament = sample.Color with { L = sample.Color.L + .033 * Math.Min(1, sample.Width * .41) };
                hot.GradientStops[k/2].Color = Paint.ColorOf(filament, Math.Min(1, alpha * 1.24));
            }
            d.PushOpacityMask(masks[part]); d.DrawGeometry(wash, null, shapes[part]); d.Pop();
            var curve = new StreamGeometry();
            using (var g = curve.Open())
            {
                g.BeginFigure(Along(part, 0, 0), true, true);
                if (part % 2 != 0)
                    g.ArcTo(Along(part, 1, 0), new(radius, radius), 0, false, SweepDirection.Clockwise, false, false);
                else g.LineTo(Along(part, 1, 0), false, false);
                for (int k = slices; k >= 0; k--) g.LineTo(Along(part, k / (double)slices, widthSamples[k]), false, false);
            }
            curve.Freeze();
            d.DrawGeometry(hot, null, curve);
        }
    }
}
