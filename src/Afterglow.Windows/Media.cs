using Windows.Media.Control;
using Session = Windows.Media.Control.GlobalSystemMediaTransportControlsSession;
using Status = Windows.Media.Control.GlobalSystemMediaTransportControlsSessionPlaybackStatus;
using Windows.Storage.Streams;
namespace Afterglow;

public record Source(string Id, string Name, bool Playing);
public record State(Track? Track = null, Sample? Sample = null, bool Playing = false, bool Toggle = false, bool Prev = false, bool Next = false, bool Seek = false, string Status = "No player", byte[]? Art = null, Source[]? Sources = null, string Player = "");
public interface IMediaSource : IDisposable
{
    event Action<State>? Changed;
    Task<bool> Command(string name, double ms = 0);
}
public class Sessions : IMediaSource
{
    GlobalSystemMediaTransportControlsSessionManager? manager;
    Session? current; List<Session> watched = [];
    volatile int dirty = 1;
    int busy, artAttempts; double retryArtAt; bool stopped; State state = new(); double lastPoll, changedAt; string wanted = "";
    public event Action<State>? Changed;
    public string Pin = "";
    public Dictionary<string, string> Aliases = new();
    public static string Name(string id)
    {
        string lower = id.ToLowerInvariant();
        if (lower == "spotify.exe" || lower == "spotify" || lower.StartsWith("spotify.exe.") || lower.StartsWith("spotifymusic.") || lower.StartsWith("spotifyab.spotifymusic") || lower.EndsWith(@"\spotify.exe")) return "Spotify";
        if (lower.StartsWith("appleinc.applemusic") || lower == "applemusic.exe" || lower.EndsWith(@"\applemusic.exe")) return "Apple Music";
        return "";
    }
    public event Action? Signaled;
    void Wake() { Interlocked.Or(ref dirty, 1); Signaled?.Invoke(); }
    public void Refresh() => Interlocked.Or(ref dirty, 7);
    void SessionsChanged(GlobalSystemMediaTransportControlsSessionManager m, SessionsChangedEventArgs e) { Refresh(); Signaled?.Invoke(); }
    void CurrentChanged(GlobalSystemMediaTransportControlsSessionManager m, CurrentSessionChangedEventArgs e) => Wake();
    void Tags(Session s, MediaPropertiesChangedEventArgs e) { Interlocked.Or(ref dirty, 3); Signaled?.Invoke(); }
    void Play(Session s, PlaybackInfoChangedEventArgs e) => Wake();
    void Timeline(Session s, TimelinePropertiesChangedEventArgs e) => Wake();
    void Detach()
    {
        foreach (var s in watched) try { s.MediaPropertiesChanged -= Tags; s.PlaybackInfoChanged -= Play; s.TimelinePropertiesChanged -= Timeline; } catch { }
        watched.Clear();
    }
    public async Task Poll()
    {
        if (stopped || Interlocked.Exchange(ref busy, 1) != 0) return;
        try
        {
            double now = Time.Now;
            if (dirty == 0 && now - lastPoll < (state.Playing ? 1000 : 5000)) return;
            int flags = Interlocked.Exchange(ref dirty, 0); lastPoll = now;
            if (manager == null)
            {
                manager = await GlobalSystemMediaTransportControlsSessionManager.RequestAsync();
                if (stopped) { manager = null; return; }
                manager.SessionsChanged += SessionsChanged; manager.CurrentSessionChanged += CurrentChanged; flags = 7;
            }
            if ((flags & 4) != 0)
            {
                Detach();
                foreach (var s in manager.GetSessions())
                {
                    watched.Add(s); s.MediaPropertiesChanged += Tags; s.PlaybackInfoChanged += Play; s.TimelinePropertiesChanged += Timeline;
                }
            }
            string os = manager.GetCurrentSession()?.SourceAppUserModelId ?? "";
            var rows = watched.Select(x => new Source(x.SourceAppUserModelId, Aliases.GetValueOrDefault(x.SourceAppUserModelId, Name(x.SourceAppUserModelId)), x.GetPlaybackInfo().PlaybackStatus == Status.Playing)).ToArray();
            var choice = rows.Where(x => x.Name != "" || x.Id == Pin).OrderByDescending(x => x.Id == Pin).ThenByDescending(x => x.Playing).ThenByDescending(x => x.Playing && x.Id == state.Track?.Source).ThenByDescending(x => x.Id == os).FirstOrDefault();
            if (choice == null) { current = null; Emit(new(Sources: rows)); return; }
            if (wanted != choice.Id) { wanted = choice.Id; changedAt = now; }
            if (state.Track != null && choice.Id != state.Track.Source && now - changedAt < 350) { Refresh(); return; }
            var selected = watched.First(s => s.SourceAppUserModelId == choice.Id);
            bool tags = selected != current || (flags & 2) != 0 || state.Track == null || state.Track.Title == "" ||
                (state.Art == null && artAttempts < 4 && now >= retryArtAt);
            current = selected;
            var info = selected.GetPlaybackInfo(); var c = info.Controls;
            double readAt = Time.Now;
            Sample? sample = null; double duration = 0;
            try
            {
                var t = selected.GetTimelineProperties(); duration = (t.EndTime - t.StartTime).TotalMilliseconds;
                double p = (t.Position - t.StartTime).TotalMilliseconds;
                var utc = DateTimeOffset.UtcNow;
                if (duration > 0 && p >= 0 && p <= duration + 500 && t.LastUpdatedTime.Year > 2000)
                    sample = new(p, duration, t.LastUpdatedTime.UtcTicks / 10000d, (utc - t.LastUpdatedTime).TotalMilliseconds, choice.Playing, info.PlaybackRate ?? 1, choice.Name == "Spotify");
            }
            catch { }
            var track = state.Track is { } prior && prior.Source == choice.Id ? prior with { Duration = duration } : new Track(choice.Id, "", "", "", duration);
            byte[]? art = state.Art;
            IRandomAccessStreamReference? thumb = null;
            if (tags)
            {
                if (state.Track?.Source != choice.Id) Emit(new(Sources: rows, Status: "Reading player"));
                var props = await selected.TryGetMediaPropertiesAsync().AsTask().WaitAsync(TimeSpan.FromSeconds(4));
                track = new(choice.Id, props.Title ?? "", props.Artist ?? "", props.AlbumTitle ?? "", duration, props.PlaybackType is null or Windows.Media.MediaPlaybackType.Music);
                if (track.Key != state.Track?.Key) { art = null; artAttempts = 0; }
                if (art == null) retryArtAt = now + 1400 * ++artAttempts;
                thumb = props.Thumbnail;
            }
            if (stopped || (dirty & 6) != 0) { Refresh(); return; }
            if (sample != null) sample = sample with { Age = sample.Age + Time.Now - readAt };
            Emit(new(track, sample, choice.Playing, c.IsPlayPauseToggleEnabled || (choice.Playing ? c.IsPauseEnabled : c.IsPlayEnabled), c.IsPreviousEnabled, c.IsNextEnabled, c.IsPlaybackPositionEnabled,
               sample == null ? "Waiting for a timeline" : choice.Playing ? "Playing" : "Paused", art, rows, choice.Name == "" ? choice.Id : choice.Name));
            if (thumb != null) try
                {
                    using var stream = await thumb.OpenReadAsync().AsTask().WaitAsync(TimeSpan.FromSeconds(3));
                    if (stream.Size is > 0 and < 12000000)
                    {
                        var bytes = new byte[stream.Size]; using var reader = stream.AsStreamForRead(); await reader.ReadExactlyAsync(bytes).AsTask().WaitAsync(TimeSpan.FromSeconds(3));
                        if (!stopped && (dirty & 6) == 0 && state.Track?.Key == track.Key && !bytes.AsSpan().SequenceEqual(art)) Emit(state with { Art = bytes });
                    }
                }
                catch { }
        }
        catch (Exception e)
        {
            if (!stopped) { current = null; Emit(new(Status: e is UnauthorizedAccessException ? "Media access denied" : "Media unavailable · " + e.GetType().Name)); Detach(); Unhook(); lastPoll = Time.Now; }
        }
        finally { Interlocked.Exchange(ref busy, 0); }
    }
    void Emit(State s) { state = s; Changed?.Invoke(s); }
    public async Task<bool> Command(string name, double ms = 0)
    {
        var s = current; if (s == null) return false;
        try
        {
            var info = s.GetPlaybackInfo(); var c = info.Controls;
            if (name == "seek" && c.IsPlaybackPositionEnabled)
            {
                var t = s.GetTimelineProperties(); long min = Math.Max(t.MinSeekTime.Ticks, t.StartTime.Ticks), max = t.MaxSeekTime > t.MinSeekTime ? t.MaxSeekTime.Ticks : t.EndTime.Ticks;
                return await s.TryChangePlaybackPositionAsync(Math.Clamp(t.StartTime.Ticks + TimeSpan.FromMilliseconds(ms).Ticks, min, max));
            }
            return name switch
            {
                "prev" when c.IsPreviousEnabled => await s.TrySkipPreviousAsync(),
                "next" when c.IsNextEnabled => await s.TrySkipNextAsync(),
                "toggle" when c.IsPlayPauseToggleEnabled => await s.TryTogglePlayPauseAsync(),
                "toggle" when state.Playing && c.IsPauseEnabled => await s.TryPauseAsync(),
                "toggle" when !state.Playing && c.IsPlayEnabled => await s.TryPlayAsync(),
                _ => false
            };
        }
        catch { return false; }
        finally { Wake(); }
    }
    void Unhook() { if (manager != null) { manager.SessionsChanged -= SessionsChanged; manager.CurrentSessionChanged -= CurrentChanged; manager = null; } }
    public void Dispose() { stopped = true; Detach(); Unhook(); }
}
