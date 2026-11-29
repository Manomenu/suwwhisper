using System.Diagnostics;
using System.Globalization;
using System.Net.Http.Headers;
using System.Text;
using System.Text.Json.Nodes;

namespace Suwwhisper.OpenRouter;

internal sealed class OpenRouterClient(HttpClient http, Func<string> baseUrl, Func<string?> apiKey)
{
    public async Task<Transcription> Transcribe(byte[] audio, string format, string model, string language, CancellationToken cancel)
    {
        var body = new JsonObject
        {
            ["model"] = model,
            ["input_audio"] = new JsonObject { ["data"] = Convert.ToBase64String(audio), ["format"] = format },
        };
        if (language.Length > 0)
        {
            body["language"] = language;
        }
        var (json, latency) = await Post("audio/transcriptions", body, cancel);
        var usage = json["usage"];
        return new Transcription(
            (json["text"]?.GetValue<string>() ?? "").Trim(),
            new CallUsage(
                Decimal(usage?["cost"]),
                null,
                Int(usage?["input_tokens"]),
                Int(usage?["output_tokens"]),
                Double(usage?["seconds"]),
                latency
            )
        );
    }

    public async Task<Completion> Complete(string model, IReadOnlyList<ChatTurn> turns, int maxTokens, CancellationToken cancel)
    {
        var messages = new JsonArray();
        foreach (var turn in turns)
        {
            messages.Add(new JsonObject { ["role"] = turn.Role, ["content"] = turn.Content });
        }
        var body = new JsonObject
        {
            ["model"] = model,
            ["messages"] = messages,
            ["temperature"] = 0.2,
            ["max_tokens"] = maxTokens,
            ["usage"] = new JsonObject { ["include"] = true },
            ["reasoning"] = new JsonObject
            {
                ["effort"] = model.Contains("gpt-oss", StringComparison.Ordinal) ? "low" : "none",
                ["exclude"] = true,
            },
        };
        var (json, latency) = await Post("chat/completions", body, cancel);
        var usage = json["usage"];
        var text = json["choices"]?[0]?["message"]?["content"]?.GetValue<string>() ?? "";
        return new Completion(
            text.Trim(),
            new CallUsage(
                Decimal(usage?["cost"]),
                json["provider"]?.GetValue<string>(),
                Int(usage?["prompt_tokens"]),
                Int(usage?["completion_tokens"]),
                0,
                latency
            )
        );
    }

    private async Task<(JsonNode Json, long LatencyMs)> Post(string path, JsonObject body, CancellationToken cancel)
    {
        var key = apiKey();
        if (string.IsNullOrWhiteSpace(key))
        {
            throw new OpenRouterFailure("Brak klucza OpenRouter (zmienna środowiskowa z config.toml)", 0);
        }
        using var request = new HttpRequestMessage(HttpMethod.Post, $"{baseUrl().TrimEnd('/')}/{path}");
        request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", key);
        request.Headers.Add("X-Title", "suwwhisper");
        request.Content = new StringContent(body.ToJsonString(), Encoding.UTF8, "application/json");
        var clock = Stopwatch.StartNew();
        using var response = await http.SendAsync(request, cancel);
        var raw = await response.Content.ReadAsStringAsync(cancel);
        var latency = clock.ElapsedMilliseconds;
        JsonNode? json;
        try
        {
            json = JsonNode.Parse(raw);
        }
        catch (System.Text.Json.JsonException)
        {
            json = null;
        }
        if (!response.IsSuccessStatusCode || json is null || json["error"] is not null)
        {
            var message = json?["error"]?["message"]?.GetValue<string>() ?? raw[..Math.Min(raw.Length, 300)];
            throw new OpenRouterFailure($"OpenRouter {(int)response.StatusCode}: {message}", Decimal(json?["usage"]?["cost"]) ?? 0);
        }
        return (json, latency);
    }

    private static decimal? Decimal(JsonNode? node) =>
        node is null ? null : decimal.Parse(node.ToJsonString(), NumberStyles.Float, CultureInfo.InvariantCulture);

    private static int Int(JsonNode? node) => node is null ? 0 : (int)double.Parse(node.ToJsonString(), CultureInfo.InvariantCulture);

    private static double Double(JsonNode? node) => node is null ? 0 : double.Parse(node.ToJsonString(), CultureInfo.InvariantCulture);
}
