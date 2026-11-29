namespace Suwwhisper.Spending;

internal sealed record CostEntry
{
    public DateTimeOffset At { get; init; }
    public string Dictation { get; init; } = "";
    public string Kind { get; init; } = "";
    public string Model { get; init; } = "";
    public string? Provider { get; init; }
    public double AudioSeconds { get; init; }
    public int TokensIn { get; init; }
    public int TokensOut { get; init; }
    public decimal CostUsd { get; init; }
    public bool Estimated { get; init; }
    public long LatencyMs { get; init; }
    public string Tier { get; init; } = "normal";
    public string? Error { get; init; }
}
