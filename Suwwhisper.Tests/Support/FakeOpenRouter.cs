using System.Collections.Concurrent;
using System.Net;
using System.Text;
using System.Text.Json.Nodes;

namespace Suwwhisper.Tests.Support;

public sealed class FakeOpenRouter : HttpMessageHandler
{
    public ConcurrentQueue<(string Path, JsonNode? Body)> Calls { get; } = new();
    public string Transcript { get; set; } = "yyy hej, będę o siódmej";
    public string? TranscriptWithHint { get; set; }
    public string Cleaned { get; set; } = "Hej, będę o siódmej";
    public HttpStatusCode SttStatus { get; set; } = HttpStatusCode.OK;
    public Action? CleanupHangsAfter { get; set; }
    public decimal SttCost { get; set; } = 0.0003m;
    public decimal SttPricePerSecond { get; set; } = 0.00001m;
    public decimal ChatPricePerToken { get; set; } = 0.000000001m;
    public decimal CleanupCost { get; set; } = 0.0002m;

    protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(request);
        var path = request.RequestUri?.AbsolutePath ?? "";
        var body = request.Content is null ? null : JsonNode.Parse(await request.Content.ReadAsStringAsync(cancellationToken));
        if (request.Method == HttpMethod.Post)
        {
            Calls.Enqueue((path, body));
        }
        if (path.EndsWith("/audio/transcriptions", StringComparison.Ordinal))
        {
            return SttStatus == HttpStatusCode.OK
                ? Json(
                    new JsonObject
                    {
                        ["text"] = body?["language"] is not null && TranscriptWithHint is { } hinted ? hinted : Transcript,
                        ["usage"] = new JsonObject { ["seconds"] = 2.0, ["cost"] = SttCost },
                    }
                )
                : Json(new JsonObject { ["error"] = new JsonObject { ["message"] = "upstream down" } }, SttStatus);
        }
        if (path.EndsWith("/chat/completions", StringComparison.Ordinal))
        {
            if (CleanupHangsAfter is { } started)
            {
                var never = new TaskCompletionSource();
                await using var registration = cancellationToken.Register(() => never.TrySetCanceled(cancellationToken));
                started();
                await never.Task;
            }
            return Json(
                new JsonObject
                {
                    ["provider"] = "Cerebras",
                    ["choices"] = new JsonArray(new JsonObject { ["message"] = new JsonObject { ["content"] = Cleaned } }),
                    ["usage"] = new JsonObject
                    {
                        ["prompt_tokens"] = 600,
                        ["completion_tokens"] = 20,
                        ["cost"] = CleanupCost,
                    },
                }
            );
        }
        return Json(
            new JsonObject
            {
                ["data"] = new JsonArray(
                    Price("mistralai/voxtral-small-transcribe-3-0", SttPricePerSecond, 0),
                    Price("openai/gpt-oss-120b", ChatPricePerToken, ChatPricePerToken)
                ),
            }
        );
    }

    private static JsonObject Price(string id, decimal prompt, decimal completion) =>
        new()
        {
            ["id"] = id,
            ["pricing"] = new JsonObject
            {
                ["prompt"] = prompt.ToString(System.Globalization.CultureInfo.InvariantCulture),
                ["completion"] = completion.ToString(System.Globalization.CultureInfo.InvariantCulture),
            },
        };

    public IEnumerable<JsonNode?> Bodies(string suffix) =>
        Calls.Where(c => c.Path.EndsWith(suffix, StringComparison.Ordinal)).Select(c => c.Body);

    private static HttpResponseMessage Json(JsonNode body, HttpStatusCode status = HttpStatusCode.OK) =>
        new(status) { Content = new StringContent(body.ToJsonString(), Encoding.UTF8, "application/json") };
}
