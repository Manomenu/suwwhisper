using System.Buffers.Binary;

namespace Suwwhisper.Dictation;

internal static class SilenceTrimmer
{
    private const double FrameSeconds = 0.02;
    private const double PaddingSeconds = 0.3;
    private const double SpeechFloorDbfs = -45;

    public static byte[] Trim(byte[] wav)
    {
        var format = WavFormat.Read(wav);
        var frameBytes = (int)(format.SampleRate * FrameSeconds) * 2 * format.Channels;
        var frames = format.DataLength / frameBytes;
        if (frames == 0)
        {
            return wav;
        }
        var loudness = new double[frames];
        for (var f = 0; f < frames; f++)
        {
            double sum = 0;
            var start = format.DataOffset + (f * frameBytes);
            for (var i = 0; i < frameBytes; i += 2)
            {
                double sample = BinaryPrimitives.ReadInt16LittleEndian(wav.AsSpan(start + i, 2));
                sum += sample * sample;
            }
            loudness[f] = 20 * Math.Log10((Math.Sqrt(sum / (frameBytes / 2)) / 32768) + 1e-9);
        }
        var floor = loudness.Order().ElementAt(frames / 10);
        var threshold = Math.Max(SpeechFloorDbfs, Math.Min(floor + 12, loudness.Max() - 6));
        var first = Array.FindIndex(loudness, l => l > threshold);
        if (first < 0)
        {
            return Slice(wav, format, 0, 0);
        }
        var last = Array.FindLastIndex(loudness, l => l > threshold);
        var padding = (int)(PaddingSeconds / FrameSeconds);
        var from = Math.Max(0, first - padding) * frameBytes;
        var to = Math.Min(frames, last + 1 + padding) * frameBytes;
        return Slice(wav, format, from, to - from);
    }

    private static byte[] Slice(byte[] wav, WavFormat format, int offset, int length)
    {
        var result = new byte[44 + length];
        "RIFF"u8.CopyTo(result);
        BinaryPrimitives.WriteInt32LittleEndian(result.AsSpan(4), 36 + length);
        "WAVEfmt "u8.CopyTo(result.AsSpan(8));
        BinaryPrimitives.WriteInt32LittleEndian(result.AsSpan(16), 16);
        BinaryPrimitives.WriteInt16LittleEndian(result.AsSpan(20), 1);
        BinaryPrimitives.WriteInt16LittleEndian(result.AsSpan(22), (short)format.Channels);
        BinaryPrimitives.WriteInt32LittleEndian(result.AsSpan(24), format.SampleRate);
        BinaryPrimitives.WriteInt32LittleEndian(result.AsSpan(28), format.SampleRate * 2 * format.Channels);
        BinaryPrimitives.WriteInt16LittleEndian(result.AsSpan(32), (short)(2 * format.Channels));
        BinaryPrimitives.WriteInt16LittleEndian(result.AsSpan(34), 16);
        "data"u8.CopyTo(result.AsSpan(36));
        BinaryPrimitives.WriteInt32LittleEndian(result.AsSpan(40), length);
        wav.AsSpan(format.DataOffset + offset, length).CopyTo(result.AsSpan(44));
        return result;
    }
}
