using Suwwhisper.Desktop;

namespace Suwwhisper.Tests.Support;

internal sealed class FakeRecorder : Recorder
{
    public int Cancelled { get; private set; }

    public override Task Cancel(CancellationToken cancel)
    {
        Cancelled++;
        return Task.CompletedTask;
    }
}
