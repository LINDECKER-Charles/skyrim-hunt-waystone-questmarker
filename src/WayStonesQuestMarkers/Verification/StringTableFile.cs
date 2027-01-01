using System.Buffers.Binary;
using System.Text;

namespace WayStonesQuestMarkers.Verification;

/// <summary>
/// Reads a text table of the game, independently of the library that wrote it: count, data size, then one
/// <c>(id, offset)</c> pair per text. DLSTRINGS and ILSTRINGS prefix each text with its length.
/// </summary>
internal static class StringTableFile
{
    private static readonly UTF8Encoding StrictUtf8 = new(encoderShouldEmitUTF8Identifier: false, throwOnInvalidBytes: true);

    public static IReadOnlyDictionary<uint, string> Read(byte[] content, bool lengthPrefixed)
    {
        var bytes = content.AsSpan();
        var count = BinaryPrimitives.ReadInt32LittleEndian(bytes);
        var data = bytes[(8 + (count * 8))..];
        if (data.Length != BinaryPrimitives.ReadInt32LittleEndian(bytes[4..]))
        {
            throw new InvalidDataException("taille des données différente de l'en-tête");
        }

        var texts = new Dictionary<uint, string>();
        for (var i = 0; i < count; i++)
        {
            var entry = bytes[(8 + (i * 8))..];
            var text = data[BinaryPrimitives.ReadInt32LittleEndian(entry[4..])..];
            if (lengthPrefixed)
            {
                text = text.Slice(sizeof(int), BinaryPrimitives.ReadInt32LittleEndian(text));
            }

            texts.Add(BinaryPrimitives.ReadUInt32LittleEndian(entry), StrictUtf8.GetString(text[..text.IndexOf((byte)0)]));
        }

        return texts;
    }
}
