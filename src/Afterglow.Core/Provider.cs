using System.Text;
using System.Text.Json;
using System.Text.RegularExpressions;
using System.Net;
namespace Afterglow;

public record Record(long Id, string TrackName, string ArtistName, string AlbumName, double Duration, bool Instrumental, string? Lyricsfile, string? SyncedLyrics, string? PlainLyrics)
{
    public string Description => $"LRCLIB  ·  {TrackName} / {ArtistName}  ·  {AlbumName}  ·  {Duration:0}s  ·  {(Instrumental ? "Instrumental" : Lyricsfile != null ? "Lyricsfile" : SyncedLyrics != null ? "LRC" : "Plain")}";
    public Lyrics Decode(int window = 6500)
    {
        if (Instrumental) return new([]);
        foreach (var (s, ext) in new[] { (Lyricsfile, ".yaml"), (SyncedLyrics, ".lrc") })
        {
            if (string.IsNullOrWhiteSpace(s)) continue;
            try { var parsed = Parse.Read(s, ext, window, (int)(Duration * 1000)); if (parsed.Lines.Length > 0) return parsed; } catch (Exception) { }
        }
        return new([], PlainLyrics ?? "");
    }
}
public static class Match
{
    public static string Normalize(string? s) => Regex.Replace((s ?? "").Normalize(NormalizationForm.FormKC).ToLowerInvariant(), @"[^\p{L}\p{N}\p{M}]+", " ").Trim();
    public static int Score(Track t, Record r)
    {
        if (Normalize(t.Title) != Normalize(r.TrackName) || Normalize(t.Artist) != Normalize(r.ArtistName)) return -1;
        bool known = t.Duration > 0 && r.Duration > 0;
        if (known && Math.Abs(t.Duration / 1000 - r.Duration) > 2) return -1;
        return (known ? 4 : 0) + (t.Album.Length > 0 && Normalize(t.Album) == Normalize(r.AlbumName) ? 2 : 0);
    }
    public static Record? Pick(Track t, Record[] options)
    {
        var a = options.Where(x => Score(t, x) >= 0).OrderByDescending(x => Score(t, x)).ToArray();
        return a.Length == 0 || a.Length > 1 && Score(t, a[0]) == Score(t, a[1]) ? null : a[0];
    }
}
public record Result(Record? Selected, Record[] Choices, string Status);
public interface ILyricsProvider { Task<Result> Find(Track t, string identity, long pin, bool search, CancellationToken ct); }
public sealed class LrcProvider(HttpClient? client = null) : ILyricsProvider
{
    static readonly HttpClient Shared = new(new HttpClientHandler { AllowAutoRedirect = false, UseCookies = false }) { Timeout = System.Threading.Timeout.InfiniteTimeSpan };
    static readonly JsonSerializerOptions Json = new() { PropertyNameCaseInsensitive = true };
    readonly SemaphoreSlim gate = new(1);
    DateTimeOffset retry, next; int failures;
    readonly Dictionary<string, (Result result, DateTime expires)> cache = new();
    public void Clear() { lock (cache) cache.Clear(); }
    public static bool Approved(string id) => id.Length is > 4 and < 256 && id.All(c => c is > ' ' and < (char)127 && c != '(' && c != ')') &&
    (Uri.TryCreate(id, UriKind.Absolute, out var u) && u.Scheme == "https" && u.Host.Contains('.') && !u.IsLoopback || Regex.IsMatch(id, @"^[\w.+-]+@[\w.-]+\.[A-Za-z]{2,}$"));
    async Task<Record[]> Fetch(string uri, string identity, CancellationToken ct)
    {
        await gate.WaitAsync(ct);
        try
        {
            if (DateTimeOffset.UtcNow < retry) throw new HttpRequestException("Provider cooldown");
            var wait = next - DateTimeOffset.UtcNow; if (wait > TimeSpan.Zero) await Task.Delay(wait, ct);
            next = DateTimeOffset.UtcNow.AddMilliseconds(750);
            using var timer = CancellationTokenSource.CreateLinkedTokenSource(ct); timer.CancelAfter(8000);
            using var request = new HttpRequestMessage(HttpMethod.Get, "https://lrclib.net/api/" + uri);
            request.Headers.UserAgent.ParseAdd($"Afterglow/1.0 ({identity})");
            using var response = await (client ?? Shared).SendAsync(request, HttpCompletionOption.ResponseHeadersRead, timer.Token);
            if (response.StatusCode == HttpStatusCode.NotFound) return [];
            if ((int)response.StatusCode is 429 or 503)
            {
                var h = response.Headers.RetryAfter;
                retry = h?.Date ?? DateTimeOffset.UtcNow + (h?.Delta ?? TimeSpan.FromSeconds(30));
            }
            response.EnsureSuccessStatusCode();
            if (response.Content.Headers.ContentType?.MediaType != "application/json" || response.Content.Headers.ContentLength > Parse.Limit) throw new InvalidDataException();
            await response.Content.LoadIntoBufferAsync(Parse.Limit, timer.Token);
            var bytes = await response.Content.ReadAsByteArrayAsync(timer.Token);
            failures = 0;
            return uri.StartsWith("search") ? JsonSerializer.Deserialize<Record[]>(bytes, Json)?.Where(x => x != null).ToArray() ?? [] :
              JsonSerializer.Deserialize<Record>(bytes, Json) is { } r ? [r] : [];
        }
        catch (Exception) when (!ct.IsCancellationRequested)
        {
            if (retry < DateTimeOffset.UtcNow) retry = DateTimeOffset.UtcNow.AddSeconds(Math.Min(90, Math.Pow(2, ++failures)) + Random.Shared.NextDouble());
            throw;
        }
        finally { gate.Release(); }
    }
    public async Task<Result> Find(Track t, string identity, long pin, bool search, CancellationToken ct)
    {
        if (!t.Eligible || !Approved(identity)) return new(null, [], "Local files only");
        string key = t.Key + "|" + t.Album + "|" + Math.Round(t.Duration / 1000) + "|" + pin;
        lock (cache) if (!search && cache.TryGetValue(key, out var hit) && hit.expires > DateTime.UtcNow) return hit.result;
        try
        {
            string Enc(string s) => Uri.EscapeDataString(s);
            string q = "?track_name=" + Enc(t.Title) + "&artist_name=" + Enc(t.Artist);
            string tail = (t.Album.Length > 0 ? "&album_name=" + Enc(t.Album) : "") + (t.Duration is >= 1000 and <= 3600000 ? "&duration=" + Math.Round(t.Duration / 1000) : "");
            var a = search ? [] : await Fetch(pin > 0 ? "get/" + pin : "get" + q + tail, identity, ct);
            var chosen = pin > 0 ? a.FirstOrDefault(r => r.Id == pin) : Match.Pick(t, a);
            if (chosen == null && pin == 0) { a = (await Fetch("search" + q, identity, ct)).OrderByDescending(r => Match.Score(t, r)).ToArray(); chosen = search ? null : Match.Pick(t, a); }
            ct.ThrowIfCancellationRequested();
            var result = new Result(chosen, a, chosen != null ? chosen.Instrumental ? "Instrumental" : "LRCLIB" : a.Length > 0 ? "Choose a match" : "No matching lyrics");
            if (!search) lock (cache) { if (cache.Count >= 24) cache.Remove(cache.Keys.First()); cache[key] = (result, DateTime.UtcNow.AddMinutes(chosen == null ? 5 : 90)); }
            return result;
        }
        catch (Exception) when (!ct.IsCancellationRequested) { return new(null, [], "LRCLIB unavailable or rate limited"); }
    }
}
