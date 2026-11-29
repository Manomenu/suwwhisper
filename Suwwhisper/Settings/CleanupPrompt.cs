using System.Security.Cryptography;
using System.Text;

namespace Suwwhisper.Settings;

internal sealed class CleanupPrompt(AppPaths paths)
{
    private readonly Lock _gate = new();
    private string _text = EmbeddedText.Read("cleanup.md");
    private DateTime _stamp = DateTime.MinValue;

    public string Version
    {
        get
        {
            var hash = SHA256.HashData(Encoding.UTF8.GetBytes(Template()));
            return Convert.ToHexStringLower(hash)[..8];
        }
    }

    public string Render(string mode) => Template().Replace("{mode}", mode, StringComparison.Ordinal);

    private string Template()
    {
        lock (_gate)
        {
            if (File.Exists(paths.PromptFile))
            {
                var stamp = File.GetLastWriteTimeUtc(paths.PromptFile);
                if (stamp != _stamp)
                {
                    _stamp = stamp;
                    _text = File.ReadAllText(paths.PromptFile);
                }
            }
            return _text;
        }
    }
}
