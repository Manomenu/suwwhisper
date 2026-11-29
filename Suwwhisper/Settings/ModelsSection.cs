namespace Suwwhisper.Settings;

internal sealed record ModelsSection
{
    public ModelPair Normal { get; init; } =
        new() { Stt = "mistralai/voxtral-small-transcribe-3-0", Cleanup = "openai/gpt-oss-120b:nitro" };
}
