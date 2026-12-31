using System.Globalization;
using System.Text.RegularExpressions;
using System.Xml;
using System.Xml.Linq;
using YamlDotNet.Core;
using YamlDotNet.Core.Events;
using YamlDotNet.RepresentationModel;
namespace Afterglow;

public record Word(string Text, int Offset, int Start, int End);
public record Line(string Text, int Start, int End, Word[] Words, string Voice = "")
{
    public int WordIndex(double ms) => Array.FindLastIndex(Words, w => ms >= w.Start && ms < w.End);
    public string Mark => Start + "|" + Text;
}
public sealed class Lyrics
{
    public Line[] Lines { get; }
    public string Plain { get; }
    public string Quality => Lines.Length == 0 ? Plain.Length == 0 ? "Missing" : "Plain text" : Lines.Any(l => l.Words.Length > 0) ? "Word timing" : "Line timing only";
    readonly int[] ends, previous, next;
    readonly double[] pace;
    public int Previous(int n) => n > 0 ? previous[n - 1] : -1;
    public static int Entry(Line line) => line.Words.Length == 0 ? line.Start : line.Words[0].Start;
    // Resolve the presentation tail from playback time, so seeking and dropping frames
    // never accumulate animation delays or move the timestamp of a sung word.
    public (int Index, double Opacity) Presentation(double ms, bool instant = false)
    {
        int i = Index(ms);
        if (i < 0) return (-1, 0);
        i = previous[i];
        while (i >= 0 && Entry(Lines[i]) > ms) i = Previous(i);
        if (i < 0) return (-1, 0);
        if (ms < Lines[i].End) return (i, 1);
        for (int j = i - 1; j >= 0 && ends[j] > ms; j--)
            if (Lines[j].Text.Length != 0 && Lines[j].End > ms && Entry(Lines[j]) <= ms) return (j, 1);
        double gap = ms - Lines[i].End;
        if (instant || gap >= 1120) return (-1, 0);
        if (next[i] >= 0 && Entry(Lines[next[i]]) - Lines[i].End <= 1120) return (i, 1);
        double t = Math.Clamp((gap - 360) / 760, 0, 1);
        return (i, 1 - t * t * (3 - 2 * t));
    }
    // Timed word density supplies motion when process loopback or a steady beat is absent.
    public double Pace(double ms)
    {
        int n = Index(ms);
        if (n < 0 || ms > Lines[n].End + 1200 || Lines[n].Text.Length == 0) return 0;
        return pace[n];
    }
    public Lyrics(IEnumerable<Line> lines, string plain = "")
    {
        Lines = lines.OrderBy(l => l.Start).ToArray(); Plain = plain;
        // A rough cadence for lighting only. Never synthesize new cue timestamps.
        pace = new double[Lines.Length];
        for (int i = 0; i < Lines.Length; i++)
        {
            var l = Lines[i];
            if (l.Text.Length == 0) continue;
            if (l.Words.Length > 1)
                pace[i] = Math.Clamp((l.Words.Length - 1) * 1000d /
                    Math.Max(1, l.Words[^1].Start - l.Words[0].Start), .4, 8);
            else
            {
                int words = 0;
                for (int k = 0; k < l.Text.Length; k++)
                    if (!char.IsWhiteSpace(l.Text[k]) && (k == 0 || char.IsWhiteSpace(l.Text[k-1]))) words++;
                pace[i] = Math.Clamp(words * 1000d / Math.Max(400, l.End - l.Start), .4, 8);
            }
        }
        previous = new int[Lines.Length]; next = new int[Lines.Length];
        for (int i = 0, j = -1; i < Lines.Length; i++) previous[i] = Lines[i].Text.Length > 0 ? j = i : j;
        for (int i = Lines.Length - 1, j = -1; i >= 0; i--) { next[i] = j; if (Lines[i].Text.Length > 0) j = i; }
        ends = new int[Lines.Length]; int m = 0; for (int i = 0; i < ends.Length; i++) ends[i] = m = Math.Max(m, Lines[i].End);
    }
    public int Index(double t)
    {
        int lo = 0, hi = Lines.Length;
        while (lo < hi) { int mid = (lo + hi) / 2; if (Lines[mid].Start <= t) lo = mid + 1; else hi = mid; }
        return lo - 1;
    }
    public IEnumerable<int> Active(double t)
    {
        for (int i = Index(t); i >= 0 && ends[i] > t; i--) if (t < Lines[i].End && Lines[i].Text.Length > 0) yield return i;
    }
    public Lyrics Estimate() => new(Lines.Select(l =>
    {
        if (l.Words.Length > 0 || string.IsNullOrWhiteSpace(l.Text)) return l;
        var parts = Regex.Matches(l.Text, @"\s*\S+\s*").ToArray();
        var weights = parts.Select(p => new StringInfo(p.Value.Trim()).LengthInTextElements + (char.IsPunctuation(p.Value.Trim()[^1]) ? 2 : 0)).ToArray();
        int total = weights.Sum(), sum = 0;
        int At() => l.Start + (int)((long)(l.End - l.Start) * sum / total);
        return l with { Words = parts.Select((p, i) => { int s = At(); sum += weights[i]; return new Word(p.Value, p.Index, s, At()); }).ToArray() };
    }));
}
public static class Parse
{
    public const int Limit = 2_000_000;
    record Raw(string Text, int Start, int? End, List<(string t, int? s, int? e)> Parts, string Voice = "");
    public static string Fixture() { using var sr = new StreamReader(typeof(Parse).Assembly.GetManifestResourceStream("Afterglow.Core.WindowSeat.yaml")!); return sr.ReadToEnd(); }
    public static Lyrics Read(string content, string extension, int window = 6500, int duration = 0)
    {
        if (content.Length > Limit) throw new InvalidDataException("File too large");
        string s = content.TrimStart('\uFEFF').Replace("\r", "");
        if (extension is not (".ttml" or ".xml") && s.Split('\n').Any(x => x.Length > 8192)) throw new InvalidDataException("Line too long");
        var raw = extension.ToLowerInvariant() switch { ".yaml" or ".yml" or ".lyricsfile" => Yaml(s), ".ttml" or ".xml" => Ttml(s), _ => Lrc(s) };
        var a = raw.Where(r => r.Start >= 0 && r.Start < 86400000 && (duration <= 0 || r.Start < duration)).OrderBy(r => r.Start).ToArray();
        if (a.Length > 10000) throw new InvalidDataException("Too many cues");
        var lines = new List<Line>();
        int next = int.MaxValue;
        for (int i = a.Length - 1; i >= 0; i--)
        {
            Raw r = a[i]; if (i + 1 < a.Length && a[i + 1].Start > r.Start) next = a[i + 1].Start;
            int end = Math.Min(duration > 0 ? duration : int.MaxValue, r.End ?? Math.Min(r.Start + window, next));
            if (end <= r.Start || r.Text.Length > 2048) continue;
            var words = new List<Word>(); int offset = 0;
            if (r.Parts.Count > 0 && string.Concat(r.Parts.Select(p => p.t)) == r.Text)
            {
                var boundaries = StringInfo.ParseCombiningCharacters(r.Text).ToHashSet();
                for (int j = 0; j < r.Parts.Count; j++)
                {
                    var p = r.Parts[j]; int st = p.s ?? -1, en = Math.Min(end, p.e ?? (j + 1 < r.Parts.Count ? r.Parts[j + 1].s ?? -1 : end));
                    if (!boundaries.Contains(offset) || st < r.Start || st >= en || p.t.Length == 0 || words.Count > 0 && st < words[^1].Start) { words.Clear(); break; }
                    words.Add(new(p.t, offset, st, en)); offset += p.t.Length;
                }
            }
            lines.Add(new(r.Text, r.Start, end, words.ToArray(), r.Voice));
        }
        lines.Reverse(); return new(lines, a.Length == 0 && extension is ".txt" or ".lrc" ? s : "");
    }
    static IEnumerable<Raw> Yaml(string s)
    {
        var check = new Parser(new StringReader(s)); int depth = 0, count = 0;
        while (check.MoveNext())
        {
            var e = check.Current;
            if (e is AnchorAlias || e is NodeEvent n && (!n.Tag.IsEmpty || !n.Anchor.IsEmpty) || ++count > 180000) throw new InvalidDataException("Unsupported YAML");
            if (e is MappingStart or SequenceStart) depth++;
            if (e is MappingEnd or SequenceEnd) depth--;
            if (depth > 15) throw new InvalidDataException("Too deep");
        }
        var stream = new YamlStream(); stream.Load(new StringReader(s));
        static YamlNode? Get(YamlNode n, string key) => n is YamlMappingNode m && m.Children.TryGetValue(new YamlScalarNode(key), out var node) ? node : null;
        static string Val(YamlNode n, string k) => (Get(n, k) as YamlScalarNode)?.Value ?? "";
        static int? Num(YamlNode n, string k) => int.TryParse(Val(n, k), out int i) ? i : null;
        var root = stream.Documents.Single().RootNode;
        if (Val(root, "version") != "1.0" || Get(root, "lines") is not YamlSequenceNode seq) throw new InvalidDataException("Expected Lyricsfile 1.0");
        foreach (var l in seq.Children)
        {
            var parts = new List<(string, int?, int?)>();
            if (Get(l, "words") is YamlSequenceNode ws) foreach (var w in ws.Children) parts.Add((Val(w, "text"), Num(w, "start_ms"), Num(w, "end_ms")));
            yield return new(Val(l, "text"), Num(l, "start_ms") ?? -1, Num(l, "end_ms"), parts, Val(l, "voice"));
        }
    }
    const string Stamp = @"(\d{1,4}):([0-5]\d)(?:[.:](\d{1,3}))?";
    static int Ms(System.Text.RegularExpressions.Match m) => int.Parse(m.Groups[1].Value) * 60000 + int.Parse(m.Groups[2].Value) * 1000 + int.Parse(m.Groups[3].Value.PadRight(3, '0'));
    static IEnumerable<Raw> Lrc(string s)
    {
        int.TryParse(Regex.Match(s, @"(?i)\[offset:\s*([+-]?\d+)\]").Groups[1].Value, out int delta);
        foreach (var line in s.Split('\n'))
        {
            var stamps = Regex.Matches(line, @"\[" + Stamp + @"\]"); if (stamps.Count == 0) continue;
            string body = line[(stamps[^1].Index + stamps[^1].Length)..]; var tokens = Regex.Matches(body, "<" + Stamp + ">");
            foreach (System.Text.RegularExpressions.Match t in stamps)
            {
                var list = new List<(string, int?, int?)>(); int shift = Ms(t) - Ms(stamps[0]) + delta; int? end = null;
                for (int i = 0; i < tokens.Count; i++)
                {
                    var m = tokens[i]; string part = body[(m.Index + m.Length)..(i + 1 < tokens.Count ? tokens[i + 1].Index : body.Length)];
                    if (part.Length > 0) list.Add((part, Ms(m) + shift, null)); else end = Ms(m) + shift;
                }
                yield return new(Regex.Replace(body, "<" + Stamp + ">", ""), Math.Max(0, Ms(t) + delta), end, list);
            }
        }
    }
    static int Unit(string? value)
    {
        if (value == null) return 0;
        if (value.EndsWith('t') || value.EndsWith('f') || value.Count(x => x == ':') > 2) throw new InvalidDataException("Frame/tick timing unsupported");
        double multiplier = value.EndsWith("ms") ? 1 : value.EndsWith('h') ? 3600000 : value.EndsWith('m') ? 60000 : 1000;
        double seconds = 0;
        foreach (string p in value.TrimEnd('h', 's', 'm').Split(':')) seconds = seconds * 60 + double.Parse(p, CultureInfo.InvariantCulture);
        return checked((int)Math.Round(seconds * multiplier));
    }
    static IEnumerable<Raw> Ttml(string s)
    {
        using var reader = XmlReader.Create(new StringReader(s), new XmlReaderSettings { DtdProcessing = DtdProcessing.Prohibit, XmlResolver = null, MaxCharactersInDocument = Limit });
        var root = XElement.Load(reader, LoadOptions.PreserveWhitespace); var ns = root.Name.Namespace;
        if (root.Attributes().Any(a => a.Name.LocalName is "frameRate" or "tickRate")) throw new InvalidDataException("Frame/tick timing unsupported");
        // Music TTML uses positions in the song even on nested sections and syllables.
        bool absolute = root.Attributes().Any(a => a.Name.LocalName == "timing" && a.Name.NamespaceName.Contains("music.apple.com"));
        int Begin(XElement x) => absolute
            ? Unit(x.AncestorsAndSelf().Select(e => (string?)e.Attribute("begin")).FirstOrDefault(s => s != null))
            : x.AncestorsAndSelf().Sum(e => Unit((string?)e.Attribute("begin")));
        int? End(XElement x) => x.Attribute("end") is { } end ? (absolute ? 0 : Begin(x.Parent!)) + Unit(end.Value) : x.Attribute("dur") is { } dur ? Begin(x) + Unit(dur.Value) : null;
        foreach (var p in root.Descendants(ns + "p"))
        {
            if (p.Ancestors().Take(33).Count() > 32) throw new InvalidDataException("TTML nesting");
            foreach (var extra in p.Descendants(ns + "span").Where(x => x.Attributes().Any(a =>
                a.Name.LocalName == "role" && a.Value is "x-translation" or "x-roman" or "x-transliteration" or "x-bg")).ToList())
                extra.Remove();
            // Pretty-printed TTML uses indentation between spans. Preserve actual
            // word separators and whitespace *inside* spans, never XML line breaks.
            foreach (var indent in p.Nodes().OfType<XText>().Where(x => x.Value.Contains('\n') && string.IsNullOrWhiteSpace(x.Value)).ToList())
                indent.Remove();
            var parts = new List<(string, int?, int?)>();
            foreach (var n in p.Nodes())
            {
                if (n is XElement x && x.Name == ns + "span") parts.Add((x.Value, Begin(x), End(x)));
                else if (n is XText t && parts.Count > 0 && string.IsNullOrWhiteSpace(t.Value)) { var prev = parts[^1]; parts[^1] = (prev.Item1 + t.Value, prev.Item2, prev.Item3); }
            }
            if (absolute && parts.Count > 0 && parts.All(x => x.Item1.Length > 0) && string.Concat(parts.Select(x => x.Item1)) == p.Value)
            {
                // Keep a syllable's original onset, but display complete words in word-based scenes.
                var grouped = new List<(string, int?, int?)>();
                foreach (var part in parts)
                {
                    if (grouped.Count > 0 && !char.IsWhiteSpace(grouped[^1].Item1[^1]) &&
                       char.IsLetter(grouped[^1].Item1[^1]) && char.IsLetter(part.Item1[0]) &&
                       part.Item1[0] < 0x2500 && !char.IsWhiteSpace(part.Item1[0]))
                    {
                        var prev = grouped[^1]; grouped[^1] = (prev.Item1 + part.Item1, prev.Item2, part.Item3);
                    }
                    else grouped.Add(part);
                }
                parts = grouped;
            }
            yield return new(p.Value, Begin(p), End(p), parts, p.Attributes().FirstOrDefault(a => a.Name.LocalName == "agent")?.Value ?? "");
        }
    }
}
