namespace Suwwhisper.Dictation;

internal static class Script
{
    public static bool OutsideLatin(string text) => text.Any(c => char.IsLetter(c) && c > '\u024F');
}
