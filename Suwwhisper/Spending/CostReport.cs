using System.Globalization;
using System.Text;

namespace Suwwhisper.Spending;

internal static class CostReport
{
    public static string Render(IReadOnlyList<CostEntry> entries, DateTimeOffset now, SpendLimits limits)
    {
        var local = now.ToLocalTime();
        var today = entries.Where(e => e.At.ToLocalTime().Date == local.Date).ToList();
        var month = entries.Where(e => e.At.ToLocalTime().Year == local.Year && e.At.ToLocalTime().Month == local.Month).ToList();
        var text = new StringBuilder();
        text.AppendLine(
            CultureInfo.InvariantCulture,
            $"Dziś      {Money(today.Sum(e => e.CostUsd))} / {Money(limits.DailyUsd)}   {Dictations(today)} dyktowań   {Minutes(today)} min nagrań"
        );
        text.AppendLine(
            CultureInfo.InvariantCulture,
            $"Miesiąc   {Money(month.Sum(e => e.CostUsd))} / {Money(limits.MonthlyUsd)}   {Dictations(month)} dyktowań   {Minutes(month)} min nagrań"
        );
        foreach (var model in month.GroupBy(e => (e.Model, e.Kind)).OrderByDescending(g => g.Sum(e => e.CostUsd)))
        {
            var kind = model.Key.Kind == "stt" ? "rozpoznawanie" : "porządkowanie";
            text.AppendLine(CultureInfo.InvariantCulture, $"  {model.Key.Model, -42} {Money(model.Sum(e => e.CostUsd)), 9}   ({kind})");
        }
        return text.ToString();
    }

    private static string Money(decimal value) => value.ToString("0.000", CultureInfo.InvariantCulture) + " $";

    private static int Dictations(List<CostEntry> entries) =>
        entries.Where(e => e.Kind == "stt").Select(e => e.Dictation).Distinct().Count();

    private static string Minutes(List<CostEntry> entries) =>
        (entries.Where(e => e.Kind == "stt").Sum(e => e.AudioSeconds) / 60).ToString("0", CultureInfo.InvariantCulture);
}
