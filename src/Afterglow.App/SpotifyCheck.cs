namespace Afterglow;

static partial class Program
{
    static int CheckSpotify(Application app, bool aura)
    {
        app.Startup += async (_, _) =>
        {
            var lines = new List<string>();
            int result = 1;
            try
            {
                var prefs = new Store(Data).Load();
                using var engine = new Engine(prefs, Data);
                engine.Configure();
                await engine.Media.Poll();
                if (engine.Session.Player != "Spotify") lines.Add("No selected Spotify session");
                else
                {
                    var start = Time.Now;
                    while (Time.Now - start < 18000 && engine.Document.Lines.Length == 0)
                    {
                        await Task.Delay(250); await engine.Media.Poll();
                        if (!engine.LyricStatus.StartsWith("Finding") && engine.Document.Lines.Length == 0) break;
                    }
                    using var types = new Types();
                    var view = new Surface(types);
                    for (int i = 0; i < 25 && engine.Cover == null; i++) { await Task.Delay(200); await engine.Media.Poll(); }
                    for (int i = 0; i < 95 && engine.FetchingArt; i++) await Task.Delay(250);
                    lines.Add($"Artwork {engine.OriginalResolution} to {engine.Cover?.Resolution} px · {engine.ArtStatus} · {engine.LookupInfo} · album {!string.IsNullOrEmpty(engine.Session.Track?.Album)}");
                    var frame = engine.Tick(Time.Now, false);
                    lines.Add($"Art loaded {frame.Art != null}, mode {prefs.Visual.Mode}, motion {prefs.Visual.Motion}, background {prefs.Screens.Values.FirstOrDefault()?.Background}");
                    var h = Harmony.From(frame.Palette);
                    lines.Add($"Palette {h.Key.HexCode()} · {h.Accent.HexCode()} · {h.Light.HexCode()}");
                    lines.Add($"Spotify · {engine.Session.Status} · {engine.LyricStatus}");
                    lines.Add($"Lines {frame.Doc.Lines.Length}, timed groups {frame.Doc.Lines.Sum(l => l.Words.Length)}, active lines {frame.Doc.Active(frame.Ms).Count()}");
                    if (frame.Doc.Lines.Length > 0 && engine.Position != null)
                    {
                        var output = new Output { Background = "Cover", Clock = false };
                        var look = prefs.Visual with { Lyrics = true };
                        var first = frame.Doc.Lines.First(l => !string.IsNullOrWhiteSpace(l.Text));
                        view.Set(frame, look, output);
                        Review.Render(view, 960, 600);
                        if (frame.Art != null)
                        {
                            var artOnly = new Surface(types);
                            artOnly.Set(frame with { ArtMix = 1 }, look with { Lyrics = false, Glow = false }, output);
                            var image = Review.Render(artOnly, 320, 200);
                            byte[] buf = new byte[320 * 200 * 4];
                            image.CopyPixels(buf, 320 * 4, 0);
                            bool visible = Enumerable.Range(0, 320 * 200).Any(i => buf[4*i] + buf[4*i+1] + buf[4*i+2] > 32);
                            lines.Add($"Cover pixels visible {visible}");
                        }
                        int drawn = 0;
                        foreach (var scene in Scenes.Names)
                        {
                            var sample = new Surface(types);
                            sample.Set(frame with { Ms = first.Start + 60, Jump = true }, look, output, scene);
                            Review.Render(sample, 960, 600); drawn++;
                        }
                        lines.Add($"Rendered {drawn} scenes in memory"); result = 0;
                        if (aura)
                        {
                            // Replay a short excerpt in memory without controlling the player.
                            var clip = new NotebookLight[72];
                            double cue = first.Words.Length == 0 ? first.Start : first.Words[0].Start;
                            for (int i = 0; i < clip.Length; i++)
                            {
                                var f = frame with { Ms = cue + 70 * i, Now = frame.Now + 70 * i,
                                    Phase = frame.Phase + (frame.Reduced ? 0 : i / 112d), ArtMix = 1 };
                                view.Set(f, look, output);
                                Review.Render(view, 640, 400);
                                clip[i] = Shell.NotebookFrame(f, look, view, .48);
                            }
                            lines.Add($"Aura clip · {clip.Count(x => x.Music.Word > 0)} frames with vocal accents · {clip.Select(x => x.Channel(0,11)).Distinct().Count()} distinct colors on first channel");
                            result = await Task.Run(() => CheckAura(clip));
                        }
                    }
                }
            }
            catch (Exception ex) { lines.Add(ex.GetType().Name); }
            File.WriteAllLines(Path.Combine(Data, "spotify-check.txt"), lines);
            app.Shutdown(result);
        };
        return app.Run();
    }
}
