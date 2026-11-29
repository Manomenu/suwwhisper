namespace Suwwhisper.Dataset;

internal sealed record DatasetEvent
{
    public string Type { get; init; } = "";
    public string Id { get; init; } = "";
    public DateTimeOffset At { get; init; }
    public string? Mode { get; init; }
    public string? App { get; init; }
    public string? WmClass { get; init; }
    public string? Title { get; init; }
    public string? Language { get; init; }
    public string? Audio { get; init; }
    public double? AudioSeconds { get; init; }
    public string? Raw { get; init; }
    public string? Cleaned { get; init; }
    public string? Corrected { get; init; }
    public string? SttModel { get; init; }
    public string? CleanupModel { get; init; }
    public string? PromptVersion { get; init; }
    public long? SttMs { get; init; }
    public long? CleanupMs { get; init; }
    public long? TotalMs { get; init; }
}
