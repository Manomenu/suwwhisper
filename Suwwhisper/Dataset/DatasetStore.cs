using Suwwhisper.Spending;

namespace Suwwhisper.Dataset;

internal sealed class DatasetStore(string datasetFile, string audioDir)
{
    private readonly Lock _gate = new();

    public string SaveAudio(string id, byte[] opus)
    {
        Directory.CreateDirectory(audioDir);
        var path = Path.Combine(audioDir, $"{id}.ogg");
        File.WriteAllBytes(path, opus);
        return path;
    }

    public void Append(DatasetEvent entry) => JsonLines.Append(datasetFile, entry);

    public IReadOnlyList<DictationRecord> Records()
    {
        var merged = new Dictionary<string, DictationRecord>();
        var order = new List<string>();
        foreach (var e in JsonLines.Read<DatasetEvent>(datasetFile))
        {
            if (e.Type == "dictation")
            {
                if (!merged.ContainsKey(e.Id))
                {
                    order.Add(e.Id);
                }
                merged[e.Id] = new DictationRecord(
                    e.Id,
                    e.At,
                    e.Mode ?? "other",
                    e.App,
                    e.Audio,
                    e.AudioSeconds ?? 0,
                    e.Raw ?? "",
                    null,
                    null,
                    null,
                    e.SttModel,
                    null,
                    null,
                    e.SttMs,
                    null,
                    null
                );
            }
            else if (merged.TryGetValue(e.Id, out var record))
            {
                merged[e.Id] = e.Type switch
                {
                    "cleanup" => record with
                    {
                        Cleaned = e.Cleaned,
                        CleanupModel = e.CleanupModel,
                        PromptVersion = e.PromptVersion,
                        CleanupMs = e.CleanupMs,
                        TotalMs = e.TotalMs,
                    },
                    "correction" => record with { Corrected = e.Corrected, CorrectedAt = e.At },
                    _ => record,
                };
            }
        }
        return [.. order.Select(id => merged[id])];
    }

    public IReadOnlyList<DatasetEvent> Dictations() => [.. JsonLines.Read<DatasetEvent>(datasetFile).Where(e => e.Type == "dictation")];

    public int Prune(DateTimeOffset olderThan)
    {
        lock (_gate)
        {
            var records = Records();
            var dropped = records.Where(r => r.At < olderThan).Select(r => r.Id).ToHashSet();
            if (dropped.Count == 0)
            {
                return 0;
            }
            var kept = JsonLines.Read<DatasetEvent>(datasetFile).Where(e => !dropped.Contains(e.Id)).ToList();
            var temporary = datasetFile + ".tmp";
            File.Delete(temporary);
            foreach (var e in kept)
            {
                JsonLines.Append(temporary, e);
            }
            if (kept.Count == 0)
            {
                File.WriteAllText(temporary, "");
            }
            File.Move(temporary, datasetFile, overwrite: true);
            foreach (var record in records.Where(r => dropped.Contains(r.Id)))
            {
                if (record.Audio is { } audio)
                {
                    File.Delete(audio);
                }
            }
            return dropped.Count;
        }
    }
}
