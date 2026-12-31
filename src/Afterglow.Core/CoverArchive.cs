using System.Text.Json;
using System.Net;

namespace Afterglow;

public sealed class CoverArchive(HttpClient? client = null)
{
    public string Status = "";
    public async Task<byte[]?> AlbumArt(Track t, Func<byte[], bool> matches, CancellationToken ct)
    {
        if (!t.Eligible || string.IsNullOrWhiteSpace(t.Album)) return null;
        var artist = t.Artist.Split([',',';'], 2)[0].Trim();
        var url = $"https://www.theaudiodb.com/api/v1/json/123/searchalbum.php?s={Uri.EscapeDataString(artist)}&a={Uri.EscapeDataString(t.Album)}";
        var bytes = await Fetch(url, 750000, ct);
        if (bytes == null) return null;
        using var doc = JsonDocument.Parse(bytes);
        if (!doc.RootElement.TryGetProperty("album", out var albums) || albums.ValueKind != JsonValueKind.Array) return null;
        foreach (var row in albums.EnumerateArray())
        {
            if (Match.Normalize(row.GetProperty("strArtist").GetString()) != Match.Normalize(artist) ||
                Match.Normalize(row.GetProperty("strAlbum").GetString()) != Match.Normalize(t.Album) ||
                !row.TryGetProperty("strAlbumThumb", out var thumb) || thumb.GetString() is not string imageUrl ||
                !Uri.TryCreate(imageUrl, UriKind.Absolute, out var uri) || !uri.Host.EndsWith(".theaudiodb.com", StringComparison.OrdinalIgnoreCase)) continue;
            var image = await Fetch(imageUrl, 16000000, ct);
            return image != null && matches(image) ? image : null;
        }
        return null;
    }
    static readonly HttpClient Shared = new(new HttpClientHandler
    {
        AllowAutoRedirect = false, UseCookies = false, AutomaticDecompression = DecompressionMethods.GZip
    });
    readonly SemaphoreSlim limiter = new(1);
    double nextRequest;
    public static Guid[] Candidates(Track track, string json)
    {
        using var doc = JsonDocument.Parse(json);
        var ids = new List<Guid>();
        bool AlbumMatches(JsonElement e) => Match.Normalize(e.GetProperty("title").GetString()) == Match.Normalize(track.Album);
        bool ArtistMatches(JsonElement e)
        {
            var artist = Match.Normalize(track.Artist.Split([',', ';'], 2)[0]);
            return e.GetProperty("artist-credit").EnumerateArray().Any(a =>
                Match.Normalize(a.GetProperty("name").GetString()) == artist);
        }
        if (doc.RootElement.TryGetProperty("release-groups", out var groups))
        {
            foreach (var row in groups.EnumerateArray())
                if (AlbumMatches(row) && ArtistMatches(row) && row.GetProperty("id").TryGetGuid(out var id)) ids.Add(id);
        }
        else if (doc.RootElement.TryGetProperty("recordings", out var songs))
        {
            foreach (var row in songs.EnumerateArray())
            {
                if (!ArtistMatches(row) || Match.Normalize(row.GetProperty("title").GetString()) != Match.Normalize(track.Title)
                    || !row.TryGetProperty("releases", out var albums)) continue;
                if (track.Duration > 0 && row.TryGetProperty("length", out var length) && length.ValueKind == JsonValueKind.Number
                    && Math.Abs(length.GetDouble() - track.Duration) > 3500) continue;
                foreach (var album in albums.EnumerateArray())
                    if (album.TryGetProperty("release-group", out var group) && group.GetProperty("id").TryGetGuid(out var id))
                        ids.Add(id);
            }
        }
        return ids.Distinct().Take(3).ToArray();
    }
    public async Task<byte[]?> Resolve(Track t, Func<byte[], bool> matches, CancellationToken ct)
    {
        if (!t.Eligible || string.IsNullOrWhiteSpace(t.Artist)) return null;
        bool album = !string.IsNullOrWhiteSpace(t.Album);
        string artist = Match.Normalize(t.Artist.Split([',', ';'], 2)[0]);
        string term = album ? "releasegroup" : "recording";
        string title = Match.Normalize(album ? t.Album : t.Title);
        if (title.Length is 0 or > 256 || artist.Length is 0 or > 200) return null;
        string q = Uri.EscapeDataString($"{term}:\"{title}\" AND artist:\"{artist}\"");
        string url = $"https://musicbrainz.org/ws/2/{(album ? "release-group" : "recording")}/?query={q}&fmt=json&limit=8";
        byte[]? bytes;
        await limiter.WaitAsync(ct);
        try
        {
            if (nextRequest > Time.Now) await Task.Delay((int)Math.Max(1, nextRequest - Time.Now + 1), ct);
            nextRequest = Time.Now + 1100;
            bytes = await Fetch(url, 750000, ct);
        }
        finally { limiter.Release(); }
        if (bytes == null) return null;
        var candidates = Candidates(t, System.Text.Encoding.UTF8.GetString(bytes));
        Status = $"{candidates.Length} candidates";
        foreach (var id in candidates)
        {
            var image = await Fetch($"https://coverartarchive.org/release-group/{id:D}/front", 16_000_000, ct);
            if (image != null) { Status += " image"; if (matches(image)) return image; }
        }
        return null;
    }
    async Task<byte[]?> Fetch(string url, int limit, CancellationToken token)
    {
        var uri = new Uri(url);
        for (int attempt = 0; attempt < 5; attempt++)
        {
            if (uri.Scheme != "https" || !uri.IsDefaultPort ||
                uri.Host is not ("musicbrainz.org" or "coverartarchive.org" or "archive.org" or "www.theaudiodb.com" or "r2.theaudiodb.com") && !uri.Host.EndsWith(".archive.org", StringComparison.OrdinalIgnoreCase)) return null;
            using var request = new HttpRequestMessage(HttpMethod.Get, uri);
            request.Headers.UserAgent.ParseAdd("Afterglow/1.3 (Windows desktop visualizer)");
            using var response = await (client ?? Shared).SendAsync(request, HttpCompletionOption.ResponseHeadersRead, token);
            if ((int)response.StatusCode is >= 300 and < 400 && response.Headers.Location is { } location)
            {
                uri = new Uri(uri, location); continue;
            }
            if (!response.IsSuccessStatusCode || response.Content.Headers.ContentLength > limit)
            {
                Status += $" {response.StatusCode}"; return null;
            }
            await using var input = await response.Content.ReadAsStreamAsync(token);
            using var data = new MemoryStream();
            var buffer = new byte[65536];
            int n;
            while ((n = await input.ReadAsync(buffer, token)) > 0)
            {
                if (data.Length + n > limit) return null;
                data.Write(buffer, 0, n);
            }
            return data.ToArray();
        }
        return null;
    }
}
