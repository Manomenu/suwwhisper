using System.Net;
using Suwwhisper.Desktop;
using Suwwhisper.Tests.Support;

namespace Suwwhisper.Tests;

public sealed class DictationTests
{
    [Fact]
    [Trait("criterion", "AC-dyktowanie-1")]
    public async Task AC_dyktowanie_1_whisrs_gets_the_transcript_then_the_cleaned_text()
    {
        await using var host = await ProxyHost.Start();
        host.OpenRouter.Transcript = "yyy hej, będę o siódmej";
        host.OpenRouter.Cleaned = "Hej, będę o siódmej";

        using var transcribed = await host.Transcribe();
        var transcript = await transcribed.Content.ReadAsStringAsync(TestContext.Current.CancellationToken);
        var cleaned = await host.Cleanup("yyy hej, będę o siódmej");

        Assert.Equal(HttpStatusCode.OK, transcribed.StatusCode);
        Assert.Contains("yyy hej, będę o siódmej", transcript, StringComparison.Ordinal);
        Assert.Equal("Hej, będę o siódmej", cleaned);
        var sttBody = Assert.Single(host.OpenRouter.Bodies("/audio/transcriptions"));
        Assert.Equal("ogg", sttBody?["input_audio"]?["format"]?.GetValue<string>());
        var chat = Assert.Single(host.OpenRouter.Bodies("/chat/completions"));
        Assert.Equal("<transcript>\nyyy hej, będę o siódmej\n</transcript>", chat?["messages"]?[1]?["content"]?.GetValue<string>());
    }

    [Theory]
    [Trait("criterion", "AC-dyktowanie-8")]
    [InlineData("com.slack.Slack.desktop", "", "Slack | general", "team")]
    [InlineData("org.mozilla.firefox.desktop", "firefox", "Messenger | Facebook", "messenger")]
    [InlineData("org.signal.Signal.desktop", "Signal", "Signal", "messenger")]
    [InlineData("com.discordapp.Discord.desktop", "discord", "#general | Discord", "casual")]
    [InlineData("org.mozilla.firefox.desktop", "firefox", "#memes | Discord — Mozilla Firefox", "casual")]
    [InlineData("org.gnome.Ptyxis.desktop", "ptyxis", "claude", "terminal")]
    [InlineData("herdr-app.desktop", "herdr-app", "claude", "terminal")]
    [InlineData("org.gnome.TextEditor.desktop", "gnome-text-editor", "notatki.md", "other")]
    [InlineData("", "", "", "other")]
    public async Task AC_dyktowanie_8_the_mode_follows_the_app_focused_when_recording_starts(
        string app,
        string wmClass,
        string title,
        string mode
    )
    {
        await using var host = await ProxyHost.StartWithShippedConfig();
        host.Window.Window = new FocusedWindow(app, wmClass, title);

        await host.Dictate();

        var chat = Assert.Single(host.OpenRouter.Bodies("/chat/completions"));
        Assert.Contains($"Mode: {mode}\n", chat?["messages"]?[0]?["content"]?.GetValue<string>(), StringComparison.Ordinal);
    }

    [Fact]
    [Trait("criterion", "AC-dyktowanie-9")]
    public async Task AC_dyktowanie_9_slow_cleanup_types_the_raw_transcript_and_notifies()
    {
        await using var host = await ProxyHost.Start("[dictation]\ncleanup_timeout_ms = 3000\n");
        host.OpenRouter.CleanupHangsAfter = () => host.Clock.Advance(TimeSpan.FromMilliseconds(3001));

        var typed = await host.Dictate("yyy surowy tekst");

        Assert.Equal("yyy surowy tekst", typed);
        Assert.Contains(host.Notifier.Toasts, n => n.StartsWith("warn: Not cleaned up", StringComparison.Ordinal));
    }

    [Fact]
    [Trait("criterion", "AC-dyktowanie-10")]
    public async Task AC_dyktowanie_10_failed_recognition_types_nothing_notifies_and_points_to_the_recovery()
    {
        await using var host = await ProxyHost.Start();
        host.OpenRouter.SttStatus = HttpStatusCode.BadGateway;

        using var response = await host.Transcribe();

        Assert.Equal(HttpStatusCode.BadGateway, response.StatusCode);
        Assert.DoesNotContain(
            "\"text\"",
            await response.Content.ReadAsStringAsync(TestContext.Current.CancellationToken),
            StringComparison.Ordinal
        );
        Assert.Contains(host.Notifier.Shown, n => n.Contains("whisrs transcribe-recovery", StringComparison.Ordinal));
        Assert.Empty(host.OpenRouter.Bodies("/chat/completions"));
    }

    [Fact]
    public async Task A_transcript_in_a_script_outside_the_spoken_languages_is_retried_with_the_first_language()
    {
        await using var host = await ProxyHost.Start();
        host.OpenRouter.Transcript = "سیما، جمعه، یکشنبه‌هاش.";
        host.OpenRouter.TranscriptWithHint = "Siema, ziomek, jak się masz?";

        using var response = await host.Transcribe();

        Assert.Contains(
            "Siema, ziomek, jak się masz?",
            await response.Content.ReadAsStringAsync(TestContext.Current.CancellationToken),
            StringComparison.Ordinal
        );
        var calls = host.OpenRouter.Bodies("/audio/transcriptions").ToList();
        Assert.Equal(2, calls.Count);
        Assert.Null(calls[0]?["language"]);
        Assert.Equal("pl", calls[1]?["language"]?.GetValue<string>());
    }

    [Fact]
    public async Task A_latin_transcript_is_not_retried_so_mixed_polish_and_english_stays_as_spoken()
    {
        await using var host = await ProxyHost.Start();
        host.OpenRouter.Transcript = "Zrób review tego pull requesta, please";

        using var response = await host.Transcribe();

        Assert.Single(host.OpenRouter.Bodies("/audio/transcriptions"));
    }

    [Fact]
    [Trait("criterion", "AC-dyktowanie-12")]
    public async Task AC_dyktowanie_12_recording_start_shows_the_mode_on_screen_and_whisrs_plays_no_tone()
    {
        await using var host = await ProxyHost.StartWithShippedConfig();
        host.Window.Window = new FocusedWindow("com.slack.Slack.desktop", "Slack", "Slack");
        var whisrs = await File.ReadAllTextAsync(
            Path.Combine(DeployTests.Repository(), "deploy", "whisrs-config.toml"),
            TestContext.Current.CancellationToken
        );

        await host.RecordStart();

        Assert.Equal(["mode: team"], host.Notifier.Toasts);
        Assert.Contains("audio_feedback = false", whisrs, StringComparison.Ordinal);
    }

    [Fact]
    [Trait("criterion", "AC-dyktowanie-13")]
    public async Task AC_dyktowanie_13_in_a_terminal_the_typed_text_never_contains_a_line_break()
    {
        await using var host = await ProxyHost.StartWithShippedConfig();
        host.Window.Window = new FocusedWindow("herdr-app.desktop", "herdr-app", "claude");
        host.OpenRouter.Cleaned = "Kup:\n- mleko\n- jajka\n- mąkę";

        var typed = await host.Dictate("kup mleko jajka i mąkę");

        Assert.Equal("Kup: - mleko - jajka - mąkę", typed);
    }

    [Fact]
    [Trait("criterion", "AC-dyktowanie-14")]
    public async Task AC_dyktowanie_14_recording_start_hands_the_silence_settings_to_the_extension()
    {
        await using var host = await ProxyHost.Start("[dictation]\nsilence_stop_seconds = 7\nsilence_level = 0.25\n");

        await host.RecordStart();

        using var settings = System.Text.Json.JsonDocument.Parse(
            await File.ReadAllTextAsync(host.Paths.OverlayFile, TestContext.Current.CancellationToken)
        );
        Assert.Equal(7000, settings.RootElement.GetProperty("silenceStopMs").GetInt32());
        Assert.Equal(0.25, settings.RootElement.GetProperty("silenceLevel").GetDouble());
        Assert.Equal(0.35, settings.RootElement.GetProperty("silenceShareOfPeak").GetDouble());
    }

    [Fact]
    public async Task Silence_shorter_than_half_a_second_is_not_sent()
    {
        await using var host = await ProxyHost.Start();

        using var response = await host.Transcribe(0.3);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Empty(host.OpenRouter.Calls);
    }
}
