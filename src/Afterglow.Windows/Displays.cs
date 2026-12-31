using System.Runtime.InteropServices;
namespace Afterglow;

public record Target(string Key, string Name, bool Internal, int Hz, bool Mirrored);
public static class Displays
{
    [DllImport("user32")] static extern int GetDisplayConfigBufferSizes(uint flags, out uint paths, out uint modes);
    [DllImport("user32")] static extern int QueryDisplayConfig(uint flags, ref uint count, [Out] byte[] paths, ref uint modes, [Out] byte[] info, nint topology);
    [DllImport("user32")] static extern int DisplayConfigGetDeviceInfo([In, Out] byte[] request);
    static string StringAt(byte[] data, int offset, int size) => System.Text.Encoding.Unicode.GetString(data, offset, size).TrimEnd('\0');
    static byte[] Request(byte[] buffer, int index, int kind, int size)
    {
        var data = new byte[size]; BitConverter.GetBytes(kind).CopyTo(data, 0); BitConverter.GetBytes(size).CopyTo(data, 4);
        Array.Copy(buffer, index, data, 8, 12); if (DisplayConfigGetDeviceInfo(data) != 0) throw new InvalidOperationException(); return data;
    }
    public static Dictionary<string, Target> Active()
    {
        var map = new Dictionary<string, Target>(StringComparer.OrdinalIgnoreCase);
        if (GetDisplayConfigBufferSizes(2, out uint count, out uint modes) != 0) return map;
        byte[] paths = new byte[count * 72];
        if (QueryDisplayConfig(2, ref count, paths, ref modes, new byte[modes * 64], 0) != 0) return map;
        for (int i = 0; i < count; i++) try
            {
                int k = i * 72;
                var source = Request(paths, k, 1, 84); var target = Request(paths, k + 20, 2, 420);
                string name = StringAt(source, 20, 64), key = StringAt(target, 164, 256);
                int tech = BitConverter.ToInt32(paths, k + 36), num = BitConverter.ToInt32(paths, k + 48), den = BitConverter.ToInt32(paths, k + 52);
                if (map.TryGetValue(name, out var t)) map[name] = t with { Mirrored = true };
                else map[name] = new(key == "" ? name : key, StringAt(target, 36, 128), tech is 6 or 11 or int.MinValue, den <= 0 ? 60 : (int)Math.Round((double)num / den), false);
            }
            catch { }
        return map;
    }
}
