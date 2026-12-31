using System.Security.Cryptography;
using System.Text;
namespace Afterglow;

sealed class Engine : IDisposable
{
    public Prefs P;
    public readonly Sessions Media = new();
    public readonly Audio Audio = new();
    public readonly PlaybackClock Clock = new();
    readonly LrcProvider provider = new();
    readonly AutomaticLyrics automatic = new();
    public bool AutoSpotify => Session.Player == "Spotify" && P.SpotifyLyrics != Catalogue.Disabled;
    double retryAt = double.PositiveInfinity; int retries;
    readonly Generation generation = new();
    readonly CoverArchive archive = new();
    public string LookupInfo => archive.Status;
    public int OriginalResolution;
    public string ArtStatus = "Waiting";
    public bool FetchingArt;
    CancellationTokenSource? enlargement;
    public void SetHd(bool enable)
    {
        P.HdCovers = enable;
        enlargement?.Cancel();
        if (artBytes != null) _ = Decode(artBytes, Key, generation.Id, ++artId);
    }
    readonly Orbit orbit = new();
    readonly string folder;
    public State Session = new();
    public Lyrics Document = new([]);
    public Record[] Choices = [];
    public string LyricStatus = "Local files only", Message = "";
    public int Advance, OutputAdvance;
    public uint ProcessId;
    public bool DemoMode, SampleMode = true, Suspended, Hidden;
    public bool First = true;
    bool followAfterDemo;
    string previewTrack = "";
    public Art? Cover; public readonly Art Fixture = Art.Demo();
    public double DemoStart = Time.Now - 3300;
    public double SampleTime(double now) => (now - DemoStart) % 24500;
    public double? Position => Clock.Read(Time.Now);
    public void EnterDemo()
    {
        followAfterDemo = true; previewTrack = Session.Playing ? Key : "";
        lookup?.Cancel(); Audio.Set(null); generation.Next(""); Session = new(); Clock.Reset(); Manual = null; Cover = priorCover = null;
        artBytes = null; artId++; Document = new([]); Choices = []; LyricStatus = "Offline preview";
    }
    public string Key => Session.Track?.Key ?? "";
    public string Id => Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(Key)));
    public string Local => Path.Combine(folder, Id);
    byte[]? artBytes; double blendAt = -2000, previous = Time.Now;
    int arrangement = Random.Shared.Next();
    readonly PaletteHistory colors = new();
    Art? priorCover;
    double artAt;
    Pair from = Pair.Default, target = Pair.Default;
    int artId, request, clockEpoch;
    string output = "";
    public bool Reduced => P.Reduced || P.Visual.Quiet || !SystemParameters.ClientAreaAnimation || SystemParameters.HighContrast;
    public bool Playing => !Suspended && (DemoMode || Session.Playing);
    public double? Manual;
    double manualAt;
    public Engine(Prefs settings, string root)
    {
        P = settings; folder = Path.Combine(root, "Lyrics"); Media.Changed += Update;
    }
    public void Configure() { Media.Pin = P.Source; Media.Aliases = P.Aliases; Media.Refresh(); }
    public void Watch(bool reactive)
    {
        if (Suspended) { Audio.Set(null); return; }
        if (!DemoMode || followAfterDemo) _ = Media.Poll();
        if (!DemoMode && AutoSpotify && Playing && Time.Now >= retryAt) Reload();
        if (output != Audio.OutputId) { output = Audio.OutputId; OutputAdvance = P.Outputs.GetValueOrDefault(output); }
        Audio.Set(!Hidden && Playing && !DemoMode && reactive && P.Capture != "Off" ? new(P.Capture, P.Device, Session.Player, ProcessId) : null);
    }
    public void ClearCache() { automatic.Clear(); provider.Clear(); }
    Sample? seekOrigin; double seekAt; double? seekTo;
    public void ExpectSeek(double ms)
    {
        seekTo = ms; seekAt = Time.Now; seekOrigin = Session.Sample; Manual = null; Media.Refresh();
    }
    public void Resync() { Clock.Reset(); Manual = null; seekTo = null; Media.Refresh(); }
    public void Align(double ms) { Manual = ms; manualAt = Time.Now; }
    public double? Current(double now) => Manual.HasValue ? Manual + (Session.Playing ? now - manualAt : 0) : Clock.Read(now);
    void Update(State state)
    {
        if (Suspended) return;
        if (DemoMode)
        {
            if (!followAfterDemo) return;
            if (!state.Playing) { previewTrack = ""; return; }
            if (state.Player != "Spotify" || state.Track == null || state.Track.Key == previewTrack) return;
            DemoMode = SampleMode = followAfterDemo = false;
        }
        var old = Session; string key = state.Track?.Key ?? ""; bool changed = key != Key;
        if (Manual.HasValue && old.Playing != state.Playing) Align(Current(Time.Now) ?? 0);
        Session = state;
        if ((First || (changed && state.Player == "Spotify" && state.Playing)) && state.Track != null && !DemoMode) { SampleMode = false; First = false; }
        if (changed)
        {
            retries = 0; generation.Next(key); seekTo = null; Clock.Reset(); Manual = null; Advance = P.Songs.GetValueOrDefault(Id); artBytes = null; FetchingArt = false; ArtStatus = "Waiting"; OriginalResolution = 0; priorCover = Cover; Cover = null; artId++;
            arrangement = Random.Shared.Next(); colors.Begin(arrangement); artAt = Time.Now;
            // Allow the previous palette to dissolve directly into the next one.
            // Only use a track-specific fallback when the player provides no artwork.
            if (key == "") Blend(Pair.Default);
            else _ = MissingPalette(generation.Id, key);
            Reload();
        }
        else if (state.Track != null && (Math.Abs(state.Track.Duration - (old.Track?.Duration ?? 0)) > 2000 ||
                 (old.Track?.Duration <= 0 && state.Track.Duration > 0) || old.Track?.Album != state.Track.Album ||
                 (!old.Playing && state.Playing && AutoSpotify && Document.Lines.Length == 0 && LyricStatus == "Ready for Spotify playback"))) Reload();
        Clock.Sensitivity = P.Corrections.GetValueOrDefault(state.Player, 1);
        if (state.Sample is { } sample)
        {
            double now = Time.Now;
            if (seekTo.HasValue)
            {
                if (now - seekAt < 4000 && sample.Stamp == seekOrigin?.Stamp && sample.Position == seekOrigin.Position) return;
                Clock.Apply(sample, now, Math.Abs(sample.Position - seekTo.Value) < 3000);
                seekTo = null;
            }
            else Clock.Apply(sample, now);
        }
        else if (old.Sample != null) Clock.Reset();
        if (state.Art != null && state.Art != artBytes) { artBytes = state.Art; _ = Decode(state.Art, key, generation.Id, ++artId); }
    }
    async Task MissingPalette(int id, string key)
    {
        var token = generation.Token;
        await Task.Delay(1600);
        if (token.IsCancellationRequested || Cover != null || !generation.Current(id, key)) return;
        double a = Convert.ToByte(Id[..2], 16) * Math.Tau / 256;
        Blend(new(new(.7, .17 * Math.Cos(a), .17 * Math.Sin(a)),
            new(.78, .14 * Math.Cos(a + 1.55), .14 * Math.Sin(a + 1.55))));
    }
    async Task Decode(byte[] bytes, string key, int id, int serial)
    {
        try
        {
            var art = await Task.Run(() => Art.Decode(bytes));
            if (!generation.Current(id, key) || serial != artId) return;
            priorCover = Cover ?? priorCover;
            art = art with { Palette = colors.Choose(art.Palette) };
            Cover = art; artAt = Time.Now; Blend(art.Palette);
            OriginalResolution = art.Resolution; ArtStatus = "Player"; FetchingArt = false;
            if (art.Resolution >= 1800 || !P.HdCovers || !AutoSpotify || Session.Track is not { Eligible: true } track) return;
            enlargement?.Cancel(); enlargement?.Dispose();
            enlargement = CancellationTokenSource.CreateLinkedTokenSource(generation.Token);
            enlargement.CancelAfter(22000);
            var token = enlargement.Token;
            FetchingArt = true;
            try
            {
                await Task.Delay(750, token);
                Art? upgrade = null;
                string source = "Cover Art Archive";
                bool Matches(byte[] data)
                {
                    try
                    {
                        var candidate = Art.Decode(data);
                        if (candidate.Resolution <= art.Resolution || !art.Matches(candidate)) return false;
                        upgrade = candidate; return true;
                    }
                    catch { return false; }
                }
                await Task.Run(async () =>
                {
                    try { await archive.Resolve(track, Matches, token); }
                    catch (Exception ex) when (!token.IsCancellationRequested) { archive.Status = ex.GetType().Name; }
                    if (upgrade == null && track.Album.Length > 0)
                    {
                        source = "TheAudioDB";
                        await archive.AlbumArt(track, Matches, token);
                    }
                }, token);
                if (upgrade != null && !token.IsCancellationRequested && serial == artId && generation.Current(id, key) && P.HdCovers && AutoSpotify)
                {
                    priorCover = art; Cover = upgrade with { Palette = art.Palette };
                    ArtStatus = source; artAt = Time.Now;
                }
            }
            catch (Exception) { /* Player art remains available on a timeout or a missing match. */ }
            finally { if (serial == artId) FetchingArt = false; }
        }
        catch { if (serial == artId) Message = "Cover unavailable"; }
    }
    Pair Palette(double now) => from.Blend(target, Time.Ease((now - blendAt) / 950));
    void Blend(Pair pair) { double now = Time.Now; from = Palette(now); target = pair; blendAt = now; }
    CancellationTokenSource? lookup;
    public async void Reload(bool search = false)
    {
        lookup?.Cancel(); lookup?.Dispose(); lookup = CancellationTokenSource.CreateLinkedTokenSource(generation.Token);
        var ct = lookup.Token; int serial = ++request; var track = Session.Track; int id = generation.Id;
        retryAt = double.PositiveInfinity;
        Document = new([]); Choices = []; LyricStatus = "Waiting for a song";
        if (track == null) return;
        string file = Local; int window = P.Window; bool approx = P.Approximate;
        bool valid() => !ct.IsCancellationRequested && request == serial && generation.Current(id, track.Key);
        try
        {
            Lyrics? doc = null;
            if (!search && File.Exists(file))
            {
                doc = await Task.Run(() => { using var r = new StreamReader(file); var ext = r.ReadLine() ?? ".lrc"; return Parse.Read(r.ReadToEnd(), ext, window, (int)track.Duration); }, ct);
                if (!valid()) return; LyricStatus = "Local";
            }
            else if (!track.Eligible) LyricStatus = "Incomplete or non-song metadata";
            else if (AutoSpotify && !search && !(P.Online && P.Matches.ContainsKey(Id)))
            {
                if (!Session.Playing && Session.Sample == null) { LyricStatus = "Ready for Spotify playback"; return; }
                LyricStatus = "Finding synced lyrics…";
                var catalogue = P.SpotifyLyrics;
                await Task.Delay(300, ct);
                var match = await Task.Run(() => automatic.Resolve(track, catalogue, window, ct), ct);
                if (!valid()) return;
                doc = match.Document; LyricStatus = match.Status;
                if (doc == null && match.Status.Contains("unavailable") && retries < 2)
                    retryAt = Time.Now + (++retries == 1 ? 15000 : 60000);
            }
            else if (!P.Online) LyricStatus = "Local files only";
            else
            {
                LyricStatus = "Looking up lyrics…"; await Task.Delay(350, ct);
                string contact = P.Contact; long pin = search ? 0 : P.Matches.GetValueOrDefault(Id);
                var result = await Task.Run(() => provider.Find(track, contact, pin, search, ct), ct);
                if (!valid()) return;
                Choices = result.Choices; LyricStatus = result.Status;
                doc = await Task.Run(() => result.Selected?.Decode(window), ct);
            }
            if (doc != null && valid())
            {
                Document = approx ? doc.Estimate() : doc;
                LyricStatus += " · " + (approx && doc.Lines.Any(l => l.Words.Length == 0 && l.Text.Length != 0) ? "Approximate timing" : doc.Quality);
            }
        }
        catch (OperationCanceledException) { }
        catch (Exception e) { if (valid()) LyricStatus = "Timing unavailable · " + e.GetType().Name; }
    }
    public void Import(string text, string ext)
    {
        if (Key == "") throw new InvalidOperationException("Select a live song first");
        var doc = Parse.Read(text, ext, P.Window);
        if (doc.Lines.Length == 0 && doc.Plain.Trim() == "") throw new InvalidDataException("No supported lyrics");
        Directory.CreateDirectory(folder); File.WriteAllText(Local + ".tmp", ext + "\n" + text); File.Move(Local + ".tmp", Local, true); Reload();
    }
    public void ResetLocal() { if (File.Exists(Local)) File.Move(Local, Local + ".previous", true); P.Matches.Remove(Id); Reload(); }
    public Frame Tick(double now, bool sample)
    {
        double dt = Math.Max(0, now - previous) / 1000; previous = now;
        double t = SampleTime(now);
        var v = P.Visual; var sound = sample ? new Features(.55, .58, .6, .3, Math.Exp(-(t % 500) / 128), 120, now) : Audio.Latest;
        if (P.Sensitivity != 1) sound = sound with { Bass = Math.Min(1, sound.Bass * P.Sensitivity), Body = Math.Min(1, sound.Body * P.Sensitivity), Detail = Math.Min(1, sound.Detail * P.Sensitivity), Beat = Math.Min(1, sound.Beat * P.Sensitivity) };
        bool jump = clockEpoch != Clock.Epoch; clockEpoch = Clock.Epoch;
        var media = Current(now);
        double ms = sample ? t : media.HasValue ? media.Value + Advance + OutputAdvance : -1;
        var doc = sample ? Demo.Song : Document;
        if (Playing || P.Ambient || sample || SampleMode)
            orbit.Tick(Math.Min(dt, .1), sound, v.Motion, v.Speed, v.Beats, v.Reverse, Reduced, v.Reaction, doc.Pace(ms));
        double mix = sample || Reduced ? 1 : Time.Ease((now - artAt) / 1250);
        if (mix >= 1) priorCover = null;
        return new(now, ms, doc, sample ? Fixture.Palette : Palette(now), orbit.Phase, sound, sample ? Fixture : Cover,
            Reduced, jump, Key, P.Places, sample, arrangement, priorCover, mix);
    }
    public void Dispose() { Media.Changed -= Update; Media.Dispose(); enlargement?.Cancel(); enlargement?.Dispose(); lookup?.Cancel(); generation.Dispose(); Audio.Dispose(); }
}
