using System.Diagnostics;

namespace Suwwhisper.Desktop;

internal sealed partial class WhisrsRecorder(ILogger<WhisrsRecorder> log) : Recorder
{
    public override async Task Cancel(CancellationToken cancel)
    {
        var whisrs = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile), ".local", "bin", "whisrs");
        var start = new ProcessStartInfo(File.Exists(whisrs) ? whisrs : "whisrs")
        {
            UseShellExecute = false,
            RedirectStandardOutput = true,
            RedirectStandardError = true,
        };
        start.ArgumentList.Add("cancel");
        try
        {
            using var process = Process.Start(start);
            if (process is not null)
            {
                await process.WaitForExitAsync(cancel);
            }
        }
        catch (System.ComponentModel.Win32Exception error)
        {
            Missing(log, error);
        }
    }

    [LoggerMessage(Level = LogLevel.Warning, Message = "whisrs is not available to cancel the recording")]
    private static partial void Missing(ILogger logger, Exception error);
}
