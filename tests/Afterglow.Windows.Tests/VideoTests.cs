namespace Afterglow;

public class VideoTests
{
    [Fact]
    public void PortraitAndWideViewsAreCenteredWithoutStretch()
    {
        var box = new VideoArea(10,20,1600,900);
        Assert.Equal(new VideoArea(557,20,506,900),new VideoArea(122,90,540,960).FitInside(box));
        Assert.Equal(box,new VideoArea(0,0,1920,1080).FitInside(box));
        Assert.Equal(new VideoArea(10,70,1600,800),new VideoArea(0,0,2000,1000).FitInside(box));
    }

    [Fact]
    public void ReverseDragsAndHiDpiRoundTrip()
    {
        var preview = new VideoArea(60,120,1280,800);
        var area = preview.Selection(1280,740,960,190,2560,1600);
        Assert.Equal(new VideoArea(1800,140,640,1100),area);
        Assert.Equal(area,preview.Selection(960,190,1280,740,2560,1600));
        Assert.Equal(new VideoArea(0,0,2560,1600),preview.Selection(0,0,9000,9000,2560,1600));
    }

    [Fact]
    public void WrongSizeOrInvalidBoundsCannotReuseSavedArea()
    {
        var saved = new VideoFraming(1280,720,new(900,130,300,500));
        Assert.True(saved.Matches(1280,720));
        Assert.False(saved.Matches(1240,720));
        Assert.False(saved.Matches(1280,800));
        foreach (var bad in new VideoArea[] { default, new(-1,0,60,90), new(640,0,690,720),
            new(int.MaxValue,0,64,40),new(0,0,21,39),new(0,400,400,400) })
            Assert.False((saved with { Area = bad }).Matches(1280,720));
    }
    [Fact]
    public void OnlyGeometryPersistsForNextLaunch()
    {
        var prefs = new Prefs { SpotifyVideo = new(1920,1080,new(1500,150,270,480)) };
        var json = System.Text.Json.JsonSerializer.Serialize(prefs);
        var copy = System.Text.Json.JsonSerializer.Deserialize<Prefs>(json)!;
        copy.Validate();
        Assert.Equal(prefs.SpotifyVideo,copy.SpotifyVideo);
    }
}
