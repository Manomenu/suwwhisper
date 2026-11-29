namespace Suwwhisper.Settings;

internal sealed record AppConfig
{
    public OpenRouterSection Openrouter { get; init; } = new();
    public ModelsSection Models { get; init; } = new();
    public LimitsSection Limits { get; init; } = new();
    public DictationSection Dictation { get; init; } = new();
    public ModesSection Modes { get; init; } = new();
    public DatasetSection Dataset { get; init; } = new();
}
