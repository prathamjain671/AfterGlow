namespace Afterglow;

public class AuraTests
{
    sealed class Output(Action<uint> write) : INotebookOutput
    {
        public int Count => 11;
        public volatile bool Released;
        public void Apply(uint[] colors) => write(colors[0]);
        public void Dispose() => Released = true;
    }
    static NotebookLight Sample(string rgb)
    {
        var c = Lab.Hex(rgb);
        return new(default, 0, null, 1, false, c, c);
    }
    [Fact]
    public void SlowConnectionDropsStaleColorsAndReleasesOnPauseAndExit()
    {
        using var opening = new ManualResetEventSlim();
        using var ready = new ManualResetEventSlim();
        var received = new System.Collections.Concurrent.ConcurrentQueue<uint>();
        var first = new Output(received.Enqueue);
        var second = new Output(received.Enqueue);
        using (var worker = new AuraSync(() =>
        {
            opening.Set(); ready.Wait(2500);
            return first.Released ? second : first;
        }))
        {
            worker.Set(Sample("FF0000"));
            Assert.True(opening.Wait(2000));
            worker.Set(Sample("00FF00"));
            worker.Set(Sample("0000FF"));
            ready.Set();
            Assert.True(SpinWait.SpinUntil(() => !received.IsEmpty, 2000));
            Assert.Equal(0xFF0000u, received.First());
            worker.Set(null);
            Assert.True(SpinWait.SpinUntil(() => first.Released, 2000));
            worker.Set(Sample("FF0000"));
            Assert.True(SpinWait.SpinUntil(() => received.Contains(255u), 2000));
        }
        Assert.True(second.Released);
    }
    [Fact]
    public void InterruptedServiceReleasesOutput()
    {
        var device = new Output(_ => throw new System.Runtime.InteropServices.COMException());
        using var worker = new AuraSync(() => device);
        worker.Set(Sample("FF0000"));
        Assert.True(SpinWait.SpinUntil(() => device.Released && worker.Status.Contains("retrying"), 2000));
    }
    [Fact]
    public void InterruptedFrameStreamReturnsControl()
    {
        var device = new Output(_ => { });
        using var worker = new AuraSync(() => device);
        worker.Set(Sample("FF0000"));
        Assert.True(SpinWait.SpinUntil(() => device.Released, 4000));
        Assert.False(worker.Connected);
    }
}
