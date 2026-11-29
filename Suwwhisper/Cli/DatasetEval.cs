using System.Globalization;
using Suwwhisper.Dataset;
using Suwwhisper.OpenRouter;
using Suwwhisper.Settings;

namespace Suwwhisper.Cli;

internal static class DatasetEval
{
    public static async Task<int> Run(AppPaths paths, List<string> models, int last, ILogger output)
    {
        if (models.Count == 0)
        {
            output.Fail("Podaj modele: --stt MODEL [MODEL...]");
            return 2;
        }
        var config = CommandLine.Config(paths);
        using var http = new HttpClient { Timeout = TimeSpan.FromSeconds(60) };
        var client = new OpenRouterClient(
            http,
            () => config.Openrouter.BaseUrl,
            () => Environment.GetEnvironmentVariable(config.Openrouter.ApiKeyEnv)
        );
        var records = new DatasetStore(paths.DatasetFile, paths.AudioDir)
            .Records()
            .Where(r => r.Audio is not null && File.Exists(r.Audio))
            .TakeLast(last)
            .ToList();
        if (records.Count == 0)
        {
            output.Print("Brak nagrań w zbiorze danych");
            return 1;
        }
        var totals = models.ToDictionary(m => m, _ => new List<(long Ms, double Similarity)>());
        foreach (var record in records)
        {
            var header = $"\n== {record.Id} ({record.AudioSeconds:0.0} s) zapisane [{record.SttModel}]:\n   {record.Raw}";
            output.Print(header);
            var audio = await File.ReadAllBytesAsync(record.Audio ?? "");
            foreach (var model in models)
            {
                try
                {
                    var result = await client.Transcribe(audio, "ogg", model, config.Dictation.Language, CancellationToken.None);
                    var similarity = Similarity(record.Corrected ?? record.Raw, result.Text);
                    totals[model].Add((result.Usage.LatencyMs, similarity));
                    var line = $"   {model} {result.Usage.LatencyMs} ms, zgodność {similarity:P0}:\n   {result.Text}";
                    output.Print(line);
                }
                catch (Exception error) when (error is OpenRouterFailure or HttpRequestException or TaskCanceledException)
                {
                    var line = $"   {model} BŁĄD {error.Message}";
                    output.Print(line);
                }
            }
        }
        output.Print("\nPodsumowanie (zgodność słów z zapisanym tekstem, mediana czasu):");
        foreach (var (model, results) in totals.Where(t => t.Value.Count > 0))
        {
            var median = results.Select(r => r.Ms).Order().ElementAt(results.Count / 2);
            var line = string.Create(
                CultureInfo.InvariantCulture,
                $"  {model, -42} {results.Average(r => r.Similarity), 6:P0}  {median, 6} ms"
            );
            output.Print(line);
        }
        return 0;
    }

    public static double Similarity(string expected, string actual)
    {
        var a = Words(expected);
        var b = Words(actual);
        if (a.Length == 0 && b.Length == 0)
        {
            return 1;
        }
        var previous = new int[b.Length + 1];
        var current = new int[b.Length + 1];
        for (var j = 0; j <= b.Length; j++)
        {
            previous[j] = j;
        }
        for (var i = 1; i <= a.Length; i++)
        {
            current[0] = i;
            for (var j = 1; j <= b.Length; j++)
            {
                var cost = a[i - 1] == b[j - 1] ? 0 : 1;
                current[j] = Math.Min(Math.Min(current[j - 1] + 1, previous[j] + 1), previous[j - 1] + cost);
            }
            (previous, current) = (current, previous);
        }
        return 1 - ((double)previous[b.Length] / Math.Max(a.Length, b.Length));
    }

    private static string[] Words(string text) =>
        text.ToLowerInvariant()
            .Split([' ', '\n', '\t', ',', '.', '!', '?', ':', ';', '(', ')', '"', '„', '”'], StringSplitOptions.RemoveEmptyEntries);
}
