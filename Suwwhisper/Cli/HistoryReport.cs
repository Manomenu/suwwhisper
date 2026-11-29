using System.Globalization;
using System.Text;
using Suwwhisper.Dataset;

namespace Suwwhisper.Cli;

internal static class HistoryReport
{
    public static string Render(IReadOnlyList<DictationRecord> records, IReadOnlyList<DatasetEvent> dictations, int last)
    {
        if (records.Count == 0)
        {
            return "Brak dyktowań w zbiorze danych";
        }
        var apps = dictations.ToDictionary(e => e.Id, e => e.App is { Length: > 0 } app ? app : e.WmClass ?? "");
        var text = new StringBuilder();
        foreach (var record in records.TakeLast(last))
        {
            var app = apps.GetValueOrDefault(record.Id, "");
            var total = record.TotalMs is { } ms ? $"{ms} ms" : "bez porządkowania";
            text.AppendLine(
                CultureInfo.InvariantCulture,
                $"{record.At.ToLocalTime():yyyy-MM-dd HH:mm:ss}  {record.Mode, -9}  {(app.Length > 0 ? app : "(nieznana)")}  {total}"
            );
            text.AppendLine(CultureInfo.InvariantCulture, $"  powiedziane: {record.Raw}");
            text.AppendLine(CultureInfo.InvariantCulture, $"  wpisane:     {record.Cleaned ?? record.Raw}");
            if (record.Corrected is { } corrected)
            {
                text.AppendLine(CultureInfo.InvariantCulture, $"  poprawka:    {corrected}");
            }
        }
        return text.ToString().TrimEnd();
    }
}
