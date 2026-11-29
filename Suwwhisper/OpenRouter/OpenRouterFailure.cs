namespace Suwwhisper.OpenRouter;

internal sealed class OpenRouterFailure(string message, decimal cost) : Exception(message)
{
    public decimal Cost { get; } = cost;
}
