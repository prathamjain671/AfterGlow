namespace Afterglow;

public class NotebookTests
{
    [Fact]
    public void SingleColorUsesAsusByteOrderAndBrightness()
    {
        var color = Lab.Hex("E06018");
        var full = new NotebookLight(default, .5, null, 1, false, color, color);
        for (int i = 0; i < 11; i++)
        {
            Assert.Equal(0x001860E0u, full.Channel(i, 11));
            Assert.Equal(0x000C3070u, (full with { Brightness = .5 }).Channel(i, 11));
            Assert.Equal(0u, (full with { Brightness = 0 }).Channel(i, 11));
        }
    }

    [Fact]
    public void CoverBeatAndActiveInkReachBothBanks()
    {
        var hot = new Pair(Lab.Hex("D61B13"), Lab.Hex("FB8749"));
        var cool = new Pair(Lab.Hex("1A54D0"), Lab.Hex("25CEFB"));
        var score = new LightScore(.33,.9,.77,0,0,0,0,.33,Harmony.From(hot));
        var frame = new NotebookLight(score, .33, Lab.Hex("00FF56"), 1);
        var word = frame with { Music = score with { Word = .8 } };
        foreach (int i in new[] { 0, 4 })
        {
            uint baseline = frame.Channel(i, 11);
            Assert.NotEqual(baseline, (frame with { Music = score with { Colors = Harmony.From(cool) } }).Channel(i, 11));
            Assert.NotEqual(baseline, (frame with { Music = score with { Beat = 1 } }).Channel(i, 11));
            Assert.NotEqual(word.Channel(i, 11), (word with { Lyric = Lab.Hex("FF0056") }).Channel(i, 11));
            Assert.NotEqual(word.Channel(i, 11), word.Channel(i + 3, 11));
        }
    }
}
