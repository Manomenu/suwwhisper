namespace Suwwhisper.Desktop;

internal abstract class Notifier
{
    public abstract void Notify(string title, string body);

    public abstract void Toast(string kind, string text);
}
