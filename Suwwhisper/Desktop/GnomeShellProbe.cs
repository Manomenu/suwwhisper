using System.Diagnostics;
using System.Text.Json;

namespace Suwwhisper.Desktop;

internal sealed partial class GnomeShellProbe(ILogger<GnomeShellProbe> log) : WindowProbe
{
    public override async Task<FocusedWindow> Focused(CancellationToken cancel)
    {
        var json = await Call("FocusedWindow", cancel);
        if (string.IsNullOrEmpty(json))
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

    public override async Task<string?> PrimarySelection(CancellationToken cancel)
    {
        var fromExtension = await Call("PrimarySelection", cancel);
        if (fromExtension is not null)
        {
            return fromExtension;
        }
        return await Run("wl-paste", ["--primary", "--no-newline"], raw: true, cancel);
    }

    private static string Text(JsonElement root, string name) =>
        root.TryGetProperty(name, out var value) && value.ValueKind == JsonValueKind.String ? value.GetString() ?? "" : "";

    private async Task<string?> Call(string method, CancellationToken cancel)
    {
        var output = await Run(
            "gdbus",
            [
                "call",
                "--session",
                "--timeout=1",
                "--dest=org.gnome.Shell",
                "--object-path=/org/suwwhisper/Shell",
                $"--method=org.suwwhisper.Shell.{method}",
            ],
            raw: false,
            cancel
        );
        return output is null ? null : GVariantText.SingleString(output);
    }

    private async Task<string?> Run(string program, string[] arguments, bool raw, CancellationToken cancel)
    {
        var start = new ProcessStartInfo(program)
        {
            UseShellExecute = false,
            RedirectStandardOutput = true,
            RedirectStandardError = true,
        };
        foreach (var argument in arguments)
        {
            start.ArgumentList.Add(argument);
        }
        try
        {
            using var process = Process.Start(start);
            if (process is null)
            {
                return null;
            }
            var output = await process.StandardOutput.ReadToEndAsync(cancel);
            await process.WaitForExitAsync(cancel);
            if (process.ExitCode != 0)
            {
                CallFailed(log, program, await process.StandardError.ReadToEndAsync(cancel));
                return null;
            }
            return raw ? output : output.Trim();
        }
        catch (System.ComponentModel.Win32Exception error)
        {
            ToolMissing(log, program, error);
            return null;
        }
    }

    [LoggerMessage(Level = LogLevel.Warning, Message = "Unreadable focused window from the GNOME extension")]
    private static partial void Unreadable(ILogger logger, Exception error);

    [LoggerMessage(Level = LogLevel.Warning, Message = "{Program} failed: {Error}")]
    private static partial void CallFailed(ILogger logger, string program, string error);

    [LoggerMessage(Level = LogLevel.Warning, Message = "{Program} is not available")]
    private static partial void ToolMissing(ILogger logger, string program, Exception error);
}
