namespace Afterglow;

partial class Shell
{
    Surface preview = null!; Surface? strip;
    Output previewOutput = new() { Background = "Cover", Clock = false }, stripOutput = new() { Background = "Black", Words = false, Clock = false };
    ComboBox bg = null!; Grid root = null!; StackPanel panel = null!; Button hide = null!, spotify = null!, apple = null!, pin = null!, mode = null!;
    Transport player = null!;
    TextBlock status = null!, styleLabel = null!, notice = null!;
    readonly List<Button> tabs = [];
    readonly List<Button> thumbs = [];
    Surface? hover; string hoverName = ""; readonly Look hoverLook = new() { Glow = false, AutoAccent = false }; readonly Output hoverOut = new() { Clock = false, Background = "Black" };
    string selection = "Conversation";
    int tab;
    bool edit;
    public void Build()
    {
        selection = P.Visual.Style;
        preview = new Surface(Types) { Preview = true };
        player = new Transport(E);
        root = new Grid { Background = Background, Margin = new(19, 10, 19, 14) };
        root.RowDefinitions.Add(new() { Height = GridLength.Auto }); root.RowDefinitions.Add(new());
        root.RowDefinitions.Add(new() { Height = GridLength.Auto });
        var heading = Text("✦  AfterGlow", 23, "#FFBF9D", true);
        spotify = Btn("Spotify", Diagnostics); apple = Btn("Apple Music", Diagnostics);
        var top = Dock(Row(spotify, apple, Btn("Compact", Mini), Btn("Cinema", Cinema, true)), heading);
        top.Margin = new(0, 0, 0, 11); root.Children.Add(top);
        var body = new Grid(); body.ColumnDefinitions.Add(new()); body.ColumnDefinitions.Add(new() { Width = new(329) });
        Grid.SetRow(body, 1); root.Children.Add(body);
        var left = new Grid { Margin = new(0, 0, 15, 0) }; body.Children.Add(left);
        left.RowDefinitions.Add(new()); left.RowDefinitions.Add(new() { Height = GridLength.Auto });
        var stage = new Border { CornerRadius = new(12), Background = Brushes.Black, Child = preview, ClipToBounds = true, MinHeight = 100 };
        stage.MouseLeftButtonDown += (_, a) => { if (edit) { stage.CaptureMouse(); Move(a.GetPosition(stage)); } };
        stage.MouseMove += (_, a) => { if (edit && stage.IsMouseCaptured) Move(a.GetPosition(stage)); };
        stage.MouseLeftButtonUp += (_, _) => stage.ReleaseMouseCapture();
        void Move(Point p)
        {
            if (hosts.Count == 0) return; var output = hosts[Math.Clamp(displayIndex, 0, hosts.Count - 1)].O;
            output.X = Math.Clamp(p.X / stage.ActualWidth, 0, 1); output.Y = Math.Clamp(p.Y / stage.ActualHeight, 0, 1); Save();
        }
        left.Children.Add(stage);
        styleLabel = Text(selection, 16, "#F5F6FA", true);
        pin = Btn("Pin", () => { if (!P.Pins.Add(selection)) P.Pins.Remove(selection); Menu(); UpdateSelection(); Save(); });
        mode = Btn(E.SampleMode ? "Sample" : "Live", () => Use(!E.SampleMode, false));
        bg = Pick("Preview background", ["Black", "Cover", "Desktop"], previewOutput.Background, s => { previewOutput.Background = s; Draw(true); });
        var pick = Dock(Row(mode, bg), Row(Btn("‹", () => Step(-1)), styleLabel, Btn("›", () => Step(1)), Btn("Select", SelectStyle), pin));
        var gallery = new UniformGrid { Columns = 5, Rows = 2, Margin = new(0, 3, 0, 8) };
        foreach (var name in Scenes.Names)
        {
            var thumb = new Surface(Types) { Preview = true, Mini = true, Height = 40 };
            var v = new Look { Style = name, Glow = false, AutoAccent = false };
            thumb.Set(Demo.At(name == "Conversation" ? 5650 : name == "Icon Lens" ? 3400 : 11900, E.Fixture), v, new() { Background = "Black", Clock = false });
            var b = Btn(name, () => { selection = name; UpdateSelection(); Draw(true); });
            var label = Text(name, 11, "#E1DFE9", true); label.HorizontalAlignment = HorizontalAlignment.Center; label.TextWrapping = TextWrapping.NoWrap;
            b.Content = Stack(thumb, label); b.Padding = new(3); b.HorizontalContentAlignment = HorizontalAlignment.Stretch;
            thumb.Width = 84; b.SizeChanged += (_, _) => thumb.Width = Math.Max(22, b.ActualWidth - 10);
            b.MouseEnter += (_, _) => { hover = thumb; hoverName = name; };
            b.MouseLeave += (_, _) => { hover = null; thumb.Set(Demo.At(name == "Conversation" ? 5650 : name == "Icon Lens" ? 3400 : 11900, E.Fixture), v, hoverOut); };
            gallery.Children.Add(b); thumbs.Add(b);
        }
        var below = Stack(pick, gallery, Box(player.View, 9)); below.Margin = new(0, 8, 0, 0); Grid.SetRow(below, 1); left.Children.Add(below);
        var side = new DockPanel(); var head = new UniformGrid { Columns = 4, Rows = 1 };
        foreach (string name in new[] { "Lighting", "Lyrics", "Displays", "Preferences" })
        {
            int idx = tabs.Count; var btn = Btn(name, () => ChangeTab(idx)); btn.FontSize = 11; btn.Padding = new(1, 8, 1, 8); btn.Margin = new(1); head.Children.Add(btn); tabs.Add(btn);
        }
        DockPanel.SetDock(head, System.Windows.Controls.Dock.Top); side.Children.Add(head);
        panel = new StackPanel { Margin = new(0, 10, 3, 2) }; side.Children.Add(Scroll(panel)); var container = Box(side, 11); Grid.SetColumn(container, 1); body.Children.Add(container);
        status = Text("", 12, Soft); notice = Text("", 12, "#FFBF9D");
        hide = Btn("Hide everything", HideAll);
        var footer = Dock(Row(Btn("Try preview", () => Use(true, true)), Btn("Use live music", () => Use(false, true), true), hide), Stack(status, notice));
        footer.Margin = new(0, 9, 0, 0); Grid.SetRow(footer, 2); root.Children.Add(footer);
        Content = root; UpdateSelection(); ChangeTab(0);
        PreviewKeyDown += (_, a) => { if (a.Key == Key.Escape) { edit = false; ExitCinema(); ChangeTab(tab); } };
        SizeChanged += (_, _) => { below.MaxHeight = Math.Max(225, ActualHeight * .47); gallery.Visibility = ActualHeight < 645 ? Visibility.Collapsed : Visibility.Visible; body.ColumnDefinitions[1].Width = new(ActualWidth < 920 ? 295 : 329); };
    }
    void Use(bool sample, bool launch)
    {
        E.First = false; E.SampleMode = sample; if (launch || !sample) { E.DemoMode = sample; E.Hidden = false; if (!sample) { E.Configure(); E.Resync(); } }
        if (launch && sample) { E.EnterDemo(); E.DemoStart = Time.Now - 3200; }
        mode.Content = sample ? "Sample" : "Live"; Watch(); Draw(true);
    }
    void Step(int n) { selection = Scenes.Names[(Array.IndexOf(Scenes.Names, selection) + n + 10) % 10]; UpdateSelection(); Draw(true); }
    void SelectStyle() { P.Visual.Style = selection; UpdateSelection(); Save(); }
    void UpdateSelection()
    {
        styleLabel.Text = selection; pin.Content = P.Pins.Contains(selection) ? "Unpin" : "Pin";
        for (int i = 0; i < thumbs.Count; i++) thumbs[i].Background = Paint.B(selection == Scenes.Names[i] ? "#955E52" : "#202127");
    }
    void RefreshShell()
    {
        if (tab == 0 && auraMessage != null) auraMessage.Text = AuraStatus;
        player.Refresh(); if (tab == 1 && lyricsNow != null) lyricsNow.Text = E.LyricStatus; mode.Content = E.SampleMode ? "Sample" : "Live";
        string Label(string name)
        {
            var s = E.Session.Sources?.FirstOrDefault(x => x.Name == name);
            return name + "   " + (s == null ? "○  Offline" : s.Playing ? "●  Playing" : "●  Paused");
        }
        spotify.Content = Label("Spotify"); apple.Content = Label("Apple Music");
        status.Text = E.DemoMode ? "Offline preview  ·  Original artwork and timed words" : E.Session.Status + "   /   " + E.LyricStatus;
        notice.Text = collisions + E.Message + (E.Hidden ? "   Visuals hidden" : ""); notice.Visibility = notice.Text.Trim() == "" ? Visibility.Collapsed : Visibility.Visible;
        hide.Content = E.Hidden ? "Restore" : "Hide everything";
    }
    public void ChangeTab(int index)
    {
        tab = index; if (tab != 2) edit = false; panel.Children.Clear(); strip = null;
        for (int i = 0; i < tabs.Count; i++) tabs[i].Background = Paint.B(tab == i ? "#66433C" : "#25272E");
        if (tab == 0) Lighting(); else if (tab == 1) LyricPanel(); else if (tab == 2) DisplayPanel(); else Preferences();
        Draw(true);
    }
    void Add(params UIElement[] elements) { foreach (var e in elements) panel.Children.Add(e); }
    void Section(string title) { var b = Text(title, 15, "#F5F6FA", true); b.Margin = new(5, 13, 5, 5); Add(b); }
    void Info(string s) => Add(Text(s, 12, Soft));
    string preset = "After Hours";
    public void Apply(string name)
    {
        if (!P.Presets.TryGetValue(name, out var v)) return;
        undo = P.Visual with { }; P.Visual = P.WithMusic(v); preset = name; selection = v.Style; previewOutput.Background = P.Visual.Back; bg.SelectedItem = P.Visual.Back;
        foreach (var h in hosts) h.CloseCinema();
        UpdateSelection(); ChangeTab(tab); Menu(); Save();
    }
    void Lighting()
    {
        var v = P.Visual;
        Add(Dock(Btn("Undo", () => { if (undo != null) { P.Visual = P.WithMusic(undo); undo = null; selection = P.Visual.Style; UpdateSelection(); ChangeTab(0); Save(); } }), Pick("Visual preset", P.Presets.Keys, preset, Apply)));
        Info(P.SpotifyLyrics == Catalogue.Disabled ? "Spotify online lyrics off · change in Lyrics" : "Spotify lyrics sync automatically. Only song details are shared. Audio stays on this PC.");
        Add(Row(Check("Rim light", v.Glow, x => { v.Glow = x; Save(); }), Check("Lyrics", v.Lyrics, x => { v.Lyrics = x; Save(); }), Btn("Black view", () => CinemaView(true))));
        strip = new Surface(Types) { Preview = true, Height = 55 };
        Add(strip);
        AuraPanel();
        Add(Check("Follow song · light and lyrics", P.FollowSong, x =>
        {
            P.FollowSong = x; P.Visual = P.WithMusic(v); ChangeTab(0); Save();
        }));
        if (P.FollowSong)
        {
            Info("The cover supplies one to three colours. Grayscale covers get a fresh tint. Turn off to use manual colours.");
            Add(Slide("Glow spread", v.Halo, 0, 72, x => { v.Halo = x; Save(); }, 1),
                Slide("Light intensity", v.Opacity, 0, 1, x => { v.Opacity = x; Save(); }),
                Slide("Music response", v.Reaction, 0, 1, x => { v.Reaction = x; Save(); }),
                Slide("Speed", v.Speed, .1, 3, x => { v.Speed = x; Save(); }, .05),
                Slide("Corner radius   ·   DIP", v.Radius, 0, 100, x => { v.Radius = x; Save(); }, 1),
                Slide("Core   ·   DIP", v.Core, .5, 8, x => { v.Core = x; Save(); }, .1));
        }
        else
        {
        Button Swatch(bool first)
        {
            string hex = first ? v.A : v.B;
            var b = Btn(hex, () => { Wheel(hex, s => { if (first) v.A = s; else v.B = s; v.Mode = "Duo"; Save(); }); ChangeTab(0); });
            b.Background = Paint.B(hex); b.Foreground = Lab.Hex(hex).L > .68 ? Brushes.Black : Brushes.White; return b;
        }
        Add(Row(Swatch(true), Swatch(false), Btn("⇄", () => { (v.A, v.B) = (v.B, v.A); ChangeTab(0); Save(); }), Btn("Reset", () => { v.A = "#67D7EF"; v.B = "#9575FF"; v.BrightA = v.BrightB = v.AlphaA = v.AlphaB = 1; ChangeTab(0); Save(); })));
        Add(Dock(Btn("Follow cover", () => { P.FollowSong = true; v.Mode = "Auto"; v.AutoAccent = true; v.Motion = "Music"; v.Arc = false; ChangeTab(0); Save(); }), Pick("Colour mode", ["Auto", "Single", "Duo", "Dark Arc"], v.Mode, x => { v.Mode = x; Save(); })));
        Add(Slide("Thickness   ·   DIP", v.Core, .5, 8, x => { v.Core = x; Save(); }, .5), Slide("Corner radius   ·   DIP", v.Radius, 0, 100, x => { v.Radius = x; Save(); }, 1), Slide("Glow   ·   DIP", v.Halo, 0, 72, x => { v.Halo = x; Save(); }, 1), Slide("Audio response", v.Reaction, 0, 1, x => { v.Reaction = x; Save(); }), Slide("Opacity", v.Opacity, 0, 1, x => { v.Opacity = x; Save(); }));
        Section("Motion");
        Add(Pick("Motion", ["Music", "Drift", "Idle", "Still", "Off", "Reel pace"], v.Motion, x => { v.Motion = x; Save(); }), Slide("Speed", v.Speed, .1, 3, x => { v.Speed = x; Save(); }, .05),
         Row(Check("Reverse", v.Reverse, x => { v.Reverse = x; Save(); }), Check("Dark arc", v.Arc, x => { v.Arc = x; Save(); })),
         Dock(Pick("Motion interval", ["2", "4", "8"], v.Beats.ToString(), x => { v.Beats = int.Parse(x); Save(); }), Text("Motion interval")));
        Section("Colour stops");
        Add(Slide("First brightness", v.BrightA, 0, 1.3, x => { v.BrightA = x; Save(); }), Slide("First opacity", v.AlphaA, 0, 1, x => { v.AlphaA = x; Save(); }), Slide("Second brightness", v.BrightB, 0, 1.3, x => { v.BrightB = x; Save(); }), Slide("Second opacity", v.AlphaB, 0, 1, x => { v.AlphaB = x; Save(); }));
        foreach (var (name, a, b, c) in new[] { ("Lemon", "#FFF3AC", "#E7B728", "#FFE782"), ("Silver", "#FAF8F1", "#A9B3C5", "#EEEFF4"), ("Amber arc", "#FFE5A1", "#000000", "#FFC66B"), ("Twilight", "#9B85FC", "#5466CE", "#E5D2FF"), ("Peach", "#FFF0D9", "#D78358", "#FFA498"), ("Sunset", "#FFA044", "#FA307E", "#FF8F89") })
        {
            var button = Btn(name, () => { v.Mode = "Duo"; v.A = a; v.B = b; v.Accent = c; v.AutoAccent = false; ChangeTab(0); Save(); });
            button.Foreground = Paint.B(a); Add(button);
        }
        }
        Section("Manage presets");
        void StoreAs(string suggested, Look look, bool rename = false) => Prompt("Preset name", suggested, name =>
        {
            if (name == "" || P.Presets.ContainsKey(name)) return;
            P.Presets[name] = look with { }; if (rename) P.Presets.Remove(preset); preset = name; Menu(); ChangeTab(0); Save();
        });
        Add(Row(Btn("Save as", () => StoreAs("", v)), Btn("Duplicate", () => StoreAs(preset + " copy", P.Presets.GetValueOrDefault(preset, v))), Btn("Rename", () => StoreAs(preset, P.Presets.GetValueOrDefault(preset, v), true)),
          Btn("Delete", () => { if (P.Presets.Count > 1) { P.Presets.Remove(preset); Apply(P.Presets.Keys.First()); } }),
          Btn("Restore presets", () => { foreach (var p in Look.Factory()) P.Presets[p.Key] = p.Value; Apply("After Hours"); })));
    }
    public void Mini()
    {
        if (compact != null) { compact.Close(); return; }
        mini = new(E, true); mini.Refresh();
        var p = Stack(mini.View, Check("Always on top", P.Top, x => { P.Top = x; compact!.Topmost = x; Save(); }));
        if (P.SystemVolume) p.Children.Add(Slide("System volume · default output", 0, 0, 1, x => { try { Audio.Volume((float)x); } catch { E.Message = "Volume unavailable"; } }));
        else p.Children.Add(Text("Volume off · enable system volume in Preferences", 11, Soft));
        compact = Dialog("Now playing", p, 393, 272); compact.Topmost = P.Top;
        if (P.MiniX is { } x && P.MiniY is { } y) { compact.WindowStartupLocation = WindowStartupLocation.Manual; compact.Left = Math.Clamp(x, SystemParameters.VirtualScreenLeft, SystemParameters.VirtualScreenLeft + SystemParameters.VirtualScreenWidth - 200); compact.Top = Math.Clamp(y, SystemParameters.VirtualScreenTop, SystemParameters.VirtualScreenTop + SystemParameters.VirtualScreenHeight - 120); }
        compact.Closed += (_, _) => { P.MiniX = compact.Left; P.MiniY = compact.Top; compact = null; mini = null; Save(); }; compact.Show();
    }
    void Menu()
    {
        var m = new Forms.ContextMenuStrip { BackColor = System.Drawing.Color.FromArgb(28, 29, 35), ForeColor = System.Drawing.Color.White, ShowImageMargin = false };
        void Item(string s, Action click, bool on = false) { var it = new Forms.ToolStripMenuItem((on ? "✓  " : "") + s); it.Click += (_, _) => click(); m.Items.Add(it); }
        void Group(string s, IEnumerable<string> list, Action<string> action)
        {
            var g = new Forms.ToolStripMenuItem(s); foreach (var name in list) g.DropDownItems.Add(name, null, (_, _) => action(name));
            if (g.DropDownItems.Count > 0) m.Items.Add(g);
        }
        Item("Open AfterGlow", Open); Item("Lighting", () => { P.Visual.Glow = !P.Visual.Glow; Save(); Menu(); }, P.Visual.Glow);
        Item("Lyrics", () => { P.Visual.Lyrics = !P.Visual.Lyrics; Save(); Menu(); }, P.Visual.Lyrics);
        if (auraInstalled && !isolated) Item("ASUS keyboard and light bar", () => { SetAura(!P.AsusSync); ChangeTab(tab); }, P.AsusSync);
        Item("Hide lyrics while working", () => { P.HideWhileWorking = !P.HideWhileWorking; Save(); Menu(); ChangeTab(tab); }, P.HideWhileWorking);
        Item("Cinema on second screen", () => { ToggleSecond(!P.SecondCinema); ChangeTab(tab); }, P.SecondCinema);
        Group("Presets", P.Presets.Keys, Apply); Group("Pinned styles", P.Pins, x => { selection = x; SelectStyle(); });
        foreach (var h in hosts) Item(h.Target.Name + " · display", () => { h.O.Enabled = !h.O.Enabled; Save(); Menu(); }, h.O.Enabled);
        Item("Compact player", Mini); Item("Cinema", Cinema); Item("Exit all Cinema", () => ExitCinema());
        Item("Listen on current screen", () => { var h = hosts.FirstOrDefault(h => h.Screen.DeviceName == Forms.Screen.FromPoint(Forms.Cursor.Position).DeviceName); if (h != null) { h.O.Background = P.Visual.Back; h.O.Enabled = h.Active = true; E.Hidden = false; Draw(true); } });
        Item(E.Hidden ? "Restore" : "Hide everything", HideAll); Item("Keep display awake", () => { P.Awake = !P.Awake; Menu(); Save(); }, P.Awake);
        Item("Exit", () => Exit()); var old = Tray.ContextMenuStrip; Tray.ContextMenuStrip = m; if (old != null) Dispatcher.BeginInvoke(old.Dispose);
    }
}
