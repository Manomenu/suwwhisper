using System.Text.Json.Nodes;

namespace Suwwhisper.Dictation;

internal static class DictationEndpoints
{
    public static void MapDictation(this IEndpointRouteBuilder app)
    {
        app.MapPost("/v1/audio/transcriptions", Transcribe).DisableAntiforgery();
        app.MapPost("/v1/chat/completions", Complete);
        app.MapPost("/control/record-start", RecordStart);
        app.MapPost("/control/correct", Correct);
        app.MapPost("/control/reset-daily", ResetDaily);
    }

    private static async Task<IResult> Transcribe(HttpRequest request, DictationFlow flow, CancellationToken cancel)
    {
        var form = await request.ReadFormAsync(cancel);
        var file = form.Files.GetFile("file");
        if (file is null)
        {
            return Results.BadRequest(new { error = new { message = "missing file" } });
        }
        using var buffer = new MemoryStream();
        await file.CopyToAsync(buffer, cancel);
        var outcome = await flow.Transcribe(buffer.ToArray(), cancel);
        return outcome.Status == 200
            ? Results.Json(new { text = outcome.Text })
            : Results.Json(new { error = new { message = outcome.Error } }, statusCode: outcome.Status);
    }

    private static async Task<IResult> Complete(HttpRequest request, DictationFlow flow, CancellationToken cancel)
    {
        var body = await JsonNode.ParseAsync(request.Body, cancellationToken: cancel);
        var text = await flow.Cleanup(body, cancel);
        return Results.Json(
            new
            {
                id = "suwwhisper",
                @object = "chat.completion",
                choices = new[]
                {
                    new
                    {
                        index = 0,
                        message = new { role = "assistant", content = text },
                        finish_reason = "stop",
                    },
                },
            }
        );
    }

    private static async Task<IResult> RecordStart(DictationFlow flow, CancellationToken cancel)
    {
        await flow.RecordStart(cancel);
        return Results.NoContent();
    }

    private static IResult ResetDaily(DictationFlow flow)
    {
        flow.ResetDailyLimit();
        return Results.NoContent();
    }

    private static async Task<IResult> Correct(DictationFlow flow, CancellationToken cancel)
    {
        await flow.Correct(cancel);
        return Results.NoContent();
    }
}
