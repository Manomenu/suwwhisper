using System.Text.Json;
using Suwwhisper.Cli;
using Suwwhisper.Dataset;
using Suwwhisper.Settings;
using Suwwhisper.Tests.Support;

namespace Suwwhisper.Tests;

public sealed class DatasetTests
{
    [Fact]
    [Trait("criterion", "AC-zbior-danych-1")]
    public async Task AC_zbior_danych_1_a_dictation_leaves_its_audio_texts_mode_models_and_times()
    {
        await using var host = await ProxyHost.StartWithShippedConfig();
        host.Window.Window = new Desktop.FocusedWindow("com.slack.Slack.desktop", "Slack", "Slack");
        host.OpenRouter.Cleaned = "Hej, będę o siódmej";

        await host.Dictate("yyy hej, będę o siódmej");

        var record = Assert.Single(Store(host.Paths).Records());
        Assert.Equal("yyy hej, będę o siódmej", record.Raw);
        Assert.Equal("Hej, będę o siódmej", record.Cleaned);
        Assert.Equal("team", record.Mode);
        var dictation = Assert.Single(Store(host.Paths).Dictations());
        Assert.Equal(("com.slack.Slack.desktop", "Slack", "Slack"), (dictation.App, dictation.WmClass, dictation.Title));
        Assert.Equal("mistralai/voxtral-small-transcribe-3-0", record.SttModel);
        Assert.Equal("openai/gpt-oss-120b:nitro", record.CleanupModel);
        Assert.False(string.IsNullOrEmpty(record.PromptVersion));
        Assert.NotNull(record.TotalMs);
        Assert.True(File.Exists(record.Audio));
        Assert.StartsWith(host.Paths.DataDir, record.Audio, StringComparison.Ordinal);
    }

    [Fact]
    [Trait("criterion", "AC-zbior-danych-2")]
    public async Task AC_zbior_danych_2_the_stored_audio_takes_at_most_2_5_kb_per_second()
    {
        await using var host = await ProxyHost.Start();

        await host.Dictate();

        var record = Assert.Single(Store(host.Paths).Records());
        var size = new FileInfo(record.Audio ?? "").Length;
        Assert.InRange(size / record.AudioSeconds, 1, 2500);
    }

    [Fact]
    [Trait("criterion", "AC-zbior-danych-3")]
    public async Task AC_zbior_danych_3_f9_saves_the_selection_as_the_correction_of_the_last_dictation()
    {
        await using var host = await ProxyHost.Start();
        await host.Dictate();
        host.Window.Selection = "Hej, będę koło siódmej";
        host.Clock.Advance(TimeSpan.FromMinutes(10));

        await host.Correct();

        var record = Assert.Single(Store(host.Paths).Records());
        Assert.Equal("Hej, będę koło siódmej", record.Corrected);
        Assert.Contains(host.Notifier.Toasts, n => n.Contains("Zapisano poprawkę do dyktowania z", StringComparison.Ordinal));
    }

    [Theory]
    [Trait("criterion", "AC-zbior-danych-4")]
    [InlineData("", 1, true, "Nic nie jest zaznaczone")]
    [InlineData(null, 1, true, "Nie da się odczytać zaznaczenia")]
    [InlineData("Poprawka", 16, true, "Brak dyktowania z ostatnich 15 minut")]
    [InlineData("Poprawka", 1, false, "Zbieranie danych jest wyłączone")]
    public async Task AC_zbior_danych_4_a_correction_without_selection_too_late_or_disabled_is_not_saved(
        string? selection,
        int minutesLater,
        bool enabled,
        string reason
    )
    {
        await using var host = await ProxyHost.Start();
        await host.Dictate();
        host.WriteConfig(ProxyHost.TestKeyConfig + $"[dataset]\nenabled = {(enabled ? "true" : "false")}\n");
        host.Window.Selection = selection;
        host.Clock.Advance(TimeSpan.FromMinutes(minutesLater));

        await host.Correct();

        Assert.Null(Assert.Single(Store(host.Paths).Records()).Corrected);
        Assert.Contains(host.Notifier.Toasts, n => n.Contains(reason, StringComparison.Ordinal));
    }

    [Fact]
    public async Task A_selection_left_over_from_an_earlier_dictation_is_not_saved_as_a_correction()
    {
        await using var host = await ProxyHost.Start();
        host.OpenRouter.Cleaned = "Siema, jak się masz?";
        await host.Dictate("siema jak się masz");
        host.OpenRouter.Cleaned = "Siemka, chłopie";
        await host.Dictate("siemka chłopie");
        host.Window.Selection = "Siema, jak się masz?";

        await host.Correct();

        Assert.All(Store(host.Paths).Records(), r => Assert.Null(r.Corrected));
        Assert.Contains(host.Notifier.Toasts, n => n.Contains("To zaznaczenie pochodzi z dyktowania z", StringComparison.Ordinal));
    }

    [Fact]
    public async Task A_selection_equal_to_the_typed_text_is_not_a_correction()
    {
        await using var host = await ProxyHost.Start();
        host.OpenRouter.Cleaned = "Siemka, chłopie";
        await host.Dictate("siemka chłopie");
        host.Window.Selection = "Siemka, chłopie";

        await host.Correct();

        Assert.Null(Assert.Single(Store(host.Paths).Records()).Corrected);
        Assert.Contains(host.Notifier.Toasts, n => n.Contains("taki sam jak wpisany", StringComparison.Ordinal));
    }

    [Fact]
    [Trait("criterion", "AC-zbior-danych-5")]
    public void AC_zbior_danych_5_export_uses_the_correction_and_otherwise_the_cleaned_text()
    {
        var at = new DateTimeOffset(2026, 11, 29, 12, 0, 0, TimeSpan.Zero);
        DictationRecord[] records =
        [
            new("a", at, "team", null, null, 2, "raw a", "cleaned a", "corrected a", at, null, null, null, null, null, null),
            new("b", at, "messenger", null, null, 2, "raw b", "cleaned b", null, null, null, null, null, null, null, null),
            new("c", at, "other", null, null, 2, "raw c", null, null, null, null, null, null, null, null, null),
        ];
        var prompt = new CleanupPrompt(new AppPaths("/nonexistent", "/nonexistent", "/nonexistent"));

        var lines = DatasetExport.Lines(records, prompt);

        Assert.Equal(2, lines.Count);
        using var first = JsonDocument.Parse(lines[0]);
        var messages = first.RootElement.GetProperty("messages");
        Assert.Contains("Mode: team", messages[0].GetProperty("content").GetString(), StringComparison.Ordinal);
        Assert.Equal("<transcript>\nraw a\n</transcript>", messages[1].GetProperty("content").GetString());
        Assert.Equal("corrected a", messages[2].GetProperty("content").GetString());
        using var second = JsonDocument.Parse(lines[1]);
        Assert.Equal("cleaned b", second.RootElement.GetProperty("messages")[2].GetProperty("content").GetString());
    }

    [Theory]
    [Trait("criterion", "AC-zbior-danych-6")]
    [InlineData("Hej, będę o siódmej", "hej będę o siódmej", 1.0)]
    [InlineData("jeden dwa trzy cztery", "jeden dwa trzy", 0.75)]
    [InlineData("jeden dwa", "zupełnie inne", 0.0)]
    public void AC_zbior_danych_6_eval_scores_word_agreement_with_the_saved_text(string expected, string actual, double score) =>
        Assert.Equal(score, DatasetEval.Similarity(expected, actual), 2);

    [Fact]
    [Trait("criterion", "AC-zbior-danych-7")]
    public async Task AC_zbior_danych_7_with_collection_off_nothing_is_saved_but_costs_are_logged()
    {
        await using var host = await ProxyHost.Start("[dataset]\nenabled = false\n");

        await host.Dictate();

        Assert.False(File.Exists(host.Paths.DatasetFile));
        Assert.False(Directory.Exists(host.Paths.AudioDir));
        Assert.Equal(2, (await File.ReadAllLinesAsync(host.Paths.CostLog, TestContext.Current.CancellationToken)).Length);
    }

    [Fact]
    [Trait("criterion", "AC-zbior-danych-8")]
    public async Task AC_zbior_danych_8_prune_removes_older_entries_with_their_audio()
    {
        await using var host = await ProxyHost.Start();
        await host.Dictate("stare");
        host.Clock.Advance(TimeSpan.FromDays(100));
        await host.Dictate("nowe");
        var old = Store(host.Paths).Records()[0];

        var removed = Store(host.Paths).Prune(host.Clock.GetUtcNow().AddDays(-90));

        Assert.Equal(1, removed);
        var left = Assert.Single(Store(host.Paths).Records());
        Assert.Equal("nowe", left.Raw);
        Assert.False(File.Exists(old.Audio));
    }

    [Fact]
    [Trait("criterion", "AC-zbior-danych-9")]
    public async Task AC_zbior_danych_9_apps_lists_each_app_with_its_dictations_titles_and_mode()
    {
        await using var host = await ProxyHost.StartWithShippedConfig();
        host.Window.Window = new Desktop.FocusedWindow("org.mozilla.firefox.desktop", "firefox", "Messenger | Facebook");
        await host.Dictate();
        await host.Dictate();
        host.Window.Window = new Desktop.FocusedWindow("org.gnome.Ptyxis.desktop", "ptyxis", "claude");
        await host.Dictate();

        var usage = AppsReport.Usage(
            Store(host.Paths).Dictations(),
            Settings.ConfigSource.Parse(await File.ReadAllTextAsync(host.Paths.ConfigFile, TestContext.Current.CancellationToken)).Modes
        );
        var report = AppsReport.Render(usage);

        Assert.Equal(2, usage.Count);
        Assert.Equal(("org.mozilla.firefox.desktop", 2, "messenger"), (usage[0].App, usage[0].Dictations, usage[0].Mode));
        Assert.Equal(["Messenger | Facebook"], usage[0].Titles);
        Assert.Equal(("org.gnome.Ptyxis.desktop", 1, "other"), (usage[1].App, usage[1].Dictations, usage[1].Mode));
        Assert.Contains("org.mozilla.firefox.desktop (firefox)", report, StringComparison.Ordinal);
    }

    [Fact]
    public async Task History_shows_what_was_said_and_what_was_typed()
    {
        await using var host = await ProxyHost.Start();
        host.OpenRouter.Cleaned = "Hej, będę o siódmej";
        await host.Dictate("yyy hej, będę o siódmej");
        var store = Store(host.Paths);

        var history = HistoryReport.Render(store.Records(), store.Dictations(), 10);

        Assert.Contains("powiedziane: yyy hej, będę o siódmej", history, StringComparison.Ordinal);
        Assert.Contains("wpisane:     Hej, będę o siódmej", history, StringComparison.Ordinal);
    }

    private static DatasetStore Store(AppPaths paths) => new(paths.DatasetFile, paths.AudioDir);
}
