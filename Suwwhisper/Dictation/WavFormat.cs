using System.Buffers.Binary;

namespace Suwwhisper.Dictation;

internal sealed record WavFormat(int SampleRate, int Channels, int DataOffset, int DataLength)
{
    public static WavFormat Read(ReadOnlySpan<byte> wav)
    {
        if (wav.Length < 44 || !wav[..4].SequenceEqual("RIFF"u8) || !wav.Slice(8, 4).SequenceEqual("WAVE"u8))
        {
            throw new InvalidDataException("Not a WAV file");
        }
        int? rate = null;
        var channels = 1;
        var offset = 12;
        while (offset + 8 <= wav.Length)
        {
            var size = BinaryPrimitives.ReadInt32LittleEndian(wav.Slice(offset + 4, 4));
            var id = wav.Slice(offset, 4);
            if (id.SequenceEqual("fmt "u8))
            {
                if (BinaryPrimitives.ReadInt16LittleEndian(wav.Slice(offset + 22, 2)) != 16)
                {
                    throw new InvalidDataException("Only 16-bit PCM WAV is supported");
                }
                channels = BinaryPrimitives.ReadInt16LittleEndian(wav.Slice(offset + 10, 2));
                rate = BinaryPrimitives.ReadInt32LittleEndian(wav.Slice(offset + 12, 4));
            }
            else if (id.SequenceEqual("data"u8))
            {
                var available = Math.Min(size < 0 ? int.MaxValue : size, wav.Length - offset - 8);
                return new WavFormat(rate ?? throw new InvalidDataException("WAV without a format chunk"), channels, offset + 8, available);
            }
            offset += 8 + size + (size % 2);
        }
        throw new InvalidDataException("WAV without a data chunk");
    }
}
