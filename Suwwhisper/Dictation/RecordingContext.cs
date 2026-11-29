using Suwwhisper.Desktop;

namespace Suwwhisper.Dictation;

internal sealed record RecordingContext(string Mode, FocusedWindow Window, DateTimeOffset StartedAt);
