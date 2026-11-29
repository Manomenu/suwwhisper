namespace Suwwhisper.Settings;

internal sealed record ModesSection
{
    public List<ModeRule> Rules { get; init; } = [];
}
