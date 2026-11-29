using System.Text.Json;
using Suwwhisper.Dataset;
using Suwwhisper.Settings;

namespace Suwwhisper.Cli;

internal static class DatasetExport
{
    public static int Run(AppPaths paths, string file, ILogger output)
    {
        var lines = Lines(new DatasetStore(paths.DatasetFile, paths.AudioDir).Records(), new CleanupPrompt(paths));
        if (lines.Count == 0)
        {
            output.Print("Brak danych do eksportu");
            return 1;
        }
        File.WriteAllLines(file, lines);
        var line = $"Zapisano {lines.Count} przykładów do {file}";
        output.Print(line);
        return 0;
    }

    public static List<string> Lines(IReadOnlyList<DictationRecord> records, CleanupPrompt prompt) =>
        [
            .. records
                .Where(r => r.Target is not null)
                .Select(r =>
                    JsonSerializer.Serialize(
                        new
                        {
                            messages = new[]
                            {
                                new { role = "system", content = prompt.Render(r.Mode) },
                                new { role = "user", content = $"<transcript>\n{r.Raw}\n</transcript>" },
                                new { role = "assistant", content = r.Target ?? "" },
                            },
                        }
                    )
                ),
        ];
}
