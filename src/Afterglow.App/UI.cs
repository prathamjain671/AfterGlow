global using static Afterglow.UI;
global using System.Windows.Automation;
global using System.Windows.Controls.Primitives;
namespace Afterglow;

static class UI
{
    public const string Soft = "#AFB2C1";
    public static void Theme(Window w)
    {
        w.Background = Paint.B("#101114"); w.Foreground = Paint.B("#F5F6FA"); w.FontFamily = new("Segoe UI Variable, Segoe UI"); w.FontSize = 13;
        w.WindowStartupLocation = WindowStartupLocation.CenterScreen;
        w.SourceInitialized += (_, _) => { int value = 1; Native.DwmSetWindowAttribute(new WindowInteropHelper(w).Handle, 20, ref value, 4); };
    }
    public static T Named<T>(T e, string label) where T : FrameworkElement { AutomationProperties.SetName(e, label); e.ToolTip = label; return e; }
    public static TextBlock Text(string s, double size = 13, string color = "#F5F6FA", bool bold = false) => new() { Text = s, FontSize = size, Foreground = Paint.B(color), FontWeight = bold ? FontWeights.SemiBold : FontWeights.Normal, Margin = new(5, 3, 5, 4), VerticalAlignment = VerticalAlignment.Center, TextWrapping = TextWrapping.Wrap };
    public static Button Btn(string name, Action click, bool hot = false)
    {
        var b = Named(new Button { Content = name }, name); if (hot) { b.Background = Paint.B("#FFBA98"); b.Foreground = Paint.B("#21111C"); }
        b.Click += (_, _) => click(); return b;
    }
    public static Border Box(UIElement child, int pad = 12, string fill = "#191B20") => new() { Child = child, CornerRadius = new(13), Background = Paint.B(fill), Padding = new(pad) };
    public static StackPanel Stack(params UIElement[] elements) { var p = new StackPanel(); foreach (var e in elements) p.Children.Add(e); return p; }
    public static WrapPanel Row(params UIElement[] elements) { var p = new WrapPanel(); foreach (var e in elements) p.Children.Add(e); return p; }
    public static DockPanel Dock(UIElement right, UIElement fill) { var p = new DockPanel(); DockPanel.SetDock(right, System.Windows.Controls.Dock.Right); p.Children.Add(right); p.Children.Add(fill); return p; }
    public static ScrollViewer Scroll(UIElement content) => new() { Content = content, VerticalScrollBarVisibility = ScrollBarVisibility.Auto, HorizontalScrollBarVisibility = ScrollBarVisibility.Disabled, PanningMode = PanningMode.VerticalOnly };
    public static CheckBox Check(string name, bool on, Action<bool> set)
    {
        var b = Named(new CheckBox { IsChecked = on, Content = name }, name); b.Click += (_, _) => set(b.IsChecked == true); return b;
    }
    public static ComboBox Pick(string label, IEnumerable<string> choices, string selected, Action<string> set)
    {
        var box = Named(new ComboBox { ItemsSource = choices.ToArray(), SelectedItem = selected }, label);
        box.SelectionChanged += (_, _) => { if (box.SelectedItem is string s) set(s); }; return box;
    }
    public static StackPanel Slide(string name, double val, double min, double max, Action<double> set, double step = .01)
    {
        var slider = Named(new Slider { Minimum = min, Maximum = max, Value = Math.Clamp(val, min, max), TickFrequency = step, IsSnapToTickEnabled = true }, name);
        var label = Text(val.ToString("0.##"), 12, "#FFBF9D", true);
        slider.ValueChanged += (_, _) => { label.Text = slider.Value.ToString("0.##"); set(slider.Value); };
        return Stack(Dock(label, Text(name)), slider);
    }
    public static TextBox Field(string label, string value) => Named(new TextBox { Text = value }, label);
    public static Window Dialog(string title, UIElement body, double width = 440, double height = 480)
    {
        var w = new Window { Title = "AfterGlow   /   " + title, Content = new Border { Child = Scroll(body), Padding = new(18) }, Width = width, Height = height, MinWidth = 320, MinHeight = 210 };
        Theme(w); w.KeyDown += (_, e) => { if (e.Key == Key.Escape) w.Close(); }; return w;
    }
    public static void Prompt(string title, string value, Action<string> action)
    {
        var input = Field(title, value); Window? w = null;
        w = Dialog(title, Stack(Text(title, 17), input, Btn("Save", () => { action(input.Text.Trim()); w!.Close(); }, true)), 410, 220);
        w.Loaded += (_, _) => { input.Focus(); input.SelectAll(); }; w.ShowDialog();
    }
    public static void Wheel(string hex, Action<string> set)
    {
        var input = Field("Hex colour", hex);
        var view = new Image { Width = 222, Height = 222, Margin = new(8) };
        int size = 222; byte[] buffer = new byte[size * size * 4];
        for (int y = 0; y < size; y++) for (int x = 0; x < size; x++)
        {
            double u = x - 111, v = y - 111, s = Math.Sqrt(u * u + v * v) / 110;
            if (s > 1) continue;
            double h = (Math.Atan2(v, u) / Math.PI * 3 + 6) % 6;
            byte Hue(int i) => (byte)(255 * (1 - s + s * Math.Clamp(Math.Abs((h + i) % 6 - 3) - 1, 0, 1)));
            int o = (y * size + x) * 4; buffer[o] = Hue(2); buffer[o + 1] = Hue(4); buffer[o + 2] = Hue(0); buffer[o + 3] = 255;
        }
        view.Source = BitmapSource.Create(size, size, 96, 96, PixelFormats.Bgra32, null, buffer, size * 4);
        void Choose(Point p) { int i = ((int)p.Y * size + (int)p.X) * 4; if (i < 0 || i >= buffer.Length || buffer[i + 3] == 0) return; input.Text = $"#{buffer[i + 2]:X2}{buffer[i + 1]:X2}{buffer[i]:X2}"; set(input.Text); }
        view.MouseDown += (_, e) => Choose(e.GetPosition(view)); view.MouseMove += (_, e) => { if (e.LeftButton == MouseButtonState.Pressed) Choose(e.GetPosition(view)); };
        Window? w = null;
        w = Dialog("Choose colour", Stack(view, input, Btn("Apply", () =>
        {
            string v = input.Text.Trim().TrimStart('#'); if (v.Length == 6 && int.TryParse(v, NumberStyles.HexNumber, null, out _)) { set("#" + v); w!.Close(); }
            else input.BorderBrush = Brushes.OrangeRed;
        }, true)), 340, 410); w.Topmost = true; w.ShowDialog();
    }
}
sealed class Transport
{
    public readonly FrameworkElement View;
    readonly Engine e; readonly Button prev, next, toggle, back, ahead;
    readonly TextBlock title = Text("Waiting for music", 14, "#F5F6FA", true), artist = Text("", 12, Soft), time = Text("", 11, Soft);
    readonly Slider seek = Named(new Slider { Minimum = 0, Maximum = 1 }, "Seek");
    readonly Image cover = new() { Width = 51, Height = 51, Stretch = Stretch.UniformToFill, Margin = new(4) };
    bool dragging;
    public Transport(Engine engine, bool compact = false)
    {
        e = engine;
        async void Send(string cmd, double ms = 0)
        {
            if (await e.Media.Command(cmd, ms)) { if (cmd == "seek") e.ExpectSeek(ms); }
            else e.Message = "Player rejected " + cmd;
        }
        prev = Btn("⏮", () => Send("prev")); next = Btn("⏭", () => Send("next")); toggle = Btn("▶", () => Send("toggle"));
        Named(prev, "Previous"); Named(next, "Next"); Named(toggle, "Play or pause");
        back = Btn("−15", () => Send("seek", Math.Max(0, (e.Position ?? 0) - 15000))); ahead = Btn("+15", () => Send("seek", (e.Position ?? 0) + 15000));
        seek.PreviewMouseLeftButtonDown += (_, _) => dragging = true;
        seek.AddHandler(UIElement.MouseLeftButtonUpEvent, new MouseButtonEventHandler((_, _) => { if (dragging) Send("seek", seek.Value); dragging = false; }), true);
        seek.PreviewKeyUp += (_, _) => Send("seek", seek.Value);
        foreach (var x in new[] { title, artist }) { x.TextTrimming = TextTrimming.CharacterEllipsis; x.TextWrapping = TextWrapping.NoWrap; }
        var meta = Stack(title, artist); var controls = Row(back, prev, toggle, next, ahead); controls.HorizontalAlignment = HorizontalAlignment.Center;
        var group = Stack(compact ? meta : Dock(controls, meta), Dock(time, seek)); if (compact) group.Children.Add(controls);
        var panel = new DockPanel(); panel.Children.Add(cover); panel.Children.Add(group); View = panel;
    }
    public void Refresh()
    {
        var s = e.Session; var track = s.Track;
        cover.Source = (e.SampleMode ? e.Fixture : e.Cover)?.Cover;
        title.Text = e.SampleMode ? "Window Seat   ·   Preview" : track?.Title ?? s.Status;
        artist.Text = e.SampleMode ? "Afterglow Demo" : track?.Artist ?? "Open Spotify or Apple Music";
        toggle.Content = s.Playing ? "Ⅱ" : "▶";
        prev.IsEnabled = !e.SampleMode && s.Prev; next.IsEnabled = !e.SampleMode && s.Next; toggle.IsEnabled = !e.SampleMode && s.Toggle;
        back.IsEnabled = ahead.IsEnabled = seek.IsEnabled = !e.SampleMode && s.Seek && track?.Duration > 0;
        if (!dragging)
        {
            seek.Maximum = e.SampleMode ? 24500 : Math.Max(1, track?.Duration ?? 1); seek.Value = e.SampleMode ? e.SampleTime(Time.Now) : e.Position ?? 0;
        }
        string Format(double ms) => TimeSpan.FromMilliseconds(Math.Clamp(ms, 0, 86400000)).ToString(@"mm\:ss");
        time.Text = Format(seek.Value) + " / " + Format(seek.Maximum);
    }
}
