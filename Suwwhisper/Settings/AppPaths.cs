namespace Suwwhisper.Settings;

internal sealed record AppPaths(string ConfigDir, string DataDir, string StateDir)
{
    public string ConfigFile => Path.Combine(ConfigDir, "config.toml");
    public string PromptFile => Path.Combine(ConfigDir, "cleanup.md");
    public string CostLog => Path.Combine(StateDir, "costs.jsonl");
    public string WarningsFile => Path.Combine(StateDir, "warnings.json");
    public string OverlayFile => Path.Combine(StateDir, "overlay.json");
    public string DatasetFile => Path.Combine(DataDir, "dictations.jsonl");
    public string AudioDir => Path.Combine(DataDir, "audio");

    public static AppPaths FromEnvironment()
    {
        var home = Environment.GetFolderPath(Environment.SpecialFolder.UserProfile);
        return new AppPaths(
            Path.Combine(XdgDir("XDG_CONFIG_HOME", Path.Combine(home, ".config")), "suwwhisper"),
            Path.Combine(XdgDir("XDG_DATA_HOME", Path.Combine(home, ".local", "share")), "suwwhisper"),
            Path.Combine(XdgDir("XDG_STATE_HOME", Path.Combine(home, ".local", "state")), "suwwhisper")
        );
    }

    private static string XdgDir(string variable, string fallback)
    {
        var value = Environment.GetEnvironmentVariable(variable);
        return string.IsNullOrWhiteSpace(value) ? fallback : value;
    }
}
