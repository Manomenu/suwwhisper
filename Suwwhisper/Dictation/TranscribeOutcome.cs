namespace Suwwhisper.Dictation;

internal sealed record TranscribeOutcome(int Status, string Text, string? Error)
{
    public static TranscribeOutcome Ok(string text) => new(200, text, null);
}
