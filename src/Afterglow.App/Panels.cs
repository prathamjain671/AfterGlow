namespace Afterglow;

partial class Shell
{
    int displayIndex;
    void DisplayPanel()
    {
        if (hosts.Count == 0) { Info("Waiting for a display"); return; }
        var virtualScreen = Forms.SystemInformation.VirtualScreen;
        Add(Check("Cinema on second screen", P.SecondCinema, ToggleSecond));
        Info("On an extended desktop, keep the main screen free of lyrics and open cover art, lyrics and lighting on the other screen during playback.");
        var map = new Canvas { Height = 101, Background = Paint.B("#101114") };
        double scale = Math.Min(245d / virtualScreen.Width, 87d / virtualScreen.Height);
        displayIndex = Math.Clamp(displayIndex, 0, hosts.Count - 1);
        for (int i = 0; i < hosts.Count; i++)
        {
            var h = hosts[i]; var b = h.Screen.Bounds; int idx = i;
            var button = Btn((i + 1).ToString(), () => { displayIndex = idx; ChangeTab(2); }, idx == displayIndex);
            button.Width = Math.Max(24, b.Width * scale - 6); button.Height = Math.Max(24, b.Height * scale - 6);
            Canvas.SetLeft(button, 8 + (b.Left - virtualScreen.Left) * scale); Canvas.SetTop(button, 4 + (b.Top - virtualScreen.Top) * scale); map.Children.Add(button);
        }
        Add(map); var host = hosts[displayIndex]; var o = host.O; Info(host.Name);
        if (host.Target.Mirrored) Info("Windows is mirroring this display. Select Extend in Windows for separate roles.");
        if (hosts.Count == 1) Info("One desktop is connected. Paired layouts need Extend.");
        void Layout(string name)
        {
            undoScreens = P.Screens.ToDictionary(k => k.Key, k => k.Value with { });
            if (name == "Swap screens" && hosts.Count >= 2)
            {
                string a = hosts[0].Target.Key, b = hosts[1].Target.Key; (P.Screens[a], P.Screens[b]) = (P.Screens[b], P.Screens[a]);
            }
            else if (name != "Custom") foreach (var h in hosts) P.Screens[h.Target.Key] = Output.Layout(name, h.Target.Internal);
            ChangeTab(2); Save();
        }
        var layouts = Row(); foreach (string name in new[] { "Paired", "Stage", "Reverse", "Work", "Custom", "Swap screens" })
        {
            var b = Btn(name, () => Layout(name)); b.IsEnabled = hosts.Count > 1 || name == "Custom"; layouts.Children.Add(b);
        }
        Add(layouts, Row(Btn("Identify", Identify), Btn("Test layout", () =>
        {
            Deadline = Time.Now + 15000; E.Hidden = false;
            dismissed = true; foreach (var h in hosts) { h.Dedicated = h.BlackView = false; h.CloseCinema(); h.Active = h.O.Enabled && h.O.Background != "Desktop"; }
            Watch(); Draw(true);
        }, true), Btn("Revert", Revert)));
        Add(Check("Link styles", P.Linked, x => { P.Linked = x; Save(); }), Check("Enable this screen", o.Enabled, x => { o.Enabled = x; Save(); Menu(); }),
         Pick("Background", ["Desktop", "Black", "Cover"], o.Background, x => { o.Background = x; Save(); }),
         Row(Check("Rim", o.Rim, x => { o.Rim = x; Save(); }), Check("Lyrics", o.Words, x => { o.Words = x; Save(); }), Check("Clock", o.Clock, x => { o.Clock = x; Save(); })),
         Check("Cinema destination", o.Destination, x => { o.Destination = x; Save(); }), Check("Show transport controls", o.Controls, x => { o.Controls = x; host.CloseCinema(); Save(); }),
         Row(Btn("Open here", () => { if (o.Background == "Desktop") o.Background = P.Visual.Back; o.Enabled = host.Active = true; E.Hidden = false; Draw(true); }), Btn("Close here", () => ExitCinema(host)), Btn("Exit all Cinema", () => ExitCinema())));
        Section("Screen adjustments");
        Info("For a custom lyric area, turn off Use full desktop for lyrics, then resize and drag in the preview.");
        Add(Pick("Screen style", Scenes.Names, o.Style, x => { o.Style = x; Save(); }), Dock(Pick("Frame limit", ["30", "60"], o.Fps.ToString(), x => { o.Fps = int.Parse(x); Save(); }), Text("Frame limit")),
        Slide("Brightness", o.Bright, .1, 1, x => { o.Bright = x; Save(); }), Slide("Halo strength", o.Halo, 0, 2, x => { o.Halo = x; Save(); }), Slide("Font scale", o.Scale, .5, 2, x => { o.Scale = x; Save(); }),
        Check("Use full desktop for lyrics", P.Visual.Roam, x => { P.Visual.Roam = x; Save(); }),
        Slide("Desktop width", o.Width, .25, 1, x => { o.Width = x; Save(); }), Slide("Desktop height", o.Height, .15, .9, x => { o.Height = x; Save(); }),
        Check("Drag in preview to position text", edit, x => { edit = x; Draw(true); }), Btn("Reset position", () => { o.X = .5; o.Y = .74; Save(); }),
        Btn("Fullscreen exceptions", () => Prompt("Allowed process names, separated by commas", o.Exceptions, s => { o.Exceptions = s; Save(); })));
        Info("Allow individual games or presentations by process name. Exclusive fullscreen can prevent overlays.");
    }
    async void Identify()
    {
        var windows = new List<Glass>(); int i = 0;
        foreach (var h in hosts)
        {
            var b = h.Screen.Bounds; var glass = new Glass { Content = Box(Text("  " + (++i) + "  ", 55, "#FFBA98", true)) }; windows.Add(glass);
            glass.Place(b.Left + b.Width / 2 - 90, b.Top + b.Height / 2 - 70, 180, 140);
        }
        await Task.Delay(2200); foreach (var w in windows) w.Close();
    }
    void Preferences()
    {
        Section("Media session");
        var sources = E.Session.Sources ?? [];
        Add(Pick("Session", new[] { "Automatic" }.Concat(sources.Select(s => s.Id)), P.Source == "" ? "Automatic" : P.Source, x => { P.Source = x == "Automatic" ? "" : x; E.Configure(); Save(); }),
         Btn("Refresh sessions", () => { E.Configure(); ChangeTab(3); }));
        if (P.Source != "") Add(Pick("Player alias", ["Unassigned", "Spotify", "Apple Music"], P.Aliases.GetValueOrDefault(P.Source, "Unassigned"), x => { if (x == "Unassigned") P.Aliases.Remove(P.Source); else P.Aliases[P.Source] = x; E.Configure(); Save(); }));
        Add(Slide("Clock tolerance · " + E.Session.Player, P.Corrections.GetValueOrDefault(E.Session.Player, 1), .5, 1.5, x => { P.Corrections[E.Session.Player] = x; Save(); }));
        Section("Audio analysis");
        Add(Pick("Capture mode", ["Selected player", "All sound on this output", "Off"], P.Capture, x => { P.Capture = x; E.Audio.Retry(); Save(); }));
        Info("Selected player uses render loopback. All sound includes other apps and notifications. Audio stays in memory.");
        var devices = E.Audio.Devices;
        var labels = devices.Select((d, i) => (i + 1) + " · " + d.Name).ToArray();
        Add(Pick("Output", new[] { "Default output" }.Concat(labels), labels.ElementAtOrDefault(Array.FindIndex(devices, x => x.Id == P.Device)) ?? "Default output", x => { int i = Array.IndexOf(labels, x); P.Device = i < 0 ? "" : devices[i].Id; E.Audio.Retry(); Save(); }));
        Add(Pick("Audio process", new[] { "Automatic" }.Concat(E.Audio.Processes.Select(x => x.ToString())), E.ProcessId == 0 ? "Automatic" : E.ProcessId.ToString(), x => { E.ProcessId = uint.TryParse(x, out uint pid) ? pid : 0; Save(); }));
        Info(E.Audio.Status + " · " + E.Audio.Output);
        Add(Slide("Sensitivity", P.Sensitivity, .1, 2, x => { P.Sensitivity = x; Save(); }), Check("Enable system volume in compact player", P.SystemVolume, x => { P.SystemVolume = x; Save(); }));
        Section("Cover quality");
        Add(Check("Find HD Spotify covers", P.HdCovers, x => { E.SetHd(x); Save(); }));
        Info("MusicBrainz receives artist and album or song. Cover Art Archive supplies the image. TheAudioDB can also search by artist and album. The match is checked on this PC. Local files only disables this.");
        Section("Playback and power");
        Add(Check("Always-on ambient light", P.Ambient, x => { P.Ambient = x; Save(); }), Check("Reduced motion", P.Reduced, x => { P.Reduced = x; Save(); }),
        Check("Stay awake during playback", P.Awake, x => { P.Awake = x; Save(); }), Check("Fit cover over soft backdrop", P.Visual.Fit, x => { P.Visual.Fit = x; Save(); }),
        Check("Show date with clock", P.Visual.Date, x => { P.Visual.Date = x; Save(); }));
        Section("Shortcuts");
        Info("Ctrl + Alt + Shift and the chosen key. Select Off to disable.");
        foreach (string name in new[] { "Hide", "Glow", "Lyrics", "Cinema" })
        {
            var keys = new[] { "Off" }.Concat(Enumerable.Range(65, 26).Select(i => ((char)i).ToString()));
            Add(Dock(Pick(name, keys, P.Keys.GetValueOrDefault(name, "") is { Length: > 0 } s ? s : "Off", x => { P.Keys[name] = x == "Off" ? "" : x; Hotkeys(); Save(); }), Text(name)));
        }
        Add(Btn("Diagnostics", Diagnostics), Btn("Clear lyrics cache", () => { E.ClearCache(); E.Message = "Cache cleared"; }),
         Btn("Restore defaults", () =>
         {
             if (MessageBox.Show("Reset preferences and presets? Local lyric files will remain.", "AfterGlow", MessageBoxButton.OKCancel) != MessageBoxResult.OK) return;
             ExitCinema(); E.P = new(); E.Configure(); E.Reload(); Reconcile(); Hotkeys(); Menu(); Apply("After Hours");
         }));
    }
    void Diagnostics()
    {
        var info = Text("", 13); var w = Dialog("Diagnostics", Stack(info, Btn("Copy redacted report", () => { try { Clipboard.SetText(Report()); } catch { E.Message = "Clipboard unavailable"; } }), Btn("Resync clock", E.Resync)), 485, 500);
        string Report()
        {
            string player = E.Session.Player is "Spotify" or "Apple Music" ? E.Session.Player : "Other / none";
            return $"AfterGlow {typeof(Program).Assembly.GetName().Version?.ToString(3)}  ·  {Environment.OSVersion.Version}\n{player}  ·  {E.Session.Status}\nTimeline {(E.Position.HasValue ? "available" : "unavailable")}   Sample age {E.Clock.Age(Time.Now):0} ms   Drift {E.Clock.Drift:0} ms\n{P.Capture}   {E.Audio.Status}   Signal {E.Audio.Latest.Level:P0}\nArt {(E.Cover == null ? "missing" : $"{E.ArtStatus} {E.Cover.Resolution}px")}  ·  {E.LyricStatus}\nASUS · {AuraStatus}\n{hosts.Count} display(s)  ·  {frequency:0.0} scheduled fps  ·  {dropped} late ticks\n" + string.Join("\n", hosts.Select(h => $"{h.Screen.Bounds.Width}×{h.Screen.Bounds.Height} {h.Target.Hz} Hz · {h.Frames} frames · {h.Drops} late")) + "\n" + collisions;
        }
        void Tick() => info.Text = Report() + "\n\nOutput   " + E.Audio.Output + "\nSelected   " + E.Session.Track?.Source + "\n\nA missing timeline prevents automatic sync. Line timing highlights complete phrases. If player audio is unavailable, check the output and audio process in Preferences.";
        Tick(); var timer = new DispatcherTimer { Interval = TimeSpan.FromSeconds(1) }; timer.Tick += (_, _) => Tick(); timer.Start(); w.Closed += (_, _) => timer.Stop(); w.Show();
    }
}
