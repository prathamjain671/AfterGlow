using Windows.Media.Control;
using Windows.Media.Core;
using Windows.Media.Playback;
using Windows.Storage;
namespace Afterglow;

public sealed class LocalMediaFact : FactAttribute
{
    public LocalMediaFact() { if (Environment.GetEnvironmentVariable("AFTERGLOW_MUTED_TEST") != "1") Skip = "Opt in to the muted Windows player fixture."; }
}
public class SessionFixture
{
    [LocalMediaFact]
    [Trait("Category", "LocalMedia")]
    public async Task MutedLocalIntegration()
    {

        var manager = await GlobalSystemMediaTransportControlsSessionManager.RequestAsync();
        Assert.Empty(manager.GetSessions());
        var folder = Directory.CreateTempSubdirectory("AfterglowMuted");
        try
        {
            Calibration.Write(folder.FullName);
            var file = await StorageFile.GetFileFromPathAsync(Path.Combine(folder.FullName, "calibration.wav"));
            using var source = MediaSource.CreateFromStorageFile(file);
            var item = new MediaPlaybackItem(source);
            var tags = item.GetDisplayProperties(); tags.Type = Windows.Media.MediaPlaybackType.Music;
            tags.MusicProperties.Title = "Window Seat"; tags.MusicProperties.Artist = "Afterglow Demo";
            item.ApplyDisplayProperties(tags);
            using var player = new MediaPlayer { IsMuted = true, Volume = 0, AutoPlay = false };
            player.Source = item;
            Assert.True(player.IsMuted); Assert.Equal(0, player.Volume);
            player.Play();
            using var media = new Sessions();
            State state = new(); media.Changed += s => state = s;
            try
            {
                for (int i = 0; i < 40; i++)
                {
                    await Task.Delay(200); await media.Poll();
                    foreach (var s in manager.GetSessions())
                    {
                        var props = await s.TryGetMediaPropertiesAsync();
                        if (props?.Title == "Window Seat" && props.Artist == "Afterglow Demo" && media.Pin == "")
                        {
                            media.Pin = s.SourceAppUserModelId; media.Refresh();
                        }
                    }
                    if (state.Track?.Title == "Window Seat" && state.Playing && state.Sample?.Position > 0) break;
                }
                Console.WriteLine($"local fixture · {player.PlaybackSession.PlaybackState} · {manager.GetSessions().Count} sessions · {state.Status} · duration {state.Track?.Duration} · position {state.Sample?.Position} · seek {state.Seek} toggle {state.Toggle}");
                Assert.Equal("Window Seat", state.Track?.Title); Assert.Equal("Afterglow Demo", state.Track?.Artist);
                Assert.True(state.Playing); Assert.NotNull(state.Sample); Assert.InRange(state.Track!.Duration, 28950, 29050);
                var clock = new PlaybackClock(); clock.Apply(state.Sample, Time.Now);
                var lyric = Parse.Read(await File.ReadAllTextAsync(Path.Combine(folder.FullName, "calibration.lrc")), ".lrc");
                await Task.Delay(500); Assert.NotEmpty(lyric.Active(clock.Read(Time.Now)!.Value));
                Assert.True(state.Toggle); Assert.True(state.Seek);
                Assert.True(await media.Command("toggle")); await Task.Delay(550); await media.Poll(); Assert.False(state.Playing);
                Assert.Equal(MediaPlaybackState.Paused, player.PlaybackSession.PlaybackState);
                Assert.True(await media.Command("seek", 12000)); await Task.Delay(400); Assert.True(await media.Command("toggle")); await Task.Delay(850);
                media.Refresh(); await media.Poll(); Assert.True(state.Playing); Assert.InRange(state.Sample!.Position, 11500, 15000);
                Console.WriteLine($"resumed position {state.Sample!.Position}");
            }
            finally { player.Pause(); player.Source = null; }
        }
        finally { try { folder.Delete(true); } catch (IOException) { } }
    }
}
