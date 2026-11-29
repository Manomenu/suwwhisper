namespace Suwwhisper.OpenRouter;

internal sealed record CallUsage(decimal? CostUsd, string? Provider, int TokensIn, int TokensOut, double AudioSeconds, long LatencyMs);
