namespace Suwwhisper.Desktop;

internal abstract class Recorder
{
    public abstract Task Cancel(CancellationToken cancel);
}
