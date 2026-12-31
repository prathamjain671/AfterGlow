using NAudio.CoreAudioApi;
using NAudio.Wave;
namespace Afterglow;

public class RenderChecks
{
    [Fact]
    public async Task TestOwnSilentProcess()
    {
        if (!OperatingSystem.IsWindowsVersionAtLeast(10, 0, 20348)) return;
        using var rec = await new WasapiRecorderBuilder().WithSharedMode().WithBufferLength(30).WithFormat(WaveFormat.CreateIeeeFloatWaveFormat(48000, 2)).WithProcessLoopback((uint)Environment.ProcessId, ProcessLoopbackMode.IncludeTargetProcessTree).BuildAsync();
        Console.WriteLine(rec.WaveFormat);
        Assert.Equal(WaveFormatEncoding.IeeeFloat, rec.WaveFormat.Encoding);
        Exception? error = null; rec.RecordingStopped += (_, e) => error = e.Exception;
        rec.StartRecording(); await Task.Delay(300); rec.StopRecording(); await Task.Delay(150); Assert.Null(error);
    }
}
