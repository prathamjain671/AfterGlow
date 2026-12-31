using System.Diagnostics;
using System.Runtime.InteropServices;

namespace Afterglow;

// Pixel coordinates are relative to the DWM source, not to the desktop.
public readonly record struct VideoArea(int X, int Y, int Width, int Height)
{
    public bool Fits(int width, int height) =>
        X >= 0 && Y >= 0 && Width >= 32 && Height >= 32 && Width <= width && Height <= height &&
        X <= width - Width && Y <= height - Height;
    public VideoArea FitInside(VideoArea box)
    {
        if (Width <= 0 || Height <= 0 || box.Width <= 0 || box.Height <= 0) return default;
        double scale = Math.Min(box.Width / (double)Width, box.Height / (double)Height);
        int w = (int)Math.Round(Width * scale), h = (int)Math.Round(Height * scale);
        return new(box.X + (box.Width - w) / 2, box.Y + (box.Height - h) / 2, w, h);
    }
    public VideoArea Selection(double x0, double y0, double x1, double y1, int sourceW, int sourceH)
    {
        if (Width <= 0 || Height <= 0 || sourceW <= 0 || sourceH <= 0) return default;
        int Map(double pos, int offset, int length, int pixels) =>
            (int)Math.Round(Math.Clamp((pos - offset) / length, 0, 1) * pixels);
        int x = Map(Math.Min(x0,x1), X, Width, sourceW), y = Map(Math.Min(y0,y1), Y, Height, sourceH);
        return new(x, y, Map(Math.Max(x0,x1), X, Width, sourceW) - x,
            Map(Math.Max(y0,y1), Y, Height, sourceH) - y);
    }
}

public record VideoFraming(int SourceWidth, int SourceHeight, VideoArea Area)
{
    public bool Matches(int width, int height) =>
        width == SourceWidth && height == SourceHeight && Area.Fits(width,height);
}

// DWM composites a live region directly into the destination. There is no
// screen capture, decoded video data, secondary player or input forwarding.
public sealed class SpotifyView : IDisposable
{
    [StructLayout(LayoutKind.Sequential)]
    readonly struct Box(VideoArea r)
    {
        readonly int left = r.X, top = r.Y, right = r.X + r.Width, bottom = r.Y + r.Height;
    }
    [StructLayout(LayoutKind.Sequential, Pack = 1)]
    struct Properties
    {
        public uint Flags;
        public Box Destination, Source;
        public byte Opacity;
        public int Visible, ClientOnly;
    }
    [DllImport("dwmapi")] static extern int DwmRegisterThumbnail(nint destination, nint source, out nint thumbnail);
    [DllImport("dwmapi")] static extern int DwmUnregisterThumbnail(nint thumbnail);
    [DllImport("dwmapi")] static extern int DwmUpdateThumbnailProperties(nint thumbnail, ref Properties properties);
    [DllImport("dwmapi")] static extern int DwmQueryThumbnailSourceSize(nint thumbnail, out System.Drawing.Size size);
    [DllImport("user32")] static extern bool IsIconic(nint hwnd);
    [DllImport("user32")] static extern bool IsWindowVisible(nint hwnd);

    readonly nint source;
    readonly int pid;
    nint thumbnail;
    public VideoArea Full { get; }
    SpotifyView(nint handle, nint window, int process, System.Drawing.Size size)
    {
        thumbnail = handle; source = window; pid = process;
        Full = new(0,0,size.Width,size.Height);
    }
    public static SpotifyView? Open(nint destination)
    {
        SpotifyView? best = null;
        foreach (var process in Process.GetProcessesByName("Spotify"))
        using (process)
        {
            try
            {
                nint window = process.MainWindowHandle;
                if (window == 0 || !IsWindowVisible(window) || IsIconic(window)) continue;
                Native.GetWindowThreadProcessId(window, out int id);
                if (id != process.Id || DwmRegisterThumbnail(destination, window, out var handle) != 0) continue;
                if (DwmQueryThumbnailSourceSize(handle, out var size) != 0 || size.Width < 200 || size.Height < 160 ||
                    best != null && best.Full.Width * best.Full.Height >= size.Width * size.Height)
                {
                    DwmUnregisterThumbnail(handle); continue;
                }
                best?.Dispose();
                best = new(handle, window, id, size);
            }
            catch (Exception e) when (e is InvalidOperationException or System.ComponentModel.Win32Exception) { }
        }
        return best;
    }
    public bool Available
    {
        get
        {
            if (thumbnail == 0 || !IsWindowVisible(source) || IsIconic(source)) return false;
            Native.GetWindowThreadProcessId(source, out int id);
            return id == pid && DwmQueryThumbnailSourceSize(thumbnail, out var size) == 0 &&
                Full.Width == size.Width && Full.Height == size.Height;
        }
    }
    public bool Show(VideoArea crop, VideoArea output)
    {
        if (!crop.Fits(Full.Width,Full.Height) || output.Width < 1 || output.Height < 1 || !Available) return false;
        var p = new Properties { Flags = 0x1f, Destination = new(output), Source = new(crop), Opacity = 255, Visible = 1 };
        return DwmUpdateThumbnailProperties(thumbnail, ref p) == 0;
    }
    public void Dispose()
    {
        if (thumbnail != 0) DwmUnregisterThumbnail(thumbnail);
        thumbnail = 0;
    }
}
