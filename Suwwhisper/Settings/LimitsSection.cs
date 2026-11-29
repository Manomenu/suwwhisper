namespace Suwwhisper.Settings;

internal sealed record LimitsSection
{
    public decimal DailyUsd { get; init; } = 0.50m;
    public decimal MonthlyUsd { get; init; } = 5.00m;
    public decimal WarnAt { get; init; } = 0.8m;
}
