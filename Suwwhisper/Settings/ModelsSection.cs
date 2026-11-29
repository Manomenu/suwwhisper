namespace Suwwhisper.Settings;

internal sealed record ModelsSection
{
    public ModelPair Normal { get; init; } = new() { Stt = "microsoft/mai-transcribe-2", Cleanup = "openai/gpt-oss-120b:nitro" };
    public ModelPair Cheap { get; init; } = new() { Stt = "openai/whisper-large-v3-turbo", Cleanup = "openai/gpt-oss-20b:nitro" };
}
