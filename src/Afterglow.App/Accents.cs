namespace Afterglow;

sealed partial class Scenes
{
    static readonly string[] marks = ["stars", "music", "spark", "orbit", "moon", "wave", "flower", "diamond"];

    // Lift one small motif from the current word. Start a second, quieter trail on
    // longer words. Drive both from playback time so no particle state survives seeks.
    void Flourish(int n, Line line)
    {
        if (Focus.IsEmpty || !v.Symbols || f.Reduced || v.Contrast || em < 4) return;
        int i = Array.FindLastIndex(line.Words, z => z.Start <= f.Ms);
        var word = i < 0 ? null : line.Words[i];
        int start = word?.Start ?? line.Start, end = word?.End ?? line.End;
        double age = f.Ms - start;
        double life = Math.Clamp(end - start, 140, 930);
        if (age < 0 || age >= life) return;
        int salt = 305 + i * 7;
        var icon = Symbol(word?.Text ?? line.Text);
        if (icon != null && style is "Icon Lens" or "Emblem" or "Glyph Terminal") icon = symbols["spark"];
        if (icon == null && Noise(n, salt) > .44) return;
        icon ??= symbols[marks[(int)(Noise(n, salt + 1) * marks.Length)]];
        double t = age / life;
        double r = Math.Min(em, h * .043);
        double distance = r * (.7 + t * 1.45);
        double direction = style is "Icon Lens" or "Emblem" || Noise(n, salt + 2) > .5 ? 1 : -1;
        if (Focus.Right > w - 3.5 * r) direction = -1;
        if (Focus.Left < 3.5 * r) direction = 1;
        double x = (direction > 0 ? Focus.Right : Focus.Left) + direction * distance;
        double y = Focus.Top + Math.Min(Focus.Height * .5, r) - r * (t * 1.15 + .15);
        if (x < r || x > w - r || y < keepTop * h || y > h - r) return;
        double opacity = Math.Sin(Math.PI * Math.Pow(t, .72));
        double size = r * (.64 + .32 * opacity + f.Audio.Beat * .14);
        d.PushOpacity(.88 * opacity);
        d.PushTransform(new RotateTransform(direction * (t - .5) * 35, x, y));
        Glyph(icon, x - size * .5, y - size * .5, size, other);
        if (life > 250)
        {
            d.PushOpacity(.75);
            Glint(new(x + direction * size * .77, y - size * .55), size * .17, -1);
            Glint(new(x + direction * size * .88, y + size * .29), size * .095, -1);
            d.Pop();
        }
        d.Pop(); d.Pop();
    }
}
