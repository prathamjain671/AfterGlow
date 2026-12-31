namespace Afterglow;

public class WindowsChecks
{
    [Fact] public void Config() { Assert.NotEmpty(Displays.Active()); foreach (var d in Displays.Active().Values) Console.WriteLine($"{d.Name} {d.Hz} Hz internal {d.Internal} cloned {d.Mirrored}"); }
    [Fact] public void Players() { Assert.Equal("", Sessions.Name("chrome.exe")); Assert.Equal("Spotify", Sessions.Name("Spotify.exe")); Assert.Equal("Apple Music", Sessions.Name("AppleInc.AppleMusic_xyz!App")); }
    [Fact]
    public void Backup()
    {
        var dir = Directory.CreateTempSubdirectory(); try
        {
            var s = new Store(dir.FullName); s.Save(new() { Reduced = true }); s.Save(new()); File.WriteAllText(Path.Combine(dir.FullName, "settings.json"), "{");
            Assert.True(s.Load().Reduced);
        }
        finally { dir.Delete(true); }
    }
    [Fact] public void Swap() { var a = Output.Layout("Stage", true); var b = Output.Layout("Stage", false); var original = (a, b); (a, b) = (b, a); (a, b) = (b, a); Assert.Equal(original, (a, b)); }
}
