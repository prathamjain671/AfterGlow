using System.Net;
using System.Text;
namespace Afterglow;

public class Checks
{
    [Theory]
    [InlineData(499, null)]
    [InlineData(500, "Amber")]
    [InlineData(1049, "Amber")]
    [InlineData(1050, "follows")]
    [InlineData(1640, "rain")]
    [InlineData(2450, null)]
    [InlineData(3800, "में")]
    [InlineData(4150, "रंग")]
    [InlineData(5100, null)]
    [InlineData(6000, "One last window")]
    public void Cues(int t, string? expected)
    {
        var l = Parse.Read(Parse.Fixture(), ".yaml"); string? actual = null;
        foreach (var i in l.Active(t)) { var a = l.Lines[i]; actual = a.Words.Length == 0 ? a.Text : a.Words[a.WordIndex(t)].Text.Trim(); }
        Assert.Equal(expected, actual);
    }
    [Fact]
    public void Lrc()
    {
        var l = Parse.Read("\ufeff[offset:+50]\r\n[00:02.5][00:03.50][61:02.500]hello\r\n[00:05]\r\n[62:00]<62:00>time <62:01>again", ".lrc");
        Assert.Equal([2550, 3550, 5050, 3662550, 3720050], l.Lines.Select(x => x.Start)); Assert.Empty(l.Active(5050)); Assert.Equal(2, l.Lines[^1].Words.Length);
    }
    [Fact]
    public void Ttml()
    {
        var doc = Parse.Read("<tt xmlns='urn:tt'><body begin='2s'><p begin='0:00:01.50' dur='2s'><span begin='0s'>go </span><span begin='500ms'>now</span></p></body></tt>", ".ttml");
        Assert.Equal(4000, doc.Lines[0].Words[1].Start); Assert.Empty(doc.Active(5500));
        Assert.ThrowsAny<Exception>(() => Parse.Read("<!DOCTYPE tt><tt/>", ".ttml"));
        Assert.ThrowsAny<Exception>(() => Parse.Read("lines: &a [*a]", ".yaml"));
    }
    [Fact]
    public void Clock()
    {
        var c = new PlaybackClock(); var s = new Sample(12000, 60000, 1, 200, true);
        c.Apply(s, 0); c.Apply(s, 200); Assert.Equal(12500, c.Read(300));
        c.Apply(s with { Playing = false }, 300); Assert.Equal(12500, c.Read(1300));
        c.Apply(new(1200, 60000, 2, 0, true, 2), 1300, true); Assert.Equal(2200, c.Read(1800));
        c.Apply(new(54000, 60000, 3, 0, true, 2), 1800); Assert.Equal(2200, c.Read(1800));
        c.Apply(new(54200, 60000, 4, 0, true, 2), 1900); Assert.Equal(54200, c.Read(1900)); c.Reset(); Assert.Null(c.Read(2000));
    }
    [Fact] public void Stale() { using var g = new Generation(); int a = g.Next("a"), b = g.Next("b"), c = g.Next("c"); Assert.False(g.Current(b, "b")); Assert.True(g.Current(c, "c")); Assert.False(g.Current(a, "a")); }
    [Fact]
    public void Matching()
    {
        var t = new Track("a", "रात", "test", "a", 122000);
        var r = new Record(1, "रात", "Test", "a", 120, false, "bad", "[00:01]ok", null);
        Assert.Equal(r, Match.Pick(t, [r, r with { TrackName = "रात (live)" }])); Assert.Null(Match.Pick(t, [r, r with { Id = 2 }])); Assert.Single(r.Decode().Lines);
    }
    [Fact]
    public void Palette()
    {
        var p = new Extractor(); var b = new byte[96 * 96 * 4]; Assert.Equal(Pair.Default, p.Analyze(b, 96));
        Array.Fill(b, (byte)255); Assert.True(p.Analyze(b, 96).First.Chroma < .025);
        for (int i = 0; i < b.Length; i += 4) b[i] = b[i + 1] = b[i + 2] = 0;
        Assert.True(p.Analyze(b, 96).First.Chroma < .025);
        for (int i = 4200; i < 4250; i++) b[i * 4 + 2] = 255;
        Assert.True(p.Analyze(b, 96).First.Chroma > .05); Assert.Equal("#000000", Lab.Hex("#000000").HexCode());
    }
    [Theory]
    [InlineData(44100)]
    [InlineData(48000)]
    [InlineData(96000)]
    public void Impulses(int rate)
    {
        var s = new Spectrum(rate); List<double> errors = [];
        for (int i = 0; i < 10 * rate; i++)
        {
            float x = i % (rate / 2) == rate / 4 ? 1 : 0;
            if (s.Push(x, -x) && s.Onset) errors.Add(s.Current.At - 250 - errors.Count * 500);
        }
        Console.WriteLine($"{rate} Hz N {errors.Count} min {errors.Min()} median {errors.Order().ElementAt(10)} p95 {errors.Order().ElementAt(18)} max {errors.Max()}");
        Assert.Equal(20, errors.Count); Assert.All(errors, x => Assert.InRange(x, 0, 85)); Assert.InRange(s.Current.Bpm, 116, 124);
        Assert.True(s.Current.Decay(20000).Level < .001);
        var quiet = new Spectrum(rate); for (int i = 0; i < rate; i++) if (quiet.Push(0, 0)) Assert.False(quiet.Onset);
    }
    [Fact]
    public void Frames()
    {
        foreach (int fps in new[] { 30, 60, 120 })
        {
            var o = new Orbit(); for (int i = 0; i < fps; i++) o.Tick(1d / fps, new(), "Reel pace", 1, 4, false, false, 0);
            Assert.Equal(.5, o.Phase, 4); o.Tick(.2, new(), "Reel pace", 1, 4, false, false, 0); Assert.Equal(.6, o.Phase, 4);
        }
    }
    sealed class Fake(int code) : HttpMessageHandler
    {
        public int Count;
        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage r, CancellationToken t)
        {
            Count++; if (code == 0) throw new TaskCanceledException();
            var m = new HttpResponseMessage((HttpStatusCode)code) { Content = new StringContent("broken", Encoding.UTF8, "text/plain") };
            m.Headers.RetryAfter = new(TimeSpan.FromSeconds(10)); return Task.FromResult(m);
        }
    }
    [Theory]
    [InlineData(404, 2)]
    [InlineData(429, 1)]
    [InlineData(503, 1)]
    [InlineData(200, 1)]
    [InlineData(0, 1)]
    public async Task Provider(int code, int count)
    {
        var fake = new Fake(code); var p = new LrcProvider(new HttpClient(fake)); var t = new Track("a", "b", "c", "d", 123000);
        await p.Find(t, "", 0, false, default); Assert.Equal(0, fake.Count);
        for (int i = 0; i < 2; i++) Assert.Null((await p.Find(t, "https://example.org", 0, false, default)).Selected);
        Assert.Equal(count, fake.Count);
    }
}
