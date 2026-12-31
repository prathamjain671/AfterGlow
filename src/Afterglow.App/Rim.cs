namespace Afterglow;

// Clockwise straight runs and quarter circles share an arc-length coordinate.
// Each corner is shaded radially so its core and inner bloom have constant width.
sealed partial class Rim
{
    readonly LinearGradientBrush[] ramps = new LinearGradientBrush[8];
    readonly GradientBrush[] masks = new GradientBrush[8];
    readonly RadialGradientBrush[] pools = Enumerable.Range(0, 4).Select(i =>
    {
        var b = new RadialGradientBrush();
        b.GradientStops.Add(new(Colors.White, 0)); b.GradientStops.Add(new(Colors.White, .38)); b.GradientStops.Add(new(Colors.Transparent, 1));
        return b;
    }).ToArray();
    readonly Geometry[] shapes = new Geometry[8];
    readonly double[] start = new double[8], length = new double[8];
    (double W, double H, double Core, double Halo, double Radius) cached;

    public static double Depth(Look v, Output o) =>
        Math.Ceiling(Math.Max(v.Radius + 2, v.Core + v.Halo * o.Halo * (v.Mode == "Auto" ? 1.76 : 1.32) + 5));

    // Distance from the outside edge. A thin bright filament falls into two soft
    // components, one right behind the light and one reaching into the screen.
    static void Falloff(GradientBrush brush, double range, double core, double halo, bool corner)
    {
        void Stop(double d, double alpha)
        {
            var c = Color.FromArgb((byte)Math.Round(Math.Clamp(alpha, 0, 1) * 255), 255, 255, 255);
            double u = Math.Clamp(d / range, 0, 1);
            brush.GradientStops.Add(new GradientStop(c, corner ? 1 - u : u));
        }
        Stop(0, 1);
        Stop(Math.Max(0, core - .28), 1);
        for (int i = 0; i <= 24; i++)
        {
            double t = i / 24d, d = core + .32 + halo * t;
            double a = halo < .5 ? 0 : (.52 * Math.Exp(-8 * t) + .26 * Math.Exp(-2.45 * t)) * (1 - t * t);
            if (d >= range)
            {
                double u = Math.Clamp((range - core - .32) / Math.Max(.5, halo), 0, 1);
                Stop(range, range <= core ? 1 : halo < .5 ? 0 : (.52 * Math.Exp(-8 * u) + .26 * Math.Exp(-2.45 * u)) * (1 - u * u));
                break;
            }
            Stop(d, a);
        }
        brush.Freeze();
    }

    void Prepare(double w, double h, double core, double halo, double r)
    {
        r = Math.Clamp(r, 0, Math.Min(w, h) * .47);
        if (cached == (w, h, core, halo, r)) return;
        cached = (w, h, core, halo, r);
        double depth = Math.Min(Math.Min(w, h) * .499, core + halo + .32);
        double total = 2 * (w + h - 4 * r) + Math.Tau * r;
        double walked = 0;
        Point[] origins = [new(0, 0), new(w, 0), new(w, h), new(0, h)];
        Vector[] axes = [new(1, 0), new(0, 1), new(-1, 0), new(0, -1)];
        void Ramp(int index, Point a, Point b, double distance, int steps)
        {
            var ramp = ramps[index];
            if (ramp == null)
            {
                ramp = ramps[index] = new LinearGradientBrush { MappingMode = BrushMappingMode.Absolute };
                for (int n = 0; n <= steps; n++) ramp.GradientStops.Add(new(Colors.White, n / (double)steps));
            }
            ramp.StartPoint = a;
            ramp.EndPoint = b;
            start[index] = walked / total;
            length[index] = distance / total;
            walked += distance;
        }
        for (int i = 0; i < 4; i++)
        {
            int j = (i + 1) % 4, straight = i * 2, corner = straight + 1;
            double size = i % 2 == 0 ? w : h;
            Point At(double x, double y) => origins[i] + axes[i] * x + axes[j] * y;
            Point a = At(r, 0), b = At(size - r, 0);
            Ramp(straight, a, b, size - 2 * r, 24);
            var path = new StreamGeometry();
            using (var g = path.Open())
            {
                g.BeginFigure(a, true, true);
                g.LineTo(b, false, false);
                if (r < depth) g.LineTo(At(size - r, r), false, false);
                g.LineTo(At(size - Math.Max(depth, r), depth), false, false);
                g.LineTo(At(Math.Max(depth, r), depth), false, false);
                if (r < depth) g.LineTo(At(r, r), false, false);
            }
            path.Freeze();
            shapes[straight] = path;
            var mask = new LinearGradientBrush { MappingMode = BrushMappingMode.Absolute, StartPoint = a, EndPoint = At(r, depth) };
            Falloff(mask, depth, core, halo, false);
            masks[straight] = mask;
            if (r <= 0) { start[corner] = walked / total; length[corner] = 0; continue; }
            Point center = At(size - r, r), end = At(size, r);
            Ramp(corner, b, end, Math.PI * .5 * r, 4);
            var wedge = new StreamGeometry();
            using (var g = wedge.Open())
            {
                g.BeginFigure(center, true, true);
                g.LineTo(b, false, false);
                g.ArcTo(end, new Size(r, r), 0, false, SweepDirection.Clockwise, false, false);
            }
            wedge.Freeze();
            shapes[corner] = wedge;
            var radial = new RadialGradientBrush
            {
                MappingMode = BrushMappingMode.Absolute,
                Center = center,
                GradientOrigin = center,
                RadiusX = r,
                RadiusY = r
            };
            Falloff(radial, r, core, halo, true);
            masks[corner] = radial;
        }
    }

    public void Draw(DrawingContext d, double w, double h, Frame f, Look v, Output o, int side = -1, double scale = 1, Point? focus = null)
    {
        if (!v.Glow || !o.Rim || v.Motion == "Off") return;
        double pulse = f.Reduced || v.Motion != "Music" ? 0 : v.Reaction;
        bool adaptive = v.Mode == "Auto" && !v.Arc;
        double spread = v.Halo * o.Halo * scale;
        double core = v.Core * scale;
        Prepare(w, h, core, spread * (adaptive ? 1.72 : 1), v.Radius * scale);
        if (adaptive)
        {
            DrawMusic(d, w, h, f, side, spread, core, v.Opacity * o.Bright, pulse, v.Motion == "Still", focus);
            return;
        }
        bool arc = v.Arc || v.Mode == "Dark Arc";
        Lab a = v.Mode == "Auto" ? f.Palette.First : Lab.Hex(v.A);
        Lab b = v.Mode == "Auto" ? f.Palette.Second : v.Mode == "Duo" ? Lab.Hex(v.B) : a;
        if (b.L < .001 && a.L > .001) { arc = true; b = a; }
        for (int i = 0; i < 8; i++)
        {
            if (i % 2 == 1 && cached.Radius == 0) continue;
            // Top and bottom hosts include the corners and the ends of the vertical runs.
            if (side >= 0 && side switch
            {
                0 => i is 3 or 4 or 5,
                2 => i is 7 or 0 or 1,
                _ => i != 2 * side
            }) continue;
            var ramp = ramps[i];
            int steps = ramp.GradientStops.Count - 1;
            for (int k = 0; k <= steps; k++)
            {
                double c = Math.Cos(Math.Tau * (start[i] + length[i] * k / steps - f.Phase)), u = .5 - .5 * c;
                double alpha = v.Opacity * o.Bright * (arc ? Orbit.Alpha(c) : 1) * (v.AlphaA + (v.AlphaB - v.AlphaA) * u);
                double brightness = (v.BrightA + (v.BrightB - v.BrightA) * u) * (1 + pulse * (1 - u) * (.11 * f.Audio.Beat + .04 * f.Audio.Detail));
                var col = Lab.Mix(a, b, u);

                ramp.GradientStops[k].Color = Paint.ColorOf(col with { L = Math.Clamp(col.L * brightness, 0, 1) }, alpha);
            }
            d.PushOpacityMask(masks[i]); d.DrawGeometry(ramp, null, shapes[i]); d.Pop();
        }
    }
}
