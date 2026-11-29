namespace Suwwhisper.Desktop;

internal sealed record FocusedWindow(string App, string WmClass, string Title)
{
    public static readonly FocusedWindow Unknown = new("", "", "");
}
