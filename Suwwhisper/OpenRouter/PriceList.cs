using System.Globalization;
using System.Text.Json.Nodes;

namespace Suwwhisper.OpenRouter;

internal sealed class PriceList(HttpClient http, Func<string> baseUrl)
{
    public const decimal SafetyFactor = 2m;
    private const decimal UnknownPerSecond = 0.001m;
    private const decimal UnknownPerInputToken = 0.00001m;
    private const decimal UnknownPerOutputToken = 0.00004m;

    private Dictionary<string, (decimal Prompt, decimal Completion)>? _prices;

    public async Task<decimal?> Estimate(string model, CallUsage usage, CancellationToken cancel)
    {
        var prices = await Prices(cancel);
        if (!prices.TryGetValue(Id(model), out var price))
        {
            return null;
        }
        return usage.AudioSeconds > 0
            ? price.Prompt * (decimal)usage.AudioSeconds
            : (price.Prompt * usage.TokensIn) + (price.Completion * usage.TokensOut);
    }

    public async Task<decimal> MostPerSecond(string model, CancellationToken cancel)
    {
        var prices = await Prices(cancel);
        return prices.TryGetValue(Id(model), out var price) && price.Prompt > 0 ? price.Prompt * SafetyFactor : UnknownPerSecond;
    }

    public async Task<decimal> MostForChat(string model, int tokensIn, int maxTokensOut, CancellationToken cancel)
    {
        var prices = await Prices(cancel);
        return prices.TryGetValue(Id(model), out var price) && price.Prompt > 0
            ? ((price.Prompt * tokensIn) + (price.Completion * maxTokensOut)) * SafetyFactor
            : (UnknownPerInputToken * tokensIn) + (UnknownPerOutputToken * maxTokensOut);
    }

    private static string Id(string model) => model.Split(':')[0];

    private async Task<Dictionary<string, (decimal Prompt, decimal Completion)>> Prices(CancellationToken cancel)
    {
        if (_prices is { Count: > 0 } known)
        {
            return known;
        }
        var prices = new Dictionary<string, (decimal, decimal)>();
        foreach (var query in new[] { "", "?output_modalities=transcription" })
        {
            try
            {
                Read(await http.GetStringAsync(new Uri($"{baseUrl().TrimEnd('/')}/models{query}"), cancel), prices);
            }
            catch (HttpRequestException)
            {
                continue;
            }
        }
        _prices = prices;
        return prices;
    }

    private static void Read(string body, Dictionary<string, (decimal, decimal)> prices)
    {
        var json = JsonNode.Parse(body);
        foreach (var model in json?["data"]?.AsArray() ?? [])
        {
            var id = model?["id"]?.GetValue<string>();
            var pricing = model?["pricing"];
            if (id is null || pricing is null)
            {
                continue;
            }
            prices[id] = (Parse(pricing["prompt"]), Parse(pricing["completion"]));
        }
    }

    private static decimal Parse(JsonNode? node) =>
        decimal.TryParse(node?.GetValue<string>(), NumberStyles.Float, CultureInfo.InvariantCulture, out var value) ? value : 0;
}
