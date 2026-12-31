using System.Windows.Media.Animation;
namespace Afterglow;

sealed partial class Host : IDisposable
{
    readonly Shell owner;
    public readonly Forms.Screen Screen;
    public readonly Target Target;
    public readonly double Dpi;
    public Output O => owner.P.Screens[Target.Key];
    public string Name => $"{Target.Name}  ·  {Screen.Bounds.Width} × {Screen.Bounds.Height}  /  {Dpi:P0}  /  {Target.Hz} Hz";
    public bool Active, Suppressed, BlackView, Dedicated;
    public bool Enabled => O.Enabled || Dedicated; public string? Fullscreen;
    public double Last;
    public int Frames, Drops;
    readonly List<(Glass win, Surface view)> strips = [];
    Window? cinema;
    Surface? main;
    public Surface? LightingSurface => main ?? (strips.Count == 5 && strips[0].win.IsVisible ? strips[0].view : null);
    FrameworkElement? toolbar;
    Transport? transport;
    double input;
    TextBlock? countdown;
    bool fading;
    int lastDepth;
    double lastLyric;
    string lastStyle = "";
    public Host(Shell parent, Forms.Screen screen, Target target)
    {
        owner = parent; Screen = screen; Target = target;
        Native.GetDpiForMonitor(Native.MonitorFromPoint(new(screen.Bounds.Left + 2, screen.Bounds.Top + 2), 2), 0, out uint x, out _);
        Dpi = x > 0 ? x / 96d : 1;
    }
    public void Check()
    {
        Fullscreen = Native.Fullscreen(Screen.Bounds);
        Suppressed = Fullscreen != null && !O.Exceptions.Split(',', StringSplitOptions.TrimEntries).Contains(Fullscreen, StringComparer.OrdinalIgnoreCase);
        transport?.Refresh();
        if (toolbar != null && cinema != null)
        {
            CheckVideo();
            bool hide = Time.Now - input > 2500 && owner.Deadline == 0 && !toolbar.IsMouseOver && !toolbar.IsKeyboardFocusWithin;
            if (hide != fading)
            {
                fading = hide; toolbar.IsHitTestVisible = !hide;
                toolbar.BeginAnimation(UIElement.OpacityProperty, new DoubleAnimation(hide ? 0 : 1, TimeSpan.FromMilliseconds(owner.E.Reduced ? 0 : 200)));
            }
            if (countdown != null) countdown.Text = owner.Deadline > 0 ? $"Restoring in {Math.Max(0, (int)Math.Ceiling((owner.Deadline - Time.Now) / 1000))}s" : "";
        }
    }
    void Reveal()
    {
        input = Time.Now;
        if (toolbar != null && fading) { fading = false; toolbar.BeginAnimation(UIElement.OpacityProperty, null); toolbar.Opacity = 1; toolbar.IsHitTestVisible = true; }
    }
    void CreateCinema()
    {
        var b = CinemaBounds;
        main = new Surface(owner.Types);
        var grid = new Grid(); grid.Children.Add(main);
        transport = new(owner.E);
        var color = new StackPanel { Width = 275 };
        Look v = owner.P.Visual;
        if (owner.P.FollowSong) color.Children.Add(Text("Colours follow the album cover", 13, "#FFC691"));
        else color.Children.Add(Row(Btn("First stop", () => Wheel(v.A, x => { v.Mode = "Duo"; v.A = x; owner.Save(); })), Btn("Second stop", () => Wheel(v.B, x => { v.Mode = "Duo"; v.B = x; owner.Save(); }))));
        color.Children.Add(Slide("Core", v.Core, .5, 8, x => { v.Core = x; owner.Save(); }, .5));
        color.Children.Add(Slide("Glow", v.Halo, 0, 72, x => { v.Halo = x; owner.Save(); }, 1));
        color.Children.Add(Slide("Speed", v.Speed, .1, 3, x => { v.Speed = x; owner.Save(); }));
        var box = Box(color); box.Visibility = Visibility.Collapsed; box.HorizontalAlignment = HorizontalAlignment.Right;
        var actions = Row(Btn("Colour", () => box.Visibility = box.IsVisible ? Visibility.Collapsed : Visibility.Visible), Btn("Hide all", owner.HideAll), Btn("Exit", () => owner.ExitCinema(this)));
        if (owner.Deadline > 0) { countdown = Text("", 13, "#FFC691"); actions.Children.Add(countdown); actions.Children.Add(Btn("Accept", owner.Accept, true)); actions.Children.Add(Btn("Revert", owner.Revert)); }
        actions.HorizontalAlignment = HorizontalAlignment.Center;
        toolbar = Stack(box, Box(O.Controls ? Stack(transport.View, actions) : actions, 9, "#ED17181E")); toolbar.MaxWidth = 625;
        toolbar.HorizontalAlignment = HorizontalAlignment.Center; toolbar.VerticalAlignment = VerticalAlignment.Bottom; toolbar.Margin = new(20);
        grid.Children.Add(toolbar);
        InstallVideoSwitch(grid);
        cinema = new Window { ShowActivated = !Dedicated, WindowStyle = WindowStyle.None, ResizeMode = ResizeMode.NoResize, ShowInTaskbar = false, Title = "AfterGlow Cinema", Content = grid, Width = b.Width / Dpi, Height = b.Height / Dpi, Left = b.Left / Dpi, Top = b.Top / Dpi, Background = Brushes.Black, Foreground = Brushes.White };
        CinemaKeys(cinema);
        cinema.Closing += (_, args) => { if (cinema != null) { args.Cancel = true; owner.Dispatcher.BeginInvoke(() => owner.ExitCinema(this)); } };
        var hwnd = new WindowInteropHelper(cinema).EnsureHandle();
        Native.SetWindowPos(hwnd, 0, b.Left, b.Top, b.Width, b.Height, 0x10); cinema.Show();
        Native.SetWindowPos(hwnd, 0, b.Left, b.Top, b.Width, b.Height, 0x10); Reveal();
    }
    public void Render(Frame f, bool foreground, bool force)
    {
        var v = owner.P.Visual; var e = owner.E; var o = O; var bounds = Screen.Bounds;
        if (Dedicated) o = o with { Background = "Cover", Rim = true, Words = true };
        bool visible = Enabled && !e.Hidden && !e.Suspended && !Suppressed;
        bool big = visible && Active && o.Background != "Desktop";
        bool light = visible && v.Glow && o.Rim && v.Motion != "Off" && (e.Playing || owner.P.Ambient || owner.Fade > 0);
        bool text = owner.DesktopOpacity > 0 && visible && o.Words && v.Lyrics && e.Playing && !foreground && f.Ms >= 0 && f.Doc.Presentation(f.Ms, f.Reduced).Index >= 0;
        if (!big && cinema != null) CloseCinema();
        if (!big && !light && !text) { HideStrips(); return; }
        if (!force && f.Now - Last < 1000d / o.Fps - 1.5) return;
        if (Last > 0 && f.Now - Last > 1600d / o.Fps) Drops++; Last = f.Now; Frames++;
        string style = owner.P.Linked ? v.Style : o.Style;
        if (big)
        {
            HideStrips(); if (cinema == null) CreateCinema();
            main!.Set(e.Playing ? f : f with { Ms = -1 }, v, BlackView ? o with { Background = "Black" } : o, style); return;
        }
        if (strips.Count == 0)
        {
            for (int i = 0; i < 5; i++)
            {
                var view = new Surface(owner.Types) { Side = i < 4 ? i : -1, OnlyText = i == 4 };
                strips.Add((new Glass { Content = view }, view));
            }
        }
        int depth = Math.Min(Math.Min(bounds.Width, bounds.Height) / 3, (int)Math.Ceiling(Rim.Depth(v, o) * Dpi));
        for (int i = 0; i < 5; i++)
        {
            var (win, view) = strips[i];
            if (i == 4 ? !text : !light) { if (win.IsVisible) win.Hide(); continue; }
            if (!win.IsVisible || depth != lastDepth || force)
            {
                int x = i == 1 ? bounds.Width - depth : 0, y = i == 2 ? bounds.Height - depth : i is 1 or 3 ? depth : 0;
                int width = i is 1 or 3 ? depth : bounds.Width, height = i is 1 or 3 ? bounds.Height - 2 * depth : depth;
                if (i == 4)
                {
                    var area = Screen.WorkingArea;
                    width = v.Roam && !v.Quiet ? area.Width : (int)(area.Width * o.Width);
                    height = v.Roam && !v.Quiet ? area.Height : (int)(area.Height * o.Height);
                    x = area.Left - bounds.Left + (int)Math.Clamp(area.Width * o.X - width / 2, 0, area.Width - width);
                    y = area.Top - bounds.Top + (int)Math.Clamp(area.Height * o.Y - height / 2, 0, area.Height - height);
                }
                view.FullW = bounds.Width / Dpi; view.FullH = bounds.Height / Dpi; view.OffsetX = x / Dpi; view.OffsetY = y / Dpi;
                win.Place(bounds.Left + x, bounds.Top + y, width, height);
            }
            if (i < 4) view.TextLayer = strips[4].view;
            view.Opacity = i == 4 ? owner.DesktopOpacity : !e.Playing && !owner.P.Ambient ? owner.Fade : 1;
            if (i == 4)
            {
                // During a held note the settled text does not change. WPF retains the
                // drawing until the next word. Keep fades, seeks and flowing rows live.
                if (!force && !f.Jump && style == lastStyle && style != "Drift Wall" && f.Ms > lastLyric &&
                    f.Doc.Presentation(f.Ms) is (int cue, 1) && cue >= 0)
                {
                    var line = f.Doc.Lines[cue];
                    int index = Array.FindLastIndex(line.Words, z => z.Start <= f.Ms);
                    double at = index < 0 ? line.Start : line.Words[index].Start;
                    if (lastLyric - at > (v.Symbols ? 950 : 380) && f.Ms < line.End && f.Ms - lastLyric < 150) continue;
                }
                lastLyric = f.Ms; lastStyle = style;
            }
            view.Set(f, v, o, style);
        }
        lastDepth = depth;
    }
    void HideStrips() { foreach (var pair in strips) if (pair.win.IsVisible) pair.win.Hide(); }
    public void CloseCinema() { RemoveVideoSwitch(); var w = cinema; cinema = null; toolbar = null; transport = null; main = null; countdown = null; w?.Close(); }
    public void Dispose() { CloseCinema(); foreach (var pair in strips) pair.win.Close(); strips.Clear(); }
}
