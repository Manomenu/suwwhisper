using System.Globalization;
using System.Text.Json.Nodes;
using Suwwhisper.Dataset;
using Suwwhisper.Desktop;
using Suwwhisper.OpenRouter;
using Suwwhisper.Settings;
using Suwwhisper.Spending;

namespace Suwwhisper.Dictation;

internal sealed class DictationFlow(
    AppPaths paths,
    ConfigSource configs,
    CleanupPrompt prompt,
    OpenRouterClient openRouter,
    PriceList prices,
    CostLedger ledger,
    SpendGuard guard,
    DatasetStore dataset,
    DictationJournal journal,
    WindowProbe probe,
    Recorder recorder,
    Notifier notifier,
    TimeProvider clock
)
{
    private const string Title = "suwwhisper";

    public async Task RecordStart(CancellationToken cancel)
    {
        var now = clock.GetUtcNow();
        var limits = Limits(configs.Current());
        var tier = guard.Tier(now, limits);
        if (tier == SpendTier.MonthlyLimit)
        {
            await recorder.Cancel(cancel);
            notifier.Toast("warn", "Monthly limit reached");
            notifier.Notify(Title, SpendGuard.BlockedMessage(now, ledger.SpentInMonth(now), limits));
            return;
        }
        if (tier == SpendTier.DailyLimit)
        {
            await recorder.Cancel(cancel);
            notifier.Toast("ask", "Daily limit · reset?");
            return;
        }
        var config = configs.Current();
        var remaining = guard.Remaining(now, limits);
        var reserve = await prices.MostForChat(config.Models.Normal.Cleanup, ReserveInputTokens, MaxCleanupTokens, cancel);
        var perSecond = await prices.MostPerSecond(config.Models.Normal.Stt, cancel);
        var affordable = (double)((remaining - reserve) / perSecond);
        if (affordable < MinimumSeconds)
        {
            await recorder.Cancel(cancel);
            if (guard.DailyBinds(now, limits))
            {
                notifier.Toast("ask", "Daily limit · reset?");
            }
            else
            {
                notifier.Toast("warn", "Monthly limit reached");
                notifier.Notify(Title, SpendGuard.BlockedMessage(now, ledger.SpentInMonth(now), limits));
            }
            return;
        }
        WriteOverlaySettings(config.Dictation, Math.Min(affordable, MaxRecordingSeconds));
        var window = await probe.Focused(cancel);
        var mode = ModeResolver.Resolve(window, configs.Current().Modes);
        journal.StartRecording(new RecordingContext(mode, window, clock.GetUtcNow()));
        notifier.Toast("mode", mode);
    }

    public async Task<TranscribeOutcome> Transcribe(byte[] wav, CancellationToken cancel)
    {
        var now = clock.GetUtcNow();
        var config = configs.Current();
        var context = journal.TakeRecording(now);
        var limits = Limits(config);
        var tier = guard.Tier(now, limits);
        if (tier != SpendTier.Normal)
        {
            return new TranscribeOutcome(429, "", "spending limit reached");
        }
        wav = SilenceTrimmer.Trim(wav);
        var seconds = WavInfo.Seconds(wav);
        if (seconds < 0.5)
        {
            return TranscribeOutcome.Ok("");
        }
        var models = config.Models.Normal;
        var id = NewId(now);
        if (!Affordable(await prices.MostPerSecond(models.Stt, cancel) * (decimal)seconds, limits))
        {
            notifier.Toast("warn", "Limit: not sent");
            return new TranscribeOutcome(429, "", "spending limit reached");
        }
        var opus = AudioTranscoder.ToOpus(wav, config.Dataset.OpusBitrateKbps);
        Transcription result;
        try
        {
            result = await openRouter.Transcribe(opus, "ogg", models.Stt, config.Dictation.Language, cancel);
        }
        catch (Exception error) when (error is OpenRouterFailure or HttpRequestException or TaskCanceledException)
        {
            Charge(id, "stt", models.Stt, new CallUsage(Failed(error), null, 0, 0, seconds, 0), error.Message);
            notifier.Notify("Nie udało się rozpoznać mowy", $"{error.Message}\nNagranie zachowane: whisrs transcribe-recovery");
            return new TranscribeOutcome(502, "", error.Message);
        }
        await Charge(id, "stt", models.Stt, result.Usage with { AudioSeconds = seconds }, cancel);
        var hint = config.Dictation.Languages.FirstOrDefault();
        if (
            config.Dictation.Language.Length == 0
            && hint is not null
            && Script.OutsideLatin(result.Text)
            && Affordable(await prices.MostPerSecond(models.Stt, cancel) * (decimal)seconds, limits)
        )
        {
            try
            {
                var retried = await openRouter.Transcribe(opus, "ogg", models.Stt, hint, cancel);
                await Charge(id, "stt", models.Stt, retried.Usage with { AudioSeconds = seconds }, cancel);
                result = retried with { Usage = retried.Usage with { LatencyMs = result.Usage.LatencyMs + retried.Usage.LatencyMs } };
            }
            catch (Exception error) when (error is OpenRouterFailure or HttpRequestException or TaskCanceledException)
            {
                Charge(id, "stt", models.Stt, new CallUsage(Failed(error), null, 0, 0, seconds, 0), error.Message);
            }
        }
        if (result.Text.Length > 0 && config.Dataset.Enabled)
        {
            dataset.Append(
                new DatasetEvent
                {
                    Type = "dictation",
                    Id = id,
                    At = now,
                    Mode = context.Mode,
                    App = context.Window.App,
                    WmClass = context.Window.WmClass,
                    Title = context.Window.Title,
                    Language = config.Dictation.Language,
                    Audio = dataset.SaveAudio(id, opus),
                    AudioSeconds = seconds,
                    Raw = result.Text,
                    SttModel = models.Stt,
                    SttMs = result.Usage.LatencyMs,
                }
            );
        }
        journal.Transcribed(new PendingDictation(id, result.Text, context, clock.GetUtcNow(), result.Usage.LatencyMs, tier));
        Warn(limits);
        return TranscribeOutcome.Ok(result.Text);
    }

    public async Task<string> Cleanup(JsonNode? whisrsRequest, CancellationToken cancel)
    {
        var raw = WhisrsText.Extract(whisrsRequest);
        if (raw.Length == 0)
        {
            return "";
        }
        var now = clock.GetUtcNow();
        var config = configs.Current();
        var limits = Limits(config);
        var pending = journal.Claim(raw, now);
        var tier = pending?.Tier ?? guard.Tier(now, limits);
        if (tier != SpendTier.Normal)
        {
            return raw;
        }
        var mode = pending?.Context.Mode ?? Modes.Other;
        var model = config.Models.Normal.Cleanup;
        var id = pending?.Id ?? NewId(now);
        string? cleaned = null;
        var system = prompt.Render(mode);
        var maxTokens = Math.Clamp(raw.Length + 400, 400, MaxCleanupTokens);
        var most = await prices.MostForChat(model, ((system.Length + raw.Length) / 3) + 100, maxTokens, cancel);
        if (!Affordable(most, limits))
        {
            notifier.Toast("warn", "Not cleaned up (limit)");
            return raw;
        }
        using var deadline = new CancellationTokenSource(TimeSpan.FromMilliseconds(config.Dictation.CleanupTimeoutMs), clock);
        using var timeout = CancellationTokenSource.CreateLinkedTokenSource(cancel, deadline.Token);
        try
        {
            var result = await openRouter.Complete(
                model,
                [new ChatTurn("system", system), new ChatTurn("user", $"<transcript>\n{raw}\n</transcript>")],
                maxTokens,
                timeout.Token
            );
            cleaned = Unwrap(result.Text);
            await Charge(id, "cleanup", model, result.Usage, cancel);
        }
        catch (OperationCanceledException) when (!cancel.IsCancellationRequested)
        {
            Charge(id, "cleanup", model, new CallUsage(most, null, 0, 0, 0, config.Dictation.CleanupTimeoutMs), "timeout", estimated: true);
            notifier.Toast("warn", "Not cleaned up (timeout)");
        }
        catch (Exception error) when (error is OpenRouterFailure or HttpRequestException)
        {
            Charge(id, "cleanup", model, new CallUsage(Failed(error), null, 0, 0, 0, 0), error.Message);
            notifier.Toast("warn", "Not cleaned up (error)");
        }
        if (pending is not null && config.Dataset.Enabled)
        {
            var done = clock.GetUtcNow();
            dataset.Append(
                new DatasetEvent
                {
                    Type = "cleanup",
                    Id = pending.Id,
                    At = done,
                    Cleaned = cleaned,
                    CleanupModel = model,
                    PromptVersion = prompt.Version,
                    CleanupMs = (long)(done - pending.TranscribedAt).TotalMilliseconds,
                    TotalMs = pending.SttMs + (long)(done - pending.TranscribedAt).TotalMilliseconds,
                }
            );
        }
        Warn(limits);
        var typed = string.IsNullOrWhiteSpace(cleaned) ? raw : cleaned;
        return mode == Modes.Terminal ? OneLine(typed) : typed;
    }

    public void ResetDailyLimit()
    {
        guard.ResetDaily(clock.GetUtcNow());
        notifier.Toast("ok", "Daily limit reset");
    }

    public async Task Correct(CancellationToken cancel)
    {
        var config = configs.Current();
        if (!config.Dataset.Enabled)
        {
            notifier.Toast("warn", "Dataset is off");
            return;
        }
        var selection = await probe.PrimarySelection(cancel);
        if (selection is null)
        {
            notifier.Toast("warn", "Cannot read the selection");
            return;
        }
        var text = selection.Trim();
        if (text.Length == 0)
        {
            notifier.Toast("warn", "Nothing selected");
            return;
        }
        var now = clock.GetUtcNow();
        var records = dataset.Records();
        var last = records.Count > 0 ? records[^1] : null;
        var window = TimeSpan.FromMinutes(config.Dictation.CorrectionWindowMinutes);
        if (last is null || now - last.At > window)
        {
            notifier.Toast("warn", $"No dictation in {config.Dictation.CorrectionWindowMinutes} min");
            return;
        }
        if (text == (last.Corrected ?? last.Cleaned ?? last.Raw))
        {
            notifier.Toast("warn", "Nothing changed");
            return;
        }
        var stale = records.LastOrDefault(r => r.Id != last.Id && (r.Corrected == text || r.Cleaned == text));
        if (stale is not null)
        {
            notifier.Toast("warn", $"Old selection ({stale.At.ToLocalTime():HH:mm})");
            return;
        }
        dataset.Append(
            new DatasetEvent
            {
                Type = "correction",
                Id = last.Id,
                At = now,
                Corrected = text,
            }
        );
        notifier.Toast("ok", $"Correction saved ({last.At.ToLocalTime():HH:mm})");
    }

    private const int ReserveInputTokens = 4000;
    private const int MaxCleanupTokens = 2000;
    private const double MinimumSeconds = 2;
    private const double MaxRecordingSeconds = 600;

    private bool Affordable(decimal most, SpendLimits limits) => most <= guard.Remaining(clock.GetUtcNow(), limits);

    private void WriteOverlaySettings(DictationSection dictation, double maxRecordSeconds)
    {
        Directory.CreateDirectory(paths.StateDir);
        File.WriteAllText(
            paths.OverlayFile,
            System.Text.Json.JsonSerializer.Serialize(
                new
                {
                    silenceStopMs = dictation.SilenceStopSeconds * 1000,
                    silenceLevel = dictation.SilenceLevel,
                    silenceShareOfPeak = dictation.SilenceShareOfPeak,
                    maxRecordMs = (int)(maxRecordSeconds * 1000),
                }
            )
        );
    }

    private static string OneLine(string text) =>
        string.Join(' ', text.Split(['\r', '\n'], StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries));

    private static string NewId(DateTimeOffset now) =>
        $"{now.ToLocalTime().ToString("yyyyMMdd-HHmmss-fff", CultureInfo.InvariantCulture)}-{Guid.NewGuid().ToString("N")[..4]}";

    private static SpendLimits Limits(AppConfig config) => new(config.Limits.DailyUsd, config.Limits.MonthlyUsd, config.Limits.WarnAt);

    private static decimal Failed(Exception error) => error is OpenRouterFailure failure ? failure.Cost : 0;

    private static string Unwrap(string text) =>
        text.Replace("<transcript>", "", StringComparison.Ordinal).Replace("</transcript>", "", StringComparison.Ordinal).Trim();

    private void Warn(SpendLimits limits)
    {
        foreach (var message in guard.Warnings(clock.GetUtcNow(), limits))
        {
            notifier.Notify(Title, message);
        }
    }

    private async Task Charge(string id, string kind, string model, CallUsage usage, CancellationToken cancel)
    {
        var estimated = usage.CostUsd is null;
        var cost = usage.CostUsd ?? await prices.Estimate(model, usage, cancel) ?? 0;
        Charge(id, kind, model, usage with { CostUsd = cost }, null, estimated);
    }

    private void Charge(string id, string kind, string model, CallUsage usage, string? error, bool estimated = false) =>
        ledger.Add(
            new CostEntry
            {
                At = clock.GetUtcNow(),
                Dictation = id,
                Kind = kind,
                Model = model,
                Provider = usage.Provider,
                AudioSeconds = usage.AudioSeconds,
                TokensIn = usage.TokensIn,
                TokensOut = usage.TokensOut,
                CostUsd = usage.CostUsd ?? 0,
                Estimated = estimated,
                LatencyMs = usage.LatencyMs,
                Error = error,
            }
        );
}
