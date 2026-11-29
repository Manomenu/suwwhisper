using Suwwhisper.Dictation;
using Suwwhisper.Settings;

namespace Suwwhisper.Api;

internal static class Warmup
{
    public static async Task Run(IServiceProvider services, CancellationToken cancel)
    {
        var silence = new byte[44 + 32000];
        "RIFF"u8.CopyTo(silence);
        "WAVEfmt "u8.CopyTo(silence.AsSpan(8));
        BitConverter.TryWriteBytes(silence.AsSpan(4), silence.Length - 8);
        BitConverter.TryWriteBytes(silence.AsSpan(16), 16);
        BitConverter.TryWriteBytes(silence.AsSpan(20), (short)1);
        BitConverter.TryWriteBytes(silence.AsSpan(22), (short)1);
        BitConverter.TryWriteBytes(silence.AsSpan(24), 16000);
        BitConverter.TryWriteBytes(silence.AsSpan(28), 32000);
        BitConverter.TryWriteBytes(silence.AsSpan(32), (short)2);
        BitConverter.TryWriteBytes(silence.AsSpan(34), (short)16);
        "data"u8.CopyTo(silence.AsSpan(36));
        BitConverter.TryWriteBytes(silence.AsSpan(40), 32000);
        var config = services.GetRequiredService<ConfigSource>().Current();
        AudioTranscoder.ToOpus(silence, config.Dataset.OpusBitrateKbps);
        using var http = services.GetRequiredService<IHttpClientFactory>().CreateClient("openrouter");
        try
        {
            using var response = await http.GetAsync(
                new Uri($"{config.Openrouter.BaseUrl.TrimEnd('/')}/models?output_modalities=transcription"),
                cancel
            );
        }
        catch (HttpRequestException)
        {
            return;
        }
    }
}
