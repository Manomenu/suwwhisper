namespace Suwwhisper.Settings;

internal sealed record DictationSection
{
    public string Language { get; init; } = "";
    public List<string> Languages { get; init; } = ["pl", "en"];
    public int CleanupTimeoutMs { get; init; } = 3000;
    public int CorrectionWindowMinutes { get; init; } = 15;
    public int SilenceStopSeconds { get; init; } = 10;
    public double SilenceLevel { get; init; } = 0.2;
    public double SilenceShareOfPeak { get; init; } = 0.35;
}
