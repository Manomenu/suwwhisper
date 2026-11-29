using System.Text.Json;
using Tomlyn;

namespace Suwwhisper.Settings;

internal sealed class ConfigSource(AppPaths paths, Action<string> reportError)
{
    private static readonly TomlSerializerOptions Options = new() { PropertyNamingPolicy = JsonNamingPolicy.SnakeCaseLower };

    private readonly Lock _gate = new();
    private AppConfig _current = Parse(EmbeddedText.Read("config.toml"));
    private DateTime _loadedStamp = DateTime.MinValue;
    private string? _lastError;

    public AppConfig Current()
    {
        lock (_gate)
        {
            Refresh();
            return _current;
        }
    }

    public void EnsureFiles()
    {
        Directory.CreateDirectory(paths.ConfigDir);
        if (!File.Exists(paths.ConfigFile))
        {
            File.WriteAllText(paths.ConfigFile, EmbeddedText.Read("config.toml"));
        }
        if (!File.Exists(paths.PromptFile))
        {
            File.WriteAllText(paths.PromptFile, EmbeddedText.Read("cleanup.md"));
        }
    }

    public static AppConfig Parse(string toml) => TomlSerializer.Deserialize<AppConfig>(toml, Options) ?? new AppConfig();

    private void Refresh()
    {
        if (!File.Exists(paths.ConfigFile))
        {
            return;
        }
        var stamp = File.GetLastWriteTimeUtc(paths.ConfigFile);
        if (stamp == _loadedStamp)
        {
            return;
        }
        _loadedStamp = stamp;
        try
        {
            _current = Parse(File.ReadAllText(paths.ConfigFile));
            _lastError = null;
        }
        catch (Exception error) when (error is TomlException or JsonException or InvalidOperationException)
        {
            if (_lastError != error.Message)
            {
                _lastError = error.Message;
                reportError(error.Message);
            }
        }
    }
}
