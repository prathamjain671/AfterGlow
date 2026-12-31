using System.Windows.Media.Animation;

namespace Afterglow;

sealed partial class Host
{
    System.Drawing.Rectangle? testBounds;
    System.Drawing.Rectangle CinemaBounds => testBounds ?? Screen.Bounds;
    Window? overlay;
    SpotifyView? live;
    Grid? scene;
    Button? toggle;
    Border? hint;
    Grid? picker;
    Border? selectionBox;
    VideoArea previewArea;
    Point? origin;
    double noteUntil;
    static readonly Geometry PlayGlyph = Geometry.Parse("M4,4 H20 Q22,4 22,6 V18 Q22,20 20,20 H4 Q2,20 2,18 V6 Q2,4 4,4 Z M10,9 L15,12 10,15 Z");
    static readonly Geometry ArtGlyph = Geometry.Parse("M4,3 H20 Q22,3 22,5 V19 Q22,21 20,21 H4 Q2,21 2,19 V5 Q2,3 4,3 Z M2,17 L8,11 13,16 16,13 22,19 M17,8 A1.5,1.5 0 1 1 14,8 A1.5,1.5 0 1 1 17,8");
    void InstallVideoSwitch(Grid root)
    {
        scene = root;
        toggle = new Button
        {
            VerticalAlignment = VerticalAlignment.Top, HorizontalAlignment = HorizontalAlignment.Right,
            Width = 36, Height = 36, Margin = new(18,20,22,0), Padding = new(7),
            Background = Paint.B("#B4101117"), Cursor = Cursors.Hand
        };
        toggle.Click += (_, _) => ToggleVideo();
        toggle.MouseRightButtonUp += (_, e) => { e.Handled = true; ToggleVideo(true); };
        root.Children.Add(toggle);
        SetIcon();
    }
    void SetIcon()
    {
        bool video = live != null;
        if (toggle == null) return;
        toggle.Content = new System.Windows.Shapes.Path
        {
            Data = video ? ArtGlyph : PlayGlyph, Stroke = Brushes.White, StrokeThickness = 1.6,
            StrokeLineJoin = PenLineJoin.Round, Stretch = Stretch.Uniform, Width = 19, Height = 19
        };
        Named(toggle, picker != null ? "Cancel video selection" : video ? "Switch to artwork" : "Switch to Spotify video");
        toggle.ToolTip += owner.P.SpotifyVideo == null && picker == null
            ? "   ·   V\nChoose a video area from a preview of your Spotify window."
            : "   ·   V\nRight-click to frame the Spotify video";
        toggle.Opacity = 1;
    }
    void CinemaKeys(Window window)
    {
        window.MouseMove += (_, _) => Reveal();
        window.MouseDown += (_, _) => Reveal();
        window.PreviewKeyDown += (_, e) =>
        {
            Reveal();
            if (e.Key == Key.Escape)
            {
                e.Handled = true;
                if (picker != null) StopVideo(); else owner.ExitCinema(this);
            }
            else if (e.Key == Key.V && Keyboard.Modifiers == ModifierKeys.None)
            {
                e.Handled = true;
                if (!e.IsRepeat) ToggleVideo();
            }
        };
    }
    void Note(string? text, bool persistent = false)
    {
        if (hint != null) scene?.Children.Remove(hint);
        hint = null;
        if (text == null || scene == null) return;
        hint = Box(Text(text, 13, "#F0F0F7", true), 8, "#EE14151D");
        hint.IsHitTestVisible = false; hint.MaxWidth = 660;
        hint.VerticalAlignment = VerticalAlignment.Top;
        hint.HorizontalAlignment = HorizontalAlignment.Center;
        hint.Margin = new(74,14,74,0);
        noteUntil = persistent ? double.PositiveInfinity : Time.Now + 4900;
        scene.Children.Add(hint);
    }
    void CheckVideo()
    {
        if (toggle == null) return;
        if (live != null && (!live.Available || owner.E.Session.Player != "Spotify" || owner.E.DemoMode))
        {
            StopVideo();
            Note("Back to artwork. Restore the Spotify window and click the video icon to reconnect.");
        }
        if (hint != null && Time.Now > noteUntil) Note(null);
        toggle.Opacity = picker != null || toggle.IsMouseOver || toggle.IsKeyboardFocused ||
            Time.Now - input < 2500 ? 1 : .48;
    }
    void ToggleVideo(bool reframe = false)
    {
        if (cinema == null || scene == null || main == null) return;
        if (live != null && !reframe) { StopVideo(); return; }
        if (owner.E.DemoMode || owner.E.Session.Player != "Spotify")
        {
            Note("Play a song in Spotify for Windows and open its Now Playing video or Canvas.");
            return;
        }
        try
        {
            if (live == null)
            {
                live = SpotifyView.Open(new WindowInteropHelper(cinema).Handle);
                if (live == null)
                {
                    Note("Open Spotify for Windows and leave its video visible. Keep the window restored behind Cinema.");
                    return;
                }
                // DWM thumbnails render above the destination client. Keep the
                // lyrics and controls in a transparent owned window above it.
                var b = CinemaBounds;
                overlay = new Window
                {
                    AllowsTransparency = true, WindowStyle = WindowStyle.None, ResizeMode = ResizeMode.NoResize,
                    ShowInTaskbar = false, ShowActivated = testBounds == null, Title = "AfterGlow video", Owner = cinema,
                    Background = Paint.B("#01000000"), Foreground = Brushes.White, Left = b.Left / Dpi,
                    Top = b.Top / Dpi, Width = b.Width / Dpi, Height = b.Height / Dpi
                };
                CinemaKeys(overlay);
                overlay.Closing += (_, e) =>
                {
                    if (overlay == null) return;
                    e.Cancel = true;
                    owner.Dispatcher.BeginInvoke(() => owner.ExitCinema(this));
                };
                cinema.Content = null;
                overlay.Content = scene;
                var h = new WindowInteropHelper(overlay).EnsureHandle();
                Native.SetWindowPos(h, 0, b.Left,b.Top,b.Width,b.Height,0x10);
                overlay.Show();
                Native.SetWindowPos(h, 0, b.Left,b.Top,b.Width,b.Height,0x10);
            }
            var f = owner.P.SpotifyVideo;
            if (!reframe && f != null && f.Matches(live.Full.Width, live.Full.Height)) Present(f.Area);
            else PickArea();
        }
        catch (Exception ex) when (ex is InvalidOperationException or System.ComponentModel.Win32Exception or System.Runtime.InteropServices.COMException)
        {
            StopVideo(); Note("Windows couldn’t display the Spotify window. Artwork is still available.");
        }
    }
    void PickArea()
    {
        if (live == null || scene == null) return;
        ClearPicker();
        var b = CinemaBounds;
        int pad = (int)Math.Round(34 * Dpi), head = (int)Math.Round(94 * Dpi);
        previewArea = live.Full.FitInside(new(pad,head,b.Width - 2*pad,b.Height-head-pad));
        if (!live.Show(live.Full, previewArea)) { Unavailable(); return; }
        main!.Visibility = toolbar!.Visibility = Visibility.Hidden;
        picker = new Grid { Background = Paint.B("#01000000"), Cursor = Cursors.Cross };
        selectionBox = new Border
        {
            BorderBrush = Brushes.White, BorderThickness = new(2), Background = Paint.B("#305DE8DB"),
            HorizontalAlignment = HorizontalAlignment.Left, VerticalAlignment = VerticalAlignment.Top,
            Visibility = Visibility.Collapsed, IsHitTestVisible = false
        };
        picker.Children.Add(selectionBox);
        picker.MouseLeftButtonDown += (_, e) =>
        {
            if (picker == null) return;
            var pt = e.GetPosition(picker);
            if (!Dip(previewArea).Contains(pt)) return;
            origin = pt; picker.CaptureMouse(); e.Handled = true;
        };
        picker.MouseMove += (_, e) =>
        {
            if (origin is not { } start) return;
            var rect = Rect.Intersect(new Rect(start, e.GetPosition(picker)), Dip(previewArea));
            if (rect.IsEmpty) return;
            selectionBox.Margin = new(rect.X,rect.Y,0,0);
            selectionBox.Width = rect.Width; selectionBox.Height = rect.Height;
            selectionBox.Visibility = Visibility.Visible;
        };
        picker.MouseLeftButtonUp += (_, e) =>
        {
            if (origin is not { } start || live == null) return;
            var end = e.GetPosition(picker);
            picker.ReleaseMouseCapture(); origin = null;
            FinishSelection(start,end);
        };
        picker.LostMouseCapture += (_, _) =>
        {
            origin = null;
            if (selectionBox != null) selectionBox.Visibility = Visibility.Collapsed;
        };
        scene.Children.Insert(scene.Children.IndexOf(toggle!),picker);
        Note("Drag around the video in Spotify’s Now Playing view. Keep that panel open.     Esc  ·  Cancel", true);
        SetIcon();
    }
    void FinishSelection(Point start, Point end)
    {
        if (live == null || picker == null) return;
        var full = live.Full;
        var area = previewArea.Selection(start.X*Dpi,start.Y*Dpi,end.X*Dpi,end.Y*Dpi,full.Width,full.Height);
        if (!area.Fits(full.Width,full.Height))
        {
            Note("Drag a larger rectangle around the video.     Esc  ·  Cancel", true); return;
        }
        if (!Present(area)) return;
        owner.P.SpotifyVideo = new(full.Width, full.Height, area);
        owner.Save();
        Note("Video area saved. Right-click the icon to adjust it. Press V for artwork.");
    }
    Rect Dip(VideoArea r) => new(r.X/Dpi, r.Y/Dpi, r.Width/Dpi, r.Height/Dpi);
    void Unavailable() { StopVideo(); Note("The Spotify window changed. Restore it and try again."); }
    bool Present(VideoArea crop)
    {
        if (live == null || main == null) return false;
        var b = CinemaBounds;
        int inset = (int)Math.Round(b.Height * .032);
        var dest = crop.FitInside(new(inset,inset,b.Width-2*inset,b.Height-2*inset));
        if (!live.Show(crop,dest)) { Unavailable(); return false; }
        ClearPicker();
        // The even-odd opening lets the live compositor surface through.
        // Only the foreground vignette, words and rim span the video.
        var mask = new GeometryGroup { FillRule = FillRule.EvenOdd };
        mask.Children.Add(new RectangleGeometry(new(-1,-1,b.Width/Dpi+2,b.Height/Dpi+2)));
        mask.Children.Add(new RectangleGeometry(Dip(dest),18,18));
        mask.Freeze(); main.OutsideVideo = mask; main.InvalidateVisual();
        SetIcon(); FadeVideo(); return true;
    }
    void FadeVideo()
    {
        if (scene == null || owner.E.Reduced) return;
        var veil = new Border { Background = Brushes.Black, IsHitTestVisible = false };
        var root = scene;
        root.Children.Add(veil);
        var fade = new DoubleAnimation(.85,0,TimeSpan.FromMilliseconds(275));
        fade.Completed += (_, _) => root.Children.Remove(veil);
        veil.BeginAnimation(UIElement.OpacityProperty, fade);
    }
    void ClearPicker()
    {
        if (picker != null)
        {
            picker.ReleaseMouseCapture(); scene?.Children.Remove(picker);
            picker = null; origin = null; selectionBox = null;
            main!.Visibility = toolbar!.Visibility = Visibility.Visible;
        }
        Note(null);
    }
    void StopVideo(bool closing = false)
    {
        ClearPicker();
        live?.Dispose(); live = null;
        if (main != null) { main.OutsideVideo = null; main.InvalidateVisual(); }
        if (overlay != null)
        {
            var window = overlay; overlay = null;
            window.Content = null;
            if (!closing && cinema != null) cinema.Content = scene;
            window.Close();
            if (!closing) { SetIcon(); Reveal(); FadeVideo(); }
        }
    }
    void RemoveVideoSwitch()
    {
        StopVideo(true); scene = null; toggle = null;
    }
}
