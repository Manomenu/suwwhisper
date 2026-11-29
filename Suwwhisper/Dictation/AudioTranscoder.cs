using System.Buffers.Binary;
using Concentus;
using Concentus.Enums;
using Concentus.Oggfile;

namespace Suwwhisper.Dictation;

internal static class AudioTranscoder
{
    public static byte[] ToOpus(byte[] wav, int bitrateKbps)
    {
        var format = WavFormat.Read(wav);
        var samples = new short[format.DataLength / 2 / format.Channels];
        for (var i = 0; i < samples.Length; i++)
        {
            var sum = 0;
            for (var channel = 0; channel < format.Channels; channel++)
            {
                sum += BinaryPrimitives.ReadInt16LittleEndian(wav.AsSpan(format.DataOffset + (((i * format.Channels) + channel) * 2), 2));
            }
            samples[i] = (short)(sum / format.Channels);
        }
        using var encoder = OpusCodecFactory.CreateEncoder(format.SampleRate, 1, OpusApplication.OPUS_APPLICATION_VOIP);
        encoder.Bitrate = bitrateKbps * 1000;
        encoder.Complexity = 2;
        using var output = new MemoryStream();
        var ogg = new OpusOggWriteStream(encoder, output, null, format.SampleRate);
        ogg.WriteSamples(samples, 0, samples.Length);
        ogg.Finish();
        return output.ToArray();
    }
}
