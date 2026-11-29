using System.Buffers.Binary;

namespace Suwwhisper.Dictation;

internal static class WavInfo
{
    public static double Seconds(ReadOnlySpan<byte> wav)
    {
        if (wav.Length < 44 || !wav[..4].SequenceEqual("RIFF"u8) || !wav.Slice(8, 4).SequenceEqual("WAVE"u8))
        {
            return 0;
        }
        var byteRate = BinaryPrimitives.ReadInt32LittleEndian(wav.Slice(28, 4));
        if (byteRate <= 0)
        {
            return 0;
        }
        var offset = 12;
        while (offset + 8 <= wav.Length)
        {
            var size = BinaryPrimitives.ReadInt32LittleEndian(wav.Slice(offset + 4, 4));
            if (wav.Slice(offset, 4).SequenceEqual("data"u8))
            {
                var available = Math.Min(size < 0 ? int.MaxValue : size, wav.Length - offset - 8);
                return (double)available / byteRate;
            }
            offset += 8 + size + (size % 2);
        }
        return 0;
    }
}
