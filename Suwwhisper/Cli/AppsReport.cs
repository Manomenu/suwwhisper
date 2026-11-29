using System.Globalization;
using System.Text;
using Suwwhisper.Dataset;
using Suwwhisper.Desktop;
using Suwwhisper.Dictation;
using Suwwhisper.Settings;

namespace Suwwhisper.Cli;

internal static class AppsReport
{
    public static IReadOnlyList<AppUsage> Usage(IEnumerable<DatasetEvent> dictations, ModesSection modes) =>
        [
            .. dictations
                .GroupBy(e => (App: e.App ?? "", WmClass: e.WmClass ?? ""))
                .Select(group =>
                {
                    var titles = group
                        .Select(e => e.Title ?? "")
                        .Where(t => t.Length > 0)
                        .GroupBy(t => t)
                        .OrderByDescending(t => t.Count())
                        .Select(t => t.Key)
                        .Take(3)
                        .ToList();
                    var window = new FocusedWindow(group.Key.App, group.Key.WmClass, titles.FirstOrDefault() ?? "");
                    return new AppUsage(group.Key.App, group.Key.WmClass, group.Count(), titles, ModeResolver.Resolve(window, modes));
                })
                .OrderByDescending(u => u.Dictations),
        ];

    public static string Render(IReadOnlyList<AppUsage> usage)
    {
        if (usage.Count == 0)
        {
            return "Brak dyktowań w zbiorze danych";
        }
        var text = new StringBuilder();
        text.AppendLine("Dyktowań  Tryb        Aplikacja (klasa okna)   najczęstsze tytuły");
        foreach (var app in usage)
        {
            var name = app.App.Length > 0 ? app.App : "(nieznana)";
            var titles = string.Join(" | ", app.Titles.Select(t => t.Length > 40 ? t[..40] + "…" : t));
            text.AppendLine(CultureInfo.InvariantCulture, $"{app.Dictations, 8}  {app.Mode, -10}  {name} ({app.WmClass})   {titles}");
        }
        return text.ToString().TrimEnd();
    }
}
