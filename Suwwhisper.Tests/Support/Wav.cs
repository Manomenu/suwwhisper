using System.Buffers.Binary;

namespace Suwwhisper.Tests.Support;

internal static class Wav
{
    public static byte[] Tone(double seconds, int rate = 16000)
    {
        var samples = (int)(seconds * rate);
        var data = new byte[samples * 2];
        for (var i = 0; i < samples; i++)
        {
            var value = (Math.Sin(2 * Math.PI * 220 * i / rate) * 6000) + (Math.Sin(2 * Math.PI * 1370 * i / rate) * 1500);
            BinaryPrimitives.WriteInt16LittleEndian(data.AsSpan(i * 2), (short)value);
        }
        var wav = new byte[44 + data.Length];
        "RIFF"u8.CopyTo(wav);
        BinaryPrimitives.WriteInt32LittleEndian(wav.AsSpan(4), 36 + data.Length);
        "WAVEfmt "u8.CopyTo(wav.AsSpan(8));
        BinaryPrimitives.WriteInt32LittleEndian(wav.AsSpan(16), 16);
        BinaryPrimitives.WriteInt16LittleEndian(wav.AsSpan(20), 1);
        BinaryPrimitives.WriteInt16LittleEndian(wav.AsSpan(22), 1);
        BinaryPrimitives.WriteInt32LittleEndian(wav.AsSpan(24), rate);
        BinaryPrimitives.WriteInt32LittleEndian(wav.AsSpan(28), rate * 2);
        BinaryPrimitives.WriteInt16LittleEndian(wav.AsSpan(32), 2);
        BinaryPrimitives.WriteInt16LittleEndian(wav.AsSpan(34), 16);
        "data"u8.CopyTo(wav.AsSpan(36));
        BinaryPrimitives.WriteInt32LittleEndian(wav.AsSpan(40), data.Length);
        data.CopyTo(wav.AsSpan(44));
        return wav;
    }
}
