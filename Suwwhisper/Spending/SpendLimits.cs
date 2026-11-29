namespace Suwwhisper.Spending;

internal sealed record SpendLimits(decimal DailyUsd, decimal MonthlyUsd, decimal WarnAt);
