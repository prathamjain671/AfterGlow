namespace Afterglow;

public class Recovery
{
    [Fact]
    public void CalibrationFixture()
    {
        var dsp = new Spectrum(48000); var times = Calibration.Times; var detected = new List<double>();
        foreach (float sample in Calibration.Audio()) if (dsp.Push(sample, -sample) && dsp.Onset) detected.Add(dsp.Current.At);
        var error = times.Select(t => detected.MinBy(x => Math.Abs(x - t)) - t).Order().ToArray();
        Console.WriteLine($"calibration {detected.Count}/{times.Length}, median {error[24]:F2} p95 {error[45]:F2} worst {error.Max():F2} ms");
        Assert.Equal(48, detected.Count); Assert.All(error, e => Assert.InRange(e, -1, 85));
    }
    [Fact]
    public void SharedCursor()
    {
        var doc = Parse.Read(Parse.Fixture(), ".yaml");
        foreach (int rate in new[] { 30, 60, 120 })
        {
            double late = 0; int prior = -1;
            for (double ms = 0; ms < 8000; ms += 1000d / rate)
            {
                int idx = doc.Index(ms); if (idx != prior) late = Math.Max(late, ms - doc.Lines[idx].Start);
                prior = idx;
            }
            Assert.InRange(late, 0, 1000d / rate + .001);
        }
        Assert.Equal(1, doc.Lines[0].WordIndex(1000 + 50)); Assert.Equal(0, doc.Lines[0].WordIndex(1000 - 50));
        Assert.Equal(1, doc.Lines[0].WordIndex(1010 + 200));
        Assert.Equal(2, doc.Index(6200)); Assert.Equal(0, doc.Index(1200));
        var overlap = Parse.Read("[00:00]<00:00>first<00:04>\n[00:01]<00:01>second<00:02>", ".lrc");
        Assert.Equal(2, overlap.Active(1500).Count()); Assert.Single(overlap.Active(2000)); Assert.Empty(overlap.Active(4000));
    }
    [Fact]
    public void Graphemes()
    {
        var l = Parse.Read("[00:00]नमस्ते, दुनिया! 👨‍👩‍👧‍👦\n[00:04]\n[00:50]final", ".lrc").Estimate();
        Assert.Equal(3, l.Lines[0].Words.Length); Assert.Empty(l.Active(16000));
        Assert.Equal("👨‍👩‍👧‍👦", l.Lines[0].Words.Last().Text);
        var broken = Parse.Read("[00:01]<00:01>क<00:02>ा", ".lrc"); Assert.Empty(broken.Lines[0].Words);
    }
    [Fact]
    public void RapidTracks()
    {
        using var g = new Generation(); var old = Enumerable.Range(0, 100).Select(i => (g.Next(i.ToString()), g.Key, g.Token)).ToArray();
        Assert.Single(old, t => g.Current(t.Item1, t.Key)); Assert.All(old[..99], t => Assert.True(t.Token.IsCancellationRequested));
    }
    [Fact]
    public void DuplicateSeekPacket()
    {
        var c = new PlaybackClock(); c.Apply(new(1700, 60000, 1, 0, true), 0);
        var pending = new Sample(13000, 60000, 2, 10, true);
        c.Apply(pending, 100); c.Apply(pending with { Age = 100 }, 190);
        Assert.Equal(1890, c.Read(190));
        c.Apply(new(13210, 60000, 3, 0, true), 300);
        Assert.Equal(13210, c.Read(300));
    }
    [Fact]
    public void AttackRelease()
    {
        var dsp = new Spectrum(48000);
        for (int i = 0; i < 48000; i++) { float x = (float)(.5 * Math.Sin(i * Math.Tau * 90 / 48000)); dsp.Push(x, -x); }
        Assert.True(dsp.Current.Bass > .5); Assert.True(dsp.Current.Detail < .1);
        for (int i = 0; i < 96000; i++) dsp.Push(0, 0);
        Assert.True(dsp.Current.Level < .002);
    }
}
