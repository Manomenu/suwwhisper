namespace Suwwhisper.Tests;

public sealed class DeployTests
{
    internal static string Repository([System.Runtime.CompilerServices.CallerFilePath] string here = "") =>
        Path.GetFullPath(Path.Combine(Path.GetDirectoryName(here) ?? ".", ".."));

    [Theory]
    [Trait("criterion", "AC-dyktowanie-11")]
    [InlineData("suwwhisper.service")]
    [InlineData("whisrs.service")]
    public async Task AC_dyktowanie_11_both_services_start_with_the_gnome_session(string unit)
    {
        var text = await File.ReadAllTextAsync(Path.Combine(Repository(), "deploy", unit), TestContext.Current.CancellationToken);
        var setup = await File.ReadAllTextAsync(Path.Combine(Repository(), "setup.sh"), TestContext.Current.CancellationToken);

        Assert.Contains("WantedBy=graphical-session.target", text, StringComparison.Ordinal);
        Assert.Contains("systemctl --user enable suwwhisper.service whisrs.service", setup, StringComparison.Ordinal);
    }

    [Fact]
    public async Task Whisrs_sends_speech_and_cleanup_to_the_proxy_and_reports_the_recording_start()
    {
        var config = await File.ReadAllTextAsync(
            Path.Combine(Repository(), "deploy", "whisrs-config.toml"),
            TestContext.Current.CancellationToken
        );

        Assert.Contains("url = \"http://127.0.0.1:8787/v1/audio/transcriptions\"", config, StringComparison.Ordinal);
        Assert.Contains("api_url = \"http://127.0.0.1:8787/v1/chat/completions\"", config, StringComparison.Ordinal);
        Assert.Contains("llm_post_process = true", config, StringComparison.Ordinal);
        Assert.Contains("audio_feedback = false", config, StringComparison.Ordinal);
        Assert.Contains(
            "on_record_start = \"curl -s -m 1 -X POST http://127.0.0.1:8787/control/record-start\"",
            config,
            StringComparison.Ordinal
        );
    }

    [Fact]
    [Trait("criterion", "AC-dyktowanie-14")]
    public async Task AC_dyktowanie_14_the_extension_stops_whisrs_after_ten_seconds_of_silence()
    {
        var extension = await File.ReadAllTextAsync(
            Path.Combine(Repository(), "gnome-extension", "extension.js"),
            TestContext.Current.CancellationToken
        );

        Assert.Contains("const SILENCE_MS = 10000;", extension, StringComparison.Ordinal);
        Assert.Contains("this._stopOnSilence(now);", extension, StringComparison.Ordinal);
        Assert.Contains("Gio.Subprocess.new([whisrs, 'toggle']", extension, StringComparison.Ordinal);
    }
}
