namespace Suwwhisper.Desktop;

internal abstract class Notifier
{
    public abstract void Notify(string title, string body);

    public abstract void Flash(string body);
}
