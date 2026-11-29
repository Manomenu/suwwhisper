namespace Suwwhisper.Settings;

internal sealed record OpenRouterSection
{
    public string BaseUrl { get; init; } = "https://openrouter.ai/api/v1";
    public string ApiKeyEnv { get; init; } = "OPENROUTER_API_KEY";
}
