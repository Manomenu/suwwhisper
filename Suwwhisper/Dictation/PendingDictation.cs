using Suwwhisper.Spending;

namespace Suwwhisper.Dictation;

internal sealed record PendingDictation(
    string Id,
    string Raw,
    RecordingContext Context,
    DateTimeOffset TranscribedAt,
    long SttMs,
    SpendTier Tier
);
