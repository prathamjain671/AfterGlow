namespace Afterglow;

public class CoverTests
{
    static Pair Cover(params (int columns, string hex)[] bands)
    {
        var bytes = new byte[96 * 96 * 4];
        int offset = 0;
        foreach (var (columns, hex) in bands)
        {
            var (r,g,b) = Lab.Hex(hex).Color();
            for (int x = offset; x < offset + columns; x++)
            for (int y = 0; y < 96; y++)
            {
                int i = (y * 96 + x) * 4;
                bytes[i] = b; bytes[i+1] = g; bytes[i+2] = r; bytes[i+3] = 255;
            }
            offset += columns;
        }
        return new Extractor().Analyze(bytes,96);
    }
    [Fact]
    public void BoldTypeWinsOverNeutralShirtAndMutedBackground()
    {
        var art = Cover((28,"673B46"),(8,"EE100C"),(18,"15151A"),(4,"A17368"),(38,"D5D5D8"));
        Assert.Equal(art.First, art.Second);
        Assert.Null(art.Highlight);
        var history = new PaletteHistory();
        for (int seed = 0; seed < 5; seed++)
        {
            history.Begin(seed);
            var palette = history.Choose(art);
            var h = Harmony.From(palette);
            for (int step = 0; step < 40; step++)
            {
                var s = new LightScore(step/40d, .16, .74, .76, .2, .7, .4, .5, h);
                var ink = h.Lyric(step/40d, true).Color();
                var lamp = new NotebookLight(s,0,Lab.Rgb(ink.r,ink.g,ink.b),1);
                for (int channel = 0; channel < 11; channel++)
                {
                    uint c = lamp.Channel(channel,11);
                    Assert.True((byte)c > 3 * Math.Max((byte)(c>>8),(byte)(c>>16)));
                }
                var (r,g,b) = s.Sample(.68).Color.Color();
                Assert.True(r > 4 * Math.Max(g,b));
            }
        }
    }
    [Fact]
    public void GrayscaleChangesWithTheTrackAndStaysPutOnRefresh()
    {
        var grey = Cover((32,"181818"),(32,"777777"),(32,"EFEFEF"));
        var history = new PaletteHistory();
        var angles = new HashSet<int>();
        Lab? previous = null;
        for (int i = 0; i < 36; i++)
        {
            history.Begin(i);
            var p = history.Choose(grey);
            Assert.Equal(p, history.Choose(grey));
            Assert.True(p.First.Chroma > .09);
            int sector = (int)Math.Floor((Math.Atan2(p.First.B,p.First.A) + Math.PI)*12/Math.Tau);
            angles.Add(sector);
            if (previous.HasValue) Assert.True(previous.Value.Distance(p.First) > .06);
            previous = p.First;
        }
        Assert.True(angles.Count >= 9);
    }
    [Fact]
    public void ColorfulArtworkSuppliesThreePigments()
    {
        var p = Cover((32,"004AE5"),(32,"03D596"),(32,"FFCE22"));
        Assert.NotNull(p.Highlight);
        var choices = Enumerable.Range(0,32).Select(seed => p.ForTrack(seed)).ToArray();
        Assert.True(choices.Distinct().Count() >= 3);
        Assert.All(choices, x =>
        {
            var inks = new[] {p.First, p.Second, p.Highlight!.Value};
            Assert.Contains(x.First, inks);
            Assert.Contains(x.Second, inks);
            if (x.Highlight is { } third) Assert.Contains(third, inks);
        });
        Assert.Equal(p, p.Blend(Pair.Default,0));
        Assert.Equal(p, Pair.Default.Blend(p,1));
    }
    [Fact]
    public void DistinctSaturatedCoversStayDistinctOnTheNotebook()
    {
        var colors = new[] {"E41215","FF9700","FFDB00","15D427","1ADA96","0DD4F2","0035FA","8723EE","E90C96"};
        var outputs = new List<Lab>();
        foreach (string hex in colors)
        {
            var p = Cover((45,"121214"),(51,hex)).ForTrack(78);
            var score = new LightScore(.77,.1,0,0,0,0,0,0,Harmony.From(p));
            uint c = new NotebookLight(score,0,null,1).Channel(0,11);
            var ink = Lab.Rgb((byte)c,(byte)(c>>8),(byte)(c>>16));
            Assert.True(ink.Chroma > .08);
            Assert.All(outputs, prior => Assert.True(ink.Distance(prior) > .05));
            outputs.Add(ink);
        }
    }
}
