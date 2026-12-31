namespace Afterglow;

// Input timestamps come from the Windows session. Lyrics keep following the
// player while hidden. Never store the keys, pointer position or window contents.
public sealed class WorkMode
{
    double from, at, target;
    bool started;
    public double Opacity(double now, double idleMs, double seconds, bool enabled, bool instant)
    {
        double to = enabled && idleMs < seconds * 1000 ? 0 : 1;
        double x = Math.Clamp((now - at) / (target == 0 ? 145 : 540), 0, 1);
        double current = from + (target - from) * x * x * (3 - 2 * x);
        if (!started || instant) { started = true; at = now; return target = from = to; }
        if (to != target) { from = current; at = now; target = to; }
        return current;
    }
    public static int Destination(bool enabled, params (bool Primary, bool Mirror)[] screens) =>
        enabled && screens.Length > 1 ? Array.FindIndex(screens, x => !x.Primary && !x.Mirror) : -1;
}
