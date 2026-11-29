using System.Globalization;
using System.Text.Json;

namespace Suwwhisper.Spending;

internal sealed class SpendGuard(CostLedger ledger, string warningsFile)
{
    private readonly Lock _gate = new();
    private HashSet<string>? _sent;

    public SpendTier Tier(DateTimeOffset now, SpendLimits limits)
    {
        if (limits.DailyUsd <= 0 || limits.MonthlyUsd <= 0 || ledger.SpentInMonth(now) >= limits.MonthlyUsd)
        {
            return SpendTier.MonthlyLimit;
        }
        return SpentToday(now) >= limits.DailyUsd ? SpendTier.DailyLimit : SpendTier.Normal;
    }

    public decimal Remaining(DateTimeOffset now, SpendLimits limits) =>
        Math.Min(limits.DailyUsd - SpentToday(now), limits.MonthlyUsd - ledger.SpentInMonth(now));

    public bool DailyBinds(DateTimeOffset now, SpendLimits limits) =>
        limits.DailyUsd - SpentToday(now) <= limits.MonthlyUsd - ledger.SpentInMonth(now);

    public decimal SpentToday(DateTimeOffset now)
    {
        var local = now.ToLocalTime();
        var midnight = new DateTimeOffset(local.Date, local.Offset);
        var reset = DailyReset();
        return ledger.SpentSince(reset is { } at && at > midnight ? at : midnight);
    }

    public void ResetDaily(DateTimeOffset now)
    {
        lock (_gate)
        {
            Directory.CreateDirectory(Path.GetDirectoryName(Path.GetFullPath(warningsFile)) ?? ".");
            File.WriteAllText(ResetFile, now.ToString("O", CultureInfo.InvariantCulture));
        }
    }

    public IReadOnlyList<string> Warnings(DateTimeOffset now, SpendLimits limits)
    {
        var local = now.ToLocalTime();
        var day = SpentToday(now);
        var month = ledger.SpentInMonth(now);
        var messages = new List<string>();
        if (day < limits.DailyUsd && day >= limits.DailyUsd * limits.WarnAt && Once($"warn-day:{local:yyyy-MM-dd}"))
        {
            messages.Add($"Wykorzystano {Percent(limits.WarnAt)} dziennego limitu ({Usd(day)} / {Usd(limits.DailyUsd)})");
        }
        if (month < limits.MonthlyUsd && month >= limits.MonthlyUsd * limits.WarnAt && Once($"warn-month:{local:yyyy-MM}"))
        {
            messages.Add($"Wykorzystano {Percent(limits.WarnAt)} miesięcznego limitu ({Usd(month)} / {Usd(limits.MonthlyUsd)})");
        }
        return messages;
    }

    public static string BlockedMessage(DateTimeOffset now, decimal spent, SpendLimits limits)
    {
        var local = now.ToLocalTime();
        var renewal = new DateTime(local.Year, local.Month, 1).AddMonths(1);
        return $"Limit miesięczny wyczerpany ({Usd(spent)} / {Usd(limits.MonthlyUsd)}). Odnowi się {renewal:yyyy-MM-dd}. Nagranie zachowane: whisrs transcribe-recovery";
    }

    public static string Usd(decimal value) => value.ToString("0.00", CultureInfo.InvariantCulture) + " $";

    private static string Percent(decimal share) => (share * 100).ToString("0", CultureInfo.InvariantCulture) + "%";

    private string ResetFile => Path.Combine(Path.GetDirectoryName(Path.GetFullPath(warningsFile)) ?? ".", "daily-reset");

    private DateTimeOffset? DailyReset()
    {
        lock (_gate)
        {
            return
                File.Exists(ResetFile)
                && DateTimeOffset.TryParse(
                    File.ReadAllText(ResetFile).Trim(),
                    CultureInfo.InvariantCulture,
                    DateTimeStyles.None,
                    out var at
                )
                ? at
                : null;
        }
    }

    private bool Once(string key)
    {
        lock (_gate)
        {
            _sent ??= Load();
            if (!_sent.Add(key))
            {
                return false;
            }
            Directory.CreateDirectory(Path.GetDirectoryName(Path.GetFullPath(warningsFile)) ?? ".");
            File.WriteAllText(warningsFile, JsonSerializer.Serialize(_sent));
            return true;
        }
    }

    private HashSet<string> Load()
    {
        if (!File.Exists(warningsFile))
        {
            return [];
        }
        try
        {
            return JsonSerializer.Deserialize<HashSet<string>>(File.ReadAllText(warningsFile)) ?? [];
        }
        catch (JsonException)
        {
            return [];
        }
    }
}
