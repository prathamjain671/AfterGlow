using NAudio.CoreAudioApi;
using NAudio.Wave;
using System.Diagnostics;
namespace Afterglow;

public record Endpoint(string Id, string Name);
public record Request(string Mode, string Device, string Player, uint Pid);
public sealed class Audio : IAudioAnalyzer, IDisposable
{
    volatile Features value = new();
    public Features Latest => value.Decay(Time.Now);
    public volatile string Status = "Off", Output = "", OutputId = "";
    public volatile Endpoint[] Devices = [];
    public volatile uint[] Processes = [];
    volatile Request? request;
    readonly CancellationTokenSource stop = new();
    readonly Task worker;
    int reset;
    public Audio() { worker = Task.Run(Work); }
    public void Set(Request? r) { request = r; }
    public void Retry() => Interlocked.Exchange(ref reset, 1);
    public static void Volume(float volume) { using var e = new MMDeviceEnumerator(); using var d = e.GetDefaultAudioEndpoint(DataFlow.Render, Role.Multimedia); d.AudioEndpointVolume.MasterVolumeLevelScalar = Math.Clamp(volume, 0, 1); }
    static uint[] Candidates(MMDevice d, string name)
    {
        var ids = new HashSet<uint>();
        var sessions = d.AudioSessionManager.Sessions;
        for (int i = 0; i < sessions.Count; i++) try
            {
                using var s = sessions[i]; uint id = s.GetProcessID;
                if (id == 0 || (int)s.State != 1) continue;
                using var p = Process.GetProcessById((int)id);
                if (p.ProcessName.Equals(name.Replace(" ", ""), StringComparison.OrdinalIgnoreCase)) ids.Add(id);
            }
            catch { }
        return ids.ToArray();
    }
    sealed class Blocks
    {
        public readonly float[][] Slots = Enumerable.Range(0, 16).Select(_ => new float[32768]).ToArray();
        public readonly int[] Sizes = new int[16];
        public int Write, Read, Overflow;
        public void Receive(ReadOnlySpan<byte> buffer, AudioClientBufferFlags flags)
        {
            int n = buffer.Length / 4; if (((int)flags & 1) != 0) Interlocked.Exchange(ref Overflow, 1);
            if (n <= 0) return;
            if (n > 32768 || Write - Volatile.Read(ref Read) >= 16) { Interlocked.Exchange(ref Overflow, 1); return; }
            int i = Write & 15; if (((int)flags & 2) != 0) Array.Clear(Slots[i], 0, n); else System.Runtime.InteropServices.MemoryMarshal.Cast<byte, float>(buffer).CopyTo(Slots[i]); Sizes[i] = n;
            Volatile.Write(ref Write, Write + 1);
        }
    }
    async Task Work()
    {
        var token = stop.Token;
        try
        {
            using var devices = new MMDeviceEnumerator();
            using var changes = devices.CreateNotificationClient(true);
            changes.DeviceAdded += (_, _) => Retry(); changes.DeviceRemoved += (_, _) => Retry(); changes.DefaultDeviceChanged += (_, _) => Retry(); changes.DeviceStateChanged += (_, _) => Retry();
            int attempts = 0; bool enumerate = true;
            while (!token.IsCancellationRequested)
            {
                try
                {
                    if (Interlocked.Exchange(ref reset, 0) == 1) { enumerate = true; await Task.Delay(275, token); }
                    if (enumerate)
                    {
                        Devices = devices.EnumerateAudioEndPoints(DataFlow.Render, DeviceState.Active).Select(d => { using (d) return new Endpoint(d.ID, d.FriendlyName); }).ToArray();
                        using var def = devices.GetDefaultAudioEndpoint(DataFlow.Render, Role.Multimedia); Output = def.FriendlyName; OutputId = def.ID; enumerate = false;
                    }
                    var r = request; if (r == null) { Status = "Off"; await Task.Delay(500, token); continue; }
                    using var d = r.Device == "" ? devices.GetDefaultAudioEndpoint(DataFlow.Render, Role.Multimedia) : devices.GetDevice(r.Device);
                    Output = d.FriendlyName; OutputId = d.ID;
                    var b = new WasapiRecorderBuilder().WithSharedMode().WithBufferLength(30).WithFormat(WaveFormat.CreateIeeeFloatWaveFormat(48000, 2));
                    uint pid = 0;
                    if (r.Mode == "Selected player")
                    {
                        if (!OperatingSystem.IsWindowsVersionAtLeast(10, 0, 20348)) { Status = "Process loopback unavailable"; await Task.Delay(2500, token); continue; }
                        Processes = Candidates(d, r.Player); pid = Processes.Contains(r.Pid) ? r.Pid : Processes.Length == 1 ? Processes[0] : 0;
                        if (pid == 0) { Status = Processes.Length > 1 ? "Choose an audio process" : "Player audio unavailable"; await Task.Delay(1100, token); continue; }
                        b.WithProcessLoopback(pid, ProcessLoopbackMode.IncludeTargetProcessTree);
                    }
                    else if (r.Mode == "All sound on this output") b.WithDevice(d).WithLoopbackCapture();
                    else { await Task.Delay(500, token); continue; }
                    using var rec = await b.BuildAsync();
                    var fmt = rec.WaveFormat; if (fmt.BitsPerSample != 32 || fmt.Channels != 2 || fmt.Encoding != WaveFormatEncoding.IeeeFloat) throw new InvalidDataException();
                    var queue = new Blocks(); var spectrum = new Spectrum(fmt.SampleRate); int ended = 0;
                    CaptureDataAvailableHandler receive = (buffer, flags, _, _) => queue.Receive(buffer, flags); rec.DataAvailable += receive; rec.RecordingStopped += (_, _) => Interlocked.Exchange(ref ended, 1);
                    if (request != r || token.IsCancellationRequested) continue;
                    rec.StartRecording(); attempts = 0; double check = Time.Now, lastSignal = 0;
                    while (!token.IsCancellationRequested && request == r && Volatile.Read(ref reset) == 0 && Volatile.Read(ref ended) == 0)
                    {
                        if (Interlocked.Exchange(ref queue.Overflow, 0) != 0) { Volatile.Write(ref queue.Read, Volatile.Read(ref queue.Write)); spectrum = new(fmt.SampleRate); }
                        while (queue.Read != Volatile.Read(ref queue.Write))
                        {
                            int i = queue.Read & 15; var samples = queue.Slots[i];
                            for (int j = 0; j + 1 < queue.Sizes[i]; j += 2) if (spectrum.Push(samples[j], samples[j + 1])) value = spectrum.Current with { At = Time.Now };
                            Volatile.Write(ref queue.Read, queue.Read + 1);
                        }
                        if (Latest.Level > .001) lastSignal = Time.Now;
                        Status = Time.Now - lastSignal > 900 ? "No usable output audio" : r.Mode;
                        if (pid != 0 && Time.Now - check > 3000) { check = Time.Now; using var device = devices.GetDevice(d.ID); if (!Candidates(device, r.Player).Contains(pid)) break; }
                        await Task.Delay(6, token);
                    }
                    rec.DataAvailable -= receive; rec.StopRecording(); value = new();
                    if (ended != 0) await Task.Delay(750, token);
                }
                catch (Exception e) when (!token.IsCancellationRequested)
                {
                    Status = "Output unavailable · " + e.GetType().Name; value = new(); enumerate = true;
                    await Task.Delay(Math.Min(8000, 500 << Math.Min(attempts++, 4)), token);
                }
            }
        }
        catch (OperationCanceledException) { }
        catch (Exception e) { Status = "Audio unavailable · " + e.GetType().Name; }
    }
    public void Dispose() { stop.Cancel(); worker.Wait(1500); stop.Dispose(); }
}
