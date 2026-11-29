using System.Diagnostics;
using System.Globalization;
using System.Text;
using Suwwhisper.Api;
using Suwwhisper.Settings;
using Suwwhisper.Spending;

namespace Suwwhisper.Cli;

internal static class StatusCheck
{
    public static async Task<string> Render(AppPaths paths, DateTimeOffset now)
    {
        var config = CommandLine.Config(paths);
        var ledger = new CostLedger(paths.CostLog);
        var whisrs = await Run("systemctl", "--user", "is-active", "whisrs.service");
        var probe = await Run(
            "gdbus",
            "call",
            "--session",
            "--timeout=1",
            "--dest=org.gnome.Shell",
            "--object-path=/org/suwwhisper/Shell",
            "--method=org.suwwhisper.Shell.FocusedWindow"
        );
        var extension = probe.StartsWith("('", StringComparison.Ordinal)
            ? "działa (tryby wg aplikacji)"
            : "nie działa: wyloguj się i zaloguj ponownie (do tego czasu tryb \"other\")";
        var key = File.Exists(Path.Combine(paths.ConfigDir, "secrets.env")) ? "jest" : "brak: ~/.config/suwwhisper/secrets.env";
        var text = new StringBuilder();
        text.AppendLine(CultureInfo.InvariantCulture, $"pośrednik      {await Proxy()}");
        text.AppendLine(CultureInfo.InvariantCulture, $"whisrs         {whisrs}");
        text.AppendLine(CultureInfo.InvariantCulture, $"rozszerzenie   {extension}");
        text.AppendLine(CultureInfo.InvariantCulture, $"klucz          {key}");
        text.AppendLine(
            CultureInfo.InvariantCulture,
            $"dziś           {SpendGuard.Usd(ledger.SpentOnDay(now))} / {SpendGuard.Usd(config.Limits.DailyUsd)}"
        );
        text.Append(
            CultureInfo.InvariantCulture,
            $"miesiąc        {SpendGuard.Usd(ledger.SpentInMonth(now))} / {SpendGuard.Usd(config.Limits.MonthlyUsd)}"
        );
        return text.ToString();
    }

    public static async Task<int> Logs(int lines)
    {
        var start = new ProcessStartInfo("journalctl") { UseShellExecute = false };
        foreach (
            var argument in new[]
            {
                "--user",
                "-u",
                "suwwhisper",
                "-u",
                "whisrs",
                "-n",
                lines.ToString(CultureInfo.InvariantCulture),
                "--no-pager",
                "-o",
                "short",
            }
        )
        {
            start.ArgumentList.Add(argument);
        }
        using var process = Process.Start(start);
        if (process is null)
        {
            return 1;
        }
        await process.WaitForExitAsync();
        return process.ExitCode;
    }

    public static async Task<bool> ProxyAnswers() => await Proxy() == "działa";

    public static async Task<bool> Post(string path)
    {
        using var http = new HttpClient { Timeout = TimeSpan.FromSeconds(3) };
        try
        {
            using var response = await http.PostAsync(
                new Uri($"{Environment.GetEnvironmentVariable("SUWWHISPER_URL") ?? ServerApp.DefaultUrl}{path}"),
                null
            );
            return response.IsSuccessStatusCode;
        }
        catch (Exception error) when (error is HttpRequestException or TaskCanceledException)
        {
            return false;
        }
    }

    public static async Task<string> Demo(string state)
    {
        var (kind, text) = state switch
        {
            "limit" => ("ask", "Daily limit · reset?"),
            "monthly" => ("warn", "Monthly limit reached"),
            "saved" => ("ok", "Correction saved (14:32)"),
            _ => ("warn", "Old selection (14:03)"),
        };
        var output = await Run(
            "gdbus",
            "call",
            "--session",
            "--timeout=1",
            "--dest=org.gnome.Shell",
            "--object-path=/org/suwwhisper/Shell",
            "--method=org.suwwhisper.Shell.Toast",
            kind,
            text
        );
        return output.StartsWith('(') ? $"Pokazano: {text}" : "Rozszerzenie GNOME nie działa: wyloguj się i zaloguj ponownie";
    }

    private static async Task<string> Proxy()
    {
        using var http = new HttpClient { Timeout = TimeSpan.FromSeconds(2) };
        try
        {
            using var response = await http.GetAsync(
                new Uri($"{Environment.GetEnvironmentVariable("SUWWHISPER_URL") ?? ServerApp.DefaultUrl}/health")
            );
            return response.IsSuccessStatusCode ? "działa" : $"odpowiada błędem {(int)response.StatusCode}";
        }
        catch (Exception error) when (error is HttpRequestException or TaskCanceledException)
        {
            return "nie działa: systemctl --user restart suwwhisper";
        }
    }

    private static async Task<string> Run(string program, params string[] arguments)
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
                return "";
            }
            var output = await process.StandardOutput.ReadToEndAsync();
            await process.WaitForExitAsync();
            return output.Trim();
        }
        catch (System.ComponentModel.Win32Exception)
        {
            return "";
        }
    }
}
