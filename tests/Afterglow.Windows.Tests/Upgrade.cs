namespace Afterglow;

public class Upgrade
{
    [Fact]
    public void FixedColorAndSpeedAreRemovedAndDoNotReturnWithPresets()
    {
        var p = new Prefs { Version = 2, Visual = new() { Style = "Star Chart", Mode = "Duo",
            Core = 8, Halo = 20, Radius = 0, AutoAccent = false, Motion = "Reel pace" } };
        p.Validate(); p.Validate();
        Assert.Equal("Duo", p.Presets["Before 1.3"].Mode);
        Assert.Equal("Star Chart", p.Visual.Style);
        foreach (var preset in p.Presets.Values)
        {
            var v = p.WithMusic(preset);
            Assert.True(v.AutoAccent && v.Fit && !v.Arc);
            Assert.Equal("Music", v.Motion);
            Assert.Equal("Auto", v.Mode);
            Assert.InRange(v.Radius, 40, 90);
        }
        p.FollowSong = false;
        Assert.Equal("Duo", p.WithMusic(p.Presets["Before 1.3"]).Mode);
    }
    [Fact]
    public void UpgradeRestoresCoverAndKeepsAnIndependentCopy()
    {
        var old = new Prefs { Version = 1, Visual = new() { Style = "Stem", Mode = "Duo", Motion = "Reel pace", Radius = 8, AutoAccent = false },
            Screens = new() { ["screen"] = new() { Background = "Black" } } };
        old.Validate(); old.Validate();
        Assert.Equal("Stem", old.Visual.Style);
        Assert.Equal("Cover", old.Screens["screen"].Background);
        Assert.Equal("Auto", old.Visual.Mode);
        Assert.True(old.Visual.AutoAccent && old.Visual.Roam && old.HideWhileWorking);
        Assert.Equal("Music", old.Visual.Motion);
        Assert.Equal("Duo", old.Presets["Before 1.2"].Mode);
        Assert.Equal(8, old.Presets["Before 1.2"].Radius);
        Assert.False(old.Presets.ContainsKey("Before 1.2 ·"));
    }
}
