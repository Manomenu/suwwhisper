using System.Collections.Concurrent;
using Suwwhisper.Desktop;

namespace Suwwhisper.Tests.Support;

internal sealed class RecordingNotifier : Notifier
{
    public ConcurrentQueue<string> Shown { get; } = new();

    public ConcurrentQueue<string> Toasts { get; } = new();

    public override void Notify(string title, string body) => Shown.Enqueue($"{title}: {body}");

    public override void Toast(string kind, string text) => Toasts.Enqueue($"{kind}: {text}");
}
