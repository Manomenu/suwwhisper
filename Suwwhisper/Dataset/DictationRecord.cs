namespace Suwwhisper.Dataset;

internal sealed record DictationRecord(
    string Id,
    DateTimeOffset At,
    string Mode,
    string? App,
    string? Audio,
    double AudioSeconds,
    string Raw,
    string? Cleaned,
    string? Corrected,
    DateTimeOffset? CorrectedAt,
    string? SttModel,
    string? CleanupModel,
    string? PromptVersion,
    long? SttMs,
    long? CleanupMs,
    long? TotalMs
)
{
    public string? Target => Corrected ?? Cleaned;
}
