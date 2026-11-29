using System.Globalization;
using System.Text.Json.Nodes;

namespace Suwwhisper.OpenRouter;

internal sealed class PriceList(HttpClient http, Func<string> baseUrl)
{
    private Dictionary<string, (decimal Prompt, decimal Completion)>? _prices;

    public async Task<decimal?> Estimate(string model, CallUsage usage, CancellationToken cancel)
    {
        try
        {
            _prices ??= await Load(cancel);
        }
        catch (HttpRequestException)
        {
            return null;
        }
        var id = model.Split(':')[0];
        if (!_prices.TryGetValue(id, out var price))
        {
            return null;
        }
        return usage.AudioSeconds > 0
            ? price.Prompt * (decimal)usage.AudioSeconds
            : (price.Prompt * usage.TokensIn) + (price.Completion * usage.TokensOut);
    }

    private async Task<Dictionary<string, (decimal, decimal)>> Load(CancellationToken cancel)
    {
        var json = JsonNode.Parse(await http.GetStringAsync(new Uri($"{baseUrl().TrimEnd('/')}/models"), cancel));
        var prices = new Dictionary<string, (decimal, decimal)>();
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
        return prices;
    }

    private static decimal Parse(JsonNode? node) =>
        decimal.TryParse(node?.GetValue<string>(), NumberStyles.Float, CultureInfo.InvariantCulture, out var value) ? value : 0;
}
