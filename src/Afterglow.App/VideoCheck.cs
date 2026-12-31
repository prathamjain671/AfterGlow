namespace Afterglow;

static partial class Program
{
    static int CheckVideo(Application app)
    {
        app.Resources.MergedDictionaries.Add(new ResourceDictionary { Source = new Uri("/AfterGlow;component/Theme.xaml", UriKind.Relative) });
        app.Startup += async (_, _) =>
        {
            int result = 1;
            var log = new List<string>();
            var prefs = new Prefs { Capture = "Off" };
            var shell = new Shell(new Store(Data), prefs, false, true);
            app.MainWindow = shell;
            try
            {
                var screen = Forms.Screen.PrimaryScreen!;
                var target = new Target("test", "test", true, 60, false);
                prefs.Screens[target.Key] = new Output { Enabled = true, Background = "Cover", Clock = false };
                shell.E.Session = new State(Player: "Spotify");
                using var host = new Host(shell, screen, target) { Dedicated = true, Active = true };
                await host.TestVideo(log);
                result = 0;
            }
            catch (Exception ex) { log.Add(ex.ToString()); }
            File.WriteAllLines(Path.Combine(Data, "video-check.txt"), log);
            shell.Exit(result);
        };
        return app.Run();
    }
}

sealed partial class Host
{
    // Exercise the real compositor and controls offscreen. No frame capture or player commands.
    internal async Task TestVideo(List<string> log)
    {
        testBounds = new System.Drawing.Rectangle(Forms.SystemInformation.VirtualScreen.Left - 1500, 0, 1280, 800);
        CreateCinema();
        main!.Set(Demo.At(4050,owner.E.Fixture),owner.P.Visual,O,"Star Chart");
        await Task.Delay(180);
        void Click() => toggle!.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
        if (toggle!.ActualWidth != 36 || toggle.TranslatePoint(new(), scene!).X < scene!.ActualWidth * .75)
            throw new InvalidOperationException("Cinema toggle layout");
        Click();
        if (live == null || picker == null) throw new InvalidOperationException("Open a restored Spotify desktop window.");
        log.Add($"Connected to Spotify · {live.Full.Width} × {live.Full.Height} · picker opened");
        await Task.Delay(120);
        var box = Dip(previewArea);
        FinishSelection(new(box.Left + box.Width * .77, box.Top + box.Height * .12),
            new(box.Left + box.Width * .94, box.Top + box.Height * .68));
        await Task.Delay(340);
        if (picker != null || main.OutsideVideo == null || live?.Available != true || overlay?.IsVisible != true ||
            owner.P.SpotifyVideo == null || main.Scenes.Focus.IsEmpty) throw new InvalidOperationException("Video composition");
        log.Add("Cropped DWM preview, foreground lyrics and mask active");
        Click();
        if (main.OutsideVideo != null || live != null || cinema?.Content != scene) throw new InvalidOperationException("Return to artwork");
        Click();
        if (main.OutsideVideo == null || picker != null) throw new InvalidOperationException("Restore saved framing");
        ToggleVideo(true);
        if (picker == null) throw new InvalidOperationException("Reframe");
        StopVideo();
        Click();
        owner.E.Session = new();
        CheckVideo();
        if (live != null || overlay != null || main.OutsideVideo != null) throw new InvalidOperationException("Player fallback");
        Click();
        if (live != null || hint == null) throw new InvalidOperationException("No player");
        owner.E.Session = new State(Player: "Spotify");
        Click();
        if (live == null) throw new InvalidOperationException("Reconnect");
        CloseCinema();
        if (live != null || overlay != null || toggle != null) throw new InvalidOperationException("Disposal");
        log.Add("PASS · artwork, saved frame, reframe, cancel, session loss, unavailable, reconnect, exit");
    }
}
