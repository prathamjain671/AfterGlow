namespace Afterglow;

public class LightTests
{
    static readonly Pair red = new(Lab.Hex("ED1329"), Lab.Hex("FB6028"));
    static readonly Pair blue = new(Lab.Hex("0043EF"), Lab.Hex("46E7EB"));
    static readonly Lyrics lyrics = new([new("out", 120, 1020, [new("out", 0, 140, 900)])]);
    static LightScore At(double phase, double time = 0, Features? sound = null, bool still = false) =>
        LightScore.At(red, phase, sound ?? new(), lyrics, time, 1, 0, .78, still);

    [Fact]
    public void LocalWordBloomAndBass()
    {
        var empty = At(0, 130);
        var voice = At(0, 220);
        Assert.Equal(0, empty.Word);
        Assert.True(voice.Word > .6);
        Assert.True(voice.Sample(.78).Power > empty.Sample(.78).Power + .4);
        Assert.Equal(voice.Sample(.55), empty.Sample(.55));
        Assert.Equal(0, At(0, 901).Word);
        var kick = At(0, sound: new(Beat: 1, Bass: 1));
        Assert.True(kick.Sample(.052).Width > empty.Sample(.052).Width + 2);
        Assert.Equal(empty, At(0, 200, new(Beat: 1, Bass: 1, Detail: 1), true));
    }
    [Fact]
    public void PatchesTravelAndWrapWithoutASeam()
    {
        var start = At(0);
        Assert.True(start.Sample(0).Power - At(.27).Sample(0).Power > .45);
        for (int i = -100; i < 100; i++)
        {
            var f = At(i / 99d);
            Assert.Equal(f.Sample(0).Power, f.Sample(1).Power, 8);
            Assert.Equal(f.Sample(0).Width, f.Sample(1).Width, 8);
            Assert.InRange(f.Sample(.5).Power, 0, 1);
        }
    }
    [Fact]
    public void DifferentCoversChangeBothWordsAndLight()
    {
        var a = Harmony.From(red); var b = Harmony.From(blue);
        Assert.True(a.Key.Distance(b.Key) > .22);
        Assert.True(a.Lyric(.1, false).Distance(b.Lyric(.1, false)) > .18);
        Assert.True(a.Lyric(.1, true).L > a.Lyric(.1, false).L);
        Assert.True(a.Lyric(.96, false).Distance(a.Lyric(.1, false)) > .1);
    }

    [Fact]
    public void ArchiveRejectsUnrelatedAlbums()
    {
        const string json = """
        {"release-groups":[{"title":"North","id":"ad873d73-8aa6-449a-abc9-e547a1becce8","artist-credit":[{"name":"West"}]}]}
        """;
        var t = new Track("Spotify", "Home", "West", "North", 180000);
        Assert.Single(CoverArchive.Candidates(t, json));
        Assert.Empty(CoverArchive.Candidates(t with { Artist = "East" }, json));
        Assert.Empty(CoverArchive.Candidates(t with { Album = "South" }, json));
    }
}
