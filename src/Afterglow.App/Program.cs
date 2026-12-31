global using System.Windows;
global using System.Windows.Media;
global using System.Windows.Controls;
global using System.Windows.Interop;
global using System.Windows.Threading;
global using System.Windows.Input;
global using System.IO;
global using System.Diagnostics;
global using Forms = System.Windows.Forms;
using Windows.Media.Control;
namespace Afterglow;

class Glass : Window, IDisplayHost
{
    public nint Handle;
    public Glass()
    {
        WindowStyle = WindowStyle.None; AllowsTransparency = true; ShowActivated = false; ShowInTaskbar = false;
        ResizeMode = ResizeMode.NoResize; IsHitTestVisible = false; Focusable = false; Background = Brushes.Transparent;
        SourceInitialized += (_, _) =>
        {
            Handle = new WindowInteropHelper(this).Handle;
            if (!Native.SetPassive(Handle)) throw new InvalidOperationException("Passive styles unavailable");
            HwndSource.FromHwnd(Handle).AddHook((nint h, int m, nint w, nint l, ref bool handled) =>
            {
                if (m is 132 or 33) { handled = true; return m == 132 ? -1 : 3; }
                return 0;
            });
        };
    }
    public void Place(int x, int y, int width, int height)
    {
        if (Handle == 0) new WindowInteropHelper(this).EnsureHandle();
        Native.SetWindowPos(Handle, -1, x, y, width, height, 0x10);
        if (!IsVisible) Show();
    }
}
static partial class Program
{
    // AFTERGLOW_DATA keeps a portable or test run away from the normal settings.
    static readonly string? CustomData = Environment.GetEnvironmentVariable("AFTERGLOW_DATA") is { Length: > 0 } path ? Path.GetFullPath(path) : null;
    public static string Data = CustomData ?? Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "Afterglow");
    // Each custom data folder gets its own single-instance signal.
    static string Instance => CustomData == null ? "" : "." + Convert.ToHexString(System.Security.Cryptography.SHA256.HashData(System.Text.Encoding.UTF8.GetBytes(CustomData.ToUpperInvariant())))[..16];
    [STAThread]
    public static int Main(string[] args)
    {
        Directory.CreateDirectory(Data);
        bool aura = args.Contains("--check-aura");
        if (aura && !args.Contains("--check-spotify")) return CheckAura();
        var app = new Application { ShutdownMode = ShutdownMode.OnExplicitShutdown };
        if (args.Contains("--check-video")) return CheckVideo(app);
        if (args.Contains("--check-spotify")) return CheckSpotify(app, aura);
        if (args.Contains("--target"))
        {
            var w = new Window { Width = 80, Height = 80, ShowActivated = false, ShowInTaskbar = false, WindowStyle = WindowStyle.None, Topmost = true, Left = 24, Top = 24, Background = Brushes.Black };
            w.Show(); var timer = new DispatcherTimer { Interval = TimeSpan.FromSeconds(8) }; timer.Tick += (_, _) => app.Shutdown(); timer.Start(); return app.Run();
        }
        if (args.Contains("--probe"))
        {
            var log = new List<string>(); int result = 1;
            app.Startup += async (_, _) =>
            {
                try
                {
                    using var child = Process.Start(new ProcessStartInfo(Environment.ProcessPath!, "--target") { UseShellExecute = false })!;
                    try
                    {
                        int n = 0; var pt = new System.Drawing.Point(72, 72);
                        while (n++ < 40) { await Task.Delay(100); Native.GetWindowThreadProcessId(Native.WindowFromPoint(pt), out int p); if (p == child.Id) break; }
                        var focus = Native.GetForegroundWindow();
                        var pane = new Glass { Background = Brushes.Gold }; pane.Place(56, 56, 32, 32); await Task.Delay(250);
                        Native.GetWindowThreadProcessId(Native.WindowFromPoint(pt), out int found);
                        bool pass = found == child.Id && focus == Native.GetForegroundWindow() && n <= 40;
                        log.Add($"Cross-process WindowFromPoint and focus {pass}, styles {Native.GetWindowLong(pane.Handle, -20):X}");
                        pane.Close(); result = pass ? 0 : 1;
                    }
                    finally { if (!child.HasExited) child.Kill(); }
                    using var dev = new NAudio.CoreAudioApi.MMDeviceEnumerator();
                    using var d = dev.GetDefaultAudioEndpoint(NAudio.CoreAudioApi.DataFlow.Render, NAudio.CoreAudioApi.Role.Multimedia);
                    log.Add("Render endpoint " + d.FriendlyName);
                    var manager = await GlobalSystemMediaTransportControlsSessionManager.RequestAsync();
                    log.Add($"Media access OK. Sessions {manager.GetSessions().Count}");
                    foreach (var s in manager.GetSessions())
                    {
                        var tags = await s.TryGetMediaPropertiesAsync(); var t = s.GetTimelineProperties();
                        log.Add($"Playing {s.GetPlaybackInfo().PlaybackStatus} title {!string.IsNullOrEmpty(tags.Title)} artist {!string.IsNullOrEmpty(tags.Artist)} cover {tags.Thumbnail != null} timeline {t.EndTime > t.StartTime}");
                    }
                }
                catch (Exception e) { log.Add(e.GetType().Name + " " + e.HResult); result = 2; }
                File.WriteAllLines(Path.Combine(Data, "probe.txt"), log); app.Shutdown(result);
            }; return app.Run();
        }
        if (args.FirstOrDefault() == "--palette-review")
        {
            try { PaletteReview.Run(Path.GetFullPath("artifacts/review"), args.ElementAtOrDefault(1)); return 0; }
            catch (Exception e) { File.WriteAllText(Path.Combine(Data, "palette-error.txt"), e.GetType().Name); return 1; }
        }
        if (args.Contains("--light-review"))
        {
            Review.Lighting(Path.GetFullPath("artifacts/review/lighting"));
            return 0;
        }
        if (args.Contains("--review"))
        {
            var dir = Path.GetFullPath("artifacts/review");
            try { Review.Run(dir); return 0; } catch (Exception e) { File.WriteAllText(Path.Combine(dir, "error.txt"), e.ToString()); return 1; }
        }
        return Start(app, args);
    }

}
