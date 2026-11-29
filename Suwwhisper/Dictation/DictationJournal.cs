using Suwwhisper.Desktop;

namespace Suwwhisper.Dictation;

internal sealed class DictationJournal
{
    private readonly Lock _gate = new();
    private readonly List<PendingDictation> _recent = [];
    private RecordingContext? _recording;
    private PendingDictation? _last;

    public void StartRecording(RecordingContext context)
    {
        lock (_gate)
        {
            _recording = context;
        }
    }

    public RecordingContext TakeRecording(DateTimeOffset now)
    {
        lock (_gate)
        {
            var context = _recording ?? new RecordingContext(Modes.Other, FocusedWindow.Unknown, now);
            _recording = null;
            return context;
        }
    }

    public void Transcribed(PendingDictation dictation)
    {
        lock (_gate)
        {
            _recent.Add(dictation);
            if (_recent.Count > 20)
            {
                _recent.RemoveAt(0);
            }
            _last = dictation;
        }
    }

    public PendingDictation? Claim(string text, DateTimeOffset now)
    {
        lock (_gate)
        {
            var match = _recent.LastOrDefault(d => d.Raw == text)
                ?? _recent.LastOrDefault(d => now - d.TranscribedAt < TimeSpan.FromMinutes(2));
            if (match is not null)
            {
                _recent.Remove(match);
            }
            return match;
        }
    }

    public PendingDictation? Last()
    {
        lock (_gate)
        {
            return _last;
        }
    }
}
