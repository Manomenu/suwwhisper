namespace Suwwhisper.Desktop;

internal abstract class WindowProbe
{
    public abstract Task<FocusedWindow> Focused(CancellationToken cancel);

    public abstract Task<string?> PrimarySelection(CancellationToken cancel);
}
