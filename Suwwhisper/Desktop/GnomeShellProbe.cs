using System.Diagnostics;
using System.Text.Json;

namespace Suwwhisper.Desktop;

internal sealed partial class GnomeShellProbe(ILogger<GnomeShellProbe> log) : WindowProbe
{
    public override async Task<FocusedWindow> Focused(CancellationToken cancel)
    {
        var json = await Call("FocusedWindow", cancel);
        if (json.Length == 0)
        {
            return FocusedWindow.Unknown;
        }
        try
        {
            using var document = JsonDocument.Parse(json);
            var root = document.RootElement;
            return new FocusedWindow(Text(root, "app"), Text(root, "wmClass"), Text(root, "title"));
        }
        catch (JsonException error)
        {
            Unreadable(log, error);
            return FocusedWindow.Unknown;
        }
    }

    public override Task<string> PrimarySelection(CancellationToken cancel) => Call("PrimarySelection", cancel);

    private static string Text(JsonElement root, string name) =>
        root.TryGetProperty(name, out var value) && value.ValueKind == JsonValueKind.String ? value.GetString() ?? "" : "";

    private async Task<string> Call(string method, CancellationToken cancel)
    {
        var start = new ProcessStartInfo("gdbus")
        {
            UseShellExecute = false,
            RedirectStandardOutput = true,
            RedirectStandardError = true,
        };
        foreach (
            var argument in new[]
            {
                "call",
                "--session",
                "--timeout=1",
                "--dest=org.gnome.Shell",
                "--object-path=/org/suwwhisper/Shell",
                $"--method=org.suwwhisper.Shell.{method}",
            }
        )
        {
            start.ArgumentList.Add(argument);
        }
        try
        {
            using var process = Process.Start(start);
            if (process is null)
            {
                return "";
            }
            var output = await process.StandardOutput.ReadToEndAsync(cancel);
            await process.WaitForExitAsync(cancel);
            if (process.ExitCode != 0)
            {
                CallFailed(log, method, await process.StandardError.ReadToEndAsync(cancel));
                return "";
            }
            return GVariantText.SingleString(output);
        }
        catch (System.ComponentModel.Win32Exception error)
        {
            GdbusMissing(log, error);
            return "";
        }
    }

    [LoggerMessage(Level = LogLevel.Warning, Message = "Unreadable focused window from the GNOME extension")]
    private static partial void Unreadable(ILogger logger, Exception error);

    [LoggerMessage(Level = LogLevel.Warning, Message = "GNOME extension call {Method} failed: {Error}")]
    private static partial void CallFailed(ILogger logger, string method, string error);

    [LoggerMessage(Level = LogLevel.Warning, Message = "gdbus is not available")]
    private static partial void GdbusMissing(ILogger logger, Exception error);
}
