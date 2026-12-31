using System.Text.Json;
namespace Afterglow;

public record Look
{
    public string Style { get; set; } = "Conversation";
    public bool Glow { get; set; } = true;
    public bool Lyrics { get; set; } = true;
    public string Mode { get; set; } = "Auto";
    public string A { get; set; } = "#67D7EF";
    public string B { get; set; } = "#9575FF";
    public string Base { get; set; } = "#F5F6FA";
    public string Accent { get; set; } = "#FFA498";
    public string Secondary { get; set; } = "#B39BFA";
    public bool AutoAccent { get; set; } = true;
    public double BrightA { get; set; } = 1;
    public double BrightB { get; set; } = 1;
    public double AlphaA { get; set; } = 1;
    public double AlphaB { get; set; } = 1;
    public double Core { get; set; } = 2.2;
    public double Halo { get; set; } = 62;
    public double Radius { get; set; } = 58;
    public bool Roam { get; set; } = true;
    public double Reaction { get; set; } = .86;
    public double Speed { get; set; } = 1;
    public double Opacity { get; set; } = 1;
    public double Scale { get; set; } = 1;
    public int Beats { get; set; } = 4;
    public bool Reverse { get; set; }
    public bool Arc { get; set; }
    public string Motion { get; set; } = "Music";
    public string Font { get; set; } = "Segoe UI Variable";
    public string Side { get; set; } = "Grouped";
    public bool Highlight { get; set; }
    public bool Symbols { get; set; } = true;
    public bool Tiles { get; set; } = true;
    public bool Cards { get; set; } = true;
    public bool Quiet { get; set; }
    public bool Contrast { get; set; }
    public bool Fit { get; set; } = true;
    public bool Date { get; set; } = true;
    public string Back { get; set; } = "Cover";
    public static Dictionary<string, Look> Factory() => new()
    {
        ["After Hours"] = new(),
        ["Studio"] = new() { Lyrics = false, Arc = true, Core = 1.5, Halo = 14, Reaction = .28 },
        ["Sunset"] = new() { Mode = "Duo", A = "#FFA044", B = "#FA307E", Core = 3, Halo = 30, Reaction = .6, AutoAccent = false, Accent = "#FF8F89" },
        ["Orbit"] = new() { Mode = "Dark Arc", A = "#FFE5A1", B = "#000000", Core = 2, Halo = 20, Style = "Star Chart", AutoAccent = false, Accent = "#FFC66B", Motion = "Reel pace" },
        ["Cinema"] = new() { Core = 3, Halo = 32, Back = "Cover", Fit = true, Style = "Icon Lens" },
        ["Quiet"] = new() { Core = 1, Halo = 8, Motion = "Still", Quiet = true, Style = "Lens", Reaction = 0 }
    };
    public void Validate()
    {
        Radius = Math.Clamp(Radius, 0, 100); Core = Math.Clamp(Core, .5, 8); Halo = Math.Clamp(Halo, 0, 72); Speed = Math.Clamp(Speed, .1, 3); Beats = Beats is 2 or 4 or 8 ? Beats : 4;
        Scale = Math.Clamp(Scale, .5, 2); Reaction = Math.Clamp(Reaction, 0, 1); Opacity = Math.Clamp(Opacity, 0, 1);
        if (string.IsNullOrEmpty(Font) || string.IsNullOrEmpty(Style) || new[] { A, B, Base, Accent, Secondary }.Any(x => x == null || x.Length != 7 || !int.TryParse(x.AsSpan(1), System.Globalization.NumberStyles.HexNumber, null, out _))) throw new InvalidDataException();
    }
}
public record Output
{
    public bool Enabled { get; set; } = true;
    public bool Rim { get; set; } = true;
    public bool Words { get; set; } = true;
    public bool Clock { get; set; } = true;
    public bool Controls { get; set; } = true;
    public bool Destination { get; set; } = true;
    public string Background { get; set; } = "Desktop";
    public string Style { get; set; } = "Conversation";
    public string Exceptions { get; set; } = "";
    public double X { get; set; } = .5;
    public double Y { get; set; } = .74;
    public double Width { get; set; } = .8;
    public double Height { get; set; } = .4;
    public double Scale { get; set; } = 1;
    public double Bright { get; set; } = 1;
    public double Halo { get; set; } = 1;
    public int Fps { get; set; } = 60;
    public static Output Layout(string name, bool laptop) => name switch
    {
        "Paired" => new() { Background = laptop ? "Black" : "Cover" },
        "Stage" => new() { Background = laptop ? "Cover" : "Black", Words = !laptop, Rim = !laptop, Controls = laptop },
        "Reverse" => new() { Background = laptop ? "Black" : "Cover", Words = laptop, Controls = !laptop },
        "Work" => new() { Background = laptop ? "Desktop" : "Cover", Words = !laptop, Clock = !laptop, Destination = !laptop },
        _ => new()
    };
    public void Validate()
    {
        X = Math.Clamp(X, 0, 1); Y = Math.Clamp(Y, 0, 1); Width = Math.Clamp(Width, .25, 1); Height = Math.Clamp(Height, .15, .9);
        Scale = Math.Clamp(Scale, .5, 2); Bright = Math.Clamp(Bright, .1, 1); Halo = Math.Clamp(Halo, 0, 2); Fps = Fps == 30 ? 30 : 60;
        if (Background is not ("Black" or "Cover" or "Desktop")) Background = "Desktop";
    }
}
public class Prefs
{
    public int Version { get; set; } = 3;
    public bool FollowSong { get; set; } = true;
    public VideoFraming? SpotifyVideo { get; set; }
    public bool AsusSync { get; set; } = true;
    public double AsusBrightness { get; set; } = .74;
    public bool HdCovers { get; set; } = true;
    public Look WithMusic(Look template)
    {
        if (!FollowSong) return template with { };
        return template with
        {
            Core = Visual.Core, Halo = Visual.Halo, Radius = Visual.Radius, Reaction = Visual.Reaction,
            Mode = "Auto", Motion = "Music", Arc = false, AutoAccent = true, Glow = Visual.Glow,
            BrightA = 1, BrightB = 1, AlphaA = 1, AlphaB = 1, Speed = Visual.Speed, Opacity = Visual.Opacity,
            Back = "Cover", Fit = Visual.Fit, Beats = Visual.Beats, Reverse = Visual.Reverse
        };
    }
    public Look Visual { get; set; } = new();
    public Dictionary<string, Look> Presets { get; set; } = Look.Factory();
    public Dictionary<string, Output> Screens { get; set; } = new();
    public HashSet<string> Pins { get; set; } = [];
    public string Source { get; set; } = "";
    public Dictionary<string, string> Aliases { get; set; } = new();
    public string Contact { get; set; } = "";
    public bool Online { get; set; }
    public Catalogue SpotifyLyrics { get; set; } = Catalogue.Automatic;
    public bool Reduced { get; set; }
    public bool HideWhileWorking { get; set; } = true;
    public int IdleSeconds { get; set; } = 5;
    public bool SecondCinema { get; set; }
    public bool Ambient { get; set; }
    public bool Top { get; set; } = true;
    public bool Awake { get; set; }
    public bool Approximate { get; set; }
    public bool Linked { get; set; } = true;
    public bool SystemVolume { get; set; }
    public string Capture { get; set; } = "Selected player";
    public string Device { get; set; } = "";
    public double Sensitivity { get; set; } = 1;
    public int Window { get; set; } = 6500;
    public double? MiniX { get; set; }
    public double? MiniY { get; set; }
    public Dictionary<string, string> Keys { get; set; } = new() { ["Hide"] = "H", ["Lyrics"] = "L", ["Glow"] = "G", ["Cinema"] = "F" };
    public Dictionary<string, int> Songs { get; set; } = new(); public Dictionary<string, int> Outputs { get; set; } = new();
    public Dictionary<string, double> Corrections { get; set; } = new();
    public Dictionary<string, long> Matches { get; set; } = new();
    public Dictionary<string, string> Places { get; set; } = new();
    public void Validate()
    {
        if (Version is not (1 or 2 or 3) || Pins == null || Keys == null || Aliases == null || Songs == null || Outputs == null || Corrections == null || Matches == null || Places == null || Contact == null) throw new InvalidDataException();
        Visual.Validate(); foreach (var x in Presets.Values) x.Validate(); foreach (var x in Screens.Values) x.Validate();
        if (Version == 1)
        {
            string backup = "Before 1.2";
            while (Presets.ContainsKey(backup)) backup += " ·";
            Presets[backup] = Visual with { Roam = false };
            Visual = Visual with
            {
                Mode = "Auto", AutoAccent = true, Arc = false, Back = "Cover", Roam = true,
                Core = 2.5, Radius = 58, Halo = 68, Speed = 1,
                Motion = Visual.Motion is "Still" or "Off" || Visual.Quiet ? Visual.Motion : "Music"
            };
            if (Screens.Count == 1 && Screens.Values.First().Background == "Black")
                Screens.Values.First().Background = "Cover";
            Version = 2;
        }
        if (Version == 2)
        {
            string backup = "Before 1.3";
            while (Presets.ContainsKey(backup)) backup += " ·";
            Presets[backup] = Visual with { };
            Visual = WithMusic(Visual) with { Core = 2.2, Radius = 50, Halo = 70, Reaction = .86, Speed = 1, Fit = true };
            Version = 3;
        }
        if (FollowSong) Visual = WithMusic(Visual);
        AsusBrightness = Math.Clamp(AsusBrightness, 0, 1);
        IdleSeconds = Math.Clamp(IdleSeconds, 2, 60);
        Window = Math.Clamp(Window, 2000, 12000); Sensitivity = Math.Clamp(Sensitivity, .1, 2);
        if (Capture is not ("Selected player" or "All sound on this output")) Capture = "Off";
        Online &= LrcProvider.Approved(Contact);
        if (!Enum.IsDefined(SpotifyLyrics)) SpotifyLyrics = Catalogue.Disabled;
    }
}
public interface ISettingsStore { Prefs Load(); void Save(Prefs settings); }
public class Store(string folder) : ISettingsStore
{
    readonly string file = Path.Combine(folder, "settings.json");
    public Prefs Load()
    {
        foreach (string path in new[] { file, file + ".bak" }) try
            {
                if (new FileInfo(path).Length > 8_000_000) continue;
                var p = JsonSerializer.Deserialize<Prefs>(File.ReadAllBytes(path))!; p.Validate(); return p;
            }
            catch { }
        return new();
    }
    public void Save(Prefs settings)
    {
        Directory.CreateDirectory(folder); File.WriteAllBytes(file + ".tmp", JsonSerializer.SerializeToUtf8Bytes(settings));
        if (File.Exists(file)) File.Replace(file + ".tmp", file, file + ".bak"); else File.Move(file + ".tmp", file);
    }
}
