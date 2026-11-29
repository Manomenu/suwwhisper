using Suwwhisper.Desktop;

namespace Suwwhisper.Tests.Support;

internal sealed class FakeWindow : WindowProbe
{
    public FocusedWindow Window { get; set; } = FocusedWindow.Unknown;
    public string? Selection { get; set; } = "";

    public override Task<FocusedWindow> Focused(CancellationToken cancel) => Task.FromResult(Window);

    public override Task<string?> PrimarySelection(CancellationToken cancel) => Task.FromResult(Selection);
}
