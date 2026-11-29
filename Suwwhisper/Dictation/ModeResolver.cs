using Suwwhisper.Desktop;
using Suwwhisper.Settings;

namespace Suwwhisper.Dictation;

internal static class ModeResolver
{
    public static string Resolve(FocusedWindow window, ModesSection modes)
    {
        foreach (var rule in modes.Rules)
        {
            var appMatch = rule.App.Any(part => Contains(window.App, part) || Contains(window.WmClass, part));
            var titleMatch = rule.Title.Any(part => Contains(window.Title, part));
            if (appMatch || titleMatch)
            {
                return rule.Mode;
            }
        }
        return Modes.Other;
    }

    private static bool Contains(string value, string part) => part.Length > 0 && value.Contains(part, StringComparison.OrdinalIgnoreCase);
}
