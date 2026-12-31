namespace Afterglow;

public class Visuals
{
    [Fact]
    public void ShortBreaksStayVisibleAndRestsFade()
    {
        var doc = new Lyrics([new("first", 0, 700, []), new("", 700, 1100, []),
            new("second", 1100, 2000, [new("second", 0, 1380, 1880)]), new("last", 6000, 9000, [])]);
        Assert.Equal((-1, 0d), doc.Presentation(-1));
        Assert.Equal((0, 1d), doc.Presentation(1379));
        Assert.Equal((2, 1d), doc.Presentation(1380));
        Assert.Equal((2, 1d), doc.Presentation(2170));
        Assert.Equal((2, .5), doc.Presentation(2740));
        Assert.Equal((-1, 0d), doc.Presentation(3150));
        Assert.Equal((3, 1d), doc.Presentation(6000));
        Assert.Equal((-1, 0d), doc.Presentation(750, true));
        Assert.Empty(doc.Active(900));
    }
    [Fact]
    public void LongBackingVocalRemainsActive()
    {
        var doc = new Lyrics([new("hold", 1000, 5100, []), new("here", 1200, 2000, [])]);
        Assert.Equal((0, 1d), doc.Presentation(4000));
    }
    [Fact]
    public void CoverHuesAndTextContrast()
    {
        var red = Harmony.From(new(Lab.Hex("EB1030"), Lab.Hex("FA99A1")));
        Assert.True(red.Key.A > .15);
        Assert.True(red.Light.Distance(red.Accent) > .1);
        Assert.Equal(red.At(.75), red.At(-.25));
        foreach (var h in new[] { red, Harmony.From(Pair.Default), Harmony.From(new(Lab.Hex("FDFDFD"), Lab.Hex("CCCCCC"))) })
        for (int i = 0; i < 64; i++)
        {
            var (r, g, b) = h.Text(i / 64d).Color();
            static double Lum(byte x) => Math.Pow((x / 255d + .055) / 1.055, 2.4);
            Assert.True(.2126 * Lum(r) + .7152 * Lum(g) + .0722 * Lum(b) > .6);
        }
    }
    [Fact]
    public void PaceIncreasesWithTempoAndDenseWords()
    {
        static double Run(double bpm, double pace)
        {
            var o = new Orbit();
            for (int i = 0; i < 120; i++) o.Tick(1d/60, new(Bpm: bpm), "Music", 1, 4, false, false, 1, pace);
            return o.Phase;
        }
        Assert.True(Run(155, 1) > 1.5 * Run(68, 1));
        var doc = Parse.Read("[00:00]<00:00>one <00:00.2>two <00:00.4>three", ".lrc");
        Assert.Equal(5, doc.Pace(160));
        Assert.True(Run(0, doc.Pace(160)) > 2 * Run(0, 1));
    }
    [Fact]
    public void WorkModeReversesSmoothlyAndCanBeDisabled()
    {
        var w = new WorkMode();
        Assert.Equal(0, w.Opacity(0, 0, 5, true, false));
        Assert.Equal(0, w.Opacity(4999, 4999, 5, true, false));
        w.Opacity(5000, 5000, 5, true, false);
        Assert.Equal(.5, w.Opacity(5270, 5270, 5, true, false));
        Assert.Equal(1, w.Opacity(5600, 5600, 5, true, false));
        w.Opacity(5700, 0, 5, true, false);
        Assert.InRange(w.Opacity(5775, 15, 5, true, false), .4, .6);
        Assert.Equal(0, w.Opacity(5850, 100, 5, true, false));
        Assert.Equal(1, w.Opacity(5851, 0, 5, false, true));
    }
    [Fact]
    public void SecondaryUsesExtendedNonPrimaryOnly()
    {
        Assert.Equal(-1, WorkMode.Destination(true, (true, false)));
        Assert.Equal(-1, WorkMode.Destination(true, (true, false), (false, true)));
        Assert.Equal(-1, WorkMode.Destination(false, (true, false), (false, false)));
        Assert.Equal(0, WorkMode.Destination(true, (false, false), (true, false)));
        Assert.Equal(1, WorkMode.Destination(true, (true, false), (false, false)));
    }
}
