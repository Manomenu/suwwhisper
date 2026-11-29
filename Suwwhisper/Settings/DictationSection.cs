namespace Suwwhisper.Settings;

internal sealed record DictationSection
{
    public string Language { get; init; } = "";
    public List<string> Languages { get; init; } = ["pl", "en"];
    public int CleanupTimeoutMs { get; init; } = 3000;
    public int CorrectionWindowMinutes { get; init; } = 15;
}
