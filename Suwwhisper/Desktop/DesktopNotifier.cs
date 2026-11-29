using System.Diagnostics;

namespace Suwwhisper.Desktop;

internal sealed partial class DesktopNotifier(ILogger<DesktopNotifier> log) : Notifier
{
    public override void Notify(string title, string body)
    {
        Shown(log, title, body);
        Send(["--app-name=suwwhisper", "--icon=audio-input-microphone", title, body]);
    }

    public override void Flash(string body) =>
        Send([
            "--app-name=suwwhisper",
            "--icon=audio-input-microphone",
            "--transient",
            "--expire-time=1500",
            "--hint=string:x-canonical-private-synchronous:suwwhisper",
            body,
        ]);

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
