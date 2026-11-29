namespace Suwwhisper.Settings;

internal sealed record DictationSection
{
    public string Language { get; init; } = "";
    public int CleanupTimeoutMs { get; init; } = 3000;
    public int CorrectionWindowMinutes { get; init; } = 15;
}
