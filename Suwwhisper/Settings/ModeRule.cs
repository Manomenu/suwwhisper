namespace Suwwhisper.Settings;

internal sealed record ModeRule
{
    public string Mode { get; init; } = "other";
    public List<string> App { get; init; } = [];
    public List<string> Title { get; init; } = [];
}
