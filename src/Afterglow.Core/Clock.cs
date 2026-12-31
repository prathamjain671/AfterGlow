using System.Diagnostics;
namespace Afterglow;

public static class Time
{
    public static double Now => Stopwatch.GetTimestamp() * 1000d / Stopwatch.Frequency;
    public static double Ease(double t) { t = Math.Clamp(t, 0, 1); return (1 - (1 + 7 * t) * Math.Exp(-7 * t)) / (1 - 8 * Math.Exp(-7)); }
}
public record Track(string Source, string Title, string Artist, string Album, double Duration, bool Song = true)
{
    public string Key => string.Join("|", Source, Match.Normalize(Title), Match.Normalize(Artist));
    public bool Eligible => Song && Title.Length > 0 && Artist.Length > 0 && !new[] { "advertisement", "podcast", "spotify ad", "radio station" }.Contains(Match.Normalize(Title));
}
public record Sample(double Position, double Duration, double Stamp, double Age, bool Playing, double Rate = 1, bool Spotify = false);
public interface IPlaybackClock { double? Read(double now); void Apply(Sample sample, double now, bool force = false); }
public class PlaybackClock : IPlaybackClock
{
    Sample? last, pending, packet;
    double at, anchor, residual, received, pendingAt; bool ignoreAge;
    public double Drift { get; private set; }
    public double Sensitivity { get; set; } = 1;
    public int Epoch { get; private set; }
    public double Age(double now) => now - received;
    public double? Read(double now)
    {
        if (last == null) return null;
        double e = Math.Max(0, now - at);
        return Math.Clamp(anchor + (last.Playing ? e * last.Rate + residual * Math.Min(1, e / 900) : 0), 0, last.Duration > 0 ? last.Duration : double.MaxValue);
    }
    public void Reset() { last = pending = packet = null; ignoreAge = false; Epoch++; Drift = 0; }
    public void Apply(Sample s, double now, bool force = false)
    {
        if (!double.IsFinite(s.Position + s.Duration + s.Rate) || s.Position < 0 || s.Rate < 0 || s.Rate > 8) return;
        var old = last; var predicted = Read(now) ?? s.Position;
        bool transition = old == null || s.Playing != old.Playing || s.Rate != old.Rate;
        if (!transition && !force && packet?.Stamp == s.Stamp && packet.Position == s.Position) return;
        packet = s;
        if (!transition && !force && old!.Stamp == s.Stamp && old.Position == s.Position) { last = s; return; }
        bool repeated = old != null && old.Stamp == s.Stamp;
        if (repeated && old!.Position != s.Position) ignoreAge = true;
        double pos = s.Position;
        if (s.Playing && !repeated && !ignoreAge && s.Age >= 0 && s.Age <= (s.Spotify ? 12000 : 2000))
        {
            if (!transition && s.Age > 250 && Math.Abs(predicted - pos) < 40) ignoreAge = true;
            else pos += s.Rate * s.Age;
        }
        if (repeated && transition && !force && old!.Position == s.Position) pos = predicted;
        received = now; Drift = pos - predicted;
        if (!force && !transition && s.Playing && old!.Position % 1000 == 0 && s.Position % 1000 == 0 && Math.Abs(Drift) < 950)
        {
            last = s; pending = null; return;
        }
        // Spotify can send a single position update after a seek, then be quiet for several seconds.
        if (!transition && s.Spotify && !repeated && s.Stamp > old!.Stamp && s.Age is >= 0 and < 1200 && Math.Abs(Drift) > 900)
            force = true;
        if (!force && !transition && Math.Abs(Drift) > 350 * Sensitivity)
        {
            if (pending == null || Math.Abs(pending.Position + (s.Playing ? (now - pendingAt) * s.Rate : 0) - pos) > 400)
            {
                pending = s with { Position = pos }; pendingAt = now; return;
            }
            force = true;
        }
        pending = null; last = s;
        if (!transition && !force && s.Playing && Math.Abs(Drift) < 40 * Sensitivity) return;
        at = now;
        if (force || transition || !s.Playing || s.Rate == 0) { anchor = pos; residual = 0; Epoch++; }
        else { anchor = predicted; residual = Math.Max(-s.Rate * 850, Drift); }
    }
}
public class Generation : IDisposable
{
    CancellationTokenSource cancel = new();
    public int Id { get; private set; }
    public string Key { get; private set; } = "";
    public CancellationToken Token => cancel.Token;
    public int Next(string key) { cancel.Cancel(); cancel.Dispose(); cancel = new(); Key = key; return ++Id; }
    public bool Current(int id, string key) => id == Id && Key == key;
    public void Dispose() { cancel.Cancel(); cancel.Dispose(); }
}
