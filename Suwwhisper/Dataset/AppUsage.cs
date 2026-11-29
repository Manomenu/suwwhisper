namespace Suwwhisper.Dataset;

internal sealed record AppUsage(string App, string WmClass, int Dictations, IReadOnlyList<string> Titles, string Mode);
