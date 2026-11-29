using System.Text.Json.Nodes;

namespace Suwwhisper.Dictation;

internal static class WhisrsText
{
    private const string SelectedPrefix = "Selected text:\n";
    private const string InstructionMarker = "\n\nInstruction:";

    public static string Extract(JsonNode? body)
    {
        var messages = body?["messages"]?.AsArray();
        if (messages is null)
        {
            return "";
        }
        var last = messages.LastOrDefault(m => m?["role"]?.GetValue<string>() == "user");
        var content = last?["content"]?.GetValue<string>() ?? "";
        if (!content.StartsWith(SelectedPrefix, StringComparison.Ordinal))
        {
            return content.Trim();
        }
        var end = content.LastIndexOf(InstructionMarker, StringComparison.Ordinal);
        var text = end < 0 ? content[SelectedPrefix.Length..] : content[SelectedPrefix.Length..end];
        return text.Trim();
    }
}
