using System.Net;
using System.Text.Json;
using Suwwhisper.Cli;
using Suwwhisper.Tests.Support;

namespace Suwwhisper.Tests;

public sealed class SpendingTests
{
    [Fact]
    [Trait("criterion", "AC-koszty-i-limity-1")]
    public async Task AC_koszty_i_limity_1_every_call_writes_one_cost_line()
    {
        await using var host = await ProxyHost.Start();

        await host.Dictate();

        var lines = await File.ReadAllLinesAsync(host.Paths.CostLog, TestContext.Current.CancellationToken);
        Assert.Equal(2, lines.Length);
        using var stt = JsonDocument.Parse(lines[0]);
        using var cleanup = JsonDocument.Parse(lines[1]);
        Assert.Equal("stt", stt.RootElement.GetProperty("kind").GetString());
        Assert.Equal(2.0, stt.RootElement.GetProperty("audio_seconds").GetDouble(), 1);
        Assert.Equal(0.0003m, stt.RootElement.GetProperty("cost_usd").GetDecimal());
        Assert.Equal("cleanup", cleanup.RootElement.GetProperty("kind").GetString());
        Assert.Equal(600, cleanup.RootElement.GetProperty("tokens_in").GetInt32());
        Assert.Equal(stt.RootElement.GetProperty("dictation").GetString(), cleanup.RootElement.GetProperty("dictation").GetString());
        Assert.False(string.IsNullOrEmpty(stt.RootElement.GetProperty("model").GetString()));
    }

    [Fact]
    [Trait("criterion", "AC-koszty-i-limity-9")]
    public async Task AC_koszty_i_limity_9_silence_before_and_after_speech_is_not_sent_or_paid_for()
    {
        await using var host = await ProxyHost.Start();

        using var response = await host.Transcribe(Wav.Speech(4, 2, 6));

        using var entry = JsonDocument.Parse((await File.ReadAllLinesAsync(host.Paths.CostLog, TestContext.Current.CancellationToken))[0]);
        Assert.InRange(entry.RootElement.GetProperty("audio_seconds").GetDouble(), 2.0, 2.7);
    }

    [Fact]
    [Trait("criterion", "AC-koszty-i-limity-10")]
    public async Task AC_koszty_i_limity_10_a_recording_whose_most_cost_exceeds_what_is_left_is_not_sent()
    {
        await using var host = await ProxyHost.Start("[limits]\ndaily_usd = 0.001\nmonthly_usd = 5\n");
        await host.Dictate();
        var before = host.OpenRouter.Calls.Count;

        using var response = await host.Transcribe(60);

        Assert.Equal(HttpStatusCode.TooManyRequests, response.StatusCode);
        Assert.Equal(before, host.OpenRouter.Calls.Count);
        Assert.Contains("warn: Limit: not sent", host.Notifier.Toasts);
    }

    [Fact]
    [Trait("criterion", "AC-koszty-i-limity-10")]
    public async Task AC_koszty_i_limity_10_a_clean_up_that_could_exceed_the_limit_is_skipped_and_the_raw_text_typed()
    {
        await using var host = await ProxyHost.Start("[limits]\ndaily_usd = 0.001\nmonthly_usd = 5\n");
        host.OpenRouter.ChatPricePerToken = 0.001m;
        host.OpenRouter.Transcript = "yyy surowy tekst";
        using var transcribed = await host.Transcribe();

        var typed = await host.Cleanup("yyy surowy tekst");

        Assert.Equal("yyy surowy tekst", typed);
        Assert.Empty(host.OpenRouter.Bodies("/chat/completions"));
        Assert.Contains("warn: Not cleaned up (limit)", host.Notifier.Toasts);
    }

    [Fact]
    [Trait("criterion", "AC-koszty-i-limity-11")]
    public async Task AC_koszty_i_limity_11_recording_is_capped_at_the_seconds_the_remaining_budget_pays_for()
    {
        await using var host = await ProxyHost.Start("[limits]\ndaily_usd = 0.001\nmonthly_usd = 5\n");

        await host.RecordStart();

        using var settings = JsonDocument.Parse(await File.ReadAllTextAsync(host.Paths.OverlayFile, TestContext.Current.CancellationToken));
        Assert.InRange(settings.RootElement.GetProperty("maxRecordMs").GetInt32(), 49350, 49450);
    }

    [Fact]
    [Trait("criterion", "AC-koszty-i-limity-2")]
    public async Task AC_koszty_i_limity_2_costs_shows_today_month_and_each_model()
    {
        await using var host = await ProxyHost.Start();
        await host.Dictate();

        var report = CommandLine.Costs(host.Paths, host.Clock.GetUtcNow());

        Assert.Contains("Dziś      0.001 $ / 0.500 $   1 dyktowań", report, StringComparison.Ordinal);
        Assert.Contains("Miesiąc   0.001 $ / 5.000 $", report, StringComparison.Ordinal);
        Assert.Contains("mistralai/voxtral-small-transcribe-3-0", report, StringComparison.Ordinal);
        Assert.Contains("openai/gpt-oss-120b:nitro", report, StringComparison.Ordinal);
    }

    [Fact]
    [Trait("criterion", "AC-koszty-i-limity-3")]
    public async Task AC_koszty_i_limity_3_without_a_config_the_defaults_apply_and_the_file_is_written()
    {
        await using var host = await ProxyHost.Start(writeConfig: false);

        using var response = await host.Client.GetAsync(new Uri("/health", UriKind.Relative), TestContext.Current.CancellationToken);
        await host.RecordStart();

        var written = await File.ReadAllTextAsync(host.Paths.ConfigFile, TestContext.Current.CancellationToken);
        Assert.Contains("daily_usd = 0.50", written, StringComparison.Ordinal);
        Assert.Contains("monthly_usd = 5.00", written, StringComparison.Ordinal);
    }

    [Fact]
    [Trait("criterion", "AC-koszty-i-limity-4")]
    public async Task AC_koszty_i_limity_4_crossing_80_percent_warns_once_per_period()
    {
        await using var host = await ProxyHost.Start("[limits]\ndaily_usd = 0.0006\nmonthly_usd = 5\n");
        host.OpenRouter.SttCost = 0.0004m;
        host.OpenRouter.CleanupCost = 0.0001m;

        await host.Dictate();
        await host.Dictate();

        Assert.Single(host.Notifier.Shown, n => n.Contains("80% dziennego limitu", StringComparison.Ordinal));
    }

    [Fact]
    [Trait("criterion", "AC-koszty-i-limity-5")]
    public async Task AC_koszty_i_limity_5_after_the_daily_limit_f8_stops_and_offers_a_reset()
    {
        await using var host = await ProxyHost.Start("[limits]\ndaily_usd = 0.0005\nmonthly_usd = 5\n");
        await host.Dictate();

        await host.RecordStart();
        using var blocked = await host.Transcribe();

        Assert.Equal(1, host.Recorder.Cancelled);
        Assert.Contains("ask: Daily limit · reset?", host.Notifier.Toasts);
        Assert.Equal(HttpStatusCode.TooManyRequests, blocked.StatusCode);

        await host.ResetDaily();
        await host.Dictate();

        Assert.Contains("ok: Daily limit reset", host.Notifier.Toasts);
        Assert.Equal(2, host.OpenRouter.Bodies("/audio/transcriptions").Count());
        Assert.Equal(1, host.Recorder.Cancelled);
    }

    [Fact]
    [Trait("criterion", "AC-koszty-i-limity-5")]
    public async Task AC_koszty_i_limity_5_the_daily_limit_starts_again_at_midnight()
    {
        await using var host = await ProxyHost.Start("[limits]\ndaily_usd = 0.0005\nmonthly_usd = 5\n");
        await host.Dictate();
        host.Clock.Advance(TimeSpan.FromDays(1));

        await host.Dictate();

        Assert.Equal(0, host.Recorder.Cancelled);
        Assert.Equal(2, host.OpenRouter.Bodies("/audio/transcriptions").Count());
    }

    [Fact]
    [Trait("criterion", "AC-koszty-i-limity-6")]
    public async Task AC_koszty_i_limity_6_after_the_monthly_limit_f8_stops_at_once_and_says_why()
    {
        await using var host = await ProxyHost.Start("[limits]\ndaily_usd = 1\nmonthly_usd = 0.0004\n");
        await host.Dictate();
        var callsBefore = host.OpenRouter.Calls.Count;

        await host.RecordStart();
        using var blocked = await host.Transcribe();

        Assert.Equal(1, host.Recorder.Cancelled);
        Assert.Contains("warn: Monthly limit reached", host.Notifier.Toasts);
        Assert.Contains(host.Notifier.Shown, n => n.Contains("Odnowi się 2026-12-01", StringComparison.Ordinal));
        Assert.Equal(HttpStatusCode.TooManyRequests, blocked.StatusCode);
        Assert.Equal(callsBefore, host.OpenRouter.Calls.Count);
    }

    [Fact]
    [Trait("criterion", "AC-koszty-i-limity-7")]
    public async Task AC_koszty_i_limity_7_a_changed_limit_applies_to_the_next_dictation()
    {
        await using var host = await ProxyHost.Start("[limits]\ndaily_usd = 1\nmonthly_usd = 0.0004\n");
        await host.Dictate();

        host.WriteConfig(ProxyHost.TestKeyConfig + "[limits]\ndaily_usd = 1\nmonthly_usd = 7\n");
        using var response = await host.Transcribe();

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
    }

    [Fact]
    [Trait("criterion", "AC-koszty-i-limity-8")]
    public async Task AC_koszty_i_limity_8_a_broken_config_keeps_the_last_good_limits_and_notifies()
    {
        await using var host = await ProxyHost.Start("[limits]\ndaily_usd = 1\nmonthly_usd = 0.0004\n");
        await host.Dictate();

        host.WriteConfig("[limits\nmonthly_usd = 7\n");
        using var response = await host.Transcribe();

        Assert.Equal(HttpStatusCode.TooManyRequests, response.StatusCode);
        Assert.Contains(host.Notifier.Shown, n => n.StartsWith("Błąd w config.toml", StringComparison.Ordinal));
    }
}
