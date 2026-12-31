using System.Globalization;
using System.Net;
using System.Text;
using System.Text.Json;
using System.Text.RegularExpressions;

namespace Afterglow;

public record TimedMatch(Lyrics? Document, string Status);
public enum Catalogue { Automatic, LyricsDB, BetterLyrics, Disabled }

// Each site has independent throttling. Never forward credentials or audio.
public sealed class AutomaticLyrics(HttpClient? client = null)
{
    static readonly HttpClient Shared = new(new HttpClientHandler { AllowAutoRedirect = false, UseCookies = false, AutomaticDecompression = DecompressionMethods.GZip | DecompressionMethods.Deflate })
    { Timeout = Timeout.InfiniteTimeSpan };
    readonly Dictionary<string, (TimedMatch Match, DateTime Until)> cache = new();
    readonly Dictionary<string, DateTimeOffset> cooldown = new();
    readonly SemaphoreSlim gate = new(1);
    public void Clear() { lock (cache) cache.Clear(); }

    public async Task<TimedMatch> Resolve(Track track, Catalogue mode, int window, CancellationToken token)
    {
        if (mode == Catalogue.Disabled || !track.Eligible || track.Duration is < 1000 or > 3600000 ||
           !double.IsFinite(track.Duration) || string.IsNullOrWhiteSpace(track.Artist) || string.IsNullOrWhiteSpace(track.Title))
            return new(null, "Waiting for Spotify track details");
        string Enc(string value) => Uri.EscapeDataString(value.Trim());
        string seconds = Math.Round(track.Duration / 1000).ToString(CultureInfo.InvariantCulture);
        string key = $"{track.Key}|{track.Album}|{seconds}|{mode}|{window}";
        lock (cache) if (cache.TryGetValue(key, out var hit) && hit.Until > DateTime.UtcNow) return hit.Match;
        var options = new List<(string Name, string Url)>();
        string song = Enc(track.Title), artist = Enc(track.Artist);
        if (mode is Catalogue.Automatic or Catalogue.LyricsDB)
            options.Add(("LyricsDB", $"https://lyricsdb.kollod.dev/api/lyrics/fuzzy?title={song}&artist={artist}&duration={seconds}&format=ttml"));
        if (mode is Catalogue.Automatic or Catalogue.BetterLyrics)
            options.Add(("Better Lyrics", $"https://api.betterlyrics.org/getLyrics?s={song}&a={artist}&al={Enc(track.Album)}&d={seconds}"));
        bool unavailable = false;
        TimedMatch? fallback = null;
        foreach (var (name, url) in options)
        {
            token.ThrowIfCancellationRequested();
            try
            {
                var xml = await Fetch(name, url, token).ConfigureAwait(false);
                if (string.IsNullOrWhiteSpace(xml)) continue;
                var doc = Parse.Read(xml, ".ttml", window);
                if (!SafeTiming(doc, track.Duration)) continue;
                token.ThrowIfCancellationRequested();
                var match = new TimedMatch(doc, name);
                if (!doc.Lines.Any(l => l.Words.Length > 0) && name == "LyricsDB" && options.Count > 1) { fallback = match; continue; }
                Remember(key, match, 120);
                return match;
            }
            catch (Exception) when (!token.IsCancellationRequested) { unavailable = true; }
        }
        if (fallback != null) { Remember(key, fallback, 120); return fallback; }
        var result = new TimedMatch(null, unavailable ? "Lyrics service unavailable" : "No synced version found");
        if (!unavailable) Remember(key, result, 3);
        return result;
    }
    void Remember(string key, TimedMatch match, int minutes)
    {
        lock (cache)
        {
            if (cache.Count >= 32) cache.Remove(cache.Keys.First());
            cache[key] = (match, DateTime.UtcNow.AddMinutes(minutes));
        }
    }
    public static bool SafeTiming(Lyrics doc, double duration)
    {
        var lines = doc.Lines;
        if (lines.Length == 0 || !lines.Any(l => !string.IsNullOrWhiteSpace(l.Text))) return false;
        double last = lines.Max(l => l.End);
        return last <= duration + 2200 && (duration < 60000 || last >= duration * .48);
    }
    async Task<string?> Fetch(string name, string url, CancellationToken ct)
    {
        await gate.WaitAsync(ct).ConfigureAwait(false);
        try
        {
            var wait = cooldown.GetValueOrDefault(name) - DateTimeOffset.UtcNow;
            if (wait.TotalSeconds > 1.5) throw new HttpRequestException("Rate limited");
            if (wait > TimeSpan.Zero) await Task.Delay(wait, ct).ConfigureAwait(false);
            cooldown[name] = DateTimeOffset.UtcNow.AddSeconds(1);
            using var timeout = CancellationTokenSource.CreateLinkedTokenSource(ct);
            timeout.CancelAfter(TimeSpan.FromSeconds(7));
            using var request = new HttpRequestMessage(HttpMethod.Get, url);
            request.Headers.UserAgent.ParseAdd("Afterglow/1.1");
            using var response = await (client ?? Shared).SendAsync(request, HttpCompletionOption.ResponseHeadersRead, timeout.Token).ConfigureAwait(false);
            if ((int)response.StatusCode is 429 or 503)
            {
                var retry = response.Headers.RetryAfter;
                cooldown[name] = retry?.Date ?? DateTimeOffset.UtcNow + (retry?.Delta ?? TimeSpan.FromSeconds(45));
            }
            if (response.StatusCode is HttpStatusCode.NotFound or HttpStatusCode.Unauthorized or HttpStatusCode.NoContent) return null;
            response.EnsureSuccessStatusCode();
            if (name == "LyricsDB" && response.Headers.TryGetValues("x-match-score", out var values) &&
               (!double.TryParse(values.FirstOrDefault(), NumberStyles.Float, CultureInfo.InvariantCulture, out var score) || !double.IsFinite(score) || score < .87)) return null;
            string? format = response.Content.Headers.ContentType?.MediaType;
            if (response.Content.Headers.ContentLength > Parse.Limit || format is not ("application/xml" or "text/xml" or "application/ttml+xml" or "application/json")) return null;
            await response.Content.LoadIntoBufferAsync(Parse.Limit, timeout.Token).ConfigureAwait(false);
            var bytes = await response.Content.ReadAsByteArrayAsync(timeout.Token).ConfigureAwait(false);
            if (format != "application/json") return Encoding.UTF8.GetString(bytes);
            using var json = JsonDocument.Parse(bytes);
            return json.RootElement.TryGetProperty("ttml", out var ttml) ? ttml.GetString() : null;
        }
        finally { gate.Release(); }
    }
}
