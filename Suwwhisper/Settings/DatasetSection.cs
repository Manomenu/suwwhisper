namespace Suwwhisper.Settings;

internal sealed record DatasetSection
{
    public bool Enabled { get; init; } = true;
    public int OpusBitrateKbps { get; init; } = 16;
}
