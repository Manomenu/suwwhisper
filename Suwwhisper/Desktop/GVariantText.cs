using System.Text;

namespace Suwwhisper.Desktop;

internal static class GVariantText
{
    public static string SingleString(string output)
    {
        var text = output.Trim();
        if (!text.StartsWith('(') || text.Length < 4)
        {
            return "";
        }
        var quote = text[1];
        if (quote is not ('\'' or '"'))
        {
            return "";
        }
        var result = new StringBuilder();
        for (var i = 2; i < text.Length; i++)
        {
            var c = text[i];
            if (c == '\\' && i + 1 < text.Length)
            {
                i++;
                result.Append(
                    text[i] switch
                    {
                        'n' => '\n',
                        't' => '\t',
                        _ => text[i],
                    }
                );
                continue;
            }
            if (c == quote)
            {
                break;
            }
            result.Append(c);
        }
        return result.ToString();
    }
}
