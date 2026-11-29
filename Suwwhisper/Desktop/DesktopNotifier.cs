using System.Diagnostics;

namespace Suwwhisper.Desktop;

internal sealed partial class DesktopNotifier(ILogger<DesktopNotifier> log) : Notifier
{
    public override void Notify(string title, string body)
    {
        Shown(log, title, body);
        Send(["--app-name=suwwhisper", "--icon=audio-input-microphone", title, body]);
    }

    public override void Toast(string kind, string text) => _ = ToastOnScreen(kind, text);

    private async Task ToastOnScreen(string kind, string text)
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
                "--method=org.suwwhisper.Shell.Toast",
                kind,
                text,
            }
        )
        {
            start.ArgumentList.Add(argument);
        }
        var shown = false;
        try
        {
            using var process = Process.Start(start);
            if (process is not null)
            {
                await process.WaitForExitAsync();
                shown = process.ExitCode == 0;
            }
        }
        catch (System.ComponentModel.Win32Exception error)
        {
            Unavailable(log, error);
        }
        if (!shown && kind != "mode")
        {
            Send(["--app-name=suwwhisper", "--icon=audio-input-microphone", "--transient", "--expire-time=1500", text]);
        }
    }

    private void Send(string[] arguments)
    {
        try
        {
            var start = new ProcessStartInfo("notify-send") { UseShellExecute = false };
            foreach (var argument in arguments)
            {
                start.ArgumentList.Add(argument);
            }
            using var process = Process.Start(start);
        }
        catch (System.ComponentModel.Win32Exception error)
        {
            Unavailable(log, error);
        }
    }

    [LoggerMessage(Level = LogLevel.Information, Message = "Notification: {Title}: {Body}")]
    private static partial void Shown(ILogger logger, string title, string body);

    [LoggerMessage(Level = LogLevel.Warning, Message = "notify-send is not available")]
    private static partial void Unavailable(ILogger logger, Exception error);
}
