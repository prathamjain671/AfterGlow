namespace Afterglow;

static partial class Program
{
    sealed class AuraProbe : INotebookOutput
    {
        readonly AuraDevice device = new();
        public int Count { get; } = 0;
        public int Updates;
        public double First, Last;
        public volatile bool Matched = true, Released;
        public AuraProbe() => Count = device.Count;
        public void Apply(uint[] colors)
        {
            device.Apply(colors);
            if (Updates == 0) First = Time.Now;
            Last = Time.Now;
            if (Updates % 8 == 0) Matched &= device.BufferMatches(colors);
            Interlocked.Increment(ref Updates);
        }
        public void Dispose() { device.Dispose(); Released = device.Released; }
    }
    static int CheckAura(NotebookLight[]? sequence = null)
    {
        AuraProbe? probe = null;
        using var controller = new AuraSync(() => probe = new AuraProbe());
        var song = Demo.Song;
        double? connected = null;
        double begin = Time.Now;
        while (Time.Now - begin < 15000 && (probe?.Updates ?? 0) < 65)
        {
            if (controller.Connected) connected ??= Time.Now;
            double t = connected.HasValue ? Time.Now - connected.Value : 0;
            if (sequence != null) controller.Set(sequence[(int)(t / 70) % sequence.Length]);
            else
            {
                var score = LightScore.At(Pair.Default, t / 5600, new(.4,.35,.3,.2,.17), song, t, .55, 14, null, false);
                controller.Set(new(score, t / 5600, score.Colors.Light, .48));
            }
            Thread.Sleep(33);
        }
        string active = controller.Status;
        controller.Set(null);
        SpinWait.SpinUntil(() => probe?.Released == true, 1500);
        bool pass = probe is { Updates: >= 40, Matched: true, Released: true };
        File.WriteAllText(Path.Combine(Data, "aura-check.txt"),
            $"{active} · frames {probe?.Updates} · start {probe?.First - begin:F0} ms · span {probe?.Last - probe?.First:F0} ms · SDK RGB matches {probe?.Matched} · released {probe?.Released}");
        return pass ? 0 : 1;
    }
}
