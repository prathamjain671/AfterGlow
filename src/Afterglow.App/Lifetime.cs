using System.Runtime.InteropServices;
using Microsoft.Win32;
namespace Afterglow;

static partial class Program
{
    static int Start(Application app, string[] args)
    {
        bool test = args.Contains("--self-test"), safe = args.Contains("--safe-mode"), demo = args.Contains("--demo"), bench = args.Contains("--benchmark");
        string dir = Data;
        if (test || bench) Data = Path.Combine(Data, test ? "Smoke" : "Bench");
        Directory.CreateDirectory(Data);
        app.Resources.MergedDictionaries.Add(new ResourceDictionary { Source = new Uri("/AfterGlow;component/Theme.xaml", UriKind.Relative) });
        using var signal = new EventWaitHandle(false, EventResetMode.AutoReset, @"Local\Afterglow.Windows.1" + (test ? "Test" : bench ? "Bench" : "") + Instance, out bool first);
        if (!first) { signal.Set(); return 0; }
        if (args.Contains("--signal-only")) return 3;
        var store = new Store(Data);
        var prefs = safe || test || bench ? new Prefs() : store.Load();
        if (safe) { prefs.Visual.Glow = prefs.Visual.Lyrics = false; prefs.Capture = "Off"; prefs.Online = false; prefs.SpotifyLyrics = Catalogue.Disabled; }
        var shell = new Shell(store, prefs, demo || test || bench, safe || test || bench);
        app.MainWindow = shell;
        var waiter = ThreadPool.RegisterWaitForSingleObject(signal, (_, _) => app.Dispatcher.BeginInvoke(shell.Open), null, -1, false);
        app.Startup += async (_, _) =>
        {
            try
            {
                shell.Init();
                if (bench) { await shell.Benchmark(args); shell.Exit(); return; }
                if (!args.Contains("--tray") || test || safe) shell.Open();
                if (test)
                {
                    await Task.Delay(800);
                    if (shell.Frames < 2 || !shell.Tray.Visible) throw new InvalidOperationException("Tray or preview");
                    shell.Close(); await Task.Delay(150); if (shell.IsVisible) throw new InvalidOperationException("Close");
                    using (var second = Process.Start(new ProcessStartInfo(Environment.ProcessPath!, "--self-test --signal-only") { UseShellExecute = false, CreateNoWindow = true }))
                    {
                        await second!.WaitForExitAsync().WaitAsync(TimeSpan.FromSeconds(10)); await Task.Delay(180);
                        if (!shell.IsVisible || second.ExitCode != 0) throw new InvalidOperationException("Second instance");
                    }
                    shell.Open(); shell.Apply("Orbit"); await Task.Delay(300); shell.ChangeTab(2); shell.ChangeTab(3); shell.ChangeTab(1); shell.ChangeTab(0);
                    Review.Save(Review.Render((FrameworkElement)shell.Content, 1040, 710), Path.Combine(Data, "shell.png"));
                    shell.Mini(); await Task.Delay(150); shell.HideAll();
                    await shell.CheckRecovery();
                    var settings = new Prefs { Reduced = true }; store.Save(settings); if (!store.Load().Reduced) throw new InvalidDataException("Persistence");
                    File.WriteAllText(Path.Combine(dir, "self-test.txt"), $"PASS · {DateTimeOffset.Now:u} · offline preview, tray, close, second-launch activation, settings, mini, hide · {shell.Frames} scheduler ticks");
                    shell.Exit();
                }
            }
            catch (Exception ex) { File.WriteAllText(Path.Combine(dir, "self-test.txt"), "FAIL " + ex.GetType().Name + " " + ex.HResult + " " + ex.StackTrace); shell.Exit(1); }
        };
        int code = app.Run(); waiter.Unregister(null); return code;
    }
}
sealed class Pacer : IDisposable
{
    [DllImport("kernel32", CharSet = CharSet.Unicode)] static extern nint CreateWaitableTimerEx(nint attr, string? name, uint flags, uint access);
    [DllImport("kernel32")] static extern bool SetWaitableTimer(nint h, ref long due, int period, nint routine, nint arg, bool resume);
    [DllImport("kernel32")] static extern uint WaitForSingleObject(nint h, uint ms);
    [DllImport("kernel32")] static extern bool CloseHandle(nint h);
    readonly AutoResetEvent start = new(false);
    readonly Thread thread;
    volatile int fps;
    volatile bool stop;
    public int Fps { get => fps; set { if (value != fps) { fps = value; start.Set(); } } }
    public Pacer(Dispatcher d, Action draw)
    {
        thread = new Thread(() =>
        {
            var timer = CreateWaitableTimerEx(0, null, 2, 0x1F0003);
            double target = Time.Now; int pending = 0;
            while (!stop)
            {
                int rate = fps; if (rate == 0) { start.WaitOne(); target = Time.Now; continue; }
                target += 1000d / rate; double wait = target - Time.Now;
                if (wait < 0) target = Time.Now;
                else
                {
                    long due = -(long)Math.Max(1, wait * 10000);
                    if (timer != 0 && SetWaitableTimer(timer, ref due, 0, 0, 0, false)) WaitForSingleObject(timer, 150);
                    else Thread.Sleep((int)wait);
                }
                if (!stop && fps != 0 && Interlocked.Exchange(ref pending, 1) == 0) d.BeginInvoke(DispatcherPriority.Render, () => { try { if (!stop && fps != 0) draw(); } finally { Interlocked.Exchange(ref pending, 0); } });
            }
            if (timer != 0) CloseHandle(timer);
        })
        { IsBackground = true, Name = "Afterglow frame pacing" }; thread.Start();
    }
    public void Dispose() { stop = true; start.Set(); thread.Join(300); start.Dispose(); }
}
partial class Shell : Window
{
    public Engine E;
    public Prefs P => E.P;
    readonly Store store; readonly bool isolated;
    public readonly Types Types = new();
    public readonly Forms.NotifyIcon Tray = new();
    readonly List<Host> hosts = [];
    readonly DispatcherTimer watchdog = new() { Interval = TimeSpan.FromMilliseconds(350) }, saveTimer = new() { Interval = TimeSpan.FromMilliseconds(460) }, topology = new() { Interval = TimeSpan.FromMilliseconds(300) };
    Pacer pacer; bool exiting, awake, locked, displayOff, sleeping;
    readonly WorkMode work = new();
    public double DesktopOpacity { get; private set; } = 1;
    Host? second;
    bool dismissed;
    void PickSecond()
    {
        int index = WorkMode.Destination(P.SecondCinema, hosts.Select(h => (h.Screen.Primary, h.Target.Mirrored)).ToArray());
        second = index >= 0 ? hosts[index] : null;
        dismissed = false;
    }
    void ToggleSecond(bool on)
    {
        ExitCinema(); P.SecondCinema = on; PickSecond();
        if (second != null) { E.Hidden = false; OpenSecond(); }
        Menu(); Save();
    }
    void OpenSecond()
    {
        if (second == null) return;
        second.BlackView = false;
        second.Active = second.Dedicated = true;
    }
    public double Deadline;
    public double Fade => E.Reduced || E.Playing ? 0 : Math.Clamp(1 - (Time.Now - pauseAt) / 350, 0, 1);
    public int Frames;
    double last, measuredAt, pauseAt = -1000; bool previouslyPlaying; int count, dropped; double frequency;
    nint handle, power;
    Window? compact; Transport? mini;
    string collisions = "";
    Dictionary<string, Output>? undoScreens;
    Look? undo;
    readonly List<double> intervals = []; bool measuring;
    public Shell(Store store, Prefs prefs, bool demo, bool isolated)
    {
        this.store = store; this.isolated = isolated; E = new(prefs, Program.Data) { DemoMode = demo, SampleMode = demo || !File.Exists(Path.Combine(Program.Data, "settings.json")) };
        Theme(this); Title = "AfterGlow"; Width = 1050; Height = 752; MinWidth = 760; MinHeight = 520;
        pacer = new(Dispatcher, () => Draw(false));
        Closing += (_, a) => { if (!exiting) { a.Cancel = true; Hide(); Watch(); } };
        Activated += (_, _) => Draw(true); Deactivated += (_, _) => Draw(true);
        watchdog.Tick += (_, _) => Watch();
        saveTimer.Tick += (_, _) => { saveTimer.Stop(); Write(); };
        topology.Tick += (_, _) => { topology.Stop(); Reconcile(); ChangeTab(tab); };
    }
    int mediaQueued;
    void MediaSignal()
    {
        if (Interlocked.Exchange(ref mediaQueued, 1) != 0) return;
        Dispatcher.BeginInvoke(DispatcherPriority.Normal, () =>
        {
            Interlocked.Exchange(ref mediaQueued, 0);
            if (!exiting && !E.Suspended) Watch();
        });
    }
    public void Init()
    {
        handle = new WindowInteropHelper(this).EnsureHandle();
        HwndSource.FromHwnd(handle).AddHook(Hook);
        var guid = new Guid("6fe69556-704a-47a0-8f24-c28d936fda47");
        power = Native.RegisterPowerSettingNotification(handle, ref guid, 0);
        SystemEvents.DisplaySettingsChanged += DisplayChange; SystemEvents.SessionSwitch += SessionChange; SystemEvents.PowerModeChanged += PowerChange;
        Reconcile(); E.Configure(); Build(); Hotkeys(); E.Media.Signaled += MediaSignal;
        Tray.Icon = System.Drawing.Icon.ExtractAssociatedIcon(Environment.ProcessPath!) ?? System.Drawing.SystemIcons.Application;
        Tray.DoubleClick += (_, _) => Open(); Tray.Visible = true; Menu();
        watchdog.Start(); Watch();
    }
    public void Open() { Show(); if (WindowState == WindowState.Minimized) WindowState = WindowState.Normal; Activate(); Watch(); }
    public void Save() { saveTimer.Stop(); saveTimer.Start(); Draw(true); }
    void Write() { if (!isolated) try { store.Save(P); } catch { E.Message = "Settings could not be saved"; } }
    void DisplayChange(object? sender, EventArgs a) => Dispatcher.BeginInvoke(() => { topology.Stop(); topology.Start(); });
    void SessionChange(object sender, SessionSwitchEventArgs a) => Dispatcher.BeginInvoke(() =>
    {
        if (a.Reason is SessionSwitchReason.SessionLock or SessionSwitchReason.ConsoleDisconnect or SessionSwitchReason.RemoteDisconnect or SessionSwitchReason.SessionLogoff) locked = true;
        if (a.Reason is SessionSwitchReason.SessionUnlock or SessionSwitchReason.ConsoleConnect or SessionSwitchReason.RemoteConnect) locked = false; Suspend();
    });
    void PowerChange(object sender, PowerModeChangedEventArgs a) => Dispatcher.BeginInvoke(() =>
    {
        if (a.Mode == PowerModes.Suspend) sleeping = true; if (a.Mode == PowerModes.Resume) sleeping = false; Suspend();
    });
    void Suspend()
    {
        E.Suspended = displayOff || locked || sleeping;
        if (!E.Suspended) { E.Resync(); E.Audio.Retry(); } else E.Audio.Set(null);
        Watch(); Draw(true);
    }
    void Reconcile()
    {
        var active = hosts.Where(h => h.Active && !h.Dedicated).Select(h => h.Target.Key).ToHashSet();
        foreach (var h in hosts) h.Dispose(); hosts.Clear();
        var targets = Displays.Active(); bool fresh = P.Screens.Count == 0;
        foreach (var s in Forms.Screen.AllScreens)
        {
            var t = targets.GetValueOrDefault(s.DeviceName) ?? new Target(s.DeviceName, s.DeviceName, s.Primary, 60, false);
            if (!P.Screens.ContainsKey(t.Key)) P.Screens[t.Key] = new() { Enabled = fresh && s.Primary, Destination = fresh && s.Primary };
            hosts.Add(new(this, s, t) { Active = active.Contains(t.Key) });
        }
        hosts.Sort((a, b) => b.Target.Internal.CompareTo(a.Target.Internal));
        PickSecond(); if (Tray.Visible) Menu();
    }
    nint Hook(nint h, int msg, nint w, nint l, ref bool handled)
    {
        if (msg == 0x312)
        {
            switch ((int)w) { case 1: HideAll(); break; case 2: P.Visual.Lyrics = !P.Visual.Lyrics; Save(); break; case 3: P.Visual.Glow = !P.Visual.Glow; Save(); break; case 4: Cinema(); break; }
            ChangeTab(tab); handled = true;
        }
        else if (msg == 0x218 && w == 0x8013 && l != 0) { displayOff = Marshal.ReadInt32(l, 20) == 0; Suspend(); }
        else if (msg == 0x2E0) DisplayChange(this, EventArgs.Empty);
        return 0;
    }
    void Hotkeys()
    {
        collisions = ""; int id = 0;
        foreach (string name in new[] { "Hide", "Lyrics", "Glow", "Cinema" })
        {
            Native.UnregisterHotKey(handle, ++id); string s = P.Keys.GetValueOrDefault(name, "");
            if (isolated || string.IsNullOrEmpty(s)) continue;
            if (!Enum.TryParse<Key>(s, true, out var key) || !Native.RegisterHotKey(handle, id, 0x4007, (uint)KeyInterop.VirtualKeyFromKey(key))) collisions += name + " unavailable. ";
        }
    }
    public void HideAll()
    {
        E.Hidden = !E.Hidden; if (E.Hidden) compact?.Hide(); else compact?.Show(); Watch(); Draw(true); Menu(); if (hide != null) hide.Content = E.Hidden ? "Restore" : "Hide everything";
    }
    public void Cinema() => CinemaView(false);
    void CinemaView(bool black)
    {
        if (hosts.Any(h => h.Active)) { ExitCinema(); return; }
        E.Hidden = false;
        if (!black && second != null) { OpenSecond(); Watch(); Draw(true); return; }
        foreach (var h in hosts.Where(h => h.O.Enabled && h.O.Destination))
        {
            h.BlackView = black;
            if (h.O.Background == "Desktop") h.O.Background = "Cover";
            h.Active = true;
        }
        if (!hosts.Any(h => h.Active)) { E.Message = "Choose a Cinema destination in Displays"; Open(); ChangeTab(2); return; }
        Watch(); Draw(true);
    }
    public void ExitCinema(Host? only = null)
    {
        if (only == null || only == second) dismissed = true;
        foreach (var h in hosts.Where(h => only == null || h == only)) { h.Active = h.BlackView = h.Dedicated = false; h.CloseCinema(); }
        Deadline = 0; Watch(); Draw(true);
    }
    public void Accept() { Deadline = 0; foreach (var h in hosts) h.CloseCinema(); Save(); }
    public void Revert() { Deadline = 0; if (undoScreens != null) { P.Screens = undoScreens; undoScreens = null; } ExitCinema(); ChangeTab(2); Save(); }
    void Keep(bool on)
    {
        if (awake == on) return;
        if (Native.SetThreadExecutionState(on ? 0x80000002u : 0x80000000u) != 0) awake = on; else E.Message = "Display request unavailable";
    }
    void Watch()
    {
        if (exiting) return;
        if (Deadline > 0 && Time.Now >= Deadline) Revert();
        if (second != null && !dismissed && !E.Hidden && E.Playing && !hosts.Any(h => h.Active))
            OpenSecond();
        foreach (var h in hosts) h.Check();
        if (E.Playing != previouslyPlaying)
        {
            previouslyPlaying = E.Playing; pauseAt = E.Playing || E.Session.Track == null ? -1000 : Time.Now; Draw(true);
        }
        bool visible = !E.Hidden && !E.Suspended && hosts.Any(h => h.Enabled && !h.Suppressed);
        bool light = visible && P.Visual.Glow && P.Visual.Motion != "Off" && hosts.Any(h => h.Enabled && (h.O.Rim || h.Dedicated) && !h.Suppressed);
        E.Watch(light && P.Visual.Motion == "Music" && !E.Reduced);
        Keep(P.Awake && E.Playing && !E.DemoMode && !E.Hidden);
        bool preview = IsVisible && WindowState != WindowState.Minimized && !E.Suspended;
        bool run = preview && (E.SampleMode || E.Playing) || visible && (E.Playing && (light || P.Visual.Lyrics || hosts.Any(h => h.Active)) || light && P.Ambient);
        int cap = Forms.SystemInformation.PowerStatus.PowerLineStatus == Forms.PowerLineStatus.Offline ? 30 : 60;
        int fps = !run ? 0 : E.Reduced || !E.Playing && !preview || P.Visual.Motion == "Idle" ? 20 : cap;
        if (!preview && !light && DesktopOpacity == 0 && P.HideWhileWorking && !hosts.Any(h => h.Active) && Native.IdleMilliseconds() < P.IdleSeconds * 1000) fps = 0;
        if (!preview && (!P.Visual.Lyrics || !E.Playing) && !hosts.Any(h => h.Active) && (P.Visual.Motion == "Still" || E.Reduced)) fps = 0;
        if (!E.Suspended && !E.Hidden && Time.Now - pauseAt < 355) fps = 60;
        if (Testing && !E.Suspended && !E.Hidden) fps = Math.Max(fps, 20);
        if (fps == 0 && !isolated && auraInstalled)
        {
            if (!E.Playing || E.Suspended || E.Hidden) aura.Set(null);
            else if (light && P.AsusSync) Notebook(E.Tick(Time.Now, E.DemoMode), true);
        }
        int before = pacer.Fps; pacer.Fps = fps;
        if (before != fps || fps == 0 && (preview || hosts.Any(h => h.Active)) && !E.Suspended || !visible && before != 0) Draw(true);
        if (preview) RefreshShell(); mini?.Refresh();
        var status = E.Hidden ? "Hidden" : E.DemoMode ? "Offline demo" : E.Session.Status + " · " + E.Audio.Status;
        string tip = "AfterGlow · " + status;
        if (Tray.Text != tip[..Math.Min(63, tip.Length)]) Tray.Text = tip[..Math.Min(63, tip.Length)];
    }
    void Draw(bool force)
    {
        if (exiting || preview == null) return;
        var now = Time.Now;
        if (!force) { if (last > 0 && now - last > 25) dropped++; if (measuring) intervals.Add(now - last); last = now; Frames++; count++; }
        if (now - measuredAt >= 1000) { frequency = count * 1000 / (now - measuredAt); count = 0; measuredAt = now; }
        var f = E.Tick(now, E.DemoMode);
        bool tracking = P.HideWhileWorking && !isolated;
        DesktopOpacity = second?.Dedicated == true ? 0 :
            work.Opacity(now, tracking ? Native.IdleMilliseconds() : 0, P.IdleSeconds, tracking, f.Reduced);
        foreach (var h in hosts) h.Render(f, IsActive, force);
        Notebook(f, force);
        if (!E.Suspended && IsVisible && WindowState != WindowState.Minimized)
        {
            var frame = E.SampleMode && !E.DemoMode ? Demo.At(E.SampleTime(now), E.Fixture) with { Phase = f.Phase, Reduced = E.Reduced } : f;
            preview.Edit = edit && hosts.Count > displayIndex ? hosts[displayIndex].O : null;
            if (!force && hover != null && E.SampleMode) hover.Set(frame, hoverLook, hoverOut, hoverName);
            else preview.Set(frame, P.Visual, previewOutput, selection);
            if (strip != null) strip.Set(frame, P.Visual, stripOutput);
        }
    }
    public async Task CheckRecovery()
    {
        if (!isolated) throw new InvalidOperationException();
        foreach (var host in hosts)
        {
            var area = host.Screen.Bounds;
            if (area.Width < 1 || area.Height < 1 || host.Dpi <= 0) throw new InvalidDataException();
        }
        for (int i = 0; i < 12; i++) { Close(); Open(); }
        foreach (string name in P.Presets.Keys.ToArray()) Apply(name);
        E.Hidden = false; locked = true; Suspend(); await Task.Delay(90);
        if (pacer.Fps != 0 || awake) throw new InvalidDataException("Suspension");
        locked = false; Suspend(); E.Hidden = true; Watch(); Draw(true);
    }
    public void Exit(int code = 0)
    {
        if (exiting) return; exiting = true; watchdog.Stop(); topology.Stop(); saveTimer.Stop(); E.Media.Signaled -= MediaSignal; pacer.Dispose(); Keep(false);
        SystemEvents.DisplaySettingsChanged -= DisplayChange; SystemEvents.SessionSwitch -= SessionChange; SystemEvents.PowerModeChanged -= PowerChange;
        for (int i = 1; i <= 4; i++) Native.UnregisterHotKey(handle, i);
        if (power != 0) Native.UnregisterPowerSettingNotification(power);
        aura.Dispose();
        Tray.Visible = false; Tray.Dispose(); foreach (var h in hosts) h.Dispose(); compact?.Close(); E.Dispose(); Write(); Types.Dispose(); Application.Current.Shutdown(code);
    }
    [DllImport("psapi")] static extern bool GetProcessMemoryInfo(nint process, [In, Out] long[] counters, int bytes);
    static double Working(Process p)
    {
        long[] mem = new long[13]; mem[0] = 104;
        return GetProcessMemoryInfo(p.Handle, mem, 104) ? mem[10] / 1048576d : 0;
    }
    public async Task Benchmark(string[] args)
    {
        int seconds = args.Contains("--quick") ? 10 : 120;
        var rows = new List<string> { "mode,seconds,cpuPercent,privateCommitMiB,privateWorkingMiB,handles,allocatedMBsec,scheduled,p95ms,late25ms" };
        foreach (var mode in args.Contains("--combined") ? new[] { "Combined" } : new[] { "Idle", "Rim", "Combined" })
        {
            E.Hidden = mode == "Idle"; P.Visual.Lyrics = mode == "Combined"; Watch(); Draw(true);
            await Task.Delay(seconds == 10 ? 2000 : 30000);
            using var p = Process.GetCurrentProcess(); var cpu = p.TotalProcessorTime; double start = Time.Now; long bytes = GC.GetTotalAllocatedBytes(); intervals.Clear(); measuring = true;
            await Task.Delay(seconds * 1000); measuring = false; p.Refresh();
            double elapsed = Time.Now - start; var sorted = intervals.Order().ToArray();
            rows.Add(FormattableString.Invariant($"{mode},{elapsed / 1000:F2},{(p.TotalProcessorTime - cpu).TotalMilliseconds * 100 / elapsed / Environment.ProcessorCount:F3},{p.PrivateMemorySize64 / 1048576d:F1},{Working(p):F1},{p.HandleCount},{(GC.GetTotalAllocatedBytes() - bytes) / elapsed / 1000:F2},{sorted.Length},{sorted.ElementAtOrDefault((int)(sorted.Length * .95)):F2},{sorted.Count(x => x > 25)}"));
            File.WriteAllLines(Path.Combine(Program.Data, "metrics.csv"), rows);
        }
    }
}
