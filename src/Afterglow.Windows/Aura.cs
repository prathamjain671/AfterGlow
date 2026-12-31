using System.Runtime.InteropServices;

namespace Afterglow;

public interface INotebookOutput : IDisposable
{
    int Count { get; }
    void Apply(uint[] colors);
}

// All ASUS objects are acquired, used and released by one background thread.
// Only the four-zone notebook controller is eligible. Avoid taking SDK control
// on machines that have just external Aura devices.
public sealed class AuraDevice : INotebookOutput
{
    public const uint Notebook = 0x81001;
    // Subset of the automation interfaces from the installed ASUS AuraSDK type
    // library. Bind by dispatch ID to keep the dynamic compiler off the hot path.
    [ComImport, Guid("B9A57A8A-7CAF-46D8-960B-2328330FE8C6"), InterfaceType(ComInterfaceType.InterfaceIsIDispatch)]
    interface ISdk
    {
        [DispId(1)] IDevices Enumerate(uint type);
        [DispId(2)] void SwitchMode();
        [DispId(3)] void ReleaseControl(uint reserved);
        [DispId(5)] int RequireDeviceControlState(uint type);
    }
    [ComImport, Guid("87FC56AB-99CA-4FD3-B561-2EEDD719DA57"), InterfaceType(ComInterfaceType.InterfaceIsIDispatch)]
    interface IDevices
    {
        [DispId(2)] int Count { get; }
        [DispId(0)] IDevice this[int i] { get; }
    }
    [ComImport, Guid("6A30D789-F5DA-4F26-BF09-6DFB9DEDF91E"), InterfaceType(ComInterfaceType.InterfaceIsIDispatch)]
    interface IDevice
    {
        [DispId(7)] ILights Lights { get; }
        [DispId(8)] uint Type { get; }
        [DispId(1)] void Apply();
    }
    [ComImport, Guid("003065BC-B562-454E-ADCB-A9B70042D486"), InterfaceType(ComInterfaceType.InterfaceIsIDispatch)]
    interface ILights
    {
        [DispId(2)] int Count { get; }
        [DispId(0)] ILight this[int i] { get; }
    }
    [ComImport, Guid("9AF6260E-4311-417D-B3EF-B85A34CF3244"), InterfaceType(ComInterfaceType.InterfaceIsIDispatch)]
    interface ILight
    {
        [DispId(1)] byte Red { get; }
        [DispId(2)] byte Green { get; }
        [DispId(3)] byte Blue { get; }
        [DispId(5)] uint Color { get; set; }
    }
    ISdk? sdk;
    IDevice? device;
    readonly List<object> owned = [];
    readonly List<ILight> lights = [];
    bool acquired;
    double nextCheck;
    public int Count => lights.Count;
    public bool Released { get; private set; }
    public static bool Installed => Type.GetTypeFromProgID("aura.sdk") != null;
    T Own<T>(T value) where T : class { owned.Add(value); return value; }
    public AuraDevice()
    {
        try
        {
            Type type = Type.GetTypeFromProgID("aura.sdk") ?? throw new NotSupportedException();
            sdk = (ISdk)Own(Activator.CreateInstance(type)!);
            var available = Own(sdk.Enumerate(Notebook));
            if (available.Count == 0) throw new NotSupportedException();
            sdk.SwitchMode();
            acquired = true;
            var devices = Own(sdk.Enumerate(Notebook));
            device = Own(devices[0]);
            if (device.Type != Notebook) throw new NotSupportedException();
            var channels = Own(device.Lights);
            int count = channels.Count;
            if (count is < 4 or > 64) throw new NotSupportedException();
            for (int i = 0; i < count; i++) lights.Add(Own(channels[i]));
        }
        catch { Dispose(); throw; }
    }
    public void Apply(uint[] colors)
    {
        if (colors.Length != Count) throw new ArgumentException(nameof(colors));
        if (Time.Now >= nextCheck)
        {
            if (sdk!.RequireDeviceControlState(Notebook) != 1) throw new InvalidOperationException();
            nextCheck = Time.Now + 1200;
        }
        for (int i = 0; i < Count; i++) lights[i].Color = colors[i];
        device!.Apply();
    }
    public bool BufferMatches(uint[] colors)
    {
        for (int i = 0; i < Count; i++)
        {
            var l = lights[i];
            if (l.Red != (byte)colors[i] || l.Green != (byte)(colors[i] >> 8) || l.Blue != (byte)(colors[i] >> 16)) return false;
        }
        return true;
    }
    public void Dispose()
    {
        if (acquired)
        {
            acquired = false;
            try { sdk!.ReleaseControl(0u); Released = sdk.RequireDeviceControlState(Notebook) == 0; }
            catch (COMException) { }
        }
        for (int i = owned.Count - 1; i >= 0; i--)
            if (Marshal.IsComObject(owned[i])) Marshal.ReleaseComObject(owned[i]);
        lights.Clear(); owned.Clear(); sdk = null; device = null;
    }
}

// Single-slot mailbox. A slow COM call drops intermediate samples rather than
// making lyrics wait or replaying old beats when the service becomes available.
public sealed class AuraSync(Func<INotebookOutput>? open = null) : IDisposable
{
    readonly object gate = new();
    Thread? thread;
    NotebookLight? latest;
    double received;
    bool stop;
    int epoch;
    public volatile bool Connected;
    public volatile string Status = "Waiting for playback";
    public void Set(NotebookLight? frame)
    {
        lock (gate)
        {
            if (frame is { Brightness: <= 0 }) frame = null;
            if (stop || frame == null && latest == null) return;
            if (frame == null) epoch++;
            latest = frame;
            received = Time.Now;
            if (thread == null)
            {
                thread = new(Loop) { IsBackground = true, Name = "Afterglow ASUS Aura" };
                thread.SetApartmentState(ApartmentState.MTA);
                thread.Start();
            }
            Monitor.Pulse(gate);
        }
    }
    void Loop()
    {
        INotebookOutput? output = null;
        uint[] colors = [];
        int session = -1;
        double refresh = 0;
        double next = 0;
        void Release()
        {
            Connected = false;
            try { output?.Dispose(); }
            catch { Status = "Aura release unavailable"; }
            output = null;
        }
        try
        {
            while (true)
            {
                NotebookLight frame;
                int version;
                lock (gate)
                {
                    if (stop) break;
                    double now = Time.Now;
                    if (now - received > 1750) latest = null;
                    if (latest == null && output == null) { Monitor.Wait(gate); continue; }
                    if (latest != null && (output == null || session == epoch) && now < next)
                    {
                        Monitor.Wait(gate, (int)Math.Ceiling(next - now)); continue;
                    }
                    version = epoch;
                    frame = latest.GetValueOrDefault();
                }
                if (output != null && (version != session || frame.Brightness <= 0))
                {
                    Status = "Waiting for playback"; Release(); next = 0; continue;
                }
                try
                {
                    if (output == null)
                    {
                        Status = "Connecting to ASUS Aura…";
                        output = open != null ? open() : new AuraDevice();
                        session = version; refresh = 0;
                        colors = new uint[output.Count];
                        Connected = true;
                        Status = $"Aura connected · {colors.Length} channels";
                        continue; // Recheck playback after the COM activation.
                    }
                    next = Time.Now + 50;
                    bool changed = Time.Now >= refresh;
                    for (int i = 0; i < colors.Length; i++)
                    {
                        uint color = frame.Channel(i, colors.Length);
                        changed |= colors[i] != color;
                        colors[i] = color;
                    }
                    if (changed) { output.Apply(colors); refresh = Time.Now + 800; }
                }
                catch (Exception e)
                {
                    Release();
                    Status = e is NotSupportedException ? "ASUS notebook lighting unavailable" : $"Aura unavailable · {e.HResult:X8} · retrying";
                    next = Time.Now + (e is NotSupportedException ? 60000 : 10000);
                }
            }
        }
        finally { Release(); }
    }
    public void Dispose()
    {
        lock (gate) { stop = true; Monitor.PulseAll(gate); }
        thread?.Join(1500);
    }
}
