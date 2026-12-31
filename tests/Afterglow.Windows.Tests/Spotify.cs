namespace Afterglow;

public class LiveFact : FactAttribute
{
    public LiveFact() { if (Environment.GetEnvironmentVariable("AFTERGLOW_CHECK_SPOTIFY") != "1") Skip = "Opt in to read the current Spotify song."; }
}
public class SpotifyCheck
{
    [LiveFact]
    public async Task CurrentSong()
    {
        using var s = new Sessions();
        State state = new();
        s.Changed += x => state = x;
        await s.Poll();
        Assert.True(state.Player == "Spotify", "Spotify session missing");
        Assert.NotNull(state.Track);
        Assert.NotNull(state.Sample);
        var track = state.Track!;
        var clock = new PlaybackClock();
        clock.Apply(state.Sample!, Time.Now);
        using var token = new CancellationTokenSource(TimeSpan.FromSeconds(20));
        var lookup = new AutomaticLyrics();
        var result = await lookup.Resolve(track, Catalogue.Automatic, 6500, token.Token);
        Console.WriteLine($"Spotify playing={state.Playing}, {result.Status}, timing={result.Document?.Quality}, lines={result.Document?.Lines.Length}, words={result.Document?.Lines.Sum(l => l.Words.Length)}");
        Assert.NotNull(result.Document);
        for (int i = 0; i < 14; i++)
        {
            await Task.Delay(1050);
            await s.Poll();
            if (state.Track?.Key != track.Key) break;
            Assert.NotNull(state.Sample);
            var packet = state.Sample!;
            clock.Apply(packet, Time.Now);
            var ms = clock.Read(Time.Now)!.Value;
            var error = ms - packet.Position - (packet.Playing ? packet.Age * packet.Rate : 0);
            Console.WriteLine($"sample age {packet.Age:F0} ms, residual {error:F0} ms, active={result.Document!.Active(ms).Any()}");
        }
    }
}
