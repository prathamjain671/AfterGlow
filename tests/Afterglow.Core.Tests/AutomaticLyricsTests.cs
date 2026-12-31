using System.Net;
using System.Text;
using System.Text.Json;

namespace Afterglow;

public class AutomaticLyricsTests
{
    const string Sample = """
    <tt xmlns="http://www.w3.org/ns/ttml" xmlns:itunes="http://music.apple.com/lyric-ttml-internal" xmlns:ttm="http://www.w3.org/ns/ttml#metadata" itunes:timing="Word">
    <body dur="30.000"><div begin="4.034"><p begin="4.034" end="8.3">
      <span begin="4.034" end="5.1">Dawn </span>
      <span begin="5.100" end="5.45">ar</span>
      <span begin="5.45" end="8.300">rives</span>
      <span ttm:role="x-translation">alternate</span>
    </p></div></body></tt>
    """;
    static readonly Track Track = new("Spotify", "Dawn & night", "कवि", "Sky", 30000);
    sealed class Fake(Func<HttpRequestMessage, HttpResponseMessage> fn) : HttpMessageHandler
    {
        public int Calls;
        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage r, CancellationToken ct)
        {
            ct.ThrowIfCancellationRequested();
            Calls++;
            return Task.FromResult(fn(r));
        }
    }
    static HttpResponseMessage Xml(string score)
    {
        var r = new HttpResponseMessage(HttpStatusCode.OK) { Content = new StringContent(Sample, Encoding.UTF8, "application/xml") };
        r.Headers.Add("x-match-score", score); return r;
    }
    [Fact]
    public async Task AbsoluteWordTimingAndCache()
    {
        var f = new Fake(r => Xml("1.000"));
        var client = new AutomaticLyrics(new HttpClient(f));
        var hit = await client.Resolve(Track, Catalogue.Automatic, 6500, default);
        var line = Assert.Single(hit.Document!.Lines);
        Assert.Equal("Dawn arrives", line.Text);
        Assert.Equal(4034, line.Start); Assert.Equal(8300, line.End);
        Assert.Equal(2, line.Words.Length); Assert.Equal(5100, line.Words[1].Start);
        Assert.Equal("arrives", line.Words[1].Text);
        Assert.Same(hit, await client.Resolve(Track, Catalogue.Automatic, 6500, default));
        Assert.Equal(1, f.Calls);
    }
    [Theory]
    [InlineData(404)]
    [InlineData(429)]
    [InlineData(200)]
    public async Task AlternateSourceForMissOrWeakMatch(int status)
    {
        var f = new Fake(r => r.RequestUri!.Host == "lyricsdb.kollod.dev" ?
          status == 200 ? Xml("0.410") : new((HttpStatusCode)status) :
          new(HttpStatusCode.OK) { Content = new StringContent(JsonSerializer.Serialize(new { ttml = Sample }), Encoding.UTF8, "application/json") });
        var hit = await new AutomaticLyrics(new HttpClient(f)).Resolve(Track, Catalogue.Automatic, 6500, default);
        Assert.Equal("Better Lyrics", hit.Status); Assert.Equal(2, f.Calls);
        Assert.Equal("Word timing", hit.Document!.Quality);
    }
    [Fact]
    public async Task NoLookupOnOptOutOrIncompleteIdentity()
    {
        var f = new Fake(_ => Xml("1"));
        var api = new AutomaticLyrics(new HttpClient(f));
        await api.Resolve(Track, Catalogue.Disabled, 6500, default);
        await api.Resolve(Track with { Artist = "" }, Catalogue.Automatic, 6500, default);
        await api.Resolve(Track with { Song = false }, Catalogue.Automatic, 6500, default);
        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => api.Resolve(Track, Catalogue.Automatic, 6500, new CancellationToken(true)));
        Assert.Equal(0, f.Calls);
    }
    [Fact]
    public void SparseSpotifyUpdatesAndSeek()
    {
        PlaybackClock clock = new();
        var sample = new Sample(20000, 210000, 1, 5300, true, 1, true);
        clock.Apply(sample, 0); Assert.Equal(25300, clock.Read(0));
        clock.Apply(sample with { Age = 5780 }, 480); Assert.Equal(25780, clock.Read(480));
        clock.Apply(new(26000, 210000, 6001, 200, true, 1, true), 900); Assert.Equal(26200, clock.Read(900));
        clock.Apply(new(63000, 210000, 7001, 50, true, 1, true), 1750); Assert.Equal(63050, clock.Read(1750));
        clock.Apply(new(63050, 210000, 7051, 0, false, 1, true), 1750); Assert.Equal(63050, clock.Read(20000));
    }
}
