using System.Text.RegularExpressions;
namespace Afterglow;

partial class Shell
{
    TextBlock? lyricsNow;
    void LyricPanel()
    {
        var v = P.Visual;
        Section("While working");
        Add(Check("Hide lyrics while working", P.HideWhileWorking, x => { P.HideWhileWorking = x; Menu(); Save(); }),
            Slide("Idle delay   ·   seconds", P.IdleSeconds, 2, 60, x => { P.IdleSeconds = (int)x; Save(); }, 1));
        Info("Typing, scrolling or moving the pointer fades desktop lyrics. Cinema stays visible.");
        Section("Spotify lyrics");
        lyricsNow = Text(E.LyricStatus, 13, "#FFBF9D", true);
        string[] modes = ["Automatic", "LyricsDB", "Better Lyrics", "Off"];
        Add(lyricsNow, Pick("Spotify lyrics source", modes, modes[(int)P.SpotifyLyrics], s =>
        {
            bool wasEnabled = E.AutoSpotify;
            P.SpotifyLyrics = (Catalogue)Array.IndexOf(modes, s);
            if (wasEnabled != E.AutoSpotify) E.SetHd(P.HdCovers);
            if (P.SpotifyLyrics != Catalogue.Disabled) { P.Visual.Lyrics = true; E.ClearCache(); }
            E.Reload(); ChangeTab(1); Save();
        }));
        Info("Automatic checks LyricsDB, then Better Lyrics. They receive song details and your IP address. Playback time comes from Spotify on this PC.");
        Add(Row(Btn("Retry", () => { E.ClearCache(); E.Reload(); }), Btn("Local files only", () => { P.Online = false; P.SpotifyLyrics = Catalogue.Disabled; E.SetHd(false); E.Reload(); ChangeTab(1); Save(); }, !P.Online && P.SpotifyLyrics == Catalogue.Disabled)));
        Section("Timing");
        Info("Positive values show words earlier. Song and output corrections add together.");
        void Offset(int n) { E.Advance = Math.Clamp(n, -5000, 5000); ChangeTab(1); Draw(true); }
        Add(Slide("Song advance   ·   ms", E.Advance, -5000, 5000, x => { E.Advance = (int)x; Draw(true); }, 50),
        Row(Btn("−1 s", () => Offset(E.Advance - 1000)), Btn("−50", () => Offset(E.Advance - 50)), Btn("+50", () => Offset(E.Advance + 50)), Btn("+1 s", () => Offset(E.Advance + 1000)), Btn("Reset", () => Offset(0))),
        Btn("Remember for this recording", () => { if (E.Key != "") { P.Songs[E.Id] = E.Advance; Save(); } }),
        Slide("Output advance   ·   ms", E.OutputAdvance, -5000, 5000, x => { E.OutputAdvance = (int)x; Draw(true); }, 50),
        Btn("Remember for this output", () => { if (E.Audio.OutputId != "") { P.Outputs[E.Audio.OutputId] = E.OutputAdvance; Save(); } }),
        Row(Btn("Resync", E.Resync), Btn("Align manually", () => Prompt("Current position in seconds", "", x => { if (double.TryParse(x, out var s) && s is >= 0 and <= 86400) E.Align(s * 1000); }))),
        Check("Approximate timing", P.Approximate, x => { P.Approximate = x; E.Reload(); Save(); }),
        Slide("Reading limit   ·   seconds", P.Window / 1000d, 2, 12, x => { P.Window = (int)(x * 1000); E.Reload(); Save(); }, .5));
        Section("Type and colour");
        Add(Check("Use the full desktop for lyrics", v.Roam, x => { v.Roam = x; Save(); }));
        Info("Turn off to use the lyric area you set in Displays.");
        Add(Pick("Installed font", Fonts.SystemFontFamilies.Select(f => f.Source).Order().Distinct(), v.Font, x => { v.Font = x; Save(); }),
        Slide("Font scale", v.Scale, .5, 2, x => { v.Scale = x; Save(); }), Check("Match lyric colours to cover", v.AutoAccent, x => { if (!x) P.FollowSong = false; v.AutoAccent = x; Save(); }),
        Row(Btn("Base", () => Wheel(v.Base, x => { P.FollowSong = false; v.AutoAccent = false; v.Base = x; Save(); })), Btn("Highlight", () => Wheel(v.Accent, x => { P.FollowSong = false; v.AutoAccent = false; v.Accent = x; Save(); })), Btn("Secondary", () => Wheel(v.Secondary, x => { P.FollowSong = false; v.AutoAccent = false; v.Secondary = x; Save(); }))),
        Check("Solid contrast backing", v.Contrast, x => { v.Contrast = x; Save(); }), Row(Check("Symbols", v.Symbols, x => { v.Symbols = x; Save(); }), Check("Accent tiles", v.Tiles, x => { v.Tiles = x; Save(); })));
        Section("Conversation");
        Add(Pick("Message side", ["Grouped", "Left", "Right"], v.Side, x => { v.Side = x; Save(); }), Check("Highlight full message", v.Highlight, x => { v.Highlight = x; Save(); }), Check("Place cards", v.Cards, x => { v.Cards = x; Save(); }),
        Btn("Mark or clear current place", () =>
        {
            var l = E.Document; int i = l.Index((E.Current(Time.Now) ?? -1) + E.Advance + E.OutputAdvance);
            if (i < 0) return; string key = E.Key + "|" + l.Lines[i].Mark; Prompt("Place label · clear to remove", P.Places.GetValueOrDefault(key, ""), x => { if (x == "") P.Places.Remove(key); else P.Places[key] = x; Save(); });
        }), Btn("Return to automatic matching", () => { E.ResetLocal(); Save(); }));
        Section("Optional sources");
        Add(Row(Btn("Import file", Import), Btn("Tap to sync", Editor)), Btn("Configure LRCLIB…", Online, P.Online));
        if (P.Online) Add(Btn("Choose LRCLIB match", Matches));
    }
    void Online()
    {
        var input = Field("Project URL or contact email", P.Contact); var preview = Text("Afterglow/1.0 (" + P.Contact + ")", 12, "#FFBA98"); var warning = Text("", 12);
        input.TextChanged += (_, _) => preview.Text = "Afterglow/1.0 (" + input.Text.Trim() + ")";
        Window? w = null;
        w = Dialog("Online lyrics", Stack(Text("Enable LRCLIB", 20), Text("For each song, LRCLIB receives the title, artist, available album and duration, your IP address and the client identity below. No audio or artwork is sent."), Text("Public HTTPS project URL or approved email"), input, preview, warning, Btn("Approve and enable", () =>
        {
            var identity = input.Text.Trim(); if (!LrcProvider.Approved(identity)) { warning.Text = "Enter a valid public HTTPS URL or email."; return; }
            P.Contact = identity; P.Online = true; E.Reload(); Save(); w!.Close(); ChangeTab(1);
        }, true)), 440, 410); w.ShowDialog();
    }
    async void Matches()
    {
        if (!P.Online) { Online(); return; }
        string key = E.Key; if (key == "") { E.Message = "Choose a live song first"; return; }
        E.Reload(true); var list = Stack(Text("Searching…")); var w = Dialog("Select a recording", list, 620, 480); w.Show();
        while (w.IsVisible && E.LyricStatus.StartsWith("Looking")) await Task.Delay(100);
        if (!w.IsVisible || E.Key != key) return;
        list.Children.Clear(); list.Children.Add(Text(E.LyricStatus));
        foreach (var r in E.Choices)
        {
            var b = Btn(r.Description, () => { if (E.Key == key) { E.ResetLocal(); P.Matches[E.Id] = r.Id; E.ClearCache(); E.Reload(); Save(); } w.Close(); }); b.Content = Text(r.Description); list.Children.Add(b);
        }
        list.Children.Add(Btn("Refresh pinned record", () => { E.ClearCache(); E.Reload(); w.Close(); }));
    }
    void Import()
    {
        if (E.Key == "") { E.Message = "Play a local song before attaching a timing file"; return; }
        var picker = new Microsoft.Win32.OpenFileDialog { Filter = "Lyrics|*.lrc;*.ttml;*.xml;*.yaml;*.yml;*.lyricsfile;*.txt" };
        string key = E.Key;
        if (picker.ShowDialog() != true || E.Key != key) return;
        try
        {
            if (new FileInfo(picker.FileName).Length > Parse.Limit) throw new InvalidDataException();
            E.Import(File.ReadAllText(picker.FileName), Path.GetExtension(picker.FileName).ToLowerInvariant()); E.Message = "Local lyrics attached";
        }
        catch { E.Message = "Unable to import · check timing format and 2 MB limit"; }
    }
    void Editor()
    {
        var doc = E.Document; string key = E.Key;
        var input = Field("Lyrics", doc.Plain != "" ? doc.Plain : string.Join("\n", doc.Lines.Select(x => x.Text)));
        input.AcceptsReturn = true; input.TextWrapping = TextWrapping.Wrap; input.Height = 180; input.VerticalScrollBarVisibility = ScrollBarVisibility.Auto;
        List<(int line, string text)> tokens = []; var taps = new List<int>(); int? end = null; bool words = false;
        var focus = Btn("Start tapping", () => { }); var message = Text("Focus Start tapping, then use Space at each onset.", 14, "#FFBA98", true);
        var view = new Surface(Types) { Preview = true, Height = 180 }; Lyrics? previewDoc = null;
        var timer = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(40) };
        timer.Tick += (_, _) => { if (previewDoc != null) view.Set(new(Time.Now, E.Position ?? 0, previewDoc, Pair.Default, 0, new(), null), P.Visual, new() { Clock = false }); };
        void ShowNext() => message.Text = taps.Count < tokens.Count ? $"{taps.Count + 1} of {tokens.Count}   ·   {tokens[taps.Count].text}" : "Set the end or preview";
        focus.Click += (_, _) =>
        {
            focus.Focus(); tokens.Clear(); taps.Clear(); end = null; previewDoc = null;
            int i = 0; foreach (string s in input.Text.Replace("\r", "").Split('\n'))
            {
                if (!string.IsNullOrWhiteSpace(s))
                {
                    if (words) foreach (System.Text.RegularExpressions.Match m in Regex.Matches(s, @"\s*\S+\s*")) tokens.Add((i, m.Value)); else tokens.Add((i, s));
                }
                i++;
            }
            ShowNext();
        };
        focus.PreviewKeyDown += (_, a) =>
        {
            if (a.Key != Key.Space) return; a.Handled = true;
            if (a.IsRepeat || taps.Count >= tokens.Count) return;
            if (E.Key != key || E.Position == null) { message.Text = "A live song timeline is required"; return; }
            int ms = (int)E.Position.Value; if (taps.Count == 0 || ms > taps[^1]) taps.Add(ms); ShowNext();
        };
        string Source()
        {
            string Stamp(int ms) => FormattableString.Invariant($"{ms / 60000:00}:{ms / 1000 % 60:00}.{ms % 1000:000}");
            var b = new System.Text.StringBuilder();
            for (int i = 0; i < taps.Count; i++)
            {
                if (i == 0 || tokens[i].line != tokens[i - 1].line) b.Append("\n[" + Stamp(taps[i]) + "]");
                if (words) b.Append("<" + Stamp(taps[i]) + ">"); b.Append(tokens[i].text);
            }
            if (end > taps.LastOrDefault()) b.Append("\n[" + Stamp(end.Value) + "]");
            return b.ToString();
        }
        var w = Dialog("Tap to sync", Stack(Text("Tap to sync", 21), Text("Uses the unadjusted player clock. Playback corrections apply once when displayed.", 12, Soft), input,
          Row(Check("Word boundaries", false, x => { words = x; tokens.Clear(); taps.Clear(); }), focus), message,
          Row(Btn("Undo", () => { if (taps.Count > 0) taps.RemoveAt(taps.Count - 1); ShowNext(); focus.Focus(); }),
           Btn("Replay", async () => { if (E.Key == key) await E.Media.Command("seek", Math.Max(0, taps.LastOrDefault() - 4000)); focus.Focus(); }),
           Btn("Set end", () => end = (int?)E.Position), Btn("Preview", () => { try { previewDoc = Parse.Read(Source(), ".lrc"); timer.Start(); } catch { message.Text = "Invalid timing"; } }),
           Btn("Save override", () => { try { if (E.Key != key || taps.Count == 0) throw new InvalidOperationException(); E.Import(Source(), ".lrc"); message.Text = "Saved locally"; } catch { message.Text = "Check song and taps"; } }, true)), view), 540, 670);
        w.Closed += (_, _) => timer.Stop(); w.Show();
    }
}
